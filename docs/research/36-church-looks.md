# 36. Church looks (building looks, wave 1)

Research and proposals for the owner, 2026-12-06, following `docs/design/building-looks-process.md` steps 1–5. Docs and
offline renders only: no game code, no Editor, no issues. **[unverified]** = not confirmed in a fetched source;
**[est]** = my guess, to tune on renders and in play.

Renders and the script: `F:/GameDev-media/building-looks/church/` (`church.py`, which runs `houses.py`'s helpers;
images in `out/`).

## Summary

- **Triage: redo.** The church is one model for the village and the town (`Pieces.Church`, `Pieces.cs:1081`):
  a grey stone box and a square tower with a blue slate pyramid, 140 triangles. That is fewer triangles than the plainest
  new home (436) and the palest, bluest roof in the box. It also puts slate in the village, which research 24 §4.3 rules
  out for the village's shared buildings (thatch or shingle only). (Civic audit, 2026-12-06; its renders are in
  `F:/GameDev-media/civic-audit/church-*.png`.)
- **The church follows the box's lean** (the founders' set): an A church in an A-leaning box, a C church in a C-leaning
  box. It gets a village look and a town look, like the homes.
- **Four options**, each a village→town ladder, all inside the lot (0.44 × 0.73), 916–1,888 triangles (homes: 436–1,498):
  - A1: a wattle chapel with a bellcote → a Norman stone church with a squat tower
  - A2: a log church with a little white tower → a stone church with a three-stage timber tower
  - C1: a small stave church → a tiered stave church
  - C2: a turf church with a bell in its lychgate → a falu-red board church with a separate bell tower
- **Recommended:** A = the log church → the Norman stone church; C = the small stave church → the tiered stave church (§6).

## 1. What the church is today

