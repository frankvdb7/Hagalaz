using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Characters.Messages;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Data;
using Hagalaz.Services.GameWorld.Services.Model;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Services.GameWorld.Services
{
    public sealed class CharacterPersistenceService : ICharacterPersistenceService
    {
        private readonly ILogger<CharacterPersistenceService> _logger;
        private readonly IPublishEndpoint _publishEndpoint;
        private readonly HagalazDbContext _dbContext;
        private readonly ICharacterPersistenceState _state;

        public CharacterPersistenceService(
            ILogger<CharacterPersistenceService> logger,
            IPublishEndpoint publishEndpoint,
            HagalazDbContext dbContext,
            ICharacterPersistenceState state)
        {
            _logger = logger;
            _publishEndpoint = publishEndpoint;
            _dbContext = dbContext;
            _state = state;
        }

        public async Task<CharacterPersistenceReceipt?> PersistAsync(
            uint masterId,
            long lifecycleGeneration,
            CharacterModel model,
            bool force,
            CancellationToken cancellationToken = default)
        {
            if (model.SnapshotRevision <= 0)
            {
                throw new InvalidOperationException(
                    $"Character '{masterId}' persistence requires a snapshot revision reserved during capture.");
            }

            PersistCharacterCommand? command = null;
            string? fingerprint = null;

            while (true)
            {
                var preCheck = _state.PreCheckPersist(masterId, lifecycleGeneration, model.SnapshotRevision, force);
                switch (preCheck.Status)
                {
                    case CharacterPersistenceClaimStatus.Skipped:
                        return null;
                    case CharacterPersistenceClaimStatus.Rejected:
                        throw new InvalidOperationException(preCheck.RejectionReason);
                    case CharacterPersistenceClaimStatus.WaitForPending:
                        await preCheck.PendingReceipt!.WaitForSlotReleaseAsync(cancellationToken);
                        continue;
                }

                command ??= CreateCommand(model, masterId, model.SnapshotRevision);
                fingerprint ??= CharacterSnapshotFingerprint.Compute(command);

                var receipt = new CharacterPersistenceReceipt(
                    masterId,
                    command.CorrelationId,
                    model.SnapshotRevision);

                // Claim the pending slot atomically before publishing so a fast acknowledgement
                // cannot arrive before the producer has state to match it.
                var claim = _state.TryClaimPending(
                    masterId,
                    lifecycleGeneration,
                    model.SnapshotRevision,
                    fingerprint,
                    receipt,
                    force);

                switch (claim.Status)
                {
                    case CharacterPersistenceClaimStatus.Skipped:
                        return null;
                    case CharacterPersistenceClaimStatus.Rejected:
                        throw new InvalidOperationException(claim.RejectionReason);
                    case CharacterPersistenceClaimStatus.WaitForPending:
                        await claim.PendingReceipt!.WaitForSlotReleaseAsync(cancellationToken);
                        continue;
                    case CharacterPersistenceClaimStatus.Claimed:
                        break;
                    default:
                        throw new InvalidOperationException($"Unexpected persistence claim status: {claim.Status}.");
                }

                try
                {
                    await _publishEndpoint.Publish(command, cancellationToken);
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }
                catch
                {
                    _state.AbortPending(masterId, lifecycleGeneration, receipt);
                    throw;
                }

                _logger.LogDebug(
                    "Queued character {MasterId} snapshot revision {SnapshotRevision} in the EF bus outbox",
                    masterId,
                    model.SnapshotRevision);
                return receipt;
            }
        }

        public Task<CharacterPersistenceOutcome> WaitForAcknowledgementAsync(
            CharacterPersistenceReceipt receipt,
            CancellationToken cancellationToken = default) => receipt.WaitAsync(cancellationToken);

        internal static PersistCharacterCommand CreateCommand(CharacterModel model, uint masterId, long snapshotRevision) =>
            new(
                Guid.NewGuid(),
                masterId,
                CharacterModelMappings.ToMessage(model.Appearance),
                CharacterModelMappings.ToMessage(model.Details),
                CharacterModelMappings.ToMessage(model.Statistics),
                CharacterModelMappings.ToMessage(model.ItemCollection),
                CharacterModelMappings.ToMessage(model.Familiar),
                CharacterModelMappings.ToMessage(model.Music),
                CharacterModelMappings.ToMessage(model.Farming),
                CharacterModelMappings.ToMessage(model.Slayer),
                CharacterModelMappings.ToMessage(model.Notes),
                CharacterModelMappings.ToMessage(model.Profile),
                CharacterModelMappings.ToMessage(model.ItemAppearanceCollection),
                CharacterModelMappings.ToMessage(model.State),
                snapshotRevision)
            {
                HousePlan = model.HousePlan
            };
    }

    public sealed class CharacterPersistenceState :
        ICharacterPersistenceState,
        ICharacterPersistenceLifecycle,
        ICharacterPersistenceAcknowledgement
    {
        private readonly Dictionary<uint, PersistenceEntry> _entries = new();
        private readonly object _gate = new();

        public void Initialize(uint masterId, long persistedRevision, long lifecycleGeneration)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(persistedRevision);
            ArgumentOutOfRangeException.ThrowIfNegative(lifecycleGeneration);

            lock (_gate)
            {
                if (!_entries.TryGetValue(masterId, out var entry))
                {
                    _entries.Add(masterId, new PersistenceEntry
                    {
                        Revision = persistedRevision,
                        LifecycleGeneration = lifecycleGeneration
                    });
                    return;
                }

                if (entry.Pending is not null && lifecycleGeneration > entry.LifecycleGeneration)
                {
                    throw new InvalidOperationException(
                        $"Character '{masterId}' cannot initialize lifecycle {lifecycleGeneration} while lifecycle {entry.LifecycleGeneration} has a pending persistence operation.");
                }

                entry.Revision = Math.Max(entry.Revision, persistedRevision);
                if (lifecycleGeneration > entry.LifecycleGeneration)
                {
                    entry.NextCommit?.Completion.TrySetCanceled();
                    entry.NextCommit = null;
                    entry.LifecycleGeneration = lifecycleGeneration;
                    entry.PersistedFingerprint = null;
                }
            }
        }

        public bool TryAllocateRevision(uint masterId, long lifecycleGeneration, out long snapshotRevision)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(lifecycleGeneration);

            lock (_gate)
            {
                if (!_entries.TryGetValue(masterId, out var entry) ||
                    entry.LifecycleGeneration != lifecycleGeneration)
                {
                    snapshotRevision = 0;
                    return false;
                }

                snapshotRevision = entry.Revision = checked(entry.Revision + 1);
                return true;
            }
        }

        public CharacterPersistenceReleaseResult Release(uint masterId, long lifecycleGeneration)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(lifecycleGeneration);

            lock (_gate)
            {
                if (!_entries.TryGetValue(masterId, out var entry))
                {
                    return CharacterPersistenceReleaseResult.AlreadyAbsent;
                }

                if (entry.LifecycleGeneration < lifecycleGeneration)
                {
                    throw new InvalidOperationException(
                        $"Character '{masterId}' persistence state is older than lifecycle {lifecycleGeneration}.");
                }

                if (entry.LifecycleGeneration > lifecycleGeneration)
                {
                    return CharacterPersistenceReleaseResult.Superseded;
                }

                if (entry.Pending is not null)
                {
                    return CharacterPersistenceReleaseResult.PendingPersistence;
                }

                entry.NextCommit?.Completion.TrySetCanceled();
                _entries.Remove(masterId);
                return CharacterPersistenceReleaseResult.Released;
            }
        }

        public CharacterPersistenceClaimResult PreCheckPersist(
            uint masterId,
            long lifecycleGeneration,
            long snapshotRevision,
            bool force)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(lifecycleGeneration);

            lock (_gate)
            {
                return EvaluateAvailabilityLocked(masterId, lifecycleGeneration, snapshotRevision, force, out _);
            }
        }

        public CharacterPersistenceClaimResult TryClaimPending(
            uint masterId,
            long lifecycleGeneration,
            long snapshotRevision,
            string fingerprint,
            CharacterPersistenceReceipt receipt,
            bool force)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(lifecycleGeneration);

            lock (_gate)
            {
                var availability = EvaluateAvailabilityLocked(masterId, lifecycleGeneration, snapshotRevision, force, out var entry);
                if (availability.Status != CharacterPersistenceClaimStatus.Proceed)
                {
                    return availability;
                }

                if (!force && entry!.PersistedFingerprint == fingerprint)
                {
                    return CharacterPersistenceClaimResult.Skipped();
                }

                entry!.Pending = new PendingSnapshot(fingerprint, receipt);
                return CharacterPersistenceClaimResult.Claimed();
            }
        }

        public void AbortPending(uint masterId, long lifecycleGeneration, CharacterPersistenceReceipt receipt)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(lifecycleGeneration);

            lock (_gate)
            {
                if (_entries.TryGetValue(masterId, out var entry) &&
                    entry.LifecycleGeneration == lifecycleGeneration &&
                    entry.Pending is { } pending &&
                    ReferenceEquals(pending.Receipt, receipt))
                {
                    entry.Pending = null;
                }
            }

            receipt.TryAbort();
        }

        public void Acknowledge(uint masterId, Guid correlationId, long snapshotRevision, CharacterPersistenceOutcome outcome)
        {
            lock (_gate)
            {
                if (!_entries.TryGetValue(masterId, out var entry) ||
                    entry.Pending is not { } pending ||
                    pending.Receipt.CorrelationId != correlationId ||
                    pending.Receipt.SnapshotRevision != snapshotRevision)
                {
                    return;
                }

                if (!pending.Receipt.TryAcknowledge(outcome))
                {
                    return;
                }

                entry.Pending = null;
                if (outcome is CharacterPersistenceOutcome.Committed or CharacterPersistenceOutcome.Duplicate)
                {
                    entry.PersistedFingerprint = pending.Fingerprint;
                    if (entry.NextCommit is { } nextCommit && nextCommit.Revision <= snapshotRevision)
                    {
                        entry.NextCommit = null;
                        nextCommit.Completion.TrySetResult();
                    }
                }
            }
        }

        internal Task WaitForNextCommitAsync(uint masterId, long lifecycleGeneration)
        {
            lock (_gate)
            {
                var entry = _entries[masterId];
                if (entry.LifecycleGeneration != lifecycleGeneration || entry.NextCommit is not null)
                    throw new InvalidOperationException($"Cannot watch the next snapshot for character {masterId}.");

                var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                entry.NextCommit = (checked(entry.Revision + 1), completion);
                return completion.Task;
            }
        }

        internal bool IsPersisted(uint masterId, string fingerprint)
        {
            lock (_gate)
            {
                return _entries.TryGetValue(masterId, out var entry) && entry.PersistedFingerprint == fingerprint;
            }
        }

        internal bool TryGetPending(uint masterId, out CharacterPersistenceReceipt receipt)
        {
            lock (_gate)
            {
                if (_entries.TryGetValue(masterId, out var entry) && entry.Pending is { } pending)
                {
                    receipt = pending.Receipt;
                    return true;
                }

                receipt = null!;
                return false;
            }
        }

        private CharacterPersistenceClaimResult EvaluateAvailabilityLocked(
            uint masterId,
            long lifecycleGeneration,
            long snapshotRevision,
            bool force,
            out PersistenceEntry? entry)
        {
            if (!_entries.TryGetValue(masterId, out entry) || entry.LifecycleGeneration != lifecycleGeneration)
            {
                return force
                    ? CharacterPersistenceClaimResult.Rejected(
                        $"Character '{masterId}' persistence lifecycle {lifecycleGeneration} is not active.")
                    : CharacterPersistenceClaimResult.Skipped();
            }

            if (entry.Pending is { } pending)
            {
                if (!pending.Receipt.IsCompleted)
                {
                    return force
                        ? CharacterPersistenceClaimResult.WaitForPending(pending.Receipt)
                        : CharacterPersistenceClaimResult.Skipped();
                }

                entry.Pending = null;
            }

            if (entry.Revision > snapshotRevision)
            {
                return force
                    ? CharacterPersistenceClaimResult.Rejected(
                        $"Character '{masterId}' snapshot revision {snapshotRevision} is older than a newer captured snapshot.")
                    : CharacterPersistenceClaimResult.Skipped();
            }

            return CharacterPersistenceClaimResult.Proceed();
        }

        private sealed class PersistenceEntry
        {
            public long Revision { get; set; }
            public long LifecycleGeneration { get; set; }
            public string? PersistedFingerprint { get; set; }
            public PendingSnapshot? Pending { get; set; }
            public (long Revision, TaskCompletionSource Completion)? NextCommit { get; set; }
        }

        private sealed record PendingSnapshot(string Fingerprint, CharacterPersistenceReceipt Receipt);
    }
}
