# Proposal

## Why

Smithing's `Smithing.Bars` array in `Hagalaz.Game.Scripts/Skills/Smithing/Smithing.cs` is the authoritative catalogue for smelting and forging. Updating recipe content therefore requires a code change, and the existing Smithing service abstraction is empty.

## What Changes

- Add explicit persisted Smithing bar, ore requirement, and forging option definitions, preserving all current values and forging slot positions, including empty and incomplete forging sets.
- Add an idempotent game-world seeder, schema-only migration, focused repository/service contracts, and a startup-preloaded read model for scripts.
- Migrate Smithing behavior and the raw-ore script factory to use the service; remove the static recipe catalogue and its script-side definition types.
- Keep furnace/anvil interactions, inventory operations, tasks, dialogue/UI behavior, and validation logic in scripts.
- Do not add Smithing content or change any current recipe values or gameplay behavior.

## Acceptance Criteria

- The static `Smithing.Bars` catalogue and obsolete script-side recipe definition types are removed.
- Every existing smelting and forging value and forging option position is stored and loaded through the DI-backed Smithing service.
- Scripts use the service without depending on EF Core, and focused tests cover representative bronze, iron, steel, and higher-tier definitions and behavior.

## Stop Conditions

Pause if preserving a current recipe or script behavior requires changing gameplay rules or adding new Smithing content; capture that work as a separate change.

## Capabilities

### New Capabilities
- `smithing-definitions`: Persisted smelting and forging definitions exposed to scripts through a Smithing service.

### Modified Capabilities

## Impact

`Hagalaz.Data`, `Hagalaz.Database.Migrations`, `Hagalaz.Game.Abstractions`, `Hagalaz.Services.GameWorld`, `Hagalaz.Game.Scripts`, and Smithing/database/service tests. No new runtime dependency or database access from scripts.
