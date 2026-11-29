# Smithing Definitions Specification

## Purpose

Smithing definitions provide the authoritative, persisted catalogue for smelting bars and forging products while preserving the recipes and menu layout already supported by the game.

## Requirements

### Requirement: Existing Smithing recipes are represented faithfully
The Smithing catalogue MUST represent every currently supported bar, its smelting inputs and rewards, its forging experience, and each forging product's level, output quantity, and required bar count. Forging option order and empty slots MUST be preserved.

#### Scenario: Load existing smelting and forging definitions
- **WHEN** the Smithing catalogue is loaded
- **THEN** bronze, iron, steel, and every other existing bar retain their current smelting and forging values

#### Scenario: Preserve forging menu positions
- **WHEN** a bar has empty or incomplete forging options
- **THEN** its option positions remain the same as the current Smithing menu

### Requirement: Smithing behavior uses the persisted definitions
Smithing interactions MUST resolve bars and ore resources against the Smithing definition catalogue while preserving existing furnace, anvil, inventory, task, dialogue, UI, and validation behavior.

#### Scenario: Open forging options for a supported bar
- **WHEN** a player uses a supported bar at an anvil
- **THEN** the existing forging menu displays that bar's defined products in their existing positions

#### Scenario: Offer bars for available ores
- **WHEN** a player interacts with a furnace
- **THEN** the existing smelting flow offers the bars associated with the player's available ores

#### Scenario: Resolve an ore item script
- **WHEN** item scripts are registered at game-world startup
- **THEN** each ore used by a Smithing definition receives the existing raw-ore interaction script
