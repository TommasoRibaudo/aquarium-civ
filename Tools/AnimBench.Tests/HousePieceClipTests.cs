// B86 (animation-specs B86, approved 2026-12-04): how people use the new house pieces, on the game's own scene builders
// (View/Beats/HousePieceScenes.cs), and their eight AnimBench clips (b86-*). The clips are written FROM the builders by WriteHouseClips (run it by
// name after changing a builder: dotnet test Tools/AnimBench.Tests --filter Name=WriteHouseClips), and ClipsMatchTheBuilders keeps them in step.
// The pieces stand where B86.0 puts them (the #894/#895 builders at the fit cap k = 0.85): this file is the director for the clips.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Nodes;
using AnimBench;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;

namespace AnimBenchTests
{
    public class HousePieceClipTests
    {
        const int Nobody = VillageScenes.Nobody;
        static readonly Vector2 Out = Vector2.down; // the lot's −z: toward the camera

        // ---------------------------------------------------------------- the pieces (B86.0)
        // set A village hall: 0.612 × 0.323 at k 0.85, the door at x +0.034 (0.11 wide, 0.153 tall), the eave 0.24 up
        static readonly HouseFront Hall = new HouseFront(Vector2.zero, Out, 0.034f);
        static HouseSeat HallBench => new HouseSeat(Hall.At(-0.17f, HousePieceGeo.BenchOut), Hall.Right, Out, HousePieceGeo.BenchHalf, HousePieceGeo.BenchTop);
        static Vector2 HallBush => Hall.At(0.034f, HousePieceGeo.BushOut);
        // the barrel stack at the front right corner: two standing, one on top between them; the day's extra barrel left of it
        static readonly Vector2 StackA = Hall.At(0.217f, 0.038f), StackB = Hall.At(0.272f, 0.038f), StackTop = Hall.At(0.2445f, 0.038f), Extra = Hall.At(0.15f, 0.05f);
        static Vector2 TapAt => Hall.At(0.034f + 0.09f, 0.04f);
        // set C mead hall: the open double door at x 0, the porch posts at ±0.085 (0.07 out), benches at ±0.26
        static readonly HouseFront Mead = new HouseFront(Vector2.zero, Out, 0f);
        static HouseSeat MeadBenchL => new HouseSeat(Mead.At(-0.26f, 0.03f), Mead.Right, Out, 0.055f, HousePieceGeo.BenchTop);
        // set A wattle hut: 0.374 × 0.272, the door at x +0.068; the woodpile beside the right gable (logs along the depth, open to the street);
        // the hurdle along the left side, 0.1 u off the wall, from 0.17 behind the front to 0.034 in front of it
        static readonly HouseFront Hut = new HouseFront(Vector2.zero, Out, 0.068f);
        // v1_wattle (PiecesHouseLooks.V1Wattle at k 0.85): the woodpile 0.04 behind the middle, logs along the depth, its open end to the street;
        // the hurdle line 0.12 off the left wall from 0.2 behind the middle to 0.12 before it. Owner 2026-12-07 round 3: as the game draws it on
        // a home lot (#919's side pull: the huts fill their lots), the two-log pile against the right wall, its middle PileGap off it, under the eave
        static Vector2 PileMid => Hut.At(HutHalf + PileGap, -0.165f);
        static Vector2 PileEnd => Hut.At(HutHalf + PileGap, -0.115f);
        // the hut's walls (0.374 × 0.272: its half width, its depth) and its thatch (the eave 0.166 up, 0.051 out past the walls, the ridge 0.516 up, 0.0425 either side of the middle)
        const float HutHalf = 0.187f, HutDeep = 0.272f, HutWallTop = 0.187f, HutEaveY = 0.166f, HutOverhang = 0.051f, HutRidgeY = 0.516f, HutRidgeHalf = 0.0425f;
        /// <summary>The pile's middle from the right wall: #919's two-log pile at w/2 + 0.03 (k 0.85), its inner log against the footing.</summary>
        const float PileGap = 0.03f * 0.85f, PileHalfAcross = 0.034f * 0.85f;
        // the wattle hut's thatch as V1Wattle's Hip draws it (k 0.85): its eave's underside (the top 0.166 less the thatch's 0.0425), the
        // slope of the hip face over the pile
        static readonly Roof HutRoof = new Roof(Hut, HutHalf, HutDeep, HutOverhang, HutOverhang, HutEaveY - 0.05f * 0.85f, 0.05f * 0.85f, 0.4125f / 0.23f, HutWallTop);
        static Vector2 HurdleMid => Hut.At(-0.289f, -0.17f);
        // owner 2026-12-04: that hurdle closes a small veg patch beside the hut: #894's line is its hut side; the front, far and back
        // sides close it (x −0.289 … −0.511, 0.034 … 0.306 behind the front)
        static Vector2 PatchMid => Hut.At(-0.4f, -0.17f);
        static Vector2 PatchFront => Hut.At(-0.4f, -0.034f);
        static Vector3 SmokeHole => new Vector3(0.07f, 0.47f, 0.12f);
        // set C inn: the street door at x +0.07, the gallery across the front (0.49 wide, its floor 0.23 up, 0.085 deep), the bench under it at x −0.15
        static readonly HouseFront Inn = new HouseFront(Vector2.zero, Out, 0.07f);

        static double R(float v) => Math.Round(v, 3);
        static JsonArray V(Vector2 v) => new JsonArray(R(v.x), R(v.y));
        static JsonArray V3(Vector3 v) => new JsonArray(R(v.x), R(v.y), R(v.z));
        static float YawOf(Vector2 dir) => Mathf.Atan2(dir.x, dir.y) * Mathf.Rad2Deg;

        static JsonObject Obj(string id, string kind, Vector2 at, float y, float r, float yaw = 0f, Vector2? size = null, JsonObject state = null)
        {
            var o = new JsonObject { ["id"] = id, ["kind"] = kind, ["pos"] = new JsonArray(R(at.x), R(y), R(at.y)), ["radius"] = R(r) };
            if (Mathf.Abs(yaw) > 1e-3f) o["yaw"] = R(yaw);
            if (size.HasValue) o["size"] = V(size.Value);
            if (state != null) o["state"] = state;
            return o;
        }

        static JsonObject Jolt() => new JsonObject { ["jolt"] = 1 }; // the bench answers a hit (AnimBench's B86 jolt)

        /// <summary>A solid piece nobody may stand inside (unless on top of it): a box round <see cref="at"/>, <see cref="half"/> along / across <see cref="along"/>, <see cref="top"/> high.</summary>
        sealed class Solid
        {
            public string Id; public Vector2 at, along; public float halfAlong, halfAcross, top;
            public bool Inside(Vector2 p, float margin) { var d = p - at; var n = new Vector2(-along.y, along.x); return Mathf.Abs(Vector2.Dot(d, along)) < halfAlong - margin && Mathf.Abs(Vector2.Dot(d, n)) < halfAcross - margin; }
        }

        sealed class Stage
        {
            public string Name, Notes;
            public readonly List<(HouseUse use, float at)> Uses = new List<(HouseUse, float)>();
            public readonly Dictionary<int, string> Id = new Dictionary<int, string>();
            public readonly HashSet<int> Kids = new HashSet<int>();
            public readonly List<JsonObject> Objects = new List<JsonObject>();
            public readonly List<Solid> Solids = new List<Solid>();
            /// <summary>The front walls (nobody stands behind one unless hidden, in its doorway or up on the gallery): the front, its half width, the door's half width.</summary>
            public readonly List<(HouseFront f, float half, float door)> Walls = new List<(HouseFront, float, float)>();
            public Func<int, CampPart, string> Target = (k, p) => null;
            public Vector2 Focus; public float Span = 1.2f, Yaw = 28f;
            /// <summary>The hut's smoke hole (a thick smoke shown there for 10 s on each <see cref="HouseFx.SmokeUp"/>).</summary>
            public Vector3? SmokeAt;
            public string[] KnownGaps = new string[0];
            /// <summary>Members already at it before their first use (the weeder in the patch): seen doing their first part's move from the start, not hidden.</summary>
            public readonly HashSet<int> Busy = new HashSet<int>();
            public void Who(int key, string id, bool kid = false) { Id[key] = id; if (kid) Kids.Add(key); }
            public HouseUse Add(HouseUse u, float at = 0f) { Uses.Add((u, at)); return u; }
        }

        // ---------------------------------------------------------------- the drawn pieces
        static void HallPieces(Stage st, bool stack = true, float bushBrown = -1f)
        {
            st.Objects.Add(Obj("house", "house", Hall.mid, 0f, 0.3f, YawOf(Out), new Vector2(0.612f, 0.323f), new JsonObject { ["doorX"] = 0.034, ["doorW"] = 0.11, ["doorH"] = 0.153, ["eave"] = 0.24, ["roof"] = 0.27, ["win0"] = -0.2125, ["win1"] = 0.23, ["winY"] = 0.15, ["winW"] = 0.06, ["winH"] = 0.05 }));
            var b = HallBench;
            st.Objects.Add(Obj("bench", "bench", b.at, b.top, b.halfLong, YawOf(Out), new Vector2(b.halfLong * 2f, 0.038f), Jolt()));
            st.Solids.Add(new Solid { Id = "bench", at = b.at, along = b.along, halfAlong = b.halfLong, halfAcross = 0.02f, top = b.top });
            var bush = HallBush;
            st.Objects.Add(Obj("stake", "alestake", Hall.At(0.034f, 0f), 0.221f, 0.03f, YawOf(Out), null, new JsonObject { ["tx"] = R(bush.x), ["ty"] = R(HousePieceGeo.BushLowA + HousePieceGeo.BushR), ["tz"] = R(bush.y) }));
            if (bushBrown >= 0f) // the bush hanging today (the brew day and the jump bring their own)
                st.Objects.Add(Obj("bush", "bushball", bush, HousePieceGeo.BushLowA + HousePieceGeo.BushR, HousePieceGeo.BushR, 0f, null, new JsonObject { ["brown"] = R(bushBrown) }));
            if (stack)
            {
                st.Objects.Add(Obj("barrelA", "barrel", StackA, 0f, HousePieceGeo.BarrelR)); st.Objects.Add(Obj("barrelB", "barrel", StackB, 0f, HousePieceGeo.BarrelR));
                st.Objects.Add(Obj("stack", "barrel", StackTop, HousePieceGeo.BarrelH, HousePieceGeo.BarrelR));
                st.Solids.Add(new Solid { Id = "stack", at = (StackA + StackB) * 0.5f, along = Hall.Right, halfAlong = 0.055f, halfAcross = 0.027f, top = 0.12f });
            }
            st.Walls.Add((Hall, 0.306f, 0.055f));
        }

        static void MeadPieces(Stage st)
        {
            st.Objects.Add(Obj("house", "house", Mead.mid, 0f, 0.3f, YawOf(Out), new Vector2(0.66f, 0.32f), new JsonObject { ["doorX"] = 0.0, ["doorW"] = 0.11, ["doorH"] = 0.16, ["eave"] = 0.2, ["roof"] = 0.27 }));
            foreach (int s in new[] { -1, 1 })
            {
                var post = Mead.At(s * HousePieceGeo.PorchPostX, HousePieceGeo.PorchPostOut);
                st.Objects.Add(Obj(s < 0 ? "postL" : "postR", "post", post, 0.21f, 0.012f));
                st.Solids.Add(new Solid { Id = "post", at = post, along = Mead.Right, halfAlong = 0.012f, halfAcross = 0.012f, top = 0.25f });
                var b = new HouseSeat(Mead.At(s * 0.26f, 0.03f), Mead.Right, Out, 0.055f, HousePieceGeo.BenchTop);
                st.Objects.Add(Obj(s < 0 ? "bench" : "benchR", "bench", b.at, b.top, b.halfLong, YawOf(Out), new Vector2(0.11f, 0.034f), Jolt()));
                st.Solids.Add(new Solid { Id = "bench", at = b.at, along = b.along, halfAlong = b.halfLong, halfAcross = 0.017f, top = b.top });
            }
            st.Objects.Add(Obj("porch", "roof", Mead.mid, 0.25f, 0.12f, YawOf(Out), new Vector2(0.24f, HousePieceGeo.PorchEdgeOut), new JsonObject { ["edgeH"] = HousePieceGeo.PorchEdgeH }));
            st.Objects.Add(Obj("barrel", "barrel", Mead.At(0.3f, 0.085f), 0f, HousePieceGeo.BarrelR));
            st.Walls.Add((Mead, 0.33f, 0.055f));
        }

