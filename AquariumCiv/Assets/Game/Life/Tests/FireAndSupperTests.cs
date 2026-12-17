using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#979 (reverses #588): the village has no fire on its green; everything that gathers (dance, story, supper) is on the
    /// green by the well; #589 the supper pick is played out that evening: the pot gathers people at the fire,
    /// the baskets send families home.</summary>
    public class FireAndSupperTests
    {
        static SimCore Make(int seed, Era era)
        {
            var cfg = new SimConfig();
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            if (era == Era.Camp) for (int m = 0; m < 36 && !sim.State.eraReady; m++) sim.Step();
            else
                for (int m = 0; m < 120 * 12 && sim.State.era < era; m++)
                {
                    sim.Step();
                    if (sim.State.eraReady) sim.AdvanceEra();
                }
            Assert.AreEqual(era, sim.State.era);
            for (int m = 0; m < 24 && era == Era.Village; m++) sim.Step();
            return sim;
        }

        /// <summary>#979 (owner 2026-12-12, reverses #588): the fire leaves the village green; the village gathers on the green itself, the
        /// well a few steps off, and nobody is sent to a fire in the evening.</summary>
        [TestCase(3)]
        [TestCase(7)]
        public void TheVillageGathersOnTheGreen_ByTheWell_NotAtAFire(int seed)
        {
            var sim = Make(seed, Era.Village);
            var planner = LifePlanner.Wired(sim);
            Assert.That(planner.GatherPlace.kind, Is.EqualTo(PlaceKind.Green), "the dance, the story and supper gather on the green");
            Assert.IsTrue(planner.Positions.TryGetPosition(planner.GatherPlace, out float gx, out float gz));
            var well = sim.Settlement.Lots.First(l => l.kind == AquariumCiv.Sim.Settle.LotKind.Well);
            float d = (float)System.Math.Sqrt((well.x - gx) * (well.x - gx) + (well.z - gz) * (well.z - gz));
            Assert.That(d, Is.LessThan(6f * AquariumCiv.Sim.Settle.SiteMap.Cell), "the well is a few steps from where they gather");
            var acts = new List<PersonActivity>();
            int atFire = 0, onGreen = 0;
            long day0 = sim.State.month;
            for (int i = 0; i < 12; i++)
            {
                planner.PlanAll(new ViewTime(day0 + i, 18.6f), acts);
                foreach (var a in acts) { if (a.place.kind == PlaceKind.Fire) atFire++; if (a.place.kind == PlaceKind.Green) onGreen++; }
            }
            Assert.That(onGreen, Is.GreaterThan(0), "evenings gather on the green");
            Assert.That(atFire, Is.EqualTo(0), "nobody goes to a fire in the village");
        }

        static void Count(SimCore sim, int pick, out int people, out int atFire, out int eatAtFire, out int eatHome)
        {
            var planner = LifePlanner.Wired(sim);
            sim.DebugSupper(pick);
            var acts = new List<PersonActivity>();
            planner.PlanAll(new ViewTime(sim.State.month, planner.HasSupperTable ? 18.95f : 18.4f), acts); // #986: at the long table they eat after the call (B93.c)
            people = 0; atFire = 0; eatAtFire = 0; eatHome = 0;
            foreach (var a in acts)
            {
                if (a.kind == ActivityKind.Sleep) continue;
                people++;
                if (a.place.kind == PlaceKind.Fire || a.place.kind == PlaceKind.Green || a.place.kind == PlaceKind.SupperTable) { atFire++; if (a.kind == ActivityKind.Eat) eatAtFire++; } // #979: the village's pot is on the green; #986: at the long table
                if (a.place.kind == PlaceKind.Home && a.kind == ActivityKind.Eat) eatHome++;
            }
        }

        /// <summary>#589 tester: on the village's first day the era festival made every evening a feast, so both picks looked the same. The supper
        /// isn't asked in a festival year, and the cheat ends the festival so a village supper can be seen.</summary>
        [Test]
        public void NoSupperChoiceInTheFestivalYear_AndTheCheatEndsItSoThePickShows()
        {
            var cfg = new SimConfig();
            var sim = new SimCore(cfg, SimCore.NewWorld(3, cfg));
            for (int m = 0; m < 120 * 12 && sim.State.era < Era.Village; m++) { sim.Step(); if (sim.State.eraReady) sim.AdvanceEra(); }
            Assert.AreEqual(Era.Village, sim.State.era);
            Assert.IsTrue(sim.FestivalOn, "the village's first year is a festival year");
            for (int m = 0; m < 6; m++) sim.Step();
            Assert.IsTrue(sim.FestivalOn);
            Assert.IsFalse(sim.State.dilemmas.Exists(d => d.defId == "small_supper" && d.month >= sim.State.month - 6), "no supper choice raised in the festival year");
            Count(sim, SupperPick.Pot, out int n1, out int fire1, out _, out _);
            Assert.IsFalse(sim.FestivalOn, "the supper cheat ended the festival");
            Count(sim, SupperPick.Baskets, out int n2, out int fire2, out _, out int home2);
            Assert.That(fire2, Is.LessThan(fire1), $"baskets empty the fire ({fire2} vs {fire1})");
            Assert.That(home2, Is.GreaterThan(0), "families eat at home");
        }

        [TestCase(3, Era.Camp)]
        [TestCase(7, Era.Camp)]
        [TestCase(3, Era.Village)]
        [TestCase(7, Era.Village)]
        public void EachSupperPickChangesWhereEveryoneEatsThatEvening(int seed, Era era)
        {
            var sim = Make(seed, era);
            Count(sim, SupperPick.None, out int n0, out int fire0, out _, out int home0);
            Count(sim, SupperPick.Pot, out int n1, out int fire1, out int eatFire1, out int home1);
            Count(sim, SupperPick.Baskets, out int n2, out int fire2, out _, out int home2);
            Assert.That(n1, Is.GreaterThan(4), "enough people to tell");
            Assert.That(fire1, Is.GreaterThan(fire0), $"the pot gathers more at the fire ({fire1} vs {fire0})");
            Assert.That(eatFire1 * 100, Is.GreaterThanOrEqualTo(n1 * 60), $"with the pot most eat at the fire ({eatFire1}/{n1})");
            Assert.That(home1, Is.EqualTo(0), "no basket suppers at home with the pot");
            Assert.That(fire2, Is.LessThan(fire1), $"baskets empty the fire ({fire2} vs {fire1})");
            Assert.That(fire2 * 100, Is.LessThanOrEqualTo(n2 * 40), $"only a few linger at the fire ({fire2}/{n2})");
            Assert.That(home2, Is.GreaterThan(home1), $"families eat at home with baskets ({home2})");
            Assert.That(home2, Is.GreaterThan(home0));
        }

        [Test]
        public void TheSupperPickOnlyLastsTonightAndTomorrow()
        {
            var sim = Make(3, Era.Camp);
            sim.DebugSupper(SupperPick.Pot);
            long m = sim.State.month;
            Assert.AreEqual(SupperPick.Pot, sim.SupperOn(m));
            Assert.AreEqual(SupperPick.Pot, sim.SupperOn(m + 1));
            Assert.AreEqual(SupperPick.None, sim.SupperOn(m + 2));
            Assert.AreEqual(SupperPick.None, sim.SupperOn(m - 1));
        }

        /// <summary>#717: the Keeper's pick of tonight's storyteller tells the story at the fire that evening (slow: it ends late; short:
        /// the listeners laugh at the end), and the planner's own rule picks the teller on the other nights.</summary>
        [TestCase(0)]
        [TestCase(1)]
        public void TheKeepersPickTellsTonightsStory_AndTheRuleHoldsOnOtherNights(int option)
        {
            var cfg = new SimConfig { dilemmas = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(3, cfg));
            for (int m = 0; m < 30; m++) sim.Step();
            var d = sim.DebugTellStoryTonight(option);
            Assume.That(d, Is.Not.Null, "two adults to ask about");
            int teller = option == 0 ? d.personA : d.personB;
            Assert.AreEqual(teller, sim.State.storyTellerId, "the one picked tells it");
            long day = sim.State.month;
            var planner = LifePlanner.Wired(sim);
            var who = PersonRef.Notable(teller);
            float end = option == 0 ? LifePlanner.TellSlowUntil : LifePlanner.TellShortUntil;
            var tellingAt = planner.Plan(who, new ViewTime(day, (LifePlanner.TellFrom + end) * 0.5f));
            Assert.AreEqual(ActivityKind.StoryTell, tellingAt.kind, "they tell the story at the fire this evening");
            Assert.AreEqual(planner.GatherPlace, tellingAt.place);
            var acts = new List<PersonActivity>();
            planner.PlanAll(new ViewTime(day, (LifePlanner.TellFrom + end) * 0.5f), acts);
            Assert.Greater(acts.Count(a => a.kind == ActivityKind.ListenStory && a.partner == who), 0, "the others listen to them");
            if (option == 1)
            {
                planner.PlanAll(new ViewTime(day, end + LifePlanner.LaughHours * 0.5f), acts);
                Assert.Greater(acts.Count(a => a.kind == ActivityKind.LaughPoint), 0, "a short one ends on a laugh");
            }
            else Assert.AreEqual(ActivityKind.StoryTell, planner.Plan(who, new ViewTime(day, 19.5f)).kind, "a slow one ends late");
            if (planner.StageOf(who) != LifeStage.Elder) // an elder may be the rule's teller by turns
                Assert.AreNotEqual(ActivityKind.StoryTell, planner.Plan(who, new ViewTime(day + 1, (LifePlanner.TellFrom + end) * 0.5f)).kind,
                "the next evening the planner's own rule picks the teller (an elder by turns, or nobody)");
        }
    }
}
