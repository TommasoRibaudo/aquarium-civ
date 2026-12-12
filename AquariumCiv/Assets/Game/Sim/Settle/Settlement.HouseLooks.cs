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
    /// next (the era wave's distance order, <see cref="RebuildOrder"/>; ties: the older house, then the lower id). One house waits at a time.</item>
    /// <item><b>The era change.</b> The box's era moves on, the houses do not: each keeps the look it has (<see cref="Lot.lookEra"/> stays the old
    /// era) until its turn comes, then takes the new era's first look (never its second). These catch-ups go first, from the centre outward, one
    /// every <see cref="HouseLooks.MonthsBetweenCatchUps"/> months (owner, 2026-12-04: faster than the second looks), and they are ordinary
    /// (no chronicle line, never the era's staged first).</item>
    /// <item><b>The second look</b> (the era's look 1, a new roof): once the era is <see cref="HouseLooks.EraYearsBeforeSecondLook"/> years old and
    /// the house <see cref="HouseLooks.YearsInLookBeforeSecondLook"/> years in its look, at most one a game year, and only when no catch-up is
    /// due. The first of each era is the era's staged first (<see cref="LookPendingIsEraFirst"/>) and writes its chronicle line.</item>
    /// <item><b>Next in line.</b> The chosen home is pending (<see cref="LookPending"/>: its materials pile by the door) and waits for the
    /// view to play its beat and call <see cref="CompletePendingLook"/>. Unwatched, it takes its look off-camera after
    /// <see cref="HouseLooks.PendingMaxMonths"/> (a catch-up after <see cref="HouseLooks.CatchUpPendingMaxMonths"/>).</item>
    /// <item><b>History.</b> Every look change is logged (<see cref="SettleState.houseLooks"/>), so the time-lapse can show any month's look
    /// (<see cref="LookAt"/>). The first second look of each era writes a chronicle line (<see cref="SimCore.HouseLookLine"/>).</item>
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

        /// <summary>The pending home will be the first of the era to take the era's second look (the first new roof): the view stages it as the
        /// era's moment (research 24 §4.5, C). Never a catch-up (owner, 2026-12-04).</summary>
        public bool LookPendingIsEraFirst
        {
            get
            {
                var p = LookPending;
                return p != null && NextLookOf(p, out _, out int look) && look == HouseLooks.LastLook && (St.lookFirstEras & (1 << (int)S.era)) == 0;
            }
        }

        /// <summary>The home is behind the box's era (its next look is a catch-up to the era's first look).</summary>
        public bool IsCatchUp(Lot l) => l != null && l.lookMonth >= 0 && l.lookEra < S.era;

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
                else if (S.month - St.lookPendingMonth >= (IsCatchUp(p) ? HouseLooks.CatchUpPendingMaxMonths : HouseLooks.PendingMaxMonths)) CompletePendingLook();
                if (St.lookPendingLot != 0) return;
            }
            var next = NextInLine(false);
            if (next == null) return;
            if (IsCatchUp(next))
            {
                // Catch-ups: one every few months (the wait shorter than that), so a camp of ten tents is a village within a few years.
                if (St.lookLastCatchUpMonth >= 0 && S.month - St.lookLastCatchUpMonth < HouseLooks.MonthsBetweenCatchUps) return;
            }
            else
            {
                // Second looks: only at the turn of a game year, once that year, so (with the wait under a year) at most one a game year.
                if (S.month % HouseLooks.MonthsBetweenUpgrades != 0) return;
                if (St.lookLastPickMonth >= 0 && St.lookLastPickMonth / HouseLooks.MonthsBetweenUpgrades >= S.month / HouseLooks.MonthsBetweenUpgrades) return;
            }
            MakePending(next);
        }

        /// <summary>Tests only: off, no house ever becomes next in line (to show the economy is the same either way). Homes still get their set
        /// and first look when built.</summary>
        public static bool HouseLooksEnabled = true;

        void MakePending(Lot l)
        {
            St.lookPendingLot = l.id;
            St.lookPendingMonth = S.month;
            if (IsCatchUp(l)) St.lookLastCatchUpMonth = S.month;
            else St.lookLastPickMonth = S.month;
        }

        void ClearPending()
        {
            St.lookPendingLot = 0;
            St.lookPendingMonth = -1;
        }

        /// <summary>Whose turn it is: the homes behind the era first (catch-ups), then the homes that may take the era's second look (with
        /// <paramref name="anyAge"/>, the debug cheat, whatever their age); of those, the one nearest the green; ties the older house, then the
        /// lower id. Null when none may.</summary>
        public Lot NextInLine(bool anyAge) => Nearest(true, anyAge) ?? Nearest(false, anyAge);

        Lot Nearest(bool catchUps, bool anyAge)
        {
            Lot best = null;
            float bd = 0f;
            float gx = Map.greenX, gz = Map.greenZ;
            foreach (var l in Lots)
            {
                if (l.retired || l.lookMonth < 0 || !Encyclopedia.IsHome(l.kind)) continue;
                if ((l.lookEra < S.era) != catchUps) continue;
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
        /// its next look now. The era's first second look writes its chronicle line. False when nothing is pending.</summary>
        public bool CompletePendingLook()
        {
            var l = LookPending;
            if (l == null) { ClearPending(); return false; }
            ClearPending();
            return ApplyNextLook(l, true);
        }

        // ---------------- the era moment (#972) ----------------
        /// <summary>#972: the home whose catch-up comes first once the era moves on: of the homes in the box's current era (still standing,
        /// with a look), the one nearest the green, ties the older house, then the lower id (<see cref="Nearest"/>'s order). The era moment's
        /// wave turns it in place; the rest catch up afterwards at the usual pace. Null in the final era or with no home.</summary>
        public Lot EraMomentHome()
        {
            if (S.era >= Era.Town) return null;
            Lot best = null;
            float bd = 0f;
            float gx = Map.greenX, gz = Map.greenZ;
            foreach (var l in Lots)
            {
                if (l.retired || l.lookMonth < 0 || !Encyclopedia.IsHome(l.kind) || l.lookEra != S.era) continue;
                float d = Terrain.Dist(l.x, l.z, gx, gz);
                if (best == null || d < bd || (d == bd && (l.foundedMonth < best.foundedMonth || (l.foundedMonth == best.foundedMonth && l.id < best.id))))
                {
                    best = l; bd = d;
                }
            }
            return best;
        }

        /// <summary>#972: at the era moment's cheer (the era has just moved on), the home the wave turned takes its catch-up now, as an
        /// ordinary catch-up (no line), and the catch-up pace starts from this month, so the next one waits its usual months. False when
        /// it is not behind the era (nothing to do).</summary>
        public bool EraMomentCatchUp(int lotId)
        {
            var l = LotById(lotId);
            if (l == null || l.retired || !IsCatchUp(l)) return false;
            if (St.lookPendingLot == l.id) ClearPending();
            if (!ApplyNextLook(l, false)) return false;
            St.lookLastCatchUpMonth = S.month;
            return true;
        }

        bool ApplyNextLook(Lot l, bool tell)
        {
            if (!NextLookOf(l, out var era, out int look)) return false;
            l.lookEra = era;
            l.look = look;
            l.lookMonth = S.month;
            LogLook(l);
            int bit = 1 << (int)S.era;
            if (look == HouseLooks.LastLook && (St.lookFirstEras & bit) == 0) // owner, 2026-12-04: the staged first is the first new roof; catch-ups are ordinary
            {
                St.lookFirstEras |= bit;
                if (tell) core.HouseLookLine(l);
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
            if (St.lookPendingLot == 0) { if (IsCatchUp(l)) St.lookLastCatchUpMonth = S.month; else St.lookLastPickMonth = S.month; }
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

        /// <summary>#897 "Stage the first upgrade" (B85.7): the era's first new roof plays again. Clears the era's bit in the staged-first flags;
        /// a pending catch-up and every home still behind the era take their era's first look at once (no line: catch-ups are ordinary); then the
        /// home nearest the green in the era's first look becomes pending (a second look already pending stays: it is the era's first now).
        /// The pending home, or null when no home is left in the era's first look. Press again after the beat: the next house.</summary>
        public Lot DebugStageEraFirst()
        {
            St.lookFirstEras &= ~(1 << (int)S.era);
            var p = LookPending;
            if (p != null)
            {
                if (!IsCatchUp(p) && NextLookOf(p, out _, out int lk) && lk == HouseLooks.LastLook) return p;
                ClearPending();
                ApplyNextLook(p, false);
            }
            foreach (var l in Lots)
                if (!l.retired && l.lookMonth >= 0 && Encyclopedia.IsHome(l.kind) && l.lookEra < S.era) ApplyNextLook(l, false);
            var next = Nearest(false, true);
            if (next == null) return null;
            MakePending(next);
            return next;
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

        /// <summary>#897 cheats ("Play the roofing beat" on the home the camera sees): this home becomes the pending one, whatever its age and
        /// the pace (a home already pending is let go: it keeps its look). False when it is not a home with a next look.</summary>
        public bool DebugMakePending(int lotId)
        {
            var l = LotById(lotId);
            if (l == null || l.retired || l.lookMonth < 0 || !Encyclopedia.IsHome(l.kind) || !NextLookOf(l, out _, out _)) return false;
            if (St.lookPendingLot == l.id) return true;
            ClearPending();
            MakePending(l);
            return true;
        }

        /// <summary>#897 cheats "Roofing: tent to hut" / "Roofing: up a storey" (B85.7): this home goes back to the era before the box's (its first
        /// look there: a tent in a village, a hut in a town) and is the pending catch-up now. False in a camp, or when it is not a home.</summary>
        public bool DebugCatchUpPending(int lotId)
        {
            var l = LotById(lotId);
            if (S.era == Era.Camp || l == null || l.retired || l.lookMonth < 0 || !Encyclopedia.IsHome(l.kind)) return false;
            ClearPending();
            l.lookEra = S.era - 1; l.look = 0; l.lookMonth = S.month;
            LogLook(l);
            MakePending(l);
            return true;
        }

        /// <summary>A set change keeps the look and its month (the house is not rebuilt); the log gets the change at this month.</summary>
        void LogSetChange(Lot l) => St.houseLooks.Add(new HouseLookChange { lot = l.id, month = S.month, set = l.houseSet, era = l.lookEra, look = l.look });
    }
}
