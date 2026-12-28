using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Crafting
{
    public class LeatherScriptFactory : IItemScriptFactory
    {
        private readonly ICraftingService _craftingService;

        public LeatherScriptFactory(ICraftingService craftingService) => _craftingService = craftingService;

        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var leatherType = typeof(Leather);
            var leather = await _craftingService.FindAllLeather(cancellationToken);
            foreach (var l in leather)
            {
                yield return (l.ProductId, leatherType);
            }
        }
    }
}
