# TestFlight builds (iOS, no Mac)

Workflow: [`.github/workflows/ios-testflight.yml`](../.github/workflows/ios-testflight.yml), run by hand
(GitHub → Actions → "iOS TestFlight" → Run workflow, or `gh workflow run ios-testflight.yml -f notes="P1 lab"`).

1. **Linux job:** GameCI exports the Unity project as an Xcode project (Unity Personal license from secrets).
2. **macOS job** (`macos-26`, Xcode 26): archives with **cloud-managed signing**. `xcodebuild -allowProvisioningUpdates` +
   the App Store Connect API key create the distribution certificate and profile on Apple's side, so there is no
   fastlane `match` repo and no certificates to manage. It then uploads straight to App Store Connect.
   Build number = the workflow run number. Export compliance is pre-answered (`ITSAppUsesNonExemptEncryption = false`).

Cost: free. The repo is public (since 2026-10-28), and standard GitHub-hosted runners, macOS included, cost nothing
on public repos. Limits that still apply: at most 5 macOS jobs at once, 10 GB of Actions cache, and Git LFS
storage/bandwidth quotas (LFS is billed separately from Actions). When the repo was private, a build cost about $1.50.

## App identity
| | |
|---|---|
| Name | Aquarium Civ |
| Bundle ID | `com.tommasoribaudo.aquariumciv` |
| Version | **0.<prototype>.<n>** (PlayerSettings): 0.1.x = P1, 0.2.x = P2, ... Build = run number. See the build log below. |
| Orientation | Portrait only |
| Icon | `AquariumCiv/Assets/Art/Icon/AppIcon.png` (placeholder render of the look-test diorama) |

## One-time setup (the user, logged in)

### Unity license for CI
1. Unity Hub → Preferences (gear) → Licenses → **Add** → "Get a free personal license".
   This writes `C:\ProgramData\Unity\Unity_lic.ulf`. On this machine it didn't exist yet: the Hub's newer
   entitlement license isn't enough for CI.
2. Claude sets `UNITY_LICENSE` from that file.
3. **You** set `UNITY_EMAIL` and `UNITY_PASSWORD` in your own terminal, so the password never passes through the chat:
   `gh secret set UNITY_EMAIL -R TommasoRibaudo/aquarium-civ` and `gh secret set UNITY_PASSWORD -R TommasoRibaudo/aquarium-civ`
   (each one prompts for the value). If your Unity account uses 2FA on login, CI activation can fail. In that case
   we need a separate Unity ID for CI.

### Apple
1. **Bundle ID:** developer.apple.com → Account → Certificates, IDs & Profiles → Identifiers → **+** → App IDs → App →
   Description "Aquarium Civ", Bundle ID **Explicit** `com.tommasoribaudo.aquariumciv`, no capabilities → Register.
2. **App record:** appstoreconnect.apple.com → Apps → **+** → New App → iOS, Name "Aquarium Civ" (if taken, try
   "Aquarium Civ Prototype"), language English, Bundle ID from step 1, SKU `aquariumciv`, User Access: Full.
3. **API key:** App Store Connect → Users and Access → Integrations → App Store Connect API → **Team Keys** →
   Generate. Name "GitHub CI", Access **Admin** (cloud-managed signing needs it). Download the `.p8` (you can only
   download it once) and note the **Key ID** plus the **Issuer ID** shown above the table.
4. **Team ID:** developer.apple.com → Account → Membership details → Team ID.
5. Claude sets `APPSTORE_KEY_ID`, `APPSTORE_ISSUER_ID`, `APPLE_TEAM_ID` and `APPSTORE_P8` (from the downloaded file,
   without printing it). Then delete the `.p8` from Downloads and keep a copy in your password manager.

### Testers
- **Internal group "Team"** (created 2026-10-29): automatic distribution on, so every uploaded build reaches it
  with no review. Members must be users on the White Canvas App Store Connect team (Users and Access).

- **You:** after the first build has processed, App Store Connect → the app → TestFlight → Internal Testing → **+**
  group "Team" → add yourself. Install TestFlight on the iPhone and accept the email.
- **Friends** (choose one):
  - *External group + public link* (recommended): TestFlight → External Testing → **+** group "Friends" → add the
    build → fill in test info (feedback email, what to test) → Apple runs a short Beta App Review (usually under a
    day, first build only per version) → enable the **public link** and send it. Up to 10,000 testers, no accounts.
  - *Internal:* add each friend as an App Store Connect user (Users and Access → **+**, role "Developer" or
    "Marketing"), then put them in the internal group. No review, but they get access to your App Store Connect account.

