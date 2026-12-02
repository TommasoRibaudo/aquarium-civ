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
    /// #861 step 2a (decisions.md 2026-12-02: nearby squares joined by paved lanes): a lane (<see cref="ClearingData.lane"/>) is the same slab,
    /// long and narrow, a hair under the squares it joins; its stones fit its width and are cut to follow the squares' edges at a grout's
    /// width (<see cref="LaneStones"/>), so lane and square read as one paving. The worn ring is wider and darker by the kerb, with more stones.
    /// </summary>
    public static class Paving
    {
        /// <summary>The grout's and the stones' height over the ground; people stand on <see cref="Top"/>.</summary>
        public const float BaseLift = 0.01f, Top = 0.015f;
        const float Skirt = 0.025f, StoneD = 0.075f, StoneW = 0.1f, Gap = 0.009f, CornerSegs = 5, Rings = 5;

        /// <summary>#861 step 1: the worn ring outside a square's kerb (BoxView blends the ground toward worn earth over it) and how far apart
        /// its loose stones lie along the edge [est];
        /// step 2a: wider (the owner found the first ring too faint), its stones closer and mostly near the kerb.</summary>
        public const float Ring = 0.11f, LooseEvery = 0.08f;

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

        public static void Build(MeshBuilder mb, ClearingData c, Func<float, float, float> ground, Color stone, Color grout, Color light)
        {
            if (!c.Rect && !c.Outlined) return;
            var keep = mb.M; mb.M = Matrix4x4.identity;
            Frame(c, out var a, out var f);
            Vector2 Wxz(float u, float v) => new(c.centre.x + a.x * u + f.x * v, c.centre.y + a.y * u + f.y * v);
            Vector3 W(float u, float v, float lift)
            {
                var p = Wxz(u, v);
                return new Vector3(p.x, ground(p.x, p.y) + lift + c.lift, p.y);
            }
            var down = Vector3.down * 10f;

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

            // the stones (none on packed earth): rows across the square, every other row offset half a stone; only whole stones inside the outline
            if (c.lane) LaneStones(mb, c, W, Wxz, stone, light);
            else if (c.kind != ClearingKind.Dirt)
            {
                float hw = 0f, hd = 0f;
                foreach (var o in outline) { hw = Mathf.Max(hw, Mathf.Abs(o.x)); hd = Mathf.Max(hd, Mathf.Abs(o.y)); }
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
                    {
                        float ua = u + Gap * 0.5f, ub = u + StoneW - Gap * 0.5f;
                        if (!Inside(ua, va) || !Inside(ub, va) || !Inside(ub, vb) || !Inside(ua, vb)) continue;
                        float h = Land.Hash3(Mathf.RoundToInt(u * 100f), j, 861);
                        var col = Color.Lerp(stone, light, h * 0.55f);
                        Vector3 p0 = W(ua, va, Top), p1 = W(ub, va, Top), p2 = W(ub, vb, Top), p3 = W(ua, vb, Top);
                        mb.QuadOut(p0, p1, p2, p3, (p0 + p2) * 0.5f + down, col);
                    }
                }
            }
            mb.M = keep;
        }

        /// <summary>#861 step 2a: a lane's stones: rows along it, as many stones across as fit its width (every other row offset half a stone,
        /// halves at its sides), each stone cut where a square or the lane's first leg lies over it (<see cref="ClearingData.under"/>): its two
        /// long sides end a grout's width short of that edge, so the stones run up to the square's own at an even joint.</summary>
        static void LaneStones(MeshBuilder mb, ClearingData c, Func<float, float, float, Vector3> W, Func<float, float, Vector2> Wxz, Color stone, Color light)
        {
            float hw = c.halfW, hd = c.halfD, half = Gap * 0.5f;
            bool Ok(float u, float v)
            {
                var p = Wxz(u, v);
                if (c.Edge(p) > -half) return false;
                if (c.under != null) foreach (var o in c.under) if (o.Edge(p) < half) return false;
                return true;
            }
            // along one long side of a stone: where on [va, vb] its paved stretch starts and ends (the squares lie over the lane's ends)
            bool Span(float u, float va, float vb, out float a, out float b)
            {
                a = va; b = vb;
                bool oa = Ok(u, va), ob = Ok(u, vb);
                if (!oa && !ob) return Ok(u, (va + vb) * 0.5f) && Cut(u, (va + vb) * 0.5f, va, out a) && Cut(u, (va + vb) * 0.5f, vb, out b);
                if (!oa && !Cut(u, vb, va, out a)) return false;
                if (!ob && !Cut(u, a, vb, out b)) return false;
                return b - a > 0.012f;
            }
            // from a paved v toward an unpaved one: the last paved v
            bool Cut(float u, float paved, float not, out float v)
            {
                float lo = paved, hi = not;
                for (int i = 0; i < 10; i++) { float m = (lo + hi) * 0.5f; if (Ok(u, m)) lo = m; else hi = m; }
                v = lo;
                return true;
            }
            int across = Mathf.Max(2, Mathf.RoundToInt(2f * hw / StoneW));
            float sw = (2f * hw - Gap) / across, u0 = -hw + half;
            int rows = Mathf.CeilToInt(2f * hd / StoneD);
            float v0 = -rows * StoneD * 0.5f;
            var down = Vector3.down * 10f;
            for (int j = 0; j < rows; j++)
            {
                float va = v0 + j * StoneD + half, vb = v0 + (j + 1) * StoneD - half;
                float off = (j & 1) == 0 ? 0f : sw * 0.5f;
                for (int i = -1; i < across; i++)
                {
                    float ua = Mathf.Max(u0, u0 + i * sw + off) + half, ub = Mathf.Min(u0 + across * sw, u0 + (i + 1) * sw + off) - half;
                    if (ub - ua < sw * 0.3f) continue;
                    if (!Span(ua, va, vb, out float a0, out float b0) || !Span(ub, va, vb, out float a1, out float b1)) continue;
                    float h = Land.Hash3(i * 31 + 7, j, 862);
                    var col = Color.Lerp(stone, light, h * 0.55f);
                    Vector3 p0 = W(ua, a0, Top), p1 = W(ub, a1, Top), p2 = W(ub, b1, Top), p3 = W(ua, b0, Top);
                    mb.QuadOut(p0, p1, p2, p3, (p0 + p2) * 0.5f + down, col);
                }
            }
        }

        /// <summary>#861 step 1: a few loose stones on the worn ring just outside the kerb (one per <see cref="LooseEvery"/> of edge, each a
        /// low three-sided cone 1 to 2 cm across, 3 triangles), so the grass meets the paving gradually. Hashed from the outline and
        /// <paramref name="seed"/>: the same every build. A slab lying on another (the plaza's cobbled middle) scatters none.</summary>
        public static void LooseStones(MeshBuilder mb, ClearingData c, Func<float, float, float> ground, Color stone, Color light, int seed,
            IList<ClearingData> others = null)
        {
            if ((!c.Rect && !c.Outlined) || c.lift > 0f) return;
            var keep = mb.M; mb.M = Matrix4x4.identity;
            Frame(c, out var a, out var f);
            Vector2 Wxz(Vector2 o) => new(c.centre.x + a.x * o.x + f.x * o.y, c.centre.y + a.y * o.x + f.y * o.y);
            var outline = Outline(c);
            int n = outline.Count;
            var cum = new float[n + 1];
            for (int i = 0; i < n; i++) cum[i + 1] = cum[i] + (outline[(i + 1) % n] - outline[i]).magnitude;
            float per = cum[n];
            int count = Mathf.Max(4, Mathf.RoundToInt(per / LooseEvery));
            var v = new Vector3[3];
            for (int s = 0; s < count; s++)
            {
                float at = (s + 0.8f * Land.Hash3(seed, s, 8611)) / count * per;
                int i = 0;
                while (i < n - 1 && cum[i + 1] < at) i++;
                Vector2 o0 = outline[i], o1 = outline[(i + 1) % n];
                float seg = Mathf.Max(1e-5f, cum[i + 1] - cum[i]);
                var edge = Wxz(Vector2.Lerp(o0, o1, (at - cum[i]) / seg));
                // step 2a: square off the edge (a lane's long side is not radial), most of them close by the kerb
                var along = Wxz(o1) - Wxz(o0);
                var outward = new Vector2(along.y, -along.x);
                if (Vector2.Dot(outward, edge - c.centre) < 0f) outward = -outward;
                outward = outward.sqrMagnitude > 1e-10f ? outward.normalized : Vector2.right;
                float h2 = Land.Hash3(seed, s, 8612);
                var p = edge + outward * (0.008f + Ring * 0.55f * h2 * h2);
                if (Covered(others, c, p)) continue; // under another paving (a lane's end under its square, a square's stone on a lane)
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
                if (o == self || (!o.Rect && !o.Outlined)) continue;
                if ((p - o.centre).sqrMagnitude > (o.radius + 0.02f) * (o.radius + 0.02f)) continue;
                if (o.Edge(p) < 0.012f) return true;
            }
            return false;
        }
    }
}
