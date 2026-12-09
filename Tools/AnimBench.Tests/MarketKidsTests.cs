// #862 (animation-specs B84.e "Also"): the kids' tag round the stalls (B2.a kept on the plaza) and the play under a counter (B54.s's
// under-the-table), on the game's own scene builders (View/Beats/MarketScenes.cs), and their AnimBench clips (862-tag, 862-under).
using System.IO;
using System.Linq;
using AnimBench;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;

namespace AnimBenchTests
{
    public class MarketKidsTests
    {
        static readonly Vector2 Centre = new Vector2(0.4f, -0.2f);

        static Vector2 PosAt(CampScene s, int m, float u)
        {
            CampPart last = null;
            foreach (var p in s.parts[m]) { if (p.from <= u) last = p; }
            return last != null ? last.pos : Vector2.zero;
        }

        [Test]
        public void StallTag_ThreeTouches_OnTheOvalInsideTheCounters_TheTouchedKidChasesNext()
        {
            const float rx = 0.16f, rz = 0.11f;
            var kids = new[] { 11, 12, 13 };
            var at = new[] { Centre + new Vector2(-0.6f, 0f), Centre + new Vector2(0.6f, 0.1f), Centre + new Vector2(0f, 0.6f) };
            var s = MarketScenes.StallTag(kids, at, Centre, Vector2.right, rx, rz, 862, 0f);
            Assert.AreEqual(CampUse.StallTag, s.use);
            Assert.Greater(s.a, 0f, "the first touch"); Assert.Greater(s.b, s.a, "the drop after the touches");
            // every touch: the chaser holds TagTouch next to the one it touched, who jolts back from the hit
            var touches = s.parts.SelectMany((l, m) => l.Where(p => p.pose == (CampPoseFn)MarketScenes.TagTouchPose).Select(p => (m, p))).ToList();
            Assert.AreEqual(MarketScenes.TagRounds, touches.Count, "one touch a round");
            int lastTouched = -1;
            foreach (var (m, p) in touches)
            {
                Assert.AreNotEqual(-1, m);
                if (lastTouched >= 0) Assert.AreEqual(lastTouched, m, "the touched kid chases next");
                int target = Enumerable.Range(0, 3).Single(k => s.parts[k].Any(q => q.pose == (CampPoseFn)MarketScenes.TaggedPose && Mathf.Abs(q.from - (p.from + MarketScenes.TagHitAt)) < 1e-3f));
                var gap = (PosAt(s, m, p.from) - PosAt(s, target, p.from)).magnitude;
                Assert.AreEqual(MarketScenes.TagTouchGap, gap, 0.035f, "the chaser runs up to touching distance");
                Assert.AreEqual(MarketScenes.TagJolt, (PosAt(s, target, p.from + MarketScenes.TagHitAt + 0.01f) - PosAt(s, target, p.from)).magnitude, 1e-3f, "the runner jolts back from the hit");
                lastTouched = target;
            }
            // they run round the oval: never out to the counters (the oval's edge plus the jolt)
            for (int m = 0; m < 3; m++)
                foreach (var p in s.parts[m].Where(p => p.from >= s.parts[m][0].to && p.from < s.b))
                {
                    var d = p.pos - Centre;
                    float e = Mathf.Sqrt((d.x / (rx + MarketScenes.TagJolt)) * (d.x / (rx + MarketScenes.TagJolt)) + (d.y / (rz + MarketScenes.TagJolt)) * (d.y / (rz + MarketScenes.TagJolt)));
                    Assert.LessOrEqual(e, 1.01f, $"kid {m} stays on the course at {p.from:0.00}s");
                }
            Assert.IsTrue(Enumerable.Range(0, 3).All(m => s.parts[m].Any(p => p.from >= s.b - 1e-3f && p.pose != null && p.from < s.b + 0.1f)), "the end beat: all drop and pant");
            Assert.IsTrue(s.parts.All(l => l.Any(p => p.run)), "they run");
        }

        [Test]
        public void StallUnder_TwoKidsCrawlUnderTheCounter_AndTheStallholderLooksUnder()
        {
            var counter = Centre; var front = Vector2.down;
            var s = MarketScenes.StallUnder(1, 2, Centre + new Vector2(-0.6f, -0.3f), Centre + new Vector2(-0.5f, -0.4f), 3, counter + Vector2.up * 0.09f, counter, front, 0f);
            Assert.AreEqual(CampUse.StallUnder, s.use);
            Assert.AreEqual(3, s.parts.Count, "two kids and the stallholder");
            for (int k = 0; k < 2; k++)
            {
                var crawl = s.parts[k].Where(p => p.poseWalking).ToList();
                Assert.GreaterOrEqual(crawl.Count, 2, "in and out on hands and knees");
                Assert.IsTrue(crawl.All(p => Mathf.Abs(p.speed - 0.15f) < 1e-3f), "0.15 u/s (B54.s)");
                Assert.Less(Mathf.Abs(PosAt(s, k, s.a + 0.5f).y - counter.y), 0.02f, "under the counter's top, along its middle line");
                Assert.Less(Mathf.Abs(PosAt(s, k, s.a + 0.5f).x - counter.x), 0.1f, "under its middle (the top is 0.26 u long)");
            }
            Assert.IsTrue(s.parts[2].Any(p => p.pose == (CampPoseFn)MarketScenes.PeerUnderPose && Mathf.Abs(p.from - s.a) < 1e-3f), "the stallholder bends to look under as they giggle");
            Assert.IsTrue(s.parts[2].All(p => (p.pos - (counter - front * MarketScenes.BehindCounter)).magnitude < 1e-3f), "from behind the counter");
            var none = MarketScenes.StallUnder(1, 2, Centre, Centre, VillageScenes.Nobody, default, counter, front, 0f);
            Assert.AreEqual(2, none.parts.Count, "no stallholder: just the kids");
        }

        static Track Run(string name, out Clip c)
        {
            c = Clip.Load(Path.Combine(ClipPrincipleTests.ClipsDir(), name + ".json"));
            return new Simulator(c).Run();
        }

        [Test]
        public void Clip862Tag_TheTouchesReachAndTheRunnerAnswers()
        {
            var t = Run("862-tag", out var c);
            var hits = t.Hits.Where(h => h.Target != null).ToList();
            Assert.AreEqual(3, hits.Count, "three tags");
            Assert.IsTrue(Principles.CheckReact(t).Pass, "each touched kid answers the hit");
        }

        [Test]
        public void Clip862Under_TheKidsAreLowUnderTheCounter()
        {
            var t = Run("862-under", out var c);
            int a = c.Dolls.FindIndex(d => d.Id == "kidA");
            var under = t.Dolls[a].Frames[Mathf.RoundToInt(4.2f * c.Fps)];
            Assert.Less(under.Pose.squash, 0.8f, "low, on hands and knees");
            Assert.Less(under.Pos.magnitude, 0.1f, "under the counter's middle");
        }
    }
}
