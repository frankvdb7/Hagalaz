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
    public class CookingService : ICookingService
    {
        private static readonly Expression<Func<SkillsCookingFoodDefinition, FoodDto>> ProjectFood = src => new FoodDto
        {
            ItemId = src.ItemId,
            LeftItemId = src.LeftItemId,
            EatingTime = (int)src.EatingTime,
            HealAmount = src.HealAmount
        };

        private static readonly Expression<Func<SkillsCookingRawFoodDefinition, RawFoodDto>> ProjectRawFood = src => new RawFoodDto
        {
            ItemId = src.ItemId,
            CookedItemId = src.CookedItemId,
            BurntItemId = src.BurntItemId,
            RequiredLevel = src.RequiredLevel,
            StopBurningLevel = src.StopBurningLevel,
            Experience = (double)src.Experience
        };

        private readonly ICookingFoodRepository _cookingFoodRepository;
        private readonly ICookingRawFoodRepository _cookingRawFoodRepository;

        public CookingService(ICookingFoodRepository cookingFoodRepository, ICookingRawFoodRepository cookingRawFoodRepository)
        {
            _cookingFoodRepository = cookingFoodRepository;
            _cookingRawFoodRepository = cookingRawFoodRepository;
        }

        public async Task<IReadOnlyList<FoodDto>> FindAllFood(CancellationToken cancellationToken = default) =>
            await _cookingFoodRepository.FindAll().Select(ProjectFood).ToListAsync(cancellationToken);

        public async Task<IReadOnlyList<RawFoodDto>> FindAllRawFood(CancellationToken cancellationToken = default) =>
            await _cookingRawFoodRepository.FindAll().Select(ProjectRawFood).ToListAsync(cancellationToken);

        public Task<FoodDto?> FindFoodById(int itemId, CancellationToken cancellationToken = default) =>
            _cookingFoodRepository.FindAll().Where(d => d.ItemId == itemId).Select(ProjectFood).FirstOrDefaultAsync(cancellationToken);

        public Task<RawFoodDto?> FindRawFoodById(int itemId, CancellationToken cancellationToken = default) =>
            _cookingRawFoodRepository.FindAll().Where(d => d.ItemId == itemId).Select(ProjectRawFood).FirstOrDefaultAsync(cancellationToken);
    }
}