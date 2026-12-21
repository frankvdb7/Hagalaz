using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Testing;

public static class ConstructionTestDefinitions
{
    public static ConstructionHouseContent HouseContent { get; } = CreateHouseContent();

    private static ConstructionHouseContent CreateHouseContent()
    {
        var entrance = new ConstructionWorldPosition(2951, 3222, 0, 0);
        var exit = new ConstructionWorldPosition(2953, 3224, 0, 0);
        var fireplace = new ConstructionFireplaceContent(1511, 80, 50);
        var chapelLamp = new ConstructionChapelLampContent(251, 217);
        ImmutableArray<ConstructionLecternEnchantOption> miscTablets =
        [
            .. new (MagicMiscSpellId Spell, int TabletId, int Tier)[]
            {
                (MagicMiscSpellId.BonesToBananas, 8014, 1), (MagicMiscSpellId.BonesToPeaches, 8015, 3),
                (MagicMiscSpellId.EnchantSapphire, 8016, 1), (MagicMiscSpellId.EnchantEmerald, 8017, 2),
                (MagicMiscSpellId.EnchantRuby, 8018, 2), (MagicMiscSpellId.EnchantDiamond, 8019, 3),
                (MagicMiscSpellId.EnchantDragonstone, 8020, 3), (MagicMiscSpellId.EnchantOnyx, 8021, 3)
            }.Select(entry => new ConstructionLecternEnchantOption(entry.Spell, entry.TabletId, entry.Tier))
        ];
        var lectern = new ConstructionLecternContent(1761,
            [new(40, 8007, 0), new(43, 8008, 1), new(46, 8009, 1), new(51, 8010, 2)],
            miscTablets);
        var crystal = new ConstructionStudyCrystalContent(
            [new("Air", 556), new("Water", 555), new("Earth", 557), new("Fire", 554)],
            [new(0, [1381, 1383, 1385, 1387]), new(100, [1397, 1395, 1399, 1393]), new(1000, [1405, 1403, 1407, 1401])]);
        ImmutableArray<ConstructionJunkRepairRule> junkRepairs =
        [
            new(687, 1, 9, 8, [new(882, 35), new(884, 77), new(886, 95), new(888, 100)]),
            new(689, 1, 12, 14, [new(1379, 52), new(1381, 64), new(1383, 76), new(1385, 88), new(1387, 100)]),
            new(686, 2, 13, 25, [new(1277, 25), new(1279, 75), new(1281, 87), new(1283, 94), new(1285, 98), new(1287, 99), new(1289, 100)]),
            new(697, 3, 13, 25, [new(1117, 25), new(1115, 75), new(1119, 87), new(1125, 94), new(1121, 98), new(1123, 99), new(1127, 100)])
        ];
        var appearance = new ConstructionBedroomAppearanceContent(
            [14, .. Range(10, 4), .. Range(15, 3)],
            Range(0, 9), Range(45, 10),
            Range(33, 2), Range(67, 2),
            Range(26, 6), Range(61, 5),
            Range(18, 7), Range(56, 5),
            Range(36, 4), Range(70, 8));
        ImmutableArray<HousePortalDestination> portals =
            [new("Varrock", 40, 0), new("Lumbridge", 43, 1), new("Falador", 46, 2), new("Camelot", 51, 3)];
        var features = new ConstructionFeatureContent(fireplace, chapelLamp, lectern, crystal, junkRepairs, appearance, portals);
        return new(entrance, 15478, exit, 13405, 15361, [15307, 15308, 15313, 15314, 15317],
            ConstructionRoomKey.Garden, new ConstructionRoomGridPosition(3, 3, 0), features);
    }

    private static ImmutableArray<int> Range(int start, int count) => [.. Enumerable.Range(start, count)];

    public static ConstructionRoomDefinition Room(string key, string name, int requiredLevel, int coinCost, int sourceX, int sourceY) =>
        new(new ConstructionRoomKey(key), name, sourceX, sourceY, requiredLevel, coinCost);

    public static ConstructionHotspotDefinition Hotspot(string roomKey, string key, string furnitureGroup, int primaryMarkerId,
        int? companionMarkerId = null, int? cornerMarkerId = null) =>
        new(new ConstructionRoomKey(roomKey), key, new ConstructionFurnitureGroup(furnitureGroup), primaryMarkerId,
            companionMarkerId, cornerMarkerId);

    public static ConstructionFurnitureDefinition Furniture(string Key, int ObjectId, int PreviewItemId, int RequiredLevel,
        ImmutableArray<ConstructionIngredient> Ingredients, ImmutableArray<int> NailItemIds, int NailCount, int HammerItemId, int SawItemId,
        double BaseExperience, string HotspotGroup = "Chair", string? PredecessorKey = null,
        int FlatpackItemId = 0, int FlatpackLevelLimit = 0, int RequiredCookingLevel = 0, int CompanionObjectId = 0,
        ConstructionFurnitureContent? Content = null) =>
        new(new ConstructionFurnitureKey(Key), ObjectId, PreviewItemId, RequiredLevel, Ingredients, NailItemIds, NailCount,
            HammerItemId, SawItemId, BaseExperience, new ConstructionFurnitureGroup(HotspotGroup), Content ?? new ConstructionFurnitureContent([]),
            PredecessorKey is null ? null : new ConstructionFurnitureKey(PredecessorKey), FlatpackItemId, FlatpackLevelLimit,
            RequiredCookingLevel, CompanionObjectId);
}
