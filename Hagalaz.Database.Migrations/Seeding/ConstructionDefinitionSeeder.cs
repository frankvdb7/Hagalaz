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
    private static readonly (string Key, int ObjectId, ushort PreviewItem, byte Level, ushort Plank, byte Planks, byte Nails, decimal Experience)[] Chairs =
    [
        ("CrudeWoodenChair", 13581, 8309, 1, 960, 2, 2, 66m),
        ("WoodenChair", 13582, 8310, 8, 960, 3, 3, 96m),
        ("RockingChair", 13583, 8311, 14, 960, 3, 3, 96m),
        ("OakChair", 13584, 8312, 19, 8778, 2, 0, 120m),
        ("OakArmchair", 13585, 8313, 26, 8778, 3, 0, 180m),
        ("TeakArmchair", 13586, 8314, 35, 8780, 2, 0, 180m),
        ("MahoganyArmchair", 13587, 8315, 50, 8782, 2, 0, 280m),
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

        var existingFurniture = await context.SkillsConstructionFurniture.ToListAsync(cancellationToken);
        var furnitureByKey = existingFurniture.ToDictionary(row => row.FurnitureKey, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, objectId, preview, level, plank, planks, nails, experience) in Chairs)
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
                PlankItemId = plank,
                PlankCount = planks,
                NailItemIds = nails > 0 ? "1539,4820,4821,4822,4823,4824" : string.Empty,
                NailCount = nails,
                HammerItemId = 2347,
                SawItemId = 8794,
                Experience = experience
            });
        }

        await context.SaveChangesAsync(cancellationToken);
    }
}
