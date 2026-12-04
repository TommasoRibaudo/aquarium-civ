using System;

namespace AquariumCiv.Sim
{
    /// <summary>What one town stall holds, as a view draws it: how full its goods are, 0 (bare counter) to
    /// <see cref="TownStalls.MaxLevel"/> (heaped).</summary>
    public struct StallStock
    {
        public int produce;   // fruit, sacks, baskets: from the food
        public int goods;     // planks, pots, cloth: from the wood the town has to trade
        public int bread;     // loaves: only where a bakery stands, from the food
        public int Level => Math.Max(produce, Math.Max(goods, bread));
        public bool Empty => produce == 0 && goods == 0 && bread == 0;
    }

    /// <summary>
    /// #154: how full the town's stalls are, from what the sim already has (food, wood, the population, the bakery); no
    /// new economy and no dice. Stalls fill one level at a time, the first stall first, so a small stock fills a few and a
    /// plentiful one fills them all; a stall's lowest level still shows something, so "empty" really means nothing.
    /// Pure C#: a view reads <see cref="StockFor"/> per stall every so often.
    /// </summary>
    public static class TownStalls
    {
        public const int MaxLevel = 3;

        /// <summary>#862 (B84.0) [est]: the plaza's stalls: <see cref="BaseStalls"/>, one more at <see cref="FourthAt"/> people and one more at
        /// <see cref="FifthAt"/> (3 to 5). Each stall past the third brings one more stallholder (B84.1).</summary>
        public const int BaseStalls = 3, FourthAt = 34, FifthAt = 46;
        /// <summary>The wish before the plaza's room is counted: what is placed is <see cref="PlazaStalls(int, float, float)"/>.</summary>
        public static int PlazaStalls(int population) => BaseStalls + (population >= FourthAt ? 1 : 0) + (population >= FifthAt ? 1 : 0);

        /// <summary>#862: a stall's counter as drawn (across, deep), and how far in from the plaza's edge its back stands (SimLayout's).</summary>
        public const float StallW = 0.3f, StallD = 0.22f, StallInset = 0.02f;
        /// <summary>Tester p9: the room kept between two stalls' footprints (a person's width, so one can walk between).</summary>
        public const float StallGap = 0.1f;
        /// <summary>Tester p9 (SquareNetworkTests): how far inside a counter a walk-grid cell's centre must be to count as the stall's
        /// (<see cref="Settle.Settlement.OnAStall"/>). With the counters about a person's width apart (one 0.1 cell), a cell-centre test on a
        /// yawed plaza sealed those lanes and the open front, so walks went round the plaza; the people view still keeps whoever stands
        /// there off the counters' full footprints.</summary>
        public const float WalkInset = 0.02f;
        /// <summary>Does the counter at plaza-frame x stand on a side wall (along z) rather than in the back row (along x)? polish-p9 resume:
        /// at the side walls' own x; the old test (|x| over 0.6 of the half-width) took a narrower plaza's side counters (under 0.65 wide)
        /// for back ones, drawn facing the front.</summary>
        public static bool IsSide(float w, float x) => Math.Abs(x) > w * 0.5f - StallD * 0.5f - StallInset - 0.01f;

