// #428 (B15) the ducks' timelines: pure tests (UnityEngine maths only), run in Unity EditMode and in Tools/AnimBench.Tests.
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    public class DuckBeatsTests
    {
        static readonly Vector2 Bank = new Vector2(0f, 0f), ToWater = new Vector2(0f, 1f);

        static DuckBeats.EggRunPlan Run() => DuckBeats.EggRun(new Vector2(-0.6f, -0.5f), Bank, ToWater, new Vector2(0.5f, 0.9f));

        static DollPose PoseAt(CampScene s, int member, float u)
        {
            var p = DollPose.Rest;
            foreach (var part in s.parts[member]) if (u >= part.from && u < part.to) { part.pose?.Invoke(ref p, u - part.from, part.Len); return p; }
            return p;
        }

        [Test]
        public void EggRun_P1_TheHandIsAtTheNestOnTheLift()
        {
            var p = Run();
            Assert.Less((p.Gatherer(p.liftAt) - p.nest).magnitude, DuckBeats.Reach + 0.01f, "the gatherer stands at the nest as the egg comes up");
            var s = DuckBeats.EggRunScene(1, p.from, new int[0], new Vector2[0], Bank, ToWater, p.duckStart, 0f, out _);
            Assert.AreEqual(1f, PoseAt(s, 0, p.liftAt + 0.02f).hit, "the lift is the contact");
            Assert.AreEqual(DuckBeats.BendLean, PoseAt(s, 0, p.liftAt - 0.01f).lean, 1f, "bent 35 at the nest");
            Assert.AreEqual(PropKind.Egg, s.parts[0].First(q => q.from <= p.liftAt && q.to > p.liftAt).prop, "the egg is in the hand");
        }

        [Test]
        public void EggRun_P2_TheDuckAnswersWithin0Point2Seconds_AndWasStillBefore()
        {
            var p = Run();
            Assert.AreEqual(DuckAct.Sit, p.Duck(p.liftAt - 0.25f).act, "on her nest before");
            Assert.Less((p.Duck(p.liftAt - 0.25f).pos - p.Duck(p.liftAt - 0.01f).pos).magnitude, 1e-4f, "still before the lift");
            var f = p.Duck(p.liftAt + 0.1f);
            Assert.AreEqual(DuckAct.Stand, f.act, "she stands up");
            Assert.Greater(f.wing, 10f, "wings out within 0.2 s");
            Assert.AreEqual(DuckAct.Charge, p.Duck(p.liftAt + DuckBeats.StandSeconds + 0.05f).act, "the charge follows the stand (0.2 s)");
        }

        [Test]
        public void EggRun_TheDuckNeverTouchesThePerson_StopsAtTheBank_AndSwimsBack()
        {
            var p = Run();
            float closest = float.MaxValue;
            for (float u = p.liftAt; u < p.Length; u += 0.01f)
                closest = Mathf.Min(closest, (p.Duck(u).pos - p.Gatherer(u)).magnitude);
            Assert.GreaterOrEqual(closest, DuckBeats.SpecFloor, "the duck stays at least 0.05 u behind");
            // the charge flaps (6 Hz) and hops (0.03 u every 0.25 s)
            var flaps = new List<float>(); float maxHop = 0f;
            for (float u = p.standEnd; u < p.duckStopAt; u += 0.01f) { flaps.Add(p.Duck(u).wing); maxHop = Mathf.Max(maxHop, p.Duck(u).hop); }
            Assert.Greater(flaps.Max() - flaps.Min(), 40f, "the wings beat");
            Assert.AreEqual(DuckBeats.HopH, maxHop, 0.004f, "hops 0.03 u");
            Assert.That(p.duckStopAt - p.standEnd, Is.InRange(1.0f, 2.0f), "about the spec's 1.5 s charge");
            Assert.Less((p.Duck(p.duckStopAt + 0.1f).pos - p.stopAt).magnitude, 1e-3f, "stops at the bank");
            Assert.Less((p.stopAt - p.bank).magnitude, 0.08f, "the stop is at the water's edge");
            Assert.AreEqual(DuckAct.Shake, p.Duck(p.duckStopAt + DuckBeats.StopSeconds + 0.1f).act, "shakes its tail");
            Assert.Less((p.Duck(p.duckHome + 0.1f).pos - p.nest).magnitude, 1e-3f, "back on the nest");
            Assert.That(p.lineStop, Is.InRange(0.4f, 0.6f), "chases about 0.6 u at most");
        }

        [Test]
        public void EggRun_RunsOutWithTheEggHeldHigh_SunkInTheWater_ThenLaughs_AndTheKidsCheer()
        {
            var p = Run();
            var s = DuckBeats.EggRunScene(1, p.from, new[] { 2, 3 }, new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f) }, Bank, ToWater, p.duckStart, 0f, out _);
            var run = PoseAt(s, 0, (p.runAt + p.bankAt) / 2f);
            Assert.AreEqual(DuckBeats.HeldHigh, run.armR.x, 0.5f, "arm x 165: the egg held high");
            Assert.Less(PoseAt(s, 0, (p.walkEnd + p.wadeEnd) / 2f).offset.y, -0.03f, "knee-deep: sunk while wading");
            Assert.IsTrue(s.parts[0].Any(q => q.style == DollStyle.Laugh && q.from >= p.runEnd), "the laugh on the bank");
            Assert.IsTrue(s.parts[1].Any(q => q.style == DollStyle.Cheer) && s.parts[2].Any(q => q.style == DollStyle.Cheer), "the kids cheer");
            int rings = s.fx.Count(f => f.kind == CampFxKind.WaterRing && f.time < p.wadeEnd);
            Assert.GreaterOrEqual(rings, Mathf.FloorToInt((p.wadeEnd - p.walkEnd) / DuckBeats.RingEvery) - 1, "a ring every step in the water");
        }

        [Test]
        public void Feathers_ThreeOrFourInSixSeconds_EachHeldUpToTheLight()
        {
            var s = DuckBeats.FeatherScene(1, new Vector2(-0.5f, -0.6f), Bank, ToWater, 0f);
            var holds = s.parts[0].Where(q => q.prop == PropKind.Feather && q.style == DollStyle.HoldUp).ToList();
            Assert.That(holds.Count, Is.InRange(3, 4));
            Assert.That(holds.Last().to - holds.First().from + DuckBeats.PickBend, Is.LessThanOrEqualTo(6.2f), "within about 6 s");
            foreach (var h in holds) Assert.AreEqual(DuckBeats.HoldLight, h.Len, 0.01f, "held up 1 s");
            Assert.AreEqual(holds.Count, s.fx.Count(f => f.anchor == CampAnchor.Hand), "a small pop into the hand each");
        }

        [Test]
        public void Arrows_ShowWhiteFromTheNextDay()
        {
            Assert.IsFalse(DuckBeats.ArrowsWhite(-1, 40), "no feathers yet");
            Assert.IsFalse(DuckBeats.ArrowsWhite(17, 17), "not on the day the feathers come");
            Assert.IsTrue(DuckBeats.ArrowsWhite(17, 18), "from the next day");
        }

        [Test]
        public void Ducklings_InALine_0Point04Apart_0Point25sLag_TheKid0Point15Behind()
        {
            var start = new Vector2(0f, -0.6f);
            var p = DuckBeats.Ducklings(start, Bank, ToWater, 4);
            Assert.AreEqual(4, p.count);
            float u = 3f; // the line waddling on the bank
            for (int i = 1; i <= p.count; i++)
            {
                float gap = p.Duckling(i - 1, u) - p.Duckling(i, u); // Duckling(0) is the mother
                Assert.AreEqual(DuckBeats.DucklingGap + DuckBeats.MotherLand * DuckBeats.DucklingLag, gap, 0.002f, $"duckling {i}: 0.04 u plus the 0.25 s lag behind the one before");
                Assert.AreEqual(p.Mother(u - DuckBeats.DucklingLag * i) - DuckBeats.DucklingGap * i, p.Duckling(i, u), 1e-5f);
            }
            Assert.AreEqual(DuckBeats.KidBehind, p.Duckling(p.count, u) - p.Kid(u), 1e-4f, "the kid 0.15 u behind the last");
            Assert.IsTrue(p.Frame(p.count, u).onLand, "the line on land");
            Assert.IsFalse(p.Frame(0, p.end - 0.1f).onLand, "the mother in the water at the end");
            Assert.LessOrEqual(p.Kid(p.end), p.landLen, "the kid stops at the edge");
        }

        [Test]
        public void Ducklings_TheKidWaddles_ThenFlapsTwiceAtTheEdge_AnotherLaughs()
        {
            var p0 = new Vector2(0f, -0.6f);
            var s = DuckBeats.DucklingScene(1, new Vector2(-0.4f, -0.9f), 2, new Vector2(0.4f, -0.9f), p0, Bank, ToWater, 4, 0f, out var p);
            float maxRoll = 0f;
            for (float u = p.kidJoin + 0.3f; u < p.kidStop; u += 0.02f) maxRoll = Mathf.Max(maxRoll, Mathf.Abs(PoseAt(s, 0, u).roll));
            Assert.AreEqual(DuckBeats.WaddleRoll, maxRoll, 0.5f, "rolls ±10");
            var w = PoseAt(s, 0, p.kidJoin + 1f);
            Assert.AreEqual(-DuckBeats.WingArms, w.armL.z, 1f); Assert.AreEqual(DuckBeats.WingArms, w.armR.z, 1f);
            Assert.IsTrue(s.parts[0].Where(q => q.from >= p.kidJoin && q.to <= p.kidStop).All(q => q.poseWalking && q.pose != null), "the waddle shows while walking");
            float lastArm = PoseAt(s, 0, p.kidJoin + 0.5f).armL.z;
            for (float u = p.kidJoin + 0.5f; u < p.kidStop; u += 0.02f) { float z = PoseAt(s, 0, u).armL.z; Assert.Less(Mathf.Abs(z - lastArm), 2f, $"no pop in the arms at {u:0.00} s (one clock over the parts)"); lastArm = z; }
            int flaps = 0; float last = 0f;
            for (float u = p.kidStop + 0.4f; u < p.kidStop + 1.4f; u += 0.01f) { float z = PoseAt(s, 0, u).armR.z; if (last > 50f && z <= 50f) flaps++; last = z; }
            Assert.AreEqual(2, flaps, "flaps twice");
            Assert.IsTrue(s.parts[1].Any(q => q.style == DollStyle.Laugh), "another kid laughs");
        }

        [Test]
        public void TheTrail_GivesPointsBackAlongTheMothersPath()
        {
            var trail = new List<Vector2> { new Vector2(0f, 0f), new Vector2(0f, -0.1f), new Vector2(-0.1f, -0.1f) };
            Assert.Less((DuckBeats.TrailPoint(trail, 0.05f) - new Vector2(0f, -0.05f)).magnitude, 1e-5f);
            Assert.Less((DuckBeats.TrailPoint(trail, 0.15f) - new Vector2(-0.05f, -0.1f)).magnitude, 1e-5f);
            Assert.Less((DuckBeats.TrailPoint(trail, 9f) - trail[2]).magnitude, 1e-5f, "the end of the trail");
        }
    }
}
