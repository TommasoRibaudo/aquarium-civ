using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;
using STerrain = AquariumCiv.Sim.Settle.Terrain;

namespace AquariumCiv.View
{
    /// <summary>
    /// The sim-to-view mapping (#33): fills a <see cref="BoxLayout"/> from a live <see cref="SimCore"/>'s settlement
    /// (Sim/Settle, #32). Pure and deterministic: the same sim state gives the same layout, so the box's chunk hashes only
    /// change where the sim changed.
    /// <list type="bullet">
    /// <item>Buildings stand on their lots, dressed by kind and era: homes are tents, huts or houses (big ones on busy
    /// paths, two storeys in the town by the square); a camp's farm is gathering grounds and its lumber mill a woodpile
    /// (decisions 2026-10-29), from the village on fenced strip fields and a mill shed; yards get barns or sheds.</item>
    /// <item>The green: the camp's trodden circle round the fire, then grass, then a cobbled square once a town has a
    /// market. Family yards, commons, dye meadows, outcrops and an unanswered herd are ground or pieces at their spot.</item>
    /// <item>Paths are the settlement's curves, split where the tier changes; dug channels become carved water strips;
    /// trees come from the sim's forest layer (one per 2 × 2 cells), so groves grow and mills cut the woods back.</item>
    /// <item>People stand where no planner is needed yet (#30 moves them): round the fire or the well, at doors, in
    /// fields, at the mill and the market, kids in the yards. As many as the population, up to <see cref="MaxPeople"/>.</item>
    /// </list>
    /// An era rebuild passes <c>eraOf</c>: each lot (and the green, as <c>null</c>) is drawn in the era it has reached in
    /// the wave, so the box rebuilds in place from the centre outward (<see cref="Settlement.RebuildOrder"/>).
    /// </summary>
    public static class SimLayout
    {
        public const int MaxPeople = 60;

        /// <summary>The view's land for a sim terrain preset (the same height function, so lots sit on the drawn ground).</summary>
        public static Land LandFor(int preset)
        {
            var t = TerrainSpec.Preset(preset);
            return new Land { preset = preset, mirror = t.mirror, noiseOffset = t.noiseOff, pond = new Vector2(t.pondX, t.pondZ), centre = new Vector2(t.centreX, t.centreZ) };
        }

        /// <summary>The piece kind a lot kind stands as (before era dressing). Farms, orchards and pastures are fields
        /// (with a piece on top); the hearth is the fire.</summary>
        /// <summary>#924 debug (the panel's "Mill look" row, <see cref="CampCheats.MillLookEra"/>): hold the windmill's look at the village's post
        /// mill or the town's smock mill, and its colours at set A or C, whatever the lot's era and the box's lean say; null follows them.
        /// The camp's granary and the time-lapse replay are left alone.</summary>
        public static Era? DebugMillEra;
        public static AquariumCiv.Sim.Settle.HouseSet? DebugMillSet;

        public static PieceKind PieceFor(LotKind k) => k switch
        {
            LotKind.Camp => PieceKind.Fire,
            LotKind.Hut or LotKind.Cottage => PieceKind.Home,
            LotKind.Farm => PieceKind.Gathering,
            LotKind.Lumbermill or LotKind.TimberYard => PieceKind.Lumbermill,
            LotKind.Well => PieceKind.Well,
            LotKind.Windmill => PieceKind.Windmill,
            LotKind.Market => PieceKind.Market,
            LotKind.Tavern => PieceKind.Tavern,
            LotKind.Church => PieceKind.Church,
            LotKind.Watermill => PieceKind.Watermill,
            LotKind.Smithy => PieceKind.Smithy,
            LotKind.Dyer => PieceKind.Dyer,
            LotKind.Shop => PieceKind.Shop,
            LotKind.Workshop => PieceKind.Workshop,
            LotKind.Guildhall => PieceKind.Guildhall,
            LotKind.Bakery => PieceKind.Bakery,
            LotKind.Outbuilding => PieceKind.Barn,
            LotKind.Pasture => PieceKind.Herd,
            LotKind.Orchard => PieceKind.Orchard,
            LotKind.Jetty => PieceKind.Jetty,
            LotKind.Quarry => PieceKind.Quarry,
            LotKind.Kiln => PieceKind.Kiln,
            LotKind.DuckPen => PieceKind.DuckPen, // #431
            LotKind.FishPond => PieceKind.FishPond, // #431
            LotKind.Weir => PieceKind.Weir, // #432
            LotKind.Smokehouse => PieceKind.Smokehouse, // #878
            LotKind.Tannery => PieceKind.Tannery, // #878
            _ => PieceKind.Home,
        };

        /// <summary>A stable seed for a lot's piece (its look survives rebuilds).</summary>
        public static int SeedOf(Lot l) => SeedOfLot(l.id);
        public static int SeedOfLot(int lotId) => lotId * 101 + 7;

        /// <summary>A lot's rectangle in world space, front edge first (the gate edge of a field).</summary>
        public static Vector2[] Corners(Lot l, float inset = 0f)
        {
            float r = l.yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            float hw = l.w / 2f - inset, hd = l.d / 2f - inset;
            Vector2 W(float lx, float lz) => new(l.x + lx * c + lz * s, l.z - lx * s + lz * c);
            return new[] { W(-hw, -hd), W(hw, -hd), W(hw, hd), W(-hw, hd) };
        }

        static Vector2 Local(Lot l, float lx, float lz)
        {
            float r = l.yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(l.x + lx * c + lz * s, l.z - lx * s + lz * c);
        }

        static float Face(Vector2 from, Vector2 to)
        {
            var d = to - from;
            return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + 180f; // local -z (the front) faces the target
        }

        /// <summary>Where the sim puts the first well, from the green's centre (Settlement.TryPlace, "first on green").</summary>
        public const float FirstWellDX = Settlement.FirstWellDX, FirstWellDZ = Settlement.FirstWellDZ;

        /// <summary>#115: which tree a forest cell of a setting grows, by the look's shares. A cactus wants dry ground: by the water it is a palm.</summary>
        static void PickTree(TreeData t, SettingLook look, float pick, float pondDist)
        {
            t.pine = false;
            if (pick < look.palmShare) t.shape = TreeShape.Palm;
            else if (pick < look.palmShare + look.pineShare) t.shape = TreeShape.Conifer;
            else if (pick >= look.palmShare + look.pineShare + look.broadleafShare) t.shape = pondDist < 1.3f ? TreeShape.Palm : TreeShape.Cactus;
        }

        /// <summary>P8: copies the sim's ecology layer into the view's snapshot (#244).</summary>
        public static void FillEco(EcoLayer e, SimCore sim)
        {
            var s = sim.State.eco;
            e.on = true;
            if (s.cover != null) System.Array.Copy(s.cover, e.cover, Mathf.Min(s.cover.Length, e.cover.Length));
            if (s.moisture != null) System.Array.Copy(s.moisture, e.moist, Mathf.Min(s.moisture.Length, e.moist.Length));
            e.pondCells = sim.EcoPondCells;
            e.waterY = sim.EcoPondLevel;
            e.tableY = sim.EcoTable;
            e.floodY = sim.EcoFloodLine;
            e.humidity = sim.EcoHumidity;
            e.droplets = sim.EcoDroplets;
            var t = sim.EcoTree;
            e.treeCell = t.planted ? t.cell : -1;
            e.denCell = sim.WolfDen; // #883
            e.treeStage = t.stage;
            // One need at a time (keepers-hands §4): thirst first, then weeds, then light.
            e.treeNeed = !t.planted ? 0 : t.water < 0.35f ? 1 : t.weeds > 0.5f ? 3 : t.light < 0.6f ? 2 : 0;
        }

        /// <summary>#287: the land of a scrubbed year (or the blend of two): cover from the records, the pond at the recorded level, the
        /// table, the tree's stage. Cells that change between the two years get a cross-tint (<see cref="EcoLayer.greenMix"/>) so the
        /// ground greens gradually instead of snapping at half way. Moisture is not recorded: green ground reads a little damp.</summary>
        public static void FillEcoReplay(EcoLayer e, SimCore sim, LandBlend lb)
        {
            e.on = true;
            int n = Mathf.Min(lb.CellCount, e.cover.Length);
            e.greenMix ??= new float[e.cover.Length];
            int pond = 0;
            for (int c = 0; c < n; c++)
            {
                byte cv = (byte)lb.CoverAt(c);
                e.cover[c] = cv;
                if (cv == EcoLayer.Water) pond++;
                float ga = EcoLayer.Greenness(lb.A.cover[c]), gb = EcoLayer.Greenness(lb.B.cover[c]);
                e.greenMix[c] = lb.Changes(c) ? ga + (gb - ga) * lb.t : ga;
                e.moist[c] = cv == EcoLayer.Water ? 1f : e.greenMix[c] * 0.3f;
            }
            e.pondCells = pond;
            float py = lb.PondLevel;
            e.waterY = py > LandAt.NoPond + 1f ? py : 0f;
            if (e.waterY == 0f) { e.pondCells = 0; }
            e.tableY = lb.A.table + (lb.B.table - lb.A.table) * lb.t;
            e.floodY = sim.EcoFloodLine;
            e.humidity = 0f; e.droplets = 0f;
            e.treeCell = lb.TreePlanted ? sim.EcoTree.cell : -1;
            e.treeStage = lb.TreeStage; e.treeNeed = 0;
        }

