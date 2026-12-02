using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #432 (animation-specs.md B19): the weir and the morning lift. Built only with a canal flowing out of the pond and placed fish (B16.e),
    /// in a village or a town, once per box, on the canal's mouth (an open lot: it claims no land, so nothing is ever built in the flood band
    /// for it and the canal and paths stay); the lift once a view day from view hour 7, its catch through the fishers' catch, so the pond's
    /// floor holds (#422); 1 in 3 mornings empty.
    /// </summary>
    public class WeirTests
    {
        /// <summary>A box with a pond in its hollow (the table raised), fish placed (a grown school) if asked, a canal dug from the pond if
        /// asked, as a village (or a camp).</summary>
        static SimCore Box(int seed, bool fish, bool canal, bool village = true)
        {
            var sim = LifeJarTests.World(seed);
            LifeJarTests.Meadow(sim, 0.3f);
            sim.DebugSetTable(sim.EcoGround.main.bottom + 0.08f);
            sim.DebugSkipSeasons(1);
            Assume.That(sim.EcoPondCells, Is.GreaterThan(10), $"seed {seed}: a pond");
            if (fish)
            {
                Assume.That(sim.DebugPlaceNearCamp(LifeSpecies.Fish), Is.GreaterThanOrEqualTo(0), "the fish placed");
                sim.State.eco.fish = System.Math.Max(sim.State.eco.fish, 12);
            }
            if (village) Assume.That(sim.ForceNextEra() && sim.State.era == Era.Village, "a village");
            if (canal) Assume.That(sim.DebugDigCanalFromPond(), Is.True, $"seed {seed}: a canal out of the pond");
            return sim;
        }

        static void Months(SimCore sim, int n) { for (int i = 0; i < n; i++) sim.Step(); }

        static int CanalCells(SiteMap map) { int n = 0; for (int c = 0; c < SiteMap.N; c++) if (map.Canal(c)) n++; return n; }

        [Test]
        public void NoWeir_WithoutACanal()
        {
            var sim = Box(7, true, false);
            Assert.IsFalse(sim.CanalFlows, "no canal dug");
            Months(sim, 12);
            Assert.IsFalse(sim.WeirStands, "no canal, no weir");
            Assert.IsNull(sim.Settlement.Weir());
            Assert.AreEqual(-1, sim.WeirLift(sim.State.month * 30), "no weir, no lift");
        }

        [Test]
        public void NoWeir_BeforeTheFishArePlaced_B16e()
        {
            var sim = Box(7, false, true);
            Assert.IsTrue(sim.CanalFlows);
            Assert.IsFalse(sim.FishingOpen, "no fish placed: no fishing of any kind");
            Months(sim, 12);
            Assert.IsFalse(sim.WeirStands, "no fish placed, no weir");
            Assert.AreEqual(0, sim.State.chronicle.Count(c => c.kind == "weir"));
        }

        [Test]
        public void NoWeir_InTheCamp()
        {
            var sim = Box(7, true, true, village: false);
            Assume.That(sim.State.era, Is.EqualTo(Era.Camp));
            Assert.IsFalse(sim.WeirDue, "the camp builds no weir");
            sim.Step();
            Assert.IsFalse(sim.WeirStands);
        }

        [Test]
        public void BuiltOnce_WhereTheCanalLeavesThePond_ClaimingNoLand()
        {
            foreach (int seed in new[] { 7, 11 })
            {
                var sim = Box(seed, true, true);
                var map = sim.Settlement.Map;
                int canal = CanalCells(map);
                Assert.IsTrue(sim.WeirDue, $"seed {seed}: due with a canal and fish in a village");
                Months(sim, 2);
                Assert.IsTrue(sim.WeirStands, $"seed {seed}: built");
                var l = sim.Settlement.Weir();
                Assert.IsNotNull(l, "on a lot of its own");
                Assert.IsTrue(l.open, "an open lot: it claims no cells");
                for (int c = 0; c < SiteMap.N; c++) Assert.AreNotEqual(l.id, map.lot[c], $"seed {seed}: the weir claims cell {c}");
                Assert.AreEqual(canal, CanalCells(map), "the canal still flows: no canal cell taken");
                // on the canal, a cell from the pond's water
                int cell = SiteMap.CellAt(l.x, l.z);
                Assert.IsTrue(map.Canal(cell) || map.pond[cell], $"seed {seed}: the weir stands in the water (cell {cell})");
                bool byPond = false;
                int i = SiteMap.I(cell), j = SiteMap.J(cell);
                for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++) if (map.pond[SiteMap.Index(i + di, j + dj)]) byPond = true;
                Assert.IsTrue(byPond, $"seed {seed}: where the canal leaves the pond");
                // its front points down the canal, its bank is dry
                l.Front(out float fx, out float fz);
                int downCell = SiteMap.CellAt(l.x + fx * 0.1f, l.z + fz * 0.1f), upCell = SiteMap.CellAt(l.x - fx * 0.1f, l.z - fz * 0.1f);
                Assert.IsTrue(map.Canal(downCell), $"seed {seed}: down the canal is canal");
                Assert.IsTrue(map.pond[upCell], $"seed {seed}: up the canal is the pond");
                Assert.IsFalse(map.Water(SiteMap.CellAt(l.doorX, l.doorZ)), $"seed {seed}: the bank is dry ground");
                Assert.IsFalse(map.Laid(cell) || map.tier[cell] >= PathNet.PathTier, "no path or bridge at the weir");
                Months(sim, 24);
                Assert.AreEqual(1, sim.Settlement.Lots.Count(x => x.kind == LotKind.Weir), "once per box");
                Assert.AreEqual(1, sim.State.chronicle.Count(c => c.kind == "weir"), "one history entry");
                string text = sim.State.chronicle.First(c => c.kind == "weir").text;
                foreach (var bad in new[] { "box", "glass", "tank", "aquarium" }) StringAssert.DoesNotContain(bad, text.ToLowerInvariant(), "closed-world writing");
                TestContext.WriteLine($"seed {seed}: the weir at ({l.x:0.00}, {l.z:0.00}), bank ({l.doorX:0.00}, {l.doorZ:0.00}): {text}");
            }
        }

        [Test]
        public void TheLift_OnceADay_FromViewHourSeven()
        {
            var sim = Box(7, true, true);
            Months(sim, 2);
            Assume.That(sim.WeirStands);
            long day = 1000;
            Assert.IsFalse(sim.WeirLiftDue(day, 6.9f), "not before 7");
            Assert.IsTrue(sim.WeirLiftDue(day, SimCore.WeirLiftFrom), "at 7");
            Assert.IsTrue(sim.WeirLiftDue(day, 7.6f));
            Assert.IsFalse(sim.WeirLiftDue(day, SimCore.WeirLiftUntil), "the morning only");
            Assert.IsFalse(sim.WeirLiftDue(day, 15f));
            Assert.AreEqual(7f, SimCore.WeirLiftFrom, "B19: view hour 7");
            int basket = sim.State.eco.fishBasket;
            int caught = sim.WeirLift(day);
            Assert.GreaterOrEqual(caught, 0);
            Assert.AreEqual(-1, sim.WeirLift(day), "once a day");
            Assert.IsFalse(sim.WeirLiftDue(day, 7.2f), "lifted today");
            Assert.IsTrue(sim.WeirLiftDue(day + 1, 7.2f), "again tomorrow");
            Assert.AreEqual(System.Math.Min(SimCore.FishBasketMax, basket + caught), sim.State.eco.fishBasket, "the catch goes to the fish basket");
            Assert.AreEqual(1, sim.WeirLifts);
            Assert.AreEqual(caught, sim.WeirFishCaught);
        }

        [Test]
        public void TheLift_TakesFromTheStock_AndNeverBelowTheFloor()
        {
            var sim = Box(11, true, true);
            Months(sim, 2);
            Assume.That(sim.WeirStands);
            int floor = (int)EcoModel.Floor(LifeSpecies.Fish);
            int before = sim.EcoFish, total = 0;
            long day = 500;
            for (int k = 0; k < 60; k++)
            {
                int c = sim.WeirLift(day + k);
                Assert.That(c, Is.InRange(0, SimCore.WeirFishMax));
                total += c;
                Assert.GreaterOrEqual(sim.EcoFish, floor, "never below the floor (#422)");
            }
            Assert.AreEqual(before - total, sim.EcoFish, "every fish from the stock");
            Assert.AreEqual(floor, sim.EcoFish, "sixty mornings empty the pond down to its floor, no further");
            for (int k = 60; k < 70; k++) Assert.AreEqual(0, sim.WeirLift(day + k), "at the floor the trap comes up empty");
            Assert.AreEqual(floor, sim.EcoFish);
        }

        [Test]
        public void TheLuck_OneInThreeEmpty_ElseOneToThree()
        {
            int empty = 0, n = 600;
            var seen = new int[SimCore.WeirFishMax + 1];
            for (long d = 0; d < n; d++)
            {
                int f = SimCore.WeirLiftPlan(4242, d);
                Assert.That(f, Is.InRange(0, SimCore.WeirFishMax));
                Assert.AreEqual(f, SimCore.WeirLiftPlan(4242, d), "hashed: the same each time");
                seen[f]++;
                if (f == 0) empty++;
            }
            Assert.That(empty / (float)n, Is.InRange(0.27f, 0.40f), "about 1 in 3 empty");
            for (int f = 1; f <= SimCore.WeirFishMax; f++) Assert.Greater(seen[f], 0, $"{f} fish sometimes");
        }

        [Test]
        public void TheCheat_DigsACanalAndPlacesFish_AndBuildsOnce()
        {
            var sim = Box(7, false, false);
            string r = sim.DebugWeirNow();
            TestContext.WriteLine(r);
            Assert.IsTrue(sim.WeirStands, r);
            Assert.IsTrue(sim.CanalFlows, "a canal dug for it");
            Assert.IsNotNull(sim.Settlement.Weir(), "standing on its lot");
            Assert.Greater(sim.EcoFish, (int)EcoModel.Floor(LifeSpecies.Fish), "fish to catch");
            Assert.IsFalse(sim.WeirBuildSeen, "its build plays");
            sim.AckWeirBuild();
            sim.DebugWeirNow();
            Assert.AreEqual(1, sim.State.chronicle.Count(c => c.kind == "weir"), "still once");
            Assert.IsFalse(sim.WeirBuildSeen, "the cheat replays the build");
        }

        /// <summary>The sign-off shots (2026-12-02): on seed 4242 the cheat dug no canal yet marked the weir standing with no lot, so the
        /// build and lift scenes could never be reached. Now it stands on its lot or, refusing, leaves nothing set.</summary>
        [TestCase(4242), TestCase(1234), TestCase(11), TestCase(3)]
        public void TheCheat_NeverLeavesAWeirWithoutItsLot(int seed)
        {
            var sim = Box(seed, false, false);
            string r = sim.DebugWeirNow();
            TestContext.WriteLine($"seed {seed}: {r}");
            if (sim.WeirStands) Assert.IsNotNull(sim.Settlement.Weir(), $"seed {seed}: standing, so on its lot ({r})");
            else Assert.AreEqual(0, sim.State.chronicle.Count(c => c.kind == "weir"), $"seed {seed}: refused, nothing told ({r})");
        }

        [Test]
        public void AWeirMarkedStandingWithNoLot_IsMendedOrUnset()
        {
            var sim = Box(7, true, false);
            Assume.That(sim.CanalFlows, Is.False);
            sim.State.eco.weirMonth = sim.State.month; // an old save from the cheat before the fix
            Months(sim, 1);
            Assert.IsTrue(!sim.WeirStands || sim.Settlement.Weir() != null, "no weir without its lot");
        }
    }
}