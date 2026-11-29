# Spec Delta

## Purpose

Provides validated, persisted definitions for ordinary Standard, Ancient, and Lunar spellbook teleports while keeping cast execution and special teleport behavior in the game scripts.

## ADDED Requirements

### Requirement: Ordinary spellbook teleports use persisted definitions
The system SHALL provide every supported ordinary Standard, Ancient, and Lunar teleport from its persisted spellbook definition, identified by both spellbook and button identity.

#### Scenario: All supported spellbooks are available
- **WHEN** the game world starts with the seeded teleport definitions
- **THEN** each supported ordinary teleport appears in its matching spellbook with its existing destination, scatter distance, level, XP, and rune costs

#### Scenario: Button identities overlap between spellbooks
- **WHEN** two spellbooks contain definitions with the same button identity
- **THEN** each definition remains independently available under its own spellbook

### Requirement: Configured teleport definitions are validated before gameplay
The system SHALL expose the valid teleport definitions present in the database, reject malformed persisted rows during startup catalog loading, and omit teleport click handlers that conflict with existing spell handlers when composing a spellbook.

#### Scenario: Definition values are malformed
- **WHEN** a supported definition has invalid coordinates, negative or invalid casting values, or mismatched rune and count lists
- **THEN** startup catalog loading fails with the offending spellbook and button identity

#### Scenario: A teleport definition is absent
- **WHEN** a spellbook/button definition is not present in the database
- **THEN** that teleport is not exposed, and the catalog does not fail because other definitions remain configured

#### Scenario: A persisted definition conflicts with a book-owned spell
- **WHEN** a spellbook is composed with a teleport definition whose button already has another click handler, such as Lunar button 37 owned by Vengeance or Standard button 33 owned by Bones to Bananas
- **THEN** the existing spell handler remains registered and the conflicting teleport handler is omitted before the widget can dispatch clicks

#### Scenario: A persisted definition uses an undispatched spellbook
- **WHEN** the database contains a Dungeoneering teleport row
- **THEN** catalog loading fails and reports the unsupported spellbook rather than silently dropping the definition

### Requirement: Teleport execution preserves existing gameplay behavior
The system SHALL retain existing ordinary teleport requirement checks, rune consumption, destination selection, restrictions, interruption handling, movement, animation, and XP behavior, and SHALL keep special and home teleports outside the ordinary spellbook definitions.

#### Scenario: Ordinary teleport is cast
- **WHEN** a character meets the persisted level and rune requirements and teleport restrictions allow the cast
- **THEN** the character receives the same destination behavior, rune cost, and Magic XP as before

#### Scenario: Special or home teleport behavior is used
- **WHEN** a character invokes a home, item, or other special teleport
- **THEN** its existing C# behavior remains independent of the ordinary spellbook catalog
