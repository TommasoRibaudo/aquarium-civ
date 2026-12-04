# 25. The smokehouse and the tannery (#878)

Research for the owner, 2026-12-04. Docs only: no code, no issues. Claims marked **[unverified]** could not be checked in
a source or in the code; **[est]** is a guess.

## 0. In plain words

When the box becomes a town, the camp's three drying things go (the fish rack, the hide rack, the berries' drying mat) and
two town buildings take their work (owner, 2026-12-01, decisions.md). This doc gathers real references, looks at what the
racks do in the code today, and gives two designs for each building, in the way the lumber mill (#860) was picked.

- **Smokehouse.** Recommended: **A, the smoke hut**: a small plank-and-thatch hut with no chimney, smoke seeping out
  of the ridge and the eaves, the door open on rows of brown fish, a gable hatch for the berry loft, and the work out in
  front: a splitting table, a brine tub, a stack of alder logs. From far zoom it reads as **a hut breathing smoke**.
  Option B is a white chimney smokehouse (Bornholm), more readable as a shape but it looks like a later fishing town and
  too much like the bakery.
- **Tannery.** Recommended: **A, the tanners' yard by the water**: three sunk pits in a row (white lime, brown bark,
  dark liquor), a sloping scraping beam, two square stretching frames with pale hides, a heap of bark slabs and an
  open lean-to with hides hanging. From far zoom it reads as **pale squares on frames by a row of coloured pits**.
  Option B is a tall tanner's house with an open drying loft, which fits the town's houses but hides most of the work
  indoors.
- **The work beats stay the ones people know** from the camp: hang fish (B16.c), fan the smoke, take down, scrape a
  hide (B42.a), tip and spread berries (B17.c). The buildings add the steps around them that real smokers and tanners
  do: split, salt, feed the fire, check; soak, scrape at the beam, bark into the pit, stretch.
- **Placement:** the smokehouse by the fishers' shore, a little apart from the houses (fire). The tannery at the town's
  edge by the water, as far from the well, the square and the homes as the lot allows (smell).
- **Two things in the code to settle first** (§2.4): the fish rack already stops at the village, not the town; and the
  town already has a tanner workshop (`Pieces.Trade.Tanner`) with hides on frames and two vats.

## 1. References

### 1.1 Real smokehouses and fish smoking

