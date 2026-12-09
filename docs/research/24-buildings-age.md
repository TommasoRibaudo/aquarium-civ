# 24. Buildings age with the town (#686)

> **Superseded in part (2026-12-04).** The owner decided the house looks after this note was written: see
> `docs/decisions.md`, rows "House looks (#686): which sets", "House looks (#686): windows, era change, the upgrade"
> and "House looks (#893): catch-up pace, the staged first". Where this note's proposals or open questions differ,
> the decisions win. Keep this note for its references and the code findings (what reads too modern today).

Research for the owner, 2026-12-04. Docs only: no code, no issues. **[unverified]** = could not be checked in a source
(mostly how a game looks, from memory); **[est]** = my guess, to tune on renders and in play.

## Summary

- **What the playtester saw is real.** The camp's tents turn straight into the half-timbered house when the village
  starts. That house has cream plaster walls, glowing yellow windows on three sides, a thin flat roof, a stone footing,
  often a stone chimney, and in the village 38 % of the bigger houses get an orange tile or blue slate roof. Every one
  of those is late-medieval or later. A first farming village had none of them.
- **The planned middle step was lost.** Research 07 and the Growth Lab had a hamlet step (wattle huts, thatch) between
  tent and half-timbered house. The live code goes tent → half-timbered house (`Pieces.Draw`, `PieceKind.Home`).
- **What says "old" at toy scale:** a roof bigger than the walls (thick, rounded thatch that comes down low); mud-brown
  walls; no glass (dark shuttered holes, a door glow at night instead of lit windows); smoke from the roof, not from a
  chimney; posts in the ground with no footing; woven fences. "Established" is the reverse: limewashed walls, shingles
  or tiles, a stone footing, a chimney, small lit windows, stone or picket fences.
- **Proposal:** six looks in all, two per era, each a clear step up:
  camp *bare tent → dressed tent*; village *wattle hut → longhouse*; town *timber-framed house → the full town house*.
  The rule: a house gets its second look once it is old enough **and** its turn has come by distance to the green, so
  the upgrade spreads outward from the centre. New houses at the edge always start in the first look.
- **How it is watched (recommended):** materials pile up by the door first (works offline); the change itself is a
  short roofing beat played while the player watches (ladder, two people, the roof swapped in three strips). The first
  upgrade of each era is a staged moment; the rest are ordinary life.
- The closest reference is **Foundation**: tier 1 wattle and daub, thatch, woven fence; tier 2 half-timbered, shingles,
  stone fence; tier 3 masonry. Our ladder is almost the same, which is a good sign that it reads.

## 1. What the houses look like now

### 1.1 The code

| Where | What it draws |
|---|---|
| `View/Pieces.cs:28-41` (`Draw`, `PieceKind.Home`) | Camp: a teepee (hide or canvas, a painted band). Village and town: `House(...)`, the same half-timbered box for both, with one storey in the village and two in the town |
| `View/Pieces.cs:325-366` (`House`) | A stone footing slab; a plaster box for walls; 4 thin timber corner posts and one timber band (no braces, no studs); **lit windows on the front and both gable ends** (emissive `WindowLit`, they glow at night); a sill; a roof of **two flat slabs 0.034 thick**; a door; optional square stone chimney |
| `View/Pieces.cs:307-318` (`RoofColor`) | Village `Auto` roof: 62 % thatch, 23 % terracotta, 15 % slate. Town: 25 / 45 / 30 |
| `View/Pieces.cs:320` (`Wall`) | Walls `Plaster` #EFE3CC or `PlasterWarm` #E8D2AE: both near-white cream |
| `View/SimLayout.cs:340-363` | Village and town homes: `big` (door on a path, or any town house) gets full size, an `Auto` roof and a chimney half the time; small ones are 0.82 × and thatched. Town houses on a road or within 1.1 u of the green get two storeys |
| `View/Pieces.cs:82-128` | Village tavern, workshop, bakery and shop also use `House`: same look, terracotta or slate roofs |
| `Sim/Settle/SettleState.cs:58` | Each lot already has `foundedMonth`: the house's age is known |
| `Sim/Settle/Settlement.cs:1152` (`RebuildOrder`) | Standing lots sorted by distance to the green: the era moment already rebuilds from the centre outward (`SimLayout.Fill(eraOf)`) |
| `View/Beats/VillageScenes.cs:277` (B57.d `HomeMend`) | Signed off: a ladder against the front wall, three hammer taps, then a flower box, painted door or herbs that stay (at most 3) |

