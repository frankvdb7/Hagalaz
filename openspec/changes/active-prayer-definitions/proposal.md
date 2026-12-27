# Proposal

## Why

Active standard prayer and Ancient Curse metadata—level requirements, base drain intervals, client activation bit positions, directional deactivation lists, and ordered slot lists—currently live as static arrays inside `Hagalaz.Game.Abstractions/Model/Creatures/Characters/PrayerConstants.cs`, while `Hagalaz.Data/Entities/SkillsPrayerDefinition.cs` models only bone/ash training items.

This keeps server-owned active prayer metadata in parallel static arrays instead of persisting it in the database-backed definition/service model tracked by #373.

## What Changes

Implement GitHub issue #720 and retire `PrayerConstants.cs` completely by persisting all active prayer and Ancient Curse metadata in dedicated tables preloaded into memory:

1. **Cache ownership verified (revision 742):**
   - ClientMaps `2279` (standard slot order 0..29), `1446` (standard activation-bit order 0..29), and `862`/`863` (curses slot order 0..19) reference Structs (Index 2 Archive 26: `660..686, 1005, 1006, 1029` and `888..907`).
   - Those Structs contain UI display metadata: tooltip (`734`), sprites (`735`/`736`), client UI required level (`737`, matching all 50 current values), requirement text (`738`), and members flag (`739`).
   - The 742 cache does not contain base drain intervals/rates, mutual exclusion rules, or combat/stat effects.
   - `Hagalaz.Cache` has no Struct codec/provider, and CI/integration tests run without the local cache files.
   - Persist `(prayer_book, slot_index, prayer_key, required_level, base_drain_interval_ms, activation_bit)` in `skills_active_prayer_definitions` and directional deactivation edges `(prayer_book, slot_index, deactivates_slot_index)` in `skills_active_prayer_deactivations` without duplicating UI tooltips, sprites, requirement strings, or members flags.
2. **Persistence & Seeding:**
   - Add `SkillsActivePrayerDefinition`, `SkillsActivePrayerDeactivation`, `HagalazDbContext` mappings, and additive schema-only EF Core migration `AddActivePrayerDefinitions`.
   - Seed all 50 active prayers (30 `StandardBook`, 20 `CursesBook`), their activation bits, and their exact directional deactivations deterministically via insert-only `ActivePrayerDefinitionSeeder`.
   - Keep `skills_prayer_definitions` strictly for bone/ash training items.
3. **Domain abstractions & hot-path preload:**
   - Extend `ActivePrayerDefinitionDto` with `ActivePrayerKey PrayerKey`, `StandardPrayer`, `AncientCurse`, `ActivationBit`, and `DeactivatesSlots`.
   - Convert `PrayerBook`, `NormalPrayer`, and `AncientCurses` into `readonly record struct` ValueObjects (`NormalPrayer` and `AncientCurses` backed by a shared `PrayerValueObjectRegistry<T>`, retiring legacy bitfields; `PrayerBook` carrying `ClientConfigValue`, `ActivationConfigId`, `SlotCount`, and a numeric/string `JsonConverter` wired through `ProfileSetValueAction<PrayerBook>` / `JsonDictionary`).
   - Extend `IActivePrayerCatalog` with `TryGetStandardPrayer` and `TryGetAncientCurse`.
   - Delete `PrayerConstants.cs`.
   - Implement `ActivePrayerDefinitionRepository` (eager-loading `Deactivations`) and startup-preloaded `ActivePrayerCatalog` backed by immutable slot-indexed `ImmutableArray` storage with strict load-time validation and zero-allocation O(1) lookups.
4. **Gameplay refactor:**
   - Update `Prayers` to read required levels, base drain intervals, activation bits, and directional deactivations (for both standard prayers and Ancient Curses) from `IActivePrayerCatalog`.
   - Update `QuickPrayer` and `PrayerTab` to resolve prayers by slot index through `IActivePrayerCatalog`.

## Non-Goals

- Do not rebalance or apply historical revision-742 corrections (#626): preserve legacy behavior verbatim (including `ThickSkin` deactivating slot `12` rather than `13`, and `ProtectFromSummoning` asymmetry).
- Do not mix bone/ash training items (`SkillsPrayerDefinition`) with active prayers.
- Do not move activation/deactivation control flow, prayer effects, protection calculations, drain accumulation math, or player state out of C#.
- Do not introduce database I/O, sync-over-async, async ripple, or heap allocations in the prayer tick or activation hot paths.
