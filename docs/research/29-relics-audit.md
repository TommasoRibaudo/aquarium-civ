# 29 · The relics: what they do today, and what goes when they're removed (audit, 2026-12-04)

Issue #448 (P10, house expeditions). Code audit of the `dev` checkout (eecdb57b), docs-only: nothing is removed here.
Binding: [decisions.md](../decisions.md) 2026-11-07 "Expeditions into the Keeper's house" and "Expeditions, second
answers", 2026-11-25 "Expeditions leave by airship"; [research 20 §0](20-house-expeditions.md). Background:
[relics-and-glass-voice](../design/relics-and-glass-voice.md), [research 09](09-relics-and-powerups.md),
[chronicle-and-history §5](../design/chronicle-and-history.md), [era-moment §8](../design/era-moment.md).

## Summary

- **Two of the five relics are already gone from new boxes.** #718 (2026-11-14, "shaping-only text is deleted") removed
  the Sky Crumb and the Lens: a living land never shapes, so neither could be made. They live on only as
  `RelicId.Legacy` so an old save's book stays readable. What still runs: the **Festival Mask**, the **Keeper Doll**,
  the **Left Sandal**.
- **Two belief "later halves" can no longer open in a new box.** Stage 1's later half needed the Sky Crumb, stage 3's
  the Lens. Since #718 only stage 2's (the Keeper Doll) can open. The bank lines 11, 12 (stage 1 late) and 35–44 (stage
  3 late) are never said in a new box, and no quote in the bank says "glass" any more.
- **Only one relic ever crosses to box 2.** "The 3 carried" is not built as a choice: no UI calls `TakeRelic`, so
  `RelicsForCrossing` falls back to `DefaultCarried = { KeeperDoll }`. Box 2 gets the doll (if box 1 made it), the
  founders' line says "carrying the Keeper Doll wrapped in cloth", the book's end page lists it, the shelf shows it.
- **Latent bug found:** a carried Keeper Doll arrives in box 2 as already found, but without the `relic:keeper_doll`
  story flag, and `RelicsStep` never makes a second one. So in box 2 **stage 2's later half never opens**. Worth knowing
  for the "stolen doll still opens stage 2" rule.
- **The "relic moment" machinery is shared, and must stay.** `RelicMomentDef`, `RelicBeat`, `RelicCast`, `RelicWhere`,
  `RelicMomentInfo`, `RelicLine`, `Staging` and `LineKind.Relic` stage the choice scenes, echoes ("Show me"), shaping
  answers and reactions, held moments, move-out and the story director too. Removing the relics means **renaming** these
  (or leaving the names), not deleting them.
- **The people's glass voice lives in the relics file.** The line bank, `Quote`, `LinesNow`, `QuoteOf` (person card),
  `PeopleVoice.BankLinesNow` / `TraitLinesNow` are all switched off by `RelicsOn`. The bank and belief stay; they need a
  new home file and their own switch.
- Owner calls needed: 6 jobs with no clear home (§4). The biggest: the breadcrumb that "stays in the camp" has no trigger
  any more, and the shelf plinths, the book's Relics page and the box-2 carry-over all wait on P10's inventory design.

## 1. The relics, in code and docs

