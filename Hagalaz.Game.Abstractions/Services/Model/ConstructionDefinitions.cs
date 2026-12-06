using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using System.Linq;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;

namespace Hagalaz.Game.Abstractions.Services.Model;

public readonly record struct ConstructionRoomKey(string Value)
{
    public static ConstructionRoomKey Garden => new("Garden");
    public override string ToString() => Value;
}

public readonly record struct ConstructionFurnitureKey(string Value)
{
    public static ConstructionFurnitureKey CrudeWoodenChair => new("CrudeWoodenChair");
    public override string ToString() => Value;
}

public readonly record struct ConstructionFurnitureGroup(string Value)
{
    public static ConstructionFurnitureGroup Chair => new("Chair");
    public static ConstructionFurnitureGroup DiningBench => new("DiningBench");
    public static ConstructionFurnitureGroup Fireplace => new("Fireplace");
    public static ConstructionFurnitureGroup KitchenBarrel => new("KitchenBarrel");
    public static ConstructionFurnitureGroup KitchenSink => new("KitchenSink");
    public static ConstructionFurnitureGroup KitchenStove => new("KitchenStove");
    public static ConstructionFurnitureGroup Rug => new("Rug");
    public override string ToString() => Value;
}

public sealed record ConstructionRoomTemplate(string DisplayName, int SourceX, int SourceY);

public readonly record struct ConstructionWorldPosition(int X, int Y, int Z, int Dimension);

public sealed record ConstructionHouseContent(ConstructionWorldPosition Entrance, int EntranceObjectId,
    ConstructionWorldPosition ReturnPosition, int ExitPortalObjectId, int GardenCentrepieceObjectId,
    ImmutableArray<int> DoorwayObjectIds)
{
    public static ConstructionHouseContent Revision742 { get; } = new(
        new ConstructionWorldPosition(2951, 3222, 0, 0), 15478,
        new ConstructionWorldPosition(2953, 3224, 0, 0), 13405, 15361, [15313, 15314]);

    public bool IsDoorwayObject(int objectId) => DoorwayObjectIds.Contains(objectId);
}

public sealed record ConstructionLevelLimit(int RequiredLevel, int Limit);

public sealed record ConstructionProgression(int HousePrice, int InitialPlotWidth, int InitialRoomLimit,
    ImmutableArray<ConstructionLevelLimit> PlotWidths, ImmutableArray<ConstructionLevelLimit> RoomLimits)
{
    public int PlotWidthAt(int level) => PlotWidths.Where(entry => entry.RequiredLevel <= level)
        .Select(entry => entry.Limit).DefaultIfEmpty(InitialPlotWidth).Max();

    public int RoomLimitAt(int level) => RoomLimits.Where(entry => entry.RequiredLevel <= level)
        .Select(entry => entry.Limit).DefaultIfEmpty(InitialRoomLimit).Max();
}

public sealed record ConstructionRoomDefinition(ConstructionRoomKey Key, ConstructionRoomTemplate Template, int RequiredLevel, int CoinCost)
{
    public ConstructionRoomDefinition(string key, string name, int requiredLevel, int coinCost, int sourceX, int sourceY)
        : this(new ConstructionRoomKey(key), new ConstructionRoomTemplate(name, sourceX, sourceY), requiredLevel, coinCost) { }
    public string Name => Template.DisplayName;
    public int SourceX => Template.SourceX;
    public int SourceY => Template.SourceY;
}

public sealed record ConstructionHotspotDefinition(ConstructionRoomKey RoomKey, string Key, ConstructionFurnitureGroup FurnitureGroup, int PrimaryMarkerId,
    int? CompanionMarkerId = null, int? CornerMarkerId = null)
{
    public ConstructionHotspotDefinition(string roomKey, string key, string furnitureGroup, int primaryMarkerId,
        int? companionMarkerId = null, int? cornerMarkerId = null)
        : this(new ConstructionRoomKey(roomKey), key, new ConstructionFurnitureGroup(furnitureGroup), primaryMarkerId,
            companionMarkerId, cornerMarkerId) { }

    public bool MatchesMarker(int id) => id == PrimaryMarkerId || id == CompanionMarkerId || id == CornerMarkerId;

    public bool HasAllMarkers(IEnumerable<int> markerIds)
    {
        var available = markerIds.ToHashSet();
        return MarkerIds().All(available.Contains);
    }

    public IEnumerable<int> MarkerIds()
    {
        yield return PrimaryMarkerId;
        if (CompanionMarkerId is { } companion)
            yield return companion;
        if (CornerMarkerId is { } corner)
            yield return corner;
    }
}

public sealed record ConstructionIngredient(int ItemId, int Count);

public sealed record ConstructionFurnitureContent(ImmutableArray<int> SupplyItemIds, int BarrelDrinkId = 0,
    int LitObjectId = 0, int RugCornerObjectId = 0, string? ProductCategory = null, bool SupportsKettle = false);

