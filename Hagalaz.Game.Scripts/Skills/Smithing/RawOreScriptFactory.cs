using System;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;

namespace Hagalaz.Game.Scripts.Skills.Smithing
{
    public class RawOreScriptFactory : IItemScriptFactory
    {
    private readonly ISmithingService _smithingService;

    public RawOreScriptFactory(ISmithingService smithingService) => _smithingService = smithingService;

        public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await Task.CompletedTask;
            var rawOreType = typeof(RawOre);
        foreach (var oreId in _smithingService.FindAll().SelectMany(definition => definition.RequiredOres).Select(ore => ore.Id).Distinct())
            {
            yield return (oreId, rawOreType);
            }
        }
    }
}
