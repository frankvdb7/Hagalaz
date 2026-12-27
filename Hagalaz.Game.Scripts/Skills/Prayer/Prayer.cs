using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.GameObjects;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Dialogues.Generic;
using Hagalaz.Game.Abstractions.Features.States.Effects;

namespace Hagalaz.Game.Scripts.Skills.Prayer
{
    public static class Prayer
    {
        internal static async Task<(PrayerDto Definition, int Slot)?> FindAvailableItem(
            ICharacter character,
            IItem item,
            IPrayerService prayerService,
            CancellationToken cancellationToken)
        {
            var definition = await prayerService.FindById(item.Id, cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            if (definition == null)
            {
                return null;
            }

            var slot = character.Inventory.Items.GetInstanceSlot(item);
            return slot == -1 ? null : (definition, slot);
        }

        public static bool UseOnAltar(ICharacter character, IItem item, IGameObject altar, IPrayerService prayerService,
            System.Func<double>? offeringMultiplier = null)
        {
            if (character.HasState<BuryingBonesState>())
            {
                return true;
            }

            var slot = character.Inventory.Items.GetInstanceSlot(item);
            if (slot == -1)
            {
                return false;
            }
            
            var dto = prayerService.FindById(item.Id).Result;
            if (dto == null)
            {
                return false;
            }
            var dialogue = character.ServiceProvider.GetRequiredService<InteractiveDialogueScript>();
            dialogue.ProductIds = [dto.ItemId];
            dialogue.Options = InteractiveDialogueOptions.Offer;
            dialogue.Info = "Choose how many you wish to offer, <br>then click on the item to begin.";
            var confirmed = false;
            dialogue.PerformMakeProductCallback = (productId, currentCount) =>
            {
                if (!confirmed && productId == dto.ItemId && currentCount > 0)
                {
                    confirmed = true;
                    character.QueueTask(new OfferTask(character, altar, dto, currentCount, 3, offeringMultiplier));
                }

                return true;
            };

            var count = character.Inventory.Items.GetCountById(dto.ItemId);
            dialogue.SetMaxCount(count, false);
            dialogue.SetCurrentCount(count, false);

            return InteractiveDialogueScript.OpenInteractiveDialogue(character, dialogue);
        }
    }
}