| Where | What |
|---|---|
| `Sim/SimCore.cs:207` | Built once, in the village era, at 24 people (`BuildingType.Church`, `SimState.cs:228`) |
| `Pieces.cs:82-84` | Camp: the standing stones (they stay). Village **and** town: `Church(...)`, one look, no era change |
| `Pieces.cs:1081` | Stone nave (0.35 × 0.53) with 3 windows a side (#896 windows), slate roof; square stone tower (0.2 × 0.66) at the front with a slate pyramid (0.3 tall, 0.96 to the tip); the door at the tower's foot |
| `Encyclopedia.cs:145` | Lot 0.42–0.46 wide × 0.70–0.76 deep; the church square (1.1 × 0.9) sits 0.02 in front of it (`Placer.ChurchSquareRect`) |
| `View/ChurchDressing.cs` | Hard-codes the tower: `TowerIn 0.12`, `TowerHalf 0.1`, `TowerH 0.66`, the door 0.08 × 0.16 on the tower's front face, the lit-window boxes over the nave's 6 windows. The garland, the door leaf, the bunting from the tower top and the lanterns all hang off these numbers |
| `Life/LifePlanner.Work.cs:505` | The priest's dawn `RingBell` (5.6–5.9 h) at the church's place, with a **hand bell** (`Prop.Bell`) |
| `Life/SettlePlacePositions.cs:447` | "The churchyard" (funerals, the remembering place) is the church lot's own point: nothing is drawn |

The bell tower with a clock that one might remember is the **guildhall's** (`PiecesTown.cs:221`, `TownGuildhall`),
not the church's.

## 2. References

Sources at the end. Toy-scale lesson first; what it shares with the homes of the same set second.

### Set A (north-west European medieval)

| Reference | What it looks like | What it teaches at toy scale | Same family as the homes |
|---|---|---|---|
| **Greensted church**, Essex (nave timbers c. 1063–1108) | A nave of upright split-oak logs; a small white weatherboarded tower (17th c.) with a shingled spire; a porch | A plain log hall is already "church" once it has a little tower on the end. The upright-log wall is the signature | Bark and timber walls, thatch: the village a/b homes' materials |
| **Escomb**, Co. Durham (c. 650–800) | Tall narrow nave, a near-square chancel, small high round-headed windows, stone-slate roof, walled churchyard | Nave + lower chancel + tiny high windows is enough. Height over width says "church", not "house" | Stone and slate: town b (stone and slate with a dormer) |
| **St Laurence, Bradford-on-Avon** (probably after 1001) | A tiny two-cell church with shallow stone arcading | A tall narrow box with a lower chancel and a steep roof | Town b |
| **All Saints, Earls Barton** (late 10th c.) | A squat square tower with long-and-short corner stones and pilaster strips | Corner stones and bands on a blocky tower read "old stone church" without a spire | The quoins of `t2_stone` |
| **Kilpeck**, Herefordshire (c. 1140) | Norman nave, chancel and round apse in red sandstone; a bellcote on the roof (19th c.); a carved south door | A bellcote on the ridge works with no tower; a round east end is a cheap "church" cue | — |
| **Blackmore**, Essex (timber tower 1397–1400, tree-ring dated) | A three-stage timber tower in front of a stone church | A wooden tower on stone walls is the English village silhouette; boxes plus skirts plus a spire | Timber and shingle: village b's frame; the nave's tile: town a |
| **Lychgate** (general; Beckenham's said to be 13th c., most 15th c. or later) | A gabled roof on 4–6 posts at the churchyard gate, often with seats: the coffin rested there | A small roof on posts at the wall's gap says "churchyard" at a glance | Thatch or tile like the homes |

Not found: a reconstructed Saxon church at West Stow or Weald & Downland (West Stow has houses only). Yews and churchyard
walls as a rule: [unverified] (Escomb's wall, 1867, is the one confirmed).

### Set C (Nordic)

| Reference | What it looks like | What it teaches at toy scale | Same family as the homes |
|---|---|---|---|
| **Borgund stave church**, Lærdal (1180–1250) | Stacked steep roofs, a shingled turret on the ridge, dragon heads on the gables, tarred timber; a free stave bell tower to the south | Stacked roofs and dragon finials are unmistakable from far away. Dark tar | Tar and shingle: the plank longhouse (village b) and the mead hall |
| **Urnes** (c. 1132) | A raised middle 2 m above the aisles, all shingled | Even simple stepped roofs read as a church | Same |
| **Heddal** (c. 1200) | The largest stave church: long, arcaded, multi-tier | Still low and long: the roofs carry it | Same |
| **Haltdalen**, now at Sverresborg, Trondheim (1170s) | The only surviving single-nave stave church of its type | The small model for a young village | Same |
| **Hedared**, Sweden (c. 1500) | Sweden's one medieval stave church, about 35 m² inside | Small is fine | Same |
| **Grafarkirkja**, Iceland (parts 17th c.) | A tiny timber-and-turf chapel (6.25 × 3.2 m) inside a round turf wall round church and graves | A turf wall plus a small timber gable reads "church" at hut size | Turf: the turf hut (village a) |
| **Víðimýrarkirkja**, Iceland (1834) | Turf walls, timber gables front and back; two bells of 1630; the lychgate of 1936 [unverified, search results only] | Bells in the gate frame at the wall's gap is a cheap, readable bell | Turf hut |
| **Hofskirkja**, Iceland (1884) | Stone-and-timber walls under a turf roof [unverified, search results only] | — | Turf hut |
| **Granhult**, Sweden (1220s) | Sweden's oldest wooden church, with a tall bell frame (*klockbock*, probably 1703): two masts and braces | A separate bell frame or tower beside the church is the Nordic way | — |
| **Petäjävesi**, Finland (1763–65; bell tower 1821) | Pine logs, a cross plan, a high roof | — | — |
| **Habo**, Sweden (1680/1723) | A wooden "cathedral", high nave and two lower aisles; red per one travel blog [unverified] | — | Red boards: town a |

Falu-red board churches with white trim are common in Sweden [unverified: no fetched page confirmed the paint]. The
`c_t1_boards` home already uses the colour; the church would share it.

### What reads as "church" at toy scale

- **A bell you can see or a tower.** The strongest cue, at 30 px too: a tower, a bellcote, a ridge turret or a separate
  bell frame. Every option below has one, and the bell is drawn (bronze, 8 sides) in all but the A towers.
- **A long nave and a lower chancel.** A two-step footprint reads as a church, not a house.
- **Steep or stacked roofs** (C), **a spire or a squat tower cap** (A).
- **A cross** on the gable or the spire. A design choice, not checked in the sources; it reads well at toy scale and
  costs 12 triangles.
- **Graves and a wall or fence with a gate** say "churchyard" and give the funeral its place.
- **Colour against the homes:** stone grey or white against A's thatch; tar black or turf green for C. Never the
  palest thing in the box.

### Where bell towers and lychgates belong

- **Set A:** the tower is attached at the west end, or a timber belfry stands on the church (Essex). A separate
  tower is rare. Lychgates are late medieval (most are 15th c. or later): **town only**.
- **Set C:** a separate bell frame or tower is the norm (Borgund, Granhult, Petäjävesi; Víðimýri's bells in the gate).
  The Swedish word for a lychgate, *stiglucka*, shows the gate was common too; Iceland's surviving ones are later.

## 3. Eras: when the church appears and how it changes

- **Camp:** no church; the standing stones stand in (unchanged).
- **Village:** the church is built at 24 people. Today it is already the town's stone-and-slate church.
- **Town:** today the same model. **Proposed:** a village look and a town look, like the homes. At the era change
  the church keeps its village look until its turn comes (decisions 2026-12-04, "keep the look until their turn"); it
  stands by the centre, so it changes early. The rebuild could be a staged moment of its own later; not proposed here.
- Village looks follow the village rules (research 24 §4.3): thatch, shingle or turf, posts in the ground or a log
  sill, dark shutter holes, no tile, no slate. Town looks get stone, slate or tile, glazed windows, a vane.

## 4. Shared or per set

**Recommended: the church follows the box's lean** (the founders' set, the one the box leans to, about 70/30 for
homes). One church per box, so it can't mix like the homes; it takes the box's side and sets its tone.

- Why not one shared design: a stave church in an A-leaning box (or a Norman tower in a C one) would be the one
  building that is from somewhere else, and it is the tallest thing on the green. Both sets have a strong church
  tradition to draw from.
- Why not by the land: decided for later, with the multiple boxes (decisions 2026-12-04).
- Cost: two church builders instead of one. The square and its furniture stay shared (the audit: "fits").

## 5. The options

Lot-local: x right, y back, the front (the door, the square) at −y. Lot 0.44 × 0.73, so everything stays within
|x| ≤ 0.22 and |y| ≤ 0.365; all eight looks fit (`church.py -- <out> stats`). Triangles from the same builder as the
homes (`MB.tris`). Today's church: 140 (counted on the civic audit's bench PLY, which builds the real `Pieces` code).

| Set | Era | Option | One line | Triangles | Tallest | Image |
|---|---|---|---|---|---|---|
| — | both | now | stone nave and tower, slate roof and spire | 140 | 0.96 | `out/solo-now-noon.png` |
| A | village | A1 | wattle chapel: daub and posts under a big thatch, an open bellcote with the bell on the front of the ridge, hurdle fence, 2 wooden crosses | 944 | 0.75 | `out/solo-A1-*.png` |
| A | town | A1 | Norman stone church: squat quoined tower, paired round-headed belfry holes, low slate cap and vane, arched door; nave and lower chancel, round-headed windows; headstones and a yew | 1,685 | 0.84 | `out/solo-A1-*.png` |
| A | village | A2 | log church (Greensted): upright split logs under thatch, a small white weatherboarded tower with a shingled spire and vane, 3 wooden crosses | 1,448 | 0.72 | `out/solo-A2-*.png` |
| A | town | A2 | stone church with a timber tower (Blackmore): flint-grey nave and chancel under tile, pointed windows; a three-stage tarred tower with shingle skirts, a louvred belfry with its bell, a shingled spire; headstones and a yew | 1,799 | 0.82 | `out/solo-A2-*.png` |
| C | village | C1 | small stave church (Haltdalen): tarred staves on an arcaded walkway with its own skirt, a steep shingle roof with crossed gable boards, an open ridge turret with the bell and a spire, a carved red door frame | 1,486 | 0.82 | `out/solo-C1-*.png` |
| C | town | C1 | tiered stave church (Borgund): walkway, aisles and raised nave, three roofs, dragon heads, a three-stage ridge tower with a spire, a round apse | 1,888 | 0.97 | `out/solo-C1-*.png` |
| C | village | C2 | turf church (Víðimýri): turf walls and roof, a tarred board front with white trim and a white cross; a board lychgate on the front edge with the bell in its gable; low turf walls; white crosses | 916 | 0.50 | `out/solo-C2-*.png` |
| C | town | C2 | falu-red board church with a klockstapel: red boards, white corners and round-headed white windows, a tarred roof and a gilt cross; at the front left a separate bell tower (shingle-clad base, open belfry with the bell, bell-shaped cap) | 1,410 | 0.76 | `out/solo-C2-*.png` |

The set A lychgate (thatch in the village, tile and a stone wall in the town) is drawn on the church square's street
edge in the A context renders (`out/ctx-*-A*.png`), not on the church lot; see §8, question 4.

Renders in `out/`:
- `solo-<opt>-noon.png`, `solo-<opt>-night.png`: the village look (left) and the town look (right) on their lots
  (faint outline), a person for scale. Windows dark by day, lit at night (#896); door lantern at night.
- `ctx-<era>-<opt>-noon.png`: the church on its lot behind its square, A homes to the left, C homes to the right,
  people on the square, the game's camera (`houses.py`'s). `ctx-town-A1-night.png`, `ctx-town-C2-night.png` at night.
- `ctx-<era>-now-noon.png`: today's church in the same place, to compare.
- `phone-village-noon.png`, `phone-town-noon.png`: the A home, now, A1, A2, C1, C2, the C home at ~30 px per person.

### How they read (judged on the renders)

| Option | Alone | Beside the homes (`ctx-*`) | At ~30 px (`phone-*`) |
|---|---|---|---|
| A1 village | Thatch and daub, clearly the village's; the bellcote and its bell read on the ridge | Same height as the framed home: reads as "a home with a bell" | Weakest A: a gable and a dot on top |
| A1 town | The squat quoined tower and round arches say "Norman church" at once; the tower keeps today's door and top | Raised to 0.84 (it was 0.64 and sat lower than the two-storey homes) | Clear: tower, arches, slate |
| A2 village | Dark log walls and the white tower: the most "old" of the four, and the white tower gives the front its read | The white tower stands out of the thatch | The white tower carries it |
| A2 town | The three-stage timber tower is the most distinctive A silhouette | Reads well, but the tarred tower is dark beside bright town homes | Clear |
| C1 village | Unmistakably a stave church: steep roof, crossed boards, red door | The tallest thing in the village; same tar and shingle as the plank longhouse | Clearest of all the village looks |
| C1 town | Borgund: stacked roofs, dragon heads, ridge tower | The landmark of the street (0.97, today's height) | Clearest of all eight |
| C2 village | The turf church and its bell gate are charming close up | Low (0.50): the turf roof blends into the turf hut; the lychgate hides the door | Reads as a hut with a gate |
| C2 town | Red boards and white trim match the red town home exactly; the klockstapel is a strong Nordic cue | The klockstapel stands in front of the door, and the church reads as one more red house | The red house reads; the tower reads as a post |

**The size problem (all options).** The church's lot is 0.44 wide, narrower than a home (0.46–0.5 plus its props), and
the game's camera looks at its narrow front. Beside the town's two-storey homes even a 0.8-tall church reads small
(`ctx-town-A1-noon.png`, `ctx-town-A2-noon.png`). Today's church gets away with it only through its 0.96 spire. Height
alone (tower and spire) carries C1 and A1; a slightly wider lot would help every option. See question 3.

## 6. Recommendation

- **The church follows the box's lean, with a village look and a town look** (§4).
- **Set A: A2's log church in the village → A1's Norman stone church in the town.** Both keep a tower in front with
  the door at its foot, so `ChurchDressing`'s door and bunting anchor stay where they are (A1 town: exactly today's;
  A2 village: the door 0.12 back). The log church is the most "old" village look and its white tower reads at phone
  scale; the Norman tower is the clearest town church. (A2's timber tower is the runner-up for the town: more
  distinctive, darker.)
- **Set C: C1, the small stave church → the tiered stave church.** The strongest silhouettes of all eight at 30 px,
  the same tar and shingle as the C village homes and the mead hall, one door in the middle. C2 is the alternative if
  the owner wants the town church to match the red town homes; its turf village church is too low to be the landmark.
- **Graves on every church lot** (they give the funerals that already go to "the churchyard" a place); the lychgate
  later and town-only for A (research: late medieval).
- Triangles: 1,450–1,890 per look, about a town home's (1,274–1,498) and 10–13 × today's 140.

## 7. People use it: the spots each option keeps

The church's uses (people-and-things.md rows "Church / shrine" and "Church square", animation-specs.md B83.a–e):

- **W** the priest rings the bell at dawn (`RingBell`, a hand bell, at the church's place)
- **W** dressing it on a church day (B83.a): the garland over the door, the kid's flowers, two bunting poles at the
  square's front corners, **the bunting from the tower top to each pole**, two lanterns at the door; taken down the
  next morning
- **W** the feast's long table carried out onto the square (B83.c)
- **L** the service (B83.b): **the door opens** (80°), people go in one at a time, **the windows light up**, a kid
  slips out and sits on **the step**; the stream out and the chat on the square
- **L** the wedding (B83.d): two rows from **the door**, in, out, petals, the dance on the square
- **L** funerals and the remembering place: "the churchyard" = the church lot's point
- **L** the square: benches, tree, lamp (the audit: fits; unchanged by every option)

Spots per option (lot-local; today: door face at y −0.351, z 0.1; bunting from the tower top at (0, −0.245, 0.66)):

| Option | Door face (x, y) | Moves vs today | Bunting anchor (x, y, z) | Bell | Graves |
|---|---|---|---|---|---|
| A1 village | (0, −0.158) | **door 0.19 back**, in the gable | bellcote cross (0, −0.08, 0.75) | open bellcote on the ridge's front | front yard, either side of the path |
| A1 town | (0, −0.351) | **none** (tower, door as today; the top 0.18 higher) | tower cap (0, −0.26, 0.84) | in the tower (not drawn; belfry holes) | down the camera side, yew at the back |
| A2 village | (0, −0.236) | door 0.12 back (the tower is smaller) | spire (0, −0.163, 0.67) | in the tower (not drawn) | front corners |
| A2 town | (0, −0.341) | none | spire (0, −0.233, 0.78) | in the louvred belfry (drawn, half seen) | camera side, yew at the back |
| C1 village | (0, −0.198) | door 0.15 back (the walkway's front) | ridge turret (0, 0, 0.82): **mid-roof, not the front** | open ridge turret, mid-roof | front corners |
| C1 town | (0, −0.258) | door 0.09 back | ridge tower (0, −0.02, 0.97): **mid-roof** | in the ridge tower | front corners |
| C2 village | (0, −0.118) behind a lychgate at (0, −0.317) | **door 0.23 back; people walk through the gate** | front gable cross (0, −0.11, 0.48) or the lychgate | **in the lychgate** at the front edge | in the yard |
| C2 town | (0.04, −0.138) | **door 0.04 right and 0.21 back** | klockstapel (−0.145, −0.285, 0.76) | **in the klockstapel**, front left | camera side + front right |

What has to change when one is built (the port, step 7), none of it new behaviour:
- `ChurchDressing`'s tower and door constants become per-look values (door face, door size, the bunting anchor, the
  window boxes lit for the service), read from the builder as the house looks do. Options that keep today's tower
  (A1 town, A2 town) need only the window boxes.
- The garland spans the door at 0.2 high: every option's door is 0.075–0.085 wide and 0.13–0.16 tall, so it still fits;
  C1's door sits under the walkway skirt (0.1–0.16 high), so its garland goes on the skirt's edge [est].
- Bunting from a mid-roof turret (C1) runs over the roof to the poles: it reads, but longer [est]. Alternative: from
  the front gable's finials.
- The door step and the waiting rows: a door further back leaves more yard between door and square; the rows (B83.d)
  start at the door and run onto the square, so they get longer by the same amount. C2 village's lychgate stands on the
  path: the rows run through it.

**New parts and their uses (core rule):**
- **Graves** (all options; today nothing is drawn): the funeral and remembering beats that already go to "the
  churchyard" stand at the graves instead of the lot's middle; a kid lays flowers on a grave on the remembering day
  [est]. Cheat: the existing funeral cheat. Needs a spec line (B83.f) before merge.
- **The visible bell** (bellcote, turret, lychgate, klockstapel): the dawn `RingBell` could become pulling a rope at the
  door with the bell swinging (a new beat, spec and sign-off first), or stay the hand bell. See question 3.
- **The lychgate** (A on the square's edge, C2 on the lot): the wedding pair walk through it; on a funeral the bearers
  rest at it; kids shelter under it in the rain [est]. Needs a spec before it ships.
- **The walkway (C1)**: people wait under it in the rain or snow before the service (the B83.c waiting row) [est].

## 8. Questions for the owner

1. **Does the church follow the box's lean, with a village look and a town look?** Recommended: yes. One church per
   box, in the founders' set; it upgrades at its turn like the homes (it stands near the centre, so early).
2. **Which ladder per set?** Recommended: A = A2's log church → A1's Norman stone church (both keep today's tower-front
   door); C = C1's small stave church → the tiered stave church. Alternatives: A2's timber tower in the town; C2
   (turf church → red board church with a klockstapel) for C.
3. **Should the church be bigger?** On its 0.44-wide lot it is narrower than a home and, apart from its tower, reads
   small beside the town's two-storey homes. Recommended: widen the church lot to about 0.52 × 0.76 [est] (a Sim
   change in `Encyclopedia`; the church square and the placer follow the church's depth, not its width, and old saves
   keep their lot) and let the town tower reach about 0.9, as today's spire does. Otherwise keep the lot and rely on
   height (the renders as they are).
4. **Graves, the bell and the lychgate?** Recommended: draw 2–4 graves inside every church lot (funerals and the
   remembering place go to "the churchyard" already; a spec line and a kid laying flowers come with them); show the
   bell in its bellcote, turret or belfry but keep the priest's hand-bell beat for now (a rope-and-swing beat later,
   specced first); no lychgate in this wave (A: town only and late; C2's bell gate goes with C2).

## Sources

Set A: [Greensted Church](https://en.wikipedia.org/wiki/Greensted_Church) ·
[All Saints, Earls Barton](https://en.wikipedia.org/wiki/All_Saints%27_Church,_Earls_Barton) ·
[St Laurence, Bradford on Avon](https://en.wikipedia.org/wiki/St_Laurence%27s_Church,_Bradford_on_Avon) ·
[Escomb Church](https://en.wikipedia.org/wiki/Escomb_Church) ·
[Kilpeck](https://en.wikipedia.org/wiki/Church_of_St_Mary_and_St_David,_Kilpeck) ·
[St Laurence, Blackmore](https://en.wikipedia.org/wiki/St_Laurence%27s_Church,_Blackmore) ·
[RCHME Essex, belfry construction](https://www.british-history.ac.uk/rchme/essex/vol4/plate-13) ·
[Lychgate](https://en.wikipedia.org/wiki/Lychgate) · [West Stow](https://heritage.suffolk.gov.uk/west-stow)

Set C: [Borgund Stave Church](https://en.wikipedia.org/wiki/Borgund_Stave_Church) ·
[Heddal Stave Church](https://en.wikipedia.org/wiki/Heddal_Stave_Church) ·
[Urnes Stave Church](https://en.wikipedia.org/wiki/Urnes_Stave_Church) ·
[Haltdalen Stave Church](https://en.wikipedia.org/wiki/Haltdalen_Stave_Church) ·
[Hedared Stave Church](https://en.wikipedia.org/wiki/Hedared_Stave_Church) ·
[Grafarkirkja (Guide to Iceland)](https://guidetoiceland.is/connect-with-locals/regina/grafarkirkja-turf-church-in-north-iceland-the-oldest-turf-church-in-iceland) ·
[Víðimýrarkirkja (National Museum of Iceland)](https://thjodminjasafn.is/en/soguleg-husasofn/vidimyrarkirkja-i-skagafirdi) ·
[Hofskirkja (Atlas Obscura)](https://atlasobscura.com/places/hofskirkja-turf-church) ·
[Granhult bell frame (Chalmers)](https://odr.chalmers.se/items/e890f8e6-7e78-4dbd-9f42-226ad3c8f992) ·
[Granhults kyrka (Allmogens)](https://allmogens.se/en/place/granhults-kyrka/) ·
[Petäjävesi Old Church](https://en.wikipedia.org/wiki/Pet%C3%A4j%C3%A4vesi_Old_Church) ·
[Habo Church](https://en.wikipedia.org/wiki/Habo_Church) ·
[Södra Råda Old Church](https://en.wikipedia.org/wiki/S%C3%B6dra_R%C3%A5da_Old_Church)

Repo: `View/Pieces.cs:82, 1081`, `View/ChurchDressing.cs`, `View/Beats/ChurchSquareDress.cs`, `View/CampLife.Church.cs`,
`View/PiecesTown.cs:221` (the guildhall's clock tower), `Sim/SimCore.cs:207`, `Sim/Settle/Encyclopedia.cs:48, 145`,
`Sim/Settle/Placer.cs:356`, `Life/LifePlanner.Work.cs:505`, `Life/SettlePlacePositions.cs:447`;
docs/design/people-and-things.md (Church, Church square), docs/design/animation-specs.md B83;
docs/research/24-buildings-age.md; docs/decisions.md (2026-12-04 house looks rows); the civic audit
(`F:/GameDev-media/civic-audit/`).
