# Building looks: the standard process

Owner, 2026-12-06: after the house looks (#686: sets A and C, mixed in every box), the other buildings no longer fit the
theme. The market goes first. **Every building is redone with this one process. The camp stays as it is for now.**

The house work (#686 → #893–#897, #919) is the model. Its references and rules are in `docs/research/24-buildings-age.md`,
its decisions in `docs/decisions.md` (search 686, 894, 895, 896), and its Blender script and renders in
`F:/GameDev-media/686-houses/` (`houses.py`).

## The sets the buildings must match

- **Set A, historic** (north-west European medieval → early modern):
  - village: wattle-and-daub with hipped thatch and a smoke hole, then a lime-washed timber frame
  - town: a jettied house with terracotta, then stone and slate with a dormer
- **Set C, longhouse / turf** (Nordic):
  - village: a turf hut, then a plank longhouse
  - town: red board houses (falu red, white trim), then stone and boards
- **Rules the houses already follow; buildings follow them too:**
  - roofs bigger than the walls in the village
  - "old" = mud, thatch, turf, posts in the ground, woven fences; "established" = limewash, shingle or tile, stone footing,
    chimney, small windows
  - windows dark by day and lit at night (`MeshBuilder.Window`, `DayDark`, #896)
  - nothing past the lot (`HouseLookFitTests`)
  - every look has a window or detail on the side facing the camera, never a blank slab (owner, 2026-12-06)
  - palette from `houses.py` `P` / `Palette.cs`; no new saturated colours without a reason

## Steps, per building family

1. **Triage:** take the building's row from the audit (`F:/GameDev-media/civic-audit/report.md`): fits, tweak or redo, and
   what clashes. "Fits" stops here.
2. **References:** 6–10 real or historic examples per set (museum villages, open-air museums, period drawings and
   reconstructions), plus 1–3 game references if useful.
   - Say what each one teaches at toy scale: silhouette, material, roof, what makes it read as that building from far away.
   - Compare them with the house references, so the building's materials, roof and palette are the same family as the
     homes of that set and era.
   - Write it up as a research note: `docs/research/NN-<family>-looks.md`, with sources, `[unverified]` and `[est]` marks
     as in research 24.
3. **Shared or per set:** say whether the building follows the box's house set (an A and a C version) or is one shared
   design, and whether it has a village and a town look. Recommend; the owner decides.
4. **Blender proposals:** a script `F:/GameDev-media/building-looks/<family>/<family>.py` that imports `houses.py`'s
   helpers (MB, gable, hip, frame, window, door, palette).
   - **Two options per set** (or two shared ones).
   - Renders of each option alone, from the game's camera, at noon and at night.
   - The same building **beside A and C homes of the same era**.
   - A phone-scale crop: how it reads at about 30 px per person.
   - The triangle count, against the current piece (`Tools/HouseBench` builds the current `Pieces` code offline).
5. **People use it:** list the building's work and life uses from `docs/design/people-and-things.md`.
   - Check every option keeps their spots working: door, counter, yard, sails, bell.
   - Flag any spot that moves.
   - A new part (a porch, a bench, a stall front) needs its uses, per the core rule.
6. **Review page:** one artifact per wave, with the references, the options side by side, the in-context renders and the
   questions. The owner picks.
7. **After the pick:**
   - a decisions row
   - a build issue per building (Slice board, `type:polish`)
   - the port to `Pieces` (a MeshBuilder builder; precedent: Lumbermill #860 and the house looks)
   - HouseBench fit and window tests
   - the Editor pass with shots from the game's camera
   - animations for any new use (spec → sign-off → AnimBench → AnimLab)
   - a tester pass

## Waves

- **Wave 1:** the market and stalls; the church and church square; the windmill. (Owner named these.)
- **Later waves** follow the audit's order, by how much a player sees them (town square and green first): the watermill
  and weir, the craft buildings (bakery, smithy, workshop, shop, kiln, dyer), the guildhall and townhouses, the yards
  (lumber mill, timber yard, quarry), the farm and outbuildings, the jetty, the well, and street props.
