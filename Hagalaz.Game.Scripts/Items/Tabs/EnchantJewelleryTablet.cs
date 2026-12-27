using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Collections;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Scripts.Model.Items;
using Microsoft.Extensions.DependencyInjection;

namespace Hagalaz.Game.Scripts.Items.Tabs;

[ItemScriptMetaData([8016, 8017, 8018, 8019, 8020, 8021])]
public sealed class EnchantJewelleryTablet(IItemBuilder items, IServiceScopeFactory scopeFactory) : ItemScript
{
    public override void ItemClickedInInventory(ComponentClickType clickType, IItem item, ICharacter character)
    {
        if (clickType != ComponentClickType.LeftClick)
        {
            base.ItemClickedInInventory(clickType, item, character);
            return;
        }

        var buttonId = ButtonIdFor(item.Id);
        if (buttonId == 0)
            return;

        character.QueueTask(cancellationToken => EnchantFirstMatchingAsync(character, item.Id, buttonId, cancellationToken));
    }

    public override bool UseItemOnItem(IItem used, IItem usedWith, ICharacter character)
    {
        var (tabletId, target) = ButtonIdFor(used.Id) != 0 ? (used.Id, usedWith) : (usedWith.Id, used);
        var buttonId = ButtonIdFor(tabletId);
        if (buttonId == 0)
            return base.UseItemOnItem(used, usedWith, character);

        character.QueueTask(cancellationToken => EnchantTargetAsync(character, tabletId, buttonId, target, cancellationToken));
        return true;
    }

    private async Task EnchantFirstMatchingAsync(ICharacter character, int tabletId, int buttonId, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var magicService = scope.ServiceProvider.GetRequiredService<IMagicService>();
        var products = await magicService.FindEnchantingSpellProductsByButtonId(buttonId, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        foreach (var candidate in character.Inventory.Items)
        {
            if (candidate is null)
                continue;

            var match = products.FirstOrDefault(product => product.ResourceId == candidate.Id);
            if (match is not null)
            {
                TryReplace(character, tabletId, candidate, match.ProductId);
                return;
            }
        }

        character.SendChatMessage("You do not have any jewellery that this tablet can enchant.");
    }

    private async Task EnchantTargetAsync(ICharacter character, int tabletId, int buttonId, IItem target, CancellationToken cancellationToken)
    {
        await using var scope = scopeFactory.CreateAsyncScope();
        var magicService = scope.ServiceProvider.GetRequiredService<IMagicService>();
        var match = await magicService.FindEnchantingSpellProductByButtonId(buttonId, target.Id, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();

        if (match is null)
        {
            character.SendChatMessage("You cannot enchant this item with that tablet.");
            return;
        }

        TryReplace(character, tabletId, target, match.ProductId);
    }

    private void TryReplace(ICharacter character, int tabletId, IItem target, int productId)
    {
        var slot = character.Inventory.Items.GetInstanceSlot(target);
        if (slot == -1)
            return;

        using var transaction = ItemContainerTransaction.Begin(character.Inventory);
        if (!character.Inventory.TryRemoveItemExact(items.Create().WithId(tabletId).WithCount(1).Build()))
            return;

        character.Inventory.ReplaceItem(slot, items.Create().WithId(productId).Build());
        transaction.Commit();
    }

    private static int ButtonIdFor(int tabletId) => tabletId switch
    {
        8016 => 29,
        8017 => 41,
        8018 => 53,
        8019 => 61,
        8020 => 76,
        8021 => 88,
        _ => 0
    };
}
