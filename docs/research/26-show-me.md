# 26. Show me: make the fly-to worth the tap (#688)

Research for the owner, 2026-12-04. Docs only: no code, no Unity, no issues. **[unverified]** = I could not check it in a
source (mostly how a game behaves, from memory or one forum post); **[est]** = my guess, to tune on a phone.

## Summary

- **The tester's "weak" fits the code.** Show me flies to one place and then plays a 4-second pose somewhere that may not be
  that place. The camera aim (`ShowMeCore.Target`) and the spot where the people play the echo (`LifePlanner.EchoSpot`) are
  worked out separately, and the camera never re-aims once the echo starts. A wedding flies to where the lead is standing;
  the couple then walks to the bench, which may be out of a close frame. A trait story with a building flies to the
  building; if the maker is more than ~2 s away, they point where they stand, off screen.
- **Often nothing plays at all.** Deaths, weather, era and milestone stories, job changes, coming of age, anything older
  than 5 years, and stories whose lead is dead get no echo. The camera lands and holds for 2.5 s on a place, and the people
  there go on with their day. When a story has no place on record, it lands on *another* story's spot from the same year,
  or on the fire.
- **When it does play, it's small.** Most echoes are one gesture for 4 s: point, chat, hold up. The "thing next to its
  maker" from the spec (the five-wheeled barrow, the turnip) is set in the data but never drawn.
