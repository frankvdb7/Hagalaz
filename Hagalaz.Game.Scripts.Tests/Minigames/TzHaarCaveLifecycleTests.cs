using Hagalaz.Game.Abstractions.Mediator;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Combat;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Model.Creatures.Npcs;
using Hagalaz.Game.Abstractions.Model.Events;
using Hagalaz.Game.Abstractions.Model.Items;
using Hagalaz.Game.Abstractions.Model.Maps;
using Hagalaz.Game.Abstractions.Model.Maps.PathFinding;
using Hagalaz.Game.Abstractions.Model.Widgets;
using Hagalaz.Game.Abstractions.Providers;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Common.Events;
using Hagalaz.Game.Common.Events.Character;
using Hagalaz.Game.Configuration;
using Hagalaz.Game.Scripts.Minigames.TzHaar;
using Hagalaz.Game.Scripts.Minigames.TzHaar.Cave;
using Hagalaz.Game.Scripts.Minigames.TzHaar.Cave.Dialogues;
using Hagalaz.Services.GameWorld.Model.Creatures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Minigames;

[TestClass]
public sealed class TzHaarCaveLifecycleTests
{
    private sealed class CaveWorld
    {
        public TzHaarCharacterFixture Player { get; }
        public TzHaarNpcSpawnTracker Spawns { get; } = new();
        public IMapRegionService Regions { get; } = Substitute.For<IMapRegionService>();
        public ITzHaarCaveService CaveService { get; } = Substitute.For<ITzHaarCaveService>();
        public IGameMessageService Messaging { get; } = Substitute.For<IGameMessageService>();
        public ICharacterContextAccessor Accessor { get; } = Substitute.For<ICharacterContextAccessor>();
        public List<ITaskItem> Tasks { get; } = [];
        public EventHappened<CreatureKillEvent>? KillHandler { get; private set; }
        public TzHaarCaveDto SavedProfile { get; private set; }

        public CaveWorld(int savedWaveId = 0, bool dimensionAvailable = true, IReadOnlyList<WaveDto>? waves = null, int dimensionId = 4)
        {
            Player = new TzHaarCharacterFixture();
            SavedProfile = new TzHaarCaveDto { CurrentWaveId = savedWaveId };

            Player.Profile.GetObject(TzHaarConstants.ProfileMinigamesTzhaarCaves, Arg.Any<TzHaarCaveDto>())
                .Returns(_ => SavedProfile);
            Player.Profile.When(p => p.SetObject(TzHaarConstants.ProfileMinigamesTzhaarCaves, Arg.Any<TzHaarCaveDto>()))
                .Do(call => SavedProfile = call.Arg<TzHaarCaveDto>()!);

            var context = Substitute.For<ICharacterContext>();
            context.Character.Returns(Player.Character);
            Accessor.Context.Returns(context);

            var pathFinderProvider = Substitute.For<IPathFinderProvider>();
            var smartPath = Substitute.For<ISmartPathFinder>();
            var reached = Substitute.For<IPath>();
            reached.Successful.Returns(true);
            reached.ReachedDestination.Returns(true);
            smartPath.Find(Arg.Any<ICreature>(), Arg.Any<ILocation>(), Arg.Any<bool>()).Returns(reached);
            pathFinderProvider.Smart.Returns(smartPath);
            Player.Services.GetService(typeof(IPathFinderProvider)).Returns(pathFinderProvider);

            Player.Character.Viewport.Returns(Substitute.For<IViewport>());
            Player.Character.Viewport.InBounds(Arg.Any<ILocation>()).Returns(true);
            Player.Character.RegisterEventHandler(Arg.Do<EventHappened<CreatureKillEvent>>(h => KillHandler = h))
                .Returns((EventHappened)(_ => false));
            Player.Character.RegisterEventHandler(Arg.Any<EventHappened<WalkAllowEvent>>())
                .Returns((EventHappened)(_ => false));
            Player.Character.RegisterEventHandler(Arg.Any<EventHappened<CreatureInterruptedEvent>>())
                .Returns((EventHappened)(_ => false));
            Player.Character.QueueTask(Arg.Do<ITaskItem>(t => Tasks.Add(t)))
                .Returns(Substitute.For<IRsTaskHandle>());

            var dimension = Substitute.For<IDimension>();
            dimension.Id.Returns(dimensionId);
            Regions.TryCreateDimension(out Arg.Any<IDimension?>()).Returns(call =>
            {
                if (!dimensionAvailable)
                {
                    call[0] = null;
                    return false;
                }

                call[0] = dimension;
                return true;
            });

            CaveService.FindAllWaves().Returns(Task.FromResult(waves ??
            [
                new WaveDto { WaveId = 1, Npcs = [new(2734, 1)] },
                new WaveDto { WaveId = 2, Npcs = [new(TzHaarConstants.TzKekId, 1)] },
                new WaveDto { WaveId = 3, Npcs = [new(TzHaarConstants.TzTokJadId, 1)] }
            ]));
        }

