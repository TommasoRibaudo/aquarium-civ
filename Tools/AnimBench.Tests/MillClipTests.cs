// #930 (animation-specs B89.11): the mills' beats on the game's own builders (View/Beats/MillScenes.cs), stepped in AnimBench from the
// b89-* clips ("millScene" blocks, Tools/AnimBench/src/MillClip.cs). The principle checks of the issue: the mill's yaw changes during the
// push and only then; the hands stay on the pole's bar while it turns; the feet don't slide; the cloths flip at dawn and at dusk; the kids
// sit on the bottom rung and never climb above the 3rd.
using System;
using System.IO;
using System.Linq;
using AnimBench;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;

namespace AnimBenchTests
{
    public class MillClipTests
    {
        static readonly string[] Clips = { "b89-into-the-wind", "b89-cap", "b89-cloths-set", "b89-cloths-furl", "b89-cloths-smock", "b89-ladder", "b89-ladder-climb" };

        static Track Run(string name, out Clip c)
        {
            c = Clip.Load(Path.Combine(ClipPrincipleTests.ClipsDir(), name + ".json"));
            return new Simulator(c).Run();
        }
        static float Ch(ObjectTrack o, int f, string k) => o.Frames[f].State.TryGetValue(k, out var v) ? v : float.NaN;

        [Test]
        public void EveryMillClip_LoadsAndSteps()
        {
            foreach (var n in Clips)
            {
                var tr = Run(n, out var c);
                Assert.IsNotNull(tr.Object("mill"), n + ": the mill");
                Assert.Greater(tr.Count, 60, n);
                foreach (var d in tr.Dolls) foreach (var f in d.Frames) Assert.IsFalse(float.IsNaN(f.Pos.x) || float.IsNaN(f.HandR.y), n + " " + d.Spec.Id);
            }
        }

        // ---------------------------------------------------------------- B89.a: the turn
        [Test]
        public void IntoTheWind_TheMillTurnsWithThePushAndStaysTurned()
        {
            var tr = Run("b89-into-the-wind", out _);
            var s = MillClip.LastScene; var plan = MillClip.LastPlan;
            var mill = tr.Object("mill");
            float y0 = Ch(mill, 0, "bodyYaw"), y1 = Ch(mill, tr.Count - 1, "bodyYaw");
            Assert.AreEqual(40f, y1 - y0, 0.01f, "turned 40 and stays turned");
            for (int f = 0; f < tr.Count; f++)
            {
                float t = tr.Times[f], y = Ch(mill, f, "bodyYaw");
                if (t < s.a) Assert.AreEqual(y0, y, 1e-4f, $"still before the push ({t:0.00} s)");
                if (t > plan.turnTo + 0.01f) Assert.AreEqual(y1, y, 1e-4f, $"still after the push ({t:0.00} s)");
            }
            int mid = tr.FrameAt((plan.turnFrom + plan.turnTo) / 2f);
            Assert.Greater(Ch(mill, mid, "bodyYaw") - y0, 10f, "half way round mid-push");
            Assert.Less(Ch(mill, mid, "bodyYaw") - y0, 30f);
            // the push takes 3-5 s (B89.a.1: 20-40 degrees in 3-5 s)
            Assert.That(plan.turnTo - plan.turnFrom, Is.InRange(2.8f, 5f));
            // the creak: one moment of squash as the push ends
            Assert.Less(plan.SquashAt(plan.creak + 0.01f), 1f); Assert.AreEqual(1f, plan.SquashAt(plan.creak + 0.2f));
        }

        [Test]
        public void IntoTheWind_TheHandsStayOnTheBar()
        {
            var tr = Run("b89-into-the-wind", out _);
            var plan = MillClip.LastPlan; var mill = tr.Object("mill");
            var post = new Vector2(mill.Spec.Pos.x, mill.Spec.Pos.z);
            foreach (var (id, hands) in new[] { ("miller", MillGeo.MillerHands), ("kid1", MillGeo.KidHands) })
            {
                var d = tr.Doll(id);
                var err = new System.Collections.Generic.List<float>();
                for (int f = 0; f < tr.Count; f++)
                {
                    float t = tr.Times[f];
                    if (t < plan.turnFrom || t > plan.turnTo) continue;
                    var at = MillGeo.At(post, Ch(mill, f, "bodyYaw"), hands);
                    var h = (d.Frames[f].HandL + d.Frames[f].HandR) * 0.5f;
                    err.Add(new Vector2(h.x - at.x, h.z - at.y).magnitude);
                    Assert.That(h.y, Is.InRange(0.04f, 0.115f), $"{id}'s hands at the bar's height ({t:0.00} s)");
                }
                err.Sort();
                Assert.Less(err.Average(), 0.02f, id + ": the hands on the bar on average");
                Assert.Less(err[(int)(err.Count * 0.9f)], 0.035f, id + ": the hands on the bar 9 frames in 10 (the walk's start and stop wobble)");
            }
            // the second kid pushes on the miller's back
            var k2 = tr.Doll("kid2"); var m = tr.Doll("miller");
            for (int f = 0; f < tr.Count; f++)
            {
                if (tr.Times[f] < plan.turnFrom + 0.3f || tr.Times[f] > plan.turnTo - 0.3f) continue;
                var h = (k2.Frames[f].HandL + k2.Frames[f].HandR) * 0.5f;
                Assert.Less(new Vector2(h.x - m.Frames[f].Pos.x, h.z - m.Frames[f].Pos.y).magnitude, 0.04f, "kid2's hands at the miller's back");
            }
        }

