// B87 (animation-specs B87, signed off 2026-12-07, ★ on all four): people use the new market's parts, on the game's own builders
// (View/Beats/MarketPartScenes.cs), and their AnimBench clips (b87-*). The clips are written FROM the builders by WriteMarketPartClips (run it by
// name after changing a builder: dotnet test Tools/AnimBench.Tests --filter Name=WriteMarketPartClips), and ClipsMatchTheBuilders keeps them in
// step. This file is the director for the clips: the parts stand where B87.0 puts them (PiecesMarket's numbers at scale 1).
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using AnimBench;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;
using static AnimBenchTests.TradeClipKit;

namespace AnimBenchTests
{
    public class MarketPartClipTests
    {
        const int Nobody = VillageScenes.Nobody;
        static readonly Vector2 Out = Vector2.down; // the lot's −z: toward the camera, the customers' side

        // ---------------------------------------------------------------- the parts (B87.0)
        static readonly Vector2 StallMid = Vector2.zero, CanvasMid = new Vector2(0.36f, 0f);
        static StallShutter Shutter => StallShutter.Stall(StallMid, Out);

        static void Stall(Stage st, string id, Vector2 mid, bool canvas)
        {
            st.Objects.Add(Obj(id, canvas ? "canvasstall" : "stall", mid, 0f, 0.15f, YawOf(Out), new JsonObject { ["jolt"] = 1 }));
            st.Solids.Add(new Solid { Id = id, at = mid, along = Vector2.right, halfAlong = 0.13f, halfAcross = 0.045f, top = 0.1f });
        }

        // AT1 at the origin, its front to the camera; two stalls before it on the plaza
        static MarketBell Bell => MarketBell.AT1(Vector2.zero, Out);
        static readonly Vector2 PlazaStallA = new Vector2(-0.2f, -0.62f), PlazaStallB = new Vector2(0.25f, -0.62f);

        // CV1 at the origin; its rack beside the right gable
        static FishRack Rack => FishRack.CV1(Vector2.zero, Out);
        static readonly Vector2 StoreCounter = new Vector2(0.1f, -0.25f);

        static Stage ShutterUpStage()
        {
            var st = new Stage { Name = "b87-shutter-up", Focus = new Vector2(0.16f, -0.05f), Span = 1.0f,
                Notes = "B87.a setting out (8 h, before B84.a's crate): the AS2 stallholder pushes the hanging shutter up from its edge (it turns with the hands, swings on up and settles), steps back from under it, sets the two props (each pops in under a corner), dusts the hands and goes round behind the counter. 2.5 s later the AS1 neighbour tugs its canvas straight (the stalls never open in step)." };
            Stall(st, "stall", StallMid, false); Stall(st, "canvas", CanvasMid, true);
            st.Who(1, "holder"); st.Who(2, "neighbour");
            st.Add(MarketPartScenes.ShutterUp(1, new Vector2(-0.5f, -0.45f), Shutter, 0f));
            st.Add(MarketPartScenes.CanvasTug(2, new Vector2(0.9f, -0.4f), CanvasMid, Out, 0f), 2.5f);
            st.Target = (k, p) => p.pose == (CampPoseFn)MarketPartScenes.ReachUpPose ? "@board" : p.pose == (CampPoseFn)MarketPartScenes.SetPropRPose || p.pose == (CampPoseFn)MarketPartScenes.SetPropLPose ? "@stick" : p.pose == (CampPoseFn)MarketPartScenes.CanvasTugPose ? "canvas" : null;
            return st;
        }

        static Stage ShutterDownStage()
        {
            var st = new Stage { Name = "b87-shutter-down", Focus = new Vector2(0.05f, -0.05f), Span = 0.95f,
                Notes = "B87.a packing up (16 h, after B84.a's crate went back): from behind the counter round to the front; the props taken out and laid under the counter; a little hop catches the board's edge (it is out of reach standing) and it is let down slowly while they walk in under it; a small Dust as it closes; hands off and away." };
            Stall(st, "stall", StallMid, false);
            st.Who(1, "holder");
            st.Add(MarketPartScenes.ShutterDown(1, StallMid - Out * MarketScenes.BehindCounter + Vector2.right * 0.03f, Shutter, 0f));
            st.Target = (k, p) => p.pose == (CampPoseFn)MarketPartScenes.HopCatchPose ? "@board" : p.pose == (CampPoseFn)MarketPartScenes.TakePropRPose || p.pose == (CampPoseFn)MarketPartScenes.TakePropLPose ? "@stick" : null;
            return st;
        }

