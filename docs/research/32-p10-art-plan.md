# 32. P10 art plan: the house, the postcards, bugs, gear, decorations and the airship (#454)

Research for the owner, 2026-12-04. Docs only: no code, no Unity, no issues. **[unverified]** = could not be checked in a
source (mostly how a game or film looks, from memory); **[est]** = my guess, to tune on renders and in play.
The house map (research 30) and the item catalogue (research 31) are written in parallel; where this doc lists rooms, gear
or decorations it uses the working list (Keeper's room, hallway, bathroom, kitchen, under the sofa, windowsill, attic) and
**31 wins on which items exist and what they are called**. This doc only says how each looks and where its mesh comes from.

## Summary

- **Build almost everything in code, as the game already does.** The art decision of 2026-10-29 ("code-built style kit, no
  KayKit, everything new must follow this style") and the lumber mill (#860: references, Blender design, port to
  `View/Pieces.cs`) both point the same way. Free kits (Kenney Furniture Kit, KayKit Furniture Bits, Quaternius Ultimate
  House Interior, Kenney Food Kit) are useful as **blockout and reference in Blender**, not as meshes in the build. The one
  exception today is Kenney's rowing boat (#714), recoloured in vertex colours; the same trick is open for one or two
  postcard props if a built one fails.
- **Most house objects are round things turned on a lathe** (coin, button, thimble, bottle cap, spool, chess piece, teacup,
  cork). One new `MeshBuilder.Lathe` helper (a profile spun round an axis) would build about half the decorations and gear.
- **Postcards: a small 3D set + a hidden camera, rendered once into a picture (recommended).** Each postcard is saved as a
  *recipe* (room, moment, the notable's look and gear, the bug, a seed), re-rendered when opened and cached as a PNG. The
  notable in the picture is the real doll wearing the real gear, which is what makes it theirs. The "macro photo" look
  (camera at doll eye height, a huge blurred thing in the foreground, soft background) is what makes it read as tiny. One
  still frame can afford the expensive depth of field the live game can't. The same sets later become research 20's live
  room view (option B).
- **Bugs: one code rig like `QuadDoll`** (round body segments, thin legs, two big eyes with a glint, antennae). Postcards are
  stills, so bugs need **poses, not animation**, until the live room view. The read of each bug is one feature: the ant's
  line, the cockroach's long antennae, the woodlouse's bands and roll, the moth's eye-spots, the spider's legs entering the
  frame. **The cat is never whole**: a paw, a nose and whiskers, one eye through a gap, a tail, always out of focus except
  the eye.
- **Gear needs a second layer on the doll.** `PegDollView` holds one prop at a time today (`SetProp`); work props would
  knock the gear off. Proposal: worn gear lives in its own parts (head, back, hip, right hand) and steps aside for work (the
  hand gear goes to the hip or back while the hand works). A helmet carries the role's accent colour on its rim so the role
  still reads. Gear keeps the 1.5–2× readability rule and must change the doll's outline at 30 px.
- **Decorations: three sizes.** Small (1–2 cells: coin, button, marble, die), medium (3–4 cells: bottle cap, spool, chess
  piece, shell), landmark (5–7 cells, one or two per box: teacup, rubber duck, the stolen doll). A cell is 0.1 u; a house lot
  is about 4 × 4 cells; an adult doll is about 2 cells tall.
- **Airship: a boat that rises under a linen screw (recommended hybrid).** A wicker-and-plank hull like the pond boat, a
  Leonardo aerial screw of linen on a mast that the crew turn at a capstan, two bat-wing oars that flap slowly, a painted
  pennant. Wood, linen, rope, leather, wicker. No brass, gears, pipes, rivets, gauges, goggles or smoke: those say
  steampunk. Its alternative is Lana de Terzi's 1670 flying boat under four copper spheres.

## 1. What is there to build on

### 1.1 Decisions that set the frame

| Decision | What it means here |
|---|---|
| 2026-10-29 Art direction: code-built style kit, no KayKit, everything new follows it | Kits are out of the build except as a last resort. One palette (`View/Palette.cs`), one stylised shader, flat-shaded low poly, vertex colour |
| 2026-11-07 Expeditions (research 20) | Equipment + decorations; worn gear seen in the tank; the house mostly *not seen*: postcards (also mid-trip) and a few glimpses; nobody dies; the cat is never fought |
| 2026-11-25 Airship, Renaissance-punk, "airship only" | The rope (#460) is dropped. The look is #454's (this doc); the building, the era and how it leaves the box are #453's |
| 2026-12-01 Lumber mill #860 (design B, Blender, ported to `Pieces.Lumbermill`) | The owner's preferred process: references → abstract into the style → Blender on the palette → port into `MeshBuilder` calls → renders and an in-game shot for the pick |
| Kenney Watercraft boat (#714, assets-log) | Precedent for a kit mesh in the build: one file, recoloured in vertex colours to the box's browns, texture untouched |

### 1.2 The doll and its slots (code, worktree `F:\GameDev-wt\research`)

| Where | What |
|---|---|
| `View/PegDoll.cs:18-21` | Adult proportions: `BodyH` 0.13, `ShoulderX` 0.046, `ArmLen` 0.075, `HeadR` 0.043, `HeadY` = 0.17. An adult is about **0.22 u tall**; kids are 0.68× (`PegDoll.Consts.cs`). No faces, no rig: every move is a transform of body, head and two stub arms |
| `View/PegDoll.cs:7-10` | Props are built in code at **1.5–2× real size** so they read at full-box zoom (also `life-in-the-box.md` §5). A doll is **about 30 px tall** at full-box zoom on a phone (`animation-specs.md:13`) |
| `View/PegDoll.cs:666-677` `SlotPose` | Slots: `Hand` (right arm pivot, 0.075 down the arm), `Head` (on top of the head, `HeadY + HeadR + 0.008`), `Back` (0.75 `BodyH` high, 0.062 behind), `Shoulder`, `Arms` (hugged in front), `Front` (rolled on the ground) |
| `View/PegDollView.cs:99-124` `SetProp` | **One prop at a time.** A hand prop raises the arm (-35°) and leans out 20–25° so it breaks the outline; a head prop raises the right arm to hold it (except the mask, worn on the face) |
| `View/PegDollView.cs:173-182` | A left-hand hold already exists for baskets and bowls (`HoldInLeft`) |
| `View/PegDoll.cs:56-100` | Hair styles incl. a straw hat (`hairStyle` 3), the camp headband and **the role's headband and sash** (the one thing that says "someone" at full zoom) |
| `View/PegDoll.cs:413-419` | The Festival Mask: a disc worn in front of the face, the head slot offset down. A face-worn item is already solved |
| `View/PegDoll.cs:215-218` | The spear: a 0.22 shaft + 0.035 stone tip, about 0.24 long. A good baseline for a needle spear |
| `View/QuadDoll.cs` | The animal rig: body, neck, head with eyes (`eye` colour, a glint), legs hinged at hip and shoulder. The model for a bug rig |
| `View/MeshBuilder.cs` | Primitives: `Box`, `Prism` (n-sided, tapered, top colour), `Ico`, `Tri`, `Quad`. **No lathe or tube.** `FlagBuilt` marks built things for snow (#889) |
| `Sim/Settle/SiteMap.cs:15` | **A cell is 0.1 u.** The land is 6 × 6 u (`Terrain.HX/HZ` = 3), so 60 × 60 cells. Lumber mill lot 0.44–0.48 × 0.38–0.42 u; a town piece may use 4,500 vertices (`PiecesTown.TownPieceVertexBudget`) |
| `View/Palette.cs` | The colours to design in: `Timber`, `WoodLight`, `Bark`, `Thatch`, `Straw`, `Canvas`, `Hide`, `Plaster`, `Stone`, `Iron`, `Slate`, `Terracotta`, `Shelf`/`ShelfEdge`, `WallTop`/`WallBottom`, the accents |

### 1.3 A scale for the fiction (proposal, [est])

Nothing in the docs says how big the people are in the Keeper's world. The house only works if one number is fixed, so
every object has a size. Proposal: **an adult is about 2.5 cm tall** (between a Pikmin and a Borrower). Then:

- 1 u ≈ 11 cm, **1 cell ≈ 1.1 cm**, and the 6 u land is about 68 cm across: a normal 60–75 cm aquarium. That fits the
  shelf, the plinth and the glass we already draw.
- A coin (2.3 cm) is 2 cells and about one doll tall when it stands on edge. A cockroach (2.5–3 cm) is as long as a doll is
  tall: a fair fight. A house spider's legs span 2–3 dolls. A cat is about 18 dolls long: it never fits in a frame.
- **Rule:** house things are drawn at this true size in postcards (the joke is the size). In the tank, gear is cheated
  toward the 1.5–2× prop rule and decorations keep their true size, rounded to whole cells.

## 2. References

### 2.1 Games with postcards, photos or tiny people in a big house

| Reference | What it does | What to take |
|---|---|---|
| **Tabikaeru / Travel Frog** (Hit-Point, 2017) | The frog leaves on trips you don't see and sends back photos; what you packed shows up in the photo (a tent, a lantern, a bowl), and food changes how far it goes and how many photos come back ([GamerBraves](https://www.gamerbraves.com/?p=15769), [GameSkinny](https://www.gameskinny.com/2y14w/travel-frog-picture-requirements-guide)) | **The closest model for our postcards.** The gear you send is *in the picture*. Photos as the whole report of a trip; a gallery that fills; the same place can give a different shot |
| **Pikmin Bloom** (Niantic) | Pikmin sent on expeditions sometimes come back carrying a postcard of a nearby place, not always ([Niantic FAQ](https://niantic.helpshift.com/hc/en/23-pikmin-bloom/faq/2858-postcard), [Pikipedia](https://pikminwiki.com/Postcard)) | A postcard is carried home by the explorer (we can show it being handed over at the return), and it is a bonus, not a guarantee |
| **Pikmin 4, Giant's Hearth** | A house area seen at Pikmin scale, with caves including "Dream Home", 55 treasures ([Pikipedia](https://www.pikminwiki.com/Giant%27s_Hearth), [Nintendo Life guide](https://www.nintendolife.com/guides/pikmin-4-giants-hearth-walkthrough)) | Household things as landscape (a table as a cliff, a rug as a field), and treasure named wrongly. Look: realistic textures on human objects next to simple creatures [unverified, from memory] |
| **Pikmin 2 treasures** (research 20) | Human objects with grand wrong names, in themed sets | Naming (31's job) and sets by room |
| **Tinykin** | A 1990s house room by room at insect scale (research 20) | Each room has its own colour, light and locals |
| **Neko Atsume** (same studio as Tabikaeru) | Photos of visitors you missed | The photo album as a collection [unverified detail] |
| **Pokémon Snap, TOEM** | Photography games where the frame is the reward [unverified, from memory] | Composition rules: subject in the third, something odd in the corner |

### 2.2 Film and photography

| Reference | What it shows | Use |
|---|---|---|
| **The Secret World of Arrietty** (Ghibli, 2010; art directors Yoji Takeshige and Noboru Yoshida, [credits](https://www.nausicaa.net/wiki/Arrietty_the_Borrower_(credits)); art book review [AWN](https://www.awn.com/animationworld/book-review-art-secret-world-arrietty)) | The human house seen from a borrower's height: huge soft-focus furniture, pins and sugar cubes at their scale, the cat as the great danger [look from memory, unverified] | The **tone and composition** of our postcards: warm, careful, brave. Big things blurred at the frame's edge |
| **Tatsuya Tanaka, Miniature Calendar** (since 2011; a scene a day from household objects and tiny figures: a cassette tape as a bicycle, broccoli as a tree) ([My Modern Met](https://mymodernmet.com/tatsuya-tanaka-miniature-calendar), [nippon.com](https://www.nippon.com/en/people/e00139/)) | Household objects reused at figure scale, plainly lit, funny | **The best reference for decorations used in the tank** (research 20 §3: the coin a plaza, the cap a bath) and for postcard staging: one object, one idea, one tiny figure |
| **Slinkachu, "Little People"** (street figurines photographed at their eye height) [unverified, from memory] | The low camera and the shallow focus that make a 2 cm figure feel like a person | Camera height and lens for the postcard camera |
| **Tilt-shift "fake miniature" photography** (Olivo Barbieri, Vincent Laforet; [Wikipedia, diorama effect](https://en.wikipedia.com/wiki/Diorama_effect), [Discover](https://discovermagazine.com/mind/how-tilt-shift-photography-tricks-your-brain-into-seeing-things-tiny), [Olivo Barbieri](https://Www.Wikipedia.org/wiki/Olivo_Barbieri)) | A very shallow depth of field, usually from a high angle, makes a real place read as a model | Our postcards are the reverse case (a tiny person in a real house), but the cue is the same: **shallow focus says "small"**. From the people's eye height it reads as macro photography; from above (the "first glass" postcard of the tank on its shelf) it reads as tilt-shift |

### 2.3 Flying machines (for the airship)

| Reference | What it shows |
|---|---|
| **Leonardo's aerial screw**, Paris Manuscript B, f. 83v, late 1480s (Institut de France): a linen helix on a round platform, turned by men pushing bars ([Wikipedia](https://en.wikipedia.org/wiki/Leonardo%27s_aerial_screw), [The Conversation](https://theconversation.com/leonardo-da-vincis-helicopter-15th-century-flight-of-fancy-led-to-modern-aeronautics-116241)) | The most readable "it lifts because they turn it" shape there is |
| **Leonardo's ornithopters** (Louvre sheets about 1487–89; the **Codex on the Flight of Birds**, about 1505, Royal Library of Turin) ([Smithsonian NASM](https://www.airandspace.si.edu/stories/editorial/leonardo-da-vinci-and-flight), [Google Arts: Codex](https://artsandculture.google.com/story/eQWxnDCLPR-qLg), [Google Arts: Flying machines](https://artsandculture.google.com/story/QwUxhjxo7UcuLg)) | Bat-like wings on a timber frame, a pilot working them with arms and legs; sepia ink on paper |
| **Francesco Lana de Terzi's flying boat**, *Prodromo*, 1670: a boat with a sail under four thin copper globes emptied of air; never built ([Wikipedia](https://en.wikipedia.org/wiki/Francesco_Lana_de_Terzi), [Linda Hall Library](https://www.lindahall.org/about/news/scientist-of-the-day/francesco-lana-terzi/), [plate "Bateau volant"](https://digital.sciencehistory.org/works/p2676v57r), [NASM model](https://airandspace.si.edu/collection-objects/lanas-aeronautic-machine/nasm_A20140516000)) | The first "airship": a boat that floats on air. Baroque rather than Renaissance, but it looks like what the owner described |
| Bartolomeu de Gusmão's *Passarola* (1709), a bird-shaped flying boat [unverified, from memory] | A bird-shaped hull with a canopy: a second hull shape if A4 wants a figurehead |

## 3. Free packs checked (2026-12-04)

| Pack | URL | Licence (as the page states it) | Contents | Use for us |
|---|---|---|---|---|
| Kenney **Furniture Kit** | https://kenney.nl/assets/furniture-kit | CC0 | 140 assets, released 2018-10-20: furniture, interior pieces, tables, chairs, beds (item list not on the page) | Blockout and reference for room sets in Blender. Too clean and boxy to use at doll eye height, where a chair leg fills the frame |
| KayKit **Furniture Bits** | https://kaylousberg.itch.io/furniture-bits | CC0 1.0 ("free for personal and commercial use, no attribution required") | Free version 50+ models (beds, sofas, tables, chairs, lamps, decor, office); one 1024² gradient atlas; OBJ/FBX/glTF. Extra (+20) and Source (.blend) are paid | Same as above. Its sofa is the obvious blockout for "under the sofa" |
| Quaternius **Ultimate House Interior Pack** | https://quaternius.com/packs/ultimatehomeinterior.html | CC0 | 123 models, doors and windows to kitchen and bathroom furniture; untextured (flat materials); FBX/OBJ/Blend | The best blockout for the bathroom and the kitchen (bath, sink, toilet, cupboards). Untextured flat colours recolour to our palette easily |
| Kenney **Food Kit** | https://kenney.nl/assets/food-kit | CC0 | 200 assets, v2.0 2024-06-26 (food, kitchen) | Kitchen postcard props (a giant pea, a crust, a cherry) if a built one looks worse; reference otherwise |
| KayKit **Restaurant Bits** | https://kaylousberg.itch.io/restaurant-bits | CC0 1.0 | 140+ models (kitchen and food, raw/cooked/chopped) | Reference only (overlaps the Food Kit) |
| Quaternius **Ultimate Animated Animal Pack** | https://quaternius.com/packs/ultimateanimatedanimals.html | CC0 | 12 animated animals, 12+ animations each, FBX/OBJ/Blend/glTF (the page does not name the animals) | Maybe a cat reference. We never show a whole cat, so not needed |
| **Poly Pizza** bugs (ant, centipede, grasshopper, fly, bee, ladybug) | https://poly.pizza/search/ant | **Mixed, mostly CC-BY**: "Poly by Google" models are CC-BY 3.0; the ladybug checked is CC-BY 3.0 ([page](https://poly.pizza/m/0xfoKfdgH5V)) | Single models by many authors | **Not CC0 and not our style.** Reference only |
| Quaternius bugs | (none) | — | Quaternius lists 84 packs; none is insects | — |

**No CC0 bug pack worth using was found**, and the paid ones don't fit the style. Bugs are built (§6).

## 4. The rooms at tiny scale

Every postcard has three layers: **the floor** under the doll's feet (code: boards, tiles, rug), **one to three hero
objects** that say which room it is (designed in Blender, ported to code, like the mill), and **a soft far layer** (big flat
shapes and a light colour, always out of focus). Scatter (crumbs, dust, a hair, a drop of water) sells the scale.
Kits are blockout only (§3).

| Room | Floor (built in code) | Hero objects (built; kit blockout) | Far layer and light | Bugs and dangers | Notes |
|---|---|---|---|---|---|
| **Keeper's room** (the tank's room, the village's first trips) | The shelf's planks (`Palette.Shelf`, `ShelfEdge`), the grain as thin dark lines | **The tank from outside** (our own glass, plinth and a blur of the town: the "glass" postcard), book spines as a cliff, a pencil lying like a fallen tree, a coin | The bed and the window, huge and soft; warm lamp or morning light | Ants on the shelf, a moth at the lamp | The first postcard ever can be the tank seen from the shelf: the one time the camera looks in from outside. It carries the "glass" beat of research 20 |
| **Hallway** | Long floorboards with dark gaps (a board is ~1 doll wide, the gaps are trenches) | A rug's fringe (tassels as a forest), a slipper as a cave, the skirting board as a wall | A door's edge and a bright doorway | Woodlouse along the skirting, a silverfish | Mostly a road between rooms: a few postcards |
| **Bathroom** | White square tiles with grey grout (a grid of quads, vertex colour) | The bath's curved white side, a bar of soap (a slippery hill), a rubber duck, a drip hanging from the tap | Cold white-blue light, a shine on wet tiles | Silverfish (their room), a spider in the corner | The cleanest palette in the game: let the doll's tunic colour carry the picture |
| **Kitchen** | Lino with a check pattern, or worn boards | Table and chair legs as pillars, the dark gap under the cupboards (the toe-kick), a fallen pea, a crust, sugar spilled like snow | Warm light, the fridge's glow or the stove's [est] | Cockroaches come out of the toe-kick gap; ants in a line to the sugar | Kenney Food Kit or KayKit Restaurant Bits as blockout for the food |
| **Under the sofa** | Carpet or boards with dust | Dust bunnies, a lost coin, a hair tie, a pen; the sofa's underside as a low sagging ceiling with webbing straps | Dark blue-grey, one warm strip of light from the gap at the front: everything rim-lit | Dust bunnies (the joke enemy), a spider's web | The darkest room. One lantern or torch carried by the notable lights the scene: the matchstick torch gear earns its place here |
| **Windowsill** | Painted wood, a little flaked | A potted plant (a succulent as a jungle), the window frame, condensation drops on the glass, a dead fly | The outside as a bright white glow, never shown sharp (the outside stays mostly not seen) | Moths, a spider at the frame; **the cat's sunny spot** | Best light in the house. The cat appears here most |
| **Attic** | Rough boards, a thick layer of dust (footprints show) | Rafters, cardboard boxes, an old trunk, a box of old toys | A shaft of light with dust motes from a small window | Spiders, moths | Last and most mysterious. The old toys are a source for landmark decorations |

**What era is the Keeper's house?** It sets every hero object (a radiator or a stove, a phone or none). Recommended
[est]: **an old, lived-in house with no screens in frame**: wooden floors, a rug, a teacup, a pencil, a sewing box. Modern
electrics would pull the tone away from Arrietty. This is an open question for the owner (§10).

## 5. Postcards

### 5.1 What a postcard is (from research 20 and the decisions)

1–3 snapshots per trip plus mid-trip ones (facing the cat, running, a bug). They go into the Book. They are *seen, not
read*: a picture with no sentence on it. The notable and their gear should be in the picture (Tabikaeru's lesson).

### 5.2 Options

| | How | Notable and gear in the picture? | Look | Cost to make | Cost on the phone | Leads to the live room view? |
|---|---|---|---|---|---|---|
| **P1. Live 3D set + hidden camera, rendered once** (recommended) | Each room is a small set built in code from a recipe. A postcard is a recipe: room, moment (pose set), notable look + gear, bug, seed, light. On open, the game builds the set out of sight, poses the dolls, renders one frame to a texture, frames it as a card, caches the PNG, and throws the set away | **Yes, the real doll**, its tunic, role accent and gear | Matches the tank exactly (same shader, palette, dolls) | Rooms + moments in code; each new moment is a pose recipe | One frame: ~0.1–0.3 s once per card [est]; memory only while rendering; a save of a few bytes per card | **Yes**: the same sets, with walking added |
| **P2. Blender pre-rendered room plates + live doll on top** | Each room × moment is a background picture rendered in Blender (blur baked in); the game draws the posed doll and bug over it | Yes | Risk: the doll is lit by Unity and the plate by Blender, so they don't sit together | Plates are quick to make; fixing one means re-rendering | Cheap; plates add MB to the build (7 rooms × ~6 moments × ~200 KB ≈ 8 MB [est]) | No |
| **P3. Fully pre-rendered postcards** | Every postcard is a fixed picture from Blender | **No** (a generic doll, or none) | Can be the prettiest | Many pictures | Build size | No |
| **P4. Painted 2D postcards** | Illustration | No | Not our style | Needs an artist we don't have (or generative art, which the project avoided for the look) | Small | No |

### 5.3 Recommendation: P1, with a "macro photo" look

- **Camera:** at doll eye height (about 0.12–0.18 u off the floor [est]), slightly below the subject on brave moments, from
  above for "run from the cat". Lens 35–45° [est]. Subject on a third.
- **Foreground:** one huge out-of-focus thing at the frame's edge in most cards (a whisker, a pencil, a table leg, a drop).
  This is the single strongest "tiny" cue (Arrietty, Slinkachu) [unverified, my read of them].
- **Depth of field:** a postcard is one frame, so the cost rules of research 07 §4.6 don't apply. Use URP's Bokeh depth of
  field on the postcard camera only, or render the far layer separately, blur it, and lay it behind. Render at 2× and
  scale down for clean edges.
- **Grade:** each room has a light colour (§4). A warm vignette and a faint paper grain on top; slightly lifted blacks,
  like a printed card.
- **The card:** an off-white border, a slight tilt in the Book, a stamp with the room's icon in the corner and a postmark
  with the game date. No sentences. The find's name (in the people's voice, research 31) can go on the back if the Book
  needs it.
- **Moments** (pose recipes, a first set [est]): arrive (the airship on the floor, the notable stepping off), look up (the
  room's hero object towering), find (holding the thing up), face a bug (spear forward, bug reared), run (dust, the cat's
  paw coming in), rest (sitting on the coin or by the torch), the return (the airship over the rim, seen from the shelf).
  Mid-trip postcards use face/run/find.
- **Variety without art:** the seed moves the camera a little, swaps the scatter, the bug count and the light. Seven rooms
  × seven moments × the notable's look already gives many different cards.
- **Saved as a recipe, not a picture.** A recipe is tiny and stays sharp if the look improves later; the PNG cache can be
  rebuilt. One risk: a change to a room set changes old postcards. Fix it with a per-room version in the recipe, and keep
  old versions only if the owner minds [est].
- **Workflow (as #860):** each room's hero objects are designed in Blender on the palette, rendered for the owner's pick,
  then ported to `MeshBuilder` calls (a `HousePieces` file next to `Pieces.cs`). The postcard renders for the first
  look sample can be made in Blender too (`tooling.md` 2026-12-02: port the `Pieces` functions to Python boxes), so the owner
  judges the look before any Editor work. That fits the "Editor last" rule.

### 5.4 Glimpses (outside the postcards)

- **The tank's backdrop learns the room.** Research 07 put a shelf, a wall gradient and window light behind the box. As the
  Keeper's room is explored, its far shapes (the bed's edge, the window, the lamp) can firm up a little behind the glass,
  always soft. Cheap: a few big flat shapes.
- **Launch and return** are live in the tank (research 20 option C): the airship lifts over the rim and is lost in the
  blurred room; it comes back the same way with the find hanging under it.

## 6. Bugs and the cat

**One rig in code, `BugDoll`, like `QuadDoll`:** 2–3 body segments (`Ico`, squashed), six or eight legs (thin `Box`
pairs, hinged at the body and the knee), two big eyes (`Ico`, black, with a small white glint as the animals have), antennae
(a short chain of thin prisms). 150–400 triangles each [est]. Bugs are rounder and bigger-eyed than real ones, never
hairy, never shiny-black: brown, beige, slate and dusty colours from the palette, so they read as creatures, not threats.
**For postcards bugs only need poses.** Walking cycles wait for the live room view; AnimBench could step them later as it
does the dolls.

| Bug (research 20 bestiary) | Real size → in dolls ([est], 2.5 cm doll) | The one thing that reads | Look | Pose set |
|---|---|---|---|---|
| Ant | 0.5 cm → knee-high | **The line**: five to seven in a row | Three red-brown beads, elbowed antennae | marching, carrying a crumb, all turning to look |
| Cockroach | 2.5–3 cm → as long as a doll is tall | **Two long antennae**, swept back | A round glossy-brown oval with a paler shield edge, short legs mostly hidden | reared up, scuttling past, nose to nose with the spear |
| Silverfish | 1.2 cm → waist-long | **The three tail bristles** and a streak of speed | A silver-grey tapered carrot, banded | a blur across the tiles, frozen mid-dash |
| Woodlouse | 1.2–1.5 cm → waist-high dome | **The bands, and the roll into a ball** | Slate-grey dome of seven plates | walking, rolled into a ball (a kid wants to keep it) |
| Moth | 2–4 cm wingspan → 1–1.5 dolls wide | **Two eye-spots** on dusty wings | Beige wings, a fuzzy body (`Ico` cluster), feathery antennae | at the lamp, resting flat on the wall |
| House spider | 5–7 cm leg span → 2–3 dolls | **Legs entering the frame** and a web | Round beige-brown body, two big sleepy eyes (not eight), long thin legs | in its web (never fought), legs at the edge of the frame |
| Dust bunny | any | **Two eyes in a fluff ball** | A grey cluster of soft `Ico`s | rolling, sneezing dust, "attacking" |

**The cat (never whole, never fought).** A cat is about 18 dolls long at our scale, so no frame holds it. It is always one
part, built from big soft shapes and kept out of focus, except the eye:

- **A paw** coming down into the frame, as big as the airship, with pink pads (the strongest "run!" picture).
- **A nose and whiskers** filling the top half (whiskers as thin bright lines).
- **One eye** through a gap (under the sofa, behind the plant): the only sharp part, a vertical pupil, the coat colour
  round it.
- **A tail** curling across the floor like a wall.
- **Fur:** big `Ico` masses with vertex-colour stripes or patches; soft shading; the rim light catches the edge.
- One coat per save (ginger, grey tabby, black, calico [est]), so it is always the same cat.

## 7. Gear on the doll

### 7.1 The problem in the code

`PegDollView.SetProp` keeps **one** prop. A notable with a needle spear who goes to work with an axe would lose the spear
for that moment, which is fine, but a helmet should not vanish when they pick up a basket. So:

### 7.2 Proposal: a worn layer beside the work prop

| Gear slot | Where (adult, scale 1) | Shares space with | Rule |
|---|---|---|---|
| **Head** (helmet, hat, monocle) | On the head, as `SlotPose(Head)`, or in front of the face (as the mask) | Hair, the straw hat (`hairStyle` 3), the role headband, head loads (sheaf, pot) | Worn gear replaces hair on top and the straw hat. **The helmet's rim takes the role accent colour**, so the role still reads. A head load sits on top of the helmet, raised by its height |
| **Right hand** (spear, sword, torch, staff) | The `Hand` slot, leaned out 20–25° | Every work prop | Carried while walking about and idling. **While the hand works, the gear goes to the hip or the back** (a sword at the belt, a spear slung across the back) and comes back after |
| **Hip** (new slot) | At the belt, `BodyH` × 0.45 [est], to the left side | — | Swords, the needle when slung short, a pouch |
| **Back** (pack, cape, coil of thread) | `SlotPose(Back)` | Back bundles, the baby, the bedroll | Hidden while a work load or a baby is on the back |
| **Left hand** (shield) | The existing left-hand hold (`HoldInLeft`) | Baskets, bowls | Hidden while the left hand carries |

**Scale rules:**
- Hand gear 0.18–0.32 u long (the spear is ~0.24); head gear 1.0–1.3 × `HeadR` across, no more than 0.05 u tall;
  back gear within the body's width and height (0.09 × 0.10 [est]).
- Start from the true size (§1.3) and cheat toward the 1.5–2× prop rule only as far as needed to read. A thimble is 1.6 cm
  across against a 1 cm head: true size covers the eyes, so it is shrunk to about 1.25× the head and keeps its dimples.
- **Silhouette test:** every piece must change the doll's outline at 30 px (a hat adds height or width, a hand item breaks
  the outline). Check it on an AnimBench sheet, not in the Editor.
- Adults only (notables); kids never wear gear (kids may play with an old piece: "people use everything").
- **Budget:** ≤ 150 triangles a piece [est], drawn in `PegDoll.PropMesh` style, on the palette, `Iron` only for small metal
  bits.
- **Against research 07:** one palette, flat shading, vertex colour, no textures; shiny things (a needle, a pin) are
  `RockLight` or a pale steel with a light top colour, not specular.

### 7.3 A provisional gear list (research 31 decides the real one)

| Gear (working name) | Slot | Real object | Built how |
|---|---|---|---|
| Needle spear | Hand | Sewing needle, the eye as the grip | Thin prism, a bright point, a thread loop at the eye |
| Pin sword | Hand / hip | Dressmaker's pin with a coloured ball head | Prism + `Ico` pommel in an accent |
| Toothpick staff | Hand | Toothpick | Tapered prism, `WoodLight` |
| Matchstick torch | Hand | A match, its head lit | Prism + red head with emission when lit (as lanterns) |
| Button shield | Left hand | A four-hole button | Lathe (§9.1), four dark holes |
| Bottle-cap shield | Left hand | A crown cap | Lathe with a crimped rim |
| Thimble helmet | Head | Thimble | Lathe, dimples as vertex-colour dots, accent rim |
| Acorn-cap helmet | Head | Acorn cap (windowsill plant pot) | Half `Ico` with a stalk, crosshatched |
| Magnifier monocle (the "clever" find) | Head (face) | A lens from old glasses | Ring + pale disc in front of one eye (like the mask) |
| Thread coil | Back / shoulder | Reel of thread unwound | Torus-ish ring of prisms, accent colour |
| Matchbox pack | Back | Matchbox | Box with a striker strip |
| Raisin rations | Back | Raisins in a tied cloth | `Ico` cluster in a cloth bundle (as `Bundle`) |
| Feather cape | Back | A pillow feather | A flat curved quad strip, white |
| Paper-clip grapple | Shoulder | Bent paper clip | Bent thin prisms, `Iron` |
| Stamp banner | Back (on a pole) | A postage stamp | Quad with a simple printed pattern, a toothpick pole |

## 8. Decorations in the tank

### 8.1 Rules

- **True size, whole cells** (1 cell = 0.1 u ≈ 1.1 cm at §1.3's scale). Three sizes: **small** 1–2 cells, **medium** 3–4,
  **landmark** 5–7 (one or two per box, they become the town's landmarks).
- **Built in code**, about half with a new `MeshBuilder.Lathe` (a 2D profile spun round the up axis with n sides, top and
  bottom colours). 100–800 triangles; landmarks up to 1,500 (the lumber mill is about 1,500).
- **Look in the tank:** they are *found* things, so they keep their human colours a little brighter than the land (a
  red die, a blue button, a gold coin) but drawn with the same flat shading and baked AO, and they carry the built flag so
  they take snow (#889). They should sit *in* the ground a little (a coin half-sunk, a shell tilted), not float on it.
- **Every decoration ships with how people use it** (CLAUDE.md core rule) and a row in `people-and-things.md`. The use
  column below is a suggestion for 31 and the spec.

### 8.2 A provisional list (25; 31 decides)

| Decoration | Room | Cells (w × d) | Use in the tank (suggestion) | Built how |
|---|---|---|---|---|
| Coin ("the Keeper's Moon") | Keeper's room | 2 × 2, flat | A dancing floor, a plaza's middle | Lathe, gold or copper, a stamped ring |
| Glass marble | Keeper's room | 2 × 2 | Kids roll it; a gazing ball on a post | `Ico` + a coloured swirl in vertex colour, a rim highlight (no transparency) |
| Four-hole button | Hallway | 2 × 2 | A table, stepping stone | Lathe + holes |
| Bottle cap | Kitchen | 3 × 3 | A bath for kids, a planter | Lathe, crimped rim (21 sides) |
| Thimble | Attic (sewing box) | 2 × 2 | Upside down: a bell; upright: a well bucket or planter | Lathe |
| Die | Attic (toy box) | 2 × 2 | Kids climb it; a lookout | Box with pips |
| Cotton reel | Attic | 3 × 3 | A round table, a tower | Lathe, thread band in an accent |
| Chess pawn | Attic | 3 × 3 | A statue people leave offerings at | Lathe |
| Toy brick (studded) | Attic | 3 × 2 | A bench, a short wall | Box + studs (a generic toy brick, no brand look) |
| Domino | Attic | 4 × 2, flat | A stage, a bridge over a ditch | Box + pips |
| Seashell | Bathroom or windowsill | 4 × 3 | A shelter, a bandstand, listen to it | Blender-designed fan of ribs, ported |
| Cork | Kitchen | 2 × 4 lying | A seat, a drum | Lathe on its side |
| Teaspoon | Kitchen | 10 × 3 | A slide or a footbridge over the pond | Built (bowl from a squashed half `Ico`) |
| Teacup | Kitchen | 7 × 7 (landmark) | A pavilion, a fountain, a pond in itself | Lathe + handle |
| Rubber duck | Bathroom | 6 × 5 (landmark) | The great bird: offerings, kids ride it | Blender-designed, ported (`Ico` masses) |
| The Keeper's doll (stolen, research 20) | Keeper's room | 3 × 3 base (landmark, ~3.5 dolls tall) | Opens belief stage 2; a shrine | Exists as `PropKind.Doll`; a bigger standing version |
| Key | Hallway | 5 × 2 | Stuck upright in the ground: a monument | Built |
| Postage stamp | Hallway (post) | 2 × 3 | A painted banner between two posts | Quad + simple picture |
| Pencil stub | Keeper's room | 6 × 1 lying | A log bench; standing: an obelisk | Hex prism + cone tip |
| Matchbox | Kitchen | 5 × 3 | A shed, a stage | Box, drawer half open |
| Snapped bead necklace | Under the sofa | a string over 6–10 cells | A garland between two trees | `Ico` beads on a curve |
| Earring with a stone | Under the sofa | 1 × 1 | A jewel on top of a post | Small lathe + a bright facet |
| Succulent cutting | Windowsill | 3 × 3 | Planted, it grows (a living decoration) | Built leaves (prisms in a rosette) |
| Pocket watch | Attic | 5 × 5 | A sundial-like centre, people listen to it tick | Lathe + hands |
| The Festival Mask (first chief's, research 20) | (made in the tank) | 2 × 2 on a post | Kept on a post in the square | Exists (`PropKind.Mask`) |

## 9. The airship

### 9.1 What it must say

Renaissance-punk, not steampunk (decision 2026-11-25). The people made it from what they have, so it should look like
their own craft: **wood, linen, rope, wicker, leather, a little hammered iron.** And it should be *seen* working: a
reason it rises that a player can watch.

**Leave out** (these say steampunk): brass and copper pipes, cogs on show, rivets, gauges, boilers, smoke stacks,
propellers, goggles, a gas envelope shaped like a cigar.

### 9.2 Options

| | Look | Why it rises (seen) | Fit | Animation |
|---|---|---|---|---|
| **A1. Lana's flying boat** | A small boat under four round spheres on poles, a square sail | "The balls are lighter than air" (not visible) | Very close to the owner's word "airship"; reads as a boat | Sail fills; little else to watch |
| **A2. Leonardo's aerial screw** | A round platform with a linen helix on a mast | The crew walk round pushing bars; the screw turns; it lifts | The most readable cause and effect; very Leonardo | A capstan walk (an existing beat type: people pushing bars) |
| **A3. Ornithopter** | A timber frame with two bat wings of hide, a pilot lying in it | The wings flap | Beautiful silhouette; reads as a bird, not a ship; carries one | A slow flap |
| **A4. Hybrid (recommended)** | **A wicker-and-plank hull** (the people already have the pond boat, Kenney's recoloured `boat-row-small`), a **linen aerial screw** on a mast above it, **two bat-wing oars** on the sides, a pennant in the town's colour, an eye or sun painted on the bow | The crew turn the screw at a capstan in the hull (lift); the wing-oars row it forward | Says "ship" (hull) and "Leonardo" (screw, wings); the people's own boat grows wings: a story the tank can show | Capstan turn while rising; slow flaps while moving; the screw coasts when it lands |

### 9.3 A4 in detail [est]

- **Village** (one notable): a small hull about 0.3 u long, a screw of about 0.3 u across, one pair of short wing-oars.
  **Town** (up to three): a longer hull about 0.55 u, a bigger screw, a second pair of oars, a striped linen awning.
- **Colours:** `Timber` and `WoodLight` hull, `Thatch`/`Straw` wicker sides, `Canvas` linen screw with ochre-red stripes
  (`Terracotta`), `Hide` wing membranes on `Timber` spars, rope in `Straw`. An accent pennant (the role or town colour).
- **Budget:** under 1,500 triangles for the village ship, under 2,500 for the town's (inside the 4,500-vertex town piece
  budget, with its building).
- **Where it lives:** a timber launch frame or tower by the building that #453 places (the #404 lookout tower is a
  precedent for a structure people climb). The ship rests in a cradle; kids play in it when it is home ("people use
  everything").
- **A sepia drawing for the UI:** Leonardo's notebooks are brown ink on paper. The expedition screen could show the ship
  as a drawing in that style. Optional; a UI question for #453.

## 10. Art list

Source key: **built** = code in `MeshBuilder` (designed in Blender first where marked, as #860); **kit (ref)** = a free pack
used only as blockout or reference in Blender, nothing imported. Licence "ours" = original work (decisions: CC BY-SA 4.0
for original art).

| Item | Source | Licence | Notes |
|---|---|---|---|
| `MeshBuilder.Lathe` helper | built | ours | Profile spun round an axis; builds about half the gear and decorations |
| Keeper's room set (shelf planks, book spines, pencil, coin, far bed and window) | built; Blender design; KayKit Furniture Bits / Kenney Furniture Kit (ref) | ours (refs CC0) | First room; its first postcard is the tank from the shelf |
| Hallway set (boards, rug fringe, slipper, skirting) | built; Blender design; Quaternius Ultimate House Interior (ref) | ours (ref CC0) | |
| Bathroom set (tiles, bath side, soap, tap drip) | built; Blender design; Quaternius Ultimate House Interior (ref) | ours (ref CC0) | Tiles as a vertex-colour grid |
| Kitchen set (lino, table and chair legs, cupboard gap, pea, crust, sugar) | built; Kenney Food Kit (ref, or one or two pieces recoloured as #714 did) | ours / CC0 | If a Food Kit piece is imported, log it |
| Under-the-sofa set (sofa underside, webbing, dust, lost things) | built; KayKit Furniture Bits sofa (ref) | ours (ref CC0) | Lit by the torch and the gap's light |
| Windowsill set (frame, pot plant, drops, bright outside) | built | ours | The cat's place |
| Attic set (rafters, boxes, trunk, light shaft, toy box) | built | ours | |
| Postcard camera, card frame, stamp icons, postmark | built (code + UI) | ours | Stamp icons drawn like `Icons/life-*.svg` |
| Paper grain overlay | made in code (noise) | ours | Like `ToolFace.png` (#668) |
| `BugDoll` rig + 7 bugs (ant, cockroach, silverfish, woodlouse, moth, spider, dust bunny) | built | ours | Poses only for postcards |
| The cat (paw, nose and whiskers, eye, tail, fur masses) | built; Blender design | ours | Never whole; coat per save |
| 15 gear pieces (§7.3) | built | ours | Worn layer on the doll (§7.2) |
| 25 decorations (§8.2) | built (seashell and rubber duck designed in Blender) | ours | Built flag for snow |
| Airship, village and town (§9) | built; Blender design; hull may reuse the Kenney Watercraft `boat-row-small` already in the repo | ours / CC0 (already logged, #714) | Capstan and wing-oar parts as separate transforms |
| Launch frame / cradle | built | ours | With #453's building |
| Tank backdrop glimpses (bed edge, window, lamp shapes) | built | ours | Soft, far, in the backdrop of research 07 |

**Look samples asked by #454 ("done when")**: one room postcard (the Keeper's room, "the tank from the shelf"), one bug
(the cockroach), one gear piece (the needle spear on a notable). Proposed path: Blender renders on the palette first (no
Editor), the owner picks, then the port and one in-game shot.

## 11. Proposed assets-log entries

Not written to `docs/assets-log.md` (that file is the merge's job). If the plan above holds, **no new third-party file
enters the build**, so the log gets one "made in code" note per piece. Proposed text:

> **P10 (#454, YYYY-MM-DD): no new asset pack.** The house's room sets for the postcards (Keeper's room, hallway, bathroom,
> kitchen, under the sofa, windowsill, attic), the bugs (`BugDoll`: ant, cockroach, silverfish, woodlouse, moth, spider,
> dust bunny), the cat's parts, the gear, the decorations and the airship are built in code from primitives and
> `MeshBuilder.Lathe`, some designed in Blender first (as #860) and ported. Ours. Used as reference or blockout in Blender
> only, not imported: Kenney Furniture Kit (https://kenney.nl/assets/furniture-kit, CC0), KayKit Furniture Bits
> (https://kaylousberg.itch.io/furniture-bits, CC0 1.0), Quaternius Ultimate House Interior Pack
> (https://quaternius.com/packs/ultimatehomeinterior.html, CC0), Kenney Food Kit (https://kenney.nl/assets/food-kit, CC0).

If a kit piece is imported after all (as #714's boat), a table row like:

| Pack | Source | License | Location in project | Imported |
|------|--------|---------|---------------------|----------|
| Kenney Food Kit 2.0 | https://kenney.nl/assets/food-kit | CC0 1.0 (License.txt in the pack) | `AquariumCiv/Assets/ThirdParty/Kenney/FoodKit/Resources/...`: only the files used, plus the pack's shared colormap (recoloured in vertex colours, texture not edited) | (date) |
| Quaternius Ultimate House Interior Pack | https://quaternius.com/packs/ultimatehomeinterior.html | CC0 1.0 (stated on the page) | `AquariumCiv/Assets/ThirdParty/Quaternius/HouseInterior/...`: only the files used | (date) |

## 12. Open questions for the owner

1. **The people's size in the house:** an adult about 2.5 cm tall (§1.3)? It sets every bug, gear and decoration size.
2. **The house's era:** an old lived-in house with no screens in frame (recommended), or a modern home with phones and
   plugs (more Pikmin, less Arrietty)?
3. **Postcards: P1, the live set rendered once** (recommended), or P2 Blender plates with the doll on top?
4. **Airship: A4 hybrid** (boat + linen screw + bat-wing oars, recommended), or A1 Lana's flying boat (four spheres), A2
   the pure aerial screw, A3 the ornithopter? Blender renders of two of them for a pick, as for the mill?
5. **Gear in daily life:** the worn layer (§7.2): a helmet is always on, the hand gear goes to the hip or back while the
   hand works. Or is gear only shown when idle and walking?
6. **Is the first postcard the tank seen from the shelf** (the "glass" moment of research 20)?
7. **The cat's coat:** one per save, or the same cat in every box (one house, research 20 §5)?
8. **Decoration sizes:** are 5–7-cell landmarks (teacup, rubber duck) welcome in a 60 × 60-cell box, or keep everything
   at 4 cells or under?

## Sources

- Project: `docs/research/20-house-expeditions.md`, `docs/research/07-art-direction.md`, `docs/decisions.md` (2026-10-29
  art direction, 2026-11-07 expeditions, 2026-11-25 airship, 2026-12-01 #860 mill, #889 snow), `docs/assets-log.md`,
  `docs/research/25-smokehouse-and-tannery.md` §2.2, `docs/tooling.md` (2026-12-02 Blender), issue #454 (GitHub REST).
  Code: `View/PegDoll.cs`, `View/PegDollView.cs`, `View/PegDollTypes.cs`, `View/PegDoll.Consts.cs`, `View/QuadDoll.cs`,
  `View/MeshBuilder.cs`, `View/Palette.cs`, `View/PiecesTown.cs`, `Sim/Settle/SiteMap.cs`, `Sim/Settle/Terrain.cs`.
- Packs: [Kenney Furniture Kit](https://kenney.nl/assets/furniture-kit), [KayKit Furniture Bits](https://kaylousberg.itch.io/furniture-bits),
  [Quaternius Ultimate House Interior](https://quaternius.com/packs/ultimatehomeinterior.html),
  [Kenney Food Kit](https://kenney.nl/assets/food-kit), [KayKit Restaurant Bits](https://kaylousberg.itch.io/restaurant-bits),
  [Quaternius Ultimate Animated Animals](https://quaternius.com/packs/ultimateanimatedanimals.html), [Quaternius](https://quaternius.com/),
  [Poly Pizza search "ant"](https://poly.pizza/search/ant), [Poly Pizza ladybug (CC-BY 3.0)](https://poly.pizza/m/0xfoKfdgH5V).
- Games: [Travel Frog photos (GamerBraves)](https://www.gamerbraves.com/?p=15769), [Travel Frog picture guide (GameSkinny)](https://www.gameskinny.com/2y14w/travel-frog-picture-requirements-guide),
  [Pikmin Bloom postcards (Niantic)](https://niantic.helpshift.com/hc/en/23-pikmin-bloom/faq/2858-postcard), [Pikipedia: Postcard](https://pikminwiki.com/Postcard),
  [Pikipedia: Giant's Hearth](https://www.pikminwiki.com/Giant%27s_Hearth), [Nintendo Life: Giant's Hearth](https://www.nintendolife.com/guides/pikmin-4-giants-hearth-walkthrough).
- Film and photography: [Arrietty credits](https://www.nausicaa.net/wiki/Arrietty_the_Borrower_(credits)), [Art of Arrietty review (AWN)](https://www.awn.com/animationworld/book-review-art-secret-world-arrietty),
  [Tanaka Tatsuya (My Modern Met)](https://mymodernmet.com/tatsuya-tanaka-miniature-calendar), [Tanaka Tatsuya (nippon.com)](https://www.nippon.com/en/people/e00139/),
  [Diorama effect](https://en.wikipedia.com/wiki/Diorama_effect), [Discover: tilt-shift](https://discovermagazine.com/mind/how-tilt-shift-photography-tricks-your-brain-into-seeing-things-tiny), [Olivo Barbieri](https://Www.Wikipedia.org/wiki/Olivo_Barbieri).
- Flying machines: [Leonardo's aerial screw](https://en.wikipedia.org/wiki/Leonardo%27s_aerial_screw), [The Conversation](https://theconversation.com/leonardo-da-vincis-helicopter-15th-century-flight-of-fancy-led-to-modern-aeronautics-116241),
  [NASM: Leonardo and flight](https://www.airandspace.si.edu/stories/editorial/leonardo-da-vinci-and-flight), [Codex on the Flight of Birds (Google Arts)](https://artsandculture.google.com/story/eQWxnDCLPR-qLg),
  [Flying machines (Google Arts)](https://artsandculture.google.com/story/QwUxhjxo7UcuLg), [Lana de Terzi](https://en.wikipedia.org/wiki/Francesco_Lana_de_Terzi),
  [Linda Hall Library](https://www.lindahall.org/about/news/scientist-of-the-day/francesco-lana-terzi/), [Bateau volant plate](https://digital.sciencehistory.org/works/p2676v57r),
  [NASM Lana model](https://airandspace.si.edu/collection-objects/lanas-aeronautic-machine/nasm_A20140516000).
