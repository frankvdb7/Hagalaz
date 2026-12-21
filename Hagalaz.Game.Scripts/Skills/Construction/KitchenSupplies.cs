using System;
using System.Collections.Generic;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class KitchenSupplies(IItemBuilder items, IItemService itemDefinitions, IConstructionCatalog catalog)
{
    public int BeerGlassItemId => catalog.KitchenContent.BeerGlassItemId;

    public IReadOnlyList<int> GetItems(ConstructionFurnitureDefinition furnishing, int objectId = 0) =>
        furnishing.FindToolStorePiece(objectId)?.ItemIds ?? furnishing.Content?.SupplyItemIds ?? [];

    public string ItemName(int itemId) => itemDefinitions.FindItemDefinitionById(itemId).Name;

    public void Take(ICharacter character, ConstructionFurnitureDefinition furnishing, int itemId, int objectId = 0)
    {
        if (GetItems(furnishing, objectId).Contains(itemId) && !character.Inventory.AddItem(items.Create().WithId(itemId).Build()))
            character.SendChatMessage("You don't have enough room in your inventory.");
    }

    public bool TryFillGlass(ICharacter character, ConstructionFurnitureDefinition barrel, IItem glass)
    {
        if (glass.Id != BeerGlassItemId)
            return false;

        var slot = character.Inventory.Items.GetInstanceSlot(glass);
        if (slot < 0)
            return false;

        var drinkId = barrel.Content?.BarrelDrinkId ?? 0;
        if (drinkId == 0)
            return false;

        character.Inventory.ReplaceItem(slot, items.Create().WithId(drinkId).Build());
        character.SendChatMessage("You fill the glass from the barrel.");
        return true;
    }
}
