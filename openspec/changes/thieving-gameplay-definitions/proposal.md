# Proposal

## Why

Thieving's pickpocket and stall/chest gameplay metadata is still embedded in static script arrays, making content updates require code changes and leaving the skill inconsistent with the other database-backed definition catalogues. Persist these definitions and expose them through a Thieving service while keeping loot contents in the existing loot-table system.

## What Changes

- Persist all current pickpocket NPC mappings, required levels, XP, failure damage, and extra-loot thresholds, plus stall/chest object mappings, levels, XP, respawn ticks, owner IDs, and replacement object IDs.
- Add schema migration, idempotent seed data, repository/service abstractions, and script-facing read models using existing startup loading and DI patterns.
- Replace `Thieving.Ppd` and `Thieving.Sd` lookups with the service and remove obsolete script-side definition structs.
- Keep loot resolution, gameplay calculations, state, animation/graphic constants, tasks, inventory, and object/NPC interactions under their current code owners.
- Preserve current gameplay values and mappings; do not add a generic rule engine or duplicate loot contents in Thieving tables.

## Capabilities

### New Capabilities
- `thieving-definitions`: Persisted pickpocket and stall/chest definitions exposed to scripts through a Thieving service.

### Modified Capabilities
- None.

## Impact

`Hagalaz.Data`, `Hagalaz.Database.Migrations`, `Hagalaz.Game.Abstractions`, `Hagalaz.Services.GameWorld`, `Hagalaz.Game.Scripts`, and focused data/service/script tests. No new runtime dependency and no EF Core access from scripts.
