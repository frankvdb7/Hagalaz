# Spec Delta

## ADDED Requirements

### Requirement: Terminal persistence conflict is excluded from automatic recovery

When final logout persistence receives a terminal `Conflict` acknowledgement, the pending logout MUST retain its detached snapshot and receipt for reconciliation and MUST NOT be cleared or retried by automatic logout recovery.

#### Scenario: Recovery observes a terminal persistence conflict

- **WHEN** `RecoverPendingLogoutsAsync` awaits a pending logout's persistence receipt and receives `Conflict`
- **THEN** the pending logout transitions to a terminal conflicted state, retains its receipt and snapshot, and does not release session ownership or complete logout
- **AND** subsequent `RecoverPendingLogoutsAsync` runs do not claim or republish that logout

#### Scenario: Normal logout observes a terminal persistence conflict

- **WHEN** normal logout receives `Conflict` for its final persistence receipt
- **THEN** the pending logout transitions to a terminal conflicted state and throws without releasing session ownership
- **AND** subsequent `RecoverPendingLogoutsAsync` runs do not claim, clear, or republish that logout

#### Scenario: Transient persistence failure remains recovery-eligible

- **WHEN** final persistence submission fails with a transient exception before returning a receipt, or waiting for acknowledgement is canceled
- **THEN** the pending logout remains recovery-eligible with its detached snapshot (and existing receipt, if already created) preserved for subsequent recovery
