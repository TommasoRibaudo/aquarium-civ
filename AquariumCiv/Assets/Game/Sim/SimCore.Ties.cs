using System;
using System.Collections.Generic;
using System.Linq;

namespace AquariumCiv.Sim
{
    /// <summary>#1012 (people-and-narrator.md §B5): ties grow from life. Each notable keeps a warmth to the people they know (a
    /// <see cref="Bond"/>, the same on both sides). Meetings the view saw and work side by side warm it; a clash (a quarrel, one passed
    /// over) cools it; a tie nobody keeps up drifts back toward nothing. Warm enough is a friend, cold enough a rival; friendId and
    /// rivalId stay the closest of each, so everything that reads them goes on working. The story roll's friendship and rivalry are
    /// a rare spark now: a start that life keeps up or lets go. A death: the tie is missed for a season, then it eases and leaves room.
    /// No dice here: only what happened.</summary>
    public partial class SimCore
    {
        /// <summary>Warm enough to call a friend (and as cold, a rival).</summary>
        public const float FriendAt = 0.5f;
        /// <summary>A friend or rival stays one until the warmth is back this close to nothing (so a tie doesn't flicker on one month).</summary>
        public const float LetGoAt = 0.25f;
        /// <summary>A close friend: the one who comes to sit with them in a loss.</summary>
        public const float CloseAt = 0.75f;
        /// <summary>One month the view saw them meet (a meal, an evening, a chat on the way): about six such months make a friend.</summary>
        public const float MeetWarmth = 0.09f;
        /// <summary>A month at the same work, side by side: half a meeting.</summary>
        public const float WorkWarmth = 0.045f;
        /// <summary>A month nobody kept it up, after a season of not meeting: a friend of 0.6 lets go about half a year later.</summary>
        public const float FadePerMonth = 0.06f;
        /// <summary>A tie fades once nobody has kept it up for this long (a season): meeting now and then is keeping it up.</summary>
        public const int FadeAfterMonths = SimConfig.MonthsPerYear / 4;
        /// <summary>A quarrel, or one passed over for the other: one clash undoes a few good months.</summary>
        public const float ClashCold = 0.35f;
        /// <summary>The story roll's spark: just over the line, to be kept up or let go.</summary>
        public const float SparkWarmth = 0.6f;
        /// <summary>A loss is missed for about a season.</summary>
        public const int MissMonths = SimConfig.MonthsPerYear / 4;
        /// <summary>A person keeps track of this many people; the faintest go first.</summary>
        public const int BondsKept = 8;
        const int TieEventsKept = 60;

        public Bond BondOf(Notable a, int otherId) => a?.bonds?.FirstOrDefault(b => b.otherId == otherId);
        public float Warmth(int a, int b) => BondOf(FindNotable(a), b)?.warmth ?? 0f;

        Bond EnsureBond(Notable a, int otherId)
        {
            a.bonds ??= new List<Bond>();
            var b = BondOf(a, otherId);
            if (b == null) { b = new Bond { otherId = otherId }; a.bonds.Add(b); }
            return b;
        }

        /// <summary>Sets both sides' warmth (a bond is the same both ways).</summary>
        void SetWarmth(Notable a, Notable b, float w, bool kept)
        {
            w = Math.Clamp(w, -1f, 1f);
            var x = EnsureBond(a, b.id); var y = EnsureBond(b, a.id);
            x.warmth = y.warmth = w;
            if (kept) x.keptMonth = y.keptMonth = State.month;
        }

        /// <summary>The view saw these two meet (B6: a shared meal, an evening sit, a chat on the way, work together). Counted once
        /// per pair per month, at the month's step; it moves no plan now (the planner's signature doesn't read it).</summary>
        public void ReportMeeting(int a, int b)
        {
            if (a == b || a < 0 || b < 0) return;
            if (a > b) (a, b) = (b, a);
            var l = State.metThisMonth;
            for (int i = 0; i + 1 < l.Count; i += 2) if (l[i] == a && l[i + 1] == b) return;
            l.Add(a); l.Add(b);
        }

