using Hagalaz.Game.Abstractions.Builders.Npc;
using Hagalaz.Game.Abstractions.Builders.Projectile;
using Hagalaz.Game.Abstractions.Factories;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Combat;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Model.Maps.PathFinding;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Scripts.Minigames.TzHaar;
using Hagalaz.Game.Scripts.Minigames.TzHaar.Cave.NPCs;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Minigames;

[TestClass]
public sealed class TzTokJadTests
{
    private sealed class FixedRollJad : TzTokJad
    {
        public int NextRoll { get; set; }

        public FixedRollJad(INpc owner, INpcBuilder npcBuilder, IProjectileBuilder projectileBuilder,
            INpcService npcService, ISimplePathFinder pathFinder, IWidgetScriptActivator widgetScriptActivator)
            : base(owner, npcBuilder, projectileBuilder, npcService, pathFinder, widgetScriptActivator)
        {
        }

        protected override int RollAttackIndex(int optionCount) => NextRoll % optionCount;
    }

    private sealed class JadFixture
    {
        public INpc Owner { get; } = Substitute.For<INpc>();
        public ICreatureCombat Combat { get; } = Substitute.For<ICreatureCombat, INpcCombat>();
        private INpcCombat NpcCombat => (INpcCombat)Combat;
        public INpcStatistics Stats { get; } = Substitute.For<INpcStatistics>();
        public INpcDefinition Definition { get; } = Substitute.For<INpcDefinition>();
        public ICreature Target { get; } = Substitute.For<ICreature>();
        public ICreatureCombat TargetCombat { get; } = Substitute.For<ICreatureCombat>();
        public TzHaarNpcSpawnTracker Spawns { get; } = new();
        public List<ITaskItem> Tasks { get; } = [];
        public List<IRsTaskHandle> Handles { get; } = [];
        public List<AttackParams> Attacks { get; } = [];
        public FixedRollJad Script { get; }

        public JadFixture(bool withinMelee = false, int maxHp = 2500, int currentHp = 2500)
        {
            Owner.Location.Returns(Location.Create(4446, 5152, 0, 2));
            Owner.Combat.Returns(Combat);
            Owner.Statistics.Returns(Stats);
            Owner.Definition.Returns(Definition);
            Definition.MaxLifePoints.Returns(maxHp);
            Stats.LifePoints.Returns(currentHp);
            Owner.WithinRange(Target, 1).Returns(withinMelee);

            Target.Location.Returns(Location.Create(4446, withinMelee ? 5153 : 5158, 0, 2));
            Target.Combat.Returns(TargetCombat);

            NpcCombat.GetRangeDamage(Target).Returns(300);
            NpcCombat.GetRangeMaxHit(Target).Returns(970);
            NpcCombat.GetMagicDamage(Target, TzTokJad.MagicBaseDamage).Returns(250);
            NpcCombat.GetMagicMaxHit(Target, TzTokJad.MagicBaseDamage).Returns(950);
            Combat.PerformAttack(Arg.Do<AttackParams>(p => Attacks.Add(p)))
                .Returns(Substitute.For<IRsTaskHandle<AttackResult>>());

            Owner.QueueTask(Arg.Do<ITaskItem>(t => Tasks.Add(t))).Returns(_ =>
            {
                var h = Substitute.For<IRsTaskHandle>();
                Handles.Add(h);
                return h;
            });

            var projBuilder = Substitute.For<IProjectileBuilder>();
            var projId = Substitute.For<IProjectileId>();
            var projFrom = Substitute.For<IProjectileFrom>();
            var projTo = Substitute.For<IProjectileTo>();
            var projDuration = Substitute.For<IProjectileDuration>();
            var projOptional = Substitute.For<IProjectileOptional>();
            projBuilder.Create().Returns(projId);
            projId.WithGraphicId(Arg.Any<int>()).Returns(projFrom);
            projFrom.FromCreature(Arg.Any<ICreature>()).Returns(projTo);
            projTo.ToCreature(Arg.Any<ICreature>()).Returns(projDuration);
            projDuration.WithDuration(Arg.Any<int>()).Returns(projOptional);
            projOptional.WithFromHeight(Arg.Any<int>()).Returns(projOptional);
            projOptional.WithToHeight(Arg.Any<int>()).Returns(projOptional);
            projOptional.WithDelay(Arg.Any<int>()).Returns(projOptional);

            Script = new FixedRollJad(
                Owner,
                Spawns.Builder,
                projBuilder,
                Substitute.For<INpcService>(),
                Substitute.For<ISimplePathFinder>(),
                Substitute.For<IWidgetScriptActivator>());
        }

        public void TickAll(int ticks)
        {
            for (var i = 0; i < ticks; i++)
            {
                foreach (var task in Tasks.ToArray())
                {
                    task.Tick();
                }
            }
        }
    }

