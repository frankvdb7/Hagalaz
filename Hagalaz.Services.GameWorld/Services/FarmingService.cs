using System.Linq;
using System.Linq.Expressions;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Data.Entities;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Services.GameWorld.Data;
using Microsoft.EntityFrameworkCore;

namespace Hagalaz.Services.GameWorld.Services
{
    public class FarmingService : IFarmingService
    {
        private static readonly Expression<Func<SkillsFarmingPatchDefinition, PatchDto>> ProjectPatch = src => new PatchDto
        {
            ObjectID = (int)src.ObjectId,
            Type = Enum.Parse<PatchType>(src.Type)
        };

        private readonly IFarmingPatchDefinitionRepository _farmingPatchDefinitionRepository;
        private readonly IFarmingSeedDefinitionRepository _seedDefinitionRepository;

        public FarmingService(IFarmingPatchDefinitionRepository farmingPatchDefinitionRepository, IFarmingSeedDefinitionRepository seedDefinitionRepository)
        {
            _farmingPatchDefinitionRepository = farmingPatchDefinitionRepository;
            _seedDefinitionRepository = seedDefinitionRepository;
        }

        public async Task<IReadOnlyList<PatchDto>> FindAllPatches(CancellationToken cancellationToken = default) =>
            await _farmingPatchDefinitionRepository.FindAll().Select(ProjectPatch).ToListAsync(cancellationToken);

        public Task<SeedDto?> FindSeedById(int itemId, CancellationToken cancellationToken = default) => _seedDefinitionRepository.FindAll()
            .Where(s => s.ItemId == itemId)
            .Select(src => new SeedDto
            {
                ItemID = src.ItemId,
                ProductID = src.ProductId,
                MinimumProductCount = (int)src.MinimumProductCount,
                MaximumProductCount = (int)src.MaximumProductCount,
                RequiredLevel = src.RequiredLevel,
                PlantingExperience = (double)src.PlantingExperience,
                HarvestExperience = (double)src.HarvestExperience,
                ProductExperience = (double)src.ProductExperience,
                ProductRegrowTicks = (int)src.ProductRegrowTicks,
                VarpBitIndex = src.VarpbitIndex,
                MaxCycles = src.MaxCycles,
                CycleTicks = (int)src.CycleTicks,
                Type = Enum.Parse<PatchType>(src.Type)
            })
            .FirstOrDefaultAsync(cancellationToken);

        public Task<PatchDto?> FindPatchById(int objectId, CancellationToken cancellationToken = default) =>
            _farmingPatchDefinitionRepository.FindAll().Where(p => p.ObjectId == objectId).Select(ProjectPatch).FirstOrDefaultAsync(cancellationToken);
    }
}