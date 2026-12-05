## 1. Finish the 742 fixture

- [x] 1.1 Characterize the safe dimension-0 return tile, fixed garden arrival, paired doorway, and chair replacement mapping with the pinned map and object providers. Record the destination-relative positions, planes, rotations, and collision assertions in the fixture test. Check that the selected portal, room-build hotspot, chair hotspot, product and exit offer the intended options in the 742 client before binding production actions.

## 2. Define content and durable state

- [x] 2.1 Write a migration and repository integration test for the typed level-1 Parlour and chair definitions. Seed the price, ingredients, tools and base XP, and verify that the startup catalog loads the intended definitions for scripts.
- [x] 2.2 Store owned layouts in `characters_houses`. Verify that a fresh Characters hydration returns the layout, inventory, XP and return tile together, and that retries and older snapshots preserve the housing row.

## 3. Connect the production interactions

- [x] 3.1 Write production-path tests for buying the house once, normal or building-mode entry, cross-owner rejection, and stale or failed entry. Wire the verified portal and confirmation dialogue to private dynamic population. Verify that only the canonical session enters and that pre-entry failure leaves no usable instance behind.
- [x] 3.2 Write failing production-path tests for the Parlour build and chair build and removal before wiring the supported object actions. Exercise missing or partial cost, wrong tools or mode, unsupported slot, duplicate confirmation, and scene publication after acknowledgement. Verify the exact costs and 66 base XP at a 1× rate.
- [x] 3.3 Test failure before outbox commit, retry after handoff, and a newer capture that includes the pending mutation. Connect housing completion to the existing snapshot receipt path and verify that a delivered or superseded acknowledgement cannot replay the debit or XP or publish into a retired instance.
- [x] 3.4 Write production-path tests for explicit exit, disconnect during entry or build, and removal and reuse of the active dimension. Wire safe overworld snapshot coordinates and instance teardown. Verify the owner can reenter and stale updates cannot alter the next scene.

## 4. Verify the full slice

- [ ] 4.1 Run the pinned 742 client through purchase, building-mode entry, Parlour placement, chair build, logout and service restart, reentry, chair removal, and a second reload. Verify safe exit, two-owner isolation, and consistent persisted balances, XP, and layout. Run the affected GameWorld, game script, Characters, and data tests, then the solution build and strict OpenSpec validation.
