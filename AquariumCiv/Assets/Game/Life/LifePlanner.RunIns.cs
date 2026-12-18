using System;
using System.Collections.Generic;

namespace AquariumCiv.Life
{
    /// <summary>
    /// Run-ins on the way (#197): two people whose walks pass close stop for a short beat. Friends and couples chat,
    /// rivals bicker, strangers wave. The beat is the existing Chat / Argue / Wave activity with the other as partner, laid
    /// over the walk as an interruption block (the same machinery as a Keeper reaction: the doll stops where it stands on
    /// the route, then walks on from there), so the view needs no new animation.
    ///
    /// Rare on purpose: a chance by tie per meeting, at most <see cref="RunInsPerDay"/> beats a day per person and one
    /// wave between strangers, and only on a walk with a stay of at least <see cref="MinStayAfter"/> hours after it, so a
    /// beat of a few real seconds only ever pushes an arrival a little later and never swallows a stay. Deterministic from
    /// (seed, the pair, the day) and the day's plan; nothing is saved.
    /// </summary>
    public sealed partial class LifePlanner
    {
        /// <summary>Beats a day per person at most (ties and strangers together).</summary>
        public const int RunInsPerDay = 2;
        /// <summary>Real seconds a beat lasts: a bicker, a chat, a wave between strangers.</summary>
        public const float BickerSeconds = 6f, ChatSeconds = 5f, WaveSeconds = 1.5f;
        /// <summary>How far (world units) someone will go out of their way to meet a friend or rival on a walk, and the share of days a pair does.</summary>
        const float InterceptUnits = 1f /* #989: a chance meeting, not a 4 u detour */, RivalDayChance = 0.34f, FriendDayChance = 0.6f;
        const float MinStayAfter = 0.8f, NearUnits = 0.4f, MinWalkForRunIn = 0.16f, ApartUnits = 0.17f;
        /// <summary>Walkers meeting stop where they are: closer than this, they'd stop on one spot.</summary>
        const float NotOnOneSpot = 0.1f;
        const float TieChance = 0.8f, KinChance = 0.5f, RivalChance = 0.7f, StrangerChance = 0.004f;

        readonly Dictionary<int, List<Seg>> runInCache = new Dictionary<int, List<Seg>>();
        long runInDay = long.MinValue;
        bool runInReady;
        int runInCount;

        /// <summary>Beats laid over today's walks (tests, the debug readout); builds the day's run-ins.</summary>
        public int RunInsToday { get { Sync(); EnsureRunIns(); return runInCount; } }

        /// <summary>Today's beats by kind: friends and kin chatting, rivals bickering, strangers waving (each beat counted once per person).</summary>
        public void RunInKindsToday(out int chats, out int bickers, out int waves)
        {
            Sync();
            EnsureRunIns();
            chats = bickers = waves = 0;
            foreach (var kv in runInCache)
                foreach (var s in kv.Value)
                {
                    if (s.kind == ActivityKind.Chat) chats++;
                    else if (s.kind == ActivityKind.Argue) bickers++;
                    else waves++;
                }
        }

        struct WalkRef
        {
            public Person p;
            public Seg s;
            public Poly poly;
        }

        readonly List<WalkRef> runWalks = new List<WalkRef>();

        /// <summary>#791: is this person in a deer hunt's scene between these hours? The hunt's steps win over their schedule (DeerStepOf), so a
        /// run-in laid on a walk of theirs then never plays and the other stops to chat with nobody.</summary>
        bool DeerHuntDuring(Person p, long day, float t0, float t1)
        {
            foreach (var pl in DeerHuntsOf(day)) if (HuntCovers(pl, p.who, t0, t1)) return true;
            foreach (var pl in whiteHunts) if (pl.day == day && HuntCovers(pl, p.who, t0, t1)) return true;
            return false;
        }

        static bool HuntCovers(DeerHuntPlan pl, PersonRef who, float t0, float t1)
        {
            if (!pl.HasScene) return false;
            int i = pl.hunters.IndexOf(who);
            if (i < 0 || i >= pl.steps.Count) return false;
            var st = pl.steps[i];
            return st.Count > 0 && st[0].start < t1 && st[st.Count - 1].end > t0;
        }

