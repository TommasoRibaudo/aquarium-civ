// #917 (turn first): the pen's and the weir's builders face the stake before the hammer comes down. A builder who walked or waded in
// arrives facing the way they came; the build scenes (PenScenes.PenBuild, WeirScenes.WeirBuild) put a turn on the spot before the strike
// when that turn would not be done by the first contact (CampPose.TurnBeat), and the clips 431-pen-build and 432-weir-build step that
// timing. Before the fix the first strike after a long walk landed mid-turn: the head swung past the stake.
using System.IO;
using System.Linq;
using AnimBench;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;

namespace AnimBenchTests
{
    public class TurnFirstTests
    {
        /// <summary>How square (degrees) a builder must be to the point the strike faces (CampPose.StrikeStand's aim) on the hit frame, and
        /// when the strike part starts (the hammer going up).</summary>
        const float AtHit = 8f, AtSwing = 12f;

        [TestCase("431-pen-build", "StakeDrive")]
        [TestCase("432-weir-build", "WeirStake")]
        public void EveryStakeStrike_FacesTheStake_BeforeItsFirstHit(string clip, string pose)
        {
            var c = Clip.Load(Path.Combine(ClipPrincipleTests.ClipsDir(), clip + ".json"));
            var track = new Simulator(c).Run();
            int strikes = 0;
            foreach (var d in track.Dolls)
            {
                var segs = d.Spec.Segments;
                foreach (var first in track.Hits.Where(h => h.Doll == d.Spec.Id).GroupBy(h => h.Segment).Select(g => g.OrderBy(h => h.F0).First()))
                {
                    var seg = segs[first.Segment];
                    if (seg.Face.Kind != FaceKind.Point || seg.Target == null || !seg.Target.StartsWith("stake") && !seg.Target.StartsWith("gate")) continue;
                    strikes++;
                    var at = d.Frames[first.F0];
                    float hitOff = Mathf.Abs(Mathf.DeltaAngle(at.BodyYaw, Bench.Yaw(at.Pos, seg.Face.Point)));
                    var swing = d.Frames[track.FrameAt(seg.T0)];
                    float swingOff = Mathf.Abs(Mathf.DeltaAngle(swing.BodyYaw, Bench.Yaw(swing.Pos, seg.Face.Point)));
                    TestContext.Out.WriteLine($"{clip} {d.Spec.Id} {seg.Target}: {swingOff:0.0} deg off as the strike starts ({seg.T0:0.00}s), {hitOff:0.0} at the first hit ({first.T0:0.00}s)");
                    Assert.LessOrEqual(hitOff, AtHit, $"{clip}: {d.Spec.Id}'s first strike on {seg.Target} at {first.T0:0.00}s lands {hitOff:0} deg off the stake (mid-turn)");
                    Assert.LessOrEqual(swingOff, AtSwing, $"{clip}: {d.Spec.Id} is still {swingOff:0} deg off {seg.Target} when the hammer goes up at {seg.T0:0.00}s (turn first)");
                }
            }
            Assert.Greater(strikes, 3, $"{clip}: the stake strikes were found ({pose})");
        }

