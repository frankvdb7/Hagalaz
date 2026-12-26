using Hagalaz.Data;
using Hagalaz.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Database.Migrations.Seeding;

/// <summary>
///     Seeds the 63 canonical TzHaar Fight Cave wave definitions using the greedy base-2 tier decomposition.
///     Only waves whose <see cref="MinigamesTzhaarCaveWave.WaveId" /> is absent are inserted; existing waves are never modified.
/// </summary>
public sealed class TzHaarCaveWaveSeeder : IGameWorldSeeder
{
    public const int FinalWaveId = 63;

    private static readonly (int Weight, ushort PrimaryNpcId, ushort VariantNpcId)[] Tiers =
    [
        (63, 2745, 2745), // TzTok-Jad
        (31, 2743, 2744), // Ket-Zek
        (15, 2741, 2742), // Yt-MejKot
        (7, 2739, 2740),  // Tok-Xil
        (3, 2736, 2737),  // Tz-Kek
        (1, 2734, 2735)   // Tz-Kih
    ];

    private readonly HagalazDbContext _context;
    private readonly ILogger<TzHaarCaveWaveSeeder> _logger;

    public TzHaarCaveWaveSeeder(HagalazDbContext context, ILogger<TzHaarCaveWaveSeeder> logger)
    {
        _context = context;
        _logger = logger;
    }

    public static IReadOnlyList<MinigamesTzhaarCaveWave> CreateWaveDefinitions()
    {
        var definitions = new List<MinigamesTzhaarCaveWave>();

        for (var waveId = 1; waveId <= FinalWaveId; waveId++)
        {
            var remaining = waveId;
            foreach (var (weight, primaryNpcId, variantNpcId) in Tiers)
            {
                var count = remaining / weight;
                if (count == 0)
                {
                    continue;
                }

                remaining -= count * weight;
                for (var index = 0; index < count; index++)
                {
                    var npcId = index == 0 ? primaryNpcId : variantNpcId;
                    definitions.Add(new MinigamesTzhaarCaveWave
                    {
                        WaveId = (uint)waveId,
                        NpcId = npcId,
                        Count = 1
                    });
                }
            }
        }

        return definitions;
    }

    public async Task SeedAsync(CancellationToken cancellationToken = default)
    {
        var existingWaveIds = (await _context.MinigamesTzhaarCaveWaves
            .AsNoTracking()
            .Select(wave => wave.WaveId)
            .Distinct()
            .ToListAsync(cancellationToken)).ToHashSet();

        var missing = CreateWaveDefinitions()
            .Where(wave => !existingWaveIds.Contains(wave.WaveId))
            .ToList();

        if (missing.Count == 0)
        {
            return;
        }

        _context.MinigamesTzhaarCaveWaves.AddRange(missing);
        await _context.SaveChangesAsync(cancellationToken);

        var seededWaveCount = missing.Select(wave => wave.WaveId).Distinct().Count();
        _logger.LogInformation("Seeded {RowCount} TzHaar Fight Cave wave rows across {WaveCount} waves.", missing.Count, seededWaveCount);
    }
}
