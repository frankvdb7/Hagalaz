using System;
using System.Collections.Immutable;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Equipment.Barrows;

namespace Hagalaz.Game.Scripts.Skills.Construction;

public sealed class HouseWorkshopRepairObject(HouseConstructionInteraction construction, IItemBuilder items, IEquipmentScriptProvider equipment)
    : HouseFurnitureObject(construction)
{
    public override bool UseItemOnGameObject(IItem used, ICharacter character)
    {
        var station = Construction.FindInstalledFurniture(character, Owner);
        if (station?.HotspotGroup != ConstructionFurnitureGroup.WorkshopRepair)
            return base.UseItemOnGameObject(used, character);

        var repairTier = station.Content.RepairTier;
        if (repairTier >= 3 && FindBarrowsEquipment(used) is { } barrows &&
            barrows.QuoteRepair(used, character.Statistics.LevelForExperience(StatisticsConstants.Smithing)) is { } quote)
        {
            HouseConstructionMenu.OfferChoices(character, Owner,
                [($"Repair for {quote.Cost:N0} coins", () => ConfirmBarrowsRepair(character, station.Key, used, barrows, quote))]);
            return true;
        }

        var rule = Construction.Catalog.HouseContent.Features!.JunkRepairs
            .FirstOrDefault(entry => entry.DamagedItemId == used.Id && repairTier >= entry.MinimumRepairTier);
        return rule is not null
            ? RepairJunk(character, used, rule.Results, rule.SkillId, rule.Experience)
            : base.UseItemOnGameObject(used, character);
    }

    private void ConfirmBarrowsRepair(ICharacter character, ConstructionFurnitureKey key, IItem used, BarrowsEquipment barrows,
        (int ItemId, int Cost) quote)
    {
        if (Construction.FindInstalledFurniture(character, Owner)?.Key != key ||
            barrows.QuoteRepair(used, character.Statistics.LevelForExperience(StatisticsConstants.Smithing)) != quote)
            return;

        var inventory = character.Inventory;
        var repaired = items.Create().WithId(quote.ItemId).WithExtraData("-1").Build();
        using var transaction = ItemContainerTransaction.Begin(inventory, character.MoneyPouch);
        var slot = inventory.Items.GetInstanceSlot(used);
        if (slot < 0)
            return;
        if (!character.MoneyPouch.TryRemoveExact(quote.Cost))
        {
            character.SendChatMessage("You don't have enough coins to repair this item.");
            return;
        }

        inventory.ReplaceItem(slot, repaired);
        transaction.Commit();
        character.SendChatMessage("You repair the item.");
    }

    // Fully broken pieces have no equipment script. Look up the last wearable stage.
    private BarrowsEquipment? FindBarrowsEquipment(IItem used) =>
        used.EquipmentScript as BarrowsEquipment ??
        (used.Id > 0 ? equipment.FindEquipmentScriptById(used.Id - 1) as BarrowsEquipment : null);

    private bool RepairJunk(ICharacter character, IItem used, ImmutableArray<ConstructionWeightedRepairResult> products, int skill, int experience)
    {
        var inventory = character.Inventory;
        var slot = inventory.Items.GetInstanceSlot(used);
        if (slot < 0)
            return false;

        var level = Math.Clamp(character.Statistics.GetSkillLevel(skill), 1, 99);
        var succeeded = Random.Shared.Next(100) < 30 + 65 * (level - 1) / 98;
        using (var transaction = ItemContainerTransaction.Begin(inventory))
        {
            if (!inventory.TryRemoveItemExact(used, slot))
                return true;
            if (succeeded)
            {
                var roll = Random.Shared.Next(100);
                var product = products.First(result => roll < result.UpperRoll);
                if (!inventory.AddItem(items.Create().WithId(product.ItemId).Build()))
                    return true;
            }

            transaction.Commit();
        }

        if (succeeded)
            character.Statistics.AddExperience(skill, experience);
        character.SendChatMessage(succeeded ? "You repair the item." : "The item breaks beyond repair.");
        return true;
    }
}
