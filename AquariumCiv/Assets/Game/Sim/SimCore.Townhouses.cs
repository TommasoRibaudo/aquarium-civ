using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim
{
    /// <summary>
    /// #861 step 2b (branch vs/861-step2b-townhouses, for the owner to compare): the History line of a young household's move to a
    /// house on a square (<see cref="Settlement.TryMoveOut"/>), and the debug cheat. The line has its own id range so the shared ids (and
    /// the id-keyed dice) never shift (the #788 lesson).
    /// </summary>
    public partial class SimCore
    {
        public const int MoveLineIdBase = 1_400_000_000;
        public const string MovedOutKind = "moved_out";

        /// <summary>[est] (writing-events.md: says who did what, one picture, the town's word "house", the village's "hut"):
        /// "{A} and {B} left {P}'s crowded house for a house on the church square." Without a parent there: "the crowded family house".</summary>
        internal void MoveOutLine(MoveOut m, int index, bool churchSquare)
        {
            var a = FindNotable(m.head);
            if (a == null) return;
            var b = m.partner >= 0 ? FindNotable(m.partner) : null;
            var p = m.parent >= 0 ? FindNotable(m.parent) : null;
            RecordAs(MoveLineIdBase + index, MovedOutKind, MoveOutText(a.name, b?.name, p?.name, State.era, churchSquare), 0.55f, a.id, b?.id ?? -1);
        }

        /// <summary>The line's words (tests read them).</summary>
        public static string MoveOutText(string a, string b, string parent, Era era, bool churchSquare)
        {
            string house = era == Era.Town ? "house" : "hut";
            string who = b != null ? $"{a} and {b}" : a;
            string from = parent != null ? $"{parent}'s crowded {house}" : $"the crowded family {house}";
            string where = churchSquare ? "on the church square" : "by the market";
            return $"{who} left {from} for a {house} {where}.";
        }

        /// <summary>Debug (the panel's "Move a young household to the square now"): the move at once, skipping the waits between moves and
        /// new houses, and moves a couple with kids from any home (Settlement.FindMover family) so 2+ carry; never without the church square or the room. What happened.</summary>
        public string DebugMoveOutNow()
        {
            var st = Settlement;
            if (st == null) return "no settlement";
            var m = st.TryMoveOut(true, out string why);
            if (m == null) return "nobody moved: " + why;
            var a = FindNotable(m.head);
            return $"{a?.name}'s household moved from lot {m.fromLot} to the house {m.toLot} on the square";
        }
    }
}
