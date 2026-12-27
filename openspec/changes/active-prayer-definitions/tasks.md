# Tasks

- [x] Verify revision-742 cache ownership for active prayers and Ancient Curses
- [x] Create and update OpenSpec change artifacts under `openspec/changes/active-prayer-definitions/`
- [x] Add `ActivePrayerDefinitionDto` (with `StandardPrayer`, `AncientCurse`, `ActivationBit`, `DeactivatesSlots`), `IActivePrayerCatalog` (with `TryGetStandardPrayer`, `TryGetAncientCurse`), and delete `PrayerConstants.cs`
- [x] Add `SkillsActivePrayerDefinition` (`ActivationBit`, `Deactivations`), `SkillsActivePrayerDeactivation`, `HagalazDbContext` mappings, and re-scaffold `AddActivePrayerDefinitions` schema-only migration
- [x] Update deterministic insert-only `ActivePrayerDefinitionSeeder` with all 50 definitions, activation bits, and directional deactivations
- [x] Update `ActivePrayerDefinitionRepository`, `ActivePrayerCatalog`, `Prayers`, `QuickPrayer`, and `PrayerTab` to use `IActivePrayerCatalog` with zero `PrayerConstants` references
- [x] Expand unit tests (`ActivePrayerCatalogTests`, `PrayersTests`), seeder tests (`ActivePrayerDefinitionSeederTests`), and integration tests (`ActivePrayerCatalogIntegrationTests`, `OracleProviderIntegrationTests`)
- [x] Run EF pending-model check, `dotnet build Hagalaz.sln`, unit test suites, `jscpd`, and OpenSpec strict validation
- [x] Convert `PrayerBook`, `NormalPrayer`, and `AncientCurses` to `readonly record struct` ValueObjects (with `PrayerValueObjectRegistry<T>`, `PrayerBookJsonConverter`, `JsonDictionary` converter support, and `ProfileSetValueAction<T>`) and introduce `ActivePrayerKey`
