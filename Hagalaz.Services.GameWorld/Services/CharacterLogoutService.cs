using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Hagalaz.Characters.Messages;
using Hagalaz.Game.Abstractions.Mediator;
using Hagalaz.Game.Abstractions.Model;
using Hagalaz.Game.Abstractions.Model.Creatures.Characters;
using Hagalaz.Game.Abstractions.Services;
using Hagalaz.Game.Abstractions.Tasks;
using Hagalaz.Game.Messages.Mediator;
using Hagalaz.Services.GameWorld.Mediator;
using Hagalaz.Services.GameWorld.Metrics;
using Hagalaz.Services.GameWorld.Services.Model;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Hagalaz.Services.GameWorld.Services;

public enum LogoutPhase
{
    Detaching,
    InProgress,
    RecoveryPending,
    Conflicted
}

public enum LogoutStartStatus
{
    NeedsDetach,
    ResumeFinalization,
    AlreadyInProgress,
    Conflicted
}

public sealed record LogoutLease(
    Guid ClaimId,
    ICharacter Character,
    IGameSession Session,
    uint MasterId,
    long SessionGeneration,
    string ConnectionId,
    CharacterModel Snapshot,
    CharacterPersistenceReceipt? PersistenceReceipt,
    bool PersistenceAcknowledged,
    bool SessionRemoved);

public readonly record struct LogoutStartResult(
    LogoutStartStatus Status,
    TaskCompletionSource<CharacterModel>? DetachCompletion = null,
    LogoutLease? Lease = null)
{
    public static LogoutStartResult NeedsDetach(TaskCompletionSource<CharacterModel> detachCompletion) =>
        new(LogoutStartStatus.NeedsDetach, DetachCompletion: detachCompletion);

    public static LogoutStartResult ResumeFinalization(LogoutLease lease) =>
        new(LogoutStartStatus.ResumeFinalization, Lease: lease);

    public static LogoutStartResult AlreadyInProgress() => new(LogoutStartStatus.AlreadyInProgress);

    public static LogoutStartResult Conflicted() => new(LogoutStartStatus.Conflicted);
}

public interface ICharacterLogoutState
{
    bool IsPending(ICharacter character);
    bool IsPending(uint masterId);
    LogoutStartResult TryBeginLogout(ICharacter character);
    bool RecordDetachedSnapshot(ICharacter character, CharacterModel snapshot, TaskCompletionSource<CharacterModel> detachCompletion);
    void MarkDetachCanceled(ICharacter character, TaskCompletionSource<CharacterModel> detachCompletion);
    void MarkDetachCleanupFailed(ICharacter character, TaskCompletionSource<CharacterModel> detachCompletion);
    bool TryClaimAfterDetach(ICharacter character, CharacterModel snapshot, out LogoutLease lease);
    IReadOnlyList<uint> GetRecoverableMasterIds();
    bool TryClaimRecovery(uint masterId, out LogoutLease lease);
    bool RecordPersistenceReceipt(LogoutLease lease, CharacterPersistenceReceipt receipt);
    bool MarkPersistenceAcknowledged(LogoutLease lease, CharacterPersistenceReceipt receipt);
    bool MarkPersistenceConflicted(LogoutLease lease, CharacterPersistenceReceipt receipt);
    bool MarkSessionRemoved(LogoutLease lease);
    bool TryComplete(LogoutLease lease, out WorldSignOutCommand command);
    void ReleaseClaim(LogoutLease lease);
}

public interface ICharacterLogoutService
{
    Task LogoutAsync(ICharacter character, CancellationToken cancellationToken = default);
    Task RecoverPendingLogoutsAsync(CancellationToken cancellationToken = default);
}

public sealed class CharacterLogoutState : ICharacterLogoutState
{
    private readonly object _gate = new();
    private readonly Dictionary<uint, PendingLogoutEntry> _pending = new();

    public bool IsPending(ICharacter character)
    {
        lock (_gate)
        {
            return _pending.TryGetValue(character.MasterId, out var entry) &&
                   ReferenceEquals(entry.Character, character);
        }
    }

    public bool IsPending(uint masterId)
    {
        lock (_gate)
        {
            return _pending.ContainsKey(masterId);
        }
    }

