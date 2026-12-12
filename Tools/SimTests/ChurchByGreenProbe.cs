using System;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>#979 probe: grows boxes to a church, today's rule and the prototype (Placer.ChurchByGreen), and prints how far the church's
    /// door is from the green's rim, its height over the green, and the forecourt.</summary>
    [Explicit("probe, #979 village centre")]
    public class ChurchByGreenProbe
    {
        [Test]
        public void Compare()
        {
            int[] seeds = { 1, 3, 4, 7, 9, 11, 12, 13, 15, 17, 19, 21, 23, 25, 4242 };
            foreach (bool proto in new[] { false, true })
            {
                Placer.ChurchByGreen = proto;
                string last = null; Placer.DebugChurch = m => last = m;
                int found = 0; float sum = 0f;
                foreach (int seed in seeds)
                {
                    var cfg = new SimConfig { settle = true, moments = true };
                    var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                    void Step() { sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours; if (sim.State.eraReady) sim.AdvanceEra(); }
                    var st = sim.Settlement;
                    for (int guard = 0; guard < 12 * 140 && st.Church() == null; guard++) Step();
                    var ch = st.Church();
                    if (ch == null) { TestContext.Progress.WriteLine($"{(proto ? "proto" : "today")} seed {seed}: no church (era {sim.State.era}, month {sim.State.month}) last try: {last}"); continue; }
                    float dg = Terrain.Dist(ch.doorX, ch.doorZ, st.GreenX, st.GreenZ) - SiteMap.GreenR;
                    found++; sum += dg;
                    TestContext.Progress.WriteLine($"{(proto ? "proto" : "today")} seed {seed}: church year {sim.State.Year:0} era {sim.State.era} pop {sim.State.population} door to green rim {dg:0.00} u, square {st.ChurchSquare() != null}; {last}");
                }
                TestContext.Progress.WriteLine($"{(proto ? "proto" : "today")}: {found}/{seeds.Length} churches, mean door-to-rim {(found > 0 ? sum / found : 0):0.00} u");
            }
            Placer.ChurchByGreen = false;
        }
    }
}
