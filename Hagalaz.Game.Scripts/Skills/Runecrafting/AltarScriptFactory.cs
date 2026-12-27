using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Runecrafting
{
    public class AltarScriptFactory : IGameObjectScriptFactory
    {
        private readonly IRunecraftingService _runecraftingService;

        public AltarScriptFactory(IRunecraftingService runecraftingService) => _runecraftingService = runecraftingService;

        public async IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var scriptType = typeof(Altar);
            foreach (var altar in await _runecraftingService.FindAllAltars(cancellationToken))
            {
                yield return (altar.AltarId, scriptType);
            }
        }
    }
}
