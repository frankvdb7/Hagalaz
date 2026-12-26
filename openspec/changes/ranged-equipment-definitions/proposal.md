# Proposal

## Why

Ranged weapon-to-ammunition compatibility rules, arrow/bolt item-family classifications, and enchanted bolt / bolt-rack base activation probabilities currently live as hardcoded C# switches and static arrays inside `Hagalaz.Game.Scripts`:

- `Bows.cs` maps weapon IDs to bow types and suitable arrow families.
- `Arrows.rseq.cs` and `Bolts.cs` maintain static item-ID family arrays and metadata attributes.
- `CrossbowLogicService.cs` hardcodes crossbow/bolt compatibility and base enchanted bolt and bolt-rack proc chances.

This duplicates server-owned gameplay content across scripts instead of persisting it in the database-backed definition/service model tracked by #373.

## What Changes

Implement GitHub issue #719 by migrating only server-owned missing Ranged content into database-backed definitions preloaded before gameplay and projected onto `IEquipmentDefinition`:

1. **Cache ownership verified (revision 742):**
   - Already cache-owned (NOT duplicated in DB): `EquipSlot`, `EquipType`, `AttackSpeed` (param 14), `WeaponType` (param 686: 16=bow, 17=crossbow), `HasSpecialBar` (param 687), combat bonuses, and level requirements.
   - Server-owned missing content (migrated to DB):
     - Weapon-to-ammo compatibility profiles (standard tier cap, self-ammunition family, and explicit exception families).
     - Arrow/bolt item-to-family classification across poison, fire, brutal, god, ogre, gem-tipped, enchanted, bane, and special variants.
     - Enchanted bolt and bolt-rack base activation (proc) probabilities, including disabled (`0.0000`) effects.
2. **Persistence & Seeding:**
   - Add `combat_ranged_ammo_definitions`, `combat_ranged_compatibility_profiles`, `combat_ranged_compatibility_profile_weapons`, and `combat_ranged_compatibility_profile_exceptions` tables via an additive schema-only EF Core migration.
   - Seed all 135 ammo items (56 arrows, 79 bolts) and 24 compatibility profiles (104 weapon mappings, 23 exception rows) deterministically via `RangedEquipmentDefinitionSeeder` using insert-only semantics.
3. **Domain abstractions & hot-path preload:**
   - Add strongly typed `readonly record struct` value objects (`RangedWeaponKind`, `RangedAmmoKind`, `RangedAmmoFamily`), immutable read-only DTOs, and `IRangedEquipmentCatalog` to `Hagalaz.Game.Abstractions`.
   - Persist canonical value-object string keys (`varchar(32)` / `varchar(64)`) instead of numeric enum codes, matching Hagalaz's `ConstructionRoomKey` / `ConstructionFurnitureGroup` convention.
   - Expose nullable `RangedWeaponCompatibility` and `RangedAmmoDefinition` properties on `IEquipmentDefinition`, populated by `EquipmentStore` from the startup-preloaded `RangedEquipmentCatalog` (including when no legacy `equipment_definitions` row exists).
   - Validate all missing, duplicate, conflicting, out-of-range, and dangling definitions at startup load time.
4. **Script cleanup:**
   - Add `ArrowEquipmentScriptFactory` and update `BoltEquipmentScriptFactory` to enumerate ammo IDs from `IRangedEquipmentCatalog` (excluding `MithrilGrapple` `9419`, which remains owned by `MithGrapple.rseq.cs`).
   - Refactor `Arrows.rseq.cs`, `Ammo.cs`, `StandardBow.cs`, `DarkBow.rseq.cs`, `Bolts.cs`, and `CrossbowLogicService.cs` to read compatibility/family/activation data from `IEquipmentDefinition` and inject `IRandomProvider` for deterministic RNG testing.
   - Delete obsolete `Bows.cs`, `BowType.cs`, `ArrowType.cs`, `BoltType.cs`, and `CrossbowType.cs`.

## Non-Goals

- Do not rebalance or apply historical revision-742 corrections (#626): preserve all current compatibility rules and proc chances (including Sapphire `0.90`, Ruby `0.15`, Onyx `0.70`, Jade `0.00`, Bolt rack `0.20`, broad-tipped bolt `13480`, `PerformSpecial` `9740` branch, and bows currently mapped to no compatible arrows).
- Do not migrate projectile/graphic IDs (#417), item identities (#419), or weapon special attack energy costs (#724).
- Do not move RNG, special effect behavior, immunities, modifiers, ammo consumption, or damage logic out of C#.
- Do not introduce database I/O, async ripple, or heap allocations on the per-shot combat hot path.