        public TzHaarCaveScript CreateScript() => new(Accessor, Regions, CaveService, Messaging, Spawns.Builder);

        public void RunPendingTasks()
        {
            var safety = 0;
            while (Tasks.Count > 0 && safety++ < 10)
            {
                var task = Tasks[0];
                Tasks.RemoveAt(0);
                task.Tick();
            }
        }
    }

    [TestMethod]
    public void Constructor_WhenDimensionUnavailable_SendsMessageAndTeleportsToEntrance()
    {
        var world = new CaveWorld(dimensionAvailable: false);

        _ = world.CreateScript();

        Assert.IsTrue(world.Player.ChatMessages.Any(m => m.Contains("unavailable", StringComparison.OrdinalIgnoreCase)));
        Assert.IsEmpty(world.Player.Teleports);

        world.RunPendingTasks();

        Assert.AreEqual(TzHaarConstants.CaveEntrance, world.Player.Teleports.Single());
    }

    [TestMethod]
    public void FreshRun_TeleportsToDimension_SpawnsWaveOneAfterCenterWalk()
    {
        var world = new CaveWorld(dimensionId: 6);

        _ = world.CreateScript();

        // Dimension teleport is deferred past the current tick's Movement.Reset().
        Assert.IsEmpty(world.Player.Teleports);
        Assert.IsInstanceOfType<StartDialogue>(world.Player.OpenedDialogues.Single());
        Assert.IsEmpty(world.Spawns.Spawns);

        world.RunPendingTasks();

        Assert.AreEqual(6, world.Player.Teleports[0].Dimension);
        Assert.HasCount(1, world.Spawns.Spawns);
        Assert.AreEqual(2734, world.Spawns.Spawns[0].Id);
        Assert.AreEqual(6, world.Spawns.Spawns[0].Location.Dimension);
        Assert.AreEqual(1, world.SavedProfile.CurrentWaveId);
    }

    [TestMethod]
    public void EntranceTeleport_WithRealMovement_PreservesDimensionTransferAcrossReset()
    {
        var world = new CaveWorld(dimensionId: 6);
        var host = EntranceCreature.Create(world.Player.Services, TzHaarConstants.CaveEntrance);
        var movement = new Movement(host, Substitute.For<IPathFinder>(), Substitute.For<IGameMediator>());
        var realLocation = host.Location;
        world.Player.Character.Location.Returns(_ => realLocation);
        world.Player.Character.Movement.Returns(movement);

        var areaService = Substitute.For<IAreaService>();
        var caveArea = Substitute.For<IArea>();
        caveArea.When(a => a.OnCreatureEnterArea(host)).Do(_ => world.CreateScript());
        areaService.FindAreaByLocation(Arg.Any<ILocation>()).Returns(caveArea);
        world.Player.Services.GetService(typeof(IAreaService)).Returns(areaService);

        // Tick 0: CaveEntrance teleport runs Movement.Tick(), which constructs TzHaarCaveScript mid-tick.
        movement.Teleport(Teleport.Create(Location.Create(4461, 5181, 0, 0)));
        movement.Tick();
        realLocation = host.Location;
        movement.Reset();

        Assert.AreEqual(Location.Create(4461, 5181, 0, 0), host.Location);
        Assert.HasCount(1, world.Tasks);

        // Tick 1: queued task queues the dimension teleport, then Movement.Tick() moves into dimension 6.
        var enterDimensionTask = world.Tasks[0];
        world.Tasks.RemoveAt(0);
        enterDimensionTask.Tick();
        movement.Tick();
        realLocation = host.Location;
        movement.Reset();

        Assert.AreEqual(Location.Create(4461, 5181, 0, 6), host.Location);

        // Tick 2+: center walk spawns wave 1 in dimension 6.
        world.RunPendingTasks();
        Assert.HasCount(1, world.Spawns.Spawns);
        Assert.AreEqual(6, world.Spawns.Spawns[0].Location.Dimension);
        Assert.AreEqual(1, world.SavedProfile.CurrentWaveId);
    }