        /// <summary>A clash (a quarrel, one passed over for the other, a trouble the other blocks) cools the tie.</summary>
        public void Clash(Notable a, Notable b)
        {
            if (a == null || b == null || a == b) return;
            SetWarmth(a, b, Warmth(a.id, b.id) - ClashCold, false);
        }

        /// <summary>The story roll's spark (or a choice's outcome): a tie starts just over the line, friend or rival.</summary>
        void Spark(Notable a, Notable b, bool friends)
        {
            if (a == null || b == null || a == b) return;
            float w = Warmth(a.id, b.id);
            SetWarmth(a, b, friends ? Math.Max(w, SparkWarmth) : Math.Min(w, -SparkWarmth), true);
            BondOf(a, b.id).tie = BondOf(b, a.id).tie = friends ? 1 : -1;
            TieEvent(a, b, friends ? "friends" : "rivals", "dice");
        }

        /// <summary>Made up (the story's reconcile): the coldness is gone, not yet warmth.</summary>
        void Reconciled(Notable a, Notable b)
        {
            if (a == null || b == null) return;
            SetWarmth(a, b, Math.Max(Warmth(a.id, b.id), 0f), true);
        }

        void TieEvent(Notable a, Notable b, string kind, string why)
        {
            State.tieEvents ??= new List<TieEvent>();
            State.tieEvents.Add(new TieEvent { month = State.month, a = a.id, b = b.id, kind = kind, why = why });
            if (State.tieEvents.Count > TieEventsKept) State.tieEvents.RemoveRange(0, State.tieEvents.Count - TieEventsKept);
        }

        /// <summary>Old saves: the friend and the rival the dice gave become bonds, once.</summary>
        void SeedBonds()
        {
            if (State.bondsSeeded) return;
            State.bondsSeeded = true;
            foreach (var n in State.notables)
            {
                n.bonds ??= new List<Bond>();
                var f = FindNotable(n.friendId);
                if (f != null && BondOf(n, f.id) == null) { SetWarmth(n, f, SparkWarmth, true); BondOf(n, f.id).tie = BondOf(f, n.id).tie = 1; }
                var r = FindNotable(n.rivalId);
                if (r != null && BondOf(n, r.id) == null) { SetWarmth(n, r, -SparkWarmth, true); BondOf(n, r.id).tie = BondOf(r, n.id).tie = -1; }
            }
        }

        static bool Works(Notable n) => n.alive && n.age >= 16f && !string.IsNullOrEmpty(n.job) && n.job != "elder";

        void KeptUnwatched(long m)
        {
            foreach (var n in State.notables)
                if (n.alive && n.bonds != null)
                    foreach (var b in n.bonds) if (b.tie != 0 && Alive(b.otherId) != null) b.keptMonth = m;
        }

        void WorkmatesMonth(long m)
        {
            var workers = State.notables.Where(Works).OrderBy(n => n.id).ToList();
            var done = new HashSet<(int, int)>();
            foreach (var a in workers)
            {
                Notable mate = null; float best = float.MinValue; int gap = int.MaxValue;
                foreach (var o in workers)
                {
                    if (o == a || o.job != a.job) continue;
                    float w = Warmth(a.id, o.id);
                    int g = o.id > a.id ? o.id - a.id : int.MaxValue / 2 + a.id - o.id; // the next one along, wrapping
                    if (w > best + 1e-4f || Math.Abs(w - best) <= 1e-4f && g < gap) { mate = o; best = w; gap = g; }
                }
                if (mate == null || !done.Add((Math.Min(a.id, mate.id), Math.Max(a.id, mate.id)))) continue;
                var x = BondOf(a, mate.id);
                // A rival at the same work: the work doesn't mend it (it is where they clash); it only keeps it.
                if (x != null && x.warmth < 0f) { x.keptMonth = m; var y = BondOf(mate, a.id); if (y != null) y.keptMonth = m; continue; }
                SetWarmth(a, mate, (x?.warmth ?? 0f) + WorkWarmth, true);
            }
        }

