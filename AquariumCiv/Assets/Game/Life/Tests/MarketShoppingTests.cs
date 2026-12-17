using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#862 (animation-specs.md B84.1, B84.f): who shops at the market plaza, and when. Shoppers are at the stalls only in the morning
    /// (9-12 h) or on the rest day's trip; every buy ends at the shopper's home (the full basket carried there, put away); about one home in three
    /// sends its shopper on a work day; the stallholders mind the plaza.</summary>
    public class MarketShoppingTests
    {
        static SimCore TownWithPlaza(int seed)
        {
            // Unity's Mono grows a different town from some seeds than dotnet does (an inconclusive fails CI): the next seeds stand in
            for (int k = 0; k < 4; k++) { var t = TownWithPlazaFrom(seed + 100 * k); if (t != null) return t; }
            Assert.Fail($"seed {seed} and the three after it: no town with its plaza");
            return null;
        }

        static SimCore TownWithPlazaFrom(int seed)
        {
            var cfg = new SimConfig { settle = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            for (int m = 0; m < 70 * 12 && !(sim.State.era == Era.Town && sim.Settlement.Plaza() != null); m++)
            {
                sim.Step();
                sim.State.simHours = sim.State.month * sim.Config.StepHours;
                if (sim.State.eraReady) sim.AdvanceEra();
                if (sim.State.era == Era.Town && !sim.Settlement.Has(LotKind.Market) && sim.State.month % 12 == 0)
                    for (int slot = 0; slot < cfg.buildingSlots && sim.AddBuildingAt(BuildingType.Market, slot) == null; slot++) { }
            }
            if (sim.Settlement.Plaza() == null) return null;
            for (int m = 0; m < 3; m++) sim.Step();
            return sim;
        }

        static List<PersonRef> Everyone(LifePlanner planner, long day)
        {
            var acts = new List<PersonActivity>();
            planner.PlanAll(new ViewTime(day, 10f), acts);
            return acts.Select(a => a.who).Distinct().ToList();
        }

        [Category("Slow")]
        [TestCase(7)]
        [TestCase(11)]
        public void ShoppersOnlyInTheMorningOrOnTheRestDay_AndEveryBuyEndsAtHome(int seed)
        {
            var sim = TownWithPlaza(seed);
            var planner = LifePlanner.Wired(sim);
            var day0 = sim.State.month;
            var who = Everyone(planner, day0);
            var segs = new List<PersonActivity>();
            int morning = 0, rest = 0, workDays = 0, restDays = 0, homesShopping = 0;
            for (long day = day0; day < day0 + 21; day++)
            {
                bool restDay = planner.IsRestDay(day);
                if (!restDay) workDays++; else restDays++;
                var homes = new HashSet<Place>();
                foreach (var p in who)
                {
                    planner.DaySchedule(p, day, segs);
                    for (int i = 0; i < segs.Count; i++)
                    {
                        var s = segs[i];
                        if (s.kind != ActivityKind.Shop || s.place.kind != PlaceKind.Plaza) continue;
                        if (restDay) { rest++; Assert.LessOrEqual(s.end, 11.5f + 1e-3f, $"day {day}: the rest day's trip by 11.5 h"); }
                        else
                        {
                            morning++;
                            Assert.GreaterOrEqual(s.start, LifePlanner.MorningShopFrom - 0.25f, $"day {day} {p}: shopping from 9 h (with the walk)");
                            Assert.LessOrEqual(s.end, LifePlanner.MorningShopTo + 1e-3f, $"day {day} {p}: shopping by 12 h");
                        }
                        // the next stop: the home, with the basket (carried), then put away (no basket after)
                        int j = i + 1;
                        while (j < segs.Count && segs[j].moving && segs[j].kind != ActivityKind.Carry) j++;
                        Assert.Less(j, segs.Count, $"day {day} {p}: something after the shopping");
                        var carry = segs[j];
                        Assert.AreEqual(ActivityKind.Carry, carry.kind, $"day {day} {p}: the goods are carried home");
                        Assert.AreEqual(PlaceKind.Home, carry.place.kind, $"day {day} {p}: carried to the home");
                        Assert.Less(j + 1, segs.Count);
                        var after = segs[j + 1];
                        Assert.AreEqual(carry.place, after.place, $"day {day} {p}: put away at home");
                        Assert.AreEqual(ActivityKind.Indoors, after.kind, $"day {day} {p}: the basket emptied indoors");
                        if (!restDay) homes.Add(carry.place);
                    }
                }
                if (!restDay) homesShopping += homes.Count;
            }
            int homesTotal = sim.Settlement.Homes().Count;
            TestContext.WriteLine($"seed {seed}: {morning} morning trips over {workDays} work days ({homesShopping} home-days of {homesTotal * workDays}), {rest} rest-day trips over {restDays} rest days");
            if (restDays > 0) Assert.Greater(rest, 0, "the rest day's trip goes to the plaza");
            Assert.Greater(morning, 0, "some homes shop in the mornings");
            Assert.Less(homesShopping, homesTotal * workDays * 0.6f, "about one home in three a morning, not most");
        }

        [Category("Slow")]
        [Test]
        public void TheStallholdersMindThePlaza_AndTheWorkStillGetsDone()
        {
            var sim = TownWithPlaza(7);
            var planner = LifePlanner.Wired(sim);
            var day = sim.State.month;
            while (planner.IsRestDay(day)) day++;
            var acts = new List<PersonActivity>();
            planner.PlanAll(new ViewTime(day, 14f), acts);
            var minding = acts.Where(a => a.kind == ActivityKind.MindStall).ToList();
            Assert.Greater(minding.Count, 0, "someone minds the stalls in the afternoon");
            // sign-off 2026-12-03 (owner: stalls capped at what fits the plaza): one keeper per counter on the plaza; a keeper past the
            // last counter keeps the market hall's own stall at its door (a whole day's work, never two to a counter)
            int counters = sim.Settlement.PlazaStallCount(sim.Settlement.Plaza());
            var atPlaza = minding.Where(a => a.place.kind == PlaceKind.Plaza).ToList();
            TestContext.Out.WriteLine($"counters {counters}, minding at the plaza {atPlaza.Count}, at the hall {minding.Count - atPlaza.Count}");
            Assert.Greater(atPlaza.Count, 0, "the stalls are minded at the plaza");
            Assert.LessOrEqual(atPlaza.Select(a => a.who).Distinct().Count(), counters, $"at most one keeper per counter ({counters})");
            Assert.IsTrue(minding.All(a => a.place.kind == PlaceKind.Plaza || a.place.kind == PlaceKind.Market), "the rest mind the hall's stall");
            // more keepers than counters: two grown-up notables take up the stall too; the extra ones keep the hall's stall
            foreach (var n in sim.State.notables.Where(n => n.alive && n.age >= SimCore.AdultAge && n.job != JobType.Stallholder).Take(2)) n.job = JobType.Stallholder;
            var planner2 = LifePlanner.Wired(sim);
            var acts2 = new List<PersonActivity>();
            planner2.PlanAll(new ViewTime(day, 14f), acts2);
            var mind2 = acts2.Where(a => a.kind == ActivityKind.MindStall).ToList();
            int plaza2 = mind2.Count(a => a.place.kind == PlaceKind.Plaza), hall2 = mind2.Count(a => a.place.kind == PlaceKind.Market);
            TestContext.Out.WriteLine($"with two more keepers: at the plaza {plaza2}, at the hall {hall2}");
            Assert.LessOrEqual(plaza2, counters, "still one keeper per counter");
            Assert.Greater(hall2, 0, "the keepers past the last counter mind the hall's stall");
            Assert.AreEqual(mind2.Count, plaza2 + hall2);
            // D rule: a morning shopper loses under an hour and a half of the morning's work
            var segs = new List<PersonActivity>();
            foreach (var p in Everyone(planner, day))
            {
                planner.DaySchedule(p, day, segs);
                if (!segs.Any(s => s.kind == ActivityKind.Shop)) continue;
                float shopping = segs.Where(s => s.start >= 8.5f && s.end <= 12.5f && (s.kind == ActivityKind.Shop || s.kind == ActivityKind.Carry && s.place.kind == PlaceKind.Home || s.kind == ActivityKind.Indoors)).Sum(s => s.end - s.start);
                Assert.Less(shopping, 1.5f, $"{p}: the trip is short ({shopping:0.00} h)");
            }
        }
    }
}
