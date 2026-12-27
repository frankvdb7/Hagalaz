using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Summoning
{
    public class StandardPouchScriptFactory : IItemScriptFactory
    {
        private readonly ISummoningService _summoningService;

        public StandardPouchScriptFactory(ISummoningService summoningService) => _summoningService = summoningService;

        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var type = typeof(StandardPouch);
            var definitions = await _summoningService.FindAllDefinitions(cancellationToken);
            foreach (var definition in definitions)
            {
                yield return (definition.PouchId, type);
            }
        }
    }
}