        List<Seg> RunInsOf(Person p)
        {
            EnsureRunIns();
            return runInCache.TryGetValue(p.key, out var l) ? l : null;
        }

        void EnsureRunIns()
        {
            if (runInReady && runInDay == dayInfo.day) return;
            runInReady = true;
            runInDay = dayInfo.day;
            runInCache.Clear();
            runInCount = 0;
            long day = dayInfo.day;
            runWalks.Clear();
            for (int pi = 0; pi < people.Count; pi++)
            {
                var p = people[pi];
                if (p.stage == LifeStage.Baby) continue;
                var segs = DayOf(p);
                for (int i = 0; i < segs.Length - 1; i++)
                {
                    var s = segs[i];
                    if (s.kind != ActivityKind.Walk || !s.Moving || s.src != ActivitySource.Schedule || s.cut || s.resumed) continue;
                    if (s.end - s.start < MinWalkForRunIn || s.carries || s.prop != Prop.None) continue;
                    if (DeerHuntDuring(p, day, s.start, s.end)) continue; // #791: the hunt is their day then, the walk never plays
                    var next = segs[i + 1]; // the very next piece must be a stay of its own (not another move), so a beat only ever delays an arrival
                    if (next.Moving || ActivityInfo.IsMove(next.kind) || next.end - next.start < MinStayAfter || next.place != s.place) continue;
                    if (AtSetTimeStay(next)) continue; // #1036: never late for the talk or the bell (a 5 s chat at the evening's pace is 0.3 h)
                    runWalks.Add(new WalkRef { p = p, s = s, poly = RouteBetween(s.from, s.place) });
                }
            }
            runWalks.Sort((a, b) => a.s.start.CompareTo(b.s.start));
            var count = new Dictionary<int, int>();
            var waved = new HashSet<int>();
            TiePass(count);
            for (int i = 0; i < runWalks.Count; i++)
            {
                var a = runWalks[i];
                for (int j = i + 1; j < runWalks.Count && runWalks[j].s.start < a.s.end - 0.1f; j++)
                {
                    var b = runWalks[j];
                    if (a.p == b.p) continue;
                    count.TryGetValue(a.p.key, out int ca);
                    count.TryGetValue(b.p.key, out int cb);
                    if (ca >= RunInsPerDay || cb >= RunInsPerDay) continue;
                    ActivityKind kind;
                    float chance, secs = ChatSeconds;
                    bool named = a.p.n != null && b.p.n != null; // #1011: crowd households meet at meals and in the evening (B6), not as chance meetings on the way
                    if (named && (a.p.rival == b.p || b.p.rival == a.p || a.p.partner == b.p || b.p.partner == a.p || a.p.friend == b.p || b.p.friend == a.p)) continue; // ties: TiePass
                    else if (named && (a.p.mentor == b.p || b.p.mentor == a.p || a.p.parent == b.p || b.p.parent == a.p)) { kind = ActivityKind.Chat; chance = KinChance; }
                    else
                    {
                        if (waved.Contains(a.p.key) || waved.Contains(b.p.key)) continue;
                        kind = ActivityKind.Wave; chance = StrangerChance; secs = WaveSeconds;
                    }
                    float lo = Math.Max(a.s.start + (a.s.end - a.s.start) * 0.2f, b.s.start + (b.s.end - b.s.start) * 0.2f);
                    float hi = Math.Min(a.s.end - (a.s.end - a.s.start) * 0.15f, b.s.end - (b.s.end - b.s.start) * 0.15f);
                    float len = secs / LifeClock.RealSecondsPerViewHour(Math.Max(5f, Math.Min(23f, lo)));
                    if (hi <= lo) continue;
                    if (R(PairKey(a.p, b.p), day, 91) >= chance) continue;
                    float t = Meet(a, b, lo, hi);
                    if (t < 0f) continue;
                    if (Overlaps(a.p, t, len) || Overlaps(b.p, t, len)) continue;
                    Add(a.p, b.p, kind, t, t + len);
                    Add(b.p, a.p, kind, t, t + len);
                    count[a.p.key] = ca + 1;
                    count[b.p.key] = cb + 1;
                    if (kind == ActivityKind.Wave) { waved.Add(a.p.key); waved.Add(b.p.key); }
                    runInCount++;
                }
            }
        }

