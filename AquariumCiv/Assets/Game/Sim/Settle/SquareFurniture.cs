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
        public const float BenchHalf = 0.09f, BenchHalfD = 0.035f, TreeRing = 0.048f, PlanterHalf = 0.04f, LampHalf = 0.02f;
        /// <summary>How far outside the ritual's ring the furniture keeps (a dancer's body; dress 2: 3 cm, was 5, so the smaller square,
        /// 0.88 × 0.72, keeps a bench in its far corner inside the rounded paving; the planner's ring still steps aside from it).</summary>
        public const float RingClear = 0.03f;
        /// <summary>The long table's band (B83.c): its middle out from the square's (CampLife.ChurchTableOut), its half length at 12 boards and a
        /// margin, its half depth with its benches (PropGeo.BenchOut + a bench + a sitter).</summary>
        public const float TableOut = 0.05f, TableHalf = 0.49f, TableHalfD = 0.19f;
        /// <summary>The wedding rows' band (B83.d: ChurchGeo.Aisle / 2 + 0.06 either side of the door's line, plus a guest) and the bunting poles' inset.</summary>
        public const float RowsHalf = 0.2f, PoleInset = 0.06f;

        /// <summary>The ritual ring's radius on a square of half sizes <paramref name="hw"/> × <paramref name="hd"/> (LifePlanner.HeldMoments' squareR).</summary>
        public static float RingR(float hw, float hd) => Math.Min(hw, hd) - 0.04f;

        /// <summary>Dress 2 [est]: how far in from the paving's edge (its kerb and its rounded corners, <see cref="SquareCentres.ChurchCorner"/>)
        /// a footprint keeps: the 2026-12-02 shots had the corner benches and the tree's ring hanging over the edge.</summary>
        public const float EdgeIn = 0.012f;
        /// <summary>Dress 2 [est]: how far a piece may slide (and a bench turn, in 10° steps up to this) from its spot to fit.</summary>
        public const float Slide = 0.1f, Turn = 30f;

        /// <summary>The things on a church square: its middle (<paramref name="cx"/>, <paramref name="cz"/>), the way out of the church door
        /// (<paramref name="frontX"/>, <paramref name="frontZ"/>, unit), its half sizes across and along it. Each piece has its spot; where it
        /// does not fit (off the paving, in the ring, on the table's band, the rows, a pole or a piece placed before it) it slides and turns a
        /// little to the nearest place that does (<see cref="Slide"/>, <see cref="Turn"/>), else it is left out. Placed in order of need: variant
        /// 1's tree first (the owner's pick: dropped last), then the benches, then the lamp.</summary>
        public static void Items(int variant, float cx, float cz, float frontX, float frontZ, float hw, float hd, List<SquareSpot> into)
        {
            into.Clear();
            float fl = MathF.Sqrt(frontX * frontX + frontZ * frontZ);
            if (fl < 1e-6f) { frontX = 0f; frontZ = -1f; } else { frontX /= fl; frontZ /= fl; }
            var key = (variant, cx, cz, frontX, frontZ, hw, hd);
            lock (cache)
            {
                if (cache.TryGetValue(key, out var hit)) { into.AddRange(hit); return; }
            }
            float sx = -frontZ, sz = frontX; // across (u)
            var g = new Frame { cx = cx, cz = cz, sx = sx, sz = sz, frontX = frontX, frontZ = frontZ, hw = hw, hd = hd, ring = RingR(hw, hd) + RingClear };
            // a bench along the far edge in a corner, facing the church; across a corner on the church's side, facing in
            Want FarBench(float su) => new Want(SquareThing.Bench, su * (hw - BenchHalf - 0.012f), hd - BenchHalfD - EdgeIn, 0f, -1f, BenchHalf, BenchHalfD);
            Want SideBench(float su)
            {   // across the near corner on its diagonal, facing the middle, just outside the ring (between the bunting pole and the table)
                float du = su * hw, dv = -hd, dl = MathF.Sqrt(du * du + dv * dv);
                float r = g.ring + BenchHalfD + 0.006f;
                return new Want(SquareThing.Bench, du / dl * r, dv / dl * r, -du / dl, -dv / dl, BenchHalf, BenchHalfD);
            }
            // a round thing in a corner: on the rounded corner's centre (its widest room)
            float rc = SquareCentres.ChurchCorner;
            Want Corner(SquareThing k, float su, float sv, float half) => new Want(k, su * (hw - Math.Max(rc, half + EdgeIn)), sv * (hd - Math.Max(rc, half + EdgeIn)), 0f, -1f, half, half);
            // the lamp on the side edge toward the church, kept clear of the long table's band
            var sideLamp = new Want(SquareThing.Lamp, -(hw - LampHalf - 0.025f), Math.Min(-(hd - 0.2f), TableOut - TableHalfD - LampHalf - 0.015f), 1f, 0f, LampHalf, LampHalf);
            var want = new List<Want>();
            switch (variant)
            {
                case 0: want.Add(FarBench(-1f)); want.Add(FarBench(1f)); want.Add(SideBench(1f)); want.Add(sideLamp); break;
                case 2: want.Add(SideBench(-1f)); want.Add(SideBench(1f)); want.Add(Corner(SquareThing.Planter, -1f, 1f, PlanterHalf)); want.Add(Corner(SquareThing.Planter, 1f, 1f, PlanterHalf)); want.Add(new Want(SquareThing.Lamp, 0f, hd - LampHalf - EdgeIn - 0.004f, 0f, -1f, LampHalf, LampHalf)); break;
                default:
                    // Dress 2 (the 2026-12-02 shots): the tree stood in the far corner, where the houses before the square hid it from the
                    // usual view, and on the smaller square it hung over the rounded corner. Now it stands on the side edge toward the church,
                    // beside the door (seen whenever the church is), between the bunting pole and the long table's band; the lamp takes the
                    // far corner on that side (tall: it shows over the houses), the benches the other two corners
                    want.Add(new Want(SquareThing.Tree, -(hw - TreeRing - EdgeIn), TableOut - TableHalfD - TreeRing - 0.01f, 0f, -1f, TreeRing, TreeRing));
                    want.Add(SideBench(1f)); want.Add(FarBench(1f)); var lc = Corner(SquareThing.Lamp, -1f, 1f, LampHalf); want.Add(new Want(SquareThing.Lamp, lc.u, lc.v, -lc.u, -lc.v, LampHalf, LampHalf)); // its lamp arm over the square
                    break;
            }
            var placed = new List<SquareSpot>();
            foreach (var w in want)
                if (Place(g, w, placed, out var spot)) placed.Add(spot);
            Order(into, placed);
            lock (cache) { if (cache.Count > 64) cache.Clear(); cache[key] = into.ToArray(); }
        }

        static readonly Dictionary<(int, float, float, float, float, float, float), SquareSpot[]> cache = new();

        /// <summary>The placed pieces by kind (the tree, the benches, the planters, the lamp), each kind in placing order.</summary>
        static void Order(List<SquareSpot> into, List<SquareSpot> placed)
        {
            foreach (var k in new[] { SquareThing.Tree, SquareThing.Bench, SquareThing.Planter, SquareThing.Lamp })
                foreach (var sp in placed) if (sp.kind == k) into.Add(sp);
        }

        struct Frame { public float cx, cz, sx, sz, frontX, frontZ, hw, hd, ring; }

        /// <summary>A piece's spot in the square's frame: u across, v out from the church; its facing (fu, fv) and half sizes.</summary>
        readonly struct Want
        {
            public readonly SquareThing kind; public readonly float u, v, fu, fv, half, halfD;
            public Want(SquareThing k, float u, float v, float fu, float fv, float half, float halfD)
            {
                float l = MathF.Sqrt(fu * fu + fv * fv);
                kind = k; this.u = u; this.v = v; this.fu = fu / l; this.fv = fv / l; this.half = half; this.halfD = halfD;
            }
        }

        static bool Round(SquareThing k) => k == SquareThing.Tree || k == SquareThing.Lamp;

        static SquareSpot ToSpot(Frame g, SquareThing k, float u, float v, float fu, float fv, float half, float halfD) => new SquareSpot
        {
            kind = k, x = g.cx + g.sx * u + g.frontX * v, z = g.cz + g.sz * u + g.frontZ * v,
            fx = g.sx * fu + g.frontX * fv, fz = g.sz * fu + g.frontZ * fv, halfLong = half, halfDeep = halfD,
        };

        /// <summary>The nearest place to the wanted spot (a slide of up to <see cref="Slide"/>, a bench turned up to <see cref="Turn"/>) where
        /// the piece fits and keeps clear of the pieces already placed.</summary>
        static bool Place(Frame g, Want w, List<SquareSpot> placed, out SquareSpot best)
        {
            best = default;
            float bestCost = float.MaxValue;
            const float Step = 0.006f;
            int n = (int)(Slide / Step);
            int turns = w.kind == SquareThing.Bench ? (int)(Turn / 10f) : 0;
            for (int t = -turns; t <= turns; t++)
            {
                float a = t * 10f * MathF.PI / 180f, ca = MathF.Cos(a), sa = MathF.Sin(a);
                float fu = w.fu * ca - w.fv * sa, fv = w.fu * sa + w.fv * ca;
                for (int i = -n; i <= n; i++)
                    for (int j = -n; j <= n; j++)
                    {
                        float du = i * Step, dv = j * Step, cost = MathF.Sqrt(du * du + dv * dv) + Math.Abs(t) * 0.01f;
                        if (cost >= bestCost || cost > Slide) continue;
                        var sp = ToSpot(g, w.kind, w.u + du, w.v + dv, fu, fv, w.half, w.halfD);
                        if (!Fits(sp, g) || Overlaps(sp, placed)) continue;
                        best = sp; bestCost = cost;
                    }
            }
            return bestCost < float.MaxValue;
        }

        static bool Overlaps(SquareSpot it, List<SquareSpot> placed)
        {
            foreach (var o in placed)
            {
                float reach = MathF.Sqrt(it.halfLong * it.halfLong + it.halfDeep * it.halfDeep) + MathF.Sqrt(o.halfLong * o.halfLong + o.halfDeep * o.halfDeep);
                float dx = it.x - o.x, dz = it.z - o.z;
                if (dx * dx + dz * dz > (reach + 0.03f) * (reach + 0.03f)) continue;
                foreach (var (px, pz) in Samples(it)) if (o.Covers(px, pz, 0.025f)) return true;
                foreach (var (px, pz) in Samples(o)) if (it.Covers(px, pz, 0.025f)) return true;
            }
            return false;
        }

        /// <summary>The footprint's sample points: a bench's or a planter's corners and edge midpoints; a round thing's rim and middle.</summary>
        static IEnumerable<(float, float)> Samples(SquareSpot it)
        {
            if (Round(it.kind))
            {
                yield return (it.x, it.z);
                for (int k = 0; k < 12; k++)
                {
                    float a = k * MathF.PI / 6f;
                    yield return (it.x + MathF.Cos(a) * it.halfLong, it.z + MathF.Sin(a) * it.halfLong);
                }
                yield break;
            }
            float ax = -it.fz, az = it.fx;
            for (int i = -2; i <= 2; i++)
                for (int j = -1; j <= 1; j++)
                    yield return (it.x + ax * it.halfLong * i / 2f + it.fx * it.halfDeep * j, it.z + az * it.halfLong * i / 2f + it.fz * it.halfDeep * j);
        }

        /// <summary>Where a bench's sitters stand before sitting (ChurchSquareDress: seat gap 0.1, 6 cm before the seat): on the paving.</summary>
        static IEnumerable<(float, float)> Standing(SquareSpot it)
        {
            if (it.kind != SquareThing.Bench) yield break;
            float ax = -it.fz, az = it.fx;
            foreach (int s in new[] { -1, 1 })
                yield return (it.x + ax * 0.05f * s + it.fx * 0.06f, it.z + az * 0.05f * s + it.fz * 0.06f);
        }

        static bool Fits(SquareSpot it, Frame g)
        {
            float hw = g.hw, hd = g.hd, rc = SquareCentres.ChurchCorner;
            foreach (var (px, pz) in Samples(it))
            {
                float dx = px - g.cx, dz = pz - g.cz;
                float u = dx * g.sx + dz * g.sz, v = dx * g.frontX + dz * g.frontZ;
                if (Math.Abs(u) > hw - EdgeIn || Math.Abs(v) > hd - EdgeIn) return false;                 // on the square
                float ou = Math.Abs(u) - (hw - rc), ov = Math.Abs(v) - (hd - rc);
                if (ou > 0f && ov > 0f && ou * ou + ov * ov > (rc - EdgeIn) * (rc - EdgeIn)) return false; // inside its rounded corner
                if (MathF.Sqrt(dx * dx + dz * dz) < g.ring) return false;                                 // out of the ring
                if (Math.Abs(u) < TableHalf && Math.Abs(v - TableOut) < TableHalfD) return false;        // off the long table
                if (Math.Abs(u) < RowsHalf && v < hd * 0.6f) return false;                                // off the wedding rows from the door
                float pu = Math.Abs(u) - (hw - PoleInset), pv = v + (hd - PoleInset);
                if (pu * pu + pv * pv < 0.03f * 0.03f) return false;                                      // off the bunting poles
            }
            foreach (var (px, pz) in Standing(it))
            {
                float dx = px - g.cx, dz = pz - g.cz;
                if (Math.Abs(dx * g.sx + dz * g.sz) > hw - EdgeIn || Math.Abs(dx * g.frontX + dz * g.frontZ) > hd - EdgeIn) return false;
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