        /// <summary>#862 (B84.0): where a <paramref name="w"/> × <paramref name="d"/> plaza's <paramref name="n"/> stalls stand, in its own frame (x across,
        /// z back from the open front at −z): 1 = one at the back; 2 = two at the back, or one on each side wall when the back row is too
        /// narrow for two a person's width apart; 3 = one on each side wall and one at the back; 4 = two at the back and one on each side
        /// wall; 5 = two on each side wall and one at the back (never fits: <see cref="Fits"/>). #861 step 1: here (pure) so the sim keeps
        /// the counters as obstacles on the walked plaza; SimLayout turns them. Use <see cref="PlazaStalls(int, float, float)"/> for the count.</summary>
        public static System.Collections.Generic.List<(float x, float z)> PlazaLocalSpots(float w, float d, int n)
        {
            var local = new System.Collections.Generic.List<(float x, float z)>();
            n = Math.Max(1, Math.Min(5, n));
            float hw = w * 0.5f, hd = d * 0.5f;
            float sx = hw - StallD * 0.5f - StallInset, bz = hd - StallD * 0.5f - StallInset;
            int perSide = n >= 5 ? 2 : n >= 3 ? 1 : 0, back = n - 2 * perSide;
            if (n == 2 && w < 2f * StallW + StallGap - 1e-4f)
            {   // sign-off 2026-12-03 (owner: stalls capped at what fits): too narrow for two at the back: one on each side wall, toward the back
                float z2 = Math.Max(-hd + StallW * 0.5f, hd - StallW * 0.5f - StallInset);
                local.Add((-sx, z2)); local.Add((sx, z2));
                return local;
            }
            // tester p9: the three crowded into one heap (the side counters' back corners touched the back one, and shoppers stood in
            // the stalls). A lone side counter stands toward the open front, so it keeps a person's width (StallGap) off the back row;
            // two at the back stand StallGap apart. polish-p9 resume: but never out of the plaza: the lone side counter stands at most
            // flush with the open front, and two back counters at most flush with the side walls.
            // Sign-off 2026-12-03: with a side counter the back row gives up its inset (down to flush with the back edge) when that is
            // what keeps the full StallGap: a 0.72 x 0.62 plaza then holds 3 or 4 with a person's width everywhere (it had 0.08).
            if (perSide == 1) bz = hd - StallD * 0.5f - Math.Max(0f, Math.Min(StallInset, d - StallD - StallW - StallGap));
            float sideZ = Math.Max(-hd + StallW * 0.5f, Math.Min(-0.08f, bz - StallD * 0.5f - StallGap - StallW * 0.5f));
            float backStep = perSide <= 1 ? Math.Min(StallW + StallGap, back > 1 ? (w - StallW) / (back - 1) : 1f) : 0.3f;
            for (int k = 0; k < perSide; k++) local.Add((-sx, perSide == 1 ? sideZ : (k == 0 ? -0.15f : 0.13f)));
            for (int i = 0; i < back; i++) local.Add(((i - (back - 1) * 0.5f) * backStep, bz));
            for (int k = 0; k < perSide; k++) local.Add((sx, perSide == 1 ? sideZ : (k == 0 ? -0.15f : 0.13f)));
            return local;
        }

        /// <summary>A counter's footprint in the plaza's frame (x0, x1, z0, z1): a side wall's runs along z, a back one along x.</summary>
        public static (float x0, float x1, float z0, float z1) Footprint(float w, float x, float z)
        {
            bool side = IsSide(w, x);
            float ax = (side ? StallD : StallW) * 0.5f, az = (side ? StallW : StallD) * 0.5f;
            return (x - ax, x + ax, z - az, z + az);
        }

        /// <summary>The smallest gap between two counters' footprints of <see cref="PlazaLocalSpots"/> (a large number with one counter).</summary>
        public static float SmallestGap(float w, float d, int n)
        {
            var spots = PlazaLocalSpots(w, d, n);
            float min = float.MaxValue;
            for (int i = 0; i < spots.Count; i++)
                for (int j = i + 1; j < spots.Count; j++)
                {
                    var a = Footprint(w, spots[i].x, spots[i].z); var b = Footprint(w, spots[j].x, spots[j].z);
                    float gx = Math.Max(a.x0 - b.x1, b.x0 - a.x1), gz = Math.Max(a.z0 - b.z1, b.z0 - a.z1);
                    min = Math.Min(min, Math.Max(gx, gz));
                }
            return min;
        }

        /// <summary>Sign-off 2026-12-03 (owner: "market stalls are capped at what fits the plaza", no bigger plaza): do <paramref name="n"/>
        /// counters fit a <paramref name="w"/> × <paramref name="d"/> plaza: every counter inside it and a person's width (<see cref="StallGap"/>)
        /// between any two footprints?</summary>
        public static bool Fits(float w, float d, int n)
        {
            if (n < 1 || n > 5) return false;
            const float eps = 1e-4f;
            foreach (var (x, z) in PlazaLocalSpots(w, d, n))
            {
                var f = Footprint(w, x, z);
                if (f.x0 < -w * 0.5f - eps || f.x1 > w * 0.5f + eps || f.z0 < -d * 0.5f - eps || f.z1 > d * 0.5f + eps) return false;
            }
            return SmallestGap(w, d, n) >= StallGap - eps;
        }

