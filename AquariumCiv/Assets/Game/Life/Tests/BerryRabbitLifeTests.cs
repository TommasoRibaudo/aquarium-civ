using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#430 (B17.c, B17.d): the drying mat only in the camp and the village (owner 2026-12-01: taken down in the town), its season
    /// and its darkening; the snare only with the Keeper's rabbits placed, 1 check in 3 a catch, a catch counted as a hunt's and never below
    /// the rabbits' floor.</summary>
    public class BerryRabbitLifeTests
    {
        static readonly (float dx, float dz)[] Spots = { (0.9f, 0f), (-1.2f, 0.8f), (1.6f, -0.9f), (-0.4f, -1.3f), (2.2f, 0.6f), (0.2f, 1.4f) };

        /// <summary>A green land round the camp (as EcoHuntTests.Herd), with <paramref name="rabbits"/> rabbits placed (0: none).</summary>
        static SimCore Land(int seed, int rabbits)
        {
            var cfg = new SimConfig { ecology = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            sim.State.newStart = new NewStartState(); sim.State.food = 20f; sim.State.wood = 4f;
            for (int i = 0; i < 12; i++) { var s = Spots[i % Spots.Length]; sim.DebugMistBig(sim.EcoGround.campX + s.dx, sim.EcoGround.campZ + s.dz); sim.Advance(1.0 / 12); }
            if (rabbits > 0) sim.DebugAddRabbits(rabbits);
            return sim;
        }

        // ================================================================== B17.c the drying mat
        [Test]
        public void NoMatInTheTown_AnyMonthOrHour()
        {
            for (int m = 0; m < 12; m++)
                for (float h = 0f; h < 24f; h += 0.5f)
                    Assert.AreEqual(BerryRabbitLife.MatStage.None, BerryRabbitLife.StageAt(Era.Town, m, h, true), $"month {m}, {h} h");
            Assert.IsFalse(BerryRabbitLife.MatEra(Era.Town));
            Assert.IsFalse(BerryRabbitLife.SpreadDue(Era.Town, BerryRabbitLife.SpreadMonth, BerryRabbitLife.SpreadHour + 0.2f, true));
            Assert.IsFalse(BerryRabbitLife.SackDue(Era.Town, BerryRabbitLife.SackMonth, BerryRabbitLife.SackHour - 0.2f, true));
        }

        [Test]
        public void TheMatIsTakenDown_WhenTheBoxBecomesATown()
        {
            float noon = 12f;
            Assert.AreEqual(BerryRabbitLife.MatStage.Drying, BerryRabbitLife.StageAt(Era.Village, BerryRabbitLife.SpreadMonth, noon, true), "the village dries berries on the mat");
            var sim = Land(5, 0);
            sim.State.era = Era.Village;
            Assert.AreEqual(BerryRabbitLife.MatStage.Drying, BerryRabbitLife.StageAt(sim.State.era, BerryRabbitLife.SpreadMonth, noon, true));
            sim.State.era = Era.Town; // the same day, once the box is a town: the mat is gone
            Assert.AreEqual(BerryRabbitLife.MatStage.None, BerryRabbitLife.StageAt(sim.State.era, BerryRabbitLife.SpreadMonth, noon, true));
        }

        [Test]
        public void TheMat_LateSummerToEarlyAutumn_InTheCampAndTheVillage()
        {
            foreach (var era in new[] { Era.Camp, Era.Village })
            {
                Assert.AreEqual(BerryRabbitLife.MatStage.Laid, BerryRabbitLife.StageAt(era, 7, 8f, true), "laid out, empty, before the spread");
                Assert.AreEqual(BerryRabbitLife.MatStage.Drying, BerryRabbitLife.StageAt(era, 7, 15f, true));
                Assert.AreEqual(BerryRabbitLife.MatStage.Drying, BerryRabbitLife.StageAt(era, 8, 9f, true), "still drying the next morning");
                Assert.AreEqual(BerryRabbitLife.MatStage.None, BerryRabbitLife.StageAt(era, 8, 14f, true), "sacked to the stash");
                foreach (int m in new[] { 0, 3, 5, 6, 9, 10, 11 }) Assert.AreEqual(BerryRabbitLife.MatStage.None, BerryRabbitLife.StageAt(era, m, 12f, true), "month " + m);
                Assert.AreEqual(BerryRabbitLife.MatStage.None, BerryRabbitLife.StageAt(era, 7, 15f, false), "no berries, no mat");
                Assert.IsTrue(BerryRabbitLife.SpreadDue(era, 7, BerryRabbitLife.SpreadHour + 0.2f, true));
                Assert.IsTrue(BerryRabbitLife.SackDue(era, 8, BerryRabbitLife.SackHour - 0.2f, true));
            }
        }

        [Test]
        public void ThePatchDarkensOverTheDays()
        {
            float prev = -1f;
            for (float h = 0f; h <= 24f + BerryRabbitLife.SackHour; h += 1f)
            {
                int m = h < 24f - BerryRabbitLife.SpreadHour ? 7 : 8;
                float hour = m == 7 ? BerryRabbitLife.SpreadHour + h : h - (24f - BerryRabbitLife.SpreadHour);
                float d = BerryRabbitLife.Darkness(BerryRabbitLife.HoursDrying(m, hour));
                Assert.GreaterOrEqual(d, prev, $"{h} h on the mat");
                prev = d;
            }
            Assert.AreEqual(0f, BerryRabbitLife.Darkness(0f));
            Assert.Greater(prev, 0.6f, "nearly dry when sacked");
            Assert.AreEqual(1f, BerryRabbitLife.Darkness(100f));
        }

        // ================================================================== B17.d rabbit snares
        [Test]
        public void NoSnare_WithoutTheKeepersRabbits()
        {
            var none = Land(3, 0);
            Assert.IsFalse(none.LifeIsPlaced(LifeSpecies.Rabbits));
            Assert.IsFalse(BerryRabbitLife.CanSet(none), "no rabbits placed: no snare");
            Assert.IsFalse(BerryRabbitLife.Check(none, none.State.month, true), "and no catch either");
            var placed = Land(3, 4);
            Assert.IsTrue(placed.LifeIsPlaced(LifeSpecies.Rabbits));
            Assert.IsTrue(BerryRabbitLife.CanSet(placed));
            Assert.IsFalse(BerryRabbitLife.CanSet(null));
            Assert.IsFalse(BerryRabbitLife.CanSet(new SimCore(new SimConfig { ecology = false }, SimCore.NewWorld(3, new SimConfig { ecology = false }))), "the ecology off: no snares");
        }

        [Test]
        public void ACatch_CountsAsAHunt_AndRespectsTheFloor()
        {
            var sim = Land(7, 5);
            int start = sim.EcoRabbitCount, hides = sim.HidesTotal;
            Assert.Greater(start, SimCore.HuntFloor, "rabbits over the floor");
            int caught = 0;
            for (int i = 0; i < 12; i++) if (BerryRabbitLife.Check(sim, sim.State.month + i, true)) caught++;
            Assert.Greater(caught, 0, "a snare catches while the herd is over its floor");
            Assert.AreEqual(start - caught, sim.EcoRabbitCount, "each catch takes one rabbit");
            Assert.GreaterOrEqual(sim.EcoRabbitCount, SimCore.HuntFloor, "never below the floor");
            Assert.AreEqual(hides + caught, sim.HidesTotal, "each catch leaves a hide, as a hunt's does");
            Assert.AreEqual(sim.State.month, sim.State.eco.rabbitCatchDay, "a catch day, as a hunt's (rabbit stew, the spit)");
        }

        [Test]
        public void AtTheFloor_TheLoopIsAlwaysEmpty()
        {
            var sim = Land(11, 2);
            Assert.AreEqual(SimCore.HuntFloor, sim.EcoRabbitCount, "the founding pair is the floor");
            for (int i = 0; i < 20; i++) Assert.IsFalse(BerryRabbitLife.Check(sim, sim.State.month + i, true), "check " + i);
            Assert.AreEqual(SimCore.HuntFloor, sim.EcoRabbitCount);
        }

        [Test]
        public void TwoChecksInThree_AreEmpty()
        {
            int n = 3000, hits = Enumerable.Range(0, n).Count(d => BerryRabbitLife.Roll(1234, d));
            Assert.AreEqual(1f / 3f, hits / (float)n, 0.03f);
            Assert.AreEqual(BerryRabbitLife.Roll(77, 40), BerryRabbitLife.Roll(77, 40), "seeded: the view and a reload agree");
        }
    }
}
