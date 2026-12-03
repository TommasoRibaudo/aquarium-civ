// #431 (animation-specs B18): the duck pen's build and the fish pond's dig, on the game's own scene builders (View/Beats/PenScenes.cs).
// Sign-off 2026-12-03 (owner: "one of the people is tposing"): the digger held the hands-on-hips end beat (arms z ±70, nearly level)
// for the whole of the carrier's stones and fish trips. These checks keep every pose of both scenes' arms low at the sides and keep each
// member in the scene throughout (a gap would hand the doll back to the plan mid-scene).
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;

namespace AnimBenchTests
{
    public class PenBeatsTests
    {
        static readonly Vector2 Centre = new Vector2(0.2f, 0.1f), Front = new Vector2(0f, -1f);

        static CampScene Build(int n)
        {
            var who = Enumerable.Range(1, n).ToList();
            var at = who.Select(k => new Vector2(0.6f + 0.1f * k, 0.5f)).ToList();
            return PenScenes.PenBuild(who, at, Centre, Front, 0f);
        }

        static CampScene Dig(bool carrier) => PenScenes.PondDig(1, new Vector2(0.5f, 0.5f), carrier ? 2 : VillageScenes.Nobody, new Vector2(0.7f, 0.4f),
            Centre, Centre + Front * 0.15f, Centre + Front * 0.4f, Centre + Front * 0.6f, 0f);

        static IEnumerable<(string name, CampScene s)> Scenes()
        {
            yield return ("pen build x2", Build(2));
            yield return ("pen build x3", Build(3));
            yield return ("pond dig, two", Dig(true));
            yield return ("pond dig, one", Dig(false));
        }

        [Test]
        public void NoPose_RaisesAnArmOutToTheSide_PastMaxArmOut()
        {
            foreach (var (name, s) in Scenes())
                for (int m = 0; m < s.Count; m++)
                    foreach (var part in s.parts[m])
                    {
                        if (part.pose == null) continue;
                        for (float t = 0f; t < part.to - part.from; t += 0.1f)
                        {
                            var p = DollPose.Rest;
                            part.pose(ref p, t, part.to - part.from);
                            float outL = -p.armL.z, outR = p.armR.z;
                            Assert.LessOrEqual(Mathf.Max(outL, outR), PenScenes.MaxArmOut,
                                $"{name}: member {m} at {part.from + t:0.0}s ({part.pose.Method.Name}) has an arm {Mathf.Max(outL, outR):0} deg out to the side (a T-pose)");
                        }
                    }
        }

        [Test]
        public void EveryMember_StaysInTheScene_FromTheirFirstPartToTheEnd_AndEndsStandingBack()
        {
            foreach (var (name, s) in Scenes())
            {
                TestContext.Out.WriteLine($"{name}: a {s.a:0.0} b {s.b:0.0} c {s.c:0.0} length {s.Length:0.0} s");
                for (int m = 0; m < s.Count; m++)
                {
                    var l = s.parts[m];
                    float from = l.Min(p => p.from), to = l.Max(p => p.to);
                    for (float u = from; u < to; u += 0.05f)
                        Assert.IsTrue(l.Any(p => u >= p.from && u < p.to), $"{name}: member {m} has a gap at {u:0.00}s (handed back to the plan mid-scene)");
                    var last = l.OrderBy(p => p.to).Last();
                    Assert.AreEqual((CampPoseFn)PenScenes.StandBackPose, last.pose, $"{name}: member {m} ends with the stand-back beat");
                    Assert.LessOrEqual(last.to - last.from, 2f, $"{name}: member {m}'s stand-back beat is short (a long wait is WatchPose)");
                }
            }
        }

        [Test]
        public void TheWeave_ComesAfterTheStakes_AndWovenSpans_ReportsEachSpanOnce()
        {
            var s = Build(3);
            Assert.Greater(s.b, s.a, "the weave after the stakes");
            Assert.AreEqual(0, PenScenes.WovenSpans(s, s.a - 0.01f), "no span woven before the weave starts");
            Assert.AreEqual((1 << PenScenes.Stakes) - 1, PenScenes.WovenSpans(s, s.b + 0.01f), "every span woven once the weave is done");
            int prev = 0;
            for (float u = s.a; u <= s.b + 0.05f; u += 0.1f)
            {
                int m = PenScenes.WovenSpans(s, u);
                Assert.AreEqual(prev, m & prev, "a woven span stays woven");
                prev = m;
            }
        }
    }
}