## Secrets checklist
| Secret | From |
|---|---|
| `UNITY_LICENSE` | `C:\ProgramData\Unity\Unity_lic.ulf` contents |
| `UNITY_EMAIL`, `UNITY_PASSWORD` | your Unity ID (you set these) |
| `APPSTORE_KEY_ID`, `APPSTORE_ISSUER_ID` | App Store Connect API key page |
| `APPSTORE_P8` | the downloaded `AuthKey_XXXX.p8` contents |
| `APPLE_TEAM_ID` | Membership details |
| `FEEDBACK_TOKEN` | fine-grained PAT, aquarium-civ only, Issues read/write ([feedback.md](feedback.md)). Optional: without it, feedback stays on the device |

## Build log: which build tests what
The version says the prototype: TestFlight shows "0.2.0 (6)", meaning P2, build 6. Bump the minor version when a
new prototype ships, the patch for fixes to the same one, and add a row here plus the "What to Test" text.

| Build | Version | Prototype | Tests | What to Test |
|---|---|---|---|---|
| 2 | 0.1.0 | P0 sandbox | first install | - |
| 3 | 0.1.0 | P1 Glass & Mess | H1 cleaning gesture: wipe vs tap (lab) | - |
| 5 | 0.1.0 | P1 + in-app feedback | same, plus Feedback button | - |
| 6 | **0.2.0** | **P2 Return to Mess** | H2: coming back to mess is a pull, not guilt. A/B by day: A cosmetic mess, B mess slows work. Diary, 4 days | [below](#p2-what-to-test) |
| 7 | **0.3.0** | **Test Hub: P3–P6** (branch `overnight/p3-p6`) | Gate 2 (P3 return, P4 history) and Gate 3 (P5 nudges, P6 eras). Lab A/B from the hub, P3 4-day and P5 3-day diaries; P2 diary still reachable | [test-session guide](design/test-session-gate2-3.md) |
| (not built yet) | **0.4.0** | **Perf check of the style kit** (branch `vs/35-perf-build`, issue #35) | Frame time / GPU ms of the new art style on the user's iPhone: Growth Lab town y110, style-kit camp and village. Not a prototype: Build Settings switched, see [below](#perf-build-04x-issue-35) | "Perf check of the new art style. Tap to switch scenes; send a screenshot of the numbers." |
| 14 | 0.4.0 | (failed: Apple certificate limit, see Notes) | - | - |
| 15 | 0.4.0 | **Slice + P7 dilemmas + P8 living land** (both on by default in phone builds, `GameClock.OnInBuilds`) | A barren box that greens under the Keeper's mist (hold a finger still on the land), with the dilemmas (variant B, normal schedule). An existing box keeps its old land: Settings → Reset box for a barren one. Debug panel → Dilemmas (P7) / Living land (P8) turns either off (kept) | "Your box starts as dry earth. Hold a finger still on the land to mist it and watch it green; the people will ask you to choose now and then." |
| 29 | 0.4.0 | (failed: Apple agreement expired, see Notes) | - | - |
| 40 | **0.4.9** | **Text rework** (dev → main, 2026-12-26) | Words only, no behaviour change since build 39: the owner's edits and 14 batches of rewrites of the player-facing text (#1112). Plain whole sentences, labels and hints that say what they do, choices that name what is chosen, placing hints and kit messages in one shape | "The game's text was rewritten: choices, stories, hints, buttons. Read it as you play and send Feedback on any line that is unclear, sounds odd or doesn't fit its space." |
| 39 | **0.4.8** | **The camp eats its soup** (dev → main, 2026-12-23) | One fix on top of build 38: on ordinary evenings the camp's soup was cooked and hardly anybody ate it. Now whoever is up near the fire comes for a bowl, people chatting included, the pot goes down bowl by bowl, and somebody who stays up puts it away (#1106) | "Watch a camp evening from about six o'clock: people come for their bowls, then one of them carries the pot off and turns it over." |
| 38 | **0.4.7** | **One soup pot, office looks, roads that meet** (dev → main, 2026-12-23) | Everything merged since build 37: one soup pot over the camp's fire that people carry, fill, stir, serve from and put away (kept warm when the Keeper picks the stew kept going; the two old pots are gone), new looks for the office holders, roads and paving in one surface with broken road ends, the camp hunts the animals by the group and a hunter close in stabs with the spear, clearer glow marks for the next tool, no washing line in the opening, rain that stops at the glass, no other thing standing on the village's supper table, and a memory leak fixed on reopening the box | "Watch the soup pot from mid-afternoon to the night: people hang it over the fire, fill it, serve supper from it and put it away. Look at the roads where they end, and at the people who hold an office." |
| 37 | **0.4.6** | **Growing centre, forest from seeds, shorter era moments** (dev → main, 2026-12-20) | Everything merged since build 36: one village centre that grows from the camp to the town (the green spreads with the people, church and market hall join its rim, town cobbles creep in), the forest thickens where the Keeper plants (no birds carrying seeds), the mister by zoom (a drag wets its whole way), one load of washing on a home's cord, a choice's question holds the caption, no doll snaps at the first run's month turns, and the camp → village and village → town moments are shorter, closer and the crowd stays to watch | "The village centre now grows with the people, and the forest grows where you plant. Watch a camp become a village: the moment is shorter and you get the camera back at the cheer." |
| 36 | **0.4.5** | **Goats, two-parent families, day fixes** (dev → main, 2026-12-18) | Everything merged since build 35: the goat pen holds a nanny and her kid and the family tends them (milking at dawn, feeding over the rail, out on a rope to graze, the kids chase the goat kid), every child has two parents and couples court, the noon bell rings on time, nobody is held up on the way to the evening talk, rivals and friends meet on the way, the chip row no longer touches the tool bar, no see-through slit under gable roofs | "Families now have two parents, and the goats have a kid the family looks after. Watch a morning at the goat pen and a wedding. Use the Feedback button for anything odd." |
| 35 | **0.4.4** | **People + narrator overhaul, village centre** (dev → main, 2026-12-17) | Everything merged since build 34: the village centre (church by the green, the fair dance, the supper table), the village keeps its own day (bell, lunch and supper calls, no day plays twice), tasks that last long enough to follow, households and meetings (people together for a reason), friendships that grow and loss that lasts a season, troubles shown first (a lean winter, a full house), and the narrator picking the person first, then a line that fits; the roof glows gone | "The people live more like a village now: they keep a day, eat together, make friends, and what they say fits what they are doing. Watch a whole day, a festival and a winter. Use the Feedback button for anything odd." |
| 34 | **0.4.3** | **Polish + feedback 12-10/12-11** (dev → main, 2026-12-11) | Everything merged since build 33: house upgrades (roofing, tent to hut, up a storey), the church bell rope, smokehouse and tannery, mist droplets and pond ripples, the vine folded into the forest-edge overgrowth, Show me lands where the echo plays, camp_winter cut, the 12-10 feedback fixes (outsiders' camp, rack, person card, mister spray, wolves), no more berry-basket stack, the new weeds (a creeping mat that snows over) | "Polish and fixes from your notes: no more vines or basket pile, new weeds that snow over in winter, house upgrades and the church bell. Use the Feedback button for anything odd." |
| 33 | **0.4.2** | **New building looks + town squares** (dev → main, 2026-12-08) | Everything merged since build 32: new looks for houses, church, market, mills and trade buildings, house upgrades, town squares with walkable paving and the market plaza, winter roofs, lit windows at night, new animations (house chores, market, shop counters, mills), people fitting their doors, the 12-01 feedback fixes and a lighter frame cost | "The town looks new: houses, church, market, mills and shops. Grow a town, look at it by day and at night, and watch people use the doors, stalls and counters. Use the Feedback button for anything odd, and say if the phone runs hot." |
| 31, 32 | **0.4.1** | **Playtest 1 fixes + the living camp** (dev → main, 2026-11-25) | Everything merged since build 30: the new start (the people arrive with what they carry, wood from wild trees), the deeper 6 x 6 box with fewer animals and the deeper pond seen through the glass, the water rework, people using every new thing (rituals, the boat, the dog's hunt, house lanterns), the 16 story events (#722), 30 fps at rest and 60 while touching, and the playtest 1 quick wins | "A big update since the last build. The people now arrive carrying what they own, and the box is deeper. Watch for the little stories: a tree's first fruit, a second name stone, the first snow. Use the Feedback button for anything odd, and say if the phone runs hot." |
| 30 | 0.4.0 | **First outside playtest** (#637; main 78063961) | A stranger's first week: the first run with no Skip, one quick question per session (#636: knows what to do, remembers people, feels they grow the box), charms on the Keeper's tree (#635). Notes and answers go to the private `aquarium-civ-feedback` | "Play a few minutes a day for a week. Now and then the box asks one quick question; answer if you like. Use the Feedback button for anything else." |

### Slice build 0.4.0 (issue #98)
The first build of the vertical slice, for the user alone on their iPhone.

- **Scenes:** Build Settings enable only `Assets/Game/Scenes/Slice.unity`. The prototype, perf and sample scenes stay in the
  list but disabled. Set with the menu *Aquarium Civ/Agent tools/Slice/Build Settings: slice build* (`SliceBuild.UseSliceBuildSettings`,
  `Assets/Editor/Agent/SliceBuild.cs`). The iOS workflow uses GameCI's builder with no scene argument, so it builds exactly the
  enabled scenes: nothing in `ios-testflight.yml` needs to change. CI's EditMode/PlayMode tests open scenes by path and don't
  depend on the list.
- **Version:** 0.4.0 (App Store versions are numeric). The build number is still the workflow run number.
- **Debug panels:** present, hidden. The "dbg" toggle (and the sim tab behind it) appears after **three fingers held down for 2 s anywhere**, or a **2 s press on the top-left
  corner** (a 96-unit square at the safe-area corner; moving out of it or letting go starts over; it stays for the session).
  The Editor shows it from the start. Code: `DebugDock.cs`, tests `DebugDockLockTests`.
- **Feedback button:** shown in this build. `FeedbackUI.InTestBuild` is now true in the Editor, in development builds and in any
  build with the `SLICE_TEST` scripting define. `SliceBuild.UseSliceBuildSettings` sets that define for iOS and Android in
  ProjectSettings, so CI's release export has it too. A real send still needs the `FEEDBACK_TOKEN` secret (below).
- **Feedback relay:** no token ships unless CI adds one. The workflow's *Bake feedback token* step writes `FEEDBACK_TOKEN` into
  `Resources/FeedbackToken.txt` if the secret is set; with it, notes go straight to GitHub issues from the phone (the
  security trade-off in [feedback.md](feedback.md) applies: friends-only, one user here). Without it, notes wait in the
  on-device outbox. A relay is only needed before anything public.
- **Local builds (no upload):** menu *Slice/Build Android (apk)* and *Build iOS (Xcode project)*, or
  `unity command script eval --code "AquariumCiv.EditorTools.SliceBuild.Android()"` (also `.Ios()`). Output goes to
  `F:\GameDevBuilds\` (outside git, off C:). Windows can only produce the Xcode project for iOS; archiving and signing stay in
  the macOS CI job. Results below.
- **Build profiles:** the Pipeline has no build-profile command (only `scene add_to_build` / `remove_from_build`), so the
  script-based builds above stay; they are what "iOS and Android build from the CLI" means here.
- **Results (2026-10-31, Editor 6000.3.27f1, IL2CPP, Slice scene only):**
  - Android: `F:\GameDevBuilds\android\AquariumCiv-0.4.0.apk`, **43.6 MB** (45,749,643 bytes), arm64, about 7 min, Result: Success.
  - iOS: Xcode project at `F:\GameDevBuilds\ios\AquariumCiv`, **about 1.08 GB on disk** (Il2CppOutputProject 831 MB, Libraries
    221 MB, Data 25 MB), about 6 min, Result: Success. This is source, not the app: the .ipa size is only known after the macOS job
    archives it. The Xcode project is not signed or uploaded from here.
  - Tests before the build: `DebugDockLock` 3/3, `SmokePlay` 1/1 (play mode, by category).
  - A build switches the active target (Android, then iOS) and reimports. Switch back afterwards with
    `EditorUserBuildSettings.SwitchActiveBuildTarget(Standalone, StandaloneWindows64)` (about a minute), then
    `git checkout AquariumCiv/Assets/Settings AquariumCiv/ProjectSettings/ProjectSettings.asset`: the builds rewrite the URP
    assets and `runInBackground`/batching in ProjectSettings, which are noise, not changes to commit.
  - `unity command script eval` takes statements: write `return X();` (a bare expression fails with "; expected").

### Perf build 0.4.x (issue #35)
A one-off build to measure the style kit on a phone (60 fps / GPU ≤ 10 ms). It ships **only**
`Assets/Spikes/Perf/PerfCheck.unity`; the prototypes are left out. Set with the menu *Aquarium Civ/Agent tools/Perf Check/Build
Settings: perf build* (`PerfSceneBuilder.UsePerfBuildSettings`); the scene comes from *Perf Check/Build Scene*.

**What changed** (committed on `vs/35-perf-build` only; `vs/slice` and `main` keep the prototype settings):
- `EditorBuildSettings`: `PerfCheck.unity` added first and enabled; every prototype scene stays in the list in its old
  order but **disabled** (Hub, P2, P6, P5, P4, P3, P1, Sandbox, SampleScene).
- `PlayerSettings.bundleVersion` 0.3.0 → **0.4.0** (App Store versions must be numeric, so no "-perf" suffix).
- `PlayerSettings.enableFrameTimingStats` 0 → **1** (Player → Other Settings → Frame Timing Stats). Without it,
  FrameTimingManager reports no CPU/GPU times in a release build. Harmless to leave on.

**Restore the 0.3.x prototype build:** menu *Aquarium Civ/Agent tools/Perf Check/Build Settings: prototype build*
(`PerfSceneBuilder.UsePrototypeBuildSettings`: Hub first, all prototypes enabled, perf scene dropped), then set
`bundleVersion` back to `0.3.x` by hand. Or don't merge this branch's `ProjectSettings/` changes.

**On the phone:** the app opens straight into the perf scene. The top panel shows:
- fps and frame ms;
- CPU frame ms, which includes the wait for the next vsync (≈ 16.7 at 60 fps); main and render are the real CPU work;
- **GPU ms**;
- batches, SetPass calls, draws and triangles drawn (Unity's render counters; "n/a" if the release build doesn't report them);
- scene mesh size, then device, screen size, render scale, quality level.

Controls:
- Tap anywhere below the panel (or *Next*) to switch box. Each switch rebuilds the box (a short freeze), and stats
  start counting after 90 frames of warm-up.
- *Orbit* pauses the slow camera sweep.
- *Log* writes one CSV row a second to `persistentDataPath/perf/perf_*.csv`.
- *Send* posts the per-scene table (avg / p95) as a feedback issue (`fb:feel`, title "[-] Feel: Perf numbers from
  <device>") and keeps a copy in `perf/summary_*.md`. Without a token, or offline, it waits in the outbox.

Stay about 30 s on each box, then *Send*, or screenshot the panel.

Notes:
- The prototypes never set `Application.targetFrameRate`, so on iOS they ran at Unity's default **30 fps**. The perf
  scene sets 60.
- iOS uses the *Mobile* quality level and `Mobile_RPAsset` (render scale 0.8). The panel shows both.

### P2 What to Test
Paste into App Store Connect → TestFlight → the build → Test Details:

> **Aquarium Civ 0.2: Return to Mess.** A tiny village lives in your glass tank. Keep the app for 4 days and open it
> whenever you feel like it: no reminders, it runs on real time. Wipe the glass with a finger; touch junk or weeds and
> flick them out.
> When you're done, tap "Done for now" (one short survey a day). Tell us anytime with the Feedback button:
> 1. Did you want to open it again? What made you?
> 2. When you came back to a dirty tank, did it feel like fun or like a chore?
> 3. Was anything confusing?

Lab session (sitting with a tester): hold the top-left info box for 2 s until "LAB" shows, then use "Step away".

## Notes
- The upload job uses the `testflight` environment. Its deployment-branch policy allows `main` and `overnight/p3-p6`
  (checked 2026-10-29). On any other branch the upload job is refused. Adding a branch is a repo-settings change the
  user makes (Settings → Environments → testflight).
- Debug panels: hidden behind a 2 s top-left long-press in every non-Editor build (see Slice build 0.4.0). Lab tests that need the away buttons still run in the Editor.
- If the macOS job fails on signing, check that the API key has **Admin** access and that the bundle ID is
  registered under the same team.
- **`FORBIDDEN.REQUIRED_AGREEMENTS_MISSING_OR_EXPIRED`** (build 29, 2026-11-13): the export and archive pass, the upload gets a 403
  because Apple published a new agreement. The account holder accepts it in App Store Connect (home banner or Business) /
  developer.apple.com → Account. Then start a **new** run: `gh run rerun --failed` can't work, because the workflow deletes the
  `ios-xcode` artifact when it ends ("Artifact not found for name: ios-xcode").
- **"Your account has reached the maximum number of certificates"** (build 14, 2026-11-03): the archive used to sign with automatic
  development signing, which made a new "Apple Development" certificate on every fresh runner. The archive is now unsigned
  (`CODE_SIGNING_ALLOWED=NO`) and only the export signs, with the cloud-managed distribution certificate. If it still hits the
  limit, revoke the old CI-made "Apple Development" certificates in developer.apple.com → Certificates.
- **2026-12-26 · Apple deadline (upload warning on build 40).** From April 2027, uploads must be built with the iOS 27 SDK (Xcode 27). The workflow selects Xcode 26: move it to Xcode 27 before then.
