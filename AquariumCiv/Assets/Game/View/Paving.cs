using System;
using System.Collections.Generic;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #861 (B83.0): a paved square as its own thin slab over the ground (the church square): a rounded-rectangle outline square to its lot,
    /// a grout-coloured base that follows the terrain (every vertex sampled, lifted <see cref="BaseLift"/>), a short kerb skirt down into the
    /// ground so it never floats on a slope, and staggered stones a few millimetres proud of the grout. About 400 triangles, built into the
    /// ground chunk like a bridge. The <see cref="ClearingData"/> under it only keeps grass, props and paths off.
    /// #861 step 1 (decisions.md 2026-12-02): the same slab for a star-shaped outline (the town square, <see cref="ClearingData.outlineR"/>) and
    /// as packed earth with no stones (<see cref="ClearingKind.Dirt"/>: the plaza's market floor, its cobbled middle a second slab on top);
    /// <see cref="LooseStones"/> scatters a few stones on the worn ring outside the kerb, so the grass meets the paving gradually.
    /// #861 step 2b (decisions.md 2026-12-02: the free ground between nearby squares paved into one town centre): a town centre
    /// (<see cref="ClearingData.Fielded"/>) is ONE slab over its edge field (<see cref="FieldSlab"/>): the base triangulated over a 4 cm grid
    /// (marching squares, so any shape, holes included), one kerb all round, one stone pattern. The squares it holds draw nothing of their own
    /// (<see cref="ClearingData.merged"/>); the plaza's earth floor is painted into its base with a soft edge, the stones thinning out toward it
    /// (<see cref="ClearingData.inset"/>). Step 2a's lanes are gone.
    /// </summary>
    public static class Paving
    {
        /// <summary>The grout's and the stones' height over the ground; people stand on <see cref="Top"/>.</summary>
        public const float BaseLift = 0.01f, Top = 0.015f;
        const float Skirt = 0.025f, CornerSegs = 5, Rings = 5;

        /// <summary>#861 step 1: the worn ring outside a square's kerb (BoxView blends the ground toward worn earth over it) and how far apart
        /// its loose stones lie along the edge [est]; step 2a: wider, its stones closer and mostly near the kerb.</summary>
        public const float Ring = 0.11f, LooseEvery = 0.08f;

        /// <summary>#861 step 2b [est]: a town centre's mesh grid, and how far out from the plaza's earth floor the stones thin out (the soft edge).</summary>
        public const float FieldMesh = 0.04f, Soft = 0.07f;

        /// <summary>A slab drawn on its own (not a square merged into a town centre, not the plaza's floor inside one).</summary>
        static bool Drawn(ClearingData c) => !c.merged && !c.inset && (c.Rect || c.Outlined || c.Fielded);

        /// <summary>The outline in the slab's own frame (u across, v toward the front; for a star outline u = +x, v = −z).</summary>
        static List<Vector2> Outline(ClearingData c)
        {
            var outline = new List<Vector2>();
            if (c.Outlined)
            {
                int n = c.outlineR.Length;
                for (int k = 0; k < n; k++)
                {
                    float a = k * 2f * Mathf.PI / n;
                    outline.Add(new Vector2(Mathf.Cos(a), -Mathf.Sin(a)) * c.outlineR[k]);
                }
                return outline;
            }
            float hw = c.halfW, hd = c.halfD, k2 = c.corner;
            Vector2[] centres = { new(hw - k2, hd - k2), new(-hw + k2, hd - k2), new(-hw + k2, -hd + k2), new(hw - k2, -hd + k2) };
            for (int q = 0; q < 4; q++)
                for (int s = 0; s <= CornerSegs; s++)
                {
                    float t = (q + s / (float)CornerSegs) * Mathf.PI * 0.5f;
                    outline.Add(centres[q] + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * k2);
                }
            return outline;
        }

        /// <summary>The slab's axes in the world (x, z): <paramref name="a"/> across (u), <paramref name="f"/> toward the front (v).</summary>
        static void Frame(ClearingData c, out Vector2 a, out Vector2 f)
        {
            float r = (c.Outlined ? 0f : c.yaw) * Mathf.Deg2Rad;
            a = new(Mathf.Cos(r), -Mathf.Sin(r)); f = new(-Mathf.Sin(r), -Mathf.Cos(r));
        }

        /// <summary>#861: a stone's size (owner 2026-12-02: the bigger setts again, 10 x 7.5 cm, after trying 4.2 x 3.2 in the tweak). The stones
        /// are drawn by the Stylized shader from each face's stone-grid coordinates (<see cref="MeshBuilder.TriPave"/>), not built.</summary>
        public const float StoneW = 0.1f, StoneD = 0.075f;

        /// <summary>A world point's place on the slab's stone grid (in stones: x across, y along its rows' direction), centred on the slab.</summary>
        public static Vector2 Grid(ClearingData c, Vector2 p)
        {
            Frame(c, out var a, out var f);
            var d = p - c.centre;
            return new Vector2(Vector2.Dot(d, a) / StoneW, Vector2.Dot(d, f) / StoneD);
        }

        /// <summary>Builds the slab. <paramref name="earth"/>: a town centre's plaza floor colour (default: the grout's).
        /// #861 tweak: a stone slab's top is its base, at <see cref="Top"/>, its stones painted on by the shader (<paramref name="stone"/>
        /// the vertex colour); packed earth stays at <see cref="BaseLift"/> in <paramref name="grout"/>.</summary>
        public static void Build(MeshBuilder mb, ClearingData c, Func<float, float, float> ground, Color stone, Color grout, Color light, Color? earth = null)
        {
            if (!Drawn(c)) return;
            var keep = mb.M; mb.M = Matrix4x4.identity;
            if (c.Fielded) { FieldSlab(mb, c, ground, stone, grout, earth ?? grout); mb.M = keep; return; }
            Frame(c, out var a, out var f);
            bool paved = c.kind != ClearingKind.Dirt;
            float baseLift = paved ? Top : BaseLift;
            Vector2 Wxz(float u, float v) => new(c.centre.x + a.x * u + f.x * v, c.centre.y + a.y * u + f.y * v);
            Vector3 W(float u, float v, float lift)
            {
                var p = Wxz(u, v);
                return new Vector3(p.x, ground(p.x, p.y) + lift + c.lift, p.y);
            }
            Vector2 G(Vector2 o) => new(o.x / StoneW, o.y / StoneD);
            var down = Vector3.down * 10f;
            var outline = Outline(c);
            int n = outline.Count;
            // the base: rings of the outline scaled in, each vertex on the ground
            Vector3 centre = W(0f, 0f, baseLift);
            void Face(Vector2 o0, Vector2 o1, Vector2 o2)
            {
                Vector3 p0 = W(o0.x, o0.y, baseLift), p1 = W(o1.x, o1.y, baseLift), p2 = W(o2.x, o2.y, baseLift);
                if (paved) mb.TriPave(p0, p1, p2, G(o0), G(o1), G(o2), centre + down, stone);
                else mb.TriOut(p0, p1, p2, centre + down, grout);
            }
            for (int i = 0; i < n; i++)
            {
                Vector2 o0 = outline[i], o1 = outline[(i + 1) % n];
                Face(Vector2.zero, o0 / Rings, o1 / Rings);
                for (int ring = 1; ring < Rings; ring++)
                {
                    float s0 = ring / (float)Rings, s1 = (ring + 1) / (float)Rings;
                    Face(o0 * s0, o0 * s1, o1 * s1);
                    Face(o0 * s0, o1 * s1, o1 * s0);
                }
                // the kerb: straight down into the ground from the edge
                Vector3 e0 = W(o0.x, o0.y, baseLift), e1 = W(o1.x, o1.y, baseLift);
                var mid = (e0 + e1) * 0.5f; var inward = centre - mid; inward.y = 0f;
                mb.QuadOut(e0, e1, e1 + Vector3.down * Skirt, e0 + Vector3.down * Skirt, mid + inward.normalized * 0.05f, paved ? Color.Lerp(stone, grout, 0.5f) : grout);
            }
            mb.M = keep;
        }

        /// <summary>The nearest of a town centre's insets (the plaza's earth floor): its edge distance.</summary>
        static float InsetEdge(ClearingData c, Vector2 p)
        {
            float d = float.MaxValue;
            if (c.insets != null) foreach (var o in c.insets) d = Mathf.Min(d, o.Edge(p));
            return d;
        }

        /// <summary>A town centre's grid nodes (<see cref="FieldMesh"/> apart over its field) and their edge distances.</summary>
        static void FieldGrid(ClearingData c, out Vector2 o, out int mx, out int mz, out float[] val)
        {
            o = c.fieldOrigin;
            mx = Mathf.Max(1, Mathf.CeilToInt((c.fieldNX - 1) * c.fieldStep / FieldMesh));
            mz = Mathf.Max(1, Mathf.CeilToInt((c.fieldNZ - 1) * c.fieldStep / FieldMesh));
            val = new float[(mx + 1) * (mz + 1)];
            for (int j = 0; j <= mz; j++)
                for (int i = 0; i <= mx; i++)
                {
                    float v = c.Edge(new Vector2(o.x + i * FieldMesh, o.y + j * FieldMesh));
                    val[j * (mx + 1) + i] = Mathf.Abs(v) < 1e-5f ? 1e-5f : v; // never exactly on the edge (a zero-area sliver)
                }
        }

        /// <summary>Marching squares over the grid: per cell the paved polygon (corners and edge crossings in order) and whether each point is
        /// a crossing (on the edge).</summary>
        static void CellPolygon(Vector2 o, int mx, float[] val, int i, int j, List<Vector2> poly, List<bool> onEdge)
        {
            poly.Clear(); onEdge.Clear();
            for (int k = 0; k < 4; k++)
            {
                int ia = i + Di[k], ja = j + Dj[k], ib = i + Di[(k + 1) % 4], jb = j + Dj[(k + 1) % 4];
                float va = val[ja * (mx + 1) + ia], vb = val[jb * (mx + 1) + ib];
                var pa = new Vector2(o.x + ia * FieldMesh, o.y + ja * FieldMesh);
                if (va < 0f) { poly.Add(pa); onEdge.Add(false); }
                if ((va < 0f) != (vb < 0f))
                {
                    var pb = new Vector2(o.x + ib * FieldMesh, o.y + jb * FieldMesh);
                    poly.Add(Vector2.Lerp(pa, pb, va / (va - vb))); onEdge.Add(true);
                }
            }
        }

        static readonly int[] Di = { 0, 1, 1, 0 }, Dj = { 0, 0, 1, 1 };

        /// <summary>#861 step 2b: a town centre's base and kerb: the paved part of every grid cell, fanned (marching squares: convex pieces), each
        /// vertex on the ground, the plaza's floor painted earth with a soft edge; the kerb down from every edge stretch.</summary>
        static void FieldSlab(MeshBuilder mb, ClearingData c, Func<float, float, float> ground, Color stone, Color grout, Color earth)
        {
            FieldGrid(c, out var o, out int mx, out int mz, out var val);
            bool insets = c.insets != null && c.insets.Count > 0;
            // #861 tweak: the stones' top; the plaza's earth floor a little lower (the stones stand proud of it)
            Vector3 P(Vector2 p) => new(p.x, ground(p.x, p.y) + (insets && InsetEdge(c, p) < 0f ? BaseLift : Top) + c.lift, p.y);
            var poly = new List<Vector2>(8);
            var onEdge = new List<bool>(8);
            var down = Vector3.down * 10f;
            for (int j = 0; j < mz; j++)
                for (int i = 0; i < mx; i++)
                {
                    CellPolygon(o, mx, val, i, j, poly, onEdge);
                    int n = poly.Count;
                    if (n < 3) continue;
                    var mid = Vector2.zero;
                    foreach (var q in poly) mid += q;
                    mid /= n;
                    var col = stone;
                    bool bare = false;
                    if (insets)
                    {
                        // the stones thin out into the plaza's earth floor: dusted with its earth, then bare earth (no kerb between)
                        float d = InsetEdge(c, mid) + 0.025f * (Land.Hash3(i, j, 8632) - 0.5f);
                        if (d < Soft) col = Color.Lerp(earth, stone, Mathf.Clamp01(d / Soft) * 0.8f + 0.2f);
                        bare = d < 0.012f;
                        if (bare) col = earth;
                    }
                    var p0 = P(poly[0]);
                    for (int k = 1; k + 1 < n; k++)
                        if (bare) mb.TriOut(p0, P(poly[k]), P(poly[k + 1]), P(mid) + down, col);
                        else mb.TriPave(p0, P(poly[k]), P(poly[k + 1]), Grid(c, poly[0]), Grid(c, poly[k]), Grid(c, poly[k + 1]), P(mid) + down, col);
                    // the kerb: from each stretch of the edge through this cell, straight down into the ground
                    var inside = P(mid);
                    for (int k = 0; k < n; k++)
                    {
                        if (!onEdge[k] || !onEdge[(k + 1) % n]) continue;
                        Vector3 e0 = P(poly[k]), e1 = P(poly[(k + 1) % n]);
                        var m = (e0 + e1) * 0.5f; var inward = inside - m; inward.y = 0f;
                        if (inward.sqrMagnitude < 1e-10f) continue;
                        mb.QuadOut(e0, e1, e1 + Vector3.down * Skirt, e0 + Vector3.down * Skirt, m + inward.normalized * 0.05f, Color.Lerp(stone, grout, 0.5f));
                    }
                }
        }

        /// <summary>#861 step 2b: a town centre's edge as segments (world x, z).</summary>
        public static List<(Vector2 a, Vector2 b)> FieldEdges(ClearingData c)
        {
            FieldGrid(c, out var o, out int mx, out int mz, out var val);
            var r = new List<(Vector2, Vector2)>();
            var poly = new List<Vector2>(8);
            var onEdge = new List<bool>(8);
            for (int j = 0; j < mz; j++)
                for (int i = 0; i < mx; i++)
                {
                    CellPolygon(o, mx, val, i, j, poly, onEdge);
                    for (int k = 0; k < poly.Count; k++)
                        if (onEdge[k] && onEdge[(k + 1) % poly.Count]) r.Add((poly[k], poly[(k + 1) % poly.Count]));
                }
            return r;
        }

        /// <summary>#861 step 1: a few loose stones on the worn ring just outside the kerb (one per <see cref="LooseEvery"/> of edge, each a
        /// low three-sided cone 1 to 2 cm across, 3 triangles), so the grass meets the paving gradually. Hashed from the outline and
        /// <paramref name="seed"/>: the same every build. A slab lying on another (the plaza's cobbled middle) scatters none; step 2b: nor a square
        /// inside a town centre (only the centre's outer rim gets them).</summary>
        public static void LooseStones(MeshBuilder mb, ClearingData c, Func<float, float, float> ground, Color stone, Color light, int seed,
            IList<ClearingData> others = null, Func<Vector2, bool> blocked = null)
        {
            if (!Drawn(c) || c.lift > 0f) return;
            var keep = mb.M; mb.M = Matrix4x4.identity;
            List<(Vector2 a, Vector2 b)> segs;
            if (c.Fielded) segs = FieldEdges(c);
            else
            {
                segs = new List<(Vector2 a, Vector2 b)>();
                Frame(c, out var a, out var f);
                Vector2 Wxz(Vector2 o) => new(c.centre.x + a.x * o.x + f.x * o.y, c.centre.y + a.y * o.x + f.y * o.y);
                var outline = Outline(c);
                for (int i = 0; i < outline.Count; i++) segs.Add((Wxz(outline[i]), Wxz(outline[(i + 1) % outline.Count])));
            }
            int n = segs.Count;
            if (n == 0) { mb.M = keep; return; }
            var cum = new float[n + 1];
            for (int i = 0; i < n; i++) cum[i + 1] = cum[i] + (segs[i].b - segs[i].a).magnitude;
            float per = cum[n];
            int count = Mathf.Max(4, Mathf.RoundToInt(per / LooseEvery));
            var v = new Vector3[3];
            int i0 = 0;
            for (int s = 0; s < count; s++)
            {
                float at = (s + 0.8f * Land.Hash3(seed, s, 8611)) / count * per;
                while (i0 < n - 1 && cum[i0 + 1] < at) i0++;
                var (s0, s1) = segs[i0];
                float seg = Mathf.Max(1e-5f, cum[i0 + 1] - cum[i0]);
                var edge = Vector2.Lerp(s0, s1, Mathf.Clamp01((at - cum[i0]) / seg));
                // square off the edge, outward (away from the paving), most of them close by the kerb
                var along = s1 - s0;
                var outward = new Vector2(along.y, -along.x);
                outward = outward.sqrMagnitude > 1e-10f ? outward.normalized : Vector2.right;
                if (c.Edge(edge + outward * 0.01f) < c.Edge(edge - outward * 0.01f)) outward = -outward;
                float h2 = Land.Hash3(seed, s, 8612);
                var p = edge + outward * (0.008f + Ring * 0.55f * h2 * h2);
                if (c.Edge(p) < 0.004f || Covered(others, c, p)) continue; // on the paving (a notch), or under another paving
                if (blocked != null && blocked(p)) continue; // #861 step 3: on a paved road
                float size = 0.006f + 0.006f * Land.Hash3(seed, s, 8613), spin = Land.Hash3(seed, s, 8614) * Mathf.PI * 2f;
                float y = ground(p.x, p.y);
                var apex = new Vector3(p.x, y + size * 0.7f, p.y);
                for (int k = 0; k < 3; k++)
                {
                    float t = spin + k * Mathf.PI * 2f / 3f;
                    float qx = p.x + Mathf.Cos(t) * size, qz = p.y + Mathf.Sin(t) * size;
                    v[k] = new Vector3(qx, ground(qx, qz) - 0.002f, qz);
                }
                var col = Color.Lerp(stone, light, Land.Hash3(seed, s, 8615) * 0.6f);
                var inside = new Vector3(p.x, y + size * 0.2f, p.y);
                for (int k = 0; k < 3; k++) mb.TriOut(v[k], v[(k + 1) % 3], apex, inside, col);
            }
            mb.M = keep;
        }

        /// <summary>#861 [est]: the door step's raised landing (its depth, how far it stands over the paving), the farthest a landing reaches out to
        /// meet a square, and how far it tucks under the square's kerb.</summary>
        public const float StepDepth = 0.045f, StepRise = 0.012f, StepReach = 0.4f, StepTuck = 0.02f;

        /// <summary>The paving a door's landing runs to: along <paramref name="front"/> from <paramref name="face"/>, the first stone paving met
        /// within <see cref="StepReach"/> and how far out (its edge); null: none (the landing is the step alone).</summary>
        public static ClearingData StepTarget(IList<ClearingData> pavings, Vector2 face, Vector2 front, out float reach)
        {
            reach = StepDepth;
            if (pavings == null) return null;
            for (float t = 0f; t <= StepReach; t += 0.005f)
            {
                var p = face + front * t;
                foreach (var c in pavings)
                {
                    if (c.kind == ClearingKind.Dirt || !(c.Rect || c.Outlined || c.Fielded) || c.inset) continue;
                    if (c.merged) continue; // its centre's slab draws it (the centre is in the list too)
                    if (c.Edge(p) < -0.004f) { reach = Mathf.Max(StepDepth, t + StepTuck); return c; }
                }
            }
            return null;
        }

        /// <summary>#861 (owner 2026-12-02: "a step at the church door"): a stone landing from the door's face down to its square, in the squares'
        /// stone: a raised step at the sill (<see cref="StepRise"/> over the paving, <see cref="StepDepth"/> deep), then setts on the paving's own
        /// stone grid out to the square's edge and a little under its kerb (it bridges the grass strip the lots' clearance leaves), every vertex on
        /// the ground, a skirt down each side. About 60 triangles.</summary>
        public static int DoorStep(MeshBuilder mb, Vector2 face, Vector2 front, float halfW, Func<float, float, float> ground, IList<ClearingData> pavings, Color stone, Color grout)
        {
            var keep = mb.M; mb.M = Matrix4x4.identity;
            front = front.sqrMagnitude > 1e-8f ? front.normalized : Vector2.down;
            var side = new Vector2(-front.y, front.x);
            var target = StepTarget(pavings, face, front, out float reach);
            Vector2 Gd(Vector2 p) => target != null ? Grid(target, p) : new Vector2(Vector2.Dot(p - face, side) / StoneW, Vector2.Dot(p - face, front) / StoneD);
            int tris = 0;
            var down = Vector3.down * 10f;
            Vector3 W(Vector2 p, float lift) => new(p.x, ground(p.x, p.y) + Top + lift, p.y);
            var kerb = Color.Lerp(stone, grout, 0.5f);
            // a strip from v0 to v1 (out from the face) at a lift, its top in setts, its sides and its open ends skirted down
            void Strip(float v0, float v1, float lift, bool endSkirt)
            {
                int n = Mathf.Max(1, Mathf.CeilToInt((v1 - v0) / 0.03f));
                for (int k = 0; k < n; k++)
                {
                    float a = v0 + (v1 - v0) * k / n, b = v0 + (v1 - v0) * (k + 1) / n;
                    Vector2 l0 = face + front * a - side * halfW, r0 = face + front * a + side * halfW, l1 = face + front * b - side * halfW, r1 = face + front * b + side * halfW;
                    Vector3 L0 = W(l0, lift), R0 = W(r0, lift), L1 = W(l1, lift), R1 = W(r1, lift);
                    var mid = (L0 + R1) * 0.5f;
                    mb.TriPave(L0, R0, R1, Gd(l0), Gd(r0), Gd(r1), mid + down, stone);
                    mb.TriPave(L0, R1, L1, Gd(l0), Gd(r1), Gd(l1), mid + down, stone);
                    var drop = Vector3.down * (Skirt + lift);
                    mb.QuadOut(L0, L1, L1 + drop, L0 + drop, mid + Vector3.up * 0.001f, kerb);
                    mb.QuadOut(R0, R1, R1 + drop, R0 + drop, mid + Vector3.up * 0.001f, kerb);
                    tris += 6;
                }
                if (!endSkirt) return;
                Vector2 le = face + front * v1 - side * halfW, re = face + front * v1 + side * halfW;
                Vector3 LE = W(le, lift), RE = W(re, lift);
                var inner = W(face + front * (v1 - 0.01f), lift);
                mb.QuadOut(LE, RE, RE + Vector3.down * (lift + 0.004f), LE + Vector3.down * (lift + 0.004f), inner, kerb);
                tris += 2;
            }
            Strip(-0.004f, StepDepth, StepRise, true);   // the step at the sill
            if (reach > StepDepth + 0.005f) Strip(StepDepth, reach, 0f, false); // the walk down to the square
            mb.M = keep;
            return tris;
        }

        static bool Covered(IList<ClearingData> pavings, ClearingData self, Vector2 p)
        {
            if (pavings == null) return false;
            foreach (var o in pavings)
            {
                if (o == self || (!o.Rect && !o.Outlined && !o.Fielded)) continue;
                if ((p - o.centre).sqrMagnitude > (o.radius + 0.02f) * (o.radius + 0.02f)) continue;
                if (o.Edge(p) < 0.012f) return true;
            }
            return false;
        }
    }
}
