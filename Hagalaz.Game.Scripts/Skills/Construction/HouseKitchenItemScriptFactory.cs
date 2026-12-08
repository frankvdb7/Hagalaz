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
        if (kitchen is null || kitchen.Drinks.IsDefaultOrEmpty || kitchen.Tea is not { } tea || tea.Teapots.IsDefaultOrEmpty || tea.Cups.IsDefaultOrEmpty)
            throw new InvalidOperationException("The Construction kitchen content definition is incomplete.");

        ValidateTeaItemArrays(tea);
        ValidateItemIdentities(kitchen, tea);
        ValidateTeaEffects(tea);
        ValidateDrinkEffects(kitchen);
    }

    private static void ValidateTeaItemArrays(ConstructionTeaDefinition tea)
    {
        if (tea.Teapots.Any(pot => pot.TeaItemIds.IsDefaultOrEmpty))
            throw new InvalidOperationException("A Construction teapot definition has no tea item identities.");
    }

    private static void ValidateItemIdentities(ConstructionKitchenContent kitchen, ConstructionTeaDefinition tea)
    {
        var itemIds = ItemScriptIds(kitchen);
        if (tea.MilkItemId <= 0 || tea.BucketItemId <= 0 || tea.MilkItemId == tea.BucketItemId ||
            itemIds.Any(id => id <= 0) || itemIds.Distinct().Count() != itemIds.Length ||
            itemIds.Contains(tea.MilkItemId) || itemIds.Contains(tea.BucketItemId))
            throw new InvalidOperationException("The Construction kitchen item identities are invalid.");
    }

    private static void ValidateTeaEffects(ConstructionTeaDefinition tea)
    {
        if (tea.CookingLevel is < 1 or > 99 || tea.BrewingExperience <= 0 || tea.BoilTicks <= 0 ||
            tea.Cups.Any(cup => cup.ConstructionBoost <= 0))
            throw new InvalidOperationException("The Construction tea requirements are invalid.");
    }

    private static void ValidateDrinkEffects(ConstructionKitchenContent kitchen)
    {
        if (kitchen.Drinks.Any(drink => drink.EmptyContainerItemId != kitchen.BeerGlassItemId ||
                drink.SkillId < 0 || drink.SkillId >= StatisticsConstants.SkillsCount ||
                drink.FlatBoost < 0 || drink.PercentBoost < 0 || drink.AttackDrain < 0 || drink.AttackDrainPercent < 0 ||
                drink.StrengthDrain < 0 || drink.Healing < 0))
            throw new InvalidOperationException("A Construction drink definition is invalid.");
    }
}
