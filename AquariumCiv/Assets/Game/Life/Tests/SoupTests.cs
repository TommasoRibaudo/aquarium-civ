using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#1101 (docs/design/animation-specs.md B98): one pot, one set of rules for the soup.</summary>
    public class SoupTests
    {
        static SoupPhase Fresh(float h) => Soup.At(false, true, false, h).phase;
        static SoupPhase Kept(float h) => Soup.At(true, true, false, h).phase;

        [Test]
        public void TheDay_FreshEachTime()
        {
            foreach (float h in new[] { 0f, 7f, 12f, 14.9f, 19.4f, 23.9f }) Assert.AreEqual(SoupPhase.Away, Fresh(h), $"{h} h");
            Assert.AreEqual(SoupPhase.Filling, Fresh(15.5f));
            Assert.AreEqual(SoupPhase.Cooking, Fresh(17f));
            Assert.AreEqual(SoupPhase.Serving, Fresh(18.8f));
        }

        [Test]
        public void TheDay_KeptGoing_NeverLeavesTheFire_AndIsNeverEmpty()
        {
            for (float h = 0f; h <= 24f; h += 0.1f)
            {
                var s = Soup.At(true, true, false, h);
                Assert.IsTrue(s.OverFire, $"{h} h");
                Assert.GreaterOrEqual(s.level, Soup.LeftNextDay - 1e-4f, $"{h} h");
            }
            Assert.AreEqual(SoupPhase.KeptWarm, Kept(8f));
            Assert.AreEqual(SoupPhase.Filling, Kept(15.5f));
            Assert.AreEqual(SoupPhase.Cooking, Kept(17f));
            Assert.AreEqual(SoupPhase.Serving, Kept(18.8f));
            Assert.AreEqual(SoupPhase.KeptWarm, Kept(20f));
        }

        [Test]
        public void TheLevelNeverJumps([Values] bool kept)
        {
            float was = Soup.At(kept, true, false, 0f).level;
            for (float h = 0.02f; h <= 24f; h += 0.02f)
            {
                float now = Soup.At(kept, true, false, h).level;
                Assert.AreEqual(was, now, 0.05f, $"{h} h");
                was = now;
            }
            Assert.AreEqual(was, Soup.At(kept, true, false, 0f).level, 0.01f, "midnight");
        }

        [Test]
        public void TheSpitHasTheFire_AndNoFireMeansNoSoup()
        {
            for (float h = 0f; h <= 24f; h += 0.5f)
            {
                Assert.IsTrue(Soup.At(false, true, true, h).Away, $"fresh, spit, {h} h");
                Assert.IsFalse(Soup.At(true, true, true, h).Away, $"kept, spit, {h} h: still full");
                Assert.IsTrue(Soup.At(false, false, false, h).Away); Assert.IsTrue(Soup.At(true, false, false, h).Away);
            }
            var s = Soup.At(true, true, true, 18f);
            Assert.IsTrue(s.beside); Assert.IsFalse(s.OverFire); Assert.IsFalse(s.Boiling); Assert.Greater(s.level, 0f);
        }

        static SimCore Camp(int seed)
        {
            var cfg = new SimConfig { settle = true, moments = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            for (int m = 0; m < 24; m++) sim.Step();
            return sim;
        }

        [Test]
        public void ThePickStaysUntilTheKeeperPicksAgain()
        {
            var sim = Camp(3);
            Assert.IsFalse(sim.SoupKept(sim.State.month), "before any pick: fresh each time");
            sim.DebugSupper(SupperPick.Pot);
            Assert.IsTrue(sim.SoupKept(sim.State.month)); Assert.IsTrue(sim.SoupKept(sim.State.month + 60));
            sim.DebugSupper(SupperPick.Baskets);
            Assert.IsFalse(sim.SoupKept(sim.State.month + 60));
        }

        [Test]
        public void NoChoiceLeavesAPot_AndAnOldSavesBigPotIsDropped()
        {
            foreach (var d in DilemmaDefs.All.Concat(SmallChoices.All))
                foreach (var o in d.options) { Assert.AreNotEqual(ConsequenceKind.StewPot, o.prop, d.id); Assert.AreNotEqual(ConsequenceKind.StewPot, o.prop2, d.id); }
            var sim = Camp(3);
            (sim.State.consequenceProps ??= new()).Add(new ConsequenceProp { id = 77, kind = ConsequenceKind.StewPot, placed = true });
            var again = new SimCore(sim.Config, sim.State);
            Assert.IsFalse(again.ConsequenceProps.Any(p => p.kind == ConsequenceKind.StewPot));
        }

        /// <summary>The report: the wedding ring closed round a thing a choice left, and the dancers jumped about to dodge it.</summary>
        [Test]
        public void NoWeddingRingGoesOverAChoicesThing([Values(3, 5, 7, 11)] int seed)
        {
            var sim = Camp(seed);
            sim.DebugPlaceEveryProp();
            var things = LifePlanner.StandingThings(sim);
            Assert.Greater(things.Count, 5);
            var m = sim.DebugQueueMoment(MomentKind.Wedding);
            Assert.IsNotNull(m, "a wedding");
            var planner = LifePlanner.Wired(sim);
            HeldMomentScene sc = null;
            foreach (float h in new[] { 10f, 12f, 15f, 8f, 17f }) if ((sc = planner.StageHeldMoment(m, new ViewTime(sim.State.month, h))) != null) break;
            Assert.IsNotNull(sc, planner.LastHeldWhyNot);
            foreach (var t in things)
                Assert.AreEqual(0, OpenGround.RingHits(sc.plan.centreX, sc.plan.centreZ, sc.plan.ringRadius, (x, z) => ConsequenceFootprint.Covers(t.kind, t.x, t.z, t.yaw, x, z)),
                    $"the ring at ({sc.plan.centreX:0.00},{sc.plan.centreZ:0.00}) r {sc.plan.ringRadius:0.00} meets the {t.kind} at ({t.x:0.00},{t.z:0.00})");
        }
    }
}
