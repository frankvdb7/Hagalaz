using System;
using System.Runtime.CompilerServices;
using System.Threading;

namespace Hagalaz.Game.Scripts.Skills.Firemaking
{
    public class LogItemScriptFactory : IItemScriptFactory
    {
        private readonly IFiremakingService _firemakingService;

        public LogItemScriptFactory(IFiremakingService firemakingService) => _firemakingService = firemakingService;

        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var logType = typeof(StandardLog);
            foreach (var log in await _firemakingService.FindAllLogs(cancellationToken))
            {
                yield return (log.ItemId, logType);
            }
        }
    }
}