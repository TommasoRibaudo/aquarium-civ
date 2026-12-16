using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#1012 (people-and-narrator B5): ties grow from life, and a loss lasts a season. A grown box is played a day a month as the
    /// view does (the day asked through, then the month stepped), so the meetings the planner places go back to the sim; nothing is forced
    /// but the one loss (the debug panel's "A friend dies").</summary>
    public class TieTests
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

        /// <summary>A month as the view plays it: the day is asked from morning to night (the meetings go back), then the sim steps.</summary>
        static int PlayMonth(SimCore sim, LifePlanner pl, List<PersonActivity> acts, Action<float> each = null, Dictionary<(int, int), int> met = null)
        {
            long day = sim.State.month;
            var pairs = pl.MeetingsOn(day); // as PeopleView does when the day starts
            foreach (var (a, b) in pairs) { sim.ReportMeeting(a, b); if (met != null) { met.TryGetValue((a, b), out int c); met[(a, b)] = c + 1; } }
            for (float h = 6f; h < 21f; h += 0.25f) { pl.PlanAll(new ViewTime(day, h), acts); each?.Invoke(h); }
            sim.Step();
            sim.State.simHours = sim.State.month * sim.Config.StepHours;
            return pairs.Count;
        }

        static int LivingFriends(SimCore sim, Notable n) => sim.FriendsOf(n).Count;

        [TestCase(11, Era.Village)]
        [TestCase(7, Era.Town)]
        public void TiesGrowFromLife(int seed, Era era)
        {
            var (sim, pl) = Grown(seed, era, 4);
            var acts = new List<PersonActivity>();
            int from = sim.State.tieEvents.Count;
            long m0 = sim.State.month;
            int reported = 0;
            var met = new Dictionary<(int, int), int>();
            for (int k = 0; k < 24; k++) reported += PlayMonth(sim, pl, acts, null, met);
            TestContext.WriteLine("met: " + string.Join(", ", met.OrderByDescending(kv => kv.Value).Select(kv => $"{sim.FindNotable(kv.Key.Item1)?.name}+{sim.FindNotable(kv.Key.Item2)?.name} {kv.Value}d w{sim.Warmth(kv.Key.Item1, kv.Key.Item2):0.00}")));
            TestContext.WriteLine("bonds: " + string.Join(" | ", sim.State.notables.Where(n => n.alive && n.age >= 16f).Select(n => n.name + " (" + n.job + "): " + string.Join(",", n.bonds.Select(b => $"{sim.FindNotable(b.otherId)?.name} {b.warmth:0.00}")))));
            var ev = sim.State.tieEvents.Where(e => e.month > m0).ToList();
            var grown = sim.State.notables.Where(n => n.alive && n.age >= 16f).ToList();
            float perPerson = grown.Count == 0 ? 0f : grown.Sum(n => LivingFriends(sim, n)) / (float)grown.Count;
            string by(string why) => string.Join(", ", ev.Where(e => e.why == why).GroupBy(e => e.kind).Select(g => g.Key + " " + g.Count()));
            TestContext.WriteLine($"{era} seed {seed}: {grown.Count} grown, {perPerson:0.00} living friends each; met pairs reported {reported} over 24 days; " +
                                  $"life: {by("life")}; dice: {by("dice")}; loss: {by("loss")}");
            Assert.Greater(reported, 0, "the days' meetings went back to the sim");
            Assert.Greater(ev.Count(e => e.why == "life" && e.kind == "friends"), 0, "a friendship grew from life");
            Assert.GreaterOrEqual(ev.Count(e => e.why == "life"), ev.Count(e => e.why == "dice"), "life makes and breaks more ties than the dice");
            Assert.GreaterOrEqual(perPerson, 1f, "a few friends each");
            foreach (var n in grown)
                foreach (var b in n.bonds)
                {
                    var o = sim.FindNotable(b.otherId);
                    Assert.AreEqual(b.warmth, sim.Warmth(b.otherId, n.id), 1e-5f, $"{n.FullName} and {o?.FullName}: the same both ways");
                }
        }

        [Test]
        public void ALossIsMissedForASeason_ThenEases()
        {
            var (sim, pl) = Grown(11, Era.Village, 4);
            var acts = new List<PersonActivity>();
            pl.PlanAll(new ViewTime(sim.State.month, 9f), acts);
            var who = sim.DebugFriendDies(out var dead, out string why);
            Assert.IsNotNull(who, why);
            var key = PersonRef.Notable(who.id);
            int visits = 0, sitAlone = 0, sitWith = 0, days = 0;
            var comforters = new HashSet<int>();
            sim.Step(); // the night of the death: the Mourning scene is the next day's
            for (int k = 0; k < SimCore.MissMonths - 1; k++) // the death's month and the next ones: a season
            {
                Assert.AreEqual(dead, sim.MissingNow(who), $"month {k}: still missing them");
                bool v = false, alone = false, with = false;
                PlayMonth(sim, pl, acts, h =>
                {
                    var a = acts.First(x => x.who == key);
                    if (a.kind == ActivityKind.Mourn && !a.moving && a.source == ActivitySource.Schedule) v = true;
                    if (h >= 19.2f && a.kind == ActivityKind.SitOut && !a.moving && a.partner.IsNone) alone = true;
                    if (h >= 19.2f && a.kind == ActivityKind.SitTogether && !a.moving && !a.partner.IsNone)
                    {
                        with = true; comforters.Add(a.partner.Key);
                        var c = acts.First(x => x.who == a.partner);
                        Assert.AreEqual(key, c.partner, $"{h:0.00}: the one who comes sits with them too ({c.kind})");
                    }
                });
                days++; if (v) visits++; if (alone) sitAlone++; if (with) sitWith++;
            }
            TestContext.WriteLine($"{who.FullName} missing {dead.FullName}: {days} days, at the graves {visits}, sat alone {sitAlone}, someone came {sitWith} ({comforters.Count} people)");
            Assert.Greater(visits + sitAlone + sitWith, 0, "the season shows");
            Assert.IsNull(sim.MissingNow(who), "after a season it eases");
            Assert.AreNotEqual(dead.id, who.friendId, "the late friend no longer holds the friend's place");
            Assert.IsNull(sim.BondOf(who, dead.id), "and frees room for new ties");
            Assert.IsTrue(sim.State.tieEvents.Any(e => e.kind == "eased" && e.a == who.id && e.b == dead.id), "the watch can see it ease");
        }

        /// <summary>A long run: nobody's friend or rival is someone dead over a season ago (today's stuck dead friend).</summary>
        [Test]
        public void NoTieToTheDeadAfterASeason()
        {
            var (sim, _) = Grown(7, Era.Village, 12);
            foreach (var n in sim.State.notables.Where(n => n.alive))
            {
                foreach (int id in new[] { n.friendId, n.rivalId })
                {
                    var o = sim.FindNotable(id);
                    if (o == null || o.alive) continue;
                    Assert.Less(sim.State.month - o.diedMonth, SimCore.MissMonths, $"{n.FullName}'s tie to {o.FullName}, dead {sim.State.month - o.diedMonth} months");
                }
                foreach (var b in n.bonds)
                {
                    var o = sim.FindNotable(b.otherId);
                    if (o == null || o.alive) continue;
                    Assert.Less(sim.State.month - o.diedMonth, SimCore.MissMonths, $"{n.FullName}'s bond to {o.FullName}");
                }
            }
        }

        /// <summary>An old save: the friend and the rival the dice gave become bonds at the first step, and stay.</summary>
        [Test]
        public void AnOldSavesTiesBecomeBonds()
        {
            var (sim, _) = Grown(11, Era.Village, 1);
            var a = sim.State.notables.First(n => n.alive && n.age >= 18f);
            var b = sim.State.notables.First(n => n.alive && n.age >= 18f && n != a && n.partnerId != a.id && n.parentId != a.id && a.parentId != n.id);
            foreach (var n in sim.State.notables) n.bonds.Clear();
            sim.State.bondsSeeded = false;
            a.friendId = b.id; b.friendId = a.id;
            sim.Step();
            Assert.Greater(sim.Warmth(a.id, b.id), SimCore.LetGoAt, "the old friend is a bond now");
            Assert.AreEqual(b.id, a.friendId, "and still the friend");
        }
    }
}