        [Test]
        public void IntoTheWind_TheFeetDontSlide()
        {
            foreach (var n in new[] { "b89-into-the-wind", "b89-ladder" })
            {
                var tr = Run(n, out _);
                foreach (var d in tr.Dolls)
                {
                    float slid = 0f;
                    for (int f = 1; f < tr.Count; f++)
                    {
                        var fr = d.Frames[f];
                        if (fr.Walking || fr.Style is DollStyle.Hidden or DollStyle.Sit || fr.Pose.lift > 0.01f) continue;
                        slid += (fr.Pos - d.Frames[f - 1].Pos).magnitude;
                    }
                    Assert.Less(slid, 0.02f, $"{n} {d.Spec.Id}: moved {slid:0.000} without stepping");
                }
            }
        }

        [Test]
        public void TheGripsStandClearOfTheBodyAndOnTheCircle()
        {
            foreach (float sign in new[] { 1f, -1f })
                for (int who = 0; who < 3; who++)
                {
                    var g = MillGeo.Pusher(who, sign);
                    bool clear = g.spot.y > Pieces.PostBodyD * 0.5f + 0.02f || Mathf.Abs(g.spot.x) > Pieces.PostBodyW * 0.5f + 0.02f;
                    Assert.IsTrue(clear, $"pusher {who} ({sign}) at {g.spot}: not under the body (B89.1)");
                    Assert.AreEqual(1f, g.walk.magnitude, 1e-4f);
                    Assert.AreEqual(0f, Vector2.Dot(g.walk, g.spot.normalized), 1e-3f, "walks along the circle");
                }
            // the miller's push along the circle, at a walking pace (no slide)
            float D = MillGeo.PushSeconds(40f);
            Assert.Greater(MillGeo.Pusher(0, 1f).spot.magnitude * 40f * Mathf.Deg2Rad / D, 0.05f);
        }

        [Test]
        public void CapRound_TheCapTurnsWhileHeCranks()
        {
            var tr = Run("b89-cap", out _);
            var s = MillClip.LastScene; var plan = MillClip.LastPlan; var mill = tr.Object("mill");
            Assert.AreEqual(30f, Ch(mill, tr.Count - 1, "bodyYaw") - Ch(mill, 0, "bodyYaw"), 0.01f);
            var d = tr.Doll("miller");
            for (int f = 0; f < tr.Count; f++)
            {
                float t = tr.Times[f];
                if (t > plan.turnFrom + 0.1f && t < plan.turnTo - 0.1f)
                {
                    Assert.AreEqual(MillGeo.StageFloor, d.Frames[f].Pose.lift, 0.01f, "on the stage while he cranks");
                    Assert.AreNotEqual(DollStyle.Hidden, d.Frames[f].Style);
                }
            }
            Assert.That(plan.turnTo - plan.turnFrom, Is.InRange(3.99f, 6f), "B89.a.3: 4-6 s of cranking");
        }

