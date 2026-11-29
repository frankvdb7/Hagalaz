# Proposal

## Why

Four implemented miscellaneous Magic spells keep level, rune costs, and XP in script constants, so their supported values have no deterministic persistence or startup validation path. Persisting those values will make definitions inspectable and consistent with the existing combat spell catalog while preserving spell execution in C#.

## What Changes

- Add a typed persisted definition and preloaded catalog for Bones to Bananas, Bones to Peaches, Low Level Alchemy, and High Level Alchemy.
- Seed each spell's current level, rune requirements, and XP exactly, adding absent rows without overwriting existing definitions.
- Have the four scripts read requirements and XP from the catalog while retaining existing conversion, item eligibility, alchemy value, animation, timing, and inventory behavior.
- Validate definition identities, levels, XP, and paired rune/count data while loading the catalog.

## Capabilities

### New Capabilities
- `miscellaneous-magic-spells`: persisted definitions supply requirements and base XP for the four supported non-combat Magic spells.

### Modified Capabilities
- None.

## Impact

- Adds a Magic definition table, EF mapping/migration, deterministic game-world seeder, GameWorld repository/catalog/DI registrations, an Abstractions DTO/interface, and focused persistence/catalog/script tests.
- Keeps alchemy values on the existing item definitions and keeps gameplay execution in `Hagalaz.Game.Scripts`.
- Excludes teleport and combat spell behavior; those remain separate issues.