        static Stage BellStage()
        {
            var st = new Stage { Name = "b87-bell", Focus = new Vector2(-0.1f, -0.15f), Span = 1.4f,
                Notes = "B87.c 8 h: the first stallholder walks to the rope at the AT1 hall's left back corner, takes it in both hands and pulls three times (a knee bend each pull); the bell swings in its louvre and a bronze note puffs each ring. The two stallholders near turn their heads up to the hall at the first ring and then walk to their stalls; the ringer goes to theirs." };
            st.Objects.Add(Obj("hall", "hall", Vector2.zero, 0f, 0.3f, YawOf(Out)));
            st.Solids.Add(new Solid { Id = "hall", at = Vector2.zero, along = Vector2.right, halfAlong = 0.22f, halfAcross = 0.14f, top = 0.19f });
            st.Who(1, "ringer"); st.Who(2, "holderA"); st.Who(3, "holderB");
            st.Add(MarketPartScenes.Bell(1, new Vector2(-0.7f, -0.35f), Bell, PlazaStallA + Vector2.up * 0.09f,
                new[] { 2, 3 }, new[] { new Vector2(0.35f, -0.4f), new Vector2(-0.45f, -0.6f) }, new[] { PlazaStallB + Vector2.up * 0.09f, new Vector2(-0.45f, -0.95f) }, 0f));
            st.Target = (k, p) => p.pose == (CampPoseFn)MarketPartScenes.RopeTakePose ? "@rope" : null;
            return st;
        }

        static Stage FishRackStage()
        {
            var st = new Stage { Name = "b87-fish-rack", Focus = new Vector2(0.2f, -0.12f), Span = 0.95f,
                Notes = "B87.b a C village morning: the keeper carries the fish basket up from the shore and hangs three fish on CV1's rack one by one (each sways); a shopper at the store's counter points at the rack, the keeper takes one down and hands it over, a nod each; later a kid stops at the rack, pokes a fish (it swings) and runs off giggling." };
            st.Objects.Add(Obj("store", "store", Vector2.zero, 0f, 0.2f, YawOf(Out)));
            st.Solids.Add(new Solid { Id = "store", at = Vector2.zero, along = Vector2.right, halfAlong = 0.18f, halfAcross = 0.11f, top = 0.18f });
            var r = Rack;
            st.Objects.Add(Obj("rack", "rack", r.mid, r.bar, 0.08f, YawOf(r.along), new JsonObject { ["bar"] = R(r.bar), ["half"] = R(r.half), ["jolt"] = 1 }));
            st.Who(1, "keeper"); st.Who(2, "shopper"); st.Who(3, "kid", true);
            var hang = st.Add(MarketPartScenes.FishHang(1, new Vector2(0.95f, -0.55f), r, Vector2.left, StoreCounter, 3, 0f));
            float t1 = hang.scene.Length + 0.6f;
            var sell = st.Add(MarketPartScenes.FishSell(1, StoreCounter, 2, new Vector2(-0.65f, -0.6f), r, Vector2.left, StoreCounter, 3, 0f), t1);
            st.Add(MarketPartScenes.FishPoke(3, new Vector2(0.8f, -0.75f), r, 2, new Vector2(0.75f, -0.55f), 0f), t1 + sell.scene.Length + 0.3f);
            st.Target = (k, p) => p.pose == (CampPoseFn)MarketPartScenes.HangFishPose ? "rack" : p.pose == (CampPoseFn)MarketPartScenes.TakeFishPose || p.pose == (CampPoseFn)MarketPartScenes.KidPokePose ? "@fish" : null;
            return st;
        }

        static IEnumerable<Stage> All() { yield return ShutterUpStage(); yield return ShutterDownStage(); yield return BellStage(); yield return FishRackStage(); }
        static Stage StageOf(string name) => All().First(s => s.Name == name);

        [Test, Explicit("writes the b87 clips from the builders")]
        public void WriteMarketPartClips() { foreach (var st in All()) File.WriteAllText(PathOf(st.Name), Json(st)); }

