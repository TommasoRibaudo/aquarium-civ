# Office looks: telling the town's offices apart at a glance (draft, 2026-12-20)

Status: **signed off by the owner 2026-12-20** ("they're mostly fine, they can go into production"), as drawn in round two
with one fix: the miller's sack sat beside the head and the builder's plank and mallet stood up by the head, both odd.
The sack now hangs on the miller's back, the mallet hangs head-down from the builder's hand and the plank is under
the other arm (the close render below). The four calls take the ★ answers (the owner can still change them).

The owner (2026-12-20): every office in town should have its own look, "fairly recognizable, like the town guard or
the priest".

## What there is today

Every office-holder wears the same marks: a wide sash and a headband in the office's colour (`Palette.RoleAccent`,
`PegDoll.Body`). The chief, headman and lord share gold. [notable-roles.md](notable-roles.md) §6 asked for "a small
coloured accent, no gear, no costumes". The owner's request replaces that rule.

On a phone at the default zoom a person is about 35 px tall and their head about 13 px. A 3 px sash in a slightly
different colour can't tell the miller from the guildmaster. Only **shape** reads at that size: what sticks up above the
head, what changes the body's outline, and a tall thing held in the hand.

## The proposal: one shape per office, the colour kept

Each office keeps its colour and gets a **silhouette nobody else has**: a hat or headdress, plus at most one body piece
or one tall held thing. Renders on the game's peg doll, from the default camera angle:

![close](results/office-looks-close.png)

(Round two, with the blind-test fixes. Round one: [close](results/office-looks-close-r1.png), [phone](results/office-looks-phone-r1.png).)

The same people at phone pixels (doubled to make them easier to inspect), mixed in with farmers in straw hats:

![phone](results/office-looks-phone.png)

| Office | Era | Head | Body / in hand | Reads at phone size? |
|---|---|---|---|---|
| **Chief** | camp | a fan of four feathers with red tips, the gold headband | the gold sash | yes: the only spiky head |
| **Headman** | village | a soft brown cap with a gold band and **one** feather (the chronicle already says "They kept the feather") | the gold sash | so-so: the feather is thin |
| **Lord** | town | a gold circlet with points | a long red cloak with a pale collar, the gold sash | yes: the red cloak |
| **Priest** | village, town | bare head, the hood down on the shoulders | a plum robe to the ground, a white stole, a **shepherd's crook** | yes: the crook's hook |
| **Miller** | village, town | a floppy flour-white cap with the blue band | a white apron | weak: mixes with straw hats |
| **Innkeeper** | town | a rose headscarf, knotted at the back | a long rose apron, a tankard | yes: a block of rose |
| **Guildmaster** | town | a wide black hat with a teal band | a gold chain of office | yes: the only black hat |
| **Master builder** | town | an orange stocking cap with a tassel | a tall striped **measuring rod** | yes |
| **Merchant** | town | a big puffed red hat | a fat purse at the belt | yes: the red hat |
| **Captain of the watch** | town | a grey iron helmet with a brim | a blue tabard, a **spear** with a pennant | yes: helmet and spear |

The leader's line carries a story: four feathers (chief) → one feather kept (headman) → a crown and a cloak (lord). The
era moment's sash, cloak and chair beat would then show something real.

What I avoided: anything that reads as a real-world group's uniform or symbol. The first priest render (a white pointed
hood over a white robe) resembled a hate-group hood and was dropped at once. The priest keeps white only in the stole.

## Blind test (2026-12-20)

Owner's idea: show the pictures to a small model (Claude Haiku) with no context, and ask which job each figure has. The
file names were neutral. Two runs: the close lineup (12 figures, unlabelled) and the phone-size crowd.

| Figure | Lineup: its guess | Crowd: picked out? | Verdict |
|---|---|---|---|
| villager | commoner, "nothing distinctive" | no | right |
| today's sash | "runner or scout, low confidence" | no | **today's mark says nothing** |
| chief | "tribal warrior, hunter or scout" | "crier or speaker" | reads as a warrior, not a leader |
| headman | "same group as the chief, hunter or warrior" | no | **miss** |
| lord | "king, ruler or chief", the clearest | "ruler or chief", the clearest | right |
| priest | "shepherd, or an elder with a crook" | "shepherd, elder or priest" | half: the crook says shepherd |
| miller | "baker or cook" | "cook or baker" | half: the right trade, the wrong shop |
| innkeeper | "innkeeper, barmaid or brewer" | no | right close up, lost in a crowd |
| guildmaster | "town guard or official" | "official or judge" | half: an official, which it is |
| master builder | "priest, sage or surveyor" | "standard-bearer or herald" | **miss**: the pointed cap reads wizard, the rod reads banner pole |
| merchant | "forager or farmer with a pouch" | no | **miss**: a red hat alone says nothing |
| captain | "town guard or watchman" | "guard or flag-bearer" | right |

Right: lord, captain, innkeeper (close up). Half: priest, miller, guildmaster, chief. Missed: headman, builder, merchant.
What the misses have in common: **a hat alone gives a person a rank, not a trade.** What worked was a held thing or garment
that belongs to the job (the spear, the tankard and apron, the crown and cloak). Fixes for a second round:

- **Merchant:** a pair of scales in hand, or a bolt of cloth over the arm; the red hat stays.
- **Master builder:** a mallet and a plank or set square instead of the rod (the rod read as a banner pole); a plain
  leather cap instead of the pointed one.
