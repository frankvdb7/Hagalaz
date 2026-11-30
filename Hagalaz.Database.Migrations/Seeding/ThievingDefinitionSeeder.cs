using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Database.Migrations.Seeding;

/// <summary>Seeds the Thieving definitions that were previously embedded in skill scripts.</summary>
public sealed class ThievingDefinitionSeeder : IGameWorldSeeder
{
    private sealed record Pickpocket(int RequiredLevel, decimal Experience, byte FailureDamage, byte ExtraLootThievingLevel, byte ExtraLootAgilityLevel, ushort[] NpcIds);
    private sealed record Stall(byte RequiredLevel, decimal Experience, int RespawnTicks, short NpcOwnerId, int EmptyGameObjectId, int[] GameObjectIds);

    private static readonly Pickpocket[] _pickpockets =
    [
        new(1, 8.0m, 10, 11, 1, [1, 2, 3, 4, 5, 6, 16, 24, 170]),
        new(10, 14.5m, 10, 20, 10, [7, 1757, 1758, 1760]),
        new(15, 18.5m, 10, 25, 15, [1715]),
        new(20, 22.2m, 20, 30, 20, [1714, 1716]),
        new(20, 22.5m, 30, 30, 20, [1710, 1711, 1712]),
        new(25, 26.0m, 20, 35, 25, [15, 18]),
        new(32, 36.5m, 20, 42, 32, [187, 2267, 2268, 2269, 8122]),
        new(36, 40.0m, 10, 46, 36, [5752, 5753, 5754, 5755, 5756, 5757, 5758, 5759, 5760, 5761, 5762, 5763, 5764, 5765, 5766, 5767, 5768]),
        new(38, 43.0m, 30, 48, 38, [2234, 2235]),
        new(40, 46.8m, 20, 50, 40, [9, 32, 206, 296, 297, 298, 299, 344, 346, 368, 678, 812, 3228, 3229, 3230, 3231, 3407, 3408]),
        new(45, 65.0m, 20, 55, 45, [2462]),
        new(55, 84.3m, 30, 65, 55, [23, 26]),
        new(65, 137.5m, 50, 75, 65, [1905]),
        new(70, 151.8m, 30, 80, 70, [20, 2256]),
        new(70, 150.0m, 60, byte.MaxValue, byte.MaxValue, [13195, 13212, 13213]),
        new(75, 198.3m, 10, 85, 75, [66, 67, 68, 168, 169, 2249, 2250, 2251, 2371, 2649, 2650, 6002, 6004]),
        new(80, 273.3m, 40, 90, 80, [21]),
        new(90, 556.5m, 10, byte.MaxValue, byte.MaxValue, [2109, 2110, 2111, 2112, 2113, 2114, 2115, 2116, 2117, 2118, 2119, 2120, 2121, 2122, 2123, 2124, 2125, 2126])
    ];

    private static readonly Stall[] _stalls =
    [
        new(2, 10.0m, 2, -1, 634, [4706, 4708]),
        new(5, 16.0m, 4, -1, 34381, [34384]),
        new(5, 16.0m, 17, -1, 34381, []),
        new(5, 16.0m, 17, -1, 34381, []),
        new(5, 16.0m, 17, -1, 34381, []),
        new(5, 16.0m, 15, -1, 34381, []),
        new(15, 10.0m, 17, -1, 34381, []),
        new(20, 24.0m, 8, -1, 34381, [34383]),
        new(22, 27.0m, 25, -1, 34381, [14011]),
        new(27, 10.0m, 25, -1, 2047, []),
        new(35, 36.0m, 25, -1, 34381, [34387]),
        new(42, 42.0m, 25, -1, 34381, []),
        new(49, 52.0m, 28, -1, 34381, []),
        new(50, 54.0m, 50, -1, 34381, [34382]),
        new(65, 81.3m, 133, -1, 34381, [34386]),
        new(65, 100.0m, 100, -1, 34381, []),
        new(65, 160.0m, 100, -1, 34381, []),
        new(75, 160.0m, 300, -1, 34381, []),
        new(1, 10.0m, 5, -1, -1, [4111]),
        new(20, 20.0m, 5, -1, -1, [4116]),
        new(40, 40.0m, 5, -1, -1, [4121]),
        new(60, 65.0m, 5, -1, -1, [4126]),
        new(80, 130.0m, 5, -1, -1, [59731])
    ];

    private readonly HagalazDbContext _context;
    private readonly ILogger<ThievingDefinitionSeeder> _logger;

    public ThievingDefinitionSeeder(HagalazDbContext context, ILogger<ThievingDefinitionSeeder> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existingPickpocketIds = await _context.SkillsThievingPickpocketDefinitions
            .Select(definition => definition.DefinitionId).ToHashSetAsync(cancellationToken);
        for (var index = 0; index < _pickpockets.Length; index++)
        {
            var definitionId = index + 1;
            if (existingPickpocketIds.Contains(definitionId))
            {
                continue;
            }

            var definition = _pickpockets[index];
            _context.SkillsThievingPickpocketDefinitions.Add(new SkillsThievingPickpocketDefinition
            {
                DefinitionId = definitionId,
                RequiredLevel = (byte)definition.RequiredLevel,
                Experience = definition.Experience,
                FailureDamage = definition.FailureDamage,
                ExtraLootThievingLevel = definition.ExtraLootThievingLevel,
                ExtraLootAgilityLevel = definition.ExtraLootAgilityLevel,
                Npcs = [.. definition.NpcIds.Select(npcId => new SkillsThievingPickpocketNpc
                {
                    DefinitionId = definitionId,
                    NpcId = npcId
                })]
            });
            _logger.LogInformation("Seeded Thieving pickpocket definition {DefinitionId}.", definitionId);
        }

        var existingStallIds = await _context.SkillsThievingStallDefinitions
            .Select(definition => definition.DefinitionId).ToHashSetAsync(cancellationToken);
        for (var index = 0; index < _stalls.Length; index++)
        {
            var definitionId = index + 1;
            if (existingStallIds.Contains(definitionId))
            {
                continue;
            }

            var definition = _stalls[index];
            _context.SkillsThievingStallDefinitions.Add(new SkillsThievingStallDefinition
            {
                DefinitionId = definitionId,
                RequiredLevel = definition.RequiredLevel,
                Experience = definition.Experience,
                RespawnTicks = definition.RespawnTicks,
                NpcOwnerId = definition.NpcOwnerId,
                EmptyGameObjectId = definition.EmptyGameObjectId,
                GameObjects = [.. definition.GameObjectIds.Select(gameObjectId => new SkillsThievingStallGameObject
                {
                    DefinitionId = definitionId,
                    GameObjectId = gameObjectId
                })]
            });
            _logger.LogInformation("Seeded Thieving stall definition {DefinitionId}.", definitionId);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
