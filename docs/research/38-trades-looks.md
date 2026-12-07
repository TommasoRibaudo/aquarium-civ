# 38. Trades looks: shop, bakery, guildhall, workshops, smithy (building looks)

Research for the owner, 2026-12-06, the trades family run through `docs/design/building-looks-process.md` (steps 1–5; step 6
is the review page). Owner, 2026-12-06: every building is redone to fit house sets A and C; the camp stays as it is. Docs and
Blender only: no game code, no issues. **[unverified]** = could not be checked in a source; **[est]** = my guess, to tune on
renders and in play.

Script and renders: `F:/GameDev-media/building-looks/trades/` (`trades.py`, `run.sh`, `out/`). The "now" pieces, the game's
own A and C homes and their triangle counts come from `trades/bench/` (the civic audit's offline bench, the real `Pieces`
code, writing each piece as a `.tri` file). Renders: the game's pitch (34°, `BoxCamera`), the yaw eased from 28° to 20° so a
row reads; noon and night; a phone-scale crop at ~30 px a person (`*-phone.png`, `*-phone-x2.png`).

## Summary

- **Triage (civic audit, owner agreed 2026-12-06).** Redo: the town **shop** and **bakery** (flat boxes, black holes, tile
  slabs). Tweak: the **guildhall** (terracotta spire on slate, flat upper storey, bright banners), the town **workshops**
  (plain cream towers, good yards), the **smithy** (slate in the village), the **village trade buildings** (tile or slate on
  old boxes). Fits, not touched: dyer, kiln, lumber mill and timber yard (#860), quarry, barn, shed, granary.
- **Shop and bakery are homes with a trade front.** Each option is one of the set's town homes, drawn by the home builder
  it already has, with the ground-floor front swapped for a trade front. Option 1 uses the town's first look (A: the jettied
  house; C: the falu-red board house). Option 2 uses the second look (A: stone and slate; C: stone and boards).
  - Shop: a wide opening whose lower shutter folds down as the **counter**, plus either a canvas awning (option 1) or the
    upper shutter propped out (A2) / a store window, name board and porch (C2).
  - Bakery: the hatch counter, the **loaf sign** and the **bench of loaves** in every option, plus either a separate
    bakehouse with its own oven and stack (option 1) or the oven built into the gable under a tall stack (option 2).
- **Recommended:**
  - Shop: **A1 / C1**, by the box's lean. The awning is what reads "shop" at phone scale.
  - Bakery: **A2 / C2**, by the box's lean. The tall oven stack is the bakery's silhouette and it stays inside the lot.
  - Guildhall: **tweak A, shared**. C stays optional.
  - Workshops: the set's frame or boards, per building.
  - Smithy: shared. **Shingle** in the village, coursed stone in the town.
  - Village trade buildings: the set's village home plus the trade, thatch (A) or shingles (C).
- **Cost.** A trade building costs what a home costs: shop or bakery 1 400–1 700 triangles, today 240–310; workshop
  1 130–1 500, today 410–710; guildhall 2 140, today 360; smithy 890–1 040, today 160–170. A town has one guildhall, one
  bakery, a few shops and three workshops, so the change adds about +8 000 triangles to a full town [est]. The owner's
  phone rule (2026-12-06) applies: measure first, and slim down only if it stutters.
- **People:** the anvil, tub, yard props, guildhall door and loaf bench keep their spots. **Two things move:** the
  bakery's door (B58.c's crust spot, read by `CampLife.BakeryDoor`) and the bench of loaves. The **shop counter is a new
  part**, so it needs its uses and a cheat under the core rule.

## 1. The audit rows

| Thing | Era | Verdict | What clashes | Direction | Shared / per building |
|---|---|---|---|---|---|
| Shop | town | redo (reuse) | flat box, black holes, tile slab, bright awning | the set's town home + fold-down shutter counter + canvas awning | per building, like homes |
| Bakery | town | redo (reuse) | the same flat box | the set's town home, keep the oven chimney, loaf sign, loaf bench | per building |
| Guildhall | town | tweak | terracotta spire vs slate; flat upper storey; bright banners | slate spire, braces, trimmed windows, muted banners | shared (C optional) |
| Weaver, tanner, cooper | town | tweak | plain cream towers (yards good) | trims, frame or boards, the set's roof | per building |
| Smithy | village, town | tweak | slate in the village | village shingle or thatch; town coursed stone and trims | shared |
| Village workshop, bakery, shop, guildhall | village (rare) | tweak | tile or slate on old boxes | thatch or shingles, or the set's village home | per building |