- **Miller:** a flour sack on the shoulder (Choice 4 below); the white cap alone reads as a baker.
- **Chief and headman:** a leader's thing in hand, a carved staff, so they read as leaders and not warriors; the feathers stay.
- **Priest:** keep the crook but add something a shepherd doesn't carry (a small lantern or a book), or a straight staff
  with a disc on top.

One small model is a rough stand-in for a player, but it agrees with the phone-size render: shape works, and it works best
as an object of the trade.

## Blind test, round two (2026-12-20)

The five fixes were applied: scales and a bolt of cloth for the merchant, a leather cap, mallet and plank for the
builder, a flour sack and white sleeves for the miller, a carved staff for the chief and headman, and a staff with a
gold ring plus a book for the priest. Two **new** small-model agents (none had seen round one) got the same questions.

| Figure | Lineup: its guess | Crowd: its guess | Round 1 → 2 |
|---|---|---|---|
| chief | "shaman or hunter" | "ceremonial leader or chief" | half → half (right in the crowd) |
| headman | "shaman or hunter, like the chief" | "guard or spear-bearer" | miss → **miss** |
| lord | "king or ruler" | "ruler or king", high confidence | right → right |
| priest | "priest, elder or scholar" | "shepherd or priest" | half → **right** |
| miller | "miller, baker or grain merchant" | "holding a shield or basket" | half → **right** close up |
| innkeeper | "innkeeper, cook or brewer" | not picked out | right → right close up |
| guildmaster | "gentleman, official or merchant" | "official or notable" | half → half |
| master builder | "carpenter or builder" | "woodcutter or builder" | miss → **right** in both |
| merchant | "merchant or judge" (the scales) | "craftsman", low confidence | miss → **right** close up |
| captain | "guard, scout or standard-bearer" | "standard-bearer or herald" | right → half: the pennant reads as a flag |

Close up: **7 right** (was 3), 2 half, 1 miss. In the crowd at phone size, the crown, the plank and the feathers carry;
small held things (scales, sack, tankard) are mostly lost.

Left to fix:

- **Headman:** reads as a second chief. It shares the chief's feathers, staff and gold. Give it its own thing: drop the
  staff and keep the one feather in the cap, and add something a village head holds, such as a ring of big keys at the
  belt or a horn to call people.
- **Captain:** drop the pennant (it turned the spear into a flag) and keep the helmet and spear.
- **Small held things at phone size:** they show close up, where people look at a notable, and not across the whole box.
  The hat or garment has to carry the crowd read. That already works for the lord, builder and chief.

## Things that need a call

1. **The looks.** Which of the ten work for you, and which should change?
2. **The held things** (crook, spear, rod, tankard). An office-holder keeps their job, so their hand is often busy with
   a tool. ★ Carry the office's thing only during office time (the role first, then the job, as their day already
   runs), and keep the hat on all day · always carry it, and drop the job's tool · no held things, hats only.
3. **The sash.** ★ Keep the coloured sash on everyone with an office as well (colour plus shape, and the gold still
   marks the leader) · drop it now that the shapes do the work.
4. **The miller.** The white cap is too close to the farmers' straw hats at phone size. ★ A flour sack carried on one
   shoulder during office time, and flour-white sleeves · a bigger, whiter cap · keep it as drawn.

## Built (#1069, 2026-12-20)

`PegDoll.Office.cs`: `Look.office` from the role (`PegDoll.OfficeOf`), the office's headwear and body pieces in `PegDoll.Body`, the
miller's white sleeves, the fit-under top per look (`DressedTopOf`). In office time (a role beat, or the role's own work: the mill,
the site, the big stall, the court) an empty hand holds the office's thing (`OfficeProp`). Debug panel: "Office looks: dress
notables" (the grown-up notables in the ten offices in turn), "hold things" (the office's thing whenever the hand is empty),
"clear". Shots: `OfficeLookShots.Lineup` (the ten side by side on a town green), `OfficeLookShots.Town7`.
Two departures from the mock: the priest's book is left out (it would be part of the body and float while the arm swings),
and the master builder carries the mallet without the plank (one hand). The miller's sack rides on the shoulder in office time.

## What building it takes (once signed off)

- `PegDoll.Look` gets an `office` field. `PegDoll.Body` builds the office's head and body pieces in place of the plain
  role headband. Kids never hold offices.
- **Heights.** The fit-under rule (`PegDoll.DressedTop`, used at doors and under roofs) assumes nothing rises more than
  0.06 above the head. The chief's feathers, the lord's points and the merchant's hat go higher, so `DressedTop` becomes
  per-look, or tall headwear tilts back under lintels.
- **Held things** are new `PropKind`s (crook, spear, measuring rod, tankard) shown in the hand slot when no job tool is
  out.
- **The era change** swaps the leader's head: feathers → cap with one feather (camp → village), → circlet and cloak
  (village → town).
- A **debug cheat**: dress any notable in any office's look, to compare them in the box.
- **Checks:** a per-office screenshot at default zoom (does it read?), the doll-jump and door-fit tests, and the
  triangle budget (about 30-60 extra triangles a role-holder, at most ~10 role-holders).
- No new animation is needed for the looks themselves. A gesture with the held thing (raising the crook at a wedding,
  the spear at the night round) would be specced and signed off separately.

Sources: a Blender mock, `F:/GameDev-media/office-looks/offices.py` (`close` and `phone` views), the game's doll
proportions (`PegDoll.Consts`), its palette and role colours.
