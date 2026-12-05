# Full house Construction tasks

## 1. Establish catalog coverage

- [x] 1.1 Extract room and floor variants, relevant build menu definitions, and hotspot occurrences from the pinned 742 fixture. Record the cache hash, asset checks, and any missing evidence in a reproducible coverage ledger. Reconcile the 21 named room candidates with the reported total of 23.
- [ ] 1.2 Verify recipe costs, ingredients, alternatives, tools, XP, upgrade and unlock rules, and workshop products. Verify at least one entry from each recipe category against direct client/cache evidence and document the source or Hagalaz tuning decision for all gameplay values.
- [ ] 1.3 Add catalog tables and a Construction seeder using `IGameWorldSeeder`. Seed the verified catalog, including equivalents for the existing Parlour and chair. Test fresh and repeat seeding, reference integrity, and agreement between catalog queries and the coverage ledger.
    - `skills_construction_hotspots` stores room hotspot keys, their recipe groups, and the marker IDs used to validate and project furnishings. Repeat seeding preserves existing mappings.

## 2. Persist an expanded layout

- [x] 2.1 Define typed room, hotspot, and feature state and store the plan in `characters_houses`. Verify that characters without a house row hydrate as unowned.
- [x] 2.2 Hydrate and save the expanded layout through the Characters transaction and existing receipt path. Verify two rooms with independently placed furniture, consistent position and inventory during hydration, rollback before acknowledgement, duplicate delivery, and replay of legacy or omitted layout data.

## 3. Build and remove rooms

- [ ] 3.1 Materialize connected plots with supported rotation and floors using map templates. Verify doorway clipping, reused hotspot locations in separate rooms, a connected staircase, and reconstruction after dimension cleanup.
- [ ] 3.2 Implement catalog-driven selection, build, and removal from the game client. Verify room costs, level gating, ownership and mode, plot bounds, the last entrance, upper-floor support, stale confirmations, and removal without loss of unrelated rooms.

## 4. Build and use furnishings

- [ ] 4.1 Route catalog choices through eligible scene hotspots. Implement build, upgrade, and removal with ingredient alternatives, tools, costs, and XP. Verify the base chair and representative advanced recipes and use catalog fixtures to validate coverage across all rooms.
    - The Kitchen supports building and removing stoves, larders, baskets, tables, shelves, sinks, and barrels. One shelf recipe builds all three related pieces.
    - The Dining Room supports tables, two independent benches, fireplaces, curtains, and bell pulls. Wall decorations need heraldry configuration.
    - The Parlour supports all three rug, bookcase, and curtain tiers. Each set persists as one furnishing, including all 16 pieces of a rug.
- [ ] 4.2 Implement workbench production and compatible flatpack installation. Test the lowest and highest eligible bench tiers, full inventory, incompatible and occupied hotspots, item consumption, and XP on duplicate or cancelled actions.
    - Five workbench tiers, seven chair flatpacks, three bookcase flatpacks, three Kitchen table flatpacks, six Kitchen barrel flatpacks, and fourteen Dining Room flatpacks are implemented. The workbench groups options when the eligible products exceed the client widget limit.
- [ ] 4.3 Connect functional items and their persisted configuration to existing gameplay services. Exercise each distinct behavior family represented in the catalog, including vertical movement, configured teleport destinations, storage, and workbenches. Record and resolve any entries missing a usable interaction before claiming full catalog support.
    - All Dining Room bench tiers support sitting on the clicked seat. The pose follows room rotation and clears on movement, interruption, or logout.
    - The Parlour, Dining Room, and Bedroom share the clay, limestone, and marble fireplace recipes. Lighting an installed fireplace spends one regular log, awards Firemaking XP, and uses the temporary lit model.
    - Bookcase browsing still needs a catalogue of books and their unlock requirements.
    - Built Kitchen shelves and larders supply items, sinks fill containers and kettles, and the six barrels dispense house drinks. Tea brews in pots of four servings and grants a temporary Construction boost. House supplies expire on exit and are excluded from saves. Other furnishing interactions and the live client check remain open.

## 5. Verify the integrated build

- [ ] 5.1 Run the 742 client through purchase, ground and upper or lower floor builds, low- and high-level furnishing, flatpack production and placement, and a functional item configuration. Verify house identity, balances, XP, and furniture through logout inside the house, restart, and reentry. Verify a second owner and a reclaimed dimension cannot affect the first owner's layout.
- [ ] 5.2 Verify each eligible room, hotspot option, and flatpack has an enabled build path or a resolved evidence entry. Run the relevant Characters, GameWorld, game script, seeder, and data suites, the solution build, and `openspec validate full-house-construction --strict`.

## Workflow follow-up

- Sync the baseline `player-owned-house` requirements from `minimal-player-owned-house` before syncing this delta.
