using System;
using System.Collections.Immutable;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;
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
    public static ConstructionFurnitureGroup Throne => new("Throne");
    public static ConstructionFurnitureGroup StudyCrystal => new("StudyCrystal");
    public static ConstructionFurnitureGroup StudyLectern => new("StudyLectern");
    public static ConstructionFurnitureGroup StudyChart => new("StudyChart");
    public static ConstructionFurnitureGroup StudyTelescope => new("StudyTelescope");
    public static ConstructionFurnitureGroup PortalFrame => new("PortalFrame");
    public static ConstructionFurnitureGroup PortalFocus => new("PortalFocus");
    public static ConstructionFurnitureGroup DiningTable => new("DiningTable");
    public static ConstructionFurnitureGroup Fireplace => new("Fireplace");
    public static ConstructionFurnitureGroup KitchenBarrel => new("KitchenBarrel");
    public static ConstructionFurnitureGroup KitchenShelf => new("KitchenShelf");
    public static ConstructionFurnitureGroup KitchenSink => new("KitchenSink");
    public static ConstructionFurnitureGroup KitchenStove => new("KitchenStove");
    public static ConstructionFurnitureGroup KitchenTable => new("KitchenTable");
    public static ConstructionFurnitureGroup Bookcase => new("Bookcase");
    public static ConstructionFurnitureGroup CapeRack => new("CapeRack");
    public static ConstructionFurnitureGroup FancyDressBox => new("FancyDressBox");
    public static ConstructionFurnitureGroup ArmourCase => new("ArmourCase");
    public static ConstructionFurnitureGroup MagicWardrobe => new("MagicWardrobe");
    public static ConstructionFurnitureGroup ToyBox => new("ToyBox");
    public static ConstructionFurnitureGroup TreasureChest => new("TreasureChest");
    public static ConstructionFurnitureGroup Wardrobe => new("Wardrobe");
    public static ConstructionFurnitureGroup Dresser => new("Dresser");
    public static ConstructionFurnitureGroup Clock => new("Clock");
    public static ConstructionFurnitureGroup ClockmakingBench => new("ClockmakingBench");
    public static ConstructionFurnitureGroup WorkshopRepair => new("WorkshopRepair");
    public static ConstructionFurnitureGroup Rug => new("Rug");
    public static ConstructionFurnitureGroup ChapelRug => new("ChapelRug");
    public static ConstructionFurnitureGroup ChapelLamp => new("ChapelLamp");
    public static ConstructionFurnitureGroup ChapelAltar => new("ChapelAltar");
    public static ConstructionFurnitureGroup HallStairsOrRug => new("HallStairsOrRug");
    public static ConstructionFurnitureGroup GardenCentrepiece => new("GardenCentrepiece");
    public static ConstructionFurnitureGroup FormalGardenCentrepiece => new("FormalGardenCentrepiece");
    public static ConstructionFurnitureGroup FormalGardenHedge => new("FormalGardenHedge");
    public override string ToString() => Value;
}

public readonly record struct ConstructionRoomGridPosition(int X, int Y, int Floor);

public readonly record struct ConstructionWorldPosition(int X, int Y, int Z, int Dimension);

public sealed record ConstructionHouseContent(ConstructionWorldPosition Entrance, int EntranceObjectId,
    ConstructionWorldPosition ReturnPosition, int ExitPortalObjectId, int GardenCentrepieceObjectId,
    ImmutableArray<int> DoorwayObjectIds, ConstructionRoomKey StarterRoomKey, ConstructionRoomGridPosition StarterRoomPosition,
    ConstructionFeatureContent? Features = null)
{
    public bool IsDoorwayObject(int objectId) => DoorwayObjectIds.Contains(objectId);

    public HousePortalDestination? FindPortalDestination(string key) =>
        Features is { PortalDestinations.IsDefaultOrEmpty: false }
            ? Features.PortalDestinations.FirstOrDefault(destination => destination.Key == key)
            : null;
}

public sealed record ConstructionFireplaceContent(int LogItemId, int Experience, int BurnTicks);

public sealed record ConstructionChapelLampContent(int IncenseItemId, int BurnTicks);

public sealed record ConstructionLecternTeleportOption(int SpellButtonId, int TabletItemId, int RequiredEagleTier);

public sealed record ConstructionLecternEnchantOption(MagicMiscSpellId SpellId, int TabletItemId, int RequiredDemonTier);

public sealed record ConstructionLecternContent(int SoftClayItemId,
    ImmutableArray<ConstructionLecternTeleportOption> TeleportTablets,
    ImmutableArray<ConstructionLecternEnchantOption> EnchantTablets);

