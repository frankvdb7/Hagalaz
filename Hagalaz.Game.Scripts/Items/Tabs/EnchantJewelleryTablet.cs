using System.Collections.Generic;
using System.Linq;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Scripts.Model.Items;

namespace Hagalaz.Game.Scripts.Items.Tabs;

[ItemScriptMetaData([8016, 8017, 8018, 8019, 8020, 8021])]
public sealed class EnchantJewelleryTablet(IItemBuilder items) : ItemScript
{
    private static readonly Dictionary<(int TabletId, int SourceItemId), int> _products = new()
    {
        [(8016, 1637)] = 2550, [(8016, 1656)] = 3853, [(8016, 11072)] = 11074, [(8016, 1694)] = 1727,
        [(8017, 1639)] = 2552, [(8017, 1658)] = 5521, [(8017, 11076)] = 11079, [(8017, 1696)] = 1729,
        [(8018, 1641)] = 2568, [(8018, 1660)] = 11194, [(8018, 11085)] = 11088, [(8018, 1698)] = 1725,
        [(8019, 1643)] = 2570, [(8019, 1662)] = 11090, [(8019, 11092)] = 11095, [(8019, 1700)] = 1731,
        [(8020, 1645)] = 2572, [(8020, 1664)] = 11105, [(8020, 11115)] = 11118, [(8020, 1702)] = 1712,
        [(8021, 6575)] = 6583, [(8021, 6577)] = 11128, [(8021, 11130)] = 11133, [(8021, 6581)] = 6585
    };

    public override void ItemClickedInInventory(ComponentClickType clickType, IItem item, ICharacter character)
    {
        if (clickType != ComponentClickType.LeftClick)
        {
            base.ItemClickedInInventory(clickType, item, character);
            return;
        }

        var target = character.Inventory.Items.FirstOrDefault(candidate =>
            candidate != null && _products.ContainsKey((item.Id, candidate.Id)));
        if (target is null)
        {
            character.SendChatMessage("You do not have any jewellery that this tablet can enchant.");
            return;
        }

        TryEnchant(character, item.Id, target);
    }

    public override bool UseItemOnItem(IItem used, IItem usedWith, ICharacter character)
    {
        var (tabletId, target) = IsTablet(used.Id) ? (used.Id, usedWith) : (usedWith.Id, used);
        if (!IsTablet(tabletId))
            return base.UseItemOnItem(used, usedWith, character);

        if (!_products.ContainsKey((tabletId, target.Id)))
        {
            character.SendChatMessage("You cannot enchant this item with that tablet.");
            return true;
        }

        TryEnchant(character, tabletId, target);
        return true;
    }

    private void TryEnchant(ICharacter character, int tabletId, IItem target)
    {
        if (!_products.TryGetValue((tabletId, target.Id), out var productId))
            return;

        var slot = character.Inventory.Items.GetInstanceSlot(target);
        if (slot == -1)
            return;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        if (!character.Inventory.TryRemoveItemExact(items.Create().WithId(tabletId).WithCount(1).Build()))
            return;

        character.Inventory.ReplaceItem(slot, items.Create().WithId(productId).Build());
        transaction.Commit();
    }

    private static bool IsTablet(int itemId) => itemId is >= 8016 and <= 8021;
}
