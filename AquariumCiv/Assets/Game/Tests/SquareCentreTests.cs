using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using Terrain = AquariumCiv.Sim.Settle.Terrain; // not UnityEngine.Terrain

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #861 step 2b (decisions.md 2026-12-02: the free ground between nearby squares paved into one town centre, bounded by the house fronts).
    /// In a town, the squares (the town square's outline, the plaza, the church square) whose edges lie within <see cref="SquareCentres.Near"/>
    /// (chained) form one centre that paves the free ground inside their joint hull: never on a lot or water, one connected piece, derived
    /// from the lots each load (the same lots give the same centre), walked across from square to square, and no lot is ever laid on it as the
    /// town grows. Replaces step 2a's SquareLaneTests.
    /// </summary>
    public class SquareCentreTests
    {
        static readonly Dictionary<int, SimCore> Grown = new Dictionary<int, SimCore>();

        static void Month(SimCore sim)
        {
            sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        /// <summary>A town with its church square and plaza, grown past <see cref="TownSquare.GrownAt"/> people and two years more (as the
        /// renders' probe), or null.</summary>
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

        static string Name(int id) => SquareCentres.Name(id);

        static SquareCentre CentreOf(Settlement st, int id) => st.Centres.Find(c => c.Joins(id));

        [Category("Slow")]
        [Test]
        public void ACentreJoinsOnlySquaresWithinTheThreshold()
        {
            int joined = 0;
            foreach (int seed in new[] { 7, 11, 17, 3, 13 })
            {
                var sim = GrownTown(seed);
                if (sim == null) continue; // Unity's Mono grows a different town from some seeds than dotnet does (an inconclusive fails CI): a seed with no such town is skipped, and at least one must grow
                var st = sim.Settlement;
                var gaps = SquareCentres.Gaps(st, sim.State.era, sim.State.population);
                Assert.AreEqual(3, gaps.Count, $"seed {seed}: three squares, three pairs");
                foreach (var (a, b, gap) in gaps)
                {
                    var ca = CentreOf(st, a);
                    if (gap <= SquareCentres.Near)
                    {
                        Assert.IsNotNull(ca, $"seed {seed}: the {Name(a)} and the {Name(b)} are {gap:0.00} apart: one centre");
                        Assert.IsTrue(ca.Joins(b), $"seed {seed}: the {Name(a)} and the {Name(b)} in the same centre");
                        joined++;
                    }
                }
                foreach (var ce in st.Centres)
                {
                    Assert.GreaterOrEqual(ce.squares.Count, 2, $"seed {seed}: a centre joins two squares or more");
                    // every square in it is within the threshold of another in it (single linkage)
                    foreach (int a in ce.squares)
                        Assert.IsTrue(gaps.Exists(g => (g.a == a && ce.Joins(g.b) || g.b == a && ce.Joins(g.a)) && g.gap <= SquareCentres.Near),
                            $"seed {seed}: the {Name(a)} is near another square of its centre");
                }
                if (seed == 7 || seed == 11)
                {
                    var ce = CentreOf(st, SquareCentres.Church);
                    Assert.IsNotNull(ce, $"seed {seed}: the church square, the plaza and the town square that nearly touch are one centre");
                    Assert.AreEqual(3, ce.squares.Count, $"seed {seed}: all three squares");
                    Assert.Greater(ce.freeArea, Placer.GrowingCentre ? 0f : 0.05f, $"seed {seed}: free ground between them is paved"); // #1057: the grown green takes most of it in already
                }
                // a church square far from both others stands on its own (seed 17 did before the polish-p9 merge moved its lots; checked on any seed now)
                if (!gaps.Exists(g => (g.a == SquareCentres.Church || g.b == SquareCentres.Church) && g.gap <= SquareCentres.Near))
                    Assert.IsNull(CentreOf(st, SquareCentres.Church), $"seed {seed}: the church square stands far from the others: on its own");
            }
            Assert.Greater(joined, 0);
        }

        [Category("Slow")]
        [Test]
        public void TheCentreIsNeverOnALotOrWater_AndIsOnePiece()
        {
            int checkedCentres = 0;
            foreach (int seed in new[] { 7, 11, 3, 13, 15 })
            {
                var sim = GrownTown(seed);
                if (sim == null) continue;
                var st = sim.Settlement; var map = st.Map;
                var under = SquareCentres.UnderASquare(st, sim.State.era, sim.State.population);
                foreach (var ce in st.Centres)
                {
                    checkedCentres++;
                    int nx = ce.nx, nz = ce.nz;
                    var seen = new bool[nx * nz];
                    var queue = new Queue<int>();
                    int paved = 0;
                    for (int j = 0; j < nz; j++)
                        for (int i = 0; i < nx; i++)
                        {
                            int k = j * nx + i;
                            if (ce.edge[k] >= 0f) continue;
                            paved++;
                            float x = ce.x0 + i * SquareCentre.Step, z = ce.z0 + j * SquareCentre.Step;
                            if (under(x, z)) { seen[k] = true; queue.Enqueue(k); continue; } // a square's own ground
                            int c = SiteMap.CellAt(x, z);
                            Assert.GreaterOrEqual(c, 0);
                            Assert.IsFalse(map.Water(c) || map.pond[c], $"seed {seed}: paved over water at ({x:0.00}, {z:0.00})");
                            foreach (var l in st.Lots)
                            {
                                if (l.retired || l.kind == LotKind.Camp || (Settlement.IsSquareLot(l.id))) continue;
                                float dd = SiteMap.PointRectDist(x, z, l.x, l.z, l.yaw, l.w, l.d);
                                Assert.GreaterOrEqual(dd, SquareCentres.HardClear - 1e-4f, $"seed {seed}: paved over or against lot {l.id} ({l.kind}) at ({x:0.00}, {z:0.00})");
                            }
                        }
                    // one piece: every paved sample joined to a square's
                    int reached = queue.Count;
                    while (queue.Count > 0)
                    {
                        int k = queue.Dequeue(), i = k % nx, j = k / nx;
                        foreach (var (di, dj) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
                        {
                            int ni = i + di, nj = j + dj;
                            if (ni < 0 || nj < 0 || ni >= nx || nj >= nz) continue;
                            int m = nj * nx + ni;
                            if (seen[m] || ce.edge[m] >= 0f) continue;
                            seen[m] = true; reached++; queue.Enqueue(m);
                        }
                    }
                    Assert.AreEqual(paved, reached, $"seed {seed}: the centre is one piece joined to its squares");
                    foreach (int c in ce.cells)
                    {
                        Assert.AreEqual(0, map.lot[c], $"seed {seed}: centre cell {c} is open ground");
                        Assert.IsTrue(map.centreCell[c]);
                        Assert.Less(map.tier[c], PathNet.Trail, $"seed {seed}: centre cell {c} never wears into a path");
                    }
                }
            }
            Assert.Greater(checkedCentres, 2);
        }

        [Category("Slow")]
        [Test]
        public void TheSameLotsGiveTheSameCentre_OnLoad()
        {
            int loaded = 0;
            foreach (int seed in new[] { 7, 11, 3, 13 })
            {
                var sim = GrownTown(seed);
                if (sim == null || sim.Settlement.Centres.Count == 0) continue; // Unity's Mono grows a different town from some seeds than dotnet does (an inconclusive fails CI): a seed with no such town is skipped, and at least one must grow
                var st = sim.Settlement;
                loaded++;
                var again = new SimCore(sim.Config, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));
                var c2 = again.Settlement.Centres;
                Assert.AreEqual(st.Centres.Count, c2.Count, $"seed {seed}: as many centres after a load");
                for (int i = 0; i < c2.Count; i++)
                {
                    CollectionAssert.AreEqual(st.Centres[i].squares, c2[i].squares);
                    CollectionAssert.AreEqual(st.Centres[i].edge, c2[i].edge, $"seed {seed}: centre {i} paves the same ground");
                    CollectionAssert.AreEqual(st.Centres[i].cells, c2[i].cells, $"seed {seed}: centre {i} covers the same cells");
                }
                for (int c = 0; c < SiteMap.N; c++) Assert.AreEqual(st.Map.centreCell[c], again.Settlement.Map.centreCell[c], $"seed {seed}: cell {c}");
                var fresh = new List<SquareCentre>();
                SquareCentres.Compute(st, sim.State.era, sim.State.population, fresh);
                Assert.AreEqual(st.Centres.Count, fresh.Count, "computed again from the same lots");
                for (int i = 0; i < fresh.Count; i++) CollectionAssert.AreEqual(st.Centres[i].edge, fresh[i].edge);
            }
            Assert.Greater(loaded, 0, "a grown town with a centre to load");
        }

        [Category("Slow")]
        [Test]
        public void NoLotIsEverLaidOnTheCentre_OverAGrownGame()
        {
            int watched = 0;
            foreach (int seed in new[] { 7, 11, 1, 3, 13 })
            {
                var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                var st = sim.Settlement;
                var held = new List<SquareCentre>();
                for (int m = 0; m < 130 * 12; m++)
                {
                    held.Clear();
                    held.AddRange(st.Centres); // a refresh makes new centres: these stay as they were
                    int before = st.Lots.Count;
                    Month(sim);
                    if (held.Count > 0) watched++;
                    for (int i = before; i < st.Lots.Count; i++)
                    {
                        var l = st.Lots[i];
                        if (l.open || OnItsKeptRoom(sim, l)) continue;
                        foreach (var ce in held)
                        {
                            foreach (int c in ce.cells) Assert.AreNotEqual(l.id, st.Map.lot[c], $"seed {seed} month {sim.State.month}: lot {l.id} ({l.kind}) laid on centre cell {c}");
                            Assert.IsFalse(ce.Touches(l.x, l.z, l.yaw, l.w, l.d, 1e-4f), $"seed {seed} month {sim.State.month}: lot {l.id} ({l.kind}) laid over the town centre");
                        }
                    }
                }
            }
            Assert.Greater(watched, 12, "centres stood for a while in some of the towns");
        }

        /// <summary>#1057: the room the village kept for its church and its hall is theirs even once the grown centre takes it in.</summary>
        static bool OnItsKeptRoom(SimCore sim, Lot l)
        {
            var s = sim.State.settle;
            if (!Placer.GrowingCentre) return false;
            if (l.kind == LotKind.Church && s.churchGround == SettleState.ChurchGroundKept) return Terrain.Dist(l.x, l.z, s.cgX, s.cgZ) < 0.05f;
            if (l.kind == LotKind.ChurchSquare && s.churchGround == SettleState.ChurchGroundKept) // its forecourt opens onto the green (not trimmed off it)
                return sim.Settlement.Church() is { } ch && Terrain.Dist(ch.x, ch.z, s.cgX, s.cgZ) < 0.05f;
            if (l.kind == LotKind.Market && s.mgKept) return Terrain.Dist(l.x, l.z, s.mgX, s.mgZ) < 0.05f;
            return false;
        }

        [Category("Slow")]
        [Test]
        public void ThePlannerWalksFromSquareToSquareAcrossTheCentre()
        {
            int walks = 0;
            foreach (int seed in new[] { 2, 7, 9, 11, 3, 13, 15 }) // #920: 2 and 7 back (#919 had dropped them): their church square stands on a bank above the plaza, joined by a paved strip (SquareCentres.Link)
            {
                var sim = GrownTown(seed);
                if (sim == null) continue;
                var st = sim.Settlement; var map = st.Map;
                foreach (var ce in st.Centres)
                {
                    foreach (int c in ce.cells) Assert.Greater(st.WalkCost(c), 0, $"seed {seed}: centre cell {c} is walked on");
                    for (int a = 0; a < ce.squares.Count; a++)
                        for (int b = a + 1; b < ce.squares.Count; b++)
                        {
                            var from = Cells(st, ce.squares[a]); var to = new HashSet<int>(Cells(st, ce.squares[b]));
                            bool plazaPair = ce.squares[a] == SquareCentres.Plaza || ce.squares[b] == SquareCentres.Plaza;
                            Assert.IsNotEmpty(from); Assert.IsNotEmpty(to);
                            // only over paved ground the planner walks (Settlement.WalkCost > 0): the squares, the green and the centre
                            var seen = new HashSet<int>(from); var queue = new Queue<int>(from);
                            bool reached = false;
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
                                        // the plaza's mouth (the side its stalls leave open) may face out of the centre: people step round a
                                        // counter's end over the ground just off the paving
                                        bool round = plazaPair && ce.Edge(SiteMap.CXc(n), SiteMap.CZc(n)) < RoundTheCounter;
                                        if (!(map.Square(n) || map.Green(n) || round)) continue;
                                        seen.Add(n); queue.Enqueue(n);
                                        if (to.Contains(n)) reached = true;
                                    }
                            }
                            Assert.IsTrue(reached, $"seed {seed}: from the {Name(ce.squares[a])} over paving to the {Name(ce.squares[b])} (from {from.Count}, to {to.Count}, seen {seen.Count}, month {sim.State.month})");
                            walks++;
                        }
                }
            }
            Assert.Greater(walks, 2, "square-to-square walks in the towns");
        }

        /// <summary>How far off the paving a walk into the plaza may step round a stall counter's end.</summary>
        const float RoundTheCounter = 0.3f;

        /// <summary>A square's walked cells: the church square's or the plaza's lot (but its stalls), the town square's green and grown ring.</summary>
        static List<int> Cells(Settlement st, int id)
        {
            var map = st.Map; var r = new List<int>();
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (st.WalkCost(c) <= 0 || map.Centre(c)) continue;
                bool on = id == SquareCentres.Church ? map.lot[c] == Settlement.ChurchSquareLotId
                        : id == SquareCentres.Plaza ? map.lot[c] == Settlement.PlazaLotId
                        : map.lot[c] == 0 && (map.Green(c) || map.square[c]);
                if (on) r.Add(c);
            }
            return r;
        }
    }
}