public sealed record ConstructionStaffElement(string Name, int RuneItemId);

public sealed record ConstructionStaffFamily(int RuneCost, ImmutableArray<int> StaffItemIds);

public sealed record ConstructionStudyCrystalContent(ImmutableArray<ConstructionStaffElement> Elements,
    ImmutableArray<ConstructionStaffFamily> StaffFamilies);

public sealed record ConstructionWeightedRepairResult(int ItemId, int UpperRoll);

public sealed record ConstructionJunkRepairRule(int DamagedItemId, int MinimumRepairTier, int SkillId, int Experience,
    ImmutableArray<ConstructionWeightedRepairResult> Results);

public sealed record ConstructionBedroomAppearanceContent(ImmutableArray<int> Beards, ImmutableArray<int> MaleHair,
    ImmutableArray<int> FemaleHair, ImmutableArray<int> MaleHands, ImmutableArray<int> FemaleHands,
    ImmutableArray<int> MaleSleeves, ImmutableArray<int> FemaleSleeves, ImmutableArray<int> MaleTops,
    ImmutableArray<int> FemaleTops, ImmutableArray<int> MaleLegs, ImmutableArray<int> FemaleLegs);

public sealed record ConstructionFeatureContent(ConstructionFireplaceContent Fireplace,
    ConstructionChapelLampContent ChapelLamp, ConstructionLecternContent Lectern,
    ConstructionStudyCrystalContent StudyCrystal, ImmutableArray<ConstructionJunkRepairRule> JunkRepairs,
    ConstructionBedroomAppearanceContent BedroomAppearance,
    ImmutableArray<HousePortalDestination> PortalDestinations);

public sealed record ConstructionClockworkProduct(int ItemId, string Name);

public sealed record ConstructionTeleportDestination(string Name, int X, int Y, int Z = 0, int Distance = 2);

public sealed record ConstructionAppearanceOptions(int Beards = 0, int MaleHair = 0, int FemaleHair = 0,
    int HairColours = 0, int FemaleHairColours = 0, int ShoeColours = 0, int TopColours = 0, int LegColours = 0,
    bool HasHands = false, bool HasSleeves = false, bool HasTops = false, bool HasLegs = false);

public sealed record ConstructionLevelLimit(int RequiredLevel, int Limit);

public sealed record ConstructionProgression(int HousePrice, int InitialPlotWidth, int InitialRoomLimit,
    ImmutableArray<ConstructionLevelLimit> PlotWidths, ImmutableArray<ConstructionLevelLimit> RoomLimits)
{
    public int PlotWidthAt(int level) => PlotWidths.Where(entry => entry.RequiredLevel <= level)
        .Select(entry => entry.Limit).DefaultIfEmpty(InitialPlotWidth).Max();

    public int RoomLimitAt(int level) => RoomLimits.Where(entry => entry.RequiredLevel <= level)
        .Select(entry => entry.Limit).DefaultIfEmpty(InitialRoomLimit).Max();
}

public sealed record ConstructionRoomDefinition(ConstructionRoomKey Key, string Name, int SourceX, int SourceY, int RequiredLevel, int CoinCost);

public sealed record ConstructionHotspotDefinition(ConstructionRoomKey RoomKey, string Key, ConstructionFurnitureGroup FurnitureGroup, int PrimaryMarkerId,
    int? CompanionMarkerId = null, int? CornerMarkerId = null, ImmutableArray<int> AdditionalMarkerIds = default)
{
    public bool MatchesMarker(int id) => id == PrimaryMarkerId || id == CompanionMarkerId || id == CornerMarkerId ||
        (!AdditionalMarkerIds.IsDefaultOrEmpty && AdditionalMarkerIds.Contains(id));

    public bool HasAllMarkers(IEnumerable<int> markerIds)
    {
        var available = markerIds.ToHashSet();
        return MarkerIds().All(available.Contains);
    }

    public ConstructionHotspotDefinition ForFloor(int floor) => floor != 1 ? this : FurnitureGroup switch
    {
        var group when group == ConstructionFurnitureGroup.HallStairsOrRug =>
            this with { AdditionalMarkerIds = AdditionalMarkerIds.Select(id => id + 1).ToImmutableArray() },
        var group when group.Value == "ChapelWindow" =>
            this with { PrimaryMarkerId = PrimaryMarkerId - 2 },
        _ => this
    };

    public IEnumerable<int> AllFloorMarkerIds() => MarkerIds().Concat(ForFloor(1).MarkerIds()).Distinct();

    public IEnumerable<int> MarkerIds()
    {
        yield return PrimaryMarkerId;
        if (CompanionMarkerId is { } companion)
            yield return companion;
        if (CornerMarkerId is { } corner)
            yield return corner;
        if (!AdditionalMarkerIds.IsDefaultOrEmpty)
            foreach (var marker in AdditionalMarkerIds)
                yield return marker;
    }
}

