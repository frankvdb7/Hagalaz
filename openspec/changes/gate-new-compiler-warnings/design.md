## Context

The existing CI build restores, compiles and tests the solution. A separate duplication check already uses the exact PR base SHA.

## Decisions

- The existing build job owns report generation, comparison and the main baseline. No parallel warning build or custom application component is introduced.
- A CI-only MSBuild target enables per-compilation SARIF reports in intermediate output directories. Reports preserve project and target-framework identity.
- The exact base SHA keys a cached baseline. Cache misses compile the exact base with its SDK and lock files in the same checkout location, then restore the PR checkout. Only main pushes publish baseline caches.
- Microsoft SARIF Multitool matches warning results within each compilation. Suppressed and non-warning results are filtered before matching. A new compilation has no prior warnings. New findings fail CI and are printed in the log.
- Treat missing report sets and comparison failures as failures, not successful empty baselines.

## Alternatives

Global warnings-as-errors blocks existing debt; changed-line filtering misses diagnostics outside the diff; a total warning count can hide replacement warnings. Full baseline rebuilds on every PR unnecessarily repeat compilation.

## Risks

SARIF matching is heuristic, so relocated or modified diagnostics may be misclassified. Roslyn SARIF does not cover all MSBuild or restore diagnostics. Verify cold and warm cache runs and actual warning scenarios before archiving.
