// #922 (the market looks): the debug panel's "#922 Market looks" row. Each cheat sets a view-side pick (MarketLooks: nothing saved), then
// refreshes the box (BoxView's piece hash has the market's and each stall's variant, so only those chunks rebuild).
namespace AquariumCiv.View
{
    public static partial class CampCheats
    {
        /// <summary>"Market: AV1" .. "Market: CT2": draw that look on the market lot whatever the box (a village look in a town too);
        /// null: the box's own (its lean and seed).</summary>
        public static string MarketLookSet(MarketLook? look)
        {
            MarketLooks.Forced = look;
            var s = LookSim();
            string own = s != null && s.Settlement != null ? MarketLooks.LotLook(s.Settlement.Lean, s.State.era, s.Settlement.Seed).ToString() : "?";
            return AfterLook(look.HasValue ? $"market look {look.Value} (the box's own: {own})" : $"market look: the box's own ({own})");
        }

        /// <summary>"Stalls: reroll": every stall rolls its design again (still 70/30 to the box's set); the count of each design.</summary>
        public static string StallsReroll()
        {
            MarketLooks.StallReroll++;
            string what = AfterLook("");
            var box = UnityEngine.Object.FindAnyObjectByType<BoxView>();
            if (box == null || box.layout == null) return "stalls rerolled (no box)";
            int[] n = new int[4];
            foreach (var p in box.layout.pieces) if (p.kind == PieceKind.Stall && p.era >= AquariumCiv.Sim.Era.Town) n[(int)MarketLooks.StallOf(p)]++;
            return $"stalls rerolled ({MarketLooks.StallReroll}): AS1 {n[0]}, AS2 {n[1]}, CS1 {n[2]}, CS2 {n[3]}" + what;
        }
    }
}