        /// <summary>Friends, couples and rivals meet on the way (#197): on a day a pair does, one stops on a walk (to or from
        /// work, to the green) and the other, if a walk or a stay of theirs is within <see cref="InterceptUnits"/>, goes
        /// over to them and back (an intercept: a straight leg to the spot, then the way back into their day). Rivals bicker
        /// about one day in three, never on a day with the evening argument (rule 8).</summary>
        void TiePass(Dictionary<int, int> count)
        {
            long day = dayInfo.day;
            for (int i = 0; i < people.Count; i++)
            {
                var a = people[i];
                // #1011: the crowd's couples share a home; their meetings are the household's (B6). #1036: the evening's innkeeper or
                // captain meets on the day's walks like anyone (the seed-7 town's two rival pairs each had one and never bickered).
                if (a.n == null || !a.Grown) continue;
                for (int k = 0; k < 3; k++)
                {
                    var b = k == 0 ? a.rival : k == 1 ? a.friend : a.partner;
                    if (b == null || b.n == null || !b.Grown || b == a) continue;
                    if (a.key > b.key && (b.rival == a || b.friend == a || b.partner == a)) continue; // once per pair
                    if (R(PairKey(a, b), day, 93 + k) >= (k == 0 ? RivalDayChance : FriendDayChance)) continue;
                    if (k == 0 && R(PairKey(a, b), day, 60) < 0.35f) continue;
                    count.TryGetValue(a.key, out int ca);
                    count.TryGetValue(b.key, out int cb);
                    if (ca >= RunInsPerDay || cb >= RunInsPerDay) continue;
                    var kind = k == 0 ? ActivityKind.Argue : ActivityKind.Chat;
                    float secs = k == 0 ? BickerSeconds : ChatSeconds;
                    if (!Intercept(a, b, kind, secs) && !Intercept(b, a, kind, secs)) continue;
                    count[a.key] = ca + 1;
                    count[b.key] = cb + 1;
                    runInCount++;
                }
            }
        }
        /// <summary>#1036: a stay at a set time a beat must not delay: the evening talk or a service (Listen), the bell.</summary>
        static bool AtSetTimeStay(Seg s) => s.kind == ActivityKind.Listen || AtSetTime(s.kind);
        bool Carrying(Seg s) => ActivityInfo.IsMove(s.kind) && s.prop != Prop.None;

