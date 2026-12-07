using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>
    /// #924 mill looks (decisions.md 2026-12-07, research 37): the village's post mill, the town's smock mill and the watermill, in set A and C
    /// colours (View/PiecesMills.cs). They stay inside their lots (the sails in the air excepted), their windows are dark by day and lit at
    /// night (#896), the sails drawn in sit exactly where WindView hangs and turns its own mesh, the smock's stage stays under the sails' tips,
    /// and the kids' shadow race (B57.h) runs clear of everything the mill stands on the ground. Offline twin: <c>Tools/HouseBench</c> <c>mills</c>.
    /// </summary>
    public class MillLookTests
    {
        const float Margin = 0.004f;
        static readonly HouseSet[] Sets = { HouseSet.A, HouseSet.C };

        static IEnumerable<(float w, float d)> Corners(LotKind k)
        {
            var s = Encyclopedia.Of(k);
            foreach (float w in new[] { s.wMin, s.wMax })
                foreach (float d in new[] { s.dMin, s.dMax })
                    yield return (w, d);
        }

        static float Past(MeshBuilder mb, float w, float d, out Vector3 at)
        {
            float worst = -1f; at = default;
            foreach (var v in mb.verts)
            {
                if (v.y < 0.001f) continue; // a footing or a paddle under the ground
                float p = Mathf.Max(Mathf.Max(-w / 2f - v.x, v.x - w / 2f), Mathf.Max(-d / 2f - v.z, v.z - d / 2f));
                if (p > worst) { worst = p; at = v; }
            }
            return worst;
        }

        static MeshBuilder Mill(bool town, HouseSet set, bool sails, int seed = 11)
        {
            var mb = new MeshBuilder();
            Pieces.DrawMill(mb, town, set, seed, sails);
            return mb;
        }

        [Test]
        public void EveryMillStaysInsideItsLot()
        {
            var fails = new List<string>();
            foreach (var set in Sets)
                foreach (bool town in new[] { false, true })
                {
                    foreach (var (w, d) in Corners(LotKind.Windmill))
                    {
                        float p = Past(Mill(town, set, false), w, d, out var at);
                        if (p > Margin) fails.Add($"{(town ? "smock" : "post")} mill {set} on {w:0.00} x {d:0.00}: {p:0.000} past at {at}");
                    }
                    foreach (var (w, d) in Corners(LotKind.Watermill))
                    {
                        var mb = new MeshBuilder();
                        Pieces.DrawWatermill(mb, town, set, w, d, 11);
                        float p = Past(mb, w, d, out var at);
                        if (p > Margin) fails.Add($"{(town ? "town" : "village")} watermill {set} on {w:0.00} x {d:0.00}: {p:0.000} past at {at}");
                    }
                }
            Assert.IsEmpty(fails, string.Join("\n", fails));
        }

        /// <summary>#896: every window face has no daytime glow and a dark day colour (a shutter hole, dark glass), and lights at night.</summary>
        [Test]
        public void EveryMillsWindowsAreDarkByDay()
        {
            foreach (var set in Sets)
                foreach (bool town in new[] { false, true })
                    foreach (bool water in new[] { false, true })
                    {
                        var mb = new MeshBuilder();
                        if (water) Pieces.DrawWatermill(mb, town, set, 0.46f, 0.4f, 11); else Pieces.DrawMill(mb, town, set, 11, false);
                        string what = $"{set} {(town ? "town" : "village")} {(water ? "watermill" : "windmill")}";
                        int windows = 0;
                        for (int i = 0; i < mb.VertexCount; i++)
                        {
                            if (!(mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f) || mb.uvs[i].y > 0f) continue; // not a lamp, or a lantern's glow
                            windows++;
                            Assert.AreEqual(MeshBuilder.DayDark, mb.uvs[i].y, 1e-5f, $"{what}: a window has no daytime glow");
                            Assert.Less(mb.colors[i].grayscale, 0.32f, $"{what}: dark by day at {mb.verts[i]}");
                        }
                        Assert.Greater(windows, 0, $"{what}: its windows light at night");
                    }
        }

        /// <summary>The sails the shelf and the kit shots draw in are WindView's own mesh (<see cref="Pieces.MillSails"/>) as it first poses it:
        /// at the era's hub (<see cref="Pieces.WindmillHub"/> 0.62 up, <see cref="Pieces.TowerHub"/>), turned by its base angle about the
        /// hub's z. So the live sails turn about the windshaft the chunk draws, in both sets.</summary>
        [Test]
        public void TheSailsHangOnWindViewsHub()
        {
            Assert.AreEqual(new Vector3(0f, 0.62f, -0.13f), Pieces.WindmillHub, "#924: the post mill's hub rose with its trestle");
            Assert.AreEqual(new Vector3(0f, 0.69f, -0.15f), Pieces.TowerHub, "the smock mill keeps the tower mill's hub");
            foreach (var set in Sets)
                foreach (bool town in new[] { false, true })
                    foreach (int seed in new[] { 0, 3, 977 })
                    {
                        var whole = Mill(town, set, true, seed);
                        var bare = Mill(town, set, false, seed);
                        var sails = new MeshBuilder(7) { jitter = 0f };
                        Pieces.MillSails(sails, town, set);
                        Assert.AreEqual(sails.VertexCount, whole.VertexCount - bare.VertexCount, "the drawn-in sails are the live mesh");
                        var hub = town ? Pieces.TowerHub : Pieces.WindmillHub;
                        var turn = Quaternion.Euler(0f, 0f, seed * 37f * 0.13f); // WindView's base angle, its first pose
                        float worst = 0f;
                        foreach (var v in sails.verts)
                        {
                            var p = hub + turn * v;
                            float best = float.MaxValue;
                            foreach (var q in whole.verts) best = Mathf.Min(best, (q - p).sqrMagnitude);
                            worst = Mathf.Max(worst, Mathf.Sqrt(best));
                        }
                        Assert.Less(worst, 1e-4f, $"{set} {(town ? "smock" : "post")} mill seed {seed}: the sails sit where WindView turns them");
                        // the sails reach out to their length about the hub
                        float reach = 0f;
                        foreach (var v in sails.verts) reach = Mathf.Max(reach, new Vector2(v.x, v.y).magnitude);
                        Assert.AreEqual(town ? Pieces.SmockSailLength : Pieces.PostSailLength, reach, 0.02f, "the sail length");
                    }
        }

        /// <summary>Research 37 §6: the smock's stage sits under the sails' lowest tip (a higher stage would be cut by them); the post mill's
        /// tips stay over a kid's head.</summary>
        [Test]
        public void TheSailsClearTheStageAndTheKids()
        {
            foreach (bool town in new[] { false, true })
            {
                var sails = new MeshBuilder(7);
                Pieces.MillSails(sails, town, HouseSet.A);
                var hub = town ? Pieces.TowerHub : Pieces.WindmillHub;
                float low = float.MaxValue;
                foreach (var v in sails.verts) low = Mathf.Min(low, hub.y - new Vector2(v.x, v.y).magnitude);
                if (town) Assert.Greater(low, Pieces.SmockStageY + 0.014f + 0.01f, "the smock's stage floor is under the sails' tips");
                else Assert.Greater(low, 0.2f, "the post mill's tips pass over a kid");
            }
        }

        /// <summary>B57.h: the kids run round the mill at <see cref="VillageGeo.ShadowR"/> (the town: 0.06 further), and never nearer than
        /// <see cref="VillageGeo.ShadowMinR"/>: everything the mill stands on the ground (the trestle, the ladder, the tail pole, the sacks,
        /// the stage) is a kid's width inside that.</summary>
        [Test]
        public void TheShadowRaceRunsClearOfTheMill()
        {
            Assert.GreaterOrEqual(VillageGeo.ShadowR, 0.32f);
            foreach (var set in Sets)
                foreach (bool town in new[] { false, true })
                {
                    float reach = 0f; Vector3 at = default;
                    foreach (var v in Mill(town, set, false).verts)
                    {
                        if (v.y > 0.25f) continue; // over a kid's head
                        float r = new Vector2(v.x, v.z).magnitude;
                        if (r > reach) { reach = r; at = v; }
                    }
                    Assert.Less(reach + 0.03f, VillageGeo.ShadowMinR, $"{set} {(town ? "smock" : "post")} mill reaches {reach:0.000} at {at}");
                }
        }

        /// <summary>One shared shape per era, coloured by the box's lean: the same mesh in A and C but for the colours (and set C's crossed
        /// finials on the post mill, the white corners on the watermill), and the dispatcher draws the piece's set.</summary>
        [Test]
        public void TheLeanColoursTheSameShape()
        {
            var a = Mill(true, HouseSet.A, true); var c = Mill(true, HouseSet.C, true);
            Assert.AreEqual(a.VertexCount, c.VertexCount, "the smock mill: one shape");
            for (int i = 0; i < a.VertexCount; i++) Assert.AreEqual(a.verts[i], c.verts[i]);
            int differ = 0;
            for (int i = 0; i < a.VertexCount; i++) if (Mathf.Abs(a.colors[i].r - c.colors[i].r) > 0.05f) differ++;
            Assert.Greater(differ, a.VertexCount / 4, "set C's falu red smock against A's tarred one");
            Assert.Greater(Mill(false, HouseSet.C, false).VertexCount, Mill(false, HouseSet.A, false).VertexCount, "set C's post mill has crossed finials");
            var viaDraw = new MeshBuilder();
            Pieces.Draw(viaDraw, new PieceData { kind = PieceKind.Windmill, era = Era.Town, houseSet = HouseSet.C, w = 0.36f, d = 0.36f, seed = 11 }, q => q);
            Assert.AreEqual(c.VertexCount, viaDraw.VertexCount, "Pieces.Draw draws the piece's set");
        }
    }
}