Rare means the economy builds them only at town sizes, so a village box seldom has them.

## 2. What is there now

| Piece | Code (dev) | Tris |
|---|---|---|
| Shop (town and village) | `Pieces.Shop` (Pieces.cs): the shared `House` + a tilted awning in a tunic colour + crates | 309 / 209 |
| Bakery, town | `PiecesTown.TownBakery`: plaster box, terracotta gable, brick stack, loaf sign over the door (left), loaf bench | 236 |
| Bakery, village | `House` with a terracotta roof | 166 |
| Guildhall, town | `PiecesTown.TownGuildhall`: stone ground floor, plaster upper storey with posts, slate gable, clock tower with a **terracotta** spire, two accent banners | 362 |
| Guildhall, village | `Pieces.Guildhall`: plinth, two-storey `House`, **slate** roof, banner pole | 306 |
| Workshop, town | `PiecesTown.TradeWorkshop`: two-storey `House` on the lot's left, the trade's yard at 1.25x on the right, a hanging sign | 408 / 424 / 706 (weaver, tanner, cooper) |
| Workshop, village | `House` with a thatch roof (slate in town), a shed, crates | 291 |
| Smithy | `Pieces.Smithy`: stone `House`, **slate** in both eras, a tall stone stack, an anvil on a stump, a tub | 170 / 160 |
| Homes, for scale | `DrawHouseLook`: A town 0 / 1, C town 0 / 1; A village 1, C village 1 | 1 252 / 1 451, 1 374 / 1 418; 910, 1 114 |

Lots (`Encyclopedia.cs`): shop 0.36–0.4 × 0.34–0.38, bakery 0.44–0.48 × 0.4–0.44, guildhall 0.5–0.54 × 0.44–0.5,
workshop and smithy 0.38–0.44 × 0.38–0.42. Homes get about 0.41 × 0.46.

## 3. References

### Set A (north-west Europe)

