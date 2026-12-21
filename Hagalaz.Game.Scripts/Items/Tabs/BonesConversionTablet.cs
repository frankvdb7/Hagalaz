using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Scripts.Model.Items;
using Hagalaz.Game.Scripts.Skills.Magic.MiscSpells;

namespace Hagalaz.Game.Scripts.Items.Tabs;

[ItemScriptMetaData([8014, 8015])]
public sealed class BonesConversionTablet(IItemBuilder items) : ItemScript
{
    public override void ItemClickedInInventory(ComponentClickType clickType, IItem item, ICharacter character)
    {
        if (clickType != ComponentClickType.LeftClick)
        {
            base.ItemClickedInInventory(clickType, item, character);
            return;
        }

        var foodId = item.Id == 8015 ? 6883 : 1963;
        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        if (character.Inventory.TryRemoveItemExact(items.Create().WithId(item.Id).WithCount(1).Build()) &&
            BonesConversion.TryConvert(character, items, foodId, 0))
            transaction.Commit();
    }
}
