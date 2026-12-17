# 39. The village centre: homes first, the square after

Research for the owner, 2026-12-11, from private feedback #142–#144 (build 33, a village at year 60). Docs only: no game
code, no Editor. **[unverified]** = not confirmed in a fetched source; **[est]** = my guess, to tune on renders and in play.

## The problem, as seen

- The village's church went up on the hilltop, on the far side from the homes. In front of its door lay a large,
  perfectly rectangular paved square, flat and tilted on the slope. Nothing stood round it, and fields sat on the hill behind it.
- The owner says real centres don't come first with the homes after them: it's the other way round.

## Why the game does this today

- **The church may only go where a full church square fits in front of its door** (`Placer.cs:634`, `ChurchSquareFits`).
  The square is 1.1 × 0.9 u at full size, 0.8 of that at the smallest (`Encyclopedia.ChurchSquareW/D`). In the 6 × 6 u box
  that is room for about four houses. That much free, gently sloping ground is rarely inside the village, so the church is
  pushed out to open ground (here, the hilltop).
- **The square is one rigid rectangle**, squared to the church's door (`ChurchSquareRect`) and drawn as one paved slab
  (decisions 2026-12-02, #861 steps 1–3). Nothing about its shape comes from what is already built.
- **Homes line the square only after it exists** (#861 step 2, decisions 2026-12-03). The church is one of the last buildings,
  and the 20-slot box leaves "one building or so" after it (decisions, same row), so the square stays empty.
- **The game already has a real centre: the green** (`SiteMap.GreenR` = 0.42 u round the camp's fire,
  `spec.centreX/Z`). The camp's homes grew round it, and the festival, the dances and the town square use it. Yet the
  church square is kept off the green (only its rim, `ChurchSquareGreenRim` = 0.12 u), so the church looks for its
  centre somewhere else.

## 1. How real village centres formed

- **The open space came first as unbuilt land, not as something people made.**
  - Historic England: most early medieval greens were unplanned. Scattered farms spread onto the edges of small grazing
    commons, which "became village greens by default". Planned greens (for markets, or a defended core with houses packed
    round them) came later. ([Heritage Calling](https://heritagecalling.com/2024/09/26/the-history-of-england-village-greens/))
  - Greens also formed where a village grew up to the edge of a common. They often had a pond: Finchingfield's green slopes
    down to its duck pond. ([Wikipedia: Village green](https://en.wikipedia.org/wiki/Village_green); a Durham thesis sorts them
    into planned, partly planned and leftover: [etheses.dur.ac.uk/6120](https://etheses.dur.ac.uk/6120/))
- **German Angerdorf:** the green (Anger) is lens-, eye- or triangle-shaped common land. It started with no buildings on it;
  the church, school and smithy were added onto it later, often next to a pond or stream. Houses face it with their eaves,
  and barns sit at the back of each plot. ([Wikipedia: Angerdorf](https://en.wikipedia.org/wiki/Angerdorf))
- **Rundling:** started as 5–7 farms (later up to 20) in a horseshoe round a common green, with one way in. The church and
  burial ground are almost never inside the ring: they sit outside it, usually on higher ground. Fields lay in front of the
  village and pasture behind. ([Wikipedia: Rundling](https://en.wikipedia.org/wiki/Rundling))
- **Haufendorf:** an irregular cluster of plots of different sizes, with open fields and common pasture around it.
  ([Wikipedia: Haufendorf](https://en.wikipedia.org/wiki/Haufendorf))
- **The church on the edge:** in England the church and manor often stand apart from the village, usually within half a
  mile. ([Surrey Archaeology](https://www.surreyarchaeology.org.uk/sites/default/files/EMedSry06.pdf))
- **Plots and fields:** each house sat on a toft with a long croft (garden strip) behind it, and the open fields lay beyond
  the crofts. So the fields are behind the houses, never between them and the centre.
  ([Buckinghamshire HER](https://heritageportal.buckinghamshire.gov.uk/theme/tbc603), [Wikipedia: Toft](https://en.wikipedia.org/wiki/Toft_village))
- **Paving came late and only in towns.** Pavage grants began with Beverley in 1249. Village greens stayed grass, and town
  squares were cobbled bit by bit. ([Wikipedia: Pavage](https://en.wikipedia.org/wiki/Pavage),
  [Designing Buildings](https://www.designingbuildings.co.uk/wiki/Britain's_historic_paving))
- **Town markets filled in:** they were often wedge-shaped spaces at one end of the town. Over time the stalls became
  permanent rows (Salisbury's Butcher Row, Ludlow). ([British History Online](https://prod.british-history.ac.uk/node/34872))

**For us:** the homes come first, and the centre is the common ground left between them, irregular and grassed. The church
goes on its edge (often the high side), and paving comes only with the town.

**Pictures to look at:** Finchingfield green (Essex) with its pond; Milburn (Cumbria), houses round a green; a Wendland
Rundling from the air (Satemin, Lübeln); Ludlow market place, with the rows built into it.

## 2. How other games do it

| Game | Does the centre come first? | Slopes |
|---|---|---|
| **Townscaper** | No: grass appears only inside a closed ring of buildings ([fan guide](https://www.supercheats.com/townscaper-cheats-tips) **[unverified]**) | follows the grid |
| **Foundation** | Homes grow by themselves in zones the player paints; the church and market are monuments the player places ([PC Gamer](https://pcgamer.com/foundation-is-a-freeform-medieval-city-builder-with-no-grids-to-follow)) | paths form where people walk |
| **Manor Lords** | The player places the market as a plot, and families fill it with stalls ([wiki](https://wiki.hoodedhorse.com/Manor_Lords/Marketplace/en)); players complain that grid layouts look "too modern" | curved plots |
| **Tiny Glade** | Walls and doors adapt to what is built ([80.lv](https://80.lv/articles/exclusive-tiny-glade-developers-discuss-bevy-proceduralism-publishers-cozy-games/)) | paths up slopes turn into stairs; the ground is followed, not flattened |
| **Farthest Frontier** | — | flatten tool, and buildings tilt; players dislike both ([forum](https://forums.crateentertainment.com/t/slope-problem-building/128759)) |
| **Watabou's generators** | A small plaza in front of each temple; the central plaza is optional ([devlog](https://watabou.itch.io/medieval-fantasy-city-generator/devlog/1579/some-answers-and-comments)) | — |
| **Emilien et al. 2012**, villages on any terrain | Seeds and roads come first, then parcels round them, then buildings that adapt to the local slope ([paper](https://perso.liris.cnrs.fr/egalin/Articles/2012-villages.pdf), abstract only) | per building |

**For us:** games with player-placed squares (Manor Lords, Foundation) have a player deciding where the square goes. We have
no player there, so we should copy the games where the square comes out of what is built (Townscaper, the
Emilien paper). On slopes, the lesson is to follow the ground and not lay large flat slabs.

## 3. Options for our village

All five keep the 20 slots, the festival and dance rules, and the people's uses. Only **where the centre is** and **how it
looks** change.

1. **The green is the centre; the church joins its edge (recommended).**
   - The church goes on the green's rim, preferring the high side, with its door facing the green. Its "square" is the green
     itself plus a small churchyard (a low wall that steps with the ground).
   - The dances, tables and waiting rows that #861/B83 put on the church square move onto the green in front of the door.
   - No new paved slab in the village.
   - Pro: the church always stands among the homes. It reuses the centre the camp already grew. Rundling and Angerdorf
     do exactly this.
   - Con: the green has to hold the festival and the church's days (they don't happen at the same time **[est]**), and the
     #861/B83 sign-offs about the church square change.
2. **The centre is the open ground the houses leave, fitted after they stand.**
   - Each time a lot is added, the centre is recomputed as the biggest open area facing house fronts near the green. Its
     outline is the house fronts plus a margin, so it comes out irregular on its own.
   - The church takes a lot on that outline.
   - Pro: the most "real", since the shape comes out of the town.
   - Con: the centre keeps moving as the town grows. A sparse village may have none, and it is harder to test.
3. **The widened junction.** The centre is where the main paths meet near the green, widened into a lens or wedge that grows
   with each era.
   - Pro: cheap; it reads well from above.
   - Con: needs the path network to settle first, and on a hill the junction can land on the slope.
4. **Grass, then worn earth, then cobbles (pairs with 1, 2 or 3).**
   - Village: the centre is grass with worn paths across it.
   - Town: cobbles spread in from the house fronts and the paths, and the plaza's stalls stand along the edge.
   - Everything is drawn following the ground, never one flat slab. Only each building's footprint gets a small step or
     plinth.
   - Pro: shows the town growing; matches the pavage history.
   - Con: it redoes the town centre's paving look (decisions 2026-12-02, #861 steps 2b–3).
5. **Keep the square, but move it and trim it** (the least change).
   - The church square must touch the green (or the homes' centre), is draped on the ground and cut to the house fronts.
   - Pro: the smallest code change.
   - Con: it is still a square planned first, which is what the owner objects to.

**Recommendation:** 1 + 4. The church joins the green on its high side, and the village has no paved slab. In the town, the
paving grows in from the houses over the green and round the church; it is never one flat rectangle. The fields
can't sit between the church and the homes, because the church is on the green's rim.

**Next step:** top-down renders of the owner's seed with each of 1, 2 and 5, plus 4's village and town looks, for the owner
to pick from. Then a spec and the #861/B83 rows to change.

## 4. Owner's pick (2026-12-12)

The owner chose to **rework the centre the village already has** rather than plan a new square. This is closest to option 1,
with option 4's ground look:

- **The church goes close to the green, with some space between them.** That space becomes **a new part of the plaza that
  joins the green**, so the green and the church's forecourt read as one bigger open space where the activities happen.
- **The fire leaves the green.** At the village era the old camp fire no longer stands there, and everything that gathered
  round it moves (below).
- **The well stays** where it is on the green.
- **No slab.** The plaza is not a flat, raised paved block. It carries on the material the old squares had, laid **on the
  ground and following it**. It can take some decoration (the church square's benches, tree and lamp are the starting
  point).

### Where the fire's uses go (owner: signed off as recommended, 2026-12-12)

The village's `gather` place is the fire today (#588). Everything below uses it.

| Use | Today | Moves to |
|---|---|---|
| Evening gathering, chat, the old sitting out | Round the fire | The green, as the town already does (`TownSquare`: `Place.Land(PlaceKind.Green)`) |
| The teller's story | Round the fire | The green, near the well (the teller code already takes the green) |
| The big-pot supper (#589) | Bowls round the fire | The long table on the new plaza part, with the pot on its own small cooking stand. Plain suppers stay at home (baskets, doorstep) |
| Dances and feasts | Round the fire | The new plaza part in front of the church door (the dance ring and the long table B83 already put there) |
| Choices ("the chief at the fire") | At the fire | At the well, on the green (`ChoiceScenes` already falls back to the gathering stone) |
| Kids' games and the snow figure by the fire | By the fire | On the green |

### The village dances like a small fair (owner idea, 2026-12-12)

From the village on, the one big ring round the fire (B2.e) gives way to **a small fair**: a few **small rings** (3 to 5
dancers) and **couples** turning round each other, spread over the green and the new plaza part, with some people watching
and clapping at the edge. The camp keeps the big ring. Draft for the spec (to be signed off before any clip):

- Small ring: B2.e's ring at r 0.18 to 0.24 u with 3 to 5 dancers, each ring on its own beat offset, so the rings don't move
  in step with each other (only within a ring).
- Couple: B2.e's centre couple used on its own (hands joined, turning round each other), with a step apart and back
  every 8 beats, and now and then a twirl under the arm.
- Who: couples first (partners), kids in a small ring of their own, the old and a few others watching and clapping.
- Layout: groups spaced so none touch, filling the open ground in front of the church door first, then the green.
- 3-s read: "a village fair: people dancing in little groups and pairs".

The camp keeps its fire. The fire's clips stay approved for the camp. The village versions are restaged, not redrawn,
and each restaged beat goes through the usual clip sign-off.
