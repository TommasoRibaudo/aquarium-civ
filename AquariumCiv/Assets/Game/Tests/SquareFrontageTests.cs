using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #861 step 2 (branch vs/861-step2-frontage, decisions.md 2026-12-03, for the owner to compare): in a town, new homes and trades line
    /// the church square and the plaza, their fronts toward the square (<see cref="SquareFrontage"/>), and no new lot sits on or closes off a
    /// road's mouth into a square. Today's layout (<see cref="SquareFrontage.Enabled"/> off) is grown beside it for the before numbers.
    /// </summary>
    public class SquareFrontageTests
    {
        /// <summary>The seeds measured (7 and 4242 are the shot seeds).</summary>
        static readonly int[] Seeds = { 7, 4242, 11, 13, 17 };
        /// <summary>The targets in a grown town (30 slots, as SquareCentreTests), the church not counted. Today (2026-12-03, seeds 7, 4242,
        /// 11, 13, 17): the church square 0, 0, 0, 0, 1; the plaza 2, none, 1, 1, 1; together never over 2. With the frontage: 3, 4, 2, 2,
        /// 3 and 2, none, 1, 2, 2. So: at least <see cref="ChurchTarget"/> on the church square, the plaza no fewer than today, and the two
        /// together at least <see cref="BothTarget"/>.</summary>
        public const int ChurchTarget = 2, BothTarget = 3;

        static readonly Dictionary<(int, bool), SimCore> Grown = new Dictionary<(int, bool), SimCore>();
        static readonly Dictionary<(int, bool), long> TownAt = new Dictionary<(int, bool), long>();

        static void Month(SimCore sim)
        {
            sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        /// <summary>A town with its church square (and its plaza if the market hall found ground for one: seed 4242's never does), grown past
        /// <see cref="TownSquare.GrownAt"/> people and two years more (as SquareCentreTests, 30 slots), with the frontage on or off, or null.</summary>
        internal static SimCore GrownTown(int seed, bool frontage)
        {
            if (Grown.TryGetValue((seed, frontage), out var had)) return had;
            bool was = SquareFrontage.Enabled;
            SquareFrontage.Enabled = frontage;
            try
            {
                var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                var st = sim.Settlement;
                long town = -1;
                while ((sim.State.era != Era.Town || st.ChurchSquare() == null || sim.State.population < TownSquare.GrownAt)
                       && sim.State.month < 130 * 12L)
                {
                    Month(sim);
                    if (town < 0 && sim.State.era == Era.Town) town = sim.State.month;
                }
                for (int m = 0; m < 24; m++) Month(sim);
                if (sim.State.era != Era.Town || st.ChurchSquare() == null) sim = null;
                Grown[(seed, frontage)] = sim;
                TownAt[(seed, frontage)] = town;
                return sim;
            }
            finally { SquareFrontage.Enabled = was; }
        }

        static string Counts(SimCore sim)
        {
            var n = SquareFrontage.Count(sim.Settlement);
            string N(int id) => n.TryGetValue(id, out int k) ? k.ToString() : "none";
            return $"church square {N(SquareCentres.Church)}, plaza {N(SquareCentres.Plaza)}, town square {N(SquareCentres.Town)}";
        }

        [Explicit("probe: the before/after numbers for the report")]
        [Test]
        public void Probe_FrontCounts()
        {
            foreach (int seed in Seeds)
                foreach (bool on in new[] { false, true })
                {
                    var sim = GrownTown(seed, on);
                    if (sim == null) { TestContext.Progress.WriteLine($"seed {seed} {(on ? "after " : "before")}: no town with both squares"); continue; }
                    var st = sim.Settlement;
                    var s = SettleChecks.Check(st, sim.State.buildings);
                    TestContext.Progress.WriteLine($"seed {seed} {(on ? "after " : "before")}: town at year {TownAt[(seed, on)] / 12}, now year {sim.State.month / 12}, pop {sim.State.population}: {Counts(sim)} | {s}");
                }
        }

        [Explicit("probe: the game's box (20 slots) over 130 years")]
        [Test]
        public void Probe_GameBox([Values(7, 4242, 11)] int seed, [Values(20, 30)] int slots)
        {
            foreach (bool on in new[] { false, true })
            {
                bool was = SquareFrontage.Enabled; SquareFrontage.Enabled = on;
                ClusterPlacer.FrontageTrace = on ? (System.Action<string>)(t => TestContext.Progress.WriteLine("   " + t)) : null;
                try
                {
                    var cfg = new SimConfig { settle = true, moments = true, buildingSlots = slots };
                    var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                    var st = sim.Settlement; long town = -1; int lotsAtTown = 0;
                    for (int m = 0; m < 130 * 12; m++)
                    {
                        Month(sim);
                        if (town < 0 && sim.State.era == Era.Town) { town = sim.State.month; lotsAtTown = st.Lots.Count; }
                        if (town >= 0 && (sim.State.month - town == 20 * 12 || m == 130 * 12 - 1))
                            TestContext.Progress.WriteLine($"seed {seed} slots {slots} {(on ? "after " : "before")}: town at year {town / 12}, year {sim.State.month / 12}, pop {sim.State.population}, lots laid since the town {st.Lots.Count - lotsAtTown}, church sq {st.ChurchSquare() != null}, plaza {st.Plaza() != null}: {(st.Era == Era.Town ? Counts(sim) : "")}");
                    }
                    if (town < 0) TestContext.Progress.WriteLine($"seed {seed} slots {slots}: no town in 130 years (era {sim.State.era}, pop {sim.State.population}, church {st.Church() != null}, market {st.Has(LotKind.Market)})");
                }
                finally { SquareFrontage.Enabled = was; ClusterPlacer.FrontageTrace = null; }
            }
        }

        [Category("Slow")]
        [Test]
        public void AGrownTownLinesTheChurchSquareAndThePlaza()
        {
            int measured = 0;
            foreach (int seed in Seeds)
            {
                var sim = GrownTown(seed, true);
                var today = GrownTown(seed, false);
                if (sim == null || today == null) continue;
                measured++;
                var n = SquareFrontage.Count(sim.Settlement); var b = SquareFrontage.Count(today.Settlement);
                string both = $"seed {seed}: today {Counts(today)}; lined {Counts(sim)}";
                Assert.GreaterOrEqual(n[SquareCentres.Church], ChurchTarget, both);
                int plaza = n.TryGetValue(SquareCentres.Plaza, out int p) ? p : 0, plazaToday = b.TryGetValue(SquareCentres.Plaza, out int q) ? q : 0;
                Assert.GreaterOrEqual(plaza, plazaToday, both);
                Assert.GreaterOrEqual(n[SquareCentres.Church] + plaza, BothTarget, both);
                Assert.Greater(n[SquareCentres.Church] + plaza, b[SquareCentres.Church] + plazaToday, both);
            }
            Assert.GreaterOrEqual(measured, 4, "towns with a church square among the seeds");
        }

        /// <summary>Every lot laid once a square stands keeps <see cref="SquareFrontage.MouthClear"/> from every road mouth into a square as it was
        /// when the lot was laid, and at the end every mouth cell is open ground reached from the green.</summary>
        [Category("Slow")]
        [Test]
        public void NoLotClosesOffARoadMouthIntoASquare()
        {
            int watched = 0, mouthsSeen = 0;
            foreach (int seed in new[] { 7, 4242 })
            {
                var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                var st = sim.Settlement;
                var mouths = new List<int>();
                for (int m = 0; m < 100 * 12; m++)
                {
                    SquareFrontage.Mouths(st, mouths);
                    int before = st.Lots.Count;
                    Month(sim);
                    mouthsSeen += mouths.Count > 0 ? 1 : 0;
                    for (int i = before; i < st.Lots.Count; i++)
                    {
                        var l = st.Lots[i];
                        if (l.open || l.kind == LotKind.Plaza || l.kind == LotKind.ChurchSquare) continue;
                        watched++;
                        foreach (int c in mouths)
                            Assert.GreaterOrEqual(SiteMap.PointRectDist(SiteMap.CXc(c), SiteMap.CZc(c), l.x, l.z, l.yaw, l.w, l.d), SquareFrontage.MouthClear - 1e-4f,
                                $"seed {seed} month {sim.State.month}: lot {l.id} ({l.kind}) closes off the road mouth at cell {c}");
                    }
                }
                Assume.That(sim.State.era == Era.Town);
                SquareFrontage.Mouths(st, mouths);
                var reach = SettleChecks.ReachFromGreen(st.Map);
                foreach (int c in mouths)
                {
                    Assert.AreEqual(0, st.Map.lot[c], $"seed {seed}: mouth cell {c} is open ground");
                    Assert.IsTrue(reach[c], $"seed {seed}: mouth cell {c} is reached from the green");
                }
            }
            Assert.Greater(watched, 5, "lots laid in the towns");
            Assert.Greater(mouthsSeen, 12, "months with road mouths into the squares");
        }

        /// <summary>No lot overlaps another, none is on the squares' own ground or the town centre, every door is reached, and each lot
        /// fronting a square has its door on open ground facing it (the walk to it crosses no lot).</summary>
        [Category("Slow")]
        [Test]
        public void TheLinedTownIsSane_NoOverlaps_DoorsReached()
        {
            foreach (int seed in Seeds)
            {
                var sim = GrownTown(seed, true);
                if (sim == null) continue;
                var st = sim.Settlement; var map = st.Map;
                var s = SettleChecks.Check(st, sim.State.buildings);
                Assert.AreEqual(0, s.overlaps, $"seed {seed}: {s}");
                Assert.AreEqual(0, s.unconnected, $"seed {seed}: {s}");
                Assert.AreEqual(0, s.inMargin, $"seed {seed}: {s}");
                var squares = SquareFrontage.Squares(st);
                foreach (var l in st.Lots)
                {
                    if (!SquareFrontage.IsBuilding(l)) continue;
                    foreach (var q in squares)
                    {
                        if (!SquareFrontage.Fronts(q, l)) continue;
                        Assert.GreaterOrEqual(l.door, 0, $"seed {seed}: lot {l.id} ({l.kind}) fronting the {SquareCentres.Name(q.id)} has a door");
                        // open ground, or the square's own (a square laid out later in front of an older door: it opens onto the paving)
                        Assert.IsTrue(map.lot[l.door] == 0 || Settlement.IsSquareLot(map.lot[l.door]), $"seed {seed}: lot {l.id}'s door is on open ground (lot {map.lot[l.door]})");
                        // nothing between the door and the square: its edge is the nearest thing in front of it
                        float e = SquareFrontage.Edge(q, l.doorX, l.doorZ, out _, out _);
                        Assert.Less(e, SquareFrontage.Reach + 0.1f, $"seed {seed}: lot {l.id}'s door opens toward the {SquareCentres.Name(q.id)}");
                    }
                }
                // the squares' own furniture: nothing but the square on its ground (the church square's tree ring, benches and lamp, the
                // plaza's stalls stand on their lots' cells)
                for (int c = 0; c < SiteMap.N; c++)
                    if (map.square[c]) Assert.IsTrue(map.lot[c] == 0 || Settlement.IsSquareLot(map.lot[c]), $"seed {seed}: square cell {c} under lot {map.lot[c]}");
            }
        }

        /// <summary>Until a square stands the rule never acts: a box grown with it on and off is the same box, lot for lot.</summary>
        [Test]
        public void TheRuleWaitsForASquare_TheSameLotsUntilThen()
        {
            var a = SettleTests.NewBox(7, 0); var b = SettleTests.NewBox(7, 0);
            bool was = SquareFrontage.Enabled;
            int months = 0;
            try
            {
                for (; months < 60 * 12 && a.Settlement.ChurchSquare() == null && a.Settlement.Plaza() == null; months++)
                {
                    SquareFrontage.Enabled = true; Month(a);
                    SquareFrontage.Enabled = false; Month(b);
                }
            }
            finally { SquareFrontage.Enabled = was; }
            Assert.Greater(months, 12 * 10, "grew a while before the first square");
            var la = a.Settlement.Lots; var lb = b.Settlement.Lots;
            // every lot up to the first square's (a lot laid after it that same month may already line it)
            int upTo = la.FindIndex(l => l.kind == LotKind.ChurchSquare || l.kind == LotKind.Plaza);
            Assert.GreaterOrEqual(upTo, 0, "a square stands");
            Assert.Greater(lb.Count, upTo);
            for (int i = 0; i <= upTo; i++)
                Assert.AreEqual((la[i].kind, la[i].x, la[i].z, la[i].yaw), (lb[i].kind, lb[i].x, lb[i].z, lb[i].yaw), $"lot {i}");
        }
    }
}