        static void HutPieces(Stage st)
        {
            st.Objects.Add(Obj("house", "hut", Hut.mid, 0f, 0.25f, YawOf(Out), new Vector2(0.374f, 0.272f), new JsonObject { ["eave"] = 0.187, ["foot"] = 0.0255, ["roofEave"] = 0.166, ["ridge"] = 0.516, ["ridgeHalf"] = 0.0425, ["overhang"] = 0.051, ["doorX"] = 0.068, ["doorW"] = 0.085, ["doorH"] = 0.145, ["winX"] = -0.085, ["winY"] = 0.128 }));
            st.Objects.Add(Obj("smoke", "smoke", new Vector2(SmokeHole.x, SmokeHole.z), SmokeHole.y, 0.02f)); // the fire inside, always a little
            st.SmokeAt = SmokeHole;
            st.Objects.Add(Obj("pile", "pile", PileMid, HousePieceGeo.PileTop, 0.05f, YawOf(Out), new Vector2(0.1f, PileHalfAcross * 2f), new JsonObject { ["logs"] = 2 }));
            st.Solids.Add(new Solid { Id = "pile", at = PileMid, along = Out, halfAlong = 0.05f, halfAcross = PileHalfAcross, top = HousePieceGeo.PileTop });
            st.Objects.Add(Obj("patch", "patch", PatchMid, 0f, 0.1f, YawOf(Out), new Vector2(0.2f, 0.25f), new JsonObject { ["rows"] = 4 }));
            void Fence(string id, Vector2 mid, Vector2 along, float len)
            {
                st.Objects.Add(Obj(id, "rail", mid, HousePieceGeo.HurdleTop, len * 0.5f, YawOf(new Vector2(along.y, -along.x)), new Vector2(len, 0.016f)));
                st.Solids.Add(new Solid { Id = id, at = mid, along = along, halfAlong = len * 0.5f, halfAcross = 0.008f, top = HousePieceGeo.HurdleTop });
            }
            Fence("hurdleSide", HurdleMid, Out, 0.272f);           // #894's line, the hut side
            Fence("hurdle", PatchFront, Hut.Right, 0.222f);        // the street side, where they lean and hop
            Fence("hurdleFar", Hut.At(-0.511f, -0.17f), Out, 0.272f);
            Fence("hurdleBack", Hut.At(-0.4f, -0.306f), Hut.Right, 0.222f);
            st.Objects.Add(Obj("stakeMid", "post", PatchFront, HousePieceGeo.HurdleTop + 0.015f, 0.008f));
            st.Walls.Add((Hut, 0.187f, 0.043f));
        }

        static void InnPieces(Stage st)
        {
            st.Objects.Add(Obj("house", "house", Inn.mid, 0f, 0.3f, YawOf(Out), new Vector2(0.54f, 0.32f), new JsonObject { ["doorX"] = 0.07, ["doorW"] = 0.1, ["doorH"] = 0.16, ["eave"] = 0.46, ["roof"] = 0.22, ["win0"] = -0.15, ["winY"] = 0.15, ["winW"] = 0.11, ["winH"] = 0.07, ["upWin0"] = -0.17, ["upWin1"] = 0.17, ["upY"] = 0.33, ["upW"] = 0.06, ["upH"] = 0.065, ["gdoorX"] = 0.0, ["gdoorW"] = 0.06, ["gdoorH"] = 0.13 }));
            st.Objects.Add(Obj("gallery", "gallery", Inn.mid, HousePieceGeo.GalleryFloor, 0.25f, YawOf(Out), new Vector2(0.49f, HousePieceGeo.GalleryDeep), new JsonObject { ["railUp"] = HousePieceGeo.RailUp, ["doorX"] = 0.07 }));
            var b = new HouseSeat(Inn.At(-0.15f, 0.04f), Inn.Right, Out, 0.06f, HousePieceGeo.BenchTop);
            st.Objects.Add(Obj("bench", "bench", b.at, b.top, b.halfLong, YawOf(Out), new Vector2(0.12f, 0.034f), Jolt()));
            st.Solids.Add(new Solid { Id = "bench", at = b.at, along = b.along, halfAlong = b.halfLong, halfAcross = 0.017f, top = b.top });
            // the gallery's posts: at its two ends here (where #895 stands them is a B86.0 check for the Editor)
            foreach (float x in new[] { -0.235f, 0.235f })
            {
                var p = Inn.At(x, HousePieceGeo.GalleryDeep);
                st.Solids.Add(new Solid { Id = "gallery post", at = p, along = Inn.Right, halfAlong = 0.01f, halfAcross = 0.01f, top = HousePieceGeo.GalleryFloor });
            }
            st.Walls.Add((Inn, 0.27f, 0.05f));
        }

        // ---------------------------------------------------------------- the eight clips (B86.11)
        static Stage TavernEvening()
        {
            var st = new Stage { Name = "b86-tavern-evening", Focus = Hall.At(-0.08f, 0.22f), Span = 1.05f,
                Notes = "B86 a.3 + a.1 + a.2 at the set A village hall (HousePieceScenes.SetOutMugs, BenchDrink; generated by HousePieceClipTests): the server comes out of the door with three mugs hugged, sets them on the bench one by one (bent over, the hits, each lands on the seat), wipes the seat and goes in. Two drinkers come up, turn their backs to the wall, sit and take a mug each; they sip out of step and chat, then clink (the hit, droplets) and sip together. A kid climbs onto the free end beside the parent, swings the legs, gets one sip from the parent's mug (passed down and back), shudders, the parent laughs; the kid hops down and runs off. They stand, the last one stretches, the mugs stay on the seat. The village hall is drawn as a flat front (door, windows), the stake and its bush over the door, the barrel stack at the corner. Every number [est].",
                KnownGaps = new string[0] };
            HallPieces(st, true, 0.3f);
            st.Who(1, "server"); st.Who(2, "drinkerA"); st.Who(3, "drinkerB"); st.Who(4, "kid", true);
            var a3 = st.Add(SetOutMugs());
            var spots = HousePieceScenes.MugSpots(HallBench);
            st.Add(HousePieceScenes.BenchDrink(new[] { 2, 3 }, new[] { Hall.At(-0.75f, 0.45f), Hall.At(0.55f, 0.55f) }, HallBench, Hall, 9f, 0f, spots, 4, Hall.At(0.6f, 0.35f)), a3.scene.Length - 1.6f);
            st.Target = (k, p) => p.pose == (CampPoseFn)HousePieceScenes.SetMugsPose ? "bench" : p.pose == (CampPoseFn)HousePieceScenes.BenchClinkLPose || p.pose == (CampPoseFn)HousePieceScenes.BenchClinkRPose ? "@puff" : null;
            return st;
        }
        static HouseUse SetOutMugs() => HousePieceScenes.SetOutMugs(1, HallBench, Hall, 0f);

        static Stage BrewDay()
        {
            var st = new Stage { Name = "b86-brew-day", Focus = Hall.At(0.03f, 0.22f), Span = 1.25f,
                Notes = "B86 c.1 + c.2 + d.3, brew day at the set A village hall (HousePieceScenes.BrewDay; generated by HousePieceClipTests): the innkeeper comes out with a green bush and sets it down; on tiptoe under the stake (the bush's underside 0.233 u: just in reach) unhooks the old brown bush (it drops, brown bits), lifts the fresh one and ties it on (the hit: it pops), steps back hands on hips looking up, tosses the old one in at the door. Three passers-by stop, look up at the bush, nod and turn in to the door fan. The innkeeper rolls the new barrel out, stands it on end beside the door frame (dust), sets a spigot, kneels a mallet's length off and knocks it in (two strikes, head first: the hits), a spurt; draws the first mug, gets up, holds it out to the first one in, who takes it, sips and nods; the other two clap once. Every number [est].",
                KnownGaps = new string[0] };
            HallPieces(st);
            st.Who(10, "innkeeper"); st.Who(11, "passerA"); st.Who(12, "passerB"); st.Who(13, "passerC");
            // they come in from off the picture, and wait left of the door (the barrel and its tap stay in sight on the right)
            var from = new[] { Hall.At(-1.0f, 0.4f), Hall.At(1.05f, 0.45f), Hall.At(-0.95f, 0.7f) };
            var to = new[] { Hall.At(-0.06f, 0.22f), Hall.At(-0.2f, 0.2f), Hall.At(-0.14f, 0.32f) };
            st.Add(HousePieceScenes.BrewDay(10, Hall, HallBush, HousePieceGeo.BushLowA, TapAt, new[] { 11, 12, 13 }, from, to, 0f));
            st.Target = (k, p) => p.pose == (CampPoseFn)HousePieceScenes.UnhookPose || p.pose == (CampPoseFn)HousePieceScenes.TieBushPose ? "stake"
                : p.pose == (CampPoseFn)HousePieceScenes.TipUprightPose ? "@puff" : p.pose == (CampPoseFn)HousePieceScenes.SpigotTapPose ? "@spigot"
                : p.pose == (CampPoseFn)HousePieceScenes.StopBarrelPose ? "@barrel" : null;
            return st;
        }

        static Stage BushJump()
        {
            var st = new Stage { Name = "b86-bush-jump", Focus = Hall.At(0.03f, 0.2f), Span = 0.9f,
                Notes = "B86 c.3 at the set A village hall (HousePieceScenes.BushJump; generated by HousePieceClipTests): a kid runs under the ale stake, looks up, jumps and misses by a hair, jumps again higher and touches the bush (the hit: it bobs, leaf bits), laughs and runs off. A second kid misses twice; a grown-up near lifts them under the arms and they touch it, both laugh. The bush is half browned (mid-season). Every number [est].",
                KnownGaps = new string[0] };
            HallPieces(st);
            st.Who(20, "kidA", true); st.Who(21, "kidB", true); st.Who(22, "grownup");
            st.Add(HousePieceScenes.BushJump(20, Hall.At(-0.5f, 0.45f), 21, Hall.At(0.55f, 0.5f), 22, Hall.At(0.45f, 0.6f), HallBush, HousePieceGeo.BushLowA, Hall, 0f));
            st.Target = (k, p) => p.pose == (CampPoseFn)HousePieceScenes.JumpTouchPose || p.pose == (CampPoseFn)HousePieceScenes.LiftedKidPose ? "@bush" : null;
            return st;
        }

        static Stage Barrels()
        {
            var st = new Stage { Name = "b86-barrels", Focus = Hall.At(0.12f, 0.2f), Span = 1.0f,
                Notes = "B86 d.1 + d.4 + d.2 at the set A village hall (HousePieceScenes.BarrelRollIn, BarrelPerch, BarrelToDoor; generated by HousePieceClipTests): the brewer rolls a full barrel in (leaning on it), stops it with a hand, tips it upright beside the stack (the hit, dust) and pats its top twice (the hits). An evening drinker with the bench taken sets the mug on the stack, hops up onto that standing barrel, takes the mug back and sips, heels drumming now and then, and hops down. Next morning the innkeeper tips it onto its side and rolls it to the door and in. Every number [est].",
                KnownGaps = new string[0] };
            HallPieces(st, true, 0.6f);
            st.Who(30, "brewer"); st.Who(31, "drinker"); st.Who(32, "innkeeper");
            var d1 = st.Add(HousePieceScenes.BarrelRollIn(30, Hall.At(0.65f, 0.4f), Extra, Hall, 0f));
            var d4 = st.Add(HousePieceScenes.BarrelPerch(31, Hall.At(-0.5f, 0.5f), Extra, StackTop, 0.12f, Hall, 7f, 0f), d1.scene.Length - 1.5f);
            st.Add(HousePieceScenes.BarrelToDoor(32, Extra, Hall, 0f), d1.scene.Length - 1.5f + d4.scene.Length - 0.5f);
            st.Target = (k, p) => p.pose == (CampPoseFn)HousePieceScenes.TipUprightPose ? "@puff" : p.pose == (CampPoseFn)HousePieceScenes.PatTopPose || p.pose == (CampPoseFn)HousePieceScenes.StopBarrelPose ? "@barrel"
                : p.pose == (CampPoseFn)HousePieceScenes.SetOnPose ? "stack" : null;
            return st;
        }

