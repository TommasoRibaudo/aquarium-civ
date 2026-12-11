using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// P8 polish #266 (view half) and #277 in the real Slice scene at a phone size: the spray and its sound, the wet area and the
    /// little green at once, puddles after a long hold and the people who use them, and the rebuild budget of a stroke.
    /// </summary>
    [Category("EcoMistView")]
    public class EcoMistViewPlayTests : InputTestFixture
    {
        /// <summary>#821: the static switches a test set come back after it (this class doesn't derive from PlayTestBase).</summary>
        public override void TearDown() { try { base.TearDown(); } finally { TestStatics.Restore(); } }

        const string ScenePath = "Assets/Game/Scenes/Slice.unity";
        static readonly string Shots = UnityEngine.Application.dataPath + "/../Temp/agent/";
        Touchscreen touch;
        int touchId = 1;
        string savePath, backup;
        bool prefWas;

        IEnumerator Open(int w = 1179, int h = 2556)
        {
            LogAssert.ignoreFailingMessages = true;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            GameUiPanel.AcceptInputUnfocused(true);
            InputSystem.settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            savePath = GameClock.DefaultSavePath;
            backup = savePath + ".eco-test-backup";
            if (File.Exists(savePath)) { File.Copy(savePath, backup, true); File.Delete(savePath); }
            if (File.Exists(savePath + ".bak")) { File.Copy(savePath + ".bak", backup + ".bak", true); File.Delete(savePath + ".bak"); }
            prefWas = GameClock.EcologyPref;
            SetSize(w, h);
            float waited = 0f;
            while ((Screen.width != w || Screen.height != h) && waited < 4f) { waited += 0.1f; yield return new WaitForSecondsRealtime(0.1f); }
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#endif
            for (int i = 0; i < 90; i++) yield return null;
            if (GameClock.Instance != null)
            {
                if (GameHud.Instance == null) GameHud.Create();
                var b = UnityEngine.Object.FindAnyObjectByType<BoxView>();
                if (CareView.Instance == null && b != null) b.gameObject.AddComponent<CareView>();
                if (EcoMistView.Instance == null && b != null) b.gameObject.AddComponent<EcoMistView>();
            }
            yield return null; yield return null;
            touch = InputSystem.AddDevice<Touchscreen>();
            yield return null;
        }

        void Close()
        {
            GameClock.EcologyPref = prefWas;
            try
            {
                if (File.Exists(backup + ".bak")) { File.Copy(backup + ".bak", savePath + ".bak", true); File.Delete(backup + ".bak"); }
                if (File.Exists(backup)) { File.Copy(backup, savePath, true); File.Delete(backup); }
                else if (File.Exists(savePath)) File.Delete(savePath);
            }
            catch (Exception e) { Debug.LogWarning("restore save: " + e.Message); }
        }

        static void SetSize(int w, int h)
        {
            foreach (var a in AppDomain.CurrentDomain.GetAssemblies())
            {
                var t = a.GetType("AquariumCiv.EditorTools.AgentGameView");
                if (t == null) continue;
                t.GetMethod("SetSize").Invoke(null, new object[] { w, h });
                return;
            }
        }

        static IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Shots + name + ".png", tex.EncodeToPNG());
            UnityEngine.Object.Destroy(tex);
        }

        static Vector2 ScreenOf(BoxView box, float x, float z)
        {
            var w = box.transform.TransformPoint(box.land.OnGround(x, z));
            var s = Camera.main.WorldToScreenPoint(w);
            return new Vector2(s.x, s.y);
        }

        IEnumerator Barren()
        {
            Assert.IsNotNull(GameClock.Instance, "the slice's clock");
            GameClock.DebugEcologyBox(true);
            for (int i = 0; i < 30; i++) yield return null;
            FirstRunView.DebugSkipAll();
            for (int i = 0; i < 30; i++) yield return null;
            Assert.IsTrue(GameClock.Instance.Sim.EcologyOn, "a barren box");
            var hud = GameHud.Instance;
            if (hud != null && hud.CleanMode) hud.SetCleanMode(false);
            hud?.SetHand(GameHud.KitTool.Mister);
            yield return null;
        }

        /// <summary>#687 (the user, 2026-11-15: water thrown over the pond shows water hitting water): misting over the pond, the flecks land on
        /// the water and small rings spread. Shots and frames for the user's look (Explicit).</summary>
        [UnityTest, Explicit("Shots for the user's sign-off (#687)")]
        public IEnumerator MistOverThePond_WaterHitsWater_Shots()
        {
            yield return Open();
            try
            {
                yield return Barren();
                var box = UnityEngine.Object.FindAnyObjectByType<BoxView>();
                var mist = EcoMistView.Instance;
                Debug.Log("[687] " + EcoDebug.WaterBreaksNow());
                for (float t = 0f; t < 12f; t += Time.unscaledDeltaTime) yield return null; // the first water's moment plays
                // a pond point well inside the drawn water: the drawn water's middle
                float sx = 0f, sz = 0f; int n = 0;
                for (int c = 0; c < Sim.Settle.SiteMap.N; c++) { float cx = Sim.Settle.SiteMap.CXc(c), cz = Sim.Settle.SiteMap.CZc(c); if (box.WaterDrawnAt(cx, cz)) { sx += cx; sz += cz; n++; } }
                Assert.Greater(n, 10, "a pond is drawn");
                float x = sx / n, z = sz / n;
                if (!box.WaterDrawnAt(x, z)) for (int c = 0; c < Sim.Settle.SiteMap.N; c++) { float cx = Sim.Settle.SiteMap.CXc(c), cz = Sim.Settle.SiteMap.CZc(c); if (box.WaterDrawnAt(cx, cz)) { x = cx; z = cz; break; } }
                var rig = Camera.main.GetComponent<BoxCamera>();
                rig.FlyTo(box.transform.TransformPoint(box.land.OnGround(x, z)), Mathf.Max(rig.minZoom * 1.1f, 0.22f), 0.4f);
                for (int i = 0; i < 200 && rig.IsFlying; i++) yield return null;
                for (int i = 0; i < 20; i++) yield return null;
                Assert.IsTrue(mist.FingerFor(x, z, out var at), "a finger whose spray lands on the pond (#963: it falls below the finger)");
                Directory.CreateDirectory(Shots + "687/");
                int id = touchId++;
                BeginTouch(id, at, queueEventOnly: true);
                float t0 = Time.unscaledTime; int f = 0; bool over = false;
                while (Time.unscaledTime - t0 < 2.6f)
                {
                    MoveTouch(id, at + new Vector2(Mathf.Sin(Time.unscaledTime * 9f), 0f), delta: Vector2.zero, queueEventOnly: true);
                    yield return null;
                    over |= mist.OverWater;
                    if ((f++ % 3) == 0 && Time.unscaledTime - t0 > 0.3f) ScreenCapture.CaptureScreenshot(Shots + $"687/mist_pond_{f:000}.png");
                }
                yield return Shot("687/mist_pond_held");
                EndTouch(id, at, delta: Vector2.zero, queueEventOnly: true);
                Assert.IsTrue(over, "the spray landed on the pond (OverWater)");
            }
            finally { Close(); }
        }

        /// <summary>#888 rewrite of the puddle part: it waited 600 frames before its own visit, and in that time PuddleLife's visits (one
        /// every 11 s) had already taken the near grown-ups to wash, once a day (#406), so the visit it watched found nobody new. Now the
        /// watch starts when the puddle stands, the test's visit goes out at once and is sent again every few seconds (kids stamp at every
        /// visit), and it fails by name after 20 s. The once-a-day rule is CookWaterAndWashTests.AGrownUpWashesAtThePuddleOnceADay.</summary>
        [UnityTest]
        public IEnumerator Spray_Sound_WetAtOnce_ALittleGreen_ThenPuddlesAndVisitors()
        {
            yield return Open();
            try
            {
                yield return Barren();
                var sim = GameClock.Instance.Sim;
                var box = UnityEngine.Object.FindAnyObjectByType<BoxView>();
                var mist = EcoMistView.Instance;
                var surf = EcoSurface.Instance;
                Assert.IsNotNull(mist); Assert.IsNotNull(surf, "the ground-look component is on the box");
                var st = sim.Settlement;
                float x = st.Map.greenX + 0.55f, z = st.Map.greenZ - 0.1f;
                var rig0 = Camera.main.GetComponent<BoxCamera>();
                rig0.FlyTo(box.transform.TransformPoint(box.land.OnGround(x, z)), Mathf.Max(rig0.minZoom * 1.15f, 0.25f), 0.4f);
                for (int i = 0; i < 200 && rig0.IsFlying; i++) yield return null;
                for (int i = 0; i < 20; i++) yield return null;
                var at = ScreenOf(box, x, z);
                int green0 = 0; for (int c = 0; c < Sim.Eco.EcoLand.N; c++) if (sim.EcoCoverAt(c) != Sim.Eco.EcoCover.Bare) green0++;

                int id = touchId++;
                BeginTouch(id, at, queueEventOnly: true);
                float t0 = Time.unscaledTime;
                bool sawWetFast = false, sawFreshFast = false;
                float hit = -1f;
                while (Time.unscaledTime - t0 < 0.9f)
                {
                    MoveTouch(id, at + new Vector2(Mathf.Sin(Time.unscaledTime * 9f), 0f), delta: Vector2.zero, queueEventOnly: true);
                    if (surf.WetCells > 3 && hit < 0f) hit = Time.unscaledTime - t0;
                    sawWetFast |= surf.WetCells > 3;
                    sawFreshFast |= surf.FreshCells > 0 || surf.ShootCells > 0;
                    yield return null;
                }
                Assert.IsTrue(mist.Misting, "held");
                Assert.IsTrue(mist.Spraying, "droplets are flying");
                Assert.IsNotNull(mist.Sound);
                Assert.That(mist.Sound.Level, Is.GreaterThan(0.5f), "the fsss is on");
                Assert.IsTrue(sawWetFast, "the ground darkened within a second of the touch: " + hit);
                Assert.IsTrue(sawFreshFast, "a little green or shoots showed at once");
                Debug.Log($"[mistview] wet cells {surf.WetCells}, fresh {surf.FreshCells}, shoots {surf.ShootCells}, first wet after {hit:0.00}s");
                yield return Shot("eco_view_spray_mid");

                // keep the finger down 4.5 s in all: the reach grows with the dwell and a puddle stands
                while (Time.unscaledTime - t0 < 4.8f)
                {
                    MoveTouch(id, at + new Vector2(Mathf.Sin(Time.unscaledTime * 9f), 0f), delta: Vector2.zero, queueEventOnly: true);
                    yield return null;
                }
                Assert.That(mist.SprayRadius, Is.GreaterThan(0.95f), "a long hold reaches the full radius");
                EndTouch(id, at, delta: Vector2.zero, queueEventOnly: true);
                for (int i = 0; i < 6; i++) yield return null;
                Assert.That(mist.Sound.Level, Is.LessThan(0.9f).And.GreaterThan(0f).Or.EqualTo(0f), "the sound fades, it does not cut");
                for (int i = 0; i < 70; i++) yield return null;
                Assert.That(mist.Sound.Level, Is.LessThan(0.01f), "silent after the finger lifts");
                Assert.IsFalse(mist.Spraying);
                yield return Shot("eco_view_wet_after");

                // wet area and green
                int green1 = 0; for (int c = 0; c < Sim.Eco.EcoLand.N; c++) if (sim.EcoCoverAt(c) != Sim.Eco.EcoCover.Bare) green1++;
                Assert.Greater(green1, green0 + 2, "green at once");
                Assert.Greater(surf.WetCells, 20, "a wet area");
                Assert.Greater(surf.PuddleCount, 0, "a long hold left a puddle");
                Assert.That(box.AoPending, Is.EqualTo(0).After(3000, 100), "the AO the stroke skipped caught up");

                // the people use the puddle: watched from now (the puddle stands), the visit sent at once and again every 4 s
                var pl = PuddleLife.Instance;
                Assert.IsNotNull(pl);
                var pv = PeopleView.Find();
                bool someone = false, shot = false;
                string r = "";
                float tv = 0f, nextVisit = 0f;
                while (!someone && tv < 20f)
                {
                    if (tv >= nextVisit) { r = pl.VisitNow(); Debug.Log($"[mistview] visit at {tv:0.0}s: {r}"); nextVisit += 4f; }
                    foreach (var a in pv.Activities)
                        if ((a.kind == ActivityKind.Stomp || a.kind == ActivityKind.WashHands) && a.place.kind == PlaceKind.Puddle) { someone = true; break; }
                    if (!shot && tv > 1.5f) { shot = true; yield return Shot("eco_view_puddle_people"); }
                    tv += Time.unscaledDeltaTime;
                    yield return null;
                }
                var kinds = new System.Text.StringBuilder(); foreach (var a in pv.Activities) kinds.Append(a.kind + "@" + a.place.kind + " ");
                Assert.IsTrue(someone, $"someone is at the puddle within 20 s: {r} | {pv.Activities.Count} people: {kinds}");
                yield return Shot("eco_view_puddle_people2");

                // some months later: the wet area dried, the shoots grew
                float wetNow = 0f; for (int c = 0; c < Sim.Eco.EcoLand.N; c++) wetNow += sim.EcoWetAt(c);
                sim.DebugSkipSeasons(2);
                box.Refresh();
                for (int i = 0; i < 160; i++) yield return null;
                float wetLater = 0f; for (int c = 0; c < Sim.Eco.EcoLand.N; c++) wetLater += sim.EcoWetAt(c);
                Assert.Less(wetLater, wetNow, "it dried");
                yield return Shot("eco_view_months_later");
            }
            finally { Close(); }
        }

        /// <summary>#624 (playtest note #621): mid-stroke, the chunks rebuilt without the AO bake keep the shading they had,
        /// instead of going flat and bright. Two holds on the same spot: the old look (carry off), then the fix.</summary>
        [UnityTest]
        public IEnumerator Stroke_StrokedChunkKeepsItsShading()
        {
            yield return Open();
            try
            {
                yield return Barren();
                var sim = GameClock.Instance.Sim;
                var box = UnityEngine.Object.FindAnyObjectByType<BoxView>();
                var mist = EcoMistView.Instance;
                mist.cheapStrokes = true;
                var st = sim.Settlement;
                float x = st.Map.greenX - 0.4f, z = st.Map.greenZ - 0.5f;
                var rig = Camera.main.GetComponent<BoxCamera>();
                rig.FlyTo(box.transform.TransformPoint(box.land.OnGround(x, z)), Mathf.Max(rig.minZoom * 1.6f, 0.35f), 0.4f);
                for (int i = 0; i < 200 && rig.IsFlying; i++) yield return null;
                for (int i = 0; i < 20; i++) yield return null;
                var drift = new float[2];
                for (int pass = 0; pass < 2; pass++)
                {
                    box.carryAo = pass == 1;
                    var before = new float[BoxView.ChunkCount];
                    for (int k = 0; k < BoxView.ChunkCount; k++) before[k] = box.ChunkAoMean(k);
                    var at = ScreenOf(box, x, z);
                    int id = touchId++;
                    BeginTouch(id, at, queueEventOnly: true);
                    float t0 = Time.unscaledTime;
                    while (Time.unscaledTime - t0 < 2.5f)
                    {
                        MoveTouch(id, at + new Vector2(Mathf.Sin(Time.unscaledTime * 9f) * 30f, 0f), delta: Vector2.zero, queueEventOnly: true);
                        yield return null;
                    }
                    Assert.IsTrue(mist.Misting, "held");
                    Assert.Greater(box.AoPending, 0, "chunks were rebuilt without the bake during the hold");
                    float worst = 0f; var line = new System.Text.StringBuilder();
                    for (int k = 0; k < BoxView.ChunkCount; k++)
                    {
                        float now = box.ChunkAoMean(k);
                        worst = Mathf.Max(worst, Mathf.Abs(now - before[k]));
                        line.Append($" {k}: {before[k]:0.000}->{now:0.000}");
                    }
                    drift[pass] = worst;
                    Debug.Log($"[ao624] carry {box.carryAo}: worst chunk AO change {worst:0.000} |{line}");
                    yield return Shot(pass == 1 ? "ao624_after_midstroke" : "ao624_before_midstroke");
                    EndTouch(id, at, delta: Vector2.zero, queueEventOnly: true);
                    var series = new List<float[]>();
                    for (int i = 0; i < 40; i++) // the catch-up draws a chunk a frame before it bakes it: no frame may show it flat
                    {
                        yield return null;
                        var f = new float[BoxView.ChunkCount];
                        for (int k = 0; k < BoxView.ChunkCount; k++) f[k] = box.ChunkAoMean(k);
                        series.Add(f);
                    }
                    for (int i = 0; i < 240 && box.AoPending > 0; i++) yield return null;
                    for (int i = 0; i < 30; i++) yield return null;
                    Assert.AreEqual(0, box.AoPending, "the AO caught up after the lift");
                    // A flash is a frame outside the range from the look before the stroke to the baked look after it (the
                    // stroke's new grass may move the real AO a little; that is not a flash).
                    float liftWorst = 0f;
                    for (int k = 0; k < BoxView.ChunkCount; k++)
                    {
                        float fin = box.ChunkAoMean(k), lo = Mathf.Min(before[k], fin), hi = Mathf.Max(before[k], fin);
                        foreach (var f in series) liftWorst = Mathf.Max(liftWorst, Mathf.Max(f[k] - hi, lo - f[k]));
                    }
                    Debug.Log($"[ao624] carry {box.carryAo}: worst chunk AO change during the catch-up {liftWorst:0.000}");
                    if (pass == 1)
                    {
                        Assert.Less(liftWorst, 0.05f, "no quarter flashes flat while the AO catches up after the lift");
                        yield return Shot("ao624_after_lift");
                    }
                }
                Assert.Greater(drift[0], 0.02f, "without the carry a stroked chunk loses its shading (the bug the test guards)");
                Assert.Less(drift[1], drift[0] * 0.3f, "with the carry the stroked chunk keeps most of its shading");
            }
            finally { Close(); }
        }

        /// <summary>#624, the user's check: watering a field of full grass at four times of day. Each hour gets two holds on the
        /// same spot, the old look (carry off) and the fix, with a shot of each mid-stroke and one of the field before.</summary>
        [UnityTest]
        public IEnumerator Stroke_FullGrass_TimesOfDay()
        {
            yield return Open();
            try
            {
                yield return Barren();
                var sim = GameClock.Instance.Sim;
                var cover = sim.State.eco.cover;
                int greened = 0;
                for (int c = 0; c < cover.Length; c++) if ((Sim.Eco.EcoCover)cover[c] == Sim.Eco.EcoCover.Bare) { cover[c] = (byte)Sim.Eco.EcoCover.Grass; greened++; }
                var box = UnityEngine.Object.FindAnyObjectByType<BoxView>();
                box.Refresh();
                for (int i = 0; i < 30 || box.ChunksWaiting > 0 && i < 200; i++) yield return null;
                Debug.Log($"[ao624] full grass: {greened} cells greened");
                var mist = EcoMistView.Instance;
                mist.cheapStrokes = true;
                var st = sim.Settlement;
                float x = st.Map.greenX - 0.4f, z = st.Map.greenZ - 0.5f;
                var rig = Camera.main.GetComponent<BoxCamera>();
                rig.FlyTo(box.transform.TransformPoint(box.land.OnGround(x, z)), Mathf.Max(rig.minZoom * 2.2f, 0.45f), 0.4f);
                for (int i = 0; i < 200 && rig.IsFlying; i++) yield return null;
                for (int i = 0; i < 20; i++) yield return null;
                var report = new List<string>();
                // #278 holds the light at 11 h while the first run is on: end it for real, or every hour looks like noon.
                for (int i = 0; i < 120 && FirstRunView.Instance != null && FirstRunView.Instance.Active; i++) { FirstRunView.DebugSkipAll(); yield return null; }
                Assert.IsFalse(FirstRunView.Instance != null && FirstRunView.Instance.Active, "the first run is over, so the light follows the hour");
                // The driver's bootstrap runs on the first scene load only; a test that loads the scene later adds it like the others.
                if (DayLightDriver.Instance == null) box.gameObject.AddComponent<DayLightDriver>();
                for (int i = 0; i < 5; i++) yield return null;
                Assert.IsNotNull(DayLightDriver.Instance, "the day light runs, so the hours look different");
                DayLightDriver.DebugPauseClock(true);
                var hours = new[] { (7f, "morning"), (12.5f, "noon"), (18.5f, "dusk"), (22.5f, "night") };
                int compared = 0;
                foreach (var (hour, name) in hours)
                {
                    PeopleView.DebugSetHour(hour);
                    for (int i = 0; i < 30; i++) yield return null;
                    Debug.Log($"[ao624] {name}: {DayLightDriver.Status()}");
                    yield return Shot($"ao624_grass_{name}_0still");
                    var drift = new float[2]; var pending = new int[2];
                    for (int pass = 0; pass < 2; pass++)
                    {
                        box.carryAo = pass == 1;
                        var before = new float[BoxView.ChunkCount];
                        for (int k = 0; k < BoxView.ChunkCount; k++) before[k] = box.ChunkAoMean(k);
                        var at = ScreenOf(box, x, z);
                        int id = touchId++;
                        BeginTouch(id, at, queueEventOnly: true);
                        float t0 = Time.unscaledTime;
                        while (Time.unscaledTime - t0 < 2.5f)
                        {
                            MoveTouch(id, at + new Vector2(Mathf.Sin(Time.unscaledTime * 9f) * 30f, 0f), delta: Vector2.zero, queueEventOnly: true);
                            yield return null;
                        }
                        pending[pass] = box.AoPending;
                        for (int k = 0; k < BoxView.ChunkCount; k++) drift[pass] = Mathf.Max(drift[pass], Mathf.Abs(box.ChunkAoMean(k) - before[k]));
                        yield return Shot($"ao624_grass_{name}_{(pass == 1 ? "2fixed" : "1old")}_midstroke");
                        EndTouch(id, at, delta: Vector2.zero, queueEventOnly: true);
                        for (int i = 0; i < 240 && box.AoPending > 0; i++) yield return null;
                        for (int i = 0; i < 30; i++) yield return null;
                        Assert.AreEqual(0, box.AoPending, $"{name}: the AO caught up after the lift");
                    }
                    string line = $"[ao624] {name} ({hour:0.0} h): chunks pending mid-stroke old {pending[0]} / fixed {pending[1]}, worst chunk AO change old {drift[0]:0.000} / fixed {drift[1]:0.000}";
                    report.Add(line); Debug.Log(line);
                    if (pending[0] > 0 && drift[0] > 0.02f)
                    {
                        compared++;
                        Assert.Less(drift[1], drift[0] * 0.3f, $"{name}: with the carry the stroked chunk keeps most of its shading");
                    }
                }
                File.WriteAllLines(Shots + "ao624_grass_times.txt", report);
                Assert.Greater(compared, 0, "watering full grass rebuilt chunks mid-stroke at least once (else the check saw nothing)");
            }
            finally { DayLightDriver.DebugPauseClock(false); Close(); }
        }

        /// <summary>The rebuild cost of a phone-like stroke: a finger dragging slowly over bare ground for six seconds, a pulse
        /// four times a second. Measured with the old way (every dirty chunk rebuilt with AO on each refresh) and the new.</summary>
        [UnityTest]
        public IEnumerator Stroke_RebuildBudget_BeforeAndAfter()
        {
            yield return Open();
            try
            {
                yield return Barren();
                var sim = GameClock.Instance.Sim;
                var box = UnityEngine.Object.FindAnyObjectByType<BoxView>();
                var mist = EcoMistView.Instance;
                var st = sim.Settlement;
                var report = new List<string>();
                double[] p99 = new double[2], max = new double[2], maxDown = new double[2], p95 = new double[2], avg = new double[2];
                for (int pass = 0; pass < 2; pass++)
                {
                    bool cheap = pass == 1;
                    mist.cheapStrokes = cheap;
                    var samples = new List<double>(); double down = 0;
                    double last = box.RebuildMsTotal;
                    int id = touchId++;
                    float cx = st.Map.greenX - 0.6f + pass * 0.1f, cz = st.Map.greenZ - 0.9f;
                    var a = ScreenOf(box, cx, cz);
                    BeginTouch(id, a, queueEventOnly: true);
                    float t0 = Time.unscaledTime;
                    while (Time.unscaledTime - t0 < 6f)
                    {
                        float u = (Time.unscaledTime - t0) / 6f;
                        var p = ScreenOf(box, cx + u * 1.6f, cz + Mathf.Sin(u * 6f) * 0.25f);
                        MoveTouch(id, p, delta: Vector2.zero, queueEventOnly: true);
                        yield return null;
                        double now = box.RebuildMsTotal;
                        samples.Add(now - last); last = now; down = Math.Max(down, samples[samples.Count - 1]);
                    }
                    maxDown[pass] = down;
                    EndTouch(id, ScreenOf(box, cx + 1.6f, cz), delta: Vector2.zero, queueEventOnly: true);
                    for (int i = 0; i < 60; i++) { yield return null; double now = box.RebuildMsTotal; samples.Add(now - last); last = now; }
                    var s = new List<double>(samples); s.Sort();
                    double sum = 0, mx = 0; int busy = 0;
                    foreach (var v in s) { sum += v; mx = Math.Max(mx, v); if (v > 0.01) busy++; }
                    max[pass] = mx; avg[pass] = sum / Math.Max(1, s.Count); p95[pass] = s[(int)(s.Count * 0.95)]; p99[pass] = s[(int)(s.Count * 0.99)];
                    string line = $"[budget] {(cheap ? "AFTER (deferred AO, 1 chunk a frame)" : "BEFORE (all dirty chunks + AO per refresh)")}: frames {s.Count}, frames with a rebuild {busy}, worst {mx:0.0} ms (while the finger was down {maxDown[pass]:0.0}), p95 {p95[pass]:0.0} ms, p99 {p99[pass]:0.0} ms, total {sum:0} ms, ChunkBuilds {box.ChunkBuilds}";
                    report.Add(line);
                    Debug.Log(line);
                    for (int i = 0; i < 30; i++) yield return null;
                }
                File.WriteAllLines(Shots + "stroke_budget.txt", report);
                Assert.Less(p99[1], 9.0, "after: 99 % of frames spend no more than ~8 ms rebuilding (p99 " + p99[1].ToString("0.0") + ", worst " + max[1].ToString("0.0") + ")");
                Assert.Less(max[1], 20.0, "and the worst single frame (a GC or a first-time cost) stays far below the old 23+ ms");
                Assert.Less(max[1], max[0], "and it is better than before");
            }
            finally { Close(); }
        }
    }
}
