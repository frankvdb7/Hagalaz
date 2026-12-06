using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace Hagalaz.Database.Migrations.Seeding;

public sealed class ConstructionDefinitionSeeder(HagalazDbContext context) : IGameWorldSeeder
{
    private sealed record FurnitureContent(int[] SupplyItemIds, int BarrelDrinkId = 0, int LitObjectId = 0,
        int RugCornerObjectId = 0, string? ProductCategory = null, bool SupportsKettle = false);

    private static readonly IReadOnlyDictionary<string, FurnitureContent> FurnitureContents =
        new Dictionary<string, FurnitureContent>(StringComparer.Ordinal)
        {
            ["WoodenLarder"] = new([7738, 1927]),
            ["OakLarder"] = new([7738, 1927, 1944, 1933]),
            ["TeakLarder"] = new([7738, 1927, 1944, 1933, 1942, 1550, 1957, 1985]),
            ["ClayFireplace"] = new([], LitObjectId: 13610),
            ["StoneFireplace"] = new([], LitObjectId: 13612),
            ["MarbleFireplace"] = new([], LitObjectId: 13614),
            ["BrownRug"] = new([], RugCornerObjectId: 13588),
            ["Rug"] = new([], RugCornerObjectId: 13591),
            ["OpulentRug"] = new([], RugCornerObjectId: 13594),
            ["CrudeWoodenChair"] = new([], ProductCategory: "Parlour chairs"),
            ["WoodenChair"] = new([], ProductCategory: "Parlour chairs"),
            ["RockingChair"] = new([], ProductCategory: "Parlour chairs"),
            ["OakChair"] = new([], ProductCategory: "Parlour chairs"),
            ["OakArmchair"] = new([], ProductCategory: "Parlour chairs"),
            ["TeakArmchair"] = new([], ProductCategory: "Parlour chairs"),
            ["MahoganyArmchair"] = new([], ProductCategory: "Parlour chairs"),
            ["WoodKitchenTable"] = new([], ProductCategory: "Kitchen tables"),
            ["OakKitchenTable"] = new([], ProductCategory: "Kitchen tables"),
            ["TeakKitchenTable"] = new([], ProductCategory: "Kitchen tables"),
            ["WoodenShelves1"] = new([7688, 7702, 7728], ProductCategory: "Kitchen shelves"),
            ["WoodenShelves2"] = new([7688, 7702, 7728, 7742], ProductCategory: "Kitchen shelves"),
            ["WoodenShelves3"] = new([7688, 7714, 7732, 7742, 1887], ProductCategory: "Kitchen shelves"),
            ["OakShelves1"] = new([7688, 7702, 7728, 7742, 1887, 1923], ProductCategory: "Kitchen shelves"),
            ["OakShelves2"] = new([7688, 7714, 7732, 7742, 1887, 1923, 2313], ProductCategory: "Kitchen shelves"),
            ["TeakShelves1"] = new([7688, 7714, 7732, 7742, 1887, 1923, 2313, 1931], ProductCategory: "Kitchen shelves"),
            ["TeakShelves2"] = new([7688, 7726, 7735, 7742, 1887, 1923, 2313, 1931, 1949], ProductCategory: "Kitchen shelves"),
            ["BeerBarrel"] = new([], BarrelDrinkId: 7740, ProductCategory: "Kitchen barrels"),
            ["CiderBarrel"] = new([], BarrelDrinkId: 7752, ProductCategory: "Kitchen barrels"),
            ["AsgarnianAleBarrel"] = new([], BarrelDrinkId: 7744, ProductCategory: "Kitchen barrels"),
            ["GreenmansAleBarrel"] = new([], BarrelDrinkId: 7746, ProductCategory: "Kitchen barrels"),
            ["DragonBitterBarrel"] = new([], BarrelDrinkId: 7748, ProductCategory: "Kitchen barrels"),
            ["ChefsDelightBarrel"] = new([], BarrelDrinkId: 7754, ProductCategory: "Kitchen barrels"),
            ["FirepitWithHook"] = new([], SupportsKettle: true),
            ["FirepitWithPot"] = new([], SupportsKettle: true),
            ["SmallOven"] = new([], SupportsKettle: true),
            ["LargeOven"] = new([], SupportsKettle: true),
            ["SteelRange"] = new([], SupportsKettle: true),
            ["FancyRange"] = new([], SupportsKettle: true),
            ["WoodDiningTable"] = new([], ProductCategory: "Dining tables"),
            ["OakDiningTable"] = new([], ProductCategory: "Dining tables"),
            ["CarvedOakDiningTable"] = new([], ProductCategory: "Dining tables"),
            ["TeakDiningTable"] = new([], ProductCategory: "Dining tables"),
            ["CarvedTeakDiningTable"] = new([], ProductCategory: "Dining tables"),
            ["MahoganyDiningTable"] = new([], ProductCategory: "Dining tables"),
            ["OpulentDiningTable"] = new([], ProductCategory: "Dining tables"),
            ["WoodenDiningBench"] = new([], ProductCategory: "Dining benches"),
            ["OakDiningBench"] = new([], ProductCategory: "Dining benches"),
            ["CarvedOakDiningBench"] = new([], ProductCategory: "Dining benches"),
            ["TeakDiningBench"] = new([], ProductCategory: "Dining benches"),
            ["CarvedTeakDiningBench"] = new([], ProductCategory: "Dining benches"),
            ["MahoganyDiningBench"] = new([], ProductCategory: "Dining benches"),
            ["GildedDiningBench"] = new([], ProductCategory: "Dining benches"),
            ["WoodenBookcase"] = new([], ProductCategory: "Bookcases"),
            ["OakBookcase"] = new([], ProductCategory: "Bookcases"),
            ["MahoganyBookcase"] = new([], ProductCategory: "Bookcases"),
        };

