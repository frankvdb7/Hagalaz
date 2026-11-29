# Tasks

## 1. Persisted Smithing definitions

- [x] 1.1 Add the Smithing bar, ore, and forging option entities with explicit ordered child relationships, map them in `HagalazDbContext`, and add a schema-only migration; verify the migration and model snapshot contain the three tables and ordering keys.
- [x] 1.2 Add an idempotent game-world seeder for every current Smithing bar, ore, and forging slot; add seeder tests that verify all rows plus representative bronze, iron, steel, and higher-tier values and empty slot order.

## 2. Smithing service read model

- [x] 2.1 Add Smithing DTOs and repository contracts/implementation, implement synchronous in-memory lookups and startup loading in `SmithingService`, and register repository, service, seeder, and startup order; verify mapping and service-load tests cover bar, ore, and forging lookups.

## 3. Script migration

- [x] 3.1 Migrate Smithing flows, widget/task data, and `RawOreScriptFactory` to the service; remove the static catalogue and obsolete script definition types; add focused regression tests for representative smelting/forging behavior and ore-script registration.

## 4. Integration verification

- [x] 4.1 Run the focused migrations, GameWorld service, and Smithing script tests, build `Hagalaz.sln`, validate the OpenSpec change, and review the final diff for catalogue completeness, changed gameplay values, and new warnings.

## Workflow follow-up

- Archive the change after review and sync the Smithing capability spec.
