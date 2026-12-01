using System.Linq;
using AquariumCiv.Sim;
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
