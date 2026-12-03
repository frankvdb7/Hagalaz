using System;
using System.Collections.Generic;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class KitchenSupplies(IItemBuilder items, IItemService itemDefinitions)
{
    public const int BeerGlass = 7742;

    private static readonly IReadOnlyDictionary<string, int[]> Supplies = new Dictionary<string, int[]>
    {
        ["WoodenShelves1"] = [7688, 7702, 7728],
        ["WoodenShelves2"] = [7688, 7702, 7728, BeerGlass],
        ["WoodenShelves3"] = [7688, 7714, 7732, BeerGlass, 1887],
        ["OakShelves1"] = [7688, 7702, 7728, BeerGlass, 1887, 1923],
        ["OakShelves2"] = [7688, 7714, 7732, BeerGlass, 1887, 1923, 2313],
        ["TeakShelves1"] = [7688, 7714, 7732, BeerGlass, 1887, 1923, 2313, 1931],
        ["TeakShelves2"] = [7688, 7726, 7735, BeerGlass, 1887, 1923, 2313, 1931, 1949],
        ["WoodenLarder"] = [7738, 1927],
        ["OakLarder"] = [7738, 1927, 1944, 1933],
        ["TeakLarder"] = [7738, 1927, 1944, 1933, 1942, 1550, 1957, 1985],
    };

    public IReadOnlyList<int> GetItems(ConstructionFurnitureDefinition furnishing) =>
        Supplies.TryGetValue(furnishing.Key, out var itemIds) ? itemIds : [];

    public string ItemName(int itemId) => itemDefinitions.FindItemDefinitionById(itemId).Name;

    public void Take(ICharacter character, ConstructionFurnitureDefinition furnishing, int itemId)
    {
        if (GetItems(furnishing).Contains(itemId) && !character.Inventory.AddItem(items.Create().WithId(itemId).Build()))
            character.SendChatMessage("You don't have enough room in your inventory.");
    }

    public bool TryFillGlass(ICharacter character, ConstructionFurnitureDefinition barrel, IItem glass)
    {
        if (glass.Id != BeerGlass)
            return false;

        var slot = character.Inventory.Items.GetInstanceSlot(glass);
        if (slot < 0)
            return false;

        var drinkId = barrel.Key switch
        {
            "BeerBarrel" => 7740,
            "CiderBarrel" => 7752,
            "AsgarnianAleBarrel" => 7744,
            "GreenmansAleBarrel" => 7746,
            "DragonBitterBarrel" => 7748,
            "ChefsDelightBarrel" => 7754,
            _ => 0
        };
        if (drinkId == 0)
            return false;

        character.Inventory.ReplaceItem(slot, items.Create().WithId(drinkId).Build());
        character.SendChatMessage("You fill the glass from the barrel.");
        return true;
    }
}