        /// <summary>The month's ties (Step, after the deaths and the story roll): meetings and shared work warm, the rest drift, the
        /// dead are missed for a season and then let go; friendId and rivalId follow.</summary>
        void TiesStep()
        {
            SeedBonds();
            var s = State;
            long m = s.month;
            // Met: what the view saw this month (its played day: a meal, an evening, work side by side, a chat on the way).
            var met = s.metThisMonth;
            bool watched = met.Count > 0;
            for (int i = 0; i + 1 < met.Count; i += 2)
            {
                var a = Alive(met[i]); var b = Alive(met[i + 1]);
                if (a == null || b == null) continue;
                SetWarmth(a, b, Warmth(a.id, b.id) + MeetWarmth, true);
            }
            met.Clear();
            // A month nobody watched (offline, or the box closed): the sim stands in for it with what it knows. Friends and rivals went on
            // seeing each other (the evenings, the quarrels: they fade only when life on screen stops keeping them), and the work.
            // Side by side is one workmate, not the whole crew: each worker's own (the one they get on with best, else the next
            // one along), so a crew of six makes a friend or two, not fifteen.
            if (!watched) { WorkmatesMonth(m); KeptUnwatched(m); }
            foreach (var n in s.notables)
            {
                if (!n.alive || n.bonds == null) continue;
                for (int i = n.bonds.Count - 1; i >= 0; i--)
                {
                    var bd = n.bonds[i];
                    var o = FindNotable(bd.otherId);
                    if (o == null) { n.bonds.RemoveAt(i); continue; }
                    if (!o.alive)
                    {
                        // A loss: missed for a season, then it eases (and leaves room for someone new).
                        if (bd.missedFrom < 0)
                        {
                            bd.missedFrom = o.diedMonth >= 0 ? Math.Min(o.diedMonth, m) : m;
                            if (bd.tie == 1) TieEvent(n, o, "missed", "loss");
                        }
                        if (m - bd.missedFrom >= MissMonths)
                        {
                            if (bd.tie == 1) TieEvent(n, o, "eased", "loss");
                            n.bonds.RemoveAt(i);
                        }
                        continue;
                    }
                    if (m - bd.keptMonth < FadeAfterMonths) continue;
                    // Nobody kept it up for a season: back toward nothing (a grudge cools more slowly than a friendship fades).
                    if (bd.warmth > 0f) bd.warmth = Math.Max(0f, bd.warmth - FadePerMonth);
                    else if (bd.warmth < 0f) bd.warmth = Math.Min(0f, bd.warmth + FadePerMonth * 0.5f);
                }
                // A few people known well: the faintest living tie goes first.
                while (n.bonds.Count > BondsKept)
                {
                    int k = -1;
                    for (int i = 0; i < n.bonds.Count; i++)
                    {
                        var o = FindNotable(n.bonds[i].otherId);
                        if (o == null || !o.alive) continue;
                        if (k < 0 || Math.Abs(n.bonds[i].warmth) < Math.Abs(n.bonds[k].warmth)) k = i;
                    }
                    if (k < 0) break;
                    var gone = FindNotable(n.bonds[k].otherId);
                    gone?.bonds?.RemoveAll(x => x.otherId == n.id); // #1033: a tie is the same both ways, so it goes on both sides
                    n.bonds.RemoveAt(k);
                }
            }
            TieStates();
            FollowBonds();
        }

        /// <summary>Family (a partner, a parent or child, brother or sister) is its own tie: warm or not, never "friends".</summary>
        bool Family(Notable a, Notable b) =>
            a.partnerId == b.id || b.partnerId == a.id || a.parentId == b.id || b.parentId == a.id || (a.parentId >= 0 && a.parentId == b.parentId);

