// P9 sign-off fixes (owner, 2026-12-03) seen in the game: the finished duck pen and fish pond, on the lot the seed gives them, with how
// much the pool's ground falls across it logged (a pond on a slope must still show level water). Output: F:/GameDev-media/signoff-fixes/.
// Explicit: one shot at a time with Tools/shot.sh SignoffFixShots.<Method>.
using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Lighting;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Explicit("shots: p9 sign-off fixes"), Category("SignoffFixShots")]
    public class SignoffFixShots : PlayTestBase
    {
        static string Out => Media + "signoff-fixes/";
        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.ActiveSim : null;
        static BoxCamera Rig => Camera.main.GetComponent<BoxCamera>();
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();
        static void Log(string s) => Debug.Log("[signoff-fixes] " + s);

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
            ShowMeDirector.BubblesOn = true;
        }

        static IEnumerator Aim(Vector2 at, float yaw, float pitch, float zoom)
        {
            var rig = Rig; var box = Box;
            rig.CancelFlight();
            rig.minZoom = 0.05f; rig.minYaw = -180f; rig.maxYaw = 180f;
            rig.target = box.Root.TransformPoint(new Vector3(at.x, box.SurfaceHeight(at.x, at.y), at.y));
            rig.yaw = yaw; rig.pitch = pitch; rig.zoom = zoom;
            rig.Apply();
            yield return Beat(0.5f);
            rig.Apply();
            yield return null;
        }

        /// <summary>The ground's fall across a lot (highest minus lowest surface over a ring of radius r).</summary>
        static float Fall(Vector2 c, float r)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            for (int i = 0; i <= 16; i++)
            {
                var p = i == 16 ? c : c + new Vector2(Mathf.Cos(i * Mathf.PI / 8f), Mathf.Sin(i * Mathf.PI / 8f)) * r;
                float h = Box.SurfaceHeight(p.x, p.y);
                lo = Mathf.Min(lo, h); hi = Mathf.Max(hi, h);
            }
            return hi - lo;
        }

        /// <summary>The duck pen and the fish pond built and finished (no build scene), at noon: the pen's three woven bands and gate
        /// leaf, the pool's level water, earth banks, rim stones and fish; logs the pool lot's slope.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator PenAndPondFinished([Values(4242, 7)] int seed)
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1080, 1920, seed: seed);
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            Log(CampCheats.StageVillage(12f, false, 4));
            yield return Beat(3f);
            var sim = Sim;
            Log(EcoDebug.Table(0.3f) + " | " + EcoDebug.DucksNow() + " | fish " + sim.DebugFishFull());
            Log("pen: " + sim.DebugDuckPenNow());
            Log("pond: " + sim.DebugFishPondNow());
            sim.AckPenBuild(LotKind.DuckPen); sim.AckPenBuild(LotKind.FishPond);
            PeopleView.Find()?.Planner?.Invalidate();
            Box.Refresh();
            PeopleView.DebugSetHour(12f);
            yield return Beat(3f);
            var pen = sim.Settlement.DuckPen(); var pond = sim.Settlement.FishPondLot();
            if (pen != null)
            {
                var c = new Vector2(pen.x, pen.z);
                Log($"seed {seed} pen at ({pen.x:0.00},{pen.z:0.00}) yaw {pen.yaw:0} fall {Fall(c, 0.15f):0.000}");
                yield return Aim(c, pen.yaw + 180f + 20f, 38f, 0.16f);
                yield return Shot(Out + $"pen_finished_s{seed}");
            }
            if (pond != null)
            {
                var c = new Vector2(pond.x, pond.z);
                Log($"seed {seed} pond at ({pond.x:0.00},{pond.z:0.00}) yaw {pond.yaw:0} fall {Fall(c, 0.14f):0.000}");
                yield return Aim(c, pond.yaw + 180f + 20f, 40f, 0.14f);
                yield return Shot(Out + $"pond_finished_s{seed}");
                yield return Aim(c, pond.yaw + 90f, 18f, 0.16f);
                yield return Shot(Out + $"pond_side_s{seed}");
            }
            Assert.IsNotNull(pen, "a duck pen lot");
            Assert.IsNotNull(pond, "a fish pond lot");
        }
        /// <summary>#446 sign-off: "Eyes now" at night by the camp fire, the game camera close on the watching wolf: two small dim glints.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator WolfEyesAtNight()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1080, 1920, seed: 4242);
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            var sim = Sim;
            PeopleView.DebugSetHour(10f);
            EcoDebug.Table(0.3f);
            sim.DebugGrowFarWood();
            yield return Beat(0.5f);
            sim.DebugJarsReady();
            Log("wolves at den " + sim.DebugPlaceWolves());
            yield return WaitAtMost(() => !LifeArrivalView.Instance.Playing(AquariumCiv.Sim.Eco.LifeSpecies.Wolves), 30f);
            yield return Until(() => WolfView.Instance != null && WolfView.Instance.Shown >= 2, 10f, "wolves drawn");
            var nv = WolfNightView.Instance; var wv = WolfView.Instance;
            Log("eyes: " + nv.DebugEyesNow());
            Log(DayLightDriver.DebugPauseClock(true));
            var at = new System.Collections.Generic.List<Vector3>();
            yield return Until(() => wv.WatchersNow(at) > 0, 10f, "a wolf watches at the firelight's edge: " + wv.Status());
            yield return Until(() => wv.EyeFrames > 10, 3f, "the eye dots glow: " + wv.Status());
            var w = new Vector2(at[0].x, at[0].z);
            Log($"watcher at ({w.x:0.00},{w.y:0.00}); radius {WolfView.EyeGlowRadius}, glow {WolfView.EyeGlow}; hour {PeopleView.Find().ViewHour:0.0}");
            for (int i = 0; i < 4; i++)
            {
                yield return Aim(w, i * 90f, 26f, 0.12f);
                yield return Shot(Out + $"wolf_eyes_close_yaw{i * 90}");
            }
            yield return Aim(w, 28f, 36f, 0.4f);
            yield return Shot(Out + "wolf_eyes_wide");
            DayLightDriver.DebugPauseClock(false);
        }
    }
}
