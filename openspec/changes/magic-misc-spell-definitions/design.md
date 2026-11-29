# Design

## Context

Combat spell definitions already use a database entity, a GameWorld repository, and an immutable-at-runtime startup catalog in `Hagalaz.Game.Abstractions`/`Hagalaz.Services.GameWorld`. Game-world seeders run after schema migration. Miscellaneous spell scripts are constructed through DI and retain execution in `Hagalaz.Game.Scripts`.

## Goals / Non-Goals

**Goals:**
- Persist and preload only the level, rune requirements, and base XP for the four supported miscellaneous spells.
- Preserve existing behavior and keep scripts dependent only on typed Abstractions contracts.
- Fail startup if the catalog contains missing, duplicate, or invalid supported definitions.

**Non-Goals:**
- Change spell animations, timing, item eligibility, conversions, alchemy value lookup, inventory behavior, or supported content values.
- Migrate combat or teleport spells or create a general spell rules engine.

## Decisions

- **A separate miscellaneous-spell table and typed identity.** Store one row per stable spell identity, not a widget button ID; the four scripts are not selected by a spellbook widget button. This keeps the data model specific to miscellaneous spells and avoids adding unrelated combat or teleport fields. A shared combat entity would carry irrelevant fields and blur ownership.
- **One domain DTO/catalog.** Expose a `MagicMiscSpellId` enum and `MagicMiscSpellDto` via `Hagalaz.Game.Abstractions`. A GameWorld startup service reads entities through a repository, maps rune item IDs into `RuneType`, validates duplicate/missing identities and values, then publishes an immutable lookup. The scripts read this catalog synchronously and do no database work.
- **Deterministic additive seeding.** A game-world seeder inserts rows only when the spell identity is absent and never overwrites existing values. The migration creates schema only; the existing migration runner applies it before registered seeders.
- **Keep runtime behavior authoritative in scripts and cache data.** Script code continues to own cast eligibility, inventory mutation, timing, animations, and messages. Alchemy payout continues to use `IItemDefinition.LowAlchemyValue` / `HighAlchemyValue`; those cache-backed item values are not copied into the new table.
- **Persist rune item IDs, not enum names.** This follows the combat spell table's existing representation and maps through the same RuneType item-ID conversion used by the current catalog. Validate the rune list and count list together at load.

## Risks / Trade-offs

- A missing or malformed row prevents GameWorld startup. The seeder supplies all four rows after migration, and catalog validation makes a bad deployment visible immediately.
- Changes to seeded values require the normal database update path; seeding intentionally does not overwrite operator edits.
- Definitions become visible after GameWorld restart, matching the existing startup catalog pattern.

## Migration Plan

1. Apply the schema migration and run the registered seeder in the existing database migration process.
2. Start GameWorld, which validates and preloads the four definitions before gameplay.
3. Rollback uses the normal code rollback; the unused definitions table is safe to retain. No existing item or character data is rewritten.
