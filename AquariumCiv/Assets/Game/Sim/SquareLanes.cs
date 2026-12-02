using System;
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim
{
    /// <summary>#861 step 2a (decisions.md 2026-12-02: nearby squares joined by paved lanes into one centre): a short paved lane between two
    /// squares whose facing edges lie within <see cref="SquareLanes.Near"/>. Its centreline runs from a point tucked
    /// <see cref="tuckA"/> inside the first square to one tucked inside the second, straight or with one bend; <see cref="cells"/> are the
    /// open cells it covers (<see cref="SiteMap.lane"/>). Derived from the lots each refresh, never saved.</summary>
    public sealed class SquareLane
    {
        /// <summary>The squares it joins (<see cref="SquareLanes.Town"/>, <see cref="SquareLanes.Church"/>, <see cref="SquareLanes.Plaza"/>).</summary>
        public int a, b;
        /// <summary>The centreline's points (2 or 3), from inside square <see cref="a"/> to inside square <see cref="b"/>.</summary>
        public float[] x, z;
        public float width;
        /// <summary>How far each end reaches in past the square's edge (the lane's end lies under the square's paving).</summary>
        public float tuckA, tuckB;
        public readonly List<int> cells = new List<int>();
        /// <summary>Its length edge to edge (without the ends under the squares).</summary>
        public float bare;
        /// <summary>People walk it from one square into the other (<see cref="SquareLanes"/>: a lane always is; only a bridge no longer than
        /// <see cref="SquareLanes.Bridge"/> between two squares that all but touch may meet the back of a plaza's stall counter).</summary>
        public bool walked;
        public int Segments => x.Length - 1;

        /// <summary>Segment <paramref name="k"/> as a lot-style rectangle: its centre, its yaw (degrees, the lot's local z along the segment,
        /// as <see cref="SiteMap.RectGap(float,float,float,float,float,float,float,float,float,float)"/> reads it), <see cref="width"/> across and
        /// <paramref name="length"/> along. At a bend both segments run on half a width past the corner, so they cover it.</summary>
        public void Segment(int k, out float cx, out float cz, out float yaw, out float length)
        {
            float ax = x[k], az = z[k], bx = x[k + 1], bz = z[k + 1];
            float dx = bx - ax, dz = bz - az, l = MathF.Sqrt(dx * dx + dz * dz) + 1e-6f, ux = dx / l, uz = dz / l;
            float h = width * 0.5f;
            if (k > 0) { ax -= ux * h; az -= uz * h; }
            if (k + 1 < Segments) { bx += ux * h; bz += uz * h; }
            cx = (ax + bx) * 0.5f; cz = (az + bz) * 0.5f;
            length = MathF.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));
            yaw = MathF.Atan2(ux, uz) * (180f / MathF.PI);
        }
    }

    /// <summary>
    /// #861 step 2a (decisions.md 2026-12-02, owner looking at the step-1 renders of seed 7, where the church square, the plaza and the town
    /// square nearly touch): nearby squares are joined into one connected town centre. For each pair of the town's squares (the town square's
    /// outline <see cref="TownSquare.Outline"/>, the plaza, the church square: a town's, as the view draws them) whose nearest edges lie within
    /// <see cref="Near"/>, a paved lane <see cref="Width"/> wide runs between their facing edges, straight or with one bend, over free ground
    /// only: never through a lot (homes, fields, the church and hall), a yard, the commons, the thicket or a thing's ground, rock or water,
    /// and <see cref="LotGap"/> clear of every lot. No clear way, no lane (the roads still join them). Squares farther apart keep their roads.
    /// Pure and deterministic: the same lots give the same lanes (Settlement.RefreshSquares derives them on load and every wear pass).
    /// </summary>
    public static class SquareLanes
    {
        public const int Town = 0, Church = 1, Plaza = 2;
        /// <summary>[est, tuned on seeds 7 and 11] the gap between two squares' edges under which they are joined; the lane's width; the clear
        /// ground kept to each side of it; how far at most a lane's end reaches in under a square's edge.</summary>
        public const float Near = 0.6f, Width = 0.18f, MinWidth = 0.12f, LotGap = 0.01f, MaxTuck = 0.3f;
        /// <summary>The church square's and the plaza's rounded corners as the view draws them (SimLayout).</summary>
        /// <summary>A lane no longer than this (edge to edge) is a bridge between two squares that all but touch.</summary>
        public const float Bridge = 0.1f;
        public const float ChurchCorner = 0.08f, PlazaCorner = 0.04f;
        /// <summary>A lane's bend costs this much length when the ways are ranked (a straight lane is preferred).</summary>
        const float BendCost = 0.12f, SkewCost = 0.25f, Step = 0.02f;

        /// <summary>One square's shape: a lot's rounded rectangle or the town square's star outline, with its signed edge distance.</summary>
        sealed class Shape
        {
            public int id;
            public Lot lot;            // null for the town square
            public float cx, cz, yaw, hw, hd, corner;
            public float[] radii;      // the town square's outline (first along +x, toward +z)
            public readonly List<(float x, float z, float nx, float nz)> rim = new List<(float, float, float, float)>();

            public float Edge(float x, float z)
            {
                float dx = x - cx, dz = z - cz;
                if (radii != null)
                {
                    int n = radii.Length;
                    float a = MathF.Atan2(dz, dx), t = a / (2f * MathF.PI) * n;
                    t -= MathF.Floor(t / n) * n;
                    int k = (int)t % n;
                    float f = t - MathF.Floor(t);
                    return MathF.Sqrt(dx * dx + dz * dz) - (radii[k] + (radii[(k + 1) % n] - radii[k]) * f);
                }
                float r = yaw * (MathF.PI / 180f), cs = MathF.Cos(r), sn = MathF.Sin(r);
                float qx = MathF.Abs(dx * cs - dz * sn) - (hw - corner), qz = MathF.Abs(dx * sn + dz * cs) - (hd - corner);
                float ox = MathF.Max(qx, 0f), oz = MathF.Max(qz, 0f);
                return MathF.Sqrt(ox * ox + oz * oz) + MathF.Min(MathF.Max(qx, qz), 0f) - corner;
            }

            /// <summary>Points round the edge about <see cref="Step"/> apart, each with its outward normal (the edge distance's gradient).</summary>
            public void BuildRim()
            {
                rim.Clear();
                var pts = new List<(float x, float z)>();
                if (radii != null)
                {
                    int n = radii.Length;
                    for (int k = 0; k < n; k++)
                    {
                        float a0 = k * 2f * MathF.PI / n, a1 = (k + 1) * 2f * MathF.PI / n;
                        float x0 = cx + MathF.Cos(a0) * radii[k], z0 = cz + MathF.Sin(a0) * radii[k];
                        float x1 = cx + MathF.Cos(a1) * radii[(k + 1) % n], z1 = cz + MathF.Sin(a1) * radii[(k + 1) % n];
                        int s = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)) / Step));
                        for (int i = 0; i < s; i++) pts.Add((x0 + (x1 - x0) * i / s, z0 + (z1 - z0) * i / s));
                    }
                }
                else
                {
                    float r = yaw * (MathF.PI / 180f), cs = MathF.Cos(r), sn = MathF.Sin(r);
                    // local (u across, v along the lot's z) → world: u along (cs, −sn), v along (sn, cs)
                    (float, float) W(float u, float v) => (cx + u * cs + v * sn, cz - u * sn + v * cs);
                    float k = corner, ex = hw - k, ez = hd - k;
                    (float u, float v, float a)[] cs4 = { (ex, ez, 0f), (-ex, ez, 0.5f), (-ex, -ez, 1f), (ex, -ez, 1.5f) };
                    for (int q = 0; q < 4; q++)
                    {
                        var (u0, v0, a) = cs4[q];
                        for (int i = 0; i < 4; i++)
                        {
                            float t = (a + i / 8f) * MathF.PI;
                            pts.Add(W(u0 + MathF.Cos(t) * k, v0 + MathF.Sin(t) * k));
                        }
                        // the straight side to the next corner
                        var (u1, v1, a1) = cs4[(q + 1) % 4];
                        float t1 = a1 * MathF.PI;
                        float su = u0 + MathF.Cos((a + 0.5f) * MathF.PI) * k, sv = v0 + MathF.Sin((a + 0.5f) * MathF.PI) * k;
                        float eu = u1 + MathF.Cos(t1) * k, ev = v1 + MathF.Sin(t1) * k;
                        float len = MathF.Sqrt((eu - su) * (eu - su) + (ev - sv) * (ev - sv));
                        int s = Math.Max(1, (int)MathF.Ceiling(len / Step));
                        for (int i = 0; i < s; i++) pts.Add(W(su + (eu - su) * i / s, sv + (ev - sv) * i / s));
                    }
                }
                const float e = 0.004f;
                foreach (var (x, z) in pts)
                {
                    float gx = Edge(x + e, z) - Edge(x - e, z), gz = Edge(x, z + e) - Edge(x, z - e), l = MathF.Sqrt(gx * gx + gz * gz);
                    if (l < 1e-6f) continue;
                    rim.Add((x, z, gx / l, gz / l));
                }
            }
        }

        /// <summary>The town's lanes (none before the town: the town square and the plaza are a town's). <paramref name="population"/> sizes the
        /// town square (<see cref="TownSquare.Outline"/>).</summary>
        public static void Compute(Settlement st, Era era, int population, List<SquareLane> into, System.Text.StringBuilder log = null)
        {
            into.Clear();
            var shapes = Shapes(st, era, population);
            if (shapes.Count < 2) return;
            var plaza = st.Plaza();
            var lots = new List<Lot>();
            foreach (var l in st.Lots)
                if (!l.retired && !Settlement.IsSquareLot(l.id) && l.kind != LotKind.Camp) lots.Add(l);
            for (int i = 0; i < shapes.Count; i++)
                for (int j = i + 1; j < shapes.Count; j++)
                {
                    var lane = Join(st, shapes, shapes[i], shapes[j], lots, plaza, log);
                    if (lane != null) into.Add(lane);
                }
        }

        static List<Shape> Shapes(Settlement st, Era era, int population)
        {
            var shapes = new List<Shape>();
            if (st == null || era != Era.Town) return shapes;
            shapes.Add(new Shape { id = Town, cx = st.Map.greenX, cz = st.Map.greenZ, radii = TownSquare.Outline(st, population) });
            var church = st.ChurchSquare();
            if (church != null) shapes.Add(new Shape { id = Church, lot = church, cx = church.x, cz = church.z, yaw = church.yaw, hw = church.w * 0.5f, hd = church.d * 0.5f, corner = ChurchCorner });
            var plaza = st.Plaza();
            if (plaza != null) shapes.Add(new Shape { id = Plaza, lot = plaza, cx = plaza.x, cz = plaza.z, yaw = plaza.yaw, hw = plaza.w * 0.5f, hd = plaza.d * 0.5f, corner = PlazaCorner });
            foreach (var s in shapes) s.BuildRim();
            return shapes;
        }

        /// <summary>Tests and the probe: every pair of the town's squares with the gap between their edges (negative where they overlap).</summary>
        public static List<(int a, int b, float gap)> Gaps(Settlement st, Era era, int population)
        {
            var r = new List<(int, int, float)>();
            var shapes = Shapes(st, era, population);
            for (int i = 0; i < shapes.Count; i++)
                for (int j = i + 1; j < shapes.Count; j++) r.Add((shapes[i].id, shapes[j].id, Gap(shapes[i], shapes[j])));
            return r;
        }

        /// <summary>Tests: is a point under one of the town's squares (their outlines as the view draws them)?</summary>
        public static Func<float, float, bool> UnderASquare(Settlement st, Era era, int population)
        {
            var shapes = Shapes(st, era, population);
            return (x, z) =>
            {
                foreach (var s in shapes) if (s.Edge(x, z) < 0f) return true;
                return false;
            };
        }

        /// <summary>The nearest gap between two squares' edges (negative where they overlap).</summary>
        static float Gap(Shape A, Shape B)
        {
            float g = float.MaxValue;
            foreach (var p in A.rim) g = MathF.Min(g, B.Edge(p.x, p.z));
            foreach (var p in B.rim) g = MathF.Min(g, A.Edge(p.x, p.z));
            return g;
        }

        static string Name(int id) => id == Town ? "town square" : id == Church ? "church square" : "plaza";

        sealed class Way { public float[] x, z; public float score; public int order; }

        static SquareLane Join(Settlement st, List<Shape> shapes, Shape A, Shape B, List<Lot> lots, Lot plaza, System.Text.StringBuilder log)
        {
            float gap = Gap(A, B);
            log?.Append($"{Name(A.id)}-{Name(B.id)}: gap {gap:0.00}");
            if (gap > Near || gap < 0.03f) { log?.Append(gap > Near ? " far apart\n" : " touching\n"); return null; } // far apart: the roads join them; touching: one paving already
            var ways = new List<Way>();
            int order = 0;
            foreach (var pa in A.rim)
            {
                if (B.Edge(pa.x, pa.z) > gap + 0.35f) continue;
                // straight across: square out of A's edge, toward the nearest point of B's edge, or square into B's edge there
                var pn = Nearest(B, pa.x, pa.z);
                float nx = pn.x - pa.x, nz = pn.z - pa.z, nl = MathF.Sqrt(nx * nx + nz * nz);
                for (int dir = 0; dir < 3; dir++)
                {
                    float ux, uz;
                    if (dir == 0) { ux = pa.nx; uz = pa.nz; }
                    else if (dir == 1) { if (nl < 0.06f) continue; ux = nx / nl; uz = nz / nl; }
                    else { ux = -pn.nx; uz = -pn.nz; }
                    if (!Cross(B, pa.x, pa.z, ux, uz, gap + 0.45f, out float l)) continue;
                    float bx = pa.x + ux * l, bz = pa.z + uz * l;
                    float skew = (1f - MathF.Max(0f, ux * pa.nx + uz * pa.nz)) + (1f - MathF.Max(0f, -(ux * pn.nx + uz * pn.nz)));
                    ways.Add(new Way { x = new[] { pa.x, bx }, z = new[] { pa.z, bz }, score = l + SkewCost * skew, order = order++ });
                }
                // out square from A's edge, then one turn to B
                for (int s = 1; s <= 4; s++)
                {
                    float run = 0.08f * s, qx = pa.x + pa.nx * run, qz = pa.z + pa.nz * run;
                    if (A.Edge(qx, qz) < run * 0.7f) continue; // the normal turns back over A (a corner)
                    var pc = Nearest(B, qx, qz);
                    float ex = pc.x - qx, ez = pc.z - qz, m = MathF.Sqrt(ex * ex + ez * ez);
                    if (m < MinWidth) continue;
                    float vx = ex / m, vz = ez / m, turn = vx * pa.nx + vz * pa.nz;
                    if (turn > 0.95f || turn < -0.2f) continue; // straight on (the straight way covers it) or doubling back
                    float skew = 1f - MathF.Max(0f, -(vx * pc.nx + vz * pc.nz));
                    ways.Add(new Way { x = new[] { pa.x, qx, pc.x }, z = new[] { pa.z, qz, pc.z }, score = run + m + BendCost + SkewCost * skew, order = order++ });
                }
            }
            ways.Sort((p, q) => { int c = p.score.CompareTo(q.score); return c != 0 ? c : p.order.CompareTo(q.order); });
            var whys = log != null ? new Dictionary<string, int>() : null;
            // the full width first; where no full-width way is clear, a narrower one (a gap between two houses)
            foreach (float width in new[] { Width, MinWidth })
            {
                int tried = 0;
                foreach (var w in ways)
                {
                    if (++tried > 400) break;
                    var lane = Fit(st, shapes, A, B, w, width, lots, plaza, out string why);
                    if (lane != null) { log?.Append($" lane {width:0.00} wide ({lane.Segments} segment(s), {lane.cells.Count} cells) after {tried - 1} refused\n"); return lane; }
                    if (whys != null) whys[why] = whys.TryGetValue(why, out int k) ? k + 1 : 1;
                }
            }
            if (log != null) { log.Append($" no clear way ({ways.Count} ways:"); foreach (var kv in whys) log.Append($" {kv.Key} {kv.Value}"); log.Append(")\n"); }
            return null;
        }

        /// <summary>From (<paramref name="x"/>, <paramref name="z"/>) along (<paramref name="ux"/>, <paramref name="uz"/>): how far to B's edge,
        /// within <paramref name="max"/>.</summary>
        static bool Cross(Shape B, float x, float z, float ux, float uz, float max, out float l)
        {
            for (l = 0.01f; l <= max; l += 0.005f)
                if (B.Edge(x + ux * l, z + uz * l) <= 0f) return true;
            return false;
        }

        static (float x, float z, float nx, float nz) Nearest(Shape B, float x, float z)
        {
            var best = B.rim[0]; float bd = float.MaxValue;
            foreach (var p in B.rim)
            {
                float d = (p.x - x) * (p.x - x) + (p.z - z) * (p.z - z);
                if (d < bd) { bd = d; best = p; }
            }
            return best;
        }

        /// <summary>The way as a lane, its ends tucked under both squares, if it runs on free ground; else null.</summary>
        static SquareLane Fit(Settlement st, List<Shape> shapes, Shape A, Shape B, Way w, float Width, List<Lot> lots, Lot plaza, out string why)
        {
            why = null;
            int n = w.x.Length;
            // the ends: reach in along the lane until both of the end's corners lie under the square
            if (!Tuck(A, w.x[0], w.z[0], w.x[1], w.z[1], Width, out float ta)) { why = "tuck"; return null; }
            if (!Tuck(B, w.x[n - 1], w.z[n - 1], w.x[n - 2], w.z[n - 2], Width, out float tb)) { why = "tuck"; return null; }
            var lane = new SquareLane { a = A.id, b = B.id, width = Width, x = (float[])w.x.Clone(), z = (float[])w.z.Clone(), tuckA = ta, tuckB = tb };
            // the bare way (edge to edge) is what must be clear
            var map = st.Map;
            const float mx = Terrain.HX - Terrain.GlassMargin, mz = Terrain.HZ - Terrain.GlassMargin;
            float half = Width * 0.5f + LotGap;
            for (int k = 0; k < n - 1; k++)
            {
                lane.Segment(k, out float cx, out float cz, out float yaw, out float len);
                foreach (var l in lots)
                {
                    float dx = l.x - cx, dz = l.z - cz, rr = 0.5f * (MathF.Sqrt(l.w * l.w + l.d * l.d) + MathF.Sqrt(Width * Width + len * len)) + LotGap;
                    if (dx * dx + dz * dz > rr * rr) continue;
                    if (SiteMap.RectGap(l.x, l.z, l.yaw, l.w, l.d, cx, cz, yaw, Width, len) < LotGap) { why = "lot " + l.kind; return null; }
                }
                float ax = lane.x[k], az = lane.z[k], bx = lane.x[k + 1], bz = lane.z[k + 1];
                float sx = bx - ax, sz = bz - az, sl = MathF.Sqrt(sx * sx + sz * sz) + 1e-6f, ux = sx / sl, uz = sz / sl;
                for (float t = -(k > 0 ? Width * 0.5f : 0f); t <= sl + (k + 2 < n ? Width * 0.5f : 0f) + 1e-4f; t += Step)
                    for (float o = -half; o <= half + 1e-4f; o += half / 2f)
                    {
                        float px = ax + ux * t - uz * o, pz = az + uz * t + ux * o;
                        bool under = false;
                        foreach (var s in shapes) if (s.Edge(px, pz) < 0f) { under = true; break; }
                        if (under) continue;
                        if (MathF.Abs(px) > mx || MathF.Abs(pz - Terrain.CZ) > mz) { why = "glass"; return null; }
                        int c = SiteMap.CellAt(px, pz);
                        if (c < 0) { why = "glass"; return null; }
                        if (map.Water(c) || map.pond[c]) { why = "water"; return null; }
                        if (map.Rock(c)) { why = "rock"; return null; }
                        if (map.YardAt(c) || map.CommonsAt(c)) { why = "yard"; return null; }
                        if (map.Reserved(c)) { why = "reserved"; return null; }
                        if (map.lot[c] != 0 && !Settlement.IsSquareLot(map.lot[c])) { why = "lot cell"; return null; }
                    }
            }
            float bare = 0f;
            for (int k = 0; k + 1 < n; k++) bare += MathF.Sqrt((lane.x[k + 1] - lane.x[k]) * (lane.x[k + 1] - lane.x[k]) + (lane.z[k + 1] - lane.z[k]) * (lane.z[k + 1] - lane.z[k]));
            // the plaza's end stays clear of its stall counters (the plaza is walked across, its stalls are not)
            if (plaza != null && (A.id == Plaza || B.id == Plaza))
            {
                bool atA = A.id == Plaza;
                float ex = atA ? lane.x[0] : lane.x[n - 1], ez = atA ? lane.z[0] : lane.z[n - 1];
                float fx = atA ? lane.x[1] : lane.x[n - 2], fz = atA ? lane.z[1] : lane.z[n - 2];
                float dx = ex - fx, dz = ez - fz, dl = MathF.Sqrt(dx * dx + dz * dz) + 1e-6f, ux = dx / dl, uz = dz / dl;
                // (at least two of five strips across its mouth open all the way in: people come in beside a counter's end, never into its back)
                int run = 0, best = 0;
                for (int q = 0; q < 5; q++)
                {
                    float o = (q - 2) * Width * 0.22f;
                    bool open = true;
                    for (float t = 0f; t <= 0.14f && open; t += 0.02f) open = !st.OnAStall(plaza, ex + ux * t - uz * o, ez + uz * t + ux * o);
                    run = open ? run + 1 : 0;
                    best = Math.Max(best, run);
                }
                // a bridge over a sliver of grass between two squares that all but touch may meet a counter's back: the two squares
                // still read as one paving (people go round by the other ways)
                if (best < 2 && bare > Bridge) { why = "stall"; return null; }
            }
            // the ends reach in under the squares
            float ex0 = lane.x[1] - lane.x[0], ez0 = lane.z[1] - lane.z[0], l0 = MathF.Sqrt(ex0 * ex0 + ez0 * ez0) + 1e-6f;
            lane.x[0] -= ex0 / l0 * ta; lane.z[0] -= ez0 / l0 * ta;
            float ex1 = lane.x[n - 1] - lane.x[n - 2], ez1 = lane.z[n - 1] - lane.z[n - 2], l1 = MathF.Sqrt(ex1 * ex1 + ez1 * ez1) + 1e-6f;
            lane.x[n - 1] += ex1 / l1 * tb; lane.z[n - 1] += ez1 / l1 * tb;
            Cells(map, lane);
            lane.walked = Walked(st, lane);
            lane.bare = bare;
            if (!lane.walked && bare > Bridge) { why = "no walk"; return null; }
            return lane;
        }

        /// <summary>A square's own walked cell: the church square's or the plaza's lot (not under a stall), the town square's green and grown ring.</summary>
        static bool SquareCell(Settlement st, int id, int c)
        {
            var map = st.Map;
            if (id == Church) return map.lot[c] == Settlement.ChurchSquareLotId;
            if (id == Plaza) return map.lot[c] == Settlement.PlazaLotId && !map.stalls[c];
            return map.lot[c] == 0 && !map.pond[c] && (map.Green(c) || map.square[c]);
        }

        /// <summary>People walk the lane from one square into the other: its cells run on, cell to cell, from beside a walked cell of the first
        /// square to beside one of the second (a bridge into the back of a stall counter is no way in).</summary>
        static bool Walked(Settlement st, SquareLane lane)
        {
            if (lane.cells.Count == 0) return false;
            bool Beside(int c, int id)
            {
                int i = SiteMap.I(c), j = SiteMap.J(c);
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int ni = i + di, nj = j + dj;
                        if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                        if (SquareCell(st, id, SiteMap.Index(ni, nj))) return true;
                    }
                return false;
            }
            var seen = new HashSet<int>();
            var queue = new Queue<int>();
            foreach (int c in lane.cells) if (Beside(c, lane.a)) { seen.Add(c); queue.Enqueue(c); }
            while (queue.Count > 0)
            {
                int c = queue.Dequeue();
                if (Beside(c, lane.b)) return true;
                int i = SiteMap.I(c), j = SiteMap.J(c);
                foreach (int n in lane.cells)
                    if (!seen.Contains(n) && Math.Abs(SiteMap.I(n) - i) <= 1 && Math.Abs(SiteMap.J(n) - j) <= 1) { seen.Add(n); queue.Enqueue(n); }
            }
            return false;
        }

        /// <summary>How far past the edge point (<paramref name="ex"/>, <paramref name="ez"/>) the lane's end must reach into
        /// <paramref name="S"/>, coming from (<paramref name="fx"/>, <paramref name="fz"/>), for both of its corners to lie under the paving.</summary>
        static bool Tuck(Shape S, float ex, float ez, float fx, float fz, float Width, out float tuck)
        {
            float dx = ex - fx, dz = ez - fz, l = MathF.Sqrt(dx * dx + dz * dz) + 1e-6f, ux = dx / l, uz = dz / l, h = Width * 0.5f;
            for (tuck = 0.04f; tuck <= MaxTuck + 1e-4f; tuck += 0.01f)
            {
                float cx = ex + ux * tuck, cz = ez + uz * tuck;
                if (S.Edge(cx - uz * h, cz + ux * h) < -0.01f && S.Edge(cx + uz * h, cz - ux * h) < -0.01f && S.Edge(cx, cz) < -0.01f) return true;
            }
            return false;
        }

        /// <summary>The open cells whose centres lie under the lane or within a hand of its side (<see cref="SiteMap.lane"/>).</summary>
        static void Cells(SiteMap map, SquareLane lane)
        {
            lane.cells.Clear();
            float reach = lane.width * 0.5f + 0.02f;
            for (int k = 0; k < lane.Segments; k++)
            {
                lane.Segment(k, out float cx, out float cz, out float yaw, out float len);
                float r = yaw * (MathF.PI / 180f), cs = MathF.Cos(r), sn = MathF.Sin(r), ext = 0.5f * MathF.Sqrt(len * len + lane.width * lane.width) + 0.1f;
                for (float z = cz - ext; z <= cz + ext; z += SiteMap.Cell * 0.5f)
                    for (float x = cx - ext; x <= cx + ext; x += SiteMap.Cell * 0.5f)
                    {
                        int c = SiteMap.CellAt(x, z);
                        if (c < 0 || lane.cells.Contains(c) || map.lot[c] != 0) continue;
                        float dx = SiteMap.CXc(c) - cx, dz = SiteMap.CZc(c) - cz;
                        if (MathF.Abs(dx * cs - dz * sn) <= reach && MathF.Abs(dx * sn + dz * cs) <= len * 0.5f) lane.cells.Add(c);
                    }
            }
        }
    }
}
