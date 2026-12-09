using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.View.Tests
{
    /// <summary>The style kit's mesh writers, land, peg dolls and a full box build (EditMode).</summary>
    public class ViewKitTests
    {
        [Test]
        public void Box_WritesFiveFacesWithoutBottom_SixWithBottom()
        {
            var mb = new MeshBuilder();
            mb.Box(Vector3.zero, Vector3.one, Color.white);
            Assert.AreEqual(30, mb.VertexCount);
            mb.Box(Vector3.zero, Vector3.one, Color.white, bottom: true);
            Assert.AreEqual(30 + 36, mb.VertexCount);
            Assert.AreEqual(mb.VertexCount, mb.tris.Count, "flat shading: every corner is its own vertex");
        }

        [Test]
        public void Prism_And_Ico_VertexCounts()
        {
            var mb = new MeshBuilder();
            mb.Prism(Vector3.zero, 1f, 0.5f, 1f, 8, Color.white); // 8 side quads + 8 top-cap tris
            Assert.AreEqual(8 * 6 + 8 * 3, mb.VertexCount);
            var cone = new MeshBuilder();
            cone.Prism(Vector3.zero, 1f, 0f, 1f, 5, Color.white); // a cone: 5 side tris, no cap
            Assert.AreEqual(15, cone.VertexCount);
            var ico = new MeshBuilder();
            ico.Ico(Vector3.zero, 1f, Vector3.one, Color.white);
            Assert.AreEqual(60, ico.VertexCount);
        }

        [Test]
        public void DegenerateTriangle_IsSkipped_AndChannelsStayAligned()
        {
            var mb = new MeshBuilder();
            mb.Tri(Vector3.zero, Vector3.zero, Vector3.one, Color.white);
            Assert.AreEqual(0, mb.VertexCount);
            Pieces.House(mb, Vector3.zero, 0.6f, 0.45f, 0.3f, 0.25f, Palette.Plaster, Palette.Thatch, true);
            Assert.AreEqual(mb.verts.Count, mb.normals.Count);
            Assert.AreEqual(mb.verts.Count, mb.colors.Count);
            Assert.AreEqual(mb.verts.Count, mb.uvs.Count);
            Assert.AreEqual(mb.verts.Count, mb.lamps.Count);
        }

        [Test]
        public void HouseWindows_AreLamps_WallsAreNot()
        {
            var mb = new MeshBuilder();
            Pieces.House(mb, Vector3.zero, 0.6f, 0.45f, 0.3f, 0.25f, Palette.Plaster, Palette.Thatch, false, true, 1, 0.4f);
            int lamp = mb.lamps.Count(l => l.x > 0.5f);
            Assert.AreEqual(3 * 30, lamp, "three windows (front, two sides), one box each");
            Assert.IsTrue(mb.lamps.Where(l => l.x > 0.5f).All(l => Mathf.Approximately(l.y, 0.4f)), "lamp phase carried");
            Assert.Less(lamp, mb.VertexCount);
        }

        /// <summary>#896 (decision 2026-12-04, "dark by day, lit at night"): every window of the shared house builder is dark by day
        /// (no glow, a dark day colour: glass in the town, a shutter hole in the village) and still a lamp that lights at dusk. A village
        /// house has a warm line under its door at night too.</summary>
        [Test]
        public void Windows_AreDarkByDay_GlassInTown_ShutterHoleInTheVillage()
        {
            int Windows(MeshBuilder mb, Color day)
            {
                var lamps = Enumerable.Range(0, mb.VertexCount).Where(i => mb.lamps[i].x > 0.5f && mb.lamps[i].x < 1.5f).ToList();
                Assert.Greater(lamps.Count, 0, "the windows are lamps");
                var horn = Pieces.HornPane.linear;
                foreach (int i in lamps)
                {
                    if (mb.uvs[i].y > 0f) continue; // #894: a wall lantern by the door (Pieces.Lantern's glow), not a window
                    Assert.AreEqual(MeshBuilder.DayDark, mb.uvs[i].y, 1e-5f, "a window has no daytime glow");
                    var c = mb.colors[i];
                    // #894: set A's horn pane is pale by day, as the approved render (the kit's face jitter and shade: within 15 %)
                    if (Mathf.Abs(c.g / c.r - horn.g / horn.r) < 0.05f && Mathf.Abs(c.b / c.r - horn.b / horn.r) < 0.05f && c.r > horn.r * 0.85f) continue;
                    Assert.Less(c.grayscale, 0.32f, "dark by day");
                    Assert.LessOrEqual(c.b, day.b + 0.03f, "its day look (glass or a shutter hole), or darker where the builder shades a face");
                }
                return lamps.Count / 30;
            }
            foreach (var kind in new[] { PieceKind.Home, PieceKind.Tavern, PieceKind.Shop, PieceKind.Workshop, PieceKind.Bakery, PieceKind.Guildhall })
                foreach (var era in new[] { Era.Village, Era.Town })
                {
                    var mb = new MeshBuilder();
                    Pieces.Draw(mb, new PieceData { kind = kind, era = era, w = 0.5f, d = 0.45f, seed = 3, variant = 1 }, q => q);
                    Windows(mb, era == Era.Town ? Palette.WindowGlass : Palette.ShutterHole);
                }
            var glass = new MeshBuilder();
            Pieces.House(glass, Vector3.zero, 0.6f, 0.45f, 0.3f, 0.25f, Palette.Plaster, Palette.Thatch, false, true, 1, 0.4f);
            var hut = new MeshBuilder();
            Pieces.House(hut, Vector3.zero, 0.6f, 0.45f, 0.3f, 0.25f, Palette.Plaster, Palette.Thatch, false, true, 1, 0.4f, glass: false);
            Assert.AreEqual(3, Windows(glass, Palette.WindowGlass), "glass: three windows");
            Assert.AreEqual(4, Windows(hut, Palette.ShutterHole), "no glass: three shutter holes and the line under the door");
            Assert.IsFalse(glass.colors.Any(c => Mathf.Abs(c.r - Palette.WindowLit.r) < 0.06f && Mathf.Abs(c.b - Palette.WindowLit.b) < 0.06f),
                "no face is painted lit any more: the shader lights the windows at night");
        }

        [Test]
        public void Fire_IsEmissive_AndSways()
        {
            var mb = new MeshBuilder();
            Pieces.Firepit(mb, Vector3.zero, false);
            Assert.IsTrue(mb.uvs.Any(u => u.y >= 0.39f), "the flames glow a little (emission 0.3 tips to 0.4 core, so they stay orange after tonemapping)");
            Assert.IsTrue(mb.lamps.Any(l => l.x >= 2f), "and the flames carry the flicker flag the shader moves (#63)");
        }

        [Test]
        public void Shoreline_SitsAtTheWaterLevel_AroundThePond()
        {
            var land = Land.StyleKit();
            var shore = land.Shoreline(64);
            Assert.AreEqual(64, shore.Length);
            foreach (var p in shore)
            {
                if (!land.Inside(p, 0.05f)) continue; // where the pond meets the glass
                Assert.AreEqual(Land.WaterY, land.Height(p.x, p.y), 0.01f, $"shore point {p}");
            }
            Assert.IsTrue(BoxView.InPolygon(shore, land.pond));
            Assert.IsFalse(BoxView.InPolygon(shore, land.centre));
        }

        [Test]
        public void StyleKitLand_MatchesTheSpikeTerrain()
        {
            // The spike's StyleBox.Height at a few points (copied values: hills back-left, pond, flat centre).
            var land = Land.StyleKit();
            Assert.Less(land.Height(1.75f, -1.15f), Land.WaterY, "pond");
            Assert.AreEqual(Land.G + 0.03f, land.Height(-0.35f, -0.25f), 0.02f, "flat founding spot");
            Assert.Greater(land.Height(-2.6f, 2.0f), Land.G + 0.3f, "hills at the back left");
        }

        [Test]
        public void PegDoll_IsAboutAPegDollTall_KidsSmaller_CampHasAccent()
        {
            var look = PegDoll.PickLook(5, camp: true, kid: false, accent: -1);
            Assert.Greater(look.accent.a, 0.5f, "camp people always get a bright headband");
            Assert.AreEqual(0f, PegDoll.PickLook(5, camp: false, kid: false, accent: -1).accent.a, "village people only on request");

            var adult = new MeshBuilder(); PegDoll.Body(adult, look, 1f);
            var kid = new MeshBuilder(); PegDoll.Body(kid, look, PegDoll.KidScale);
            float top = adult.verts.Max(v => v.y), kidTop = kid.verts.Max(v => v.y);
            Assert.That(top, Is.InRange(0.2f, 0.25f));
            Assert.AreEqual(top * PegDoll.KidScale, kidTop, 0.01f);
            Assert.AreEqual(0f, adult.verts.Min(v => v.y), 1e-4f, "feet on the origin");
        }

        [Test]
        public void EveryPropKind_BuildsAMesh()
        {
            foreach (PropKind k in System.Enum.GetValues(typeof(PropKind)))
            {
                var m = PegDoll.PropMesh(k);
                if (k == PropKind.None) Assert.IsNull(m);
                else Assert.Greater(m.vertexCount, 0, k.ToString());
            }
        }

        [Test]
        public void EveryPieceKind_DrawsInEveryEra()
        {
            foreach (PieceKind k in System.Enum.GetValues(typeof(PieceKind)))
            {
                if (k == PieceKind.LogSeat) continue; // retired (#332): kept for old saves, draws nothing (CampRackTests checks that)
                foreach (Era e in System.Enum.GetValues(typeof(Era)))
                {
                    var mb = new MeshBuilder();
                    Pieces.Draw(mb, new PieceData { kind = k, era = e, w = 0.5f, d = 0.45f, seed = 3 }, q => q);
                    Assert.Greater(mb.VertexCount, 0, $"{k} in {e}");
                }
            }
        }

        [Test]
        public void BoxBuild_PaintsPaths_BakesAOInRange_AndSpawnsPeople()
        {
            var go = new GameObject("TestBox");
            go.SetActive(false);
            try
            {
                var box = go.AddComponent<BoxView>();
                box.layout.Add(PieceKind.Fire, -0.35f, -0.25f, era: Era.Camp);
                box.layout.House(1.0f, 1.0f, 180f, 0.6f, 0.45f, Era.Village);
                box.layout.Path(PathTier.Path, new Vector2(0.2f, 0.1f), new Vector2(1.0f, 0.1f));
                box.layout.Villager(new Vector2(0f, -0.6f), 0f, Era.Camp, 1, prop: PropKind.Axe);
                box.layout.autoNature = false;
                go.SetActive(true); // builds

                var onPath = box.GroundColor(0.6f, 0.1f, Land.G, out _);
                var grass = box.GroundColor(-2.0f, -1.6f, Land.G, out _);
                Assert.AreNotEqual(onPath, grass);
                Assert.Greater(onPath.r, onPath.g * 0.95f, "path ground is sandy, not green");

                var alphas = box.Root.Cast<Transform>().Where(t => t.name.StartsWith("Chunk"))
                    .SelectMany(t => t.GetComponent<MeshFilter>().sharedMesh.colors).Select(c => c.a).ToArray();
                Assert.AreEqual(BoxView.ChunkCount, box.Root.Cast<Transform>().Count(t => t.name.StartsWith("Chunk")));
                Assert.That(alphas.Min(), Is.GreaterThanOrEqualTo(0.14f));
                Assert.That(alphas.Max(), Is.LessThanOrEqualTo(1f));
                Assert.Less(alphas.Min(), 0.95f, "something is occluded");

                Assert.AreEqual(1, box.Dolls.Count);
                Assert.IsNotNull(box.Dolls[0].prop, "the axe is in the hand slot");
                Assert.IsNotNull(box.Root.Find("Glows"), "the fire glows");
                Assert.AreEqual(4, box.Root.Cast<Transform>().Count(t => t.name.StartsWith("Glass")));
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
