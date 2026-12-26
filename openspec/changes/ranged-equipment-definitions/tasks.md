# Tasks

- [x] Create OpenSpec change artifacts under `openspec/changes/ranged-equipment-definitions/`
- [x] Add ranged equipment value objects (`RangedWeaponKind`, `RangedAmmoKind`, `RangedAmmoFamily`), immutable DTOs, `IRangedEquipmentCatalog`, and `IEquipmentDefinition` properties in `Hagalaz.Game.Abstractions`
- [x] Add EF Core entities, `HagalazDbContext` mappings, and `AddRangedEquipmentDefinitions` schema-only migration in `Hagalaz.Data`
- [x] Add deterministic insert-only `RangedEquipmentDefinitionSeeder` and register it in `GameWorldSeeding`
- [x] Implement `IRangedEquipmentDefinitionRepository`, `RangedEquipmentDefinitionRepository`, `RangedEquipmentCatalog`, `EquipmentStore` projection, and `Startup` registrations
- [x] Add `ArrowEquipmentScriptFactory`, update `BoltEquipmentScriptFactory`, refactor ranged combat scripts to use `IEquipmentDefinition` and `IRandomProvider`, and remove obsolete static data files
- [x] Add unit tests (catalog, EquipmentStore, allocations, ranged scripts, script registration) and integration/seeder/migration tests
- [x] Run EF pending-model check, `dotnet build Hagalaz.sln`, and applicable test suites; report Docker-dependent integration tests clearly if Docker is unavailable
