using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Services.Model;
using Hagalaz.Game.Scripts.Minigames.TzHaar;
using Hagalaz.Game.Scripts.Minigames.TzHaar.Cave;
using Hagalaz.Game.Scripts.Minigames.TzHaar.Cave.Dialogues;
using Hagalaz.Game.Scripts.Model.Widgets;
using NSubstitute;

namespace Hagalaz.Game.Scripts.Tests.Minigames;

[TestClass]
public sealed class TzHaarWaveControllerTests
{
    [TestMethod]
    public void StopWaves_BeforeFinalWave_AddsExpectedTokkulReward()
    {
        var fixture = new TzHaarCharacterFixture();
        var controller = new TzHaarWaveController(
            fixture.Character,
            Substitute.For<IGameMessageService>(),
            new TzHaarNpcSpawnTracker().Builder,
            [new WaveDto { WaveId = 63, Npcs = [] }],
            []);
        controller.CurrentWaveId = 62;

        controller.StopWaves();

        CollectionAssert.AreEqual(new[] { (TzHaarConstants.TokkulItemId, 7841) }, fixture.BuiltItems);
        Assert.IsInstanceOfType<LoseDialogue>(fixture.OpenedDialogues.Single());
    }

    [TestMethod]
    public void SpawnLocations_AreAllWithinFightCaveBoundsAndDimension()
    {
        const int dimensionId = 7;
        var spawns = TzHaarConstants.CreateSpawnLocations(dimensionId);

        Assert.HasCount(8, spawns);
        foreach (var loc in spawns)
        {
            Assert.AreEqual(dimensionId, loc.Dimension);
            Assert.AreEqual(0, loc.Z);
            Assert.IsTrue(loc.X is >= TzHaarConstants.CaveMinX and <= TzHaarConstants.CaveMaxX, $"X out of bounds: {loc.X}");
            Assert.IsTrue(loc.Y is >= TzHaarConstants.CaveMinY and <= TzHaarConstants.CaveMaxY, $"Y out of bounds: {loc.Y}");
        }
    }

    [TestMethod]
    public void WaveProgression_ReachesFinalWave_CompletesAndSettlesExactlyOnce()
    {
        var fixture = new TzHaarCharacterFixture();
        var spawns = new TzHaarNpcSpawnTracker();
        var messaging = Substitute.For<IGameMessageService>();
        var waves = new[]
        {
            new WaveDto { WaveId = 1, Npcs = [new(2734, 1)] },
            new WaveDto { WaveId = 2, Npcs = [new(2745, 1)] }
        };

        var controller = new TzHaarWaveController(fixture.Character, messaging, spawns.Builder, waves, TzHaarConstants.CreateSpawnLocations(3));

        controller.SpawnNextWave();
        Assert.AreEqual(1, controller.CurrentWaveId);
        Assert.IsTrue(controller.IsRunning);
        Assert.AreEqual(1, controller.SpawnedCount);
        fixture.Configurations.Received(1).SendStandardConfiguration(TzHaarConstants.WaveConfigId, 1);
        fixture.Widgets.Received(1).OpenWidget(TzHaarConstants.WaveWidgetId, 49, 1, Arg.Any<DefaultWidgetScript>(), false);

        // Killing wave 1 spawns wave 2 (final wave) and opens JadDialogue.
        spawns.Spawns[0].Handle.Npc.Let(npc => controller.RemoveSpawn(npc));
        Assert.AreEqual(2, controller.CurrentWaveId);
        Assert.IsTrue(controller.IsRunning);
        Assert.HasCount(1, fixture.OpenedDialogues);
        Assert.IsInstanceOfType<JadDialogue>(fixture.OpenedDialogues[0]);
        fixture.Configurations.Received(1).SendStandardConfiguration(TzHaarConstants.WaveConfigId, 2);

        // Killing Jad completes the cave and settles exactly once.
        controller.RemoveSpawn(spawns.Spawns[1].Npc);
        Assert.AreEqual(2, controller.CurrentWaveId);
        Assert.IsTrue(controller.IsCompleted);
        Assert.IsTrue(controller.IsStopped);
        Assert.IsFalse(controller.IsRunning);
        Assert.HasCount(2, fixture.OpenedDialogues);
        Assert.IsInstanceOfType<WinDialogue>(fixture.OpenedDialogues[1]);
        CollectionAssert.AreEqual(
            new[] { (TzHaarConstants.FireCapeItemId, 1), (TzHaarConstants.TokkulItemId, TzHaarConstants.CalculateTokkulReward(2)) },
            fixture.BuiltItems);
        messaging.Received(1).MessageAsync("JalYt has just completed the Fight Caves!", GameMessageType.WorldSpecific, "JalYt");

        // A second StopWaves() must not duplicate rewards, dialogue, teleport, or broadcast.
        controller.StopWaves();
        Assert.HasCount(2, fixture.BuiltItems);
        Assert.HasCount(2, fixture.OpenedDialogues);
        Assert.HasCount(1, fixture.Teleports);
        messaging.Received(1).MessageAsync(Arg.Any<string>(), Arg.Any<GameMessageType>(), Arg.Any<string?>());
    }

