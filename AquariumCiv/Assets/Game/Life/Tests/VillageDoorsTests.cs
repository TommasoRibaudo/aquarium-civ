using System.Collections.Generic;
using System.Linq;
using System.Text;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#200, #201: what a Village does at its doors, on the planner alone (#823: was
    /// WalkSmoothPlayTests.TheDoorsStayQuietAndNobodyBuildsAFinishedHouse on the scene, whose assertions only ever read the planner; its
    /// winter shots of the doors were a look, not a test, and stayed behind).</summary>
    public class VillageDoorsTests
    {
        /// <summary>The PlayMode test's box: Slice.unity's config (moments, married births, the scene's festival lift), seed 1234, the first
        /// run skipped, then MomentPlayer.DebugGrowVillage(30): 12 hours of camp, the village, 30 years, the glass cleaned, the town ready.</summary>
        static SimCore GrownVillage(int seed)
        {
            var cfg = new SimConfig { festivalMoodLift = 0.05f, moments = true, marriedBirths = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            FirstRun.Begin(sim).SkipAll();
            sim.SetDownStock();
            if (sim.State.era == Era.Camp) { sim.Advance(12f); sim.ForceNextEra(); }
            Assert.AreEqual(Era.Village, sim.State.era);
            sim.Advance(30f);
            sim.CleanAll();
            if (!sim.State.eraReady) sim.ForceEraReady();
            return sim;
        }

        static bool AtHome(PersonActivity a) => a.place.kind == PlaceKind.Home && !a.moving;

        /// <summary>The user's Village: no hammer at any finished house, at most <see cref="LifePlanner.DoorSitters"/> sitting out, every
        /// season, every half hour.</summary>
        [Test]
        public void TheDoorsStayQuietAndNobodyBuildsAFinishedHouse()
        {
            var sim = GrownVillage(1234);
            var planner = LifePlanner.Wired(sim);
            var list = new List<PersonActivity>();
            var sb = new StringBuilder();
            long day = sim.State.month;
            sb.AppendLine($"[census] {sim.State.era} y{sim.State.month / 12f:0.0} people {planner.People.Count} buildings {sim.State.buildings.Count}");
            int worstSit = 0, hammers = 0, indoors = 0;
            foreach (Season season in System.Enum.GetValues(typeof(Season)))
            {
                planner.ForcedSeason = season;
                for (long d = day; d < day + 6; d++)
                    for (float h = 5f; h < 22f; h += 0.5f)
                    {
                        planner.PlanAll(new ViewTime(d, h), list);
                        var doors = list.Where(AtHome).ToList();
                        worstSit = System.Math.Max(worstSit, doors.Count(a => a.kind == ActivityKind.SitOut));
                        hammers += doors.Count(a => a.kind is ActivityKind.Hammer or ActivityKind.Repair); // the kinds DollMotion.StyleOf draws with DollStyle.Hammer (View)
                        indoors += list.Count(a => a.kind == ActivityKind.Indoors);
                        if (d == day) sb.AppendLine($"[census] {season} {h:00.0} at doors {doors.Count}/{list.Count(x => x.kind != ActivityKind.Sleep && x.kind != ActivityKind.None && x.kind != ActivityKind.Indoors)}: {string.Join(", ", doors.GroupBy(a => a.kind).Select(g => $"{g.Key} {g.Count()}"))}");
                    }
            }
            planner.ForcedSeason = null;
            TestContext.WriteLine(sb.ToString());
            TestContext.WriteLine($"[census] worst sitting out {worstSit}, hammers at homes {hammers}, indoors frames {indoors}");
            Assert.AreEqual(0, hammers, "nobody hammers at a finished house");
            Assert.LessOrEqual(worstSit, LifePlanner.DoorSitters, "only a few sit out");
            Assert.Greater(indoors, 0, "the rest are in");
        }
    }
}
