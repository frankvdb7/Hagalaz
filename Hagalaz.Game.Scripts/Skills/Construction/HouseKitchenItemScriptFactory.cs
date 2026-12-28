using System;
using System.Collections.Immutable;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseKitchenItemScriptFactory(IConstructionCatalog catalog) : IItemScriptFactory
{
    public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts([EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        foreach (var itemId in ItemScriptIds(catalog.KitchenContent))
            yield return (itemId, typeof(HouseKitchenItem));
    }

    internal static ImmutableArray<int> ItemScriptIds(ConstructionKitchenContent kitchen)
    {
        var tea = kitchen.Tea;
        return new[] { kitchen.BeerGlassItemId, tea.KettleItemId, tea.FullKettleItemId, tea.HotKettleItemId, tea.LeavesItemId }
            .Concat(kitchen.Drinks.Select(drink => drink.ItemId))
            .Concat(tea.Teapots.SelectMany(pot => new[] { pot.EmptyItemId, pot.WithLeavesItemId }.Concat(pot.TeaItemIds)))
            .Concat(tea.Cups.SelectMany(cup => new[] { cup.EmptyItemId, cup.PlainItemId, cup.MilkyItemId }))
            .Order().ToImmutableArray();
    }

}
