# Tooling notes and lessons log

Read on demand (CLAUDE.md links here). **Append a dated entry the moment you solve a tooling problem**, so nothing
is solved twice. Keep entries short: the symptom, the cause, the fix.

Tags: **[verified]** = checked on this project or in our Pipeline docs. **[inherited]** = learned on another Unity 6
project (shared workflow doc, 2026-10-28); likely true here but unconfirmed. Upgrade it to [verified] or delete it
when you hit it.

Pipeline command reference: `AquariumCiv/Library/PackageCache/com.unity.pipeline@*/Documentation~/commands/*.md`.

---

## 1. When a Unity call stalls: check for a modal dialog first

A native dialog in the Editor blocks the main thread, so every `unity command` times out and a test run stays
"running" forever. [inherited, matches Pipeline batch.md "modal-dialog hazard"]

- Run `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/unity-dialogs/dismiss-dialogs.ps1` (report only).
  Add `-Click` to answer the safe ones, and `-Click -Loop -Seconds 600` in the background during long test runs. [verified]
- Safe answers it gives: "...quit?" -> **No**; "Scene(s) Have Been Modified" -> **Cancel**; native popup menu -> Esc.
- Everything else is printed as UNKNOWN. Decide by hand:
  - "Modified externally (Reload / Ignore)" after a `git checkout`/`pull` that touched the open scene: the files on
    disk are what git holds, so **Reload** is usually right. If unsure, ask.
  - "Recovering Scene Backups" after a crash: ask the user. Don't guess.
  - Safe Mode (compile errors on open): fix the compile errors. CLAUDE.md says to report this.
  - "Are you online?" and "Unity Version Control" windows (2026-11-25): they are not native dialogs, so
    dismiss-dialogs.ps1 says NO_DIALOGS, yet the Editor stopped answering (recompile timeout, restart-editor.sh
    "did not quit in 150 s"). Find them by listing top-level `UnityContainerWndClass` window titles. The user
    closed both by hand and the Editor was `ready` again at once. Ask the user to close them. [verified once]
- Common triggers: entering play mode or running PlayMode tests with a dirty scene (save it first), switching branches
  with a scene open, `editor invoke_menu` on items that open dialogs.

## 2. Pipeline CLI facts (differ from older Unity MCP/CLI tools)

- **Test filter** [verified, build-and-compilation.md]: `test run --filter` is a *case-insensitive partial match* on
  the test name; `--filter_type assembly|category` selects by assembly or `[Category]`. Prefer
  `--filter_type assembly --filter AquariumCiv.Prototypes.Shared.Tests` to run one test assembly. A filter that matches
  nothing silently runs 0 tests, so always check the count in the result.
- **`test run` is synchronous by default with a 600 s timeout.** For anything long, pass `--async_tests true`, then
  poll `test status`. Only trust `completed` after you've seen this run as running: `test status` returns the previous
  run's results until a new one starts. [inherited, plausible from the docs]
- **`unity test` (top-level CLI)** writes `test-results.xml` to the current directory by default. Pass
  `--output F:/GameDev/AquariumCiv/Temp/agent/test-results.xml`. `--affected` runs only the tests a change can reach,
  which is good for targeted runs. [verified from --help; how it behaves while the Editor is open is unconfirmed]
- **Use `job wait` instead of client-side polling loops** [verified, wait.md]: a server-side condition checked every
  frame. A synchronous wait blocks every other command, so use `--async true` + `job wait_status` for long waits or
  when the condition depends on a command you haven't sent yet.
- **`script eval` / `eval_file`**: default timeout 30 s. On timeout the code **keeps running** detached, so its
  effects may still land. Check the result on disk before re-running anything that isn't idempotent. [verified,
  scripts.md]
- **Prefer `script run`** (compiles a project `.cs` file and runs a named entry point) over long escaped C# strings
  through `eval`. [verified, scripts.md]
- **Screenshots**: `capture screenshot --view game --output <abs path> --width W --height H` writes anywhere (use
  `Temp/agent/`). `capture game_view --save_path` is project-relative: keep it out of `Assets/`. `source=camera` never
  sees overlay canvases, so use the default `screen` for HUD checks. [verified, capture.md]
- **`runtime simulate_pointer` / `simulate_key`** are tagged `runtime`: they drive a running **Player** (dev build with
  the runtime Pipeline), not Editor play mode. To simulate input in Editor play mode, use a PlayMode test with the
  Input System's `InputTestFixture` (touch via `TouchSimulation` / `Touchscreen`). [verified from docs; not yet tried]
- **`console get`** returns `groundTruth.compilationFailed` / `compiling`. `console status` is cheap to poll during a
  compile. Echo the returned `session` as `since_session` when following with a cursor. [verified, runtime.md]

## 3. Compile and domain reload

- `unity recompile --project-path F:\GameDev\AquariumCiv --timeout 60` waits for the compile and reports errors.
  `--strict` fails on warnings.
- Right after a recompile, a status or test call can still see the **previous** assemblies (a fix "doesn't work",
  new tests missing). Wait for `compiling=false` (`console status` or `unity status --format json`), then a few
  seconds more, and sanity-check that the test count includes your new tests. [inherited]
- Don't edit scripts while a PlayMode run is going: the domain reload kills the run. [inherited]
- If domain reload on entering play mode is disabled (Enter Play Mode Options), static fields keep their values
  between plays. Avoid mutable statics, or reset them in `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]`.
  [inherited; check our project setting before relying on it either way]

## 4. Assets and ScriptableObjects

- An already-loaded ScriptableObject keeps its serialized values across script reloads, so changing a field
  initializer does nothing for existing assets. Change values through `SerializedObject` + `SetDirty` +
  `AssetDatabase.SaveAssetIfDirty`. [inherited]
- Don't hand-edit a `.asset` the Editor has loaded: the next save writes the in-memory copy back over your edit (also
  a CLAUDE.md rule). [inherited]
- Fields lazily cached on a ScriptableObject need `[System.NonSerialized]`. [inherited]
- Replacing a mesh with `EditorUtility.CopySerialized` can leave the old mesh on the GPU, so screenshots stay
  pixel-identical. Rebuild through the Mesh API (`Clear()`, then set data). [inherited]
- `EditorApplication.delayCall` doesn't fire while the Editor is in the background. [inherited]

## 5. Tests

- Tests that pause the game (`timeScale = 0`) hang on `WaitForSeconds`: use `WaitForSecondsRealtime`. [inherited]
- Real UI Toolkit clicks from tests need `Application.isFocused`, and virtual keyboard/touch input needs
  `InputSystem.settings.backgroundBehavior = IgnoreFocus` and
  `editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView` while the Test Runner has focus. Restore both
  afterwards. [inherited]
- With two pointer devices (the real mouse plus a test mouse/touch), position actions set to `Value` can pick the
  stale device. Make pointer position/delta actions **PassThrough**. [inherited]
- A killed PlayMode run can leave `Assets/InitTestScene*.unity`: delete it before committing. [inherited]
- Never run two test runs or poll loops at once: back-to-back runs can wedge the runner. Fix: `test cancel`,
  `console clear`, rerun; if it wedges again, restart the Editor. [inherited]

### How to write a PlayMode test (2026-11-30, #821)
**First rule (owner, 2026-12-14, #989): tests watch life, they don't force it.** "You're testing the feature, not the feature
within the ecosystem." A test about people or animals opens `OpenBoxAsPlayed(stage, seed)` (living land, natural life,
lean, framing and evening talk on, as on the phone) and lets it live with `WatchDays(n, each)`, asserting only what a
player would see: nobody stuck or inside a wall, the routine work gets done, nothing magenta, no errors, and a use shows
up *at some point* (or the test just logs that it didn't). No deadlines on people ("someone at the puddle within 20 s"),
no busy floors, no daily quotas. A cheat test checks only that its debug-panel cheat plays. **Never change life code so
a test or census sees something**: if life doesn't do it, that's a design question for the owner, not a test to pass.
Models: `DogWorkShare`, `VillageWorkShare`, `CampPropWorkShare`, `LastDays`, `TownLifeWatch` (the probe, logs a town's day).
PlayMode classes failed in batches but passed alone, and were slow. The rules (`PlayTestRulesTests` guards the numbers):
- **Derive from `PlayTestBase`** (Assets/Game/View/PlayTests). It opens Slice the real way (`OpenSlice`), saves in a
  sandbox, checks for leaks, and puts things back after every test.
- **Start grown with `OpenBox(BoxStage.Village / Town / Camp, seed)`**, not with long skips (`DebugSkipYears(30)`,
  `SkipSeasons(20)`, `DebugGrowVillage` + `ForceNextEra`). The box is grown once a run, then loaded from its save. A load
  restores the sim (people, era, year, buildings, land), not the view's hour, live plans or anything playing: set the
  hour you need. New long skips fail the ratchet.
- **Wait for a condition, never a fixed time over 1 s.** `Until(cond, seconds, "what")` fails the test when it times
  out. `WaitAtMost(cond, seconds)` carries on: use it only when "maybe" is the point (a calmer camera, toasts gone).
  A new file with a `WaitForSeconds(Realtime)` over 1 s fails `PlayTestRulesTests`; the old total may only go down.
- **Statics are put back for you**: after each test, `TestStatics` restores every static switch a test changed
  (logged `[statics] restored X a -> b`) and empties the shared queues (toasts, bubbles). Still set what you need in
  your own test, and never rely on the order classes run in. A game reset marked
  `[RuntimeInitializeOnLoadMethod(SubsystemRegistration)]` must be safe to call again: TestStatics calls them between tests.
- **Assert what the player sees**, with the tolerance the view promises (a pixel band, a second of easing), not exact
  frames. A check of logic only (numbers, plans, the sim) goes to EditMode or SimTests: it runs in milliseconds.
- **Shots are not tests**: mark them `[Explicit]` and run one with `bash Tools/shot.sh Class.Method`.
- **One `[Category]` per feature** ("Stalls", "FirstRun"), not per ticket, so `tests-for-change` finds them.
- The eleven older classes that derive from `InputTestFixture` directly call `TestStatics.Restore()` in their TearDown.

## 6. Editor memory and hangs

- The Editor grows with every PlayMode run (several GB after a few dozen). If RAM gets low or background commands get
  killed: save, restart the Editor, re-run what was killed. Keep the Profiler closed or not recording (its frame
  buffer alone reached 2.4 GB). [inherited]
- Idle Asset Import Workers can hold ~2 GB each: `EditorUserSettings.standbyImportWorkerCount = 0`. [inherited]
- **Frozen Editor** (every call times out, Editor.log stops moving, no dialog found): ask the user before killing
  `Unity.exe`, unless they have said otherwise. Files on disk are safe. [inherited + our "report if stuck" rule]

## 7. Shell and files (Windows)

- Run `unity` from Bash, not PowerShell (CLAUDE.md). Git Bash rewrites arguments that start with `/` into Windows
  paths; `export MSYS_NO_PATHCONV=1` when passing hierarchy paths like `/Root/Child`. [inherited]
- Big heredocs with C#/Python bodies (apostrophes, backticks) can fail with "unexpected EOF": write the script with the
  Write tool and run the file. [inherited]
- Line endings: Python text-mode writes and `sed -i` silently flip CRLF/LF. Read and write with `newline=''`. Never
  `sed -i` C# with `\n` in the replacement. [inherited]
- PowerShell 5.1 `$x = SomeFunction` captures everything the function writes to output, not just its `return` value
  (this bit `dismiss-dialogs.ps1`). [verified 2026-10-28]

## 8. UI Toolkit (for when we leave IMGUI prototypes)

- USS has no `:first-child`/`:last-child`, `gap`, `line-height`, `text-transform`, `box-shadow`, `backdrop-filter`, gradients,
  `calc()`, `vw`, `rem`, `grid` or `animation`: the importer warns and ignores them. Space children with one-sided margins.
  Line height: rich tag `<line-height=150%>` works. [verified, #164, Unity 6000.3]
- **`:nth-child()` and `:not()` are import errors that leave the whole .uss empty**, with only one line in the console.
  No styles at all after an edit? Look for those. [verified, #164]
- 6000.3 has `filter` (blur, grayscale, contrast, hue-rotate, invert, opacity, sepia, tint, custom), `-unity-material`,
  `aspect-ratio`, `-unity-text-auto-size`, `text-shadow`, tiled 9-slice. Filters blur the element's own subtree only, spread
  inwards too, and re-render every frame. See docs/design/ui/limits.md. [verified, #164]
- Runtime panels never show `tooltip`: draw your own. Don't add a child to a `Label` that should size to its text. A
  `GeometryChangedEvent` handler that moves its own element loops ("Layout update is struggling"): ignore sub-pixel
  changes. [inherited]

---

## Log

- 2026-10-28: Started this file from a shared Unity 6 workflow doc; added `Tools/unity-dialogs/dismiss-dialogs.ps1`
  (tested against a dummy MessageBox: detects it and clicks the safe answer).

- **2026-10-29 · `unity test` refuses while the Editor is open** ("project is already open in a running Editor").
  Use the Pipeline instead: `unity command test run --mode editor --filter <Assembly> --filter_type assembly`
  (synchronous, prints the summary). [verified]
- **2026-10-29 · Game-view screenshots don't show IMGUI (`OnGUI`) panels.** In play mode, run
  `UnityEngine.ScreenCapture.CaptureScreenshot("F:/GameDev/AquariumCiv/Temp/agent/x.png")` through `script eval`,
  then check the file exists with a second eval (it is written at the end of the frame). [verified]
- **2026-10-29 · Long C# for `script eval`:** write it to `AquariumCiv/Temp/agent/<name>.cs` and pass
  `"$(cat file)"` from Bash. The result is under `.data.result.result` in `--format json`. [verified]
- **2026-10-29 · `OnApplicationPause(false)` fires at startup** (Editor too), not only on resume. Track a
  "was paused" flag before treating it as a resume. [verified]
- **2026-10-29 · CI Unity license:** this machine has no `C:\ProgramData\Unity\Unity_lic.ulf` (only the Hub's
  entitlement XML). Generate one via Hub → Licenses → Add → free personal license. See docs/testflight.md. [verified]
- **2026-10-29 · Tester: portrait Game view sizes + touch playtests in Editor play mode.** [verified]
  - Game view size: add/select a fixed resolution through reflection (`UnityEditor.GameViewSizes` singleton →
    `GetGroup(Standalone)` → `AddCustomSize(new GameViewSize(FixedResolution, w, h, name))`, then set
    `GameView.selectedSizeIndex`) from `script eval` before entering play mode. `Screen.width/height` and IMGUI then
    follow it (checked 1080x1920, 1080x2400, 1640x2360). Custom "Tester WxH" entries stay in the size list.
  - Touch input: a throwaway PlayMode test deriving `InputTestFixture` with `InputSystem.AddDevice<Touchscreen>()`.
    The asmdef must be **any platform** (an Editor-only asmdef's `[UnityTest]`s are not found in PlayMode: 0 tests).
    Set `InputSystem.settings.updateMode = ProcessEventsManually` and pump `InputSystem.Update()` from a
    `[DefaultExecutionOrder(-10000)]` MonoBehaviour; queue `BeginTouch/MoveTouch/EndTouch(..., queueEventOnly: true)`
    one step per frame so EnhancedTouch phases (Began/Moved/Ended) reach OrbitCamera exactly once.
  - Run **one** such test per `test run`: a second test in the same run inherits the first test's scene and its
    OrbitCamera throws "EnhancedTouch API is not enabled" after the fixture teardown.
  - IMGUI (OnGUI) buttons can't be clicked from automation in this project (Input System only): neither
    `GameView.SendEvent` (with `gameMouseOffset/gameMouseScale` mapping) nor `EditorGUIUtility.QueueGameViewInputEvent`
    reach the player's OnGUI, in play mode or under the test fixture. Survey/debug buttons stay NOT CHECKED via input.
  - `ScreenCapture.CaptureScreenshot` from a test coroutine sometimes leaves a cyan half-frame (capture artifact).
- **2026-10-29 · CI: "all actions must be pinned to a full-length commit SHA"** (job fails in 3 s at Set up job).
  The repo's Actions setting now requires SHA pins. Resolve a tag with `gh api repos/<owner>/<action>/commits/<tag> --jq .sha`
  and write `uses: owner/action@<sha> # vN`. When bumping an action, re-resolve the SHA. [verified]
- **2026-10-29 · Tester touch playtest: Input System "Cached unprocessed value unexpectedly became outdated" error fails
  the test** (logged from `InputSystem.Update()` in the manual pump). It is harness noise from the test fixture, not
  game code. Set `LogAssert.ignoreFailingMessages = true` at test start and collect real warnings/errors yourself via
  `Application.logMessageReceived` (filter that message). `console clear` afterwards so the main session doesn't
  mistake them for game errors. Also back up `%USERPROFILE%/AppData/LocalLow/Tommaso Ribaudo/Aquarium Civ/proto/P1.json`
  and the `logs/*.jsonl` before a playtest and restore them after: the test runs the real save and event log. [verified]
- **2026-10-29 · `--project-path F:\GameDev\AquariumCiv` from Bash mangles the path** (backslashes eaten:
  "F:\GameDev\GameDevAquariumCiv"; `unity status` then reports no instances). Use forward slashes:
  `--project-path F:/GameDev/AquariumCiv`, or run from the project dir without the flag. [verified]
- **2026-10-29 · Domain reload right after entering play mode nulls every `Instance`** (NREs in SimClock, GlassGrime,
  Wanderer; banners never show). Unity saw "changes in script compilation related files" and recompiled during play.
  Fix: `EditorPrefs.SetInt("ScriptCompilationDuringPlay", 1)` (Recompile After Finished Playing). Set on this machine.
  Also `capture game_view --save_path` always lands under `Assets/` (even `Temp/agent/x.png` → `Assets/Temp/agent/`),
  but it's the only capture that includes IMGUI. Copy the file out and delete `Assets/Temp` **after** leaving play mode. [verified]
- **2026-10-29 · Tester touch fixture compile gotchas.** `EndTouch(id, pos, default, queueEventOnly: true, ...)` is
  ambiguous (two overloads); pass `delta: Vector2.zero`. `TestMode` clashes with `UnityEngine.TestTools.TestMode`:
  alias `using TestMode = AquariumCiv.Prototypes.TestMode;`. Load the scene from the test with
  `EditorSceneManager.LoadSceneAsyncInPlayMode(path, new LoadSceneParameters(LoadSceneMode.Single))` under
  `#if UNITY_EDITOR`. Private HUD state (banner, toasts) can be read by reflection for evidence. [verified]
- **2026-10-29 · Tester P2 re-verify notes.** [verified]
  - A wipe stroke across the middle of the screen goes through the tank's **open top**: it starts a drag (world hit)
    and may flick junk, but never touches the glass. Aim strokes at the front panes: project
    `GlassGrime.Instance.Panes[i].renderer.bounds.center` with `Camera.main.WorldToScreenPoint` and take the two with
    the lowest screen y.
  - Economy A/B checks don't need play mode: build `new SimCore(cfg, SimCore.NewWorld(seed, cfg))` from a JSON clone
    of `SimClock.config` in `script eval` and `Advance(h)`; it reproduces the scene's away-path numbers exactly.
  - Hold gestures (`Pointer.current.press`) work from the touch fixture: `BeginTouch` once, yield frames, `EndTouch`.
  - After the first PlayMode run, `Assets/Art/Materials/Glass.mat` showed `_SrcBlend: 5 -> 1` in git (not from test
    code; probably URP re-deriving blend state). Report it, don't revert.
- **2026-10-29 · Tester run 3 notes.** [verified]
  - The first `unity recompile` right after a PlayMode `test run` often fails with "Pipeline server returned 400 Bad
    Request" (or "No Pipeline instance found" during the reload). Just run it again; the second one compiles.
  - Touch-fixture strokes that start **below the tank base** (no glass, no world hit) are camera turns by design and
    change the pitch for every later stroke in that test. Save `OrbitCamera` `yaw`/`pitch` (private fields) at the
    start and restore them after each stroke when measuring something else.
  - Junk usually sits inside the tank, seen through the **open top**, so `GlassGrime.Raycast` at a junk point often
    hits the *back* pane. Don't read "start on glass" as "start on the front glass".
  - To see which way a drag went, wrap `OrbitCamera.DragTool` in a spy `IDragTool` that forwards to `WipeCleaner`
    and logs what `BeginDrag` returns. The input path stays real.
- **2026-10-28 · `script eval_file` takes `--file <abs .cs path>`** (not `--path`); there is no top-level
  `unity eval`, use `unity command script eval --code '...'`. Junk spawned by `MessView.MakeMessy()` isn't in
  `TapToClean.Active` until a later frame, so make it messy in one eval and inspect it in the next. [verified]
- **2026-10-28 · Linting workflows locally (Docker from Git Bash).** `export MSYS_NO_PATHCONV=1`, mount with a Windows
  path: `docker run --rm -v "F:/GameDev:/repo" -w /repo rhysd/actionlint:1.7.12` and
  `docker run --rm -v "F:/GameDev:/repo" -w /repo -e GH_TOKEN=$(gh auth token) ghcr.io/zizmorcore/zizmor:latest .`.
  Without the env var, `-w /repo` becomes `C:/Program Files/Git/repo`. actionlint caught `${{ runner.temp }}` in a
  job-level `env:` (not allowed there; set it from a step via `$GITHUB_ENV`). [verified]
- **2026-10-29 · Tester P3 run notes.** [verified]
  - Several Game view sizes in **one** PlayMode test: call the `GameViewSizes` reflection (as in `AgentGameView.SetSize`)
    from the test under `#if UNITY_EDITOR`, then wait until `Screen.width/height` match (a few frames). IMGUI and
    `ProtoGui.Scale` follow. One run can then screenshot 1080x1920, 1080x2400 and 1640x2360 of the same state.
  - Wipe strokes: take the front pane (`GlassGrime.Panes` with the lowest projected `bounds.center.y`) and stroke about
    ±90 px around its centre. ±140 px runs off the pane, and a stroke that *starts* above the tank rim is a camera turn
    by design (it looked like "wipe rotates the camera" in the first run).
  - A tap within `WipeCleaner.pickRadius` of any junk goes to the junk (`TapClaim`) before the world tap. When a tap
    test on a person fails in a messy tank, check the nearest `TapToClean.Active` distance before blaming the harness.
  - A PlayMode `test run` can write pending in-memory ProjectSettings to disk (`EditorBuildSettings.asset` showed up
    modified right after one). Report it, don't revert it.
- **2026-10-29 · Tester touch fixture: taps only land with `queueEventOnly: true`.** With the default (`false`),
  `BeginTouch`/`EndTouch` update the Input System outside the player loop and `ETouch.activeTouches` never shows the
  touch in `OrbitCamera.Update` (every tap silently does nothing: no `tap` log line, no toast). Pass
  `queueEventOnly: true` to `BeginTouch`/`MoveTouch`/`EndTouch` and yield frames between them. Add the `Touchscreen`
  *after* the scene has loaded. The fixture logs "Cached unprocessed value unexpectedly became outdated" errors from
  `EnhancedTouchSupport.Enable` (fixture noise, not game code): set `LogAssert.ignoreFailingMessages = true` and
  collect console errors yourself. Run one `[UnityTest]` per `test run`: in a two-test run the second fails at once
  ("EnhancedTouch API is not enabled" from the first test's still-loaded `OrbitCamera`). [verified]
- **2026-10-29 · Tester Test Hub run notes.** [verified]
  - Scene-flow checks don't need a test fixture: `unity command editor.playmode set_run_in_background` once, then
    `editor.playmode start` (a cold launch: statics reset), drive with `script eval` (`LabLaunch.Open`,
    `HubLink.GoToHub`, `TestHub.OpenDiary` by reflection for the diary buttons) and `AgentGameView.Shot` for IMGUI.
    The Editor in the background needs ~20 s before the first scene's `Start` (frame count stays 1 until then).
  - `BeginTouch/MoveTouch/EndTouch` are `InputTestFixture` methods, not `Touchscreen` methods (`ts.BeginTouch` = CS1061).
  - Compile errors from a deleted `_AgentPlaytest` file stay in `console get` until `console clear`.
- **2026-10-29 · Tester P4 run notes.** [verified]
  - A touch-fixture test can open any lab scene the way the hub does: `EditorSceneManager.LoadSceneAsyncInPlayMode` the
    Hub scene (with `hub_autoopen`=0), wait ~30 frames, `LabLaunch.Open(id, variant, TestMode.Lab)`, then poll the
    protected `PrototypeBase.started` (ready in under 1 s). Add the `Touchscreen` after that.
  - Input-System-driven panels that map `Pointer.position` to IMGUI canvas (P4 timeline, book swipe) take fixture
    touches fine: convert canvas → screen with `(x * ProtoGui.Scale, Screen.height - y * ProtoGui.Scale)` and read
    the panel's private rect (e.g. `TimelapseView.barCanvas`) after one OnGUI frame. Keep touch start points on screen:
    a start at negative x misses `GuiBlocker` and turns the camera.
- **2026-10-29 · Tester P5 run notes.** [verified]
  - Banners that get replaced within a frame never show in screenshots. Poll `HudToast`'s private static `instance`
    and its `banner`/`bannerUntil`/`toasts` fields every frame from the touch-fixture test and log each change.
  - A ~4-minute lab watch fits in one `[UnityTest]` with `[Timeout(1200000)]` (the default timeout is too short).
  - `Renderer` bounds `Aggregate` throws on a prop with no renderers (the P5 rain nudge root has none): guard it, or
    the test fails mid-run.
- **2026-10-29 · Tester P6 run notes.** [verified]
  - Changing the Game view size mid-test resets `OrbitCamera`'s distance through `FitAspect`, so any `SetWide` pull-back
    is lost (P6 annex/shelf framing). To judge a wide view at several sizes, set the size **before** loading the scene and
    reach the state again (one `[UnityTest]` can load Hub → `LabLaunch.Open` several times in a loop).
  - Float interpolation in harness strings follows the machine locale (`1,5` not `1.5`): screenshot names and log
    numbers come out with commas. Use `CultureInfo.InvariantCulture` when it matters.
  - Overlapping IMGUI buttons: the one drawn **first** gets the MouseDown (and the one drawn last shows on top). A
    screenshot where panel X covers panel Y means Y's buttons take the taps.
- **2026-10-29 · Overnight P3–P6 notes (main session).** [verified]
  - Python/bash heredocs with apostrophes in C# strings ("Keeper's") fail with "unexpected EOF": write the edit script
    with the Write tool and run the file (already in §7; it bit three times).
  - The Editor's "Hold on... Importing assets" window is a progress bar, not a question: `dismiss-dialogs.ps1` lists it as
    UNKNOWN. Poll `unity status` until `ready` (an until-loop, not chained sleeps).
  - `unity recompile` right after a large edit often returns "No Pipeline instance" or 400 during the domain reload;
    wait for `ready` and run it once more. An eval sent during the reload is silently lost (check its result).
  - Another session can share this working tree and Editor: check `git status` for files you didn't write before every
    commit, stage paths explicitly (not `git add -A`), and agree on Editor time by message.
  - `AquariumCiv.EditorTools.AgentGameView.SetSize(w,h)` / `.Shot(name)` (Assets/Editor/Agent) set a portrait Game view
    and grab a play-mode screenshot including IMGUI; `Temp/agent/ready.cs` prints `PrototypeBase.started`.

- **2026-10-29 · Tester sound checks (no ears).** [verified]
  - A live `OnAudioFilterRead` synth can be verified by reflection: its smoothed fields only move on the audio thread,
    so a value rising during a fixture drag proves the filter runs in Editor play mode. One-shots played with
    `PlayOneShot` show up in `AudioSource.isPlaying`; to count plays, read the pool's round-robin index before/after.
  - `Application.logMessageReceivedThreaded` (not `logMessageReceived`) also catches audio-thread exceptions.
  - P2 lab mode writes the **diary** save `proto/P2.json` (P2 has no separate lab save): back it up before a P2 playtest.
  - A raster of wipe strokes inset 12% from the front pane's projected rect leaves its mean at ~0.05, just above the
    `PaneCleared` threshold (< 0.05). To test the clear chime, set a dirty central patch on a clean pane and wipe that.
- **2026-10-29 · `test run --mode play` silently runs 0 tests** ("0/0 passed (0s)", exit 0). The Pipeline's modes are
  `editor`, `playmode`, `all`; anything else matches nothing. Use `--mode playmode` (and `--async_tests true` + `test
  status` for anything long). `test list --mode play` still lists the tests, so a listed test is no proof it ran. [verified] Same for `--mode edit` (use `editor`).
- **2026-10-29 · Blender 4.5 LTS and RenderDoc 1.46 installed** (user-approved; `winget install --id
  BlenderFoundation.Blender.LTS.4.5` / `BaldurKarlsson.RenderDoc`, each needs one UAC click). Blender runs headless:
  `"/c/Program Files/Blender Foundation/Blender 4.5/blender.exe" --background --factory-startup --python script.py -- <args>`
  (script args after `--`, read via `sys.argv`); FBX export via `bpy.ops.export_scene.fbx` verified. RenderDoc:
  `C:\Program Files\RenderDoc\qrenderdoc.exe` (UI) and `renderdoccmd.exe` (CLI capture) for Windows frame captures;
  there is no Android device and no Mac, so iPhone GPU captures still need the in-app FrameTimingManager log. [verified]
- **2026-10-29 · `unity status --timeout 30` fails** with `STATUS_TIMEOUT_REQUIRES_UNTIL_READY`: `--timeout` only goes
  with `--until-ready`. Plain `unity status --format json` is instant. After `unity recompile`, poll it until `"state":
  "ready"` (it reads `unreachable`/`starting` for ~10–20 s). [verified]
- **2026-10-29 · The first `script eval` after a recompile can return 504 (30 s timeout) yet still run.** A scene-builder
  eval (`NewScene` + `SaveScene` + `AssetDatabase.Refresh`) timed out but the scene was written. Check the effect (file
  on disk, active scene) before re-running; give builder evals `--timeout 60`. [verified]
- **2026-10-29 · Slice play-mode checks:** the `GameClock` summary line is in `Editor.log` (`grep -a "\[GameClock\]"`)
  even when `console get` right after `editor.playmode start` shows 0 entries. The slice saves to
  `LocalLow/Tommaso Ribaudo/Aquarium Civ/game/` and never touches `proto/` or `logs/`. [verified]
- **2026-10-29 · Fast headless loop for pure-C# sim code (no Editor, no domain reload).** [verified] Unity ships a
  Roslyn compiler and a .NET 6 runtime: compile `Assets/Game/Sim/*.cs` + spike logic + a `Main.cs` with
  `"<Editor>/Data/NetCoreRuntime/dotnet.exe" "<Editor>/Data/DotNetSdkRoslyn/csc.dll" -noconfig @build.rsp`, referencing
  every `NetCoreRuntime/shared/Microsoft.NETCore.App/6.0.21/System*.dll` (+ `netstandard.dll`, `mscorlib.dll`; skip
  `*Native*`, keep `System.Private.CoreLib.dll`), and write a `<out>.runtimeconfig.json` for net6.0. The paths have spaces:
  put every `-r:"..."` and source path in the `.rsp` file, quoted (on the command line they split). Set
  `CultureInfo.InvariantCulture` in `Main` (this machine prints `0,5`). Gotcha: CoreCLR and the Editor's Mono differ in
  float results and in speed (Mono was 3–4× slower on Dijkstra-heavy code), so tune in the harness but measure the
  budget in the Editor; same-runtime runs are bit-identical.
- **2026-10-29 · Python edits of C# files: always `encoding='utf-8'`.** Python's default on this machine is cp1252: a
  write with a non-cp1252 character (→, ≥) raises *after* `open(..., 'w')` truncated the file, leaving it empty.
  Write to a temp file and `os.replace` it. [verified]
- **2026-10-29 · Edit-mode renders to JPG with URP post-processing:** `cam.targetTexture = RenderTexture.GetTemporary(w,
  h, 24, ARGB32, sRGB)`, `cam.Render()`, `ReadPixels`, `EncodeToJPG` (`GrowthLabBuilder.Render`). Tonemapping, grade and
  SMAA are applied; no play mode needed. Long frame exports: chunk them into `script eval` calls under 60 s
  (`GrowthLabBuilder.Frames(from, to)`), about 1 s per frame with the AO bake. [verified]
- **2026-10-29 · The Game view size lands a few frames into play mode.** After `AgentGameView.SetSize(1179, 2556)` and
  `editor.playmode start`, `Start()` still saw the old 1198x702 Game view, so a camera fitted once in `Start` was framed
  for landscape. Refit when `cam.aspect` changes (PerfCheck does). Also, ProfilerRecorder render counters
  ("Batches Count", ...) read double in the Editor with the Scene view open, and 0 on some frames. Trust the device numbers. [verified]
- **2026-10-29 · Unity (Mono) and Tools/SimTests (.NET 8) don't give bit-identical floats for the sim.** The slice
  fingerprint (ints, rng states, ages to 2 decimals) matches in both, but hashes over raw float fields (food, wood, mood…)
  differ, with "R" text or with raw bits. So: never pin a float-derived hash in a test that runs in both; pin under
  `#if !UNITY_2017_1_OR_NEWER` (dotnet only) and compare same-runtime runs in Unity. Unity stays the authority. [verified]
- **2026-10-30 · "The referenced script (Unknown) on this Behaviour is missing!" on a component the builder just
  added.** The MonoBehaviour (`NightLampDriver`) lived in a file named after another class (`NightLamps.cs`), so Unity
  gave it no script asset and the scene saved `m_Script: {fileID: N}` with no guid. Every MonoBehaviour needs its own
  file named like the class. Check after a scene build: `grep -n "m_Script: {fileID: [0-9]*}$" <scene>.unity` must be
  empty. [verified]
- **2026-10-30 · Phone-size renders of the slice:** `AquariumCiv.EditorTools.SliceSceneBuilder.Shot(path, w, h, zoom,
  target, yaw, pitch)` renders the main camera (URP post included) to PNG in edit or play mode, with the `BoxCamera`
  refitted to that aspect, and restores the rig. [verified]
- **2026-10-29 · Tester: Slice look checks (#31).** [verified]
  - `SliceSceneBuilder.Shot(path, w, h, zoom, target, yaw, pitch)` renders any size/angle in edit mode without dirtying
    the scene; villagers are `HideFlags.DontSave`, so find them with `Resources.FindObjectsOfTypeAll<PegDollView>()`
    (`FindObjectsByType` returns 0) and aim close-ups at their positions.
  - `BoxCamera` reads `Touchscreen.current`/`Pointer.current` directly, so an `InputTestFixture` with the default update
    mode and `queueEventOnly: true` touches drives it (no manual pump or EnhancedTouch needed).
  - Lamp flicker is per-frame shader noise: sample pixel luminance from `ScreenCapture.CaptureScreenshotAsTexture()`
    after `WaitForEndOfFrame` across frames at fixed `NightLamps.DebugSetLevel` values instead of diffing whole
    screenshots (wind sway changes ~100k pixels per frame).
- **2026-10-29 · Bash tool: a long `python - <<'EOF'` heredoc full of apostrophes failed to parse** ("unexpected EOF
  while looking for matching `''") although the delimiter was quoted. Workaround: write the edit spec or script with the
  Write tool to the scratchpad and run it (`python script.py spec`). [workaround]
- **2026-10-30 · The Editor compiles scripts in Debug mode (`CompilationPipeline.codeOptimization` = Debug), so managed
  per-vertex loops are several times slower than in a player.** Measure Editor budgets with that in mind. What made the
  slice box's chunk rebuild fit (#33): AO with `RaycastCommand.ScheduleBatch` plus plain (non-Burst) `IJobParallelFor`
  jobs that build the commands and sum the hits (the rays were only ~1/4 of the cost; the managed loops around them were
  the rest), packed `long` dictionary keys instead of tuple keys, `List.ToArray()` before hot loops, distance fields on
  a 0.025 u grid instead of walking polylines per triangle, and `Parallel.For` over terrain row bands.
  `Color.linear` is a native call: `MeshBuilder.Linear` does the same in managed code so builders run on worker threads;
  `Quaternion.FromToRotation` worked inside jobs. [verified]
- **2026-10-30 · Profiling a private method from `script eval`:** call it by reflection
  (`typeof(T).GetMethod("Name", BindingFlags.NonPublic | BindingFlags.Instance).Invoke(obj, args)`), with a `Stopwatch`
  around each stage; out params come back in the `args` array. Build the result string with `+`, not `$"...\n"`, when
  the script is passed through `"$(cat file)"` (an escaped `\n` inside an interpolated string got mangled). [verified]
- **2026-10-30 · `VolumeProfile` built in code must add its components as sub-assets (#63).** `Post_Slice.asset` was
  committed with `components: [{fileID: 0} x5]`: `p.Add<T>(true)` creates the overrides in memory only, and they survive a
  domain reload but not an Editor restart or a player build, so a fresh checkout ran the slice with no tonemap, grade,
  vignette or bloom. `AssetDatabase.AddObjectToAsset(c, profile)` for each component before `SaveAssets` fixes it
  (`SliceSceneBuilder.Profile`). Check with `grep -c "" Post_Slice.asset` (about 190 lines, not 20). [verified]
- **2026-10-30 · After a mesh-builder or shader change, `BoxView.Rebuild()` before shots.** `SimLayoutSource.DebugPreview`
  reports "no chunk changed" when the layout hash is the same, so the old piece meshes stay. Call
  `UnityEngine.Object.FindAnyObjectByType<AquariumCiv.View.BoxView>().Rebuild()` first. [verified]
- **2026-10-30 · `script eval` takes no `using` lines** (top-level `using X;` is parsed as a using-statement and fails with
  "Identifier expected"): write fully qualified names. A sed pass over a script file does it:
  `sed -E 's/(^|[^A-Za-z0-9_.])(Vector3|Color)\b/\1UnityEngine.\2/g'`. This machine has no `python` (the Store stub) but
  has `perl`, which handles multi-line edits (`perl -0pi -e ...`) when a heredoc has no apostrophes. [verified]
- **2026-10-30 · `unity command test run` prints only the totals; failures are in `TestResults.xml`.** Read
  `%USERPROFILE%/AppData/LocalLow/Tommaso Ribaudo/Aquarium Civ/TestResults.xml` and grep `result="Failed"` with `-A12`
  (use `grep -a`). [verified]
- **2026-10-29 · Tester #63 camera-by-touch notes.** [verified]
  - `BoxCamera` takes `InputTestFixture` touches with the default update mode: `BeginTouch/MoveTouch/EndTouch(...,
    queueEventOnly: true)`, one step per frame, two ids for pinch/pan. The fixture leaves no `Mouse`, so `Touchscreen.current`
    is the only pointer. Several Game view sizes in one test: call `AgentGameView.SetSize` by reflection
    (`AppDomain.GetAssemblies()` → `AquariumCiv.EditorTools.AgentGameView`) and wait ~1 s; the yaw/pitch deltas then match.
  - Measure "ground under the fingers" with `BoxCameraMath.GroundPoint(cam.ScreenPointToRay(p), rig.target.y, ...)`.
  - The slice play mode rewrites `LocalLow/.../game/box.json`: copy it out before and back after.
  - Fire halo edge check: scan rows of a night close-up for a strong horizontal luminance step (PIL); the eye misses it in day shots.
- **2026-10-29 · Tester sim playtest without a UI (#24-#26 jobs/counts).** [verified]
  - Drive the live Slice box with `unity command script run --file Temp/agent/tester/X.cs --entry Type.Method --args '[...]'`
    (static methods using `GameClock.Instance.Sim`, `SimLayoutSource.DebugSkipYears/DebugNextEra`, `GameClock.DebugAway`); add
    `--result-only` and parse `.result` (use `python`, not `python3`, in Git Bash here). Offline audits: build
    `new SimCore(JsonUtility clone of GameClock.Instance.config, SimCore.NewWorld(seed, cfg))` for many seeds in one call.
  - IMGUI (the "dbg" panel) only shows in `UnityEngine.ScreenCapture.CaptureScreenshot`; `capture screenshot --view game`
    sometimes returns a tiny (299x648) image right after a Game view size change: shoot again.
  - A synchronous `test run --mode editor` can hang the Pipeline (every other command 504s "waiting for another command")
    when the Editor is unexpectedly in play mode ("This cannot be used during play mode" in RestoreSceneSetupTask, result
    0/0). Wait for it to end, make sure play mode is off, rerun with `--async_tests true` (234 tests, ~2.5 min).
  - Back up `%USERPROFILE%/AppData/LocalLow/Tommaso Ribaudo/Aquarium Civ/game/box.json(.bak)` before a live Slice run; delete
    them for a fresh camp, restore afterwards.

- **2026-10-29 · UI Toolkit panels are missing from Game-view screenshots** (like IMGUI). Capture with
  `UnityEngine.ScreenCapture.CaptureScreenshot(path)` from `unity command script run --file Temp/agent/x.cs --entry T.Run`
  (file path is relative to `AquariumCiv/`, then wait a second and read the PNG). The feedback sheet has to hide its own HUD for a frame before it
  captures, for the same reason. [verified]

- **2026-10-29 · UI Toolkit in `script eval` / HUD checks (#36).** [verified]
  - `script eval` doesn't pick up the `UQueryExtensions` extension methods: `root.Q("name")` fails to compile with
    "'VisualElement' does not contain a definition for 'Q'". Call it statically:
    `UnityEngine.UIElements.UQueryExtensions.Q(root, "name")`.
  - Open/close HUD sheets from eval with `GameHud.Instance.Open("settings"|"history"|"shaping")` / `CloseSheet()`, then
    `AgentGameView.Shot(name)`: the shot shows UI Toolkit (Game-view `capture screenshot` doesn't).
  - USS edits hot-reload in play mode after `AssetDatabase.Refresh()`; check with `resolvedStyle` before trusting a shot.
  - The Editor's Game view has no notch: `Screen.safeArea` is the full screen there, so safe-area handling is covered by
    `SafeInsetsTests` (EditMode) and needs a device or the Device Simulator to see.
- **2026-10-29 · Compile-check UnityEngine code (View, its tests) without the Editor.** [verified] Same csc as the sim
  loop above, but `-target:library` against `Editor/Data/NetStandard/ref/2.1.0/netstandard.dll`, every
  `Editor/Data/Managed/UnityEngine/*.dll`, and the project's own and package assemblies from
  `AquariumCiv/Library/ScriptAssemblies/` (`AquariumCiv.Sim/Game/Life`, `Unity.InputSystem`, `Unity.RenderPipelines.*.Runtime`,
  `Unity.Collections`, `Unity.Mathematics`; built by whichever branch the Editor last compiled, so only for assemblies you
  didn't change). Define `UNITY_EDITOR` for `#if` blocks. Tests also need `UnityEngine.TestRunner.dll`, the nunit from
  `Library/PackageCache/com.unity.ext.nunit*/net40/unity-custom/`, and `NetStandard/compat/2.1.0/shims/netfx/mscorlib.dll`
  (else every `[Test]` fails with CS0012 "Attribute ... mscorlib"). Paths with spaces go quoted in an `.rsp` file
  (Git Bash `/c/...` paths don't work inside it: use `C:/...`). Catches compile errors in seconds while another agent
  holds the Editor; it can't run the tests (no engine). Unity's compile is still the authority.
- **2026-10-29 · "Scene(s) modified externally" after a merge/checkout.** `dismiss-dialogs.ps1 -Click` leaves it as KNOWN but
  doesn't answer it. Copy the script, add `@{ Match = 'modified externally'; Button = 'Reload' }` to `$safe`, run the copy
  with `-Click`. After the reload an "Importing assets" progress window follows: poll `unity status` until ready. [verified]
- **2026-10-30 · Tester slice batch (#30/#38/#40) notes.** [verified]
  - A PlayMode fixture test that loads `Slice.unity` with `LoadSceneAsyncInPlayMode` gets no `GameHud` (its
    `AfterSceneLoad` bootstrap has already run): call `GameHud.Create()` in the test after the scene is up.
  - `script run --entry Drive.X --result-only` returns JSON: pipe it through `jq -r .result` (jq is installed via WinGet).
    `script eval --format json` puts the value at `.data.result.result`.
  - Doll motion audit without screenshots: a throwaway MonoBehaviour reading `PeopleView.dolls` (private dict, `Doll.pos`
    / `view` / `act`) by reflection every `LateUpdate` finds teleports (> 0.12 u in one frame), walk speeds and heaps.
- **2026-10-30 · Panel-fix notes (lane B).** [verified]
  - `unity command script run --args` wants a JSON array (`'["a1","x"]'`); string/int params are converted. A shell helper that builds it with `jq -R . | jq -sc .` works.
  - IMGUI debug panels now share `DebugDock` (View): one "dbg" toggle top left, tabs dbg/sim, rects in `UiInput.DebugBlocks` (camera ignores presses there, `GameHud` puts picking blockers `hud-debug-block0/1` over them), hidden while a HUD/Feedback sheet is open. Check blocking with `root.panel.Pick(...)` in `script eval` (hit name `hud-debug-block1`).
  - Scenes had no AudioListener (music silent, "no audio listeners" spam); added to every game/prototype scene's Main Camera and to `SliceSceneBuilder`.
- **2026-10-30 · Care/wipe play tests (#37).** [verified] `unity command test run --mode playmode --filter <Assembly>
  --filter_type assembly --async_tests true`, then `test status` (the `name` filter ran 0 tests). The start-up
  `RuntimeInitializeOnLoadMethod` bootstraps (HUD, CareView) only run for the first scene, so a play test that loads the
  Slice with `EditorSceneManager.LoadSceneAsyncInPlayMode` adds them by hand. A press over the open top of the box is not
  on glass: aim touch strokes with `CareView.GlassAt(screenPos)`. The first `unity recompile` often answers 400; retry.
  The play test backs up and restores `LocalLow/.../game/box.json` (and `.bak`, which the game falls back to).
- **2026-10-30 · Live town shots in play mode overwrite the dev save (#34).** `SimLayoutSource.DebugSkipYears` saves, so
  copy `%USERPROFILE%/AppData/LocalLow/Tommaso Ribaudo/Aquarium Civ/game/box.json` aside before entering play mode and
  copy it back after `editor.playmode stop`. After a long skip the glass is full of grime: `Sim.CleanAll()` before shots.
  There is no night lighting yet: `PeopleView.DebugSetHour(22)` leaves `NightLamps.Level` at 0, so night shots are
  `NightLamps.DebugSetLevel(1)` over the day light. Kit sheets of every town piece in edit mode:
  `AquariumCiv.EditorTools.TownKitShots.Sheet()` then `SliceSceneBuilder.Shot(...)`, `TownKitShots.Restore()`. [verified]
- **2026-10-30 · One PlayMode test class alone (#88).** Put `[Category("X")]` on the class and run
  `unity command test run --mode playmode --filter X --filter_type category --async_tests true`, then poll `test status
  --format json` until `"status": "completed"`. Runs only that class (the assembly filter would also run the other
  InputTestFixture classes). `scene save` before the run writes a noise-only `lastBuildInfo` change into Slice.unity:
  leave it out of the commit. [verified]
- **2026-10-30 · `dismiss-dialogs.ps1 -Click` now answers "The open scene(s) have been modified externally" with Reload
  (#89).** Before, the "have been modified" rule matched it too (case-insensitive) and looked for a Cancel button that
  this dialog doesn't have, so it stayed KNOWN and blocked recompiles. After a checkout/merge, disk holds what git holds.
  [verified]
- **2026-10-30 · Downloading Kenney packs from the shell (#96).** The site's Download button calls
  `https://kenney.nl/download-link/<hex of "assets/<slug>">` (JSON `{"url": ...}`, a signed short-lived link). From bash:
  `id=$(printf "assets/interface-sounds" | xxd -p | tr -d '\n')`; GET the asset page once with a cookie jar
  (`-c ck.txt`, a browser User-Agent, `-e <page>` referer); GET the download-link with the same cookies; strip the `\/`
  escapes (`tr -d '\\'`); GET the url → the zip. Extract into a fresh temp dir outside the repo, copy only the clips used.
  OpenGameArt files are plain links (`/sites/default/files/...`); check the page's `license-name` says CC0. ffmpeg (winget
  Gyan.FFmpeg, on PATH) converts to mono .ogg and makes crossfade loops. [verified]

- **2026-10-30 · Shelf views pull the camera past the far plane; PlayMode filters; no tests run from `unity test` with the Editor open.** [verified, #93]
  - `BoxCamera` sits `FitDistance() * zoom` away (about 50 units at zoom 1). The Slice camera's far plane is 120, so a
    zoom above about 2.3 shows only the backdrop vignette. `BoxCompleteController.Start` raises the far plane to 420.
  - `unity command test run --mode PlayMode --filter BoxComplete` ran 0 tests; the fully qualified class name
    (`--filter AquariumCiv.View.PlayTests.BoxCompletePlayTests --async_tests true`) ran them. Check `test list --mode PlayMode`.
  - A new `RuntimeInitializeOnLoadMethod(AfterSceneLoad)` component is not created when a test loads the scene with
    `LoadSceneAsyncInPlayMode` (the bootstrap ran earlier): tests call `X.Create()` when `Instance` is null.
  - The camera looks from -z (front of the box = -z). Anything meant to face the player (plate, plinths) goes at -z.
  - A "finished" state that stays set on a pure-C# director (`Phase.Finished`) re-fires a per-frame `Finish()`: guard with a flag.
- **2026-10-30 · Tester batch 2 notes (slice moments, box complete).** [verified]
  - One throwaway `InputTestFixture` class per `[Category]` (one test each) runs alone with `test run --mode playmode
    --filter <Cat> --filter_type category --async_tests true`; four classes can share an abstract harness base class.
  - Kill-like interruption in play mode: invoke every MonoBehaviour's `OnApplicationPause(true)` by reflection (GameClock
    saves), then `LoadSceneAsyncInPlayMode` the Slice again and re-add the bootstraps (GameHud, MomentPlayer,
    BoxCompleteController, CareView, GlassVoice, TimeLapseView.Ensure). The relaunch reads the saved box.json.
  - A UI audit that walks every `UIDocument` root (shown Buttons/Labels → screen rects, overlaps) logged per screenshot
    catches stuck bubbles and overlapping banners that the eye misses on a contact sheet.
  - Contact sheets: `ffmpeg -i a.png -i b.png ... -filter_complex "[0]scale=440:-1[s0];...;[s0][s1]...hstack=inputs=N"`.
  - The debug "belief stage" cheat can't go below the stage the found relics give (`DebugSetBelief(0..1)` reads back 2
    after two relics): test early-stage knocks on a fresh box.
  - Restoring the dev save: `rm -rf "$G"/*` is blocked by the safety check; copy the backup back with literal paths and
    delete only the stills your run added.
- **2026-10-30 · Tester batch 2 fixes (lane B).** [verified]
  - `unity command test run --filter "A;B" --filter_type assembly` ran **0 tests**: one assembly per run (a small loop
    that waits for `ready`, starts `--async_tests true`, polls `test status` until `completed`).
  - `unity status --project-path F:\GameDev\AquariumCiv` from Git Bash said "no instances" (the backslashes); run it
    from `F:/GameDev/AquariumCiv` without `--project-path` instead.
  - Prove a regression test catches the bug: disable the fix with a marked `if (false && ...)` line, recompile, run the
    test by name (`--filter <TestName>`, no filter_type), expect red, restore. Caught that an override-only fix passed
    a test whose real trigger was the view day turning at midnight.
  - `PeopleView.DebugSetHour` calls `Tick(0)`, and `dt <= 0` snaps every doll to its plan: never use it from game code
    mid-play (moments used it for their light). `PeopleView.SetHourGently` moves the clock and lets the dolls walk.
- **2026-10-30 · Waiting on async test runs from Bash (#39).** A foreground `sleep N; check` is blocked by the harness
  and a long poll loop gets moved to the background after 180 s. Run the poll loop with `run_in_background` (or wait
  for it with `until grep -q "== Done" <output file>; do sleep 5; done` in a background Bash) and read the output file
  when the notification lands. UI Toolkit tip from the same work: a header row inside a `max-height` sheet shrinks and
  overlaps unless it has `flexShrink = 0`, and a label column next to buttons only wraps with `flexBasis = 0` +
  `minWidth = 0`. [verified]
- **2026-10-30 · `unity test` (top-level) refuses while the Editor is open; use `unity command test run --mode playmode --filter <name> --async_tests true`, then poll `unity command test status`.** A bare `unity command test run` (no filter) ran all 811 EditMode tests and blocked every other command for minutes (the client timeout does not cancel it; `test cancel` itself waits). Always pass `--filter`. `ShapingView.GroundPoint` marched only 30 units: the default camera is ~50 away, so no ground tap worked at the default framing until the step was doubled (#94). [verified]
- **2026-10-30 · ShapingPlay flaked on "the people's answer is staged in the world"; pin a play test's world with
  `GameClock.DebugNextSeed`.** [verified] About 1 run in 3 failed (`e.moment` null, a different tool each run, before and
  after #96). `LifePlanner.StartShapingAnswer` gave null when nobody could walk to the gift in half the come-over beat: in
  a 3-year camp the 3-5 people are often all in the woods or at the fire, 7-13 s of walking from a gift on open ground
  (about 1 gift in 15 by day, worse near midday because the beats are spread evenly in view hours and the slow midday hour
  squeezes the come-over). Fixed in Life: by day the answer stretches (50-90 s, the late way) until someone comes over at
  the walking pace (`LifeShapingAnswerTests.ByDaySomeoneAlwaysComesToAFarGift`). After ~20:00 nobody is up and nothing is
  staged (by design for now). Found with a dotnet probe in `Tools/SimTests` (a probe `.cs` in a `<Compile Include>`,
  40 seeds × view hours, private planner state by reflection; deleted after): seconds instead of 5-minute play runs.
  `GameClock.DebugNextSeed = <seed>` before loading the Slice makes the next new world use that seed once (reset it in the
  test's Close); ShapingPlay pins 1234. Don't move the view clock back mid-test with `PeopleView.SetHourGently`: dolls glide
  up to 0.26 u in a frame and trip the doll-jump audit. MomentPlay/BoxComplete passed every run here.
- **2026-10-30 · Play tests' taps on UI buttons fail at random when the Editor isn't the foreground window.** [verified]
  "a tap on Watch starts the moment", "a tap on Finish", "the Clean button switches clean mode on", CameraMode's pill:
  all passed with Unity in front and failed while another app (a browser) was in front. UI Toolkit's
  `DefaultEventSystem` drops pointer events on Windows/macOS while `!Application.isFocused` unless
  `DefaultEventSystem.IsEditorRemoteConnected()` says Unity Remote is attached (read from its IL by reflection in
  `script eval`). The Input System side was already handled (`backgroundBehavior = IgnoreFocus`). Fix: every game play
  test calls `GameUiPanel.AcceptInputUnfocused(true)` in its Open (sets that internal `Func<bool>` to true, Editor only;
  play mode's domain reload resets it). Also: an edit made from a script was not picked up by `unity recompile` once
  (the dll in `Library/ScriptAssemblies` kept the old test); check with `script eval` reflection on the type and
  `ImportAsset(path, ForceUpdate)` + recompile when it's stale.
- **2026-10-30 · Checking sound without ears (#96).** In the Editor `AudioDirector.LogPlays` is on: every cue played logs
  `[Audio] <cue>: <clip> vol .. pitch ..` and every buzz `[Haptic] <kind>`. `AudioDirector.Status()` (script eval, or
  the Sound section of the dbg panel) shows the settings, bus gains, duck and the five ambience levels;
  `AudioDirector.Instance.Recent` / `.MomentLog` list what played. `DebugCheckClips()` lists CueLibrary clips that don't
  load. Play tests that load the Slice by hand call `AudioDirector.Ensure()` (the bootstrap ran for the first scene
  only). Long clips (ambience, the flute tag) are set to Compressed In Memory / Vorbis 0.6 / mono in their .meta. [verified]
- **2026-10-30 · Time-lapse hitches were GC pauses; `test status` lies after a timed-out `test run`.** [verified]
  - A chunk build took 12 ms, but about 1 step in 80 took 45-75 ms: `BoxView.lastRefreshInfo` now ends in `gc N`, and every slow
    step had `gc 1`. Splitting steps across frames alone gave 56 ms and pacing the sweep per frame didn't help (worker-thread
    allocation isn't sliced by the incremental GC). The fix was to stop making the garbage: `MeshBuilder.Rent` / `Free` /
    `AppendFree` keep list capacity (seeds and draw order unchanged, so the looks are the same). Sweep max 75 -> 23 ms.
  - `unity command test run --timeout 60` can answer 504 while the import before play mode runs (1-2 min here). `test status`
    then returns the **previous** run as `completed`, with its own counts. Pass `--timeout 170` and trust `completed` only
    after seeing `running`. JSON sits at `.data.result` (`status`, `summary`, `results[]` with `FullName`, `Status`, `Message`).
  - `unity recompile` can answer "timed out after 30000ms" or "no instances" during a reload: wait for `ready`, run it again.
  - A sed insert (`/pat/{n;r file}`) that looks silent may have worked: grep for the new text before inserting again.
- **2026-10-30 · Agent shell on Windows: `python3` is a Store stub, and a long Bash call dies.** [verified]
  - `python3` only prints "Python was not found"; use `py -3`. A Bash command of a few tens of KB fails with `ENAMETOOLONG: name too long, uv_spawn` and nothing in it runs: write big files with the Write tool, then run a short command.
- **2026-10-30 · Tester batch 3 notes (one continuous session).** [verified]
  - A play test that loads the Slice by hand must add **every** bootstrap, `FirstRunView` and `BoxCompleteController` too. ShapingPlay leaves them out, which hid a real bug (`FirstRunView.Update` runs `EndRun` every frame once a run is over and clears the shaping tool).
  - `test run --async_tests true` can show `running` for about 5 minutes before the first log line (import, then play mode); check `Run started` and `Loaded scene` in Editor.log before calling it stuck. "Run started: 50 test(s)" is the assembly's total; the category filter still runs 1.
  - After `editor.playmode start`, `script eval` can answer 504 for a minute (reload ~50 s) and then see `frameCount` 1. Retry; don't trust the first read.
  - To see buildings up close, pitch 60 or more: at pitch 28 close-ups show only the front pane's haze.
  - A `Safe(tag, coroutine)` wrapper (a stack of enumerators, `try` around `MoveNext`) lets one long `[UnityTest]` log a failed step and go on; a per-screenshot UI audit (every shown text rect, overlaps) finds covered toasts the eye misses.
- **2026-10-30 · The "glass haze" was leaked boxes, Editor only (tester batch 3).** [verified] `BoxView` builds its `Generated` root with `HideFlags.DontSave` and `[ExecuteAlways]`. DontSave objects outlive a scene unload and a domain reload: at the play-mode switch a deferred `Destroy` never ran, and the root stayed parentless and sceneless, still rendering. Its land meshes die (they show as null) but the panes use the built-in Cube, so each leak added four more 5 % panes. 81 roots = 1 - 0.95^81 = 98 % opaque: land and grime hidden, wipes changing 3 levels of RGB, in every Editor screenshot and play session. A device build never had it. Find them with `Resources.FindObjectsOfTypeAll<Transform>()` (`FindObjectsByType` doesn't list them): parent null, `scene.IsValid()` false. `BoxView.OnEnable` now sweeps them (`OrphanRoots`), edit-built roots go with `DestroyImmediate`, and play-mode roots carry no flag. Lesson: when a look can't be explained by the shader's numbers, disable the renderer and see if the look goes; and judge look from a shot with one pane count, not from the material.
  - The same Editor had 4780 meshes and 180 `Code-based tests runner` objects; a domain reload took ~110 s and entering play mode ~4 min. Restart the Editor if it gets that slow.
  - `Temp/agent` shots from before this fix show the wrong glass: don't use them as a reference for the look.
- **2026-10-30 · Tester batch 3 fixes (lane B).** [verified]
  - A Git Bash `nohup x &` keeps running after the tool call ends, while `pgrep` and `ps` here don't show it: a monitor said "queue gone" and a second queue ran next to it (both started the same class, and a real-looking failure came out of that). `all.log` turning "binary" (NUL gap from a second writer) was the giveaway. Find them with `Get-CimInstance Win32_Process -Filter "Name='bash.exe'"` and match `CommandLine`. Start queues with the tool's `run_in_background` only.
  - `FirstRunPlayTests` has no `[Category]`: `--filter FirstRunPlay --filter_type category` runs **0 tests** and reports completed. Check `total` isn't 0, and use the full class name.
  - `dismiss-dialogs.ps1` reports "UNKNOWN ... 'Hold on... (busy for 01:40)'" and "'Running managed callbacks'" during a reload: those are progress bars, not dialogs.
  - Per-item commits from one working tree: `git diff -U0 -- file`, keep the hunks matching a keyword, `git apply --cached --unidiff-zero`. Check no commit leaves a name defined in a later one.
  - Editing a heredoc with an apostrophe in a multi-line `python - <<'EOF'` failed in the tool's shell ("unexpected EOF"): write the script with the Write tool instead.
  - ShowMePlay and PersonCardPlay built a random world each run and failed a different test each time ("and it showed", "the card's Pin pins them", "doll N didn't jump"). They pin seed 1234 now, like ShapingPlay and CameraModePlay; 2+ clean runs since. The "didn't jump" audit compares two samples about a second apart, so a walk during a hitch can trip it: read it as a coarse check.
  - The "pitch 60 or more" tip in the tester batch 3 notes came from the leaked panes: close-ups read at any pitch now.
- **2026-10-30 · PlayTestBase, the smoke test, leak checks.** New play tests derive from `PlayTestBase` (`Assets/Game/View/PlayTests/`): `OpenSlice(w, h, seed, freshSave, skipFirstRun)` / `CloseSlice()`, unfocused input, a sandboxed save (2026-10-31), touch helpers, `errors`, and `Bootstraps.All()` (every `AfterSceneLoad` bootstrap in the `AquariumCiv.*` assemblies, by reflection, plus the time-lapse). Its teardown runs `LeakCheck.AssertClean()`. Whole-slice check on every Editor ticket: `unity command test run --mode playmode --filter SmokePlay --filter_type category --async_tests true` (about 100 s; fails on any console error). Audio, Telemetry and the other older classes keep their own `Open` for now (special save handling). [verified]
- **2026-10-30 · Leaked dolls look like props with nobody holding them.** A DontSave root that outlives its scene loses every non-DontSave mesh (doll body and arms) but keeps `PegDoll.PropMesh` (DontSave, shared): tester batch 3's "red discs and axe-like sticks" (K_b2) were the baskets, hoes and axes of the standing villagers in the 81 leaked `Generated` roots. Proved by planting a doll under a DontSave root and reopening the scene: `Body:NONE ArmL:NONE ArmR:NONE Prop_Hoe:mesh`. Only ever in the Editor. To see sceneless objects: `Resources.FindObjectsOfTypeAll<Transform>()`; `FindObjectsByType` skips hidden/DontSave ones. In play mode a DontSave object survives a Single scene load with a valid scene, so a sceneless orphan can only be planted in edit mode. [verified]
- **2026-10-30 · `test status` right after `test run --async_tests true` can still show the previous run as `completed`.** Wait ~25 s before the first read, and check the total matches what you started. Worker bash heredocs with apostrophes in C# failed to parse here (`unexpected EOF`): write such files with the Write tool, or use a quoted delimiter that isn't `EOF`. [verified]
- **2026-10-30 · `SliceSceneBuilder.Shot` in play mode paints the glass magenta (#65).** [verified] Cause not chased: the shader and materials report fine and the Game view is clean. In play mode take shots from the Game view: set the rig (`BoxCamera.target/zoom`, `Apply()`) in one eval, then `unity command screenshot --view game --output <abs path>` (two calls per shot, about 4 s). `FireLooks.Active` and other debug statics survive leaving play mode here (no domain reload), so tests must not assert a debug static's live value.
- **2026-10-30 · A restart empties `Temp/agent`; a run started during a reload never starts.** [verified]
  - `mkdir -p AquariumCiv/Temp/agent` before redirecting into it. After `unity recompile`, a `test run` sent at once can fail with `PIPELINE_UNREACHABLE`: `test status` then shows the **previous** run as `completed`. Check the start call's `"success"` and the test count.

- **2026-10-31 · `test run` right after an edit + `unity recompile` can run the OLD code once** (a debug `Debug.Log` added to a
  test did not show on the first run, only on the second). When a play test result does not match what you just changed, run
  it a second time before debugging. `--filter_type class` matches nothing: use `category` (the `[Category]` of the fixture).
  A play-test tap right after something changes the panel's layout (a caption card closing) can miss the button: wait 3-4
  frames before touching. [verified, #79]
- **2026-10-31 · Editor quit via `EditorApplication.delayCall += Exit` never happened** (restart-editor.sh timed out after 150 s, Editor
  responsive and idle). Calling `EditorApplication.Exit(0)` directly inside the eval works: the Editor quits and the CLI returns
  "Invalid response format from Pipeline server", which is expected. restart-editor.sh now does this and ignores that error.
  A restart plus recompile of new files takes about 5+ min on this machine. [verified, #98]
- **2026-10-31 · Local mobile builds from the Pipeline (#98).** [verified] `script eval --code "return AquariumCiv.EditorTools.SliceBuild.Android();" --detach`
  (also `.Ios()`); the call returns a job id at once and the Editor builds on (status stays `ready`; watch `Editor.log`, the
  `[n/1610]` IL2CPP lines). Android arm64 about 7 min, iOS Xcode project about 6 min on this machine. Afterwards the active
  target is Android/iOS: switch back with `SwitchActiveBuildTarget(Standalone, StandaloneWindows64)` and `git checkout` the
  URP assets under `Assets/Settings` and `ProjectSettings.asset`. `unity job` has no `get`/`list` here. Foreground `sleep`
  followed by another command is blocked; `ping -n N 127.0.0.1 >/dev/null` is a wait that works.

- **2026-10-31 · An Editor restart empties `AquariumCiv/Temp/`, including `Temp/agent/`.** Tester run 4's screenshots vanished when the next agent ran `restart-editor.sh`. Copy anything worth keeping out of `Temp/` before a restart. [verified]
- **2026-10-31 · Tester run 4 notes.** [verified]
  - Since the leak fix the Editor runs at about 100 fps, so a play test that waits a number of frames for something timed in seconds now fails: `CarePlay.FullCleanByTouch` waits 120 frames for the sun (about 2.6 s to recover), and `CameraModeTests.PhotoHides...` reaches its last tap 0.08 s after entering camera mode, inside the HUD's 0.15 s guard (a 0.3 s gap passes). Wait in seconds.
  - A queue script (wait for `ready`, `test run --async_tests true --timeout 170`, poll `test status`, stop when `results[0].FullName` holds the filter) with `run_in_background` ran 11 classes hands-free. `ping -n N 127.0.0.1` is the foreground wait.
  - PlayTestBase's restore did not hold: after a run `box.json` was the last test's box (seed 4243, written at the end of the test). Fixed the same day, see the entry below.
  - UI audit: walk every `UIDocument`, log each shown TextElement's rect and flag overlaps and `MeasureTextSize` overflow. An overlap in the audit can be an element hidden *under* a sheet: check it against the shot (the HUD toast sits behind sheets).
  - A URP asset upgrade rewrites `Assets/Settings/Mobile_RPAsset.asset` during test runs (version 12 to 13): noise, `git checkout` it.
- **2026-10-31 · Active Input Handling is Both (`activeInputHandler: 2`); the debug long-press reads `Pointer.current`.** [verified in the Editor; not on a device]
  - With Input System only, `OnGUI` gets no input events in a player (Input System doc `use-imgui-alongside-input-system.md`), so the IMGUI debug panels would draw but no button would work, and a long-press read from `Event.current` would never fire. The Editor hides this: IMGUI gets input there either way.
  - Fix: Both, set through `Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings")` + `SerializedObject` (a one-line diff), then `Tools/restart-editor.sh`. The long-press moved to `DebugDock.WatchCorner()`, called from `SliceDebugPanel.Update`. Cost: Unity processes input twice (small), and every Editor start logs "This project uses Input Manager, which is marked for deprecation": expected, ignore it. If the IMGUI panels ever go, return to Input System only.
  - UI Toolkit stays on the Input System path under Both: touch, wipe and camera suites pass. `DebugDockLockTests.TheDebugPanelsHaveLegacyInputInAPlayer` fails if someone switches back while the panels are IMGUI.
- **2026-10-31 · Play tests have their own save folder.** The backup/restore in PlayTestBase could not hold: the GameClock outlives `CloseSlice`, so its autosave, focus and quit saves (the last one as play mode ends) wrote the test box over the restored save, and the `.bak` rotated with it; a dead run also left the next run copying a test box over its own backup. Now `SaveSandbox` (`[SetUpFixture]` in `AquariumCiv.View.PlayTests`) sets `GameClock.SaveFolderOverride` to `Temp/agent/playtest-save` for the run, a clock reads the path once at Awake, and telemetry follows the save folder. Tests use `GameClock.DefaultSavePath`, never `persistentDataPath`. `game/stills` still gets test files (`EraStills.Folder`), and `TimeLapseSnapshot.Folder` has the same hard-coded path. [verified]
- **2026-10-31 · `test run --mode playmode` without `--async_tests true` returns at once** with `success: true`, total 0 and an `error` inside the result ("cannot run synchronously over HTTP"). The exit code is 0: read the summary. [verified]
- 2026-10-31 · **`[Explicit]` tests through the Pipeline.** `test run` skips them with no error, and reports `0/0 passed`, unless you pass `--include_explicit true`. Even with it, a synchronous run still gave 0/0 for category filters; `--async_tests true` ran them (`UiCaptureTour`, 15/15 by category `UiCapture`, about 5 minutes). Cause of the synchronous 0/0 unknown. `test list` shows Explicit tests either way. `Temp/agent` doesn't exist after an Editor restart: `mkdir -p` before writing there. [verified]
- 2026-10-31 · **#164 UI spike notes.** [verified]
  - A `test cancel` during a failed compile left the Editor in play mode; the next run died with "This cannot be used during play mode" and stayed `running` forever. Check `EditorApplication.isPlaying`, set it false, delete `Assets/InitTestScene*` before the rerun.
  - The bash tool failed on long heredocs ("unexpected EOF while looking for matching '"). Write the script with Write, then run it.
  - A play test can import its own throwaway assets: `File.WriteAllText` + `AssetDatabase.ImportAsset(..., ForceSynchronousImport)` in `[OneTimeSetUp]`, `DeleteAsset` in `[OneTimeTearDown]`. Import errors need `LogAssert.ignoreFailingMessages = true` there. A cancelled run leaves the folder behind.
  - A new shader or UI Shader Graph shows **cyan** until it compiles: wait for `!ShaderUtil.anythingCompiling` before a screenshot.
  - `.row` and other class names in `Game.uss` reach any panel on GamePanel through the theme: prefix spike classes.
  - Custom UITK filter: include `UnityUIEFilter.cginc`, take input from `FilterVertexInput`. `_MainTex_TexelSize` gave no usable offset, `abs(ddx(uv)) + abs(ddy(uv))` did. A `.shadergraph` is plain JSON objects split by blank lines, and can be built from `UITKBasicTemplate.shadergraph`. **Element Layout UV came out 0** in a hand-built graph; the plain UV node gave 0..1 across the element.
  - A `[SetUpFixture]` stops at its assembly: a play test in its own asmdef needs its own `GameClock.SaveFolderOverride`, or `OpenSlice` deletes the real save.
- 2026-10-31 · **#178 frost test notes.** [verified]
  - Play mode stays on `PC_RPAsset`. `QualitySettings.SetQualityLevel(0, true)` reports level 0 and even `QualitySettings.renderPipeline = Mobile` leaves `GraphicsSettings.currentRenderPipeline` on PC, in a play test, set before or after the scene load, and setting level 0 in edit mode first doesn't carry into the run. Edit mode swaps fine. Cause not chased. A test can't cover Mobile_Renderer this way: pin `UniversalRenderPipeline.asset.renderScale = 0.8f` for the setting that matters and restore it. Loading the Mobile asset dirties `Mobile_RPAsset.asset`, and a quality change dirties `QualitySettings.asset` (a serialization upgrade): `git checkout` both.
  - `unity recompile --project-path F:\GameDev\AquariumCiv` in Bash lost its backslashes ("F:GameDevAquariumCiv isn't a Unity project"). Use `F:/GameDev/AquariumCiv`. `unity status --timeout` needs `--until-ready`.
  - Running `restart-editor.sh` with output into `Temp/agent/` fails: the Editor start empties `Temp/`, log included.
  - A `filter` on an element running off the screen edge left a light band as wide as the overrun along one side. Keep filtered elements on screen. A blur also fades to transparent at the copy's edge, so what's under the sheet shows through there: give the sheet an opaque colour under the blur.
  - Label `white-space` from `Game.uss` didn't reach a code-built label in an absolute parent: set `WhiteSpace.Normal` in code.
  - No game code sets `Application.targetFrameRate`, so phones run at the default 30.
- **2026-10-31 · UI Toolkit over the tank, what CSS mocks hide (#107 hero).** [verified, Editor] The project is Linear, so the panel blends in linear light. Dark translucent over light comes out paler than CSS (40 % dots read as 31 %, a 20 % shadow almost vanishes), text reads 7 to 16 % thinner, and frost over black is 210, not 175. `PanelSettings.forceGammaRendering` does nothing on an overlay panel. A 0.3 px text outline in the text's own colour restores the weight. `<line-height=135%>` is a percent of the font's line, not its size: use a px tag. A blur fades at its element's edge: a sharp copy of the same texture under it removes the light band, with no extra pass. A TTF works directly in `-unity-font-definition`, and through `var()`. To compare with a mock, render its CSS in headless Chrome (`--force-device-scale-factor=3`, `--virtual-time-budget=3000`) over a frame the game saved, with the same fonts; an element lifted out of the board loses the board's `font-family`. Right after `unity recompile`, "No Pipeline instance" for a few seconds is the domain reload, not a failure. Details: docs/design/ui/hero/README.md.
- **2026-10-31 · #108 Keeper's Glass notes.** [verified, Editor]
  - An element with children doesn't measure its own text: a `Button` with any child (even absolute) collapses to its min-width and the text spills out. `GlassButton.Mark` adds an invisible `Label` twin to hold the width; change its words with `Say`.
  - Children paint over a `TextElement`'s own text. `GlassToggle` keeps `text` for tests, makes it transparent and draws a child label on top.
  - `RemoveFromClassList(Button.ussClassName)` in a control's constructor drops the theme's hover and border rules, so one USS class set owns every state.
  - `SVGImporter` defaults to `SVGType.VectorImage` here; the enum has no `UIToolkit`. Icon SVGs need an explicit white stroke, drawn as `stroke="#FFFFFF"`.
  - `FontAsset.CreateFontAsset` then `AddObjectToAsset` for material and atlas makes a small asset (`Tools`: `AquariumCiv.EditorTools.GlassAssets.Run()`). Dynamic, `clearDynamicDataOnBuild` on.
  - `AssetDatabase.MoveAsset` needs the target folder imported: run `AssetDatabase.Refresh()` first, or it fails with "Could not find parent directory GUID".
  - A dynamic font asset grows to 1024² at runtime and the Editor saves that as 2 MB of hex in the `.asset`. `GlassFontGuard` skips those saves during play and empties the assets outside it, so they stay out of git.
  - Atlas padding 9 at sampling 90 with `-unity-text-outline-width: 0.3px` drew thin dashes over `n` and `m` in bold text (a neighbouring glyph in the atlas). Padding 18 cleared them. Look at zoomed crops: at phone size it reads as dirt on the type.
  - Bash heredocs passed through the tool lost backslashes and broke on apostrophes. Write a script with the Write tool and run that.
  - `Write` overwrites silently: `GlassPlayTests.cs` was already the tank's tests. Check a new file's name with Glob first. A `Write` result saying "updated" instead of "created" is the sign.
  - `test run --filter_type class` matches nothing (0/0): the types are `testName`, `assembly`, `category`.
  - Tests set `GlassMotion.Instant` through `GameUiPanel.AcceptInputUnfocused(true)`: a tap goes to where a control is, and a sheet on its way up would take it at the wrong spot. A test of real motion sets it false.
  - A hit area larger than the drawn piece takes two things: `Panel.Pick` tests the element's bounding box first (so a clear absolute child past the edges has to widen it, picking Ignore is fine), and `Clickable` fires only if the finger lifts inside `ContainsPoint` (so override that too). `worldBoundingBox` is internal. `GlassReach` does both. `TextElement.text` is virtual: `GlassButton` overrides it to keep the text's measuring twin in step.
  - `hud-top--away` used to follow the first run on the half-second text refresh, so for up to 0.5 s after `DebugSkipAll` the top row was `display: none` and a test's tap at its `ScreenCenter` landed nowhere. Anything that gates a control follows state every frame, not on a text timer.
- **2026-10-31 · Background runner scripts outlive `TaskStop` on Windows (#108 tester).** `TaskStop` ended the task but left the Git Bash child running, so an old `runcat.sh` kept starting `test run`s, and the next run died with "Playmode tests were aborted because the player was stopped" with `test status` stuck on `running`. Find them with `Get-CimInstance Win32_Process | ? CommandLine -match <script>` and `Stop-Process` them before rerunning. [verified]
- **2026-10-31 · `test status` can stay `running` after a run is over (bundle 142-150-152-148-97-166).** [verified] Back-to-back EditMode runs: `TestResults.xml` held the finished run and the Editor was idle (`isPlaying` and `isCompiling` false), but the Pipeline's `TestResultCollector` never logged `Run finished` for it (an earlier log line reads "Ignoring duplicate RunFinished"), so `test status` said `running` until `test cancel`. Before calling a run stuck, compare `Saving results` in Editor.log with the results file; then `test cancel`, `console clear`, next run. A `test run` right after `unity recompile` can also fail with "domain reload is in progress": read the result of the call, it does not retry.
- **2026-10-31 · `gh issue view <n> --comments` prints only the comments when piped; read the body with `--json title,body`. `unity recompile` returns before the domain reload ends, so a `test run` right after it can fail to connect: check `unity status` shows `ready` first.** Bash heredocs with apostrophes in a long compound command can also fail to parse: put a long edit script in a file. [verified]
- **2026-11-01 · #170: three small things.** [verified] A `TextMesh`'s colour is a vertex colour: in a Linear project it isn't converted, so a dark brown reads as grey (use `.linear`). A centred `Label` in an `align-items: center` column measures its own width, so a line that only just fits wraps its last word while the parent stays one line tall: `align-self: stretch` on the label. Editing many C# files from Bash: a Python heredoc with apostrophes fails to parse in the shell, so write the script with the Write tool and run it.
- **2026-11-01 · #95, #97: notifications package, sliders in a sheet, mobile compile check.** [verified] `unity command package add --identifier com.unity.mobile.notifications@2.5.0 --confirm true` works (async: the Pipeline drops for about a minute during the reload, then `package status` says `completed`). The package asks for iOS permission at launch by default: `NotificationSettings.iOSSettings.RequestAuthorizationOnAppLaunch = false` is set in `ProjectSettings/NotificationsSettings.asset`, keep it off, the ask belongs to the first era moment. `PlayerBuildInterface.CompilePlayerScripts(new ScriptCompilationSettings { target = BuildTarget.iOS, group = BuildTargetGroup.iOS }, "Temp/agent/x")` through `script eval_file` compiles the `#if UNITY_IOS` code without switching the target (35 s for iOS and Android together): use it to check platform code. A `ScrollView` takes touch moves from a slider inside it, so `GlassScroll` hands a press on a `GlassSlider` over before its view sees it. An inline `style.display` beats any USS class, so a row that a class must fold can't also be shown with `style.display = Flex`.

- **2026-11-01 · `test run --mode edit` reports `0/0 passed` with no error.** The Pipeline's editor mode is `--mode editor` (and `playmode`, though `play` works); `test list` says so, `test run` doesn't. A synchronous `test run` also leaves `test status` on the previous run: read the failures from `test run --format json` (`Summary`, `Results`). `/tmp` in Git Bash isn't Python's `/tmp` on this machine: write JSON to the scratchpad. [verified, #77/#80]
- **2026-11-01 · A captured pointer's events go only to the capturer: a `PointerUpEvent` trickle-down on an ancestor never sees the lift of a tap on a `Button`.** `Clickable` captures on press, and from there the lift is dispatched to the button alone. To learn where a tap landed from a parent, read the `PointerDownEvent` (trickle-down), which happens before the capture (`GlassSheet`, tester run 5's double tap). `Panel.Pick` on a clear full-panel child hits it, but `GameUiPanel.Over(root, p)` then says false for every layer, so anything that eats taps also has to tell `UiInput` or the world still takes them (`GlassTapGuard`). [verified]
- **2026-11-01 · People bundle notes.** [verified] `AquariumCiv.View.Tests` must run with `--async_tests true`: a synchronous `test run` dies with "socket hang up" part way (a test in it reloads the domain), and the second call answers `PIPELINE_UNREACHABLE`. `AquariumCiv.Life.Tests` takes 6.5 min of Editor time with no line in Editor.log, and `dismiss-dialogs.ps1` lists its "Hold on" bar as UNKNOWN: compare `TestResults.xml`'s time before calling it stuck. `PeopleView.Activities` refreshes every 0.2 s (`replanSeconds`): after a planner change wait that long, not a few frames, before reading what someone is doing. `consoleErrors` in `console get`'s `groundTruth` keeps counting a fixed compile error until `console clear`.
- **2026-11-01 · Tester run 6 notes.** [verified] `ShowMeUI` is DontSave: find its `UIDocument` with `Resources.FindObjectsOfTypeAll<UIDocument>()`; `FindObjectsByType` and `GetComponentInChildren` both missed it, so every bubble read as "none". A town has no fire or stash piece (`PeopleView.solids` is empty from the Village on, seed 1234): a walk audit there passes without testing anything, so log the solid count. A throwaway audit that waits between samples must clear its last positions, or each wait reads as a teleport. In a test asmdef that references `AquariumCiv.View.PlayTests`, deriving from `PlayTestBase` works; it needs its own `[SetUpFixture]` for `SaveFolderOverride`. `cat > file` with no input hangs a Bash call until its timeout.
- **2026-11-01 · A namespace called `AquariumCiv.Light` hides `UnityEngine.Light` from all code under `AquariumCiv.*`.** [verified] The logic branch's new assembly compiled in dotnet, but the Editor scripts (`Light` in `SliceSceneBuilder` and four others) failed with CS0118 and the Editor opened on "Enter Safe Mode?". The assembly keeps its name, the namespace is `AquariumCiv.Lighting`. dotnet tests can't catch this: they don't build `Assets/Editor`. A method called `Awake(PeopleView)` on a MonoBehaviour logs "Script error: Awake() can not take parameters" on every reload: same for any Unity message name. `dismiss-dialogs.ps1 -Click` answers Safe Mode with Ignore, and a recompile then picks up the fix.
- **2026-11-01 · `unity recompile` then `test run` again.** The Pipeline is gone for up to 15 s after the recompile returns ("No Pipeline instance found"), and a wait on `TestResults.xml` then runs out its timeout for nothing. Wait for `"state": "ready"` first. `test run --filter` takes one partial name: to run a handful across classes in one go, tag them with one `[Category]`. Single PlayMode tests take 10 to 20 s after a fresh restart, so "test that fails first" costs under two minutes.
- **2026-11-01 · A white disc blooming over the screen was one tiny mesh face.** [verified] `Vector3.Normalize()` returns zero under a length of 1e-5, `MeshBuilder.Tri` only dropped faces under 1e-6, so a face with sides of about 0.002 got a zero normal, the shader's `normalize` a NaN, and bloom spread that pixel into a disc that hid the Keeper Doll. `MeshBuilder` divides by the magnitude now. A NaN pixel looks like a bright soft ball centred on the part: suspect it before the material.
- **2026-11-01 · Bundle 2 notes.** [verified] `PeopleView.Now.day` can lag the sim's month after `DebugSkipYears`: `DebugSetHour` lands on the month, so read a day's plan after a jump, or `RunInBeatsOn` lists another day. A test that drags with `step` 0 loops until its timeout. `FindTarget`-style picks at 10:00 miss: a doll's pick radius covers most of a small village at default zoom, so test roof taps at night with everyone in. The first test after a recompile can take over 70 s (`rt.sh`'s limit caught it twice): give it 100 s. `Texture.EncodeToJPG` output from a `RenderTexture.GetTemporary` with the default read/write mode comes out pale in this Linear project: pass `RenderTextureReadWrite.sRGB`.
- **2026-11-01 · Tester run 7 notes.** [verified] A person's card flies the camera: a sweep of roof taps needs `Cam.GoHome` and fresh screen points between taps, or the later taps land on stale spots. `WishPayoffView.Played`/`LastPlan` persist across tests in a class run, so `Until(view.Played > 0)` returns at once with the last test's plan when the view outlives the scene (`AWishLineWaitsForTheFirstRunsWord` fails in category `Tester6`, passes alone). Wait for `Played > before`. `rt.sh`-style `head -40` on `test status` cuts the failed test off: keep the whole result. A file written straight into `Temp/agent/tester/` survives test runs; an Editor restart empties it.
- **2026-11-01 · Bundle 3 notes.** [verified] `ScreenCapture.CaptureScreenshotAsTexture` reads as linear and a loaded JPG as sRGB in this Linear project, so no one blit mode suits both: `ScreenShot.Scaled` now averages on the CPU (screen 0.695, JPG 0.694). A pressed icon's fill is on the button itself (`.kg-btn--icon:active`), not its `.hud-disc`, and it outlasts the click by a frame. `Toasts.Current` stays null while a `GlassBigPrompt` holds the lane: a toast "lost" in a grown village is waiting, check `Waiting`. `Stop-Process` matched by a command line containing `rt\.sh` also kills the Bash that ran it (the pattern is in its own command line). A `test run` right after `test cancel` following a failed compile can sit at nothing until its limit: `test status` says `running`, cancel and start it again. `DebugSkipYears(1f / 12f)` moves `State.month` by 2, so it can step past every rest day (`day % 6 == 5`): set `State.month` directly in an audit. `ShapingFx` is the shared see-through material (vertex colour, no depth write): reuse it through `ShapingView.LoadFx()` instead of a new shader. In seed 1234's town the stalls sit behind roofs and the frame at the home view, so stall goods can't be judged there.

- **2026-11-01 · Tester run 8 notes.** [verified] `test status` answers `PIPELINE_UNREACHABLE` for a moment during the play-mode domain reload: a wait script must test for `"status": "completed"`, not for "not running", or it stops 9 s in. `BoxCamera.EaseTo` clamps yaw to `minYaw`..`maxYaw`, so a yaw sweep past the limits lands on the same pose: read the projected positions before trusting a sweep, and pass a raised pitch and a small zoom to look into a town. `FindObjectsByType<PegDollView>` finds none; use `Resources.FindObjectsOfTypeAll` with `activeInHierarchy`. To learn if a doll can really be seen, freeze `pv.timeScale = 0`, grab the screen, `SetActive(false)` the doll, grab again, count changed pixels round it. An annotated tap map (a TSV of each tap's screen point and result drawn over the home shot with PIL) judges a tap sweep faster than a pass rate. `Toasts.Current` is null behind a `GlassBigPrompt`, and the village's "Watch them become a town" holds the lane in most grown-village setups.

- **2026-11-01 · Bundle 4 notes.** [verified] A Bash heredoc with an apostrophe anywhere in it fails with "unexpected EOF" before anything runs, even with a quoted delimiter: write patch scripts with the Write tool. `python3` isn't on this machine: `/c/Python311/python`. `test run --filter` with a class takes `--filter_type testName`, not `name`. `Application.isPlaying` throws on a worker thread, and `BoxView` chunks build on `Parallel.For`: read such things in `OnEnable`. `Object.FindObjectsByType` skips `DontSave` objects: go through the parent's transform. `GlassBubble.TooLong` is 48 characters: a test line longer than that is a caption, so a bubble test reports "nobody on screen". `ShowMeDirector.BubblesOn = false` takes a line down the next frame, so a bubble test has to set it true. To show fails-first for a fix that changes an API a test needs, keep the test's hooks and swap only the logic files back with `git show HEAD:<path>`, in a script with a `trap` that restores them: 21 s of test time beat reasoning about it. `PeopleView.HandDriven` lets a test step `Tick` at a fixed 1/30 s, hundreds of frames in one real frame. Per-frame jitter isn't p95 turn rate (rounding a corner raises that): count acceleration reversing from frame to frame. **`TaskStop` on a background Bash stops the wrapper shell, not a loop script it started:** on Windows the script lives on, and two sweeps then take turns on one Editor. The signs: a class reporting another class's totals, a run that logs `Run started` and never finishes, `test status` stuck on `running`. Cost about 40 minutes here. List them with `Get-CimInstance Win32_Process`, match the script in the command line, and stop them before starting again. A helper that waits on `TestResults.xml` should print the class names from the file, so a stale file can't pass for this run. A view check that picks "any doll" can pick one hidden by a roof or a tree: use `BoxView.Blocked` for a doll the camera sees.
- **2026-11-01 · Tester run 9 notes.** [verified] `test status` says `running` between tests of a category too: `test run` sent then kills the run ("This cannot be used during play mode"); wait for `"status": "completed"` before the next start, then `test cancel`, `console clear` to recover. A throwaway check right after `yield return null` runs before `LateUpdate`, so `WindView`'s sails read as missing for one frame: check after `WaitForEndOfFrame`. Dragging the time-lapse to year 0 snaps to a pin, the caption takes the play row and `tl-play` has a zero rect: close the caption before tapping play. A knock counts `TapGap` (0.6 s) after the tap, so wait longer than that to read `Knocks`. Shot names built with `{h:0.0}` get a comma on this machine's locale. A subclass of `FirstRunPlayTests` in a throwaway asmdef can `yield return` the base test and then watch the tail in the same scene.
- **2026-11-01 · Bundle 5 notes.** [verified] Before blaming the crowd for a walker's speed, trace three speeds side by side (drawn, the plan's point, the doll's planned point): most of the Town's "crowd brakes" were the catch-up from a door slot to the route (twice the walk, then dropping to it), and one fix try (aiming ahead of the plan's point with `PositionAt` at a later time) made the planned point stop dead and was worse than nothing. `PeopleView.HandDriven` runs 2,000+ walker-seconds in a few real seconds, so `WalkCrowd` takes 7 s: measure often. A Bash `cat > file` with no heredoc waits on stdin for ever and ends up in the background after 120 s. In the Bash tool `--project-path F:\GameDev\AquariumCiv` unquoted says "no instances"; quote it with single backslashes or run from the project folder. `test run --filter_type testName` needs the full name (`AquariumCiv.View.PlayTests.Class.Test`). `dotnet test Tools/SimTests` takes over 3 minutes: a 170 s `timeout` kills the host and reads as "Test Run Aborted" with a passing count. A bounded wait script (start with `--async_tests`, loop on `test status` to a hard limit, print failures) in a background Bash gets a notification at the end, and catches a stale `completed` by requiring `running` first. Keep the fail-first log of a run (`test status --format json` to a file) before patching.

- **2026-11-01 · Light and camera pass (#113, #175, #146, #162, #193).** [verified] The Mobile quality level has `excludedTargetPlatforms: Standalone`, so in play mode on a Standalone Editor it doesn't exist: `SetQualityLevel(0)` lands on PC and `GetRenderPipelineAssetAt(0)` returns `PC_RPAsset`, with no error. Every "phone" look or frame time so far was the PC asset (2048, 4 cascades, soft). To see the phone's asset, load `Mobile_RPAsset` with `AssetDatabase` and assign `QualitySettings.renderPipeline` after `OpenSlice`, and put it back at the end (`LightShots.Box`). Loading the asset that way also reserializes it and `QualitySettings.asset` (engine version only): keep the first with the #193 change, don't commit the second.
  - The camera is 41 units from the box at zoom 1 (22 degree lens): a shadow distance of 12 to 14 would remove every shadow. What jagged the shadows was the range 0.3 to 50 stretched over the map. `BoxCamera.FitDepth` sets the near plane to `d - 7` and `shadowDistance` to `d + 8` every frame, so the map covers 15 units of depth at every zoom. It writes the asset's value in memory only and restores it in `OnDisable`; the file keeps 50.
  - `RenderSettings.ambientSkyColor` etc. in Trilight do update the ambient probe at runtime on 6000.3 (SH L0 logged at each hour), no `DynamicGI.UpdateEnvironment` and no `_AC_AmbientTint`.
  - `Volume.profile` makes a copy; `sharedProfile` is `Post_Slice.asset`. A material's `SetFloat` on the solid material writes an asset in the Editor too, so per-hour shader values are globals added to the property (`_AC_AmbientBoost`), which are also 0 in edit mode. A global multiplier would blacken everything until something sets it: make globals default to "no effect at 0".
  - URP's prefilter fields are recomputed at build (`UpdateShaderPrefilteringDataBeforeBuild`). `m_PrefilterSoftShadows: 0` means `_SHADOWS_SOFT` is kept. To ask what a build would keep, call `ShaderBuildPreprocessor.GetSupportedShaderFeaturesFromAssets` by reflection with the asset (Editor eval). That says `SoftShadows` for Mobile_RPAsset now; it isn't a variant list from a real build.
  - `UnityStats` works in a play test (`UnityEditor.UnityStats.batches`, `drawCalls`, `setPassCalls`). Shadow casters follow how many dolls are out: 81 at noon, 21 at 22 h, so compare looks at one hour.
  - `git add a b` with one bad path adds nothing and says only `fatal: pathspec`; a `; git commit` after it then fails too, quietly under `2>/dev/null`. Read the log line after a commit.
  - A flat quad on the ground ends in a hard line where a slope comes through it. A 5x5 grid laid on `land.OnGround` fixes it for one more mesh vertex count, no draw.
- **2026-11-01 · Settings and grime pass (#115, #121, #206, #207).** [verified]
  - `editor-health.sh` right after `restart-editor.sh` can say RESTART: the last reload in the log is the cold first one (105 s here). Don't restart again: recompile once and read it again (6 s here).
  - `BoxView.DebugFingerprint()` hashes the box's meshes per part (positions to 1/2048 u, rgb, AO alpha apart). It proves a look is unchanged; a game view shot can't, because the wind sways the trees between two shots (1,600 pixels over 16 levels on an unchanged box).
  - `Land.Height` and `Terrain.Height` are the same sum but differ by 1 ULP (1.2e-7) at 51 of 6,887 points under Mono, so an exact vertex hash changes when one replaces the other. Compare old and new formula on the same code before calling it a real change.
  - A setting's water hangs on the pond's centre: `Land.Shoreline` shoots rays from it, so a centre above the water gives a zero-size pond and no water mesh, with the sim still counting water cells. `SettingViewTests.EveryPresetHasWaterToDraw` holds it.
  - Fog is off in Slice (`m_Fog: 0`): `RenderSettings.fogColor` writes show nothing. The room is two things: the wall in the base mesh, lit by the sun, and the camera clear colour, scaled by the driver.
  - `--include_explicit true` with `--filter_type assembly` runs every Explicit test of the assembly.
  - `NoWalkRushes_HeavySweep` gives different numbers on one commit: .NET 2,138,174 walks, 5 over 2x, 2.19x; Unity 2,111,532 walks, 2 over 2x, 2.03x. Quote the runtime with the number.
  - Unity's test runner gives a test 180 s unless it has `[Timeout]`. A synchronous EditMode test can't be cut off: it runs to its end and is then marked failed (`TheSamePlanWhateverIsAskedFirst(1,200)`: 460 s, "Timeout value of 180000 ms was exceeded"). A long EditMode run blocks the main thread, so `unity status` says `unreachable` for all of it: read the mtime of `%USERPROFILE%/AppData/LocalLow/Tommaso Ribaudo/Aquarium Civ/TestResults.xml` and the dialog script instead.
  - `test status` stayed `running` again after a 12 s EditMode run (see 2026-10-31): `TestResults.xml` had the result. A bounded wait on that file's mtime is the safer end signal for EditMode.
  - `test run` sent while `unity recompile` reports a compile error runs the old assemblies; and a `test cancel` mid PlayMode leaves `Assets/InitTestScene*.unity` as the open scene: reopen Slice and delete it with `AssetDatabase.DeleteAsset`.
  - Shader globals outlive a scene in the Editor: a test that ended mid fade left `_AC_FrameFade` on every later box (the frames looked faded in shots of other tests). `BoxView` now sends it once on enable.

- **2026-11-01 · Why `AquariumCiv.View.Tests` stalled in the Editor (final checks).** [verified] "Run started: 1285 test(s)" is the whole
  tree's count, not a missing filter: the assembly filter worked (119 ran in 13 s). The stall was `BoxLeakTests.AfterADomainReload_OneBoxAndNoOrphans`,
  which calls `EditorUtility.RequestScriptReload()`; the reload drops the Pipeline's `TestResultCollector`, so `RunFinished` never arrives, `test status`
  stays `running` for ever and a synchronous call dies with "socket hang up" (results are still written to `TestResults.xml`). Fix: the test skips itself
  (Assume, shows as 1 inconclusive, 118/119 passed) unless `Application.isBatchMode` (CI) or `AQ_RELOAD_TEST=1`. Recover a stuck run with `test cancel`.
  Any EditMode test that reloads the domain will do the same.
- **2026-11-01 · `test run --filter` takes one pattern.** `--filter` twice is refused; `A;B` runs 0 tests. One test or class per run.
  `[Explicit]` shots need `--include_explicit true`, with `--async_tests true`. `unity recompile` returns before the Editor is `ready`: run
  `unity status --until-ready` before the next `test run`, or the run uses the old assembly. [verified]
- **2026-11-01 · Static test state that leaks between PlayMode classes.** `ShowMeDirector.BubblesOn` (many fixtures set it false and never restore it;
  `ShowMePlayTests.Open` now sets it true) and `GameUiPanel.Toasts` holds (`OpenSlice` now calls `ClearHolds()`; `Toasts.Holders` names them).
  After a swipe the peek only has to give up its own "peek" hold: the era's Watch prompt or the Finish prompt may hold the lane too. [verified]
- **2026-11-01 · `Tools/watch-editor-stall.sh`.** Run it from the orchestrator, in the background, while an agent holds `.agent-editor.lock`:
  `bash Tools/watch-editor-stall.sh [quiet_seconds=600] [max_seconds=14400]`. It exits (waking the orchestrator) when the lock is released (0), when nothing has
  moved for 10 minutes (3: test status and Editor.log size unchanged) or at the max (4). It is read-only against the Editor. [verified from the script]
- **2026-11-01 · `HudBlocksTheCameraOnlyWhereItIs` (hud-title 141.64 < 143.5) did not reproduce** alone, in `HudTapTests` as a class, or with the Game view at
  750x1334, 1536x2048 and 2556x1179. The assert message now carries the layout, panel and screen size and the resolved min-height for the next time. [verified]
- **2026-11-01 · Tester run 10 notes.** [verified] UI Toolkit snaps layout to physical pixels, so at a tiny Game view a 144 panel-unit element reads 141.64 (305 px wide, 40 px tall: 40 x 1080/305) or 141.75 (320 px wide): the `hud-title` height failure is a Game view left small, not a layout fault; a size assert in panel units should allow one physical pixel. `test status` keeps the last result until a new run starts: a run sent while the Editor reloads returns the old result at once, so wait for `unity status --until-ready` plus a few seconds. Bash foreground calls over 180 s move to the background: keep a throwaway run's script limit under 175 s and follow its log. `Card close` by world tap and `Glide` need a real tap, not `Cards.Close()`: the code path differs (a touch cancels the glide). A contact sheet (PIL, 8 columns of 240 px) reads 30 shots at a glance and catches what counters can't: a passing era moment that renders blank.

- **2026-11-01 · Tester run 10 fixes.** [verified] `RenderPipelineManager.beginCameraRendering` fires for a normal frame, but a `RenderPipeline.SubmitRenderRequest` goes through `RenderSingleCameraInternal` and raises no such event: anything fitted in that hook has to be called by hand before a request (`EraStills.FitDepth`). Setting `nearClipPlane` and the URP asset's `shadowDistance` in that hook takes effect the same frame (culling and `maxShadowDistance` are read after it). Scene far is 120; `BoxCompleteController` raises it to 420 later in start-up, so a value read in `Awake` is the wrong baseline: only ever raise it. `RenderPipelineManager.endCameraRendering` with a `DepthWatch` (`PlayTestBase.cs`) sees every frame whoever drives the camera, so one test covers every moment beat. A bug counters can't see needs that, or a shot. `cam.aspect = x` works for a test of other aspects (`FitDistance` and `ScreenPointToRay` follow it); `ResetAspect` after. A helper script started with no arguments would send a bare `test run`: make a runner refuse an empty filter. `test run --filter_type testName` with a full class name runs the class.

- **2026-11-01 · Grime measured on the real shader (fix 11).** [verified] A pane's true opacity at any hour: render the pane alone (`cullingMask = 1 << CareView.GlassLayer`, other panes off, post off) over a black and a white `SolidColor` clear into a Linear RT, then alpha = 1 - (white - black). `GrimeMatrixPlayTests.Opacity` does it; drop pixels under 0.03, because a slanted pane in its bounding box otherwise counts the empty corners as clear glass (0.20 read as 0.34). Colour numbers (moved, luminance, contrast) could not separate the cow hide from a good look; this could. `GlassNight.FrostOpacity` is the UI frost, not the panes: the panes' alpha never changed with the hour. A mask level normalised over texels that can never hold grime is a hidden scale factor: 1.5 here, and two sim levels drew the same. Don't check a stored mean alone, count how many texels sit pinned at the clamp. A straight-alpha `lerp(cleanRgb, grimeRgb, cover)` next to `lerp(cleanA, dirtyA, cover)` paints a thin layer in the thin colour: a milky wash that only shows once cover stops being near 0 or 1. Mix by the amount of each. Numbers under `{x:0.0}` and `{h:00.0}` come out with a comma on this machine, in logs and in file names: format names with `InvariantCulture`. `unity recompile` right after a test run can answer `400 Bad Request` and still recompile: wait for `ready` and check the Editor log rather than resend. A heredoc with an apostrophe in a Bash call still fails with "unexpected EOF": patch scripts go through the Write tool. A Glass.mat value can be overridden in `CareView.BindPanes` when the asset can't be committed.

- **2026-11-01 · `test status` after a switch from PlayMode to EditMode.** [verified] An EditMode `test run --filter <class> --filter_type testName` right after a PlayMode run left `test status` on the PlayMode totals: five classes all reported 8 of 8, the last PlayMode class, and looked green. Read `TestResults.xml` by its mtime and print the class names from it. A class filter with the wrong namespace matches nothing and writes no file: the same check catches that as a timeout rather than a pass.
- **2026-11-02 · #224 choice scene notes.** [verified] Unity's NUnit has no `Is.AnyOf` (CS0117; dotnet's NUnit has it): write `Assert.IsTrue(a == x || a == y)` in tests that run in both. Removing a live staged scene from `LifePlanner.live` mid-way and adding the next one makes the planner start the new block from the person's *day-plan* spot, so the doll walks off and back: cut the old scene's segments at the hand-over time instead (`LifePlanner.CutChoice`), and the next pieces join the same block. A pin inside the fire's solid (`CrowdAvoid.FireRadius` 0.2) is pushed to its rim: keep staged spots more than 0.2 from the fire. A play test's root count over a cycle can grow by others' lazy one-offs (`SpeakerRing`, `ChatterMarks`): compare root names, not counts.
- **2026-11-02 · `restart-editor.sh` can find the Pipeline unreachable and wait 150 s for nothing (#225/#231 stint).** [verified] Its quit eval failed with "Pipeline server isn't reachable" (Editor up, server not answering yet), so the Editor never got the quit and the script ended "did not quit in 150 s". `unity pipeline list` a minute later showed `serverReachable true`; running the script again restarted cleanly. If it says "did not quit", check `unity status` is `ready` and run it once more before reporting.
- **2026-11-02 · Dilemma cheats and apart camps (#225, #231).** [verified] `DilemmaCheats` (View) holds every P7 cheat as a static returning a line (`Raise`, `AnswerOnCard`, `StageInBox`, `AnswerInBox`, `Lapse`, `FireCallback`, `List`, `Report`, `Toggle`, `Lab`), usable from `script eval`. `CardStackView.DebugOpenEntry(entryId)` opens the stack on one chronicle entry's card. A play test that reads the telemetry log must filter by `GameClock.Tel.SessionId`: the sandbox telemetry folder keeps every earlier run's lines (same box id `b0`). `GameClock.config` is the one `SimConfig` every box shares: a test that turns dilemmas/lab on must turn them off in `TearDown`. `ApartGroupsView` kills its dolls' own body and arm meshes; `PeopleView` doesn't (its removed dolls' meshes wait for an unload).
- **2026-11-02 · Three PlayMode tests fail on `p7/dilemmas` 9c999e2 itself in this Editor session (#225/#231 stint).** [verified by stashing the branch's changes] `ChoiceScenePlayTests.ShowMeThenATouchOnTheLeftPersonAnswersInTheBox` ("a touch on the left person answers": still Open), `...LeavingWithoutATouchKeepsItOpenAndThePeopleDriftBack` (still Drifting after 25 s) and `SlicePlaythroughSmoke.FreshBoxToBoxComplete_NoConsoleErrors` ("the cleared patch moves on to the name": still Patch) fail the same with and without the change. Not chased; suspect the Editor running in the background (frame throttling, unfocused touch). Compare against base before blaming a change.
- **2026-11-02 · PlayMode tests that "fail on base" pass once Unity is the foreground window.** [verified] `SlicePlaythroughSmoke` failed twice ("still Patch") with the Editor unfocused; after a restart and `powershell -Command "(New-Object -ComObject WScript.Shell).AppActivate(<Unity pid>)"` it passed 1/1. Bring Unity to the front before a PlayMode batch.
- **2026-11-02 · Tester P7 run notes.** [verified] A throwaway asmdef referencing `AquariumCiv.View.PlayTests` can derive from `PlayTestBase`; give it its own `[SetUpFixture]` with `GameClock.SaveFolderOverride` (other namespace). The building card (`PersonCardView.BuildingOpen`) is not in `AnyOpen`: a stray world tap during a script leaves it open over the card stack and every later card tap misses; close it with a touch on `building-card-close`. `waittest`-style helpers must match the class name in `test status`, or a short run that finished before the first poll is never seen as running. Live x60 pacing can only be judged in real time (a month is 5 s): a 7-minute live run fits one PlayMode test with `Timeout(1200000)`.
- **2026-11-02 · #238/#240/#241 notes.** [verified] `dotnet test Tools/SimTests` did not build on `p7/dilemmas`: `Life/Tests/ApartLifeTests.cs` calls `Debug.Log` and the project had no `UnityEngine.Debug`; `Tools/SimTests/Shims/Debug.cs` now writes it to the console. `test status --format json` after an async run keeps its results in `data.result.results[]` with `FullName`, `Status`, `Message`: a runner that looks for `name`/`result` prints no failures at all. A model test on a `SimCore` built with `CardsSeenToNow()` sees no new card from an entry made in the same month (`cards.since` is that month): move `State.month` on first. A raised dilemma's def can't be raised again in the same box, so a play test that wants several callbacks takes one option per def. A heredoc whose Python writes `\r\n` inside a string literal lands as a real line break and breaks the script: keep result parsers in their own `.py` file. The P7 lab now lapses after 48 months: sim and self-play tests that waited 6 years or 3 live years for a lab lapse wait 8 and 5.

- **2026-11-02 · CI flake: `SimCoreTests.AWeekAwayCatchesUpQuickly` timed out on a slow runner.** [verified] On docs-only PR #232
  the Unity EditMode job failed on this test alone: 2064 ms against its 2000 ms limit (the same suite passed on #230
  hours earlier). It measures wall-clock time on a shared GitHub runner, so it can fail with no code change. Fix:
  `gh run rerun <run-id> --failed` and check the time in the log (`But was:`). If it keeps failing, raise the limit or
  time a smaller catch-up rather than loosening the sim.
- **2026-11-02 · Tester P8 touch playtest notes.** [verified] `EcoDebug.NewBox(true)` from a play test restarts a barren
  box with its first run, so one `[UnityTest]` can play two first runs back to back (a player who holds, then one who
  taps). A throwaway test class in `_AgentPlaytest` can derive `PlayTestBase` (reference `AquariumCiv.View.PlayTests`)
  with its own `[SetUpFixture]` setting `GameClock.SaveFolderOverride`. To know why a hold didn't mist, log
  `PersonCardView.Instance.AnyOpen` and `PickDoll(pos).IsNone`: an open person card and a doll under the finger both
  block the mist silently. `EcoMistView.MistPulses` / `Misting` and `SimCore.EcoBareShare` give the per-hold answer.

- **2026-11-03 TestFlight: "Your account has reached the maximum number of certificates".** The archive step signed with automatic development signing, so every fresh macOS runner made a new Apple Development certificate until Apple refused (build 14). Fix (#253): archive with `CODE_SIGNING_ALLOWED=NO`; only `-exportArchive` signs, with the cloud-managed distribution certificate. Build 15 uploaded. Also: `AWeekAwayCatchesUpQuickly` flaked twice the same day on CI (wall-clock limit); a rerun of the failed job passes.

- **2026-11-03 · Lane B, misting view (#266/#277).** [verified]
  - **A test batch loop must wait for `unity status --until-ready` after `unity recompile`**: `recompile` returns before the domain reload ends, and a `test run` started then runs the OLD assembly (the same failure line number came back three times). Also `test status` answers with the previous run's totals until the new run starts, so a loop that polls too early records another assembly's result (the Life and View "685/687" were Sim's). Check the count against the per-assembly TestResults.xml (`grep -c '<test-case'`) before trusting a line.
  - Never start the same background test loop twice (a `nohup ... &` inside `run_in_background` survives and runs beside the second copy). Kill strays with `Get-CimInstance Win32_Process | ? CommandLine -like '*runtests*'`.
  - `--filter <TestName>` without `--filter_type` runs one named PlayMode test; `--filter_type category` works for `[Category("EcoMistView")]`.
  - Overlay shaders (`AquariumCiv/View/EcoGround`) need material assets under a `Resources/` folder (`EcoGroundMaterials.Make()` in Assets/Editor/Agent): `Shader.Find` alone drops them from a build. Property defaults changed in the shader only reach a material when it is recreated.
- **2026-11-03 · PlayMode tests run far faster than real time per frame.** Loops of `for (i<600) yield return null` last only
  a few seconds of game time; wait on `Time.realtimeSinceStartup` or `Until(cond, seconds)` instead (the #282 sign test failed on this).
  Also: `unity recompile` right after a test run needs ~8 s of settle, or "Pipeline server returned 400".

- **2026-11-03 · `unity test <path>` (top-level) needs the Editor closed** ("project is already open in a running Editor"), and takes the project as an argument, not `--project-path`. With the Editor up use `unity command test run --mode editor|playmode --filter <partial name> --async_tests true`, then `test status` (a partial name like `Eco` batches several classes in one run). [verified]

- **2026-11-03 · #283 phase 2 (hunt view) notes.** [verified]
  - `Monitor` is a deferred tool: load it with `ToolSearch select:Monitor` before the first test run, then arm one monitor that loops `unity command test status` (stop on anything but `running`). `PlayMode` batches go one category per `test run`.
  - A hunt's coordinates are the plan's own (`planner.HuntStepAt`), not `PositionAt` (that is the day without the overlay): `PeopleView.HuntSpot` lerps the step's x/z and puts fire points on a ring round the fire.
  - `EcoPhonePlaythrough` needs a fixed seed for the hunt beat: with a random seed the tribe may have no hunter notable (the job is a personality pick), and then only time passing makes no hunt.

- **2026-11-03 · Python edits in Git Bash turn LF files into CRLF (whole-file diffs).** [verified] `open(p, "w")` on Windows writes CRLF; the repo's `.cs`/`.shader` files are LF, so a scripted edit showed the whole shader as changed. Write with `open(p, "w", newline="")` (or strip the CRs with sed afterwards) and check `git diff --stat` before committing. Also: a test runner that starts `test run` right after `recompile` can get "No Pipeline instance" while the domain reloads and then reads the *previous* run's `completed` status: wait for `unity status` = ready (plus a few seconds) first, and only trust `completed` after seeing `running`.

- **2026-11-03 · The living-land switch leaked into old-slice play tests (#298); mixed-mode particle velocity (#299).** [verified] `p8.ecology` is a PlayerPrefs value kept across Editor sessions, and `GameClock.Awake` reads it; it stood at 1 in the Editor (a cancelled run or the debug panel), and every living-land test "restored" `prefWas` = 1, so the old smoke played a barren box (wipe then Rain, not Patch). Now `SaveSandbox` saves the Editor's value and forces it off for the run (puts it back at the end), `PlayTestBase.Setup`/`TearDown` force it off around every test, and a living-land test turns it on with `UseLivingLand()`. A cancelled run leaves it off, the safe side. Read it with `script eval 'return UnityEngine.PlayerPrefs.GetInt("p8.ecology", -1);'`. Particles: a `velocityOverLifetime` with `y` as a range (two constants) and `x`/`z` left at their default constant logs "Particle Velocity curves must all be in the same mode": set every axis in the same mode, before `enabled = true`. `test run --filter "A|B"` is not a regex either: 0 tests.
- **2026-11-04 · Parallel chunk build corrupted `BushSpots` (#279); several EditMode assemblies in one `test run`.** [verified]
  A big pond (424 cells from the debug water-table cheat) rebuilt several chunks at once and `BoxView.EcoNature` wrote the shared `BushSpots` dictionary from `Parallel.For` threads: "InvalidOperationException: Operations that change non-concurrent collections must have exclusive access" in a play test. Now a `lock`. A comma list in `--filter` ran 0 tests (and `--filter` twice is refused), so the full EditMode suite is one `test run --filter_type assembly` per assembly; a script that waits for `running` then `completed` between runs works (scratch `runall.sh`).
- **2026-11-04 · Tester P8 run 2 notes.** [verified] `GameClock.DebugAway(h)` lives about 1 game year per real hour (8 h = 96 months, 48 h is capped to 18 years): an away of hours in a beat-by-beat playtest skips every beat; use `DebugAway(1)` or season skips. `BoxCamera` zoom < 1 is closer (pinch out lowers it): `FlyTo(p, 0.5f)` for a close-up, 2.0 is zoomed out. In the first-run wipe step a stroke that starts off the glass is the camera's (rotate), so full-width strokes never wipe: use strokes that start on `CareView.GlassAt`. `EcoDebug.Table` jumps the pond to 424 cells whatever the offset.
- **2026-11-04 · Measuring an overlay's light against the land (#300).** [verified] Grab the screen with the overlay on, off, and off again, and compare only the pixels the overlay changes and that didn't change on their own between the two "off" grabs. Three traps: `EcoSurface` sets `renderer.enabled = true` on its overlays every frame (toggle `forceRenderingOff` instead); `FindObjectsByType<MeshRenderer>` doesn't list its `DontSave` parts (`EcoSurface.NewGrassRenderer` exposes the new-grass one); and `BoxCamera`'s auto-orbit moves the view between grabs (disable the `BoxCamera` component while measuring, and hold `DayLightDriver.HoldFlicker`). Without these the "before" plain tint read 0.99 of the land at 21 h; with them it reads 1.42 (the glow the tester saw) and the fix 0.99. In the first-run wipe step any one-finger press now wipes (`CareView.WipeAnywhere`, #301): the tester run 2 note above about strokes having to start on the glass no longer applies there.

- 2026-11-04: `unity test` (top-level) refuses while the Editor is open ("already open in a running Editor"); use `unity command test run --filter X --mode playmode --async_tests true`, then `test status`. A `|` in `--filter` matches 0 tests: one filter per run. After `unity recompile` the Pipeline can be gone for ~30 s: retry the `test run` in a short `until` loop with a timeout. Results XML: `%USERPROFILE%/AppData/LocalLow/Tommaso Ribaudo/Aquarium Civ/TestResults.xml`.
- **2026-11-04 · Shots of a debug-built state in play mode (#274).** `unity command script run --file Temp/agent/X.cs` resolves the path against the project, so pass `Temp/agent/X.cs` (not `AquariumCiv/Temp/...`). The first call right after `editor.playmode start` often fails with "No Pipeline instance" (domain reload): `unity status --until-ready` first. Deleting `box.json` before play does not give a fresh box (the dev save is restored on stop); to see another era in the same session, set `era` on the layout items and call `BoxView.Rebuild()`. For a close shot set `rig.target`/`rig.zoom`/`rig.yaw`/`rig.pitch` and `rig.Apply()` directly: `DebugFlyIn` does not converge while the Game view is unfocused. [verified]
- **2026-11-04 · Counting people a player sees: `TryGetDollTop` is true for hidden dolls too (#208).** [verified] Indoors and
  Sleep dolls keep a top, so a crowd count by doll counted people inside their homes (the first dawn knot read 8 → 10,
  really 7 → 6). Skip `DollMotion.StyleOf(a.kind) == DollStyle.Hidden`. Also: an async `test run` that ends inside the
  first poll never shows `running`; compare `test status` with what it said before the run started, not only `running`.
  A before/after look at a `Life/` change in the Editor: swap the one file from the parent commit, recompile, run, restore.

- **2026-11-04 · Full regression batch from one script (final verify).** `AquariumCiv/Temp/agent/batch.sh`-style loop: per line `mode|filter|type`, delete `TestResults.xml`, `test run --async_tests true`, wait for the file, parse `<test-run total/passed/failed>` plus failed `fullname`s. EditMode by assembly took ~70 min (Life.Tests alone ~25 min, 1548-test log line is the whole-project count, not the assembly's); the 15 PlayMode classes ~25 min. A foreground wait over 180 s is moved to the background by the harness: use `ping -n 110 127.0.0.1` (about 110 s) between checks. [verified]
- **2026-11-04 · Unity's NUnit has no `Is.AnyOf`; parallel workers + one final Editor run.** [verified] `Tools/SimTests` builds against a newer NUnit,
  so a test using `Is.AnyOf(...)` passed `dotnet test` but sent the Editor to "Enter Safe Mode?" (CS0117) when it opened. Use
  `CollectionAssert.Contains(new[] { ... }, value, msg)`. Answer the dialog with `dismiss-dialogs.ps1 -Click` (Ignore) and recompile after the fix.
  Seven no-Editor workers (offline csc + dotnet tests) and one batched Editor pass at the end (10 EditMode assemblies, 14 PlayMode classes,
  smoke) worked. The Editor pass still found 3 bugs that offline checks can't see (a side pane faded at the default view, a tap swallowed by a
  drag throttle, a weed's reach hiding a sapling), so keep that pass. A runner that waits on `test status` until `completed`, then reads the JSON
  (`data.result.summary` / `results[].Status`), lives in the session scratchpad; copy the pattern into `Tools/` if it's needed again.
- **2026-11-04 · Feedback batch 2 (hybrid run) notes.** [verified]
  - `Tools/run-tests.sh` is the batched runner (one filter per run, bounded waits). An `[Explicit]` class matches 0 tests unless `--include_explicit true` (`EXPLICIT=1 bash Tools/run-tests.sh ...`); a 0-test run leaves `test status` unchanged, and the first version of the runner then waited its whole 40-min limit (an Editor worker lost ~30 min to it). It now gives up after 90 s.
  - EditMode runs block the Editor's main thread, so `test status` polls time out until the run ends; a runner must not need to see `running` (it compares the status with the one before the run). The 10 EditMode assemblies took ~25 min after a fresh restart (Life 272, Sim 738).
  - A play test that turns on the cloth on a spotless box loses it after 2.2 s (`CareView.spotlessExitSeconds`); watch frame by frame instead of checking after a wait.
  - A prompt test that makes a question due at a calm moment sees it open before the test's own taps, and the next tap lands on the sheet. Hold a tool (or a sheet) while the question becomes due.
  - `HideFlags.DontSave` view meshes (the hide rack, overlays) aren't listed by `FindObjectsByType`; use `Resources.FindObjectsOfTypeAll<T>()` + `activeInHierarchy`, and `DestroyImmediate` a DontSave helper object in a test's `finally` (the teardown's leak check runs before a deferred `Destroy`).
  - Killing stray runners with `Get-CimInstance ... -like '*run-tests.sh*'` from Bash matched the calling shell's own command line and killed it: run the filter from the PowerShell tool, or exclude `Get-CimInstance` in the match.
  - A before/after for a view regression: `git show <base>:<file> > <file>` for the ticket's files (plus any debug-panel line that calls new API), recompile, run the class, `git checkout --` them. HuntViewPlayTests: 2/2 on the pre-#333 rabbits, 1/2 after: the ticket's.
- **2026-11-06 · `Tools/offline-csc.py`: the offline compile check in one command.** [verified] It sorts the named assemblies by their asmdef references, so the order you list them in does not matter (a test assembly listed before an assembly it uses compiled against the stale Library copy and showed false errors twice). `/c/Python311/python Tools/offline-csc.py <worktree> AquariumCiv.Sim AquariumCiv.Life AquariumCiv.View AquariumCiv.View.Tests` compiles each named asmdef from the worktree's sources (subfolders with their own asmdef left out), in order, against the engine DLLs, `F:/GameDev/AquariumCiv/Library/ScriptAssemblies` and the assemblies built earlier in the same call; `*Tests` get Unity's nunit and the mscorlib shim. Name every assembly you changed plus the ones that use it. ~11 s for those four. Outputs in `%TEMP%/offline-csc/`. Unity's compile stays the authority.
- **2026-11-06 · Mist at dusk (#379): whole-land lightening not reproduced; droplets were the light.** [verified] Same method as #300 (BoxCamera off, HoldFlicker, on/off/off grabs) in `MistDuskPlayTests`: spraying changes no global (sun, ambient, fog, volume, `_AC_AmbientBoost`, mess) and the whole-screen luminance stays 0.999-1.001 at 12/20/21 h; AO off vs on is +0.5% (not the cause). The only light the spray adds is its droplets/haze (`EcoGround` mode 4 had a 0.55 colour floor): changed pixels read 1.109 of the land at 20 h, 1.01 after the fix. If the tester still sees the whole land lift, ask for a clip: it is not in the shader/global path.
- **2026-11-06 · AnimBench (#352): animation timing and staging without the Editor.** [verified] `bash Tools/AnimBench/run.sh <clip.json | name>` builds only if a source changed, steps the clip with the game's own `DollMotion` / beat kit (`View/Beats/**`) / `RabbitHerd.Scare` against math shims, the way `PeopleView.Drive` drives them, and writes `Tools/AnimBench/out/<clip>/`: `sheet.png` (Read it), `curves.png`, `principles.txt`, `track.json`, `clip.mp4/.gif` at 1x and 0.25x. ~4 s a clip (2.5 s with `--no-video`), ~8 s each with two worktrees running at once; a fresh worktree's first run ~3 s plus restore. `dotnet test Tools/AnimBench.Tests` (~1 s) = the harness, research 17 §4's principles over every clip (a clip's `knownGaps` show as Skipped "KNOWN GAP"), and `BeatKitTests`. Clip schema and what is copied from PeopleView (walk threshold, turning, blend, proportions): `Tools/AnimBench/README.md`. Gotchas: the look is an approximation (flat ground, no crowd easing); props are cut at the ground like the grass does; `.csproj` files are gitignored repo-wide, so new tool projects need a `!` exception.
- **2026-11-06 · AnimLab (#353): the real look of an animation, rendered in the Editor from a queue.** [verified] Workers drop AnimBench clip JSONs (one per file, optional header `"animlab": {"issue", "branch", "commit"}`) in `AquariumCiv/Temp/agent/animlab/requests/`, or `bash Tools/animlab.sh queue <clip.json> --issue N` (stamps branch and commit). The Editor holder runs `bash Tools/animlab.sh render` (`status` shows the queue and the batch): AnimBench simulates each clip (same code, same frame times), `Tools/animlab/prep.py` flattens its track to `lab.json`, and `AnimLabBuilder.RenderChunk` (Assets/Editor/Agent) poses the game's own dolls (`PegDollView.Create`, `PickLook`), rabbits (`RabbitDoll`), bush, fire, tree and tent (`Pieces`) one cell per clip, in an unsaved scene with the box's day light and `Post_Slice`, and renders a default 3/4 camera (480x360) and a close one (360x360) per frame through URP post; `Finish()` reopens the scene that was open (`Temp/agent/animlab/prev-scene.txt`). Each `script eval` call stops after `--chunk` s (default 40) and saves its frame in `batch.json`; a timeout, a stop (`--calls N`) or a domain reload resumes on the next `render` (verified: reload mid-batch, the lost stage's root is cleared). It refuses a dirty scene. Output `Temp/agent/animlab/out/<clip>/`: `sheet.png` (AnimBench's frame pick; default over close; red frame and a ring at the REAL tool tip on hit frames), `clip.mp4` / `clip-0.25x.mp4` (840x360), `clip.gif` / `clip-0.25x.gif` (480 wide; the slow gif covers the sheet window only), `check.txt`, `bench/` (AnimBench's own sheet to compare), and `out/_batch/<id>/grid.mp4|grid-0.25x.mp4|grid.gif|grid.png` (every clip of the batch side by side, labelled, 1080 wide). **Speed:** hop-circle + hunt-strike + gather-chop (346 frame steps, 3 clips, 2 cameras = 2,076 renders) took 13 to 16 s of Editor time, 21 to 32 steps/s (~130 renders/s); the whole `render` 23 to 44 s wall (AnimBench + ffmpeg included), one call. **Timing = AnimBench's by construction** (its track, its frame times); the Editor's own check is geometry: the real doll's right hand and tool tip against AnimBench's `Bench.Place`, within 0.0002 u over every frame of the three clips (`check.txt`, `lab-check.tsv`). **Live clips** (a `"live"` section: `seed`, `ecology`, `setup` = C# snippets run through `script eval` with ~2 s of game between them, `warm`, `seconds`, `fps`, `follow` = `hunt` / `play` / a doll name, `span`, `closeSpan`): `bash Tools/animlab.sh live` enters play mode once from an empty scene, `AnimLabLive.Load` sandboxes the save (`GameClock.SaveFolderOverride`, never the player's) and the ecology pref (put back once read), loads Slice, runs every bootstrap, skips the first run; each clip runs its setup, then `PeopleView.HandDriven` + `Time.captureDeltaTime = 1/fps` steps the game one frame per recorded frame, both cameras following; ~20 s of Editor per 240 frames plus ~20 s to enter play mode. Example: `Tools/animlab/clips/live-hunt.json` (HuntViewPlayTests' camp-and-meadow setup, `EcoDebug.StartHunt`, a `DebugSkipHours` to just before the strike: tune that per clip, a 0.2 h miss lands after the catch). Gotchas: object views are close stand-ins where the game has no standalone view (the bush is `Pieces.Bush` plus drawn berries; the tree is `Pieces.FruitTree`; water a flat disc); flames and sway follow the Editor's shader clock, not the clip's; live clips have no track, so no hit marks.
- **2026-11-06 · Batch-1 Editor pass: three traps.** [verified] (1) A play-mode `new GameObject(..) { hideFlags = DontSave }` with no parent outlives the scene AND play mode: `HitFx` (#357) and AnimLab's live runner/camera (#353) piled up one root per play session and failed `LeakCheck` ("leaked parentless DontSave roots") in every later PlayTestBase test, whatever the test. Fixed (play mode: a scene object, or `DontDestroyOnLoad` alone); clear old leftovers in edit mode by destroying parentless, sceneless DontSave roots (not NotEditable, not "Code-based tests runner"). (2) `TaskStop` on a background `bash Tools/run-tests.sh` does NOT kill the script: it kept starting runs next to the new runner and the two corrupted each other ("This cannot be used during play mode", a status stuck on `running`). Kill it with PowerShell: `Get-CimInstance Win32_Process -Filter "Name='bash.exe'" | ? CommandLine -match 'run-tests' | % { Stop-Process -Id $_.ProcessId -Force }`. (3) `unity command screenshot --view game` leaves out the UI Toolkit HUD/cards; for UI shots run `ScreenCapture.CaptureScreenshot` from an `EditorApplication.update` callback (also the way to catch sub-second effects like puffs at set delays after a cheat).
- **2026-11-06 · Look-fix pass: three AnimLab/puff traps.** [verified] (1) An Editor restart empties `AquariumCiv/Temp/`, so batch outputs under `Temp/agent/animlab/out/` are gone and every `render` overwrites `out/<clip>/`: copy a sheet to `animlab/before/` before re-rendering if you want a before/after. (2) AnimLab's ground is flat at y 0: a pond or puddle at its real surface (-0.08) was drawn under the grass (no water in batch 1); `AnimLabBuilder` now lifts water to the ground, and draws `root` (dirt patch, or the game's `BerryPickView.BuildRoot` for an arc), `stash` (a berry heap) and `pot` (the clay pot) instead of grey balls. (3) Puffs at set ages without timing races: in play mode, spawn them, then `HitFx.Draw(t0 + age)` by reflection and `cam.Render()` into a RenderTexture at 1179x2556 and save it, all in one `script eval` (scratchpad `puffrt.cs`); a capture from an `EditorApplication.update` callback came back empty while the Editor was in the background.
- **2026-11-06 · Batch-2 Editor pass: AnimLab/AnimBench traps.** [verified] (1) `bash Tools/animlab.sh render` renders at most `--cells` clips (default 6) per call and then exits: run it again for the rest, and only after the first call has fully exited (its ffmpeg post-processing runs after "finish: reopened ..."); a second `render` started during that tail found the requests already moved and logged "no clip" for them. (2) AnimBench's `MomentClip` cuts ring/moving staged steps into 0.1 s segments: a loop that reads `since`/`progress` (EatMeal's end beat) restarted every 0.1 s and flickered to its end pose in the lab (not in the game, which uses the activity's start/end). Segments now carry `ActT0/ActT1` (the whole step) for `DollMotion.Evaluate`. (3) To find a "janky bit" in a long clip, scan `out/<clip>/track.json` for per-frame position steps (> ~1 u/s for a standing doll) and arm/lean deltas instead of eyeballing the 24-frame sheet; then cut a 4x3 frame grid of that second from `clip.mp4` with `ffmpeg -ss T -t D -i clip.mp4 -vf "fps=10,scale=420:-1,tile=4x3" -frames:v 1 out.png`. (4) A PlayMode test that skips seasons now inherits #370 staged moments queued by the skips (a wedding, a new chief): their live blocks take every adult; stop them in a loop until none starts for 2 s (`HuntViewPlayTests`).
- **2026-11-06 · Batch-3 Editor pass: three test traps after the Visit-loop features.** [verified] (1) Since #371 a choice's callback is a held moment, not a card (`MomentRules.AlsoACard` is false): a test (or cheat) that wants the callback CARD calls `SimCore.DebugCardMoment(entryId)` after `DebugFireCallbackNow` (DilemmaCheats.FireCallback does). The history dot is only worked out live with dilemmas ON (`CardStackView.WatchLive`): a dot test with `dilemmas: false` can never pass; use dilemmas on, `Lab(false)` and `speed = LabSpeed`. (2) A scene-sanity check (`Renderers()`/new roots) after a skip now sees others' live pieces: `RitualBubbles` (lazy, like ChatterMarks), the answer's `Consequence_*` prop (meant to stay), fishing baskets (now under `Box/FishingPieces` and destroyed 2 s after the fisher leaves). List the added renderer names in the assert message (`AddedRenderers`) instead of guessing. (3) A play test at 9 h in a small box after a skip: every grown-up works (fishing, knapping, the hunt, the pot), so nobody is free for the story director; the skip also queues staged moments that take everyone. `StoryDirectorPlayTests` turns `config.moments` off before the skip and looks at 18.5 h (hand-overs at the fire), and a hand-over is over in ~3 s: check it at once, not after `DirectedLead`.
- **2026-11-06 · Batch-4 Editor pass: why the hug/toddler/tumble play tests were all Inconclusive.** [verified] (1) The Slice at seed 1234 after `DebugSkipYears(8)` is still a Camp of five grown-ups with one 3-year-old baby and **no kids** (the living land is off by default): a play test that needs kids or a walking-age baby with a carer brings its own (`Sim.DebugBirth()` then set `age` to 7 or 2, `Planner.Invalidate()`). Do the births before a short `DebugSkipYears(0.1f)`, and set the ages after it: a birth's day has a scene with every grown-up cheering for hours. Even then some hours have the whole box in a `Cheer` scene, so a test that needs free people tries several hours. (2) The skip's #370 staged moments take the adults (batch-2 trap 4) in `PeopleWiringPlayTests.TheGroupAtTheGlass...` too: stop them first. (3) Rabbits need `GameClock.EcologyPref = true` before `OpenSlice` (restore it in `finally`), and `EcoDebug.MistBig` green plus `EcoDebug.AddRabbits` rather than `DebugSpawnHere` (which needs green under the screen's middle). (4) When a test goes Inconclusive, put a census in the message (stages, ages, activity kinds, each baby's `carriedBy`/`carryOnFoot` and its parent's activity: `HugsToddlersPlayTests.Census`); one run with it found all three causes. (5) The play ball's screen size: find the active `MeshRenderer` named "Play Ball" (`Resources.FindObjectsOfTypeAll`) and project its bounds (`HugsToddlersPlayTests.BallOnScreen`): 12.2 px at the default zoom on 1179x2556.
- **2026-11-06 · Tester Visit-loop pass: three traps.** [verified] (1) Dilemmas are **off in the Editor** (`config.dilemmas` only reads `p7.dilemmas`, default on, in a player build): a play test of choices must call `DilemmaCheats.Toggle(true)` first, or every open says "never raised". (2) In a fresh living-land box (seed 4242) the first big choice is due ~8.2 h after the box starts, so `DebugAway(8)` finds none; a second `DebugAway(2)` raises it on that open. (3) `DebugBirth()` adds to `Planner.People` at once: a loop guarded by `People.Count + born.Count` double-counts. Kids aged on with `age` grow up during later `DebugAway`s (8 h = 8 years), so add the kids after the aways. The default Game view per test is set by `OpenSlice(w, h)` (1080x1920 worked for a small-phone shot). Sanity: the 33 parentless DontSave roots after runs are Unity's "Code-based tests runner" objects (one per run), not the game's.
- **2026-11-06 · Tester Visit-loop run 2 notes.** [verified] A throwaway asmdef referencing `AquariumCiv.View.PlayTests` derives `PlayTestBase` and reuses its `Shot`/`TapAt`; both tests (touch play-through + read) ran in one `test run --filter AgentPlaytest.VlTwo --async_tests true` (~12 min, 2/2). The held choice staged on open (`HeldMomentStage.TryStageChoice`) waits for the welcome moment (~45 s real after `DebugAway`), and `ChoiceSceneView.Watched()` is only true while the card stack shows the choice, so a test must go peek → dilemma card → Show me to answer in the box. `HugDirector.DebugParentKid` / "Toddlers walk: all" found no free family in a seed-4242 camp with kids added by `DebugBirth` (aged 6-8 and 2): give them more hours or use `HugsToddlersPlayTests`' setup. `unity recompile` right after a PlayMode run can return HTTP 400 once: rerun it.
- **2026-11-07 · Batch-7 Editor pass: two traps.** [verified] (1) After `rm -rf`-style Temp wipes (an Editor restart), `AquariumCiv/Temp/agent/` is gone and `bash Tools/run-tests.sh ... > Temp/agent/x.log` fails at once on the redirect (exit 1, no log): `mkdir -p AquariumCiv/Temp/agent/test-runs` first. (2) A living-land Camp after `DebugAway(2)` (seed 4242, `Batch7Shots.LivingCamp`) always comes back with a ceremony (a Wedding playing, a Festival waiting), which is the welcome, so no greeting plays; to see a greeting, stop the moments (`StagedMoments.StopAll` until calm) and call `HeldMomentStage.DebugWelcomeNow()`; wait on `HeldMomentStage.Instance.LastGreeting`, not `StagedMoments.Playing` (a greeting is not a staged moment). Batch-7 shot class: `Batch7Shots` (category Batch7, Explicit), shots in `Temp/agent/b7/`.
- **2026-11-07 · Tester Visit-loop run 3 notes.** [verified] Same throwaway shape as run 2 (`AgentPlaytest` asmdef referencing `AquariumCiv.View.PlayTests`, class deriving `PlayTestBase`, own `[SetUpFixture]` save folder); Game view size via `OpenSlice(1179, 2556)`. A choice-scene tag's `worldBound` times `Screen.height / UiRoot.worldBound.height` gives screen px (tags overlapped at 1.5 s, apart by 20 s: log both). `PeopleView.Find().Activities` + `TryGetDollFeet` → `WorldToScreenPoint` is bottom-left origin: flip y (`2556 - y`) before cropping a shot. A wait loop on `grep -q "hunt shots"` in Editor.log matched an older Batch7 line (`[b7] hunt shots`): anchor the tag (`\[vl3\] hunt shots`). Births by `Sim.DebugBirth()` mid-session raise the live naming choice at once, which then holds the camera at zoom 0.20 through later `DebugSetHour` jumps (~80 s): do kid/day sweeps before births or after answering it.
- **2026-11-07 · Batch-8 final pass: one seam, two flakes.** [verified] (1) Since 880becb a playing staged moment makes the bubble bank offer only that moment's lines (`WorldBubbles.HeldNow`), so `ShowMeDirector.DebugBubble` returns "nothing left to say" within a few calls after a year skip: `PeopleWiringPlayTests.AnAmbientLineOverTheLimitIsACaption` now stops staged moments first (same loop as batch-2 trap 4). (2) `FishingPlayTests.TheCheatSendsFishers...` failed once in the full pass ("somebody stands fishing" 0) and passed alone; `MistDuskPlayTests.Spraying_NeverLightensTheLand(21)` read 1.089 against 1.08 once and passed on rerun: both flaky, rerun alone before chasing. (3) A close shot by setting `rig.target`/`rig.zoom` + `Apply()` from a play test did not stick in the living-land camp (the shot stayed at the camp frame, even with `CampFrameView.Auto = false`): use AnimLab's live clip for a close look at a hunt.
- **2026-11-07 · Tester verify (#385/#400/#401/#402/#405/#406) notes.** [verified] (1) `BoxView.TreeSpots` is only added to, and `Refresh()` rebuilds only dirty chunks: a "new grown tree after a pluck" diff taken against a cleared `TreeSpots` + `Refresh()` gives false pops (chunks the pluck rebuilt look new). Clear it and call `BoxView.Rebuild()` before and after the tap instead (24 touch plucks, 0 pops that way). (2) A living-land box with the scripted Keeper is still `Era.Camp` at year 65 (one tent): the village waits for the era moment, and `EcoDebug.VillageGate()` says "no change" once the gate is open. `MomentPlayer.DebugGrowVillage(20)` forces it (year 62: 4 homes, well, 3 fields). (3) Hoeing only happens in spring: month-of-year 0 had every farmer chopping kindling all morning; `EcoDebug.SkipSeasons(1)` (month 747) gave hoeing at 7 h. (4) A frame-to-frame rabbit position jump log should print `Time.unscaledDeltaTime` and `RabbitView.DebugScare(id)`, so you can tell an Editor hitch from a real snap.
- **2026-11-07 · Tester #403 (card expand) notes.** [verified] In Git Bash, `unity status --project-path F:\GameDev\AquariumCiv` (unquoted, double backslash) returned STATUS_NO_INSTANCES while the Editor was up; quote it: `--project-path 'F:\GameDev\AquariumCiv'`. A self-contained `InputTestFixture` copied from `PersonCardPlayTests.Open` (no PlayTestBase) ran two sizes (750x1334 and 1179x2556) in ~4 min; `[Category]` plus `--filter_type category` picked it. UI Toolkit ScrollViews scroll under `InputTestFixture` touch drags (`scrollOffset` reached its max).
- **2026-11-08 · `ChoiceScenePlayTests` flake = the Editor in the background; aborting a run.** [verified] With the Editor unfocused, `ChoiceScenePlayTests` failed 3-4 of 8, a different set each run (dev 5ae0f45 and the #404 branch alike: "a moment is playing", "a touch on the left person answers", "still Drifting"). After `unity command editor.playmode set_run_in_background --enable true` the #404 branch ran 8/8. The project keeps this override on (`AquariumCiv/ProjectSettings/Packages/com.unity.pipeline/EditorPipelineConfig.json`, committed with `m_RunInBackgroundOverridden: true`): leave it on, and if `git status` shows that file changed, put it back with `--enable true` (builds keep the project's own value, off). `unity command editor.playmode stop` aborts a running test run, but `test status` then stays "running" until the next `test run` (which starts fine). A `git switch` refused by local doc edits leaves the old code compiled: check the branch before reading a run.
- **2026-11-08 · Tester polish batch (#492/#493/#494/#327) notes.** [verified] (1) Consequence props are named in snake case (`Consequence_stew_pot_21`), so a match on "Stew"/"Pot" finds nothing; `PlaceEvery` drops two stew pots side by side. (2) `ShowMeUI` doesn't exist yet during a fresh box's first run: a lookup of its `UIDocument` with `First(...)` throws; use `FirstOrDefault`. (3) The living-land first run has no person's rain wish (`RaiseRainWish` only runs with the ecology off), so "the first run's wish bubble" is only reachable on the old slice; on a living box the bubble you see is the mist reward line. (4) In the seed-1234 grown village "Watch them become a town" holds the toast lane, so `GameHud.Toast` never shows there; test caption-vs-toast on a living-land camp (`SimLayoutSource.DebugSkipYears(10)`, toast at y 1417-1519 px on 1080x1920, caption 275-510). (5) `GlassVoice.DebugGather()` at 10 h gave 1 at the glass; `DebugGather(8)` gave 8 (PressHands); measure gaze with `PeopleView.CameraPlanePoint` + `TryGetDollFacing`.
- **2026-11-08 · Polish batch (#327/#488/#493) Editor pass: three traps.** [verified] (1) `ShowMeDirector.GetComponentInChildren<UIDocument>()` finds another document under the director first, not the caption's: find the caption with `GameObject.Find("ShowMeUI").GetComponent<UIDocument>()` (as CardStackPlayTests does); `Q("showme-caption")` on the wrong root returned null. (2) A shot taken a few frames after a line starts catches the speech mark and ring mid fade-in (`KnockReaction.FadeSeconds`) and makes them look faint: wait ~1 s before a look shot. (3) `Tools/offline-csc.py` with only `AquariumCiv.View` compiles against the stale `Library/ScriptAssemblies` Sim/Life and shows false errors (`PlaceKind.Tower`, `SimCore.TowerCardId`) when Sim/Life changed on dev since the last Editor compile: always list Sim and Life too.
- **2026-11-08 · P9 slice Editor pass (#417-#419 phase 2, #423 life slot): four traps.** [verified] (1) Source edits made while a `run-tests.sh` batch runs did not reload the Editor mid-run (Run In Background on, no focus): the batch kept the old assemblies, so recompile before the next batch, and never trust a class run that started before your last edit. (2) Since #419 the `+N rabbits` / `DebugPlaceNearCamp` cheats place the founding pair on the valid cell nearest the FIRE, so the rabbits stand among the people: `RabbitViewPlayTests`' knock opened a CROWD card (its ground point was ~0.5 u from a group; the crowd pick reaches past 0.45 u, so the test keeps 1 u clear of `PeopleView.StandingNow`), and a rabbit fleeing to a far meadow was still running when the test read its spot (wait while `TryGetAct` says fleeing). A test that means the meadow places the pair there itself (`Sim.DebugJarsReady()` + `PlaceLife(Rabbits, cell)`, `PlacePairInMeadow`). (3) `RabbitView`'s first-rabbit sign runs on `Time.unscaledDeltaTime` capped at 0.1 s a frame, so on a slow Editor its 6 s took over 14 s real; wait 20 s for it to end. (4) The kit sheet has a fixed height: a row added to it (the life chooser) overlapped the note on a phone and the title on 750x1334. The chooser now stands in for the note and the other tools while it is open. `PlayTestBase.KeeperPlaces(species)` is the real kit path for placing life (Kit, the life slot, the chooser icon, a tap on the glow, a tap on the ghost); `GlowingCellOnScreen` finds a glowing cell whose tap lands on itself, clear of the HUD. A Bash heredoc with a Python body full of `'''` strings failed with "unexpected EOF" again: write the script with the Write tool. (5) A wait loop on `summary.txt` started in the same chain as `rm summary.txt; run-tests.sh` read the PREVIOUS run's line before the rm ran: wait on the run's own log (`> pN.log`, grep its tag). Newer test `Debug.Log` lines had not reached `Editor.log` (buffered); `unity command console get --tail N --format json` had them. (6) Backticks inside a double-quoted `python -c "..."` in Bash run as commands: keep Markdown text out of inline scripts.
- **2026-11-08 · P9 #424 arrivals Editor pass: four traps.** [verified] (1) A view's objects parented to `BoxView.Root` ("Generated") vanish when a placing changes the land hash and `Refresh()` does a full `Rebuild()` (the thicket reserves its ground): the arrivals now hang under the box's own transform (the root sits at identity under it). (2) Calling `box.Refresh()` from a view's `OnDisable` while the scene unloads builds a NEW "Generated" root, and the teardown's `LeakCheck` fails with "more than one Generated root: a box leaked" in whatever test ran: never refresh the box from `OnDisable`. (3) Killing a `run-tests.sh` while its PlayMode run is mid-flight and starting another at once gave "InvalidOperationException: This cannot be used during play mode" from `SaveModifiedSceneTask` and an aborted run, with `test status` stuck on `running`: after killing a runner, check `EditorApplication.isPlaying` is false (`script eval`) before the next batch. (4) Python edits through a Bash heredoc failed again on C# text with apostrophes ("unexpected EOF"): the session used a small `edit.py <file> <pairs.json>` (exact old/new pairs, keeps CRLF or LF, fails on a count other than 1) with the pairs written by the Write tool; reliable for multi-line C# edits.
- **2026-11-08 · Camera flights run on capped frame time (#425 lean tests).** [verified] `BoxCamera` steps flights with `min(unscaledDeltaTime, 0.1)`, so on a slow Editor (under 10 fps) a 1.4 s lean took ~2.5 s real and a test that waited `LeanSeconds + 0.5` read the zoom mid-flight (0.46 for a 0.28 target). Wait on `!cam.IsFlying` (bounded), not on the flight's nominal seconds. Between species in one test, also wait for `!Leaning && !Gliding && !GlideArmed`: a tap of the life tool on the glow mid-glide stops the glide where it is (a claimed press cancels it unless a lean holds). A CC0 sound search is cheap to hand to a Sonnet sub-agent (Freesound's license filter, the page's own license text, the HQ preview from cdn.freesound.org reachable without login, ffmpeg trim in a separate folder): ~1 min.
- **2026-11-08 · Tester P9 placed-life pass: four notes.** [verified] (1) A throwaway asmdef referencing `AquariumCiv.View.PlayTests` (+ Sim, Life, Game, Game.UI, View, Moments, ShowMe, Cards, InputSystem + TestFramework) can copy `PlayTestBase.KeeperPlaces` into a non-asserting version that logs each step; four categories ran in one `run-tests.sh` call (~45 min). (2) `Debug.Log` from a test lands in Editor.log with its stack trace, so a Monitor grep on "Exception" matches every log line's `EnumerableTestMethodCommand` frame: anchor the grep on the tag at line start (`^\[ap9\] (RESULT|FAIL)`). (3) While the kit sheet is open the Kit button (`hud-clean`) is hidden: a second tap there does nothing; close with the sheet's X or a tap on the world. A tap on the land through the box's open top goes to `GlassVoice.AnswerGround`, not a knock, so `DeerView.KnockAtScreen` never runs: test a deer knock on a real glass pane (`CareView.GlassAt`). (4) A white-stag (or any live life choice) answer by touch: wait for `CardStackView.Model.PeekIs(d.entryId)`, tap `cards-peek`, `cards-next` until the face is a Dilemma, then `cards-dil-answer-0/1`.
- **2026-11-08 · The slice smoke's "cleared patch moves on to the name" failure is frame rate, not code (P9 tester fixes).** [verified] `CareView.EndGrab` reads the release speed in real seconds over the last 0.1 s (`flickSpeed` 0.6 H/s). The smoke flicked each weed with a 0.08 H drag over 2 moves plus the release frame, so below about 20 fps the flick came out too slow and the patch never cleared (the same failure on base in the 2026-11-02 entry). A freshly restarted Editor ran the smoke at about 4 fps in the last moment: it reached only 85 s of the 161 s moment (hurry 4) in its 60 s wait, because the moment steps on `min(unscaledDeltaTime, 0.1)`. The smoke now flicks in one move sized from the measured frame time (`Flick`, logs `[smoke] flick: frame N ms`) and waits 240 s for the shelf picker. Even so, in one ~4 h Editor session the smoke failed 4 of 7 runs at four different, unrelated steps (the patch, the shelf picker, a doll tap, the 240 s whole-slice limit at 253 s) while the Editor slowed from ~90 fps to ~20-40 fps: treat a single smoke failure on a long-lived Editor as noise until it repeats at the same step, and restart the Editor first. `CarePlayTests.FullCleanByTouch` also failed the same way (overgrowth left 0.13 / 0.63) with no care code changed. Two traps: a `test run` started right after `test cancel` or a killed runner sat at `running` with `isPlaying` false and `Time.frameCount` frozen for 11 min (no dialog): check `isPlaying` via `script eval` a minute after any start, `test cancel`, start again. And `run-tests.sh` printed a run as `completed` with the PREVIOUS run's result when its start landed late: trust a smoke result only with its `[smoke] whole slice in N s` line in Editor.log. Also: `restart-editor.sh` quits Unity, and Unity deletes `AquariumCiv/Temp/` on quit, so the tester's `Temp/agent/tester/*.log` and shots are gone after a restart: copy what you need out of `Temp/` before restarting.
- **2026-11-09 · After "Enter Safe Mode?" → Ignore, a plain `unity recompile` can keep reporting the old compile error.** [verified, feedback batch 3] A worker's own edit (`Site.CXc` instead of `SiteMap.CXc` in BoxView.cs) raised the modal; the user saw it before the stall watcher (600 s quiet window) did. After the fix and Ignore, `unity recompile` still showed the stale CS0103 until an `eval` of `AssetDatabase.ImportAsset(<the fixed file>, ImportAssetOptions.ForceUpdate)` plus `UnityEditor.Compilation.CompilationPipeline.RequestScriptCompilation()`; then `EditorUtility.scriptCompilationFailed` was False. Prevention: Editor workers run `Tools/offline-csc.py` on their edit before every recompile, and run `dismiss-dialogs.ps1` after any recompile that doesn't come back. For a quicker alarm, run the watcher with a 300 s quiet window while an agent iterates on code.
- **2026-11-09 · Feedback-3 Editor pass: three traps.** [verified] (1) Run `run-tests.sh` with `OUT=<scratchpad>/runs`: an Editor quit (an interrupted session) wipes `AquariumCiv/Temp/agent/`, summaries with it. (2) A touch play-through that advances time with the mister held at fixed land spots must reset the camera to the default view first (`rig.target = box.transform.position; rig.zoom = 1; rig.Apply()`): after a close-up the spots were off screen and 60 seasons misted nothing. Even on screen, 5 spots x 0.8 s a season left a seed-4242 box 62 % bare with the camp gate shut at year 15, so a pass-sized run can't reach the camp gate, seed, pond or a stage-3 tree by time alone; `Feedback3Playthrough` flags each state cheat it then uses (`[f3] STATE CHEAT`). (3) A per-test watcher made with `HideFlags.DontSave` leaked when the run was aborted (`editor.playmode stop`) and failed the next test's `LeakCheck`; make it a plain scene object after `OpenSlice` instead, and clear leftovers in edit mode (parentless, sceneless DontSave roots, not "Code-based tests runner").

- 2026-11-09 (tester, feedback-3): Game view size for portrait checks: `PlayTestBase.OpenSlice(w, h)` and `SetSize(w, h)`
  (via `AquariumCiv.EditorTools.AgentGameView.SetSize`) set the Game view itself, so `Screen.width/height` follow
  (logged 1080x1920, 1080x2400, 1640x2360). A throwaway asmdef in `Assets/_AgentPlaytest/` can reference
  `AquariumCiv.View.PlayTests` to inherit `PlayTestBase`; run it with `EXPLICIT=1 bash Tools/run-tests.sh`. Gotcha: the
  HUD "History" button opens the time-lapse screen, which `hud.SheetOpen`/`CloseSheet()` don't see; holds made while it is
  open scrub the timeline.

- **2026-11-09 (feedback 3 tfix): `unity` CLI project path from Bash and Python edits.** `--project-path F:\GameDev\AquariumCiv`
  unquoted in Git Bash collapses to `F:GameDevAquariumCiv`; quote it (`'F:\GameDev\AquariumCiv'`) or `cd AquariumCiv` and omit it.
  When patching C# with a Python heredoc, a `"\n"` inside a C# string literal must be written `"\n"` in the Python source (it
  became a real newline once and broke the offline compile). The camera's lean looks at a pivot at `target.y`, not on the
  ground: aim it with `BoxCameraMath.PivotOver` or a spot on higher land sits above mid-screen.

- **2026-11-10 · Feedback-4 run: three notes.** [verified] (1) `watch-editor-stall.sh` with a 300 s quiet window fired during a worker's blocking EditMode Life run: a synchronous EditMode run writes nothing to Editor.log for minutes, and no dialog was up (`dismiss-dialogs.ps1` empty). Use a 900 s window while an Editor worker runs EditMode suites; check for dialogs before acting on a stall. (2) "Expected: Arms But was: Arms" is two enums with one name (`View.PropSlot` and `Life.PropSlot`): qualify the type in the test. (3) run-tests.sh still printed the previous run's totals for short runs (Life showed Sim's 973, Audio 417) in a 10-assembly batch: the pass checked each count against the console's "Run finished" line; the 2026-11-06 count check still applies.

- **2026-11-10 · `OpenQuestionsSignOff`: a play test a person drives.** `PlayTestBase` is an `InputTestFixture`, which isolates the input
  system from the real devices, so a human can't orbit, pan or tap in the Game view. `OpenQuestionsSignOff` therefore does not derive from it
  (own `Open`, no fake Touchscreen) and shows an IMGUI panel (`SignOffPanel`, registered in `UiInput.DebugBlocks` and `UiInput.Add` so a
  click on it never reaches the camera or HUD; the dock clears `DebugBlocks` in its own OnGUI, so the panel re-adds its rect every
  Update/LateUpdate/OnGUI). Start it from the menu "Aquarium Civ/Open questions sign-off" (TestRunnerApi by test name, which selects an
  `[Explicit]` test) or by name in the Test Runner. Auto mode (file `Temp/agent/f4signoff/AUTO`) signs each stop and shoots it.
  Gotcha: `LifePlanner.DebugRackAt` ("Fill fish basket" / "Fish on the rack") recurses into `BasePlace` -> `PlanBase` -> `DebugRackAt`
  (stack overflow, one per frame) when the view hour is jumped while its duty is live; call `Planner.ClearLive()` before `DebugSetHour`.

### 2026-11-10: restart-editor.sh stalls on "Save Scene" with an Untitled scene open
`SaveOpenScenes()` in the restart script opens a native "Save Scene" file dialog when the Editor holds an untitled scene, and the quit never finishes (`unity status` says unreachable). Cancel it with a Win32 `SendMessage(BM_CLICK)` to the dialog's Cancel button (`FindWindow('#32770','Save Scene')` + `FindWindowEx(..,'Button','Cancel')`; UIAutomation Invoke is unsupported). The Editor then quits; run `bash Tools/restart-editor.sh` again to open it (`unity open` isn't supported here). Also: a play test finds props via `ConsequencePropsView.Instance.Standing`; names are lowercase (`Consequence_feather_*`), and `FindObjectsByType<Transform>` doesn't see them.
- **2026-11-11 · Hidden glass still drew lines on the land: the frame's shadow (#577).** [verified] The near-pane fade (#162) dims the frame in `Stylized` by a vertex-colour alpha, but the `ShadowCaster` pass ignored it: a faded rail kept casting its dark line across a sunny meadow (tester #556) and across the lit camp. The pass now collapses a frame part once its fade passes 0.5 (`_AC_FrameFade`). The glass panes never cast (Spawn shadows=false), so the panes themselves had no outline to fix. The lid is a fifth `Glass`-shader cube named `Lid` (no collider, default layer, no grime mask: CareView only binds `Glass*`); `_Axis` 2 maps its UV to XZ and switches the soil-line terms off. `Library` edits to a test file are not compiled until `unity recompile`: a run after an edit without it reports the old assert text. A play test that scans for "the lid is in the way" must pick a screen point whose ray crosses the lid's bounds: the middle of the screen at the default view looks through the front glass, not the lid. The system clock here runs far slower than the tool waits: judge progress by the log, not by `sleep` counts.
- **2026-11-11 · Season look in the Stylized shader (#576).** [verified] One material draws everything, so a season tint can't tell grass from a green shirt by colour alone: `_SeasonSnow` (1 on `BoxView.SnowMaterial`, the ground and chunks) marks the land; elsewhere only vertices with a sway weight (leaves, grass blades) change. The ground's grass is a *mix* of sand and green in the vertex colour, so the mask is the g/r ratio (> 0.9), not `g - max(r,b)`. The new-grass overlay (EcoGround Fresh/Tint) is a separate multiply mesh and needs `SeasonHue` too. Test shots drive the real clock with `EcoDebug.SkipToNextSeason()`; `SeasonLook.HoldPhase` pins the look only. Also: `run-tests.sh ... &` inside a `run_in_background` Bash call dies with the shell; run it as the command itself.
- **2026-11-11 · fb5 fix3 (#569/#573 unseen).** [verified] (1) A debug cheat that plants trees in the sim must pick cells the view can draw: `BoxView.Free` rejects a tree on a path, in a non-grassy clearing (the camp's bare ring is GreenR + 0.12 round the fire), inside another crown (Keeper's grown crown 0.36 u) or near a prop, so "drawn False" in `TreeSpots` for a tree the sim has. `EcoDebug.WildTrees` now passes `BoxView.FreeForProp` to `SimCore.DebugWildTrees`. (2) The view drew a young tree on 45% of its cells and a seedling on 55%: a misted half's saplings did not read at phone size (now 80% / 75%). (3) `run-tests.sh "playmode|Name|name|tag"` is not a filter type: use an empty third field for a test name; and `unity recompile` before it when the run must see new test code (an unrecompiled run happily ran the old build).
- **2026-11-11 · Tester fb5 notes.** [verified] A throwaway test class can derive from `Fb5SeasonShots` to reuse `Stage`; `PlayTestBase.Shot(name)` writes under `Temp/agent/` (so pass `tester/fb5/x`, not `../`), orphan checks live in `LeakCheck`. Never start `run-tests.sh` twice (or with `nohup ... &`): orphaned runners each start their own `test run` and abort the live one with "Playmode tests were aborted because the player was stopped"; kill stale `run-tests.sh` bash processes by PID before a rerun. A full `Feedback5_PlayedByTouch` run takes roughly 20 real minutes.

- **2026-11-11 · CI 'Workflow lint' failed: "could not parse as YAML: invalid leading UTF-8 octet".** A Python edit of `ci.yml` used `open(p, 'w', newline='')` without `encoding='utf-8'`, so on this Windows machine it wrote cp1252: the one "§" in a comment became byte 0xA7. Always pass `encoding='utf-8'` when a script rewrites a file, and keep workflows ASCII. Docker Desktop was off, so actionlint couldn't run locally; CI's lint caught it in 12 s. Watch each CI job as it finishes (`gh pr checks`), not only the whole run: the run was still going on its slow jobs while the lint had already failed.

- **2026-11-11 · Tester fb6 notes.** [verified] A throwaway `PlayTestBase` subclass (asmdef referencing `AquariumCiv.View.PlayTests`) with one `[Category]` per test, run as three entries of one `run-tests.sh` call (~12 min in all), worked at 1179x2556 via `OpenSlice`. `GlassVoice.Knocks` only counts once the tap gap has passed (`FinishKnock`): wait about 0.5 s after the tap before reading it, or use the "!" reactions in a shot. `DilemmaCheats.EverydaySmallNow(Supper)` opens the card stack, so `HeldMomentStage.DebugStageHeldChoice` answers "waiting: the card stack is open" and the box scene waits 30 s before the `StageInBox` fallback. `SliceDebugPanel.DebugVillageEvening` (ForceNextEra) did not start an era moment within 10 frames, so a rail test needs its own way to start one.
- **2026-11-11 · Feedback 6 pass: two traps.** [verified] (1) Edit-mode doll shots and tests (`QuadShots504`, `QuadGrazeTests`) failed on "Destroy may not be called from edit mode": `QuadDoll.Destroy` now uses `DestroyImmediate` outside play mode. A worker can render its own look shots as an EditMode `[Category]` test (orthographic side view into `Temp/agent/<n>/`) when AnimLab has no support for the rig (no quadrupeds). (2) "Village evening dance now" (ForceNextEra) lands in the era's **festival year**, where every evening is a festival evening and overrides other evening plans (the supper pick looked ignored). To test an ordinary village evening, end the festival first (`State.festivalUntilMonth = State.month`; the supper cheats do it).

- **2026-11-12 · Queued `test run` retries keep firing after their shell dies (fb7 Editor pass).** [verified] While an EditMode run holds the main thread the Pipeline can't answer, so `timeout 60 unity command test run ...` gives up client-side, but the request stays queued in the Editor and runs later: run-tests.sh's retry loop (and any wrapper that retries a start) then starts the same run again or cancels the live one ("[PipelineTestRunner] Invalidated previous test run", "Ignoring RunFinished from cancelled run"), and `test status` shows a different assembly's result. Rules: (1) **send one `test run` per run, never retry a start that timed out**; judge it from Editor.log ("[TestResultCollector] Run started" / "Run finished: N total" after your start) instead; (2) `test status` keeps the previous run's JSON until the new one finishes, so check the class names in it, not only the totals; (3) a Bash `run_in_background` job is killed at 600 s (exit 143): run a long batch as a Monitor command (30 min cap) or one run per call; (4) **TaskStop on a Monitor does not kill the bash script under it on Windows**: find it with `Get-CimInstance Win32_Process | ? CommandLine -match <script>` and `Stop-Process`, or it keeps sending starts and cancels; (5) the "Hold on (busy for Ns)... TestRunner.dll" window during a long EditMode run is a progress window, not a dialog to answer. Leaked result collectors (each start logged "Run started" 2-3 times) went away with an Editor restart. Two agents driving one Editor at once caused most of this: check `.agent-editor.lock` and the process list before starting.
- **2026-11-12 · fb7 pass: small traps.** [verified] `BoxCamera` zoom is a distance factor: **smaller is closer** (`CameraReach` 0.2..1.3; a close-up is ~0.25, `OffHome` is `zoom < HomeZoom` or a pan), and `EaseTo` clamps yaw to -30..55. `PlayTestBase.Shot("sub/x")` does not create `sub/`: make the folder in `Setup`. Enter Play Mode Options here reload the domain, so a static set by `script eval` (e.g. `SeasonCalendar.NewBoxShift`) does not reach a PlayMode test: set it in the test's `Setup`/`TearDown` instead. The "Hold on (busy)" window during a long EditMode run is progress, not a dialog.
- **2026-11-12 · Two Editor agents on one Editor, and `pkill` matching itself (fb7).** [verified] (1) An Editor agent that looks stopped may still be running: before starting a second Editor pass, check `ListAgents` and the process list for its runners (`runone.sh`, `run-tests.sh`) and look for fresh status-file lines, not only the lock. Two passes on one Editor cancelled each other's runs and restarts for ~35 min. (2) `pkill -f run-tests.sh` run inside a Bash command matches that command's own shell, so it can leave the real runners alive (they then aborted a PlayMode run with "player was stopped"). Kill by PID from `Get-CimInstance Win32_Process`. (3) `restart-editor.sh` can stop on a "Save Scene" dialog when an untitled scene is open: cancel it (scratchpad `cancel-save.ps1`: FindWindow '#32770' 'Save Scene', send BM_CLICK to Cancel); the quit then goes on. (4) Starting each run with one `unity command test run ... --async_tests true` and following Editor.log's "Run finished" line stayed clean.

### 2026-11-12 — run-tests.sh sat 76 min on a dead PlayMode run
The Editor shut down and restarted during `DeerHuntPlayTests`. `test status` kept a stale `running`, so the batch waited out its
40-min RUN_LIMIT_S and then started the next run against the fresh Editor, which also reported `running`. Fix: the poll loop
now stops the **whole batch** with exit 3 and a `STALLED` line in summary.txt when the Editor log stops growing for
`STALL_S` (default 180 s) during a run, when the Editor's pid changes, or when RUN_LIMIT_S is hit. A background batch
therefore wakes its caller within about 3 minutes of a dead run. Still check in after 1 minute on every run you start.

- **2026-11-13 · TestFlight export: "Failed to resolve the latest game-ci CLI release: GitHub API returned 403".** [verified] `game-ci/unity-builder` v6 looks up its CLI release on the GitHub API without a token, and the anonymous rate limit refused it (run #28, the Linux export job, before any Unity work). `gh run rerun <id> --failed` passed on the first retry (export, archive, sign and upload all green). It is transient: rerun first; if it keeps failing, look for a token input on the builder.
- **2026-11-13 · Kids or adults pushed off the frozen pond.** [verified] Two PeopleView helpers treat every pond cell as unwalkable: `Clear()` (the walk goes to the place's spot instead of a target over water) and `PlayOffLots()`/`Standable()` (play positions are nudged out of cells with `WalkCost == 0`). Anything that stands on the ice (#618) must ask `IceView.Instance.OnIce(p)` in all three, or it ends up on the bank.
- **2026-11-13 · A test-loaded Slice has no day light: every hour looks like noon.** [verified] `DayLightDriver.Bootstrap` is `RuntimeInitializeOnLoadMethod(AfterSceneLoad)`, so it runs on the first scene load only. A PlayMode test that loads `Slice.unity` itself (`LoadSceneAsyncInPlayMode`, as `EcoMistViewPlayTests.Open` does) gets no driver: `DayLightDriver.Status()` says "no DayLightDriver" and `PeopleView.DebugSetHour` moves the people but not the light. Add it like the other views (`box.gameObject.AddComponent<DayLightDriver>()`), end the first run for real (#278 holds the light at 11 h while `FirstRunView.Instance.Active`), then `DebugPauseClock(true)`. Tests built on `PlayTestBase.OpenSlice` already have it. (#624)
- **2026-11-13 · Debug cheats in a manual play session write the real save.** [verified] Play mode started by hand uses `GameClock.DefaultSavePath` (`LocalLow/.../game/box.json`); only the PlayMode tests back it up. `GameClock.DebugEcologyBox`, `ResetBox` and friends reset and save the Editor's box. For view-only checks (`Rebuild`, `Refresh`, reflection on `BoxView`) a manual session is fine; anything that changes the sim goes in a test. If one slips, `box.json.bak` holds the save before the last write. (#624)
- **2026-11-13 · Why did a ground chunk rebuild? / Watching Editor.log for exceptions.** [verified] Every `[BoxView] rebuilt chunk(s)` line now ends with `why <chunk>: <parts>` (base, eco, bushes, pieces, fields, paths, clearings, trees, boulders, bridges, canals): the parts of that chunk's hash that changed (#632). In the Editor the line's stack trace (in `Editor.log`) names the caller of `BoxView.Refresh`. `Fb9Shots` (explicit, category `Fb9Pass`) stages a year-11 camp and logs a minute of idle rebuilds with their parts. When tailing `Editor.log` for failures, match `^[A-Za-z.]+Exception: `, not `Exception`: every test stack line contains `ExecuteEnumerableAndRecordExceptions` and floods a Monitor. The first-run frame tests (`Tester1FixPlayTests.*NoLongFrame*`) sit at their 33 ms limit in a long-lived Editor: base failed at 34.9 ms on 2026-11-13, so rerun the base before blaming a change.
- **2026-11-13 · Patching CRLF C# files from a script.** [verified] Several `Assets/Game/UI/*.cs` files (FeedbackReport, FeedbackSender, SliceDebugPanel) are CRLF while most are LF, so a Python `str.replace` with a multi-line `old` silently misses them. Use a helper that checks for `\r\n` in the file and converts `old`/`new` to match, and assert the match count. Put C# that contains `"\n"` literals into a `.py` file written with the Write tool and use raw strings (`r'''...'''`): through a Bash heredoc, `\n` reached Python as a real newline and the match failed.
- **2026-11-13 · Tester #635/#636 notes.** [verified] A throwaway `PlayTestBase` subclass in `_AgentPlaytest` (asmdef referencing `AquariumCiv.View.PlayTests`) needs its own `[SetUpFixture]`: SaveSandbox switches `PulseQuestionView.On` off only for its own assembly, so set it on (and back up `FeedbackSender.OutboxDir`) yourself. `InputSystem.QueueTextEvent` on an added `Keyboard` does not reach a UI Toolkit `TextField` in Editor play mode (the field stayed empty): set `field.value` and say so. `GlassKeyboard.Debug = true` raises a fake 291 pt keyboard that sheets ride. Game view sizes via `PlayTestBase.SetSize(w, h)` mid-test (750x1334, 1179x2556, 1640x2360) worked. One `unity command test run --async_tests true` per category, followed with a bounded `timeout N tail -f Editor.log | grep -m1 "Run finished"`, was clean.
- **2026-11-13 · TestFlight: an expired Apple agreement, and why a failed upload can't be rerun.** [verified] Build 29: 403 `FORBIDDEN.REQUIRED_AGREEMENTS_MISSING_OR_EXPIRED` at "Export and upload"; the user accepts the new agreement in App Store Connect. `gh run rerun <id> --failed` then fails at download-artifact ("Artifact not found for name: ios-xcode"): the workflow deletes the artifact at the end of every run. Start a fresh `gh workflow run ios-testflight.yml --ref main` instead (build 30 uploaded). docs/testflight.md Notes.
- **2026-11-13 · Staging a village with fields for shots.** [verified] `Fb5SeasonShots.Stage(villageYears: n)` plus `EcoDebug.VillageGate()` and a skip still left a year-8 camp with no farm lots (the living-land gate wants more than the cheats give). For fields, use the `FeedbackShotPlayTests` recipe on a plain slice: `OpenSlice`, `MomentPlayer.DebugGrowVillage(30f)`, `ForceNextEra()`, `SimLayoutSource.DebugSkipYears(30f)`; `Fb5SeasonShots.ToSeason` then steps the seasons (`Fb10Shots.FieldsBySeason`). `DebugJarsReady()` opens jars with no valid ground (the wolves' glow is 0 cells), so it shows the chooser and the hint, not the ground framing.
- **2026-11-14 · A test batch "stuck" after an edit; TaskStop leaves the runner's shells; slow EditMode trips the stall guard.** [verified] (1) Editing a `.cs` under `Assets/` while `run-tests.sh` runs: the Editor imported it at the next PlayMode class, hit a compile error, could not enter play mode, and `test status` stayed `running` with the log silent. Fix the error, `unity command test cancel`, check `EditorApplication.isPlaying` is false, then rerun. Don't edit code during a batch. (2) Stopping a background `run-tests.sh` with TaskStop leaves its `bash.exe` children alive: list them with `Get-CimInstance Win32_Process` filtered on `Tools/run-tests` (exclude your own query shell, whose command line contains the same words) and `Stop-Process` them before the next run. (3) The Life and Sim EditMode assemblies run 4–6 min with no log lines, so the default `STALL_S=180` stops the batch even though the Editor is fine; use `STALL_S=600` for them. The run finishes in the Editor anyway: `unity command test status` reported `completed: 490/490 passed`.
- **2026-11-14 · Tester playtest-1 quick wins notes.** [verified] (1) A `test run` sent right after `unity recompile` can answer "No Pipeline instance found" (domain reload still going) and a wrapper that then tails Editor.log waits forever: check the run file for that line, wait for `unity status` = ready, resend once. (2) Settings slider checks by touch: `ScrollView.ScrollTo` + a few frames is not settled (inertia from an earlier flick keeps moving the sheet ~1 s), so stale rects land drags on the wrong row or on the scrim (which closes the sheet). Re-read the element rect after a ~1 s wait before every drag, and log `scrollOffset` before/after. (3) Notch check in the Editor (Screen.safeArea is the whole Game view): set `hud-safe` `style.top = topPt * 2.75` and `hud-top` `style.top = max(0, 110 - that)` (what `GameHud.ApplySafeArea` does), then measure. (4) Game view 750x1334 / 1179x2556 / 1206x2622 / 1320x2868 via `PlayTestBase.SetSize` mid-test worked.
- **2026-11-14 · `--project-path` with backslashes from Bash; waiting on a batch from Bash.** [verified] In Git Bash, `unity recompile --project-path F:\GameDev\AquariumCiv` reached the CLI as `F:GameDevAquariumCiv` ("isn't a Unity project"): use forward slashes (`F:/GameDev/AquariumCiv`). A foreground Bash wait is moved to the background after ~180 s whatever `timeout` says, so wait on `run-tests.sh` output in bounded ~170 s chunks (`timeout 170 bash -c 'until grep -q ALL-DONE <log>; do sleep 15; done'`).
- **2026-11-14 · Close-up shots of a small prop (#676); a frame part's depth (#671).** [verified] (1) Setting `rig.target`/`rig.zoom` and one `rig.Apply()` drifted off a 0.1 u prop at zoom 0.03 (the pot ended off screen); re-apply target, zoom and pitch every frame for ~1.2 s before the shot, and lower `rig.minZoom` (e.g. 0.02) first or the zoom stops at `CameraReach.MinZoom`. Log `Camera.main.WorldToViewportPoint(prop)` to prove it is in frame (`NightShots.StewPot676`). (2) A material at alpha 0 still writes depth when its pass has `ZWrite` on (Stylized forward): the faded frame cut every transparent drawn after it (the EcoGround wet/snow overlays). Collapse the vertices of a fully faded part in the vertex shader instead of relying on alpha. (3) A heredoc with `<<'EOF'` holding Python with a `'` inside a C# string broke the Bash tool's quoting ("unexpected EOF while looking for matching `''"); write the script to the scratchpad with the Write tool and run it.
- **2026-11-14 · Tester polish-night notes.** [verified] (1) Freezing `PeopleView.timeScale = 0` for a close shot mid-hunt, then putting it back, makes the doll catch up in one frame (0.4–1.1 u "jumps" logged right after each shot): a smoothness check must not freeze the view clock between samples. (2) `EcoDebug.HuntMissThenRetry()` returns a string, not the plan: to follow the hunter, do what it does (`Planner.DebugRetryNext = true; DebugStartHunt(now, out plan)`) and use `plan.hunter`. (3) On the 30 % person card at 750x1334 the body ScrollView is ~52 panel units tall, so a finger drag inside it barely scrolls; tap `PersonCardView.Grab` (the handle) by touch first, then the pencil is reachable. (4) A two-finger `Pinch` through `BeginTouch/MoveTouch` with `queueEventOnly: true` zooms `BoxCamera` (1.0 → 0.48 → 0.23 → 0.20 in three 120→260 px spreads).

### 2026-11-14: close-up shots in a PlayMode test come out at the home view
Symptom: a test sets `BoxCamera.target/zoom/pitch` + `Apply()`, waits a second and shoots, but the shot is the whole box. Cause:
a lean or nudge earlier in the test (placed-life arrival after "First bush now", a moment's `NudgeToward`) armed the glide back
(`ReturnAfterFlight`), and it glides home as soon as nothing holds the view. Fix: set the view every frame for ~12 frames right
before the capture (`CancelFlight` + set + `Apply`), and wait for `LifeArrivalView.AnyPlaying` to end before a scene you want close
(NewStartPlayTests.Png / NewStartPhonePlaythrough.Close).
- **2026-11-14 · Tester new-start notes.** [verified] (1) Scanning `TextElement`s in every panel for "what's on screen" also returns closed sheets (Settings, Licences): their parents are hidden, not the labels; check `worldBound` against the screen or walk up the parents, or trust the shots. (2) Turning `EveningTalkView.AutoStart` back on in a test, then jumping hours with `PeopleView.DebugSetHour`, leaves the evening close banner up for the rest of the test (HUD hidden, the line lane held); a later beat then plays with no line and no lean. Leave it off unless the evening is under test. (3) Taps on `hud-clean` then `kit-life` then `hud-history` in quick succession land on a sheet that is still opening/closing: wait ~1 s and re-read the rects between them.
- **2026-11-14 · First-run step order is not the enum order.** [verified] A living land runs Wipe → Rain → Name, but
  `FirstRunStep.Name` (3) < `Rain` (4): a gate written `Step <= FirstRunStep.Rain` also holds through the Name step. Test the steps
  by name (`Step is Arrive or Wipe or Rain`). Also: TaskStop on a background `run-tests.sh`, then `Get-CimInstance` + `Stop-Process`
  on its shells and `unity command test cancel` (the Editor dropped the Pipeline socket for ~30 s afterwards; wait for `ready`).
- **2026-11-14 · Sign-off walk on the new start: stage the played box.** [verified] Since #656/#677 a fresh living-land box with 50 seasons skipped is a bare camp (87 % bare, no rabbits, pond, trees or fire), so look stops that need rabbits, a stew pot (`DrawPot` wants `FireNow != None`), live rabbit trails (`RabbitView` wants green and field rabbits) or a hunt showed nothing. `OpenQuestionsSignOff.StagePlayedBox` mists, places the jars' groups near the camp, plants the Keeper's tree (`SeedInHand` first: `PlantHere` refuses before the seed milestone), adds a wild tree and calls `NewStartView.DebugFirstWildWoodNow` + `MarkFirstWildWoodSeen` (log fire, no first-wood beat). Auto shots come 4 s after a setup and the camera drifts (moments, leans): a stop sets `hold` (re-applied every frame of the auto wait). The arrival walk lasts only ~5 s, so its auto stop starts the walk from the hold. Extras now shoot `NN_slug_xK_label.png` (one file each).
- **2026-11-14 · One "Aquarium Civ" Editor menu; walkthrough auto shots by number.** [verified] There were two top-level menus, `AquariumCiv/Agent/...` (builders) and `Aquarium Civ/` (the sign-off), and the user could not find the sign-off. Every item now sits under `Aquarium Civ/`: `Open questions sign-off` first (priority 0), the builders under `Aquarium Civ/Agent tools/...`. Shooting single walkthrough stops: write `from,to` (1-based) into `AquariumCiv/Temp/agent/oqsignoff/AUTO`, start the menu item with `script eval` + `ExecuteMenuItem`, and the shots land as `NN_<slug>.png`; delete `AUTO` afterwards or the next manual run auto-answers. Right after `unity recompile` the pipeline can answer "400 Bad Request" or "No Pipeline instance found" for a few seconds (domain reload): wait for `state: ready` before the next call.

### 2026-11-14 — sign-off auto mode: wait on the last stop's row, not on auto-results.md
`auto-results.md` is written when the run starts (the header), so `until [ -f auto-results.md ]` returns after the first stop. Wait
for the last stop's row instead (`grep -q "^| 22\." auto-results.md`). The AUTO range is read once at the start, so deleting AUTO
mid-run is safe.

### 2026-11-14 — checking a new doll move and prop without guessing
AnimBench clip (scratchpad JSON, `style` + `prop`/`slot`, an object for the target) → `bash Tools/AnimBench/run.sh <clip> --no-video`
for timing; `bash Tools/animlab.sh queue <clip>` + `render` for the game's real dolls and props (AnimLab draws no Front-slot props
and keeps a basket in the right hand: judge those in play). A prop mesh alone: render `PegDoll.PropMesh(kind)` with an ortho camera
into a RenderTexture from `script eval` (scratchpad `proprender.cs`). In-game close looks: a sign-off stop extra that steps the hours
until someone does the activity, with the panel folded. The Life test assembly takes ~9 min in the Editor: run it offline with
`dotnet test Tools/SimTests` instead.
- **2026-11-14 · `Tools/pulse-report.sh` died with "f-string expression part cannot include a backslash".** [verified] Python 3.11 rejects `\"` inside an f-string's braces (allowed only from 3.12). The `|` escape now happens in a variable before the f-string. Inside the script's single-quoted `python -c '...'`, use double quotes only.

### 2026-11-14 — a second Editor on a worktree (when `F:\GameDev` belongs to another session)
- **Symptom:** the Editor scripts (`restart-editor.sh`, `watch-editor-stall.sh`, `editor-health.sh`, `run-tests.sh`, `offline-csc.py`) all assumed `F:\GameDev\AquariumCiv`, its Editor.log and its Library, so an integration branch in a worktree couldn't get its own Editor.
- **Fix:** they now read overrides: `PROJ=F:/GameDev-wt/<dir>/AquariumCiv` (project), `EDITOR_LOG=<file>` (the second Editor is launched with `-logFile` there, so the two Editors don't share Editor.log), `LOCK=<file>` (the stall watcher's lock) and `UNITY_LIB=<project>/Library` (offline-csc). `restart-editor.sh` only quits/counts the Editor whose command line has that project path.
- **Seed the worktree's Library** from the main one first: `robocopy F:\GameDev\AquariumCiv\Library <wt>\AquariumCiv\Library /E /MT:16 /XD Bee` (2.4 GB, ~2 min), so the first open is an incremental import, not a full one. [verified 2026-11-14]
- **2026-11-14 · two Editors open: `unity command ...` without a project path fails** ("Multiple Unity Editors"). `run-tests.sh` now exports `UNITY_PROJECT_PATH=$PROJ`; for your own calls set `UNITY_PROJECT_PATH` or pass `--project-path`. Never start two test runs on one Editor: they invalidate each other. [verified]

### 2026-11-15 · `test status` stuck at "running" after killing run-tests.sh
Killing a `Tools/run-tests.sh` mid-run can leave `unity command test status` reporting "running" with play mode off, so the next run refuses to start. Fix: `unity command test cancel`, then `unity command console clear`, then rerun. Don't kill a test run unless it is truly stalled.
- **2026-11-15 · Tester pt1 batch 2 notes.** [verified] (1) The stew pot is a DontSave object: `GameObject.Find("Camp stew pot")` misses it; use `Resources.FindObjectsOfTypeAll<Transform>()` + `activeInHierarchy`. A pot needs a lived-in camp: `EcoDebug.Table(0.3f)`, `Sim.DebugGrowFarWood()`, `NewStartView.DebugFirstWildWoodNow()`, `Sim.MarkFirstWildWoodSeen()`, `SetDownStock()`; it shows from ~16.5 h. (2) "6 dry fish on the rack" (`FishRackView.DebugRack`) plus clock jumps past midnight logged 28 `StackOverflowException` (LifePlanner.DebugRackAt -> BasePlace -> PlanBase loop). (3) Laying the fish- and hide-rack paths together can leave the hide rack with no free angle; test one rack at a time. (4) `PondIce.Force = false` stays set until `null`: reset it before skipping to winter, or the pond never ices.

### 2026-11-15 · Play tests wrote shots into the main checkout from a worktree
23 test and agent-tool files had `F:/GameDev/AquariumCiv/Temp/agent/...` hard-coded, so a run in a worktree Editor wrote (and overwrote) shots in the main checkout. They now use `Application.dataPath + "/../Temp/agent/..."` (the running project). New shot code: use `PlayTestBase.Shots` or that expression, never an absolute path.

### 2026-11-15 · An Editor restart wipes Temp/agent
Unity empties `<project>/Temp` when the Editor quits, so `restart-editor.sh` (or any restart) deletes every shot and AnimLab sheet under `Temp/agent/`. Copy evidence the user or the orchestrator must see out of `Temp` (to the scratchpad or `Tools/AnimBench/out/`) before a restart, or re-render after.
### 2026-11-15 · #700 rack move beat: a plan object in AnimLab, and two traps
- **A multi-person beat with moving props is one pure plan.** `Life/RackMove.cs` (`RackMovePlan`: clock, stands, parts) is what the game, AnimBench (`"atRack": "<object id>", "role": "Lifter|Carrier"` on a segment; object `"kind": "rackmove"` with `state` kind/fx/fz/oldAngle/newAngle/cargo/fresh/start) and AnimLab (`LabObject.rack`, `RackMoveMesh.Build` each frame) all run. Clips: `Tools/AnimBench/clips/700-*.json`.
- **Tent plans from the arrival can still be "running" at 10:00 in a PlayMode test** (a rule that waits on `tentPlans` never started): guard on the kind of thing that needs it (hides only).
- **`Assert.AreNotEqual` has no float tolerance overload**; use `Assert.Greater(Mathf.Abs(a - b), eps)`.

### 2026-11-15 · #705 washing line: AnimLab/AnimBench line objects, and two planner traps
- **A new prop that is a mesh (not a PropKind) goes into AnimLab as an object kind.** `"kind": "line"` with `"state": {start, chore, stay, cloths, taken, fadeAt, seed}` (clip seconds; `fadeAt` is a clip time, -1 none) draws the game's own `LaundryLines.Build` through `LaundryView.LookReal` (prep.py copies the state into `lab.json` as `line`, `LabObject.line`). A doll stands at it with `"atLine": "<id>"` on a segment (`count` = its cloths); AnimBench does what `PeopleView.LaundryStand` does (the side steps are part of the beat, so the style stays `HangWash`). AnimBench draws the line as a grey dot: look at AnimLab's sheet. Clips: `Tools/AnimBench/clips/705-*.json`.
- **Crowd people have negative keys.** Planner code that means "nobody" with `-1` or `>= 0` matches the crowd member whose key is -1. `LaundryLine.NoTaker` is `int.MinValue`.
- **Offline compile after a merge can fail on a stale `Library/ScriptAssemblies` copy** (`GameHud` lacked a method that the source has): name `AquariumCiv.Game AquariumCiv.Game.UI` before `AquariumCiv.View` in the offline-csc list.

- **2026-11-15 · Tester run 2 (pt1b) notes.** [verified] (1) A throwaway play class in `Assets/_AgentPlaytest/` can subclass `PlayTestBase` if its asmdef copies `AquariumCiv.View.PlayTests.asmdef`'s references plus `AquariumCiv.View.PlayTests`; `OpenSlice(w, h)` sets the Game view size (Screen.width/height follow), so 1080x1920 and 1179x2556 need no manual resize. Run it as its own `[Category]` through `run-tests.sh "playmode|<Category>|category|tag"`. (2) In History, while a caption is up `tl-close` is hidden (zero rect) and the only X is `tl-cap-close`; a test that taps `tl-close` then is tapping nothing. (3) `LivedInCamp`-style staging on seed 4242 can leave the land 98 % bare, so `Sim.DebugGrowFarWood()` reports 25 trees that the box does not draw and no woodcutters ever start: check the box shot, not the return string.

- **2026-11-15 · #658 view half (Sonnet worker).** [verified] The land is not centred on z = 0: every pan bound in CameraGlass / CameraReach / BoxCameraMath / CameraRail is an OFFSET from the centre (x = 0, z = Land.CZ), so callers clamp (z - CZ); tests that built a camera target at z = 0 start off-centre now. `DeepBoxShots` (Explicit, PlayTests) shoots the new box, the camp frame, a grown 44-row box (debug panel "Grow a 44-row box" = `GameClock.DebugGrowFrom44`), the back glass, the mountain and the shelf to Temp/agent/658/. A baseline for a PlayTest failure without a second Editor: `git checkout <base> -- AquariumCiv/Assets Tools`, recompile, run, then `git checkout HEAD -- AquariumCiv/Assets Tools` (the branch never changes).

- **2026-11-15 · #668 depth in UI Toolkit (the bottom bar).** [verified] UI Toolkit has no box-shadow or gradient. What worked: the
  button's own background and border cleared, then child layers in order (a 9-sliced `GlassShadow.png` past the edges, a darker
  "lip" offset 3 pt down, a face with `ToolFace.png` stretched, then a `Label` for the word). A button's own text draws *under* its
  children, so with layers the text must be a child label (`GameHud.Tool` / `SetWord`); keep `button.text` for tests and draw it
  clear. `-unity-slice-scale` needs a unit (`0.4px`), a bare `0.4` is dropped with a warning. A ring on a layered button goes on the
  face layer (`.kg-tool--on > .kg-tool-face`), not on the button. Background images are clipped by `border-radius`.

### 2026-11-15 · #708/#709 view: AnimLab follows for things, timed cheats, and three traps
- **AnimLab live follows for things, not dolls.** `"follow"` now also takes `"fish"` (FishView's school centre, aimed at the water),
  `"glass"` (the side fish on the pond's wall, the camera aimed at their height: pair it with `"pitch": 8` for a look through the
  front pane), `"nest"` (NestView's nest) and `"fishgrab"` (the kids at the pond's edge, B39.c). `"play"` averages every kid at play in
  the box, so with more than one group the camera wanders: use a game's own follow. Clips: scratchpad requests of the #708/#709 run.
- **A cheat that must happen on camera:** setup steps have ~2 s of game between them and before `Begin`, so a beat started by the last
  step is over before frame 0 (the fly-off was gone). Schedule it instead: `NestView.DebugLater("lay"|"hatch"|"flyoff", 3.5f)` fires in
  game time, which the recording's `captureDeltaTime` steps.
- **All live clips of one `animlab.sh live` share one play session:** state carries over (a nest built by one clip stands in the next,
  so the 0.6/0.8/1 growth only shows in a fresh session). Render a clip that needs a fresh box on its own call.
- **Trap: the view's season is the view day's, not the sim's.** `EcoDebug.SkipSeasons` moves the sim month; kids' play at the water asks
  `LifeClock.SeasonOf(pv.Now.day)`, which only follows at the next midnight. Set the hour to 23.97, let the game run, then set the day's
  hour (tests: `FishNestPlayTests.ToSeason`). `EcoDebug.WaterBreaksNow` itself passes seasons: make the water before choosing the season.
- **Trap: a fresh living land has five grown-ups and no kids**, and skipping years doesn't grow it (pop stays 5). `SimCore.DebugAddKids(n)`
  (panel: "Two kids join the camp") adds children for the kids' beats.
- **Trap: the box's solid material culls back faces.** `LifeLooks.FishShape`'s body is wound downward (the arrival's transparent shadow
  material draws both sides); with `box.SolidMaterial` only the tail showed. Its `FishPart.Body`/`Tail` pieces are now two-sided.

### 2026-11-15 · #692 camp uses: AnimLab live clips of a cheat-started scene
- **A cheat started by the last setup step is half over at frame 0** (each step leaves ~2 s of game before `Begin`). `CampCheats.Later(2f, () => CampCheats.X())` runs it in game time instead; `CampCheats.StageCamp(hour, kids)` stages a lived-in camp (no `EcoDebug.Table`: a new pond sends everyone to look at it and the scene holds them) and sets `CampLife.OnlyCheats`, so no natural use (a pot lifted off, a sniff) crowds the clip. Follow `"camp"` = the newest forced scene's lead actor. Requests: `Tools/animlab/clips/692-*.json`, one per `animlab.sh live` call (fresh box each).
- **Trap: a person held by a new-start scene (`PeopleView.StartHook`) or a placed-life scene (`LifeSpot`) ignores every other cue.** A cheat's use now takes them from a new-start scene; natural uses never borrow anyone those hooks hold.
- **Debug a scene's cast** with a setup step `return AquariumCiv.View.PeopleView.Find().Camp.DebugCues();` (each member's activity, part and drawn spot).
- **2026-11-15 · The pt1b Editor ran out of memory after ~6 fresh AnimLab live sessions** (`Could not allocate memory: System out of memory!`, a "Fatal Error!" dialog with only Quit; the Editor process held 23 GB private). **Cause:** `AnimLabLive.Shoot` made a new readback `Texture2D` every frame (its two cameras alternate 480x360 and 360x360, so the size check never matched) and never destroyed the old one: two textures (~2.2 MB) a frame, found with `Resources.FindObjectsOfTypeAll<Texture2D>()` grouped by size and hideFlags (271 + 271 DontSave after a 9 s clip). **Fix:** one readback per size. After the fix a live clip leaves ~12 textures (2 MB). [verified]
- **2026-11-15 · A "save scene" dialog the user had to answer, and Safe Mode from a test file.** [verified] (1) `restart-editor.sh` quit with `EditorSceneManager.SaveOpenScenes()`; after a live AnimLab run was stopped mid-way the open scene was AnimLabLive's untitled empty one, so the call opened Save-As (the user saved `Assets/temp file.unity`; `_Recovery/` came from the earlier out-of-memory crash). It now saves only dirty scenes that have a path, then `EditorApplication.Exit(0)`. Don't commit either file. (2) Writing a new `.cs` while a live batch runs gets it compiled at the next play-mode exit: a compile error there drops the Editor into Safe Mode, where the Pipeline is gone (`unity pipeline list`: serverReachable false). After fixing the file, Safe Mode only recompiles when the Editor window gets focus: `(New-Object -ComObject WScript.Shell).AppActivate(<pid>)` triggered the refresh. Compile new test files offline first (`Tools/offline-csc.py ... AquariumCiv.View.PlayTests`) and add them between batches.
- **2026-11-15 · #692 part 1 clip review: three traps in camp-use clips.** [verified] (1) **A huge red blob in a clip was the kids' ball**: a kid borrowed by a camp scene stays the holder in its ball game, so `KidPlayDirector.DrawBalls` kept the ball at its hands, sized by `MinBallRadius` for the close camera (doll-sized). The ball now hides while its holder is `Camp.Busy`. Find a stray object with a probe: enter play with `AnimLabLive.EnterPlay/Load`, run the setup, then list active renderers by name and bounds from `script eval`. (2) **A "splash" at a kid in a fire scene** was `PeopleView.WorkHit` resolving the doll's hit against its *plan's* place (a kid playing at a puddle: droplets): a doll in a camp scene no longer fires WorkHit (the scene fires its own effects). (3) **A cheat that aims at the pot used its cold spot**: `meals.Pot` is `PotAt ?? hot`, and on the cheat's frame `PotAt` still held the cold spot, so the kid stopped 0.15 u short: cheats use `meals.PotHotSpot` and clear `PotAt`. Also: after a forced scene ends, `CampLife.FocusNow` keeps the last focus (the AnimLab camera wandered off), and `CampScene.holdFocus` keeps it on the thing (the pole, the pot). Each `animlab.sh live` clip here took 30-45 s; restarting every 3 clips cost ~1 min.
- **2026-11-15 · #692 part 2 (the Keeper's tree visits): live-clip traps.** [verified] (1) **`sim.DebugTreeStage(4)` + `box.Rebuild()` drew the tree 17 s late**: Rebuild uses the layout the box already has; `EcoDebug.TreeStage(4)` refreshes it through `SimLayoutSource` (`CampCheats.GrowTree` uses it). (2) **The kids' ball showed as a big red block** in AnimLab clips: `KidPlayDirector.MinBallRadius` sizes it for `Camera.main` (the game's far camera), not AnimLab's close one. Set `AquariumCiv.View.KidPlayDirector.BallMinPixels = 0f` in a clip's first setup step, beside `HitFx.MinPixels`. (3) **A fresh camp pitches its tents and goes to bed in the dusk hour** (Hammer@Home with `a.tent` set, then Sleep), and a person in a tent phase ignores camp cues: a long dusk clip (B32.d's 30 s) pauses the view clock (`DayLightDriver.DebugPauseClock(true)` as the last setup step before the cheat; the pose clock still runs). (4) **The doll's armR swings out on the side counter-clockwise of its heading seen from above** (a hand meant for the trunk went out the other way); B32.b and B32.e use that. (5) A cheat's result line is in the Editor log as `[CampLife] later: ...` (grep it to see who was cast).
- **2026-11-16 · #692 parts 2-3 and the splash fix: live-clip traps.** [verified] (1) **`FishView.DebugShadows()` said "0 fish on the pond" right after a season skip** (the eco fish exist; the school's view is built a moment later): call it again in a later setup step (708-kid-edge's request now has two extra `DebugShadows` steps). (2) **A doll's `lean` tips it forward**: lean +90 lies face down with the head toward where it faces; lying on the back is lean −90 (`Lie` style is face down too). A log roll is `roll = 90` (on the side) with `lean` turning about the body's length, since `tilt = Euler(-lean, 0, roll)` applies the roll first. (3) **AnimLab clips show dark discs with white middles near kids**: those are `Ring` puffs from the kids' own puddle play (`StageCamp`'s mist makes puddles), not a camp use; probe with `HitFx.Instance.LastKind` from `script eval` in play mode. (4) `AnimLabLive.EnterPlay` fails with "Could not find a part of the path ...prev-scene.txt" after a restart wiped `Temp/agent/animlab`: `mkdir -p` it first. (5) The B32.d/e shot tests skipped when no grown-up was free at dusk; the tree cheats now stage the nearest grown-up drawn (`CampLife.StageGrown`) and say each grown-up's state when none is.
- **2026-11-16 · #692 p3 readability pass: AnimLab puffs were sized for the far game camera.** [verified] (1) **The "big black discs" in AnimLab clips** were puffs whose outline (`perPx * 1.5`), pixel floors and ring line were computed from `Camera.main` (the game's default view, ~0.008 u a pixel at 1179x2556): in AnimLab's close camera a 2-px outline is a fat dark ring, a steam blob turns into a grey disc over a kid. `HitFx.DrawCamera` (null = `Camera.main`) and `HitFx.Instance.Redraw()` now let `AnimLabLive.Shoot` rebuild the puffs for its own camera before each render. Most dark discs near grown-ups in camp clips are **work-hit Dust** (`HitFx.OnWorkHit` from `PeopleView.Drive`), not rings: find a puff's caller with a temporary `Debug.Log(System.Environment.StackTrace)` in `HitFx.Spawn`, then grep the Editor log. (2) **Probe a live clip without recording:** `bash Tools/animlab/probe.sh <request> <lines.txt>` = `AnimLabLive.EnterPlay/Load`, the request's setup steps, then C# probe lines (`WAIT n` between) such as `Camp.DebugCues()` + `Camp.LandMarks()`; that showed B34.b's actors walking 1.1 u to a far boulder for the stones (the clip saw only them standing by the tree). (3) **Camp uses on a sapling** now pick one clear of the glass and of every grown crown (`CampLife.ClearOfGlass`, `InView`); "Land: a wild tree and saplings" plants three such saplings (`EcoDebug.SaplingsWhere`) when the beside-the-Keeper's-tree ones are all under its crown. (4) A live render while you `unity recompile` (or save a `.cs` that compiles at the play-mode exit) loses the next clip of the batch ("the Editor is not ready"): edit code only between batches.

### 2026-11-16 · Batch 3 tester fixes: a harness's own frame, and reading a hitch in the Profiler from a play test
- **A "HITCH" in a tester log can be the tester's script.** The batch 3 tester's ~1 s frame "on the first seed tap" (12 of 12) did not
  reproduce with the game's own path (kit tile, real touch, first run played, 3 visits): the tap frame is 10-15 ms. The long frame sat
  between the script's in-hand shot and its tap, where its helper searched the screen for a seed spot; a 40 px scan of
  `EcoMistView.GroundPoint` + `TreeCellFor` alone costs ~230 ms. Before chasing a hitch, time the same step through the game's own path
  (`Batch3TesterFixesPlayTests.TheFirstSeedTapHasNoLongFrame`). The tester's harness logs to the Editor log with a `[b3]` prefix (its
  class and line are in the stack under each line), even after its files are gone.
- **[untested: no long frame came to read] Profile a long frame from inside a play test** (no window needed): `UnityEditorInternal.ProfilerDriver.enabled = true;
  Profiler.enabled = true;`, then on a slow frame read `ProfilerDriver.GetHierarchyFrameDataView(ProfilerDriver.lastFrameIndex - k, 0,
  ViewModes.MergeSamplesWithTheSameName, HierarchyFrameDataView.columnTotalTime, false)` and walk `GetItemChildren` for items over N ms.
- **Find who leaned the camera:** a temporary `Debug.Log(System.Environment.StackTrace)` in `BoxCamera.LeanIn` named the callers
  (NewStartView's first logs and arrival, LifeArrivalView); the camera's state per 2 s (`Leaning`, `GlideArmed`, `Gliding`, `IsFlying`,
  `CampFrameView.Status()`) showed the glide being cancelled by `LifePlaceView.FrameGround`'s `FlyTo`.

### 2026-11-16 · Batch 3 leftovers: a probe's shot frame reads as a doll pop, and a random world under a pixel test
- **A "doll pop" right after a shot is the shot's own frame.** `Batch3CheatPassShots` measured each doll's step per frame against
  0.12 u. The frame after `Shot()` takes 120-220 ms (the capture), so a walk (0.8-0.95 u/s) or a kid's run steps 0.10-0.17 u in it with no
  snap. Every step over 0.1 u in two full passes sat on that frame (t = shot + 0.12 s). The probe now logs each step over 0.1 u
  (`[b3pop]`: who, ms, u/s, activity) and counts a pop only past 1.1 u/s (the fastest a doll is drawn), and only between two frames the
  doll was out in both (back from a tent or into view is logged as "back in view"). `PeopleView.StepWatch` (a static hook, null in play)
  reports a drawn step over `StepWatchOver` with PeopleView's own dt and why (jump, snapAll, inTent, play, pair, camp).
- **Find a dark blob in a shot:** `HitFx.Instance.DebugLive()` lists the live puffs (kind, where, age, scale, ground) at the shot
  (`[b3fx]`). The pole-dare's "dark ring in the grass" was a hoe's Dust (a grown-up at the garden), 0.06-0.09 s old: four young blobs
  with a near-black outline (`SoilRim`) over the pop flash's near-black band, not a Ring puff.
- **A pixel test on a new world needs a pinned seed.** CarePlayTests' glass test made a new world with a random seed, and the grime
  pattern follows the seed (`GlassMask` weights): the one spot it measured read 74, 40 and 33 on the same code. Pin
  `GameClock.DebugNextSeed` before the scene loads (reset it in `finally`) and measure where the pattern is dirtiest, not at one fixed point.

### 2026-11-16 · #692 parts 4-5 clips: four live-clip traps
- **A cheat's herd or pond far off the camp's frame.** `EcoDebug.Table(0.3f)` (`CampCheats.PondReady`) floods ~420 cells, and its
  edge cells near the camp may all sit in front of the glass margin: searches that demand `ClearOfGlass` (2.4 u from the front pane)
  found "no pond". Rank such spots instead (clear of the glass first, else the nearest inside the box: `CampLife.PondEdge`, `BankNear`).
  The deer cheats hold the herd grazing behind the camp as the camera sees it (`DeerView.DebugGrazeAt`, calm: no alert from people)
  so watchers stand side by side across the screen; beside the camp they stacked along the view, one hiding the others.
- **Anything drawn on a pond uses its own surface** (`box.layout.eco.waterY`), never `Land.WaterY`: after a raised table the rings,
  the leaf boat and the skipping stone drew under the water.
- **Width floors in pixels must be computed for the camera that renders.** The swing's ropes took a 2 px floor from `Camera.main`
  (the far game camera): in AnimLab's close camera they became a pale wall. Cap such floors in box units too.
- **A fresh StageCamp raises its tent during the first ~15 s**: tent clips (peek, toy, door, lanterns, moths) add eight no-op setup
  steps (`return "waiting for the tent to stand";`) so the tent stands at frame 0. Tree clips under a grown crown use `"pitch": 16`
  (the 38° close camera sat inside the crown). Watch for the fish rack popping out of view in rack clips (FishRackView, not fixed).
- `Tools/animlab.sh live` took ~45-70 s a clip here; 3 clips then `restart-editor.sh` (~40 s) kept the Editor healthy for 60 clips.

### 2026-11-16 · #692 p5 retakes: AnimLab clips that missed their own use
- **A cheat's walk ate the clip.** Forced camp uses pick the nearest free doll, often 1.5 u off: the walk is capped at 9 s, so B45.a's throw
  came after its 9 s clip ended (no rings). Live requests now take `"lead": s` (AnimLabLive, prep.py): warming goes on (unrecorded, at most
  30 s more) until the camp use playing now is that many seconds before its hit (`CampScene.a`, `CampLife.UntilA`), and the camera snaps onto
  it. The cheat must start during the warm-up: the driver sleeps ~2 s after every setup step, so a `Later(2.0f, ...)` fired before
  recording began; the retakes use `Later(4.0f, ...)`. A use with no `a` (B44.b, B45.c) needs one set, else the lead is met at once.
- **Dusk clips were shot in daylight:** `DayLightDriver` holds the light at 11 h while `FirstRunView.Active` (AnimLab's load did not end it).
  Add a step `FirstRunView.DebugSkipAll()` after `StageCamp`, then `PeopleView.DebugSetHour(h)` again; `DayLightDriver.Status()` must not say
  "held at day for the first run".
- **Probing CampLife's drawn marks:** `FindObjectsByType<MeshFilter>(Include)` returned none of the "Camp part 5 mark" objects
  (DontSave); `Resources.FindObjectsOfTypeAll<MeshFilter>()` finds them. A doll's pose offset has forward = −z.
- **The name stone in a camp box** (B51): `DilemmaCheats.Toggle(true)`, `Raise("camp_remember")` (it kills the oldest if nobody has died),
  `AnswerOnCard(0)` (the stone).
- **FishRackView pop:** "Fish on the rack" sends someone to take the fish down, and the rack hid ("not wanted") between the last fish off and
  the pile; it now stays once it has stood (`ThingSince("rack")`). `FishRackView.HideWhy` says why it is hidden. For clips that need the fish to
  stay use `CampCheats.FishStay()`.

### 2026-11-16 · #693 choice props: worktree runs of run-tests.sh, and every thing in one camp box
- **`Tools/run-tests.sh` waits on `F:\GameDev`'s Editor by default** (`PROJ` defaults to `F:/GameDev/AquariumCiv`): from a worktree Editor it
  sat in its 300 s ready wait with no output. Pass `PROJ=F:/GameDev-wt/<dir>/AquariumCiv EDITOR_LOG=<its log>` (as for `restart-editor.sh`).
  [verified]
- **Every choice's thing in a camp box for a clip:** `CampCheats.EveryThing()` (= `ConsequenceCheats.PlaceEvery`) stands one thing per
  option, village ones too (they fall back to the fire's ring or the edge), so the village props' uses can be shot without a village. Some
  kinds stand twice (two stew pots, baskets, staffs, pegs); the #693 cheats take the first drawn. The axe stump stands at the edge (2+ u
  out): its clips need a `lead`. [verified]

### 2026-11-16 · #694 dogs and wolves: night clips and the visiting wolf
- **A fresh `StageCamp` at 19.4-20.2 h has no grown-up free at the fire** (they pitch tents and go to bed): "two grown-ups needed by the fire"
  in the `[CampLife] later:` line, and the clip showed only the dog. Night clips now stage at 18.8 h + `DebugPauseClock(true)`, and the
  wolf cheats walk any drawn grown-up (`StageGrown`) and kid to the fire first. [verified]
- **A planned wolf point can be correct and still off every frame**: the drive-off planner first stopped the wolf at the camp's edge
  + 0.85 (2.6 u from the fire in a spread camp). Find it with `bash Tools/animlab/probe.sh <request> <lines>` and
  `CampCheats.DogStatus()` (the visitor's spot, each scene's focus and cast) plus `GameObject.Find("Visiting wolf")` renderer bounds.
  The wolf now stops at the first clear point past the firelight's edge. Even in frame, a grey wolf at dusk does not show at phone
  scale: the spec's eye glints need a glowing material (the Stylized solid is lit only by the fire). [verified: probe]
- `Tools/animlab.sh live` reads a request's JSON when the batch queues it, but a `.cs` edited mid-batch is compiled at the next play
  exit/restart: edit code only between batches (as 2026-11-16 above). Old AnimLab logs rotate at each `restart-editor.sh`: read a clip's
  `[CampLife] later:` line before the next restart. [verified]

### 2026-11-16 · #695 village uses: a lived-in village for clips, and the crowd's key -1
- **A living-land village does not grow by skipping years.** `ForceNextEra` + `SimLayoutSource.DebugSkipYears(60)` left one home and a
  well (pop 5-12: wood comes only from grown wild trees and births need food). `CampCheats.StageVillage(hour, town, kids)` ("Jump: a village
  box" / "Jump: a town box") feeds the sim between short skips (`State.population` 26, `wood` 2000, `food` 200, five 3-year skips): 8 homes,
  the well, the windmill, the lumber mill, 4 fenced fields, barns, market, tavern, church; the town adds the workshop and stalls and
  `DebugBuild("Bakery")` (its 20 slots fill before the bakery comes by itself). It ends the era's festival year. [verified]
- **`CampLife.Nearest` returns -1 for "nobody", but -1 is a person: the crowd's first member** (crowd keys are -1, -2, ...). In a village
  most grown-ups are the crowd, so every cheat said "no grown-up free" while -1 stood there (the camp code has the same blind spot for the
  crowd). The village picks with its own list (`CampLife.VPick`, `VillageScenes.Nobody` = int.MinValue). [verified: probe]
- **What a living-land box can never have:** no smithy, kiln, potter, pasture, beekeeper's meadow, timber yard, watermill, orchard, jetty,
  quarry or dyer (they answer the Keeper's shaping gifts, `Settlement.KindFor`), and no bridges (they stand where a path crosses a dug
  channel). Check `GameHud.KitTool` before planning a use at one of them.
- Writing a `.cs` while `Tools/animlab/probe.sh` runs recompiles under it: the next probe's setup ran in a camp ("not a village"). [verified]
- **Village clips: the uses played on the game camera's side, AnimLab filmed from another.** `CampLife.ToCam` reads `Camera.main`
  (the game camera); AnimLab's own camera has the request's yaw. A request now sets `AquariumCiv.View.CampLife.LabYaw = <its yaw>f` in its
  first setup step, and `CampCheats.FrontYaw(PieceKind.X)` + `AnimLabLive.YawOverride` turn the camera to a building's door (the bakery).
  A village is full of roofs: the well's roof hides its camera side from above (gossip stands at its sides; pebble clips use pitch 55),
  a house in front hides the well from a low camera, and a kid sitting in a field is lost in the crop (seats are now searched off fields).
  [verified]
- **A cheat that casts someone a staged moment holds (`PeopleView.StagedSpot`, `LifeSpot`) gets nothing:** PeopleView draws them at the
  moment (`tenting`), never at the camp cue; the kids walked back to it. `CampLife.VPick` skips them (`HeldElsewhere`). [verified: probe]
- **`restart-editor.sh` sat 10 min twice when a `.cs` had been saved during the live batch before it** (the quit waited on the compile).
  Edit code only between batches; restarts between batches took 35-50 s. [verified]
- **2026-11-17 · b58c: a staged moment took a cheat's cast mid-scene.** The probe (`CampCheats.VillageDolls()`) showed the bakery kids'
  activity turn to Watch@Fire/Market (`PeopleView.StagedSpot` true) a few seconds after the cheat cast them: PeopleView draws a staged moment
  over a camp cue, so they walked off to it and the clip saw nobody at the door. A cheat's own scene now wins (`CampLife.CheatHolds`, checked
  before `StagedSpot` and `LifeSpot` in PeopleView.Drive); a natural village use drops a member a moment takes. [verified: clip]
- **2026-11-17 · Tester batch 3 (pt1b) notes.** [verified] (1) A worktree branch that is checked out in another worktree (here `p9/batch3` in `F:\GameDev-wt\batch3`) can't be switched to in pt1b: `git switch --detach p9/batch3` gives the same code. (2) A per-frame "watch" in a throwaway `PlayTestBase` subclass (doll feet from `TryGetDollFeet`, box-local via `box.Root.InverseTransformPoint`, fire = `box.layout.pieces` of kind Fire, props = renderer bounds of `ConsequencePropsView.Instance.Standing`, wolves = `WolfView.Instance.WorldPositions`) finds clipping and fire hits that the cheat tests don't; `CrowdAvoid.KeepOut` leaves people exactly on the 0.20 rim, so count "in the fire" below ~0.18. (3) `CampCheats.StageCamp` boxes on seed 4242 have no deer: a deer-count check needs `CampCheats.DeerWatch()` first (it places 3). (4) Game view 1179x2556 through `OpenSlice(1179, 2556)` as before; Editor frame rate there was ~45-110 fps in a camp and ~12 fps in a staged village.

### 2026-11-23 · `animlab.sh render` says "queue empty" for live clips
Batch-3 clips (`Tools/animlab/clips/69x-*`, `714-*`, `721-*`) carry a `"live"` section, and `render` skips those (`grep -L '"live"'`), so a queue of them only prints "queue empty". Use `bash Tools/animlab.sh live`: it renders them all in one play-mode session through their cheats (six clips ~5 min). [verified]

- **2026-11-24 · Tester B3 seat pass: checking "nobody walks through a thing".** [verified] Per frame, take every doll's `TryGetDollFeet` point into the prop's own space (`ConsequencePropsView.Instance.Standing[id].InverseTransformPoint`) and test it against the prop's mesh bounds (all child `MeshFilter.sharedMesh.bounds` corners in that space): inner 70 % of the footprint and below half the height = inside it. Log each scene member's box-local spot every 0.5 s too; that showed which planned spot sat inside the hull. One-frame "jumps" over ~0.12 u lined up with `ScreenCapture` frames (a shot stalls a frame): don't count them without a picture. Contact sheets of many 1080x1920 shots: `python -I sheet.py` with PIL (centre crop + tile) instead of opening each shot. Edit-mode `Mesh` count grows ~40 per play run from `DontSave` runtime meshes (Camp_PropUse_*, Camp_StewPot, Prop_*) built again after each domain reload; that is Editor accumulation, not a scene leftover.
## 2026-11-15: close-issue.sh needed python, which this shell lacks
`Tools/close-issue.sh` parsed board JSON with `python`, which is not on PATH in the agent shell, so cards could silently stay out of Done. It now uses `gh --jq` only. The board had drifted (61 open issues missing, 82 without status); fixed in one pass, see workflow.md section 2.
- **2026-11-24 · Tester batch-3-fixes pass (pt1b) notes.** [verified] (1) Game view sizes via `PlayTestBase.OpenSlice(w, h)` / `SetSize` as before (1179x2556, 750x1334). (2) `GameUiPanel.AcceptInputUnfocused(true)` sets `GlassMotion.Instant`, which turns off the Kit wiggle and the dot's pulse: set `GlassMotion.Instant = false` for motion shots, then frame-grab with `ScreenCapture.CaptureScreenshot` every frame. (3) With the bushes in hand, a tap off the land puts the tool back ("off the land: put back"), so a refusal sweep must skip non-ground points or it ends after one tap. (4) A fresh box does not grow a pond by touch misting within a game year (table cap 12 x 0.0003 per season vs 0.13 below ground): use "Water breaks now" for pond-edge checks. (5) A per-frame "feet closer than 0.03 u for over 1 s" watch plus a close shot at the pair (freeze `pv.timeScale`) catches dolls standing inside each other.
- **2026-11-25 · Tester night-1124 pass (pt1b) notes.** [verified] (1) `KeeperPlaces` asserts a glowing cell on screen; at the home view a fresh box's ducks had none ("a glowing spot on screen to tap ... -1"): place the non-tested species with `sim.DebugPlaceNearCamp` (setup) and keep the touch placing for the one under test. (2) On a fresh bare box, Deer/Wolves `DebugPlaceNearCamp` returns -1 (no ground) even with the jar forced ready: for a full-box count use `CampCheats.StageVillage` + `CampCheats.AnimalsReady()` + `EcoDebug.AddRabbits(12)` + `SkipSeasons(4)` (gives 6 rabbits, 5 deer + fawns, 3 wolves, 4 fish, 3 frogs, 2 ducks drawn). (3) `UQueryExtensions.Query<VisualElement>(root, className: "kit-tile").ForEach` returned nothing from a test while `Query(...).ToList()` on `kit-tile--shut` worked: use `.ToList()`. (4) The Editor's 50 parentless DontSave roots after many runs are all "Code-based tests runner" (the test framework), not box leaks.
- **2026-11-25 · #722 story cheats that play now, from any box.** [offline-compiled; Unity run pending] (1) A held moment playing blocks every moment cheat ("a moment is playing"), and the panel's "End staged moments" (`StagedMoments.StopAll`) only stops the planner-staged kinds: a Story moment's CampScene stayed playing. `HeldMomentStage.DebugEndPlaying()` stops every staging and finishes the sim's playing moments. (2) `StoryMoment.ReadyForCheat(sim, pv, season, water)` is the common ground: end moments, let a held choice go, `CampLife.CutForCheat()` (every camp use cut, so the cast is free), the season (`EcoDebug.SkipToNextSeason` moves the sim month, so the ground's snow follows; then `PeopleView.DebugSetHour` sets the view day to the sim month, so the view's season follows at once, no midnight wait), the pond, a day hour. (3) A cheat's line used to name whoever the sim picked by the year (asleep, hunting, in a tent: "Esk isn't free"); `SimCore.DebugCastable` (set by the view around the call, null in play) makes the picks prefer someone `CampLife.CanCastNow` and `LifePlanner.FreeForHeldMoment` say yes to. (4) A stale `StagedMoments.LastCaption` from a refused cheat looked like a wrong caption: assert the cheat's result first. (5) Filming a scene for a GIF: `StoryEventShots.Film` eases `BoxCamera.target` to `CampLife.FocusNow()` and solves the zoom from the projected doll height (`CampFrame.DollHeight` x `CameraReach.DollScale`) to ~80 px; set `minZoom` low first or `BoxCamera.Step` eases the zoom back up.
- **2026-11-26 · Polish night 1: four tooling notes.** [verified] (1) A watcher that exits on any `dismiss-dialogs.ps1` hit fires on Unity's own progress bars: "Hold on...: Importing assets", "Reloading Domain" (both with buttons `Cancel | Skip Transcoding`), and "Hold on (busy for N s)...: Waiting for Unity's code in UnityEditor.TestRunner.dll" while long EditMode tests run; and `NO_UNITY` during a restart. Treat those as normal (only a bar stuck 5 min is a stall). (2) `dotnet test Tools/SimTests` takes ~9-10 min now (2204 tests): a `timeout 600` around it kills it mid-run and prints "Test Run Aborted" after a partial "Passed!" line; give it 2400 s, in the background. (3) `PlayTestBase.OnLog` now keeps 14 stack lines: 4 stopped inside UnityEngine and hid the real caller (the BookPlayTests ribbon error was `LaundryView.Tick` touching a GameObject destroyed by a box rebuild). (4) `Tools/AnimBench` does not build on dev (CampScenes6 → `ConsequenceMeshes`, CampScenes4 → `DeerView`/`CampLife`, DogScenes → `PegDoll`, the `Mathf.Acos` shim, StoryScenes → `CharmTie`): workers fell back to scratch csproj files; issue filed.

**2026-11-26: board cards without GraphQL.** When the GraphQL limit is spent, `gh project` and `close-issue.sh` fail, but the Projects REST API works. Use `gh api users/TommasoRibaudo/projectsV2/18/items?per_page=100 --paginate` to list items (`.content.number`, `.id`). To set Status, PATCH `.../items/<id>` with `{"fields":[{"id":435356603,"value":"41a92f1c"}]}`; the option ids are Done 41a92f1c, Backlog 049ba022, Ready 2e97cbdc, In progress 1e45f9be and Review 9de750fb. To add an issue, POST `.../items` with `{"type":"Issue","id":<issue database id>}`. Pass the bodies with `--input -`.
- **2026-11-26 · "Plan says walking, doll stands still" is usually a camp use holding the doll, not a frozen walk (#788).** [verified] A frail elder marked `moving` by the plan at 8.2–8.9 h had doll speed 0 for 40+ s: `PeopleView.DebugSpotOf(who)` showed `by [camp:SitRock ]` (the B35.a boulder use took her mid-walk and she sat on the rock 20 s). The plan's position was continuous (a pure scan of every walk minute for three village seeds found no stall). Shot and measurement code that picks walkers from `pv.Activities` must skip dolls whose `DebugSpotOf` says `camp:`, `play ` or `pair:`. Also: a walk's speed is the route over `WalkHours`, which `MaxWalk` caps at 0.6 h (times the pace): on long routes everyone walks faster than `RealWalkSpeed`, so compare a frail and a healthy walk on the same route, not against the constant. Occlusion checks: buildings are not in any collider a `Physics.Raycast` sees, so a raycast "clear" line can still be behind a roof; a C# triangle test over every mesh renderer gave 7/7 false "blocked" and froze the frame for minutes. Unsolved: use a depth-buffer read or the hide-and-compare test with time frozen.
- **2026-11-26 · AnimBench can play a camp scene's pose, and the doll's arms are mirrored (#789).** [verified offline] (1) A clip segment's
  `"pose": "<name>"` lays a CampPoseFn over the move on the segment's own clock (`LastEveningScenes.PoseOf`; add a name there for a new beat), as
  PeopleView lays a CampPart's pose, walking too; it is how a new camp-scene pose gets a clip and a motion test without the Editor. (2) The doll
  faces its local −z, so `armR` is on the doll's own **left** (and `armR.z` positive swings it out to that side): a pose that reaches for someone on
  the doll's left uses `armR`. The first HelpUp sheet showed both helpers reaching away from the elder; check the sheet before trusting a side. (3) A
  View/Tests file whose code is all in View/Beats can run offline: add it to `Tools/AnimBench.Tests/AnimBench.Tests.csproj` (LastEveningScenesTests).
- **2026-11-27 · Filming a camp scene (#789 last evening): four traps.** [verified] (1) A CampPart's spot is chased at `speed * 1.1 + 1.5 x the gap` (capped 0.75 u/s, `PeopleView` "the use's pace"): a long walk written as one part runs most of the way at once and then stands. A slow walk (the elder's frail walk home) must move the spot on in short steps (`LastEveningScenes.Track.PacedWalk`, 0.3 s; the pose keeps one clock over the whole walk). (2) Holding the clock for a pose search (`pv.timeScale = 0`) holds the scene's clock, not the dolls' steps toward their spots: a search started at a walk's start let the walk finish before the first frame. Search once before the beat, and cut to a new yaw without a search later. (3) A dusk tent raising, a staged spot or a placed-life spot planned after the cast took the last evening's people off the ring (`DebugSpotOf` showed `by []` with `tent Raise`): `CampLife.LastEveningHolds` now outranks them. Log `pv.TryGetActivityOf` with `DebugSpotOf` per cast member every 2 s; it found this in one run. (4) A dog the cheat makes is not drawn until the camp's draw pass, after the cast that same frame: cast the elder's own dog from `DogNow` (its spot, else by the fire) instead of waiting for `DogAt`. Also: `unity recompile` sometimes answers `HTTP 400: Bad Request` yet the Editor recompiles (check `Library/ScriptAssemblies/*.dll` times and the Editor log's "Reloading assemblies").
- **2026-11-27 · Judging a camp scene's poses from the front (#789 v2).** [verified] (1) AnimBench clips take `"camera": {"yaw", "pitch"}`: with the
  fire at the origin and the seat at +z, **yaw 28 looks at the family's faces** (the camera on the fire's side) and yaw 208 at their backs; pitch
  24 shows arms and a lean back that pitch 34+ hides. (2) `Tools/AnimBench.Tests` compiles `View/Tests/LastEveningScenesTests.cs` against the
  shim `Vector2`, which has no `Angle`: use a dot product in tests it shares. (3) In the box, `LastEveningShots789` frames at 24–32 degrees from
  `YawFrom(fire - seat)` (that **is** the front: `BoxCamera.Apply` puts the camera on the `out` side and the doll's front is local −z); at the old
  46–58 the sitting dolls showed caps and headbands only. (4) A paced walk from where the pair-pose left the helpers runs a diagonal the whole way
  (they hid each other from the front): start each walker abreast of the elder. (5) Contact sheets of the shot JPGs (picked by `scene.txt` time) at half size (375 px
  wide) are a fair stand-in for "readable at phone size"; crop the full 750 px frame to judge a pose.
- **2026-11-27 · Tester polish-2 pass (pt1b) notes.** [verified] (1) Measuring the #783 lean: `HeldMomentStage.Instance.AnyPlayingStaging()` gives the staging; `st.Cast(list)` fills the cast's box-local spots, which `WorldToScreenPoint` puts on screen; log `HeldMomentLean.LastWhy/LastLook/Leans/Cancelled` and compare `BoxCamera` target/zoom/pitch/yaw before and 4 s after the scene. A throwaway `PlayTestBase` must set `HeldMomentLean.Enabled = true` after `OpenSlice` (it turns the lean off) and `DebugForget()` before each scene (the 20 s cooldown). A two-finger move by `BeginTouch/MoveTouch` on two ids cancels it (`Cancelled` +1, no return). (2) A per-frame "jump" watch over `StandingNow` must drop a doll's last spot when it leaves the list (indoors): otherwise someone who walks into a house and out of another reads as a 3-4 u jump. (3) The quick question sheet (#636) shows up in a staged box a few minutes in and covers the bottom ~22 % of a 750x1334 shot; answer or close it before judging framing near the bottom.
- **2026-11-27 · Two held moments can play at once; a lean must stay with its own (#776/#783).** [verified] In a village with its life on, `StoryMoment.DebugPlayNow` (and the statue cheat) started the raising while a Newborn moment also played (`sim.PlayingMoments()` showed both). The newborn's `HeldMomentLean.Begin` took the lean from the raising: the camera slid to the newborn and went home when it ended, 16 s into a 32 s raising. `HeldMomentStage.AnyPlayingStaging()` returns only the first staging, so a test that measures "the scene" through it can watch the wrong one: log `Moment.kind#id`, `StagingCount` and `sim.PlayingMoments()` on every change. Also: a story staging's `Focus`/`Cast` must name its own `CampScene` (`camp.FocusNow(scene)`, `camp.CastDrawn(scene, list)`): the plain ones read `CampLife.Latest`, the newest use. `HeldMomentLean.LastWhy` now says "the scene ended" / "no camera" when it lets go, so a silent release is no longer silent.
- **2026-11-27 · Tester #774/#789 pass (pt1b) notes.** [verified] (1) Game view 750x1334 / 1179x2556 via `PlayTestBase.OpenSlice(w, h)` as before. (2) A text check that measures every shown `Label` (`MeasureTextSize` vs `contentRect`) and pairwise label overlap flags scrolled-out tree faces and scroll content under the card's tabs: only trust it next to the shot. (3) A History tap opens the time-lapse (`TimeLapseScreen`), not the book; leaving it open makes later doll taps miss (no doll on screen) and a debug "Barren box" then starts the first run under the old box's time-lapse bar, where the wipe strokes never land: close it before anything else. (4) The last evening is not a `HeldMomentStage` staging, so #783's lean never moves the camera for it; at the home view of the seed-4242 living land the elder is ~16 px at 750x1334. A two-finger pinch (two `BeginTouch`/`MoveTouch` ids about the fire's screen point) right after the cheat keeps the camera at the zoom floor for the whole scene (elder 64 px at 750, ~104 px at 1179). (5) `resolvedStyle` has no `overflow`; read `style.overflow` (inline only) or test against the parent's bounds.
- **2026-11-27 · #789 tester fix: three traps.** [verified] (1) A `run-tests.sh` started with a shell `&` from the Bash tool dies when the call
  returns, but the Editor run it started goes on; the next run then hits "This cannot be used during play mode" and `test status` sticks at
  "running". Fix: `unity command test cancel`, `console clear`, rerun with `run_in_background`. Never start it with `&`. (2) AnimBench.Tests
  compiles `View/Tests/*.cs` against its own Unity stand-in, which has no `Vector2.Angle`: use `Acos(Dot)` in tests the builder shares.
  (3) A seated doll in a camp scene was turned to the planner's chat partner (`a.partner` within 0.6 u), not the part's `face`: a camp
  part's face now wins in `PeopleView`'s facing step. Measure facing with `PeopleView.TryGetDollFacing` against the way to the camera.
- **2026-11-27 · Polish batch 1127 (#799-#803): three notes.** [verified] (1) A UI Toolkit element built this frame (a card tab's rows after `ShowTab`) reports `resolvedStyle` defaults (`whiteSpace` Normal) for a frame or two even with a laid-out `worldBound`: wait 3 frames before asserting a USS-set style. (2) The HUD toast, the scene captions and `PersonCardView`'s overlay share one panel (`GameUiPanel.Settings`), so `panel.visualTree.Query(className: "kg-toast" / "kg-caption")` from the overlay finds them in the same coordinates (`PersonCardView.PlatesOn`). (3) `CampLife.LastEveningNow` can't be ended by `HeldMomentStage.DebugEndPlaying` or `CutForCheat` (it is story-held): a test that plays several held-scene cheats in one box puts the last-evening ones last (`StatuePlayTests.TwoHeldCheatsBackToBack`). Long `run-tests.sh` batches go through a Monitor (Bash background jobs die at 600 s).
- **2026-11-27 · Bisecting a PlayMode failure in a borrowed worktree.** [verified] (1) An untracked test file in the Editor's worktree (pt1b's `TesterPolishNight1.cs`) calls newer APIs, so any older commit checked out there fails to compile: the bisect floor is the commit that added them, or test an old change by reverting it on top of the tip. (2) After a `test cancel` (or a run killed mid-way, or a run sent right after `recompile`) the next run can wedge in `running` with "Too many instant steps in test execution mode: ExitPlayModeTask" and no log growth: `test cancel`, `console clear`, wait ~15 s after `recompile`, then start the run. (3) `console get` keeps compile errors from an earlier checkout until `console clear`: clear before reading it as the verdict on a new commit.
- **2026-11-27 · A frozen Editor and the scene-backup dialog.** [verified] A PlayMode test hung the main thread (a full core busy, no log, every Pipeline call timing out with 504); `restart-editor.sh` can't quit it, so with the user's OK the process was ended (`Stop-Process -Id <Editor pid>`; its untitled worker processes went with it). On reopen Unity asks "Recovering Scene Backups" (Yes / No). Yes is the safe answer: it only copies the backups into the untracked `Assets/_Recovery/` (never commit it). The buttons don't support UIA Invoke: post BM_CLICK (0x00F5) to the button's NativeWindowHandle.
- **2026-11-25 · Tester #722 story-events pass (pt1b) notes.** [verified] (1) A sequence of all 16 "Stories (#722)" cheats in one lived-in box fits one `[UnityTest]` (~12 min at 750x1334, ~15 min at 1179x2556); log each cheat's return line: "queued: ... (<why>)" means it did not start, and `StoryMoment.LastWhy` names what holds the queue. (2) The story asks answer by touch exactly like other dilemmas: `CardStackView.Root.Q("cards-dil-answer-0/1")` after `DebugAskNow` (it opens the card itself, mode Open). (3) A per-frame "feet closer than 0.03 u for over 1 s" watch over every standing doll (not only the cast) catches watchers crowding into the scene's people; confirm with a full-size crop, the sheet tiles are too small. (4) Copy `Temp/agent/<run>` to the scratchpad before deleting the throwaway folder; the `_AgentPlaytest` save sandbox needs its own `[SetUpFixture]` (`GameClock.SaveFolderOverride`).
- **2026-11-30 · Test workflow reshape (#817): five tooling facts learned on the way.** [verified]
  1. **A Monitor tool script reaches PreToolUse hooks as a plain `Bash` call** (tool_name "Bash", tool_input only command + description; no timeout field, and the transcript doesn't have the call yet when the hook runs). The no-poll hook can't tell it from a foreground loop, so a Monitor script starts with `# monitor`.
  2. **EditMode assemblies write nothing to Editor.log until they end** (Life.Tests: ~13 min of silence). The stall guard gives EditMode runs `STALL_EDIT_S` (1800 s); a 420 s window stopped a healthy run.
  3. **Two Editors at once (pt1b + the baseline's, 3.7 GB) left 3.8 GB of 32 GB free** and Claude Code killed the background baseline for low memory. `test-baseline.py` needs 8 GB free to open its Editor and yields below 3 GB.
  4. **A fresh `OpenSlice` could load the previous test's box:** the old scene lives until the new one has loaded, and its first run saves at every step after OpenSlice deleted the save (Bundle5 seed 7531 "loaded ... year 0"). Each fresh OpenSlice now gets its own save folder.
  5. **Seeding a new worktree's `Library` with a copy of another worktree's (same Unity version, near commit) skips the first full import:** 2.7 GB copied in a few minutes; the Editor opened in ~2 min.
- **2026-11-30 · Test runs stalling one after another in a long Editor session.** [seen, cause not proven] In one Editor session (opened 22:21, 22 domain reloads, a second Editor open on a worktree, 7.6 GB RAM free) three PlayMode classes stalled in a row: `ChoiceScenePlayTests` twice (play mode on, frames advancing at ~120 fps, timeScale 1, but the test coroutine no longer stepped, so its unscaled-time `Until` never timed out; #841), and `StatuePlayTests` after a TearDown with play mode already off. After `Tools/restart-editor.sh`, Statue (7/7, 511 s), Travellers and the smoke test passed. When a second class stalls in one session, restart the Editor before blaming the code. After the stall guard stops a run, play mode can stay on and `test status` stays "running": `editor.playmode stop`, `test cancel` and `console clear` before the next run, or it fails with "This cannot be used during play mode". `NewStartPlayTests` has silent waits of up to 150 s, so run it with `STALL_S=400`.
- **2026-12-01 · #655 frame cost: where it went and the fix.** [verified, Editor numbers] `FrameCostProbe.WhereTheFrameGoes` (Explicit, run with `bash Tools/shot.sh FrameCostProbe.WhereTheFrameGoes`; rows go to `Temp/agent/frame-cost.tsv`) loads the living-land camp and village (seed 7), turns vsync and the frame cap off, and measures 300 frames with each layer off in turn. The glass, shadows and post-processing barely move the CPU cost (shadows halve the draws and triangles, but that is GPU work). The people were the cost: in the village (34 planned) `PeopleView` took 8-10 ms of a 17-20 ms frame, and it grew over a minute. The profiler markers in `PeopleView` (`People.Replan/Animate/Scenes/Dolls/Look/Place/Hooks/PositionAt/Slot`) narrowed it to `LifePlanner.PositionAt`. Offline (`Tools/SimTests/PositionAtBench.cs`, Explicit), each call cost 148 us, and 2 x 25 us of that, several times a call, was `SimCore.EcoPondCells` / `EcoGrownTrees`: `EcoModel.Live()` counted all 3,600 cells on every read (`Sync`, `IsValidPlace` and `SettlePlacePositions.Ready` each ask). **Fix:** `Live()` keeps a copy of the cover and recounts only when the bytes differ, compared 8 at a time (a `ReadOnlySpan<byte>.SequenceEqual` is vectorized on .NET 8 but byte by byte on the Editor's Mono, which kept 90 us a call). Village before → after: frame 16.8-20.2 → 11.9 ms, scripts 12-15 → 7 ms, `PositionAt` 2.9-6.2 → 0.24-0.36 ms, with no growth; camp 11.0 → 9.5 ms. The rest of the village frame: dolls' posing ~1.5 ms, look 0.3, the scene systems 0.25-0.7. The phone numbers before/after still need a device build (the issue's "done when").
- **2026-12-01 · Making sounds without ears (#447).** [verified] Freesound's search page lists CC0 hits without login
  (`/search/?q=...&f=license:"Creative Commons 0"`; each result has `data-sound-id`, `data-duration`); the sound page (`/s/<id>/`) states
  the license and holds the `-hq.mp3` preview URL. To cut without listening: a 50 ms RMS envelope plus an autocorrelation f0 track (numpy)
  finds the events and tells a howl's steady pitch from noise; an `ffmpeg showspectrumpic` grid of the results (no `drawtext`: it segfaults
  here without a fontconfig) shows clicks and steps (the child's "scale" was stepped notes, not a glide). Loudness: match the loud part's
  RMS (frames within 20 dB of the loudest) to the existing cue's, then cap the peak; `ebur128` reads -70 LUFS for clips under 0.4 s.
  ffmpeg's `rubberband` stretch drops the tail unless the input is padded (`apad`), and then flushes a full-scale burst at the end of the
  padding: cut the stretched output to the first few seconds before using it. A pitch contour (a howl from one sung note) is a
  time-varying resample in numpy (cumulative read rate), fitted to the stretched source's length.

### 2026-12-01: offline-csc passes a test file that Unity rejects (missing asmdef reference)
`Tools/offline-csc.py` compiled `Tests/PensTests.cs` (#431) with no errors, but Unity failed with CS0234 ("Life does not
exist") and the restart then sat at the **Enter Safe Mode?** dialog until restart-editor.sh gave up after 10 min. Cause:
`AquariumCiv.Sim.Tests.asmdef` didn't reference `AquariumCiv.Life`, and offline-csc doesn't check asmdef references
for test assemblies. Fix: add the reference. After you edit an asmdef, `unity recompile` alone isn't enough: run
`AssetDatabase.ImportAsset(<asmdef>, ForceUpdate)` through `unity command script eval`, wait for `ready`, then recompile.
In Git Bash give `--project-path F:/GameDev/AquariumCiv` (forward slashes): `F:\GameDev\...` arrives with the
backslashes stripped.

### 2026-12-02: an `Until(cond, "..." + x.Status())` message is stale
The message string is built when `Until` is called, i.e. when the wait **starts**, not when it times out. #441's
WolfNight test showed "no wolf watching yet" for hours of debugging while the wolves were watching the whole time; the
real gate was elsewhere (no thrower within reach). Pass a `Func<string>` or read the status after the wait fails
(`yield return Until(...)` then `Assert.Fail(x.Status())` in the timeout path) when the message must say what's true at the timeout.

### 2026-12-02: media to keep lives in F:/GameDev-media/, never under AquariumCiv/Temp
Sign-off media under `Temp/agent/signoff-p9` was lost around 16:54. Unity empties `<project>/Temp` whenever the Editor quits
(`restart-editor.sh`, the 120-reload auto-restart in `run-tests.sh`/`shot.sh`, a crash), and several tools clear their own
folders there: `SaveSandbox` (`playtest-save`, at the start of every PlayMode batch), `AnimLabLive.Load` (`animlab/save`),
`animlab.sh` (`out/<clip>/frames`), `QuadReel`, `StoryEventShots`, `PolishNight1MediaShots`, `HeroWishProof`. This time the
Editor had been up since 15:08 (no restart) and the 15:14-15:24 paving shots in `Temp/agent/paving` survived; no repo code
deletes `signoff-p9`, and `Temp/agent` itself changed at 16:54:38, 20 s after a GlassPlayTests rerun and 40 s after
`SaveSandbox` reset `playtest-save`: consistent with a shell `rm -rf`/`mkdir` of the folder by an agent. Either way Temp is
scratch. Shots, sheets and recordings that the user or a sign-off page needs go to `F:/GameDev-media/<topic>/`: in a play
test use `PlayTestBase.Media` (the repo's sibling `GameDev-media/`, `AC_MEDIA` overrides) and pass a rooted name to
`Shot(Media + "paving/x")` (`PavingShots861` does); copy AnimLab/AnimBench output there before you link it.

### 2026-12-03: p9 sign-off live clips, AnimLab follows and cheats you press twice
- `AnimLabLive` follows now also take `"fire"` (the camp's fire point), `"spear"` (dolls `SpearFishingView.Wading`) and `"go:<A>|<B>"`
  (the middle of active objects whose name starts with a part: `go:Hunting wolf|Raven`). Requests: `Tools/animlab/clips/p9/*.json`
  (made by a script; one `animlab.sh live` per request, restart every 3). A setup step can arm a per-frame probe: an
  `EditorApplication.update` lambda from `script eval` that writes a file under `F:/GameDev-media/` (see p9-429-spear's).
- **Many camp cheats place first and only play on the second press** ("ducks called: press again in a moment", "a thicket placed by
  the camp: press again"): call the cheat once as a setup step, wait, then `CampCheats.Later(3f, ...)` it. Ducks need longer than
  3 x 2 s. The duck pen, fish pond and weir uses need a village (`StageVillage`) with water (`EcoDebug.Table(0.3f)`). `SetSnare` must
  finish before `CheckSnare`. The pen guard needs 'Wolves at the pen now' + 'Ask: pen' first. See the `[CampLife] later:` line in Editor.log.
- `ShowMeDirector.BubblesOn = false` did not stop the big sun bubble over the church bench clip. Village clips at pitch 58 still lost the
  square behind roofs: use `CampCheats.FrontYaw`/`AnimLabLive.YawOverride`.
- `run-tests.sh` filter_type is empty (name), `assembly` or `category`. "test" matches nothing, and the summary then repeats the last run's result.

### 2026-12-03: p9 reshoot: why live clips missed their scenes, and the new AnimLab live options
[verified] Four causes, each fixed in the tool or the request (`Tools/animlab/clips/p9/make_reshoot.py` writes the requests):
1. **The duck cheats had no pond.** `StageCamp` makes no water, so `Ducklings`/`EggRun` said "ducks called: press again" for ever
   (`EcoPondCells` 0, ducks shown 0). Call `EcoDebug.Table(0.3f)` first (it skips a season: set the hour again after). `EggRun` then said
   "no eggs: the flock is at its floor" with the 2 ducks the cheat places: set `sim.State.eco.ducks` to 8 first.
2. **`go:` follows found nothing:** `Object.FindObjectsByType` skips `HideFlags.DontSave` objects, and the wolves' holders (Wolves, Pack
   hunt, Wolf trail, Wolf night) are DontSave. The follow now walks `Resources.FindObjectsOfTypeAll<Transform>()` (scene objects only).
3. **The wolves run on `Time.unscaledTime`, which `Time.captureDeltaTime` does not slow** (measured: capture 1/600 s, `Time.time` +0.86 s
   while `unscaledTime` +5 s). WolfView, PackHuntView, WolfTrailView and WolfNightView therefore played sped up while frames rendered
   slower than real time. Live option `"realtime": true` waits each frame until 1/fps of real time has passed (use fps 20).
4. **The pen guard needs the 'Ask: pen' answer:** with a grown dog the circling leaves `DuckPenGuard` None. A request sets
   `sim.State.eco.penGuard = 2` (Dogs, what the answer does) before `PenGuardNow`.
New live options (`prep.py` passes them): `"waitFollow"` keeps warming (at most 30 s more) until the follow finds its thing; `"cutaway"` hides
every renderer between the camera and the focus (roofs, walls, trees; not dolls, not things wider than 2.5 u); `"hide": "RitualBubbles|..."`
hides objects by name prefix (the sun/note/heart symbol bubbles are `RitualBubbles`, which `BubblesOn = false` leaves on). A setup step may
be `{"until": "<C# expression>", "match": "<regex>", "tries": N}`: `animlab.sh` polls it every 2 s instead of fixed "waiting" steps (the
expression may press the cheat itself, e.g. `SetSnare()` until "a snare set at"). Windows Python prints CRLF: strip `
` before `seq`.
Start `animlab.sh live` with the Bash tool's `run_in_background`, never a trailing `&`: the `&` job outlived its call half-way, and when
play mode was stopped under it, its next steps ran in edit mode (`Begin` made `AnimLabLiveCamera` in the scene: delete it).
More learned on the takes: the game clock runs ~0.5 h per real second between setup steps (set the hour again right before the
cheat, or a 10 h hunt starts at night); a new pond's Arrival watch holds a cheat's fisher at Watch@Arrival (wait for no Arrival activity);
`go:Wolf ` also matched "Wolf things" (PeopleView's holder at the origin, which halved the focus): name the dolls (`go:Wolf 0|Wolf 1|...`);
the pack hunt clip found its wolves only as the first clip of a session; `lead` waits 30 s for scenes that are not CampScenes (the pen guard).
Still missed after the retries (signoff-p9/index.md): #429 the spearer stands dry at the bank stand in the hand-driven recording, #441 knock
(the wolves stand inside the den's trees), #443 no trailing wolf drawn.
- `OpenBox` defaults to 1179x2556; pass w/h for 1080x1920. `Shot` at other sizes changes the Game view size, which IMGUI and UITK follow.

### 2026-12-03: tester playthroughs from a fresh box (long loops by touch)
- A tester loop that skips seasons (`EcoDebug.SkipSeasons(1)`) lands in the evening close (`EveningTalkView`), which **hides the HUD**:
  the next Kit tap fails ("Kit opens the kit"). Tap the land once (e.g. 0.5 W, 0.12 H) to leave the close before any HUD tap.
- The era moment's Watch tap opens "Wipe for a clear view?" when the glass is grimy: tap `moment-wipe-no` (Watch anyway) or wipe first.
- The knock only lands where the tap ray hits a **glass pane**; a tap on a wolf seen through the open top is a ground ring, not a knock.
  Aim knock taps below the front rim.
- A per-frame probe MonoBehaviour (doll drawn position vs building rects, `SquareFurniture.Covers`, stall footprints, fire ring, frames
  over 250 ms) added by the test is a cheap way to catch people inside things during a long watch. Farm rects include their fields: ignore them.

### 2026-12-03: clipfix5 verify: live follows of wolves, and a knock test that passes when wolves vanish
- `go:` follows match by name prefix: `"Pup "` also matched the camp dogs' pups ("Pup <name>") by the fire. Wolves are `Wolf <id>` / `Pup <id>`:
  list the digits (`Wolf 0|...|Wolf 9`) instead.
- `"cutaway"` hid the followed wolves themselves (it spares only `PegDollView`; a QuadDoll has no component). `AnimLabLive.CutAway` now spares
  anything under an object the `go:` follow names. [verified: compiles; the knock clip still missed for another reason]
- p9-441-knock: the game side works (a per-frame `EditorApplication.update` probe writing `WolfView.LocalPositions` + `Status()` to
  `F:/GameDev-media/signoff-p9/441/knock-probe.txt` showed both wolves step out ~0.7 u, look, bolt, gone ~5.5 s later), but the recording
  camera swings from the den to the fire at the knock. Unsolved: debug the `go:` focus at that moment next.
- `WolfNightPlayTests.TheKnock_*` would pass even if knocked wolves vanished at once (it only waits for `Shown <= far`); it now waits for
  `WolfView.KnockStepMax` (the step out of the trees) before the alert shot.

### 2026-12-03: polish-p9 resume: a restart mid-batch, plaza walk tests, choice shots, the knock camera
- **A machine restart killed the Editor mid-batch.** `run-tests.sh` reported the stall, but `AquariumCiv/Temp/agent/test-runs/summary.txt`
  went with it (Unity wipes `Temp/` on the next open). Copy a summary you still need out of `Temp/` before restarting; after a restart,
  reopen the Editor, re-take the health gate and rerun only the classes whose results were lost.
- The sim walk grid marks a cell blocked when its **centre** is on a stall. On a yawed plaza the counters' cell-centre mask sealed the lanes
  and the front (seed 7: one plaza cell crossed). `Settlement.OnAStall` now tests with `-TownStalls.WalkInset` (0.02): five route cells.
- `PeopleView` keep-off (`footKeep`) for **walking** dolls made walkers brake around each other (9 brakes per walker-minute in
  `CrowdsEaseAroundEachOtherInTheTown`). Walkers stay on the path net; keep-off is for standers only.
- Small plazas (under ~0.65 wide): the old `0.6 * hw` test called side counters "back" ones and a side counter stood past the plaza's front,
  on the green. `TownStalls.IsSide(w, x)` is the one test now (sim, view facing, tests), and the side row's z is clamped inside the plaza.
- Two market scenes could pick the same counter front (StallBuy + StallBrowse on one spot: "no two dolls on the same spot" in `ADay`).
  `CampLife.StallFree` checks `ThingBusy` and the browsing list.
- Seed 4242 has no plaza ("no room beside the market hall"): plaza shots use seed 7 and `PlazaNow` after `StageVillage(town)`.
- **Choice shots: `Config.dilemmas` is off in the Editor**, so `DebugRaiseLifeChoice` returns null. Set
  `GameClock.Instance.config.dilemmas = true` in the shot, then poll with `Until`.
- **#441 knock camera, solved:** the `go:` follow lost its wolves as they slipped behind the den trunk, and `AnimLabLive.Focus` then eased
  to (0,0), the camp, which looked like "the camera swings to the fire". A lost follow now holds its last spot. `go:` also logs
  `[AnimLab] go: follow frame N: count: names` whenever the matches change: grep Editor.log for it when a follow drifts.
- **2026-12-02 · Blender headless `--factory-startup` keeps the default cube** (and camera/light): a scene script must delete
  `bpy.data.objects` first or the cube fills the render. **ffmpeg `drawtext` segfaults here without a font** (no fontconfig
  file): pass `fontfile='C\:/Windows/Fonts/arial.ttf'`. Owner renders of code-built pieces: port the few `Pieces` functions
  to Python boxes (F:/GameDev-media/889-winter/winter.py: Box/Prism/Tri in Unity space, mapped (x, y, z) -> (x, z, y)). [verified]

### 2026-12-03: a live AnimLab clip with no subject (#443 trail, #441 eyes) came from a shared box
[verified] The p9-443-trail re-shoot showed 20 s of village and no wolf; p9-441-eyes showed only the fire by a house. The game was
fine (the request alone, on a fresh box, drew and followed the wolf from frame 0). Cause: `animlab.sh live` ran all queued requests in
**one box**, and the p9-431 pen/pond requests before them had grown it into a village (`StageVillage`). In a village the trailing wolf
never comes out (no lawful wait spot: homes' ring, villagers; #891), so `"waitFollow"` gave up after 30 s and recorded anyway.
Fixes: (1) `animlab.sh live` loads a **fresh box (the request's own seed) for every request** after the first (`AnimLabLive.Load`,
same play session). (2) A `waitFollow` that never finds its thing now ends the clip as `ERROR: the follow ... never found its thing`
(logged `[AnimLab] follow NOT found`), so no subject-less clip is posted as done. (3) New follow `"eyes"`: the wolves watching at the
firelight's edge (`WolfView.WatchersNow`, aimed 0.9 of the way from the fire to them: at 0.5 the close camera held only empty ground);
found once a wolf watches. The eyes request uses it (realtime, 20 fps) and presses "Eyes now", waits for `watchers [1-9]`, and only
then pauses the clock: paused first (HandDriven, timeScale 0), no wolf ever came to watch.
(4) "Trail the hunters now" said "...; a wolf trails them" even when no hunt started ("no deer to stalk"): it now says "no hunt, so no
wolf trails". Press it again a second later: right after placing, the deer may all be at the water. `WolfTrailPlayTests` (category
WolfTrail) is the in-game check; before it only the planner (WolfScrapsTests) was tested.

### 2026-12-03 · AnimLab live clip of a grown town's move-out (#861 step 2b)
- **A live request that grows a town needs `"ecology": 0`.** With the living land (ecology 1) `SimLayoutSource.DebugSkipYears`
  grew seed 7 to year 180 and it stayed a camp of 5 (the box's chunks say `why: eco`). The town shots (`PavingShots861`) build with
  `livingLand: false` too. Grow in an `{"until": ...}` step: a ternary that returns "ready" or else skips a year and says "growing".
- **The move-out cheat needs room on the square.** Grown past the church square with the rule on, the natural moves had already
  filled the square ("nobody moved: no room for a full-size house on the squares away from the old door"), and the follow then
  tracked an old household. Use TownhouseTests' recipe: `Settlement.TownhousesEnabled = false` while growing until
  `ChurchSquare() != null` (seed 7: year 52), then on, then `StoryDirectorView.MoveOutNow()` through `CampCheats.Later`.
  Request: `Tools/animlab/clips/p9/p9-861-move-out.json`.
- **New follow `"moveout"`** (`AnimLabLive.MoveKeys`): the household of the newest move (`LifePlanner.MoveOutCast`), found once per
  clip, logged `[AnimLab] moveout follow: N movers`. Works with `waitFollow`.
- In Git Bash `pgrep -f "animlab.sh live"` does not see the running script: an `until ! pgrep ...` wait ends at once. Wait for the
  background run's own notification instead.
- **Sim tests that pin a 130-year town per seed differ between SimTests (CoreCLR) and the Editor (Mono)**: float results differ, so the
  grown towns differ (seed 17: offline the church square is fronted 5 times, in the Editor 0, with the baseline also 1 vs 0).
  `SquareFrontageTests.AGrownTownLinesTheChurchSquareAndThePlaza` passes offline and fails in the Editor. It now prints every seed's
  counts in its messages and allows one seed with no gain (`NoGainSeeds`); in the Editor 2 seeds (11, 17) leave the church square
  unfronted against `ChurchMisses = 1`. Still open: judge such rules across seeds per runtime, not by offline numbers alone.
- **2026-12-03 · Fixed: assert what a rule guarantees on both runtimes, not per-seed counts.** [verified] `AGrownTownLinesTheChurchSquareAndThePlaza` now checks (a) no seed has fewer fronts on any square than today, (b) the five seeds together gain at least `MinGain` (5) fronts, (c) at least `ChurchFrontedSeeds` (3) seeds front the church square. Offline (CoreCLR) 11 -> 23 fronts, church fronted on 4 seeds; Editor (Mono) 10 -> 18, on 3. Any Sim test that grows a box for decades and pins a per-seed number will differ the same way: write the bound from both runtimes' runs.
- **2026-12-03 · AnimLab live: cut roofs and tree crowns with the near clip plane (`nearCut`), not the cutaway.** [verified] The cutaway hides whole renderers, and the box draws its houses and trees in shared chunk meshes, so the move-out clip's close camera stayed behind roofs. A request's `"nearCut": k` puts the near plane k spans in front of the focus (0.5 on the move-out: roofs and crowns in front of the movers are clipped, the ground round them stays). `"closePitch"` gives the close camera its own pitch (30 there: it looks under the crowns), and the `moveout` follow's close camera follows the first mover (the middle of four spread-out movers is empty ground) with its yaw from the church square toward the new house. Look first at fps 4 (a 161-frame render, ~5 min) before the 24 fps clip.
- **2026-12-07 · Tester building-looks pass (main checkout) notes.** [verified] (1) `git checkout -B <x> origin/dev` in the main checkout silently adopts untracked folders that dev tracks (here `Tools/HouseBench/`); switching back to the old branch then DELETES them. Copy such a folder aside before the switch back and restore it after (`cp -an`). (2) A `run-tests.sh` wrapper you stopped with `test cancel` keeps polling and later prints the NEXT run's result under its own tag in `summary.txt`: trust only the tag you started last. (3) A `yield` inside `foreach (var a in pv.Activities)` throws "Collection was modified": collect first, shoot after the loop. (4) "Did people walk into building X?": draw the piece with `Pieces.Draw(mb, p, q => q)` (lot-local verts), take an OBB of the verts above a height (y > 0.30 = the house without its yard props), and test `TryGetDollFeet` box-local points against its inner 80 %; dolls parked at exactly the same local offset mean a keep-out smaller than the drawn body. (5) A living-land box where the Keeper never acts stays at 5 people for 450+ years; Kit placements by touch need the jar's glowing cells on screen, and the ducks' cells were never on the home view of seed 1207 (pan or zoom out first).
- **2026-12-07 · Who stands inside a building, and why: `DebugSpotOf`'s "plan" is stale for staged people.** [verified] The tester's in-house dolls (town workshop, guildhall) were not on their plan's slot at all: `PeopleView.DebugSpotOf` only refreshes plan/slot/stand on the slot path, so for a staged moment (`StagedSpot`), a life scene or the teller the printed plan is an old one. Ask the hooks directly (`PeopleView.StagedSpot(a, pv.Now, out x, out z, out _)`, `LifeSpot`, `TellerSpot`, `StagedMoments.PlayingMoment(sim)?.kind`) and keep a short per-person history (every 3rd frame) to print when a doll first enters the box. Here: the festival's walkers left the workshop (their home) from the lot's middle line, which is the narrow house's right wall, and a wedding watcher's spot sat inside the guildhall; neither had any keep-out (`footKeep` is off for staged people, and only homes, wells and stalls had foot solids). The fix keeps every drawn doll but a camp use's out of `Pieces.TradeBody` boxes (`CrowdAvoid.KeepOutBox`); probe: `TradeKeepOutProbe` (Explicit), counts doll-frames inside a body box (before: 6 people / 277 frames living, 8 / 2000 old; after: 0 living, 16-17 frames of a CrustWait camp kid cutting the bakery's corner (camp uses place their own cast: left alone)). A probe metric of "inner 80 % of the AABB above 0.30" flags the open ground beside the guildhall's tower: test against the body boxes instead.

### 2026-12-04 · Code-built houses in Blender (#686): roofs must clear the wall plates [verified]
`F:/GameDev-media/686-houses/houses.py` builds whole house ladders from Box/Prism/slab calls (Blender space: x right, y back,
front = -y, z up; `blender --background --factory-startup --python houses.py -- <out.png> lineup|village|town|solo <family>`;
`dbg` mode lists faces that rise above the roof). Two traps cost an hour:
- **A thick roof slab whose top surface starts at the wall top lets the frame poke through.** Plates, lintels and posts stand
  ~1.3 cm proud of the wall, and past the wall line the roof surface drops by `h / (d/2)` per unit, so on a steep roof the plate
  clears it as a thin brown line across the roof (it looked like a texture seam). Lift every roof by `t + h * 0.02 / (d/2)`
  (its thickness plus its slope over 2 cm). The same rule applies when these builders are ported to `Pieces` (MeshBuilder).
- **Tilted ("wonky") walls lift one top corner** by `(w/2)·sin(tilt)`: drop the wall top by that much; the eave hides the gap.
- Cycles shades back faces fine (it flips normals toward the ray), so winding doesn't matter for renders. The `publish_files`
  artifact tool only reads files under the session's folders: stage page files in the scratchpad, not F:/GameDev-media.

### 2026-12-04 · AnimBench: a camp pose's height belongs in `lift`, not `offset.y` (#897) [verified]
- A CampPart pose that raises a doll (ladder, roof, top rail) by adding the height to `pose.offset.y` makes the doll jump up by that
  height again for ~0.1 s at every walk-to-stand change: `PeopleView` (and AnimBench's copy) blends from `d.pose`, which already holds
  the overlay, and then the overlay is added a second time. On a roof at 0.5 u that is a doll popping up half a house. Put heights in
  `pose.lift` (box units, not scaled by the doll, and `DollMotion.Blend` takes it from the new pose). `HomeMend` (B57.d) still uses
  offset for its two-rung climb: small enough not to show, but the same bug.
- AnimBench's new `roofScene` block (houses, ladders, piles, items carried hand to hand): see `Tools/AnimBench/README.md`.
- Feet checks in tests: `DollFrame.Body.O` is the feet (ground + offset·scale + lift); assert it against the surface frame by frame.

- **2026-12-04 · Nightly baseline ran fake test classes from comments.** `playmode_classes()` in `Tools/test-baseline.py`
  matched `class <word>` anywhere in the source, so prose like "the class doesn't ..." became classes `doesn`, `in`, `is`;
  each ran as a name filter (`pm-in` took 40 min and returned nothing). Fix: blank comments, strings and chars before the
  scan (`strip_comments`); on dev it drops exactly those 3 of 146. The baseline also now keeps each failure's message
  (`latest.json` `message`, a "Failures" section in `report.md`, and in the "Fails on dev" issue bodies); the messages were
  already in `runs/<date>/<tag>.status.json` (`Message`), just never copied.

### 2026-12-04 · Porting houses.py builders to `Pieces` (#894, set A) [verified offline]
`View/PiecesHouseLooks.cs` ports houses.py's set A line for line through a small kit (`HouseKit`) that keeps the script's own
space and numbers, so a builder reads like the Python and the renders stay the reference:
- **Space:** the script is x right, y back, z up; the lot is x right, y up, z back. The kit maps (x, y, z) to (x, z, y) per point.
- **Winding: never trust the script's.** Cycles shades back faces, so houses.py mixes windings: `fbox`'s frame (ud, nn, up) is a
  mirror on every face, `thick`/`slab` sides face in, one `gable_ends` triangle faces in. Every kit face is wound away from a
  point inside its part (a box's centre, a prism's axis, a slab cell's middle minus half its thickness), as `TriOut` does.
- **Jitter per face, not per triangle:** the script jitters each polygon once; `MeshBuilder.Tri` jitters each triangle, which
  splits a quad's shade along its diagonal. The kit jitters once and writes both triangles with `TriC` (no jitter of its own).
- **Fitting:** set A uses set C's rule (#895): one scale k = min(0.85, the lot over the drawing's bounds), a long body squeezed
  along x first (to 75 %, 85 % for the stone house). A's squeeze is a matrix (x only); any axis stretch keeps the roof lift
  rule true, since it maps "above the plate" to "above the plate". No `Matrix4x4.TRS` (an engine call): build the matrix by hand
  so the harness below runs.
- **Hidden parts:** after the roof lift, houses.py's ridge caps and the thatch ridge roll sit inside the roof slab: leave them out.
- **BoxView no longer sinks homes** (it sank a village or town Home 0.04 u for the old 0.1 u footing; the looks stand on the
  ground with a footing under it that shows only on slopes).
- **Offline check, no Editor:** a net8 console against `UnityEngine.CoreModule.dll` (Vector3, Color, Matrix4x4 work outside the
  engine; `ColorUtility`, `Matrix4x4.TRS`, `Quaternion.Euler` do not, so stub `Palette`'s hex parse) compiles `MeshBuilder.cs` and
  the builder file with tiny stubs (Era, HouseSet, PieceData, `Pieces.Phase`), prints triangles and bounds per house and writes a PLY
  (Blender space: (x, z, y), each triangle reversed). Blender 4.5 Workbench with backface culling renders it: a face wound inward
  shows as a hole. #895's harness was the start; set A's copy: `Tools/HouseBench` (README).
### 2026-12-04 · Porting a Blender builder (houses.py) to MeshBuilder without the Editor (#895) [verified offline]
- **Keep the script's space and orient every face by its part's centre.** `PiecesHouseSetC.cs` builds in the script's own space (x right, y back, z up) and maps each point to the lot at emit (`(x, z, y)` scaled). The swap is a mirror, and the script's windings are mixed anyway (`fbox`'s `(ud, nn, up)` frame has det -1 on every face; `thick` sides point in), because Cycles draws both sides. So each face goes through one `Face(points, colour, insidePoint)` that flips it away from the part's centre (box/prism/ball centre; a slab's middle for its rims; half a thickness below or above for its top and bottom). That way the primitives can be ported line by line with no winding bugs.
- **Check it offline:** a net8 console project can compile `MeshBuilder.cs` + the new file against the real `UnityEngine.CoreModule.dll` (Vector3, Matrix4x4, Color, Mathf run fine outside Unity) with a copy of `Palette.cs` whose `H()` parses the hex itself (`ColorUtility` is an engine call) and its `RoleAccent` cut. Print `TriangleCount` and the bounds per building, write a PLY in Blender space (`x, z, y`, each triangle reversed), and render it in Blender Workbench with `shading.show_backface_culling = True`: an inward face shows as a hole. ~10 s a round, no Editor.
- **Parts the lift buried:** after the roof lift, several of the script's ridge caps, t2's chimneys and the turf hut's smoke hole sat under the roof and never showed in the approved renders. Look for them before porting (compare a part's top with `z0 + t + h·0.02/(d/2) + h`); leave them out or lift them on purpose.
- **The designs are bigger than the lots** (a home lot is ~0.41 × 0.46 u; the longhouses are 0.6+ long): fitting evenly made them ~0.6 scale. The port caps the scale (0.85) and shortens the long body instead, down to 75 % of its length, then scales down only if still too wide.

### 2026-12-04 · Shooting a house's front in PlayMode (#894 Editor pass) [verified]
- The player's camera turns only from yaw -30 to 55 (`BoxCamera.minYaw/maxYaw`), and many homes face away from it, so a "close
  shot" at the default yaw shows backs. To see a door, set `rig.minYaw/maxYaw` wide, `rig.yaw = DeltaAngle(0, box yaw + piece
  yaw + 20)` (the camera sits at `target + Euler(pitch, yaw) * back`, and a lot's front is its local -z), shoot, restore.
  `HouseLookShots.Front` does it.
- `EcoDebug.SkipToNextSeason()` needs about a second of frames before the next call takes: call it in a loop with a 1 s wait,
  not every frame (the first call after a load repeated the season).
- House look cost (Editor, PC): "All homes" rebuild of 6-7 homes ~130-150 ms in the call; one house upgrade 80-180 ms.

### 2026-12-04 · Screenshots in `Temp/agent/` are lost on an Editor restart
Unity clears `AquariumCiv/Temp/` when the Editor quits. `restart-editor.sh` (and run-tests.sh's automatic restart after 120 reloads)
deletes every shot saved there. This cost the #894/#895 pass its 92 shots on 2026-12-04. **Before any restart, copy the shots out**
(e.g. to `F:/GameDev-media/<ticket>/`), or save them there to begin with.
### 2026-12-04 · AnimBench: the hammer grip, and what a reversed tool was hiding

- A scene pose (`CampPoseFn`) with a hand tool never set `DollPose.extend`, so the tool kept its carried grip (upright in the fist) while the
  arm swung forward, and the head turned back at the body. The grip now follows the arm (`DollMotion.StrikeGrip`), in the game and the bench alike.
- With the head out, a held hammer reaches about 0.2 u from the doll's root, 20° to the right-arm side (StakeReach / KneelTapReach in
  `CampPose`). Beats staged 0.035 to 0.1 u from their target had "passed" `hitNear` only because the reversed head hugged the body.
  Place a striker with `CampPose.StrikeStand(target, away, reach, side, out face)`; check with a `grip-*` clip (target mark at [x, y, z]).
- A clip target given as `[x, z]` sits on the ground: give struck things their height (`[x, y, z]`), or `hitNear` measures to the ground.
- The side strip is framed at y 0.06 and crops a doll up a ladder: use `"camera": {"view": "side", "sideYaw": 0, "span": 0.8}` for the main view.
- Several clip JSONs (`431-pen-build`, `432-weir-build`) are CRLF in the index: write them back with CRLF (Python `newline=''`, `\r\n` joins)
  or the whole file shows as changed. The `.cs` files are LF in the index; Python's default `open()` turning CRLF into LF there is harmless.
- Check a blob's line endings with `git ls-files --eol <file>`; Git Bash's `grep -c $'\r'` miscounts (CRs in LF files, none in CRLF ones).

### 2026-12-04 · #919: a look's "bug" is often not the look (house shots)
- Two owner findings on the #894/#895 shots were not house looks at all. The "house too small for its roof" was the **town workshop**
  (`PiecesTown.TradeWorkshop` → `Pieces.House` at 0.48 of the lot, ~0.2 u, two storeys: 0.065 u gable eaves and a 0.025 u jetty sized for a
  home). The "lean-to running into the well" was the **well's own thatch roof**: the first well stands at a fixed spot off the green (`open`,
  no cells claimed), often after the first homes, and home placement skipped `open` lots, so 17 of 30 seeds had a home lot within 0.22 u of
  its middle (seed 7, the shots' box, 0.08). Before porting a fix, match the piece: Fronts shots set every home to one set and look, so a
  building that matches neither is another kind (render its builder in a scratch harness next to the looks).
- `Tools/HouseBench` had gone stale (`Palette.WindowGlass`, `Pieces.DoorLineH`, set C's `SetCFace`): it now compiles set C too, and
  `HouseBench fit` sweeps every look over every home and tavern lot size (EditMode twin: `HouseLookFitTests`).
- Engine-only calls in an offline copy of a `Pieces` builder: `Quaternion.Euler(a, 0, 0)` → `new Quaternion(sin(a/2), 0, 0, cos(a/2))`
  (the constructor and `Quaternion * Vector3` are plain C#).
- A placement probe runs in `Tools/SimTests` (an `[Explicit]` test that grows seeds and prints distances, ~4 s for 30 seeds); a
  layout-changing fix there is checked with `bash Tools/sim-tests.sh --all`. The real fix reserves the first well's spot in every placer
  (`Settlement.OnFirstWellSpot`: homes, square homes, outbuildings, `Placer`; squares may still take it in, they are paving). It moved
  enough lots to break 5 seed-bound tests. **Before changing a seed-bound test, run the same check over 30 seeds on both commits**:
  the festival's "two tables" already failed on 4 of 60 village/town boxes at the old commit (the search along 12 rays was too sparse; a
  grid fallback now finds two on all 60), and the town square's outline step came from a lot corner one angle short (eased in, never
  out). The planner's square-to-square walk fails on seed 2 at the old commit and seed 7 at the new one (a church square meeting the
  centre only through a neck a lot pinches): a SquareCentres limit, so the test's seed 7 became 9. `SimLayout.WellUnroofed` stays as
  the fallback for old saves only (lots never move); `HouseLookFitTests.NoNewGameDrawsAWellWithoutItsRoof` checks 30 new games.
- For a sim run's failing test names use `TRX=<file> bash Tools/sim-tests.sh ...` and read the `.trx` (the script's own output is
  filtered and shows only the totals).

### 2026-12-04: tester house-looks pass (#893/#919/#896/#916): traps
- **A first run left active holds the light at day** (`DayLightDriver.FirstRunHolds`, 11 h): `PeopleView.DebugSetHour(22)` then changes nothing, so
  every "night" shot is a day shot. My name taps (`firstrun-plate` then `firstrun-name-keep`, as NewStartPhonePlaythrough does at 1179x2556)
  left "Tap to name your box" up at 1080x1920. For lighting checks open with `OpenBox(...)` (first run skipped) and log `Run.Active`.
- **Open:** a 1080x1920 tester run left "Tap to name your box" up after the name taps; not yet confirmed as a layout bug.
- A probe GameObject made before `OpenSlice` dies with the scene load (MissingReferenceException later): make it after each open.
- `BoxCamera` close shots with `rig.target` + small `zoom` do not centre the target at 1080x1920 (the pan is clamped); log
  `Camera.main.WorldToScreenPoint` of the subject next to each shot and crop there.
- Mesh-bounds overlap check for houses: build each piece with `Pieces.Draw(mb, p, q => q)`, take the local AABB of verts above y 0.02, turn it by
  `p.yaw`, SAT against every other piece; also past-the-lot (`w/2`, `d/2`) and `ClearingData.Edge` for squares. Cheap, run per seed and per lean.
- Doll-held tools: a `PegDollView` scan for `prop`/`propSlot == Hand`/`propKind Hammer` found no hammer in 20 s after HomeMend/FenceFix/PenMend
  cheats (the hammer shows only ~2 s of a 12-16 s scene, after the walk). Use AnimBench (`grip-*` clips) for the grip; for in-game, wait for the scene's own phase.

### 2026-12-06: tester house-looks fixes offline (stall, tavern sign, C plank, back windows, gable glints) [verified offline]
- **A clash between two pieces: measure each piece's drawn extent against the footprint the sim plans with, over 30 seeds, before
  touching placement.** The stall in a home (seed 6567) was not a placement gap: the plaza keeps every lot 0.014+ away and its counters
  inside it, but `Pieces.MarketStall`'s crate pile reached 0.245 u behind a 0.11 u footprint. `Tools/SimTests/StallHomeProbe.cs`
  ([Explicit]; `STALL_EXTENT=x0,x1,z0,z1`, `STALL_FULLRECT=1`) grows 30 seeds through 25 town years and RectGaps each stall's drawn
  rectangle against every lot: 15 clashes with the old extent, 0 with the pile inside the footprint, so no sim change (no reseeding).
  The green-rim stalls (town years with no plaza, 156 of 763) tested only their middle's cell: 2 clashes, 0 with the full rectangle.
- **A tester's "lot ids" can be piece seeds** (a stall's `22000 + n * 13 + (seed & 0xFF)`); offline CoreCLR layouts of the same seed
  differ from the Editor's anyway, so prove a fix over seeds, not on the shot's box.
- **HouseBench before/after:** `dotnet build -p:ViewSrc=<dir with the old MeshBuilder/PiecesHouseLooks/PiecesHouseSetC> -o <dir>` builds
  the bench against `git show origin/dev:...` copies; `HB_SET=C` writes set C's PLYs; `render.py` views `b<i>` (one house from behind)
  and `g<i>` (its right gable); `HouseBench windows` is the offline twin of the back-window, gable-glint and dark-by-day tests.
- Offline the engine's `Color.linear` and `Color.grayscale` throw (ECall): use the sRGB formula and 0.299/0.587/0.114.
- A window under a deep thatch eave (set A's village looks, v 0.15) is hidden from above: back windows sit low (v ~0.1-0.11).
- A box on a wall face (`FBox`) has side faces whose normals point along the wall: a "front window" filter by normal alone also catches a
  side vent's edge; filter by position too (z < -d/4).
- **2026-12-08 (#935) `HouseBench headroom`:** the rooms `Pieces.HouseSpotsOf` declares for the fit-under rule (door top / eave over
  the step, the mead hall porch, the inn gallery door) against the built mesh (lowest surface over a head's disc), every home and tavern
  look on every lot size; fails (exit 1) if a declared room would draw a doll more than 2 % bigger than the mesh allows. HouseBench now
  compiles `PiecesHouseSpots.cs` too. Before/after renders with dolls at the spots: F:/GameDev-media/scale-935/build/tools (Build935.cs).
- **2026-12-06 (#923) `HouseBench church [outDir]`:** the church looks' offline sweep (fit on every new and old church lot, windows dark
  by day, the visible bell, the anchors per look) and, with an outDir, `church.ply` / `church-night.ply` (the four looks in a row);
  `render.py` views `churchA` / `churchC` frame a pair at church.py's solo camera. The bench compiles `Sim/Settle/ChurchLooks.cs` with a
  `Lot` stub in `Stubs.cs`. Lessons: HouseKit's roof lift (`z0 += t + ...`) buries anything church.py set on the old ridge (the stave
  turret, ridge rolls): lift it to the real ridge or leave it out; static colours in a new `Pieces` partial must be built from `Palette`
  only (the partial files' static initialiser order is unspecified); `offline-csc.py` needs `AquariumCiv.Sim` (and Life) in the list,
  or View reports every Sim type missing.

### 2026-12-06 · #924 mill looks offline: HouseBench `mills`, Cycles renders against the approved ones
- `dotnet run --project Tools/HouseBench -- mills [outDir]` checks the ported mills (`View/PiecesMills.cs`) without the Editor:
  triangles with and without sails, past-the-lot (sails excluded), windows dark by day, the hub error (the drawn-in sails against
  `Pieces.MillSails` turned by WindView's base angle `seed*37*0.13` about z plus the hub: must be 0), the lowest sail tip against the
  smock's stage, the 4500-vertex budget, the watermill on its four Encyclopedia corners. With an outDir it writes `mills-A/C.ply`
  (seed 0, at research 37's lineup x positions) and `water.ply`, plus `-night` twins.
- `blender --background --factory-startup --python Tools/HouseBench/render-mills.py -- <ply> <png> <view> [cycles]`: views `lineup`,
  `lineup-back`, `water`, `close<x>`, `back<x>`; `cycles` uses mills.py's sun, sky and ground, so a seed-0 port renders next to the
  approved render for a like-for-like compare (`F:/GameDev-media/building-looks/mills/port/compare-*.png`). Give Blender absolute paths:
  relative ones resolve against `C:\` and fail to save.
- Trap: an ortho render misread as a wrong roof orientation; compare against the approved render at the same seed and camera before
  "fixing" a port. A poll end (or any part on the sails' axis) must turn with the sails (`R3.RY(turn)*R3.RX(90)`), or the hub check fails.

### 2026-12-06 · #924 mill looks in the Editor: the shadow race needs a lived-in village [verified]
- `CampCheats.SailShadow()` (B57.h) in the cached `OpenBox(BoxStage.Village)` box answers "two kids needed" even after
  `Sim.DebugAddKids(2)` and 2 s: the new kids aren't in the village's pick yet. Use VillageUses' path instead (`UseLivingLand(true)`,
  `OpenSlice(.., seed: 4242)`, `CampCheats.StageVillage(10f, false, 6)`, 3 s): the race starts at once. `MillLookShots.ShadowRace` does it.
- Mill framing: zoom 0.15 (post mill) / 0.17 (smock mill, taller with its sails) with the target 0.35 up fills a portrait frame; 0.3 is
  the player's view. A `turn` of 180 shows the back (the post mill's ladder and tail pole).
- No living-land box can hold a watermill (SliceDebugPanel's B59 row), so the watermill is checked offline only (HouseBench `mills`).
- **2026-12-06 · `HouseBench market` + `render_market.py` (#922): the market looks offline.** [verified] `dotnet build` in
  `Tools/HouseBench` (it now compiles `View/PiecesMarket.cs` too), then `dotnet bin/Debug/net8.0/HouseBench.dll market <outDir>` prints
  each market look's triangles, vertices and bounds on the four lot corners, the stalls' counter top, the stallholder / shopper / crawl
  checks (sampled points of every face in a doll's cylinder) and dark-by-day windows, and writes `market-{village,town,stalls}(-night).ply`.
  Render beside market.py's lineups: `blender --background --factory-startup --python Tools/HouseBench/render_market.py -- <ply> <png>
  <n> <spacing 0.72|0.42> <noon|night>` (Cycles, the lineup camera; run the six in parallel, ~1 min). `PiecesMarket.cs` keeps the
  geometry Sim-free so the bench compiles it; the picks (`MarketLooks.cs`) use `Sim.Settle.Terrain.Hash3` and stay out of the bench.
  In View, write `AquariumCiv.Sim.Settle.Terrain` in full: plain `Terrain` is ambiguous with `UnityEngine.Terrain` (CS0104).

### 2026-12-06: #922 editor phase: a branch held by an offline worktree, look shots that show the counter
- The main checkout can't `git checkout` a branch an offline agent's worktree holds ("already checked out at ..."). If that
  worktree is clean and its agent is done, `git -C F:/GameDev-wt/<dir> checkout --detach` frees the branch without touching
  any file; the local changes in the main checkout carry over the checkout as usual.
- `MarketLookShots.Close` at zoom 0.3-0.42 frames half the box: a building look needs 0.14 (village) to 0.2 (town). Lots face
  their square, so from the player's camera a market shows its side; `Front` (yaw = lot yaw + 20, as `HouseLookShots.Front`)
  shows the counter. Staff the stalls first (`CampCheats.StallsSetOut()` + `ShoppersNow()`) and wait with `WaitAtMost` on a doll
  near each stall: a fixed wait over 1 s fails `PlayTestRulesTests` even in an `[Explicit]` shot class.
- A mesh test that looks for a vertex strictly inside a face's band misses a face drawn as one quad (only its corners exist):
  check that the face's vertices span the band (`MarketLookTests.TheCrateIsFetchedFromTheHallsDoor`).

### 2026-12-07 · #925 trades: an offline port bench and port renders (no Editor)
- `Tools/HouseBench trades fit | windows | measure | faces | where NAME W D | tri DIR` compiles `View/PiecesTrades.cs` with the house kits
  (its stubs gained the trade kinds and `Pieces.Trade`). `fit` sweeps every trade look over its kind's lot corners (EditMode twin:
  `TradeLookTests`); `where` lists what sticks out past a lot **by colour**, which finds the culprit part fast (a sill, a door step, a
  sign, a frame's side timbers); `measure` prints each fitted design's bounds back in houses.py's space (paste them into
  `PiecesTrades.SizeOf`: a design's bounds measured, not guessed, are what keep it inside); `faces` prints each look's door, counter and
  bench for a spec; `tri` writes the civic bench's `.tri` format.
- The code avoids `Quaternion`/`Matrix4x4.TRS` (they throw offline): the fit matrix is built by hand (`m00..m23`), rotations are the
  kit's `R3`. `PiecesTown.cs` (the workshop yards) still uses them, so the bench draws a town workshop's house only; the port renders add
  the unchanged yard from the civic bench's `cur/yard-*.tri` (`port/merge-yards.sh`).
- Port renders: `F:/GameDev-media/building-looks/trades/port/run.sh [scenes]` execs trades.py minus its last two lines, swaps its
  `load_tri`/`counts_csv` for the port dir and its SCENES for port rows, so the camera, light, lots and homes are the approved renders'
  own; compare `port/out/<scene>-noon-lab.png` with `out/<scene>-noon-lab.png`. The rows differ in length, so the ortho scale differs:
  compare shapes and parts, not sizes.
- Read the approved renders' quirks before "fixing" toward them: houses.py lit fanlights by day (the game's are dark by day, #896), and
  a plank wall drawn before its door's gap runs across the opening (the approved village smithy's "bars").

### 2026-12-07: look shots drift off lots near the glass (BoxCamera pan limits) (#925)
- **Trap:** `BoxCamera` pulls its target back inside the pan limits every frame. A shot that only sets `rig.target`/`yaw` (the HouseLookShots/MarketLookShots pattern) drifts off a lot that sits near the glass.
- **Fix:**
  1. `rig.enabled = false`
  2. set the pose, then `Apply()`
  3. wait one frame
  4. take the shot
  5. re-enable the rig
- **Zoom:** 0.2 is the player's closest zoom and shows about six houses, so close look shots need about 0.1.
- **Seed 7's cached town** has no shop and no smithy; `TradesLookShots` debug-builds both.
- **Float compares:** `Assert.AreEqual` on `Vector2` fails under the Editor's Mono for values that print the same, so compare x and y with a tolerance.
## 2026-12-04: a beat's back-step turned the doll round (AnimBench and PeopleView)
- A camp part that moves (a knee shuffle back a mallet's length, the step back onto a bench) is a walk to both PeopleView and
  AnimBench: the doll turns to the way it moves (faces the velocity), so a 0.1 u shuffle back spun the hammerer round and the first
  strike missed. Fix (B86): `CampPart.step = true` (HousePieceScenes' `Who.Move` sets it, and on the hold right after): no walking legs,
  the doll keeps the part's `face`. AnimBench reads it as the segment's `"beatStep": true`.
- Also: a step's pose has to run over the whole part in a clip (ToClip used to cut a 0.007 s rest off the end of a 1.02x-speed move,
  and the pose's clock restarted there: a one-frame drop from the seat to the ground).
### 2026-12-04 · run-tests.sh: a bad spec reports the LAST run's result
`bash Tools/run-tests.sh "editmode|HouseLookFitTests|class|fit"` (a made-up 3rd field) started nothing, and the tag's status read back the
previous run in the Editor (a HouseLookShots shot) as "1 passed". The spec is `platform|Filter|kind|tag`: a class is `editmode|ClassName||tag`
(empty 3rd field); `assembly` is the only 3rd-field word. **Always check the test names in `<tag>.status.json` match what you meant to run.**


### 2026-12-07 · AnimBench: a hit that lands a held thing fails `react`; the shop wall's end face; hands vs a hinged edge
- **`react` and things put down:** a hit whose target is the thing being put down (a good set on a counter, the bar dropped in its seat, a
  coin laid down) fails "was already answering before the hit": the thing moves in the hand before the hit frame. Aim those hits at a
  static invisible `spot` object with `"jolt": 1` in its state (the counter's top, CV1's rack: render.py's `spot` kind is not drawn), and
  keep hits only on things that start to move at the hit (a hanging shutter's edge, the bar on its seat). A hand-over (the apple, a sold
  fish) gets no hit at all; the clip test asserts it changed hands instead (`Tools/AnimBench.Tests/ShopCounterClipTests.cs`).
- **The end face of a building faced the wrong way** in `_trade_prims` (`box`, `shop`): it always drew the +x end, so with the camera
  on the other side (yaw −30, or a piece turned 180) the hidden end was drawn over the people. `end_x` picks the end nearer the camera.
- **Hands at a hinged edge:** a standing grown-up's hands reach ~0.19 u with the arms at 153 (no lean: a lean back moves them 0.03
  behind); a propped stall shutter's edge (0.251) needs a hop of 0.07 from just out in front, or the head passes through the board.
  Measure each hand against the edge point level with it (`EdgeGap` in MarketPartClipTests), not the hands' midpoint against the edge's
  middle.
- **AnimBench sorts whole prims by depth:** a keeper standing inside a shop's opening shows through the wall under the counter (a hem
  and the shadow). Biasing that wall band nearer hides kids standing in front, so it stays a known gap in the b90 clips.
### 2026-12-07: AnimLab live clips at a village tavern: the staging crowd and the camera side (B86)
- **Trap:** right after `CampCheats.StageVillage`, seed 4242's whole village stands round the fire beside the tavern for ~25 s (any hour), so
  a cheat at `Later(4f)` plays inside the crowd. **Fix:** `"warm": 25` in the live section and the cheats' `Later` delays +25 s, or seed 7
  (its tavern and wattle huts stand away from the fire).
- **Camera side:** set `CampLife.LabCamYaw` from where the piece really is (e.g. the woodpile's spot minus the front's middle), not from
  `HouseFront.Right`: the look's side props move with the lot fit.
- `animlab.sh live` right after `unity recompile` can stop with "the Editor is not ready" (still reloading): run it again.
- To see a house look's prop that the game camera hides (a woodpile under the eaves, the inn's gallery door), render it offline:
  `Tools/HouseBench` + `render.py ... b0` / `5` (README there).
### 2026-12-07: AnimLab for the trade pieces: stalls, the market hall and the shops (B87, B90)
- **Trap:** queue mode (AnimBench objects in edit mode) draws the unknown kinds (stall, hall, shop, board) as grey blobs. **Fix:** live
  requests for any clip on a trade piece (`Tools/animlab/clips/b87b90/*.json` are the template).
- **Trap:** the seed 4242 town has no plaza ("follow NOT found" for the stall and bell clips). **Fix:** seed 7, plus
  `{"until": "CampCheats.PlazaShutterStall()", "match": "^ready"}` to reroll the stalls until one has a shutter (AS2 / CS1).
- **Trap:** the view hour races while a live clip records: a noon clip ends at dusk and the hour-following parts change under the beat.
  **Fix:** `PeopleView.DebugSpeed(0.02f)` and `DebugSetHour(h)` in a `Later` 1 s before the cheat (the light still drifts a little).
- `"nearCut": 0.5` hides a shop roof but clips the dolls in front; 0.3 is the most that keeps them. `CampLife.LabFace(outward, turn)` sets
  `LabCamYaw` from the piece's real front when `LabYaw` is set (the bell rope needs turn -145: it hangs at the hall's back corner).

### 2026-12-07: AnimLab live clips: the session close ended the scene mid-clip (b87-shutter-up snap-back)
- **Symptom:** in b87-shutter-up the propped stall shutter snapped shut at 9.7 s (another render: 14.1 s) and the stall's goods
  vanished, though `TradePartsNow` and the PlayMode ShutterCheat shot were right. **Not** a day reset (view day 324 and sim month 324
  held to the end: probe of `PeopleView.Now.day`, `ViewHour`, `TradePartsNow()` every frame) nor a stall-index mismatch.
- **Cause:** nobody touches a live clip, so ~20 s of wall-clock idle in the first sitting started the session close
  (`EveningTalkView`, Editor.log `[Close] the evening talk starts`): `SetHourGently(EveningHour)`, `Planner.ClearLive()`, everyone to
  the fire. The evening hour draws the shutter down. PlayTestBase.OpenSlice already turns `EveningTalkView.AutoStart` off, which is
  why the PlayMode shot held. **Fix:** `AnimLabLive.Load` sets `EveningTalkView.AutoStart = false` for every live clip; `ExitPlay`
  puts it back. Requests no longer need their own `EveningTalkView.AutoStart = false` (the 714 / 717 ones had it).
- A per-frame probe from a setup step: build the line with `+ System.Environment.NewLine`, not `\n` inside the C# string (the eval
  turned it into a real newline: "Newline in constant").

### 2026-12-07: AnimLab live: keep bystanders out of a shop clip (b90 fix 2)
- `CampLife.OnlyCheats` stops CampLife's own beats, not the town's work: a lumber yard's choppers and passers-by still stood between the
  camera and the shop. The b90 requests' last setup step arms an `EditorApplication.update` lambda that hides the renderers of every doll
  that has not been in a camp scene since the cheat (`PeopleView.Activities`, `Camp.Busy`, `TryGetDollTransform`); it removes itself when
  play mode ends or after 300 s, and a newer request replaces it (`AppDomain` data "b90hide"). A hidden chopper's flying chips still show.
- A setup step can turn the camera after the cheat: `AnimLabLive.YawOverride = CampLife.LabCamYaw + 25f + turn` (LabFace already turned
  it 25 deg). Close to a shop the camera sits inside the neighbours' chunk meshes (blank or wall frames) unless `nearCut` is about 0.5;
  at 0.3 it slices the customers at the counter.

### 2026-12-06 · #930 mill beats offline: AnimBench `millScene`, hand-on-bar tuning, offline-csc order
- **AnimBench has a `millScene` block** (`src/MillClip.cs`, README "The mills"): the game's B89 builders make the dolls and a `mill` object
  (body yaw, sails' spin, each cloth). To tune a hand target, measure from `out/<clip>/track.json`: the doll's `handL`/`handR` midpoint
  against the target turned by the mill's `bodyYaw` channel (MillClipTests does this). Lessons: a doll walking faces along its velocity
  (PeopleView and Bench), so a pusher who must face its hands while walking round a circle needs a pose yaw (`MillGeo.Grip.yaw`), and its
  standing face must be the walk's tangent plus that yaw, or the body snaps as walking starts. DollMotion's walk start adds a forward
  lean kick (~+20 for 3 frames): a pose that must keep the hands on something sets `p.lean` (=) rather than adding to it.
- **The bench lags a part's spot** (PeopleView's catch-up `min(0.75, pace*1.1 + dist*1.5)`): an object driven on the scene's clock leads
  the dolls by a beat; start it ~0.12 s later (`MillGeo.Gives`).
- **`offline-csc.py` compiles in the order given against the Editor's last ScriptAssemblies:** after changing Life (here `WindDrift`), list
  `AquariumCiv.Life` before `AquariumCiv.View`, or View fails on the new members ("does not contain a definition").
- **HouseBench has no Unity runtime:** `Quaternion.Euler` throws `SecurityException: ECall methods must be packaged into a system module`;
  rotate by hand (cos/sin) in bench code.

### 2026-12-07 · #923: a "NEW" EditMode failure that only fails in the assembly run; ritual clearance and the plaza
- **Same seed, different town:** `RunInViewTests.ATownsRunInsPlayClean` failed twice in the whole View EditMode assembly run, with other people in its run-ins than when the class runs alone, and passed twice alone. Before hunting, grep the Editor log (`Editor-prev.log` too) for the test's own `[runin]` lines and compare the run alone with the run in the batch. Different worlds from one seed mean state left over from earlier tests, so it goes to #888. Enter Play Mode Options are on with no domain reload, so statics outlive PlayMode runs (e.g. `ChurchLooks.DebugOverride`; ruled out here with a `script eval` set before the run).
- **Find which lot a procession clips:** `RitualViewPlayTests` now logs `[RitualView] inside <kind> <id> at (x,z)` for each sample inside a lot. The 34 inside samples were on the market **Plaza** (open paving, #862). `RitualClearance.NearestGap` now skips the Plaza as it already skipped the ChurchSquare. The stalls are lots of their own, so they still count.
### 2026-12-07: AnimLab live for the mills (B89)
- **Trap:** `CampCheats.MillLookEra(Era.Town)` sets the static `SimLayout.DebugMillEra`, and it outlives the request's box: every later
  request in the batch got the smock mill (the post-mill ladder refused: "the ladder is the village's post mill's"). **Fix:** start the
  post-mill requests with `CampCheats.MillLookEra(null)`.
- **Trap:** `"lead"` ≥ 0 keeps warming until a playing use is that close to a *hit*; the mill beats have no hit, so it warms the full 30 s
  more ("lead met: recording from 65 s (no scene ...)") and the clip starts ~25 s after the cheat. **Fix:** `"lead": -1` for hitless beats.
- `PeopleView.DebugSpeed(0.02f)` slows the view clock but the day light still drifts to dusk within ~15 s of an 11 h clip.
- An `animlab.sh live` request can fail with "no JSON from unity" mid-batch (seen once); rerun just that one.
### 2026-12-08: AnimBench with a tall building (#926, the church bell rope)
- **Trap:** render.py sorts every primitive by the depth of its own centre, and a tall face's centre is high up, so it sorts *nearer* than a
  doll standing in front of it: the keeper vanished behind the Norman tower, and the door patch drew under the tower's face. **Fix**
  (`townchurch` in `_trade_prims`): draw the building's prims back to front, then give them all the depth of the door face's ground point
  plus a tiny step each (later = nearer). People in front of the face draw over it; the rope and the bell, being higher and in front, too.
- **Trap:** the clip's `focus` is a ground point at the frame's middle and `span` the width; a 0.9 u tower cut off at the top with the focus at
  the door. Put the focus *behind* the building (Norman: z +0.07, span 1.3; the stave church: z +0.26, span 1.4) and check one video frame
  (`ffmpeg -ss <t> -i clip.mp4 -frames:v 1`), not only the sheet: the two crop differently.

### 2026-12-09: #926 Editor phase (the bell rope): a hung thing's ground, a swing sign, close shots, a worktree's Media
- **A beat's things drawn with `g3` stand on the land under each thing, a piece on the land under its lot's middle.** On a sloped lot the
  swinging bell and the rope's top hung 0.02 u below the belfry opening and the window the piece draws (the rest parts sat right). Fix: the
  church beat's `DrawTrade` gets a `g3` on the church piece's own ground (`bellBase`, the lot's middle from `ScanTradeParts`). Any HouseUse
  thing hung high on a building (bells, signs) wants the same.
- **Check a swing's sign against AnimBench, not against the comment.** render.py moves a `bell`'s body along `right = (-outward.y, outward.x)`
  for + tilt (right seen from in front); in Unity `LookRotation(outward) * Euler(0, 0, +tilt)` takes the hanging bell to the LEFT seen from
  in front (local x of a camera-facing look is the viewer's left). The church bell now uses `-tilt`. A one-line probe: shoot the bell at
  the first `BellTiltNow > 37` and compare with the clip.
- **Close shots need the camera put by hand.** `BoxCamera.zoom` stops well short of a belfry close-up (zoom 0.11 and 0.20 framed alike);
  `ChurchBellRopeShots.Aim` disables the rig, puts `Camera.main` at target + direction × span/(2 tan(hfov/2)), and sets the near clip to
  cut what stands well in front (a neighbour's roof filled a side shot).
- **`PlayTestBase.Media` in a worktree Editor is `F:/GameDev-wt/GameDev-media/`** (three folders up from `Assets`), not `F:/GameDev-media/`:
  set `AC_MEDIA=F:/GameDev-media` for the run, or give the shot class the keep folder. `OpenBox(..., w: 750, h: 1334)` sets the phone size
  (a `SetSize` before `OpenBox` is undone by it). Hour tags: format with the invariant culture (this machine writes "10,0h").
- **AnimLab live:** follow `"church"` (the town church's door yard, held still; `AnimLabLive.ThingFocus`) and `lift` (box units: the wide
  camera's aim above the focus, as `closeLift` for the close one) so the tower's bell is in the wide frame. `keep`, `closeNearCut`,
  `closeLift` ported from vs/897-editor (its `"house"` follow needs `CampLife.UpgradePlanNow`, not on dev yet: left out).
- **HouseBench did not build after the #926 offline pass** (`PiecesChurch.BellRope` uses `ChurchBellGeo`, which lived in
  `ChurchBellScenes.cs` with the beat's dependencies). `ChurchBellGeo` is its own file (`View/Beats/ChurchBellGeo.cs`) and in
  HouseBench.csproj; AnimBench picks it up through its `Beats/**` glob.
- **`ChurchLooks.DebugOverride` outlived an AnimLab live run** (static; the Editor enters play mode without a domain reload): the stave
  clip's `SetChurchLook(3)` stayed on, and the next EditMode batch failed `ChurchLotTests.TheLookFollowsTheLeanAndTheEra` (CTown for
  A+Village). `AnimLabLive.ExitPlay` now resets it. Any static cheat a clip's setup turns on wants the same reset there.

### 2026-12-08 · #897 Editor phase: robocopy from Git Bash, AnimLab for houses, worktree media paths
- **Trap:** `robocopy src dst /E` from Git Bash fails ("Invalid Parameter #3 E:/"): MSYS turns `/E` into a path. **Fix:** run robocopy
  from PowerShell (exit 1 = files copied, success).
- **Trap:** AnimLab queue mode (edit mode, AnimBench objects) draws a house and a ladder as grey blobs. **Fix:** live requests for every
  house-upgrade clip (`Tools/animlab/clips/897/*.json`: seed 7, `HouseSetAll`, `AllHomesToLook(0)`, the `#897` cheat in a `Later(29f)`).
- `PlayTestBase.Media` resolves to `GameDev-wt/GameDev-media` from a worktree (three folders up): `HouseUpgradeShots.Out` walks up to
  the first folder that holds `GameDev-media` instead.
- `offline-csc.py` compiles against the MAIN project's ScriptAssemblies: after a Sim change, always name `AquariumCiv.Sim` in the same
  run, or View reports the new Sim members as missing.

### 2026-12-09 · #897 AnimLab retakes: bystanders in front of the house, and three live-request options
- **Find who crowds a live clip with a probe, not by eye:** `Tools/animlab/probe.sh <request> <lines>` (it now loads the request's own
  seed, not 4242) with a line that lists every doll within 1 u of the subject and whether it is in the scene's cast
  (`pv.Camp.UpgradePlanNow(out into, out sc)`, `sc.keys`, `pv.TryGetDollFeet`: world, so `pv.transform.InverseTransformPoint` for box
  units). Here: villagers on `Hammer@Home` slots stood 0.14-0.7 u in front of the door the whole beat. Fix in the game (players saw it
  too): `CampLife.KeepUpgradeClear` adds a `PeopleView.KeepClear` circle (the CrustWait mechanism) on the front wall line while a beat
  plays, cast excepted, growing over 1.5 s. Put such a circle's middle on the wall line, not in front of it: `KeepOut` pushes along the
  ray from the middle, and a middle 0.24 u out pushed a hammerer at the door INTO the house.
- **`nearCut` is one number for both cameras:** 0.3 drops the roofs in front of the wide shot, but at the close shot's short span it
  slices dolls a step in front of the focus (half dolls at the bottom). New `closeNearCut` (spans, -1 = `nearCut`) for the close camera.
- **A higher close pitch makes the cutaway hide the subject:** at closePitch 52 the cutaway's rays crossed the beat's own house walls
  ("House upgrade" pool renderers) and up-a-storey showed the house's floor. New `keep` (name prefixes the cutaway never hides).
- Run `animlab.sh live` against a worktree Editor with `UNITY_PROJECT_PATH=<wt>/AquariumCiv` exported, or every call fails with
  AMBIGUOUS_EDITOR when the main Editor is open too.
- **New follow `"house"`** (`AnimLabLive.ThingFocus`): the upgrading house's door yard (`Camp.UpgradePlanNow().house.Ground(0, 0.1)`),
  held still. `"camp"` (FocusOf: the scene's thing pulled to the cast's middle) put S.a's camera 0.5 u off the house (six neighbours in
  a line) on a neighbour's roof. `closeLift` (box units) raises the close camera's aim so a beat on a roof is in frame.
- **R.b's tent was drawn at 2 % in every staged village** (probe: the home piece `era Camp grow 0.02 live True`): `CampView.GrowOf`
  holds every hut at 0.02 while `FoundersWait` (`NewStartOn && !StockSetDown`), and `StageVillage` forces the era without the new start's
  set-down. Calling `Sim.SetDownStock()` releases the hold and queues every hut for a raising (no good); SimLayout now asks the grow only in a
  camp box (a tent still standing in a village stands whole). Check a piece's `grow` before blaming a draw.
- `TryGetDollFeet` is world space and `pv.transform` is NOT the box frame (y 1.03, z off by ~1 u in the staged village): convert with
  `BoxView.Root.InverseTransformPoint` to compare with a beat's box-unit positions.

### 2026-12-08: #888 quarantine pass (offline)
- **EditMode statics:** a View EditMode assembly run shares the game's statics across tests, and EditMode has no `TestStatics.ClearShared`
  (`CampLife` tree visits by id, `PairStage`, `PondLife.DuckStarts`, `PeopleView.ExtraSolids`/`KeepClear`, the SubsystemRegistration resets).
  **Fix:** call `HeadlessBox.FreshSession()` before building a headless box (RunInViewTests.ToEra does). It leaves out `CampBedrolls.Clear`
  (it destroys scene objects).
- **A hitch is not a new block:** a view that latches a per-block value on `clock - seen > 0.5 s` re-latches it after any long frame (a Shot is
  one). FishingView/SpearFishingView now latch only on a real new block (`FishingView.LatchGap`, 5 s). Look for the same pattern elsewhere.
- **Wall-clock asserts:** a timing budget in a test compares against the same run (SettleTests' catch-up vs its own growth, best of a few
  runs) or counts work (TimeLapse's chunks built), never a fixed ms on a shared runner or the Editor.

### 2026-12-09 · #888/#944/#945 Editor pass: a worktree Editor by moving a Library, and a GlassScroll that never "lets go" in play tests
- **A worktree Editor in ~2 min without a copy:** quit another worktree's Editor whose work is committed (eval `EditorApplication.Exit(0)`),
  `mv` its `AquariumCiv/Library` into the new worktree (same drive: instant), then `PROJ=<wt>/AquariumCiv EDITOR_LOG=F:/GameDev-wt/Editor-<n>.log
  bash Tools/restart-editor.sh` in the background. Keep the log outside the worktree (it isn't gitignored). [verified]
- **`GlassScroll.Moving` stays true after a PlayTestBase `TapAt` on a row that the tap rebuilds** (the person card's rename pencil): the
  view's `fingers` count stays at 1 (the pointer-up never reaches the view, nor the panel root), so `Snap()` waits forever and no refit lands.
  `GlassScroll.Fill` now skips that gate. Whether a phone does the same is unproven: if a GlassScroll stops fitting whole rows after a tap
  that rebuilds its content, check `fingers` (reflection) first. [verified in the Editor]
- **Look shots with a throwaway `[Explicit]` class through `Tools/shot.sh Class.Method`** (PROJ/EDITOR_LOG set): set a shader property on the
  live material (`ParticleSystemRenderer.sharedMaterial.SetFloat`) between shots to compare tunings in one run. [verified]

### 2026-12-09 · #878 offline: porting smoketan.py, and two partial-class traps
- **Bench + render for a new building:** `HouseBench smoketan <dir>` writes PLYs (set A at x −0.39, C at +0.39, each turned 30°);
  `Tools/HouseBench/render-smoketan.py` renders them with the source script's front camera (ortho scale and target height copied from
  `smoketan.py`'s `front` shot) and `ffmpeg -i original.png -i port.png -filter_complex vstack` stacks the pair for the comparison
  (`F:/GameDev-media/building-looks/smokehouse-tannery/port/compare-*.png`). Copy the camera numbers, or the pair can't be compared.
- **Static colours across partial files:** a `static readonly Color` in one `Pieces` file that reads another file's static (`HGold`) can
  read it before it is set (C# runs each file's static initializers in an order you don't control). Use `Palette.*` directly.
- **A new building over the 4.5k piece budget:** the trades' 5.5k (`TownTradeVertexBudget`) applies; set C's plank cladding is what
  tips it over (drop the back planks, as the trades' set C does).
- **offline-csc for View.Tests:** name `AquariumCiv.Game.UI` in the same run before `AquariumCiv.View`, or View.Tests compiles against the
  Editor's stale View DLL and reports dozens of unrelated missing types.

### 2026-12-09 · #888 last sitting: the quarantine list to empty (Editor)
- **A line "of this month" is invisible to the cards and the teasers.** `SimCore.Annotate` pays a teaser off only with `t.month < e.month`,
  and a return card needs `e.month > cards.since`. A test that opens a thread (or calls `CardsSeenToNow`) and records the payoff in the
  same month gets neither. Live a little first (`GameClock.DebugAway(0.2)`: ~2 months, under the stack's 0.25 h so no return stack),
  then record. Record a two-person line with `DebugChronicle(kind, text, a, b)`: setting `otherNotableId` after `Chronicle()` is too
  late (the `Chronicled` listener annotates at once). A 24 h away lives 144 months and buries one card in "Also…": use 1 h. [verified]
- **(Fixed 2026-12-10, verified in the Editor)** both cheat notes below: the bush pickers cheat now sends them for 3 view hours, and "Fish bite now"
  keeps asking for its catch until one flies (`FishingView.Fisher.hurry`, dropped after 60 s). The real loss path was not only a block restart: the
  fisher's block seconds jumped past the hurried bite in one frame (s 34.6 -> 53.0; a skip of over 5 s replays no events), and the next bite (a
  miss) cleared the hurry. Now a skip past the hurried bite or a restart re-asks it, and only a launched catch clears it. Log: `[FishingView] hurry`.
- **Debug cheats with a short block:** the bush pickers' 0.8 view hours are 12.8 s of a morning; the walk plus a fly and two shots used
  them up. In a test call the planner (`DebugPickersNow(now, 3, 3f)`) and wait for the effect before any shot. [verified]
- **"Fish bite now" can be lost:** when the planner starts the fisher on a new block before the hurried catch, the hurry goes with the
  old block. The test presses again (up to 3). Both runs needed the 2nd press (log: "nibbles 4 catches 0 misses 2"). [verified]
- **Screen-luminance asserts:** one grab is one random set of drops; average several grabs. At noon the "changed pixels" of a spray are
  mostly wet ground, which reads 1.08-1.16x lighter than the dry land there (a lead for #379, not fixed). [verified]

### 2026-12-10 · #878 tier fixes (Editor)
- **The full failure text is in `Temp/agent/test-runs/<tag>.status.json`** (`Message`, `Output`): the summary line cuts it at 300 chars,
  which hid who overlapped whom (the warm-wall scene, the mead hall's step vs its bench). Read it before guessing. [verified]
- **A settle failure can sit on another seed offline:** Mono (Editor) and CoreCLR (`Tools/SimTests`) grow different towns, so
  "preset 101 seed 1" in Unity was seed 5 offline. Fix it offline, then probe the Editor's seed with `unity command eval` (a 70-year box
  runs in ~10 s there: grow it, list `Settlement.Standing()` and the buildings with `lotId == 0`). [verified]
- **An added lot laid out on an era's day pushes the next wave aside:** the smokehouse and tannery on the town's day took the first
  workshop's and bakery's ground, and those later took the church's. Lifting them when a building fails is too late; lay added lots at
  the first year's turn (`Settlement.Yearly`), after the era's first buildings. [verified]

### 2026-12-10 · #878 round 2: AnimLab draws the real smokehouse and tannery; a request can turn AnimLab's camera
- **B91 clips in AnimLab showed grey balls for the building** (AnimLab knows no `box`/`rod`/`barrel`/`bench`/`spot`/`smoke` kind: the
  default case draws a small grey ball). `AnimLabBuilder.BuildCell` now spots a B91 clip (a `box` object with id `hut`/`hearth`/`loft`),
  draws the game's `Pieces.DrawSmokeTan` (set A) on the design lot at the origin (k 1, -z = front: the clips' own frame) and leaves those
  static stand-ins undrawn; the things people move are drawn as before. [verified: 22 clips 878-*]
- **A real building can hide what a stand-in box did not** (878-smoke-warmwall sat behind the hearth block, 878-tan-wash knelt behind the
  tannery). `Tools/animlab/prep.py` takes `"yaw"` / `"pitch"` from the request's `"animlab"` header (AnimBench ignores the header), so
  re-queue the clip and set `animlab.yaw` in the request: AnimLab yaw = `atan2(-x, -z)` of the camera's side (0 front, -90 right). No
  clip change, no re-sign-off. [verified]
- **Run `animlab.sh render` from a worktree:** export `UNITY_PROJECT_PATH=F:/GameDev-wt/<dir>/AquariumCiv` (its `ueval` passes no
  project path; with two Editors open it would pick one). AnimLab draws no dog (`dogx`) yet: 878-pup's pup is missing.

### 2026-12-10 · Tester #878/#688/#685 pass (worktree 878) notes
- **A worktree Editor logs to its own file** (`-logFile F:\GameDev-wt\Editor-878.log`, see the Editor's command line), not `%LOCALAPPDATA%\Unity\Editor\Editor.log`. `run-tests.sh` watches the default log for its stall guard unless you pass `EDITOR_LOG=<that file>`: without it, a long PlayMode run is stopped as STALLED. Find the path with `(Get-CimInstance Win32_Process -Filter "ProcessId=<pid>").CommandLine`. [verified]
- **One finger pans; two fingers turn** (#587). A tester "rotate" drag with one finger pans the camera off the subject (my tannery use shots showed empty ground). Turn with a two-finger twist (`CameraModePlayTests.Twist`). [verified]
- **Find missing materials** with `Resources.FindObjectsOfTypeAll<Renderer>()` and check each `sharedMaterials` entry for null or `!shader.isSupported`: it names the object behind a magenta blob. [verified]
- **The Clean button isn't on the town HUD** (History/Kit/Stories): a tap on `hud-clean` there does nothing. Clean mode must be entered another way before wipe strokes. [verified]
- Game view sizes via `PlayTestBase.OpenSlice/OpenBox(w, h)` (1080x1920, 1080x2400, 1640x2360) worked as before. [verified]

### 2026-12-10 · #878 round 3 (tester fixes, Editor)
- **A view that caches `BoxView.BuiltMaterial` (or any box material) must re-read it after a rebuild:** `BoxView.Clear` destroys `landMat`
  and the next read makes a new one. WindView kept the village mill (same era, seed, set) over the town turn's `Box.Rebuild()` and drew it
  with the dead material: the magenta mill. `WindView.Rematerial` now re-reads it on every sync; `SmokeTanRound3PlayTests` asserts no drawn
  renderer has a null or unsupported material after the town turn. [verified]
- **Raycast the box's buildings on layer 2:** the chunks' AO MeshColliders sit on Ignore Raycast (`BoxView.AoLayer`), so a plain
  `Physics.Raycast` misses every building. Pass `1 << BoxView.AoLayer` (CampCheats' fly-in yaw picker does). [verified]
- **An offline living-land town (`SimTests`) does no work until the camp gate is open:** `sim.ForceNextEra()` from a new ecology world
  leaves `BeforeCamp` true, so everyone does the tribe's work (nothing). Set `sim.State.eco.campGateMonth = 0` first (StageCamp opens it). [verified]

### 2026-12-11 · #972/#973: two Editors at once (main + worktree), and how the second one died unseen
- **Two Editors side by side work** (main `F:/GameDev` + `F:/GameDev-wt/972`, Library seeded by robocopy, 2.4 GB in ~2 min):
  every call must name its project (`--project-path`, or `PROJ` / `EDITOR_LOG` / `LOCK` / `UNITY_PROJECT_PATH` for the
  scripts). Heavy batches still take turns: the machine, not Unity, is the limit. [verified]
- **The worktree Editor quit while idle** (~15:00) while the other session ran `restart-editor.sh` for the main Editor,
  which was already dead. Likely cause: the quit `eval` reached the only Editor left. Not confirmed. Before restarting
  while a second Editor is open, check that `unity status --project-path <yours>` lists your own Editor.
- **`editor-health.sh` doesn't notice a dead Editor:** it only reads the log (`EDITOR_LOG`), so it passed on a log that
  had already stopped, and `run-tests.sh` then waited out READY_WAIT_S on each of 17 batches (85 min, all SKIPPED).
  Run `unity status --project-path <yours>` right before a batch. A short `READY_WAIT_S=180` limits the damage. [verified]
- **A Monitor that greps the Editor log for `Crash` fires on startup:** the log prints `StartBugReporterOnCrash`. Match
  `Crash!!!` or the stack header instead. [verified]

### 2026-12-13 · run-tests.sh: a bad filter type reported the last run's results as its own
- **`"playmode|Class.Method|test|tag"` ran nothing:** `test` is not a filter type, and the summary printed the previous run's
  results (two smoke tests) as `tag`'s. Two "passes alone" checks for #979/#986 were really stale results, and one test was
  quarantined on that false premise. The only filter types are `testName` (the default: leave the field empty), `assembly`
  and `category`. One test: `"playmode|Class.Method||tag"`.
- **The fix:** `run-tests.sh` now refuses any other type (`REFUSED`). If a name filter doesn't match every
  result's name, it prints `WRONG RESULTS` instead of a pass. Read the test names in `<tag>.status.json` before you trust a
  single-test pass. [verified]

### 2026-12-14: how balanced is town life? (`Tools/lifewatch/report.py`, #993)
Watch a grown town with no cheats, then turn the log into one HTML page:
`EXPLICIT=1 PROJ=<project> bash Tools/run-tests.sh "playmode|WatchATownTwoDays||townwatch"` (about 11 min, run it in the background), then
**copy `<project>/Temp/agent/townwatch` somewhere durable at once** (Unity clears `Temp/` when the Editor closes: one run was lost that way), then
`python -I Tools/lifewatch/report.py <run dir> [--before <run dir>] --out <page>.html` (a `.json` of the numbers lands beside it).
The tiles: time on the move, the biggest all-at-once switch (people changing what they do in the same real second, held moments left out),
those switches per view day (a fifth of the town or more), time doing one thing, walks that end somewhere else. The charts: a day's mix by
hour, everyone's day as rows, switches per second, walking by hour, a top-down map of where the day is spent, frames. Targets are estimates.
To find what a spike is, load `report.Run(dir, label)` in Python and look at the from -> to activities in the second before it.
**The story lenses** (`Tools/lifewatch/narrative.py`, same page): the probe also writes `people.csv` (names, stage, job, role, trait, partner /
friend / rival), `said.csv` (every caption line with its speaker, card peeks, and the wordless chatter marks and ritual symbols as they appear),
`moments.csv` (held moments and B11 stories starting and ending) and `chronicle.csv`. Most player text already goes through one funnel that logs
it (`[ShowMe] line (<kind>) on the caption for <speaker>: <text>`), so the probe listens to `Application.logMessageReceived` instead of
patching the game. The page then shows: what there is to watch and the quiet gaps, who spends time with whom (and whether the named friends
and rivals ever meet), each life's variety and how much is a replay of yesterday, who the stories are about, and every caption with what its
speaker was doing. `--read <fragment.html>` puts a written read under the intro.

### 2026-12-15: count what the eye sees, not the plan (`Tools/lifewatch/lenses.py`, #1007)

The plan's activity flips before the body does: 12 of the "14 at once" at 11:49 in the #993 watch were plans that had changed while the
bodies still walked for ~6 s. And the old `moment` column was 0 in every row, because it read `MomentPlayer.Playing` (story cards), which
held moments never set. The probe (`TownLifeWatch.WatchATownThreeDaysAsPlayed`) now writes, per row, `walking` (`PeopleView.IsWalking`),
`drawn` (`StyleOf`, the pose) and `inframe` (the camera's viewport); the moment flag also reads `sim.PlayingMoments()`; `sim.csv` logs the
sim each month (food, cap, wood, housing, foodLow/crowded, the next want, homes and the fullest); `people_start.csv`/`people_end.csv` the ties
and homes. It opens `OpenBoxAsPlayed` and **advances the sim half a month first**: a grown cached box opens on a month boundary, so its first
view day is played twice (#1001) and a watch from there over-counts replay. Three view days (960 s).
`lenses.py` adds a section to the report: together by where bodies stand (small groups vs crowds, the named partner in reach or not),
tasks as a viewer reads them (a walk joins what it leads to) with what came next, the biggest switches by the body against a random-timing
floor (each change moved within its own hour, median of 40 draws), crowd break-up after a big moment, ties seen, the right mouth (a keyword
placeholder until lines carry labels, #1014), troubles true/said/shown from `sim.csv`, replayed days, and the share in frame. Older runs
fall back to the plan and say so.


### 2026-12-17: offline compile and C# version (#1014)
- `Tools/offline-csc.py` reports stale errors from an assembly it didn't rebuild: list every assembly the changed one references
  (for View work: `AquariumCiv.Sim AquariumCiv.Life AquariumCiv.ShowMe AquariumCiv.View`, plus a test assembly to check tests).
- Unity's C# is 9: no `with` expressions on structs (records only). Use a helper with named optional arguments instead.
- A `sim-tests.sh` started detached with `( ... &)` outlives its shell and keeps `testhost` holding `SimTests.dll`; the next build then
  fails with MSB3027. Run it with `run_in_background` instead; stop the leftover `testhost` by its process id.
- The lifewatch's "right mouth" now reads the labels each caption carries (`[ShowMe] line (...) on the caption for X [labels]`); a
  staged moment's step (a dance, a wave) does not count as walking.

### 2026-12-18: the nightly baseline kept dead failures and skipped three classes (`Tools/test-baseline.py`)
- **Dead failures stayed.** `latest.json` kept a test's last result until that test ran again, and a renamed, deleted or `[Explicit]`
  test never runs again. So a replaced test's old failure stayed in `report.md` for good (#981: `EcoMistViewPlayTests` had replaced
  its puddle test with two passing ones on 2026-12-14; the retired `EcoPhonePlaythrough` still showed "failing" from 2026-12-04).
  Fix: each result is stamped with the run that covered it (`run`). After a run, `prune` drops that run's tests that it no longer
  returned. Before the PlayMode pass, rows of PlayMode classes that are gone or all `[Explicit]` are dropped. Older rows without a
  stamp are matched by class (PlayMode) or by the `sim:` prefix.
- **Three classes never ran.** `playmode_classes()` cut a class's body at the next `class` word. So a nested helper above the tests
  (`SettingsPlayTests.FakePhone`, `PersonCardPlayTests.DollStepWatch`, `ShowMePlayTests.JumpAudit`) left the class with "no tests". The
  nightly ran the helpers as filters instead (0 tests, about 40 s each). Fix: `class_body` reads to the class's own closing brace.
  After the fix, 150 classes: those three are added, and 5 helpers are dropped (also `StoryEventShots.BodyWatch` and the Explicit
  `OpenQuestionsSignOff.Results`). Their first night may show failures nobody has seen yet.
- A dry run against a copy of `latest.json` shows what a change drops: load the script with `importlib`, set `tb.WT` to the
  worktree, and call `playmode_classes()`.

### 2026-12-22: a pass on a mixed tree hides failures (#1077 to #1084)
- Five changes tested together in one Editor pass were green; two of them failed a test when run alone. Both faults were in the
  tests (a random shower in a "it dries" check; a hunt test that kept the planned rabbit's id), hidden by luck of the seed. **Before
  merging a branch split out of a mixed tree, run its own tier on that branch**: `git switch --detach <branch>` in `F:/GameDev`, recompile.
- `run-tests.sh` with a wrong assembly name reports `total: 0` and goes on: the view tests are `AquariumCiv.View.Tests`.

- 2026-12-22: `tests-for-change.py` named a helper class nested in a test class (BodyWatch, DollStepWatch, JumpAudit) instead of the test class, so 0 tests ran and PersonCardPlayTests and ShowMePlayTests were silently left out. About 20 files were affected. Fixed; a class in the tier that ends with `total: 0` is still worth a look.

## 2026-12-22: finding leaked meshes, and two test-run traps (#1091)
- **Meshes that outlive their box:** diff `Resources.FindObjectsOfTypeAll<Mesh>()` before and after an `OpenBox`, open it again, and list by name
  what is still there (`MeshLeakPlayTests`). Compare two closings: a shared cache shows up once, a leak every time. A mesh built with
  `MeshBuilder.ToMesh` belongs to whoever built it: nothing frees it with its GameObject. New CampLife meshes go in `CampLife.Meshes.cs`.
- **`rerun|<tag>` after an Editor restart says "nothing failed" and runs nothing** (the restart guard's reopen clears `Temp/agent`): rerun the
  test by name (`playmode|Full.Name|testName|tag`).
- **Taking a life group flies the camera to its ground:** a helper that picks a screen spot must wait for `!BoxCamera.IsFlying` first (`KeeperPlaces`).

### 2026-12-23: a Keeper's thing can be drawn away from where the sim put it (#1101)
- The view picks its own spot for a thing by the fire (`ConsequencePropsView`, `CampSpots.Spot`), so a rule added only to the sim's `PropSpot`
  passes every sim test and changes nothing on screen (the woodpile by the supper table: sim z 1.15, drawn z 0.98). A "keep off this ground"
  rule goes in both: `SimCore.PropSpot` and the view's `UnderLot`. `B3VillageThings` checks the drawn spots and logs both when it fails.

### 2026-12-29: frame recordings came out washed out, and the camera drifted (#1118)
- Shrinking `ScreenCapture.CaptureScreenshotAsTexture()` through a default `RenderTexture` applies the sRGB curve twice. Use `RenderTextureReadWrite.Linear` for the target and a linear `Texture2D` to read back (`ShelfThingsShots.Save`).
- A pose outside the player's pan limits eases back during a recording: set `BoxCamera.enabled = false` while the frames are taken.
