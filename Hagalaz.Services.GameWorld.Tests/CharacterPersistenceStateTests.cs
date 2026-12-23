using Hagalaz.Characters.Messages;
using Hagalaz.Services.GameWorld.Services;

namespace Hagalaz.Services.GameWorld.Tests;

[TestClass]
public sealed class CharacterPersistenceStateTests
{
    [TestMethod]
    public async Task WatchNextCommit_IgnoresOlderAndConflictingReceiptsAndAcceptsANewerCapture()
    {
        var state = new CharacterPersistenceState();
        state.Initialize(42, 4, lifecycleGeneration: 3);
        Assert.IsTrue(state.TryAllocateRevision(42, 3, out var previousRevision));
        var previous = CreateReceipt(Guid.NewGuid(), previousRevision);
        Assert.AreEqual(CharacterPersistenceClaimStatus.Claimed,
            state.TryClaimPending(42, 3, previousRevision, "previous", previous, force: false).Status);
        var mutation = state.WaitForNextCommitAsync(42, 3);
        state.Acknowledge(42, previous.CorrelationId, previous.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        Assert.IsFalse(mutation.IsCompleted);

        Assert.IsTrue(state.TryAllocateRevision(42, 3, out var conflictRevision));
        var conflict = CreateReceipt(Guid.NewGuid(), conflictRevision);
        Assert.AreEqual(CharacterPersistenceClaimStatus.Claimed,
            state.TryClaimPending(42, 3, conflictRevision, "conflict", conflict, force: false).Status);
        state.Acknowledge(42, conflict.CorrelationId, conflict.SnapshotRevision, CharacterPersistenceOutcome.Conflict);
        Assert.IsFalse(mutation.IsCompleted);

        Assert.IsTrue(state.TryAllocateRevision(42, 3, out var newerRevision));
        var newer = CreateReceipt(Guid.NewGuid(), newerRevision);
        Assert.AreEqual(CharacterPersistenceClaimStatus.Claimed,
            state.TryClaimPending(42, 3, newerRevision, "later", newer, force: false).Status);
        state.Acknowledge(42, newer.CorrelationId, newer.SnapshotRevision, CharacterPersistenceOutcome.Duplicate);
        await mutation.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    public void WatchNextCommit_CancelsWhenItsSessionIsReleased()
    {
        var state = new CharacterPersistenceState();
        state.Initialize(42, 4, lifecycleGeneration: 3);
        var mutation = state.WaitForNextCommitAsync(42, 3);
        Assert.AreEqual(CharacterPersistenceReleaseResult.Released, state.Release(42, 3));
        Assert.IsTrue(mutation.IsCanceled);
    }

    [TestMethod]
    public void Acknowledge_RequiresExactCorrelationAndRevision()
    {
        var state = new CharacterPersistenceState();
        state.Initialize(42, 6, lifecycleGeneration: 1);
        var receipt = CreateReceipt(Guid.NewGuid(), 7);
        Assert.AreEqual(
            CharacterPersistenceClaimStatus.Claimed,
            state.TryClaimPending(42, 1, 7, "fingerprint", receipt, force: false).Status);

        state.Acknowledge(42, Guid.NewGuid(), 7, CharacterPersistenceOutcome.Committed);
        Assert.IsFalse(state.IsPersisted(42, "fingerprint"));
        state.Acknowledge(42, receipt.CorrelationId, 6, CharacterPersistenceOutcome.Committed);
        Assert.IsFalse(state.IsPersisted(42, "fingerprint"));

        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        Assert.IsTrue(state.IsPersisted(42, "fingerprint"));
    }

    [TestMethod]
    public void Acknowledge_ConflictIsTerminalAndDoesNotPersistFingerprint()
    {
        var state = new CharacterPersistenceState();
        state.Initialize(42, 6, lifecycleGeneration: 1);
        var receipt = CreateReceipt(Guid.NewGuid(), 7);
        Assert.AreEqual(
            CharacterPersistenceClaimStatus.Claimed,
            state.TryClaimPending(42, 1, 7, "fingerprint", receipt, force: false).Status);

        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Conflict);

        Assert.IsFalse(state.IsPersisted(42, "fingerprint"));
        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        Assert.IsFalse(state.IsPersisted(42, "fingerprint"));
        Assert.IsFalse(state.TryGetPending(42, out _));
    }

    [TestMethod]
    public void Acknowledge_DuplicateIsIdempotent()
    {
        var state = new CharacterPersistenceState();
        state.Initialize(42, 6, lifecycleGeneration: 1);
        var receipt = CreateReceipt(Guid.NewGuid(), 7);
        Assert.AreEqual(
            CharacterPersistenceClaimStatus.Claimed,
            state.TryClaimPending(42, 1, 7, "fingerprint", receipt, force: false).Status);

        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Duplicate);
        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Duplicate);

