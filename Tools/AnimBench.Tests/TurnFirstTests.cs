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
    }
}