public sealed record ConstructionDrinkDefinition(int ItemId, int EmptyContainerItemId, int SkillId, int FlatBoost = 0,
    int PercentBoost = 0, int AttackDrain = 0, int AttackDrainPercent = 0, int StrengthDrain = 0, int Healing = 0);

public sealed record ConstructionTeapotDefinition(int EmptyItemId, int WithLeavesItemId, ImmutableArray<int> TeaItemIds);

public sealed record ConstructionTeaCupDefinition(int EmptyItemId, int PlainItemId, int MilkyItemId, int ConstructionBoost)
{
    public void Validate()
    {
        if (EmptyItemId <= 0 || PlainItemId <= 0 || MilkyItemId <= 0 || ConstructionBoost <= 0)
            throw new InvalidOperationException($"The Construction tea cup definition '{EmptyItemId}' is invalid.");
    }
}

public sealed record ConstructionTeaDefinition(int KettleItemId, int FullKettleItemId, int HotKettleItemId,
    int LeavesItemId, int MilkItemId, int BucketItemId, int CookingLevel, int BrewingExperience, int BoilTicks,
    ImmutableArray<ConstructionTeapotDefinition> Teapots, ImmutableArray<ConstructionTeaCupDefinition> Cups)
{
    public void Validate()
    {
        if (KettleItemId <= 0 || FullKettleItemId <= 0 || HotKettleItemId <= 0 || LeavesItemId <= 0 ||
            MilkItemId <= 0 || BucketItemId <= 0 || CookingLevel is < 1 or > 99 || BrewingExperience <= 0 || BoilTicks <= 0 ||
            Teapots.IsDefaultOrEmpty || Cups.IsDefaultOrEmpty)
            throw new InvalidOperationException("The Construction tea definition is invalid.");

        foreach (var pot in Teapots)
            if (pot.EmptyItemId <= 0 || pot.WithLeavesItemId <= 0 || pot.TeaItemIds.IsDefaultOrEmpty || pot.TeaItemIds.Any(id => id <= 0))
                throw new InvalidOperationException($"The Construction teapot definition '{pot.EmptyItemId}' is invalid.");

        foreach (var cup in Cups)
            cup.Validate();

        var itemIds = GetScriptItemIds().ToArray();
        if (itemIds.Any(id => id <= 0) || itemIds.Distinct().Count() != itemIds.Length ||
            itemIds.Contains(MilkItemId) || itemIds.Contains(BucketItemId) || MilkItemId == BucketItemId)
            throw new InvalidOperationException("The Construction tea content contains conflicting item identities.");
    }

    internal IEnumerable<int> GetScriptItemIds()
    {
        yield return KettleItemId;
        yield return FullKettleItemId;
        yield return HotKettleItemId;
        yield return LeavesItemId;
        foreach (var pot in Teapots)
        {
            yield return pot.EmptyItemId;
            yield return pot.WithLeavesItemId;
            foreach (var teaItemId in pot.TeaItemIds)
                yield return teaItemId;
        }

        foreach (var cup in Cups)
        {
            yield return cup.EmptyItemId;
            yield return cup.PlainItemId;
            yield return cup.MilkyItemId;
        }
    }
}

public sealed record ConstructionKitchenContent(int BeerGlassItemId, ImmutableArray<ConstructionDrinkDefinition> Drinks,
    ConstructionTeaDefinition Tea)
{
    public void Validate()
    {
        if (BeerGlassItemId <= 0 || Drinks.IsDefaultOrEmpty || Tea is null)
            throw new InvalidOperationException("The Construction kitchen content definition is invalid.");

        Tea.Validate();
        foreach (var drink in Drinks)
        {
            if (drink.ItemId <= 0 || drink.EmptyContainerItemId != BeerGlassItemId ||
                drink.SkillId < 0 || drink.SkillId >= StatisticsConstants.SkillsCount ||
                drink.FlatBoost < 0 || drink.PercentBoost < 0 || drink.AttackDrain < 0 || drink.AttackDrainPercent < 0 ||
                drink.StrengthDrain < 0 || drink.Healing < 0)
                throw new InvalidOperationException($"The Construction drink definition '{drink.ItemId}' is invalid.");
        }

        var itemIds = HouseKitchenScriptItemIds;
        if (itemIds.Distinct().Count() != itemIds.Length ||
            itemIds.Contains(Tea.MilkItemId) || itemIds.Contains(Tea.BucketItemId))
            throw new InvalidOperationException("The Construction kitchen content contains conflicting item identities.");
    }

    public ImmutableArray<int> HouseKitchenScriptItemIds => GetHouseKitchenScriptItemIds().Order().ToImmutableArray();

    private IEnumerable<int> GetHouseKitchenScriptItemIds()
    {
        yield return BeerGlassItemId;
        foreach (var drink in Drinks)
            yield return drink.ItemId;
        foreach (var itemId in Tea.GetScriptItemIds())
            yield return itemId;
    }
}

