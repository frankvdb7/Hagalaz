using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class SummoningService : ISummoningService
    {
        private static readonly Expression<Func<SkillsSummoningDefinition, SummoningDto>> ProjectSummoning = src => new SummoningDto
        {
            NpcId = src.NpcId,
            PouchId = src.PouchId,
            ScrollId = src.ScrollId,
            ConfigId = src.ConfigId,
            SummonSpawnCost = src.SummonSpawnCost,
            SummonLevel = src.SummonLevel,
            SummonExperience = (double)src.SummonExperience,
            CreatePouchExperience = (double)src.CreatePouchExperience,
            ScrollExperience = (double)src.ScrollExperience,
            Ticks = (int)src.Ticks
        };

        private readonly ISummoningDefinitionRepository _summoningDefinitionRepository;

        public SummoningService(ISummoningDefinitionRepository summoningDefinitionRepository)
        {
            _summoningDefinitionRepository = summoningDefinitionRepository;
        }

        public async Task<SummoningDto?> FindDefinitionByNpcId(int npcId, CancellationToken cancellationToken = default) =>
            await _summoningDefinitionRepository.FindAll().Where(e => e.NpcId == npcId).Select(ProjectSummoning).FirstOrDefaultAsync(cancellationToken);

        public SummoningDto? FindDefinitionByNpcIdSync(int npcId) =>
            _summoningDefinitionRepository.FindAll().Where(e => e.NpcId == npcId).Select(ProjectSummoning).FirstOrDefault();

        public async Task<SummoningDto?> FindDefinitionByPouchId(int pouchId, CancellationToken cancellationToken = default) =>
            await _summoningDefinitionRepository.FindAll().Where(e => e.PouchId == pouchId).Select(ProjectSummoning).FirstOrDefaultAsync(cancellationToken);

        public async Task<SummoningDto?> FindDefinitionByScrollId(int scrollId, CancellationToken cancellationToken = default) =>
            await _summoningDefinitionRepository.FindAll().Where(e => e.ScrollId == scrollId).Select(ProjectSummoning).FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<SummoningDto>> FindAllDefinitions(CancellationToken cancellationToken = default) =>
            await _summoningDefinitionRepository.FindAll().Select(ProjectSummoning).ToListAsync(cancellationToken);
    }
}
