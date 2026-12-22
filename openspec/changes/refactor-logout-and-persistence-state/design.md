# Design

## Context

See [proposal.md](proposal.md) for motivation and scope. All changes remain inside `Hagalaz.Services.GameWorld` and `Hagalaz.Services.GameWorld.Tests`. Existing distributed contracts (`PersistCharacterCommand`, `PersistCharacterAcknowledged`, `CharacterPersistenceOutcome`), GameWorker scheduling (`IRsTaskService`), EF bus outbox (`HagalazDbContext`), and session lease management (`IGameSessionService`) remain unchanged.

## Goals / Non-Goals

**Goals:**
- Single owner per state transition across logout, logout recovery, and character persistence.
- Segregated singleton/scoped interfaces aligned with actual consumer needs (DIP + ISP).
- Encapsulated logout state machine with immutable leases, state-enforced completion invariants, and non-retrying terminal `Conflict` handling.
- Lifecycle-scoped persistence state with one dictionary, one lock gate, no custom ref-counted `SemaphoreSlim`, and deterministic immunity to delayed periodic-save races.

**Non-Goals:**
- Changing MassTransit message contracts, Characters service persistence logic, Redis session leases, or gameplay script APIs.
- Adding new background workers, queues, retry loops, or third-party dependencies.

## Decisions

### 1. Ownership Matrix & Single Retry/Reconciliation Owner

| Responsibility / State Transition | Authoritative Owner | Lifetime |
|---|---|---|
| Live character detachment (`OnDetach` -> dehydrate -> revision -> `ICharacterService.Remove` -> `Destroy`) | `CharacterLogoutService` scheduled on `IRsTaskService` (GameWorker) | Scoped orchestrator on single-threaded GameWorker |
| Pending logout record transitions (`Detaching` -> `InProgress` / `RecoveryPending` / `Conflicted` -> Removed) | `CharacterLogoutState` (`ICharacterLogoutState`) | Singleton |
| End-to-end character logout & post-detach finalization (normal + recovery) | `CharacterLogoutService` (`ICharacterLogoutService`) | Scoped |
| Single retry/reconciliation trigger for detached logouts | `CharacterDehydrationWorkerService` calling `ICharacterLogoutService.RecoverPendingLogoutsAsync` | Hosted Singleton (scoped per run) |
| Persistence lifecycle, revision sequence, pending receipt slot, fingerprint, acknowledgement matching | `CharacterPersistenceState` (`ICharacterPersistenceLifecycle`, `ICharacterPersistenceAcknowledgement`, `ICharacterPersistenceState`) | Singleton |
| Outbox persistence submission & acknowledgement wait | `CharacterPersistenceService` (`ICharacterPersistenceService`) | Scoped |
| World sign-out authentication flow (delegating character logout, lobby sign-out, token revocation) | `AuthenticationService` | Scoped |

### 2. Segregated Interfaces & DI Wiring

`CharacterPersistenceState` (registered once as Singleton) implements three focused interfaces:
- **`ICharacterPersistenceLifecycle`** (Singleton):
  - `void Initialize(uint masterId, long persistedRevision, long lifecycleGeneration)`
  - `bool TryAllocateRevision(uint masterId, long lifecycleGeneration, out long snapshotRevision)`
  - `CharacterPersistenceReleaseResult Release(uint masterId, long lifecycleGeneration)`
  - Consumers: `WorldSessionAdmissionService`, `CharacterDehydrationWorkerService`, `CharacterLogoutService`.
- **`ICharacterPersistenceAcknowledgement`** (Singleton):
  - `void Acknowledge(uint masterId, Guid correlationId, long snapshotRevision, CharacterPersistenceOutcome outcome)`
  - Consumer: `CharacterPersistenceAcknowledgedConsumer` (no longer pulls in EF `HagalazDbContext`, `IMapper`, or `IPublishEndpoint`).
- **`ICharacterPersistenceState`** (Singleton, internal or public for tests):
  - Coordinates atomic pending-slot claim/inspect/abort under the single `_gate` for `CharacterPersistenceService`.

