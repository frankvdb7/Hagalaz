## Why

Construction is available as a skill, but players have no house they can buy, enter, or furnish. [Issue #635](https://github.com/frankvdb7/Hagalaz/issues/635) introduces one persistent Construction activity in the revision-742 GameWorld.

## What Changes

- Let a character buy one house for 1,000 coins and enter or leave it through one verified portal. Each house has an owner-only instance and a safe overworld return tile.
- In building mode, let the owner build one fixed level-1 Parlour for 1,000 coins and build or remove a crude wooden chair in one hotspot. Building the chair requires level 1, a hammer and saw, two ordinary planks and two nails, and awards 66 base Construction XP.
- Save the layout in a dedicated housing table through the same Characters service transaction as inventory and Construction XP. After logout or restart, the owner can reenter and see the saved room and chair state. Rejected and duplicate actions leave the layout, costs, and XP unchanged.
- Use typed database-backed gameplay definitions for the room and chair. Bind the scene and interaction to the verified revision-742 cache and client resources.

## Out of scope

Guest entry, relocating houses, additional rooms or hotspots, rotation and multi-floor editing, servants, flatpacks, furniture use, and other Construction training methods.

## Acceptance and stop conditions

- Through production interactions, a level-1 owner can buy and enter, build the Parlour, build and remove the chair, and safely leave. After a successful build or removal followed by logout or restart, the saved layout, charges, and XP agree. Another character cannot enter or change the owner's house. Rejected builds preserve inventory and XP.
- Before implementing fixture-dependent behavior, verify the entry portal and safe tile, room and hotspot placement, product model references, and the client interactions used by the slice against the pinned 742 fixture. Keep unresolved fixture values out of runtime code.
- Verify that the existing character persistence boundary can keep a successful mutation, its cost, and its XP together on retry and restart before enabling the build interaction.

## Capabilities

### New Capabilities

- `player-owned-house`: Owner-only access, fixed-slot Construction, and persistent housing state.

### Modified Capabilities

- `map-region-teardown` allows idle cleanup to reclaim private dimensions containing dynamic regions after their players leave.

## Impact

GameWorld and game scripts for owner access and scene changes, the character snapshot and hydration path for state, and EF migrations and the existing definition repository pattern for Construction content. The slice reuses `MapRegionService`, game-object APIs, `ItemContainerTransaction`, and revisioned character persistence.
