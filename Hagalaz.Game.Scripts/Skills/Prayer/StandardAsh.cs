using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Model.Items;
using Hagalaz.Game.Scripts.Skills.Construction;
using Hagalaz.Game.Abstractions.Features.States.Effects;

namespace Hagalaz.Game.Scripts.Skills.Prayer
{
    /// <summary>
    ///     Contains ash script.
    /// </summary>
    public class StandardAsh : ItemScript
    {
        private readonly IPrayerService _prayerService;

        public StandardAsh(IPrayerService prayerService) => _prayerService = prayerService;

        /// <summary>
        ///     Uses the item on game object.
        /// </summary>
        /// <param name="used">The used.</param>
        /// <param name="usedOn">The used on.</param>
        /// <param name="character">The character.</param>
        /// <returns></returns>
        public override bool UseItemOnGameObject(IItem used, IGameObject usedOn, ICharacter character) =>
            usedOn.Id == HouseChapelAltarObject.GildedAltarId && usedOn.Script is not HouseChapelAltarObject &&
            Prayer.UseOnAltar(character, used, usedOn, _prayerService);


        /// <summary>
        ///     Items the clicked in inventory.
        /// </summary>
        /// <param name="clickType">Type of the click.</param>
        /// <param name="item">The item.</param>
        /// <param name="character">The character.</param>
        public override void ItemClickedInInventory(ComponentClickType clickType, IItem item, ICharacter character)
        {
            if (clickType == ComponentClickType.LeftClick)
            {
                character.QueueTask(cancellationToken => Scatter(character, item, cancellationToken));
            }
            else
            {
                base.ItemClickedInInventory(clickType, item, character);
            }
        }

        /// <summary>
        ///     Buries the specified item.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <param name="item">The item.</param>
        /// <param name="cancellationToken">Cancels the action.</param>
        private async Task Scatter(ICharacter character, IItem item, System.Threading.CancellationToken cancellationToken)
        {
            if (character.HasState<BuryingBonesState>())
            {
                return;
            }

            var availableItem = await Prayer.FindAvailableItem(character, item, _prayerService, cancellationToken);
            if (availableItem == null) return;
            var (definition, slot) = availableItem.Value;

            character.Interrupt(this);
            character.QueueAnimation(Animation.Create(827)); //TODO - Find scatter anim and graphic
            character.AddState(new BuryingBonesState { TicksLeft = 2, OnRemovedCallback = () => OnRemovedCallBack(character, item, definition, slot) });
        }

        /// <summary>
        ///     Called when [removed call back].
        /// </summary>
        /// <param name="character">The character.</param>
        /// <param name="toRemove">To remove.</param>
        /// <param name="definition">The definition.</param>
        /// <param name="slot">The slot.</param>
        private static void OnRemovedCallBack(ICharacter character, IItem toRemove, PrayerDto definition, int slot)
        {
            var removed = character.Inventory.RemoveItem(toRemove, slot);
            if (removed > 0)
            {
                character.SendChatMessage("You scatter the ashes.");
                character.Statistics.AddExperience(StatisticsConstants.Prayer, definition.Experience);
            }
        }
    }
}
