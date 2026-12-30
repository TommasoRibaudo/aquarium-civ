# Things on the shelf: making the Keeper's room feel lived in

Status: **2026-12-29. The owner picked C (version B without the books) and approved the final shapes. Built in the game on
branch `vs/shelf-things` (#1118); the motion waits for the owner's OK on a clip.** ★ = recommended.

**In the game** (`View/Shelf/`): `ShelfThings.cs` (when and where), `ShelfThingsMesh.cs` (the shapes), `Resources/ShelfSoft.shader`
(window light, steam, soft shade). What differs from the Blender design, and why:

- **Vines:** the longest one hangs right of the box; in the first design it went through the glass corner.
- **The new box:** when the last moment starts, the jar, mister and mug slide 7.9 u along the shelf, and come back after it.
- **Low camera from the right:** the same three duck out of the way when they stand between the camera and what it looks at.
- **Low sun:** their shadow is cast by a copy that gets flatter as the sun sinks, so it is never longer than with the sun at 30°.
- **After the first finished box** the wall keeps all three drawings and the full plant.
- **No row in people-and-things.md:** these stand outside the glass, where the people can't reach them.
- **Tea** [est]: hot for 90 s, cold after 4 min, fresh again after a minute away.
- **Triangles in the game:** wall about 450 / 850 / 1,200 (camp / village / town), shelf 604 (drawn once more for its shadow).
- **Cheats:** debug panel, "Keeper's shelf (#1118)": hide, force the era, fresh or cold tea.

Files in `F:/GameDev-media/shelf-items/`: `shelf_final.py` (render all with `render_final.sh`), `4-final-phone.png`,
`5-final-close.png`. The rough versions A and B: `shelf.py`, sheets 1 to 3.

- **Plant:** on a small wall shelf, trailing down the wall. The main shelf is 9.4 u deep, so a plant at the back can't reach
  its front edge, and anything tall on the left stands between the camera and the box. It grows with the era.
- **Tools and mug:** right of the box, where the camera sees them past it. Other boxes go on the left. The mister stands beside the jar.
- **Dusk:** the jar, mister and mug cast no sun shadow while the sun is low, or it reaches across the whole box. A soft
  dark patch under each keeps them on the shelf at every hour. In the game the shadow must fade, not pop.
- **Triangles:** wall shelf 56, plant 278 / 540 / 766 (camp / village / town), jar and tools 210, mister 110, mug 272,
  drawings 232. At most 1,646 in all, plus the soft light, steam and contact patches.
- **To solve in the game:** the new box in the last moment lands on the mug's spot, so the mug, the mister and the jar must be gone first.

## 1. What is there today

- One plank shelf and one plain wall, drawn by `BoxView.BoxAndRoom`. Nothing else stands there in a first game.
- `ShelfProps` adds the other boxes, and for a finished box its lamp, brass plate and relic plinths.
- On a phone the bare wall above the box is the largest empty area of the screen, then the bare wall under the shelf.
- The room's light already follows the hour (`DayLightDriver`), but nothing in the room shows it except the wall's colour.

## 2. The idea

**Someone lives here, and they were here a minute ago.** Each thing must do at least one of these:

1. **Move a little** without asking for attention (steam, a leaf).
2. **Show the hour** (sun and leaf shadows by day, a warm light at night).
3. **Show the Keeper** (their tools, their tea).
4. **Change over the game** (the wall fills up as the town grows).

Things that only fill space are left out (the books went for this reason).

## 3. The things

### First set ★

| # | Thing | Where | What makes it alive | Triangles [est] |
|---|---|---|---|---|
| 1 | **Trailing plant** in a clay pot | A small wall shelf, upper right; vines hang down the wall | Leaves sway slowly; a vine is a little longer in each era | 900 |
| 2 | **Window light on the wall** (the window itself is never seen) | Upper wall | A soft window-shaped patch with moving leaf shadows by day, orange and lower at dusk, faint and blue at night | ~0 |
| 3 | **The Keeper's tools**: tweezers and spade in a jar, the mister beside it | Right of the box | The tool in your hand is missing from the jar, and comes back when you put it away | 700 |
| 4 | **Mug of tea** on a coaster | Right of the box, near the front | Steam when you open the game; it thins out and stops after a few minutes | 350 |
| 5 | **The Keeper's drawings**, pinned to the wall | Wall, above the box | One is added at each era: the first tent, the first house, the church. One corner lifts now and then | 200 |

### Second set, after the first is on a phone

- **A small reading lamp** that comes on at dusk, with a moth circling it. It has to look different from the brass museum lamp.
- **A ladybird** that walks along the shelf's edge, rarely, and flies off if tapped.

### Left out on purpose

- **The cat.** Its place, its name and when it first comes to the shelf belong to the expeditions (research 30 §4,
  open questions 4 and 5). Showing it now would spend that moment.
- **Books** (owner, 2026-12-29: version C). They crowded the corner behind the tools and the vines.
- **A clock.** The box's day is not the phone's time, so a clock would disagree with either the light or the player's own clock.
- **Screens, brands, plastic.** Cosy and timeless is research 30's open question 2; this plan assumes yes.

## 4. Rules for placing them

Units: 1 u is about 6 cm, because a person is about 1 cm tall (research 30) and 0.17 u. A mug is about 1.5 u, a book 3 to 3.5 u.

| Zone | Room | Limits |
|---|---|---|
| Behind the box | z 4.0 to 5.2, 1.2 u deep | Seen through the glass, so it stays calm there: low contrast, nothing right behind the town |
| Left and right of it | from x ±3.2 | Another box takes over from x ±4.4 (`SlotStep` 7.6): anything wider has to make way |
| In front | z -4.2 to -2.4 | The plate and plinths of a finished box use the middle |
| The wall | up to about y 9 at full view | The title and buttons cover the top |

- **The box stays the brightest and busiest thing.** Muted palette colours; no saturated accents outside the glass.
- **No shadow on the land.** Tall things go on the side away from the sun; check every hour, because the sun turns.
- **They make way.** When a second box is on the shelf, or a new one is being set down, the side things move to the back
  strip or go. The founders' walk along the ruler must stay clear.
- **Taps go to the box first.** Only the ladybird would take a tap, and that is in the second set.
- **The people don't talk about them** (closed world). The "people use everything" rule is for things in the box, so it doesn't apply.

Positions were checked with a projection of the game's camera on a 1179 × 2556 screen (fitted, not measured in the
Editor). At the normal zoom the far left and right of the shelf are cut off at some angles; at the widest zoom all zones show.

