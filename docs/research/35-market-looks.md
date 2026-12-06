# 35. Market looks: the market lot, the plaza stalls and their props (building looks, wave 1)

Research for the owner, 2026-12-06, the first family run through `docs/design/building-looks-process.md` (steps 2–5; step 6 is
the review page). Owner, 2026-12-06: the market "does not fit the theme anymore". Docs and Blender only: no game code, no
issues. **[unverified]** = could not be checked in a source; **[est]** = my guess, to tune on renders and in play.
Script and renders: `F:/GameDev-media/building-looks/market/` (`market.py`, `render-all.sh`, `out/`).

## Summary

- **Triage (civic audit, 2026-12-06): redo all three.** The village market is an orange tile roof on bare posts, the
  loudest roof on a thatch-and-turf green. The town market hall is a flat cream box with three black holes over a grey
  arcade. The stalls' candy-striped awnings in the bright accents read as a fairground, not a market. The plaza paving
  fits (#861).
- **What the code has:** the village has **no stalls**: its market is the Market lot alone (`Pieces.MarketHall`, a shed).
  Stalls exist only in a town: 3 to 5 on the plaza (`SimLayout.PlazaStalls`), or, in a town with no plaza, on the square's
  rim (`SimLayout.MarketStalls`). Both draw `Pieces.MarketStall` (PiecesTown.cs). `Pieces.Stall` (the small canopy stall)
  is only reached for a non-town stall, which the layout never places.
- **Proposal: 8 market-lot options and 4 stall options**, all from the house sets' own materials:
  - village, set A: a thatched booth on earthfast posts (**AV1**) or a market cross with trestles under canvas (AV2);
  - village, set C: a turf-roofed log market store with shutter counter (**CV1**) or two tarred plank booths on a plank walk (CV2);
  - town, set A: a timber market house on braced posts, close-studded and jettied, tile roof, bell louvre (**AT1**), or a
    stone arcade hall with a hipped slate roof and bell lantern (AT2);
  - town, set C: a falu-red board hall on white posts (**CT1**) or a row of three shutter booths under one shingle roof (CT2);
  - stalls: a timber booth under plain canvas with one dyed cloth (**AS1**), a shutter-board booth with a shingle pent
    roof (AS2), the same booth in falu red and white (CS1), a sailcloth tilt on a ridge pole (CS2).
- **Recommended:** the market lot **follows the box's lean** (like the tavern, `houseSet = st.Lean`); **AV1 / CV1** in the
  village and **AT1 / CT1** in the town (same plan for both sets: an open selling floor on posts, so the people's spots
  are the same in either). **One shared stall: AS1**, the canvas booth (the audit's direction; the colour comes from the
  goods and one muted cloth).
- **Cost:** the town halls are 1 300–2 000 triangles and the village ones 700–1 000 (today 125 village, 280 town); a stall 234 (today 189). One market per
  box, so about +1 700 triangles a box; the owner's phone rule (2026-12-06) applies: measure, slim only if it stutters.

## 1. What the market is now

| Piece | Code | What it draws | Tris (HouseBench-style count) |
|---|---|---|---|
| Market lot, village | `Pieces.MarketHall(town: false)` → `Shed` + `Crates` (Pieces.cs:1068) | 6 posts, a **terracotta** pitched roof, three crates | 125 |
| Market lot, town | `PiecesTown.TownMarketHall` (PiecesTown.cs:186) | a stone arcade (pillars, lintels), crates in the shade, a plaster hall with 3 lamp boxes, a terracotta gable, a bell turret | 280 |
| Plaza / rim stall (town) | `PiecesTown.MarketStall` (PiecesTown.cs:80) | a counter on legs (top 0.1 u), a striped front board, 4 posts, a 4-strip **striped awning** in an accent colour, crates behind | 189 |
| Goods | `StallProps.Goods` (#154) | produce, pots, loaves on the counter; a crate per stock level 0.14 u in front | per stock |
| Unused | `Pieces.Stall` | a 2-post canopy stall in a tunic colour | 82 |

Counts from the audit bench (`F:/GameDev-media/civic-audit/bench`, copied to `building-looks/market/bench`), which builds
the real `Pieces` code offline. The proposals are counted in Blender with houses.py's `MB` (no bottom faces); today's
stall ported to the same counter gives 179 against the bench's 189, so the two counts agree within about 5 %.

Where they stand (layout): the Market lot is 0.54–0.58 × 0.40–0.44 u (`Encyclopedia`), near the green. The plaza
(0.72 × 0.62) is placed beside the hall's door once the box is a town (`Settlement.EnsurePlaza`); its stalls stand by
`TownStalls.PlazaLocalSpots`, each a 0.30 × 0.22 footprint (`StallW`, `StallD`), counters facing in. Without a plaza,
up to `TownStalls` stalls stand on the square's rim on the market's side; the tester fix on `vs/919-tester-fixes`
(`SimLayout.StallFrontReach` = 0.175, `StallClearOfLots`) keeps their whole drawing, front crates included, off every
lot. The fix also moves the stock behind the counter inside the footprint.

## 2. References

### 2.1 Set A (north-west European village → market town)

| # | Reference | What it teaches at toy scale |
|---|---|---|
| A1 | **Market crosses**: Binham (Norfolk), on the village green; Dunster's Butter Cross; over 12 000 standing crosses were raised in England between the mid-10th and mid-16th c. ([English Heritage, Binham](https://english-heritage.org.uk/visit/places/binham-market-cross/history), [Dunster](https://www.english-heritage.org.uk/visit/places/butter-cross/history), [Wikipedia](https://en.wikipedia.org/wiki/Market_cross)) | A charter market is marked by a stone cross on steps on the green; the stalls are set up round it on market day. A tall thin silhouette that says "market place" without a building. Risk: reads as a churchyard cross. |
| A2 | **Ludgershall cross** scene: crowds round the market stalls, a friar preaching by the cross ([English Heritage](https://english-heritage.org.uk/visit/places/ludgershall-castle-and-cross/history-of-the-cross)) | The cross is a gathering point, not only a sign: steps to sit and stand on. |
| A3 | **Shutter-board shops**: the Horsham shop at Weald & Downland (front copied from a surviving shop at Lingfield); the lower shutter folds down to a stall-board, the upper one up as an awning; Burford's early shops were probably market stalls ([Weald & Downland](https://www.wealddown.co.uk/buildings/medieval-shop-from-horsham/), [buildinghistory.org](https://www.buildinghistory.org/buildings/shops.shtml), [VCH Explore, Burford](https://ihr-archive.github.io/vch-explore/node/12669.html)) | The medieval counter is a hinged board, propped on legs or brackets; the upper shutter is a short pent "awning" over it. At toy scale: a plank booth with a coloured board tilted out over a counter. |
| A4 | **Lavenham**, 15th-c. shop: the lower shutter propped on a trestle as counter or stall ([English Buildings blog](https://englishbuildings.blogspot.com/2017/02/lavenham-suffolk.html)) [secondary] | Same, confirming the trestle-propped board. |
| A5 | **Titchfield Market Hall**, c. 1620, at Weald & Downland: timber framed, the ground floor open for trading under cover, a meeting room above, a lock-up under the stair ([Weald & Downland](https://www.wealddown.co.uk/buildings/market-hall-from-titchfield/), [Britain Express](https://www.britainexpress.com/photo.htm?photo=5433)) | The town market hall is a timber house **lifted on posts**: dark open floor below, plastered and framed hall above. Reads as "hall" by the posts and the shade under it. |
| A6 | **Ledbury Market House**, begun 1617: the upper storey on tapered timber posts on stone plinths, 7 posts on the long sides and 3 at the ends, all with curved braces; herringbone panelling ([Wikipedia](https://en.wikipedia.org/wiki/Ledbury_Market_Hall), [Historic England](https://historicengland.org.uk/listing/the-list/list-entry/1349392)) | The braces at the post heads are the readable detail: a row of little arches made of timber. Stone pads under the posts (the A "established" rule). |
| A7 | **Thaxted Guildhall**, 1390–1410: the ground floor an open flagged market house under heavy beams on a great centre post, two jettied floors above ([Wikipedia](https://en.wikipedia.org/wiki/Thaxted_Guildhall)) | The jetty on a market house: the same cue as the A town homes, so the hall sits in their family. |
| A8 | **Stone market halls / butter crosses**: stone arcades with a room or roof over them, mostly 16th–17th c. ([Herefordshire Through Time, public buildings](https://htt.herefordshire.gov.uk/herefordshires-past/the-post-medieval-period/architecture/buildings-1500-1750/public-buildings), [Wikipedia, Buttercross](https://en.wikipedia.org/wiki/Buttercross)) | The later, stone version: arches, a hipped roof, a lantern. Matches the A town b (stone and slate). |
| A9 | **The Lendit fair**, miniature c. 1400 (a bishop blessing the fair at Saint-Denis) ([Bridgeman](https://bridgemanimages.com/de/french-school/bishop-blessing-the-annual-fair-of-la-foire-du-lendit-on-the-plains-of-st-denis-1400-miniature/miniature/asset/52371)) | Rows of booths with plain cloth tops [details unverified: not seen at full size]. Fair booths were undyed canvas or wood, not striped. |

### 2.2 Set C (Nordic)

| # | Reference | What it teaches at toy scale |
|---|---|---|
| C1 | **Skibotn market place** (Nord-Troms Museum): a market named from 1571, the biggest trading market of Nord-Troms in the 1800s; two market stores remain, unpainted log buildings with **turf roofs**, the only ones of their kind left from the old Nordkalotten markets ([UiT architecture guide](https://arkitekturguide.uit.no/files/show/5494), [Nord-Troms Museum](https://ntrm.no/skibotn/?lang=en), [Visit Lyngenfjord](https://www.visit-lyngenfjord.com/skibotn-market-place-nord-troms-museum)) | The C village market is a **turf-roofed log store**, the same family as the C turf hut. A shuttered front makes it a booth. |
| C2 | **Jokkmokk**: in 1602 the crown set up northern market sites; at Jokkmokk "a chapel, a parsonage and a row of market sheds" were built; the market has run since about 1605 ([Jokkmokks marknad](https://jokkmokksmarknad.se/en/history/)) | A **row of sheds under one roof** is a Nordic market building: the C town option CT2. |
| C3 | **Gammelstad church town** (Luleå): a trading settlement by the church, about 400 cottages and storehouses in rows round a late-medieval church, the market place beside it ([UNESCO](https://whc.unesco.org/document/163342), [Wikipedia](https://en.wikipedia.org/wiki/Gammelstad_Church_Town)) | Red-and-white board rows round a market; the colours of the C town (falu red, white trim) [colour of the cottages not confirmed in the sources]. |
| C4 | **Ribe**, market place 710–750: a plank road as the main street, 40–50 plots along it where traders set up stalls; a fifth of it reconstructed at Ribe VikingeCenter ([Ribe VikingeCenter](https://www.ribevikingecenter.dk/en/explore/the-marketplace)) | The plank walk and small plot booths: CV2. |
| C5 | **Lejre (Land of Legends)**: a reconstructed Viking market place (c. 900), with a yearly market of tents and stalls ([Sagnlandet](https://sagnlandet.dk/en/blog/2021/07/06/viking-market-in-sagnlandet-lejre/), [Wikipedia](https://en.wikipedia.org/wiki/Sagnlandet_Lejre)) | Tents and sailcloth over trestles: the light booth (CS2). |
| C6 | **Skansen Christmas market** (since 1903), red stalls round the square in the open-air museum's town quarter; Stortorget in Gamla Stan has red wooden stalls too ([Skansen](https://www.skansen.se/en/christmas-market), [Time Out](https://www.timeout.com/stockholm/things-to-do/best-christmas-markets-in-stockholm)) | The **red board booth with a pent roof** is the Swedish market stall people know: CS1 [modern and festive; not a period source]. |
| C7 | **Maihaugen** (Lillehammer): its town quarter round a market, with turf-roofed houses and shops elsewhere in the museum ([Maihaugen](https://eng.maihaugen.no/the-open-air-museum/the-town)) | Board town buildings with white trim face a market square: a board hall fits the C town street [no market building found there]. |

### 2.3 Games

| Game | What it does | Lesson |
|---|---|---|
| **Manor Lords** | The market is an open square where each household places its own stall; the stalls are tent and plank booths by goods type [unverified: from memory] | Each stall's goods tell what it sells; the booths themselves are plain |
| **Kingdom Come: Deliverance** | Town markets of plank booths with undyed or faded cloth tops [unverified: from memory] | The "medieval" look is undyed canvas and weathered wood; colour comes from the goods |
| **Foundation** | Market stalls in the village centre, cloth-topped [unverified] | Same |

### 2.4 Against the house references (research 24)

- **Village:** the houses' rules carry straight over: posts in the ground, a roof bigger than the walls (AV1's hip roof
  comes down to 0.2 u; CV1's turf comes down to 0.18 u), thatch or turf, no tile. No windows to light; the booth gets a
  hung horn lantern, the log store the C gable glint (owner, 2026-12-06).
- **Town A:** the timber market house (Ledbury, Titchfield, Thaxted) is the A town home (jettied, close-studded,
  terracotta) lifted on posts; the stone hall is the A town b (stone, slate, white windows, a bell lantern instead of a
  dormer).
- **Town C:** the board hall is the C town home (falu-red boards, white corners and windows, tile roof) lifted on white
  posts; the booth row is the C plank longhouse's roof (shingle, upturned ends, finials) over red boards.
- **Palette:** every colour is from houses.py `P` (Canvas toned with Loam for weathered canvas; the stall's one dyed
  cloth is a tunic colour mixed 35 % with Canvas). Nothing new and saturated; the stripes go.

## 3. Village and town; shared or per set

**Eras in the code:** the village has the Market lot only; the town has the Market lot, then the plaza with 3–5 stalls
(or the rim stalls without a plaza). So: a **village look** of the lot (its trestle counters and booth are the village's
stalls, drawn inside the lot: no new layout pieces), and a **town look** of the lot plus the **stall**.

**Recommendation:**
- **The Market lot follows the box's lean**, like the tavern (decisions 2026-12-04; `PieceKind.Tavern` passes
  `houseSet = st.Lean`). It is one building per box at the green: the box's set is the one it should speak.
- **One shared stall** (AS1). Three to five stalls stand together, so they should match each other, and a plain
  canvas booth reads right beside both sets' homes (renders §4). Per-set stalls (AS2 / CS1) are the alternative if the
  owner wants the C boxes redder.

## 4. Options

Renders: `F:/GameDev-media/building-looks/market/out/`. `lineup-*-noon|night.png` = each option alone at the game's
camera pitch (about 31°), on its lot outline (0.54 × 0.40) or stall footprint (0.30 × 0.22); `ctx-*` = in context,
A homes on the left, C homes on the right, the same era; `phone-*` = the context view at about 30 px per person.

| Set | Era | Option | One line | Tris | Image |
|---|---|---|---|---|---|
| A | village | **AV1** thatched booth | hipped old thatch on 6 earthfast posts, a hurdle back, trestle counters at the front, sacks and baskets, a horn lantern | 733 | `ctx-village-AV1-noon.png` |
| A | village | AV2 market cross | a stone cross on three octagonal steps, two trestles under canvas tilts, baskets, a lantern post | 691 | `ctx-village-AV2-noon.png` |
| C | village | **CV1** turf log store | a log store with a turf roof (Skibotn), a shutter counter and propped shutter, a fish rack, a barrel, gable glints | 800 | `ctx-village-CV1-noon.png` |
| C | village | CV2 plank booths | two tarred plank booths with shingle pent roofs and shutter counters on a plank walk, a fish rack | 972 | `ctx-village-CV2-noon.png` |
| A | town | **AT1** timber market house | open floor on braced posts on stone pads, close-studded jettied hall above, terracotta, bell louvre | 1 880 | `ctx-town-AT1-AS2-noon.png` |
| A | town | AT2 stone hall | three-arched stone arcade, stone upper floor with white windows, hipped slate roof, bell lantern | 1 326 | `ctx-town-AT2-AS1-noon.png` |
| C | town | **CT1** red hall on posts | open floor on white braced posts, falu-red board hall, white trim, tile roof, white bell turret with a shingle spire | 1 977 | `ctx-town-CT1-CS1-noon.png` |
| C | town | CT2 booth row | three shutter booths under one shingle roof, red boards, white trim, finials, two lanterns | 1 654 | `ctx-town-CT2-CS2-noon.png` |
| shared | town | **AS1** canvas booth | counter on legs, 4 posts, a plain weathered canvas tilt, one muted dyed cloth on the counter and the valance | 234 | `lineup-stalls-noon.png` (2nd) |
| A | town | AS2 shutter booth | plank ends, shingle pent roof, the upper shutter propped out in the stall's colour | 364 | `lineup-stalls-noon.png` (3rd) |
| C | town | CS1 red booth | AS2 in falu red with white posts and trim | 374 | `lineup-stalls-noon.png` (4th) |
| C | town | CS2 sailcloth tilt | a canvas A-tilt over a ridge pole on tarred posts, stockfish hung inside | 323 | `lineup-stalls-noon.png` (5th) |
| today | town | MarketStall | the striped awning (ported for the side-by-side) | 179 (189 in the bench) | `lineup-stalls-noon.png` (1st) |

Stall counts are the stall alone (no `StallProps` goods). All lots stay inside 0.54 × 0.40 (AT2's lanterns 1 mm past
the front edge, on the 0.40-deep lot only); all stalls inside x ±0.15, back ≤ 0.11, front ≤ 0.16 (the goods crates reach
0.175 as today).

## 5. People use it

Uses (people-and-things.md rows "Market" and "Market plaza (#862)"; animation-specs B84): the stallholder sets out at 8 h
(a crate from the **hall's door** to the counter, B84.a) and packs up at 16 h; minds the stall, haggles; shoppers browse
and buy (stop **0.12 u in front** of a counter, B84.b/c) and carry home; kids loiter at the fruit stall, play tag on an
oval inside the counters, **crawl under a counter** (B54.s); in the village, two market-goers stand in front of the lot
(SimLayout people: lot-local (−0.1, −d/2 − 0.1) and (0.12, −d/2 − 0.12)).

| Spot | Where (code) | Kept by |
|---|---|---|
| Counter top | 0.1 u (`MarketGeo.CounterTop`), 0.26 × 0.12 | every stall option; the village counters too |
| Under the counter, open at both ends | legs only below 0.085 (B54.s) | every stall option (the booth ends start at 0.13) |
| Stallholder | 0.09 behind the counter's middle (`MarketScenes.BehindCounter`) | every stall: the back is open, the stock stands at the ends (x ±0.11) |
| Shopper | 0.12 in front | every stall; AS2/CS1's propped shutter passes 0.02 over a doll's head |
| Hall door (crate carried from it) | Market lot `doorX/doorZ` | AT1, CT1: the open middle bay; AT2: the middle arch; **CT2: no door (flag)** |
| Village market-goers | in front of the lot | all four village options keep the front open |

**Flags:**
- **CT2 has no door**: the setting-out crate would come from the middle booth's counter, or the row needs a door at one
  end. Spot moves.
- **CV2's sellers** stand behind counters that are the booths' fronts: inside a closed booth they are hidden. They
  would stand at the booth's side on the plank walk. Spot moves.
- **Today's stall, not the options:** the fixed stock behind today's counter (`vs/919-tester-fixes`, the prism at
  x −0.03, y 0.086) stands where the stallholder stands (x 0, y 0.09; a doll is about 0.045 across). The options put
  the stock at the ends. And `StallProps`' level crates (y −0.14) stand where the shopper stops (−0.12); unchanged here.
- **New parts need their uses** (core rule): the market cross (AV2: kids sit on and jump off the steps; an elder
  speaks from them on market day); the bell (AT1, AT2, CT1: rung at 8 h to open the market); the propped shutter
  (AS2, CS1, CV1, CV2, CT2: propped up at the setting out, let down at the packing up, a natural addition to B84.a);
  the fish rack (CV1, CV2: fish hung up and taken down); the hall's upper room (AT1, CT1: lit on evenings, nobody seen;
  an existing gathering could use it later).

## 6. Questions for the owner

1. **Village market:** AV1 (thatched booth) for A boxes and CV1 (turf log store) for C boxes? *Recommended: yes.* They
   follow the house rules (roof bigger than the walls, posts in the ground, thatch or turf) and keep every spot. AV2's
   cross is the strongest "market" sign but reads close to a churchyard cross.
2. **Town market hall:** AT1 (timber market house) and CT1 (red hall on posts)? *Recommended: yes.* The same plan for both
   sets (an open floor on posts, a hall above), so one people layout; they match the town homes of each set.
3. **Stalls:** one shared canvas booth (AS1) in every box, or per set (AS2 shutter booth / CS1 red booth)?
   *Recommended: AS1, shared.* The audit's call, the smallest change (+45 tris), the counter as visible as today.
4. **Does the market follow the box's lean, like the tavern?** *Recommended: yes.*

## Sources

- English Heritage, [Binham Market Cross](https://english-heritage.org.uk/visit/places/binham-market-cross/history);
  [Dunster Butter Cross](https://www.english-heritage.org.uk/visit/places/butter-cross/history);
  [Ludgershall cross](https://english-heritage.org.uk/visit/places/ludgershall-castle-and-cross/history-of-the-cross)
- Wikipedia, [Market cross](https://en.wikipedia.org/wiki/Market_cross); [Buttercross](https://en.wikipedia.org/wiki/Buttercross);
  [Ledbury Market Hall](https://en.wikipedia.org/wiki/Ledbury_Market_Hall); [Thaxted Guildhall](https://en.wikipedia.org/wiki/Thaxted_Guildhall);
  [Gammelstad Church Town](https://en.wikipedia.org/wiki/Gammelstad_Church_Town); [Sagnlandet Lejre](https://en.wikipedia.org/wiki/Sagnlandet_Lejre)
- Historic England, [Market House, Ledbury](https://historicengland.org.uk/listing/the-list/list-entry/1349392)
- Weald & Downland Living Museum, [Horsham shop](https://www.wealddown.co.uk/buildings/medieval-shop-from-horsham/);
  [Titchfield Market Hall](https://www.wealddown.co.uk/buildings/market-hall-from-titchfield/); Britain Express,
  [Titchfield Market Hall photo](https://www.britainexpress.com/photo.htm?photo=5433)
- [buildinghistory.org, shops](https://www.buildinghistory.org/buildings/shops.shtml); [VCH Explore, Burford](https://ihr-archive.github.io/vch-explore/node/12669.html);
  [English Buildings, Lavenham](https://englishbuildings.blogspot.com/2017/02/lavenham-suffolk.html)
- Herefordshire Through Time, [public buildings 1500–1750](https://htt.herefordshire.gov.uk/herefordshires-past/the-post-medieval-period/architecture/buildings-1500-1750/public-buildings)
- Bridgeman Images, [the Lendit fair, c. 1400](https://bridgemanimages.com/de/french-school/bishop-blessing-the-annual-fair-of-la-foire-du-lendit-on-the-plains-of-st-denis-1400-miniature/miniature/asset/52371)
- UiT architecture guide, [Skibotn markedsplass](https://arkitekturguide.uit.no/files/show/5494); [Nord-Troms Museum, Skibotn](https://ntrm.no/skibotn/?lang=en);
  [Visit Lyngenfjord](https://www.visit-lyngenfjord.com/skibotn-market-place-nord-troms-museum)
- [Jokkmokks marknad, history](https://jokkmokksmarknad.se/en/history/)
- UNESCO, [Gammelstad documentation](https://whc.unesco.org/document/163342)
- Ribe VikingeCenter, [The Marketplace 710–750](https://www.ribevikingecenter.dk/en/explore/the-marketplace)
- Sagnlandet Lejre, [Viking market](https://sagnlandet.dk/en/blog/2021/07/06/viking-market-in-sagnlandet-lejre/)
- Skansen, [Christmas market](https://www.skansen.se/en/christmas-market); Time Out, [Stockholm Christmas markets](https://www.timeout.com/stockholm/things-to-do/best-christmas-markets-in-stockholm)
- Maihaugen, [the town](https://eng.maihaugen.no/the-open-air-museum/the-town)
- Code: `AquariumCiv/Assets/Game/View/Pieces.cs`, `PiecesTown.cs`, `SimLayout.cs`, `StallProps.cs`, `Beats/MarketScenes.cs`,
  `Sim/TownStalls.cs`, `Sim/Settle/Encyclopedia.cs`; civic audit bench `F:/GameDev-media/civic-audit/bench`