        /// <summary>A rock cell the Keeper's outcrop painted: that piece stands there already.</summary>
        static bool NudgedRock(Settlement st, int c)
        {
            float x = SiteMap.CXc(c), z = SiteMap.CZc(c);
            foreach (var f in st.Features())
                if (f.kind == SimCore.NudgeKind.Outcrop && (f.x - x) * (f.x - x) + (f.z - z) * (f.z - z) < 0.3f * 0.3f) return true;
            return false;
        }

        static bool HasOpenWell(Settlement st)
        {
            foreach (var l in st.Lots) if (l.kind == LotKind.Well && l.open && !l.retired) return true;
            return false;
        }

        /// <summary>#274: each run of canal cells that a path crosses (laid, or worn to path tier) gets a bridge along the path.</summary>
        public static void FillBridges(BoxLayout L, SiteMap map, Era era)
        {
            bool Cross(int c) => map.Canal(c) && map.lot[c] == 0 && (map.Laid(c) || map.tier[c] >= PathNet.PathTier);
            var seen = new bool[SiteMap.N];
            for (int c0 = 0; c0 < SiteMap.N; c0++)
            {
                if (seen[c0] || !Cross(c0)) continue;
                var stack = new Stack<int>(); stack.Push(c0); seen[c0] = true;
                var sum = Vector2.zero; int n = 0; float tier = 0;
                var cells = new List<int>();
                while (stack.Count > 0)
                {
                    int c = stack.Pop(); cells.Add(c);
                    int i = SiteMap.I(c), j = SiteMap.J(c);
                    sum += new Vector2(SiteMap.CX(i), SiteMap.CZ(j)); n++; tier = Mathf.Max(tier, map.tier[c]);
                    for (int di = -1; di <= 1; di++)
                        for (int dj = -1; dj <= 1; dj++)
                        {
                            int ni = i + di, nj = j + dj;
                            if ((di == 0 && dj == 0) || ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                            int nc = SiteMap.Index(ni, nj);
                            if (!seen[nc] && Cross(nc)) { seen[nc] = true; stack.Push(nc); }
                        }
                }
                var centre = sum / n;
                // The span runs along the nearest path; failing that, across the canal (against its neighbours' spread).
                Vector2 dir = Vector2.zero; float best = 0.35f;
                foreach (var p in L.paths)
                {
                    if (p.points == null) continue;
                    for (int k = 0; k + 1 < p.points.Length; k++)
                    {
                        Vector2 a = p.points[k], b = p.points[k + 1], ab = b - a;
                        float len2 = ab.sqrMagnitude; if (len2 < 1e-8f) continue;
                        float d = (centre - (a + ab * Mathf.Clamp01(Vector2.Dot(centre - a, ab) / len2))).magnitude;
                        if (d < best) { best = d; dir = ab.normalized; }
                    }
                }
                if (dir == Vector2.zero)
                {
                    var axis = Vector2.zero;
                    foreach (int c in cells)
                        for (int k = 0; k < 4; k++)
                        {
                            int ni = SiteMap.I(c) + (k == 0 ? 1 : k == 1 ? -1 : 0), nj = SiteMap.J(c) + (k == 2 ? 1 : k == 3 ? -1 : 0);
                            if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                            if (map.Canal(SiteMap.Index(ni, nj)) || map.pond[SiteMap.Index(ni, nj)]) axis += new Vector2(Mathf.Abs(ni - SiteMap.I(c)), Mathf.Abs(nj - SiteMap.J(c)));
                        }
                    dir = axis.x > axis.y ? Vector2.up : Vector2.right;
                }
                float width = Mathf.Max(0.1f, 2f * BoxView.PathWidth(TierOf(tier)) + 0.02f);
                L.bridges.Add(new BridgeData { centre = centre, dir = dir, length = 0.34f, width = width, era = era });
            }
        }

        static PathTier TierOf(float t) => (PathTier)(Mathf.Clamp(Mathf.RoundToInt(t), 1, 3) - 1);

        /// <summary>Fills <paramref name="L"/> from the sim. <paramref name="cobbled"/> (site cell index → laid with
        /// cobbles) cobbles those cells of any path tier (#34's hook for #90's cobbles spreading along the main path);
        /// roads are cobbled anyway.</summary>
        /// <summary>#85: <see cref="ShapingView"/> draws the Keeper's groves (saplings growing into trees) and the herds waiting
        /// for an answer, animated; while it does, the live layout leaves them out (the time-lapse keeps them).</summary>
        public static bool KeeperOverlays;

        /// <summary>#656/#677: the camp fire's stage the box draws (NewStartView holds the grass fire while the first logs are carried
        /// home, then lets the log fire in); null = the sim's <see cref="SimCore.FireStage"/>.</summary>
        public static Func<SimCore, CampFireStage> FireStageShown;
        /// <summary>#431 sign-off 2026-12-03: the duck pen's spans woven so far while its build scene plays (a bit mask, Pieces.PenSpans'
        /// order; 0 = the stakes only). CampLife.Pens sets it and refreshes the box; cleared when the scene ends.</summary>
        public static int PenWovenShown;
        /// <summary>#431 sign-off 2026-12-03: the fish pond's dig scene has closed the cut: the water is in (CampLife.Pens).</summary>
        public static bool PondWaterShown;
        /// <summary>#656/#677: <see cref="PieceData.variant"/> of a camp fire of dry grass and twigs (0 = the log fire).</summary>
        public const int GrassFireVariant = 1;

        /// <summary>#919: a well drawn without its roof (<see cref="Pieces.Well"/>): a home's lot reaches under where the roof would be. The
        /// first well stands at a fixed spot off the green without claiming cells (Settlement.FirstWellDX), often after the first homes, so a
        /// home could stand right by it (seed 7: 0.08 u from its middle) and the 0.3 u roof ran into the house's. The placers now keep that
        /// spot clear (Settlement.OnFirstWellSpot), so a new game never gets here; this is the fallback for an old save whose lot already
        /// stands there (lots never move): the view drops the roof, the well keeps its stone ring, water and bucket.</summary>
        public const int WellUnroofed = 1;
        /// <summary>#919: the well's roof across (<see cref="Pieces.Well"/>: 0.3 u).</summary>
        public const float WellRoofSpan = 0.3f;

        static bool WellCrowded(Settlement st, float x, float z, float yaw, ReplayFrame replay)
        {
            foreach (var o in st.Lots)
            {
                if (!Encyclopedia.IsHome(o.kind) || (replay != null ? !replay.Shows(o) : o.retired)) continue;
                if (SiteMap.RectGap(x, z, yaw, WellRoofSpan, WellRoofSpan, o.x, o.z, o.yaw, o.w, o.d) < 0.01f) return true;
            }
            return false;
        }

        /// <summary>A small home (a cottage, or a village hut off the paths) draws on this share of its lot's width and depth, centred (#919:
        /// HouseLookFitTests fits every house look to these sizes).</summary>
        public const float SmallHomeW = 0.82f, SmallHomeD = 0.85f;

        /// <summary>#284: how much of a building stands, 0..1, while its tent is being raised (the camp view sets it; null = all of them stand).</summary>
        public static Func<int, float> BuildingGrow;

        /// <summary>#894: a home lot's house look (#893). <see cref="has"/> false: none logged (a save from before #893): drawn in the era it is shown in.</summary>
        struct HomeLookAt { public bool has; public HouseSet set; public Era era; public int look; }

        /// <summary>#972: while an era moment plays, the home its wave has turned shows the new era's first look before the sim moves
        /// (SimLayoutSource sets it; null, or null for a lot, = the lot's own look).</summary>
        public static Func<Lot, Era?> MomentHomeEra;

        /// <summary>#894: live, the lot's own look; in a replay, the year's frame (<see cref="BuildingAt"/>'s house look), else the look log at
        /// the frame's month (#861 step 2b's square homes have no building record).</summary>
        static HomeLookAt HomeLookOf(Settlement st, Lot l, ReplayFrame replay)
        {
            if (replay == null && MomentHomeEra != null && MomentHomeEra(l) is Era me) return new HomeLookAt { has = true, set = l.houseSet, era = me, look = 0 };
            if (replay != null)
            {
                if (replay.HouseLookOf(l.id, out var set, out var era, out int look)) return new HomeLookAt { has = true, set = set, era = era, look = look };
                if (st.LookAt(l.id, replay.month, out var at)) return new HomeLookAt { has = true, set = at.set, era = at.era, look = at.look };
                return new HomeLookAt { set = l.houseSet };
            }
            if (l.lookMonth >= 0) return new HomeLookAt { has = true, set = l.houseSet, era = l.lookEra, look = l.look };
            return new HomeLookAt { set = l.houseSet };
        }

        public static void Fill(BoxLayout L, SimCore sim, Func<Lot, Era> eraOf = null, Func<int, bool> cobbled = null, ReplayFrame replay = null)
        {
            L.Clear();
            var st = sim?.Settlement;
            if (st == null) return;
            L.autoTrees = false; // the forest layer gives the trees
            var S = sim.State;
            int seed = S.seed;
            Era now = replay != null ? replay.era : S.era;
            Era EraOf(Lot l) => eraOf != null ? eraOf(l) : now;
            int year = replay != null ? replay.year : (int)(S.month / SimConfig.MonthsPerYear);
            // #644 (playtest): a sown field follows the land's season (a replay keeps its year's rotation)
            AquariumCiv.Life.Season? season = replay != null ? null : AquariumCiv.Life.LifeClock.SeasonOf(S.month);
            var map = st.Map;
            // P8: the living land. A replay of a box with land records draws each year's land (#287); one without keeps the old look.
            bool eco = sim.EcologyOn && (replay == null || replay.land != null);
            if (eco) { if (replay == null) { L.eco.greenMix = null; FillEco(L.eco, sim); } else FillEcoReplay(L.eco, sim, replay.land); }
            var setting = SettingLook.ForPreset(sim.TerrainPreset);
            var spec = TerrainSpec.Preset(sim.TerrainPreset);
            var green = new Vector2(st.GreenX, st.GreenZ);
            Lot camp = null;
            foreach (var l in st.Lots) if (l.kind == LotKind.Camp) { camp = l; break; }
            Era greenEra = EraOf(null);
            bool campFire = camp != null && greenEra == Era.Camp;

            // ---- the green ----
            if (campFire)
            {
                L.Clearing(new Vector2(camp.x, camp.z), SiteMap.GreenR + 0.12f, ClearingKind.Dirt);
                // #656/#677: the fire as the land lets it burn: none before the first bush (the wanderers huddle there), a small fire of dry
                // grass and twigs (variant 1), the log fire from the first wild wood. A replay draws the log fire, as before.
                var stage = replay != null ? CampFireStage.Logs : FireStageShown != null ? FireStageShown(sim) : sim.FireStage;
                if (stage != CampFireStage.None)
                    L.Add(PieceKind.Fire, camp.x, camp.z, 0f, 0.4f, 0.4f, Era.Camp, SeedOf(camp)).variant = stage == CampFireStage.GrassAndTwig ? GrassFireVariant : 0;
            }
            else
            {
                if (AquariumCiv.Sim.Settle.Placer.GrowingCentre && st != null && replay == null && greenEra == Era.Village)
                    L.OutlineClearing(green, AquariumCiv.Sim.Settle.GrowingGreen.Outline(st, AquariumCiv.Sim.Settle.GrowingGreen.Of(st)), ClearingKind.Green); // #1057: the green as it has grown
                else
                    L.Clearing(green, SiteMap.GreenR + 0.04f, greenEra == Era.Town ? ClearingKind.Cobble : ClearingKind.Green); // #861 (B83.0): a town's green centre is its paved square
                if (greenEra == Era.Town && replay == null) TownSquarePaving(L, sim);
                // #588: the village keeps the old fire as a stone fire pit on the green (the dance, the story and supper gather there).
                // #979 (owner 2026-12-12, reverses #588): the fire leaves the village green; the village gathers on the green itself, by the well
            }
            // The village green has its well from the era moment on (era-moment.md §4, #89). The sim builds it at the era change
            // (the cheer); this stand-in covers only the moment before the cheer, a replay of those years and older saves, on the
            // same spot (Settlement: green + (0.17, -0.1)) and looking the same, so the handover shows nothing.
            if (greenEra >= Era.Village && !HasOpenWell(st))
            {
                var wp = L.Add(PieceKind.Well, green.x + FirstWellDX, green.y + FirstWellDZ, 0f, 0.3f, 0.3f, greenEra, 19000);
                if (WellCrowded(st, wp.x, wp.z, 0f, replay)) wp.variant = WellUnroofed; // #919: as the sim's well (below)
            }

            // ---- ground: yards, commons, the Keeper's shapings. A replay's finished years leave them out; its last step grows them in (#196) ----
            float live = replay != null ? replay.liveShare : 1f;
            foreach (var y in live > 0f ? st.Yards : NoYards)
                if (y.count > 0) L.Clearing(new Vector2(y.x, y.z), Mathf.Clamp(y.r * 0.85f, 0.16f, 0.35f) * live, ClearingKind.Yard);
            foreach (var f in live > 0f ? st.Features() : NoFeatures)
            {
                var at = new Vector2(f.x, f.z);
                switch (f.kind)
                {
                    case "commons": L.Clearing(at, f.r * live, ClearingKind.Meadow); break;
                    case SimCore.NudgeKind.DyeMeadow: L.Clearing(at, f.r * live, ClearingKind.Flowers); break;
                    case SimCore.NudgeKind.Outcrop:
                    {
                        var p = L.Add(PieceKind.Outcrop, f.x, f.z, 0f, f.r * 2f, f.r * 2f, S.era, 30000 + f.nudgeId);
                        p.variant = f.deposit == "clay" ? 1 : f.deposit == "ore" ? 2 : 0;
                        p.grow = live;
                        break;
                    }
                    case SimCore.NudgeKind.Herd:
                        // An answered herd lives on its pasture or jetty; until then the animals graze at the spot.
                        if (f.lotId == 0 && !(KeeperOverlays && replay == null))
                        {
                            var herd = L.Add(PieceKind.Herd, f.x, f.z, 0f, 0.45f, 0.45f, S.era, 31000 + f.nudgeId);
                            herd.variant = 4;
                            herd.grow = live;
                        }
                        break;
                }
            }

            // ---- lots ----
            foreach (var l in st.Lots)
            {
                if (l.kind == LotKind.Camp || (replay != null ? !replay.Shows(l) : l.retired)) continue;
                var e = EraOf(l);
                int s = SeedOf(l);
                float h = STerrain.Hash3(seed, l.id, 61);
                PieceData P(PieceKind k, float w, float d) => L.Add(k, l.x, l.z, l.yaw, w, d, e, s);
                switch (l.kind)
                {
                    case LotKind.Hut:
                    case LotKind.Cottage:
                    case LotKind.SquareHome: // #861 step 2b: a young household's house on a square is a normal home of its era
                    {
                        bool cottage = l.kind == LotKind.Cottage;
                        // #894 (#893): a home is drawn from its own look (set, look era, which look), not the box's era: at an era change it
                        // keeps its look until its turn comes, so neither the era wave nor the replay's era moves it. Never ahead of the wave.
                        var look = HomeLookOf(st, l, replay);
                        var he = look.has && look.era < e ? look.era : e;
                        PieceData Home(float w, float d) { var hp = L.Add(PieceKind.Home, l.x, l.z, l.yaw, w, d, he, s); hp.houseSet = look.set; hp.houseLook = look.has && look.era == he ? look.look : 0; return hp; }
                        if (he == Era.Camp)
                        {
                            var tent = Home(l.w, l.d);
                            // #897 retakes: only a camp box raises tents; a tent still standing in a village (a home its era wave has not
                            // reached yet: R.b's catch-up) stands whole (a staged village's founders' hold drew it at 2 %)
                            if (replay == null && BuildingGrow != null && l.buildingId > 0 && e == Era.Camp)
                            {
                                tent.grow = Mathf.Clamp(BuildingGrow(l.buildingId), 0.02f, 1f); // #284
                                tent.live = tent.grow < 1f; // #632: a rising tent scales its own object, not its chunk
                            }
                            break;
                        }
                        int tier = st.Tier(l.door);
                        float dg = Vector2.Distance(new Vector2(l.x, l.z), green);
                        bool big = !cottage && (tier >= PathNet.PathTier || he == Era.Town);
                        bool two = he == Era.Town && !cottage && (tier >= PathNet.Road || dg < 1.1f);
                        var p = Home(big ? l.w : l.w * SmallHomeW, big ? l.d : l.d * SmallHomeD);
                        p.roof = big || he == Era.Town ? RoofStyle.Auto : RoofStyle.Thatch;
                        p.storeys = two ? 2 : 1;
                        p.chimney = big && h < 0.5f;
                        break;
                    }
                    case LotKind.Farm:
                        if (e == Era.Camp)
                        {
                            L.Field(Corners(l, 0.02f), CropKind.Gathering, l.yaw, false, -1);
                            P(PieceKind.Gathering, l.w, l.d);
                        }
                        else
                        {
                            // Crops rotate every few years: ripe wheat, green shoots or fallow (Growth Lab).
                            float c = STerrain.Hash3(l.id, year / 3, 4);
                            var crop = c < 0.5f ? CropKind.Wheat : c < 0.85f ? CropKind.Sprout : CropKind.Fallow;
                            if (season.HasValue) crop = FieldCrop.InSeason(crop, season.Value);
                            var f = L.Field(Corners(l, 0.03f), crop, l.yaw, true, 0);
                            f.seed = s;
                        }
                        break;
                    case LotKind.Pasture:
                        L.Field(Corners(l, 0.03f), CropKind.Pasture, l.yaw, true, 0).seed = s;
                        P(PieceKind.Herd, l.w * 0.8f, l.d * 0.8f).variant = 3 + (int)(h * 3f);
                        break;
                    case LotKind.Orchard:
                        L.Field(Corners(l, 0.03f), CropKind.Pasture, l.yaw, false, -1).seed = s;
                        P(PieceKind.Orchard, l.w, l.d);
                        break;
                    case LotKind.TimberYard: P(PieceKind.Lumbermill, l.w, l.d).variant = 1; break;
                    case LotKind.Well:
                    {
                        // The first well stands as the moment showed it, so the sim taking over changes nothing on screen.
                        var wp = P(PieceKind.Well, 0.3f, 0.3f);
                        wp.yaw = l.open ? 0f : l.yaw;
                        if (WellCrowded(st, l.x, l.z, wp.yaw, replay)) wp.variant = WellUnroofed; // #919
                        break;
                    }
                    case LotKind.Outbuilding: P(PieceKind.Barn, l.w, l.d).variant = st.IsBarn(l) ? 0 : 1; break;
                    case LotKind.DuckPen: // #431 (B18.a): the stakes only until the build scene weaves them (CampLife.Pens: span by span), then the whole weave
                        P(PieceKind.DuckPen, l.w, l.d).variant = sim.PenBuildSeen(LotKind.DuckPen) || replay != null ? 0
                            : PenWovenShown > 0 ? Pieces.PenMaskVariant + PenWovenShown : 1;
                        break;
                    case LotKind.FishPond: // #431 (B18.b): the hole until the cut is closed (the water in: CampLife.Pens), then the rim's last stones
                        P(PieceKind.FishPond, l.w, l.d).variant = sim.PenBuildSeen(LotKind.FishPond) || replay != null ? 0 : PondWaterShown ? 2 : 1;
                        break;
                    case LotKind.Weir: // #432 (B19): the stakes in a bundle on the bank until the build scene has played, then the fence
                    {
                        l.Front(out float wfx, out float wfz);
                        float bank = (l.doorX - l.x) * -wfz + (l.doorZ - l.z) * wfx; // along the lot's local +x (the right of its front)
                        P(PieceKind.Weir, l.w, l.d).variant = sim.WeirBuildSeen || replay != null ? 0 : bank >= 0f ? 1 : 2;
                        break;
                    }
                    case LotKind.Plaza: // #862 (B84.0): the stalls round three sides facing in
                    {
                        if (e != Era.Town) break; // its ground is kept from the hall's raising (Settlement.WantsPlaza); a plaza in the town
                        // #861 step 3 (decisions.md 2026-12-02, owner, overriding B84.0's packed earth round a cobbled middle): the plaza
                        // is drawn only in a town, and a town's plaza is paved all over like the other squares: one slab over the lot,
                        // straight edges, no earth floor (in a town centre it is merged into the centre's slab: CentrePaving)
                        L.RectClearing(new Vector2(l.x, l.z), l.w * 0.5f, l.d * 0.5f, l.yaw, PlazaCorner, ClearingKind.Cobble);
                        PlazaStalls(L, st, l, replay != null ? Mathf.Min(TownStalls, StallsFor(S.population, l)) : StallsFor(S.population, l), seed);
                        break;
                    }
                    case LotKind.ChurchSquare: // #861 (B83.0): the church's own paved square before its door
                        // #979: a church beside the green: in a village its forecourt is the green's own ground carried on to the door (no
                        // slab); in a town the centre's paving takes it in (CentrePaving)
                        if (st.ChurchByGreen && e < Era.Town) L.RectClearing(new Vector2(l.x, l.z), l.w * 0.5f, l.d * 0.5f, l.yaw, ChurchSquareCorner * 2f, ClearingKind.Green);
                        else ChurchSquarePaving(L, l);
                        ChurchSquareFurniture(L, l, st.Church(), e, st.Lean); // owner 2026-12-02: benches, a tree, a lamp on its rim; the door's stone step
                        break;
                    case LotKind.Tavern: P(PieceKind.Tavern, l.w, l.d).houseSet = st.Lean; break; // #894: the tavern in the box's lean set
                    case LotKind.Church: // #923: the church in the box's lean, its village or town look (the cheat's look over it; the look is in the piece hash)
                    {
                        var cp = P(PieceKind.Church, l.w, l.d);
                        cp.houseSet = st.Lean;
                        cp.houseLook = (int)ChurchLooks.Of(st.Lean, e);
                        break;
                    }
                    case LotKind.Shop: case LotKind.Bakery: case LotKind.Guildhall: case LotKind.Smithy: case LotKind.Workshop:
                    {
                        var tp = P(PieceFor(l.kind), l.w, l.d); // #925: the building's set (the lean, ~70/30) and its option (A1/A2, C1/C2), or a cheat's
                        TradeLooks.Pick(st.Seed, l.id, st.Lean, out tp.houseSet, out tp.houseLook);
                        break;
                    }
                    case LotKind.Windmill: // #924: the mill's look follows the lot's era and the box's lean (the debug panel can hold either)
                    {
                        var mp = P(PieceKind.Windmill, l.w, l.d);
                        mp.houseSet = DebugMillSet ?? st.Lean;
                        if (DebugMillEra.HasValue && e != Era.Camp && replay == null) mp.era = DebugMillEra.Value;
                        break;
                    }
                    case LotKind.Smokehouse: case LotKind.Tannery: P(PieceFor(l.kind), l.w, l.d).houseSet = st.Lean; break; // #878: one shape, the box's lean colours
                    case LotKind.Watermill: P(PieceKind.Watermill, l.w, l.d).houseSet = st.Lean; break; // #924: the undershot mill in the box's lean
                    case LotKind.Market: MarketLooks.SetLot(P(PieceKind.Market, l.w, l.d), st, e); break; // #922: the market in the box's lean set
                    default: P(PieceFor(l.kind), l.w, l.d); break;
                }
            }
            if (now == Era.Town && replay == null) CentrePaving(L, st); // #861 step 2b: nearby squares and the free ground between them as one paving

            // ---- paths: the settlement's curves, one run per tier (and per cobbled stretch) ----
            L.townPaving = now == Era.Town; // #861 step 3: roads paved, the busiest path's cobbles drawn as earth (BoxView)
            bool Cob(Vector2 q)
            {
                if (now == Era.Town && L.pavings.Count > 0) // #861 step 1: where a road meets a paved square, the town cobbles it
                {
                    foreach (var pv in L.pavings)
                        if (pv.kind == ClearingKind.Cobble || pv.kind == ClearingKind.Dirt)
                            if ((q - pv.centre).magnitude < pv.radius + CobbleNearSquare && pv.Edge(q) < CobbleNearSquare) return true;
                }
                if (cobbled == null) return false;
                int cell = SiteMap.CellAt(q.x, q.y);
                return cell >= 0 && cobbled(cell);
            }
            // #1080: in a town a way that comes to a square runs on until it lies under the paving as drawn (a replay draws no grown square)
            bool meets = RoadEnds.On && now == Era.Town && replay == null && L.pavings.Count > 0;
            var walls = meets ? BoxView.UnderBuilding(L) : null;
            var ways = new List<(List<Vector2> way, List<float> tier)>();
            foreach (var c in replay != null ? PathCurves.Build(map, replay.tiers) : st.Paths())
            {
                if (c.Count < 2) continue;
                var way = new List<Vector2>(c.Count); var wayTier = new List<float>(c.Count);
                for (int k = 0; k < c.Count; k++) { way.Add(new Vector2(c.x[k], c.z[k])); wayTier.Add(c.tier[k]); }
                if (meets && c.cells.Count > 0)
                {
                    if (RoadEnds.ShouldMeet(map, c.cells[0], L.pavings, way[0])) RoadEnds.RunOn(way, wayTier, true, BoxView.PathWidth(TierOf(wayTier[0])), L.pavings, walls);
                    if (RoadEnds.ShouldMeet(map, c.cells[c.cells.Count - 1], L.pavings, way[way.Count - 1])) RoadEnds.RunOn(way, wayTier, false, BoxView.PathWidth(TierOf(wayTier[wayTier.Count - 1])), L.pavings, walls);
                }
                ways.Add((way, wayTier));
            }
            if (now == Era.Town) PavedRoads.WholeWays(ways); // #1081: each way one surface
            foreach (var (way, wayTier) in ways)
            {
                int n = way.Count;
                int start = 0;
                var t0 = TierOf(wayTier[0]);
                bool c0 = Cob(way[0]);
                for (int i = 1; i <= n; i++)
                {
                    var ti = i < n ? TierOf(wayTier[i]) : (PathTier)(-1);
                    bool ci = i < n && Cob(way[i]);
                    if (i < n && ti == t0 && ci == c0) continue;
                    int end = Mathf.Min(i, n - 1);
                    if (end > start)
                    {
                        var pts = new Vector2[end - start + 1];
                        for (int k = start; k <= end; k++) pts[k - start] = way[k];
                        var run = L.Path(t0, pts);
                        run.cobbled = c0;
                        run.paved = now == Era.Town && t0 == PathTier.Road; // #861 step 3: a town's roads are paved like its squares
                    }
                    start = i; t0 = ti; c0 = ci;
                }
            }
            if (meets && PavedRoads.MinEnds) PavedRoads.TrimEnds(L.paths, L.pavings, walls); // no paving that bends and stops at once

            // ---- market stalls (town): an arc of awnings on the cobbled square, on the market's side ----
            if (greenEra == Era.Town && st.Plaza() == null) MarketStalls(L, st, green, seed); // #862: once the plaza stands, no stalls on the green
            MarketLooks.SetStalls(L, st); // #922: each stall's design, leaning to the box's set (70/30)

            // ---- dug channels: canal cells joined to their canal or pond neighbours ----
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (!map.Canal(c)) continue;
                int i = SiteMap.I(c), j = SiteMap.J(c);
                var a = new Vector2(SiteMap.CX(i), SiteMap.CZ(j));
                bool joined = false;
                for (int k = 0; k < 4; k++)
                {
                    int ni = i + (k == 0 ? 1 : k == 1 ? -1 : 0), nj = j + (k == 2 ? 1 : k == 3 ? -1 : 0);
                    if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                    int nc = SiteMap.Index(ni, nj);
                    if (map.pond[nc] || (map.Canal(nc) && nc > c)) { L.canals.Add(new[] { a, new Vector2(SiteMap.CX(ni), SiteMap.CZ(nj)) }); joined = true; }
                    else if (map.Canal(nc)) joined = true;
                }
                if (!joined) L.canals.Add(new[] { a });
            }

            // ---- bridges (#274): one where a laid or worn path crosses a dug channel ----
            FillBridges(L, map, now);

            // ---- trees from the forest layer ----
            // (#85: the cells of the Keeper's groves are ShapingView's, which grows them from saplings)
            HashSet<int> keeperGrove = null;
            if (KeeperOverlays && replay == null)
                foreach (var n in S.nudges)
                    if (n.kind == SimCore.NudgeKind.Grove)
                    {
                        keeperGrove ??= new HashSet<int>();
                        foreach (int c in AquariumCiv.View.Shaping.ShapingFootprint.Of(n, map, seed).cells) keeperGrove.Add(c);
                    }
            bool Woods(int c) => map.Forest(c) && (keeperGrove == null || !keeperGrove.Contains(c));
            for (int j = 0; j + 1 < SiteMap.NZ && !eco; j += 2) // P8: with the living land the view grows trees from the cover itself
                for (int i = 0; i + 1 < SiteMap.NX; i += 2)
                {
                    int cnt = 0;
                    for (int dj = 0; dj < 2; dj++) for (int di = 0; di < 2; di++) if (Woods(SiteMap.Index(i + di, j + dj))) cnt++;
                    if (cnt == 0 || (cnt == 1 && STerrain.Hash3(seed, i * 7 + 1, j) > 0.4f)) continue;
                    var pos = new Vector2(SiteMap.CX(i) + 0.05f + (STerrain.Hash3(seed, i, j * 3 + 1) - 0.5f) * 0.08f,
                                          SiteMap.CZ(j) + 0.05f + (STerrain.Hash3(seed, i, j * 3 + 2) - 0.5f) * 0.08f);
                    if (!TreeSpot(map, pos)) continue;
                    int c0 = SiteMap.CellAt(pos.x, pos.y);
                    if (setting.SnowAmount(map.height[c0]) > 0.25f) continue; // #115: the snow cap stays bare, or the firs hide it
                    float high = map.height[c0] - STerrain.G;
                    float pick = STerrain.Hash3(seed, i, j * 3 + 4);
                    var tree = new TreeData
                    {
                        pos = pos,
                        scale = 0.75f + 0.45f * STerrain.Hash3(seed, i, j * 3 + 3),
                        pine = pick < (high > 0.35f ? 0.6f : 0.3f),
                    };
                    if (setting != SettingLook.RiverValley) PickTree(tree, setting, pick, spec.PondDist(pos.x, pos.y));
                    L.trees.Add(tree);
                }

            // ---- boulders: the setting's rock outcrops (#115); the Keeper's outcrops are their own pieces ----
            if (setting != SettingLook.RiverValley)
                for (int c = 0; c < SiteMap.N; c++)
                {
                    if (!map.Rock(c) || map.lot[c] != 0 || NudgedRock(st, c)) continue;
                    if (STerrain.Hash3(seed, c, 81) > 0.28f * setting.boulderDensity) continue;
                    L.boulders.Add(new BoulderData
                    {
                        pos = new Vector2(SiteMap.CXc(c) + (STerrain.Hash3(seed, c, 82) - 0.5f) * 0.1f, SiteMap.CZc(c) + (STerrain.Hash3(seed, c, 83) - 0.5f) * 0.1f),
                        radius = 0.07f + 0.13f * STerrain.Hash3(seed, c, 84),
                        shade = (int)(STerrain.Hash3(seed, c, 85) * 3f),
                    });
                }

            // ---- lanterns (village on): round the green, and along the town's roads ----
            if (greenEra >= Era.Village)
            {
                int count = greenEra == Era.Town ? 4 : 2;
                for (int k = 0; k < count; k++)
                {
                    float a = (k + 0.3f + 0.4f * STerrain.Hash3(seed, k, 71)) / count * Mathf.PI * 2f;
                    var p = green + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (SiteMap.GreenR + 0.06f);
                    if (OpenSpot(map, p) && !StallNear(L, p)) L.Add(PieceKind.Lantern, p.x, p.y, Face(p, green) + 90f, 0.1f, 0.1f, greenEra, 20000 + k);
                }
            }
            if (now == Era.Town)
            {
                int k = 0;
                foreach (var path in L.paths.ToArray())
                {
                    if (path.tier != PathTier.Road) continue;
                    float run = 0.4f;
                    for (int i = 0; i + 1 < path.points.Length; i++)
                    {
                        var a = path.points[i]; var b = path.points[i + 1];
                        run += Vector2.Distance(a, b);
                        if (run < 0.8f) continue;
                        run = 0f;
                        var dir = (b - a).normalized;
                        var side = new Vector2(-dir.y, dir.x) * ((k & 1) == 0 ? 0.19f : -0.19f);
                        var p = b + side;
                        if (OpenSpot(map, p)) L.Add(PieceKind.Lantern, p.x, p.y, Face(p, b) + 90f, 0.1f, 0.1f, Era.Town, 21000 + k);
                        k++;
                    }
                }
            }

            if (replay == null) People(L, sim, st, EraOf, green, camp, campFire);
            else if (replay.grow.Count > 0)
            {
                foreach (var p in L.pieces) if (replay.grow.TryGetValue(p.seed, out var g)) p.grow = g;
                L.fields.RemoveAll(f => replay.grow.TryGetValue(f.seed, out var g) && g < 0.6f); // a field comes with its farm, once it is mostly there
            }
        }