    [TestMethod]
    public void PerformAttack_OutOfRange_TelegraphsRangedAndMagicWithDelay_AndUsesMagicMaxHit()
    {
        var fixture = new JadFixture(withinMelee: false);

        // Roll 0 out of range => Ranged (never Melee).
        fixture.Script.NextRoll = 0;
        fixture.Script.PerformAttack(fixture.Target);
        Assert.IsEmpty(fixture.Attacks);

        fixture.TickAll(TzTokJad.PrayerSwitchWindowTicks - 1);
        Assert.IsEmpty(fixture.Attacks);
        fixture.TickAll(1);
        Assert.HasCount(1, fixture.Attacks);
        Assert.AreEqual(DamageType.StandardRange, fixture.Attacks[0].DamageType);

        // Roll 1 out of range => Magic, using GetMagicMaxHit (950) instead of GetMagicDamage (250).
        fixture.Tasks.Clear();
        fixture.Script.NextRoll = 1;
        fixture.Script.PerformAttack(fixture.Target);
        Assert.HasCount(1, fixture.Attacks);

        fixture.TickAll(TzTokJad.PrayerSwitchWindowTicks);
        Assert.HasCount(2, fixture.Attacks);
        Assert.AreEqual(DamageType.StandardMagic, fixture.Attacks[1].DamageType);
        Assert.AreEqual(250, fixture.Attacks[1].Damage);
        Assert.AreEqual(950, fixture.Attacks[1].MaxDamage);
    }

    [TestMethod]
    public void Tick_SpawnsFourHealersOnceAtHalfHealth_AndDeathCancelsPendingAttackAndUnregistersHealers()
    {
        var fixture = new JadFixture(maxHp: 2500, currentHp: 1250);

        fixture.Script.Tick();
        fixture.Script.Tick();

        Assert.HasCount(TzTokJad.HealerCount, fixture.Spawns.Spawns);
        Assert.IsTrue(fixture.Spawns.Spawns.All(s => s.Id == TzHaarConstants.YtHurKotId));

        fixture.Script.NextRoll = 0;
        fixture.Script.PerformAttack(fixture.Target);
        fixture.Script.OnDeath();

        fixture.Handles[0].Received(1).Cancel();
        foreach (var spawn in fixture.Spawns.Spawns)
        {
            spawn.Handle.Received(1).Unregister();
        }
    }

    [TestMethod]
    public void YtHurKot_HealsLivingJadOutOfCombat_AndUnregistersWhenJadIsDead()
    {
        var healerNpc = Substitute.For<INpc>();
        var healerCombat = Substitute.For<ICreatureCombat>();
        var jad = Substitute.For<INpc>();
        var jadCombat = Substitute.For<ICreatureCombat>();
        var jadStats = Substitute.For<INpcStatistics>();
        var jadDef = Substitute.For<INpcDefinition>();
        var npcService = Substitute.For<INpcService>();
        var regions = Substitute.For<IMapRegionService>();
        regions.FindRegionsByDimension(Arg.Any<int>()).Returns([]);

        healerNpc.Location.Returns(Location.Create(4446, 5152, 0, 2));
        healerNpc.Combat.Returns(healerCombat);
        healerNpc.WithinRange(jad, 1).Returns(true);
        healerCombat.IsInCombat().Returns(false);

        jad.Location.Returns(Location.Create(4447, 5152, 0, 2));
        jad.Combat.Returns(jadCombat);
        jad.Statistics.Returns(jadStats);
        jad.Definition.Returns(jadDef);
        jadDef.MaxLifePoints.Returns(2500);
        jadStats.LifePoints.Returns(1000);
        jadCombat.IsDead.Returns(false);

        var script = new YtHurKot(healerNpc, npcService, regions, Substitute.For<ISimplePathFinder>(), Substitute.For<IWidgetScriptActivator>());
        script.BindToJad(jad);
        Assert.IsFalse(script.CanRespawn());

        // Not in combat -> heals on 6th tick (_healTick >= 5).
        for (var i = 0; i < 6; i++)
        {
            script.Tick();
        }
        jadStats.Received(1).HealLifePoints(Arg.Any<int>());

        // In combat -> does not heal.
        jadStats.ClearReceivedCalls();
        healerCombat.IsInCombat().Returns(true);
        for (var i = 0; i < 6; i++)
        {
            script.Tick();
        }
        jadStats.DidNotReceive().HealLifePoints(Arg.Any<int>());

        // Jad dies -> healer queues UnregisterAsync (never RegisterAsync).
        Func<CancellationToken, Task>? queued = null;
        healerNpc.When(n => n.QueueTask(Arg.Any<Func<CancellationToken, Task>>()))
            .Do(call => queued = call.Arg<Func<CancellationToken, Task>>());
        jadCombat.IsDead.Returns(true);
        script.Tick();
        Assert.IsNotNull(queued);
        queued!(CancellationToken.None).GetAwaiter().GetResult();
        npcService.Received(1).UnregisterAsync(healerNpc);
        npcService.DidNotReceive().RegisterAsync(Arg.Any<INpc>());
    }

    [TestMethod]
    public void TzKek_ReflectsOnlyOnLivingMeleeAttack()
    {
        var npc = Substitute.For<INpc>();
        var combat = Substitute.For<ICreatureCombat>();
        npc.Combat.Returns(combat);
        combat.IsDead.Returns(false);

        var attacker = Substitute.For<ICreature>();
        var script = new TzKek(npc, new TzHaarNpcSpawnTracker().Builder, Substitute.For<INpcService>(), Substitute.For<ISimplePathFinder>(), Substitute.For<IWidgetScriptActivator>());

        script.OnAttack(attacker, DamageType.StandardRange, 50);
        combat.DidNotReceive().PerformAttack(Arg.Any<AttackParams>());

        script.OnAttack(attacker, DamageType.StandardMelee, 50);
        combat.Received(1).PerformAttack(Arg.Is<AttackParams>(p => p != null && p.DamageType == DamageType.Reflected && p.Damage == 10));

        combat.ClearReceivedCalls();
        combat.IsDead.Returns(true);
        script.OnAttack(attacker, DamageType.StandardMelee, 50);
        combat.DidNotReceive().PerformAttack(Arg.Any<AttackParams>());
    }
}