        /// <summary>Each living pair's tie from its warmth: friends from FriendAt until back under LetGoAt, rivals the same below
        /// nothing; a change is a tie made or broken by life.</summary>
        void TieStates()
        {
            foreach (var n in State.notables)
            {
                if (!n.alive || n.bonds == null) continue;
                foreach (var bd in n.bonds)
                {
                    var o = FindNotable(bd.otherId);
                    if (o == null || !o.alive) continue;
                    int was = bd.tie;
                    int now = Family(n, o) ? 0
                        : bd.warmth >= FriendAt ? 1 : bd.warmth <= -FriendAt ? -1
                        : was == 1 && bd.warmth >= LetGoAt ? 1 : was == -1 && bd.warmth <= -LetGoAt ? -1 : 0;
                    if (now == was) continue;
                    bd.tie = now;
                    if (n.id > o.id) continue; // once per pair (both sides move alike)
                    bool spark = FreshSpark(n.id, o.id);
                    if (was == 1) TieEvent(n, o, "drifted", "life");
                    if (was == -1 && !spark) TieEvent(n, o, "reconciled", "life");
                    if (now == 1 && !spark) { TieEvent(n, o, "friends", "life"); FriendsLine(n, o); }
                    if (now == -1 && !spark) TieEvent(n, o, "rivals", "life");
                }
            }
        }

        /// <summary>A friendship life made is a story too (the chronicle; the narrator tells it): how they came to it, at the same work or
        /// over the evenings they kept meeting.</summary>
        // Told in turn (#61), so a box doesn't read the same sentence twice running.
        static readonly string[] FriendsAtWorkLines =
        {
            "{0} and {1} became friends, working side by side.",
            "A season at the same work, and {0} and {1} were friends.",
            "{0} and {1} worked together long enough to become friends.",
        };
        static readonly string[] FriendsMeetingLines =
        {
            "{0} and {1} became friends over the evenings they kept meeting.",
            "{0} and {1} kept running into each other, and now they are friends.",
            "Evening after evening {0} and {1} sat together. They are friends now.",
        };
        static readonly string[] FriendsAgainLines =
        {
            "{0} and {1} are friends again.",
            "{0} and {1} found their way back to being friends.",
        };

        void FriendsLine(Notable a, Notable b)
        {
            bool work = Works(a) && Works(b) && a.job == b.job;
            bool again = State.tieEvents.Exists(e => e.kind == "drifted" && (e.a == a.id && e.b == b.id || e.a == b.id && e.b == a.id));
            string line = again ? Nth(FriendsAgainLines, Told("friendship", a.id)) : Nth(work ? FriendsAtWorkLines : FriendsMeetingLines, Told("friendship", a.id) + a.id);
            Chronicle("friendship", string.Format(line, a.FullName, b.FullName), 0.45f, a.id, b.id);
        }

        /// <summary>friendId and rivalId follow the bonds: the friend stays while they are friends (a dead one is kept, as the late
        /// friend, for the season they are missed); otherwise the warmest friend. The rival the same, the coldest.</summary>
        void FollowBonds()
        {
            foreach (var n in State.notables)
            {
                if (!n.alive) continue;
                n.bonds ??= new List<Bond>();
                // A friend or rival set from outside (a choice's outcome, a cheat, an old test) is a spark: a bond from now on.
                var f0 = Alive(n.friendId); if (f0 != null && BondOf(n, f0.id) == null) { SetWarmth(n, f0, SparkWarmth, true); BondOf(n, f0.id).tie = BondOf(f0, n.id).tie = 1; }
                var r0 = Alive(n.rivalId); if (r0 != null && BondOf(n, r0.id) == null) { SetWarmth(n, r0, -SparkWarmth, true); BondOf(n, r0.id).tie = BondOf(r0, n.id).tie = -1; }
                var cur = BondOf(n, n.friendId);
                var curO = FindNotable(n.friendId);
                bool keep = cur != null && curO != null && (curO.alive ? cur.tie == 1 : cur.missedFrom >= 0);
                if (!keep) n.friendId = Pick(n, 1);
                var rv = BondOf(n, n.rivalId);
                var rvO = FindNotable(n.rivalId);
                if (!(rv != null && rvO != null && rvO.alive && rv.tie == -1)) n.rivalId = Pick(n, -1);
            }
        }

