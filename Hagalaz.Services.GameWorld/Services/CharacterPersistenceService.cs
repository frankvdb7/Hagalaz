using System.Threading;
using System.Threading.Tasks;
using AutoMapper;
using Hagalaz.Characters.Messages;
using Hagalaz.Data;
using Hagalaz.Characters.Messages.Model;
using Hagalaz.Services.GameWorld.Services.Model;
using MassTransit;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Services.GameWorld.Services
{
    public sealed class CharacterPersistenceService : ICharacterPersistenceService
    {
        private readonly ILogger<CharacterPersistenceService> _logger;
        private readonly IMapper _mapper;
        private readonly IPublishEndpoint _publishEndpoint;
        private readonly HagalazDbContext _dbContext;
        private readonly CharacterPersistenceState _state;

        public CharacterPersistenceService(
            ILogger<CharacterPersistenceService> logger,
            IMapper mapper,
            IPublishEndpoint publishEndpoint,
            HagalazDbContext dbContext,
            CharacterPersistenceState state)
        {
            _logger = logger;
            _mapper = mapper;
            _publishEndpoint = publishEndpoint;
            _dbContext = dbContext;
            _state = state;
        }

        public async Task<CharacterPersistenceReceipt?> PersistAsync(
            uint masterId,
            CharacterModel model,
            bool force,
            CancellationToken cancellationToken = default)
        {
            using var characterLock = await _state.AcquireAsync(masterId, cancellationToken);
            while (true)
            {
                if (_state.TryGetPending(masterId, out var pending))
                {
                    if (!pending.IsCompleted)
                    {
                        if (!force)
                        {
                            return null;
                        }

                        await pending.WaitAsync(cancellationToken);
                    }

                    _state.RemovePending(masterId, pending);
                    continue;
                }

                if (model.SnapshotRevision <= 0)
                {
                    throw new InvalidOperationException(
                        $"Character '{masterId}' persistence requires a snapshot revision reserved during capture.");
                }

                if (_state.IsRevisionSuperseded(masterId, model.SnapshotRevision))
                {
                    if (force)
                    {
                        throw new InvalidOperationException(
                            $"Character '{masterId}' snapshot revision {model.SnapshotRevision} is older than a newer captured snapshot.");
                    }

                    return null;
                }

                var command = CreateCommand(_mapper, model, masterId, model.SnapshotRevision);
                var fingerprint = CharacterSnapshotFingerprint.Compute(command);

                if (!force && _state.IsPersisted(masterId, fingerprint))
                {
                    return null;
                }

                var receipt = new CharacterPersistenceReceipt(
                    masterId,
                    command.CorrelationId,
                    model.SnapshotRevision);

                // Record the snapshot before publishing so a fast acknowledgement cannot arrive
                // before the producer has state to match it.
                _state.MarkPending(masterId, fingerprint, receipt);

                try
                {
                    await _publishEndpoint.Publish(command, cancellationToken);
                    await _dbContext.SaveChangesAsync(cancellationToken);
                }
                catch
                {
                    _state.RemovePending(masterId, receipt);
                    throw;
                }

                _logger.LogDebug("Queued character {MasterId} snapshot revision {SnapshotRevision} in the EF bus outbox", masterId, model.SnapshotRevision);
                return receipt;
            }
        }

        public void InitializeRevision(uint masterId, long persistedRevision) => _state.InitializeRevision(masterId, persistedRevision);

        public void InitializeRevision(uint masterId, long persistedRevision, long lifecycleGeneration) =>
            _state.InitializeRevision(masterId, persistedRevision, lifecycleGeneration);

        public bool Release(uint masterId, long lifecycleGeneration) => _state.Release(masterId, lifecycleGeneration);

        public Task<CharacterPersistenceOutcome> WaitForAcknowledgementAsync(
            CharacterPersistenceReceipt receipt,
            CancellationToken cancellationToken = default) => receipt.WaitAsync(cancellationToken);

        public void Acknowledge(
            uint masterId,
            Guid correlationId,
            long snapshotRevision,
            CharacterPersistenceOutcome outcome) =>
            _state.Acknowledge(masterId, correlationId, snapshotRevision, outcome);

        internal static PersistCharacterCommand CreateCommand(IMapper mapper, CharacterModel model, uint masterId, long snapshotRevision) =>
            new(
                Guid.NewGuid(),
                masterId,
                mapper.Map<AppearanceDto>(model.Appearance),
                mapper.Map<DetailsDto>(model.Details),
                mapper.Map<StatisticsDto>(model.Statistics),
                mapper.Map<ItemCollectionDto>(model.ItemCollection),
                mapper.Map<FamiliarDto?>(model.Familiar),
                mapper.Map<MusicDto>(model.Music),
                mapper.Map<FarmingDto>(model.Farming),
                mapper.Map<SlayerDto>(model.Slayer),
                mapper.Map<NotesDto>(model.Notes),
                mapper.Map<ProfileDto>(model.Profile),
                mapper.Map<ItemAppearanceCollectionDto>(model.ItemAppearanceCollection),
                mapper.Map<StateDto>(model.State),
                snapshotRevision)
            {
                HousePlan = model.HousePlan
            };

    }

    public sealed class CharacterPersistenceState
    {
        internal enum LogoutPersistenceReleaseResult
        {
            Released,
            AlreadyAbsent,
            PendingPersistence,
            Superseded
        }

        private readonly Dictionary<uint, PersistenceEntry> _entries = new();
        private readonly object _stateGate = new();
        private readonly Dictionary<uint, LockEntry> _locks = new();
        private readonly object _lockRegistryGate = new();

        public async Task<IDisposable> AcquireAsync(uint masterId, CancellationToken cancellationToken)
        {
            LockEntry entry;
            lock (_lockRegistryGate)
            {
                if (!_locks.TryGetValue(masterId, out entry!))
                {
                    entry = new LockEntry();
                    _locks.Add(masterId, entry);
                }

                entry.References++;
            }

            try
            {
                await entry.Semaphore.WaitAsync(cancellationToken);
                return new Releaser(this, masterId, entry);
            }
            catch
            {
                ReleaseReference(masterId, entry);
                throw;
            }
        }

        public bool IsPersisted(uint masterId, string fingerprint)
        {
            lock (_stateGate)
            {
                return _entries.TryGetValue(masterId, out var entry) && entry.PersistedFingerprint == fingerprint;
            }
        }

        public void InitializeRevision(uint masterId, long persistedRevision) =>
            InitializeRevision(masterId, persistedRevision, lifecycleGeneration: 0);

        public void InitializeRevision(uint masterId, long persistedRevision, long lifecycleGeneration)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(persistedRevision);
            ArgumentOutOfRangeException.ThrowIfNegative(lifecycleGeneration);
            lock (_stateGate)
            {
                var entry = GetOrCreateEntry(masterId);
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
                }
                if (lifecycleGeneration > 0 || entry.LifecycleGeneration == 0)
                {
                    entry.LifecycleGeneration = Math.Max(entry.LifecycleGeneration, lifecycleGeneration);
                }
            }
        }

        public bool Release(uint masterId, long lifecycleGeneration)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(lifecycleGeneration);
            lock (_stateGate)
            {
                if (!_entries.TryGetValue(masterId, out var entry) ||
                    entry.LifecycleGeneration != lifecycleGeneration ||
                    entry.Pending is not null)
                {
                    return false;
                }

                entry.NextCommit?.Completion.TrySetCanceled();
                return _entries.Remove(masterId);
            }
        }

        internal LogoutPersistenceReleaseResult ReleaseForLogout(uint masterId, long lifecycleGeneration)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(lifecycleGeneration);
            lock (_stateGate)
            {
                if (!_entries.TryGetValue(masterId, out var entry))
                {
                    return LogoutPersistenceReleaseResult.AlreadyAbsent;
                }

                if (entry.LifecycleGeneration < lifecycleGeneration)
                {
                    throw new InvalidOperationException(
                        $"Character '{masterId}' persistence state is older than logout lifecycle {lifecycleGeneration}.");
                }

                if (entry.LifecycleGeneration > lifecycleGeneration)
                {
                    return LogoutPersistenceReleaseResult.Superseded;
                }

                if (entry.Pending is not null)
                {
                    return LogoutPersistenceReleaseResult.PendingPersistence;
                }

                entry.NextCommit?.Completion.TrySetCanceled();
                _entries.Remove(masterId);
                return LogoutPersistenceReleaseResult.Released;
            }
        }

        public long NextRevision(uint masterId)
        {
            lock (_stateGate)
            {
                var entry = GetOrCreateEntry(masterId);
                return entry.Revision = checked(entry.Revision + 1);
            }
        }

        public bool IsRevisionSuperseded(uint masterId, long snapshotRevision)
        {
            lock (_stateGate)
            {
                return _entries.TryGetValue(masterId, out var entry) && entry.Revision > snapshotRevision;
            }
        }

        internal Task WaitForNextCommitAsync(uint masterId, long lifecycleGeneration)
        {
            lock (_stateGate)
            {
                var entry = _entries[masterId];
                if (entry.LifecycleGeneration != lifecycleGeneration || entry.NextCommit is not null)
                    throw new InvalidOperationException($"Cannot watch the next snapshot for character {masterId}.");

                var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                entry.NextCommit = (checked(entry.Revision + 1), completion);
                return completion.Task;
            }
        }

        public void MarkPending(uint masterId, string fingerprint, CharacterPersistenceReceipt receipt)
        {
            lock (_stateGate)
            {
                var entry = GetOrCreateEntry(masterId);
                if (entry.Pending is not null)
                {
                    throw new InvalidOperationException($"Character '{masterId}' already has an unacknowledged persistence operation.");
                }

                entry.Pending = new PendingSnapshot(fingerprint, receipt);
            }
        }

        public bool TryGetPending(uint masterId, out CharacterPersistenceReceipt receipt)
        {
            lock (_stateGate)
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

        public void RemovePending(uint masterId, CharacterPersistenceReceipt receipt)
        {
            lock (_stateGate)
            {
                if (_entries.TryGetValue(masterId, out var entry) &&
                    entry.Pending is { } pending &&
                    ReferenceEquals(pending.Receipt, receipt))
                {
                    entry.Pending = null;
                }
            }
        }

        public void Acknowledge(uint masterId, Guid correlationId, long snapshotRevision, CharacterPersistenceOutcome outcome)
        {
            lock (_stateGate)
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

        private PersistenceEntry GetOrCreateEntry(uint masterId)
        {
            if (!_entries.TryGetValue(masterId, out var entry))
            {
                entry = new PersistenceEntry();
                _entries.Add(masterId, entry);
            }

            return entry;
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

        private void Release(uint masterId, LockEntry entry)
        {
            entry.Semaphore.Release();
            ReleaseReference(masterId, entry);
        }

        private void ReleaseReference(uint masterId, LockEntry entry)
        {
            LockEntry? entryToDispose = null;
            lock (_lockRegistryGate)
            {
                entry.References--;
                if (entry.References == 0 && _locks.Remove(masterId))
                {
                    entryToDispose = entry;
                }
            }

            if (entryToDispose != null)
            {
                entryToDispose.Semaphore.Dispose();
            }
        }

        private sealed class LockEntry
        {
            public SemaphoreSlim Semaphore { get; } = new(1, 1);
            public int References { get; set; }
        }

        private sealed class Releaser : IDisposable
        {
            private readonly CharacterPersistenceState _owner;
            private readonly uint _masterId;
            private readonly LockEntry _entry;
            private int _released;

            public Releaser(CharacterPersistenceState owner, uint masterId, LockEntry entry)
            {
                _owner = owner;
                _masterId = masterId;
                _entry = entry;
            }

            public void Dispose()
            {
                if (Interlocked.Exchange(ref _released, 1) == 0)
                {
                    _owner.Release(_masterId, _entry);
                }
            }
        }
    }
}
