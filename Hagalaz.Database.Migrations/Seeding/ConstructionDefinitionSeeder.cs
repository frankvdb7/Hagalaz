using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Database.Migrations.Seeding;

public sealed class ConstructionDefinitionSeeder(HagalazDbContext context) : IGameWorldSeeder
{
    // Revision 742 room creation menu (widget 402). The trophy hall floor templates share their menu recipe.
    private static readonly (string Key, byte Level, int Coins)[] Rooms =
    [
        ("Parlour", 1, 1000),
        ("Garden", 1, 1000),
        ("Kitchen", 5, 5000),
        ("DiningRoom", 10, 5000),
        ("Workshop", 15, 10000),
        ("Bedroom", 20, 10000),
        ("SkillHall", 25, 15000),
        ("GamesRoom", 30, 25000),
        ("CombatRoom", 32, 25000),
        ("QuestHall", 35, 25000),
        ("Menagerie", 37, 30000),
        ("Study", 40, 50000),
        ("CostumeRoom", 42, 50000),
        ("Chapel", 45, 50000),
        ("PortalChamber", 50, 100000),
        ("FormalGarden", 55, 75000),
        ("ThroneRoom", 60, 150000),
        ("Oubliette", 65, 150000),
        ("DungeonCorridor", 70, 7500),
        ("DungeonJunction", 70, 7500),
        ("DungeonStairs", 70, 7500),
        ("DungeonPit", 70, 10000),
        ("TreasureRoom", 75, 250000),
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
        var existingRooms = await context.SkillsConstructionRooms.Select(room => room.RoomKey).ToListAsync(cancellationToken);
        var existingKeys = existingRooms.ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, level, coins) in Rooms)
        {
            if (existingKeys.Contains(key))
                continue;

            context.SkillsConstructionRooms.Add(new SkillsConstructionRoomDefinition
            {
                RoomKey = key,
                RequiredLevel = level,
                CoinCost = coins
            });
        }

        var existingHotspots = await context.SkillsConstructionHotspots
            .Select(hotspot => new { hotspot.RoomKey, hotspot.HotspotKey }).ToListAsync(cancellationToken);
        var hotspotKeys = existingHotspots.ToLookup(hotspot => hotspot.RoomKey, hotspot => hotspot.HotspotKey, StringComparer.OrdinalIgnoreCase);
        foreach (var hotspot in Hotspots)
        {
            if (hotspotKeys[hotspot.Room].Contains(hotspot.Key, StringComparer.OrdinalIgnoreCase))
                continue;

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
                Experience = experience
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
