using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>#1033 probe: births, one-parent births, couples and family lines over 150 years, with the game's config
    /// (married births on, the living land). Run before and after a change to the births; never part of a batch.</summary>
    [Explicit("probe, #1033")]
    public class FamilyProbe
    {
        static Notable AliveIn(SimCore sim, int id) => id < 0 ? null : sim.State.notables.FirstOrDefault(n => n.id == id && n.alive);

        [Test]
        public void BirthsAndLines()
        {
            int[] seeds = { 7, 21, 42, 3, 5, 4242, 7531, 99 };
            int allBirths = 0, allSingle = 0;
            foreach (int seed in seeds)
            {
                var seen = new HashSet<int>();
                int births = 0, single = 0;
                var lines = new List<string>();
                bool first = true;
                PacingLab.Run(Habit.Active, seed, null, 150, perMonth: sim =>
                {
                    if (first) { first = false; sim.Config.marriedBirths = true; foreach (var n in sim.State.notables) seen.Add(n.id); }
                    // the eras as a player takes them: the village when the land's gate opens, the town when it's ready
                    if (sim.State.era == Era.Camp && sim.State.eco.villageGateMonth >= 0) { sim.State.eraReady = true; sim.AdvanceEra(); }
                    else if (sim.State.era == Era.Village && sim.State.eraReady) sim.AdvanceEra();
                    if (sim.State.month % SimConfig.MonthsPerYear != 0) return;
                    foreach (var n in sim.State.notables)
                    {
                        if (!seen.Add(n.id) || n.parentId < 0 || n.bornMonth < sim.State.month - SimConfig.MonthsPerYear) continue;
                        births++;
                        if (sim.ParentsOf(n).Count < 2) single++;
                    }
                    long year = sim.State.month / SimConfig.MonthsPerYear;
                    if (year % 25 == 0)
                    {
                        var alive = sim.State.notables.Where(n => n.alive).ToList();
                        int couples = alive.Count(n => n.partnerId > n.id && sim.FindNotable(n.partnerId)?.alive == true);
                        int kids = alive.Count(n => n.age < SimCore.AdultAge);
                        int families = alive.Select(n => n.family).Distinct().Count();
                        var singles = alive.Where(n => AliveIn(sim, n.partnerId) == null && n.age >= SimCore.MarryAge && n.age <= 50f).ToList();
                        int fit = 0, sameName = 0, gap = 0, kin = 0;
                        for (int i = 0; i < singles.Count; i++) for (int j = i + 1; j < singles.Count; j++)
                        {
                            var a = singles[i]; var b = singles[j];
                            if (sim.CanCourt(a, b)) fit++; else if (a.family == b.family) sameName++; else if (Math.Abs(a.age - b.age) > 12f) gap++; else kin++;
                        }
                        int wed = alive.Count(n => AliveIn(sim, n.partnerId) != null), old = alive.Count(n => n.age > 50f && AliveIn(sim, n.partnerId) == null);
                        lines.Add($"y{year} {sim.State.era}: alive {alive.Count}, kids {kids}, couples {couples}, names {families}, singles {singles.Count} (pairs fit {fit}/name {sameName}/age {gap}/kin {kin}), over-50 single {old}");
                    }
                });
                allBirths += births; allSingle += single;
                TestContext.Progress.WriteLine($"seed {seed}: births {births}, one parent {single} | " + string.Join(" | ", lines));
            }
            TestContext.Progress.WriteLine($"ALL: births {allBirths}, one parent {allSingle} ({100f * allSingle / Math.Max(1, allBirths):0}%)");
        }
    }
}
