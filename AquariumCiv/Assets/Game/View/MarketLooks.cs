// #922 (decisions 2026-12-06, "Market looks (wave 1)"): which market look a box draws and which design each stall wears. Derived, not
// saved: the box's lean (Settlement.Lean, itself from the seed unless the lean cheat set it) and the world seed, with the hashes the house
// looks use (AquariumCiv.Sim.Settle.Terrain.Hash3, exact on Mono and CoreCLR). So a load draws the same market and the same stalls, and no save field is added.
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static class MarketLooks
    {
        const int LotSalt = 922, StallSetSalt = 9221, StallDesignSalt = 9222;

        /// <summary>Debug panel ("#922 Market looks"): draw this look on the market lot whatever the box (null: the box's own).</summary>
        public static MarketLook? Forced;

        /// <summary>Debug panel ("Stalls: reroll"): a new roll of every stall's design (0: the box's own).</summary>
        public static int StallReroll;

        /// <summary>The market lot's look: the village booth of the box's set (AV1 in an A-leaning box, CV1 in a C one); in a town, one of
        /// the set's two market houses, picked once per box from its seed (AT1 or AT2; CT1 or CT2), about half the boxes each.</summary>
        public static MarketLook LotLook(HouseSet lean, Era era, int boxSeed)
        {
            if (era < Era.Town) return lean == HouseSet.A ? MarketLook.AV1 : MarketLook.CV1;
            bool first = AquariumCiv.Sim.Settle.Terrain.Hash3(boxSeed, 0, LotSalt) < 0.5f;
            return lean == HouseSet.A ? (first ? MarketLook.AT1 : MarketLook.AT2) : (first ? MarketLook.CT1 : MarketLook.CT2);
        }

        /// <summary>The look as SimLayout set it on the market piece (<see cref="PieceData.variant"/> = 1 + the look); an older layout's
        /// piece (variant 0) from its own set, era and seed.</summary>
        public static MarketLook LotLookOf(PieceData p) =>
            p.variant >= 1 && p.variant <= 6 ? (MarketLook)(p.variant - 1) : LotLook(p.houseSet, p.era, p.seed);

        /// <summary>The look the box's market lot shows now (the cheat's, else the box's own).</summary>
        public static MarketLook Now(Settlement st, Era era) => Forced ?? LotLook(st.Lean, era, st.Seed);

        /// <summary>Set A's looks (the rest are set C's).</summary>
        public static bool IsSetA(MarketLook l) => l == MarketLook.AV1 || l == MarketLook.AT1 || l == MarketLook.AT2;
        public static bool IsSetA(StallDesign d) => d == StallDesign.AS1 || d == StallDesign.AS2;

        /// <summary>A stall's design: its set leans to the box's (<see cref="HouseLooks.LeanShare"/>, 70/30, like the homes), then one of
        /// the set's two designs, half and half; per stall (its seed) and per box (the world seed). <paramref name="reroll"/>: the cheat's.</summary>
        public static StallDesign StallOf(HouseSet lean, int boxSeed, int stallSeed, int reroll = 0)
        {
            var set = AquariumCiv.Sim.Settle.Terrain.Hash3(boxSeed, stallSeed, StallSetSalt + reroll * 7) < HouseLooks.LeanShare ? lean : HouseLooks.Other(lean);
            bool first = AquariumCiv.Sim.Settle.Terrain.Hash3(boxSeed, stallSeed, StallDesignSalt + reroll * 7) < 0.5f;
            return set == HouseSet.A ? (first ? StallDesign.AS1 : StallDesign.AS2) : (first ? StallDesign.CS1 : StallDesign.CS2);
        }

        /// <summary>The design SimLayout set on the stall piece (<see cref="PieceData.variant"/> = 1 + the design); an older layout's stall
        /// from its seed.</summary>
        public static StallDesign StallOf(PieceData p) =>
            p.variant >= 1 && p.variant <= 4 ? (StallDesign)(p.variant - 1) : (StallDesign)(Mathf.Abs(p.seed) % 4);

        /// <summary>SimLayout: the market piece's set and look (the tavern's way, #894: the box's lean).</summary>
        public static void SetLot(PieceData p, Settlement st, Era era)
        {
            p.houseSet = st.Lean;
            p.variant = 1 + (int)(Forced ?? LotLook(st.Lean, era, st.Seed));
        }

        /// <summary>SimLayout: every town stall's design, once they are all placed.</summary>
        public static void SetStalls(BoxLayout L, Settlement st)
        {
            var lean = st.Lean;
            foreach (var p in L.pieces)
            {
                if (p.kind != PieceKind.Stall || p.era < Era.Town) continue;
                var d = StallOf(lean, st.Seed, p.seed, StallReroll);
                p.houseSet = IsSetA(d) ? HouseSet.A : HouseSet.C;
                p.variant = 1 + (int)d;
            }
        }

        /// <summary>#922 (B84.a): the door the stallholder fetches the setting-out crate from: CT2's is in its right gable end (lot-local,
        /// turned by the lot's yaw), every other look's is the sim's door point before the front (<see cref="Lot.doorX"/>).</summary>
        public static Vector2 HallDoor(Lot market, MarketLook look)
        {
            if (!Pieces.MarketDoorLocal(look, market.w, market.d, out var local)) return new Vector2(market.doorX, market.doorZ);
            var wp = Quaternion.Euler(0f, market.yaw, 0f) * new Vector3(local.x, 0f, local.y);
            return new Vector2(market.x + wp.x, market.z + wp.z);
        }
    }

    public static partial class Pieces
    {
        /// <summary>#922: the market lot drawn in its look (<see cref="MarketLooks.LotLookOf"/>).</summary>
        public static void MarketLookPiece(MeshBuilder mb, PieceData p) => DrawMarketLook(mb, MarketLooks.LotLookOf(p), p.w, p.d, p.seed);

        /// <summary>#922: a town stall in its design (<see cref="MarketLooks.StallOf(PieceData)"/>).</summary>
        public static void StallLook(MeshBuilder mb, PieceData p) => DrawStall(mb, MarketLooks.StallOf(p), p.seed);
    }
}
