using System;
using System.Collections.Generic;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>What stands on a lot: the look and siting rules, not the economy's role. Saved as an int, so the order
    /// is fixed: new kinds go at the end. One economy type can stand on several kinds (a Workshop is a watermill, a
    /// smithy, a dyer's yard...), and the view dresses each kind by era (a camp's Farm is gathering grounds).</summary>
    public enum LotKind
    {
        Camp, Hut, Farm, Lumbermill, Well, Windmill, Market, Tavern, Church,
        Watermill, Smithy, Dyer, Cottage, Shop, Workshop, Guildhall,
        /// <summary>A family's barn, byre or shed across its yard (no economy building; see Settlement.Outbuildings).</summary>
        Outbuilding,
        Pasture, Orchard, Jetty, Quarry, Kiln, TimberYard,
        Bakery,
        /// <summary>#862 (B84.0): the town's market plaza, an open square beside the market hall where the stalls stand. No economy
        /// building (buildingId 0); it claims its cells so homes and fields go round it. Appended last so the saved ints stay.</summary>
        Plaza,
        /// <summary>#861 (B83.0): the church's own paved square in front of its door (about 1.1 x 0.9 u): the long table, the dance and the
        /// waiting rows on a church day. No economy building; it claims its cells (homes and fields go round it) but people walk on it
        /// (PathNet.Passable). Appended last so the saved ints stay.</summary>
        ChurchSquare,
        /// <summary>#431 (B18.a): the village's duck pen, a ring of woven stakes at the pond's edge with a gate toward the water. No economy
        /// building; a lot of its own above the flood line (Settlement.EnsurePens). Appended after the plaza so the saved ints stay
        /// (#861's ChurchSquare, merged first, goes before it).</summary>
        DuckPen,
        /// <summary>#431 (B18.b): the village's fish pond, a small pool dug beside the pond (or off a canal), its cut closed with stones.
        /// No economy building; a lot of its own above the flood line. Appended last.</summary>
        FishPond,
        /// <summary>#432 (B19): the weir, a fence of stakes across the canal where it leaves the pond, a woven basket trap in its gap. No
        /// economy building; an open lot on the water (it claims no cells, so the canal still flows and every path still crosses: Settlement.AddWeirLot).
        /// Appended after the fish pond so the saved ints stay.</summary>
        Weir,
        /// <summary>#861 step 2b (branch vs/861-step2b-townhouses, for the owner to compare): a house on the church square or the plaza, its
        /// front and door toward it, that a young household moved into out of a crowded family home (Settlement.Townhouses.cs). A normal
        /// full-size home of the town (the view dresses it as the era's home); no economy building (the economy's 20 slots are untouched).
        /// Appended last so the saved ints stay.</summary>
        SquareHome,
        /// <summary>#878 (B91; decisions.md 2026-12-09): the town's smokehouse and tannery, one of each per town, laid out at the first year's turn after the box becomes
        /// a town (and, for an older town, by the settle migration to 5). No economy building (the economy's slots are untouched): an added lot
        /// (Settlement.EnsureTownWork) that claims its cells. They take the work of the camp's fish rack, hide rack and drying mat. Appended last
        /// so the saved ints stay.</summary>
        Smokehouse, Tannery,
    }

    /// <summary>#893 (#686, decisions 2026-12-04): the two house sets every box mixes. A: historic (wattle hut, timber frame, jettied
    /// town house). C: northern (turf hut, plank longhouse, painted board house). Saved as an int: new sets go at the end.</summary>
    public enum HouseSet { A, C }

    /// <summary>#893: one change of a home's look, for the time-lapse (<see cref="Settlement.LookAt"/>; not the History's per-building <see cref="AquariumCiv.Sim.LookChange"/>, which moves every building to the era at once): from <see cref="month"/> on the
    /// lot shows <see cref="set"/> in <see cref="era"/>'s look <see cref="look"/>. A home's first entry is the month it was built.</summary>
    [Serializable]
    public class HouseLookChange
    {
        public int lot;
        public long month;
        public HouseSet set;
        public Era era;
        public int look;
    }

    /// <summary>An oriented rect on the ground (centre, yaw in degrees as for a lot, width across the front, depth along it).</summary>
    public readonly struct Footprint
    {
        public readonly float x, z, yaw, w, d;
        public Footprint(float x, float z, float yaw, float w, float d) { this.x = x; this.z = z; this.yaw = yaw; this.w = w; this.d = d; }
    }

    /// <summary>A claimed lot: an oriented rectangle whose front (local −z) faces its door. Lots never move: an era
    /// change rebuilds on the same lot.</summary>
    [Serializable]
    public class Lot
    {
        public int id;               // ≥ 1 (0 = none everywhere)
        public int buildingId;       // the economy's building on it; 0 for yard outbuildings
        public LotKind kind;
        public float x, z, yaw, w, d;
        public long foundedMonth;
        public int nudgeId;          // the Keeper's shaping this answered (0 = none)
        public bool retired;         // cleared at an era moment (the camp hearth)
        public bool open;            // stands on the green without claiming cells (the hearth, the first well)
        public int door = -1;        // the cell just outside the front, joined to the path network
        public float doorX, doorZ;
        public int yard;             // the family yard it belongs to (0 = none)
        // #893 (#686 house looks): a home's look. Only homes (Encyclopedia.IsHome) carry one; lookMonth -1 = no look (not a home, or a
        // save from before #893 until its migration). See Settlement.HouseLooks.cs.
        /// <summary>The house set it is drawn in (A historic, C northern), rolled when it is built with the box's lean.</summary>
        public HouseSet houseSet;
        /// <summary>Which of its era's two looks it shows: 0 the first (rough) look, 1 the second.</summary>
        public int look;
        /// <summary>The era whose look it shows. At an era change a house keeps its look until its turn comes, so this can be behind the
        /// box's era (a village hut in a town).</summary>
        public Era lookEra;
        /// <summary>The month it took its current look (built or upgraded); -1 = no look.</summary>
        public long lookMonth = -1;

        /// <summary>World direction of the lot's front (local −z after yaw).</summary>
        public void Front(out float fx, out float fz)
        {
            float r = yaw * (MathF.PI / 180f);
            fx = -MathF.Sin(r); fz = -MathF.Cos(r);
        }
    }

    /// <summary>A family's shared yard (the cluster village, Growth Lab round 2): 2–4 homes round it, a barn across it.
    /// Yards never move.</summary>
    [Serializable]
    public class Yard
    {
        public int id;
        public float x, z, r;
        public int cap, count;       // homes the family builds here, homes standing
        public long foundedMonth, lastJoinMonth;
        public bool ringHeld;        // the land round the yard still waits for the family
        public int outbuildingLot;   // the barn's lot (0 = none yet)
    }

    /// <summary>A household head's assigned home lot.</summary>
    [Serializable]
    public class HomeAssign
    {
        public int head, lot;
    }

    /// <summary>#861 step 2b: a young household's move out of a crowded family home into a house: when, whose household (its
    /// head and the partner, -1 none), the old home's lot, the new one's, and the parent whose house they left (-1 none).</summary>
    [Serializable]
    public class MoveOut
    {
        public long month;
        public int head, partner = -1, fromLot, toLot, parent = -1;
    }

    /// <summary>A notable family's yard.</summary>
    [Serializable]
    public class FamilyYard
    {
        public string family;
        public int yard;
    }

    /// <summary>Land kept open for good (a meadow or orchard): never built on, except where the Keeper shapes it.</summary>
    [Serializable]
    public class Commons
    {
        public float x, z, r;
    }

    /// <summary>
    /// The settlement's placement results, stored in the save (decisions.md 2026-10-29: layouts differ slightly between
    /// Mono and .NET, so results are never re-derived). Grids are the 60 × 44 site grid of 0.1 u (research 08 §3.2);
    /// the static land (height, slope, pond, base fertility) comes from <see cref="terrain"/> and is not stored.
    /// </summary>
    [Serializable]
    public class SettleState
    {
        /// <summary>1: placement (2026-10-29). 2 (#862): a town with a market hall gets its plaza once on load (<see cref="Settlement"/>'s
        /// migration steps, which only add). 3 (#861): a box with a church gets its church square once on load, where the ground in
        /// front of the door is free. 4 (#893): every home gets its house set and look (the set from the lot and the box's lean, the era's
        /// first look, since it was founded), once on load. 5 (#878): a town gets its smokehouse and tannery once on load, where the land
        /// has room (only adds). 6 (#979): a box with no church yet keeps ground for it beside the green, once on load (a box with one keeps
        /// its church and square).</summary>
        public const int Version = 6;
        /// <summary>0 = not settled yet: a save from before placement (migrated from slots once) or settling is off.</summary>
        public int version;
        public int terrain;              // TerrainSpec preset
        /// <summary>Per cell: SiteMap.F* bits (canal, forest, laid, green, commons, yard, meadow, rock).</summary>
        public byte[] flags;
        /// <summary>Per cell: 0 none, 1 trail, 2 path, 3 road (PathNet).</summary>
        public byte[] tier;
        public float[] wear;
        /// <summary>Walked direction per cell as a doubled angle (cos 2θ, sin 2θ): gives frontage its yaw.</summary>
        public float[] dirC, dirS;
        /// <summary>Per cell: the lot id covering it (0 = open).</summary>
        public int[] lot;
        /// <summary>Per cell: the yard whose family still holds this land (0 = none).</summary>
        public int[] ring;
        /// <summary>Per cell: month + 1 when it last became a path of any tier (0 = no path now).</summary>
        public int[] pathMonth;
        public List<Lot> lots = new List<Lot>();
        public List<Yard> yards = new List<Yard>();
        public List<Commons> commons = new List<Commons>();
        public int nextLotId = 1;
        /// <summary>The home each household head was given (Settlement.HomeOf): kept while the lot stands.</summary>
        public List<HomeAssign> homes = new List<HomeAssign>();
        /// <summary>The yard each notable family lives round, fixed when first chosen (Settlement.YardOfFamily).</summary>
        public List<FamilyYard> familyYards = new List<FamilyYard>();
        /// <summary>Buildings (in SimState.buildings order) already offered a lot.</summary>
        public int processed;
        /// <summary>Months in which some building waited for a lot (the box is full; feeds the town's peak).</summary>
        public int noLotMonths;
        /// <summary>The month a build first found no good lot, while it still waits (-1 = nothing waits).</summary>
        public long noLotSince = -1;
        /// <summary>Lots ever refused (a build that found nothing on its first try).</summary>
        public int noLotBuilds;
        /// <summary>#861 step 2b: the young households that moved out of a crowded family home into a house on a square, in order
        /// (Settlement.Townhouses.cs). Old saves: empty (nothing moves on load).</summary>
        public List<MoveOut> moves = new List<MoveOut>();

        // ---- #979 (research 39 §4): the church beside the green ----
        public const int ChurchGroundUnchosen = 0, ChurchGroundKept = 1, ChurchGroundNone = 2, ChurchGroundRim = 3; // #1057: Rim = the church joins the green when it is built (no ground held for it)
        /// <summary>#979: <see cref="ChurchGroundKept"/>: ground beside the green is kept for the church from the founding (its footprint
        /// below, its forecourt from the door to the green's rim): every other lot keeps off it, the church takes it, and the market plaza
        /// lies against the green too. <see cref="ChurchGroundNone"/>: the old rule (#861: the church where a square of its own fits).
        /// Old saves: chosen once on load (version 6).</summary>
        public int churchGround;
        /// <summary>#979: the kept church ground: middle, yaw (its door faces the green's middle), width, depth.</summary>
        public float cgX, cgZ, cgYaw, cgW, cgD;
        /// <summary>#1057 prototype: room kept on the green's rim for the market hall (its stalls' ground between it and the green), once
        /// homes leave little room there; till the hall stands it is green.</summary>
        public bool mgKept;
        public float mgX, mgZ, mgYaw, mgW, mgD;
        /// <summary>#1057: the head count the grown green was last drawn for (at the season's turn: the green grows by the season, and a box
        /// loaded mid-season draws the same one). -1: not yet (the live count).</summary>
        public int greenPop = -1;

        // ---- #893 (#686): house looks (Settlement.HouseLooks.cs) ----
        /// <summary>The founders' lean: the house set most homes of this box are built in (<see cref="HouseSet"/> as an int), fixed when
        /// the box is founded, from its seed. -1 = not yet (a save from before #893 until its migration).</summary>
        public int lean = -1;
        /// <summary>The home next in line for its new look (its material pile by the door), waiting for the Keeper to watch it; 0 = none.</summary>
        public int lookPendingLot;
        /// <summary>The month <see cref="lookPendingLot"/> became next in line (-1 = none). The pace counts from here.</summary>
        public long lookPendingMonth = -1;
        /// <summary>The month the last home became next in line for its era's second look (-1 = never): at most one a game year.</summary>
        public long lookLastPickMonth = -1;
        /// <summary>The month the last catch-up (a home behind the era) became next in line (-1 = never): one every few months.</summary>
        public long lookLastCatchUpMonth = -1;
        /// <summary>Eras (bit per <see cref="Era"/>) whose first second look (the first new roof) has had its chronicle line.</summary>
        public int lookFirstEras;
        /// <summary>Every change of a home's look, in order (the founding look included), for the time-lapse.</summary>
        public List<HouseLookChange> houseLooks = new List<HouseLookChange>();
    }
}
