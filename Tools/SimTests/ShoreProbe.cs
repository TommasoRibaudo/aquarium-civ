using System;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    [Explicit("probe, #867")]
    public class ShoreProbe
    {
        [Test]
        public void SecondFisherStand()
        {
            var cfg = new SimConfig { ecology = true, settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(4242, cfg));
            sim.DebugSetTable(sim.EcoFloodLine);
            for (int n = 0; n < 4 && sim.EcoPondCells == 0; n++) sim.DebugSkipSeasons(1);
            for (int step = 0; step <= 3; step++)
            {
                if (step > 0) { sim.DebugSetTable(sim.State.eco.pondLevel + 0.05f); sim.DebugSkipSeasons(1); }
                for (int slot = 0; slot < 3; slot++)
                {
                    bool ok = PondShore.NearestShore(sim, -0.45f, 0.05f, slot, out float x, out float z, out float fx, out float fz);
                    TestContext.Progress.WriteLine($"step {step} pond {sim.EcoPondCells} slot {slot}: ok {ok} stand ({x:0.00},{z:0.00}) face ({fx:0.00},{fz:0.00}) dist {Math.Sqrt((x + 0.45) * (x + 0.45) + (z - 0.05) * (z - 0.05)):0.00}");
                }
            }
        }
    }
}