    public LogoutStartResult TryBeginLogout(ICharacter character)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(character.MasterId, out var entry))
            {
                entry = new PendingLogoutEntry(character);
                _pending.Add(character.MasterId, entry);
                return LogoutStartResult.NeedsDetach(entry.TerminalDetach!.Completion);
            }

            if (!ReferenceEquals(entry.Character, character))
            {
                return LogoutStartResult.AlreadyInProgress();
            }

            switch (entry.Phase)
            {
                case LogoutPhase.Conflicted:
                    return LogoutStartResult.Conflicted();
                case LogoutPhase.InProgress:
                    return LogoutStartResult.AlreadyInProgress();
                case LogoutPhase.RecoveryPending:
                    entry.Phase = LogoutPhase.InProgress;
                    entry.ActiveClaimId = Guid.NewGuid();
                    return LogoutStartResult.ResumeFinalization(entry.CreateLease());
                case LogoutPhase.Detaching:
                    if (entry.TerminalDetach is { } existing && !existing.Completion.Task.IsFaulted)
                    {
                        return LogoutStartResult.AlreadyInProgress();
                    }

                    entry.TerminalDetach = new TerminalDetach();
                    return LogoutStartResult.NeedsDetach(entry.TerminalDetach.Completion);
                default:
                    throw new InvalidOperationException($"Unexpected logout phase: {entry.Phase}.");
            }
        }
    }

    public bool RecordDetachedSnapshot(
        ICharacter character,
        CharacterModel snapshot,
        TaskCompletionSource<CharacterModel> detachCompletion)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(character.MasterId, out var entry) ||
                !ReferenceEquals(entry.Character, character) ||
                entry.Snapshot is not null ||
                entry.TerminalDetach is not { } detach ||
                !ReferenceEquals(detach.Completion, detachCompletion))
            {
                return false;
            }

            entry.Snapshot = snapshot;
            if (detach.CallerCanceled && entry.Phase == LogoutPhase.Detaching)
            {
                entry.Phase = LogoutPhase.RecoveryPending;
            }

            return true;
        }
    }

    public void MarkDetachCanceled(
        ICharacter character,
        TaskCompletionSource<CharacterModel> detachCompletion)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(character.MasterId, out var entry) ||
                !ReferenceEquals(entry.Character, character) ||
                entry.TerminalDetach is not { } detach ||
                !ReferenceEquals(detach.Completion, detachCompletion))
            {
                return;
            }

            detach.CallerCanceled = true;
            if (entry.Snapshot is not null && entry.Phase == LogoutPhase.Detaching)
            {
                entry.Phase = LogoutPhase.RecoveryPending;
            }
        }
    }

    public void MarkDetachCleanupFailed(
        ICharacter character,
        TaskCompletionSource<CharacterModel> detachCompletion)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(character.MasterId, out var entry) ||
                !ReferenceEquals(entry.Character, character) ||
                entry.Snapshot is null ||
                entry.TerminalDetach is not { } detach ||
                !ReferenceEquals(detach.Completion, detachCompletion))
            {
                return;
            }

            if (entry.Phase == LogoutPhase.Detaching)
            {
                entry.Phase = LogoutPhase.RecoveryPending;
            }
        }
    }

    public bool TryClaimAfterDetach(ICharacter character, CharacterModel snapshot, out LogoutLease lease)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(character.MasterId, out var entry) ||
                !ReferenceEquals(entry.Character, character) ||
                !ReferenceEquals(entry.Snapshot, snapshot) ||
                entry.Phase != LogoutPhase.Detaching)
            {
                lease = null!;
                return false;
            }

            entry.Phase = LogoutPhase.InProgress;
            entry.ActiveClaimId = Guid.NewGuid();
            lease = entry.CreateLease();
            return true;
        }
    }

    public IReadOnlyList<uint> GetRecoverableMasterIds()
    {
        lock (_gate)
        {
            return _pending.Values
                .Where(entry => entry.Phase == LogoutPhase.RecoveryPending && entry.Snapshot is not null)
                .Select(entry => entry.MasterId)
                .ToArray();
        }
    }

    public bool TryClaimRecovery(uint masterId, out LogoutLease lease)
    {
        lock (_gate)
        {
            if (!_pending.TryGetValue(masterId, out var entry) ||
                entry.Phase != LogoutPhase.RecoveryPending ||
                entry.Snapshot is null)
            {
                lease = null!;
                return false;
            }

            entry.Phase = LogoutPhase.InProgress;
            entry.ActiveClaimId = Guid.NewGuid();
            lease = entry.CreateLease();
            return true;
        }
    }

    public bool RecordPersistenceReceipt(LogoutLease lease, CharacterPersistenceReceipt receipt)
    {
        lock (_gate)
        {
            if (!TryGetOwnedInProgressEntryLocked(lease, out var entry))
            {
                return false;
            }

            entry.PersistenceReceipt ??= receipt;
            return ReferenceEquals(entry.PersistenceReceipt, receipt);
        }
    }

    public bool MarkPersistenceAcknowledged(LogoutLease lease, CharacterPersistenceReceipt receipt)
    {
        lock (_gate)
        {
            if (!TryGetOwnedInProgressEntryLocked(lease, out var entry) ||
                !ReferenceEquals(entry.PersistenceReceipt, receipt))
            {
                return false;
            }

            entry.PersistenceAcknowledged = true;
            return true;
        }
    }

    public bool MarkPersistenceConflicted(LogoutLease lease, CharacterPersistenceReceipt receipt)
    {
        lock (_gate)
        {
            if (!TryGetOwnedInProgressEntryLocked(lease, out var entry) ||
                !ReferenceEquals(entry.PersistenceReceipt, receipt))
            {
                return false;
            }

            entry.Phase = LogoutPhase.Conflicted;
            entry.ActiveClaimId = Guid.Empty;
            return true;
        }
    }

    public bool MarkSessionRemoved(LogoutLease lease)
    {
        lock (_gate)
        {
            if (!TryGetOwnedInProgressEntryLocked(lease, out var entry))
            {
                return false;
            }

            entry.SessionRemoved = true;
            return true;
        }
    }

    public bool TryComplete(LogoutLease lease, out WorldSignOutCommand command)
    {
        lock (_gate)
        {
            if (!TryGetOwnedInProgressEntryLocked(lease, out var entry) ||
                entry.Snapshot is null ||
                !entry.PersistenceAcknowledged ||
                !entry.SessionRemoved)
            {
                command = null!;
                return false;
            }

            command = new WorldSignOutCommand(entry.MasterId, entry.SessionGeneration, entry.ConnectionId);
            _pending.Remove(entry.MasterId);
            return true;
        }
    }

    public void ReleaseClaim(LogoutLease lease)
    {
        lock (_gate)
        {
            if (TryGetOwnedInProgressEntryLocked(lease, out var entry))
            {
                entry.ActiveClaimId = Guid.Empty;
                entry.Phase = LogoutPhase.RecoveryPending;
            }
        }
    }

    internal bool TryGetPhase(uint masterId, out LogoutPhase phase)
    {
        lock (_gate)
        {
            if (_pending.TryGetValue(masterId, out var entry))
            {
                phase = entry.Phase;
                return true;
            }

            phase = default;
            return false;
        }
    }

    private bool TryGetOwnedInProgressEntryLocked(LogoutLease lease, out PendingLogoutEntry entry)
    {
        if (_pending.TryGetValue(lease.MasterId, out entry!) &&
            ReferenceEquals(entry.Character, lease.Character) &&
            entry.Phase == LogoutPhase.InProgress &&
            entry.ActiveClaimId == lease.ClaimId &&
            lease.ClaimId != Guid.Empty)
        {
            return true;
        }

        entry = null!;
        return false;
    }

    private sealed class TerminalDetach
    {
        public TaskCompletionSource<CharacterModel> Completion { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool CallerCanceled { get; set; }
    }

    private sealed class PendingLogoutEntry
    {
        public PendingLogoutEntry(ICharacter character)
        {
            Character = character;
            Session = character.Session;
            MasterId = character.MasterId;
            SessionGeneration = character.Session.SessionGeneration;
            ConnectionId = character.Session.ConnectionId;
            Phase = LogoutPhase.Detaching;
            TerminalDetach = new TerminalDetach();
        }

        public ICharacter Character { get; }
        public IGameSession Session { get; }
        public uint MasterId { get; }
        public long SessionGeneration { get; }
        public string ConnectionId { get; }
        public LogoutPhase Phase { get; set; }
        public Guid ActiveClaimId { get; set; }
        public CharacterModel? Snapshot { get; set; }
        public CharacterPersistenceReceipt? PersistenceReceipt { get; set; }
        public bool PersistenceAcknowledged { get; set; }
        public bool SessionRemoved { get; set; }
        public TerminalDetach? TerminalDetach { get; set; }

        public LogoutLease CreateLease() =>
            new(
                ActiveClaimId,
                Character,
                Session,
                MasterId,
                SessionGeneration,
                ConnectionId,
                Snapshot ?? throw new InvalidOperationException($"Logout entry for '{MasterId}' has no detached snapshot."),
                PersistenceReceipt,
                PersistenceAcknowledged,
                SessionRemoved);
    }
}