`ICharacterPersistenceService` (Scoped) is narrowed to:
- `Task<CharacterPersistenceReceipt?> PersistAsync(uint masterId, long lifecycleGeneration, CharacterModel snapshot, bool force, CancellationToken cancellationToken = default)`
- `Task<CharacterPersistenceOutcome> WaitForAcknowledgementAsync(CharacterPersistenceReceipt receipt, CancellationToken cancellationToken = default)`
- Consumers: `CharacterLogoutService`, `CharacterDehydrationWorkerService` (per-character scope). `AuthenticationService`, `WorldSessionAdmissionService`, and `CharacterPersistenceAcknowledgedConsumer` no longer depend on `ICharacterPersistenceService`.

`CharacterLogoutState` (Singleton) implements **`ICharacterLogoutState`**:
- Encapsulates all logout transitions and exposes `bool IsPending(uint masterId)` (and exact-instance `IsPending(ICharacter)` if needed).
- `CharacterDehydrationWorkerService` injects `ICharacterLogoutState` and `ICharacterPersistenceLifecycle` directly as Singletons, avoiding concrete state resolution from `IServiceProvider`.

`ICharacterLogoutService` (Scoped) is narrowed from 10 methods to 2:
- `Task LogoutAsync(ICharacter character, CancellationToken cancellationToken = default)`
- `Task RecoverPendingLogoutsAsync(CancellationToken cancellationToken = default)`
- All constructor dependencies (`ICharacterLogoutState`, `ICharacterService`, `IRsTaskService`, `IGameMediator`, `ICharacterPersistenceLifecycle`, `ICharacterPersistenceService`, `IGameSessionService`, `ILogger<CharacterLogoutService>`) are required (non-nullable).

**Rejected alternative:** One monolithic `ICharacterPersistenceState` mirroring all concrete methods, or keeping `InitializeRevision`/`Release`/`Acknowledge` on `ICharacterPersistenceService`. Rejected because it forces `WorldSessionAdmissionService` and `CharacterPersistenceAcknowledgedConsumer` to construct scoped EF `HagalazDbContext` / MassTransit publishers they never use and violates ISP/DIP.

### 3. Unified Logout Orchestration & Encapsulated Logout State Machine

`CharacterLogoutState` replaces the overlapping `ContinuationOwner` enum, `TerminalTransition.RecoveryRequested` flag, and escaping mutable `PendingLogout` class with:
- Explicit `LogoutPhase`:
  1. `Detaching`: Exact `ICharacter` claimed; waiting on a single `TerminalDetach` (`TaskCompletionSource<CharacterModel>` + `bool CallerCanceled`) on the GameWorker.
  2. `InProgress`: Snapshot detached and an active finalizer (either normal `LogoutAsync` or `RecoverPendingLogoutsAsync`) holds an exclusive `Guid ActiveClaimId`.
  3. `RecoveryPending`: Snapshot detached, no active claim, no terminal conflict; eligible for `RecoverPendingLogoutsAsync` or a retry of `LogoutAsync(exactCharacter)`.
  4. `Conflicted`: Exact final persistence receipt acknowledged with `CharacterPersistenceOutcome.Conflict`. Terminal for automatic recovery: receipt and snapshot are retained, never cleared, never retried, never releases session or completes logout.
