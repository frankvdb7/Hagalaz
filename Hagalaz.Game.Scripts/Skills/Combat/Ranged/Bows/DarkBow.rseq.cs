using System;
using Hagalaz.Game.Abstractions.Builders.Projectile;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Combat;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Utilities;
using Hagalaz.Game.Abstractions.Features.States.Effects;

namespace Hagalaz.Game.Scripts.Skills.Combat.Ranged.Bows
{
    /// <summary>
    ///     Contains dark bow script.
    /// </summary>
    [EquipmentScriptMetaData([11235, 13405, 15701, 15702, 15703, 15704])]
    public class DarkBow : StandardBow
    {
        public DarkBow(IProjectileBuilder projectileBuilder) : base(projectileBuilder) { }

        /// <summary>
        ///     Gets the dark bow pull back.
        /// </summary>
        /// <param name="arrow">The arrow.</param>
        /// <returns></returns>
        private static int GetDarkBowPullBackGraphic(RangedAmmoFamily arrow) => arrow switch
        {
            RangedAmmoFamily.DragonArrow => 1111,
            RangedAmmoFamily.RuneArrow => 1109,
            RangedAmmoFamily.AdamantineArrow => 1108,
            RangedAmmoFamily.MithrilArrow => 1107,
            RangedAmmoFamily.SteelArrow => 1106,
            RangedAmmoFamily.IronArrow => 1105,
            RangedAmmoFamily.BronzeArrow => 1104,
            RangedAmmoFamily.FireBronzeArrow
                or RangedAmmoFamily.FireIronArrow
                or RangedAmmoFamily.FireSteelArrow
                or RangedAmmoFamily.FireMithrilArrow
                or RangedAmmoFamily.FireAdamantineArrow
                or RangedAmmoFamily.FireRuneArrow
                or RangedAmmoFamily.FireDragonArrow => 1113,
            RangedAmmoFamily.IceArrow => 1110,
            _ => -1
        };

        /// <summary>
        ///     Performs the standard attack.
        /// </summary>
        /// <param name="item">Weapon item instance.</param>
        /// <param name="attacker">The attacker.</param>
        /// <param name="victim">The victim.</param>
        public override void PerformStandardAttack(IItem item, ICharacter attacker, ICreature victim)
        {
            var ammo = attacker.Equipment[EquipmentSlot.Arrow];
            if (!Ammo.HasSuitableBowAmmo(attacker, 2) || ammo == null)
            {
                attacker.Combat.CancelTarget();
                return;
            }

            var combat = (ICharacterCombat)attacker.Combat;

            item.EquipmentScript.RenderAttack(item, attacker, false); // might throw NotImplementedException 
            var arrow = Arrows.GetArrowFamily(attacker);
            attacker.QueueGraphic(Graphic.Create(GetDarkBowPullBackGraphic(arrow), 0, 100)); // draw back graphics


            var duration = Math.Max(10, (int)Location.GetDistance(attacker.Location.X, attacker.Location.Y, victim.Location.X, victim.Location.Y) * 5);
            const int delay = 41;

            // projectile 1
            ProjectileBuilder.Create()
                .WithGraphicId(Arrows.GetArrowGraphic(arrow))
                .FromCreature(attacker)
                .ToCreature(victim)
                .WithDuration(duration)
                .WithDelay(delay)
                .WithFromHeight(38)
                .WithToHeight(36)
                .WithAngle(11)
                .WithSlope(5)
                .Send();

            // projectile 2
            ProjectileBuilder.Create()
                .WithGraphicId(Arrows.GetArrowGraphic(arrow))
                .FromCreature(attacker)
                .ToCreature(victim)
                .WithDuration((int)(duration * 1.65))
                .WithDelay(delay)
                .WithFromHeight(38)
                .WithToHeight(36)
                .WithAngle(11)
                .WithSlope(5)
                .Send();

            var maxDamage = combat.GetRangedMaxHit(victim, false);
            var damage1 = combat.GetRangedDamage(victim, false);
            var damage2 = combat.GetRangedDamage(victim, false);
            attacker.Combat.PerformAttack(new AttackParams()
            {
                Target = victim.Handle,
                DamageType = DamageType.FullRange,
                Damage = damage1,
                MaxDamage = maxDamage,
                Delay = duration + delay
            });
            Ammo.RemoveAmmo(attacker, ammo, victim.Location.Clone(), CreatureHelper.CalculateTicksForClientTicks(duration + delay));

            attacker.Combat.PerformAttack(new AttackParams()
            {
                Target = victim.Handle,
                DamageType = DamageType.FullRange,
                Damage = damage2,
                MaxDamage = maxDamage,
                Delay = duration * 2 + delay
            });
            Ammo.RemoveAmmo(attacker, ammo, victim.Location.Clone(), CreatureHelper.CalculateTicksForClientTicks(duration * 2 + delay));
        }