        [Test]
        public void ClipsMatchTheBuilders()
        {
            foreach (var st in All())
            {
                Assert.IsTrue(File.Exists(PathOf(st.Name)), $"{st.Name}.json: run WriteMarketPartClips");
                Assert.AreEqual(Json(st), File.ReadAllText(PathOf(st.Name)).Replace("\r\n", "\n"), $"{st.Name}.json is behind MarketPartScenes: run WriteMarketPartClips");
            }
        }

        // ---------------------------------------------------------------- pure (B87.11's tests): the hours and the parts' reach
        [Test]
        public void Shutters_AreUp8To16_AndDownOutside()
        {
            Assert.IsFalse(MarketPartGeo.ShutterUpAt(7.99f)); Assert.IsTrue(MarketPartGeo.ShutterUpAt(8f));
            Assert.IsTrue(MarketPartGeo.ShutterUpAt(15.99f)); Assert.IsFalse(MarketPartGeo.ShutterUpAt(16f)); Assert.IsFalse(MarketPartGeo.ShutterUpAt(2f));
        }

        [Test]
        public void StallShutter_HangsInReach_ClearsAHeadWhenUp_AndStaysOverTheStall()
        {
            var sh = Shutter;
            Assert.Less(sh.Edge(0f).y, 0.2f, "hanging down, the edge is in a grown-up's reach");
            Assert.Greater(sh.Edge(sh.upTilt).y, 0.213f + 0.02f, "propped up, the edge passes over a grown-up's head");
            for (int s = -1; s <= 1; s += 2)
            {
                var top = sh.PropTop(s); var foot = sh.PropFoot(s);
                Assert.Less(Mathf.Abs(Vector2.Dot(new Vector2(top.x, top.z) - sh.mid, sh.Right)), sh.halfW + 1e-4f, "the prop's top under the board");
                Assert.AreEqual(sh.PropLength(s), (top - foot).magnitude, 1e-4f);
            }
            // the propped board stays within the stall's width and within reach of the front (StallFrontReach: 0.2 out from the counter's middle)
            Assert.Less(Vector2.Dot(new Vector2(sh.Edge(sh.upTilt).x, sh.Edge(sh.upTilt).z) - sh.mid, sh.outward), 0.2f);
        }

        [Test]
        public void Bell_RopeFootIsOutsideTheHall_AndTheRackSpotIsOffTheStore()
        {
            var b = Bell;
            Assert.Greater(Mathf.Abs(b.ropeFoot.x), 0.22f, "the rope's foot is outside the hall's posts");
            var r = Rack;
            for (int i = 0; i < 3; i++) Assert.Greater(r.HangSpot(i, Vector2.left).x, 0.18f + 0.055f, "the keeper hangs fish from the side away from the store");
        }

        // ---------------------------------------------------------------- every clip
        [Test]
        public void EveryClip_PassesEveryPrinciple()
        {
            foreach (var st in All())
            {
                var t = Run(st.Name, out _);
                Assert.Greater(t.Count, 30, st.Name);
                foreach (var r in Principles.CheckAll(t))
                    if (r.Applies) Assert.IsTrue(r.Pass, $"{st.Name} {r.Id}: {string.Join("; ", r.Findings)}");
            }
        }

        [Test]
        public void EveryClip_NobodyStandsInsideAPiece()
        {
            foreach (var st in All())
            {
                var t = Run(st.Name, out _);
                foreach (var d in t.Dolls)
                    for (int f = 0; f < t.Count; f++)
                    {
                        var fr = d.Frames[f];
                        if (fr.Style == DollStyle.Hidden) continue;
                        foreach (var so in st.Solids)
                            if (so.Inside(fr.Pos, -Bench.BodyR * d.Scale * 0.6f))
                                Assert.Fail($"{st.Name}: {d.Spec.Id} stands inside the {so.Id} at {t.Times[f]:0.00}s");
                    }
            }
        }

        // ---------------------------------------------------------------- the motion happens (B87.11: each clip asserts it)
        static ObjectTrack ObjT(Track t, string id) => t.Objects.First(o => o.Spec.Id == id);

