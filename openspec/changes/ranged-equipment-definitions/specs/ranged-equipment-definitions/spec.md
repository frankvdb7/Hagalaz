# Spec Delta

## Purpose

Ranged equipment definitions move server-owned weapon-to-ammunition compatibility rules, ammunition item-family classifications, and enchanted bolt / bolt-rack base activation chances out of static scripts into a validated, preloaded catalog projected onto `IEquipmentDefinition`.

## ADDED Requirements

### Requirement: Weapon-to-ammunition compatibility preserves current supported behavior
The ranged equipment catalog MUST preserve all currently supported bow and crossbow weapon variants, arrow and bolt item families, standard tier caps, self-ammunition bows, and explicit exception families without duplicating cache-owned metadata.

#### Scenario: Standard tiered bow and crossbow compatibility
- **WHEN** a character attacks with a supported standard bow or crossbow and equipped ammunition
- **THEN** ammunition of the matching kind at or below the weapon profile's `MaxStandardTier` (including poison and gem-tipped variants) is accepted and higher-tier or wrong-kind ammunition is rejected

#### Scenario: Special and exception ammunition compatibility
- **WHEN** a character attacks with a Training bow, Ogre/Comp ogre bow, Dark bow, Magic/god bow, Yew bow, Dorgeshuun crossbow, Zanik's crossbow, Rune/Chaotic crossbow, Hunters' crossbow, or Karil's crossbow
- **THEN** only that profile's allowed tier and explicit exception families are accepted, preserving existing behavior (including Dark bow rejecting Ice arrows, Ogre bows accepting Rune and Brutal Rune arrows, Dorgeshuun/Zanik's accepting Bone bolts, and unsupported bows rejecting all arrows)

#### Scenario: Self-ammunition bows fire without consuming quiver arrows
- **WHEN** a character attacks with a Crystal bow (4212, 4214-4223) or Zaryte bow (20171, 20173)
- **THEN** the weapon profile reports `UsesSelfAmmunition = true` with its dedicated `SelfAmmoFamily`, fires without requiring or consuming quiver ammunition, and rejects ordinary quiver checks through `IsCompatibleWith`

### Requirement: Bolt and bolt-rack activation chances are definition-backed
The ranged equipment catalog MUST expose the existing base activation chance for every enchanted bolt and bolt rack (including disabled `0.0` Jade bolts), preserving current values and keeping RNG and effect behavior in C#.

#### Scenario: Evaluate activation chance boundaries
- **WHEN** `CrossbowLogicService` evaluates whether an enchanted bolt or bolt rack triggers its special effect
- **THEN** absent or `<= 0.0` chances return `false` without invoking RNG, and positive chances trigger when `IRandomProvider.NextDouble() <= activationChance`

#### Scenario: Preserve current base proc values
- **WHEN** the seeded catalog is loaded
- **THEN** Opal (9236)=0.09, Jade (9237)=0.00, Pearl (9238)=0.10, Topaz (9239)=0.11, Sapphire (9240)=0.90, Emerald (9241)=0.40, Ruby (9242)=0.15, Diamond (9243)=0.12, Dragon (9244)=0.10, Onyx (9245)=0.70, and Bolt rack (4740)=0.20, while non-enchanted ammunition has `ActivationChance = null`

### Requirement: Load-time validation rejects malformed definitions
`RangedEquipmentCatalog.LoadAsync` MUST validate all loaded profiles and ammunition definitions and throw `InvalidOperationException` on missing, empty, duplicate, inconsistent, or out-of-range data.

#### Scenario: Reject invalid catalog data at startup
- **WHEN** loaded profiles or ammunition rows contain empty sets, zero item IDs, duplicates, invalid kinds or families, self-ammo conflicts, conflicting family tiers, out-of-range activation chances, or exception families with no loaded ammo definition
- **THEN** catalog loading fails with a descriptive `InvalidOperationException`

### Requirement: Preloaded hot path with zero persistence leakage
Gameplay scripts MUST read ranged compatibility and activation metadata strictly through domain abstractions (`IEquipmentDefinition` and `IRangedEquipmentCatalog`) preloaded at startup, with no EF Core/DbContext references, no per-shot I/O, and no heap allocations on steady-state compatibility checks.

#### Scenario: Lookup after disposal and script registration
- **WHEN** `RangedEquipmentCatalog` has finished `LoadAsync` and its DI scope/DbContext is disposed
- **THEN** `EquipmentStore`, combat checks, `ArrowEquipmentScriptFactory`, and `BoltEquipmentScriptFactory` serve all metadata strictly from immutable memory, and `MithrilGrapple` (9419) remains owned exclusively by `MithGrapple.rseq.cs`
