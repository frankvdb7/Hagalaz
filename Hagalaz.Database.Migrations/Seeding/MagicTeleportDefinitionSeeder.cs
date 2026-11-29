using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Database.Migrations.Seeding;

/// <summary>
/// Seeds the currently supported ordinary Standard, Ancient, and Lunar spellbook teleports.
/// Existing definitions are preserved so operator-managed values remain authoritative.
/// </summary>
public sealed class MagicTeleportDefinitionSeeder(HagalazDbContext context, ILogger<MagicTeleportDefinitionSeeder> logger) : IGameWorldSeeder
{
    private const SkillsMagicTeleportBook StandardBook = SkillsMagicTeleportBook.StandartBook;
    private const SkillsMagicTeleportBook AncientBook = SkillsMagicTeleportBook.AncientBook;
    private const SkillsMagicTeleportBook LunarBook = SkillsMagicTeleportBook.LunarBook;

    private const int Air = 556, Water = 555, Earth = 557, Fire = 554, Law = 563, Blood = 565, Soul = 566, Astral = 9075;

    private static readonly SkillsMagicTeleportDefinition[] _definitions =
    [
        new() { ButtonId = 37, SpellBook = StandardBook, CoordX = 2413, CoordY = 2840, CoordZ = 0, Distance = 5, RequiredLevel = 10, Experience = 19m, RequiredRunes = $"{Law},{Water},{Air}", RequiredRunesCount = "1,1,1" },
        new() { ButtonId = 40, SpellBook = StandardBook, CoordX = 3213, CoordY = 3428, CoordZ = 0, Distance = 5, RequiredLevel = 25, Experience = 35m, RequiredRunes = $"{Law},{Fire},{Air}", RequiredRunesCount = "1,1,3" },
        new() { ButtonId = 43, SpellBook = StandardBook, CoordX = 3222, CoordY = 3218, CoordZ = 0, Distance = 4, RequiredLevel = 31, Experience = 41m, RequiredRunes = $"{Law},{Earth},{Air}", RequiredRunesCount = "1,1,3" },
        new() { ButtonId = 46, SpellBook = StandardBook, CoordX = 2965, CoordY = 3380, CoordZ = 0, Distance = 4, RequiredLevel = 37, Experience = 48m, RequiredRunes = $"{Law},{Water},{Air}", RequiredRunesCount = "1,1,3" },
        new() { ButtonId = 51, SpellBook = StandardBook, CoordX = 2757, CoordY = 3478, CoordZ = 0, Distance = 3, RequiredLevel = 45, Experience = 55.5m, RequiredRunes = $"{Law},{Air}", RequiredRunesCount = "1,5" },
        new() { ButtonId = 57, SpellBook = StandardBook, CoordX = 2662, CoordY = 3307, CoordZ = 0, Distance = 6, RequiredLevel = 51, Experience = 61m, RequiredRunes = $"{Law},{Water}", RequiredRunesCount = "2,2" },
        new() { ButtonId = 62, SpellBook = StandardBook, CoordX = 2931, CoordY = 4711, CoordZ = 0, Distance = 3, RequiredLevel = 58, Experience = 68m, RequiredRunes = $"{Law},{Earth}", RequiredRunesCount = "2,2" },
        new() { ButtonId = 69, SpellBook = StandardBook, CoordX = 2891, CoordY = 3678, CoordZ = 0, Distance = 3, RequiredLevel = 61, Experience = 71m, RequiredRunes = $"{Law},{Fire}", RequiredRunesCount = "2,2" },

        new() { ButtonId = 40, SpellBook = AncientBook, CoordX = 3097, CoordY = 9869, CoordZ = 0, Distance = 1, RequiredLevel = 54, Experience = 64m, RequiredRunes = $"{Law},{Fire},{Air}", RequiredRunesCount = "2,1,1" },
        new() { ButtonId = 41, SpellBook = AncientBook, CoordX = 3308, CoordY = 3332, CoordZ = 0, Distance = 1, RequiredLevel = 60, Experience = 70m, RequiredRunes = $"{Law},{Soul}", RequiredRunesCount = "2,1" },
        new() { ButtonId = 42, SpellBook = AncientBook, CoordX = 3494, CoordY = 3477, CoordZ = 0, Distance = 2, RequiredLevel = 66, Experience = 76m, RequiredRunes = $"{Law},{Blood}", RequiredRunesCount = "2,1" },
        new() { ButtonId = 43, SpellBook = AncientBook, CoordX = 3003, CoordY = 3470, CoordZ = 0, Distance = 2, RequiredLevel = 72, Experience = 82m, RequiredRunes = $"{Law},{Water}", RequiredRunesCount = "2,4" },
        new() { ButtonId = 44, SpellBook = AncientBook, CoordX = 2966, CoordY = 3696, CoordZ = 0, Distance = 2, RequiredLevel = 78, Experience = 88m, RequiredRunes = $"{Law},{Fire},{Air}", RequiredRunesCount = "2,3,2" },
        new() { ButtonId = 45, SpellBook = AncientBook, CoordX = 3185, CoordY = 3664, CoordZ = 0, Distance = 3, RequiredLevel = 84, Experience = 94m, RequiredRunes = $"{Law},{Soul}", RequiredRunesCount = "2,2" },
        new() { ButtonId = 46, SpellBook = AncientBook, CoordX = 3287, CoordY = 3883, CoordZ = 0, Distance = 2, RequiredLevel = 90, Experience = 100m, RequiredRunes = $"{Law},{Blood}", RequiredRunesCount = "2,2" },
        new() { ButtonId = 47, SpellBook = AncientBook, CoordX = 2972, CoordY = 3873, CoordZ = 0, Distance = 2, RequiredLevel = 96, Experience = 106m, RequiredRunes = $"{Law},{Water}", RequiredRunesCount = "2,8" },

        new() { ButtonId = 43, SpellBook = LunarBook, CoordX = 2110, CoordY = 3915, CoordZ = 0, Distance = 2, RequiredLevel = 69, Experience = 66m, RequiredRunes = $"{Astral},{Law},{Earth}", RequiredRunesCount = "2,1,2" },
        new() { ButtonId = 54, SpellBook = LunarBook, CoordX = 2455, CoordY = 3234, CoordZ = 0, Distance = 1, RequiredLevel = 71, Experience = 69m, RequiredRunes = $"{Astral},{Law},{Earth}", RequiredRunesCount = "2,1,6" },
        new() { ButtonId = 67, SpellBook = LunarBook, CoordX = 3007, CoordY = 3321, CoordZ = 0, Distance = 2, RequiredLevel = 72, Experience = 70m, RequiredRunes = $"{Astral},{Law},{Air}", RequiredRunesCount = "2,1,2" },
        new() { ButtonId = 47, SpellBook = LunarBook, CoordX = 2541, CoordY = 3760, CoordZ = 0, Distance = 2, RequiredLevel = 72, Experience = 71m, RequiredRunes = $"{Astral},{Law},{Water}", RequiredRunesCount = "2,1,1" },
        new() { ButtonId = 22, SpellBook = LunarBook, CoordX = 2519, CoordY = 3571, CoordZ = 0, Distance = 2, RequiredLevel = 75, Experience = 76m, RequiredRunes = $"{Astral},{Law},{Fire}", RequiredRunesCount = "2,2,3" },
        new() { ButtonId = 69, SpellBook = LunarBook, CoordX = 2636, CoordY = 3340, CoordZ = 0, Distance = 2, RequiredLevel = 76, Experience = 76m, RequiredRunes = $"{Astral},{Law},{Water}", RequiredRunesCount = "2,1,5" },
        new() { ButtonId = 41, SpellBook = LunarBook, CoordX = 2660, CoordY = 3157, CoordZ = 0, Distance = 2, RequiredLevel = 78, Experience = 80m, RequiredRunes = $"{Astral},{Law},{Water}", RequiredRunesCount = "2,2,4" },
        new() { ButtonId = 40, SpellBook = LunarBook, CoordX = 2613, CoordY = 3381, CoordZ = 0, Distance = 2, RequiredLevel = 85, Experience = 89m, RequiredRunes = $"{Astral},{Law},{Water}", RequiredRunesCount = "3,3,8" },
        new() { ButtonId = 44, SpellBook = LunarBook, CoordX = 2805, CoordY = 3434, CoordZ = 0, Distance = 2, RequiredLevel = 87, Experience = 92m, RequiredRunes = $"{Astral},{Law},{Water}", RequiredRunesCount = "3,3,10" },
        new() { ButtonId = 51, SpellBook = LunarBook, CoordX = 2952, CoordY = 3931, CoordZ = 0, Distance = 2, RequiredLevel = 89, Experience = 96m, RequiredRunes = $"{Astral},{Law},{Water}", RequiredRunesCount = "3,3,8" }
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existing = (await context.SkillsMagicTeleportDefinitions.AsNoTracking()
            .Select(definition => new { definition.ButtonId, definition.SpellBook })
            .ToListAsync(cancellationToken))
            .Select(definition => (definition.ButtonId, definition.SpellBook))
            .ToHashSet();

        foreach (var definition in CreateDefinitions().Where(definition => !existing.Contains((definition.ButtonId, definition.SpellBook))))
        {
            context.SkillsMagicTeleportDefinitions.Add(definition);
            logger.LogInformation("Seeded {SpellBook} teleport definition {ButtonId}.", definition.SpellBook, definition.ButtonId);
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public static IReadOnlyList<SkillsMagicTeleportDefinition> CreateDefinitions() => _definitions.Select(definition => new SkillsMagicTeleportDefinition
    {
        ButtonId = definition.ButtonId,
        SpellBook = definition.SpellBook,
        CoordX = definition.CoordX,
        CoordY = definition.CoordY,
        CoordZ = definition.CoordZ,
        Distance = definition.Distance,
        RequiredLevel = definition.RequiredLevel,
        Experience = definition.Experience,
        RequiredRunes = definition.RequiredRunes,
        RequiredRunesCount = definition.RequiredRunesCount
    }).ToArray();
}