        static Stage Porch()
        {
            var st = new Stage { Name = "b86-porch", Focus = Mead.At(-0.07f, 0.22f), Span = 1.05f,
                Notes = "B86 b.2 + b.4 + b.3 at the set C mead hall (HousePieceScenes.PorchLean, PorchKids, PorchShelter; generated by HousePieceClipTests): an evening drinker leans a shoulder on the left porch post (PostLean) and chats with the one on the left bench, both sipping, then pushes off. Two kids sit on the footing's lip either side of the open door, legs swinging, chins in hands; a grown-up goes in and the kid nearer leans aside. Rain: three hurry in under the porch, two grown-ups stand against the wall either side of the porch, shoulders up, their heads clear of its roof's ends; a kid squeezes in last under the porch roof between the posts (owner 2026-12-07 round 2: a grown-up's head doesn't fit under it) and the other two budge; when it stops one holds a hand out past the eave and they go. The porch roof is drawn as an outline (heads under it are the B86.0 check for AnimLab). Every number [est].",
                KnownGaps = new string[0] };
            MeadPieces(st);
            st.Who(40, "leaner"); st.Who(41, "sitter"); st.Who(42, "kidA", true); st.Who(43, "kidB", true); st.Who(44, "goesIn");
            st.Who(45, "shelterA"); st.Who(46, "shelterB"); st.Who(47, "shelterC", true);
            var b2 = st.Add(HousePieceScenes.PorchLean(40, Mead.At(-0.7f, 0.5f), 41, Mead.At(-0.75f, 0.3f), MeadBenchL, Mead, -1, 0f));
            var b4 = st.Add(HousePieceScenes.PorchKids(new[] { 42, 43 }, new[] { Mead.At(-0.6f, 0.45f), Mead.At(0.6f, 0.45f) }, 44, Mead.At(0.5f, 0.6f), Mead, 6f, 0f), b2.scene.Length - 2f);
            st.Add(HousePieceScenes.PorchShelter(new[] { 45, 46, 47 }, new[] { Mead.At(-0.7f, 0.45f), Mead.At(0.7f, 0.4f), Mead.At(0.4f, 0.7f) }, Mead, 4f, 0f, new[] { false, false, true }), b2.scene.Length - 2f + b4.scene.Length - 1f);
            return st;
        }

        static Stage Woodpile()
        {
            var st = new Stage { Name = "b86-woodpile", Focus = Hut.At(0.1f, -0.22f), Span = 1.2f, Yaw = -32f, // the pile's side (the hut's right) to the camera
                Notes = "B86 e.1 + e.4 at the set A wattle hut, a family's home (v1_wattle at k 0.85: daub walls on a timber footing, a hipped thatch with smoke holes, the hide door; its woodpile against the right wall as a home lot draws it, two logs wide under the eave, logs along the depth, the open end to the street; the hurdle closing the veg patch on the left) (HousePieceScenes.WoodFetch, PileClimb; generated by HousePieceClipTests): the household's grown-up comes out of the hut door to the pile's open end, bends and lifts three logs one by one into the arms (the hits), straightens with a little stagger and carries them back in at the door; soon the smoke from the smoke hole thickens (the fire fed, 10 s). A kid comes up to the pile's outer side, turns its back to it and hops up onto the low outer log; it sits there facing away from the wall, hunched, chin in hands, legs swinging and looking round (owner 2026-12-07 round 3: never on the pile's top, under the eave), then hops down away from the wall; a log rolls off as they hop down: the kid looks at it, looks at the door, pushes it back (the hit) and runs off. Every number [est].",
                KnownGaps = new string[0] };
            HutPieces(st);
            st.Who(50, "fetcher"); st.Who(51, "kid", true);
            var e1 = st.Add(HousePieceScenes.WoodFetch(50, Hut.Inside, PileEnd, -Out, Hut, 0f, true));
            st.Add(HousePieceScenes.PileClimb(51, Hut.At(0.65f, 0.5f), PileMid, Out, Hut, true, 0f, Hut.Right, PileGap), e1.scene.Length - 2f);
            st.Target = (k, p) => p.pose == (CampPoseFn)HousePieceScenes.LogsUpPose ? "pile" : p.pose == (CampPoseFn)HousePieceScenes.PushLogPose ? "@log" : null;
            return st;
        }

        static Stage Hurdle()
        {
            var st = new Stage { Name = "b86-hurdle", Focus = Hut.At(-0.25f, 0.0f), Span = 1.2f,
                Notes = "B86 f.1 + f.3 + f.4 (owner 2026-12-04: the wattle hut's hurdle closes the family's small veg patch beside it, cabbage and bean rows on dark soil; the uses are about the patch) at the set A wattle hut (the woodpile clip's hut) (HousePieceScenes.HurdleMend, HurdleChat, HurdleClimb; generated by HousePieceClipTests): a grown-up of the house kneels at the patch's street-side fence where its middle stake leans (animals would get in), pushes it straight (the hit), shuffles back a mallet's length along the fence and taps it in (three strikes, head first: the hits, bark chips), gets up, nods and goes. Inside the patch the household one weeds a row (the Weed move); a neighbour passing in the street comes up to the fence, the weeder gets up and comes over: both lean on the fence, hands on its top, chat in turns, laugh together; the neighbour goes on and the weeder goes back to the row. A kid runs at the fence, hands on its top and hops over into the patch by the cabbages (clipping the top: the fence wobbles, a guilty look back); the weeder looks up and waves them off; the kid hops back out and runs home. A second kid climbs onto the fence top, sits swinging and slides off the street side. Every number [est].",
                KnownGaps = new string[0] };
            HutPieces(st);
            st.Who(60, "mender"); st.Who(61, "weeder"); st.Busy.Add(61); st.Who(62, "neighbour"); st.Who(63, "kidA", true); st.Who(64, "kidB", true);
            var weedAt = Hut.At(-0.43f, -0.2f);
            var f1 = st.Add(HousePieceScenes.HurdleMend(60, Hut.At(0.068f, 0.2f), PatchFront, Out, 0f));
            float at3 = f1.scene.Length - 1.5f;
            var f3 = st.Add(HousePieceScenes.HurdleChat(61, weedAt, 62, Hut.At(-1.0f, 0.3f), PatchFront, -Out, 7f, 0f, true), at3);
            st.Add(HousePieceScenes.HurdleClimb(63, Hut.At(-0.15f, 0.6f), 64, Hut.At(-0.8f, 0.5f), Hut.At(-0.46f, -0.034f), Out, true, 3f, 0f, 61, weedAt), at3 + f3.scene.Length);
            st.Target = (k, p) => p.pose == (CampPoseFn)HousePieceScenes.PushStakePose || p.pose == (CampPoseFn)HousePieceScenes.StakeTapPose ? "stakeMid"
                : p.pose == (CampPoseFn)HousePieceScenes.HurdleHopPose ? "hurdle" : null;
            return st;
        }

        static Stage Gallery()
        {
            var st = new Stage { Name = "b86-gallery", Focus = Inn.At(0.0f, 0.14f), Span = 1.0f,
                Notes = "B86 g.0 + g.2 + g.3 at the set C inn (HousePieceScenes.GalleryEvening; generated by HousePieceClipTests): two evening drinkers go in at the street door one after the other, are hidden 4 s (the stair inside, implied) and step out of the gallery door (the middle upper window, Q1); along the floor to the rail, hands on it, looking down, sipping out of step and chatting. A friend walks by below, stops, looks up and waves; the first leaner waves back down, then raises the mug while the friend raises an empty hand (a toast across the height), both laugh; the friend goes in at the door and 4 s later steps out on the gallery to the third rail spot. Then all three go back in by the gallery door. Every number [est].",
                KnownGaps = new string[0] };
            InnPieces(st);
            st.Who(70, "leanerA"); st.Who(71, "leanerB"); st.Who(72, "friend");
            st.Add(HousePieceScenes.GalleryEvening(new[] { 70, 71 }, new[] { Inn.At(-0.6f, 0.45f), Inn.At(0.6f, 0.5f) }, 72, Inn.At(-0.8f, 0.35f), Inn, 16f, 0f));
            return st;
        }

        static IEnumerable<Stage> All()
        {
            yield return TavernEvening(); yield return BrewDay(); yield return BushJump(); yield return Barrels();
            yield return Porch(); yield return Woodpile(); yield return Hurdle(); yield return Gallery();
        }

        // ---------------------------------------------------------------- stage → clip
        /// <summary>A carried thing's step as the clip writes it (<c>"at"</c>: a doll anchor, a point or "gone").</summary>
        static JsonObject Step(Stage st, HouseUse u, float off, HouseHold h)
        {
            var o = new JsonObject { ["t"] = R(h.t + off) };
            string id(int m) => st.Id[u.scene.keys[m]];
            switch (h.grip)
            {
                case HouseGrip.Ground: o["at"] = V3(h.at); break;
                case HouseGrip.HandR: o["at"] = id(h.member) + ".hand"; break;
                case HouseGrip.HandL: o["at"] = id(h.member) + ".handL"; break;
                case HouseGrip.Hands: o["at"] = id(h.member) + ".hands"; break;
                case HouseGrip.Pair: o["at"] = id(h.member) + ".hand|" + id(h.member2) + ".handL"; break;
                case HouseGrip.Front: o["at"] = id(h.member) + ".front"; break;
                case HouseGrip.Back: o["at"] = id(h.member) + ".back"; break;
                default: o["at"] = "gone"; break;
            }
            if (h.move > 1e-4f) o["move"] = R(h.move);
            if (h.arc > 1e-4f) o["arc"] = R(h.arc);
            if (h.tilt > 1e-3f) o["tilt"] = R(h.tilt);
            return o;
        }

        static string KindOf(HouseThingKind k) => k switch
        {
            HouseThingKind.Bush => "bushball", HouseThingKind.Mug => "mug", HouseThingKind.Log => "log", HouseThingKind.Cloth => "cloth",
            HouseThingKind.Barrel => "barrel", HouseThingKind.Spigot => "spigot", HouseThingKind.Table => "table", _ => "panel",
        };

