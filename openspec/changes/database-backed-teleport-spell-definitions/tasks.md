# Tasks

## 1. Seed the existing teleport definitions

- [x] 1.1 Add deterministic additive seed rows for all 26 ordinary Standard, Ancient, and Lunar teleports and register the seeder; verify exact values, repeat seeding, and preservation of existing composite-key rows in seeder tests.

## 2. Load and validate definitions before gameplay

- [x] 2.1 Add the teleport definition DTO, repository, startup catalog, and DI registrations without exposing persistence types to scripts; verify rune mapping, composite identity, all 26 seeded definitions, and duplicate/invalid row failures in focused catalog tests. Runtime availability follows configured database rows without a parallel expected-key list.

## 3. Build spellbook teleports from the catalog

- [x] 3.1 Inject the catalog into `SpellBookTab` and replace the static ordinary teleport dictionaries with catalog-built Standard, Ancient, and Lunar script lookups; verify overlapping buttons resolve by book and no ordinary hard-coded definitions remain.
- [x] 3.2 Add representative teleport script and spellbook regression tests for destination, distance, level/rune rejection, rune consumption, XP equivalence, and special/home teleport behavior.

## 4. Integration verification

- [x] 4.1 Run focused seeder, GameWorld catalog, and script tests plus Rider file diagnostics and affected builds; inspect the final diff and report any unverified broader checks.
