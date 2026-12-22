using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#1057 the growing centre in the game: a box grown to a village and to a town under the new rules (the green grown with
    /// the people, the hall and its stalls on the green's edge, the church on its rim, the cobbles creeping in), shot framed, from straight
    /// above the green, from four sides and close on the church and the market. Shots: Temp/agent/centre-*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("CentreShots")]
    public class CentreShots : PlayTestBase
    {
        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); }

        static SimCore Sim => GameClock.Instance.Sim;
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [UnityTest, Timeout(900000)]
        public IEnumerator Town7() { yield return Stage(BoxStage.Town, 7, "town7"); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Town11() { yield return Stage(BoxStage.Town, 11, "town11"); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Village7() { yield return Stage(BoxStage.Village, 7, "village7"); }

        IEnumerator Stage(BoxStage stage, int seed, string name)
        {
            Assert.IsTrue(Placer.GrowingCentre, "the growing centre is on");
            yield return OpenBox(stage, seed);
            DayLightDriver.DebugPauseClock(true);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            var st = Sim.Settlement;
            var ch = st.Church(); var hall = st.Lots.FirstOrDefault(l => !l.retired && l.kind == LotKind.Market); var plaza = st.Plaza();
            var g = GrowingGreen.Of(st);
            Debug.Log($"[1057] {name}: year {Sim.State.Year:0.0} {Sim.State.era} pop {Sim.State.population}; green ({st.GreenX:0.00},{st.GreenZ:0.00}) reach {g.reach:0.00} "
                + $"cells {g.cells} paved {g.pavedCells}; church {(ch == null ? "none" : $"({ch.x:0.00},{ch.z:0.00})")} ground {Sim.State.settle.churchGround}; "
                + $"hall {(hall == null ? "none" : $"({hall.x:0.00},{hall.z:0.00})")} kept {Sim.State.settle.mgKept}; plaza {(plaza == null ? "none" : $"({plaza.x:0.00},{plaza.z:0.00})")}");

            CampFrameView.Auto = true;
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot($"centre-{name}-framed");
            yield return Look($"centre-{name}-above", st.GreenX, st.GreenZ, 0.55f, 0f, 84f);
            foreach (var (yaw, side) in new[] { (28f, "front"), (118f, "right"), (208f, "back"), (298f, "left") })
                yield return Look($"centre-{name}-{side}", st.GreenX, st.GreenZ, 0.5f, yaw, 32f);
            if (ch != null)
            {
                float yaw = Mathf.Atan2(st.GreenX - ch.x, st.GreenZ - ch.z) * Mathf.Rad2Deg + 180f; // from the green, looking at the church's front
                yield return Look($"centre-{name}-church", (ch.x + st.GreenX) * 0.5f, (ch.z + st.GreenZ) * 0.5f, 0.32f, yaw, 26f);
            }
            if (hall != null)
            {
                float yaw = Mathf.Atan2(st.GreenX - hall.x, st.GreenZ - hall.z) * Mathf.Rad2Deg + 180f;
                yield return Look($"centre-{name}-market", (hall.x + st.GreenX) * 0.5f, (hall.z + st.GreenZ) * 0.5f, 0.32f, yaw, 26f);
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Roads9() { yield return Roads(9); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Roads1() { yield return Roads(1); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Roads14() { yield return Roads(14); }

        /// <summary>A town grown the way RoadEndsTests grows it, ten years on.</summary>
        static IEnumerator GrowTown()
        {
            SimLayoutSource.GrowFedTown(GameClock.Instance.ActiveSim);
            SimLayoutSource.DebugSkipYears(0.1f);
            for (int i = 0; i < 6; i++) yield return null;
        }

        /// <summary>#1080 before and after: the way that stopped furthest short of the square's paving, close up, and the town from above.</summary>
        IEnumerator Roads(int seed)
        {
            yield return OpenBox("roads-town", seed, () => GrowTown(), livingLand: true);
            DayLightDriver.DebugPauseClock(true);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            var st = Sim.Settlement; var L = Box.layout;
            float worst = 0f; var at = new Vector2(st.GreenX, st.GreenZ); int n = 0;
            foreach (var c in st.Paths())
                foreach (bool start in new[] { true, false })
                {
                    if (c.Count < 2 || !RoadEnds.AtSquare(st.Map, c.cells[start ? 0 : c.cells.Count - 1])) continue;
                    int e = start ? 0 : c.Count - 1; var p = new Vector2(c.x[e], c.z[e]); float gap = RoadEnds.Edge(L.pavings, p);
                    if (gap > 0.03f) n++;
                    if (gap > worst) { worst = gap; at = p; }
                }
            Debug.Log($"[1080] seed {seed}: year {Sim.State.Year:0}, {Sim.State.population} people, {n} ways short of the paving, the furthest {worst:0.00} at ({at.x:0.00}, {at.y:0.00})");
            try
            {
                foreach (bool on in new[] { false, true })
                {
                    RoadEnds.On = PavedRoads.MinEnds = on; Box.Refresh();
                    yield return new WaitForSecondsRealtime(0.8f);
                    string tag = $"roads-{seed}-{(on ? "after" : "before")}";
                    yield return Look(tag + "-above", st.GreenX, st.GreenZ, 0.55f, 0f, 84f);
                    yield return Look(tag + "-close", at.x, at.y, 0.25f, 28f, 50f);
                }
            }
            finally { RoadEnds.On = PavedRoads.MinEnds = true; }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Ways2() { yield return Ways(2); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Ways7() { yield return Ways(7); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Ways11() { yield return Ways(11); }

        /// <summary>#1081: the town where the tester found a slab that touched nothing.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator LoneSlab11()
        {
            yield return OpenBox(BoxStage.Town, 11, livingLand: true);
            DayLightDriver.DebugPauseClock(true); PeopleView.DebugSetHour(11f);
            yield return Frames(30);
            foreach (var p in Box.layout.paths) if (p.paved) Debug.Log($"[1081] lone? {p.points[0]} to {p.points[p.points.Length - 1]}, {p.points.Length} points");
            var st = Sim.Settlement;
            yield return Look("lone-11-above", st.GreenX, st.GreenZ, 0.7f, 0f, 84f);
        }

        /// <summary>#1081: which grown towns the paving options change most (logs only).</summary>
        [Test]
        public void WaysCount()
        {
            for (int seed = 1; seed <= 24; seed++)
            {
                var cfg = new SimConfig { ecology = true, settle = true, moments = true }; var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                SimLayoutSource.GrowFedTown(sim);
                string s = $"[1081] count seed {seed}, {sim.State.population} people:";
                foreach (PavedRoads.WayPaving w in System.Enum.GetValues(typeof(PavedRoads.WayPaving)))
                {
                    PavedRoads.Ways = w; var L = new BoxLayout(); SimLayout.Fill(L, sim, null); float len = 0f; int n = 0, ends = 0;
                    foreach (var p in L.paths)
                    {
                        if (!p.paved) continue; n++;
                        for (int i = 0; i + 1 < p.points.Length; i++) len += (p.points[i + 1] - p.points[i]).magnitude;
                        foreach (var q in L.paths) if (!q.paved) foreach (var e in new[] { p.points[0], p.points[p.points.Length - 1] }) if (q.points[0] == e || q.points[q.points.Length - 1] == e) ends++;
                    }
                    s += $" {w} {n} runs {len:0.0} u {ends} turn to earth;";
                }
                PavedRoads.Ways = PavedRoads.WayPaving.Whole;
                PavedRoads.MainStreet = false;
                try { var B = new BoxLayout(); SimLayout.Fill(B, sim, null); s += $" no main street rule: {B.paths.Count(p => p.paved)} runs"; }
                finally { PavedRoads.MainStreet = true; }
                Debug.Log(s);
            }
        }

        /// <summary>#1081 for the owner's pick: the same town with its roads paved by wear, whole or not at all, and with the short gaps paved.</summary>
        IEnumerator Ways(int seed)
        {
            yield return OpenBox("roads-town", seed, () => GrowTown(), livingLand: true);
            DayLightDriver.DebugPauseClock(true);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            var st = Sim.Settlement;
            try
            {
                foreach (PavedRoads.WayPaving w in System.Enum.GetValues(typeof(PavedRoads.WayPaving)))
                {
                    PavedRoads.Ways = w; Box.Refresh();
                    yield return new WaitForSecondsRealtime(0.8f);
                    float len = 0f; int n = 0;
                    foreach (var p in Box.layout.paths) if (p.paved) { n++; for (int i = 0; i + 1 < p.points.Length; i++) len += (p.points[i + 1] - p.points[i]).magnitude; }
                    Debug.Log($"[1081] seed {seed} {w}: {n} paved runs, {len:0.0} u paved");
                    yield return Look($"ways-{seed}-{w}-above", st.GreenX, st.GreenZ, 0.5f, 0f, 84f);
                    yield return Look($"ways-{seed}-{w}-side", st.GreenX, st.GreenZ, 0.42f, 28f, 42f);
                }
            }
            finally { PavedRoads.Ways = PavedRoads.WayPaving.Whole; }
        }

        /// <summary>#1094: up to five of a town's broken road ends, in every look.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Ends11() { yield return Ends(11); }

        [UnityTest, Timeout(300000)]
        public IEnumerator Ends7() { yield return Ends(7); }

        [UnityTest, Timeout(300000)]
        public IEnumerator Ends2() { yield return Ends(2); }

        IEnumerator Ends(int seed)
        {
            yield return OpenBox("roads-town", seed, () => GrowTown(), livingLand: true);
            DayLightDriver.DebugPauseClock(true);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            var ends = new System.Collections.Generic.List<(Vector2 at, float yaw)>();
            void Add(PavedRoads.Ribbon r, float end, float before)
            {
                Vector2 a = r.At(end, 0f), d = a - r.At(before, 0f);
                ends.Add((a, Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + 90f)); // across the road, so its end lies sideways in the picture
            }
            foreach (var r in Box.PavedRibbons)
            {
                if (r.breakStart > 0) Add(r, 0f, 0.05f);
                if (r.breakEnd > 0) Add(r, r.Length, r.Length - 0.05f);
            }
            Debug.Log($"[1094] seed {seed}: {Box.PavedRibbons.Count} roads, {ends.Count} broken ends");
            Assert.Greater(ends.Count, 0, "a town with a road that ends on earth");
            var keep = PavedRoads.End;
            try
            {
                foreach (PavedRoads.EndLook look in System.Enum.GetValues(typeof(PavedRoads.EndLook)))
                {
                    PavedRoads.End = look; Box.Refresh();
                    yield return new WaitForSecondsRealtime(0.8f);
                    for (int i = 0; i < Mathf.Min(5, ends.Count); i++) yield return Look($"ends-{seed}-{i}-{look}", ends[i].at.x, ends[i].at.y, 0.13f, ends[i].yaw, 62f);
                }
            }
            finally { PavedRoads.End = keep; }
        }

        /// <summary>The camera on (x, z) of the box, from any side and as high as asked (the player's limits lifted for the shot).</summary>
        IEnumerator Look(string name, float x, float z, float zoom, float yaw, float pitch)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f;
            rig.target = box.transform.TransformPoint(new Vector3(x, box.land.Height(x, z) + 0.05f, z));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + yaw); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.6f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            CampFrameView.Auto = true;
        }
    }
}