        /// <summary>Sign-off 2026-12-03: the stalls a <paramref name="w"/> × <paramref name="d"/> plaza holds at this population: the most, up to
        /// <see cref="PlazaStalls(int)"/>, that <see cref="Fits"/>; at least 1 (one counter at the back) whenever there is a plaza. Every caller
        /// that has the plaza uses this, so the box, the sim's walk grid, the people and the stallholders agree.</summary>
        public static int PlazaStalls(int population, float w, float d)
        {
            for (int n = PlazaStalls(population); n > 1; n--)
                if (Fits(w, d, n)) return n;
            return 1;
        }

        /// <summary>#861 step 1: is the plaza-frame point (<paramref name="x"/>, <paramref name="z"/>) under one of the counters?
        /// A side wall's counter runs along z, a back one along x.</summary>
        public static bool OnAStall(float w, float d, int n, float x, float z, float margin = 0f)
        {
            foreach (var (sx, sz) in PlazaLocalSpots(w, d, n))
            {
                var f = Footprint(w, sx, sz);
                if (x >= f.x0 - margin && x <= f.x1 + margin && z >= f.z0 - margin && z <= f.z1 + margin) return true;
            }
            return false;
        }
        /// <summary>Food per head at which the stalls are full (the sim's cap is 20 + 6 a head; a town sits well below it) and wood at which the goods are heaped.</summary>
        public const float FullFoodPerHead = 4f, FullWood = 300f;

        /// <summary>Total filled levels the food gives across <paramref name="stalls"/> stalls (0 .. stalls * MaxLevel).</summary>
        public static int Filled(float stock, float full, int stalls)
        {
            if (stalls <= 0 || stock <= 0f || full <= 0f) return 0;
            float frac = Math.Min(1f, stock / full);
            return Math.Min(stalls * MaxLevel, (int)Math.Ceiling(Math.Sqrt(frac) * stalls * MaxLevel));
        }

        /// <summary>The level of stall <paramref name="index"/> of <paramref name="stalls"/> when <paramref name="filled"/>
        /// levels are spread over them, the first stalls first.</summary>
        public static int LevelOf(int filled, int index, int stalls)
        {
            if (stalls <= 0 || index < 0 || index >= stalls) return 0;
            return Math.Min(MaxLevel, filled / stalls + (index < filled % stalls ? 1 : 0));
        }

        /// <summary>One stall's stock. <paramref name="bakery"/>: a bakery stands, so a stall carries bread too.</summary>
        public static StallStock StockFor(float food, float wood, int population, bool bakery, int index, int stalls)
        {
            int byFood = Filled(food, FullFoodPerHead * Math.Max(1, population), stalls);
            int byWood = Filled(wood, FullWood, stalls);
            return new StallStock
            {
                produce = LevelOf(byFood, index, stalls),
                goods = LevelOf(byWood, index, stalls),
                bread = bakery ? LevelOf(byFood, (stalls - 1 - index), stalls) : 0, // the other end of the row, so the two don't stack on one stall
            };
        }

        public static StallStock StockFor(SimCore sim, int index, int stalls) =>
            StockFor(sim.State.food, sim.State.wood, sim.State.population, sim.Count(BuildingType.Bakery) > 0, index, stalls);

        /// <summary>Debug panel: the stock a cheat sets, "empty", "half" or "full", as food and wood for <see cref="StockFor"/>.</summary>
        public static void DebugStock(string how, int population, out float food, out float wood)
        {
            float f = how == "full" ? 1f : how == "half" ? 0.25f : 0f; // 0.25 of the cap is half the levels (square-root curve)
            food = f * FullFoodPerHead * Math.Max(1, population);
            wood = f * FullWood;
        }
    }
}
