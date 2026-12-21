using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Hagalaz.Database.Migrations.Seeding;

public sealed class ConstructionDefinitionSeeder(HagalazDbContext context) : IGameWorldSeeder
{
    private sealed record FurnitureContent(int[] SupplyItemIds, int BarrelDrinkId = 0, int LitObjectId = 0,
        [property: JsonPropertyName("RugCornerObjectId")] int CornerObjectId = 0,
        bool SupportsKettle = false, bool IsGardenPlant = false,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ToolStorePiece[]? ToolStorePieces = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool BurnsIncense = false,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double PrayerOfferingMultiplier = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int DownstairsObjectId = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool IsDungeonEntrance = false,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int OpenTrapdoorObjectId = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int OublietteLadderObjectId = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int ThroneRoomBenchObjectId = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int FirstDirectedPortalObjectId = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int RequiredRunecraftingLevel = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int OpenObjectId = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int StorageCapacity = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int MaxStaffRuneCost = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int LecternEagleTier = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int LecternDemonTier = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] ClockworkProduct[]? ClockworkProducts = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int RepairTier = 0,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TeleportDestination[]? TeleportDestinations = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] AppearanceOptions? AppearanceOptions = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? InteractionMessage = null,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? FailMessage = null);

    private sealed record ClockworkProduct(int ItemId, string Name);

    private sealed record TeleportDestination(string Name, int X, int Y, int Z = 0, int Distance = 2);

    private sealed record AppearanceOptions(int Beards = 0, int MaleHair = 0, int FemaleHair = 0,
        int HairColours = 0, int FemaleHairColours = 0, int ShoeColours = 0, int TopColours = 0, int LegColours = 0,
        bool HasHands = false, bool HasSleeves = false, bool HasTops = false, bool HasLegs = false);

    private sealed record ToolStorePiece(int ObjectId, int[] ItemIds);

    private static readonly ToolStorePiece[] ToolStores =
    [
        new(13699, [8794, 2347, 1755, 1735]),
        new(13700, [1925, 946, 952, 590]),
        new(13701, [1757, 1785, 1733]),
        new(13702, [1595, 1597, 1592, 1599, 11065, 5523]),
        new(13703, [5341, 952, 5325, 5343, 5331, 5329])
    ];

    private static readonly IReadOnlyDictionary<string, FurnitureContent> FurnitureContents =
        new Dictionary<string, FurnitureContent>(StringComparer.Ordinal)
        {
            ["OakStaircase"] = new([], DownstairsObjectId: 13498),
            ["TeakStaircase"] = new([], DownstairsObjectId: 13500),
            ["MarbleStaircase"] = new([], DownstairsObjectId: 13502),
            ["SpiralStaircase"] = new([], DownstairsObjectId: 13503),
            ["MarbleSpiral"] = new([], DownstairsObjectId: 13505),
            ["ElementalRuneCase"] = new([], RequiredRunecraftingLevel: 14),
            ["AdvancedRuneCase"] = new([], RequiredRunecraftingLevel: 44),
            ["TeakPortal"] = new([], FirstDirectedPortalObjectId: 13615),
            ["MahoganyPortal"] = new([], FirstDirectedPortalObjectId: 13622),
            ["MarblePortal"] = new([], FirstDirectedPortalObjectId: 13629),
            ["CarvedTeakDiningBench"] = new([], ThroneRoomBenchObjectId: 13694),
            ["MahoganyDiningBench"] = new([], ThroneRoomBenchObjectId: 13695),
            ["GildedDiningBench"] = new([], ThroneRoomBenchObjectId: 13696),
            ["OakTrapdoor"] = new([], OpenTrapdoorObjectId: 13678, OublietteLadderObjectId: 13328),
            ["TeakTrapdoor"] = new([], OpenTrapdoorObjectId: 13679, OublietteLadderObjectId: 13329),
            ["MahoganyTrapdoor"] = new([], OpenTrapdoorObjectId: 13680, OublietteLadderObjectId: 13330),
            ["GardenDungeonEntrance"] = new([], IsDungeonEntrance: true),
            ["FormalGardenDungeonEntrance"] = new([], IsDungeonEntrance: true),
            ["WoodenLarder"] = new([7738, 1927]),
            ["OakLarder"] = new([7738, 1927, 1944, 1933]),
            ["TeakLarder"] = new([7738, 1927, 1944, 1933, 1942, 1550, 1957, 1985]),
            ["ChapelWoodenTorches"] = new([], LitObjectId: 13201),
            ["ChapelSteelTorches"] = new([], LitObjectId: 13203),
            ["ChapelSteelCandlesticks"] = new([], LitObjectId: 13205),
            ["ChapelGoldCandlesticks"] = new([], LitObjectId: 13207),
            ["ChapelOakBurners"] = new([], LitObjectId: 13209, BurnsIncense: true),
            ["ChapelMahoganyBurners"] = new([], LitObjectId: 13211, BurnsIncense: true),
            ["ChapelMarbleBurners"] = new([], LitObjectId: 13213, BurnsIncense: true),
            ["ChapelOakAltar"] = new([], PrayerOfferingMultiplier: 1),
            ["ChapelTeakAltar"] = new([], PrayerOfferingMultiplier: 1.1),
            ["ChapelClothAltar"] = new([], PrayerOfferingMultiplier: 1.25),
            ["ChapelMahoganyAltar"] = new([], PrayerOfferingMultiplier: 1.5),
            ["ChapelLimestoneAltar"] = new([], PrayerOfferingMultiplier: 1.75),
            ["ChapelMarbleAltar"] = new([], PrayerOfferingMultiplier: 2),
            ["ChapelGildedAltar"] = new([], PrayerOfferingMultiplier: 2.5),
            ["ClayFireplace"] = new([], LitObjectId: 13610),
            ["StoneFireplace"] = new([], LitObjectId: 13612),
            ["MarbleFireplace"] = new([], LitObjectId: 13614),
            ["WoodenShelves1"] = new([7688, 7702, 7728]),
            ["WoodenShelves2"] = new([7688, 7702, 7728, 7742]),
            ["WoodenShelves3"] = new([7688, 7714, 7732, 7742, 1887]),
            ["OakShelves1"] = new([7688, 7702, 7728, 7742, 1887, 1923]),
            ["OakShelves2"] = new([7688, 7714, 7732, 7742, 1887, 1923, 2313]),
            ["TeakShelves1"] = new([7688, 7714, 7732, 7742, 1887, 1923, 2313, 1931]),
            ["TeakShelves2"] = new([7688, 7726, 7735, 7742, 1887, 1923, 2313, 1931, 1949]),
            ["BeerBarrel"] = new([], BarrelDrinkId: 7740),
            ["CiderBarrel"] = new([], BarrelDrinkId: 7752),
            ["AsgarnianAleBarrel"] = new([], BarrelDrinkId: 7744),
            ["GreenmansAleBarrel"] = new([], BarrelDrinkId: 7746),
            ["DragonBitterBarrel"] = new([], BarrelDrinkId: 7748),
            ["ChefsDelightBarrel"] = new([], BarrelDrinkId: 7754),
            ["FirepitWithHook"] = new([], SupportsKettle: true),
            ["GloveRack"] = new([7671, 7673]),
            ["WeaponsRack"] = new([7671, 7673, 7675, 7676]),
            ["StudyElementalSphere"] = new([], MaxStaffRuneCost: 100),
            ["StudyCrystalOfPower"] = new([], MaxStaffRuneCost: 1000),
            ["EagleLectern"] = new([], LecternEagleTier: 1),
            ["TeakEagleLectern"] = new([], LecternEagleTier: 2),
            ["MahoganyEagleLectern"] = new([], LecternEagleTier: 2),
            ["DemonLectern"] = new([], LecternDemonTier: 1),
            ["TeakDemonLectern"] = new([], LecternDemonTier: 2),
            ["MahoganyDemonLectern"] = new([], LecternDemonTier: 3),
            ["ClockmakingBench3"] = new([], ClockworkProducts: [new(7759, "Toy soldier"), new(7763, "Toy doll"), new(7767, "Toy mouse")]),
            ["ClockmakingBench4"] = new([], ClockworkProducts: [new(7759, "Toy soldier"), new(7763, "Toy doll"), new(7767, "Toy mouse"), new(7771, "Clockwork cat")]),
            ["ChapelWindchimes"] = new([], InteractionMessage: "The windchimes chime softly."),
            ["ChapelBells"] = new([], InteractionMessage: "You ring the chapel bells."),
            ["ChapelOrgan"] = new([], InteractionMessage: "You play a tune on the organ."),
            ["StudyAlchemicalChart"] = new([], InteractionMessage: "You look for a pattern in the alchemical formulae."),
            ["StudyAstronomicalChart"] = new([], InteractionMessage: "You trace the positions of stars on the chart."),
            ["StudyInfernalChart"] = new([], InteractionMessage: "You compare the sketches of different demons."),
            ["HoopAndStick"] = new([], InteractionMessage: "You toss the hoop neatly onto the stick!", FailMessage: "The hoop bounces off the stick."),
            ["Dartboard"] = new([], InteractionMessage: "Your dart strikes the bullseye!", FailMessage: "Your dart misses the centre of the board."),
            ["ArcheryTarget"] = new([], InteractionMessage: "Your arrow lands squarely on the archery target!", FailMessage: "Your shot strays wide of the target."),
            ["RepairBench"] = new([], RepairTier: 1),
            ["Whetstone"] = new([], RepairTier: 2),
            ["ArmourStand"] = new([], RepairTier: 3),
            ["MountedAmuletOfGlory"] = new([], TeleportDestinations:
            [
                new("Edgeville", 3087, 3496),
                new("Karamja", 2918, 3176),
                new("Draynor Village", 3105, 3251),
                new("Al Kharid", 3293, 3163)
            ]),
            ["ShoeBox"] = new([], AppearanceOptions: new(ShoeColours: 8)),
            ["OakDrawers"] = new([], AppearanceOptions: new(ShoeColours: 8, HasHands: true)),
            ["OakWardrobe"] = new([], AppearanceOptions: new(ShoeColours: 8, HasHands: true, HasSleeves: true)),
            ["TeakDrawers"] = new([], AppearanceOptions: new(ShoeColours: 8, HasHands: true, HasSleeves: true)),
            ["TeakWardrobe"] = new([], AppearanceOptions: new(ShoeColours: 8, TopColours: 8, HasHands: true, HasSleeves: true, HasTops: true)),
            ["MahoganyWardrobe"] = new([], AppearanceOptions: new(ShoeColours: 8, TopColours: 8, HasHands: true, HasSleeves: true, HasTops: true, HasLegs: true)),
            ["GildedWardrobe"] = new([], AppearanceOptions: new(ShoeColours: 8, TopColours: 8, LegColours: 8, HasHands: true, HasSleeves: true, HasTops: true, HasLegs: true)),
            ["ShavingStand"] = new([], AppearanceOptions: new(Beards: 1)),
            ["OakShavingStand"] = new([], AppearanceOptions: new(Beards: 4, FemaleHair: 6)),
            ["OakDresser"] = new([], AppearanceOptions: new(Beards: 8, FemaleHair: 7)),
            ["TeakDresser"] = new([], AppearanceOptions: new(Beards: 8, MaleHair: 4, FemaleHair: 9)),
            ["FancyTeakDresser"] = new([], AppearanceOptions: new(Beards: 8, MaleHair: 9, FemaleHair: 9)),
            ["MahoganyDresser"] = new([], AppearanceOptions: new(Beards: 8, MaleHair: 9, FemaleHair: 9, HairColours: 7, FemaleHairColours: 7)),
            ["GildedDresser"] = new([], AppearanceOptions: new(Beards: 8, MaleHair: 9, FemaleHair: 10, HairColours: 12, FemaleHairColours: 13)),
            ["ExtraWeaponsRack"] = new([7671, 7673, 7675, 7676, 7679]),
            ["FirepitWithPot"] = new([], SupportsKettle: true),
            ["SmallOven"] = new([], SupportsKettle: true),
            ["LargeOven"] = new([], SupportsKettle: true),
            ["SteelRange"] = new([], SupportsKettle: true),
            ["FancyRange"] = new([], SupportsKettle: true),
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
        ("Oubliette", "Oubliette", 238, 635, 65, 150000),
        ("DungeonCorridor", "Dungeon corridor", 236, 635, 70, 7500),
        ("DungeonJunction", "Dungeon junction", 232, 635, 70, 7500),
        ("DungeonStairs", "Dungeon stairs", 234, 635, 70, 7500),
        ("DungeonPit", null, null, null, 70, 10000),
        ("TreasureRoom", "Treasure room", 239, 636, 75, 250000),
    ];

    // Product IDs and levels are checked against the pinned 742 cache. Materials and XP use the June 2012 Parlour table.
    private sealed record FurnitureSeed(string Key, int ObjectId, ushort PreviewItem, byte Level, (ushort ItemId, byte Count)[] Ingredients,
        byte Nails, decimal Experience, string HotspotGroup, string? Predecessor = null,
        byte FlatpackLevelLimit = 0, ushort Flatpack = 0, byte CookingLevel = 0, int Companion = 0, bool IsGardenPlant = false,
        int Corner = 0, int ToolStoreTier = 0, int OpenObjectId = 0, int StorageCapacity = 0);

    private static readonly FurnitureSeed[] Furniture =
    [
        new("CrudeWoodenChair", 13581, 8309, 1, [(960, 2)], 2, 66m, "Chair", Flatpack: 8496),
        new("WoodenChair", 13582, 8310, 8, [(960, 3)], 3, 96m, "Chair", Flatpack: 8498),
        new("RockingChair", 13583, 8311, 14, [(960, 3)], 3, 96m, "Chair", Flatpack: 8500),
        new("OakChair", 13584, 8312, 19, [(8778, 2)], 0, 120m, "Chair", Flatpack: 8502),
        new("OakArmchair", 13585, 8313, 26, [(8778, 3)], 0, 180m, "Chair", Flatpack: 8504),
        new("TeakArmchair", 13586, 8314, 35, [(8780, 2)], 0, 180m, "Chair", Flatpack: 8506),
        new("MahoganyArmchair", 13587, 8315, 50, [(8782, 2)], 0, 280m, "Chair", Flatpack: 8508),
        .. RugRecipes(),
        new("ChapelShutteredWindow", 13253, 8076, 49, [(960, 8)], 8, 228m, "ChapelWindow"),
        new("ChapelDecorativeWindow", 13254, 8077, 69, [(8780, 4), (1775, 4)], 0, 364m, "ChapelWindow"),
        new("ChapelStainedGlassWindow", 13255, 8078, 89, [(8782, 4), (1775, 4), (8784, 4)], 0, 1764m, "ChapelWindow"),
        new("SymbolOfSaradomin", 13172, 8055, 48, [(8778, 2), (2355, 1)], 0, 120m, "ChapelIcon"),
        new("SymbolOfZamorak", 13173, 8056, 48, [(8778, 2), (2355, 1)], 0, 120m, "ChapelIcon"),
        new("SymbolOfGuthix", 13174, 8057, 48, [(8778, 2), (2355, 1)], 0, 120m, "ChapelIcon"),
        new("IconOfSaradomin", 13175, 8058, 59, [(8780, 2), (8784, 1)], 0, 480m, "ChapelIcon"),
        new("IconOfZamorak", 13176, 8059, 59, [(8780, 2), (8784, 1)], 0, 480m, "ChapelIcon"),
        new("IconOfGuthix", 13177, 8060, 59, [(8780, 2), (8784, 1)], 0, 480m, "ChapelIcon"),
        new("IconOfBob", 13178, 8061, 59, [(8780, 2), (8784, 1)], 0, 480m, "ChapelIcon"),
        new("ChapelWindchimes", 13214, 8079, 49, [(8778, 2), (2353, 2)], 0, 160m, "ChapelMusical"),
        new("ChapelBells", 13215, 8080, 59, [(8780, 2), (2353, 4)], 0, 260m, "ChapelMusical"),
        new("ChapelOrgan", 13216, 8081, 69, [(8782, 4), (2353, 4), (8784, 2)], 0, 1240m, "ChapelMusical"),
        new("ChapelSmallStatues", 13271, 8082, 49, [(3420, 2)], 0, 40m, "ChapelStatue"),
        new("ChapelMediumStatues", 13272, 8083, 69, [(3420, 4)], 0, 80m, "ChapelStatue"),
        new("ChapelLargeStatues", 13282, 8084, 89, [(8786, 2)], 0, 1000m, "ChapelStatue"),
        new("ChapelOakAltar", 13179, 8062, 45, [(8778, 4)], 0, 240m, "ChapelAltar"),
        new("ChapelTeakAltar", 13182, 8063, 50, [(8780, 4)], 0, 360m, "ChapelAltar"),
        new("ChapelClothAltar", 13185, 8064, 56, [(8780, 4), (8790, 2)], 0, 390m, "ChapelAltar"),
        new("ChapelMahoganyAltar", 13188, 8065, 60, [(8782, 4), (8790, 2)], 0, 590m, "ChapelAltar"),
        new("ChapelLimestoneAltar", 13191, 8066, 64, [(8782, 6), (8790, 2), (3420, 2)], 0, 910m, "ChapelAltar"),
        new("ChapelMarbleAltar", 13194, 8067, 70, [(8786, 2), (8790, 2)], 0, 1030m, "ChapelAltar"),
        new("ChapelGildedAltar", 13197, 8068, 75, [(8786, 2), (8790, 2), (8784, 4)], 0, 2230m, "ChapelAltar"),
        new("ChapelSteelTorches", 13202, 8070, 45, [(2353, 2)], 0, 80m, "ChapelLamp"),
        new("ChapelWoodenTorches", 13200, 8069, 49, [(960, 2)], 2, 58m, "ChapelLamp"),
        new("ChapelSteelCandlesticks", 13204, 8071, 53, [(2353, 6), (36, 6)], 0, 124m, "ChapelLamp"),
        new("ChapelGoldCandlesticks", 13206, 8072, 57, [(2357, 6), (36, 6)], 0, 46m, "ChapelLamp"),
        new("ChapelOakBurners", 13208, 8073, 61, [(8778, 4), (2353, 2)], 0, 280m, "ChapelLamp"),
        new("ChapelMahoganyBurners", 13210, 8074, 65, [(8782, 4), (2353, 2)], 0, 600m, "ChapelLamp"),
        new("ChapelMarbleBurners", 13212, 8075, 69, [(8786, 2), (2353, 2)], 0, 1600m, "ChapelLamp"),
        new("WoodenBookcase", 13597, 8319, 4, [(960, 4)], 4, 115m, "Bookcase", Flatpack: 8510),
        new("OakBookcase", 13598, 8320, 29, [(8778, 3)], 0, 180m, "Bookcase", Flatpack: 8512),
        new("MahoganyBookcase", 13599, 8321, 40, [(8782, 3)], 0, 420m, "Bookcase", Flatpack: 8514),
        // Widget 402, CS2 3 and the August 2012 Workshop table.
        new("WoodenWorkbench", 13704, 8375, 17, [(960, 5)], 5, 143m, "Workbench", FlatpackLevelLimit: 20),
        new("OakWorkbench", 13705, 8376, 32, [(8778, 5)], 0, 300m, "Workbench", FlatpackLevelLimit: 40),
        new("SteelFramedWorkbench", 13706, 8377, 46, [(8778, 6), (2353, 4)], 0, 440m, "Workbench", FlatpackLevelLimit: 60),
        new("WorkbenchWithVice", 13707, 8378, 62, [(8778, 2), (2353, 1)], 0, 140m, "Workbench", Predecessor: "SteelFramedWorkbench", FlatpackLevelLimit: 80),
        new("WorkbenchWithLathe", 13708, 8379, 77, [(8778, 2), (2353, 1)], 0, 140m, "Workbench", Predecessor: "WorkbenchWithVice", FlatpackLevelLimit: 99),
        new("ClockmakingBench1", 13709, 8380, 16, [(8778, 4)], 0, 240m, "ClockmakingBench"),
        new("ClockmakingBench2", 13710, 8381, 25, [(1775, 1)], 0, 1m, "ClockmakingBench", Predecessor: "ClockmakingBench1"),
        new("ClockmakingBench3", 13711, 8382, 34, [(1775, 2)], 0, 2m, "ClockmakingBench", Predecessor: "ClockmakingBench2"),
        new("ClockmakingBench4", 13712, 8383, 42, [(8778, 2)], 0, 120m, "ClockmakingBench", Predecessor: "ClockmakingBench3"),
        new("RepairBench", 13713, 8389, 15, [(8778, 2)], 0, 120m, "WorkshopRepair"),
        new("Whetstone", 13714, 8390, 35, [(8778, 4), (3420, 1)], 0, 260m, "WorkshopRepair"),
        new("ArmourStand", 13715, 8391, 55, [(8778, 8), (3420, 1)], 0, 500m, "WorkshopRepair"),
        new("PlumingStand", 13716, 8392, 16, [(8778, 2)], 0, 120m, "WorkshopHeraldry"),
        new("ShieldEasel", 13717, 8393, 41, [(8780, 2)], 0, 180m, "WorkshopHeraldry"),
        new("BannerEasel", 13718, 8394, 66, [(8782, 2)], 0, 280m, "WorkshopHeraldry"),
        new("ToolStore1", 13699, 8384, 15, [(8778, 2)], 0, 120m, "ToolStore", ToolStoreTier: 1),
        new("ToolStore2", 13699, 8385, 25, [(8778, 2)], 0, 120m, "ToolStore", Predecessor: "ToolStore1", ToolStoreTier: 2),
        new("ToolStore3", 13699, 8386, 35, [(8778, 2)], 0, 120m, "ToolStore", Predecessor: "ToolStore2", ToolStoreTier: 3),
        new("ToolStore4", 13699, 8387, 44, [(8778, 2)], 0, 120m, "ToolStore", Predecessor: "ToolStore3", ToolStoreTier: 4),
        new("ToolStore5", 13699, 8388, 55, [(8778, 2)], 0, 121m, "ToolStore", Predecessor: "ToolStore4", ToolStoreTier: 5),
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
        new("OakWallDecoration", 13607, 8102, 16, [(8778, 2)], 0, 120m, "WallDecoration"),
        new("TeakWallDecoration", 13608, 8103, 36, [(8780, 2)], 0, 180m, "WallDecoration"),
        new("GildedWallDecoration", 13606, 8104, 56, [(8782, 3), (8784, 2)], 0, 1020m, "WallDecoration"),
        // Revision-742 Construction guide and the Bedroom recipe table.
        new("WoodenBed", 13148, 8031, 20, [(960, 3), (8790, 2)], 3, 117m, "Bed", Flatpack: 8576),
        new("OakBed", 13149, 8032, 30, [(8778, 3), (8790, 2)], 0, 210m, "Bed", Flatpack: 8578),
        new("LargeOakBed", 13150, 8033, 34, [(8778, 5), (8790, 2)], 0, 330m, "Bed", Flatpack: 8580),
        new("TeakBed", 13151, 8034, 40, [(8780, 3), (8790, 2)], 0, 300m, "Bed", Flatpack: 8582),
        new("LargeTeakBed", 13152, 8035, 45, [(8780, 5), (8790, 2)], 0, 480m, "Bed", Flatpack: 8584),
        new("FourPosterBed", 13153, 8036, 53, [(8782, 3), (8790, 2)], 0, 450m, "Bed", Flatpack: 8586),
        new("GildedFourPosterBed", 13154, 8037, 60, [(8782, 5), (8790, 2), (8784, 2)], 0, 1330m, "Bed", Flatpack: 8588),
        new("OakCapeRack", 18766, 9817, 54, [(8778, 4)], 0, 240m, "CapeRack", Flatpack: 9843, StorageCapacity: 1),
        new("TeakCapeRack", 18767, 9818, 63, [(8780, 4)], 0, 360m, "CapeRack", Flatpack: 9844, StorageCapacity: 2),
        new("MahoganyCapeRack", 18768, 9819, 72, [(8782, 4)], 0, 560m, "CapeRack", Flatpack: 9845, StorageCapacity: 3),
        new("GildedCapeRack", 18769, 9820, 81, [(8782, 4), (8784, 1)], 0, 860m, "CapeRack", Flatpack: 9846, StorageCapacity: 4),
        new("MarbleCapeRack", 18770, 9821, 90, [(8786, 1)], 0, 500m, "CapeRack", Flatpack: 9847, StorageCapacity: 5),
        new("MagicalCapeRack", 18771, 9822, 99, [(8788, 1)], 0, 1000m, "CapeRack", Flatpack: 9848, StorageCapacity: int.MaxValue),
        new("OakFancyDressBox", 18772, 9823, 44, [(8778, 2)], 0, 120m, "FancyDressBox", Flatpack: 9865, OpenObjectId: 18773, StorageCapacity: 2),
        new("TeakFancyDressBox", 18774, 9824, 62, [(8780, 2)], 0, 180m, "FancyDressBox", Flatpack: 9866, OpenObjectId: 18775, StorageCapacity: 4),
        new("MahoganyFancyDressBox", 18776, 9825, 80, [(8782, 2)], 0, 280m, "FancyDressBox", Flatpack: 9867, OpenObjectId: 18777, StorageCapacity: int.MaxValue),
        new("OakArmourCase", 18778, 9826, 46, [(8778, 3)], 0, 180m, "ArmourCase", Flatpack: 9859, OpenObjectId: 18779, StorageCapacity: 2),
        new("TeakArmourCase", 18780, 9827, 64, [(8780, 3)], 0, 270m, "ArmourCase", Flatpack: 9860, OpenObjectId: 18781, StorageCapacity: 4),
        new("MahoganyArmourCase", 18782, 9828, 82, [(8782, 3)], 0, 420m, "ArmourCase", Flatpack: 9861, OpenObjectId: 18783, StorageCapacity: int.MaxValue),
        new("OakMagicWardrobe", 18784, 9829, 42, [(8778, 4)], 0, 240m, "MagicWardrobe", Flatpack: 9852, OpenObjectId: 18785, StorageCapacity: 1),
        new("CarvedOakMagicWardrobe", 18786, 9830, 51, [(8778, 6)], 0, 360m, "MagicWardrobe", Flatpack: 9853, OpenObjectId: 18787, StorageCapacity: 2),
        new("TeakMagicWardrobe", 18788, 9831, 60, [(8780, 4)], 0, 360m, "MagicWardrobe", Flatpack: 9854, OpenObjectId: 18789, StorageCapacity: 3),
        new("CarvedTeakMagicWardrobe", 18790, 9832, 69, [(8780, 6)], 0, 540m, "MagicWardrobe", Flatpack: 9855, OpenObjectId: 18791, StorageCapacity: 4),
        new("MahoganyMagicWardrobe", 18792, 9833, 78, [(8782, 4)], 0, 560m, "MagicWardrobe", Flatpack: 9856, OpenObjectId: 18793, StorageCapacity: 5),
        new("GildedMagicWardrobe", 18794, 9834, 87, [(8782, 4), (8784, 1)], 0, 860m, "MagicWardrobe", Flatpack: 9857, OpenObjectId: 18795, StorageCapacity: 6),
        new("MarbleMagicWardrobe", 18796, 9835, 96, [(8786, 1)], 0, 500m, "MagicWardrobe", Flatpack: 9858, OpenObjectId: 18797, StorageCapacity: int.MaxValue),
        new("OakToyBox", 18798, 9836, 50, [(8778, 2)], 0, 120m, "ToyBox", Flatpack: 9849, OpenObjectId: 18799, StorageCapacity: 2),
        new("TeakToyBox", 18800, 9837, 68, [(8780, 2)], 0, 180m, "ToyBox", Flatpack: 9850, OpenObjectId: 18801, StorageCapacity: 4),
        new("MahoganyToyBox", 18802, 9838, 86, [(8782, 2)], 0, 280m, "ToyBox", Flatpack: 9851, OpenObjectId: 18803, StorageCapacity: int.MaxValue),
        new("OakTreasureChest", 18804, 9839, 48, [(8778, 2)], 0, 120m, "TreasureChest", Flatpack: 9862, OpenObjectId: 18805, StorageCapacity: 2),
        new("TeakTreasureChest", 18806, 9840, 66, [(8780, 2)], 0, 180m, "TreasureChest", Flatpack: 9863, OpenObjectId: 18807, StorageCapacity: 4),
        new("MahoganyTreasureChest", 18808, 9841, 84, [(8782, 2)], 0, 280m, "TreasureChest", Flatpack: 9864, OpenObjectId: 18809, StorageCapacity: int.MaxValue),
        new("ShoeBox", 13155, 8038, 20, [(960, 2)], 2, 58m, "Wardrobe", Flatpack: 8610),
        new("OakDrawers", 13156, 8039, 27, [(8778, 2)], 0, 120m, "Wardrobe", Flatpack: 8612),
        new("OakWardrobe", 13157, 8040, 39, [(8778, 3)], 0, 180m, "Wardrobe", Flatpack: 8614),
        new("TeakDrawers", 13158, 8041, 51, [(8780, 2)], 0, 180m, "Wardrobe", Flatpack: 8616),
        new("TeakWardrobe", 13159, 8042, 63, [(8780, 3)], 0, 270m, "Wardrobe", Flatpack: 8618),
        new("MahoganyWardrobe", 13160, 8043, 75, [(8782, 3)], 0, 420m, "Wardrobe", Flatpack: 8620),
        new("GildedWardrobe", 13161, 8044, 87, [(8782, 3), (8784, 1)], 0, 720m, "Wardrobe", Flatpack: 8622),
        new("ShavingStand", 13162, 8045, 21, [(960, 1), (1775, 1)], 1, 30m, "Dresser", Flatpack: 8596),
        new("OakShavingStand", 13163, 8046, 29, [(8778, 1), (1775, 1)], 0, 61m, "Dresser", Flatpack: 8598),
        new("OakDresser", 13164, 8047, 37, [(8778, 2), (1775, 1)], 0, 121m, "Dresser", Flatpack: 8600),
        new("TeakDresser", 13165, 8048, 46, [(8780, 2), (1775, 1)], 0, 181m, "Dresser", Flatpack: 8602),
        new("FancyTeakDresser", 13166, 8049, 56, [(8780, 2), (1775, 2)], 0, 182m, "Dresser", Flatpack: 8604),
        new("MahoganyDresser", 13167, 8050, 64, [(8782, 2), (1775, 1)], 0, 281m, "Dresser", Flatpack: 8606),
        new("GildedDresser", 13168, 8051, 74, [(8782, 2), (1775, 2), (8784, 1)], 0, 582m, "Dresser", Flatpack: 8608),
        new("OakClock", 13169, 8052, 25, [(8778, 2), (8792, 1)], 0, 142m, "Clock", Flatpack: 8590),
        new("TeakClock", 13170, 8053, 55, [(8780, 2), (8792, 1)], 0, 202m, "Clock", Flatpack: 8592),
        new("GildedClock", 13171, 8054, 85, [(8782, 2), (8792, 1), (8784, 1)], 0, 602m, "Clock", Flatpack: 8594),
        // Revision-742 preview and placement definitions, with requirements from the Garden recipe table.
        new("GardenPlant", 13431, 8180, 1, [(8431, 1)], 0, 31m, "GardenSmallPlant1", IsGardenPlant: true),
        new("GardenSmallFern", 13432, 8181, 6, [(8433, 1)], 0, 70m, "GardenSmallPlant1", IsGardenPlant: true),
        new("GardenFern", 13433, 8182, 12, [(8435, 1)], 0, 100m, "GardenSmallPlant1", IsGardenPlant: true),
        new("GardenDockLeaf", 13434, 8183, 1, [(8431, 1)], 0, 31m, "GardenSmallPlant2", IsGardenPlant: true),
        new("GardenThistle", 13435, 8184, 6, [(8433, 1)], 0, 70m, "GardenSmallPlant2", IsGardenPlant: true),
        new("GardenReeds", 13436, 8185, 12, [(8435, 1)], 0, 100m, "GardenSmallPlant2", IsGardenPlant: true),
        new("GardenBigFern", 13425, 8186, 1, [(8431, 1)], 0, 31m, "GardenBigPlant1", IsGardenPlant: true),
        new("GardenBush", 13426, 8187, 6, [(8433, 1)], 0, 70m, "GardenBigPlant1", IsGardenPlant: true),
        new("GardenTallPlant", 13427, 8188, 12, [(8435, 1)], 0, 100m, "GardenBigPlant1", IsGardenPlant: true),
        new("GardenShortPlant", 13428, 8189, 1, [(8431, 1)], 0, 31m, "GardenBigPlant2", IsGardenPlant: true),
        new("GardenLargeLeafPlant", 13429, 8190, 6, [(8433, 1)], 0, 70m, "GardenBigPlant2", IsGardenPlant: true),
        new("GardenHugePlant", 13430, 8191, 12, [(8435, 1)], 0, 100m, "GardenBigPlant2", IsGardenPlant: true),
        .. GardenTrees(),
        // Formal Garden foliage and fencing from the pinned cache and the room recipe table.
        new("OakStaircase", 13497, 8249, 27, [(8778, 10), (2353, 4)], 0, 680m, "HallStairsOrRug"),
        new("TeakStaircase", 13499, 8252, 48, [(8780, 10), (2353, 4)], 0, 980m, "HallStairsOrRug"),
        new("MarbleStaircase", 13501, 8255, 82, [(8782, 5), (8786, 5)], 0, 3200m, "HallStairsOrRug"),
        new("SpiralStaircase", 13503, 8258, 67, [(8780, 10), (3420, 7)], 0, 1040m, "HallStairsOrRug"),
        new("MarbleSpiral", 13505, 8259, 97, [(8780, 10), (8786, 7)], 0, 4400m, "HallStairsOrRug"),
        new("DungeonDecorativeBlood", 13312, 8125, 72, [(1763, 4)], 0, 4m, "DungeonDecoration"),
        new("DungeonDecorativePipe", 13311, 8126, 83, [(2353, 6)], 0, 120m, "DungeonDecoration"),
        new("DungeonHangingSkeleton", 13310, 8127, 94, [(964, 2), (526, 6)], 0, 3m, "DungeonDecoration"),
        new("DungeonCandles", 13342, 8128, 72, [(8778, 4), (33, 4)], 0, 243m, "DungeonLighting"),
        new("DungeonTorches", 13341, 8129, 84, [(8778, 4), (594, 4)], 0, 244m, "DungeonLighting"),
        new("DungeonSkullTorches", 13343, 8130, 94, [(8778, 4), (594, 4), (964, 4)], 0, 246m, "DungeonLighting"),
        new("DungeonOakDoor", 13344, 8122, 74, [(8778, 10)], 0, 600m, "DungeonDoor", Companion: 13345),
        new("DungeonSteelDoor", 13346, 8123, 84, [(8778, 10), (2353, 10)], 0, 800m, "DungeonDoor", Companion: 13347),
        new("DungeonMarbleDoor", 13348, 8124, 94, [(8786, 4)], 0, 2000m, "DungeonDoor", Companion: 13349),
        new("TreasureWoodenCrate", 13283, 8148, 75, [(960, 4)], 4, 116m, "DungeonTreasure"),
        new("TreasureOakChest", 13285, 8149, 78, [(8778, 4), (2353, 1)], 0, 260m, "DungeonTreasure"),
        new("TreasureTeakChest", 13287, 8150, 82, [(8780, 4), (2353, 1)], 0, 380m, "DungeonTreasure"),
        new("TreasureMahoganyChest", 13289, 8151, 86, [(8782, 4), (2353, 1)], 0, 580m, "DungeonTreasure"),
        new("TreasureMagicChest", 13291, 8152, 92, [(8782, 4), (8788, 1)], 0, 1560m, "DungeonTreasure"),
        new("DungeonSpikeTrap", 13356, 8143, 72, [(8778, 2), (2353, 2)], 0, 160m, "DungeonTrap"),
        new("DungeonManTrap", 13357, 8144, 76, [(8780, 2), (2353, 2)], 0, 220m, "DungeonTrap"),
        new("DungeonTangleVine", 13358, 8145, 81, [(8780, 2), (561, 20)], 0, 180m, "DungeonTrap"),
        new("DungeonMarbleTrap", 13359, 8146, 86, [(8786, 1), (2353, 2)], 0, 540m, "DungeonTrap"),
        new("DungeonTeleportTrap", 13360, 8147, 92, [(8788, 1), (563, 10)], 0, 1000m, "DungeonTrap"),
        new("DungeonSkeletonGuard", 13366, 8131, 70, [(526, 5), (964, 2)], 0, 100m, "DungeonGuard"),
        new("DungeonGuardDog", 13367, 8132, 74, [(8778, 2), (2353, 2)], 0, 160m, "DungeonGuard"),
        new("DungeonHobgoblinGuard", 13368, 8133, 78, [(8780, 2), (2353, 2)], 0, 220m, "DungeonGuard"),
        new("DungeonBabyRedDragon", 13372, 8134, 82, [(8782, 2), (8786, 1)], 0, 780m, "DungeonGuard"),
        new("DungeonHugeSpider", 13370, 8135, 86, [(8782, 2), (8790, 2)], 0, 310m, "DungeonGuard"),
        new("DungeonTrollGuard", 13369, 8136, 90, [(8782, 2), (8786, 1)], 0, 780m, "DungeonGuard"),
        new("TreasureDemon", 13378, 8138, 75, [(8782, 2), (560, 10)], 0, 280m, "TreasureMonster"),
        new("TreasureKalphiteSoldier", 13374, 8139, 80, [(8782, 2), (8786, 1)], 0, 780m, "TreasureMonster"),
        new("TreasureTokXil", 13377, 8140, 85, [(8782, 2), (8786, 1)], 0, 780m, "TreasureMonster"),
        new("TreasureDagannoth", 13376, 8141, 90, [(8782, 4), (8786, 2)], 0, 1560m, "TreasureMonster"),
        new("TreasureSteelDragon", 13375, 8142, 95, [(2353, 10), (8788, 2)], 0, 2200m, "TreasureMonster"),
        new("ElementalRuneCase", 13507, 8276, 41, [(8780, 2), (1775, 2), (554, 1), (555, 1), (556, 1), (557, 1)], 0, 190m, "RuneCase"),
        new("AdvancedRuneCase", 13508, 8277, 41, [(8780, 2), (1775, 2), (559, 1), (562, 1), (564, 1), (561, 1)], 0, 212m, "RuneCase"),
        // Skill Hall trophies and armour displays from the pinned 742 cache.
        new("MountedBass", 13488, 8267, 36, [(8778, 2), (7990, 1)], 0, 120m, "SkillFishingTrophy"),
        new("MountedSwordfish", 13489, 8268, 56, [(8780, 2), (7992, 1)], 0, 180m, "SkillFishingTrophy"),
        new("MountedShark", 13490, 8269, 76, [(8782, 2), (7994, 1)], 0, 280m, "SkillFishingTrophy"),
        new("MountedCrawlingHand", 13481, 8260, 38, [(8778, 2), (7982, 1)], 0, 120m, "SkillHeadTrophy"),
        new("MountedCockatriceHead", 13482, 8261, 48, [(8778, 2), (7983, 1)], 0, 120m, "SkillHeadTrophy"),
        new("MountedBasiliskHead", 13483, 8262, 58, [(8780, 2), (7984, 1)], 0, 180m, "SkillHeadTrophy"),
        new("MountedKuraskHead", 13484, 8263, 68, [(8780, 2), (7985, 1)], 0, 180m, "SkillHeadTrophy"),
        new("MountedAbyssalHead", 13485, 8264, 78, [(8782, 2), (7986, 1)], 0, 280m, "SkillHeadTrophy"),
        new("MountedKbdHead", 13486, 8265, 78, [(8782, 2), (7987, 1)], 0, 280m, "SkillHeadTrophy"),
        new("MountedKqHead", 13487, 8266, 78, [(8782, 2), (7988, 1)], 0, 280m, "SkillHeadTrophy"),
        new("MithrilArmourDisplay", 13491, 8270, 28, [(8778, 2), (1159, 1), (1121, 1), (1071, 1)], 0, 120m, "SkillArmourDisplay"),
        new("AdamantArmourDisplay", 13492, 8271, 28, [(8778, 2), (1161, 1), (1123, 1), (1073, 1)], 0, 120m, "SkillArmourDisplay"),
        new("RuneArmourDisplay", 13493, 8272, 28, [(8778, 2), (1163, 1), (1127, 1), (1079, 1)], 0, 120m, "SkillArmourDisplay"),
        new("BasicCastleWarsArmour", 34256, 8273, 42, [(8778, 2), (4069, 1), (4070, 1), (4071, 1)], 0, 120m, "SkillCastleWarsArmour"),
        new("DetailedCastleWarsArmour", 34263, 8274, 42, [(8780, 2), (4504, 1), (4505, 1), (4506, 1)], 0, 180m, "SkillCastleWarsArmour"),
        new("IntricateCastleWarsArmour", 34280, 8275, 42, [(8782, 2), (4509, 1), (4510, 1), (4511, 1)], 0, 280m, "SkillCastleWarsArmour"),
        // Quest Hall portraits, landscapes, swords, guild trophies, and maps from the pinned 742 cache.
        new("KingArthurPortrait", 13510, 8285, 35, [(8778, 2)], 0, 120m, "QuestPortrait"),
        new("ElenaPortrait", 13511, 8286, 35, [(8778, 2)], 0, 120m, "QuestPortrait"),
        new("GiantDwarfPortrait", 13512, 8287, 55, [(8780, 2)], 0, 180m, "QuestPortrait"),
        new("MiscellaniansPortrait", 13513, 8288, 75, [(8782, 2)], 0, 280m, "QuestPortrait"),
        new("LumbridgePainting", 13517, 8289, 44, [(8778, 2)], 0, 120m, "QuestLandscape"),
        new("DesertPainting", 13514, 8290, 55, [(8780, 2)], 0, 180m, "QuestLandscape"),
        new("MorytaniaPainting", 13518, 8291, 65, [(8780, 2)], 0, 180m, "QuestLandscape"),
        new("KaramjaPainting", 13516, 8292, 75, [(8782, 2)], 0, 280m, "QuestLandscape"),
        new("IsafdarPainting", 13515, 8293, 85, [(8782, 2)], 0, 280m, "QuestLandscape"),
        new("MountedSilverlight", 13519, 8279, 42, [(8780, 2), (2402, 1)], 0, 180m, "QuestSword"),
        new("MountedExcalibur", 13521, 8280, 42, [(8780, 2), (35, 1)], 0, 180m, "QuestSword"),
        new("MountedDarklight", 13520, 8281, 42, [(8780, 2), (6746, 1)], 0, 180m, "QuestSword"),
        new("MountedAntiDragonShield", 13522, 8282, 47, [(8780, 2), (1540, 1)], 0, 180m, "QuestGuildTrophy"),
        new("MountedAmuletOfGlory", 13523, 8283, 47, [(8780, 3), (1712, 1)], 0, 270m, "QuestGuildTrophy"),
        new("MountedCapeOfLegends", 13524, 8284, 47, [(8780, 3), (1052, 1)], 0, 270m, "QuestGuildTrophy"),
        new("SmallMap", 13525, 8294, 38, [(960, 1), (970, 1)], 1, 30m, "QuestMap"),
        new("MediumMap", 13526, 8295, 58, [(8778, 1), (970, 2)], 0, 60m, "QuestMap"),
        new("LargeMap", 13527, 8296, 78, [(8780, 1), (970, 3)], 0, 90m, "QuestMap"),
        // Games Room furnishings from the pinned 742 cache.
        new("JesterGame", 13390, 8159, 30, [(8778, 3), (8790, 1), (8792, 1)], 0, 210m, "GamesRoomGame"),
        new("TreasureHuntGame", 13379, 8160, 40, [(8780, 2), (3420, 2)], 0, 220m, "GamesRoomGame"),
        new("HangmanGame", 13404, 8161, 59, [(8782, 4), (954, 1), (3420, 2)], 0, 600m, "GamesRoomGame"),
        new("OakPrizeChest", 13385, 8165, 34, [(8778, 4), (2353, 1)], 0, 260m, "GamesPrizeChest"),
        new("TeakPrizeChest", 13387, 8166, 44, [(8780, 4), (2353, 1)], 0, 380m, "GamesPrizeChest"),
        new("MahoganyPrizeChest", 13389, 8167, 54, [(8782, 4), (2353, 1)], 0, 580m, "GamesPrizeChest"),
        new("ClayAttackStone", 13392, 8153, 39, [(1761, 10)], 0, 100m, "GamesAttackStone"),
        new("LimestoneAttackStone", 13393, 8154, 59, [(3420, 5)], 0, 100m, "GamesAttackStone"),
        new("MarbleAttackStone", 13394, 8155, 79, [(8786, 1)], 0, 500m, "GamesAttackStone"),
        new("LesserMagicalBalance", 13395, 8156, 37, [(556, 1), (555, 1), (557, 1), (554, 1), (2351, 1)], 0, 25m, "GamesElementalBalance"),
        new("MediumMagicalBalance", 13396, 8157, 57, [(556, 1), (555, 1), (557, 1), (554, 1), (2353, 1)], 0, 25m, "GamesElementalBalance"),
        new("GreaterMagicalBalance", 13397, 8158, 77, [(556, 1), (555, 1), (557, 1), (554, 1), (8784, 1)], 0, 300m, "GamesElementalBalance"),
        new("HoopAndStick", 13398, 8162, 30, [(8778, 2)], 0, 120m, "GamesRanging"),
        new("Dartboard", 13400, 8163, 54, [(8780, 2)], 0, 180m, "GamesRanging"),
        new("ArcheryTarget", 13402, 8164, 81, [(8782, 3)], 0, 420m, "GamesRanging"),
        // Menagerie pet house, feeder, and mini obelisk from the pinned 742 cache.
        new("OakPetHouse", 44828, 15227, 37, [(8778, 4)], 0, 240m, "MenageriePetHouse", StorageCapacity: 3),
        new("TeakPetHouse", 44829, 15228, 52, [(8780, 4)], 0, 360m, "MenageriePetHouse", Predecessor: "OakPetHouse", StorageCapacity: 5),
        new("MahoganyPetHouse", 44830, 15229, 67, [(8782, 4)], 0, 560m, "MenageriePetHouse", Predecessor: "TeakPetHouse", StorageCapacity: 7),
        new("ConsecratedPetHouse", 44831, 15230, 76, [(8782, 4), (8786, 1)], 0, 1060m, "MenageriePetHouse", Predecessor: "MahoganyPetHouse", StorageCapacity: 9),
        new("DesecratedPetHouse", 44832, 15231, 84, [(8782, 4), (8786, 1), (3420, 1)], 0, 1080m, "MenageriePetHouse", Predecessor: "ConsecratedPetHouse", StorageCapacity: 12),
        new("NaturalPetHouse", 44833, 15232, 92, [(8782, 4), (8788, 1)], 0, 1560m, "MenageriePetHouse", Predecessor: "DesecratedPetHouse", StorageCapacity: 15),
        new("OakPetFeeder", 44834, 15233, 37, [(8778, 2), (1923, 1)], 0, 120m, "MenageriePetFeeder"),
        new("TeakPetFeeder", 44835, 15234, 57, [(8780, 2), (1923, 1)], 0, 180m, "MenageriePetFeeder", Predecessor: "OakPetFeeder"),
        new("MahoganyPetFeeder", 44836, 15235, 77, [(8782, 2), (1923, 1)], 0, 280m, "MenageriePetFeeder", Predecessor: "TeakPetFeeder"),
        new("MiniObelisk", 44837, 15236, 75, [(8786, 2), (8784, 2)], 0, 1600m, "MenagerieObelisk"),
        new("GardenHabitat", 44562, 15222, 37, [(1761, 4)], 0, 40m, "MenagerieHabitat", Companion: 44563),
        new("JungleHabitat", 44628, 15223, 47, [(8780, 4), (1761, 4)], 0, 400m, "MenagerieHabitat", Companion: 44629),
        new("DesertHabitat", 44694, 15224, 57, [(3420, 4), (557, 10)], 0, 400m, "MenagerieHabitat", Companion: 44695),
        new("PolarHabitat", 44760, 15225, 77, [(8786, 1), (555, 10)], 0, 500m, "MenagerieHabitat", Companion: 44761),
        new("VolcanicHabitat", 44826, 15226, 92, [(8786, 2), (554, 10)], 0, 1000m, "MenagerieHabitat", Companion: 44827),
        // Oubliette prison cages and floor traps from the pinned 742 cache.
        new("OakCage", 13313, 8297, 65, [(8778, 10)], 0, 600m, "OubliettePrison", Companion: 13314),
        new("OakAndSteelCage", 13316, 8298, 70, [(8778, 10), (2353, 2)], 0, 640m, "OubliettePrison", Companion: 13317),
        new("SteelCage", 13319, 8299, 75, [(2353, 10)], 0, 200m, "OubliettePrison", Companion: 13320),
        new("SpikedCage", 13322, 8300, 80, [(2353, 15)], 0, 300m, "OubliettePrison", Companion: 13323),
        new("BoneCage", 13325, 8301, 85, [(526, 20), (2353, 5)], 0, 250m, "OubliettePrison", Companion: 13326),
        new("OublietteSpikes", 13334, 8302, 65, [(2353, 10)], 0, 200m, "OublietteFloor", Companion: 13335, Corner: 13336),
        new("OublietteTentaclePool", 13331, 8303, 71, [(555, 10), (557, 10), (8780, 4)], 0, 360m, "OublietteFloor", Companion: 13332, Corner: 13333),
        new("OublietteFlamePit", 13337, 8304, 77, [(554, 10), (8786, 1)], 0, 500m, "OublietteFloor", Companion: 13338, Corner: 13339),
        new("OublietteRocnar", 13373, 8305, 83, [(8786, 2), (8788, 1)], 0, 2000m, "OublietteFloor", Companion: 13340),
        // Combat Room weapon and glove racks from the pinned 742 cache.
        new("GloveRack", 13381, 8028, 34, [(8778, 2)], 0, 120m, "CombatRack"),
        new("WeaponsRack", 13382, 8029, 44, [(8780, 2)], 0, 180m, "CombatRack"),
        new("ExtraWeaponsRack", 13383, 8030, 54, [(8782, 2)], 0, 280m, "CombatRack"),
        new("TeakPortal", 13636, 8328, 50, [(8780, 3)], 0, 270m, "PortalFrame"),
        new("MahoganyPortal", 13637, 8329, 65, [(8782, 3)], 0, 420m, "PortalFrame"),
        new("MarblePortal", 13638, 8330, 80, [(8786, 3)], 0, 1500m, "PortalFrame"),
        new("TeleportFocus", 13640, 8331, 50, [(3420, 2)], 0, 40m, "PortalFocus"),
        new("GreaterTeleportFocus", 13641, 8332, 65, [(8786, 1)], 0, 500m, "PortalFocus"),
        new("ScryingPool", 13639, 8333, 80, [(8786, 4)], 0, 2000m, "PortalFocus"),
        new("OakLectern", 13642, 8334, 40, [(8778, 1)], 0, 60m, "StudyLectern"),
        new("EagleLectern", 13643, 8335, 47, [(8778, 2)], 0, 120m, "StudyLectern"),
        new("DemonLectern", 13644, 8336, 47, [(8778, 2)], 0, 120m, "StudyLectern"),
        new("TeakEagleLectern", 13645, 8337, 57, [(8780, 2)], 0, 180m, "StudyLectern"),
        new("TeakDemonLectern", 13646, 8338, 57, [(8780, 2)], 0, 180m, "StudyLectern"),
        new("MahoganyEagleLectern", 13647, 8339, 67, [(8782, 2), (8784, 1)], 0, 580m, "StudyLectern"),
        new("MahoganyDemonLectern", 13648, 8340, 67, [(8782, 2), (8784, 1)], 0, 580m, "StudyLectern"),
        new("WoodenTelescope", 13656, 8348, 44, [(8778, 2), (1775, 1)], 0, 121m, "StudyTelescope"),
        new("TeakTelescope", 13657, 8349, 64, [(8780, 2), (1775, 1)], 0, 181m, "StudyTelescope"),
        new("MahoganyTelescope", 13658, 8350, 84, [(8782, 2), (1775, 1)], 0, 281m, "StudyTelescope"),
        new("StudyAlchemicalChart", 13662, 8354, 43, [(8790, 2)], 0, 30m, "StudyChart"),
        new("StudyAstronomicalChart", 13663, 8355, 63, [(8790, 3)], 0, 45m, "StudyChart"),
        new("StudyInfernalChart", 13664, 8356, 83, [(8790, 4)], 0, 60m, "StudyChart"),
        new("StudyCrystalBall", 13659, 8351, 42, [(8780, 3), (567, 1)], 0, 280m, "StudyCrystal"),
        new("StudyElementalSphere", 13660, 8352, 54, [(8780, 3), (567, 1), (8784, 1)], 0, 580m, "StudyCrystal"),
        new("StudyCrystalOfPower", 13661, 8353, 66, [(8782, 2), (567, 1), (8784, 2)], 0, 890m, "StudyCrystal"),
        new("StudyGlobe", 13649, 8341, 41, [(8778, 3)], 0, 180m, "StudyGlobe"),
        new("StudyOrnamentalGlobe", 13650, 8342, 50, [(8780, 3)], 0, 270m, "StudyGlobe"),
        new("StudyLunarGlobe", 13651, 8343, 59, [(8780, 3), (8784, 1)], 0, 570m, "StudyGlobe"),
        new("StudyCelestialGlobe", 13652, 8344, 68, [(8780, 3), (8784, 1)], 0, 570m, "StudyGlobe"),
        new("StudyArmillarySphere", 13653, 8345, 77, [(8782, 2), (8784, 2), (2353, 4)], 0, 960m, "StudyGlobe"),
        new("StudySmallOrrery", 13654, 8346, 86, [(8782, 3), (8784, 3)], 0, 1320m, "StudyGlobe"),
        new("StudyLargeOrrery", 13655, 8347, 95, [(8782, 3), (8784, 5)], 0, 1420m, "StudyGlobe"),
        new("ThroneFloorDecoration", 13686, 8370, 61, [(8782, 5)], 0, 700m, "ThroneFloor"),
        new("OakThrone", 13665, 8357, 60, [(8778, 5), (8786, 1)], 0, 800m, "Throne"),
        new("TeakThrone", 13666, 8358, 67, [(8780, 5), (8786, 2)], 0, 1450m, "Throne"),
        new("MahoganyThrone", 13667, 8359, 74, [(8782, 5), (8786, 3)], 0, 2200m, "Throne"),
        new("GildedThrone", 13668, 8360, 81, [(8782, 5), (8786, 2), (8784, 3)], 0, 1700m, "Throne"),
        new("SkeletonThrone", 13669, 8361, 88, [(8788, 5), (8786, 4), (526, 5), (964, 2)], 0, 7003m, "Throne"),
        new("CrystalThrone", 13670, 8362, 95, [(8788, 15)], 0, 15000m, "Throne"),
        new("DemonicThrone", 13671, 8363, 99, [(8788, 25)], 0, 25000m, "Throne"),
        new("OakTrapdoor", 13675, 8367, 68, [(8778, 5)], 0, 300m, "ThroneTrapdoor"),
        new("TeakTrapdoor", 13676, 8368, 78, [(8780, 5)], 0, 450m, "ThroneTrapdoor"),
        new("MahoganyTrapdoor", 13677, 8369, 88, [(8782, 5)], 0, 700m, "ThroneTrapdoor"),
        new("OakLever", 13674, 8364, 68, [(8778, 1), (2351, 1)], 0, 80m, "ThroneLever"),
        new("TeakLever", 13672, 8365, 78, [(8780, 1), (2353, 1)], 0, 110m, "ThroneLever"),
        new("MahoganyLever", 13673, 8366, 88, [(8782, 1), (8784, 1)], 0, 440m, "ThroneLever"),
        new("GardenDungeonEntrance", 13409, 8172, 70, [(8786, 1)], 0, 500m, "GardenCentrepiece"),
        new("FormalGardenDungeonEntrance", 13409, 8172, 70, [(8786, 1)], 0, 500m, "FormalGardenCentrepiece"),
        new("GardenExitPortal", 13405, 8168, 1, [(2351, 10)], 0, 100m, "GardenCentrepiece"),
        new("GardenDecorativeRock", 13406, 8169, 5, [(3420, 5)], 0, 100m, "GardenCentrepiece"),
        new("GardenPond", 13407, 8170, 10, [(1761, 10)], 0, 100m, "GardenCentrepiece"),
        new("GardenImpStatue", 13408, 8171, 15, [(3420, 5), (1761, 5)], 0, 150m, "GardenCentrepiece"),
        new("FormalGardenExitPortal", 13405, 8168, 1, [(2351, 10)], 0, 100m, "FormalGardenCentrepiece"),
        new("FormalGardenGazebo", 13477, 8192, 65, [(8782, 8), (2353, 4)], 0, 1200m, "FormalGardenCentrepiece"),
        new("FormalGardenSmallFountain", 13478, 8193, 71, [(8786, 1)], 0, 500m, "FormalGardenCentrepiece"),
        new("FormalGardenLargeFountain", 13479, 8194, 75, [(8786, 2)], 0, 1000m, "FormalGardenCentrepiece"),
        new("FormalGardenPoshFountain", 13480, 8195, 81, [(8786, 3)], 0, 1500m, "FormalGardenCentrepiece"),
        .. FormalGardenFlowers(),
        new("FormalGardenBoundaryStones", 13449, 8196, 55, [(1761, 10)], 0, 100m, "FormalGardenFence"),
        new("FormalGardenWoodenFence", 13450, 8197, 59, [(960, 10)], 0, 280m, "FormalGardenFence"),
        new("FormalGardenStoneWall", 13451, 8198, 63, [(3420, 10)], 0, 200m, "FormalGardenFence"),
        new("FormalGardenIronRailings", 13452, 8199, 67, [(2351, 10), (3420, 6)], 0, 220m, "FormalGardenFence"),
        new("FormalGardenPicketFence", 13453, 8200, 71, [(8778, 10), (2353, 2)], 0, 640m, "FormalGardenFence"),
        new("FormalGardenFence", 13454, 8201, 75, [(8780, 10), (2353, 2)], 0, 940m, "FormalGardenFence"),
        new("FormalGardenMarbleWall", 13455, 8202, 79, [(8786, 8)], 0, 4000m, "FormalGardenFence"),
        new("FormalGardenThornyHedge", 13456, 8203, 56, [(8437, 1)], 0, 70m, "FormalGardenHedge", Companion: 13458, IsGardenPlant: true, Corner: 13457),
        new("FormalGardenNiceHedge", 13459, 8204, 60, [(8439, 1)], 0, 100m, "FormalGardenHedge", Companion: 13461, IsGardenPlant: true, Corner: 13460),
        new("FormalGardenSmallBoxHedge", 13462, 8205, 64, [(8441, 1)], 0, 122m, "FormalGardenHedge", Companion: 13464, IsGardenPlant: true, Corner: 13463),
        new("FormalGardenTopiaryHedge", 13465, 8206, 68, [(8443, 1)], 0, 141m, "FormalGardenHedge", Companion: 13467, IsGardenPlant: true, Corner: 13466),
        new("FormalGardenFancyHedge", 13468, 8207, 72, [(8445, 1)], 0, 158m, "FormalGardenHedge", Companion: 13470, IsGardenPlant: true, Corner: 13469),
        new("FormalGardenTallFancyHedge", 13471, 8208, 76, [(8447, 1)], 0, 223m, "FormalGardenHedge", Companion: 13473, IsGardenPlant: true, Corner: 13472),
        new("FormalGardenTallBoxHedge", 13474, 8209, 80, [(8449, 1)], 0, 316m, "FormalGardenHedge", Companion: 13476, IsGardenPlant: true, Corner: 13475),
    ];

    private static IEnumerable<FurnitureSeed> RugRecipes()
    {
        FurnitureSeed[] rugs =
        [
            new("BrownRug", 13590, 8316, 2, [(8790, 2)], 0, 30m, "Rug", Companion: 13589, Corner: 13588),
            new("Rug", 13593, 8317, 13, [(8790, 4)], 0, 60m, "Rug", Companion: 13592, Corner: 13591),
            new("OpulentRug", 13596, 8318, 65, [(8790, 4), (8784, 1)], 0, 360m, "Rug", Companion: 13595, Corner: 13594)
        ];

        foreach (var rug in rugs)
        {
            yield return rug;
            yield return rug with { Key = "Chapel" + rug.Key, ObjectId = rug.Companion, Companion = 0, HotspotGroup = "ChapelRug" };
            if (rug.Key != "BrownRug")
                yield return rug with { Key = "Hall" + rug.Key, HotspotGroup = "HallStairsOrRug" };
        }
    }

    private static IEnumerable<FurnitureSeed> GardenTrees()
    {
        (string Key, int Large, int Small, ushort Preview, byte Level, ushort Bag, decimal Experience)[] trees =
        [
            ("DeadTree", 13411, 13418, 8173, 5, 8417, 31),
            ("NiceTree", 13412, 13419, 8174, 10, 8419, 44),
            ("OakTree", 13413, 13420, 8175, 15, 8421, 70),
            ("WillowTree", 13414, 13421, 8176, 30, 8423, 100),
            ("MapleTree", 13415, 13423, 8177, 45, 8425, 122),
            ("YewTree", 13416, 13422, 8178, 60, 8427, 141),
            ("MagicTree", 13417, 13424, 8179, 75, 8429, 223),
        ];

        foreach (var (key, large, small, preview, level, bag, experience) in trees)
        {
            yield return new($"GardenBig{key}", large, preview, level, [(bag, 1)], 0, experience, "GardenBigTree", IsGardenPlant: true);
            yield return new($"Garden{key}", small, preview, level, [(bag, 1)], 0, experience, "GardenTree", IsGardenPlant: true);
        }
    }

    private static IEnumerable<FurnitureSeed> FormalGardenFlowers()
    {
        (string Key, string Plot, int Large, int Small, ushort Preview, byte Level, ushort Bag, decimal Experience)[] flowers =
        [
            ("Rosemary", "2", 13437, 13440, 8210, 66, 8451, 70),
            ("Daffodils", "2", 13438, 13441, 8211, 71, 8453, 100),
            ("Bluebells", "2", 13439, 13442, 8212, 76, 8455, 122),
            ("Sunflower", "1", 13443, 13446, 8213, 66, 8457, 70),
            ("Marigolds", "1", 13444, 13447, 8214, 71, 8459, 100),
            ("Roses", "1", 13445, 13448, 8215, 76, 8461, 122),
        ];

        foreach (var (key, plot, large, small, preview, level, bag, experience) in flowers)
        {
            yield return new($"FormalGardenBig{key}", large, preview, level, [(bag, 1)], 0, experience,
                $"FormalGardenBigPlant{plot}", IsGardenPlant: true);
            yield return new($"FormalGardenSmall{key}", small, preview, level, [(bag, 1)], 0, experience,
                $"FormalGardenSmallPlant{plot}", IsGardenPlant: true);
        }
    }

    private sealed record HotspotSeed(string Room, string Key, string Group, int Primary, int? Companion = null, int? Corner = null,
        int[]? AdditionalMarkers = null);

    private static readonly HotspotSeed[] Hotspots =
    [
        new("Garden", "BigTree", "GardenBigTree", 15362),
        new("Garden", "Tree", "GardenTree", 15363),
        new("Garden", "BigPlant1", "GardenBigPlant1", 15364),
        new("Garden", "BigPlant2", "GardenBigPlant2", 15365),
        new("Garden", "SmallPlant1", "GardenSmallPlant1", 15366),
        new("Garden", "SmallPlant2", "GardenSmallPlant2", 15367),
        new("Garden", "Centrepiece", "GardenCentrepiece", 15361),
        new("FormalGarden", "Centrepiece", "FormalGardenCentrepiece", 15368),
        new("FormalGarden", "Fence", "FormalGardenFence", 15369),
        new("FormalGarden", "Hedge", "FormalGardenHedge", 15370, 15371, 15372),
        new("FormalGarden", "BigPlant1", "FormalGardenBigPlant1", 15373),
        new("FormalGarden", "BigPlant2", "FormalGardenBigPlant2", 15374),
        new("FormalGarden", "SmallPlant1", "FormalGardenSmallPlant1", 15375),
        new("FormalGarden", "SmallPlant2", "FormalGardenSmallPlant2", 15376),
        new("Parlour", "ChairWest", "Chair", 15410),
        new("Parlour", "ChairNorthEast", "Chair", 15411),
        new("Parlour", "ChairEast", "Chair", 15412),
        new("Parlour", "Fireplace", "Fireplace", 15418),
        new("Parlour", "Rug", "Rug", 15413, 15414, 15415),
        new("Parlour", "Bookcase", "Bookcase", 15416),
        new("Parlour", "Curtains", "Curtain", 15419),
        new("Workshop", "Workbench", "Workbench", 15439, 15440),
        new("Workshop", "ToolStore", "ToolStore", 15443, AdditionalMarkers: [15444, 15445, 15446, 15447]),
        new("Workshop", "Clockmaking", "ClockmakingBench", 15441, 15442),
        new("Workshop", "Repair", "WorkshopRepair", 15448),
        new("Workshop", "Heraldry", "WorkshopHeraldry", 15450),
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
        new("DiningRoom", "WallDecoration", "WallDecoration", 15303),
        new("CostumeRoom", "CapeRack", "CapeRack", 18810),
        new("CostumeRoom", "FancyDressBox", "FancyDressBox", 18814),
        new("CostumeRoom", "ArmourCase", "ArmourCase", 18815),
        new("CostumeRoom", "MagicWardrobe", "MagicWardrobe", 18811),
        new("CostumeRoom", "ToyBox", "ToyBox", 18812),
        new("CostumeRoom", "TreasureChest", "TreasureChest", 18813),
        new("Bedroom", "Bed", "Bed", 15260),
        new("Bedroom", "Wardrobe", "Wardrobe", 15261),
        new("Bedroom", "Dresser", "Dresser", 15262),
        new("Bedroom", "Clock", "Clock", 15268),
        new("Bedroom", "Fireplace", "Fireplace", 15267),
        new("Bedroom", "Rug", "Rug", 15264, 15265, 15266),
        new("Bedroom", "Curtains", "Curtain", 15263),
        new("Chapel", "Rug", "ChapelRug", 15273, Corner: 15274),
        new("Chapel", "Window", "ChapelWindow", 13730),
        new("Chapel", "Lamps", "ChapelLamp", 15271),
        new("Chapel", "Altar", "ChapelAltar", 15270),
        new("Chapel", "Icon", "ChapelIcon", 15269),
        new("Chapel", "Musical", "ChapelMusical", 15276),
        new("Chapel", "Statues", "ChapelStatue", 15275),
        new("DungeonCorridor", "Decoration", "DungeonDecoration", 15331),
        new("DungeonCorridor", "Lighting", "DungeonLighting", 15330),
        new("DungeonJunction", "Decoration", "DungeonDecoration", 15331),
        new("DungeonJunction", "Lighting", "DungeonLighting", 15330),
        new("DungeonStairs", "Decoration", "DungeonDecoration", 15331),
        new("DungeonStairs", "Lighting", "DungeonLighting", 15330),
        new("Oubliette", "Decoration", "DungeonDecoration", 15331),
        new("Oubliette", "Lighting", "DungeonLighting", 15355),
        new("Oubliette", "Ladder", "ThroneTrapdoor", 15356),
        new("PortalChamber", "PortalWest", "PortalFrame", 15406),
        new("PortalChamber", "PortalNorth", "PortalFrame", 15407),
        new("PortalChamber", "PortalEast", "PortalFrame", 15408),
        new("PortalChamber", "Focus", "PortalFocus", 15409),
        new("Study", "Lectern", "StudyLectern", 15420),
        new("Study", "Globe", "StudyGlobe", 15421),
        new("Study", "Crystal", "StudyCrystal", 15422),
        new("Study", "Chart", "StudyChart", 15423),
        new("Study", "Telescope", "StudyTelescope", 15424),
        new("Study", "Bookcase", "Bookcase", 15425),
        new("ThroneRoom", "Floor", "ThroneFloor", 15427),
        new("ThroneRoom", "Throne", "Throne", 15426),
        new("ThroneRoom", "BenchWest", "DiningBench", 15436),
        new("ThroneRoom", "BenchEast", "DiningBench", 15437),
        new("ThroneRoom", "Trapdoor", "ThroneTrapdoor", 15438),
        new("ThroneRoom", "Lever", "ThroneLever", 15435),
        new("ThroneRoom", "WallDecoration", "WallDecoration", 15434),
        new("TreasureRoom", "Decoration", "DungeonDecoration", 15331),
        new("TreasureRoom", "Lighting", "DungeonLighting", 15330),
        new("TreasureRoom", "Treasure", "DungeonTreasure", 15256),
        new("TreasureRoom", "Door1", "DungeonDoor", 15326, 15327),
        new("DungeonCorridor", "Door1", "DungeonDoor", 15326, 15327),
        new("DungeonCorridor", "Door2", "DungeonDoor", 15328, 15329),
        new("DungeonJunction", "Door1", "DungeonDoor", 15326, 15327),
        new("DungeonJunction", "Door2", "DungeonDoor", 15328, 15329),
        new("DungeonStairs", "Door1", "DungeonDoor", 15326, 15327),
        new("DungeonStairs", "Door2", "DungeonDoor", 15328, 15329),
        new("DungeonCorridor", "Trap1", "DungeonTrap", 15324),
        new("DungeonCorridor", "Trap2", "DungeonTrap", 15325),
        new("DungeonCorridor", "Guard", "DungeonGuard", 15323),
        new("DungeonJunction", "Trap1", "DungeonTrap", 15324),
        new("DungeonJunction", "Trap2", "DungeonTrap", 15325),
        new("DungeonJunction", "Guard", "DungeonGuard", 15323),
        new("DungeonStairs", "Guard1", "DungeonGuard", 15336),
        new("DungeonStairs", "Guard2", "DungeonGuard", 15337),
        new("Oubliette", "Guard", "DungeonGuard", 15354),
        new("Oubliette", "Prison", "OubliettePrison", 15352, 15353),
        new("Oubliette", "Floor", "OublietteFloor", 15347, 15348, 15349),
        new("TreasureRoom", "Monster", "TreasureMonster", 15257),
        new("DungeonStairs", "StairsOrRug", "HallStairsOrRug", 15377, 15378, 15379, AdditionalMarkers: [15380]),
        new("SkillHall", "StairsOrRug", "HallStairsOrRug", 15377, 15378, 15379, AdditionalMarkers: [15380]),
        new("SkillHall", "RuneCase", "RuneCase", 15386),
        new("QuestHall", "StairsOrRug", "HallStairsOrRug", 15387, 15388, 15389, AdditionalMarkers: [15390]),
        new("SkillHall", "FishingTrophy", "SkillFishingTrophy", 15383),
        new("SkillHall", "HeadTrophy", "SkillHeadTrophy", 15382),
        new("SkillHall", "ArmourDisplay", "SkillArmourDisplay", 15384),
        new("SkillHall", "CastleWarsArmour", "SkillCastleWarsArmour", 34255),
        new("QuestHall", "Bookcase", "Bookcase", 15397),
        new("QuestHall", "Portrait", "QuestPortrait", 15392),
        new("QuestHall", "Landscape", "QuestLandscape", 15393),
        new("QuestHall", "Sword", "QuestSword", 15395),
        new("QuestHall", "GuildTrophy", "QuestGuildTrophy", 15394),
        new("QuestHall", "Map", "QuestMap", 15396),
        new("GamesRoom", "Game", "GamesRoomGame", 15342),
        new("GamesRoom", "PrizeChest", "GamesPrizeChest", 15343),
        new("GamesRoom", "AttackStone", "GamesAttackStone", 15344),
        new("GamesRoom", "ElementalBalance", "GamesElementalBalance", 15345),
        new("GamesRoom", "RangingGame", "GamesRanging", 15346),
        new("Menagerie", "PetHouse", "MenageriePetHouse", 44909),
        new("Menagerie", "PetFeeder", "MenageriePetFeeder", 44910),
        new("Menagerie", "Obelisk", "MenagerieObelisk", 44911),
        new("CombatRoom", "Storage", "CombatRack", 15296),
        new("CombatRoom", "WallDecoration", "WallDecoration", 15297),
        new("Menagerie", "Habitat", "MenagerieHabitat", 44907, 44908),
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
                RoomLimitsJson = JsonSerializer.Serialize(new[] { new { RequiredLevel = 1, Limit = 20 }, new { RequiredLevel = 38, Limit = 21 }, new { RequiredLevel = 44, Limit = 22 }, new { RequiredLevel = 50, Limit = 23 }, new { RequiredLevel = 56, Limit = 24 }, new { RequiredLevel = 62, Limit = 25 }, new { RequiredLevel = 68, Limit = 26 }, new { RequiredLevel = 74, Limit = 27 }, new { RequiredLevel = 80, Limit = 28 }, new { RequiredLevel = 86, Limit = 29 }, new { RequiredLevel = 92, Limit = 30 }, new { RequiredLevel = 96, Limit = 31 }, new { RequiredLevel = 99, Limit = 32 } }),
                HouseContentJson = JsonSerializer.Serialize(new
                {
                    Entrance = new { X = 2951, Y = 3222, Z = 0, Dimension = 0 },
                    EntranceObjectId = 15478,
                    ReturnPosition = new { X = 2953, Y = 3224, Z = 0, Dimension = 0 },
                    ExitPortalObjectId = 13405,
                    GardenCentrepieceObjectId = 15361,
                    DoorwayObjectIds = new[] { 15307, 15308, 15313, 15314, 15317 },
                    StarterRoomKey = new { Value = "Garden" },
                    StarterRoomPosition = new { X = 3, Y = 3, Floor = 0 },
                    Features = new
                    {
                        Fireplace = new { LogItemId = 1511, Experience = 80, BurnTicks = 50 },
                        ChapelLamp = new { IncenseItemId = 251, BurnTicks = 217 },
                        Lectern = new
                        {
                            SoftClayItemId = 1761,
                            TeleportTablets = new[]
                            {
                                new { SpellButtonId = 40, TabletItemId = 8007, RequiredEagleTier = 0 },
                                new { SpellButtonId = 43, TabletItemId = 8008, RequiredEagleTier = 1 },
                                new { SpellButtonId = 46, TabletItemId = 8009, RequiredEagleTier = 1 },
                                new { SpellButtonId = 51, TabletItemId = 8010, RequiredEagleTier = 2 }
                            },
                            EnchantTablets = new[]
                            {
                                new { SpellId = 0, TabletItemId = 8014, RequiredDemonTier = 1 },
                                new { SpellId = 1, TabletItemId = 8015, RequiredDemonTier = 3 },
                                new { SpellId = 4, TabletItemId = 8016, RequiredDemonTier = 1 },
                                new { SpellId = 5, TabletItemId = 8017, RequiredDemonTier = 2 },
                                new { SpellId = 6, TabletItemId = 8018, RequiredDemonTier = 2 },
                                new { SpellId = 7, TabletItemId = 8019, RequiredDemonTier = 3 },
                                new { SpellId = 8, TabletItemId = 8020, RequiredDemonTier = 3 },
                                new { SpellId = 9, TabletItemId = 8021, RequiredDemonTier = 3 }
                            }
                        },
                        StudyCrystal = new
                        {
                            Elements = new[]
                            {
                                new { Name = "Air", RuneItemId = 556 },
                                new { Name = "Water", RuneItemId = 555 },
                                new { Name = "Earth", RuneItemId = 557 },
                                new { Name = "Fire", RuneItemId = 554 }
                            },
                            StaffFamilies = new[]
                            {
                                new { RuneCost = 0, StaffItemIds = new[] { 1381, 1383, 1385, 1387 } },
                                new { RuneCost = 100, StaffItemIds = new[] { 1397, 1395, 1399, 1393 } },
                                new { RuneCost = 1000, StaffItemIds = new[] { 1405, 1403, 1407, 1401 } }
                            }
                        },
                        JunkRepairs = new[]
                        {
                            new
                            {
                                DamagedItemId = 687, MinimumRepairTier = 1, SkillId = 9, Experience = 8,
                                Results = new[] { new { ItemId = 882, UpperRoll = 35 }, new { ItemId = 884, UpperRoll = 77 }, new { ItemId = 886, UpperRoll = 95 }, new { ItemId = 888, UpperRoll = 100 } }
                            },
                            new
                            {
                                DamagedItemId = 689, MinimumRepairTier = 1, SkillId = 12, Experience = 14,
                                Results = new[] { new { ItemId = 1379, UpperRoll = 52 }, new { ItemId = 1381, UpperRoll = 64 }, new { ItemId = 1383, UpperRoll = 76 }, new { ItemId = 1385, UpperRoll = 88 }, new { ItemId = 1387, UpperRoll = 100 } }
                            },
                            new
                            {
                                DamagedItemId = 686, MinimumRepairTier = 2, SkillId = 13, Experience = 25,
                                Results = new[] { new { ItemId = 1277, UpperRoll = 25 }, new { ItemId = 1279, UpperRoll = 75 }, new { ItemId = 1281, UpperRoll = 87 }, new { ItemId = 1283, UpperRoll = 94 }, new { ItemId = 1285, UpperRoll = 98 }, new { ItemId = 1287, UpperRoll = 99 }, new { ItemId = 1289, UpperRoll = 100 } }
                            },
                            new
                            {
                                DamagedItemId = 697, MinimumRepairTier = 3, SkillId = 13, Experience = 25,
                                Results = new[] { new { ItemId = 1117, UpperRoll = 25 }, new { ItemId = 1115, UpperRoll = 75 }, new { ItemId = 1119, UpperRoll = 87 }, new { ItemId = 1125, UpperRoll = 94 }, new { ItemId = 1121, UpperRoll = 98 }, new { ItemId = 1123, UpperRoll = 99 }, new { ItemId = 1127, UpperRoll = 100 } }
                            }
                        },
                        BedroomAppearance = new
                        {
                            Beards = new[] { 14, 10, 11, 12, 13, 15, 16, 17 },
                            MaleHair = new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 },
                            FemaleHair = new[] { 45, 46, 47, 48, 49, 50, 51, 52, 53, 54 },
                            MaleHands = new[] { 33, 34 },
                            FemaleHands = new[] { 67, 68 },
                            MaleSleeves = new[] { 26, 27, 28, 29, 30, 31 },
                            FemaleSleeves = new[] { 61, 62, 63, 64, 65 },
                            MaleTops = new[] { 18, 19, 20, 21, 22, 23, 24 },
                            FemaleTops = new[] { 56, 57, 58, 59, 60 },
                            MaleLegs = new[] { 36, 37, 38, 39 },
                            FemaleLegs = new[] { 70, 71, 72, 73, 74, 75, 76, 77 }
                        },
                        PortalDestinations = new[]
                        {
                            new { Key = "Varrock", SpellButtonId = 40, ModelOffset = 0 },
                            new { Key = "Lumbridge", SpellButtonId = 43, ModelOffset = 1 },
                            new { Key = "Falador", SpellButtonId = 46, ModelOffset = 2 },
                            new { Key = "Camelot", SpellButtonId = 51, ModelOffset = 3 }
                        }
                    }
                })
            });
        }

        var existingRooms = await context.SkillsConstructionRooms.ToDictionaryAsync(room => room.RoomKey, StringComparer.OrdinalIgnoreCase, cancellationToken);
        foreach (var (key, name, x, y, level, coins) in Rooms)
        {
            if (existingRooms.TryGetValue(key, out var storedRoom))
            {
                if (key is ("DungeonStairs" or "DungeonCorridor" or "DungeonJunction" or "Oubliette" or "TreasureRoom") &&
                    storedRoom is { DisplayName: null, TemplateSourceX: null, TemplateSourceY: null })
                {
                    storedRoom.DisplayName = name;
                    storedRoom.TemplateSourceX = x;
                    storedRoom.TemplateSourceY = y;
                }
                continue;
            }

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

        var existingHotspots = await context.SkillsConstructionHotspots.ToListAsync(cancellationToken);
        var hotspotsByRoom = existingHotspots.ToLookup(hotspot => hotspot.RoomKey, StringComparer.OrdinalIgnoreCase);
        foreach (var hotspot in Hotspots)
        {
            var stored = hotspotsByRoom[hotspot.Room].SingleOrDefault(row => string.Equals(row.HotspotKey, hotspot.Key, StringComparison.OrdinalIgnoreCase));
            if (stored is not null)
            {
                if (hotspot.Group == "HallStairsOrRug" && stored.FurnitureGroup == hotspot.Group &&
                    stored.PrimaryMarkerId == hotspot.Primary && stored.CompanionMarkerId == hotspot.Companion &&
                    stored.CornerMarkerId == hotspot.Corner && stored.AdditionalMarkerIdsJson is null)
                    stored.AdditionalMarkerIdsJson = JsonSerializer.Serialize(hotspot.AdditionalMarkers);
                continue;
            }

            context.SkillsConstructionHotspots.Add(new SkillsConstructionHotspotDefinition
            {
                RoomKey = hotspot.Room,
                HotspotKey = hotspot.Key,
                FurnitureGroup = hotspot.Group,
                PrimaryMarkerId = hotspot.Primary,
                CompanionMarkerId = hotspot.Companion,
                CornerMarkerId = hotspot.Corner,
                AdditionalMarkerIdsJson = hotspot.AdditionalMarkers is { } markers ? JsonSerializer.Serialize(markers) : null
            });
        }

        var existingFurniture = await context.SkillsConstructionFurniture.ToListAsync(cancellationToken);
        var furnitureByKey = existingFurniture.ToDictionary(row => row.FurnitureKey, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, objectId, preview, level, ingredients, nails, experience, hotspotGroup, predecessor, flatpackLevelLimit, flatpack, cookingLevel, companion, isGardenPlant, corner, toolStoreTier, openObjectId, storageCapacity) in Furniture)
        {
            if (furnitureByKey.TryGetValue(key, out var existing))
            {
                if (existing.PlacedObjectId == 0)
                    existing.PlacedObjectId = objectId;
                if (existing.PreviewItemId == 0)
                    existing.PreviewItemId = preview;
                if (FurnitureContents.GetValueOrDefault(key) is { ThroneRoomBenchObjectId: > 0 } bench &&
                    JsonNode.Parse(existing.ContentJson) is JsonObject content &&
                    content[nameof(bench.ThroneRoomBenchObjectId)] is null)
                {
                    content[nameof(bench.ThroneRoomBenchObjectId)] = bench.ThroneRoomBenchObjectId;
                    existing.ContentJson = content.ToJsonString();
                }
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
                HammerItemId = isGardenPlant ? (ushort)0 : (ushort)2347,
                SawItemId = isGardenPlant ? (ushort)0 : (ushort)8794,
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
                ContentJson = JsonSerializer.Serialize(FurnitureContents.GetValueOrDefault(key) ??
                    new FurnitureContent([], CornerObjectId: corner, IsGardenPlant: isGardenPlant,
                        ToolStorePieces: toolStoreTier > 0 ? ToolStores[..toolStoreTier] : null,
                        OpenObjectId: openObjectId, StorageCapacity: storageCapacity))
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
