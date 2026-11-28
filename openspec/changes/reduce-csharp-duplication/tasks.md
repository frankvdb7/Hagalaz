## 1. Consolidate repeated test code

- [x] 1.1 Merge equivalent Huffman cases and run the Security test project.
- [x] 1.2 Share the async query fixture and run MapRegionLoaderTests and WorldStatusRequestConsumerTests.

## 2. Consolidate repeated gameplay code

- [x] 2.1 Verify OverloadTask reachability and resolve the duplicate boost code as described in the design. Run HerbloreOverloadTests.
- [x] 2.2 Extract the shared climb sequence where preconditions and timing agree. Verify the affected click handlers, destinations, and delayed movement in focused tests.
- [x] 2.3 Reuse the common melee special-attack sequence where behavior agrees. Verify representative attacks, weapon-specific effects, and the affected script registration.
- [x] 2.4 If the unchanged scan still reports 2% or more, consolidate symmetric traversal within each affected pathfinder and run its directional, reach, and blocking tests. Record the preceding scan if this work is unnecessary.

## 3. Verify the result

- [x] 3.1 Run jscpd 5.4.3 with the committed configuration and confirm the raw duplicated-line percentage is strictly below 2%. Record totals and check for newly reported clones relative to the starting revision.
- [x] 3.2 Run the solution build, review the diff for unintended changes, and report any new warnings or unverified checks.

## Verification

jscpd 5.4.3 with the committed configuration reported 5,966 duplicated lines out of 298,544 (1.998365%), down from 6,408 out of 298,868 (2.144090%). The comparison against the starting HEAD reported zero new clones. The scan passed after the melee refactor, so no pathfinder changes were needed.

The Rider solution build passed. Focused tests passed in Security (82 passed, two existing skips), Game World (23 passed), and Game Scripts (36 passed). The .NET CLI ran the focused tests because the Rider test tool did not accept the supplied targets. The build continued to report existing package and analyzer warnings. git diff --check passed.

The configured 2% threshold passed alongside the new-clone check. A separate temporary configuration with a 1.99% threshold rejected the same source scan with exit code 1.
