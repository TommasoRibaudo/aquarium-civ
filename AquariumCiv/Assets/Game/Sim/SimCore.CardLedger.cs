using System;
using System.Collections.Generic;
using System.Linq;

namespace AquariumCiv.Sim
{
    /// <summary>What the player has read of the chronicle cards (#75), saved with the box so it survives a kill.</summary>
    [Serializable]
    public class CardLedger
    {
        /// <summary>A save from before the ledger (the field keeps this default): see SimCore.StartCardLedger.</summary>
        public const long NotStarted = -2;
        public long since = NotStarted;     // every entry up to this month is done with (exclusive, like ReturnCards)
        public List<int> read = new();      // entries after since that were read (cards are not read in month order)
        public List<int> viewed = new();    // people whose card was opened since the last return (§2.2: +0.05)
    }

    /// <summary>
    /// The unread side of the cards (#75; chronicle-and-history.md §2.2: "unread cards wait for the next open; nothing is lost").
    /// Two things leave the stack only when they are resolved, not when read: an open wish ("it just stops once given") and a
    /// waiting era ("the era waits"). Story only: no dice, nothing in the economy reads this.
    /// </summary>
    public partial class SimCore
    {
        /// <summary>A new world starts with nothing read; a save from before the ledger starts now, or the whole history
        /// would come back as "unread" (the save's own time away is still told: this runs before the catch-up).</summary>
        void StartCardLedger()
        {
            var c = State.cards ??= new CardLedger();
            if (c.since == CardLedger.NotStarted) c.since = State.month > 0 ? State.month : -1;
        }

        /// <summary>"Ready for a new age" is stale once the age came, or for an older age.</summary>
        bool EraReadyLive(ChronicleEntry e) => e.kind != "era-ready" || (State.eraReady && e.month >= State.eraReadyMonth);

        /// <summary>Stays in the stack, read or not, until it's resolved.</summary>
        bool CardWaits(ChronicleEntry e) =>
            (e.kind == "dilemma" && DilemmaCardLive(e)) || (e.kind == "era-ready" && EraReadyLive(e));

        bool CardUnread(ChronicleEntry e, HashSet<int> read) =>
            e.month > State.cards.since && !read.Contains(e.id) && ShownAsCard(e) && WishCardLive(e) && EraReadyLive(e) && !MomentHidesCard(e) // #369: a held ceremony is watched, not a card
            && CardFresh(e);

        /// <summary>Tester 2026-12-07 (owner-approved): an unread story older than this many years no longer comes back on a return; it
        /// stays in History. The return banner showed a founder's wedding ("Greta married Hal") in year 361 and again in year 793. [est]: a
        /// long night away is ~8-12 years (1 real hour = 1 year), so the best of a night and a little before it still comes.</summary>
        public const int CardFreshYears = 12;
        /// <summary>Tester 2026-12-07: a story about someone who died longer ago than this no longer comes back on a return (their death's own
        /// card is fresh for this long, so "X died" still comes, and a story told just before their death still does). [est]</summary>
        public const int CardDeadYears = 2;

        /// <summary>Recent enough for the return banner and the stack: from the last <see cref="CardFreshYears"/> years, and about nobody who
        /// died more than <see cref="CardDeadYears"/> ago (or is gone from the records). The rest stays in History, where every story stays.</summary>
        public bool CardFresh(ChronicleEntry e)
        {
            long now = State.month;
            if (now - e.month > CardFreshYears * (long)SimConfig.MonthsPerYear) return false;
            return !LongDead(e.notableId, now) && !LongDead(e.otherNotableId, now);
        }

        bool LongDead(int id, long now)
        {
            if (id < 0) return false;
            var n = FindNotable(id);
            if (n == null) return true; // gone from the records: long gone
            return !n.alive && (n.diedMonth < 0 || now - n.diedMonth > CardDeadYears * (long)SimConfig.MonthsPerYear);
        }

        /// <summary>The cards for a return from what's unread, whatever month it dates from.</summary>
        public ReturnStack UnreadCards(double realHoursAway, IEnumerable<int> viewedPeople = null) =>
            UnreadCardsCapped(CardCap(realHoursAway), viewedPeople);

        /// <summary><see cref="UnreadCards"/> with an explicit cap (debug).</summary>
        public ReturnStack UnreadCardsCapped(int cap, IEnumerable<int> viewedPeople = null)
        {
            AnnotateNew();
            var read = new HashSet<int>(State.cards.read);
            return BuildStack(State.chronicle.Where(e => CardUnread(e, read) || (ShownAsCard(e) && CardWaits(e))).ToList(), cap, viewedPeople);
        }

        /// <summary>Anything still unread (the dot on the history button). A wish or an era already read doesn't count.</summary>
        public bool HasUnreadCards
        {
            get
            {
                AnnotateNew();
                var read = new HashSet<int>(State.cards.read);
                return State.chronicle.Any(e => CardUnread(e, read));
            }
        }

        public bool IsCardRead(ChronicleCard c) => c != null && c.entries.All(e => e.month <= State.cards.since || State.cards.read.Contains(e.id));

        public void MarkCardRead(ChronicleCard c)
        {
            if (c == null) return;
            foreach (var e in c.entries)
                if (e.month > State.cards.since && !State.cards.read.Contains(e.id)) State.cards.read.Add(e.id);
        }

        /// <summary>The stack closed: move <see cref="CardLedger.since"/> up to the first unread entry and forget the read ids
        /// behind it, so the list stays as short as what's waiting. Never past last month: this month can still get stories.</summary>
        public void CompactCardLedger()
        {
            var c = State.cards;
            var read = new HashSet<int>(c.read);
            long first = State.month;
            foreach (var e in State.chronicle)
                if (e.month < first && (CardUnread(e, read) || MomentStillHeld(e))) first = e.month; // #369: never past a ceremony that may still become a card
            c.since = Math.Max(c.since, first - 1);
            var after = new HashSet<int>(State.chronicle.Where(e => e.month > c.since).Select(e => e.id));
            c.read.RemoveAll(id => !after.Contains(id));
        }

        /// <summary>Everything so far has been seen (the first run told it in its own card).</summary>
        public void CardsSeenToNow()
        {
            State.cards.since = Math.Max(State.cards.since, State.month);
            State.cards.read.Clear();
        }

        /// <summary>A person's card was opened: their stories score +0.05 on the next return (§2.2).</summary>
        public void NotePersonViewed(int notableId)
        {
            if (notableId >= 0 && !State.cards.viewed.Contains(notableId)) State.cards.viewed.Add(notableId);
        }

        /// <summary>The card's footer: "Year 34 · by the well" (§2.1).</summary>
        public string CardFooter(ChronicleCard c)
        {
            if (c == null) return "";
            string year = $"Year {YearNo(c.month)}"; // counts from Year 1 like History and the book
            var b = c.buildingId < 0 ? null : State.buildings.FirstOrDefault(x => x.id == c.buildingId);
            return b == null ? year : $"{year} · by the {Label(b)}";
        }

        /// <summary>Debug: every story is unread again.</summary>
        public void DebugClearCardsRead()
        {
            State.cards.since = -1;
            State.cards.read.Clear();
        }
    }
}
