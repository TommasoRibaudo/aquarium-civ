// #441 B21: the people's beats at the howl, the eyes and the white wolf: pure tests (NUnit 3 classic asserts; UnityEngine maths only), so
// Tools/AnimBench runs them too.
using AquariumCiv.Sim.Eco;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    public class HowlBeatsTests
    {
        static DollPose Sit()
        {
            var p = DollPose.Rest;
            p.offset.y = -0.03f; p.squash = 0.78f; p.lean = 6f; p.armL = new Vector3(35f, 0f, -10f); p.armR = new Vector3(35f, 0f, 10f);
            return p;
        }

        [Test]
        public void Listen_ASitterTurnsOnlyTheHead_AStanderAllTheWay_BackAfter()
        {
            var s = Sit(); HowlBeats.Listen(ref s, 2f, 5f, 120f, HowlBeats.Sitting(Sit()));
            Assert.IsTrue(HowlBeats.Sitting(Sit()));
            Assert.AreEqual(WolfNight.SitTurnMax, s.yaw, 0.01f, "a sitter turns at most 50");
            var st = DollPose.Rest; HowlBeats.Listen(ref st, 2f, 5f, 120f, false);
            Assert.AreEqual(120f, st.yaw, 0.01f, "a stander turns all the way");
            var late = DollPose.Rest; HowlBeats.Listen(ref late, 5f, 5f, 120f, false);
            Assert.AreEqual(0f, late.yaw, 0.01f, "turned back by the end");
            var early = DollPose.Rest; HowlBeats.Listen(ref early, 0.1f, 5f, 120f, false);
            Assert.Less(early.yaw, 60f, "the turn eases in over 0.4 s");
        }

        [Test]
        public void TheKid_StandsCupsHowlsUp_IsPulledDown_Grins()
        {
            float howlMid = WolfNight.KidStand + WolfNight.KidCup + 1f;
            var p = Sit(); HowlBeats.KidHowlBack(ref p, howlMid, 1f);
            Assert.AreEqual(0f, p.offset.y, 1e-3f, "standing");
            Assert.AreEqual(130f, p.armL.x, 0.5f, "both hands cupped (x 130)");
            Assert.AreEqual(130f, p.armR.x, 0.5f);
            Assert.Less(p.lean, -10f, "the head up: tipped back");
            var sat = Sit(); HowlBeats.KidHowlBack(ref sat, WolfNight.PullAt - WolfNight.KidFrom + WolfNight.PullDown + 0.6f, 1f);
            Assert.Less(sat.offset.y, -0.02f, "pulled down: sitting again");
            Assert.Less(sat.armR.x, 60f, "the hands down");
            float grinMid = WolfNight.GrinAt - WolfNight.KidFrom + 0.4f;
            var g = Sit(); HowlBeats.KidHowlBack(ref g, grinMid, 1f);
            var plain = Sit();
            Assert.Less(g.lean, plain.lean - 3f, "the grin: a lean back");
            var after = Sit(); HowlBeats.KidHowlBack(ref after, WolfNight.KidEnd, 1f);
            Assert.AreEqual(plain.offset.y, after.offset.y, 1e-3f, "back to the sit at the end");
        }

        [Test]
        public void TheGrownUp_ReachesThenTugsDown_OnTheKidsSide()
        {
            var r = Sit(); HowlBeats.PullDown(ref r, 0.25f, 1f);
            Assert.Greater(r.armR.x, 85f, "the arm up to the kid's arm");
            var tug = Sit(); HowlBeats.PullDown(ref tug, 0.5f, 1f);
            Assert.Less(tug.armR.x, r.armR.x, "then down");
            var l = Sit(); HowlBeats.PullDown(ref l, 0.25f, -1f);
            Assert.Greater(l.armL.x, 85f, "the left arm when the kid is on the left");
            var done = Sit(); HowlBeats.PullDown(ref done, 1f, 1f);
            Assert.AreEqual(Sit().armR.x, done.armR.x, 0.5f, "back to the loop");
        }

        [Test]
        public void TheStick_WindUpBack_ThenThrownForward_AtTheRelease()
        {
            var w = Sit(); HowlBeats.StickThrow(ref w, WolfNight.StickWind - 0.01f);
            Assert.Less(w.armR.x, 0f, "the wind-up: the arm back");
            var t = Sit(); HowlBeats.StickThrow(ref t, WolfNight.StickWind + 0.15f);
            Assert.AreEqual(105f, t.armR.x, 1f, "thrown forward");
            Assert.AreEqual(WolfNight.StickWind + WolfNight.StickT, HowlBeats.StickLands, 1e-4f, "the stick's 0.4 s arc");
            var end = Sit(); HowlBeats.StickThrow(ref end, 1.39f);
            Assert.AreEqual(Sit().armR.x, end.armR.x, 1f, "back to the loop");
        }

        [Test]
        public void TheLift_TakesPointSixSeconds_AndHolds()
        {
            Assert.AreEqual(WolfNight.LiftSeconds, HowlBeats.RideUp.StartOf(BeatPhase.Hold), 1e-4f);
            Assert.AreEqual(WolfNight.LiftSeconds, HowlBeats.CarryLift.StartOf(BeatPhase.Hold), 1e-4f);
            var k = DollPose.Rest; HowlBeats.RideUp.Apply(ref k, 5f);
            Assert.AreEqual(HowlBeats.RideUpY, k.offset.y, 1e-4f, "on the back, held");
            foreach (var n in new[] { "ListenSit", "ListenStand", "KidHowlBack", "PullDownR", "PullDownL", "StickThrow", "CarryLift", "RideUp" })
                Assert.IsNotNull(HowlBeats.PoseOf(n), n);
        }
    }
}
