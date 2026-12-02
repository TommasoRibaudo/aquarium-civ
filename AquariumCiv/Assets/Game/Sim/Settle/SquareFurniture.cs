using System;
using System.Collections.Generic;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>#861: what stands on the church square's rim (<see cref="SquareFurniture"/>).</summary>
    public enum SquareThing { Bench, Tree, Lamp, Planter }

    /// <summary>#861: one thing on the church square: its kind, its middle (box x, z), the way it faces (a bench: its sitters' look) and its
    /// footprint (half sizes across and along the facing).</summary>
    public struct SquareSpot
    {
        public SquareThing kind;
        public float x, z, fx, fz, halfLong, halfDeep;

        /// <summary>Is (px, pz) within <paramref name="pad"/> of the footprint?</summary>
        public bool Covers(float px, float pz, float pad)
        {
            float dx = px - x, dz = pz - z;
            float along = dx * -fz + dz * fx, deep = dx * fx + dz * fz;
            return Math.Abs(along) <= halfLong + pad && Math.Abs(deep) <= halfDeep + pad;
        }
    }

    /// <summary>
    /// #861 (owner 2026-12-02, after the real screenshots: "the church square looks like a piece of something on top of the terrain"): a little
    /// furniture on the church square's rim so it reads lived-in, as the market square does with its houses round it. Pure and shared: the view lays
    /// the pieces from it (SimLayout) and sends people to its benches (CampLife.Church.Bench); the planner keeps its rings off it
    /// (LifePlanner.FootprintBlocked). Everything keeps to the rim: a candidate is dropped unless it is on the square, outside the ritual's ring (the
    /// square's inscribed circle), off the long table's band and the wedding rows (B83.c/d), and clear of the bunting poles; so a small square gets
    /// fewer things. Every number [est].
    /// </summary>
    public static class SquareFurniture
    {
        /// <summary>The variants rendered for the owner (Temp/church-dress): 0 three benches and a lamp post; 1 a tree in a stone ring, two benches
        /// and a lamp post; 2 two benches across the church-side corners, two flower planters in the far corners, a lamp post in the far edge's middle.</summary>
        public const int Variants = 3;
        /// <summary>The variant built (the coordinator's pick, 2026-12-02: the tree).</summary>
        public static int Variant = 1;
        public static readonly string[] Names = { "three benches and a lamp", "a tree in a stone ring, two benches and a lamp", "two benches, two planters and a lamp" };

        /// <summary>A bench's half length and half depth; the tree's stone ring; the planter's half size; the lamp post's footprint.</summary>
        public const float BenchHalf = 0.09f, BenchHalfD = 0.035f, TreeRing = 0.045f, PlanterHalf = 0.04f, LampHalf = 0.02f;
        /// <summary>How far outside the ritual's ring the furniture keeps (a dancer's body and a step).</summary>
        public const float RingClear = 0.05f;
        /// <summary>The long table's band (B83.c): its middle out from the square's (CampLife.ChurchTableOut), its half length at 12 boards and a
        /// margin, its half depth with its benches (PropGeo.BenchOut + a bench + a sitter).</summary>
        public const float TableOut = 0.05f, TableHalf = 0.49f, TableHalfD = 0.19f;
        /// <summary>The wedding rows' band (B83.d: ChurchGeo.Aisle / 2 + 0.06 either side of the door's line, plus a guest) and the bunting poles' inset.</summary>
        public const float RowsHalf = 0.2f, PoleInset = 0.06f;

        /// <summary>The ritual ring's radius on a square of half sizes <paramref name="hw"/> × <paramref name="hd"/> (LifePlanner.HeldMoments' squareR).</summary>
        public static float RingR(float hw, float hd) => Math.Min(hw, hd) - 0.04f;

        /// <summary>The things on a church square: its middle (<paramref name="cx"/>, <paramref name="cz"/>), the way out of the church door
        /// (<paramref name="frontX"/>, <paramref name="frontZ"/>, unit), its half sizes across and along it.</summary>
        public static void Items(int variant, float cx, float cz, float frontX, float frontZ, float hw, float hd, List<SquareSpot> into)
        {
            into.Clear();
            float fl = MathF.Sqrt(frontX * frontX + frontZ * frontZ);
            if (fl < 1e-6f) { frontX = 0f; frontZ = -1f; } else { frontX /= fl; frontZ /= fl; }
            float sx = -frontZ, sz = frontX; // across (u)
            SquareSpot At(SquareThing k, float u, float v, float fu, float fv, float half, float halfD)
            {
                float l = MathF.Sqrt(fu * fu + fv * fv); fu /= l; fv /= l;
                return Spot(k, u, v, fu, fv, half, halfD);
            }
            SquareSpot Spot(SquareThing k, float u, float v, float fu, float fv, float half, float halfD) => new SquareSpot
            {
                kind = k, x = cx + sx * u + frontX * v, z = cz + sz * u + frontZ * v,
                fx = sx * fu + frontX * fv, fz = sz * fu + frontZ * fv, halfLong = half, halfDeep = halfD,
            };
            // a bench along the far edge in a corner, facing the church; across a corner on the church's side, facing in
            SquareSpot FarBench(float su) => At(SquareThing.Bench, su * (hw - BenchHalf - 0.012f), hd - BenchHalfD - 0.006f, 0f, -1f, BenchHalf, BenchHalfD);
            SquareSpot SideBench(float su)
            {   // across the near corner on its diagonal, facing the middle, just outside the ring (between the bunting pole and the table)
                float du = su * hw, dv = -hd, dl = MathF.Sqrt(du * du + dv * dv);
                float r = RingR(hw, hd) + RingClear + BenchHalfD + 0.006f;
                return At(SquareThing.Bench, du / dl * r, dv / dl * r, -du / dl, -dv / dl, BenchHalf, BenchHalfD);
            }
            SquareSpot Corner(SquareThing k, float su, float sv, float half) => At(k, su * (hw - half - 0.008f), sv * (hd - half - 0.008f), 0f, -1f, half, half); // round things: the footprint square to the square
            // the lamp on the side edge toward the church, kept clear of the long table's band: on a smaller square (0.8, hd 0.36) -(hd - 0.2)
            // put it right on the band's edge and Fits dropped it by a float (the 2026-12-02 shots had no lamp)
            var lamp = At(SquareThing.Lamp, -(hw - LampHalf - 0.025f), Math.Min(-(hd - 0.2f), TableOut - TableHalfD - LampHalf - 0.015f), 1f, 0f, LampHalf, LampHalf);
            var cand = new List<SquareSpot>();
            switch (variant)
            {
                case 0: cand.Add(FarBench(-1f)); cand.Add(FarBench(1f)); cand.Add(SideBench(1f)); cand.Add(lamp); break;
                case 2: cand.Add(SideBench(-1f)); cand.Add(SideBench(1f)); cand.Add(Corner(SquareThing.Planter, -1f, 1f, PlanterHalf)); cand.Add(Corner(SquareThing.Planter, 1f, 1f, PlanterHalf)); cand.Add(At(SquareThing.Lamp, 0f, hd - LampHalf - 0.01f, 0f, -1f, LampHalf, LampHalf)); break;
                default: cand.Add(Corner(SquareThing.Tree, -1f, 1f, TreeRing)); cand.Add(FarBench(1f)); cand.Add(SideBench(1f)); cand.Add(lamp); break;
            }
            float ring = RingR(hw, hd) + RingClear;
            foreach (var it in cand)
                if (Fits(it, cx, cz, sx, sz, frontX, frontZ, hw, hd, ring)) into.Add(it);
        }

        static bool Fits(SquareSpot it, float cx, float cz, float sx, float sz, float frontX, float frontZ, float hw, float hd, float ring)
        {
            float ax = -it.fz, az = it.fx;
            for (int i = -2; i <= 2; i++)
                for (int j = -1; j <= 1; j++)
                {
                    float px = it.x + ax * it.halfLong * i / 2f + it.fx * it.halfDeep * j, pz = it.z + az * it.halfLong * i / 2f + it.fz * it.halfDeep * j;
                    float dx = px - cx, dz = pz - cz;
                    float u = dx * sx + dz * sz, v = dx * frontX + dz * frontZ;
                    if (Math.Abs(u) > hw - 0.004f || Math.Abs(v) > hd - 0.004f) return false;                 // on the square
                    if (MathF.Sqrt(dx * dx + dz * dz) < ring) return false;                                     // out of the ring
                    if (Math.Abs(u) < TableHalf && Math.Abs(v - TableOut) < TableHalfD) return false;        // off the long table
                    if (Math.Abs(u) < RowsHalf && v < hd * 0.6f) return false;                                // off the wedding rows from the door
                    float pu = Math.Abs(u) - (hw - PoleInset), pv = v + (hd - PoleInset);
                    if (pu * pu + pv * pv < 0.03f * 0.03f) return false;                                      // off the bunting poles
                }
            return true;
        }

        /// <summary>The church square's things standing now (none: no church square).</summary>
        public static void Of(Settlement st, List<SquareSpot> into)
        {
            into.Clear();
            var sq = st?.ChurchSquare(); var church = st?.Church();
            if (sq == null || church == null) return;
            church.Front(out float fx, out float fz);
            Items(Variant, sq.x, sq.z, fx, fz, sq.w * 0.5f, sq.d * 0.5f, into);
        }
    }
}