        /// <summary>The game's own builders: every strike part that follows a walk either comes after a turn beat (a still part on the same
        /// spot facing the same aim) or follows a walk whose turn is done by the first contact anyway.</summary>
        [Test]
        public void TheBuilders_PutATurnBeat_BeforeAStrikeThatWouldLandMidTurn()
        {
            var pen = PenScenes.PenBuild(new[] { 1, 2, 3 }, new[] { new Vector2(0.7f, 0.5f), new Vector2(-0.6f, 0.4f), new Vector2(0.1f, -0.7f) },
                new Vector2(0.2f, 0.1f), Vector2.down, 0f);
            var weir = WeirScenes.WeirBuild(new[] { 1, 2 }, new[] { new Vector2(0.45f, -0.25f), new Vector2(0.5f, 0.05f) }, Vector2.zero, Vector2.down, new Vector2(0.15f, 0f), 0f);
            int beats = 0;
            foreach (var (name, s, strike, firstHit) in new[] { ("pen", pen, (CampPoseFn)PenScenes.StakeDrivePose, PenScenes.FirstHit), ("weir", weir, (CampPoseFn)WeirScenes.StakePose, WeirScenes.FirstHit) })
                for (int m = 0; m < s.Count; m++)
                {
                    var l = s.parts[m].OrderBy(p => p.from).ToList();
                    for (int i = 1; i < l.Count; i++)
                    {
                        if (l[i].pose != strike) continue;
                        int w = i - 1; bool turned = false;
                        if (l[w].pos == l[i].pos && l[w].face == l[i].face && l[w].pose != strike) { turned = true; beats++; w--; } // the turn beat
                        Assert.GreaterOrEqual(w, 0, $"{name}: member {m}'s strike at {l[i].from:0.00}s has a walk before it");
                        var from = w > 0 ? l[w - 1].pos : l[w].pos;
                        float deg = Vector2.Angle(l[w].pos - from, l[i].face - l[i].pos);
                        bool faced = (l[w].pos - from).magnitude / (l[w].to - l[w].from) < 0.05f || CampPose.TurnLeft(deg, firstHit - CampPose.TurnSettle) <= CampPose.FacedWithin;
                        Assert.IsTrue(turned || faced, $"{name}: member {m} arrives {deg:0} deg off the stake and strikes at {l[i].from:0.00}s with no turn first");
                    }
                }
            Assert.Greater(beats, 2, "the first stakes after the walk in get a turn beat");
        }

        /// <summary>#917 follow-up (owner 2026-12-08: "they hammer in a couple of times, then they jiggle for a moment, and then they hammer
        /// again ... They should just hammer it in"): in the weir clip, from a builder's first stake hit to their last they never walk, and
        /// the hits keep one even beat (every gap within 10% of the mean), across the stakes too.</summary>
        [Test]
        public void TheWeirClip_HammersTheArmInOneRhythm_NoWalkBetweenStakes()
        {
            var c = Clip.Load(Path.Combine(ClipPrincipleTests.ClipsDir(), "432-weir-build.json"));
            var track = new Simulator(c).Run();
            int arms = 0;
            foreach (var d in track.Dolls)
            {
                var hits = track.Hits.Where(h => h.Doll == d.Spec.Id && h.Target != null && h.Target.StartsWith("stake")).OrderBy(h => h.F0).ToList();
                if (hits.Count < 2) continue;
                arms++;
                Assert.Greater(hits.Select(h => h.Target).Distinct().Count(), 2, $"{d.Spec.Id}: several stakes driven");
                for (int f = hits[0].F0; f <= hits[hits.Count - 1].F0; f++)
                    Assert.IsFalse(d.Frames[f].Walking, $"{d.Spec.Id} walks at {f / (float)c.Fps:0.00}s, between their first and last stake hit");
                var gaps = hits.Zip(hits.Skip(1), (a, b) => b.T0 - a.T0).ToList();
                float mean = gaps.Average();
                TestContext.Out.WriteLine($"{d.Spec.Id}: {hits.Count} hits, gaps {string.Join(" ", gaps.Select(g => g.ToString("0.00")))} (mean {mean:0.000})");
                foreach (var (g, i) in gaps.Select((g, i) => (g, i)))
                    Assert.AreEqual(mean, g, mean * 0.1f, $"{d.Spec.Id}: the gap after hit {i} ({hits[i].Target} at {hits[i].T0:0.00}s) is {g:0.00}s, the beat is {mean:0.00}s");
                Assert.AreEqual(WeirScenes.StrikeEvery, mean, 0.05f, $"{d.Spec.Id}: one hit every StrikeEvery");
            }
            Assert.AreEqual(2, arms, "both builders drive an arm");
        }