        /// <summary>
        ///     Perform's special attack to victim.
        /// </summary>
        /// <param name="item">Weapon item instance.</param>
        /// <param name="attacker">Attacker character.</param>
        /// <param name="victim">Victim creature.</param>
        public override void PerformSpecialAttack(IItem item, ICharacter attacker, ICreature victim)
        {
            var ammo = attacker.Equipment[EquipmentSlot.Arrow];
            if (!Ammo.HasSuitableBowAmmo(attacker, 2) || ammo == null)
            {
                attacker.Combat.CancelTarget();
                return;
            }

            RenderAttack(item, attacker, true);

            var duration = Math.Max(10, (int)Location.GetDistance(attacker.Location.X, attacker.Location.Y, victim.Location.X, victim.Location.Y) * 5);
            const int delay = 41;

            var arrow = Arrows.GetArrowFamily(attacker);

            ProjectileBuilder.Create()
                .WithGraphicId(arrow == RangedAmmoFamily.DragonArrow ? 1099 : Arrows.GetArrowGraphic(arrow))
                .FromCreature(attacker)
                .ToCreature(victim)
                .WithDuration(duration)
                .WithDelay(delay)
                .WithFromHeight(38)
                .WithToHeight(36)
                .WithSlope(5)
                .WithAngle(11)
                .Send();

            ProjectileBuilder.Create()
                .WithGraphicId(arrow == RangedAmmoFamily.DragonArrow ? 1099 : Arrows.GetArrowGraphic(arrow))
                .FromCreature(attacker)
                .ToCreature(victim)
                .WithDuration((int)(duration * 1.5))
                .WithDelay(delay)
                .WithFromHeight(38)
                .WithToHeight(36)
                .WithSlope(5)
                .WithAngle(11)
                .Send();

            var combat = (ICharacterCombat)attacker.Combat;
            var damage1 = combat.GetRangedDamage(victim, true);
            var damage2 = combat.GetRangedDamage(victim, true);
            var maxDamage = combat.GetRangedMaxHit(victim, false);
            if (maxDamage > 480)
            {
                maxDamage = 480;
            }

            if (arrow == RangedAmmoFamily.DragonArrow)
            {
                if (damage1 < 80)
                {
                    damage1 = 80;
                }

                if (damage2 < 80)
                {
                    damage2 = 80;
                }
            }
            else
            {
                if (damage1 < 50)
                {
                    damage1 = 50;
                }

                if (damage2 < 50)
                {
                    damage2 = 50;
                }
            }

            attacker.Combat.PerformAttack(new AttackParams
            {
                Target = victim.Handle,
                Damage = damage1,
                DamageType = DamageType.FullRange,
                Delay = duration + delay,
                MaxDamage = maxDamage
            });
            Ammo.RemoveAmmo(attacker, ammo, victim.Location.Clone(), CreatureHelper.CalculateTicksForClientTicks(duration + delay));

            attacker.Combat.PerformAttack(new AttackParams()
            {
                Target = victim.Handle,
                Damage = damage2,
                DamageType = DamageType.FullRange,
                Delay = duration * 2 + delay,
                MaxDamage = maxDamage
            });
            Ammo.RemoveAmmo(attacker, ammo, victim.Location.Clone(), CreatureHelper.CalculateTicksForClientTicks(duration * 2 + delay));
        }

        /// <summary>
        ///     Render's this weapon attack.
        /// </summary>
        public override void RenderAttack(IItem item, ICharacter animator, bool specialAttack)
        {
            if (specialAttack)
            {
                animator.QueueAnimation(Animation.Create(426));
                animator.QueueGraphic(Graphic.Create(GetDarkBowPullBackGraphic(Arrows.GetArrowFamily(animator)), 0, 100));
            }
            else
            {
                base.RenderAttack(item, animator, specialAttack);
            }
        }

        /// <summary>
        ///     Get's required special energy amount.
        /// </summary>
        /// <returns></returns>
        public override int GetRequiredSpecialEnergyAmount(IItem item, ICharacter attacker) => 650;

        /// <summary>
        ///     Happens when this item is equipped.
        /// </summary>
        public override void OnEquipped(IItem item, ICharacter character)
        {
            base.OnEquipped(item, character);
            character.AddState(new DarkBowEquippedState());
        }

        /// <summary>
        ///     Happens when this item is unequipped.
        /// </summary>
        public override void OnUnequipped(IItem item, ICharacter character)
        {
            base.OnUnequipped(item, character);
            character.RemoveState<DarkBowEquippedState>();
        }
    }
}