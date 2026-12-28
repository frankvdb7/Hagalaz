using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Services.GameWorld.Factories;
using Hagalaz.Services.GameWorld.Model;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Store;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class GameSessionServiceTests
{
    [TestMethod]
    public void GameSessionFactory_CreateLobbySession_IsNotWorldSession()
    {
        var factory = new GameSessionFactory(Substitute.For<Raido.Server.IRaidoHubLifetimeManager>());

        var lobbySession = factory.Create(42, "lobby-connection", 1);
        var worldSession = factory.CreateWorld(42, "world-connection", 2);

        Assert.IsFalse(lobbySession is IGameWorldSession);
        Assert.AreEqual(1L, lobbySession.SessionGeneration);
        Assert.IsInstanceOfType<IGameWorldSession>(worldSession);
        Assert.AreEqual(2L, worldSession.SessionGeneration);
    }

    [TestMethod]
    public async Task AddSession_UsesAllocatedSessionGeneration()
    {
        var claims = Substitute.For<IGameSessionClaimStore>();
        claims.AllocateSessionGenerationAsync(42, Arg.Any<CancellationToken>()).Returns(Task.FromResult(11L));
        claims.TryClaimAsync(42, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        var factory = Substitute.For<IGameSessionFactory>();
        var session = Substitute.For<IGameSession>();
        session.SessionClaimId.Returns("lobby-claim");
        factory.Create(42, "connection", 11L).Returns(session);
        var store = new GameSessionStore();
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        var result = await service.AddSession(42, "connection");

        Assert.IsTrue(result.Created);
        factory.Received(1).Create(42, "connection", 11L);
        session.Received().ClaimLeaseValidUntil = Arg.Is<DateTimeOffset>(value =>
            value > DateTimeOffset.UtcNow + GameSessionClaimOptions.LeaseDuration - TimeSpan.FromSeconds(5) &&
            value < DateTimeOffset.UtcNow + GameSessionClaimOptions.LeaseDuration + TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task TryAddWorldSession_WhenPreviousClaimLookupCanceledAfterReservation_RemovesPendingReservation()
    {
        using var cts = new CancellationTokenSource();
        var token = cts.Token;
        var sessions = Substitute.For<IGameSessionStore>();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var factory = Substitute.For<IGameSessionFactory>();
        var worldSession = Substitute.For<IGameWorldSession>();
        worldSession.MasterId.Returns(42u);
        worldSession.ConnectionId.Returns("world-connection");
        worldSession.SessionClaimId.Returns("world-claim");

#pragma warning disable CA2012 // NSubstitute configures ValueTask-returning members through the call specification.
        sessions.FindByMasterId(42u, token).Returns(ValueTask.FromResult<IGameSession?>(null));
        claims.AllocateSessionGenerationAsync(42u, token).Returns(Task.FromResult(5L));
        factory.CreateWorld(42u, "world-connection", 5L).Returns(worldSession);
        sessions.TryReserveWorldSession(worldSession, "lobby-claim", token).Returns(ValueTask.FromResult(true));
        sessions.FindPendingWorldSessionPreviousClaimId(worldSession, token)
            .Returns(_ =>
            {
                cts.Cancel();
                return ValueTask.FromCanceled<string?>(token);
            });
        sessions.TryRemovePendingWorldSession(worldSession, CancellationToken.None).Returns(ValueTask.FromResult(true));
#pragma warning restore CA2012

        var service = GameSessionTestDependencies.CreateService(
            sessions, Substitute.For<IGameSessionAbortState>(), factory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        await Assert.ThrowsExactlyAsync<TaskCanceledException>(() =>
            service.TryAddWorldSession(42u, "world-connection", "lobby-claim", token));

#pragma warning disable CA2012 // NSubstitute verifies ValueTask-returning members through the call specification.
        await sessions.Received(1).TryRemovePendingWorldSession(worldSession, CancellationToken.None);
#pragma warning restore CA2012
    }

    [TestMethod]
    public async Task GameSessionStore_PendingAbortBlocksConnectionIdReuse()
    {
        var store = new GameSessionStore();
        var retainedSession = CreateLobbySession(42, "reused-connection");
        var replacementLobbySession = CreateLobbySession(43, "reused-connection");
        var replacementWorldSession = CreateSession(43, "reused-connection", "replacement-claim");

        Assert.IsTrue(await store.TryAdd(retainedSession));
        Assert.IsTrue(await store.TryMoveToPendingAbort(retainedSession));

        Assert.IsFalse(await store.TryAdd(replacementLobbySession));
        Assert.IsFalse(await store.TryReserveWorldSession(replacementWorldSession, null));
        Assert.IsFalse(await store.TryMoveToPendingAbort(replacementLobbySession));
        Assert.AreEqual(1, (await store.FindSessionsPendingAbort()).Count);
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task GameSessionStore_MoveToPendingAbort_IsAtomicWithConnectionIdReuse()
    {
        var store = new GameSessionStore();
        var retainedSession = Substitute.For<IGameSession>();
        var connectionReadStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseConnectionRead = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blockConnectionRead = false;
        retainedSession.MasterId.Returns(42u);
        retainedSession.ConnectionId.Returns(_ =>
        {
            if (blockConnectionRead)
            {
                connectionReadStarted.TrySetResult();
                releaseConnectionRead.Task.GetAwaiter().GetResult();
            }

            return "reused-connection";
        });

        var replacementSession = CreateLobbySession(43, "reused-connection");
        Assert.IsTrue(await store.TryAdd(retainedSession));
        blockConnectionRead = true;

        var moveTask = Task.Factory.StartNew(
                async () => await store.TryMoveToPendingAbort(retainedSession),
                CancellationToken.None,
                TaskCreationOptions.LongRunning,
                TaskScheduler.Default)
            .Unwrap();
        await connectionReadStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));

        var addTask = store.TryAdd(replacementSession).AsTask();
        Assert.IsFalse(addTask.IsCompleted);

        releaseConnectionRead.TrySetResult();
        Assert.IsTrue(await moveTask);
        Assert.IsFalse(await addTask);
        Assert.AreEqual(1, (await store.FindSessionsPendingAbort()).Count);
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task GameSessionStore_PendingAbortProcessing_AllowsOnlyOneCoordinatorToClaimReservation()
    {
        var store = new GameSessionStore();
        var session = CreateLobbySession(42, "pending-abort-connection");

        Assert.IsTrue(await store.TryAdd(session));
        Assert.IsTrue(await store.TryMoveToPendingAbort(session));

        using var startGate = new Barrier(2);
        var firstTask = Task.Run(async () =>
        {
            startGate.SignalAndWait();
            return await store.TryBeginPendingSessionAbort(session);
        });
        var secondTask = Task.Run(async () =>
        {
            startGate.SignalAndWait();
            return await store.TryBeginPendingSessionAbort(session);
        });

        await Task.WhenAll(firstTask, secondTask);

        Assert.AreNotEqual(firstTask.Result, secondTask.Result);
        Assert.IsTrue(firstTask.Result || secondTask.Result);
        Assert.IsTrue(await store.TryRemovePendingSessionAbort(session));
        Assert.AreEqual(0, (await store.FindSessionsPendingAbort()).Count);
    }

    [TestMethod]
    public async Task GameSessionStore_ReleasedAbortProcessing_CanBeReclaimed()
    {
        var store = new GameSessionStore();
        var session = CreateLobbySession(42, "expired-abort-connection");

        Assert.IsTrue(await store.TryAdd(session));
        Assert.IsTrue(await store.TryMoveToPendingAbort(session));

        Assert.IsTrue(await store.TryBeginPendingSessionAbort(session));
        Assert.IsTrue(await store.TryReleasePendingSessionAbort(session));

        Assert.IsTrue(await store.TryBeginPendingSessionAbort(session));
        Assert.IsTrue(await store.TryRemovePendingSessionAbort(session));
        Assert.AreEqual(0, (await store.FindSessionsPendingAbort()).Count);
    }

    [TestMethod]
    public async Task GameSessionStore_PendingAbortProcessingRequiresExactSessionIdentity()
    {
        var store = new GameSessionStore();
        var session = CreateLobbySession(42, "exact-abort-connection");
        var differentSession = CreateLobbySession(42, session.ConnectionId);

        Assert.IsTrue(await store.TryAdd(session));
        Assert.IsTrue(await store.TryMoveToPendingAbort(session));
        Assert.IsFalse(await store.TryBeginPendingSessionAbort(differentSession));
        Assert.IsFalse(await store.TryRemovePendingSessionAbort(differentSession));
        Assert.IsFalse(await store.TryReleasePendingSessionAbort(differentSession));

        Assert.IsTrue(await store.TryBeginPendingSessionAbort(session));
        Assert.IsTrue(await store.TryRemovePendingSessionAbort(session));
    }

    [TestMethod]
    public async Task AbortCoordinator_LeavesExactPendingSessionUntilSignOutAcknowledgesIt()
    {
        var store = new GameSessionStore();
        var session = CreateLobbySession(42, "abort-connection");
        Assert.IsTrue(await store.TryAdd(session));
        Assert.IsTrue(await store.TryMoveToPendingAbort(session));

        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var coordinator = CreateAbortCoordinator(store, terminator);

        Assert.IsTrue(await coordinator.AbortPendingSessionAsync(session, CancellationToken.None));
        Assert.AreEqual(1, (await store.FindSessionsPendingAbort()).Count);

        Assert.IsTrue(await store.TryRemovePendingSessionAbort(session));
        Assert.AreEqual(0, (await store.FindSessionsPendingAbort()).Count);
        terminator.Received(1).Abort(session);
    }

    [TestMethod]
    public async Task TryAddWorldSession_ConcurrentWorlds_OnlyOneClaimsAccount()
    {
        var claims = new BarrierGameSessionClaimStore();
        var first = CreateService(claims, 42, "connection-1", "claim-1");
        var second = CreateService(claims, 42, "connection-2", "claim-2");

        var registrationsTask = Task.WhenAll(
            first.TryAddWorldSession(42, "connection-1"),
            second.TryAddWorldSession(42, "connection-2"));
        await claims.WaitForBothClaimAttemptsAsync();
        claims.ReleaseClaimAttempts();
        var registrations = await registrationsTask;

        Assert.AreEqual(1, registrations.Count(registration => registration.Created));
        Assert.AreEqual(1, claims.Count);
        Assert.AreEqual(2, claims.TryClaimAttempts);
    }

    [TestMethod]
    public async Task TryAddWorldSession_DifferentAccounts_CanClaimConcurrently()
    {
        var claims = new BarrierGameSessionClaimStore();
        var first = CreateService(claims, 42, "connection-1", "claim-1");
        var second = CreateService(claims, 43, "connection-2", "claim-2");

        var registrationsTask = Task.WhenAll(
            first.TryAddWorldSession(42, "connection-1"),
            second.TryAddWorldSession(43, "connection-2"));
        await claims.WaitForBothClaimAttemptsAsync();
        claims.ReleaseClaimAttempts();
        var registrations = await registrationsTask;

        Assert.IsTrue(registrations[0].Created);
        Assert.IsTrue(registrations[1].Created);
        Assert.AreEqual(2, claims.Count);
        Assert.AreEqual(2, claims.TryClaimAttempts);
    }

    [TestMethod]
    public async Task DetachedSessionClaim_BlocksReplacementAdmissionUntilRecoveryRemovesExactSession()
    {
        var (claims, worldSession, lobbySession, worldService, lobbyService) = CreateWorldAndLobbyServices();

        var worldRegistration = await worldService.TryAddWorldSession(42, "world-connection");
        Assert.IsTrue(await worldService.CommitWorldSession(worldRegistration.Session!));

        var lobbyRegistration = await lobbyService.AddSession(42, "lobby-connection");

        Assert.IsFalse(lobbyRegistration.Created);
        Assert.IsNull(await lobbyService.FindByMasterId(42));
        Assert.AreSame(worldSession, await worldService.FindByMasterId(42));
        Assert.AreEqual("world-claim", claims.Get(42));

        // The old store entry and distributed claim intentionally remain while
        // the detached character's final persistence is unresolved.
        Assert.IsTrue(await worldService.RemoveSession(worldSession));
        var recoveredRegistration = await lobbyService.AddSession(42, "lobby-connection");

        Assert.IsTrue(recoveredRegistration.Created);
        Assert.AreSame(lobbySession, recoveredRegistration.Session);
        Assert.AreEqual(lobbySession.SessionClaimId, claims.Get(42));
    }

    [TestMethod]
    public async Task AddSession_OnAnotherGameWorld_SucceedsAfterWorldOwnershipIsReleased()
    {
        var (claims, worldSession, lobbySession, worldService, lobbyService) = CreateWorldAndLobbyServices();

        var worldRegistration = await worldService.TryAddWorldSession(42, "world-connection");
        Assert.IsTrue(await worldService.CommitWorldSession(worldRegistration.Session!));
        var worldGeneration = worldSession.SessionGeneration;

        Assert.IsTrue(await worldService.RemoveSession(worldSession));
        var lobbyRegistration = await lobbyService.AddSession(42, "lobby-connection");

        Assert.IsTrue(lobbyRegistration.Created);
        Assert.IsTrue(lobbyRegistration.Session.SessionGeneration > worldGeneration);
        Assert.AreEqual(lobbySession.SessionClaimId, claims.Get(42));
    }

    [TestMethod]
    public async Task AddSession_OnTwoGameWorlds_AdmitsOnlyOneLobbyOwner()
    {
        var claims = new InMemoryGameSessionClaimStore();
        var firstStore = new GameSessionStore();
        var secondStore = new GameSessionStore();
        var firstFactory = Substitute.For<IGameSessionFactory>();
        var secondFactory = Substitute.For<IGameSessionFactory>();
        var firstSession = CreateLobbySession(42, "lobby-a");
        var secondSession = CreateLobbySession(42, "lobby-b");
        firstFactory.Create(42, "lobby-a", Arg.Any<long>()).Returns(firstSession);
        secondFactory.Create(42, "lobby-b", Arg.Any<long>()).Returns(secondSession);
        var first = GameSessionTestDependencies.CreateService(
            firstStore, firstStore, firstFactory, claims, Substitute.For<IGameSessionConnectionTerminator>());
        var second = GameSessionTestDependencies.CreateService(
            secondStore, secondStore, secondFactory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        var registrations = await Task.WhenAll(
            first.AddSession(42, "lobby-a"),
            second.AddSession(42, "lobby-b"));

        Assert.AreEqual(1, registrations.Count(registration => registration.Created));
        Assert.AreEqual(1, (await firstStore.FindAll()).Count + (await secondStore.FindAll()).Count);
    }

    [TestMethod]
    public async Task AddSession_WhenAdmissionFailsAndClaimReleaseThrows_RetainsExactCleanupWithoutRemovingNewOwner()
    {
        var store = new GameSessionStore();
        var claims = new LobbyAdmissionReleaseFailureClaimStore();
        var existingSession = CreateLobbySession(42, "existing-connection");
        existingSession.SessionClaimId.Returns("newer-owner");
        var rejectedSession = CreateLobbySession(42, "rejected-connection");
        var factory = Substitute.For<IGameSessionFactory>();
        factory.Create(42, "rejected-connection", Arg.Any<long>()).Returns(rejectedSession);
        Assert.IsTrue(await store.TryAdd(existingSession));
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        var registration = await service.AddSession(42, "rejected-connection");

        Assert.IsFalse(registration.Created);
        var pendingCleanup = await store.FindSessionsPendingCleanup();
        Assert.AreEqual(1, pendingCleanup.Count);
        Assert.AreSame(rejectedSession, pendingCleanup.Single());
        claims.Replace(42, existingSession.SessionClaimId);

        var leaseService = GameSessionTestDependencies.CreateLeaseService(
            store, store, claims, Substitute.For<IGameSessionConnectionTerminator>());
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.AreEqual(existingSession.SessionClaimId, claims.Get(42));
        Assert.AreEqual(0, (await store.FindSessionsPendingCleanup()).Count);
        Assert.AreSame(existingSession, await store.FindByMasterId(42));
    }

    [TestMethod]
    public async Task CommitWorldSession_OnAnotherGameWorld_ReplacesExactLobbyClaim()
    {
        var claims = new InMemoryGameSessionClaimStore();
        var lobbyStore = new GameSessionStore();
        var worldStore = new GameSessionStore();
        var lobbyFactory = Substitute.For<IGameSessionFactory>();
        var worldFactory = Substitute.For<IGameSessionFactory>();
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        var worldSession = CreateSession(42, "world-connection", "world-claim");
        lobbyFactory.Create(42, "lobby-connection", Arg.Any<long>()).Returns(lobbySession);
        worldFactory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(worldSession);
        var lobbyService = GameSessionTestDependencies.CreateService(
            lobbyStore, lobbyStore, lobbyFactory, claims, Substitute.For<IGameSessionConnectionTerminator>());
        var worldService = GameSessionTestDependencies.CreateService(
            worldStore, worldStore, worldFactory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        Assert.IsTrue((await lobbyService.AddSession(42, "lobby-connection")).Created);
        var worldRegistration = await worldService.TryAddWorldSession(
            42,
            "world-connection",
            lobbySession.SessionClaimId);

        Assert.IsTrue(worldRegistration.Created);
        Assert.AreEqual(lobbySession.SessionClaimId, claims.Get(42));
        Assert.IsTrue(await worldService.CommitWorldSession(worldSession));
        Assert.AreEqual(worldSession.SessionClaimId, claims.Get(42));
        Assert.AreSame(worldSession, await worldService.FindByMasterId(42));
        Assert.AreSame(lobbySession, await lobbyService.FindByMasterId(42));
        worldSession.Received().ClaimLeaseValidUntil = Arg.Is<DateTimeOffset>(value =>
            value > DateTimeOffset.UtcNow + GameSessionClaimOptions.LeaseDuration - TimeSpan.FromSeconds(5) &&
            value < DateTimeOffset.UtcNow + GameSessionClaimOptions.LeaseDuration + TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task CommitWorldSession_WithStaleCrossWorldLobbyClaim_DoesNotReplaceCurrentOwner()
    {
        var claims = new InMemoryGameSessionClaimStore();
        var worldStore = new GameSessionStore();
        var worldFactory = Substitute.For<IGameSessionFactory>();
        var staleWorldSession = CreateSession(42, "world-connection", "world-claim");
        worldFactory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(staleWorldSession);
        var worldService = GameSessionTestDependencies.CreateService(
            worldStore, worldStore, worldFactory, claims, Substitute.For<IGameSessionConnectionTerminator>());
        claims.Replace(42, "current-owner");

        var registration = await worldService.TryAddWorldSession(42, "world-connection", "stale-lobby-claim");

        Assert.IsTrue(registration.Created);
        Assert.IsFalse(await worldService.CommitWorldSession(staleWorldSession));
        Assert.AreEqual("current-owner", claims.Get(42));
        Assert.IsNull(await worldService.FindByMasterId(42));
        Assert.AreEqual(0, (await worldStore.FindAll()).Count);
    }

    [TestMethod]
    public async Task TryAddWorldSession_WithoutLobbyHandoffCannotStealRemoteLobbyClaim()
    {
        var claims = new InMemoryGameSessionClaimStore();
        var lobbyStore = new GameSessionStore();
        var worldStore = new GameSessionStore();
        var lobbyFactory = Substitute.For<IGameSessionFactory>();
        var worldFactory = Substitute.For<IGameSessionFactory>();
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        var worldSession = CreateSession(42, "world-connection", "world-claim");
        lobbyFactory.Create(42, "lobby-connection", Arg.Any<long>()).Returns(lobbySession);
        worldFactory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(worldSession);
        var lobbyService = GameSessionTestDependencies.CreateService(
            lobbyStore, lobbyStore, lobbyFactory, claims, Substitute.For<IGameSessionConnectionTerminator>());
        var worldService = GameSessionTestDependencies.CreateService(
            worldStore, worldStore, worldFactory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        Assert.IsTrue((await lobbyService.AddSession(42, "lobby-connection")).Created);
        var registration = await worldService.TryAddWorldSession(42, "world-connection");

        Assert.IsFalse(registration.Created);
        Assert.AreEqual(lobbySession.SessionClaimId, claims.Get(42));
        Assert.IsNull(await worldService.FindByMasterId(42));
    }

    [TestMethod]
    public async Task TryAddWorldSession_WithClaimedLobbySession_DefersClaimTransferUntilCommit()
    {
        var claims = Substitute.For<IGameSessionClaimStore>();
        claims.TryClaimAsync(42, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));
        claims.ExecuteIfOwnerAndReplaceAsync(
                42,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.Arg<Func<CancellationToken, Task<bool>>>()!(CancellationToken.None));
        var factory = Substitute.For<IGameSessionFactory>();
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        var worldSession = CreateSession(42, "world-connection", "world-claim");
        factory.Create(42, "lobby-connection", Arg.Any<long>()).Returns(lobbySession);
        factory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(worldSession);
        var store = new GameSessionStore();
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        Assert.IsTrue((await service.AddSession(42, "lobby-connection")).Created);

        var registration = await service.TryAddWorldSession(42, "world-connection");

        Assert.IsTrue(registration.Created);
        Assert.AreSame(lobbySession, await service.FindByMasterId(42));
        await claims.DidNotReceive().TryClaimAsync(42, "world-claim", Arg.Any<CancellationToken>());
        Assert.IsTrue(await service.CommitWorldSession(registration.Session!));
        await claims.Received(1).ExecuteIfOwnerAndReplaceAsync(
            42,
            lobbySession.SessionClaimId,
            "world-claim",
            Arg.Any<Func<CancellationToken, Task<bool>>>(),
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task TryAddWorldSession_SameWorldAttemptsAreSerializedByClaim()
    {
        var claims = new BarrierGameSessionClaimStore();
        var factory = Substitute.For<IGameSessionFactory>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var firstSession = CreateSession(42, "connection-1", "claim-1");
        var secondSession = CreateSession(42, "connection-2", "claim-2");
        factory.CreateWorld(42, "connection-1", Arg.Any<long>()).Returns(firstSession);
        factory.CreateWorld(42, "connection-2", Arg.Any<long>()).Returns(secondSession);
        var store = new GameSessionStore();
        var service = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);

        var registrationsTask = Task.WhenAll(
            service.TryAddWorldSession(42, "connection-1"),
            service.TryAddWorldSession(42, "connection-2"));
        await claims.WaitForBothClaimAttemptsAsync();
        claims.ReleaseClaimAttempts();
        var registrations = await registrationsTask;

        Assert.AreEqual(1, registrations.Count(registration => registration.Created));
        Assert.AreEqual(1, claims.Count);
        Assert.AreEqual(2, claims.TryClaimAttempts);
        await service.CommitWorldSession(registrations.Single(registration => registration.Created).Session!);
        var activeSession = await service.FindByMasterId(42);
        Assert.IsNotNull(activeSession);
    }

    [TestMethod]
    public async Task CommitWorldSession_SameConnectionDoesNotAbortPromotedSession()
    {
        var claims = new InMemoryGameSessionClaimStore();
        var factory = Substitute.For<IGameSessionFactory>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var lobbySession = CreateLobbySession(42, "shared-connection");
        var worldSession = CreateSession(42, "shared-connection", "world-claim");
        factory.Create(42, "shared-connection", Arg.Any<long>()).Returns(lobbySession);
        factory.CreateWorld(42, "shared-connection", Arg.Any<long>()).Returns(worldSession);
        var store = new GameSessionStore();
        var service = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);

        var lobbyRegistration = await service.AddSession(42, "shared-connection");
        var worldRegistration = await service.TryAddWorldSession(42, "shared-connection");

        Assert.IsTrue(lobbyRegistration.Created);
        Assert.IsTrue(worldRegistration.Created);
        Assert.IsTrue(await service.CommitWorldSession(worldSession));
        terminator.DidNotReceive().Abort(Arg.Any<IGameSession>());
        Assert.AreSame(worldSession, await service.FindByMasterId(42));
    }

    [TestMethod]
    public async Task CommitWorldSession_WhenClaimExpiresBeforeCommit_DoesNotPromoteSession()
    {
        var store = new GameSessionStore();
        var claims = new InMemoryGameSessionClaimStore();
        var factory = Substitute.For<IGameSessionFactory>();
        var session = CreateSession(42, "world-connection", "world-claim");
        factory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(session);
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        var registration = await service.TryAddWorldSession(42, "world-connection");
        Assert.IsTrue(registration.Created);

        claims.Replace(42, "other-world-claim");

        Assert.IsFalse(await service.CommitWorldSession(session));
        Assert.IsNull(await service.FindByMasterId(42));
        Assert.AreEqual(0, (await store.FindAll()).Count);

        Assert.IsFalse(await service.RemoveSession(session));
        Assert.AreEqual(0, (await store.FindAll()).Count);
        Assert.AreEqual(0, (await store.FindSessionsPendingCleanup()).OfType<IGameWorldSession>().Count());
    }

    [TestMethod]
    public async Task CommitWorldSession_WhenExactClaimReleaseThrows_RetainsPendingCleanup()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var factory = Substitute.For<IGameSessionFactory>();
        var staleWorldSession = CreateSession(42, "world-connection", "world-claim");
        var winningWorldSession = CreateSession(42, "winning-world-connection", "winning-world-claim");
        factory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(staleWorldSession);
        factory.CreateWorld(42, "winning-world-connection", Arg.Any<long>()).Returns(winningWorldSession);
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var abortCoordinator = CreateAbortCoordinator(store, terminator);
        var service = new GameSessionService(store, factory, claims, NullLogger<GameSessionService>.Instance, abortCoordinator);
        claims.TryClaimAsync(42, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        var staleRegistration = await service.TryAddWorldSession(42, "world-connection");
        var winningRegistration = await service.TryAddWorldSession(42, "winning-world-connection");
        Assert.IsTrue(staleRegistration.Created);
        Assert.IsTrue(winningRegistration.Created);
        claims.ExecuteIfOwnerAsync(
                Arg.Any<uint>(),
                Arg.Any<string>(),
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.Arg<Func<CancellationToken, Task<bool>>>()!(CancellationToken.None));
        var releaseFailure = new InvalidOperationException("Claim store unavailable.");
        claims.ReleaseAsync(42, "world-claim", CancellationToken.None)
            .Returns(Task.FromException<bool>(releaseFailure));

        Assert.IsTrue(await service.CommitWorldSession(winningWorldSession));
        Assert.IsFalse(await service.CommitWorldSession(staleWorldSession));
        Assert.AreSame(winningWorldSession, await service.FindByMasterId(42));
        Assert.AreEqual(1, (await store.FindAll()).Count);
        Assert.AreEqual(1, (await store.FindSessionsPendingCleanup()).OfType<IGameWorldSession>().Count());
        await claims.Received(1).ReleaseAsync(42, "world-claim", CancellationToken.None);
    }

    [TestMethod]
    public async Task CommitWorldSession_WhenClaimReleaseThrows_RetainsExactOwnerCleanup()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var factory = Substitute.For<IGameSessionFactory>();
        var session = CreateSession(42, "world-connection", "world-claim");
        factory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(session);
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var abortCoordinator = CreateAbortCoordinator(store, terminator);
        var service = new GameSessionService(store, factory, claims, NullLogger<GameSessionService>.Instance, abortCoordinator);
        claims.TryClaimAsync(42, "world-claim", Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        var releaseFailure = new InvalidOperationException("Claim store unavailable.");
        claims.ReleaseAsync(42, "world-claim", CancellationToken.None)
            .Returns(Task.FromException<bool>(releaseFailure));
        await service.TryAddWorldSession(42, "world-connection");
        claims.ExecuteIfOwnerAsync(
                42,
                "world-claim",
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));

        Assert.IsFalse(await service.CommitWorldSession(session));
        Assert.AreEqual(1, (await store.FindSessionsPendingCleanup()).OfType<IGameWorldSession>().Count());
        Assert.AreEqual(0, (await store.FindAll()).Count);
    }

    [TestMethod]
    public async Task RemoveSession_WhenClaimReleaseThrows_RetainsExactOwnerCleanup()
    {
        var claims = Substitute.For<IGameSessionClaimStore>();
        var factory = Substitute.For<IGameSessionFactory>();
        var session = CreateSession(42, "world-connection", "world-claim");
        factory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(session);
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var store = new GameSessionStore();
        var abortCoordinator = CreateAbortCoordinator(store, terminator);
        var service = new GameSessionService(store, factory, claims, NullLogger<GameSessionService>.Instance, abortCoordinator);
        claims.TryClaimAsync(42, "world-claim", Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        Assert.IsTrue((await service.TryAddWorldSession(42, "world-connection")).Created);
        claims.ExecuteIfOwnerAsync(
                42,
                "world-claim",
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>())
            .Returns(callInfo => callInfo.Arg<Func<CancellationToken, Task<bool>>>()!(CancellationToken.None));
        Assert.IsTrue(await service.CommitWorldSession(session));
        claims.ReleaseAsync(42, "world-claim", Arg.Any<CancellationToken>())
            .Returns(Task.FromException<bool>(new InvalidOperationException("Claim store unavailable.")));

        Assert.IsTrue(await service.RemoveSession(session));
        Assert.AreEqual(1, (await store.FindSessionsPendingCleanup()).OfType<IGameWorldSession>().Count());
        Assert.IsNull(await service.FindByMasterId(42));
    }

    [TestMethod]
    public async Task RemoveSession_WhenLobbyClaimReleaseThrows_SecondRemovalPreservesCleanup()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var factory = Substitute.For<IGameSessionFactory>();
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        factory.Create(42, "lobby-connection", Arg.Any<long>()).Returns(lobbySession);
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());
        claims.TryClaimAsync(42, lobbySession.SessionClaimId, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        claims.ReleaseAsync(42, lobbySession.SessionClaimId, Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<bool>(new InvalidOperationException("Claim store unavailable.")),
                Task.FromResult(true));

        Assert.IsTrue((await service.AddSession(42, "lobby-connection")).Created);
        Assert.IsTrue(await service.RemoveSession(lobbySession));
        Assert.IsFalse(await service.RemoveSession(lobbySession));

        var pendingCleanup = await store.FindSessionsPendingCleanup();
        Assert.AreEqual(1, pendingCleanup.Count);
        Assert.AreSame(lobbySession, pendingCleanup.Single());

        var leaseService = GameSessionTestDependencies.CreateLeaseService(
            store, store, claims, Substitute.For<IGameSessionConnectionTerminator>());
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.AreEqual(0, (await store.FindSessionsPendingCleanup()).Count);
        await claims.Received(2).ReleaseAsync(42, lobbySession.SessionClaimId, Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task CommitWorldSession_WhenReplacingAbortThrows_StillCommitsWorldSession()
    {
        var claims = new InMemoryGameSessionClaimStore();
        var factory = Substitute.For<IGameSessionFactory>();
        var terminator = new FailOnceConnectionTerminator();
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        var worldSession = CreateSession(42, "world-connection", "world-claim");
        factory.Create(42, "lobby-connection", Arg.Any<long>()).Returns(lobbySession);
        factory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(worldSession);
        var store = new GameSessionStore();
        var abortCoordinator = CreateAbortCoordinator(store, terminator);
        var service = new GameSessionService(store, factory, claims, NullLogger<GameSessionService>.Instance, abortCoordinator);
        await service.AddSession(42, "lobby-connection");
        var registration = await service.TryAddWorldSession(42, "world-connection");

        Assert.IsTrue(await service.CommitWorldSession(registration.Session!));
        Assert.AreSame(worldSession, await service.FindByMasterId(42));
        Assert.AreEqual(1, terminator.Attempts);
        Assert.AreEqual(1, (await store.FindSessionsPendingAbort()).Count);

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.AreEqual(2, terminator.Attempts);
        Assert.AreSame(lobbySession, terminator.LastAbortedSession);
        Assert.AreEqual(1, (await store.FindSessionsPendingAbort()).Count);
        Assert.IsFalse(await store.TryAdd(CreateLobbySession(43, lobbySession.ConnectionId)));
        Assert.IsTrue(await service.RemoveSession(lobbySession));
        Assert.IsTrue(await store.TryAdd(CreateLobbySession(43, lobbySession.ConnectionId)));
    }

    [TestMethod]
    public async Task CommitWorldSession_WhenAbortFails_LeaseReconciliationClearsReservation()
    {
        var store = new GameSessionStore();
        var claims = new InMemoryGameSessionClaimStore();
        var factory = Substitute.For<IGameSessionFactory>();
        var terminator = new FailOnceConnectionTerminator();
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        var worldSession = CreateSession(42, "world-connection", "world-claim");
        factory.Create(42, "lobby-connection", Arg.Any<long>()).Returns(lobbySession);
        factory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(worldSession);
        var abortCoordinator = CreateAbortCoordinator(store, terminator);
        var service = new GameSessionService(store, factory, claims, NullLogger<GameSessionService>.Instance, abortCoordinator);

        await service.AddSession(42, "lobby-connection");
        var registration = await service.TryAddWorldSession(42, "world-connection");

        Assert.IsTrue(await service.CommitWorldSession(registration.Session!));
        Assert.AreEqual(1, (await store.FindSessionsPendingAbort()).Count);
        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);
        Assert.AreSame(lobbySession, terminator.LastAbortedSession);
    }

    [TestMethod]
    public async Task CommitWorldSession_WhenAbortCancelsAfterPromotion_KeepsPromotedSession()
    {
        using var cancellationSource = new CancellationTokenSource();
        var store = new GameSessionStore();
        var claims = new InMemoryGameSessionClaimStore();
        var factory = Substitute.For<IGameSessionFactory>();
        var terminator = new CancelOnceConnectionTerminator(cancellationSource);
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        var worldSession = CreateSession(42, "world-connection", "world-claim");
        factory.Create(42, "lobby-connection", Arg.Any<long>()).Returns(lobbySession);
        factory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(worldSession);
        var service = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);

        await service.AddSession(42, "lobby-connection");
        var registration = await service.TryAddWorldSession(42, "world-connection");

        var committed = await service.CommitWorldSession(registration.Session!, cancellationSource.Token);

        Assert.IsTrue(committed);
        Assert.AreSame(worldSession, await service.FindByMasterId(42));
        Assert.AreEqual(1, (await store.FindSessionsPendingAbort()).Count);

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.AreEqual(2, terminator.Attempts);
        Assert.AreSame(lobbySession, terminator.LastAbortedSession);
        Assert.AreEqual(1, (await store.FindSessionsPendingAbort()).Count);
    }

    [TestMethod]
    public async Task GameSessionStore_WhenAnotherWorldPromotesFirst_RejectsStalePendingCommit()
    {
        var store = new GameSessionStore();
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        var firstWorldSession = CreateSession(42, "world-connection-1", "world-claim-1");
        var secondWorldSession = CreateSession(42, "world-connection-2", "world-claim-2");

        Assert.IsTrue(await store.TryAdd(lobbySession));
        Assert.IsTrue(await store.TryReserveWorldSession(firstWorldSession, null));
        Assert.IsTrue(await store.TryReserveWorldSession(secondWorldSession, null));

        var firstCommit = await store.TryCommitWorldSession(firstWorldSession);
        Assert.IsTrue(firstCommit.Committed);
        Assert.AreSame(lobbySession, firstCommit.ReplacedSession);

        var staleCommit = await store.TryCommitWorldSession(secondWorldSession);
        Assert.IsFalse(staleCommit.Committed);
        Assert.IsNull(staleCommit.ReplacedSession);
        Assert.AreSame(firstWorldSession, await store.FindByMasterId(42));
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task LeaseService_RenewsActiveSessionBeforeBlockedDeferredCleanup()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var activeSession = CreateSession(42, "active-connection", "active-claim");
        var deferredSession = CreateSession(43, "deferred-connection", "deferred-claim");
        Assert.IsTrue(await store.TryAdd(activeSession));
        Assert.IsTrue(await store.TryReserveWorldSession(deferredSession, null));
        Assert.IsTrue(await store.TryMoveToPendingClaimCleanup(deferredSession));

        var activeRenewed = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseDeferred = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        claims.RenewAsync(42, "active-claim", Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                activeRenewed.TrySetResult(true);
                return Task.FromResult(true);
            });
        claims.ReleaseAsync(43, "deferred-claim", Arg.Any<CancellationToken>())
            .Returns(_ => releaseDeferred.Task);
        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);

        var renewalTask = leaseService.RenewSessionsAsync(CancellationToken.None);
        await activeRenewed.Task.WaitAsync(TimeSpan.FromSeconds(1));
        Assert.IsFalse(renewalTask.IsCompleted);

        releaseDeferred.TrySetResult(true);
        await renewalTask;
        await claims.Received(1).RenewAsync(42, "active-claim", Arg.Any<CancellationToken>());
        Assert.AreEqual(0, (await store.FindSessionsPendingCleanup()).OfType<IGameWorldSession>().Count());
    }

    [TestMethod]
    public async Task CommitWorldSession_WhenLobbyClaimTransferThrows_PreservesLobbySession()
    {
        var claims = Substitute.For<IGameSessionClaimStore>();
        var factory = Substitute.For<IGameSessionFactory>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        var worldSession = CreateSession(42, "world-connection", "world-claim");
        factory.Create(42, "lobby-connection", Arg.Any<long>()).Returns(lobbySession);
        factory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(worldSession);
        var store = new GameSessionStore();
        var service = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);
        var claimFailure = new InvalidOperationException("Redis is unavailable.");
        claims.TryClaimAsync(42, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        claims.ExecuteIfOwnerAndReplaceAsync(
                42,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<bool>(claimFailure));

        await service.AddSession(42, "lobby-connection");
        var registration = await service.TryAddWorldSession(42, "world-connection");
        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.CommitWorldSession(registration.Session!));

        Assert.AreSame(claimFailure, exception);
        Assert.AreSame(lobbySession, await service.FindByMasterId(42));
        terminator.DidNotReceive().Abort(Arg.Any<IGameSession>());
    }

    [TestMethod]
    public async Task TryAddWorldSession_WhenClaimAcquisitionIsUncertain_RetainsExactClaimForReconciliation()
    {
        var claims = new PersistThenThrowGameSessionClaimStore();
        var factory = Substitute.For<IGameSessionFactory>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var failedWorldSession = CreateSession(42, "failed-world-connection", "failed-claim");
        var laterWorldSession = CreateSession(42, "later-world-connection", "later-claim");
        factory.CreateWorld(42, "failed-world-connection", Arg.Any<long>()).Returns(failedWorldSession);
        factory.CreateWorld(42, "later-world-connection", Arg.Any<long>()).Returns(laterWorldSession);
        var store = new GameSessionStore();
        var service = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.TryAddWorldSession(42, "failed-world-connection"));

        Assert.AreEqual(0, claims.ReleaseCalls);
        Assert.AreEqual(failedWorldSession.SessionClaimId, claims.CurrentClaim);
        var pendingCleanup = await store.FindSessionsPendingCleanup();
        Assert.AreEqual(1, pendingCleanup.Count);
        Assert.AreSame(failedWorldSession, pendingCleanup.Single());

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.AreEqual(1, claims.ReleaseCalls);
        Assert.IsNull(claims.CurrentClaim);
        Assert.AreEqual(0, (await store.FindSessionsPendingCleanup()).Count);

        var laterRegistration = await service.TryAddWorldSession(42, "later-world-connection");

        Assert.IsTrue(laterRegistration.Created);
        Assert.AreSame(laterWorldSession, laterRegistration.Session);
        terminator.DidNotReceive().Abort(Arg.Any<IGameSession>());
    }

    [TestMethod]
    public async Task CommitWorldSession_WhenClaimTransferThrows_RetainsWorldSessionForExactCleanup()
    {
        var claims = Substitute.For<IGameSessionClaimStore>();
        var factory = Substitute.For<IGameSessionFactory>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        var worldSession = CreateSession(42, "world-connection", "world-claim");
        factory.Create(42, "lobby-connection", Arg.Any<long>()).Returns(lobbySession);
        factory.CreateWorld(42, "world-connection", Arg.Any<long>()).Returns(worldSession);
        var store = new GameSessionStore();
        var service = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);
        var claimFailure = new InvalidOperationException("world commit failed");
        claims.TryClaimAsync(42, Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        claims.ExecuteIfOwnerAndReplaceAsync(
                42,
                Arg.Any<string>(),
                Arg.Any<string>(),
                Arg.Any<Func<CancellationToken, Task<bool>>>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromException<bool>(claimFailure));

        await service.AddSession(42, "lobby-connection");
        var registration = await service.TryAddWorldSession(42, "world-connection");

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.CommitWorldSession(registration.Session!));

        Assert.AreSame(claimFailure, exception);
        Assert.Contains(worldSession, (await store.FindSessionsPendingCleanup()).OfType<IGameWorldSession>());
    }

    [TestMethod]
    public async Task TryAddWorldSession_WhenClaimAcquisitionThrows_RetainsReservationForReconciliation()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var factory = Substitute.For<IGameSessionFactory>();
        var failedWorldSession = CreateSession(42, "failed-world-connection", "failed-claim");
        factory.CreateWorld(42, "failed-world-connection", Arg.Any<long>()).Returns(failedWorldSession);
        claims.AllocateSessionGenerationAsync(42, Arg.Any<CancellationToken>()).Returns(Task.FromResult(1L));
        claims.TryClaimAsync(42, Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<bool>(new InvalidOperationException("Claim acquisition failed after persistence.")),
                Task.FromResult(true));
        claims.ReleaseAsync(42, "failed-claim", Arg.Any<CancellationToken>()).Returns(Task.FromResult(false));
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => service.TryAddWorldSession(42, "failed-world-connection"));

        var pendingCleanup = await store.FindSessionsPendingCleanup();
        Assert.AreEqual(1, pendingCleanup.Count);
        Assert.AreSame(failedWorldSession, pendingCleanup.Single());
        Assert.AreEqual(0, (await store.FindAll()).Count);
        await claims.DidNotReceive().ReleaseAsync(
            42,
            failedWorldSession.SessionClaimId,
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task TryAddWorldSession_WhenClaimAcquisitionIsCancelled_RetainsExactClaimForReconciliation()
    {
        using var cancellationSource = new CancellationTokenSource();
        var claims = new CancelAfterPersistGameSessionClaimStore(cancellationSource);
        var factory = Substitute.For<IGameSessionFactory>();
        var failedWorldSession = CreateSession(42, "failed-world-connection", "failed-claim");
        var laterWorldSession = CreateSession(42, "later-world-connection", "later-claim");
        factory.CreateWorld(42, "failed-world-connection", Arg.Any<long>()).Returns(failedWorldSession);
        factory.CreateWorld(42, "later-world-connection", Arg.Any<long>()).Returns(laterWorldSession);
        var store = new GameSessionStore();
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());
        await Assert.ThrowsExactlyAsync<OperationCanceledException>(
            () => service.TryAddWorldSession(42, "failed-world-connection", cancellationSource.Token));

        Assert.AreEqual(0, claims.ReleaseCalls);
        Assert.AreEqual(failedWorldSession.SessionClaimId, claims.CurrentClaim);
        var pendingCleanup = await store.FindSessionsPendingCleanup();
        Assert.AreEqual(1, pendingCleanup.Count);
        Assert.AreSame(failedWorldSession, pendingCleanup.Single());

        var leaseService = GameSessionTestDependencies.CreateLeaseService(
            store,
            store,
            claims,
            Substitute.For<IGameSessionConnectionTerminator>());
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.AreEqual(1, claims.ReleaseCalls);
        Assert.IsNull(claims.CurrentClaim);

        var laterRegistration = await service.TryAddWorldSession(42, "later-world-connection");

        Assert.IsTrue(laterRegistration.Created);
        Assert.AreSame(laterWorldSession, laterRegistration.Session);
    }

    [TestMethod]
    public async Task RemoveSession_WhenClaimBelongsToNewerOwner_RemovesOnlyStaleLocalSession()
    {
        var store = new GameSessionStore();
        var claims = new InMemoryGameSessionClaimStore();
        var factory = Substitute.For<IGameSessionFactory>();
        var staleSession = CreateSession(42, "connection-1", "claim-1");
        factory.CreateWorld(42, "connection-1", Arg.Any<long>()).Returns(staleSession);
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());
        Assert.IsTrue(await store.TryAdd(staleSession));

        claims.Replace(42, "claim-2");

        Assert.IsTrue(await service.RemoveSession(staleSession));
        Assert.AreEqual("claim-2", claims.Get(42));
        Assert.IsNull(await service.FindByMasterId(42));
        Assert.AreEqual(0, (await store.FindSessionsPendingCleanup()).Count);
    }

    [TestMethod]
    public async Task RemoveSession_ExpectedSessionCannotReleaseReplacementAtSameConnection()
    {
        var store = new GameSessionStore();
        var claims = new InMemoryGameSessionClaimStore();
        var expectedSession = CreateSession(42, "connection", "claim-1");
        var replacementSession = CreateSession(42, "connection", "claim-1");
        Assert.IsTrue(await store.TryAdd(replacementSession));
        claims.Replace(42, "claim-1");
        var service = GameSessionTestDependencies.CreateService(
            store,
            store,
            Substitute.For<IGameSessionFactory>(),
            claims,
            Substitute.For<IGameSessionConnectionTerminator>());

        Assert.IsFalse(await service.RemoveSession(expectedSession));
        Assert.AreEqual("claim-1", claims.Get(42));
        Assert.AreSame(replacementSession, await service.FindByMasterId(42));
    }

    [TestMethod]
    public async Task AddSession_LocalStoreRejectsDuplicateMasterId()
    {
        var claims = new InMemoryGameSessionClaimStore();
        var factory = Substitute.For<IGameSessionFactory>();
        var firstSession = CreateLobbySession(42, "connection-1");
        var secondSession = CreateLobbySession(42, "connection-2");
        factory.Create(42, "connection-1", Arg.Any<long>()).Returns(firstSession);
        factory.Create(42, "connection-2", Arg.Any<long>()).Returns(secondSession);
        var store = new GameSessionStore();
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        var first = await service.AddSession(42, "connection-1");
        var second = await service.AddSession(42, "connection-2");

        Assert.IsTrue(first.Created);
        Assert.IsFalse(second.Created);
        Assert.AreSame(firstSession, second.Session);
    }

    [TestMethod]
    public async Task RemoveSession_AllowsImmediateLobbyReplacement()
    {
        var claims = new InMemoryGameSessionClaimStore();
        var factory = Substitute.For<IGameSessionFactory>();
        var firstSession = CreateLobbySession(42, "connection-1");
        var replacementSession = CreateLobbySession(42, "connection-2");
        factory.Create(42, "connection-1", Arg.Any<long>()).Returns(firstSession);
        factory.Create(42, "connection-2", Arg.Any<long>()).Returns(replacementSession);
        var store = new GameSessionStore();
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());

        var first = await service.AddSession(42, "connection-1");
        Assert.IsTrue(first.Created);
        Assert.IsTrue(await service.RemoveSession(first.Session));

        var replacement = await service.AddSession(42, "connection-2");

        Assert.IsTrue(replacement.Created);
        Assert.AreSame(replacementSession, replacement.Session);
    }

    [TestMethod]
    public async Task LeaseService_HealthyClaimIsRenewedWithoutAbortingConnection()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var session = CreateSession(42, "connection", "claim");
        var factory = Substitute.For<IGameSessionFactory>();
        factory.CreateWorld(42, "connection", Arg.Any<long>()).Returns(session);
        var gameSessions = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);
        claims.TryClaimAsync(42, "claim").Returns(Task.FromResult(true));
        using var cancellationSource = new CancellationTokenSource();
        var cancellationToken = cancellationSource.Token;
        await gameSessions.TryAddWorldSession(42, "connection");
        session.Received().ClaimLeaseValidUntil = Arg.Is<DateTimeOffset>(value =>
            value > DateTimeOffset.UtcNow + GameSessionClaimOptions.LeaseDuration - TimeSpan.FromSeconds(5) &&
            value < DateTimeOffset.UtcNow + GameSessionClaimOptions.LeaseDuration + TimeSpan.FromSeconds(5));
        claims.RenewAsync(42, "claim", cancellationToken).Returns(Task.FromResult(true));

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(cancellationToken);

        await claims.Received(1).RenewAsync(42, "claim", cancellationToken);
        terminator.DidNotReceive().Abort(Arg.Any<IGameSession>());
        session.Received().ClaimLeaseValidUntil = Arg.Is<DateTimeOffset>(value =>
            value > DateTimeOffset.UtcNow + GameSessionClaimOptions.LeaseDuration - TimeSpan.FromSeconds(5) &&
            value < DateTimeOffset.UtcNow + GameSessionClaimOptions.LeaseDuration + TimeSpan.FromSeconds(5));
    }

    [TestMethod]
    public async Task LeaseService_RenewsActiveLobbyClaimWithoutAbortingConnection()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        Assert.IsTrue(await store.TryAdd(lobbySession));
        claims.RenewAsync(42, lobbySession.SessionClaimId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(true));

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        await claims.Received(1).RenewAsync(42, lobbySession.SessionClaimId, Arg.Any<CancellationToken>());
        terminator.DidNotReceive().Abort(Arg.Any<IGameSession>());
    }

    [TestMethod]
    public async Task LeaseService_LostClaimAbortsOldConnection()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var session = CreateSession(42, "connection", "claim");
        var factory = Substitute.For<IGameSessionFactory>();
        factory.CreateWorld(42, "connection", Arg.Any<long>()).Returns(session);
        var gameSessions = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);
        claims.TryClaimAsync(42, "claim").Returns(Task.FromResult(true));
        await gameSessions.TryAddWorldSession(42, "connection");
        claims.RenewAsync(42, "claim").Returns(Task.FromResult(false));

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        terminator.Received(1).Abort(session);
        Assert.IsNull(await gameSessions.FindByMasterId(42));
    }

    [TestMethod]
    public async Task LeaseService_RenewalExceptionKeepsLocalSessionForNextCycle()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var session = CreateSession(42, "connection", "claim");
        var gameSessions = GameSessionTestDependencies.CreateService(
            store,
            store,
            Substitute.For<IGameSessionFactory>(),
            claims,
            terminator);
        Assert.IsTrue(await store.TryAdd(session));
        session.ClaimLeaseValidUntil.Returns(DateTimeOffset.UtcNow + GameSessionClaimOptions.RenewalInterval + TimeSpan.FromMinutes(1));
        claims.RenewAsync(42, "claim").Returns(Task.FromException<bool>(new InvalidOperationException("Redis unavailable.")));

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        terminator.DidNotReceive().Abort(Arg.Any<IGameSession>());
        Assert.AreSame(session, await gameSessions.FindByMasterId(42));
    }

    [TestMethod]
    public async Task LeaseService_RenewalExceptionAtLeaseBoundaryAbortsConnection()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var session = CreateSession(42, "connection", "claim");
        var gameSessions = GameSessionTestDependencies.CreateService(
            store,
            store,
            Substitute.For<IGameSessionFactory>(),
            claims,
            terminator);
        Assert.IsTrue(await store.TryAdd(session));
        session.ClaimLeaseValidUntil.Returns(DateTimeOffset.UtcNow + GameSessionClaimOptions.RenewalInterval);
        claims.RenewAsync(42, "claim").Returns(Task.FromException<bool>(new InvalidOperationException("Redis unavailable.")));

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        terminator.Received(1).Abort(session);
        Assert.IsNull(await gameSessions.FindByMasterId(42));
    }

    [TestMethod]
    public async Task LeaseService_RenewalExceptionThenLostClaimAbortsOnNextCycle()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var session = CreateSession(42, "connection", "claim");
        var gameSessions = GameSessionTestDependencies.CreateService(
            store,
            store,
            Substitute.For<IGameSessionFactory>(),
            claims,
            terminator);
        Assert.IsTrue(await store.TryAdd(session));
        session.ClaimLeaseValidUntil.Returns(DateTimeOffset.UtcNow + GameSessionClaimOptions.RenewalInterval + TimeSpan.FromMinutes(1));
        claims.RenewAsync(42, "claim")
            .Returns(
                Task.FromException<bool>(new InvalidOperationException("Redis unavailable.")),
                Task.FromResult(false));

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);
        Assert.AreSame(session, await gameSessions.FindByMasterId(42));

        await leaseService.RenewSessionsAsync(CancellationToken.None);

        terminator.Received(1).Abort(session);
        Assert.IsNull(await gameSessions.FindByMasterId(42));
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task LeaseService_WhenRenewalRacesWithDeferredCleanup_DoesNotReplaceCleanupWithAbort()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var session = CreateSession(42, "connection", "claim");
        var factory = Substitute.For<IGameSessionFactory>();
        factory.CreateWorld(42, "connection", Arg.Any<long>()).Returns(session);
        var gameSessions = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);
        var renewalStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var completeRenewal = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        claims.RenewAsync(42, "claim", Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                renewalStarted.TrySetResult(true);
                return completeRenewal.Task;
            });
        claims.ReleaseAsync(42, "claim", Arg.Any<CancellationToken>())
            .Returns(
                Task.FromException<bool>(new InvalidOperationException("Claim store unavailable.")),
                Task.FromResult(true));
        Assert.IsTrue(await store.TryAdd(session));

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        var renewalTask = leaseService.RenewSessionsAsync(CancellationToken.None);
        await renewalStarted.Task.WaitAsync(TimeSpan.FromSeconds(1));

        Assert.IsTrue(await gameSessions.RemoveSession(session));
        Assert.AreEqual(1, (await store.FindSessionsPendingCleanup()).Count);

        completeRenewal.TrySetException(new InvalidOperationException("Claim store unavailable."));
        await renewalTask;

        Assert.AreEqual(1, (await store.FindSessionsPendingCleanup()).Count);
        Assert.AreEqual(0, (await store.FindSessionsPendingAbort()).Count);
        terminator.DidNotReceive().Abort(Arg.Any<IGameSession>());

        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.AreEqual(0, (await store.FindSessionsPendingCleanup()).Count);
        Assert.AreEqual(0, (await store.FindSessionsPendingAbort()).Count);
        await claims.Received(2).ReleaseAsync(42, "claim", Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task LeaseService_LostClaim_WhenAbortFails_RetainsReservationForNextCycle()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var terminator = new FailOnceConnectionTerminator();
        var session = CreateSession(42, "connection", "claim");
        var factory = Substitute.For<IGameSessionFactory>();
        factory.CreateWorld(42, "connection", Arg.Any<long>()).Returns(session);
        var gameSessions = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);
        claims.TryClaimAsync(42, "claim").Returns(Task.FromResult(true));
        await gameSessions.TryAddWorldSession(42, "connection");
        claims.RenewAsync(42, "claim").Returns(Task.FromResult(false));

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.IsNull(await gameSessions.FindByMasterId(42));
        Assert.AreEqual(1, (await store.FindSessionsPendingAbort()).Count);

        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.AreEqual(1, (await store.FindSessionsPendingAbort()).Count);
    }

    [TestMethod]
    public async Task LeaseService_RenewalException_WhenAbortFails_RetainsReservationForNextCycle()
    {
        var store = new GameSessionStore();
        var claims = Substitute.For<IGameSessionClaimStore>();
        var terminator = new FailOnceConnectionTerminator();
        var session = CreateSession(42, "connection", "claim");
        var factory = Substitute.For<IGameSessionFactory>();
        factory.CreateWorld(42, "connection", Arg.Any<long>()).Returns(session);
        var gameSessions = GameSessionTestDependencies.CreateService(store, store, factory, claims, terminator);
        claims.TryClaimAsync(42, "claim").Returns(Task.FromResult(true));
        await gameSessions.TryAddWorldSession(42, "connection");
        claims.RenewAsync(42, "claim").Returns(Task.FromException<bool>(new InvalidOperationException("Redis unavailable.")));

        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.IsNull(await gameSessions.FindByMasterId(42));
        Assert.IsTrue(await store.IsPendingWorldSession(session));
        Assert.AreEqual(0, (await store.FindSessionsPendingAbort()).Count);

        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.IsTrue(await store.IsPendingWorldSession(session));
        Assert.AreEqual(0, (await store.FindSessionsPendingAbort()).Count);
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task LeaseLoss_FailedReleaseIsReconciledBeforeLaterLogin()
    {
        var store = new GameSessionStore();
        var claims = new InMemoryGameSessionClaimStore();
        var initialSession = CreateSession(42, "connection-1", "claim-1");
        var laterSession = CreateSession(42, "connection-2", "claim-2");
        var factory = Substitute.For<IGameSessionFactory>();
        factory.CreateWorld(42, "connection-1", Arg.Any<long>()).Returns(initialSession);
        factory.CreateWorld(42, "connection-2", Arg.Any<long>()).Returns(laterSession);
        var service = GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());
        var initialRegistration = await service.TryAddWorldSession(42, "connection-1");
        Assert.IsTrue(await service.CommitWorldSession(initialRegistration.Session!));

        claims.Replace(42, "replacement-claim");
        Assert.IsTrue(await service.RemoveSession(initialRegistration.Session!));
        Assert.IsNull(await service.FindByMasterId(42));

        var terminator = Substitute.For<IGameSessionConnectionTerminator>();
        var leaseService = GameSessionTestDependencies.CreateLeaseService(store, store, claims, terminator);
        await leaseService.RenewSessionsAsync(CancellationToken.None);

        Assert.IsNull(await service.FindByMasterId(42));

        claims.Remove(42);
        var laterRegistration = await service.TryAddWorldSession(42, "connection-2");

        Assert.IsTrue(laterRegistration.Created);
        Assert.AreSame(laterSession, laterRegistration.Session);
    }

    private static GameSessionService CreateService(
        IGameSessionClaimStore claims,
        uint masterId,
        string connectionId,
        string claimId)
    {
        var factory = Substitute.For<IGameSessionFactory>();
        var session = CreateSession(masterId, connectionId, claimId);
        factory.CreateWorld(masterId, connectionId, Arg.Any<long>()).Returns(session);
        var store = new GameSessionStore();
        return GameSessionTestDependencies.CreateService(
            store, store, factory, claims, Substitute.For<IGameSessionConnectionTerminator>());
    }

    private static GameSessionAbortCoordinator CreateAbortCoordinator(
        GameSessionStore store,
        IGameSessionConnectionTerminator terminator) =>
        new(
            store,
            terminator,
            NullLogger<GameSessionAbortCoordinator>.Instance);


    /// <summary>
    ///     A game world service and a lobby service for master 42 that share one claim store, each with its own session store
    ///     and a factory handing out its one session.
    /// </summary>
    private static (InMemoryGameSessionClaimStore Claims, IGameWorldSession WorldSession, IGameSession LobbySession, GameSessionService World, GameSessionService Lobby)
        CreateWorldAndLobbyServices()
    {
        var claims = new InMemoryGameSessionClaimStore();
        var worldStore = new GameSessionStore();
        var lobbyStore = new GameSessionStore();
        var worldFactory = Substitute.For<IGameSessionFactory>();
        var lobbyFactory = Substitute.For<IGameSessionFactory>();
        var worldSession = CreateSession(42, "world-connection", "world-claim");
        var lobbySession = CreateLobbySession(42, "lobby-connection");
        worldFactory.CreateWorld(42, "world-connection", Arg.Any<long>())
            .Returns(callInfo =>
            {
                worldSession.SessionGeneration.Returns(callInfo.Arg<long>());
                return worldSession;
            });
        lobbyFactory.Create(42, "lobby-connection", Arg.Any<long>())
            .Returns(callInfo =>
            {
                lobbySession.SessionGeneration.Returns(callInfo.Arg<long>());
                return lobbySession;
            });
        var worldService = GameSessionTestDependencies.CreateService(
            worldStore, worldStore, worldFactory, claims, Substitute.For<IGameSessionConnectionTerminator>());
        var lobbyService = GameSessionTestDependencies.CreateService(
            lobbyStore, lobbyStore, lobbyFactory, claims, Substitute.For<IGameSessionConnectionTerminator>());
        return (claims, worldSession, lobbySession, worldService, lobbyService);
    }

    private static IGameWorldSession CreateSession(uint masterId, string connectionId, string claimId)
    {
        var session = Substitute.For<IGameWorldSession>();
        session.MasterId.Returns(masterId);
        session.ConnectionId.Returns(connectionId);
        session.SessionClaimId.Returns(claimId);
        session.SessionGeneration.Returns(1L);
        return session;
    }

    private static IGameSession CreateLobbySession(uint masterId, string connectionId)
    {
        var session = Substitute.For<IGameSession>();
        session.MasterId.Returns(masterId);
        session.ConnectionId.Returns(connectionId);
        session.SessionClaimId.Returns($"lobby-{connectionId}");
        session.SessionGeneration.Returns(1L);
        return session;
    }

    private class InMemoryGameSessionClaimStore : IGameSessionClaimStore
    {
        private readonly object _sync = new();
        private readonly Dictionary<uint, string> _claims = new();
        private readonly Dictionary<uint, long> _generations = new();

        public virtual Task<long> AllocateSessionGenerationAsync(uint masterId, CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                var next = _generations.GetValueOrDefault(masterId) + 1;
                _generations[masterId] = next;
                return Task.FromResult(next);
            }
        }

        public int Count
        {
            get
            {
                lock (_sync) return _claims.Count;
            }
        }

        public virtual Task<bool> TryClaimAsync(uint masterId, string claimId, CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                return Task.FromResult(_claims.TryAdd(masterId, claimId));
            }
        }

        public virtual async Task<bool> ExecuteIfOwnerAndReplaceAsync(
            uint masterId,
            string ownerClaimId,
            string replacementClaimId,
            Func<CancellationToken, Task<bool>> action,
            CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                if (!_claims.TryGetValue(masterId, out var current) || current != ownerClaimId)
                {
                    return false;
                }

                _claims[masterId] = replacementClaimId;
            }

            try
            {
                var succeeded = await action(cancellationToken);
                if (!succeeded)
                {
                    lock (_sync) _claims[masterId] = ownerClaimId;
                }

                return succeeded;
            }
            catch
            {
                lock (_sync) _claims[masterId] = ownerClaimId;
                throw;
            }
        }

        public virtual Task<bool> ReleaseAsync(uint masterId, string claimId, CancellationToken cancellationToken = default)
        {
            lock (_sync)
            {
                if (!_claims.TryGetValue(masterId, out var current) || current != claimId)
                {
                    return Task.FromResult(false);
                }

                _claims.Remove(masterId);
                return Task.FromResult(true);
            }
        }

        public virtual Task<bool> RenewAsync(uint masterId, string claimId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Get(masterId) == claimId);

        public virtual async Task<bool> ExecuteIfOwnerAsync(
            uint masterId,
            string claimId,
            Func<CancellationToken, Task<bool>> action,
            CancellationToken cancellationToken = default)
        {
            if (Get(masterId) != claimId)
            {
                return false;
            }

            return await action(cancellationToken);
        }

        public void Replace(uint masterId, string claimId)
        {
            lock (_sync) _claims[masterId] = claimId;
        }

        public void Remove(uint masterId)
        {
            lock (_sync) _claims.Remove(masterId);
        }

        public string? Get(uint masterId)
        {
            lock (_sync) return _claims.GetValueOrDefault(masterId);
        }
    }

    private sealed class BarrierGameSessionClaimStore : InMemoryGameSessionClaimStore
    {
        private readonly TaskCompletionSource<bool> _bothAttempts = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource<bool> _releaseAttempts = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _tryClaimAttempts;

        public int TryClaimAttempts => Volatile.Read(ref _tryClaimAttempts);

        public Task WaitForBothClaimAttemptsAsync() => _bothAttempts.Task.WaitAsync(TimeSpan.FromSeconds(5));

        public void ReleaseClaimAttempts() => _releaseAttempts.TrySetResult(true);

        public override async Task<bool> TryClaimAsync(uint masterId, string claimId, CancellationToken cancellationToken = default)
        {
            if (Interlocked.Increment(ref _tryClaimAttempts) == 2)
            {
                _bothAttempts.TrySetResult(true);
            }

            await _releaseAttempts.Task.WaitAsync(TimeSpan.FromSeconds(5));
            return await base.TryClaimAsync(masterId, claimId);
        }
    }

    private sealed class LobbyAdmissionReleaseFailureClaimStore : IGameSessionClaimStore
    {
        private string? _currentClaim;
        private bool _throwOnFirstRelease = true;

        public int ReleaseCalls { get; private set; }

        public Task<long> AllocateSessionGenerationAsync(uint masterId, CancellationToken cancellationToken = default) =>
            Task.FromResult(1L);

        public Task<bool> TryClaimAsync(uint masterId, string claimId, CancellationToken cancellationToken = default)
        {
            _currentClaim = claimId;
            return Task.FromResult(true);
        }

        public Task<bool> ExecuteIfOwnerAndReplaceAsync(
            uint masterId,
            string ownerClaimId,
            string replacementClaimId,
            Func<CancellationToken, Task<bool>> action,
            CancellationToken cancellationToken = default) =>
            ExecuteIfOwnerAsync(masterId, ownerClaimId, async token =>
            {
                _currentClaim = replacementClaimId;
                return await action(token);
            }, cancellationToken);

        public Task<bool> ReleaseAsync(uint masterId, string claimId, CancellationToken cancellationToken = default)
        {
            ReleaseCalls++;
            if (_throwOnFirstRelease)
            {
                _throwOnFirstRelease = false;
                return Task.FromException<bool>(new InvalidOperationException("Claim release unavailable."));
            }

            if (_currentClaim != claimId)
            {
                return Task.FromResult(false);
            }

            _currentClaim = null;
            return Task.FromResult(true);
        }

        public Task<bool> RenewAsync(uint masterId, string claimId, CancellationToken cancellationToken = default) =>
            Task.FromResult(_currentClaim == claimId);

        public Task<bool> ExecuteIfOwnerAsync(
            uint masterId,
            string claimId,
            Func<CancellationToken, Task<bool>> action,
            CancellationToken cancellationToken = default) =>
            _currentClaim == claimId
                ? action(cancellationToken)
                : Task.FromResult(false);

        public string? Get(uint masterId) => _currentClaim;

        public void Replace(uint masterId, string claimId) => _currentClaim = claimId;
    }

    /// <summary>
    ///     A claim store whose first claim is persisted and then fails in a scripted way; later claims succeed.
    /// </summary>
    private abstract class PersistThenFailClaimStore : IGameSessionClaimStore
    {
        public Task<long> AllocateSessionGenerationAsync(uint masterId, CancellationToken cancellationToken = default) => Task.FromResult(1L);

        public Task<bool> ExecuteIfOwnerAndReplaceAsync(uint masterId, string ownerClaimId, string replacementClaimId, Func<CancellationToken, Task<bool>> action, CancellationToken cancellationToken = default) => action(cancellationToken);

        public string? CurrentClaim { get; protected set; }
        public int ReleaseCalls { get; private set; }

        public abstract Task<bool> TryClaimAsync(uint masterId, string claimId, CancellationToken cancellationToken = default);

        /// <summary>
        ///     Whether a release must be refused because its token was cancelled. Never by default.
        /// </summary>
        protected virtual bool ReleaseCancelled(CancellationToken cancellationToken) => false;

        public Task<bool> ReleaseAsync(uint masterId, string claimId, CancellationToken cancellationToken = default)
        {
            ReleaseCalls++;
            if (ReleaseCancelled(cancellationToken) || CurrentClaim != claimId)
            {
                return Task.FromResult(false);
            }

            CurrentClaim = null;
            return Task.FromResult(true);
        }

        public Task<bool> RenewAsync(uint masterId, string claimId, CancellationToken cancellationToken = default) =>
            Task.FromResult(CurrentClaim == claimId);

        public async Task<bool> ExecuteIfOwnerAsync(
            uint masterId,
            string claimId,
            Func<CancellationToken, Task<bool>> action,
            CancellationToken cancellationToken = default)
        {
            if (CurrentClaim != claimId)
            {
                return false;
            }

            return await action(cancellationToken);
        }
    }

    private sealed class PersistThenThrowGameSessionClaimStore : PersistThenFailClaimStore
    {
        private bool _throwOnNextClaim = true;

        public override Task<bool> TryClaimAsync(uint masterId, string claimId, CancellationToken cancellationToken = default)
        {
            if (_throwOnNextClaim)
            {
                _throwOnNextClaim = false;
                CurrentClaim = claimId;
                return Task.FromException<bool>(new InvalidOperationException("Claim lock release failed."));
            }

            CurrentClaim = claimId;
            return Task.FromResult(true);
        }
    }

    private sealed class CancelAfterPersistGameSessionClaimStore(CancellationTokenSource cancellationSource) : PersistThenFailClaimStore
    {
        private bool _cancelNextClaim = true;

        protected override bool ReleaseCancelled(CancellationToken cancellationToken) => cancellationToken.IsCancellationRequested;

        public override Task<bool> TryClaimAsync(uint masterId, string claimId, CancellationToken cancellationToken = default)
        {
            if (!_cancelNextClaim)
            {
                CurrentClaim = claimId;
                return Task.FromResult(true);
            }

            _cancelNextClaim = false;
            CurrentClaim = claimId;
            cancellationSource.Cancel();
            return Task.FromException<bool>(new OperationCanceledException("Claim operation canceled after persistence.", cancellationToken));
        }
    }

    private sealed class FailOnceConnectionTerminator : IGameSessionConnectionTerminator
    {
        public int Attempts { get; private set; }
        public IGameSession? LastAbortedSession { get; private set; }

        public void Abort(IGameSession session)
        {
            Attempts++;
            if (Attempts == 1)
            {
                throw new InvalidOperationException("Connection temporarily unavailable.");
            }

            LastAbortedSession = session;
        }
    }

    private sealed class CancelOnceConnectionTerminator : IGameSessionConnectionTerminator
    {
        private readonly CancellationTokenSource _cancellationSource;

        public CancelOnceConnectionTerminator(CancellationTokenSource cancellationSource) =>
            _cancellationSource = cancellationSource;

        public int Attempts { get; private set; }
        public IGameSession? LastAbortedSession { get; private set; }

        public void Abort(IGameSession session)
        {
            Attempts++;
            if (Attempts == 1)
            {
                _cancellationSource.Cancel();
                throw new OperationCanceledException(_cancellationSource.Token);
            }

            LastAbortedSession = session;
        }
    }

    private sealed class AlwaysFailConnectionTerminator : IGameSessionConnectionTerminator
    {
        public int Attempts { get; private set; }

        public void Abort(IGameSession session)
        {
            Attempts++;
            throw new InvalidOperationException("Connection is still unavailable.");
        }
    }
}
