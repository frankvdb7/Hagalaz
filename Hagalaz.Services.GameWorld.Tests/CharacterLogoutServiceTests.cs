using Hagalaz.Characters.Messages;
using Hagalaz.Game.Abstractions.Mediator;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Messages.Mediator;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class CharacterLogoutServiceTests
{
    private const long SessionGeneration = 7L;

    [TestMethod]
    public void TryBeginLogout_RejectsDuplicateBeforeDetachCompletesAndRejectsDifferentCharacterInstance()
    {
        var state = new CharacterLogoutState();
        var first = CreateCharacter(42);
        var second = CreateCharacter(42);

        var firstStart = state.TryBeginLogout(first);
        Assert.AreEqual(LogoutStartStatus.NeedsDetach, firstStart.Status);
        Assert.IsNotNull(firstStart.DetachCompletion);

        Assert.AreEqual(LogoutStartStatus.AlreadyInProgress, state.TryBeginLogout(first).Status);
        Assert.AreEqual(LogoutStartStatus.AlreadyInProgress, state.TryBeginLogout(second).Status);
    }

    [TestMethod]
    public void TryComplete_EnforcesAllPrerequisites()
    {
        var state = new CharacterLogoutState();
        var character = CreateCharacter(42);
        var start = state.TryBeginLogout(character);
        var snapshot = new CharacterModel { SnapshotRevision = 1 };
        Assert.IsTrue(state.RecordDetachedSnapshot(character, snapshot, start.DetachCompletion!));
        Assert.IsTrue(state.TryClaimAfterDetach(character, snapshot, out var lease));

        // Missing persistence acknowledgement and session removal.
        Assert.IsFalse(state.TryComplete(lease, out _));

        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        Assert.IsTrue(state.RecordPersistenceReceipt(lease, receipt));
        Assert.IsFalse(state.TryComplete(lease, out _));

        // Persistence acknowledged, but session not yet removed.
        Assert.IsTrue(state.MarkPersistenceAcknowledged(lease, receipt));
        Assert.IsFalse(state.TryComplete(lease, out _));

        // Stale claim id cannot complete.
        var staleLease = lease with { ClaimId = Guid.NewGuid() };
        Assert.IsTrue(state.MarkSessionRemoved(lease));
        Assert.IsFalse(state.TryComplete(staleLease, out _));

        // All prerequisites met with active claim id.
        Assert.IsTrue(state.TryComplete(lease, out var command));
        Assert.AreEqual(42u, command.MasterId);
        Assert.AreEqual(SessionGeneration, command.SessionGeneration);
        Assert.AreEqual("connection", command.ConnectionId);
        Assert.IsFalse(state.IsPending(character));
    }

    [TestMethod]
    public void MarkPersistenceConflicted_BlocksCompletionRecoveryAndRetry()
    {
        var state = new CharacterLogoutState();
        var character = CreateCharacter(42);
        var start = state.TryBeginLogout(character);
        var snapshot = new CharacterModel { SnapshotRevision = 1 };
        Assert.IsTrue(state.RecordDetachedSnapshot(character, snapshot, start.DetachCompletion!));
        Assert.IsTrue(state.TryClaimAfterDetach(character, snapshot, out var lease));
        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        Assert.IsTrue(state.RecordPersistenceReceipt(lease, receipt));

        Assert.IsTrue(state.MarkPersistenceConflicted(lease, receipt));

        Assert.IsTrue(state.IsPending(character));
        Assert.AreEqual(0, state.GetRecoverableMasterIds().Count);
        Assert.IsFalse(state.TryClaimRecovery(42, out _));
        Assert.IsFalse(state.TryComplete(lease, out _));
        Assert.AreEqual(LogoutStartStatus.Conflicted, state.TryBeginLogout(character).Status);
        // ReleaseClaim must not downgrade Conflicted back to RecoveryPending.
        state.ReleaseClaim(lease);
        Assert.AreEqual(0, state.GetRecoverableMasterIds().Count);
    }

    [TestMethod]
    [DataRow(false, false)]
    [DataRow(true, false)]
    [DataRow(false, true)]
    public async Task LogoutAsync_ReleasesPersistenceStateForTheCompletedLifecycle(bool notificationFaults, bool notificationHangs)
    {
        var state = new CharacterLogoutState();
        using var fixture = CreateLogoutFixture(state);
        var character = fixture.Character;
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 500, SessionGeneration);
        var mediator = Substitute.For<IGameMediator>();
        if (notificationFaults)
        {
            mediator.SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException(new InvalidOperationException("consumer failed")));
        }

        using var cancellation = new CancellationTokenSource();
        if (notificationHangs)
        {
            // A consumer that only ends when its token is cancelled, as a disconnected broker publish does.
            mediator.SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>())
                .Returns(call => Task.Delay(Timeout.Infinite, call.Arg<CancellationToken>()));
            cancellation.CancelAfter(TimeSpan.FromMilliseconds(100));
        }

        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 501);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var sessionService = Substitute.For<IGameSessionService>();
        sessionService.RemoveSession(character.Session, CancellationToken.None).Returns(Task.FromResult(true));

        var service = new CharacterLogoutService(
            state,
            fixture.CharacterService,
            new InlineTaskScheduler(),
            mediator,
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);

        await service.LogoutAsync(character, cancellation.Token).WaitAsync(TimeSpan.FromSeconds(5));

        Assert.IsFalse(state.IsPending(character));
        Assert.AreEqual(CharacterPersistenceReleaseResult.AlreadyAbsent, persistenceState.Release(42, SessionGeneration));
        _ = mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task RecoverPendingLogouts_DoesNotReleaseNewerPersistenceLifecycle()
    {
        var oldCharacter = CreateCharacter(42, SessionGeneration);
        var newCharacter = CreateCharacter(42, SessionGeneration + 1);
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 500, SessionGeneration);
        var state = new CharacterLogoutState();
        var start = state.TryBeginLogout(oldCharacter);
        Assert.IsTrue(state.RecordDetachedSnapshot(oldCharacter, new CharacterModel { SnapshotRevision = 501 }, start.DetachCompletion!));
        state.MarkDetachCleanupFailed(oldCharacter, start.DetachCompletion!);

        persistenceState.Initialize(42, 900, SessionGeneration + 1);
        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 501);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var sessionService = Substitute.For<IGameSessionService>();
        sessionService.RemoveSession(oldCharacter.Session, CancellationToken.None).Returns(Task.FromResult(true));
        var mediator = Substitute.For<IGameMediator>();

        var service = new CharacterLogoutService(
            state,
            Substitute.For<ICharacterService>(),
            new InlineTaskScheduler(),
            mediator,
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);

        await service.RecoverPendingLogoutsAsync();

        Assert.IsTrue(persistenceState.TryAllocateRevision(42, SessionGeneration + 1, out var nextRevision));
        Assert.AreEqual(901L, nextRevision);
        Assert.AreEqual(LogoutStartStatus.NeedsDetach, state.TryBeginLogout(newCharacter).Status);
        _ = mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task RecoverPendingLogouts_WhenPersistenceStateIsAlreadyAbsent_CompletesLogout()
    {
        var character = CreateCharacter(42);
        var state = new CharacterLogoutState();
        var start = state.TryBeginLogout(character);
        Assert.IsTrue(state.RecordDetachedSnapshot(character, new CharacterModel { SnapshotRevision = 1 }, start.DetachCompletion!));
        state.MarkDetachCleanupFailed(character, start.DetachCompletion!);

        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var sessionService = Substitute.For<IGameSessionService>();
        sessionService.RemoveSession(character.Session, CancellationToken.None).Returns(Task.FromResult(true));
        var mediator = Substitute.For<IGameMediator>();

        var service = new CharacterLogoutService(
            state,
            Substitute.For<ICharacterService>(),
            new InlineTaskScheduler(),
            mediator,
            new CharacterPersistenceState(),
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);

        await service.RecoverPendingLogoutsAsync();

        Assert.IsFalse(state.IsPending(character));
        _ = mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task RecoverPendingLogouts_WhenPersistenceReleaseIsRefused_RetainsRecoverableLogout()
    {
        var character = CreateCharacter(42);
        var pendingReceipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 501);
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 500, SessionGeneration);
        Assert.AreEqual(
            CharacterPersistenceClaimStatus.Claimed,
            persistenceState.TryClaimPending(42, SessionGeneration, 501, "snapshot", pendingReceipt, force: true).Status);

        var state = new CharacterLogoutState();
        var start = state.TryBeginLogout(character);
        Assert.IsTrue(state.RecordDetachedSnapshot(character, new CharacterModel { SnapshotRevision = 501 }, start.DetachCompletion!));
        state.MarkDetachCleanupFailed(character, start.DetachCompletion!);

        var persistence = Substitute.For<ICharacterPersistenceService>();
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(pendingReceipt));
        persistence.WaitForAcknowledgementAsync(pendingReceipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var sessionService = Substitute.For<IGameSessionService>();
        sessionService.RemoveSession(character.Session, CancellationToken.None).Returns(Task.FromResult(true));
        var mediator = Substitute.For<IGameMediator>();

        var service = new CharacterLogoutService(
            state,
            Substitute.For<ICharacterService>(),
            new InlineTaskScheduler(),
            mediator,
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);

        await service.RecoverPendingLogoutsAsync();

        Assert.IsTrue(state.IsPending(character));
        Assert.AreEqual(1, state.GetRecoverableMasterIds().Count);
        _ = mediator.DidNotReceive().SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task RecoverPendingLogouts_WhenPersistenceConflicts_TransitionsToConflictedAndNeverRetriesOrRepublishes()
    {
        var character = CreateCharacter(42);
        var state = new CharacterLogoutState();
        var start = state.TryBeginLogout(character);
        Assert.IsTrue(state.RecordDetachedSnapshot(character, new CharacterModel { SnapshotRevision = 1 }, start.DetachCompletion!));
        state.MarkDetachCleanupFailed(character, start.DetachCompletion!);

        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Conflict));
        var sessionService = Substitute.For<IGameSessionService>();
        var mediator = Substitute.For<IGameMediator>();

        var service = new CharacterLogoutService(
            state,
            Substitute.For<ICharacterService>(),
            new InlineTaskScheduler(),
            mediator,
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);

        await service.RecoverPendingLogoutsAsync();
        await service.RecoverPendingLogoutsAsync();

        Assert.IsTrue(state.IsPending(character));
        Assert.AreEqual(0, state.GetRecoverableMasterIds().Count);
        await persistence.Received(1).PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        await persistence.Received(1).WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>());
        await sessionService.DidNotReceive().RemoveSession(Arg.Any<IGameSession>(), Arg.Any<CancellationToken>());
        _ = mediator.DidNotReceive().SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task LogoutAsync_WhenPersistenceConflicts_TransitionsToConflictedAndNeverRepublishes()
    {
        var state = new CharacterLogoutState();
        using var fixture = CreateLogoutFixture(state);
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Conflict));
        var sessionService = Substitute.For<IGameSessionService>();
        var mediator = Substitute.For<IGameMediator>();

        var service = new CharacterLogoutService(
            state,
            fixture.CharacterService,
            new InlineTaskScheduler(),
            mediator,
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.LogoutAsync(fixture.Character));
        await service.RecoverPendingLogoutsAsync();
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.LogoutAsync(fixture.Character));

        Assert.IsTrue(state.IsPending(fixture.Character));
        Assert.AreEqual(0, state.GetRecoverableMasterIds().Count);
        await persistence.Received(1).PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        await sessionService.DidNotReceive().RemoveSession(Arg.Any<IGameSession>(), Arg.Any<CancellationToken>());
        _ = mediator.DidNotReceive().SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task LogoutAsync_WhenReceiptAlreadyExistsAfterCanceledWait_ReusesReceiptWithoutRepersisting()
    {
        var state = new CharacterLogoutState();
        using var fixture = CreateLogoutFixture(state);
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        var waitCalls = 0;
        var persistence = Substitute.For<ICharacterPersistenceService>();
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                if (Interlocked.Increment(ref waitCalls) == 1)
                {
                    return Task.FromCanceled<CharacterPersistenceOutcome>(callInfo.Arg<CancellationToken>());
                }

                return Task.FromResult(CharacterPersistenceOutcome.Duplicate);
            });
        var sessionService = Substitute.For<IGameSessionService>();
        sessionService.RemoveSession(fixture.Character.Session, CancellationToken.None).Returns(Task.FromResult(true));
        var mediator = Substitute.For<IGameMediator>();

        var service = new CharacterLogoutService(
            state,
            fixture.CharacterService,
            new InlineTaskScheduler(),
            mediator,
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);

        using var cts = new CancellationTokenSource();
        cts.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => service.LogoutAsync(fixture.Character, cts.Token));

        await service.LogoutAsync(fixture.Character);

        await persistence.Received(1).PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        await persistence.Received(2).WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>());
        await sessionService.Received(1).RemoveSession(fixture.Character.Session, CancellationToken.None);
        Assert.IsFalse(state.IsPending(fixture.Character));
    }

    [TestMethod]
    public async Task LogoutAsync_CapturesSnapshotRemovesExactOwnerAndDestroysOnceInOrder()
    {
        var character = CreateCharacter(42);
        var order = new List<string>();
        var state = new CharacterLogoutState();
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var characterService = Substitute.For<ICharacterService>();
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        var snapshot = new CharacterModel();
        dehydrationService.Dehydrate(character).Returns(_ =>
        {
            order.Add("snapshot");
            return snapshot;
        });
        characterService.Remove(character).Returns(_ =>
        {
            order.Add("remove");
            return true;
        });
        character.When(value => value.OnDetach()).Do(_ => order.Add("script-detach"));
        character.When(value => value.Destroy()).Do(_ => order.Add("destroy"));
        using var provider = new ServiceCollection()
            .AddSingleton(dehydrationService)
            .BuildServiceProvider();
        character.ServiceProvider.Returns(provider);

        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        CharacterModel? persistedSnapshot = null;
        var persistence = Substitute.For<ICharacterPersistenceService>();
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                order.Add("persist");
                persistedSnapshot = callInfo.ArgAt<CharacterModel>(2);
                return Task.FromResult<CharacterPersistenceReceipt?>(receipt);
            });
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                order.Add("acknowledge");
                return Task.FromResult(CharacterPersistenceOutcome.Committed);
            });
        var sessionService = Substitute.For<IGameSessionService>();
        sessionService.RemoveSession(character.Session, CancellationToken.None)
            .Returns(_ =>
            {
                order.Add("release-session");
                return Task.FromResult(true);
            });

        var service = new CharacterLogoutService(
            state,
            characterService,
            new InlineTaskScheduler(),
            Substitute.For<IGameMediator>(),
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);

        await service.LogoutAsync(character);

        Assert.IsNotNull(persistedSnapshot);
        Assert.AreNotSame(snapshot, persistedSnapshot);
        Assert.AreEqual(1L, persistedSnapshot.SnapshotRevision);
        Assert.AreEqual(0L, snapshot.SnapshotRevision);
        characterService.Received(1).Remove(character);
        character.Received(1).OnDetach();
        character.Received(1).Destroy();
        CollectionAssert.AreEqual(
            new[] { "script-detach", "snapshot", "remove", "destroy", "persist", "acknowledge", "release-session" },
            order);
    }

    [TestMethod]
    public async Task LogoutAsync_WhenWaitIsCanceledBeforeWorkerRuns_MakesTerminalSnapshotRecoverable()
    {
        var state = new CharacterLogoutState();
        using var fixture = CreateLogoutFixture(state);
        var character = fixture.Character;

        var scheduler = new RsTaskService(NullLogger<RsTaskService>.Instance);
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var sessionService = Substitute.For<IGameSessionService>();
        sessionService.RemoveSession(character.Session, CancellationToken.None).Returns(Task.FromResult(true));
        var mediator = Substitute.For<IGameMediator>();
        var service = new CharacterLogoutService(
            state,
            fixture.CharacterService,
            scheduler,
            mediator,
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);
        using var cancellation = new CancellationTokenSource();

        var logoutTask = service.LogoutAsync(character, cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => logoutTask);
        Assert.AreEqual(0, state.GetRecoverableMasterIds().Count);

        scheduler.Tick();

        Assert.AreEqual(1, state.GetRecoverableMasterIds().Count);
        await service.RecoverPendingLogoutsAsync();

        await persistence.Received(1).PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        await persistence.Received(1).WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>());
        await sessionService.Received(1).RemoveSession(character.Session, CancellationToken.None);
        Assert.IsFalse(state.IsPending(character));
        _ = mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task LogoutAsync_WhenDehydrationFailsBeforeSnapshot_DoesNotMakeLogoutRecoverable()
    {
        var character = CreateCharacter(42);
        var state = new CharacterLogoutState();
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var characterService = Substitute.For<ICharacterService>();
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        var failure = new InvalidOperationException("dehydration failed");
        dehydrationService.Dehydrate(character).Returns(_ => throw failure);
        using var provider = new ServiceCollection()
            .AddSingleton(dehydrationService)
            .BuildServiceProvider();
        character.ServiceProvider.Returns(provider);

        var service = new CharacterLogoutService(
            state,
            characterService,
            new InlineTaskScheduler(),
            Substitute.For<IGameMediator>(),
            persistenceState,
            Substitute.For<ICharacterPersistenceService>(),
            Substitute.For<IGameSessionService>(),
            NullLogger<CharacterLogoutService>.Instance);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.LogoutAsync(character));

        Assert.AreSame(failure, exception);
        Assert.AreEqual(0, state.GetRecoverableMasterIds().Count);
        characterService.DidNotReceive().Remove(character);
    }

    [TestMethod]
    public async Task LogoutAsync_WhenCleanupFailsAfterSnapshot_MakesLogoutRecoverable()
    {
        var state = new CharacterLogoutState();
        using var fixture = CreateLogoutFixture(state);
        var character = fixture.Character;
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var failure = new InvalidOperationException("destroy failed");
        character.When(value => value.Destroy()).Do(_ => throw failure);

        var service = new CharacterLogoutService(
            state,
            fixture.CharacterService,
            new InlineTaskScheduler(),
            Substitute.For<IGameMediator>(),
            persistenceState,
            Substitute.For<ICharacterPersistenceService>(),
            Substitute.For<IGameSessionService>(),
            NullLogger<CharacterLogoutService>.Instance);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.LogoutAsync(character));

        Assert.AreSame(failure, exception);
        Assert.AreEqual(1, state.GetRecoverableMasterIds().Count);
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task RecoverPendingLogouts_ClaimsRecoveryExactlyOnce()
    {
        var character = CreateCharacter(42);
        var state = new CharacterLogoutState();
        var start = state.TryBeginLogout(character);
        Assert.IsTrue(state.RecordDetachedSnapshot(character, new CharacterModel { SnapshotRevision = 1 }, start.DetachCompletion!));
        state.MarkDetachCleanupFailed(character, start.DetachCompletion!);

        var persistenceSetup = CharacterLogoutTestSupport.CreatePersistenceDependencies(character, new InlineTaskScheduler());
        var service = new CharacterLogoutService(
            state,
            Substitute.For<ICharacterService>(),
            persistenceSetup.Scheduler,
            persistenceSetup.Mediator,
            persistenceSetup.PersistenceState,
            persistenceSetup.Persistence,
            persistenceSetup.GameSessionService,
            NullLogger<CharacterLogoutService>.Instance);

        var firstRecovery = service.RecoverPendingLogoutsAsync();
        await persistenceSetup.PersistenceStarted.Task;
        var secondRecovery = service.RecoverPendingLogoutsAsync();

        await secondRecovery;
        await persistenceSetup.Persistence.Received(1).PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        await persistenceSetup.GameSessionService.DidNotReceive().RemoveSession(Arg.Any<IGameSession>(), Arg.Any<CancellationToken>());

        persistenceSetup.Acknowledge.TrySetResult(CharacterPersistenceOutcome.Committed);
        await firstRecovery;

        await persistenceSetup.GameSessionService.Received(1).RemoveSession(character.Session, CancellationToken.None);
        _ = persistenceSetup.Mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
        Assert.IsFalse(state.IsPending(character));
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task LogoutAsync_WhenCanceledAttemptFailsBeforeSnapshot_DoesNotPoisonSuccessfulRetry()
    {
        var character = CreateCharacter(42);
        var state = new CharacterLogoutState();
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var characterService = Substitute.For<ICharacterService>();
        characterService.Remove(character).Returns(false);
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        using var provider = new ServiceCollection()
            .AddSingleton(dehydrationService)
            .BuildServiceProvider();
        character.ServiceProvider.Returns(provider);
        var scheduler = new RsTaskService(NullLogger<RsTaskService>.Instance);
        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 2);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var sessionService = Substitute.For<IGameSessionService>();
        sessionService.RemoveSession(character.Session, CancellationToken.None).Returns(Task.FromResult(true));
        var service = new CharacterLogoutService(
            state,
            characterService,
            scheduler,
            Substitute.For<IGameMediator>(),
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);
        using var cancellation = new CancellationTokenSource();

        var canceledAttempt = service.LogoutAsync(character, cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => canceledAttempt);
        scheduler.Tick();

        Assert.AreEqual(0, state.GetRecoverableMasterIds().Count);

        characterService.Remove(character).Returns(true);
        var retry = service.LogoutAsync(character);
        scheduler.Tick();
        await retry;

        Assert.IsFalse(state.IsPending(character));
        await persistence.Received(1).PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task LogoutAsync_WhenCancellationWinsAfterSnapshotPublication_MakesSnapshotRecoverable()
    {
        var state = new CharacterLogoutState();
        using var fixture = CreateLogoutFixture(state);
        var character = fixture.Character;
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var (snapshotPublished, releaseDestroy) = BlockDestroyUntilReleased(character);
        var scheduler = new RsTaskService(NullLogger<RsTaskService>.Instance);
        var service = new CharacterLogoutService(
            state,
            fixture.CharacterService,
            scheduler,
            Substitute.For<IGameMediator>(),
            persistenceState,
            Substitute.For<ICharacterPersistenceService>(),
            Substitute.For<IGameSessionService>(),
            NullLogger<CharacterLogoutService>.Instance);
        using var cancellation = new CancellationTokenSource();

        var logout = service.LogoutAsync(character, cancellation.Token);
        var worker = Task.Run(scheduler.Tick);
        await snapshotPublished.Task;
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => logout);
        Assert.AreEqual(1, state.GetRecoverableMasterIds().Count);

        releaseDestroy.TrySetResult(true);
        await worker;
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task RecoverPendingLogouts_WhenDestroyIsBlocked_CompletesRecoveryBeforeWorkerFinishes()
    {
        var state = new CharacterLogoutState();
        using var fixture = CreateLogoutFixture(state);
        var character = fixture.Character;
        var (snapshotPublished, releaseDestroy) = BlockDestroyUntilReleased(character);
        var persistenceSetup = CharacterLogoutTestSupport.CreatePersistenceDependencies(character);
        var service = new CharacterLogoutService(
            state,
            fixture.CharacterService,
            persistenceSetup.Scheduler,
            persistenceSetup.Mediator,
            persistenceSetup.PersistenceState,
            persistenceSetup.Persistence,
            persistenceSetup.GameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        using var cancellation = new CancellationTokenSource();

        var logout = service.LogoutAsync(character, cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => logout);
        var worker = Task.Run(persistenceSetup.Scheduler.Tick);
        await snapshotPublished.Task;

        var recovery = service.RecoverPendingLogoutsAsync();
        await persistenceSetup.PersistenceStarted.Task;
        persistenceSetup.Acknowledge.TrySetResult(CharacterPersistenceOutcome.Committed);
        await recovery;

        await persistenceSetup.Persistence.Received(1).PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        await persistenceSetup.GameSessionService.Received(1).RemoveSession(character.Session, CancellationToken.None);
        _ = persistenceSetup.Mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
        Assert.IsFalse(state.IsPending(character));

        releaseDestroy.TrySetResult(true);
        await worker;
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task RecoverPendingLogouts_WhenDestroyFailsAfterRecoveryClaim_DoesNotReleaseRecoveryClaim()
    {
        var state = new CharacterLogoutState();
        using var fixture = CreateLogoutFixture(state);
        var character = fixture.Character;

        var snapshotPublished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDestroy = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var destroyFailure = new InvalidOperationException("destroy failed");
        character.When(value => value.Destroy()).Do(_ =>
        {
            snapshotPublished.TrySetResult(true);
            releaseDestroy.Task.GetAwaiter().GetResult();
            throw destroyFailure;
        });

        var scheduler = new RsTaskService(NullLogger<RsTaskService>.Instance);
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        var firstPersistenceStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirstPersistence = new TaskCompletionSource<CharacterPersistenceReceipt?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondPersistenceStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var acknowledge = new TaskCompletionSource<CharacterPersistenceOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var persistCalls = 0;
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (Interlocked.Increment(ref persistCalls) == 1)
                {
                    firstPersistenceStarted.TrySetResult(true);
                    return releaseFirstPersistence.Task;
                }

                secondPersistenceStarted.TrySetResult(true);
                return Task.FromResult<CharacterPersistenceReceipt?>(receipt);
            });
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(acknowledge.Task);
        var sessionService = Substitute.For<IGameSessionService>();
        sessionService.RemoveSession(character.Session, CancellationToken.None).Returns(Task.FromResult(true));
        var mediator = Substitute.For<IGameMediator>();
        var service = new CharacterLogoutService(
            state,
            fixture.CharacterService,
            scheduler,
            mediator,
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);
        using var cancellation = new CancellationTokenSource();

        var logout = service.LogoutAsync(character, cancellation.Token);
        var worker = Task.Run(scheduler.Tick);
        await snapshotPublished.Task;
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => logout);

        var recovery = service.RecoverPendingLogoutsAsync();
        await firstPersistenceStarted.Task;
        releaseDestroy.TrySetResult(true);
        await worker;

        var competingRecovery = service.RecoverPendingLogoutsAsync();
        var firstCompleted = await Task.WhenAny(competingRecovery, secondPersistenceStarted.Task);
        Assert.AreSame(competingRecovery, firstCompleted);
        Assert.AreEqual(1, persistCalls);

        releaseFirstPersistence.TrySetResult(receipt);
        acknowledge.TrySetResult(CharacterPersistenceOutcome.Committed);
        await recovery;

        await persistence.Received(1).PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        await sessionService.Received(1).RemoveSession(character.Session, CancellationToken.None);
        _ = mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
        Assert.IsFalse(state.IsPending(character));
    }

    [TestMethod]
    public async Task RecoverPendingLogouts_UsesCallerCancellationTokenForPersistence()
    {
        var character = CreateCharacter(42);
        var state = new CharacterLogoutState();
        var start = state.TryBeginLogout(character);
        Assert.IsTrue(state.RecordDetachedSnapshot(character, new CharacterModel { SnapshotRevision = 1 }, start.DetachCompletion!));
        state.MarkDetachCleanupFailed(character, start.DetachCompletion!);

        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        var tokenObserved = new TaskCompletionSource<CancellationToken>(TaskCreationOptions.RunContinuationsAsynchronously);
        var persistenceTask = new TaskCompletionSource<CharacterPersistenceReceipt?>(TaskCreationOptions.RunContinuationsAsynchronously);
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                var token = callInfo.Arg<CancellationToken>();
                tokenObserved.TrySetResult(token);
                token.Register(() => persistenceTask.TrySetCanceled(token));
                return persistenceTask.Task;
            });
        var service = new CharacterLogoutService(
            state,
            Substitute.For<ICharacterService>(),
            new InlineTaskScheduler(),
            Substitute.For<IGameMediator>(),
            persistenceState,
            persistence,
            Substitute.For<IGameSessionService>(),
            NullLogger<CharacterLogoutService>.Instance);
        using var cancellation = new CancellationTokenSource();

        var recovery = service.RecoverPendingLogoutsAsync(cancellation.Token);
        var suppliedToken = await tokenObserved.Task;

        Assert.AreNotEqual(default, suppliedToken);
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => recovery);
        Assert.IsTrue(state.IsPending(character));
    }

    [TestMethod]
    public async Task LogoutAsync_RunsAdmittedGameplayBeforeCapturingSnapshot()
    {
        var character = CreateCharacter(42);
        var order = new List<string>();
        var state = new CharacterLogoutState();
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var characterService = Substitute.For<ICharacterService>();
        characterService.Remove(character).Returns(_ =>
        {
            order.Add("remove");
            return true;
        });
        var scheduler = new RsTaskService(NullLogger<RsTaskService>.Instance);
        var creatureTaskService = new CreatureTaskService(scheduler);
        var gameplayApplied = false;
        creatureTaskService.Queue(new RsTask(() =>
        {
            gameplayApplied = true;
            order.Add("gameplay");
        }, 1), CancellationToken.None);

        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        var snapshot = new CharacterModel();
        dehydrationService.Dehydrate(character).Returns(_ =>
        {
            Assert.IsTrue(gameplayApplied);
            order.Add("snapshot");
            return snapshot;
        });
        using var provider = new ServiceCollection()
            .AddSingleton(dehydrationService)
            .BuildServiceProvider();
        character.ServiceProvider.Returns(provider);
        character.When(value => value.OnDetach()).Do(_ => order.Add("script-detach"));
        character.When(value => value.Destroy()).Do(_ => order.Add("destroy"));

        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        persistence.PersistAsync(42, SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var sessionService = Substitute.For<IGameSessionService>();
        sessionService.RemoveSession(character.Session, CancellationToken.None).Returns(Task.FromResult(true));

        var logout = new CharacterLogoutService(
            state,
            characterService,
            scheduler,
            Substitute.For<IGameMediator>(),
            persistenceState,
            persistence,
            sessionService,
            NullLogger<CharacterLogoutService>.Instance);

        var logoutTask = logout.LogoutAsync(character);
        scheduler.Tick();

        await logoutTask;
        Assert.AreEqual(0L, snapshot.SnapshotRevision);
        CollectionAssert.AreEqual(new[] { "gameplay", "script-detach", "snapshot", "remove", "destroy" }, order);
    }

    [TestMethod]
    public async Task LogoutAsync_WhenOwnershipRemovalFails_RetainsClaimAndDoesNotDestroy()
    {
        var character = CreateCharacter(42);
        var state = new CharacterLogoutState();
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, SessionGeneration);
        var characterService = Substitute.For<ICharacterService>();
        characterService.Remove(character).Returns(false);
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        using var provider = new ServiceCollection()
            .AddSingleton(dehydrationService)
            .BuildServiceProvider();
        character.ServiceProvider.Returns(provider);
        var service = new CharacterLogoutService(
            state,
            characterService,
            new InlineTaskScheduler(),
            Substitute.For<IGameMediator>(),
            persistenceState,
            Substitute.For<ICharacterPersistenceService>(),
            Substitute.For<IGameSessionService>(),
            NullLogger<CharacterLogoutService>.Instance);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.LogoutAsync(character));

        Assert.IsTrue(state.IsPending(character));
        character.DidNotReceive().Destroy();
    }

    private static ICharacter CreateCharacter(uint masterId, long sessionGeneration = SessionGeneration)
    {
        var character = Substitute.For<ICharacter>();
        character.MasterId.Returns(masterId);
        var session = Substitute.For<IGameSession>();
        session.ConnectionId.Returns("connection");
        session.SessionGeneration.Returns(sessionGeneration);
        character.Session.Returns(session);
        return character;
    }

    private static (TaskCompletionSource<bool> SnapshotPublished, TaskCompletionSource<bool> ReleaseDestroy)
        BlockDestroyUntilReleased(ICharacter character)
    {
        var snapshotPublished = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDestroy = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        character.When(value => value.Destroy()).Do(_ =>
        {
            snapshotPublished.TrySetResult(true);
            releaseDestroy.Task.GetAwaiter().GetResult();
        });
        return (snapshotPublished, releaseDestroy);
    }

    private static PendingLogoutFixture CreateLogoutFixture(CharacterLogoutState state)
    {
        _ = state;
        var character = CreateCharacter(42);
        var characterService = Substitute.For<ICharacterService>();
        characterService.Remove(character).Returns(true);
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        var provider = new ServiceCollection()
            .AddSingleton(dehydrationService)
            .BuildServiceProvider();
        character.ServiceProvider.Returns(provider);
        return new PendingLogoutFixture(character, characterService, provider);
    }

    private sealed record PendingLogoutFixture(
        ICharacter Character,
        ICharacterService CharacterService,
        ServiceProvider Provider) : IDisposable
    {
        public void Dispose() => Provider.Dispose();
    }

    private sealed class InlineTaskScheduler : IRsTaskService
    {
        public void Schedule(ITaskItem action) => action.Tick();
        public void Tick() { }
    }
}