        static readonly List<Yard> NoYards = new();
        static readonly List<Feature> NoFeatures = new();

        /// <summary>Stalls the town's square holds (#34); #862: the plaza's first three.</summary>
        public const int TownStalls = 3;

        /// <summary>#861 step 1 [est]: the plaza's slab's rounded corners (step 3: one paved slab, no earth floor, no cobbled middle).</summary>
        public const float PlazaCorner = AquariumCiv.Sim.SquareCentres.PlazaCorner;

        /// <summary>#861 (B83.0): the town's square: the green's paving, widened in a grown town over free cells only (Sim.TownSquare.GrownCells),
        /// so it stops short of every lot and yard. #861 step 1 (decisions.md 2026-12-02): one smooth paving slab over its outline
        /// (Sim.TownSquare.Outline) instead of a cobble patch per cell; the statue stands on the bare base (no stones round it).</summary>
        static void TownSquarePaving(BoxLayout L, SimCore sim)
        {
            var st = sim.Settlement;
            if (st == null) return;
            var sq = L.OutlineClearing(new Vector2(st.GreenX, st.GreenZ), AquariumCiv.Sim.TownSquare.Outline(st, sim.State.population), ClearingKind.Cobble);
            if (sim.State.statueFor >= 0 && sim.FindStatueSite(out float sx, out float sz, out _))
            {
                sq.hole = new Vector2(sx, sz);
                sq.holeR = StatueSpot.Footprint * 0.7071f + 0.03f; // the plinth and a hand round it
            }
            else if (AquariumCiv.Sim.Settle.Placer.GrowingCentre)
            {   // #1057: the cobbles creep in from the edge over the town's years; the middle they have not reached is still grass
                var g = AquariumCiv.Sim.Settle.GrowingGreen.Of(st);
                float r = AquariumCiv.Sim.Settle.GrowingGreen.GrassMiddle(g, out float mx, out float mz);
                if (r > 0.04f)
                {
                    sq.hole = new Vector2(mx, mz); sq.holeR = r;
                    L.Clearing(sq.hole, r + 0.02f, ClearingKind.Green);
                }
            }
        }