        /// <summary>The clip's objects: the stage's pieces, every use's things (a thing that starts on the ground where an earlier one was left joins
        /// it: one mug from the server's arms to the drinker's hand), and a puff for each droplets / dust / chips / grass / leaves effect.</summary>
        static List<JsonObject> Objects(Stage st, out List<(string id, float t, Vector3 at)> puffs, out Dictionary<HouseThing, string> thingIds)
        {
            var list = st.Objects.Select(o => (JsonObject)JsonNode.Parse(o.ToJsonString())).ToList();
            var open = new List<(JsonObject obj, Vector3 at, float t, HouseThingKind kind)>();
            thingIds = new Dictionary<HouseThing, string>();
            var count = new Dictionary<string, int>();
            foreach (var (u, off) in st.Uses.OrderBy(x => x.at))
                foreach (var th in u.things)
                {
                    var steps = th.path.OrderBy(h => h.t).ToList();
                    JsonObject obj = null; int skip = 0;
                    if (steps.Count > 0 && steps[0].grip == HouseGrip.Ground)
                    {
                        int j = open.FindIndex(x => x.kind == th.kind && (x.at - steps[0].at).magnitude < 0.02f && x.t <= steps[0].t + off + 1e-3f);
                        if (j >= 0) { obj = open[j].obj; open.RemoveAt(j); skip = 1; }
                    }
                    if (obj == null)
                    {
                        string kind = KindOf(th.kind);
                        count[kind] = count.TryGetValue(kind, out var c) ? c + 1 : 1;
                        obj = new JsonObject { ["id"] = kind + count[kind], ["kind"] = kind, ["radius"] = R(th.kind == HouseThingKind.Bush ? HousePieceGeo.BushR : th.kind == HouseThingKind.Barrel ? HousePieceGeo.BarrelR : 0.012f), ["carry"] = new JsonArray() };
                        if (th.kind == HouseThingKind.Bush) obj["state"] = new JsonObject { ["brown"] = R(th.brown) };
                        list.Add(obj);
                    }
                    thingIds[th] = (string)obj["id"];
                    var arr = (JsonArray)obj["carry"];
                    for (int i = skip; i < steps.Count; i++) arr.Add(Step(st, u, off, steps[i]));
                    var last = steps.Count > 0 ? steps[steps.Count - 1] : default;
                    if (steps.Count > 0 && last.grip == HouseGrip.Ground) open.Add((obj, last.at, last.t + off, th.kind));
                }
            puffs = new List<(string, float, Vector3)>();
            int n = 0;
            if (st.SmokeAt.HasValue)
                foreach (var (u, off) in st.Uses)
                    foreach (var f in u.scene.fx.Where(f => HousePieceScenes.FxOf(f) == HouseFx.SmokeUp))
                        list.Add(new JsonObject { ["id"] = "smokeThick" + (++n), ["kind"] = "smoke", ["pos"] = V3(st.SmokeAt.Value), ["radius"] = 0.02, ["showAt"] = R(f.time + off), ["hideAt"] = R(f.time + off + 10f), ["state"] = new JsonObject { ["thick"] = 1 } });
            foreach (var (u, off) in st.Uses)
                foreach (var f in u.scene.fx)
                    if (f.kind is CampFxKind.Droplets or CampFxKind.Dust or CampFxKind.Chips or CampFxKind.Grass or CampFxKind.Leaves && f.anchor == CampAnchor.Ground)
                    {
                        string pid = "puff" + (++n);
                        float t = f.time + off;
                        var o = new JsonObject { ["id"] = pid, ["kind"] = "puff", ["pos"] = V3(f.at), ["radius"] = 0.02, ["showAt"] = R(t), ["hideAt"] = R(t + 0.45f), ["state"] = new JsonObject { ["fx"] = (int)f.kind } };
                        list.Add(o); puffs.Add((pid, t, f.at));
                    }
            return list;
        }

        static JsonObject ToClip(Stage st)
        {
            var objs = Objects(st, out var puffs, out var thingIds);
            float dur = st.Uses.Max(x => x.at + x.use.scene.Length) + 0.8f;
            // every member's parts across the uses, in clip seconds
            var byKey = new Dictionary<int, List<(CampPart p, float off, HouseUse u)>>();
            foreach (var (u, off) in st.Uses)
                for (int m = 0; m < u.scene.Count; m++)
                {
                    int key = u.scene.keys[m];
                    if (!byKey.TryGetValue(key, out var l)) byKey[key] = l = new List<(CampPart, float, HouseUse)>();
                    foreach (var p in u.scene.parts[m]) l.Add((p, off, u));
                }
            var dolls = new JsonArray();
            foreach (var key in st.Id.Keys.Where(byKey.ContainsKey))
            {
                var parts = byKey[key].OrderBy(x => x.p.from + x.off).ToList();
                var segs = new JsonArray();
                var first = parts[0];
                float start = first.p.from + first.off;
                var cur = StartOf(first.u, key);
                bool busy = start > 1e-3f && st.Busy.Contains(key); // already at it: their first part runs from the clip's start
                if (start > 1e-3f && !busy) segs.Add(new JsonObject { ["t"] = 0, ["dur"] = R(start), ["pos"] = V(cur), ["hidden"] = true });
                float lastEnd = busy ? 0f : start;
                foreach (var (p, off, u) in parts)
                {
                    float from = p.from + off, len = p.to - p.from;
                    if (busy && p == first.p) { len += from; from = 0f; }
                    if (len <= 1e-4f) continue;
                    if (from > lastEnd + 1e-3f) segs.Add(new JsonObject { ["t"] = R(lastEnd), ["dur"] = R(from - lastEnd), ["pos"] = V(cur), ["style"] = "Stand" });
                    var to = p.keepSpot ? cur : p.pos;
                    string poseName = HousePieceScenes.NameOf(p.pose);
                    if (p.pose != null && poseName == null) throw new InvalidOperationException($"{st.Name}: an unnamed pose on {st.Id[key]} at {from:0.00}");
                    JsonObject Seg(float t0, float d)
                    {
                        var o = new JsonObject { ["t"] = R(t0), ["dur"] = R(d) };
                        if (p.prop != PropKind.None) { o["prop"] = p.prop.ToString(); o["slot"] = p.slot.ToString(); }
                        return o;
                    }
                    if (p.style == DollStyle.Hidden) { var h = Seg(from, len); h["pos"] = V(to); h["hidden"] = true; segs.Add(h); cur = to; lastEnd = from + len; continue; }
                    float dist = (to - cur).magnitude, wt = 0f;
                    if (dist > 1e-4f)
                    {
                        wt = p.step ? len : Mathf.Min(len, dist / Mathf.Max(0.02f, p.speed)); // a step is one beat: its pose's clock runs over the whole part
                        var w = Seg(from, wt); w["from"] = V(cur); w["to"] = V(to); w["style"] = "Stand";
                        if (p.poseWalking && poseName != null) w["pose"] = poseName;
                        w["label"] = p.run ? "run" : p.step ? "step" : "walk";
                        if (p.step) { w["beatStep"] = true; w["face"] = V(p.face); }
                        string tgt = p.poseWalking ? TargetOf(st, key, p, from, from + wt, puffs, thingIds, u) : null;
                        if (tgt != null) w["target"] = tgt;
                        segs.Add(w);
                    }
                    float rest = len - wt;
                    if (rest > 1e-3f)
                    {
                        var r = Seg(from + wt, rest); r["pos"] = V(to); r["style"] = p.style.ToString();
                        if (p.step) r["beatStep"] = true;
                        if ((p.face - to).sqrMagnitude > 1e-6f && !p.keepSpot) r["face"] = V(p.face);
                        if (poseName != null) { r["pose"] = poseName; r["label"] = poseName; }
                        if (p.pose == (CampPoseFn)HousePieceScenes.UpFromRowPose) r["endBeat"] = true; // the weeding's end, seen once
                        string tgt = TargetOf(st, key, p, from + wt, from + len, puffs, thingIds, u);
                        if (tgt != null) r["target"] = tgt;
                        segs.Add(r);
                    }
                    cur = to; lastEnd = from + len;
                }
                // done with every use while the clip goes on: they have left the picture (the director gives them back to their day)
                if (dur - lastEnd > 1e-3f && st.Busy.Contains(key)) segs.Add(new JsonObject { ["t"] = R(lastEnd), ["dur"] = R(dur - lastEnd), ["pos"] = V(cur), ["style"] = "Stand", ["face"] = V(first.p.face) }); // stays in the patch
                else if (dur - lastEnd > 1.5f) segs.Add(new JsonObject { ["t"] = R(lastEnd + 0.4f), ["dur"] = R(dur - lastEnd - 0.4f), ["pos"] = V(cur), ["hidden"] = true });
                var d = new JsonObject { ["id"] = st.Id[key], ["seed"] = 8600 + key };
                if (st.Kids.Contains(key)) d["kid"] = true;
                d["timeline"] = segs;
                dolls.Add(d);
            }
            var o2 = new JsonArray(); foreach (var o in objs) o2.Add(o);
            var gaps = new JsonArray(); foreach (var g in st.KnownGaps) gaps.Add(g);
            return new JsonObject
            {
                ["name"] = st.Name, ["notes"] = st.Notes,
                ["duration"] = R(dur), ["fps"] = 30, ["warmup"] = 0.5,
                ["camera"] = new JsonObject { ["view"] = "default", ["focus"] = V(st.Focus), ["span"] = R(st.Span), ["yaw"] = R(st.Yaw), ["pitch"] = 32 },
                ["sheet"] = new JsonObject { ["from"] = 0.2, ["to"] = R(dur - 0.3f), ["frames"] = 24, ["columns"] = 6 },
                ["knownGaps"] = gaps, ["objects"] = o2, ["dolls"] = dolls,
            };
        }

        /// <summary>Where a member starts in a use.</summary>
        static Vector2 StartOf(HouseUse u, int key) => u.starts[key];

        /// <summary>The target of a hit part: the stage's rule; "@puff": the puff that shows during the part, nearest it; "@spigot", "@bush", "@barrel":
        /// the use's thing of that kind standing nearest.</summary>
        static string TargetOf(Stage st, int key, CampPart p, float a, float b, List<(string id, float t, Vector3 at)> puffs, Dictionary<HouseThing, string> things, HouseUse u)
        {
            string t = st.Target(key, p);
            if (t == null || !t.StartsWith("@")) return t;
            if (t == "@puff")
            {
                var c = puffs.Where(x => x.t >= a - 0.05f && x.t <= b + 0.05f).OrderBy(x => (new Vector2(x.at.x, x.at.z) - p.pos).sqrMagnitude).ToList();
                return c.Count > 0 ? c[0].id : null;
            }
            var kind = t == "@spigot" ? HouseThingKind.Spigot : t == "@bush" ? HouseThingKind.Bush : t == "@log" ? HouseThingKind.Log : HouseThingKind.Barrel;
            float off = st.Uses.First(y => y.use == u).at;
            // the one of that kind in hand now, else the one standing nearest what they face
            var best = u.things.Where(x => x.kind == kind && x.At(a - off).HasValue && x.At(a - off).Value.grip != HouseGrip.Gone)
                .OrderBy(x => { var h = x.At(a - off).Value; return h.grip == HouseGrip.Ground ? (new Vector2(h.at.x, h.at.z) - p.face).sqrMagnitude : -1f; }).FirstOrDefault();
            return best != null ? things[best] : null;
        }

        static string Json(Stage st) => ToClip(st).ToJsonString(new JsonSerializerOptions { WriteIndented = true, TypeInfoResolver = new System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver() }).Replace("\r\n", "\n") + "\n";
        static string PathOf(string name) => Path.Combine(ClipPrincipleTests.ClipsDir(), name + ".json");

        [Test, Explicit("writes the b86 clips from the builders")]
        public void WriteHouseClips()
        {
            foreach (var st in All()) File.WriteAllText(PathOf(st.Name), Json(st));
        }

        [Test]
        public void ClipsMatchTheBuilders()
        {
            foreach (var st in All())
            {
                Assert.IsTrue(File.Exists(PathOf(st.Name)), $"{st.Name}.json: run WriteHouseClips");
                Assert.AreEqual(Json(st), File.ReadAllText(PathOf(st.Name)).Replace("\r\n", "\n"), $"{st.Name}.json is behind HousePieceScenes: run WriteHouseClips");
            }
        }

