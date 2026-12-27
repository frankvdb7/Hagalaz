using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Cooking
{
    public class RawFoodScriptFactory : IItemScriptFactory
    {
        private readonly ICookingService _cookingService;

        public RawFoodScriptFactory(ICookingService cookingService) => _cookingService = cookingService;

        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var foodType = typeof(RawFood);
            var rawFood = await _cookingService.FindAllRawFood(cancellationToken);
            var cookedFood = await _cookingService.FindAllFood(cancellationToken);
            foreach (var food in rawFood.ExceptBy(cookedFood.Select(f => f.ItemId), raw => raw.ItemId))
            {
                yield return (food.ItemId, foodType);
            }
        }
    }
}