        /// <summary>#861 step 1: in a town, a path's stretch this close to a paved square's edge is cobbled (the road meets the square in stone).</summary>
        public const float CobbleNearSquare = 0.15f;

        /// <summary>#861 (B83.0): the church square: one paved rounded rectangle over the lot, square to the church's front, in the town
        /// square's stone, drawn by BoxView as its own slab (Paving) with the door's path ending at its edge.</summary>
        static void ChurchSquarePaving(BoxLayout L, Lot l) =>
            L.RectClearing(new Vector2(l.x, l.z), l.w * 0.5f, l.d * 0.5f, l.yaw, ChurchSquareCorner, ClearingKind.Cobble);

        /// <summary>#861 (owner 2026-12-02: "the church square looks like a piece of something on top of the terrain"): its furniture on the rim
        /// (<see cref="ChurchSquareDress"/>: the benches the people sit on, a tree in a stone ring or planters, a lamp post), and the stone landing
        /// from the church door down to it (the grass strip between them gone).</summary>
        static void ChurchSquareFurniture(BoxLayout L, Lot l, Lot church, Era e, HouseSet lean)
        {
            if (church == null) return;
            church.Front(out float fx, out float fz);
            var front = new Vector2(fx, fz);
            var items = new List<SquareItem>();
            ChurchSquareDress.Items(AquariumCiv.Sim.Settle.SquareFurniture.Variant, new Vector2(l.x, l.z), front, l.w * 0.5f, l.d * 0.5f, items);
            for (int i = 0; i < items.Count; i++)
            {
                var it = items[i];
                if (it.kind == AquariumCiv.Sim.Settle.SquareThing.Lamp) L.Add(PieceKind.Lantern, it.at.x, it.at.y, it.Yaw + 90f, 0.1f, 0.1f, e, 86100 + i);
                else L.Add(PieceKind.SquareFurniture, it.at.x, it.at.y, it.Yaw, it.halfLong * 2f, it.halfDeep * 2f, e, 86100 + i).variant = (int)it.kind;
            }
            // the door's face on the ground (#923: the look's own door, ChurchLooks.DoorBack behind the old door 1.4 cm in from the lot's front;
            // the landing runs from it to the square)
            float back = ChurchLooks.DoorBack(ChurchLooks.Of(lean, e), church.w, church.d);
            var face = new Vector2(church.x, church.z) + front * (church.d * 0.5f - DoorStepIn - back);
            L.doorSteps.Add((face, front, DoorStepHalfW));
        }

