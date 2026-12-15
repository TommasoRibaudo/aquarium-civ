# Aquarium Civ — agent working rules

Mobile (iOS/Android) idle civilization builder: a tiny 3D civ in a glass terrarium.
Design and research docs: `docs/` (start at `docs/README.md`; decisions in `docs/decisions.md`).

## Layout
- `F:\GameDev` = git root (public GitHub repo `aquarium-civ`, Git LFS for binaries)
- `AquariumCiv/` = Unity project, **Unity 6000.3.27f1 (6.3 LTS)**, URP, `com.unity.pipeline` installed
- `docs/` = research, decisions, design

## Driving the Editor (Unity CLI + Pipeline)
- Before any scene/prefab/asset edit: `unity status --project-path F:\GameDev\AquariumCiv` → state must be `ready`.
- **Before taking `.agent-editor.lock`: `bash Tools/editor-health.sh`.** Exit 1 → `bash Tools/restart-editor.sh` first (a reload over 20 s, or 3+ tickets since the last restart). Exit 2 → C: is nearly full: tell the user. A long-lived Editor cost 3.3 h in one run and hid a leak of 81 glass panes. `Tools/run-tests.sh` also restarts it by itself before a run once it has done 120 domain reloads (#818).
- Wait for long Unity runs in the background and end your turn. A hook (`Tools/hooks/no-poll.py`, #820) refuses
  foreground poll loops, sleeps of 30 s+, foreground CI watches and foreground test batches: don't work around it.
  A Monitor tool script reaches the hook as a plain Bash call: put `# monitor` on its first line.
- PlayMode UI tests call `GameUiPanel.AcceptInputUnfocused(true)`; UI Toolkit drops taps while Unity isn't the foreground window.
- Never run a bare `unity command test run` (it runs everything and blocks the Editor): filter by assembly, class or category.
  The hook refuses it too.
- **Never hand-edit `.unity` / `.prefab` / `.asset` YAML while an Editor is reachable.** Use `unity command ...` or `eval`.
- Discover commands with `unity command` / `unity command --tag <tag>`; don't guess names.
- Full Pipeline command reference: `AquariumCiv/Library/PackageCache/com.unity.pipeline@*/Documentation~/commands/*.md`.
- Unity's Claude Code plugin (`unity@claude-plugins-official`) is installed user-wide: use its `unity:*` skills
  (unity-cli, urp-postprocessing, ui, build-live-game, ...). Don't install a second local copy of `unity-cli`.
- Run `unity` from **Bash** (not PowerShell): PowerShell splits quoted C# into multiple args.
  Set `UNITY_NO_PAGER=1 UNITY_NO_BANNER=1`.
- `eval` C#: use `UnityEngine.Object` (plain `Object` is ambiguous).
- Screenshots: `unity command screenshot --view scene|game --output F:/GameDev/AquariumCiv/Temp/agent/<name>.png`.
  (`capture scene_view/game_view --save_path` writes under `Assets/` — avoid.)
- Console: `unity command console get --tail N --format json`.
- If commands can't connect: check Safe Mode (compile errors) with `unity pipeline list`. Don't loop retries or
  fall back to editing YAML — report to the user.
- Tooling facts and past fixes: `docs/tooling.md`. Read the relevant section before fighting a tool. **Append a dated
  entry the moment you solve a tooling problem.**

## Never let a Unity call hang silently (user rule — super important)
Every time something runs in Unity (open, recompile, eval, tests, builds, imports, installs):
- Short calls: pass `--timeout 60` (or less) so they can't block for more than a minute.
- Anything that may take longer runs in the background with something that **wakes you if it stalls**:
  - Test runs: `Tools/run-tests.sh` / `Tools/shot.sh`. Their stall guard stops the batch (exit 3, `STALLED` line) when
    the Editor log goes quiet for `STALL_S` or the Editor restarts, so the notification comes within minutes.
  - Anything else (open, recompile after a big change, imports, builds): start it in the background and arm the
    Monitor tool with an until-condition plus a timeout (e.g. state `ready`, or the log line you expect). One check
    after a minute is fine; **don't post a status every minute** (#820: that cost tokens, not time).
  - What to look at when it stalls: `unity status --project-path F:\GameDev\AquariumCiv --format json`,
    `unity command console get --tail 10`, the Editor log (`unity logs` / `%LOCALAPPDATA%\Unity\Editor\Editor.log`).
- **A stalled call is usually a modal dialog.** Check first:
  `powershell -NoProfile -ExecutionPolicy Bypass -File Tools/unity-dialogs/dismiss-dialogs.ps1` (add `-Click` to answer
  the safe ones; unknown dialogs → see `docs/tooling.md` §1, or ask).
- If it looks stuck (no progress, state not changing, modal dialog, Editor gone), stop and tell the user what is
  stuck — don't wait silently or retry blindly.

## Testing (reshaped 2026-11-30, #817; details in docs/workflow.md §6 and docs/tooling.md "How to write a PlayMode test")
- **Sim/Life change:** `bash Tools/sim-tests.sh` (fast tier, ~1.5 min). `Tools/sim-tests.sh <Name>` for one class.
  The full suite (`--all`, ~9 min) runs in CI and in the nightly baseline, not by hand.
- **Unity change:** `python -I Tools/tests-for-change.py` prints the ticket tier (the classes your diff touches, plus
  smoke). Run exactly that, in the background. Broad types (PeopleView, ...) are covered by the nightly baseline.
- **Failures are marked NEW or KNOWN** against the nightly dev baseline (`F:/GameDev-baseline/`). NEW = yours: fix it.
  KNOWN = already fails on dev and has its own "Fails on dev: <Class>" issue: don't hunt it inside your ticket, and
  don't rerun the base commit to prove it. Rerun only what failed: `bash Tools/run-tests.sh "rerun|<tag>"`.
- **A flaky test is a bad test: quarantine it, don't hunt it** (owner, 2026-12-02). Two runs that disagree, or a test
  that also fails on dev → mark it `[Explicit("flaky: ... (#888)")]` and add it to the one quarantine issue (#888,
  rewrite or delete later in one sitting). No issue per test, no Editor hours on it. Never rerun a class more than twice
  in one ticket. Routine `run-tests.sh` batches are normal work: just run them.
- **Shots and recordings never run as a batch:** `bash Tools/shot.sh Class.Method` reruns only the shot you changed.
- **Tests watch life, they don't force it** (owner, 2026-12-14, #989): life tests open `OpenBoxAsPlayed` and `WatchDays`,
  assert only what a player would see; no deadlines, quotas or busy floors on people; never change life code so a test or
  census sees something.
- **New PlayMode tests follow the rules** in docs/tooling.md: build state with the cached boxes and cheats (no long
  time skips), wait for conditions (`Until` throws), no fixed wait over 1 s, reset what you touch. A logic-only check
  goes in EditMode or SimTests, not PlayMode.

## Animation work: Editor last (user rule, 2026-11-30)
Work on motion, timing, poses and beats **without the Editor**; open it only for what offline tools can't show.
- **People (dolls):** `bash Tools/AnimBench/run.sh <clip.json | name>` steps the game's own `DollMotion` / `View/Beats/**`
  outside Unity (~5-15 s, any worktree, many at once). Read `out/<clip>/sheet.png`; show the user `clip.mp4`,
  `clip-0.25x.mp4` or the gifs. `dotnet test Tools/AnimBench.Tests` runs the principle checks. Clip schema and camera:
  `Tools/AnimBench/README.md`. Iterate here until the user likes the motion.
- **The Editor only for:** the real look (AnimLab: `bash Tools/animlab.sh queue <clip>` + `render`, once per approved
  clip), live in-game clips with cheats (`animlab.sh live`), and rigs AnimBench lacks (animals: `QuadDoll`; its
  `QuadMotion` poses are pure code and could move into AnimBench).
- **Other offline tools:** `dotnet test Tools/SimTests` (Life/Sim logic), `Tools/offline-csc.py` (compile check without
  the Editor), Blender 4.5 headless (meshes, model renders), ffmpeg (cuts, frame grids, gifs), headless Chrome (UI mocks).
  Recipes: `docs/tooling.md`.

## Loop after every C# change
1. `unity recompile --project-path F:\GameDev\AquariumCiv` → no compile errors.
2. `unity command console get` → no new errors/warnings.
3. Visual change? Take a screenshot and look at it. The user is the final judge of look & feel.
4. Logic change? Add or run tests: the tier for your change (Testing, above). Check the test count isn't 0.
5. Visual, UI, interaction or gameplay change? The ticket tier includes the slice smoke test (`SlicePlaythroughSmoke`);
   it builds the real scene with every bootstrap, which per-feature tests don't. Run the **`tester`** sub-agent
   (`.claude/agents/tester.md`) after **6 view tickets or 4 hours of merged Editor work, whichever comes first**, unless
   the user sets another cadence, with a brief: what changed, what to play, what to watch for, a pass list, the fresh-box
   path, and scene sanity (leftover roots, mesh count). Don't touch the Editor while it runs. Fix its **[real]** findings
   before calling the work done; list **[polish]** ones for the user to decide. Always run it before a prototype goes
   to human testers.

## Conventions
- Slice work is tracked as GitHub issues on the Slice board and run in lanes (no-Unity work in parallel worktrees,
  Editor work one at a time behind `.agent-editor.lock`): read `docs/workflow.md` before starting a slice issue.
- Commit before large scene/prefab changes.
- **`main` is protected**: work on a branch, open a PR (`gh pr create`), let CI pass, then merge. Never push to `main`
  or use `pull_request_target`. See `docs/ci.md`.
- **Debug panel stays current:** whenever a prototype adds a resource, mess type, event, variant or other testable
  state, add a cheat for it to the debug panel (give, spawn, skip to, toggle) in the same change, so you, the tester
  and the user can reach it without waiting.
- **People use everything (core rule):** any new thing in the box (prop, building, plant, animal, decoration) ships
  with how the people use it, for work **and** for play or life (kids play, grown-ups sit, gather, react), plus a
  debug cheat to trigger it; add its row to `docs/design/people-and-things.md`. A thing nobody touches is not done.
  Their animations are **specced first and signed off by the user** (spec in `docs/design/animation-specs.md`, then
  the clip in the AnimLab review) before they merge.
- Judge player-facing work against `docs/game-design-practices.md` (the design docs still win).
- Player-facing text (choices, stories, bubbles) follows `docs/design/writing-events.md`: checklist, style guide, cast of things.
- Editor helper tools live in `Assets/Editor/Agent/`.
- Free assets only for now (KayKit CC0, Kenney CC0). Record source + license of every imported pack in `docs/assets-log.md`.
- Unity CLI is beta: don't run `unity self-update`, `unity bug`, or plugin installs without asking.
