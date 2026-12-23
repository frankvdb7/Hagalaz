# Proposal

## Why

Historical compiler warnings make global warnings-as-errors impractical. Pull requests should not add warning-bearing code while existing warnings are gradually resolved.

## What Changes

Use Reviewdog's built-in .NET diagnostic parser and added-line filtering to reject compiler and analyzer warnings on added or modified lines in pull requests. Reuse the existing CI build and post inline PR review comments via `github-pr-review`, falling back to GitHub Actions annotations when write permissions are unavailable (forked and read-only bot pull requests).

## Capabilities

### New Capabilities

- `compiler-warning-gate`: Changed-line compiler and analyzer warning enforcement in CI.

## Impact

The existing .NET CI job only, with job-scoped `pull-requests: write` permission. Reuse its build output, Reviewdog, inline PR review comments and GitHub Actions annotation fallback.

## Acceptance criteria

- Warnings located on added or modified lines fail pull-request CI and are posted as inline PR review comments (or annotations when write permissions are unavailable).
- Warnings located exclusively on unchanged lines do not produce review comments or fail this gate.
- Build failures still fail CI, and existing tests and unrelated checks remain intact.
- No second compilation, diagnostic baseline, custom parser, personal access token, `pull_request_target` trigger, or application dependency is introduced.
- Fork pull requests fall back to read-only annotations while enforcing the same changed-line warning gate.

## Non-goals and stop conditions

No baseline comparison, warning cleanup or suppression, frontend lint changes, or enforcement of diagnostics without a source line. A pre-existing warning on an edited line can fail; a new warning located outside the diff is not gated. Stop before declaring the gate verified without hosted CI evidence.
