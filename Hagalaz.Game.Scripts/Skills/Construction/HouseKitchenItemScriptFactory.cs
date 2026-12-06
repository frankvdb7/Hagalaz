using System;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Model.Items;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseKitchenItemScriptFactory(IConstructionCatalog catalog) : IItemScriptFactory
{
    public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts()
    {
        await Task.CompletedTask;
        foreach (var itemId in catalog.KitchenContent.HouseKitchenScriptItemIds)
            yield return (itemId, typeof(HouseKitchenItem));
    }
}
