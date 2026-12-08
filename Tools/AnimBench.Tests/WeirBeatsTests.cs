// #432 (animation-specs B19): the weir's build and the morning lift, on the game's own scene builders (View/Beats/WeirScenes.cs), and
// their AnimBench clips (432-weir-build, 432-weir-lift, 432-weir-lift-empty).
using System.IO;
using System.Linq;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;

namespace AnimBenchTests
{
    public class WeirBeatsTests
    {
        static readonly Vector2 Centre = new Vector2(0.3f, -0.4f), Down = new Vector2(0f, -1f), Bank = new Vector2(0.45f, -0.4f);
        static readonly Vector2 AtA = new Vector2(0.9f, -0.8f), AtB = new Vector2(1.0f, -0.5f);

        static CampScene Lift(int fish) => WeirScenes.WeirLift(1, AtA, 2, AtB, Centre, Down, Bank, fish, 0f);

        static bool Covered(CampScene s, int m, float from, float to)
        {
            for (float u = from; u < to; u += 0.05f) if (!s.parts[m].Any(p => u >= p.from && u < p.to)) return false;
            return true;
        }

        [Test]
        public void TheLift_TwoLiftTogether_KneeDeep_AndTheWaterPoursDown()
        {
            var s = Lift(2);
            Assert.AreEqual(CampUse.WeirLift, s.use);
            Assert.AreEqual(2, s.Count, "two villagers");
            var lifts = s.parts.Select(l => l.Single(p => p.pose == (CampPoseFn)WeirScenes.BendLiftPose)).ToList();
            Assert.AreEqual(lifts[0].from, lifts[1].from, 1e-4f, "they lift together");
            Assert.AreEqual(s.a, lifts[0].from, 1e-4f);
            // either side of the trap, in the water (inside the canal's 0.1 u, a little either way)
            var trap = WeirScenes.TrapAt(Centre, Down);
            Assert.Greater((lifts[0].pos - lifts[1].pos).magnitude, 0.1f, "either side of the trap");
            foreach (var p in lifts) Assert.Less((p.pos - trap).magnitude, 0.09f, "at the trap");
            // the pose: lean 35 at the bend's bottom, the arms x 60 -> 120 over 0.8 s
            var pose = DollPose.Rest;
            WeirScenes.BendLiftPose(ref pose, WeirScenes.BendSeconds - 0.01f, 2f);
            Assert.AreEqual(35f, pose.lean, 2f, "bend: lean 35");
            Assert.AreEqual(60f, pose.armR.x, 3f, "the hands down at the trap");
            Assert.Less(pose.offset.y, -0.03f, "knee-deep");
            pose = DollPose.Rest;
            WeirScenes.BendLiftPose(ref pose, WeirScenes.BendSeconds + WeirScenes.LiftSeconds, 2f);
            Assert.AreEqual(120f, pose.armR.x, 0.5f, "lifted: arms x 120");
            Assert.AreEqual(0f, pose.lean, 1f, "straightened");
            var drops = s.fx.Where(f => f.kind == CampFxKind.Droplets && f.count == 10).ToList();
            Assert.AreEqual(1, drops.Count, "Droplets 10 as it clears the water (aimed down: CampLife.Fire)");
            Assert.That(drops[0].time, Is.InRange(s.a + WeirScenes.BendSeconds, s.a + WeirScenes.BendSeconds + WeirScenes.LiftSeconds));
        }

        [Test]
        public void WithFish_TheyCarryItToTheBank_TipItIn_AndSetTheTrapBack()
        {
            var s = Lift(3);
            Assert.AreEqual(3, s.kind);
            Assert.Greater(s.d, s.a, "the carry after the look");
            Assert.Greater(s.b, s.d, "the tip after the carry");
            Assert.Greater(s.c, s.b, "the trap back in after the tip");
            Assert.IsTrue(s.parts.All(l => l.Any(p => p.pose == (CampPoseFn)WeirScenes.TipPose)), "both tip it in");
            var basket = s.p1;
            foreach (var l in s.parts)
            {
                var tip = l.Single(p => p.pose == (CampPoseFn)WeirScenes.TipPose);
                Assert.Less((tip.pos - basket).magnitude, 0.09f, "at the bank basket");
            }
            Assert.IsTrue(s.fx.Any(f => f.kind == CampFxKind.WaterRing && Mathf.Abs(f.time - s.c) < 1e-3f), "the trap back in: a Ring");
            Assert.That(s.Length, Is.InRange(18f, 30f), "B19: about 25 s with the walk there");
            for (int m = 0; m < 2; m++) Assert.IsTrue(Covered(s, m, s.parts[m][0].from, s.Length - 0.05f), $"member {m} is in the scene throughout (no gap back to the plan)");
            Assert.IsTrue(s.parts.All(l => l.Last().pose == (CampPoseFn)WeirScenes.StandBackPose), "the end beat: they stand back on the bank");
        }

