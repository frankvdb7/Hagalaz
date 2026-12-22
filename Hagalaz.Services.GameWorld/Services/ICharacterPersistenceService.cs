using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Characters.Messages;
using Hagalaz.Services.GameWorld.Services.Model;

namespace Hagalaz.Services.GameWorld.Services
{
    public enum CharacterPersistenceReleaseResult
    {
        Released,
        AlreadyAbsent,
        PendingPersistence,
        Superseded
    }

    public enum CharacterPersistenceClaimStatus
    {
        Claimed,
        Proceed,
        WaitForPending,
        Skipped,
        Rejected
    }

    public readonly record struct CharacterPersistenceClaimResult(
        CharacterPersistenceClaimStatus Status,
        CharacterPersistenceReceipt? PendingReceipt = null,
        string? RejectionReason = null)
    {
        public static CharacterPersistenceClaimResult Claimed() => new(CharacterPersistenceClaimStatus.Claimed);
        public static CharacterPersistenceClaimResult Proceed() => new(CharacterPersistenceClaimStatus.Proceed);
        public static CharacterPersistenceClaimResult WaitForPending(CharacterPersistenceReceipt receipt) =>
            new(CharacterPersistenceClaimStatus.WaitForPending, PendingReceipt: receipt);
        public static CharacterPersistenceClaimResult Skipped() => new(CharacterPersistenceClaimStatus.Skipped);
        public static CharacterPersistenceClaimResult Rejected(string reason) =>
            new(CharacterPersistenceClaimStatus.Rejected, RejectionReason: reason);
    }

    public sealed class CharacterPersistenceReceipt
    {
        private readonly TaskCompletionSource<CharacterPersistenceOutcome> _acknowledgement =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _slotReleased =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public CharacterPersistenceReceipt(uint masterId, Guid correlationId, long snapshotRevision)
        {
            MasterId = masterId;
            CorrelationId = correlationId;
            SnapshotRevision = snapshotRevision;
        }

        public uint MasterId { get; }
        public Guid CorrelationId { get; }
        public long SnapshotRevision { get; }
        internal bool IsCompleted => _acknowledgement.Task.IsCompleted;

        internal bool TryAcknowledge(CharacterPersistenceOutcome outcome)
        {
            if (!_acknowledgement.TrySetResult(outcome))
            {
                return false;
            }

            _slotReleased.TrySetResult();
            return true;
        }

        internal void TryAbort() => _slotReleased.TrySetResult();

        internal Task<CharacterPersistenceOutcome> WaitAsync(CancellationToken cancellationToken) =>
            _acknowledgement.Task.WaitAsync(cancellationToken);

        internal Task WaitForSlotReleaseAsync(CancellationToken cancellationToken) =>
            _slotReleased.Task.WaitAsync(cancellationToken);
    }

    public interface ICharacterPersistenceLifecycle
    {
        void Initialize(uint masterId, long persistedRevision, long lifecycleGeneration);
        bool TryAllocateRevision(uint masterId, long lifecycleGeneration, out long snapshotRevision);
        CharacterPersistenceReleaseResult Release(uint masterId, long lifecycleGeneration);
    }

    public interface ICharacterPersistenceAcknowledgement
    {
        void Acknowledge(uint masterId, Guid correlationId, long snapshotRevision, CharacterPersistenceOutcome outcome);
    }

    public interface ICharacterPersistenceState
    {
        CharacterPersistenceClaimResult PreCheckPersist(
            uint masterId,
            long lifecycleGeneration,
            long snapshotRevision,
            bool force);

        CharacterPersistenceClaimResult TryClaimPending(
            uint masterId,
            long lifecycleGeneration,
            long snapshotRevision,
            string fingerprint,
            CharacterPersistenceReceipt receipt,
            bool force);

        void AbortPending(uint masterId, long lifecycleGeneration, CharacterPersistenceReceipt receipt);
    }

    public interface ICharacterPersistenceService
    {
        Task<CharacterPersistenceReceipt?> PersistAsync(
            uint masterId,
            long lifecycleGeneration,
            CharacterModel snapshot,
            bool force,
            CancellationToken cancellationToken = default);

        Task<CharacterPersistenceOutcome> WaitForAcknowledgementAsync(
            CharacterPersistenceReceipt receipt,
            CancellationToken cancellationToken = default);
    }
}
