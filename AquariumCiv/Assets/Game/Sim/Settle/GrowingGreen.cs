using System;
using System.Collections.Generic;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>
    /// #1057 prototype (owner 2026-12-19: "a unified flow that starts organically, grows organically"): the box's centre as one open
    /// ground that grows. In the camp it is the trodden ground round the fire; from the village on it is the green, reaching out over the
    /// free ground round its middle as the people grow (never under a building, a yard or the commons, never on water, rock or steep
    /// ground), and always taking in the church's and the market's squares on its rim (their doorsteps join it). A free middle is kept for
    /// the evenings, the dances and the festivals. In the town the cobbles creep in from its edge over the years, the middle last.
    /// Pure and derived (nothing saved): the settlement and the clock in, cells out.
    /// </summary>
    public static class GrowingGreen
    {
        /// <summary>[est] how far the open ground reaches from the green's middle: the camp's trodden ring, the village green (it grows
        /// with the people), the town's centre.</summary>
        public const float CampR0 = 0.25f, CampPerHead = 0.008f, CampMax = 0.38f;
        public const float VillageR0 = SiteMap.GreenR, VillagePerHead = 0.02f, VillageMax = 0.7f;
        public const float TownR0 = 0.75f, TownPerHead = 0.01f, TownMax = 1.0f;
        /// <summary>[est] the free middle's radius (nothing stands there: no stall, no bench, no well).</summary>
        public const float MiddleR = 0.18f;
        /// <summary>[est] the steepest ground it takes in; how close a cell's middle may come to a building.</summary>
        public const float MaxSlope = 0.35f, Clear = 0.04f;
        /// <summary>[est] town years for the cobbles to creep one cell (0.1 u) further in from the edge.</summary>
        public const float YearsPerCell = 8f;
        /// <summary>[est] how much the reach wanders round the green (a share of it, smooth over 8 sectors), and how much farther a
        /// sloping cell counts (it follows the ground: less up a bank).</summary>
        public const float Wander = 0.22f, SlopeCost = 1.5f;

        public sealed class Shape
        {
            public readonly bool[] open = new bool[SiteMap.N];
            public readonly bool[] paved = new bool[SiteMap.N];
            /// <summary>Cells from the edge (1 = on the edge), 0 = not open.</summary>
            public readonly int[] depth = new int[SiteMap.N];
            public float reach, middleX, middleZ, middleR;
            public int cells, pavedCells;
            internal float[] outline; // Outline's result for this shape (a shape is made again whenever what it reads changes)
            /// <summary>A hash of the open and paved cells: what the town's centres read (they are worked out again only when it changes).</summary>
            public int hash;
        }

        /// <summary>The settlement's centre now: its era, people and town years (Sim.State.eraStartMonth).</summary>
        public static Shape Of(Settlement st) => st.GrownCentre();

        /// <summary>The open ground as one smooth outline round the green's middle (radii at <see cref="TownSquare.OutlineSteps"/> even
        /// angles, as <see cref="TownSquare.Outline"/>): a ray runs while it is on open ground, then the radii are smoothed and never past
        /// a building. Pure; the view draws the green (and the town's cobbles) from it.</summary>
        public static float[] Outline(Settlement st, Shape s)
        {
            if (s.outline != null) return (float[])s.outline.Clone();
            int n = TownSquare.OutlineSteps;
            var raw = new float[n];
            var map = st.Map; float gx = map.greenX, gz = map.greenZ;
            float far = 0f; // the farthest open cell: no ray runs past it, no lot beyond it matters
            for (int c = 0; c < SiteMap.N; c++) if (s.open[c]) far = Math.Max(far, Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), gx, gz));
            far += SiteMap.Cell;
            var lots = new System.Collections.Generic.List<Lot>();
            foreach (var l in st.Lots)
                if (!l.retired && !l.open && l.kind != LotKind.Camp && !Settlement.IsSquareLot(l.id) && Terrain.Dist(l.x, l.z, gx, gz) < far + l.w + l.d) lots.Add(l);
            bool OnLot(float x, float z)
            {
                foreach (var l in lots)
                {
                    float yaw = l.yaw * (MathF.PI / 180f), cs = MathF.Cos(yaw), sn = MathF.Sin(yaw), dx = x - l.x, dz = z - l.z;
                    if (MathF.Abs(dx * cs - dz * sn) < l.w * 0.5f + TownSquare.LotGap && MathF.Abs(dx * sn + dz * cs) < l.d * 0.5f + TownSquare.LotGap) return true;
                }
                return false;
            }
            var stopped = new bool[n];
            for (int k = 0; k < n; k++)
            {
                float a = k * 2f * MathF.PI / n, ca = MathF.Cos(a), sa = MathF.Sin(a), last = SiteMap.Cell, cellEnd = 0f;
                bool hitLot = false;
                for (float d = 0.01f; d < far; d += 0.01f)
                {
                    float x = gx + ca * d, z = gz + sa * d;
                    if (OnLot(x, z)) { hitLot = true; break; }
                    int c = SiteMap.CellAt(x, z);
                    if (c < 0 || !s.open[c]) { cellEnd = d - 0.01f + SiteMap.Cell * 0.5f; break; }
                    last = d;
                }
                // a ray that leaves the open cells runs on to the cell's edge (half a cell), unless a lot stops it first
                if (!hitLot && cellEnd > last)
                    for (float d = last + 0.01f; d <= cellEnd; d += 0.01f) { if (OnLot(gx + ca * d, gz + sa * d)) { hitLot = true; break; } last = d; }
                raw[k] = last; stopped[k] = hitLot;
            }
            var t = (float[])raw.Clone();
            for (int pass = 0; pass < 4; pass++)
            {
                var o = (float[])t.Clone();
                for (int k = 0; k < n; k++) t[k] = (o[(k + n - 1) % n] + 2f * o[k] + o[(k + 1) % n]) * 0.25f;
            }
            var r = new float[n];
            for (int k = 0; k < n; k++) r[k] = Math.Min(t[k], raw[k] + (stopped[k] ? 0f : TownSquare.SmoothOver));
            // as TownSquare's outline (#919): ease the edge in where a neighbour stops short, so it never steps (only ever in)
            for (bool moved = true; moved;)
            {
                moved = false;
                for (int k = 0; k < n; k++)
                {
                    float lim = Math.Min(r[(k + n - 1) % n], r[(k + 1) % n]) + TownSquare.MaxStep;
                    if (r[k] > lim + 1e-5f) { r[k] = lim; moved = true; }
                }
            }
            s.outline = r;
            return (float[])r.Clone();
        }

        /// <summary>The unpaved middle of a town's centre (the cobbles have not reached it): its middle and radius (0: all paved).</summary>
        public static float GrassMiddle(Shape s, out float x, out float z)
        {
            x = s.middleX; z = s.middleZ;
            int c = SiteMap.CellAt(x, z);
            if (c < 0 || s.paved[c]) return 0f;
            int deepest = s.depth[c], paved = 0;
            for (int k = 0; k < SiteMap.N; k++) if (s.paved[k] && s.depth[k] > paved) paved = s.depth[k];
            return Math.Max(0f, (deepest - paved) * SiteMap.Cell);
        }

        public static float Reach(Era era, int population)
        {
            switch (era)
            {
                case Era.Camp: return Math.Min(CampMax, CampR0 + CampPerHead * population);
                case Era.Village: return Math.Min(VillageMax, VillageR0 + VillagePerHead * Math.Max(0, population - 8));
                default: return Math.Min(TownMax, TownR0 + TownPerHead * Math.Max(0, population - 20));
            }
        }

        public static Shape Compute(Settlement st, Era era, int population, float townYears)
        {
            var s = Build(st, era, population, townYears);
            int h = 17;
            unchecked { for (int c = 0; c < SiteMap.N; c++) if (s.open[c]) h = h * 31 + c * 2 + (s.paved[c] ? 1 : 0); }
            s.hash = h;
            return s;
        }
        static Shape Build(Settlement st, Era era, int population, float townYears)
        {
            var map = st.Map; var s = new Shape(); s.reach = Reach(era, population);
            float gx = map.greenX, gz = map.greenZ;
            var squares = new List<Lot>();
            foreach (var l in st.Lots) if (!l.retired && Settlement.IsSquareLot(l.id)) squares.Add(l);
            bool Free(int c)
            {
                if (map.Water(c) || map.pond[c] || map.Rock(c) || map.CommonsAt(c) || map.YardAt(c) || map.slope[c] > MaxSlope) return false;
                int lot = map.st.lot[c];
                if (lot != 0 && !Settlement.IsSquareLot(lot)) return false;
                float x = SiteMap.CXc(c), z = SiteMap.CZc(c);
                foreach (var o in st.Lots)
                {
                    if (o.retired || o.open || Settlement.IsSquareLot(o.id)) continue;
                    if (SiteMap.RectGap(o.x, o.z, o.yaw, o.w, o.d, x, z, 0f, 0.001f, 0.001f) < Clear) return false;
                }
                return true;
            }
            // the reach wanders round the green (one smooth roll per box), so the edge is never a circle
            var roll = new float[8];
            for (int k = 0; k < 8; k++) roll[k] = Terrain.Hash3(st.Seed * 31 + 1057, k, 7) * 2f - 1f;
            float ReachAt(float x, float z)
            {
                float a = MathF.Atan2(z - gz, x - gx) / (2f * MathF.PI) * 8f; if (a < 0f) a += 8f;
                int k0 = (int)a % 8, k1 = (k0 + 1) % 8; float t = a - (int)a; t = t * t * (3f - 2f * t);
                return s.reach * (1f + Wander * (roll[k0] + (roll[k1] - roll[k0]) * t));
            }
            bool Wanted(int c)
            {
                float x = SiteMap.CXc(c), z = SiteMap.CZc(c);
                if (Terrain.Dist(x, z, gx, gz) * (1f + SlopeCost * map.slope[c]) <= ReachAt(x, z)) return true;
                int lot = map.st.lot[c];
                if (lot != 0 && Settlement.IsSquareLot(lot)) return true; // the church's and the market's squares on the rim
                foreach (var k in st.KeptChurchGround()) if (SiteMap.RectGap(k.x, k.z, k.yaw, k.w, k.d, x, z, 0f, 0.001f, 0.001f) < 0.02f) return true; // room kept for the church: green till it comes
                if (st.ChurchForecourt is { } f && st.Church() == null && SiteMap.RectGap(f.x, f.z, f.yaw, f.w, f.d, x, z, 0f, 0.001f, 0.001f) < 0.02f) return true;
                if (!st.Has(LotKind.Market) && st.MarketGround is { } mg && SiteMap.RectGap(mg.x, mg.z, mg.yaw, mg.w, mg.d, x, z, 0f, 0.001f, 0.001f) < 0.02f) return true; // the hall's room, green till it comes
                if (!st.Has(LotKind.Plaza) && st.MarketStallGround is { } ms && SiteMap.RectGap(ms.x, ms.z, ms.yaw, ms.w, ms.d, x, z, 0f, 0.001f, 0.001f) < 0.02f) return true;
                foreach (var q in squares) if (SiteMap.RectGap(q.x, q.z, q.yaw, q.w, q.d, x, z, 0f, 0.001f, 0.001f) < 0.08f) return true; // and a hand round them
                return false;
            }
            // flood out from the middle over free, wanted ground
            int start = SiteMap.CellAt(gx, gz);
            if (start < 0) return s;
            var q0 = new Queue<int>(); q0.Enqueue(start); s.open[start] = true;
            while (q0.Count > 0)
            {
                int c = q0.Dequeue(), i = SiteMap.I(c), j = SiteMap.J(c);
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        if ((di == 0) == (dj == 0)) continue; // four ways
                        int ni = i + di, nj = j + dj;
                        if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                        int n = SiteMap.Index(ni, nj);
                        if (s.open[n] || !Wanted(n) || !Free(n)) continue;
                        s.open[n] = true; q0.Enqueue(n);
                    }
            }
            // depth from the edge (a cell next to anything not open is 1)
            var q1 = new Queue<int>();
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (!s.open[c]) continue;
                s.cells++;
                int i = SiteMap.I(c), j = SiteMap.J(c); bool edge = false;
                for (int dj = -1; dj <= 1 && !edge; dj++)
                    for (int di = -1; di <= 1 && !edge; di++)
                    {
                        int ni = i + di, nj = j + dj;
                        if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ || !s.open[SiteMap.Index(ni, nj)]) edge = true;
                    }
                if (edge) { s.depth[c] = 1; q1.Enqueue(c); }
            }
            int deepest = start;
            while (q1.Count > 0)
            {
                int c = q1.Dequeue(), i = SiteMap.I(c), j = SiteMap.J(c);
                if (s.depth[c] > s.depth[deepest]) deepest = c;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int ni = i + di, nj = j + dj;
                        if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                        int n = SiteMap.Index(ni, nj);
                        if (!s.open[n] || s.depth[n] != 0) continue;
                        s.depth[n] = s.depth[c] + 1; q1.Enqueue(n);
                    }
            }
            // the free middle: the ground deepest inside, nearest the green's middle among the deepest
            int best = deepest; float bestD = float.MaxValue;
            for (int c = 0; c < SiteMap.N; c++)
                if (s.open[c] && s.depth[c] == s.depth[deepest])
                {
                    float d = Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), gx, gz);
                    if (d < bestD) { bestD = d; best = c; }
                }
            s.middleX = SiteMap.CXc(best); s.middleZ = SiteMap.CZc(best);
            s.middleR = Math.Min(MiddleR, Math.Max(0.05f, (s.depth[deepest] - 1) * SiteMap.Cell));
            // the cobbles: a town only, creeping in from the edge
            if (era >= Era.Town)
            {
                int reach = 1 + (int)(Math.Max(0f, townYears) / YearsPerCell);
                for (int c = 0; c < SiteMap.N; c++)
                    if (s.open[c] && s.depth[c] <= reach) { s.paved[c] = true; s.pavedCells++; }
            }
            return s;
        }
    }
}
