// B90 (animation-specs B90, signed off 2026-12-07, ★ on all): the household above keeps the shop counter, on the game's own builders
// (View/Beats/ShopCounterScenes.cs), and their AnimBench clips (b90-*). The clips are written FROM the builders by WriteShopCounterClips (run it
// by name after changing a builder: dotnet test Tools/AnimBench.Tests --filter Name=WriteShopCounterClips), and ClipsMatchTheBuilders keeps them in
// step. This file is the director: each shop's front stands where B90.0 measured it (Pieces.TradeLookFace at scale 1), its wall on z = 0.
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
    public class ShopCounterClipTests
    {
        static readonly Vector2 Out = Vector2.down;

        // ---------------------------------------------------------------- the shops (B90.0's numbers; the wall face on z = 0)
        static ShopCounter Shop(float midX, float top, float len, float doorX, float lintel, float canopy = 0f, float doorTop = 0f)
        {
            var mid = new Vector2(midX, -(ShopGeo.Depth * 0.5f + 0.002f));
            return new ShopCounter { mid = mid, outward = Out, door = new Vector2(doorX, 0f), top = top, len = len, depth = ShopGeo.Depth, lintel = lintel, canopy = canopy, doorTop = doorTop };
        }
        // #935: A1's opening 11% taller (its lintel 0.151 → 0.169 as drawn) and the town shops' doors 15% (A2 0.131, A1 0.176 u: TradeLookFace)
        static ShopCounter A2 => Shop(-0.067f, 0.042f, 0.148f, 0.094f, 0.128f, 0.074f, 0.131f);
        static ShopCounter A1 => Shop(-0.059f, 0.070f, 0.152f, 0.104f, 0.169f, 0f, 0.176f);
        static ShopCounter C1 => Shop(-0.062f, 0.067f, 0.138f, 0.090f, 0.150f);

        static void Front(Stage st, ShopCounter c, bool plaster, bool flapDown)
        {
            st.Notes += " (AnimBench sorts whole prims by depth: the keeper inside the opening can show through the wall under the counter, the hem and the shadow; the Editor's wall hides them.)";
            st.Objects.Add(Obj("shop", "shop", Vector2.zero, 0f, 0.2f, YawOf(Out), new JsonObject
            {
                ["w"] = 0.36, ["wallH"] = 0.3, ["ox"] = R(c.mid.x), ["olen"] = R(c.len), ["sill"] = R(c.top), ["lintel"] = R(c.lintel),
                ["doorX"] = R(c.door.x), ["doorW"] = 0.06, ["doorH"] = R(c.doorTop > 0f ? c.doorTop : 0.15f), ["depth"] = R(c.depth), ["plaster"] = plaster ? 1 : 0,
            }));
            // the counter's top: the target of the hands that set, take and pick goods (it jolts a little under them)
            st.Objects.Add(Obj("counter", "spot", c.mid, c.top, c.len * 0.5f, YawOf(Out), new JsonObject { ["jolt"] = 1 }));
            if (flapDown)
                st.Objects.Add(Obj("flap", "board", c.Wall, c.top, 0.06f, YawOf(Out), new JsonObject { ["len"] = R(c.depth), ["half"] = R(c.len * 0.5f), ["tilt"] = R(ShopGeo.FlapDown) }));
            // the house wall: nobody walks through it (the opening's keeper stands inside it, under the lintel)
            st.Solids.Add(new Solid { Id = "wall", at = new Vector2(0f, 0.15f), along = Vector2.right, halfAlong = 0.18f, halfAcross = 0.15f, top = 0.3f });
        }

        static string Targets(CampPart p)
        {
            var f = p.pose;
            if (f == (CampPoseFn)ShopCounterScenes.LiftBarPose) return "@bar";
            if (f == (CampPoseFn)ShopCounterScenes.SwingDownPose || f == (CampPoseFn)ShopCounterScenes.LiftFlapPose
                || f == (CampPoseFn)ShopCounterScenes.CanopyUpPose || f == (CampPoseFn)ShopCounterScenes.CanopyDownPose) return "@board";
            if (f == (CampPoseFn)ShopCounterScenes.SetGoodsPose || f == (CampPoseFn)ShopCounterScenes.TakeGoodsPose || f == (CampPoseFn)ShopCounterScenes.PickGoodPose
                || f == (CampPoseFn)ShopCounterScenes.DropBarPose || f == (CampPoseFn)ShopCounterScenes.PayCoinPose || f == (CampPoseFn)ShopCounterScenes.TakeGoodPose) return "counter";
            if (f == (CampPoseFn)ShopCounterScenes.SweepCoinPose) return "@coin";
            return null;
        }

        static Stage OpenShutStage()
        {
            var st = new Stage { Name = "b90-open-shut", Focus = new Vector2(0.0f, -0.12f), Span = 0.8f,
                Notes = "B90.a A2 (8 h, then 16 h): the keeper comes out of the door, lifts the bar off the shut counter and leans it on the wall, swings the counter down (Dust, a jolt), pushes the upper shutter up as a canopy, goes in and appears in the opening, sets out three goods one by one. Then shut: the goods in, out by the door, the canopy down, the counter lifted up shut (a knock), the bar dropped into its seat, a tug, in." };
            var c = A2;
            Front(st, c, true, false);
            st.Who(1, "keeper");
            var open = st.Add(ShopCounterScenes.OpenUp(1, c, 0f));
            st.Add(ShopCounterScenes.ShutUp(1, c, 0f), open.scene.Length + 0.8f);
            st.Target = (k, p) => Targets(p);
            return Roofed(st, c);
        }

        static Stage ServeStage()
        {
            var st = new Stage { Name = "b90-serve", Focus = new Vector2(-0.05f, -0.2f), Span = 0.85f,
                Notes = "B90.b A1: a customer walks up and points at a good; the keeper leans out and picks it up and holds it out over the counter; the customer lays a tiny gold coin on the counter and takes the good; the keeper sweeps the coin in; a nod each. A second customer waits a step back (a little sway) and steps up to be served next." };
            var c = A1;
            Front(st, c, true, true);
            st.Who(1, "keeper"); st.Who(2, "customer"); st.Who(3, "second");
            st.Add(ShopCounterScenes.Serve(1, 2, new Vector2(-0.6f, -0.45f), 3, new Vector2(0.55f, -0.55f), c, 0f));
            st.Target = (k, p) => Targets(p);
            return Roofed(st, c);
        }

        static Stage LeanStage()
        {
            var st = new Stage { Name = "b90-lean", Focus = new Vector2(-0.05f, -0.2f), Span = 0.85f,
                Notes = "B90.c A1: a neighbour stops at the counter's left end and leans on it (forearms on the top) to chat with the keeper (heads tilt, a laugh); a customer comes, the neighbour steps aside for the serve and leaves with a small wave." };
            var c = A1;
            Front(st, c, true, true);
            st.Who(1, "keeper"); st.Who(2, "neighbour"); st.Who(3, "customer");
            st.Add(ShopCounterScenes.Lean(1, 2, new Vector2(-0.6f, -0.35f), 3, new Vector2(0.6f, -0.55f), c, 3f, 0f));
            st.Target = (k, p) => Targets(p);
            return Roofed(st, c);
        }

        static Stage ShooStage()
        {
            var st = new Stage { Name = "b90-shoo", Focus = new Vector2(-0.05f, -0.2f), Span = 0.85f,
                Notes = "B90.d C1: a kid runs up and hangs on the counter, reaching for the goods; a second joins; the keeper flaps both hands (shoo); the kids drop off, run a few steps, look back and giggle; this time the keeper holds out an apple and the first kid runs back for it." };
            var c = C1;
            Front(st, c, false, true);
            st.Who(1, "keeper"); st.Who(2, "kidA", true); st.Who(3, "kidB", true);
            st.Add(ShopCounterScenes.Kids(1, 2, new Vector2(-0.55f, -0.5f), 3, new Vector2(0.5f, -0.55f), c, true, 0f));
            st.Target = (k, p) => Targets(p);
            return Roofed(st, c);
        }

        /// <summary>#935: the shop door as a roof over every use (CampLife's TryShopUse adds it the same way).</summary>
        static Stage Roofed(Stage st, ShopCounter c)
        {
            if (c.doorTop > 0f) foreach (var x in st.Uses) x.use.scene.roofs.Add(c.DoorRoof);
            return st;
        }

        static IEnumerable<Stage> All() { yield return OpenShutStage(); yield return ServeStage(); yield return LeanStage(); yield return ShooStage(); }

        [Test, Explicit("writes the b90 clips from the builders")]
        public void WriteShopCounterClips() { foreach (var st in All()) File.WriteAllText(PathOf(st.Name), Json(st)); }

        [Test]
        public void ClipsMatchTheBuilders()
        {
            foreach (var st in All())
            {
                Assert.IsTrue(File.Exists(PathOf(st.Name)), $"{st.Name}.json: run WriteShopCounterClips");
                Assert.AreEqual(Json(st), File.ReadAllText(PathOf(st.Name)).Replace("\r\n", "\n"), $"{st.Name}.json is behind ShopCounterScenes: run WriteShopCounterClips");
            }
        }

        // ---------------------------------------------------------------- pure: the hours
        [Test]
        public void Counters_AreDown8To16_TheBakery7To14()
        {
            Assert.IsFalse(ShopGeo.CounterDownAt(7.9f, false)); Assert.IsTrue(ShopGeo.CounterDownAt(8f, false)); Assert.IsFalse(ShopGeo.CounterDownAt(16f, false));
            Assert.IsTrue(ShopGeo.CounterDownAt(7f, true)); Assert.IsTrue(ShopGeo.CounterDownAt(13.9f, true)); Assert.IsFalse(ShopGeo.CounterDownAt(14f, true));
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
        public void EveryClip_NobodyWalksThroughTheWall_ButTheKeeperInTheOpeningOrTheDoor()
        {
            foreach (var st in All())
            {
                var t = Run(st.Name, out _);
                foreach (var d in t.Dolls)
                    for (int f = 0; f < t.Count; f++)
                    {
                        var fr = d.Frames[f];
                        if (fr.Style == DollStyle.Hidden || d.Spec.Id == "keeper") continue;
                        if (fr.Pos.y > -Bench.BodyR * d.Scale * 0.5f) Assert.Fail($"{st.Name}: {d.Spec.Id} is in the wall at {t.Times[f]:0.00}s ({fr.Pos.y:0.000})");
                    }
            }
        }

        // ---------------------------------------------------------------- B90 fix (owner 2026-12-07: "the seller is huge and clipping")
        /// <summary>While the keeper is inside the shop (behind the counter: open, shut, serve), the head and the hat's crown stay under the
        /// opening's top (the lintel); out of the door they are full size again; the size never jumps while they are seen. #935: in the doorway
        /// (the shop door's roof) the shared rule fits them, at least 85%.</summary>
        [Test]
        public void OpenShutServe_TheKeeperInside_FitsUnderTheLintel_FullSizeOutside()
        {
            foreach (var (name, c) in new[] { ("b90-open-shut", A2), ("b90-serve", A1) })
            {
                var t = Run(name, out var clip);
                var k = t.Doll("keeper");
                int inside = 0, outside = 0, door = 0; float lastUnder = -9f;
                for (int f = 0; f < t.Count; f++)
                {
                    var fr = k.Frames[f];
                    if (fr.Style == DollStyle.Hidden) { lastUnder = t.Times[f]; continue; }
                    // #935: at the shop door (the clip's roofs) the shared rule fits them, never under 85%
                    if (fr.Pos.y <= 0f && Headroom.FitAt(clip.Roofs, fr.Pos, 0f) > 0f) // (inside the wall the opening's own fit holds)
                    {
                        lastUnder = t.Times[f]; door++;
                        Assert.GreaterOrEqual(fr.Size > 0f ? fr.Size : 1f, PegDoll.MinFitSize - 1e-4f, $"{name}: the keeper at the door at {t.Times[f]:0.00}s is drawn under 85%");
                        continue;
                    }
                    float size = fr.Size > 0f ? fr.Size : 1f;
                    if (fr.Pos.y > 0.005f && Mathf.Abs(fr.Pos.x - c.mid.x) < c.len * 0.5f)
                    {   // inside the wall's face, behind the counter: in the opening (not passing the door)
                        inside++;
                        float headTop = fr.Head.y + Bench.HeadR * k.Scale * size;
                        Assert.Less(headTop, c.lintel, $"{name}: the keeper's head pokes over the lintel at {t.Times[f]:0.00}s ({headTop:0.000} vs {c.lintel:0.000})");
                        Assert.Less(fr.Top.y, c.lintel, $"{name}: the keeper's hat pokes over the lintel at {t.Times[f]:0.00}s ({fr.Top.y:0.000} vs {c.lintel:0.000})");
                    }
                    else if (fr.Pos.y < -0.05f && t.Times[f] - lastUnder > (1f - PegDoll.MinFitSize) / PegDoll.SizePerSecond + 0.04f) { outside++; Assert.AreEqual(1f, size, 1e-4f, $"{name}: the keeper outside at {t.Times[f]:0.00}s is drawn {size:0.00}"); }
                    if (f > 0 && k.Frames[f - 1].Style != DollStyle.Hidden)
                    {
                        float was = k.Frames[f - 1].Size > 0f ? k.Frames[f - 1].Size : 1f;
                        Assert.LessOrEqual(Mathf.Abs(size - was), PegDoll.SizePerSecond * (t.Times[f] - t.Times[f - 1]) + 1e-4f, $"{name}: the keeper's size pops at {t.Times[f]:0.00}s");
                    }
                }
                Assert.Greater(inside, 60, $"{name}: the keeper is in the opening");
                if (name == "b90-open-shut") { Assert.Greater(outside, 60, "the keeper works the shutters outside"); Assert.Greater(door, 5, "#935: the keeper steps through the door, fitted to it"); }
            }
        }

        [Test]
        public void LeanAndShoo_KeepTheirFullSizeKeeper()
        {
            foreach (var name in new[] { "b90-lean", "b90-shoo" })
            {
                var t = Run(name, out _);
                foreach (var d in t.Dolls)
                    for (int f = 0; f < t.Count; f++)
                        if (d.Frames[f].Style != DollStyle.Hidden) Assert.AreEqual(1f, d.Frames[f].Size > 0f ? d.Frames[f].Size : 1f, 1e-4f, $"{name}: {d.Spec.Id} at {t.Times[f]:0.00}s");
            }
        }

        // ---------------------------------------------------------------- the motion happens
        static ObjectTrack ObjT(Track t, string id) => t.Objects.First(o => o.Spec.Id == id);

        [Test]
        public void OpenShut_TheCounterSwingsDownAndUp_TheCanopyRises_TheGoodsComeAndGo()
        {
            var t = Run("b90-open-shut", out _);
            var boards = t.Objects.Where(o => o.Spec.Kind == "board").ToList();
            var flap = boards.First(o => Mathf.Abs(o.Frames[0].Pos.y - A2.top) < 0.002f);
            var canopy = boards.First(o => Mathf.Abs(o.Frames[0].Pos.y - A2.lintel) < 0.002f);
            Assert.AreEqual(ShopGeo.FlapUp, Tilt(flap, 0), 0.5f, "shut at the start");
            Assert.IsTrue(Enumerable.Range(0, t.Count).Any(f => Mathf.Abs(Tilt(flap, f) - ShopGeo.FlapDown) < 0.5f), "the counter comes down");
            Assert.AreEqual(ShopGeo.FlapUp, Tilt(flap, t.Count - 1), 0.5f, "shut again at the end");
            Assert.IsTrue(Enumerable.Range(0, t.Count).Any(f => Mathf.Abs(Tilt(canopy, f) - ShopGeo.CanopyUp) < 0.5f), "the canopy goes up");
            Assert.AreEqual(0f, Tilt(canopy, t.Count - 1), 0.5f, "and down");
            var goods = t.Objects.Where(o => o.Spec.Kind == "goods").ToList();
            Assert.AreEqual(ShopCounterScenes.GoodsShown, goods.Count);
            foreach (var g in goods)
            {
                Assert.IsTrue(Enumerable.Range(0, t.Count).Any(f => g.Frames[f].Visible && g.Frames[f].Act == "set" && Mathf.Abs(g.Frames[f].Pos.y - (A2.top + 0.006f)) < 0.002f), $"{g.Spec.Id} on the counter");
                Assert.IsFalse(g.Frames[t.Count - 1].Visible && g.Frames[t.Count - 1].Act == "set" && Mathf.Abs(g.Frames[t.Count - 1].Pos.y - (A2.top + 0.006f)) < 0.002f, $"{g.Spec.Id} taken in");
            }
        }

        [Test]
        public void Serve_TheCoinLandsOnTheCounter_BeforeTheGoodChangesHands()
        {
            var t = Run("b90-serve", out _);
            var coin = t.Objects.First(o => o.Spec.Kind == "coin");
            int on = Enumerable.Range(0, t.Count).First(f => coin.Frames[f].Visible && coin.Frames[f].Act == "set" && Mathf.Abs(coin.Frames[f].Pos.y - A1.top) < 0.01f);
            var cust = t.Doll("customer");
            int got = Enumerable.Range(0, t.Count).First(f => t.Objects.Any(o => o.Spec.Kind == "goods" && o.Frames[f].Act == "held" && (o.Frames[f].Pos - cust.Frames[f].HandR).magnitude < 0.01f));
            Assert.Less(on, got, "the coin is on the counter before the customer has the good");
            Assert.IsFalse(coin.Frames[t.Count - 1].Visible && coin.Frames[t.Count - 1].Act == "set" && Mathf.Abs(coin.Frames[t.Count - 1].Pos.y - A1.top) < 0.01f, "the keeper sweeps the coin in");
            Assert.AreEqual(2, t.Objects.Count(o => o.Spec.Kind == "coin"), "two customers, two coins");
        }

        [Test]
        public void Lean_ForearmsOnTheCounterTop_ThenStepsAside()
        {
            var t = Run("b90-lean", out _);
            var d = t.Doll("neighbour");
            // the frames fully leaning (the pose's lean 15 in, not easing in or out)
            var leaning = Enumerable.Range(0, t.Count).Where(f => PoseAt(d, f) == "CounterLean" && d.Frames[f].Pose.lean > 12f).ToList();
            Assert.Greater(leaning.Count, 30, "they lean a while");
            var c = A1;
            foreach (int f in leaning)
                foreach (var h in new[] { d.Frames[f].HandL, d.Frames[f].HandR })
                {
                    Assert.AreEqual(c.top, h.y, 0.015f, $"a forearm on the counter top at {t.Times[f]:0.00}s ({h.y:0.000})");
                    var g = new Vector2(h.x, h.z);
                    Assert.Less(Mathf.Abs(Vector2.Dot(g - c.mid, c.Right)), c.len * 0.5f, "over the counter, not past its end");
                    Assert.Less(Mathf.Abs(Vector2.Dot(g - c.mid, c.outward)), c.depth * 0.5f + 0.02f, "on its top or its front edge, not before it");
                }
            Assert.IsTrue(Enumerable.Range(0, t.Count).Any(f => PoseAt(d, f) == "ShopStepAside"), "they step aside for the customer");
        }

        [Test]
        public void Shoo_TheKidsHang_TheKeeperShoos_TheyRunOff_OneComesBackForTheApple()
        {
            var t = Run("b90-shoo", out _);
            var k = t.Doll("keeper"); var a = t.Doll("kidA"); var b = t.Doll("kidB");
            int shoo = Enumerable.Range(0, t.Count).First(f => PoseAt(k, f) == "ShopShoo");
            Assert.IsTrue(Enumerable.Range(0, shoo).Any(f => PoseAt(a, f) == "ShopKidHang"), "kidA hangs on the counter before the shoo");
            float near = (a.Frames[shoo].Pos - A1Mid(C1)).magnitude;
            Assert.IsTrue(Enumerable.Range(shoo, t.Count - shoo).Any(f => (a.Frames[f].Pos - A1Mid(C1)).magnitude > near + 0.2f) && Enumerable.Range(shoo, t.Count - shoo).Any(f => (b.Frames[f].Pos - A1Mid(C1)).magnitude > near + 0.2f), "both run off after the shoo");
            var apple = t.Objects.First(o => o.Spec.Kind == "apple");
            Assert.IsTrue(apple.Frames[t.Count - 1].Act == "held" && (apple.Frames[t.Count - 1].Pos - a.Frames[t.Count - 1].HandR).magnitude < 0.01f, "kidA leaves with the apple");
        }
        static Vector2 A1Mid(ShopCounter c) => c.mid;
    }
}