    [TestMethod]
    public void StopWaves_WhenInventoryFull_DropsRewardsAtCaveEntranceInDimensionZero()
    {
        var fixture = new TzHaarCharacterFixture(addItemSucceeds: false, location: Location.Create(4446, 5152, 0, 5));
        var spawns = new TzHaarNpcSpawnTracker();
        var waves = new[]
        {
            new WaveDto { WaveId = 1, Npcs = [new(2734, 1)] },
            new WaveDto { WaveId = 2, Npcs = [new(2745, 1)] }
        };
        var controller = new TzHaarWaveController(fixture.Character, Substitute.For<IGameMessageService>(), spawns.Builder, waves, TzHaarConstants.CreateSpawnLocations(5));

        controller.SpawnNextWave();
        controller.RemoveSpawn(spawns.Spawns[0].Npc);
        controller.RemoveSpawn(spawns.Spawns[1].Npc);

        Assert.HasCount(2, fixture.GroundItemLocations);
        Assert.IsTrue(fixture.GroundItemLocations.All(loc => loc.Equals(TzHaarConstants.CaveEntrance)));
        Assert.IsTrue(fixture.ChatMessages.Any(msg => msg.Contains("inventory is full", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void StopWaves_OnFinalWaveWithoutCompletion_DoesNotGrantFireCape()
    {
        var fixture = new TzHaarCharacterFixture();
        var spawns = new TzHaarNpcSpawnTracker();
        var waves = new[] { new WaveDto { WaveId = 63, Npcs = [new(2745, 1)] } };
        var controller = new TzHaarWaveController(fixture.Character, Substitute.For<IGameMessageService>(), spawns.Builder, waves, TzHaarConstants.CreateSpawnLocations(2));
        controller.CurrentWaveId = 63;

        controller.StopWaves();

        Assert.IsFalse(controller.IsCompleted);
        Assert.IsInstanceOfType<LoseDialogue>(fixture.OpenedDialogues.Single());
        CollectionAssert.AreEqual(new[] { (TzHaarConstants.TokkulItemId, TzHaarConstants.CalculateTokkulReward(63)) }, fixture.BuiltItems);
    }

    [TestMethod]
    public void StopWaves_OnWaveOneOrLess_OpensQuitDialogueWithNoRewards()
    {
        var fixture = new TzHaarCharacterFixture();
        var controller = new TzHaarWaveController(
            fixture.Character,
            Substitute.For<IGameMessageService>(),
            new TzHaarNpcSpawnTracker().Builder,
            [new WaveDto { WaveId = 1, Npcs = [new(2734, 1)] }],
            TzHaarConstants.CreateSpawnLocations(2));
        controller.CurrentWaveId = 1;

        controller.StopWaves();

        Assert.IsInstanceOfType<QuitDialogue>(fixture.OpenedDialogues.Single());
        Assert.IsEmpty(fixture.BuiltItems);
    }

    [TestMethod]
    public void Constructor_RejectsEmptyOrDuplicateWaveDefinitions()
    {
        var fixture = new TzHaarCharacterFixture();
        var builder = new TzHaarNpcSpawnTracker().Builder;
        var messaging = Substitute.For<IGameMessageService>();

        Assert.ThrowsExactly<ArgumentException>(() => new TzHaarWaveController(fixture.Character, messaging, builder, [], []));
        Assert.ThrowsExactly<ArgumentException>(() => new TzHaarWaveController(
            fixture.Character,
            messaging,
            builder,
            [new WaveDto { WaveId = 1, Npcs = [new(2734, 1)] }, new WaveDto { WaveId = 1, Npcs = [new(2735, 1)] }],
            []));
    }
}

internal static class TestExtensions
{
    public static void Let<T>(this T value, Action<T> action) => action(value);
}