internal static class CharacterLogoutTestSupport
{
    public static PersistenceDependencies CreatePersistenceDependencies(ICharacter character, IRsTaskService? scheduler = null)
    {
        scheduler ??= new RsTaskService(NullLogger<RsTaskService>.Instance);
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, character.Session.SessionGeneration);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        var receipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        var persistenceStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var acknowledge = new TaskCompletionSource<CharacterPersistenceOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        persistence.PersistAsync(42, character.Session.SessionGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                persistenceStarted.TrySetResult(true);
                return Task.FromResult<CharacterPersistenceReceipt?>(receipt);
            });
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(acknowledge.Task);
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(character.Session, CancellationToken.None).Returns(Task.FromResult(true));
        return new PersistenceDependencies(
            scheduler,
            persistenceState,
            persistence,
            persistenceStarted,
            acknowledge,
            gameSessionService,
            Substitute.For<IGameMediator>());
    }

    public sealed record PersistenceDependencies(
        IRsTaskService Scheduler,
        CharacterPersistenceState PersistenceState,
        ICharacterPersistenceService Persistence,
        TaskCompletionSource<bool> PersistenceStarted,
        TaskCompletionSource<CharacterPersistenceOutcome> Acknowledge,
        IGameSessionService GameSessionService,
        IGameMediator Mediator);
}
