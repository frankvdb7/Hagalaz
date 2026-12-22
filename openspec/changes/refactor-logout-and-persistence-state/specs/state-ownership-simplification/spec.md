# Spec Delta

## MODIFIED Requirements

### Requirement: Logout workflow state belongs to logout orchestration

`CharacterLogoutService` MUST own pending logout state behind one owner gate
and orchestrate the complete logout workflow (claim, detach, persistence,
acknowledgement, session release, persistence release, and completion) via one
shared post-detach path for normal logout and recovery. Mutable records MUST NOT
escape the gate, and completion MUST enforce all prerequisites. Persistence
state MUST own only lifecycle-scoped revision, pending receipt, and
acknowledgement state.

#### Scenario: Logout completion reconciles one keyed record

- **WHEN** logout is requested for an exact character instance
- **THEN** the logout owner claims that instance without silently replacing a
  different instance with the same master id
- **AND** a retry after a prior receipt exists reuses the same persistence
  receipt instead of submitting a second forced snapshot

#### Scenario: Duplicate logout arrives before a receipt exists

- **WHEN** a second logout observes the same exact character owned by a logout
  that has not created its persistence receipt yet
- **THEN** the second logout reports that logout is already in progress
- **AND** it does not report successful completion or release the ownership

#### Scenario: Stale acknowledgement cannot complete another snapshot

- **WHEN** an acknowledgement has the wrong correlation or snapshot revision
- **THEN** the pending receipt remains unresolved and no persisted fingerprint
  is committed

#### Scenario: Character persistence has one pending operation per master

- **WHEN** a normal save is requested while an earlier snapshot for the same
  master is still unacknowledged
- **THEN** the normal save returns without dehydrating or publishing another
  snapshot
- **AND** the original receipt remains the only pending owner

#### Scenario: Forced persistence waits for the exact pending snapshot

- **WHEN** a forced or final save is requested while an earlier snapshot for the
  same master is still unacknowledged
- **THEN** it waits for that exact receipt to resolve
- **AND** it publishes the supplied detached snapshot without rereading the
  live Character

#### Scenario: Failed local submission releases the exact pending owner

- **WHEN** publication or the EF outbox submission fails after the snapshot
  receipt has been recorded
- **THEN** the failed receipt no longer blocks persistence for that master
- **AND** any waiting forced save is woken to proceed
- **AND** the consumed snapshot revision is not rolled back
- **AND** a later attempt can publish a new snapshot with a greater revision

#### Scenario: The first terminal acknowledgement wins

- **WHEN** an exact pending receipt first receives a terminal `Conflict`
- **THEN** the receipt remains `Conflict` when a contradictory acknowledgement
  is delivered later
- **AND** the detached snapshot and logout ownership remain available for
  reconciliation without allocating or publishing a new revision

#### Scenario: Final logout retains a persistence conflict without retry

- **WHEN** final logout or logout recovery receives `Conflict` for its exact
  persistence receipt
- **THEN** the logout owner keeps the detached snapshot, receipt, and terminal
  Character handoff in a terminal conflicted state
- **AND** it does not clear the receipt, assign a new revision, publish another
  receipt, or release session ownership
- **AND** subsequent recovery runs do not automatically retry or republish it
- **AND** it does not reread, rehydrate, or re-add the Character

#### Scenario: Completion requires all logout prerequisites

- **WHEN** completion is attempted before snapshot capture, persistence
  acknowledgement, and session removal have all succeeded (or while conflicted)
- **THEN** the logout state owner refuses completion and retains the pending
  logout record

### Requirement: Detached persistence revisions preserve capture order

Periodic and final detached `CharacterModel` values MUST allocate their revision
at the GameWorker capture boundary for an initialized lifecycle generation,
without implicitly creating unowned persistence entries.
`CharacterPersistenceService` MUST use that revision and lifecycle generation,
skipping or rejecting stale revisions and released or superseded lifecycles.
Forced persistence MUST fail clearly rather than overwrite newer state.

#### Scenario: Older detached snapshot cannot publish after a newer capture

- **WHEN** a newer captured revision has already been acknowledged
- **AND** an older detached model is submitted afterward
- **THEN** normal persistence skips it
- **AND** forced persistence fails without publishing the older model

#### Scenario: Delayed periodic save cannot resurrect released or replacement lifecycle state

- **WHEN** a periodic save captures a snapshot for lifecycle generation G, passes
  the pending-logout check, and resumes only after lifecycle G has been released
  or superseded by lifecycle G+1
- **THEN** normal persistence skips the stale snapshot without publishing it
- **AND** it does not recreate an entry for lifecycle G or mutate revision,
  pending, or fingerprint state belonging to lifecycle G+1

#### Scenario: Uninitialized character is skipped during periodic snapshot capture

- **WHEN** periodic snapshot capture observes a registered character before its
  persistence lifecycle generation has been initialized
- **THEN** revision allocation declines without creating an unowned persistence
  entry
- **AND** the character is skipped for that periodic flush until admission
  initializes its lifecycle