        [Test]
        public void Empty_TheyLookAtEachOther_Shrug_AndPutItStraightBack()
        {
            var s = Lift(0);
            Assert.AreEqual(0, s.kind);
            Assert.AreEqual(-1f, s.b, "no tip");
            Assert.IsFalse(s.parts.Any(l => l.Any(p => p.pose == (CampPoseFn)WeirScenes.TipPose || p.pose == (CampPoseFn)WeirScenes.CarryPose)), "nothing carried");
            var shrugs = s.parts.Select(l => l.Single(p => p.pose == (CampPoseFn)WeirScenes.ShrugPose)).ToList();
            Assert.AreEqual(2, shrugs.Count, "both shrug");
            // before the shrug they face each other
            for (int m = 0; m < 2; m++)
            {
                var look = s.parts[m].Last(p => p.to <= shrugs[m].from + 1e-3f && p.pose == (CampPoseFn)WeirScenes.HoldPose);
                Assert.Less((look.face - s.parts[1 - m].First(p => p.pose == (CampPoseFn)WeirScenes.BendLiftPose).pos).magnitude, 1e-3f, "they look at each other");
            }
            Assert.Less(s.Length, Lift(2).Length, "an empty morning is shorter");
            for (int m = 0; m < 2; m++) Assert.IsTrue(Covered(s, m, s.parts[m][0].from, s.Length - 0.05f), $"member {m} is in the scene throughout");
        }

        [Test]
        public void TheBuild_DrivesEveryStake_WithARing_ThenSetsTheTrap()
        {
            var s = WeirScenes.WeirBuild(new[] { 1, 2 }, new[] { AtA, AtB }, Centre, Down, Bank, 0f);
            Assert.AreEqual(CampUse.WeirBuild, s.use);
            int stakes = 0;
            for (int side = -1; side <= 1; side += 2)
                stakes += Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(WeirScenes.ArmEnd(side), WeirScenes.ArmTip(side)) / WeirScenes.StakeGap) + 1);
            var driven = s.parts.SelectMany(l => l).Where(p => p.pose == (CampPoseFn)WeirScenes.StakePose || p.pose == (CampPoseFn)WeirScenes.StakeOnPose).ToList(); // #917: the stakes after the first, on the beat
            Assert.AreEqual(stakes, driven.Count, "every stake driven");
            foreach (var d in driven)
                for (int q = 0; q < WeirScenes.StakeStrikes; q++)
                    Assert.IsTrue(s.fx.Any(f => f.kind == CampFxKind.WaterRing && Mathf.Abs(f.time - (d.from + (q + 0.86f) * WeirScenes.StrikeEvery)) < 1e-3f), $"a Ring on strike {q} at {d.from:0.00}s");
            Assert.IsTrue(s.parts.All(l => l.Any(p => p.pose == (CampPoseFn)WeirScenes.StakePose)), "both drive stakes");
            Assert.Greater(s.b, s.a); Assert.Greater(s.c, s.b, "stakes, wattle, then the trap");
            for (int m = 0; m < 2; m++) Assert.IsTrue(Covered(s, m, 0f, s.Length - 0.05f), $"builder {m} is in the scene throughout");
        }

        [Test]
        public void TheClips_StepTheScenes()
        {
            foreach (var name in new[] { "432-weir-build", "432-weir-lift", "432-weir-lift-empty" })
            {
                var path = Path.Combine(TestContext.CurrentContext.TestDirectory, "..", "..", "..", "..", "AnimBench", "clips", name + ".json");
                Assert.IsTrue(File.Exists(path), name);
                StringAssert.Contains("\"pose\": \"Weir", File.ReadAllText(path), $"{name} steps the weir's poses");
            }
        }
    }
}
