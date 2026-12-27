using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Farming
{
    public class PatchScriptFactory : IGameObjectScriptFactory
    {
        private readonly IFarmingService _farmingService;

        public PatchScriptFactory(IFarmingService farmingService) => _farmingService = farmingService;

        public async IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var scriptType = typeof(Patch);
            var patches = await _farmingService.FindAllPatches(cancellationToken);
            foreach (var patch in patches)
            {
                yield return (patch.ObjectID, scriptType);
            }
        }
    }
}
