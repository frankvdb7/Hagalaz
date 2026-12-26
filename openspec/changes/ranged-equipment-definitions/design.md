# Design

## Context

Cache inspection of revision 742 (`main_file_cache.idx19`) confirmed that item parameters already own `EquipSlot`, `EquipType`, `AttackSpeed` (param 14), `WeaponType` (param 686: 16=bow, 17=crossbow), `HasSpecialBar` (param 687), combat bonuses, and level requirements. Cache parameters do not express Hagalaz's weapon-to-ammo compatibility rules (param 21 exists only on weapons, param 23 is missing on god arrows and legacy/lent IDs, and differs from current behavior such as Dark bow excluding Ice arrows or Ogre bows allowing Rune and Brutal Rune arrows), do not group poison/fire/brutal/gem/enchanted/bane variants into server families, and contain no enchanted bolt or bolt-rack activation probabilities.

## Goals / Non-Goals

**Goals:**
- Represent ammunition compatibility cleanly with reusable profiles, standard tier caps, self-ammunition flags, and explicit exception families instead of a weapon×ammo cross product.
- Keep one authoritative runtime owner (`RangedEquipmentCatalog`) preloaded at startup and projected onto `IEquipmentDefinition` by `EquipmentStore`.
- Preserve every existing supported weapon, arrow, bolt, variant, compatibility decision, and base proc chance.
- Keep scripts decoupled from EF Core and persistence entities, with zero per-shot DB I/O or allocations.

**Non-Goals:**
- Historical revision-742 corrections (#626), projectile/graphic resource migration (#417), item-identity abstraction (#419), or weapon special energy costs (#724).
- Generic rule engine, property bag, or configuration framework.

## Decisions

- **Normalized profile + standard tier + explicit exceptions model:**
  - `combat_ranged_ammo_definitions` stores each arrow/bolt item ID, `ammo_kind` (`varchar(32)`), `family` (`varchar(64)`), optional `standard_tier`, and optional `activation_chance` (`decimal(5,4)`).
  - `combat_ranged_compatibility_profiles` stores reusable named profiles with `weapon_kind` (`varchar(32)`), optional `max_standard_tier`, and optional `self_ammo_family` (`varchar(64)`).
  - `combat_ranged_compatibility_profile_weapons` maps each supported weapon item ID uniquely to one profile.
  - `combat_ranged_compatibility_profile_exceptions` lists explicit `ammo_family` (`varchar(64)`) exceptions per profile (e.g., Ice, god arrows, Ogre/Brutal arrows, Bone bolts, Broad-tipped bolts, Kebbit bolts, Bolt rack, Training arrow).
- **`readonly record struct` value objects instead of enums:**
  - `RangedWeaponKind`, `RangedAmmoKind`, and `RangedAmmoFamily` follow the repository's `ConstructionRoomKey` / `ConstructionFurnitureGroup` pattern with ordinal equality, `TryParse`, and cohesive domain metadata (`CompatibleAmmoKind`, `AmmoKind`, `IsSelfAmmunition`, `IsFireArrow`).
- **Preloaded immutable read model + `IEquipmentDefinition` projection:**
  - `RangedEquipmentCatalog` implements `IRangedEquipmentCatalog` and `IStartupService`, loads all rows via `IRangedEquipmentDefinitionRepository` before `EquipmentStore` and `EquipmentScriptProvider`, validates every invariant, and swaps in an immutable `ReadModel` backed by `FrozenDictionary`, `FrozenSet`, and `ImmutableArray`.
  - `EquipmentStore.LoadEquipmentDefinition` attaches `RangedWeaponCompatibility` and `RangedAmmoDefinition` *before* checking the legacy `equipment_definitions` dictionary so ranged items without legacy animation/appearance rows still receive their metadata.
  - `RangedWeaponCompatibilityDto.IsCompatibleWith(RangedAmmoDefinitionDto)` checks self-ammo, kind match, standard tier cap, and `FrozenSet<RangedAmmoFamily>.Contains(ammo.Family)` with zero heap allocations.
- **Insert-only deterministic seeding:**
  - `RangedEquipmentDefinitionSeeder` inserts missing ammo definitions (by `ItemId`) and missing compatibility profiles (by `ProfileId`), leaving existing operator-maintained rows untouched.
- **Script factories replace static metadata arrays:**
  - `ArrowEquipmentScriptFactory` registers all arrow ammo IDs to `Arrows`.
  - `BoltEquipmentScriptFactory` registers all bolt ammo IDs except `RangedAmmoFamily.MithrilGrapple` (`9419`, owned by `MithGrapple.rseq.cs`) to `Bolts`.
  - `CrossbowLogicService` takes `IRandomProvider` so probability boundaries can be tested deterministically; disabled (`<= 0`) or absent proc chances return `false` without invoking RNG.

## Risks / Trade-offs

- [Startup ordering between `RangedEquipmentCatalog`, `EquipmentStore`, and `EquipmentScriptProvider`] → Register `RangedEquipmentCatalog` as an `IStartupService` before both `EquipmentStore` and `EquipmentScriptProvider` in `Startup.cs`.
- [Duplicate script registration for `MithrilGrapple` `9419`] → Exclude `RangedAmmoFamily.MithrilGrapple` in `BoltEquipmentScriptFactory` and verify via script registration unit tests.
- [Legacy `equipment_definitions` rows absent for ranged items] → Project ranged metadata onto `IEquipmentDefinition` before the early return in `EquipmentStore.LoadEquipmentDefinition`.
- [Operator edits leaving invalid rows] → Fail fast during `RangedEquipmentCatalog.LoadAsync` with descriptive `InvalidOperationException` messages.

## Migration Plan

1. Apply the additive schema-only migration `AddRangedEquipmentDefinitions`.
2. Run the existing game-world seeding pipeline to insert all 135 ammo definitions and 24 compatibility profiles.
3. Start GameWorld, which preloads and validates `RangedEquipmentCatalog` before `EquipmentStore` and `EquipmentScriptProvider`.
4. Rollback by reverting the application and dropping the four `combat_ranged_*` tables.