        // ---------------------------------------------------------------- the builders (every B86 use, in the clips or not)
        static IEnumerable<(string name, HouseUse u)> EveryUse()
        {
            var spots = HousePieceScenes.MugSpots(HallBench);
            yield return ("a.1+a.2 BenchDrink", HousePieceScenes.BenchDrink(new[] { 2, 3 }, new[] { Hall.At(-0.7f, 0.4f), Hall.At(0.5f, 0.5f) }, HallBench, Hall, 9f, 0f, spots, 4, Hall.At(0.6f, 0.35f)));
            yield return ("a.1 BenchDrink alone", HousePieceScenes.BenchDrink(new[] { 2 }, new[] { Hall.At(-0.7f, 0.4f) }, HallBench, Hall, 6f, 0f));
            yield return ("a.3 SetOutMugs", HousePieceScenes.SetOutMugs(1, HallBench, Hall, 0f));
            yield return ("a.4 ClearMugs", HousePieceScenes.ClearMugs(1, spots, HallBench, Hall, 0f));
            yield return ("a.5 Trestle out", HousePieceScenes.Trestle(1, 5, Hall.At(0.4f, 0.4f), HallBench, Hall, true, 0f));
            yield return ("a.5 Trestle in", HousePieceScenes.Trestle(1, 5, Hall.At(0.4f, 0.4f), HallBench, Hall, false, 0f));
            yield return ("b.1 PorchSweep", HousePieceScenes.PorchSweep(1, Mead, 0f));
            yield return ("b.2 PorchLean", HousePieceScenes.PorchLean(40, Mead.At(-0.7f, 0.5f), 41, Mead.At(-0.75f, 0.3f), MeadBenchL, Mead, -1, 0f));
            yield return ("b.3 PorchShelter", HousePieceScenes.PorchShelter(new[] { 45, 46, 47 }, new[] { Mead.At(-0.7f, 0.45f), Mead.At(0.7f, 0.4f), Mead.At(0.4f, 0.7f) }, Mead, 4f, 0f, new[] { false, false, true }));
            yield return ("b.4 PorchKids", HousePieceScenes.PorchKids(new[] { 42, 43 }, new[] { Mead.At(-0.6f, 0.45f), Mead.At(0.6f, 0.45f) }, 44, Mead.At(0.5f, 0.6f), Mead, 6f, 0f));
            yield return ("c.1-3 BrewDay", HousePieceScenes.BrewDay(10, Hall, HallBush, HousePieceGeo.BushLowA, TapAt, new[] { 11, 12 }, new[] { Hall.At(-0.8f, 0.4f), Hall.At(0.8f, 0.5f) }, new[] { Hall.At(-0.06f, 0.22f), Hall.At(-0.2f, 0.2f) }, 0f));
            yield return ("c.3 BushJump", HousePieceScenes.BushJump(20, Hall.At(-0.5f, 0.45f), 21, Hall.At(0.55f, 0.5f), 22, Hall.At(0.45f, 0.6f), HallBush, HousePieceGeo.BushLowA, Hall, 0f));
            yield return ("c.3 BushJump set C", HousePieceScenes.BushJump(20, Hall.At(-0.5f, 0.45f), 21, Hall.At(0.55f, 0.5f), 22, Hall.At(0.45f, 0.6f), HallBush, HousePieceGeo.BushLowC, Hall, 0f));
            yield return ("d.1 BarrelRollIn", HousePieceScenes.BarrelRollIn(30, Hall.At(0.65f, 0.4f), Extra, Hall, 0f));
            yield return ("d.2 BarrelToDoor", HousePieceScenes.BarrelToDoor(32, Extra, Hall, 0f));
            yield return ("d.4 BarrelPerch", HousePieceScenes.BarrelPerch(31, Hall.At(-0.5f, 0.5f), Extra, StackTop, 0.12f, Hall, 7f, 0f));
            yield return ("d.5 BarrelHide", HousePieceScenes.BarrelHide(33, Hall.At(-0.4f, 0.5f), 34, Hall.At(-0.5f, 0.45f), StackB, Hall.At(-0.35f, 0.35f), Hall, 0f));
            yield return ("e.1 WoodFetch", HousePieceScenes.WoodFetch(50, Hut.At(0.6f, 0.45f), PileEnd, -Out, Hut, 0f));
            yield return ("e.2 WoodStack", HousePieceScenes.WoodStack(50, Hut.At(0.6f, 0.45f), Hut.At(0.45f, 0.3f), PileEnd, -Out, 0f));
            yield return ("e.3 PileSit", HousePieceScenes.PileSit(52, Hut.At(0.6f, 0.45f), PileMid, Out, 53, Hut, 6f, 0f));
            yield return ("e.4 PileClimb", HousePieceScenes.PileClimb(51, Hut.At(0.65f, 0.5f), PileMid, Out, Hut, true, 0f, Hut.Right, PileGap));
            yield return ("e.4 PileClimb at the set C turf house", TurfPileClimb());
            yield return ("f.1 HurdleMend", HousePieceScenes.HurdleMend(60, Hut.At(0.068f, 0.2f), PatchFront, Out, 0f));
            yield return ("f.2 HurdlePanel", HousePieceScenes.HurdlePanel(60, Hut.At(0.1f, 0.4f), HurdleMid, Out, Hut.Right, PileMid, 0f));
            yield return ("f.3 HurdleChat", HousePieceScenes.HurdleChat(61, Hut.At(-0.43f, -0.2f), 62, Hut.At(-1.0f, 0.3f), PatchFront, -Out, 7f, 0f, true));
            yield return ("f.4 HurdleClimb", HousePieceScenes.HurdleClimb(63, Hut.At(-0.15f, 0.6f), 64, Hut.At(-0.8f, 0.5f), Hut.At(-0.46f, -0.034f), Out, true, 3f, 0f, 61, Hut.At(-0.43f, -0.2f)));
            yield return ("f.4 HurdleClimb alone", HousePieceScenes.HurdleClimb(63, Hut.At(-0.15f, 0.6f), Nobody, default, Hut.At(-0.46f, -0.034f), Out, false, 3f, 0f));
            yield return ("g.0+g.2+g.3 GalleryEvening", HousePieceScenes.GalleryEvening(new[] { 70, 71 }, new[] { Inn.At(-0.6f, 0.45f), Inn.At(0.6f, 0.5f) }, 72, Inn.At(-0.8f, 0.35f), Inn, 16f, 0f));
            yield return ("g.1 GalleryAir", HousePieceScenes.GalleryAir(73, Inn.At(0.5f, 0.4f), Inn, 0f));
            yield return ("g.1 ClothsIn", HousePieceScenes.ClothsIn(73, Inn.At(0.5f, 0.4f), Inn, 0f));
            yield return ("g.4 GalleryKids", HousePieceScenes.GalleryKids(new[] { 74, 75 }, new[] { Inn.At(-0.5f, 0.4f), Inn.At(0.5f, 0.45f) }, 76, 1, Inn, 0f));
        }

        [Test]
        public void EveryUse_IsWhole_NamedAndInOrder()
        {
            foreach (var (name, u) in EveryUse())
            {
                var s = u.scene;
                Assert.Greater(s.Count, 0, name);
                Assert.Greater(s.Length, 2f, name);
                for (int m = 0; m < s.Count; m++)
                {
                    var l = s.parts[m];
                    Assert.IsNotEmpty(l, $"{name}: member {s.keys[m]} has no part");
                    Assert.IsTrue(u.starts.ContainsKey(s.keys[m]), $"{name}: member {s.keys[m]} has no start");
                    for (int i = 0; i < l.Count; i++)
                    {
                        Assert.GreaterOrEqual(l[i].to, l[i].from, $"{name}: a part runs backward");
                        if (i > 0) Assert.AreEqual(l[i - 1].to, l[i].from, 1e-3f, $"{name}: member {s.keys[m]} has a gap or an overlap at {l[i].from:0.00}");
                        if (l[i].pose != null) Assert.IsNotNull(HousePieceScenes.NameOf(l[i].pose), $"{name}: an unnamed pose at {l[i].from:0.00} (clips can't name it)");
                    }
                }
                foreach (var th in u.things)
                {
                    Assert.IsNotEmpty(th.path, $"{name}: a {th.kind} with no path");
                    for (int i = 1; i < th.path.Count; i++) Assert.GreaterOrEqual(th.path[i].t, th.path[i - 1].t - 1e-4f, $"{name}: a {th.kind}'s path runs backward");
                    Assert.AreNotEqual(HouseGrip.Gone, th.path[0].grip, $"{name}: a {th.kind} starts gone");
                }
            }
        }

        [Test]
        public void EveryHit_HasSomethingToHit_AndHammersStrikeFromAMalletsLength()
        {
            // the mallet uses (d.3 the spigot, f.1 the stake): kneeling at KneelTapReach off the target, as the fence fix (head first, owner 2026-12-04)
            foreach (var (name, u) in EveryUse())
                for (int m = 0; m < u.scene.Count; m++)
                    foreach (var p in u.scene.parts[m].Where(p => p.prop == PropKind.Hammer && (p.pose == (CampPoseFn)HousePieceScenes.SpigotTapPose || p.pose == (CampPoseFn)HousePieceScenes.StakeTapPose)))
                    {
                        var dp = new DollPose(); bool hit = false;
                        for (float t = 0f; t < p.Len; t += 1f / 30f) { dp = default; p.pose(ref dp, t, p.Len); hit |= dp.hit > 0.5f; }
                        Assert.IsTrue(hit, $"{name}: the tap never strikes");
                    }
        }

        [Test]
        public void BrewDay_IsOneDayWithTheBushTheBarrelAndTheFirstMug()
        {
            var u = HousePieceScenes.BrewDay(10, Hall, HallBush, HousePieceGeo.BushLowA, TapAt, new[] { 11, 12, 13 }, new[] { Hall.At(-0.8f, 0.4f), Hall.At(0.8f, 0.5f), Hall.At(-0.7f, 0.6f) }, new[] { Hall.At(-0.06f, 0.22f), Hall.At(-0.2f, 0.2f), Hall.At(-0.14f, 0.32f) }, 0f);
            Assert.AreEqual(2, u.things.Count(t => t.kind == HouseThingKind.Bush), "the old bush and the fresh one");
            Assert.AreEqual(1, u.things.Count(t => t.kind == HouseThingKind.Barrel));
            Assert.AreEqual(1, u.things.Count(t => t.kind == HouseThingKind.Spigot));
            var mug = u.things.Single(t => t.kind == HouseThingKind.Mug);
            Assert.IsTrue(mug.path.Any(h => h.grip == HouseGrip.HandR && u.scene.keys[h.member] == 11), "the first one in takes the first mug");
            Assert.IsTrue(u.scene.fx.Any(f => HousePieceScenes.FxOf(f) == HouseFx.BushFresh), "the fresh bush pops");
            Assert.AreEqual(2, u.scene.fx.Count(f => HousePieceScenes.FxOf(f) == HouseFx.SpigotIn), "two strikes on the spigot");
        }

        /// <summary>Owner 2026-12-07 (b86-bush-jump: "a little bunched up"): wherever the second kid and the grown-up start (here: side by side, as the
        /// live village crowds them), they watch the first one's touch from their own spots, well apart, clear of the jump and of the side it runs off to.</summary>
        [Test]
        public void BushJump_TheWatchersStandApartWhileTheFirstJumps()
        {
            var start = Hall.At(0.4f, 0.5f);
            var u = HousePieceScenes.BushJump(20, Hall.At(-0.5f, 0.45f), 21, start, 22, start + new Vector2(0.02f, 0f), HallBush, HousePieceGeo.BushLowA, Hall, 0f);
            Vector2 At(int key, float t)
            {
                int m = Enumerable.Range(0, u.scene.Count).First(i => u.scene.keys[i] == key);
                var l = u.scene.parts[m];
                int i0 = l.FindIndex(x => x.from <= t && t <= x.to);
                Assert.Greater(i0, 0, $"{key} has no part at {t:0.00}");
                Assert.Less((l[i0].pos - l[i0 - 1].pos).magnitude, 1e-4f, $"{key} is still walking at {t:0.00}");
                return l[i0].pos;
            }
            float touch = u.scene.a;
            var kid = At(21, touch); var grown = At(22, touch); var under = HallBush + Hall.outward * 0.02f;
            Assert.Greater((kid - grown).magnitude, 0.15f, "the watchers stand apart");
            Assert.Greater((kid - under).magnitude, 0.2f, "the kid watches clear of the jump");
            Assert.Greater((grown - under).magnitude, 0.2f, "the grown-up watches clear of the jump");
            Assert.Greater(Vector2.Dot(kid - under, Hall.Right), 0f, "on the side the first one doesn't run off to");
            Assert.Greater(Vector2.Dot(grown - under, Hall.Right), 0f, "on the side the first one doesn't run off to");
        }

        // ---------------------------------------------------------------- the clips, run
        static Track Run(string name, out Clip c)
        {
            c = Clip.Load(PathOf(name));
            return new Simulator(c).Run();
        }
        static Stage StageOf(string name) => All().First(s => s.Name == name);
        static string PoseAt(DollTrack d, int f) => d.Spec.Segments[d.Frames[f].Segment].PoseName;
        static float BaseY(DollFrame fr) => fr.Body.Point(Vector3.zero).y;