        /// <summary>The warmest friend (tie 1) or the coldest rival (tie -1) among the living, -1 if none.</summary>
        int Pick(Notable n, int tie)
        {
            Bond best = null;
            foreach (var b in n.bonds)
            {
                if (b.tie != tie || Alive(b.otherId) == null) continue;
                if (best == null || b.warmth * tie > best.warmth * tie) best = b;
            }
            return best?.otherId ?? -1;
        }

        /// <summary>This month's spark already said it (the dice made it, not life).</summary>
        bool FreshSpark(int a, int b) => State.tieEvents != null && State.tieEvents.Any(e => e.month == State.month && e.why == "dice" && ((e.a == a && e.b == b) || (e.a == b && e.b == a)));

        /// <summary>Living friends (warm enough), warmest first: the person card, the planner's friends.</summary>
        public List<Notable> FriendsOf(Notable n)
        {
            var l = new List<Notable>();
            if (n?.bonds == null) return l;
            foreach (var b in n.bonds.OrderByDescending(b => b.warmth))
            {
                var o = Alive(b.otherId);
                if (o != null && b.tie == 1) l.Add(o);
            }
            return l;
        }

        /// <summary>#1012 loss: who this person is missing now (a partner, a parent, a child or a friend dead under a season ago), the
        /// closest first; null if no one.</summary>
        public Notable MissingNow(Notable n)
        {
            if (n == null || !n.alive) return null;
            Notable best = null; int rank = int.MaxValue;
            void Consider(Notable o, int r)
            {
                if (o == null || o.alive || o.diedMonth < 0 || State.month - o.diedMonth >= MissMonths || State.month < o.diedMonth) return;
                if (r < rank) { best = o; rank = r; }
            }
            Consider(FindNotable(n.partnerId), 0);
            foreach (var c in State.notables) if (c.parentId == n.id) Consider(c, 1);
            Consider(FindNotable(n.parentId), 2);
            if (n.bonds != null)
                foreach (var b in n.bonds) if (b.tie == 1 && b.missedFrom >= 0) Consider(FindNotable(b.otherId), 3);
            return best;
        }

        /// <summary>#1012 cheat: these two get a month's worth of meetings now (the debug panel's "make friends").</summary>
        public void DebugWarm(int a, int b, int months)
        {
            var x = Alive(a); var y = Alive(b);
            if (x == null || y == null || x == y) return;
            SetWarmth(x, y, Warmth(a, b) + MeetWarmth * months, true);
            FollowBonds();
        }

        /// <summary>#1012 cheat (debug panel "A friend dies"): two grown friends, close (warmth 0.8, as a few good years make), and one of
        /// them dies now, so the other's season of missing can be watched. Returns the survivor; null if no pair fits.</summary>
        public Notable DebugFriendDies(out Notable dead, out string why)
        {
            dead = null; why = "";
            var grown = State.notables.Where(n => n.alive && n.age >= 18f).OrderBy(n => n.id).ToList();
            foreach (var a in grown)
                foreach (var b in grown)
                {
                    if (a == b || a.partnerId == b.id || a.parentId == b.id || b.parentId == a.id || a.rivalId == b.id) continue;
                    if (State.roles != null && State.roles.Any(r => r.holderId == b.id)) continue; // not a role holder: the role's own story would follow
                    SetWarmth(a, b, 0.8f, true);
                    BondOf(a, b.id).tie = BondOf(b, a.id).tie = 1;
                    a.friendId = b.id; b.friendId = a.id;
                    b.alive = false; b.diedMonth = State.month;
                    Chronicle("death", $"{b.FullName}, {b.trait}, died at {Math.Floor(b.age)}.", 0.85f, b.id);
                    dead = b;
                    return a;
                }
            why = "no two grown people who are not family";
            return null;
        }
    }
}