        /// <summary>#861 [est]: the church door's face in from the church lot's front; the landing's half width (the door is 0.08 wide).</summary>
        public const float DoorStepIn = 0.014f, DoorStepHalfW = 0.075f;

        /// <summary>#861 [est]: the church square's rounded corners.</summary>
        public const float ChurchSquareCorner = AquariumCiv.Sim.SquareCentres.ChurchCorner; // step 2a: shared with the sim's town centre

        /// <summary>#861 step 2b (decisions.md 2026-12-02: the free ground between nearby squares paved into one town centre, like an old town
        /// centre): each centre the settlement derived (Sim.SquareCentres, Settlement.Centres) as ONE paving slab over its edge field, its stones
        /// square to the church square (else the plaza). The squares it holds stay clearings (grass, props and paths keep off) but draw no slab of
        /// their own (<see cref="ClearingData.merged"/>: no inner kerb, no worn ring, no loose stones inside); the town square's statue keeps its bare
        /// base; step 3: the plaza, paved all over now, is merged like the church square (its stalls stand on the centre's stones).</summary>
        static void CentrePaving(BoxLayout L, Settlement st)
        {
            if (st == null || st.Centres.Count == 0) return;
            var church = st.ChurchSquare();
            var plaza = st.Plaza();
            bool At(ClearingData pv, float x, float z) => (pv.centre - new Vector2(x, z)).sqrMagnitude < 1e-6f;
            foreach (var ce in st.Centres)
            {
                float yaw = ce.Joins(AquariumCiv.Sim.SquareCentres.Church) && church != null ? church.yaw
                          : ce.Joins(AquariumCiv.Sim.SquareCentres.Plaza) && plaza != null ? plaza.yaw : 0f;
                var mine = new List<ClearingData>(L.pavings);
                var f = L.FieldClearing(new Vector2(ce.x0, ce.z0), AquariumCiv.Sim.SquareCentre.Step, ce.nx, ce.nz, ce.edge,
                    new Vector2(ce.minX, ce.minZ), new Vector2(ce.maxX, ce.maxZ), yaw, ClearingKind.Cobble);
                foreach (var pv in mine)
                {
                    if (pv.Fielded || pv.lift > 0f) continue; // another centre; the plaza's cobbled middle stays its own slab on top
                    if (ce.Joins(AquariumCiv.Sim.SquareCentres.Town) && pv.Outlined && At(pv, st.GreenX, st.GreenZ))
                    {
                        pv.merged = true;
                        f.hole = pv.hole; f.holeR = pv.holeR;
                    }
                    else if (ce.Joins(AquariumCiv.Sim.SquareCentres.Church) && church != null && pv.Rect && pv.kind == ClearingKind.Cobble && At(pv, church.x, church.z))
                        pv.merged = true;
                    else if (ce.Joins(AquariumCiv.Sim.SquareCentres.Plaza) && plaza != null && pv.Rect && pv.kind == ClearingKind.Cobble && At(pv, plaza.x, plaza.z))
                        pv.merged = true; // step 3: the plaza is paved all over, one with the centre (no earth inset any more)
                }
            }
        }

