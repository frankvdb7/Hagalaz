using System;
using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Skills.Crafting;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseClockmakingBenchObject(HouseConstructionInteraction construction, IPlayerOwnedHouseService houses,
    ICraftingSkillService crafting) : HouseFurnitureObject(construction)
{
    protected override bool TryHandleFurnitureClick(ICharacter clicker, GameObjectClickType clickType)
    {
        if (clickType != GameObjectClickType.Option1Click ||
            Construction.FindInstalledFurniture(clicker, Owner) is not { } recipe ||
            recipe.HotspotGroup != ConstructionFurnitureGroup.ClockmakingBench)
            return false;

        if (recipe.PredecessorKey is null)
        {
            clicker.SendChatMessage("You need a tier 2 clockmaking bench to make clockwork.");
            return true;
        }

        var choices = new List<(string Text, Action Run)>
        {
            ("Make clockwork", () => RunIfInstalled(clicker, recipe.Key, () => crafting.MakeClockwork(clicker)))
        };
        if (!recipe.Content.ClockworkProducts.IsDefaultOrEmpty)
            foreach (var product in recipe.Content.ClockworkProducts)
            {
                var id = product.ItemId;
                choices.Add((product.Name, () => RunIfInstalled(clicker, recipe.Key, () => crafting.MakeClockworkToy(clicker, id))));
            }

        HouseConstructionMenu.OfferChoices(clicker, Owner, choices);
        return true;
    }

    private void RunIfInstalled(ICharacter clicker, ConstructionFurnitureKey key, Action action)
    {
        if (houses.FindInstalledFurniture(clicker, Owner)?.Key == key)
            action();
    }
}
