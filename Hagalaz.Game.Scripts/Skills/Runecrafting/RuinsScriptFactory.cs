using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Runecrafting
{
    public class RuinsScriptFactory : IGameObjectScriptFactory
    {
        private readonly IRunecraftingService _runecraftingService;

        public RuinsScriptFactory(IRunecraftingService runecraftingService) => _runecraftingService = runecraftingService;

        public async IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var scriptType = typeof(Ruins);
            foreach (var altar in await _runecraftingService.FindAllAltars(cancellationToken))
            {
                yield return (altar.RuinId, scriptType);
            }
        }
    }
}
