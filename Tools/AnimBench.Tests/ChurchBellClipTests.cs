// #926 (animation-specs B88.c, a draft for the owner's sign-off): the town church's bell rope on the game's own builder
// (View/Beats/ChurchBellScenes.cs), and its AnimBench clips (b88c-norman, b88c-stave). The clips are written FROM the builder by
// WriteChurchBellClips (run it by name after changing the builder: dotnet test Tools/AnimBench.Tests --filter Name=WriteChurchBellClips), and
// ClipsMatchTheBuilder keeps them in step. The church stands as PiecesChurch draws it on a 0.52 × 0.76 lot (k 1.04, x stretch 1.12), its door
// to the camera.
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using AnimBench;
using AquariumCiv.Sim.Settle;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;
using static AnimBenchTests.TradeClipKit;

namespace AnimBenchTests
{
    public class ChurchBellClipTests
    {
        const float LotW = 0.52f, LotD = 0.76f;
        static readonly Vector2 Out = Vector2.down;
        static ChurchBellRope Rope(ChurchLook look) => ChurchBellRope.Of(look, Vector2.zero, Out, LotW, LotD);

        /// <summary>The church drawn (render.py "townchurch": the look's tower, nave, door, window and the porch roofs) and the walls nobody may
        /// stand inside (the Norman tower and nave; the stave church's walkway).</summary>
        static void Church(Stage st, ChurchLook look)
        {
            ChurchLooks.Fit(LotW, LotD, out float k, out float sx);
            st.Objects.Add(Obj("church", "townchurch", Vector2.zero, 0f, 0.3f, YawOf(Out), new JsonObject { ["look"] = (int)look, ["k"] = R(k), ["sx"] = R(sx) }));
            if (look == ChurchLook.ATown)
            {
                st.Solids.Add(new Solid { Id = "tower", at = new Vector2(0f, -0.26f * k), along = Vector2.right, halfAlong = 0.085f * k * sx, halfAcross = 0.085f * k, top = 0.68f * k });
                st.Solids.Add(new Solid { Id = "nave", at = new Vector2(0f, 0.005f * k), along = Vector2.right, halfAlong = 0.135f * k * sx, halfAcross = 0.18f * k, top = 0.25f * k });
            }
            else
                st.Solids.Add(new Solid { Id = "walkway", at = new Vector2(0f, -0.02f * k), along = Vector2.right, halfAlong = 0.16f * k * sx, halfAcross = 0.23f * k, top = 0.1f * k });
        }

        static Stage NormanStage()
        {
            var r = Rope(ChurchLook.ATown);
            var st = new Stage { Name = "b88c-norman", Focus = new Vector2(0.12f, 0.07f), Span = 1.3f,
                Notes = "B88.c (draft) dawn at the Norman church: the shrine-keeper walks to the tower's door and unhooks the rope that hangs out of the round window over the door; four pulls (down with a knee bend: the front belfry's bell swings out 40 deg and a bronze note puffs; then the rope rises and takes the arms up on tiptoe); the last rise lifts the keeper off their feet a moment; the rope hooked back, a step back and a look up at the bell, then away. A kid of the house stands right of the door with the hands over the ears, scrunching at each ring, and hops when it stops." };
            Church(st, ChurchLook.ATown);
            st.Who(1, "keeper"); st.Who(2, "kid", true);
            st.Add(ChurchBellScenes.BellRope(1, new Vector2(-0.55f, -0.8f), r, new Vector2(0.4f, -0.7f), 2, new Vector2(-0.45f, -0.8f), 0f));
            st.Target = (k, p) => p.pose == (CampPoseFn)ChurchBellScenes.UnhookPose ? "@rope" : null;
            return st;
        }

        static Stage StaveStage()
        {
            var r = Rope(ChurchLook.CTown);
            var st = new Stage { Name = "b88c-stave", Focus = new Vector2(0.12f, 0.26f), Span = 1.4f,
                Notes = "B88.c (draft) dawn at the tiered stave church: the rope comes out of the slit in the nave's front gable and lies over the porch roofs to the walkway's eave by the door; the keeper unhooks it, pulls four times (the bell in the ridge tower's front opening swings out 40 deg, a bronze note each ring; the rope rises with the arms), is lifted on the last rise, hooks it back, looks up and goes. No kid this dawn." };
            Church(st, ChurchLook.CTown);
            st.Who(1, "keeper");
            st.Add(ChurchBellScenes.BellRope(1, new Vector2(0.55f, -0.7f), r, new Vector2(-0.45f, -0.7f), VillageScenes.Nobody, Vector2.zero, 0f));
            st.Target = (k, p) => p.pose == (CampPoseFn)ChurchBellScenes.UnhookPose ? "@rope" : null;
            return st;
        }

        static IEnumerable<Stage> All() { yield return NormanStage(); yield return StaveStage(); }

