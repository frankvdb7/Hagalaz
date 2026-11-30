# Spec Delta

## Purpose

Thieving definitions preserve the supported NPC pickpocket and game-object stall/chest content as an authoritative catalogue that gameplay scripts can read while continuing to use existing loot tables for rewards.

## ADDED Requirements

### Requirement: Existing pickpocket definitions are represented faithfully
The Thieving catalogue MUST preserve every supported NPC mapping, required level, experience, failure damage, and extra-loot Thieving and Agility threshold, including sentinel threshold values.

#### Scenario: Load low- and high-level pickpocket definitions
- **WHEN** the pickpocket catalogue is loaded
- **THEN** the Man definition retains its NPC mappings, level 1, 8.0 experience, 10 failure damage, and thresholds 11 and 1, and the Dwarf Trader definition retains level 90, 556.5 experience, 10 failure damage, and maximum thresholds

#### Scenario: Resolve an NPC mapping
- **WHEN** a script requests the definition for a supported NPC ID
- **THEN** the catalogue returns the same pickpocket values as the current Thieving content

### Requirement: Existing stall and chest definitions are represented faithfully
The Thieving catalogue MUST preserve each current stall and chest mapping, required level, experience, respawn ticks, NPC owner ID, and replacement object ID, including entries with no object mapping.

#### Scenario: Load stall and chest definitions
- **WHEN** the stall catalogue is loaded
- **THEN** vegetable stalls retain level 2, 10.0 experience, 2 respawn ticks, and replacement object 634, and the Gold Chest retains object 59731, level 80, and 130.0 experience

#### Scenario: Resolve a game-object mapping
- **WHEN** a script requests a definition for a mapped stall or chest object ID
- **THEN** the catalogue returns the matching current gameplay values

### Requirement: Thieving scripts use the catalogue and existing loot definitions
Thieving scripts MUST obtain gameplay metadata through a service and MUST continue resolving reward contents through the existing NPC or game-object loot-table definition and loot service.

#### Scenario: Pickpocket a supported NPC
- **WHEN** a player attempts to pickpocket a supported NPC
- **THEN** existing level gating, failure damage, extra-loot thresholds, task sequencing, and loot-table resolution use the matching Thieving definition without changing gameplay behavior

#### Scenario: Steal from a supported stall or chest
- **WHEN** a player attempts to steal from a supported stall or chest
- **THEN** existing level gating, timing, owner and replacement-object behavior use the matching Thieving definition, and reward contents come from the object's existing loot table
