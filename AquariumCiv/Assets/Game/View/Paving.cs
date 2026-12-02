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
        const float Skirt = 0.025f, StoneD = 0.075f, StoneW = 0.1f, Gap = 0.009f, CornerSegs = 5, Rings = 5;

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

        /// <summary>Builds the slab. <paramref name="earth"/>: a town centre's plaza floor colour (default: the grout's).</summary>
        public static void Build(MeshBuilder mb, ClearingData c, Func<float, float, float> ground, Color stone, Color grout, Color light, Color? earth = null)
        {
            if (!Drawn(c)) return;
            var keep = mb.M; mb.M = Matrix4x4.identity;
            Frame(c, out var a, out var f);
            Vector2 Wxz(float u, float v) => new(c.centre.x + a.x * u + f.x * v, c.centre.y + a.y * u + f.y * v);
            Vector3 W(float u, float v, float lift)
            {
                var p = Wxz(u, v);
                return new Vector3(p.x, ground(p.x, p.y) + lift + c.lift, p.y);
            }
            var down = Vector3.down * 10f;
            float hw = 0f, hd = 0f;

            if (c.Fielded)
            {
                FieldSlab(mb, c, ground, grout, earth ?? grout);
                hw = hd = c.radius;
            }
            else
            {
                var outline = Outline(c);
                int n = outline.Count;
                // the base: rings of the outline scaled in, each vertex on the ground
                Vector3 centre = W(0f, 0f, BaseLift);
                for (int i = 0; i < n; i++)
                {
                    Vector2 o0 = outline[i], o1 = outline[(i + 1) % n];
                    Vector3 In(Vector2 o, int ring) { float s = ring / (float)Rings; return W(o.x * s, o.y * s, BaseLift); }
                    mb.TriOut(centre, In(o0, 1), In(o1, 1), centre + down, grout);
                    for (int ring = 1; ring < Rings; ring++)
                        mb.QuadOut(In(o0, ring), In(o0, ring + 1), In(o1, ring + 1), In(o1, ring), centre + down, grout);
                    // the kerb: straight down into the ground from the edge
                    Vector3 e0 = W(o0.x, o0.y, BaseLift), e1 = W(o1.x, o1.y, BaseLift);
                    var mid = (e0 + e1) * 0.5f; var inward = centre - mid; inward.y = 0f;
                    mb.QuadOut(e0, e1, e1 + Vector3.down * Skirt, e0 + Vector3.down * Skirt, mid + inward.normalized * 0.05f, grout);
                }
                foreach (var o in outline) { hw = Mathf.Max(hw, Mathf.Abs(o.x)); hd = Mathf.Max(hd, Mathf.Abs(o.y)); }
            }

            // the stones (none on packed earth): rows across the square, every other row offset half a stone; only whole stones inside the outline
            if (c.kind != ClearingKind.Dirt)
            {
                bool Inside(float u, float v)
                {
                    var p = Wxz(u, v);
                    if (c.holeR > 0f && (p - c.hole).sqrMagnitude < c.holeR * c.holeR) return false;
                    return c.Edge(p) < -Gap;
                }
                int rows = Mathf.FloorToInt(2f * hd / StoneD);
                float v0 = -rows * StoneD * 0.5f;
                for (int j = 0; j < rows; j++)
                {
                    float va = v0 + j * StoneD + Gap * 0.5f, vb = v0 + (j + 1) * StoneD - Gap * 0.5f;
                    float off = (j & 1) == 0 ? 0f : StoneW * 0.5f;
                    for (float u = -hw - StoneW + off; u < hw; u += StoneW)
                    for (int part = 0; part < 3; part++)
                    {
                        // the whole stone; in a town centre, where it doesn't fit (a narrow stretch, the edge), either half of it
                        if (part > 0 && !c.Fielded) break;
                        float ua = u + (part == 2 ? StoneW * 0.5f : 0f) + Gap * 0.5f, ub = u + (part == 1 ? StoneW * 0.5f : StoneW) - Gap * 0.5f;
                        if (!Inside(ua, va) || !Inside(ub, va) || !Inside(ub, vb) || !Inside(ua, vb)) continue;
                        if (part == 0) part = 3; // the whole stone laid: no halves
                        float h = Land.Hash3(Mathf.RoundToInt(u * 100f) + (part == 2 ? 5 : 0), j, 861);
                        var col = Color.Lerp(stone, light, h * 0.55f);
                        if (c.insets != null && c.insets.Count > 0)
                        {
                            // step 2b: the stones thin out toward the plaza's earth floor, the last ones dusted with its earth (no kerb between)
                            float d = InsetEdge(c, Wxz((ua + ub) * 0.5f, (va + vb) * 0.5f));
                            if (d < Soft)
                            {
                                float t = Mathf.Clamp01(d / Soft), keepIt = Land.Hash3(Mathf.RoundToInt(u * 100f), j, 8631);
                                if (d < 0.012f || keepIt > t * 1.15f) continue;
                                col = Color.Lerp(col, earth ?? grout, (1f - t) * 0.45f);
                            }
                        }
                        Vector3 p0 = W(ua, va, Top), p1 = W(ub, va, Top), p2 = W(ub, vb, Top), p3 = W(ua, vb, Top);
                        mb.QuadOut(p0, p1, p2, p3, (p0 + p2) * 0.5f + down, col);
                    }
                }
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
        static void FieldSlab(MeshBuilder mb, ClearingData c, Func<float, float, float> ground, Color grout, Color earth)
        {
            FieldGrid(c, out var o, out int mx, out int mz, out var val);
            Vector3 P(Vector2 p) => new(p.x, ground(p.x, p.y) + BaseLift + c.lift, p.y);
            var poly = new List<Vector2>(8);
            var onEdge = new List<bool>(8);
            var down = Vector3.down * 10f;
            bool insets = c.insets != null && c.insets.Count > 0;
            for (int j = 0; j < mz; j++)
                for (int i = 0; i < mx; i++)
                {
                    CellPolygon(o, mx, val, i, j, poly, onEdge);
                    int n = poly.Count;
                    if (n < 3) continue;
                    var mid = Vector2.zero;
                    foreach (var q in poly) mid += q;
                    mid /= n;
                    var col = grout;
                    if (insets)
                    {
                        float d = InsetEdge(c, mid) + 0.025f * (Land.Hash3(i, j, 8632) - 0.5f);
                        if (d < Soft * 0.5f) col = Color.Lerp(earth, grout, Mathf.Clamp01(d / (Soft * 0.5f)) * 0.7f);
                    }
                    var p0 = P(poly[0]);
                    for (int k = 1; k + 1 < n; k++) mb.TriOut(p0, P(poly[k]), P(poly[k + 1]), P(mid) + down, col);
                    // the kerb: from each stretch of the edge through this cell, straight down into the ground
                    var inside = P(mid);
                    for (int k = 0; k < n; k++)
                    {
                        if (!onEdge[k] || !onEdge[(k + 1) % n]) continue;
                        Vector3 e0 = P(poly[k]), e1 = P(poly[(k + 1) % n]);
                        var m = (e0 + e1) * 0.5f; var inward = inside - m; inward.y = 0f;
                        if (inward.sqrMagnitude < 1e-10f) continue;
                        mb.QuadOut(e0, e1, e1 + Vector3.down * Skirt, e0 + Vector3.down * Skirt, m + inward.normalized * 0.05f, grout);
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
