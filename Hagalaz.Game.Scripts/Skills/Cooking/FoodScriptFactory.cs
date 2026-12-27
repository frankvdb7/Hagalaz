using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Cooking
{
    public class FoodScriptFactory : IItemScriptFactory
    {
        private readonly ICookingService _cookingService;

        public FoodScriptFactory(ICookingService cookingService) => _cookingService = cookingService;

        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var foodType = typeof(StandardFood);
            var rawFood = await _cookingService.FindAllRawFood(cancellationToken);
            var cookedFood = await _cookingService.FindAllFood(cancellationToken);
            foreach (var food in cookedFood.ExceptBy(rawFood.Select(f => f.ItemId), cooked => cooked.ItemId))
            {
                yield return (food.ItemId, foodType);
            }
            // eatable raw food
            foreach (var food in rawFood.IntersectBy(cookedFood.Select(f => f.ItemId), cooked => cooked.ItemId))
            {
                yield return (food.ItemId, foodType);
            }
        }
    }
}