public sealed class CharacterLogoutService : ICharacterLogoutService
{
    private enum LogoutFinalizeOutcome
    {
        Completed,
        Incomplete,
        Conflicted
    }

    private readonly ICharacterLogoutState _logoutState;
    private readonly ICharacterService _characterService;
    private readonly IRsTaskService _taskService;
    private readonly IGameMediator _mediator;
    private readonly ICharacterPersistenceLifecycle _persistenceLifecycle;
    private readonly ICharacterPersistenceService _persistenceService;
    private readonly IGameSessionService _gameSessionService;
    private readonly ILogger<CharacterLogoutService> _logger;

    public CharacterLogoutService(
        ICharacterLogoutState logoutState,
        ICharacterService characterService,
        IRsTaskService taskService,
        IGameMediator mediator,
        ICharacterPersistenceLifecycle persistenceLifecycle,
        ICharacterPersistenceService persistenceService,
        IGameSessionService gameSessionService,
        ILogger<CharacterLogoutService> logger)
    {
        _logoutState = logoutState;
        _characterService = characterService;
        _taskService = taskService;
        _mediator = mediator;
        _persistenceLifecycle = persistenceLifecycle;
        _persistenceService = persistenceService;
        _gameSessionService = gameSessionService;
        _logger = logger;
    }

