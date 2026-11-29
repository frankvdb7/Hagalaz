# Tasks

## 1. Persist supported spell definitions

- [x] 1.1 Add the typed definition entity, DbContext mapping, and schema migration; verify the EF model and migration compile without changing cache-owned item columns
- [x] 1.2 Add and register an additive seeder for all four exact level, rune, and XP values; verify persisted values, repeat seeding, and preservation of existing rows in seeder tests

## 2. Load and validate definitions before gameplay

- [x] 2.1 Add the Abstractions identity/DTO/catalog contract, repository, GameWorld catalog, and registrations; verify rune mapping, all identities, invalid rows, and startup preload through focused tests

## 3. Use definitions in miscellaneous spell scripts

- [x] 3.1 Refactor the four scripts to read requirements and XP from the catalog while retaining existing C# behavior; verify exact costs/XP, rejected casts, item restrictions, and cache-owned alchemy values in script regression tests

## 4. Integration verification

- [x] 4.1 Run focused migration, GameWorld, and script test projects plus the affected builds; inspect the final diff and report any unverified broader checks
