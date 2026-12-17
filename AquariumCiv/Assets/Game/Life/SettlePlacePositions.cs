using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Life
{
    /// <summary>
    /// The planner's places in the world, from M2's settlement layer (#32, <see cref="SimCore.Settlement"/>; growth-lab.md
    /// "M2"): building lots and their doors, the fire and the market's centre, the land features (pond, forest, meadow,
    /// rock, the Keeper's hill and shapings) and nudges, the walking cost and routes along the path network
    /// (the same cost the wear pass walks with, so the paths worn are the paths walked, rule 3), and the homes per family
    /// (<see cref="Settlement.HomeOf"/>: children with a parent, partners together).
    ///
    /// Read-only and dice-free: it never writes the save (the path net's flow buffers are runtime scratch). Walking costs
    /// are cached per destination as whole flow fields and dropped when the settlement changes (a month, a lot, a
    /// shaping), so a planned day costs a few lookups. With settling off (<see cref="SimConfig.settle"/> false) every
    /// query answers false and the planner falls back to its abstract places.
    /// </summary>
    public sealed class SettlePlacePositions : IPlacePositions, IPointRoutes
    {
        readonly SimCore sim;

        public SettlePlacePositions(SimCore sim) { this.sim = sim ?? throw new ArgumentNullException(nameof(sim)); }

        /// <summary>World units of plain ground per unit of the path net's cost (a step into a flat, unworn cell costs 10).</summary>
        public const float LengthPerCost = SiteMap.Cell / 10f;

        // ------------------------------------------------------------------ cache, dropped when the settlement changes
        Settlement st;
        long sig = long.MinValue;
        readonly Dictionary<int, Lot> lotOfBuilding = new Dictionary<int, Lot>();
        readonly Dictionary<Place, int> walkCell = new Dictionary<Place, int>();
        readonly Dictionary<int, int[]> fieldTo = new Dictionary<int, int[]>();
        readonly Dictionary<long, int> routeCost = new Dictionary<long, int>();
        readonly Dictionary<int, Spot> land = new Dictionary<int, Spot>();
        readonly List<int> sources = new List<int>(1), cells = new List<int>(64);
        bool landReady;
        readonly Dictionary<int, int> woodsRank = new Dictionary<int, int>(); // #573: rank -> the cell of the rank-th nearest woods tree

        struct Spot { public float x, z; public Spot(float x, float z) { this.x = x; this.z = z; } }

        /// <summary>Flow fields computed since the last change (tests and the cost log).</summary>
        public int FieldsBuilt { get; private set; }

        bool Ready()
        {
            var s = sim.Settlement;
            if (s == null) { st = null; return false; }
            var S = sim.State;
            long h = S.month;
            h = h * 31 + s.Lots.Count;
            h = h * 31 + S.settle.nextLotId;
            h = h * 31 + S.nudges.Count;
            h = h * 31 + S.buildings.Count;
            h = h * 31 + (int)S.era;
            h = h * 31 + sim.EcoGrownTrees; // #573: a grown tree between months (the woods spot is asked again)
            h = h * 31 + RackSites.Moves(sim); // #700: a rack moved off a path: the rack places are asked again
            h = h * 31 + sim.EcoPondCells; // #495: the pond grows between months' lots: its shore is asked again
            if (h == sig && s == st) return true;
            bool newSettlement = s != st;
            sig = h; st = s;
            lotOfBuilding.Clear(); walkCell.Clear(); land.Clear(); woodsRank.Clear();
            landReady = false; FieldsBuilt = 0;
            // Walking costs only change with the ground (a lot, a shaping, the wear pass every third month): keep the flow
            // fields while every cell's step cost is the same.
            long costs = CostSignature();
            if (newSettlement || costs != costSig) { costSig = costs; fieldTo.Clear(); routeCost.Clear(); }
            foreach (var l in s.Lots)
            {
                if (l.buildingId == 0) continue;
                if (!lotOfBuilding.TryGetValue(l.buildingId, out var old) || (old.retired && !l.retired)) lotOfBuilding[l.buildingId] = l;
            }
            return true;
        }

        long costSig = long.MinValue;

        /// <summary>A hash of every cell's walking cost (0 = can't), as the path net's flow fields see it.</summary>
        long CostSignature()
        {
            unchecked
            {
                long h = 17;
                for (int c = 0; c < SiteMap.N; c++) h = h * 1000003 + st.WalkCost(c);
                return h;
            }
        }

        // ------------------------------------------------------------------ IPlacePositions

        public bool TryGetPosition(Place place, out float x, out float z)
        {
            x = z = 0f;
            return Ready() && Position(place, false, out x, out z);
        }

        public bool TryWalkLength(Place from, Place to, out float length)
        {
            length = 0f;
            if (!Ready()) return false;
            int a = WalkCell(from), b = WalkCell(to);
            if (a < 0 || b < 0) return false;
            if (a == b) return true;
            int d = RouteCost(a, b);
            if (d < 0) return false;
            length = d * LengthPerCost;
            return true;
        }

        public bool TryRoute(Place from, Place to, List<Waypoint> into)
        {
            into.Clear();
            if (!Ready()) return false;
            int a = WalkCell(from), b = WalkCell(to);
            if (a < 0 || b < 0) return false;
            if (!st.Net.Trace(FieldTo(b), a, cells)) return false;
            foreach (int c in cells) into.Add(new Waypoint(SiteMap.CXc(c), SiteMap.CZc(c)));
            return true;
        }

        public bool TryRouteFrom(float x, float z, Place to, List<Waypoint> into)
        {
            into.Clear();
            if (!Ready()) return false;
            int a = Walkable(x, z), b = WalkCell(to);
            if (a < 0 || b < 0) return false;
            if (!st.Net.Trace(FieldTo(b), a, cells)) return false;
            foreach (int c in cells) into.Add(new Waypoint(SiteMap.CXc(c), SiteMap.CZc(c)));
            return true;
        }

        public bool TryGetHome(Notable n, out int buildingId, out int householdId)
        {
            buildingId = householdId = -1;
            if (n == null || !Ready()) return false;
            var lot = st.HomeOf(n);
            if (lot == null || lot.buildingId == 0) return false;
            buildingId = lot.buildingId;
            householdId = st.HouseholdHead(n).id;
            return true;
        }

        public void GetHomes(List<int> buildingIds)
        {
            buildingIds.Clear();
            if (!Ready()) return;
            foreach (var l in st.Homes()) if (l.buildingId != 0) buildingIds.Add(l.buildingId);
        }

        // ------------------------------------------------------------------ walking

        /// <summary>The path-net cell a walk to or from the place starts or ends on: the door (or the spot), moved to the
        /// nearest walkable cell. −1 if the place has no spot.</summary>
        public int WalkCell(Place p)
        {
            if (!Ready()) return -1;
            if (walkCell.TryGetValue(p, out int c)) return c;
            c = Position(p, true, out float x, out float z) ? Walkable(x, z) : -1;
            walkCell[p] = c;
            return c;
        }

        /// <summary>The walking cost of the route from cell a to cell b (−1 = no way): the steps into each cell after the
        /// first, diagonals ×1.4, as the path net counts them. The route is <see cref="Settlement.Route"/>'s: the same
        /// descent of the same flow field (cached per destination here, so it costs a trace, not a search).</summary>
        int RouteCost(int a, int b)
        {
            long key = (long)a * SiteMap.N + b;
            if (routeCost.TryGetValue(key, out int cost)) return cost;
            cost = -1;
            if (st.Net.Trace(FieldTo(b), a, cells))
            {
                cost = 0;
                for (int i = 1; i < cells.Count; i++)
                {
                    int c = cells[i], p = cells[i - 1];
                    int step = st.WalkCost(c);
                    if (step == 0) step = 10; // the destination's own cell when it is the spot itself
                    cost += SiteMap.I(c) != SiteMap.I(p) && SiteMap.J(c) != SiteMap.J(p) ? step * 14 / 10 : step;
                }
            }
            routeCost[key] = cost;
            return cost;
        }

        int[] FieldTo(int cell)
        {
            if (fieldTo.TryGetValue(cell, out var f)) return f;
            sources.Clear(); sources.Add(cell);
            f = (int[])st.Net.Flow(sources, true).Clone();
            fieldTo[cell] = f;
            FieldsBuilt++;
            return f;
        }

        int Walkable(float x, float z)
        {
            x = Math.Max(-Terrain.HX + 0.05f, Math.Min(Terrain.HX - 0.05f, x));
            z = Terrain.ClampZ(z, 0.05f);
            int c = SiteMap.CellAt(x, z);
            if (c < 0) return -1;
            if (st.WalkCost(c) > 0) return c;
            int ci = SiteMap.I(c), cj = SiteMap.J(c), best = -1, bestD = int.MaxValue;
            for (int r = 1; r <= 10 && best < 0; r++)
                for (int dj = -r; dj <= r; dj++)
                    for (int di = -r; di <= r; di++)
                    {
                        if (Math.Max(Math.Abs(di), Math.Abs(dj)) != r) continue;
                        int i = ci + di, j = cj + dj;
                        if (i < 0 || j < 0 || i >= SiteMap.NX || j >= SiteMap.NZ) continue;
                        int nc = SiteMap.Index(i, j);
                        if (st.WalkCost(nc) == 0) continue;
                        int d = di * di + dj * dj;
                        if (d < bestD || (d == bestD && nc < best)) { bestD = d; best = nc; }
                    }
            return best;
        }

        /// <summary>#521: the stream bed's other dry patches for digging roots: a few steps either side of the bed, on the nearest
        /// walkable ground (the bed itself stays patch 0). Falls back to the bed when there is nothing walkable near.</summary>
        void DigSpot(int index, ref float x, ref float z)
        {
            float a = index == 1 ? 0.6f : 3.4f; // radians: one patch each side
            int c = Walkable(x + 0.5f * (float)Math.Cos(a), z + 0.5f * (float)Math.Sin(a));
            if (c < 0) return;
            x = SiteMap.CXc(c); z = SiteMap.CZc(c);
        }

        // ------------------------------------------------------------------ positions

        /// <summary>Where a place is. <paramref name="door"/>: where a walk to it ends (a lot's door) rather than where the
        /// activity happens (a field's middle).</summary>
        bool Position(Place p, bool door, out float x, out float z)
        {
            x = z = 0f;
            switch (p.kind)
            {
                case PlaceKind.None: return false;
                case PlaceKind.Puddle:
                    if (p.index < 0 || p.index >= SiteMap.N) return false;
                    x = SiteMap.CXc(p.index); z = SiteMap.CZc(p.index);
                    return true;
                case PlaceKind.Arrival: return ArrivalSpot(p.index, out x, out z); // P9 #424
                case PlaceKind.Nudge:
                    foreach (var n in sim.State.nudges) if (n.id == p.index) { x = n.x; z = n.z; return true; }
                    return false;
                case PlaceKind.Fire:
                    st.Fire(out x, out z, out _);
                    return true;
                case PlaceKind.Market:
                    st.MarketCentre(out x, out z);
                    return true;
                case PlaceKind.Plaza: // #862: the plaza's open side, where the way meets it (the view stands people at the stalls), else the market's centre
                {
                    var pl = st.Plaza();
                    if (pl == null) { st.MarketCentre(out x, out z); return true; }
                    x = pl.doorX; z = pl.doorZ; // one point for the walk and the place, so a walk's time is the route's (LifeWiringTests)
                    return true;
                }
                case PlaceKind.ChurchSquare: // #861: the church square's middle (one point for the walk and the place); the town square without one
                {
                    var cs = st.ChurchSquare();
                    if (cs == null) { x = st.GreenX; z = st.GreenZ; return true; }
                    x = cs.x; z = cs.z;
                    return true;
                }
                case PlaceKind.DuckPen: // #431: outside the gate (the lot's door) or the pen's middle; before the lot stands, the pond's shore
                case PlaceKind.FishPond:
                {
                    var l = p.kind == PlaceKind.DuckPen ? st.DuckPen() : st.FishPondLot();
                    if (l == null) return Position(Place.Land(PlaceKind.Pond), door, out x, out z);
                    if (p.index == 1) { x = l.x; z = l.z; }
                    else { x = l.doorX; z = l.doorZ; }
                    return true;
                }
                case PlaceKind.Smokehouse: // #878 (B91.11): a spot on the smokehouse (index = SmokeTanSpots.Smoke) or its door; before it stands, the fish rack
                case PlaceKind.Tannery: // #878: a spot on the tannery (index = SmokeTanSpots.Tan) or its door; before it stands, the hide rack
                {
                    bool smoke = p.kind == PlaceKind.Smokehouse;
                    var l = smoke ? st.Smokehouse() : st.Tannery();
                    if (l == null) return Position(Place.Land(smoke ? PlaceKind.FishRack : PlaceKind.HideRack), door, out x, out z);
                    if (p.index < 0) { x = l.doorX; z = l.doorZ; return true; }
                    var sp = smoke ? SmokeTanSpots.Of((SmokeTanSpots.Smoke)p.index) : SmokeTanSpots.Of((SmokeTanSpots.Tan)p.index);
                    SmokeTanSpots.ToBox(l.x, l.z, l.yaw, l.w, l.d, sp.x, sp.z, out x, out z);
                    return true;
                }
                case PlaceKind.SupperTable: // #986 (B93): the long table's middle, or the cook's spot at the stand; no table: the green
                {
                    if (!SupperTable.For(sim, out var t)) { x = st.GreenX; z = st.GreenZ; return true; }
                    if (p.index == 1) { SupperTable.CookSpot(t, out x, out z); return true; }
                    x = t.x; z = t.z;
                    return true;
                }
                case PlaceKind.Weir: // #432: the bank beside it (the lot's door) or the trap in the water; before it stands, the pond's shore
                {
                    var l = st.Weir();
                    if (l == null) return Position(Place.Land(PlaceKind.Pond), door, out x, out z);
                    if (p.index == 1) { x = l.x; z = l.z; }
                    else { x = l.doorX; z = l.doorZ; }
                    return true;
                }
                case PlaceKind.BushCell: // P8 #288
                case PlaceKind.Deadfall: // #656/#677: the tree's foot
                    if (p.index < 0 || p.index >= SiteMap.N) return false;
                    x = SiteMap.CXc(p.index); z = SiteMap.CZc(p.index);
                    return true;
                case PlaceKind.Glass: return GlassSpot(p.index, out x, out z);
                case PlaceKind.Relic: return RelicSpot(p.index, out x, out z);
                case PlaceKind.Tower: // #404: the lookout tower, once it stands
                {
                    var t = sim.TowerGroup;
                    if (t == null || !sim.TowerStands) return false;
                    x = t.towerX; z = t.towerZ;
                    return true;
                }
                case PlaceKind.Prop: // #371: the thing a choice left
                {
                    var cp = sim.FindConsequenceProp(p.index);
                    if (cp == null || !cp.placed) return false;
                    x = cp.x; z = cp.z;
                    return true;
                }
            }
            if (p.IsBuilding)
            {
                if (!lotOfBuilding.TryGetValue(p.buildingId, out var lot))
                {
                    if (p.kind == PlaceKind.Green) { x = st.GreenX; z = st.GreenZ; return true; }
                    return false;
                }
                bool middle = lot.open || (!door && (lot.kind == LotKind.Farm || lot.kind == LotKind.Pasture || lot.kind == LotKind.Orchard));
                if (middle) { x = lot.x; z = lot.z; }
                else { x = lot.doorX; z = lot.doorZ; }
                return true;
            }
            if (p.kind == PlaceKind.Green) { x = st.GreenX; z = st.GreenZ; return true; }
            if (!landReady) BuildLand();
            int key = (int)p.kind * 4 + (p.kind is PlaceKind.Remembering or PlaceKind.Stash or PlaceKind.FishRack or PlaceKind.HideRack && p.index == 1 ? 1
                : p.kind == PlaceKind.Remembering && p.index == 2 ? 2 : 0); // #923: index 2, the church's middle (the mourners' fan faces away from it)
            if (!land.TryGetValue(key, out var s)) return false;
            x = s.x; z = s.z;
            if (p.kind == PlaceKind.Woods && p.index > 0 && sim != null && sim.EcologyOn) // #573: the next grown wild tree (two choppers to a tree)
            {
                // #730: a cached tree the landscaping tool lifted (or that fell) is looked up again, so no chopper works at bare ground
                if (!woodsRank.TryGetValue(p.index, out int wcell) || (wcell >= 0 && (AquariumCiv.Sim.Eco.EcoCover)sim.State.eco.cover[wcell] != AquariumCiv.Sim.Eco.EcoCover.Tree))
                    woodsRank[p.index] = wcell = sim.WoodsTreeCell(st.GreenX, st.GreenZ, p.index);
                if (wcell < 0) return false;
                x = SiteMap.CXc(wcell); z = SiteMap.CZc(wcell);
            }
            if (p.kind == PlaceKind.Stream && p.index > 0) DigSpot(p.index, ref x, ref z); // #521: the stream bed other dry patches
            return true;
        }

        /// <summary>The land places, once per change: the nearest of each feature to the green (the people's land is what's
        /// close), the Keeper's shapings and the answers' lots first.</summary>
        void BuildLand()
        {
            landReady = true;
            var map = st.Map;
            float gx = st.GreenX, gz = st.GreenZ;
            const float mx = Terrain.HX - Terrain.GlassMargin, mz = Terrain.HZ - Terrain.GlassMargin;
            int edge = -1, woods = -1, bushes = -1, meadow = -1, rock = -1, road = -1, hill = -1;
            float dEdge = float.MaxValue, dWoods = float.MaxValue, dBushes = float.MaxValue, dMeadow = float.MaxValue, dRock = float.MaxValue;
            float dRoad = -1f, hHill = float.MinValue;
            int keeperTree = sim != null && sim.State.eco != null && sim.State.eco.on ? sim.State.eco.treeCell : -1; // #493: never a woods / chopping spot
            bool livingWoods = sim != null && sim.EcologyOn; // #573: on a living land the woods is a grown wild tree away from the Keeper's tree (or nothing: the edge is not chopped)
            for (int c = 0; c < SiteMap.N; c++)
            {
                float x = SiteMap.CXc(c), z = SiteMap.CZc(c);
                if (Math.Abs(x) > mx || Math.Abs(z - Terrain.CZ) > mz) continue;
                float d = (x - gx) * (x - gx) + (z - gz) * (z - gz);
                bool water = map.Water(c);
                if (map.Forest(c))
                {
                    if (c == keeperTree) continue;
                    if (d < dEdge) { dEdge = d; edge = c; }
                    if (!livingWoods && d < dWoods && ForestAround(map, c) >= 8) { dWoods = d; woods = c; }
                }
                else if (!water && st.WalkCost(c) > 0 && d < dBushes && ForestAround(map, c) > 0) { dBushes = d; bushes = c; }
                if (map.Has(c, SiteMap.FMeadow) && d < dMeadow) { dMeadow = d; meadow = c; }
                if (map.Rock(c) && d < dRock) { dRock = d; rock = c; }
                if (map.tier[c] >= PathNet.Trail && d > dRoad) { dRoad = d; road = c; }
                if (!water)
                {
                    float h = st.HeightAt(x, z);
                    if (h > hHill) { hHill = h; hill = c; }
                }
            }
            if (livingWoods) woods = sim.WoodsTreeCell(gx, gz);
            else if (woods < 0) woods = edge;
            if (bushes < 0) bushes = edge;

            // The pond's shore nearest the green.
            float px = map.spec.pondX, pz = map.spec.pondZ;
            float sx = px, sz = pz;
            {
                float dx = gx - px, dz = gz - pz, len = (float)Math.Sqrt(dx * dx + dz * dz);
                if (len > 1e-4f)
                    for (float t = 0f; t <= len; t += 0.05f)
                    {
                        sx = px + dx / len * t; sz = pz + dz / len * t;
                        int c = SiteMap.CellAt(sx, sz);
                        if (c >= 0 && !map.Water(c)) break;
                    }
            }
            // #495: on a living land the water is the eco pond's open water (what is drawn), and the shore is its dry edge nearest the green.
            if (PondShore.NearestShore(sim, gx, gz, 0, out float shx, out float shz, out _, out _)) { sx = shx; sz = shz; }
            var shore = new Spot(sx, sz);

            // The midden: out past the green, away from the pond.
            Spot midden;
            {
                float dx = gx - px, dz = gz - pz, len = (float)Math.Sqrt(dx * dx + dz * dz);
                if (len < 1e-4f) { dx = 1f; dz = 0f; len = 1f; }
                midden = new Spot(Math.Max(-mx, Math.Min(mx, gx + dx / len * 1.4f)), Terrain.CZ + Math.Max(-mz, Math.Min(mz, gz + dz / len * 1.4f - Terrain.CZ)));
            }

            Spot? commons = null;
            if (st.State.commons.Count > 0) commons = new Spot(st.State.commons[0].x, st.State.commons[0].z);

            Spot? Cell(int c) => c < 0 ? (Spot?)null : new Spot(SiteMap.CXc(c), SiteMap.CZc(c));
            Spot? LotOfKind(LotKind k, bool door)
            {
                Lot best = null;
                foreach (var l in st.Lots) if (l.kind == k && !l.retired && (best == null || l.id < best.id)) best = l;
                return best == null ? (Spot?)null : door ? new Spot(best.doorX, best.doorZ) : new Spot(best.x, best.z);
            }
            Spot? NudgeOf(string kind, string deposit = null)
            {
                Nudge best = null; float bd = float.MaxValue;
                foreach (var n in sim.State.nudges)
                {
                    if (n.kind != kind) continue;
                    if (deposit != null && SimCore.Deposit(map.spec, n.x, n.z) != deposit) continue;
                    float d = (n.x - gx) * (n.x - gx) + (n.z - gz) * (n.z - gz);
                    if (d < bd || (d == bd && best != null && n.id < best.id)) { bd = d; best = n; }
                }
                return best == null ? (Spot?)null : new Spot(best.x, best.z);
            }
            void Set(PlaceKind k, params Spot?[] options)
            {
                foreach (var o in options)
                    if (o.HasValue) { land[(int)k * 4] = o.Value; return; }
            }

            var outcrop = LotOfKind(LotKind.Quarry, false) ?? NudgeOf(SimCore.NudgeKind.Outcrop, "stone") ?? Cell(rock) ?? Cell(hill);
            var clay = NudgeOf(SimCore.NudgeKind.Outcrop, "clay") ?? LotOfKind(LotKind.Kiln, false) ?? shore;
            Set(PlaceKind.Pond, shore);
            Set(PlaceKind.Stream, NudgeOf(SimCore.NudgeKind.Channel), shore);
            Set(PlaceKind.Woods, Cell(woods));
            Set(PlaceKind.ForestEdge, Cell(edge));
            Set(PlaceKind.Bushes, Cell(bushes));
            Set(PlaceKind.Meadow, NudgeOf(SimCore.NudgeKind.DyeMeadow), Cell(meadow), commons, Cell(bushes));
            Set(PlaceKind.Pasture, LotOfKind(LotKind.Pasture, false), NudgeOf(SimCore.NudgeKind.Herd), commons, Cell(meadow), Cell(bushes));
            Set(PlaceKind.ClayBank, clay);
            Set(PlaceKind.Outcrop, outcrop);
            Set(PlaceKind.Smithy, LotOfKind(LotKind.Smithy, true), NudgeOf(SimCore.NudgeKind.Outcrop, "ore"), outcrop);
            Set(PlaceKind.Kiln, LotOfKind(LotKind.Kiln, true), clay);
            Set(PlaceKind.Hill, Cell(hill));
            Set(PlaceKind.Midden, midden);
            Set(PlaceKind.Road, Cell(road), midden);
            Set(PlaceKind.Remembering, new Spot(gx + st.GreenRadius * 0.9f, gz)); // the cairn at the green's rim
            // the churchyard: #923, at the graves of the church's look (by the camera-side ones); index 2 is the church's middle, so the
            // view fans the mourners out on the graves' open side (PeopleView)
            Lot churchLot = null;
            foreach (var cl in st.Lots) if (cl.kind == LotKind.Church && !cl.retired && (churchLot == null || cl.id < churchLot.id)) churchLot = cl;
            if (churchLot != null)
            {
                ChurchLooks.MournLocal(ChurchLooks.Of(st.Lean, sim.State.era), churchLot.w, churchLot.d, out float mournLx, out float mournLz);
                ChurchLooks.ToBox(churchLot, mournLx, mournLz, out float mournX, out float mournZ);
                land[(int)PlaceKind.Remembering * 4 + 1] = new Spot(mournX, mournZ);
                land[(int)PlaceKind.Remembering * 4 + 2] = new Spot(churchLot.x, churchLot.z);
            }
            else land[(int)PlaceKind.Remembering * 4 + 1] = land[(int)PlaceKind.Remembering * 4];

            // #150: the camp's stash.
            st.Fire(out float fx, out float fz, out _);
            CampStash.At(fx, fz, CampStash.StandRadius, out float wx, out float wz);
            land[(int)PlaceKind.Stash * 4] = new Spot(wx, wz);
            CampStash.At(fx, fz, CampStash.PileRadius, out wx, out wz);
            land[(int)PlaceKind.Stash * 4 + 1] = new Spot(wx, wz);
            // #543: the fish rack by the fire (0 = where people stand, 1 = the rack's middle)
            float fishA = RackSites.Fish(sim, fx, fz); // #700: off the paths
            FishRackSpot.At(fx, fz, fishA, FishRackSpot.StandRadius, out wx, out wz);
            land[(int)PlaceKind.FishRack * 4] = new Spot(wx, wz);
            FishRackSpot.At(fx, fz, fishA, FishRackSpot.Distance, out wx, out wz);
            land[(int)PlaceKind.FishRack * 4 + 1] = new Spot(wx, wz);
            // sign-off 2026-11-14: the hide rack (LifePlanner.HideFrame's own sums): 1 = its middle, 0 = a step toward the fire, to scrape at
            {
                float a = RackSites.Hide(sim, fx, fz);
                float ux = (float)System.Math.Cos(a), uz = (float)System.Math.Sin(a);
                land[(int)PlaceKind.HideRack * 4 + 1] = new Spot(fx + ux * LifePlanner.HideFrameDistance, fz + uz * LifePlanner.HideFrameDistance);
                land[(int)PlaceKind.HideRack * 4] = new Spot(fx + ux * (LifePlanner.HideFrameDistance - 0.12f), fz + uz * (LifePlanner.HideFrameDistance - 0.12f));
            }
        }

        /// <summary>P9 #424: a spot to stand and look at placed life (<see cref="PlaceKind.Arrival"/>: index = cell × 8 + slot). Slot 0 is
        /// <see cref="ArrivalNear"/> from the cell toward the fire (the kid who runs over), slots 1–7 fan out at <see cref="ArrivalWatch"/> on
        /// the fire's side (±70°). From a water cell the spot is pushed out to its bank, so nobody stands in the pond.</summary>
        public static bool ArrivalSpotOf(SimCore sim, int index, float fireX, float fireZ, out float x, out float z)
        {
            x = z = 0f;
            if (index < 0) return false;
            int cell = index / 8, slot = index % 8;
            if (cell < 0 || cell >= SiteMap.N) return false;
            float cx = SiteMap.CXc(cell), cz = SiteMap.CZc(cell);
            float dx = fireX - cx, dz = fireZ - cz, d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < 1e-4f) { dx = 0f; dz = -1f; } else { dx /= d; dz /= d; }
            float r = slot == 0 ? ArrivalNear : ArrivalWatch;
            if (slot > 0)
            {
                float a = ((slot + 1) / 2) * (slot % 2 == 1 ? 1f : -1f) * 0.35f; // radians: 0.35, -0.35, 0.7, -0.7, 1.05, -1.05, 1.4
                float c = (float)Math.Cos(a), s = (float)Math.Sin(a);
                (dx, dz) = (dx * c - dz * s, dx * s + dz * c);
            }
            bool Wet(float px, float pz)
            {
                int k = SiteMap.CellAt(px, pz);
                return k >= 0 && sim.EcoCoverAt(k) == Sim.Eco.EcoCover.Water;
            }
            x = cx; z = cz;
            if (Wet(cx, cz)) for (int i = 0; i < 80 && Wet(x, z); i++) { x += dx * 0.03f; z += dz * 0.03f; } // to the bank first
            x += dx * r; z += dz * r;
            return true;
        }

        /// <summary>B12.0: the kid stops this far from the spot, the watchers this far [est].</summary>
        public const float ArrivalNear = 0.4f, ArrivalWatch = 0.6f;

        bool ArrivalSpot(int index, out float x, out float z)
        {
            st.Fire(out float fx, out float fz, out _);
            return ArrivalSpotOf(sim, index, fx, fz, out x, out z);
        }

        /// <summary>#92: where the people stand at the front glass: on walkable ground just inside the wall
        /// (<paramref name="side"/>: 0 = -z, 1 = +x, 2 = +z, 3 = -x), across from the green.</summary>
        bool GlassSpot(int side, out float x, out float z)
        {
            x = z = 0f;
            int key = (int)PlaceKind.Glass * 4 + (side & 3);
            if (land.TryGetValue(key, out var s)) { x = s.x; z = s.z; return true; }
            const float inset = 0.18f, ends = 0.6f;
            float gx = st.GreenX, gz = st.GreenZ;
            float tx, tz;
            switch (side & 3)
            {
                case 0: tx = Clamp(gx, Terrain.HX - ends); tz = Terrain.ZMin + inset; break;
                case 2: tx = Clamp(gx, Terrain.HX - ends); tz = Terrain.ZMax - inset; break;
                case 1: tx = Terrain.HX - inset; tz = Terrain.ClampZ(gz, ends); break;
                default: tx = -Terrain.HX + inset; tz = Terrain.ClampZ(gz, ends); break;
            }
            int c = Walkable(tx, tz);
            if (c < 0) return false;
            s = new Spot(SiteMap.CXc(c), SiteMap.CZc(c));
            land[key] = s;
            x = s.x; z = s.z;
            return true;
        }

        static float Clamp(float v, float m) => Math.Max(-m, Math.Min(m, v));

        /// <summary>#92: a relic's spot (index into <see cref="RelicId.All"/>): the Festival Mask's dance at the fire, the
        /// Keeper Doll's post at the shrine's (or the green's) door, the others where the sim put them (where the crumb fell,
        /// the pulled weeds, the lamp), on the nearest walkable ground.</summary>
        bool RelicSpot(int index, out float x, out float z)
        {
            x = z = 0f;
            if (index < 0 || index >= RelicId.All.Length) return false;
            Relic r = null;
            foreach (var q in sim.State.relics ?? new List<Relic>()) if (q.id == RelicId.All[index]) { r = q; break; }
            if (r == null) return false;
            if (r.id == RelicId.FestivalMask) { st.Fire(out x, out z, out _); return true; }
            if (r.id == RelicId.KeeperDoll && r.buildingId >= 0 && lotOfBuilding.TryGetValue(r.buildingId, out var lot) && !lot.open)
            {
                // By the shrine's door, but a step out in front of it, not against the wall: the doll in the arms must not clip the
                // roof or a neighbour's stall (#275).
                lot.Front(out float fx, out float fz);
                return ClearPost(lot.doorX + fx * RitualClearance.Margin, lot.doorZ + fz * RitualClearance.Margin, out x, out z);
            }
            float rx = r.x, rz = r.z;
            // No spot of its own, or one in the middle of the green / at the fire (the doll before a shrine, a lens with no
            // lamp, a crumb given by the debug panel): on the green's rim, each relic at its own place round it, so they
            // never stand in the well or on top of each other (#92 phase 2).
            float gx = st.GreenX, gz = st.GreenZ;
            if ((rx == 0f && rz == 0f) || (rx - gx) * (rx - gx) + (rz - gz) * (rz - gz) < 0.5f * 0.5f)
            {
                double a = 0.9 + index * 1.25;
                rx = gx + (float)Math.Cos(a) * 0.62f;
                rz = gz + (float)Math.Sin(a) * 0.62f;
            }
            int c = Walkable(rx, rz);
            if (c < 0) return false;
            x = SiteMap.CXc(c); z = SiteMap.CZc(c);
            if (r.id == RelicId.KeeperDoll) return ClearPost(x, z, out x, out z); // #275
            return true;
        }

        /// <summary>#275: the nearest walkable post to a point that keeps <see cref="RitualClearance.Margin"/> from every
        /// building; the point itself (on walkable ground) when there is none (a packed town: better a snug post than none).</summary>
        bool ClearPost(float wx, float wz, out float x, out float z)
        {
            if (RitualClearance.FindPost(st, wx, wz, (px, pz) => { int k = SiteMap.CellAt(px, pz); return k >= 0 && st.WalkCost(k) > 0; }, out x, out z)) return true;
            int c = Walkable(wx, wz);
            if (c < 0) { x = z = 0f; return false; }
            x = SiteMap.CXc(c); z = SiteMap.CZc(c);
            return true;
        }

        static int ForestAround(SiteMap map, int c)
        {
            int ci = SiteMap.I(c), cj = SiteMap.J(c), n = 0;
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    if (di == 0 && dj == 0) continue;
                    int i = ci + di, j = cj + dj;
                    if (i < 0 || j < 0 || i >= SiteMap.NX || j >= SiteMap.NZ) continue;
                    if (map.Forest(SiteMap.Index(i, j))) n++;
                }
            return n;
        }
    }
}
