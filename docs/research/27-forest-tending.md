# 27. What the tweezers tend in a forest (#330)

Research for the owner, 2026-12-04. Docs only: no code, no issues. **[unverified]** = could not be checked in a source
(mostly how a game plays, from memory); **[est]** = my guess, to tune in play.

## Summary

- **Half of #330 is already settled.** You asked "why would the curator want to remove trees?". Three later decisions
  answered the sapling half: the tweezers stopped plucking seedlings (#724, 2026-11-14); a separate tool, **the Spade**,
  pulls seedlings, young trees, bushes and grown trees, never the Keeper's tree (2026-11-15). That makes removal a
  landscaping choice, not a chore. And **the people pull seedlings at their doors, the fire and the paths** (Q8,
  B53.a). The code matches: the tweezers take only weeds, the tree's tufts and the vine. Option B ("pluck only on paths
  and yards") was never built. The Spade and the people's weeding replaced it.
- **What is still open is the bonsai half.** "B now, then C1" was decided on 2026-11-10. C1 (1-3 shoots on the
  Keeper's tree that the tweezers trim) was never built and has no build issue. C2 (forest trees) waits on C1.
- **There is a real gap for C1 to fill.** Once the Keeper's tree is grown, the weeds at its foot stop growing
  (`EcoModel.cs:705-706`). From then on the tweezers have nothing to do with the tree you care for most.
- **Two findings change the C1 spec.**
  1. **Scale.** The grown Keeper's tree is about 0.7 u tall. The ground is at y = 1 and the glass top at 2.95
     (`Land.cs:16`), so the lid is about 2.7 tree-heights above the crown. The panes are only close if the tree was
     planted near one. A shoot can't really reach the lid, and usually not the glass either. It has to read as a shoot
     that **breaks the crown's round shape**, reaching up and toward the light. The leaf print on the pane only works
     when the tree stands near a pane.
  2. **Real bonsai give the snip a reward, not only a fix.** Pinching a shoot's tip makes the buds behind it break, so
     the crown gets denser and rounder. A snip can make the tree look better than it did before. It doesn't only take
     away a fault.
- **Recommendation: build C1, reshaped (option B below), about 12-16 h [est].** Shoots come in a spring flush, 1-3 a
  year, and stick out of the crown toward the brightest pane. A snip gives a small pop, and over the next season the
  crown fills out on that side. If you leave the shoots: the crown grows lopsided toward the light, and a long shoot
  shades the tree's own ring. There's a leaf print only when the tree stands within reach of a pane. The kids take the
  cut shoot (the people-use rule). Leave the forest to the people (option D later), and keep C2 off.

## 1. What #330 asked, and what has answered it since

| Question in #330 (2026-11-04) | Answered by | Where |
|---|---|---|
| Keep, limit or drop the tweezers' sapling pluck | **Dropped from the tweezers**: "One landscaping tool plucks trees and bushes; the tweezers stop plucking seedlings" | decisions.md 2026-11-14 (#724) |
| B: pluck only on paths and yards | Not built. The people do it now: "people weed only doors, fire and paths" (Q8). Seedlings elsewhere are for the Spade, if the player wants them gone | decisions.md 2026-11-15 (Q8); `SimCore.CampFolk.cs:12` |
| Can a tool take grown trees? | **Yes, the Spade**, never the Keeper's tree | decisions.md 2026-11-15 ("the Spade pulls grown trees too") |
| Bonsai pruning on the Keeper's tree (C1) | Decided "then C1" (2026-11-10). **Not built, no issue filed** | decisions.md 2026-11-10; #330 comment 2026-11-11 |
| Shoots on forest trees (C2) | "Decided after playing C1" | same |
| Is "leaf print, lopsided crown, a little shade" enough for "if you don't prune"? | **Never answered**: the 2026-11-10 verdict only names B and C1 | keepers-hands §5.7, last paragraph |

So what's left for you is: **the shape of C1**, what neglect looks like, and what happens to the forest later.

## 2. What exists today (from the code, dev `eecdb57b`)

| Where | What it does |
|---|---|
| `Sim/Eco/EcoModel.Overgrowth.cs:30` | `InForestHeart(c)`: a cell with `heartTrees` (3) grown trees among its 8 neighbours |
| `Sim/Eco/EcoModel.Overgrowth.cs:33-48` | `CanPluckSapling` / `PluckSapling`: a wild Seedling or Young cell, never the Keeper's tree, never in a heart; the ground left is grass if damp, else bare. **Now only called by the Spade and the people**, not the tweezers |
| `Sim/Eco/EcoTuning.cs:115` | `heartTrees = 3` (#311). It still keeps the Spade off young trees inside a wood (landscaping §9, "calls made") |
| `Sim/Eco/EcoModel.Pluck.cs:25-35` | `PluckKindAt`: the Spade takes Sapling (via `CanPluckSapling`), Bush, and Tree when `landscapePluckGrown`; never `st.treeCell` |
| `Sim/Eco/EcoTuning.cs:170` | `landscapePluckGrown = true`: the grown-tree pluck is **on**. The comments at `EcoModel.Pluck.cs:13,21` and `SimCore.Eco.cs:288` still say "OFF: the user has not said" (stale) |
| `Sim/SimCore.CampFolk.cs:12-17` | `EcoPeopleWeed` (B53.a): a grown-up pulls a wild **seedling** (not a young tree) at a door, the fire or a path. Not a Keeper action |
| `Sim/Eco/EcoModel.Overgrowth.cs:95-111` | The tree's weed tufts (`TreeWeedSlots` 3), `PluckTreeWeed`, the debug `GrowTreeWeeds` |
| `Sim/Eco/EcoModel.cs:705-706` | `bool grown = st.treeStage >= 4; if (s <= 1 && meadow >= ... && !grown)`: **weeds stop once the tree is grown**. After that the tweezers have no job on the tree |
| `Sim/Eco/EcoModel.cs:75` | `Light`: grime and droplets on the glass slow the tree's growth (§4's light need, as a number; there's no lean in the view) |
| `View/CareView.cs:669-723` | The tweezers: `PluckAt` → `props.PickUnder` → `PluckPiece` with `MessProps.Kind` Weed / TreeWeed / Vine; `Plucked` plays the pop, the burst and the people's `KeeperGesture.Prune` reaction |
| `View/MessProps.cs:27, 156-159` | `enum Kind { Weed, TreeWeed, Vine }`; the tree tufts are drawn as pick pieces in a ring (`SyncTreeWeeds`). **A shoot can be a fourth `Kind` on the same path** |
| `View/KeeperTreeKit.cs:43-57` | `Build(mb, g, stage, need, ...)`: pad, ring, then `Seed` / `Sprout` / `Grown`, then `Needs` (1 thirst, 3 weeds) |
| `View/KeeperTreeKit.cs:135-183` | `Grown`: trunk with a **fixed** lean `(0.012, 0, 0.006) × k`, two branch stubs from stage 3, a crown of 5-8 icospheres (`cr` 0.15 at stage 4), `mb.sway = 1` on the leaves, blossoms/buds. No per-tree growth state. A shoot is a thin prism plus a small leaf ico from the crown's edge, in the same `sway` |
| `View/GlassMask.cs:133` | `Smudge(uv, radius, strength)`: dirties a disc on one pane (#147, "something hit the pane"). The leaf print can reuse it, and the cloth wipes it like any grime |
| `View/BoxView.Eco.cs:206, 233` | Forest trees: `Pieces.Tree` baked per cell into one mesh. Nothing per tree to pick (why C2 is expensive) |
| `View/Land.cs:16` | `G = 1`, `GlassTop = 2.95`: about 1.95 u of air above the ground; the Keeper's tree is about 0.7 u at stage 4 |

Also relevant: the Keeper's tree already carries a lot. There are summer fruit on the crown (#722 1.1), couples' marks on
the trunk, charms, and the offering basket at its foot (people-and-things.md rows 32, 59-61, 71). Shoots must not hide
or fight with any of these.

**Doc debt (not mine to fix here):** keepers-hands §3.1 (the tweezers row) and §5.5 ("the forest's edge" row) still
say the tweezers pluck saplings; §5.7 is still headed "Open"; landscaping §8.3/§9 still list the grown-tree pluck as
open.

## 3. What real keepers do

### 3.1 Bonsai

- **Growth goes to the top and the outside.** That is apical dominance: trees push height and width so they aren't
  shaded out. Bonsai growers prune the top and outer shoots harder than the weak lower ones to keep a triangular
  shape. Each pruned shoot tends to come back as two or more smaller ones (bonsai4me; Fire Escape Bonsai).
- **Pinching redirects the tree's vigour.** Taking a tip off releases the buds behind it, so the crown fills in rather
  than stretching (Bonsai Mirai, "pinching vs pruning").
- **There's a season for it.** Pinching happens mostly in spring and early summer, when the new shoots run. On
  deciduous trees the strong top shoots may open only 1-2 leaves before they are pinched; the lower ones get 5-6
  (bonsai4me, "Developing deciduous branch structures"; RHS on pine candles).
- **A shoot left alone does no harm.** It just makes the tree leggy and lopsided. Growers sometimes let one run on
  purpose (a "sacrifice branch") to thicken the trunk (bonsai4me).

What transfers: **a spring flush** of shoots; **the top and the bright side reach first**; **a snip makes the crown
fuller later** (a reward, not only a fix); **an unpruned shoot is harmless**, it only changes the shape.

### 3.2 Terrariums and bottle gardens

- **Leaves that touch the glass are trimmed.** They hold condensation and get mould and rot (MSU Extension,
  "closed-system terrarium"; Terrarium Tribe; Gardenista).
- **Trimming happens at the airing.** Lift the lid every two to three weeks, and trim then if needed (Espace pour la
  vie). Keepers feed sparingly so the plants don't need frequent pruning (Missouri Extension).
- **Plants lean toward the window.** The fix is to turn the jar gradually, or tip it, a little at a time. Direct sun
  through the glass overheats the jar and scorches leaves (Oklahoma State Extension; RHS bottle gardens; Clemson HGIC).
- **The famous sealed bottle was never pruned.** David Latimer's spiderwort (sealed 1960, watered once in 1972) "has
  simply grown to the limits of the bottle" and still lives (Snopes; My Modern Met; Wikipedia "Bottle garden").

What transfers: **the glass is where the leaf goes wrong**, so a print on the pane is honest. **Pruning is a small
ritual at the visit**, not a daily job. **A plant leans toward the light** (§4 already says the tree leans toward the
glass). And the strongest real example says that **an untended plant fills its glass and lives**. That fits "nothing
dies back".

## 4. Games: tending without guilt

| Game | What tending looks like | How "needs care" shows | What to take |
|---|---|---|---|
| **Stardew Valley** | Water crops each day | An unwatered crop **doesn't grow that day and doesn't die**; weeds spread on day 1 of a season (Stardew wiki) | Neglect = a pause, not a loss. Our tree's shoots already fit: absence pauses them |
| **Viridi** | Real-time succulents, water and care; "check in ... as a meditative moment every night" (Steam) | Plants **can die** from over- or under-watering (Steam). One review says a stray click can delete a shoot (Mental Floss) | The counter-example: calm framing, but loss is possible. We don't do that. Note the stray click: picking must be precise |
| **Bonsai Simulator** (itch.io, PROCJAM 2024) | Prune and wire a tree over years | A player "got frustrated when I pruned a branch that I wanted to keep"; the dev agreed it needs "an indicator for what will be pruned" (devlog) | **Show what the snip will take before it takes it** (the Spade already has a hover ghost) |
| **PowerWash Simulator** | Clean a dirty object | The dirt is the progress bar; the designers aimed for "instant visual gratification" and the "anticipation and payoff" of a part finishing (Kotaku, Game Rant). Reviews note tedium later (GameSpot, TechRaptor) | A snip must change the picture at once, and there must be **few** shoots: the fun is in finishing a small set |
| **Animal Crossing: New Horizons** | Weeds, bugs | After weeks away the island is overgrown; no lasting penalty, just cleaning (Sportskeeda, GamesRadar). Players also wrote "let me keep my damn weeds" (Kotaku) and called Nintendo's hiatus email a guilt trip (TheGamer) | Overgrowth after a long absence reads as guilt. **Cap the shoots and pause them while away** (as grime caps at 48 h) |
| **Neko Atsume** | Put food and toys out | The worst that happens: the bowls empty and fewer cats visit (TV Tropes); "doesn't use ... the heavy lever of guilt" (Daily Dot) | The bar we already meet: nothing breaks while you're gone |
| **Grow: Song of the Evertree** | Weed and restore worlds | Rubble comes back and you clean again; "completely free to tackle things at your own pace" (TheGamer) | Fine as a toy, as long as the regrowth is slow |
| **Townscaper / Unpacking** | Place and arrange | No goals, scores or fail states (Bloomberg/PC Gamer; Game Developer on Brier's GDC talk) | The tree's shape is the player's taste. There is no right shape and no score for neatness |
| **Terra Nil** | Restore a dead land, then remove your own machines | The land's health is the picture (Game Rant, GamesRadar) | Removing your own traces is fine. Removing nature reads badly, which is why the Spade must stay a choice |
| Garden Paws | — | I couldn't find a source in this run [unverified] | not used |

**Rules this gives (for every option below):**
1. **Few, seasonal, capped.** 1-3 shoots, in spring. Absence pauses them.
2. **Visible at once.** A snip pops the shoot off, and the crown's outline changes the same moment.
3. **A reward after.** A snipped side fills out over the next season (the bonsai back-budding), so there's a payoff.
4. **Neglect only changes shape.** The tree leans toward the light and its shape gets wild. No number, no warning, no
   wilting.
5. **Show the target before the cut.** A shoot tip highlights under the tweezers before the lift (Bonsai Simulator's
   lesson).
6. **No right shape.** A lopsided tree is allowed. Players who like it wild can keep it that way.

## 5. Options

The baseline for all of them: the Spade, the people's weeding and the tweezers' weeds and vine stay as they are.
Hours are [est] for one worker, with tests, not counting the Editor verification pass.

| | **A. C1 as written in §5.7** | **B. C1 reshaped (recommended)** | **C. B + one old wild tree at a time** | **D. The people tend the forest** |
|---|---|---|---|---|
| **What it is** | 1-3 reach shoots on the Keeper's tree; if left: a leaf print on the pane, a lopsided crown, a long limb shading a yard | 1-3 shoots in a **spring flush**, pointing up and toward the brightest pane (the light need). A snip pops one; **the crown fills out on that side next season**. If left: the crown leans to the light and its shape gets wild; a long shoot shades the tree's ring (not a yard); a **leaf print only if a pane is within reach** (about 0.4 u [est]). A kid picks up the cut shoot (wand, tucked behind an ear, or added to the charms) | B, then the oldest wild tree near the camp (or the swing/climbing tree) grows **one** reaching limb a year; the tweezers trim it; if left, it becomes a long low limb that a kid uses (a perch). One tree at a time, never the whole wood | No Keeper tool on forest trees. In the village era a grown-up **coppices or trims** a wild tree near the houses, and the kids drag the cut branches to the woodpile (care moves up, game-definition §5 rule 5) |
| **Reads as** | Bonsai, but the shoots reach for a glass that is usually far away | Shaping the tree you planted, once a year, and seeing it look better for it | The Keeper's touch spreads a little into the wood | The people learning your care |
| **Pros** | Already specced and costed; the user chose it | Fits the scale. Gives the snip a payoff. Uses the seasons and the light need. A people use comes with it. Leaves no "if you don't" that reads as harm | Answers "maybe old forest trees" without the dense-wood pick problem. Gives the shaped limb a life use | Cheap and charming. No new tool load. Matches the user's §8.3 idea (they fell, the Keeper replants) |
| **Cons** | The leaf print and "shades a yard" rarely happen (the tree is small and seldom near a pane or a yard). "Reaching for the lid" can't be shown at this scale | The print is conditional, so some players never see it. One more state on the busiest object in the box (fruit, charms, marks) | Needs an overlay piece on one baked tree; the Spade can pull that tree (its limb goes with it). C2's dense-wood problem stays out, but the scope creeps | Not a Keeper act, so it doesn't answer "what do the tweezers tend". Needs a new spec and clip sign-off |
| **Sim** | M 4-6 h (from §5.7) | M 4-6 h: `treeShoots` (0-3) and per-shoot length and side, grown in spring on the tree's own hash dice (not a sim stream), capped, paused in absence; `SnipShoot(i)`; a `fill` value per side that rises after a snip and fades over a year; a `lean` from uncut length; save fields | S-M +3-4 h: one tracked tree cell and its limb length; re-pick when the Spade takes it | S 1-2 h (a "trimmed" mark per cell, or none: view only) |
| **View** | M 4-6 h | M 5-7 h: shoot meshes in `KeeperTreeKit.Grown` (prism + small leaf ico, `sway`), crown offset by `lean` and `fill`; `MessProps.Kind.TreeShoot` pick pieces at the tips (the `TreeWeed` path); a hover highlight; the print via `GlassMask.Smudge` on the nearest pane when in reach; the pop and a falling leaf | M +4-6 h: a limb piece drawn over one `BoxView.TreeSpots` tree; pick; the kid perch | M 4-6 h: the trim beat and the branch drag (AnimBench first) |
| **People use** | not in the spec (the rule needs one) | Spec + AnimBench clip, user sign-off: the kid and the cut shoot; grown-ups look up at the snip (`KeeperGesture.Prune` exists) | + the perch on the long limb | The whole option is a people use |
| **Tests** | M | M: growth in spring only, cap, absence pause, snip, fill, lean, save round trip, seed determinism; PlayMode: pick a shoot by touch with the tweezers, print + cloth; smoke | + the one-tree rule, the Spade taking the tree | S + clip sign-off |
| **Debug panel** | as §5.7 | "Tree: spring shoots now", "Tree: shoots to full", "Tree: leaf print now", "Tree: snip all", "Tree: a kid takes the shoot" | + "Old tree: grow a limb" | "People: trim a tree now" |
| **Size** | about 10-14 h | **about 12-16 h** | B + 8-10 h | about 6-9 h + sign-off |
| **Risk** | The consequences are mostly invisible | Low: one tree, one place, a few shoots a year | Moderate: picking a limb in a baked wood on a phone | Low |

**Recommendation: B now, D later in the village work, C only if B is fun in play, and no C2.**
- **B** is what was already decided, fitted to what the box really looks like. The shoots come in spring, are few, and
  make the tree better once snipped. Neglect only shows as a wild, leaning shape, which a player may even like.
- **D** answers "what about the forest" without giving the Keeper another chore: the people take over the trimming,
  as with the seedlings at their doors.
- **C** is the cheap way to "maybe old forest trees" if you want the Keeper's hand there after playing B. Don't build
  full C2 (shoots on every forest tree). In a baked wood the shoots are small and many, and that would be a chore
  (game-design-practices §9), which is the risk §5.7 already named.
- **Option A** is the same build as B without the reshaping. Its print and yard shade will hardly ever show at this
  scale, so B is the better version of what you picked.

## 6. Open questions for the owner

1. **Close the sapling half of #330?** The Spade, Q8 and #730 settled it; I'd close #330 and file one build issue for
   C1 (B above).
2. **C1's neglect look:** is a leaning, wilder crown plus shade on the tree's own ring enough? Keep the leaf print
   only when the tree stands near a pane, or drop the print?
3. **The reward:** should a snipped side fill out the next season (the bonsai effect)? Or should the snip only
   restore the round shape?
4. **The season:** shoots only in spring (one visit in four sees them), or a few at any time of year?
5. **The cut shoot:** what does the kid do with it: a wand, behind an ear, tied with the charms, or into the fire's
   kindling? (Spec and clip to sign off, per the people-use rule.)
6. **The forest:** D (the people trim it in the village era), C (one old tree at a time for the Keeper), both, or
   neither?
7. **The Spade on grown trees** is on in the code (`EcoTuning.cs:170`), and some comments still say it's off. Confirm
   it stays on, so the comments and landscaping §8-9 can be brought up to date.

## Sources

Bonsai
- bonsai4me, Developing deciduous bonsai branch structures, part 1: https://bonsai4me.com/developing-deciduous-bonsai-branch-structures-part-1/
- bonsai4me (pinching and pruning articles): https://bonsai4me.com/?p=2422
- Bonsai Mirai, Pinching vs pruning: https://bonsaimirai.com/blog/pinching-vs-pruning
- Fire Escape Bonsai, Vigor and apical dominance: https://fireescapebonsai.substack.com/p/vigor-apical-dominance
- RHS, Bonsai: https://www.rhs.org.uk/plants/types/trees/bonsai

Terrariums and bottle gardens
- MSU Extension, How to design a closed-system terrarium: https://extension.msstate.edu/publications/how-design-closed-system-terrarium
- Terrarium Tribe, Terrarium care: https://terrariumtribe.com/terrarium-care-tips/
- Gardenista, Terrariums gone bad: https://gardenista.com/posts/terrariums-go-bad-6-tips-troubleshooting-mold-yecch
- Espace pour la vie, Terrarium maintenance: https://espacepourlavie.ca/en/terrarium-maintenance
- Missouri Extension, Terrariums (G6520): https://extension.missouri.edu/p/G6520
- Oklahoma State Extension, Terrariums: https://extension.okstate.edu/fact-sheets/terrariums.html
- RHS, Bottle gardens and terrariums: https://www.rhs.org.uk/plants/types/houseplants/bottle-gardens-and-terrariums
- Clemson HGIC, Indoor plants: terrariums: https://hgic.clemson.edu/factsheet/indoor-plants-terrariums/
- Snopes, Self-sustaining bottle garden since 1960: https://www.snopes.com/fact-check/self-sustaining-bottle-garden-1960/
- My Modern Met, David Latimer's sealed bottle garden: https://mymodernmet.com/david-latimer-sealed-bottle-garden
- Wikipedia, Bottle garden: https://en.wikipedia.org/wiki/Bottle_garden

Games
- Stardew Valley wiki, Crops: https://stardewvalleywiki.com/Crops ; Weeds: https://stardewvalleywiki.com/Weed
- Viridi on Steam: https://store.steampowered.com/app/375950/Viridi/
- Mental Floss on Viridi: https://www.mentalfloss.com/fun/video-games/there-video-game-where-you-just-take-care-succulents
- Bonsai Simulator, PROCJAM 2024 postmortem: https://tsai-ian.itch.io/bonsai-simulator/devlog/830612/procjam-2024-postmortem
- Kotaku, PowerWash Sim devs on making cleaning fun: https://kotaku.com/powerwash-sim-devs-on-making-cleaning-fun-advanced-cro-1847319502
- Game Rant, PowerWash Simulator game design: https://gamerant.com/powerwash-simulator-game-design-new-content/
- GameSpot, PowerWash Simulator review: https://gamespot.com/reviews/powerwash-simulator-review-filthy-rich/1900-6417923/
- TechRaptor, PowerWash Simulator review: https://techraptor.net/gaming/reviews/powerwash-simulator-review
- Sportskeeda, Not playing ACNH for a month: https://sportskeeda.com/esports/what-happens-play-animal-crossing-new-horizons-month
- GamesRadar, Back to ACNH after a month: https://www.gamesradar.com/i-didnt-play-animal-crossing-for-a-month-and-i-came-back-to-an-island-infested-with-gross-bugs
- Kotaku, Let me keep my damn weeds: https://kotaku.com/let-me-keep-my-damn-weeds-animal-crossing-1843885508
- TheGamer, Nintendo's ACNH hiatus guilt-trip email: https://www.thegamer.com/nintendo-animal-crossing-new-horizons-hiatus-guilt-trip-email/
- TV Tropes, Neko Atsume: https://www.tvtropes.org/pmwiki/pmwiki.php/VideoGame/NekoAtsume
- Daily Dot on Neko Atsume: https://dailydot.com/?p=150551
- TheGamer, Grow: Song of the Evertree review: https://www.thegamer.com/grow-song-of-the-evertree-review/
- PC Gamer, Townscaper's radically casual design: https://pcgamer.com/townscapers-developer-on-how-its-radically-casual-design-is-inspiring-a-new-wave-of-low-stress-builders-to-adapt-the-blueprint
- Bloomberg, The video game where you build an empty town: https://www.bloomberg.com/news/articles/2020-07-24/the-video-game-where-you-build-an-empty-town
- Game Developer, Unpacking's design pillars: https://www.gamedeveloper.com/design/unpacking-the-design-pillars-of-a-chill-puzzle-game
- Game Rant, Terra Nil interview: https://gamerant.com/terra-nil-interview-free-lives-devolver-digital-nature-beauty-audience-engagement/
