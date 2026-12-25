using System.Collections.Concurrent;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Services.GameWorld.Model.Maps.Regions;
using Hagalaz.Services.GameWorld.Model.Maps.Regions.Updates;
using Hagalaz.Services.GameWorld.Store;
using NSubstitute;
using Raido.Common.Protocol;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class MapRegionPartTests
{
    [TestMethod]
    public void QueueUpdate_RejectsNull()
    {
        var part = CreatePart();

        Assert.ThrowsExactly<ArgumentNullException>(() => part.QueueUpdate(null!));
    }

    [TestMethod]
    public void SendUpdates_UsesOnlyThePreparedBuffer()
    {
        var part = CreatePart();
        var (character, calls) = CreateCharacter();
        var update = CreateUpdate(0);

        part.QueueUpdate(update);
        part.SendUpdates(character);
        Assert.AreEqual(0, CountCalls(calls, update.Location));

        part.PrepareUpdatesForTick();
        part.SendUpdates(character);
        Assert.AreEqual(1, CountCalls(calls, update.Location));

        part.CompleteUpdateTick();
        part.SendUpdates(character);
        Assert.AreEqual(1, CountCalls(calls, update.Location));
    }

    [TestMethod]
    public void UpdatesQueuedAfterPrepare_AreDeferredUntilTheNextTick()
    {
        var part = CreatePart();
        var (character, calls) = CreateCharacter();
        var currentTick = CreateUpdate(1);
        var nextTick = CreateUpdate(2);

        part.QueueUpdate(currentTick);
        part.PrepareUpdatesForTick();
        part.QueueUpdate(nextTick);
        part.SendUpdates(character);

        Assert.AreEqual(1, CountCalls(calls, currentTick.Location));
        Assert.AreEqual(0, CountCalls(calls, nextTick.Location));

        part.CompleteUpdateTick();
        part.PrepareUpdatesForTick();
        part.SendUpdates(character);

        Assert.AreEqual(1, CountCalls(calls, nextTick.Location));
    }

    [TestMethod]
    public void APreparedBuffer_IsSentToEveryCharacterBeforeCompletion()
    {
        var part = CreatePart();
        var (firstCharacter, firstCalls) = CreateCharacter();
        var (secondCharacter, secondCalls) = CreateCharacter();
        var first = CreateUpdate(1);
        var second = CreateUpdate(2);

        part.QueueUpdate(first);
        part.QueueUpdate(second);
        part.QueueUpdate(second);
        part.PrepareUpdatesForTick();

        part.SendUpdates(firstCharacter);
        part.SendUpdates(secondCharacter);

        Assert.AreEqual(1, CountCalls(firstCalls, first.Location));
        Assert.AreEqual(1, CountCalls(secondCalls, first.Location));
        Assert.AreEqual(1, CountCalls(firstCalls, second.Location));
        Assert.AreEqual(1, CountCalls(secondCalls, second.Location));
    }

    [TestMethod]
    public async Task SendUpdates_DoesNotHoldTheUpdateLockDuringCallbacks()
    {
        var part = CreatePart();
        var callbackStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseCallback = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var prepared = CreateUpdate(1);
        var queuedDuringCallback = CreateUpdate(2);
        var (character, calls) = CreateCharacter(location =>
        {
            if (location.Equals(prepared.Location))
            {
                callbackStarted.TrySetResult();
                releaseCallback.Task.GetAwaiter().GetResult();
            }
        });

        part.QueueUpdate(prepared);
        part.PrepareUpdatesForTick();
        var sendTask = Task.Run(() => part.SendUpdates(character));
        await callbackStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));

        part.QueueUpdate(queuedDuringCallback);
        releaseCallback.TrySetResult();
        await sendTask.WaitAsync(TimeSpan.FromSeconds(1));

        part.CompleteUpdateTick();
        part.PrepareUpdatesForTick();
        part.SendUpdates(character);

        Assert.AreEqual(1, CountCalls(calls, queuedDuringCallback.Location));
    }

    [TestMethod]
    public void CompleteUpdateTick_DoesNotLosePendingUpdatesWhenCompletionRunsConcurrently()
    {
        var part = CreatePart();
        var (character, calls) = CreateCharacter();
        var pending = Enumerable.Range(0, 256).Select(CreateUpdate).ToArray();

        part.PrepareUpdatesForTick();
        Parallel.Invoke(
            () =>
            {
                foreach (var update in pending)
                {
                    part.QueueUpdate(update);
                }
            },
            () =>
            {
                for (var i = 0; i < 256; i++)
                {
                    part.CompleteUpdateTick();
                }
            });

        part.PrepareUpdatesForTick();
        part.SendUpdates(character);

        Assert.IsTrue(pending.All(update => CountCalls(calls, update.Location) == 1));
    }

    [TestMethod]
    public void FailedPreparedSend_DoesNotLoseUpdatesQueuedForTheNextTick()
    {
        var part = CreatePart();
        var (character, calls) = CreateCharacter();
        var currentTick = CreateUpdate(1);
        var nextTick = CreateUpdate(2);
        var sendCalls = 0;
        character.Session.When(session => session.SendMessage(Arg.Any<RaidoMessage>())).Do(_ =>
        {
            if (Interlocked.Increment(ref sendCalls) == 1)
            {
                throw new InvalidOperationException("session send failed");
            }
        });

        part.QueueUpdate(currentTick);
        part.PrepareUpdatesForTick();
        part.QueueUpdate(nextTick);

        Assert.ThrowsExactly<InvalidOperationException>(() => part.SendUpdates(character));

        part.CompleteUpdateTick();
        part.PrepareUpdatesForTick();
        part.SendUpdates(character);

        Assert.AreEqual(1, CountCalls(calls, currentTick.Location));
        Assert.AreEqual(1, CountCalls(calls, nextTick.Location));
    }

    private static MapRegionPart CreatePart() =>
        new(Substitute.For<Hagalaz.Game.Abstractions.Builders.GroundItem.IGroundItemBuilder>(), new EntityStore(), 0, 0, 0);

    private static DrawTileStringUpdate CreateUpdate(int id) =>
        new($"test-{id}", 1, 0, 0, new Location(3200 + id, 3200, 0, 0));

    private static int CountCalls(ConcurrentDictionary<ILocation, int> calls, ILocation location) =>
        calls.GetValueOrDefault(location);

    private static (ICharacter Character, ConcurrentDictionary<ILocation, int> Calls) CreateCharacter(Action<ILocation>? onInBounds = null)
    {
        var calls = new ConcurrentDictionary<ILocation, int>();
        var viewport = Substitute.For<IViewport>();
        viewport.InBounds(Arg.Any<ILocation>()).Returns(callInfo =>
        {
            var location = callInfo.Arg<ILocation>()!;
            calls.AddOrUpdate(location, 1, (_, count) => count + 1);
            onInBounds?.Invoke(location);
            return true;
        });

        var character = Substitute.For<ICharacter>();
        character.Viewport.Returns(viewport);
        character.Session.Returns(Substitute.For<IGameSession>());
        return (character, calls);
    }
}
