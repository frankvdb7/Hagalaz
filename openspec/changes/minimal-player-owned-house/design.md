## Context

`MapRegionService` owns dimensions, template loading, canonical regions, dynamic population, and collision. `WriteBlocksByIndex` rebuilds mapped chunks. The current `CreateDynamicRegion` copies a whole source region, including unrelated templates. `MapRegionBackgroundService` owns region eviction and empty-dimension removal.

`CharacterDehydrationWorkerService` and `CharacterLogoutService` capture revisioned character snapshots on the game scheduler. `UpdateCharacterRequestConsumer` persists profile, items, and statistics in one Characters transaction and acknowledges it through the outbox. `HydrationMethods` currently saves the live tile and restores it in dimension 0. A house needs to supply an overworld return location before that snapshot is captured.

## Decisions

### One production entry path

Use the verified Rimmington portal in dimension 0. Scope the handler to the exact placement because the object definition can be reused elsewhere. A Hagalaz confirmation dialogue at that portal offers the first purchase for 1,000 coins, then normal entry or building-mode entry. The issue also calls for a separately purchased Parlour, so buying the house creates the garden entrance and an empty Parlour slot. These are Hagalaz slice choices. The historical sources give conflicting starter cities and describe a prebuilt Parlour. [Historical house account](https://wiki.darkan.org/Player-owned_house), [historical portal account](https://wiki.darkan.org/POH_portal).

Use the existing game-object option routing and confirmation dialogues. Recheck the session and selected placement at confirmation time. Entry selects the building mode for that visit. The House Options widget and settings callbacks identify related 742 resources. Use existing Hagalaz dialogue components to enter building mode and confirm the supported actions.

### Characters owns the housing table

Store one row per homeowner in `characters_houses`, keyed by character ID. A typed layout records the garden, empty Parlour, or furnished Parlour. Characters reads it inside the same consistent-read transaction as the character snapshot and writes it through the same unit of work as inventory, XP, and the acknowledgement. An absent row means unowned. GameWorld hydrates a typed layout on the character and builds the scene when the owner next enters. Keep the active dimension, instance identity, region references, and visit mode in GameWorld only.

The GameWorld housing owner validates the actor, active instance, mode, action, target identity, and occupancy. The Construction skill in `Hagalaz.Game.Scripts` validates requirements and stages item debits in `ItemContainerTransaction`. Apply the accepted layout and Construction XP on the same game-scheduler turn as the item commit so snapshot capture cannot interleave. Handle post-commit publication failures as committed in-memory mutations so they cannot trigger a second debit. Use `CharacterStatistics.AddExperience` with 66 base XP and the configured skill rate. At launch the tool check uses inventory hammer and saw. The current tool-belt widget has no backing gameplay inventory.

Keep one outstanding mutation per character until the revisioned snapshot path confirms the affected state. Use its capture, outbox, acknowledgement, and retry path. A periodic or logout capture that includes the pending mutation can satisfy the same confirmation. Publish the scene update and report completion after the matching state is confirmed. Snapshots carrying housing state include it in their fingerprint. Older messages that omit housing keep their original fingerprints and leave the housing row intact. The worker and logout path retain responsibility for persistence and retries.

### The map service owns instance creation, edits, and cleanup

GameWorld allocates a private dimension and prepares the verified garden and, when owned, Parlour mappings before entry. Extend the existing dynamic population path to accept the small set of explicit `MapRegionPartMapping` values if needed. Reuse its template loading, readiness, and discard behavior. Apply only the fixed connected ground-floor layout. Keep the usable doorway path clear and expose only the supported room and chair actions. Use the existing region editing and game-object APIs to project the committed layout into the active scene. Rebuild removes obsolete collision and client objects through those APIs.

The housing owner holds the owner-to-instance association and authorizes edits by its current instance and target identity. Release the association on normal exit, failed entry, logout, and invalidation. Housekeeping checks ended visits each tick. Once no characters or viewports use the dimension and its regions can suspend, the map service detaches the exact dimension if no region load is pending. Detached regions use the existing destruction queue. Other private dimensions follow the normal idle interval. A reused ID cannot receive collision cleanup from that detached dimension. Delayed confirmations and callbacks check that the original instance and target are still current. Dehydrate the house's safe overworld return tile whenever a character is inside or awaiting exit from a house, including during periodic saves. A fresh login can then restore an ordinary dimension-0 location even if the previous process disappeared.

### EF owns the gameplay definitions and the cache owns client resources

Use the GameWorld definition repository and startup catalog pattern, as in `MagicTeleportCatalog`, to load the first room and furniture recipes as typed immutable read models. Migrate the definition tables and use the registered Construction seeder for levels, prices, materials, tools, and XP. Resolve portal, room source mapping, hotspot, product, and any widget or CS2 bindings from the verified revision-742 resources. Follow the relevant resource domain ownership in [#411](https://github.com/frankvdb7/Hagalaz/issues/411). Scripts consume the catalog, and cache definitions continue to supply models and object options.

## Revision-742 evidence

The local companion client checkout at `2d6d995` provided `tests/fixtures/cache742/cache.zip`. Its SHA-256 matched the checked-in sidecar, `2674f30b06bb7831fd51711b769e62208ae8236bde399f3fee1346ef03c891b1`. The entries below were decoded from a temporary extraction using the existing Hagalaz `IMapProvider`, `ITypeProvider<T>`, `ICacheAPI`, and `WidgetCallbackDecoder`.

| Resource | Observed in the fixture |
| --- | --- |
| Rimmington entry | Region `11826`, terrain archive `3192`, landscape archive `3193`. Object `15478` at `(2951, 3222, 0)`, shape `10`, rotation `1`, Enter option `1`, model `70542` present. |
| Source chunks | Region `7503`, archives `1071` and `1072`. Garden chunk `(232, 633)` contains centrepiece hotspot `15361` at `(1859, 5067, 0)`, shape `10`, rotation `1`. Parlour chunk `(232, 639)` contains the chair and door hotspots. Coordinates here are source tiles. |
| Interior exit | Object `13405` is an Enter/Lock/Remove portal, with model references `11242` and `11234` present. Placing it at the garden centrepiece is the proposed mapping. Verify exit and arrival geometry in the live test. |
| Selected chair slot | Object `15412` at `(1860, 5115, 0)`, relative tile `(4, 3)`, shape `10`, rotation `2`, Build option `5`, model `12660` present. The two other chair hotspots are outside the slice. |
| Chair product | World object `13581` and the named crude wooden chair item `8309` share model `12443`. The model is present and the object's Remove option is `5`. CS2 `3` includes the named chair and item `8309`. The item is evidence for the model match. The build produces a world object. |
| Cost and tools | Cache items `995` coins, `960` plank, `2347` hammer, `8794` saw. Nail definitions include `1539` and `4820` through `4824`. The historical level, quantities, and XP are documented in the [Parlour reference](https://wiki.darkan.org/Chair). |
| House Options surface | Widget `398` contains the building-mode controls. Component `15` binds CS2 `2680` on open and configuration change. Components `27` and `28` bind CS2 `2683` and `2684` on context-menu click. Preserve the observed identifiers when tracing client behavior. |

The pinned-cache GameWorld fixture verified overworld return tile `(2953, 3224, 0)`. It mapped the garden to destination chunk `(3, 3)` and the Parlour to `(4, 3)`, both on plane 0 and with rotation 0. Region-local tiles `(26, 27)` and `(27, 27)` are the garden arrival and exit anchor. The paired doorway spans `(31, 27–28)` and `(32, 27–28)`. The fixture walked the collision masks from the arrival through the opened doorway. The chair replaces the hotspot at `(36, 27)`. Removing the chair leaves the original static hotspot disabled until it is explicitly re-added through the region API.

The companion client's Java `ObjectDefinition.decode` confirmed Enter in slot 1 for both portals, Build in slot 5 for door hotspots `15313` and `15314` and chair hotspot `15412`, and Remove in slot 5 for chair `13581`. The client builds the same-plane context menu from these slots. The end-to-end live action and restart trace is part of the full-slice verification.

## Migration and rollback

Apply the normal EF migrations before enabling the script registrations. The housing migration creates the dedicated table. Deploy Characters before enabling housing on GameWorld. Keep the return-location handling safe for any session still in-house during a drain.
