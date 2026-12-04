// #897 (animation-specs B85): the house upgrade beats on the game's own builders (View/Beats/HouseUpgradeScenes*.cs) through their AnimBench
// clips (clips/897-*.json, the roofScene block). The principles (hitNear, react, arcs, ...) run on every clip in ClipPrincipleTests; these assert
// the motion itself: the roofer stands ON the slope, the strips swap one by one eave to ridge, the hand-offs connect, the done beat comes once,
// last; and the new poses (RoofStand, the upward hand-up, the brush loop) reach their angles.
using System.IO;
using System.Linq;
using AnimBench;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;

namespace AnimBenchTests
{
    public class RoofBeatsTests
    {
        static readonly string[] Clips = { "897-roofing-thatch", "897-roofing-town", "897-tent-to-hut", "897-tent-to-hut-turf", "897-up-a-storey", "897-camp-band", "897-first-roof", "897-kids-fence" };

        static Track Run(string name, out Clip c)
        {
            c = Clip.Load(Path.Combine(ClipPrincipleTests.ClipsDir(), name + ".json"));
            return new Simulator(c).Run();
        }

        [TestCase("897-roofing-thatch")]
        [TestCase("897-roofing-town")]
        [TestCase("897-tent-to-hut")]
        [TestCase("897-first-roof")]
        [TestCase("897-kids-fence")]
        public void TheRoofersFeetAreOnTheSlope_NotFloating(string clip)
        {
            var t = Run(clip, out var c);
            var h = c.Roof.house; var roofer = t.Doll("roofer");
            int on = 0;
            for (int i = 0; i < roofer.Frames.Length; i++)
            {
                var f = roofer.Frames[i];
                // the feet: PeopleView's ground + offset * scale + lift (Bench.Place)
                var feet = new Vector3(f.Pos.x, f.Pose.offset.y * roofer.Scale + f.Pose.lift, f.Pos.y);
                var flat = new Vector2(feet.x, feet.z) - h.centre;
                float out_ = Vector2.Dot(flat, h.front), along = Vector2.Dot(flat, h.Along);
                // on the roof's front slope, back from the eave (the ladder's top is past it), up off the ground
                if (feet.y < h.eave * 0.8f || out_ < 0f || out_ > h.Run - 0.03f || Mathf.Abs(along) > h.w * 0.5f) continue;
                float slope = 1f - out_ / h.Run;
                Assert.AreEqual(h.TopY(slope), feet.y, 0.02f, $"{clip}: the roofer's feet on the slope's surface at {t.Times[i]:0.00}s");
                on++;
            }
            Assert.Greater(on, 5 * c.Fps, $"{clip}: the roofer spends real time on the roof (frames on the slope: {on})");
        }

        [TestCase("897-roofing-thatch")]
        [TestCase("897-roofing-town")]
        [TestCase("897-tent-to-hut")]
        [TestCase("897-up-a-storey")]
        [TestCase("897-first-roof")]
        public void TheStripsSwapOneByOne_EaveToRidge_EachOnItsTap(string clip)
        {
            var t = Run(clip, out var c);
            var p = c.Roof;
            float s0 = p.When(HouseFx.Strip, 0), s1 = p.When(HouseFx.Strip, 1), s2 = p.When(HouseFx.Strip, 2);
            Assert.That(s0, Is.GreaterThan(0f), "the eave strip is laid");
            Assert.That(s1, Is.GreaterThan(s0 + 2f), "the middle strip after the eave (a strip takes seconds, not a frame)");
            Assert.That(s2, Is.GreaterThan(s1 + 2f), "the ridge strip last");
            // the house object shows them one at a time, never going back
            var house = t.Object("house");
            float prev = 0f;
            for (int i = 0; i < house.Frames.Length; i++)
            {
                float n = house.Frames[i].State.TryGetValue("strips", out var v) ? v : 0f;
                Assert.That(n, Is.GreaterThanOrEqualTo(prev), $"{clip}: no strip un-swaps at {t.Times[i]:0.00}s");
                Assert.That(n - prev, Is.LessThanOrEqualTo(1f), $"{clip}: one strip at a time");
                prev = n;
            }
            Assert.AreEqual(3f, prev, $"{clip}: all three strips swapped");
            // each swap is the roofer's third tap (the hit): within a frame of it
            foreach (var hit in p.hits.Where(x => x.what == HouseFx.Strip))
                Assert.AreEqual(p.When(HouseFx.Strip, hit.index), hit.time, 1f / c.Fps, "the strip pops on the tap");
        }

        [TestCase("897-roofing-thatch", 3)]
        [TestCase("897-roofing-town", 3)]
        [TestCase("897-tent-to-hut", 3)]
        [TestCase("897-up-a-storey", 5)]
        [TestCase("897-first-roof", 8)]
        public void TheHandOffsConnect_HandToHand(string clip, int atLeast)
        {
            var t = Run(clip, out var c);
            Assert.That(c.ArcEvents.Count, Is.GreaterThanOrEqualTo(atLeast), "the hand-ups (and S.a's line) are arcs the bench checks");
            var r = Principles.CheckArcs(t);
            Assert.IsTrue(r.Applies && r.Pass, $"{clip}: every hand-off leaves the giver's hands and lands in the taker's: {string.Join(" | ", r.Findings)}");
        }

