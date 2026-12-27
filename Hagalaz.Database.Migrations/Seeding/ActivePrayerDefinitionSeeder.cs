using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Database.Migrations.Seeding;

/// <summary>
/// Deterministically seeds active standard prayer and Ancient Curse definitions,
/// including client activation bits and directional deactivation rules,
/// without overwriting existing operator-maintained rows.
/// </summary>
public sealed class ActivePrayerDefinitionSeeder(
    HagalazDbContext context,
    ILogger<ActivePrayerDefinitionSeeder> logger) : IGameWorldSeeder
{
    private readonly record struct ActivePrayerSpec(
        PrayerBook Book,
        byte SlotIndex,
        string PrayerKey,
        byte RequiredLevel,
        int BaseDrainIntervalMs,
        byte ActivationBit,
        byte[] DeactivatesSlots)
    {
        public SkillsActivePrayerDefinition ToEntity()
        {
            var book = Book.Value;
            var slot = SlotIndex;
            return new SkillsActivePrayerDefinition
            {
                PrayerBook = book,
                SlotIndex = slot,
                PrayerKey = PrayerKey,
                RequiredLevel = RequiredLevel,
                BaseDrainIntervalMs = BaseDrainIntervalMs,
                ActivationBit = ActivationBit,
                Deactivations = DeactivatesSlots.Select(targetSlot => new SkillsActivePrayerDeactivation
                {
                    PrayerBook = book,
                    SlotIndex = slot,
                    DeactivatesSlotIndex = targetSlot
                }).ToList()
            };
        }
    }

    private static readonly byte[] _sapDeactivates = [10, 11, 12, 13, 14, 15, 16, 19];
    private static readonly byte[] _leechDeactivates = [1, 2, 3, 4, 19];

    private static readonly ActivePrayerSpec[] _specs =
    [
        // Standard prayers (slots 0..29)
        new(PrayerBook.StandardBook, 0, nameof(NormalPrayer.ThickSkin), 1, 1200, 0, [5, 12, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 1, nameof(NormalPrayer.BurstOfStrength), 4, 1200, 1, [3, 4, 6, 11, 12, 14, 20, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 2, nameof(NormalPrayer.ClarityOfThought), 7, 1200, 2, [3, 4, 7, 11, 12, 15, 20, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 3, nameof(NormalPrayer.SharpEye), 8, 1200, 18, [1, 2, 4, 6, 7, 11, 12, 14, 15, 20, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 4, nameof(NormalPrayer.MysticWill), 9, 1200, 19, [1, 2, 3, 6, 7, 11, 12, 14, 15, 20, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 5, nameof(NormalPrayer.RockSkin), 10, 600, 3, [0, 13, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 6, nameof(NormalPrayer.SuperhumanStrength), 13, 600, 4, [1, 3, 4, 11, 12, 14, 20, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 7, nameof(NormalPrayer.ImprovedReflexes), 16, 600, 5, [2, 3, 4, 11, 12, 15, 20, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 8, nameof(NormalPrayer.RapidRestore), 19, 3600, 6, []),
        new(PrayerBook.StandardBook, 9, nameof(NormalPrayer.RapidHeal), 22, 1800, 7, [26]),
        new(PrayerBook.StandardBook, 10, nameof(NormalPrayer.ProtectItem), 25, 1800, 8, []),
        new(PrayerBook.StandardBook, 11, nameof(NormalPrayer.HawkEye), 26, 600, 20, [1, 2, 3, 4, 6, 7, 12, 14, 15, 20, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 12, nameof(NormalPrayer.MysticLore), 27, 600, 21, [1, 2, 3, 4, 6, 7, 11, 14, 15, 20, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 13, nameof(NormalPrayer.SteelSkin), 28, 300, 9, [0, 5, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 14, nameof(NormalPrayer.UltimateStrength), 31, 300, 10, [1, 3, 4, 6, 11, 12, 20, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 15, nameof(NormalPrayer.IncredibleReflexes), 34, 300, 11, [2, 3, 4, 7, 11, 12, 20, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 16, nameof(NormalPrayer.ProtectFromSummoning), 35, 300, 24, []),
        new(PrayerBook.StandardBook, 17, nameof(NormalPrayer.ProtectFromMagic), 37, 300, 12, [18, 19, 22, 23, 24]),
        new(PrayerBook.StandardBook, 18, nameof(NormalPrayer.ProtectFromRanged), 40, 300, 13, [17, 19, 22, 23, 24]),
        new(PrayerBook.StandardBook, 19, nameof(NormalPrayer.ProtectFromMelee), 43, 300, 14, [17, 18, 22, 23, 24]),
        new(PrayerBook.StandardBook, 20, nameof(NormalPrayer.EagleEye), 44, 300, 22, [1, 2, 3, 4, 5, 6, 7, 11, 12, 14, 15, 21, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 21, nameof(NormalPrayer.MysticMight), 45, 300, 23, [1, 2, 3, 4, 5, 6, 7, 11, 12, 14, 15, 20, 25, 27, 28, 29]),
        new(PrayerBook.StandardBook, 22, nameof(NormalPrayer.Retribution), 46, 1200, 15, [16, 17, 18, 19, 23, 24]),
        new(PrayerBook.StandardBook, 23, nameof(NormalPrayer.Redemption), 49, 600, 16, [16, 17, 18, 19, 22, 24]),
        new(PrayerBook.StandardBook, 24, nameof(NormalPrayer.Smite), 52, 180, 17, [16, 17, 18, 19, 22, 23]),
        new(PrayerBook.StandardBook, 25, nameof(NormalPrayer.Chivalry), 60, 180, 25, [0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 14, 15, 20, 21, 27, 28, 29]),
        new(PrayerBook.StandardBook, 26, nameof(NormalPrayer.RapidRenewal), 65, 240, 27, [9]),
        new(PrayerBook.StandardBook, 27, nameof(NormalPrayer.Piety), 70, 150, 26, [0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 14, 15, 20, 21, 25, 28, 29]),
        new(PrayerBook.StandardBook, 28, nameof(NormalPrayer.Rigour), 74, 200, 29, [0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 14, 15, 20, 21, 25, 27, 29]),
        new(PrayerBook.StandardBook, 29, nameof(NormalPrayer.Augury), 77, 180, 28, [0, 1, 2, 3, 4, 5, 6, 7, 11, 12, 13, 14, 15, 20, 21, 25, 27, 28]),

        // Ancient curses (slots 0..19)
        new(PrayerBook.CursesBook, 0, nameof(AncientCurses.ProtectItem), 50, 1800, 0, []),
        new(PrayerBook.CursesBook, 1, nameof(AncientCurses.SapWarrior), 50, 240, 1, _sapDeactivates),
        new(PrayerBook.CursesBook, 2, nameof(AncientCurses.SapRanger), 52, 240, 2, _sapDeactivates),
        new(PrayerBook.CursesBook, 3, nameof(AncientCurses.SapMage), 54, 240, 3, _sapDeactivates),
        new(PrayerBook.CursesBook, 4, nameof(AncientCurses.SapSpirit), 56, 240, 4, _sapDeactivates),
        new(PrayerBook.CursesBook, 5, nameof(AncientCurses.Berserker), 59, 1800, 5, []),
        new(PrayerBook.CursesBook, 6, nameof(AncientCurses.DeflectSummoning), 62, 300, 6, [17, 18]),
        new(PrayerBook.CursesBook, 7, nameof(AncientCurses.DeflectMagic), 65, 300, 7, [8, 9, 17, 18]),
        new(PrayerBook.CursesBook, 8, nameof(AncientCurses.DeflectMissiles), 68, 300, 8, [7, 9, 17, 18]),
        new(PrayerBook.CursesBook, 9, nameof(AncientCurses.DeflectMelee), 71, 300, 9, [7, 8, 17, 18]),
        new(PrayerBook.CursesBook, 10, nameof(AncientCurses.LeechAttack), 74, 360, 10, _leechDeactivates),
        new(PrayerBook.CursesBook, 11, nameof(AncientCurses.LeechRanged), 76, 360, 11, _leechDeactivates),
        new(PrayerBook.CursesBook, 12, nameof(AncientCurses.LeechMagic), 78, 360, 12, _leechDeactivates),
        new(PrayerBook.CursesBook, 13, nameof(AncientCurses.LeechDefence), 80, 360, 13, _leechDeactivates),
        new(PrayerBook.CursesBook, 14, nameof(AncientCurses.LeechStrength), 82, 360, 14, _leechDeactivates),
        new(PrayerBook.CursesBook, 15, nameof(AncientCurses.LeechEnergy), 84, 360, 15, _leechDeactivates),
        new(PrayerBook.CursesBook, 16, nameof(AncientCurses.LeechSpecialAttack), 86, 360, 16, _leechDeactivates),
        new(PrayerBook.CursesBook, 17, nameof(AncientCurses.Wrath), 89, 1200, 17, [6, 7, 8, 9, 18]),
        new(PrayerBook.CursesBook, 18, nameof(AncientCurses.SoulSplit), 92, 200, 18, [6, 7, 8, 9, 17]),
        new(PrayerBook.CursesBook, 19, nameof(AncientCurses.Turmoil), 95, 200, 19, [1, 2, 3, 4, 10, 11, 12, 13, 14, 15, 16])
    ];

    public static IReadOnlyList<SkillsActivePrayerDefinition> CreateDefinitions() =>
        Array.ConvertAll(_specs, static spec => spec.ToEntity());

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var missing = await FindMissingDefinitionsAsync(cancellationToken);
        if (missing.Length == 0)
        {
            return;
        }

        context.SkillsActivePrayerDefinitions.AddRange(missing);
        await context.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Seeded {Count} active prayer definitions.", missing.Length);
    }

    private async Task<SkillsActivePrayerDefinition[]> FindMissingDefinitionsAsync(CancellationToken cancellationToken)
    {
        var existingKeys = await context.SkillsActivePrayerDefinitions
            .AsNoTracking()
            .Select(d => new { d.PrayerBook, d.SlotIndex })
            .ToHashSetAsync(cancellationToken);

        return _specs
            .Where(spec => !existingKeys.Contains(new { PrayerBook = spec.Book.Value, spec.SlotIndex }))
            .Select(static spec => spec.ToEntity())
            .ToArray();
    }
}
