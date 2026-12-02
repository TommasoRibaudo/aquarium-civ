using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using Terrain = AquariumCiv.Sim.Settle.Terrain; // not UnityEngine.Terrain

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #861 step 2a (decisions.md 2026-12-02: nearby squares joined by paved lanes into one centre). In a town, two squares (the town square's
    /// outline, the plaza, the church square) whose facing edges lie within <see cref="SquareLanes.Near"/> get a short paved lane between
    /// them, over free ground only (never across a lot or water), derived from the lots each load (the same lots give the same lanes). The
    /// lanes are part of the square network: walked across, never worn, and no lot is ever laid on them as the town grows.
    /// </summary>
    public class SquareLaneTests
    {
        static readonly Dictionary<int, SimCore> Grown = new Dictionary<int, SimCore>();

        static void Month(SimCore sim)
        {
            sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        /// <summary>A town with its church square and plaza, grown past <see cref="TownSquare.GrownAt"/> people and two years more (as the
        /// step-1 renders' probe), or null.</summary>
        static SimCore GrownTown(int seed)
        {
            if (Grown.TryGetValue(seed, out var had)) return had;
            var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            var st = sim.Settlement;
            while ((sim.State.era != Era.Town || st.ChurchSquare() == null || st.Plaza() == null || sim.State.population < TownSquare.GrownAt)
                   && sim.State.month < 110 * 12L) Month(sim);
            for (int m = 0; m < 24; m++) Month(sim);
            if (sim.State.era != Era.Town || st.ChurchSquare() == null || st.Plaza() == null) sim = null;
            Grown[seed] = sim;
            return sim;
        }

        static string Name(int id) => id == SquareLanes.Town ? "town square" : id == SquareLanes.Church ? "church square" : "plaza";

        [Category("Slow")]
        [Test]
        public void LanesJoinOnlySquaresWithinTheThreshold()
        {
            int lanes = 0;
            foreach (int seed in new[] { 7, 11, 17 })
            {
                var sim = GrownTown(seed);
                Assume.That(sim, Is.Not.Null, $"seed {seed}: a town with a church square and a plaza");
                var st = sim.Settlement;
                var gaps = SquareLanes.Gaps(st, sim.State.era, sim.State.population);
                Assert.AreEqual(3, gaps.Count, $"seed {seed}: three squares, three pairs");
                foreach (var (a, b, gap) in gaps)
                {
                    bool joined = st.Lanes.Exists(l => l.a == a && l.b == b);
                    if (gap > SquareLanes.Near) Assert.IsFalse(joined, $"seed {seed}: the {Name(a)} and the {Name(b)} are {gap:0.00} apart: no lane");
                    if (joined)
                    {
                        Assert.LessOrEqual(gap, SquareLanes.Near, $"seed {seed}: a lane joins only near squares");
                        lanes++;
                    }
                }
                foreach (var l in st.Lanes)
                {
                    Assert.That(l.x.Length, Is.InRange(2, 3), $"seed {seed}: a lane is straight or has one bend");
                    Assert.That(l.width, Is.InRange(SquareLanes.MinWidth, SquareLanes.Width));
                }
                if (seed == 7 || seed == 11) Assert.GreaterOrEqual(st.Lanes.Count, 2, $"seed {seed}: the church square, the plaza and the town square that nearly touch are joined");
                if (seed == 17) Assert.IsEmpty(st.Lanes, "seed 17: the church square stands far from the others (and the plaza touches the town square): no lane");
            }
            Assert.Greater(lanes, 0);
        }

        [Category("Slow")]
        [Test]
        public void ALaneNeverCrossesALotOrWater()
        {
            foreach (int seed in new[] { 7, 11, 3, 13, 15 })
            {
                var sim = GrownTown(seed);
                if (sim == null) continue;
                var st = sim.Settlement; var map = st.Map;
                var under = SquareLanes.UnderASquare(st, sim.State.era, sim.State.population);
                foreach (var ln in st.Lanes)
                    for (int k = 0; k < ln.Segments; k++)
                    {
                        float ax = ln.x[k], az = ln.z[k], bx = ln.x[k + 1], bz = ln.z[k + 1], len = System.MathF.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
                        float ux = (bx - ax) / len, uz = (bz - az) / len;
                        for (float t = 0f; t <= len; t += 0.01f)
                            for (float o = -ln.width * 0.5f; o <= ln.width * 0.5f + 1e-4f; o += ln.width * 0.25f)
                            {
                                float x = ax + ux * t - uz * o, z = az + uz * t + ux * o;
                                if (under(x, z)) continue; // its ends lie under the squares
                                int c = SiteMap.CellAt(x, z);
                                Assert.GreaterOrEqual(c, 0);
                                Assert.IsFalse(map.Water(c) || map.pond[c], $"seed {seed}: the {Name(ln.a)}–{Name(ln.b)} lane runs over water at ({x:0.00}, {z:0.00})");
                                foreach (var l in st.Lots)
                                {
                                    if (l.retired || Settlement.IsSquareLot(l.id) || l.kind == LotKind.Camp) continue;
                                    float yaw = l.yaw * (System.MathF.PI / 180f), cs = System.MathF.Cos(yaw), sn = System.MathF.Sin(yaw), dx = x - l.x, dz = z - l.z;
                                    bool on = System.MathF.Abs(dx * cs - dz * sn) < l.w * 0.5f && System.MathF.Abs(dx * sn + dz * cs) < l.d * 0.5f;
                                    Assert.IsFalse(on, $"seed {seed}: the {Name(ln.a)}–{Name(ln.b)} lane runs over lot {l.id} ({l.kind})");
                                }
                            }
                    }
                foreach (var ln in st.Lanes)
                    foreach (int c in ln.cells)
                    {
                        Assert.AreEqual(0, map.lot[c], $"seed {seed}: lane cell {c} is open ground");
                        Assert.IsFalse(map.YardAt(c) || map.CommonsAt(c), $"seed {seed}: lane cell {c} is no yard or commons");
                        Assert.Less(map.tier[c], PathNet.Trail, $"seed {seed}: lane cell {c} never wears into a path");
                    }
            }
        }

        [Category("Slow")]
        [Test]
        public void TheSameLotsGiveTheSameLanes_OnLoad()
        {
            foreach (int seed in new[] { 7, 11 })
            {
                var sim = GrownTown(seed);
                Assume.That(sim, Is.Not.Null);
                var st = sim.Settlement;
                Assume.That(st.Lanes.Count, Is.GreaterThan(0));
                var again = new SimCore(sim.Config, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));
                var lanes2 = again.Settlement.Lanes;
                Assert.AreEqual(st.Lanes.Count, lanes2.Count, $"seed {seed}: as many lanes after a load");
                for (int i = 0; i < lanes2.Count; i++)
                {
                    Assert.AreEqual(st.Lanes[i].a, lanes2[i].a); Assert.AreEqual(st.Lanes[i].b, lanes2[i].b);
                    CollectionAssert.AreEqual(st.Lanes[i].x, lanes2[i].x, $"seed {seed}: lane {i} runs the same way");
                    CollectionAssert.AreEqual(st.Lanes[i].z, lanes2[i].z, $"seed {seed}: lane {i} runs the same way");
                    CollectionAssert.AreEqual(st.Lanes[i].cells, lanes2[i].cells, $"seed {seed}: lane {i} covers the same cells");
                }
                for (int c = 0; c < SiteMap.N; c++) Assert.AreEqual(st.Map.lane[c], again.Settlement.Map.lane[c], $"seed {seed}: cell {c}");
                var fresh = new List<SquareLane>();
                SquareLanes.Compute(st, sim.State.era, sim.State.population, fresh);
                Assert.AreEqual(st.Lanes.Count, fresh.Count, "computed again from the same lots");
                for (int i = 0; i < fresh.Count; i++) CollectionAssert.AreEqual(st.Lanes[i].x, fresh[i].x);
            }
        }

        [Category("Slow")]
        [Test]
        public void NoLotIsEverLaidOnALane_OverAGrownGame()
        {
            int watched = 0;
            foreach (int seed in new[] { 7, 11, 1, 3, 13 })
            {
                var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                var st = sim.Settlement;
                var held = new List<(List<int> cells, List<(float cx, float cz, float yaw, float w, float len)> legs)>();
                for (int m = 0; m < 130 * 12; m++)
                {
                    held.Clear();
                    foreach (var ln in st.Lanes)
                    {
                        var legs = new List<(float, float, float, float, float)>();
                        for (int k = 0; k < ln.Segments; k++) { ln.Segment(k, out float cx, out float cz, out float yaw, out float len); legs.Add((cx, cz, yaw, ln.width, len)); }
                        held.Add((new List<int>(ln.cells), legs));
                    }
                    int before = st.Lots.Count;
                    Month(sim);
                    if (held.Count > 0) watched++;
                    for (int i = before; i < st.Lots.Count; i++)
                    {
                        var l = st.Lots[i];
                        if (l.open) continue;
                        foreach (var (cells, legs) in held)
                        {
                            foreach (int c in cells) Assert.AreNotEqual(l.id, st.Map.lot[c], $"seed {seed} month {sim.State.month}: lot {l.id} ({l.kind}) laid on lane cell {c}");
                            foreach (var (cx, cz, yaw, w, len) in legs)
                                Assert.GreaterOrEqual(SiteMap.RectGap(cx, cz, yaw, w, len, l.x, l.z, l.yaw, l.w, l.d), 0f, $"seed {seed} month {sim.State.month}: lot {l.id} ({l.kind}) laid over a lane");
                        }
                    }
                }
            }
            Assert.Greater(watched, 12, "lanes stood for a while in some of the towns");
        }

        [Category("Slow")]
        [Test]
        public void ThePlannerWalksSquareLaneSquare()
        {
            int walkedLanes = 0, bridges = 0;
            foreach (int seed in new[] { 7, 11, 3, 13, 15 })
            {
                var sim = GrownTown(seed);
                if (sim == null) continue;
                var st = sim.Settlement; var map = st.Map;
                foreach (var ln in st.Lanes)
                {
                    foreach (int c in ln.cells) Assert.Greater(st.WalkCost(c), 0, $"seed {seed}: lane cell {c} is walked on");
                    if (!ln.walked)
                    {
                        // a bridge between two squares that all but touch, meeting the back of a stall counter: short, and the only exception
                        Assert.LessOrEqual(ln.bare, SquareLanes.Bridge, $"seed {seed}: only a bridge may lead into a counter's back");
                        Assert.IsTrue(ln.a == SquareLanes.Plaza || ln.b == SquareLanes.Plaza);
                        bridges++;
                        continue;
                    }
                    walkedLanes++;
                    var from = Cells(st, ln.a); var to = new HashSet<int>(Cells(st, ln.b));
                    Assert.IsNotEmpty(from); Assert.IsNotEmpty(to);
                    // only over paved ground the planner walks (Settlement.WalkCost > 0): the squares, the green and the lanes
                    var seen = new HashSet<int>(from); var queue = new Queue<int>(from);
                    bool reached = false, onLane = false;
                    var prev = new Dictionary<int, int>();
                    int end = -1;
                    while (queue.Count > 0 && !reached)
                    {
                        int c = queue.Dequeue();
                        int i = SiteMap.I(c), j = SiteMap.J(c);
                        for (int dj = -1; dj <= 1 && !reached; dj++)
                            for (int di = -1; di <= 1 && !reached; di++)
                            {
                                int ni = i + di, nj = j + dj;
                                if ((di == 0 && dj == 0) || ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                                int n = SiteMap.Index(ni, nj);
                                if (seen.Contains(n) || st.WalkCost(n) <= 0) continue;
                                if (!(map.Square(n) || map.Green(n))) continue;
                                seen.Add(n); prev[n] = c; queue.Enqueue(n);
                                if (to.Contains(n)) { reached = true; end = n; }
                            }
                    }
                    Assert.IsTrue(reached, $"seed {seed}: from the {Name(ln.a)} over paving to the {Name(ln.b)}");
                    for (int c = end; prev.TryGetValue(c, out int p); c = p) onLane |= map.Lane(c);
                    var direct = new HashSet<int>(ln.cells);
                    if (!onLane)
                    {
                        // the squares touch elsewhere too: the lane's own cells still lead from one to the other
                        bool besideA = false, besideB = false;
                        foreach (int c in ln.cells) { besideA |= Beside(c, from); besideB |= Beside(c, to); }
                        Assert.IsTrue(besideA && besideB, $"seed {seed}: the {Name(ln.a)}–{Name(ln.b)} lane meets both squares");
                    }
                }
            }
            Assert.Greater(walkedLanes, 2, "lanes walked in the towns");
            TestContext.WriteLine($"{walkedLanes} lanes walked, {bridges} bridges meeting a counter's back");
        }

        static bool Beside(int c, IEnumerable<int> cells)
        {
            var set = cells as HashSet<int> ?? new HashSet<int>(cells);
            int i = SiteMap.I(c), j = SiteMap.J(c);
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int ni = i + di, nj = j + dj;
                    if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                    if (set.Contains(SiteMap.Index(ni, nj))) return true;
                }
            return false;
        }

        /// <summary>A square's walked cells: the church square's or the plaza's lot (but its stalls), the town square's green and grown ring.</summary>
        static List<int> Cells(Settlement st, int id)
        {
            var map = st.Map; var r = new List<int>();
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (st.WalkCost(c) <= 0 || map.Lane(c)) continue;
                bool on = id == SquareLanes.Church ? map.lot[c] == Settlement.ChurchSquareLotId
                        : id == SquareLanes.Plaza ? map.lot[c] == Settlement.PlazaLotId
                        : map.lot[c] == 0 && (map.Green(c) || map.square[c]);
                if (on) r.Add(c);
            }
            return r;
        }
    }
}
