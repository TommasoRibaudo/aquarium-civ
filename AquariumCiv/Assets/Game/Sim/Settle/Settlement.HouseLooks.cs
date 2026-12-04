using System.Collections.Generic;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>
    /// #893 (#686 house looks, sim side; research 24 §4.4-4.5; decisions 2026-12-04). Every home lot (<see cref="Encyclopedia.IsHome"/>:
    /// huts, cottages, the square homes) carries a house set (A or C), one of its era's two looks and the month it took it.
    /// <list type="bullet">
    /// <item><b>Set.</b> Each box's founders lean to one set (<see cref="HouseLooks.LeanOf"/>, fixed when the box is founded); each home rolls
    /// its set when it is built (<see cref="HouseLooks.RollSet"/>), so every box shows both.</item>
    /// <item><b>Built in the first look</b> of the era it is built in, wherever it stands.</item>
    /// <item><b>The upgrade.</b> Of the homes that may take their next look (<see cref="HouseLooks.Eligible"/>), the one nearest the green goes
    /// next (the era wave's distance order, <see cref="RebuildOrder"/>; ties: the older house, then the lower id). At most one a game year.</item>
    /// <item><b>The era change.</b> The box's era moves on, the houses do not: each keeps the look it has (<see cref="Lot.lookEra"/> stays the old
    /// era) until its turn comes, then takes the new era's first look (never its second). Homes behind the era may go at once, so after an era
    /// change the upgrades are first these catch-ups, from the centre outward, one a year; the era's second looks start once the era is
    /// <see cref="HouseLooks.EraYearsBeforeSecondLook"/> years old.</item>
    /// <item><b>Next in line.</b> The chosen home is pending (<see cref="LookPending"/>: its materials pile by the door) and waits for the
    /// view to play its beat and call <see cref="CompletePendingLook"/>. Unwatched, it takes its look off-camera after
    /// <see cref="HouseLooks.PendingMaxMonths"/>.</item>
    /// <item><b>History.</b> Every look change is logged (<see cref="SettleState.houseLooks"/>), so the time-lapse can show any month's look
    /// (<see cref="LookAt"/>). The first change of each era writes a chronicle line (<see cref="SimCore.HouseLookLine"/>).</item>
    /// </list>
    /// Hashes and the lots' own order only: no dice, and nothing the economy reads.
    /// </summary>
    public sealed partial class Settlement
    {
        /// <summary>The box's lean (the set most of its homes are built in).</summary>
        public HouseSet Lean => St.lean < 0 ? HouseLooks.LeanOf(Seed) : (HouseSet)St.lean;

        /// <summary>The home next in line for its new look (its material pile by the door), or null.</summary>
        public Lot LookPending => St.lookPendingLot == 0 ? null : LotById(St.lookPendingLot);

        /// <summary>The month the pending home became next in line (-1 = none).</summary>
        public long LookPendingSince => St.lookPendingLot == 0 ? -1 : St.lookPendingMonth;

        /// <summary>The pending home's change will be the first of the era: the view stages it as the era's moment (research 24 §4.5, C).</summary>
        public bool LookPendingIsEraFirst => St.lookPendingLot != 0 && (St.lookFirstEras & (1 << (int)S.era)) == 0;

        /// <summary>The look <paramref name="l"/> will take next (for the beat: what the roof becomes). False when it has none (not a home, or
        /// already the era's second look).</summary>
        public bool NextLookOf(Lot l, out Era era, out int look)
        {
            era = S.era; look = 0;
            return l != null && l.lookMonth >= 0 && HouseLooks.NextLook(l.lookEra, l.look, S.era, out era, out look);
        }

        void FoundLean()
        {
            if (St.lean < 0) St.lean = (int)HouseLooks.LeanOf(Seed);
            St.houseLooks ??= new List<HouseLookChange>();
        }

        /// <summary>From <see cref="Claim"/>: a home is built in its set and its era's first look.</summary>
        void LookOnBuilt(Lot l)
        {
            if (!Encyclopedia.IsHome(l.kind) || l.lookMonth >= 0) return;
            FoundLean();
            l.houseSet = HouseLooks.RollSet(Seed, l.id, Lean);
            l.look = 0;
            l.lookEra = S.era;
            l.lookMonth = S.month;
            LogLook(l);
        }

        /// <summary>The migration step to settle version 4: a save from before #893 gets its lean from its seed, and every home without a look
        /// gets its set (the lot and the lean, as if built today), the first look of the box's era, since the month it was founded. Homes that
        /// already have a look keep it.</summary>
        void MigrateLooks()
        {
            FoundLean();
            foreach (var l in Lots)
            {
                if (!Encyclopedia.IsHome(l.kind) || l.lookMonth >= 0) continue;
                l.houseSet = HouseLooks.RollSet(Seed, l.id, Lean);
                l.look = 0;
                l.lookEra = S.era;
                l.lookMonth = l.foundedMonth;
                LogLook(l);
            }
        }

        void LogLook(Lot l) => St.houseLooks.Add(new HouseLookChange { lot = l.id, month = l.lookMonth, set = l.houseSet, era = l.lookEra, look = l.look });

        /// <summary>The look of lot <paramref name="lotId"/> at <paramref name="month"/> (the time-lapse): the last change logged at or before
        /// it. False when the lot had no look then (not built yet, or not a home).</summary>
        public bool LookAt(int lotId, long month, out HouseLookChange at)
        {
            at = HouseLooks.At(St.houseLooks, lotId, month);
            return at != null;
        }

        // ---------------- the month ----------------
        /// <summary>From <see cref="Step"/>: an unwatched pending home takes its look once it has waited long enough; then, if the pace
        /// allows and nothing waits, the next home in line becomes pending.</summary>
        void LookStep()
        {
            if (!HouseLooksEnabled) return;
            if (St.lookPendingLot != 0)
            {
                var p = LookPending;
                if (p == null || p.retired || p.lookMonth < 0 || !NextLookOf(p, out _, out _)) ClearPending();
                else if (S.month - St.lookPendingMonth >= HouseLooks.PendingMaxMonths) CompletePendingLook();
                if (St.lookPendingLot != 0) return;
            }
            // The pace: a house comes next in line only at the turn of a game year, once that year, so (with the wait under a year) at most one
            // house takes a new look each game year.
            if (S.month % HouseLooks.MonthsBetweenUpgrades != 0) return;
            if (St.lookLastPickMonth >= 0 && St.lookLastPickMonth / HouseLooks.MonthsBetweenUpgrades >= S.month / HouseLooks.MonthsBetweenUpgrades) return;
            var next = NextInLine(false);
            if (next != null) MakePending(next);
        }

        /// <summary>Tests only: off, no house ever becomes next in line (to show the economy is the same either way). Homes still get their set
        /// and first look when built.</summary>
        public static bool HouseLooksEnabled = true;

        void MakePending(Lot l)
        {
            St.lookPendingLot = l.id;
            St.lookPendingMonth = S.month;
            St.lookLastPickMonth = S.month;
        }

        void ClearPending()
        {
            St.lookPendingLot = 0;
            St.lookPendingMonth = -1;
        }

        /// <summary>Whose turn it is: of the homes that may take their next look (all that have one with <paramref name="anyAge"/>, the debug
        /// cheat), the one nearest the green; ties the older house, then the lower id. Null when none may.</summary>
        public Lot NextInLine(bool anyAge)
        {
            Lot best = null;
            float bd = 0f;
            float gx = Map.greenX, gz = Map.greenZ;
            foreach (var l in Lots)
            {
                if (l.retired || l.lookMonth < 0 || !Encyclopedia.IsHome(l.kind)) continue;
                bool ok = anyAge ? HouseLooks.NextLook(l.lookEra, l.look, S.era, out _, out _)
                    : HouseLooks.Eligible(l.lookEra, l.look, l.lookMonth, S.era, S.eraStartMonth, S.month);
                if (!ok) continue;
                float d = Terrain.Dist(l.x, l.z, gx, gz);
                if (best == null || d < bd || (d == bd && (l.foundedMonth < best.foundedMonth || (l.foundedMonth == best.foundedMonth && l.id < best.id))))
                {
                    best = l; bd = d;
                }
            }
            return best;
        }

        /// <summary>The view's call when the upgrade beat is over (and the month step's when nobody watched in time): the pending home takes
        /// its next look now. The first change of an era writes its chronicle line. False when nothing is pending.</summary>
        public bool CompletePendingLook()
        {
            var l = LookPending;
            if (l == null) { ClearPending(); return false; }
            ClearPending();
            return ApplyNextLook(l, true);
        }

        bool ApplyNextLook(Lot l, bool tell)
        {
            if (!NextLookOf(l, out var era, out int look)) return false;
            bool catchUp = l.lookEra < era;
            Era from = l.lookEra;
            l.lookEra = era;
            l.look = look;
            l.lookMonth = S.month;
            LogLook(l);
            int bit = 1 << (int)S.era;
            if ((St.lookFirstEras & bit) == 0)
            {
                St.lookFirstEras |= bit;
                if (tell) core.HouseLookLine(l, from, catchUp);
            }
            return true;
        }

        // ---------------- debug (the panel's cheats, #893) ----------------
        /// <summary>"Next house upgrades now": the pending home takes its look; with none pending, the home next in line (whatever its age and the
        /// pace) does. The home that changed, or null when no home has a next look.</summary>
        public Lot DebugUpgradeNextNow()
        {
            var l = LookPending ?? NextInLine(true);
            if (l == null) return null;
            if (St.lookPendingLot == 0) St.lookLastPickMonth = S.month;
            ClearPending();
            return ApplyNextLook(l, true) ? l : null;
        }

        /// <summary>"Next house in line now" (to play the beat): the home next in line, whatever its age and the pace, becomes pending (its pile
        /// by the door). The pending home, or null when none has a next look.</summary>
        public Lot DebugPendingNow()
        {
            if (LookPending != null) return LookPending;
            var l = NextInLine(true);
            if (l != null) MakePending(l);
            return l;
        }

        /// <summary>"All homes to the first / second look": every standing home shows the box's era's <paramref name="look"/> (0 or 1) from now;
        /// nothing stays pending. Homes changed.</summary>
        public int DebugAllHomesToLook(int look)
        {
            look = look <= 0 ? 0 : HouseLooks.LastLook;
            ClearPending();
            int n = 0;
            foreach (var l in Lots)
            {
                if (l.retired || l.lookMonth < 0 || !Encyclopedia.IsHome(l.kind)) continue;
                if (l.lookEra == S.era && l.look == look) continue;
                l.lookEra = S.era; l.look = look; l.lookMonth = S.month;
                LogLook(l);
                n++;
            }
            return n;
        }

        /// <summary>"Flip the box's lean": the box leans to the other set, and every home's set is rolled again with it (the same roll, so each
        /// home swaps set). The new lean.</summary>
        public HouseSet DebugFlipLean()
        {
            FoundLean();
            St.lean = (int)HouseLooks.Other(Lean);
            foreach (var l in Lots)
            {
                if (l.lookMonth < 0 || !Encyclopedia.IsHome(l.kind)) continue;
                var set = HouseLooks.RollSet(Seed, l.id, Lean);
                if (set == l.houseSet) continue;
                l.houseSet = set;
                LogSetChange(l);
            }
            return Lean;
        }

        /// <summary>"Set this house to A / C". False when the lot is not a home with a look.</summary>
        public bool DebugSetHouseSet(int lotId, HouseSet set)
        {
            var l = LotById(lotId);
            if (l == null || l.lookMonth < 0 || !Encyclopedia.IsHome(l.kind)) return false;
            if (l.houseSet == set) return true;
            l.houseSet = set;
            LogSetChange(l);
            return true;
        }

        /// <summary>A set change keeps the look and its month (the house is not rebuilt); the log gets the change at this month.</summary>
        void LogSetChange(Lot l) => St.houseLooks.Add(new HouseLookChange { lot = l.id, month = S.month, set = l.houseSet, era = l.lookEra, look = l.look });
    }
}
