# Construction coverage from the pinned 742 cache

## Source and verification method

The source is `tests/fixtures/cache742/cache.zip` from the companion Hagalaz.GameClient checkout at `2d6d995`. Its SHA-256 is `2674f30b06bb7831fd51711b769e62208ae8236bde399f3fee1346ef03c891b1`.

- Read widgets `397`, `398`, and `402` from cache index `3`. Inspect the room labels and prices and decode the widget open callbacks. In CS2 `6315`, find call opcode `3` with operand `6316`. The category label and preview item are six and five instructions before the call, respectively.
- Read landscape regions `7503` and `7759`. Join each placement to its object definition, keep the placements with a Build action in slots 1 through 5, and group by 8-tile chunk and source plane. Use the model reference table in cache index `7` to check model references.
- Read the Construction guide in CS2 `3`. In instructions 245 through 5599, use string pushes (opcode `145`) preceded by two integer pushes (opcode `606`). The first integer gives the level and the second gives the preview item ID. Compare each preview item's inventory model with the models on objects that have a Remove action. Check each flatpack's item definition and note link separately. Shared models can leave more than one candidate placement.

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

The pinned fixture checks a kitchen rotated three quarter turns north of the Garden. The automated build and removal path also checks the level gate, a stale build offer, and removal from a chain of connected rooms. The stair connections in trophy halls are described under Upper trophy halls and staircases.

The overworld entry object is `15478` at `(2951, 3222, 0)`, a complex ground decoration with rotation 1 and Enter as its first action. The return tile is `(2953, 3224, 0)`. House exit object `13405` also exposes Enter first. Door objects `15313` and `15314` and chair marker `15412` expose Build in the fifth slot. Placed chair `13581` exposes Remove in the same slot.

