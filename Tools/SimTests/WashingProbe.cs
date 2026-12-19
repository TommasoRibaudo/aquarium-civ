using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>#1052 probe: the most cloths one home's cord holds at once in a camp and a village, dry summer days. Never part of a batch.</summary>
    [Explicit("probe, #1052")]
    public class WashingProbe
    {
        static string Doer(LifePlanner planner, long day, LaundryLine l)
        {
            var acts = new List<PersonActivity>();
            planner.PlanAll(new ViewTime(day, l.start + 0.01f), acts);
            var a = acts.Find(x => x.kind == ActivityKind.HangWashing && x.place == l.home);
            if (a.kind != ActivityKind.HangWashing) return "?";
            var seen = new List<string>(); ActivityKind last = (ActivityKind)(-1);
            for (float h = 6f; h < 12f; h += 0.05f)
            {
                planner.PlanAll(new ViewTime(day, h), acts);
                var b = acts.Find(x => x.who.Key == a.who.Key);
                if (b.kind != last) { seen.Add($"{b.kind}@{h:0.00}({b.start:0.00})"); last = b.kind; }
            }
            return a.who.Key + " [" + string.Join(" ", seen) + "]";
        }

        [TestCase(Era.Camp, 7)] [TestCase(Era.Camp, 21)] [TestCase(Era.Camp, 42)] [TestCase(Era.Camp, 3)]
        [TestCase(Era.Village, 7)] [TestCase(Era.Village, 21)]
        public void MostClothsOnOneCord(Era era, int seed)
        {
            var cfg = new SimConfig();
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            for (int m = 0; m < 120 * 12 && sim.State.era < era; m++) { sim.Step(); if (sim.State.eraReady && sim.State.era < era) sim.AdvanceEra(); }
            for (int m = 0; m < 36; m++) sim.Step();
            var planner = new LifePlanner(sim) { ForcedSeason = Season.Summer, ForcedWeather = Weather.Clear };
            var hist = new SortedDictionary<int, int>();
            int worst = 0, lines = 0, stacked = 0;
            for (long day = sim.State.month; day < sim.State.month + 40; day++)
            {
                var ls = planner.LaundryOn(day);
                lines += ls.Count;
                foreach (var g in ls.GroupBy(l => l.home))
                {
                    int most = 0;
                    for (float h = 5f; h < 17.5f; h += 0.05f)
                        most = Math.Max(most, g.Where(l => h >= l.start && h < (l.Taken ? l.TakeEnd : l.fadeAt)).Sum(l => l.cloths));
                    if (g.Any(l => l.ordinal > 0)) { stacked++; if (stacked <= 3) TestContext.Progress.WriteLine($"  day {day} {g.Key}: " + string.Join(", ", g.Select(l => $"{l.start:0.00}-{l.leave:0.00} x{l.cloths} ord{l.ordinal} by {Doer(planner, day, l)}"))); }
                    hist[most] = hist.TryGetValue(most, out int c) ? c + 1 : 1;
                    worst = Math.Max(worst, most);
                }
            }
            TestContext.Progress.WriteLine($"WASH {era} seed {seed}: pop {sim.State.notables.Count(n => n.alive)}, lines {lines}, home-days stacked {stacked}, worst cord {worst}, most-at-once histogram {string.Join(" ", hist.Select(kv => kv.Key + ":" + kv.Value))}");
        }
    }
}
