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
        /// 11, 13, 17): the church square 0, 0, 0, 0, 1; the plaza 2, none, 1, 1, 1; together 2, 0, 1, 1, 2. Lined: the church square 1, 4,
        /// 0, 1, 5; the plaza 2, none, 2, 1, 2; together 3, 4, 2, 2, 7. So on every seed: each square no fewer than today and the two
        /// together more than today; and the church square fronted (at least <see cref="ChurchTarget"/>) on all seeds but
        /// <see cref="ChurchMisses"/> (seed 11: its church square's ends stay open for the wedding's ring, the rest is built on).</summary>
        public const int ChurchTarget = 1, ChurchMisses = 1;
        /// <summary>Seeds allowed no gain at all. The Editor's Mono and CoreCLR (SimTests) differ in float results, so a 130-year town grows
        /// differently: in the Editor (2026-12-03, merged into vs/polish-p9) seed 17 had church 0 / plaza 1 both today and lined, while
        /// offline it gains 5. The rule is judged across the seeds, not per seed.</summary>
        public const int NoGainSeeds = 1;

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
            bool was = SquareFrontage.Enabled, wasHouses = Settlement.TownhousesEnabled;
            SquareFrontage.Enabled = frontage;
            Settlement.TownhousesEnabled = false; // step 2 alone: step 2b's move-out houses are measured in TownhouseTests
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
            finally { SquareFrontage.Enabled = was; Settlement.TownhousesEnabled = wasHouses; }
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

        [Explicit("probe: which lots a seed's frontage laid, and the squares")]
        [Test]
        public void Probe_Trace([Values(7)] int seed)
        {
            ClusterPlacer.FrontageTrace = t => TestContext.Progress.WriteLine("   " + t);
            Grown.Remove((seed, true));
            try { GrownTown(seed, true); } finally { ClusterPlacer.FrontageTrace = null; }
            var sim = Grown[(seed, true)]; var st = sim.Settlement;
            TestContext.Progress.WriteLine($"green ({st.GreenX:0.00},{st.GreenZ:0.00}); church sq {L(st.ChurchSquare())}; plaza {L(st.Plaza())}; church {L(st.Church())}");
            foreach (var ce in st.Centres) TestContext.Progress.WriteLine($"centre: {string.Join(",", ce.squares)} cells {ce.cells.Count}");
            foreach (var g in SquareCentres.Gaps(st, sim.State.era, sim.State.population)) TestContext.Progress.WriteLine($"gap {g.a}-{g.b} {g.gap:0.00}");
            var map = st.Map;
            for (int j = SiteMap.CellAt(0f, 2.8f) / SiteMap.NX; j >= SiteMap.CellAt(0f, -0.9f) / SiteMap.NX; j--)
            {
                var row = new System.Text.StringBuilder($"{SiteMap.CZ(j),5:0.00} ");
                for (int i = SiteMap.CellAt(-1.5f, 0f) % SiteMap.NX; i <= SiteMap.CellAt(1.6f, 0f) % SiteMap.NX; i++)
                {
                    int c = SiteMap.Index(i, j); int lot = map.lot[c];
                    char ch = lot == Settlement.ChurchSquareLotId ? 'C' : lot == Settlement.PlazaLotId ? (map.stalls[c] ? 's' : 'P') : lot != 0 ? (char)('a' + st.LotById(lot).id % 26) : map.centreCell[c] ? '+' : map.Green(c) ? 'G' : map.square[c] ? 'T' : map.tier[c] >= PathNet.Trail ? '.' : ' ';
                    if (lot != 0 && lot < Settlement.OpenLotIdBase && st.LotById(lot).foundedMonth > 500) ch = char.ToUpper(ch) == ch ? ch : char.ToUpper(ch);
                    row.Append(ch);
                }
                TestContext.Progress.WriteLine(row.ToString());
            }
            foreach (var l in st.Lots) if (!l.retired && l.x > -1.5f && l.x < 1.6f && l.z > -0.9f && l.z < 2.8f) TestContext.Progress.WriteLine($"{(char)('a' + l.id % 26)} lot {l.id} {l.kind} month {l.foundedMonth} {L(l)}");
            string L(Lot l) => l == null ? "-" : $"({l.x:0.00},{l.z:0.00}) {l.w:0.00}x{l.d:0.00} yaw {l.yaw:0}";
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
            int measured = 0, misses = 0, noGain = 0;
            var all = new System.Text.StringBuilder();
            foreach (int seed in Seeds)
            {
                var sim = GrownTown(seed, true);
                var today = GrownTown(seed, false);
                if (sim == null || today == null) continue;
                measured++;
                var n = SquareFrontage.Count(sim.Settlement); var b = SquareFrontage.Count(today.Settlement);
                string both = $"seed {seed}: today {Counts(today)}; lined {Counts(sim)}";
                all.Append(both).Append(" | ");
                int plaza = n.TryGetValue(SquareCentres.Plaza, out int p) ? p : 0, plazaToday = b.TryGetValue(SquareCentres.Plaza, out int q) ? q : 0;
                Assert.GreaterOrEqual(n[SquareCentres.Church], b[SquareCentres.Church], both);
                Assert.GreaterOrEqual(plaza, plazaToday, both);
                if (n[SquareCentres.Church] + plaza <= b[SquareCentres.Church] + plazaToday) noGain++;
                if (n[SquareCentres.Church] < ChurchTarget) misses++;
            }
            TestContext.Progress.WriteLine(all.ToString());
            Assert.GreaterOrEqual(measured, 4, "towns with a church square among the seeds");
            Assert.LessOrEqual(noGain, NoGainSeeds, "seeds where the two squares together gain no front: " + all);
            Assert.LessOrEqual(misses, ChurchMisses, "seeds whose church square no building fronts: " + all);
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

        /// <summary>Until the church square stands the rule never acts: a box grown with it on and off is the same box, lot for lot.</summary>
        [Test]
        public void TheRuleWaitsForASquare_TheSameLotsUntilThen()
        {
            var a = SettleTests.NewBox(7, 0); var b = SettleTests.NewBox(7, 0);
            bool was = SquareFrontage.Enabled;
            int months = 0;
            try
            {
                for (; months < 110 * 12 && a.Settlement.ChurchSquare() == null; months++)
                {
                    SquareFrontage.Enabled = true; Month(a);
                    SquareFrontage.Enabled = false; Month(b);
                }
            }
            finally { SquareFrontage.Enabled = was; }
            Assert.Greater(months, 12 * 10, "grew a while before the first square");
            var la = a.Settlement.Lots; var lb = b.Settlement.Lots;
            // every lot up to the first square's (a lot laid after it that same month may already line it)
            int upTo = la.FindIndex(l => l.kind == LotKind.ChurchSquare);
            Assert.GreaterOrEqual(upTo, 0, "the church square stands");
            Assert.Greater(lb.Count, upTo);
            for (int i = 0; i <= upTo; i++)
                Assert.AreEqual((la[i].kind, la[i].x, la[i].z, la[i].yaw), (lb[i].kind, lb[i].x, lb[i].z, lb[i].yaw), $"lot {i}");
        }
    }
}
