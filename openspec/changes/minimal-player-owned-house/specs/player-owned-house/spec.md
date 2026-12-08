## Purpose

Let a character own a private house, build the first Parlour and chair, and recover the same layout after signing out or restarting.

## ADDED Requirements

### Requirement: A house has one owner and one supported entry portal

The system SHALL allow a character to buy one house for 1,000 coins and enter it through the supported revision-742 portal. Each active house SHALL be accessible only to its owner.

#### Scenario: An owner buys and enters a house

- **GIVEN** a level-1 character without a house can pay the house purchase price
- **WHEN** the character confirms the purchase and uses the supported portal
- **THEN** the house is created once, the price is charged once, and the character enters their own private instance

#### Scenario: A second character tries to enter or edit the owner's house

- **WHEN** a different character attempts to enter or interact with the owner's house, including using another house's coordinates or object ID
- **THEN** that character cannot enter, view, or change the owner's house

#### Scenario: A purchase cannot be paid or is repeated

- **WHEN** a character tries to buy a house with insufficient funds or after already buying it
- **THEN** no house is created and no additional coins are taken

### Requirement: The owner can build one fixed Parlour

The system SHALL allow the owner in building mode to build one Parlour in the supported ground-floor slot for 1,000 coins at Construction level 1 or higher.

#### Scenario: The owner builds the Parlour

- **GIVEN** the owner has the required level and coins and the supported slot is empty
- **WHEN** the owner confirms the build in building mode
- **THEN** the room is placed and exactly 1,000 coins are taken

#### Scenario: A room change is unsupported or ineligible

- **WHEN** a player attempts to replace the Parlour, build another room, edit an unsupported slot, or build outside building mode or without the required level or coins
- **THEN** the layout and coin balance stay unchanged

### Requirement: The owner can build or remove one crude wooden chair

The system SHALL allow the owner in building mode to build a crude wooden chair in the supported Parlour hotspot at Construction level 1 or higher with a hammer and saw. A successful build SHALL consume two ordinary planks and two nails and award 66 base Construction XP.

#### Scenario: The owner builds the chair

- **GIVEN** the supported hotspot is empty and the owner meets the tool, level, and material requirements
- **WHEN** the owner confirms the build in building mode
- **THEN** the chair replaces the hotspot, exactly two planks and two nails are taken, and the owner earns 66 base Construction XP once

#### Scenario: A build is rejected or repeated

- **WHEN** the build is attempted with missing tools or materials, without the required level, at an unsupported hotspot, outside building mode, or on an occupied hotspot
- **THEN** the furniture, inventory, and XP stay unchanged

#### Scenario: The owner removes the chair

- **GIVEN** the supported chair is present
- **WHEN** the owner confirms removal in building mode
- **THEN** the supported hotspot becomes available again without a material refund or XP award

### Requirement: Housing changes and their costs survive restart together

The system SHALL persist the purchased house, its layout, and each completed change together with the corresponding inventory and XP. Repeating an action or recovering an interrupted save SHALL preserve a coherent result and SHALL NOT duplicate its charge or reward.

#### Scenario: A furnished house is reloaded

- **GIVEN** the owner completed the purchase, Parlour build, and chair build
- **WHEN** the owner signs out, the world restarts, and the owner reenters the house
- **THEN** one Parlour and one chair are present and the coin, material, and XP changes each occurred once

#### Scenario: A removal survives restart

- **GIVEN** the owner completed removal of the chair
- **WHEN** the owner signs in after a restart and reenters the house in building mode
- **THEN** the same hotspot is empty and the previous charges and XP did not change

#### Scenario: A save fails or is retried

- **WHEN** a house mutation is interrupted during persistence or its save is delivered more than once
- **THEN** recovery shows either the entire previous state or the entire committed state
- **AND** a completed action is never charged or rewarded again by replay

### Requirement: Leaving a house returns the owner to the overworld

The system SHALL return an exiting owner to a verified safe tile by the supported portal. An owner who signs out or loses their instance SHALL resume outside it. Cleanup SHALL remove temporary instance and scene state without altering the durable layout.

#### Scenario: The owner exits or reconnects after instance loss

- **WHEN** an owner uses the house exit or next signs in after disconnecting inside the house
- **THEN** the owner is in the overworld at the safe return tile and may reenter through the portal

#### Scenario: The instance is cleaned up and reused

- **WHEN** an emptied house instance is removed and its runtime dimension is reused
- **THEN** stale objects or requests from the retired instance do not appear in or affect the new instance