        /// <summary>How far the two hands are from the board's edge line (each to the edge point level with it; the larger of the two).</summary>
        static float EdgeGap(StallShutter sh, float tilt, DollFrame f)
        {
            float Gap(Vector3 h) => (h - sh.Edge(tilt, Mathf.Clamp(Vector2.Dot(new Vector2(h.x, h.z) - sh.mid, sh.Right), -sh.halfW, sh.halfW))).magnitude;
            return Mathf.Max(Gap(f.HandL), Gap(f.HandR));
        }

        [Test]
        public void ShutterUp_TheHandsMeetTheEdgeBeforeItTurns_ItGoesUpAndThePropsPopIn()
        {
            var t = Run("b87-shutter-up", out _);
            var board = ObjT(t, "board1"); var d = t.Doll("holder");
            var sh = Shutter;
            int turn = Enumerable.Range(1, t.Count - 1).First(f => Tilt(board, f) > 1f);
            float off = EdgeGap(sh, 0f, d.Frames[turn]);
            Assert.Less(off, 0.03f, $"the hands are {off:0.000} u from the edge as it starts to turn");
            Assert.AreEqual(0f, Tilt(board, 0), 0.5f, "it starts hanging down");
            Assert.AreEqual(sh.upTilt, Tilt(board, t.Count - 1), 1f, "it ends propped up");
            foreach (var id in new[] { "stick1", "stick2" })
            {
                int seen = Enumerable.Range(0, t.Count).First(f => ObjT(t, id).Frames[f].Visible);
                Assert.Greater(Tilt(board, seen), sh.upTilt - 6f, $"{id} pops in under the board once it is up");
            }
        }

        [Test]
        public void ShutterUp_TheSwingingBoardMissesTheHead()
        {
            var t = Run("b87-shutter-up", out _);
            var board = ObjT(t, "board1"); var d = t.Doll("holder"); var sh = Shutter;
            for (int f = 0; f < t.Count; f++)
            {
                float tilt = Tilt(board, f);
                if (tilt < 12f || tilt > sh.upTilt - 1f) continue; // pushed by the hands below 12; up and still
                var head = d.Frames[f].Head;
                for (float k = 0f; k <= 1f; k += 0.1f)
                {
                    float a = tilt * Mathf.Deg2Rad;
                    var g = sh.At(Vector2.Dot(new Vector2(head.x, head.z) - sh.mid, sh.Right), sh.hingeOut + sh.board * k * Mathf.Sin(a));
                    var q = new Vector3(g.x, sh.hingeH - sh.board * k * Mathf.Cos(a), g.y);
                    Assert.Greater((q - head).magnitude, Bench.HeadR * 0.85f, $"the board passes through the head at {t.Times[f]:0.00}s (tilt {tilt:0})");
                }
            }
        }

        [Test]
        public void ShutterDown_TheHopCatchesTheEdge_ItComesDownAndCloses()
        {
            var t = Run("b87-shutter-down", out _);
            var board = ObjT(t, "board1"); var d = t.Doll("holder"); var sh = Shutter;
            int move = Enumerable.Range(1, t.Count - 1).First(f => Tilt(board, f) < sh.upTilt - 1f);
            float off = EdgeGap(sh, sh.upTilt, d.Frames[move]);
            Assert.Less(off, 0.03f, $"the hands are {off:0.000} u from the propped edge as it starts down");
            Assert.AreEqual(0f, Tilt(board, t.Count - 1), 0.5f, "it ends down");
            Assert.IsTrue(t.Objects.Any(o => o.Spec.Kind == "puff"), "a Dust puff as it closes");
            Assert.IsFalse(ObjT(t, "stick1").Frames[t.Count - 1].Visible || ObjT(t, "stick2").Frames[t.Count - 1].Visible, "the props are put away");
        }

