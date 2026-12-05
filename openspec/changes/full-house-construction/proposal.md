# Full house Construction

## Why

The initial housing change supports one fixed Parlour and one chair. Players need to be able to build a complete house and use Construction beyond that first hotspot.

## What Changes

- Let an owner build and remove the room types supported by revision 742 on a connected plot, with the appropriate levels, costs, rotations, floor rules, and access constraints.
- Offer each supported furnishing and upgrade at its eligible hotspot. Add workbench production and placement for supported flatpacks, along with the interactions and configuration that make functional buildables usable.
- Publish and seed a verified catalog of room types, hotspots, recipes, and products. Use revision-742 evidence to determine coverage and Hagalaz assets and templates to render the supported buildables.
- Evolve the dedicated housing record into a layout that can persist multiple rooms, furnishings, and their configuration. Continue to commit costs, outputs, XP, and housing together and preserve existing houses.

## Capabilities

### Modified Capabilities

- `player-owned-house` replaces the fixed room and furnishing restrictions introduced by `minimal-player-owned-house` with catalog-driven building. Apply the baseline change before this one and sync its spec before archiving this follow-up.

## Impact

The Characters service owns durable housing and the existing revisioned save transaction. The GameWorld housing service, dynamic region APIs, game scripts, and Construction catalog own build validation and projecting the layout. Use the existing database migrator and seed coordinator, inventory transactions, skill XP path, and map cleanup.

## Scope and acceptance

- Scope is player-owned house Construction for the same revision-742 target as #635, including workshop flatpacks and built features with configuration, such as stairs or house teleports. Visiting, servant management, house relocation, and training that does not build a house item are separate gameplay features.
- Acceptance requires a coverage ledger and runnable catalog validation tying every supported room variant, hotspot option, and flatpack to a usable build path. A missing or contradictory entry remains open with its evidence gap recorded.
- Verify low- and high-level builds, rejection paths, rotation and vertical access, flatpack production and placement, and both decorative and functional furnishings across logout, restart, and reclaimed instances. Preserve the existing profile-independent housing and save guarantees.
