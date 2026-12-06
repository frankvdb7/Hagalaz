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

public sealed class ConstructionCatalog(IServiceScopeFactory scopeFactory) : IConstructionCatalog, IStartupService
{
    public ConstructionProgression Progression { get; private set; } = null!;
    public ConstructionKitchenContent KitchenContent { get; private set; } = null!;
    public ImmutableArray<int> KitchenItemScriptIds { get; private set; } = [];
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
        var (kitchenContent, kitchenItemScriptIds) = ParseKitchenContent(kitchenContentRow.ContentJson);
        var rooms = ParseRooms(roomRows);
        var furniture = ParseFurniture(furnitureRows);
        ValidateFurnitureContents(furniture);
        var objectService = scope.ServiceProvider.GetRequiredService<IGameObjectService>();
        var alternateObjectIds = furniture.SelectMany(recipe => new[]
                { recipe.CompanionObjectId, recipe.Content!.LitObjectId, recipe.Content.RugCornerObjectId })
            .Where(id => id > 0).Distinct().ToArray();
        if (alternateObjectIds.Length > 0)
        {
            var objectDefinitions = await objectService.FindGameObjectDefinitionsByIdsAsync(alternateObjectIds, cancellationToken);
            if (alternateObjectIds.Any(id => !objectDefinitions.TryGetValue(id, out var definition) ||
                    string.IsNullOrWhiteSpace(definition.Name) || string.Equals(definition.Name, "null", StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A Construction furniture definition references an unknown game object.");
        }

        var placedObjectIds = furniture.SelectMany(recipe => recipe.PlacedObjectIds()).ToArray();
        var placedObjectIdSet = placedObjectIds.ToHashSet();
        var litObjectIds = furniture.Where(recipe => recipe.HotspotGroup == ConstructionFurnitureGroup.Fireplace)
            .Select(recipe => recipe.Content!.LitObjectId).ToArray();
        if (HasDuplicateIds(litObjectIds) || litObjectIds.Any(placedObjectIdSet.Contains))
            throw new InvalidOperationException("A Construction fireplace references a conflicting lit object ID.");
        if (furniture.Where(recipe => recipe.HotspotGroup == ConstructionFurnitureGroup.KitchenBarrel)
            .Any(recipe => !kitchenContent.Drinks.Any(drink => drink.ItemId == recipe.Content!.BarrelDrinkId)))
            throw new InvalidOperationException("A Construction barrel references an item without a configured house drink effect.");
        var productItems = furniture.Select(recipe => recipe.PreviewItemId)
            .Concat(furniture.Select(recipe => recipe.FlatpackItemId).Where(id => id != 0));
        if (!furniture.Any(recipe => recipe.Key == ConstructionFurnitureKey.CrudeWoodenChair) || HasDuplicateIds(productItems) ||
            HasDuplicateIds(placedObjectIds))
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
        KitchenContent = kitchenContent;
        KitchenItemScriptIds = kitchenItemScriptIds;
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
        ValidateFurnitureProduct(recipe);
        ValidateFurnitureRequirements(recipe);
        ValidateFurnitureIngredients(recipe);
        var content = JsonSerializer.Deserialize<ConstructionFurnitureContent>(recipe.ContentJson)
            ?? throw new InvalidOperationException($"The Construction furniture content '{recipe.FurnitureKey}' is invalid.");
        ValidateFurniturePlacement(recipe);
        ValidateFlatpack(recipe);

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

    private static void ValidateFurnitureProduct(Hagalaz.Data.Entities.SkillsConstructionFurnitureDefinition recipe)
    {
        if (recipe.PlacedObjectId <= 0 || recipe.PreviewItemId == 0 || recipe.Experience <= 0 ||
            string.IsNullOrWhiteSpace(recipe.HotspotGroup))
            throw new InvalidOperationException($"The Construction furniture product '{recipe.FurnitureKey}' is invalid.");
    }

    private static void ValidateFurnitureRequirements(Hagalaz.Data.Entities.SkillsConstructionFurnitureDefinition recipe)
    {
        if (recipe.RequiredLevel is < 1 or > 99 || recipe.RequiredCookingLevel > 99 ||
            recipe.HammerItemId == 0 || recipe.SawItemId == 0)
            throw new InvalidOperationException($"The Construction requirements for '{recipe.FurnitureKey}' are invalid.");
    }

    private static void ValidateFurnitureIngredients(Hagalaz.Data.Entities.SkillsConstructionFurnitureDefinition recipe)
    {
        if (recipe.Ingredients.Count == 0 || recipe.Ingredients.Any(ingredient => ingredient.ItemId == 0 || ingredient.Count == 0))
            throw new InvalidOperationException($"The Construction ingredients for '{recipe.FurnitureKey}' are invalid.");
    }

    private static void ValidateFurniturePlacement(Hagalaz.Data.Entities.SkillsConstructionFurnitureDefinition recipe)
    {
        if (recipe.CompanionObjectId < 0)
            throw new InvalidOperationException($"The Construction placement for '{recipe.FurnitureKey}' is invalid.");
    }

    private static void ValidateFlatpack(Hagalaz.Data.Entities.SkillsConstructionFurnitureDefinition recipe)
    {
        if (recipe.FlatpackLevelLimit > 99 || recipe.FlatpackItemId != 0 &&
            (recipe.FlatpackLevelLimit != 0 || recipe.PredecessorKey is not null))
            throw new InvalidOperationException($"The Construction flatpack definition for '{recipe.FurnitureKey}' is invalid.");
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
            return new ConstructionRoomDefinition(new ConstructionRoomKey(row.RoomKey),
                new ConstructionRoomTemplate(row.DisplayName, row.TemplateSourceX!.Value, row.TemplateSourceY!.Value),
                row.RequiredLevel, row.CoinCost);
        }).ToImmutableArray();
        if (rooms.IsEmpty || !rooms.Any(room => room.Key == ConstructionRoomKey.Garden) ||
            rooms.Select(room => (room.SourceX, room.SourceY)).Distinct().Count() != rooms.Length)
            throw new InvalidOperationException("The Construction room template definitions are invalid.");

        return rooms;
    }

    private static ImmutableArray<ConstructionFurnitureDefinition> ParseFurniture(
        IEnumerable<Hagalaz.Data.Entities.SkillsConstructionFurnitureDefinition> rows) => rows.Select(CreateFurniture).ToImmutableArray();

    private static void ValidateFurnitureContents(ImmutableArray<ConstructionFurnitureDefinition> furniture)
    {
        foreach (var recipe in furniture)
        {
            var content = recipe.Content!;
            ValidateFurnitureSupplyItems(recipe, content);
            ValidateFurnitureSpecialObject(recipe, content, ConstructionFurnitureGroup.KitchenBarrel, content.BarrelDrinkId, "barrel drink");
            ValidateFurnitureSpecialObject(recipe, content, ConstructionFurnitureGroup.Fireplace, content.LitObjectId, "lit object");
            ValidateFurnitureSpecialObject(recipe, content, ConstructionFurnitureGroup.Rug, content.RugCornerObjectId, "rug corner object");
            if (content.SupportsKettle && recipe.HotspotGroup != ConstructionFurnitureGroup.KitchenStove)
                throw new InvalidOperationException($"The kettle behavior on '{recipe.Key}' requires a kitchen stove.");
            if (content.ProductCategory is not null && string.IsNullOrWhiteSpace(content.ProductCategory))
                throw new InvalidOperationException($"The product category for '{recipe.Key}' is invalid.");
        }

        foreach (var group in furniture.Where(recipe => recipe.Content!.ProductCategory is not null)
                     .GroupBy(recipe => recipe.HotspotGroup))
            if (group.Select(recipe => recipe.Content!.ProductCategory).Distinct(StringComparer.Ordinal).Count() != 1)
                throw new InvalidOperationException($"Construction furniture group '{group.Key}' has inconsistent product categories.");
    }

    private static void ValidateFurnitureSupplyItems(ConstructionFurnitureDefinition recipe, ConstructionFurnitureContent content)
    {
        if (content.SupplyItemIds.Any(id => id <= 0) || HasDuplicateIds(content.SupplyItemIds))
            throw new InvalidOperationException($"The supply item IDs for '{recipe.Key}' are invalid.");
    }

    private static void ValidateFurnitureSpecialObject(ConstructionFurnitureDefinition recipe, ConstructionFurnitureContent content,
        ConstructionFurnitureGroup group, int objectId, string description)
    {
        if (objectId < 0 || (objectId > 0) != (recipe.HotspotGroup == group))
            throw new InvalidOperationException($"The {description} for '{recipe.Key}' does not match its furniture group.");
    }

    private static (ConstructionKitchenContent Content, ImmutableArray<int> ItemIds) ParseKitchenContent(string json)
    {
        var content = JsonSerializer.Deserialize<ConstructionKitchenContent>(json)
            ?? throw new InvalidOperationException("The Construction kitchen content definition is invalid.");
        var tea = content.Tea ?? throw new InvalidOperationException("The Construction tea definition is missing.");
        if (content.BeerGlassItemId <= 0)
            throw new InvalidOperationException("The Construction beer glass item ID is invalid.");
        ValidateDrinks(content);
        ValidateTea(tea);

        var itemIds = GetKitchenItemScriptIds(content).ToImmutableArray();
        if (HasDuplicateIds(itemIds) || itemIds.Contains(tea.MilkItemId) || itemIds.Contains(tea.BucketItemId) ||
            tea.MilkItemId == tea.BucketItemId)
            throw new InvalidOperationException("The Construction kitchen content contains conflicting item identities.");

        return (content, itemIds.Order().ToImmutableArray());
    }

    private static void ValidateDrinks(ConstructionKitchenContent content)
    {
        if (content.Drinks.IsDefaultOrEmpty)
            throw new InvalidOperationException("The Construction kitchen content definition is invalid.");

        foreach (var drink in content.Drinks)
        {
            if (drink.ItemId <= 0 || drink.EmptyContainerItemId <= 0)
                throw new InvalidOperationException($"The Construction drink definition '{drink.ItemId}' has an invalid item ID.");
            if (drink.SkillId < 0 || drink.SkillId >= StatisticsConstants.SkillsCount)
                throw new InvalidOperationException($"The Construction drink '{drink.ItemId}' has an invalid skill ID.");
            if (drink.FlatBoost < 0 || drink.PercentBoost < 0 || drink.AttackDrain < 0 || drink.AttackDrainPercent < 0 ||
                drink.StrengthDrain < 0 || drink.Healing < 0)
                throw new InvalidOperationException($"The Construction drink effects for item '{drink.ItemId}' are invalid.");
            if (drink.EmptyContainerItemId != content.BeerGlassItemId)
                throw new InvalidOperationException($"The Construction drink '{drink.ItemId}' has an unexpected empty container.");
        }
    }

    private static void ValidateTea(ConstructionTeaDefinition tea)
    {
        if (tea.KettleItemId <= 0 || tea.FullKettleItemId <= 0 || tea.HotKettleItemId <= 0 || tea.LeavesItemId <= 0 ||
            tea.MilkItemId <= 0 || tea.BucketItemId <= 0)
            throw new InvalidOperationException("The Construction tea item IDs are invalid.");
        if (tea.CookingLevel is < 1 or > 99 || tea.BrewingExperience <= 0 || tea.BoilTicks <= 0)
            throw new InvalidOperationException("The Construction tea requirements are invalid.");
        if (tea.Teapots.IsDefaultOrEmpty || tea.Cups.IsDefaultOrEmpty)
            throw new InvalidOperationException("The Construction tea pot and cup definitions are required.");
        foreach (var pot in tea.Teapots)
            ValidateTeapot(pot);
        foreach (var cup in tea.Cups)
            ValidateTeaCup(cup);
    }

    private static void ValidateTeapot(ConstructionTeapotDefinition pot)
    {
        if (pot.EmptyItemId <= 0 || pot.WithLeavesItemId <= 0 || pot.TeaItemIds.IsDefaultOrEmpty || pot.TeaItemIds.Any(id => id <= 0))
            throw new InvalidOperationException($"The Construction teapot definition '{pot.EmptyItemId}' is invalid.");
    }

    private static void ValidateTeaCup(ConstructionTeaCupDefinition cup)
    {
        if (cup.EmptyItemId <= 0 || cup.PlainItemId <= 0 || cup.MilkyItemId <= 0 || cup.ConstructionBoost <= 0)
            throw new InvalidOperationException($"The Construction tea cup definition '{cup.EmptyItemId}' is invalid.");
    }

    private static IEnumerable<int> GetKitchenItemScriptIds(ConstructionKitchenContent content)
    {
        yield return content.BeerGlassItemId;
        foreach (var drink in content.Drinks)
            yield return drink.ItemId;

        var tea = content.Tea;
        yield return tea.KettleItemId;
        yield return tea.FullKettleItemId;
        yield return tea.HotKettleItemId;
        yield return tea.LeavesItemId;
        foreach (var pot in tea.Teapots)
        {
            yield return pot.EmptyItemId;
            yield return pot.WithLeavesItemId;
            foreach (var teaItemId in pot.TeaItemIds)
                yield return teaItemId;
        }

        foreach (var cup in tea.Cups)
        {
            yield return cup.EmptyItemId;
            yield return cup.PlainItemId;
            yield return cup.MilkyItemId;
        }
    }
}
