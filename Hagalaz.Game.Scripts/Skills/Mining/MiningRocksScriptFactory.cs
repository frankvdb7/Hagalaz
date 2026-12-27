using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Mining
{
    public class MiningRocksScriptFactory : IGameObjectScriptFactory
    {
        private readonly IMiningService _miningService;

        public MiningRocksScriptFactory(IMiningService miningService) => _miningService = miningService;

        public async IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var type = typeof(MiningRocks);
            foreach (var rock in await _miningService.FindAllRocks(cancellationToken))
            {
                yield return (rock.RockId, type);
            }
        }
    }
}
