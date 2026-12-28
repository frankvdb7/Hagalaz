using System;
using System.Collections.Generic;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Cooking
{
    public class FoodScriptFactory : IItemScriptFactory
    {
        private readonly ICookingService _cookingService;

        public FoodScriptFactory(ICookingService cookingService) => _cookingService = cookingService;

        public IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts(CancellationToken cancellationToken = default) =>
            CookingScriptFactoryHelper.GetFoodScriptsAsync(_cookingService, typeof(StandardFood), includeCooked: true, cancellationToken);
    }
}
