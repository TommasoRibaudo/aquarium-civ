using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim
{
    /// <summary>
    /// #893 (#686 house looks): the chronicle line of each era's first look change (<see cref="Settlement.CompletePendingLook"/>), and the
    /// debug cheats (the panel's buttons are lane B's). The line has its own id range so the shared ids (and the id-keyed dice) never shift
    /// (the #788 lesson). The view's API is on <see cref="Settlement"/>: <see cref="Settlement.LookPending"/>,
    /// <see cref="Settlement.NextLookOf"/>, <see cref="Settlement.CompletePendingLook"/>, <see cref="Settlement.LookAt"/>.
    /// </summary>
    public partial class SimCore
    {
        public const int HouseLookLineIdBase = 1_900_000_000;
        public const string HouseLookKind = "house_look";

        /// <summary>The era's first look change: who lives there (the household head the home was given; else the family whose yard it
        /// stands round), and the line.</summary>
        internal void HouseLookLine(Lot l, Era from, bool catchUp)
        {
            Notable head = null;
            string family = null;
            var st = State.settle;
            if (st?.homes != null)
                foreach (var h in st.homes)
                    if (h.lot == l.id && FindNotable(h.head) is Notable n && n.alive) { head = n; break; }
            if (head == null && l.yard != 0 && st?.familyYards != null)
                foreach (var f in st.familyYards)
                    if (f.yard == l.yard && !string.IsNullOrEmpty(f.family)) { family = f.family; break; }
            RecordAs(HouseLookLineIdBase + (int)State.era, HouseLookKind, HouseLookText(head?.name, from, State.era, catchUp, family), 0.6f, head?.id ?? -1, -1);
        }

        /// <summary>The line's words (tests read them). [est] writing-events.md: who did what, one picture, the era's word for a home (tents in
        /// the camp, huts in the village, houses in the town). A catch-up rebuilds an old home in the new era's first look; a second look is a
        /// new roof (in the camp, a painted band on the tent).</summary>
        public static string HouseLookText(string who, Era from, Era era, bool catchUp, string family = null)
        {
            string fam = who != null ? $"{who}'s family" : family != null ? $"The {family} family" : "A family";
            if (catchUp) return $"{fam} took down their old {HomeWord(from)} and built a {HomeWord(era)} in its place.";
            if (era == Era.Camp) return $"{fam} painted a band round their tent, the first in the camp.";
            return $"{fam} put a new roof on their {HomeWord(era)}, the first new roof in the {(era == Era.Town ? "town" : "village")}.";
        }

        static string HomeWord(Era e) => e == Era.Camp ? "tent" : e == Era.Village ? "hut" : "house";

        // ---------------- debug (#893): what happened, for the panel's toast ----------------
        /// <summary>"Next house upgrades now".</summary>
        public string DebugHouseUpgradeNow()
        {
            var st = Settlement;
            if (st == null) return "no settlement";
            var l = st.DebugUpgradeNextNow();
            return l == null ? "no house has a next look" : $"lot {l.id} now shows {l.houseSet} {l.lookEra} look {l.look}";
        }

        /// <summary>"Next house in line now" (its pile by the door; the beat plays it).</summary>
        public string DebugHousePendingNow()
        {
            var st = Settlement;
            if (st == null) return "no settlement";
            var l = st.DebugPendingNow();
            return l == null ? "no house has a next look" : $"lot {l.id} is next in line";
        }

        /// <summary>"All homes to the first look" (0) / "to the second look" (1).</summary>
        public string DebugAllHomesToLook(int look)
        {
            var st = Settlement;
            if (st == null) return "no settlement";
            return $"{st.DebugAllHomesToLook(look)} homes to {State.era} look {(look <= 0 ? 0 : 1)}";
        }

        /// <summary>"Flip the box's lean".</summary>
        public string DebugFlipHouseLean()
        {
            var st = Settlement;
            if (st == null) return "no settlement";
            return $"the box now leans {st.DebugFlipLean()}";
        }

        /// <summary>"Set this house to A / C".</summary>
        public string DebugSetHouseSet(int lotId, HouseSet set)
        {
            var st = Settlement;
            if (st == null) return "no settlement";
            return st.DebugSetHouseSet(lotId, set) ? $"lot {lotId} is set {set}" : $"lot {lotId} is not a home";
        }
    }
}
