# Proposal

## Why

The Standard, Ancient, and Lunar spellbook widgets construct ordinary teleport definitions in static script data even though the database already owns a keyed teleport-definition table. Moving those 26 definitions to the existing table gives the game world one authoritative, validated source for their destination and casting requirements while preserving teleport execution in C#.

## What Changes

- Seed all existing ordinary Standard, Ancient, and Lunar teleport values into the existing table without overwriting existing rows.
- Expose typed teleport definitions through a GameWorld startup catalog and Abstractions DTO; validate identities and definition values before gameplay.
- Build the three widget teleport lookups from the catalog, removing the parallel hard-coded ordinary teleport catalogue.
- Preserve requirement checks, rune consumption, destination selection, XP, restrictions, interruptions, movement, and animation execution.

## Capabilities

### New Capabilities
- `magic-teleport-definitions`: ordinary spellbook teleports are loaded from validated persisted definitions.

### Modified Capabilities
- None.

## Impact

- `Hagalaz.Database.Migrations` seeding, `Hagalaz.Services.GameWorld` repository/catalog/DI, `Hagalaz.Game.Abstractions` DTO/catalog, `Hagalaz.Game.Scripts` teleport construction and `SpellBookTab`, plus focused tests and OpenSpec requirements.
- Reuses `SkillsMagicTeleportDefinition` and its existing `(button_id, spell_book)` primary key. No database migration or new cache-owned fields are required.
- Special, home, item, and other non-spellbook teleports remain outside this catalog.