## 5. How to build them

**Yes to Blender, for design; the game draws them from code**, like the lumber mill (#860) and the house looks (#686).
That keeps one palette, one shader and the same light, and adds no model files.

1. **Blockout in Blender.** One script, `F:/GameDev-media/shelf-items/shelf.py`: the box, shelf and wall at true size, the
   first set in place, the game's camera. Renders at phone size: noon, dusk and night, and one with a second box.
   Two arrangements: **A, sparse** (plant, jar, mug, light) and **B, lived in** (all six).
2. **Owner picks** an arrangement and says what to change.
3. **Final shapes in Blender**, one close render each, with triangle counts.
4. **Port** to a new `View/Shelf/ShelfThings.cs` with `MeshBuilder`: one merged mesh for the still things, separate parts
   for the leaves, steam, tools and light. It stays out of the box's own Base mesh, so land rebuilds cost nothing extra.
5. **Movement:** the sway and the light patch in the shader; steam as a few soft quads. Owner signs off the motion from a clip.
6. **Editor pass:** shots at the same angles as the renders, the whole day, the second box, the last moment, photo mode.
7. **Debug cheats:** things on and off, era of the drawings and plant, fresh or cold tea.
8. **Phone check** in the next TestFlight. Budget: at most 4,000 triangles and 6 more draw calls [est].

Steps 1 to 3 need no Editor. The same mug, books and pencil-jar shapes can serve later as the expeditions' first room
(research 30, spot 1: book cliffs, a mug as a tower), so they are worth designing once.

## 6. Risks

- **Clutter.** The bare wall also gives the box calm. That is why arrangement A exists.
- **Reading the town through the glass.** Books and drawings behind it are the most likely to hurt; judge them on the phone-size render.
- **Old relics.** #459 removes the relic plinths, which frees the front; don't design around them.

## 7. Open calls

1. Do the drawings show fixed scenes ★, or pictures of the player's own town? The second is nicer and much more work.