    public async Task LogoutAsync(ICharacter character, CancellationToken cancellationToken = default)
    {
        var start = _logoutState.TryBeginLogout(character);
        LogoutLease lease;
        switch (start.Status)
        {
            case LogoutStartStatus.AlreadyInProgress:
                throw new InvalidOperationException(
                    $"Character '{character.MasterId}' already has a logout operation in progress.");
            case LogoutStartStatus.Conflicted:
                throw new InvalidOperationException(
                    $"Character '{character.MasterId}' logout is blocked by a terminal persistence conflict.");
            case LogoutStartStatus.ResumeFinalization:
                lease = start.Lease!;
                break;
            case LogoutStartStatus.NeedsDetach:
                lease = await DetachAndClaimAsync(character, start.DetachCompletion!, cancellationToken);
                break;
            default:
                throw new InvalidOperationException($"Unexpected logout start status: {start.Status}.");
        }

        // Normal logout passes CancellationToken.None to PersistAsync so an outbox submission
        // is not aborted mid-flight after the character has already been detached.
        var outcome = await FinalizeDetachedLogoutAsync(lease, CancellationToken.None, cancellationToken);
        if (outcome == LogoutFinalizeOutcome.Conflicted)
        {
            throw new InvalidOperationException(
                $"Final character persistence was not accepted for master id {character.MasterId}: {CharacterPersistenceOutcome.Conflict}.");
        }
    }