        [Test, Explicit("writes the b88c clips from the builder")]
        public void WriteChurchBellClips() { foreach (var st in All()) File.WriteAllText(PathOf(st.Name), Json(st)); }

        [Test]
        public void ClipsMatchTheBuilder()
        {
            foreach (var st in All())
            {
                Assert.IsTrue(File.Exists(PathOf(st.Name)), $"{st.Name}.json: run WriteChurchBellClips");
                Assert.AreEqual(Json(st), File.ReadAllText(PathOf(st.Name)).Replace("\r\n", "\n"), $"{st.Name}.json is behind ChurchBellScenes: run WriteChurchBellClips");
            }
        }

        // ---------------------------------------------------------------- pure: only the town looks; the rope in reach and out of the walls
        [Test]
        public void OnlyTheTownChurchesHaveARope()
        {
            Assert.IsTrue(ChurchBellRope.Has(ChurchLook.ATown)); Assert.IsTrue(ChurchBellRope.Has(ChurchLook.CTown));
            Assert.IsFalse(ChurchBellRope.Has(ChurchLook.AVillage)); Assert.IsFalse(ChurchBellRope.Has(ChurchLook.CVillage));
        }

        [Test]
        public void TheRopesEndIsInReach_TheKeeperStandsClearOfTheWalls_AndTheBellIsHigh()
        {
            foreach (var look in new[] { ChurchLook.ATown, ChurchLook.CTown })
            {
                var r = Rope(look);
                Assert.Less(r.rest.y, 0.2f, $"{look}: the hook is in a grown-up's reach");
                Assert.Greater(r.top.y, 0.3f, $"{look}: the rope hangs from over the door");
                Assert.Greater(Vector2.Dot(r.stand - r.door, Out), 0.045f, $"{look}: the keeper pulls in front of the door's face, clear of the wall");
                if (look == ChurchLook.CTown) Assert.Greater(-r.stand.y - 0.275f * r.k, 0.03f, "clear of the walkway roof's eave (0.1 up: head height)");
                Assert.Greater(r.bell.y, 0.6f, $"{look}: the bell is up in the tower");
                Assert.Less((new Vector2(r.rest.x, r.rest.z) - r.stand).magnitude, 0.12f, $"{look}: the hook is a reach from where they stand");
            }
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
        public void EveryClip_NobodyStandsInsideTheChurch()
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

        // ---------------------------------------------------------------- the motion happens
        static ObjectTrack ObjT(Track t, string id) => t.Objects.First(o => o.Spec.Id == id);

        [Test]
        public void Bell_SwingsOncePerPull_TheRopeRisesAndFallsWithTheHands_AndTheLastRiseLifts()
        {
            foreach (var st in All())
            {
                var t = Run(st.Name, out _);
                var bell = ObjT(t, "bell1"); var rope = ObjT(t, "rope1"); var d = t.Doll("keeper");
                int swings = 0; bool high = false;
                for (int f = 0; f < t.Count; f++) { bool now = Tilt(bell, f) > ChurchBellGeo.Swing * 0.8f; if (now && !high) swings++; high = now; }
                Assert.AreEqual(ChurchBellGeo.Pulls, swings, $"{st.Name}: the bell swings out once each pull");
                float lo = float.MaxValue, hi = float.MinValue; int held = 0;
                for (int f = 0; f < t.Count; f++)
                {
                    if (rope.Frames[f].Act != "held") continue;
                    held++;
                    Assert.Less((rope.Frames[f].Pos - (d.Frames[f].HandL + d.Frames[f].HandR) * 0.5f).magnitude, 0.01f, $"{st.Name}: the rope's end is in the hands");
                    lo = Mathf.Min(lo, rope.Frames[f].Pos.y); hi = Mathf.Max(hi, rope.Frames[f].Pos.y);
                }
                Assert.Greater(held, 60, $"{st.Name}: the rope is in the hands for the pulls");
                Assert.Greater(hi - lo, 0.09f, $"{st.Name}: the rope's end travels down and up (lo {lo:0.000}, hi {hi:0.000})");
                Assert.IsTrue(Enumerable.Range(0, t.Count).Any(f => d.Frames[f].Pose.offset.y > ChurchBellGeo.Lift * 0.8f), $"{st.Name}: the last rise lifts the keeper");
                Assert.AreEqual("set", rope.Frames[t.Count - 1].Act, $"{st.Name}: the rope is back on its hook");
                Assert.AreEqual(0f, Tilt(bell, t.Count - 1), 0.5f, $"{st.Name}: the bell hangs still at the end");
            }
        }

        [Test]
        public void Kid_CoversTheEarsFromTheFirstRing()
        {
            var t = Run("b88c-norman", out _);
            var kid = t.Doll("kid");
            Assert.IsTrue(Enumerable.Range(0, t.Count).Any(f => PoseAt(kid, f) == "BellKidEars" && kid.Frames[f].Pose.armL.x > 140f), "the kid's hands go over the ears");
        }
    }
}