- **The framing goes by fixed rules, not by the cast.** A person story goes to the closest zoom the player can reach.
  The point sits at 60 % of screen height, set for a card that by now has slid off. The held-moment lean (#783) frames the
  cast by doll size and keeps re-aiming, but Show me doesn't use it.
- **What other games do:** a "jump to" that lands on the *current* position of the subject and shows a short built-for-it
  payoff works (Civ VI's wonder built on the map, Animal Crossing villagers who come to you). A jump to a stale spot is the
  standard complaint (Klei, Kingdoms and Castles, Dwarf Fortress bug reports).
- **Recommendation:** Option A now (land where the echo plays, frame the cast, never land on nothing), then Option B for
  the most common story kinds (the trace of the story, with the person using it). Option C (a re-staged moment) only if the
  owner says "what it shows" was the weak part and wants it watched like a held moment.

## 1. What happens today

### 1.1 Step by step

| Step | What happens | Where |
|---|---|---|
| The button | "Show me" is a secondary button in the card's row (Back, Next, Show me, primary). Hidden on "Also..." pages and on an answered dilemma | `View/Cards/CardStackView.cs:597`, `:796-798` |
| On an open dilemma | Show me hands the dilemma to the choice scene (#224) instead | `CardStackView.cs:653-661` |
| The tap | `model.ShowMe()` → `ShowMeDirector.Show(card)`. The sheet slides off and a bar with the headline and footer comes up in the tools lane at the bottom. If there is no point: the card stays, toast "That happened somewhere the camera can't go." | `CardStackView.cs:664-680`, `:356` |
| The target | A priority list (below, 1.2) | `View/ShowMe/Core/ShowMeCore.cs:97-159` |
| A person's position | If the target is a person, the director reads the doll's position **once**, at the start. The flight doesn't track the doll | `View/ShowMe/ShowMeDirector.cs:169-171` |
| The move | One eased straight-line move of the pivot and zoom (smootherstep). Yaw kept; pitch raised to at least 52°; 0.5-1.2 s by distance (`0.5 + 0.15 × distance`). Sound cue `ShowMe` | `ShowMeDirector.cs:172-181`; `ShowMeCore.cs:24-25, 46`; `View/BoxCamera.cs:439-453`; `View/BoxCameraMath.cs:75` |
| The zoom | Core zoom mapped to the camera: person 0.45 → the player's zoom floor (`CameraReach.MinZoom` 0.2); place 0.6 → ~0.26; year 0.8 → ~0.52; box 1 → 1 | `ShowMeDirector.cs:189-193`; `ShowMeCore.cs:27` |
| The framing | The point is put at 60 % of screen height ("the card covers the bottom ~40 %"), but by this point the sheet has slid off and only a slim bar is left | `ShowMeCore.cs:28-30`; `ShowMeDirector.cs:197-216`; `CardStackView.cs:19` |
| A death | A flower is spawned by the target (a stem and a ball), with a sound | `ShowMeDirector.cs:182, 218-237` |
| Landing | 0.25 s, then `StageEcho` | `ShowMeDirector.cs:318-325, 344-356`; `ShowMeCore.cs:32` |
| The echo | 4 s (3-5; a callback 5). The lead (and the other one) leave their day; up to 2-3 people nearby join; the line goes on the top caption with the speaker's ring | `Life/LifePlanner.Echo.cs:20-71`; `Life/EchoScenes.cs:100` |
| Where it plays | The echo's own spot (bench, home, fire, seat, building, relic, prop). **The lead must be able to walk there in half a beat (~2 s) or it plays where the lead stands.** Nobody re-aims the camera | `LifePlanner.Echo.cs:36-41, 117-141`; `Life/LifePlanner.Glass.cs:398-420` |
| No echo | A death's line from the one left behind if there is one, then a 2.5 s hold on the place | `ShowMeDirector.cs:349-355`, `:46` |
| After | 0.8 s hold, then `Settled`: the card sheet slides back up. The camera stays on the place until the stack closes, then eases back to the player's view in 0.9 s | `ShowMeDirector.cs:46, 55, 132-150, 334-337`; `CardStackView.cs:229` |
| A touch | A touch on the box (not the UI) takes the camera: the flight stops and it stays where the player puts it | `ShowMeDirector.cs:312-315` |

Total with an echo: ~1.2 + 0.25 + 4 + 0.8 ≈ **6 s**, then the card is back. Without one: **~3.5 s** looking at a place.

### 1.2 Where it lands (`ShowMeCore.Target`)

In order: a death → the remembering stone (else where it happened, else the year's spot). Weather, era, milestone → the
stored spot at year zoom, else the whole box. A relic → the relic. **The entry's building**, if it stands (this wins over
the person, so a person's story that names a building lands on the building). A Keeper's gift with no building → the
shaping. **The lead**, wherever their doll is (birth: the parent; apprenticeship: the master). Then the stored spot, where
a gone building stood, the stone, and last **the year's spot**: the stored spot of the *most salient other story that
year*, else the fire (`ShowMeCore.cs:262-298`). That last fallback lands on something unrelated to the card.

`Plan(card)` also swaps in the card's building when the lead's target isn't a building, person, relic or the stone
(`ShowMeCore.cs:51-66`).

### 1.3 What plays (`EchoScenes.For`)

| Story | Echo | Notes |
|---|---|---|
| Wedding | The couple sit together at the bench (the well, else the gathering place) | Camera aims at the lead's doll, not the bench |
| Birth | The parent holds up the baby at home; up to 3 watch | Camera aims at the parent's doll, not home |
| Friendship | The two chat where the lead is | |
| Rivalry / make-up | Argue, then each sits out / share a pot at the fire | |
| Apprentice | The master directs, the apprentice watches the work | |
| Role won | Speech at the seat, up to 3 listen | |
| Keeper's gift | The worker holds up a tool to the glass; 2 watch, then cheer | One of the richer ones |
| Callback (#371) | The person points at the thing the choice left, holds it up, the crowd claps; the callback line is said | The richest one |
| Lost | Points the way they went | |
| Trait stories (invention, prank, turnip, song...) | The maker points (sings for a song). `thing` is set, **but no view code reads it**, so the thing itself is never there | `EchoScenes.cs:248` |
| Relic | The holder's gesture at the relic; 3 grown-ups point, kids point and laugh | |
| Death, weather, era, milestone, office, job, coming of age, retired, > 60 months, lead dead | **None** | `EchoScenes.cs:108-127` |

Context: held ceremonies are watched live and never become cards (`Sim/SimCore.Cards.cs:178`, #369). So the stories on
cards are mostly the ones that happened while the player was away. **Show me is the only way the player ever sees those.**

### 1.4 The camera the game already has for scenes

`View/Moments/HeldMomentLean.cs:9-23` (#783, signed off): leans in at a held scene's start, aims at the cast's middle,
picks the zoom so a standing doll is ~5 % of screen height (`View/Light/Core/StoryLean.cs:38`, `ZoomFor`), never farther
out than the player's zoom, re-looks every 1 s at where the scene went, and is cancelled by two fingers, a pan or a scroll.
Show me has none of this: it frames a fixed point at a fixed zoom.

### 1.5 Guesses at what the tester saw (to confirm)

1. Lands, nothing happens: a no-echo kind (very likely for weather, era, deaths, job and age stories), or an echo played
   off screen (the walk rule, or the target/echo spot mismatch).
2. Lands, one person points for 4 s: the trait stories' echo. The thing the story is about isn't there.
3. Lands on the wrong thing: the year's-spot fallback, or a building instead of the person.
4. The move itself: straight lerp, yaw never turns, 1.2 s max. It's tidy but there's no "arrival". This is less likely
   to be the weak part [est].

## 2. What other games do

| Game | What the jump does | What makes it pay off (or not) | Source |
|---|---|---|---|
| **RimWorld** | Letters and messages carry a look target; clicking jumps the camera to the pawn or place. Missed letters stay in the History tab and still jump | Jumps to the pawn's **current** position, so it always lands on the subject; the payoff is what the pawn is doing right now (often the event itself, since letters fire as it happens) [behaviour partly unverified] | [Message wiki](https://www.rimworldwiki.com/wiki/Message), [Steam thread](https://steamcommunity.com/app/294100/discussions/0/2280456883458575764), [UberMicro mod](https://github.com/maarxx/UberMicro) |
| **Dwarf Fortress** | `z` on an announcement zooms to its location; major announcements can pause and recenter by themselves (per type, `announcements.txt`: P / R flags) | Known failure: a zoom to where the dwarf no longer is, or off-site | [wiki: Announcement](https://dwarffortresswiki.org/announcement), [bug 2267](https://dwarffortressbugtracker.com/view.php?id=2267) |
| **Anno 1800** | "Jump To" buttons on notifications and quests (added for finished events like the World Fair) | Dev reply: a click "jumps to nowhere" when the event can't be found. The same failure as our year's-spot fallback | [patch notes](https://www.anno-union.com/game-update-4-30-juli-2019/), [devtracker](https://devtrackers.gg/anno-1800/p/d4489bd7-comunicat-about-ruins-is-triggered-by-bridges) |
| **Klei (ONI / Don't Starve)** | Clicking a notification moves the camera | Player complaint: the camera goes "somewhere close to the event. You almost invariably have to hunt around" [snippet only; page refused the fetch] | [Klei forum](https://forums.kleientertainment.com/forums/topic/125415-please-please-stop-the-jumping-notifications/) |
| **Kingdoms and Castles** | The magnifier on an event alert | Bug report: "The camera zooms to and follows a dragon rather than zooming to the actual event": the subject and the event disagree, as in our wedding case | [Steam thread](https://steamcommunity.com/app/569480/discussions/1/591772149598942548) |
| **The Sims 4** | Clicking the portrait on a notification centres the camera on that Sim (when it works) | Lands on the person, who is doing their own thing; the Sims' payoff is the live animation, not a pose | [EA forum](https://forums.ea.com/idea/the-sims-4-bug-reports-en/ebn-naturopath-client-not-showing-up-on-lot/12336580) [behaviour from one bug report] |
| **Civilization VI** | A finished wonder: the camera goes to the tile and the wonder is built on the map in under 30 s | The trace of the event is the show: you watch the thing come into being where it now stands. Players preferred it to Civ V's painted screens (CivFanatics poll, 67 %) | [CivFanatics poll](https://forums.civfanatics.com/threads/among-civ4-5-and-6s-wonders-completion-scene-and-visual-presentation-which-one-do-you-prefer.690161), [thread](https://forums.civfanatics.com/threads/wonder-building-animations.652534) |
| **Crusader Kings III** | No camera move: an event window with the people in it, against a backdrop that "sells the setting", relit per scene; two animated portraits | The story comes to you as a staged picture of the people, not a map position | [Dev diary 28](https://forum.paradoxplaza.com/forum/threads/ckiii-dev-diary-28-art-focus.1393627/), [Dev diary 30](https://admin-forum.paradoxplaza.com/forum/developer-diary/crusader-kings-3-dev-diary-30-event-scripting.1397140/post-26642903) |
| **Cities: Skylines II** | Chirper and the Lifepath journal; you follow a citizen with a camera button. Clicking a chirp opens history, not the camera [unverified] | Following a person over time, not jumping to a moment | [Paradox: Lifepath](https://www.paradoxinteractive.com/games/cities-skylines-ii/features/citizen-simulation-lifepath) |
| **Animal Crossing: New Horizons** | No jump: a villager with news shows "!" and **walks up to you** | The person brings the story to the player's view. Our echo can do the same: the lead comes to the camera | [Nookipedia: Conversation](https://nookipedia.com/wiki/Conversation), [Animal Crossing wiki: Reaction](https://animalcrossing.fandom.com/wiki/Reaction) |
| **Neko Atsume** | No replay: what happened while you were away shows as **traces**: gifts, mementos left by a named cat | A trace with a name on it is enough to tell the story of an absence | [Wikipedia](https://en.wikipedia.org/wiki/Neko_Atsume), [Pocket Tactics](https://www.pockettactics.com/neko-atsume/cats) |
| **Clash Royale** | Replays of past battles (speed control) | A literal replay; fits a competitive game, too heavy for a check-in [est] | [TouchArcade](https://toucharcade.com/2016/01/14/clash-royale-elite-players-head-to-head) |

Not covered: Frostpunk, Townscaper, Kingdom Two Crowns, Going Medieval. I found nothing reliable on how their jumps work.
Townscaper and Kingdom have no notification jumps that I know of [unverified].

### 2.1 Camera craft

- **John Nesky, "50 Game Camera Mistakes"** (GDC 2014; Journey's camera designer): don't move pitch, distance and FOV
  independently (#16, it reads as lag); use a curve into close-ups rather than one distance (#14); the camera should show
  what matters for the player's decision (#2); the player's input wins over the camera's own rules (#6, #8).
  [GDC Vault](https://gdcvault.com/play/1020460/50-Camera), [summary](https://matellion.blogspot.com/2016/08/50-common-game-camera-mistakes-and-how.html).
- **Itay Keren, "Scroll Back"** (GDC 2015): *cue focus*: world cues (attractors) pull the camera toward what's
  important; *zoom-to-fit*: change the zoom so all the relevant elements are in frame (Yoshi's Story, Smash Bros. frame
  all the players' average and zoom out as they spread). In other words, frame the cast, not a point.
  [Game Developer](https://www.gamedeveloper.com/design/scroll-back-the-theory-and-practice-of-cameras-in-side-scrollers).
- **Mark Haigh-Hutchinson, *Real-Time Cameras*** (2009; Metroid Prime's camera): cinematography conventions applied to
  real-time cameras; scripted moves kept continuous and smooth. I couldn't read the chapter text.
  [Routledge](https://www.routledge.com/Real-Time-Cameras-A-Guide-for-Game-Designers-and-Developers/Haigh-Hutchinson/p/book/9780123116345).
- **Establishing shot, then closer:** "the wide shot shows where, the medium shows who, the tight shows what". From
  context to intimacy, or reversed: close first, then widen to reveal.
  [LibreTexts: Sequencing](https://human.libretexts.org/Bookshelves/Theater_Film_and_Storytelling/Documentary_Culture/13%3A_Filming_Coverage/13.02%3A_Sequencing).
  Our flight is a single move from wherever the player was, so the "where" part comes for free if the move is
  readable (it goes from the town to the spot).
- **Rule of thirds, lead and look room:** subjects on the third lines; more room in front of a moving or looking subject
  than behind. [LibreTexts: Video Composition](https://human.libretexts.org/Bookshelves/Theater_Film_and_Storytelling/Documentary_Culture/09%3A_Video_Aesthetics/9.05%3A_Video_Composition),
  [Headroom](https://en.wikipedia.org/wiki/Headroom_(photographic_framing)).
- **Portrait 9:16:** no reliable standard found. Blog advice is to keep the subject in the middle band (~30-70 % of
  the height) or the upper third [unverified]. For us: the caption sits at the top, the bar at the bottom, so the
  cast belongs in the middle band, at ~45-55 % [est], not at 60 %.

## 3. Options

Each option says where it lands, what plays, the camera move and what the card does. Options A-C build on each other.

### A. Land where it plays, frame the people, never on nothing (small) ★ first

- **Where:** stage the echo **before** the flight, then fly to the echo's spot. When the lead has to walk, aim between the
  lead and the spot. Drop the year's-spot fallback for an unrelated story: with no place, fly wide (box) and say so
  on the bar. Never pick another story's spot.
- **What plays:** the same echoes. Kinds with no echo get a small stand-in so something always moves: weather → someone
  nearby looks up and points at the sky, or shakes off rain; era/milestone → two or three people at the green wave at the
  glass; death → the one left behind (`StoryLine`'s speaker) walks to the stone and lays the flower, instead of a flower
  appearing; old stories → the lead (if alive) looks up and waves. All existing activities (Point, Wave, Watch, HoldUp)
  [est: no new animation].
- **Camera:** reuse the #783 lean math: zoom by doll size (`StoryLean.ZoomFor`, the cast's spread), re-look every 1 s
  while the echo plays, anchor at ~50 % (the sheet is gone), keep the 52° pitch. Duration unchanged.
- **Card:** unchanged (the sheet slides off, the bar stays, the card comes back after the echo).
- **Size:** small, 1-2 days [est]. View and planner only; no new animation, so no AnimBench sign-off loop beyond a
  shot check.
- **Fixes:** "lands on nothing" and "wrong place". Doesn't make the echo richer.

### B. The trace and the person with it (medium) ★ next

- **Where:** each story kind names its **trace**, the thing it left in the box, and lands there: the stone for a death,
  the couple's home for a wedding (or the bench if they have none), the new house or field for a Keeper's gift, the
  barrow, turnip or pink roof for a trait story (finally drawn, `EchoScene.thing`), the relic, the prop a choice left
  (already done for callbacks). Where the trace is gone, fall back to the person.
- **What plays:** the lead **comes to the trace** and uses it, for 6-8 s [est]. If they're far, the camera waits on the
  trace while they walk in, as the people organising a wedding because the Keeper showed up (decisions 2026-11-06). This
  drops the 2 s walk rule for Show me only. One use per kind, tied to the story: the couple sit at their door; the parent
  carries the baby out of the house; the worker leans on the new fence; the inventor pushes the barrow one wobbly lap;
  the mourner lays a flower and touches the stone; kids poke the turnip. It fits "people use everything" (§15) and
  "literal cute animations" (seen, not read).
- **Camera:** A's framing, plus a short establishing beat: the flight ends a little wide on the trace (~0.4 s), then
  pushes in as the lead arrives [est]. Two-part move, one curve for zoom and pitch together (Nesky #16).
- **Card:** stays off until the echo ends or the player taps the bar (today it comes back by itself). The bar keeps the
  headline so the player knows what they're watching.
- **Size:** medium, ~1-2 weeks [est]. ~8-10 new beats, each specced in `animation-specs.md` and signed off in AnimBench /
  AnimLab first (house rule), plus the `thing` props drawn.
- **Fixes:** "what it shows". Gives every common card a payoff that belongs to the story.

### C. The moment, re-staged (large)

- **Where:** wherever the story's held moment would have played (the story events' own staging, #722).
- **What plays:** for kinds that have a staged form (wedding, birth, role, the #722 story events), Show me plays a
  shortened version of the moment the player missed (15-20 s) through `HeldMomentStage` with the #783 lean, as if it
  happened now. To keep the closed world honest, frame it as a **retelling**: the people re-enact it, or the teller tells
  it at the fire with the kids copying (TellerBeats B76 exists), rather than time running backwards.
- **Camera:** the held-moment lean as signed off.
- **Card:** off for the whole moment; the caption carries the lines.
- **Size:** large, 3+ weeks [est]: a short cut of each staged moment, re-staging with today's cast (people moved, aged,
  died), and the retelling framing. It also cuts across #853 (staged moments scale with town size, rare first): a
  re-stage on demand would sit outside that budget.
- **Risk:** 15-20 s per card turns a 3-card visit into a minute of watching. Fine for one card, heavy for every card.
  It could be offered only for the top card of a visit [est].

### D. The move only (small, can ride with A)

If the owner says the *camera move* was the weak part: an arc instead of a straight line (yaw turns toward a side view of
the cast, ≤ 30° [est]), a slight pull-out then push-in, and a landing ease that settles rather than stops. Hours, not
days. On its own it doesn't fix landing on nothing.

### Comparison

| | Lands on the story | Something always happens | Richer than a pose | Cost |
|---|---|---|---|---|
| Today | Mostly; wrong for wedding / birth / far leads / no-place | No (~half the kinds [est]) | No | — |
| A | Yes | Yes (small stand-ins) | No | 1-2 days |
| B | Yes, on the trace | Yes | Yes | 1-2 weeks + animation sign-off |
| C | Yes | Yes | Most (the real moment) | 3+ weeks |
| D | No change | No change | No | hours |

**Recommendation:** A now, as the fix the issue can close on with a portrait shot per kind. Then B, starting with the
four kinds that show up most often on cards (check telemetry `show_me` and the card mix in the next playtest log
[est which four]). C only if the owner wants Show me to become "watch what you missed", and probably only for the top
card.

## 4. Open questions for the owner

1. **Which part was weak** for the playtester: where it lands, what plays there, or the camera move? (The issue's
   question. If the tester's log has the card kinds they pressed it on, that answers most of it.)
2. **No-echo stories** (weather, era, deaths, job and age): give them a small stand-in (A), or hide Show me on them?
3. **May the people come to the trace** from across the box while the camera waits (B), breaking today's 2 s walk rule
   for Show me only?
4. **The card's return:** come back by itself after the echo (today), or only when the player taps the bar?
5. **Echo length:** 4 s today; B wants 6-8 s. OK?
6. **A re-staged moment (C):** wanted at all? If so, only for the top card of a visit, and framed as a retelling?
7. **Stories older than 5 years** (fly-to only today): should they show the trace with whoever lives there now?
