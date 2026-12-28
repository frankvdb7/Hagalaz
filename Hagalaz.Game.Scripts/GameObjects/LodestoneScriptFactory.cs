using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.GameObjects
{
    public class LodestoneScriptFactory : IGameObjectScriptFactory
    {
        private readonly ILodestoneService _lodestoneService;

        public LodestoneScriptFactory(ILodestoneService lodestoneService) => _lodestoneService = lodestoneService;

        public async IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var type = typeof(Lodestone);
            foreach (var stone in await _lodestoneService.FindAll(cancellationToken))
            {
                yield return (stone.GameObjectId, type);
            }
        }
    }
}
