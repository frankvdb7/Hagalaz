using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Model.Items;
using Hagalaz.Game.Scripts.Skills.Construction;

namespace Hagalaz.Game.Scripts.Skills.Prayer;

public abstract class StandardPrayerOfferingItem(IPrayerService prayerService, string? startMessage, string completeMessage) : ItemScript
{
    public override bool UseItemOnGameObject(IItem used, IGameObject usedOn, ICharacter character) =>
        usedOn.Id == HouseChapelAltarObject.GildedAltarId && usedOn.Script is not HouseChapelAltarObject &&
        Prayer.UseOnAltar(character, used, usedOn, prayerService);

    public override void ItemClickedInInventory(ComponentClickType clickType, IItem item, ICharacter character)
    {
        if (clickType == ComponentClickType.LeftClick)
        {
            character.QueueTask(cancellationToken => PerformAsync(character, item, cancellationToken));
            return;
        }

        base.ItemClickedInInventory(clickType, item, character);
    }

    private async Task PerformAsync(ICharacter character, IItem item, CancellationToken cancellationToken)
    {
        if (character.HasState<BuryingBonesState>())
            return;

        var availableItem = await Prayer.FindAvailableItem(character, item, prayerService, cancellationToken);
        if (availableItem is null)
            return;

        var (definition, slot) = availableItem.Value;
        character.Interrupt(this);
        if (startMessage is not null)
            character.SendChatMessage(startMessage);
        character.QueueAnimation(Animation.Create(827));
        character.AddState(new BuryingBonesState
        {
            TicksLeft = 2,
            OnRemovedCallback = () => Complete(character, item, definition, slot)
        });
    }

    private void Complete(ICharacter character, IItem toRemove, PrayerDto definition, int slot)
    {
        if (character.Inventory.RemoveItem(toRemove, slot) <= 0)
            return;

        character.SendChatMessage(completeMessage);
        character.Statistics.AddExperience(StatisticsConstants.Prayer, definition.Experience);
    }
}
