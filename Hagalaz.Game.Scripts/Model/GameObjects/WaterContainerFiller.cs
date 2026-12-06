using Hagalaz.Game.Abstractions.Builders.Item;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;

namespace Hagalaz.Game.Scripts.Model.GameObjects;

public sealed class WaterContainerFiller(IItemBuilder items)
{
    public bool TryFill(IItem used, ICharacter character, string source)
        => TryFill(used, character, source, emptyKettleId: 7688, fullKettleId: 7690);

    public bool TryFill(IItem used, ICharacter character, string source, int emptyKettleId, int fullKettleId)
    {
        var waterItemId = used.Id == emptyKettleId ? fullKettleId : used.Id switch
        {
            229 => 227,
            1923 => 1921,
            1925 => 1929,
            1935 => 1937,
            _ => 0
        };
        if (waterItemId == 0)
            return false;

        var slot = character.Inventory.Items.GetInstanceSlot(used);
        if (slot < 0)
            return false;

        character.QueueAnimation(Animation.Create(827));
        character.Inventory.ReplaceItem(slot, items.Create().WithId(waterItemId).Build());
        character.SendChatMessage($"You filled the {used.Name.ToLowerInvariant()} with water from {source}.");
        return true;
    }
}