    private sealed class EntranceCreature : Creature
    {
        private EntranceCreature(IServiceScope scope, ILocation initialLocation) : base(scope) => Location = initialLocation;

        public static EntranceCreature Create(IServiceProvider services, ILocation start)
        {
            var regionService = Substitute.For<IMapRegionService>();
            services.GetService(typeof(IMapRegionService)).Returns(regionService);
            services.GetService(typeof(IScopedGameMediator)).Returns(Substitute.For<IScopedGameMediator>());
            services.GetService(typeof(ICreatureTaskService)).Returns(Substitute.For<ICreatureTaskService>());
            var scope = Substitute.For<IServiceScope>();
            scope.ServiceProvider.Returns(services);
            return new EntranceCreature(scope, start);
        }

        public override int Size => 1;
        public override IPathFinder PathFinder => Substitute.For<IPathFinder>();
        public override bool CanDestroy() => true;
        public override bool CanSuspend() => true;
        public override bool Poison(short amount) => false;
        public override bool ShouldBeRenderedFor(ICharacter viewer) => false;
        public override bool ShouldBeRenderedFor(INpc viewer) => false;
        protected override IMapRegion AddToRegion() => Substitute.For<IMapRegion>();
        protected override void RemoveFromRegion(IMapRegion region) { }
        protected override void OnDestroy() { }
        protected override void OnLocationChange(ILocation? oldLocation) { }
        protected override void OnRegionChange() { }
        protected override void ContentTick() { }
        protected override void UpdatesPrepareTick() { }
        protected override void UpdateTick() { }
        protected override void ResetTick() { }
        protected override void CreatureFaced(ICreature? creature) { }
        protected override void TurnedTo(int x, int y) { }
        protected override void TextSpoken(string text) { }
        protected override void HitSplatRendered(IHitSplat splat) { }
        protected override void HitBarRendered(IHitBar bar) { }
        protected override void NonstandardMovementRendered(IForceMovement movement) { }
        protected override void GlowRendered(IGlow glow) { }
        public override void OnSpawn() { }
        public override void OnDeath() { }
        public override void OnKilledBy(ICreature killer) { }
        public override void OnTargetKilled(ICreature target) { }
        public override void Respawn() { }
        public override void Interrupt(object source) { }
        public override void MovementTypeChanged(MovementType newtype) { }
        public override void TemporaryMovementTypeEnabled(MovementType type) { }
    }

    [TestMethod]
    public void OnCreatureKill_TzKekSplitsIntoTwoTrackedNpcs_AndIgnoresUntrackedKills()
    {
        var world = new CaveWorld(savedWaveId: 2);
        _ = world.CreateScript();
        world.RunPendingTasks();

        var tzKek = world.Spawns.Spawns[0].Npc;
        var untracked = Substitute.For<INpc>();

        // Untracked kill must be ignored.
        world.KillHandler!(new CreatureKillEvent(world.Player.Character, untracked));
        Assert.HasCount(1, world.Spawns.Spawns);

        // Tz-Kek kill spawns two 2738 splits and does NOT advance to wave 3 yet.
        world.KillHandler!(new CreatureKillEvent(world.Player.Character, tzKek));
        Assert.HasCount(3, world.Spawns.Spawns);
        Assert.AreEqual(TzHaarConstants.TzKekSplitId, world.Spawns.Spawns[1].Id);
        Assert.AreEqual(TzHaarConstants.TzKekSplitId, world.Spawns.Spawns[2].Id);
        Assert.AreEqual(2, world.SavedProfile.CurrentWaveId);

        // Killing both splits advances to wave 3 (Jad).
        world.KillHandler!(new CreatureKillEvent(world.Player.Character, world.Spawns.Spawns[1].Npc));
        world.KillHandler!(new CreatureKillEvent(world.Player.Character, world.Spawns.Spawns[2].Npc));
        Assert.AreEqual(TzHaarConstants.TzTokJadId, world.Spawns.Spawns[3].Id);
        Assert.AreEqual(3, world.SavedProfile.CurrentWaveId);
    }

    [TestMethod]
    public void OnDetachThenOnDestroy_PreservesSavedWaveWithoutRewardsOrDialogues()
    {
        var world = new CaveWorld(savedWaveId: 2);
        var script = world.CreateScript();
        world.RunPendingTasks();
        Assert.HasCount(1, world.Spawns.Spawns);

        script.OnDetach();
        script.OnDestroy();

        Assert.AreEqual(2, world.SavedProfile.CurrentWaveId);
        world.Spawns.Spawns[0].Handle.Received(1).Unregister();
        Assert.IsEmpty(world.Player.BuiltItems);
        Assert.IsEmpty(world.Player.OpenedDialogues.OfType<LoseDialogue>());
        Assert.IsEmpty(world.Player.OpenedDialogues.OfType<WinDialogue>());
        Assert.IsEmpty(world.Player.OpenedDialogues.OfType<QuitDialogue>());
    }

