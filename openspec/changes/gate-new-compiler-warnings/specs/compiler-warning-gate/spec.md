## ADDED Requirements

### Requirement: Pull requests reject new compiler warnings

CI SHALL compare unsuppressed compiler and analyzer warnings with the exact base commit of the pull request and SHALL fail when a new warning is identified.

#### Scenario: Existing warnings remain or are removed
- **WHEN** a pull request introduces no new warnings relative to its base
- **THEN** the warning gate passes even if historical warnings remain

#### Scenario: A new warning is introduced
- **WHEN** a pull request introduces an unsuppressed compiler or analyzer warning anywhere in the solution
- **THEN** CI fails and reports the new warning and its location

#### Scenario: Existing warning lines shift
- **WHEN** unrelated lines are inserted ahead of an existing warning without changing the diagnostic
- **THEN** CI does not treat the shifted diagnostic as new

### Requirement: Baselines remain tied to the compared commit

CI SHALL use the exact PR base for its comparison and SHALL fail visibly when collection or comparison fails.

#### Scenario: A matching baseline exists
- **WHEN** reports from the exact base commit are available
- **THEN** CI reuses those reports without recompiling the base

#### Scenario: A matching baseline is unavailable
- **WHEN** reports for the exact base commit are not available
- **THEN** CI builds that commit to obtain reports before comparing the pull request

#### Scenario: Diagnostics cannot be collected or compared
- **WHEN** report collection or comparison fails
- **THEN** CI fails rather than treating missing diagnostics as a clean build