        [Test]
        public void EveryClip_PassesEveryPrinciple()
        {
            foreach (var st in All())
            {
                var t = Run(st.Name, out var c);
                Assert.Greater(t.Count, 30, st.Name);
                Assert.AreEqual(st.Id.Count, t.Dolls.Count, st.Name);
                foreach (var r in Principles.CheckAll(t))
                    if (r.Applies) Assert.IsTrue(r.Pass, $"{st.Name} {r.Id}: {string.Join("; ", r.Findings)}");
            }
        }

        [Test]
        public void EveryClip_NobodyStandsInsideAPieceOrTheWall()
        {
            foreach (var st in All())
            {
                var t = Run(st.Name, out _);
                foreach (var d in t.Dolls)
                    for (int f = 0; f < t.Count; f++)
                    {
                        var fr = d.Frames[f];
                        if (fr.Style == DollStyle.Hidden) continue;
                        float y = BaseY(fr);
                        foreach (var so in st.Solids)
                            if (so.Inside(fr.Pos, 0.004f) && y < so.top * 0.5f)
                                Assert.Fail($"{st.Name}: {d.Spec.Id} stands inside the {so.Id} at {t.Times[f]:0.00}s (base {y:0.000} u up, its top {so.top:0.000})");
                        foreach (var (wf, half, door) in st.Walls)
                        {
                            var rel = fr.Pos - wf.mid;
                            float o = Vector2.Dot(rel, wf.outward), x = Vector2.Dot(rel, wf.Right);
                            if (o < -0.012f && Mathf.Abs(x) < half - 0.01f && y < 0.15f && !(Mathf.Abs(x - wf.doorX) < door && o > -HousePieceGeo.Inside - 0.01f))
                                Assert.Fail($"{st.Name}: {d.Spec.Id} is inside the house wall at {t.Times[f]:0.00}s ({-o:0.000} u behind its front)");
                        }
                    }
            }
        }

        /// <summary>Everyone seated by a B86 pose sits on the seat: their body's base at the seat's top, over it.</summary>
        [TestCase("b86-tavern-evening", "HouseBenchSip", HousePieceGeo.BenchTop)]
        [TestCase("b86-tavern-evening", "HouseKidSwing", HousePieceGeo.BenchTop)]
        [TestCase("b86-porch", "HouseStepSit", HousePieceGeo.StepTop)]
        [TestCase("b86-barrels", "HouseBarrelSip", HousePieceGeo.BarrelH)]
        [TestCase("b86-hurdle", "HouseHurdleSit", HousePieceGeo.HurdleTop)]
        public void Clip_SittersSitOnTheSeat(string clip, string posePrefix, float top)
        {
            var t = Run(clip, out _);
            int seen = 0;
            foreach (var d in t.Dolls)
                for (int f = 0; f < t.Count; f++)
                {
                    var pose = PoseAt(d, f);
                    if (pose == null || !pose.StartsWith(posePrefix) || d.Frames[f].Style == DollStyle.Hidden) continue;
                    var seg = d.Spec.Segments[d.Frames[f].Segment];
                    if (t.Times[f] - seg.T0 < 0.35f) continue; // settled
                    seen++;
                    float y = BaseY(d.Frames[f]);
                    Assert.AreEqual(top, y, 0.03f, $"{clip}: {d.Spec.Id} ({pose}) sits {y:0.000} u up at {t.Times[f]:0.00}s, the seat is {top:0.000}");
                }
            Assert.Greater(seen, 30, $"{clip}: nobody sat with {posePrefix}");
        }

        /// <summary>Leaning on the hurdle or the gallery rail: a hand on its top.</summary>
        [TestCase("b86-hurdle", "HouseHurdleLean", HousePieceGeo.HurdleTop)]
        [TestCase("b86-gallery", "HouseGalleryLean", HousePieceGeo.GalleryFloor + HousePieceGeo.RailUp)]
        public void Clip_LeanersHaveAHandOnTheTop(string clip, string posePrefix, float top)
        {
            var t = Run(clip, out _);
            int seen = 0;
            foreach (var d in t.Dolls)
                for (int f = 0; f < t.Count; f++)
                {
                    var pose = PoseAt(d, f);
                    if (pose == null || !pose.StartsWith(posePrefix) || d.Frames[f].Style == DollStyle.Hidden) continue;
                    if (t.Times[f] - d.Spec.Segments[d.Frames[f].Segment].T0 < 0.5f) continue;
                    seen++;
                    var fr = d.Frames[f];
                    float best = Mathf.Min(Mathf.Abs(fr.HandL.y - top), Mathf.Abs(fr.HandR.y - top));
                    Assert.Less(best, 0.035f, $"{clip}: {d.Spec.Id} ({pose}) at {t.Times[f]:0.00}s has no hand on the top ({top:0.000}; hands at {fr.HandL.y:0.000} / {fr.HandR.y:0.000})");
                }
            Assert.Greater(seen, 30, $"{clip}: nobody leaned with {posePrefix}");
        }

        /// <summary>Every sip brings the mug to the head (a mug in hand nears the head again and again).</summary>
        [TestCase("b86-tavern-evening", "drinkerA", 3)]
        [TestCase("b86-tavern-evening", "drinkerB", 3)]
        [TestCase("b86-barrels", "drinker", 2)]
        [TestCase("b86-gallery", "leanerA", 2)]
        [TestCase("b86-gallery", "leanerB", 2)]
        public void Clip_SipsBringTheMugToTheHead(string clip, string who, int atLeast)
        {
            var t = Run(clip, out _);
            var d = t.Doll(who);
            var mugs = t.Objects.Where(o => o.Spec.Kind == "mug").ToList();
            int sips = 0; bool near = false;
            for (int f = 0; f < t.Count; f++)
            {
                if (d.Frames[f].Style == DollStyle.Hidden) { near = false; continue; }
                var head = d.Frames[f].Head;
                bool now = mugs.Any(m => m.Frames[f].Visible && m.Frames[f].Act == "held" && (m.Frames[f].Pos - d.Frames[f].HandR).magnitude < 0.02f && (m.Frames[f].Pos - head).magnitude < Bench.HeadR * d.Scale + 0.025f);
                if (now && !near) sips++;
                near = now;
            }
            Assert.GreaterOrEqual(sips, atLeast, $"{clip}: {who} brings a mug to the head {sips} times");
        }

        [Test]
        public void ClipTavern_TheClinkMeetsAndTheKidsSipIsPassedHandToHand()
        {
            var t = Run("b86-tavern-evening", out _);
            var a = t.Doll("drinkerA"); var b = t.Doll("drinkerB");
            var clink = t.Hits.Where(h => h.Doll == "drinkerA").ToList();
            Assert.IsNotEmpty(clink, "the clink");
            float best = float.MaxValue;
            for (int f = clink[0].F0; f <= clink[0].F1; f++) best = Mathf.Min(best, (a.Frames[f].HandR - b.Frames[f].HandR).magnitude);
            Assert.Less(best, 0.06f, "the two mugs meet at the clink");
            // the parent's mug goes to the kid's hands and back: while it is with the kid it is between the kid's hands
            var kid = t.Doll("kid");
            int withKid = 0;
            foreach (var m in t.Objects.Where(o => o.Spec.Kind == "mug"))
                for (int f = 0; f < t.Count; f++)
                    if (m.Frames[f].Visible && m.Frames[f].Act == "held" && (m.Frames[f].Pos - (kid.Frames[f].HandL + kid.Frames[f].HandR) * 0.5f).magnitude < 0.01f) withKid++;
            Assert.Greater(withKid, 15, "the kid holds the mug a moment");
        }

        [Test]
        public void ClipBrewDay_TheFirstMugIsHandedOver_AndTheMalletHeadLandsOnTheSpigot()
        {
            var t = Run("b86-brew-day", out var c);
            var keeper = t.Doll("innkeeper"); var first = t.Doll("passerA");
            var mug = t.Objects.Single(o => o.Spec.Kind == "mug");
            var takeAt = mug.Spec.Carry.Last(s => s.At == "passerA.hand");
            int f = t.FrameAt(takeAt.T);
            Assert.Less((keeper.Frames[f].HandR - first.Frames[f].HandR).magnitude, 0.08f, "the giver's and the taker's hands meet at the hand-off");
            var hd = Principles.CheckHeadFirst(t);
            Assert.IsTrue(hd.Pass, string.Join("; ", hd.Findings));
            Assert.AreEqual(2, t.Hits.Count(h => h.Target != null && h.Target.StartsWith("spigot")), "two strikes on the spigot");
        }

        [Test]
        public void ClipBushJump_TheFirstJumpMissesTheSecondTouches()
        {
            var t = Run("b86-bush-jump", out _);
            var kid = t.Doll("kidA");
            var bush = t.Objects.First(o => o.Spec.Kind == "bushball");
            float Reach(string pose)
            {
                float best = float.MaxValue;
                for (int f = 0; f < t.Count; f++)
                    if (PoseAt(kid, f) == pose) best = Mathf.Min(best, Mathf.Max(0f, Mathf.Min((kid.Frames[f].HandR - bush.Frames[f].Pos).magnitude, (kid.Frames[f].HandL - bush.Frames[f].Pos).magnitude) - bush.Spec.Radius));
                return best;
            }
            float miss = Reach("HouseJumpMiss"), touch = Reach("HouseJumpTouch");
            Assert.Greater(miss, 0.008f, $"the first jump misses by a hair ({miss:0.000} u)");
            Assert.Less(miss, 0.06f, $"... a hair, not a mile ({miss:0.000} u)");
            Assert.Less(touch, 0.02f, $"the second touches the bush ({touch:0.000} u; the hand's own size)");
        }

        /// <summary>Owner 2026-12-07 (b86-barrels: "the rolled barrel sits 90 degrees turned, behind the one who is pushing it"): while a barrel is
        /// rolled it lies AHEAD of the pusher (HousePieceGeo.RollAhead along their facing, the doll's local −z), on its side with its axis ACROSS the
        /// way they go, and it turns as it goes (its roll grows with the ground covered). The game's barrel (CampLife.HousePieces) uses the same
        /// HousePieceGeo helpers: lying, its axis is level and across the facing, its middle a radius up, and rolling forward turns its top forward.</summary>
        [Test]
        public void ClipBarrels_TheRolledBarrelLiesAheadOfThePusher_AxisAcross_AndTurns()
        {
            var t = Run("b86-barrels", out _);
            int seen = 0;
            foreach (var o in t.Objects.Where(x => x.Spec.Kind == "barrel" && x.Spec.Carry != null && x.Spec.Carry.Count > 0))
            {
                float rollFrom = 0f, walked = 0f, total = 0f; Vector3? last = null;
                for (int f = 0; f < t.Count; f++)
                {
                    var c = o.Spec.Carry; float tt = t.Times[f];
                    int i = -1; for (int k = 0; k < c.Count; k++) if (c[k].T <= tt + 1e-4f) i = k;
                    if (i < 0 || c[i].At == null || !c[i].At.EndsWith(".front") || tt < c[i].T + c[i].Move + 0.05f || !o.Frames[f].Visible) { last = null; continue; }
                    var d = t.Doll(c[i].At.Substring(0, c[i].At.IndexOf('.'))).Frames[f];
                    if (d.Style == DollStyle.Hidden) continue;
                    float yr = d.BodyYaw * Mathf.Deg2Rad; var fw = new Vector2(-Mathf.Sin(yr), -Mathf.Cos(yr)); var right = new Vector2(-fw.y, fw.x);
                    var rel = new Vector2(o.Frames[f].Pos.x, o.Frames[f].Pos.z) - d.Pos;
                    Assert.AreEqual(HousePieceGeo.RollAhead, Vector2.Dot(rel, fw), 0.01f, $"{o.Spec.Id} at {tt:0.00}s isn't ahead of {c[i].At} ({Vector2.Dot(rel, fw):0.000} u along their facing)");
                    Assert.Less(Mathf.Abs(Vector2.Dot(rel, right)), 0.01f, $"{o.Spec.Id} at {tt:0.00}s is off to the side");
                    float oy = o.Frames[f].Yaw * Mathf.Deg2Rad; var axis = new Vector2(Mathf.Cos(oy), -Mathf.Sin(oy)); // render.py: the axis is the object's right
                    Assert.Less(Mathf.Abs(Vector2.Dot(axis, fw)), 0.05f, $"{o.Spec.Id} at {tt:0.00}s lies along the way they go, not across it");
                    Assert.Greater(o.Frames[f].State["tilt"], 85f, $"{o.Spec.Id} at {tt:0.00}s isn't on its side");
                    if (!last.HasValue) { rollFrom = o.Frames[f].State["roll"]; walked = 0f; } // a new stretch of rolling
                    else { float step = Vector3.Dot(o.Frames[f].Pos - last.Value, new Vector3(fw.x, 0f, fw.y)); walked += step; total += step; }
                    last = o.Frames[f].Pos; seen++;
                    Assert.AreEqual(walked, o.Frames[f].State["roll"] - rollFrom, 0.02f, $"{o.Spec.Id} at {tt:0.00}s: it turns as far as it rolls");
                }
                Assert.Greater(total, 0.2f, $"{o.Spec.Id} is rolled a good way ({total:0.00} u)");
            }
            Assert.Greater(seen, 60, "nobody rolls a barrel");

            var face = new Vector3(0.6f, 0f, -0.8f);
            var lying = HousePieceGeo.BarrelRot(face, 90f, 0f);
            var ax3 = lying * Vector3.up;
            Assert.Less(Mathf.Abs(ax3.y), 1e-3f, "the game's lying barrel: its axis is level");
            Assert.Less(Mathf.Abs(Vector3.Dot(ax3, face)), 1e-3f, "the game's lying barrel: its axis is across the facing");
            Assert.AreEqual(HousePieceGeo.BarrelR, HousePieceGeo.BarrelMid(Vector3.zero, 90f).y, 1e-4f, "the game's lying barrel rests on the ground");
            var mid = HousePieceGeo.BarrelMid(Vector3.zero, 90f);
            Assert.Less((HousePieceGeo.BarrelFoot(mid, lying) + ax3 * HousePieceGeo.BarrelH * 0.5f - mid).magnitude, 1e-4f, "the foot is half a barrel from the middle");
            var top = Quaternion.Inverse(lying) * Vector3.up; // the stave on top now
            Assert.Greater(Vector3.Dot(HousePieceGeo.BarrelRot(face, 90f, 0.01f) * top, face), 0.1f, "rolled forward, the top goes forward");
            Assert.Greater(Vector3.Dot(HousePieceGeo.RolledAt(Vector3.zero, face), face), 0.07f, "the game rolls it ahead of the pusher");
        }

