# 37. Mill looks: the windmill, the watermill and the weir (building looks, wave 1)

Research for the owner, 2026-12-06, by the standard process (`docs/design/building-looks-process.md`, steps 2–6). Docs and
Blender only: no game code, no issues. **[unverified]** = not checked in a source; **[est]** = my guess, to tune on renders.
Script and renders: `F:/GameDev-media/building-looks/mills/` (`mills.py` imports `houses.py`'s helpers; `render-all.sh`
renders everything into `out/`; `bench/` counts the current pieces' triangles).

## Summary

- **Triage (civic audit, 2026-12-06):** village windmill **redo** (a whitewashed tower with a thatch cone: a Mediterranean
  tower mill, not the post mill the code calls it, and nearly the town mill's shape); town tower mill **tweak** (the
  terracotta cone cap is the odd part; give it a boarded or shingle cap and stone course lines); watermill **tweak** (village:
  slate → thatch or shingle; town: flat plaster → trims and a frame); weir **fits** (stakes and wattle, approved in P9).
- **The ladder that history gives, and that fits the houses:** a **post mill** in the village (a boarded body on a timber
  trestle, a ladder and a tail pole at the back: the first European windmill, 1180s on) → a **smock mill** (a boarded
  octagon on a stone foot, a turning cap, a stage) or a **tower mill** in the town. Old = timber on posts, the whole mill
  turned by hand; established = a fixed body on stone, only the cap turns. It is the house ladder's rule (posts in the
  ground → stone footing) applied to the mill.
- **Shared design, skin by the box's lean.** A post mill and an Öland *stubbkvarn* are the same machine; the sets differ in
  colour and roof, not in shape. One mesh per look, the board and roof colours by the lean (like the taverns' sets, but
  cheaper): A pale weathered oak and a tarred roof / a tarred smock; C tarred boards and shingles with crossed finials /
  a falu red smock with white corners. The audit reached the same conclusion independently.
- **Recommended:** village **option 1, the open-trestle post mill** (it reads as "old" and "not a house" at once, and the
  see-through trestle keeps the miller visible); town **option 1, the smock mill with a low stage** (a clear step up,
  the stage gives the miller a place to stand by the sails). Option 2 (a roundhouse post mill → the stone tower with a
  shingle cap) is the cheaper port that keeps today's town tower almost as it is, i.e. the audit's "tweak".
- **The sails keep turning as today**, on their own mesh about the same axis. The town hub is unchanged (`TowerHub`
  (0, 0.69, -0.15)); the village hub rises from 0.54 to **0.62** (`WindmillHub` (0, 0.62, -0.13)) because the post mill's
  body stands on a trestle; sail lengths 0.4 and 0.5 as today. The new sail mesh adds a hemlath and lattice bars.
- **Watermill:** one per set, both town looks (the watermill only stands as the town's answer to the channel shaping, and
  `people-and-things.md` notes no living box can contain one today). A: an undershot wheel against a stone-and-tarred-board
  mill house with a peg-tile roof and a sack hoist; C: the Nordic *kvern* on stone legs over the stream, falu red boards,
  a turf roof, a chute onto a horizontal wheel under the floor.

## 1. Triage

| Piece | Code | Audit row | What clashes |
|---|---|---|---|
| Village windmill (`Pieces.Windmill`, `PieceKind.Windmill`, village era) | an 8-sided plaster prism 0.56 tall, a thatch cone, a door, one window, 4 sails (`WindmillSails`) | **redo** | cream render tower = later and southern; same silhouette as the town's |
| Town windmill (`PiecesTown.TowerMill`) | an 8-sided stone tower 0.66, a timber gallery at 0.38, a timber drum and terracotta cone cap, 2 lit windows, 4 lattice sails (`TowerSails`) | **tweak** | the terracotta cone cap; otherwise reads right |
| Village watermill (`Pieces.Watermill`) | the shared `House` in stone with a slate roof, a 10-sided wheel on the back | **tweak** | slate in a village (research 24 §4.3: thatch or shingle only) |
| Town watermill (`PiecesTown.TownWatermill`) | a two-storey stone `House`, slate, a 12-paddle wheel on the right gable, a flume | **tweak** | flat plaster box, no trims or frame |
| Weir (`PiecesWeir.Weir`) | stakes and wattle in a V, a basket trap | **fits** | nothing |