    public async Task RecoverPendingLogoutsAsync(CancellationToken cancellationToken = default)
    {
        foreach (var masterId in _logoutState.GetRecoverableMasterIds())
        {
            if (!_logoutState.TryClaimRecovery(masterId, out var lease))
            {
                continue;
            }

            // One claim is one recovery attempt; a claim that leaves the logout pending is retried
            // later and is counted as incomplete, never as a completed recovery.
            var outcome = LogoutRecoveryOutcome.Failed;
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                var result = await FinalizeDetachedLogoutAsync(lease, cancellationToken, cancellationToken);
                outcome = result == LogoutFinalizeOutcome.Completed
                    ? LogoutRecoveryOutcome.Completed
                    : LogoutRecoveryOutcome.Incomplete;
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                outcome = LogoutRecoveryOutcome.Cancelled;
                throw;
            }
            catch (Exception exception)
            {
                _logger.LogError(exception, "Failed to recover logout for character '{MasterId}'.", lease.MasterId);
            }
            finally
            {
                GameWorldMetrics.RecordCharacterLogoutRecovery(outcome);
                _logoutState.ReleaseClaim(lease);
            }
        }
    }

    private async Task<LogoutLease> DetachAndClaimAsync(
        ICharacter character,
        TaskCompletionSource<CharacterModel> completion,
        CancellationToken cancellationToken)
    {
        _taskService.Schedule(new RsTask(() =>
        {
            var snapshotEstablished = false;
            try
            {
                var dehydrationService = character.ServiceProvider.GetRequiredService<ICharacterDehydrationService>();
                character.OnDetach();
                var dehydrated = dehydrationService.Dehydrate(character);
                if (!_persistenceLifecycle.TryAllocateRevision(
                        character.MasterId,
                        character.Session.SessionGeneration,
                        out var snapshotRevision))
                {
                    throw new InvalidOperationException(
                        $"Character '{character.MasterId}' persistence lifecycle {character.Session.SessionGeneration} is not active during logout.");
                }

                var finalSnapshot = dehydrated with
                {
                    SnapshotRevision = snapshotRevision
                };

                if (!_characterService.Remove(character))
                {
                    throw new InvalidOperationException(
                        $"Character '{character.MasterId}' was no longer owned by the character store during logout.");
                }

                if (!_logoutState.RecordDetachedSnapshot(character, finalSnapshot, completion))
                {
                    throw new InvalidOperationException($"Character '{character.MasterId}' logout snapshot was already captured.");
                }

                snapshotEstablished = true;
                character.Destroy();
                completion.TrySetResult(finalSnapshot);
            }
            catch (Exception exception)
            {
                if (snapshotEstablished)
                {
                    _logoutState.MarkDetachCleanupFailed(character, completion);
                }

                completion.TrySetException(exception);
                throw;
            }
        }, 1));

        try
        {
            var finalSnapshot = await completion.Task.WaitAsync(cancellationToken);
            if (!_logoutState.TryClaimAfterDetach(character, finalSnapshot, out var lease))
            {
                throw new InvalidOperationException(
                    $"Character '{character.MasterId}' logout continuation is owned by recovery or another caller.");
            }

            return lease;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _logoutState.MarkDetachCanceled(character, completion);
            throw;
        }
    }

    private async Task<LogoutFinalizeOutcome> FinalizeDetachedLogoutAsync(
        LogoutLease lease,
        CancellationToken persistCancellationToken,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!lease.PersistenceAcknowledged)
            {
                var receipt = lease.PersistenceReceipt;
                if (receipt is null)
                {
                    receipt = await _persistenceService.PersistAsync(
                        lease.MasterId,
                        lease.SessionGeneration,
                        lease.Snapshot,
                        force: true,
                        persistCancellationToken);
                    if (receipt is null || !_logoutState.RecordPersistenceReceipt(lease, receipt))
                    {
                        throw new InvalidOperationException(
                            $"Final character persistence did not return an owned receipt for master id {lease.MasterId}.");
                    }
                }

                var persistenceOutcome = await _persistenceService.WaitForAcknowledgementAsync(receipt, cancellationToken);
                if (persistenceOutcome is CharacterPersistenceOutcome.Committed or CharacterPersistenceOutcome.Duplicate)
                {
                    if (!_logoutState.MarkPersistenceAcknowledged(lease, receipt))
                    {
                        return LogoutFinalizeOutcome.Incomplete;
                    }
                }
                else
                {
                    _logoutState.MarkPersistenceConflicted(lease, receipt);
                    return LogoutFinalizeOutcome.Conflicted;
                }
            }

            if (!lease.SessionRemoved)
            {
                if (!await _gameSessionService.RemoveSession(lease.Session, CancellationToken.None))
                {
                    return LogoutFinalizeOutcome.Incomplete;
                }

                if (!_logoutState.MarkSessionRemoved(lease))
                {
                    return LogoutFinalizeOutcome.Incomplete;
                }
            }

            var releaseResult = _persistenceLifecycle.Release(lease.MasterId, lease.SessionGeneration);
            if (releaseResult is CharacterPersistenceReleaseResult.PendingPersistence)
            {
                _logger.LogError(
                    "Could not release persistence state for character '{MasterId}' during logout completion.",
                    lease.MasterId);
                return LogoutFinalizeOutcome.Incomplete;
            }

            if (!_logoutState.TryComplete(lease, out var command))
            {
                return LogoutFinalizeOutcome.Incomplete;
            }

            // Local logout is complete and irreversible here. A mediator send only reports the
            // consumer's completion, not Contacts' processing, so a failure or timeout is logged and
            // never rewinds the logout or retries persistence.
            try
            {
                await LifecycleNotification.SendAsync(_mediator, command, cancellationToken);
            }
            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "World sign-out notification failed for character '{MasterId}', generation {SessionGeneration}, connection '{ConnectionId}'.",
                    command.MasterId,
                    command.SessionGeneration,
                    command.ConnectionId);
            }

            return LogoutFinalizeOutcome.Completed;
        }
        finally
        {
            _logoutState.ReleaseClaim(lease);
        }
    }
}
