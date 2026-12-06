using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services;

public sealed class ConstructionCatalog(IServiceScopeFactory scopeFactory) : IConstructionCatalog, IStartupService
{
    public ConstructionProgression Progression { get; private set; } = null!;
    public ImmutableArray<ConstructionRoomDefinition> Rooms { get; private set; } = [];
    public ImmutableArray<ConstructionHotspotDefinition> Hotspots { get; private set; } = [];
    public ImmutableArray<ConstructionFurnitureDefinition> Furniture { get; private set; } = [];

    public async Task LoadAsync(CancellationToken cancellationToken = default)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var repository = scope.ServiceProvider.GetRequiredService<ConstructionDefinitionRepository>();
        var roomRows = await repository.FindRoomsAsync(cancellationToken);
        var hotspotRows = await repository.FindHotspotsAsync(cancellationToken);
        var furnitureRows = await repository.FindFurnitureAsync(cancellationToken);
        var progressionRow = await repository.FindProgressionAsync(cancellationToken)
            ?? throw new InvalidOperationException("The Construction progression definition is missing.");
        var progression = new ConstructionProgression(progressionRow.HousePrice, progressionRow.InitialPlotWidth,
            progressionRow.InitialRoomLimit,
            JsonSerializer.Deserialize<ConstructionLevelLimit[]>(progressionRow.PlotWidthsJson)?.ToImmutableArray() ?? [],
            JsonSerializer.Deserialize<ConstructionLevelLimit[]>(progressionRow.RoomLimitsJson)?.ToImmutableArray() ?? []);
        if (progression.HousePrice <= 0 || progression.InitialPlotWidth is < 1 or > 7 ||
            progression.InitialRoomLimit <= 0 || progression.PlotWidths.IsEmpty || progression.RoomLimits.IsEmpty ||
            progression.PlotWidths.Any(entry => entry.RequiredLevel is < 1 or > 99 || entry.Limit is < 1 or > 7) ||
            progression.RoomLimits.Any(entry => entry.RequiredLevel is < 1 or > 99 || entry.Limit < progression.InitialRoomLimit))
            throw new InvalidOperationException("The Construction progression definition is invalid.");

        var supportedRooms = roomRows.Where(row => row.DisplayName is not null &&
            row.TemplateSourceX is not null && row.TemplateSourceY is not null).Select(row =>
        {
            if (row.RequiredLevel is < 1 or > 99 || row.CoinCost <= 0 ||
                string.IsNullOrWhiteSpace(row.DisplayName) || row.TemplateSourceX is < 232 or > 239 ||
                row.TemplateSourceY is < 633 or > 639)
                throw new InvalidOperationException($"The Construction room definition '{row.RoomKey}' is invalid.");
            return new ConstructionRoomDefinition(new ConstructionRoomKey(row.RoomKey),
                new ConstructionRoomTemplate(row.DisplayName!, row.TemplateSourceX!.Value, row.TemplateSourceY!.Value),
                row.RequiredLevel, row.CoinCost);
        }).ToImmutableArray();
        if (supportedRooms.IsEmpty || roomRows.Any(row => (row.DisplayName is null) !=
            (row.TemplateSourceX is null || row.TemplateSourceY is null)) ||
            supportedRooms.Select(room => (room.SourceX, room.SourceY)).Distinct().Count() != supportedRooms.Length)
            throw new InvalidOperationException("The Construction room template definitions are invalid.");
        var rooms = supportedRooms;

        var furniture = furnitureRows.Select(CreateFurniture).ToImmutableArray();
        var productItems = furniture.Select(recipe => recipe.PreviewItemId)
            .Concat(furniture.Select(recipe => recipe.FlatpackItemId).Where(id => id != 0));
        if (!furniture.Any(recipe => recipe.Key == ConstructionFurnitureKey.CrudeWoodenChair) || HasDuplicateIds(productItems) ||
            HasDuplicateIds(furniture.SelectMany(recipe => recipe.PlacedObjectIds())))
            throw new InvalidOperationException("The Construction furniture catalog is missing the starter chair or has duplicate product IDs.");

        foreach (var recipe in furniture.Where(recipe => recipe.PredecessorKey is not null))
            if (!furniture.Any(previous => previous.Key == recipe.PredecessorKey && previous.HotspotGroup == recipe.HotspotGroup &&
                previous.RequiredLevel < recipe.RequiredLevel))
                throw new InvalidOperationException($"The Construction recipe '{recipe.Key}' has an invalid predecessor.");

        var hotspots = hotspotRows.Select(row => new ConstructionHotspotDefinition(new ConstructionRoomKey(row.RoomKey), row.HotspotKey,
            new ConstructionFurnitureGroup(row.FurnitureGroup),
            row.PrimaryMarkerId, row.CompanionMarkerId, row.CornerMarkerId)).ToImmutableArray();
        ValidateHotspots(hotspots, rooms, furniture);

