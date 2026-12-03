using System;
using System.Collections.Generic;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>
    /// #861 step 2b (branch vs/861-step2b-townhouses, for the owner to compare; decisions.md 2026-12-03): <b>young households move out to
    /// the square.</b> Once the church square stands (and <see cref="FirstAfterYears"/> more), a young household living in a crowded family
    /// home (at least <see cref="CrowdedAt"/> named people under its roof, a parent of theirs among them) moves into a narrow terrace house
    /// on the church square: a row of 2 or 3 attached houses (<see cref="LotKind.Terrace"/>, one lot each, shared walls, fronts and doors
    /// toward the square) laid with the step-2 frontage rule (<see cref="ClusterPlacer.FrontageRow"/>), the church square first, then the
    /// plaza. The next households fill the row's empty houses (one move a year at most); a new row goes up only when the last is full and
    /// <see cref="EveryYears"/> after it, at most <see cref="MaxRowsPerSquare"/> per square.
    /// <para>Nobody is born or arrives: the population and the economy are unchanged (the terraces are no economy buildings and take
    /// none of its 20 slots; the move only changes which home a household keeps, <see cref="SettleState.homes"/>). Old homes stay where
    /// they are. No dice: the row's size and ties come from hashes. Saved: the lots and <see cref="SettleState.moves"/>; an old save has
    /// neither and loads as it was.</para>
    /// </summary>
    public sealed partial class Settlement
    {
        /// <summary>Off measures the step-2 layout without the terraces (tests: before and after). Never changed by the game.</summary>
        public static bool TownhousesEnabled = true;

        /// <summary>The terrace houses' own lot ids and (Life's) home ids: row × <see cref="RowStride"/> + the house's place in the row, far
        /// above the shared counters, so laying a row never re-rolls the lots after it (their sizes hash from their ids) nor the economy's
        /// id-keyed dice.</summary>
        public const int TerraceLotIdBase = 1 << 21, TerraceHomeIdBase = 1 << 22, RowStride = 4;
        /// <summary>[est] a crowded home: this many living named people under one roof (the game box's homes hold 1 to 12; 4 is a family).</summary>
        public const int CrowdedAt = 5;
        /// <summary>[est] a row's empty house is filled from a home this full (a family of four), so a row doesn't stand half empty for decades.</summary>
        public const int FullAt = 4;
        /// <summary>The cheat ("Move a young household to the square now") takes a home this full when none is crowded.</summary>
        const int DebugFullAt = 3;
        /// <summary>[est] a young household: its head or the partner at most this old.</summary>
        public const float YoungMaxAge = 35f;
        /// <summary>[est] the first move waits this long after the church square stands; a new row this long after the last.</summary>
        public const int FirstAfterYears = 2, EveryYears = 3;
        /// <summary>[est] rows per square at most (2 rows of 2 or 3: up to 6 houses on the church square, then as many by the market).</summary>
        public const int MaxRowsPerSquare = 2;
        /// <summary>The gap left between two houses of a row (their lots must not overlap; the view closes it: shared walls).</summary>
        public const float TerraceSeam = 0.002f;

        public static bool IsTerrace(Lot l) => l != null && l.kind == LotKind.Terrace;
        /// <summary>A terrace house's row (0 the first laid) and its place in the row (0 the left end, seen from the square).</summary>
        public static int RowOf(Lot l) => (l.id - TerraceLotIdBase) / RowStride;
        public static int PlaceInRow(Lot l) => (l.id - TerraceLotIdBase) % RowStride;

        /// <summary>Is the rule acting in this box now (the church square stands; <see cref="SquareFrontage.Active"/>)?</summary>
        public bool TownhousesActive => TownhousesEnabled && SquareFrontage.Active(this);

        /// <summary>The terrace houses standing, in the order they were laid.</summary>
        public List<Lot> Terraces()
        {
            var r = new List<Lot>();
            foreach (var l in Lots) if (!l.retired && l.kind == LotKind.Terrace) r.Add(l);
            return r;
        }

        /// <summary>The houses of one row, left to right.</summary>
        public List<Lot> TerraceRow(int row)
        {
            var r = new List<Lot>();
            foreach (var l in Lots) if (!l.retired && l.kind == LotKind.Terrace && RowOf(l) == row) r.Add(l);
            r.Sort((a, b) => a.id.CompareTo(b.id));
            return r;
        }

        /// <summary>Rows laid so far (the next row's number).</summary>
        public int TerraceRows()
        {
            int n = 0;
            foreach (var l in Lots) if (l.kind == LotKind.Terrace) n = Math.Max(n, RowOf(l) + 1);
            return n;
        }

        /// <summary>The square a terrace house lines (<see cref="SquareCentres"/> id), or -1.</summary>
        public int SquareOfTerrace(Lot l)
        {
            foreach (var s in SquareFrontage.Squares(this)) if (SquareFrontage.Fronts(s, l)) return s.id;
            return -1;
        }

        /// <summary>Rows lining one square.</summary>
        public int RowsOn(int squareId)
        {
            var seen = new HashSet<int>();
            foreach (var l in Terraces()) if (SquareOfTerrace(l) == squareId) seen.Add(RowOf(l));
            return seen.Count;
        }

        /// <summary>The living named people whose home (<see cref="HomeOf"/>) is each lot, by lot id.</summary>
        public Dictionary<int, int> Residents()
        {
            var r = new Dictionary<int, int>();
            foreach (var n in S.notables)
            {
                if (!n.alive) continue;
                var h = HomeOf(n);
                if (h != null) r[h.id] = r.TryGetValue(h.id, out int k) ? k + 1 : 1;
            }
            return r;
        }

        /// <summary>The month step (yearly): a young household may move out (<see cref="TryMoveOut"/>).</summary>
        void TownhouseYear()
        {
            if (TownhousesActive) TryMoveOut(false, out _);
        }

        /// <summary>
        /// A young household moves out of a crowded family home into a terrace house: an empty one if a row has one, else a new row on the
        /// church square (then the plaza) when the last went up at least <see cref="EveryYears"/> ago. <paramref name="now"/> (the debug
        /// cheat "Move a young household to the square now") skips the waits (the church square's first years, the years between rows) and
        /// takes a home of <see cref="DebugFullAt"/> when none is crowded, but never the church square or the room. Null (and why) when
        /// nobody moves.
        /// </summary>
        public MoveOut TryMoveOut(bool now, out string why)
        {
            why = "";
            if (!TownhousesActive) { why = "no church square yet"; return null; }
            var sq = ChurchSquare();
            if (!now && S.month < sq.foundedMonth + FirstAfterYears * SimConfig.MonthsPerYear) { why = "the church square is new"; return null; }
            // a house of a row stands empty: a full home (a family of four) is crowded enough to fill it; the cheat takes a home of three
            // when none is (never one that would be left with fewer than two). Never a move next door: the empty house must be in another
            // row than the old home and its door farther than NearDoor from the old door (else a new row, the church square then the plaza;
            // else no move this year)
            Notable head = null, partner = null, parent = null; Lot from = null;
            bool anyEmpty = EmptyTerrace() != null;
            int need = anyEmpty ? FullAt : CrowdedAt, floor = now ? Math.Min(need, DebugFullAt) : need;
            for (int at = need; at >= floor && head == null; at--) FindMover(out head, out partner, out from, out parent, at);
            if (head == null) { why = "no young household in a crowded home"; return null; }
            var to = EmptyTerraceFor(from);
            if (to == null && anyEmpty)
            {
                // the empty houses are all next door to this household: only a crowded home may start a new row
                head = null;
                floor = now ? Math.Min(CrowdedAt, DebugFullAt) : CrowdedAt;
                for (int at = CrowdedAt; at >= floor && head == null; at--) FindMover(out head, out partner, out from, out parent, at);
                if (head == null) { why = "the empty houses are next door to the crowded home"; return null; }
                to = EmptyTerraceFor(from);
            }
            if (to == null)
            {
                long last = -1;
                foreach (var l in Terraces()) last = Math.Max(last, l.foundedMonth);
                if (!now && last >= 0 && S.month < last + EveryYears * SimConfig.MonthsPerYear) { why = "a row went up lately"; return null; }
                to = LayRow(from);
                if (to == null) { why = "no room for a row on the squares away from the old door"; return null; }
            }
            var m = new MoveOut { month = S.month, head = head.id, partner = partner?.id ?? -1, fromLot = from.id, toLot = to.id, parent = parent?.id ?? -1 };
            Keep(head.id, to.id);
            if (partner != null) Keep(partner.id, to.id); // if the head dies first, the partner keeps the little house
            St.moves ??= new List<MoveOut>();
            St.moves.Add(m);
            core.MoveOutLine(m, St.moves.Count - 1, SquareOfTerrace(to) != SquareCentres.Plaza);
            return m;
        }

        void Keep(int headId, int lotId)
        {
            int i = St.homes.FindIndex(a => a.head == headId);
            if (i >= 0) St.homes[i].lot = lotId; else St.homes.Add(new HomeAssign { head = headId, lot = lotId });
        }

        /// <summary>[est] a move never lands closer than this to the old door (a terrace house is 0.17 to 0.19 u wide): about a house and a
        /// half, so never the house next door.</summary>
        public const float NearDoor = 0.3f;

        /// <summary>Whether a terrace house's door at (<paramref name="x"/>, <paramref name="z"/>) of row <paramref name="row"/> is too close to
        /// <paramref name="from"/> to move to: the same row as the old terrace house, or within <see cref="NearDoor"/> of its door.</summary>
        public bool NextDoor(Lot from, int row, float x, float z)
            => from != null && ((IsTerrace(from) && RowOf(from) == row) || Terrain.Dist(x, z, from.doorX, from.doorZ) < NearDoor);

        /// <summary>The empty terrace house (the first laid) a household from <paramref name="from"/> may move to: not next door
        /// (<see cref="NextDoor"/>). Null when none.</summary>
        public Lot EmptyTerraceFor(Lot from)
        {
            var res = Residents();
            foreach (var l in Terraces()) if (!res.ContainsKey(l.id) && !NextDoor(from, RowOf(l), l.doorX, l.doorZ)) return l;
            return null;
        }

        /// <summary>The terrace house nobody lives in (the first laid), or null.</summary>
        public Lot EmptyTerrace()
        {
            var res = Residents();
            foreach (var l in Terraces()) if (!res.ContainsKey(l.id)) return l;
            return null;
        }

        /// <summary>
        /// The household that moves: its head is a grown-up (<see cref="SimCore.AdultAge"/>) who heads a household of its own, the head or
        /// the partner at most <see cref="YoungMaxAge"/>, living in a home (a terrace house too: its children grow up) with at least <paramref name="crowdedAt"/>
        /// named people, at least two of them staying behind. A household whose parent (the head's or the partner's, heading a household of
        /// their own) lives there first (it is their parents' house; otherwise it is the family house siblings share after the parents),
        /// then a couple, then the younger; ties by a hash. <paramref name="parent"/> is that parent, or null. False when there is none.
        /// </summary>
        public bool FindMover(out Notable head, out Notable partner, out Lot from, out Notable parent, int crowdedAt = CrowdedAt)
        {
            head = partner = parent = null; from = null;
            var res = Residents();
            var members = new Dictionary<int, int>();
            foreach (var n in S.notables)
            {
                if (!n.alive) continue;
                int h = HouseholdHead(n).id;
                members[h] = members.TryGetValue(h, out int k) ? k + 1 : 1;
            }
            float best = float.MinValue;
            foreach (var n in S.notables)
            {
                if (!n.alive || n.age < SimCore.AdultAge || HouseholdHead(n) != n) continue;
                var home = HomeOf(n);
                if (home == null || !res.TryGetValue(home.id, out int under) || under < crowdedAt) continue;
                if (under - (members.TryGetValue(n.id, out int mine) ? mine : 1) < 2) continue;
                var p = n.partnerId >= 0 ? S.notables.Find(q => q.id == n.partnerId && q.alive) : null;
                if (n.age > YoungMaxAge && (p == null || p.age > YoungMaxAge)) continue;
                var elder = ParentUnder(n, home) ?? (p != null ? ParentUnder(p, home) : null);
                // their parents' house first, a couple first, then the younger; ties by a hash
                float sc = (elder != null ? 200f : 0f) + (p != null ? 100f : 0f) - Math.Min(n.age, p?.age ?? 99f) + 0.01f * Terrain.Hash3(Seed, n.id, 79);
                if (sc <= best) continue;
                best = sc; head = n; partner = p; from = home; parent = elder;
            }
            return head != null;
        }

        /// <summary><paramref name="n"/>'s parent, if alive, living in <paramref name="home"/> and heading another household there.</summary>
        Notable ParentUnder(Notable n, Lot home)
        {
            if (n.parentId < 0) return null;
            var p = S.notables.Find(q => q.id == n.parentId);
            if (p == null || !p.alive || HomeOf(p) != home) return null;
            var ph = HouseholdHead(p);
            return ph.id == HouseholdHead(n).id ? null : p;
        }

        /// <summary>Lay a new row on the church square (then the plaza) where a frontage spot fits it: 2 or 3 houses by the row's hash, a
        /// little smaller where it is tight, 2 if 3 don't fit. Its first house, or null.</summary>
        Lot LayRow(Lot from)
        {
            int row = TerraceRows();
            if (row * RowStride + RowStride >= TerraceHomeIdBase - TerraceLotIdBase) return null;
            int n = Terrain.Hash3(Seed, row, 71) < 0.5f ? 3 : 2;
            float uw = Encyclopedia.TerraceUnitW + 0.02f * Terrain.Hash3(Seed, row, 72), ud = Encyclopedia.TerraceUnitD + 0.03f * Terrain.Hash3(Seed, row, 73);
            MarkProps();
            foreach (int sq in new[] { SquareCentres.Church, SquareCentres.Plaza })
            {
                if (RowsOn(sq) >= MaxRowsPerSquare) continue;
                foreach (var (units, kw, kd) in RowTries(n))
                {
                    var tmpl = new Lot { id = TerraceLotIdBase + row * RowStride, kind = LotKind.Terrace, foundedMonth = S.month, w = units * uw * kw, d = ud * kd };
                    if (cluster.FrontageRow(tmpl, sq, c => ClaimRow(c, row, units, uw * kw, ud * kd, from) > 0))
                        return TerraceRow(row).Count > 0 ? TerraceRow(row)[0] : null;
                }
            }
            return null;
        }

        /// <summary>[est] the row's tries: its houses at full size, a little smaller, then 2 houses, then 2 shallower and slimmer ones (a square
        /// hemmed in by older homes leaves only a strip: seed 7's church square, between the guildhall and a barn). Width share, depth share.</summary>
        static (int units, float kw, float kd)[] RowTries(int n) => n == 3
            ? new[] { (3, 1f, 1f), (3, 0.9f, 0.9f), (2, 1f, 1f), (2, 0.9f, 0.9f), (2, 0.9f, ShallowDepth), (2, SlimWidth, ShallowDepth) }
            : new[] { (2, 1f, 1f), (2, 0.9f, 0.9f), (2, 0.9f, ShallowDepth), (2, SlimWidth, ShallowDepth) };

        /// <summary>[est] the last tries' shares: 0.23 to 0.25 u deep (a cottage is 0.34 to 0.38), and slim houses 0.13 to 0.14 u wide.</summary>
        const float ShallowDepth = 0.72f, SlimWidth = 0.75f;

        /// <summary>Claim a row's houses side by side on the frontage spot <paramref name="c"/> (the whole row's rectangle, checked): each its
        /// own lot, its door just outside its front. How many were laid (0: none, the spot is given up).</summary>
        int ClaimRow(Candidate c, int row, int units, float uw, float ud, Lot from)
        {
            float r = c.yaw * (MathF.PI / 180f), cs = MathF.Cos(r), sn = MathF.Sin(r), fx = -sn, fz = -cs;
            var doors = new int[units]; var ux = new float[units]; var uz = new float[units];
            for (int u = 0; u < units; u++)
            {
                float ox = (u - (units - 1) * 0.5f) * uw;
                ux[u] = c.x + ox * cs; uz[u] = c.z - ox * sn;
                int door = SiteMap.CellAt(ux[u] + fx * (ud / 2f + 0.07f), uz[u] + fz * (ud / 2f + 0.07f));
                if (door < 0 || Map.lot[door] != 0 || Map.pond[door]) return 0;
                if (NextDoor(from, row, SiteMap.CXc(door), SiteMap.CZc(door))) return 0; // never next door to the old home
                SiteMap.RectCells(ux[u], uz[u], c.yaw, uw - TerraceSeam, ud, 0f, tmpCells);
                if (tmpCells.Count == 0) return 0;
                doors[u] = door;
            }
            int laid = 0;
            for (int u = 0; u < units; u++)
            {
                var unit = new Lot
                {
                    id = TerraceLotIdBase + row * RowStride + u, buildingId = TerraceHomeIdBase + row * RowStride + u,
                    kind = LotKind.Terrace, foundedMonth = S.month,
                };
                if (!Claim(unit, ux[u], uz[u], c.yaw, uw - TerraceSeam, ud, doors[u], false)) break; // a later house cut off: the row is shorter
                ClearWoodRound(unit);
                laid++;
            }
            return laid;
        }

        /// <summary>Life's stand-in for a terrace house's economy building (it has none): a home of the house's lot, so the planner's homes,
        /// doors and walks work for the people who live there. Never in <see cref="SimState.buildings"/>.</summary>
        public static Building TerraceHome(Lot l) => new Building
        {
            id = l.buildingId, type = BuildingType.Hut, slot = -1, foundedMonth = l.foundedMonth, lotId = l.id,
            x = l.x, z = l.z, yaw = l.yaw, w = l.w, d = l.d, doorX = l.doorX, doorZ = l.doorZ,
        };

        /// <summary>Is this one of the terrace houses' home ids (Life's places)?</summary>
        public static bool IsTerraceHomeId(int buildingId) => buildingId >= TerraceHomeIdBase && buildingId < TerraceHomeIdBase + (1 << 20);
    }
}
