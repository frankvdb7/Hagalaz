# Design

## Context

Cache inspection of revision 742 (`./Cache`) established that ClientMaps `2279` (standard prayers in slot order 0..29), `1446` (standard prayers in activation-bit order 0..29), and `862`/`863` (Ancient Curses in slot order 0..19) reference Structs in Index 2 Archive 26 (`660..686, 1005, 1006, 1029` for standard prayers; `888..907` for curses). Those Structs hold client UI display fields: tooltip (`734`), sprites (`735`/`736`), client UI required level (`737`, matching all 50 current Hagalaz values), requirement message (`738`), and members flag (`739`). They do not hold base drain intervals, mutual exclusion rules, or combat/stat effects.

To remove all static arrays from `PrayerConstants.cs` without duplicating UI tooltips/sprites or mixing bones/ashes with active prayers, the active prayer schema persists both the core metadata (`activation_bit`, `required_level`, `base_drain_interval_ms`) and the directional deactivation graph (`skills_active_prayer_deactivations`).

## Goals / Non-Goals

**Goals:**
- Give active standard prayer and Ancient Curse required levels, base drain intervals, activation bits, and directional deactivations one persisted source of truth.
- Keep `skills_prayer_definitions` dedicated to bone/ash training items.
- Remove `PrayerConstants.cs` completely and route `Prayers`, `QuickPrayer`, and `PrayerTab` through `IActivePrayerCatalog`.
- Preserve every existing value and behavior verbatim, including `ThickSkin` slot `12`, `ProtectFromSummoning` asymmetry, drain bonus scaling, tick order, activation bitmasks (varps `1395` and `1582`), and book switching.
- Preload and validate all 50 definitions and their deactivation rows at GameWorld startup with zero runtime DB I/O and zero steady-state allocations.

**Non-Goals:**
- Rebalancing or revision-742 historical corrections (#626).
- Persisting client UI tooltips, sprites, requirement strings, or members flags.
- Moving combat protection calculations, stat bonus application, or drain accumulation math out of C#.
- Generic rule engine, property bag, or runtime reload pipeline.

## Decisions

- **Two normalized tables:**
  - `skills_active_prayer_definitions`: `prayer_book` (`varchar(32)`), `slot_index` (`tinyint(3) unsigned`), `prayer_key` (`varchar(64)`), `required_level` (`tinyint(3) unsigned`), `base_drain_interval_ms` (`int(11)`), `activation_bit` (`tinyint(3) unsigned`). PK `(prayer_book, slot_index)`. Unique indexes on `(prayer_book, prayer_key)` and `(prayer_book, activation_bit)`.
  - `skills_active_prayer_deactivations`: `prayer_book` (`varchar(32)`), `slot_index` (`tinyint(3) unsigned`), `deactivates_slot_index` (`tinyint(3) unsigned`). PK `(prayer_book, slot_index, deactivates_slot_index)`. FK cascading from `skills_active_prayer_definitions`.
  - Both use `utf8mb4` / `utf8mb4_0900_ai_ci`.
- **Self-contained `ActivePrayerCatalog`:**
  - Uses `NormalPrayer.All` and `AncientCurses.All` directly (all prayer types—`PrayerBook`, `NormalPrayer`, `AncientCurses`, and `ActivePrayerKey`—are `readonly record struct` ValueObjects; `PrayerBook` preserves `0`/`1` profile JSON via `PrayerBookJsonConverter`, `JsonDictionary`, and `ProfileSetValueAction<PrayerBook>`).
  - Exposes typed `ActivePrayerKey` on `ActivePrayerDefinitionDto`.
  - Eager-loads `Deactivations` via `Include` in `ActivePrayerDefinitionRepository.FindAllAsync` (`AsNoTracking`).
  - Validates completeness (30 standard + 20 curses), book casing, slot bounds, key equality, level `1..99`, positive drain interval, activation bit `0..30` and uniqueness per book, and deactivation target bounds / non-self / uniqueness.
  - Exposes `TryGetDefinition`, `GetDefinition`, `TryGetStandardPrayer`, and `TryGetAncientCurse` via shared generic helpers with O(1) array indexing and zero steady-state allocations.
- **Delete `PrayerConstants.cs`:**
  - `Prayers` reads `RequiredLevel`, `BaseDrainIntervalMs`, `ActivationBit`, and `DeactivatesSlots` from `IActivePrayerCatalog`.
  - `QuickPrayer` iterates `_prayerCatalog.StandardPrayers` / `_prayerCatalog.AncientCurses` using `StandardPrayer` / `AncientCurse`.
  - `PrayerTab` injects `IActivePrayerCatalog` and uses `TryGetStandardPrayer` / `TryGetAncientCurse`.
- **Deterministic insert-only seeding:**
  - `ActivePrayerDefinitionSeeder` inserts each missing prayer together with its child `SkillsActivePrayerDeactivation` rows, leaving existing operator-maintained rows untouched.

## Risks / Trade-offs

- [Startup failure on missing or malformed persisted rows] -> Fail fast in `ActivePrayerCatalog.LoadAsync` with descriptive `InvalidOperationException` messages; `ActivePrayerDefinitionSeeder` populates all 50 definitions and all deactivation edges after migration.
- [Operator edits require restart to take effect] -> Consistent with `RangedEquipmentCatalog`, `CombatSpellCatalog`, `MagicMiscSpellCatalog`, and `MagicTeleportCatalog`.
- [`NormalPrayer.ThickSkin` encodes bit `1 << 8` in addition to slot `0`] -> Validate exact enum member equality in `TryGetDefinition`.

## Migration Plan

1. Apply additive schema-only migration `AddActivePrayerDefinitions`.
2. Run game-world seeding (`ActivePrayerDefinitionSeeder`) to insert all 50 definitions and their deactivation rows.
3. Start GameWorld so `ActivePrayerCatalog.LoadAsync` validates and preloads the immutable read model before characters are created.
4. Rollback by reverting the application and dropping `skills_active_prayer_deactivations` and `skills_active_prayer_definitions`; `skills_prayer_definitions` is untouched.