        Rooms = rooms;
        Hotspots = hotspots;
        Furniture = furniture;
        Progression = progression;
    }

    private static void ValidateHotspots(ImmutableArray<ConstructionHotspotDefinition> hotspots,
        ImmutableArray<ConstructionRoomDefinition> rooms, ImmutableArray<ConstructionFurnitureDefinition> furniture)
    {
        var roomKeys = rooms.Select(room => room.Key).ToHashSet();
        var recipes = furniture.ToLookup(recipe => recipe.HotspotGroup);
        foreach (var hotspot in hotspots)
        {
            if (!roomKeys.Contains(hotspot.RoomKey) || string.IsNullOrWhiteSpace(hotspot.Key) ||
                !recipes.Contains(hotspot.FurnitureGroup) || hotspot.MarkerIds().Any(id => id <= 0))
                throw new InvalidOperationException($"Construction hotspot '{hotspot.RoomKey}/{hotspot.Key}' is invalid.");

            var group = recipes[hotspot.FurnitureGroup];
            var missingCompanion = hotspot.CompanionMarkerId is null && group.Any(recipe => recipe.CompanionObjectId > 0);
            var invalidCorner = (hotspot.CornerMarkerId is not null) != group.Any(recipe => recipe.RugCornerObjectId > 0);
            if (missingCompanion || invalidCorner)
                throw new InvalidOperationException($"Construction hotspot '{hotspot.RoomKey}/{hotspot.Key}' has invalid companion markers.");
        }

        if (hotspots.IsEmpty || hotspots.GroupBy(hotspot => hotspot.RoomKey)
            .Any(room => HasDuplicateIds(room.SelectMany(hotspot => hotspot.MarkerIds()))))
            throw new InvalidOperationException("The Construction hotspot catalog is empty or reuses a marker in the same room.");
    }

    private static ConstructionFurnitureDefinition CreateFurniture(Hagalaz.Data.Entities.SkillsConstructionFurnitureDefinition recipe)
    {
        var invalidProduct = recipe.PlacedObjectId <= 0 || recipe.PreviewItemId == 0 || recipe.Experience <= 0 ||
            string.IsNullOrWhiteSpace(recipe.HotspotGroup);
        var invalidRequirements = recipe.RequiredLevel is < 1 or > 99 || recipe.RequiredCookingLevel > 99 ||
            recipe.HammerItemId == 0 || recipe.SawItemId == 0;
        var invalidIngredients = recipe.Ingredients.Count == 0 ||
            recipe.Ingredients.Any(ingredient => ingredient.ItemId == 0 || ingredient.Count == 0);
        var content = JsonSerializer.Deserialize<ConstructionFurnitureContent>(recipe.ContentJson)
            ?? throw new InvalidOperationException($"The Construction furniture content '{recipe.FurnitureKey}' is invalid.");
        var invalidPlacement = recipe.CompanionObjectId < 0 || content.RugCornerObjectId < 0;
        var invalidFlatpack = recipe.FlatpackLevelLimit > 99 ||
            (recipe.FlatpackItemId != 0 && (recipe.FlatpackLevelLimit != 0 || recipe.PredecessorKey is not null));
        if (invalidProduct || invalidRequirements || invalidIngredients || invalidPlacement || invalidFlatpack)
            throw new InvalidOperationException($"The Construction furniture definition '{recipe.FurnitureKey}' is invalid.");

        var nails = recipe.NailItemIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(value =>
            ushort.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var itemId) ? (int)itemId : 0).ToImmutableArray();
        if ((recipe.NailCount == 0) != nails.IsEmpty || nails.Contains(0) || recipe.Ingredients.Any(ingredient => nails.Contains(ingredient.ItemId)) ||
            HasDuplicateIds(nails))
            throw new InvalidOperationException($"The Construction furniture definition '{recipe.FurnitureKey}' has invalid nail item IDs.");

        var ingredients = recipe.Ingredients.OrderBy(ingredient => ingredient.Order)
            .Select(ingredient => new ConstructionIngredient(ingredient.ItemId, ingredient.Count)).ToImmutableArray();
        return new(new ConstructionFurnitureKey(recipe.FurnitureKey), recipe.PlacedObjectId, recipe.PreviewItemId, recipe.RequiredLevel, ingredients,
            nails, recipe.NailCount, recipe.HammerItemId, recipe.SawItemId, (double)recipe.Experience,
            new ConstructionFurnitureGroup(recipe.HotspotGroup),
            recipe.PredecessorKey is null ? null : new ConstructionFurnitureKey(recipe.PredecessorKey),
            recipe.FlatpackItemId, recipe.FlatpackLevelLimit, recipe.RequiredCookingLevel, recipe.CompanionObjectId,
            content with { SupplyItemIds = content.SupplyItemIds.IsDefault ? [] : content.SupplyItemIds });
    }

    private static bool HasDuplicateIds(IEnumerable<int> ids)
    {
        var seen = new HashSet<int>();
        return !ids.All(seen.Add);
    }
}
