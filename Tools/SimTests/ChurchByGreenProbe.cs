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
        [TestCase(7), TestCase(11), TestCase(4242)]
        public void Centres(int seed)
        {
            Placer.OldCentre = false;
            try
            {
                var cfg = new SimConfig { settle = true, moments = true };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                void Step() { sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours; if (sim.State.eraReady) sim.AdvanceEra(); }
                var st = sim.Settlement;
                for (int guard = 0; guard < 12 * 140 && st.Church() == null; guard++) Step();
                for (int m = 0; m < 12; m++) Step();
                var log = new System.Text.StringBuilder();
                var list = new System.Collections.Generic.List<SquareCentre>();
                SquareCentres.Compute(st, sim.State.era, sim.State.population, list, log);
                var pl = st.Plaza(); var ch = st.Church();
                TestContext.Progress.WriteLine($"seed {seed}: pop {sim.State.population} green ({st.GreenX:0.00},{st.GreenZ:0.00}) plaza {(pl == null ? "none" : $"({pl.x:0.00},{pl.z:0.00}) {Terrain.Dist(pl.x, pl.z, st.GreenX, st.GreenZ):0.00} from green")} church door to green {Terrain.Dist(ch.doorX, ch.doorZ, st.GreenX, st.GreenZ):0.00}; centres {list.Count}\n{log}");
            }
            finally { Placer.OldCentre = false; }
        }

        [Test]
        public void Compare()
        {
            int[] seeds = { 1, 3, 4, 7, 9, 11, 12, 13, 15, 17, 19, 21, 23, 25, 4242 };
            foreach (bool proto in new[] { false, true })
            {
                Placer.OldCentre = !proto;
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
                    TestContext.Progress.WriteLine($"{(proto ? "proto" : "today")} seed {seed}: church year {sim.State.Year:0} era {sim.State.era} pop {sim.State.population} door to green rim {dg:0.00} u, square {st.ChurchSquare() != null} by green {st.ChurchByGreen}; {last}");
                }
                TestContext.Progress.WriteLine($"{(proto ? "proto" : "today")}: {found}/{seeds.Length} churches, mean door-to-rim {(found > 0 ? sum / found : 0):0.00} u");
            }
            Placer.OldCentre = false;
        }
    }
}
