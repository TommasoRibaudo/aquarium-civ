using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#429: the fish bite slower near the floor (<see cref="FishBites"/>, <see cref="SimCore.FishBiteRate"/> wired into the line and the
    /// spear), the camp spears some of its fishing blocks (B16.b: with a fish stock only, never in winter, the camp's only), and the hang beat
    /// at the rack ends in the fan of the smoke (B16.c).</summary>
    public class FishSpearTests
    {
        [Test]
        public void BitesComeAtTheRate_AllAtAFullPond_NoneAtTheFloor()
        {
            int all = 0, low = 0, none = 0, n = 4000;
            for (int g = 0; g < n; g++)
            {
                int key = 17 + g % 7;
                if (FishBites.Bites(key, g, 1f)) all++;
                if (FishBites.Bites(key, g, 0.25f)) { low++; Assert.IsTrue(FishBites.Bites(key, g, 0.6f), "a bite at a low rate bites at a higher one"); }
                if (FishBites.Bites(key, g, 0f)) none++;
            }
            Assert.AreEqual(n, all, "a full pond: every bite tug bites (the line as before #429)");
            Assert.AreEqual(0, none, "at the floor nothing bites");
            Assert.That(low / (float)n, Is.InRange(0.21f, 0.29f), "a quarter of the bites at a rate of 0.25");
        }

        [Test]
        public void SpearHitsOneInThree_FewerNearTheFloor_NoneAtIt()
        {
            int full = 0, low = 0, none = 0, n = 6000;
            for (int k = 0; k < n; k++)
            {
                if (FishBites.SpearHits(400 + k % 11, k, 1f)) full++;
                if (FishBites.SpearHits(400 + k % 11, k, 0.3f)) low++;
                if (FishBites.SpearHits(400 + k % 11, k, 0f)) none++;
            }
            Assert.That(full / (float)n, Is.InRange(0.30f, 0.37f), "one strike in three hits at a full pond");
            Assert.That(low / (float)n, Is.InRange(0.07f, 0.13f), "fewer near the floor");
            Assert.AreEqual(0, none, "none at the floor: the catch respects it");
        }

        [Test]
        public void TheRateFallsAsTheCatchTakesTheStock_AndTheSpearStopsAtTheFloor()
        {
            var sim = FishChainTests.FishingCamp();
            float was = FishBites.Rate(sim);
            Assert.Greater(was, 0f, "fish above the floor bite");
            int caught = 0;
            while (sim.FishCatch()) { caught++; Assert.LessOrEqual(FishBites.Rate(sim), was + 1e-4f, "never faster as the stock falls"); was = FishBites.Rate(sim); }
            Assert.Greater(caught, 0);
            Assert.AreEqual(0f, FishBites.Rate(sim), "at the floor");
            for (int k = 0; k < 50; k++) Assert.IsFalse(FishBites.SpearHits(400, k, FishBites.Rate(sim)), "no spear hits at the floor");
            Assert.AreEqual(1f, FishBites.Rate(null), "no sim: the old pond");
        }

        [Test]
        public void TheCampSpearsSomeBlocks_OnlyWithFish_NeverInWinter()
        {
            var sim = FishChainTests.FishingCamp();
            var planner = LifePlanner.Wired(sim);
            int spear = 0, rod = 0;
            for (long d = 0; d < 30; d++)
                foreach (var who in planner.People)
                    foreach (var a in FishChainTests.Day(planner, who, d).Where(a => a.kind == ActivityKind.Fish))
                    {
                        if (a.prop == Prop.Spear) { spear++; Assert.AreEqual(PlaceKind.Pond, a.place.kind, "the spear is the pond's"); Assert.AreNotEqual(Season.Winter, planner.SeasonOn(d)); }
                        else if (a.prop == Prop.Rod) rod++;
                    }
            TestContext.WriteLine($"{spear} spear blocks, {rod} rod blocks in 30 days");
            Assert.Greater(spear, 0, "the camp spears in the shallows");
            Assert.Greater(rod, spear, "the line stays the most of the fishing");

            planner.ForcedSeason = Season.Winter;
            for (long d = 0; d < 20; d++)
                foreach (var who in planner.People)
                    Assert.IsFalse(FishChainTests.Day(planner, who, d).Any(a => a.kind == ActivityKind.Fish && a.prop == Prop.Spear), "no spearing in winter");
        }

        [Test]
        public void NoSpearingBeforeTheFishArePlaced()
        {
            var cfg = new SimConfig { ecology = true, settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(5, cfg));
            Assert.IsFalse(sim.FishingOpen);
            var planner = LifePlanner.Wired(sim);
            for (long d = 0; d < 20; d++)
                foreach (var who in planner.People)
                    Assert.IsFalse(FishChainTests.Day(planner, who, d).Any(a => a.kind == ActivityKind.Fish), "B16.e: no fishing of any kind before fish are placed");
            Assert.AreEqual(-1, planner.DebugSpearNow(new ViewTime(1, 9f)), "the cheat waits for the fish too");
        }

        [Test]
        public void TheSpearCheatSendsOneSpearer()
        {
            var sim = FishChainTests.FishingCamp();
            var planner = LifePlanner.Wired(sim);
            var now = new ViewTime(2, 9f);
            Assert.AreEqual(1, planner.DebugSpearNow(now));
            var keys = planner.DebugFisherKeys.ToList();
            Assert.AreEqual(1, keys.Count);
            Assert.IsTrue(planner.DebugSpears(keys[0]));
            var who = planner.People.First(p => p.Key == keys[0]);
            var a = planner.Plan(who, new ViewTime(2, 9.2f));
            Assert.AreEqual(ActivityKind.Fish, a.kind);
            Assert.AreEqual(Prop.Spear, a.prop);
        }

        /// <summary>polish-p9 Pass 4 (#429, live: the cheat's spearer "waded" on dry sand 0.27 u from the camp fire; the pond place resolved by a
        /// stray wet cell there). The spear's stand is on the main water, 0.6 u off the fire, and the wade point is over water (its cell and the
        /// next one out) whatever wet cell lies by the fire; the cheat sends nobody (and says why) when there is no such water.</summary>
        [Test]
        public void TheSpearStandsAtTheMainWatersEdge_NeverByTheFire_TheCheatRefusesWithoutIt()
        {
            var sim = FishChainTests.FishingCamp();
            var planner = LifePlanner.Wired(sim);
            Assert.IsTrue(planner.FirePoint(out float fx, out float fz));
            // a stray wet cell right by the fire (a hollow the table wetted)
            int stray = SiteMap.CellAt(fx + 0.25f, fz);
            sim.State.eco.cover[stray] = (byte)EcoCover.Water;
            Assert.IsTrue(PondShore.NearestShore(sim, SiteMap.CXc(stray), SiteMap.CZc(stray), 0, out float nx, out float nz, out _, out _));
            TestContext.WriteLine($"the old stand from the stray cell: {Terrain.Dist(nx, nz, fx, fz):0.00} u from the fire");
            var main = PondShore.MainWater(sim);
            Assert.IsFalse(main[stray], "the stray cell is not the main water");
            for (int slot = 0; slot < 3; slot++)
            {
                Assert.IsTrue(PondShore.SpearShore(sim, SiteMap.CXc(stray), SiteMap.CZc(stray), slot, fx, fz, out float sx, out float sz, out float wx, out float wz), $"slot {slot}: a spearing stand");
                Assert.GreaterOrEqual(Terrain.Dist(sx, sz, fx, fz), PondShore.SpearFireClear, $"slot {slot}: never by the fire");
                Assert.AreNotEqual(EcoCover.Water, sim.EcoCoverAt(SiteMap.CellAt(sx, sz)), $"slot {slot}: the stand is on the bank");
                // the wade point (SpearWadeIn out toward the water) is over the main water
                float dx = wx - sx, dz = wz - sz, dl = (float)System.Math.Sqrt(dx * dx + dz * dz);
                float ux = sx + dx / dl * PondShore.SpearWadeIn, uz = sz + dz / dl * PondShore.SpearWadeIn;
                Assert.IsTrue(main[SiteMap.CellAt(ux, uz)], $"slot {slot}: the wade point is in the main water");
                Assert.GreaterOrEqual(Terrain.Dist(ux, uz, fx, fz), PondShore.SpearFireClear, $"slot {slot}: the wade point too");
                Assert.IsTrue(planner.SpearSpot(slot, out float px, out float pz, out _, out _));
                Assert.GreaterOrEqual(Terrain.Dist(px, pz, fx, fz), PondShore.SpearFireClear, $"slot {slot}: the planner's spot (the view's)");
            }
            // no main water left (only the stray cell, by the fire): no spearing planned, and the cheat refuses with a reason
            for (int c = 0; c < SiteMap.N; c++) if (main[c]) sim.State.eco.cover[c] = (byte)EcoCover.Bare;
            var planner2 = LifePlanner.Wired(sim);
            Assert.IsFalse(planner2.SpearSpot(0, out _, out _, out _, out _), "the stray cell by the fire is no place to spear");
            Assert.AreEqual(-1, planner2.DebugSpearNow(new ViewTime(2, 9f)));
            StringAssert.Contains("shallows", planner2.DebugSpearWhy);
            for (long d = 0; d < 10; d++)
                foreach (var who in planner2.People)
                    Assert.IsFalse(FishChainTests.Day(planner2, who, d).Any(a => a.kind == ActivityKind.Fish && a.prop == Prop.Spear), "no spearing without water fit for it");
        }

        /// <summary>polish-p9 Pass 5 (#429, live: camp, EcoDebug.Table(0.3), ducks and fish, "Spear a fish now" refused "no shallows to spear in"
        /// on a 424-cell pond). The box built as the live one: the table raised 0.3 over the flood line, a season on, ducks and fish placed.</summary>
        internal static SimCore TablePondCamp(int seed)
        {
            var cfg = new SimConfig { ecology = true, settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            sim.DebugSetTable(sim.EcoFloodLine + 0.3f);
            sim.DebugSkipSeasons(1);
            Assert.GreaterOrEqual(sim.DebugPlaceNearCamp(LifeSpecies.Ducks), 0);
            Assert.GreaterOrEqual(sim.DebugPlaceNearCamp(LifeSpecies.Fish), 0);
            Assert.Greater(sim.EcoPondCells, 100, "the table's pond");
            return sim;
        }

        [TestCase(4242)]
        public void OnATablePond_TheSpearerWadesTheShallows_KneeDeep_AwayFromFireAndGlass(int seed)
        {
            var sim = TablePondCamp(seed);
            var planner = LifePlanner.Wired(sim);
            Assert.IsTrue(planner.FirePoint(out float fx, out float fz));
            var land = sim.EcoGround; float level = sim.EcoPondLevel; var main = PondShore.MainWater(sim);
            int deep = 0; for (int c = 0; c < SiteMap.N; c++) if (sim.EcoCoverAt(c) == EcoCover.Water && (!land.InBasin(c) || System.MathF.Min(level, land.fill[c]) - land.height[c] >= PondShore.SpearDepth)) deep++;
            TestContext.WriteLine($"seed {seed}: pond {sim.EcoPondCells} cells, {deep} deep enough, fire ({fx:0.00},{fz:0.00})");
            Assert.AreEqual(1, planner.DebugSpearNow(new ViewTime(2, 9f)), planner.DebugSpearWhy);
            for (int slot = 0; slot < 3; slot++)
            {
                Assert.IsTrue(planner.SpearSpot(slot, out float sx, out float sz, out float wx, out float wz), $"slot {slot}");
                float dx = wx - sx, dz = wz - sz, dl = (float)System.Math.Sqrt(dx * dx + dz * dz);
                float ux = sx + dx / dl * PondShore.SpearWadeIn, uz = sz + dz / dl * PondShore.SpearWadeIn;
                int uc = SiteMap.CellAt(ux, uz);
                float depth = level - land.height[uc];
                float fdx = ux + dx / dl * SiteMap.Cell, fdz = uz + dz / dl * SiteMap.Cell; int fc = SiteMap.CellAt(fdx, fdz);
                float faced = level - land.height[fc];
                TestContext.WriteLine($"  slot {slot}: stand ({sx:0.00},{sz:0.00}) wade ({ux:0.00},{uz:0.00}) depth {depth:0.000}, faced {faced:0.000}, fire {Terrain.Dist(ux, uz, fx, fz):0.00}");
                Assert.AreNotEqual(EcoCover.Water, sim.EcoCoverAt(SiteMap.CellAt(sx, sz)), $"slot {slot}: the stand is on the bank");
                Assert.IsTrue(main[uc], $"slot {slot}: wading in the main water");
                Assert.Greater(depth, 0f, $"slot {slot}: the wade point is under the water");
                Assert.LessOrEqual(depth, PondShore.SpearMaxDepth, $"slot {slot}: knee-deep shallows, not the deep middle");
                Assert.IsTrue(main[fc], $"slot {slot}: facing the pond");
                Assert.GreaterOrEqual(faced, PondShore.SpearDepth, $"slot {slot}: facing water deep enough for fish");
                Assert.GreaterOrEqual(faced, depth - 1e-4f, $"slot {slot}: facing the deeper water");
                Assert.GreaterOrEqual(Terrain.Dist(sx, sz, fx, fz), PondShore.SpearFireClear, $"slot {slot}: the stand off the fire");
                Assert.GreaterOrEqual(Terrain.Dist(ux, uz, fx, fz), PondShore.SpearFireClear, $"slot {slot}: the wade point off the fire");
                Assert.IsTrue(Terrain.InBox(sx, sz, PondShore.SpearGlassClear) && Terrain.InBox(ux, uz, PondShore.SpearGlassClear), $"slot {slot}: not against the glass");
            }
            // the planner plans spearing on this pond (the cheat's way and the day's)
            int spear = 0;
            for (long d = 0; d < 30; d++)
                foreach (var who in planner.People)
                    spear += FishChainTests.Day(planner, who, d).Count(a => a.kind == ActivityKind.Fish && a.prop == Prop.Spear);
            Assert.Greater(spear, 0, "the camp spears on the table's pond");
        }

        [Test]
        public void TheHangBeatHangsTheFishThenFans()
        {
            Assert.AreEqual(FishRackSpot.HangSeconds + FishRackSpot.FanSeconds, LifePlanner.HangBlockSeconds, 1e-4f);
            for (int n = 1; n <= 6; n++)
            {
                Assert.AreEqual(n, FishRackSpot.HungBy(n, FishRackSpot.HangShare), "every fish is up before the fan");
                for (int i = 0; i < n; i++)
                    Assert.AreEqual((0.15f + 0.8f * (i + 1f) / n) * FishRackSpot.HangSeconds, FishRackSpot.HangFraction(i, n) * LifePlanner.HangBlockSeconds, 1e-3f, "the fish go up at the same seconds as before the fan");
            }
        }
    }
}
