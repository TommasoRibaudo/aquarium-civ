using System;
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim
{
    /// <summary>
    /// #861 (animation-specs B83.0 "a bigger square as the town grows"): the town's square, the green's centre paved. A town paves the green
    /// (<see cref="SiteMap.GreenR"/>, as before); a grown town (<see cref="GrownAt"/> people and up) widens the paving to <see cref="GrownR"/>,
    /// <b>only over free cells</b>: never under a lot or next to one, a yard or the commons, water, rock, or the founder
    /// statue's clear ring, so no building ever moves (nothing here is saved or placed: the view draws it, the planner rings people on it).
    /// Between the paving and the first lots stays the green's grass edge (<see cref="EdgeR"/>). Pure: the settlement in, cells out.
    /// </summary>
    public static class TownSquare
    {
        /// <summary>B83.0 [est]: the grown town's population, its paving radius, and how far past the paving the grass edge's ring stands.</summary>
        public const int GrownAt = 34;
        public const float GrownR = 0.55f, EdgeOut = 0.12f;
        /// <summary>Cheat ("Square: next size"): true shows the grown square, false the town's, null by the population.</summary>
        public static bool? DebugGrown;

        public static bool Grown(int population) => DebugGrown ?? population >= GrownAt;
        /// <summary>The paving's radius from the green's centre.</summary>
        public static float Radius(int population) => Grown(population) ? GrownR : SiteMap.GreenR;
        /// <summary>The grass edge's ring (where the small groups sit some warm evenings, B83.0), just past the paving.</summary>
        public static float EdgeR(int population) => Radius(population) + EdgeOut;

        /// <summary>The cells paved beyond the green's own (empty below the grown size). <paramref name="statue"/>: the founder's statue, if it
        /// stands (its footprint and clear margin stay grass).</summary>
        public static void GrownCells(Settlement st, int population, (float x, float z)? statue, List<int> into)
        {
            into.Clear();
            if (st != null && Settle.Placer.GrowingCentre)
            {   // #1057: the town's centre is the grown green (all of it walked; the cobbles creep in on the view's side)
                if (st.Era < Era.Town) return;
                var g = Settle.GrowingGreen.Of(st);
                float sr = StatueSpot.Footprint * 0.5f * 1.4143f + StatueSpot.Clear;
                for (int c = 0; c < SiteMap.N; c++)
                {
                    if (!g.open[c] || st.Map.Green(c) || st.Map.lot[c] != 0) continue;
                    if (statue.HasValue && Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), statue.Value.x, statue.Value.z) < sr + SiteMap.Cell * 0.5f) continue;
                    into.Add(c);
                }
                return;
            }
            if (st == null || !Grown(population)) return;
            var map = st.Map;
            float gx = map.greenX, gz = map.greenZ;
            float statueR = StatueSpot.Footprint * 0.5f * 1.4143f + StatueSpot.Clear;
            int ci = SiteMap.I(SiteMap.CellAt(gx, gz)), cj = SiteMap.J(SiteMap.CellAt(gx, gz));
            int reach = (int)Math.Ceiling(GrownR / SiteMap.Cell) + 1;
            for (int dj = -reach; dj <= reach; dj++)
                for (int di = -reach; di <= reach; di++)
                {
                    int i = ci + di, j = cj + dj;
                    if (i < 0 || j < 0 || i >= SiteMap.NX || j >= SiteMap.NZ) continue;
                    int c = SiteMap.Index(i, j);
                    float x = SiteMap.CXc(c), z = SiteMap.CZc(c);
                    float d = Terrain.Dist(x, z, gx, gz);
                    if (d > GrownR || map.Green(c)) continue; // the green itself is paved already
                    if (!Free(map, c)) continue;
                    if (statue.HasValue && Terrain.Dist(x, z, statue.Value.x, statue.Value.z) < statueR + SiteMap.Cell * 0.5f) continue;
                    into.Add(c);
                }
        }

        /// <summary>A cell the grown paving may take: open land, no lot or yard on it or beside it, no commons, water or rock. A path's end may be
        /// paved over (the ways run into the square); its edge beside a lot or yard stays, as the lot does.</summary>
        public static bool Free(SiteMap map, int c)
        {
            if (map.lot[c] != 0 || map.Water(c) || map.pond[c] || map.Rock(c) || map.CommonsAt(c) || map.YardAt(c) || map.ring[c] != 0) return false;
            int i = SiteMap.I(c), j = SiteMap.J(c);
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int ni = i + di, nj = j + dj;
                    if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) return false;
                    int n = SiteMap.Index(ni, nj);
                    if (map.lot[n] != 0 || map.YardAt(n)) return false; // beside a lot or a yard (the paving stops short of them)
                }
            return true;
        }

        /// <summary>#861 step 1: the town square's paving as one smooth outline: radii from the green's centre at <see cref="OutlineSteps"/>
        /// even angles (the first along +x, counter-clockwise toward +z). A ray is paved while it is on the green's paving
        /// (<see cref="SiteMap.GreenR"/> + <see cref="GreenPaveOut"/>) or on a grown cell (<see cref="GrownCells"/> without the statue: the paving
        /// runs under it), and stops <see cref="LotGap"/> short of any building's lot (a house by the green used to stand on its round paving's
        /// edge). The radii are then smoothed round the ring and kept within <see cref="SmoothOver"/> of the cells they came from (never past
        /// a lot's stop), so the edge is one smooth line that stops short of every lot and yard. Pure; the view builds the slab from it.</summary>
        public static float[] Outline(Settlement st, int population)
        {
            var r = new float[OutlineSteps];
            float baseR = SiteMap.GreenR + GreenPaveOut;
            for (int k = 0; k < OutlineSteps; k++) r[k] = baseR;
            if (st == null) return r;
            if (Settle.Placer.GrowingCentre) return Settle.GrowingGreen.Outline(st, Settle.GrowingGreen.Of(st)); // #1057
            var cells = new List<int>();
            GrownCells(st, population, null, cells);
            var grown = new HashSet<int>(cells);
            var map = st.Map;
            float gx = map.greenX, gz = map.greenZ;
            var lots = new List<Lot>();
            foreach (var l in st.Lots)
                if (!l.retired && !l.open && l.kind != LotKind.Camp && !Settlement.IsSquareLot(l.id) && Terrain.Dist(l.x, l.z, gx, gz) < GrownR + l.w + l.d) lots.Add(l);
            bool OnLot(float x, float z)
            {
                foreach (var l in lots)
                {
                    float yaw = l.yaw * (MathF.PI / 180f), cs = MathF.Cos(yaw), sn = MathF.Sin(yaw), dx = x - l.x, dz = z - l.z;
                    if (MathF.Abs(dx * cs - dz * sn) < l.w * 0.5f + LotGap && MathF.Abs(dx * sn + dz * cs) < l.d * 0.5f + LotGap) return true;
                }
                return false;
            }
            var raw = new float[OutlineSteps];
            var stopped = new bool[OutlineSteps];
            for (int k = 0; k < OutlineSteps; k++)
            {
                float a = k * 2f * MathF.PI / OutlineSteps, ca = MathF.Cos(a), sa = MathF.Sin(a);
                float last = 0f;
                for (float d = 0.01f; d < GrownR + SiteMap.Cell; d += 0.01f)
                {
                    float x = gx + ca * d, z = gz + sa * d;
                    if (OnLot(x, z)) { stopped[k] = true; break; }
                    if (d > baseR)
                    {
                        int c = SiteMap.CellAt(x, z);
                        if (c < 0 || !(grown.Contains(c) || map.Green(c))) break;
                    }
                    last = d;
                }
                raw[k] = last;
            }
            var t = (float[])raw.Clone();
            for (int pass = 0; pass < 4; pass++)
            {
                var o = (float[])t.Clone();
                for (int k = 0; k < OutlineSteps; k++)
                    t[k] = (o[(k + OutlineSteps - 1) % OutlineSteps] + 2f * o[k] + o[(k + 1) % OutlineSteps]) * 0.25f;
            }
            for (int k = 0; k < OutlineSteps; k++) r[k] = Math.Min(t[k], raw[k] + (stopped[k] ? 0f : SmoothOver));
            // #919: a lot's corner close to the square stops one angle short and the smoothing above leaves a step there: ease the edge
            // in towards it (only ever in, so it still stops short of every lot)
            for (bool moved = true; moved;)
            {
                moved = false;
                for (int k = 0; k < OutlineSteps; k++)
                {
                    float lim = Math.Min(r[(k + OutlineSteps - 1) % OutlineSteps], r[(k + 1) % OutlineSteps]) + MaxStep;
                    if (r[k] > lim + 1e-5f) { r[k] = lim; moved = true; }
                }
            }
            return r;
        }

        /// <summary>#861 step 1: the outline's angles; the green's paving reaches this far past <see cref="SiteMap.GreenR"/> (SimLayout's
        /// town-square clearing); smoothing may round the edge out this far past the cells; the paving stops this far short of a lot.</summary>
        public const int OutlineSteps = 64;
        public const float GreenPaveOut = 0.04f, SmoothOver = 0.03f, LotGap = 0.04f;
        /// <summary>#919: the most the outline's edge moves from one angle to the next.</summary>
        public const float MaxStep = 0.05f;
    }
}