        /// <summary><paramref name="stopper"/> stops on one of their walks; <paramref name="goer"/> comes over from where they are.</summary>
        bool Intercept(Person stopper, Person goer, ActivityKind kind, float secs)
        {
            var gsegs = DayOf(goer);
            foreach (var w in runWalks)
            {
                if (w.p != stopper) continue;
                if (w.poly == null) continue;
                float dur = w.s.end - w.s.start;
                float len = secs / LifeClock.RealSecondsPerViewHour(Math.Max(5f, Math.Min(23f, w.s.start)));
                float hi = w.s.end - dur * 0.15f; // the beat may run past the walk's end: they arrive that much later, to a stay of at least MinStayAfter
                for (float t = w.s.start + dur * 0.2f; t <= hi; t += 0.05f)
                {
                    w.poly.At((t - w.s.start) / dur, out float mx, out float mz);
                    // #823: whether the goer walks over is decided by where their plan has them AT the beat (t). Deciding it
                    // from where they set off (t0) let a goer who had passed close earlier stand 0.7 u away all through the
                    // chat (RunInViewTests.ATownsRunInsPlayClean, day 624). t0 only times the walk.
                    if (!PlanPos(goer, t, out float tx, out float tz)) continue;
                    float dAtBeat = (float)Math.Sqrt((tx - mx) * (tx - mx) + (tz - mz) * (tz - mz));
                    bool walk = dAtBeat > NearUnits;
                    float t0 = t;
                    float d = dAtBeat;
                    for (int it = 0; walk && it < 2; it++) // where they are when they set off, which depends on how far they have to come
                    {
                        t0 = t - d / WalkSpeed;
                        if (!PlanPos(goer, t0, out float gx, out float gz)) { d = float.MaxValue; break; }
                        d = Math.Max(NearUnits, (float)Math.Sqrt((gx - mx) * (gx - mx) + (gz - mz) * (gz - mz)));
                    }
                    if (walk) t0 = t - d / WalkSpeed;
                    if (d > InterceptUnits || dAtBeat > InterceptUnits) continue;
                    var g0 = gsegs[Find(gsegs, t0)];
                    var g1 = gsegs[Find(gsegs, t)];
                    if (g0.src != ActivitySource.Schedule || g1.src != ActivitySource.Schedule || g0.kind == ActivityKind.Sleep || g1.kind == ActivityKind.Sleep || Carrying(g0) || Carrying(g1)) continue;
                    float tEnd = t + len;
                    if (Overlaps(goer, t0, tEnd - t0) || Overlaps(stopper, t, tEnd - t)) continue;
                    // #1011: the goer's day goes on after the beat too: never a short stay swallowed (the stopper's rule, MinStayAfter). A crowd
                    // couple met on the way to the pot supper and the walk back ran through the whole meal.
                    int gi = Find(gsegs, tEnd);
                    var gAfter = gsegs[gi].Moving || ActivityInfo.IsMove(gsegs[gi].kind) ? (gi + 1 < gsegs.Length ? gsegs[gi + 1] : gsegs[gi]) : gsegs[gi];
                    if (gAfter.end - Math.Max(gAfter.start, tEnd) < MinStayAfter) continue;
                    if (AtSetTimeStay(gAfter)) continue; // #1036: the goer is not made late for the talk or the bell either
                    if (DeerHuntDuring(goer, dayInfo.day, t0, tEnd)) continue; // #791: a hunter on the hunt never walks over (the stopper chatted to nobody)
                    PlanPos(goer, t0, out float fx, out float fz);
                    StopShort(fx, fz, ref mx, ref mz);
                    Add(stopper, goer, kind, t, tEnd + 0.02f);
                    Add(goer, stopper, kind, walk ? t0 : t, tEnd, walk, mx, mz);
                    return true;
                }
            }
            return false;
        }

        /// <summary>The goer stops a step short of the stopper, on the side they came from: two dolls on one spot can't face each other.</summary>
        static void StopShort(float fromX, float fromZ, ref float x, ref float z)
        {
            float dx = fromX - x, dz = fromZ - z, d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (d < 1e-4f) { dx = 1f; d = 1f; }
            float step = Math.Min(ApartUnits, d);
            x += dx / d * step;
            z += dz / d * step;
        }

        /// <summary>One beat of today's run-ins (tests, the debug readout). A goer's beat starts at their walk over.</summary>
        public readonly struct RunInBeat
        {
            public readonly PersonRef who, with;
            public readonly ActivityKind kind;
            public readonly float start, end;
            public readonly bool walksOver;
            public RunInBeat(PersonRef who, PersonRef with, ActivityKind kind, float start, float end, bool walksOver)
            { this.who = who; this.with = with; this.kind = kind; this.start = start; this.end = end; this.walksOver = walksOver; }
        }

        /// <summary>Everyone's beats on <paramref name="day"/>.</summary>
        public List<RunInBeat> RunInBeatsOn(long day)
        {
            Sync();
            EnsureDay(day);
            EnsureRunIns();
            var list = new List<RunInBeat>();
            foreach (var kv in runInCache)
                foreach (var s0 in kv.Value)
                    if (byKey.TryGetValue(kv.Key, out var p) && RunInAsPlayed(p, s0, out var s)) list.Add(new RunInBeat(p.who, s.partner, s.kind, s.start, s.end, s.hasPoint));
            list.Sort((a, b) => a.start.CompareTo(b.start));
            return list;
        }

        /// <summary>#791: does <paramref name="who"/> have a run-in beat starting in [<paramref name="h0"/>, <paramref name="h1"/>) on <paramref name="day"/>?
        /// A use that borrows someone's free time (the view's camp and village uses) leaves them be: it would hold them past the walk the
        /// beat stops on, and the other would stop to chat with nobody.</summary>
        public bool RunInBetween(PersonRef who, long day, float h0, float h1)
        {
            Sync();
            EnsureDay(day);
            EnsureRunIns();
            if (!byKey.TryGetValue(who.Key, out var p) || !runInCache.TryGetValue(p.key, out var l)) return false;
            foreach (var s in l) if (s.start >= h0 && s.start < h1) return true;
            return false;
        }