public sealed record ConstructionIngredient(int ItemId, int Count);

public sealed record ConstructionFurnitureContent(ImmutableArray<int> SupplyItemIds, int BarrelDrinkId = 0,
    int LitObjectId = 0, [property: JsonPropertyName("RugCornerObjectId")] int CornerObjectId = 0,
    bool SupportsKettle = false, bool IsGardenPlant = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<ConstructionToolStorePiece> ToolStorePieces = default,
    bool BurnsIncense = false, double PrayerOfferingMultiplier = 0, int DownstairsObjectId = 0, bool IsDungeonEntrance = false,
    int OpenTrapdoorObjectId = 0, int OublietteLadderObjectId = 0, int ThroneRoomBenchObjectId = 0, int FirstDirectedPortalObjectId = 0,
    int RequiredRunecraftingLevel = 0, int OpenObjectId = 0, int StorageCapacity = 0, int MaxStaffRuneCost = 0,
    int LecternEagleTier = 0, int LecternDemonTier = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<ConstructionClockworkProduct> ClockworkProducts = default,
    int RepairTier = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] ImmutableArray<ConstructionTeleportDestination> TeleportDestinations = default,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ConstructionAppearanceOptions? AppearanceOptions = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? InteractionMessage = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FailMessage = null);

public sealed record ConstructionToolStorePiece(int ObjectId, ImmutableArray<int> ItemIds);

public sealed record ConstructionDrinkDefinition(int ItemId, int EmptyContainerItemId, int SkillId, int FlatBoost = 0,
    int PercentBoost = 0, int AttackDrain = 0, int AttackDrainPercent = 0, int StrengthDrain = 0, int Healing = 0);

public sealed record ConstructionTeapotDefinition(int EmptyItemId, int WithLeavesItemId, ImmutableArray<int> TeaItemIds);

public sealed record ConstructionTeaCupDefinition(int EmptyItemId, int PlainItemId, int MilkyItemId, int ConstructionBoost);

public sealed record ConstructionTeaDefinition(int KettleItemId, int FullKettleItemId, int HotKettleItemId,
    int LeavesItemId, int MilkItemId, int BucketItemId, int CookingLevel, int BrewingExperience, int BoilTicks,
    ImmutableArray<ConstructionTeapotDefinition> Teapots, ImmutableArray<ConstructionTeaCupDefinition> Cups);

public sealed record ConstructionKitchenContent(int BeerGlassItemId, ImmutableArray<ConstructionDrinkDefinition> Drinks,
    ConstructionTeaDefinition Tea);

