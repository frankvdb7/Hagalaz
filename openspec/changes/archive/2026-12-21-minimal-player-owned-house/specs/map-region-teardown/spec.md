## ADDED Requirements

### Requirement: Idle cleanup reclaims vacant private dimensions

Private dimensions containing dynamic regions SHALL become eligible for removal after the last player leaves and the remaining regions satisfy normal idle and destruction checks. The public dimension, occupied or visible dynamic regions, and dimensions with pending region creation SHALL be retained.

#### Scenario: An ended house visit is reclaimed promptly

- **GIVEN** a house visit ended and no character, viewport, or pending region creation still uses the dimension
- **WHEN** its regions can suspend and their contents can be destroyed
- **THEN** the next housekeeping pass SHALL detach the exact dimension and reclaim its ID

#### Scenario: An idle private dimension is reclaimed

- **GIVEN** a private dimension contains dynamic regions and no players
- **WHEN** its remaining regions are idle and eligible for destruction
- **THEN** cleanup detaches the exact dimension and reclaims its ID

#### Scenario: A region still needs the dimension

- **WHEN** any player occupies the private dimension or region creation is still pending
- **THEN** cleanup retains the dimension and its dynamic mappings

#### Scenario: An old dimension's destruction runs after its ID is reused

- **WHEN** detached regions are destroyed after another private dimension takes the old ID
- **THEN** destruction leaves the replacement dimension and its collision unchanged
