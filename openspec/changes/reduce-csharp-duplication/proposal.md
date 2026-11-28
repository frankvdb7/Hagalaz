## Why

The repository's configured jscpd 5.4.3 scan reports 6,408 duplicated lines out of 298,868 (2.1441%). Repeated implementations make fixes across equivalent gameplay and test paths harder to keep consistent.

## What Changes

- Consolidate the repeated C# logic and test coverage identified in the design, retaining existing runtime and test boundaries.
- Bring the configured report's total duplicated-line percentage strictly below 2%. Preserve the current jscpd version, configuration, scan scope, and CI policy.
- Preserve gameplay, protocol behavior, public contracts, and distinct test cases. Stop refactoring once the target is verified. If the listed candidates cannot reach the target safely, revisit the design before extending scope.

## Capabilities

No specification changes. The existing C# duplication gate continues to report clones and compare pull requests against their base.

## Impact

The candidate changes affect Game Scripts, Game World and its test project, and Security tests. Verification includes focused tests, a solution build where available, and a before-and-after jscpd comparison.
