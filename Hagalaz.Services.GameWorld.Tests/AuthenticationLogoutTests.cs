using System.Reflection;
using Hagalaz.Authorization.Messages;
using Hagalaz.Characters.Messages;
using Hagalaz.Game.Abstractions.Mediator;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Messages.Mediator;
using Hagalaz.Services.GameWorld.Factories;
using Hagalaz.Services.GameWorld.Features;
using Hagalaz.Services.GameWorld.Hubs;
using Hagalaz.Services.GameWorld.Logic.Characters.Messages;
using Hagalaz.Services.GameWorld.Model;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;
using Hagalaz.Services.GameWorld.Store;
using MassTransit;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Polly;
using Raido.Server;
using static OpenIddict.Abstractions.OpenIddictConstants;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class AuthenticationLogoutTests
{
    [TestMethod]
    [Timeout(5000)]
    public async Task SignOutAsync_WhenPersistenceFails_RetainsDetachedSessionForRecovery()
    {
        var (character, session, characterService, persistenceState, logoutState) = CreateWorldSignOutSubject();
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        var persistenceFailure = new InvalidOperationException("Persistence is unavailable.");
        persistenceService.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromException<CharacterPersistenceReceipt?>(persistenceFailure));
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(session, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        var mediator = Substitute.For<IGameMediator>();
        var logout = new CharacterLogoutService(
            logoutState,
            characterService,
            new ImmediateTaskScheduler(),
            mediator,
            persistenceState,
            persistenceService,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        var service = CreateAuthenticationService(
            characterService,
            gameSessionService,
            CreateContextAccessor(character, session),
            mediator: mediator,
            characterLogoutService: logout);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.SignOutAsync());

        Assert.AreSame(persistenceFailure, exception);
        Assert.IsTrue(logoutState.IsPending(42));
        Assert.AreEqual(1, logoutState.GetRecoverableMasterIds().Count);
        await gameSessionService.DidNotReceive().RemoveSession(Arg.Any<IGameSession>(), Arg.Any<CancellationToken>());
        characterService.Received(1).Remove(character);
        character.Received(1).Destroy();
        await characterService.DidNotReceive().RemoveAsync(character);
    }

    [TestMethod]
    public async Task SignOutAsync_WhenAbortAlreadyRemovedExactSession_CompletesOldLogoutWithoutRemovingReplacement()
    {
        var session = Substitute.For<IGameWorldSession>();
        session.MasterId.Returns(42u);
        session.ConnectionId.Returns("old-world");
        session.SessionGeneration.Returns(7L);
        session.SessionClaimId.Returns("old-claim");
        var replacement = Substitute.For<IGameSession>();
        replacement.MasterId.Returns(42u);
        replacement.ConnectionId.Returns("replacement");

        var sessions = new GameSessionStore();
        Assert.IsTrue(await sessions.TryAdd(session));
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var abortCoordinator = new GameSessionAbortCoordinator(
            sessions,
            terminator,
            NullLogger<GameSessionAbortCoordinator>.Instance);
        Assert.IsTrue(await abortCoordinator.ReserveAndAbortLostSessionAsync(session, CancellationToken.None));
        Assert.IsTrue(await sessions.TryAdd(replacement));

        var gameSessionService = new GameSessionService(
            sessions,
            Substitute.For<IGameSessionFactory>(),
            Substitute.For<IGameSessionClaimStore>(),
            NullLogger<GameSessionService>.Instance,
            abortCoordinator);
        var character = Substitute.For<ICharacter>();
        character.MasterId.Returns(42u);
        character.Session.Returns(session);
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        using var characterProvider = new ServiceCollection()
            .AddSingleton(dehydrationService)
            .BuildServiceProvider();
        character.ServiceProvider.Returns(characterProvider);
        var characterStore = Substitute.For<ICharacterService>();
        characterStore.Remove(character).Returns(true);
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, session.SessionGeneration);
        var logoutState = new CharacterLogoutState();
        var mediator = Substitute.For<IGameMediator>();
        var persistence = Substitute.For<ICharacterPersistenceService>();
        var receipt = CreateReceipt(character);
        persistence.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var logout = new CharacterLogoutService(
            logoutState,
            characterStore,
            new ImmediateTaskScheduler(),
            mediator,
            persistenceState,
            persistence,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        var authentication = CreateAuthenticationService(
            characterStore,
            gameSessionService,
            CreateContextAccessor(character, session, CreateAuthenticationProperties(42)),
            mediator: mediator,
            characterLogoutService: logout);

        await authentication.SignOutAsync();

        Assert.IsFalse(logoutState.IsPending(42));
        Assert.AreSame(replacement, await gameSessionService.FindByMasterId(42));
        _ = mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
        Assert.AreEqual(CharacterPersistenceReleaseResult.AlreadyAbsent, persistenceState.Release(42, 7L));
        terminator.Received(1).Abort(session);
    }

    [TestMethod]
    public async Task DetachedLogoutRecovery_WhenInitialPersistenceFails_CompletesExactlyOnceLater()
    {
        var (character, session, characterStore, persistenceState, logoutState) = CreateWorldSignOutSubject();
        var persistence = Substitute.For<ICharacterPersistenceService>();
        var failure = new InvalidOperationException("temporary persistence failure");
        var receipt = CreateReceipt(character);
        persistence.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<CharacterPersistenceReceipt?>(failure),
                Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(session, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        var mediator = Substitute.For<IGameMediator>();
        var logout = new CharacterLogoutService(
            logoutState,
            characterStore,
            new ImmediateTaskScheduler(),
            mediator,
            persistenceState,
            persistence,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        var authentication = CreateAuthenticationService(
            characterStore,
            gameSessionService,
            CreateContextAccessor(character, session, CreateAuthenticationProperties(42)),
            mediator: mediator,
            characterLogoutService: logout);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => authentication.SignOutAsync());

        Assert.IsTrue(logoutState.IsPending(42));
        characterStore.Received(1).Remove(character);
        character.Received(1).Destroy();
        await gameSessionService.DidNotReceive().RemoveSession(Arg.Any<IGameSession>(), Arg.Any<CancellationToken>());
        _ = mediator.DidNotReceive().SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());

        await logout.RecoverPendingLogoutsAsync();

        Assert.IsFalse(logoutState.IsPending(42));
        await persistence.Received(2).PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        await gameSessionService.Received(1).RemoveSession(session, CancellationToken.None);
        _ = mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
        Assert.AreEqual(CharacterPersistenceReleaseResult.AlreadyAbsent, persistenceState.Release(42, 7L));
    }

    [TestMethod]
    public async Task SignOutAsync_DoesNotAllowRecoveryToRacePersistenceBeforeHandoff()
    {
        var (character, session, characterService, persistenceState, logoutState) = CreateWorldSignOutSubject();
        var persistence = Substitute.For<ICharacterPersistenceService>();
        var persistenceStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releasePersistence = new TaskCompletionSource<CharacterPersistenceReceipt?>(TaskCreationOptions.RunContinuationsAsynchronously);
        var receipt = CreateReceipt(character);
        var persistCalls = 0;
        persistence.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                if (Interlocked.Increment(ref persistCalls) == 1)
                {
                    persistenceStarted.TrySetResult();
                    return releasePersistence.Task;
                }

                return Task.FromResult<CharacterPersistenceReceipt?>(receipt);
            });
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(session, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        var mediator = Substitute.For<IGameMediator>();
        var logout = new CharacterLogoutService(
            logoutState,
            characterService,
            new ImmediateTaskScheduler(),
            mediator,
            persistenceState,
            persistence,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        var authentication = CreateAuthenticationService(
            characterService,
            gameSessionService,
            CreateContextAccessor(character, session, CreateAuthenticationProperties(42)),
            mediator: mediator,
            characterLogoutService: logout);

        var signOutTask = authentication.SignOutAsync();
        await persistenceStarted.Task;

        await logout.RecoverPendingLogoutsAsync();

        Assert.AreEqual(1, persistCalls);
        await gameSessionService.DidNotReceive().RemoveSession(Arg.Any<IGameSession>(), Arg.Any<CancellationToken>());
        releasePersistence.TrySetException(new InvalidOperationException("persistence failed"));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => signOutTask);

        await logout.RecoverPendingLogoutsAsync();

        Assert.AreEqual(2, persistCalls);
        await gameSessionService.Received(1).RemoveSession(session, CancellationToken.None);
        _ = mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
        Assert.AreEqual(CharacterPersistenceReleaseResult.AlreadyAbsent, persistenceState.Release(42, 7L));
    }

    [TestMethod]
    public async Task DetachedLogoutRecovery_DoesNotCompleteWhenReplacementOwnsSession()
    {
        var character = Substitute.For<ICharacter>();
        character.MasterId.Returns(42u);
        var oldSession = Substitute.For<IGameSession>();
        oldSession.ConnectionId.Returns("old");
        oldSession.SessionGeneration.Returns(7L);
        character.Session.Returns(oldSession);
        var state = new CharacterLogoutState();
        var start = state.TryBeginLogout(character);
        Assert.IsTrue(state.RecordDetachedSnapshot(character, new CharacterModel { SnapshotRevision = 1 }, start.DetachCompletion!));
        state.MarkDetachCleanupFailed(character, start.DetachCompletion!);

        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, 7L);
        var persistence = Substitute.For<ICharacterPersistenceService>();
        var receipt = CreateReceipt(character);
        persistence.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistence.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(oldSession, Arg.Any<CancellationToken>()).Returns(Task.FromResult(false));
        var mediator = Substitute.For<IGameMediator>();
        var logout = new CharacterLogoutService(
            state,
            Substitute.For<ICharacterService>(),
            new ImmediateTaskScheduler(),
            mediator,
            persistenceState,
            persistence,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);

        await logout.RecoverPendingLogoutsAsync();

        Assert.IsTrue(state.IsPending(42));
        await gameSessionService.Received(1).RemoveSession(oldSession, CancellationToken.None);
        _ = mediator.DidNotReceive().SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
        Assert.IsTrue(persistenceState.TryAllocateRevision(42, 7L, out var nextRevision));
        Assert.AreEqual(1L, nextRevision);
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task SignOutAsync_WhenRecoveryOwnsCanceledDetach_DoesNotStartSecondPersistence()
    {
        var character = Substitute.For<ICharacter>();
        character.MasterId.Returns(42u);
        var session = Substitute.For<IGameSession>();
        session.ConnectionId.Returns("connection");
        session.SessionGeneration.Returns(7L);
        character.Session.Returns(session);
        var characterService = Substitute.For<ICharacterService>();
        characterService.Remove(character).Returns(true);
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        using var characterProvider = new ServiceCollection()
            .AddSingleton(dehydrationService)
            .BuildServiceProvider();
        character.ServiceProvider.Returns(characterProvider);
        var persistenceSetup = CharacterLogoutTestSupport.CreatePersistenceDependencies(character);
        var state = new CharacterLogoutState();
        var logout = new CharacterLogoutService(
            state,
            characterService,
            persistenceSetup.Scheduler,
            persistenceSetup.Mediator,
            persistenceSetup.PersistenceState,
            persistenceSetup.Persistence,
            persistenceSetup.GameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        using var cancellation = new CancellationTokenSource();

        var firstLogout = logout.LogoutAsync(character, cancellation.Token);
        cancellation.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => firstLogout);
        persistenceSetup.Scheduler.Tick();

        var recovery = logout.RecoverPendingLogoutsAsync();
        await persistenceSetup.PersistenceStarted.Task;

        var authentication = CreateAuthenticationService(
            characterService,
            persistenceSetup.GameSessionService,
            CreateContextAccessor(character, session, CreateAuthenticationProperties(42)),
            mediator: persistenceSetup.Mediator,
            characterLogoutService: logout);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => authentication.SignOutAsync());
        await persistenceSetup.Persistence.Received(1).PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        await persistenceSetup.GameSessionService.DidNotReceive().RemoveSession(Arg.Any<IGameSession>(), Arg.Any<CancellationToken>());

        persistenceSetup.Acknowledge.TrySetResult(CharacterPersistenceOutcome.Committed);
        await recovery;

        await persistenceSetup.GameSessionService.Received(1).RemoveSession(session, CancellationToken.None);
        _ = persistenceSetup.Mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
        Assert.IsFalse(state.IsPending(character));
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task SignOutAsync_WaitsForExactPersistenceAcknowledgementBeforeReleasingSession()
    {
        var (character, session, characterService, persistenceState, logoutState) = CreateWorldSignOutSubject();
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        var receipt = CreateReceipt(character);
        var persistenceStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var acknowledge = new TaskCompletionSource<CharacterPersistenceOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        var persistenceCancellation = default(CancellationToken);
        persistenceService.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                persistenceCancellation = callInfo.Arg<CancellationToken>();
                persistenceStarted.TrySetResult(true);
                return Task.FromResult<CharacterPersistenceReceipt?>(receipt);
            });
        persistenceService.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(acknowledge.Task);
        var mediator = Substitute.For<IGameMediator>();
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(session, CancellationToken.None).Returns(Task.FromResult(true));
        var logout = new CharacterLogoutService(
            logoutState,
            characterService,
            new ImmediateTaskScheduler(),
            mediator,
            persistenceState,
            persistenceService,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        var service = CreateAuthenticationService(
            characterService,
            gameSessionService,
            CreateContextAccessor(character, session),
            mediator: mediator,
            characterLogoutService: logout);

        var signOutTask = service.SignOutAsync();
        await persistenceStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));
        await Task.Yield();

        await persistenceService.Received(1).PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        Assert.IsFalse(persistenceCancellation.CanBeCanceled);
        await gameSessionService.DidNotReceive().RemoveSession(session, CancellationToken.None);
        Assert.IsFalse(signOutTask.IsCompleted);

        acknowledge.TrySetResult(CharacterPersistenceOutcome.Committed);
        await signOutTask;

        await gameSessionService.Received(1).RemoveSession(session, CancellationToken.None);
        _ = mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task SignOutAsync_WithRealLogoutOwner_CapturesDetachesPersistsAcknowledgesAndReleasesOnce()
    {
        var (character, session, characterService, persistenceState, state) = CreateWorldSignOutSubject();
        var mediator = Substitute.For<IGameMediator>();
        var receipt = CreateReceipt(character);
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        persistenceService.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistenceService.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(session, CancellationToken.None).Returns(Task.FromResult(true));
        var logoutService = new CharacterLogoutService(
            state,
            characterService,
            new ImmediateTaskScheduler(),
            mediator,
            persistenceState,
            persistenceService,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        var service = CreateAuthenticationService(
            Substitute.For<ICharacterService>(),
            gameSessionService,
            CreateContextAccessor(character, session, CreateAuthenticationProperties(42)),
            mediator: mediator,
            characterLogoutService: logoutService);

        await service.SignOutAsync();

        characterService.Received(1).Remove(character);
        character.Received(1).Destroy();
        await persistenceService.Received(1).PersistAsync(
            42,
            7L,
            Arg.Is<CharacterModel>(value => value.SnapshotRevision == 1),
            true,
            Arg.Any<CancellationToken>());
        await persistenceService.Received(1).WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>());
        await gameSessionService.Received(1).RemoveSession(session, CancellationToken.None);
        Assert.IsFalse(state.IsPending(42));
        _ = mediator.Received(1).SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task SignOutAsync_PersistsBeforeReleasingSession()
    {
        var order = new List<string>();
        var (character, session, characterService, persistenceState, logoutState) = CreateWorldSignOutSubject();
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        var receipt = CreateReceipt(character);
        persistenceService.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                order.Add("persist");
                return Task.FromResult<CharacterPersistenceReceipt?>(receipt);
            });
        persistenceService.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                order.Add("acknowledge");
                return Task.FromResult(CharacterPersistenceOutcome.Committed);
            });
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(session, CancellationToken.None)
            .Returns(_ =>
            {
                order.Add("release");
                return Task.FromResult(true);
            });
        var logout = new CharacterLogoutService(
            logoutState,
            characterService,
            new ImmediateTaskScheduler(),
            Substitute.For<IGameMediator>(),
            persistenceState,
            persistenceService,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        var service = CreateAuthenticationService(
            characterService,
            gameSessionService,
            CreateContextAccessor(character, session),
            characterLogoutService: logout);

        await service.SignOutAsync();

        CollectionAssert.AreEqual(new[] { "persist", "acknowledge", "release" }, order);
    }

    [TestMethod]
    public async Task SignOutAsync_WhenLogoutAlreadyHasReceipt_ReusesReceiptWithoutForcedRepersist()
    {
        var (character, session, characterService, persistenceState, logoutState) = CreateWorldSignOutSubject();
        var receipt = CreateReceipt(character);
        var start = logoutState.TryBeginLogout(character);
        var snapshot = new CharacterModel { SnapshotRevision = 7 };
        Assert.IsTrue(logoutState.RecordDetachedSnapshot(character, snapshot, start.DetachCompletion!));
        Assert.IsTrue(logoutState.TryClaimAfterDetach(character, snapshot, out var lease));
        Assert.IsTrue(logoutState.RecordPersistenceReceipt(lease, receipt));
        logoutState.ReleaseClaim(lease);

        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        persistenceService.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Duplicate));
        var gameSessionService = CreateRemovingSessionService(session);
        var logout = CreateLogoutService(logoutState, characterService, persistenceState, persistenceService, gameSessionService);
        var service = CreateAuthenticationService(
            characterService,
            gameSessionService,
            CreateContextAccessor(character, session),
            characterLogoutService: logout);

        await service.SignOutAsync();

        await persistenceService.DidNotReceive().PersistAsync(
            42,
            Arg.Any<long>(),
            Arg.Any<CharacterModel>(),
            true,
            Arg.Any<CancellationToken>());
        await persistenceService.Received(1).WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>());
        await gameSessionService.Received(1).RemoveSession(session, CancellationToken.None);
    }

    [TestMethod]
    public async Task SignOutAsync_WhenPersistenceConflicts_RetainsOwnershipAndDoesNotRetry()
    {
        var (character, session, characterService, persistenceState, logoutState) = CreateWorldSignOutSubject();
        var firstReceipt = new CharacterPersistenceReceipt(42, Guid.NewGuid(), 1);
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        persistenceService.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(firstReceipt));
        persistenceService.WaitForAcknowledgementAsync(firstReceipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Conflict));
        var gameSessionService = CreateRemovingSessionService(session);
        var logout = CreateLogoutService(logoutState, characterService, persistenceState, persistenceService, gameSessionService);
        var service = CreateAuthenticationService(
            characterService,
            gameSessionService,
            CreateContextAccessor(character, session),
            characterLogoutService: logout);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.SignOutAsync());

        await persistenceService.Received(1).PersistAsync(
            42,
            7L,
            Arg.Is<CharacterModel>(snapshot => snapshot.SnapshotRevision == 1),
            true,
            Arg.Any<CancellationToken>());
        await persistenceService.Received(1).WaitForAcknowledgementAsync(firstReceipt, Arg.Any<CancellationToken>());
        await persistenceService.DidNotReceive().PersistAsync(
            42,
            7L,
            Arg.Is<CharacterModel>(snapshot => snapshot.SnapshotRevision == 2),
            true,
            Arg.Any<CancellationToken>());
        await gameSessionService.DidNotReceive().RemoveSession(Arg.Any<IGameSession>(), Arg.Any<CancellationToken>());
        Assert.IsTrue(logoutState.IsPending(42));
        Assert.AreEqual(0, logoutState.GetRecoverableMasterIds().Count);
    }

    [TestMethod]
    public async Task SignOutAsync_WhenSessionReleaseFails_KeepsPendingLogoutForRetry()
    {
        var (character, session, characterService, persistenceState, logoutState) = CreateWorldSignOutSubject();
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        ConfigureSuccessfulPersistence(persistenceService, character);
        var releaseFailure = new InvalidOperationException("Redis is unavailable.");
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(session, CancellationToken.None).Returns(Task.FromException<bool>(releaseFailure));
        var logout = new CharacterLogoutService(
            logoutState,
            characterService,
            new ImmediateTaskScheduler(),
            Substitute.For<IGameMediator>(),
            persistenceState,
            persistenceService,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        var service = CreateAuthenticationService(
            characterService,
            gameSessionService,
            CreateContextAccessor(character, session),
            characterLogoutService: logout);

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => service.SignOutAsync());

        Assert.AreSame(releaseFailure, exception);
        Assert.IsTrue(logoutState.IsPending(42));
        Assert.AreEqual(1, logoutState.GetRecoverableMasterIds().Count);
    }

    [TestMethod]
    public async Task SignOutAsync_WhenSessionCleanupIsQueued_DelegatesCharacterLogoutToLogoutService()
    {
        var character = Substitute.For<ICharacter>();
        character.MasterId.Returns(42u);
        var session = Substitute.For<IGameSession>();
        session.ConnectionId.Returns("connection");
        var gameSessionService = Substitute.For<IGameSessionService>();
        var characterLogoutService = Substitute.For<ICharacterLogoutService>();
        var service = CreateAuthenticationService(
            Substitute.For<ICharacterService>(),
            gameSessionService,
            CreateContextAccessor(character, session),
            characterLogoutService: characterLogoutService);

        await service.SignOutAsync();

        await characterLogoutService.Received(1).LogoutAsync(character, Arg.Any<CancellationToken>());
        await gameSessionService.DidNotReceive().RemoveSession(Arg.Any<IGameSession>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task SignOutAsync_WhenTokenRevocationFails_ReleasesSessionClaim()
    {
        var (character, session, characterService, persistenceState, logoutState) = CreateWorldSignOutSubject();
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        ConfigureSuccessfulPersistence(persistenceService, character);
        var revokeFailure = new InvalidOperationException("Token service is unavailable.");
        var revokeTokenRequestClient = Substitute.For<IRequestClient<RevokeTokenRequestMessage>>();
        revokeTokenRequestClient
            .GetResponse<RevokeTokenResponseMessage>(
                Arg.Any<RevokeTokenRequestMessage>(), Arg.Any<CancellationToken>(), Arg.Any<RequestTimeout>())
            .Returns(Task.FromException<Response<RevokeTokenResponseMessage>>(revokeFailure));
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(session, CancellationToken.None).Returns(Task.FromResult(true));
        var logout = new CharacterLogoutService(
            logoutState,
            characterService,
            new ImmediateTaskScheduler(),
            Substitute.For<IGameMediator>(),
            persistenceState,
            persistenceService,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);
        var contextAccessor = CreateContextAccessor(
            character,
            session,
            new AuthenticationProperties
            {
                ClientId = "world-client",
                AuthorizationId = "authorization-id",
                Claims = new Dictionary<string, object> { [Claims.Subject] = "42" }
            });
        var service = CreateAuthenticationService(
            characterService,
            gameSessionService,
            contextAccessor,
            revokeTokenRequestClient,
            characterLogoutService: logout);

        await service.SignOutAsync();

        await persistenceService.Received(1).PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
        await gameSessionService.Received(1).RemoveSession(session, CancellationToken.None);
        await characterService.DidNotReceive().RemoveAsync(character);
        await revokeTokenRequestClient.Received(1).GetResponse<RevokeTokenResponseMessage>(
            Arg.Is<RevokeTokenRequestMessage>(message => message.AuthorizationId == "authorization-id"),
            Arg.Is<CancellationToken>(token => !token.IsCancellationRequested),
            Arg.Any<RequestTimeout>());
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task SignOutAsync_ReleasesSessionBeforeRevocationCompletes()
    {
        var (character, session, characterService, persistenceState, logoutState) = CreateWorldSignOutSubject();
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        ConfigureSuccessfulPersistence(persistenceService, character);
        var revokeStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var completeRevocation = new TaskCompletionSource<Response<RevokeTokenResponseMessage>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var revokeResponse = Substitute.For<Response<RevokeTokenResponseMessage>>();
        revokeResponse.Message.Returns(new RevokeTokenResponseMessage { Succeeded = true });
        var revokeTokenRequestClient = Substitute.For<IRequestClient<RevokeTokenRequestMessage>>();
        revokeTokenRequestClient
            .GetResponse<RevokeTokenResponseMessage>(
                Arg.Any<RevokeTokenRequestMessage>(),
                Arg.Is<CancellationToken>(token => !token.IsCancellationRequested),
                Arg.Any<RequestTimeout>())
            .Returns(_ =>
            {
                revokeStarted.TrySetResult(true);
                return completeRevocation.Task;
            });
        var gameSessionService = CreateRemovingSessionService(session);
        var logout = CreateLogoutService(logoutState, characterService, persistenceState, persistenceService, gameSessionService);
        var service = CreateAuthenticationService(
            characterService,
            gameSessionService,
            CreateContextAccessor(
                character,
                session,
                new AuthenticationProperties
                {
                    ClientId = "world-client",
                    AuthorizationId = "authorization-id",
                    Claims = new Dictionary<string, object> { [Claims.Subject] = "42" }
                }),
            revokeTokenRequestClient,
            characterLogoutService: logout);

        var signOutTask = service.SignOutAsync();
        await revokeStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        await gameSessionService.Received(1).RemoveSession(session, CancellationToken.None);
        Assert.IsFalse(signOutTask.IsCompleted);

        completeRevocation.TrySetResult(revokeResponse);
        await signOutTask;
    }

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task SignOutAsync_WithOwnedLobbySession_SendsLobbySignOutAndRevokes(bool notificationFaults)
    {
        var session = Substitute.For<IGameSession>();
        session.MasterId.Returns(42u);
        session.ConnectionId.Returns("lobby-a");
        session.SessionGeneration.Returns(3L);
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(session).Returns(Task.FromResult(true));
        var mediator = Substitute.For<IGameMediator>();
        if (notificationFaults)
        {
            mediator.SendAsync(Arg.Any<LobbySignOutCommand>(), Arg.Any<CancellationToken>())
                .Returns(Task.FromException(new InvalidOperationException("consumer failed")));
        }

        var revokeClient = CreateSuccessfulRevokeClient();
        var service = CreateAuthenticationService(
            Substitute.For<ICharacterService>(),
            gameSessionService,
            CreateContextAccessor(
                character: null,
                session: session,
                authenticationProperties: new AuthenticationProperties
                {
                    ClientId = "lobby-client",
                    AuthorizationId = "authorization-id",
                    Claims = new Dictionary<string, object> { [Claims.Subject] = "42" }
                }),
            mediator: mediator,
            revokeTokenRequestClient: revokeClient);

        await service.SignOutAsync();

        _ = mediator.Received(1).SendAsync(
            Arg.Is<LobbySignOutCommand>(message => message.MasterId == 42 && message.SessionGeneration == 3L && message.ConnectionId == "lobby-a"),
            Arg.Any<CancellationToken>());
        await revokeClient.Received(1).GetResponse<RevokeTokenResponseMessage>(
            Arg.Any<RevokeTokenRequestMessage>(), Arg.Any<CancellationToken>(), Arg.Any<RequestTimeout>());
    }

    [TestMethod]
    public async Task SignOutAsync_WhenFailedLobbySignInRetainsAuthenticationWithoutSession_DoesNotPublishLobbySignOut()
    {
        await AssertNoLobbySignOutAsync("lobby-client", Substitute.For<IGameSessionService>());
    }

    [TestMethod]
    public async Task SignOutAsync_WhenFailedWorldSignInRetainsAuthenticationWithoutSession_DoesNotPublishLobbySignOut()
    {
        await AssertNoLobbySignOutAsync("world-client", Substitute.For<IGameSessionService>());
    }

    [TestMethod]
    public async Task SignOutAsync_WhenFailedWorldSignInHasAnotherLobbySession_DoesNotPublishLobbySignOut()
    {
        var existingLobbySession = Substitute.For<IGameSession>();
        existingLobbySession.MasterId.Returns(42u);
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.FindByMasterId(42u).Returns(existingLobbySession);
        await AssertNoLobbySignOutAsync("world-client", gameSessionService);
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task OnDisconnectedAsync_WhenSignOutFails_DoesNotDestroyRegisteredCharacter()
    {
        var character = Substitute.For<ICharacter>();
        var authenticationService = Substitute.For<IAuthenticationService>();
        authenticationService.SignOutAsync().Returns(Task.FromException(new InvalidOperationException("Sign out failed.")));
        var hub = new ConnectionHub(authenticationService, NullLogger<ConnectionHub>.Instance);
        SetContext(hub, CreateContext(character, session: null));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => hub.OnDisconnectedAsync(null));

        character.DidNotReceive().Destroy();
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task OnDisconnectedAsync_WhenSignOutSucceeds_LeavesCleanupToCoordinator()
    {
        var character = Substitute.For<ICharacter>();
        var authenticationService = Substitute.For<IAuthenticationService>();
        authenticationService.SignOutAsync().Returns(Task.CompletedTask);
        var hub = new ConnectionHub(authenticationService, NullLogger<ConnectionHub>.Instance);
        SetContext(hub, CreateContext(character, session: null));

        await hub.OnDisconnectedAsync(null);

        character.DidNotReceive().Destroy();
    }

    private static (
        ICharacter Character,
        IGameSession Session,
        ICharacterService CharacterService,
        CharacterPersistenceState PersistenceState,
        CharacterLogoutState LogoutState) CreateWorldSignOutSubject()
    {
        var character = Substitute.For<ICharacter>();
        character.MasterId.Returns(42u);
        var session = Substitute.For<IGameSession>();
        session.ConnectionId.Returns("connection");
        session.SessionGeneration.Returns(7L);
        character.Session.Returns(session);
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        var serviceProvider = CreateServiceProvider(dehydrationService);
        character.ServiceProvider.Returns(serviceProvider);
        var characterService = Substitute.For<ICharacterService>();
        characterService.Remove(character).Returns(true);
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42, 0, 7L);
        return (character, session, characterService, persistenceState, new CharacterLogoutState());
    }

    private static IGameSessionService CreateRemovingSessionService(IGameSession session)
    {
        var gameSessionService = Substitute.For<IGameSessionService>();
        gameSessionService.RemoveSession(session, CancellationToken.None).Returns(Task.FromResult(true));
        return gameSessionService;
    }

    private static CharacterLogoutService CreateLogoutService(
        CharacterLogoutState logoutState,
        ICharacterService characterService,
        CharacterPersistenceState persistenceState,
        ICharacterPersistenceService persistenceService,
        IGameSessionService gameSessionService,
        IGameMediator? mediator = null) =>
        new(
            logoutState,
            characterService,
            new ImmediateTaskScheduler(),
            mediator ?? Substitute.For<IGameMediator>(),
            persistenceState,
            persistenceService,
            gameSessionService,
            NullLogger<CharacterLogoutService>.Instance);

    private static CharacterPersistenceReceipt CreateReceipt(ICharacter character) =>
        new(character.MasterId, Guid.NewGuid(), 7L);

    private static AuthenticationProperties CreateAuthenticationProperties(uint masterId) =>
        new()
        {
            Claims = new Dictionary<string, object>
            {
                [Claims.Subject] = masterId.ToString()
            }
        };

    private static IServiceProvider CreateServiceProvider(ICharacterDehydrationService dehydrationService)
    {
        var provider = Substitute.For<IServiceProvider>();
        provider.GetService(typeof(ICharacterDehydrationService)).Returns(dehydrationService);
        return provider;
    }

    private static void ConfigureSuccessfulPersistence(
        ICharacterPersistenceService persistenceService,
        ICharacter character)
    {
        var receipt = CreateReceipt(character);
        persistenceService.PersistAsync(42, 7L, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(receipt));
        persistenceService.WaitForAcknowledgementAsync(receipt, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(CharacterPersistenceOutcome.Committed));
    }

    private static AuthenticationService CreateAuthenticationService(
        ICharacterService characterService,
        IGameSessionService gameSessionService,
        IRaidoCallerContextAccessor contextAccessor,
        IRequestClient<RevokeTokenRequestMessage>? revokeTokenRequestClient = null,
        IGameMediator? mediator = null,
        ICharacterLogoutService? characterLogoutService = null) =>
        new(
            NullLogger<AuthenticationService>.Instance,
            characterService,
            characterLogoutService ?? Substitute.For<ICharacterLogoutService>(),
            gameSessionService,
            new WorldSessionAdmissionService(
                NullLogger<WorldSessionAdmissionService>.Instance,
                Substitute.For<AutoMapper.IMapper>(),
                characterService,
                Substitute.For<ICharacterFactory>(),
                Substitute.For<ICharacterHydrationService>(),
                Substitute.For<ICharacterPersistenceLifecycle>(),
                gameSessionService,
                Substitute.For<IRequestClient<HydrateCharacter>>(),
                new ImmediateTaskScheduler(),
                Substitute.For<IGameWorkerExecution>()),
            Substitute.For<IRequestClient<SignInUserRequestMessage>>(),
            Substitute.For<IRequestClient<ValidateExistingAuthenticationRequestMessage>>(),
            Substitute.For<IRequestClient<GetUserInfoRequestMessage>>(),
            revokeTokenRequestClient ?? Substitute.For<IRequestClient<RevokeTokenRequestMessage>>(),
            Substitute.For<IClaimsPrincipalFactory>(),
            contextAccessor,
            mediator ?? Substitute.For<IGameMediator>(),
            new ResiliencePipelineBuilder().Build(),
            new ResiliencePipelineBuilder().Build());

    private static IRaidoCallerContextAccessor CreateContextAccessor(
        ICharacter? character,
        IGameSession? session,
        AuthenticationProperties? authenticationProperties = null)
    {
        var accessor = Substitute.For<IRaidoCallerContextAccessor>();
        var context = CreateContext(character, session, authenticationProperties);
        accessor.Context.Returns(context);
        return accessor;
    }

    private static RaidoCallerContext CreateContext(
        ICharacter? character,
        IGameSession? session,
        AuthenticationProperties? authenticationProperties = null)
    {
        var context = Substitute.For<RaidoCallerContext>();
        var features = new FeatureCollection();
        if (character is not null)
        {
            features.Set<ICharacterFeature>(new CharacterFeature { Character = character });
        }

        if (authenticationProperties != null)
        {
            features.Set<IAuthenticationFeature>(new AuthenticationFeature
            {
                AuthenticationProperties = authenticationProperties
            });
        }

        if (session != null)
        {
            features.Set<Features.ISessionFeature>(new SessionFeature { Session = session });
        }

        context.Features.Returns(features);
        return context;
    }

    private static async Task AssertNoLobbySignOutAsync(string clientId, IGameSessionService gameSessionService)
    {
        var mediator = Substitute.For<IGameMediator>();
        var service = CreateAuthenticationService(
            Substitute.For<ICharacterService>(),
            gameSessionService,
            CreateContextAccessor(
                character: null,
                session: null,
                authenticationProperties: new AuthenticationProperties
                {
                    ClientId = clientId,
                    AuthorizationId = "authorization-id",
                    Claims = new Dictionary<string, object> { [Claims.Subject] = "42" }
                }),
            mediator: mediator,
            revokeTokenRequestClient: CreateSuccessfulRevokeClient());

        await service.SignOutAsync();

        _ = mediator.DidNotReceive().SendAsync(Arg.Any<LobbySignOutCommand>(), Arg.Any<CancellationToken>());
    }

    private static IRequestClient<RevokeTokenRequestMessage> CreateSuccessfulRevokeClient()
    {
        var response = Substitute.For<Response<RevokeTokenResponseMessage>>();
        var message = new RevokeTokenResponseMessage { Succeeded = true };
        response.Message.Returns(message);
        ((Response)response).Message.Returns(message);
        var client = Substitute.For<IRequestClient<RevokeTokenRequestMessage>>();
        client
            .GetResponse<RevokeTokenResponseMessage>(
                Arg.Any<RevokeTokenRequestMessage>(), Arg.Any<CancellationToken>(), Arg.Any<RequestTimeout>())
            .Returns(Task.FromResult(response));
        return client;
    }

    private static void SetContext(RaidoHub hub, RaidoCallerContext context) =>
        typeof(RaidoHub)
            .GetProperty(nameof(RaidoHub.Context), BindingFlags.Instance | BindingFlags.Public)!
            .SetValue(hub, context);

    private sealed class ImmediateTaskScheduler : IRsTaskService
    {
        public void Schedule(ITaskItem action) => action.Tick();
        public void Tick() { }
    }
}