public sealed record ConstructionFurnitureDefinition(ConstructionFurnitureKey Key, int ObjectId, int PreviewItemId, int RequiredLevel,
    ImmutableArray<ConstructionIngredient> Ingredients, ImmutableArray<int> NailItemIds, int NailCount, int HammerItemId, int SawItemId,
    double BaseExperience, ConstructionFurnitureGroup HotspotGroup, ConstructionFurnitureContent Content,
    ConstructionFurnitureKey? PredecessorKey = null, int FlatpackItemId = 0, int FlatpackLevelLimit = 0,
    int RequiredCookingLevel = 0, int CompanionObjectId = 0)
{
    public int CornerObjectId => Content?.CornerObjectId ?? 0;

    public bool IsSpiralStaircase => Content.DownstairsObjectId > 0 && Content.DownstairsObjectId == ObjectId;

    public bool FitsHotspot(ConstructionHotspotDefinition hotspot) =>
        HotspotGroup == hotspot.FurnitureGroup &&
        (hotspot.RoomKey.Value != "ThroneRoom" || HotspotGroup != ConstructionFurnitureGroup.DiningBench || Content.ThroneRoomBenchObjectId > 0);

    public int PlacedObjectIdFor(ConstructionHotspotDefinition hotspot, int markerId, int floor = 0, bool descends = false,
        HousePortalDestination? portal = null)
    {
        if (Content.DownstairsObjectId > 0)
            return !hotspot.AdditionalMarkerIds.IsDefaultOrEmpty && hotspot.AdditionalMarkerIds.Contains(markerId)
                ? (floor == 1 || descends ? Content.DownstairsObjectId : ObjectId) : 0;

        if (markerId == hotspot.PrimaryMarkerId)
        {
            if (portal is not null && Content.FirstDirectedPortalObjectId > 0)
                return Content.FirstDirectedPortalObjectId + portal.ModelOffset;
            if (hotspot.RoomKey.Value == "ThroneRoom" && Content.ThroneRoomBenchObjectId > 0)
                return Content.ThroneRoomBenchObjectId;
            return floor == -1 && Content.OublietteLadderObjectId > 0 ? Content.OublietteLadderObjectId : ObjectId;
        }
        if (markerId == hotspot.CornerMarkerId)
            return CornerObjectId;
        if (markerId == hotspot.CompanionMarkerId)
            return CompanionObjectId;
        if (hotspot.AdditionalMarkerIds.IsDefaultOrEmpty || Content.ToolStorePieces.IsDefaultOrEmpty)
            return 0;

        var index = hotspot.AdditionalMarkerIds.IndexOf(markerId);
        return index >= 0 && index + 1 < Content.ToolStorePieces.Length ? Content.ToolStorePieces[index + 1].ObjectId : 0;
    }

    public ConstructionToolStorePiece? FindToolStorePiece(int objectId) => Content.ToolStorePieces.IsDefaultOrEmpty
        ? null
        : Content.ToolStorePieces.FirstOrDefault(piece => piece.ObjectId == objectId);

    public void Validate()
    {
        if (ObjectId <= 0 || PreviewItemId == 0 || BaseExperience <= 0 || string.IsNullOrWhiteSpace(HotspotGroup.Value))
            throw new InvalidOperationException($"The Construction furniture product '{Key}' is invalid.");
        var invalidTools = Content.IsGardenPlant
            ? HammerItemId != 0 || SawItemId != 0 || NailCount != 0
            : HammerItemId <= 0 || SawItemId <= 0;
        if (RequiredLevel is < 1 or > 99 || RequiredCookingLevel > 99 || invalidTools)
            throw new InvalidOperationException($"The Construction requirements for '{Key}' are invalid.");
        if (Ingredients.IsDefaultOrEmpty || Ingredients.Any(ingredient => ingredient.ItemId == 0 || ingredient.Count == 0))
            throw new InvalidOperationException($"The Construction ingredients for '{Key}' are invalid.");
        if (CompanionObjectId < 0)
            throw new InvalidOperationException($"The Construction placement for '{Key}' is invalid.");
        if (FlatpackLevelLimit > 99 || FlatpackItemId != 0 && (FlatpackLevelLimit != 0 || PredecessorKey is not null || Content.IsGardenPlant))
            throw new InvalidOperationException($"The Construction flatpack definition for '{Key}' is invalid.");
        if ((NailCount == 0) != NailItemIds.IsEmpty || NailItemIds.Contains(0) ||
            Ingredients.Any(ingredient => NailItemIds.Contains(ingredient.ItemId)) || NailItemIds.Distinct().Count() != NailItemIds.Length)
            throw new InvalidOperationException($"The Construction furniture definition '{Key}' has invalid nail item IDs.");

        var content = Content;
        if (content.SupplyItemIds.Any(id => id <= 0) || content.SupplyItemIds.Distinct().Count() != content.SupplyItemIds.Length)
            throw new InvalidOperationException($"The supply item IDs for '{Key}' are invalid.");
        if (content.BarrelDrinkId < 0 || content.LitObjectId < 0 || content.CornerObjectId < 0)
            throw new InvalidOperationException($"The Construction furniture content for '{Key}' has a negative identity.");
    }

    public IEnumerable<int> PlacedObjectIds(IEnumerable<HousePortalDestination>? portalDestinations = null)
    {
        yield return ObjectId;
        if (CompanionObjectId > 0)
            yield return CompanionObjectId;
        if (CornerObjectId > 0)
            yield return CornerObjectId;
        if (Content.LitObjectId > 0)
            yield return Content.LitObjectId;
        if (Content.DownstairsObjectId > 0 && Content.DownstairsObjectId != ObjectId)
            yield return Content.DownstairsObjectId;
        if (Content.ThroneRoomBenchObjectId > 0)
            yield return Content.ThroneRoomBenchObjectId;
        if (Content.FirstDirectedPortalObjectId > 0 && portalDestinations is not null)
            foreach (var destination in portalDestinations)
                yield return Content.FirstDirectedPortalObjectId + destination.ModelOffset;
        if (Content.OpenTrapdoorObjectId > 0)
            yield return Content.OpenTrapdoorObjectId;
        if (Content.OublietteLadderObjectId > 0)
            yield return Content.OublietteLadderObjectId;
        if (Content.OpenObjectId > 0)
            yield return Content.OpenObjectId;
        if (!Content.ToolStorePieces.IsDefaultOrEmpty)
            foreach (var piece in Content.ToolStorePieces.Skip(1))
                yield return piece.ObjectId;
    }
}
