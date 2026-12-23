using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseStudyCrystalObject(HouseConstructionInteraction construction, IItemBuilder items)
    : HouseFurnitureObject(construction)
{
    public override bool UseItemOnGameObject(IItem used, ICharacter character)
    {
        var crystal = Construction.FindInstalledFurniture(character, Owner);
        if (crystal?.HotspotGroup != ConstructionFurnitureGroup.StudyCrystal)
            return base.UseItemOnGameObject(used, character);

        var config = Construction.Catalog.HouseContent.Features!.StudyCrystal;
        var family = config.StaffFamilies.FirstOrDefault(entry => entry.StaffItemIds.Contains(used.Id));
        if (family is null)
            return base.UseItemOnGameObject(used, character);

        var runeCost = family.RuneCost;
        var maximumRuneCost = crystal.Content.MaxStaffRuneCost;
        if (runeCost > maximumRuneCost)
        {
            character.SendChatMessage("You need a higher-tier crystal to change this staff.");
            return true;
        }

        var choices = config.Elements.Zip(family.StaffItemIds)
            .Where(choice => choice.Second != used.Id)
            .Select(choice =>
            {
                var (element, runeId) = choice.First;
                var label = runeCost == 0 ? element : $"{element} ({runeCost} runes)";
                return (label, (Action)(() => ConvertStaff(character, used, crystal.Key, choice.Second, runeId, runeCost)));
            });
        HouseConstructionMenu.OfferChoices(character, Owner, choices);
        return true;
    }

    private void ConvertStaff(ICharacter character, IItem used, ConstructionFurnitureKey crystalKey, int staffId, int runeId, int runeCost)
    {
        if (Construction.FindInstalledFurniture(character, Owner)?.Key != crystalKey)
            return;

        var inventory = character.Inventory;
        using var transaction = ItemContainerTransaction.Begin(inventory);
        var slot = inventory.Items.GetInstanceSlot(used);
        if (slot < 0)
            return;
        if (runeCost > 0 && !inventory.TryRemoveItemExact(items.Create().WithId(runeId).WithCount(runeCost).Build()))
        {
            character.SendChatMessage("You don't have enough runes of that element.");
            return;
        }

        inventory.ReplaceItem(slot, items.Create().WithId(staffId).WithCount(1).Build());
        transaction.Commit();
        character.SendChatMessage("The crystal changes the element of your staff.");
    }
}