        /// <summary>#791 (tests): one person's day and interruption blocks round [<paramref name="h0"/>, <paramref name="h1"/>]: the stitched
        /// pieces, each block's pieces and legs, and where the plan has them every few minutes, so a run-in that misses says why.</summary>
        public string DebugRunInTrace(PersonRef who, long day, float h0, float h1)
        {
            Sync();
            EnsureDay(day);
            EnsureRunIns();
            if (!byKey.TryGetValue(who.Key, out var p)) return who + ": not planned";
            var sb = new System.Text.StringBuilder();
            sb.Append(who).Append(" day:");
            foreach (var s in DayOf(p))
                if (s.end > h0 - 0.3f && s.start < h1 + 0.3f)
                    sb.Append($" [{s.kind} {s.start:0.000}-{s.end:0.000} {s.from}>{s.place} {s.src}{(s.cut ? " cut" : "")}{(s.resumed ? " resumed" : "")}]");
            foreach (var b in BlocksOf(p))
            {
                if (b.be < h0 - 0.3f || b.bs > h1 + 0.3f) continue;
                sb.Append($" | block {b.bs:0.000}-{b.ie:0.000}-{b.be:0.000} stop ({b.sx:0.00},{b.sz:0.00}) at {b.stopAt}:");
                foreach (var pc in b.pieces) sb.Append($" piece {(pc.reaction ? "reaction" : pc.runIn ? "runin" : "live")} {pc.seg.kind} {pc.t0:0.000}-{pc.t1:0.000}{(pc.hasPoint ? $" to ({pc.mx:0.00},{pc.mz:0.00})" : "")}");
                foreach (var l in b.legs) sb.Append($" leg {l.t0:0.000}-{l.t1:0.000} {(l.poly == null ? $"stand ({l.x:0.00},{l.z:0.00})" : $"walk {l.f0:0.00}-{l.f1:0.00}")}{(l.tail ? " tail" : "")}");
            }
            sb.Append(" | at:");
            for (float t = h0; t <= h1 + 1e-4f; t += Math.Max(0.01f, (h1 - h0) / 8f))
            {
                PositionAt(who, new ViewTime(day, t), out float x, out float z);
                PlanPos(p, t, out float px, out float pz);
                sb.Append($" {t:0.000} ({x:0.00},{z:0.00}) plan ({px:0.00},{pz:0.00})");
            }
            return sb.ToString();
        }

        /// <summary>Debug: a rival bicker (<see cref="ActivityKind.Argue"/>) or a friend chat now: the first awake pair with that tie
        /// (any two grown people if nobody has it): one stops where they are, the other walks over. It lasts the usual beat and goes
        /// with the day. Returns who.</summary>
        public string ForceRunIn(ActivityKind kind, ViewTime now)
        {
            Sync();
            EnsureDay(now.day);
            EnsureRunIns();
            bool Awake(Person p) => p != null && p.Grown && byKey.ContainsKey(p.who.Key) && PlanPerson(p, now).kind is not (ActivityKind.Sleep or ActivityKind.None) && PositionAt(p.who, now, out _, out _)
                && LiveFrom(p, now.hour, now.hour + 0.5f) == float.MaxValue; // #791: never with someone a live scene has (the beat would never start)
            Person a = null, b = null;
            foreach (var p in people)
            {
                var other = kind == ActivityKind.Argue ? p.rival : p.friend ?? p.partner;
                if (Awake(p) && other != p && Awake(other)) { a = p; b = other; break; }
            }
            bool tied = a != null;
            if (a == null)
                foreach (var p in people)
                {
                    if (!Awake(p)) continue;
                    if (a == null) a = p;
                    else { b = p; break; }
                }
            if (a == null || b == null) return "nobody free for a run-in";
            PositionAt(a.who, now, out float mx, out float mz);
            PositionAt(b.who, now, out float gx, out float gz);
            StopShort(gx, gz, ref mx, ref mz);
            float d = (float)Math.Sqrt((gx - mx) * (gx - mx) + (gz - mz) * (gz - mz));
            float t = now.hour, walk = d > 1e-3f ? LiveWalkHours(now.day, t, d) : 0f;
            float end = t + walk + (kind == ActivityKind.Argue ? BickerSeconds : ChatSeconds) / LifeClock.RealSecondsPerViewHour(Math.Max(5f, Math.Min(23f, t)));
            runInCache.Remove(a.key);
            runInCache.Remove(b.key);
            Add(a, b, kind, t, end + 0.02f);
            Add(b, a, kind, t, end, true, mx, mz);
            blockCache.Clear();
            return $"{(kind == ActivityKind.Argue ? "bicker" : "chat")}: {a.who} stops, {b.who} walks over{(tied ? "" : " (no such tie: any two)")}";
        }