For vertical traversal, the guide preview model uniquely matches a climb-up object for oak (`13497`) and marble (`13501`) and combined climb-up and climb-down objects for the two spirals (`13503`, `13505`). The teak preview matches four objects with climb-up options, including `13499`. A model match alone does not identify which placed object and arrival tile to use at the other end of the stairs. The period guide describes paired room orientation and the allowed rooms above and below. [September 2012 staircase guide](https://wiki.darkan.org/index.php?title=Oak_staircase&oldid=36524) · [Skill Hall floor rules](https://wiki.darkan.org/Skill_Hall#Stairs/Rugs)

The Garden centrepiece marker `15361` serves two roles. Hagalaz replaces it with the permanent exit portal in the designated entrance room before registering furniture slots. In every other Garden it is the centrepiece build hotspot. The starter exit continues to anchor arrival and the house's connection rules. A built exit in either garden uses the existing route back to the overworld and can be removed in building mode.

## Garden planting

| Hotspot | Marker | Guide previews | Placed objects |
| --- | ---: | --- | --- |
| Big tree | 15362 | 8173–8179 | 13411–13417 |
| Tree | 15363 | 8173–8179 | 13418, 13419, 13420, 13421, 13423, 13422, 13424 |
| Big plant 1 | 15364 | 8186–8188 | 13425–13427 |
| Big plant 2 | 15365 | 8189–8191 | 13428–13430 |
| Small plant 1 | 15366 | 8180–8182 | 13431–13433 |
| Small plant 2 | 15367 | 8183–8185 | 13434–13436 |

The tree pairs share their model, 2×2 footprint, and Remove action. Hagalaz assigns the larger scaled object to the Big Tree marker. The tree tiers use one unnoted bag each, from the odd item IDs `8417` through `8429`. Their Construction levels are 5, 10, 15, 30, 45, 60, and 75, with 31, 44, 70, 100, 122, 141, and 223 XP respectively. Plant tiers use one bag, `8431`, `8433`, or `8435`, at levels 1, 6, or 12 for 31, 70, or 100 XP. [Garden recipes](https://wiki.darkan.org/index.php?title=Garden&oldid=34310)

Planting awards the listed XP in both Construction and Farming. Hagalaz spends one water charge using the same can states as patch watering, with the last charge returning `5331`. The magic watering can `18682` can plant without using a charge. Planting consumes its bag and water in the existing furnishing transaction. [Garden planting requirements](https://wiki.darkan.org/index.php?title=Garden&oldid=34310) [Magic watering can](https://runescape.wiki/w/Magic_watering_can)

## Formal Garden

| Hotspot | Marker | Pieces | Previews | Placed objects |
| --- | ---: | ---: | --- | --- |
| Big plant 1 | 15373 | 2 | 8213–8215 | 13443–13445 |
| Big plant 2 | 15374 | 2 | 8210–8212 | 13437–13439 |
| Small plant 1 | 15375 | 4 | 8213–8215 | 13446–13448 |
| Small plant 2 | 15376 | 4 | 8210–8212 | 13440–13442 |
| Fencing | 15369 | 20 | 8196–8202 | 13449–13455 |
| Hedging | 15370, 15371, 15372 | 8 + 8 + 4 | 8203–8209 | 13456–13476 |

The two sizes of each flower use distinct meshes. Hagalaz assigns the taller mesh to the big plant marker. Each build installs every piece of its selected hotspot and saves one furnishing. Each flower set consumes one bag and water through the Garden rules. The two flower groups use bag IDs `8457`, `8459`, `8461` and `8451`, `8453`, `8455` respectively. The tiers require levels 66, 71, and 76 and award 70, 100, and 122 XP in each skill. [Formal Garden recipes](https://wiki.darkan.org/index.php?title=Formal_Garden&oldid=35831)

All seven fence objects support the fence marker's shape and expose Remove. Fence recipes follow the room table. They use the existing hammer and saw rules. The wooden fence takes ten ordinary planks with zero nails. [Formal Garden recipes](https://wiki.darkan.org/index.php?title=Formal_Garden&oldid=35831) [Wooden fence](https://wiki.darkan.org/index.php?title=Wooden_fence&oldid=37306)

## Garden centrepieces

The Garden uses marker `15361` at rotation 1 and the Formal Garden uses `15368` at rotation 0 in the unrotated ground-floor templates. Each has one 2×2 centrepiece hotspot. Both markers and all placed objects in the table use cache shape 10. The entrance portal shares its placed object with the buildable exit. Rock, pond, and imp statue are Garden options. Gazebo and the three fountains are Formal Garden options. Ponds, imp statues, and small fountains use distinct preview and placed model definitions. The dungeon entrance uses preview `8172` and object `13409`. Both garden types can build it as a centrepiece, then add a Dungeon Stairs room beneath it. [Garden recipes](https://wiki.darkan.org/Garden#Centrepiece) [Formal Garden recipes](https://wiki.darkan.org/Formal_Garden#Centrepiece)

| Centrepiece | Preview | Placed object | Level | Ingredients | Construction XP |
|---|---:|---:|---:|---|---:|
| Exit portal | 8168 | 13405 | 1 | 10 iron bars | 100 |
| Decorative rock | 8169 | 13406 | 5 | 5 limestone bricks | 100 |
| Pond | 8170 | 13407 | 10 | 10 soft clay | 100 |
| Imp statue | 8171 | 13408 | 15 | 5 limestone bricks, 5 soft clay | 150 |
| Gazebo | 8192 | 13477 | 65 | 8 mahogany planks, 4 steel bars | 1,200 |
| Small fountain | 8193 | 13478 | 71 | 1 marble block | 500 |
| Large fountain | 8194 | 13479 | 75 | 2 marble blocks | 1,000 |
| Posh fountain | 8195 | 13480 | 81 | 3 marble blocks | 1,500 |

Each hedge tier has three consecutive placed object IDs. Within each set, Hagalaz maps the first object to `15370`, the third to `15371`, and the second to the corners at `15372`. For the thorny tier, meshes `13172`, `13178`, and `13165` match the respective marker bounds at one quarter scale. Topiary and tall fancy tiers use the same mesh for all three pieces. Tall box preview model `13177` differs from the placed meshes. The three IDs immediately after tall fancy complete the hedge series. Each hedge consumes one unnoted bag from the odd item IDs `8437` through `8449` plus water, and awards the room table's XP once per skill for the whole hedge. [Formal Garden recipes](https://wiki.darkan.org/index.php?title=Formal_Garden&oldid=35831)

## Hotspot occurrences and menu bindings

- Landscape region `7503` contains 2,953 placements with a Build object option across four cache planes. Region `7759` contains 2,216 across three cache planes. The base plane of `7503` contains 744 such placements in the 25 template families. The 5,169 placement signatures are distinct within their regions and all declared model references resolve. Repeated identifiers include door halves, rug tiles, and combat ring tiles. These are source occurrences that can contribute to one logical hotspot or structure.
- Room widget `402` pairs 23 option entries in components `93`–`115` with level and price labels and runs `2686` on open for component `117`.
- Furniture widget `397` binds `6315` at component `0` and `4260`, `4261`, and `4262` at components `1`, `25`, and `27`. Script `6315` supplies 16 category labels and representative item IDs. Widget `398` binds the housing building-mode display to `2680` at component `15`.
- CS2 `3` contains Construction level-up labels and item references. These identify candidates such as flatpack products, with asset identity checked against the object and item providers. Recipes still need verification of ingredients, per-option effects, experience, unlocks, and rules supplied by the server. Another live check must establish which adjacent source pieces form a single build choice and how the menu is populated.

## Recipe and workshop evidence

The 16 category calls in `6315` pass these representative preview item IDs to `6316`. All 16 preview models resolve in the pinned cache. Ingredient quantities and XP require a different source.

| Category | Preview item | Category | Preview item |
| --- | ---: | --- | ---: |
| Armchairs | 8315 | Dressers | 8051 |
| Bookcases | 8321 | Clocks | 8054 |
| Beer barrels | 8244 | Cape racks | 9822 |
| Kitchen tables | 8248 | Magic wardrobes | 9835 |
| Dining tables | 8121 | Armour cases | 9828 |
| Dining benches | 8114 | Treasure chests | 9841 |
| Beds | 8037 | Fancy dress boxes | 9825 |
| Wardrobes | 8044 | Toy boxes | 9838 |

CS2 `3` directly identifies all five workbench tiers and their flatpack level caps. The same script gives the Love Story requirement in its Dungeon Pit unlock message. It also distinguishes a workbench's build level from the level of flatpacks it can produce.

| Workbench | Build level | Preview item | Placed object | Flatpack level ceiling |
| --- | ---: | ---: | ---: | --- |
| Wooden | 17 | `8375` | `13704` | 20 |
| Oak | 32 | `8376` | `13705` | 40 |
| Steel-framed | 46 | `8377` | `13706` | 60 |
| Vice | 62 | `8378` | `13707` | 80 |
| Lathe | 77 | `8379` | `13708` | Any |

The same level-up data reports plot sizes of 3×3 through 7×7 at levels 1, 15, 30, 45, and 60. The room limit starts at 20 and increases by one at levels 38, 44, 50, 56, 62, 68, 74, 80, 86, 92, 96, and 99, reaching 32 rooms.

Of 385 guide entries in the furniture and general unlock section, 220 matched one object by model, 84 matched several, and 81 matched none. The Parlour's seven chair previews, item IDs `8309`–`8315`, match object IDs `13581`–`13587` individually at levels 1, 8, 14, 19, 26, 35, and 50. The three steel workbench previews share the base model. The placed definitions in the contiguous workbench series add the vice model on `13707` and both the vice and lathe models on `13708`. The latter shares its models and options with `52801`. Hagalaz uses `13708` to complete the `13704` through `13708` series. All five workbenches expose Work-at first and Remove fifth. The steel frame and vice definitions expose the fourth-click Upgrade option. Installing a bench replaces the main Workshop marker `15439` and hides the companion marker `15440`.

The Construction seeder loads all 23 room prices and levels, all seven Parlour chairs, and all five Workshop bench recipes. Work-at makes one eligible flatpack per confirmation using the same materials and XP as building directly. Installation consumes the product on an empty compatible hotspot in building mode and grants no XP. The broader catalog still needs a crosswalk from choices to placed objects, including upgrades with multiple scene pieces, alternate materials, and requirements and effects specific to the target revision. [June 2012 Parlour recipe table](https://wiki.darkan.org/index.php?title=Parlour&oldid=34140#Chairs) | [August 2012 Workshop recipe table](https://wiki.darkan.org/index.php?title=Workshop&oldid=34207) | [Flatpack rules](https://runescape.wiki/w/Hotspot)

## Workshop tool stores

The five wall-decoration markers `15443` through `15447` form one upgradeable slot. Previews `8384` through `8388` share their models with placed objects `13699` through `13703`. The cache also contains matching objects `52771` through `52775`. Hagalaz uses the contiguous original series. All five racks expose Search and Remove. The first four also expose Upgrade.

Each tier adds one rack to the earlier tiers. The five Construction levels are 15, 25, 35, 44, and 55. Each tier costs two oak planks and gives 120 XP, with 121 XP for the fifth tier. One layout entry stores the installed tier, and removal restores all five markers. The recipe and tier requirements follow the period Workshop table. [Workshop recipes](https://wiki.darkan.org/index.php?title=Workshop&oldid=34207)

| Rack | Items available from Search |
| --- | --- |
| 1 | Saw, hammer, chisel, shears |
| 2 | Bucket, knife, spade, tinderbox |
| 3 | Brown apron, glassblowing pipe, needle |
| 4 | Amulet, necklace, ring, holy symbol, bracelet, and tiara moulds |
| 5 | Rake, spade, gardening trowel, seed dibber, watering can, secateurs |

Search uses the selected rack's stock and checks that the rack is still installed when the player confirms. The store supplies regular items, as listed in the period references. [Rack 1](https://wiki.darkan.org/index.php?title=Tool_store_1&oldid=36660) [Rack 2](https://wiki.darkan.org/index.php?title=Tool_store_2&oldid=36661) [Rack 3](https://wiki.darkan.org/index.php?title=Tool_store_3&oldid=36662) [Rack 4](https://wiki.darkan.org/index.php?title=Tool_store_4&oldid=36663) [Rack 5](https://wiki.darkan.org/index.php?title=Tool_store_5&oldid=36664)

## Kitchen recipe coverage

The ground-floor Kitchen has build bindings for stove `15398`, basket `15402`, larder `15403`, and table `15405`. The pinned guide and placed-object checks cover seven stoves, three baskets, three larders, and three tables. The firepit and wooden table use the named placed objects `13528` and `13577` because their preview models do not identify a unique build target. Stoves use the existing Cooking item interaction.

The preview item stays in the Construction menu. Workbench production creates the unnoted inventory flatpack, and placement looks up that inventory ID. The Kitchen table previews `8246` through `8248` yield `8528`, `8530`, and `8532`. The Parlour chair previews `8309` through `8315` yield the even IDs from `8496` through `8508`. Each unnoted item has an adjacent note in the pinned cache.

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

## Bedroom recipe coverage

The Bedroom uses the same three rug and curtain recipes as the Parlour. Marker `15263` binds all eight curtain placements. Rug markers `15264`, `15265`, and `15266` bind eight centre pieces, twelve edge pieces, and four corners as one furnishing.

The bed marker `15260` takes seven recipes. Guide previews `8031` through `8037` match the placed models `13148` through `13154`, with `52811` also matching the gilded tier. Hagalaz uses `13154` to complete the contiguous series. The even item IDs `8576` through `8588` are the unnoted flatpacks. Ingredients and XP follow the Bedroom table. The wooden bed uses the same nail alternatives as other plank recipes, and all tiers use the existing hammer and saw rules. The wardrobe and dresser use separate appearance actions. [Bedroom recipes](https://wiki.darkan.org/index.php?title=Bedroom&oldid=35224)

The clock marker is `15268`. Guide previews `8052`–`8054` match placed objects `13169`–`13171`. Object `52809` also matches the gilded clock. The unnoted flatpacks are `8590`, `8592`, and `8594`. Oak, teak, and gilded clocks require 25, 55, and 85 Construction and award 142, 202, and 602 XP. Each uses two corresponding planks and one clockwork `8792`. The gilded clock also uses one gold leaf. All three expose `Read` and `Remove`. Hagalaz displays the server's UTC time to the minute when read. [Bedroom recipes](https://wiki.darkan.org/Bedroom#Clock)

In the Bedroom template, wardrobe space `15261` is at local `(6,7)` and dresser space `15262` is at `(0,7)`. Both are shape 10, rotation 0. Wardrobe previews `8038`–`8044` match placed objects `13155`–`13161` by model, in order. These occupy one tile and offer Change-clothes and Remove. Dresser previews `8045`–`8051` match two-tile objects `13162`–`13168` with Preen and Remove. The unnoted inventory flatpacks are even IDs `8610`–`8622` for wardrobes and `8596`–`8608` for dressers. All fourteen have note template -1. The [Bedroom tables](https://wiki.darkan.org/Bedroom) supply the costs, levels and XP. Only the shoe box and basic shaving stand require nails.

The [shoe box](https://wiki.darkan.org/Shoe_box) introduces shoe colour. The [teak wardrobe](https://wiki.darkan.org/Teak_wardrobe) adds top colour, the [mahogany wardrobe](https://wiki.darkan.org/Mahogany_wardrobe) excludes leg colour, and the [gilded wardrobe](https://wiki.darkan.org/Gilded_wardrobe) allows it. Changes take effect immediately. The menu uses the first eight entries of the existing FeetColours and ClothColours palettes as a provisional subset. Exact 742 wardrobe swatches remain unverified. SetColor refreshes the selected appearance and the existing character save path records it. Opening the account design frame would randomize unrelated features.

The [oak drawers](https://wiki.darkan.org/Oak_drawers) add hand style. The [oak wardrobe](https://wiki.darkan.org/Oak_wardrobe) and [teak drawers](https://wiki.darkan.org/Teak_drawers) also offer sleeves. The teak wardrobe adds tops. Mahogany and gilded wardrobes also offer leg styles. The gilded reference lists seven male tops, six sleeves and four leg styles. Clothing styles uses a separate dialogue so that all four categories and Cancel fit the five-option limit.

| Style | Male identity kits | Female identity kits |
| --- | --- | --- |
| Hands | 33–34 | 67–68 |
| Sleeves | 26–31 | 61–65 |
| Tops | 18–24 | 56–60 |
| Legs | 36–39 | 70–77 |

Cache 742 index 2, archive 3 confirms the selected kits belong to the matching body parts. IDs 18–25 and 36–40 include more male tops and legs than the gilded reference lists. The implementation uses the first seven and four respectively. Exact wardrobe membership and cycling order for both character models still need live verification. Shoe style changes remain unverified. Equipped items continue to take precedence when the character is drawn.

Preen uses the following period choice counts. A dash means no choice for that feature.

| Dresser | Male beard | Male hair | Female hair | Colours (male / female) |
| --- | ---: | ---: | ---: | ---: |
| [Shaving stand](https://wiki.darkan.org/Shaving_stand) | Shave | – | – | – |
| [Oak shaving stand](https://wiki.darkan.org/Oak_shaving_stand) | 4 | – | 6 | – |
| [Oak dresser](https://wiki.darkan.org/Oak_dresser) | 8 | – | 7 | – |
| [Teak dresser](https://wiki.darkan.org/Teak_dresser) | 8 | 4 | 9 | – |
| [Fancy teak dresser](https://wiki.darkan.org/Fancy_teak_dresser) | 8 | 9 | 9 | – |
| [Mahogany dresser](https://wiki.darkan.org/Mahogany_dresser) | 8 | 9 | 9 | 7 / 7 |
| [Gilded dresser](https://wiki.darkan.org/Gilded_dresser) | 8 | 9 | 10 | 12 / 13 |

In 742 cache index 2, archive 3, identity kits `0–8`, `10–17` and `45–54` have body part codes 0 (male hair), 1 (beard) and 7 (female hair). Kit 14 uses model 246, the only beard model in that range with no faces using hair colour 6798. Preen uses it for a clean shave. The implementation uses ascending kit IDs with the clean shave first, and prefixes of the existing character design hair palette. Exact membership at lower tiers, ordering and colour swatches are provisional until checked in the client. [Wardrobe and dresser recipes](https://wiki.darkan.org/Bedroom)

## Workshop clockmaking

The clockmaking marker is `15441`. Its adjacent `15442` marker covers the second tile of the bench and is cleared by the same build. Preview items `8380`–`8383` match the base models of objects `13709`–`13712`. All four have a `Craft` action and the first three have `Upgrade`. The level-16 bench costs four oak planks and awards 240 Construction XP. Its upgrades require levels 25, 34, and 42 and cost one molten glass, two molten glass, and two oak planks, awarding 1, 2, and 120 Construction XP respectively. Tiers 2–4 make one clockwork from one steel bar at level 8 Crafting for 15 XP. The other bench products still need recipes and gameplay bindings. [Workshop recipes](https://wiki.darkan.org/Workshop#Clockmaking) [Clockwork recipe](https://wiki.darkan.org/Clockwork)

## Workshop repair

The repair marker `15448` occurs once in Workshop chunk `232,637` at rotation 1. Its footprint is 2×1, as are all three placed objects. Each has Remove on action 5. Repairs start by using the damaged item on the installed furniture. [Workshop recipes](https://wiki.darkan.org/Workshop#Repair)

| Furniture | Preview | Placed object | Level | Ingredients | Construction XP |
|---|---:|---:|---:|---|---:|
| Repair bench | 8389 | 13713 | 15 | 2 oak planks | 120 |
| Whetstone | 8390 | 13714 | 35 | 4 oak planks, 1 limestone brick | 260 |
| Armour stand | 8391 | 13715 | 55 | 8 oak planks, 1 limestone brick | 500 |

All three stations accept broken arrows `687` and broken staves `689`. Successful repairs give 8 Fletching XP for a bronze through mithril arrow or 14 Crafting XP for a plain or elemental staff. Whetstones and armour stands also accept rusty swords `686`. Armour stands accept damaged armour `697`. These give 25 Smithing XP on success and a bronze through rune sword or platebody. Hagalaz tuning uses the relevant skill to scale repair success from 30% to 95%. Iron is the most common metal, and adamant and rune each have a 1% chance on a successful sword or armour repair. Failed repair consumes the damaged item. [Broken arrows](https://oldschool.runescape.wiki/w/Broken_arrow) [Broken staves](https://wiki.darkan.org/Broken_staff) [Rusty swords](https://wiki.darkan.org/Rusty_sword) [Damaged armour](https://wiki.darkan.org/Damaged_armour)

The armour stand restores all seven existing Barrows sets, including fully broken equipment. Full wear costs 60,000 coins for headgear, 100,000 for weapons, 90,000 for body armour, and 80,000 for legwear before discounts. The offer scales by wear, including remaining ticks within the current stage, then applies the documented base Smithing discount of half a percentage point per level. Hagalaz rounds down to whole coins with a minimum of one coin. Confirming rechecks the stand, the item, and the quoted price, then exchanges the coins and item together. Ancient armour and the Zaryte bow still need supported repair rules. [Barrows prices](https://wiki.darkan.org/Bob_%28smith%29#Barrows_equipment) [Smithing discount](https://wiki.darkan.org/Armour_stand)

## Chapel and trophy hall furnishings

The Chapel has one altar marker `15270` and two copies of lamp marker `15271`. One recipe builds both lamps or burners. The copies are lit independently. These definitions were checked in region `7503`, chunk `234,637`, plane 0. [Chapel recipe table](https://wiki.darkan.org/Chapel#Altar)

| Altar | Preview | Placed object | Level | Construction XP | Base offering multiplier |
|---|---:|---:|---:|---:|---:|
| Oak | 8062 | 13179 | 45 | 240 | 1× |
| Teak | 8063 | 13182 | 50 | 360 | 1.1× |
| Cloth-covered | 8064 | 13185 | 56 | 390 | 1.25× |
| Mahogany | 8065 | 13188 | 60 | 590 | 1.5× |
| Limestone | 8066 | 13191 | 64 | 910 | 1.75× |
| Marble | 8067 | 13194 | 70 | 1,030 | 2× |
| Gilded | 8068 | 13197 | 75 | 2,230 | 2.5× |

Each altar has three models with the same Pray and Remove options. Hagalaz uses the first variant until chapel alignment is implemented. The marble and gilded tiers use separate preview models, so the placed objects are identified by their sequence and shared altar options. Installations restore Prayer and accept items from the existing Prayer offering catalog. Each live incense burner in the same room adds 0.5× base Prayer XP, checked separately on each offering. The existing overworld gilded altar keeps its 3.5× multiplier. [Chapel recipes and Prayer bonuses](https://wiki.darkan.org/Chapel#Altar)

Lamp previews `8069`–`8075` correspond to unlit/lit pairs `13200`/`13201` through `13212`/`13213`. The unlit definitions expose Light and Remove. The marble burner has separate preview and placed base models. The four decorative lamps need a tinderbox. The three incense tiers also spend one clean marrentill per burner. Hagalaz uses a common 217-tick duration, about 130 seconds, with standard lighting animation and no Firemaking XP. Lighting is temporary and the house reopens with the installed pair unlit. [Lamp recipes](https://wiki.darkan.org/Chapel#Lamps) [Period lighting reference](https://wiki.darkan.org/Incense_burners)

The Chapel's 2×5 runner uses six edge markers `15273` and four corner markers `15274`. Its three recipes share the Parlour ingredients, XP, and preview IDs. Each places only the edge and corner models from its corresponding tier, with the original marker rotations. [Chapel recipes](https://wiki.darkan.org/index.php?title=Chapel&oldid=34208)

The six Chapel window markers `13730` form one build slot. Shutter preview `8076` has several placed candidates with the same name and wall shape. Hagalaz uses object `13253` because its model `13271` matches the template wall's exterior textures and geometry on the outer face. The shutters require level 49, eight planks, and eight eligible nails, and award 228 XP for the set. Decorative and stained-glass windows still need deity-dependent models. Icon marker `15269` maps to symbols (`13172`–`13174`, previews `8055`–`8057`) and icons (`13175`–`13178`, previews `8058`–`8061`). Musical marker `15276` maps to Windchimes (`13214`), Bells (`13215`), and Organ (`13216`) (previews `8079`–`8081`, exposing `Play`). Statue marker `15275` maps to small (`13271`), medium (`13272`), and large (`13282`) statues (previews `8082`–`8084`, using the default variant pending deity alignment). [Chapel recipes](https://wiki.darkan.org/index.php?title=Chapel&oldid=34208)

The ground-floor Skill Hall and Quest Hall each have a 6×6 rug with 16 centre, 16 edge, and four corner pieces. Their marker IDs are `15377`–`15379` and `15387`–`15389` respectively. The hall menus offer the regular and opulent rugs at levels 13 and 65. A rug and a staircase compete for the same slot. [Skill Hall recipes](https://wiki.darkan.org/index.php?title=Skill_Hall&oldid=34216) [Quest Hall recipes](https://wiki.darkan.org/index.php?title=Quest_Hall&oldid=34209)

The Chapel's altar and two lamp placements are `15270` and `15271`. The seven altar tiers have three deity variants each at `13179`–`13199`. The existing Gilded Altar script restores Prayer points. Full Chapel altar behavior also needs deity-dependent models, bone offerings, and separately lit incense burners.

## Upper trophy halls and staircases

The pinned 742 fixture places the Skill Hall stair markers `15380` and `15381` in template chunks `(233, 638, 0)` and `(235, 638, 1)`. The Quest Hall uses `15390` and `15391` in `(237, 638, 0)` and `(239, 638, 1)`. All four are shape 10 and unrotated at local tile `(3, 3)`. The straight stairs occupy 2×2 tiles. The adjacent landing tiles `(3, 5)` and `(4, 5)` have no floor-blocking or bridge flags. The game rotates these landing positions with the room and checks accessibility before moving the player.

| Staircase | Preview | Up / down objects | Level | Materials | XP |
| --- | ---: | --- | ---: | --- | ---: |
| Oak | 8249 | 13497 / 13498 | 27 | 10 oak planks, 4 steel bars | 680 |
| Teak | 8252 | 13499 / 13500 | 48 | 10 teak planks, 4 steel bars | 980 |
| Marble | 8255 | 13501 / 13502 | 82 | 5 mahogany planks, 5 marble blocks | 3,200 |

Each recipe uses a hammer and saw. The build menu for straight stairs asks whether to face up or down. In building mode, an unconnected upward stair offers eligible Skill and Quest Halls for 15,000 and 25,000 coins respectively. Hagalaz saves the upstairs room and matching down stair together. The original stair build consumes the materials and grants the XP once. The lower stair's Remove-room action removes the upper hall and leaves the lower stair available for another connection. [Skill Hall recipes](https://wiki.darkan.org/index.php?title=Skill_Hall&oldid=34216) [Quest Hall recipes](https://wiki.darkan.org/index.php?title=Quest_Hall&oldid=34209)

In both upper templates, 12 rug centre markers remain around the stair opening, along with all 16 edge markers and four corner markers. The pinned cache has a pair of shape-0 door hotspots `15307` and `15308` on each side of both templates. Both objects use action slot 5 for Build. An upper doorway can add a supported trophy hall above an existing ground-floor room. The scene clears matching doorways on the upper floor and restores the surviving doorway when its neighbour is removed. Rooms below an upper hall must stay in place, and the last usable stair route must remain connected. [Player-owned house room restrictions](https://oldschool.runescape.wiki/w/Player-owned_house)

The 742 spiral models `13503` and `13505` both occupy 2×2 tiles and expose Climb, Climb-up, Climb-down, Remove-room, and Remove. Each model is used on both floors of the pair. The generic climb selects the available route or offers a choice when both routes are available. The explicit actions follow the selected direction and report when that direction is unavailable. The 2×2 footprint uses the same room-relative landing tiles as straight stairs.

| Staircase | Preview | Placed object | Level | Materials per floor | XP per floor |
| --- | ---: | ---: | ---: | --- | ---: |
| Spiral staircase | 8258 | 13503 | 67 | 10 teak planks, 7 limestone bricks | 1,040 |
| Marble spiral | 8259 | 13505 | 97 | 10 teak planks, 7 marble blocks | 4,400 |

The pinned item definitions resolve teak plank `8780`, limestone brick `3420`, and marble block `8786`. Spiral stairs use a hammer and saw. Hagalaz charges the second set of stair materials together with the upper hall price and awards its XP when the room build succeeds. [Period spiral staircase guide](https://wiki.darkan.org/Spiral_staircase) [Marble spiral recipe](https://www.runehq.com/skill/construction)

A downward stair in either trophy hall offers a Dungeon Stairs room for 7,500 coins. Oak, teak, and marble use their climb-down object on the ground floor and their climb-up object in the basement. The room price includes the return end of a straight staircase. A spiral can connect both directions from the same ground-floor slot. It consumes a separate recipe and awards its XP when each end is built. [Period straight staircase guide](https://wiki.darkan.org/Oak_staircase) [Period spiral staircase guide](https://wiki.darkan.org/Spiral_staircase)

Every indoor room template also exists on cache plane `1` at its same `(SourceX, SourceY)`, while Skill and Quest Halls shift `SourceX + 2` for their upper staircase templates. Upstairs doorways above an existing ground-floor room offer any indoor room (excluding Gardens, Menageries, and Dungeon rooms), while staircases only connect to Skill and Quest Halls. Live 742 client verification passed; basement trophy-hall variants remain open.

## Garden dungeon access

The pinned cache gives object `13409` a 2×2 footprint with Enter, Remove-room, and Remove in action slots 1, 4, and 5. Both garden recipes use preview `8172`, level 70, one marble block, a hammer and saw, and 500 XP. The Dungeon Stairs template is chunk `(234, 635, 0)`. Stair marker `15380` is unrotated at local `(3, 3)`. The adjacent tiles `(3, 5)` and `(4, 5)` have no blocked-floor flag. The template's 4 centre, 8 edge, and 4 corner rug markers share the stair slot, and shape-0 marker `15317` appears in pairs on all four sides. [Garden recipes](https://wiki.darkan.org/Garden#Centrepiece) [Formal Garden recipes](https://wiki.darkan.org/Formal_Garden#Centrepiece)

Hagalaz places the basement on plane 0 in a separate map region within the same private house dimension. Enter creates the matching Dungeon Stairs room in building mode for 7,500 coins. Its return staircase is included in the room price. A connected entrance is removable after its basement room is removed. Basement doorways open Build for corridors and junctions at level 70 for 7,500 coins per room. The cache's corridor at `(236, 635, 0)` has door marker pairs on its north and south sides, while the junction at `(232, 635, 0)` has pairs on all four sides.

The Oubliette at `(238, 635, 0)` has door marker pairs on all four sides. It can be added from a basement doorway at level 65 for 150,000 coins. The Treasure Room at `(239, 636, 0)` has one pair on its south side. It can be added at level 75 for 250,000 coins, rotated so its door faces the connecting room. [Oubliette room reference](https://wiki.darkan.org/Oubliette) [Treasure Room reference](https://wiki.darkan.org/Treasure_Room)

The basement rooms share decoration marker `15331` and lighting marker `15330`. The Oubliette uses `15355` for lighting. One recipe replaces all four lighting markers or the complete decoration set. The Oubliette has four decoration markers, and the other four rooms each have two. The pinned preview item models match the placed definitions in this table. All six definitions use the same 1×1 wall-decoration geometry as their hotspots. [Dungeon decoration and lighting recipes](https://wiki.darkan.org/Dungeon_%28Player-owned_house%29#Decoration)

| Furnishing | Preview | Placed object | Level | Materials | XP |
| --- | ---: | ---: | ---: | --- | ---: |
| Decorative blood | 8125 | 13312 | 72 | 4 red dyes | 4 |
| Decorative pipe | 8126 | 13311 | 83 | 6 steel bars | 120 |
| Hanging skeleton | 8127 | 13310 | 94 | 2 skulls, 6 bones | 3 |
| Candles | 8128 | 13342 | 72 | 4 oak planks, 4 lit candles | 243 |
| Torches | 8129 | 13341 | 84 | 4 oak planks, 4 lit torches | 244 |
| Skull torches | 8130 | 13343 | 94 | 4 oak planks, 4 lit torches, 4 skulls | 246 |

Dungeon Pit placement requires the Love Story completion check shown in CS2 `3`. The current character path has no active Love Story progress to read, so its room definition remains inactive. Dungeon door pairs (`15326`/`15327` and `15328`/`15329`) build Oak (`13344`/`13345`), Steel-plated (`13346`/`13347`), and Marble (`13348`/`13349`) doors (previews `8122`–`8124`). Dungeon trap spaces (`15324`, `15325` in corridors and junctions) build Spike (`13356`), Man (`13357`), Tangle vine (`13358`), Marble (`13359`), and Teleport (`13360`) traps (previews `8143`–`8147`). Dungeon guard spaces (`15323`, `15336`, `15337`, `15354`) build Skeleton (`13366`), Guard dog (`13367`), Hobgoblin (`13368`), Baby red dragon (`13372`), Huge spider (`13370`), and Troll (`13369`) guards (previews `8131`–`8136`). Oubliette prison markers (`15352`/`15353`) build all five cage tiers (`13313`/`13314` through `13325`/`13326`, previews `8297`–`8301`), and Oubliette floor markers (`15347`–`15349`) build Spikes (`13334`–`13336`), Tentacle pool (`13331`–`13333`), Flame pit (`13337`), and Rocnar (`13373`/`13338`/`13339`) (previews `8302`–`8305`). Treasure Room markers `15256` and `15257` build all five chest tiers (`13283`–`13291`, previews `8148`–`8152`) and five boss monsters (`13374`–`13378`, previews `8138`–`8142`). Dungeon doors and Oubliette cage doors respond to `Open`, `Pick-lock`, and `Force`; full challenge-mode PvP/guard combat, trap triggering, and treasure chest minigame subsystems are deferred as non-Construction game systems. [Period dungeon room guide](https://wiki.darkan.org/Dungeon_%28Player-owned_house%29)

### Throne Room trapdoor and Oubliette ladder

The Throne Room at `(238, 637, 0)` has corner trapdoor marker `15438` at local tile `(1, 6)`, shape 22, rotation 0. The Oubliette at `(238, 635, 0)` has ladder marker `15356` at the same local tile, shape 10, rotation 2. Both templates leave the adjacent interior tile `(1, 5)` clear. The closed trapdoor exposes Open in slot 1. The open variant exposes Go-down and Close in slots 1 and 2, and the ladder exposes Climb in slot 1.

| Trapdoor tier | Preview | Closed / open | Ladder | Level | Materials | XP |
| --- | ---: | --- | ---: | ---: | --- | ---: |
| Oak | 8367 | 13675 / 13678 | 13328 | 68 | 5 oak planks | 300 |
| Teak | 8368 | 13676 / 13679 | 13329 | 78 | 5 teak planks | 450 |
| Mahogany | 8369 | 13677 / 13680 | 13330 | 88 | 5 mahogany planks | 700 |

The trapdoor build uses a saw and hammer. Its recipe supplies the matching ladder when the rooms align. The open trapdoor offers an Oubliette directly underneath in building mode at the usual 150,000 coin room price. Building the trapdoor above an existing Oubliette with the same rotation adds its ladder in the same save. Building an aligned Oubliette from a basement doorway also adds the matching ladder if the trapdoor is already installed. An Oubliette with a different rotation uses its basement doorway. The ladder can return a player to the surface while the hatch is closed. Open state lasts for the active scene. The central trap and challenge lever remain open. [Throne Room recipes](https://wiki.darkan.org/Throne_Room#Trapdoor) [Oubliette ladder reference](https://wiki.darkan.org/Oubliette#Ladder)

### Throne Room seating

The Throne Room has two `15426` markers at local tiles `(3, 6)` and `(4, 6)`. Both use shape 10 and rotation 0 in the source template. One recipe replaces both markers, saves one furnishing, and awards XP once. The preview and placed definitions share the model in each row. Each placed object exposes Sit-on and Remove. [October 2012 Throne Room recipes](https://wiki.darkan.org/index.php?title=Throne_Room&oldid=35542#Throne)

| Tier | Preview | Placed | Model | Level | Materials | XP |
| --- | ---: | ---: | ---: | ---: | --- | ---: |
| Oak | 8357 | 13665 | 12595 | 60 | 5 oak planks, 1 marble block | 800 |
| Teak | 8358 | 13666 | 12596 | 67 | 5 teak planks, 2 marble blocks | 1,450 |
| Mahogany | 8359 | 13667 | 12593 | 74 | 5 mahogany planks, 3 marble blocks | 2,200 |
| Gilded | 8360 | 13668 | 12594 | 81 | 5 mahogany planks, 2 marble blocks, 3 gold leaves | 1,700 |
| Skeleton | 8361 | 13669 | 12589 | 88 | 5 magic stones, 4 marble blocks, 5 bones, 2 skulls | 7,003 |
| Crystal | 8362 | 13670 | 12590 | 95 | 15 magic stones | 15,000 |
| Demonic | 8363 | 13671 | 12592 | 99 | 25 magic stones | 25,000 |

The audience seating markers are `15436` on the west wall (rotation 3) and `15437` on the east wall (rotation 1). Each side has six shape-10 markers. The sides are independent and each takes one carved teak, mahogany, or gilded bench recipe or its existing Dining Room flatpack. The matching Throne Room objects `13694`–`13696` share models with the Dining Room objects `13304`–`13306`. Their models also match previews `8112`–`8114`. Thrones and audience seats use Hagalaz's existing seated render set, with facing determined by the placed object rotation. [Throne Room seating reference](https://wiki.darkan.org/index.php?title=Throne_Room&oldid=35542#Seating)

The lever marker `15435` matches oak, teak, and mahogany preview models (`8364`–`8366`) to objects `13674`, `13672`, and `13673` respectively, and is buildable and removable through the standard Construction flow. Those objects expose Pull and Challenge-mode. The Oubliette template has a separate floor fixture group (`15347`–`15351`), prison walls and door (`15352`–`15353`), and guard marker (`15354`). Completing the trap and guard interactions requires the house challenge rules and a drop destination inside the central footprint. The corner ladder opens onto the room perimeter. [Throne Room lever reference](https://wiki.darkan.org/index.php?title=Throne_Room&oldid=35542#Lever) [Oubliette fixtures](https://wiki.darkan.org/Oubliette)

### Throne Room floor decoration

The four `15427` ground-decor markers occupy the central 2×2 square, with rotations 3, 0, 2, and 1 at `(3,3)`, `(3,4)`, `(4,3)`, and `(4,4)` respectively. Preview `8370` and placed object `13686` share model `12477`. The built object has shape 22, no clipping, and Remove in slot 5. The cache also has alternative floor styles at `13684`–`13689`. Hagalaz uses the preview-matched variant for its fixed house theme. One build uses a saw, hammer, and five mahogany planks at level 61, replaces all four markers, and awards 700 XP. [Period floor decoration reference](https://wiki.darkan.org/Floor_decoration)

The wall decoration markers in Dining Room (`15303`), Throne Room (`15434`), and Combat Room (`15297`) share the `WallDecoration` group: Oak (`13607`, preview `8102`), Teak (`13608`, preview `8103`), and Gilded (`13606`, preview `8104`). Workshop heraldry marker `15450` builds Pluming stand (`13716`, preview `8392`), Shield easel (`13717`, preview `8393`), and Banner easel (`13718`, preview `8394`). Family crest customization remains open. [Period wall decoration reference](https://wiki.darkan.org/Gilded_decoration)

### Study globes and bookcases

The Study at `(236, 637, 0)` has one 3×3 globe marker `15421` at local tile `(1,4)`, shape 10, rotation 0. All seven placed variants retain that footprint and expose Remove in slot 5. The last two include cache animation IDs `3578` and `3579`. Each recipe uses a hammer and saw. Hagalaz uses 1,420 XP for the large orrery, matching Darkan and Tip.It. RuneHQ lists 1,920 XP. [Study recipes](https://wiki.darkan.org/Study#Globe) [Tip.It Construction table](https://www.tip.it/runescape/tables/construction?materials=mahogany+plank&sort_col=flatpack_desc) [RuneHQ Construction table](https://www.runescape.runehq.com/skill/construction)

| Globe | Preview | Placed | Model | Level | Materials | XP |
| --- | ---: | ---: | ---: | ---: | --- | ---: |
| Globe | 8341 | 13649 | 12485 | 41 | 3 oak planks | 180 |
| Ornamental | 8342 | 13650 | 12486 | 50 | 3 teak planks | 270 |
| Lunar | 8343 | 13651 | 12484 | 59 | 3 teak planks, 1 gold leaf | 570 |
| Celestial | 8344 | 13652 | 12483 | 68 | 3 teak planks, 1 gold leaf | 570 |
| Armillary sphere | 8345 | 13653 | 12482 | 77 | 2 mahogany planks, 2 gold leaves, 4 steel bars | 960 |
| Small orrery | 8346 | 13654 | 12971 | 86 | 3 mahogany planks, 3 gold leaves | 1,320 |
| Large orrery | 8347 | 13655 | 12970 | 95 | 3 mahogany planks, 5 gold leaves | 1,420 |

Study marker `15420` at local `(2,2)` faces rotation 2. In cache 742 the seven shape-10 lecterns `13642`–`13648` match previews `8334`–`8340` in order by models `12511, 12509, 12506, 12510, 12507, 12508, 12505`. They expose Study in slot 1 and Remove in slot 5. [Lectern recipes](https://wiki.darkan.org/Lectern) give level / XP pairs of 40 / 60 for one oak plank, 47 / 120 for two oak, 57 / 180 for two teak and 67 / 580 for two mahogany plus a gold leaf. Each paired tier lists Eagle before Demon.

[Magic tablets](https://wiki.darkan.org/Magic_tablet) use one soft clay and the spell’s runes, level and teleport XP. [Oak](https://wiki.darkan.org/Oak_lectern), [Eagle](https://wiki.darkan.org/Eagle_lectern) and [teak Eagle](https://wiki.darkan.org/Teak_eagle_lectern) establish the progression from Varrock through Lumbridge and Falador to Camelot. Standard buttons `40, 43, 46, 51` supply costs for usable tablets `8007`–`8010`. The [period lectern description](https://wiki.darkan.org/Lectern) estimates 4.2 seconds per tablet. The server uses seven ticks per product with the existing quantity picker. Timing and presentation still need a live 742 check. House tablet `8013` still targets a fixed world tile in TeleTab, so it is excluded pending instance entry support.

Cache 742 item index 19 identifies Bones to Bananas `8014` (model `12312`) and Bones to Peaches `8015` (model `12313`), both with Break in slot 1. The [Demon](https://wiki.darkan.org/Demon_lectern), [teak Demon](https://wiki.darkan.org/Teak_demon_lectern) and [mahogany Demon](https://wiki.darkan.org/Mahogany_demon_lectern) lists all include bananas. The existing Magic misc spell catalog supplies level 15, two earth, two water and one nature rune, and 25 Magic XP per tablet. Breaking it uses the ordinary and big bones supported by BonesConversion. Peaches appears on the mahogany list only. Crafting it remains pending a verified player unlock check.

Telescope space `15424` is at local `(5,7)`, rotation 2, shape 10. Placed objects `13656`–`13658` offer Observe and Remove. Their models `13135, 13136, 13134` match previews `8348`–`8350` respectively. Each requires one molten glass and two planks. The [wooden telescope](https://wiki.darkan.org/Wooden_telescope) uses oak at level 44 for 121 XP, [teak](https://wiki.darkan.org/Teak_telescope) requires 64 for 181 XP and [mahogany](https://wiki.darkan.org/Mahogany_telescope) requires 84 for 281 XP. The [Study table](https://wiki.darkan.org/Study#Telescope) lists 580 XP for mahogany. The dedicated page gives 281 in both the summary and recipe, consistent with two mahogany planks and one glass, so the catalog uses 281.

The [Study telescope notes](https://wiki.darkan.org/Study#Telescope) describe a wall blocking observation. The scene checks the adjacent plot on the same floor using the projected telescope tile. The implementation treats Garden and Formal Garden as open sky. That interpretation still needs live verification. An unobstructed view reports no visible stars while ShootingStarEvent lacks landing data.

Two `15425` markers at `(3,7)` and `(4,7)` form one bookcase slot. They share the Parlour's three build recipes, placed objects `13597`–`13599`, and flatpacks. One placement fills both anchors. Bookcase Search and statue progression remain open. [Study bookcase reference](https://wiki.darkan.org/Study#Bookcase)

### Study crystals

Crystal ball marker `15422` is at local tile `(5,4)` in the Study. It uses shape 10 and rotation 2. All three builds share the marker's 1×1 footprint, retain its rotation, and expose Remove in slot 5. Their item previews match the placed models. The elemental sphere and crystal of power have cache animation IDs `3580` and `3581`. Build recipes use the standard hammer and saw. [Period Construction recipes](https://wiki.darkan.org/Crystal_balls)

| Crystal | Preview | Placed | Model | Level | Materials | XP |
| --- | ---: | ---: | ---: | ---: | --- | ---: |
| Crystal ball | 8351 | 13659 | 12952 | 42 | 3 teak planks, 1 unpowered orb | 280 |
| Elemental sphere | 8352 | 13660 | 12951 | 54 | 3 teak planks, 1 unpowered orb, 1 gold leaf | 580 |
| Crystal of power | 8353 | 13661 | 12953 | 66 | 2 mahogany planks, 1 unpowered orb, 2 gold leaves | 890 |

Use an elemental staff from inventory on the installed crystal and choose a different element. All three crystals change basic staves for free. The sphere and crystal of power also change battlestaves for 100 destination runes. The crystal of power changes mystic staves for 1,000 destination runes. Each conversion keeps the original staff family and changes only the element. The cache confirms the rune and staff identities below. [Crystal ball use](https://wiki.darkan.org/Crystal_ball) [Elemental sphere use](https://wiki.darkan.org/Elemental_sphere) [Crystal of power use](https://wiki.darkan.org/Crystal_of_power)

| Element | Rune | Staff | Battlestaff | Mystic staff |
| --- | ---: | ---: | ---: | ---: |
| Air | 556 | 1381 | 1397 | 1405 |
| Water | 555 | 1383 | 1395 | 1403 |
| Earth | 557 | 1385 | 1399 | 1407 |
| Fire | 554 | 1387 | 1393 | 1401 |

### Study wall charts

The Study has four wall chart markers `15423` at local tiles `(0,1)`, `(1,7)`, `(6,7)`, and `(7,1)`. The markers use shape 5 with rotations 0, 1, 1, and 2. The placed definitions declare the wall decoration model under shape 4, as does the marker. In the cache, each preview shares its model with the corresponding placed object. The first object action is Study and the fifth is Remove. One build uses a hammer and saw and replaces all four markers while charging one recipe. Hagalaz reports a short description of the installed chart when studied. The original study animation and timing remain unverified. [Alchemical chart](https://wiki.darkan.org/Alchemical_chart) [Astronomical chart](https://wiki.darkan.org/Astronomical_chart) [Infernal chart](https://wiki.darkan.org/Infernal_chart)

| Chart | Preview | Placed | Model | Level | Bolts of cloth | XP |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| Alchemical | 8354 | 13662 | 12168 | 43 | 2 | 30 |
| Astronomical | 8355 | 13663 | 12169 | 63 | 3 | 45 |
| Infernal | 8356 | 13664 | 12170 | 83 | 4 | 60 |

### Skill Hall rune display cases

The ground-floor Skill Hall at `(233, 638, 0)` and upper Skill Hall at `(235, 638, 1)` both use marker `15386` at local tile `(0,6)`, shape 10, rotation 0. Both placed definitions use the preview's case model `12462` and add a distinct rune display model. The cases have Remove in slot 5. Preview `8278` also uses the case model, but the period room guides list two recipes and nearby object `13509` has no Remove action or case model. [Skill Hall recipe table](https://wiki.darkan.org/Skill_Hall#Rune_case)

| Case | Preview | Placed | Rune display model | Construction / Runecrafting levels | Runes | Construction XP |
| --- | ---: | ---: | ---: | --- | --- | ---: |
| Elemental | 8276 | 13507 | 12463 | 41 / 14 | Air, water, earth, fire | 190 |
| Advanced | 8277 | 13508 | 12464 | 41 / 44 | Body, cosmic, chaos, nature | 212 |

Both use a hammer, a saw, two teak planks, two molten glass, and one of each rune listed. Hagalaz awards 25 Runecrafting XP per build for either case, following the period knowledge base and the individual advanced case reference. The Darkan Skill Hall table lists 44 XP for the second case. [Period Skill Hall knowledge base](https://2011.rs/kb/construction_skill_hall) [Advanced case reference](https://wiki.darkan.org/Rune_case_2)

### Portal Chamber asset mappings

At `(233, 636, 0)`, the Portal Chamber has 2×1 portal markers `15406`, `15407`, and `15408` at local tiles `(0,3)`, `(3,7)`, and `(7,3)` with rotations 1, 2, and 3. The 2×2 centrepiece marker `15409` is at `(3,3)` with rotation 1. All four markers use shape 10. The unfocused frames expose Remove. Directed versions also expose Enter. The focus variants expose Direct-portal and the scrying pool also exposes Scry. [Period Portal Chamber guide](https://wiki.darkan.org/Portal_Chamber)

| Portal frame | Preview | Unfocused | Directed objects |
| --- | ---: | ---: | --- |
| Teak | 8328 | 13636 | 13615–13621 |
| Mahogany | 8329 | 13637 | 13622–13628 |
| Marble | 8330 | 13638 | 13629–13635 |

The directed object order is Varrock, Lumbridge, Falador, Camelot, Ardougne, Yanille, and Kharyrll in each range. The centrepiece previews `8331`–`8333` match models `13199`, `13200`, and `13192` on objects `13640`, `13641`, and `13639` respectively.

All three frame and focus tiers can be built through the standard Construction flow. Teak, mahogany, and marble frames cost three planks or blocks of the named material at levels 50, 65, and 80, with 270, 420, and 1,500 XP. The teleport focus costs two limestone bricks at level 50, the greater focus one marble block at level 65, and the scrying pool four marble blocks at level 80. They award 40, 500, and 2,000 XP respectively. [Period frame and focus recipes](https://wiki.darkan.org/Portal_Chamber)

An installed focus directs a frame in the same room to Varrock, Lumbridge, Falador, or Camelot in either house mode. Directing checks the Magic level from the existing spell catalog, spends 100 times the spell's rune quantities directly from inventory, and grants five times the spell's Magic XP. An existing assignment is retained when a frame is removed and rebuilt. Entering a directed portal uses the spell catalog's destination without a further rune charge. Ardougne, Yanille, and Kharyrll still require active quest completion checks. The current level-58 spell row points to `(2931,4711,0)`, so the Watchtower landing also needs verification. Scry needs a remote scene at the portal destination and a return to the house view. The current GameWorld camera messages point within the loaded scene, and `SendReleaseCamera` has no active packet. [Period directing rules](https://wiki.darkan.org/Portal_Chamber#Directing_a_portal)

### Costume Room asset mappings and storage

At `(238, 633, 0)`, the Costume Room has six build hotspots: cape rack `18810`, magic wardrobe `18811`, toy box `18812`, treasure chest `18813`, fancy dress box `18814`, and armour case `18815`. Each house may contain at most one Costume Room. All 25 recipes map to unnoted flatpacks (`9843`–`9867`) matching the six Costume Room workbench categories in CS2 `6315`.

| Hotspot | Marker | Placed (closed / open) | Previews | Flatpacks | Tiers / Capacities |
| --- | ---: | --- | --- | --- | --- |
| Cape rack | 18810 | `18766`–`18771` (always open) | `9817`–`9822` | `9843`–`9848` | 6 tiers (1, 2, 3, 4, 5, unlimited) |
| Fancy dress box | 18814 | `18772`/`18773`..`18776`/`18777` | `9823`–`9825` | `9865`–`9867` | 3 tiers (2, 4, unlimited) |
| Armour case | 18815 | `18778`/`18779`..`18782`/`18783` | `9826`–`9828` | `9859`–`9861` | 3 tiers (2, 4, unlimited) |
| Magic wardrobe | 18811 | `18784`/`18785`..`18796`/`18797` | `9829`–`9835` | `9852`–`9858` | 7 tiers (1–6, unlimited) |
| Toy box | 18812 | `18798`/`18799`..`18802`/`18803` | `9836`–`9838` | `9849`–`9851` | 3 tiers (2, 4, unlimited) |
| Treasure chest | 18813 | `18804`/`18805`..`18808`/`18809` | `9839`–`9841` | `9862`–`9864` | 3 tiers (2, 4, unlimited) |

Openable containers swap between their closed (`Open`/`Remove`) and open (`Search`/`Close`) definitions in-scene. Stored item IDs persist in `HouseFurnishing.StoredItemIds` through the existing Characters save transaction, and non-empty storage containers (and rooms containing them) cannot be removed until emptied. Hagalaz validates unnoted non-stackable equipment items (cape slot for cape racks, wearable/untradeable items for the other containers) pending a full per-set costume manifest. [Costume Room recipes](https://wiki.darkan.org/Costume_Room)

### Skill Hall and Quest Hall trophy furnishings

Both Skill Hall floors (`233,638,0` and `235,638,1`) include fishing trophy marker `15383` (mounted bass/swordfish/shark `13488`–`13490`, previews `8267`–`8269`), head trophy marker `15382` (crawling hand through KQ head `13481`–`13487`, previews `8260`–`8266`), armour display marker `15384` (mithril/adamant/rune armour `13491`–`13493`, previews `8270`–`8272`), and Castle Wars decorative armour marker `34255` (Basic `34256`, Detailed `34263`, and Intricate `34280`, previews `8273`–`8275`, requiring the matching Castle Wars decorative armour sets).

Both Quest Hall floors (`237,638,0` and `239,638,1`) include bookcase marker `15397` (sharing the Parlour bookcase recipes and flatpacks), portrait marker `15392` (`13510`–`13513`, previews `8285`–`8288`), landscape marker `15393` (`13514`–`13518`, previews `8289`–`8293`), sword marker `15395` (`13519`–`13521`, previews `8279`–`8281`), guild trophy marker `15394` (`13522`–`13524`, previews `8282`–`8284`), and map marker `15396` (`13525`–`13527`, previews `8294`–`8296`). Mounted Amulet of Glory (`13523`) exposes `Rub` and teleports to Edgeville, Karamja, Draynor Village, or Al Kharid with unlimited uses. [Skill Hall recipes](https://wiki.darkan.org/Skill_Hall) [Quest Hall recipes](https://wiki.darkan.org/Quest_Hall)

### Games Room, Combat Room, and Menagerie furnishings

In the Games Room (`237,636,0`), all five hotspots map to cache-verified placed objects: game space `15342` (Jester `13390`, Treasure Hunt `13379`, Hangman `13404`; previews `8159`–`8161`), prize chest `15343` (`13385`, `13387`, `13389`; previews `8165`–`8167`), attack stone `15344` (`13392`–`13394`; previews `8153`–`8155`), elemental balance `15345` (`13395`–`13397`; previews `8156`–`8158`), and ranging game `15346` (`13398`, `13400`, `13402`; previews `8162`–`8164`). All five fixtures respond to their primary actions; multiplayer minigame lobbies/scoring remain deferred as non-Construction minigame systems.

In the Combat Room (`235,636,0`), storage rack marker `15296` maps to Glove rack `13381`, Weapons rack `13382`, and Extra weapons rack `13383` (previews `8028`–`8030`), whose `Search` action dispenses boxing gloves (`7671`, `7673`), wooden sword (`7675`), wooden shield (`7676`), and pugel (`7679`) via the house supply menu, and wall decoration marker `15297` shares the three wall decoration tiers (`13607`, `13608`, `13606`). Multi-tile combat rings (`15277`–`15295`) and house PvP duel-ring combat rules remain deferred as non-Construction PvP minigame systems.

In the Menagerie (`239,634,0`), pet house marker `44909` supports the six-tier upgrade chain `44828`–`44833` (previews `15227`–`15232`), pet feeder marker `44910` supports the three-tier upgrade chain `44834`–`44836` (previews `15233`–`15235`), obelisk marker `44911` builds Mini obelisk `44837` (preview `15236`, restoring Summoning points via `Renew-points`), and habitat markers `44907`/`44908` support all five habitat styles: Garden (`44562`/`44563`, `15222`), Jungle (`44628`/`44629`, `15223`), Desert (`44694`/`44695`, `15224`), Polar (`44760`/`44761`, `15225`), and Volcanic (`44826`/`44827`, `15226`). Pet houses and pet feeders respond to `Store` and `Fill`; full follower-pet persistence and roaming AI remain deferred to the Summoning/pet system. [Games Room recipes](https://wiki.darkan.org/Games_Room) [Combat Room recipes](https://wiki.darkan.org/Combat_Room) [Menagerie recipes](https://wiki.darkan.org/Menagerie)