        /// <summary>#862: a stall's counter as drawn (across, deep), and how far in from the plaza's edge its back stands.</summary>
        public const float StallW = AquariumCiv.Sim.TownStalls.StallW, StallD = AquariumCiv.Sim.TownStalls.StallD, StallInset = AquariumCiv.Sim.TownStalls.StallInset;

        /// <summary>#862 (B84.0): stalls a plaza holds at this population (Sim.TownStalls.PlazaStalls: 3 to 5).</summary>
        public static int StallsFor(int population) => AquariumCiv.Sim.TownStalls.PlazaStalls(population);
        /// <summary>Sign-off 2026-12-03: the stalls <paramref name="plaza"/> holds at this population (capped at what fits it, at least 1).</summary>
        public static int StallsFor(int population, Lot plaza) => AquariumCiv.Sim.TownStalls.PlazaStalls(population, plaza.w, plaza.d);

        /// <summary>#862 (B84.0): where the plaza's <paramref name="n"/> stalls stand, in its own frame (x across, z back from the open front at
        /// −z): 3 = one on each side wall and one at the back; 4 = two at the back; 5 = two on each side wall and one at the back (a counter
        /// is 0.26 u across, Pieces.MarketStall). Each counter faces the middle. World (position, yaw, width).</summary>
        /// <remarks>Tester 2026-12-07 (owner "ok"): with <paramref name="st"/> the spots are the settlement's, nudged in off the neighbouring
        /// buildings (Settlement.PlazaStallSpots), as the sim's walk grid has them; without one, the plain spots.</remarks>
        public static List<(Vector2 at, float yaw, float w)> PlazaStallSpots(Settlement st, Lot plaza, int n)
        {
            var r = new List<(Vector2, float, float)>();
            var local = st != null ? st.PlazaStallSpots(plaza, n) : new List<(float x, float z, bool side)>();
            if (st == null) foreach (var (lx, lz) in AquariumCiv.Sim.TownStalls.PlazaLocalSpots(plaza.w, plaza.d, n)) local.Add((lx, lz, AquariumCiv.Sim.TownStalls.IsSide(plaza.w, lx))); // #861 step 1: shared with the sim
            var rot = Quaternion.Euler(0f, plaza.yaw, 0f);
            var c = new Vector2(plaza.x, plaza.z);
            foreach (var (px, pz, side) in local)
            {
                var p = new Vector2(px, pz);
                var wp = rot * new Vector3(p.x, 0f, p.y);
                var at = c + new Vector2(wp.x, wp.z);
                // the counter faces straight across the plaza (its own wall's normal), not the exact middle
                // polish-p9 resume: was |x| > 0.6 hw (a narrow plaza's side counters faced the front); tester 2026-12-07: the spot's own side-ness (a nudged one keeps it)
                var inward = rot * new Vector3(side ? -Mathf.Sign(p.x) : 0f, 0f, side ? 0f : -1f);
                r.Add((at, Face(at, at + new Vector2(inward.x, inward.z)), StallW));
            }
            return r;
        }

