using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #431 (animation-specs.md B18; decisions.md 2026-11-07 "tame only what's needed"): the village's duck pen and fish pond. Never more
    /// than two, each once; only for species the Keeper placed; the duck pen first; a small village builds one, a grown village both;
    /// never below the flood line; the pen's eggs replace the wild-nest gather; the fish pond keeps the pond's floor; old saves load
    /// with none and build them only by the normal rule.
    /// </summary>
    public class PensTests
    {
        /// <summary>A box with a pond in its hollow (the table raised), the camp's rungs, the species asked for placed, as a village of
        /// <paramref name="pop"/> people.</summary>
        static SimCore Village(int seed, bool ducks, bool fish, int pop, bool village = true)
        {
            var sim = LifeJarTests.World(seed);
            LifeJarTests.Meadow(sim, 0.3f);
            sim.DebugSetTable(sim.EcoGround.main.bottom + 0.08f);
            sim.DebugSkipSeasons(1);
            Assume.That(sim.EcoPondCells, Is.GreaterThan(10), $"seed {seed}: a pond");
            if (ducks) Assume.That(sim.DebugPlaceNearCamp(LifeSpecies.Ducks), Is.GreaterThanOrEqualTo(0), "the ducks placed");
            if (fish) Assume.That(sim.DebugPlaceNearCamp(LifeSpecies.Fish), Is.GreaterThanOrEqualTo(0), "the fish placed");
            if (fish) sim.State.eco.fish = System.Math.Max(sim.State.eco.fish, 9); // a grown school: the pond can spare 4
            if (village) Assume.That(sim.ForceNextEra() && sim.State.era == Era.Village, "a village");
            sim.State.population = pop;
            return sim;
        }

        static void Months(SimCore sim, int n, System.Action each = null)
        {
            for (int i = 0; i < n; i++)
            {
                int keep = sim.State.population;
                sim.Step();
                sim.State.population = keep; // the rule under test reads the size; births and deaths aside
                each?.Invoke();
            }
        }

        static List<int> CellsOf(Lot l)
        {
            var cells = new List<int>();
            SiteMap.RectCells(l.x, l.z, l.yaw, l.w, l.d, 0f, cells);
            return cells;
        }

        [Test]
        public void Slots_NoneBeforeTheVillage_OneInASmallVillage_TwoInAGrownVillageOrATown()
        {
            Assert.AreEqual(0, SimCore.PenSlots(Era.Camp, 40));
            Assert.AreEqual(1, SimCore.PenSlots(Era.Village, 10));
            Assert.AreEqual(1, SimCore.PenSlots(Era.Village, SimCore.GrownVillagePop - 1));
            Assert.AreEqual(2, SimCore.PenSlots(Era.Village, SimCore.GrownVillagePop));
            Assert.AreEqual(2, SimCore.PenSlots(Era.Town, 22));
            Assert.AreEqual(2, SimCore.PenSlots(Era.Town, 400), "never more than two");
        }

        [Test]
        public void ASmallVillageBuildsTheDuckPen_AGrownOneThenTheFishPond_NeverMoreThanTwo()
        {
            foreach (int seed in new[] { 7, 11 })
            {
                var sim = Village(seed, true, true, 12);
                int most = 0;
                Months(sim, 6, () => most = System.Math.Max(most, sim.PensBuilt));
                Assert.IsTrue(sim.DuckPenStands, $"seed {seed}: the small village keeps its ducks first");
                Assert.IsFalse(sim.FishPondStands, $"seed {seed}: a small village builds one");
                Assert.IsNotNull(sim.Settlement.DuckPen(), "on a lot of its own");
                sim.State.population = SimCore.GrownVillagePop + 2;
                Months(sim, 6, () => most = System.Math.Max(most, sim.PensBuilt));
                Assert.IsTrue(sim.FishPondStands, $"seed {seed}: the grown village digs the fish pond");
                Assert.Less(sim.DuckPenMonth, sim.FishPondMonth, "the duck pen first");
                Assert.IsTrue(sim.ForceNextEra(), "a town");
                Months(sim, 24, () => most = System.Math.Max(most, sim.PensBuilt));
                Assert.AreEqual(2, most, "never more than two");
                Assert.AreEqual(1, sim.Settlement.Lots.Count(l => l.kind == LotKind.DuckPen), "one duck pen");
                Assert.AreEqual(1, sim.Settlement.Lots.Count(l => l.kind == LotKind.FishPond), "one fish pond");
                Assert.AreEqual(1, sim.State.chronicle.Count(c => c.kind == "duck_pen"), "one history entry each");
                Assert.AreEqual(1, sim.State.chronicle.Count(c => c.kind == "fish_pond"));
                TestContext.WriteLine($"seed {seed}: pen at month {sim.DuckPenMonth}, pond at {sim.FishPondMonth}: {sim.State.chronicle.Last(c => c.kind == "duck_pen").text}");
            }
        }

        [Test]
        public void OnlyForPlacedSpecies_NoDucksMeansNoPen_AndTheFishPondMayComeFirst()
        {
            var fishOnly = Village(7, false, true, 12);
            Months(fishOnly, 6);
            Assert.IsFalse(fishOnly.DuckPenStands, "no ducks placed: no duck pen");
            Assert.IsTrue(fishOnly.FishPondStands, "the fish pond takes the small village's one place");
            fishOnly.State.population = 30;
            Months(fishOnly, 12);
            Assert.IsFalse(fishOnly.DuckPenStands, "still no pen, however big");

            var none = Village(7, false, false, 30);
            Months(none, 24);
            Assert.AreEqual(0, none.PensBuilt, "nothing placed, nothing tamed");
            Assert.IsNull(none.NextPen());

            var camp = Village(7, true, true, 40, village: false);
            Months(camp, 12);
            Assert.AreEqual(0, camp.PensBuilt, "the camp builds none");
        }

        [Test]
        public void TheFishPondWaitsForTheDuckPen_WhenTheDucksAreThere()
        {
            var sim = Village(7, true, true, 30);
            Assert.AreEqual(LotKind.DuckPen, sim.NextPen(), "the duck pen first, even with room for both");
            sim.DuckPenBuilt = true; // stands
            Assert.AreEqual(LotKind.FishPond, sim.NextPen());
        }

        [Test]
        public void NeitherIsEverBelowTheFloodLine_NorInTheWater_AndBothSitByTheShore()
        {
            foreach (int seed in new[] { 7, 11, 3 })
            {
                var sim = Village(seed, true, true, 20);
                Months(sim, 8);
                var map = sim.Settlement.Map;
                foreach (var l in new[] { sim.Settlement.DuckPen(), sim.Settlement.FishPondLot() })
                {
                    Assert.IsNotNull(l, $"seed {seed}: both stand");
                    float nearest = 99f;
                    foreach (int c in CellsOf(l))
                    {
                        Assert.IsFalse(map.noBuild != null && map.noBuild[c], $"seed {seed}: {l.kind} cell {c} is below the flood line");
                        Assert.IsFalse(map.Water(c), $"seed {seed}: {l.kind} cell {c} is water");
                        Assert.AreEqual(l.id, map.lot[c], $"seed {seed}: {l.kind} claims its cells");
                    }
                    for (int c = 0; c < SiteMap.N; c++)
                        if (map.Water(c) || map.noBuild != null && map.noBuild[c])
                            nearest = System.Math.Min(nearest, SiteMap.RectGap(l.x, l.z, l.yaw, l.w, l.d, SiteMap.CXc(c), SiteMap.CZc(c), 0f, SiteMap.Cell, SiteMap.Cell));
                    Assert.Less(nearest, 0.15f, $"seed {seed}: {l.kind} is on the shore's rim");
                    TestContext.WriteLine($"seed {seed}: {l.kind} at ({l.x:0.00}, {l.z:0.00}) yaw {l.yaw:0}, {nearest:0.000} u from the flood line");
                }
            }
        }

        [Test]
        public void ThePensEggsReplaceTheReeds_OneADay_AndTheWildNestsAreLeftAlone()
        {
            var sim = Village(7, true, true, 12);
            Assume.That(sim.DebugEggsNow(), Is.GreaterThan(0), "eggs in the wild nests");
            var planner = new LifePlanner(sim);
            int wildDays = 0;
            for (long d = 0; d < 40; d++) wildDays += planner.EggGathersOn(d).Count;
            Assume.That(wildDays, Is.GreaterThan(0), "before the pen, someone wades to the reeds");
            Months(sim, 4);
            Assume.That(sim.DuckPenStands, "the pen stands");
            sim.DebugEggsNow();
            int wildEggs = sim.EcoDuckEggs;
            planner.Invalidate();
            int pen = 0;
            for (long d = 100; d < 140; d++)
            {
                Assert.IsEmpty(planner.EggGathersOn(d), "nobody wades to the wild nests once the pen stands");
                var duties = planner.PenDutiesOn(d);
                Assert.AreEqual(1, duties.Count(p => !p.herd), "the keeper's round every day");
                Assert.AreEqual(1, duties.Count(p => p.herd), "the herding every evening");
                var herd = duties.First(p => p.herd);
                Assert.Greater(herd.start, 17f, "the ducks are walked in at evening");
                var settled = new List<PenDutyPlan>();
                planner.ResolvePenDuties(new ViewTime(d, 23.5f), settled);
                pen += settled.Count(p => p.egg);
                planner.ResolvePenDuties(new ViewTime(d, 23.9f));
                Assert.IsFalse(sim.TakePenEgg(d), "one egg a day");
            }
            Assert.AreEqual(40, pen, "an egg from the pen each day");
            Assert.AreEqual(wildEggs, sim.EcoDuckEggs, "the wild nests are untouched");
            Assert.AreEqual(40, sim.State.eco.penEggsTaken);
        }

        [Test]
        public void TheFishPond_TakesOnlyThePondsSpare_AndIsNeverScoopedBelowItsFloor()
        {
            var sim = Village(11, false, true, 12);
            int floor = (int)EcoModel.Floor(LifeSpecies.Fish);
            sim.State.eco.fish = floor + 2; // only 2 to spare: the pond waits
            Months(sim, 2);
            Assert.IsFalse(sim.FishPondStands, "waits until the pond can spare 3");
            sim.State.eco.fish = floor + 6;
            Months(sim, 2);
            Assert.IsTrue(sim.FishPondStands);
            Assert.That(sim.PondFish, Is.InRange(SimCore.PondFishMin, SimCore.PondFishMove + 1), "3-4 fish carried over (a season's growth aside)");
            Assert.GreaterOrEqual(sim.EcoFish, floor, "the pond keeps its floor");
            int basket = sim.FishInBasket, scooped = 0;
            for (long d = 0; d < 30; d++) if (sim.ScoopPondFish(d)) scooped++;
            Assert.AreEqual(SimCore.PondFishFloor, sim.PondFish, "scooped down to its floor and no further");
            Assert.AreEqual(basket + scooped, sim.FishInBasket, "each scoop lands in the fish basket");
            Assert.IsFalse(sim.ScoopPondFish(31));
        }

        [Test]
        public void AnOldSave_LoadsWithNone_AndBuildsThemOnlyByTheRule()
        {
            var sim = Village(7, true, true, 12);
            var json = UnityEngine.JsonUtility.ToJson(sim.State);
            foreach (var f in new[] { "fishPond", "duckPenMonth", "fishPondMonth", "penEggDay", "pondScoopDay", "penRetryMonth", "pondFish", "penKeeper", "penEggsTaken", "pondFishScooped", "pensBuiltSeen" })
                json = System.Text.RegularExpressions.Regex.Replace(json, "\"" + f + "\":-?[0-9a-z.]+,?", "");
            var st = UnityEngine.JsonUtility.FromJson<SimState>(json);
            var loaded = new SimCore(sim.Config, st);
            Assert.IsFalse(loaded.DuckPenStands); Assert.IsFalse(loaded.FishPondStands);
            Assert.AreEqual(-1, loaded.DuckPenMonth); Assert.AreEqual(-1, loaded.PenKeeperId);
            int lots = loaded.Settlement.Lots.Count;
            Assert.AreEqual(0, loaded.Settlement.Lots.Count(l => l.kind == LotKind.DuckPen || l.kind == LotKind.FishPond), "no migration adds them");
            Months(loaded, 3);
            Assert.IsTrue(loaded.DuckPenStands, "the normal monthly rule builds the pen for a village that qualifies");
            Assert.GreaterOrEqual(loaded.Settlement.Lots.Count, lots + 1);
        }

        [Test]
        public void TheCheats_BuildEachOnce_AndExposeThePensGateAndRing()
        {
            var sim = Village(7, false, false, 5, village: false);
            StringAssert.StartsWith("the duck pen", sim.DebugDuckPenNow());
            Assert.IsTrue(sim.DuckPenStands);
            Assert.AreEqual("the duck pen stands already", sim.DebugDuckPenNow());
            StringAssert.StartsWith("the fish pond", sim.DebugFishPondNow());
            Assert.IsTrue(sim.FishPondStands);
            Assert.AreEqual(2, sim.PensBuilt);
            var pen = sim.Settlement.DuckPen();
            Assert.IsNotNull(pen);
            Settlement.PenGate(pen, out float gx, out float gz);
            Assert.AreEqual(Settlement.PenRingRadius, Terrain.Dist(gx, gz, pen.x, pen.z), 1e-4f, "the gate is on the stake ring");
            Assert.IsFalse(sim.PenBuildSeen(LotKind.DuckPen), "the build scene waits for the view");
            sim.AckPenBuild(LotKind.DuckPen);
            Assert.IsTrue(sim.PenBuildSeen(LotKind.DuckPen));
        }
    }
}
