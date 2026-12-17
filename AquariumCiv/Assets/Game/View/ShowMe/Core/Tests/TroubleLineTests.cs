using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.View.ShowMe.Tests
{
    /// <summary>#1013 (people-and-narrator B7, "troubles shown first"): a trouble's line comes after the box has shown it for a while,
    /// from someone living it, at most once a visit (the 300 s repeat is gone), and one line when it ends; a full box stops asking for a
    /// house; nobody asks for "more hands".</summary>
    public class TroubleLineTests
    {
        static BubbleRules NoWarmUp => new BubbleRules { warmUpSeconds = 0f };

        static SimCore LeanVillage()
        {
            var sim = ShowMeTests.SimIn(Era.Village, 7);
            sim.State.food = 0f; // under the lean line (FoodLowPerPerson a head)
            Assume.That(sim.NextWant().foodLow, "a lean village");
            return sim;
        }

        static List<(double t, WorldBubble b)> Visit(WorldBubbles wb, double from, double seconds)
        {
            var got = new List<(double, WorldBubble)>();
            for (double s = from; s < from + seconds; s++) { var b = wb.Next(s); if (b != null) got.Add((s, b)); }
            return got;
        }

        [Test]
        public void ALeanTimeIsSaidOnceAVisit_AfterItHasShown_BySomeoneLivingIt()
        {
            var sim = LeanVillage();
            bool living = false;
            var wb = new WorldBubbles(sim, NoWarmUp) { LivingIt = c => living };
            var early = Visit(wb, 0, 400);
            Assert.IsFalse(early.Any(x => x.b.source == BubbleSource.Want && x.b.wantCase == WantCase.FoodLow), "nobody on screen is living it: no line");
            living = true;
            var got = Visit(wb, 400, 3600);
            var lean = got.Where(x => x.b.source == BubbleSource.Want && x.b.wantCase == WantCase.FoodLow).ToList();
            foreach (var (t, b) in got) TestContext.WriteLine($"{t,6}s {b}");
            Assert.AreEqual(1, lean.Count, "once a visit, not every five minutes");
            Assert.GreaterOrEqual(lean[0].t, wb.rules.troubleShownSeconds, "the box shows it first");
        }

        [Test]
        public void ATroubleSaidThatEnds_GetsOneLine_AndNoneIfItWasNeverSaid()
        {
            var sim = LeanVillage();
            var wb = new WorldBubbles(sim, NoWarmUp);
            var first = Visit(wb, 0, 1200);
            Assume.That(first.Any(x => x.b.source == BubbleSource.Want && x.b.wantCase == WantCase.FoodLow), "the lean time was said");
            sim.State.food = sim.FoodCap; // the stores are full again
            var after = Visit(wb, 1200, 1200);
            var solved = after.Where(x => x.b.solved).ToList();
            Assert.AreEqual(1, solved.Count, "one line when it ends");
            Assert.AreEqual(WantCase.FoodLow, solved[0].b.wantCase);
            Assert.IsFalse(after.Any(x => x.b.source == BubbleSource.Want && !x.b.solved && x.b.wantCase == WantCase.FoodLow), "no lean line once it's over");

            var quiet = LeanVillage();
            var wb2 = new WorldBubbles(quiet, NoWarmUp) { LivingIt = c => false };
            Visit(wb2, 0, 600);
            quiet.State.food = quiet.FoodCap;
            Assert.IsFalse(Visit(wb2, 600, 600).Any(x => x.b.solved), "a trouble nobody spoke of ends without a line");
        }

        [Test]
        public void AFullBoxStopsAskingForAHouse()
        {
            var sim = ShowMeTests.SimIn(Era.Town, 1234);
            sim.State.population = sim.Housing + 4; // crowded
            sim.Config.buildingSlots = sim.State.buildings.Count; // and nowhere left to build
            var w = sim.NextWant();
            Assume.That(w.crowded && w.stop == WantStop.Full, $"a crowded, full town (crowded {w.crowded}, stop {w.stop})");
            for (int seed = 0; seed < 8; seed++)
                Assert.IsFalse(PeopleVoice.WantLines(sim, seed).Any(l => l.kind == WantCase.Crowded), "no house asked for in a full box");
        }

        [Test]
        public void NobodyAsksForMoreHands()
        {
            foreach (var era in new[] { Era.Village, Era.Town })
            {
                var sim = ShowMeTests.SimIn(era, 7);
                for (int seed = 0; seed < 12; seed++)
                    foreach (var l in PeopleVoice.WantLines(sim, seed))
                        StringAssert.DoesNotContain("more hands", l.text);
            }
        }
    }
}
