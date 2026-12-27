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
    public class CraftingService : ICraftingService
    {
        private static readonly Expression<Func<SkillsCraftingGemDefinition, GemDto>> ProjectGem = src => new GemDto
        {
            UncutGemID = src.ResourceId,
            CutGemID = src.ProductId,
            AnimationID = src.AnimationId,
            RequiredLevel = src.RequiredLevel,
            CraftingExperience = (double)src.Experience
        };

        private static readonly Expression<Func<SkillsCraftingLeatherDefinition, LeatherDto>> ProjectLeather = src => new LeatherDto
        {
            ProductId = src.ProductId,
            RequiredLevel = src.RequiredLevel,
            ResourceID = src.ResourceId,
            RequiredResourceCount = (int)src.RequiredResourceCount,
            Experience = (double)src.Experience
        };

        private static readonly Expression<Func<SkillsCraftingSpinDefinition, SpinDto>> ProjectSpin = src => new SpinDto
        {
            ResourceID = src.ResourceId,
            ProductID = src.ProductId,
            RequiredLevel = src.RequiredLevel,
            CraftingExperience = (double)src.Experience
        };

        private static readonly Expression<Func<SkillsCraftingTanDefinition, TanDto>> ProjectTan = src => new TanDto
        {
            ProductID = src.ProductId,
            ResourceID = src.ResourceId,
            BasePrice = (int)src.BasePrice
        };

        private static readonly Expression<Func<SkillsCraftingPotteryDefinition, PotteryDto>> ProjectPottery = src => new PotteryDto
        {
            RequiredLevel = src.RequiredLevel,
            BakeExperience = (double)src.BakeExperience,
            FormExperience = (double)src.FormExperience,
            BakedProductID = src.BakedProductId,
            FormedProductID = src.FormedProductId
        };

        private readonly ICraftingGemDefinitionRepository _gemDefinitionRepository;
        private readonly ICraftingJewelryDefinitionRepository _jewelryDefinitionRepository;
        private readonly ICraftingLeatherDefinitionRepository _leatherDefinitionRepository;
        private readonly ICraftingPotteryDefinitionRepository _potteryDefinitionRepository;
        private readonly ICraftingSilverDefinitionRepository _silverDefinitionRepository;
        private readonly ICraftingTanDefinitionRepository _tanDefinitionRepository;
        private readonly ICraftingSpinDefinitionRepository _spinDefinitionRepository;

        public CraftingService(ICraftingGemDefinitionRepository gemDefinitionRepository, ICraftingJewelryDefinitionRepository jewelryDefinitionRepository, ICraftingLeatherDefinitionRepository leatherDefinitionRepository, ICraftingPotteryDefinitionRepository potteryDefinitionRepository, ICraftingSilverDefinitionRepository silverDefinitionRepository, ICraftingTanDefinitionRepository tanDefinitionRepository, ICraftingSpinDefinitionRepository spinDefinitionRepository)
        {
            _gemDefinitionRepository = gemDefinitionRepository;
            _jewelryDefinitionRepository = jewelryDefinitionRepository;
            _leatherDefinitionRepository = leatherDefinitionRepository;
            _potteryDefinitionRepository = potteryDefinitionRepository;
            _silverDefinitionRepository = silverDefinitionRepository;
            _tanDefinitionRepository = tanDefinitionRepository;
            _spinDefinitionRepository = spinDefinitionRepository;
        }

        public Task<GemDto?> FindGemByResourceID(int resourceID, CancellationToken cancellationToken = default) =>
            _gemDefinitionRepository.FindAll().Where(g => g.ResourceId == resourceID).AsNoTracking().Select(ProjectGem).FirstOrDefaultAsync(cancellationToken);

        public Task<LeatherDto?> FindLeatherByProductId(int productID, CancellationToken cancellationToken = default) =>
            _leatherDefinitionRepository.FindAll().Where(e => e.ProductId == productID).AsNoTracking().Select(ProjectLeather).FirstOrDefaultAsync(cancellationToken);

        public Task<SpinDto?> FindSpinByProductID(int productID, CancellationToken cancellationToken = default) =>
            _spinDefinitionRepository.FindAll().Where(s => s.ProductId == productID).AsNoTracking().Select(ProjectSpin).FirstOrDefaultAsync(cancellationToken);

        public Task<TanDto?> FindTanByProductID(int productID, CancellationToken cancellationToken = default) =>
            _tanDefinitionRepository.FindAll().Where(s => s.ProductId == productID).AsNoTracking().Select(ProjectTan).FirstOrDefaultAsync(cancellationToken);

        public Task<PotteryDto?> FindPotteryByProductID(int productID, CancellationToken cancellationToken = default) =>
            _potteryDefinitionRepository.FindAll().Where(p => p.FormedProductId == productID).AsNoTracking().Select(ProjectPottery).FirstOrDefaultAsync(cancellationToken);

        public Task<PotteryDto?> FindPotteryByFinalProductID(int finalProductID, CancellationToken cancellationToken = default) =>
            _potteryDefinitionRepository.FindAll().Where(p => p.BakedProductId == finalProductID).AsNoTracking().Select(ProjectPottery).FirstOrDefaultAsync(cancellationToken);

        public async Task<IReadOnlyList<GemDto>> FindAllGems(CancellationToken cancellationToken = default) =>
            await _gemDefinitionRepository.FindAll().AsNoTracking().Select(ProjectGem).ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<SilverDto>> FindAllSilver(CancellationToken cancellationToken = default) => await _silverDefinitionRepository.FindAll().AsNoTracking()
            .Select(src => new SilverDto
            {
                RequiredLevel = src.RequiredLevel,
                Experience = (double)src.Experience,
                ProductID = src.ProductId,
                ChildID = src.ChildId,
                MouldID = src.MouldId
            })
            .ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<JewelryDto>> FindAllJewelry(JewelryDto.JewelryType jewelryType, CancellationToken cancellationToken = default)
        {
            var typeValue = Enum.GetName(jewelryType.GetType(), jewelryType);
            var rows = await _jewelryDefinitionRepository.FindAll()
                .Where(s => s.Type == typeValue)
                .AsNoTracking()
                .Select(src => new { src.ChildId, src.Type, src.ResourceId, src.ProductId, src.RequiredLevel, src.Experience })
                .ToListAsync(cancellationToken);
            return rows.Select(src => new JewelryDto
            {
                ChildID = src.ChildId,
                Type = Enum.Parse<JewelryDto.JewelryType>(src.Type),
                ResourceID = src.ResourceId,
                ProductID = src.ProductId,
                RequiredLevel = src.RequiredLevel,
                Experience = (double)src.Experience
            }).ToList();
        }

        public async Task<IReadOnlyList<TanDto>> FindAllTan(CancellationToken cancellationToken = default) =>
            await _tanDefinitionRepository.FindAll().AsNoTracking().Select(ProjectTan).ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<LeatherDto>> FindAllLeather(CancellationToken cancellationToken = default) =>
            await _leatherDefinitionRepository.FindAll().AsNoTracking().Select(ProjectLeather).ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<PotteryDto>> FindAllPottery(CancellationToken cancellationToken = default) =>
            await _potteryDefinitionRepository.FindAll().AsNoTracking().Select(ProjectPottery).ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<SpinDto>> FindAllSpin(CancellationToken cancellationToken = default) =>
            await _spinDefinitionRepository.FindAll().AsNoTracking().Select(ProjectSpin).ToListAsync(cancellationToken);
    }
}