        /// <summary>The game's own WeirBuild (one builder or two, any way down the canal): from each arm's first strike to its last every part
        /// is a strike (no walk, no turn, no wait between stakes), none walks (poseWalking), the strikes follow on with no gap so the hits are
        /// even, the side step to the next stand (a glide) is done before that stake's first contact, and the stand is the stake's own
        /// (StrikeStand: the head lands on it).</summary>
        [TestCase(2, 0f)]
        [TestCase(1, 0f)]
        [TestCase(2, 130f)]
        public void WeirBuild_DrivesEachArmInOneRhythm(int builders, float downDeg)
        {
            var down = new Vector2(Mathf.Sin(downDeg * Mathf.Deg2Rad), -Mathf.Cos(downDeg * Mathf.Deg2Rad));
            var s = WeirScenes.WeirBuild(new[] { 1, 2 }.Take(builders).ToList(), new[] { new Vector2(0.45f, -0.25f), new Vector2(0.5f, 0.05f) }.Take(builders).ToList(),
                Vector2.zero, down, new Vector2(0.15f, 0f), 0f);
            bool Strike(CampPart p) => p.pose == (CampPoseFn)WeirScenes.StakePose || p.pose == (CampPoseFn)WeirScenes.StakeOnPose;
            int arms = 0;
            for (int m = 0; m < s.Count; m++)
            {
                var l = s.parts[m].OrderBy(p => p.from).ToList();
                for (int i = 0; i < l.Count; i++)
                {
                    if (l[i].pose != (CampPoseFn)WeirScenes.StakePose) continue;
                    arms++;
                    int j = i;
                    while (j + 1 < l.Count && Strike(l[j + 1])) j++;
                    Assert.Greater(j - i, 1, $"member {m}: an arm of several stakes at {l[i].from:0.00}s");
                    var hits = new System.Collections.Generic.List<float>();
                    for (int k = i; k <= j; k++)
                    {
                        var p = l[k];
                        Assert.IsFalse(p.poseWalking, $"member {m}: the stake part at {p.from:0.00}s walks");
                        if (k > i)
                        {
                            Assert.AreEqual(l[k - 1].to, p.from, 1e-4f, $"member {m}: a gap before the stake at {p.from:0.00}s");
                            Assert.AreEqual((CampPoseFn)WeirScenes.StakeOnPose, p.pose, "the stakes after the first keep the steadying hand on");
                            Assert.IsTrue(p.glide, $"member {m}: the step to the stake at {p.from:0.00}s is a glide, not a walk");
                            float step = (p.pos - l[k - 1].pos).magnitude;
                            Assert.Less(step / Mathf.Max(1e-5f, p.speed), WeirScenes.FirstHit - 0.05f, $"member {m}: the side step at {p.from:0.00}s ends before the first contact");
                            Assert.Less(Vector2.Angle(l[k - 1].face - l[k - 1].pos, p.face - p.pos), 1f, "the same way along the arm: no turn between stakes");
                        }
                        for (float u = 0f; u < p.Len; u += 0.01f) // the pose's own contacts (rising edges)
                        {
                            DollPose a = DollPose.Rest, b = DollPose.Rest;
                            p.pose(ref a, u, p.Len); p.pose(ref b, u + 0.01f, p.Len);
                            if (a.hit <= 0f && b.hit > 0f) hits.Add(p.from + u + 0.01f);
                        }
                        Assert.IsTrue(s.fx.Any(f => f.kind == CampFxKind.WaterRing && f.time > p.from && f.time < p.to), $"a Ring on the stake at {p.from:0.00}s");
                    }
                    var gaps = hits.Zip(hits.Skip(1), (x, y) => y - x).ToList();
                    float mean = gaps.Average();
                    Assert.AreEqual((j - i + 1) * WeirScenes.StakeStrikes, hits.Count, "every strike's contact");
                    foreach (var g in gaps) Assert.AreEqual(mean, g, mean * 0.1f, $"member {m}: uneven beat ({string.Join(" ", gaps.Select(x => x.ToString("0.00")))})");
                    i = j;
                }
            }
            Assert.AreEqual(2, arms, "two arms driven");
        }
    }
}