        /// <summary>#862 (B84.0): the plaza's stalls, counters facing in (the customer side, local −z, toward the middle).</summary>
        static void PlazaStalls(BoxLayout L, Settlement st, Lot plaza, int n, int seed)
        {
            int placed = 0;
            L.groundPads.AddRange(st.PlazaStallPads(plaza, n)); // tester 2026-12-07 (owner "ok"): the stalls stand on levelled ground
            foreach (var (at, yaw, w) in PlazaStallSpots(st, plaza, n))
            {
                L.Add(PieceKind.Stall, at.x, at.y, yaw, w, StallD, Era.Town, 22000 + placed * 13 + (seed & 0xFF));
                placed++;
            }
        }

        /// <summary>
        /// The town's busiest main path (user 2026-10-30, #90: cobbles only on the busiest path, not every main path): of
        /// the path curves that reach path tier, the one whose path-tier cells carry the most wear (each counts at least
        /// <see cref="PathNet.TPath"/>, so a replay's paths that have since faded still count). Returns its path-tier
        /// skeleton cells and their eight neighbours (the smoothed curve's samples land within a cell of the skeleton), or
        /// null when there is no main path. <paramref name="prefer"/> (the last choice) wins ties up to
        /// <see cref="BusiestStickiness"/>, so the cobbles don't hop between two paths of about the same traffic.
        /// </summary>
        public static HashSet<int> BusiestPathCells(SiteMap map, List<PathCurve> curves, byte[] tiers, ICollection<int> prefer = null)
        {
            if (map == null || curves == null || tiers == null) return null;
            var wear = map.wear;
            PathCurve best = null;
            float bestScore = 0f;
            foreach (var c in curves)
            {
                float score = 0f;
                int mine = 0, kept = 0;
                foreach (int cell in c.cells)
                {
                    if (cell < 0 || cell >= tiers.Length || tiers[cell] < PathNet.PathTier) continue;
                    score += Mathf.Max(wear != null ? wear[cell] : 0f, PathNet.TPath);
                    mine++;
                    if (prefer != null && prefer.Contains(cell)) kept++;
                }
                if (mine == 0) continue;
                if (prefer != null && kept * 2 > mine) score *= BusiestStickiness;
                if (score > bestScore) { bestScore = score; best = c; }
            }
            if (best == null) return null;
            var set = new HashSet<int>();
            foreach (int cell in best.cells)
            {
                if (cell < 0 || cell >= tiers.Length || tiers[cell] < PathNet.PathTier) continue;
                int i = cell % SiteMap.NX, j = cell / SiteMap.NX;
                for (int dj = -1; dj <= 1; dj++)
                    for (int di = -1; di <= 1; di++)
                    {
                        int ii = i + di, jj = j + dj;
                        if (ii >= 0 && jj >= 0 && ii < SiteMap.NX && jj < SiteMap.NZ) set.Add(jj * SiteMap.NX + ii);
                    }
            }
            return set;
        }

        /// <summary>The last busiest path keeps its cobbles until another carries this much more traffic.</summary>
        public const float BusiestStickiness = 1.3f;

        /// <summary>The cobble hook (<see cref="Fill"/>'s <c>cobbled</c>) for the busiest path: its path-tier cells.</summary>
        public static Func<int, bool> BusiestCobbles(byte[] tiers, HashSet<int> busiest)
        {
            if (tiers == null || busiest == null) return null;
            return c => c >= 0 && c < tiers.Length && tiers[c] >= PathNet.PathTier && busiest.Contains(c);
        }

        /// <summary>The town's market stalls: an arc on the cobbled square on the market's side, facing the middle, kept
        /// off lots, water and the open well.</summary>
        static void MarketStalls(BoxLayout L, Settlement st, Vector2 green, int seed)
        {
            Lot market = null;
            foreach (var l in st.Lots) if (l.kind == LotKind.Market && !l.retired) { market = l; break; }
            if (market == null) return;
            var toMarket = new Vector2(market.x, market.z) - green;
            float a0 = toMarket.sqrMagnitude > 1e-6f ? Mathf.Atan2(toMarket.y, toMarket.x) : 0f;
            var map = st.Map;
            for (int k = 0, placed = 0; k < 7 && placed < TownStalls; k++)
            {
                // 0, +1, -1, +2, -2...: the arc grows from the market's side both ways.
                int step = (k + 1) / 2 * (k % 2 == 1 ? 1 : -1);
                float a = a0 + step * 1.0f; // ~0.3 u apart on the arc: stalls and their crates never touch
                var p = green + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (SiteMap.GreenR * 0.74f);
                float yaw = Face(p, green);
                if (!StallSpot(st, map, p) || !StallClearOfLots(st, p, yaw)) continue;
                L.Add(PieceKind.Stall, p.x, p.y, yaw, 0.3f, 0.22f, Era.Town, 22000 + placed * 13 + (seed & 0xFF));
                placed++;
            }
        }

        static bool StallNear(BoxLayout L, Vector2 p)
        {
            foreach (var q in L.pieces) if (q.kind == PieceKind.Stall && Vector2.Distance(q.Pos, p) < 0.24f) return true;
            return false;
        }

        static bool StallSpot(Settlement st, SiteMap map, Vector2 p)
        {
            int c = SiteMap.CellAt(p.x, p.y);
            if (c < 0 || map.Water(c) || map.lot[c] != 0) return false;
            foreach (var l in st.Lots)
                if (!l.retired && (l.open || l.kind == LotKind.Well) && Vector2.Distance(p, new Vector2(l.x, l.z)) < 0.3f) return false;
            return true;
        }

        /// <summary>Tester 2026-12-04: how far a town stall's drawn parts reach in its own frame (front at −z): the counter's footprint
        /// (<see cref="StallW"/> × <see cref="StallD"/>, the back stock inside it) plus the level crates StallProps sets out in front.
        /// #922: the crates now stand at the front corners and reach 0.133 (Pieces.StallCrateZ); the room is kept as it was, so no
        /// layout moves.</summary>
        public const float StallFrontReach = 0.175f;

