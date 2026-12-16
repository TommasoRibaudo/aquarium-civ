using System;
using System.Collections.Generic;

namespace AquariumCiv.Life
{
    /// <summary>
    /// #1011 (people-and-narrator B6): "with" stops being a label. A stay that names someone (eating with a partner, chatting with a
    /// friend, sitting together, the family at the elder's stool) is a meeting only when that someone is really there: at the same
    /// place, standing still, for most of the stay. Measured on the build-4 watch, 70 % of the rows that named a partner had them out
    /// of reach (lunch named the partner who ate at their own field; the evening sit named a partner who had gone home).
    ///
    /// Each named stay is checked against the other's own day. When they aren't there, a meal or a sit is shared with whoever is:
    /// the household first, then the one they work beside, a friend, then anyone at that spot doing the same (the lunch brought out to
    /// the field is eaten with the people working round it, B3/B6). Nobody there: the stay names nobody (a sit together becomes a sit
    /// alone). Scenes keep their own casts. Deterministic from the day's plans; cached per day.
    /// </summary>
    public sealed partial class LifePlanner
    {
        readonly Dictionary<long, PersonRef> withCache = new Dictionary<long, PersonRef>();
        long withDay = long.MinValue;
        /// <summary>Tests and the watch: stays whose named partner wasn't there today, and of those, the ones shared with someone else.</summary>
        public int WithChecked { get; private set; }
        public int WithMissing { get; private set; }
        public int WithFound { get; private set; }

        static bool Shared(ActivityKind k) => k is ActivityKind.Eat or ActivityKind.Chat or ActivityKind.SitTogether or ActivityKind.SitOut or ActivityKind.SitWithOld;

        static bool SameDoing(ActivityKind a, ActivityKind b) => a == ActivityKind.Eat ? b == ActivityKind.Eat : Shared(b) && b != ActivityKind.Eat;

        /// <summary>Is <paramref name="q"/> at <paramref name="s"/>'s place, standing still, for most of it (half of the shorter of the two)?</summary>
        bool There(Person q, in Seg s, out ActivityKind doing)
        {
            doing = ActivityKind.None;
            var qs = DayOf(q);
            float mid = (s.start + s.end) * 0.5f;
            var o = qs[Find(qs, mid)];
            if (o.Moving || ActivityInfo.IsMove(o.kind) || o.place != s.place) return false;
            float overlap = Math.Min(o.end, s.end) - Math.Max(o.start, s.start);
            if (overlap < 0.5f * Math.Min(o.end - o.start, s.end - s.start)) return false;
            doing = o.kind;
            return true;
        }

        /// <summary>The person this stay is really with (see the class note); <see cref="PersonRef.None"/> when nobody is.</summary>
        PersonRef TrueWith(Person p, Seg[] segs, int i)
        {
            var s = segs[i];
            bool unnamedMeal = s.partner.IsNone && s.kind == ActivityKind.Eat && p.stage != LifeStage.Baby;
            if ((s.partner.IsNone && !unnamedMeal) || s.Moving || s.src == ActivitySource.Scene) return s.partner;
            if (withDay != dayInfo.day) { withCache.Clear(); withDay = dayInfo.day; }
            long key = ((long)p.key << 8) ^ i;
            if (withCache.TryGetValue(key, out var w)) return w;
            if (unnamedMeal)
            {
                // a meal that names nobody is still the household's when one of them eats right there (both face each other, B6)
                w = Instead(p, s, householdOnly: true);
                withCache[key] = w;
                return w;
            }
            WithChecked++;
            w = s.partner;
            if (!byKey.TryGetValue(s.partner.Key, out var named) || !There(named, s, out _))
            {
                WithMissing++;
                w = Shared(s.kind) ? Instead(p, s) : PersonRef.None;
                if (!w.IsNone) WithFound++;
            }
            withCache[key] = w;
            return w;
        }

