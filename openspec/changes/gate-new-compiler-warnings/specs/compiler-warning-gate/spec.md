## ADDED Requirements

### Requirement: Pull requests reject warnings on changed lines

CI SHALL fail pull requests when the .NET build emits a compiler or analyzer warning located on an added or modified source line.

#### Scenario: Existing warnings remain on unchanged lines
- **WHEN** a pull request contains no warnings on added or modified source lines
- **THEN** the warning gate passes even if historical warnings remain elsewhere

#### Scenario: Changed source contains a warning
- **WHEN** the build reports a warning on an added or modified source line
- **THEN** the warning gate fails and identifies its location through a CI annotation

#### Scenario: A warning is outside changed lines
- **WHEN** a diagnostic is located exclusively outside the added or modified lines
- **THEN** that diagnostic does not fail the changed-line warning gate

### Requirement: Existing build verification is preserved

CI SHALL use the existing build to obtain diagnostics and SHALL preserve ordinary compilation and test failure behavior.

#### Scenario: The build fails
- **WHEN** compilation fails
- **THEN** the build job fails regardless of the diagnostic filter

#### Scenario: The build runs on the main branch
- **WHEN** CI runs on a main-branch push
- **THEN** it does not attempt pull-request warning filtering

#### Scenario: The pull request comes from a fork
- **WHEN** CI runs with read-only repository and pull-request permissions
- **THEN** the warning gate reports annotations and enforces the same changed-line policy