    private static readonly string KitchenContentJson = JsonSerializer.Serialize(new
    {
        BeerGlassItemId = 7742,
        Drinks = new[]
        {
            new { ItemId = 7740, EmptyContainerItemId = 7742, SkillId = 2, FlatBoost = 0, PercentBoost = 4, AttackDrain = 0, AttackDrainPercent = 7, StrengthDrain = 0, Healing = 10 },
            new { ItemId = 7752, EmptyContainerItemId = 7742, SkillId = 19, FlatBoost = 1, PercentBoost = 0, AttackDrain = 2, AttackDrainPercent = 0, StrengthDrain = 2, Healing = 20 },
            new { ItemId = 7744, EmptyContainerItemId = 7742, SkillId = 2, FlatBoost = 2, PercentBoost = 0, AttackDrain = 4, AttackDrainPercent = 0, StrengthDrain = 0, Healing = 10 },
            new { ItemId = 7746, EmptyContainerItemId = 7742, SkillId = 15, FlatBoost = 1, PercentBoost = 0, AttackDrain = 4, AttackDrainPercent = 0, StrengthDrain = 0, Healing = 10 },
            new { ItemId = 7748, EmptyContainerItemId = 7742, SkillId = 2, FlatBoost = 2, PercentBoost = 0, AttackDrain = 4, AttackDrainPercent = 0, StrengthDrain = 0, Healing = 10 },
            new { ItemId = 7754, EmptyContainerItemId = 7742, SkillId = 7, FlatBoost = 1, PercentBoost = 5, AttackDrain = 2, AttackDrainPercent = 0, StrengthDrain = 2, Healing = 10 }
        },
        Tea = new
        {
            KettleItemId = 7688,
            FullKettleItemId = 7690,
            HotKettleItemId = 7691,
            LeavesItemId = 7738,
            MilkItemId = 1927,
            BucketItemId = 1925,
            CookingLevel = 20,
            BrewingExperience = 52,
            BoilTicks = 3,
            Teapots = new[]
            {
                new { EmptyItemId = 7702, WithLeavesItemId = 7700, TeaItemIds = new[] { 7692, 7694, 7696, 7698 } },
                new { EmptyItemId = 7714, WithLeavesItemId = 7712, TeaItemIds = new[] { 7704, 7706, 7708, 7710 } },
                new { EmptyItemId = 7726, WithLeavesItemId = 7724, TeaItemIds = new[] { 7716, 7718, 7720, 7722 } }
            },
            Cups = new[]
            {
                new { EmptyItemId = 7728, PlainItemId = 7730, MilkyItemId = 7731, ConstructionBoost = 1 },
                new { EmptyItemId = 7732, PlainItemId = 7733, MilkyItemId = 7734, ConstructionBoost = 2 },
                new { EmptyItemId = 7735, PlainItemId = 7736, MilkyItemId = 7737, ConstructionBoost = 3 }
            }
        }
    });

