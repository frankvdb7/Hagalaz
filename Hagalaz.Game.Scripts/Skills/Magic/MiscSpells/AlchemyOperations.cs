using System;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Resources;

namespace Hagalaz.Game.Scripts.Skills.Magic.MiscSpells;

internal static class AlchemyOperations
{
    public static bool Cast(
        ICharacter caster,
        IItem item,
        IItemBuilder itemBuilder,
        MagicMiscSpellDto definition,
        int coinAmount,
        int animationId,
        int graphicId,
        double experience)
    {
        if (item.ItemScript is IHouseSupplyItemScript || caster.HasState<AlchingState>()) return false;
        if (!caster.Magic.CheckMagicLevel(definition.RequiredLevel)) return false;

        var requiredRunes = definition.RequiredRunes.ToArray();
        var requiredRuneCounts = definition.RequiredRuneCounts.ToArray();
        if (!caster.Magic.CheckRunes(requiredRunes, requiredRuneCounts)) return false;

        var slot = caster.Inventory.Items.GetInstanceSlot(item);
        if (slot == -1) return false;

        // Runes, the source item and the coin payout commit together or not at all.
        using (var transaction = ItemContainerTransaction.Begin(caster.MoneyPouch))
        {
            caster.Magic.RemoveRunes(requiredRunes, requiredRuneCounts);
            if (caster.Inventory.Items[slot] is not { } remaining || remaining.Id != item.Id ||
                !caster.Inventory.TryRemoveItemExact(itemBuilder.Create().WithId(item.Id).WithCount(1).Build(), slot) ||
                !TryPay(caster, itemBuilder, coinAmount))
            {
                caster.SendChatMessage(GameStrings.InventoryFull);
                return false;
            }

            transaction.Commit();
        }

        caster.QueueAnimation(Animation.Create(animationId));
        caster.QueueGraphic(Graphic.Create(graphicId));
        caster.Statistics.AddExperience(StatisticsConstants.Magic, experience);
        caster.Configurations.SendGlobalCs2Int(168, 7);
        caster.AddState(new AlchingState { TicksLeft = 2 });
        return true;
    }

    // Coins go to the inventory when they fit (the pre-existing normal-cast result); the money pouch is the fallback.
    // The 742 destination for the full-inventory case is unverified; the pouch avoids losing the cast's cost.
    private static bool TryPay(ICharacter caster, IItemBuilder itemBuilder, int coinAmount)
    {
        var coins = itemBuilder.Create().WithId(995).WithCount(coinAmount).Build();
        return caster.Inventory.Items.HasSpaceFor(coins) ? caster.Inventory.AddItem(coins) : caster.MoneyPouch.Add(coinAmount);
    }
}
