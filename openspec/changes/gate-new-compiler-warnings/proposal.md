# Proposal

## Why

Historical compiler warnings make warnings-as-errors impractical. Newly introduced warnings can pass the same CI build that reports historical warnings.

## What Changes

Gate the existing .NET CI build on new compiler and Roslyn analyzer warnings relative to the exact pull-request base commit. Reuse that build, MSBuild SARIF output, GitHub Actions caching and Microsoft SARIF matching. Rebuild the base only if its reports are unavailable.

## Capabilities

### New Capabilities

- `compiler-warning-gate`: Differential compiler and analyzer warning enforcement in CI.

## Impact

CI configuration and build diagnostics only; no runtime behavior or application dependencies.

## Acceptance criteria

- Existing and removed warnings do not fail a PR; new unsuppressed compiler or analyzer warnings do.
- A new diagnostic in an unchanged source file is still gated. Moving existing diagnostics by inserting unrelated lines should not fail the check.
- Compare the exact PR base, with no silent empty or stale baseline fallback.
- Successful main builds publish reusable warning reports; a cache hit requires no second build.
- Reports identify new warnings by project, rule and location.

## Non-goals and stop conditions

No warning suppression, historical cleanup, frontend lint changes, MSBuild/NuGet warning gating, or application architecture changes. Stop before declaring the gate verified without successful hosted validation of both matching and new-warning rejection.