    [TestMethod]
    public void Reentry_WithSavedFinalWave_ResumesSameWaveWithoutSkippingToVictory()
    {
        var world = new CaveWorld(savedWaveId: 3);

        _ = world.CreateScript();
        world.RunPendingTasks();

        Assert.IsTrue(world.Player.ChatMessages.Any(m => m.Contains("Resuming Fight Cave at wave 3.", StringComparison.Ordinal)));
        Assert.HasCount(1, world.Spawns.Spawns);
        Assert.AreEqual(TzHaarConstants.TzTokJadId, world.Spawns.Spawns[0].Id);
        Assert.AreEqual(3, world.SavedProfile.CurrentWaveId);
        Assert.IsInstanceOfType<JadDialogue>(world.Player.OpenedDialogues.Single());
        Assert.IsEmpty(world.Player.BuiltItems);
    }

    [TestMethod]
    public void OnDeathThenOnRemove_AbortsSpawnsBlocksPostDeathWinAndSettlesAsLose()
    {
        var world = new CaveWorld(savedWaveId: 3);
        var script = world.CreateScript();
        world.RunPendingTasks();
        var jad = world.Spawns.Spawns[0].Npc;

        script.OnDeath();
        world.Spawns.Spawns[0].Handle.Received(1).Unregister();
        Assert.AreEqual(0, world.SavedProfile.CurrentWaveId);

        // Delayed kill after player death must not grant victory.
        world.KillHandler!(new CreatureKillEvent(world.Player.Character, jad));
        script.OnRemove();

        Assert.IsInstanceOfType<LoseDialogue>(world.Player.OpenedDialogues.Last());
        Assert.IsFalse(world.Player.BuiltItems.Any(i => i.ItemId == TzHaarConstants.FireCapeItemId));
        Assert.IsTrue(world.Player.BuiltItems.Any(i => i.ItemId == TzHaarConstants.TokkulItemId));
        Assert.AreEqual(0, world.SavedProfile.CurrentWaveId);
    }

    [TestMethod]
    public void FightCavesArea_ReturnsCaveEntranceRespawnAndBlocksTeleports()
    {
        var area = new TzHaarFightCaves(Options.Create(new WorldOptions()));
        var player = new TzHaarCharacterFixture();

        Assert.AreEqual(TzHaarConstants.CaveEntrance, area.GetRespawnLocation(player.Character));
        Assert.IsFalse(area.CanDoStandardTeleport(player.Character));
        Assert.IsFalse(area.CanDoItemTeleport(player.Character, Substitute.For<IItem>()));
        Assert.HasCount(2, player.ChatMessages);
    }

    [TestMethod]
    public void Dialogues_LoseAndJadHaveExpectedTextWithoutDuplicateName()
    {
        var player = new TzHaarCharacterFixture();
        var accessor = Substitute.For<ICharacterContextAccessor>();
        var context = Substitute.For<ICharacterContext>();
        context.Character.Returns(player.Character);
        accessor.Context.Returns(context);

        var npcService = Substitute.For<INpcService>();
        var def = Substitute.For<INpcDefinition>();
        def.Name.Returns("TzHaar-Mej-Jal");
        def.DisplayName.Returns("TzHaar-Mej-Jal");
        npcService.FindNpcDefinitionById(TzHaarConstants.TzhaarMejJal).Returns(def);

        var loseWidget = Substitute.For<IWidget>();
        var lose = new LoseDialogue(accessor, npcService);
        lose.Initialize(loseWidget);
        lose.OnOpen();
        Assert.IsTrue(lose.OnDialogueContinueClick(0, 0, 0));
        loseWidget.Received(1).DrawString(13, "Well done in the cave, JalYt.<br>Please accept these Tokkuls as a reward.<br>");

        var jadWidget = Substitute.For<IWidget>();
        var jad = new JadDialogue(accessor, npcService);
        jad.Initialize(jadWidget);
        jad.OnOpen();
        Assert.IsTrue(jad.OnDialogueContinueClick(0, 0, 0));
        jadWidget.Received(1).DrawString(13, "Look out, here comes TzTok-Jad!<br>");
    }
}