    // Revision 742 room creation menu (widget 402). The trophy hall floor templates share their menu recipe.
    private static readonly (string Key, string? Name, int? X, int? Y, byte Level, int Coins)[] Rooms =
    [
        ("Parlour", "Parlour", 232, 639, 1, 1000),
        ("Garden", "Garden", 232, 633, 1, 1000),
        ("Kitchen", "Kitchen", 234, 639, 5, 5000),
        ("DiningRoom", "Dining room", 236, 639, 10, 5000),
        ("Workshop", "Workshop", 232, 637, 15, 10000),
        ("Bedroom", "Bedroom", 238, 639, 20, 10000),
        ("SkillHall", "Skill hall", 233, 638, 25, 15000),
        ("GamesRoom", "Games room", 237, 636, 30, 25000),
        ("CombatRoom", "Combat room", 235, 636, 32, 25000),
        ("QuestHall", "Quest hall", 237, 638, 35, 25000),
        ("Menagerie", "Menagerie", 239, 634, 37, 30000),
        ("Study", "Study", 236, 637, 40, 50000),
        ("CostumeRoom", "Costume room", 238, 633, 42, 50000),
        ("Chapel", "Chapel", 234, 637, 45, 50000),
        ("PortalChamber", "Portal chamber", 233, 636, 50, 100000),
        ("FormalGarden", "Formal garden", 234, 633, 55, 75000),
        ("ThroneRoom", "Throne room", 238, 637, 60, 150000),
        ("Oubliette", null, null, null, 65, 150000),
        ("DungeonCorridor", null, null, null, 70, 7500),
        ("DungeonJunction", null, null, null, 70, 7500),
        ("DungeonStairs", null, null, null, 70, 7500),
        ("DungeonPit", null, null, null, 70, 10000),
        ("TreasureRoom", null, null, null, 75, 250000),
    ];

    // Product IDs and levels are checked against the pinned 742 cache. Materials and XP use the June 2012 Parlour table.
    private sealed record FurnitureSeed(string Key, int ObjectId, ushort PreviewItem, byte Level, (ushort ItemId, byte Count)[] Ingredients,
        byte Nails, decimal Experience, string HotspotGroup, string? Predecessor = null,
        byte FlatpackLevelLimit = 0, ushort Flatpack = 0, byte CookingLevel = 0, int Companion = 0);

