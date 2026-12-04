// #429 B16.b spearing and the line's slower bites near the fish floor: pure tests of the schedules and the poses (UnityEngine maths only),
// run in Unity EditMode and in Tools/AnimBench.Tests.
using AquariumCiv.Life;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    public class SpearBeatsTests
    {
        [Test]
        public void TheLineBitesSlowerNearTheFloor_AndNotAtAllAtIt()
        {
            float full = 0f, low = 0f; int keys = 200;
            for (int key = 0; key < keys; key++)
            {
                for (int k = 0; k < 6; k++) Assert.AreEqual(FishBeats.BiteAt(key, k), FishBeats.BiteAt(key, k, 1f), 1e-4f, "a full pond bites as before #429");
                full += FishBeats.BiteAt(key, 5, 1f) - FishBeats.BiteAt(key, 0, 1f);
                low += FishBeats.BiteAt(key, 5, 0.25f) - FishBeats.BiteAt(key, 0, 0.25f);
                Assert.IsTrue(float.IsPositiveInfinity(FishBeats.BiteAt(key, 0, 0f)), "at the floor nothing bites");
                Assert.AreEqual(-1, FishBeats.BiteIndexAt(key, 600f, 0f));
                Assert.AreEqual(0, FishBeats.CatchesBy(key, 600f, 0f));
                var pose = DollPose.Rest;
                FishBeats.Apply(ref pose, 30f, key, 60f, 0f); // still waits with the rod out: no exception, no bite
                Assert.AreEqual(0f, pose.hit);
            }
            Assert.That(low / full, Is.InRange(2.8f, 5.5f), "at a rate of 0.25 the bites come about four times further apart");
        }

        [Test]
        public void AGroupThatDoesNotBiteEndsInAPlainTug()
        {
            // a group that does not bite at a low rate ends in a plain tug: the arm still tugs at the bite tug's time
            int key = 7; float rate = 0.2f;
            int plain = 0;
            for (int k = 0; k < 6; k++)
            {
                float b = FishBeats.BiteAt(key, k, 1f);
                if (FishBeats.BiteIndexAt(key, b + 0.01f, rate) >= 0 && Mathf.Abs(FishBeats.BiteAt(key, FishBeats.BiteIndexAt(key, b + 0.01f, rate), rate) - b) < 1e-3f) continue;
                Assert.Greater(FishBeats.Tug(key, b, rate), 1f, $"group {k} at {b:0.0}s: a plain tug, not nothing");
                plain++;
            }
            Assert.Greater(plain, 0);
        }

        [Test]
        public void StrikesComeAfterAStillWait_8To14SecondsApart()
        {
            for (int key = 0; key < 300; key++)
            {
                Assert.That(SpearBeats.StrikeAt(key, 0), Is.InRange(SpearBeats.FirstMin, SpearBeats.FirstMax));
                for (int k = 1; k < 8; k++) Assert.That(SpearBeats.StrikeAt(key, k) - SpearBeats.StrikeAt(key, k - 1), Is.InRange(SpearBeats.GapMin, SpearBeats.GapMax));
                // the wait is still: the pose does not change before the first strike
                var a = DollPose.Rest; var b = DollPose.Rest;
                SpearBeats.Apply(ref a, 0.5f, key, 60f, 1f); SpearBeats.Apply(ref b, SpearBeats.StrikeAt(key, 0) - 0.05f, key, 60f, 1f);
                Assert.AreEqual(a.armR, b.armR); Assert.AreEqual(a.lean, b.lean);
                Assert.AreEqual(150f, a.armR.x, 1e-3f, "the spear raised");
            }
        }

        [Test]
        public void TheStrikeSnapsDownAndHits_ThenUpWithTheFishOrAShakeOfTheHead()
        {
            Assert.AreEqual(0.12f, SpearBeats.HitBeat.StartOf(BeatPhase.Contact) - SpearBeats.HitBeat.StartOf(BeatPhase.Act), 1e-4f, "150 -> 40 in 0.12 s");
            int hitKey = -1, missKey = -1;
            for (int key = 0; key < 500 && (hitKey < 0 || missKey < 0); key++)
            {
                if (SpearBeats.Hit(key, 0, 1f)) { if (hitKey < 0) hitKey = key; }
                else if (missKey < 0) missKey = key;
            }
            float t0 = SpearBeats.StrikeAt(hitKey, 0);
            var p = DollPose.Rest;
            SpearBeats.Apply(ref p, t0 + SpearBeats.ContactAt + 0.01f, hitKey, 60f, 1f);
            Assert.AreEqual(1f, p.hit, "the Contact");
            Assert.AreEqual(40f, p.armR.x, 1e-3f); Assert.AreEqual(30f, p.lean, 1e-3f);
            Assert.IsTrue(SpearBeats.FishOnSpear(hitKey, t0 + SpearBeats.ContactAt + 0.6f, 60f, 1f, out _), "a fish on the spear");
            Assert.IsTrue(SpearBeats.FishOnSpear(hitKey, t0 + SpearBeats.FishUpUntil - 0.05f, 60f, 1f, out _), "held up 1.2 s");
            Assert.IsFalse(SpearBeats.FishOnSpear(hitKey, t0 + SpearBeats.FishUpUntil + 0.05f, 60f, 1f, out _));
            Assert.Greater(SpearBeats.SpearUp(t0 + SpearBeats.ContactAt + 1f, hitKey, 60f, 1f), 45f, "the spear points up with the catch");
            Assert.AreEqual(1, SpearBeats.HitsBy(hitKey, t0 + 3f, 1f));
            Assert.AreEqual(0, SpearBeats.HitsBy(hitKey, t0 + 3f, 0f), "at the floor the same strike misses");

            float m0 = SpearBeats.StrikeAt(missKey, 0);
            Assert.IsFalse(SpearBeats.FishOnSpear(missKey, m0 + SpearBeats.ContactAt + 0.6f, 60f, 1f, out _), "a miss comes up empty");
            float most = 0f;
            for (float t = m0 + SpearBeats.ContactAt; t < m0 + SpearBeats.MissBeat.Duration; t += 0.01f)
            {
                var q = DollPose.Rest; SpearBeats.Apply(ref q, t, missKey, 60f, 1f);
                most = Mathf.Max(most, Mathf.Abs(q.yaw));
            }
            Assert.AreEqual(SpearBeats.ShakeDeg, most, 1.5f, "the head shaken +-20");
        }

        [Test]
        public void TheEndBeatHoldsTheCatchOnTheStick_OnlyAfterAHit()
        {
            int key = 0; while (!SpearBeats.Hit(key, 0, 1f)) key++;
            float after = SpearBeats.StrikeAt(key, 0) + 3f;
            Assert.IsTrue(SpearBeats.HoldsFish(key, after, 0.5f, 1f));
            Assert.IsFalse(SpearBeats.HoldsFish(key, after, 5f, 1f), "not before the end beat");
            Assert.IsFalse(SpearBeats.HoldsFish(key, after, 0.5f, 0f), "nothing caught at the floor");
        }

        [Test]
        public void TheRackPuffsEveryEightTenths_AndTheHangerFansAfterHanging()
        {
            Assert.AreEqual(5, RackSmokeBeats.PuffsBetween(0f, 4.01f));
            Assert.AreEqual(0, RackSmokeBeats.PuffsBetween(0.81f, 1.59f));
            var a = DollPose.Rest; RackSmokeBeats.HangAndFan(ref a, RackSmokeBeats.ReachSeconds * 0.5f);
            Assert.AreEqual(RackSmokeBeats.ReachHigh, a.armR.x, 1e-3f, "a reach to the bar");
            float lo = 999f, hi = -999f;
            for (float t = FishRackSpot.HangSeconds + 0.3f; t < FishRackSpot.HangSeconds + FishRackSpot.FanSeconds; t += 0.01f)
            {
                var p = DollPose.Rest; RackSmokeBeats.HangAndFan(ref p, t);
                lo = Mathf.Min(lo, p.armR.z); hi = Mathf.Max(hi, p.armR.z);
                Assert.Greater(p.lean, 10f, "bent over the low fire");
            }
            Assert.AreEqual(RackSmokeBeats.FanIn, lo, 1f); Assert.AreEqual(RackSmokeBeats.FanOut, hi, 1f);
        }
    }
}