public sealed record ConstructionFurnitureDefinition(ConstructionFurnitureKey Key, int ObjectId, int PreviewItemId, int RequiredLevel,
    ImmutableArray<ConstructionIngredient> Ingredients, ImmutableArray<int> NailItemIds, int NailCount, int HammerItemId, int SawItemId,
    double BaseExperience, ConstructionFurnitureGroup HotspotGroup, ConstructionFurnitureKey? PredecessorKey = null,
    int FlatpackItemId = 0, int FlatpackLevelLimit = 0, int RequiredCookingLevel = 0, int CompanionObjectId = 0,
    ConstructionFurnitureContent? Content = null)
{
    public ConstructionFurnitureDefinition(string Key, int ObjectId, int PreviewItemId, int RequiredLevel,
        ImmutableArray<ConstructionIngredient> Ingredients, ImmutableArray<int> NailItemIds, int NailCount, int HammerItemId, int SawItemId,
        double BaseExperience, string HotspotGroup = "Chair", string? PredecessorKey = null,
        int FlatpackItemId = 0, int FlatpackLevelLimit = 0, int RequiredCookingLevel = 0, int CompanionObjectId = 0,
        ConstructionFurnitureContent? Content = null)
        : this(new ConstructionFurnitureKey(Key), ObjectId, PreviewItemId, RequiredLevel, Ingredients, NailItemIds, NailCount,
            HammerItemId, SawItemId, BaseExperience, new ConstructionFurnitureGroup(HotspotGroup),
            PredecessorKey is null ? null : new ConstructionFurnitureKey(PredecessorKey), FlatpackItemId, FlatpackLevelLimit,
            RequiredCookingLevel, CompanionObjectId, Content) { }

    public int RugCornerObjectId => Content?.RugCornerObjectId ?? 0;

    public void Validate()
    {
        if (ObjectId <= 0 || PreviewItemId == 0 || BaseExperience <= 0 || string.IsNullOrWhiteSpace(HotspotGroup.Value))
            throw new InvalidOperationException($"The Construction furniture product '{Key}' is invalid.");
        if (RequiredLevel is < 1 or > 99 || RequiredCookingLevel > 99 || HammerItemId == 0 || SawItemId == 0)
            throw new InvalidOperationException($"The Construction requirements for '{Key}' are invalid.");
        if (Ingredients.IsDefaultOrEmpty || Ingredients.Any(ingredient => ingredient.ItemId == 0 || ingredient.Count == 0))
            throw new InvalidOperationException($"The Construction ingredients for '{Key}' are invalid.");
        if (CompanionObjectId < 0)
            throw new InvalidOperationException($"The Construction placement for '{Key}' is invalid.");
        if (FlatpackLevelLimit > 99 || FlatpackItemId != 0 && (FlatpackLevelLimit != 0 || PredecessorKey is not null))
            throw new InvalidOperationException($"The Construction flatpack definition for '{Key}' is invalid.");
        if ((NailCount == 0) != NailItemIds.IsEmpty || NailItemIds.Contains(0) ||
            Ingredients.Any(ingredient => NailItemIds.Contains(ingredient.ItemId)) || NailItemIds.Distinct().Count() != NailItemIds.Length)
            throw new InvalidOperationException($"The Construction furniture definition '{Key}' has invalid nail item IDs.");

        var content = Content ?? throw new InvalidOperationException($"The Construction furniture content '{Key}' is invalid.");
        if (content.SupplyItemIds.Any(id => id <= 0) || content.SupplyItemIds.Distinct().Count() != content.SupplyItemIds.Length)
            throw new InvalidOperationException($"The supply item IDs for '{Key}' are invalid.");
        if (content.BarrelDrinkId < 0 || (content.BarrelDrinkId > 0) != (HotspotGroup == ConstructionFurnitureGroup.KitchenBarrel) ||
            content.LitObjectId < 0 || (content.LitObjectId > 0) != (HotspotGroup == ConstructionFurnitureGroup.Fireplace) ||
            content.RugCornerObjectId < 0 || (content.RugCornerObjectId > 0) != (HotspotGroup == ConstructionFurnitureGroup.Rug))
            throw new InvalidOperationException($"The Construction furniture content for '{Key}' does not match its furniture group.");
        if (content.SupportsKettle && HotspotGroup != ConstructionFurnitureGroup.KitchenStove)
            throw new InvalidOperationException($"The kettle behavior on '{Key}' requires a kitchen stove.");
        if (content.ProductCategory is not null && string.IsNullOrWhiteSpace(content.ProductCategory))
            throw new InvalidOperationException($"The product category for '{Key}' is invalid.");
    }

    public IEnumerable<int> PlacedObjectIds()
    {
        yield return ObjectId;
        if (CompanionObjectId > 0)
            yield return CompanionObjectId;
        if (RugCornerObjectId > 0)
            yield return RugCornerObjectId;
    }
}