        /// <summary>Who shares this meal or sit instead: the household, then the one they work beside, a friend, then anyone there doing the same.</summary>
        PersonRef Instead(Person p, in Seg s, bool householdOnly = false)
        {
            Person best = null; int rank = int.MaxValue;
            foreach (var q in people)
            {
                if (q == p || q.stage == LifeStage.Baby) continue;
                int r = Household(p, q) ? 0 : q == p.coworker ? 1 : q == p.friend || q == p.reconciled ? 2 : 3;
                if (r >= rank || householdOnly && r > 0) continue;
                if (!There(q, s, out var doing) || !SameDoing(s.kind, doing)) continue;
                best = q; rank = r;
                if (r == 0) break;
            }
            return best != null ? best.who : PersonRef.None;
        }

        /// <summary>#1011: is <paramref name="q"/> sitting or standing still at one place over all of [<paramref name="from"/>, <paramref name="to"/>]
        /// in their own day (not working, not walking)? A visitor goes there.</summary>
        bool SitsStill(Person q, float from, float to, out Place at)
        {
            var qs = DayOf(q);
            var o = qs[Find(qs, from)];
            at = o.place;
            return !o.Moving && !ActivityInfo.IsMove(o.kind) && o.end >= to && Shared(o.kind) && o.kind != ActivityKind.Eat && IsValidPlace(o.place);
        }

        /// <summary>#1011: a stay's partner as it plays: the true one (and a sit together with nobody is a sit alone).</summary>
        void WithAsPlayed(Person p, Seg[] segs, int i, float hour, ref PersonActivity a)
        {
            if (segs[i].partner.IsNone && segs[i].kind != ActivityKind.Eat) return;
            var w = TrueWith(p, segs, i);
            // and at this moment: one who comes late to the meal (a carry to finish) or leaves first isn't there yet, or any more
            if (!w.IsNone && segs[i].src != ActivitySource.Scene && !segs[i].Moving && byKey.TryGetValue(w.Key, out var q))
            {
                var qs = DayOf(q);
                var o = qs[Find(qs, hour)];
                if (o.Moving || ActivityInfo.IsMove(o.kind) || o.place != segs[i].place) w = PersonRef.None;
            }
            if (w == a.partner) return;
            a.partner = w;
            if (w.IsNone && a.kind == ActivityKind.SitTogether) a.kind = ActivityKind.SitOut;
        }

        // ---------------------------------------------------------------- #1012: the view writes life back to the sim

        /// <summary>#1012 (B5): the named pairs who meet on this day as it plays: really together at a meal, an evening sit or a chat
        /// (the true "with", B6), or stopped together on the way. Read only: the view reports them to the sim once a day (PeopleView), and
        /// the sim keeps the ties; planning never writes the sim.</summary>
        public List<(int a, int b)> MeetingsOn(long day)
        {
            Sync();
            EnsureDay(day);
            var seen = new HashSet<(int, int)>();
            var l = new List<(int a, int b)>();
            void Add(Person p, Person q)
            {
                if (p?.n == null || q?.n == null || p == q || !p.Grown || !q.Grown) return;
                int a = Math.Min(p.n.id, q.n.id), b = Math.Max(p.n.id, q.n.id);
                if (seen.Add((a, b))) l.Add((a, b));
            }
            foreach (var p in people)
            {
                if (p.n == null || !p.Grown) continue;
                var segs = DayOf(p);
                for (int i = 0; i < segs.Length; i++)
                {
                    var s = segs[i];
                    if (s.Moving || ActivityInfo.IsMove(s.kind) || s.partner.IsNone) continue;
                    var w = TrueWith(p, segs, i);
                    if (!w.IsNone) Add(p, FindPerson(w));
                }
                var runs = RunInsOf(p);
                if (runs != null)
                    foreach (var r in runs)
                        if (r.kind != ActivityKind.Wave && !r.partner.IsNone) Add(p, FindPerson(r.partner));
            }
            return l;
        }

        // ---------------------------------------------------------------- #1012: loss lasts a season (B5)

        readonly Dictionary<int, AquariumCiv.Sim.Notable> missCache = new Dictionary<int, AquariumCiv.Sim.Notable>();

        /// <summary>Who this person is missing (a partner, a child, a parent or a friend dead under a season ago), null if no one.</summary>
        AquariumCiv.Sim.Notable Missing(Person p)
        {
            if (p?.n == null || !p.Grown) return null;
            if (!missCache.TryGetValue(p.key, out var m)) { m = sim.MissingNow(p.n); missCache[p.key] = m; }
            return m;
        }

