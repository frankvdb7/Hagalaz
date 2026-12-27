using System;
using System.Runtime.CompilerServices;
using System.Threading;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Prayer
{
    public class AshItemScriptFactory : IItemScriptFactory
    {
        private readonly IPrayerService _prayerService;

        public AshItemScriptFactory(IPrayerService prayerService) => _prayerService = prayerService;

        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            var ashType = typeof(StandardAsh);
            foreach (var ash in await _prayerService.FindAllByType(PrayerDtoType.Ashes, cancellationToken))
            {
                yield return (ash.ItemId, ashType);
            }
        }
    }
}