So two things already point the right way: a centre-first order exists (`RebuildOrder`, and the town's two-storey rule
by road and green), and homes already collect small extras over the years (B57.d). What is missing is a look that
starts rough and a step that happens over time instead of all at once at the era change.

### 1.2 Which parts read "too modern"

Judged on the code and on `docs/design/results/p8/polish/209_leaders_village.png` (a village at dusk).

| Part | Today | Why it reads modern | Weight |
|---|---|---|---|
| Walls | One clean cream box, sharp edges, perfectly straight | Reads as fresh render or stucco. Early daub was the colour of the earth it came from; limewash came later and was never this even | High: the biggest surface after the roof |
| Windows | Glowing yellow panes, 3–5 per house, on three sides | Glass that glows = glazed windows, which peasant houses mostly lacked until the 16th century; shutters or no windows at all | High at night: the village looks like a lit suburb |
| Roof shape | Two thin slabs, eaves high off the ground, wall taller than roof | Reads as tile or sheet. Thatch is thick, rounded at the eaves and ridge, and comes down low; on early houses the roof is most of the house | High |
| Roof colour | 38 % of big village houses orange tile or blue slate | Tile and slate are town materials; blue slate reads modern at phone size (the screenshot's blue roofs stand out first) | High |
| Chimney | Square stone chimney on half the big houses | Peasant houses had an open hearth and a smoke hole or louvre; chimneys spread into ordinary houses only in the early modern period | Medium |
| Footing | A stone slab under every house | Early houses had posts dug into the ground; stone footings and sill beams came later | Low (small, but easy) |
| Timber | Four corner posts and one band | Reads as trim on a modern box, not as a frame | Medium |
| Sameness | Every village house is the same box, new or 40 years old | Nothing says "this one is old, that one is new" | The point of #686 |

Kept as signed off, not counted against: the lantern on an iron arm by every door (the lamplighter's round, 2026-11-24).
It is a late-looking detail, but it is approved; see open question 7.

## 2. What other games do

| Game | Steps | What changes visually | Animated or watched? | Trigger | Source |
|---|---|---|---|---|---|
| **Foundation** (Polymorph) | 3 quality tiers × 3 density tiers | T1 wattle and daub walls, thatch, woven wattle fence; T2 half-timbered, shingle roof, stone fence; T3 masonry plus half-timber, "elegant stone fencing". Density: the house grows until it fills its fence | An upgrade jumps to a *late* construction stage, so the house does not look newly built | Automatic when the neighbourhood is desirable, beautified, and a richer villager lives there. Downgrades too | [wiki](https://wiki.polymorph.games/foundation/Housing), [devlog 17](https://www.polymorph.games/foundation/news/2023/08/22/devlog-17/) |
| **Manor Lords** | Burgage plot level 1–3, plus extensions (a second house, a backyard) | After the upgrade the house is "noticeably taller and better kept"; level 3 costs roof tiles [visual of the tiles unverified] | Yes: a construction phase, people bring timber and planks | Player presses Upgrade once needs are met (church, well, food, clothes, tavern) | [guide](https://www.gamerguides.com/manor-lords/guide/basics/buildings/burgage-plots-guide-levels-designs-extensions-and-more), [VideoGamer](https://www.videogamer.com/guides/manor-lords-burgage-plots-upgrade) |
| **Anno 1800** | 5 residence tiers | A new model per class. Devs: farmer houses have "a personal touch"; early settlements look "more natural and less structured", order comes with progress | Swap with a short effect [unverified] | Player upgrades a full house whose needs are met | [Anno Union devblog](https://www.anno-union.com/en/devblog-residential-tiers/) |
| **Pharaoh** | 20 tiers, crude hut → palatial estate | Size and material climb; houses merge into bigger footprints [unverified] | Instant swap | Automatic from goods and services; devolves when lost | [Akhenaten wiki](https://dalerank.github.io/Akhenaten/wiki/player/buildings/housing.html) |
| **Caesar III** | Tent → shack → hovel → casa → insula → villa | Each a new sprite; "one of the best visual indicators of the progress of your city" | Instant swap | Automatic from services and desirability | [Caesar 3 manual](https://www.caesar3augustus.com/book/housingdesirability/start) |
| **Banished** | Wooden house, stone house (6 styles each) | Different building | The old house is torn down and the new one built on the spot; occupants move out meanwhile | Player orders it | [wiki](https://banished.fandom.com/wiki/Wooden_house) |
| **Farthest Frontier** | Shelter → homestead → large house → manor | "You will see the shelters upgrading into finer and finer homes" | Construction [unverified] | Desirability, well, food types, herbs | [official site](https://www.farthestfrontier.com/?p=1201) |
| **Ostriv** | House upgrade levels | After each upgrade the player picks an add-on for the house; yard size sets the workshop | Player-built | Money, player | [ModDB devpost](https://www.moddb.com/news/everything-to-know-about-the-homestead) |
| **Townscaper** | None: context decorates | Arches, stairs, gardens and fences appear from what stands around a block | Pops in as you place | Neighbours | [Wikipedia](https://en.wikipedia.org/wiki/Townscaper) |
| **Dorfromantik** (Medieval biome) | A cosmetic period skin | Period props sell the age: wells get a small roof and a bucket winch | — | — | [GameGrin](https://www.gamegrin.com/news/dorfromantik-announces-anniversary-plans/) |
| **The Settlers** series | Construction sites | Builders hammer, the building rises in stages; in Settlers 7 a builder adds planks as carriers bring them [stages unverified] | Yes, the work is the show | Player places | [Prima, Settlers 7](https://primagames.com/eguides/settlers-7-paths-to-a-kingdom/walkthrough/game-basics/buildings) |
| **Animal Crossing: New Horizons** | Tent → house → bigger house | Bigger, new roof | **No**: it happens overnight [unverified] | Paying the loan | — |

Not found: a verified account of Kingdoms and Castles' or Against the Storm's house upgrades (the Hooded Horse wiki
refuses automated reads).

A cheap build-up trick from 2D city builders: five frames of the finished building with parts erased and building
parts filled in, so it rises from the ground plan ([Game Developer](https://gamedeveloper.com/design/city-builder-games-make-build-up-animations-cheaply)).
For us the 3D version is a roof drawn in strips.

**Lessons for us**

1. **Material ladders read.** Foundation's wattle → half-timber → masonry, with thatch → shingle and wattle → stone
   fences, is almost exactly what history says (§3), and players tell the tiers apart without labels.
2. **The fence and yard carry half the change.** Foundation and Ostriv put the step in the yard as much as the house.
3. **Upgrades should not look newly built.** Foundation changed its upgrades to start from a late construction step
   for this reason. An old house that gets a new roof should keep its old walls and its extras (B57.d).
4. **Watched work beats a swap.** The games people remember for this (Manor Lords, Settlers, Banished) show the people
   doing it. The swap games (Caesar, Pharaoh, Animal Crossing) rely on the player noticing afterwards; in a box you
   check in on, a swap would mostly be missed.
5. **Nobody upgrades centre-first by design** in the games checked: their triggers are services and desirability,
   which only tend to be best near the centre. Ours makes it the rule, which is simpler and easier to read.

## 3. How real houses changed

The game is not England, but the open-air museums give the clearest, best-documented sequence.

| Stage (rough dates, NW Europe) | Walls | Roof | Smoke | Windows | Ground | Yard | Where to see it |
|---|---|---|---|---|---|---|---|
| Pit house, small hut (5th–9th c.) | Planks or wattle, low | Thatch down nearly to the ground | Through the thatch or a gable hole | None | Sunken floor, posts in the ground | Wicker fence | West Stow: about 70 sunken-floored buildings and 8 halls on the site, reconstructed from 1973 ([Wikipedia](https://en.wikipedia.org/wiki/West_Stow_Anglo-Saxon_Village)). Ribe: wattle houses, thatch, wicker fences ([Ribe VikingeCenter](https://www.ribevikingecenter.dk/en/explore/viking-farm-buildings)) |
| Hall, longhouse (7th–13th c.) | Wattle and daub between earthfast posts, or planks | Thick thatch (straw, reed); shingles on big halls | Open hearth, smoke out of gable holes or a hole in the roof | A few small openings, shutters at best | Posts set in the ground | Byre under the same roof | Butser's Anglo-Saxon hall from Chalton A1, 2022; earthfast posts, wattle and daub, reed and straw thatch ([Wikipedia](https://en.wikipedia.org/wiki/Butser_Ancient_Farm)). Ribe's longhouse: oak posts and 5 000 shingles. Lauresham: a Carolingian manor c. 800, 21 buildings, "windows, gable holes and entrances as well as two open fireplaces" ([Kloster Lorsch](https://kloster-lorsch.de/en/freilichtlabor-lauresham-laboratory-for-experimental-archaeology/projects/indoor-climate/)) |
| Peasant cottage, cruck longhouse (13th–15th c.) | Wattle and daub on a real frame (crucks), later stone in stony areas | Thatch; stone slates in the west | Central hearth; "few long houses had chimneys, although some had smoke holes"; smoke holes ringed with stones against sparks | "Wooden shutters on a simple hinge" were a luxury; one-room houses often had none | Posts on flat stones last about 50 years without rotting | Separate byre at right angles after the 13th c. | Herefordshire Through Time ([page](https://htt.herefordshire.gov.uk/herefordshires-past/the-medieval-period/villages/how-were-village-houses-constructed)); Wharram Percy, a 14th-c. cruck longhouse with, "unusually", glazed windows ([English Heritage](https://www.english-heritage.org.uk/visit/places/wharram-percy-deserted-medieval-village/history/description)); Hangleton cottage at Weald & Downland, 13th–14th c., open hearth and an oven ([Wikipedia](https://en.wikipedia.org/wiki/Weald_and_Downland_Living_Museum)) |
| Yeoman's hall house (15th c.) | Close timber frame, daub infill, limewashed | Peg tiles in the south-east, thatch elsewhere | Open hall to the roof; louvres from the late 13th c. were the first step to a chimney | Unglazed, shuttered, mullioned [unverified for Bayleaf] | Sill beams on low stone walls | Fenced croft, garden | Bayleaf, a Wealden hall house with a peg-tile roof, early 15th c. ([Wikipedia](https://en.wikipedia.org/wiki/Weald_and_Downland_Living_Museum)) |
| Early modern town house (16th c. on) | Jettied timber frame on a stone ground floor | Tile, slate | Chimneys: "in almost all cases the open hearth ... was abandoned during the early modern period and a chimney built" | Glass, which "only became available midway through the 1500s" for ordinary houses | Stone footings | Paved front, workshop | [Hall house](https://en.wikipedia.org/wiki/Hall-house); [Peasant homes](https://en.wikipedia.org/wiki/Peasant_homes_in_medieval_England); [Looking at Buildings](https://www.lookingatbuildings.org.uk/types/domestic/the-medieval-house.html) |

Two further notes. The move from earthfast posts to posts on padstones and sill beams happened gradually around the
13th–15th centuries and overlapped for a long time ([Newbury Farm, Kent](https://kentarchaeology.org.uk/journal/123/newbury-farm-tonge-kents-earliest-known-aisled-hall-house);
[La Grava catalogue](https://archaeologydataservice.ac.uk/catalogue/adsdata/arch-1559-1/dissemination/pdf/La_Grava_DS_Text_files/18_Construction_Repair_Techniques.pdf)).
Campus Galli (Meßkirch) builds a 9th-century monastery town with period tools in front of visitors, with work going on
at the craft shelters every day ([Wikipedia](https://en.wikipedia.org/wiki/Campus_Galli),
[Smithsonian](https://www.smithsonianmag.com/arts-culture/worlds-weirdest-architectural-feat-building-cathedral-ninth-century-tools-180971909/)):
watching building work is a show people travel to see.

### 3.1 The cues at toy scale

What survives at a phone's zoom (a house is about 40 px tall in the full-box view) is shape and colour, not texture.
In order of how much each one carries:

1. **Roof-to-wall ratio.** Old: the roof is 2–3 × the wall height and the eaves come down to knee height. Established:
   walls as tall as the roof or taller.
2. **Roof thickness and edge.** Thatch: a thick, rounded slab with a soft ridge roll and a ragged eave. Shingle: thin,
   a grey-brown, a clean straight edge. Tile and slate: thin, coloured, a crisp ridge.
3. **Wall colour.** Mud daub (ochre-brown, darker at the foot) → patchy limewash (warm off-white) → even limewash
   with dark frame members → stone.
4. **Light at night.** Old: no lit windows; a warm line at the door and a faint glow at the smoke hole. Established:
   1–2 small lit windows. Town: several.
5. **Smoke.** Old: a thin haze from the ridge or gable hole. Established: a small louvre on the ridge. Town: a stone
   chimney.
6. **Lines.** Old: slightly leaning posts, a few degrees of jitter on the roof ridge. Established: straight.
7. **Yard.** Wattle hurdle fence and a woodpile → a hurdle fence with a gate, a herb bed, a bee skep → a picket or low
   stone wall.

## 4. Proposals

### 4.1 Era names and the ladder

The game's eras: **hunter-gatherer camp → farming village → industrious town** (game-definition.md §8; `Era.Camp,
Village, Town`). Each look must be clearly richer than the one before it, including across the era change (village
look b → town look a), so nothing looks like a step down when the era wave passes.

### 4.2 Homes: two looks per era

Sizes are today's (`SimLayout.cs:350-360`); only the drawing changes. Colours are [est], to be judged on renders.

| Era · look | Walls | Roof | Windows, light at night | Smoke | Ground, frame | Yard, extras | Change from the step before |
|---|---|---|---|---|---|---|---|
| **Camp a: bare tent** | Hide or canvas, no painted band, one patch | Poles out of the top | A door flap; the fire is the light | Through the poles | Pegged | Nothing | (first) |
| **Camp b: dressed tent** | Today's tent: painted band | Same | Door glow | Same | Same | A hurdle windbreak on the weather side, a pelt over the door, a toy (B tent toy) | Band, windbreak, pelt |
| **Village a: wattle hut** | Daub, ochre-brown (#B0906A [est]), darker at the foot; low (0.12–0.15 u) | **Thick thatch** (0.06–0.08 u), rounded eave down to about 0.1 u off the ground, weathered colour (#B59A68 [est]); a ridge roll | **No lit windows.** One dark shutter hole on the front; at night a thin warm line under the door | A thin haze from the gable hole | No footing; 2 visible earthfast posts at the door, a few degrees out of true | A low wattle hurdle at one side, a woodpile against the wall | Tents become huts: round or short-oval plan (Growth Lab's "wattle hut") |
| **Village b: longhouse** | Daub with **patchy limewash** (#DCCFB4 [est]), timber posts and one brace showing; wall height 0.2 u | Fresh thatch (`Palette.Thatch`) or, for the biggest, **shingles** (silver-grey #8F8578 [est]); thatch still the larger part of the house | One or two shuttered windows, **one** lit at night, small | A ridge louvre (a small hooded box on the ridge) | A low stone footing (today's slab, lower and rougher: 3–4 stones) | A hurdle fence with a gate, a herb bed or a bee skep; B57.d extras show | Longer plan (today's footprint), walls up, louvre, limewash, fence |
| **Town a: timber-framed house** | Even limewash, timber frame with posts, a rail and braces | Thatch or shingles; tile on the green only | 2 small lit windows, shutters open | **First chimney**: a stone stack at one gable | Sill beam on a stone footing (today's) | Picket fence, a bench by the door | Frame shows, chimney, more light. Close to today's village `House` with braces added and the glass toned down |
| **Town b: town house** | Stone ground floor, jettied upper storey in limewash | Terracotta or slate (`RoofColor` town mix) | Several lit windows, window boxes | Chimney with a pot | Stone | Low stone wall, a paved door step | Today's two-storey town home |

**Smaller homes.** Cottages (`LotKind.Cottage`) follow the same ladder one step behind in looks but not in time: a
village cottage in look b gets the longhouse's limewash and louvre but keeps thatch. [est]

**Square homes (#861 step 2b).** The houses young households build on the church square and the plaza stand at the
heart. Proposal: they are built straight in the era's look b. Open question 4.

### 4.3 The village's other buildings

Today the village tavern, workshop, bakery and shop are the same modern `House` with terracotta or slate roofs
(`Pieces.cs:86, 113, 125, 150`). Proposal: they use the **village b** materials (limewashed daub, thatch or shingles,
a louvre, no tile, no slate), with their existing signs, sheds and barrels. They are the village's shared buildings
and stand near the green. In the town they keep their own town pieces. Barns stay as they are (plank walls and thatch
already read old).

### 4.4 The upgrade rule

The owner's call: two looks per era, the centre upgrades first. A concrete rule:

1. **Built in look a.** Every new home starts in its era's look a, wherever it stands. So the edge of a growing town
   is always the roughest part. Exceptions: square homes (open question 4).
2. **Eligible:** a home becomes eligible for look b when **both** hold:
   - the era is at least **8 game years old** (about 8 real hours) [est], so the village is seen rough first;
   - the house has stood **at least 6 years** in its current look [est] (`Lot.foundedMonth`, plus a new `lookMonth`).
3. **Whose turn:** of the eligible homes, the one **nearest the green** goes next (`Settlement.RebuildOrder` already
   sorts by distance). Ties: the older house.
4. **Pace:** at most **one upgrade a game year** per box [est] (one per real hour of play or absence). A village of
   about 8–12 homes then turns over in about 10 years, leaving the edge rough for most of the era.
5. **Era change:** the existing era wave from the centre outward moves every home to the new era's look a
   (`SimLayout.Fill(eraOf)`). Optional variant (open question 3): homes still in village a skip to town a, and homes
   in village b also go to town a; nothing jumps straight to town b.
6. **Sim side:** the look is state, not view: a `look` byte and `lookMonth` on the lot, saved (save version bump),
   replayed by the time-lapse (`ReplayFrame`), and a chronicle line for the first upgrade per era. It changes no
   economy numbers.
7. **Debug panel** (CLAUDE.md rule): "Next house upgrades now", "All homes to look a / b", "Play the roofing beat".

### 4.5 How the upgrade is watched

The owner's brief: not a silent pop; ideally a builder on the roof. Three options. All three put a **material pile by
the door** first (bundles of straw or a stack of shingles) once a house is next in line, so a player who comes back
sees that something is about to happen. That works offline too.

| | **A. The roofing beat ★** | **B. Scaffold days** | **C. The work day** |
|---|---|---|---|
| What you see | Two of the household (or a neighbour): one on the ladder hands up bundles, one on the roof. The roof is swapped in **three strips from eave to ridge**, each with a `Pop` and straw or chip flecks. Then the walls get their new colour with a short brush pass (one person, a bucket). They climb down, the household comes out, one nods. ~25–35 s of view time [est] | A frame of lashed poles stands round the house for a game season; the pile shrinks; anyone passing does a HomeMend-style 3-tap beat on it. The finished look shows once the frame comes down, played when watched | Once, the whole village comes: a line passes bundles hand to hand, kids carry small ones, the eldest points, two on the roof. A meal outside the house afterwards. ~60 s |
| Reuses | B57.d ladder and taps (`HomeMend`), `Hammer`, `Chips`, `Pop`, carry poses, the washing/brush poses | KayKit `building_scaffolding.fbx` (CC0, already imported) or procedural poles; B57.d taps | Ritual crowd scenes, the long table, carry poses |
| New work | A person standing on a roof slope (pose and height), the roof drawn as 3 strips, a bucket and brush prop | The scaffold piece, a shrinking pile, a "frame down" moment | A crowd formation, a hand-to-hand pass, a meal set at a house |
| Offline | If the player is away when a house's turn comes, it **waits** with its pile (like held moments, research 16). When the player is back, it plays the next time the house is on screen; at most one per visit is played; the rest finish off-camera and leave a trace (loose straw on the ground, the ladder left leaning until dusk) | Fine offline: the scaffold is the trace | Must wait for the player; rare by design |
| Risk | The roof pose needs AnimBench work | A scaffold standing for a season clutters a tiny box and reads as a building site; 8–12 scaffolds an era | Expensive; too big for something that happens 10 times an era |
| **Use** | **Every upgrade** | Not recommended (clutter); a fallback if A's roof pose fails | **Only the first upgrade of each era**, as the staged moment |

**Recommendation: A for every upgrade, C for the first one of each era.** The pile by the door is the offline-safe
promise; the beat is the payoff. This follows #853 (staged moments scale with the town, rare first): "the first new
roof by the green" is a first and gets staged; the ninth is ordinary life and plays only if you happen to be looking.
Each beat is specced in `animation-specs.md` and iterated in AnimBench before the Editor (CLAUDE.md, animation rule).

**Is an upgrade an event?** Proposed: the **first per era** is a staged moment with a chronicle card ("The Tanners
were the first to get a new roof, by the green."). The rest are not events: no card, no choice; the book's house page
(if one comes) lists the year. They count for "people use everything": kids watch from the fence, a neighbour
brings a bundle. Add a row to `people-and-things.md`.

### 4.6 Assets

The box's style is procedural, palette-coloured, no textures (`Palette.cs` header; research 07). Every look above is
boxes, prisms and slabs the `MeshBuilder` already draws. The proposed route is the #860 lumber-mill route: references,
a Blender pass of the six looks, renders for the owner to pick, then a port to `Pieces`.

Free packs, for reference or a few props:

| Pack | License | What could help | Fit |
|---|---|---|---|
| KayKit Medieval Hexagon 1.0 (imported, `Assets/ThirdParty/KayKit/MedievalHexagon/`) | CC0 ([itch.io](https://kaylousberg.itch.io/kaykit-medieval-hexagon)) | `building_scaffolding.fbx` (option B), `fence_wood_straight` and `fence_stone_straight` (+ gates) for the yard step, `tent.fbx` | Houses themselves are tidy plaster and tile in 4 team colours: the same "too modern" look |
| Kenney Fantasy Town Kit | CC0, 160 assets ([kenney.nl](https://kenney.nl/assets/fantasy-town-kit)) | Wood walls with shutter windows, broken walls [model list from a mirror, unverified] | Tidy, modular, town-like; reference for the town looks at most |
| Kenney Survival Kit | CC0, 80 assets ([kenney.nl](https://kenney.nl/assets/survival-kit)) | Camp props (tents, fences, campfire) [contents unverified] | Camp b extras only |
| Quaternius Medieval Village MegaKit | CC0, 300+ modular pieces; Standard free, Pro and Source paid ([itch.io](https://quaternius.itch.io/medieval-village-megakit)) | Modular walls, roofs, doors, windows | Textured and detailed; no thatch found. Reference only |

None of the packs has a rough wattle-and-thatch hut in our style; the rough looks are made for the game. Record any
pack used in `docs/assets-log.md`.

## 5. Open questions for the owner

1. **The ladder:** are the six looks in §4.2 right (camp bare tent / dressed tent; village wattle hut / longhouse; town
   timber-framed / town house)? In particular, is the **wattle hut** rough enough, or should the first village look be
   a pit house (roof to the ground, no walls showing)?
2. **No lit windows in the first village:** OK that village a has only a door glow at night? The village at dusk will
   be much darker than today.
3. **At the era change,** does every house go to the new era's look a (simple, the existing wave), or do houses keep
   their look until their turn comes (the town's edge stays a village for a while)?
4. **Square homes (#861) and the village's shared buildings:** built straight in look b, as the heart of the town?
5. **Pace:** one upgrade a game year, from era year 8, houses 6 years old [all est]. Faster or slower?
6. **How it is watched:** A for every upgrade and C for the first per era (recommended), or A only?
7. **The iron lanterns by every door** (signed off 2026-11-24): keep them on wattle huts, or only from village b?
8. **Does the camp need two looks at all?** The tents were signed off; camp b is today's tent, camp a would be new.
9. **Downgrades:** never (recommended: a neglected house gets messes, not a worse look), or should a neglected house
   lose its b look?

## Sources

Games: [Foundation wiki, Housing](https://wiki.polymorph.games/foundation/Housing) ·
[Foundation devlog 17](https://www.polymorph.games/foundation/news/2023/08/22/devlog-17/) ·
[Manor Lords burgage guide (Gamer Guides)](https://www.gamerguides.com/manor-lords/guide/basics/buildings/burgage-plots-guide-levels-designs-extensions-and-more) ·
[Manor Lords upgrade (VideoGamer)](https://www.videogamer.com/guides/manor-lords-burgage-plots-upgrade) ·
[Anno 1800 residential tiers devblog](https://www.anno-union.com/en/devblog-residential-tiers/) ·
[Pharaoh housing (Akhenaten wiki)](https://dalerank.github.io/Akhenaten/wiki/player/buildings/housing.html) ·
[Caesar III housing and desirability](https://www.caesar3augustus.com/book/housingdesirability/start) ·
[Banished wooden house](https://banished.fandom.com/wiki/Wooden_house) ·
[Farthest Frontier](https://www.farthestfrontier.com/?p=1201) ·
[Ostriv homestead](https://www.moddb.com/news/everything-to-know-about-the-homestead) ·
[Townscaper](https://en.wikipedia.org/wiki/Townscaper) ·
[Dorfromantik Medieval biome (GameGrin)](https://www.gamegrin.com/news/dorfromantik-announces-anniversary-plans/) ·
[Settlers 7 buildings (Prima)](https://primagames.com/eguides/settlers-7-paths-to-a-kingdom/walkthrough/game-basics/buildings) ·
[Build-up animations cheaply (Game Developer)](https://gamedeveloper.com/design/city-builder-games-make-build-up-animations-cheaply)

History: [West Stow](https://en.wikipedia.org/wiki/West_Stow_Anglo-Saxon_Village) ·
[Butser Ancient Farm](https://en.wikipedia.org/wiki/Butser_Ancient_Farm) ·
[Ribe VikingeCenter, Hviding farm](https://www.ribevikingecenter.dk/en/explore/viking-farm-buildings) ·
[Lauresham indoor climate](https://kloster-lorsch.de/en/freilichtlabor-lauresham-laboratory-for-experimental-archaeology/projects/indoor-climate/) ·
[Campus Galli](https://en.wikipedia.org/wiki/Campus_Galli) ·
[Weald & Downland Living Museum](https://en.wikipedia.org/wiki/Weald_and_Downland_Living_Museum) ·
[Herefordshire Through Time, village houses](https://htt.herefordshire.gov.uk/herefordshires-past/the-medieval-period/villages/how-were-village-houses-constructed) ·
[Wharram Percy (English Heritage)](https://www.english-heritage.org.uk/visit/places/wharram-percy-deserted-medieval-village/history/description) ·
[Hall house](https://en.wikipedia.org/wiki/Hall-house) ·
[Peasant homes in medieval England](https://en.wikipedia.org/wiki/Peasant_homes_in_medieval_England) ·
[Looking at Buildings: the medieval house](https://www.lookingatbuildings.org.uk/types/domestic/the-medieval-house.html) ·
[Newbury Farm, Tonge](https://kentarchaeology.org.uk/journal/123/newbury-farm-tonge-kents-earliest-known-aisled-hall-house) ·
[La Grava construction and repair](https://archaeologydataservice.ac.uk/catalogue/adsdata/arch-1559-1/dissemination/pdf/La_Grava_DS_Text_files/18_Construction_Repair_Techniques.pdf)

Assets: [KayKit Medieval Hexagon](https://kaylousberg.itch.io/kaykit-medieval-hexagon) ·
[Kenney Fantasy Town Kit](https://kenney.nl/assets/fantasy-town-kit) · [Kenney Survival Kit](https://kenney.nl/assets/survival-kit) ·
[Quaternius Medieval Village MegaKit](https://quaternius.itch.io/medieval-village-megakit)

Repo: `View/Pieces.cs`, `View/SimLayout.cs`, `View/Palette.cs`, `View/Beats/VillageScenes.cs`,
`Sim/Settle/SettleState.cs`, `Sim/Settle/Settlement.cs`; docs/research/07-art-direction.md (the hamlet step);
docs/design/spikes/growth-lab.md; docs/design/era-moment.md; docs/design/people-and-things.md (B57.d);
docs/decisions.md (2026-11-14, 2026-12-01).