        /// <summary>Owner 2026-12-07 (b86-porch, b86-bush-jump: "a little bunched up"): two people standing or sitting about the piece never crowd
        /// into each other: their bodies' middles stay at least <paramref name="share"/> of their two body radii apart (Bench.BodyR × scale: a
        /// grown-up's peg is 0.11 u across). Only who is settled counts (both still for 0.3 s): a hand-off, a lift or a squeeze past is a touch, not
        /// a crowd; and the grown-up lifting the kid (b86-bush-jump) is exempt while the lift lasts.</summary>
        [TestCase("b86-porch", 0.85f)]
        [TestCase("b86-bush-jump", 0.85f)]
        public void Clip_TheGroupIsNotBunchedUp(string clip, float share)
        {
            var t = Run(clip, out _);
            var fails = new List<string>();
            int pairs = 0;
            bool Still(DollTrack d, int f) { int f0 = Mathf.Max(0, f - 9); for (int k = f0; k <= f; k++) if (d.Frames[k].Style == DollStyle.Hidden || (d.Frames[k].Pos - d.Frames[f].Pos).magnitude > 0.004f) return false; return true; }
            // the lift, the moment before it (the grown-up steps up behind the kid) and the laugh together after it: hands on the kid
            bool Lifting(DollTrack d, int f) { for (int k = Mathf.Max(0, f - 30); k < Mathf.Min(t.Count, f + 24); k++) { var p = PoseAt(d, k); if (p != null && p.StartsWith("HouseLift")) return true; } return false; }
            for (int i = 0; i < t.Dolls.Count; i++)
                for (int j = i + 1; j < t.Dolls.Count; j++)
                {
                    var a = t.Dolls[i]; var b = t.Dolls[j];
                    float need = share * Bench.BodyR * (a.Scale + b.Scale), worst = float.MaxValue; float at = 0f; bool any = false;
                    for (int f = 0; f < t.Count; f++)
                    {
                        if (!Still(a, f) || !Still(b, f) || Lifting(a, f) || Lifting(b, f)) continue;
                        any = true;
                        float dd = (a.Frames[f].Pos - b.Frames[f].Pos).magnitude;
                        if (dd < worst) { worst = dd; at = t.Times[f]; }
                    }
                    if (!any) continue;
                    pairs++;
                    if (worst < need) fails.Add($"{a.Spec.Id}+{b.Spec.Id} {worst:0.000} u apart at {at:0.00}s (need {need:0.000})");
                }
            Assert.Greater(pairs, 0, $"{clip}: nobody stands together");
            Assert.IsEmpty(fails, $"{clip}: bunched up: " + string.Join("; ", fails));
        }

        [Test]
        public void ClipHurdle_TheMalletHeadLandsOnTheStake()
        {
            var t = Run("b86-hurdle", out _);
            Assert.AreEqual(3, t.Hits.Count(h => h.Target == "stakeMid" && t.Doll(h.Doll).Frames[h.F0].Prop == PropKind.Hammer), "three strikes");
            var hd = Principles.CheckHeadFirst(t);
            Assert.IsTrue(hd.Pass, string.Join("; ", hd.Findings));
        }

        /// <summary>Owner 2026-12-04 (the pile "flying in the air"): every frame the woodpile stands on the ground plane at #894's spot beside the
        /// hut's right wall, clear of it, and its logs lie on the pile until a hand takes them.</summary>
        [Test]
        public void ClipWoodpile_ThePileSitsOnTheGroundBesideTheHut()
        {
            var t = Run("b86-woodpile", out _);
            var pile = t.Object("pile");
            Assert.IsNotNull(pile, "no pile");
            for (int f = 0; f < t.Count; f++)
            {
                var o = pile.Frames[f];
                Assert.IsTrue(o.Visible, $"the pile is gone at frame {f}");
                Assert.AreEqual(HousePieceGeo.PileTop, o.Pos.y, 1e-4f, $"frame {f}: the pile's top is off its height (its base is off the ground)");
                Assert.AreEqual(0f, (new Vector2(o.Pos.x, o.Pos.z) - PileMid).magnitude, 1e-3f, $"frame {f}: the pile moved");
            }
            float inner = Vector2.Dot(PileMid - Hut.mid, Hut.Right) - PileHalfAcross;
            Assert.AreEqual(HutHalf, inner, 0.006f, "the pile stands against the hut's right wall (a home lot's two-log pile, #919)");
            Assert.Less(HousePieceGeo.PileTop, 0.166f * 0.5f, "the pile reaches up to the eave");
            foreach (var log in t.Objects.Where(o => o.Spec.Kind == "log"))
                for (int f = 0; f < t.Count; f++)
                    if (log.Frames[f].Visible) Assert.GreaterOrEqual(log.Frames[f].Pos.y, 0f, $"{log.Spec.Id} under the ground at frame {f}");
        }

        /// <summary>A house's walls and roof for the clearance checks (box units): the front wall, the walls' half width and depth, the eave's
        /// overhang at the front and back and at the sides, the eave's underside at its edge, the roof's thickness, its slope going in, the walls' top.</summary>
        readonly struct Roof
        {
            public readonly HouseFront f; public readonly float half, deep, over, overSide, under, thick, slope, wallTop;
            public Roof(HouseFront f, float half, float deep, float over, float overSide, float under, float thick, float slope, float wallTop)
            { this.f = f; this.half = half; this.deep = deep; this.over = over; this.overSide = overSide; this.under = under; this.thick = thick; this.slope = slope; this.wallTop = wallTop; }
            /// <summary>Null when a ball at <paramref name="p"/> (radius <paramref name="r"/>) is out of the walls and keeps <paramref name="margin"/>
            /// of clear space from the roof (under the eave that is at least <paramref name="margin"/> below its underside); else why not.</summary>
            public string Check(Vector3 p, float r, float margin)
            {
                var g = new Vector2(p.x, p.z) - f.mid;
                float ax = Mathf.Abs(Vector2.Dot(g, f.Right)), o = Vector2.Dot(g, f.outward);
                float wallOut = Mathf.Max(ax - half, Mathf.Max(o, -deep - o)); // out past the nearest wall (−: inside)
                if (wallOut < r && p.y - r < wallTop) return $"in the wall ({r - wallOut:0.000} u into it, {p.y:0.000} u up)";
                float q = -Mathf.Max(ax - half - overSide, Mathf.Max(o - over, -deep - over - o)); // in from the eave's edge (+: under the roof)
                float clear = RoofClear(q, p.y) - r;
                if (clear < margin) return $"{clear:0.000} u clear of the roof ({q:0.000} u in from the eave's edge, {p.y:0.000} u up; the underside there {under + Mathf.Max(q, 0f) * slope:0.000})";
                return null;
            }
            /// <summary>The clear space a ball keeps from the roof (for the log).</summary>
            public float Clear(Vector3 p, float r)
            {
                var g = new Vector2(p.x, p.z) - f.mid;
                float ax = Mathf.Abs(Vector2.Dot(g, f.Right)), o = Vector2.Dot(g, f.outward);
                return RoofClear(-Mathf.Max(ax - half - overSide, Mathf.Max(o - over, -deep - over - o)), p.y) - r;
            }
            /// <summary>The distance from (in from the eave's edge, up) to the roof's cross-section (0 inside it).</summary>
            float RoofClear(float q, float y)
            {
                float lo = under + Mathf.Max(q, 0f) * slope;
                if (q >= 0f && y >= lo && y <= lo + thick) return 0f;
                var pt = new Vector2(q, y); var up = new Vector2(1f, slope).normalized;
                float Seg(Vector2 a, Vector2 dir, float len) { var v = pt - a; float k = Mathf.Clamp(Vector2.Dot(v, dir), 0f, len); return (v - dir * k).magnitude; }
                return Mathf.Min(Seg(new Vector2(0f, under), Vector2.up, thick), Mathf.Min(Seg(new Vector2(0f, under), up, 10f), Seg(new Vector2(0f, under + thick), up, 10f)));
            }
        }

        // set C turf house (SetCHouse.Turf at k 0.85): its outer turf course 0.648 × 0.348 (its front: the wall here), the door at x −0.12; the
        // woodpile in front, right of the door (x 0.15), three logs wide along the wall, its middle 0.036 out from the turf; the gable roof's eave
        // 0.026 past the turf, 0.076 up underneath, 0.055 thick, rising 0.293 over 0.2 going in (all × 0.85)
        static readonly HouseFront Turf = new HouseFront(Vector2.zero, Out, -0.12f * 0.85f);
        static Vector2 TurfPile => Turf.At(0.15f * 0.85f, 0.036f * 0.85f);
        static readonly Roof TurfRoof = new Roof(Turf, 0.324f * 0.85f, 0.348f * 0.85f, 0.026f * 0.85f, 0f, 0.076f * 0.85f, 0.055f * 0.85f, 0.2933f / 0.2f, 0.3f);
        static HouseUse TurfPileClimb() => HousePieceScenes.PileClimb(51, Turf.At(0.65f, 0.5f), TurfPile, Out, Turf, true, 0f, Out, 0.036f * 0.85f);
        static Track RunStage(Stage st) => new Simulator(Clip.Parse(Json(st), st.Name)).Run();
        static Stage TurfWoodpile()
        {
            var st = new Stage { Name = "b86-woodpile-turf", Focus = TurfPile, Notes = "B86 e.4 at the set C turf house (test only)" };
            st.Objects.Add(Obj("pile", "pile", TurfPile, HousePieceGeo.PileTop, 0.05f, YawOf(Out), new Vector2(0.1f, 0.087f), new JsonObject { ["logs"] = 3 }));
            st.Who(51, "kid", true);
            st.Add(TurfPileClimb());
            return st;
        }

