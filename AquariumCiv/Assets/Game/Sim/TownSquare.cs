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
    }
}
