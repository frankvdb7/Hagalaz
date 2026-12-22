# Proposal

## Why

Historical compiler warnings make global warnings-as-errors impractical. Pull requests should not add warning-bearing code while existing warnings are gradually resolved.

## What Changes

Use Reviewdog's built-in .NET diagnostic parser and added-line filtering to reject compiler and analyzer warnings on added or modified lines in pull requests. Reuse the existing CI build and report findings as GitHub Actions annotations.

## Capabilities

### New Capabilities

- `compiler-warning-gate`: Changed-line compiler and analyzer warning enforcement in CI.

## Impact

The existing .NET CI job only. Reuse its build output, Reviewdog and GitHub Actions annotations.

## Acceptance criteria

- Warnings located on added or modified lines fail pull-request CI and are annotated.
- Warnings located exclusively on unchanged lines do not fail this gate.
- Build failures still fail CI, and existing tests and unrelated checks remain intact.
- No second compilation, diagnostic baseline, custom parser or application dependency is introduced.
- Fork pull requests can use the same read-only annotation and enforcement path.

## Non-goals and stop conditions

No baseline comparison, warning cleanup or suppression, frontend lint changes, or enforcement of diagnostics without a source line. A pre-existing warning on an edited line can fail; a new warning located outside the diff is not gated. Stop before declaring the gate verified without hosted CI evidence.
