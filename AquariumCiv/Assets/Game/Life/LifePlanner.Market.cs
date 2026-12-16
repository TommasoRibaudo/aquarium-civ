// #862 (docs/design/animation-specs.md B84.1): who shops at the market plaza, and when. Mornings any work day one grown-up of about one
// home in three goes (9-12 h) with an empty basket, looks along the stalls, buys, and carries the goods home before going back to work;
// the rest day keeps its bigger trip (half the homes, 11.5 h) and now walks the goods home too. The stalls' own beats (setting out,
// browsing, buying, the kids) are the view's (View/Beats/MarketScenes.cs, View/CampLife.Market.cs). No dice: the hashes R/H.
using System;
using AquariumCiv.Sim;

namespace AquariumCiv.Life
{
    public sealed partial class LifePlanner
    {
        /// <summary>#862 (B84.1) [est]: the share of homes whose shopper goes this morning, the window they shop in (view hours), how long they
        /// stay at the stalls, and the short stop at home to put the goods away.</summary>
        public const float MorningShopShare = 1f / 3f, MorningShopFrom = 9f, MorningShopTo = 12f, ShopHours = 0.4f, PutAwayHours = 0.1f;

        /// <summary>#862: does the town's market plaza stand (else the market's door is where they shop, as before)?</summary>
        bool PlazaStands => era == Era.Town && sim != null && sim.Settlement != null && sim.Settlement.Plaza() != null; // its ground is kept from the village on, used in the town

        /// <summary>#862 (B84.0): where the town shops: the plaza once it stands, else the market hall's door (no market: none).</summary>
        Place ShopPlace => PlazaStands ? Place.Land(PlaceKind.Plaza) : marketB != null ? PlaceOf(marketB) : Place.None;

        /// <summary>#862 (B84.1): is <paramref name="p"/> their home's morning shopper today? A town with a plaza, a work day, a grown-up whose
        /// work isn't the market itself; the home goes about one day in three (<see cref="MorningShopShare"/>), and of its grown-ups one goes.</summary>
        bool MorningShopper(Person p, DayInfo d, Work work)
        {
            if (era != Era.Town || d.rest || !p.Adult || !PlazaStands) return false;
            if (work.loop == ActivityKind.MindStall || work.loop == ActivityKind.Haggle) return false; // the market's own people are there anyway
            int homeKey = int.MaxValue;
            foreach (var q in people) if (q.Adult && q.home == p.home && q.key < homeKey) homeKey = q.key;
            if (homeKey == int.MaxValue || R(homeKey, d.day, 862) >= MorningShopShare) return false;
            int pick = p.key; uint best = H(p.key, d.day, 863);
            foreach (var q in people)
            {
                if (!q.Adult || q.home != p.home || q == p) continue;
                uint hq = H(q.key, d.day, 863);
                if (hq < best || hq == best && q.key < pick) { best = hq; pick = q.key; }
            }
            return pick == p.key;
        }

        /// <summary>#862 (B84.1, B84.d): the morning's work with a shopping trip in it: work until they leave, walk to the plaza with the empty
        /// basket, shop (<see cref="ShopHours"/>), carry the goods home and put them away, then back to work until lunch. The trip falls in
        /// <see cref="MorningShopFrom"/>–<see cref="MorningShopTo"/>; if it can't fit before lunch they just work (false).</summary>
        bool MorningWithShopping(Person p, DayInfo d, Work work, Shift sh)
        {
            var shop = ShopPlace;
            if (shop.IsNone) return false;
            float toShop = WalkHours(work.site, shop), home = WalkHours(shop, p.home), back = WalkHours(p.home, work.site);
            float trip = ShopHours + home + PutAwayHours + back;
            float latest = Math.Min(MorningShopTo - ShopHours, sh.lunch - 0.3f - trip);
            float earliest = Math.Max(MorningShopFrom, sh.start + 0.5f + toShop);
            if (latest < earliest) return false;
            float at = earliest + R(p.key, d.day, 864) * (latest - earliest); // arrival at the stalls
            WorkBlocks(p, d, work, sh.start, at - toShop, 10, false);
            if (bcur != shop) Move(ActivityKind.Walk, shop, Math.Max(at, bt + WalkHours(bcur, shop)), Prop.Basket, TripType.HomeToMarket);
            At(ActivityKind.Shop, bt + ShopHours, shop, Prop.Basket, default, TripType.HomeToMarket);
            Move(ActivityKind.Carry, p.home, bt + WalkHours(shop, p.home), Prop.Basket, TripType.Home); // B84.d: the full basket home
            EndTaskHere(TaskEnd.Full); // #1010: the shopping is a task of its own: the basket is full
            At(ActivityKind.Indoors, bt + PutAwayHours, p.home); // the goods put away: the basket comes out empty
            Move(ActivityKind.Walk, work.site, bt + WalkHours(p.home, work.site), Prop.None, TripType.HomeToWork);
            if (bt < sh.lunch - 0.05f) WorkBlocks(p, d, work, bt, sh.lunch, 11, false);
            return true;
        }

        /// <summary>#862 (B84.1): the rest day's bigger trip (half the homes, 11.5 h, as before), to the plaza once it stands, and the goods
        /// carried home after (B84.d) before they join the others.</summary>
        void RestDayShopping(Person p, DayInfo d)
        {
            var shop = ShopPlace;
            if (shop.IsNone || R(p.key, d.day, 6) >= 0.5f) return;
            At(ActivityKind.Shop, 11.5f, shop, Prop.Basket, default, TripType.HomeToMarket);
            if (!PlazaStands) return; // before the plaza: as it was (they walk on with the basket)
            Move(ActivityKind.Carry, p.home, bt + WalkHours(shop, p.home), Prop.Basket, TripType.Home);
            At(ActivityKind.Indoors, bt + PutAwayHours, p.home);
        }

        /// <summary>#862 (B84.1): stallholders a market keeps: 2, and once the plaza stands one more per stall past the third (sign-off
        /// 2026-12-03: the stalls the plaza really holds, <see cref="PlazaStallCount"/>, so a small plaza brings no extra hands).</summary>
        int StallholderSlots() => 2 + (PlazaStands ? Math.Max(0, PlazaStallCount() - AquariumCiv.Sim.TownStalls.BaseStalls) : 0);

        /// <summary>Sign-off 2026-12-03 (owner: stalls capped at what fits the plaza): the counters the plaza holds now (0 without one).</summary>
        int PlazaStallCount() => PlazaStands ? sim.Settlement.PlazaStallCount(sim.Settlement.Plaza()) : 0;

        /// <summary>Sign-off 2026-12-03: does stallholder <paramref name="p"/> have a counter on the plaza? The stallholders in key order take
        /// the counters; one past the last (more keepers than a small plaza holds) keeps the market hall's own stall at its door, the place
        /// they minded before the plaza (the same work, the rest day kept), so nobody stands two to a counter.</summary>
        bool HasPlazaStall(Person p)
        {
            int n = PlazaStallCount();
            if (n <= 0) return false;
            int before = 0;
            foreach (var q in people) if (q != p && q.job == JobType.Stallholder && q.key < p.key) before++;
            return before < n;
        }
    }
}
