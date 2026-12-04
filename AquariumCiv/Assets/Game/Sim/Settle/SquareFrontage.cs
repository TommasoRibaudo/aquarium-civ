using System;
using System.Collections.Generic;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>
    /// #861 step 2 (branch vs/861-step2-frontage, for the owner to compare with polish-p9; decisions.md 2026-12-03): new buildings
    /// line the squares once the church square stands (the church comes late: see Active). A home, shop, workshop, smithy, tavern, guildhall or bakery first tries the lots that front one of the
    /// town's squares (the market plaza, the church square), squared with it and its front toward it, as
    /// in an old town square; only when none is free does it go where it went before. The roads that enter a square keep their mouths
    /// open: no new lot then comes within <see cref="MouthClear"/> of a worn or laid way near a square's edge. A preference, not a
    /// rule: nothing is saved, old lots never move, and every check a lot passes today still applies (the centre, yards, the commons, the
    /// squares' own ground and furniture, the door's way in). Pure helpers; the placers call them (<see cref="ClusterPlacer"/>).
    /// </summary>
    public static class SquareFrontage
    {
        /// <summary>Off measures today's layout (tests: before and after in one run). Never changed by the game.</summary>
        public static bool Enabled = true;

        /// <summary>[est] a building fronts a square when its front edge's middle lies within <see cref="Reach"/> of the square's edge and
        /// its front turns toward the square (the angle's cosine at least <see cref="FaceCos"/>, about 50°).</summary>
        public const float Reach = 0.3f, FaceCos = 0.64f;
        /// <summary>[est] a road's mouth: the worn or laid way within <see cref="MouthDepth"/> of a square's ground. A new lot keeps
        /// <see cref="MouthClear"/> from every such cell's middle, so the gap left round a road is at least the road (0.13 u) plus a margin.</summary>
        public const float MouthDepth = 0.3f, MouthClear = 0.15f;
        /// <summary>[est] the rows tried: the front this far off the square's edge (the nearest first; all within Reach, so each counts as fronting), and the step along each side.</summary>
        static readonly float[] Offsets = { 0.1f, 0.17f, 0.25f };
        /// <summary>[est] #861 step 2b: the move-out houses' rows add one at 0.28, still fronting (within <see cref="Reach"/>): the first row
        /// on the church square's short ends that keeps the dances' slide clear (<see cref="DanceSlide"/> read with the lot's yaw either
        /// way round). And their spots run <see cref="HomePast"/> past a side's ends (beside the church, set back in line with its front),
        /// kept only while the house still fronts the square.</summary>
        static readonly float[] HomeOffsets = { 0.1f, 0.17f, 0.25f, 0.28f };
        const float HomePast = 0.3f;
        const float Along = 0.06f;
        /// <summary>[est] how much nearer the green than the square's own middle a frontage lot's middle may stand (a side's far end).</summary>
        const float GreenSide = 0.1f;
        /// <summary>[est] the church square's dance ring keeps this clear of a lot (Life's OpenGround.RingMargin 0.05 + RingGap 0.035).</summary>
        const float DanceClear = 0.09f;
        /// <summary>[est] off the church square's two short ends (across the church's front) a lot keeps more: the ring there is pinched by
        /// the church's own margin and slides along the square toward an end (seed 11's wedding slid 0.2 u), so the ends stay open ground.</summary>
        const float DanceSlide = 0.2f;

        /// <summary>The kinds that line the squares (homes and the town's trades). Fields, mills, the church (it has its own square), the
        /// market hall (the plaza is laid beside it) and the water's buildings keep their own rules.</summary>
        public static bool Lines(LotKind k) => k == LotKind.Hut || k == LotKind.Cottage || k == LotKind.Shop || k == LotKind.Workshop
                                               || k == LotKind.Smithy || k == LotKind.Tavern || k == LotKind.Guildhall || k == LotKind.Bakery;

        /// <summary>Does the rule act in this box now? Once the church square stands (village on). Not before: the church is one of the last
        /// buildings and goes where its square fits, so a row laid round the plaza earlier took the very ground that later lay between the
        /// plaza and the church square and cut the town centre's walk in two (seed 7's tavern, 2026-12-03). With both squares known, no lot
        /// goes between them (<see cref="BetweenSquares"/>).</summary>
        public static bool Active(Settlement st) => Enabled && st != null && st.Era >= Era.Village && st.ChurchSquare() != null;

        /// <summary>What counts as a building when the fronts are counted (not fields, squares, pens, the camp or open lots).</summary>
        public static bool IsBuilding(Lot l) => !l.open && !l.retired && l.kind != LotKind.Camp && l.kind != LotKind.Farm && l.kind != LotKind.Orchard
                                               && l.kind != LotKind.Pasture && l.kind != LotKind.Plaza && l.kind != LotKind.ChurchSquare
                                               && l.kind != LotKind.DuckPen && l.kind != LotKind.FishPond && l.kind != LotKind.Weir;

        /// <summary>One square's shape: a lot's rectangle (the church square, the plaza) or the town square's circle.</summary>
        public struct Square
        {
            public int id;                // SquareCentres.Town / Church / Plaza
            public float cx, cz, yaw, hw, hd, r;
            public bool Round => r > 0f;
        }

        /// <summary>The squares the buildings line (none before the village): the church square and the plaza (the owner's "the squares",
        /// 2026-12-03; the town square round the green keeps its families' yards); <paramref name="withTown"/> adds the town square's circle
        /// (the grown paving's radius) for counting.</summary>
        public static List<Square> Squares(Settlement st, List<Square> into = null, bool withTown = false)
        {
            into ??= new List<Square>();
            into.Clear();
            if (st == null || st.Era < Era.Village) return into;
            if (withTown && st.Era == Era.Town) into.Add(new Square { id = SquareCentres.Town, cx = st.Map.greenX, cz = st.Map.greenZ, r = TownSquare.GrownR });
            var ch = st.ChurchSquare();
            if (ch != null) into.Add(new Square { id = SquareCentres.Church, cx = ch.x, cz = ch.z, yaw = ch.yaw, hw = ch.w * 0.5f, hd = ch.d * 0.5f });
            var pl = st.Plaza();
            if (pl != null) into.Add(new Square { id = SquareCentres.Plaza, cx = pl.x, cz = pl.z, yaw = pl.yaw, hw = pl.w * 0.5f, hd = pl.d * 0.5f });
            return into;
        }

        /// <summary>Signed distance from (x, z) to the square's edge (negative inside), and the edge's outward normal there.</summary>
        public static float Edge(in Square s, float x, float z, out float nx, out float nz)
        {
            float dx = x - s.cx, dz = z - s.cz;
            if (s.Round)
            {
                float l = MathF.Sqrt(dx * dx + dz * dz);
                if (l < 1e-6f) { nx = 1f; nz = 0f; } else { nx = dx / l; nz = dz / l; }
                return l - s.r;
            }
            float rr = s.yaw * (MathF.PI / 180f), cs = MathF.Cos(rr), sn = MathF.Sin(rr);
            // local u along (cs, −sn), v along (sn, cs) (SiteMap's lot frame)
            float u = dx * cs - dz * sn, v = dx * sn + dz * cs;
            float qu = MathF.Abs(u) - s.hw, qv = MathF.Abs(v) - s.hd;
            float lu, lv, d;
            if (qu > 0f || qv > 0f)
            {
                float ou = MathF.Max(qu, 0f) * MathF.Sign(u), ov = MathF.Max(qv, 0f) * MathF.Sign(v);
                d = MathF.Sqrt(ou * ou + ov * ov);
                lu = ou / d; lv = ov / d;
            }
            else if (qu > qv) { d = qu; lu = MathF.Sign(u); lv = 0f; }
            else { d = qv; lu = 0f; lv = MathF.Sign(v); }
            nx = lu * cs + lv * sn; nz = -lu * sn + lv * cs;
            return d;
        }

        /// <summary>Does the lot at (x, z, yaw) of depth d front the square (its front edge's middle near the edge, its front toward it)?</summary>
        public static bool Fronts(in Square s, float x, float z, float yaw, float d)
        {
            float r = yaw * (MathF.PI / 180f), fx = -MathF.Sin(r), fz = -MathF.Cos(r);
            float px = x + fx * d * 0.5f, pz = z + fz * d * 0.5f;
            float e = Edge(s, px, pz, out float nx, out float nz);
            if (e > Reach || e < -0.02f) return false;
            return -(fx * nx + fz * nz) >= FaceCos;
        }

        public static bool Fronts(in Square s, Lot l) => Fronts(s, l.x, l.z, l.yaw, l.d);

        /// <summary>Buildings fronting each square (by square id), the church not counted on its own square (it always fronts it).</summary>
        public static Dictionary<int, int> Count(Settlement st)
        {
            var r = new Dictionary<int, int>();
            foreach (var s in Squares(st, null, true))
            {
                int n = 0;
                foreach (var l in st.Lots)
                {
                    if (!IsBuilding(l) || (s.id == SquareCentres.Church && l.kind == LotKind.Church)) continue;
                    if (Fronts(s, l)) n++;
                }
                r[s.id] = n;
            }
            return r;
        }

        /// <summary>The road mouths into the squares: worn or laid ways (no lot, not a square's own ground) within <see cref="MouthDepth"/>
        /// of a square's ground (the church square, a town's plaza, centre and green). Empty while the rule doesn't act (<see cref="Active"/>).</summary>
        public static void Mouths(Settlement st, List<int> into)
        {
            into.Clear();
            if (!Active(st)) return;
            var map = st.Map;
            bool town = st.Era == Era.Town;
            int reach = (int)MathF.Ceiling(MouthDepth / SiteMap.Cell);
            float r2 = MouthDepth * MouthDepth + 1e-5f;
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (map.lot[c] != 0 || SquareGround(map, c, town)) continue;
                if (map.tier[c] < PathNet.Trail && !map.Laid(c)) continue;
                int i = SiteMap.I(c), j = SiteMap.J(c);
                bool near = false;
                for (int dj = -reach; dj <= reach && !near; dj++)
                    for (int di = -reach; di <= reach && !near; di++)
                    {
                        int ni = i + di, nj = j + dj;
                        if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                        if ((di * di + dj * dj) * SiteMap.Cell * SiteMap.Cell > r2) continue;
                        if (SquareGround(map, SiteMap.Index(ni, nj), town)) near = true;
                    }
                if (near) into.Add(c);
            }
        }

        static bool SquareGround(SiteMap map, int c, bool town) => map.Square(c) || (town && map.Green(c) && map.lot[c] == 0);

        /// <summary>Does a lot rectangle keep <see cref="MouthClear"/> from every mouth cell's middle?</summary>
        public static bool ClearOfMouths(List<int> mouths, float x, float z, float yaw, float w, float d)
        {
            float reach = 0.5f * MathF.Sqrt(w * w + d * d) + MouthClear;
            foreach (int m in mouths)
            {
                float mx = SiteMap.CXc(m), mz = SiteMap.CZc(m);
                if (MathF.Abs(mx - x) > reach || MathF.Abs(mz - z) > reach) continue;
                if (SiteMap.PointRectDist(mx, mz, x, z, yaw, w, d) < MouthClear) return false;
            }
            return true;
        }

        /// <summary>Would a lot here stand between two squares near enough to be joined into one town centre (#861 step 2b: the free ground
        /// between squares within <see cref="SquareCentres.Near"/> of each other is paved and walked from one to the other)? Each of the
        /// other squares (the town square as its grown circle) within <see cref="SquareCentres.Near"/> of the lot, on the far side of it
        /// from the square it lines, closes that gap: the lot keeps out.</summary>
        public static bool BetweenSquares(in Square own, List<Square> all, float x, float z, float yaw, float w, float d)
        {
            Edge(own, x, z, out float ax, out float az);
            foreach (var o in all)
            {
                if (o.id == own.id) continue;
                if (RectEdge(o, x, z, yaw, w, d) > SquareCentres.Near) continue;
                Edge(o, x, z, out float bx, out float bz);
                if (ax * bx + az * bz < 0.3f) return true; // the two squares lie on either side of it
            }
            return false;
        }

        /// <summary>The nearest gap between a lot rectangle and a square's edge (corners and middle tried).</summary>
        static float RectEdge(in Square s, float x, float z, float yaw, float w, float d)
        {
            float r = yaw * (MathF.PI / 180f), cs = MathF.Cos(r), sn = MathF.Sin(r), best = float.MaxValue;
            for (int i = -2; i <= 2; i++)
                for (int j = -2; j <= 2; j++)
                {
                    float u = w * 0.25f * i, v = d * 0.25f * j;
                    best = MathF.Min(best, Edge(s, x + u * cs + v * sn, z - u * sn + v * cs, out _, out _));
                }
            return best;
        }

        /// <summary>The frontage spots for a lot of w × d: along each side of each square, in rows <see cref="Offsets"/> off its edge,
        /// squared with it and facing it. <c>Candidate.square</c> is the square's id, <c>source</c> 16, <c>score</c> the row (0 nearest).</summary>
        /// <summary>Probes: told each frontage spot dropped before the checks (side, along, row, why).</summary>
        public static Action<int, float, int, string> Dropped;

        public static void Candidates(float lw, float ld, float greenX, float greenZ, List<Candidate> into, List<Square> squares, bool home = false)
        {
            var all = new List<Square>(squares) { new Square { id = SquareCentres.Town, cx = greenX, cz = greenZ, r = TownSquare.GrownR } };
            var offsets = home ? HomeOffsets : Offsets;
            float past = home ? HomePast : 0f;
            foreach (var s in squares)
            {
                for (int row = 0; row < offsets.Length; row++)
                {
                    float off = offsets[row];
                    if (s.Round) continue; // the town square is counted, not lined
                    float rr = s.yaw * (MathF.PI / 180f), cs = MathF.Cos(rr), sn = MathF.Sin(rr);
                    // the four sides: outward normal in local (u, v), half-length along the side
                    for (int side = 0; side < 4; side++)
                    {
                        float nu = side == 0 ? 1f : side == 1 ? -1f : 0f, nv = side == 2 ? 1f : side == 3 ? -1f : 0f;
                        float half = nu != 0f ? s.hd : s.hw, depth = nu != 0f ? s.hw : s.hd;
                        float nx = nu * cs + nv * sn, nz = -nu * sn + nv * cs; // outward, world
                        float tx = -nz, tz = nx;                                // along the side
                        float yaw = MathF.Atan2(nx, nz) * (180f / MathF.PI);   // front = −normal: toward the square
                        float ox = s.cx + nx * (depth + off + ld * 0.5f), oz = s.cz + nz * (depth + off + ld * 0.5f);
                        // the lot's middle from one corner to the other (a lot past the corner still fronts it, half on)
                        for (float t = -half - past; t <= half + past + 1e-3f; t += Along)
                        {
                            // #861 step 2b: a square house may stand a little past the side's end, beside the church, while its front still faces the square
                            if (MathF.Abs(t) > half + 1e-3f && !Fronts(s, ox + tx * t, oz + tz * t, yaw, ld)) continue;
                            // never on the green's side of the square: that ground is the festival's (its ring, poles and tables round the
                            // green, DanceClearTests) and the town square's, as the plaza keeps to its hall's far side
                            if (Terrain.Dist(ox + tx * t, oz + tz * t, greenX, greenZ) < Terrain.Dist(s.cx, s.cz, greenX, greenZ) - GreenSide) { Dropped?.Invoke(side, t, row, "greenside"); continue; }
                            if (BetweenSquares(s, all, ox + tx * t, oz + tz * t, yaw, lw, ld)) { Dropped?.Invoke(side, t, row, "between"); continue; }
                            // the church square's dances: the people's planner keeps its rings off every lot read with its yaw either way
                            // round, grown by a margin (LifePlanner.FootprintBlocked); that reading must leave the whole square free too
                            if (s.id == SquareCentres.Church && RectEdge(s, ox + tx * t, oz + tz * t, -yaw, lw, ld) < (nu != 0f ? DanceSlide : DanceClear)) { Dropped?.Invoke(side, t, row, "dance"); continue; }
                            into.Add(new Candidate { x = ox + tx * t, z = oz + tz * t, yaw = yaw, w = lw, d = ld, square = s.id, source = 16, score = row });
                        }
                    }
                }
            }
        }
    }
}
