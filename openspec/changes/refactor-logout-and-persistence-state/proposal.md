# Proposal

## Why

`CharacterLogoutState`, `CharacterPersistenceState`, and their associated services (`CharacterLogoutService`, `CharacterPersistenceService`, `AuthenticationService`, `CharacterDehydrationWorkerService`, `WorldSessionAdmissionService`, and `CharacterPersistenceAcknowledgedConsumer`) have grown to ~1,095 lines with duplicated logout orchestration, leaking mutable state, overly broad interfaces, concrete singleton injections, custom reference-counted async locking, an unguarded delayed periodic-save lifecycle race, and a recovery bug that clears receipts and retries after a terminal persistence `Conflict`.

## Goal

Refactor `CharacterLogoutState`, `CharacterPersistenceState`, and their GameWorld service boundaries (GitHub issue #735) to establish single-owner logout orchestration, lifecycle-scoped persistence ownership, segregated interfaces with proper dependency inversion, simplified single-gate synchronization, and spec-compliant terminal persistence conflict handling—while preserving all existing GameWorker detachment, revision monotonicity, outbox durability, cancellation, shutdown, and rapid-relogin guarantees.

## What Changes

- **Single logout orchestrator (`CharacterLogoutService`)**:
  - **BREAKING** (`ICharacterLogoutService`): Consolidate the full character logout workflow (claim, GameWorker detach, final persistence submission, acknowledgement wait, session removal, persistence lifecycle release, completion, and `WorldSignOutCommand` notification) into `CharacterLogoutService.LogoutAsync(...)` and share the post-detach finalization pipeline with `RecoverPendingLogoutsAsync(...)`.
  - Remove duplicated logout orchestration and the `ICharacterPersistenceService` dependency from `AuthenticationService.SignOutAsync`.
  - Remove the seven pass-through state-forwarding methods from `ICharacterLogoutService` and make all required constructor dependencies (`ICharacterPersistenceService`, `IGameSessionService`, `ILogger<CharacterLogoutService>`) non-optional.
- **Encapsulated logout state (`CharacterLogoutState` / `ICharacterLogoutState`)**:
  - Replace the ad-hoc continuation/transition/flag combinations with an explicit phase model (`Detaching`, `InProgress`, `RecoveryPending`, `Conflicted`) and a unified single-owner claim token for both normal logout and recovery.
  - Stop leaking mutable `PendingLogout` instances outside the synchronization boundary; expose immutable lease/snapshot records instead.
  - Enforce completion invariants (detached snapshot present, persistence acknowledged, session removed, active claim held, not conflicted) inside `CharacterLogoutState.TryComplete`.
  - Fix terminal `Conflict` handling so neither normal logout nor `RecoverPendingLogoutsAsync` clears the receipt or automatically republishes a conflicted final snapshot; transient publish/wait/session failures remain recovery-eligible.
- **Lifecycle-scoped persistence state & simplified locking (`CharacterPersistenceState`)**:
  - **BREAKING** (`ICharacterPersistenceService` / `CharacterPersistenceState`): Require explicit `lifecycleGeneration` for initialization, revision allocation, persistence submission, and release; eliminate implicit entry creation on revision allocation or pending registration, and eliminate overlapping initialization/release overloads.
  - Close the delayed periodic-save race: a periodic snapshot captured for an obsolete or released lifecycle generation is rejected/skipped without recreating or mutating state for an obsolete or replacement lifecycle.
  - Replace the second dictionary (`_locks`), second gate (`_lockRegistryGate`), and custom reference-counted `SemaphoreSlim` (`AcquireAsync` / `LockEntry` / `Releaser`) with atomic pending-slot claiming under the single `_gate` and receipt-based waiting for forced saves (including waking waiters on publish/outbox abort).
- **Segregated interfaces and dependency inversion**:
  - Introduce focused singleton state interfaces implemented by `CharacterPersistenceState` (`ICharacterPersistenceLifecycle`, `ICharacterPersistenceAcknowledgement`, `ICharacterPersistenceState`) and `CharacterLogoutState` (`ICharacterLogoutState`).
  - Narrow `ICharacterPersistenceService` (scoped) to persistence submission (`PersistAsync`) and acknowledgement waiting (`WaitForAcknowledgementAsync`).
  - Rewire `WorldSessionAdmissionService` -> `ICharacterPersistenceLifecycle`, `CharacterPersistenceAcknowledgedConsumer` -> `ICharacterPersistenceAcknowledgement`, `CharacterDehydrationWorkerService` -> `ICharacterPersistenceLifecycle` + `ICharacterLogoutState` (plus scoped `ICharacterPersistenceService` / `ICharacterLogoutService`), and `AuthenticationService` -> `ICharacterLogoutService` only.

## In-Scope Behavior

- All GameWorld logout, logout recovery, periodic/shutdown dehydration, world admission persistence lifecycle, and persistence acknowledgement paths.
- Reconciling existing OpenSpec requirements in `state-ownership-simplification` and `logout-terminal-recovery`.
- Updating and extending unit/concurrency regression tests in `Hagalaz.Services.GameWorld.Tests`, including deterministic tests for the delayed periodic-save lifecycle race, terminal `Conflict` non-retry in recovery, and concurrent forced-vs-periodic persistence without `SemaphoreSlim`.

## Non-Goals

- Changing the Characters microservice persistence consumer, database schema, or MassTransit message contracts (`PersistCharacterCommand`, `PersistCharacterAcknowledged`, `CharacterPersistenceOutcome`).
- Implementing related issues #314 (lifecycle mediator reliability), #458 (account-backed persistence targeting), #499/#500/#501 (hydration/dehydration simplification), or #714 (messaging dependency architecture).
- Introducing new background workers, queues, retries, caches, or third-party dependencies, or introducing async requirements into gameplay scripts.

## Existing Mechanisms Reused

- Existing `IRsTaskService` / GameWorker tick boundary for synchronous `OnDetach` -> dehydrate -> `ICharacterService.Remove` -> `Destroy` and periodic snapshot capture.
- Existing `CharacterDehydrationWorkerService` periodic/shutdown flush loop and recovery trigger.
- Existing `HagalazDbContext` + MassTransit EF bus outbox and `CharacterPersistenceAcknowledgedConsumer`.
- Existing `IGameSessionService`, `IGameMediator`, and `GameWorldMetrics` instruments.
- Standard BCL synchronization (`lock`, `TaskCompletionSource<T>`).

## Capabilities

### New Capabilities
<!-- None; this refines existing GameWorld state-ownership and logout-recovery capabilities. -->

### Modified Capabilities
- `state-ownership-simplification`: Require explicit lifecycle-scoped persistence ownership (eliminating implicit entry creation and preventing delayed periodic saves from affecting released/replacement lifecycles), require `CharacterLogoutService` to own end-to-end logout orchestration with state-enforced completion invariants, and clarify that logout recovery never clears or retries a terminal `Conflict` receipt.
- `logout-terminal-recovery`: Clarify that a terminal persistence `Conflict` transitions a pending logout out of recovery eligibility so automatic recovery never republishes the conflicted snapshot.

## Acceptance Criteria

1. `AuthenticationService.SignOutAsync` delegates character logout as a single call to `ICharacterLogoutService.LogoutAsync` and no longer depends on `ICharacterPersistenceService` or intermediate logout state/receipts.
2. Normal logout and `RecoverPendingLogoutsAsync` execute one shared post-detach finalization pipeline; `CharacterLogoutService` has no optional null service dependencies and no pass-through state-forwarding methods.
3. `CharacterLogoutState` exposes no mutable pending records, enforces all completion invariants internally, and marks terminal `Conflict` receipts as non-recoverable without clearing or republishing them.
4. `CharacterPersistenceState` uses one dictionary and one lock gate (no custom ref-counted `SemaphoreSlim` lock registry), requires explicit `lifecycleGeneration` without implicit entry creation, and exposes one lifecycle initialization method and one release method.
5. A deterministic regression test proves that a delayed periodic save resuming after lifecycle release or replacement cannot recreate or mutate persistence state or publish stale snapshots.
6. No production caller injects concrete `CharacterLogoutState` or `CharacterPersistenceState`; `WorldSessionAdmissionService` depends only on `ICharacterPersistenceLifecycle` and `CharacterPersistenceAcknowledgedConsumer` depends only on `ICharacterPersistenceAcknowledgement`.
7. `dotnet test Hagalaz.Services.GameWorld.Tests/Hagalaz.Services.GameWorld.Tests.csproj` and `dotnet build Hagalaz.sln` pass with zero newly introduced compiler/analyzer warnings.

## Stop Conditions

- Stop and escalate as a follow-up if implementation requires changing MassTransit message contracts, Characters service persistence semantics, `GameSessionService` / Redis lease semantics, or gameplay script APIs.

## Impact

- `Hagalaz.Services.GameWorld/Services/CharacterLogoutService.cs` (and extracted state/interface files if clearer)
- `Hagalaz.Services.GameWorld/Services/CharacterPersistenceService.cs` and `ICharacterPersistenceService.cs` (and segregated lifecycle/acknowledgement/state interfaces)
- `Hagalaz.Services.GameWorld/Services/AuthenticationService.cs`
- `Hagalaz.Services.GameWorld/Services/WorldSessionAdmissionService.cs`
- `Hagalaz.Services.GameWorld/Services/CharacterDehydrationWorkerService.cs`
- `Hagalaz.Services.GameWorld/Network/Consumers/CharacterPersistenceAcknowledgedConsumer.cs`
- `Hagalaz.Services.GameWorld/Startup.cs`
- `Hagalaz.Services.GameWorld.Tests/` (updated unit/integration tests + new concurrency/race/conflict regression tests)
