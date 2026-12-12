using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
namespace AquariumCiv.Tests
{
    public class OverlapProbe979
    {
        [Test, Explicit]
        public void Moves()
        {
            foreach (bool old in new[] { true, false })
            {
                Placer.OldCentre = old;
                try
                {
                    int total = 0; var per = new System.Text.StringBuilder();
                    foreach (int seed in new[] { 7, 11, 4242, 1, 23, 99 })
                    {
                        var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 20, marriedBirths = true };
                        var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                        for (int m = 0; m < 70 * 12; m++) { sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours; if (sim.State.eraReady) sim.AdvanceEra(); }
                        int n = sim.State.settle.moves?.Count ?? 0; total += n;
                        per.Append($" {seed}:{n}({sim.State.era})");
                    }
                    TestContext.Progress.WriteLine($"old centre {old}: moves {total};{per}");
                }
                finally { Placer.OldCentre = false; }
            }
        }

        [Test, Explicit]
        public void Which()
        {
            foreach (var (seed, preset) in new[] { (7, 0), (11, 1), (1, 2) })
            {
                var sim = SettleTests.Century(seed, preset);
                var lots = sim.Settlement.Lots.Where(l => !l.open && !l.retired).ToList();
                for (int a = 0; a < lots.Count; a++)
                    for (int b = a + 1; b < lots.Count; b++)
                        if (SiteMap.RectGap(lots[a], lots[b]) < 0f)
                            TestContext.Progress.WriteLine($"seed {seed}: {lots[a].kind}#{lots[a].id} ({lots[a].x:0.00},{lots[a].z:0.00} {lots[a].w:0.00}x{lots[a].d:0.00}) vs {lots[b].kind}#{lots[b].id} ({lots[b].x:0.00},{lots[b].z:0.00} {lots[b].w:0.00}x{lots[b].d:0.00}) gap {SiteMap.RectGap(lots[a], lots[b]):0.000}; byGreen {sim.Settlement.ChurchByGreen}");
            }
        }
    }
}
