# Full house Construction design

## Context

The baseline `minimal-player-owned-house` change owns purchase, entry, the first two room mappings, receipt-backed building, and private dimension cleanup. Its four-value layout and two typed catalog entries are enough for the first visit. A general plot needs to identify independent room tiles, room orientations, multiple occurrences of the same hotspot, and the settings of functional furnishings.

## Goals and non-goals

Keep the Characters save transaction and the GameWorld instance lifecycle as the only owners of durable and runtime state respectively. Keep the content catalog read-only during ordinary play. Use project-owned assets and room templates with the installed client and cache compatibility boundary. The housing service does not become a general map editor, a second skill engine, or a replacement for existing teleport, storage, and other feature services.

## Decisions

### Build a versioned catalog with an explicit coverage ledger

Identify each room and floor variant, each eligible hotspot occurrence in its room template, and each recipe and product. Validate client-visible identifiers, shapes, object options, and rotations against the pinned 742 fixture. Verify level, coin cost, required quantities and tools, experience, unlocks, and effects against period-specific evidence or record an explicit Hagalaz tuning decision. Use the existing revision research as leads. Its 21 named room entries and stated total of 23 need reconciliation, including whether the hall floor variants account for the difference. [Construction room reference](https://wiki.darkan.org/Construction#Rooms) · [Workshop and flatpack reference](https://wiki.darkan.org/Flatpack)

Seed the catalog through the existing `IGameWorldSeeder` coordinator, following `ThievingDefinitionSeeder` for repeatable writes and database verification. Schema changes belong in EF migrations. Give room variants, hotspot occurrences, and recipes stable keys. Model ingredient rows and alternative ingredient groups distinctly so mixed eligible nails and fixed co-ingredients are handled consistently. Keep the item and object detail owned by the cache. Validate duplicate keys, asset references, incomplete recipes, and dangling relationships before offering entries. Attribute every supported entry to the coverage ledger and track unresolved entries with the specific evidence needed. Hand-maintained switch cases and one SQL insertion per release make it difficult to establish catalog coverage or safely correct individual definitions.

### Store a layout in the dedicated Characters record

Evolve `characters_houses` to store a versioned layout document typed in the snapshot contract. Save room placements keyed by plot coordinates and floor with orientation, furnishings keyed by room placement and hotspot occurrence, and durable configuration required by built features. Keep the entrance identity explicit. Runtime dimensions, scene handles, and construction offers are GameWorld state. Only Characters writes and reads the layout with its existing revision and consistent-read transaction. A document fits whole-layout hydration and save, so separate per-object persistence or a second queue would add coordination to every build.

Read each baseline housing layout as its equivalent typed room set and chair state. Upgrade the dedicated row on the first typed save so the schema can be applied before the services are replaced. Preserve the existing fingerprint and omission behavior for previously queued snapshots. A compact-layout snapshot can still write a compact row, and cannot overwrite a plot after its first typed save. Hydration exposes the compact field only for rows that can still accept it. Use the normal maintenance drain and deploy Characters before GameWorld. Any rollback after expanded layouts exist requires restoring application and data to a mutually compatible version.

### Validate, commit, and project through the existing services

GameWorld supplies the eligible scene targets and room choices. It validates the session, exact target, orientation, connectivity, and layout revision on confirmation. `Hagalaz.Game.Scripts` owns Construction's menus and skill rules, including plot size and room-count limits, purchase price, recipe requirements, costs, and XP. The GameWorld host loads that skill service through the same plugin registration as other scripted skills. Use `MapRegionService` for template and collision changes. A hotspot ID used outside the active house scene retains its normal behavior.

The scripted skill uses the existing inventory transaction for debits and outputs and the standard skill path for XP. GameWorld supplies the validated layout change, which is staged synchronously on the game scheduler after payment succeeds and before the snapshot is captured. Validate the entire transformation and reserve output capacity before debiting. Keep one pending housing action per owner and the existing revisioned snapshot path as the retry owner. Only a covering receipt publishes the change into the canonical instance. Stale callbacks and retired dimensions cannot publish. Reentering rebuilds the scene from the committed layout, and exiting or signing out resolves the safe overworld tile.

### Reuse existing gameplay services for built features

Use the existing item production UI or compatible Hagalaz dialogue for recipe selection. Attach each functional buildable to the owning gameplay service where it already exists and route vertical movement through the house layout. Workshop creation and flatpack installation are separate operations over the same recipe keys, with their own eligibility and applicable rewards. Track functionality gaps per catalog entry instead of presenting unusable products as complete.

## Risks and verification

- Asset IDs can repeat or be present in several revisions. Compare the pinned client and cache against the coverage ledger and test same-ID hotspots in different placements and on different floors.
- Clearing one template can affect adjacent collision. Verify rotated doorways, walls between rooms, room removal with occupants or upper-floor dependencies, and rematerialization after cleanup.
- Build menus can outlive their targets and saves can be retried after logout. Exercise stale confirmation, duplicate delivery, commit failure, legacy snapshot replay, and a live restart using the existing Characters and GameWorld paths.
- Preserve the baseline change as an independently verifiable milestone. Apply database and Characters changes ahead of an expanded GameWorld, and archive this follow-up only after the baseline `player-owned-house` requirements have been synced and replaced by this delta.
