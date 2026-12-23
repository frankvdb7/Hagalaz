using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Database.Migrations.Seeding;

/// <summary>
/// Seeds the supported miscellaneous Magic spell requirements and base experience.
/// Existing definitions are preserved so operator changes are not overwritten.
/// </summary>
public sealed class MagicMiscSpellDefinitionSeeder(HagalazDbContext context, ILogger<MagicMiscSpellDefinitionSeeder> logger) : IGameWorldSeeder
{
    private static readonly SkillsMagicMiscSpellDefinition[] _definitions =
    [
        new() { SpellId = "BonesToBananas", RequiredLevel = 15, BaseExperience = 25m, RequiredRunes = "557,555,561", RequiredRuneCounts = "2,2,1" },
        new() { SpellId = "BonesToPeaches", RequiredLevel = 60, BaseExperience = 35.5m, RequiredRunes = "561,555,557", RequiredRuneCounts = "2,4,4" },
        new() { SpellId = "LowLevelAlchemy", RequiredLevel = 21, BaseExperience = 31m, RequiredRunes = "554,561", RequiredRuneCounts = "3,1" },
        new() { SpellId = "HighLevelAlchemy", RequiredLevel = 55, BaseExperience = 65m, RequiredRunes = "554,561", RequiredRuneCounts = "5,1" },
        new() { SpellId = "EnchantSapphire", RequiredLevel = 7, BaseExperience = 17.5m, RequiredRunes = "564,555", RequiredRuneCounts = "1,1" },
        new() { SpellId = "EnchantEmerald", RequiredLevel = 27, BaseExperience = 37m, RequiredRunes = "564,556", RequiredRuneCounts = "1,3" },
        new() { SpellId = "EnchantRuby", RequiredLevel = 49, BaseExperience = 59m, RequiredRunes = "564,554", RequiredRuneCounts = "1,5" },
        new() { SpellId = "EnchantDiamond", RequiredLevel = 57, BaseExperience = 67m, RequiredRunes = "564,557", RequiredRuneCounts = "1,10" },
        new() { SpellId = "EnchantDragonstone", RequiredLevel = 68, BaseExperience = 78m, RequiredRunes = "564,555,557", RequiredRuneCounts = "1,15,15" },
        new() { SpellId = "EnchantOnyx", RequiredLevel = 87, BaseExperience = 97m, RequiredRunes = "564,557,554", RequiredRuneCounts = "1,20,20" }
    ];

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existing = (await context.SkillsMagicMiscSpellDefinitions.AsNoTracking()
            .Select(definition => definition.SpellId).ToListAsync(cancellationToken)).ToHashSet(StringComparer.Ordinal);

        foreach (var definition in CreateDefinitions().Where(definition => !existing.Contains(definition.SpellId)))
        {
            context.SkillsMagicMiscSpellDefinitions.Add(definition);
            logger.LogInformation("Seeded miscellaneous Magic spell definition {SpellId}.", definition.SpellId);
        }

        await context.SaveChangesAsync(cancellationToken);
    }

    public static IReadOnlyList<SkillsMagicMiscSpellDefinition> CreateDefinitions() => _definitions;
}
