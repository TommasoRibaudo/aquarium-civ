using System;
using System.Collections.Generic;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>#986 (B93, signed off 2026-12-12): where the village's long table and the pot's cooking stand stand. <see cref="x"/>,
    /// <see cref="z"/> the table's middle; <see cref="ax"/>, <see cref="az"/> its long way, from the head (the stand's end) to the foot;
    /// <see cref="len"/> its length as drawn; the stand's middle; <see cref="kind"/> how it was placed (<see cref="SupperTable"/>'s kinds).</summary>
    public struct SupperTableSpot
    {
        public float x, z, ax, az, len, standX, standZ;
        public int kind;
        /// <summary>The head end's middle (by the stand) and the foot end's.</summary>
        public float HeadX => x - ax * len * 0.5f;
        public float HeadZ => z - az * len * 0.5f;
        /// <summary>The way across the table (a bench's side, +1 or −1 along it).</summary>
        public float CrossX => -az;
        public float CrossZ => ax;
    }

    /// <summary>
    /// #986 (docs/design/animation-specs.md B93.0): the long table and the cooking stand on the church forecourt, beside the lane from the
    /// church door to the green, never across it; when the forecourt is too narrow for it along the lane, across its far side; else on the
    /// green's rim beside it; an old centre (no kept church ground) puts it on its church square, else on the green beside the well. Pure:
    /// the planner sends the pot night's eaters and the cook to it (LifePlanner.SupperTableOn), the view draws it (CampLife.SupperTable)
    /// and seats people on its benches (<see cref="Seat"/>). Never on a lot (the church square's own ground excepted), a building's rectangle
    /// (the open well too), the market plaza, water, rock, the church square's furniture or the door lane. Every number [est].
    /// </summary>
    public static class SupperTable
    {
        /// <summary>How it was placed: beside the lane along the forecourt; across the forecourt's far side; on the green's rim; on the green
        /// (an old centre).</summary>
        public const int Along = 0, Across = 1, GreenRim = 2, OnGreen = 3;
        /// <summary>The camp long table's mesh scale (View ConsequenceMeshes.Scale): the table is that mesh, drawn the same size.</summary>
        public const float MeshScale = 1.5f;
        /// <summary>The table's length: B74's 0.44 + 0.04 a board (at most 12), at the mesh scale.</summary>
        public static float LengthFor(int boards) => (0.44f + 0.04f * Math.Clamp(boards, 0, 12)) * MeshScale;
        /// <summary>The benches' distance out from the table's middle line (PropGeo.BenchOut) and a bench's top (PropGeo.BenchTop).</summary>
        public const float BenchOut = 0.085f * MeshScale, BenchTop = 0.046f * MeshScale;
        /// <summary>Half the footprint across: a bench out, the bench and a sitter's back; buildings keep <see cref="Clear"/> more.</summary>
        public const float HalfDeep = BenchOut + 0.03f + 0.03f;
        /// <summary>The stand's middle out past the head end, and its footprint (the stone ring, the cook's spot round it).</summary>
        public const float StandOut = 0.16f, StandR = 0.12f;
        /// <summary>The cook stands this far from the pot's middle (MealDirector.CookStandOff).</summary>
        public const float CookOff = 0.16f;
        /// <summary>The door lane's half width (B93.0: 0.15 u) and a margin.</summary>
        public const float LaneHalf = 0.075f + 0.02f;
        /// <summary>A seat's spacing along a bench, the first seat in from the head end, and how far the overflow stands past the foot.</summary>
        public const float SeatGap = 0.1f, SeatIn = 0.08f;
        /// <summary>A building's rectangle is grown by this much (people walk round the table).</summary>
        public const float Clear = 0.04f;
        /// <summary>The ground under the table may not rise more than this end to end.</summary>
        public const float MaxRise = 0.06f;

        /// <summary>The "Feast: add a year's board" cheat's extra boards (View CampLife.CheatBoards sets it too).</summary>
        public static int DebugBoards;
        /// <summary>The table's boards now: one a year after the first feast (B74), at most 12.</summary>
        public static int Boards(SimCore sim) => Math.Clamp(Math.Max(0, sim.RitualTimes(RitualKind.Feast) - 1) + DebugBoards, 0, 12);

        /// <summary>The box's supper table now: from the village on, on a settled box, where it fits (false: the camp, or nowhere it fits).</summary>
        public static bool For(SimCore sim, out SupperTableSpot spot)
        {
            spot = default;
            if (sim == null || sim.State.era < Era.Village || sim.Settlement == null || !sim.Config.settle) return false;
            return Find(sim.Settlement, LengthFor(Boards(sim)), out spot);
        }

        /// <summary>Probe for the placement tests and the "show the spot" cheat: why the last candidates failed.</summary>
        public static Action<string> Debug;

        static readonly Dictionary<Settlement, (int key, bool ok, SupperTableSpot spot)> cache = new();

        /// <summary>The table's spot for a table of <paramref name="len"/> (false: nowhere it fits; the supper stays on the green).</summary>
        public static bool Find(Settlement st, float len, out SupperTableSpot spot)
        {
            spot = default;
            if (st == null || st.Map == null) return false;
            var sq = st.ChurchSquare(); var ch = st.Church();
            int key = HashCode.Combine(st.Lots.Count, sq != null ? sq.id * 31 + (int)(sq.w * 100f) + (int)(sq.d * 1000f) : 0, ch != null ? ch.id : 0, (int)(len * 1000f), st.State.churchGround,
                Placer.GrowingCentre ? st.GrownCentre().hash : 0); // #1057: the grown green moves with the people (by the season)
            lock (cache)
                if (cache.TryGetValue(st, out var c) && c.key == key) { spot = c.spot; return c.ok; }
            bool ok = Place(st, len, out spot);
            lock (cache) cache[st] = (key, ok, spot);
            return ok;
        }

        /// <summary>Seat <paramref name="i"/> (0 at the head, then the other bench, then one down): where a sitter sits and the way they
        /// face (across the table). Past the benches' seats: the overflow stands round the table's foot, facing the table.</summary>
        public static void Seat(in SupperTableSpot t, int i, out float x, out float z, out float faceX, out float faceZ, out bool onBench)
        {
            int rows = Rows(t);
            if (i < rows * 2)
            {
                int row = i / 2, side = (i & 1) == 0 ? 1 : -1;
                float along = SeatIn + row * SeatGap;
                float mx = t.HeadX + t.ax * along, mz = t.HeadZ + t.az * along;
                x = mx + t.CrossX * side * BenchOut; z = mz + t.CrossZ * side * BenchOut;
                faceX = mx; faceZ = mz; onBench = true;
                return;
            }
            int k = i - rows * 2;
            float fx = t.x + t.ax * t.len * 0.5f, fz = t.z + t.az * t.len * 0.5f;
            float out1 = 0.12f + (k / 5) * 0.1f, across = ((k % 5) - 2) * 0.09f;
            x = fx + t.ax * out1 + t.CrossX * across; z = fz + t.az * out1 + t.CrossZ * across;
            faceX = t.x; faceZ = t.z; onBench = false;
        }

        /// <summary>The seats a bench has (one a side per row).</summary>
        public static int Rows(in SupperTableSpot t) => Math.Max(1, (int)((t.len - SeatIn * 2f) / SeatGap) + 1);

        /// <summary>Where the cook stands at the stand: on the side away from the table's head, turned to the camera's side (−z) [est].</summary>
        public static void CookSpot(in SupperTableSpot t, out float x, out float z)
        {
            // away from the table and toward the front glass, so the Keeper sees the cook's work and the table behind
            float ox = -t.ax, oz = -t.az;
            float cx = t.CrossX, cz = t.CrossZ; if (cz > 0f) { cx = -cx; cz = -cz; }
            float dx = ox * 0.4f + cx * 0.9f, dz = oz * 0.4f + cz * 0.9f, n = MathF.Sqrt(dx * dx + dz * dz);
            x = t.standX + dx / n * CookOff; z = t.standZ + dz / n * CookOff;
        }

        static readonly float[] RimRadii = { SiteMap.GreenR - 0.12f, SiteMap.GreenR - 0.18f, SiteMap.GreenR - 0.06f, SiteMap.GreenR + 0.05f };
        /// <summary>#1057: the green has grown past its old circle: the table may stand out on it too (the walkable test keeps it on open ground).</summary>
        static readonly float[] GrownRadii = { SiteMap.GreenR - 0.12f, SiteMap.GreenR - 0.18f, SiteMap.GreenR - 0.06f, SiteMap.GreenR + 0.05f, SiteMap.GreenR + 0.15f, SiteMap.GreenR + 0.25f };
        // ================================================================== placing
        static bool Place(Settlement st, float len, out SupperTableSpot result)
        {
            SupperTableSpot best = default;
            var map = st.Map;
            var sq = st.ChurchSquare(); var ch = st.Church();
            float cx, cz, fx, fz, hw, hd; bool frame;
            if (sq != null && ch != null) { ch.Front(out fx, out fz); cx = sq.x; cz = sq.z; hw = sq.w * 0.5f; hd = sq.d * 0.5f; frame = true; }
            else if (st.ChurchForecourt is { } f)
            {
                float r = f.yaw * (MathF.PI / 180f);
                fx = -MathF.Sin(r); fz = -MathF.Cos(r); cx = f.x; cz = f.z; hw = f.w * 0.5f; hd = f.d * 0.5f; frame = true;
            }
            else { fx = 0f; fz = -1f; cx = map.greenX; cz = map.greenZ; hw = hd = 0f; frame = false; }
            float ux = -fz, uz = fx; // across the forecourt
            float past = Placer.GrowingCentre ? 0.05f : 0.25f; // #1057: on the grown green people walk every way; the lane is the forecourt's
            var lane = frame ? (cx - fx * hd, cz - fz * hd, cx + fx * (hd + past), cz + fz * (hd + past)) : default;
            var furniture = new List<SquareSpot>(); SquareFurniture.Of(st, furniture);
            var rects = new List<(float x, float z, float c, float s, float hw, float hd, LotKind k)>();
            foreach (var l in st.Lots)
            {
                if (l.retired || l.kind == LotKind.ChurchSquare) continue;
                float yr = l.yaw * MathF.PI / 180f;
                rects.Add((l.x, l.z, MathF.Cos(yr), MathF.Sin(yr), 0.5f * l.w + Clear, 0.5f * l.d + Clear, l.kind));
            }
            float bestScore = float.MaxValue; bool found = false;
            void Try(float tx, float tz, float ax, float az, int kind, float score)
            {
                if (score >= bestScore) return;
                var t = new SupperTableSpot { x = tx, z = tz, ax = ax, az = az, len = len, kind = kind };
                t.standX = t.HeadX - ax * StandOut; t.standZ = t.HeadZ - az * StandOut;
                string why = Blocked(st, map, t, frame, lane, furniture, rects);
                if (why != null) { Debug?.Invoke($"{kind} ({tx:0.00},{tz:0.00}): {why}"); return; }
                best = t; bestScore = score; found = true;
            }
            // the camera looks across the box from the front glass (−z): the near side of the lane first
            float near = uz <= 0f ? 1f : -1f;
            if (frame)
            {
                foreach (float side in new[] { near, -near })
                {
                    float sidePen = side == near ? 0f : 0.15f;
                    // A: along the lane, the head (and the stand) at the green end
                    float u = side * (LaneHalf + HalfDeep + 0.01f);
                    for (float v = -hd + len * 0.5f - 0.24f; v <= hd + 0.35f; v += 0.04f)
                        Try(cx + ux * u + fx * v, cz + uz * u + fz * v, -fx, -fz, Along, sidePen + Math.Abs(v) * 0.5f + Math.Max(0f, v + len * 0.5f - hd) * 0.6f);
                    // B: across the forecourt, out to the side of the lane, the head at the lane
                    float u2 = side * (LaneHalf + StandOut + StandR + len * 0.5f + 0.01f);
                    for (float v = -hd + HalfDeep; v <= hd + 0.35f; v += 0.04f)
                        Try(cx + ux * u2 + fx * v, cz + uz * u2 + fz * v, ux * side, uz * side, Across, 1f + sidePen + Math.Abs(v) * 0.5f);
                }
            }
            // C: on the green's rim (beside the forecourt, else anywhere round), tangent to it, the head toward the forecourt
            float baseA = frame ? MathF.Atan2(cz - map.greenZ, cx - map.greenX) : MathF.Atan2(-1f, 0f);
            for (int k = 0; k <= 36; k++)
                foreach (int sgn in new[] { 1, -1 })
                {
                    if (k == 0 && sgn < 0) continue;
                    float a = baseA + sgn * k * 5f * (MathF.PI / 180f);
                    foreach (float rr in Placer.GrowingCentre ? GrownRadii : RimRadii)
                        foreach (int dir in new[] { sgn, -sgn })
                        {
                            float tx = map.greenX + MathF.Cos(a) * rr, tz = map.greenZ + MathF.Sin(a) * rr;
                            float tax = MathF.Sin(a) * dir, taz = -MathF.Cos(a) * dir; // tangent; dir == sgn: the head toward the forecourt's side
                            Try(tx, tz, tax, taz, frame ? GreenRim : OnGreen, 2f + k * 0.05f + (dir == sgn ? 0f : 0.1f) + Math.Abs(rr - (SiteMap.GreenR - 0.12f)) * 2f);
                        }
                }
            if (!found && Placer.GrowingCentre)
            {   // #1057 D: anywhere out on the grown green (it reaches well past the old circle), nearest the church's side first
                var g = GrowingGreen.Of(st);
                var nearGreen = new bool[SiteMap.N]; // the grown green and the free ground just past its edge (a crowded town's green is full)
                for (int c = 0; c < SiteMap.N; c++)
                {
                    if (!g.open[c]) continue;
                    nearGreen[c] = true;
                    int ci = SiteMap.I(c), cj = SiteMap.J(c), rr = (int)MathF.Ceiling(0.35f / SiteMap.Cell);
                    for (int dj = -rr; dj <= rr; dj++)
                        for (int di = -rr; di <= rr; di++)
                        {
                            int ni = ci + di, nj = cj + dj;
                            if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ || di * di + dj * dj > rr * rr) continue;
                            int n = SiteMap.Index(ni, nj);
                            if (map.lot[n] == 0 && !map.Water(n)) nearGreen[n] = true;
                        }
                }
                for (int c = 0; c < SiteMap.N; c++)
                {
                    if (!nearGreen[c]) continue;
                    float tx = SiteMap.CXc(c), tz = SiteMap.CZc(c);
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * MathF.PI / 8f;
                        Try(tx, tz, MathF.Cos(a), MathF.Sin(a), OnGreen, 4f + Terrain.Dist(tx, tz, cx, cz));
                        Try(tx, tz, -MathF.Cos(a), -MathF.Sin(a), OnGreen, 4.05f + Terrain.Dist(tx, tz, cx, cz));
                    }
                }
            }
            result = best;
            return found;
        }

        /// <summary>Why the table at <paramref name="t"/> can't stand there (null: it can).</summary>
        static string Blocked(Settlement st, SiteMap map, in SupperTableSpot t, bool frame, (float x0, float z0, float x1, float z1) lane,
            List<SquareSpot> furniture, List<(float x, float z, float c, float s, float hw, float hd, LotKind k)> rects)
        {
            float hmin = float.MaxValue, hmax = float.MinValue;
            // sample the table's footprint (benches and sitters) and the stand's ring
            for (int i = 0; i <= 8; i++)
                for (int j = -2; j <= 2; j++)
                {
                    float along = -t.len * 0.5f + t.len * i / 8f, across = HalfDeep * j / 2f;
                    float px = t.x + t.ax * along + t.CrossX * across, pz = t.z + t.az * along + t.CrossZ * across;
                    string w = PointBlocked(st, map, px, pz, frame, lane, furniture, rects);
                    if (w != null) return w;
                    int c = SiteMap.CellAt(px, pz); float h = map.height[c]; hmin = Math.Min(hmin, h); hmax = Math.Max(hmax, h);
                }
            for (int i = 0; i < 8; i++)
            {
                float a = i * MathF.PI / 4f;
                string w = PointBlocked(st, map, t.standX + MathF.Cos(a) * StandR, t.standZ + MathF.Sin(a) * StandR, frame, lane, furniture, rects);
                if (w != null) return "stand: " + w;
            }
            string ws = PointBlocked(st, map, t.standX, t.standZ, frame, lane, furniture, rects);
            if (ws != null) return "stand: " + ws;
            if (hmax - hmin > MaxRise) return "steep";
            return null;
        }

        static string PointBlocked(Settlement st, SiteMap map, float x, float z, bool frame, (float x0, float z0, float x1, float z1) lane,
            List<SquareSpot> furniture, List<(float x, float z, float c, float s, float hw, float hd, LotKind k)> rects)
        {
            const float mx = Terrain.HX - Terrain.GlassMargin, mz = Terrain.HZ - Terrain.GlassMargin;
            if (Math.Abs(x) > mx || Math.Abs(z - Terrain.CZ) > mz) return "glass";
            int c = SiteMap.CellAt(x, z);
            if (c < 0) return "outside";
            if (map.Water(c) || map.Rock(c)) return "water or rock";
            int lot = map.lot[c];
            if (lot != 0 && lot != Settlement.ChurchSquareLotId) return "lot";
            if (lot == 0 && st.WalkCost(c) == 0) return "not walkable";
            if (frame && SegDist(x, z, lane.x0, lane.z0, lane.x1, lane.z1) < LaneHalf) return "door lane";
            foreach (var f in furniture) if (f.Covers(x, z, 0.03f)) return "square furniture";
            foreach (var r in rects)
            {
                float dx = x - r.x, dz = z - r.z;
                if (Math.Abs(dx * r.c + dz * r.s) <= r.hw && Math.Abs(-dx * r.s + dz * r.c) <= r.hd) return "building " + r.k;
                if (Math.Abs(dx * r.c - dz * r.s) <= r.hw && Math.Abs(dx * r.s + dz * r.c) <= r.hd) return "building " + r.k;
            }
            return null;
        }

        /// <summary>The distance from (px, pz) to the segment (x0, z0)–(x1, z1).</summary>
        public static float SegDist(float px, float pz, float x0, float z0, float x1, float z1)
        {
            float vx = x1 - x0, vz = z1 - z0, l2 = vx * vx + vz * vz;
            float u = l2 < 1e-9f ? 0f : Math.Clamp(((px - x0) * vx + (pz - z0) * vz) / l2, 0f, 1f);
            float dx = px - (x0 + vx * u), dz = pz - (z0 + vz * u);
            return MathF.Sqrt(dx * dx + dz * dz);
        }

        /// <summary>Is (x, z) on the table's footprint or the stand's ring (grown by <paramref name="pad"/>)? The planner's rings and the dance keep off it.</summary>
        public static bool Covers(in SupperTableSpot t, float x, float z, float pad)
        {
            float dx = x - t.x, dz = z - t.z;
            float along = dx * t.ax + dz * t.az, across = dx * t.CrossX + dz * t.CrossZ;
            if (Math.Abs(along) <= t.len * 0.5f + pad && Math.Abs(across) <= BenchOut + 0.03f + pad) return true;
            float sx = x - t.standX, sz = z - t.standZ;
            return sx * sx + sz * sz <= (0.09f + pad) * (0.09f + pad);
        }
    }
}
