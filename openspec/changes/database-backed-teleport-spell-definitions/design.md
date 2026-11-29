# Design

## Context

See proposal.md for motivation and the `magic-teleport-definitions` delta for behavior. The existing `SkillsMagicTeleportDefinition` table has all required values and its EF key is `(ButtonId, SpellBook)`. `SpellBookTab` currently owns 26 ordinary spell definitions in three dictionaries; `StandardTeleportScript` owns level/rune checks and rune consumption. GameWorld already preloads combat and miscellaneous Magic definitions through `IStartupService`, and the migrations host runs seeders after applying schema migrations.

## Goals / Non-Goals

**Goals:**
- Use one persisted row per ordinary teleport, with spellbook plus existing widget button ID as the identity.
- Expose an immutable domain DTO/catalog loaded and validated before gameplay.
- Keep scripts free of EF and persistence entity dependencies and avoid database access on widget/tick paths.

**Non-Goals:**
- Add a new table, columns, migration, cache fields, generic spell framework, or shared catalog that merges unrelated spell types.
- Change teleport behavior or values, migrate home/item/special teleports, or resolve revision-specific widget identities under #411/#415.

## Decisions

- **Reuse the existing table and composite key.** The database model and historical migrations already define `(button_id, spell_book)` as the primary key; overlapping button IDs are valid. No migration or key change is needed. Button IDs remain the existing widget routing values, with no new cache-owned column or identity remapping.
- **Add a focused typed catalog.** A GameWorld repository projects `SkillsMagicTeleportDefinition` rows into a `TeleportSpellDto` in Game.Abstractions. A dedicated `MagicTeleportCatalog` loads the three supported books through a scoped repository during the existing startup-service phase. `SpellBookTab` synchronously reads that in-memory list and creates `StandardTeleportScript` instances. We will not extend the combat catalog or introduce a universal spell-definition service: their behavior and data models differ.
- **Validate at the catalog boundary.** Validate supported spellbook/button identities, complete coverage of the 26 existing ordinary spells, positive levels, non-negative XP, valid world coordinates/distance, and equal non-empty rune/count arrays with known rune IDs and positive counts. Fail startup with the exact spellbook/button identity for bad persisted rows. Startup validation avoids hiding malformed rows as uncastable widgets.
- **Seed additively and deterministically.** Seed the 26 current values using the existing tuple key; insert absent rows only and preserve pre-existing rows. Keep the three explicit data sets easy to compare to the existing script values, and test their full equality. No automatic update path is introduced.
- **Keep execution ownership in scripts.** `StandardTeleportScript` remains responsible for level and rune checks, rune removal and normal teleport callbacks. `TeleportSpellScript` keeps restrictions, interruptions, destination scatter, movement, animations, and XP award. Only its construction inputs move to the DTO/catalog. Home, item, and other special teleport classes remain independent.

## Risks / Trade-offs

- [Risk] A missing or malformed seeded row prevents GameWorld startup. → The seeder inserts all 26 rows, tests verify the full set and repeat-seed preservation, and failures identify the row.
- [Risk] Existing operator-edited rows are preserved even if they differ from the former script constants. → This follows the established additive seeder policy; catalog validation guarantees structural validity, while values remain database-owned after first seed.
- [Risk] Widget button IDs may later require revision-aware remapping. → This change retains their current values and schema; coordinate the actual remap with the dedicated #415 work under #411.

## Migration Plan

1. Deploy the additive seeder with the existing GameWorld migration runner; no schema migration is required.
2. Start GameWorld, which loads and validates the teleport catalog before gameplay services become ready.
3. Roll back by reverting the catalog consumer and seeder registration; retained rows are harmless and existing operator data is not deleted.