        /// <summary>#1012 (B94.a): the first evening after the death and every other one of the season they go to the graves (in a camp, the
        /// remembering place) when the evening sits start, alone, head down; family bring a flower (the Mourning scene's pose, B7.b). Then
        /// the evening sit. (Before the evening gathered, the day's last carry left no room for it on most days.)</summary>
        public const float GraveStay = 0.4f;

        bool GraveVisitTonight(Person p, DayInfo d, out Prop flower)
        {
            flower = Prop.None;
            var m = Missing(p);
            // the day itself is the Mourning scene's; then the first evening after it and every other one (a played day is a month's sample)
            if (m == null || EveningBusy(p) || d.day <= m.diedMonth || (d.day - m.diedMonth) % 2 == 0) return false;
            if (m.id == p.n.partnerId || m.parentId == p.n.id || m.id == p.n.parentId) flower = Prop.Flower;
            return true;
        }

        /// <summary>The one who comes to sit with a mourner tonight: someone of their household first, then a close friend, then a friend;
        /// grown, on the green tonight, not missing the same person under a month ago; every other evening of the season.</summary>
        Person ComforterOf(Person m, DayInfo d)
        {
            var lost = Missing(m);
            if (lost == null || StyleOf(m, d) != EveningStyle.Gather || EveningBusy(m) || R(m.key, d.day, 1013) >= 0.5f) return null;
            Person best = null; int rank = int.MaxValue;
            foreach (var q in people)
            {
                if (q == m || q.n == null || !q.Grown || EveningBusy(q) || StyleOf(q, d) != EveningStyle.Gather) continue;
                if (Missing(q) != null) continue; // they are missing someone themselves: they sit with their own
                int r = Household(m, q) ? 0 : sim.Warmth(m.n.id, q.n.id) >= AquariumCiv.Sim.SimCore.CloseAt ? 1 : sim.Warmth(m.n.id, q.n.id) >= AquariumCiv.Sim.SimCore.FriendAt ? 2 : int.MaxValue;
                if (r < rank || (r == rank && best != null && q.key < best.key)) { best = q; rank = r; }
            }
            return best;
        }

        /// <summary>The evening sits start at 19.1, after the talk; on a pot night at the long table, once the bowls are done.</summary>
        float SitFrom(DayInfo d) => d.supper == AquariumCiv.Sim.SupperPick.Pot && HasSupperTable ? SupperEatUntil + 0.05f : 19.1f;

        /// <summary>The evening sit of a mourner (alone at the shared spot, or with the one who comes) and of the one who comes.</summary>
        void MissingSit(Person p, DayInfo d, List<Seg> list)
        {
            if (StyleOf(p, d) != EveningStyle.Gather) return;
            float from = SitFrom(d);
            if (Missing(p) != null)
            {
                if (GraveVisitTonight(p, d, out var flower))
                {
                    Put(list, Mk(ActivityKind.Mourn, from, from + GraveStay, remembering, flower, ActivitySource.Schedule), d);
                    from += GraveStay;
                }
                var c = ComforterOf(p, d);
                float until = EndOfEvening(p, d) - 0.05f;
                if (c != null) until = Math.Min(until, EndOfEvening(c, d) - 0.05f);
                if (until >= from + 0.05f) Put(list, Mk(c != null ? ActivityKind.SitTogether : ActivityKind.SitOut, from, until, SmallGroups(d), Prop.None, ActivitySource.Schedule, c != null ? c.who : PersonRef.None), d);
                return;
            }
            foreach (var m in people)
            {
                if (m == p || m.n == null || ComforterOf(m, d) != p) continue;
                if (GraveVisitTonight(m, d, out _)) from += GraveStay; // they come once the mourner is back from the graves
                float until = Math.Min(EndOfEvening(p, d), EndOfEvening(m, d)) - 0.05f;
                if (until >= from + 0.05f) Put(list, Mk(ActivityKind.SitTogether, from, until, SmallGroups(d), Prop.None, ActivitySource.Schedule, m.who), d);
                return;
            }
        }
    }
}
