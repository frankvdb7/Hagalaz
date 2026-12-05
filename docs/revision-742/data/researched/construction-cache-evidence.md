# Construction coverage from the pinned 742 cache

## Reproduce the fixture checks

Use `tests/fixtures/cache742/cache.zip` from the companion Hagalaz.GameClient checkout at `2d6d995`. Its SHA-256 is `2674f30b06bb7831fd51711b769e62208ae8236bde399f3fee1346ef03c891b1`. Extract it locally and set `HAGALAZ_CONSTRUCTION_CACHE_742` to the directory containing `main_file_cache.dat2`. The tests use the project cache readers and write the menu and hotspot evidence to the test output.

```powershell
dotnet test Hagalaz.Services.Cache.Tests/Hagalaz.Services.Cache.Tests.csproj `
  --filter 'FullyQualifiedName~ConstructionCacheEvidenceTests' `
  --logger 'console;verbosity=detailed'
```

## Rooms and floor variants

Widget `402` contains **23** room choices. The historical table grouped Corridor, Junction, and Stairs under a single Dungeon entry. The separate Dungeon Pit is already in both counts. Both trophy halls have two cache template variants with distinct stair hotspots and each has one room menu entry. The two hall variants bring the number of base-style template families to **25**. [Historical room table](https://wiki.darkan.org/Construction#Rooms)

The table gives base-style source chunks on cache plane `0`, using absolute 8-tile chunk coordinates. The last column identifies representative anchors or doors for locating each template. It does not specify the runtime plot coordinates or the legal player-facing floors. The cache uses source planes and parallel regions for template variants. Validate destination orientation and vertical connection with the live scene test.

| Room menu choice | Level | Coins | Source chunk(s) | Distinguishing evidence |
| --- | ---: | ---: | --- | --- |
| Parlour | 1 | 1,000 | `232,639` | Three chair hotspots `15410`–`15412`, rug `15413`–`15415`, bookcase `15416`, fireplace `15418`, curtains `15419` |
| Garden | 1 | 1,000 | `232,633` | Centrepiece `15361` |
| Kitchen | 5 | 5,000 | `234,639` | Stove `15398` |
| Dining room | 10 | 5,000 | `236,639` | Table `15298`, fireplace `15301` |
| Workshop | 15 | 10,000 | `232,637` | Workbench `15439` |
| Bedroom | 20 | 10,000 | `238,639` | Bed `15260`, fireplace `15267` |
| Hall, skill trophies | 25 | 15,000 | `233,638`; `235,638` | Stair variants `15380` and `15381` |
| Games room | 30 | 25,000 | `237,636` | Game space `15342` |
| Combat room | 32 | 25,000 | `235,636` | Combat ring anchors `15277`–`15297` |
| Hall, quest trophies | 35 | 25,000 | `237,638`; `239,638` | Stair variants `15390` and `15391` |
| Menagerie | 37 | 30,000 | `239,634` | Habitat and pet spaces `44907`–`44911` |
| Study | 40 | 50,000 | `236,637` | Lectern `15420` |
| Costume room | 42 | 50,000 | `238,633` | Storage spaces `18810`–`18815` |
| Chapel | 45 | 50,000 | `234,637` | Altar `15270` |
| Portal chamber | 50 | 100,000 | `233,636` | Three portal spaces `15406`–`15408` |
| Formal garden | 55 | 75,000 | `234,633` | Centrepiece `15368` |
| Throne room | 60 | 150,000 | `238,637` | Throne `15426` and trapdoor `15438` |
| Oubliette | 65 | 150,000 | `238,635` | Ladder `15356` |
| Dungeon corridor | 70 | 7,500 | `236,635` | Four door placements forming two doorways |
| Dungeon junction | 70 | 7,500 | `232,635` | Eight door placements forming four doorways |
| Dungeon stairs | 70 | 7,500 | `234,635` | Stair anchor `15380` in the dungeon template |
| Dungeon pit | 70 | 10,000 | `237,634` | Guardian `36676` and trap `36692` |
| Treasure room | 75 | 250,000 | `239,636` | Treasure space `15256` |

## Ground-floor room placement

The GameWorld catalog joins the seeded room prices and levels to the 17 ground-floor templates from Garden and Parlour through Throne Room. It checks both wall halves at each edge, using the same rotation convention as the dynamic map builder. A proposed rotation is offered when the selected edge and its facing edge form a doorway. Room removal keeps the entrance and requires every remaining room to be reachable from it. The ground-floor plot is centred on the existing entrance, using the verified Construction size and room-count limits.

The pinned fixture checks a kitchen rotated three quarter turns north of the Garden. The automated build and removal path also checks the level gate, a stale build offer, and removal from a chain of connected rooms. Upper and basement transitions still require verified stair placement and client traversal. The six remaining room definitions are seeded for that work.

For vertical traversal, the guide preview model uniquely matches a climb-up object for oak (`13497`) and marble (`13501`) and combined climb-up and climb-down objects for the two spirals (`13503`, `13505`). The teak preview matches four objects with climb-up options, including `13499`. A model match alone does not identify which placed object and arrival tile to use at the other end of the stairs. The period guide describes paired room orientation and the allowed rooms above and below. [September 2012 staircase guide](https://wiki.darkan.org/index.php?title=Oak_staircase&oldid=36524) · [Skill Hall floor rules](https://wiki.darkan.org/Skill_Hall#Stairs/Rugs)

## Hotspot occurrences and menu bindings

- Landscape region `7503` contains 2,953 placements with a Build object option across four cache planes. Region `7759` contains 2,216 across three cache planes. The base plane of `7503` contains 744 such placements in the 25 template families. The 5,169 placement signatures are distinct within their regions and all declared model references resolve. Repeated identifiers include door halves, rug tiles, and combat ring tiles. These are source occurrences that can contribute to one logical hotspot or structure.
- Room widget `402` pairs 23 option entries in components `93`–`115` with level and price labels and runs `2686` on open for component `117`.
- Furniture widget `397` binds `6315` at component `0` and `4260`, `4261`, and `4262` at components `1`, `25`, and `27`. Script `6315` supplies 16 category labels and representative item IDs. Widget `398` binds the housing building-mode display to `2680` at component `15`.
- CS2 `3` contains Construction level-up labels and item references. These identify candidates such as flatpack products, with asset identity checked against the object and item providers. Recipes still need verification of ingredients, per-option effects, experience, unlocks, and rules supplied by the server. Another live check must establish which adjacent source pieces form a single build choice and how the menu is populated.

## Recipe and workshop evidence

The 16 category calls in `6315` pass preview item IDs to `6316`. The fixture checks that each preview has a model and records its category and item ID in the test output. The previews establish categories and candidate outputs. Ingredient quantities and XP require a different source.

CS2 `3` directly identifies all five workbench tiers and their flatpack level caps. The same script gives the Love Story requirement in its Dungeon Pit unlock message. It also distinguishes a workbench's build level from the level of flatpacks it can produce.

| Workbench | Build level | Preview item | Placed object | Flatpack level ceiling |
| --- | ---: | ---: | ---: | --- |
| Wooden | 17 | `8375` | `13704` | 20 |
| Oak | 32 | `8376` | `13705` | 40 |
| Steel-framed | 46 | `8377` | `13706` | 60 |
| Vice | 62 | `8378` | `13707` | 80 |
| Lathe | 77 | `8379` | `13708` | Any |

The same level-up data reports plot sizes of 3×3 through 7×7 at levels 1, 15, 30, 45, and 60. The room limit starts at 20 and increases by one at levels 38, 44, 50, 56, 62, 68, 74, 80, 86, 92, 96, and 99, reaching 32 rooms.

The probe compares each preview's inventory model with object definitions carrying a Remove option. Of 385 guide entries in the furniture and general unlock section, 220 produce one matching object, 84 produce several, and 81 produce none. The Parlour's seven chair previews, item IDs `8309`–`8315`, match object IDs `13581`–`13587` individually at levels 1, 8, 14, 19, 26, 35, and 50. The three steel workbench previews share the base model. The placed definitions in the contiguous workbench series add the vice model on `13707` and both the vice and lathe models on `13708`. The latter shares its models and options with `52801`. Hagalaz uses `13708` to complete the `13704` through `13708` series. Only the steel frame and vice definitions expose the fourth-click Upgrade option. Installing a bench replaces the main Workshop marker `15439` and hides the companion marker `15440`.

The Construction seeder loads all 23 room prices and levels, all seven Parlour chairs, and all five Workshop bench recipes. Work-at makes one eligible flatpack per confirmation using the same materials and XP as building directly. Installation consumes the product on an empty compatible hotspot in building mode and grants no XP. The broader catalog still needs a crosswalk from choices to placed objects, including upgrades with multiple scene pieces, alternate materials, and requirements and effects specific to the target revision. [June 2012 Parlour recipe table](https://wiki.darkan.org/index.php?title=Parlour&oldid=34140#Chairs) | [August 2012 Workshop recipe table](https://wiki.darkan.org/index.php?title=Workshop&oldid=34207) | [Flatpack rules](https://runescape.wiki/w/Hotspot)

## Kitchen recipe coverage

The ground-floor Kitchen has build bindings for stove `15398`, basket `15402`, larder `15403`, and table `15405`. The pinned guide and placed-object checks cover seven stoves, three baskets, three larders, and three tables. The firepit and wooden table use the named placed objects `13528` and `13577` because their preview models do not identify a unique build target. Stoves use the existing Cooking item interaction.

The preview item stays in the Construction menu. Workbench production creates the unnoted inventory flatpack, and placement looks up that inventory ID. The Kitchen table previews `8246` through `8248` yield `8528`, `8530`, and `8532`. The Parlour chair previews `8309` through `8315` yield the even IDs from `8496` through `8508`. The pinned cache checks each unnoted item against its adjacent note and its corresponding preview.

Recipes follow the October 2012 Kitchen table, including 228 XP for the wooden larder, 750 XP for the teak larder, and 87 XP for the wooden table. Where linked item descriptions disagree, Hagalaz uses the room table values. Kitchen builds use the established hammer and saw requirement. [Kitchen recipe table](https://wiki.darkan.org/index.php?title=Kitchen&oldid=34855) | [Teak larder reference](https://wiki.darkan.org/Teak_larder) | [Wood kitchen table reference](https://wiki.darkan.org/Wood_kitchen_table)

The other three Kitchen groups are shelves, sink, and barrel. Shelf marker `15399` is the utensil shelf, and the two `15400` markers are dish shelves. One recipe installs all three pieces and persists one layout entry. The paired placed definitions are `13545` through `13551` and `13552` through `13558` in recipe order. A paired definition contains the corresponding guide preview model for all seven tiers. For the sink tiers Hagalaz uses `13559`, `13561`, and `13563`. The pinned cache also has alternate sink definitions with the same base model. Players can use a vial, bowl, bucket, or jug on a built sink to fill it.

Barrel guides `8239` through `8244` use placed objects `13568` through `13573` and unnoted flatpacks `8516` through `8526` (even IDs). The Chef's delight barrel uses its named placed object because its preview model differs. Barrel building and production enforce the Cooking requirements in the October 2012 Kitchen table, including level 1 for beer and 54 for Chef's delight. [Kitchen recipe table](https://wiki.darkan.org/index.php?title=Kitchen&oldid=34855) | [Shelf placement reference](https://runescape.fandom.com/wiki/Wooden_shelves_1)

All seven shelf tiers and three larder tiers supply items through their Search option. Sinks also fill house kettles. A house beer glass fills from an installed barrel and drinking returns that glass. Tea utensils, tea leaves, house glasses, and draughts are limited to the visit. Standard cooking ingredients and utensils retain their normal item IDs. Draught effects follow the October 2012 Kitchen table. Cat behavior and setting items on tables remain open. [Kitchen supplies and drink effects](https://wiki.darkan.org/index.php?title=Kitchen&oldid=34855) | [Barrel use rules](https://wiki.darkan.org/Chef%27s_delight_%28barrel%29)

## House tea

House tea uses the pinned kettle, pot, and cup item states. Brewing at level 20 Cooking awards 52 Cooking XP once per four-serving pot. The cup determines the temporary +1, +2, or +3 Construction boost. Milk changes the drink variant and returns an empty bucket. Plot and room-count limits use the base Construction level. Hagalaz heats the kettle in the inventory over three game ticks and checks that the owner is in range of an installed stove that supports a kettle at the start and end. The kettle and brewed items use the existing house-visit cleanup and snapshot exclusions. [Tea preparation and effects](https://wiki.darkan.org/Cup_of_tea_%28Player-owned_house%29) | [Construction level and plot limits](https://wiki.darkan.org/Construction)

## Dining Room recipe coverage

The Dining Room supports seven tables, seven bench tiers, three fireplaces, three curtain sets, and three bell pulls. The table marker is 15298. Seating markers 15299 and 15300 each place a separate row of four matching seats. The six curtain markers belong to one furnishing. Each bench row and curtain set persists as a single layout entry, including in rotated rooms.

Dining tables use guide previews 8115 to 8121 and placed objects 13293 to 13299. Dining benches use previews 8108 to 8114 and placed objects 13300 to 13306. Their tradeable inventory flatpacks use the even IDs from 8548 to 8574. The opulent table and the stone and marble fireplace previews have different models from their named, removable placed definitions. Recipe values follow the September 2012 Dining Room table, including four fixed ingredients for the opulent table. Fixed ingredients are stored in recipe rows. The housing migration creates the final catalog and character house tables together. The workbench groups products once the ten-product widget limit is exceeded.

All seven placed bench definitions expose `Sit-on` on their first action. Render set 1489 uses seated animation 11678 in revision 742. The construction script seats the player on the clicked tile facing the table and clears the pose on movement, interruption, or logout.

The three unlit fireplace objects 13609, 13611, and 13613 expose `Light` and pair with animated objects 13610, 13612, and 13614. Lighting requires a tinderbox and spends one regular log for 80 Firemaking XP. The lit model lasts 50 ticks, matching Hagalaz's regular-log fire duration, and the saved furnishing reopens unlit. [September 2012 Dining Room recipes](https://wiki.darkan.org/index.php?title=Dining_Room&oldid=34192) [Regular logs](https://wiki.darkan.org/Normal_logs)

Wall decorations require heraldry configuration. Table service remains open. Bell pulls can be built, with servant behavior outside this change.

## Parlour rugs, bookcases, and curtains

The rug has four corner, eight edge, and four centre placements. Preview items 8316 through 8318 use the corner models. Each tier uses consecutive placed objects in corner, edge, centre order (13588–13590, 13591–13593, and 13594–13596). The room keeps the marker's rotation and saves the whole rug as one furnishing.

Bookcase previews 8319 through 8321 match placed objects 13597 through 13599. Their unnoted flatpacks are 8510, 8512, and 8514. The two Parlour markers are part of one furnishing, as are the eight curtain markers. Construction and flatpack installation are supported. The bookcase's Search option still needs the unlock rules and catalogue for books. [Parlour recipes](https://wiki.darkan.org/Parlour) [Bookcase behavior](https://wiki.darkan.org/Bookcase)
