using System;
using System.Collections.Immutable;
using System.Linq;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseKitchenItemScriptFactory(IConstructionCatalog catalog) : IItemScriptFactory
{
    public async IAsyncEnumerable<(int itemId, Type scriptType)> GetScripts()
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

    internal static void Validate(ConstructionKitchenContent kitchen)
    {
        if (kitchen is null || kitchen.Drinks.IsDefaultOrEmpty || kitchen.Tea is not { } tea ||
            tea.Teapots.IsDefaultOrEmpty || tea.Cups.IsDefaultOrEmpty)
            throw new InvalidOperationException("The Construction kitchen content definition is incomplete.");

        foreach (var pot in tea.Teapots)
            if (pot.TeaItemIds.IsDefaultOrEmpty)
                throw new InvalidOperationException($"The Construction teapot definition '{pot.EmptyItemId}' is invalid.");

        var itemIds = ItemScriptIds(kitchen);
        if (tea.MilkItemId <= 0 || tea.BucketItemId <= 0 || tea.MilkItemId == tea.BucketItemId ||
            tea.CookingLevel is < 1 or > 99 || tea.BrewingExperience <= 0 || tea.BoilTicks <= 0 ||
            itemIds.Any(id => id <= 0) || itemIds.Distinct().Count() != itemIds.Length ||
            itemIds.Contains(tea.MilkItemId) || itemIds.Contains(tea.BucketItemId))
            throw new InvalidOperationException("The Construction kitchen item identities or tea requirements are invalid.");

        foreach (var cup in tea.Cups)
            if (cup.ConstructionBoost <= 0)
                throw new InvalidOperationException($"The Construction tea cup definition '{cup.EmptyItemId}' is invalid.");

        foreach (var drink in kitchen.Drinks)
        {
            if (drink.EmptyContainerItemId != kitchen.BeerGlassItemId ||
                drink.SkillId < 0 || drink.SkillId >= StatisticsConstants.SkillsCount ||
                drink.FlatBoost < 0 || drink.PercentBoost < 0 || drink.AttackDrain < 0 || drink.AttackDrainPercent < 0 ||
                drink.StrengthDrain < 0 || drink.Healing < 0)
                throw new InvalidOperationException($"The Construction drink definition '{drink.ItemId}' is invalid.");
        }
    }
}
