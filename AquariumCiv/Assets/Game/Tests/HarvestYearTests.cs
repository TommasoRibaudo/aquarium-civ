using System;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>#1013 (people-and-narrator B7; owner 2026-12-16: good and poor years): a village lives by its fields. Each summer's harvest
    /// is good or poor (the year's weather), the winter eats from what it stored, so a poor summer means a lean end of winter that the next
    /// growing months end. Watched over grown boxes, not forced.</summary>
    public class HarvestYearTests
    {
        [Category("Slow")]
        [Test]
        public void PoorSummersBringLeanWinters_NowAndThen_AndSpringEndsThem()
        {
            int boxesLean = 0;
            foreach (int seed in new[] { 1, 2, 3, 4, 5, 6 })
            {
                var cfg = new SimConfig { settle = true, moments = true };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                long end = -1; int months = 0, lean = 0, run = 0, longest = 0, leanAfterGood = 0;
                for (int g = 0; g < 12 * 200; g++)
                {
                    sim.Step();
                    sim.State.simHours = sim.State.month * sim.Config.StepHours;
                    if (sim.State.eraReady && sim.State.era < Era.Town) sim.AdvanceEra();
                    if (sim.State.era != Era.Town) continue;
                    if (end < 0) end = sim.State.month + 12L * 20;
                    if (sim.State.month >= end) break;
                    months++;
                    if (sim.LeanNow) { lean++; run++; longest = Math.Max(longest, run); if (!sim.PoorYear) leanAfterGood++; }
                    else run = 0;
                }
                TestContext.WriteLine($"seed {seed}: {lean} lean months of {months}, longest run {longest}, lean after a good summer {leanAfterGood}");
                Assert.Greater(months, 120, $"seed {seed}: a grown town");
                Assert.Less(lean, months / 4, $"seed {seed}: lean now and then, not the rule");
                Assert.LessOrEqual(longest, 5, $"seed {seed}: the growing months end a lean time");
                if (lean > 0) boxesLean++;
            }
            Assert.GreaterOrEqual(boxesLean, 3, "most grown towns know a lean winter in twenty years");
        }

        [Test]
        public void AGoodYearFillsTheStores_APoorOneHalf()
        {
            var cfg = new SimConfig { settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(3, cfg));
            sim.State.era = Era.Village;
            Assert.AreEqual(sim.PoorYear ? sim.FoodCap * SimCore.PoorYearStores : sim.FoodCap, sim.YearStores, 1e-3f);
            Assert.That(SimCore.PoorYearOdds, Is.InRange(0.1f, 0.4f), "poor years are the odd one out");
        }
    }
}
