using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.Abstractions;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Services.GameWorld.Services
{
    /// <summary>
    /// Serves TzHaar Fight Cave wave definitions from an in-memory read model loaded once at startup,
    /// grouped by wave id so multi-NPC waves do not collide.
    /// </summary>
    public sealed class TzHaarCaveService : ITzHaarCaveService, IStartupService
    {
        private readonly IServiceProvider _serviceProvider;
        private IReadOnlyList<WaveDto> _waves = [];

        public TzHaarCaveService(IServiceProvider serviceProvider) => _serviceProvider = serviceProvider;

        public Task<IReadOnlyList<WaveDto>> FindAllWaves() => Task.FromResult(_waves);

        public async Task LoadAsync(CancellationToken cancellationToken = default)
        {
            using var scope = _serviceProvider.CreateScope();
            var repository = scope.ServiceProvider.GetRequiredService<ITzhaarWaveDefinitionRepository>();
            var rows = await repository.FindAll()
                .AsNoTracking()
                .ToListAsync(cancellationToken);
            _waves = GroupWaves(rows);
        }

        public static IReadOnlyList<WaveDto> GroupWaves(IEnumerable<MinigamesTzhaarCaveWave> rows)
        {
            var validated = new List<MinigamesTzhaarCaveWave>();
            foreach (var row in rows)
            {
                ValidateRow(row);
                validated.Add(row);
            }

            return validated
                .GroupBy(row => (int)row.WaveId)
                .OrderBy(group => group.Key)
                .Select(group => new WaveDto
                {
                    WaveId = group.Key,
                    Npcs = group
                        .OrderBy(row => row.NpcId)
                        .Select(row => new WaveDto.NpcWaveDto(row.NpcId, row.Count))
                        .ToList()
                })
                .ToList();
        }

        private static void ValidateRow(MinigamesTzhaarCaveWave row)
        {
            if (row.WaveId == 0)
            {
                throw new InvalidOperationException($"TzHaar Fight Cave wave definition has invalid wave id {row.WaveId}.");
            }

            if (row.NpcId == 0)
            {
                throw new InvalidOperationException($"TzHaar Fight Cave wave {row.WaveId} has invalid NPC id {row.NpcId}.");
            }

            if (row.Count <= 0)
            {
                throw new InvalidOperationException($"TzHaar Fight Cave wave {row.WaveId} NPC {row.NpcId} has invalid count {row.Count}.");
            }
        }
    }
}