| Example | What it is | What it teaches at toy scale |
|---|---|---|
| Medieval shop from Horsham, Weald & Downland Living Museum ([museum](https://www.wealddown.co.uk/buildings/medieval-shop-from-horsham/)) | Late 15th c. jettied, timber-framed street shop. Goods were sold over a counter through a wide unglazed opening, closed at night by a heavy shutter. The front copies one at Lingfield | **One wide dark opening under the jetty, with a flat board in front, says "shop".** It is the A1 shopfront |
| Lavenham shopfronts, Suffolk ([English Buildings blog](https://englishbuildings.blogspot.com/2017/02/lavenham-suffolk.html)) | Paired shop shutters: the lower one drops onto a trestle as a counter, the upper one lifts as a canopy | The counter is a board that folds down. The lifted upper shutter gives a canopy line without canvas (A2). A blog, not a primary source; the canopy detail is [unverified] |
| *The shop within* (Architectural History, Cambridge) ([abstract](https://resolve.cambridge.org/core/journals/architectural-history/article/abs/shop-within-an-analysis-of-the-architectural-evidence-for-medieval-shops/870F1729B4647050A0643BFFE4F8C198)) | Survey of the building evidence for medieval shops | Background only (not read in full) |
| Newdigate Bakehouse, Weald & Downland ([museum](https://www.wealddown.co.uk/?p=18686)) | 17th c. light oak frame with a 19th c. brick bakehouse on its west wall, its oven rebuilt in brick | **Brick against a timber house marks the bakery.** That is option 1's bakehouse and option 2's brick oven stack |
| Hangleton cottage, Weald & Downland ([museum](https://www.wealddown.co.uk/?p=16403); research 24) | Reconstructed 13th–14th c. peasant house with an oven in the inner room | The village bakery can be a village home with an oven bump at one end (§6) |
| Lavenham Guildhall of Corpus Christi ([Wikipedia](https://en.wikipedia.org/wiki/Lavenham_Guildhall); [Historic England image](https://historicengland.org.uk/services-skills/education/educational-images/guildhall-market-place-lavenham-4358)) | c. 1529, jettied and close-studded, a gabled porch at the middle of the front | A big framed upper storey reads civic. The tweak's braced upper floor comes from here |
| Thaxted Guildhall, Essex ([Historic England 1112905](https://historicengland.org.uk/listing/the-list/list-entry/1112905); [Wikipedia](https://en.wikipedia.org/wiki/Thaxted_Guildhall)) | Late 14th–15th c. (dates differ); plastered frame; open arcaded market floor; jetties on three sides; **red plain-tile** hipped roof | A stacked, jettied silhouette. Its tile roof is why the guildhall stays a **town** building (research 24 §4.3: no tile in the village) |
| Michelstadt Rathaus, Hesse, 1484 ([IHK](https://www.ihk.de/darmstadt/produktmarken/standortpolitik/die-region/gemeindeinformationen/odenwald/staedte-gemeinden-odenwaldkreis/michelstadt-3377406)) | Half-timbered, corner turrets, a six-sided ridge turret with the council bell and clock | **The clock and bell make it a town hall.** Keep the tower and the clock, change only the spire's material |
| Alsfeld Rathaus, Hesse, 1512–16 ([KuLaDig](https://www.kuladig.de/Objektansicht/Drucken/O-62567-20130321-2)) | Stone arcade below, half-timbered upper floors, oriels with pointed caps | A stone ground floor under a framed upper floor, which is the tweak's split. Roof material [unverified] |
| Wernigerode Rathaus ([museum-digital](https://st.museum-digital.de/pdf/object/12000.pdf?lang=en)) | 15th c. half-timbered block, octagonal oriel towers, a ridge turret | A pointed cap over a framed hall. Slate is [unverified] |
| Smithy from Southwater, Weald & Downland ([museum](https://www.wealddown.co.uk/buildings/smithy-from-southwater/)) | c. 1850, stone and brick forge, timber walls clad in offcut boards, a mixed tile roof, a paved shoeing apron in front | A brick or stone hearth mass against board walls, and a work apron in front. The village smithy's rubble footing under boards comes from here. Its tile roof is a town material, so the village gets shingles |

### Set C (Nordic)

| Example | What it is | What it teaches at toy scale |
|---|---|---|
| Handelsboden, Gamla Linköping ([Visit Linköping](https://visitlinkoping.se/en/see-and-do/cocosbollsboden)) | A relocated wooden shop selling over the counter, one of about 90 buildings | A plain wooden house with a counter and a sign reads as a shop (C1). Colour and roof [unverified] |
| Merchant's House shop (1864), Den Gamle By, Aarhus ([VisitDenmark](https://www.visitdenmark.com/denmark/plan-your-trip/museum-shop-merchants-house-gdk943612)) | A general store selling everything from timber to porcelain; farmers traded butter there | The country store (C2): a long name board, a window display, a porch. The look is [unverified] |
| Bakehouse from Åflo (Jämtland), Skansen ([Skansen](https://www.skansen.se/en/see-and-do/open-air-museum/houses-and-farmsteads/bakehouse/)) | 19th c. log building, entered from the gable, with a large oven heated for days | **A squat log hut beside the house** (C1's bagarstuga). A whitewashed masonry chimney is the usual Nordic oven stack [unverified for this building] |
| Smithy, Skansen ([Skansen](https://www.skansen.se/en/see-and-do/open-air-museum/houses-and-farmsteads/smithy/)); Gaukstad smithy, Maihaugen ([Maihaugen](https://eng.maihaugen.no/what-s-on/workshops)) | Farm smithies making locks, hinges and latches | One small shared smithy serves both sets. Their looks are [unverified] |
| Rauma Old Town Hall, Finland, 1776 ([Wikipedia](https://en.wikipedia.org/wiki/Rauma_Old_Town_Hall)) | Two storeys and a clock tower | A Nordic town hall also has a clock tower, so the C variant keeps the tower. Colour and roof [unverified] |
| Falu red ([Wikipedia](https://en.wikipedia.org/wiki/Falu_red)) | The copper-mine pigment on Swedish board houses, with white trim | The C variant's upper storey and the C workshop walls, the same red as the C homes (`P.FaluRed`) |

No sourced red-board guild or meeting house was found (Skansen's gillestuga and Swedish sockenstugor are [unverified]).
Games, from memory [unverified]: Manor Lords shows a bakery's brick oven and chimney. Foundation puts each trade's tools
outside its building, which is what our workshop yards already do.

### Compared with the house references (research 24, #894, #895)

- **Shop and bakery are the town homes.** Same walls, roofs and palette (jettied plaster under terracotta, stone under
  slate; falu-red boards under terracotta, stone and ochre boards under slate). The trade shows only at the ground floor
  and the chimney, and that is how real shops looked: a house with an opening.
- **The village rule holds.** The village trade buildings get the village homes' thatch (A) or shingles (C). Tile and
  slate appear only in the town (research 24 §4.3).
- **Colour.** The canvas awnings and banners use `Canvas` mixed 45 % toward one tunic colour, not the bright accents. The
  goods supply the colour, as for the stalls (research 35).

## 4. Shared or per building

| Thing | Recommendation | Why |
|---|---|---|
| Shop, bakery | **Per building, by the box's lean** (`houseSet = st.Lean`, like the tavern) [est] | They are homes with a trade front; a shop in the other set from its street looks like a mistake |
| Workshops | Per building, by the lean | Same reason; the yard is shared |
| Guildhall | **Shared (set A tweak)**; the C variant optional | One per town, a civic landmark like the church. A stone and slate hall with a clock tower sits well beside C's stone-and-boards homes too (see `guildhall-noon-lab.png`) |
| Smithy | Shared | One forge reads the same in either set: rubble, boards, a stone stack |
| Village trade buildings | Per building, by the lean | They *are* the village homes plus a prop |

**Two looks?** Homes have two looks per era. The shop and bakery could take option 1 as look 0 and option 2 as look 1,
upgrading with the centre (#893). That doubles the port, so it is a question (Q1), not the recommendation.

## 5. The options (Blender)

All are drawn in the game's units, fitted to the lot the way `FitHouse` fits a home (one scale k ≤ 0.85, no squeeze here
[est]). Triangles are counted like HouseBench's (houses.py's counts were within 3 % of the ports).

| Thing | Set | Era | Option | One line | Tris (now) | Image |
|---|---|---|---|---|---|---|
| Shop | A | town | **A1** | jettied home; wide opening, fold-down counter with goods, striped canvas awning under the jetty | 1 437 (309) | `shopA-noon-lab.png` |
| Shop | A | town | A2 | stone and slate home; stone-trimmed opening, both shutters open (counter below, propped canopy above), scales sign | 1 465 (309) | `shopA-noon-lab.png` |
| Shop | C | town | **C1** | falu-red boards; white-trimmed opening, counter, green-and-canvas awning | 1 507 (309) | `shopC-noon-lab.png` |
| Shop | C | town | C2 | stone and boards; white store window with its shutter down as the counter, a name board, a slate porch with a bench | 1 545 (309) | `shopC-noon-lab.png` |
| Bakery | A | town | A1 | jettied home + a low stone bakehouse at its side (oven dome, brick stack, faggots); hatch counter, loaf sign, bench | 1 719 (236) | `bakeryA-noon-lab.png` |
| Bakery | A | town | **A2** | stone and slate home; the oven in the right gable (brick oven base, dome, slate weathering, a tall brick stack); hatch, sign, bench | 1 408 (236) | `bakeryA-noon-lab.png` |
| Bakery | C | town | C1 | falu-red home + a log bagarstuga with a whitewashed oven chimney; hatch, sign, bench | 1 517 (236) | `bakeryC-noon-lab.png` |
| Bakery | C | town | **C2** | stone and boards home; a broad whitewashed oven stack up the gable, the oven's bulge at its foot; hatch, sign, bench | 1 418 (236) | `bakeryC-noon-lab.png` |
| Guildhall | shared | town | **tweak A** | same massing; coursed stone and quoins, braced framed upper storey, trimmed windows, **slate spire**, gilded clock ring, muted banners | 2 140 (362) | `guildhall-noon-lab.png` |
| Guildhall | C | town | option | the same with a falu-red board upper storey and red belfry posts | 2 350 (362) | `guildhall-noon-lab.png` |
| Weaver / tanner / cooper | A | town | tweak | stone footing, framed ground floor, jettied braced upper floor, glazed windows, banded terracotta (tanner slate), brick chimney; the yard unchanged | 1 202 / 1 218 / 1 500 (408 / 424 / 706) | `workshops-noon-lab.png` |
| Weaver / cooper | C | town | tweak | falu-red boards, white corners and trim, white windows; yard unchanged | 1 132 / 1 430 | `workshops-noon-lab.png` |
| Smithy | shared | village | **shingle** | rubble footing, tarred boards, wide forge door with the hearth's glow, stone stack where it was, shingle roof | 892 (170) | `smithy-noon-lab.png` |
| Smithy | shared | village | thatch | the same under thatch with a ridge roll | 756 (170) | `smithy-noon-lab.png` |
| Smithy | shared | town | tweak | coursed stone, quoins, stone-trimmed forge door and windows, banded slate, a coursed stone stack, horseshoe sign | 1 044 (160) | `smithy-noon-lab.png` |
| Village workshop | A / C | village | tweak (reuse) | the set's village home + an open shed (thatch / shingles) with a bench and woodpile, crates | 1 078 / 1 262 (291) | `vilB-noon-lab.png` (before: `vilA-noon-lab.png`) |
| Village bakery | A / C | village | tweak (reuse) | the village home + an oven bulge and stack at the gable, loaf sign, bench | 1 218 / 1 402 (166) | `vilB-noon-lab.png` |
| Village shop | A / C | village | tweak (reuse) | the village home + a counter under the front window with a little thatch / shingle hood, crates | 1 071 / 1 255 (209) | `vilB-noon-lab.png` |
| Village guildhall | A / C | village | tweak | the village tavern's hall body (A: framed daub under hipped thatch; C: plank hall under shingles with finials) without the ale stake, with a banner pole and a bench | 604 / 1 170 (306) | `vilB-noon-lab.png` |

**Read from the renders:**

- **Shop.** At phone scale the awning shapes (A1, C1) read as "shop" at once. A2's propped shutter and C2's store window
  read as "a house with something on the front".
- **Bakery.** The tall oven stack (A2, C2) reads from far away, like today's. In A1 and C1 the bakehouse half-hides behind
  the house, and the wider plan shrinks the house to fit the lot. The night renders show the oven glow in every option.
- **The shop draws smaller than the homes.** A shop lot is about 0.38 × 0.36; a home lot is 0.41 × 0.46. With the same
  fit, the shop draws at k ≈ 0.73 against the homes' 0.85, about 15 % smaller. The awning still reads (Q2).
- **The village trade buildings draw small for the same reason.** The shed, oven and counter widen the plan. They are
  rare, so this is noted, not asked.

## 6. How the shop and bakery reuse the home builders

The game already draws both sets' homes from one dispatch: `Pieces.DrawHouseLook(mb, set, era, look, tavern, w, d, seed)`
in `View/PiecesHouseLooks.cs`.

| Option | Set A builder (PiecesHouseLooks.cs) | Set C builder (PiecesHouseSetC.cs) | houses.py original |
|---|---|---|---|
| shop / bakery option 1 | `T1Jetty(HouseKit)` (`ADesign.Jetty`, `SizeOf`, `FitHouse`) | `SetCHouse.Boards(w, d)` | `t1_jetty`, `c_t1_boards` |
| shop / bakery option 2 | `T2Stone(HouseKit)` (`ADesign.Stone`) | `SetCHouse.StoneBoards(w, d)` | `t2_stone`, `c_t2_stoneboards` |
| village trades | `V2Frame` | `SetCHouse.Plank` | `v2_frame`, `c_v2_plank` |
| village guildhall | `TavernV` body | `SetCHouse.MeadHall` body | `tavern_v`, `c_tavern_v` |

The port I propose [est]:

1. A `HouseTrade` argument (None, Shop, Bakery) on `DrawHouseLook`. The four town builders skip the ground-floor window
   or door that the trade front replaces, and call shared kit parts.
2. The shared kit parts: `Shopfront` (opening, shelf, counter with brackets and goods, awning or propped shutter),
   `OvenStack` / `Bakehouse`, `LoafSign`, `LoafBench`.
3. The shop opening is a `MeshBuilder.Window` (dark by day, lit at night, #896), so the shop glows like a home. In the
   renders it stays dark at night.
4. A `TradeFace` like `HomeLookFace` / `SetCFace` gives CampLife the door, counter and bench spots.
5. `TownBakery`'s old numbers go, and `CampLife.BakeryDoor` reads `TradeFace`.
6. HouseBench and `HouseLookFitTests` cover the new pieces: nothing past the lot, and a window or detail facing the camera.

The tweaks keep their builders and change their materials: `TownGuildhall`, `TradeWorkshop` (its house becomes the narrow
frame or board house; its yard code stays), `Pieces.Smithy`, and the village branches in `Pieces.Draw`.

## 7. People use it (people-and-things.md)

| Thing | Uses today (people-and-things.md, Life) | Spot | Kept in every option? |
|---|---|---|---|
| Bakery | W knead; **L B58.c kids wait at the door for a crust** (town mornings; `CampLife.TryCrust` → `BakeryDoor`) | door: TownBakery's front **left** (x = −0.22·hw); loaf bench front right | **Moves.** In every option the door is on the front **right** (about +0.06·w to +0.08·w in the lot) and the hatch counter is on the left. The bench sits in front of the middle and left. `BakeryDoor` must read the new door; B58.c's clip framing needs a recheck. The bench keeps its job (loaves out front) |
| Shop | Market: "L shop"; the plaza (#862): new shops face it; `SquareFrontage` lines shops on the squares | the lot's door (sim `doorX/doorZ`, front middle + 0.07) | The door is kept (front right, inside the front strip). **New part: the counter.** Per the core rule it needs uses and a cheat (§7.1) |
| Guildhall | L meeting (`PlaceKind.Guildhall`) | the tower door, front middle | **Kept**: same massing, the door at the tower's foot |
| Workshops (weaver, tanner, cooper) | W weave, tan, cooper at the yard | the yard props (TradeYard, unchanged), the hanging sign at the front left | **Kept**: the yard is the same code; the house keeps TradeWorkshop's footprint and the door near its right |
| Smithy | W hammer (`ActivityKind.Hammer` at `PlaceKind.Smithy`); L B58.a "kids watch the sparks" is **blocked** (#695: no ore, so no smithy in a living box) | anvil (−0.15·w, −0.36·d), tub 0.12 to its right, stack (0.28·w, 0.1) | **Kept**: the same numbers. The new forge door with its glow sits behind the anvil, where the sparks beat would look |
| Village workshop | W saw, stack wood (`ShapingAnswers`) | front and side | Kept (the shed moves to the right side) |
| Village bakery, shop, guildhall | none of their own (the crust beat is town only) | the door | Kept |

### 7.1 The shop counter's uses (proposal; spec and sign-off before it merges)

- **W:** the shopkeeper lets the counter down at 8 h and puts it up at 16 h, the stalls' hours (#862).
- **W:** a customer is served over the counter (1 buy in 4 shown, like the stalls).
- **L:** a neighbour leans on the counter to talk.
- **L:** kids eye the goods and are shooed off (the fruit-stall beat reused).
- **Cheats:** "Shop counters: down / up" and "A buy at a shop now".
- **Spec:** a B-number in `animation-specs.md`. Mostly the stall beats moved to a wall.

The bench under C2's porch and the bench of loaves are places to sit (a grown-up sits). The awning is shade for a
chat on hot days [est].

## 8. Questions for the owner

1. **Which shop and which bakery?** Recommended: **shop A1 / C1** (the awning reads at phone scale) and **bakery A2 / C2**
   (the tall oven stack reads and stays in the lot), each by the box's lean. Alternative: give them two looks like the
   homes (option 1 → option 2 as the centre upgrades), at about twice the port.
2. **The shop draws about 15 % smaller than the homes beside it** (its lot is smaller). Recommended: **keep the lot**. The
   awning carries it, and changing lot sizes touches placement and frontage (#861).
3. **Guildhall: shared A, or a C variant in C-leaning boxes?** Recommended: **shared A** (slate spire, braced frame, coursed
   stone). It sits well beside C's stone-and-boards homes. The red C variant is cheap to add later.
4. **Village smithy roof: shingle or thatch?** Recommended: **shingle**. It is less of a fire risk over a forge, it matches
   the C village homes, and it is still a village material.