        /// <summary>Owner 2026-12-07 round 3 (b86-woodpile: a kid on the pile's top overlapped the hut's eave three times; the pile can't move, the
        /// huts fill their lots): every point of the kid (the body up its height with its radius, the shoulders, the head with its own, both hands;
        /// a kid wears no hat) keeps <see cref="ThatchMargin"/> of clear space from the roof, so under the eave it stays at least that far below
        /// the underside, and stays out of the walls, for the whole use, with the pile where the game puts it: against set A's wattle hut (the
        /// clip) and in front of set C's turf house, under its low turf eave.</summary>
        [TestCase("A")]
        [TestCase("C")]
        public void ClipWoodpile_TheKidKeepsClearOfTheEaveAndTheWall(string set)
        {
            var t = set == "A" ? Run("b86-woodpile", out _) : RunStage(TurfWoodpile());
            var roof = set == "A" ? HutRoof : TurfRoof;
            var kid = t.Doll("kid");
            int seen = 0; float least = 9f; string leastAt = "";
            var fails = new Dictionary<string, string>(); // the first per pose
            for (int f = 0; f < t.Count; f++)
            {
                var fr = kid.Frames[f];
                if (fr.Style == DollStyle.Hidden) continue;
                seen++;
                float sc = kid.Scale;
                var pts = new List<(string what, Vector3 p, float r)>
                {
                    // the body frame is the doll's own size: its local points scale with the doll
                    ("body's foot", fr.Body.Point(new Vector3(0f, 0.01f, 0f) * sc), Bench.BodyR * sc * 0.8f),
                    ("body's middle", fr.Body.Point(new Vector3(0f, Bench.BodyH * 0.5f, 0f) * sc), Bench.BodyR * sc * 0.7f),
                    ("left shoulder", fr.Body.Point(new Vector3(-Bench.ShoulderX, Bench.BodyH, 0f) * sc), 0.012f * sc),
                    ("right shoulder", fr.Body.Point(new Vector3(Bench.ShoulderX, Bench.BodyH, 0f) * sc), 0.012f * sc),
                    ("head", fr.Head, Bench.HeadR * sc),
                    ("left hand", fr.HandL, 0.006f), ("right hand", fr.HandR, 0.006f),
                };
                string pose = PoseAt(kid, f) ?? fr.Style.ToString();
                foreach (var (what, p, r) in pts)
                {
                    if (!fails.ContainsKey(pose) && roof.Check(p, r, ThatchMargin) is string why) fails[pose] = $"the kid's {what} is {why} at {t.Times[f]:0.00}s ({pose})";
                    float c = roof.Clear(p, r);
                    if (c < least) { least = c; leastAt = $"{what} at {t.Times[f]:0.00}s ({pose})"; }
                }
            }
            TestContext.WriteLine($"set {set}: the kid keeps at least {least:0.0000} u from the roof ({leastAt})");
            Assert.Greater(seen, 100, "the kid is never seen");
            Assert.IsEmpty(fails, $"set {set}: " + string.Join("; ", fails.Values));
        }

        /// <summary>Owner 2026-12-07 round 3: the kid sits on the low outer log (never up on the pile's top), facing away from the wall, and swings
        /// its legs: alternating (roll both ways, back and forth at 1.5 Hz) and small.</summary>
        [Test]
        public void ClipWoodpile_TheKidSitsOnTheLowLogsSwingingItsLegs()
        {
            var t = Run("b86-woodpile", out _);
            var kid = t.Doll("kid");
            var rolls = new List<float>(); float facing = 0f;
            for (int f = 0; f < t.Count; f++)
            {
                var fr = kid.Frames[f];
                if (fr.Style == DollStyle.Hidden) continue;
                var pose = PoseAt(kid, f);
                if (pose != null && pose.StartsWith("HousePile"))
                    Assert.Less(BaseY(fr), HousePieceGeo.PileTop - 0.015f, $"the kid is up on the pile's top at {t.Times[f]:0.00}s ({pose})");
                if (pose != "HousePileSwing" || t.Times[f] - kid.Spec.Segments[fr.Segment].T0 < 0.35f) continue;
                Assert.AreEqual(HousePieceGeo.PileLow, BaseY(fr), 0.012f, $"the kid sits {BaseY(fr):0.000} u up at {t.Times[f]:0.00}s, the low logs are {HousePieceGeo.PileLow:0.000}");
                float off = Vector2.Dot(fr.Pos - PileMid, Hut.Right);
                Assert.AreEqual(HousePieceGeo.PileSitOut, off, 0.005f, "on the outer low log");
                float yaw = fr.BodyYaw * Mathf.Deg2Rad;
                facing += Vector2.Dot(new Vector2(-Mathf.Sin(yaw), -Mathf.Cos(yaw)), Hut.Right);
                rolls.Add(fr.Pose.roll);
            }
            Assert.Greater(rolls.Count, 60, "the kid never sits on the low logs");
            Assert.Greater(facing / rolls.Count, 0.95f, "facing away from the wall");
            Assert.Greater(rolls.Max(), 3f, "the legs swing one way"); Assert.Less(rolls.Min(), -3f, "and the other");
            Assert.Less(rolls.Max(Mathf.Abs), 8f, "a small swing");
            int flips = 0;
            for (int i = 1; i < rolls.Count; i++) if (Mathf.Sign(rolls[i]) != Mathf.Sign(rolls[i - 1])) flips++;
            Assert.GreaterOrEqual(flips, 8, "back and forth, again and again");
        }

        /// <summary>The clear space the pile kid keeps from the hut's eave and thatch (round 2; round 3: on the low logs).</summary>
        const float ThatchMargin = 0.03f;

        /// <summary>Owner 2026-12-07 round 2 (b86-porch: "the guy in the middle's head is clipped": the third in stood under the porch roof, its
        /// underside lower than a grown-up's head): nobody sheltering from the rain has their head (and a grown-up's straw hat: its brim
        /// <see cref="HousePieceGeo.HatBrim"/> round, its crown <see cref="HousePieceGeo.HatTop"/> over the head's middle) or shoulders in the porch
        /// roof's slab at any frame (<see cref="HousePieceGeo.PorchHalf"/> either side of the door, out to <see cref="HousePieceGeo.PorchEdgeOut"/>,
        /// its underside <see cref="HousePieceGeo.PorchUnder"/>, as SetCHouse.MeadHall draws it at k 0.85). Only a kid fits under it (the clip's
        /// third is one); as a builder check, with three grown-ups the third stands past the roof's edge.</summary>
        [Test]
        public void ClipPorch_NoShelteringHeadOrBodyEntersThePorchRoof()
        {
            // a vertical cylinder (radius R, y0..y1) at p against the roof's slab, in the door's frame; null: clear
            string Hits(Vector2 at, float R, float y0, float y1)
            {
                var g = at - Mead.mid;
                float x = Mathf.Abs(Vector2.Dot(g, Mead.Right) - Mead.doorX), o = Vector2.Dot(g, Mead.outward);
                if (x - R >= HousePieceGeo.PorchHalf || o - R >= HousePieceGeo.PorchEdgeOut || o + R <= -0.01f) return null;
                float under = HousePieceGeo.PorchUnder(Mathf.Min(o + R, HousePieceGeo.PorchEdgeOut)), top = HousePieceGeo.PorchUnder(Mathf.Max(o - R, 0f)) + HousePieceGeo.PorchRoofT;
                if (y1 <= under || y0 >= top) return null;
                return $"{x:0.000} u from the door, {o:0.000} u out, {y0:0.000}..{y1:0.000} u up, the roof's underside {under:0.000} there";
            }
            var t = Run("b86-porch", out _);
            int seen = 0, kidUnder = 0;
            var fails = new Dictionary<string, string>(); // the first per member
            foreach (var id in new[] { "shelterA", "shelterB", "shelterC" })
            {
                var d = t.Doll(id);
                bool grown = d.Scale > 0.9f;
                for (int f = 0; f < t.Count; f++)
                {
                    var fr = d.Frames[f];
                    if (fr.Style == DollStyle.Hidden) continue;
                    seen++;
                    float sc = d.Scale, hr = Bench.HeadR * sc;
                    var parts = new List<(string what, Vector3 p, float R, float y0, float y1)>
                    {
                        ("head", fr.Head, hr, fr.Head.y - hr, fr.Head.y + hr),
                        ("left shoulder", fr.Body.Point(new Vector3(-Bench.ShoulderX, Bench.BodyH, 0f) * sc), 0.012f * sc, 0f, 0f),
                        ("right shoulder", fr.Body.Point(new Vector3(Bench.ShoulderX, Bench.BodyH, 0f) * sc), 0.012f * sc, 0f, 0f),
                    };
                    if (grown) parts.Add(("straw hat", fr.Head, HousePieceGeo.HatBrim * sc, fr.Head.y, fr.Head.y + HousePieceGeo.HatTop * sc));
                    foreach (var (what, p, R, y0, y1) in parts)
                    {
                        float lo = y0, hi = y1;
                        if (what.EndsWith("shoulder")) { lo = p.y - R; hi = p.y + R; }
                        if (!fails.ContainsKey(id) && Hits(new Vector2(p.x, p.z), R, lo, hi) is string why)
                            fails[id] = $"{id}'s {what} is in the porch roof at {t.Times[f]:0.00}s ({PoseAt(d, f) ?? fr.Style.ToString()}): {why}";
                    }
                    if (!grown && Vector2.Dot(fr.Pos - Mead.mid, Mead.outward) < HousePieceGeo.PorchEdgeOut && Mathf.Abs(Vector2.Dot(fr.Pos - Mead.mid, Mead.Right)) < HousePieceGeo.PorchHalf) kidUnder++;
                }
            }
            Assert.Greater(seen, 300, "nobody shelters");
            Assert.IsEmpty(fails, "b86-porch: " + string.Join("; ", fails.Values));
            Assert.Greater(kidUnder, 60, "the kid squeezes in under the porch roof");
            // the builder: three grown-ups: the third stands past the roof's edge, the sides clear of its ends, the whole time they wait
            var u = HousePieceScenes.PorchShelter(new[] { 45, 46, 47 }, new[] { Mead.At(-0.7f, 0.45f), Mead.At(0.7f, 0.4f), Mead.At(0.4f, 0.7f) }, Mead, 4f, 0f);
            int waits = 0;
            for (int m = 0; m < u.scene.Count; m++)
                foreach (var part in u.scene.parts[m])
                {
                    if (part.pose != (CampPoseFn)HousePieceScenes.ShelterPose && part.pose != (CampPoseFn)HousePieceScenes.BudgePose && part.pose != (CampPoseFn)HousePieceScenes.HandOutPose) continue;
                    waits++;
                    var g = part.pos - Mead.mid;
                    float x = Mathf.Abs(Vector2.Dot(g, Mead.Right) - Mead.doorX), o = Vector2.Dot(g, Mead.outward);
                    Assert.IsTrue(x >= HousePieceGeo.PorchHalf + HousePieceGeo.HatBrim || o >= HousePieceGeo.PorchEdgeOut + HousePieceGeo.HatBrim,
                        $"three grown-ups: member {u.scene.keys[m]} waits under the porch roof ({x:0.000} u from the door, {o:0.000} u out)");
                }
            Assert.GreaterOrEqual(waits, 3, "three grown-ups: nobody waits");
        }

        [Test]
        public void ClipGallery_TheyComeOutOfTheGalleryDoorUpThere()
        {
            var t = Run("b86-gallery", out _);
            foreach (var id in new[] { "leanerA", "leanerB", "friend" })
            {
                var d = t.Doll(id);
                bool up = false, wasHidden = false, cameOutUp = false;
                for (int f = 0; f < t.Count; f++)
                {
                    bool hid = d.Frames[f].Style == DollStyle.Hidden;
                    float y = BaseY(d.Frames[f]);
                    if (!hid && y > HousePieceGeo.GalleryFloor - 0.02f) { up = true; if (wasHidden) cameOutUp = true; }
                    if (!hid) wasHidden = false; else wasHidden = true;
                }
                Assert.IsTrue(up, $"{id} is never up on the gallery");
                Assert.IsTrue(cameOutUp, $"{id} isn't seen coming out up there (from the gallery door)");
            }
        }
    }
}
