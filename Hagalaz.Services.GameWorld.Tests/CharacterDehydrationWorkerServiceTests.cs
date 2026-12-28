using Hagalaz.Game.Abstractions.Mediator;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Store;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Messages.Mediator;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class CharacterDehydrationWorkerServiceTests
{
    private const long LifecycleGeneration = 7L;

    [TestMethod]
    [Timeout(5000)]
    public async Task FlushAsync_WhenLogoutIsPending_SkipsBackgroundPersistence()
    {
        var character = CreateCharacter(42u, LifecycleGeneration);
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        var mediator = Substitute.For<IGameMediator>();
        var characterLogoutService = Substitute.For<ICharacterLogoutService>();
        var logoutState = Substitute.For<ICharacterLogoutState>();
        logoutState.IsPending(42u).Returns(true);
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42u, 0, LifecycleGeneration);
        var store = new SingleCharacterStore(character);

        using var provider = new ServiceCollection()
            .AddScoped(_ => persistenceService)
            .AddScoped(_ => dehydrationService)
            .AddScoped(_ => mediator)
            .AddScoped(_ => characterLogoutService)
            .BuildServiceProvider();
        var scheduler = new ImmediateTaskScheduler();
        var worker = new CharacterDehydrationWorkerService(
            NullLogger<CharacterDehydrationWorkerService>.Instance,
            provider,
            store,
            scheduler,
            persistenceState,
            logoutState);

        await worker.FlushAsync(force: false, CancellationToken.None);

        await persistenceService.DidNotReceive().PersistAsync(
            42,
            Arg.Any<long>(),
            Arg.Any<CharacterModel>(),
            false,
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task FlushAsync_WhenLogoutIsNotPending_PersistsCharacterWithLifecycleGeneration()
    {
        var character = CreateCharacter(42u, LifecycleGeneration);
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        persistenceService.PersistAsync(42, LifecycleGeneration, Arg.Any<CharacterModel>(), false, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CharacterPersistenceReceipt?>(null));
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        var mediator = Substitute.For<IGameMediator>();
        var characterLogoutService = Substitute.For<ICharacterLogoutService>();
        var logoutState = new CharacterLogoutState();
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42u, 0, LifecycleGeneration);
        var store = new SingleCharacterStore(character);

        using var provider = new ServiceCollection()
            .AddScoped(_ => persistenceService)
            .AddScoped(_ => dehydrationService)
            .AddScoped(_ => mediator)
            .AddScoped<ICharacterLogoutService>(_ => characterLogoutService)
            .BuildServiceProvider();
        var scheduler = new ImmediateTaskScheduler();
        var worker = new CharacterDehydrationWorkerService(
            NullLogger<CharacterDehydrationWorkerService>.Instance,
            provider,
            store,
            scheduler,
            persistenceState,
            logoutState);

        await worker.FlushAsync(force: false, CancellationToken.None);

        await persistenceService.Received(1).PersistAsync(
            42,
            LifecycleGeneration,
            Arg.Is<CharacterModel>(model => model.SnapshotRevision == 1),
            false,
            Arg.Any<CancellationToken>());
        character.DidNotReceive().Destroy();
        _ = mediator.DidNotReceive().SendAsync(Arg.Any<WorldSignOutCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task FlushAsync_CapturesStoreMembershipOnGameWorkerBeforeDehydrating()
    {
        var character = CreateCharacter(42u, LifecycleGeneration);
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        var characterLogoutService = Substitute.For<ICharacterLogoutService>();
        var logoutState = new CharacterLogoutState();
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42u, 0, LifecycleGeneration);
        var store = new SingleCharacterStore(character);
        var scheduler = new DeferredTaskScheduler();

        using var provider = new ServiceCollection()
            .AddScoped(_ => persistenceService)
            .AddScoped(_ => dehydrationService)
            .AddScoped<ICharacterLogoutService>(_ => characterLogoutService)
            .BuildServiceProvider();
        var worker = new CharacterDehydrationWorkerService(
            NullLogger<CharacterDehydrationWorkerService>.Instance,
            provider,
            store,
            scheduler,
            persistenceState,
            logoutState);

        var flush = worker.FlushAsync(force: false, CancellationToken.None);
        await scheduler.Scheduled.Task;
        store.IncludeCharacter = false;
        scheduler.Tick();

        await flush;

        dehydrationService.DidNotReceive().Dehydrate(character);
        await persistenceService.DidNotReceive().PersistAsync(
            42,
            Arg.Any<long>(),
            Arg.Any<CharacterModel>(),
            false,
            Arg.Any<CancellationToken>());
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task FlushAsync_DelayedPeriodicSaveResumingAfterLifecycleReleaseDoesNotRecreateState()
    {
        var character = CreateCharacter(42u, LifecycleGeneration);
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42u, 10, LifecycleGeneration);
        var logoutState = new CharacterLogoutState();
        var logoutService = Substitute.For<ICharacterLogoutService>();
        var store = new SingleCharacterStore(character);

        var persistEntered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releasePersist = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var gatedPersistence = Substitute.For<ICharacterPersistenceService>();
        gatedPersistence
            .PersistAsync(42u, LifecycleGeneration, Arg.Any<CharacterModel>(), false, Arg.Any<CancellationToken>())
            .Returns(async callInfo =>
            {
                persistEntered.TrySetResult();
                await releasePersist.Task;
                // Simulate real CharacterPersistenceState pre-check after lifecycle was released.
                var snapshot = callInfo.ArgAt<CharacterModel>(2);
                var preCheck = persistenceState.PreCheckPersist(42u, LifecycleGeneration, snapshot.SnapshotRevision, force: false);
                Assert.AreEqual(CharacterPersistenceClaimStatus.Skipped, preCheck.Status);
                return null;
            });

        using var provider = new ServiceCollection()
            .AddScoped(_ => gatedPersistence)
            .AddScoped(_ => dehydrationService)
            .AddScoped(_ => logoutService)
            .BuildServiceProvider();
        var worker = new CharacterDehydrationWorkerService(
            NullLogger<CharacterDehydrationWorkerService>.Instance,
            provider,
            store,
            new ImmediateTaskScheduler(),
            persistenceState,
            logoutState);

        var flush = worker.FlushAsync(force: false, CancellationToken.None);
        await persistEntered.Task;

        // Logout completes and releases lifecycle 7 while periodic save is in flight.
        Assert.AreEqual(CharacterPersistenceReleaseResult.Released, persistenceState.Release(42u, LifecycleGeneration));
        releasePersist.TrySetResult();

        await flush;

        Assert.AreEqual(CharacterPersistenceReleaseResult.AlreadyAbsent, persistenceState.Release(42u, LifecycleGeneration));
    }

    [TestMethod]
    [Timeout(10000)]
    public async Task StopAsync_WhenDurableHandoffExceedsDeadline_CancelsAndReportsFailure()
    {
        var character = CreateCharacter(42u, LifecycleGeneration);
        var persistenceService = Substitute.For<ICharacterPersistenceService>();
        var persistenceStarted = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        persistenceService.PersistAsync(42, LifecycleGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>())
            .Returns(callInfo =>
            {
                persistenceStarted.TrySetResult(true);
                return BlockPersistenceAsync(callInfo.Arg<CancellationToken>());
            });
        var store = new SingleCharacterStore(character);
        var dehydrationService = Substitute.For<ICharacterDehydrationService>();
        dehydrationService.Dehydrate(character).Returns(new CharacterModel());
        var persistenceState = new CharacterPersistenceState();
        persistenceState.Initialize(42u, 0, LifecycleGeneration);

        using var provider = new ServiceCollection()
            .AddScoped(_ => persistenceService)
            .AddScoped(_ => dehydrationService)
            .AddScoped<ICharacterLogoutService>(_ => Substitute.For<ICharacterLogoutService>())
            .BuildServiceProvider();
        var worker = new CharacterDehydrationWorkerService(
            NullLogger<CharacterDehydrationWorkerService>.Instance,
            provider,
            store,
            new ImmediateTaskScheduler(),
            persistenceState,
            new CharacterLogoutState(),
            TimeSpan.FromSeconds(5));

        var stopTask = worker.StopAsync(CancellationToken.None);
        await persistenceStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        await Assert.ThrowsAsync<OperationCanceledException>(() => stopTask);

        await persistenceService.Received(1).PersistAsync(42, LifecycleGeneration, Arg.Any<CharacterModel>(), true, Arg.Any<CancellationToken>());
    }

    private static ICharacter CreateCharacter(uint masterId, long sessionGeneration)
    {
        var character = Substitute.For<ICharacter>();
        character.MasterId.Returns(masterId);
        var session = Substitute.For<IGameSession>();
        session.SessionGeneration.Returns(sessionGeneration);
        character.Session.Returns(session);
        return character;
    }

    private sealed class SingleCharacterStore : ICharacterStore
    {
        private readonly ICharacter _character;

        public bool IncludeCharacter { get; set; } = true;

        public SingleCharacterStore(ICharacter character) => _character = character;

        public ValueTask<IReadOnlyDictionary<int, ICharacter>> GetSnapshotAsync(CancellationToken cancellationToken = default) =>
            new(IncludeCharacter
                ? new Dictionary<int, ICharacter> { [_character.Index] = _character }
                : new Dictionary<int, ICharacter>());

        public ValueTask<int> CountAsync(CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public ValueTask<bool> AddAsync(ICharacter character, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public ValueTask<bool> RemoveAsync(ICharacter character, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public ValueTask<ICharacter?> FindByIdAsync(uint id, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public ValueTask<ICharacter?> FindByIndexAsync(int index, CancellationToken cancellationToken = default) => throw new NotImplementedException();
        public ICharacter? FindByMasterId(uint id) => id == _character.MasterId ? _character : null;
        public bool Remove(ICharacter character) => false;
    }

    private sealed class DeferredTaskScheduler : IRsTaskService
    {
        public TaskCompletionSource<bool> Scheduled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private ITaskItem? _pending;

        public void Schedule(ITaskItem action)
        {
            _pending = action;
            Scheduled.TrySetResult(true);
        }

        public void Tick()
        {
            var pending = _pending ?? throw new InvalidOperationException("No task was scheduled.");
            _pending = null;
            pending.Tick();
        }
    }

    private static async Task<CharacterPersistenceReceipt?> BlockPersistenceAsync(CancellationToken cancellationToken)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);
        return null;
    }

    private sealed class ImmediateTaskScheduler : IRsTaskService
    {
        public void Schedule(ITaskItem action) => action.Tick();
        public void Tick() { }
    }
}
