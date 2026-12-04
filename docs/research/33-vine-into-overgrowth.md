# 33. The vine folds into the forest-edge overgrowth (#685)

Research for the owner, 2026-12-04. Docs only: no code, no issues. **[unverified]** = could not be checked in a source
or in a run; **[est]** = my guess, to tune in play. The direction is already decided (decisions.md, 2026-11-14 triage:
"Vine (#685): folded into the forest-edge overgrowth, no separate vine"). This page turns it into a build plan.
The tweezers-and-pruning question for trees (#330) is research 27 (`27-forest-tending.md`); this page does not repeat it.

## Summary

- **What the playtester met.** A dark, blue-green strand of leaves that creeps along the ground from the camp on, and a
  sound nobody could place. They never plucked the vine.
- **The sound is almost surely the fly buzz, kept on by the vine.** No cue plays on vine cells. But every vine cell
  adds to `MessLevel` (`SimCore.cs:55`, `SimCore.Eco.cs:267-269`), and `MessLevel` drives the ambience's fly layer
  (`Ambience.cs:78`, `Ambience.cs:124-131`), a synthetic three-tone buzz (`CareSound.cs:106`). Worked example: glass wiped
  clean, weeds half grown, a capped vine. With the vine the flies play at about 19 % of their level; without it, 0.2 %.
  So **the vine is what keeps the buzz going after the player has cleaned**, on a box that looks green and healthy, and
  no fly is drawn anywhere. That reads as "odd", not as a sign.
- **Removing the vine is small and safe.** One list in `EcoState`, one season step, four tuning numbers, one mess term,
  one view layer, one debug block, one hint line, and tests. Old saves load with no migration (JsonUtility drops the
  unknown `vine` key). Nothing in Life reads the vine: the three Life hits are comments.
- **What stays as "the forest-edge overgrowth":** wild seedlings that birds drop into the meadow and the camp (taken
  with the spade, #730), the weeds (the weed patches and the tufts round the Keeper's tree, taken with the tweezers).
  People already pull a seedling off a tent door or a path (B53.a, built), and kids play with weeds (B53.b-d).
- **Recommendation (option A below):** delete the vine outright; make the creeping seedlings readable as "the edge
  coming in" by where they stand and how they look, not by a new mess number; overgrowth gets **no new sound of its
  own**: the land sounds a little thinner (fewer birds) and the pluck sounds good. A short pulse shows what a tool can
  take when the player picks it up (the PowerWash pattern), and the people model the act (B53.a).

## 1. Code audit: everything the vine touches

Paths are under `AquariumCiv/Assets/Game/`. Line numbers are from `dev` at eecdb57b.

### 1.1 Sim

| Where | What |
|---|---|
| `Sim/Eco/EcoState.cs:69-70` | `public List<int> vine`: the vine as site cells. Saved with the box (JsonUtility) |
| `Sim/Eco/EcoTuning.cs:111-113` | `vineCap = 30`, `vineSeedChance = 0.3`, `vineGrowChance = 0.5`, `vineDamp = 0.4` |
| `Sim/Eco/EcoModel.cs:149` | `Vines(s)` called in the season step, after the placed animals |
| `Sim/Eco/EcoModel.Overgrowth.cs:9` | Class summary names "the creeping vine" |
| `Sim/Eco/EcoModel.Overgrowth.cs:18` | `VDI`/`VDJ` direction tables: used **only** by the vine (`NeighbourAt`) |
| `Sim/Eco/EcoModel.Overgrowth.cs:114-180` | `VineOk`, `Shaded`, `VineDir`, `NeighbourAt`, `Vines` (growth from tips, a new strand in damp shade by young trees, camp on), `HasVine`, `PluckVine`, `GrowVineAt` (debug). `Shaded` and `NeighbourAt` have no other callers [checked by grep] |
| `Sim/Eco/EcoModel.Pluck.cs:14` | Doc comment: "the tweezers keep ... the creeping vine" |
| `Sim/SimCore.cs:55` | `MessLevel = grime·2/3 + min(1, overgrowth + VineLoad)·1/3`. The vine counts as weeds |
| `Sim/SimCore.Eco.cs:136` | `PullTroddenVine()` every month |
| `Sim/SimCore.Eco.cs:266-271` | `VineLoadPerCell = 0.02`, `VineLoadMax = 0.5`, `VineLoad`, `EcoVine` |
| `Sim/SimCore.Eco.cs:335-341` | `EcoPluckVine`: counts a Keeper prune. It does **not** call `RelicsOnPrune`, so the Left Sandal never came from the vine |
| `Sim/SimCore.Eco.cs:347-348` | `DebugGrowVine` |
| `Sim/SimCore.Trodden.cs:6, 16, 27-34` | Comments, and `PullTroddenVine` (#523: no vine on lots, paths, the fire ring) |

Everything that reads `MessLevel` also feels the vine: the sunlight percent (`CareConfig.cs:18`), grumpiness and the
mood (`CareConfig.cs:31-34`), the output penalty (`SimCore.cs:57`), the glass's sun dimming (`CareView.cs:959, 972`),
and the ambience (§2).

### 1.2 Life

| Where | What |
|---|---|
| `Life/LifePlanner.Work.cs:374` | Comment only: the town sweeper's afternoon is "the green and the vines". The work is `ActivityKind.Trim` at the green; it does not read `eco.vine` |
| `Life/SettlePlacePositions.cs:538` | Comment only: a relic's spot "(where the crumb fell, the vines, the lamp)". `RelicSpot` uses the relic's own x, z |
| `Life/RelicMoments.cs:32, 136` | Comments only: `RelicWhere.Spot` "the vines"; the Left Sandal "flips out of the cut vines". The sandal is found on a weed prune (`SimCore.Relics.cs:218-224`, from `SimCore.cs:417`) |

Nothing in Life depends on the vine. Only words change.

### 1.3 View, UI and audio

| Where | What |
|---|---|
| `View/MessProps.cs:26-27, 31-33, 45, 89, 183-245, 396` | `Kind.Vine`, the `vines` dictionary, `SyncVine`, `VineTrodden`, `VineMesh` (a wavy stem with paired leaves), the remove case |
| `View/Palette.cs:23-24` | `VineStem #34524A`, `VineA #3F7367`, `VineB #2F5F5E`: darker and bluer than the weeds |
| `View/CareView.cs:274, 643, 666-718` | Comments; `PluckPiece` case `Kind.Vine` → `EcoPluckVine`; `what == "vine"` lowers the burst (0.6) and pitches the pop down 15 % |
| `View/PeopleView.cs:1559` | Comment only ("the vines" round a relic) |
| `View/SimDebugPanel.cs:997-1011` | Label "vine N cells" and the **"Grow vines here"** cheat |
| `UI/GameHud.cs:277` | `TweezersHint = "Tap or drag over weeds and vines to pull them. ..."`: the only player-facing text with "vine" |
| `Audio/Core/CueLibrary.cs:121` | `Pluck` cue (`proc:pop`); the comment names the vine. Plays only when something is plucked |
| `Audio/Core/CueLibrary.cs:170` | `AmbFlies` (`proc:flies`, volume 0.18, looped) |
| `Audio/Core/Ambience.cs:65, 78, 124-131` | Birds × (1 − 0.5·mess); flies = `Flies(mess01)`: silent below 0.15, full at 0.8 |
| `View/Audio/AudioDirector.cs:344` | `mess01 = Clamp01(sim.MessLevel)`: the vine reaches the ambience here |
| `View/CareSound.cs:103-127` | `MakeFlies`: three tones at 184, 212 and 241 Hz with odd harmonics, swelling as they "pass" |

### 1.4 Tests

| Where | What |
|---|---|
| `Tests/EcoTweezersTests.cs:10-11, 143-233` | Six vine tests: not before the camp; starts in damp shade, grows in a line, capped; slower than weeds; deterministic; counts as overgrowth and plucks; survives save/load |
| `Tests/TroddenGroundTests.cs:7, 35-39, 53-64` | No vine on trodden ground; `VineLoad` matches; a vine on a lot is pulled at once |
| `View/PlayTests/TweezersPlayTests.cs:18, 135-195` | Grows a vine, asserts it is drawn, taps one cell, drags along a strand |
| `View/PlayTests/Feedback2Playthrough.cs:38, 285-329` | The same, inside the feedback-2 playthrough |
| `View/PlayTests/Feedback3Playthrough.cs:204-207, 364, 513` | Counts weed **or vine** pieces on trodden ground; logs the vine count |

`Tools/SimTests` has no vine file of its own [checked by grep]; it builds the game's test files, so the
`EcoTweezersTests` and `TroddenGroundTests` edits reach it.

### 1.5 Docs that name the vine

`design/keepers-hands.md` §3.1 (tweezers row), §5.5 (the "creeping vine" and "vines on roofs" rows), §5.7 (table);
`design/landscaping.md:74, 152`; `design/people-and-things.md:35` (row "Vines, weeds"); `design/kit-words.md:92`;
`design/game-definition.md:94` ("vines over roofs"); `design/first-session-and-check-in.md:109` ("prune a vine or
two"); `design/life-in-the-box.md:179, 257, 280` (town vines on roofs); `design/relics-and-glass-voice.md:100-103`
(the sandal "out of the vines"). `animation-specs.md` B53 is already written for the folded version.

## 2. The sound the player heard

**No sound is tied to vine cells.** The only vine-specific audio is the pluck pop pitched down 15 %
(`CareView.cs:717`), and the player never plucked one.

**The vine reaches the ears through `MessLevel`.** Each cell adds 0.02 to the weeds' share, up to 0.5, and the weeds'
share is a third of the mess. A capped vine alone adds about 0.17 to `MessLevel`, which on its own is just over the
fly threshold (0.15) and nearly silent. The trouble is the sum. Three cases, using `Ambience.Flies`:

| Box | MessLevel | Flies (0..1) |
|---|---|---|
| Glass clean, weeds 0.5, **no vine** | 0.167 | 0.002 (silent) |
| Glass clean, weeds 0.5, **vine at cap** | 0.333 | **0.19** |
| Glass clean, weeds at cap (1.0), vine at cap | 0.333 | 0.19 (the vine adds nothing: the weed share is already 1) |

So in the common middle case (the player wiped the glass, pulled a few weeds and left the vine) the vine keeps the fly
buzz on at about a fifth of its level, and thins the birds by about a tenth (× 0.83 instead of × 0.92). The vine itself never goes away by itself
and grows to its cap, so the buzz never fully stops until the vine is plucked cell by cell.

**Why it read as odd.** (1) There is nothing to look at: no fly is drawn, and the glass looks clean. (2) The box looks
alive and green, the opposite of what flies mean. (3) The synthetic buzz is three steady tones with odd harmonics: on a
phone speaker it is closer to a hum than to insects [est, by reading the synth; not heard on a device]. (4) The vine looks
tidy, a neat dark line, so nothing on screen says "this is the cause".

Confidence: high that the vine raises the fly layer (it follows from the code); medium that this is what the tester
heard, since their note is not specific and the barren wind, the sand gusts and the trickle also play on a living land.
A quick check during the build: the debug panel's audio line (`AudioDirector.cs:626`) prints the fly level; grow a vine
with the cheat, wipe the glass, and read it before and after.

## 3. What other games do

### 3.1 Teaching "this can be cleared"

| Game | How the player learns it | What leaving it does | Take for us |
|---|---|---|---|
| **Stardew Valley** | The farm opens covered in weeds, stones and logs; the first tools hit them; clearing makes room for the first crops. Weeds come back at the start of each season and spread to the tile next door if left ([wiki: Weeds](https://stardewvalleywiki.com/Weeds); [guide on the opening farm](https://stardewguide.com/?p=2580)) | Lost space, nothing more. Winter wipes them | The first meeting is a lot of it, in the way of something you want. The cause and the clearing are in the same place |
| **Animal Crossing: New Horizons** | Weeds sprout daily; you pull them by hand; they become a craft item ([Nookipedia: clump of weeds](https://nookipedia.com/wiki/Item:Clump_of_weeds_(New_Horizons))) | Up to 100 weeds cost nothing in the island rating; past that, one point per 30 ([Nookipedia: environment rating](https://nookipedia.com/wiki/Perfect_town)). Players push back: a Kotaku writer wanted to keep her flowering weeds ([Kotaku](https://kotaku.com/let-me-keep-my-damn-weeds-animal-crossing-1843885508)) | A forgiving band: some overgrowth is just nature. If it looks pretty, players read it as decoration and keep it |
| **Viva Piñata** | Weeds sprout on their own, each with its own small harm; the shovel takes them; some piñata species need certain weeds ([Viva Piñata wiki: Plant](https://vivapinata.fandom.com/wiki/Plant); [Shovel](https://vivapinata.fandom.com/wiki/Shovel)) | Mild harm, but they are also a resource | One tool for "garden things that came by themselves"; a weed is part of the ecology, not trash |
| **PowerWash Simulator** | The dirt is the level. A button pulses the remaining dirt in orange (colour set in options) ([FuturLab support](https://futurlab.freshdesk.com/support/solutions/articles/204000077179-stuck-on-99-and-can-t-finish-the-job)); a short "ding" when a part is done ([Inverse](https://www.inverse.com/gaming/powerwash-simulator-xbox-game-pass)). The devs: "Satisfying" is the word they hear most ([Kotaku](https://kotaku.com/powerwash-sim-devs-on-making-cleaning-fun-advanced-cro-1847319502)) | Nothing; you just aren't done | A **short pulse on request**, not a permanent glow. The reward is in the removal |
| **Terra Nil** | The wasteland is the starting state; each machine turns tiles green; you remove your own buildings at the end ([Wikipedia](https://en.wikipedia.org/wiki/Terra_Nil); [PC Gamer review](https://www.pcgamer.com/terra-nil-review)) | Nothing | Cleaning up reads as caring for the land when the result is more life, not a tidier floor |
| **Unpacking** | No scores, no fail states, no negative consequences ([Game Developer on the design pillars](https://www.gamedeveloper.com/design/unpacking-the-design-pillars-of-a-chill-puzzle-game)). An item in a wrong place gets a soft outline when you finish the room [unverified: from play, not a source] | Nothing; the room isn't "done" | Show the fix without blame |

Two general points from writing on affordances: a common tell for "you can use this" is a highlight or shimmer, but
players find persistent highlights break the scene, so some designs show them only when relevant
([Feed Me Design on "yellow paint"](https://feedme.design/the-role-of-visual-cues-in-game-design-beyond-the-yellow-paint);
[Game Developer: 6 elements of visual guidance](https://gamedeveloper.com/design/6-elements-of-visual-guidance)). And an
essay on cleaning games argues that clutter arranged in a pretty way motivates cleaning less
([PC Gamer, "Deleting clutter"](https://www.pcgamer.com/deleting-clutter-why-we-like-games-about-cleaning-up-messes),
quote from a search summary, [unverified] against the article body). Both fit the vine: a neat, dark, pretty line
with no tell.

### 3.2 Sound that says how the land is, without alarm

- **Adaptive ambience by state** is standard: Ghost of Tsushima's ambience follows time, weather, region and other
  game values ([GDC 2021, "Big World, Small Team"](https://www.gdcvault.com/play/1026976/contactUs)). We already do
  this (the barren wind fades as the land greens, the frogs come with the water).
- **A healthy place sounds full.** Bernie Krause's soundscape ecology: a habitat's health shows in the density and
  variety of its animal sounds, and a damaged one goes thinner and quieter
  ([NPR, Science Friday transcript](https://www.npr.org/transcripts/135634388);
  [MIT Press Reader on biophony](https://thereader.mitpress.mit.edu/?p=3539)). Nautilus notes this is still a
  hypothesis in ecology ([Nautilus](https://nautil.us/decoding-natures-soundtrack-234869)), but as a game rule it is
  exactly the cozy one: **less of a good sound, not more of a bad one.**
- **Cozy audio wants sources you can see.** Kitfox's "Designing for Coziness" asks for audio that is diegetic, so the
  player ties each sound to a thing in the world
  ([Kitfox Games, Medium](https://medium.com/kitfox-games/designing-for-coziness-d33d2519a59e); the page refused
  automated fetch, quote from a search summary [unverified]). Flies that never appear break this.
- The reward sound matters more than the warning sound: PowerWash's ding is the remembered sound, not the dirt.

## 4. What the forest-edge overgrowth should look and sound like

The rule (game-design-practices §9, keepers-hands §5.4): it never punishes and nothing dies. Leaving it is a choice
about how the land looks, not a failure.

**Look.**
- **Where:** seedlings at the forest's edge and in the camp's working ground (tent doors, the fire ring's rim, the
  paths), where the people are. B53.a already finds these cells (`View/CampLife.Camp.cs:362-386`).
- **What sets them apart from a tree you want:** a seedling that crept in is small, lighter and yellower than the wood,
  a little untidy (two or three stems leaning different ways) [est]. A seedling the Keeper planted (#727) or one deep in
  the meadow can keep today's look. If one look must cover both, the place carries it: a sprout on a path or at a door
  is obviously in the way.
- **The tell, on request only:** when the spade or the tweezers is picked up, everything that tool can take gives one
  soft sway (and a faint light rim on the leaves) for about a second, then rests [est]. No standing glow. This is the
  PowerWash pulse, toned down. The spade's hover ghost (#730) stays the per-tap confirmation.
- **The people show it first.** B53.a: a grown-up tugs a seedling off a tent door, it comes up with a root. A player who
  has watched that once knows the thing is pullable. A first-time line could point at it (see §5, step 4).
- **If left:** today's rule stands: the edge takes some meadow and the people work round it (keepers-hands §5.5).
  Kids trip on it now and then and laugh (B53.b), make crowns of weeds (B53.c). Nothing else.

**Sound.**
- **No sound of its own.** Overgrowth does not buzz, hum or rustle louder.
- **The fly layer stops listening to overgrowth on a living land.** On an ecology box the mess the ears hear is the
  glass only, or nothing at all (open question 2). Flies with no flies on screen are the thing that read odd.
- **The land's own sound is the sign, gently:** birds already thin with mess (`Ambience.cs:65`); on a living land that
  can follow the weeds and the crept-in seedlings in a small way (a tenth or so [est]), so a tended box sounds fuller.
  No one will consciously notice; that is the point.
- **The pluck is the reward:** the pop, a soft leaf rustle, and the people's small reaction (they already react as to
  a prune). A row cleared with a drag could end on one quiet "tidy" note, the way the glass gets its cheer [est].

## 5. The plan

### 5.1 Options

| | A. Delete the vine, keep the edge as it is, fix the sound (**recommended**) | B. Delete the vine, and count crept-in seedlings as overgrowth | C. Keep the vine's code, redraw it as edge brambles |
|---|---|---|---|
| **What changes** | The vine and all its code go. `MessLevel` = grime + weeds. The edge seedlings get the look and the pick-up pulse of §4. The fly layer ignores overgrowth on a living land | As A, plus seedlings on people's ground (paths, doors, fire ring) add a small share to the weeds' term, replacing `VineLoad` | The vine list stays, renamed; its cells start only next to the wood and are drawn as brambles |
| **Fits the decision** | Yes: "no separate vine" | Yes | No: it is still a separate thing with a new skin |
| **Effect on mess and mood** | A bit lower in general (the vine's up to +0.17 is gone) | About the same as today | Same as today |
| **Risk** | Low. Mostly deletion | The sim needs the settlement's path test (`IsTroddenGround`) in the mess sum each frame, or a cached count; tests for the new term | Same confusion as today |
| **Size** | Sim **S** (1-2 h), view **S** (1-2 h, plus the pulse **S-M** 2-3 h), audio **S** (1 h), tests and docs **S** (1-2 h) | A + **S-M** (2-4 h) | **M**, and leaves the issue open |

**Recommendation: A.** The vine never did work a player could see, and its one felt effect was a puzzling sound. The
forest edge already has a tool (the spade), a people use (B53.a-d) and a cost the player can see (the meadow shrinks a
little). B can come later if play shows players never use the spade on the edge; it should not come with a sound.

### 5.2 Build steps (option A)

One sim-lane ticket, then one Editor ticket (or one ticket in the Editor lane if that is cheaper to schedule).

1. **Sim (no Editor):** delete `EcoState.vine`, the four `vine*` tunings, `Vines(s)` and its call, `VineOk`, `Shaded`,
   `VineDir`, `NeighbourAt`, `VDI`/`VDJ`, `HasVine`, `PluckVine`, `GrowVineAt`; `VineLoad*`, `EcoVine`, `EcoPluckVine`,
   `DebugGrowVine`, `PullTroddenVine` and its call; `MessLevel` back to `grime·2/3 + overgrowth·1/3`. Fix the comments
   in `EcoModel.Overgrowth.cs:9`, `EcoModel.Pluck.cs:14`, `SimCore.Trodden.cs:6-28`. Check with `Tools/offline-csc.py`
   and `bash Tools/sim-tests.sh`.
2. **View:** delete `MessProps.Kind.Vine` and the vine layer (`SyncVine`, `VineMesh`, `VineTrodden`, the dictionary,
   the remove case), `Palette.Vine*`, the `Kind.Vine` case and the `"vine"` pitch and burst in `CareView`. Hint:
   `TweezersHint = "Tap or drag over weeds to pull them. " + ViewTail` (and `kit-words.md:92`).
3. **Audio:** on a living land the fly layer follows the glass only (or goes; open question 2). Concretely: add
   `grime01` to `AmbienceInput` and use it for `Flies` when `eco` is on, or set `flies = 0` when `eco` is on. Birds may
   keep following `mess01`. Update `CueLibrary.cs:121`'s comment.
4. **The tell (Editor, separate if it grows):** the pick-up pulse on what the spade and the tweezers can take; the
   crept-in seedling look (§4). First-time line when the tweezers or spade is first picked up and nothing pluckable is
   on screen: none; when there is, the existing hint covers it. Optional: the first time B53.a plays with the Keeper
   watching, nothing extra; the act itself teaches.
5. **Debug panel:** remove "Grow vines here" and the vine count from the label; keep "Creep forest edge" and "Weeds round
   tree". The panel line becomes `tree weeds N/3 · edge seedlings N · plucks N` (the seedling count is
   `State.eco.cSeedlings`). Add **"Sprout at the camp"** (a seedling on a tent door or path, what B53.a looks for) if
   the B53.a cheat does not already place one (it plays the pull; check whether it needs a seedling first).
6. **Docs:** see the checklist.

## 6. Removal and migration checklist

**Save**
- [ ] `EcoState.vine` removed. JsonUtility ignores unknown keys, so an old save's `"vine": [...]` is dropped on load:
      no version bump, no migration code. The old vine simply is not there next visit.
- [ ] The cached test boxes and any saved fixtures: no `"vine"` key found in `.json`/`.txt`/`.bytes` under the repo
      [checked by grep]. If the PlayMode cached boxes are built at run time, nothing to do.
- [ ] `MessLevel` drops by up to 0.17 on boxes that had a vine: the sunlight percent, the mood and the output penalty
      shift a little on the first load. Harmless; note it in the PR.

**Tests**
- [ ] `EcoTweezersTests`: delete the six vine tests (`:143-233`); fix the class summary (`:10-11`).
- [ ] `TroddenGroundTests`: delete the vine block (`:35-39`) and `AVineOnALotIsPulledAtOnceAndNeverCounts` (`:53-64`);
      fix the summary (`:7`).
- [ ] `TweezersPlayTests.Tweezers_PluckWeedsTreeWeedsVineAndSaplings_TheClothDoesNot` (`:135-195`): drop the vine
      steps, rename.
- [ ] `Feedback2Playthrough` (`:285-329`): drop the vine step; keep weeds, the tree tuft and the "tweezers leave the
      sapling" check.
- [ ] `Feedback3Playthrough` (`:204-207, 364, 513`): weeds only.
- [ ] `AudioCueTests`: add a test that on a living land the flies stay silent with weeds and no grime (and, if kept,
      still rise with grime).
- [ ] New sim test: `MessLevel` with ecology on equals `grime·2/3 + overgrowth·1/3`.
- [ ] Run tier: `bash Tools/sim-tests.sh`, then `python -I Tools/tests-for-change.py` for the view and audio part.

**Cheats and debug panel**
- [ ] Remove "Grow vines here" and the vine count (`SimDebugPanel.cs:997-1011`).
- [ ] Keep "Creep forest edge", "Weeds round tree", "Give tweezers"; add the spade's "Give spade" if missing.
- [ ] Check the B53.a cheat "Pull a weed in the camp" can find a seedling on a fresh box; if not, it places one.

**People-and-things and other docs**
- [ ] `people-and-things.md:35`: rename the row "Weeds, the forest's edge (the vine folded in, #685)"; drop "Vines".
- [ ] `keepers-hands.md` §3.1: the tweezers take weeds (the tree's and the patches), the spade the edge seedlings;
      §5.5: delete the "creeping vine" row; "vines on roofs" (village, never built) becomes "moss and weeds on roofs"
      or is deleted (open question 3); §5.7 table: drop "the vine".
- [ ] `landscaping.md:74, 152`: "the tweezers keep the weeds".
- [ ] `kit-words.md:92`, `first-session-and-check-in.md:109` ("pull a few weeds"), `game-definition.md:94`.
- [ ] `life-in-the-box.md:179, 257, 280` and `LifePlanner.Work.cs:374` comment: the town sweeper "trims the hedges and
      weeds the green".
- [ ] `relics-and-glass-voice.md:100-103` and the comments in `RelicMoments.cs:32, 136`, `SettlePlacePositions.cs:538`,
      `PeopleView.cs:1559`: "out of the pulled weeds". No code change: the sandal already comes from a weed prune.
- [ ] `decisions.md`: one line when the owner signs off the sound call (open question 2).
- [ ] Close #685 on merge; mention #314 as replaced.

## 7. Open questions for the owner

1. **Option A or B?** A deletes the vine and leaves the edge's cost visual only. B also counts seedlings on paths and
   doors as mess. Recommended: A.
2. **The flies on a living land.** (a) They follow the glass only; (b) they go on living-land boxes (the slice's plain
   boxes keep them); (c) they stay as today minus the vine. Recommended: (b). A living land already says "tend me"
   with bare patches, thirst signs and the birds; a fly sound with no flies is the odd one out.
3. **"Vines on roofs" in the village and town** (keepers-hands §5.5, never built): drop it, or make it moss and weeds on
   roofs that the town's sweepers clear themselves (care moves up)? Recommended: drop it now; revisit with research 24's
   aged roofs.
4. **The pick-up pulse.** Is a one-second sway on what a tool can take acceptable, or should the tools stay with no
   tell at all? Recommended: the pulse, once per pick-up.
5. **Crept-in seedlings look different from planted or meadow ones?** A different look teaches "this crept in" but adds
   a rule to the art. Recommended: only by place first (doors, paths, fire ring); a different look only if testers
   still miss them.