        [Test]
        public void Bell_SwingsWithEachPull_TheRopeFollowsTheHands_AndTheNearOnesLookUp()
        {
            var t = Run("b87-bell", out _);
            var bell = ObjT(t, "bell1"); var rope = ObjT(t, "rope1"); var d = t.Doll("ringer");
            int swings = 0; bool high = false;
            for (int f = 0; f < t.Count; f++) { bool now = Tilt(bell, f) > MarketPartGeo.BellSwing * 0.8f; if (now && !high) swings++; high = now; }
            Assert.AreEqual(3, swings, "the bell swings out once each pull");
            int held = 0;
            for (int f = 0; f < t.Count; f++)
                if (rope.Frames[f].Act == "held") { held++; Assert.Less((rope.Frames[f].Pos - (d.Frames[f].HandL + d.Frames[f].HandR) * 0.5f).magnitude, 0.01f); }
            Assert.Greater(held, 30, "the rope is in the hands for the pulls");
            float lowest = float.MaxValue;
            for (int f = 0; f < t.Count; f++) if (rope.Frames[f].Act == "held") lowest = Mathf.Min(lowest, rope.Frames[f].Pos.y);
            Assert.Less(lowest, 0.1f, "each pull brings the rope's end down to the knees' bend");
            foreach (var who in new[] { "holderA", "holderB" })
                Assert.IsTrue(Enumerable.Range(0, t.Count).Any(f => PoseAt(t.Doll(who), f) == "MktLookUpHall" && t.Doll(who).Frames[f].Pose.lean < -10f), $"{who} looks up at the hall");
        }

        [Test]
        public void FishRack_EachFishHangsOnTheBar_OneIsSold_AndThePokedOneSwings()
        {
            var t = Run("b87-fish-rack", out _);
            var fish = t.Objects.Where(o => o.Spec.Kind == "fishh").ToList();
            var r = Rack;
            Assert.AreEqual(3, fish.Count, "three fish hung");
            foreach (var o in fish)
                Assert.IsTrue(Enumerable.Range(0, t.Count).Any(f => o.Frames[f].Visible && o.Frames[f].Act == "set" && Mathf.Abs(o.Frames[f].Pos.y - r.bar) < 0.002f), $"{o.Spec.Id} hangs on the bar");
            var sold = fish.Single(o => Enumerable.Range(0, t.Count).Any(f => o.Frames[f].Act == "held" && (o.Frames[f].Pos - t.Doll("shopper").Frames[f].HandR).magnitude < 0.01f));
            Assert.IsTrue(sold.Frames[t.Count - 1].Act == "held", "the sold fish leaves in the shopper's hand");
            Assert.IsTrue(fish.Any(o => Enumerable.Range(0, t.Count).Any(f => Tilt(o, f) > 8f)), "the poked fish swings 10 deg");
        }

        // ---------------------------------------------------------------- the builders not in a clip (CT2, AT2, the take-in)
        [Test]
        public void Booths_ClapAndTakeIn_AreWholeAndInOrder()
        {
            var booths = new List<StallShutter>();
            for (int i = 0; i < 3; i++) booths.Add(StallShutter.Booth(new Vector2((i - 1) * MarketPartGeo.BoothGap, -0.1f), Out));
            var b = MarketPartScenes.Booths(1, new Vector2(0.3f, 0f), booths, 0f);
            var boards = b.things.Where(x => x.kind == HouseThingKind.Board).ToList();
            Assert.AreEqual(3, boards.Count);
            float last = -1f;
            foreach (var x in boards) { float up = x.path.First(h => h.tilt > 1f).t; Assert.Greater(up, last, "left to right"); last = up; Assert.AreEqual(MarketPartGeo.BoothUpTilt, x.TiltAt(99f), 0.01f); }
            var c = MarketPartScenes.Clap(1, new Vector2(-0.5f, -0.5f), new Vector2(0f, -0.4f), new Vector2(0f, -0.8f), new Vector2(0.2f, -0.7f), new[] { 2 }, new[] { new Vector2(0.4f, -0.5f) }, new[] { new Vector2(0.4f, -0.8f) }, 0f);
            Assert.Greater(c.scene.Length, 1.5f);
            var r = Rack;
            var tin = MarketPartScenes.FishTakeIn(1, new Vector2(0.6f, -0.4f), r, Vector2.left, new Vector2(0f, -0.13f), 3, 0f);
            Assert.AreEqual(3, tin.things.Count(x => x.kind == HouseThingKind.Fish && x.path.Last().grip == HouseGrip.Gone), "every fish taken in");
            foreach (var u in new[] { b, c, tin })
                for (int m = 0; m < u.scene.Count; m++)
                {
                    float end = -1f;
                    foreach (var p in u.scene.parts[m]) { Assert.GreaterOrEqual(p.from, end - 1e-3f, $"{u.scene.use}: parts in order"); end = p.to; if (p.pose != null) Assert.IsNotNull(NameOf(p.pose), $"{u.scene.use}: a named pose"); }
                }
        }
    }
}
