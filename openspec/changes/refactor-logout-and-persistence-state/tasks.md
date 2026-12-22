# Tasks

## 1. Persistence State, Segregated Interfaces & Service Simplification

- [x] 1.1 Define segregated persistence interfaces (`ICharacterPersistenceLifecycle`, `ICharacterPersistenceAcknowledgement`, `ICharacterPersistenceState`, and `CharacterPersistenceReleaseResult`) and narrow `ICharacterPersistenceService` to lifecycle-aware `PersistAsync` and `WaitForAcknowledgementAsync`; verify `Hagalaz.Services.GameWorld` compiles after updating persistence types.
- [x] 1.2 Refactor `CharacterPersistenceState` to use one dictionary and one lock gate (removing `_locks`, `_lockRegistryGate`, `LockEntry`, `Releaser`, and `AcquireAsync`), require explicit `lifecycleGeneration` with no implicit entry creation, unify `Initialize` and `Release`, and add internal slot-release signaling on `CharacterPersistenceReceipt` for `AbortPending`; verify with updated `CharacterPersistenceStateTests` (`dotnet test --filter CharacterPersistenceStateTests`).
- [x] 1.3 Refactor `CharacterPersistenceService.PersistAsync` to use atomic pending-slot claiming and receipt-based waiting for forced saves (including waking forced waiters on publish/outbox failure and skipping/rejecting stale or released lifecycles); update `CharacterPersistenceServiceTests` and add deterministic tests for delayed periodic saves after lifecycle release/replacement and forced-save wakeup on publish failure (`dotnet test --filter CharacterPersistenceServiceTests`).

## 2. Encapsulated Logout State & Unified Logout Orchestration

- [x] 2.1 Introduce `ICharacterLogoutState` and refactor `CharacterLogoutState` to an explicit phase model (`Detaching`, `InProgress`, `RecoveryPending`, `Conflicted`) with a unified single-owner claim token, immutable `LogoutLease` records (no escaping mutable `PendingLogout`), and state-enforced completion invariants in `TryComplete`; verify state transition and invariant unit tests in `CharacterLogoutServiceTests`.
- [x] 2.2 Narrow `ICharacterLogoutService` to `LogoutAsync` and `RecoverPendingLogoutsAsync`, make all `CharacterLogoutService` constructor dependencies required, unify normal logout and recovery onto one shared post-detach finalization pipeline, and transition terminal `Conflict` acknowledgements to `Conflicted` without clearing receipts or retrying; verify with `CharacterLogoutServiceTests` and `CharacterPersistenceHealthMetricsTests` including a regression test proving recovery never republishes after `Conflict`.

## 3. Consumer Rewiring & DI Registrations

- [x] 3.1 Simplify `AuthenticationService.SignOutAsync` to delegate character logout to `ICharacterLogoutService.LogoutAsync` and remove its `ICharacterPersistenceService` dependency; update and verify `AuthenticationLogoutTests` (`dotnet test --filter AuthenticationLogoutTests`).
- [x] 3.2 Rewire `WorldSessionAdmissionService` to `ICharacterPersistenceLifecycle` and `CharacterPersistenceAcknowledgedConsumer` to `ICharacterPersistenceAcknowledgement`; update and verify `WorldSessionAdmissionServiceTests`, `WorldSessionAdmissionPersistenceOwnershipTests`, and `CharacterPersistenceAcknowledgedConsumerTests`.
- [x] 3.3 Rewire `CharacterDehydrationWorkerService` to inject `ICharacterPersistenceLifecycle` and `ICharacterLogoutState` (capturing `MasterId` + `SessionGeneration` on GameWorker, skipping uninitialized characters, and passing `lifecycleGeneration` to `PersistAsync`), and update DI registrations in `Startup.cs` so no production code resolves concrete `CharacterLogoutState` or `CharacterPersistenceState`; verify with `CharacterDehydrationWorkerServiceTests`, `WorldStatusServiceShutdownTests`, and a deterministic delayed-periodic-save race test.

## 4. End-to-End Verification

- [x] 4.1 Run full GameWorld test suite (`dotnet test Hagalaz.Services.GameWorld.Tests/Hagalaz.Services.GameWorld.Tests.csproj`) and full solution build (`dotnet build Hagalaz.sln`), confirming all tests pass and zero new compiler/analyzer warnings were introduced.
- [x] 4.2 Audit the full diff against issue #735 and `openspec/changes/refactor-logout-and-persistence-state/` to confirm no obsolete APIs, second owners, concrete state injections, or unrelated changes remain.

## Workflow follow-up

- Sync delta specs and archive `refactor-logout-and-persistence-state` after implementation and review pass.
