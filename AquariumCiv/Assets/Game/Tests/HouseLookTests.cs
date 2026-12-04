using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using Terrain = AquariumCiv.Sim.Settle.Terrain; // not UnityEngine.Terrain

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #893 (#686 house looks, the sim side; research 24 §4.4-4.5; decisions 2026-12-04): every home carries a house set (A or C, the box's
    /// lean about 70/30), one of its era's two looks and the month it took it. The upgrade rule: built in the era's first look; the second
    /// once the era is 8 years old and the house 6 years in its look; nearest the green first; one a game year; at an era change a house
    /// keeps its look until its turn (then the new era's first look, never its second); the house next in line waits for the Keeper, but
    /// not for ever. Nothing here pins a float-derived number (Mono and CoreCLR towns differ): the rules are checked on whatever grows.
    /// </summary>
    public class HouseLookTests
    {
        static readonly int[] Seeds = { 7, 4242, 11 };

        static SimConfig Box() => new SimConfig { settle = true, buildingSlots = 20 };

        static void Month(SimCore sim)
        {
            sim.Step();
            sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        /// <summary>One grown box and what was seen on the way: every pick (the month a house became next in line), the homes' looks just before
        /// and just after each era change, and the problems the month-by-month checks found.</summary>
        sealed class Run
        {
            public SimCore sim;
            public readonly List<(long month, int lot)> picks = new List<(long, int)>();
            public readonly List<string> problems = new List<string>();
            public long villageAt = -1;
            public int keptAtEraChange, homesAtEraChange;
        }

        static readonly Dictionary<int, Run> Runs = new Dictionary<int, Run>();

        const int Years = 45;

        /// <summary>The box of <paramref name="seed"/> grown <see cref="Years"/> years (past the village's 8th year for these seeds). Each month
        /// checks the pick against every home that could have gone (none eligible nearer the green), and the era change against the looks
        /// before it.</summary>
        static Run Grow(int seed)
        {
            if (Runs.TryGetValue(seed, out var had)) return had;
            var r = new Run();
            var sim = r.sim = new SimCore(Box(), SimCore.NewWorld(seed, Box()));
            var st = sim.Settlement;
            for (int m = 0; m < Years * 12; m++)
            {
                int pendingBefore = st.State.lookPendingLot;
                sim.Step();
                sim.State.simHours = sim.State.month * sim.Config.StepHours;
                int p = st.State.lookPendingLot;
                if (p != 0 && p != pendingBefore)
                {
                    r.picks.Add((sim.State.month, p));
                    var picked = st.LotById(p);
                    float gx = st.GreenX, gz = st.GreenZ;
                    float pd = Terrain.Dist(picked.x, picked.z, gx, gz);
                    foreach (var l in st.Lots)
                    {
                        if (l.retired || l.lookMonth < 0 || l.id == p || !Encyclopedia.IsHome(l.kind)) continue;
                        if (!HouseLooks.Eligible(l.lookEra, l.look, l.lookMonth, sim.State.era, sim.State.eraStartMonth, sim.State.month)) continue;
                        float d = Terrain.Dist(l.x, l.z, gx, gz);
                        if (d < pd) r.problems.Add($"month {sim.State.month}: lot {p} picked at {pd:0.00} u but lot {l.id} could go at {d:0.00} u");
                        else if (d == pd && l.foundedMonth < picked.foundedMonth) r.problems.Add($"month {sim.State.month}: tie went to the newer house");
                    }
                }
                if (sim.State.eraReady)
                {
                    var homes = st.Lots.Where(l => l.lookMonth >= 0 && !l.retired).ToDictionary(l => l.id, l => (l.lookEra, l.look, l.houseSet));
                    sim.AdvanceEra();
                    if (sim.State.era == Era.Village) r.villageAt = sim.State.month;
                    foreach (var l in st.Lots)
                    {
                        if (!homes.TryGetValue(l.id, out var was)) continue;
                        r.homesAtEraChange++;
                        if (was == (l.lookEra, l.look, l.houseSet)) r.keptAtEraChange++;
                        else r.problems.Add($"lot {l.id} changed its look at the era moment");
                    }
                }
            }
            Runs[seed] = r;
            return r;
        }

        static SimCore Clone(SimCore sim) => new SimCore(sim.Config, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));

        static IEnumerable<Lot> HomesOf(Settlement st) => st.Lots.Where(l => !l.retired && Encyclopedia.IsHome(l.kind));

        // ---------------- the set ----------------
        [Test]
        public void TheLeanLandsAboutSeventyThirtyOverManySeeds()
        {
            int leanA = 0, favoured = 0, homes = 0;
            const int seeds = 400, lots = 40;
            for (int seed = 1; seed <= seeds; seed++)
            {
                var lean = HouseLooks.LeanOf(seed);
                if (lean == HouseSet.A) leanA++;
                for (int id = 1; id <= lots; id++) { homes++; if (HouseLooks.RollSet(seed, id, lean) == lean) favoured++; }
            }
            float share = favoured / (float)homes, aShare = leanA / (float)seeds;
            TestContext.WriteLine($"favoured {share:0.000}, boxes leaning A {aShare:0.000}");
            Assert.That(share, Is.InRange(0.66f, 0.74f), "about 70/30 [est]");
            Assert.That(aShare, Is.InRange(0.4f, 0.6f), "about half the boxes lean each way");
        }

        [Test]
        public void GrownBoxesMixBothSetsLeaningOneWay()
        {
            int favoured = 0, homes = 0;
            foreach (int seed in Seeds)
            {
                var st = Grow(seed).sim.Settlement;
                Assert.AreEqual(HouseLooks.LeanOf(seed), st.Lean, "the lean is the seed's, fixed at founding");
                foreach (var l in HomesOf(st))
                {
                    Assert.GreaterOrEqual(l.lookMonth, 0L, $"seed {seed}: home lot {l.id} has a look");
                    Assert.AreEqual(HouseLooks.RollSet(seed, l.id, st.Lean), l.houseSet, "the set rolled when built");
                    homes++;
                    if (l.houseSet == st.Lean) favoured++;
                }
                foreach (var l in st.Lots.Where(l => !Encyclopedia.IsHome(l.kind))) Assert.AreEqual(-1L, l.lookMonth, $"{l.kind} is not a home: no look");
            }
            float share = favoured / (float)homes;
            TestContext.WriteLine($"{homes} homes, {share:0.00} in their box's lean");
            Assert.That(share, Is.InRange(0.5f, 0.9f), "the lean shows in grown boxes, and so does the other set");
        }

        [Test]
        public void SetAndLookAreDeterministicPerSeed()
        {
            var a = Grow(7).sim;
            var b = new SimCore(Box(), SimCore.NewWorld(7, Box()));
            while (b.State.month < a.State.month) Month(b);
            string Looks(SimCore s) => string.Join(";", s.Settlement.Lots.Select(l => $"{l.id}:{l.houseSet}{l.lookEra}{l.look}@{l.lookMonth}"));
            Assert.AreEqual(Looks(a), Looks(b));
            Assert.AreEqual(JsonUtility.ToJson(new LookLog { looks = a.State.settle.houseLooks }), JsonUtility.ToJson(new LookLog { looks = b.State.settle.houseLooks }));
            Assert.AreEqual(a.State.settle.lookPendingLot, b.State.settle.lookPendingLot);
        }

        class LookLog { public List<HouseLookChange> looks; }

        // ---------------- the rule ----------------
        [Test]
        public void EligibilityAges()
        {
            const int Y = SimConfig.MonthsPerYear;
            long eraStart = 100;
            // the era's second look: era 8 years old and the house 6 years in its look
            Assert.IsTrue(HouseLooks.Eligible(Era.Village, 0, eraStart, Era.Village, eraStart, eraStart + 8 * Y));
            Assert.IsFalse(HouseLooks.Eligible(Era.Village, 0, eraStart, Era.Village, eraStart, eraStart + 8 * Y - 1), "the era is under 8 years");
            Assert.IsFalse(HouseLooks.Eligible(Era.Village, 0, eraStart + 3 * Y, Era.Village, eraStart, eraStart + 8 * Y), "the house is 5 years in its look");
            Assert.IsTrue(HouseLooks.Eligible(Era.Village, 0, eraStart + 3 * Y, Era.Village, eraStart, eraStart + 9 * Y));
            Assert.IsFalse(HouseLooks.Eligible(Era.Village, 1, 0, Era.Village, eraStart, eraStart + 50 * Y), "the era's second look is the last");
            // a house behind the era may go at once, and only to the era's first look
            Assert.IsTrue(HouseLooks.Eligible(Era.Village, 1, eraStart + 1, Era.Town, eraStart + 2, eraStart + 2));
            Assert.IsTrue(HouseLooks.NextLook(Era.Village, 1, Era.Town, out var e, out int look));
            Assert.AreEqual((Era.Town, 0), (e, look), "never straight to the new era's second look");
            Assert.IsTrue(HouseLooks.NextLook(Era.Camp, 0, Era.Town, out e, out look));
            Assert.AreEqual((Era.Town, 0), (e, look));
            Assert.IsTrue(HouseLooks.NextLook(Era.Town, 0, Era.Town, out e, out look));
            Assert.AreEqual((Era.Town, 1), (e, look));
        }

        [Test]
        public void TheHouseNextInLineIsTheNearestEligibleToTheGreen()
        {
            foreach (int seed in Seeds)
            {
                var r = Grow(seed);
                TestContext.WriteLine($"seed {seed}: village at {r.villageAt}, picks {string.Join(", ", r.picks.Select(p => $"{p.month}:{p.lot}"))}");
                Assert.IsEmpty(r.problems, $"seed {seed}: " + string.Join("; ", r.problems));
                Assert.Greater(r.picks.Count, 1, $"seed {seed}: houses take new looks");
            }
        }

        [Test]
        public void CentreFirstOnAControlledBox()
        {
            // Every home in the era's first look, all old enough: the turns go outward from the green, one a year.
            var sim = Clone(Grow(7).sim);
            var st = sim.Settlement;
            long now = sim.State.month;
            sim.State.eraStartMonth = now - 20 * 12;
            st.DebugAllHomesToLook(0);
            foreach (var l in HomesOf(st)) l.lookMonth = now - 10 * 12;
            st.State.lookLastPickMonth = -1;
            var order = HomesOf(st).OrderBy(l => Terrain.Dist(l.x, l.z, st.GreenX, st.GreenZ)).ThenBy(l => l.foundedMonth).ThenBy(l => l.id).Select(l => l.id).ToList();
            var got = new List<int>();
            for (int y = 0; y < 4; y++)
            {
                var next = st.NextInLine(false);
                Assert.NotNull(next);
                got.Add(next.id);
                st.DebugPendingNow();
                Assert.AreEqual(next.id, st.LookPending.id);
                Assert.IsTrue(st.CompletePendingLook());
                Assert.AreEqual(1, next.look);
            }
            Assert.AreEqual(order.Take(4).ToList(), got, "nearest the green first");
        }

        [Test]
        public void AtMostOneHouseANewLookEachGameYear()
        {
            foreach (int seed in Seeds)
            {
                var r = Grow(seed);
                var st = r.sim.Settlement;
                for (int i = 1; i < r.picks.Count; i++)
                    Assert.GreaterOrEqual(r.picks[i].month - r.picks[i - 1].month, 12L, $"seed {seed}: picks a year apart");
                // changes after the founding look (the founding entry is the first of each lot)
                var seen = new HashSet<int>();
                var perYear = new Dictionary<long, int>();
                foreach (var c in st.State.houseLooks)
                {
                    if (seen.Add(c.lot)) continue;
                    long y = c.month / 12;
                    perYear[y] = perYear.TryGetValue(y, out int n) ? n + 1 : 1;
                }
                Assert.IsTrue(perYear.Values.All(n => n <= 1), $"seed {seed}: one change a game year at most: {string.Join(", ", perYear.Where(p => p.Value > 1).Select(p => p.Key))}");
                Assert.Greater(perYear.Count, 0, $"seed {seed}: some house changed its look");
            }
        }

        [Test]
        public void AHouseKeepsItsLookAtTheEraChangeAndCatchesUpToTheFirstLook()
        {
            foreach (int seed in Seeds)
            {
                var r = Grow(seed);
                Assert.Greater(r.homesAtEraChange, 0, $"seed {seed}: homes stood at the era moment");
                Assert.AreEqual(r.homesAtEraChange, r.keptAtEraChange, $"seed {seed}: " + string.Join("; ", r.problems));
                var st = r.sim.Settlement;
                var last = new Dictionary<int, HouseLookChange>();
                foreach (var c in st.State.houseLooks)
                {
                    if (last.TryGetValue(c.lot, out var prev) && c.era > prev.era)
                        Assert.AreEqual(0, c.look, $"seed {seed}: lot {c.lot} went into {c.era}: its first look, never the second");
                    last[c.lot] = c;
                }
            }
        }

        [Test]
        public void RightAfterTheEraChangeTheCentreCatchesUpFirst()
        {
            // The first catch-up of the village is the home nearest the green among those still in the camp's look.
            foreach (int seed in Seeds)
            {
                var r = Grow(seed);
                if (r.villageAt < 0) continue;
                var st = r.sim.Settlement;
                var firstPick = r.picks.FirstOrDefault(p => p.month >= r.villageAt);
                Assert.AreNotEqual(0, firstPick.lot, $"seed {seed}: a house came next in line in the village");
                Assert.LessOrEqual(firstPick.month - r.villageAt, 12L, "within the year after the era moment");
                Assert.IsTrue(st.LookAt(firstPick.lot, firstPick.month - 1, out var was));
                Assert.AreEqual(Era.Camp, was.era, $"seed {seed}: the first village turn rebuilds a camp home");
            }
        }

        [Test]
        public void AnUnwatchedHouseTakesItsLookWithinTheWait()
        {
            foreach (int seed in Seeds)
            {
                var r = Grow(seed);
                var st = r.sim.Settlement;
                foreach (var (month, lot) in r.picks)
                {
                    bool done = st.State.houseLooks.Any(c => c.lot == lot && c.month >= month && c.month <= month + HouseLooks.PendingMaxMonths);
                    bool stillWaiting = st.State.lookPendingLot == lot && r.sim.State.month - month < HouseLooks.PendingMaxMonths;
                    Assert.IsTrue(done || stillWaiting, $"seed {seed}: lot {lot} picked at {month} took its look within {HouseLooks.PendingMaxMonths} months");
                }
            }
        }

        [Test]
        public void TheFirstChangeOfEachEraHasOneChronicleLine()
        {
            foreach (int seed in Seeds)
            {
                var r = Grow(seed);
                var lines = r.sim.State.chronicle.Where(e => e.kind == SimCore.HouseLookKind).ToList();
                Assert.Greater(lines.Count, 0, $"seed {seed}: the first new look of an era is told");
                Assert.AreEqual(lines.Count, lines.Select(e => e.id).Distinct().Count(), "one line per era");
                foreach (var e in lines)
                {
                    TestContext.WriteLine($"seed {seed} month {e.month}: {e.text}");
                    StringAssert.DoesNotContain("—", e.text); StringAssert.DoesNotContain("–", e.text);
                    Assert.LessOrEqual(e.text.Split(' ').Length, 30, "a card line is 30 words or fewer");
                }
            }
            Assert.AreEqual("Ada's family put a new roof on their hut, the first new roof in the village.", SimCore.HouseLookText("Ada", Era.Village, Era.Village, false));
            Assert.AreEqual("Ada's family took down their old tent and built a hut in its place.", SimCore.HouseLookText("Ada", Era.Camp, Era.Village, true));
            Assert.AreEqual("A family took down their old hut and built a house in its place.", SimCore.HouseLookText(null, Era.Village, Era.Town, true));
            Assert.AreEqual("The Miller family took down their old hut and built a house in its place.", SimCore.HouseLookText(null, Era.Village, Era.Town, true, "Miller"));
        }

        [Test]
        public void TheHistoryGivesTheLookAtAnyMonth()
        {
            var r = Grow(4242);
            var st = r.sim.Settlement;
            foreach (var l in HomesOf(st))
            {
                Assert.IsFalse(st.LookAt(l.id, l.foundedMonth - 1, out _), "not built yet");
                Assert.IsTrue(st.LookAt(l.id, l.foundedMonth, out var first));
                Assert.AreEqual(0, first.look, "built in the first look");
                Assert.IsTrue(st.LookAt(l.id, r.sim.State.month, out var now));
                Assert.AreEqual((l.houseSet, l.lookEra, l.look), (now.set, now.era, now.look), "the log ends on the lot's look");
            }
        }

        // ---------------- the save ----------------
        [Test]
        public void TheLooksSurviveASaveAndLoad()
        {
            var a = Clone(Grow(7).sim);
            var b = Clone(a);
            Assert.AreEqual(JsonUtility.ToJson(a.State), JsonUtility.ToJson(b.State));
            for (int m = 0; m < 30; m++) { Month(a); Month(b); }
            Assert.AreEqual(JsonUtility.ToJson(a.State.settle), JsonUtility.ToJson(b.State.settle), "the same looks and turns after the load");
        }

        [Test]
        public void AnOldSaveGetsItsSetsAndFirstLooksOnce()
        {
            var grown = Grow(11).sim;
            var old = JsonUtility.FromJson<SimState>(JsonUtility.ToJson(grown.State));
            var s = old.settle;
            s.version = 3; s.lean = -1; s.lookPendingLot = 0; s.lookPendingMonth = -1; s.lookLastPickMonth = -1; s.lookFirstEras = 0;
            s.houseLooks = new List<HouseLookChange>();
            foreach (var l in s.lots) { l.houseSet = HouseSet.A; l.look = 0; l.lookEra = Era.Camp; l.lookMonth = -1; }
            string json = JsonUtility.ToJson(old);
            var a = new SimCore(grown.Config, JsonUtility.FromJson<SimState>(json));
            var st = a.Settlement;
            Assert.AreEqual(SettleState.Version, a.State.settle.version);
            Assert.AreEqual(HouseLooks.LeanOf(11), st.Lean);
            int homes = 0;
            foreach (var l in a.State.settle.lots)
            {
                if (!Encyclopedia.IsHome(l.kind)) { Assert.AreEqual(-1L, l.lookMonth); continue; }
                homes++;
                Assert.AreEqual(HouseLooks.RollSet(11, l.id, st.Lean), l.houseSet);
                Assert.AreEqual(0, l.look);
                Assert.AreEqual(a.State.era, l.lookEra, "the look of the box's era, as drawn before #893");
                Assert.AreEqual(l.foundedMonth, l.lookMonth);
                Assert.IsTrue(st.LookAt(l.id, l.foundedMonth, out _));
            }
            Assert.Greater(homes, 0);
            var again = new SimCore(grown.Config, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(a.State)));
            _ = again.Settlement;
            Assert.AreEqual(JsonUtility.ToJson(a.State), JsonUtility.ToJson(again.State), "no second migration");
            var b = new SimCore(grown.Config, JsonUtility.FromJson<SimState>(json));
            _ = b.Settlement;
            Assert.AreEqual(JsonUtility.ToJson(a.State), JsonUtility.ToJson(b.State), "deterministic");
        }

        // ---------------- the economy ----------------
        [Test]
        [Category("Slow")] // two 45-year boxes
        public void TheLooksChangeNoEconomyNumber()
        {
            string Economy(bool on)
            {
                bool was = Settlement.HouseLooksEnabled;
                Settlement.HouseLooksEnabled = on;
                try
                {
                    var sim = new SimCore(Box(), SimCore.NewWorld(4242, Box()));
                    var rows = new List<string>();
                    for (int m = 0; m < Years * 12; m++)
                    {
                        Month(sim);
                        if (sim.State.month % 12 == 0)
                            rows.Add($"{sim.State.month} {sim.State.era} pop {sim.State.population} " + string.Join(",", sim.State.buildings.Select(x => x.type))
                                + " notables " + sim.State.notables.Count(n => n.alive));
                    }
                    if (on) Assert.Greater(sim.State.settle.houseLooks.Count(c => c.look == 1 || c.era > Era.Camp), 0, "looks changed in the run");
                    return string.Join("\n", rows);
                }
                finally { Settlement.HouseLooksEnabled = was; }
            }
            Assert.AreEqual(Economy(false), Economy(true));
        }

        // ---------------- the debug cheats ----------------
        [Test]
        public void TheDebugCheatsWork()
        {
            var sim = Clone(Grow(7).sim);
            var st = sim.Settlement;
            var era = sim.State.era;

            sim.DebugAllHomesToLook(1);
            Assert.IsTrue(HomesOf(st).All(l => l.lookEra == era && l.look == 1), "all to the second look");
            Assert.IsNull(st.LookPending);
            Assert.IsNull(st.NextInLine(true), "nothing left to upgrade");
            StringAssert.Contains("no house", sim.DebugHouseUpgradeNow());

            sim.DebugAllHomesToLook(0);
            Assert.IsTrue(HomesOf(st).All(l => l.lookEra == era && l.look == 0), "all to the first look");

            var next = st.NextInLine(true);
            sim.DebugHousePendingNow();
            Assert.AreEqual(next.id, st.LookPending.id, "next in line now");
            Assert.IsTrue(st.NextLookOf(next, out var toEra, out int toLook));
            Assert.AreEqual((era, 1), (toEra, toLook));
            sim.DebugHouseUpgradeNow();
            Assert.IsNull(st.LookPending, "the pending house took its look");
            Assert.AreEqual(1, next.look);
            var second = st.NextInLine(true);
            sim.DebugHouseUpgradeNow();
            Assert.AreEqual(1, second.look, "with nothing pending, the next in line upgrades at once");

            var lean = st.Lean;
            var sets = HomesOf(st).ToDictionary(l => l.id, l => l.houseSet);
            sim.DebugFlipHouseLean();
            Assert.AreEqual(HouseLooks.Other(lean), st.Lean);
            Assert.IsTrue(HomesOf(st).All(l => l.houseSet == HouseLooks.Other(sets[l.id])), "every home rolls again with the new lean");
            Assert.IsTrue(st.LookAt(next.id, sim.State.month, out var at));
            Assert.AreEqual(next.houseSet, at.set, "the log has the set change");

            var home = HomesOf(st).First();
            StringAssert.Contains("is set C", sim.DebugSetHouseSet(home.id, HouseSet.C));
            Assert.AreEqual(HouseSet.C, home.houseSet);
            sim.DebugSetHouseSet(home.id, HouseSet.A);
            Assert.AreEqual(HouseSet.A, home.houseSet);
            var notHome = st.Lots.First(l => !Encyclopedia.IsHome(l.kind));
            StringAssert.Contains("not a home", sim.DebugSetHouseSet(notHome.id, HouseSet.C));
        }
    }
}
