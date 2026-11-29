using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Database.Migrations.Seeding;

/// <summary>
/// Seeds the Smithing recipes that were previously hard-coded in the Smithing scripts. Existing bar definitions are left untouched.
/// </summary>
public sealed class SmithingDefinitionSeeder : IGameWorldSeeder
{
    private sealed record Ore(ushort ItemId, ushort Count = 1);
    private sealed record ForgingOption(ushort ProductId, ushort ProductCount, byte RequiredLevel, byte RequiredBarCount);
    private sealed record Bar(ushort Id, byte RequiredLevel, decimal SmeltingExperience, decimal ForgingExperience, Ore[] Ores, ForgingOption?[] Options);

    private static readonly Bar[] _bars =
    [
        new(2349, 1, 6.2m, 12.5m, [new(436), new(438)],
        [
            new(1205, 1, 1, 1), new(1351, 1, 1, 1), new(1422, 1, 2, 1), new(1139, 1, 1, 1), new(9375, 10, 3, 1),
            new(1277, 1, 4, 1), new(819, 10, 4, 1), new(4819, 15, 4, 1), new(1794, 1, 4, 1), null, null,
            new(39, 15, 5, 1), new(1321, 1, 5, 2), new(9420, 1, 6, 1), new(1291, 1, 6, 2), new(864, 5, 7, 1),
            new(1155, 1, 7, 2), new(1173, 1, 8, 2), null, new(1265, 1, 5, 2), new(1337, 1, 9, 3),
            new(1375, 1, 10, 3), new(1103, 1, 11, 3), new(1189, 1, 12, 3), new(3095, 1, 13, 2),
            new(1307, 1, 14, 3), new(1087, 1, 16, 3), new(1075, 1, 16, 3), new(1117, 1, 18, 5)
        ]),
        new(9467, 8, 8.0m, 17.0m, [new(668)], []),
        new(2351, 15, 12.5m, 25.0m, [new(440)],
        [
            new(1203, 1, 15, 1), new(1349, 1, 16, 1), new(1420, 1, 17, 1), new(1137, 1, 18, 1), new(9377, 10, 18, 1),
            new(1279, 1, 19, 1), new(820, 10, 19, 1), new(4820, 15, 19, 1), new(7225, 1, 17, 1), null, null,
            new(40, 15, 20, 1), new(1323, 1, 20, 2), new(9423, 1, 23, 1), new(1293, 1, 21, 2), new(863, 5, 22, 1),
            new(1153, 1, 22, 2), new(1175, 1, 23, 2), new(4540, 1, 26, 1), new(1267, 1, 20, 2), new(1335, 1, 24, 3),
            new(1363, 1, 24, 3), new(1101, 1, 26, 3), new(1191, 1, 27, 3), new(3096, 1, 28, 2),
            new(1309, 1, 29, 3), new(1081, 1, 31, 3), new(1067, 1, 31, 3), new(1115, 1, 33, 5)
        ]),
        new(2355, 20, 13.7m, 0m, [new(442)], []),
        new(2353, 30, 17.5m, 37.0m, [new(440), new(453, 2)],
        [
            new(1207, 1, 30, 1), new(1353, 1, 31, 1), new(1424, 1, 32, 1), new(1141, 1, 33, 1), new(9378, 10, 33, 1),
            new(1281, 1, 34, 1), new(821, 10, 34, 1), new(1539, 15, 34, 1), null, null, new(2370, 1, 36, 1),
            new(41, 15, 35, 1), new(1325, 1, 35, 2), new(9425, 1, 36, 1), new(1295, 1, 36, 2), new(865, 5, 37, 1),
            new(1157, 1, 37, 2), new(1177, 1, 38, 2), new(4544, 1, 49, 1), new(1269, 1, 35, 2), new(1339, 1, 39, 3),
            new(1365, 1, 40, 3), new(1105, 1, 41, 3), new(1193, 1, 42, 3), new(3097, 1, 43, 2),
            new(1311, 1, 44, 3), new(1083, 1, 46, 3), new(1069, 1, 46, 3), new(1119, 1, 48, 5)
        ]),
        new(2357, 40, 22.5m, 0m, [new(444)], []),
        new(2359, 50, 30.0m, 50.0m, [new(447), new(453, 4)],
        [
            new(1209, 1, 50, 1), new(1355, 1, 51, 1), new(1428, 1, 52, 1), new(1143, 1, 53, 1), new(9379, 10, 53, 1),
            new(1285, 1, 54, 1), new(822, 10, 54, 1), new(4822, 15, 54, 1), null, null, null,
            new(42, 15, 55, 1), new(1329, 1, 55, 2), new(9427, 1, 56, 1), new(1299, 1, 56, 2), new(866, 5, 57, 1),
            new(1159, 1, 57, 2), new(1181, 1, 58, 2), new(9416, 1, 59, 1), new(1273, 1, 55, 2), new(1343, 1, 59, 3),
            new(1369, 1, 60, 3), new(1109, 1, 61, 3), new(1197, 1, 62, 3), new(3099, 1, 63, 2),
            new(1315, 1, 64, 3), new(1085, 1, 66, 3), new(1071, 1, 66, 3), new(1121, 1, 68, 5)
        ]),
        new(2361, 70, 37.5m, 62.0m, [new(449), new(453, 6)], []),
        new(2363, 85, 50.0m, 75.0m, [new(451), new(453, 8)], []),
        new(21783, 80, 50.0m, 0m, [new(21779)], []),
        new(21784, 80, 50.0m, 0m, [new(21780)], []),
        new(21785, 80, 50.0m, 0m, [new(21781)], []),
        new(21786, 80, 50.0m, 0m, [new(21782)], [])
    ];

    private readonly HagalazDbContext _context;
    private readonly ILogger<SmithingDefinitionSeeder> _logger;

    public SmithingDefinitionSeeder(HagalazDbContext context, ILogger<SmithingDefinitionSeeder> logger)
    {
        _context = context;
        _logger = logger;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existingBarIds = await _context.SkillsSmithingBarDefinitions.Select(bar => bar.BarId).ToHashSetAsync(cancellationToken);
        for (var displayOrder = 0; displayOrder < _bars.Length; displayOrder++)
        {
            var bar = _bars[displayOrder];
            if (existingBarIds.Contains(bar.Id))
            {
                continue;
            }

            _context.SkillsSmithingBarDefinitions.Add(new SkillsSmithingBarDefinition
            {
                BarId = bar.Id,
                DisplayOrder = (byte)displayOrder,
                RequiredSmithingLevel = bar.RequiredLevel,
                SmeltingExperience = bar.SmeltingExperience,
                ForgingExperience = bar.ForgingExperience,
                OreRequirements = bar.Ores.Select((ore, position) => new SkillsSmithingOreRequirement
                {
                    BarId = bar.Id,
                    Position = (byte)position,
                    OreId = ore.ItemId,
                    OreCount = ore.Count
                }).ToList(),
                ForgingOptions = bar.Options.Select((option, position) => new SkillsSmithingForgingOption
                {
                    BarId = bar.Id,
                    Position = (byte)position,
                    ProductId = option?.ProductId,
                    ProductCount = option?.ProductCount ?? 0,
                    RequiredSmithingLevel = option?.RequiredLevel ?? 0,
                    RequiredBarCount = option?.RequiredBarCount ?? 0
                }).ToList()
            });
            _logger.LogInformation("Seeded Smithing bar definition {BarId}.", bar.Id);
        }

        await _context.SaveChangesAsync(cancellationToken);
    }
}
