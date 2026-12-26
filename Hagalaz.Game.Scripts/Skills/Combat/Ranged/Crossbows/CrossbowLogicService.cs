using System;
using Hagalaz.Game.Abstractions.Builders.Projectile;
using Hagalaz.Game.Abstractions.Logic.Random;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Combat;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Common;
using Hagalaz.Game.Utilities;
using Hagalaz.Game.Abstractions.Features.States.Effects;

namespace Hagalaz.Game.Scripts.Skills.Combat.Ranged.Crossbows
{
    /// <summary>
    ///     Class for crossbow related methods.
    /// </summary>
    public class CrossbowLogicService : ICrossbowLogicService
    {
        private readonly IProjectileBuilder _projectileBuilder;
        private readonly IRandomProvider _randomProvider;

        public CrossbowLogicService(IProjectileBuilder projectileBuilder, IRandomProvider randomProvider)
        {
            _projectileBuilder = projectileBuilder;
            _randomProvider = randomProvider;
        }

        /// <summary>
        ///     Check's if character has suitable crossbow ammo.
        ///     In some cases of false it sends messages such as "There's no ammo left in your quiver."
        /// </summary>
        /// <returns></returns>
        private static bool HasSuitableCrossbowAmmo(ICharacter character, int amount = 1)
        {
            var ammo = character.Equipment[EquipmentSlot.Arrow];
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
            if (compatibility is null || compatibility.WeaponKind != RangedWeaponKind.Crossbow)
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

        /// <summary>
        ///     Perform's crossbow attack.
        /// </summary>
        public void PerformCrossbowAttack(IItem item, ICharacter attacker, ICreature victim)
        {
            var ammo = attacker.Equipment[EquipmentSlot.Arrow];
            if (!HasSuitableCrossbowAmmo(attacker) || ammo == null)
            {
                attacker.Combat.CancelTarget();
                return;
            }

            var combat = (ICharacterCombat)attacker.Combat;

            item.EquipmentScript.RenderAttack(item, attacker, false); // might throw NotImplementedException 


            var delay = Math.Max(10, (int)Location.GetDistance(attacker.Location.X, attacker.Location.Y, victim.Location.X, victim.Location.Y) * 5);

            _projectileBuilder.Create()
                .WithGraphicId(27)
                .FromCreature(attacker)
                .ToCreature(victim)
                .WithDuration(delay)
                .WithDelay(41)
                .WithFromHeight(38)
                .WithToHeight(36)
                .WithSlope(5)
                .WithAngle(11)
                .Send();

            var spec = ShouldPerformSpecial(ammo);

            var damage = combat.GetRangedDamage(victim, spec);
            var maxDamage = combat.GetRangedMaxHit(victim, spec);
            var attackResult = attacker.Combat.PerformAttack(new AttackParams
            {
                Target = victim.Handle,
                DamageType = DamageType.FullRange,
                Damage = damage,
                MaxDamage = maxDamage,
                Delay = delay
            });

            if (spec)
            {
                attackResult.RegisterResultHandler(result => { PerformSpecial(attacker, victim, ammo, result.Damage.Count); });
            }

            Ammo.RemoveAmmo(attacker, ammo, victim.Location.Clone(), CreatureHelper.CalculateTicksForClientTicks(delay + 41));
        }

        /// <summary>
        ///     Decides whether character should perform bolt special attack.
        /// </summary>
        /// <param name="ammo">Bolt item in character's equipment.</param>
        /// <returns></returns>
        private bool ShouldPerformSpecial(IItem ammo)
        {
            var activationChance = ammo.EquipmentDefinition.RangedAmmoDefinition?.ActivationChance;
            if (!activationChance.HasValue || activationChance.Value <= 0.0)
            {
                return false;
            }

            return _randomProvider.NextDouble() <= activationChance.Value;
        }

        /// <summary>
        ///     Perform's bolt special attack if character is lucky.
        ///     Returns true if performed special attack.
        /// </summary>
        /// <param name="attacker">Character which is performing attack.</param>
        /// <param name="victim">Victim of the attack.</param>
        /// <param name="bolt">Bolt item in character's inventory.</param>
        /// <param name="predictedDamage">The predicted damage.</param>
        /// <returns></returns>
        private bool PerformSpecial(ICharacter attacker, ICreature victim, IItem bolt, int predictedDamage)
        {
            if (predictedDamage == -1)
            {
                return false;
            }

            var itemID = bolt.Id;

            switch (itemID)
            {
                // opal
                case 9236:
                    victim.QueueGraphic(Graphic.Create(749, 0, 1));
                    return true;
                // jade TODO
                case 9237: return false;
                // pearl
                case 9238:
                    victim.QueueGraphic(Graphic.Create(750, 0, 1));
                    return true;
                // topaz
                case 9239 when victim is not ICharacter: return false;
                case 9239:
                    {
                        var v = (ICharacter)victim;
                        var maxLow = v.Statistics.LevelForExperience(StatisticsConstants.Magic) - RandomStatic.Generator.Next(1, 6);
                        if (maxLow < 0)
                        {
                            maxLow = 0;
                        }

                        if (v.Statistics.GetSkillLevel(StatisticsConstants.Magic) <= maxLow)
                        {
                            return false;
                        }

                        if (v.Statistics.DamageSkill(StatisticsConstants.Magic, (byte)(v.Statistics.GetSkillLevel(StatisticsConstants.Magic) - maxLow)) > 0)
                        {
                            victim.QueueGraphic(Graphic.Create(757, 0, 1));
                            return true;
                        }

                        return false;
                    }
                // sapphire
                case 9240 when victim is not ICharacter: return false;
                case 9240:
                    {
                        var v = (ICharacter)victim;
                        var amount = (int)(v.Statistics.GetMaximumPrayerPoints() * (RandomStatic.Generator.Next(10, 18) / 100.0));
                        if (amount <= 0)
                        {
                            return false;
                        }

                        var drained = v.Statistics.DrainPrayerPoints(amount);
                        if (drained <= 0)
                        {
                            return false;
                        }

                        attacker.Statistics.HealPrayerPoints(drained);
                        victim.QueueGraphic(Graphic.Create(751, 0, 1));
                        return true;
                    }
                // emerald
                case 9241 when !victim.Poison(58): return false;
                case 9241:
                    victim.QueueGraphic(Graphic.Create(752, 0, 2));
                    return true;
                // ruby
                case 9242:
                    {
                        var hp = (int)(attacker.Statistics.LifePoints * 0.10);
                        if (hp >= attacker.Statistics.LifePoints || hp < 1)
                        {
                            return false;
                        }

                        int targetHitpoints;
                        if (victim is ICharacter character)
                        {
                            targetHitpoints = character.Statistics.LifePoints;
                        }
                        else
                        {
                            targetHitpoints = ((INpc)victim).Statistics.LifePoints;
                        }

                        var drainamt = (int)(targetHitpoints * 0.20);
                        if (drainamt < 1)
                        {
                            return false;
                        }

                        attacker.Statistics.DamageLifePoints(hp);
                        victim.QueueGraphic(Graphic.Create(754, 0, 1));
                        return true;
                    }
                // diamond TODO
                case 9243:
                    victim.QueueGraphic(Graphic.Create(758, 0, 1));
                    return true;
                // dragon
                case 9244 when victim.HasState<NpcTypeDragonState>() ||
                               victim.HasState<AntiDragonfirePotionState>() && victim.HasState<AntiDragonfireShieldState>() ||
                               victim.HasState<SuperAntiDragonfirePotionState>():
                    return false;
                case 9244:
                    victim.QueueGraphic(Graphic.Create(756, 0, 2));
                    return true;
                // onyx
                case 9245:
                    attacker.Statistics.HealLifePoints((int)(predictedDamage * 0.25));
                    victim.QueueGraphic(Graphic.Create(753, 0, 2));
                    return true;
                // bolt rack
                case 9740 when victim is not ICharacter || !attacker.HasState<KarilTaintState>(): return false;
                case 9740:
                    {
                        victim.QueueGraphic(Graphic.Create(401));
                        var character = (ICharacter)victim;
                        character.Statistics.DamageSkill(StatisticsConstants.Agility,
                            (byte)(character.Statistics.GetSkillLevel(StatisticsConstants.Agility) * 0.20));
                        character.SendChatMessage("You feel less agile.");
                        return true;
                    }
                default: return false;
            }
        }
    }
}