        // ---------------------------------------------------------------- B89.b: the cloths
        [Test]
        public void Cloths_SetOneByOneAtDawn_FurledAtDusk()
        {
            foreach (var (n, set) in new[] { ("b89-cloths-set", true), ("b89-cloths-furl", false), ("b89-cloths-smock", true) })
            {
                var tr = Run(n, out _);
                var mill = tr.Object("mill"); var plan = MillClip.LastPlan;
                float from = set ? 0f : 1f, to = set ? 1f : 0f;
                var flips = new float[4];
                for (int i = 0; i < 4; i++)
                {
                    Assert.AreEqual(from, Ch(mill, 0, "cloth" + i), 1e-4f, $"{n}: cloth {i} before");
                    Assert.AreEqual(to, Ch(mill, tr.Count - 1, "cloth" + i), 1e-3f, $"{n}: cloth {i} after");
                    int f = Enumerable.Range(0, tr.Count).First(k => Math.Abs(Ch(mill, k, "cloth" + i) - from) > 0.5f);
                    flips[i] = tr.Times[f];
                }
                var order = flips.OrderBy(x => x).ToArray();
                for (int i = 1; i < 4; i++) Assert.Greater(order[i] - order[i - 1], MillGeo.Quarter, $"{n}: one cloth at a time, a quarter creep between");
                // the sails held while the cloths go on; set: let go after; furled: still for the night
                float sp0 = Ch(mill, tr.FrameAt(order[0]), "spin"), sp1 = Ch(mill, tr.FrameAt(order[0]) + 6, "spin");
                Assert.AreEqual(sp0, sp1, 0.5f, n + ": held while a cloth goes on");
                int last = tr.Count - 1;
                float w = Ch(mill, last, "spin") - Ch(mill, last - 3, "spin");
                if (set) Assert.Greater(Math.Abs(w), 0.5f, n + ": let go: turning again"); else Assert.AreEqual(0f, w, 1e-3f, n + ": still for the night");
                // each cloth goes on while that sail points down (its angle 180 about the hub)
                for (int i = 0; i < 4; i++)
                {
                    int f = tr.FrameAt(flips[i]);
                    float a = MillGeo.SailAngle(i, Ch(mill, f, "spin"), Ch(mill, f, "base"), Ch(mill, f, "town") > 0.5f);
                    Assert.AreEqual(0f, Mathf.DeltaAngle(a, 180f), 2f, $"{n}: sail {i} is down when its cloth goes on");
                }
            }
        }

        [Test]
        public void TheClothHours_FlipAtDawnAndDusk()
        {
            Assert.IsFalse(MillGeo.ClothsSet(5.5f), "furled before dawn");
            Assert.IsTrue(MillGeo.ClothsSet(MillGeo.SetBy + 0.01f), "set after the dawn slot (OpenSails 5.7-6.3 h)");
            Assert.IsTrue(MillGeo.ClothsSet(MillGeo.CloseFrom - 0.01f), "set all day");
            Assert.IsFalse(MillGeo.ClothsSet(MillGeo.FurlBy + 0.01f), "furled after the dusk slot");
            Assert.Less(MillGeo.CloseTo, 18.2f, "the furl starts before CampLife's last start");
            Assert.Greater(MillGeo.SetBy, 6.3f, "the hour rule never beats the miller's own dawn slot");
            Assert.Greater(MillGeo.FurlBy, MillGeo.CloseTo, "nor his dusk slot");
        }

        // ---------------------------------------------------------------- B89.c: the ladder
        [Test]
        public void Ladder_KidsSitOnTheBottomRung_TheClimberStopsAtTheThird()
        {
            foreach (var n in new[] { "b89-ladder", "b89-ladder-climb" })
            {
                var tr = Run(n, out _);
                var s = MillClip.LastScene; var mill = tr.Object("mill");
                var post = new Vector2(mill.Spec.Pos.x, mill.Spec.Pos.z);
                float yaw = Ch(mill, 0, "bodyYaw");
                int sat = 0;
                for (int k = 0; k < tr.Dolls.Count; k++)
                {
                    var d = tr.Dolls[k];
                    foreach (var f in d.Frames)
                    {
                        Assert.LessOrEqual(f.Pose.lift, MillGeo.RungY(MillGeo.KidTopRung) + 0.006f, n + ": never above the 3rd rung");
                        if (f.Style != DollStyle.Sit) continue;
                        sat++;
                        // the seat: on the bottom rung (the hips at the rung's top), at the ladder's foot
                        float hips = f.Body.O.y;
                        Assert.AreEqual(MillGeo.RungY(1), hips, 0.03f, $"{n} {d.Spec.Id}: sat on the bottom rung (hips {hips:0.000})");
                        var local = MillGeo.Rot(f.Pos - post, -yaw);
                        Assert.AreEqual(MillGeo.RungZ(1), local.y, 0.04f, n + ": at the rung");
                        Assert.Less(Mathf.Abs(local.x), 0.05f, n + ": between the rails");
                    }
                }
                Assert.Greater(sat, 200, n + ": they sit a while (8-12 s)");
                if (n.EndsWith("climb"))
                {
                    Assert.Greater(s.c, 0f, "climbed");
                    var climber = tr.Dolls[0];
                    Assert.Greater(climber.Frames.Max(f => f.Pose.lift), MillGeo.RungY(MillGeo.KidTopRung) - 0.01f, "up to the 3rd rung");
                }
            }
        }
    }
}
