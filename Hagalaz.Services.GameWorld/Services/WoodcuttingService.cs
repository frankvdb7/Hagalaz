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
    /// <summary>
    /// 
    /// </summary>
    public class WoodcuttingService : IWoodcuttingService
    {
        private static readonly Expression<Func<SkillsWoodcuttingLogDefinition, LogDto>> ProjectLog = src => new LogDto
        {
            ItemID = src.ItemId,
            RespawnTime = (double)src.RespawnTime,
            FallChance = (double)src.FallChance,
            BaseHarvestChance = (double)src.BaseHarvestChance,
            RequiredLevel = src.RequiredLevel,
            WoodcuttingExperience = (double)src.Experience
        };

        private static readonly Expression<Func<SkillsWoodcuttingTreeDefinition, TreeDto>> ProjectTree = src => new TreeDto
        {
            Id = (int)src.TreeId,
            StumpId = (int)src.StumpId
        };

        private readonly IWoodcuttingHatchetDefinitionRepository _hatchetDefinitionRepository;
        private readonly IWoodcuttingTreeDefinitionRepository _treeDefinitionRepository;
        private readonly IWoodcuttingLogDefinitionRepository _logDefinitionRepository;

        public WoodcuttingService(IWoodcuttingHatchetDefinitionRepository hatchetDefinitionRepository, IWoodcuttingTreeDefinitionRepository treeDefinitionRepository, IWoodcuttingLogDefinitionRepository logDefinitionRepository)
        {
            _hatchetDefinitionRepository = hatchetDefinitionRepository;
            _treeDefinitionRepository = treeDefinitionRepository;
            _logDefinitionRepository = logDefinitionRepository;
        }

        public async Task<IReadOnlyList<LogDto>> FindAllLogs(CancellationToken cancellationToken = default) =>
            await _logDefinitionRepository.FindAll().Select(ProjectLog).ToListAsync(cancellationToken);

        public async Task<LogDto?> FindLogByTreeId(int treeId, CancellationToken cancellationToken = default) => await _treeDefinitionRepository.FindAll()
            .Where(i => i.TreeId == treeId)
            .Select(src => new LogDto
            {
                ItemID = src.Log.ItemId,
                RespawnTime = (double)src.Log.RespawnTime,
                FallChance = (double)src.Log.FallChance,
                BaseHarvestChance = (double)src.Log.BaseHarvestChance,
                RequiredLevel = src.Log.RequiredLevel,
                WoodcuttingExperience = (double)src.Log.Experience
            })
            .FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<HatchetDto>> FindAllHatchets(CancellationToken cancellationToken = default)
        {
            var rows = await _hatchetDefinitionRepository.FindAll()
                .Select(src => new
                {
                    src.Type,
                    src.ItemId,
                    src.ChopAnimationId,
                    src.CanoueAnimationId,
                    src.RequiredLevel,
                    src.BaseHarvestChance
                })
                .ToListAsync(cancellationToken);
            return rows.Select(src => new HatchetDto
            {
                Type = Enum.Parse<HatchetType>(src.Type),
                ItemId = src.ItemId,
                ChopAnimationId = src.ChopAnimationId,
                CanoeAnimationId = src.CanoueAnimationId,
                RequiredLevel = src.RequiredLevel,
                BaseHarvestChance = (double)src.BaseHarvestChance
            }).ToList();
        }

        public async Task<IReadOnlyList<TreeDto>> FindAllTrees(CancellationToken cancellationToken = default) =>
            await _treeDefinitionRepository.FindAll().Select(ProjectTree).ToListAsync(cancellationToken);

        public async Task<TreeDto?> FindTreeById(int id, CancellationToken cancellationToken = default) =>
            await _treeDefinitionRepository.FindAll().Where(i => i.TreeId == id).Select(ProjectTree).FirstOrDefaultAsync(cancellationToken);
    }
}