        /// <summary>When in [lo, hi] the two walkers pass within <see cref="NearUnits"/> of each other along their routes (the
        /// middle of the overlap if they share a corridor, when there are no positions), else -1.</summary>
        float Meet(in WalkRef a, in WalkRef b, float lo, float hi)
        {
            if (a.poly == null || b.poly == null)
            {
                bool corridor = (a.s.from == b.s.from && a.s.place == b.s.place) || (a.s.from == b.s.place && a.s.place == b.s.from);
                return corridor ? (lo + hi) * 0.5f : -1f;
            }
            for (float t = lo; t <= hi; t += 0.02f)
            {
                a.poly.At((t - a.s.start) / (a.s.end - a.s.start), out float ax, out float az);
                b.poly.At((t - b.s.start) / (b.s.end - b.s.start), out float bx, out float bz);
                float dx = ax - bx, dz = az - bz, d2 = dx * dx + dz * dz;
                if (d2 < NearUnits * NearUnits && d2 >= NotOnOneSpot * NotOnOneSpot) return t; // two out of one door are walking together, not meeting
            }
            return -1f;
        }

        /// <summary>#791: a run-in as it plays with today's live scenes. A scene that casts either of the two ends it for both where it starts
        /// (the other walks on into their day, the one cast goes to the scene); one already holding either when it would start means it never
        /// starts. Only the beat's end moves, never its start or its spot, so a beat already playing stops where it stands, no slide.</summary>
        bool RunInAsPlayed(Person p, in Seg s0, out Seg s)
        {
            s = s0;
            if (live.Count == 0) return true;
            float cut = LiveFrom(p, s.start, s.end);
            if (byKey.TryGetValue(s.partner.Key, out var q)) cut = Math.Min(cut, LiveFrom(q, s.start, s.end));
            if (cut <= s.start + 1e-4f) return false;
            if (cut < s.end) s.end = cut;
            return true;
        }

        readonly List<Seg> castScratch = new List<Seg>(8);

        /// <summary>#791: the first hour in [<paramref name="t0"/>, <paramref name="t1"/>) a live scene has <paramref name="p"/> (MaxValue: none).</summary>
        float LiveFrom(Person p, float t0, float t1)
        {
            float first = float.MaxValue;
            for (int i = 0; i < live.Count; i++)
            {
                var sc = live[i];
                if (sc.day != dayInfo.day) continue;
                castScratch.Clear();
                SceneLayer(sc, p, dayInfo, castScratch, true);
                foreach (var c in castScratch)
                    if (c.end > t0 && c.start < t1) first = Math.Min(first, Math.Max(t0, c.start));
            }
            return first;
        }

        bool Overlaps(Person p, float t, float len)
        {
            if (!runInCache.TryGetValue(p.key, out var l)) return false;
            foreach (var s in l) if (t < s.end + 0.1f && t + len > s.start - 0.1f) return true;
            return false;
        }

        void Add(Person p, Person with, ActivityKind kind, float t, float end, bool point = false, float mx = 0f, float mz = 0f)
        {
            if (!runInCache.TryGetValue(p.key, out var l)) runInCache[p.key] = l = new List<Seg>(2);
            l.Add(new Seg { kind = kind, start = t, end = end, hasPoint = point, mx = mx, mz = mz, place = Place.None, from = Place.None, partner = with.who, src = ActivitySource.Schedule, trip = TripType.None, chronicleId = -1 });
        }
    }
}
