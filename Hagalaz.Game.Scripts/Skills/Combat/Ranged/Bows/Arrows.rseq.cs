using System.Collections.Frozen;
using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Features.States.Effects;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Model.Items;

namespace Hagalaz.Game.Scripts.Skills.Combat.Ranged.Bows
{
    /// <summary>
    ///     Class for misc methods related to arrows and arrows equipment script.
    /// </summary>
    public class Arrows : EquipmentScript
    {
        private static readonly FrozenDictionary<RangedAmmoFamily, int> _pullBackGraphics = new Dictionary<RangedAmmoFamily, int>
        {
            [RangedAmmoFamily.BronzeArrow] = 19,
            [RangedAmmoFamily.IronArrow] = 18,
            [RangedAmmoFamily.SteelArrow] = 20,
            [RangedAmmoFamily.MithrilArrow] = 21,
            [RangedAmmoFamily.AdamantineArrow] = 22,
            [RangedAmmoFamily.RuneArrow] = 24,
            [RangedAmmoFamily.DragonArrow] = 1116,
            [RangedAmmoFamily.IceArrow] = 25,
            [RangedAmmoFamily.CrystalBowInfinite] = 250,
            [RangedAmmoFamily.ZaryteBowInfinite] = 2962
        }.ToFrozenDictionary();

        private static readonly FrozenDictionary<RangedAmmoFamily, int> _arrowGraphics = new Dictionary<RangedAmmoFamily, int>
        {
            [RangedAmmoFamily.BronzeArrow] = 10,
            [RangedAmmoFamily.IronArrow] = 9,
            [RangedAmmoFamily.SteelArrow] = 11,
            [RangedAmmoFamily.MithrilArrow] = 12,
            [RangedAmmoFamily.AdamantineArrow] = 13,
            [RangedAmmoFamily.RuneArrow] = 15,
            [RangedAmmoFamily.IceArrow] = 16,
            [RangedAmmoFamily.DragonArrow] = 1115,
            [RangedAmmoFamily.CrystalBowInfinite] = 249,
            [RangedAmmoFamily.ZaryteBowInfinite] = 1066
        }.ToFrozenDictionary();

        /// <summary>
        ///     Gets the arrow pull back graphic.
        /// </summary>
        public static int GetArrowPullBackGraphic(RangedAmmoFamily arrow) =>
            arrow.IsFireArrow ? 26 : _pullBackGraphics.GetValueOrDefault(arrow, -1);

        /// <summary>
        ///     Gets the arrow graphic.
        /// </summary>
        public static int GetArrowGraphic(RangedAmmoFamily arrow) =>
            arrow.IsFireArrow ? 17 : _arrowGraphics.GetValueOrDefault(arrow, -1);

        /// <summary>
        ///     Gets the character's effective arrow family, preferring self-ammunition bows.
        /// </summary>
        public static RangedAmmoFamily GetArrowFamily(ICharacter character)
        {
            var weapon = character.Equipment[EquipmentSlot.Weapon];
            if (weapon?.EquipmentDefinition.RangedWeaponCompatibility?.SelfAmmoFamily is { } selfAmmoFamily)
            {
                return selfAmmoFamily;
            }

            var ammo = character.Equipment[EquipmentSlot.Arrow];
            return ammo?.EquipmentDefinition.RangedAmmoDefinition is { } arrowDefinition && arrowDefinition.Kind == RangedAmmoKind.Arrow
                ? arrowDefinition.Family
                : RangedAmmoFamily.None;
        }

        /// <summary>
        ///     Happens when arrows are equipped for this character.
        /// </summary>
        public override void OnEquipped(IItem item, ICharacter character)
        {
            if (item.EquipmentDefinition.RangedAmmoDefinition?.Family == RangedAmmoFamily.DragonArrow)
            {
                character.AddState(new DragonArrowsEquippedState());
            }

            character.AddState(new ArrowsEquippedState());
        }

        /// <summary>
        ///     Happens when arrows are unequipped for this character.
        /// </summary>
        public override void OnUnequipped(IItem item, ICharacter character)
        {
            if (item.EquipmentDefinition.RangedAmmoDefinition?.Family == RangedAmmoFamily.DragonArrow)
            {
                character.RemoveState<DragonArrowsEquippedState>();
            }

            character.RemoveState<ArrowsEquippedState>();
        }
    }
}