        Assert.IsTrue(state.IsPersisted(42, "fingerprint"));
    }

    [TestMethod]
    public void Acknowledge_CommittedThenConflictDoesNotUndoPersistedState()
    {
        var state = new CharacterPersistenceState();
        state.Initialize(42, 6, lifecycleGeneration: 1);
        var receipt = CreateReceipt(Guid.NewGuid(), 7);
        Assert.AreEqual(
            CharacterPersistenceClaimStatus.Claimed,
            state.TryClaimPending(42, 1, 7, "fingerprint", receipt, force: false).Status);

        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Conflict);

        Assert.IsTrue(state.IsPersisted(42, "fingerprint"));
        Assert.IsFalse(state.TryGetPending(42, out _));
    }

    [TestMethod]
    public void TryAllocateRevision_RequiresInitializedLifecycleAndDoesNotImplicitlyCreateEntry()
    {
        var state = new CharacterPersistenceState();

        Assert.IsFalse(state.TryAllocateRevision(42, 7, out var revision));
        Assert.AreEqual(0L, revision);
        Assert.AreEqual(CharacterPersistenceReleaseResult.AlreadyAbsent, state.Release(42, 7));

        state.Initialize(42, 500, 7);
        Assert.IsFalse(state.TryAllocateRevision(42, 6, out _));
        Assert.IsTrue(state.TryAllocateRevision(42, 7, out revision));
        Assert.AreEqual(501L, revision);
        state.Initialize(42, 100, 7);
        Assert.IsTrue(state.TryAllocateRevision(42, 7, out revision));
        Assert.AreEqual(502L, revision);
    }

    [TestMethod]
    public void Initialize_RejectsNegativePersistedRevisionOrGeneration()
    {
        var state = new CharacterPersistenceState();

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => state.Initialize(42, -1, 1));
        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => state.Initialize(42, 0, -1));
    }

    [TestMethod]
    public void Release_RemovesOnlyTheExactLifecycleAndAllowsFreshRevisionSequence()
    {
        var state = new CharacterPersistenceState();
        state.Initialize(42, 500, 7);

        Assert.AreEqual(CharacterPersistenceReleaseResult.Released, state.Release(42, 7));
        Assert.IsFalse(state.TryAllocateRevision(42, 7, out _));

        state.Initialize(42, 0, 8);
        Assert.IsTrue(state.TryAllocateRevision(42, 8, out var revision));
        Assert.AreEqual(1L, revision);
    }

    [TestMethod]
    public void Release_DoesNotRemoveStateOwnedByNewerLifecycle()
    {
        var state = new CharacterPersistenceState();
        state.Initialize(42, 500, 7);
        state.Initialize(42, 600, 8);

        Assert.AreEqual(CharacterPersistenceReleaseResult.Superseded, state.Release(42, 7));
        Assert.IsTrue(state.TryAllocateRevision(42, 8, out var revision));
        Assert.AreEqual(601L, revision);
    }

    [TestMethod]
    public void Initialize_RejectsNewerLifecycleWhileOlderPersistenceIsPending()
    {
        var state = new CharacterPersistenceState();
        var receipt = CreateReceipt(Guid.NewGuid(), 501);
        state.Initialize(42, 500, 7);
        Assert.AreEqual(
            CharacterPersistenceClaimStatus.Claimed,
            state.TryClaimPending(42, 7, 501, "fingerprint", receipt, force: false).Status);

        Assert.ThrowsExactly<InvalidOperationException>(() => state.Initialize(42, 600, 8));

        Assert.IsTrue(state.TryGetPending(42, out var pending));
        Assert.AreSame(receipt, pending);
        Assert.IsTrue(state.TryAllocateRevision(42, 7, out var revision));
        Assert.AreEqual(501L, revision);
    }

    [TestMethod]
    public async Task TryAllocateRevision_ConcurrentCallsRemainUniqueAndMonotonic()
    {
        var state = new CharacterPersistenceState();
        state.Initialize(42, 100, 7);

        var revisions = await Task.WhenAll(
            Enumerable.Range(0, 32).Select(_ => Task.Run(() =>
            {
                Assert.IsTrue(state.TryAllocateRevision(42, 7, out var revision));
                return revision;
            })));

        Assert.AreEqual(revisions.Length, revisions.Distinct().Count());
        Assert.AreEqual(101L, revisions.Min());
        Assert.AreEqual(132L, revisions.Max());
    }

    [TestMethod]
    public void TryClaimPending_ObsoleteOrReleasedLifecycleSkipsNormalAndRejectsForced()
    {
        var state = new CharacterPersistenceState();
        var receipt = CreateReceipt(Guid.NewGuid(), 1);

        Assert.AreEqual(
            CharacterPersistenceClaimStatus.Skipped,
            state.TryClaimPending(42, 7, 1, "fp", receipt, force: false).Status);
        Assert.AreEqual(
            CharacterPersistenceClaimStatus.Rejected,
            state.TryClaimPending(42, 7, 1, "fp", receipt, force: true).Status);
        Assert.AreEqual(CharacterPersistenceReleaseResult.AlreadyAbsent, state.Release(42, 7));
    }

    private static CharacterPersistenceReceipt CreateReceipt(Guid correlationId, long revision) =>
        new(42, correlationId, revision);
}
