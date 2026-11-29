# Spec Delta

## Purpose

Defines the supported non-combat Magic spells whose level, rune requirements, and base Magic experience are maintained as persisted game definitions.

## ADDED Requirements

### Requirement: Supported miscellaneous Magic spells preserve their definitions
The game MUST provide definitions for Bones to Bananas, Bones to Peaches, Low Level Alchemy, and High Level Alchemy with their supported level, rune costs, and base Magic experience.

#### Scenario: Cast a supported spell
- **WHEN** a character meets the spell's level and rune requirements and its existing item or inventory eligibility checks pass
- **THEN** the spell uses its defined rune costs and awards its defined base Magic experience while preserving its existing gameplay behavior

#### Scenario: Reject a spell when requirements are unmet
- **WHEN** a character lacks the required Magic level or runes, or fails the spell's existing item or inventory eligibility checks
- **THEN** the spell does not commit its existing gameplay effects or award experience

### Requirement: Miscellaneous Magic spell definitions are available before gameplay
The game MUST validate and load supported miscellaneous Magic spell definitions before gameplay uses them, without performing persistence I/O during spell execution.

#### Scenario: Load valid definitions
- **WHEN** the game-world definition catalog starts with one valid definition for each supported spell
- **THEN** each supported spell can resolve its immutable definition from memory

#### Scenario: Reject invalid or incomplete definitions
- **WHEN** catalog loading encounters a duplicate or invalid spell identity, invalid level or experience, or mismatched rune and rune-count data
- **THEN** catalog loading fails with an error identifying the invalid definition
