using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Mining
{
    public class ExhaustedRocksScriptFactory : IGameObjectScriptFactory
    {
        private readonly IMiningService _miningService;

        public ExhaustedRocksScriptFactory(IMiningService miningService) => _miningService = miningService;

        public async IAsyncEnumerable<(int objectId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var scriptType = typeof(ExhaustedRocks);
            var allRocks = await _miningService.FindAllRocks(cancellationToken);
            foreach (var rock in allRocks.DistinctBy(r => r.ExhaustRockId))
            {
                yield return (rock.ExhaustRockId, scriptType);
            }
        }
    }
}
