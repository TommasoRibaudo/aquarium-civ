# 30. The house map: rooms, finds, bugs and the cat (#449)

Research for the owner, 2026-12-04, for P10 (house expeditions). Docs only: no code, no issues. Builds on
[research 20](20-house-expeditions.md) and the decisions of 2026-11-07 and 2026-11-25 (airship only). The item list
itself (names, stats, sets) is research 31 (#450); this file only says **where** things are found.
**[est]** = my guess, to tune in the spec (#453) and in play; **[unverified]** = from memory, not checked in a source.

## Summary

- **One house for every box.** Every box stands on the same shelf in the same room (the Keeper's room). Box 1 opens
  the Keeper's room, the hallway, the bathroom, the kitchen and the living room; **each later box opens one new room**
  (box 2, the oasis: the sunroom; box 3, the mountain: the stairs and the attic). Old rooms stay open for later boxes,
  and box 2's explorers can find box 1 on the shelf.
- **Seven rooms, eleven spots** [est]: the village gets the Keeper's room (three spots: the shelf and desk, the rug
  and the armchair, the windowsill) and the hallway; the town gets the bathroom, the kitchen and the living room
  (under the sofa). A spot is where the airship lands: a flat, high place (a book, the bath rim, the counter, the sofa
  arm), which is how a flying machine makes sense indoors.
- **Each room has one look, 3–6 finds, 1–3 bugs, 1–3 hazards and one glimpse.** The bugs live where they really live
  in a house (sources in §2): silverfish in books and the damp bathroom, cockroaches by the warm stove at night, ants
  on sugar trails from the windowsill, woodlice by the front door, moths in wool, dust bunnies under furniture, the
  house spider in quiet corners. The spider is **avoided, never fought**, and drawn mostly as a web and a shadow.
- **The cat keeps a real cat's day**: asleep most of the time, up at dawn and dusk (the kitchen, its bowl), in the sun
  on the windowsill in the afternoon, under the sofa or on the armchair the rest. The house runs on the phone's clock
  [est], so a trip at dusk to the kitchen meets the cat more often, and the map says so before you send.
  **Never fought**: the notable freezes, hides under something too low for a paw, or flies off. The worst is a
  dropped find and an early trip home. The great late deed is **belling the cat** (Aesop), after which the cat is
  always heard coming.
- **What the player sees**: the launch and the return live in the tank; the trip as 1–3 postcards; each room's
  **first look** as one wider postcard, once. The Keeper is only ever hands, feet and a voice; the outdoors only
  light, a blur of green and sky through glass.
- **Main calls for the owner**: the room order, the house's era (cosy and timeless, no screens?), the cat's name,
  whether the house runs on real time, and where the attic goes (box 1's town, or box 3).

## 1. What tiny-people stories and games do

| Work | Where they go | What it gets right | What to take | What to avoid | Source |
|---|---|---|---|---|---|
| **The Borrowers** (Norton, 1952) | A family under the kitchen floor, below the clock; trips up into the house and out through a grating to the garden | Everything big is reused: postage stamps as paintings, cotton reels as chairs, matchboxes as drawers, a cork as a chair. Danger is **being seen**; the cat that came took a child (Eggletina) and the family fears it for good. Borrowers "feel" big people coming | The reuse of ordinary objects (our decorations); routes that avoid the busy passage; the cat as the one great fear | A cat that takes someone: our cat never harms anyone | [Wikipedia, novel](https://en.wikipedia.org/wiki/The_Borrowers_(novel)), [book series](https://en.wikipedia.org/wiki/The_Borrowers_(book_series)) |
| **Arrietty** (Ghibli, 2010) | One night trip up to the kitchen and a bedroom for a sugar cube and a tissue | A pin as a sword; the father climbs furniture with tape on his hands and knees; the cat Niya is hostile, then makes peace; a crow attacks outdoors | **The tone**: brave, quiet, careful. A haul is one sugar cube. The cat who makes peace in the end. Tape and thread as climbing kit | — | [Wikipedia](https://en.wikipedia.org/wiki/Arrietty), [TV Tropes](https://tvtropes.org/pmwiki/pmwiki.php/Anime/Arrietty) |
| **Honey, I Shrunk the Kids** (1989) | The attic, then across the back garden | A Lego brick as a night shelter, a giant cookie, a friendly ant to ride, a bee, a scorpion, sprinklers, the mower; almost eaten in a cereal bowl | Ordinary house events as disasters (sprinkler = flood, mower = storm); a bug that becomes a friend | The ant's death; the horror beats | [Wikipedia](https://en.wikipedia.org/wiki/Honey,_I_Shrunk_the_Kids) |
| **Grounded** (Obsidian) | A back garden | Ants, weevils, spiders; gear made from bug parts; an **arachnophobia slider** that turns spiders into blobs without changing play | The spider as a shape, not a horror; keep it out of fights | Real combat, crafting | [Xbox Wire](https://news.xbox.com/en-us/2020/07/27/grounded-arachnophobia-mode-details/), [PC Gamer](https://www.pcgamer.com/a-fear-of-spiders-wont-hold-you-back-in-grounded) |
| **Micro Machines** (Codemasters) | Each track is a household surface: the breakfast table with cereal spills, the pool table, the bath (boats), the school desk | **One surface = one place**, read in a second from its props | Our "spots": a room is a few surfaces, each with its own props | — | [Sega Retro](https://segaretro.org/15001), [Wikiwand](https://www.wikiwand.com/en/Micro_Machines_(video_game_series)) |
| **It Takes Two** (Hazelight) | Shrunk parents in the shed, the tree, the daughter's room, inside a cuckoo clock, a snow globe, the garden, the attic | Each chapter is a household place made strange: the bedroom's forgotten toys become a world, a clock becomes a machine | The attic as the place of forgotten things | Size of production | [chapter list](https://hone.gg/blog/it-takes-two-chapters-list/), [TV Tropes](https://tvtropes.org/pmwiki/pmwiki.php/VideoGame/ItTakesTwo) |
| **Pikmin 2 / 4** (Nintendo) | Areas of an abandoned human world; Pikmin 4's **Hero's Hideaway** is a living room and a kitchen (a hot stove, the foot of the stairs, a feasting table) | Treasures are human objects with grand, wrong names, in sets; carrying one home is the moment | Named finds in sets per room; the stove as a hazard | Weight math | [Pikmin wiki, Hero's Hideaway](https://www.pikminwiki.com/Hero%27s_Hideaway), [Pikmin 2 treasures](https://www.pikminwiki.com/Pikmin_2_treasures) |
| **Tinykin** (Splashteam) | Six zones named after rooms of one house; each room holds an insect town that reveres the house's lost owner | Rooms as countries with their own people; the absent owner as a legend | Bugs with a life of their own per room (an ant town in the kitchen) | Platforming | [Wikipedia](https://en.wikipedia.org/wiki/Tinykin) |
| **Chibi-Robo!** (Nintendo, 2005) | A tiny robot in a family house: living room, kitchen, foyer, basement, bedrooms, backyard; days and nights on a timer | One house, room by room; the house changes from day to night; the family's dog Tao; spider robots (Spydorz) at night | A day/night house; going home before the timer (our trip length) | Battery chores | [Wikipedia](https://en.wikipedia.org/wiki/Chibi-Robo!_(video_game)), [fandom: the house](https://chibi-robo.fandom.com/wiki/Sandersons%27_House) |
| **Toy Story** (Pixar, 1995) | Andy's room, then Sid's house with Scud the dog | Small things live while big people are away; the pet is the danger in the big house | The pet as the house's weather | — | [Wikipedia](https://en.wikipedia.org/wiki/Toy_Story) |
| **Smalland** (Merge) | Tiny people in the wild; ants, cockroaches, beetles, wasps, spiders treat you as prey; most creatures can be tamed | Bugs as mounts and friends, not only foes | A kind notable who brings a bug home | Survival, prey fear | [Steam](https://store.steampowered.com/app/768200/Smalland_Survive_the_Wilds/) |
| **Stray** (BlueTwelve) | A city at cat height | "All the decorations that are usually just there are largely platforms in our case": scale turns props into paths | Every ordinary prop is a road or a wall at our scale | — | [Nintendo Life interview](https://nintendolife.com/features/stray-producer-talks-cats-contrast-and-finding-the-sweet-spot-between-fun-and-good-looking), [Unreal interview](https://www.unrealengine.com/developer-interviews/28-people-and-two-cats-inside-the-making-of-stray) |
| **Bugsnax** (Young Horses) | An island, not a house: creatures that are half bug, half snack | — | Not a match; listed because it was asked. Its body-horror turn is the opposite of our tone | — | [PC Gamer](https://www.pcgamer.com/i-played-bugsnax-expecting-a-cute-adventure-but-instead-got-food-infused-body-horror) |
| **Belling the Cat** (Aesop) | Mice agree a bell on the cat would save them; nobody wants to do it | The oldest small-people-versus-cat joke | The late town deed (§4.5) | — | [Wikipedia](https://en.wikipedia.org/wiki/Belling_the_Cat) |

Sackboy and Ratchet are not tiny-people-in-a-house stories, so they are left out.

**What the list agrees on:** the danger is the pet, not the bugs; the bugs are neighbours, some friendly; the haul is
small and ordinary (a sugar cube, a stamp); each place reads from one or two big props; the owner of the house is a
legend, mostly unseen. That is our brief already.

## 2. Where things really live in a house

So the map stays believable. All bugs below are common in houses in Europe and North America.

| Creature | Where in a house | When | Sources |
|---|---|---|---|
| **Ant** (odorous house ant, "sugar ants") | Come in through cracks, window frames, door gaps; walk scent trails to sweets and water; kitchen counters, round the shower | Spring and summer | [Kentucky entomology](https://entomology.mgcafe.uky.edu/ef619), [Illinois Extension](https://extension.illinois.edu/blogs/flowers-fruits-and-frass/2019-05-02-ants-kitchen) |
| **Cockroach** (German) | Kitchens and bathrooms: by the stove, the sink, the dishwasher, behind wall plates; warm (21–24 °C), damp, dark; fits a 1.5 mm crack | **Hides by day, out at night** | [UC IPM](https://ipm.ucanr.edu/home-and-landscape/cockroaches/), [Penn State](https://extension.psu.edu/german-cockroaches) |
| **Silverfish** | Damp places (75–95 % humidity): bathroom, kitchen, basement; also attics, dark cupboards, **bookshelves**; eat paper, glue, starch | All year | [Missouri Extension](https://extension.missouri.edu/publications/g7376), [Ohio State](https://ohioline.osu.edu/factsheet/ENT-64) |
| **Woodlouse** | Come in **under doors** and by ground-floor windows; need damp; **dry out and die indoors** | After rain, warm spells | [Minnesota Extension](https://extension.umn.edu/household-insects/sowbugs-millipedes-and-centipedes), [Clemson](https://hgic.clemson.edu/?p=5940) |
| **Moth** | Clothes moths in dark, quiet places: wardrobes, attics, wool rugs, blankets; the larva eats wool. A moth in the bright kitchen is a pantry moth from flour or cereal | All year; adults fly to light | [Kentucky entomology](https://entomology.mgcafe.uky.edu/ef609), [MSU](https://www.canr.msu.edu/resources/clothes-moths) |
| **House spider** | Sheet webs in quiet corners, between boxes, behind the fireplace, under the sofa; waits by the web | **Autumn**: males wander the whole house looking for females | [NHM](https://www.nhm.ac.uk/take-part/identify-nature/spiders-in-your-home/house-spider.html), [Wildlife Trusts](https://www.wildlifetrusts.org/node/742) |
| **Dust bunny** (not alive) | Under furniture and in corners nobody sweeps: hair, lint, skin, old cobweb, held by static | Grows until the vacuum comes | [Wikipedia](https://en.wikipedia.org/wiki/Dust_bunny) |

**The cat.** House cats sleep 12–18 hours a day in naps (about 78 minutes each), and are most active at **dawn and
dusk**, less at midday and in the middle of the night ([Sleep Foundation](https://www.sleepfoundation.org/animals/how-much-do-cats-sleep),
[review, PMC](https://pmc.ncbi.nlm.nih.gov/articles/PMC9494968)). They like **high perches** (a view, safety, and warmth,
since heat rises) and sunny ones best ([PetMD](https://www.petmd.com/cat/behavior/why-do-cats-like-high-places),
[Ohio State, hiding](https://indoorpet.osu.edu/cats/uniquefeline/hiding-instinct)); they wait by windows watching birds
([24-hour study, TTU](https://www.depts.ttu.edu/animalwelfare/classes/ANSC3318/class-files/London-Dewhirst1.pdf)).
They hunt by **sight and sound, set off by movement**: stalk low, freeze, pounce; a thing that stops moving gets a
bop to make it move again ([Purina](https://www.purina.com/articles/cat/behavior/why-do-cats-pounce-stalk),
[iCatCare](https://icatcare.org/?p=1344)). Indoor cats play this same sequence on toys. So: freezing half works,
which is a good joke; hiding under something low works; a moving airship is the most tempting thing in the house.

## 3. The house

### 3.1 The rules of the map

- **One house** for all boxes. The boxes stand on one shelf in the Keeper's room. A new box opens one new room; the
  rooms of earlier boxes stay open (§5).
- **Scale** [est]: a person is about 1 cm tall, so a book is a cliff of 25 people, a door 200, the cat's head 10
  across. The airship flies at about knee height of a chair [est].
- **Rooms and spots.** A room has 1–3 **spots**: flat, high landing places for the airship, each with its own props.
  The airship lands, the notable walks out from there; the postcards are taken on that spot and around it. That keeps
  the art to a few small sets per room, never a whole room (research 20 §4 B, built from the style kit).
- **Doors.** The airship needs an open door to reach a room. Some days a door is shut (the bathroom, mostly): that
  room is greyed on the map for the visit [est]. Real, cheap, and gives the map some weather.
- **The house's time** [est]: the phone's local clock. Morning, day, dusk and night change the light in the postcards,
  where the bugs are (cockroaches at night) and where the cat is (§4). The tank keeps its own time.
- **Seasons** [est]: the house follows the real calendar lightly: ants in spring and summer, woodlice after rain,
  spiders wandering in autumn, the radiator hot in winter.
- **Names.** Every room has a people's name per belief stage, like the finds (the scholars rename it in the town).
  Proposals in the table; research 31 and the writing checklist own the final words.

### 3.2 The rooms

Order is the unlock order. Era = when the room opens. Finds: **E** = equipment, **D** = decoration (research 31 has the
full list; these are where they are found). Glimpse = the one wider postcard the first visit brings home.

| # | Room (people's name, village / town) | Era | Spots (where the airship lands) | Look at tiny scale | Finds (3–6) | Bugs | Hazards | Glimpse |
|---|---|---|---|---|---|---|---|---|
| 1 | **The Keeper's room: the shelf and the desk** ("the Keeper's Table" / "the Shelf of Boxes") | Village, first trip | The book tops beside the tank; the desk | Cliffs of book spines with gold letters; a ruler like a road; a mug as a tower; the lamp as a sun on a stalk; pencil shavings | Pen (E, the sword); paper clip (E, a hook); coin (D, "the Keeper's Moon"); eraser (D, a pink boulder); **the doll** (D, stolen: opens belief stage 2) | **Silverfish** in the old books | The desk's edge (a fall, caught by the airship's line); a sliding paper | **The tank from outside**: the first explorer sees the village through the glass and says "glass" (decided) |
| 2 | **The Keeper's room: the rug and the armchair** ("the Soft Plain" / "the Woven Field") | Village | The armchair's arm | A rug like a field of red and blue wool; the chair a hill of cloth; crumbs; dark under the chair | Button (E, a shield; D, a millstone); thread (E, climbing); sewing needle (E, a spear); a lost earring (D) | **Dust bunny** (the joke enemy); **moth** in the wool rug; **house spider** in the corner behind the chair (avoid) | The dark under the chair; the Keeper's slipper | The Keeper's slippers, huge, side by side |
| 3 | **The Keeper's room: the windowsill** ("the Bright Ledge" / "the Window Shelf") | Village | The sill by a potted plant | Warm white paint, a potted plant like a forest, a few dead flies, the glass bright and cold, a draught | Dried seed head (D); a marble (D, "a frozen sky"); a matchstick (E, the torch); a cork (D, a stool) | **Ants** on a trail through the window frame (spring, summer) | **The cat's afternoon spot** (§4); the draught; condensation in winter | **The outside, blurred**: light, a tree's green, sky. Never sharper than that |
| 4 | **The hallway** ("the Long Road" / "the Hall") | Village, late | The shoe rack; the radiator shelf | A long floor of boards; shoes like parked boats; coats hanging like curtains; a strip of daylight under the front door | Key (D, "the Great Tooth"); a stamp (D, the Borrowers' painting); hair tie (E, a sling); a pebble from a shoe (D); a lost glove's button (E) | **Woodlouse** by the front door (it is drying out: a kind notable can carry it home to the damp tank, §3.3); **house spider** wandering in autumn | **The cat's road** between rooms; the Keeper's feet; the door's draught; the radiator (hot in winter) | The front door, very far, light under it |
| 5 | **The bathroom** ("the Tiled Cave" / "the Water Room") | Town, first | The bath rim; the shelf by the mirror | A grid of white tiles like a frozen sea; the bath a white cliff; the tap dripping like a waterfall; steam | Cotton bud (E, a staff); bottle cap (D, a bath); hairpin (E); soap shard (D, a white stone); a seashell from the shelf (D) | **Silverfish** (damp); a **cockroach** at night | Slippery tiles; the plughole; the tap turned on (a flood); a shut door | The mirror, and in it, very far off, the shape of the Keeper (a towel, a blur; never a face) |
| 6 | **The kitchen** ("the Hot Country" / "the Kitchen") | Town | The counter by the bread bin; the table | Counter like a stone plain; a kettle like a hill that steams; crumbs; a sugar bowl; the fridge humming; **the cat's bowl** on the floor | Sugar cube (rations, Arrietty's haul); raisin (E, rations); toothpick (E, a spear); twist tie (E, a belt); bottle cap (D); a grain of rice (D, "the White Seed") | **Ants** (trail to the sugar); **cockroach** by the stove at night; a pantry **moth** | The hob (hot); the kettle's steam; the fridge door; the mop; **the cat at its bowl at dawn and dusk** | The window over the sink: the garden, blurred, and once, a bird |
| 7 | **The living room: under the sofa** ("the Low Dark" / "Under the Great Seat") | Town | The sofa arm (then down) | Dark low roof of cloth; a forest of dust; lost things everywhere; light in a line at the front | Coin (D); Lego brick (D, a house); a die (D); puzzle piece (D); pen cap (E, a helmet); a crumb-covered hair clip (E) | **Dust bunnies** (many); **house spider** (avoid); a **moth** | **The vacuum cleaner** (a weekly roar; everyone runs, never caught) [est]; the cat sleeping under there; the dark | The room from under the sofa: the fireplace and the TV's dark glass (or a bookcase, if no screens) |
| 8 | **The sunroom** (box 2, the oasis) ("the Glass House": they know glass houses) | Box 2, town | A plant shelf | Pots of cacti and succulents; warm; gravel like a desert; their own box's light from another angle | Cactus spine (E, a spear); a terracotta shard (D); a dried seed pod (D); a gardening label (D, a stone) | **Woodlice** in the damp pots; **ants** | Heat at noon; the watering can (a flood) | The garden, a little clearer than from the windowsill |
| 9 | **The stairs and the attic** (box 3, the mountain) ("the Stairs of the World" / "the Top Room") | Box 3, town | Each stair; a rafter | Stairs like terraces; the attic: rafters, boxes, old toys, a round window, dust in light | Thimble (E, a helmet); tin soldier (D, a statue); a jingle bell (E: the cat's bell, §4.5); an old button tin (D); a Christmas bauble (D) | **Clothes moths** in old wool; **silverfish** in old paper; **house spider** webs (avoid) | Gaps between rafters; a stack of boxes; heat in summer, cold in winter | The round attic window: roofs and sky. **Or** an old empty glass box: the Keeper had one before (open question 6) |

Later boxes [est]: the Keeper's bedroom (a wardrobe of moths), the cellar (a good fit for a cave or river setting:
woodlice, damp, a boiler), the laundry. Never the garden itself: the house is the world, the outdoors stays a blur.

### 3.3 The bugs as neighbours, not just foes

Fights stay small (research 20 §3); most bugs are better as **things that happen** in a postcard:

| Bug | How it plays | A postcard |
|---|---|---|
| Ant | Not fought: the notable follows the trail to the sugar, or steps over it. Brave notables shoo one off a find | "Ants carried the sugar first." |
| Cockroach | The one real fight, at night: fast, a shove with a pin, it runs. Day trips almost never meet one | A notable, pen raised, a cockroach half under the stove |
| Silverfish | Quick and harmless; slips away with a crumb. A chase | A silver streak across the tiles |
| Woodlouse | Harmless, rolls into a ball (pill-bug kind). **The kind trait brings a dried-out one home**, and it lives in the tank's damp soil (a small placed-life tie, research 18) | A notable carrying a woodlouse like a barrel |
| Moth | Flutters at the lamp at night; dusts the notable silver; may chase a light (a matchstick torch) | A moth as big as the airship, outside its window |
| Dust bunny | The joke enemy: it rolls, it makes them sneeze; "beaten" by a sneeze | A notable sneezing at a grey ball twice their size |
| House spider | **Never fought, never close.** Only its web (sticky, a route closed) and a shape in the dark. With the arachnophobia idea of Grounded, it can even be drawn as a dark blob with eyes | Not in a postcard, or only its web with a dropped button in it |

## 4. The Keeper's cat

### 4.1 Rules

1. **Never fought, never hurts anyone, never eats anyone.** No one is carried off (that is the Borrowers' cat, not ours).
2. **The worst it does**: a chase, a bop, a find dropped and left behind, the trip cut short. A notable comes home
   bruised and with less (the same worst case as research 20).
3. **It is the house's weather, not a monster.** It goes where a real cat goes, at the hours a real cat goes there,
   and the player can read it.
4. **It is never in the tank's room by surprise during the launch** [est]: the airship's start is a safe moment;
   the cat meets the explorers out in the house.
5. **The cat is always the Keeper's cat**: the people never curse it; they are in awe of it, then fond of it.

### 4.2 Where it is, by the house's clock [est]

| Time (phone clock) | The cat is mostly | So |
|---|---|---|
| Dawn (5–8) | The kitchen, at its bowl; then the hallway | Kitchen trips risky |
| Morning (8–12) | Asleep on the armchair (the Keeper's room) | The rug spot risky, the shelf safe |
| Afternoon (12–17) | **The windowsill in the sun**, or the sunroom | Windowsill closed by the cat, often |
| Dusk (17–21) | The kitchen again, then a patrol of the hallway; the most awake hour | Kitchen and hallway risky |
| Night (21–5) | Asleep with the Keeper, or under the sofa; short bursts of play | Under the sofa risky; elsewhere quiet (but cockroaches) |

Each trip draws whether the cat turns up, from this table plus a little luck. The map shows a **paw mark** on rooms
where the cat often is right now ("The Whiskers sleeps on the sill at this hour"), so it is a choice, not a trap.

### 4.3 How it is avoided

From the cat's real hunting (movement sets it off):
- **Freeze**: half works. The cat stares, bops once, loses interest. The best postcard in the game: a notable stiff as
  a post, a paw the size of a house above them.
- **Hide low**: under the sofa's edge, a book's overhang, the shoe rack: gaps too low for a paw.
- **Fly**: back to the airship and up. But a **moving airship is the most tempting toy in the house**: a mid-trip
  postcard of the cat swiping at it, the crew holding on.
- **Distract** (equipment, research 31): a rolled marble or a tossed thread end, and the cat chases that.
Traits: *brave* stands still longer, *clever* picks the hiding place, *dreamer* forgets and waves at it (and gets bopped).

### 4.4 What the people know of it, and the gossip line

The people only learn the cat from the explorers, so the existing gossip line moves. Today
(`docs/design/relics-and-glass-voice.md`, row 38, town): "{0} spread a rumour that the Keeper has a cat. It caused quite a stir."

| Moment | Proposed line [est, to the writing checklist] |
|---|---|
| Before anyone has met it (village) | none: the people don't know |
| After the first meeting, village gossip | "{0} swears the Keeper keeps a giant with whiskers. Half the village believes it." |
| Village, later | "They call it the Whiskers. Nobody says it twice after dark." |
| Town, once the Keeper's voice is heard calling it | "{0} heard the Keeper call the Whiskers by name. Its name is {cat}." |
| Town gossip (today's line, reworded) | "{0} spread a rumour that the Keeper's cat sleeps on the sill all afternoon. The explorers plan by it." |
| After the bell (§4.5) | "You can hear the Whiskers coming now. The children made up a song about it." |

The word "cat" only arrives through the Keeper's voice (the people never name things they could not know: the
closed-world rule is lifted for the house, the premise still has to hold).

### 4.5 The arc: from fear to belling to peace

- **Village**: the cat is a rumour, then a terror seen in postcards.
- **Town**: explorers learn its day (the paw marks on the map become more exact as more trips meet it [est]).
- **The deed**: a jingle bell (attic, or a late find in the hallway) and a brave party: **they bell the cat**, Aesop's
  story turned into a win. From then on the cat is heard: its meetings cost less [est]. A staged moment (one per box).
- **Peace** (open question 5): the cat comes to the shelf and looks into the tank; the people wave; kids dare each
  other to touch the glass where its nose is. Arrietty's Niya does the same turn.

## 5. What the player sees

| Seen | How | Cost |
|---|---|---|
| The launch and the return | Live, in the tank: the airship leaves the building, rises over the rim; comes back, the haul is unloaded, everyone gathers | The tank we already build |
| The trip | 1–3 **postcards** per trip, plus mid-trip ones (decided): the notable on a spot, a big prop behind, sometimes a bug or the cat | One small set per spot (§3.1), reused with different props and light |
| A room's **first look** | Once per room, a wider postcard, kept in the Book and used as the room's picture on the map | 11 pictures in all [est] |
| The map | **Drawn by the people**, not a floor plan: rough shapes, the people's names, filled in as explored; in the town a cartographer redraws it neater | 2D art, per belief stage |
| The Keeper | Only parts: hands, slippers, a blur in a mirror, a voice through the wall. Never a face | — |
| The outdoors | Light and blurs through glass (windowsill, kitchen, sunroom, attic window). Never sharp, never visited | — |
| From inside the tank | The cat's eye and whiskers at the glass, once in a while (only after the peace, open question 5) | One scene |

**Never shown**: the whole house at once, other people living there (open question 7), the street, screens with
pictures on them.

**Box 2 and on**: the same rooms, a little changed (seasons, a moved chair, the woodlouse family grown). Box 2's first
explorers land on the shelf and **find box 1 next door**: the old village through the glass, the first scene of the
new box's expeditions.

## 6. Open questions for the owner

1. **Room order**: Keeper's room (3 spots) → hallway in the village; bathroom → kitchen → under the sofa in the town?
   (The decision of 2026-11-07 says the bathroom, then the kitchen.)
2. **The house's era and feel**: cosy and timeless (books, lamp, radiator, kettle, records) with no screens? Or today's
   house? It decides finds like the Lego brick and the TV's glass.
3. **Real clock**: does the house follow the phone's time of day (the cat at dusk, cockroaches at night) and the real
   seasons? Proposal yes.
4. **The cat's name**: the people learn it from the Keeper's voice. Pick a name, or let the player name it?
5. **Peace with the cat**: does the cat ever come to the tank and look in (a scene from inside), and is that the end
   of the cat's arc, after the bell?
6. **The attic**: box 1's last town room (as #449 lists it) or box 3's room? And does it hide the Keeper's old empty
   glass box (they had a tank once), or is that too big a reveal?
7. **Who lives in the house**: only the Keeper and the cat? (Proposal yes: one big person, one pet.)
8. **Scale**: a person about 1 cm tall [est], so a book is 25 people high. Fine as a working number for the art?
9. **Shut doors**: OK that a room is sometimes closed for a visit (the bathroom door)?
10. **The spider**: drawn as a shape and a web only, never close up? Proposal yes, for players who fear spiders.
