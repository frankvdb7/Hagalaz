using System.Collections.Generic;
using Hagalaz.Game.Abstractions.Builders.Npc;
using Hagalaz.Game.Abstractions.Builders.Projectile;
using Hagalaz.Game.Abstractions.Logic.Random;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Combat;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Scripts.Model.Creatures.Npcs;

namespace Hagalaz.Game.Scripts.Minigames.TzHaar.Cave.NPCs
{
    [NpcScriptMetaData([TzHaarConstants.TzTokJadId])]
    public class TzTokJad : StandardCaveNpc
    {
        public const int PrayerSwitchWindowTicks = 3;
        public const int MagicBaseDamage = 500;
        public const int HealerCount = 4;

        private readonly IProjectileBuilder _projectileBuilder;
        private readonly IRandomProvider _randomProvider;
        private readonly List<INpcHandle> _healers = [];
        private IRsTaskHandle? _pendingAttackTask;

        private enum Attack
        {
            Melee,
            Ranged,
            Magic
        }

        private Attack _attack = Attack.Ranged;
        private bool _healersSpawned;

        public TzTokJad(INpc owner, INpcBuilder npcBuilder, IProjectileBuilder projectileBuilder,
            IRandomProvider randomProvider, INpcService npcService, ISimplePathFinder pathFinder, IWidgetScriptActivator widgetScriptActivator)
            : base(owner, npcBuilder, npcService, pathFinder, widgetScriptActivator)
        {
            _projectileBuilder = projectileBuilder;
            _randomProvider = randomProvider;
        }

        public override AttackBonus GetAttackBonusType() => _attack switch
        {
            Attack.Melee => AttackBonus.Crush,
            Attack.Ranged => AttackBonus.Ranged,
            Attack.Magic => AttackBonus.Magic,
            _ => base.GetAttackBonusType()
        };

        public override AttackStyle GetAttackStyle() => _attack switch
        {
            Attack.Melee => AttackStyle.MeleeAggressive,
            Attack.Ranged => AttackStyle.RangedAccurate,
            Attack.Magic => AttackStyle.MagicNormal,
            _ => base.GetAttackStyle()
        };

        public override int GetAttackDistance() => 8;

        public override void PerformAttack(ICreature target)
        {
            _attack = SelectAttack(target);

            switch (_attack)
            {
                case Attack.Melee:
                    {
                        RenderAttack();
                        var combat = (INpcCombat)Owner.Combat;
                        Owner.Combat.PerformAttack(new AttackParams
                        {
                            Damage = combat.GetMeleeDamage(target),
                            DamageType = DamageType.StandardMelee,
                            Target = target.Handle,
                            MaxDamage = combat.GetMeleeMaxHit(target)
                        });
                        break;
                    }
                case Attack.Ranged:
                    {
                        Owner.QueueAnimation(Animation.Create(16202));
                        Owner.QueueGraphic(Graphic.Create(2994));
                        ScheduleTelegraphedAttack(target, Attack.Ranged);
                        break;
                    }
                case Attack.Magic:
                    {
                        Owner.QueueAnimation(Animation.Create(16195));
                        Owner.QueueGraphic(Graphic.Create(2995));

                        var duration = NpcAttackDelay.FromDistance(Owner, target, 40);
                        _projectileBuilder.Create()
                            .WithGraphicId(2996)
                            .FromCreature(Owner)
                            .ToCreature(target)
                            .WithDuration(duration)
                            .WithFromHeight(50)
                            .WithToHeight(35)
                            .WithDelay(50)
                            .Send();

                        ScheduleTelegraphedAttack(target, Attack.Magic);
                        break;
                    }
            }
        }

        public override void Tick()
        {
            if (_healersSpawned || Owner.Combat.IsDead || Owner.Statistics.LifePoints <= 0 || Owner.Definition.MaxLifePoints / 2 < Owner.Statistics.LifePoints)
            {
                return;
            }

            for (var i = 0; i < HealerCount; i++)
            {
                var healer = NpcBuilder.Create()
                    .WithId(TzHaarConstants.YtHurKotId)
                    .WithLocation(Owner.Location)
                    .WithScript(typeof(YtHurKot), script => ((YtHurKot)script).BindToJad(Owner))
                    .Spawn();
                _healers.Add(healer);
            }

            _healersSpawned = true;
        }

        public override void OnDeath() => CleanupEncounter();

        public override void OnDestroy() => CleanupEncounter();

        private Attack SelectAttack(ICreature target)
        {
            if (!Owner.WithinRange(target, 1))
            {
                return _randomProvider.Next(0, 2) == 0 ? Attack.Ranged : Attack.Magic;
            }

            return _randomProvider.Next(0, 3) switch
            {
                0 => Attack.Melee,
                1 => Attack.Ranged,
                _ => Attack.Magic
            };
        }

        private void ScheduleTelegraphedAttack(ICreature target, Attack attack)
        {
            _pendingAttackTask?.Cancel();
            _pendingAttackTask = Owner.QueueTask(new RsTask(() => ResolveTelegraphedAttack(target, attack), PrayerSwitchWindowTicks));
        }

        private void ResolveTelegraphedAttack(ICreature target, Attack attack)
        {
            _pendingAttackTask = null;
            if (Owner.Combat.IsDead || target.Combat.IsDead || target.Location.Dimension != Owner.Location.Dimension)
            {
                return;
            }

            _attack = attack;
            var combat = (INpcCombat)Owner.Combat;
            if (attack == Attack.Ranged)
            {
                var handle = Owner.Combat.PerformAttack(new AttackParams
                {
                    Damage = combat.GetRangeDamage(target),
                    MaxDamage = combat.GetRangeMaxHit(target),
                    DamageType = DamageType.StandardRange,
                    Delay = 0,
                    Target = target.Handle
                });
                handle.RegisterResultHandler(_ => target.QueueGraphic(Graphic.Create(3000)));
                return;
            }

            Owner.Combat.PerformAttack(new AttackParams
            {
                Damage = combat.GetMagicDamage(target, MagicBaseDamage),
                DamageType = DamageType.StandardMagic,
                Target = target.Handle,
                Delay = 0,
                MaxDamage = combat.GetMagicMaxHit(target, MagicBaseDamage)
            });
        }

        private void CleanupEncounter()
        {
            _pendingAttackTask?.Cancel();
            _pendingAttackTask = null;

            foreach (var healer in _healers)
            {
                healer.Unregister();
            }

            _healers.Clear();
        }
    }
}
