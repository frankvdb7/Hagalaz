# player-owned-house Specification

## Purpose

Let a character own a private house, build the first Parlour and chair, and recover the same layout after signing out or restarting.

## Requirements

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

### Requirement: The owner can build and remove rooms

The system SHALL allow an owner in building mode to build eligible rooms on empty connected plot tiles. It SHALL enforce the level, coin cost, floor, supported orientation, access, and house size rules of the selected room and plot. The owner SHALL be able to remove a room while preserving required access and structural support.

#### Scenario: The owner builds the Parlour

- **GIVEN** the owner has the required level and coins and a supported slot is empty
- **WHEN** the owner confirms building a Parlour in building mode
- **THEN** the Parlour is placed and exactly 1,000 coins are taken

#### Scenario: A room change is unsupported or ineligible

- **WHEN** a player attempts to edit an unsupported slot, or build outside building mode or without the required level or coins
- **THEN** the layout and coin balance stay unchanged

#### Scenario: An owner places a room

- **GIVEN** the owner has the required coins and Construction level and has selected a legal room tile and orientation
- **WHEN** the owner confirms the build in building mode
- **THEN** the room appears with the selected orientation and the exact coin cost is charged once
- **AND** a Parlour remains available at level 1 for 1,000 coins

#### Scenario: A room build is invalid or cancelled

- **WHEN** a player cancels a room selection or attempts a build without ownership or building mode, in an occupied or unsupported tile, with an invalid doorway or orientation, past the house limit, or without the required level or coins
- **THEN** the layout and coin balance stay unchanged

#### Scenario: A removal would leave unusable rooms

- **WHEN** removing a room would remove the last usable entrance or leave surviving rooms unsupported or unreachable
- **THEN** the removal is rejected and the layout stays unchanged

### Requirement: The owner can build upgrade and remove furnishings

The system SHALL offer every catalog-supported furnishing for the selected hotspot. In building mode an owner SHALL be able to build, upgrade, and remove furnishings according to each option's requirements. A successful build or upgrade SHALL consume the applicable ingredients and award the applicable Construction XP once.

#### Scenario: The owner builds the chair

- **GIVEN** the supported Parlour chair hotspot is empty and the owner meets the tool, level, and material requirements
- **WHEN** the owner confirms building a crude wooden chair in building mode
- **THEN** the chair replaces the hotspot, exactly two planks and two nails are taken, and the owner earns 66 base Construction XP once

#### Scenario: A build is rejected or repeated

- **WHEN** a build is attempted with missing tools or materials, without the required level, at an unsupported hotspot, outside building mode, or on an occupied hotspot
- **THEN** the furniture, inventory, and XP stay unchanged

#### Scenario: The owner removes the chair

- **GIVEN** a built chair is present
- **WHEN** the owner confirms removal in building mode
- **THEN** the supported hotspot becomes available again without a material refund or XP award

#### Scenario: The owner builds a furnishing from a choice of recipes

- **GIVEN** the owner has selected an eligible empty hotspot and meets the chosen recipe's material, level, tool, and prerequisite requirements
- **WHEN** the owner confirms the chosen build in building mode
- **THEN** the chosen furnishing replaces the indicated hotspot and its materials and XP apply once
- **AND** the crude wooden chair remains available at level 1 with a hammer and saw, two ordinary planks, two eligible nails, and 66 base XP

#### Scenario: A build or upgrade is invalid or repeated

- **WHEN** a player confirms a stale selection, an unsupported furnishing, an upgrade without its predecessor, an occupied hotspot, or an action without the required materials, tools, level, ownership or building mode
- **THEN** no additional layout, inventory, or XP change occurs

#### Scenario: The owner removes a furnishing

- **GIVEN** a removable furnishing is present
- **WHEN** the owner confirms its removal in building mode
- **THEN** the original hotspot becomes available again without a material refund or XP award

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

### Requirement: Construction exposes the complete supported build catalog

The system SHALL expose each revision-742 house room variant, its applicable hotspot options, and each eligible flatpack with its verified requirements and resultant buildable. Distinct hotspots with the same appearance SHALL retain their independent placement state.

#### Scenario: A player opens a room or hotspot build menu

- **WHEN** the owner opens a build menu in a valid location
- **THEN** its choices correspond to the applicable catalog entries and show the relevant requirements
- **AND** building in one hotspot leaves other placements of that hotspot type intact

### Requirement: Owners can produce and install eligible flatpacks

The system SHALL allow a player to produce catalog-supported flatpacks using an appropriate workbench, subject to recipe skill, ingredients, tool, and inventory requirements. The system SHALL allow the owner to place a compatible flatpack at an eligible house hotspot under its placement rules.

#### Scenario: A workbench produces a flatpack and the owner places it

- **GIVEN** the player meets the recipe and workbench requirements and the output fits in inventory
- **WHEN** the player makes the flatpack and subsequently installs it at a compatible empty hotspot
- **THEN** production consumes the recipe materials once, awards production XP once, and creates the flatpack item
- **AND** installation consumes that item once and places the specified furnishing with its applicable installation reward

#### Scenario: A bench or hotspot is ineligible

- **WHEN** the bench tier is too low, the output cannot fit, or a flatpack is used on an incompatible or occupied hotspot
- **THEN** the affected action consumes no items and awards no XP

### Requirement: Built features retain their usable configuration

The system SHALL expose the applicable interactions for built features and restore each feature and its persistent configuration when the house is reopened. Vertical connections SHALL link the intended reachable floors.

#### Scenario: An owner reopens a configured house after restart

- **GIVEN** the owner has built and configured a functional feature and has built a supported vertical connection
- **WHEN** the owner logs in after a restart and enters a fresh house instance
- **THEN** the configured feature performs its verified interaction and the vertical connection reaches the correct floor
- **AND** unaffected rooms and furnishings are restored in their original positions and orientations

#### Scenario: An existing house opens after the catalog expansion

- **GIVEN** a house saved before the expanded layout was introduced
- **WHEN** the owner signs in and enters it after the update
- **THEN** the same rooms, chair state, and safe return location are available