    private static readonly FurnitureSeed[] Furniture =
    [
        new("CrudeWoodenChair", 13581, 8309, 1, [(960, 2)], 2, 66m, "Chair", Flatpack: 8496),
        new("WoodenChair", 13582, 8310, 8, [(960, 3)], 3, 96m, "Chair", Flatpack: 8498),
        new("RockingChair", 13583, 8311, 14, [(960, 3)], 3, 96m, "Chair", Flatpack: 8500),
        new("OakChair", 13584, 8312, 19, [(8778, 2)], 0, 120m, "Chair", Flatpack: 8502),
        new("OakArmchair", 13585, 8313, 26, [(8778, 3)], 0, 180m, "Chair", Flatpack: 8504),
        new("TeakArmchair", 13586, 8314, 35, [(8780, 2)], 0, 180m, "Chair", Flatpack: 8506),
        new("MahoganyArmchair", 13587, 8315, 50, [(8782, 2)], 0, 280m, "Chair", Flatpack: 8508),
        new("BrownRug", 13590, 8316, 2, [(8790, 2)], 0, 30m, "Rug", Companion: 13589),
        new("Rug", 13593, 8317, 13, [(8790, 4)], 0, 60m, "Rug", Companion: 13592),
        new("OpulentRug", 13596, 8318, 65, [(8790, 4), (8784, 1)], 0, 360m, "Rug", Companion: 13595),
        new("WoodenBookcase", 13597, 8319, 4, [(960, 4)], 4, 115m, "Bookcase", Flatpack: 8510),
        new("OakBookcase", 13598, 8320, 29, [(8778, 3)], 0, 180m, "Bookcase", Flatpack: 8512),
        new("MahoganyBookcase", 13599, 8321, 40, [(8782, 3)], 0, 420m, "Bookcase", Flatpack: 8514),
        // Widget 402, CS2 3 and the August 2012 Workshop table.
        new("WoodenWorkbench", 13704, 8375, 17, [(960, 5)], 5, 143m, "Workbench", FlatpackLevelLimit: 20),
        new("OakWorkbench", 13705, 8376, 32, [(8778, 5)], 0, 300m, "Workbench", FlatpackLevelLimit: 40),
        new("SteelFramedWorkbench", 13706, 8377, 46, [(8778, 6), (2353, 4)], 0, 440m, "Workbench", FlatpackLevelLimit: 60),
        new("WorkbenchWithVice", 13707, 8378, 62, [(8778, 2), (2353, 1)], 0, 140m, "Workbench", Predecessor: "SteelFramedWorkbench", FlatpackLevelLimit: 80),
        new("WorkbenchWithLathe", 13708, 8379, 77, [(8778, 2), (2353, 1)], 0, 140m, "Workbench", Predecessor: "WorkbenchWithVice", FlatpackLevelLimit: 99),
        // Revision-742 Construction guide and October 2012 Kitchen recipes.
        new("Firepit", 13528, 8216, 5, [(2353, 1), (1761, 2)], 0, 40m, "KitchenStove"),
        new("FirepitWithHook", 13529, 8217, 11, [(2353, 2), (1761, 2)], 0, 60m, "KitchenStove"),
        new("FirepitWithPot", 13531, 8218, 17, [(2353, 3), (1761, 2)], 0, 80m, "KitchenStove"),
        new("SmallOven", 13533, 8219, 24, [(2353, 4)], 0, 80m, "KitchenStove"),
        new("LargeOven", 13536, 8220, 29, [(2353, 5)], 0, 100m, "KitchenStove"),
        new("SteelRange", 13539, 8221, 34, [(2353, 6)], 0, 120m, "KitchenStove"),
        new("FancyRange", 13542, 8222, 42, [(2353, 8)], 0, 160m, "KitchenStove"),
        new("WoodenLarder", 13565, 8233, 9, [(960, 8)], 8, 228m, "KitchenLarder"),
        new("OakLarder", 13566, 8234, 33, [(8778, 8)], 0, 480m, "KitchenLarder"),
        new("TeakLarder", 13567, 8235, 43, [(8780, 8), (8790, 2)], 0, 750m, "KitchenLarder"),
        new("CatBlanket", 13574, 8236, 5, [(8790, 1)], 0, 15m, "KitchenBasket"),
        new("CatBasket", 13575, 8237, 19, [(960, 2)], 2, 58m, "KitchenBasket"),
        new("CushionedCatBasket", 13576, 8238, 33, [(960, 2), (1737, 2)], 2, 58m, "KitchenBasket"),
        new("WoodKitchenTable", 13577, 8246, 12, [(960, 3)], 3, 87m, "KitchenTable", Flatpack: 8528),
        new("OakKitchenTable", 13578, 8247, 32, [(8778, 3)], 0, 180m, "KitchenTable", Flatpack: 8530),
        new("TeakKitchenTable", 13579, 8248, 52, [(8780, 3)], 0, 270m, "KitchenTable", Flatpack: 8532),
        new("WoodenShelves1", 13545, 8223, 6, [(960, 3)], 3, 87m, "KitchenShelf", Companion: 13552),
        new("WoodenShelves2", 13546, 8224, 12, [(960, 3), (1761, 6)], 3, 147m, "KitchenShelf", Companion: 13553),
        new("WoodenShelves3", 13547, 8225, 23, [(960, 3), (1761, 6)], 3, 147m, "KitchenShelf", Companion: 13554),
        new("OakShelves1", 13548, 8226, 34, [(8778, 3), (1761, 6)], 0, 240m, "KitchenShelf", Companion: 13555),
        new("OakShelves2", 13549, 8227, 45, [(8778, 3), (1761, 6)], 0, 240m, "KitchenShelf", Companion: 13556),
        new("TeakShelves1", 13550, 8228, 56, [(8780, 3), (1761, 6)], 0, 330m, "KitchenShelf", Companion: 13557),
        new("TeakShelves2", 13551, 8229, 67, [(8780, 3), (1761, 6), (8784, 2)], 0, 930m, "KitchenShelf", Companion: 13558),
        new("PumpAndDrain", 13559, 8230, 7, [(2353, 5)], 0, 100m, "KitchenSink"),
        new("PumpAndTub", 13561, 8231, 27, [(2353, 10)], 0, 200m, "KitchenSink"),
        new("Sink", 13563, 8232, 47, [(2353, 15)], 0, 300m, "KitchenSink"),
        new("BeerBarrel", 13568, 8239, 7, [(960, 3)], 3, 87m, "KitchenBarrel", Flatpack: 8516, CookingLevel: 1),
        new("CiderBarrel", 13569, 8240, 12, [(960, 3), (5763, 8)], 3, 91m, "KitchenBarrel", Flatpack: 8518, CookingLevel: 14),
        new("AsgarnianAleBarrel", 13570, 8241, 18, [(8778, 3), (1905, 8)], 0, 184m, "KitchenBarrel", Flatpack: 8520, CookingLevel: 24),
        new("GreenmansAleBarrel", 13571, 8242, 26, [(8778, 3), (1909, 8)], 0, 184m, "KitchenBarrel", Flatpack: 8522, CookingLevel: 29),
        new("DragonBitterBarrel", 13572, 8243, 36, [(8778, 3), (1911, 8), (2353, 2)], 0, 224m, "KitchenBarrel", Flatpack: 8524, CookingLevel: 39),
        new("ChefsDelightBarrel", 13573, 8244, 48, [(8778, 3), (5755, 8), (2353, 2)], 0, 224m, "KitchenBarrel", Flatpack: 8526, CookingLevel: 54),
        // Dining Room tables and independent four-seat bench rows.
        new("WoodDiningTable", 13293, 8115, 10, [(960, 4)], 4, 115m, "DiningTable", Flatpack: 8548),
        new("OakDiningTable", 13294, 8116, 22, [(8778, 4)], 0, 240m, "DiningTable", Flatpack: 8550),
        new("CarvedOakDiningTable", 13295, 8117, 31, [(8778, 6)], 0, 360m, "DiningTable", Flatpack: 8552),
        new("TeakDiningTable", 13296, 8118, 38, [(8780, 4)], 0, 360m, "DiningTable", Flatpack: 8554),
        new("CarvedTeakDiningTable", 13297, 8119, 45, [(8780, 6), (8790, 4)], 0, 600m, "DiningTable", Flatpack: 8556),
        new("MahoganyDiningTable", 13298, 8120, 52, [(8782, 6)], 0, 840m, "DiningTable", Flatpack: 8558),
        new("OpulentDiningTable", 13299, 8121, 72, [(8782, 6), (8790, 4), (8784, 4), (8786, 2)], 0, 3100m, "DiningTable", Flatpack: 8560),
        new("WoodenDiningBench", 13300, 8108, 10, [(960, 4)], 4, 115m, "DiningBench", Flatpack: 8562),
        new("OakDiningBench", 13301, 8109, 22, [(8778, 4)], 0, 240m, "DiningBench", Flatpack: 8564),
        new("CarvedOakDiningBench", 13302, 8110, 31, [(8778, 4)], 0, 240m, "DiningBench", Flatpack: 8566),
        new("TeakDiningBench", 13303, 8111, 38, [(8780, 4)], 0, 360m, "DiningBench", Flatpack: 8568),
        new("CarvedTeakDiningBench", 13304, 8112, 44, [(8780, 4)], 0, 360m, "DiningBench", Flatpack: 8570),
        new("MahoganyDiningBench", 13305, 8113, 52, [(8782, 4)], 0, 560m, "DiningBench", Flatpack: 8572),
        new("GildedDiningBench", 13306, 8114, 61, [(8782, 4), (8784, 4)], 0, 1760m, "DiningBench", Flatpack: 8574),
        new("ClayFireplace", 13609, 8325, 3, [(1761, 3)], 0, 30m, "Fireplace"),
        new("StoneFireplace", 13611, 8326, 33, [(3420, 2)], 0, 40m, "Fireplace"),
        new("MarbleFireplace", 13613, 8327, 63, [(8786, 1)], 0, 500m, "Fireplace"),
        new("TornCurtains", 13603, 8322, 2, [(960, 3), (8790, 3)], 3, 132m, "Curtain"),
        new("Curtains", 13604, 8323, 18, [(8778, 3), (8790, 3)], 0, 225m, "Curtain"),
        new("OpulentCurtains", 13605, 8324, 40, [(8780, 3), (8790, 3)], 0, 315m, "Curtain"),
        new("RopeBellPull", 13307, 8099, 26, [(8778, 1), (954, 1)], 0, 64m, "BellPull"),
        new("BellPull", 13308, 8100, 37, [(8780, 1), (8790, 2)], 0, 120m, "BellPull"),
        new("PoshBellPull", 13309, 8101, 60, [(8780, 1), (8790, 2), (8784, 1)], 0, 420m, "BellPull"),
    ];

