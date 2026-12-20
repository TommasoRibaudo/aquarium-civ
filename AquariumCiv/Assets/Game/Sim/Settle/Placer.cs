using System;
using System.Collections.Generic;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>One spot a lot could take, with why it can't (reject) or how good it is (score).</summary>
    public sealed class Candidate
    {
        public float x, z, yaw, w, d;
        public int door = -1;
        public bool valid;
        public string reject;
        public float score;               // Σ wᵢ·fᵢ (only meaningful when valid)
        public int yard;                  // ClusterPlacer: joins this yard (> 0), founds one (-2), a lone house (-3), none (0)
        public int square = -1;           // #861 step 2: the square a frontage spot lines (SquareFrontage.Candidates), else -1
        public float lane;                // #1057: a church or market hall on the green's rim: how far its door stands back from the rim (the lane)
        public byte source;               // 0 frontage, 1 edge ray, 2 backland, 3 water edge, 4 nudge ring, 5 plaza ring (shops; the green ring before #862), 6 infill, 9 row, 10 join, 11 found, 12 plaza (#862), 13 church square (#861), 14/15 duck pen and fish pond, gate to the water/land (#431), 16 a square's frontage (#861 step 2), 17 the church beside the green (#979 prototype)
    }

    /// <summary>
    /// Round 1's "scored frontage" placement (research 08 option B), kept for fields, mills, workshops, the market,
    /// tavern, church and shops (decisions.md 2026-10-29). Candidates along the worn/laid network (both sides, at a
    /// setback, facing the path), out on rays from the green, strip-field rows, behind homes (Town backland), at the
    /// water's edge, and round a Keeper's shaping. Constraints make a candidate invalid; the rest is a weighted sum of
    /// terms per kind (Encyclopedia). Best of all wins; ties go to a seed hash. No dice. Ported from Growth Lab.
    /// </summary>
    public sealed class Placer
    {
        public const float Setback = 0.12f, Gap = 0.08f;
        public const int MaxFrontageCells = 240;
        public static float KeepClearRadius = 0.9f, KeepClearWeight = 4f;

        readonly Settlement w;
        readonly List<int> cells = new List<int>(), edge = new List<int>(), order = new List<int>();
        readonly float[] cornerX = new float[4], cornerZ = new float[4];
        readonly List<int> network = new List<int>();
        readonly bool[] netMark = new bool[SiteMap.N];
        readonly int[] reach = new int[SiteMap.N];
        readonly List<Candidate> cands = new List<Candidate>();
        const float FarmGroundFrom = 1.6f; // #768: fertile-ground candidates start this far from the green
        readonly List<int> squareCells = new List<int>();
        bool plazaAnywhere; // #979 prototype: the plaza's against-the-green rule is waived (no spot had room)
        bool onGreen; // #1057: no rim or lane spot was free: the church may stand on the grown green's outer edge (its free middle kept)
        bool noSquare; // #861: the church's square rule is waived (no spot had room for both)
        bool relaxed; // #768/#769: no spot off the ring and clear of the wood was found: the floors (KindSpec.minGreenDist, woodMargin) are waived
        // One per thread: the run ahead at close (#97) lives a copy of the box off the main thread.
        [ThreadStatic] static List<int> scratch;
        static List<int> Scratch => scratch ??= new List<int>();

        public Placer(Settlement settlement) { w = settlement; }

        /// <summary>#979 (research 39 §4, owner 2026-12-12): tests only: true places this box's church the old way (#861: where a church
        /// square of its own fits), for before/after comparisons. A box keeps the rule it was founded with (<see cref="SettleState.churchGround"/>).</summary>
        public static bool OldCentre;
        /// <summary>#1057 (owner 2026-12-19, on in the game): one centre that grows. The church takes the green's
        /// rim when it is built (no ground held for it from the founding), or the end of a short lane whose strip to the green stays open; the
        /// market hall takes the rim the same way and its stalls stand between its door and the green. See <see cref="GrowingGreen"/>.</summary>
        public static bool GrowingCentre { get => growingCentre && !OldCentre; set => growingCentre = value; } // #1057: on in the game (owner 2026-12-19); tests of the old rules turn it off (OldCentre, the rule before #979, turns it off too)
        static bool growingCentre = true;
        /// <summary>#1057 [est]: the depths from the green's rim a church door may stand back (past 0.55 u it reads as a lane), and the
        /// score each 0.1 u of lane costs (the nearest free spot on the rim wins).</summary>
        static readonly float[] LaneDepths = { 0.22f, 0.32f, 0.42f, 0.55f, 0.7f, 0.85f, 1.0f, 1.2f, 1.4f, 1.6f };
        public const float LaneCost = 0.6f;
        /// <summary>#1057 [est]: a church on the green keeps this far from its middle (the free middle and a ring round it).</summary>
        public const float OnGreenMiddle = 0.3f;
        /// <summary>#1057 [est]: a hall on the rim beats the usual spots unless its stalls' ground runs long.</summary>
        public const float MarketRimBonus = 15f;
        /// <summary>#1057 [est]: the market hall's depths from the rim (its stalls fill the ground between its door and the green).</summary>
        static readonly float[] MarketDepths = { 0.45f, 0.55f, 0.65f, 0.8f, 0.95f };
        /// <summary>#979 probe: what happened to the kept ground's candidate.</summary>
        public static Action<string> DebugChurch;
        /// <summary>#979 [est]: the forecourt's depths tried (the open ground from the church's door to the green's rim) and its half width.</summary>
        static readonly float[] ForecourtDepths = { 0.22f, 0.32f, 0.42f, 0.55f };
        public const float ForecourtHalfW = 0.25f;
        /// <summary>#979 [est]: the kept ground's forecourt depth (door to the green's rim).</summary>
        public const float ReservedDepth = 0.4f;
        /// <summary>#979 [est]: the most free ground between the market plaza and the green's rim.</summary>
        public const float PlazaGreenGap = 0.45f;
        /// <summary>#979: the way the default camera looks across the box (yaw 28: sin, cos), for the green's far side.</summary>
        const float ViewSin = 0.4695f, ViewCos = 0.8829f;

        /// <summary>#979: this box keeps ground for its church beside the green (the church, its forecourt and the market plaza follow).</summary>
        public bool ByGreen => w.State.churchGround == SettleState.ChurchGroundKept || w.State.churchGround == SettleState.ChurchGroundRim;
        /// <summary>#1057: this box's church joins the green when it is built (nothing held for it before).</summary>
        public bool Rim => w.State.churchGround == SettleState.ChurchGroundRim;

        /// <summary>#979: church spots round the green, every 12°, at each forecourt depth, the door facing the green's middle.</summary>
        void ChurchByGreenCandidates(float lw, float ld, List<Candidate> into)
        {
            var map = w.Map;
            int steps = Rim ? 60 : 30; // #1057: a late church looks between the houses more finely
            for (int k = 0; k < steps; k++)
            {
                float a = k * (360f / steps) * (MathF.PI / 180f);
                foreach (float depth in Rim ? LaneDepths : ForecourtDepths)
                {
                    float rr = SiteMap.GreenR + depth + 0.07f + ld / 2f;
                    float x = map.greenX + MathF.Cos(a) * rr, z = map.greenZ + MathF.Sin(a) * rr;
                    float yaw = 90f - a * (180f / MathF.PI);
                    into.Add(new Candidate { x = x, z = z, yaw = yaw, w = lw, d = ld, source = 17, lane = depth });
                }
            }
        }

        /// <summary>#979: the kept church ground (the church's footprint at its biggest), or null.</summary>
        public Candidate ChurchGround
        {
            get
            {
                var st = w.State;
                return st.churchGround == SettleState.ChurchGroundKept ? new Candidate { x = st.cgX, z = st.cgZ, yaw = st.cgYaw, w = st.cgW, d = st.cgD, source = 17 } : null;
            }
        }
        /// <summary>#979: the forecourt between the kept ground's door and the green's rim, or null.</summary>
        public Candidate Forecourt
        {
            get
            {
                if (!ByGreen) return null;
                var ch = w.Church();
                return ch != null ? ForecourtOf(new Candidate { x = ch.x, z = ch.z, yaw = ch.yaw, w = ch.w, d = ch.d }) : ChurchGround is { } g ? ForecourtOf(g) : null;
            }
        }

        /// <summary>#979: choose this box's church ground beside the green, once (the box's founding; an old save without a church on load):
        /// homes come first, but round a place kept for the church (research 39 §1). The green's far side as the box is seen (door and
        /// forecourt toward the glass), then its high side, never a steep bank, water, rock or a lot. None found: the old rule.</summary>
        public void ChooseChurchGround()
        {
            var st = w.State;
            if (st.churchGround != SettleState.ChurchGroundUnchosen) return;
            st.churchGround = SettleState.ChurchGroundNone;
            if (OldCentre) return;
            if (GrowingCentre) { st.churchGround = SettleState.ChurchGroundRim; return; } // #1057: nothing held; the rim when the church comes
            var map = w.Map;
            const float mx = Terrain.HX - Terrain.GlassMargin, mz = Terrain.HZ - Terrain.GlassMargin;
            float lw = Encyclopedia.ChurchLotW1, ld = Encyclopedia.ChurchLotD1;
            Candidate best = null; float bestScore = float.MinValue;
            for (int k = 0; k < 36; k++)
            {
                float a = k * 10f * (MathF.PI / 180f);
                float rr = SiteMap.GreenR + ReservedDepth + 0.07f + ld / 2f;
                var c = new Candidate { x = map.greenX + MathF.Cos(a) * rr, z = map.greenZ + MathF.Sin(a) * rr, yaw = 90f - a * (180f / MathF.PI), w = lw, d = ld, source = 17 };
                SiteMap.Corners(c.x, c.z, c.yaw, c.w, c.d, cornerX, cornerZ);
                bool inBox = true;
                for (int q = 0; q < 4; q++) if (MathF.Abs(cornerX[q]) > mx || MathF.Abs(cornerZ[q] - Terrain.CZ) > mz) inBox = false;
                if (!inBox) continue;
                SiteMap.RectCells(c.x, c.z, c.yaw, c.w, c.d, 0.05f, cells);
                if (cells.Count == 0) continue;
                float h = 0f, sl = 0f; bool bad = false;
                foreach (int cell in cells)
                {
                    if (map.Water(cell) || map.pond[cell] || map.NoBuild(cell) || map.Rock(cell) || map.lot[cell] != 0 || map.CommonsAt(cell) || map.YardAt(cell)) { bad = true; break; }
                    h += map.height[cell]; sl += map.slope[cell];
                }
                if (bad) continue;
                var f = ForecourtOf(c);
                SiteMap.RectCells(f.x, f.z, f.yaw, f.w, f.d, 0f, cells);
                foreach (int cell in cells) if (map.Water(cell) || map.pond[cell] || map.lot[cell] != 0 || map.CommonsAt(cell) || map.YardAt(cell)) { bad = true; break; }
                if (bad) continue;
                // the far side of the green as the box is seen (the game's camera sits at the front, yaw 28), then the high side
                float far = MathF.Cos(a) * ViewSin + MathF.Sin(a) * ViewCos;
                float score = 2f * far + h / Math.Max(1, cells.Count) - 0.5f * sl / Math.Max(1, cells.Count);
                if (score > bestScore) { bestScore = score; best = c; }
            }
            if (best == null) return;
            st.churchGround = SettleState.ChurchGroundKept;
            st.cgX = best.x; st.cgZ = best.z; st.cgYaw = best.yaw; st.cgW = best.w; st.cgD = best.d;
        }

        /// <summary>#1057: the room kept for the market hall: the hall's spot and the stalls' ground before it, till the hall stands (then
        /// the plaza lot keeps the stalls' ground).</summary>
        public Candidate MarketGround => w.State.mgKept ? new Candidate { x = w.State.mgX, z = w.State.mgZ, yaw = w.State.mgYaw, w = w.State.mgW, d = w.State.mgD, source = 19 } : null;
        public Candidate MarketStallGround => StallStrip(MarketGround);

        /// <summary>#1057: the ground between a hall spot's door and the green's rim (its stalls' square).</summary>
        Candidate StallStrip(Candidate g)
        {
            {
                if (g == null) return null;
                float r = g.yaw * (MathF.PI / 180f), fx = -MathF.Sin(r), fz = -MathF.Cos(r);
                float len = Terrain.Dist(g.x, g.z, w.Map.greenX, w.Map.greenZ) - g.d / 2f - SiteMap.GreenR;
                if (len < 0.05f) return null;
                float m = g.d / 2f + len / 2f;
                return new Candidate { x = g.x + fx * m, z = g.z + fz * m, yaw = g.yaw, w = Encyclopedia.PlazaW, d = len };
            }
        }
        /// <summary>#1057: the room kept for the church (and its forecourt) is given up by a family's yard and the commons there (as the
        /// #979 kept ground was: they give way to the church).</summary>
        void GiveUpYardAndCommons(Candidate c)
        {
            foreach (var r in new[] { c, ForecourtOf(c) })
            {
                SiteMap.RectCells(r.x, r.z, r.yaw, r.w, r.d, 0.02f, cells);
                foreach (int k in cells) { w.Map.Set(k, SiteMap.FYard, false); w.Map.Set(k, SiteMap.FCommons, false); }
            }
        }

        /// <summary>#1057: is this the church on its kept ground, or the hall on its kept room?</summary>
        public bool OnOwnRoom(LotKind kind, float x, float z, float yaw, float lw, float ld)
        {
            Candidate g = kind == LotKind.Church && w.Church() == null ? ChurchGround
                        : kind == LotKind.Market && !w.Has(LotKind.Market) ? MarketGround : null;
            return g != null && SiteMap.RectGap(g.x, g.z, g.yaw, g.w, g.d, x, z, yaw, lw, ld) < 0f;
        }

        bool MarketRoom(LotKind kind, Candidate c)
        {
            if (!w.State.mgKept || kind == LotKind.Market || kind == LotKind.Plaza) return false;
            bool hall = false; foreach (var o in w.Lots) if (!o.retired && o.kind == LotKind.Market) hall = true;
            if (!hall && MarketGround is { } g && SiteMap.RectGap(g.x, g.z, g.yaw, g.w, g.d, c.x, c.z, c.yaw, c.w, c.d) < Gap) return true;
            if (!w.Has(LotKind.Plaza) && MarketStallGround is { } f && SiteMap.RectGap(f.x, f.z, f.yaw, f.w, f.d, c.x, c.z, c.yaw, c.w, c.d) < Gap) return true;
            return false;
        }

        /// <summary>#1057: as <see cref="KeepChurchRoomIfScarce"/>, for the market hall and its stalls' ground.</summary>
        void KeepMarketRoomIfScarce(bool now)
        {
            if (w.State.mgKept || w.Era < Era.Village) return;
            foreach (var o in w.Lots) if (!o.retired && o.kind == LotKind.Market) return;
            var spec = Encyclopedia.Of(LotKind.Market);
            var site = new Lot { kind = LotKind.Market, w = 0.58f, d = 0.44f };
            roomTmp.Clear();
            var gen = new List<Candidate>();
            MarketRimCandidates(site.w, site.d, gen);
            Candidate best = null; int free = 0; float lastA = -99f;
            var valid = new List<Candidate>();
            foreach (var c in gen)
            {
                if (c.lane > 0.7f) continue;
                Evaluate(site, spec, null, c, reach);
                if (!c.valid) continue;
                valid.Add(c);
                float a = MathF.Atan2(c.z - w.Map.greenZ, c.x - w.Map.greenX);
                if (MathF.Abs(a - lastA) > 0.35f) { free++; lastA = a; }
                if (best == null || c.score > best.score) best = c;
            }
            if (DebugChurch != null && free != lastMarketFree) { lastMarketFree = free; DebugChurch($"market rim room: {free} spots, year {w.Month / 12f:0.0}"); }
            if (best == null || free > MarketRoomLeft && !now) return;
            var st = w.State;
            if (Rim && w.Church() == null)
            {   // the church's room is still to keep: the best hall spot that leaves the church one (a short lane's end at worst)
                valid.Sort((a, b) => b.score.CompareTo(a.score));
                Candidate leaving = null;
                foreach (var c in valid)
                {
                    st.mgKept = true; st.mgX = c.x; st.mgZ = c.z; st.mgYaw = c.yaw; st.mgW = c.w; st.mgD = c.d;
                    bool leaves = ChurchRoom(out _, 1.0f) > 0;
                    st.mgKept = false;
                    if (leaves) { leaving = c; break; }
                }
                if (leaving != null) best = leaving;
                else if (ChurchRoom(out var cr, 0.45f) > 0 || ChurchRoom(out cr, 1.0f) > 0)
                {   // every hall spot would take the church's last room: when a hall spot is left with the church's room kept, the church's is
                    // kept first and the hall takes that one; else the hall's first (the church may go the old way)
                    var (g0, x0, z0, y0, w0, d0) = (st.churchGround, st.cgX, st.cgZ, st.cgYaw, st.cgW, st.cgD);
                    st.churchGround = SettleState.ChurchGroundKept; st.cgX = cr.x; st.cgZ = cr.z; st.cgYaw = cr.yaw; st.cgW = cr.w; st.cgD = cr.d;
                    Candidate after = null;
                    foreach (var c in valid)
                    {
                        Evaluate(site, spec, null, c, reach);
                        if (c.valid && (after == null || c.score > after.score)) after = c;
                    }
                    (st.churchGround, st.cgX, st.cgZ, st.cgYaw, st.cgW, st.cgD) = (g0, x0, z0, y0, w0, d0);
                    if (after != null)
                    {
                        KeepChurchRoomIfScarce(true);
                        best = after;
                        DebugChurch?.Invoke($"market room after the church's at ({best.x:0.00},{best.z:0.00})");
                    }
                }
            }
            st.mgKept = true; st.mgX = best.x; st.mgZ = best.z; st.mgYaw = best.yaw; st.mgW = best.w; st.mgD = best.d;
            DebugChurch?.Invoke($"market room kept at ({best.x:0.00},{best.z:0.00}), {free} rim spots left, year {w.Month / 12f:0.0}");
        }

        void MarketRimCandidates(float lw, float ld, List<Candidate> into)
        {
            var map = w.Map;
            for (int k = 0; k < 60; k++)
            {
                float a = k * 6f * (MathF.PI / 180f);
                foreach (float depth in MarketDepths)
                {
                    float rr = SiteMap.GreenR + depth + 0.07f + ld / 2f;
                    into.Add(new Candidate { x = map.greenX + MathF.Cos(a) * rr, z = map.greenZ + MathF.Sin(a) * rr, yaw = 90f - a * (180f / MathF.PI), w = lw, d = ld, source = 19, lane = depth });
                }
            }
        }

        /// <summary>#1057 [est]: once homes leave this few spots on the green's rim with room for a church, the village keeps one.</summary>
        public const int RimRoomLeft = 3;
        /// <summary>#1057 [est]: the hall needs its stalls' ground too, so its room is kept sooner.</summary>
        public const int MarketRoomLeft = 5;
        int lastMarketFree = -1;
        readonly List<Candidate> roomTmp = new List<Candidate>();

        /// <summary>#1057: nothing is held for the church from the founding; but when the village has filled its green's rim so far that
        /// only <see cref="RimRoomLeft"/> spots with room for a church are left, it keeps the best of them (it stays part of the green till
        /// the church comes: <see cref="GrowingGreen"/> takes it in).</summary>
        /// <summary>#1057: after any lot is laid (by any placer): keep room for the church and the hall if the rim is running out.</summary>
        public void AfterLot(LotKind kind)
        {
            if (!GrowingCentre || w.Era < Era.Village) return;
            bool church = Rim && kind != LotKind.Church && w.Church() == null, market = !w.State.mgKept && kind != LotKind.Market && !w.Has(LotKind.Market);
            if (!church && !market) return;
            w.Net.Network(network, netMark);
            Array.Copy(w.Net.Flow(network), reach, SiteMap.N);
            if (market) KeepMarketRoomIfScarce(false);
            if (church && ChurchRoomScarce() && !w.State.mgKept && !w.Has(LotKind.Market)) KeepMarketRoomIfScarce(true); // the hall's room first, or the church's may take it all
            if (church) KeepChurchRoomIfScarce(w.State.mgKept); // the village keeps room for both at once (the hall's room may leave none later)
        }

        bool ChurchRoomScarce() => ChurchRoom(out _, 0.45f) <= RimRoomLeft;

        void KeepChurchRoomIfScarce(bool now)
        {
            if (w.Church() != null || w.Era < Era.Village) return;
            int free = ChurchRoom(out var best, 0.45f);
            if (best == null && now) free = ChurchRoom(out best, 1.0f); // no rim spot left: the end of a short lane
            if (best == null || free > RimRoomLeft && !now) return;
            var st = w.State;
            st.churchGround = SettleState.ChurchGroundKept;
            st.cgX = best.x; st.cgZ = best.z; st.cgYaw = best.yaw; st.cgW = best.w; st.cgD = best.d;
            GiveUpYardAndCommons(best);
            DebugChurch?.Invoke($"church room kept at ({best.x:0.00},{best.z:0.00}), {free} rim spots left, year {w.Month / 12f:0.0}");
        }

        int ChurchRoom(out Candidate best, float maxLane)
        {
            var spec = Encyclopedia.Of(LotKind.Church);
            var site = new Lot { kind = LotKind.Church, w = Encyclopedia.ChurchLotW1, d = Encyclopedia.ChurchLotD1 };
            roomTmp.Clear();
            ChurchByGreenCandidates(site.w, site.d, roomTmp);
            best = null; int free = 0; float lastA = -99f;
            foreach (var c in roomTmp)
            {
                if (c.lane > maxLane) continue; // the rim itself (or a short lane, when nothing else is left)
                Evaluate(site, spec, null, c, reach);
                if (!c.valid) continue; // room is kept on open ground only (a family's yard and the commons stay theirs)
                float a = MathF.Atan2(c.z - w.Map.greenZ, c.x - w.Map.greenX);
                if (MathF.Abs(a - lastA) > 0.35f) { free++; lastA = a; } // spots a church-width apart count once
                if (best == null || c.score > best.score) best = c;
            }
            return free;
        }

        /// <summary>#979: the forecourt in front of a church spot (the church square's lot): from its door onto the green's rim, <see cref="ForecourtHalfW"/> each side.</summary>
        Candidate ForecourtOf(Candidate c)
        {
            float r = c.yaw * (MathF.PI / 180f);
            float fx = -MathF.Sin(r), fz = -MathF.Cos(r);
            float dx = c.x + fx * (c.d / 2f + ChurchSquareGap), dz = c.z + fz * (c.d / 2f + ChurchSquareGap); // the church square's own gap from the church
            // it runs onto the green's rim (as the church square may, ChurchSquareGreenRim), so the two read as one open space
            float reach = SiteMap.GreenR - ChurchSquareGreenRim;
            float rx = w.Map.greenX - fx * reach, rz = w.Map.greenZ - fz * reach;
            float len = MathF.Sqrt((rx - dx) * (rx - dx) + (rz - dz) * (rz - dz));
            return new Candidate { x = (dx + rx) / 2f, z = (dz + rz) / 2f, yaw = c.yaw, w = 2f * ForecourtHalfW, d = len };
        }

        /// <summary>#979: a lot (not the church) that would take the kept church ground (until the church stands) or its forecourt (always).</summary>
        string OnChurchGround(LotKind kind, Candidate c) => MarketRoom(kind, c) ? "market ground" : OnChurchGroundOnly(kind, c);

        string OnChurchGroundOnly(LotKind kind, Candidate c)
        {
            if (kind == LotKind.Church || kind == LotKind.ChurchSquare || !ByGreen) return null;
            var g = ChurchGround;
            if (g != null && w.Church() == null && SiteMap.RectGap(g.x, g.z, g.yaw, g.w, g.d, c.x, c.z, c.yaw, c.w, c.d) < Gap) return "church ground";
            // the forecourt until the church square is laid on it (then that lot keeps it, and a square beside it may join it)
            if (w.ChurchSquare() == null && Forecourt is { } f && SiteMap.RectGap(f.x, f.z, f.yaw, f.w, f.d, c.x, c.z, c.yaw, c.w, c.d) < Gap) return "church ground";
            return null;
        }

        /// <summary>#979: the cell's middle lies on the kept church ground (the church's spot until it stands, its forecourt always): no yard
        /// or commons is laid there.</summary>
        public bool ChurchGroundCell(int c) =>
            (ByGreen || w.State.mgKept) && OnChurchGround(LotKind.Hut, new Candidate { x = SiteMap.CXc(c), z = SiteMap.CZc(c), yaw = 0f, w = 0.01f, d = 0.01f }) != null;

        /// <summary>#979: would a lot here take the kept church ground (every lot but the church, whichever placer it comes from)?</summary>
        public bool TakesChurchGround(LotKind kind, float x, float z, float yaw, float lw, float ld) =>
            OnChurchGround(kind, new Candidate { x = x, z = z, yaw = yaw, w = lw, d = ld }) != null;

        /// <summary>#979: the forecourt from the door to the green's rim is open ground (no lot, no water), a strip <see cref="ForecourtHalfW"/> each side.</summary>
        string ForecourtOpen(Candidate c) => ForecourtOpen(c, ForecourtHalfW);

        /// <summary>#1057: the strip from a door to the green's rim, <paramref name="halfW"/> each side, is open ground (no lot, no water).</summary>
        string ForecourtOpen(Candidate c, float halfW)
        {
            var map = w.Map;
            float r = c.yaw * (MathF.PI / 180f);
            float fx = -MathF.Sin(r), fz = -MathF.Cos(r);
            float dx0 = c.x + fx * (c.d / 2f + 0.02f), dz0 = c.z + fz * (c.d / 2f + 0.02f);
            for (float u = 0f; u < (Rim ? 1.8f : 1.2f); u += 0.04f) // #1057: a lane may run longer
            {
                float px = dx0 + fx * u, pz = dz0 + fz * u;
                if (Terrain.Dist(px, pz, map.greenX, map.greenZ) < SiteMap.GreenR - 0.05f) return null;
                for (float v = -halfW; v <= halfW + 1e-4f; v += 0.1f)
                {
                    int cell = SiteMap.CellAt(px - fz * v, pz + fx * v);
                    if (cell < 0) return "forecourt glass";
                    if (map.lot[cell] != 0) return "forecourt lot";
                    if (map.Water(cell) || map.pond[cell]) return "forecourt water";
                }
            }
            return "forecourt far";
        }

        public bool Place(Lot site, Nudge nudge)
        {
            w.Net.Network(network, netMark);
            Array.Copy(w.Net.Flow(network), reach, SiteMap.N);
            var spec = Encyclopedia.Of(site.kind);
            cands.Clear();
            Generate(site, spec, nudge, cands);
            relaxed = false;
            foreach (var c in cands) Evaluate(site, spec, nudge, c, reach);
            order.Clear();
            for (int i = 0; i < cands.Count; i++) if (cands[i].valid) order.Add(i);
            if (order.Count == 0 && (spec.minGreenDist > 0f || spec.woodMargin > 0f))
            {   // #768/#769: nothing off the ring and clear of the wood: the lot may take either rather than wait
                relaxed = true;
                foreach (var c in cands) if (c.reject == "ring" || c.reject == "wood") { Evaluate(site, spec, nudge, c, reach); if (c.valid) order.Add(cands.IndexOf(c)); }
            }
            if (order.Count == 0 && site.kind == LotKind.Church && ByGreen)
            {   // #979: no room beside the green after all: this box's church goes the old way, with a square of its own
                if (Rim)
                {   // #1057: first the town's open ground itself: the church on the grown green's outer edge, its door to the middle
                    var map = w.Map; int first = cands.Count;
                    float gr = GrowingGreen.Reach(w.Era, w.GreenPop);
                    for (int k = 0; k < 60; k++)
                    {
                        float a = k * 6f * (MathF.PI / 180f);
                        for (float back = gr + 0.1f; back >= OnGreenMiddle + site.d + 0.07f; back -= 0.05f)
                        {   // its back at `back` from the middle, its door at back - d
                            float rr = back - site.d / 2f;
                            cands.Add(new Candidate { x = map.greenX + MathF.Cos(a) * rr, z = map.greenZ + MathF.Sin(a) * rr, yaw = 90f - a * (180f / MathF.PI), w = site.w, d = site.d, source = 17, lane = rr - SiteMap.GreenR });
                        }
                    }
                    onGreen = true;
                    for (int i = first; i < cands.Count; i++) { Evaluate(site, spec, nudge, cands[i], reach); if (cands[i].valid) { cands[i].score += Back(cands[i]); order.Add(i); } }
                    onGreen = false;
                    if (DebugChurch != null)
                    {
                        var t = new System.Collections.Generic.Dictionary<string, int>();
                        for (int i = first; i < cands.Count; i++) { var r = cands[i].reject ?? "ok"; t[r] = t.TryGetValue(r, out int n) ? n + 1 : 1; }
                        var sb = new System.Text.StringBuilder($"church on the green (reach {gr:0.00}):");
                        foreach (var kv in t) sb.Append($" {kv.Key} {kv.Value}");
                        DebugChurch(sb.ToString());
                    }
                    float Back(Candidate c) => 10f * Terrain.Dist(c.x, c.z, map.greenX, map.greenZ); // the farthest back: the most green left open
                }
            }
            if (order.Count == 0 && site.kind == LotKind.Church && ByGreen)
            {
                if (DebugChurch != null)
                {
                    var t = new System.Collections.Generic.Dictionary<string, int>();
                    foreach (var c in cands) { var r = c.reject ?? "ok"; t[r] = t.TryGetValue(r, out int n) ? n + 1 : 1; }
                    var sb = new System.Text.StringBuilder($"church: no rim spot ({site.w:0.00}x{site.d:0.00}):");
                    foreach (var kv in t) sb.Append($" {kv.Key} {kv.Value}");
                    var byKind = new System.Collections.Generic.Dictionary<string, int>(); // #1057 probe: which lots stand in the way
                    foreach (var c in cands)
                    {
                        if (c.reject != "lot") continue;
                        SiteMap.RectCells(c.x, c.z, c.yaw, c.w, c.d, 0f, cells);
                        foreach (int k in cells) if (w.Map.lot[k] != 0) { var o = w.LotById(w.Map.lot[k]); string kn = o == null ? "?" : o.kind.ToString(); byKind[kn] = byKind.TryGetValue(kn, out int m) ? m + 1 : 1; break; }
                    }
                    sb.Append(" | in the way:");
                    foreach (var kv in byKind) sb.Append($" {kv.Key} {kv.Value}");
                    DebugChurch(sb.ToString());
                }
                w.State.churchGround = SettleState.ChurchGroundNone;
                cands.Clear();
                Generate(site, spec, nudge, cands);
                foreach (var c in cands) Evaluate(site, spec, nudge, c, reach);
                for (int i = 0; i < cands.Count; i++) if (cands[i].valid) order.Add(i);
            }
            if (order.Count == 0 && site.kind == LotKind.Plaza && ByGreen && !plazaAnywhere)
            {   // #979: no spot against the green: the plaza goes where it went before
                plazaAnywhere = true;
                foreach (var c in cands) if (c.reject == "far from green") { Evaluate(site, spec, nudge, c, reach); if (c.valid) order.Add(cands.IndexOf(c)); }
                plazaAnywhere = false;
            }
            if ((site.kind == LotKind.Plaza || site.kind == LotKind.Church && Rim) && GrowingCentre && DebugChurch != null)
            {   // #1057 probe: why the hall's rim spots were refused
                var t = new System.Collections.Generic.Dictionary<string, int>();
                foreach (var c in cands) if (c.source == 19 || c.source == 17 || c.source == 20) { var r = c.reject ?? "ok"; t[r] = t.TryGetValue(r, out int n) ? n + 1 : 1; }
                var sb = new System.Text.StringBuilder($"{site.kind} rim:");
                foreach (var kv in t) sb.Append($" {kv.Key} {kv.Value}");
                DebugChurch(sb.ToString());
            }
            if (order.Count == 0 && site.kind == LotKind.Plaza && DebugChurch != null)
            {
                var t = new System.Collections.Generic.Dictionary<string, int>();
                foreach (var c in cands) { var r = c.reject ?? "?"; t[r] = t.TryGetValue(r, out int n) ? n + 1 : 1; }
                var sb = new System.Text.StringBuilder("plaza refused:");
                foreach (var kv in t) sb.Append($" {kv.Key} {kv.Value}");
                DebugChurch(sb.ToString());
            }
            if (order.Count == 0 && site.kind == LotKind.Church && !noSquare)
            {   // #861: nowhere has room for the church and its square: the church still goes up (its days fall back to the town square)
                noSquare = true;
                foreach (var c in cands) if (c.reject == "square") { Evaluate(site, spec, nudge, c, reach); if (c.valid) order.Add(cands.IndexOf(c)); }
                noSquare = false;
            }
            if (site.kind == LotKind.Church && ByGreen && cands.Count > 0 && cands[0].source == 18 && cands[0].valid) { order.Clear(); order.Add(0); } // #979: the kept ground first
            if (site.kind == LotKind.Market && GrowingCentre)
            {   // #1057: a spot on the green's rim (the kept room first) beats any other
                if (w.State.mgKept && cands.Count > 0 && cands[0].source == 19 && cands[0].valid) { order.Clear(); order.Add(0); }
                else if (w.State.mgKept && cands.Count > 0) DebugChurch?.Invoke($"kept market room: {cands[0].reject}");
                else if (order.Exists(i => cands[i].source == 19)) order.RemoveAll(i => cands[i].source != 19);
            }
            if (site.kind == LotKind.Church && ByGreen && DebugChurch != null && cands.Count > 0 && cands[0].source == 18) DebugChurch($"kept church ground: {cands[0].reject ?? "ok"}");
            if (site.kind == LotKind.Church && ByGreen && DebugChurch != null && cands.Count > 0) DebugChurch($"kept ground: {(cands[0].valid ? "ok" : cands[0].reject)}; ring valid {order.Count}");
            int seed = w.Seed, id = site.id;
            order.Sort((a, b) =>
            {
                int s = cands[b].score.CompareTo(cands[a].score);
                if (s != 0) return s;
                return Terrain.Hash3(seed, id, a).CompareTo(Terrain.Hash3(seed, id, b));
            });
            foreach (int i in order)
            {
                var c = cands[i];
                if (w.Claim(site, c.x, c.z, c.yaw, c.w, c.d, c.door, false)) // #862: no lot takes the green any more (shops face the plaza)
                {
                    if (GrowingCentre && site.kind == LotKind.Market)
                    {
                        if (c.source == 19)
                        {   // #1057: the hall on the rim keeps its stalls' ground till the stalls come
                            var st = w.State; st.mgKept = true; st.mgX = c.x; st.mgZ = c.z; st.mgYaw = c.yaw; st.mgW = c.w; st.mgD = c.d;
                        }
                        if (DebugChurch != null)
                        {
                            var t = new System.Collections.Generic.Dictionary<string, int>();
                            foreach (var q in cands) if (q.source == 19) { var rr = q.reject ?? "ok"; t[rr] = t.TryGetValue(rr, out int n) ? n + 1 : 1; }
                            var sb = new System.Text.StringBuilder($"hall built (source {c.source}, lane {c.lane:0.00}, kept room {w.State.mgKept}), year {w.Month / 12f:0.0}; rim spots:");
                            foreach (var kv in t) sb.Append($" {kv.Key} {kv.Value}");
                            DebugChurch(sb.ToString());
                        }
                    }
                    if ((relaxed || c.source == 18 || c.source == 17 && Rim) && spec.woodMargin > 0f)
                    {   // #769: no clear ground to be had: the trees round it are cleared as it is built
                        SiteMap.RectCells(c.x, c.z, c.yaw, c.w, c.d, spec.woodMargin, cells);
                        foreach (int k in cells) if (w.Map.Forest(k)) w.Map.Set(k, SiteMap.FForest, false);
                    }
                    return true;
                }
                c.valid = false; c.reject = "cut off";
            }
            return false;
        }

        // ---------------- candidates ----------------
        void Generate(Lot site, KindSpec spec, Nudge nudge, List<Candidate> into)
        {
            var map = w.Map;
            float lw = site.w, ld = site.d;
            if (site.kind == LotKind.Plaza)
            {
                PlazaCandidates(lw, ld, into);
                return;
            }
            if (site.kind == LotKind.ChurchSquare)
            {
                ChurchSquareCandidates(lw, ld, into);
                return;
            }
            if (site.kind == LotKind.Church && ByGreen)
            {
                var g = ChurchGround;
                if (g != null)
                {   // the kept ground: the church's own size, its door the same distance from the green
                    float r = g.yaw * (MathF.PI / 180f), back = (g.d - ld) / 2f;
                    into.Add(new Candidate { x = g.x + MathF.Sin(r) * back, z = g.z + MathF.Cos(r) * back, yaw = g.yaw, w = lw, d = ld, source = 18 });
                }
                ChurchByGreenCandidates(lw, ld, into);
                return;
            }
            if (site.kind == LotKind.Market && GrowingCentre && w.State.churchGround != SettleState.ChurchGroundUnchosen)
            {   // #1057: the hall on the green's rim, its door toward the green; the stalls stand between them (the usual spots stay as a fallback)
                if (MarketGround is { } g)
                {   // the kept room: the hall's own size, its front where the kept spot's front was (so its stalls' ground is the kept one)
                    float r = g.yaw * (MathF.PI / 180f), back = (g.d - ld) / 2f;
                    into.Add(new Candidate { x = g.x - MathF.Sin(r) * back, z = g.z - MathF.Cos(r) * back, yaw = g.yaw, w = lw, d = ld, source = 19, lane = 0f });
                }
                MarketRimCandidates(lw, ld, into);
            }
            if (site.kind == LotKind.DuckPen || site.kind == LotKind.FishPond)
            {
                PenCandidates(lw, ld, into);
                return;
            }
            if (site.kind == LotKind.Shop)
            {
                // Market stalls harden into shops (research 08 §1.2). #862 (B84.0): round the market plaza, facing it; the green's rim
                // is no longer offered (the square is the town's gathering place). The frontage below is the fallback.
                foreach (var o in w.Lots)
                {
                    if (o.retired || o.kind != LotKind.Plaza) continue;
                    float r0 = 0.5f * MathF.Sqrt(o.w * o.w + o.d * o.d) + ld / 2f + Gap;
                    for (int a = 0; a < 24; a++)
                        for (float r = r0 - 0.08f; r <= r0 + 0.17f; r += 0.08f)
                        {
                            float ang = a / 24f * MathF.PI * 2f;
                            into.Add(Facing(o.x + MathF.Cos(ang) * r, o.z + MathF.Sin(ang) * r, o.x, o.z, lw, ld, 5));
                        }
                }
            }

            // A: frontage along the network (both sides of every edge cell, at a setback, facing it).
            edge.Clear();
            foreach (int c in network)
            {
                int i = SiteMap.I(c), j = SiteMap.J(c);
                bool rim = false;
                for (int dj = -1; dj <= 1 && !rim; dj++)
                    for (int di = -1; di <= 1 && !rim; di++)
                    {
                        int ni = i + di, nj = j + dj;
                        if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                        int nc = SiteMap.Index(ni, nj);
                        if (!netMark[nc] && map.lot[nc] == 0 && !map.Water(nc)) rim = true;
                    }
                if (rim) edge.Add(c);
            }
            int stride = Math.Max(1, (edge.Count + MaxFrontageCells - 1) / MaxFrontageCells);
            for (int k = 0; k < edge.Count; k += stride)
            {
                int c = edge[k];
                Tangent(map, c, out float tx, out float tz);
                float px = SiteMap.CXc(c), pz = SiteMap.CZc(c);
                for (int s = -1; s <= 1; s += 2)
                {
                    float nx = -tz * s, nz = tx * s;
                    float off = Setback + ld / 2f;
                    float cx = px + nx * off, cz = pz + nz * off;
                    float yaw = MathF.Atan2(nx, nz) * (180f / MathF.PI) + (Terrain.Hash3(w.Seed, site.id, c * 2 + s) - 0.5f) * 6f;
                    into.Add(new Candidate { x = cx, z = cz, yaw = yaw, w = lw, d = ld, source = 0 });
                }
            }

            // B: out on rays from the green (fields, mills, landmarks), facing the green.
            if (spec.edgeCandidates)
                for (int a = 0; a < 32; a++)
                    for (float r = 1.0f; r <= 2.9f; r += 0.3f)
                    {
                        float ang = (a + 0.5f * ((int)(r * 10) % 2)) / 32f * MathF.PI * 2f;
                        float x = map.greenX + MathF.Cos(ang) * r, z = map.greenZ + MathF.Sin(ang) * r;
                        into.Add(Facing(x, z, map.greenX, map.greenZ, lw, ld, 1));
                    }

            // F (#768): fields and orchards also try the good ground itself: fertile, free cells, facing the nearest path, so the
            // score (fertility, damp, access, rows) picks among them instead of only among the spots the paths and rays offer.
            if (spec.w[(int)Term.Fertility] >= 1f && site.kind != LotKind.Shop)
                for (int c = 0; c < SiteMap.N; c += 3)
                {
                    int i = SiteMap.I(c), j = SiteMap.J(c);
                    if ((i + j) % 2 != 0) continue;
                    if (map.Water(c) || map.lot[c] != 0 || map.Green(c) || map.Fertility(c, w.Month, w.Nudges) < 0.5f) continue;
                    float x = SiteMap.CXc(c), z = SiteMap.CZc(c);
                    if (Terrain.Dist(x, z, map.greenX, map.greenZ) < FarmGroundFrom) continue; // the families' yards keep the ground round the green
                    int near = NearestNetwork(x, z);
                    float tx = near >= 0 ? SiteMap.CXc(near) : map.greenX, tz = near >= 0 ? SiteMap.CZc(near) : map.greenZ;
                    into.Add(Facing(x, z, tx, tz, lw, ld, 7));
                }

            // R: strip fields side by side, fronts in line.
            if (spec.rows)
                foreach (var o in w.Lots)
                {
                    if (o.retired || o.kind != site.kind) continue;
                    o.Front(out float fx, out float fz);
                    float rx = -fz, rz = fx;
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float side = o.w / 2f + Gap + 0.02f + lw / 2f;
                        float back = (ld - o.d) / 2f;
                        float yaw = o.yaw + (Terrain.Hash3(w.Seed, site.id, o.id * 2 + s) - 0.5f) * 8f;
                        into.Add(new Candidate { x = o.x + rx * side * s - fx * back, z = o.z + rz * side * s - fz * back, yaw = yaw, w = lw, d = ld, source = 9 });
                    }
                }

            // C: backland behind existing homes (Town infill).
            if (spec.backland && w.Era == Era.Town)
                foreach (var o in w.Lots)
                {
                    if (o.retired || !Encyclopedia.IsHome(o.kind)) continue;
                    o.Front(out float fx, out float fz);
                    float off = o.d / 2f + Gap + 0.04f + ld / 2f;
                    into.Add(new Candidate { x = o.x - fx * off, z = o.z - fz * off, yaw = o.yaw, w = lw, d = ld, source = 2 });
                    float side = o.w / 2f + Gap + 0.04f + lw / 2f;
                    float rx = -fz, rz = fx;
                    into.Add(new Candidate { x = o.x - fx * off * 0.6f + rx * side, z = o.z - fz * off * 0.6f + rz * side, yaw = o.yaw, w = lw, d = ld, source = 2 });
                }

            // D: the water's edge, back to the water.
            if (spec.needsWater || site.kind == LotKind.Dyer || site.kind == LotKind.Kiln)
                for (int c = 0; c < SiteMap.N; c += 2)
                {
                    if (map.Water(c) || map.lot[c] != 0) continue;
                    int i = SiteMap.I(c), j = SiteMap.J(c);
                    float ax = 0, az = 0;
                    for (int dj = -1; dj <= 1; dj++)
                        for (int di = -1; di <= 1; di++)
                        {
                            int ni = i + di, nj = j + dj;
                            if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                            if (map.Water(SiteMap.Index(ni, nj))) { ax -= di; az -= dj; }
                        }
                    float len = MathF.Sqrt(ax * ax + az * az);
                    if (len < 0.5f) continue;
                    ax /= len; az /= len; // away from the water
                    float cx = SiteMap.CXc(c) + ax * (ld / 2f + 0.01f), cz = SiteMap.CZc(c) + az * (ld / 2f + 0.01f);
                    into.Add(new Candidate { x = cx, z = cz, yaw = MathF.Atan2(-ax, -az) * (180f / MathF.PI), w = lw, d = ld, source = 3 });
                }

            // E: round the Keeper's shaping, facing the nearest network cell (an answer may take a smaller lot so it
            // fits where the land was shaped).
            if (nudge != null)
                for (int size = 0; size < 2; size++)
                {
                    float sw = size == 0 ? lw : lw * 0.85f, sd = size == 0 ? ld : ld * 0.7f;
                    for (int a = 0; a < 16; a++)
                        for (float r = 0.15f; r <= 1.06f; r += 0.15f)
                        {
                            float ang = (a + (size * 0.5f)) / 16f * MathF.PI * 2f;
                            float x = nudge.x + MathF.Cos(ang) * r, z = nudge.z + MathF.Sin(ang) * r;
                            int near = NearestNetwork(x, z);
                            float tx = near >= 0 ? SiteMap.CXc(near) : map.greenX, tz = near >= 0 ? SiteMap.CZc(near) : map.greenZ;
                            var cand = Facing(x, z, tx, tz, sw, sd, 4);
                            into.Add(cand);
                            for (int q = 1; q < 4; q++)
                                into.Add(new Candidate { x = x, z = z, yaw = cand.yaw + 90f * q, w = sw, d = sd, source = 4 });
                        }
                }
        }

        /// <summary>#862 (B84.0): spots for the market plaza: beside each standing market hall (its front in line with the hall's, so the
        /// hall is one side of it), in front of it to either side, and on rings round its door facing it; only those whose centre lies
        /// <see cref="Encyclopedia.PlazaGreenMin"/>–<see cref="Encyclopedia.PlazaGreenMax"/> from the green's middle.</summary>
        void PlazaCandidates(float lw, float ld, List<Candidate> into)
        {
            var map = w.Map;
            float hallDg = 0f;
            void Add(Candidate c)
            {
                // on the hall's far side from the green (2026-12-01: on its near side it took the ground the festival's tables and a church
                // by the green want), within the band
                float dg = Terrain.Dist(c.x, c.z, map.greenX, map.greenZ);
                // #979: a box that keeps its church's ground beside the green needs no such guard (that ground is kept), and the plaza is
                // wanted against the green: either side of the hall
                float min = ByGreen ? Encyclopedia.PlazaGreenMin : Math.Max(Encyclopedia.PlazaGreenMin, hallDg + PlazaBeyondHall);
                if (dg >= min && dg <= Encyclopedia.PlazaGreenMax) into.Add(c);
            }
            if (GrowingCentre)
                foreach (var m in w.Lots)
                {   // #1057: the ground between a hall that faces the green and the green's rim, the hall's front its one side
                    if (m.retired || m.kind != LotKind.Market) continue;
                    m.Front(out float hx, out float hz);
                    float tx = map.greenX - m.doorX, tz = map.greenZ - m.doorZ, tl = MathF.Sqrt(tx * tx + tz * tz);
                    if (tl < 1e-3f || (hx * tx + hz * tz) / tl < 0.9f) { DebugChurch?.Invoke($"plaza: the hall faces away ({(hx * tx + hz * tz) / Math.Max(tl, 1e-3f):0.00})"); continue; } // not facing the green
                    const float d0 = 0.02f; // the plaza's gap from the hall's front
                    float len = Terrain.Dist(m.x, m.z, map.greenX, map.greenZ) - m.d / 2f - d0 - SiteMap.GreenR - 0.02f;
                    if (len < 0.25f) { DebugChurch?.Invoke($"plaza: no ground before the hall ({len:0.00})"); continue; }
                    for (float wd = lw; wd >= lw * PlazaSmall - 1e-3f; wd -= 0.06f)
                    {
                        float cx = m.x + hx * (m.d / 2f + d0 + len / 2f), cz = m.z + hz * (m.d / 2f + d0 + len / 2f);
                        into.Add(new Candidate { x = cx, z = cz, yaw = m.yaw, w = wd, d = len, source = 20 }); // touches the green: no band
                    }
                }
            foreach (var m in w.Lots)
            {
                if (m.retired || m.kind != LotKind.Market) continue;
                hallDg = Terrain.Dist(m.x, m.z, map.greenX, map.greenZ);
                m.Front(out float fx, out float fz);
                float rx = -fz, rz = fx;
                for (int s = -1; s <= 1; s += 2)
                {
                    // beside: fronts in line, the hall's side wall the plaza's side
                    float side = m.w / 2f + Gap + lw / 2f;
                    for (float back = -0.1f; back <= 0.101f; back += 0.05f)
                    {
                        float bx = m.x + rx * side * s - fx * ((ld - m.d) / 2f + back), bz = m.z + rz * side * s - fz * ((ld - m.d) / 2f + back);
                        Add(new Candidate { x = bx, z = bz, yaw = m.yaw, w = lw, d = ld, source = 12 });
                        // turned a quarter: its open side toward the hall's front path
                        Add(new Candidate { x = bx, z = bz, yaw = m.yaw + 90f * s, w = ld, d = lw, source = 12 });
                    }
                    // in front, off to one side of the door's path, facing across it
                    for (float o = 0.35f; o <= 0.75f; o += 0.1f)
                    {
                        float cx = m.doorX + rx * s * o + fx * (ld / 2f + 0.05f), cz = m.doorZ + rz * s * o + fz * (ld / 2f + 0.05f);
                        var c = Facing(cx, cz, m.doorX, m.doorZ, lw, ld, 12);
                        Add(c);
                    }
                }
                // #979: a box with its church by the green: a ring against the green's rim, facing the green (the owner's "a new part of the
                // plaza joining the green"); the hall's own spots still count
                if (ByGreen)
                    for (int a = 0; a < 36; a++)
                        for (float gap = 0.06f; gap <= 0.3f; gap += 0.08f)
                        {
                            float ang = a / 36f * MathF.PI * 2f, r = SiteMap.GreenR + gap + ld / 2f;
                            var c = Facing(map.greenX + MathF.Cos(ang) * r, map.greenZ + MathF.Sin(ang) * r, map.greenX, map.greenZ, lw, ld, 12);
                            float dg = Terrain.Dist(c.x, c.z, map.greenX, map.greenZ);
                            if (dg <= Encyclopedia.PlazaGreenMax) into.Add(c);
                        }
                // rings round the door, facing it
                for (int a = 0; a < 24; a++)
                    for (float r = 0.5f; r <= 1.0f; r += 0.1f)
                    {
                        float ang = a / 24f * MathF.PI * 2f;
                        Add(Facing(m.doorX + MathF.Cos(ang) * r, m.doorZ + MathF.Sin(ang) * r, m.doorX, m.doorZ, lw, ld, 12));
                    }
                // a grown town is full round its hall: any free ground near it, its open side to the nearest way, at full size or a
                // little smaller (B84.0 "about 0.7 x 0.6"), the score keeps it close to the hall
                for (float gz = -PlazaSearch; gz <= PlazaSearch + 1e-3f; gz += 0.1f)
                    for (float gx = -PlazaSearch; gx <= PlazaSearch + 1e-3f; gx += 0.1f)
                    {
                        if (gx * gx + gz * gz > PlazaSearch * PlazaSearch) continue;
                        float x = m.doorX + gx, z = m.doorZ + gz;
                        float dg = Terrain.Dist(x, z, map.greenX, map.greenZ);
                        if (dg < Encyclopedia.PlazaGreenMin || dg > Encyclopedia.PlazaGreenMax) continue;
                        int near = NearestNetwork(x, z);
                        float tx = near >= 0 ? SiteMap.CXc(near) : m.doorX, tz = near >= 0 ? SiteMap.CZc(near) : m.doorZ;
                        for (int size = 0; size < 2; size++)
                        {
                            float sw = size == 0 ? lw : lw * PlazaSmall, sd = size == 0 ? ld : ld * PlazaSmall;
                            // squared with the hall (a tidy square beside it, not a diamond across the lane), its open side toward the way
                            float face = Placer.FacingYaw(x, z, tx, tz);
                            for (int q = 0; q < 4; q++)
                            {
                                float yaw = m.yaw + 90f * q;
                                if (MathF.Abs(MathF.IEEERemainder(yaw - face, 360f)) > 45.01f) continue;
                                Add(new Candidate { x = x, z = z, yaw = yaw, w = sw, d = sd, source = 12 });
                            }
                        }
                    }
            }
        }

        /// <summary>#861 (B83.0): the church square goes in front of the church's door, squared with it: full size first, then a little to
        /// either side, then shallower and narrower (an old save's church, where the ground in front is only partly free).</summary>
        void ChurchSquareCandidates(float lw, float ld, List<Candidate> into)
        {
            foreach (var ch in w.Lots)
            {
                if (ch.retired || ch.kind != LotKind.Church) continue;
                ch.Front(out float fx, out float fz);
                float rx = -fz, rz = fx;
                foreach (float k in OldSaveScales)
                    foreach (float side in SquareSides)
                    {
                        float sw = lw * k, sd = ld * k;
                        ChurchSquareRect(ch.x, ch.z, ch.yaw, ch.d, sw, sd, out float cx, out float cz);
                        into.Add(new Candidate { x = cx + rx * side, z = cz + rz * side, yaw = ch.yaw, w = sw, d = sd, source = 13 });
                    }
            }
        }

        /// <summary>#861: the gap between the church's front and its square [est].</summary>
        public const float ChurchSquareGap = 0.02f;

        /// <summary>#861: the centre of the church square in front of a church at (x, z, yaw) of depth <paramref name="churchD"/>.</summary>
        public static void ChurchSquareRect(float x, float z, float yaw, float churchD, float sw, float sd, out float cx, out float cz)
        {
            float r = yaw * (MathF.PI / 180f), fx = -MathF.Sin(r), fz = -MathF.Cos(r);
            float o = churchD / 2f + ChurchSquareGap + sd / 2f;
            cx = x + fx * o; cz = z + fz * o;
        }

        /// <summary>#861 (B83.0): would the church square fit in front of a church candidate? Null if so, else why not (the land as for a
        /// lot, but paths may run under it and it may take the green's rim, not its middle).</summary>
        string ChurchSquareFits(Candidate c, int[] reachField)
        {
            string why = null;
            float r = c.yaw * (MathF.PI / 180f), rx = MathF.Cos(r), rz = -MathF.Sin(r); // across the front
            foreach (float k in SquareScales)
                foreach (float side in SquareSides)
                {
                    float sw = Encyclopedia.ChurchSquareW * k, sd = Encyclopedia.ChurchSquareD * k;
                    ChurchSquareRect(c.x, c.z, c.yaw, c.d, sw, sd, out float qx, out float qz);
                    var probe = new Candidate { x = qx + rx * side, z = qz + rz * side, yaw = c.yaw, w = sw, d = sd };
                    why = SquareLand(probe, Encyclopedia.Of(LotKind.ChurchSquare), reachField, true);
                    if (why == null) return null;
                }
            return why;
        }

        /// <summary>#861 [est]: the church square's sizes tried (a share of the full 1.1 x 0.9 u; the smallest still holds the dance ring and
        /// a table of 8 boards) and its offsets across the church's front (the door stays on it).</summary>
        static readonly float[] SquareScales = { 1f, 0.9f, 0.8f }, OldSaveScales = { 1f, 0.9f, 0.8f, 0.7f }, SquareSides = { 0f, -0.08f, 0.08f, -0.16f, 0.16f, -0.24f, 0.24f };

        /// <summary>#861: the land test of a church square at <paramref name="c"/>; sets its door (the cell past its front edge).</summary>
        string SquareLand(Candidate c, KindSpec spec, int[] reachField, bool withChurch)
        {
            var map = w.Map;
            const float mx = Terrain.HX - Terrain.GlassMargin, mz = Terrain.HZ - Terrain.GlassMargin;
            var cx = cornerX; var cz = cornerZ;
            SiteMap.Corners(c.x, c.z, c.yaw, c.w, c.d, cx, cz);
            for (int k = 0; k < 4; k++) if (MathF.Abs(cx[k]) > mx || MathF.Abs(cz[k] - Terrain.CZ) > mz) return "glass";
            var sq = squareCells; sq.Clear();
            SiteMap.RectCells(c.x, c.z, c.yaw, c.w, c.d, 0f, sq);
            if (sq.Count == 0) return "tiny";
            float slope = 0f;
            foreach (int k in sq)
            {
                if (map.Water(k) || map.pond[k]) return "water";
                if (map.NoBuild(k)) return "flood";
                if (map.CommonsAt(k) || map.YardAt(k)) return "commons"; // a family's reserved ring may give way (its homes go round)
                if (map.lot[k] != 0) return "lot";
                if (map.Rock(k)) return "rock";
                if (Terrain.Dist(SiteMap.CXc(k), SiteMap.CZc(k), map.greenX, map.greenZ) < SiteMap.GreenR - ChurchSquareGreenRim) return "green";
                slope += map.slope[k];
            }
            if (slope / sq.Count > spec.maxSlope) return "slope";
            // #861 step 2b: a square may lie on the town centre (it joins it), so no centre test here
            foreach (var o in w.Lots)
            {
                if (o.open || o.retired) continue;
                float dx = o.x - c.x, dz = o.z - c.z, rr = 0.5f * (MathF.Sqrt(o.w * o.w + o.d * o.d) + MathF.Sqrt(c.w * c.w + c.d * c.d)) + Gap;
                if (dx * dx + dz * dz > rr * rr) continue;
                if (SiteMap.RectGap(o.x, o.z, o.yaw, o.w, o.d, c.x, c.z, c.yaw, c.w, c.d) < 0.01f) return "overlap";
            }
            float r = c.yaw * (MathF.PI / 180f);
            float fx = -MathF.Sin(r), fz = -MathF.Cos(r);
            int door = SiteMap.CellAt(c.x + fx * (c.d / 2f + 0.07f), c.z + fz * (c.d / 2f + 0.07f));
            if (door < 0 || map.pond[door] || map.lot[door] != 0) return "door";
            if (reachField != null && reachField[door] >= PathNet.Inf) return "no way";
            c.door = door;
            return null;
        }

        /// <summary>#861 [est]: the church square may take this much of the green's rim (never its middle, the town's square).</summary>
        public const float ChurchSquareGreenRim = 0.12f;

        /// <summary>#431 (B18): spots for the duck pen and the fish pond: on the shore's rim, the first dry cells above the flood line next to
        /// the ground the water can reach (or next to the water itself: the pond with the ecology off, a canal), pushed back from the rim by
        /// 0 to 0.1 u. Each spot twice: its front (the pen's gate, the pool's cut) toward the water (source 14, preferred: the ducks waddle
        /// straight out) and toward the land (source 15; 13 is #861's church square). Check keeps every cell off the flood line ("flood") and the water.</summary>
        void PenCandidates(float lw, float ld, List<Candidate> into)
        {
            var map = w.Map;
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (Shore(map, c) || map.lot[c] != 0) continue;
                int i = SiteMap.I(c), j = SiteMap.J(c);
                float ax = 0, az = 0;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int ni = i + di, nj = j + dj;
                        if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                        if (Shore(map, SiteMap.Index(ni, nj))) { ax -= di; az -= dj; }
                    }
                float len = MathF.Sqrt(ax * ax + az * az);
                if (len < 0.5f) continue;
                ax /= len; az /= len; // away from the water
                for (float back = 0f; back <= 0.101f; back += 0.05f)
                {
                    float cx = SiteMap.CXc(c) + ax * (ld / 2f - 0.04f + back), cz = SiteMap.CZc(c) + az * (ld / 2f - 0.04f + back);
                    into.Add(new Candidate { x = cx, z = cz, yaw = MathF.Atan2(ax, az) * (180f / MathF.PI), w = lw, d = ld, source = 14 });
                    into.Add(new Candidate { x = cx, z = cz, yaw = MathF.Atan2(-ax, -az) * (180f / MathF.PI), w = lw, d = ld, source = 15 });
                }
            }
        }

        /// <summary>#431: ground the water has or can reach: water (the pond, a canal) or below the ecology's flood line (not the thicket's
        /// reserve, which is no shore).</summary>
        static bool Shore(SiteMap map, int c) => map.Water(c) || (map.noBuild != null && map.noBuild[c]);

        /// <summary>#431 [est]: a pen whose gate faces the water scores this much more than one whose gate faces the land.</summary>
        public const float PenGateToWater = 0.5f;

        /// <summary>#862 [est]: how far from the hall's door the plaza looks for free ground, and the smaller plaza's share of the full size.</summary>
        public const float PlazaSearch = 1.4f, PlazaSmall = 0.85f;
        /// <summary>#862 [est]: the plaza's centre keeps at least this much farther from the green's middle than the hall's.</summary>
        public const float PlazaBeyondHall = 0.15f;

        int NearestNetwork(float x, float z)
        {
            int best = -1; float bd = float.MaxValue;
            foreach (int c in network)
            {
                float dx = SiteMap.CXc(c) - x, dz = SiteMap.CZc(c) - z, d = dx * dx + dz * dz;
                if (d < bd) { bd = d; best = c; }
            }
            return best;
        }

        /// <summary>A candidate at (x, z) whose front faces (tx, tz).</summary>
        public static Candidate Facing(float x, float z, float tx, float tz, float w, float d, byte source)
        {
            float fx = tx - x, fz = tz - z;
            float yaw = MathF.Atan2(-fx, -fz) * (180f / MathF.PI);
            return new Candidate { x = x, z = z, yaw = yaw, w = w, d = d, source = source };
        }

        /// <summary>The yaw whose front faces (tx, tz) from (x, z).</summary>
        public static float FacingYaw(float x, float z, float tx, float tz) => MathF.Atan2(-(tx - x), -(tz - z)) * (180f / MathF.PI);

        /// <summary>Path direction at a network cell: the walked direction, else the principal axis of nearby network
        /// cells; on the green, along its rim.</summary>
        void Tangent(SiteMap map, int c, out float tx, out float tz)
        {
            float px = SiteMap.CXc(c), pz = SiteMap.CZc(c);
            if (map.Green(c))
            {
                float rx = px - map.greenX, rz = pz - map.greenZ, l = MathF.Sqrt(rx * rx + rz * rz) + 1e-6f;
                tx = -rz / l; tz = rx / l;
                return;
            }
            float dc = map.dirC[c], ds = map.dirS[c];
            if (dc * dc + ds * ds > 0.04f)
            {
                float a2 = 0.5f * MathF.Atan2(ds, dc);
                tx = MathF.Cos(a2); tz = MathF.Sin(a2);
                return;
            }
            int i = SiteMap.I(c), j = SiteMap.J(c);
            float sxx = 0, sxz = 0, szz = 0; int n = 0;
            for (int dj = -2; dj <= 2; dj++)
                for (int di = -2; di <= 2; di++)
                {
                    int ni = i + di, nj = j + dj;
                    if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                    int nc = SiteMap.Index(ni, nj);
                    if (!netMark[nc] || map.Green(nc)) continue;
                    sxx += di * di; sxz += di * dj; szz += dj * dj; n++;
                }
            if (n < 2)
            {
                float rx = px - map.greenX, rz = pz - map.greenZ, l = MathF.Sqrt(rx * rx + rz * rz) + 1e-6f;
                tx = -rz / l; tz = rx / l;
                return;
            }
            float ang = 0.5f * MathF.Atan2(2f * sxz, sxx - szz);
            tx = MathF.Cos(ang); tz = MathF.Sin(ang);
        }

        // ---------------- constraints + score ----------------
        void Evaluate(Lot site, KindSpec spec, Nudge nudge, Candidate c, int[] reachField)
        {
            c.valid = false;
            c.reject = Check(site, spec, c, reachField);
            if (c.reject != null) return;
            c.valid = true;
            float sum = 0f;
            for (int t = 0; t < spec.w.Length; t++)
            {
                if (spec.w[t] == 0f) continue;
                sum += spec.w[t] * TermValue((Term)t, w, site.kind, spec, nudge, c.x, c.z, c.yaw, c.w, c.d, c.door, reachField);
            }
            if (nudge == null) sum -= KeepClear(w, c.x, c.z);
            if (c.source == 14) sum += PenGateToWater; // #431: the pen's gate toward the water
            if (c.source == 17 && Rim || c.source == 19) sum -= LaneCost * c.lane * 10f;
            if (c.source == 19) sum += MarketRimBonus; // #1057: the nearest free spot on the green's rim first
            if (site.kind == LotKind.ChurchSquare) // #861: the biggest square first, then the one most squarely before the door
            {
                var ch = w.Church();
                sum = c.w * c.d * 10f - (ch != null ? Terrain.Dist(c.x, c.z, ch.doorX, ch.doorZ) : 0f);
            }
            c.score = sum;
        }

        /// <summary>While a shaping waits for the people's answer, other buildings leave room round it.</summary>
        public static float KeepClear(Settlement w, float x, float z)
        {
            float pen = 0f;
            foreach (var n in w.Nudges)
            {
                if (!w.Waiting(n)) continue;
                float dn = Terrain.Dist(x, z, n.x, n.z);
                if (dn < KeepClearRadius) pen += KeepClearWeight * (1f - dn / KeepClearRadius);
            }
            return pen;
        }

        /// <summary>Null if the lot may go here, else why not. Sets the candidate's door.</summary>
        public string Check(Lot site, KindSpec spec, Candidate c, int[] reachField)
        {
            if (site.kind == LotKind.ChurchSquare) return SquareLand(c, spec, reachField, false); // #861: its own land test
            string kept = OnChurchGround(site.kind, c); // #979 prototype
            if (kept != null) return kept;
            // #979 prototype: the market plaza lies against the green, so the town's paving is one piece (SquareCentres joins squares
            // within SquareCentre.Near: 0.6 u; a little less here for the rounded rim)
            if (site.kind == LotKind.Plaza && ByGreen && !plazaAnywhere
                && Terrain.Dist(c.x, c.z, w.Map.greenX, w.Map.greenZ) - SiteMap.GreenR - 0.5f * MathF.Min(c.w, c.d) > PlazaGreenGap) return "far from green";
            var map = w.Map;
            const float mx = Terrain.HX - Terrain.GlassMargin, mz = Terrain.HZ - Terrain.GlassMargin;
            var cx = cornerX; var cz = cornerZ;
            SiteMap.Corners(c.x, c.z, c.yaw, c.w, c.d, cx, cz);
            for (int k = 0; k < 4; k++) if (MathF.Abs(cx[k]) > mx || MathF.Abs(cz[k] - Terrain.CZ) > mz) return "glass";
            SiteMap.RectCells(c.x, c.z, c.yaw, c.w, c.d, 0f, cells);
            if (cells.Count == 0) return "tiny";
            if (!relaxed)
            {
                if (spec.minGreenDist > 0f && Terrain.Dist(c.x, c.z, map.greenX, map.greenZ) < spec.minGreenDist) return "ring";
                if (spec.woodMargin > 0f && c.source != 18 && !(c.source == 17 && Rim)) // #979: the kept church ground clears its own trees (below)
                {   // #769: no tree (or thicket) in the lot or its margin
                    SiteMap.RectCells(c.x, c.z, c.yaw, c.w, c.d, spec.woodMargin, cells);
                    foreach (int k in cells) if (map.Overgrown(k) > 0f) return "wood";
                    SiteMap.RectCells(c.x, c.z, c.yaw, c.w, c.d, 0f, cells);
                }
            }
            float slope = 0f, minWater = 99f;
            foreach (int k in cells)
            {
                if (map.Water(k)) return "water";
                if (map.NoBuild(k)) return "flood"; // below the ecology's flood line (Sim/Eco)
                bool keptRoom = c.source == 18 || c.source == 19 && c.lane == 0f && w.State.mgKept; // #1057: a building on its own kept room (the town's centre takes the room in till it comes)
                bool keptSpot = c.source == 18 || c.source == 17 && Rim; // (the hall's room was clear of the commons and yards when kept, and they keep off it since) // #979: the church on its kept ground: the commons, a family's ring and the paths give way (#1057: so does the church on the rim, or at a lane's end)
                if (!keptSpot && (map.CommonsAt(k) || map.YardAt(k))) return "commons";
                if (!keptSpot && c.source != 20 && map.ring[k] != 0 && map.ring[k] != c.yard) return "family"; // #1057: the stall square before the hall's door takes a family's waiting land too
                if (map.lot[k] != 0) return "lot";
                if (map.centreCell[k] && site.kind != LotKind.Plaza && !onGreen && !keptRoom) return "centre"; // #861 step 2b (decisions.md 2026-12-02): no lot on the town centre (a square may join it)
                if (map.Green(k) && !(GrowingCentre && site.kind == LotKind.Plaza) && !onGreen) return "green"; // #862 (B84.0): shops too, now (#1057: the stalls' square opens onto it)
                if (!keptSpot && !keptRoom && !(GrowingCentre && site.kind == LotKind.Plaza) && (map.Laid(k) || map.tier[k] >= PathNet.PathTier)) return "path"; // #1057: the stalls' square is walked across
                if (map.Rock(k)) return "rock";
                slope += map.slope[k];
                if (map.waterDist[k] < minWater) minWater = map.waterDist[k];
            }
            if (slope / cells.Count > spec.maxSlope) return "slope";
            if (site.kind != LotKind.Plaza && !onGreen && !(c.source == 18 || c.source == 19 && c.lane == 0f && w.State.mgKept) && w.OnTheCentre(c.x, c.z, c.yaw, c.w, c.d)) return "centre";
            if (spec.needsWater)
            {
                if (minWater > 0.16f) return "dry";
            }
            else if (minWater < spec.minWaterDist) return "wet";
            if (site.kind != LotKind.Well && site.kind != LotKind.Plaza && site.kind != LotKind.ChurchSquare && w.OnFirstWellSpot(c.x, c.z, c.yaw, c.w, c.d, Gap)) return "well"; // #919 (a square is paving: it may take the well in, as the town centre does)
            foreach (var o in w.Lots)
            {
                if (o.open || o.retired) continue;
                float dx = o.x - c.x, dz = o.z - c.z, rr = 0.5f * (MathF.Sqrt(o.w * o.w + o.d * o.d) + MathF.Sqrt(c.w * c.w + c.d * c.d)) + Gap;
                if (dx * dx + dz * dz > rr * rr) continue;
                if (SiteMap.RectGap(o.x, o.z, o.yaw, o.w, o.d, c.x, c.z, c.yaw, c.w, c.d) < (o.kind == LotKind.Plaza || site.kind == LotKind.Plaza ? 0.01f : Gap)) return "overlap"; // #862: buildings may line the open square
            }
            // tester 2026-12-07: a workshop's drawn yard keeps off the fountain and the square furniture (and a well's basin off a yard)
            string clash = TradeYards.Clash(w, site.kind, c.x, c.z, c.yaw, c.w, c.d);
            if (clash != null) return clash;
            // #861 step 2: in a town no new lot sits on or closes off a road's mouth into a square (the squares themselves excepted)
            if (site.kind != LotKind.Plaza && !w.ClearOfSquareMouths(c.x, c.z, c.yaw, c.w, c.d)) return "mouth";
            if (spec.trips == TripGroup.Field)
                foreach (var k in w.KeepClear) // #762: a field keeps clear of the drying racks
                    if (SiteMap.RectGap(k.x, k.z, k.yaw, k.w, k.d, c.x, c.z, c.yaw, c.w, c.d) < Gap) return "rack";
            // The door: just outside the front edge, reachable from the network.
            float r = c.yaw * (MathF.PI / 180f);
            float fx = -MathF.Sin(r), fz = -MathF.Cos(r);
            int door = SiteMap.CellAt(c.x + fx * (c.d / 2f + 0.07f), c.z + fz * (c.d / 2f + 0.07f));
            if (door < 0 || map.pond[door] || map.lot[door] != 0) return "door";
            if (reachField[door] >= PathNet.Inf) return "no way";
            c.door = door;
            if (site.kind == LotKind.Church && ByGreen)
            {   // #979 prototype: the forecourt joins the green (#1057: and leaves the market's room alone)
                string open = ForecourtOpen(c);
                if (open == null && w.State.mgKept && MarketRoom(LotKind.Hut, ForecourtOf(c))) return "forecourt on market ground";
                return open;
            }
            if (c.source == 19)
            {   // #1057: the stalls' ground from the door to the green: open, and clear of the church's room
                string open = ForecourtOpen(c, 0.5f * Encyclopedia.PlazaW);
                if (open != null) return open;
                if (StallStrip(c) is { } s)
                {
                    if (OnChurchGroundOnly(LotKind.Hut, s) != null) return "stalls on church ground";
                    SiteMap.RectCells(s.x, s.z, s.yaw, s.w, s.d, 0f, cells);
                    foreach (int k in cells) if (map.NoBuild(k)) return "stalls flood";
                }
                return null;
            }
            if (site.kind == LotKind.Church && !noSquare && ChurchSquareFits(c, reachField) != null) return "square"; // #861: the church goes where its square fits too
            return null;
        }

        public static float TermValue(Term t, Settlement w, LotKind kind, KindSpec spec, Nudge nudge, float x, float z, float yaw, float lw, float ld, int door, int[] reachField)
        {
            var map = w.Map;
            switch (t)
            {
                case Term.Green:
                {
                    float dg = Terrain.Dist(x, z, map.greenX, map.greenZ);
                    if (dg < spec.greenNear) return 1f - 2f * (spec.greenNear - dg) / Math.Max(0.05f, spec.greenNear);
                    if (dg > spec.greenFar) return Math.Max(-1f, 1f - 2f * (dg - spec.greenFar) / 1.5f);
                    return 1f;
                }
                case Term.Edge:
                {
                    float dg = Terrain.Dist(x, z, map.greenX, map.greenZ);
                    return Terrain.Clamp((dg - 1.1f) / 0.8f, -1f, 1f);
                }
                case Term.Access:
                    if (door < 0 || reachField == null || reachField[door] >= PathNet.Inf) return -1f;
                    return Terrain.Clamp(1f - Math.Max(0, reachField[door] - 10) / 50f, -1f, 1f);
                case Term.Social:
                {
                    float best = 99f;
                    foreach (var o in w.Lots)
                    {
                        if (o.retired || o.open || o.kind == LotKind.Farm) continue;
                        float g = SiteMap.RectGap(o.x, o.z, o.yaw, o.w, o.d, x, z, yaw, lw, ld);
                        if (g < best) best = g;
                    }
                    if (best > 50f) return 0f;
                    if (best <= 0.35f) return 1f;
                    return Math.Max(-0.5f, 1f - 1.5f * (best - 0.35f) / 0.85f);
                }
                case Term.SameKind:
                {
                    float best = 99f;
                    foreach (var o in w.Lots)
                    {
                        if (o.kind != kind) continue;
                        float g = SiteMap.RectGap(o.x, o.z, o.yaw, o.w, o.d, x, z, yaw, lw, ld);
                        if (g < best) best = g;
                    }
                    if (best > 50f) return 0f;
                    return best < 0.3f ? 1f : Math.Max(-0.5f, 1f - (best - 0.3f) / 0.6f);
                }
                case Term.NearKind:
                {
                    float best = 99f;
                    foreach (var o in w.Lots)
                        if (Array.IndexOf(spec.nearKinds, o.kind) >= 0)
                            best = Math.Min(best, Terrain.Dist(o.x, o.z, x, z));
                    if (best > 50f) return 0f;
                    return 1f - Terrain.Clamp01(best / 1.5f) * 2f;
                }
                case Term.Slope:
                {
                    float s = MeanOver(map.slope, x, z, yaw, lw, ld);
                    return Terrain.Clamp(1f - 2f * s / Math.Max(0.05f, spec.maxSlope), -1f, 1f);
                }
                case Term.Water:
                {
                    float best = 99f;
                    var tmp = Scratch;
                    SiteMap.RectCells(x, z, yaw, lw, ld, 0.05f, tmp);
                    foreach (int k in tmp) best = Math.Min(best, map.waterDist[k]);
                    if (best > 50f) { int c = SiteMap.CellAt(x, z); best = c >= 0 ? map.waterDist[c] : 9f; }
                    return Encyclopedia.WaterTerm(kind, best);
                }
                case Term.Fertility:
                {
                    var tmp = Scratch;
                    SiteMap.RectCells(x, z, yaw, lw, ld, 0f, tmp);
                    if (tmp.Count == 0) return 0f;
                    float s = 0; foreach (int k in tmp) s += map.Fertility(k, w.Month, w.Nudges);
                    return Terrain.Clamp((s / tmp.Count - 0.5f) * 2.5f, -1f, 1f);
                }
                case Term.Forest:
                {
                    var tmp = Scratch;
                    SiteMap.RectCells(x, z, yaw, lw, ld, 0f, tmp);
                    int inside = 0; float over = 0f;
                    foreach (int k in tmp) { if (map.Forest(k)) inside++; over += map.Overgrown(k); } // #385: a thicket counts as half a tree
                    float frac = tmp.Count > 0 ? inside / (float)tmp.Count : 0f;
                    if (kind == LotKind.Lumbermill || kind == LotKind.TimberYard)
                    {
                        int near = CountForest(map, x, z, 0.7f) - inside;
                        return Terrain.Clamp(Math.Min(1f, near / 10f) * 2f - 1f - frac, -1f, 1f);
                    }
                    if (kind == LotKind.Windmill) return 1f - Math.Min(1f, CountForest(map, x, z, 0.5f) / 4f) * 2f;
                    return -(tmp.Count > 0 ? over / tmp.Count : 0f) * 2f;
                }
                case Term.Height:
                {
                    float h = Terrain.Height(map.spec, x, z), ring = 0f;
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k * MathF.PI / 4f;
                        ring += Terrain.Height(map.spec, x + MathF.Cos(a) * 0.8f, z + MathF.Sin(a) * 0.8f);
                    }
                    ring /= 8f;
                    return Terrain.Clamp((h - ring) / 0.08f + (h - Terrain.G - 0.05f) / 0.25f, -1f, 1f);
                }
                case Term.Busy:
                {
                    float best = 0f;
                    if (door < 0) return -1f;
                    int i0 = SiteMap.I(door), j0 = SiteMap.J(door);
                    for (int dj = -2; dj <= 2; dj++)
                        for (int di = -2; di <= 2; di++)
                        {
                            int ni = i0 + di, nj = j0 + dj;
                            if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                            best = Math.Max(best, map.wear[SiteMap.Index(ni, nj)]);
                        }
                    return Terrain.Clamp(best / PathNet.TPath, 0f, 1f) * 2f - 1f;
                }
                case Term.Quiet:
                {
                    int n = 0;
                    foreach (var o in w.Lots)
                        if (!o.retired && Encyclopedia.IsHome(o.kind) && Terrain.Dist(o.x, o.z, x, z) < 0.8f) n++;
                    return 1f - Math.Min(1f, n / 3f) * 2f;
                }
                case Term.FrontTall:
                    // Tall buildings in the front third of the box hide the people (research 08 §3.3).
                    return Terrain.Clamp((z + 0.73f) / 0.8f, -1f, 1f);
                case Term.Nudge:
                    if (nudge == null) return 0f;
                    return Terrain.Clamp(1f - Terrain.Dist(x, z, nudge.x, nudge.z) / 0.6f, -1f, 1f);
            }
            return 0f;
        }

        static int CountForest(SiteMap map, float x, float z, float r)
        {
            int n = 0;
            int i0 = (int)MathF.Floor((x - r - SiteMap.X0) / SiteMap.Cell), i1 = (int)MathF.Floor((x + r - SiteMap.X0) / SiteMap.Cell);
            int j0 = (int)MathF.Floor((z - r - SiteMap.Z0) / SiteMap.Cell), j1 = (int)MathF.Floor((z + r - SiteMap.Z0) / SiteMap.Cell);
            for (int j = Math.Max(0, j0); j <= Math.Min(SiteMap.NZ - 1, j1); j++)
                for (int i = Math.Max(0, i0); i <= Math.Min(SiteMap.NX - 1, i1); i++)
                {
                    int c = SiteMap.Index(i, j);
                    if (map.Forest(c) && Terrain.Dist(SiteMap.CX(i), SiteMap.CZ(j), x, z) <= r) n++;
                }
            return n;
        }

        static float MeanOver(float[] layer, float x, float z, float yaw, float w, float d)
        {
            var tmp = Scratch;
            SiteMap.RectCells(x, z, yaw, w, d, 0f, tmp);
            if (tmp.Count == 0) { int c = SiteMap.CellAt(x, z); return c >= 0 ? layer[c] : 0f; }
            float s = 0; foreach (int k in tmp) s += layer[k];
            return s / tmp.Count;
        }
    }
}
