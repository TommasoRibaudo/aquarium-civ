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
    }
}
