using System;
using System.Collections.Generic;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #1118 the shapes of what stands round the box in the Keeper's room, ported from the approved Blender design
    /// (docs/design/shelf-items.md; F:/GameDev-media/shelf-items/shelf_final.py). Box units, about 6 cm each; the shelf's top is
    /// <see cref="ShelfY"/>. Pure mesh building: <see cref="ShelfThings"/> owns the scene side.
    /// </summary>
    public static class ShelfThingsMesh
    {
        public const float ShelfY = BoxCameraMath.ShelfY;
        /// <summary>The room's wall (BoxView.BoxAndRoom).</summary>
        public const float WallZ = Land.ZMax + 1.4f;
        public static readonly Vector3 Jar = new(4.15f, ShelfY, 2.75f), Mister = new(4.2f, ShelfY, 1.45f), Mug = new(4.05f, ShelfY, -0.15f);
        const float PlantShelfY = 5f;
        static readonly Vector3 Pot = new(3.2f, PlantShelfY, WallZ - 0.72f);
        /// <summary>What the things fill (box space), for the camera's near plane and to see when they stand in the way.</summary>
        public static readonly Bounds LowBounds = MinMax(new Vector3(3.3f, ShelfY, -0.95f), new Vector3(5.05f, 2.1f, 3.35f));
        public static readonly Bounds WallBounds = MinMax(new Vector3(-2.8f, 2.2f, WallZ - 2f), new Vector3(4.8f, 6.9f, WallZ));

        static readonly Color Brass = Hex(0xC9A24A), Paper = Hex(0xF1E7D2), Blue = Hex(0x4F7CA8), Tea = Hex(0x8A4A24);
        static Color Hex(int h) => new((h >> 16 & 255) / 255f, (h >> 8 & 255) / 255f, (h & 255) / 255f);
        static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);
        static Bounds MinMax(Vector3 a, Vector3 b) { var r = new Bounds(); r.SetMinMax(a, b); return r; }

        // ---------------- on the wall ----------------
        /// <summary>The wall shelf with its plant and the pinned drawings. <paramref name="level"/>: 1 camp, 2 village, 3 town.</summary>
        public static void Wall(MeshBuilder mb, int level)
        {
            level = Mathf.Clamp(level, 1, 3);
            WallShelf(mb, 2.3f, 4.15f);
            Plant(mb, Pot, level);
            Drawing(mb, -1.95f, 4.35f, 3f, 0);
            if (level > 1) Drawing(mb, -0.3f, 4.5f, -2f, 1);
            if (level > 2) Drawing(mb, 1.25f, 4.32f, 1.5f, 2);
        }

        static void WallShelf(MeshBuilder mb, float x0, float x1)
        {
            const float y = PlantShelfY;
            mb.Box(new Vector3((x0 + x1) / 2f, y - 0.07f, WallZ - 0.68f), new Vector3(x1 - x0, 0.14f, 1.36f), Palette.WoodLight, null, true);
            foreach (float x in new[] { x0 + 0.3f, x1 - 0.3f })
            {
                mb.Box(new Vector3(x, y - 0.5f, WallZ - 0.06f), new Vector3(0.12f, 0.75f, 0.12f), Palette.Timber, null, true);
                mb.Box(new Vector3(x, y - 0.45f, WallZ - 0.42f), new Vector3(0.1f, 0.1f, 0.95f), Palette.Timber, Quaternion.Euler(42f, 0f, 0f), true);
            }
        }

        static void Plant(MeshBuilder mb, Vector3 at, int level)
        {
            Color clay = Palette.Terracotta;
            mb.Prism(at, 0.56f, 0.62f, 0.07f, 12, Mix(clay, Palette.Bark, 0.2f), null, true, true);
            mb.Prism(at + Vector3.up * 0.06f, 0.38f, 0.52f, 0.76f, 12, clay, null, false);
            mb.Prism(at + Vector3.up * 0.74f, 0.58f, 0.58f, 0.2f, 12, Mix(clay, Palette.PlasterWarm, 0.18f), null, true, true, Palette.SoilDark);
            var top = at + Vector3.up * 0.92f;
            Color[] greens = { Palette.LeafA, Palette.LeafB, Palette.LeafA, Palette.LeafC };
            int leaves = level == 1 ? 12 : level == 2 ? 20 : 28;
            float reach = level == 1 ? 0.7f : level == 2 ? 0.85f : 1f;
            for (int k = 0; k < leaves; k++)
            {
                float a = k * 2.4f + mb.Range(-0.3f, 0.3f), e = 0.1f + 0.95f * (k * 0.618f % 1f);
                var d = new Vector3(Mathf.Cos(a) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Min(0.35f, Mathf.Sin(a) * Mathf.Cos(e)));
                var p = top + d * (mb.Range(0.3f, 0.68f) * reach);
                mb.sway = 0.15f; Rib(mb, top, p, 0.014f, Palette.LeafB);
                Leaf(mb, p, new Vector3(Mathf.Cos(a), mb.Range(-0.55f, 0.1f), Mathf.Min(0.4f, Mathf.Sin(a)) - 0.25f), mb.Range(0.4f, 0.56f), greens[mb.Range(0, 4)], 0.3f);
            }
            // the vines over the wall shelf's edge: side offset, length, leaves. The long one hangs right of the box; left of it they end above the glass
            (float dx, float len, int seg)[] vines = { (-0.75f, 1.9f, 8), (0.5f, 2.9f, 11), (-0.25f, 1.45f, 6), (0.85f, 1.7f, 7) };
            int count = level == 1 ? 1 : level == 2 ? 3 : 4;
            float grown = level == 1 ? 0.4f : level == 2 ? 0.7f : 1f;
            for (int v = 0; v < count; v++)
            {
                var (dx, len, full) = vines[v];
                int seg = Mathf.Max(2, Mathf.RoundToInt(full * grown));
                len *= grown;
                var pts = new List<Vector3> { top, at + new Vector3(dx * 0.75f, 1f, -0.6f), at + new Vector3(dx, 0.55f, -0.8f) };
                for (int k = 1; k <= seg; k++) pts.Add(at + new Vector3(dx + 0.1f * Mathf.Sin(k * 0.9f + dx * 5f), 0.55f - len * k / seg, -0.84f + 0.04f * Mathf.Cos(k)));
                for (int k = 0; k + 1 < pts.Count; k++) { mb.sway = Hang(k); Rib(mb, pts[k], pts[k + 1], 0.017f, Palette.LeafB); }
                for (int k = 2; k < pts.Count; k++)
                {
                    float side = k % 2 == 0 ? 1f : -1f;
                    Leaf(mb, pts[k], new Vector3(side * 0.8f, -0.7f, -0.45f), (0.46f - 0.014f * (k - 2)) * mb.Range(0.9f, 1.15f), greens[1 + mb.Range(0, 3)], Hang(k));
                }
            }
            mb.sway = 0f;
        }

        /// <summary>How much a vine moves at its k-th point: still at the pot, most at its end. Never above 1 (1.5 marks tall grass).</summary>
        static float Hang(int k) => Mathf.Clamp01((k - 1) / 12f);

        static void Rib(MeshBuilder mb, Vector3 a, Vector3 b, float r, Color col, int sides = 3)
            => mb.Prism(a, r, r, (b - a).magnitude, sides, col, Quaternion.FromToRotation(Vector3.up, b - a), false);

        /// <summary>A folded heart-shaped leaf pointing along <paramref name="way"/>, seen from both sides.</summary>
        static void Leaf(MeshBuilder mb, Vector3 p, Vector3 way, float size, Color col, float sway)
        {
            way = way.normalized;
            var side = Vector3.Cross(Vector3.up, way);
            side = side.sqrMagnitude > 0.0025f ? side.normalized : Vector3.right;
            var up = Vector3.Cross(way, side);
            if (up.y < 0f) up = -up;
            var tip = p + way * size;
            for (int s = -1; s <= 1; s += 2)
            {
                var w1 = p + way * (size * 0.16f) + side * (s * size * 0.4f) + up * (size * 0.13f);
                var w2 = p + way * (size * 0.6f) + side * (s * size * 0.3f) + up * (size * 0.08f);
                var c = s < 0 ? col : Mix(col, Palette.LeafC, 0.35f);
                Both(mb, p, w1, w2, c, sway); Both(mb, p, w2, tip, c, sway);
            }
        }

        static void Both(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Color col, float sway)
        {
            mb.TriCorners(a, b, c, col, col, col, sway, sway, sway);
            mb.TriCorners(a, c, b, col, col, col, sway, sway, sway);
        }

        /// <summary>A small pinned sheet: 0 the tent, 1 the house, 2 the church. Its lower right corner stands off the wall and stirs.</summary>
        static void Drawing(MeshBuilder mb, float x, float y, float tilt, int kind)
        {
            const float w = 0.725f, h = 0.575f;
            var r = Quaternion.Euler(0f, 0f, tilt);
            Vector3 At(float a, float b, float off) => new Vector3(x, y, WallZ - 0.03f - off) + r * new Vector3(a, b, 0f);
            void Flat(Color col, int layer, params float[] p)
            {
                for (int i = 2; i + 1 < p.Length - 1; i += 2)
                    Facing(mb, At(p[0], p[1], 0.012f * layer), At(p[i], p[i + 1], 0.012f * layer), At(p[i + 2], p[i + 3], 0.012f * layer), Vector3.back, col);
            }
            Color ink = Mix(Palette.Bark, Paper, 0.15f);
            Flat(Paper, 1, -w, -h, w - 0.26f, -h, w, -h + 0.24f, w, h, -w, h);
            Color lifted = Mix(Paper, Palette.Loam, 0.12f);
            mb.TriCorners(At(w - 0.26f, -h, 0.012f), At(w, -h + 0.24f, 0.012f), At(w - 0.03f, -h + 0.05f, 0.142f), lifted, lifted, lifted, 0f, 0f, 0.7f);
            Flat(Mix(Palette.GrassA, Paper, 0.35f), 2, -0.6f, -0.42f, 0.6f, -0.42f, 0.6f, -0.26f, 0.2f, -0.2f, -0.3f, -0.24f, -0.6f, -0.2f);
            if (kind == 0)
            {
                Flat(Mix(Palette.Hide, Paper, 0.25f), 3, -0.3f, -0.26f, 0.3f, -0.26f, 0f, 0.3f);
                Flat(ink, 4, -0.08f, -0.26f, 0.08f, -0.26f, 0f, 0f);
                Flat(Palette.Fire, 3, 0.4f, -0.28f, 0.52f, -0.28f, 0.46f, -0.08f);
            }
            else if (kind == 1)
            {
                Flat(Mix(Palette.PlasterWarm, Palette.Loam, 0.3f), 3, -0.32f, -0.26f, 0.32f, -0.26f, 0.32f, 0.05f, -0.32f, 0.05f);
                Flat(Mix(Palette.Thatch, Paper, 0.15f), 4, -0.44f, 0.03f, 0.44f, 0.03f, 0.2f, 0.36f, -0.2f, 0.36f);
                Flat(ink, 4, -0.07f, -0.26f, 0.09f, -0.26f, 0.09f, -0.04f, -0.07f, -0.04f);
            }
            else
            {
                Color stone = Mix(Palette.Stone, Paper, 0.2f), slate = Mix(Palette.Slate, Paper, 0.2f);
                Flat(stone, 3, -0.1f, -0.26f, 0.48f, -0.26f, 0.48f, 0.02f, -0.1f, 0.02f);
                Flat(slate, 4, -0.14f, 0.02f, 0.52f, 0.02f, 0.42f, 0.22f, -0.04f, 0.22f);
                Flat(Mix(Palette.Stone, Paper, 0.05f), 5, -0.38f, -0.26f, -0.1f, -0.26f, -0.1f, 0.2f, -0.38f, 0.2f);
                Flat(Mix(Palette.Slate, Paper, 0.1f), 5, -0.42f, 0.2f, -0.06f, 0.2f, -0.24f, 0.5f);
            }
            mb.Ico(At(0f, h - 0.1f, 0.05f), 0.065f, Vector3.one, kind == 0 ? Palette.Ember : kind == 1 ? Blue : Palette.Tunics[2], 0f);
        }

        // ---------------- on the shelf, right of the box ----------------
        /// <summary>The jar with the spade and the tweezers, the mister and the mug. A tool in the Keeper's hand is not here.</summary>
        public static void Low(MeshBuilder mb, bool spade, bool tweezers, bool mister)
        {
            JarOfTools(mb, spade, tweezers);
            if (mister) MisterBottle(mb);
            MugOfTea(mb);
        }

        static void JarOfTools(MeshBuilder mb, bool spade, bool tweezers)
        {
            Color glaze = Mix(Palette.Plaster, Palette.Slate, 0.35f);
            var at = Jar;
            mb.Prism(at, 0.46f, 0.54f, 1.05f, 14, glaze, null, false);
            mb.Prism(at + Vector3.up * 0.82f, 0.55f, 0.56f, 0.12f, 14, Blue, null, false);
            Hollow(mb, at, 14, 0.54f, 1.05f, 0.47f, 0.44f, 0.4f, glaze, Mix(glaze, Palette.ShutterHole, 0.45f), Palette.ShutterHole);
            if (spade)
            {
                var r = Quaternion.Euler(-4f, 0f, -15f);
                var b = at + new Vector3(0.1f, 0.5f, 0f);
                mb.Prism(b, 0.055f, 0.055f, 1.2f, 6, Palette.WoodLight, r);
                mb.Prism(b + r * new Vector3(0f, 1.12f, 0f), 0.08f, 0.07f, 0.16f, 6, Palette.Iron, r);
                float[] f = { -0.2f, 1.24f, 0.2f, 1.24f, 0.21f, 1.6f, 0f, 1.88f, -0.21f, 1.6f };
                for (int face = -1; face <= 1; face += 2)
                    for (int i = 2; i < 8; i += 2)
                        Facing(mb, b + r * new Vector3(f[0], f[1], 0.03f * face), b + r * new Vector3(f[i], f[i + 1], 0.03f * face), b + r * new Vector3(f[i + 2], f[i + 3], 0.03f * face),
                            r * Vector3.forward * face, face < 0 ? Mix(Palette.Iron, Palette.Slate, 0.5f) : Palette.Iron);
                for (int i = 0; i < 10; i += 2)
                {
                    int j = (i + 2) % 10;
                    Vector3 a0 = new(f[i], f[i + 1], 0f), a1 = new(f[j], f[j + 1], 0f), z = Vector3.forward * 0.03f;
                    var outward = r * ((a0 + a1) / 2f - new Vector3(0f, 1.5f, 0f));
                    Facing(mb, b + r * (a0 - z), b + r * (a1 - z), b + r * (a1 + z), outward, Palette.Iron);
                    Facing(mb, b + r * (a0 - z), b + r * (a1 + z), b + r * (a0 + z), outward, Palette.Iron);
                }
            }
            if (tweezers)
            {
                var r = Quaternion.Euler(-3f, 0f, 11f);
                var b = at + new Vector3(-0.16f, 0.55f, -0.12f);
                foreach (int k in new[] { -1, 1 })
                    mb.Box(b + r * new Vector3(k * 0.06f, 0.66f, 0f), new Vector3(0.045f, 1.34f, 0.13f), Brass, r * Quaternion.Euler(0f, 0f, k * 4.5f), true);
                mb.Box(b + r * new Vector3(0f, 1.36f, 0f), new Vector3(0.12f, 0.12f, 0.14f), Mix(Brass, Palette.Bark, 0.15f), r, true);
            }
        }

        static void MisterBottle(MeshBuilder mb)
        {
            Color glass = Mix(Palette.WaterDeep, Palette.Plaster, 0.25f);
            var at = Mister;
            mb.Prism(at, 0.4f, 0.44f, 0.75f, 12, glass, null, false);
            mb.Prism(at + Vector3.up * 0.75f, 0.44f, 0.16f, 0.3f, 12, Mix(glass, Palette.Plaster, 0.25f));
            mb.Prism(at + Vector3.up * 1.05f, 0.17f, 0.17f, 0.2f, 10, Brass);
            mb.Box(at + new Vector3(-0.16f, 1.36f, 0f), new Vector3(0.5f, 0.16f, 0.16f), Brass, null, true);
            mb.Box(at + new Vector3(-0.2f, 1.18f, 0f), new Vector3(0.05f, 0.28f, 0.08f), Brass, Quaternion.Euler(0f, 0f, -25f), true);
        }

        static void MugOfTea(MeshBuilder mb)
        {
            Color c = Mix(Mix(Palette.Slate, Palette.Plaster, 0.3f), Palette.Plaster, 0.1f);
            mb.Prism(Mug, 0.72f, 0.72f, 0.06f, 16, Palette.Bark, null, true, false, Palette.WoodLight);
            var at = Mug + Vector3.up * 0.06f;
            mb.Prism(at, 0.46f, 0.52f, 1.1f, 16, c, null, false);
            mb.Prism(at + Vector3.up * 0.84f, 0.525f, 0.535f, 0.14f, 16, Palette.Plaster, null, false);
            Hollow(mb, at, 16, 0.53f, 1.1f, 0.45f, 0.44f, 0.92f, Palette.Plaster, Palette.PlasterWarm, Tea);
            Vector3 H(int k) { float t = Mathf.PI * k / 7f; return at + new Vector3(0.5f + 0.36f * Mathf.Sin(t), 0.55f + 0.33f * Mathf.Cos(t), -0.1f); }
            for (int k = 0; k < 7; k++)
            {
                Vector3 a = H(k), b = H(k + 1), d = (b - a).normalized * 0.03f; // a little overlap closes the bends
                Rib(mb, a - d, b + d, 0.075f, c, 6);
            }
        }

        /// <summary>The open top of a round vessel: its rim, the inner wall and what fills it.</summary>
        static void Hollow(MeshBuilder mb, Vector3 at, int n, float rOut, float yTop, float rIn, float rFloor, float yFloor, Color rim, Color wall, Color fill)
        {
            Vector3 P(float r, float y, int k) { float a = 2f * Mathf.PI * k / n; return at + new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r); }
            var mid = at + Vector3.up * yFloor;
            for (int k = 0; k < n; k++)
            {
                Vector3 o0 = P(rOut, yTop, k), o1 = P(rOut, yTop, k + 1), i0 = P(rIn, yTop, k), i1 = P(rIn, yTop, k + 1), f0 = P(rFloor, yFloor, k), f1 = P(rFloor, yFloor, k + 1);
                Facing(mb, o0, o1, i1, Vector3.up, rim); Facing(mb, o0, i1, i0, Vector3.up, rim);
                var inward = at - (P(1f, 0f, k) + P(1f, 0f, k + 1)) / 2f;
                Facing(mb, i0, i1, f1, inward, wall); Facing(mb, i0, f1, f0, inward, wall);
                Facing(mb, mid, f0, f1, Vector3.up, fill);
            }
        }

        /// <summary>A triangle wound so its front looks toward <paramref name="toward"/>.</summary>
        static void Facing(MeshBuilder mb, Vector3 a, Vector3 b, Vector3 c, Vector3 toward, Color col)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), toward) < 0f) mb.Tri(a, c, b, col); else mb.Tri(a, b, c, col);
        }

        // ---------------- the soft parts (ShelfSoft.shader) ----------------
        /// <summary>The window's light, a quad just off the wall.</summary>
        public static Mesh WindowLight()
        {
            var s = new SoftQuads();
            const float x = -3.2f, y = 4.6f, w = 4.9f, h = 4.7f, z = WallZ - 0.012f;
            s.Quad(new Vector3(x, y, z), new Vector3(x + w, y, z), new Vector3(x + w, y + h, z), new Vector3(x, y + h, z), Vector3.zero);
            return s.ToMesh("ShelfWindowLight");
        }

        /// <summary>The shade under the jar, the mister (when it is there) and the mug, and the tea's steam.</summary>
        public static Mesh LowSoft(bool mister)
        {
            var s = new SoftQuads();
            void Shade(Vector3 at, float r)
            {
                float y = ShelfY + 0.004f;
                s.Quad(new Vector3(at.x - r, y, at.z - r), new Vector3(at.x + r, y, at.z - r), new Vector3(at.x + r, y, at.z + r), new Vector3(at.x - r, y, at.z + r), new Vector3(2f, 0f, 0f));
            }
            Shade(Jar, 0.95f); if (mister) Shade(Mister, 0.8f); Shade(Mug, 1.1f);
            var foot = Mug + Vector3.up * 1.1f;
            s.Quad(foot, foot, foot, foot, new Vector3(1f, 1.4f, 1.9f));
            var m = s.ToMesh("ShelfLowSoft");
            var b = m.bounds; b.Encapsulate(foot + new Vector3(0.7f, 1.9f, 0.7f)); b.Encapsulate(foot + new Vector3(-0.7f, 1.9f, -0.7f)); m.bounds = b; // the shader raises the steam
            return m;
        }

        sealed class SoftQuads
        {
            readonly List<Vector3> v = new(), data = new();
            readonly List<Vector2> uv = new();
            readonly List<int> t = new();
            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 kind)
            {
                int i = v.Count;
                v.Add(a); v.Add(b); v.Add(c); v.Add(d);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(1, 0)); uv.Add(new Vector2(1, 1)); uv.Add(new Vector2(0, 1));
                for (int k = 0; k < 4; k++) data.Add(kind);
                t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
            }
            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name, hideFlags = HideFlags.DontSave };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetUVs(1, data); m.SetTriangles(t, 0); m.RecalculateBounds();
                return m;
            }
        }
    }
}
