using System.Diagnostics.CodeAnalysis;
using Hagalaz.Game.Abstractions.Builders.GroundItem;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Common;

namespace Hagalaz.Game.Scripts.Skills.Combat.Ranged
{
    /// <summary>
    ///     Static class for methods such as ammo dropping.
    /// </summary>
    public static class Ammo
    {
        /// <summary>
        ///     Remove's ammo from specific character where ammoItem is item
        ///     in character's equipment any slot.
        ///     And drops ammo on the ground if required.
        ///     This method can do nothing on certain conditions.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <param name="ammoItem">The ammo item.</param>
        /// <param name="location">The location.</param>
        /// <param name="delay">The delay.</param>
        /// <param name="amount">The amount.</param>
        /// <returns></returns>
        public static bool RemoveAmmo(ICharacter character, IItem ammoItem, ILocation location, int delay, int amount = 1)
        {
            var slot = character.Equipment.GetInstanceSlot(ammoItem);
            if (slot == EquipmentSlot.NoSlot)
            {
                return false;
            }

            if (ammoItem.Count < amount)
            {
                return false;
            }

            var removal = ammoItem.Clone();
            removal.Count = amount;

            if (character.Equipment.RemoveEquippedItem(removal, slot) < amount)
            {
                return false;
            }

            var dropChance = 0.75 + character.Statistics.GetSkillLevel(StatisticsConstants.Ranged) * 0.001; // max ~85%
            if (!(RandomStatic.Generator.NextDouble() <= dropChance))
            {
                return true;
            }

            var pickupChance = 0.0;
            if (character.HasState<AvasAttractorEquippedState>())
            {
                pickupChance = 0.85;
            }
            else if (character.HasState<AvasAccumulatorEquippedState>())
            {
                pickupChance = 0.95;
            }
            else if (character.HasState<AvasAlerterEquippedState>())
            {
                pickupChance = 0.98;
            }

            var groundItemBuilder = character.ServiceProvider.GetRequiredService<IGroundItemBuilder>();
            character.QueueTask(new RsTask(() =>
                {
                    if (pickupChance > 0.0 && RandomStatic.Generator.NextDouble() <= pickupChance)
                    {
                        character.Equipment.TryRestoreEquippedItem(slot, removal);
                    }
                    else
                    {
                        groundItemBuilder.Create()
                            .WithItem(removal)
                            .WithLocation(location)
                            .WithOwner(character)
                            .Spawn();
                    }
                }, delay));

            return true;
        }

        /// <summary>
        ///     Determines whether the character has suitable bow ammunition equipped.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <param name="amount">The amount.</param>
        /// <returns>
        ///     <c>true</c> if the character has suitable bow ammunition; otherwise, <c>false</c>.
        /// </returns>
        public static bool HasSuitableBowAmmo(ICharacter character, int amount = 1) =>
            HasSuitableAmmo(character, RangedWeaponKind.Bow, amount);

        /// <summary>
        ///     Determines whether the character has suitable ammunition equipped for the specified ranged weapon kind.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <param name="weaponKind">The expected ranged weapon kind.</param>
        /// <param name="amount">The minimum ammunition count required.</param>
        /// <returns>
        ///     <c>true</c> if the character has compatible ammunition in sufficient quantity; otherwise, <c>false</c>.
        /// </returns>
        public static bool HasSuitableAmmo(ICharacter character, RangedWeaponKind weaponKind, int amount = 1) =>
            TryGetSuitableAmmo(character, weaponKind, out _, amount);

        /// <summary>
        ///     Attempts to retrieve suitable ammunition equipped for the specified ranged weapon kind.
        /// </summary>
        /// <param name="character">The character.</param>
        /// <param name="weaponKind">The expected ranged weapon kind.</param>
        /// <param name="ammo">The equipped ammunition item when suitable.</param>
        /// <param name="amount">The minimum ammunition count required.</param>
        /// <returns>
        ///     <c>true</c> if the character has compatible ammunition in sufficient quantity; otherwise, <c>false</c>.
        /// </returns>
        public static bool TryGetSuitableAmmo(
            ICharacter character,
            RangedWeaponKind weaponKind,
            [NotNullWhen(true)] out IItem? ammo,
            int amount = 1)
        {
            ammo = character.Equipment[EquipmentSlot.Arrow];
            if (ammo == null || ammo.Count <= 0)
            {
                character.SendChatMessage("There's no ammo left in your quiver.");
                return false;
            }

            if (ammo.Count < amount)
            {
                character.SendChatMessage("There's not enough ammo left in your quiver.");
                return false;
            }

            var compatibility = character.Equipment[EquipmentSlot.Weapon]?.EquipmentDefinition.RangedWeaponCompatibility;
            if (compatibility is null || compatibility.WeaponKind != weaponKind)
            {
                return false;
            }

            var ammoDefinition = ammo.EquipmentDefinition.RangedAmmoDefinition;
            if (ammoDefinition is null || !compatibility.IsCompatibleWith(ammoDefinition))
            {
                character.SendChatMessage("This ammo is not suitable with your weapon.");
                return false;
            }

            return true;
        }
    }
}
