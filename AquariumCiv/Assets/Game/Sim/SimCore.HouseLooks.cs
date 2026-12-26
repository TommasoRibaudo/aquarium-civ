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

        /// <summary>The era's first second look (the first new roof, the staged first; owner 2026-12-04): who lives there (the household head
        /// the home was given; else the family whose yard it stands round), and the line. Catch-ups after an era change have no line.</summary>
        internal void HouseLookLine(Lot l)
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
            int id = HouseLookLineIdBase + (int)State.era;
            State.chronicle.RemoveAll(e => e.id == id); // #897: only the "Stage the first upgrade" cheat tells an era's first twice: one line, the latest
            RecordAs(id, HouseLookKind, HouseLookText(head?.name, State.era, family, l.houseSet), 0.6f, head?.id ?? -1, -1);
        }

        /// <summary>The line's words (tests read them). writing-events.md: who did what, one picture. #897 (B85.4, owner 2026-12-04, open
        /// question 5 ★): the staged first shows the neighbours passing the new roof hand to hand, so the line says that; the material is the
        /// set's and the era's (village A straw, village C shingles, the town slates). It says "roof", so the era's word for a home never clashes.
        /// No head alive: the family whose yard it is, else "a family". In the camp the second look is a painted band on the tent (unchanged).</summary>
        public static string HouseLookText(string who, Era era, string family = null, HouseSet set = HouseSet.A)
        {
            if (era == Era.Camp)
            {
                string fam = who != null ? $"{who}'s family" : family != null ? $"The {family} family" : "A family";
                return $"{fam} painted a band round their tent, and everyone came to look. It was the first painted tent in the camp.";
            }
            string whose = who != null ? $"{who}'s" : family != null ? $"the {family} family's" : "a family's";
            string stuff = era == Era.Town ? "slates" : set == HouseSet.C ? "shingles" : "straw";
            return $"The neighbours passed {stuff} up to {whose} roof, hand to hand. It was the first new roof in the {(era == Era.Town ? "town" : "village")}.";
        }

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

        /// <summary>#897 "Stage the first upgrade": the era's first new roof again (its flag cleared, waiting catch-ups finished, the nearest home
        /// in the era's first look next in line). The beat plays it as the staged first (S.a, or S.b in a camp).</summary>
        public string DebugStageEraFirst()
        {
            var st = Settlement;
            if (st == null) return "no settlement";
            var l = st.DebugStageEraFirst();
            return l == null ? "no home left in the era's first look" : $"lot {l.id} is next in line as the {State.era}'s first new roof";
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
