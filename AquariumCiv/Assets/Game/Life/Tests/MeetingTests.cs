using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#1011 (people-and-narrator B5 households, B6 meetings): every villager has a household, and "with" is someone who is
    /// there. Watched over grown boxes as played (each half real second from 6 to 20); nothing is forced.</summary>
    public class MeetingTests
    {
        static (SimCore sim, LifePlanner planner) Grown(int seed, Era era, int extraYears)
        {
            var cfg = new SimConfig { settle = true, moments = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            long end = -1;
            for (int guard = 0; guard < 12 * 140; guard++)
            {
                sim.Step();
                sim.State.simHours = sim.State.month * sim.Config.StepHours;
                if (sim.State.eraReady && sim.State.era < era) sim.AdvanceEra();
                if (sim.State.era == era)
                {
                    if (end < 0) end = sim.State.month + 12L * extraYears;
                    if (sim.State.month >= end) break;
                }
            }
            Assert.AreEqual(era, sim.State.era, "grown");
            return (sim, LifePlanner.Wired(sim));
        }

        [TestCase(7, Era.Town)]
        [TestCase(11, Era.Village)]
        public void EveryVillagerHasAHousehold(int seed, Era era)
        {
            var (_, pl) = Grown(seed, era, 6);
            var crowd = pl.People.Where(w => w.IsCrowd).ToList();
            Assert.Greater(crowd.Count, 4, "a crowd to look at");
            int adults = 0, partnered = 0, kids = 0, kidsWithParent = 0, kidsAtParentsDoor = 0;
            foreach (var w in crowd)
            {
                var st = pl.StageOf(w);
                if (st == LifeStage.Adult)
                {
                    adults++;
                    var m = pl.PartnerOf(w);
                    if (m.IsNone) continue;
                    partnered++;
                    Assert.AreEqual(w, pl.PartnerOf(m), "partners both ways");
                    Assert.AreEqual(pl.HomeOf(w), pl.HomeOf(m), "partners share a home");
                }
                else if (st is LifeStage.Kid or LifeStage.Baby)
                {
                    kids++;
                    var par = pl.ParentOf(w);
                    if (par.IsNone) continue;
                    kidsWithParent++;
                    if (pl.HomeOf(par) == pl.HomeOf(w)) kidsAtParentsDoor++;
                }
            }
            TestContext.WriteLine($"{era} seed {seed}: crowd {crowd.Count}, adults {adults} ({partnered} partnered), kids {kids} ({kidsWithParent} with a parent, {kidsAtParentsDoor} at their door)");
            Assert.GreaterOrEqual(partnered, adults - 1 - adults / 3, "most of the crowd's grown-ups have a partner (one alone per three is a household of one)");
            Assert.AreEqual(kids, kidsWithParent, "every crowd kid has a parent");
            Assert.AreEqual(kids, kidsAtParentsDoor, "and lives at their door");
        }

        [TestCase(7, Era.Town)]
        [TestCase(11, Era.Village)]
        [TestCase(5, Era.Camp)]
        public void WithIsSomeoneWhoIsThere(int seed, Era era)
        {
            var (sim, pl) = Grown(seed, era, 6);
            var acts = new List<PersonActivity>();
            int named = 0, there = 0, shared = 0, sharedFamily = 0;
            var byKind = new Dictionary<ActivityKind, (int n, int ok)>();
            var bad = new List<string>();
            for (int d = 0; d < 3; d++)
            {
                long day = sim.State.month + d;
                var t = new ViewTime(day, 6f);
                while (t.day == day && t.hour < 20f)
                {
                    pl.PlanAll(t, acts);
                    var at = acts.ToDictionary(a => a.who.Key);
                    foreach (var a in acts)
                    {
                        // a toddler's is the carer it toddles round (the carry), not a meeting
                        if (a.partner.IsNone || a.moving || a.kind is ActivityKind.Sleep or ActivityKind.Indoors or ActivityKind.Toddle) continue;
                        named++;
                        // there: at the same place standing still, or within reach (a run-in stops on the way, between places)
                        bool ok = at.TryGetValue(a.partner.Key, out var b) && (!b.moving && b.place == a.place
                            || pl.PositionAt(a.who, t, out float ax, out float az) && pl.PositionAt(a.partner, t, out float bx, out float bz) && Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz)) < 0.4);
                        if (ok) there++;
                        else if (bad.Count < 8) bad.Add($"{t.hour:0.00} {a.who} {a.kind}@{a.place} ({a.source}) with {a.partner}: {(at.ContainsKey(a.partner.Key) ? $"{b.kind}@{b.place}{(b.moving ? " moving" : "")}" : "gone")}");
                        byKind.TryGetValue(a.kind, out var c); byKind[a.kind] = (c.n + 1, c.ok + (ok ? 1 : 0));
                        if (ok && a.kind is ActivityKind.Eat or ActivityKind.SitTogether)
                        {
                            shared++;
                            if (pl.PartnerOf(a.who) == a.partner || pl.ParentOf(a.who) == a.partner || pl.ParentOf(a.partner) == a.who || pl.HomeOf(a.who) == pl.HomeOf(a.partner)) sharedFamily++;
                        }
                    }
                    t = LifeClock.Advance(t, 0.5f);
                }
            }
            TestContext.WriteLine($"{era} seed {seed}: {named} rows name someone, {there} ({(float)there / Math.Max(1, named):P0}) with them there; meals and sits shared {shared}, with family {sharedFamily}; checked {pl.WithChecked}, missing {pl.WithMissing}, shared instead {pl.WithFound}");
            foreach (var kv in byKind.OrderByDescending(kv => kv.Value.n)) TestContext.WriteLine($"  {kv.Key}: {kv.Value.n} rows, {(float)kv.Value.ok / kv.Value.n:P0} there");
            foreach (var s in bad) TestContext.WriteLine("  not there: " + s);
            Assert.Greater(named, 100, "people do things with someone");
            // a live scene or a reaction can take the other for a moment (they're the scene's, not the plan's): near all, not all
            Assert.GreaterOrEqual((float)there / named, 0.95f, "who a plan says someone is with is there, standing at the same place");
        }
    }
}
