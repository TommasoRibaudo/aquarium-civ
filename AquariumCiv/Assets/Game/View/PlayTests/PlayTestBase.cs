using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// Every start-up bootstrap of the game, for a scene loaded by a test. Unity runs them after the first scene only, so a
    /// scene loaded in play mode gets them by hand; a test that hand-picks a list misses views, and a bug that needs two of
    /// them together (tester batch 3: the first run cleared the shaping tool) never shows. Found by reflection, so a new
    /// bootstrap joins by itself.
    /// </summary>
    public static class Bootstraps
    {
        /// <summary>The [RuntimeInitializeOnLoadMethod(AfterSceneLoad)] methods in the game's assemblies.</summary>
        public static List<MethodInfo> Find()
        {
            var list = new List<MethodInfo>();
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = a.GetName().Name;
                if (!name.StartsWith("AquariumCiv.") || name.Contains("Tests")) continue;
                foreach (var t in a.GetTypes())
                    foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        var at = m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                        if (at != null && at.loadType == RuntimeInitializeLoadType.AfterSceneLoad) list.Add(m);
                    }
            }
            return list;
        }

        /// <summary>Runs them all (each guards against a second copy), plus the time-lapse, which is made on demand.
        /// Returns how many ran.</summary>
        public static int All()
        {
            var list = Find();
            foreach (var m in list) m.Invoke(null, null);
            TimeLapseView.Ensure();
            return list.Count;
        }
    }

    /// <summary>
    /// The shared harness for play tests on the real Slice scene at a portrait phone size: unfocused input, a pinned seed,
    /// a save of the test's own (<see cref="SaveSandbox"/>; the player's is never touched), every bootstrap, touch helpers, a
    /// list of console errors, and at teardown the leak check (<see cref="LeakCheck"/>). One InputTestFixture class per run,
    /// as ever.
    /// </summary>
    public abstract class PlayTestBase : InputTestFixture
    {
        protected const string ScenePath = "Assets/Game/Scenes/Slice.unity";
        /// <summary>The running project's own Temp/agent folder (a worktree's shots stay in the worktree).</summary>
        protected static string Shots => Application.dataPath + "/../Temp/agent/";
        /// <summary>Media to keep (sign-off shots, look passes): outside the project, since Unity empties Temp/ when the Editor quits.
        /// AC_MEDIA overrides; else the repo's sibling folder GameDev-media/ (F:/GameDev-media/). Pass Media + "..." to <see cref="Shot"/>.</summary>
        protected static string Media => (System.Environment.GetEnvironmentVariable("AC_MEDIA") is string m && m.Length > 0 ? m.TrimEnd('/', '\\')
            : Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "..", "GameDev-media")).Replace('\\', '/')) + "/";
        protected Touchscreen touch;
        protected int touchId = 1;
        protected readonly List<string> errors = new();
        protected string savePath;
        /// <summary>How many bootstraps the last <see cref="OpenSlice"/> ran.</summary>
        protected int bootstrapsRun;
        bool soundWas, opened;

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Exception || type == LogType.Error) errors.Add(msg + " @ " + string.Join(" < ", (stack ?? "").Split((char)10).Select(l => l.Trim()).Where(l => l.Length > 0).Take(14)));
        }

        /// <summary>Loads Slice with a new box (or the save on disk, <paramref name="freshSave"/> false) and every bootstrap.
        /// <paramref name="seed"/> pins the world so a failure replays (0 = a random box).</summary>
        protected IEnumerator OpenSlice(int w = 1179, int h = 2556, int seed = 0, bool freshSave = true, bool skipFirstRun = true, bool bootstraps = true)
        {
            PeopleView.OpenAtVillageTime = false; // #1008: a test box opens at 09:00, as the tests expect; OpenBoxAsPlayed turns it back on
            LogAssert.ignoreFailingMessages = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            GameUiPanel.AcceptInputUnfocused(true); // UI Toolkit drops taps while the Editor is behind another window
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            savePath = GameClock.DefaultSavePath;
            if (!opened)
            {
                soundWas = GameSettings.Sound;
                opened = true;
            }
            GameUiPanel.Toasts.ClearHolds(); // static: a prompt or peek an earlier test left up still holds the lane after its scene went
            if (seed != 0) GameClock.DebugNextSeed = seed;
            NewStartView.AutoArrival = !skipFirstRun; // #656/#677: a test that skips the first run has the stock set down at once (no walk-in)
            HeldMomentLean.Enabled = false; // #783: a held scene's lean moves the camera; a test that counts dolls at the opening view keeps it still (the lean's own tests turn it on)
            CampFrameView.Auto = false; // t1-camera: a test that stands still keeps the camera where it opened; its own tests turn it on
            SetSize(w, h);
            float waited = 0f;
            while ((Screen.width != w || Screen.height != h) && waited < 4f) { waited += 0.1f; yield return new WaitForSecondsRealtime(0.1f); }
            // after the resize: a Game view resize can blur the window, and the last test's GameClock saves its box on that focus loss
            // (OnApplicationFocus), which the new scene then loaded (tester fixes 2026-11-08: a 1640x2360 test left its ready jars behind)
            if (pendingBox != null)
            {
                // #821 OpenBox: the cached save goes into a folder of its own, so the last test's clock (still alive until the load, and
                // saving on focus loss or its autosave) can't write over it. CloseSlice points the clock back at the sandbox.
                GameClock.SaveFolderOverride = System.IO.Path.Combine(SaveSandbox.Folder, "box-" + (++boxLoads));
                Directory.CreateDirectory(GameClock.SaveFolderOverride);
                savePath = GameClock.DefaultSavePath;
                WriteBoxSave(savePath, pendingBox);
                pendingBox = null;
                freshSave = false;
            }
            else if (freshSave && SaveSandbox.Active)
            {
                // #821 (Editor pass): a fresh box gets a folder of its own too. The last test's scene lives until the load below, and
                // its clock still saves (FirstRunView.OnStep saves at every step, plus autosave and focus loss): Bundle5's first run
                // with seed 7531 loaded the 1234 test's box, written after the delete. A reload in the same test (freshSave: false)
                // keeps the folder; CloseSlice points the clock back at the sandbox.
                GameClock.SaveFolderOverride = System.IO.Path.Combine(SaveSandbox.Folder, "fresh-" + (++boxLoads));
                Directory.CreateDirectory(GameClock.SaveFolderOverride);
                savePath = GameClock.DefaultSavePath;
            }
            if (freshSave)
                foreach (var ext in new[] { "", ".bak" })
                    if (File.Exists(savePath + ext)) File.Delete(savePath + ext);
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#endif
            for (int i = 0; i < 90; i++) yield return null; // build, layout, the Game view size lands
            if (bootstraps && GameClock.Instance != null) bootstrapsRun = Bootstraps.All(); // without: what the older classes' own Open gets
            EveningTalkView.AutoStart = false; // a test that stands still mustn't lose its HUD to the close; its own tests turn it on
            yield return null; yield return null;
            if (skipFirstRun && FirstRunView.Instance != null && FirstRunView.Instance.Active) FirstRunView.DebugSkipAll();
            yield return null; yield return null;
            if (touch == null) touch = InputSystem.AddDevice<Touchscreen>();
            yield return null;
            errors.Clear();
            Application.logMessageReceived -= OnLog;
            Application.logMessageReceived += OnLog;
        }

        // ---------------- #821: cached grown boxes ----------------
        /// <summary>The grown states tests start from. Fresh: a new box (the old slice opens as a camp). Camp: a lived-in camp (the living
        /// land: CampCheats.StageCamp at 10 h, no kids; on the old slice, the same as Fresh). Village: MomentPlayer.DebugGrowVillage(14 years,
        /// or <c>villageYears</c>) (living land: CampCheats.StageVillage). Town: the recipe copied into nine classes: a 14-year village,
        /// DebugGrowVillage(30), ForceNextEra, DebugSkipYears(10) (living land: StageVillage(town: true)).</summary>
        public enum BoxStage { Fresh, Camp, Village, Town }

        /// <summary>Box saves by (stage, seed, living land, village years), for the whole run (a new play session starts empty).</summary>
        static readonly Dictionary<string, string> BoxCache = new();
        static int boxLoads;
        string pendingBox;

        /// <summary>
        /// Opens Slice on a grown box without growing it again: the first call for a (stage, seed, living land) in a run builds it the way
        /// the tests did (see <see cref="BoxStage"/>), saves it, and keeps the save in memory; every call (the first too, so they all start
        /// alike) then writes that save to a folder of its own and loads it with <see cref="OpenSlice"/>(freshSave: false).
        /// What a load restores: everything in the save (SimState: people, notables, era, year and month, buildings and lots, the land,
        /// mess, stock, the RNGs) and the box's view rebuilt from it; the time stamp is set to now, so the catch-up is a few milliseconds.
        /// What it does NOT restore (none of it is in a save): the view's hour (set it), the people's live plans and where they stand (the
        /// planner starts the day fresh), moments, staged scenes, toasts and the era wave that the live growth left playing, ShowMe's bubbles
        /// switch, CampLife.OnlyCheats and every other static switch the build set (they are put back as they were before the call). A load
        /// is an open (Session.newWorld false): CampFrameView frames it if its Auto is on, and SimCore.BeginVisit counts a visit (it may
        /// raise a held choice when dilemmas are on; they are off in the Editor).
        /// </summary>
        protected IEnumerator OpenBox(BoxStage stage, int seed = 7, bool livingLand = false, int w = 1179, int h = 2556, float villageYears = 14f)
        {
            UseLivingLand(livingLand);
            if (stage == BoxStage.Fresh || (stage == BoxStage.Camp && !livingLand)) { yield return OpenSlice(w, h, seed); yield break; }
            string key = $"{stage}/{seed}/{(livingLand ? "living" : "old")}/{(stage == BoxStage.Village ? villageYears : 14f):0.##}";
            yield return OpenCachedBox(key, seed, livingLand, w, h, () => GrowBox(stage, livingLand, villageYears));
        }

        /// <summary>#989 (owner 2026-12-14: "tests watch, they don't force"): a box as the phone plays it, for life tests. The living land
        /// is on, natural life is on (not <c>CampLife.OnlyCheats</c>), and the held-scene lean, the camera framing and the evening talk run as
        /// in play. Watch it with <see cref="WatchDays"/>; assert only what a player would see. (UI and camera tests keep
        /// <see cref="OpenSlice"/>'s still camera: they are about taps and layout, not life.)</summary>
        protected IEnumerator OpenBoxAsPlayed(BoxStage stage, int seed = 7, int w = 1179, int h = 2556)
        {
            yield return OpenBox(stage, seed, livingLand: true, w, h);
            PeopleView.OpenAtVillageTime = true; // #1008: the village's own hour, as a player opens it (OpenSlice set 09:00 for the rest)
            PeopleView.Find()?.OpenAgain();
            CampLife.OnlyCheats = false;
            HeldMomentLean.Enabled = true;
            CampFrameView.Auto = true;
            EveningTalkView.AutoStart = true;
        }

        /// <summary>#989: let the box live <paramref name="days"/> view days with nothing forced: the clock runs at 1x in the waking day
        /// (7.5 to 19.5 h) and 16x at night, so a day takes about 5 real minutes. <paramref name="each"/> sees every frame (count, check);
        /// return false from it to stop early. Nothing is cheated, staged or cleared.</summary>
        protected static IEnumerator WatchDays(float days, Func<PeopleView, bool> each = null, float realLimit = 0f)
        {
            var pv = PeopleView.Find();
            Assert.IsNotNull(pv, "the people view");
            double end = pv.Now.Absolute + days * 24.0;
            float t0 = Time.realtimeSinceStartup, limit = realLimit > 0f ? realLimit : days * 330f + 60f;
            while (pv.Now.Absolute < end && Time.realtimeSinceStartup - t0 < limit)
            {
                pv.timeScale = pv.Now.hour >= 7.5f && pv.Now.hour < 19.5f ? 1f : 16f;
                if (each != null && !each(pv)) break;
                yield return null;
            }
            pv.timeScale = 1f;
        }

        /// <summary>#753: a box made for one class. <paramref name="grow"/> runs once a run on a fresh box (seed, living land); the result
        /// is saved and cached under <paramref name="recipe"/>, and every call (the first too) loads that save exactly as the stage
        /// overload does. Use it when the shared stages don't hold what the class needs (an old camp leader, a lumbermill).</summary>
        protected IEnumerator OpenBox(string recipe, int seed, Func<IEnumerator> grow, bool livingLand = false, int w = 1179, int h = 2556)
        {
            UseLivingLand(livingLand);
            yield return OpenCachedBox($"{recipe}/{seed}/{(livingLand ? "living" : "old")}", seed, livingLand, w, h, grow);
        }

        IEnumerator OpenCachedBox(string key, int seed, bool livingLand, int w, int h, Func<IEnumerator> grow)
        {
            if (!BoxCache.TryGetValue(key, out var json))
            {
                var before = TestStatics.Capture(); // the build's switches (bubbles off, only cheats ...) must not outlive it
                yield return OpenSlice(w, h, seed);
                yield return grow();
                var clock = GameClock.Instance;
                Assert.IsNotNull(clock, "OpenBox: a clock to save the grown box");
                Assert.IsTrue(clock.Save(), "OpenBox: the grown box saved");
                json = File.ReadAllText(clock.SavePath);
                BoxCache[key] = json;
                Debug.Log($"[OpenBox] built {key}: year {clock.ActiveSim.State.Year:0.0}, {clock.ActiveSim.State.era}, pop {clock.ActiveSim.State.population}");
                TestStatics.Put(before);
                UseLivingLand(livingLand);
            }
            pendingBox = json;
            yield return OpenSlice(w, h, seed, freshSave: false);
            var sim = GameClock.Instance != null ? GameClock.Instance.ActiveSim : null;
            Assert.IsNotNull(sim, "OpenBox: the box loaded");
            Assert.IsFalse(GameClock.Instance.Session.newWorld, "OpenBox: the cached box loaded, not a new one (" + key + ")");
        }

        static IEnumerator GrowBox(BoxStage stage, bool livingLand, float villageYears)
        {
            var sim = GameClock.Instance.ActiveSim;
            if (livingLand)
            {
                if (stage == BoxStage.Camp) Debug.Log("[OpenBox] " + CampCheats.StageCamp(10f, 0, onlyCheats: false));
                else Debug.Log("[OpenBox] " + CampCheats.StageVillage(10f, stage == BoxStage.Town, 0, onlyCheats: false));
                yield return Frames(6);
                yield break;
            }
            Debug.Log("[OpenBox] " + MomentPlayer.DebugGrowVillage(stage == BoxStage.Village ? villageYears : 14f));
            yield return Frames(3);
            if (stage != BoxStage.Town) yield break;
            MomentPlayer.DebugGrowVillage(30f);
            yield return Frames(3);
            sim.ForceNextEra();
            yield return Frames(3);
            SimLayoutSource.DebugSkipYears(10f);
            yield return Frames(6);
            Assert.AreEqual(AquariumCiv.Sim.Era.Town, sim.State.era, "OpenBox: the town recipe made a town");
        }

        /// <summary>Writes a cached box save with its time stamp set to now (no catch-up for the time it sat in the cache).</summary>
        static void WriteBoxSave(string path, string json)
        {
            var e = JsonUtility.FromJson<AquariumCiv.Game.SaveStore.Envelope>(json);
            e.lastSeenUtc = DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture);
            File.WriteAllText(path, JsonUtility.ToJson(e));
        }

        /// <summary>Puts the settings back. Safe to call twice.</summary>
        protected void CloseSlice()
        {
            Application.logMessageReceived -= OnLog;
            var pv = PeopleView.Find();
            if (pv != null) { pv.timeScale = 1f; pv.Planner?.ClearLive(); }
            MomentPlayer.DebugHoldHurry = false;
            GameClock.DebugNextSeed = 0;
            CampFrameView.Auto = true;
            HeldMomentLean.Enabled = true;
            HeldMomentLean.DebugForget();
            NewStartView.AutoArrival = true;
            EveningTalkView.AutoStart = true; // #821: OpenSlice turns it off; it was never put back
            if (SaveSandbox.Active) GameClock.SaveFolderOverride = SaveSandbox.Folder; // #821: an OpenBox load had its own folder
            // (OpenSlice's other settings: LogAssert.ignoreFailingMessages is per test (a new LogScope each test), the InputSystem settings
            // are restored by InputTestFixture.TearDown, and the static switches below come back with TestStatics.Restore.)
            if (!opened) return;
            opened = false;
            GameSettings.Sound = soundWas;
        }

        /// <summary>#298: every play test starts on the old slice. The living-land switch is a PlayerPrefs value kept across
        /// runs (a cancelled run or the debug panel can leave it on), and <see cref="GameClock"/> reads it at Awake, so a test
        /// that inherits it plays a barren box. A living-land test turns it on with <see cref="UseLivingLand"/>.</summary>
        public override void Setup()
        {
            base.Setup();
            TestStatics.Snapshot(); // #821: normally taken already by SaveSandbox, before the first test of the run
            GameClock.EcologyPref = false;
        }

        /// <summary>Turns the living land (P8) on for the boxes this test opens; <see cref="TearDown"/> turns it off again.</summary>
        protected static void UseLivingLand(bool on = true) => GameClock.EcologyPref = on;

        /// <summary>Whatever a test did, the settings go back and no box may have leaked.</summary>
        public override void TearDown()
        {
            GameClock.EcologyPref = false; // #298: never left on for the next class
            CloseSlice();
            try
            {
                base.TearDown();
                LeakCheck.AssertClean();
            }
            finally
            {
                TestStatics.Restore(); // #821: every static switch a test set comes back (logged), shared queues are emptied
            }
        }

        // ---------------- helpers ----------------
        protected static void SetSize(int w, int h)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = a.GetType("AquariumCiv.EditorTools.AgentGameView");
                if (t == null) continue;
                t.GetMethod("SetSize").Invoke(null, new object[] { w, h });
                return;
            }
        }

        protected static IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            string file = (Path.IsPathRooted(name) ? name : Shots + name) + ".png"; // a rooted name (Media + "...") goes where it says
            Directory.CreateDirectory(Path.GetDirectoryName(file)); // a name may carry a folder ("night/...")
            File.WriteAllBytes(file, tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }

        protected IEnumerator TapAt(Vector2 p)
        {
            BeginTouch(touchId, p, queueEventOnly: true);
            yield return null; yield return null;
            EndTouch(touchId, p, delta: Vector2.zero, queueEventOnly: true);
            yield return null; yield return null;
            touchId++;
        }

        protected IEnumerator Drag(Vector2[] path, float step)
        {
            int id = touchId++;
            var p = path[0];
            BeginTouch(id, p, queueEventOnly: true);
            yield return null;
            for (int i = 1; i < path.Length; i++)
                while (Vector2.Distance(p, path[i]) > 0.01f)
                {
                    p = Vector2.MoveTowards(p, path[i], step);
                    MoveTouch(id, p, delta: Vector2.zero, queueEventOnly: true);
                    yield return null;
                }
            EndTouch(id, p, delta: Vector2.zero, queueEventOnly: true);
            yield return null; yield return null;
        }

        /// <summary>Waits (unscaled time) until <paramref name="done"/>, and FAILS the test if it isn't true after
        /// <paramref name="seconds"/> (#821: a silent timeout failed later with a misleading message, or not at all). Name the
        /// condition in <paramref name="what"/>. For a wait where "maybe it happens" is the point, use <see cref="WaitAtMost"/>.</summary>
        protected static IEnumerator Until(Func<bool> done, float seconds, string what = null)
        {
            float t = 0f;
            while (!done())
            {
                if (t >= seconds) { Assert.Fail($"timed out after {seconds} s waiting for {what ?? "the condition"}"); yield break; }
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }

        /// <summary>Waits (unscaled time) until <paramref name="done"/> or <paramref name="seconds"/> pass, whichever comes first, and
        /// carries on either way: for a nicer moment (a calm camera, the toasts gone) or a thing that may not happen. Returns nothing:
        /// a test that needs the condition uses <see cref="Until"/>.</summary>
        protected static IEnumerator WaitAtMost(Func<bool> done, float seconds)
        {
            float t = 0f;
            while (!done() && t < seconds) { t += Time.unscaledDeltaTime; yield return null; }
        }

        protected static IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        /// <summary>#558: with the Kit open, the seed is a choice in the life jar: the life slot, then the seed beside the species (the slot
        /// #643: the chooser always opens, the seed alone too). Asserts the seed ends up in hand.</summary>
        protected IEnumerator PickSeedFromLifeJar(GameHud hud, string shot = null)
        {
            // #668 (mock-up A): the seed is a tile on the kit's Ready shelf: no jar to open first
            if (shot != null) yield return Shot(shot);
            yield return TakeFromKit(hud, "kit-life-seed");
            Assert.AreEqual(GameHud.KitTool.Seed, hud.Hand, "the seed in hand, picked from the kit");
        }

        /// <summary>#668 (kit-redesign.md §4): takes a tile from the Keeper's kit by touch, the way a player does: Kit (if it isn't open),
        /// then the tile (a tool, the seed, a bush, a ready group or a shut jar). One place to change when the kit's layout changes.</summary>
        protected IEnumerator TakeFromKit(GameHud hud, string tile)
        {
            if (hud.OpenSheet != GameHud.Kit)
            {
                if (hud.Hand != GameHud.KitTool.None || hud.CleanMode) { yield return TapAt(GameUiPanel.ScreenCenter(hud.Root, "hud-clean")); yield return Frames(10); }
                yield return TapAt(GameUiPanel.ScreenCenter(hud.Root, "hud-clean"));
                yield return new WaitForSecondsRealtime(0.5f);
            }
            Assert.AreEqual(GameHud.Kit, hud.OpenSheet, "Kit opens the kit");
            Assert.IsNotNull(UnityEngine.UIElements.UQueryExtensions.Q(hud.Root, tile), tile + " is in the kit");
            yield return TapAt(GameUiPanel.ScreenCenter(hud.Root, tile));
            yield return new WaitForSecondsRealtime(0.4f);
        }

        /// <summary>P9 (#417-#419, #423): the Keeper places a ready jar's founding group near the camp by touch, the way a player
        /// does: Kit, the life slot (and the species in the chooser when two jars are ready), a tap on a glowing spot (the ghost),
        /// a tap on the ghost. Sets <see cref="LastPlaced"/>; asserts each UI step.</summary>
        protected IEnumerator KeeperPlaces(AquariumCiv.Sim.Eco.LifeSpecies s, string shotPrefix = null)
        {
            var sim = GameClock.Instance.ActiveSim;
            var hud = GameHud.Instance;
            LastPlaced = false;
            if (sim == null || hud == null || !sim.JarReady(s)) yield break;
            GameUiPanel.AcceptInputUnfocused(true);
            yield return WaitAtMost(() => hud.IsVisible && !(PersonCardView.Instance != null && (PersonCardView.Instance.AnyOpen || PersonCardView.Instance.BuildingOpen)), 30f);
            if (hud.SheetOpen) { hud.CloseSheet(); yield return Frames(10); }
            if (hud.Hand != GameHud.KitTool.None || hud.CleanMode) { yield return TapAt(GameUiPanel.ScreenCenter(hud.Root, "hud-clean")); yield return Frames(10); }
            yield return TapAt(GameUiPanel.ScreenCenter(hud.Root, "hud-clean"));
            yield return new WaitForSecondsRealtime(0.5f);
            Assert.AreEqual(GameHud.Kit, hud.OpenSheet, "Kit opens the kit");
            Assert.IsTrue(hud.LifeSlotShown, "a ready jar's tile is in the kit");
            if (shotPrefix != null) yield return Shot(shotPrefix + "_kit");
            Assert.IsTrue(hud.LifeRowOpen, "#668: the Ready shelf shows the jar's group");
            yield return TapAt(GameUiPanel.ScreenCenter(hud.Root, "kit-life-" + s.ToString().ToLowerInvariant()));
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(GameHud.KitTool.Life, hud.Hand, "the life tool in hand");
            Assert.AreEqual(s, hud.HeldLife, "the species in hand");
            var lpv = LifePlaceView.Instance;
            Assert.IsNotNull(lpv, "the life tool's view");
            yield return Frames(5);
            Assert.Greater(lpv.GlowCells, 0, "its ground glows");
            // taking a group flies the camera to its ground (the pond, a far wood): a spot picked on the way there is somewhere else by the tap
            var flyer = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : null;
            if (flyer != null) yield return Until(() => !flyer.IsFlying, 8f, "the camera arrived at the group's ground");
            int cell = GlowingCellOnScreen(sim, s);
            Assert.GreaterOrEqual(cell, 0, "a glowing spot on screen to tap");
            var p = lpv.ScreenOf(cell);
            yield return TapAt(p);
            yield return Frames(5);
            Assert.IsTrue(lpv.GhostShown, "the first tap on the glow shows the ghost: " + lpv.Last);
            Assert.IsTrue(sim.JarReady(s), "a ghost is not a placing");
            // the camera leans in on the ghost (user 2026-11-08): tap it where it is on screen once the lean has landed
            var bc = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : null;
            yield return new WaitForSecondsRealtime(0.2f);
            if (bc != null) yield return WaitAtMost(() => !bc.IsFlying, 8f);
            if (shotPrefix != null) { yield return new WaitForSecondsRealtime(0.4f); yield return Shot(shotPrefix + "_ghost"); }
            p = lpv.ScreenOf(lpv.GhostCell);
            yield return TapAt(p);
            yield return Frames(10);
            LastPlaced = sim.LifeIsPlaced(s) && !sim.JarReady(s);
            Assert.IsTrue(LastPlaced, "a tap on the ghost places it: " + lpv.Last);
            Assert.AreEqual(GameHud.KitTool.None, hud.Hand, "placed: the tool is put down");
        }
        protected bool LastPlaced;

        /// <summary>A cell the species may be placed on, as near the camp as the screen allows: its middle is on screen, clear of
        /// the HUD, and a tap there lands on the same cell.</summary>
        protected static int GlowingCellOnScreen(AquariumCiv.Sim.SimCore sim, AquariumCiv.Sim.Eco.LifeSpecies s)
        {
            var lpv = LifePlaceView.Instance; var mist = EcoMistView.Instance;
            var ground = new List<int>();
            sim.LifeGround(s, ground);
            int near = sim.LifePlaceCellNearCamp(s);
            float nx = near >= 0 ? AquariumCiv.Sim.Settle.SiteMap.CXc(near) : 0f, nz = near >= 0 ? AquariumCiv.Sim.Settle.SiteMap.CZc(near) : 0f;
            foreach (int c in ground.OrderBy(c => { float dx = AquariumCiv.Sim.Settle.SiteMap.CXc(c) - nx, dz = AquariumCiv.Sim.Settle.SiteMap.CZc(c) - nz; return dx * dx + dz * dz; }))
            {
                if (!sim.CanPlaceLife(s, c)) continue;
                var p = lpv.ScreenOf(c);
                if (p.x < Screen.width * 0.1f || p.x > Screen.width * 0.9f || p.y < Screen.height * 0.18f || p.y > Screen.height * 0.82f) continue;
                if (UiInput.Over(p)) continue;
                if (mist == null || !mist.GroundPoint(p, out var at) || AquariumCiv.Sim.Settle.SiteMap.CellAt(at.x, at.z) != c) continue;
                return c;
            }
            return -1;
        }

        /// <summary>Fails on any console error since <see cref="OpenSlice"/>.</summary>
        protected void AssertNoErrors(string when) => Assert.IsEmpty(errors, $"{when}: {string.Join(" | ", errors.Take(5))}");
    }

    /// <summary>
    /// Tester run 10: the near plane stayed at 33.9 while a moment flew to 16.5 units, and the box rendered blank with every counter green. This
    /// watches every frame the main camera really renders, whoever moves it: a lattice of points on the box's hull and on what stands on the shelf.
    /// A point on screen must lie between the near and far planes, or the box is sliced. Dispose it to stop.
    /// </summary>
    public sealed class DepthWatch : IDisposable
    {
        public int Frames, Faults, OffScreen;
        public string First, Worst;
        float worstMargin = float.MaxValue;

        public DepthWatch() => UnityEngine.Rendering.RenderPipelineManager.endCameraRendering += Seen;
        public void Dispose() => UnityEngine.Rendering.RenderPipelineManager.endCameraRendering -= Seen;

        public void Reset() { Frames = Faults = OffScreen = 0; First = Worst = null; worstMargin = float.MaxValue; }

        void Seen(UnityEngine.Rendering.ScriptableRenderContext ctx, Camera c)
        {
            if (c != Camera.main) return;
            Frames++;
            string fault = Check(c, out bool anyOnScreen, out float margin, out string where);
            if (!anyOnScreen) OffScreen++;
            if (margin < worstMargin) { worstMargin = margin; Worst = $"{margin:0.00} past the near plane limit at {where} ({Pose(c)})"; }
            if (fault == null) return;
            Faults++;
            First ??= fault;
        }

        static string Pose(Camera c)
        {
            var r = c.GetComponent<BoxCamera>();
            return $"near {c.nearClipPlane:0.0} far {c.farClipPlane:0} pos {c.transform.position} " + (r != null ? $"rig {(r.enabled ? "on" : "off")} zoom {r.zoom:0.00} yaw {r.yaw:0} pitch {r.pitch:0} target {r.target}" : "");
        }

        /// <summary>Null when nothing on screen is cut. <paramref name="margin"/>: the smallest gap to the near plane of anything on screen.</summary>
        public static string Check(Camera c, out bool anyOnScreen, out float margin, out string where)
        {
            anyOnScreen = false; margin = float.MaxValue; where = "";
            var box = UnityEngine.Object.FindAnyObjectByType<BoxView>();
            if (box == null) return null;
            string fault = null;
            float m = float.MaxValue; string w = ""; bool seen = false;
            void Hull(Func<Vector3, Vector3> world, Vector3 lo, Vector3 hi, string name)
            {
                const int N = 6;
                for (int i = 0; i <= N; i++)
                    for (int j = 0; j <= N; j++)
                        for (int k = 0; k <= N; k++)
                        {
                            if (i != 0 && i != N && j != 0 && j != N && k != 0 && k != N) continue; // the hull only
                            var p = world(new Vector3(Mathf.Lerp(lo.x, hi.x, i / (float)N), Mathf.Lerp(lo.y, hi.y, j / (float)N), Mathf.Lerp(lo.z, hi.z, k / (float)N)));
                            var v = c.WorldToViewportPoint(p);
                            if (v.z <= 0f) continue;
                            if (v.x < 0f || v.x > 1f || v.y < 0f || v.y > 1f) continue;
                            seen = true;
                            if (v.z - c.nearClipPlane < m) { m = v.z - c.nearClipPlane; w = name; }
                            if (fault == null && (v.z < c.nearClipPlane || v.z > c.farClipPlane))
                                fault = $"{name} point {p} at depth {v.z:0.0} is outside near {c.nearClipPlane:0.0} far {c.farClipPlane:0} ({Pose(c)})";
                        }
            }
            Hull(box.transform.TransformPoint, new Vector3(-Land.HX - 0.25f, -0.3f, Land.ZMin - 0.25f), new Vector3(Land.HX + 0.25f, Land.GlassTop + 0.05f, Land.ZMax + 0.25f), "the box");
            var shelf = box.transform.Find("Shelf");
            if (shelf != null)
                foreach (Transform t in shelf)
                {
                    if (!t.gameObject.activeInHierarchy) continue;
                    var rs = t.GetComponentsInChildren<Renderer>();
                    if (rs.Length == 0) continue;
                    var b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    Hull(x => x, b.min, b.max, t.name);
                }
            anyOnScreen = seen; margin = m; where = w;
            return fault;
        }
    }

    /// <summary>
    /// The 81-box leak must fail fast. DontSave objects outlive a scene, parentless and sceneless, and keep rendering: the
    /// panes hazed the glass, and the dolls left props with nobody holding them (bodies die with the scene, the shared
    /// prop meshes don't). The rule: at most one <c>Generated</c> root, no parentless DontSave root outside a scene (the
    /// engine's own hidden objects are NotEditable and the test runner's object doesn't count), no prop on a bodiless doll.
    /// </summary>
    public static class LeakCheck
    {
        static IEnumerable<Transform> SceneObjects() => Resources.FindObjectsOfTypeAll<Transform>().Where(t => t != null
#if UNITY_EDITOR
            && !UnityEditor.EditorUtility.IsPersistent(t)
#endif
        );

        public static List<string> Orphans() => SceneObjects()
            .Where(t => t.parent == null && !t.gameObject.scene.IsValid() && t.name != "Code-based tests runner"
                && (t.gameObject.hideFlags & HideFlags.DontSave) == HideFlags.DontSave && (t.gameObject.hideFlags & HideFlags.NotEditable) == 0)
            .Select(t => t.name).ToList();

        public static int GeneratedRoots() => SceneObjects().Count(t => t.name == "Generated");

        /// <summary>Props whose doll lost its body: what the leaked dolls leave standing in the town.</summary>
        public static List<string> BodilessProps() => SceneObjects()
            .Select(t => t.GetComponent<PegDollView>())
            .Where(d => d != null && d.prop != null && (d.body == null || d.body.GetComponent<MeshFilter>().sharedMesh == null))
            .Select(d => d.prop.name).ToList();

        public static void AssertClean()
        {
            Assert.IsEmpty(Orphans(), "leaked parentless DontSave roots");
            Assert.IsEmpty(BodilessProps(), "props with nobody holding them");
            Assert.LessOrEqual(GeneratedRoots(), 1, "more than one Generated root: a box leaked");
        }
    }
}
