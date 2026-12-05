using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services;

public sealed class ConstructionCatalog(IServiceScopeFactory scopeFactory) : IConstructionCatalog, IStartupService
{
    // Pinned cache ground-floor templates. Basement destinations need a separate floor mapping.
    private static readonly ImmutableDictionary<string, (string Name, int X, int Y)> GroundTemplates =
        new (string Key, string Name, int X, int Y)[]
        {
            ("Garden", "Garden", 232, 633), ("Parlour", "Parlour", 232, 639),
            ("Kitchen", "Kitchen", 234, 639), ("DiningRoom", "Dining room", 236, 639),
            ("Workshop", "Workshop", 232, 637), ("Bedroom", "Bedroom", 238, 639),
            ("SkillHall", "Skill hall", 233, 638), ("GamesRoom", "Games room", 237, 636),
            ("CombatRoom", "Combat room", 235, 636), ("QuestHall", "Quest hall", 237, 638),
            ("Menagerie", "Menagerie", 239, 634), ("Study", "Study", 236, 637),
            ("CostumeRoom", "Costume room", 238, 633), ("Chapel", "Chapel", 234, 637),
            ("PortalChamber", "Portal chamber", 233, 636), ("FormalGarden", "Formal garden", 234, 633),
            ("ThroneRoom", "Throne room", 238, 637)
        }.ToImmutableDictionary(room => room.Key, room => (room.Name, room.X, room.Y), StringComparer.Ordinal);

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

        var rooms = roomRows.Where(row => GroundTemplates.ContainsKey(row.RoomKey)).Select(row =>
        {
            var template = GroundTemplates[row.RoomKey];
            if (row.RequiredLevel is < 1 or > 99 || row.CoinCost <= 0)
                throw new InvalidOperationException($"The Construction room definition '{row.RoomKey}' is invalid.");
            return new ConstructionRoomDefinition(row.RoomKey, template.Name, row.RequiredLevel, row.CoinCost, template.X, template.Y);
        }).ToImmutableArray();
        if (rooms.Length != GroundTemplates.Count)
            throw new InvalidOperationException("The Construction ground-floor room definitions are incomplete.");

        var furniture = furnitureRows.Select(CreateFurniture).ToImmutableArray();
        var previewIds = furniture.Select(recipe => recipe.PreviewItemId).ToHashSet();
        var flatpackIds = furniture.Where(recipe => recipe.FlatpackItemId != 0).Select(recipe => recipe.FlatpackItemId).ToArray();
        if (!furniture.Any(recipe => recipe.Key == "CrudeWoodenChair") ||
            furniture.SelectMany(recipe => recipe.PlacedObjectIds())
                .GroupBy(id => id).Any(group => group.Count() > 1) ||
            previewIds.Count != furniture.Length || flatpackIds.Distinct().Count() != flatpackIds.Length || flatpackIds.Any(previewIds.Contains))
            throw new InvalidOperationException("The Construction furniture catalog is missing the starter chair or has duplicate product IDs.");

        foreach (var recipe in furniture.Where(recipe => recipe.PredecessorKey is not null))
            if (!furniture.Any(previous => previous.Key == recipe.PredecessorKey && previous.HotspotGroup == recipe.HotspotGroup &&
                previous.RequiredLevel < recipe.RequiredLevel))
                throw new InvalidOperationException($"The Construction recipe '{recipe.Key}' has an invalid predecessor.");

        var hotspots = hotspotRows.Select(row => new ConstructionHotspotDefinition(row.RoomKey, row.HotspotKey, row.FurnitureGroup,
            row.PrimaryMarkerId, row.CompanionMarkerId, row.CornerMarkerId)).ToImmutableArray();
        ValidateHotspots(hotspots, rooms, furniture);

        Rooms = rooms;
        Hotspots = hotspots;
        Furniture = furniture;
    }

    private static void ValidateHotspots(ImmutableArray<ConstructionHotspotDefinition> hotspots,
        ImmutableArray<ConstructionRoomDefinition> rooms, ImmutableArray<ConstructionFurnitureDefinition> furniture)
    {
        var roomKeys = rooms.Select(room => room.Key).ToHashSet(StringComparer.Ordinal);
        var recipes = furniture.ToLookup(recipe => recipe.HotspotGroup, StringComparer.Ordinal);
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
            .Any(room => room.SelectMany(hotspot => hotspot.MarkerIds()).GroupBy(id => id).Any(markers => markers.Count() > 1)))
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
        var requiresCompanion = recipe.HotspotGroup is "KitchenShelf" or "Rug";
        var invalidCompanion = recipe.CompanionObjectId < 0 || requiresCompanion != (recipe.CompanionObjectId > 0);
        var invalidRug = recipe.HotspotGroup == "Rug" &&
            (recipe.PlacedObjectId < 3 || recipe.CompanionObjectId != recipe.PlacedObjectId - 1);
        var invalidPlacement = invalidCompanion || invalidRug;
        var invalidFlatpack = recipe.FlatpackLevelLimit > 99 ||
            (recipe.FlatpackItemId != 0 && (recipe.FlatpackLevelLimit != 0 || recipe.PredecessorKey is not null));
        if (invalidProduct || invalidRequirements || invalidIngredients || invalidPlacement || invalidFlatpack)
            throw new InvalidOperationException($"The Construction furniture definition '{recipe.FurnitureKey}' is invalid.");

        var nails = recipe.NailItemIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(value =>
            ushort.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var itemId) ? (int)itemId : 0).ToImmutableArray();
        if ((recipe.NailCount == 0) != nails.IsEmpty || nails.Contains(0) || recipe.Ingredients.Any(ingredient => nails.Contains(ingredient.ItemId)) || nails.Distinct().Count() != nails.Length)
            throw new InvalidOperationException($"The Construction furniture definition '{recipe.FurnitureKey}' has invalid nail item IDs.");

        var ingredients = recipe.Ingredients.OrderBy(ingredient => ingredient.Order)
            .Select(ingredient => new ConstructionIngredient(ingredient.ItemId, ingredient.Count)).ToImmutableArray();
        return new(recipe.FurnitureKey, recipe.PlacedObjectId, recipe.PreviewItemId, recipe.RequiredLevel, ingredients,
            nails, recipe.NailCount, recipe.HammerItemId, recipe.SawItemId, (double)recipe.Experience, recipe.HotspotGroup, recipe.PredecessorKey,
            recipe.FlatpackItemId, recipe.FlatpackLevelLimit, recipe.RequiredCookingLevel, recipe.CompanionObjectId);
    }
}