- Immutable **`LogoutLease`** record (`ClaimId`, `Character`, `Session`, `MasterId`, `SessionGeneration`, `ConnectionId`, `Snapshot`, `PersistenceReceipt`, `PersistenceAcknowledged`, `SessionRemoved`) returned by claim operations. Mutable internal `PendingLogoutEntry` never leaves `_gate`.
- **State-enforced completion invariants**: `TryComplete(LogoutLease lease, out WorldSignOutCommand command)` succeeds only when `entry.Character == lease.Character`, `entry.ActiveClaimId == lease.ClaimId`, `entry.Snapshot is not null`, `entry.PersistenceAcknowledged`, `entry.SessionRemoved`, and `entry.Phase != LogoutPhase.Conflicted`.
- **Shared finalization pipeline** in `CharacterLogoutService.FinalizeDetachedLogoutAsync(LogoutLease lease, bool throwOnFailure, CancellationToken cancellationToken)` (or returning a typed `LogoutFinalizeResult` enum `{ Completed, Incomplete, Conflicted }` so `LogoutAsync` throws on non-completed while `RecoverPendingLogoutsAsync` maps to `LogoutRecoveryOutcome` metrics without duplicating control flow):
  1. If `!lease.PersistenceAcknowledged`:
     - If `lease.PersistenceReceipt is null`, call `_persistenceService.PersistAsync(lease.MasterId, lease.SessionGeneration, lease.Snapshot, force: true, persistenceToken)` and record the receipt via `_logoutState.RecordPersistenceReceipt(lease, receipt)`.
     - Await `_persistenceService.WaitForAcknowledgementAsync(receipt, cancellationToken)`.
     - If `Committed` or `Duplicate`: `_logoutState.MarkPersistenceAcknowledged(lease, receipt)`.
     - If `Conflict`: `_logoutState.MarkPersistenceConflicted(lease, receipt)` -> transitions to `Conflicted` (never clears receipt, never retries).
  2. If `!lease.SessionRemoved`:
     - Call `_gameSessionService.RemoveSession(lease.Session, CancellationToken.None)`. If false, return incomplete.
     - `_logoutState.MarkSessionRemoved(lease)`.
  3. Release persistence lifecycle: `_persistenceLifecycle.Release(lease.MasterId, lease.SessionGeneration)`.
     - If `PendingPersistence`: log error and return incomplete (remains `RecoveryPending`).
  4. `_logoutState.TryComplete(lease, out var command)`.
  5. Best-effort `LifecycleNotification.SendAsync(_mediator, command, cancellationToken)` (logged on failure, never rewinds logout).
  6. In `finally`: `_logoutState.ReleaseClaim(lease)` (no-op if completed or conflicted; otherwise transitions `InProgress` -> `RecoveryPending`).

Note on cancellation tokens during persistence submission:
- Normal logout (`LogoutAsync`) preserves `CancellationToken.None` for `PersistAsync` (matching existing `AuthenticationService.SignOutAsync` guarantee that outbox submission is not aborted mid-flight once detached), while `RecoverPendingLogoutsAsync` passes caller `cancellationToken` (matching `RecoverPendingLogouts_UsesCallerCancellationTokenForPersistence`). This is a single `CancellationToken persistCancellationToken` parameter to the shared finalizer, not duplicated orchestration.

**Rejected alternative:** Keeping two separate methods for normal logout and recovery with a shared helper for just persistence. Rejected because session removal, persistence release, conflict handling, and `WorldSignOutCommand` completion are the exact business rules that drifted apart (causing the `Conflict` retry bug).

### 4. Lifecycle-Scoped Persistence State & Lock Simplification

`CharacterPersistenceState` is simplified to **one dictionary (`Dictionary<uint, PersistenceEntry> _entries`) and one lock (`object _gate`)**:
- **No `_locks` dictionary, no `_lockRegistryGate`, no `SemaphoreSlim`, no reference counting (`LockEntry` / `Releaser`).**
- **Explicit lifecycle ownership**:
  - `Initialize(uint masterId, long persistedRevision, long lifecycleGeneration)` creates/updates the entry for `lifecycleGeneration` (preserving monotonic `Revision = Math.Max(entry.Revision, persistedRevision)` and throwing `InvalidOperationException` if a newer `lifecycleGeneration` arrives while an older lifecycle has a pending persistence operation).
  - `TryAllocateRevision(uint masterId, long lifecycleGeneration, out long snapshotRevision)` requires an existing entry with `entry.LifecycleGeneration == lifecycleGeneration`; returns `false` without creating any entry otherwise.
  - `Release(uint masterId, long lifecycleGeneration)` returns `CharacterPersistenceReleaseResult` (`Released`, `AlreadyAbsent`, `Superseded`, `PendingPersistence`), throwing `InvalidOperationException` if `entry.LifecycleGeneration < lifecycleGeneration`. Replaces both `Release` and `ReleaseForLogout`.
