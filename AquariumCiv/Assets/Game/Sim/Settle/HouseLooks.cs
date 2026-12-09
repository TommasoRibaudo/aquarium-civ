namespace AquariumCiv.Sim.Settle
{
    /// <summary>
    /// #893 (#686 house looks; research 24 §4.4-4.5; decisions 2026-12-04): the numbers of the house-look rule in one place, and its pure
    /// parts (the lean, a home's set, the next look), so tests and the view read the same thing. Every number here is [est], to tune in
    /// play. Hashes only (<see cref="Terrain.Hash3"/>, exact on Mono and CoreCLR): no dice stream, so the economy never shifts.
    /// </summary>
    public static class HouseLooks
    {
        /// <summary>[est] The founders' lean: the share of a box's homes built in its favoured set (about 70/30).</summary>
        public const float LeanShare = 0.7f;
        /// <summary>[est] A home may take its era's second look once the era is this many game years old (research 24 §4.4.2: the village is
        /// seen rough first).</summary>
        public const int EraYearsBeforeSecondLook = 8;
        /// <summary>[est] ... and it has stood this many game years in its current look.</summary>
        public const int YearsInLookBeforeSecondLook = 6;
        /// <summary>[est] The pace: a home becomes next in line only at the turn of each such period, at most once in it (one a game year,
        /// research 24 §4.4.4).</summary>
        public const int MonthsBetweenUpgrades = 12;
        /// <summary>[est] A home next in line waits this long for the Keeper to watch its beat, then takes its new look off-camera. Under
        /// <see cref="MonthsBetweenUpgrades"/>, so a waiting house never slows the pace (held moments have their own caps, research 16; this one
        /// is short because the next house waits behind it).</summary>
        public const int PendingMaxMonths = 9;
        /// <summary>[est] Owner, 2026-12-04: homes still in an older era's look catch up faster than the second looks, one every this many
        /// months, centre first. Second looks wait while any catch-up is due.</summary>
        public const int MonthsBetweenCatchUps = 3;
        /// <summary>[est] A catch-up next in line waits this long for the Keeper, then is rebuilt off-camera (under <see cref="MonthsBetweenCatchUps"/>).</summary>
        public const int CatchUpPendingMaxMonths = 2;

        /// <summary>The highest look within an era (two looks per era: 0 and 1).</summary>
        public const int LastLook = 1;

        const int LeanSalt = 893, SetSalt = 894;

        /// <summary>The founders' lean of the box with <paramref name="seed"/>: about half the boxes lean A, half C.</summary>
        public static HouseSet LeanOf(int seed) => Terrain.Hash3(seed, 0, LeanSalt) < 0.5f ? HouseSet.A : HouseSet.C;

        /// <summary>The set a home on lot <paramref name="lotId"/> is built in: the lean, <see cref="LeanShare"/> of the time.</summary>
        public static HouseSet RollSet(int seed, int lotId, HouseSet lean) => Terrain.Hash3(seed, lotId, SetSalt) < LeanShare ? lean : Other(lean);

        /// <summary>The look of lot <paramref name="lotId"/> at <paramref name="month"/> in the log: the last change at or before it (of two in
        /// one month, the later). Null when it had none then.</summary>
        public static HouseLookChange At(System.Collections.Generic.List<HouseLookChange> log, int lotId, long month)
        {
            HouseLookChange at = null;
            if (log == null) return null;
            foreach (var c in log)
                if (c.lot == lotId && c.month <= month && (at == null || c.month >= at.month)) at = c;
            return at;
        }

        public static HouseSet Other(HouseSet s) => s == HouseSet.A ? HouseSet.C : HouseSet.A;

        /// <summary>The look a home steps to next, with the box in <paramref name="era"/>: a home behind the era goes to the era's first look
        /// (never straight to its second); a home in the era's first look goes to its second; false when it already shows the era's second.</summary>
        public static bool NextLook(Era lookEra, int look, Era era, out Era toEra, out int toLook)
        {
            toEra = era; toLook = 0;
            if (lookEra < era) return true;
            if (look < LastLook) { toLook = look + 1; return true; }
            return false;
        }

        /// <summary>The home may take its next look now: a home behind the box's era may at once (the era's wave reaches it in its turn); a
        /// step to the era's second look waits for the era's age and the house's years in its look.</summary>
        public static bool Eligible(Era lookEra, int look, long lookMonth, Era era, long eraStartMonth, long month)
        {
            if (!NextLook(lookEra, look, era, out _, out _)) return false;
            if (lookEra < era) return true;
            return month - eraStartMonth >= EraYearsBeforeSecondLook * SimConfig.MonthsPerYear
                && month - lookMonth >= YearsInLookBeforeSecondLook * SimConfig.MonthsPerYear;
        }
    }
}
