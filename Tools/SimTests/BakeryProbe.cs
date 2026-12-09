using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    [Explicit("probe: tester 2026-12-07, nobody at the living-land town's bakery")]
    public class BakeryProbe
    {
        static void Month(SimCore sim) { sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours; if (sim.State.eraReady) sim.AdvanceEra(); }

        static string Jobs(SimCore sim)
        {
            var s = sim.State;
            var alive = s.notables.Where(n => n.alive).ToList();
            var workers = alive.Where(n => n.age >= 16f && n.age < sim.Config.retireAge).ToList();
            var by = workers.GroupBy(n => n.job ?? "(none)").Select(g => $"{g.Key}x{g.Count()}");
            return $"era {s.era} pop {s.population} notables alive {alive.Count} workers {workers.Count} kids {alive.Count(n => n.age < 16f)}; bakery {sim.Count(BuildingType.Bakery)}; jobs: {string.Join(", ", by)}; open: {string.Join(", ", sim.OpenJobs())}";
        }

        [TestCase(7)]
        public void LivingLandStaged(int seed)
        {
            var cfg = new SimConfig { settle = true, moments = true, ecology = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            void Grow(int steps)
            {
                for (int i = 0; i < steps; i++)
                {
                    sim.State.population = System.Math.Max(sim.State.population, 26);
                    sim.State.wood = 2000f; sim.State.food = System.Math.Max(sim.State.food, 200f);
                    for (int y = 0; y < 3; y++) { sim.Advance(sim.Config.StepHours * SimConfig.MonthsPerYear); if (sim.State.eraReady) sim.AdvanceEra(); }
                }
            }
            sim.ForceNextEra(); Grow(5);
            TestContext.Progress.WriteLine("village: " + Jobs(sim));
            sim.ForceNextEra(); Grow(4);
            TestContext.Progress.WriteLine("town before bakery: " + Jobs(sim));
            if (sim.Count(BuildingType.Bakery) == 0) sim.DebugBuild(BuildingType.Bakery);
            TestContext.Progress.WriteLine("bakery raised: " + Jobs(sim));
            for (int m = 0; m < 1; m++) Month(sim);
            TestContext.Progress.WriteLine("1 month on: " + Jobs(sim));
            for (int m = 0; m < 36; m++) Month(sim);
            TestContext.Progress.WriteLine("3 years on: " + Jobs(sim));
            for (int m = 0; m < 120; m++) Month(sim);
            TestContext.Progress.WriteLine("13 years on: " + Jobs(sim));
        }

        [TestCase(7)]
        public void OldSliceTown(int seed)
        {
            var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            while (sim.State.era != Era.Town && sim.State.month < 140 * 12L) Month(sim);
            TestContext.Progress.WriteLine("town: " + Jobs(sim));
            while (sim.Count(BuildingType.Bakery) == 0 && sim.State.month < 200 * 12L) Month(sim);
            TestContext.Progress.WriteLine("bakery: " + Jobs(sim) + " month " + sim.State.month);
            for (int m = 0; m < 12; m++) Month(sim);
            TestContext.Progress.WriteLine("a year on: " + Jobs(sim));
        }
    }
}
