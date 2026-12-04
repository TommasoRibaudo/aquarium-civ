using System;
using System.Collections.Generic;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>
    /// #861 step 2b (branch vs/861-step2b-townhouses, for the owner to compare; decisions.md 2026-12-03): <b>young households move out to
    /// the square.</b> Once the church square stands (and <see cref="FirstAfterYears"/> more), a young household living in a crowded family
    /// home (at least <see cref="CrowdedAt"/> named people under its roof, a parent of theirs among them) moves into a new house on the
    /// church square: a normal home of the town (a full-size house lot, <see cref="LotKind.SquareHome"/>, dressed by the view as the era's
    /// home, its front and door toward the square), laid with the step-2 frontage rule (<see cref="ClusterPlacer.FrontageRow"/>) like the
    /// burgage plots of an old market square: side by side along its edge. The church square first (at most <see cref="MaxOnChurch"/>), then
    /// the plaza (at most <see cref="MaxOnPlaza"/>). Never shrunk: if a full-size house doesn't fit, nobody moves that year. The next
    /// households fill an empty one (one move a year at most); a new house goes up only when none stands empty and <see cref="EveryYears"/>
    /// after the last.
    /// <para>Nobody is born or arrives: the population and the economy are unchanged (the houses are no economy buildings and take none of
    /// its 20 slots; the move only changes which home a household keeps, <see cref="SettleState.homes"/>). Old homes stay where they are.
    /// No dice: sizes and ties come from hashes. Saved: the lots and <see cref="SettleState.moves"/>; an old save has neither and loads as
    /// it was.</para>
    /// </summary>
    public sealed partial class Settlement
    {
        /// <summary>Off measures the step-2 layout without the move-out houses (tests: before and after). Never changed by the game.</summary>
        public static bool TownhousesEnabled = true;

        /// <summary>The move-out houses' own lot ids and (Life's) home ids: the house's number in the order laid, far above the shared
        /// counters, so laying one never re-rolls the lots after it (their sizes hash from their ids) nor the economy's id-keyed dice.</summary>
        public const int SquareHomeLotIdBase = 1 << 21, SquareHomeIdBase = 1 << 22;
        /// <summary>[est] a crowded home: this many living named people under one roof (the game box's homes hold 1 to 12; 4 is a family).</summary>
        public const int CrowdedAt = 5;
        /// <summary>[est] an empty square house is filled from a home this full (a family of four), so it doesn't stand empty for decades.</summary>
        public const int FullAt = 4;
        /// <summary>The cheat ("Move a young household to the square now") takes a home this full when none is crowded.</summary>
        const int DebugFullAt = 3;
        /// <summary>[est] a young household: its head or the partner at most this old.</summary>
        public const float YoungMaxAge = 35f;
        /// <summary>[est] the first move waits this long after the church square stands; a new house this long after the last.</summary>
        public const int FirstAfterYears = 2, EveryYears = 3;
        /// <summary>[est] move-out houses per square at most (outside the economy's 20 slots): the church square's, the plaza's.</summary>
        public const int MaxOnChurch = 4, MaxOnPlaza = 2;

        public static bool IsSquareHome(Lot l) => l != null && l.kind == LotKind.SquareHome;
        /// <summary>A move-out house's number (0 the first laid).</summary>
        public static int NumberOf(Lot l) => l.id - SquareHomeLotIdBase;

        /// <summary>Is the rule acting in this box now (the church square stands; <see cref="SquareFrontage.Active"/>)?</summary>
        public bool TownhousesActive => TownhousesEnabled && SquareFrontage.Active(this);

        /// <summary>The move-out houses standing, in the order they were laid.</summary>
        public List<Lot> SquareHomes()
        {
            var r = new List<Lot>();
            foreach (var l in Lots) if (!l.retired && l.kind == LotKind.SquareHome) r.Add(l);
            return r;
        }

        /// <summary>Move-out houses laid so far (the next one's number).</summary>
        public int SquareHomesLaid()
        {
            int n = 0;
            foreach (var l in Lots) if (l.kind == LotKind.SquareHome) n = Math.Max(n, NumberOf(l) + 1);
            return n;
        }

        /// <summary>The square a move-out house lines (<see cref="SquareCentres"/> id), or -1.</summary>
        public int SquareOfHome(Lot l)
        {
            foreach (var s in SquareFrontage.Squares(this)) if (SquareFrontage.Fronts(s, l)) return s.id;
            return -1;
        }

        /// <summary>Move-out houses lining one square.</summary>
        public int HomesOn(int squareId)
        {
            int n = 0;
            foreach (var l in SquareHomes()) if (SquareOfHome(l) == squareId) n++;
            return n;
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
        /// A young household moves out of a crowded family home into a house on a square: an empty one if one stands empty, else a new one on
        /// the church square (then the plaza) when the last went up at least <see cref="EveryYears"/> ago. <paramref name="now"/> (the debug
        /// cheat "Move a young household to the square now") skips the waits (the church square's first years, the years between houses) and
        /// moves a couple with kids first (FindMover family: any home, so the beat has 2+ carriers), but never without the church square or the room. Null (and why) when
        /// nobody moves.
        /// </summary>
        public MoveOut TryMoveOut(bool now, out string why)
        {
            why = "";
            if (!TownhousesActive) { why = "no church square yet"; return null; }
            var sq = ChurchSquare();
            if (!now && S.month < sq.foundedMonth + FirstAfterYears * SimConfig.MonthsPerYear) { why = "the church square is new"; return null; }
            // a square house stands empty: a full home (a family of four) is crowded enough to fill it; the cheat takes a home of three
            // when none is (never one that would be left with fewer than two). Never a move next door: the empty house's door farther than
            // NearDoor from the old door (else a new house, the church square then the plaza; else no move this year)
            Notable head = null, partner = null, parent = null; Lot from = null;
            bool anyEmpty = EmptySquareHome() != null;
            int need = anyEmpty ? FullAt : CrowdedAt, floor = now ? Math.Min(need, DebugFullAt) : need;
            // the cheat shows the beat: of every home it may take, a couple with kids first (2+ people carry), not the most crowded home
            if (now) FindMover(out head, out partner, out from, out parent, floor, family: true);
            for (int at = need; at >= floor && head == null; at--) FindMover(out head, out partner, out from, out parent, at);
            if (head == null) { why = "no young household in a crowded home"; return null; }
            var to = EmptySquareHomeFor(from);
            if (to == null && anyEmpty)
            {
                // the empty houses are all next door to this household: only a crowded home may have a new one built
                head = null;
                floor = now ? Math.Min(CrowdedAt, DebugFullAt) : CrowdedAt;
                if (now) FindMover(out head, out partner, out from, out parent, floor, family: true);
                for (int at = CrowdedAt; at >= floor && head == null; at--) FindMover(out head, out partner, out from, out parent, at);
                if (head == null) { why = "the empty houses are next door to the crowded home"; return null; }
                to = EmptySquareHomeFor(from);
            }
            if (to == null)
            {
                long last = -1;
                foreach (var l in SquareHomes()) last = Math.Max(last, l.foundedMonth);
                if (!now && last >= 0 && S.month < last + EveryYears * SimConfig.MonthsPerYear) { why = "a house went up lately"; return null; }
                to = LayHouse(from);
                if (to == null) { why = "no room for a full-size house on the squares away from the old door"; return null; }
            }
            var m = new MoveOut { month = S.month, head = head.id, partner = partner?.id ?? -1, fromLot = from.id, toLot = to.id, parent = parent?.id ?? -1 };
            Keep(head.id, to.id);
            if (partner != null) Keep(partner.id, to.id); // if the head dies first, the partner keeps the house
            St.moves ??= new List<MoveOut>();
            St.moves.Add(m);
            core.MoveOutLine(m, St.moves.Count - 1, SquareOfHome(to) != SquareCentres.Plaza);
            return m;
        }

        void Keep(int headId, int lotId)
        {
            int i = St.homes.FindIndex(a => a.head == headId);
            if (i >= 0) St.homes[i].lot = lotId; else St.homes.Add(new HomeAssign { head = headId, lot = lotId });
        }

        /// <summary>[est] a move never lands closer than this to the old door (a house is 0.38 to 0.44 u wide): about a house and a half, so
        /// never the house next door.</summary>
        public const float NearDoor = 0.6f;

        /// <summary>Whether a door at (<paramref name="x"/>, <paramref name="z"/>) is too close to <paramref name="from"/> to move to: within
        /// <see cref="NearDoor"/> of its door.</summary>
        public bool NextDoor(Lot from, float x, float z)
            => from != null && Terrain.Dist(x, z, from.doorX, from.doorZ) < NearDoor;

        /// <summary>The empty square house (the first laid) a household from <paramref name="from"/> may move to: not next door
        /// (<see cref="NextDoor"/>). Null when none.</summary>
        public Lot EmptySquareHomeFor(Lot from)
        {
            var res = Residents();
            foreach (var l in SquareHomes()) if (l != from && !res.ContainsKey(l.id) && !NextDoor(from, l.doorX, l.doorZ)) return l;
            return null;
        }

        /// <summary>The square house nobody lives in (the first laid), or null.</summary>
        public Lot EmptySquareHome()
        {
            var res = Residents();
            foreach (var l in SquareHomes()) if (!res.ContainsKey(l.id)) return l;
            return null;
        }

        /// <summary>
        /// The household that moves: its head is a grown-up (<see cref="SimCore.AdultAge"/>) who heads a household of its own, the head or
        /// the partner at most <see cref="YoungMaxAge"/>, living in a home (a square house too: its children grow up) with at least <paramref name="crowdedAt"/>
        /// named people, at least two of them staying behind, and never one living alone (a couple, or a head with a child: decisions.md
        /// 2026-12-03 "not living alone"; 2026-12-03 fix: a single grown-up moved alone). A household whose parent (the head's or the partner's, heading a household of
        /// their own) lives there first (it is their parents' house; otherwise it is the family house siblings share after the parents),
        /// then a couple, then the younger; ties by a hash. <paramref name="family"/> (the cheat, to show the carry): any grown household of two or more,
        /// young or not, crowded home or not: a couple first, the most children (up to three), two left behind, young, then as above. <paramref name="parent"/> is that parent, or null. False when there is none.
        /// </summary>
        public bool FindMover(out Notable head, out Notable partner, out Lot from, out Notable parent, int crowdedAt = CrowdedAt, bool family = false)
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
                if (home == null || !res.TryGetValue(home.id, out int under) || (!family && under < crowdedAt)) continue;
                int mine = members.TryGetValue(n.id, out int mm) ? mm : 1;
                if (mine < 2 || (!family && under - mine < 2)) continue; // never one living alone; two stay behind (the cheat: preferred, below)
                var p = n.partnerId >= 0 ? S.notables.Find(q => q.id == n.partnerId && q.alive) : null;
                bool young = n.age <= YoungMaxAge || (p != null && p.age <= YoungMaxAge);
                if (!family && !young) continue;
                var elder = ParentUnder(n, home) ?? (p != null ? ParentUnder(p, home) : null);
                // their parents' house first, a couple first, then the younger; ties by a hash
                float sc = (elder != null ? 200f : 0f) + (p != null ? 100f : 0f) - Math.Min(n.age, p?.age ?? 99f) + 0.01f * Terrain.Hash3(Seed, n.id, 79);
                if (family) sc += (p != null ? 4000f : 0f) + 1000f * Math.Min(3, mine - (p != null ? 2 : 1)) + (under - mine >= 2 ? 600f : 0f) + (young ? 300f : 0f);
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

        /// <summary>Lay a new house on the church square (then the plaza) where a frontage spot fits it at full size: a normal home of the
        /// town (the Hut kind's size, by the house's hash; <see cref="ClusterPlacer.FrontageRow"/> scores it as a home lining the square,
        /// beside the houses already there). Never smaller: no spot, no house. The house, or null.</summary>
        Lot LayHouse(Lot from)
        {
            int k = SquareHomesLaid();
            if (k >= SquareHomeIdBase - SquareHomeLotIdBase) return null;
            var spec = Encyclopedia.Of(LotKind.SquareHome);
            int id = SquareHomeLotIdBase + k;
            float w = spec.wMin + (spec.wMax - spec.wMin) * Terrain.Hash3(Seed, id, 11), d = spec.dMin + (spec.dMax - spec.dMin) * Terrain.Hash3(Seed, id, 12);
            MarkProps();
            foreach (int sq in new[] { SquareCentres.Church, SquareCentres.Plaza })
            {
                if (HomesOn(sq) >= (sq == SquareCentres.Church ? MaxOnChurch : MaxOnPlaza)) continue;
                var site = new Lot { id = id, buildingId = SquareHomeIdBase + k, kind = LotKind.SquareHome, foundedMonth = S.month, w = w, d = d };
                if (cluster.FrontageRow(site, sq, c => ClaimHouse(site, c, from))) return site;
            }
            return null;
        }

        /// <summary>Claim one full-size house on the frontage spot <paramref name="c"/>: its door on open ground just outside its front, never
        /// next door to the old home. Whether it was laid.</summary>
        bool ClaimHouse(Lot site, Candidate c, Lot from)
        {
            if (c.door < 0 || Map.lot[c.door] != 0 || Map.pond[c.door]) return false;
            if (NextDoor(from, SiteMap.CXc(c.door), SiteMap.CZc(c.door))) return false; // never next door to the old home
            if (!Claim(site, c.x, c.z, c.yaw, c.w, c.d, c.door, false)) return false;
            site.yard = 0;
            ClearWoodRound(site);
            return true;
        }

        /// <summary>Life's stand-in for a square house's economy building (it has none): a home of the house's lot, so the planner's homes,
        /// doors and walks work for the people who live there. Never in <see cref="SimState.buildings"/>.</summary>
        public static Building SquareHomeBuilding(Lot l) => new Building
        {
            id = l.buildingId, type = BuildingType.Hut, slot = -1, foundedMonth = l.foundedMonth, lotId = l.id,
            x = l.x, z = l.z, yaw = l.yaw, w = l.w, d = l.d, doorX = l.doorX, doorZ = l.doorZ,
        };

        /// <summary>Is this one of the square houses' home ids (Life's places)?</summary>
        public static bool IsSquareHomeId(int buildingId) => buildingId >= SquareHomeIdBase && buildingId < SquareHomeIdBase + (1 << 20);
    }
}
