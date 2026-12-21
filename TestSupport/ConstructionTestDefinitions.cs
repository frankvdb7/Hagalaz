using System.Collections.Immutable;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Testing;

public static class ConstructionTestDefinitions
{
    public static ConstructionHouseContent HouseContent { get; } = new(
        new ConstructionWorldPosition(2951, 3222, 0, 0), 15478,
        new ConstructionWorldPosition(2953, 3224, 0, 0), 13405, 15361, [15307, 15308, 15313, 15314, 15317],
        ConstructionRoomKey.Garden, new ConstructionRoomGridPosition(3, 3, 0),
        new ConstructionFeatureContent(
            new ConstructionFireplaceContent(1511, 80, 50),
            new ConstructionChapelLampContent(251, 217),
            new ConstructionLecternContent(1761,
                [new(40, 8007, 0), new(43, 8008, 1), new(46, 8009, 1), new(51, 8010, 2)],
                [
                    new(MagicMiscSpellId.BonesToBananas, 8014, 1),
                    new(MagicMiscSpellId.BonesToPeaches, 8015, 3),
                    new(MagicMiscSpellId.EnchantSapphire, 8016, 1),
                    new(MagicMiscSpellId.EnchantEmerald, 8017, 2),
                    new(MagicMiscSpellId.EnchantRuby, 8018, 2),
                    new(MagicMiscSpellId.EnchantDiamond, 8019, 3),
                    new(MagicMiscSpellId.EnchantDragonstone, 8020, 3),
                    new(MagicMiscSpellId.EnchantOnyx, 8021, 3)
                ]),
            new ConstructionStudyCrystalContent(
                [new("Air", 556), new("Water", 555), new("Earth", 557), new("Fire", 554)],
                [
                    new(0, [1381, 1383, 1385, 1387]),
                    new(100, [1397, 1395, 1399, 1393]),
                    new(1000, [1405, 1403, 1407, 1401])
                ]),
            [
                new(687, 1, 9, 8, [new(882, 35), new(884, 77), new(886, 95), new(888, 100)]),
                new(689, 1, 12, 14, [new(1379, 52), new(1381, 64), new(1383, 76), new(1385, 88), new(1387, 100)]),
                new(686, 2, 13, 25, [new(1277, 25), new(1279, 75), new(1281, 87), new(1283, 94), new(1285, 98), new(1287, 99), new(1289, 100)]),
                new(697, 3, 13, 25, [new(1117, 25), new(1115, 75), new(1119, 87), new(1125, 94), new(1121, 98), new(1123, 99), new(1127, 100)])
            ],
            new ConstructionBedroomAppearanceContent(
                [14, 10, 11, 12, 13, 15, 16, 17],
                [0, 1, 2, 3, 4, 5, 6, 7, 8],
                [45, 46, 47, 48, 49, 50, 51, 52, 53, 54],
                [33, 34], [67, 68],
                [26, 27, 28, 29, 30, 31], [61, 62, 63, 64, 65],
                [18, 19, 20, 21, 22, 23, 24], [56, 57, 58, 59, 60],
                [36, 37, 38, 39], [70, 71, 72, 73, 74, 75, 76, 77]),
            [new("Varrock", 40, 0), new("Lumbridge", 43, 1), new("Falador", 46, 2), new("Camelot", 51, 3)]));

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
