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
        state.InitializeRevision(42, 4, 3);
        var previous = CreateReceipt(Guid.NewGuid(), state.NextRevision(42));
        state.MarkPending(42, "previous", previous);
        var mutation = state.WaitForNextCommitAsync(42, 3);
        state.Acknowledge(42, previous.CorrelationId, previous.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        Assert.IsFalse(mutation.IsCompleted);

        var conflict = CreateReceipt(Guid.NewGuid(), state.NextRevision(42));
        state.MarkPending(42, "conflict", conflict);
        state.Acknowledge(42, conflict.CorrelationId, conflict.SnapshotRevision, CharacterPersistenceOutcome.Conflict);
        Assert.IsFalse(mutation.IsCompleted);

        var newer = CreateReceipt(Guid.NewGuid(), state.NextRevision(42));
        state.MarkPending(42, "later", newer);
        state.Acknowledge(42, newer.CorrelationId, newer.SnapshotRevision, CharacterPersistenceOutcome.Duplicate);
        await mutation.WaitAsync(TimeSpan.FromSeconds(1));
    }

    [TestMethod]
    public void WatchNextCommit_CancelsWhenItsSessionIsReleased()
    {
        var state = new CharacterPersistenceState();
        state.InitializeRevision(42, 4, 3);
        var mutation = state.WaitForNextCommitAsync(42, 3);
        Assert.IsTrue(state.Release(42, 3));
        Assert.IsTrue(mutation.IsCanceled);
    }

    [TestMethod]
    public void Acknowledge_RequiresExactCorrelationAndRevision()
    {
        var state = new CharacterPersistenceState();
        var receipt = CreateReceipt(Guid.NewGuid(), 7);
        state.MarkPending(42, "fingerprint", receipt);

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
        var receipt = CreateReceipt(Guid.NewGuid(), 7);
        state.MarkPending(42, "fingerprint", receipt);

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
        var receipt = CreateReceipt(Guid.NewGuid(), 7);
        state.MarkPending(42, "fingerprint", receipt);

        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Duplicate);
        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Duplicate);

        Assert.IsTrue(state.IsPersisted(42, "fingerprint"));
    }

    [TestMethod]
    public void Acknowledge_CommittedThenConflictDoesNotUndoPersistedState()
    {
        var state = new CharacterPersistenceState();
        var receipt = CreateReceipt(Guid.NewGuid(), 7);
        state.MarkPending(42, "fingerprint", receipt);

        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Committed);
        state.Acknowledge(42, receipt.CorrelationId, receipt.SnapshotRevision, CharacterPersistenceOutcome.Conflict);

        Assert.IsTrue(state.IsPersisted(42, "fingerprint"));
        Assert.IsFalse(state.TryGetPending(42, out _));
    }

    [TestMethod]
    public void NextRevision_IsSeededAndRemainsMonotonic()
    {
        var state = new CharacterPersistenceState();
        state.InitializeRevision(42, 500);

        Assert.AreEqual(501L, state.NextRevision(42));
        state.InitializeRevision(42, 100);
        Assert.AreEqual(502L, state.NextRevision(42));
    }

    [TestMethod]
    public void InitializeRevision_RejectsNegativePersistedRevision()
    {
        var state = new CharacterPersistenceState();

        Assert.ThrowsExactly<ArgumentOutOfRangeException>(() => state.InitializeRevision(42, -1));
    }

    [TestMethod]
    public void Release_RemovesOnlyTheExactLifecycleAndAllowsFreshRevisionSequence()
    {
        var state = new CharacterPersistenceState();
        state.InitializeRevision(42, 500, 7);

        Assert.IsTrue(state.Release(42, 7));
        Assert.AreEqual(1L, state.NextRevision(42));
    }

    [TestMethod]
    public void Release_DoesNotRemoveStateOwnedByNewerLifecycle()
    {
        var state = new CharacterPersistenceState();
        state.InitializeRevision(42, 500, 7);
        state.InitializeRevision(42, 600, 8);

        Assert.IsFalse(state.Release(42, 7));
        Assert.AreEqual(601L, state.NextRevision(42));
    }

    [TestMethod]
    public void InitializeRevision_RejectsNewerLifecycleWhileOlderPersistenceIsPending()
    {
        var state = new CharacterPersistenceState();
        var receipt = CreateReceipt(Guid.NewGuid(), 7);
        state.InitializeRevision(42, 500, 7);
        state.MarkPending(42, "fingerprint", receipt);

        Assert.ThrowsExactly<InvalidOperationException>(() => state.InitializeRevision(42, 600, 8));

        Assert.IsTrue(state.TryGetPending(42, out var pending));
        Assert.AreSame(receipt, pending);
        Assert.AreEqual(501L, state.NextRevision(42));
    }

    [TestMethod]
    public async Task NextRevision_ConcurrentCallsRemainUniqueAndMonotonic()
    {
        var state = new CharacterPersistenceState();
        state.InitializeRevision(42, 100);

        var revisions = await Task.WhenAll(
            Enumerable.Range(0, 32).Select(_ => Task.Run(() => state.NextRevision(42))));

        Assert.AreEqual(revisions.Length, revisions.Distinct().Count());
        Assert.AreEqual(101L, revisions.Min());
        Assert.AreEqual(132L, revisions.Max());
    }

    [TestMethod]
    public async Task AcquireAsync_ForSameCharacter_RemainsSerializedAndCanBeReused()
    {
        var state = new CharacterPersistenceState();
        using var firstHandle = await state.AcquireAsync(42, CancellationToken.None);
        var secondHandleTask = state.AcquireAsync(42, CancellationToken.None);

        Assert.IsFalse(secondHandleTask.IsCompleted);
        firstHandle.Dispose();
        var secondHandle = await secondHandleTask;
        secondHandle.Dispose();

        using var thirdHandle = await state.AcquireAsync(42, CancellationToken.None);
    }

    private static CharacterPersistenceReceipt CreateReceipt(Guid correlationId, long revision) =>
        new(42, correlationId, revision);
}