- **Atomic pending-slot claim without `SemaphoreSlim`**:
  - `CharacterPersistenceService.PersistAsync(masterId, lifecycleGeneration, model, force, cancellationToken)` loops:
    1. Calls `_state.TryBeginPersist(masterId, lifecycleGeneration, model.SnapshotRevision, force, out var activePending, out var failureReason)` (fast pre-check under `_gate` before mapping/fingerprinting) or computes command/fingerprint once and calls `_state.TryClaimPending(masterId, lifecycleGeneration, model.SnapshotRevision, fingerprint, receipt, force)`:
       - If entry absent or `entry.LifecycleGeneration != lifecycleGeneration`: `force ? throw InvalidOperationException : return null` (solves the delayed periodic-save race!).
       - If `entry.Pending is { } pending && !pending.Receipt.IsCompleted`:
         - If `!force`: return `null` immediately (no blocking!).
         - If `force`: return `Wait(pending.Receipt)` -> caller awaits `pending.Receipt.WaitForSlotReleaseAsync(cancellationToken)` **outside `_gate`** and loops!
       - If `model.SnapshotRevision <= 0` or `entry.Revision > model.SnapshotRevision`: `force ? throw InvalidOperationException : return null`.
       - If `!force && entry.PersistedFingerprint == fingerprint`: return `null`.
       - Otherwise set `entry.Pending = new PendingSnapshot(fingerprint, receipt)` atomically under `_gate`.
    2. Outside `_gate`, run `await _publishEndpoint.Publish(command, cancellationToken)` and `await _dbContext.SaveChangesAsync(cancellationToken)`.
    3. On exception: call `_state.AbortPending(masterId, lifecycleGeneration, receipt)`, which clears `entry.Pending` (if exact match) and signals `receipt.TryAbort()` so any waiting forced save immediately wakes up and retries!
- **Receipt slot-release signaling**:
  - `CharacterPersistenceReceipt` keeps its `TaskCompletionSource<CharacterPersistenceOutcome> _acknowledgement` for external callers (`WaitAsync`), plus an internal `TaskCompletionSource _slotReleased` (or completes `_slotReleased` on both `TryAcknowledge` and `TryAbort`). That way external `WaitAsync` only ever observes real `CharacterPersistenceOutcome` values, while internal forced-save waiters wake up cleanly on BOTH acknowledgement AND publish/outbox failure!

**Rejected alternative:** Keeping `SemaphoreSlim` per `masterId` inside `PersistenceEntry` instead of a second dictionary. Rejected because `PersistenceEntry` is removed on `Release` while a delayed caller might still hold or await the semaphore, reintroducing disposal/lifetime hazards; receipt-based atomic claiming has zero disposable lock handles and zero lock-held-across-await.

### 5. Delayed Periodic Save Race Closure

`CharacterDehydrationWorkerService.CaptureSnapshotsAsync` captures `(uint MasterId, long LifecycleGeneration, CharacterModel Snapshot)` on the GameWorker using `character.Session.SessionGeneration`:
- If `_persistenceLifecycle.TryAllocateRevision(character.MasterId, character.Session.SessionGeneration, out var revision)` returns `false` (e.g., character was just registered in `CharacterStore` by `AdmitAsync` before `Initialize` ran), the character is skipped for that periodic tick without creating an unowned persistence entry.
- During `Parallel.ForEachAsync`, the worker checks `_logoutState.IsPending(entry.MasterId)` and then calls `persistenceService.PersistAsync(entry.MasterId, entry.LifecycleGeneration, entry.Snapshot, force, token)`.
- Even if a periodic save passes `IsPending` and is delayed until after logout releases lifecycle `G` (or after relogin initializes lifecycle `G+1`), `PersistAsync` atomically verifies `entry.LifecycleGeneration == G` under `_gate` and returns `null` without recreating or mutating any state.

## Risks / Trade-offs

- **[Risk] Existing unit tests construct `CharacterPersistenceService`, `CharacterLogoutService`, or `CharacterDehydrationWorkerService` without initializing a persistence lifecycle generation or without mocking `character.Session`.**
  → Mitigation: Update test harnesses in `Hagalaz.Services.GameWorld.Tests` to initialize explicit lifecycle generations and provide `character.Session.SessionGeneration`, aligning tests with real production invariants (where `WorldSessionAdmissionService` always creates `ICharacter` with a session and initializes its lifecycle).
- **[Risk] `CharacterLogoutService` tests previously called `DetachAsync` / `CompleteLogoutAsync` directly on `ICharacterLogoutService`.**
  → Mitigation: Test end-to-end `LogoutAsync` and `RecoverPendingLogoutsAsync` through `ICharacterLogoutService`, and test state-machine invariants directly through `CharacterLogoutState` unit tests, preserving every behavioral scenario currently covered.
- **[Risk] Waiter starvation if two forced saves race on `PersistAsync`.**
  → Mitigation: In production, `CharacterLogoutState` guarantees at most one forced logout save per character at a time; even if a shutdown flush and logout race, both complete cleanly in bounded iterations as each receipt resolves.
