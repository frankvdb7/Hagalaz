# Design

## Context

Rider rebuilt the current solution successfully and reported 681 build diagnostics. Its build API retains up to 100 entries. The previous cleanup recorded 2,386 distinct tracked C# warnings in InspectCode.

## Goals / Non-Goals

Reduce the current tracked C# warning count by at least 250. Preserve public contracts, serialized data shapes, and runtime behavior. Keep dependency and inspection policy changes out of this pass.

## Decisions

- Use Rider diagnostics to confirm source locations and InspectCode for the full inventory. Use identical SDK, analyzer, solution configuration, and severity settings before and after. Compare unique warning occurrences in tracked C# files and check the analysis logs for project-load errors.
- Review redundant declarations, malformed XML documentation, and focused compiler diagnostics first. Confirm cross-file usages with Rider before changing declarations. Leave positional record fields in place when callers, serializers, or mappings depend on them.
- Map each batch to affected behavior and run its existing tests. Where coverage is missing, add and run characterization tests against unchanged production code before editing it. Repeat the same tests after the fix.
- Prefer local fixes. Existing runtime owners and lifecycle rules apply to any cleanup that touches callbacks, resources, or asynchronous code.

## Risks / Trade-offs

InspectCode can report symbol resolution errors even when Rider builds the solution. Compare analysis failures before counting improvements. Use affected-project tests and the solution rebuild to verify compilation and behavior. Report broader test failures against the baseline.

## Baseline

Rider's rebuild passed. InspectCode 2026.3.0.2 completed with SDK 10.0.404 after explicit SDK selection. The SARIF contains 2,393 distinct warning occurrences in tracked C# files. The report also contains C# resolution errors, which are excluded from the warning count.

The first Rider test run passed all 4,904 tests across affected projects before the production edits. The expanded run added database and consumer coverage. It passed 5,000 tests and encountered 69 Docker-dependent failures because the Docker Desktop Linux engine was unavailable. The in-memory character mapping test passed.

## Verification

- A clean temporary worktree built successfully at the baseline and after applying the same source patch. Matching InspectCode 2026.3.0.2 runs found 2,396 and 2,127 distinct warning occurrences in tracked C# files, a net reduction of 269. Neither report contained analyzer errors, and no warning increased by file, inspection, and message.
- The direct worktree scans reported inconsistent symbol-resolution errors despite successful Rider builds, so the isolated comparison provides the verified counts.
- The Rider solution rebuild passed. A comparison of normalized warning messages from the isolated builds found zero additions.
- Existing focused tests covered the affected paths. The expanded Rider run passed 5,000 tests both before and after, with the same 69 Docker-dependent failures. Docker-backed behavior still needs a working engine for validation.

## Duplication follow-up

The initial 269-warning reduction predates the duplication follow-up. To preserve the baseline clone fingerprints, the follow-up keeps four existing connection-handler patterns and two existing combat documentation tags. It also replaces five identical hardware-field reads with a loop that reads the same bytes in order. The full warning count was measured before these adjustments.

The local jscpd 5.4.3 check passed against the PR base with zero new clones. Rider passed all 42 focused handshake, connection-handler, and NPC combat tests.
