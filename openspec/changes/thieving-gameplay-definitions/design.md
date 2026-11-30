# Design

## Context

`Thieving.Ppd` and `Thieving.Sd` are the current source of skill metadata, while loot contents are already owned by NPC/game-object definitions and `ILootService`. Existing skill definition services load EF-backed rows at game-world startup and expose in-memory read models to scripts. See the proposal and delta spec for scope and behavior.

## Goals / Non-Goals

**Goals:**
- Give persisted pickpocket and stall/chest metadata one authoritative owner and efficient lookups by NPC and game-object ID.
- Preserve grouped definitions and all existing values, including unmapped stall rows and sentinel values.
- Keep scripts independent of EF Core and preserve current startup and gameplay ownership.

**Non-Goals:**
- Move animation/graphic constants, success/failure formulas, task logic, inventory operations, or loot contents into the database.
- Change the script metadata mechanism used by the game script provider to route NPC and object IDs to script types.

## Decisions

- **Use separate strongly typed parent and mapping entities.** A pickpocket definition owns its level, XP, failure damage, and extra-loot thresholds, with child NPC-ID rows. A stall definition owns level, XP, respawn ticks, owner and replacement IDs, with child game-object-ID rows. This preserves current multi-ID groups and empty mapping groups without a generic property bag. A flattened row per NPC/object was rejected because it would duplicate group-level content and fail to represent empty stall groups.
- **Keep durable integer definition keys and mapping uniqueness constraints.** Seeded groups receive stable keys/order matching the current catalogue; mapping rows reference one parent and uniquely identify each NPC/object mapping. The service can then use a frozen in-memory dictionary for lookups without relying on collection scans in interaction handlers.
- **Add a dedicated `IThievingService` backed by a repository and startup-loaded read model.** This follows the existing Smithing, Herblore, and Fletching patterns. The service returns immutable script-facing DTOs keyed by NPC and game-object IDs; EF queries stay inside the game-world repository/service boundary. Script metadata attributes remain the script provider's routing declarations, while gameplay values come from the service.
- **Seed only missing definition groups.** The existing game-world seeding pipeline owns initial data insertion. A schema-only EF migration creates the tables; seeding inserts parent and mapping rows together and does not overwrite existing operator-maintained rows on later startup.
- **Keep `ILootService` authoritative for reward contents.** Pickpocket scripts continue using the NPC pickpocket loot-table ID and stall scripts the game-object loot-table ID. No loot entries or loot-table IDs are copied into Thieving entities.

## Risks / Trade-offs

- [An operator deletion of individual mapping rows from an existing group is not repaired by insert-only seeding] → Seed each group and mappings together; treat manual repairs as operator work, matching existing skill seeder behavior.
- [A mapping can be omitted or assigned to the wrong group during migration] → Compare every seeded mapping and scalar against the existing arrays, and test representative first/last groups plus mapping lookups.
- [Startup service ordering could leave scripts with an unloaded catalogue] → Register the service with the existing startup service mechanism and verify `LoadAsync` reads persisted rows into dictionaries before scripts execute.

## Migration Plan

1. Apply the additive schema migration.
2. Run the existing game-world seeding pipeline to insert the current Thieving groups and mappings.
3. Start the game world, which loads both catalogues before script interactions are available.
4. Rollback by reverting the application and dropping the new Thieving tables; no existing rows are modified by the migration.