| Source | What it shows |
|---|---|
| [Smokehouse (Wikipedia)](https://en.wikipedia.org/wiki/Smokehouse) | A small closed outbuilding: one door, no windows, a vent, gable or pyramid roof; meat hung high, away from vermin; a very slow hardwood fire; cold smoking for two weeks or more with salt curing; stored in the building for up to a year. Pictures of the Ballenberg open-air museum one (Switzerland) and the **reconstructed medieval smokehouse at Walraversijde** |
| [Walraversijde (Wikipedia)](https://en.wikipedia.org/wiki/Walraversijde) | A medieval fishing village near Ostend, rebuilt as an open-air museum (2000) as it stood about 1465: three houses and **a bakery and smokehouse in one building**, rebuilt from digs, paintings and manuscripts |
| [Bornholm smokehouses (bornholm.info)](https://bornholm.info/en/bornholm-smokehouses/) | Herring hung on grills or spits in big open chimneys over **alder**; dried over open flames about 2 h, then the flames put out and the fish smoked in thick light-grey smoke from the embers about 2 h more, watched all the time |
| [Royal Danish Academy, vernacular architecture (PDF)](https://royaldanishacademy.com/sites/default/files/project-downloads/venarcular_architecture_final.pdf) (via search) | About 135 smokehouses on Bornholm once, about 60 kept; small chimneys in fishermen's houses held 600 to 1,300 herring a smoke. Gudhjem was called "the town of 100 chimneys" (first smokehouse 1866). The tall white chimney is the silhouette **[unverified: from photos I recall, not a fetched source]** |
| [Aiboland museum smoke oven (Estonia)](https://aiboland.ee/en/smoke-oven/) | A fishermen's smoke oven (1918–1939) moved into the coastal Swedes' museum, used on fish-smoking days: herring, flounder, perch, plaice |
| [Friluftsmuseet Gammlia, Umeå](https://www.lonelyplanet.com/sweden/umea/attractions/friluftsmuseet/a/poi-sig/1500367/360791) | An open-air village with a smokehouse beside a windmill and a gatehouse **[unverified: listing only]** |
| [Tlingit cuisine (Wikipedia)](https://en.wikipedia.org/wiki/Tlingit_cuisine) | The fish is cleaned soon after the catch and opened along the spine, hung on big outdoor racks a few days for the slime to dry (some soak it in salt water overnight first), **guarded against bears and birds**, then smoked over alder; whole families moved into the smokehouses at the harvest |
| [Sheldon Museum, Tlingit fishing](https://www.sheldonmuseum.org/vignette/tlingit-fishing/) (via search) | Salmon dried flesh-side out on a frame outdoors or in a smokehouse; sticks across the house, the heads pointing upstream |
| [Northwest Coast architecture (EBSCO)](https://www.ebsco.com/research-starters/architecture/native-american-architecture-northwest-coast) (via search) | The plank-frame house with horizontal poles high inside as drying racks |
| ["My father's smokehouse" (Juneau Empire)](https://juneauempire.com/life/planet-alaska-my-fathers-smokehouse-2) | A family smokehouse the size of an outhouse, five racks, a metal-lined floor for the fire. The day: cut on a big outdoor table, brine in a tub (salt until a potato floats), drain on a screen, glaze, lay on racks, stack the racks inside, keep the fire going for hours, take down into pans. The door stays open while the fresh fish drip |
| [OSU extension bulletin PNW 238 (PDF)](https://webarchive.library.unt.edu/web/20090116024610/http://extension.oregonstate.edu/catalog/pdf/pnw/pnw238.pdf) (via search) | Smoking woods: alder, maple, oak, birch, fruit woods; never pine, fir, spruce or cedar |

What a person visibly does, in order: **carry the catch in → split and gut at a table → salt or brine (a tub) → hang
on rods → feed the fire, add chips, damp it down → check a fish → take down into a basket → carry to the store.**
Berries dried on trays or racks in an attic or loft is a general folk practice; I found no source tying it to
smokehouses (the owner's design, not history) **[unverified]**.

### 1.2 Real tanneries

| Source | What it shows |
|---|---|
| [Dirty business: making leather in the Middle Ages (Medievalists.net)](https://www.medievalists.net/2026/10/dirty-business-making-leather-middle-ages/) | The steps: cut off horns and hooves; soak and wash about five days; loosen the hair in lime, ash or urine (1 to 15 days); **lay the hide over a wooden beam and scrape both sides with a knife**; soften in dung or fermenting barley; tan: thick hides layered in pits then a year in liquor pits, smaller skins stirred in tubs for weeks; rinse, smooth, dry. Tanners worked by running water, often outside the walls (Bristol banned them inside from 1344); a 1355 complaint about the "abominable stench". Pictures: the Nuremberg Mendel house book (a tanner, 1440, fol. 62v) and the Behem Codex (Kraków, c. 1505) |
| [Tanning in the seventeenth century (NPS, Jamestown)](https://www.nps.gov/jame/learn/historyculture/tanning-in-the-seventeenth-century.htm) | Hides rinsed in the stream; about 2 months in a lime vat, scraped of fat and hair; months in weak lime; about 3 months in a pit **layered with oak, beech or willow bark**, a foot of bark on top, **trodden down** and kept wet; then currying with oils. Vats about 12 ft square, sunk in the ground, filled by turning part of a stream |
| [Tanning (leather) (Wikipedia)](https://en.wikipedia.org/wiki/Tanning_(leather)) | An "odoriferous trade" pushed to the town's edge; pictures: "Tanner, Nuremberg, 1609", "Tanning, 1880", peeling hemlock bark for a tannery (1840s), hand scudding in Marrakech |
| [Jost Amman, *The Tanner* (1568)](https://www.printsandprinciples.com/2024/05/jost-ammans-woodcut-tanner-1568.html) and [*Der Gerber*, British Museum](https://www.britishmuseum.org/collection/object/P_1904-0206-103-99) | The classic pose: **a hide draped over a sloping beam, the tanner leaning over it with a two-handed knife**, pits and a stream behind |
| [Nuremberg house books viewer](https://online-service.nuernberg.de/viewer/fullscreen/3fa3504a-035a-4828-a448-363bc7491758/78/) | The Mendel and Landauer house books, public domain: one craftsman per page at his tool (a tanner among them) |
| [Herefordshire through time](https://htt.herefordshire.gov.uk/1197.aspx), [Fountains Abbey tannery (Sheffield)](https://cistercians.shef.ac.uk/fountains/buildings/outer_court/tannery.php) (both via search) | Ground oak bark stood in water for weeks to make the liquor; the abbey's tannery in the outer court by the river **[unverified: page refused the fetch]** |
| [Schiltach tanners' quarter](https://www.schwarzwald-ferienhaus.net/en/info/black-forest/history-of-the-tanner-s-house/) (via search) | Half-timbered tanners' houses (17th–18th c.) on the river, the work done at the waterfront. German tanners' houses with **open, slatted drying lofts** under the roof are a well-known type **[unverified: not confirmed in a fetched source]** |

Visible steps at toy scale: **carry a hide in → drop it in the lime pit → stir and lift with a pole → drape over the
beam → scrape with a two-handed knife (hair falls) → break bark and tip it into the bark pit → layer the hide, tread
it down → lift out, lace onto a frame to dry → take down, fold, carry off.** Real tanning takes up to a year; at toy
scale every stage stands in the yard at once, and the sim's count moves the hides along.

### 1.3 How games show them

| Game | Smokehouse | Tannery |
|---|---|---|
| Farthest Frontier ([buildings, bloxodes](https://bloxodes.com/wiki/farthest-frontier/buildings)) | "Smokes meat and fish to extend their usable life", 1 smoker, available from the start | "Turns hides into hide coats", 1–4 tanners |
| Manor Lords ([Hooded Horse wiki](https://wiki.hoodedhorse.com/Manor_Lords/Tannery), [Game8](https://game8.co/games/Manor-Lords/archives/452203)) | none found | Hides (hunting camp, goat shed) to leather, 3 workers; the hides hang on frames round a small yard **[unverified: from memory of the game, not checked in images]** |
| Against the Storm ([wiki](https://wiki.hoodedhorse.com/Against_the_Storm/Smokehouse)) | a production building (page refused the fetch) | — |
| Banished ([gamepressure](https://www.gamepressure.com/banished/production-of-food/z1608c)) | none: the hunting cabin gives venison and leather directly | none |
| Widelands, Frisians ([smokery](https://widelands.org/encyclopedia/frisians/buildings/frisians_smokery)) | a smokery for fish and meat | — |
| Kingdom Come, Haven & Hearth, Going Medieval ([KCD](https://kingdomcomedeliverance.wiki.gg/wiki/Smoked_food), [smoke shed](https://ringofbrodgar.com/wiki/Smoke_Shed), [GM](https://progameguides.com/going-medieval/how-to-make-smoked-meat-in-going-medieval/)) | smoke houses or sheds for smoked meat | — |

What makes them read at small scale (my reading of the genre, **[unverified]** per game since I did not compare
screenshots): for a smokehouse, **a smoke plume and something hanging** (fish or meat in a row); for a tannery, **hides
stretched flat on square frames** (a shape nothing else in a town has) and **vats or pits**. The town's tanner workshop
already uses exactly these two (§2.3). Strategy games mostly read their buildings through the HUD; in a box seen only
through the glass, the props must carry it.

## 2. What the game has today

### 2.1 The three things being replaced

| Thing | Where | Era (code) | Work beats | Life beats |
|---|---|---|---|---|
| **Fish rack** | `FishRackPieces.Rack`/`HangingFish` (A-frame, ridge pole, up to 12 fish by the tail, silver-blue fresh, brown and curled dry), `Life/FishRackSpot.cs`, `LifePlanner.FishChain.cs` | **camp only**: `FishRackOn => era == Era.Camp && sim.EcologyOn` (`LifePlanner.FishChain.cs:23`) | carry the `FishBasket` from the pond; `HangFish` (arm x 150, 0.6 s a fish, the fish `Pop`s on) then fan the smoke (arm z at 2 Hz, 2 s) (B16.c); a small smoky fire under it, a grey puff every 0.8 s while fish hang (#429); `TakeDownFish` into the basket, carried to the stash pile; the rack moves off a path (B27) | kids count the fish, a kid sneaks one and gets caught (B42.c–d); the pup steals a fish (B56); the boat's sorter goes on to the rack (B77.a) |
| **Hide rack** | `Pieces.HideRack` via `CampView.UpdateFrame` (A-frames, pelts with dark edge and cream lacing, a folded pile at its foot), `LifePlanner.Tents.cs` `HideFrame` | **every era**: no era gate in `HideFrame` or `UpdateFrame`; it shows whenever `sim.HidesTotal > 0` | `ScrapeHide` with the `Hammerstone` (`LifePlanner.Work.cs:185`, the camp's hand work, only while a hide hangs), B42.a | kids run under the hide rack (B42.b) |
| **Drying mat** | `View/CampLife.Berries.cs`, `Life/BerryRabbitLife.cs` | **camp and village**: `MatEra` (`BerryRabbitLife.cs:31`) | late summer: tip the basket on the mat (B5.a's tip), kneel and spread with both hands (2 s); the patch darkens over the days; sacked to the stash in early autumn (B17.c) | the songbird at the bush (B17.b, not the mat) |

So "the town's racks go" means three different cuts in the code: the fish rack already goes at the **village**, the
mat at the **town**, the hide rack **never** (yet).

### 2.2 The lumber mill precedent (#860)

`Pieces.Lumbermill` (`View/Pieces.cs:1160-1250`): drawn in the design's own units (a 0.6 × 0.5 yard, +x right, -z the
front) and scaled evenly to the lot, about 1,500 triangles. A thatched plank shed at the back left with boards drying
inside, a sawpit at the front with a half-sawn log and the pit saw, a 4-3-2 log pile with pale ends to the camera, a
plank stack, a stump with an axe. The town swaps the sawpit for a frame saw at `PitSpot`. Lots for comparable kinds:
lumber mill 0.44–0.48 × 0.38–0.42, workshop 0.40–0.44 × 0.38–0.42 (`Sim/Settle/Encyclopedia.cs:116, 162`). A town piece
may use 4,500 vertices (`PiecesTown.TownPieceVertexBudget`). The process the owner liked (prompt file
`docs/prompts/polish-861-862-p9.md:16`): references, abstract into the style, Blender to `View/Palette.cs`, port into
MeshBuilder calls, renders and an in-game shot for the pick.

Palette colours that fit: `Timber`, `WoodLight`, `Bark`, `Thatch`, `Slate`, `Stone`, `Plaster`, `Hide`, `Canvas`,
`Mud`, `Ember`, `FireSmoke` (#D9D2C8), `Water`. The fish colours live in `FishRackPieces` (fresh blue-silver, dry brown).

### 2.3 The tanner that already exists

The town's workshop has three trades, and one is the tanner (`View/PiecesTown.cs:16, 334-347`): a timber-framed house
with a slate roof, and in the yard two hides stretched on leaning frames and two soaking vats (one mud-topped, one
ember-brown), drawn 1.25× so the trades read apart, plus a `Palette.Hide` sign. It has no people's work of its own
(people-and-things.md: "The town's workshops are weaver, tanner and cooper (no sparks)").

### 2.4 Two things to settle first

1. **The village gap.** In the village the catch already goes straight to the stash on the fish stick (`FishCarry`,
   `FishDest`), the mat still lies out and the hide rack still stands. If the smokehouse only comes with the town, the
   village has no smoking at all. Either that is fine (the village eats fresh fish), or the fish rack should run in the
   village too until the smokehouse comes (one-word change to `FishRackOn` [est]). Owner's call (Q1).
2. **The tanner workshop.** A tannery building and a workshop that shows the same trade would be two tanneries. Simplest:
   the tannery *is* the tanner trade, given its own lot kind and design, and the workshop keeps weaver and cooper (Q2).

## 3. The smokehouse

Size for both: a lot like the mill's (about 0.46 × 0.40), drawn in 0.6 × 0.5 design units. A doll's head is about at the
eaves of a camp hut [est], so the door must be at least doll-height and the rods inside low enough to reach.

### Option A: the smoke hut (recommended)

*Walraversijde, the Tlingit and Alaska family smokehouses, the Swiss and Swedish open-air ones.*

- **Silhouette.** A small square hut at the back left, walls of upright planks (`WoodLight` / darker boards as the mill),
  a steep thatched roof (`Thatch`, darkened toward the ridge by soot: a `Bark`-tinted band) with **no chimney**: a
  low gap under the ridge cap at both gable ends. The door is open on the front side; inside, three rows of fish on rods
  across the hut, brown and curled (the `DryBack` colours), lit orange from below by the embers (a small `Ember` glow).
- **The loft.** Above the door, in the gable, a small square hatch with a ladder leaning under it; through the hatch,
  the edge of a flat tray with a purple patch (the berries, B17.c's colour). Shown only from late summer to early
  autumn, as the mat is today.
- **The yard (front).** A splitting table (a plank on two stumps) with a fish lying open on it and a short knife; a
  brine tub (a low `Bark` prism with a `Water` top) and a salt sack; a stack of short alder logs (pale ends, the mill's
  log style at half size) and a basket of chips; a bench along the hut's warm side wall.
- **Far zoom cue.** **Grey smoke seeping from both gable gaps and through the thatch** (the existing grey `Steam` puffs,
  two or three emitters along the ridge instead of one, slow and wide), plus the dark doorway with the brown rows. No
  other town building smokes from its whole roof; the bakery and houses smoke from a chimney.
- **Why A:** it is the same hand-built family as the sawyers' yard (planks, thatch, tools out in the yard), it is the
  camp rack grown up (the same fish, the same smoke), and all the work happens outside where the camera can see it.

### Option B: the chimney smokehouse

*Bornholm's herring smokehouses, Gudhjem's "100 chimneys".*

- **Silhouette.** A low whitewashed hut (`Plaster`) with a `Slate` or `Thatch` roof and **one tall square chimney**,
  wide at the foot and tapering, taller than the hut (the tallest thing on the lot). The chimney's foot is a big open
  hearth hatch on the front, and in it hang **rods of small silver-then-gold fish** over the fire.
- **The loft.** A lean-to on the side with slatted walls (gaps between the boards): trays of berries inside, seen
  through the slats.
- **The yard.** A fish table, salt barrel, alder woodpile, a pile of empty rods leaning on the wall.
- **Far zoom cue.** The white tapering chimney with a steady plume: a strong shape no one could miss.
- **Against B:** it is a 19th-century Danish fishing town, a step more "industrial" than the rest; the town's bakery and
  houses already have chimneys, so at far zoom the shape says "a building with a fire" rather than "fish"; and the work
  happens in one hatch, which is a small window for the camera.

### Work uses (both options; A's spots)

Each step reuses a beat that exists where it can (names from animation-specs.md and `ActivityKind`).

| # | Step | Who, when | Beat |
|---|---|---|---|
| W1 | **Catch in.** The fisher walks the `FishBasket` from the pond to the splitting table, sets it down | after each fishing block (the FishChain carry, its destination moved from the rack to the table) | existing carry; `FishDest` = the smokehouse |
| W2 | **Split.** Fish out of the basket onto the table, three quick knife strokes, the fish `Pop`s flat and open (a split shape: two halves) | the smoker (a new role, the rack keeper's heir: `RackKeeper`) | new small beat: arm x 100 ↔ 70 at 3 Hz for 1 s per fish [est] |
| W3 | **Salt.** Drop the split fish in the brine tub (a `Ring` on the water), or a hand into the sack and a sprinkle over the table | same | `Pop`, `Ring`; the sprinkle is B17.c's spread at half amplitude |
| W4 | **Hang.** Carry a rod of fish into the hut; inside the door, `HangFish` (arm x 150, 0.6 s a fish), the rod's fish appear in the brown rows after a day | same | **existing HangFish** |
| W5 | **Feed the smoke.** Crouch at the fire hole by the door, put an alder log in, then a handful of chips from the basket; the smoke thickens for 10 s (puff rate up); then the fan (2 s) | morning and evening, while fish hang | **existing** `FeedFire` (ChoreBeats.Feed) + the B16.c fan |
| W6 | **Check.** Lift one fish off a rod, press it with a thumb, sniff (head down, three quick nods), nod and hang it back, or put it in the basket | once a day | the dog's `Sniff` on a doll [est] |
| W7 | **Take down.** `TakeDownFish` into the basket, carried to the stash / store | when `FishDryOn` > 0 | **existing** |
| W8 | **Meat.** After a deer hunt, the hunters bring meat strips; one hangs them beside the fish (strips, not fish, on one rod) | after a hit (B13.b) | existing "Hang meat on the rack" view, moved |
| W9 | **Berries to the loft.** Late summer: a gatherer climbs the ladder with the basket, tips it onto the tray in the hatch (B5.a's tip) and spreads (B17.c), the purple patch darkens over the days; early autumn: the sack comes down the ladder to the stash | the mat's months (`SpreadMonth`, `SackMonth`) | **existing** B17.c beats; the ladder climb from the roof-bird beat (B54) |

3-s read: "they hang fish in a smoking hut and keep its fire going".

### Life uses

| # | Use | Who | Beat |
|---|---|---|---|
| L1 | **A kid sneaks a fish** from the take-down basket by the door, the smoker turns, the kid runs with it (B42.d, the count drops by one) | kids, sometimes | **existing**, moved |
| L2 | **Kids run through the smoke**: two kids chase each other through the plume at the gable, flap their arms in it, one coughs and both laugh (`Laugh`) | kids, on still days, while the smoke is thick | new, built from the run and laugh beats |
| L3 | **The warm wall.** In the cold months grown-ups sit on the bench along the hut's warm side, hands out to it; an old one dozes there | grown-ups, winter evenings | existing sit; the nap from B44.b |
| L4 | **A smoked fish shared**: at the take-down, the smoker hands one fish to whoever is waiting on the bench; they tear it in two and eat | grown-ups, sometimes | the give beat [est], eat |
| L5 | **The smell.** A passer-by stops at the yard's edge, lifts the head, sniffs and smiles, walks on | anyone, while the smoke is thick | `Sniff` + nod |
| L6 | **The pup** tries for a fish on the table and is shooed (B56's "shooed off the meat") | the pup, if a dog lives in the town | **existing**, moved |

### Cheats

"Smokehouse now (jump to a town)", "Catch to the smokehouse", "Split and salt now", "Hang the rods now", "Feed the smoke
now", "Check a fish", "Take down the smoked fish", "Meat to the smokehouse", "Berries to the loft now" (press again: "Sack
the loft"), and for life: "Kid sneaks a fish (smokehouse)", "Kids run through the smoke", "Warm wall now", "Share a smoked
fish", "Sniff the smoke". The existing "Smoke the rack now" and "Drying mat now" answer in the town with a pointer to
these, as `CampLife.Berries.cs:170` already does.

## 4. The tannery

### Option A: the tanners' yard by the water (recommended)

*Jost Amman's tanner, the Jamestown pits, Medievalists' steps, the Nuremberg house books.*

- **Silhouette.** Low and open, like the sawyers' yard. At the back an open-fronted **lean-to** (thatch or bark-slab
  roof on four posts) with two or three hides hanging from a pole under it. In front, **three square pits sunk in a row**,
  timber-lined rims (`Timber`), their tops three colours: **white-grey lime**, **bark brown**, **dark liquor** (`Mud`
  darkened). Beside them the **scraping beam**: a log sloping from the ground to hip height on two short legs, a pale
  hide draped over it, the two-handed knife lying across. To one side **two square stretching frames** (four poles, the
  hide laced in the middle with cream cord, the camp hide rack's lacing), standing upright and turned to the camera. A
  **heap of bark slabs** (`Bark`, curled) and a chopping block with a mallet. A long-handled pole leaning on the lean-to.
- **Far zoom cue.** **Pale squares** (the stretched hides, `Hide` and `Canvas`) on upright frames, and the **row of three
  coloured pits**. Nothing else in the town has either shape.
- **Placement.** On the water's edge so the pits read as "fed by the pond", at the town's edge.
- **Why A:** every step is out in the open and has its own prop; it is the hide rack grown up (the same pelts, lacing and
  scraping); it fits the sawyers' yard; and it is what the paintings show.

### Option B: the tanner's house with a drying loft

*The tanners' quarters of Schiltach and other German towns: tall houses on the river with open drying lofts.*

- **Silhouette.** A tall narrow half-timbered house (`Plaster`, `Timber`), the top storey **open on the long side**: a
  slatted gallery under the eaves with hides hanging in it. In the yard below, two round vats (as the workshop's today)
  and one beam under a small roof.
- **Far zoom cue.** A house whose top floor is hung with brown hides.
- **Against B:** at far zoom a tall house reads as "another house"; the hides in the loft are small and in the roof's
  shadow; most of the steps (liming, the pits) happen inside or behind; and it is close to the existing tanner workshop
  (§2.3), so it would feel like a reskin.

### Work uses

| # | Step | Who, when | Beat |
|---|---|---|---|
| W1 | **Hide in.** A hunter carries a rolled hide on the shoulder to the lime pit, drops it in (a `Ring`, the white top ripples) | after a hunt (`HidesDrying` +1) | carry with the `Hide` prop [est], `Ring` |
| W2 | **Stir the lime.** The tanner pushes and turns the hides with the long pole (two-handed, lean forward and back, 1 Hz, 3 s) | daily, morning | the cook's stir, scaled up to the pole |
| W3 | **Lift and drape.** The pole hooks a hide out, it drips, the tanner hauls it over the beam | when a hide is due | new: lift (`Back` ease), drip (`Ring` under it) |
| W4 | **Scrape at the beam.** Lean over the beam, two-handed knife, long strokes down the slope (arms x 120 → 60, 1 Hz, 6 s), tufts of hair fall (a `Chips` puff in `Hide` brown) | the tanner | **existing ScrapeHide**, the `Hammerstone` swapped for a two-handed knife; Jost Amman's pose |
| W5 | **Bark.** Break a bark slab on the block with the mallet (`Hammer`, `Chips`), carry the pieces in an armful and tip them into the bark pit (B5.a's tip) | a helper, a few times a day | existing Hammer, tip |
| W6 | **Tread the pit.** One climbs onto the bark pit's rim and treads in place (knees up, slow, 4 steps), the brown top dents | sometimes, after the bark | new, from the walk [est] |
| W7 | **Stretch.** Lift a hide from the dark pit, carry it to a frame, lace the four corners (a hand to each corner, 0.5 s each), the hide snaps flat (`Jolt`) | when one comes out | new, built from the hang beat |
| W8 | **Take down.** The dry leather comes off the frame, folded twice, onto the folded pile; carried to the workshop or stash | when dry | the hide rack's folded pile, the take-down beat |

3-s read: "they soak hides in pits, scrape them on a beam and stretch them on frames".

### Life uses

| # | Use | Who | Beat |
|---|---|---|---|
| L1 | **Noses pinched.** Kids walking past put both hands to their faces, run past the yard and stop beyond it, laughing; a grown-up passing just walks a little faster, head turned away | kids often, grown-ups sometimes | new: hands to face (arm x 150, elbows in), run, `Laugh` |
| L2 | **The dare.** One kid creeps to the lime pit's rim, peers in, jumps back when the tanner turns; the others cheer (the kids' dare pattern from #404) | kids, sometimes | dare beats |
| L3 | **Drum on a hide.** A kid taps a stretched hide on its frame with both hands, the hide jiggles (`Jolt` per tap), another dances; the tanner shoos them off | kids, sometimes, a dry hide on the frame | new, from the stew-pot drum (B54) |
| L4 | **Hide and seek** behind the hanging hides in the lean-to (B42.b's duck-under) | kids | **existing** cover |
| L5 | **The tanner washes.** End of the day, the tanner kneels at the water, scrubs the arms, sniffs one, pulls a face, scrubs again | the tanner, evening | wash beat [est], `Sniff` |
| L6 | **Break on the bark heap.** Midday, the tanner and a helper sit on the bark heap with a cup (B57.i, the mill's log-pile break) | grown-ups, midday | **existing** |
| L7 | **Show the leather.** A neighbour comes by, the tanner holds up a finished piece, the neighbour feels it and nods | grown-ups, sometimes | show-off beat (B58 style) [est] |
| L8 | **The dog** sniffs at the scraps under the beam and is shooed | a dog, if any | existing shoo |

Tone: the smell jokes are fond, never mean to the tanner (writing-events.md, closed world: it is just the tanners'
yard everyone knows).

### Cheats

"Tannery now (jump to a town)", "Hide to the pit", "Stir the lime", "Scrape at the beam now", "Bark into the pit", "Tread
the pit", "Stretch a hide", "Take down the leather", and for life: "Kids hold their noses", "Kids' dare at the pits",
"Kid drums on a hide", "Tanner washes up", "Break on the bark heap", "Show the leather". "Path over the hide rack" and
the camp's "Tend the racks now" answer in the town with a pointer here.

## 5. Placement

- **Smokehouse:** near the fishers: on the pond's shore side of the town, close to where the boat and fish basket are, so
  W1's carry is short and watchable. A little apart from the houses (real smokehouses were outbuildings because of the
  fire risk [est]). Not in the square. In `Encyclopedia` terms: water near, homes not adjacent [est].
- **Tannery:** at the town's edge, by the water (the pits read as filled from it), as far as the lot allows from the
  well, the square, the church's square and the homes. The box has a pond, not a river, so "downstream" becomes "the far
  side of the pond from the well" [est]. Upwind is not a thing the sim knows; the windmill's sails turn with a wind
  direction, which could push the tannery downwind of the houses if it is cheap [est].
- **Both:** neither should land on a path cell, as for the racks (`RackSites`).

## 6. The day the racks go

The town's arrival is a visible moment, so the racks should not just vanish. Reuse B27 (the rack is taken down and set
up again, `RackMoveBeats`): at the first quiet hour after the smokehouse stands, two grown-ups lift the last fish off
the rack, pull the poles and **carry them to the smokehouse**, where the poles become a rod in the hut; the same for the
hide rack to the tannery (the pelts carried over the shoulder) and the mat rolled up and carried to the loft. Cheat:
"Town comes: the racks move". This is cheap (the beat exists) and it tells the player where the work went.

## 7. Recommendation

1. **Smokehouse A (the smoke hut)** and **Tannery A (the tanners' yard by the water)**: both yards in the sawyers' yard
   family, all work outside, one far-zoom cue each (a hut smoking from the whole roof; pale squares on frames by a row of
   coloured pits).
2. Make the tannery **the town's tanner trade** (its own lot kind), and draw the workshop as weaver and cooper only.
3. Keep the rack beats as they are and move them (HangFish, the fan, TakeDownFish, ScrapeHide, B17.c's tip and spread,
   the sneak and the pup); add the steps around them (split, salt, feed, check; lime, beam, bark, tread, stretch).
4. Same pipeline as #860: Blender to the palette, renders of A and B for each, the owner's pick, port to
   `Pieces.Smokehouse` / `Pieces.Tannery`, then the beats specced in animation-specs.md (a new B-number) and signed off
   before merge, then the people-and-things.md rows.

## 8. Open questions for the owner

1. **The village gap:** today the fish rack already stops at the village (the catch goes straight to the stash there).
   Should the rack smoke in the village too until the smokehouse comes, or does the smokehouse come in the village?
2. **The tanner workshop:** the town already draws a tanner workshop (hides on frames, two vats). Should the tannery
   replace it, so the workshop is only weaver and cooper?
3. **The hide rack in the town:** in the code it never goes away today. Confirm it goes with the town, like the fish
   rack and the mat.
4. **One of each, or more?** One smokehouse and one tannery per town, or a second once the town is big (as workshops
   grow with the population)?
5. **Who works there:** a new smoker and tanner role (a job card), or the camp's rack keeper and hunters carry on?
6. **The smell:** is "kids hold their noses at the tannery" in tone, or too rude for the box?
7. **The move day (§6):** worth building, or let the racks simply go when the town comes?
