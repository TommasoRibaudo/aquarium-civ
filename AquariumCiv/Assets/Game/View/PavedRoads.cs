using System;
using System.Collections.Generic;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #861 step 3 (decisions.md 2026-12-02, owner): in the town era every road-tier run (<see cref="PathData.paved"/>) is a smooth paved
    /// ribbon built like a square's slab (<see cref="Paving"/>): a base following the terrain at the stones' top, a thin kerb down its sides,
    /// and the squares' stones (rows across the road, every other row offset half a stone) in the same colours. Trails, paths and every road
    /// outside the town stay earth, painted on the ground as before.
    /// <para>#861 tweak (owner, after the roads renders): the stones are setts at the houses' scale (<see cref="Paving.StoneW"/>), painted
    /// by the Stylized shader from each face's stone-grid coordinates (<see cref="MeshBuilder.TriPave"/>), so a road costs its base only.
    /// Bends are rounded (<see cref="Round"/>: an arc on every corner, the inner kerb following). Where three or more runs meet, the
    /// straightest two are one ribbon through the junction and the others end on it under a small patch in its stones (no grout gap).
    /// Where a road enters a square or the town centre its stones stop at a thin threshold across it, past which it wears the square's own
    /// stone grid (no stones clashing at an angle). Pieces that would run under a building are clipped round its footprint, and short stubs
    /// left by that are dropped (the sim's road data is untouched).</para>
    /// <para>Joints: runs whose ends meet with no third road there are joined into one ribbon (a bend, a tier split). A ribbon runs under a
    /// square's or the town centre's slab (the sim's curves reach 0.2 u in). Over a dug channel the ribbon stops (the town's stone bridge
    /// carries the way).</para>
    /// <para>Cost: 8 triangles per sample (base 4, kerbs 4; 0.06 u, closer on a bend), a few more at a threshold or a junction: a grown
    /// town's roads are about 1,000 to 1,500 triangles, built into the chunk of each ribbon's middle.</para>
    /// </summary>
    public static partial class PavedRoads
    {
        /// <summary>The ribbon's half-width (the road's painted half-width, <see cref="BoxView.PathWidth"/>).</summary>
        public static float HalfWidth => BoxView.PathWidth(PathTier.Road);
        /// <summary>The base's samples along the road [est]; ends of two runs this close meet; a ribbon lies this much under the squares.</summary>
        public const float Sample = 0.06f, Meet = 0.035f, Under = 0.0015f, Layer = 0.0008f;
        /// <summary>Over the worn ground, the ring the ground fades back to grass over outside the kerb (narrower than a square's).</summary>
        public const float Ring = 0.05f;
        /// <summary>#861 tweak [est]: a bend's radius (less where its legs are short); a stub shorter than this left by a building is dropped;
        /// the threshold's width.</summary>
        public const float BendR = 0.25f, MinStub = 0.14f, Threshold = 0.012f;
        const float Skirt = 0.025f;

        /// <summary>#861 tweak: a junction's patch: a small polygon in <see cref="on"/>'s stones over the end of a ribbon that ends on it.</summary>
        public sealed class Patch
        {
            public Ribbon on;
            public Vector2[] poly;
        }

        public sealed partial class Ribbon
        {
            public Vector2[] p, n;
            public float[] s;
            public float hw, lift;
            public int depth;
            public Vector2 min, max;
            public bool kerbStart, kerbEnd;
            /// <summary>The end was clipped at a wall or a channel (it stays straight).</summary>
            public bool clipStart, clipEnd;
            /// <summary>#1094: rows of stones at each end that break up into the earth (0: a straight end).</summary>
            public int breakStart, breakEnd, looseStart, looseEnd;
            public readonly List<Ribbon> under = new();
            public readonly List<StoneGrid> over = new();
            public readonly List<Patch> patches = new();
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

            /// <summary>The ribbon's own stone grid at <paramref name="along"/>, <paramref name="t"/> across: a whole number of stones fills
            /// the width, so the joints meet the kerbs.</summary>
            public Vector2 Grid(float along, float t)
            {
                float sw = 2f * hw / Mathf.Max(2, Mathf.RoundToInt(2f * hw / Paving.StoneW));
                return new Vector2((t + hw) / sw, along / Paving.StoneD);
            }

            /// <summary>Where <paramref name="q"/> lies along and across the centreline (from its nearest point).</summary>
            public void Project(Vector2 q, out float along, out float t)
            {
                float best = float.MaxValue;
                along = 0f; t = 0f;
                for (int i = 0; i + 1 < p.Length; i++)
                {
                    Vector2 a = p[i], ab = p[i + 1] - a;
                    float u = ab.sqrMagnitude < 1e-10f ? 0f : Mathf.Clamp01(Vector2.Dot(q - a, ab) / ab.sqrMagnitude);
                    float d = (q - a - ab * u).sqrMagnitude;
                    if (d >= best) continue;
                    best = d;
                    along = s[i] + (s[i + 1] - s[i]) * u;
                    var nn = Vector2.Lerp(n[i], n[i + 1], u);
                    t = Vector2.Dot(q - (a + ab * u), nn) / Mathf.Max(1e-4f, nn.sqrMagnitude);
                }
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

        /// <summary>A drawn square a road runs under: inside it the road wears its stone grid (<see cref="Paving.Grid"/>). Packed earth or a
        /// slab on another is <see cref="solid"/>: the road keeps its own stones under it.</summary>
        public sealed class StoneGrid
        {
            public ClearingData c;
            public bool solid;

            public StoneGrid(ClearingData pv)
            {
                c = pv;
                solid = pv.kind == ClearingKind.Dirt || pv.lift > 0f;
            }
        }

        /// <summary>The town's paved roads as ribbons: the paved runs joined where two meet (the straightest two where more do), rounded at
        /// their bends, cut where <paramref name="cut"/> says (a channel) and clipped where <paramref name="building"/> says (a building's
        /// footprint: a stub shorter than <see cref="MinStub"/> left by that is dropped), layered, with the squares over each.
        /// <paramref name="pavings"/>: the layout's drawn squares.</summary>
        public static List<Ribbon> Ribbons(List<PathData> paths, IList<ClearingData> pavings, Func<Vector2, bool> cut = null,
            Func<Vector2, bool> building = null)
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

            bool Blocked(Vector2 q) => (cut != null && cut(q)) || (building != null && building(q));
            bool ByBuilding(Vector2 q) => building != null && building(q) && !(cut != null && cut(q));
            void Emit(List<Vector2> piece, bool byBuilding, bool clipStart, bool clipEnd)
            {
                if (piece.Count < 2) return;
                var r = Make(piece);
                if (r == null || (byBuilding && r.Length < MinStub)) return; // a stub left by a building: dropped
                r.clipStart = clipStart; r.clipEnd = clipEnd;
                result.Add(r);
            }
            foreach (var raw in lines)
            {
                var line = Densify(Round(Simplify(raw, 0.008f)));
                // over a channel the ribbon stops and round a building it is clipped (at the crossing); each piece on its own
                var piece = new List<Vector2>();
                bool fromBuilding = false, clipped = false;
                for (int i = 0; i < line.Count; i++)
                {
                    if (!Blocked(line[i]))
                    {
                        if (piece.Count == 0 && i > 0)
                        {
                            fromBuilding = ByBuilding(line[i - 1]);
                            clipped = true;
                            var e = Crossing(line[i], line[i - 1], Blocked);
                            if ((e - line[i]).sqrMagnitude > 1e-6f) piece.Add(e);
                        }
                        piece.Add(line[i]);
                        continue;
                    }
                    if (piece.Count > 0)
                    {
                        var e = Crossing(line[i - 1], line[i], Blocked);
                        if ((e - piece[piece.Count - 1]).sqrMagnitude > 1e-6f) piece.Add(e);
                    }
                    Emit(piece, fromBuilding || ByBuilding(line[i]), clipped, true);
                    piece = new List<Vector2>();
                    fromBuilding = clipped = false;
                }
                Emit(piece, fromBuilding, clipped, false);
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
                // an end under a square or another road needs no kerb across it; an end on an earlier road gets a patch in its stones
                r.kerbStart = !EndCovered(r, k, 0, result);
                r.kerbEnd = !EndCovered(r, k, r.p.Length - 1, result);
                r.breakStart = BreakRows(r, 0, result, building, out r.looseStart); r.breakEnd = BreakRows(r, 1, result, building, out r.looseEnd);
                uint h = 2166136261u;
                void Mix(uint v) { unchecked { h = (h ^ v) * 16777619u; } }
                void MixF(float v) => Mix((uint)BitConverter.SingleToInt32Bits(v));
                foreach (var q in r.p) { MixF(q.x); MixF(q.y); }
                MixF(r.lift); Mix(r.kerbStart ? 1u : 2u); Mix(r.kerbEnd ? 3u : 4u);
                Mix((uint)(((r.breakStart * 16 + r.breakEnd) * 16 + r.looseStart) * 16 + r.looseEnd)); Mix((uint)End);
                foreach (var o in r.under) Mix(o.hash);
                foreach (var pt in r.patches) Mix(pt.on.hash);
                foreach (var g in r.over) { MixF(g.c.centre.x); MixF(g.c.centre.y); MixF(g.c.radius); Mix((uint)g.c.kind); MixF(g.c.lift); MixF(g.c.yaw); if (g.c.Fielded) foreach (float v in g.c.field) MixF(v); }
                r.hash = h;
            }
            return result;
        }

        /// <summary>The last point from <paramref name="free"/> toward <paramref name="blocked"/> before <paramref name="isBlocked"/> starts.</summary>
        static Vector2 Crossing(Vector2 free, Vector2 blocked, Func<Vector2, bool> isBlocked)
        {
            float lo = 0f, hi = 1f;
            for (int i = 0; i < 10; i++) { float m = (lo + hi) * 0.5f; if (isBlocked(Vector2.Lerp(free, blocked, m))) hi = m; else lo = m; }
            return Vector2.Lerp(free, blocked, lo);
        }

        static bool EndCovered(Ribbon r, int index, int end, List<Ribbon> all)
        {
            var e = r.p[end];
            foreach (var g in r.over) if (g.c.Edge(e) < 0f) return true;
            for (int q = 0; q < all.Count; q++)
            {
                var o = all[q];
                if (o == r || !o.Covers(e, -0.01f)) continue;
                if (q < index) r.patches.Add(new Patch { on = o, poly = PatchPoly(r, end, o) });
                return true;
            }
            return false;
        }

        /// <summary>#861 tweak: a junction's patch: the convex hull of the end's two corners and <paramref name="o"/>'s cross-sections either
        /// side of where the end lies on it (no grout gap where the runs meet).</summary>
        static Vector2[] PatchPoly(Ribbon r, int end, Ribbon o)
        {
            var e = r.p[end];
            var pts = new List<Vector2> { e + r.n[end] * r.hw, e - r.n[end] * r.hw };
            o.Project(e, out float along, out _);
            foreach (float d in new[] { -r.hw, 0f, r.hw })
            {
                pts.Add(o.At(along + d, o.hw * 0.98f));
                pts.Add(o.At(along + d, -o.hw * 0.98f));
            }
            return Hull(pts);
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        /// <summary>The convex hull (monotone chain), counter-clockwise.</summary>
        static Vector2[] Hull(List<Vector2> pts)
        {
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            var h = new List<Vector2>();
            for (int pass = 0; pass < 2; pass++)
            {
                int start = h.Count;
                for (int i = 0; i < pts.Count; i++)
                {
                    var q = pts[pass == 0 ? i : pts.Count - 1 - i];
                    while (h.Count >= start + 2 && Cross(h[h.Count - 2], h[h.Count - 1], q) <= 0f) h.RemoveAt(h.Count - 1);
                    h.Add(q);
                }
                h.RemoveAt(h.Count - 1);
            }
            return h.ToArray();
        }

        static bool Overlaps(Ribbon r, Ribbon o)
        {
            float reach = r.hw + o.hw;
            foreach (var q in r.p) if (o.Near(q, reach) && o.Dist(q) < reach) return true;
            return false;
        }

        /// <summary>The direction a line leaves its end (<paramref name="e"/> 0 the start, 1 the end), from a point a little way in.</summary>
        static Vector2 Away(List<Vector2> l, int e)
        {
            var a = e == 0 ? l[0] : l[l.Count - 1];
            for (int k = 1; k < l.Count; k++)
            {
                var q = e == 0 ? l[k] : l[l.Count - 1 - k];
                if ((q - a).sqrMagnitude > 0.05f * 0.05f || k == l.Count - 1) return (q - a).normalized;
            }
            return Vector2.right;
        }

        /// <summary>Joins runs whose ends meet: two alone, or where three or more ends meet the straightest two of them (one road through
        /// the junction, the others ending on it).</summary>
        static void Join(List<List<Vector2>> lines)
        {
            bool joined = true;
            var ends = new List<(int line, int end)>();
            while (joined)
            {
                joined = false;
                for (int a = 0; a < lines.Count && !joined; a++)
                    for (int ea = 0; ea < 2 && !joined; ea++)
                    {
                        var la = lines[a];
                        var pa = ea == 0 ? la[0] : la[la.Count - 1];
                        ends.Clear();
                        ends.Add((a, ea));
                        for (int o = 0; o < lines.Count; o++)
                            for (int e = 0; e < 2; e++)
                            {
                                if (o == a && e == ea) continue;
                                var lo = lines[o];
                                if (((e == 0 ? lo[0] : lo[lo.Count - 1]) - pa).sqrMagnitude < Meet * Meet) ends.Add((o, e));
                            }
                        if (ends.Count < 2) continue;
                        // the straightest pair of two different runs (leaving the junction most nearly opposite)
                        int bi = -1, bj = -1;
                        float best = float.MaxValue;
                        for (int i = 0; i < ends.Count; i++)
                            for (int j = i + 1; j < ends.Count; j++)
                            {
                                if (ends[i].line == ends[j].line) continue;
                                float d = Vector2.Dot(Away(lines[ends[i].line], ends[i].end), Away(lines[ends[j].line], ends[j].end));
                                if (d < best) { best = d; bi = i; bj = j; }
                            }
                        if (bi < 0) continue;
                        var (A, EA) = ends[bi];
                        var (B, EB) = ends[bj];
                        var first = new List<Vector2>(lines[A]); if (EA == 0) first.Reverse();
                        var second = new List<Vector2>(lines[B]); if (EB == 1) second.Reverse();
                        if ((second[0] - first[first.Count - 1]).sqrMagnitude < 1e-8f) second.RemoveAt(0);
                        first.AddRange(second);
                        lines[A] = first;
                        lines.RemoveAt(B);
                        joined = true;
                    }
            }
        }

        /// <summary>Drops points within <paramref name="tol"/> of the line through the points kept either side (Douglas-Peucker), so a
        /// corner is one corner, not many small turns.</summary>
        static List<Vector2> Simplify(List<Vector2> line, float tol)
        {
            if (line.Count < 3) return line;
            var keep = new bool[line.Count];
            keep[0] = keep[line.Count - 1] = true;
            var stack = new Stack<(int, int)>();
            stack.Push((0, line.Count - 1));
            while (stack.Count > 0)
            {
                var (a, b) = stack.Pop();
                float worst = 0f;
                int at = -1;
                var ab = line[b] - line[a];
                for (int i = a + 1; i < b; i++)
                {
                    var q = line[i] - line[a];
                    float t = ab.sqrMagnitude < 1e-10f ? 0f : Mathf.Clamp01(Vector2.Dot(q, ab) / ab.sqrMagnitude);
                    float d = (q - ab * t).magnitude;
                    if (d > worst) { worst = d; at = i; }
                }
                if (at < 0 || worst <= tol) continue;
                keep[at] = true;
                stack.Push((a, at)); stack.Push((at, b));
            }
            var r = new List<Vector2>();
            for (int i = 0; i < line.Count; i++) if (keep[i]) r.Add(line[i]);
            return r;
        }

        /// <summary>#861 tweak: every corner turning more than 12° rounded into an arc of about <see cref="BendR"/> (a quadratic curve
        /// through the corner, its legs at most half of each side and 0.4 u, never straying more than the road's half-width), so a bend's outer kerb is round and its inner one follows.</summary>
        static List<Vector2> Round(List<Vector2> line)
        {
            if (line.Count < 3) return line;
            var r = new List<Vector2> { line[0] };
            for (int i = 1; i + 1 < line.Count; i++)
            {
                Vector2 a = line[i - 1], c = line[i], b = line[i + 1];
                float la = (c - a).magnitude, lb = (b - c).magnitude;
                if (la < 1e-5f || lb < 1e-5f) { r.Add(c); continue; }
                Vector2 din = (c - a) / la, dout = (b - c) / lb;
                float turn = Mathf.Acos(Mathf.Clamp(Vector2.Dot(din, dout), -1f, 1f));
                if (turn < 12f * Mathf.Deg2Rad) { r.Add(c); continue; }
                // the curve strays at most leg / 4 x |din - dout| from the corner: no further than the road's half-width (people walk the
                // sim's path, on the paving)
                float leg = Mathf.Min(BendR * Mathf.Tan(Mathf.Min(turn, 2.6f) * 0.5f), la * 0.5f, lb * 0.5f, 0.4f, 3.8f * HalfWidth / Mathf.Max(0.1f, (din - dout).magnitude));
                Vector2 p0 = c - din * leg, p2 = c + dout * leg;
                int segs = Mathf.Clamp(Mathf.CeilToInt(turn / (15f * Mathf.Deg2Rad)), 2, 8);
                for (int k = 0; k <= segs; k++)
                {
                    float t = k / (float)segs, u = 1f - t;
                    r.Add(p0 * (u * u) + c * (2f * u * t) + p2 * (t * t));
                }
            }
            r.Add(line[line.Count - 1]);
            return r;
        }

        /// <summary>A long straight stretch split every <see cref="Sample"/> (the base follows the ground; a building's lot is found on it).</summary>
        static List<Vector2> Densify(List<Vector2> line)
        {
            var dense = new List<Vector2> { line[0] };
            for (int i = 1; i < line.Count; i++)
            {
                int parts = Mathf.Max(1, Mathf.CeilToInt((line[i] - line[i - 1]).magnitude / Sample - 0.01f));
                for (int k = 1; k <= parts; k++) dense.Add(Vector2.Lerp(line[i - 1], line[i], k / (float)parts));
            }
            return dense;
        }

        /// <summary>A ribbon from a centreline: resampled about every <see cref="Sample"/> (closer on a bend), a mitred normal per point.</summary>
        static Ribbon Make(List<Vector2> line)
        {
            var pts = new List<Vector2> { line[0] };
            float since = 0f;
            for (int i = 1; i < line.Count; i++)
            {
                since += (line[i] - line[i - 1]).magnitude;
                bool bend = i + 1 < line.Count && Vector2.Dot((line[i] - line[i - 1]).normalized, (line[i + 1] - line[i]).normalized) < 0.995f;
                if (since >= Sample * 0.9f || i == line.Count - 1 || (bend && since >= Sample * 0.4f))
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

        /// <summary>Which drawn square (not a solid one) a point of the road lies in, or null.</summary>
        static ClearingData SquareAt(Ribbon r, Vector2 q)
        {
            foreach (var g in r.over) if (!g.solid && g.c.Edge(q) < 0f) return g.c;
            return null;
        }

        /// <summary>The square a cross-section of the road has reached (either kerb or its middle inside it), or null.</summary>
        static ClearingData Entered(Ribbon r, float along) =>
            SquareAt(r, r.At(along, 0f)) ?? SquareAt(r, r.At(along, r.hw)) ?? SquareAt(r, r.At(along, -r.hw));

        /// <summary>Builds one ribbon: the base (left, middle and right on the ground at every cross-section, its stones painted by the
        /// shader: the road's own grid, a square's once inside one, a thin threshold between), the kerbs down both sides (and across an open
        /// end), the junction patches on it. Returns the triangles added.</summary>
        public static int Build(MeshBuilder mb, Ribbon r, Func<float, float, float> ground, Color stone, Color grout, Color light)
        {
            var keep = mb.M; mb.M = Matrix4x4.identity;
            int t0 = mb.TriangleCount;
            float hw = r.hw, lift = r.lift;
            Vector3 W(Vector2 q, float y) => new(q.x, ground(q.x, q.y) + y + lift, q.y);
            var down = Vector3.down * 10f;
            var kerb = Color.Lerp(stone, grout, 0.5f);

            // the cross-sections: the samples, and every place the road enters or leaves a square (found to a few mm)
            var at = new List<float>(r.s);
            float from = r.BaseFrom, to = r.BaseTo; // #1094: a broken end's last rows are stones of their own
            if (from > 0f || to < r.Length)
            {
                at.RemoveAll(v => v <= from + 0.004f || v >= to - 0.004f);
                at.Insert(0, from); at.Add(to);
            }
            if (r.over.Count > 0)
            {
                for (int i = 0; i + 1 < r.s.Length; i++)
                {
                    ClearingData a = Entered(r, r.s[i]), b = Entered(r, r.s[i + 1]);
                    if (a == b) continue;
                    float lo = r.s[i], hi = r.s[i + 1];
                    for (int k = 0; k < 9; k++) { float m = (lo + hi) * 0.5f; if (Entered(r, m) == a) lo = m; else hi = m; }
                    at.Add((lo + hi) * 0.5f);
                }
                at.Sort();
            }
            var inSq = new List<ClearingData>(at.Count);
            for (int i = 0; i + 1 < at.Count; i++) inSq.Add(r.over.Count > 0 ? Entered(r, (at[i] + at[i + 1]) * 0.5f) : null);

            for (int i = 0; i + 1 < at.Count; i++)
            {
                float sa = at[i], sb = at[i + 1];
                if (sb - sa < 1e-5f) continue;
                var sq = inSq[i];
                Vector2 G(float along, float t) => sq != null ? Paving.Grid(sq, r.At(along, t)) : r.Grid(along, t);
                Vector3 L0 = W(r.At(sa, hw), Paving.Top), C0 = W(r.At(sa, 0f), Paving.Top), R0 = W(r.At(sa, -hw), Paving.Top);
                Vector3 L1 = W(r.At(sb, hw), Paving.Top), C1 = W(r.At(sb, 0f), Paving.Top), R1 = W(r.At(sb, -hw), Paving.Top);
                var inside = (C0 + C1) * 0.5f + down;
                mb.TriPave(L0, C0, C1, G(sa, hw), G(sa, 0f), G(sb, 0f), inside, stone);
                mb.TriPave(L0, C1, L1, G(sa, hw), G(sb, 0f), G(sb, hw), inside, stone);
                mb.TriPave(C0, R0, R1, G(sa, 0f), G(sa, -hw), G(sb, -hw), inside, stone);
                mb.TriPave(C0, R1, C1, G(sa, 0f), G(sb, -hw), G(sb, 0f), inside, stone);
                // the kerbs: straight down into the ground from each side
                var mid = (C0 + C1) * 0.5f;
                mb.QuadOut(L0, L1, L1 + Vector3.down * Skirt, L0 + Vector3.down * Skirt, mid, kerb);
                mb.QuadOut(R0, R1, R1 + Vector3.down * Skirt, R0 + Vector3.down * Skirt, mid, kerb);
                // the threshold where the road's stones meet a square's: a thin line of kerb stone across the road, a hair proud
                if (i + 1 < inSq.Count && inSq[i + 1] != sq)
                {
                    float h0 = Mathf.Max(0f, sb - Threshold * 0.5f), h1 = Mathf.Min(r.Length, sb + Threshold * 0.5f), y = Paving.Top + 0.0006f;
                    Vector3 a0 = W(r.At(h0, hw), y), b0 = W(r.At(h0, -hw), y), a1 = W(r.At(h1, hw), y), b1 = W(r.At(h1, -hw), y);
                    mb.QuadOut(a0, b0, b1, a1, (a0 + b1) * 0.5f + down, kerb);
                }
            }
            int n = r.p.Length;
            foreach (int e in new[] { 0, n - 1 })
            {
                if (e == 0 ? !r.kerbStart : !r.kerbEnd) continue;
                float edge = e == 0 ? from : to;
                Vector3 l = W(r.At(edge, hw), Paving.Top), rr = W(r.At(edge, -hw), Paving.Top);
                mb.QuadOut(l, rr, rr + Vector3.down * Skirt, l + Vector3.down * Skirt, W(r.At(e == 0 ? edge + 0.05f : edge - 0.05f, 0f), 0f), kerb);
                foreach (var st in EndStones(r, e == 0 ? 0 : 1))
                {
                    Vector3 a = W(st.a, Paving.Top), b = W(st.b, Paving.Top), c = W(st.c, Paving.Top), d = W(st.d, Paving.Top), m = (a + c) * 0.5f;
                    mb.TriPave(a, b, c, st.ga, st.gb, st.gc, m + down, stone);
                    mb.TriPave(a, c, d, st.ga, st.gc, st.gd, m + down, stone);
                    foreach (var (u, v) in new[] { (a, b), (b, c), (c, d), (d, a) })
                        mb.QuadOut(u, v, v + Vector3.down * Skirt, u + Vector3.down * Skirt, m, kerb);
                }
            }

            // the junction patches: in the stones of the road this one ends on, at its height and a hair over it
            foreach (var pt in r.patches)
            {
                var o = pt.on;
                var poly = pt.poly;
                if (poly == null || poly.Length < 3) continue;
                var mid = Vector2.zero;
                foreach (var q in poly) mid += q;
                mid /= poly.Length;
                float y = Paving.Top + o.lift - lift + 0.0003f;
                Vector2 G(Vector2 q) { o.Project(q, out float al, out float t); return o.Grid(al, t); }
                var cm = W(mid, y);
                for (int k = 0; k < poly.Length; k++)
                {
                    Vector2 qa = poly[k], qb = poly[(k + 1) % poly.Length];
                    mb.TriPave(cm, W(qa, y), W(qb, y), G(mid), G(qa), G(qb), cm + down, stone);
                }
            }
            mb.M = keep;
            return mb.TriangleCount - t0;
        }
    }
}
