using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>Tester 2026-12-07 polish, look first: a living land of seed 7 staged to a town the way the debug panel's "Jump: a town box"
    /// does it, then (a) the workshop yard nearest a fountain or the square furniture (TradeYards), (b) the market plaza's stalls on their
    /// levelled pads, nudged in off the houses (each stall's nudge logged), (c) the bakery with its baker kneading the same day.
    /// Shots: Temp/agent/polish1207/*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("Polish1207Shots")]
    public class Polish1207Shots : PlayTestBase
    {
        const string Dir = "polish1207/";
        static SimCore Sim => GameClock.Instance.Sim;
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [UnityTest, Timeout(900000)]
        public IEnumerator TownBox()
        {
            UseLivingLand(true);
            yield return OpenSlice(seed: 7);
            long day0 = Sim.State.month;
            Debug.Log($"[1207] {CampCheats.StageVillage(8f, true, 4, false)}"); // the debug panel's "Jump: a town box"
            yield return null; yield return null;
            Assert.AreEqual(Era.Town, Sim.State.era, "a town");
            var st = Sim.Settlement;

            // (c) the baker kneading the same day
            var pv = PeopleView.Find();
            var bakery = Box.layout.pieces.FirstOrDefault(p => p.kind == PieceKind.Bakery);
            Assert.IsNotNull(bakery, "a bakery stands");
            Debug.Log($"[1207] bakers: {Sim.State.notables.Count(p => p.alive && p.job == JobType.Baker)}");
            float t0 = Time.realtimeSinceStartup;
            yield return WaitAtMost(() => pv.Activities.Any(a => a.kind == AquariumCiv.Life.ActivityKind.Knead), 40f);
            var knead = pv.Activities.Where(a => a.kind == AquariumCiv.Life.ActivityKind.Knead).ToList();
            Debug.Log($"[1207] kneading after {Time.realtimeSinceStartup - t0:0.0} s: {knead.Count} at {pv.ViewHour:0.00} h, month {day0} → {Sim.State.month}");
            DayLightDriver.DebugPauseClock(true);
            yield return Front(Dir + "c-baker-kneading", bakery.Pos, bakery.yaw, 0.16f, 35f);
            yield return Front(Dir + "c-baker-kneading-close", bakery.Pos, bakery.yaw - 70f, 0.12f, 50f);
            Assert.IsNotEmpty(knead, "a baker kneads the day the box is staged");

            // (b) the plaza stalls: nudge per stall, pads
            var plaza = st.Plaza();
            Assert.IsNotNull(plaza, "a plaza");
            int n = st.PlazaStallCount(plaza);
            var raw = TownStalls.PlazaLocalSpots(plaza.w, plaza.d, n);
            var nudged = st.PlazaStallSpots(plaza, n);
            for (int i = 0; i < n; i++)
                Debug.Log($"[1207] stall {i}: ({raw[i].x:0.000}, {raw[i].z:0.000}) → ({nudged[i].x:0.000}, {nudged[i].z:0.000}), moved {Vector2.Distance(new Vector2(raw[i].x, raw[i].z), new Vector2(nudged[i].x, nudged[i].z)):0.000}");
            foreach (var pad in st.PlazaStallPads(plaza, n)) Debug.Log($"[1207] pad {pad}");
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            var pz = new Vector2(plaza.x, plaza.z);
            yield return Close(Dir + "b-plaza-stalls", pz, 0.2f);
            yield return Front(Dir + "b-plaza-stalls-front", pz, plaza.yaw, 0.2f, 30f);
            yield return Front(Dir + "b-plaza-stalls-close", pz, plaza.yaw, 0.14f, 22f);

            // (a) the workshop yard nearest a fountain or the square furniture
            var fs = new List<(float x, float z)>();
            var fu = new List<(float x, float z, float yaw, float w, float d)>();
            TradeYards.Fountains(st, fs);
            TradeYards.Furniture(st, fu);
            Lot best = null; float bestGap = float.MaxValue; Vector2 near = default;
            foreach (var l in st.Lots)
            {
                if (l.retired || !TradeYards.Yard(l, out float yx, out float yz, out float yw, out float yd)) continue;
                foreach (var (fx, fz) in fs) { float g = TradeYards.GapToFountain(yx, yz, l.yaw, yw, yd, fx, fz); if (g < bestGap) { bestGap = g; best = l; near = new Vector2(fx, fz); } }
                foreach (var t in fu) { float g = SiteMap.RectGap(yx, yz, l.yaw, yw, yd, t.x, t.z, t.yaw, t.w, t.d); if (g < bestGap) { bestGap = g; best = l; near = new Vector2(t.x, t.z); } }
            }
            Assert.IsNotNull(best, $"a workshop yard and furniture ({fs.Count} fountains, {fu.Count} furniture)");
            Debug.Log($"[1207] nearest yard: {best.kind} #{best.id} at ({best.x:0.00}, {best.z:0.00}) {bestGap:0.000} from ({near.x:0.00}, {near.y:0.00}); {fs.Count} fountains, {fu.Count} furniture");
            PeopleView.DebugSetHour(12f);
            yield return new WaitForSecondsRealtime(0.5f);
            var mid = (new Vector2(best.x, best.z) + near) * 0.5f;
            yield return Close(Dir + "a-workshop-yard", mid, 0.22f);
            yield return Front(Dir + "a-workshop-yard-front", mid, best.yaw, 0.22f, 40f);
            DayLightDriver.DebugPauseClock(false);
        }

        IEnumerator Front(string name, Vector2 at, float yaw, float zoom, float pitch)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.y) + 0.1f, at.y));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + yaw + 20f); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            CampFrameView.Auto = true;
        }

        IEnumerator Close(string name, Vector2 at, float zoom)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom);
            rig.minZoom = 0.1f;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.y) + 0.12f, at.y));
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.Apply();
            CampFrameView.Auto = true;
        }
    }
}
