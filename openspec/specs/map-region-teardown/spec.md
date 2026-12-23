# map-region-teardown Specification

## Purpose
Keep stale map-region teardown and existing-object callbacks harmless without
changing legitimate region creation behavior.

## Requirements

### Requirement: Existing-state operations do not resurrect regions

Ground-item removal, game-object removal, object collision teardown, and
existing-region update operations MUST use the currently canonical region only.
They MUST NOT create a missing region, resume an idle region, or schedule a
load solely to process stale work. A missing target region MUST be treated as
an intentional no-op.

#### Scenario: Removed region receives stale teardown

- **WHEN** a region is permanently removed
- **AND** stale ground-item or game-object teardown runs
- **THEN** no replacement region MUST be created or loaded

#### Scenario: Suspended region receives stale teardown

- **WHEN** a canonical region is suspended and retains existing state
- **AND** stale teardown runs for state in that region
- **THEN** the retained state MAY be removed in place
- **AND** the region MUST remain idle

#### Scenario: Removed dynamic dimension receives stale work

- **WHEN** the dimension containing a stale object or item has been removed
- **AND** delayed teardown or existing-object mutation runs
- **THEN** the operation MUST be treated as a missing owner
- **AND** it MUST NOT throw, recreate the dimension, recreate a region, or schedule loading

### Requirement: Stale game-object work cannot affect replacement state

Collision teardown, collision mutation, and existing-object update records MUST
apply only when the exact game-object instance is still owned by the canonical
region. A stale instance MUST NOT mutate collision or queued client state for
a replacement at the same coordinates.

#### Scenario: Delayed callback targets a replacement object

- **WHEN** object A is removed with its region and replacement object B becomes
  canonical at the same location
- **AND** delayed work for A executes
- **THEN** B's collision and queued update state MUST remain unchanged

### Requirement: Legitimate creation remains create-capable

Operations that intentionally introduce world state MAY continue to use the
create-capable lookup and MUST retain their existing region creation and load
request behavior.

#### Scenario: New region is required for creation

- **WHEN** a legitimate creation operation targets an absent region
- **THEN** one canonical region MAY be created
- **AND** its normal load request MUST still be scheduled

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
