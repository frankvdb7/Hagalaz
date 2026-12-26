using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Services.GameWorld.Data;
using Hagalaz.Services.GameWorld.Logic.Skills;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class SlayerService
    {
        private readonly ISlayerMasterDefinitionRepository _slayerMasterDefinitionRepository;
        private readonly ISlayerTaskDefinitionRepository _slayerTaskDefinitionRepository;

        public SlayerService(
            ISlayerMasterDefinitionRepository slayerMasterDefinitionRepository,
            ISlayerTaskDefinitionRepository slayerTaskDefinitionRepository)
        {
            _slayerMasterDefinitionRepository = slayerMasterDefinitionRepository;
            _slayerTaskDefinitionRepository = slayerTaskDefinitionRepository;
        }

        public async Task<SlayerTaskDefinition?> FindSlayerTaskDefinition(int taskID, CancellationToken cancellationToken = default)
        {
            var task = await _slayerTaskDefinitionRepository.FindAll().Where(t => t.Id == taskID).FirstOrDefaultAsync(cancellationToken);
            return task == null ? null : SkillsMappings.ToSlayerTaskDefinition(task);
        }

        public async Task<SlayerMasterTable?> FindSlayerMasterTableByNpcId(int npcId, CancellationToken cancellationToken = default)
        {
            var master = await _slayerMasterDefinitionRepository.FindAll()
                .Include(m => m.SkillsSlayerTaskDefinitions)
                .Where(m => m.NpcId == npcId)
                .FirstOrDefaultAsync(cancellationToken);
            return master == null ? null : SkillsMappings.ToSlayerMasterTable(master);
        }

        public async Task<IReadOnlyList<SlayerMasterTable>> FindAllSlayerMasterTables(CancellationToken cancellationToken = default)
        {
            var masters = await _slayerMasterDefinitionRepository.FindAll()
                .Include(m => m.SkillsSlayerTaskDefinitions)
                .ToListAsync(cancellationToken);
            return masters.Select(SkillsMappings.ToSlayerMasterTable).ToList();
        }
    }
}