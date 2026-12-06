using System.Collections.Immutable;
using System.Collections.Generic;
using System.Linq;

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

public sealed record ConstructionTeaCupDefinition(int EmptyItemId, int PlainItemId, int MilkyItemId, int ConstructionBoost);

public sealed record ConstructionTeaDefinition(int KettleItemId, int FullKettleItemId, int HotKettleItemId,
    int LeavesItemId, int MilkItemId, int BucketItemId, int CookingLevel, int BrewingExperience, int BoilTicks,
    ImmutableArray<ConstructionTeapotDefinition> Teapots, ImmutableArray<ConstructionTeaCupDefinition> Cups);

public sealed record ConstructionKitchenContent(int BeerGlassItemId, ImmutableArray<ConstructionDrinkDefinition> Drinks,
    ConstructionTeaDefinition Tea)
{
    public ImmutableArray<int> HouseKitchenItemScriptIds => GetHouseKitchenItemScriptIds().Order().ToImmutableArray();

    private IEnumerable<int> GetHouseKitchenItemScriptIds()
    {
        yield return BeerGlassItemId;
        foreach (var drink in Drinks)
            yield return drink.ItemId;

        var tea = Tea;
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

    public IEnumerable<int> PlacedObjectIds()
    {
        yield return ObjectId;
        if (CompanionObjectId > 0)
            yield return CompanionObjectId;
        if (RugCornerObjectId > 0)
            yield return RugCornerObjectId;
    }
}