        [TestCaseSource(nameof(Clips))]
        public void TheDoneBeatComesOnce_AfterEveryHit(string clip)
        {
            Run(clip, out var c);
            var p = c.Roof;
            Assert.AreEqual(1, p.marks.Count(m => m.what == HouseFx.Done), "CompletePendingLook fires once");
            Assert.That(p.doneAt, Is.GreaterThan(0f));
            foreach (var h in p.hits) Assert.That(h.time, Is.LessThan(p.doneAt), $"{clip}: the {h.what} hit comes before the done beat");
            Assert.That(c.Duration, Is.GreaterThan(p.doneAt + (p.step == RoofStep.CampBand ? 1f : 2f)), "the beat after it (the nod, the household) is in the clip");
        }

        [Test]
        public void Lengths_FollowTheSpec()
        {
            Run("897-roofing-thatch", out var ra);
            float beat = ra.Roof.doneAt - ra.Roof.ladderLift;
            Assert.That(beat, Is.InRange(25f, 35f), "R.a ~33 s from the ladder off the pile to the done beat");
            Run("897-first-roof", out var sa);
            Assert.That(sa.Duration, Is.InRange(45f, 62f), "S.a ~52 s");
            Run("897-camp-band", out var rc);
            Assert.That(rc.Roof.doneAt, Is.InRange(10f, 24f), "R.c ~14 s of work before the nod");
        }

        // ---- the new poses (B85 N)
        [Test]
        public void RoofStand_LeansIntoTheSlope_KneesBent_NearHandDown()
        {
            var p = new DollPose { squash = 1f };
            HouseUpgradeScenes.RoofStandPose(ref p, 0.5f, 1f);
            Assert.AreEqual(12f, p.lean, 0.01f);
            Assert.AreEqual(0.9f, p.squash, 0.001f);
            Assert.AreEqual(40f, p.armL.x, 0.01f);
        }

        [Test]
        public void Taps_ThreeStrokes_OneHitOnTheLastContact()
        {
            int hits = 0, strokes = 0; float prevA = 0f; bool rising = false;
            float len = 3f * RoofGeo.Tap;
            for (float t = 0f; t < len; t += 1f / 60f)
            {
                var p = new DollPose { squash = 1f };
                HouseUpgradeScenes.TapsPose(ref p, t, len);
                if (p.hit > 0f) hits++;
                bool up = p.armR.x > prevA + 0.01f;
                if (up && !rising) strokes++;
                rising = up; prevA = p.armR.x;
                Assert.That(p.armR.x, Is.InRange(RoofGeo.TapLow - 0.1f, RoofGeo.TapHigh + 0.1f));
            }
            Assert.AreEqual(3, strokes, "three hammer strokes");
            Assert.That(hits, Is.InRange(1, 7), "the hit only on the last contact (0.1 s)");
        }

        [Test]
        public void HandUp_BothArmsGoAboveTheHead_AndStay()
        {
            var a = new DollPose(); HouseUpgradeScenes.HandUpPose(ref a, 0f, 0.6f);
            var b = new DollPose(); HouseUpgradeScenes.HandUpPose(ref b, 0.35f, 0.6f);
            Assert.Less(a.armR.x, 100f, "from the chest");
            Assert.AreEqual(160f, b.armR.x, 0.5f, "up to x 160: upward, not forward");
            Assert.AreEqual(160f, b.armL.x, 0.5f);
        }

        [Test]
        public void Brush_TwoStrokesAPanel_TheHitOnlyOnTheMarkedOne()
        {
            var marked = HouseUpgradeScenes.BrushPose(true); var plain = HouseUpgradeScenes.BrushPose(false);
            int tops = 0, hits = 0, plainHits = 0; float lo = 999f, hi = -999f, prev = 0f; bool rising = false;
            for (float t = 0f; t < RoofGeo.Brush; t += 1f / 60f)
            {
                var p = new DollPose(); marked(ref p, t, RoofGeo.Brush);
                var q = new DollPose(); plain(ref q, t, RoofGeo.Brush);
                if (p.hit > 0f) hits++;
                if (q.hit > 0f) plainHits++;
                lo = Mathf.Min(lo, p.armR.x); hi = Mathf.Max(hi, p.armR.x);
                bool up = p.armR.x > prev; if (rising && !up) tops++; rising = up; prev = p.armR.x;
            }
            Assert.Greater(hi - lo, 50f, "a real stroke (x 90 -> 150)");
            Assert.AreEqual(2, tops, "up and down twice per panel");
            Assert.Greater(hits, 0); Assert.AreEqual(0, plainHits);
        }
    }
}
