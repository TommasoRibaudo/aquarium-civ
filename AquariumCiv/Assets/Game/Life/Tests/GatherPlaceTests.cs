using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>
    /// #861 (animation-specs.md B83.0, B83.f "Plan"): where the box gathers, by era and buildings. The camp at its fire, the village at its
    /// green's fire pit, the town on its square (the green's centre; never the market's door), the small everyday groups on the green's
    /// grass edge only in spring and summer and about 1 evening in 3; the church square for the church days (rituals, weddings) in a town
    /// with a church, the town square as the fallback; never inside a lot; the wedding's dance ring on the church square clear of every lot.
    /// </summary>
    public class GatherPlaceTests
    {
        static SimCore Grown(int seed, Era era, int extraYears)
        {
            var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 }; // room for a church by the town
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            long endExtra = -1;
            for (int guard = 0; guard < 12 * 140; guard++)
            {
                sim.Step();
                sim.State.simHours = sim.State.month * sim.Config.StepHours;
                if (sim.State.eraReady) sim.AdvanceEra();
                if (sim.State.era == era)
                {
                    if (endExtra < 0) endExtra = sim.State.month + 12L * extraYears;
                    if (sim.State.month >= endExtra) break;
                }
            }
            Assert.AreEqual(era, sim.State.era, "grown to the era");
            return sim;
        }

        /// <summary>A town grown until its church stands (up to year 90), and a year more.</summary>
        static SimCore TownWithChurch(int seed)
        {
            var sim = Grown(seed, Era.Town, 1);
            while (sim.Settlement.Church() == null && sim.State.month < 90 * 12L)
            {
                sim.Step();
                sim.State.simHours = sim.State.month * sim.Config.StepHours;
            }
            for (int m = 0; m < 12; m++) { sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours; }
            return sim;
        }

        static List<PersonActivity> Plan(LifePlanner planner, long day, float h)
        {
            var acts = new List<PersonActivity>();
            planner.PlanAll(new ViewTime(day, h), acts);
            return acts;
        }

        static bool InsideALot(SimCore sim, float x, float z)
        {
            foreach (var l in sim.Settlement.Lots)
            {
                if (l.retired || l.open || l.kind == LotKind.ChurchSquare) continue;
                if (RitualClearance.Gap(l, x, z) < 0f) return true;
            }
            return false;
        }

        [Test]
        public void TheCampGathersAtItsFire()
        {
            var cfg = new SimConfig { settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(7, cfg));
            for (int m = 0; m < 12; m++) sim.Step();
            var planner = LifePlanner.Wired(sim);
            Assert.AreEqual(PlaceKind.Fire, planner.GatherPlace.kind);
            Assert.IsFalse(planner.ChurchDays);
        }

        [Category("Slow")]
        [TestCase(7)]
        [TestCase(11)]
        public void TheTownGathersOnItsSquare_NeverAtTheMarketsDoor_NeverInALot(int seed)
        {
            var village = Grown(seed, Era.Village, 4);
            var vp = LifePlanner.Wired(village);
            Assert.AreEqual(LifePlanner.TownSquare, vp.GatherPlace, "#979: the village gathers on its green too (no fire pit any more)");

            var sim = Grown(seed, Era.Town, 4);
            var planner = LifePlanner.Wired(sim);
            Assert.AreEqual(LifePlanner.TownSquare, planner.GatherPlace, "the town gathers on its square");
            Assert.AreNotEqual(PlaceKind.Market, planner.GatherPlace.kind, "never the market's door");
            Assert.IsTrue(planner.Positions.TryGetPosition(planner.GatherPlace, out float x, out float z));
            Assert.AreEqual(sim.Settlement.GreenX, x, 1e-4f); Assert.AreEqual(sim.Settlement.GreenZ, z, 1e-4f);
            Assert.IsFalse(InsideALot(sim, x, z), "the square is no lot's");
            // an evening: nobody sits, chats or listens at the market's door
            long day = sim.State.month;
            var acts = new List<PersonActivity>();
            planner.PlanAll(new ViewTime(day, 18.7f), acts);
            int atMarket = acts.Count(a => a.place.kind == PlaceKind.Market && a.kind is ActivityKind.SitOut or ActivityKind.Chat or ActivityKind.Listen or ActivityKind.ListenStory or ActivityKind.Play);
            Assert.AreEqual(0, atMarket, "the evening is on the square, not at the market");
        }

        [Category("Slow")]
        [TestCase(7)]
        [TestCase(11)]
        public void ATownWithAChurchHoldsItsDaysOnTheChurchSquare_ElseTheTownSquare(int seed)
        {
            var sim = TownWithChurch(seed);
            var planner = LifePlanner.Wired(sim);
            Assume.That(sim.Settlement.Church(), Is.Not.Null, "a church stands");
            Assert.IsTrue(planner.ChurchDays);
            var sq = sim.Settlement.ChurchSquare();
            Assume.That(sq, Is.Not.Null, "its square was laid");
            Assert.AreEqual(LifePlanner.ChurchSquarePlace, planner.ChurchDayPlace);
            Assert.IsTrue(planner.Positions.TryGetPosition(planner.ChurchDayPlace, out float x, out float z));
            Assert.AreEqual(sq.x, x, 1e-4f); Assert.AreEqual(sq.z, z, 1e-4f);
            var spots = planner.GatherSpots(sim.State.month);
            Assert.AreEqual(LifePlanner.ChurchSquarePlace, spots.ritual);
            Assert.AreEqual(LifePlanner.ChurchSquarePlace, spots.wedding);
            Assert.AreEqual(LifePlanner.TownSquare, spots.festival, "the festival stays on the town square");

            // B83.a/c: the morning knows a church day by what is due: a wedding waiting makes it one (the dressing at 8 h)
            sim.State.moments.RemoveAll(mm => mm.state == HeldMomentState.Waiting);
            Assert.IsFalse(planner.ChurchDayDue(out _), "nothing due: no church day");
            Assume.That(sim.DebugQueueMoment(MomentKind.Wedding), Is.Not.Null, "a couple to marry");
            Assert.IsTrue(planner.ChurchDayDue(out bool feast), "a wedding due: the church is dressed");
            Assert.IsFalse(feast, "a wedding is no feast: no table carried out");

            // the fallback: no church square (an old box whose ground before the door was taken)
            sq.retired = true;
            var p2 = LifePlanner.Wired(sim);
            Assert.AreEqual(LifePlanner.TownSquare, p2.ChurchDayPlace, "no church square: the town square");
            sq.retired = false;
        }

        [Category("Slow")]
        [Test]
        public void TheGrassEdge_OnlySpringAndSummer_SomeEvenings_OnlyInATown()
        {
            var sim = Grown(7, Era.Town, 2);
            var planner = LifePlanner.Wired(sim);
            int warm = 0, edge = 0;
            for (long day = 0; day < 600; day++)
            {
                var season = planner.SeasonOn(day);
                bool e = planner.GrassEdgeEvening(day, season);
                if (season is Season.Autumn or Season.Winter) { Assert.IsFalse(e, $"day {day}: no grass edge in {season}"); continue; }
                warm++; if (e) edge++;
            }
            float share = edge / (float)warm;
            TestContext.WriteLine($"grass edge on {edge} of {warm} warm evenings ({share:0.00})");
            Assert.That(share, Is.InRange(0.05f, 0.8f), "#989: some warm evenings, not every one (the share is logged; ~1 in 3 by design)");

            var village = Grown(7, Era.Village, 2);
            var vp = LifePlanner.Wired(village);
            for (long day = 0; day < 100; day++) Assert.IsFalse(vp.GrassEdgeEvening(day, Season.Summer), "the village stays on its green");
        }

        [Category("Slow")]
        [Test]
        public void OnAGrassEdgeEvening_TheSmallGroupsTakeTheEdge_TheTellerStaysOnTheSquare()
        {
            var sim = Grown(7, Era.Town, 2);
            try
            {
                LifePlanner.DebugGrassEdge = true;
                var planner = LifePlanner.Wired(sim);
                long day = -1;
                for (long d = sim.State.month; d < sim.State.month + 24; d++) if (planner.SeasonOn(d) is Season.Spring or Season.Summer && !LifeClock.IsRestDay(d)) { day = d; break; }
                Assume.That(day, Is.GreaterThanOrEqualTo(0));
                int edge = 0;
                foreach (float h in new[] { 18.4f, 18.8f, 19.2f })
                    foreach (var a in Plan(planner, day, h))
                    {
                        if (a.place == LifePlanner.GrassEdge) edge++;
                        if (a.kind == ActivityKind.StoryTell) Assert.AreNotEqual(LifePlanner.GrassEdge, a.place, "the teller stays on the square");
                    }
                Assert.Greater(edge, 0, "somebody sits on the grass edge");
                LifePlanner.DebugGrassEdge = false;
                var p2 = LifePlanner.Wired(sim);
                foreach (float h in new[] { 18.4f, 18.8f, 19.2f })
                    Assert.AreEqual(0, Plan(p2, day, h).Count(a => a.place == LifePlanner.GrassEdge), "never: nobody on the edge");
            }
            finally { LifePlanner.DebugGrassEdge = null; }
        }

        [Category("Slow")]
        [TestCase(7)]
        [TestCase(11)]
        public void TheWeddingAtTheChurch_DancesOnTheChurchSquare_ClearOfEveryLot(int seed)
        {
            var sim = TownWithChurch(seed);
            var sq = sim.Settlement.ChurchSquare();
            Assume.That(sq, Is.Not.Null, "a church with its square");
            var m = sim.DebugQueueMoment(MomentKind.Wedding);
            Assume.That(m, Is.Not.Null, "a couple to marry");
            var planner = LifePlanner.Wired(sim);
            // the square is what's checked, not the hour: the first daytime hour the couple can be there (#1033: a couple at work
            // out of the box at 10:00 isn't here; after work they are)
            HeldMomentScene sc = null;
            foreach (float h in new[] { 10f, 12f, 15f, 8f, 17f })
                if ((sc = planner.StageHeldMoment(m, new ViewTime(sim.State.month, h))) != null) break;
            Assert.IsNotNull(sc, planner.LastHeldWhyNot);
            var plan = sc.plan;
            float d = (float)Math.Sqrt((plan.centreX - sq.x) * (plan.centreX - sq.x) + (plan.centreZ - sq.z) * (plan.centreZ - sq.z));
            TestContext.WriteLine($"seed {seed}: the wedding ring at ({plan.centreX:0.00},{plan.centreZ:0.00}) r {plan.ringRadius:0.00}, {d:0.00} from the church square's middle");
            if (AquariumCiv.Sim.Settle.Placer.GrowingCentre && sim.Settlement.ChurchByGreen)
            {   // #1057: the church on the green's rim has a small forecourt that opens onto the green: the ring dances on the green before it
                // (a crowded green, the camp's old hearth, the well, the plaza and the supper table on it, sends it to the nearest clear ground)
                Assert.Less(d, 1.6f, "the wedding is held before the church");
            }
            else Assert.Less(d, 0.6f, "the wedding is held at the church square");
            var blocked = LifePlanner.FootprintBlocked(sim);
            Assert.AreEqual(0, OpenGround.RingHits(plan.centreX, plan.centreZ, plan.ringRadius, blocked), "the ring is clear of every lot (DanceClear)");
            // the ring's middle is on the church square (walked ground), and the ring no wider than the square
            // #979: a church beside the green: the ring may step off the narrow forecourt onto the green before the door (held within 0.6 of
            // the square, clear of every lot, above)
            if (!sim.Settlement.ChurchByGreen)
            {
                Assert.Less(RitualClearance.Gap(sq, plan.centreX, plan.centreZ), 0f, "the ring dances on the church square");
                Assert.LessOrEqual(plan.ringRadius, 0.5f * Math.Min(sq.w, sq.d), "the ring fits the square");
            }
        }
    }
}
