using System.Collections;
using System.IO;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #700 (B27) on the real Slice scene (1179x2556): a path is laid over the fish rack (the cheat), "Rack moves now" sends two people, who take the
    /// rack down, carry it and set it up again (the parts are drawn by RackMoveView, the people stand and pose by RackMovePlan/RackMoveBeats); when the
    /// beat ends the rack stands clear of the path with its fish back on, and four holes mark the old spot. Shots in Temp/agent/700/.
    /// </summary>
    [Category("RackMovePlay")]
    public class RackMovePlayTests : PlayTestBase
    {
        static string Dir => Shots + "700/";
        static SimCore Sim => GameClock.Instance.Sim;
        static BoxCamera Cam => Camera.main.GetComponent<BoxCamera>();

        static void Look(Vector3 world, float zoom, float pitch = 45f)
        {
            var rig = Cam;
            rig.CancelFlight();
            rig.target = world; rig.zoom = zoom; rig.pitch = pitch;
            rig.Apply();
        }

        static IEnumerator Png(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            Directory.CreateDirectory(Dir);
            File.WriteAllBytes(Dir + name + ".png", tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        static Vector3 World(BoxView box, float x, float z) => box.transform.TransformPoint(box.land.OnGround(x, z));

        [UnityTest, Timeout(900000)]
        public IEnumerator APathOverTheFishRack_TwoPeopleTakeItDownAndSetItUpOffThePath()
        {
            UseLivingLand();
            yield return OpenSlice(1179, 2556, 4242);
            var sim = Sim;
            Assert.IsTrue(sim.EcologyOn, "a living-land box");
            var box = Object.FindAnyObjectByType<BoxView>();
            var pv = PeopleView.Find();
            var planner = pv.Planner;
            var rv = RackMoveView.Ensure(box);
            var fr = FishRackView.Ensure(box);
            Assert.IsNotNull(rv); Assert.IsNotNull(fr);
            yield return WaitAtMost(() => LifeArrivalView.Instance == null || !LifeArrivalView.Instance.AnyPlaying, 20f);
            PeopleView.DebugSetHour(10f);
            yield return Frames(20);
            planner.ClearLive();
            Assert.IsTrue(planner.FirePoint(out float fx, out float fz));
            Assert.AreEqual(6, sim.DebugFishOnRack(6, pv.Now.day), "six dry fish hang on the rack");
            yield return Frames(10);
            Assert.IsTrue(rv.isActiveAndEnabled);
            float oldAngle = FishRackSpot.AngleFor(sim, fx, fz);

            // the path comes over it: by day, loaded, nothing moves yet (the rack waits for a quiet hour or the cheat)
            string laid = SimDebugPanel.DoPathOverRack(false);
            Debug.Log("[700] " + laid);
            StringAssert.Contains("path laid", laid);
            yield return Frames(30);
            Assert.IsTrue(RackSites.Pending(sim, RackKind.Fish, out float from, out float to), "the memo notes the rack on the path");
            Assert.AreEqual(oldAngle, from, 1e-4f);
            Assert.AreEqual(oldAngle, FishRackSpot.AngleFor(sim, fx, fz), 1e-4f, "by day and loaded the rack stays");
            var onPath = RackSites.PathTest(sim);
            Assert.IsTrue(CampSpots.RackOnPath(fx, fz, oldAngle, FishRackSpot.Distance, FishRackSpot.HalfDepth, FishRackSpot.HalfLength, onPath), "it stands on the path");
            Assert.IsFalse(rv.Drawing, "and nobody has started");

            // the cheat: two people, now
            StringAssert.Contains("take the rack down", SimDebugPanel.DoRackMoveNow());
            yield return Until(() => planner.RackMoveRunning, 10f, "planner.RackMoveRunning");
            Assert.IsTrue(planner.RackMoveRunning, "a rack beat is planned: " + planner.RackMoveWhy);
            planner.FirePoint(out fx, out fz);
            var oldAt = World(box, fx + Mathf.Cos(oldAngle) * FishRackSpot.Distance, fz + Mathf.Sin(oldAngle) * FishRackSpot.Distance);
            Look(oldAt + Vector3.up * 0.05f, 0.26f, 42f);
            yield return Until(() => rv.Drawing, 60f, "rv.Drawing");
            Assert.IsTrue(rv.Drawing, "the beat plays");
            Assert.IsFalse(fr.Visible, "the regular rack view stays away while it plays");
            yield return Png("700_1_antic");
            bool sawTake = false, sawCarry = false, sawPlant = false, sawRaise = false;
            for (int i = 0; i < 9000 && planner.RackMoveRunning; i++)
            {
                yield return null;
                if (!rv.Drawing) continue;
                if (!sawTake && rv.Phase == RackPhase.PullFrames) { sawTake = true; yield return Png("700_2_frames_pulled"); }
                if (!sawCarry && rv.Phase == RackPhase.Carry) { sawCarry = true; yield return Png("700_3_carry"); }
                if (!sawPlant && rv.Phase == RackPhase.Plant) { sawPlant = true; yield return Png("700_4_plant"); }
                if (!sawRaise && rv.Phase == RackPhase.Raise) { sawRaise = true; yield return Png("700_5_raise"); }
            }
            Assert.IsTrue(sawTake && sawCarry && sawPlant && sawRaise, $"every phase played (take {sawTake}, carry {sawCarry}, plant {sawPlant}, raise {sawRaise})");
            Assert.IsFalse(planner.RackMoveRunning, "the crew are let go");

            // after: off the path, the fish back on, the holes show
            yield return Frames(20);
            float newAngle = FishRackSpot.AngleFor(sim, fx, fz);
            Assert.Greater(Mathf.Abs(newAngle - oldAngle), 1e-3f, "the rack moved");
            Assert.IsFalse(CampSpots.RackOnPath(fx, fz, newAngle, FishRackSpot.Distance, FishRackSpot.HalfDepth, FishRackSpot.HalfLength, onPath), "the rack ends off the path");
            Assert.IsFalse(RackSites.Pending(sim, RackKind.Fish, out _, out _), "nothing waits to move");
            Assert.AreEqual(6, sim.FishOnRack, "its fish are back on");
            Assert.IsTrue(fr.Visible, "the regular rack is back");
            Assert.AreEqual(6, fr.FreshShown + fr.DryShown);
            Assert.AreEqual(4, rv.HolesShown, "the four holes of the old spot");
            var newAt = World(box, fx + Mathf.Cos(newAngle) * FishRackSpot.Distance, fz + Mathf.Sin(newAngle) * FishRackSpot.Distance);
            Look((oldAt + newAt) * 0.5f + Vector3.up * 0.03f, 0.3f, 48f);
            yield return Frames(6);
            yield return Png("700_6_after");
            Assert.AreEqual(1, planner.RackMovesStarted, "one beat, once");
        }

        // ------------------------------------------------------------ #961: a rack seen set up stays; no beat for a rack the camp has not got

        [UnityTest, Timeout(600000)]
        public IEnumerator ARackTheCampHasNotGot_NoBeat_AndARackPeopleSetUp_StaysDrawn() { yield return RackStays(false); }

        /// <summary>The before/after shots of #961 (Temp/agent/961/): run with <c>bash Tools/shot.sh RackMovePlayTests.RackStaysShots</c>.</summary>
        [UnityTest, Explicit("shots"), Timeout(600000)]
        public IEnumerator RackStaysShots() { yield return RackStays(true); }

        IEnumerator RackStays(bool shots)
        {
            string dir = Shots + "961/";
            IEnumerator Shot(string name)
            {
                if (!shots) yield break;
                yield return new WaitForEndOfFrame();
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                Directory.CreateDirectory(dir);
                File.WriteAllBytes(dir + name + ".png", tex.EncodeToPNG());
                Object.Destroy(tex);
            }
            yield return OpenBox(BoxStage.Camp, seed: 7, livingLand: true);
            var sim = Sim;
            Assert.IsTrue(sim.EcologyOn, "a living-land camp");
            var box = Object.FindAnyObjectByType<BoxView>();
            var pv = PeopleView.Find();
            var planner = pv.Planner;
            var rv = RackMoveView.Ensure(box);
            var cv = CampView.Ensure(box);
            Assert.IsNotNull(rv); Assert.IsNotNull(cv);
            yield return WaitAtMost(() => LifeArrivalView.Instance == null || !LifeArrivalView.Instance.AnyPlaying, 20f);
            PeopleView.DebugSetHour(10f);
            yield return Frames(20);
            planner.ClearLive();
            Assert.IsTrue(planner.FirePoint(out float fx, out float fz));

            // the camp has no hide rack: no hide ever came in and none stood (the reported camp's state, here for the hide rack)
            sim.State.eco.hidesTotal = 0; sim.State.eco.hidesDrying = 0;
            sim.State.history?.things?.RemoveAll(t => t.kind == LifePlanner.RackThing(RackKind.Hide));
            yield return Until(() => !cv.FrameShown, 5f, "no hide rack drawn");
            Assert.IsFalse(planner.RackStands(RackKind.Hide, pv.Now));
            float a0 = RackSites.Hide(sim, fx, fz);
            var at0 = World(box, fx + Mathf.Cos(a0) * LifePlanner.HideFrameDistance, fz + Mathf.Sin(a0) * LifePlanner.HideFrameDistance);
            Look(at0 + Vector3.up * 0.05f, 0.3f, 45f);
            var cleanTier = (byte[])sim.Settlement.Map.tier.Clone(); // the first patch goes again before the second (two cheat patches close the ring)
            StringAssert.Contains("path laid", SimDebugPanel.DoPathOverRack(true));
            string why = SimDebugPanel.DoRackMoveNow();
            Debug.Log("[961] " + why);
            StringAssert.Contains("#961", why, "the cheat says the rack moved unseen");
            for (int i = 0; i < 30; i++) { yield return null; Assert.IsFalse(rv.Drawing, "no beat draws a rack the camp has not got"); }
            Assert.AreEqual(0, planner.RackMovesStarted);
            Assert.IsFalse(cv.FrameShown, "and none appears");
            Assert.IsFalse(RackSites.Pending(sim, RackKind.Hide, out _, out _), "its spot moved off the path unseen");

            // a hide comes in: the rack stands; a path over it, two people move it; when the beat ends it is drawn at its new spot and stays
            System.Array.Copy(cleanTier, sim.Settlement.Map.tier, cleanTier.Length); // the first path grows back: room round the fire again
            sim.State.eco.hidesTotal = 1;
            yield return Until(() => cv.FrameShown, 5f, "the hide rack drawn once a hide came in");
            float a1 = RackSites.Hide(sim, fx, fz);
            var at1 = World(box, fx + Mathf.Cos(a1) * LifePlanner.HideFrameDistance, fz + Mathf.Sin(a1) * LifePlanner.HideFrameDistance);
            Look(at1 + Vector3.up * 0.05f, 0.3f, 45f);
            yield return Frames(4);
            yield return Shot("961_1_before");
            StringAssert.Contains("path laid", SimDebugPanel.DoPathOverRack(true));
            // the rack's memo notices a path over a standing rack on a later look (RackSites.Hide)
            yield return Until(() => planner.RackMoveRunning || RackSites.Pending(sim, RackKind.Hide, out _, out _), 5f, "the path over the standing rack is seen");
            if (!planner.RackMoveRunning) StringAssert.Contains("take the rack down", SimDebugPanel.DoRackMoveNow());
            yield return Until(() => planner.RackMoveRunning, 10f, "planner.RackMoveRunning");
            yield return Until(() => rv.Drawing, 60f, "rv.Drawing");
            Assert.IsFalse(cv.FrameShown, "the beat draws the rack while it plays");
            bool shotRaise = false;
            for (int i = 0; i < 9000 && planner.RackMoveRunning; i++)
            {
                yield return null;
                if (!shotRaise && rv.Drawing && rv.Phase == RackPhase.Raise) { shotRaise = true; yield return Shot("961_2_set_up"); }
            }
            Assert.IsFalse(planner.RackMoveRunning, "the beat ended");
            yield return Frames(10);
            float a2 = RackSites.Hide(sim, fx, fz);
            Assert.Greater(Mathf.Abs(a2 - a1), 1e-3f, "the rack moved");
            Assert.IsTrue(cv.FrameShown, "the rack people set up is drawn after the beat");
            Assert.GreaterOrEqual(sim.ThingSince(LifePlanner.RackThing(RackKind.Hide)), 0, "and noted as standing");
            sim.State.eco.hidesTotal = 0; // whatever the counts say later, a rack that stood stays
            yield return Frames(10);
            Assert.IsTrue(cv.FrameShown, "it stays");
            var at2 = World(box, fx + Mathf.Cos(a2) * LifePlanner.HideFrameDistance, fz + Mathf.Sin(a2) * LifePlanner.HideFrameDistance);
            Look((at1 + at2) * 0.5f + Vector3.up * 0.05f, 0.32f, 45f);
            yield return Frames(6);
            yield return Shot("961_3_after");
            Assert.AreEqual(1, planner.RackMovesStarted, "one beat");
        }
    }
}
