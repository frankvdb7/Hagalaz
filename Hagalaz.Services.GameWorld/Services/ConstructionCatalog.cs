using System;
using System.Collections.Immutable;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Text.Json;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services;

public sealed class ConstructionCatalog(IServiceScopeFactory scopeFactory,
    IConstructionGameplayContentValidator gameplayContentValidator) : IConstructionCatalog, IStartupService
{
    public ConstructionProgression Progression { get; private set; } = null!;
    public ConstructionHouseContent HouseContent { get; private set; } = null!;
    public ConstructionKitchenContent KitchenContent { get; private set; } = null!;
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
        var kitchenContentRow = await repository.FindKitchenContentAsync(cancellationToken)
            ?? throw new InvalidOperationException("The Construction kitchen content definition is missing.");
        var progression = ParseProgression(progressionRow);
        var houseContent = ParseHouseContent(progressionRow.HouseContentJson);
        var kitchenContent = ParseKitchenContent(kitchenContentRow.ContentJson);
        var rooms = ParseRooms(roomRows);
        var furniture = ParseFurniture(furnitureRows);
        var assetObjectIds = furniture.SelectMany(recipe => recipe.PlacedObjectIds(houseContent.Features?.PortalDestinations)).Distinct().ToArray();
        var objectService = scope.ServiceProvider.GetRequiredService<IGameObjectService>();
        if (assetObjectIds.Length > 0)
        {
            var objectDefinitions = await objectService.FindGameObjectDefinitionsByIdsAsync(assetObjectIds, cancellationToken);
            if (assetObjectIds.Any(id => !objectDefinitions.TryGetValue(id, out var definition) ||
                    string.IsNullOrWhiteSpace(definition.Name) || string.Equals(definition.Name, "null", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A Construction furniture definition references an unknown game object.");
        }

        var hotspots = hotspotRows.Select(row => new ConstructionHotspotDefinition(new ConstructionRoomKey(row.RoomKey), row.HotspotKey,
            new ConstructionFurnitureGroup(row.FurnitureGroup),
            row.PrimaryMarkerId, row.CompanionMarkerId, row.CornerMarkerId,
            row.AdditionalMarkerIdsJson is { } markers ? JsonSerializer.Deserialize<ImmutableArray<int>>(markers) : [])).ToImmutableArray();
        ValidateHotspots(hotspots, rooms, furniture);
        ValidateObjectRoles(hotspots, furniture, assetObjectIds, houseContent);
        gameplayContentValidator.Validate(houseContent, kitchenContent, rooms, furniture);

        Rooms = rooms;
        Hotspots = hotspots;
        Furniture = furniture;
        Progression = progression;
        HouseContent = houseContent;
        KitchenContent = kitchenContent;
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

            var group = recipes[hotspot.FurnitureGroup].Where(recipe => recipe.FitsHotspot(hotspot)).ToArray();
            if (group.Length == 0)
                throw new InvalidOperationException($"Construction hotspot '{hotspot.RoomKey}/{hotspot.Key}' has no compatible furniture.");
            var missingCompanion = hotspot.CompanionMarkerId is null && group.Any(recipe => recipe.CompanionObjectId > 0);
            var invalidCorner = (hotspot.CornerMarkerId is not null) != group.Any(recipe => recipe.CornerObjectId > 0);
            var additionalMarkerCount = hotspot.AdditionalMarkerIds.IsDefault ? 0 : hotspot.AdditionalMarkerIds.Length;
            var requiredAdditionalMarkers = group.Max(recipe => recipe.Content.DownstairsObjectId > 0 ? 1 :
                recipe.Content.ToolStorePieces.IsDefaultOrEmpty ? 0 : recipe.Content.ToolStorePieces.Length - 1);
            if (missingCompanion || invalidCorner || additionalMarkerCount != requiredAdditionalMarkers)
                throw new InvalidOperationException($"Construction hotspot '{hotspot.RoomKey}/{hotspot.Key}' has invalid companion markers.");
        }

        if (hotspots.IsEmpty || hotspots.GroupBy(hotspot => hotspot.RoomKey)
            .Any(room => HasDuplicateIds(room.SelectMany(hotspot => hotspot.MarkerIds()))))
            throw new InvalidOperationException("The Construction hotspot catalog is empty or reuses a marker in the same room.");
    }

    private static void ValidateObjectRoles(ImmutableArray<ConstructionHotspotDefinition> hotspots,
        ImmutableArray<ConstructionFurnitureDefinition> furniture, int[] placedObjectIds, ConstructionHouseContent house)
    {
        var reservedObjects = house.DoorwayObjectIds.Append(house.EntranceObjectId).ToArray();
        var houseObjects = reservedObjects.Append(house.ExitPortalObjectId).Append(house.GardenCentrepieceObjectId);
        var sceneMarkers = hotspots.SelectMany(hotspot => hotspot.MarkerIds()).ToHashSet();
        var furnitureObjects = placedObjectIds.ToHashSet();
        var invalidCentrepieceMarker = hotspots.Any(hotspot => hotspot.MatchesMarker(house.GardenCentrepieceObjectId) &&
            (hotspot.RoomKey != house.StarterRoomKey || hotspot.FurnitureGroup != ConstructionFurnitureGroup.GardenCentrepiece ||
             hotspot.PrimaryMarkerId != house.GardenCentrepieceObjectId));
        var invalidExitFurniture = furniture.Any(recipe => recipe.PlacedObjectIds(house.Features?.PortalDestinations).Contains(house.ExitPortalObjectId) &&
            (recipe.ObjectId != house.ExitPortalObjectId || (recipe.HotspotGroup != ConstructionFurnitureGroup.GardenCentrepiece &&
             recipe.HotspotGroup != ConstructionFurnitureGroup.FormalGardenCentrepiece)));
        if (HasDuplicateIds(houseObjects) || reservedObjects.Any(furnitureObjects.Contains) || reservedObjects.Any(sceneMarkers.Contains) ||
            furnitureObjects.Any(sceneMarkers.Contains) || furnitureObjects.Contains(house.GardenCentrepieceObjectId) ||
            sceneMarkers.Contains(house.ExitPortalObjectId) || invalidCentrepieceMarker || invalidExitFurniture)
            throw new InvalidOperationException("Construction object IDs conflict between portals, furniture, and scene markers.");
    }

    private static ConstructionFurnitureDefinition CreateFurniture(Hagalaz.Data.Entities.SkillsConstructionFurnitureDefinition recipe)
    {
        var content = JsonSerializer.Deserialize<ConstructionFurnitureContent>(recipe.ContentJson)
            ?? throw new InvalidOperationException($"The Construction furniture content '{recipe.FurnitureKey}' is invalid.");

        var nails = recipe.NailItemIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(value =>
            ushort.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var itemId) ? (int)itemId : 0).ToImmutableArray();
        var ingredients = recipe.Ingredients.OrderBy(ingredient => ingredient.Order)
            .Select(ingredient => new ConstructionIngredient(ingredient.ItemId, ingredient.Count)).ToImmutableArray();
        var definition = new ConstructionFurnitureDefinition(new ConstructionFurnitureKey(recipe.FurnitureKey), recipe.PlacedObjectId,
            recipe.PreviewItemId, recipe.RequiredLevel, ingredients,
            nails, recipe.NailCount, recipe.HammerItemId, recipe.SawItemId, (double)recipe.Experience,
            new ConstructionFurnitureGroup(recipe.HotspotGroup),
            content with { SupplyItemIds = content.SupplyItemIds.IsDefault ? [] : content.SupplyItemIds },
            recipe.PredecessorKey is null ? null : new ConstructionFurnitureKey(recipe.PredecessorKey),
            recipe.FlatpackItemId, recipe.FlatpackLevelLimit, recipe.RequiredCookingLevel, recipe.CompanionObjectId);
        definition.Validate();
        return definition;
    }

    private static bool HasDuplicateIds(IEnumerable<int> ids)
    {
        var seen = new HashSet<int>();
        return !ids.All(seen.Add);
    }

    private static bool IsValidProgression(ImmutableArray<ConstructionLevelLimit> progression, int initialLimit, int maximumLimit)
    {
        if (progression.IsEmpty)
            return false;

        var ordered = progression.OrderBy(entry => entry.RequiredLevel).ToArray();
        var previousLimit = initialLimit;
        for (var index = 0; index < ordered.Length; index++)
        {
            var entry = ordered[index];
            if (entry.RequiredLevel is < 1 or > 99 || entry.Limit < previousLimit || entry.Limit > maximumLimit ||
                index > 0 && ordered[index - 1].RequiredLevel == entry.RequiredLevel)
                return false;

            previousLimit = entry.Limit;
        }

        return true;
    }

    private static ConstructionProgression ParseProgression(Hagalaz.Data.Entities.SkillsConstructionProgressionDefinition row)
    {
        var progression = new ConstructionProgression(row.HousePrice, row.InitialPlotWidth, row.InitialRoomLimit,
            JsonSerializer.Deserialize<ConstructionLevelLimit[]>(row.PlotWidthsJson)?.ToImmutableArray() ?? [],
            JsonSerializer.Deserialize<ConstructionLevelLimit[]>(row.RoomLimitsJson)?.ToImmutableArray() ?? []);
        if (progression.HousePrice <= 0 || progression.InitialPlotWidth is < 1 or > 7 ||
            progression.InitialRoomLimit is < 1 or > PlayerOwnedHousePlan.MaximumRoomCount ||
            !IsValidProgression(progression.PlotWidths, progression.InitialPlotWidth, 7) ||
            !IsValidProgression(progression.RoomLimits, progression.InitialRoomLimit, PlayerOwnedHousePlan.MaximumRoomCount))
            throw new InvalidOperationException("The Construction progression definition is invalid.");

        return progression;
    }

    private static ImmutableArray<ConstructionRoomDefinition> ParseRooms(IEnumerable<Hagalaz.Data.Entities.SkillsConstructionRoomDefinition> rows)
    {
        foreach (var row in rows)
        {
            if (row.RequiredLevel is < 1 or > 99 || row.CoinCost <= 0)
                throw new InvalidOperationException($"The Construction room definition '{row.RoomKey}' is invalid.");

            var hasAllTemplateFields = row.DisplayName is not null && row.TemplateSourceX is not null && row.TemplateSourceY is not null;
            var hasNoTemplateFields = row.DisplayName is null && row.TemplateSourceX is null && row.TemplateSourceY is null;
            if (!hasAllTemplateFields && !hasNoTemplateFields)
                throw new InvalidOperationException($"The Construction room template definition '{row.RoomKey}' is incomplete.");
        }

        var rooms = rows.Where(row => row.DisplayName is not null).Select(row =>
        {
            if (string.IsNullOrWhiteSpace(row.DisplayName) || row.TemplateSourceX is < 232 or > 239 ||
                row.TemplateSourceY is < 633 or > 639)
                throw new InvalidOperationException($"The Construction room template definition '{row.RoomKey}' is invalid.");
            return new ConstructionRoomDefinition(new ConstructionRoomKey(row.RoomKey), row.DisplayName,
                row.TemplateSourceX!.Value, row.TemplateSourceY!.Value, row.RequiredLevel, row.CoinCost);
        }).ToImmutableArray();
        if (rooms.IsEmpty || rooms.Select(room => (room.SourceX, room.SourceY)).Distinct().Count() != rooms.Length)
            throw new InvalidOperationException("The Construction room template definitions are invalid.");

        return rooms;
    }

    private static ImmutableArray<ConstructionFurnitureDefinition> ParseFurniture(
        IEnumerable<Hagalaz.Data.Entities.SkillsConstructionFurnitureDefinition> rows) => rows.Select(CreateFurniture).ToImmutableArray();

    private static ConstructionHouseContent ParseHouseContent(string json)
    {
        var content = JsonSerializer.Deserialize<ConstructionHouseContent>(json)
            ?? throw new InvalidOperationException("The Construction house content definition is invalid.");
        if (content.DoorwayObjectIds.IsDefaultOrEmpty || string.IsNullOrWhiteSpace(content.StarterRoomKey.Value) ||
            content.Features is not { } features || features.Fireplace is null || features.ChapelLamp is null ||
            features.Lectern is null || features.StudyCrystal is null || features.JunkRepairs.IsDefaultOrEmpty ||
            features.BedroomAppearance is null || features.PortalDestinations.IsDefaultOrEmpty)
            throw new InvalidOperationException("The Construction house content definition is incomplete.");
        return content;
    }

    private static ConstructionKitchenContent ParseKitchenContent(string json)
    {
        var content = JsonSerializer.Deserialize<ConstructionKitchenContent>(json)
            ?? throw new InvalidOperationException("The Construction kitchen content definition is invalid.");
        return content;
    }

}
