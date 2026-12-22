using Hagalaz.Characters.Messages;
using Hagalaz.Data;
using Hagalaz.Services.GameWorld.Profiles;
using Hagalaz.Services.GameWorld.Services;
using Hagalaz.Services.GameWorld.Services.Model;
using MassTransit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class CharacterPersistenceServiceTests
{
    private const long LifecycleGeneration = 7L;

    [TestMethod]
    public async Task PersistAsync_SkipsUnacknowledgedSnapshotAndPreservesFingerprintDeduplication()
    {
        var snapshot = new CharacterModel { SnapshotRevision = 101 };
        var publishEndpoint = Substitute.For<IPublishEndpoint>();
        var publishedCommands = new List<PersistCharacterCommand>();
        publishEndpoint
            .When(endpoint => endpoint.Publish(Arg.Any<PersistCharacterCommand>(), Arg.Any<CancellationToken>()))
            .Do(callInfo => publishedCommands.Add(callInfo.Arg<PersistCharacterCommand>()!));

        await using var dbContext = CreateSharedDbContext();
        using var mapperProvider = new ServiceCollection()
            .AddLogging()
            .AddAutoMapper(configuration => configuration.AddProfile<CharacterProfile>())
            .BuildServiceProvider();
        var mapper = mapperProvider.GetRequiredService<AutoMapper.IMapper>();
        var state = new CharacterPersistenceState();
        state.Initialize(42, 100, LifecycleGeneration);
        var service = new CharacterPersistenceService(
            NullLogger<CharacterPersistenceService>.Instance,
            mapper,
            publishEndpoint,
            dbContext,
            state);

        var firstReceipt = await service.PersistAsync(42, LifecycleGeneration, snapshot, force: false);
        var skippedReceipt = await service.PersistAsync(42, LifecycleGeneration, snapshot, force: false);

        Assert.IsNotNull(firstReceipt);
        Assert.IsNull(skippedReceipt);
        Assert.HasCount(1, publishedCommands);
        Assert.AreEqual(42u, publishedCommands[0].MasterId);
        Assert.AreEqual(101L, publishedCommands[0].SnapshotRevision);

        state.Acknowledge(42, publishedCommands[0].CorrelationId, publishedCommands[0].SnapshotRevision, CharacterPersistenceOutcome.Committed);
        await service.PersistAsync(42, LifecycleGeneration, snapshot, force: false);

        await publishEndpoint.Received(1).Publish(Arg.Any<PersistCharacterCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task PersistAsync_UsesCaptureAssignedRevisionWhenForced()
    {
        await using var harness = new PersistenceHarness();

        var firstReceipt = await harness.Service.PersistAsync(42, LifecycleGeneration, new CharacterModel { SnapshotRevision = 1 }, force: true);
        harness.State.Acknowledge(42, firstReceipt!.CorrelationId, firstReceipt.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        var secondReceipt = await harness.Service.PersistAsync(42, LifecycleGeneration, new CharacterModel { SnapshotRevision = 2 }, force: true);

        Assert.AreEqual(1L, firstReceipt.SnapshotRevision);
        Assert.AreEqual(2L, secondReceipt!.SnapshotRevision);
        await harness.PublishEndpoint.Received(2).Publish(Arg.Any<PersistCharacterCommand>(), Arg.Any<CancellationToken>());
    }

    [TestMethod]
    public async Task PersistAsync_RejectsOlderCapturedSnapshotAfterNewerSnapshotAcknowledged()
    {
        await using var harness = new PersistenceHarness(initialRevision: 2);
        var finalSnapshot = harness.CurrentModel with { SnapshotRevision = 2 };
        var staleSnapshot = harness.CurrentModel with { SnapshotRevision = 1 };

        var finalReceipt = await harness.Service.PersistAsync(42, LifecycleGeneration, finalSnapshot, force: true);
        harness.State.Acknowledge(
            42,
            finalReceipt!.CorrelationId,
            finalReceipt.SnapshotRevision,
            CharacterPersistenceOutcome.Committed);

        var staleReceipt = await harness.Service.PersistAsync(42, LifecycleGeneration, staleSnapshot, force: false);

        Assert.IsNull(staleReceipt);
        Assert.HasCount(1, harness.PublishedCommands);
        Assert.IsTrue(harness.State.TryAllocateRevision(42, LifecycleGeneration, out var nextRevision));
        Assert.AreEqual(3L, nextRevision);
    }

    [TestMethod]
    public async Task PersistAsync_ForcedOlderCapturedSnapshotFailsClearly()
    {
        await using var harness = new PersistenceHarness(initialRevision: 2);

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() =>
            harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel with { SnapshotRevision = 1 }, force: true));

        Assert.HasCount(0, harness.PublishedCommands);
        Assert.IsTrue(harness.State.TryAllocateRevision(42, LifecycleGeneration, out var nextRevision));
        Assert.AreEqual(3L, nextRevision);
    }

    [TestMethod]
    public async Task PersistAsync_DelayedPeriodicSaveAfterLifecycleReleaseDoesNotRecreateOrPublish()
    {
        await using var harness = new PersistenceHarness(initialRevision: 10);
        Assert.IsTrue(harness.State.TryAllocateRevision(42, LifecycleGeneration, out var staleRevision));
        var staleSnapshot = harness.CurrentModel with { SnapshotRevision = staleRevision };

        // Original lifecycle logs out and releases its persistence state before the periodic save runs.
        Assert.AreEqual(CharacterPersistenceReleaseResult.Released, harness.State.Release(42, LifecycleGeneration));

        var result = await harness.Service.PersistAsync(42, LifecycleGeneration, staleSnapshot, force: false);

        Assert.IsNull(result);
        Assert.HasCount(0, harness.PublishedCommands);
        Assert.IsFalse(harness.State.TryGetPending(42, out _));
        Assert.AreEqual(CharacterPersistenceReleaseResult.AlreadyAbsent, harness.State.Release(42, LifecycleGeneration));
    }

    [TestMethod]
    public async Task PersistAsync_DelayedPeriodicSaveAfterReplacementLifecycleDoesNotPublishOrAffectReplacement()
    {
        await using var harness = new PersistenceHarness(initialRevision: 10);
        Assert.IsTrue(harness.State.TryAllocateRevision(42, LifecycleGeneration, out var staleRevision));
        var staleSnapshot = harness.CurrentModel with { SnapshotRevision = staleRevision };

        Assert.AreEqual(CharacterPersistenceReleaseResult.Released, harness.State.Release(42, LifecycleGeneration));
        const long replacementGeneration = LifecycleGeneration + 1;
        harness.State.Initialize(42, 5, replacementGeneration);

        var result = await harness.Service.PersistAsync(42, LifecycleGeneration, staleSnapshot, force: false);

        Assert.IsNull(result);
        Assert.HasCount(0, harness.PublishedCommands);
        Assert.IsFalse(harness.State.TryGetPending(42, out _));
        Assert.IsTrue(harness.State.TryAllocateRevision(42, replacementGeneration, out var replacementRevision));
        Assert.AreEqual(6L, replacementRevision);
    }

    [TestMethod]
    public async Task PersistAsync_AfterConflictUsesNewCapturedRevisionAndReceipt()
    {
        await using var harness = new PersistenceHarness();
        var firstReceipt = await harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false);

        harness.State.Acknowledge(
            42,
            firstReceipt!.CorrelationId,
            firstReceipt.SnapshotRevision,
            CharacterPersistenceOutcome.Conflict);

        var retry = await harness.Service.PersistAsync(
            42,
            LifecycleGeneration,
            harness.CurrentModel with { SnapshotRevision = firstReceipt.SnapshotRevision + 1 },
            force: false);

        Assert.IsNotNull(retry);
        Assert.AreNotEqual(firstReceipt.CorrelationId, retry.CorrelationId);
        Assert.AreEqual(firstReceipt.SnapshotRevision + 1, retry.SnapshotRevision);
    }

    [TestMethod]
    public async Task PersistAsync_ForcedSaveWaitsForPendingAndUsesSuppliedDetachedSnapshot()
    {
        await using var harness = new PersistenceHarness();
        var firstReceipt = await harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false);
        var forcedModel = new CharacterModel
        {
            SnapshotRevision = 2,
            Details = new Hagalaz.Services.GameWorld.Logic.Characters.Model.HydratedDetailsDto
            {
                CoordX = 99,
                CoordY = 2,
                CoordZ = 3
            }
        };
        var forcedSave = harness.Service.PersistAsync(42, LifecycleGeneration, forcedModel, force: true);

        Assert.IsFalse(forcedSave.IsCompleted);
        harness.State.Acknowledge(
            42,
            firstReceipt!.CorrelationId,
            firstReceipt.SnapshotRevision,
            CharacterPersistenceOutcome.Committed);

        var forcedReceipt = await forcedSave;

        Assert.IsNotNull(forcedReceipt);
        Assert.HasCount(2, harness.PublishedCommands);
        Assert.AreEqual(99, harness.PublishedCommands[1].Details.CoordX);
    }

    [TestMethod]
    [Timeout(5000)]
    public async Task PersistAsync_ForcedSaveWakesUpWhenEarlierInFlightPublishFails()
    {
        await using var harness = new PersistenceHarness();
        var firstPublishStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failFirstPublish = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var publishCalls = 0;

        harness.PublishHandler = async (_, _) =>
        {
            if (Interlocked.Increment(ref publishCalls) == 1)
            {
                firstPublishStarted.TrySetResult();
                await failFirstPublish.Task;
                throw new InvalidOperationException("transient broker failure");
            }
        };

        var periodicSave = harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false);
        await firstPublishStarted.Task;

        var forcedSave = harness.Service.PersistAsync(
            42,
            LifecycleGeneration,
            harness.CurrentModel with { SnapshotRevision = 2 },
            force: true);
        Assert.IsFalse(forcedSave.IsCompleted);

        failFirstPublish.TrySetResult();

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => periodicSave);
        var forcedReceipt = await forcedSave;

        Assert.IsNotNull(forcedReceipt);
        Assert.AreEqual(2L, forcedReceipt.SnapshotRevision);
        Assert.HasCount(2, harness.PublishedCommands);
    }

    [TestMethod]
    public async Task PersistAsync_OlderAcknowledgementCannotCompleteNewerForcedReceipt()
    {
        await using var harness = new PersistenceHarness();
        var firstReceipt = await harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false);
        var forcedSave = harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: true);

        harness.State.Acknowledge(
            42,
            firstReceipt!.CorrelationId,
            firstReceipt.SnapshotRevision,
            CharacterPersistenceOutcome.Committed);
        var forcedReceipt = await forcedSave;
        var forcedCompletion = harness.Service.WaitForAcknowledgementAsync(forcedReceipt!);

        harness.State.Acknowledge(
            42,
            firstReceipt.CorrelationId,
            firstReceipt.SnapshotRevision,
            CharacterPersistenceOutcome.Committed);

        Assert.IsFalse(forcedCompletion.IsCompleted);

        harness.State.Acknowledge(
            42,
            forcedReceipt!.CorrelationId,
            forcedReceipt.SnapshotRevision,
            CharacterPersistenceOutcome.Committed);
        Assert.AreEqual(CharacterPersistenceOutcome.Committed, await forcedCompletion);
    }

    [TestMethod]
    public async Task PersistAsync_ConcurrentPeriodicAttemptsCreateOnePendingSnapshot()
    {
        await using var harness = new PersistenceHarness();
        var receipts = await Task.WhenAll(
            Enumerable.Range(0, 2).Select(_ => harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false)));

        Assert.AreEqual(1, receipts.Count(receipt => receipt is not null));
        Assert.HasCount(1, harness.PublishedCommands);
    }

    [TestMethod]
    public async Task PersistAsync_CancellationWhileWaitingPreservesTheExistingOwner()
    {
        await using var harness = new PersistenceHarness();
        var firstReceipt = await harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false);
        using var cancellation = new CancellationTokenSource();
        var forcedSave = harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: true, cancellation.Token);
        cancellation.Cancel();

        await Assert.ThrowsAsync<OperationCanceledException>(() => forcedSave);
        Assert.IsNull(await harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false));

        harness.State.Acknowledge(
            42,
            firstReceipt!.CorrelationId,
            firstReceipt.SnapshotRevision,
            CharacterPersistenceOutcome.Committed);
    }

    [TestMethod]
    public async Task PersistAsync_PublishFailure_ReleasesPendingOwnershipAndConsumesRevision()
    {
        await using var harness = new PersistenceHarness();
        var publishFailure = new InvalidOperationException("publish failed");
        harness.PublishException = publishFailure;

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false));

        Assert.AreSame(publishFailure, exception);
        harness.PublishException = null;

        var retry = await harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false);

        Assert.IsNotNull(retry);
        Assert.HasCount(2, harness.PublishedCommands);
        Assert.AreEqual(harness.PublishedCommands[0].SnapshotRevision, harness.PublishedCommands[1].SnapshotRevision);
    }

    [TestMethod]
    public async Task PersistAsync_SaveChangesFailure_ReleasesPendingReceiptForIdempotentRetry()
    {
        await using var harness = new PersistenceHarness();
        var saveFailure = new InvalidOperationException("outbox save failed");
        harness.SaveChangesException = saveFailure;

        var exception = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false));

        Assert.AreSame(saveFailure, exception);
        Assert.IsFalse(harness.State.TryGetPending(42, out _));
        harness.SaveChangesException = null;

        var retry = await harness.Service.PersistAsync(42, LifecycleGeneration, harness.CurrentModel, force: false);

        Assert.IsNotNull(retry);
        Assert.HasCount(2, harness.PublishedCommands);
        Assert.AreEqual(harness.PublishedCommands[0].SnapshotRevision, harness.PublishedCommands[1].SnapshotRevision);
    }

    [TestMethod]
    public void SharedDbContext_ContainsMassTransitInboxAndOutboxEntities()
    {
        using var context = CreateSharedDbContext();
        var tableNames = context.Model.GetEntityTypes()
            .Select(entityType => entityType.GetTableName())
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        Assert.Contains("InboxState", tableNames);
        Assert.Contains("OutboxMessage", tableNames);
        Assert.Contains("OutboxState", tableNames);
    }

    private static HagalazDbContext CreateSharedDbContext()
    {
        var options = new DbContextOptionsBuilder<HagalazDbContext>()
            .UseMySQL("Server=localhost;Database=hagalaz;User=root;Password=;")
            .Options;
        return new HagalazDbContext(options);
    }

    private sealed class PersistenceHarness : IAsyncDisposable
    {
        private readonly HagalazDbContext _dbContext;
        private readonly ServiceProvider _mapperProvider;

        public PersistenceHarness(long initialRevision = 0)
        {
            State = new CharacterPersistenceState();
            State.Initialize(42, initialRevision, LifecycleGeneration);
            CurrentModel = new CharacterModel { SnapshotRevision = Math.Max(1, initialRevision) };
            PublishEndpoint = Substitute.For<IPublishEndpoint>();
            PublishEndpoint
                .Publish(Arg.Any<PersistCharacterCommand>(), Arg.Any<CancellationToken>())
                .Returns(async callInfo =>
                {
                    var command = callInfo.Arg<PersistCharacterCommand>()!;
                    PublishedCommands.Add(command);
                    if (PublishHandler is not null)
                    {
                        await PublishHandler(command, callInfo.Arg<CancellationToken>());
                    }

                    if (PublishException is not null)
                    {
                        throw PublishException;
                    }
                });
            _dbContext = Substitute.For<HagalazDbContext>(CreateDbContextOptions());
            _dbContext.SaveChangesAsync(Arg.Any<CancellationToken>())
                .Returns(_ => SaveChangesException is null
                    ? Task.FromResult(1)
                    : Task.FromException<int>(SaveChangesException));
            _mapperProvider = new ServiceCollection()
                .AddLogging()
                .AddAutoMapper(configuration => configuration.AddProfile<CharacterProfile>())
                .BuildServiceProvider();

            Service = new CharacterPersistenceService(
                NullLogger<CharacterPersistenceService>.Instance,
                _mapperProvider.GetRequiredService<AutoMapper.IMapper>(),
                PublishEndpoint,
                _dbContext,
                State);
        }

        public CharacterPersistenceState State { get; }
        public CharacterModel CurrentModel { get; set; }
        public IPublishEndpoint PublishEndpoint { get; }
        public List<PersistCharacterCommand> PublishedCommands { get; } = [];
        public CharacterPersistenceService Service { get; }
        public Exception? PublishException { get; set; }
        public Exception? SaveChangesException { get; set; }
        public Func<PersistCharacterCommand, CancellationToken, Task>? PublishHandler { get; set; }

        public async ValueTask DisposeAsync()
        {
            _mapperProvider.Dispose();
            await _dbContext.DisposeAsync();
        }
    }

    private static DbContextOptions<HagalazDbContext> CreateDbContextOptions() =>
        new DbContextOptionsBuilder<HagalazDbContext>()
            .UseMySQL("Server=localhost;Database=hagalaz;User=root;Password=;")
            .Options;
}
