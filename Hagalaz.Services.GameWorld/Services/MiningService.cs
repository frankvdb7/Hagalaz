using System.Linq;
using System.Linq.Expressions;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Logic.Loot;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class MiningService : IMiningService
    {
        private static readonly Expression<Func<SkillsMiningOreDefinition, OreDto>> ProjectOre = src => new OreDto
        {
            Experience = (double)src.Experience,
            BaseHarvestChance = (double)src.BaseHarvestChance,
            RespawnTime = (double)src.RespawnTime,
            RequiredLevel = src.RequiredLevel,
            ItemId = src.ItemId,
            ExhaustChance = (double)src.ExhaustChance
        };

        private static readonly Expression<Func<SkillsMiningRockDefinition, RockDto>> ProjectRock = src => new RockDto
        {
            OreId = src.OreId,
            RockId = (int)src.RockId,
            ExhaustRockId = (int)src.ExhaustRockId
        };

        private readonly IMiningOreRepository _miningOreRepository;
        private readonly IMiningPickaxeRepository _miningPickaxeRepository;
        private readonly IMiningRockRepository _miningRockRepository;
        private readonly IGameObjectService _gameObjectService;
        private readonly ILootService _lootService;

        public MiningService(
            IMiningOreRepository miningOreRepository, IMiningPickaxeRepository miningPickaxeRepository, IMiningRockRepository miningRockRepository,
            IGameObjectService gameObjectService, ILootService lootService)
        {
            _miningOreRepository = miningOreRepository;
            _miningPickaxeRepository = miningPickaxeRepository;
            _miningRockRepository = miningRockRepository;
            _gameObjectService = gameObjectService;
            _lootService = lootService;
        }

        public async Task<IReadOnlyList<OreDto>> FindAllOres() => await _miningOreRepository.FindAll().AsNoTracking().Select(ProjectOre).ToListAsync();

        public async Task<OreDto?> FindOreByRockId(int rockId) =>
            await _miningOreRepository.FindAll()
                .Where(o => o.SkillsMiningRockDefinitions.Any(r => r.RockId == rockId))
                .AsNoTracking()
                .Select(ProjectOre)
                .FirstOrDefaultAsync();

        public async Task<IReadOnlyList<PickaxeDto>> FindAllPickaxes()
        {
            var rows = await _miningPickaxeRepository.FindAll()
                .AsNoTracking()
                .Select(src => new
                {
                    src.BaseHarvestChance,
                    src.ItemId,
                    src.AnimationId,
                    src.RequiredLevel,
                    src.Type
                })
                .ToListAsync();
            return rows.Select(src => new PickaxeDto
            {
                BaseHarvestChance = (double)src.BaseHarvestChance,
                ItemId = src.ItemId,
                AnimationId = src.AnimationId,
                RequiredLevel = src.RequiredLevel,
                Type = Enum.Parse<PickaxeType>(src.Type)
            }).ToList();
        }

        public async Task<IReadOnlyList<RockDto>> FindAllRocks() =>
            await _miningRockRepository.FindAll().AsNoTracking().Select(ProjectRock).ToListAsync();

        public async Task<ILootTable?> FindRockLootById(int rockId)
        {
            var definition = await _gameObjectService.FindGameObjectDefinitionById(rockId);
            return await _lootService.FindGameObjectLootTable(definition.LootTableId);
        }

        public Task<RockDto?> FindRockById(int rockId) =>
            _miningRockRepository.FindAll().Where(r => r.RockId == rockId).AsNoTracking().Select(ProjectRock).FirstOrDefaultAsync();
    }
}