using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Scripts.Model.Items;

namespace Hagalaz.Game.Scripts.Skills.Combat.Ranged.Crossbows
{
    /// <summary>
    ///     Equipment script for crossbow bolts.
    /// </summary>
    public class Bolts : EquipmentScript
    {
        /// <summary>
        ///     Happens when bolts are equipped for this character.
        /// </summary>
        public override void OnEquipped(IItem item, ICharacter character)
        {
            switch (item.Id)
            {
                // OPAL
                case 9236: character.AddState(new EnchantedOpalBoltsEquippedState()); break;
                // DIAMOND
                case 9243: character.AddState(new EnchantedDiamondBoltsEquippedState()); break;
                // DRAGON
                case 9244: character.AddState(new EnchantedDragonstoneBoltsEquippedState()); break;
                // ONYX
                case 9245: character.AddState(new EnchantedOnyxBoltsEquippedState()); break;
            }

            character.AddState(new BoltsEquippedState());
        }

        /// <summary>
        ///     Happens when bolts are unequipped for this character.
        /// </summary>
        public override void OnUnequipped(IItem item, ICharacter character)
        {
            switch (item.Id)
            {
                // OPAL
                case 9236: character.RemoveState<EnchantedOpalBoltsEquippedState>(); break;
                // DIAMOND
                case 9243: character.RemoveState<EnchantedDiamondBoltsEquippedState>(); break;
                // DRAGON
                case 9244: character.RemoveState<EnchantedDragonstoneBoltsEquippedState>(); break;
                // ONYX
                case 9245: character.RemoveState<EnchantedOnyxBoltsEquippedState>(); break;
            }

            character.RemoveState<BoltsEquippedState>();
        }
    }
}
