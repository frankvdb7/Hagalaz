using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Logic.Skills;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class FishingService
    {
        private readonly IFishingSpotDefinitionRepository _fishingSpotDefinitionRepository;

        public FishingService(IFishingSpotDefinitionRepository fishingSpotDefinitionRepository)
        {
            _fishingSpotDefinitionRepository = fishingSpotDefinitionRepository;
        }

        public async Task<FishingSpotTable?> FindSpotByNpcId(int npcId, CancellationToken cancellationToken = default)
        {
            var spot = await _fishingSpotDefinitionRepository.FindAll()
                .Include(f => f.Tool)
                .Include(f => f.SkillsFishingSpotNpcDefinitions)
                .Include(f => f.SkillsFishingFishDefinitions)
                .Where(f => f.SkillsFishingSpotNpcDefinitions.Any(s => s.NpcId == npcId))
                .FirstOrDefaultAsync(cancellationToken);
            return spot == null ? null : SkillsMappings.ToFishingSpotTable(spot);
        }

        public async Task<FishingSpotTable?> FindSpotByNpcIdClickType(int npcId, NpcClickType clickType, CancellationToken cancellationToken = default)
        {
            var clickTypeName = clickType.ToString();
            var spot = await _fishingSpotDefinitionRepository.FindAll()
                .Include(f => f.Tool)
                .Include(f => f.SkillsFishingSpotNpcDefinitions)
                .Include(f => f.SkillsFishingFishDefinitions)
                .Where(f => f.SkillsFishingSpotNpcDefinitions.Any(s => s.NpcId == npcId) && f.ClickType == clickTypeName)
                .FirstOrDefaultAsync(cancellationToken);
            return spot == null ? null : SkillsMappings.ToFishingSpotTable(spot);
        }

        public async Task<IReadOnlyList<FishingSpotTable>> FindAllSpots(CancellationToken cancellationToken = default)
        {
            var spots = await _fishingSpotDefinitionRepository.FindAll()
                .Include(f => f.Tool)
                .Include(f => f.SkillsFishingSpotNpcDefinitions)
                .Include(f => f.SkillsFishingFishDefinitions)
                .ToListAsync(cancellationToken);
            return spots.Select(SkillsMappings.ToFishingSpotTable).ToList();
        }
    }
}