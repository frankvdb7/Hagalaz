# Tasks

## 1. Persisted Thieving definitions

- [x] 1.1 Add strongly typed pickpocket/stall definition entities and NPC/object mapping rows, configure keys and relationships in `HagalazDbContext`, and add a schema-only migration; verify the migration and model snapshot contain all tables and uniqueness constraints.
- [x] 1.2 Add an idempotent game-world seeder for every current pickpocket and stall/chest group and mapping; add tests that compare representative low/high-level values, sentinel thresholds, unmapped groups, and first/last ID mappings with the existing arrays.

## 2. Thieving service read model

- [x] 2.1 Add script-facing DTOs, repository contracts/implementation, and a startup-loaded `IThievingService` with NPC-ID and game-object-ID lookups; register the service, repository, and seeder in existing startup paths and verify focused service tests cover grouped mappings, missing IDs, and memory-backed reads.

## 3. Script migration

- [x] 3.1 Migrate pickpocket and stall/chest scripts and tasks to service DTOs, remove the static gameplay definition arrays and obsolete structs, and verify focused tests preserve level gating, fail damage data, extra-loot thresholds, respawn/replacement data, script registration, and existing loot-table resolution.

## 4. Integration verification

- [x] 4.1 Run focused Thieving script tests and build `Hagalaz.sln`; attempt the MySQL-backed seeder and GameWorld service tests, validate this OpenSpec change, and review the diff. Record that DB-backed tests cannot run when Docker is unavailable.

## Workflow follow-up

- Sync the `thieving-definitions` capability spec and archive this change after review.
