using System;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>#846: how many seeds and bushes a played box (the pacing lab's Active Keeper) earns per era, the player taking each as it
    /// comes (the pouch never caps). Explicit: dotnet test Tools/SimTests --filter SeedPaceLab</summary>
    [Explicit("lab, #846")]
    public class SeedPaceLab
    {
        [Test]
        public void SeedsEarnedByEra()
        {
            foreach (int seed in PacingLab.Seeds)
            {
                int[] seeds = new int[3], bushes = new int[3]; int[] eraYear = { 0, -1, -1 }; int pop = 0;
                PacingLab.Run(Habit.Active, seed, null, 80, false, sim =>
                {
                    int e = Math.Min(2, (int)sim.State.era); if (eraYear[e] < 0) eraYear[e] = (int)(sim.State.month / 12);
                    int s = sim.SeedsInPouch, b = sim.BushesInPouch;
                    if (s > 0 || b > 0) { seeds[e] += s; bushes[e] += b; sim.DebugTakeFromPouch(s, b); }
                    pop = sim.State.population;
                });
                TestContext.Progress.WriteLine($"seed {seed,2}: village y{eraYear[1]}, town y{eraYear[2]} | seeds camp {seeds[0]}, village {seeds[1]}, town {seeds[2]} | bushes {bushes[0]}/{bushes[1]}/{bushes[2]} | pop at y80 {pop}");
            }
        }
    }
}