        /// <summary>Tester 2026-12-04: does a green-rim stall at <paramref name="p"/> facing <paramref name="yaw"/> keep its whole drawn
        /// footprint (not only its middle's cell) off every standing lot? The middle-cell test let a stall's side or back stand in a house.</summary>
        public static bool StallClearOfLots(Settlement st, Vector2 p, float yaw)
        {
            float depth = StallD * 0.5f + StallFrontReach, mid = (StallD * 0.5f - StallFrontReach) * 0.5f; // local z of the drawn middle
            float r = yaw * Mathf.Deg2Rad;
            float cx = p.x + mid * Mathf.Sin(r), cz = p.y + mid * Mathf.Cos(r);
            foreach (var l in st.Lots)
            {
                if (l.retired || l.open || l.kind == LotKind.Plaza || l.kind == LotKind.ChurchSquare) continue;
                if (SiteMap.RectGap(cx, cz, yaw, StallW, depth, l.x, l.z, l.yaw, l.w, l.d) < 0.01f) return false;
            }
            return true;
        }

        static bool TreeSpot(SiteMap map, Vector2 p)
        {
            if (Mathf.Abs(p.x) > Land.HX - 0.14f || !Land.InZ(p.y, 0.14f)) return false;
            int c = SiteMap.CellAt(p.x, p.y);
            if (c < 0 || map.Water(c) || map.Green(c)) return false;
            // A crown is ~0.2 u across: no lot within two cells (tester #33: a hut squeezed into the woods), no path or
            // channel in the cells round it.
            int i = SiteMap.I(c), j = SiteMap.J(c);
            for (int dj = -2; dj <= 2; dj++)
                for (int di = -2; di <= 2; di++)
                {
                    int ni = i + di, nj = j + dj;
                    if (ni < 0 || nj < 0 || ni >= SiteMap.NX || nj >= SiteMap.NZ) continue;
                    int nc = SiteMap.Index(ni, nj);
                    if (map.lot[nc] != 0 && di * di + dj * dj <= 5) return false;
                    if (Mathf.Abs(di) <= 1 && Mathf.Abs(dj) <= 1 && (map.Canal(nc) || map.tier[nc] >= PathNet.Trail)) return false;
                }
            return true;
        }

        static bool OpenSpot(SiteMap map, Vector2 p)
        {
            int c = SiteMap.CellAt(p.x, p.y);
            if (c < 0 || map.Water(c) || map.tier[c] >= PathNet.PathTier) return false;
            int i = SiteMap.I(c), j = SiteMap.J(c);
            for (int dj = -1; dj <= 1; dj++)
                for (int di = -1; di <= 1; di++)
                {
                    int ni = i + di, nj = j + dj;
                    if (ni >= 0 && nj >= 0 && ni < SiteMap.NX && nj < SiteMap.NZ && map.lot[SiteMap.Index(ni, nj)] != 0) return false; // not against a wall
                }
            return true;
        }

        // ---------------- people ----------------
        static void People(BoxLayout L, SimCore sim, Settlement st, Func<Lot, Era> eraOf, Vector2 green, Lot camp, bool campFire)
        {
            int budget = Mathf.Clamp(sim.State.population, 3, MaxPeople);
            void V(Vector2 p, float yaw, Era e, int seed, bool kid = false, PropKind prop = PropKind.None, PropSlot slot = PropSlot.Hand)
            {
                if (L.villagers.Count >= budget) return;
                if (Mathf.Abs(p.x) > Land.HX - 0.12f || !Land.InZ(p.y, 0.12f) || st.WaterAt(p.x, p.y)) return;
                L.Villager(p, yaw, e, seed, kid, -1, prop, slot);
            }
            Era greenEra = eraOf(null);

            // Round the fire (camp) or the well / the green.
            if (campFire)
            {
                var fire = new Vector2(camp.x, camp.z);
                for (int i = 0; i < 6; i++)
                {
                    float a = i / 6f * Mathf.PI * 2f + 0.9f;
                    var p = fire + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.3f;
                    V(p, Face(p, fire), Era.Camp, 100 + i, kid: i == 3);
                }
            }
            else
            {
                var centre = green;
                foreach (var l in st.Lots) if (l.kind == LotKind.Well && l.open && !l.retired) { centre = new Vector2(l.x, l.z); break; }
                for (int i = 0; i < 3; i++)
                {
                    float a = i / 3f * Mathf.PI * 2f + 0.5f;
                    var p = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.3f;
                    V(p, Face(p, centre), greenEra, 100 + i, prop: i == 0 ? PropKind.Pot : PropKind.None, slot: PropSlot.Head);
                }
            }

            // At work: fields, the mill, the market, the workshops.
            foreach (var l in st.Lots)
            {
                if (l.retired) continue;
                var e = eraOf(l);
                int s = 1000 + l.id * 8;
                switch (l.kind)
                {
                    case LotKind.Farm:
                        V(Local(l, l.w * 0.15f, l.d * 0.05f), l.yaw + 90f, e, s, prop: e == Era.Camp ? PropKind.Basket : PropKind.Hoe);
                        break;
                    case LotKind.Pasture:
                    case LotKind.Orchard:
                        V(Local(l, 0f, -l.d / 2f - 0.08f), l.yaw + 180f, e, s, prop: PropKind.Basket);
                        break;
                    case LotKind.Lumbermill:
                    case LotKind.TimberYard:
                        V(Local(l, l.w * 0.3f, -l.d / 2f - 0.09f), l.yaw + 150f, e, s, prop: PropKind.Axe);
                        break;
                    case LotKind.Market:
                        V(Local(l, -0.1f, -l.d / 2f - 0.1f), l.yaw + 180f, e, s, prop: PropKind.Basket);
                        V(Local(l, 0.12f, -l.d / 2f - 0.12f), l.yaw, e, s + 1);
                        break;
                    case LotKind.Tavern:
                    case LotKind.Smithy:
                    case LotKind.Watermill:
                    case LotKind.Dyer:
                    case LotKind.Workshop:
                    case LotKind.Kiln:
                    case LotKind.Quarry:
                    case LotKind.Jetty:
                        V(new Vector2(l.doorX, l.doorZ), l.yaw, e, s, prop: l.kind == LotKind.Quarry ? PropKind.Log : PropKind.None, slot: PropSlot.Shoulder);
                        break;
                }
            }

            // At home: one at every door, now and then a kid beside them.
            int n = 0;
            foreach (var l in st.Lots)
            {
                if (l.retired || !Encyclopedia.IsHome(l.kind) || l.kind == LotKind.Smithy || l.kind == LotKind.Workshop || l.kind == LotKind.Dyer || l.kind == LotKind.Kiln) continue;
                var e = eraOf(l);
                var door = new Vector2(l.doorX, l.doorZ);
                V(door, l.yaw, e, 1000 + l.id * 8 + 2, prop: n % 4 == 1 ? PropKind.Bundle : PropKind.None, slot: PropSlot.Back);
                if (n % 3 == 0) V(Local(l, l.w * 0.35f, -l.d / 2f - 0.1f), l.yaw + 30f, e, 1000 + l.id * 8 + 3, kid: true);
                n++;
            }

            // Kids in the family yards, then the rest out on the green.
            foreach (var y in st.Yards)
                if (y.count > 0) V(new Vector2(y.x, y.z), y.id * 47f, sim.State.era, 5000 + y.id * 4, kid: true);
            for (int i = 0; L.villagers.Count < budget && i < MaxPeople * 2; i++)
            {
                float a = STerrain.Hash3(sim.State.seed, i, 81) * Mathf.PI * 2f, r = SiteMap.GreenR * (0.45f + 0.5f * STerrain.Hash3(sim.State.seed, i, 82));
                var p = green + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                if (campFire && Vector2.Distance(p, new Vector2(camp.x, camp.z)) < 0.24f) continue;
                bool byWell = false; // keep clear of the well and the other wells' footprints
                foreach (var l in st.Lots)
                    if (l.kind == LotKind.Well && !l.retired && Vector2.Distance(p, new Vector2(l.x, l.z)) < 0.24f) { byWell = true; break; }
                if (byWell) continue;
                V(p, STerrain.Hash3(sim.State.seed, i, 83) * 360f, greenEra, 9000 + i, kid: i % 3 == 1, prop: i % 5 == 2 ? PropKind.Bundle : PropKind.None, slot: PropSlot.Back);
            }
        }
    }

    /// <summary>#644 (playtest, the user 2026-11-13): what a sown field shows in each season. Spring: green shoots; summer and autumn:
    /// the wheat; winter: bare brown furrows. A field resting this rotation stays fallow all year.</summary>
    public static class FieldCrop
    {
        public static CropKind InSeason(CropKind rotation, AquariumCiv.Life.Season s)
        {
            if (rotation != CropKind.Wheat && rotation != CropKind.Sprout) return rotation;
            return s switch
            {
                AquariumCiv.Life.Season.Winter => CropKind.Fallow,
                AquariumCiv.Life.Season.Spring => CropKind.Sprout,
                _ => CropKind.Wheat,
            };
        }
    }
}
