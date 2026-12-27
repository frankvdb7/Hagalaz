# Spec Delta

## Purpose

Active prayer definitions move all standard prayer and Ancient Curse metadata out of `PrayerConstants.cs` into dedicated persisted tables preloaded into an immutable startup catalog, keeping bone/ash training items (`SkillsPrayerDefinition`) separate and retiring `PrayerConstants.cs`.

## ADDED Requirements

### Requirement: Active prayer and curse definitions preserve existing values, activation bits, and deactivations
The active prayer catalog MUST expose all 30 standard prayers (`StandardBook`, slots `0..29`) and all 20 Ancient Curses (`CursesBook`, slots `0..19`) with exact preservation of prayer identity, enum value, slot index, required Prayer level, base drain interval in milliseconds per prayer point, client activation bit position, and directional deactivation slot list.

#### Scenario: Standard prayers and Ancient Curses match legacy values
- **WHEN** `ActivePrayerCatalog` loads the seeded definitions
- **THEN** every `NormalPrayer` and `AncientCurses` member resolves to its exact `Book`, `SlotIndex`, `PrayerKey`, enum member, `RequiredLevel`, `BaseDrainIntervalMs`, `ActivationBit`, and `DeactivatesSlots` matching the former `PrayerConstants` arrays and `AncientCurses` bitfield groups

#### Scenario: Training item definitions remain separate
- **WHEN** active prayer definitions are migrated and seeded
- **THEN** `skills_active_prayer_definitions` and `skills_active_prayer_deactivations` store only active prayer metadata, and `skills_prayer_definitions` continues to store bone/ash training items exclusively

### Requirement: Load-time validation rejects incomplete or invalid definitions
`ActivePrayerCatalog.LoadAsync` MUST validate every loaded row, deactivation edge, and completeness across both prayer books, throwing a descriptive `InvalidOperationException` on empty, missing, duplicate, mismatched, or out-of-range data.

#### Scenario: Reject malformed active prayer definitions at startup
- **WHEN** loaded rows are empty, have an invalid prayer book name or casing, an out-of-range slot index, a mismatched prayer key, duplicate `(book, slot_index)`, a required level outside `1..99`, a non-positive base drain interval, an activation bit outside `0..30`, a duplicate activation bit within a book, an out-of-range/self/duplicate deactivation target slot, or miss any of the 30 standard prayers or 20 Ancient Curses
- **THEN** catalog loading fails with a descriptive `InvalidOperationException`

### Requirement: Preloaded hot path with zero DB I/O and zero steady-state allocations
Gameplay activation, deactivation, mutual exclusion, activation bitmask updates, quick prayers, prayer tab clicks, book switching, and `Prayers.Tick()` MUST resolve active prayer metadata strictly from the startup-preloaded `IActivePrayerCatalog` with no `PrayerConstants` dependency, no EF Core/DbContext references, no database I/O after startup load, and zero heap allocations on steady-state lookups.

#### Scenario: Activation, bitmasks, drain ticks, quick prayers, and book switching operate purely from memory
- **WHEN** `ActivePrayerCatalog` has loaded and its DI scope/DbContext is disposed
- **THEN** `Prayers` enforces exact level gating and chat messages, writes exact varp `1395`/`1582` activation bitmasks, drains points with bonus scaling using the existing drain-before-increment tick order, enforces directional deactivation rules (including legacy `ThickSkin` slot `12` and `ProtectFromSummoning` asymmetry), switches books cleanly via `DeactivateAllPrayers`, `QuickPrayer` and `PrayerTab` resolve slots via `IActivePrayerCatalog`, and steady-state lookups allocate zero bytes

#### Scenario: None value objects and invalid slot indices are rejected
- **WHEN** a caller requests a definition for `NormalPrayer.None` / `default(NormalPrayer)` or `AncientCurses.None` / `default(AncientCurses)`, or requests an out-of-range/negative slot via `TryGetStandardPrayer`/`TryGetAncientCurse`, or calls before `LoadAsync` completes
- **THEN** `TryGetDefinition`/`TryGetStandardPrayer`/`TryGetAncientCurse` return `false` and `GetDefinition` throws `InvalidOperationException`

### Requirement: Deterministic insert-only seeding
`ActivePrayerDefinitionSeeder` MUST deterministically seed all 50 active prayer and curse definitions and their deactivation rows once and preserve any existing operator-modified rows.

#### Scenario: Re-running the seeder is idempotent and non-destructive
- **WHEN** `ActivePrayerDefinitionSeeder.SeedAsync` runs multiple times or after an operator edits an existing row's `RequiredLevel` or `BaseDrainIntervalMs`
- **THEN** `skills_active_prayer_definitions` contains 30 `StandardBook` rows and 20 `CursesBook` rows, `skills_active_prayer_deactivations` contains all seeded edges, and existing edited values remain unchanged
