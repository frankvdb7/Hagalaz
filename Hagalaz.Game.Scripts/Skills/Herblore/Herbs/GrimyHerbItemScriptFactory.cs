using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Herblore.Herbs
{
    public class GrimyHerbItemScriptFactory : IItemScriptFactory
    {
        private readonly IHerbloreService _herbloreService;

        public GrimyHerbItemScriptFactory(IHerbloreService herbloreService) => _herbloreService = herbloreService;

        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var herbType = typeof(GrimyHerbItemScript);
            foreach (var herb in await _herbloreService.FindAllHerbs(cancellationToken))
            {
                yield return (herb.GrimyHerbId, herbType);
            }
        }
    }
}
