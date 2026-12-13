using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
namespace AquariumCiv.Tests
{
    public class OverlapProbe979
    {
        [Test, Explicit]
        public void NoPath()
        {
            foreach (var (seed, preset) in new[] { (7, 0), (11, 1), (1, 2) })
            {
                var sim = SettleTests.Century(seed, preset);
                var st = sim.Settlement;
                var reach = SettleChecks.ReachFromGreen(st.Map);
                foreach (var l in st.Lots)
                    if (!l.open && !l.retired && l.kind != LotKind.Outbuilding && (l.door < 0 || !reach[l.door]))
                        TestContext.Progress.WriteLine($"seed {seed}: {l.kind}#{l.id} at ({l.x:0.00},{l.z:0.00}) {l.w:0.00}x{l.d:0.00} door {l.door} founded {l.foundedMonth / 12}; byGreen {st.ChurchByGreen}");
            }
        }

        [Test, Explicit]
        public void Barn()
        {
            foreach (bool old in new[] { true, false })
            {
                Placer.OldCentre = old;
                var tally = new System.Collections.Generic.Dictionary<string, int>();
                ClusterPlacer.DebugOutbuilding = r => tally[r] = tally.TryGetValue(r, out int n) ? n + 1 : 1;
                try
                {
                    var cfg = new SimConfig { settle = true };
                    var sim = new SimCore(cfg, SimCore.NewWorld(4230, cfg));
                    sim.ForceNextEra();
                    for (int y = 0; y < 15; y++)
                        for (int m = 0; m < 12; m++)
                        {
                            sim.State.population = System.Math.Max(sim.State.population, 26); sim.State.wood = 2000f; sim.State.food = System.Math.Max(sim.State.food, 200f);
                            sim.Step(); if (sim.State.eraReady) sim.AdvanceEra();
                        }
                    var st = sim.Settlement;
                    TestContext.Progress.WriteLine($"old {old}: outbuildings {st.Lots.Count(l => l.kind == LotKind.Outbuilding)}, yards {st.Yards.Count}, byGreen {st.ChurchByGreen}; " + string.Join(", ", tally.Select(kv => kv.Key + " " + kv.Value)));
                }
                finally { Placer.OldCentre = false; ClusterPlacer.DebugOutbuilding = null; }
            }
        }

        [Test, Explicit]
        public void Barn4236()
        {
            foreach (bool old in new[] { true, false })
            {
                Placer.OldCentre = old;
                var tally = new System.Collections.Generic.Dictionary<string, int>();
                ClusterPlacer.DebugOutbuilding = r => tally[r] = tally.TryGetValue(r, out int n) ? n + 1 : 1;
                try
                {
                    var cfg = new SimConfig { settle = true };
                    var sim = new SimCore(cfg, SimCore.NewWorld(4236, cfg));
                    for (int m = 0; m < 140 * 12 && sim.State.era < Era.Village; m++) { sim.Step(); if (sim.State.eraReady) sim.AdvanceEra(); }
                    var st = sim.Settlement;
                    TestContext.Progress.WriteLine($"old {old}: era {sim.State.era} month {sim.State.month} outbuildings {st.Lots.Count(l => l.kind == LotKind.Outbuilding)}, yards {st.Yards.Count} ({string.Join(",", st.Yards.Select(k => k.count))}), byGreen {st.ChurchByGreen}; " + string.Join(", ", tally.Select(kv => kv.Key + " " + kv.Value)));
                }
                finally { Placer.OldCentre = false; ClusterPlacer.DebugOutbuilding = null; }
            }
        }

        [Test, Explicit]
        public void Towns()
        {
            foreach (bool old in new[] { true, false })
            foreach (int seed in new[] { 7, 11, 3, 13, 15 })
            {
                Placer.OldCentre = old;
                string last = "";
                Placer.DebugChurch = m => last = m;
                try
                {
                    var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
                    var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                    var st = sim.Settlement;
                    while ((sim.State.era != Era.Town || st.ChurchSquare() == null || st.Plaza() == null || sim.State.population < TownSquare.GrownAt) && sim.State.month < 110 * 12L)
                    { sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours; if (sim.State.eraReady) sim.AdvanceEra(); }
                    TestContext.Progress.WriteLine($"old {old} seed {seed}: market {st.Lots.Any(l => l.kind == LotKind.Market)} year {sim.State.Year:0} era {sim.State.era} pop {sim.State.population} church {st.Church() != null} square {st.ChurchSquare() != null} plaza {st.Plaza() != null} byGreen {st.ChurchByGreen} cg {sim.State.settle.churchGround} centres {st.Centres.Count}; last: {last}");
                }
                finally { Placer.DebugChurch = null; Placer.OldCentre = false; }
            }
        }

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
                        if (false)
                            TestContext.Progress.WriteLine($"seed {seed}: {lots[a].kind}#{lots[a].id} ({lots[a].x:0.00},{lots[a].z:0.00} {lots[a].w:0.00}x{lots[a].d:0.00}) vs {lots[b].kind}#{lots[b].id} ({lots[b].x:0.00},{lots[b].z:0.00} {lots[b].w:0.00}x{lots[b].d:0.00}) gap {SiteMap.RectGap(lots[a], lots[b]):0.000}; byGreen {sim.Settlement.ChurchByGreen}");
            }
        }
    }
}
