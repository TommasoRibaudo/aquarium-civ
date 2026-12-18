using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#1009, the shared calls (people-and-narrator §B3): the town moves together only at a call with a sign; at a call each
    /// finishes what they hold, then goes; a listener is there for the whole talk. These watch the plans: nothing is forced.</summary>
    public class DayCallsTests
    {
        static (SimCore sim, LifePlanner planner) Town(int seed)
        {
            var cfg = new SimConfig { settle = true, moments = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            long end = -1;
            for (int guard = 0; guard < 12 * 140; guard++)
            {
                sim.Step();
                sim.State.simHours = sim.State.month * sim.Config.StepHours;
                if (sim.State.eraReady) sim.AdvanceEra();
                if (sim.State.era == Era.Town)
                {
                    if (end < 0) end = sim.State.month + 12L * 12; // long enough for a church (the bell-ringer's seat)
                    if (sim.State.month >= end) break;
                }
            }
            Assert.AreEqual(Era.Town, sim.State.era, "grown to a town");
            return (sim, LifePlanner.Wired(sim));
        }

        static IEnumerable<long> WorkingDays(LifePlanner pl, long from, int n)
        {
            for (long d = from; n > 0; d++) if (pl.CallsOn(d).lunchCalled) { n--; yield return d; }
        }

        [TestCase(7)]
        [TestCase(11)]
        public void ATownWithABellRingerRingsForLunch(int seed)
        {
            var (sim, pl) = Town(seed);
            var c = pl.CallsOn(sim.State.month);
            if (c.ringer < 0) Assert.Inconclusive("no bell-ringer in this town");
            int rung = 0;
            foreach (long day in WorkingDays(pl, sim.State.month, 6))
            {
                var call = pl.CallsOn(day);
                Assert.AreEqual(LifePlanner.LunchCall, call.lunch, LifePlanner.LunchCallDrift / 2f + 1e-3f, "about noon");
                var ringer = pl.People.First(w => w.Key == call.ringer);
                var a = pl.Plan(ringer, new ViewTime(day, call.lunch - LifePlanner.NoonRingHours * 0.5f));
                if (a.kind == ActivityKind.RingBell) { rung++; continue; }
                var sb = new System.Text.StringBuilder();
                ActivityKind last = (ActivityKind)(-1);
                for (float h = 10.5f; h < 12.6f; h += 0.02f) { var x = pl.Plan(ringer, new ViewTime(day, h)); if (x.kind != last) { sb.Append($" {h:0.00} {x.kind}{(x.moving ? "~" : "")}@{x.place.kind}/{x.source}"); last = x.kind; } }
                TestContext.WriteLine($"LATE day {day} #{ringer.Key} call {call.lunch:0.00}:{sb}");
            }
            Assert.GreaterOrEqual(rung, 5, "the bell is the lunch call's sign");
        }

        [TestCase(7)]
        [TestCase(11)]
        public void AtTheLunchCallTheyFinishThenGo_OverSecondsNotOne(int seed)
        {
            var (sim, pl) = Town(seed);
            if (pl.CallsOn(sim.State.month).ringer < 0) Assert.Inconclusive("no bell-ringer in this town");
            const float step = 0.02f;
            int early = 0, eaters = 0;
            foreach (long day in WorkingDays(pl, sim.State.month, 5))
            {
                var call = pl.CallsOn(day);
                var firstEat = new List<float>();
                foreach (var w in pl.People)
                {
                    if (pl.StageOf(w) != LifeStage.Adult) continue;
                    for (float h = 11f; h < 13.5f; h += step)
                    {
                        var a = pl.Plan(w, new ViewTime(day, h));
                        if (a.kind != ActivityKind.Eat || a.moving) continue;
                        if (h < call.lunch - 1e-3f)
                        {
                            early++;
                            var sb = new System.Text.StringBuilder();
                            ActivityKind last = (ActivityKind)(-1);
                            for (float x = 10.5f; x < 13.2f; x += 0.02f) { var y = pl.Plan(w, new ViewTime(day, x)); if (y.kind != last) { sb.Append($" {x:0.00} {y.kind}{(y.moving ? "~" : "")}@{y.place.kind}"); last = y.kind; } }
                            TestContext.WriteLine($"EARLY day {day} #{w.Key} call {call.lunch:0.00}:{sb}");
                        }
                        firstEat.Add(h);
                        break;
                    }
                }
                eaters += firstEat.Count;
                if (firstEat.Count < 4) continue;
                var after = firstEat.Where(h => h >= call.lunch).ToList();
                TestContext.WriteLine($"day {day}: call {call.lunch:0.00}, {firstEat.Count} sit down {after.Min():0.00}-{after.Max():0.00}");
                Assert.Greater(after.Max() - after.Min(), 0.15f, "day " + day + ": the call spreads over seconds");
                int most = after.GroupBy(h => (int)Math.Round(h / step)).Max(g => g.Count());
                Assert.Less(most, Math.Max(3, after.Count / 2), "day " + day + ": not half the town in one moment");
            }
            Assert.Greater(eaters, 10, "people eat lunch");
            Assert.AreEqual(0, early, "nobody sits down to lunch before the call");
        }

        [TestCase(7)]
        [TestCase(11)]
        public void AListenerStaysToTheEndOfTheTalk_AndHearsMostOfIt(int seed)
        {
            var (sim, pl) = Town(seed);
            int listeners = 0, short_ = 0;
            for (long day = sim.State.month; day < sim.State.month + 8; day++)
            {
                foreach (var w in pl.People)
                {
                    // the evening talk at the seat runs 17.6-18.3: someone listening at its middle stays to its end, and is there for
                    // most of it (one walking in from work late hears the second half; nobody listens for a moment and goes)
                    var mid = pl.Plan(w, new ViewTime(day, 17.95f));
                    if (mid.kind != ActivityKind.Listen || mid.moving || mid.source == ActivitySource.Scene) continue; // a scene day (a town meeting) has its own end, not the talk's
                    listeners++;
                    var a = pl.Plan(w, new ViewTime(day, 17.9f));
                    var b = pl.Plan(w, new ViewTime(day, 18.28f));
                    if (a.kind != ActivityKind.Listen || b.kind != ActivityKind.Listen)
                    {
                        short_++;
                        var sb = new System.Text.StringBuilder();
                        ActivityKind last = (ActivityKind)(-1);
                        for (float h = 17.3f; h < 18.6f; h += 0.02f) { var x = pl.Plan(w, new ViewTime(day, h)); if (x.kind != last) { sb.Append($" {h:0.00} {x.kind}{(x.moving ? "~" : "")}@{x.place.kind}/{x.source}"); last = x.kind; } }
                        TestContext.WriteLine($"day {day} #{w.Key} {pl.StageOf(w)}:{sb}");
                    }
                }
            }
            if (listeners == 0) Assert.Inconclusive("no evening talk in these days");
            TestContext.WriteLine($"listeners {listeners}, came late or left early {short_}");
            Assert.AreEqual(0, short_, "a listener is there from the talk's first half and stays to its end");
        }

        [TestCase(5)]
        [TestCase(7)]
        [TestCase(23)]
        public void ABigMomentEndsAsACrowdBreaksUp_OverSeconds(int seed)
        {
            var cfg = new SimConfig { moments = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            for (int m = 0; m < 24; m++) sim.Step();
            var mo = sim.DebugQueueMoment(MomentKind.Festival);
            Assume.That(mo, Is.Not.Null, "a box with a festival");
            var pl = LifePlanner.Wired(sim);
            var at = new ViewTime(sim.State.month, 10f);
            var sc = pl.StageHeldMoment(mo, at);
            Assume.That(sc, Is.Not.Null, pl.LastHeldWhyNot);
            float dur = sc.plan.Duration;
            pl.EndHeldMoment(sc, letThemLeave: true); // it played to its end
            var leave = new List<float>();
            foreach (var mem in sc.plan.members)
            {
                var who = mem.key > 0 ? PersonRef.Notable(mem.key) : PersonRef.Crowd(-mem.key - 1);
                var stay = pl.Plan(who, LifeClock.Advance(at, dur + 0.1f));
                if (stay.moving || (stay.kind != ActivityKind.Chat && stay.kind != ActivityKind.Cheer)) { leave.Add(0f); continue; }
                float t = 0f;
                for (float x = 0.25f; x <= 16f; x += 0.25f)
                {
                    var a = pl.Plan(who, LifeClock.Advance(at, dur + x));
                    if (a.moving || a.kind != stay.kind) { t = x; break; }
                }
                leave.Add(t);
            }
            TestContext.WriteLine($"seed {seed}: {leave.Count} leave after " + string.Join(" ", leave.OrderBy(x => x).Select(x => x.ToString("0.0"))));
            Assert.Greater(leave.Count, 3);
            Assert.Greater(leave.Max() - leave.Min(), 4f, "the last go several seconds after the first");
            int most = leave.GroupBy(x => (int)(x / 0.5f)).Max(g => g.Count());
            Assert.LessOrEqual(most, Math.Max(2, leave.Count / 2), "never most of the crowd in the same half-second");
            Assert.LessOrEqual(leave.Max(), 13f, "and nobody stands there for long");
        }

        [TestCase(7)]
        [TestCase(11)]
        public void TheDaysReasons_AreReadOnceAndAgreeWithTheBox(int seed)
        {
            var (sim, pl) = Town(seed);
            long day = sim.State.month;
            var r = pl.ReasonsOn(day);
            Assert.AreEqual(sim.State.food < sim.State.population * SimCore.FoodLowPerPerson, r.foodLow, "the store, as the sim judges it");
            Assert.Greater(r.households, 1, "people live in homes");
            Assert.LessOrEqual(r.crowdedHomes, r.households);
            var dead = sim.State.notables.Where(n => !n.alive && n.diedMonth >= 0).ToDictionary(n => n.id, n => n.diedMonth);
            foreach (int k in r.missing)
            {
                var n = sim.State.notables.First(x => x.id == k);
                bool lost(int id) => id >= 0 && dead.TryGetValue(id, out long m) && day - m <= LifePlanner.MissingMonths;
                Assert.IsTrue(lost(n.partnerId) || lost(n.friendId), n.name + " misses someone who died this season");
            }
            foreach (var (a, b) in r.quarrelledYesterday)
                Assert.IsTrue(sim.State.notables.Any(n => n.id == a && n.rivalId == b) || sim.State.notables.Any(n => n.id == b && n.rivalId == a), "a quarrel is between rivals");
            var again = pl.ReasonsOn(day);
            Assert.AreEqual(r.crowdedHomes, again.crowdedHomes); Assert.AreEqual(r.missing.Length, again.missing.Length);
            TestContext.WriteLine($"day {day}: food low {r.foodLow}, homes {r.households} ({r.crowdedHomes} crowded), missing {r.missing.Length}, quarrels yesterday {r.quarrelledYesterday.Length}");
        }
    }
}