    private sealed record HotspotSeed(string Room, string Key, string Group, int Primary, int? Companion = null, int? Corner = null);

    private static readonly HotspotSeed[] Hotspots =
    [
        new("Parlour", "ChairWest", "Chair", 15410),
        new("Parlour", "ChairNorthEast", "Chair", 15411),
        new("Parlour", "ChairEast", "Chair", 15412),
        new("Parlour", "Fireplace", "Fireplace", 15418),
        new("Parlour", "Rug", "Rug", 15413, 15414, 15415),
        new("Parlour", "Bookcase", "Bookcase", 15416),
        new("Parlour", "Curtains", "Curtain", 15419),
        new("Workshop", "Workbench", "Workbench", 15439, 15440),
        new("Kitchen", "Stove", "KitchenStove", 15398),
        new("Kitchen", "Basket", "KitchenBasket", 15402),
        new("Kitchen", "Larder", "KitchenLarder", 15403),
        new("Kitchen", "Table", "KitchenTable", 15405),
        new("Kitchen", "Shelf", "KitchenShelf", 15399, 15400),
        new("Kitchen", "Barrel", "KitchenBarrel", 15401),
        new("Kitchen", "Sink", "KitchenSink", 15404),
        new("DiningRoom", "Table", "DiningTable", 15298),
        new("DiningRoom", "BenchNorth", "DiningBench", 15299),
        new("DiningRoom", "BenchSouth", "DiningBench", 15300),
        new("DiningRoom", "Fireplace", "Fireplace", 15301),
        new("DiningRoom", "Curtains", "Curtain", 15302),
        new("DiningRoom", "BellPull", "BellPull", 15304),
        new("Bedroom", "Fireplace", "Fireplace", 15267),
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        if (!await context.SkillsConstructionKitchenContent.AnyAsync(row => row.Id == 1, cancellationToken))
            context.SkillsConstructionKitchenContent.Add(new SkillsConstructionKitchenContentDefinition { Id = 1, ContentJson = KitchenContentJson });

        if (!await context.SkillsConstructionProgression.AnyAsync(row => row.Id == 1, cancellationToken))
        {
            context.SkillsConstructionProgression.Add(new SkillsConstructionProgressionDefinition
            {
                Id = 1,
                HousePrice = 1000,
                InitialPlotWidth = 3,
                InitialRoomLimit = 20,
                PlotWidthsJson = JsonSerializer.Serialize(new[] { new { RequiredLevel = 15, Limit = 4 }, new { RequiredLevel = 30, Limit = 5 }, new { RequiredLevel = 45, Limit = 6 }, new { RequiredLevel = 60, Limit = 7 } }),
                RoomLimitsJson = JsonSerializer.Serialize(new[] { new { RequiredLevel = 1, Limit = 20 }, new { RequiredLevel = 38, Limit = 21 }, new { RequiredLevel = 44, Limit = 22 }, new { RequiredLevel = 50, Limit = 23 }, new { RequiredLevel = 56, Limit = 24 }, new { RequiredLevel = 62, Limit = 25 }, new { RequiredLevel = 68, Limit = 26 }, new { RequiredLevel = 74, Limit = 27 }, new { RequiredLevel = 80, Limit = 28 }, new { RequiredLevel = 86, Limit = 29 }, new { RequiredLevel = 92, Limit = 30 }, new { RequiredLevel = 96, Limit = 31 }, new { RequiredLevel = 99, Limit = 32 } })
            });
        }

        var existingRooms = await context.SkillsConstructionRooms.ToDictionaryAsync(room => room.RoomKey, StringComparer.OrdinalIgnoreCase, cancellationToken);
        foreach (var (key, name, x, y, level, coins) in Rooms)
        {
            if (existingRooms.ContainsKey(key))
                continue;

            context.SkillsConstructionRooms.Add(new SkillsConstructionRoomDefinition
            {
                RoomKey = key,
                DisplayName = name,
                TemplateSourceX = x,
                TemplateSourceY = y,
                RequiredLevel = level,
                CoinCost = coins
            });
        }

        var existingHotspots = await context.SkillsConstructionHotspots
            .Select(hotspot => new { hotspot.RoomKey, hotspot.HotspotKey }).ToListAsync(cancellationToken);
        var hotspotKeys = existingHotspots.ToLookup(hotspot => hotspot.RoomKey, hotspot => hotspot.HotspotKey, StringComparer.OrdinalIgnoreCase);
        foreach (var hotspot in Hotspots.Where(hotspot => !hotspotKeys[hotspot.Room].Contains(hotspot.Key, StringComparer.OrdinalIgnoreCase)))
        {
            context.SkillsConstructionHotspots.Add(new SkillsConstructionHotspotDefinition
            {
                RoomKey = hotspot.Room,
                HotspotKey = hotspot.Key,
                FurnitureGroup = hotspot.Group,
                PrimaryMarkerId = hotspot.Primary,
                CompanionMarkerId = hotspot.Companion,
                CornerMarkerId = hotspot.Corner
            });
        }

        var existingFurniture = await context.SkillsConstructionFurniture.ToListAsync(cancellationToken);
        var furnitureByKey = existingFurniture.ToDictionary(row => row.FurnitureKey, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, objectId, preview, level, ingredients, nails, experience, hotspotGroup, predecessor, flatpackLevelLimit, flatpack, cookingLevel, companion) in Furniture)
        {
            if (furnitureByKey.TryGetValue(key, out var existing))
            {
                if (existing.PlacedObjectId == 0)
                    existing.PlacedObjectId = objectId;
                if (existing.PreviewItemId == 0)
                    existing.PreviewItemId = preview;
                continue;
            }

            context.SkillsConstructionFurniture.Add(new SkillsConstructionFurnitureDefinition
            {
                FurnitureKey = key,
                PlacedObjectId = objectId,
                PreviewItemId = preview,
                RequiredLevel = level,
                NailItemIds = nails > 0 ? "1539,4820,4821,4822,4823,4824" : string.Empty,
                NailCount = nails,
                HammerItemId = 2347,
                SawItemId = 8794,
                HotspotGroup = hotspotGroup,
                PredecessorKey = predecessor,
                FlatpackItemId = flatpack,
                FlatpackLevelLimit = flatpackLevelLimit,
                RequiredCookingLevel = cookingLevel,
                CompanionObjectId = companion,
                Ingredients = ingredients.Select((material, index) => new SkillsConstructionFurnitureIngredient
                {
                    FurnitureKey = key,
                    Order = (byte)index,
                    ItemId = material.ItemId,
                    Count = material.Count
                }).ToList(),
                Experience = experience,
                ContentJson = JsonSerializer.Serialize(FurnitureContents.GetValueOrDefault(key) ?? new FurnitureContent([]))
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
