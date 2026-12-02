using System;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim
{
    /// <summary>
    /// #431 (animation-specs.md B18; decisions.md 2026-11-07 "tame only what's needed"): the village's tame places, the sim side.
    /// <list type="bullet">
    /// <item><b>At most two, each once, in order:</b> the duck pen first, then the fish pond, each only for a species the Keeper placed
    /// (<see cref="NextPen"/>). With no ducks placed (or none left) the fish pond may come first. A small village builds one, a grown
    /// village (<see cref="GrownVillagePop"/> people, or a town) both (<see cref="PenSlots"/>).</item>
    /// <item><b>Where:</b> a lot of their own by the water, never below the flood line (Settlement.AddOpenLot, Placer.PenCandidates and
    /// Check's "flood"). No ground: they try again a year later (<see cref="PenRetryMonths"/>).</item>
    /// <item><b>What they hold:</b> the pen gets <see cref="PenDucksStart"/> tame ducks raised from the nests' eggs (apart from the wild flock,
    /// which nothing here touches) and lays an egg a day while 2 or more are in it (<see cref="TakePenEgg"/>: no theft scene, B18.a); the
    /// fish pond gets 3-4 fish carried over from the pond's surplus (never below the pond's floor) and gives a fish to scoop now and then
    /// (<see cref="ScoopPondFish"/>), refilling a fish a season.</item>
    /// <item><b>A keeper</b> (a grown notable, named in the history line) feeds them in the morning and has a kid walk the ducks in at
    /// evening (Life/LifePlanner.Pens.cs).</item>
    /// </list>
    /// Old saves need no migration: a village that qualifies builds them by the normal monthly rule. Nothing here uses the sim's dice.
    /// </summary>
    public partial class SimCore
    {
        // ---------------------------------------------------------------- tuning [est]
        /// <summary>A village this big (or any town) builds its second tame place; a smaller village builds one.</summary>
        public const int GrownVillagePop = 16;
        /// <summary>Tame ducks the pen starts with and holds at most (one more each spring).</summary>
        public const int PenDucksStart = 3, PenDucksMax = 5;
        /// <summary>The fish pond takes this many fish from the pond's surplus at the build (3-4, B18.b), holds at most <see cref="PondFishMax"/>
        /// (a fish more each season) and is scooped only above <see cref="PondFishFloor"/>.</summary>
        public const int PondFishMin = 3, PondFishMove = 4, PondFishMax = 6, PondFishFloor = 2;
        /// <summary>A place that found no ground tries again this many months later.</summary>
        public const int PenRetryMonths = 12;

        /// <summary>The duck pen was built (#431's lot; the old debug pen too).</summary>
        public event Action DuckPenRaised;
        /// <summary>The fish pond was dug.</summary>
        public event Action FishPondDug;

        // ---------------------------------------------------------------- what stands
        /// <summary>The duck pen stands: from then on the eggs come from the pen with no charge (B18.a; the planner's egg gather and #428's
        /// egg run read this: an egg run is never staged once a pen stands).</summary>
        public bool DuckPenStands => DuckPenBuilt;
        /// <summary>The fish pond stands.</summary>
        public bool FishPondStands => EcologyOn && State.eco.fishPond;
        public long DuckPenMonth => EcologyOn ? State.eco.duckPenMonth : -1;
        public long FishPondMonth => EcologyOn ? State.eco.fishPondMonth : -1;
        /// <summary>Fish in the fish pond now.</summary>
        public int PondFish => EcologyOn ? State.eco.pondFish : 0;
        /// <summary>How many tame places stand (0-2).</summary>
        public int PensBuilt => (DuckPenStands ? 1 : 0) + (FishPondStands ? 1 : 0);
        /// <summary>The notable who keeps the pen and the pond (-1: none named, the planner picks a grown-up).</summary>
        public int PenKeeperId => EcologyOn ? State.eco.penKeeper : -1;

        /// <summary>How many tame places this era and size allow: none before the village, one in a small village, two in a grown village
        /// or a town. Never more than two.</summary>
        public static int PenSlots(Era era, int population) => era < Era.Village ? 0 : era >= Era.Town || population >= GrownVillagePop ? 2 : 1;

        /// <summary>What the people would build next (DuckPen, FishPond) or null: the slots allow one more, the species is placed (and the ducks
        /// are still there), each once, the duck pen before the fish pond. Read-only, no dice.</summary>
        public LotKind? NextPen()
        {
            if (!EcologyOn) return null;
            if (PensBuilt >= PenSlots(State.era, State.population)) return null;
            bool ducks = LifeIsPlaced(LifeSpecies.Ducks) && EcoDucks > 0;
            if (!DuckPenStands && ducks) return LotKind.DuckPen;
            if (!FishPondStands && LifeIsPlaced(LifeSpecies.Fish)) return LotKind.FishPond;
            return null;
        }

        /// <summary>The fish the pond can spare for the fish pond now (its stock above the floor, at most <see cref="PondFishMove"/>).</summary>
        int PondFishSpare => Math.Max(0, Math.Min(PondFishMove, EcoFish - (int)EcoModel.Floor(LifeSpecies.Fish)));

        // ---------------------------------------------------------------- the month
        /// <summary>Monthly, after the settlement's step (no dice): build the next tame place when it is due and the land has room; the pen's
        /// ducks and the pond's fish grow back.</summary>
        void PensStep()
        {
            if (!EcologyOn) return;
            var e = State.eco;
            if (e.duckPen && CalendarMonth == 4 && e.penDucks > 0 && e.penDucks < PenDucksMax) e.penDucks++; // late spring: a duckling grows up in the pen
            if (e.fishPond && State.month % 3 == 0 && e.pondFish < PondFishMax) e.pondFish++; // a fish a season
            var next = NextPen();
            if (next == null || !Config.settle || State.month < e.penRetryMonth) return;
            if (next == LotKind.FishPond && PondFishSpare < PondFishMin) return; // wait for the pond's stock to spare 3
            if (BuildPen(next.Value, false) == null) e.penRetryMonth = State.month + PenRetryMonths;
        }

        /// <summary>Lay out and build <paramref name="kind"/> now (its lot first; with <paramref name="force"/> and no ground, it stands without a
        /// lot, for the cheats in a box with no shore). The lot (null: no ground, nothing changed; or forced without a lot).</summary>
        Lot BuildPen(LotKind kind, bool force)
        {
            var e = State.eco;
            Lot lot = null;
            if (Config.settle && Settlement != null)
            {
                lot = kind == LotKind.DuckPen ? Settlement.DuckPen() : Settlement.FishPondLot();
                lot ??= Settlement.AddOpenLot(kind);
            }
            if (lot == null && !force) return null;
            var keeper = PenKeeper();
            if (e.penKeeper < 0 && keeper != null) e.penKeeper = keeper.id;
            string who = keeper != null ? keeper.name : "The people";
            if (kind == LotKind.DuckPen)
            {
                if (e.duckPenMonth < 0)
                {
                    e.duckPen = true; e.duckPenMonth = State.month;
                    e.penDucks = Math.Max(e.penDucks, PenDucksStart);
                    e.pensBuiltSeen &= ~1;
                    Chronicle("duck_pen", $"{who} drove stakes in a ring by the pond and wove a pen, and they kept the ducks the Keeper gave. Nobody was chased for an egg again.", 0.55f, keeper?.id ?? -1, -1);
                    DuckPenRaised?.Invoke();
                }
            }
            else if (e.fishPondMonth < 0)
            {
                int moved = Math.Max(force ? PondFishMin : 0, PondFishSpare);
                e.fish = Math.Max((int)EcoModel.Floor(LifeSpecies.Fish), e.fish - Math.Min(moved, PondFishSpare));
                e.fishPond = true; e.fishPondMonth = State.month; e.pondFish = moved;
                e.pensBuiltSeen &= ~2;
                Chronicle("fish_pond", $"{who} dug a little pool beside the pond, closed it with stones and carried {moved} fish into it. There was a fish to scoop any day after that.", 0.5f, keeper?.id ?? -1, -1);
                FishPondDug?.Invoke();
            }
            return lot;
        }

        /// <summary>The pens' keeper: the notable named already if alive and grown, else a grown notable (a fisher or gatherer first, then any
        /// but a hunter), the lowest hash of the seed. Null: no grown notable.</summary>
        Notable PenKeeper()
        {
            var e = State.eco;
            Notable best = null; int bestRank = 9; float bestHash = 0f;
            foreach (var n in State.notables)
            {
                if (!n.alive || n.age < 16f || n.job == JobType.Elder) continue;
                if (n.id == e.penKeeper) return n;
                int rank = n.job == JobType.Fisher || n.job == JobType.Gatherer ? 0 : n.job == JobType.Hunter ? 2 : 1;
                float h = Terrain.Hash3(State.seed, n.id, 4310);
                if (best == null || rank < bestRank || (rank == bestRank && h < bestHash)) { best = n; bestRank = rank; bestHash = h; }
            }
            return best;
        }

        // ---------------------------------------------------------------- the eggs and the fish
        /// <summary>The pen has an egg to give on view day <paramref name="day"/>: it stands, holds 2 or more ducks, and nobody took one today.</summary>
        public bool PenEggReady(long day) => DuckPenStands && State.eco.penDucks >= 2 && State.eco.penEggDay != day;

        /// <summary>B18.a: a villager reaches over the fence for the pen's egg (no charge; the wild nests untouched). False when there is none today.</summary>
        public bool TakePenEgg(long day)
        {
            if (!PenEggReady(day)) return false;
            State.eco.penEggDay = day; State.eco.penEggsTaken++;
            return true;
        }

        /// <summary>The fish pond has a fish to scoop on view day <paramref name="day"/>: above its floor of 2, once a day.</summary>
        public bool PondFishReady(long day) => FishPondStands && State.eco.pondFish > PondFishFloor && State.eco.pondScoopDay != day;

        /// <summary>B18.b: a fish scooped from the fish pond with the basket goes into the fish basket (the fish chain, #543). Never below the
        /// pond's floor; the pond's wild stock is not touched. False when there is none to scoop today.</summary>
        public bool ScoopPondFish(long day)
        {
            if (!PondFishReady(day)) return false;
            var e = State.eco;
            e.pondScoopDay = day; e.pondFish--; e.pondFishScooped++;
            FishToBasket();
            return true;
        }

        /// <summary>The view played the build scene of the duck pen (bit 1) or the fish pond (bit 2): it is not played again.</summary>
        public bool PenBuildSeen(LotKind kind) => !EcologyOn || (State.eco.pensBuiltSeen & (kind == LotKind.DuckPen ? 1 : 2)) != 0;
        public void AckPenBuild(LotKind kind) { if (EcologyOn) State.eco.pensBuiltSeen |= kind == LotKind.DuckPen ? 1 : 2; }

        // ---------------------------------------------------------------- debug (#431 block)
        /// <summary>Debug ("Duck pen now"): the ducks placed if none are, then the duck pen built now, whatever the era and the order (still once).
        /// What happened, in words.</summary>
        public string DebugDuckPenNow()
        {
            if (!EcologyOn) return "the ecology is off";
            if (DuckPenStands && State.eco.duckPenMonth >= 0) return "the duck pen stands already";
            if (EcoDucks == 0 && DebugPlaceNearCamp(LifeSpecies.Ducks) < 0) return "no ducks, and no water to place them";
            var lot = BuildPen(LotKind.DuckPen, true);
            return lot != null ? $"the duck pen at ({lot.x:0.00}, {lot.z:0.00}), gate toward ({lot.doorX:0.00}, {lot.doorZ:0.00})" : "the duck pen (no ground for its lot)";
        }

        /// <summary>Debug ("Fish pond now"): the fish placed if none are (and the stock topped up to spare 4), then the fish pond dug now, still once.</summary>
        public string DebugFishPondNow()
        {
            if (!EcologyOn) return "the ecology is off";
            if (FishPondStands) return "the fish pond is dug already";
            if (EcoFish == 0 && DebugPlaceNearCamp(LifeSpecies.Fish) < 0) return "no fish, and no water to place them";
            State.eco.fish = Math.Max(State.eco.fish, (int)EcoModel.Floor(LifeSpecies.Fish) + PondFishMove);
            var lot = BuildPen(LotKind.FishPond, true);
            return lot != null ? $"the fish pond at ({lot.x:0.00}, {lot.z:0.00}) with {PondFish} fish" : $"the fish pond (no ground for its lot), {PondFish} fish";
        }

        /// <summary>Debug ("Pen builds again"): the view plays both build scenes again.</summary>
        public void DebugReplayPenBuilds() { if (EcologyOn) State.eco.pensBuiltSeen = 0; }
    }
}