| Relic | Status in code | Trigger (code) | Where it shows |
|---|---|---|---|
| **Sky Crumb** | Legacy only (#718) | was: the box's second shaping | old saves: book label, an era title written before #718; the crumb's stone spot by the fire is still reserved (`CampSpots.StoneX/Z`) |
| **Festival Mask** | Live | first era festival (camp → village), `RelicsOnEraChange` → `MakeMask`; worn by the village leader, else "the singer", else the first adult | card merged with the festival card; mask dance at the festival (MomentPlayer); book; shelf plinth; echo |
| **Keeper Doll** | Live | village + 10 credited Keeper cards, or 15 village years, or any credited card in the town; waits for a live month (`dollDue`); carved by the priest if dreamer/singer, else dreamer, kind, singer, first adult | card; the doll moment (carry, set up, bow, kids copy and wave); the doll on its post at the shrine or the green; kids wave at it (stage 2 later); book; shelf; person card; carried to box 2 |
| **Left Sandal** | Live | the box's first "lost" story is the sandal's loss (owner, spot); 20+ game years later the next prune that cuts overgrowth finds it; owner or heir gets it | lost + found are one card; the sandal moment (finder holds it up, owner's lopsided dance, or the heir to the remembering stone); the sandal on the stone; time-lapse "stone" shape; book; shelf; person card |
| **Lens** | Legacy only (#718) | was: town + the Lamp + a scholar | old saves only; "the scholars" (`Scholars`) are still used by the bank's stage-3 lines |
| **The shelf (plinths)** | Live | `Shelf.FinishActive`: every found relic gets a plinth in front of the finished box, marked "carried" if it crossed | `ShelfProps` draws the plinth and the relic mesh |
| **Book "Relics" page** | Live | earned once any relic is found | found: name, the people's label, owner; unfound: "????" + hint (mask, doll, sandal only) |
| **The 3 carried** | Half-built | `TakeRelic` (never called by UI), `DefaultCarried = { KeeperDoll }`, `Take(3)` | founders' line, box-2 relic (`carriedFromBox`), book end page "In the time capsule", plinth "carried" flag |

## 2. Every job, and where it goes

Kept = stays (maybe reworked). Moved = the job goes to P10's expeditions or decorations. Dropped = goes with no
replacement. "Flag" = no clear home: see §4.

| # | Job | Done by today | Verdict | Where it goes |
|---|---|---|---|---|
| 1 | **First-session surprise** (a crumb falls with the 2nd shaping) | Sky Crumb (already gone, #718) | **Dropped** (decided 2026-11-07) | Nothing. The P8 opening (first run → mist → pond) is the first session now |
| 2 | **The camp's one thing from outside** | Sky Crumb (gone) | **Kept** (decided) | The breadcrumb stays in the camp. **Flag A:** it has no trigger since #718 |
| 3 | **Open belief stage 1's later half** (gather at the edge, look up for more; lines 11, 12) | Sky Crumb (gone): dead in new boxes | **Flag B** | The breadcrumb, if it returns, is the natural opener; else stage 1 has no later half |
| 4 | **Mark the camp → village festival with a keepsake** | Festival Mask, worn by the village leader | **Kept, reworked** | The first chief makes it (a memory of them); it becomes a placeable decoration. **Flag C:** the first chief may be dead by the village |
| 5 | **The festival's ring dance led by the mask** | `MomentPlayer.StartFestivalScenes` → `StartRelicMoment(FestivalMask)` | **Kept** | Still at the first village festival; the wearer becomes the first chief (or their heir) |
| 6 | **Open belief stage 2's later half** (they look for you, wave; lines 22–27; kids wave at the doll) | Keeper Doll (`GlassRelicFound`) | **Moved** (decided) | A doll stolen from the Keeper's room on an expedition opens it. Fix the box-2 flag bug on the way |
| 7 | **The doll moment** (carry, set up, bow, copy the pose, wave) and the doll on its post | `RelicMoments.KeeperDoll`, `RelicProps` | **Moved** | The expedition's return scene (the stolen doll carried home and set up). The post and its uses become the decoration's uses (people-and-things rule) |
| 8 | **Reward the Keeper's care** (10 credited cards → the doll; "a picture of you") | `RelicsStep` count of credited cards | **Moved** | The doll comes from an expedition, not from care. The "your care is noticed" beat is lost unless P10 keeps it. Part of **Flag D** |
| 9 | **The doll holds what the Keeper does most** (counters) | `keeperActions`, `KeeperAction.PropOf` | **Dropped** (already a constant: always the cloth since #718) | The counters are still bumped by wipe, prune, mist, plant, place, and read only by tests. Keep as a plain tally or drop |
| 10 | **A story you find by cleaning** (prune → the lost sandal turns up 20 years later) | Left Sandal | **Dropped** (decided) | Nothing. Pruning loses its only story payoff. Part of **Flag D** |
| 11 | **A long story thread** (lost, then found decades later; owner or heir) | Left Sandal, `LinkStories` | **Dropped** | Expedition postcards are the new long threads |
| 12 | **The box's one "lost" story** | `SandalLossLine` in the story stream (#715: no other "lost") | **Kept as a plain story, or dropped** | Keep the draw (same weight, the line without the relic) so the story stream's dice don't shift; else accept new fingerprints. Owner's taste, no flag |
| 13 | **The remembering stone's point** in the time-lapse and the death "Show me" fallback | the found sandal adds a `"stone"` shape (`SimCore.History.cs:261`) | **Dropped** | Death "Show me" already uses the `Remembering` place first; the fallback goes |
| 14 | **The people first say "glass"** | Lens (gone): nobody says it now | **Moved** (decided) | The first explorer to see the tank from outside |
| 15 | **Open belief stage 3's later half** (the scholars measure; lines 35–44) | Lens (gone): dead in new boxes | **Moved** (proposal) | The first expedition home in the town opens it (research 20 §2 table). **Flag B** |
| 16 | **Carry-over: what crosses to box 2** | `RelicsForCrossing`, `SeedNextBox` | **Moved** (decided) | Box 2's founders bring decorations. **Flag E:** which ones, and who picks |
| 17 | **Founders' story** ("carrying the Keeper Doll wrapped in cloth") | `CompleteBox` → `foundersLine` → box 2's first card | **Moved** | Names a carried decoration; the fallback "a little of {Place}" stays |
| 18 | **Book: the Relics page** (labels, silhouettes with hints) | `BookRelics`, `BookView.Relics`, `Book.uss` | **Moved** | P10's collection (research 20 §2: keep finds separate). **Flag E** |
| 19 | **Book: end page "In the time capsule: …"** | `BookEnd` | **Moved** | Lists the decorations that crossed |
| 20 | **Book: legend note "Keeper of the …"**, legend reason "relic" | `SimCore.Book.cs:259`, `SimCore.People.cs:614` | **Kept** for the mask's maker and the doll's thief; widen to decorations later |
| 21 | **Era titles** ("The Years of the Keeper Doll / the Lost Sandal") | `SimCore.History.cs:209` | **Kept** for mask and doll, sandal dropped (old saves keep their written titles) |
| 22 | **Chronicle cards** (kind "relic", its own id range, headline, quote, Good tone) | `RelicLine`, `RelicHeadline`, `CardKind.Relic` | **Kept** for the mask and the stolen doll; the id range must stay (other ranges are placed round it) |
| 23 | **Person card: relics section, a quote in their voice** | `PersonRelic`, `QuoteOf` | **Kept**; `QuoteOf` must stop depending on `RelicsOn` |
| 24 | **The shelf plinths** (relics in front of a finished box) | `Plinth`, `Shelf.FinishActive`, `ShelfProps` | **Flag E** | Show the mask, the doll and placed decorations? Or the box's own museum shows them inside |
| 25 | **"Show me" a relic card** (fly to the relic, owner's gesture) | `ShowMeCore`, `EchoScenes.RelicGesture`, `LifePlanner.EchoRelic` | **Kept** for mask and doll, sandal branch dropped |
| 26 | **Ritual bubbles** (wordless symbols over a relic moment) | `RitualBubbles`, `RitualBubbleView` | **Kept**: the doll's symbols move to the expedition return; the festival's notes stay |
| 27 | **Camera nudge toward a relic moment** | `GlassVoice`, `BoxCamera` | **Kept** (any staged moment) |
| 28 | **Debug cheats** | see §3.6 | **Reworked**: give mask, give stolen doll (or "finish the first expedition"), set belief stage/half; sandal cheats dropped |
| 29 | **Relic props in the hand** (mask on the head, doll in the arms, sandal) | `Prop.Mask/Doll/Sandal`, `PropKind.*`, `PegDoll` meshes | Mask and doll **kept** (the doll mesh is reused for the stolen doll and the shelf); sandal **dropped** (enum slots kept) |
| 30 | **Economy neutrality** (relics draw no dice, write no economy) | design rule, tested | **Kept** as a rule for whatever replaces them |

## 3. Removal checklist (code, saves, tests)

Lines are from `dev` at eecdb57b. "Rename" = shared machinery that stays.

### 3.1 Sim (`AquariumCiv/Assets/Game/Sim/`)
- [ ] `SimCore.Relics.cs` (668 lines), split it:
  - goes: `RelicId.Legacy` handling and the Sky Crumb / Lens labels (8–22, 167–180) once old saves are migrated; `LeftSandal`
    everywhere: `RelicsOnPrune` sandal part (218–225), `SandalLossLine` / `SandalLossDue` / `SandalWhere` / `SandalLost`
    (247–268), `FindSandal` + `HeirOf` (363–402), `"owner"` / `"lens maker"` speakers (559–563), `DebugLoseSandal` /
    `DebugSkipSandalYears` (637–656); `MakeDoll` + the doll trigger in `RelicsStep` (271–287, 346–360) move to P10;
    `QuoteKeeperEntries` (297–308) is already empty (#718); `TakeRelic` / `RelicsForCrossing` / `CollectRelicsForCrossing` /
    `DefaultRelicPicks` (576–610) move to the decoration carry-over.
  - stays, new file (e.g. `SimCore.Belief.cs`): `BeliefHalf`, `PeopleMoment`, `BankLine`, `PeopleQuote`, `BeliefStage`,
    `BeliefHalfNow`, `Scholars`, `LineBank` (451–487; drop line 28, the sandal's), `LinesNow`, `BankKid`, `Quote`, `Line`,
    `Say`, `SetQuote`, `Speaker`, `DebugSetBelief` (659–667). Replace the `RelicsOn` switch (129) with a voice switch.
  - stays (reworked): `MakeMask` (331–344: maker = the first chief), `EraFestivalHeld`, `RelicLine`, `RelicHeadline`, `Found`,
    `RelicFound` event, `RelicLineIdBase` (131: keep the number).
- [ ] `SimCore.Cards.cs`: `GlassNudged` / `GlassRelic` / `GlassRelicFound` (749–775): stage → opener map (stage 1: flag B,
  stage 2: stolen doll, stage 3: first expedition home); `"tapback"` tone (133) is dead; `"lost"` sandal headline (370);
  `CardKind.Relic` (43, 342) stays.
- [ ] `SimCore.cs`: catch-up comment (101), `RelicsStep()` call (165), wipe counter (405), `RelicsOnPrune` (417).
- [ ] `SimCore.Nudges.cs:57` `RelicsOnShaping` (counts only).
- [ ] `SimCore.Eras.cs:94` `RelicsOnEraChange` (the mask: keep).
- [ ] `SimCore.Story.cs:233–241`: the sandal's "lost" draw (keep as a plain story or drop: job 12).
- [ ] `SimCore.EraMoment.cs`: `BoxCompletion.relics` (37), `CollectRelicsForCrossing` (54, 169), the founders' line's
  `named` relic (182–184).
- [ ] `SimCore.Museum.cs`: `RelicsOn = false` during museum months (39–46); box 2's carried relics (143–151): becomes carried
  decorations, and must set the belief flag (the bug above).
- [ ] `SimCore.Book.cs`: `BookPageKind.Relics` (8), `BookRelic` (29–35, 48), `BookRelics` (93, 277–286), "Keeper of the …" (259),
  time capsule (293), `DebugEarnBook` gives mask + doll (308–312).
- [ ] `SimCore.History.cs`: era title (209–214), sandal stone shape (261–263), relic spot for fly-to (389–392), relic entries
  kept from pruning (509, 530).
- [ ] `SimCore.People.cs`: `PersonRelic` (59–65), `relics` (105), card relics (492–497), `QuoteOf` gate (547), `SpeaksAs`
  "lens maker" / "owner" (577–580), legend reason "relic" (614).
- [ ] `Shelf.cs`: `Plinth` (26–32), `plinths` (59, 85), `FinishActive` plinth fill (111–114).
- [ ] Id ranges placed round `RelicLineIdBase`: `SimCore.Office.cs:432`, `SimCore.Frailty.cs:23`, `SimCore.Statue.cs:65`,
  `SimCore.History.cs:495`: keep the constant.

### 3.2 Saves (`SimState.cs`, `Shelf.cs`, `Runtime/SaveStore.cs`)
JsonUtility skips unknown fields, so deleting a field loads old saves fine; the question is what an old save's relics
become.
- [ ] `SimConfig`: `dollKeeperEntries`, `dollFallbackYears`, `sandalLostYears`, `lensFallbackYears` (66–72): go.
- [ ] `ChronicleEntry.relicId`, `quote`, `speakerId` (292–294): keep (quotes are the voice; relicId tags mask/doll cards).
- [ ] `SimState.relics` (376), `dollDue` (377), `keeperActions` (378), `relicLineNextId` (380): `relics` stays for mask +
  doll (or moves into the decoration inventory), `dollDue` goes, `keeperActions` see job 9, `relicLineNextId` stays.
- [ ] `SimState.storyFlags` entries `relic:sky_crumb`, `relic:keeper_doll`, `relic:lens` (written by `GlassRelicFound`):
  migration maps `relic:keeper_doll` to the new stage-2 flag.
- [ ] `ShelfState.plinths`: keep or migrate (flag E).
- [ ] A save migration step in `SaveStore.Migrations` (version bump): an old box's Left Sandal, Sky Crumb and Lens become
  what? (drop, or keep as read-only "old keepsakes" in the book). Old chronicle cards stay as written either way.

### 3.3 Life (`AquariumCiv/Assets/Game/Life/`)
- [ ] `RelicMoments.cs`: `FestivalMask()` stays, `KeeperDoll()` moves to the expedition return, `LeftSandal()` goes;
  `RelicCast.Holder` / `Heir` and `RelicWhere.Remembering` are sandal-only. The types are **shared** (rename only).
- [ ] `LifePlanner.Glass.cs`: `RelicPlace` (52–57, indexes `RelicId.All`), `StartRelicMoment` sandal casting (111–145),
  `relicHere[5]` (205–218), kids wave at the doll (248–255), `EchoRelic` sandal branch (506–526); `Staging`,
  `RelicMomentInfo`, `RelicLine` (299–330, 567–590) are shared.
- [ ] `LifePlanner.cs`: `PlaceKind.Relic` (163), belief in the plan signature (361).
- [ ] `LifePlanner.Scenes.cs`: echo of a relic card (245), activity words "putting on a sandal" (629), `RelicNoun` (641–643, 669).
- [ ] `LifeTypes.cs`: `ActivityKind` relic values (29–33), `Prop.Crumb/Mask/Doll/Sandal/Tripod/Lens/Slate` (63–66),
  `PlaceKind.Relic` (116), `SceneKind.Relic` (232), prop slots (397–399). Enum values are appended-only: keep the slots.
- [ ] `EchoScenes.cs`: relic echo (127–141), `RelicGesture` (275–280).
- [ ] `SettlePlacePositions.cs`: `RelicSpot` (292, 536–568).
- [ ] `RitualBubbles.cs`: `SymbolFor` doll/crumb (53–64), `StartNow` cheat (228–237).
- [ ] `CampSpots.cs:31`, `CampStash.cs:28`, `LifePlanner.Tents.cs:92`: the crumb's stone spot (keep if the breadcrumb returns).
- [ ] Shared users of the relic-moment types (rename only, no behaviour change): `ChoiceScenes.cs:235–244`,
  `LifePlanner.Choice.cs`, `LifePlanner.Echo.cs`, `LifePlanner.Shaping.cs`, `ShapingAnswers.cs`, `ShapingReactions.cs`,
  `LifePlanner.HeldMoments.cs:266`, `LifePlanner.MoveOut.cs:66`, `StoryDirector.Planner.cs:110, 167`.

### 3.4 View and UI (`AquariumCiv/Assets/Game/View/`, `UI/`)
- [ ] `RelicProps.cs` (whole file: doll post, sandal on the stone).
- [ ] `GlassVoice.cs`: `OnRelicFound` (102–150), pending moments (153–185), lines (214–221), `DebugPlayMoment` (354–362),
  `DebugStartRitual` (367–378). The glass behaviours and the bubble routing stay.
- [ ] `Moments/MomentPlayer.Staging.cs:67–84` mask dance (stays), `MomentPlayer.cs:177, 184, 330`.
- [ ] `Shelf/ShelfProps.cs`: plinths (105, 232–240), relic meshes (263–275).
- [ ] `Book/BookView.cs`: Relics page (358, 474–498); `UI/Resources/GameUI/Book.uss:91–96`.
- [ ] `PersonCardView.cs`: relics section (1102, 1289–1292).
- [ ] `PegDoll.cs`: relic props (406–430), `KeeperDoll` mesh (468–473, also used by the shelf); `PegDollTypes.cs:6–8`;
  `PeopleView.cs`: relic place (1556–1560), prop map (1969–1973); `DollMotion.cs` poses for `PutOn`, `LopsidedDance`
  (sandal-only), `CopyPose`, `SetUp` (doll-only).
- [ ] `ShowMe/Core/ShowMeCore.cs` (117–127, 256), `ShowMeTypes.cs` (`ShowMeSubject.Relic` 17, `RelicGone` 39, 60),
  `ShowMeDirector.cs` (57, 74–75, 602, 868–876), `LineRoute.cs` (`LineKind.Relic` 7), `PeopleVoice.cs:169`,
  `PeopleVoice.More.cs:108`, `WorldBubbles.cs:213, 249`.
- [ ] `RitualBubbleView.cs:42–77`, `Shaping/Core/ShapingShow.cs:37`, `Moments/HeldMomentStage.cs:304` (shared types).
- [ ] `Cards/Core/CardStackModel.cs:44, 529`: `relicId` "the relic's picture" is set but never read (dead).
- [ ] Debug: `SimDebugPanel.cs` (`DoRelic`, `DoLoseSandal`, `DoSandalYears` 97–99; "Relics and belief" section 938–966),
  `SliceDebugPanel.cs:792`, `Cards/CardStackView.cs:940` (`CardKind.Relic` cheat gives `RelicId.All[0]`, the mask).
- [ ] Outside the game: `Tools/SimTests/Readthrough/ReadthroughDump.cs:267` (checks `relic:lens`);
  `Assets/Prototypes/P6_ErasAndShelf` (old prototype, own relic code: leave or delete with the prototypes).

### 3.5 Tests
Whole classes that are about the relics: **`Tests/RelicTests.cs`** (14 tests; also in `Tools/SimTests/SimTests.csproj:35`)
and the relic tests of **`Life/Tests/LifeGlassTests.cs`** (`WithRelic`, `EachRelicMomentPlays`,
`AShowMeOfARelicCardEchoesItsOwnersGesture`, `LiveGlassAndRelicWalksKeepThePace`,
`MomentTailsKeepThePace_RelicMomentsAndEchoes`, `TheCampSaysSkyNotWindowWhenTheSandalIsFound`).

Tests that use a relic on the way (rewrite or retarget):
- Sim: `ShelfTests` (`TheShelfRoundTripsWithAMuseumAndBox2`, `AFinishedBoxLivesCheaplyAndStaysSmall`,
  `Box2StartsWithTheFoundersLinkedBackAndTheRelicsThatCrossed`, `Box2WithoutTheSkyCrumbNeverGetsOne`), `BookTests`
  (`UnfoundRelicsAreSilhouettesWithTheirHints`, `EarningEveryPageReachesEveryKind`, two more), `CardsTests`
  (`ARivalryAndItsMakingUpAreOneCard_AndLostLinksToFound`, `TheGlassStageMovesWithTheErasAndTheRelics`),
  `HistoryTests` (`ARelicTitleWins…`, `TheRememberingStoneAppearsWhenTheSandalIsFound`), `CompleteBoxFlowTests`,
  `EraMomentTests.CompleteBoxWritesTheLastLineAndReturnsTheFounders`, `EraTests.TheTownEraBuildsLikeTheSimBeforeEras`
  and `SimCoreTests.SliceWorldFingerprint` (both compare `RelicsOn = false`), `PersonCardTests.RelicAndQuoteOnTheCard`,
  `ContentRulesTests` (bank lines), `WritingWeedingTests.NoSkyCrumbNoLensNoTapBackNoGiftTeaser_TheDollHoldsTheCloth`.
- Life: `RitualBubblesTests` (doll ritual, mask festival), `RitualClearanceTests.TheDollsPost_KeepsClearOfEveryBuilding`,
  `LifeWiringTests` (glass walks per stage and half), `LifePlannerTests.HoldingAFingerFollowsHowThePeopleUnderstandTheGlass`,
  `CampStashAndBucketTests.TheStashStaysClearOfTheSeatsAndTheCrumbsStone`; `LifeShapingAnswerTests`,
  `LifeShapingReactionTests`, `ShapingShowTests` use `RelicCast` only (rename).
- View (EditMode): `GlassViewTests` (`EveryGlassAndRelicActivityHasAMove`, `TheRelicPropsAreDrawn`), `ShowMeTests`
  (`ARelicStoryFliesToTheRelicAndItsOwnerGestures` and 3 that use the types), `WorldBubblesTests`, `PeopleVoiceTests`,
  `ContentRulesViewTests`, `LineRouteTests`.
- PlayMode / shots: `GlassPlayTests` (`EachRelicMomentPlaysAndGivesItsCastBackToTheirDay`, `Stage2KidsComeToTheWindow`,
  `BigRelicsAndARelicMomentNudgesTheCamera`), `RitualViewPlayTests`, `BookPlayTests`, `BoxTwoPlayTests`,
  `BoxCompletePlayTests`, `ShowMePlayTests`, `CaptionEveryLinePlayTests`, `CardStackPlayTests`, `PolishPlayTests`,
  `CampStashPlayTests`; shots `BundleTwoShots.DollAndPuffs`, `WritingViewShots.BookRelicPage`, `BookCloseShots`,
  `UiCaptureTour.F_CardKinds`.
- `EcoTests` and `PluckToolTests` read `KeeperActionsDone` (job 9).

### 3.6 Docs to update in the removal ticket
`design/relics-and-glass-voice.md` (mark superseded, keep §2–§5 belief and bank), `design/chronicle-and-history.md` §5.2
("pushed along by"), `design/era-moment.md` (Choice 12, §8 founders and plinths), `design/first-session-and-check-in.md`
(option D, the doll), `design/people-and-things.md` (the Relics row), `design/people-talk.md`, `design/game-definition.md`,
`design/ui-inventory.md`, research 09 (header note: superseded by research 20).

## 4. Jobs with no clear home (for the owner)

- **A. The breadcrumb in the camp has no trigger.** The 2026-11-07 answer keeps it "as the camp's one thing from outside",
  but #718 (2026-11-14) deleted it because only a shaping could make it, and a living land never shapes. It needs a new
  trigger (a camp milestone? the first mist? the first winter?) or it is dropped too. Its stone spot by the fire is
  still reserved in the code.
- **B. Belief later halves for stages 1 and 3.** Dead since #718. Proposal: stage 1 ← the breadcrumb (if A gets a
  trigger), stage 3 ← the first expedition home in the town (with the first explorer's "glass"). Else the bank's late
  lines for those stages (11, 12, 35–44) can go.
- **C. The mask's maker.** "The first chief makes it", but the mask is made at the first village festival, and the first
  chief may be dead by then. Make it earlier (while they're chief, at a camp festival?) or let their heir wear it.
  Also: the founder's statue (#776) is already the village's memory of a founder; two memorials of one person may be
  one too many.
- **D. Rewards for the Keeper's care.** Two quiet payoffs go: the doll for 10 credited Keeper cards ("they made a picture
  of you") and the sandal for pruning. Expeditions reward sending people, not caring for the box. Keep a care reward
  somewhere, or accept the loss?
- **E. The collection UI.** The book's Relics page, the shelf plinths, the time capsule line and box 2's carry-over all
  need P10's inventory and placement design (decided: "thorough UI design"). Until then: which decorations cross, who
  picks them (the pick of 3 was never built), and whether plinths stay on the shelf.
- **F. Old saves.** What an old box's Left Sandal, Sky Crumb or Lens becomes after the removal: dropped from the book,
  or kept read-only as "old keepsakes". Matters only for the owner's and testers' TestFlight saves.

Not a home question, but a bug to fix with the move: box 2's carried doll never opens stage 2's later half (missing
`relic:keeper_doll` flag in `SimCore.Museum.cs:143–151`).
