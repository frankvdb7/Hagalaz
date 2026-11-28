# Design

## Context

`Smithing.Bars` currently owns 13 bar definitions in scripts. Smelting resources and forging options are separate values inside each bar definition. `ISmithingService` and `SmithingService` exist but are empty and are not registered. `SmithingInterface` enumerates forging options by position, while `RawOreScriptFactory` enumerates every smelting ore. See proposal.md for motivation and the delta spec for behavior.

## Goals / Non-Goals

**Goals:**
- Keep one readable persisted parent definition per bar and explicit ordered child rows for smelting ores and forging options.
- Make the existing Smithing service the sole runtime reader, preloaded before item script factories enumerate ore IDs.
- Preserve every existing recipe value and option slot.

**Non-Goals:**
- Change gameplay values, fill empty forging options, correct existing validation behavior, or alter task and UI ownership.
- Introduce a generic recipe framework or database access from scripts.

## Decisions

- **Use explicit related entities.** Store bar ID, smelting level/XP, and forging XP on a bar definition; store each ore (item ID, count, position) and forging option (slot, optional product ID, product count, level, bars required) as an ordered child row. This is more readable and queryable than comma-separated columns or a property bag, and it represents the actual relationships. Empty forging slots remain rows with their slot and no product so UI positions survive. The existing Fletching string-array shape was considered but rejected because Smithing contains two different ordered collections and a universal packed representation would obscure them.
- **Reuse `ISmithingService` and `SmithingService`.** Expand the existing placeholder contract with synchronous lookup by bar ID, all definitions for furnace selection, and ore IDs for factory registration. Load definitions through a scoped repository during startup, map them to immutable/read-only abstractions, and register this startup service before `ItemScriptProvider`, following Fletching and Herblore. A database lookup per interaction was rejected because script interactions run on the game loop and factories need the full catalogue during startup.
- **Seed only missing bars.** The game-world seeder inserts a bar and all its child rows only when that bar ID is absent, so repeated startup seeding does not overwrite operator-edited definitions. The migration creates schema only; deployment's existing migration/seeding process owns schema application and data seeding.
- **Keep slot mapping in the script.** The persisted slot index becomes the forging option sequence used by `SmithingInterface`; furnace/anvil behavior and item/task mutations stay with the existing script owners.

## Risks / Trade-offs

- [A partially hand-deleted child collection on an already-seeded bar is not repaired by the insert-only seeder] → Seed a new bar and its children together in the same `SaveChanges` transaction; recovery of manually altered rows remains an operator action.
- [Startup loading now requires valid Smithing rows to be available after seeding] → Run the existing database migration and game-world seeding path before the game world starts; verify service loading with focused tests.
- [Ordering mistakes could change Smithing menu positions] → Persist explicit slot/order values and test representative empty-slot positions as well as populated ones.

## Migration Plan

1. Apply the additive schema migration.
2. Run the existing game-world seeding pipeline to insert all current Smithing definitions.
3. Start the game world, which loads Smithing definitions before item script factories register raw ore scripts.
4. Rollback consists of reverting the application and dropping the three new tables; the migration does not modify existing tables.
