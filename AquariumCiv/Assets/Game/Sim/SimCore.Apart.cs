using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim
{
    /// <summary>The kinds of camp an apart group keeps (#231). The view dresses each one.</summary>
    public static class ApartKind
    {
        public const string WoodsCamp = "woods_camp";   // a fire and a lean-to in the far woods (camp_travellers' "full packs")
        public const string MeadowCamp = "meadow_camp"; // #578: the same camp out on open grass (camp_travellers when there are no woods)
        public const string PondCamp = "pond_camp";     // #578: the same camp on dry ground by the pond
        public const string ShoreHut = "shore_hut";     // a hut on the far shore of the pond (village_hill_family's "a home across the pond")
    }

    /// <summary>
    /// Strangers who live apart in the box (#231): real people (named, traited, ageing, mortal) with a home spot and a tiny camp,
    /// who are not the settlement's: not in <see cref="SimState.notables"/>, the population, the jobs, the roles or the housing.
    /// Saved with the box.
    /// </summary>
    [Serializable]
    public class ApartGroup
    {
        public int id;
        public int dilemmaId;               // the dilemma whose answer put them here
        public string kind = "";            // ApartKind
        public string family = "";
        public float x, z;                  // the home spot, in box coordinates (the same as Building.x/z)
        public int cell = -1;               // the SiteMap cell of the spot (-1 when settling is off)
        public long sinceMonth;
        // #578: the travellers (an option with joins): carry wood to their stash, and walk in and join the village
        public bool joins;
        public int joinState;               // 0 = not joining, 1 = due (the village is made, or the new house stands): the view starts the walk at a calm, watched moment, 2 = walking in now, 3 = waits for the next new house (answered in a village)
        public long joinMonth;              // the month joinState became 2
        public int joinAfterId;             // joinState 1: a house with an id above this is a new one
        public int woodLoads;               // loads of logs their people have set on the camp's pile
        public bool firstLoadTold;
        public List<Notable> members = new List<Notable>();
        /// <summary>#404: this group builds (or keeps) the Keeper's lookout tower, begun in <see cref="towerFrom"/>, standing at towerX/Z.</summary>
        public bool tower, towerDone;
        public long towerFrom;
        public float towerX, towerZ;

        public bool AnyAlive => members.Any(n => n.alive);
    }

    public partial class SimCore
    {
        /// <summary>For the view (#231 phase 2): every apart group, with its people (alive or not), its spot and its kind of camp.</summary>
        public IReadOnlyList<ApartGroup> ApartGroups => State.apartGroups;

        /// <summary>Where a group of <paramref name="kind"/> would make its home if it settled now (the same pick as <see cref="ApartSpot"/>).
        /// Read-only: the choice scene (#231 phase 2) stands the strangers facing it before the Keeper answers.</summary>
        public (float x, float z) ApartSpotPreview(string kind)
        {
            var g = new ApartGroup { kind = kind ?? ApartKind.WoodsCamp };
            ApartSpot(g);
            return (g.x, g.z);
        }


        // ---- #539: the camp keeps clear of where the eco pond WILL be (PondShore.FutureWater), not just where it is today
        /// <summary>Box units past the pond's full basin that a woods camp's centre keeps (its footprint reach, and the fire's pool, stay dry).</summary>
        public const float WoodsPondMargin = 0.3f;
        /// <summary>Box units past the full basin that a shore hut keeps: near the water, on ground that stays dry.</summary>
        public const float ShorePondMargin = 0.1f;
        /// <summary>How far from the basin's edge a shore hut may stand.</summary>
        public const float ShoreHutReach = 0.4f;
        [NonSerialized] EcoLand maskLand; [NonSerialized] float maskMargin = -1f; [NonSerialized] bool[] maskCells;

        /// <summary>The cached future-water mask for <paramref name="margin"/> (null with the ecology off).</summary>
        public bool[] FutureWaterMask(float margin)
        {
            if (!EcologyOn) return null;
            var land = EcoGround;
            if (land == null) return null;
            if (maskCells == null || maskLand != land || Math.Abs(maskMargin - margin) > 1e-5f) { maskCells = PondShore.FutureWater(land, margin); maskLand = land; maskMargin = margin; }
            return maskCells;
        }

        /// <summary>Where a camp of <paramref name="kind"/> is drawn: <see cref="ApartSpots.FreeSpot"/> with the pond's full extent kept clear
        /// (a woods camp: footprint plus <see cref="WoodsPondMargin"/>; a shore hut only <see cref="ShorePondMargin"/> round the centre).
        /// A camp the water would reach moves back to dry ground.</summary>
        public (float x, float z) ApartCampSpot(float x, float z, string kind, out bool moved)
        {
            bool shore = kind == ApartKind.ShoreHut;
            var avoid = FutureWaterMask(shore ? ShorePondMargin : WoodsPondMargin);
            return ApartSpots.FreeSpot(Settlement?.Map, x, z, out moved, ApartSpots.Footprint, shore, avoid, shore ? 0.1f : ApartSpots.Footprint);
        }

        /// <summary>#863 (feedback: when the village became a town the outside groups' homes all moved to one spot, then back): a camp
        /// that has to move (the town grew over its spot) also keeps <see cref="ApartSpots.Footprint"/> x 2 clear of the other groups' camps
        /// (<paramref name="others"/>); it took the nearest free ground on its own, and two pushed camps took the same. A camp on its own
        /// home spot stays, wherever the others are.</summary>
        public (float x, float z) ApartCampSpot(float x, float z, string kind, out bool moved, System.Collections.Generic.IReadOnlyList<(float x, float z)> others)
        {
            var at = ApartCampSpot(x, z, kind, out moved);
            if (!moved || others == null || others.Count == 0) return at;
            bool shore = kind == ApartKind.ShoreHut;
            var water = FutureWaterMask(shore ? ShorePondMargin : WoodsPondMargin);
            var mask = water != null ? (bool[])water.Clone() : new bool[SiteMap.N];
            float keep = ApartSpots.Footprint * 2f;
            for (int c = 0; c < SiteMap.N && c < mask.Length; c++)
            {
                float cx = SiteMap.CXc(c), cz = SiteMap.CZc(c);
                foreach (var o in others) if ((cx - o.x) * (cx - o.x) + (cz - o.z) * (cz - o.z) < keep * keep) { mask[c] = true; break; }
            }
            return ApartSpots.FreeSpot(Settlement?.Map, x, z, out moved, ApartSpots.Footprint, shore, mask, shore ? 0.1f : ApartSpots.Footprint);
        }

        /// <summary>#960: the layout of a camp drawn at (x, z) (<see cref="ApartSpots.Layout"/>): its back away from the settlement's green
        /// (a shore hut with water near: away from the water, as the view faces it), every piece inside the glass margin.
        /// <paramref name="wet"/>: ground the cutter can't stand on (null: the site map's water).</summary>
        public ApartSpots.CampLayout ApartLayout(float x, float z, string kind, Func<float, float, bool> wet = null)
        {
            var map = Settlement?.Map;
            var w = ApartSpots.WaterWay(map, x, z);
            float bx, bz;
            if (kind == ApartKind.ShoreHut && (w.x != 0f || w.z != 0f)) { bx = -w.x; bz = -w.z; }
            else
            {
                bx = x - (map != null ? map.greenX : 0f); bz = z - (map != null ? map.greenZ : 0f);
                if (bx * bx + bz * bz <= 1e-4f) { bx = 0f; bz = 1f; }
            }
            if (wet == null && map != null) wet = (px, pz) => { int c = SiteMap.CellAt(px, pz); return c < 0 || map.Water(c); };
            return ApartSpots.Layout(kind, x, z, bx, bz, wet);
        }

        /// <summary>Debug cheat (#539): a couple of strangers settle apart now, as if a dilemma had sent them (no dice).</summary>
        public ApartGroup DebugSettlersArrive(string kind, bool joins = false)
        {
            var d = new Dilemma { id = 900000 + State.apartGroups.Count + (int)(State.month % 1000), month = State.month, state = DilemmaState.Answered };
            StrangersApart(d, 2, kind, joins);
            return State.apartGroups[State.apartGroups.Count - 1];
        }

        /// <summary>The apart group a dilemma's answer made, or null.</summary>
        public ApartGroup ApartOf(Dilemma d) => d == null ? null : State.apartGroups.FirstOrDefault(g => g.dilemmaId == d.id);

        /// <summary>The strangers settle apart: made as for joining (named, a couple), then taken out of the settlement's people and
        /// given a home spot and a camp. Nothing in the economy changes.</summary>
        void StrangersApart(Dilemma d, int count, string kind, bool joins = false)
        {
            var s = State;
            var made = MakeStrangers(d, count, out string family);
            foreach (var n in made) s.notables.Remove(n);
            var g = new ApartGroup { id = (s.apartGroups.Count == 0 ? 0 : s.apartGroups.Max(x => x.id)) + 1, dilemmaId = d.id, kind = kind, family = family, sinceMonth = s.month, members = made, joins = joins };
            ApartSpot(g);
            if (joins && s.era >= Era.Village) { g.joinState = 3; g.joinAfterId = s.buildings.Count == 0 ? 0 : s.buildings.Max(b => b.id); } // answered in a village: they join at the next new house
            s.apartGroups.Add(g);
            string names = string.Join(" and ", made.Select(n => n.name));
            string home = kind == ApartKind.ShoreHut ? "built a hut on the far shore of the pond" : "made a camp " + ApartWhere(kind);
            Chronicle("newcomer", $"The {family} family, {names}, wandered in from a far-away tank and {home}.", 0.7f, -1);
        }

        /// <summary>Monthly: the people who live apart age with the calendar and die of old age like anyone. No dice; nothing when there are none.</summary>
        void ApartStep()
        {
            var gs = State.apartGroups;
            if (gs == null || gs.Count == 0) return;
            TowerStep(); // #404
            JoinStep(); // #578
            float step = Config.notableAgeFactor / SimConfig.MonthsPerYear;
            foreach (var g in gs)
                foreach (var n in g.members)
                {
                    if (!n.alive) continue;
                    n.age += step;
                    if (n.age < n.lifespan) continue;
                    n.alive = false;
                    n.diedMonth = State.month;
                    string where = g.kind == ApartKind.ShoreHut ? "of the far shore" : g.kind == ApartKind.MeadowCamp ? "of the far meadow" : g.kind == ApartKind.PondCamp ? "of the pond camp" : "of the far woods";
                    Chronicle("death", $"{n.FullName} {where} died of old age at {Math.Floor(n.age)}.", 0.6f, -1);
                }
        }

        /// <summary>The home spot: for a woods camp, the open cell farthest from the green that has the most forest round it; for a shore
        /// hut, the open cell beside the pond farthest from the green (else as a woods camp). Open: no lot, no yard ring, no pond,
        /// green, canal, commons, yard or rock, and not hard against the glass. Read-only on the map (nothing is reserved). With
        /// settling off, a fixed far corner.</summary>
        void ApartSpot(ApartGroup g)
        {
            var map = Settlement?.Map;
            if (map == null)
            {
                g.x = -Terrain.HX * 0.75f; g.z = Terrain.CZ + (g.kind == ApartKind.ShoreHut ? -Terrain.HZ * 0.7f : Terrain.HZ * 0.7f);
                return;
            }
            const byte block = SiteMap.FCanal | SiteMap.FGreen | SiteMap.FCommons | SiteMap.FYard | SiteMap.FRock;
            // #539: on a living-land box the pond grows: never within reach of its full basin (a woods camp well clear; a shore hut just
            // outside it, with the water close by)
            bool shoreHut = g.kind == ApartKind.ShoreHut, pondCamp = g.kind == ApartKind.PondCamp, meadow = g.kind == ApartKind.MeadowCamp;
            bool[] woodsKeep = null, shoreKeep = null, shoreNear = null;
            if (EcologyOn)
            {
                woodsKeep = PondShore.FutureWater(EcoGround, WoodsPondMargin + ApartSpots.Footprint);
                if (shoreHut) { shoreKeep = PondShore.FutureWater(EcoGround, ShorePondMargin); shoreNear = PondShore.FutureWater(EcoGround, ShoreHutReach); }
                else if (pondCamp) { shoreKeep = woodsKeep; shoreNear = PondShore.FutureWater(EcoGround, WoodsPondMargin + ApartSpots.Footprint + ShoreHutReach); } // #578: dry ground, close to the water
            }
            int best = -1; float bestScore = float.MinValue;
            for (int pass = shoreHut || pondCamp ? 0 : 1; pass < 2 && best < 0; pass++)
                for (int c = 0; c < SiteMap.N; c++)
                {
                    int i = SiteMap.I(c), j = SiteMap.J(c);
                    if (i < 3 || j < 3 || i >= SiteMap.NX - 3 || j >= SiteMap.NZ - 3) continue;
                    if (map.pond[c] || map.lot[c] != 0 || map.ring[c] != 0 || (map.flags[c] & block) != 0 || map.Reserved(c)) continue;
                    if (pass == 0 && shoreKeep != null) { if (shoreKeep[c] || !shoreNear[c]) continue; }
                    else if (woodsKeep != null && woodsKeep[c]) continue;
                    float dx = SiteMap.CXc(c) - map.greenX, dz = SiteMap.CZc(c) - map.greenZ;
                    float score = (float)Math.Sqrt(dx * dx + dz * dz);
                    if (pass == 0)
                    {
                        bool shore = shoreKeep != null || map.pond[c - 1] || map.pond[c + 1] || map.pond[c - SiteMap.NX] || map.pond[c + SiteMap.NX];
                        if (!shore) continue;
                    }
                    else
                    {
                        int forest = 0;
                        for (int dj = -1; dj <= 1; dj++) for (int di = -1; di <= 1; di++) if (map.Forest(c + dj * SiteMap.NX + di)) forest++;
                        score += forest * (meadow ? -0.4f : 0.2f); // #578: a meadow camp is out on open grass
                    }
                    if (score > bestScore) { bestScore = score; best = c; }
                }
            if (best < 0) { g.x = -Terrain.HX * 0.75f; g.z = Terrain.CZ + Terrain.HZ * 0.7f; return; }
            g.cell = best;
            g.x = SiteMap.CXc(best);
            g.z = SiteMap.CZc(best);
        }
    }
}
