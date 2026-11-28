## Context

The baseline has 374 clone findings, including exact and structural matches. At the current scan size, the target requires a net reduction of roughly 440 duplicated lines. Clone lengths are estimates because findings can overlap and refactoring also changes the denominator.

## Goals / Non-Goals

Keep shared gameplay rules with their current owners and retain each script's registration and configuration. Leave structurally similar DTOs, packet layouts, and unrelated service code alone.

## Decisions

1. Combine duplicate Huffman test cases while preserving distinct inline inputs and assertions. Share the in-memory async query test double used by map-region loader and world-status consumer tests inside the Game World test project.
2. Keep the live overload task's damage, stat order, and interruption intact. The current source only constructs OverloadBoostTask. Confirm OverloadTask has no reflective registration or external contract before removing it. If it must remain, share the boost formulas.
3. Share the common option-one climb and teleport sequence among the ladder, cave entrance, and rope scripts reported alongside LadderToTrainingEnd. Keep per-object metadata, destinations, preconditions, animation, delay, and fallback click handling at the appropriate caller.
4. Reuse common melee special-attack mechanics where weapon scripts perform the same operation. Preserve damage inputs, render order, energy cost, queued attacks, and equipped-state transitions. Weapon-specific effects stay in their weapon scripts.
5. If the scan still exceeds the target, consolidate symmetric traversal within SmartPathfinder and ProjectilePathfinder where the geometry permits it. Keep their collision rules separate. Preserve all coordinate transforms, flag selection, step accounting, and early-exit behavior. Avoid introducing an interface between the two pathfinders solely for reuse.

## Risks / Trade-offs

A clone detector can group code with distinct semantics. Review both instances and their production callers before extraction. Re-run the unchanged scan after each group and stop when the measured result is below 2%. Run focused checks for each group used, including directional and blocked traversal tests if pathfinding changes.

## Migration Plan

No data migration is required. Reverting the refactors restores the previous source layout.
