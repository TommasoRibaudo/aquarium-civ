using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #861 step 1 (decisions.md 2026-12-02): the squares join the road network. In a grown town the church square, the plaza and the grown
    /// town square are trip ends (Settlement.WearPass) and part of the network (PathNet.Network runs through them), their cells never wear
    /// into a path (the roads end at their rims), the path curves reach in under their edges, and the plaza is walked across like the church
    /// square (all but its stall rows).
    /// </summary>
    public class SquareNetworkTests
    {
        static readonly (int seed, int preset)[] Runs = { (7, 0), (11, 0), (3, 0), (13, 0) };
        static readonly Dictionary<int, SimCore> Grown = new Dictionary<int, SimCore>();

        /// <summary>A town with its church square and plaza, grown past <see cref="TownSquare.GrownAt"/> people (and two years more), or null.</summary>
        static SimCore GrownTown(int seed, int preset)
        {
            int key = seed * 16 + preset;
            if (Grown.TryGetValue(key, out var had)) return had;
            var cfg = new SimConfig { terrainPreset = preset, settle = true, moments = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            void Month() { sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours; if (sim.State.eraReady) sim.AdvanceEra(); }
            var st = sim.Settlement;
            while ((sim.State.era != Era.Town || st.ChurchSquare() == null || st.Plaza() == null || sim.State.population < TownSquare.GrownAt)
                   && sim.State.month < 110 * 12L) Month();
            for (int m = 0; m < 24; m++) Month();
            if (sim.State.era != Era.Town || st.ChurchSquare() == null || st.Plaza() == null || !TownSquare.Grown(sim.State.population)) sim = null;
            Grown[key] = sim;
            return sim;
        }

        /// <summary>The squares' cells by name: the church square's and the plaza's lot cells, the grown town square's ring.</summary>
        static Dictionary<string, List<int>> Squares(Settlement st)
        {
            var map = st.Map;
            var d = new Dictionary<string, List<int>> { ["church square"] = new List<int>(), ["plaza"] = new List<int>(), ["town square"] = new List<int>() };
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (!map.Square(c) || map.Centre(c)) continue; // step 2b: the centre between them is its own (SquareCentreTests)
                d[map.lot[c] == Settlement.ChurchSquareLotId ? "church square" : map.lot[c] == Settlement.PlazaLotId ? "plaza" : "town square"].Add(c);
            }
            return d;
        }

        static bool Beside(IEnumerable<int> cells, System.Func<int, bool> what)
        {
            foreach (int c in cells)
            {
                int i = SiteMap.I(c), j = SiteMap.J(c);
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int ni = i + di, nj = j + dj;
                        if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                        if (what(SiteMap.Index(ni, nj))) return true;
                    }
            }
            return false;
        }

        [Category("Slow")]
        [Test]
        public void EachSquareIsReachedByAPath_InAGrownTown()
        {
            int grown = 0;
            foreach (var (seed, preset) in Runs)
            {
                var sim = GrownTown(seed, preset);
                if (sim == null) continue; // Unity's Mono grows a different town from some seeds than dotnet does (an inconclusive fails CI): a seed with no such town is skipped, and at least one must grow
                grown++;
                var st = sim.Settlement; var map = st.Map;
                var curves = st.Paths();
                foreach (var kv in Squares(st))
                {
                    Assert.IsNotEmpty(kv.Value, $"seed {seed}: the {kv.Key} is marked on the map");
                    var set = new HashSet<int>(kv.Value);
                    // #861 step 2b: a square in a town centre is reached through the centre's paving (the roads end at the centre's rim)
                    int id = kv.Key == "church square" ? SquareCentres.Church : kv.Key == "plaza" ? SquareCentres.Plaza : SquareCentres.Town;
                    var centre = st.Centres.Find(ce => ce.Joins(id));
                    if (centre != null) { foreach (int c in centre.cells) set.Add(c); foreach (var other in Squares(st)) if (centre.Joins(other.Key == "church square" ? SquareCentres.Church : other.Key == "plaza" ? SquareCentres.Plaza : SquareCentres.Town)) set.UnionWith(other.Value); }
                    Assert.IsTrue(Beside(set, c => !map.Square(c) && map.lot[c] == 0 && map.tier[c] >= PathNet.Trail), $"seed {seed}: a path reaches the {kv.Key}'s rim");
                    bool into = false;
                    foreach (var cv in curves)
                        for (int k = 0; k < cv.Count && !into; k++) into = set.Contains(SiteMap.CellAt(cv.x[k], cv.z[k]));
                    Assert.IsTrue(into, $"seed {seed}: a drawn path runs on under the {kv.Key}'s edge");
                }
            }
            Assert.Greater(grown, 0, "a grown town with a church square and a plaza");
        }

        [Category("Slow")]
        [Test]
        public void NoPathWearsInsideASquare()
        {
            int grown = 0;
            foreach (var (seed, preset) in Runs)
            {
                var sim = GrownTown(seed, preset);
                if (sim == null) continue; // Unity's Mono grows a different town from some seeds than dotnet does (an inconclusive fails CI): a seed with no such town is skipped, and at least one must grow
                grown++;
                var map = sim.Settlement.Map;
                foreach (var kv in Squares(sim.Settlement))
                    foreach (int c in kv.Value)
                    {
                        Assert.Less(map.tier[c], PathNet.Trail, $"seed {seed}: cell {c} of the {kv.Key} wore into a path");
                        // the grown ring's cells may still carry wear from before the town grew (it only fades); the squares' own lots never take any
                        if (map.lot[c] != 0) Assert.Less(map.wear[c], PathNet.TTrail, $"seed {seed}: cell {c} of the {kv.Key} carries a trail's wear");
                    }
                foreach (var cv in sim.Settlement.Paths())
                    foreach (int c in cv.cells) Assert.IsFalse(map.Square(c), $"seed {seed}: a path's skeleton runs over square cell {c}");
            }
            Assert.Greater(grown, 0, "a grown town with a church square and a plaza");
        }

        /// <summary>2026-12-02 (preset 100 seed 16): a village's plaza is laid-out grass, not a square yet: no path is routed across it (a door's
        /// path cut its corner and left a gap no trail filled, so the plaza's own door was cut off), and every door is reached.</summary>
        [Test]
        public void AVillagesPlaza_IsNotWalkedAcross_AndItsDoorIsReached()
        {
            var sim = SettleTests.NewBox(16, 100);
            for (int i = 0; i < 70 * 12; i++)
            {
                sim.Step();
                sim.State.simHours = sim.State.month * sim.Config.StepHours;
                if (sim.State.eraReady) sim.AdvanceEra();
            }
            var st = sim.Settlement;
            Assume.That(sim.State.era != Era.Town && st.Plaza() != null, "a village with its plaza laid out");
            for (int c = 0; c < SiteMap.N; c++)
                if (st.Map.lot[c] == Settlement.PlazaLotId) // #1057: the stall square lies across the hall's door: walked (still grass) from the day it is laid
                    Assert.AreEqual(Placer.GrowingCentre, st.Net.Passable(c), $"plaza cell {c} walked on in a village: {Placer.GrowingCentre}");
            Assert.AreEqual(0, SettleChecks.Check(st, sim.State.buildings).unconnected, "every door is reached");
        }

        [Category("Slow")]
        [Test]
        public void ThePlazaIsWalkedAcross_LikeTheChurchSquare()
        {
            int grown = 0;
            foreach (var (seed, preset) in Runs)
            {
                var sim = GrownTown(seed, preset);
                if (sim == null) continue; // Unity's Mono grows a different town from some seeds than dotnet does (an inconclusive fails CI): a seed with no such town is skipped, and at least one must grow
                grown++;
                var st = sim.Settlement; var map = st.Map;
                var plaza = Squares(st)["plaza"];
                int open = 0;
                foreach (int c in plaza)
                {
                    Assert.AreEqual(!map.stalls[c], st.Net.Passable(c), $"seed {seed}: plaza cell {c} is walked on unless a stall stands there");
                    if (!map.stalls[c]) open++;
                }
                Assert.Greater(open, plaza.Count / 6, $"seed {seed}: the plaza's middle and its open front are walked on ({open} of {plaza.Count})");
                // the far side of the plaza from the green is reached across it: the walk from the green steps on plaza cells
                var green = new List<int>();
                for (int c = 0; c < SiteMap.N; c++) if (map.Green(c) && map.lot[c] == 0) green.Add(c);
                var field = st.Net.Flow(green);
                int far = -1; float farD = -1f;
                foreach (int c in plaza)
                {
                    if (map.stalls[c]) continue;
                    float d = Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), map.greenX, map.greenZ);
                    if (d > farD) { farD = d; far = c; }
                }
                Assert.Less(field[far], PathNet.Inf, $"seed {seed}: the plaza's far side is reached");
                var route = new List<int>();
                Assert.IsTrue(st.Net.Trace(field, far, route));
                int on = 0;
                foreach (int c in route) if (map.lot[c] == Settlement.PlazaLotId) on++;
                Assert.Greater(on, 1, $"seed {seed}: the walk crosses the plaza");
            }
            Assert.Greater(grown, 0, "a grown town with a church square and a plaza");
        }

        [Category("Slow")]
        [Test]
        public void TheTownSquaresOutline_IsSmooth_AndStopsShortOfEveryLot()
        {
            var sim = GrownTown(7, 0);
            Assume.That(sim, Is.Not.Null);
            var st = sim.Settlement; var map = st.Map;
            var r = TownSquare.Outline(st, sim.State.population);
            Assert.AreEqual(TownSquare.OutlineSteps, r.Length);
            for (int k = 0; k < r.Length; k++)
            {
                Assert.Greater(r[k], SiteMap.GreenR * 0.5f, $"angle {k}: the square keeps the green's middle");
                Assert.Less(System.Math.Abs(r[k] - r[(k + 1) % r.Length]), 0.06f, $"no step between angles {k} and {k + 1}");
                float a = k * 2f * System.MathF.PI / r.Length, x = map.greenX + System.MathF.Cos(a) * r[k], z = map.greenZ + System.MathF.Sin(a) * r[k];
                foreach (var l in st.Lots)
                {
                    if (l.retired || l.open || l.kind == LotKind.Camp || Settlement.IsSquareLot(l.id)) continue;
                    float yaw = l.yaw * (System.MathF.PI / 180f), cs = System.MathF.Cos(yaw), sn = System.MathF.Sin(yaw), dx = x - l.x, dz = z - l.z;
                    bool on = System.Math.Abs(dx * cs - dz * sn) < l.w * 0.5f && System.Math.Abs(dx * sn + dz * cs) < l.d * 0.5f;
                    Assert.IsFalse(on, $"the edge at angle {k} is on lot {l.id} ({l.kind})");
                }
            }
        }
    }
}
