// polish-p9 resume: the tester-fix and ui-polish merges seen in the game, for the owner's look (F:/GameDev-media/tester-fix/index.md).
// Explicit: one shot at a time with Tools/shot.sh TesterFixShots.<Method>. Each stages its box with the debug panel's cheats at a portrait
// phone size (1080x1920) and logs a "[tester-fix]" line with what it checked (wolves in the water, people inside a counter or a well).
using System.Collections;
using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Lighting;
using AquariumCiv.Sim;
using AquariumCiv.View.Moments;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Explicit("shots: polish-p9 tester fix"), Category("TesterFixShots")]
    public class TesterFixShots : PlayTestBase
    {
        static string Out => Media + "tester-fix/";
        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.ActiveSim : null;
        static BoxCamera Rig => Camera.main.GetComponent<BoxCamera>();
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();
        static void Log(string s) => Debug.Log("[tester-fix] " + s);

        /// <summary>A shot's beat: the scene plays this long (real time) before the next picture. Shots only: tests wait for conditions.</summary>
        static IEnumerator Beat(float seconds)
        {
            float until = Time.realtimeSinceStartup + seconds;
            while (Time.realtimeSinceStartup < until) yield return null;
        }

        [TearDown]
        public void Restore()
        {
            var rig = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : null;
            if (rig != null) { rig.minZoom = CameraReach.MinZoom; rig.minYaw = -30f; rig.maxYaw = 55f; }
            CampLife.OnlyCheats = false;
            ShowMeDirector.BubblesOn = true;
        }

        IEnumerator Open(int seed = 4242)
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1080, 1920, seed: seed);
            GameUiPanel.AcceptInputUnfocused(true);
        }

        /// <summary>The game camera on a box-local point (null: where it is), at this yaw, pitch and zoom.</summary>
        static IEnumerator Aim(Vector2? at, float yaw, float pitch, float zoom)
        {
            var rig = Rig; var box = Box;
            rig.CancelFlight();
            rig.minZoom = 0.05f; rig.minYaw = -180f; rig.maxYaw = 180f;
            if (at.HasValue) { var c = at.Value; rig.target = box.Root.TransformPoint(new Vector3(c.x, box.SurfaceHeight(c.x, c.y), c.y)); }
            rig.yaw = yaw; rig.pitch = pitch; rig.zoom = zoom;
            rig.Apply();
            yield return Beat(0.5f);
            rig.Apply();
            yield return null;
        }

        static Vector2? WolvesMiddle(out int n, out int wet)
        {
            var at = new List<Vector3>();
            WolfView.Instance.LocalPositions(at);
            n = at.Count; wet = 0;
            if (n == 0) return null;
            var sum = Vector2.zero;
            foreach (var p in at) { sum += new Vector2(p.x, p.z); if (Box.InPond(new Vector2(p.x, p.z))) wet++; }
            return sum / n;
        }

        /// <summary>(a) the pond camp with the wolves about: none stands in the water (tester fix: 0.08 u off the water).</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator A_PondCampWolves()
        {
            yield return Open();
            Log(CampCheats.StageCamp(10f, 2));
            Log(EcoDebug.Table(0.3f));
            yield return Beat(2f);
            var sim = Sim;
            sim.DebugGrowFarWood(); sim.DebugReadyWolves();
            Log("wolves at den " + sim.DebugPlaceWolves());
            PeopleView.DebugSetHour(17.5f);
            yield return Until(() => { WolvesMiddle(out int k, out _); return k > 0; }, 60f, "wolves drawn");
            int wetFrames = 0, frames = 0;
            for (int i = 0; i < 3; i++)
            {
                for (float t = 0f; t < 4f; t += Time.unscaledDeltaTime)
                {
                    WolvesMiddle(out _, out int w); frames++; if (w > 0) wetFrames++;
                    yield return null;
                }
                var mid = WolvesMiddle(out int n, out int wet);
                Log($"shot {i + 1}: hour {PeopleView.Find().ViewHour:0.0}, wolves {n}, in the water {wet}; frames with a wolf in the water {wetFrames} of {frames}; pond cells {sim.EcoPondCells}; {WolfView.Instance.Status()}");
                if (i == 0) { yield return Aim(null, 28f, 34f, Rig.zoom); yield return Shot(Out + "a_pond_wolves_game"); }
                if (mid.HasValue) { yield return Aim(mid, 28f + i * 40f, 42f, 0.3f); yield return Shot(Out + $"a_pond_wolves_close_{i + 1}"); }
                PeopleView.DebugSetHour(PeopleView.Find().ViewHour + 1.5f);
            }
            Assert.AreEqual(0, wetFrames, "no wolf drawn in the water");
        }

        /// <summary>(b) a town market at 11 h: shoppers at the counter fronts, nobody inside a stall.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator B_MarketAt11()
        {
            yield return Open(7); // seed 7 has room for the plaza beside the market hall (the p9-862 clip's)
            Log(CampCheats.StageVillage(11f, true, 4, false));
            yield return Beat(3f);
            Log(CampCheats.PlazaNow());
            yield return Beat(2f);
            PeopleView.DebugSetHour(11f);
            yield return Beat(2f);
            var plaza = Sim.Settlement.Plaza();
            Assert.IsNotNull(plaza, "a town plaza");
            Log(CampCheats.ShoppersNow());
            var stalls = new List<Vector2>();
            foreach (var pc in Box.layout.pieces) if (pc.kind == PieceKind.Stall) stalls.Add(pc.Pos);
            Log($"plaza at ({plaza.x:0.00},{plaza.z:0.00}), stalls drawn {stalls.Count}");
            int inside = 0, frames = 0;
            var pv = PeopleView.Find();
            for (int i = 0; i < 3; i++)
            {
                for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime)
                {
                    frames++;
                    foreach (var a in pv.Activities)
                        if (pv.TryGetDollFeet(a.who, out var w))
                        {
                            var l = Box.Root.InverseTransformPoint(w);
                            foreach (var s in stalls) if (Vector2.Distance(new Vector2(l.x, l.z), s) < 0.06f) { inside++; break; }
                        }
                    yield return null;
                }
                Log($"shot {i + 1}: hour {pv.ViewHour:0.0}; doll-frames within 0.06 of a counter's middle so far {inside} (frames {frames}); {pv.Camp.Status()}");
                yield return Aim(new Vector2(plaza.x, plaza.z), plaza.yaw + 180f + (i - 1) * 30f, 45f, 0.18f);
                yield return Shot(Out + $"b_market_11h_{i + 1}");
            }
        }

        /// <summary>(c) B40.a the tent peek: the kid at the door, not inside the tent.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator C_TentPeek()
        {
            yield return Open();
            Log(CampCheats.StageCamp(10f, 3));
            yield return Beat(2f);
            Log(CampCheats.TentPeek());
            var pv = PeopleView.Find();
            yield return Until(() => pv.Camp.FocusNow().HasValue, 20f, "the tent peek plays");
            var f = pv.Camp.FocusNow().Value;
            yield return Aim(f, 28f, 40f, 0.14f);
            float[] at = { 0.9f, 1.6f, 2.6f };
            float t0 = 0f;
            for (int i = 0; i < at.Length; i++)
            {
                yield return Beat(at[i] - t0); t0 = at[i];
                if (pv.Camp.FocusNow() is Vector2 g) { yield return Aim(g, 28f, 40f, 0.14f); }
                yield return Shot(Out + $"c_tent_peek_{i + 1}");
            }
            Log(pv.Camp.Status());
        }

        /// <summary>(d) a village well in use: the people beside it, not in it.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator D_WellUse()
        {
            yield return Open();
            Log(CampCheats.StageVillage(10f, false, 4, true));
            yield return Beat(3f);
            Vector2? well = null; float rim = 0.13f;
            foreach (var pc in Box.layout.pieces) if (pc.kind == PieceKind.Well) { well = pc.Pos; rim = pc.era >= Era.Town ? 0.16f : 0.13f; break; }
            Assert.IsTrue(well.HasValue, "a well");
            Log(CampCheats.WellGossip());
            var pv = PeopleView.Find();
            int inside = 0;
            for (int i = 0; i < 3; i++)
            {
                for (float t = 0f; t < 3f; t += Time.unscaledDeltaTime)
                {
                    foreach (var a in pv.Activities)
                        if (pv.TryGetDollFeet(a.who, out var w))
                        {
                            var l = Box.Root.InverseTransformPoint(w);
                            if (Vector2.Distance(new Vector2(l.x, l.z), well.Value) < rim) inside++;
                        }
                    yield return null;
                }
                Log($"shot {i + 1}: doll-frames inside the well's rim so far {inside}; {pv.Camp.Status()}");
                yield return Aim(well, 28f + i * 50f, 42f, 0.14f);
                yield return Shot(Out + $"d_well_{i + 1}");
            }
        }

        /// <summary>(e) the pen choice at night: two labelled answers, the woken grown-ups standing.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator E_PenChoiceAtNight()
        {
            yield return Open();
            GameClock.Instance.config.dilemmas = true; // the choices are on in a build, off in the Editor by default (not saved here)
            Log(CampCheats.StageCamp(10f, 2, false));
            Log(EcoDebug.Table(0.3f));
            yield return Beat(2f);
            Log(CampCheats.GrownDogNow());
            yield return Beat(2f);
            Log(CampCheats.PenWolvesNow());
            yield return Beat(4f);
            Log(CampCheats.PenWolvesStatus());
            PeopleView.DebugSetHour(1.5f);
            // the ask waits for the circling night to have played (the tester's run asked at 1.6 h, three game hours on)
            Dilemma d = null;
            float tries = 0f;
            yield return Until(() =>
            {
                tries += Time.unscaledDeltaTime;
                if (tries < 0.5f) return false;
                tries = 0f;
                d = Sim.DebugRaiseLifeChoice(LifeChoices.Pen);
                return d != null;
            }, 150f, "the pen choice can be asked");
            Log($"ask pen: {d != null} at {PeopleView.Find().ViewHour:0.0} h");
            Assert.IsNotNull(d, "the pen choice is open");
            yield return Beat(4f);
            var pen = Sim.Settlement.DuckPen();
            yield return Aim(pen != null ? new Vector2(pen.x, pen.z) : (Vector2?)null, 28f, 40f, 0.3f);
            yield return Shot(Out + "e_pen_choice_night_1");
            yield return Beat(3f);
            yield return Shot(Out + "e_pen_choice_night_2");
            Log($"choice: {ChoiceSceneView.LastOfferWhy}; hour {PeopleView.Find().ViewHour:0.0}");
        }

        /// <summary>(f) the evening close: its caption up, the feedback button out of sight under it.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator F_EveningCloseCaption()
        {
            yield return Open();
            Log(CampCheats.StageCamp(19.3f, 2, false));
            yield return Beat(2f);
            PeopleView.DebugSetHour(19.3f);
            yield return Beat(1f);
            Log(EveningTalkView.DebugStart());
            float[] at = { 2f, 5f, 9f };
            float t0 = 0f;
            for (int i = 0; i < at.Length; i++)
            {
                yield return Beat(at[i] - t0); t0 = at[i];
                Log($"shot {i + 1}: {EveningTalkView.Status()}; under caption {(FeedbackUI.UnderCaption != null && FeedbackUI.UnderCaption())}");
                yield return Shot(Out + $"f_evening_close_{i + 1}");
            }
        }

        /// <summary>(g) the Kit button's states (one signal: the dot and its pulse, no word).</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator G_KitStates()
        {
            yield return Open();
            PeopleView.DebugSetHour(10f);
            foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f), (0.8f, -0.9f) }) EcoDebug.MistBig(x, z);
            yield return Frames(10);
            int i = 0;
            foreach (var state in new[] { KitStates.ToolsOnly, KitStates.NewTool, KitStates.Seed, KitStates.Waits, KitStates.OneReady, KitStates.Full, KitStates.HandRabbits })
            {
                Log($"{state}: {KitStates.Stage(state)} | bar: {GameHud.Instance.KitWord}");
                yield return new WaitForSecondsRealtime(state == KitStates.Waits ? 1.1f : 0.8f);
                yield return Shot(Out + $"g_kit_{i:00}_{state.Replace(' ', '-').Replace("(", "").Replace(")", "")}");
                i++;
            }
            GameHud.Instance.SetHand(GameHud.KitTool.None);
        }
    }
}
