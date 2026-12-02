using System;
using System.Collections.Generic;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #861 step 3 (decisions.md 2026-12-02, owner): in the town era every road-tier run (<see cref="PathData.paved"/>) is a smooth paved
    /// ribbon built like a square's slab (<see cref="Paving"/>): the same grout base following the terrain, a thin kerb down its sides, and
    /// the same stones (rows across the road, every other row offset half a stone) in the same colours. Trails, paths and every road
    /// outside the town stay earth, painted on the ground as before.
    /// <para>Joints: runs whose ends meet with no third road there are joined into one ribbon (a bend, a tier split); where three or more
    /// meet, each ends flat at the junction and the later ones lie a hair lower with their stones cut a grout's width short of the earlier
    /// ones. A ribbon runs under a square's or the town centre's slab (the sim's curves reach 0.2 u in); its stones fill up to the
    /// square's own stones at an even grout joint (<see cref="StoneGrid"/>), so road and square read as one paving: no gap, no doubled
    /// kerb, no round cap. Over a dug channel the ribbon stops (the town's stone bridge carries the way).</para>
    /// <para>Cost: about 13 triangles per 0.1 u of road (base 4, kerbs 2, stones ~7 per 0.06 u sample); a grown town's ~10 u of road is
    /// about 1,300 to 1,600 triangles, built into the chunk of each ribbon's middle.</para>
    /// </summary>
    public static class PavedRoads
    {
        /// <summary>The ribbon's half-width (the road's painted half-width, <see cref="BoxView.PathWidth"/>).</summary>
        public static float HalfWidth => BoxView.PathWidth(PathTier.Road);
        /// <summary>The base's samples along the road [est]; ends of two runs this close meet; a ribbon lies this much under the squares.</summary>
        public const float Sample = 0.06f, Meet = 0.035f, Under = 0.0015f, Layer = 0.0008f;
        /// <summary>Over the worn ground, the ring the ground fades back to grass over outside the kerb (narrower than a square's).</summary>
        public const float Ring = 0.05f;
        const float Skirt = 0.025f, StoneD = 0.075f, StoneW = 0.1f, Gap = 0.009f;

        public sealed class Ribbon
        {
            public Vector2[] p, n;
            public float[] s;
            public float hw, lift;
            public int depth;
            public Vector2 min, max;
            public bool kerbStart, kerbEnd;
            public readonly List<Ribbon> under = new();
            public readonly List<StoneGrid> over = new();
            public uint hash;
            public float Length => s[s.Length - 1];
            public Vector2 Mid => At(Length * 0.5f, 0f);

            /// <summary>World (x, z) at <paramref name="along"/> the centreline, <paramref name="t"/> across (+ left).</summary>
            public Vector2 At(float along, float t)
            {
                int lo = 0, hi = s.Length - 1;
                along = Mathf.Clamp(along, 0f, s[hi]);
                while (hi - lo > 1) { int m = (lo + hi) >> 1; if (s[m] <= along) lo = m; else hi = m; }
                float seg = s[hi] - s[lo], u = seg > 1e-6f ? (along - s[lo]) / seg : 0f;
                return Vector2.Lerp(p[lo], p[hi], u) + Vector2.Lerp(n[lo], n[hi], u) * t;
            }

            /// <summary>Distance from <paramref name="q"/> to the centreline.</summary>
            public float Dist(Vector2 q)
            {
                float best = float.MaxValue;
                for (int i = 0; i + 1 < p.Length; i++)
                {
                    Vector2 a = p[i], b = p[i + 1];
                    if (q.x < Mathf.Min(a.x, b.x) - hw - 0.05f || q.x > Mathf.Max(a.x, b.x) + hw + 0.05f
                        || q.y < Mathf.Min(a.y, b.y) - hw - 0.05f || q.y > Mathf.Max(a.y, b.y) + hw + 0.05f) continue;
                    var ab = b - a;
                    float t = ab.sqrMagnitude < 1e-10f ? 0f : Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                    best = Mathf.Min(best, (q - a - ab * t).magnitude);
                }
                return best;
            }

            /// <summary>Whether <paramref name="q"/> lies on the ribbon's footprint grown by <paramref name="pad"/> at its sides (its ends are
            /// flat: nothing past them counts).</summary>
            public bool Covers(Vector2 q, float pad)
            {
                if (!Near(q, pad)) return false;
                float reach = hw + pad, best = float.MaxValue;
                bool past = false;
                for (int i = 0; i + 1 < p.Length; i++)
                {
                    Vector2 a = p[i], b = p[i + 1];
                    if (q.x < Mathf.Min(a.x, b.x) - reach || q.x > Mathf.Max(a.x, b.x) + reach || q.y < Mathf.Min(a.y, b.y) - reach || q.y > Mathf.Max(a.y, b.y) + reach) continue;
                    var ab = b - a;
                    float t = ab.sqrMagnitude < 1e-10f ? 0f : Vector2.Dot(q - a, ab) / ab.sqrMagnitude;
                    float d = (q - a - ab * Mathf.Clamp01(t)).sqrMagnitude;
                    if (d < best) { best = d; past = (i == 0 && t < 0f) || (i + 2 == p.Length && t > 1f); }
                }
                return !past && best < reach * reach; // the nearest point of the centreline past a flat end: off the ribbon
            }

            public bool Near(Vector2 q, float pad) => q.x > min.x - pad && q.x < max.x + pad && q.y > min.y - pad && q.y < max.y + pad;
        }

        /// <summary>A drawn square's stones, so a road's stones can stop at an even joint with them (<see cref="Covered"/>): Paving.Build's
        /// laying rule replayed for one point.</summary>
        public sealed class StoneGrid
        {
            public ClearingData c;
            Vector2 a, f;
            float hw, hd, v0;
            int rows;
            bool solid;

            public StoneGrid(ClearingData pv)
            {
                c = pv;
                float r = (pv.Outlined ? 0f : pv.yaw) * Mathf.Deg2Rad;
                a = new(Mathf.Cos(r), -Mathf.Sin(r)); f = new(-Mathf.Sin(r), -Mathf.Cos(r));
                if (pv.Fielded) hw = hd = pv.radius;
                else if (pv.Outlined) { foreach (float x in pv.outlineR) hw = Mathf.Max(hw, x); hd = hw; }
                else { hw = pv.halfW; hd = pv.halfD; }
                rows = Mathf.FloorToInt(2f * hd / StoneD);
                v0 = -rows * StoneD * 0.5f;
                // packed earth, a slab on another, or a centre with the plaza's earth in it: no stone pattern to meet, the slab covers all
                solid = pv.kind == ClearingKind.Dirt || pv.lift > 0f || (pv.insets != null && pv.insets.Count > 0);
            }

            bool Inside(float u, float v)
            {
                var p = c.centre + a * u + f * v;
                if (c.holeR > 0f && (p - c.hole).sqrMagnitude < c.holeR * c.holeR) return false;
                return c.Edge(p) < -Gap;
            }

            /// <summary>Whether <paramref name="p"/> lies under the slab where a road stone may not go: on one of its stones (grown by
            /// <paramref name="pad"/>), or deeper in than its rim band (the statue's bare base, a stone-less middle stay the square's).</summary>
            public bool Covered(Vector2 p, float pad)
            {
                float e = c.Edge(p);
                if (e >= pad) return false;
                if (solid || e < -0.14f) return true;
                var d = p - c.centre;
                float u = Vector2.Dot(d, a), v = Vector2.Dot(d, f);
                int j0 = Mathf.FloorToInt((v - v0) / StoneD);
                for (int j = j0 - 1; j <= j0 + 1; j++)
                {
                    if (j < 0 || j >= rows) continue;
                    float va = v0 + j * StoneD + Gap * 0.5f, vb = v0 + (j + 1) * StoneD - Gap * 0.5f;
                    if (v < va - pad || v > vb + pad) continue;
                    float off = (j & 1) == 0 ? 0f : StoneW * 0.5f, start = -hw - StoneW + off;
                    int k0 = Mathf.FloorToInt((u - start) / StoneW);
                    for (int k = k0 - 1; k <= k0 + 1; k++)
                    {
                        float us = start + k * StoneW;
                        for (int part = 0; part < 3; part++)
                        {
                            if (part > 0 && !c.Fielded) break;
                            float ua = us + (part == 2 ? StoneW * 0.5f : 0f) + Gap * 0.5f, ub = us + (part == 1 ? StoneW * 0.5f : StoneW) - Gap * 0.5f;
                            if (!Inside(ua, va) || !Inside(ub, va) || !Inside(ub, vb) || !Inside(ua, vb)) continue;
                            if (u >= ua - pad && u <= ub + pad) return true;
                            if (part == 0) break; // the whole stone laid: no halves
                        }
                    }
                }
                return false;
            }
        }

        /// <summary>The town's paved roads as ribbons: the paved runs joined where two meet, cut where <paramref name="cut"/> says (a channel),
        /// layered, with the squares over each. <paramref name="pavings"/>: the layout's drawn squares.</summary>
        public static List<Ribbon> Ribbons(List<PathData> paths, IList<ClearingData> pavings, Func<Vector2, bool> cut = null)
        {
            var lines = new List<List<Vector2>>();
            foreach (var path in paths)
                if (path.paved && path.points != null && path.points.Length >= 2) lines.Add(new List<Vector2>(path.points));
            Join(lines);
            var result = new List<Ribbon>();
            if (lines.Count == 0) return result;
            var grids = new List<StoneGrid>();
            if (pavings != null)
                foreach (var pv in pavings)
                    if (!pv.merged && !pv.inset && (pv.Rect || pv.Outlined || pv.Fielded)) grids.Add(new StoneGrid(pv));

            foreach (var line in lines)
            {
                // over a channel the ribbon stops; each piece on its own
                var piece = new List<Vector2>();
                for (int i = 0; i <= line.Count; i++)
                {
                    bool end = i == line.Count || (cut != null && cut(line[i]));
                    if (!end) { piece.Add(line[i]); continue; }
                    if (piece.Count >= 2) { var r = Make(piece); if (r != null) result.Add(r); }
                    piece = new List<Vector2>();
                }
            }

            float hwAll = HalfWidth;
            for (int k = 0; k < result.Count; k++)
            {
                var r = result[k];
                int depth = 0;
                for (int q = 0; q < k; q++)
                {
                    var o = result[q];
                    if (o.max.x < r.min.x - 2f * hwAll || o.min.x > r.max.x + 2f * hwAll || o.max.y < r.min.y - 2f * hwAll || o.min.y > r.max.y + 2f * hwAll) continue;
                    if (!Overlaps(r, o)) continue;
                    r.under.Add(o);
                    depth = Mathf.Max(depth, o.depth + 1);
                }
                r.depth = depth;
                r.lift = -Under - Layer * Mathf.Min(depth, 4);
                foreach (var g in grids)
                {
                    var c = g.c;
                    if (c.centre.x + c.radius + hwAll < r.min.x || c.centre.x - c.radius - hwAll > r.max.x
                        || c.centre.y + c.radius + hwAll < r.min.y || c.centre.y - c.radius - hwAll > r.max.y) continue;
                    r.over.Add(g);
                }
                // an end under a square or another road needs no kerb across it
                r.kerbStart = !EndCovered(r, r.p[0], result);
                r.kerbEnd = !EndCovered(r, r.p[r.p.Length - 1], result);
                uint h = 2166136261u;
                void Mix(uint v) { unchecked { h = (h ^ v) * 16777619u; } }
                void MixF(float v) => Mix((uint)BitConverter.SingleToInt32Bits(v));
                foreach (var q in r.p) { MixF(q.x); MixF(q.y); }
                MixF(r.lift); Mix(r.kerbStart ? 1u : 2u); Mix(r.kerbEnd ? 3u : 4u);
                foreach (var o in r.under) Mix(o.hash);
                foreach (var g in r.over) { MixF(g.c.centre.x); MixF(g.c.centre.y); MixF(g.c.radius); Mix((uint)g.c.kind); MixF(g.c.lift); if (g.c.Fielded) foreach (float v in g.c.field) MixF(v); }
                r.hash = h;
            }
            return result;
        }

        static bool EndCovered(Ribbon r, Vector2 e, List<Ribbon> all)
        {
            foreach (var g in r.over) if (g.c.Edge(e) < 0f) return true;
            foreach (var o in all)
                if (o != r && o.Covers(e, -0.01f)) return true;
            return false;
        }

        static bool Overlaps(Ribbon r, Ribbon o)
        {
            float reach = r.hw + o.hw;
            foreach (var q in r.p) if (o.Near(q, reach) && o.Dist(q) < reach) return true;
            return false;
        }

        /// <summary>Joins runs whose ends meet where no other paved run ends or passes (a bend at a junction of two, a tier split).</summary>
        static void Join(List<List<Vector2>> lines)
        {
            bool joined = true;
            while (joined)
            {
                joined = false;
                for (int a = 0; a < lines.Count && !joined; a++)
                    for (int ea = 0; ea < 2 && !joined; ea++)
                    {
                        var la = lines[a];
                        var pa = ea == 0 ? la[0] : la[la.Count - 1];
                        int hits = 0, b = -1, eb = -1;
                        for (int o = 0; o < lines.Count; o++)
                            for (int e = 0; e < 2; e++)
                            {
                                if (o == a && e == ea) continue;
                                var lo = lines[o];
                                if (((e == 0 ? lo[0] : lo[lo.Count - 1]) - pa).sqrMagnitude < Meet * Meet) { hits++; b = o; eb = e; }
                            }
                        if (hits != 1 || b == a) continue;
                        var lb = lines[b];
                        // a ⟶ end at pa, then b from pa onward
                        var first = new List<Vector2>(la); if (ea == 0) first.Reverse();
                        var second = new List<Vector2>(lb); if (eb == 1) second.Reverse();
                        if ((second[0] - first[first.Count - 1]).sqrMagnitude < 1e-8f) second.RemoveAt(0);
                        first.AddRange(second);
                        lines[a] = first;
                        lines.RemoveAt(b);
                        joined = true;
                    }
            }
        }

        /// <summary>A ribbon from a centreline: resampled about every <see cref="Sample"/>, a mitred normal per point.</summary>
        static Ribbon Make(List<Vector2> line)
        {
            var pts = new List<Vector2> { line[0] };
            float since = 0f;
            for (int i = 1; i < line.Count; i++)
            {
                since += (line[i] - line[i - 1]).magnitude;
                if (since >= Sample || i == line.Count - 1)
                {
                    if ((line[i] - pts[pts.Count - 1]).sqrMagnitude < 1e-6f) continue;
                    pts.Add(line[i]); since = 0f;
                }
            }
            if (pts.Count < 2) return null;
            int n = pts.Count;
            var r = new Ribbon { p = pts.ToArray(), n = new Vector2[n], s = new float[n], hw = HalfWidth };
            r.min = r.max = pts[0];
            for (int i = 0; i < n; i++)
            {
                if (i > 0) r.s[i] = r.s[i - 1] + (pts[i] - pts[i - 1]).magnitude;
                var din = i > 0 ? (pts[i] - pts[i - 1]).normalized : (pts[1] - pts[0]).normalized;
                var dout = i < n - 1 ? (pts[i + 1] - pts[i]).normalized : din;
                var t = (din + dout); t = t.sqrMagnitude > 1e-8f ? t.normalized : dout;
                var nn = new Vector2(-t.y, t.x);
                float cos = Mathf.Max(0.66f, Vector2.Dot(nn, new Vector2(-dout.y, dout.x))); // the mitre, no longer than 1.5×
                r.n[i] = nn / cos;
                r.min = Vector2.Min(r.min, pts[i]); r.max = Vector2.Max(r.max, pts[i]);
            }
            r.min -= Vector2.one * r.hw * 1.5f; r.max += Vector2.one * r.hw * 1.5f;
            return r;
        }

        /// <summary>Builds one ribbon: the base (left, middle and right on the ground at every sample), the kerbs down both sides (and across
        /// an open end), the stones. Returns the triangles added.</summary>
        public static int Build(MeshBuilder mb, Ribbon r, Func<float, float, float> ground, Color stone, Color grout, Color light)
        {
            var keep = mb.M; mb.M = Matrix4x4.identity;
            int t0 = mb.TriangleCount;
            int n = r.p.Length;
            float hw = r.hw, lift = r.lift;
            Vector3 W(Vector2 q, float y) => new(q.x, ground(q.x, q.y) + y + lift, q.y);
            var down = Vector3.down * 10f;
            var L = new Vector3[n]; var C = new Vector3[n]; var R = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                L[i] = W(r.p[i] + r.n[i] * hw, Paving.BaseLift); C[i] = W(r.p[i], Paving.BaseLift); R[i] = W(r.p[i] - r.n[i] * hw, Paving.BaseLift);
            }
            for (int i = 0; i + 1 < n; i++)
            {
                mb.QuadOut(L[i], C[i], C[i + 1], L[i + 1], C[i] + down, grout);
                mb.QuadOut(C[i], R[i], R[i + 1], C[i + 1], C[i] + down, grout);
                // the kerbs: straight down into the ground from each side
                var mid = (C[i] + C[i + 1]) * 0.5f;
                mb.QuadOut(L[i], L[i + 1], L[i + 1] + Vector3.down * Skirt, L[i] + Vector3.down * Skirt, mid, grout);
                mb.QuadOut(R[i], R[i + 1], R[i + 1] + Vector3.down * Skirt, R[i] + Vector3.down * Skirt, mid, grout);
            }
            if (r.kerbStart) mb.QuadOut(L[0], R[0], R[0] + Vector3.down * Skirt, L[0] + Vector3.down * Skirt, C[1], grout);
            if (r.kerbEnd) mb.QuadOut(L[n - 1], R[n - 1], R[n - 1] + Vector3.down * Skirt, L[n - 1] + Vector3.down * Skirt, C[n - 2], grout);

            // the stones: rows along the road, as many across as fit (every other row offset half a stone, halves at the sides); each
            // cut a grout's width short of an earlier road over it, of a square's stones, and of the ribbon's ends
            float half = Gap * 0.5f, len = r.Length;
            bool Ok(float s, float t)
            {
                if (s < half || s > len - half) return false;
                var q = r.At(s, t);
                foreach (var g in r.over) if (g.Covered(q, half)) return false;
                foreach (var o in r.under) if (o.Covers(q, half)) return false;
                return true;
            }
            bool Cut(float t, float paved, float not, out float v)
            {
                float lo = paved, hi = not;
                for (int i = 0; i < 8; i++) { float m = (lo + hi) * 0.5f; if (Ok(m, t)) lo = m; else hi = m; }
                v = lo;
                return true;
            }
            bool Span(float t, float sa, float sb, out float a, out float b)
            {
                a = sa; b = sb;
                bool oa = Ok(sa, t), ob = Ok(sb, t);
                if (oa && ob) return true;
                if (!oa && !ob) return Ok((sa + sb) * 0.5f, t) && Cut(t, (sa + sb) * 0.5f, sa, out a) && Cut(t, (sa + sb) * 0.5f, sb, out b) && b - a > 0.012f;
                if (!oa) Cut(t, sb, sa, out a);
                if (!ob) Cut(t, a, sb, out b);
                return b - a > 0.012f;
            }
            int across = Mathf.Max(2, Mathf.RoundToInt(2f * hw / StoneW));
            float sw = (2f * hw - Gap) / across, u0 = -hw + half;
            int rowsN = Mathf.CeilToInt(len / StoneD);
            for (int j = 0; j < rowsN; j++)
            {
                float sa = j * StoneD + half, sb = (j + 1) * StoneD - half;
                float off = (j & 1) == 0 ? 0f : sw * 0.5f;
                for (int i = -1; i < across; i++)
                {
                    float ua = Mathf.Max(u0, u0 + i * sw + off) + half, ub = Mathf.Min(u0 + across * sw, u0 + (i + 1) * sw + off) - half;
                    if (ub - ua < sw * 0.3f) continue;
                    if (!Span(ua, sa, sb, out float a0, out float b0) || !Span(ub, sa, sb, out float a1, out float b1)) continue;
                    float h = Land.Hash3(i * 31 + 7, j, 863);
                    var col = Color.Lerp(stone, light, h * 0.55f);
                    Vector3 p0 = W(r.At(a0, ua), Paving.Top), p1 = W(r.At(a1, ub), Paving.Top), p2 = W(r.At(b1, ub), Paving.Top), p3 = W(r.At(b0, ua), Paving.Top);
                    mb.QuadOut(p0, p1, p2, p3, (p0 + p2) * 0.5f + down, col);
                }
            }
            mb.M = keep;
            return mb.TriangleCount - t0;
        }
    }
}
