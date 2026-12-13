using System;
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim
{
    /// <summary>#861 step 2b (decisions.md 2026-12-02, owner after the lane renders: "pave all the free ground between nearby squares"): a town
    /// centre, one irregular paved area made of a cluster of nearby squares (<see cref="squares"/>) and the free ground between them, bounded by the
    /// house fronts. Kept as a signed edge distance sampled every <see cref="Step"/> (negative paved), smoothed, so the view draws it as one slab with
    /// one kerb (<see cref="Edge"/>), and as the open map cells it covers (<see cref="cells"/>, <see cref="SiteMap.centreCell"/>). Derived from
    /// the lots on every refresh, never saved.</summary>
    public sealed class SquareCentre
    {
        /// <summary>The squares it joins (<see cref="SquareCentres.Town"/>, <see cref="SquareCentres.Church"/>, <see cref="SquareCentres.Plaza"/>).</summary>
        public readonly List<int> squares = new List<int>();
        /// <summary>The sample grid: its first sample's world (x, z), its size; <see cref="edge"/> row by row (x fastest).</summary>
        public float x0, z0;
        public int nx, nz;
        public const float Step = 0.02f;
        public float[] edge;
        /// <summary>The open cells (no lot, no water) whose centres lie on the paving or within a hand of it, or a quarter paved, beyond the squares' own.</summary>
        public readonly List<int> cells = new List<int>();
        /// <summary>The paving's bounds (world).</summary>
        public float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        /// <summary>The free ground it paves beyond the squares (u²), for the probe and the tests.</summary>
        public float freeArea;

        public bool Joins(int id) => squares.Contains(id);

        /// <summary>The signed distance to the paving's edge (negative on it), bilinear between the samples; off the grid, the distance to it
        /// plus the grid's margin (never paved).</summary>
        public float Edge(float x, float z)
        {
            float fx = (x - x0) / Step, fz = (z - z0) / Step;
            if (fx < 0f || fz < 0f || fx > nx - 1 || fz > nz - 1)
            {
                float ox = MathF.Max(0f, MathF.Max(-fx, fx - (nx - 1))) * Step, oz = MathF.Max(0f, MathF.Max(-fz, fz - (nz - 1))) * Step;
                return SquareCentres.Reach + MathF.Sqrt(ox * ox + oz * oz);
            }
            int i = Math.Min((int)fx, nx - 2), j = Math.Min((int)fz, nz - 2);
            float u = fx - i, v = fz - j;
            int k = j * nx + i;
            float a = edge[k] + (edge[k + 1] - edge[k]) * u, b = edge[k + nx] + (edge[k + nx + 1] - edge[k + nx]) * u;
            return a + (b - a) * v;
        }

        /// <summary>Would a lot-style rectangle come within <paramref name="gap"/> of the paving?</summary>
        public bool Touches(float x, float z, float yaw, float w, float d, float gap)
        {
            float r = 0.5f * MathF.Sqrt(w * w + d * d) + gap;
            if (x + r < minX || x - r > maxX || z + r < minZ || z - r > maxZ) return false;
            int i0 = Math.Max(0, (int)MathF.Floor((x - r - x0) / Step)), i1 = Math.Min(nx - 1, (int)MathF.Ceiling((x + r - x0) / Step));
            int j0 = Math.Max(0, (int)MathF.Floor((z - r - z0) / Step)), j1 = Math.Min(nz - 1, (int)MathF.Ceiling((z + r - z0) / Step));
            for (int j = j0; j <= j1; j++)
                for (int i = i0; i <= i1; i++)
                {
                    if (edge[j * nx + i] >= 0f) continue;
                    if (SiteMap.PointRectDist(x0 + i * Step, z0 + j * Step, x, z, yaw, w, d) < gap) return true;
                }
            return false;
        }
    }

    /// <summary>
    /// #861 step 2b (decisions.md 2026-12-02: the town centre is one irregular paved area bounded by the house fronts, like an old town centre). In
    /// a town, the squares (the town square's outline <see cref="TownSquare.Outline"/>, the plaza, the church square, as the view draws them) whose
    /// edges lie within <see cref="Near"/> of each other (chained: A near B near C) form a cluster; its centre paves every free point inside the
    /// cluster's joint convex hull (the hull of the squares' outlines, not inflated: the paving never reaches out past the outermost squares) that is
    /// at least <see cref="Clear"/> from every lot (homes, fields, the church and hall, the other buildings), off the yards and the commons, off
    /// water, rock, the thicket and steep ground, and joined to a square (islands dropped). The edge is smoothed (a short blur of its distance), then
    /// held <see cref="HardClear"/> off every lot and off water. Squares farther apart keep their own pavings and roads. It replaces step 2a's lanes
    /// (a narrow gap between two houses is paved too when it is wider than twice <see cref="Clear"/>; narrower, the squares stay apart there).
    /// Pure and deterministic: the same lots give the same centre (Settlement.RefreshSquares derives it on load and every wear pass).
    /// </summary>
    public static class SquareCentres
    {
        public const int Town = 0, Church = 1, Plaza = 2;
        /// <summary>[est] the gap between two squares' edges under which they join one centre; how far the paving stays from a lot (the house
        /// fronts), and at least after smoothing; the steepest ground it paves; the grid's margin round the hull (room for the worn ring and the
        /// smoothing); how far the edge distance is measured before it is clamped.</summary>
        public const float Near = 0.6f, Clear = 0.035f, HardClear = 0.02f, MaxSlope = 0.35f, Margin = 0.24f, Reach = 0.2f;
        /// <summary>The church square's and the plaza's rounded corners as the view draws them (SimLayout).</summary>
        public const float ChurchCorner = 0.08f, PlazaCorner = 0.04f;
        /// <summary>How near its edge a cell's centre may lie to count as the centre's (<see cref="SquareCentre.cells"/>).</summary>
        public const float CellReach = 0.03f;
        const float RimStep = 0.02f;

        /// <summary>One square's shape: a lot's rounded rectangle or the town square's star outline, with its signed edge distance.</summary>
        sealed class Shape
        {
            public int id;
            public Lot lot;            // null for the town square
            public float cx, cz, yaw, hw, hd, corner;
            public float[] radii;      // the town square's outline (first along +x, toward +z)
            public readonly List<(float x, float z)> rim = new List<(float, float)>();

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

            /// <summary>Points round the edge about <see cref="RimStep"/> apart.</summary>
            public void BuildRim()
            {
                rim.Clear();
                if (radii != null)
                {
                    int n = radii.Length;
                    for (int k = 0; k < n; k++)
                    {
                        float a0 = k * 2f * MathF.PI / n, a1 = (k + 1) * 2f * MathF.PI / n;
                        float x0 = cx + MathF.Cos(a0) * radii[k], z0 = cz + MathF.Sin(a0) * radii[k];
                        float x1 = cx + MathF.Cos(a1) * radii[(k + 1) % n], z1 = cz + MathF.Sin(a1) * radii[(k + 1) % n];
                        int s = Math.Max(1, (int)MathF.Ceiling(MathF.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0)) / RimStep));
                        for (int i = 0; i < s; i++) rim.Add((x0 + (x1 - x0) * i / s, z0 + (z1 - z0) * i / s));
                    }
                    return;
                }
                float r = yaw * (MathF.PI / 180f), cs = MathF.Cos(r), sn = MathF.Sin(r);
                // local (u across, v along the lot's z) → world: u along (cs, −sn), v along (sn, cs)
                (float, float) W(float u, float v) => (cx + u * cs + v * sn, cz - u * sn + v * cs);
                float k2 = corner, ex = hw - k2, ez = hd - k2;
                (float u, float v, float a)[] cs4 = { (ex, ez, 0f), (-ex, ez, 0.5f), (-ex, -ez, 1f), (ex, -ez, 1.5f) };
                for (int q = 0; q < 4; q++)
                {
                    var (u0, v0, a) = cs4[q];
                    for (int i = 0; i < 4; i++)
                    {
                        float t = (a + i / 8f) * MathF.PI;
                        rim.Add(W(u0 + MathF.Cos(t) * k2, v0 + MathF.Sin(t) * k2));
                    }
                    var (u1, v1, a1) = cs4[(q + 1) % 4];
                    float t1 = a1 * MathF.PI;
                    float su = u0 + MathF.Cos((a + 0.5f) * MathF.PI) * k2, sv = v0 + MathF.Sin((a + 0.5f) * MathF.PI) * k2;
                    float eu = u1 + MathF.Cos(t1) * k2, ev = v1 + MathF.Sin(t1) * k2;
                    float len = MathF.Sqrt((eu - su) * (eu - su) + (ev - sv) * (ev - sv));
                    int s = Math.Max(1, (int)MathF.Ceiling(len / RimStep));
                    for (int i = 0; i < s; i++) rim.Add(W(su + (eu - su) * i / s, sv + (ev - sv) * i / s));
                }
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

        /// <summary>The nearest gap between two squares' edges (negative where they overlap).</summary>
        static float Gap(Shape A, Shape B)
        {
            float g = float.MaxValue;
            foreach (var p in A.rim) g = MathF.Min(g, B.Edge(p.x, p.z));
            foreach (var p in B.rim) g = MathF.Min(g, A.Edge(p.x, p.z));
            return g;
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

        public static string Name(int id) => id == Town ? "town square" : id == Church ? "church square" : "plaza";

        /// <summary>The town's centres (none before the town). <paramref name="population"/> sizes the town square (<see cref="TownSquare.Outline"/>).</summary>
        /// <summary>What a centre's paving keeps clear of: every standing lot (not the camp, not this centre's own squares) and, #979, the
        /// church's kept ground beside the green while its church and forecourt are not yet laid (the paving waits for them).</summary>
        static IEnumerable<Lot> Obstacles(Settlement st, List<Shape> group)
        {
            foreach (var l in st.Lots)
            {
                if (l.retired || l.kind == LotKind.Camp) continue;
                if (Settlement.IsSquareLot(l.id) && group.Exists(s => s.lot == l)) continue;
                yield return l;
            }
            foreach (var k in st.KeptChurchGround()) yield return k;
        }

        public static void Compute(Settlement st, Era era, int population, List<SquareCentre> into, System.Text.StringBuilder log = null)
        {
            into.Clear();
            var shapes = Shapes(st, era, population);
            if (shapes.Count < 2) return;
            int n = shapes.Count;
            var root = new int[n];
            for (int i = 0; i < n; i++) root[i] = i;
            int Find(int i) { while (root[i] != i) i = root[i]; return i; }
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    float g = Gap(shapes[i], shapes[j]);
                    log?.Append($"{Name(shapes[i].id)}-{Name(shapes[j].id)}: gap {g:0.00}{(g <= Near ? " joined" : " far apart")}\n");
                    if (g <= Near) { int a = Find(i), b = Find(j); if (a != b) root[Math.Max(a, b)] = Math.Min(a, b); }
                }
            for (int r = 0; r < n; r++)
            {
                if (Find(r) != r) continue;
                var group = new List<Shape>();
                for (int i = 0; i < n; i++) if (Find(i) == r) group.Add(shapes[i]);
                if (group.Count < 2) continue;
                into.Add(Build(st, group, log));
            }
        }

        static float Cross((float x, float z) o, (float x, float z) a, (float x, float z) b) => (a.x - o.x) * (b.z - o.z) - (a.z - o.z) * (b.x - o.x);

        /// <summary>Andrew's monotone chain: the convex hull, counter-clockwise.</summary>
        static List<(float x, float z)> Hull(List<(float x, float z)> pts)
        {
            pts.Sort((p, q) => p.x != q.x ? p.x.CompareTo(q.x) : p.z.CompareTo(q.z));
            var h = new List<(float x, float z)>();
            foreach (var p in pts)
            {
                while (h.Count >= 2 && Cross(h[h.Count - 2], h[h.Count - 1], p) <= 0f) h.RemoveAt(h.Count - 1);
                h.Add(p);
            }
            int lower = h.Count + 1;
            for (int i = pts.Count - 2; i >= 0; i--)
            {
                var p = pts[i];
                while (h.Count >= lower && Cross(h[h.Count - 2], h[h.Count - 1], p) <= 0f) h.RemoveAt(h.Count - 1);
                h.Add(p);
            }
            h.RemoveAt(h.Count - 1);
            return h;
        }

        static bool InHull(List<(float x, float z)> h, float x, float z)
        {
            for (int i = 0; i < h.Count; i++)
                if (Cross(h[i], h[(i + 1) % h.Count], (x, z)) < 0f) return false;
            return true;
        }

        static SquareCentre Build(Settlement st, List<Shape> group, System.Text.StringBuilder log)
        {
            var map = st.Map;
            var pts = new List<(float x, float z)>();
            foreach (var s in group) pts.AddRange(s.rim);
            var hull = Hull(pts);
            float hx0 = float.MaxValue, hx1 = float.MinValue, hz0 = float.MaxValue, hz1 = float.MinValue;
            foreach (var p in hull) { hx0 = MathF.Min(hx0, p.x); hx1 = MathF.Max(hx1, p.x); hz0 = MathF.Min(hz0, p.z); hz1 = MathF.Max(hz1, p.z); }
            const float H = SquareCentre.Step;
            var c = new SquareCentre { x0 = hx0 - Margin, z0 = hz0 - Margin };
            c.nx = (int)MathF.Ceiling((hx1 - hx0 + 2f * Margin) / H) + 1;
            c.nz = (int)MathF.Ceiling((hz1 - hz0 + 2f * Margin) / H) + 1;
            foreach (var s in group) c.squares.Add(s.id);
            c.squares.Sort();
            int nx = c.nx, nz = c.nz, N = nx * nz;

            // the distance to the nearest lot (homes, fields, buildings, and any square not of this centre), out to Clear and a step
            var lotD = new float[N];
            for (int k = 0; k < N; k++) lotD[k] = float.MaxValue;
            foreach (var l in Obstacles(st, group))
            {
                float r = 0.5f * MathF.Sqrt(l.w * l.w + l.d * l.d) + Clear + H;
                int i0 = Math.Max(0, (int)MathF.Floor((l.x - r - c.x0) / H)), i1 = Math.Min(nx - 1, (int)MathF.Ceiling((l.x + r - c.x0) / H));
                int j0 = Math.Max(0, (int)MathF.Floor((l.z - r - c.z0) / H)), j1 = Math.Min(nz - 1, (int)MathF.Ceiling((l.z + r - c.z0) / H));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        int k = j * nx + i;
                        float dd = SiteMap.PointRectDist(c.x0 + i * H, c.z0 + j * H, l.x, l.z, l.yaw, l.w, l.d);
                        if (dd < lotD[k]) lotD[k] = dd;
                    }
            }
            // the yards and the commons (discs by construction: ClusterPlacer marks a yard within 0.8 of its radius)
            var discs = new List<(float x, float z, float r)>();
            foreach (var k in st.Yards)
            {
                int kc = SiteMap.CellAt(k.x, k.z);
                if (kc >= 0 && map.YardAt(kc)) discs.Add((k.x, k.z, k.r * 0.8f));
            }
            foreach (var m in st.CommonsList) discs.Add((m.x, m.z, m.r));

            const float mx = Terrain.HX - Terrain.GlassMargin, mz = Terrain.HZ - Terrain.GlassMargin;
            var paved = new bool[N];
            var inShape = new bool[N];
            var shapeE = new float[N];
            var wet = new bool[N];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * nx + i;
                    float x = c.x0 + i * H, z = c.z0 + j * H;
                    float se = float.MaxValue;
                    foreach (var s in group) se = MathF.Min(se, s.Edge(x, z));
                    shapeE[k] = se;
                    int cell = SiteMap.CellAt(x, z);
                    wet[k] = cell >= 0 && (map.Water(cell) || map.pond[cell]);
                    if (se < 0f) { paved[k] = inShape[k] = true; continue; }
                    if (!InHull(hull, x, z)) continue;
                    if (MathF.Abs(x) > mx || MathF.Abs(z - Terrain.CZ) > mz || cell < 0) continue;
                    if (wet[k] || map.Rock(cell) || map.Reserved(cell) || map.slope[cell] > MaxSlope) continue;
                    if (lotD[k] < Clear) continue;
                    bool onDisc = false;
                    foreach (var (dx, dz, dr) in discs)
                        if (Terrain.Dist(x, z, dx, dz) < dr + Clear) { onDisc = true; break; }
                    if (onDisc) continue;
                    paved[k] = true;
                }

            // joined to a square: islands of free ground the squares don't reach are dropped
            var reached = new bool[N];
            var queue = new Queue<int>();
            for (int k = 0; k < N; k++) if (inShape[k]) { reached[k] = true; queue.Enqueue(k); }
            while (queue.Count > 0)
            {
                int k = queue.Dequeue(), i = k % nx, j = k / nx;
                for (int q = 0; q < 4; q++)
                {
                    int ni = i + (q == 0 ? -1 : q == 1 ? 1 : 0), nj = j + (q == 2 ? -1 : q == 3 ? 1 : 0);
                    if (ni < 0 || nj < 0 || ni >= nx || nj >= nz) continue;
                    int m = nj * nx + ni;
                    if (reached[m] || !paved[m]) continue;
                    reached[m] = true; queue.Enqueue(m);
                }
            }
            for (int k = 0; k < N; k++) paved[k] = reached[k];
            Link(st, group, c, paved, inShape, wet, discs, log);
            int free = 0;
            for (int k = 0; k < N; k++) if (paved[k] && !inShape[k]) free++;
            c.freeArea = free * H * H;

            // the edge distance: chamfer distances to the nearest sample of the other kind, half a step off the boundary
            var e = new float[N];
            var o = new float[N];
            Chamfer(paved, nx, nz, e, true);
            Chamfer(paved, nx, nz, o, false);
            for (int k = 0; k < N; k++)
                e[k] = paved[k] ? -(MathF.Min(o[k], Reach) - H * 0.5f) : MathF.Min(e[k], Reach) - H * 0.5f;
            // smoothed: two passes of a 1-2-1 blur each way (corners rounded by a few centimetres, no stair steps)
            var t = new float[N];
            for (int pass = 0; pass < 2; pass++)
            {
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int k = j * nx + i;
                        t[k] = (e[i > 0 ? k - 1 : k] + 2f * e[k] + e[i < nx - 1 ? k + 1 : k]) * 0.25f;
                    }
                for (int j = 0; j < nz; j++)
                    for (int i = 0; i < nx; i++)
                    {
                        int k = j * nx + i;
                        e[k] = (t[j > 0 ? k - nx : k] + 2f * t[k] + t[j < nz - 1 ? k + nx : k]) * 0.25f;
                    }
            }
            // the squares stay whole; elsewhere the edge is held off the lots and the water whatever the smoothing did
            for (int k = 0; k < N; k++)
            {
                if (shapeE[k] < e[k]) e[k] = shapeE[k];
                if (inShape[k]) continue;
                if (lotD[k] < float.MaxValue) e[k] = MathF.Max(e[k], HardClear - lotD[k]);
                if (wet[k]) e[k] = MathF.Max(e[k], H);
            }
            // still one piece: a neck the smoothing and the clearance pinched off is dropped
            Array.Clear(reached, 0, N);
            for (int k = 0; k < N; k++) if (inShape[k]) { reached[k] = true; queue.Enqueue(k); }
            while (queue.Count > 0)
            {
                int k = queue.Dequeue(), i = k % nx, j = k / nx;
                for (int q = 0; q < 4; q++)
                {
                    int ni = i + (q == 0 ? -1 : q == 1 ? 1 : 0), nj = j + (q == 2 ? -1 : q == 3 ? 1 : 0);
                    if (ni < 0 || nj < 0 || ni >= nx || nj >= nz) continue;
                    int m = nj * nx + ni;
                    if (reached[m] || e[m] >= 0f) continue;
                    reached[m] = true; queue.Enqueue(m);
                }
            }
            for (int k = 0; k < N; k++) if (e[k] < 0f && !reached[k]) e[k] = H * 0.5f;
            c.edge = e;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    if (e[j * nx + i] >= 0f) continue;
                    float x = c.x0 + i * H, z = c.z0 + j * H;
                    c.minX = MathF.Min(c.minX, x); c.maxX = MathF.Max(c.maxX, x); c.minZ = MathF.Min(c.minZ, z); c.maxZ = MathF.Max(c.maxZ, z);
                }
            // the open cells it covers, beyond the squares' own
            for (int cell = 0; cell < SiteMap.N; cell++)
            {
                float x = SiteMap.CXc(cell), z = SiteMap.CZc(cell);
                if (x < c.minX - 0.1f || x > c.maxX + 0.1f || z < c.minZ - 0.1f || z > c.maxZ + 0.1f) continue;
                if (map.lot[cell] != 0 || map.Water(cell) || map.pond[cell] || map.square[cell] || map.Green(cell)) continue; // the squares' and the green's own cells stay theirs
                if (c.Edge(x, z) < CellReach) { c.cells.Add(cell); continue; }
                // a narrow neck of paving through the cell (off its centre): the cell is the centre's when a quarter of it is paved, so the
                // planner walks every neck the view draws
                int on = 0;
                for (int dj = -2; dj <= 2; dj++)
                    for (int di = -2; di <= 2; di++)
                        if (c.Edge(x + di * SiteMap.Cell * 0.2f, z + dj * SiteMap.Cell * 0.2f) < 0f) on++;
                if (on >= 6) c.cells.Add(cell);
            }
            if (log != null)
            {
                log.Append(" centre of");
                foreach (int id in c.squares) log.Append(" " + Name(id));
                log.Append($": {c.freeArea:0.00} u² of free ground paved, {c.cells.Count} open cells\n");
            }
            return c;
        }

        /// <summary>#920 [est]: the half width of the strip <see cref="Link"/> paves between two squares of a centre the free ground left apart
        /// (wider than a map cell, so the planner walks it too).</summary>
        public const float LinkHalfWidth = 0.07f;

        /// <summary>
        /// #920: every square of a centre is joined to the others over paving. Where the free ground leaves them apart (the church square on
        /// a bank above the plaza, steeper than <see cref="MaxSlope"/>, in seeds 2 and 7; or a gap the lots pinch), the shortest strip between
        /// them whose middle keeps <see cref="Clear"/> plus <see cref="LinkHalfWidth"/> off every lot, the yards, the commons and water is
        /// paved, whatever the slope (the squares themselves are paved over such banks). Its cells become the centre's, so no lot is ever laid
        /// on it. No such strip (lots close the gap): the squares stay apart there, as before.
        /// </summary>
        static void Link(Settlement st, List<Shape> group, SquareCentre c, bool[] paved, bool[] inShape, bool[] wet,
                         List<(float x, float z, float r)> discs, System.Text.StringBuilder log)
        {
            var map = st.Map;
            int nx = c.nx, nz = c.nz, N = nx * nz;
            const float H = SquareCentre.Step;
            // the pieces of paving, and the piece each square lies in
            var comp = new int[N];
            for (int k = 0; k < N; k++) comp[k] = -1;
            var queue = new Queue<int>();
            int pieces = 0;
            for (int k0 = 0; k0 < N; k0++)
            {
                if (!paved[k0] || comp[k0] >= 0) continue;
                int id = pieces++;
                comp[k0] = id; queue.Enqueue(k0);
                while (queue.Count > 0)
                {
                    int k = queue.Dequeue(), i = k % nx, j = k / nx;
                    for (int q = 0; q < 4; q++)
                    {
                        int ni = i + (q == 0 ? -1 : q == 1 ? 1 : 0), nj = j + (q == 2 ? -1 : q == 3 ? 1 : 0);
                        if (ni < 0 || nj < 0 || ni >= nx || nj >= nz) continue;
                        int m = nj * nx + ni;
                        if (comp[m] >= 0 || !paved[m]) continue;
                        comp[m] = id; queue.Enqueue(m);
                    }
                }
            }
            var shapeComp = new int[group.Count];
            for (int s = 0; s < group.Count; s++)
            {
                shapeComp[s] = -1;
                var g = group[s];
                float bd = float.MaxValue;
                for (int k = 0; k < N; k++)
                {
                    if (!inShape[k]) continue;
                    float x = c.x0 + (k % nx) * H, z = c.z0 + (k / nx) * H;
                    if (g.Edge(x, z) >= 0f) continue;
                    float d = (x - g.cx) * (x - g.cx) + (z - g.cz) * (z - g.cz);
                    if (d < bd) { bd = d; shapeComp[s] = comp[k]; }
                }
            }
            bool Apart()
            {
                for (int s = 1; s < group.Count; s++) if (shapeComp[s] >= 0 && shapeComp[s] != shapeComp[0]) return true;
                return false;
            }
            if (shapeComp[0] < 0 || !Apart()) return;

            // where a sample may pave (as the free ground, but at any slope and outside the hull), and where the strip's middle may run
            const float mx = Terrain.HX - Terrain.GlassMargin, mz = Terrain.HZ - Terrain.GlassMargin;
            float need = Clear + LinkHalfWidth;
            var clear = new float[N]; // the distance to the nearest lot, out to need and a step
            for (int k = 0; k < N; k++) clear[k] = float.MaxValue;
            foreach (var l in Obstacles(st, group))
            {
                float r = 0.5f * MathF.Sqrt(l.w * l.w + l.d * l.d) + need + H;
                int i0 = Math.Max(0, (int)MathF.Floor((l.x - r - c.x0) / H)), i1 = Math.Min(nx - 1, (int)MathF.Ceiling((l.x + r - c.x0) / H));
                int j0 = Math.Max(0, (int)MathF.Floor((l.z - r - c.z0) / H)), j1 = Math.Min(nz - 1, (int)MathF.Ceiling((l.z + r - c.z0) / H));
                for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        int k = j * nx + i;
                        float dd = SiteMap.PointRectDist(c.x0 + i * H, c.z0 + j * H, l.x, l.z, l.yaw, l.w, l.d);
                        if (dd < clear[k]) clear[k] = dd;
                    }
            }
            bool Ground(int k, float margin)
            {
                float x = c.x0 + (k % nx) * H, z = c.z0 + (k / nx) * H;
                int cell = SiteMap.CellAt(x, z);
                if (cell < 0 || wet[k] || MathF.Abs(x) > mx || MathF.Abs(z - Terrain.CZ) > mz) return false;
                if (map.Rock(cell) || map.Reserved(cell) || clear[k] < Clear + margin) return false;
                foreach (var (dx, dz, dr) in discs)
                    if (Terrain.Dist(x, z, dx, dz) < dr + Clear + margin) return false;
                return true;
            }
            int spread = (int)MathF.Ceiling(LinkHalfWidth / H);
            var middle = new sbyte[N]; // 0 not yet asked, 1 the strip's middle may run here, -1 it may not
            bool Middle(int k)
            {
                if (middle[k] == 0)
                {
                    bool ok = paved[k] || Ground(k, LinkHalfWidth);
                    for (int dj = -spread; ok && dj <= spread; dj++) // no water within the strip's half width either
                        for (int di = -spread; ok && di <= spread; di++)
                        {
                            int i = k % nx + di, j = k / nx + dj;
                            if (i < 0 || j < 0 || i >= nx || j >= nz || di * di + dj * dj > spread * spread) continue;
                            if (wet[j * nx + i]) ok = false;
                        }
                    middle[k] = (sbyte)(ok ? 1 : -1);
                }
                return middle[k] > 0;
            }

            var cost = new float[N];
            var prev = new int[N];
            var heap = new MinHeap();
            while (Apart())
            {
                // from the paving the first square lies in to the nearest paving of a square still apart (Dijkstra, 8 neighbours)
                int home = shapeComp[0];
                var targets = new HashSet<int>();
                for (int s = 1; s < group.Count; s++) if (shapeComp[s] >= 0 && shapeComp[s] != home) targets.Add(shapeComp[s]);
                for (int k = 0; k < N; k++) { cost[k] = float.MaxValue; prev[k] = -1; }
                heap.Clear();
                for (int k = 0; k < N; k++) if (comp[k] == home) { cost[k] = 0f; heap.Push(k, 0f); }
                int end = -1;
                while (heap.Count > 0)
                {
                    heap.Pop(out int k, out float ck);
                    if (ck > cost[k]) continue;
                    if (comp[k] >= 0 && targets.Contains(comp[k])) { end = k; break; }
                    int i = k % nx, j = k / nx;
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            if (di == 0 && dj == 0) continue;
                            int ni = i + di, nj = j + dj;
                            if (ni < 0 || nj < 0 || ni >= nx || nj >= nz) continue;
                            int m = nj * nx + ni;
                            if (!Middle(m)) continue;
                            float cm = ck + (di != 0 && dj != 0 ? 1.41421356f : 1f);
                            if (cm >= cost[m]) continue;
                            cost[m] = cm; prev[m] = k; heap.Push(m, cm);
                        }
                }
                if (end < 0)
                {
                    log?.Append(" no strip of paving fits between its squares\n");
                    return;
                }
                // pave the strip round the way found; the pieces it joins are one
                int laid = 0;
                for (int k = end; k >= 0 && comp[k] != home; k = prev[k])
                {
                    int i = k % nx, j = k / nx;
                    for (int dj = -spread; dj <= spread; dj++)
                        for (int di = -spread; di <= spread; di++)
                        {
                            int ni = i + di, nj = j + dj;
                            if (ni < 0 || nj < 0 || ni >= nx || nj >= nz || (di * di + dj * dj) * H * H > LinkHalfWidth * LinkHalfWidth) continue;
                            int m = nj * nx + ni;
                            if (paved[m] || !Ground(m, 0f)) continue;
                            paved[m] = true; laid++;
                        }
                }
                int joined = comp[end];
                for (int k = 0; k < N; k++) if (comp[k] == joined || (paved[k] && comp[k] < 0)) comp[k] = home;
                for (int s = 0; s < group.Count; s++) if (shapeComp[s] == joined) shapeComp[s] = home;
                log?.Append($" a strip of paving ({laid * H * H:0.000} u²) joins its squares\n");
            }
        }

        /// <summary>A small binary min-heap of sample indices by cost (Unity's profile has no PriorityQueue).</summary>
        sealed class MinHeap
        {
            readonly List<(int k, float c)> a = new List<(int, float)>();
            public int Count => a.Count;
            public void Clear() => a.Clear();
            public void Push(int k, float c)
            {
                a.Add((k, c));
                int i = a.Count - 1;
                while (i > 0)
                {
                    int p = (i - 1) / 2;
                    if (a[p].c < a[i].c || (a[p].c == a[i].c && a[p].k <= a[i].k)) break;
                    (a[p], a[i]) = (a[i], a[p]); i = p;
                }
            }
            public void Pop(out int k, out float c)
            {
                (k, c) = a[0];
                int last = a.Count - 1;
                a[0] = a[last]; a.RemoveAt(last);
                int i = 0, n = a.Count;
                while (true)
                {
                    int l = 2 * i + 1, r = l + 1, m = i;
                    if (l < n && Less(a[l], a[m])) m = l;
                    if (r < n && Less(a[r], a[m])) m = r;
                    if (m == i) break;
                    (a[m], a[i]) = (a[i], a[m]); i = m;
                }
            }
            static bool Less((int k, float c) x, (int k, float c) y) => x.c < y.c || (x.c == y.c && x.k < y.k);
        }

        /// <summary>A two-pass 8-neighbour chamfer: each sample's distance to the nearest sample whose <paramref name="mask"/> is
        /// <paramref name="from"/> (0 on those), near enough to Euclidean for a smoothed edge.</summary>
        static void Chamfer(bool[] mask, int nx, int nz, float[] d, bool from)
        {
            const float H = SquareCentre.Step, D = H * 1.41421356f, Big = 1e6f;
            for (int k = 0; k < d.Length; k++) d[k] = mask[k] == from ? 0f : Big;
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    int k = j * nx + i;
                    float v = d[k];
                    if (i > 0) v = MathF.Min(v, d[k - 1] + H);
                    if (j > 0)
                    {
                        v = MathF.Min(v, d[k - nx] + H);
                        if (i > 0) v = MathF.Min(v, d[k - nx - 1] + D);
                        if (i < nx - 1) v = MathF.Min(v, d[k - nx + 1] + D);
                    }
                    d[k] = v;
                }
            for (int j = nz - 1; j >= 0; j--)
                for (int i = nx - 1; i >= 0; i--)
                {
                    int k = j * nx + i;
                    float v = d[k];
                    if (i < nx - 1) v = MathF.Min(v, d[k + 1] + H);
                    if (j < nz - 1)
                    {
                        v = MathF.Min(v, d[k + nx] + H);
                        if (i < nx - 1) v = MathF.Min(v, d[k + nx + 1] + D);
                        if (i > 0) v = MathF.Min(v, d[k + nx - 1] + D);
                    }
                    d[k] = v;
                }
        }
    }
}
