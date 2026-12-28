using System;
using System.Collections.Generic;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Cooking
{
    public class RawFoodScriptFactory : IItemScriptFactory
    {
        private readonly ICookingService _cookingService;

        public RawFoodScriptFactory(ICookingService cookingService) => _cookingService = cookingService;

        public IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts(CancellationToken cancellationToken = default) =>
            CookingScriptFactoryHelper.GetFoodScriptsAsync(_cookingService, typeof(RawFood), includeCooked: false, cancellationToken);
    }
}
