using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>A land feature for the view and the planner: the pond, the commons, and each of the Keeper's shapings
    /// (with the lot that answered it, if any).</summary>
    public struct Feature
    {
        public string kind;     // "pond", "commons", or a SimCore.NudgeKind
        public float x, z, r;
        public int nudgeId;     // 0 for the pond and the commons
        public int lotId;       // the answer's lot (0 = not answered yet)
        public string deposit;  // outcrops: "stone", "clay" or "ore"
    }

    /// <summary>
    /// Where things go (research 08 §3, Growth Lab → M2): the economy (SimCore) decides <i>what</i> gets built, this
    /// decides <i>where</i>, at the end of every month: each new building gets a lot (homes by the cluster village
    /// rules, everything else by round 1's), a connection path at once, and every third month the people's trips wear
    /// the paths. All results live in <see cref="SettleState"/> (the save). No dice: ties and jitter come from hashes,
    /// so placement can never shift the economy (SettleTests checks it). Runtime objects (the static land, the flow
    /// field buffers) are rebuilt from the save on load; a save from before placement is migrated from slots once.
    /// </summary>
    public sealed partial class Settlement
    {
        readonly SimCore core;
        public SiteMap Map { get; private set; }
        public PathNet Net { get; private set; }
        readonly Placer placer;
        readonly ClusterPlacer cluster;

        /// <summary>Timing (criterion 6): placement and wear, not the economy. Not saved.</summary>
        public long placeTicks, wearTicks, monthsStepped;

        readonly List<int> tmpNet = new List<int>(), tmpRoute = new List<int>(), tmpCells = new List<int>();
        readonly List<int> undoCells = new List<int>();
        readonly List<byte> undoFlags = new List<byte>();
        readonly bool[] tmpMark = new bool[SiteMap.N];
        readonly int[][] fields = { new int[SiteMap.N], new int[SiteMap.N], new int[SiteMap.N], new int[SiteMap.N] };
        readonly List<int>[] groups = { new List<int>(), new List<int>(), new List<int>(), new List<int>() };
        readonly List<Lot> homes = new List<Lot>();
        readonly List<int> doors = new List<int>();
        List<PathCurve> curves;
        long curvesMonth = -1;
        int curvesHash;

        SimState S => core.State;
        SettleState St => core.State.settle;
        public int Seed => S.seed;
        public Era Era => S.era;
        public int Population => S.population; // #1057
        public long EraStartMonth => S.eraStartMonth; // #1057
        public long Month => S.month;
        public List<Lot> Lots => St.lots;
        public List<Yard> Yards => St.yards;
        /// <summary>#861 step 2b: the commons (the town centre keeps off them).</summary>
        public List<Commons> CommonsList => St.commons;
        public List<Nudge> Nudges => S.nudges;
        public SettleState State => St;

        /// <summary>Is this family outbuilding a barn (Pieces.Barn variant 0), not a shed with a woodpile (variant 1)? 6 in 10 by the lot's
        /// hash, and the box's first outbuilding (the lowest lot id) always is, so every village and town has a barn (user call 2026-11-26).
        /// Stable: lot ids only grow and outbuildings are never retired, so the first stays first and a barn never turns into a shed.</summary>
        public bool IsBarn(Lot l) => l.kind == LotKind.Outbuilding && (Terrain.Hash3(Seed, l.id, 61) < 0.6f || l.id == FirstOutbuilding());

        /// <summary>The lot id of the box's first standing outbuilding (0 = none yet).</summary>
        public int FirstOutbuilding()
        {
            int first = 0;
            foreach (var l in St.lots)
                if (l.kind == LotKind.Outbuilding && !l.retired && (first == 0 || l.id < first)) first = l.id;
            return first;
        }

        public Settlement(SimCore core)
        {
            this.core = core;
            bool fresh = St.version == 0;
            if (fresh && St.terrain == 0) St.terrain = core.Config.ecology ? TerrainSpec.LivingLandPreset : core.Config.terrainPreset; // a next box's setting preset is seeded first (SeedNextBox); P8: the corner hollow
            Map = new SiteMap(St, fresh, core.State.eco != null && core.State.eco.on);
            if (Map.eco) SyncEco(); // the land's own water, woods and meadow instead of the static pond (Sim/Eco)
            Net = new PathNet(Map);
            placer = new Placer(this);
            cluster = new ClusterPlacer(this, placer);
            if (fresh) Found();
            else Migrate();
            RefreshSquares();
            AssignHomes();
        }

        // ---------------- settle migrations (#862) ----------------
        /// <summary>One step of a saved box's settlement up to <see cref="SettleState.Version"/>: a step only adds (lots are saved and never
        /// re-placed, decisions.md 2026-10-29). #861 appends its church square here as the step to 3.</summary>
        static readonly (int to, Action<Settlement> step)[] MigrationSteps =
        {
            (2, s => s.EnsurePlaza()), // #862 (B84.0): a town with a market hall and no plaza gets its plaza once
            (3, s => s.EnsureChurchSquare()), // #861 (B83.0): a box with a church gets its church square once, where the ground in front is free
            (4, s => s.MigrateLooks()), // #893 (#686): every home gets its house set (the lean from the seed) and its era's first look
            (5, s => s.EnsureTownWork()), // #878 (B91): a town gets its smokehouse and tannery once, where the land has room
            (6, s => s.MigrateChurchGround()), // #979: a box with no church yet keeps ground for it beside the green
        };

        /// <summary>Run each migration step the saved settlement is older than, once, in order (B84.0's "a settle migration").</summary>
        void Migrate()
        {
            foreach (var (to, step) in MigrationSteps)
            {
                if (St.version >= to) continue;
                step(this);
                St.version = to;
            }
            if (St.version < SettleState.Version) St.version = SettleState.Version;
        }

        /// <summary>#862: add one open lot of <paramref name="kind"/> (no economy building) where the round-1 placer finds room, unless one
        /// stands already. Reusable by any "add a missing open lot once" step (#861's church square). Null when there is no room: nothing
        /// else moves either way.</summary>
        public Lot AddOpenLot(LotKind kind)
        {
            if (Has(kind)) return null;
            var spec = Encyclopedia.Of(kind);
            // its own id space: an added open lot never takes a number from the lots that come after it, whose sizes and jitter hash from
            // their ids (taking nextLotId re-rolled every later lot and moved the town's church and festival ground, 2026-12-01)
            int id = OpenLotIdBase + (int)kind;
            var site = new Lot
            {
                id = id, kind = kind, foundedMonth = S.month,
                w = spec.wMin + (spec.wMax - spec.wMin) * Terrain.Hash3(Seed, id, 11),
                d = spec.dMin + (spec.dMax - spec.dMin) * Terrain.Hash3(Seed, id, 12),
            };
            MarkProps();
            if (!placer.Place(site, null)) return null;
            ClearWoodRound(site);
            return site;
        }

        /// <summary>#862: added open lots (<see cref="AddOpenLot"/>) are numbered from here plus their kind: one of each kind per box.</summary>
        public const int OpenLotIdBase = 1 << 20;

        /// <summary>#862 (B84.0): does this box want its market plaza now? A standing market hall and no plaza yet. The plaza's ground is
        /// laid out with the hall (village, pop 15), because by the time the box is a town the ground round the hall is all built on
        /// (seeds 7, 11 and 1: no free spot within 1.4 u of the hall's door at year 60); it is drawn and used as the plaza, stalls and
        /// all, once the box is a town (SimLayout, LifePlanner), which is when the spec has it appear.</summary>
        public bool WantsPlaza() => S.era >= Era.Village && Has(LotKind.Market) && !Has(LotKind.Plaza);

        /// <summary>#862 (B84.0): the market plaza, beside the market hall, when the hall gets its lot (also the migration of an older
        /// save, the era moment and once a year). Null if it stands already, isn't wanted, or no ground fits (the stalls then stay on
        /// the green's rim and the planner shops there).</summary>
        public Lot EnsurePlaza()
        {
            var p = WantsPlaza() ? AddOpenLot(LotKind.Plaza) : null;
            if (p != null && Placer.GrowingCentre) { RefreshSquares(); ReconnectCutOff(); } // #1057: it lies in front of the hall's door: walked at once
            return p;
        }

        // ---------------- #878 (B91): the town's smokehouse and tannery ----------------
        /// <summary>#878 (decisions.md 2026-12-09, owner: "one of each per town"): does this box want its <paramref name="kind"/>
        /// (<see cref="LotKind.Smokehouse"/> or <see cref="LotKind.Tannery"/>) now? A town without one standing.</summary>
        public bool WantsTownWork(LotKind kind) => S.era == Era.Town && (kind == LotKind.Smokehouse || kind == LotKind.Tannery) && !Has(kind);

        /// <summary>#878 (B91): lay out the town's smokehouse, then its tannery, each once (an added lot, <see cref="AddOpenLot"/>: its own id,
        /// one per box), where the land has room: at the town's first year's turn (Yearly), for an older town by the settle migration (only adds,
        /// never re-places), and once a year while one still found no ground. Returns how many it laid out now.</summary>
        public int EnsureTownWork()
        {
            int n = 0;
            foreach (var kind in new[] { LotKind.Smokehouse, LotKind.Tannery })
                if (WantsTownWork(kind) && AddOpenLot(kind) != null) n++;
            return n;
        }

        /// <summary>#878: the town's smokehouse lot (null: none stands, or not a town yet).</summary>
        public Lot Smokehouse() => Standing(LotKind.Smokehouse);
        /// <summary>#878: the town's tannery lot (null: none stands).</summary>
        public Lot Tannery() => Standing(LotKind.Tannery);

        /// <summary>#861 (B83.0): the church square's lot id (an added open lot: <see cref="OpenLotIdBase"/> + its kind). Its cells are
        /// walked on (PathNet.Passable) and never worn into a path.</summary>
        public const int ChurchSquareLotId = OpenLotIdBase + (int)LotKind.ChurchSquare;

        /// <summary>#861 (B83.0): the church square in front of the church's door, placed with the church (Placer keeps the church to
        /// spots where it fits) and, for an older box, once on load. Null if it stands already, there is no church, or the ground in
        /// front of the door is taken (the church day then falls back to the town square).</summary>
        /// <summary>#979: the church's forecourt, from its door to the green's rim (null: the box keeps the old rule).</summary>
        public Candidate ChurchForecourt => placer.Forecourt;
        /// <summary>#1057: the room kept for the market hall and its stalls' ground (null if none is kept).</summary>
        public Candidate MarketGround => placer.MarketGround;
        public Candidate MarketStallGround => placer.MarketStallGround;
        /// <summary>#979: the ground kept beside the green for the church (null: the old rule).</summary>
        public Candidate ChurchGround => placer.ChurchGround;
        /// <summary>#979: the church stands, or will, beside the green (no church square of its own).</summary>
        public bool ChurchByGreen => placer.ByGreen;

        /// <summary>#979 (settle version 6): a saved box with no church yet keeps ground for it beside the green, where the lots leave room;
        /// one with a church (or none possible) keeps the old rule.</summary>
        void MigrateChurchGround()
        {
            if (St.churchGround != SettleState.ChurchGroundUnchosen) return;
            if (Church() != null || ChurchSquare() != null) { St.churchGround = SettleState.ChurchGroundNone; return; }
            placer.ChooseChurchGround();
        }

        public Lot EnsureChurchSquare() => Church() == null ? null : placer.ByGreen ? AddChurchForecourt() : AddOpenLot(LotKind.ChurchSquare);

        /// <summary>#979: a church beside the green: its square is the forecourt between its door and the green's rim (kept free from the
        /// founding), so it joins the green as one open space; the church days, its benches and the paving use it as any church square.</summary>
        /// <summary>#979: the kept church ground not yet built on, as lot-shaped rectangles (the church's spot until it stands, the forecourt
        /// until the church square is laid), for the town centre's paving to keep clear of.</summary>
        internal IEnumerable<Lot> KeptChurchGround()
        {
            if (!placer.ByGreen) yield break;
            if (Church() == null && placer.ChurchGround is { } g) yield return new Lot { x = g.x, z = g.z, yaw = g.yaw, w = g.w, d = g.d };
            if (ChurchSquare() == null && placer.Forecourt is { } f) yield return new Lot { x = f.x, z = f.z, yaw = f.yaw, w = f.w, d = f.d };
        }

        /// <summary>#979: see <see cref="Placer.ChurchGroundCell"/>.</summary>
        internal bool ChurchGroundCell(int c) => placer.ChurchGroundCell(c);

        /// <summary>#979: the church on its kept ground may stand where a path ran (the ground was kept, but ways wear across it): any lot
        /// it cut off from the green gets its way again.</summary>
        void ReconnectCutOff()
        {
            var reach = SettleChecks.ReachFromGreen(Map);
            foreach (var l in Lots)
            {
                if (l.open || l.retired || l.kind == LotKind.Outbuilding || l.door < 0 || reach[l.door]) continue;
                Net.Network(tmpNet, tmpMark, laidOnly: true);
                if (Net.Connect(l.door, tmpNet, tmpRoute, S.month)) reach = SettleChecks.ReachFromGreen(Map);
            }
        }

        bool ClearOfLots(float x, float z, float yaw, float w, float d, float gap)
        {
            foreach (var o in Lots)
                if (!o.open && !o.retired && o.kind != LotKind.Church && SiteMap.RectGap(o.x, o.z, o.yaw, o.w, o.d, x, z, yaw, w, d) < gap) return false;
            SiteMap.RectCells(x, z, yaw, w, d, 0f, tmpCells);
            foreach (int c in tmpCells) if (Map.Water(c) || Map.pond[c] || Map.lot[c] != 0) return false;
            return true;
        }

        bool OnYardOrCommons(float x, float z, float yaw, float w, float d)
        {
            SiteMap.RectCells(x, z, yaw, w, d, 0f, tmpCells);
            foreach (int c in tmpCells) if (Map.YardAt(c) || Map.CommonsAt(c)) return true;
            return false;
        }

        bool OnCentreCells(float x, float z, float yaw, float w, float d)
        {
            SiteMap.RectCells(x, z, yaw, w, d, 0f, tmpCells);
            foreach (int c in tmpCells) if (Map.centreCell[c]) return true;
            return OnTheCentre(x, z, yaw, w, d);
        }

        Lot AddChurchForecourt()
        {
            if (Has(LotKind.ChurchSquare)) return null;
            var f = placer.Forecourt;
            if (f == null) return null;
            var site = new Lot { id = ChurchSquareLotId, kind = LotKind.ChurchSquare, foundedMonth = S.month, w = f.w, d = f.d };
            MarkProps();
            float r = f.yaw * (MathF.PI / 180f), fx = -MathF.Sin(r), fz = -MathF.Cos(r);
            // in a town whose centre is already paved round the green, it stops short of the centre (no lot is laid on it, #861 step 2b);
            // it lies within SquareCentre.Near, so the next refresh joins it to the centre
            float x = f.x, z = f.z, d = f.d;
            bool joins = Placer.GrowingCentre; // #1057: the forecourt is part of the grown centre: it lies on it whole
            while (!joins && d > 0.2f && OnCentreCells(x, z, f.yaw, f.w, d)) { d -= 0.04f; x -= fx * 0.02f; z -= fz * 0.02f; }
            if (!joins && OnCentreCells(x, z, f.yaw, f.w, d)) { Placer.DebugChurch?.Invoke("forecourt: on the centre"); return null; }
            site.d = d;
            int door = SiteMap.CellAt(x + fx * d * 0.5f, z + fz * d * 0.5f); // its green end, by the green
            // the kept strip is narrow (the plaza and the homes need the rim too); the square widens to the full church square where the
            // ground either side is free, so the feast table and the ring fit (B83.c/d: at least 0.8 of ChurchSquareW)
            for (float wd = Encyclopedia.ChurchSquareW; wd >= f.w - 1e-3f; wd -= 0.05f)
            {
                if (wd > f.w + 1e-3f && !ClearOfLots(x, z, f.yaw, wd, d, Placer.Gap)) continue;
                if (wd > f.w + 1e-3f && !joins && OnCentreCells(x, z, f.yaw, wd, d)) continue;
                if (wd > f.w + 1e-3f && OnYardOrCommons(x, z, f.yaw, wd, d)) continue; // #1013: the widened square leaves a family's yard and the commons open, as SquareLand does
                site.w = wd;
                if (Claim(site, x, z, f.yaw, wd, d, door, false, needsPath: false)) { ClearWoodRound(site); return site; }
            }
            Placer.DebugChurch?.Invoke($"forecourt: claim refused ({x:0.00},{z:0.00} {f.w:0.00}x{d:0.00})");
            return null;
        }

        /// <summary>#861 step 1: the plaza's lot id (an added open lot, as the church square's).</summary>
        public const int PlazaLotId = OpenLotIdBase + (int)LotKind.Plaza;

        /// <summary>#861 step 1: a paved square's own lot (the church square or the plaza): walked across, never worn.</summary>
        public static bool IsSquareLot(int lotId) => lotId == ChurchSquareLotId || lotId == PlazaLotId;

        readonly List<int> grownTmp = new List<int>();

        /// <summary>Sign-off 2026-12-03 (owner: capped at what fits the plaza): the stalls <paramref name="plaza"/> holds now
        /// (<see cref="TownStalls.PlazaStalls(int, float, float)"/>: the population's wish, as many as fit a person's width apart, at least 1).</summary>
        public int PlazaStallCount(Lot plaza) => plaza == null ? 0 : TownStalls.PlazaStalls(S.population, plaza.w, plaza.d);

        /// <summary>#861 step 1: a world point under one of the town plaza's stall counters (<see cref="TownStalls.OnAStall"/>, as many as the
        /// population sets up): the plaza is walked across, its stalls are not.</summary>
        public bool OnAStall(Lot plaza, float x, float z)
        {
            float r = plaza.yaw * (MathF.PI / 180f), cs = MathF.Cos(r), sn = MathF.Sin(r), dx = x - plaza.x, dz = z - plaza.z;
            // the plaza's own frame (SimLayout.PlazaStallSpots turns local (x, z) by the yaw: x → (cos, −sin), z → (sin, cos))
            return TownStalls.OnAStall(PlazaStallSpots(plaza, PlazaStallCount(plaza)), dx * cs - dz * sn, dx * sn + dz * cs, -TownStalls.WalkInset);
        }

        readonly Dictionary<int, List<(float x, float z, bool side)>> stallSpots = new Dictionary<int, List<(float x, float z, bool side)>>();
        long stallKey = long.MinValue;

        /// <summary>Tester 2026-12-07 (owner "ok"): where <paramref name="plaza"/>'s <paramref name="n"/> stalls stand in its own frame, nudged
        /// in off the neighbouring buildings (<see cref="TownStalls.NudgedSpots"/>), with each one's side-ness. The sim's walk grid, the box,
        /// the people and the stallholders all read these. Recomputed when the plaza, the count or the lots change; nothing saved.</summary>
        public List<(float x, float z, bool side)> PlazaStallSpots(Lot plaza, int n)
        {
            long key;
            unchecked
            {
                key = plaza.id * 397L;
                key = key * 31 + BitConverter.SingleToInt32Bits(plaza.x); key = key * 31 + BitConverter.SingleToInt32Bits(plaza.z);
                key = key * 31 + BitConverter.SingleToInt32Bits(plaza.yaw); key = key * 31 + BitConverter.SingleToInt32Bits(plaza.w) + BitConverter.SingleToInt32Bits(plaza.d) * 7;
                key = key * 31 + Lots.Count;
                foreach (var l in Lots) if (l.retired) key = key * 31 + l.id;
            }
            if (key != stallKey) { stallSpots.Clear(); stallKey = key; }
            if (stallSpots.TryGetValue(n, out var have)) return have;
            var bodies = new List<(float x, float z, float yaw, float w, float d)>();
            foreach (var l in Lots)
            {
                if (l.retired || l.open || l == plaza || l.kind == LotKind.Plaza || l.kind == LotKind.ChurchSquare) continue;
                if (SiteMap.RectGap(plaza, l) < TownStalls.HouseClear + 0.02f) bodies.Add((l.x, l.z, l.yaw, l.w, l.d));
            }
            var spots = TownStalls.NudgedSpots(plaza.w, plaza.d, n, plaza.x, plaza.z, plaza.yaw, bodies);
            stallSpots[n] = spots;
            return spots;
        }

        /// <summary>Tester 2026-12-07 (owner "ok"): the levelled ground under <paramref name="plaza"/>'s <paramref name="n"/> stalls
        /// (<see cref="TownStalls.Pads"/>) at the land's own height under each stall's middle. The view's land draws them (Land.Height).</summary>
        public GroundPad[] PlazaStallPads(Lot plaza, int n)
        {
            var spec = Map.spec;
            return TownStalls.Pads(PlazaStallSpots(plaza, n), plaza.x, plaza.z, plaza.yaw, (x, z) => Terrain.Height(spec, x, z));
        }

        /// <summary>#861 step 1 (decisions.md 2026-12-02: the squares join the road network): mark the paved squares' cells on the map
        /// (<see cref="SiteMap.square"/>): the church square; in a town the plaza (drawn only then: no road leads to bare grass) and the grown
        /// town square's ring beyond the green (<see cref="TownSquare.GrownCells"/>, without the statue's ring: its cells are inside the square).
        /// Every wear pass and on load; nothing saved.</summary>
        /// <summary>#1057: a cheap check of what the squares read (no cell scan): the era, the green's head count and cobbles' step, the lots,
        /// yards and commons, the kept rooms.</summary>
        int SquaresInputs()
        {
            unchecked
            {
                int k = (int)S.era * 31 + GreenPop;
                k = k * 31 + (S.era >= Era.Town ? (int)((S.month - S.eraStartMonth) / 12f / GrowingGreen.YearsPerCell) : 0);
                k = k * 31 + Lots.Count; k = k * 31 + Yards.Count; k = k * 31 + St.commons.Count;
                foreach (var l in Lots) if (l.retired) k = k * 31 + l.id;
                k = k * 31 + St.churchGround; k = k * 31 + (St.mgKept ? 1 : 0);
                k = k * 31 + Room(St.cgX, St.cgZ, St.cgYaw, St.cgW, St.cgD); k = k * 31 + Room(St.mgX, St.mgZ, St.mgYaw, St.mgW, St.mgD);
                return k;
            }
        }
        int squaresInputs = int.MinValue;

        public void RefreshSquares()
        {
            squareRefreshes++;
            var sq = Map.square;
            Array.Clear(sq, 0, sq.Length);
            Array.Clear(Map.stalls, 0, SiteMap.N);
            bool town = S.era == Era.Town;
            bool plazaWalked = town || Placer.GrowingCentre; // #1057: the stall square lies in front of the hall's door from the day it is laid
            var plaza = plazaWalked ? Plaza() : null;
            for (int c = 0; c < SiteMap.N; c++)
            {
                int id = Map.lot[c];
                if (id == ChurchSquareLotId || (plazaWalked && id == PlazaLotId)) sq[c] = true;
                if (town && plaza != null && id == PlazaLotId) Map.stalls[c] = OnAStall(plaza, SiteMap.CXc(c), SiteMap.CZc(c));
            }
            if (town)
            {
                TownSquare.GrownCells(this, S.population, null, grownTmp);
                foreach (int c in grownTmp) sq[c] = true;
            }
            RefreshCentres(town);
        }

        /// <summary>#861 step 2b (decisions.md 2026-12-02: the free ground between nearby squares paved into one town centre): the town's
        /// centres (<see cref="SquareCentres"/>), derived from the lots (never saved); empty before the town.</summary>
        public List<SquareCentre> Centres { get; } = new List<SquareCentre>();
        int centreKey = int.MinValue;

        /// <summary>#861 step 2b: recompute the centres when what they hang on changed (the era, the square's size, the plaza's stalls, any lot,
        /// yard, commons, ring or water cell), and mark their cells (<see cref="SiteMap.centreCell"/>).</summary>
        /// <summary>#1057: the grown centre (<see cref="GrowingGreen"/>), worked out again only when what it reads changed (the era, the
        /// people, the kept rooms, any lot, yard, commons or water cell, the cobbles' next step). Derived; nothing saved.</summary>
        public GrowingGreen.Shape GrownCentre()
        {
            int key;
            float townYears = S.era >= Era.Town ? (S.month - S.eraStartMonth) / 12f : 0f;
            unchecked
            {
                key = (int)S.era * 31 + GreenPop;
                key = key * 31 + (int)(townYears / GrowingGreen.YearsPerCell);
                key = key * 31 + St.churchGround; key = key * 31 + (St.mgKept ? 1 : 0); key = key * 31 + Lots.Count;
                // where the kept rooms lie, not only whether they are kept: the placer tries rooms in turn (a stale shape from a tried room
                // made a reloaded box plan other walks than the live one)
                key = key * 31 + Room(St.cgX, St.cgZ, St.cgYaw, St.cgW, St.cgD); key = key * 31 + Room(St.mgX, St.mgZ, St.mgYaw, St.mgW, St.mgD);
                foreach (var l in Lots) if (l.retired) key = key * 31 + l.id;
                var flags = St.flags;
                for (int c = 0; c < SiteMap.N; c++) key = key * 31 + Map.lot[c] * 7 + (flags[c] & CentreFlags) * 3 + (Map.pond[c] ? 1 : 0);
            }
            if (grownShape != null && key == grownKey) return grownShape;
            grownKey = key;
            grownShape = GrowingGreen.Compute(this, S.era, GreenPop, townYears);
            return grownShape;
        }
        GrowingGreen.Shape grownShape;
        int grownKey;
        /// <summary>#1057: the head count the green is drawn for (<see cref="SettleState.greenPop"/>, set at the season's turn).</summary>
        public int GreenPop => St.greenPop >= 0 ? St.greenPop : S.population;
        static int Room(float x, float z, float yaw, float w, float d)
        {
            unchecked { return ((BitConverter.SingleToInt32Bits(x) * 31 + BitConverter.SingleToInt32Bits(z)) * 31 + BitConverter.SingleToInt32Bits(yaw)) * 31 + BitConverter.SingleToInt32Bits(w) * 7 + BitConverter.SingleToInt32Bits(d); }
        }

        void RefreshCentres(bool town)
        {
            int key;
            unchecked
            {
                key = town ? 17 : 3;
                if (town)
                {
                    key = key * 31 + (Placer.GrowingCentre ? GrownCentre().hash * 2 + (St.mgKept ? 1 : 0) : TownSquare.Grown(S.population) ? 1 : 0); // #1057: the grown green (its cells: it moves every few heads)
                    key = key * 31 + PlazaStallCount(Plaza());
                    key = key * 31 + Lots.Count; key = key * 31 + St.churchGround; // #979: the kept church ground shapes the paving
                    key = key * 31 + Room(St.cgX, St.cgZ, St.cgYaw, St.cgW, St.cgD); key = key * 31 + Room(St.mgX, St.mgZ, St.mgYaw, St.mgW, St.mgD); // #1057: and where it lies
                    foreach (var l in Lots) if (l.retired) key = key * 31 + l.id;
                    var flags = St.flags;
                    for (int c = 0; c < SiteMap.N; c++) key = key * 31 + Map.lot[c] * 7 + (flags[c] & CentreFlags) * 3 + (Map.pond[c] ? 1 : 0); // only what the centre reads (paths wearing in don't move it)
                }
            }
            if (key == centreKey) return;
            centreKey = key;
            SquareCentres.Compute(this, S.era, S.population, Centres);
            Array.Clear(Map.centreCell, 0, SiteMap.N);
            foreach (var ce in Centres) foreach (int c in ce.cells) Map.centreCell[c] = true;
        }

        /// <summary>#861 step 2b: would a lot here (a lot-style rectangle) come within <paramref name="gap"/> of the town centre's paving? No lot
        /// is ever laid on it, so the centre stays open as the town grows.</summary>
        public bool OnTheCentre(float x, float z, float yaw, float w, float d, float gap = CentreGap)
        {
            foreach (var ce in Centres) if (ce.Touches(x, z, yaw, w, d, gap)) return true;
            return false;
        }

        /// <summary>#919: would a lot here come within <paramref name="gap"/> of the first well's spot (<see cref="FirstWellDX"/>,
        /// <see cref="FirstWellDZ"/> off the green's centre, a well lot's size)? The first well stands there without claiming cells, and it often
        /// comes after the first homes: a home laid on its spot had the well (its roof reaches 0.15 u) standing in the house. The spot is kept from
        /// the start, whether the well is there yet or not.</summary>
        /// <summary>#979: would a lot (not the church) here take the church's kept ground beside the green?</summary>
        public bool OnChurchGround(float x, float z, float yaw, float w, float d) => placer.TakesChurchGround(LotKind.Hut, x, z, yaw, w, d);

        public bool OnFirstWellSpot(float x, float z, float yaw, float w, float d, float gap)
        {
            float s = Encyclopedia.Of(LotKind.Well).wMax;
            return SiteMap.RectGap(Map.greenX + FirstWellDX, Map.greenZ + FirstWellDZ, 0f, s, s, x, z, yaw, w, d) < gap;
        }

        /// <summary>#861 step 2 (SquareFrontage): would a lot here keep clear of every road's mouth into a square? Always true before a square
        /// stands or with the frontage off. The mouths are worked out again after each wear pass or new lot.</summary>
        public bool ClearOfSquareMouths(float x, float z, float yaw, float w, float d)
        {
            if (!SquareFrontage.Active(this)) return true;
            long key = (squareRefreshes * 1_000_003L + Lots.Count) * 8 + (int)S.era;
            if (key != mouthKey) { SquareFrontage.Mouths(this, mouthCells); mouthKey = key; }
            return SquareFrontage.ClearOfMouths(mouthCells, x, z, yaw, w, d);
        }
        long squareRefreshes, mouthKey = -1;
        readonly List<int> mouthCells = new List<int>();

        /// <summary>#861 step 2b: a new lot keeps this clear of the town centre's paving.</summary>
        public const float CentreGap = 0.02f;
        const byte CentreFlags = SiteMap.FCanal | SiteMap.FCommons | SiteMap.FYard | SiteMap.FRock;

        /// <summary>#861: the church's lot standing now, or null.</summary>
        public Lot Church()
        {
            foreach (var l in Lots) if (l.kind == LotKind.Church && !l.retired) return l;
            return null;
        }

        /// <summary>#861: the church square standing now, or null.</summary>
        public Lot ChurchSquare()
        {
            foreach (var l in Lots) if (l.kind == LotKind.ChurchSquare && !l.retired) return l;
            return null;
        }

        /// <summary>#431: the duck pen's lot standing now, or null. Its gate is the lot's door (<see cref="Lot.doorX"/>, <see cref="Lot.doorZ"/>, toward
        /// the water when the shore allows), the stake ring is <see cref="PenRingRadius"/> round its middle (#446 builds the wolves' night on it).</summary>
        public Lot DuckPen() => Standing(LotKind.DuckPen);
        /// <summary>#431: the fish pond's lot standing now, or null (its front, the closed cut, faces the water when the shore allows).</summary>
        public Lot FishPondLot() => Standing(LotKind.FishPond);
        /// <summary>#431 (B18.a): the stake ring's radius round the pen's middle.</summary>
        public const float PenRingRadius = Encyclopedia.PenRing * 0.5f;
        /// <summary>#431: the pen's gate, just inside the ring on the lot's front side (where the kid herds the ducks through).</summary>
        public static void PenGate(Lot pen, out float x, out float z)
        {
            pen.Front(out float fx, out float fz);
            x = pen.x + fx * PenRingRadius; z = pen.z + fz * PenRingRadius;
        }

        /// <summary>#432 (B19): the weir standing now, or null. Its front (<see cref="Lot.Front"/>) points down the canal, away from the pond; its
        /// door (<see cref="Lot.doorX"/>, <see cref="Lot.doorZ"/>) is the dry bank beside it where the catch is tipped out.</summary>
        public Lot Weir() => Standing(LotKind.Weir);

        /// <summary>#432 [est]: the bank's spot, this far across from the weir's middle (past the fence's end, on dry ground).</summary>
        public const float WeirBank = 0.15f;

        /// <summary>#432 (B19): where the canal leaves the pond: a canal cell (not the pond, no lot, no path or bridge on it or beside it) with
        /// the pond's water on one side and the canal going on the other, and dry ground on at least one bank. The first such cell (lowest
        /// index, so the same in every run). False when no canal flows out of the pond. <paramref name="dx"/>, <paramref name="dz"/>: down the
        /// canal (unit); <paramref name="sx"/>, <paramref name="sz"/>: toward the dry bank (unit).</summary>
        public bool CanalMouth(out int cell, out float dx, out float dz, out float sx, out float sz)
        {
            cell = -1; dx = dz = sx = sz = 0f;
            int best = -1, bestScore = -1;
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (!Map.Canal(c) || Map.pond[c] || Map.lot[c] != 0) continue;
                int i = SiteMap.I(c), j = SiteMap.J(c);
                if (i < 1 || j < 1 || i >= SiteMap.NX - 1 || j >= SiteMap.NZ - 1) continue;
                bool crossed = false;
                for (int dj = -1; dj <= 1 && !crossed; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int nc = SiteMap.Index(i + di, j + dj);
                        if (Map.Laid(nc) || Map.tier[nc] >= PathNet.PathTier) { crossed = true; break; }
                    }
                if (crossed) continue;
                for (int k = 0; k < 4; k++)
                {
                    int di = k == 0 ? 1 : k == 1 ? -1 : 0, dj = k == 2 ? 1 : k == 3 ? -1 : 0;
                    if (!Map.pond[SiteMap.Index(i + di, j + dj)]) continue; // the pond on this side: the canal runs the other way
                    int on = SiteMap.Index(i - di, j - dj);
                    bool goesOn = Map.Canal(on) && !Map.pond[on];
                    int side = BankSide(i, j, -di, -dj);
                    if (side == 0) continue;
                    int score = goesOn ? 2 : 1;
                    if (score <= bestScore) continue;
                    bestScore = score; best = c;
                    dx = -di; dz = -dj;
                    sx = side * dj; sz = side * -di; // BankSide's side: (-fj, fi) of the flow (fi, fj) = (-di, -dj), times the side
                }
            }
            if (best < 0) return false;
            cell = best;
            return true;
        }

        /// <summary>#432: which bank of a canal cell flowing (fi, fj) has dry, free ground to stand on: +1 its right, -1 its left, 0 neither.</summary>
        int BankSide(int i, int j, int fi, int fj)
        {
            foreach (int side in new[] { 1, -1 })
            {
                int bi = i + side * -fj, bj = j + side * fi;
                int bi2 = i + side * -fj * 2, bj2 = j + side * fi * 2;
                if (bi2 < 0 || bj2 < 0 || bi2 >= SiteMap.NX || bj2 >= SiteMap.NZ) continue;
                int b1 = SiteMap.Index(bi, bj), b2 = SiteMap.Index(bi2, bj2);
                if (Map.Water(b1) || Map.Water(b2) || Map.lot[b2] != 0) continue;
                return side;
            }
            return 0;
        }

        /// <summary>#432 (B19): lay the weir on the canal's mouth (<see cref="CanalMouth"/>), unless one stands. An open lot: it claims no cells,
        /// so nothing else moves, the canal keeps its water and no path is cut. Null when no canal flows out of the pond.</summary>
        public Lot AddWeirLot()
        {
            var had = Weir();
            if (had != null) return null;
            if (!CanalMouth(out int c, out float dx, out float dz, out float sx, out float sz)) return null;
            float x = SiteMap.CXc(c) - dx * 0.03f, z = SiteMap.CZc(c) - dz * 0.03f; // a little up the cell, right where the water leaves the pond
            var site = new Lot
            {
                id = OpenLotIdBase + (int)LotKind.Weir, kind = LotKind.Weir, foundedMonth = S.month, open = true,
                x = x, z = z, yaw = MathF.Atan2(-dx, -dz) * (180f / MathF.PI), w = Encyclopedia.WeirW, d = Encyclopedia.WeirD,
                doorX = x + sx * WeirBank, doorZ = z + sz * WeirBank,
            };
            site.door = SiteMap.CellAt(site.doorX, site.doorZ);
            Lots.Add(site);
            return site;
        }

        /// <summary>Debug and tests (#432): dig a channel from the pond to (x, z) as the Keeper's channel does. False when none can be dug.</summary>
        public bool DebugDigCanal(float x, float z) => DigCanal(x, z);

        /// <summary>Debug (#432 "Build the weir now"): dig a channel from the pond to (x, z), and keep it only if the weir can stand on its mouth
        /// (<see cref="CanalMouth"/>: not crossed by a path, a bank to stand on). Otherwise the dig is undone and nothing changes: false.</summary>
        public bool DebugDigCanalWithMouth(float x, float z)
        {
            var before = (byte[])Map.flags.Clone();
            if (DigCanal(x, z) && CanalMouth(out _, out _, out _, out _, out _)) return true;
            Array.Copy(before, Map.flags, before.Length);
            Map.RecomputeWaterDist();
            return false;
        }

        Lot Standing(LotKind k)
        {
            foreach (var l in Lots) if (l.kind == k && !l.retired) return l;
            return null;
        }

        /// <summary>#862: the market plaza standing now, or null.</summary>
        public Lot Plaza()
        {
            foreach (var l in Lots) if (l.kind == LotKind.Plaza && !l.retired) return l;
            return null;
        }

        /// <summary>A new box, or a save from before placement (slots only): reserve the commons, find a spot for every
        /// shaping from its old slot, then place every building in the order it was built.</summary>
        void Found()
        {
            ClusterPlacer.ReserveCommons(Map, St, Seed);
            St.version = SettleState.Version;
            FoundLean(); // #893: the founders' lean is fixed when the box is founded
            foreach (var n in S.nudges)
            {
                if (n.x == 0f && n.z == 0f) SlotPosition(n.slot, out n.x, out n.z);
                ApplyShaping(n);
            }
            ProcessNewBuildings(migrating: S.buildings.Count > 2);
            placer.ChooseChurchGround(); // #979: the church's ground beside the green is kept from the founding (round the camp's first lots)
            if (S.era >= Era.Village) Outbuildings();
            WearPass();
        }

        // ---------------- the month ----------------
        /// <summary>Called by SimCore at the end of every month, after the economy (and only when settling is on).</summary>
        public void Step()
        {
            long t0 = Stopwatch.GetTimestamp();
            AssignHomes();
            ProcessNewBuildings(false);
            AssignHomes();
            if (S.month % SimConfig.MonthsPerYear == 0) Yearly();
            if (Waiting() > 0) { St.noLotMonths++; if (St.noLotSince < 0) St.noLotSince = S.month; }
            else St.noLotSince = -1;
            long t1 = Stopwatch.GetTimestamp();
            placeTicks += t1 - t0;
            if (S.month % 3 == 0) { St.greenPop = S.population; WearPass(); }
            else if (Placer.GrowingCentre && SquaresInputs() != squaresInputs) RefreshSquares(); // #1057: a box loaded mid-season draws its squares at once: the live one keeps them as current
            squaresInputs = SquaresInputs();
            wearTicks += Stopwatch.GetTimestamp() - t1;
            monthsStepped++;
            LookStep(); // #893: a waiting house takes its look when unwatched too long; the next house in line, at most one a year
            ClearBushes();
        }

        /// <summary>#385 (#334: a grown bush clipped a tent): no bush stands on a lot, a path or the camp's green. The people clear
        /// the ground they build on and trample what grows on their paths; it goes back to grass. No dice. Verify run 2026-11-07: a
        /// bush's crown is wider than its cell, and two in the cells beside a house's lot reached under its walls, so the cells
        /// round a lot are cleared too.</summary>
        public int ClearBushes()
        {
            var eco = S.eco;
            if (eco == null || !eco.on || eco.cover == null) return 0;
            int n = 0;
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (eco.cover[c] != (byte)Eco.EcoCover.Bush) continue;
                if (Map.lot[c] == 0 && Map.tier[c] < PathNet.Trail && !Map.Green(c) && !NextToALot(c)) continue;
                eco.cover[c] = (byte)Eco.EcoCover.Grass;
                Map.Set(c, SiteMap.FMeadow, true);
                n++;
            }
            eco.cBush = Math.Max(0, eco.cBush - n);
            return n;
        }

        /// <summary>A lot takes one of the eight cells round <paramref name="c"/>.</summary>
        bool NextToALot(int c)
        {
            int x = c % SiteMap.NX, z = c / SiteMap.NX;
            for (int dz = -1; dz <= 1; dz++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = x + dx, nz = z + dz;
                    if ((dx != 0 || dz != 0) && nx >= 0 && nz >= 0 && nx < SiteMap.NX && nz < SiteMap.NZ && Map.lot[nz * SiteMap.NX + nx] != 0) return true;
                }
            return false;
        }

        /// <summary>The ecology (Sim/Eco) writes into the land after each of its steps: the pond is the ecology's water, the
        /// woods are its young and grown trees, the meadow its grass; no lot may take a cell below the flood line. The ecology
        /// owns these flags on the cells it covers (a lumber mill's cut or a grove's paint on other cells stays). No dice.</summary>
        public void SyncEco()
        {
            var eco = S.eco;
            if (eco == null || !eco.on || eco.cover == null) return;
            var land = Eco.EcoLand.For(St.terrain);
            Map.noBuild = land.noBuild;
            Map.thicket ??= new float[SiteMap.N];
            bool anyThicket = core.BushThicketCount > 0;
            for (int c = 0; c < SiteMap.N; c++) Map.thicket[c] = anyThicket ? core.BushThicketZone(c) : 0f; // #385: build round the thickets
            // #418, #728: every placed thicket's whole area is reserved, like water: nothing is ever planned on any of them
            if (anyThicket)
            {
                Map.reserved ??= new bool[SiteMap.N];
                for (int c = 0; c < SiteMap.N; c++) Map.reserved[c] = Map.thicket[c] > 0f;
            }
            else Map.reserved = null;
            bool wet = false;
            for (int c = 0; c < SiteMap.N; c++)
            {
                var cv = (Eco.EcoCover)eco.cover[c];
                bool water = cv == Eco.EcoCover.Water;
                if (Map.pond[c] != water) { Map.pond[c] = water; wet = true; }
                if (Map.lot[c] != 0) continue;
                switch (cv)
                {
                    case Eco.EcoCover.Young: case Eco.EcoCover.Tree:
                        if (!Map.Rock(c)) Map.Set(c, SiteMap.FForest, true);
                        Map.Set(c, SiteMap.FMeadow, false);
                        break;
                    case Eco.EcoCover.Grass: case Eco.EcoCover.Tall:
                        Map.Set(c, SiteMap.FMeadow, true);
                        break;
                    case Eco.EcoCover.Bush:
                        Map.Set(c, SiteMap.FMeadow, false);
                        break;
                    case Eco.EcoCover.Water:
                        Map.Set(c, SiteMap.FForest, false);
                        Map.Set(c, SiteMap.FMeadow, false);
                        break;
                }
            }
            if (wet) Map.RecomputeWaterDist();
        }

        /// <summary>Offer a lot to buildings added since the last month (debug builds) without stepping time.</summary>
        public void PlacePending() { ProcessNewBuildings(false); ClearBushes(); }

        /// <summary>The era moment: lots never move; the camp's hearth gives way to the green, families get barns.</summary>
        public void OnEraChange()
        {
            if (S.era >= Era.Village)
                foreach (var l in Lots) if (l.kind == LotKind.Camp) l.retired = true;
            EnsurePlaza(); // #862 (B84.0): the town's market moves its stalls to a plaza of their own
            // #878 (B91): the smokehouse and the tannery are laid out at the town's first year's turn (Yearly), after the town's first
            // buildings found their lots (laid out today they pushed the first workshop and bakery off, and those later took a church's
            // ground: preset 101 seed 5); the camp's racks keep working until then
            Outbuildings();
        }

        void Yearly()
        {
            ClearKeptOffWood(); // #865
            EnsurePlaza(); // #862: no ground fitted the plaza: the land changes, try again once a year
            EnsureTownWork(); // #878: the same for the smokehouse and the tannery
            // Builds that found no lot try again once a year (the land changes: rings released, woods cut back).
            if (Waiting() > 0)
                foreach (var b in S.buildings)
                    if (b.lotId == 0 && Processed(b)) TryPlace(b, null);
            if (S.era >= Era.Village) Outbuildings();
            TownhouseYear(); // #861 step 2b: a young household may move out of a crowded family home to a house on a square
            // Lumber mills cut back the nearest woods a little every year.
            foreach (var s in Lots)
            {
                if (s.retired || (s.kind != LotKind.Lumbermill && s.kind != LotKind.TimberYard)) continue;
                for (int k = 0; k < 2; k++)
                {
                    int best = -1; float bd = 1.6f;
                    for (int c = 0; c < SiteMap.N; c++)
                    {
                        if (!Map.Forest(c)) continue;
                        float d = Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), s.x, s.z);
                        if (d < bd) { bd = d; best = c; }
                    }
                    if (best >= 0) Map.Set(best, SiteMap.FForest, false);
                }
            }
        }

        bool Processed(Building b)
        {
            int i = S.buildings.IndexOf(b);
            return i >= 0 && i < St.processed;
        }

        /// <summary>Buildings still waiting for a lot.</summary>
        public int Waiting()
        {
            int n = 0;
            for (int i = 0; i < St.processed && i < S.buildings.Count; i++) if (S.buildings[i].lotId == 0) n++;
            return n;
        }

        /// <summary>Game months the current wait for a lot has lasted (0 = nothing waits). The town's peak asks for 36.</summary>
        public long MonthsWithoutLot => St.noLotSince < 0 ? 0 : S.month - St.noLotSince;

        // ---------------- placement ----------------
        /// <summary>B3 tester fixes (a village laid its fields and houses over the camp's choice things): the cells under every placed thing
        /// (its footprint plus <see cref="ConsequenceFootprint.Margin"/>) are reserved before lots are laid, so lots, fields, yards and paths
        /// keep clear of them. Things on a tree hang overhead and reserve nothing.</summary>
        public void MarkProps()
        {
            var props = S.consequenceProps;
            if (props == null || props.Count == 0) { Map.propBlock = null; return; }
            Map.propBlock ??= new bool[SiteMap.N];
            Array.Clear(Map.propBlock, 0, Map.propBlock.Length);
            foreach (var p in props)
            {
                if (!p.placed || p.anchor == PropAnchor.Tree && p.treeCell >= 0) continue;
                ConsequenceFootprint.Cells(p.kind, p.x, p.z, ConsequenceFootprint.Margin, propCells);
                foreach (int c in propCells) Map.propBlock[c] = true;
            }
        }
        readonly List<int> propCells = new();

        void ProcessNewBuildings(bool migrating)
        {
            MarkProps();
            var bs = S.buildings;
            for (; St.processed < bs.Count; St.processed++)
            {
                var b = bs[St.processed];
                Nudge answer = null;
                foreach (var n in S.nudges) if (n.buildingId == b.id && b.id != 0) { answer = n; break; }
                if (!TryPlace(b, answer))
                {
                    St.noLotBuilds++;
                    if (St.noLotSince < 0) St.noLotSince = S.month;
                }
                // Migrating an old save: paths grow as they would have between builds.
                if (migrating && St.processed % 2 == 1) WearPass();
            }
        }

        bool TryPlace(Building b, Nudge answer) => TryPlaceOwn(b, answer) || GiveWayToBuilding(b, answer);

        /// <summary>#878: a building that finds no lot gets the ground of the town's tannery, then its smokehouse (added lots, no economy
        /// building): the lot is lifted, the building placed, and the town work laid out again where the land still has room (now, or once a
        /// year: <see cref="Yearly"/>).</summary>
        bool GiveWayToBuilding(Building b, Nudge answer)
        {
            bool lifted = false, placed = false;
            foreach (var k in new[] { LotKind.Tannery, LotKind.Smokehouse })
            {
                var l = Standing(k);
                if (l == null) continue;
                LiftLot(l); lifted = true;
                if (TryPlaceOwn(b, answer)) { placed = true; break; }
            }
            if (lifted) EnsureTownWork();
            return placed;
        }

        /// <summary>#878: an added lot taken off the map (its cells free again; a path to its door stays as worn ground).</summary>
        void LiftLot(Lot l)
        {
            for (int c = 0; c < SiteMap.N; c++) if (Map.lot[c] == l.id) Map.lot[c] = 0;
            Lots.Remove(l);
        }

        bool TryPlaceOwn(Building b, Nudge answer)
        {
            var kind = KindFor(b, answer);
            var lot = PlaceNew(kind, b.id, answer);
            var plain = Encyclopedia.FromType(b.type);
            if (lot == null && kind != plain)
            {
                lot = PlaceNew(plain, b.id, answer); // the special kind found no spot
                // The chronicle must name what stands there (#82: "built a watermill" over a plain workshop).
                if (lot != null && answer != null)
                {
                    var e = S.chronicle.LastOrDefault(x => x.keeper && x.kind == "keeper" && x.buildingId == b.id);
                    if (e != null)
                    {
                        var who = S.notables.FirstOrDefault(x => x.id == e.notableId);
                        e.text = SimCore.CreditLine(answer.kind, b.type, who, S.era, true, answer.variant);
                    }
                }
            }
            if (lot == null) return false;
            ClearWoodRound(lot);
            if (lot.kind == LotKind.Church) { EnsureChurchSquare(); if (placer.ByGreen) ReconnectCutOff(); } // #861 (B83.0): the church's square comes with it
            if (lot.kind == LotKind.Market && Placer.GrowingCentre) ReconnectCutOff(); // #1057: the hall on its kept room may stand where a path ran
            if (lot.kind == LotKind.Market) EnsurePlaza(); // #862: the plaza's ground is kept with the hall (a grown town has none left round it)
            b.lotId = lot.id; b.yardId = lot.yard;
            b.x = lot.x; b.z = lot.z; b.yaw = lot.yaw; b.w = lot.w; b.d = lot.d; b.doorX = lot.doorX; b.doorZ = lot.doorZ;
            if (answer != null) answer.lotId = lot.id;
            return true;
        }

        /// <summary>What a building stands on: its type's kind, unless it answers a shaping, which the era and the land
        /// at the shaped spot turn into the fitting kind (a channel's workshop is a watermill, an outcrop's a quarry,
        /// a kiln or a smithy by the rock). Reads only the terrain and the shaping, never placement results.</summary>
        public LotKind KindFor(Building b, Nudge n)
        {
            var plain = Encyclopedia.FromType(b.type);
            if (n == null) return b.type == BuildingType.Hut && S.era == Era.Town ? LotKind.Cottage : plain; // the town's huts are cottages: smaller, clustered, one more to a yard (#114)
            bool wet = SimCore.WetSpot(Map.spec, n.x, n.z);
            switch (b.type)
            {
                case BuildingType.Farm:
                    if (n.kind == SimCore.NudgeKind.Grove && S.era >= Era.Village) return LotKind.Orchard;
                    if (n.kind == SimCore.NudgeKind.Herd) return wet ? LotKind.Jetty : LotKind.Pasture;
                    return LotKind.Farm;
                case BuildingType.Workshop:
                    switch (n.kind)
                    {
                        case SimCore.NudgeKind.Channel: return LotKind.Watermill;
                        case SimCore.NudgeKind.Grove: return LotKind.TimberYard;
                        case SimCore.NudgeKind.Herd: return wet ? LotKind.Jetty : LotKind.Workshop;
                        case SimCore.NudgeKind.DyeMeadow: return LotKind.Dyer;
                        case SimCore.NudgeKind.Outcrop:
                            string dep = SimCore.Deposit(Map.spec, n.x, n.z);
                            return dep == "clay" ? LotKind.Kiln : dep == "ore" ? LotKind.Smithy : LotKind.Quarry;
                    }
                    return LotKind.Workshop;
            }
            return plain;
        }

        Lot PlaceNew(LotKind kind, int buildingId, Nudge answer)
        {
            var spec = Encyclopedia.Of(kind);
            int id = St.nextLotId++;
            var site = new Lot
            {
                id = id, buildingId = buildingId, kind = kind, foundedMonth = S.month,
                w = spec.wMin + (spec.wMax - spec.wMin) * Terrain.Hash3(Seed, id, 11),
                d = spec.dMin + (spec.dMax - spec.dMin) * Terrain.Hash3(Seed, id, 12),
                nudgeId = answer?.id ?? 0,
            };
            // (a well that answers a spring goes to the spring)
            bool firstOnGreen = (kind == LotKind.Camp && !Has(LotKind.Camp)) || (kind == LotKind.Well && answer == null && !HasOpenWell());
            if (firstOnGreen)
            {
                // The founding hearth is the green's centre; the first well goes beside it (lots never move).
                site.open = true;
                site.x = Map.greenX + (kind == LotKind.Well ? FirstWellDX : 0f);
                site.z = Map.greenZ + (kind == LotKind.Well ? FirstWellDZ : 0f);
                site.door = SiteMap.CellAt(site.x, site.z);
                site.doorX = site.x; site.doorZ = site.z;
                Lots.Add(site);
                return site;
            }
            bool ok = cluster.Place(site, answer);
            if (!ok && kind == LotKind.Church)
            {
                // #923: no room for the bigger church lot (with its square): the old lot's size (the look draws a little smaller on it)
                site.w = Encyclopedia.ChurchLotOldW0 + (Encyclopedia.ChurchLotOldW1 - Encyclopedia.ChurchLotOldW0) * Terrain.Hash3(Seed, id, 11);
                site.d = Encyclopedia.ChurchLotOldD0 + (Encyclopedia.ChurchLotOldD1 - Encyclopedia.ChurchLotOldD0) * Terrain.Hash3(Seed, id, 12);
                ok = cluster.Place(site, answer);
            }
            if (ok) placer.AfterLot(kind); // #1057
            return ok ? site : null;
        }

        public bool Has(LotKind k)
        {
            foreach (var s in Lots) if (s.kind == k && !s.retired) return true;
            return false;
        }

        /// <summary>#588: where the first well stands from the green's centre (the stone fire pit): about 5 cells off, a short walk, clear of the dance ring.</summary>
        public const float FirstWellDX = 0.40f, FirstWellDZ = -0.30f;

        bool HasOpenWell()
        {
            foreach (var s in Lots) if (s.kind == LotKind.Well && s.open) return true;
            return false;
        }

        /// <summary>Claim a lot: occupancy, clear its trees, lay its connection path. False (and undone) if cut off.</summary>
        public bool Claim(Lot site, float x, float z, float yaw, float w, float d, int door, bool allowGreen, bool needsPath = true)
        {
            site.x = x; site.z = z; site.yaw = yaw; site.w = w; site.d = d; site.door = door;
            if (placer.TakesChurchGround(site.kind, x, z, yaw, w, d)) return false; // #979: the church's ground beside the green is kept
            bool square = site.kind == LotKind.ChurchSquare || site.kind == LotKind.Plaza // a square may lie on the centre (it joins it)
                || placer.OnOwnRoom(site.kind, x, z, yaw, w, d); // #1057: so may the church and the hall on the room kept for them (the centre took it in till they came)
            if (!square && OnTheCentre(x, z, yaw, w, d)) return false; // #861 step 2b: no lot is ever laid on the town centre (the placers' checks already keep off)
            SiteMap.RectCells(x, z, yaw, w, d, 0f, tmpCells);
            if (!square) foreach (int c in tmpCells) if (Map.centreCell[c]) return false;
            undoCells.Clear(); undoFlags.Clear();
            foreach (int c in tmpCells)
            {
                if (Map.lot[c] != 0) { Undo(site.id); return false; }
                undoCells.Add(c); undoFlags.Add(Map.flags[c]);
                Map.lot[c] = site.id;
                Map.Set(c, SiteMap.FForest, false);
                if (allowGreen) Map.Set(c, SiteMap.FGreen, false);
            }
            bool connected = !needsPath;
            if (needsPath && door >= 0 && Map.lot[door] == 0 && !Map.pond[door])
            {
                Net.Network(tmpNet, tmpMark, laidOnly: true);
                connected = Net.Connect(door, tmpNet, tmpRoute, S.month);
            }
            if (!connected) { Undo(site.id); return false; }
            foreach (int c in undoCells) { Map.tier[c] = 0; Map.wear[c] = 0f; St.pathMonth[c] = 0; }
            site.Front(out float fx, out float fz);
            site.doorX = x + fx * (d / 2f + 0.07f);
            site.doorZ = z + fz * (d / 2f + 0.07f);
            Lots.Add(site);
            LookOnBuilt(site); // #893: a home is built in its set and its era's first look
            return true;
        }

        void Undo(int id)
        {
            for (int i = 0; i < undoCells.Count; i++)
            {
                int c = undoCells[i];
                if (Map.lot[c] == id) Map.lot[c] = 0;
                Map.flags[c] = undoFlags[i];
            }
            undoCells.Clear(); undoFlags.Clear();
        }

        /// <summary>Every family yard with a home gets a barn, byre or shed across it (village era on).</summary>
        void Outbuildings()
        {
            MarkProps();
            Outbuildings(false);
            // #791 (user call 2026-11-26: every village has a barn): no family found room and the box has none yet: try farther out.
            if (FirstOutbuilding() == 0) Outbuildings(true);
            // #979: still none, and the ground kept for a church not yet built is in the way: the barn wins (the owner's rule), the box
            // gives the ground back and its church goes where today's rule puts it (rare: a village staged full at once, seeds 4230, 4236)
            if (FirstOutbuilding() == 0 && St.churchGround == SettleState.ChurchGroundKept && Church() == null) // #1057: a rim box holds no ground to give back
            {
                St.churchGround = SettleState.ChurchGroundNone;
                Outbuildings(false);
                if (FirstOutbuilding() == 0) Outbuildings(true);
            }
        }

        void Outbuildings(bool far)
        {
            foreach (var k in Yards)
            {
                // From the second home on (or once the family stops growing), so the barn rarely takes a home's place.
                // far (the box has no barn at all, #791): any family with a home will do (#979: seed 4236's village split into two families of one)
                if (k.outbuildingLot != 0 || k.count < 1 || (!far && k.ringHeld && k.count < 2)) continue;
                var spec = Encyclopedia.Of(LotKind.Outbuilding);
                int id = St.nextLotId++;
                var site = new Lot
                {
                    id = id, kind = LotKind.Outbuilding, foundedMonth = S.month,
                    w = spec.wMin + (spec.wMax - spec.wMin) * Terrain.Hash3(Seed, id, 11),
                    d = spec.dMin + (spec.dMax - spec.dMin) * Terrain.Hash3(Seed, id, 12),
                };
                // No room for a barn: the yard tries again next year (the land round it changes).
                if (cluster.PlaceOutbuilding(k, site, far)) { k.outbuildingLot = site.id; if (far) return; } // farther out: the one barn only
            }
        }

        // ---------------- paths ----------------
        /// <summary>One season of trips: every home walks to the green, to a field or a workplace, and to a gathering
        /// place (market, tavern, church); the wear decays and the tiers update (research 08 §3.4).</summary>
        void WearPass()
        {
            for (int g = 0; g < 4; g++) groups[g].Clear();
            RefreshSquares();
            for (int c = 0; c < SiteMap.N; c++)
            {
                // #861 step 1: the squares are trip ends: the grown town square with the green (home trips end at its rim), the church
                // square and the town's plaza with the gathering places (their cells never wear, so the roads stop at their edges)
                if (Map.Green(c) && Map.lot[c] == 0) groups[0].Add(c);
                else if (Map.Square(c) && Map.square[c]) groups[Map.lot[c] == 0 ? 0 : 3].Add(c); // step 2b: the centre between the squares is walked through, not a trip's end
            }
            homes.Clear();
            foreach (var s in Lots)
            {
                if (s.retired || s.door < 0 || s.open) continue;
                var spec = Encyclopedia.Of(s.kind);
                if (spec.home) homes.Add(s);
                switch (spec.trips)
                {
                    case TripGroup.Field: groups[1].Add(s.door); break;
                    case TripGroup.Work: groups[2].Add(s.door); break;
                    case TripGroup.Gathering: groups[3].Add(s.door); break;
                }
            }
            doors.Clear();
            foreach (var h in homes) doors.Add(h.door);
            Net.PrepareCosts();
            for (int g = 0; g < 4; g++)
                if (groups[g].Count > 0) Array.Copy(Net.Flow(groups[g], false, doors), fields[g], SiteMap.N);
            for (int k = 0; k < homes.Count; k++)
            {
                int door = homes[k].door;
                if (Net.Trace(fields[0], door, tmpRoute)) Net.Wear(tmpRoute, 1f);
                int work = (k % 3 != 2 && groups[1].Count > 0) || groups[2].Count == 0 ? 1 : 2;
                if (groups[work].Count > 0 && Net.Trace(fields[work], door, tmpRoute)) Net.Wear(tmpRoute, 0.8f);
                if (groups[3].Count > 0 && Net.Trace(fields[3], door, tmpRoute)) Net.Wear(tmpRoute, 0.5f);
            }
            Net.UpdateTiers(S.era == Era.Town, S.month);
        }

        // ---------------- the Keeper's shaping ----------------
        /// <summary>The land changes where the Keeper shaped it (called by SimCore.PlaceNudge; the economy already
        /// took its share). Rain and the lamp change fertility (read live from the nudges); a grove plants woods; a
        /// channel or a spring digs water to the pond; an outcrop pushes up rock; a dye meadow blooms; a herd needs no
        /// layer (the animals are the view's). Commons under a shaping open up so the answer can land there.</summary>
        public void ApplyShaping(Nudge n)
        {
            n.x = Terrain.Clamp(n.x, -Terrain.HX + 0.1f, Terrain.HX - 0.1f);
            n.z = Terrain.ClampZ(n.z, 0.1f);
            byte[] before = n.shapeCells == null ? (byte[])Map.flags.Clone() : null; // #82: what to put back on a take-back
            ApplyShapingToLand(n);
            if (before == null) return;
            var cells = new List<int>(); var was = new List<byte>();
            for (int c = 0; c < SiteMap.N; c++)
                if (Map.flags[c] != before[c]) { cells.Add(c); was.Add(before[c]); }
            n.shapeCells = cells.ToArray(); n.shapeBefore = was.ToArray();
        }

        /// <summary>Take a shaping back (#82): the cells it changed go back to what they were, unless a lot has since
        /// claimed them. Only for shapings the people have not used.</summary>
        public void RevertShaping(Nudge n)
        {
            if (n.shapeCells == null) return;
            bool water = false;
            for (int k = 0; k < n.shapeCells.Length; k++)
            {
                int c = n.shapeCells[k];
                if (Map.lot[c] != 0) continue;
                if (((Map.flags[c] ^ n.shapeBefore[k]) & SiteMap.FCanal) != 0) water = true;
                Map.flags[c] = n.shapeBefore[k];
            }
            if (water) Map.RecomputeWaterDist();
            n.shapeCells = null; n.shapeBefore = null;
        }

        void ApplyShapingToLand(Nudge n)
        {
            switch (n.kind)
            {
                case SimCore.NudgeKind.Grove: Paint(n.x, n.z, 0.38f, SiteMap.FForest, true); break;
                case SimCore.NudgeKind.Channel:
                case SimCore.NudgeKind.Spring: DigCanal(n.x, n.z); break;
                case SimCore.NudgeKind.Outcrop: Paint(n.x, n.z, 0.16f, SiteMap.FRock, false); break;
                case SimCore.NudgeKind.DyeMeadow: Paint(n.x, n.z, 0.4f, SiteMap.FMeadow, true); break;
            }
            for (int c = 0; c < SiteMap.N; c++)
                if (Map.CommonsAt(c) && Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), n.x, n.z) < 0.7f) Map.Set(c, SiteMap.FCommons, false);
        }

        /// <summary>Is this shaping still waiting for the people's answer (others keep clear of it)?</summary>
        public bool Waiting(Nudge n) => !n.credited && n.lotId == 0 && S.month - n.month < SimCore.NudgeMonths;

        void Paint(float x, float z, float r, byte flag, bool skipPaths)
        {
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), x, z) > r) continue;
                if (Map.lot[c] != 0 || Map.Water(c) || Map.Green(c)) continue;
                if (skipPaths && (Map.Laid(c) || Map.tier[c] >= PathNet.PathTier)) continue;
                Map.Set(c, flag, true);
            }
        }

        /// <summary>A channel from the pond to the spot, routed round lots and the green; bridges where it crosses a path.</summary>
        bool DigCanal(float x, float z)
        {
            int target = SiteMap.CellAt(x, z);
            if (target < 0 || Map.Water(target)) return false;
            if (Map.lot[target] != 0 || Map.Green(target))
            {
                int best = -1; float bd = 9f;
                for (int c = 0; c < SiteMap.N; c++)
                {
                    if (Map.lot[c] != 0 || Map.Green(c) || Map.Water(c)) continue;
                    float d = Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), x, z);
                    if (d < bd) { bd = d; best = c; }
                }
                if (best < 0) return false;
                target = best;
            }
            var dist = new int[SiteMap.N];
            for (int c = 0; c < SiteMap.N; c++) dist[c] = PathNet.Inf;
            var open = new SortedSet<(int d, int c)>();
            for (int c = 0; c < SiteMap.N; c++) if (Map.pond[c]) { dist[c] = 0; open.Add((0, c)); }
            while (open.Count > 0)
            {
                var (d, c) = open.Min; open.Remove(open.Min);
                if (d > dist[c]) continue;
                int i = SiteMap.I(c), j = SiteMap.J(c);
                for (int k = 0; k < 4; k++)
                {
                    int ni = i + (k == 0 ? 1 : k == 1 ? -1 : 0), nj = j + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (ni < 1 || nj < 1 || ni >= SiteMap.NX - 1 || nj >= SiteMap.NZ - 1) continue;
                    int nc = SiteMap.Index(ni, nj);
                    if (Map.lot[nc] != 0 || Map.Green(nc)) continue;
                    int cost = 10 + (int)(Map.slope[nc] * 60f) + (Map.Laid(nc) ? 25 : 0);
                    if (d + cost < dist[nc]) { dist[nc] = d + cost; open.Add((dist[nc], nc)); }
                }
            }
            if (dist[target] >= PathNet.Inf) return false;
            int cur = target, guard = 0;
            while (dist[cur] > 0 && guard++ < SiteMap.N)
            {
                Map.Set(cur, SiteMap.FCanal, true);
                Map.Set(cur, SiteMap.FForest, false);
                int i = SiteMap.I(cur), j = SiteMap.J(cur), best = cur;
                for (int k = 0; k < 4; k++)
                {
                    int ni = i + (k == 0 ? 1 : k == 1 ? -1 : 0), nj = j + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                    int nc = SiteMap.Index(ni, nj);
                    if (dist[nc] < dist[best]) best = nc;
                }
                if (best == cur) break;
                cur = best;
            }
            Map.RecomputeWaterDist();
            return true;
        }

        /// <summary>Debug (#274): digs a short canal straight across the worn or laid path nearest the green, and lays the crossing
        /// (a bridge). Returns the crossing's cell, or -1 if there is no path to cross.</summary>
        public int DebugCanalAcrossPath()
        {
            int best = -1, bestClear = -1; float bd = float.MaxValue;
            for (int c = 0; c < SiteMap.N; c++)
            {
                int i = SiteMap.I(c), j = SiteMap.J(c);
                if (i < 5 || j < 5 || i >= SiteMap.NX - 5 || j >= SiteMap.NZ - 5) continue;
                if (Map.lot[c] != 0 || Map.Water(c) || Map.Green(c) || !(Map.Laid(c) || Map.tier[c] >= PathNet.PathTier)) continue;
                float d = Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), Map.greenX, Map.greenZ);
                if (d < 0.9f) continue; // clear of the square: houses hide the bridge there
                int clear = 0; // the most open spot (no lot within this many cells), so the canal and the bridge show
                for (; clear < 4; clear++)
                {
                    bool hit = false;
                    for (int di = -clear - 1; di <= clear + 1 && !hit; di++)
                        for (int dj = -clear - 1; dj <= clear + 1; dj++)
                            if (Map.lot[SiteMap.Index(i + di, j + dj)] != 0) { hit = true; break; }
                    if (hit) break;
                }
                if (clear > bestClear || (clear == bestClear && d < bd)) { bestClear = clear; bd = d; best = c; }
            }
            if (best < 0) return -1;
            int bi = SiteMap.I(best), bj = SiteMap.J(best);
            bool P(int i, int j) { int c = SiteMap.Index(i, j); return Map.Laid(c) || Map.tier[c] >= PathNet.Trail; }
            int along = (P(bi + 1, bj) ? 1 : 0) + (P(bi - 1, bj) ? 1 : 0), alongZ = (P(bi, bj + 1) ? 1 : 0) + (P(bi, bj - 1) ? 1 : 0);
            bool pathRunsX = along >= alongZ; // the canal runs across it, along z
            for (int k = -3; k <= 3; k++)
            {
                int c = pathRunsX ? SiteMap.Index(bi, bj + k) : SiteMap.Index(bi + k, bj);
                if (Map.lot[c] != 0 || Map.Green(c) || Map.pond[c]) continue;
                if (Map.Laid(c) || Map.tier[c] >= PathNet.Trail) Map.Set(c, SiteMap.FLaid, true);
                Map.Set(c, SiteMap.FCanal, true);
                Map.Set(c, SiteMap.FForest, false);
            }
            Map.Set(best, SiteMap.FLaid, true);
            Map.RecomputeWaterDist();
            return best;
        }

        /// <summary>The nearest point to (x, z) on dry land, inside the glass margin, with no lot or green within r
        /// (what a player's finger lands on when they shape open ground).</summary>
        public bool OpenSpotNear(ref float x, ref float z, float r)
        {
            int best = -1; float bd = float.MaxValue;
            const float mx = Terrain.HX - Terrain.GlassMargin - 0.1f, mz = Terrain.HZ - Terrain.GlassMargin - 0.1f;
            int rr = (int)MathF.Ceiling(r / SiteMap.Cell);
            for (int c = 0; c < SiteMap.N; c++)
            {
                float cx = SiteMap.CXc(c), cz = SiteMap.CZc(c);
                if (MathF.Abs(cx) > mx || MathF.Abs(cz - Terrain.CZ) > mz || Map.Water(c) || Map.slope[c] > 0.4f) continue;
                float d = Terrain.Dist(cx, cz, x, z);
                if (d >= bd) continue;
                bool clear = true;
                int i = SiteMap.I(c), j = SiteMap.J(c);
                for (int dj = -rr; dj <= rr && clear; dj++)
                    for (int di = -rr; di <= rr && clear; di++)
                    {
                        int ni = i + di, nj = j + dj;
                        if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                        if (di * di + dj * dj > rr * rr) continue;
                        int nc = SiteMap.Index(ni, nj);
                        if (Map.lot[nc] != 0 || Map.Green(nc)) clear = false;
                    }
                if (clear) { bd = d; best = c; }
            }
            if (best < 0) return false;
            x = SiteMap.CXc(best); z = SiteMap.CZc(best);
            return true;
        }

        // ---------------- old slots ----------------

        /// <summary>The position of an old building slot (the prototypes' hex slots, centre-out round the green), used
        /// to migrate saves and for callers that still pass a slot.</summary>
        public void SlotPosition(int slot, out float x, out float z)
        {
            const float spacing = 0.62f;
            var list = new List<(float x, float z, float d)>();
            float rowH = spacing * 0.8660254f;
            const float mx = Terrain.HX - Terrain.GlassMargin - 0.2f, mz = Terrain.HZ - Terrain.GlassMargin - 0.2f;
            for (int row = -10; row <= 10; row++)
                for (int col = -12; col <= 12; col++)
                {
                    float px = Map.greenX + col * spacing + (row & 1) * spacing * 0.5f, pz = Map.greenZ + row * rowH;
                    if (MathF.Abs(px) > mx || MathF.Abs(pz - Terrain.CZ) > mz) continue;
                    int c = SiteMap.CellAt(px, pz);
                    if (c < 0 || Map.waterDist[c] < 0.25f || Map.slope[c] > 0.5f) continue;
                    list.Add((px, pz, Terrain.Dist(px, pz, Map.greenX, Map.greenZ)));
                }
            list.Sort((a, b) => a.d != b.d ? a.d.CompareTo(b.d) : a.x != b.x ? a.x.CompareTo(b.x) : a.z.CompareTo(b.z));
            if (list.Count == 0) { x = Map.greenX; z = Map.greenZ; return; }
            var p = list[Math.Max(0, Math.Min(list.Count - 1, slot))];
            x = p.x; z = p.z;
        }

        // ================= queries for the view and the planner =================
        public float GreenX => Map.greenX;
        public float GreenZ => Map.greenZ;
        public float GreenRadius => SiteMap.GreenR;
        public TerrainSpec Terrain0 => Map.spec;

        /// <summary>#762: ground the people keep for their things that live outside the lots (the camp's drying racks), as oriented rects set by
        /// the life layer (not saved): a new field's lot keeps clear of them. Empty until the view asks where the racks stand.</summary>
        public readonly List<Footprint> KeepClear = new List<Footprint>();

        bool[] woodOff;
        /// <summary>#769: true on the cells of a standing church's lot and margin (<see cref="KindSpec.woodMargin"/>): the ecology seeds no tree there.</summary>
        public bool WoodKeptOff(int c)
        {
            if (woodOff == null)
            {
                woodOff = new bool[SiteMap.N];
                foreach (var l in Lots)
                {
                    float m = WoodMarginOf(l.kind);
                    if (l.retired || m <= 0f) continue;
                    SiteMap.RectCells(l.x, l.z, l.yaw, l.w, l.d, m, tmpCells);
                    foreach (int k in tmpCells) woodOff[k] = true;
                }
            }
            return c >= 0 && c < woodOff.Length && woodOff[c];
        }

        /// <summary>#865 (feedback: a wedding at the market was hidden by trees): the gathering places (the market, where a town holds its
        /// weddings and festivals, and the well on the green) keep the wood off as the church does (#769), without changing where they're
        /// placed (that is <see cref="KindSpec.woodMargin"/>'s other job, the church's only).</summary>
        public const float GatherWoodMargin = 0.25f;

        /// <summary>[est] #861 step 2b (owner 2026-12-03: "you can destroy a few trees maybe?"): a move-out house on a square may stand in
        /// the wood; the trees on its lot and a yard this wide round it are felled when it goes up (and none seed there again), as at a
        /// church's raising (#769). Small: a yard, not a clearing; never the Keeper's tree nor a tree something hangs on.</summary>
        public const float SquareHomeWoodMargin = 0.2f;

        /// <summary>The living land's cover (Sim/Eco), or null when the ecology is off.</summary>
        public byte[] EcoCover => S.eco != null && S.eco.on ? S.eco.cover : null;

        static float WoodMarginOf(LotKind k)
        {
            float m = Encyclopedia.Of(k).woodMargin;
            if (m > 0f) return m;
            if (k == LotKind.SquareHome) return SquareHomeWoodMargin;
            return k == LotKind.Market || k == LotKind.Well || k == LotKind.Plaza || k == LotKind.ChurchSquare ? GatherWoodMargin : 0f; // #862: the plaza too; #861 the church square
        }

        /// <summary>A tree that is never felled for a lot: the Keeper's own, or one a placed thing hangs on.</summary>
        bool TreeKept(int k)
        {
            if (S.eco != null && k == S.eco.treeCell) return true;
            var props = S.consequenceProps;
            if (props != null) foreach (var p in props) if (p.placed && p.anchor == PropAnchor.Tree && p.treeCell == k) return true;
            return false;
        }

        /// <summary>#865: once a year, trees grown on a kept-off cell before the rule (an old box) are cleared, as at a church's raising.</summary>
        void ClearKeptOffWood()
        {
            var eco = S.eco;
            if (eco == null || !eco.on || eco.cover == null) return;
            woodOff = null;
            bool any = false;
            for (int k = 0; k < eco.cover.Length; k++)
            {
                if (!WoodKeptOff(k) || TreeKept(k)) continue;
                var cv = (Eco.EcoCover)eco.cover[k];
                if (cv == Eco.EcoCover.Seedling || cv == Eco.EcoCover.Young || cv == Eco.EcoCover.Tree) { eco.cover[k] = (byte)Eco.EcoCover.Grass; any = true; }
            }
            if (any) SyncEco();
        }

        /// <summary>#769: a church goes up: the trees already round it (its lot and margin) are cleared from the ecology's land, and no more seed there.</summary>
        void ClearWoodRound(Lot lot)
        {
            woodOff = null;
            float m = WoodMarginOf(lot.kind);
            var eco = S.eco;
            if (m > 0f && lot.kind == LotKind.SquareHome)
            {
                // #861 step 2b: without the living land the wood is the map's forest layer (the view draws its trees from it)
                SiteMap.RectCells(lot.x, lot.z, lot.yaw, lot.w, lot.d, m, tmpCells);
                foreach (int k in tmpCells) if (Map.lot[k] == 0 && !TreeKept(k)) Map.Set(k, SiteMap.FForest, false);
            }
            if (m <= 0f || eco == null || !eco.on || eco.cover == null) return;
            SiteMap.RectCells(lot.x, lot.z, lot.yaw, lot.w, lot.d, m, tmpCells);
            foreach (int k in tmpCells)
            {
                var cv = (Eco.EcoCover)eco.cover[k];
                if ((cv == Eco.EcoCover.Seedling || cv == Eco.EcoCover.Young || cv == Eco.EcoCover.Tree) && !TreeKept(k)) eco.cover[k] = (byte)Eco.EcoCover.Grass;
            }
            SyncEco();
        }

        public Lot LotById(int id)
        {
            if (id == 0) return null;
            foreach (var l in Lots) if (l.id == id) return l;
            return null;
        }

        public Lot LotOf(Building b) => b == null ? null : LotById(b.lotId);

        /// <summary>Lots standing now (not retired), outbuildings included.</summary>
        public IEnumerable<Lot> Standing()
        {
            foreach (var l in Lots) if (!l.retired) yield return l;
        }

        /// <summary>The era moment's rebuild wave: standing lots from the centre outward (ties by id). Lots never move.</summary>
        public List<Lot> RebuildOrder()
        {
            var r = new List<Lot>(Standing());
            float gx = Map.greenX, gz = Map.greenZ;
            r.Sort((a, b) =>
            {
                int s = Terrain.Dist(a.x, a.z, gx, gz).CompareTo(Terrain.Dist(b.x, b.z, gx, gz));
                return s != 0 ? s : a.id.CompareTo(b.id);
            });
            return r;
        }

        /// <summary>The fire: the camp's hearth on the green (it stays the green's centre after the camp; <paramref name="lit"/>
        /// says whether the hearth still burns, i.e. the box is still a camp).</summary>
        public void Fire(out float x, out float z, out bool lit)
        {
            x = Map.greenX; z = Map.greenZ; lit = false;
            foreach (var l in Lots)
                if (l.kind == LotKind.Camp) { x = l.x; z = l.z; lit = !l.retired; return; }
        }

        /// <summary>The village's centre for gatherings: the market's door once there is a market, else the green.</summary>
        public void MarketCentre(out float x, out float z)
        {
            foreach (var l in Lots)
                if (l.kind == LotKind.Market && !l.retired) { x = l.doorX; z = l.doorZ; return; }
            x = Map.greenX; z = Map.greenZ;
        }

        /// <summary>#862 (B84.0): where the town shops: the plaza's middle once it stands, else the market's centre (<see cref="MarketCentre"/>).</summary>
        public bool PlazaCentre(out float x, out float z)
        {
            var p = Plaza();
            if (p == null) { MarketCentre(out x, out z); return false; }
            x = p.x; z = p.z;
            return true;
        }

        /// <summary>The homes (people live there) standing now, but the move-out houses on the squares: a household gets one only by moving
        /// out (#861 step 2b, <see cref="SquareHomes"/>), never by the hash pick, and the crowd's homes stay the economy's.</summary>
        public List<Lot> Homes()
        {
            var r = new List<Lot>();
            foreach (var l in Lots) if (!l.retired && Encyclopedia.IsHome(l.kind) && l.kind != LotKind.SquareHome) r.Add(l);
            return r;
        }

        /// <summary>The homes round one family yard.</summary>
        public List<Lot> HomesOfYard(int yardId)
        {
            var r = new List<Lot>();
            foreach (var l in Lots) if (!l.retired && l.yard == yardId && Encyclopedia.IsHome(l.kind)) r.Add(l);
            return r;
        }

        /// <summary>The yard a notable family (surname) lives round: families in the order they first appeared among the
        /// notables, yards in the order they were founded, shared round-robin when there are more families than yards.
        /// 0 when the box has no family yard yet. Once a family has a yard it keeps it (<see cref="SettleState.familyYards"/>:
        /// a yard founded later must not shift the round-robin and put two families in one home).</summary>
        public int YardOfFamily(string family)
        {
            if (string.IsNullOrEmpty(family)) return 0;
            foreach (var f in St.familyYards) if (f.family == family) return f.yard;
            return DeriveYardOfFamily(family);
        }

        int DeriveYardOfFamily(string family)
        {
            var yards = new List<Yard>();
            foreach (var k in Yards) if (k.count > 0) yards.Add(k);
            if (yards.Count == 0 || string.IsNullOrEmpty(family)) return 0;
            var seen = new List<string>();
            foreach (var n in S.notables)
                if (!string.IsNullOrEmpty(n.family) && !seen.Contains(n.family)) seen.Add(n.family);
            int idx = seen.IndexOf(family);
            if (idx < 0) idx = seen.Count;
            return yards[idx % yards.Count].id;
        }

        /// <summary>The homes of a notable family (its yard's homes; all homes if it has no yard).</summary>
        public List<Lot> HomesOf(string family)
        {
            int y = YardOfFamily(family);
            var r = y > 0 ? HomesOfYard(y) : new List<Lot>();
            return r.Count > 0 ? r : Homes();
        }

        /// <summary>The home a notable sleeps in: children with their parent, partners together (the elder id's home),
        /// otherwise a home of the family's yard. The household keeps the home it was given (<see cref="SettleState.homes"/>)
        /// while that lot stands: a new home is filled by households that appear later and never moves one that is settled.
        /// First choice is a hash of the household head over the family's homes. A pure query: it stores nothing (the month
        /// step does, <see cref="AssignHomes"/>). Null if the box has no home.</summary>
        public Lot HomeOf(Notable n)
        {
            var head = HouseholdHead(n);
            var kept = KeptHome(head.id);
            return kept ?? PickHome(head);
        }

        Lot KeptHome(int headId)
        {
            var hs = St.homes;
            if (hs == null) return null;
            for (int i = 0; i < hs.Count; i++)
                if (hs[i].head == headId)
                {
                    foreach (var l in St.lots) if (l.id == hs[i].lot) return !l.retired && Encyclopedia.IsHome(l.kind) ? l : null;
                    return null;
                }
            return null;
        }

        Lot PickHome(Notable head)
        {
            // #861 step 2b: a child raised in a house on a square stays in it when grown (the house is the family's home)
            if (head.parentId >= 0 && S.notables.Find(q => q.id == head.parentId) is Notable par && par.alive && par != head
                && KeptHome(HouseholdHead(par).id) is Lot ph && ph.kind == LotKind.SquareHome) return ph;
            var list = HomesOf(head.family);
            if (list.Count == 0) return null;
            return list[(int)(Terrain.Hash3(Seed, head.id, 77) * list.Count) % list.Count];
        }

        /// <summary>Give every living household head without a standing home one (the hash pick over the homes standing
        /// now) and store it. Runs each month before and after new buildings are placed, and once when a box is loaded,
        /// so an old save keeps the homes its hash gives today.</summary>
        void AssignHomes()
        {
            if (St.homes == null) St.homes = new List<HomeAssign>();
            if (St.familyYards == null) St.familyYards = new List<FamilyYard>();
            foreach (var n in S.notables)
            {
                if (string.IsNullOrEmpty(n.family) || St.familyYards.Exists(f => f.family == n.family)) continue;
                int y = DeriveYardOfFamily(n.family);
                if (y > 0) St.familyYards.Add(new FamilyYard { family = n.family, yard = y });
            }
            foreach (var n in S.notables)
            {
                if (!n.alive) continue;
                var head = HouseholdHead(n);
                if (!head.alive || KeptHome(head.id) != null) continue;
                var lot = PickHome(head);
                if (lot == null) continue;
                int i = St.homes.FindIndex(a => a.head == head.id);
                if (i >= 0) St.homes[i].lot = lot.id; else St.homes.Add(new HomeAssign { head = head.id, lot = lot.id });
            }
        }

        /// <summary>Whose home a notable lives in (<see cref="HomeOf"/>): a child's parent (up to the first grown-up), then
        /// of a couple the partner with the lower id; the notable itself otherwise.</summary>
        public Notable HouseholdHead(Notable n)
        {
            var head = n;
            for (int guard = 0; guard < 4 && head.age < SimCore.AdultAge && head.parentId >= 0; guard++)
            {
                var p = S.notables.Find(q => q.id == head.parentId);
                if (p == null || !p.alive) break;
                head = p;
            }
            if (head.partnerId >= 0 && head.partnerId < head.id)
            {
                var p = S.notables.Find(q => q.id == head.partnerId);
                if (p != null && p.alive) head = p;
            }
            return head;
        }

        /// <summary>Tier at a cell (0 none, 1 trail, 2 path, 3 road) and the walking cost into it (×10; 0 = can't).</summary>
        public byte Tier(int cell) => cell < 0 ? (byte)0 : Map.tier[cell];
        public byte TierAt(float x, float z) => Tier(SiteMap.CellAt(x, z));
        public int WalkCost(int cell) => cell < 0 || !Net.Passable(cell) ? 0 : Net.StepCost(cell);
        public float HeightAt(float x, float z) => Terrain.Height(Map.spec, x, z);
        public bool WaterAt(float x, float z) { int c = SiteMap.CellAt(x, z); return c >= 0 && Map.Water(c); }
        public bool ForestAt(float x, float z) { int c = SiteMap.CellAt(x, z); return c >= 0 && Map.Forest(c); }
        public bool CanalAt(float x, float z) { int c = SiteMap.CellAt(x, z); return c >= 0 && Map.Canal(c); }
        public bool MeadowAt(float x, float z) { int c = SiteMap.CellAt(x, z); return c >= 0 && Map.Has(c, SiteMap.FMeadow); }
        public bool RockAt(float x, float z) { int c = SiteMap.CellAt(x, z); return c >= 0 && Map.Rock(c); }

        /// <summary>The path network as smooth curves (polyline cells, samples, tier, founded month). Cached until the
        /// tiers change.</summary>
        public List<PathCurve> Paths()
        {
            int h = TierHash();
            if (curves == null || h != curvesHash || curvesMonth < 0)
            {
                curves = PathCurves.Build(Map);
                curvesHash = h; curvesMonth = S.month;
            }
            return curves;
        }

        int TierHash()
        {
            unchecked
            {
                int h = 17;
                for (int c = 0; c < SiteMap.N; c++) h = h * 31 + Map.tier[c] + (Map.square[c] ? 7 : 0) + (Map.centreCell[c] ? 13 : 0); // #861 step 1: path ends reach into the squares
                return h;
            }
        }

        /// <summary>A walk from one point to another along the people's walking cost (paths are cheaper, lots and the
        /// pond can't be crossed). Fills <paramref name="cells"/> from start to end; false if there is no way.</summary>
        public bool Route(float fromX, float fromZ, float toX, float toZ, List<int> cells)
        {
            cells.Clear();
            int a = SiteMap.CellAt(fromX, fromZ), b = SiteMap.CellAt(toX, toZ);
            if (a < 0 || b < 0) return false;
            tmpNet.Clear(); tmpNet.Add(b);
            var field = Net.Flow(tmpNet, true, new List<int> { a });
            return Net.Trace(field, a, cells);
        }

        /// <summary>The land features: the pond, the commons, and every shaping with its spot and answer.</summary>
        public List<Feature> Features()
        {
            var r = new List<Feature> { new Feature { kind = "pond", x = Map.spec.pondX, z = Map.spec.pondZ, r = 0.6f } };
            foreach (var k in St.commons) r.Add(new Feature { kind = "commons", x = k.x, z = k.z, r = k.r });
            foreach (var n in S.nudges)
            {
                float rad = n.kind == SimCore.NudgeKind.Grove ? 0.38f : n.kind == SimCore.NudgeKind.DyeMeadow ? 0.4f
                    : n.kind == SimCore.NudgeKind.Outcrop ? 0.16f : n.kind == SimCore.NudgeKind.Rain ? 0.8f : 0.3f;
                r.Add(new Feature
                {
                    kind = n.kind, x = n.x, z = n.z, r = rad, nudgeId = n.id, lotId = n.lotId,
                    deposit = n.kind == SimCore.NudgeKind.Outcrop ? SimCore.Deposit(Map.spec, n.x, n.z) : null,
                });
            }
            return r;
        }
    }
}