Current renders: `F:/GameDev-media/civic-audit/windmill.png`, `windmill-town.png`, `watermill-weir.png`.

## 2. When the mills appear (code)

| Thing | When | Era look | Where |
|---|---|---|---|
| Windmill | the village's 5th civic want, at **12 people**, once per box (`SimCore.cs:204`); or the village's answer to the channel shaping (`SimCore.Nudges.cs:169`) | camp replay: a granary; **village: post mill; town: tower mill** (`Pieces.cs:54-58`). The look follows the lot's era (`SimLayout.Fill(eraOf)`), so the mill changes at the era wave | lot 0.36 × 0.36 (`Encyclopedia.cs:124`), away from forest (`Placer.cs:723`) |
| Sails | always turning, by the wind (`WindView`, `WindDrift`: a round in about 4 s at the briskest) | `WindView.Pose` turns a separate mesh (`WindmillSails` / `TowerSails`) about the era's hub; the chunks leave them out (`Pieces.LiveSails`) | — |
| Miller | the village's role (`SimCore.Roles.cs:67`), at the mill in the morning with sacks (`LifePlanner.Work.cs:446`: `MillWork`, sacks to the market) | — | the lot's door (`PlaceOf` → `doorX/doorZ`) |
| Watermill | **town only**: a workshop answering the channel shaping becomes `LotKind.Watermill` (`Settlement.KindFor`) | `Pieces.Watermill` is drawn only for a village-era lot, which no normal path makes [est from the code]; the town draws `TownWatermill` | lot 0.44–0.48 × 0.38–0.42 by the water |
| Weir | once per box, village or town, a canal and placed fish (#432) | one look | an open lot on the canal's mouth |

So the windmill has **two looks, village and town**, and a box sees both (the mill is rebuilt at the era wave). The
watermill has **one look that matters (town)**.

## 3. References

### 3.1 Set A (north-west European medieval → early modern)

| # | Reference | What it teaches at toy scale | Source |
|---|---|---|---|
| A1 | **The first windmills are post mills**, documented in England from 1185 (Weedley, Yorkshire) and 1191; the earliest were "sunken" (the post buried in a mound), then a timber trestle replaced the mound | the oldest look is the *open* trestle: four quarter bars, crosstrees on piers; the body is a boarded box | [Windmill (Wikipedia)](https://en.wikipedia.org/wiki/Windmill); [Post mill (Wikipedia)](https://en.wikipedia.org/wiki/Post_mill); [Buckinghamshire HER](https://heritageportal.buckinghamshire.gov.uk/theme/tbc834) |
| A2 | **The tail pole:** early post mills (and early tower-mill caps) were turned into the wind by hand with a long tail pole down to the ground | a diagonal pole at the back is the post mill's signature after the sails; it can be a use (pushing the mill round) | [Britannica, windmill](https://britannica.com/technology/windmill) |
| A3 | **The post mill lasted ~700 years**: new ones built into the 19th c. (dendro-dated timbers) | a post mill is right for the whole village era, not only its first years | [Bridge et al., UCL](https://discovery.ucl.ac.uk/10186932/1/What%20do%20dendrochronology%20and%20other%20timber-dating%20methods%20tell%20us%20about%20the%20history%20of%20english%20post%20mills%20.pdf); [Construction History 2023](https://www.informahealthcare.com/doi/abs/10.1080/03055477.2023.2253459) |
| A4 | **Danzey Green post mill**, Avoncroft Museum (c. 1790–1830, re-erected 1969–71): a boarded body on a brick **roundhouse** that encloses the trestle | option 2: the roundhouse makes a sturdier, lower silhouette and a ground-floor door, but hides the trestle | [Historic England listing](https://historicengland.org.uk/listing/the-list/list-entry/1296792); [Avoncroft PDF](https://avoncroft.org.uk/wp-content/uploads/2020/10/Windmill-information-1.pdf) |
| A5 | **Smock mills** (Netherlands from the 16th c., then England and Denmark): a tapering boarded octagon on a brick or stone base, only the cap turns; the Arnhem open-air museum smock (re-erected 1960) | the town step: taller, a fixed body, the cap and a stage; boards keep it in the timber family of the A town houses | [Arnhem smock mill (Wikipedia)](https://en.wikipedia.org/wiki/Arnhem_smock_mill_(1960)); [Smock mill (Wikiwand)](https://wikiwand.com/en/articles/smock_mill) |
| A6 | **Watermills were everywhere**: Domesday counts about 5,600–6,100 in England (1086), 10,000–15,000 by 1300; later medieval mills were "small buildings containing a single pair of millstones driven by a vertical waterwheel" | an A watermill is a modest house with one wheel, not a big industrial block | [Mills Archive, medieval milling](https://new.millsarchive.org/from-quern-to-computer-the-history-of-flour-milling/7); [Mills Archive, early medieval](https://new.millsarchive.org/from-quern-to-computer-the-history-of-flour-milling/6) |
| A7 | Undershot wheels on a leat beside the mill house; the sack hoist's hood (lucam) on the front [general knowledge, unverified for a specific site] | a face-on wheel and a lucam say "mill" at 30 px; the wheel turned edge-on does not | — |

### 3.2 Set C (Nordic)

| # | Reference | What it teaches at toy scale | Source |
|---|---|---|---|
| C1 | **Öland's stubbkvarnar** (stump or pole mills): the mill house rests on a big stump and turns as a whole to face the wind; about 2,000 at the peak, 351 left in 2008 | the same machine as A1: the C post mill is a skin, not a new shape | [Öland mills (oland.se)](https://www.oland.se/en/culture-and-history/oland-mills); [Allt på Öland](https://alltpaoland.se/en/articles/vaderkvarnar/) |
| C2 | **Störlinge mill row**, Öland's longest preserved row; the **red post mill of Mörbylånga** | unpainted grey-brown or falu red bodies; small and squat; a row of them reads as a landscape | [Störlinge](https://en.oland.se/kvarnrad-i-storlinge); [Mörbylånga red post mill](https://www.waymarking.com/waymarks/wm1CCE3_Rd_plkvarn_i_Mrbylnga_Red_post_mill_of_Mrbylnga_land_Sweden) |
| C3 | **Dutch mills on Öland** (from the mid-1800s, about 30 by 1900) | the town step for C too: post mill → smock ("holländare") | [Öland mills](https://en.oland.se/kultur-och-historia/olandska-kvarnar) |
| C4 | **Frilandsmuseet** (Lyngby, Denmark): the Karlstrup post mill (1662) and the Fuglevad smock mill (1832), the only building of the museum on its original site | both rungs of the ladder side by side in one Nordic museum; the post mill is centuries older | [Karlstrup Windmill](https://www.wikiwand.com/en/articles/Karlstrup_Windmill); [List of windmills in Denmark](https://en.wikipedia.org/wiki/List_of_windmills_in_Denmark) |
| C5 | **Bunge museum**, Gotland: several windmills including an octagonal mill built log-cabin style and a six-sailed sawmill | a log-built octagon is a possible C variant; not used | [Hampshire Mills Group newsletter](https://hampshiremills.org/Newsletters/137%20Summer%2022%20Newsletter/137%20Page%202.htm); [Bunge museum](https://www.bungemuseet.se/en/) |
| C6 | **The horizontal watermill ("Norse mill", *kvern*, Swedish *skvaltkvarn*)**: a small house over the stream, a chute onto a horizontal wheel under the floor | the C watermill: a house on legs over water, a slanting chute; no big wheel to read, so the chute and the water under the house must carry it | [A day among Norse horizontal mills](https://www.fhithich.uk/2025/05/15/a-day-among-norse-horizontal-mills/); [Milling in 19th-c. Norway (Mills Archive)](https://new.millsarchive.org/2020/05/22/milling-in-19th-century-norway); [Skvaltkvarnen i Axtorna](https://falkenberg.se/en/se-gora/sevardheter/byggnader-kulturmiljoer/skvaltkvarnen-i-axtorna/) |
| C7 | **Stiklestad folk museum's mill**: the mill house on posts in the stream with a **turf roof**; Dounby click mill (Orkney, c. 1823): dry stone and turf | turf on a mill house is period-right for C and ties it to the C turf hut | [Stiklestad, kverna](https://stiklestad.no/en/omrade/folkemuseet/kverna/); [Canmore, Dounby](https://canmore.org.uk/site/2269); [Sod roof (Wikipedia)](https://en.wikipedia.org/wiki/Sod_roof) |

### 3.3 Games (from memory, all [unverified])

- **Manor Lords:** the windmill is a post mill on a trestle; reads well from the strategy camera because of the dark body
  over the open legs.
- **Foundation:** the windmill is a tower with a thatched cap and big lattice sails, the tallest thing in the village.
- **Dorfromantik:** windmills as landmarks, sails turning; read by silhouette alone.

### 3.4 What reads at toy scale (about 30 px a person)

1. **The sails and their turn** carry "windmill" alone; the cloth on a lattice reads, the bare stock does not (today's village
   sails are a stock and a plain cloth: fine). The turn is the motion the player sees first.
2. **The trestle**: dark diagonals under a box, light shows through. This is what says "post mill" and "old".
3. **The tail pole**: a long diagonal at the back. Visible when the mill stands side-on or back to the camera (render
   `lineup-*-back`); behind the body when it faces the camera.
4. **The body**: a boarded box with a gable roof, smaller than a house; colour does the set.
5. **For the town:** the taper and the stage (a ring at knee height) read; window frames read as white dots on the C smock.
6. **Watermill:** the wheel face-on, with water under it. The C kvern reads as "a house on stilts over water" plus the chute;
   weaker as "mill" (question 3).

### 3.5 Against the house sets

| | A village (wattle hut → timber frame) | C village (turf hut → plank longhouse) | A town (jettied → stone and slate) | C town (falu red → stone and boards) |
|---|---|---|---|---|
| Mill | open post mill in pale weathered oak, tarred board roof, on stone piers | the same in tarred boards, shingle roof, crossed finials | tarred smock on fieldstone, shingle boat cap, white window frames | falu red smock with white corners, tarred cap, white sail frames |
| Shared materials | timber, posts, no glass by day | tar, shingles, finials (as the plank longhouse) | stone foot, glazed windows lit at night | falu red, white trim, stone foot |
| Rule check | roof-to-body heavy, no chimney, a shutter hole (lit at night only); stone piers are "old" posts-on-pads | same | stone footing, small lit windows | same |

## 4. Shared or per set, village and town

**Recommended: one shared design per era, the skin by the box's lean** (what the audit also proposed). The mill is a
machine before it is a house: its shape is set by how it works, and the A and C references are the same machines.
Per-set shapes would double the port, the sails' anchors and the use spots for little gain. The skin follows the lean
because a box has one windmill (the lean, not each lot's own pick, decides it) [est].

**Village and town both exist** and a box sees the change at the era wave. Ladder: post mill → smock mill (option 1) or
roundhouse post mill → tower mill (option 2). Both steps are "posts and timber → stone foot and a fixed body", the house
ladder's own rule.

## 5. The options

Renders in `F:/GameDev-media/building-looks/mills/out/` (game camera: the 686 house renders' camera).

Triangles: the whole mill with its sails (without the sails in brackets); counted by `mills.py` (`MB.tris`). Current pieces
from the offline bench (`F:/GameDev-media/building-looks/mills/bench`, a copy of the civic audit's bench, which compiles
the real `Pieces*.cs`): **village post mill 142** (sails 80), **town tower mill 392** (sails 200), village watermill 236,
town watermill 424, weir 240. For scale, homes: A village 422 / 910, C village 486 / 1 114, A town 1 252 / 1 451,
C town 1 374 / 1 418.

| Set | Era | Option | One line | Triangles | Image |
|---|---|---|---|---|---|
| A | village | **1 ★ open post mill** | pale weathered oak body on an open trestle (4 stone piers, crosstrees, quarter bars), tarred board roof, ladder and tail pole at the back | 1 108 (806) | `lineup-A.png` 1st, `lineup-A-back.png`, `ctx-village-opt1-A.png` |
| A | village | 2 roundhouse post mill | the same body on a daub roundhouse with a thatched skirt roof; a ground door in front | 1 114 (812) | `lineup-A.png` 2nd, `ctx-village-opt2-A.png` |
| A | town | **1 ★ smock mill** | tarred boarded octagon on a fieldstone foot, low stage with rails, shingle boat cap, tail pole to the stage, white window frames, lit at night | 1 362 (1 020) | `lineup-A.png` 3rd, `ctx-town-opt1-A.png` |
| A | town | 2 tower mill (the audit's tweak) | today's stone tower with course lines, a shingle boat cap instead of the terracotta cone, a tail pole to a post on the ground | 1 032 (690) | `lineup-A.png` 4th, `ctx-town-opt2-A.png` |
| C | village | **1 ★ open post mill (stubbkvarn)** | tarred boards, shingle roof, crossed finials on both gables, same trestle | 1 148 (846) | `lineup-C.png` 1st, `ctx-village-opt1-C.png` |
| C | village | 2 roundhouse post mill | the same on a fieldstone roundhouse with a shingled skirt | 1 254 (952) | `lineup-C.png` 2nd, `ctx-village-opt2-C.png` |
| C | town | **1 ★ smock mill** | falu red octagon, white corner posts and window frames, white sail frames, tarred cap, stage | 1 362 (1 020) | `lineup-C.png` 3rd, `ctx-town-opt1-C.png`, `ctx-town-opt1-C-night.png` |
| C | town | 2 tower mill | a fieldstone foot to 0.26 under a falu red octagon, tarred cap, tail pole to the ground | 1 062 (720) | `lineup-C.png` 4th, `ctx-town-opt2-C.png` |
| A | town | watermill | stone ground floor, tarred weatherboards, peg tiles, a lucam, an open undershot wheel face-on in the leat, door and sacks on the left gable | 1 654 | `water.png` left, `wctx-A.png` |
| C | town | watermill (kvern) | on stone legs over the stream, falu red planks, white corners, turf roof, chute from upstream onto a horizontal wheel | 1 094 | `water.png` right, `wctx-C.png` |

Also: `lineup-*-night.png` (night), `lineup-*-side.png` (turned 40°, the trestle in profile), `lineup-*-back.png` (the ladder
and tail pole), `ctx-village-opt1-A-night.png`, `water-night.png`, the phone-scale crops `phone-*.png` (about 30 px a person)
and `phone-sheet-opt1.png` (option 1, A and C, village and town), the context sheets `ctx-sheet-A.png` and `ctx-sheet-C.png`.

**Reading the renders.** Both post mills read as "a windmill, and an old one" at phone scale: the sails first, then the
dark trestle under the box. The open trestle reads better than the roundhouse, which at 30 px looks like a thatched hut
with sails. The smock with its stage is the clearest "town" step (taller, tapered, the ring at knee height, lit windows);
in C it is the brightest landmark in the street (falu red with white frames). Option 2's tower is close to today's town
mill, so it is the cheap path. The post mill is about as tall as a village house with its sails; at the game's camera it
stands out by the sails, not by height (question 1).

**Triangle cost.** About 7–8 × today's post mill and 2.6–3.5 × today's tower mill, but in line with the new homes
(a village mill ≈ a C plank longhouse; a town mill ≈ a town house). One mill a box. The sails are 302 (post) and 342
(town) against 80 and 200: lattice bars and the hemlath; 3 bars instead of 4–5 saves about 80.

## 6. The sails (animation)

- `WindView.Pose` places one sail mesh per mill at `lot + yaw * (hub * grow)` and turns it about its local z. Port changes:
  **`WindmillHub` (0, 0.54, -0.13) → (0, 0.62, -0.13)** (one constant; `WindView` reads it); `TowerHub` (0, 0.69, -0.15)
  unchanged. Axis unchanged (the sails turn in the lot's x-y plane, facing the lot's front). Sail radius 0.4 village
  (unchanged) and 0.5 town (today 0.52). The lowest tip of the village sails is 0.22 above the ground (today 0.14), so
  kids under the sails are clearer of them.
- **The smock's stage** sits at 0.16 because the sails' tips come down to 0.19 (0.69 − 0.5): a higher stage would be cut
  by the sails. Keep the stage under the tip circle in the port.
- The new sails (`sails()` in `mills.py`: stock, cloth, hemlath, 4–5 lattice bars) are about 3.5 × today's sail
  triangles (≈ 290 vs 80 village; ≈ 360 vs 200 town). One mesh per era either way; cut to 3 bars if it matters.
- **If the tail-pole use is taken (§7):** the post mill turns as a whole, so the body would leave the chunks like the
  sails do (a "Mill body" mesh posed by `WindView` with a slow yaw), or the beat only nods the pole without turning
  anything. The smock and tower turn only the cap. Not needed for the port itself.

## 7. People use it

From `docs/design/people-and-things.md`, row Windmill: **W** the miller at the mill with sacks (`MillWork`, mornings;
sacks carried to the market), `OpenSails` at dawn (5.7–6.3 h), the millhand crowd slots (`LifePlanner.cs:572`); **L** B57.g
"Kids watch the sails" (seats 0.3–0.5 u out, toward the camera), B57.h "Kids race the sails' shadow" (round the foot at
`ShadowR` 0.3, 0.36 in the town). Watermill: no uses (no box contains one). Weir: B19 (fits, unchanged).

| Spot | Today | Village opt 1 (open post mill) | Village opt 2 (roundhouse) | Town opt 1 (smock + stage) | Town opt 2 (tower) |
|---|---|---|---|---|---|
| Door (miller's work, `PlaceOf`) | front, ground | **moves:** the body's door is at the back, up the ladder; the lot's door point stays at the front by **a sack spot** at the front corner; the climb is at the back **(flag)** | kept: a ground door in the roundhouse, front | kept: front, under the stage | kept: front |
| Sacks | none drawn (village), 3 at the town watermill's door | front-left corner | front-left | front-left | front-left |
| Sail watch seats (0.3–0.5 u out) | — | kept | kept | kept | kept |
| Shadow race ring (r 0.3 / 0.36) | — | kept: the foot spans 0.15 at the piers; **the ladder foot and the tail wheel reach 0.24–0.28 at the back (flag: the ring must pass outside them, r ≥ 0.32, or the kids jump over the pole)** | **the ladder foot and tail wheel reach 0.31–0.35 (flag)** | kept: the stage is r 0.2 | **the tail pole reaches 0.34 (flag)** |
| Inside the lot (0.36 × 0.36, half 0.18) | the sails pass the lot (in the air) | the tail pole and ladder pass the back edge by about 0.1 [est fine: open, low] | the ladder passes by about 0.15 | the stage is at 0.2 (0.02 over) | the tail pole passes by 0.16 |
| `OpenSails` at dawn | at the door | at the front, under the sails | same | **new spot: on the stage** (the miller climbs and sets the cloths) | at the door |

**New uses the options offer** (each needs a spec, sign-off and a cheat, per the core rule; none is required for the port):

- **Turning the mill into the wind (post mill, opt 1 and 2):** when the wind changes (`WindDrift`), the miller (and kids
  who help) push the tail pole round; the body and sails swing 20–40°. A short work beat, rare, best on a change of wind
  [est]. Cheat: "Mill: turn into the wind". The smock's version: the miller winds the cap round from the stage (opt 1).
- **Setting the cloths from the stage (smock):** `OpenSails` moves onto the stage.
- **Kids on the ladder** (post mill): sit on the bottom step and watch the sails (a variant of B57.g).

## 8. Watermill

One per set, both for the town (§2). The village `Pieces.Watermill` can stay as it is or take the A look at a smaller size.

- **A:** stone ground floor, tarred weatherboard upper, red peg tiles, a lucam (sack hoist hood) on the front, an undershot
  wheel (12 paddles) face-on against the front wall in the leat, door and sacks on the left gable, glazed windows lit at night.
- **C:** a *kvern* on four stone legs straddling the stream, falu red planks with white corners, a turf roof with a white
  barge board, a chute from upstream onto a horizontal wheel under the floor, door to the bank on the left gable.
- Today's flume and wheel are not animated (`WindView`: "the watermill's wheel is the stream's") [the wheel is static in the
  chunk mesh, est from the code]; both proposals keep it static.

## 9. Open questions for the owner

1. **Which ladder?** Option 1, the open post mill → the smock mill with a stage (★ recommended: oldest-looking village
   mill, the clearest step up, the stage is a new spot for the miller), or option 2, the roundhouse post mill → today's
   tower re-dressed with a shingle cap (cheaper; the audit's "tweak" for the town)? Also: the village mill is about as tall
   as a house; raise it further (a taller trestle, hub 0.62 → about 0.7) if it should be the village's landmark by height?
   *Recommended: option 1 at the rendered size; the sails make it the landmark.*
2. **Shared shape, colour by the box's lean** (★ recommended, as the audit also proposes), or a different shape per set?
   *Recommended: shared; A pale oak / tarred smock, C tarred boards with finials / falu red smock.*
3. **The C watermill:** the Nordic *kvern* (turf roof, horizontal wheel under the floor) is right for C but reads weakly as
   "a mill" at phone scale (`phone-wctx-C.png`: a red hut over a stream), while the A undershot wheel reads at once.
   Keep the kvern, or give C the A design in C colours (falu red boards, shingle or turf, the same undershot wheel)?
   *Recommended: the shared undershot design in C colours, and do the watermill last: no box contains one today.*
4. **The post mill's door and the tail pole.** On a real post mill the door is at the back, up the ladder, over the tail
   pole. Accept that the miller's work spot stays at the front by a sack corner and the climb is at the back
   (★ recommended), and add a new use later: the miller (kids help) **pushes the tail pole to turn the mill into the
   wind** when the wind changes? *Recommended: yes, as a rare beat specced after the port; the port keeps the mill fixed,
   and the turning beat needs the body to leave the chunks like the sails (§6).*

## Sources

See the tables in §3. Code read on `vs/building-looks` (2026-12-06): `View/Pieces.cs` (`Windmill`, `WindmillSails`,
`Watermill`, `WindmillHub`), `View/PiecesTown.cs` (`TowerMill`, `TowerSails`, `TownWatermill`), `View/PiecesWeir.cs`,
`View/WindView.cs`, `View/CampLife.Village.cs` (`TrySailWatch`, `TrySailShadow`), `View/Beats/VillageScenes.cs`
(`ShadowR`), `Life/LifePlanner*.cs`, `Sim/SimCore.cs`, `Sim/SimCore.Nudges.cs`, `Sim/Settle/Settlement.cs`, `Sim/Settle/Encyclopedia.cs`.
