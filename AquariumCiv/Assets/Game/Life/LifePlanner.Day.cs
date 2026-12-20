using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;

namespace AquariumCiv.Life
{
    /// <summary>One person's day as layered segments (life-in-the-box §3, §4, rules 3–9, 14, 15).</summary>
    public sealed partial class LifePlanner
    {
        struct Seg
        {
            public float start, end;
            public ActivityKind kind;
            public Place place, from;
            public Prop prop;
            /// <summary>P8 (#267): what a bucket holds (Clean or Muddy); None when the prop is no bucket.</summary>
            public WaterKind water;
            public PersonRef partner;
            public ActivitySource src;
            public TripType trip;
            public int chronicleId;
            public bool copies;
            /// <summary>#64: a move whose end a later layer cut off (the walk is redirected to the interruption's place) /
            /// whose start it cut off (the rest of the walk re-routes from wherever the interruption left them).</summary>
            public bool cut, resumed;
            /// <summary>#109: a stay doing a move's loop where it is (filling the buckets at the well), not a move from wherever
            /// they are to <see cref="place"/> (a layer's carry to the green).</summary>
            public bool still;
            /// <summary>#92: facing the front glass; walking there carrying <see cref="prop"/> (a staged beat). (#718: the knocks' count went with the tap-back.)</summary>
            public bool faces, carries;
            public bool hasPoint; public float mx, mz; // #197: an intercept
            /// <summary>#1010: the step of the task (the next row) and, on its last step, why the task ends.</summary>
            public int taskStep; public TaskEnd taskEnd;
            public bool Moving => ActivityInfo.IsMove(kind) && from != place && !from.IsNone;
        }

        /// <summary>What the planner knows about the view day it is planning.</summary>
        sealed class DayInfo
        {
            public long day = long.MinValue;
            public Season season;
            public Weather weather;
            public bool rest, ducks, feast, announce;
            /// <summary>#589: how supper goes this view day (<see cref="SupperPick"/>).</summary>
            public int supper;
            public int rainNudgeId = -1;
            public float pace = 1f;
            /// <summary>#1009: the day's shared calls (people-and-narrator §B3), read once with the rest of the day's reasons.</summary>
            public DayCalls calls;
            /// <summary>#1009: the day's reasons (§B2): the stock, the homes, who misses someone, yesterday's quarrels. Read once here;
            /// the planner, the lines and the narrator read it from here, never an <c>if</c> inside one use.</summary>
            public DayReasons reasons;
            public readonly List<Scene> scenes = new List<Scene>();
            public Person teller;
            /// <summary>#717: tonight's teller is the Keeper's pick (<see cref="SimCore.StoryTellerOn"/>), and how they tell it.</summary>
            public bool tellerPicked;
            public int tellerManner;
            /// <summary>#92: who visits the glass today (<see cref="PlanGlassVisits"/>).</summary>
            public readonly Dictionary<int, List<Seg>> glass = new Dictionary<int, List<Seg>>();
            /// <summary>#200: the few who may sit out at their door today, and the day that list is for.</summary>
            public readonly HashSet<int> doorSitters = new HashSet<int>();
            public long doorSittersDay = long.MinValue;
            /// <summary>P8 #288: who walks over to look at the first bush today (<see cref="IsFirstBushLooker"/>).</summary>
            public long lookerDay = long.MinValue;
            public int lookerKey = int.MinValue;
        }

        /// <summary>#200: the most people who sit out at their doors in a day. A whole Village sat in front of its houses each morning, facing them.</summary>
        public const int DoorSitters = 3;

        /// <summary>Today's door sitters: the elders first, then by the day's hash, so the same few sit all day and it's someone else's turn tomorrow.
        /// #1013 (B7): after a frail elder's family, a crowded home's people first (the fullest home first): the house is too full to sit in.</summary>
        bool MaySitAtDoor(Person p, DayInfo d)
        {
            if (d.doorSittersDay != d.day)
            {
                d.doorSittersDay = d.day;
                d.doorSitters.Clear();
                var order = new List<Person>(people);
                var under = new Dictionary<Place, int>();
                foreach (var q in people) if (!q.home.IsNone) { under.TryGetValue(q.home, out int c); under[q.home] = c + 1; }
                int Crowd(Person q) { int c = 0; return !q.home.IsNone && under.TryGetValue(q.home, out c) && c > CrowdedHome ? c : 0; }
                order.Sort((a, b) =>
                {
                    int frail = (b.frail > 0f).CompareTo(a.frail > 0f); // #788: a frail elder's stool spells are their family's visits
                    if (frail != 0) return frail;
                    int full = Crowd(b).CompareTo(Crowd(a));
                    if (full != 0) return full;
                    int old = (b.stage == LifeStage.Elder).CompareTo(a.stage == LifeStage.Elder);
                    return old != 0 ? old : H(a.key, d.day, 777).CompareTo(H(b.key, d.day, 777));
                });
                for (int i = 0; i < order.Count && d.doorSitters.Count < DoorSitters; i++)
                    if (order[i].Grown) d.doorSitters.Add(order[i].key);
            }
            return d.doorSitters.Contains(p.key);
        }

        /// <summary>#200: everyone else who would sit at their door today stays in.</summary>
        void KeepDoorsQuiet(Person p, Seg[] day)
        {
            if (MaySitAtDoor(p, dayInfo)) return;
            for (int i = 0; i < day.Length; i++)
                if (day[i].kind == ActivityKind.SitOut && day[i].place == p.home && !day[i].Moving) { day[i].kind = ActivityKind.Indoors; day[i].prop = Prop.None; }
        }

        // ---------------------------------------------------------------- sleepers stay asleep through a replan (#607)

        /// <summary>The sim moved (a month ticked mid-night, an entry, a newcomer, a supper picked) and every day is planned again from
        /// the new snapshot. #607 kept the ones already in bed in bed; #696/#697: the same goes for everyone. Whoever is asleep or
        /// partway through a walk finishes that stay or walk, and whoever is standing somewhere does not jump: if the new plan wants
        /// them elsewhere they set off from where they are (a short walk), so no one turns round or appears at the new place in one
        /// frame. The new plan may change anything but the segment that is under way.</summary>
        struct Pin
        {
            public bool hasSeg;
            public Seg seg;     // the stay in bed / the walk under way, kept whole; for someone standing, the stop they are at, cut off now
            public Seg[] past;  // what the old plan had them doing before that: a replan changes the future, never the past
            public Place at;    // where they are when the pin ends (or now, for someone standing)
            public float from;  // the hour from which the new plan takes over
        }

        readonly Dictionary<int, Pin> sleeperPins = new Dictionary<int, Pin>();
        long pinDay = long.MinValue;
        ViewTime lastAsked;
        /// <summary>Debug / tests (#697/#696): how many people the last replan pinned (asleep, mid-walk, standing).</summary>
        public int PinnedSleepers, PinnedWalkers, PinnedStanding;
        /// <summary>#697: off = only the sleepers are kept through a replan (#607's behaviour); tests and the debug panel use it to compare.</summary>
        public bool KeepEveryone = true;

        void PinSleepers()
        {
            if (dayInfo.day == long.MinValue || lastAsked.day != dayInfo.day) return;
            if (pinDay != dayInfo.day) { sleeperPins.Clear(); pinDay = dayInfo.day; }
            float h = lastAsked.hour;
            PinnedSleepers = PinnedWalkers = PinnedStanding = 0;
            foreach (var kv in dayCache)
            {
                var segs = kv.Value;
                int at = Find(segs, h);
                var s = segs[at];
                if (h < s.start || h >= s.end) { sleeperPins.Remove(kv.Key); continue; }
                bool sleeping = s.kind == ActivityKind.Sleep && !s.Moving;
                if (!KeepEveryone && !sleeping) { sleeperPins.Remove(kv.Key); continue; }
                var past = new Seg[at];
                Array.Copy(segs, past, at);
                if (sleeping || s.Moving) { sleeperPins[kv.Key] = new Pin { hasSeg = true, seg = s, past = past, at = s.place, from = s.end }; if (sleeping) PinnedSleepers++; else PinnedWalkers++; }
                else { sleeperPins[kv.Key] = new Pin { hasSeg = false, seg = s, past = past, at = s.place, from = h }; PinnedStanding++; }
            }
        }

        /// <summary>The new plan from now on, after what the old plan had them doing up to now (the stay in bed or the walk under way
        /// whole), and a short walk from where the person is to wherever the new plan has them next.</summary>
        Seg[] KeepSleepersIn(Person p, Seg[] segs)
        {
            if (pinDay != dayInfo.day || !sleeperPins.TryGetValue(p.key, out var pin)) return segs;
            if (lastAsked.day == dayInfo.day && lastAsked.hour > pin.from + (pin.hasSeg ? 0.001f : 0.3f)) return segs; // an old pin: that moment has passed
            if (!IsValidPlace(pin.at) || (pin.hasSeg && !IsValidPlace(pin.seg.from))) return segs;
            if (pin.hasSeg && pin.seg.kind == ActivityKind.Sleep && !IsValidPlace(p.home)) return segs;
            float t1 = pin.from;
            var list = new List<Seg>(segs.Length + pin.past.Length + 3);
            list.AddRange(pin.past);
            var cur = pin.seg;
            if (!pin.hasSeg) cur.end = t1;
            if (cur.end > cur.start + 1e-4f) list.Add(cur);
            int firstNew = list.Count;
            foreach (var s0 in segs)
            {
                if (s0.end <= t1 + 1e-4f) continue;
                var s = s0;
                if (s.start < t1) s.start = t1;
                list.Add(s);
            }
            if (firstNew >= list.Count) return list.ToArray();
            // Where the new plan has them from t1 on: if that is not where they stand, they walk there (not jump, not turn round).
            var n = list[firstNew];
            if (IsValidPlace(n.place) && !(n.place == pin.at && (!n.Moving || n.from == pin.at)))
            {
                if (ActivityInfo.IsMove(n.kind) && n.from != n.place)
                {
                    n.from = pin.at; // a walk already: it starts from where they are
                    list[firstNew] = n;
                }
                else
                {
                    float w = Math.Min(WalkHours(pin.at, n.place), Math.Max(0.05f, n.end - t1));
                    float wEnd = Math.Min(n.end, t1 + w);
                    if (wEnd > t1 + 1e-3f)
                    {
                        var walk = new Seg { start = t1, end = wEnd, kind = ActivityKind.Walk, place = n.place, from = pin.at, src = ActivitySource.Schedule, trip = TripType.Errand, chronicleId = -1, partner = PersonRef.None };
                        n.start = wEnd;
                        if (n.end > n.start + 1e-4f) { list[firstNew] = n; list.Insert(firstNew, walk); } else list[firstNew] = walk;
                    }
                }
            }
            return list.ToArray();
        }

        readonly DayInfo dayInfo = new DayInfo();
        readonly Dictionary<int, Seg[]> dayCache = new Dictionary<int, Seg[]>();
        Person dayFireKeeper;
        int buildDepth;

        void ClearDays() { PinSleepers(); /* #697/#696: whoever is asleep or on a walk keeps it through any replan: a sim change, a forced season, a water run, Invalidate */ prayerDay = long.MinValue; /* #566 */ runInReady = false; runInCache.Clear(); dayCache.Clear(); withCache.Clear(); /* #1011 */ missCache.Clear(); /* #1012 */ blockCache.Clear(); carryPlans.Clear(); fishDutiesDay = long.MinValue; dayInfo.day = long.MinValue; idleDay = long.MinValue; /* #656 */ laundryDay = long.MinValue; /* #705 */ }

        void EnsureDay(long day)
        {
            if (dayInfo.day == day) return;
            if (pinDay != day) sleeperPins.Clear(); // #607: a pin lasts for the view day it was taken on
            dayCache.Clear();
            withCache.Clear(); // #1011
            missCache.Clear(); // #1012
            blockCache.Clear();
            carryPlans.Clear();
            var d = dayInfo;
            var s = sim.State;
            d.day = day;
            d.season = SeasonOn(day);
            d.scenes.Clear();
            d.rainNudgeId = -1;
            d.ducks = false;
            // Weather: the month's story flags and the Keeper's rain (rule 14).
            var w = Weather.Clear;
            for (int i = s.chronicle.Count - 1; i >= 0 && s.chronicle[i].month >= day; i--)
            {
                var e = s.chronicle[i];
                if (e.month != day) continue;
                switch (e.kind)
                {
                    case "storm": w = Weather.Storm; break;
                    case "snow": if (w != Weather.Storm) w = Weather.Snow; break;
                    case "rainbow": if (w == Weather.Clear || w == Weather.Fog) w = Weather.Rainbow; break;
                    case "fog": if (w == Weather.Clear) w = Weather.Fog; break;
                    case "ducks": d.ducks = !PondIce.DucksAway(sim, day); break; // #618: not while they are away for the winter
                }
                AddChronicleScene(d, e);
            }
            // After the first snow, winters snow now and then [est].
            if (w == Weather.Clear && d.season == Season.Winter && s.storyFlags.Contains("snow") && R(0, day, 901) < 0.35f) w = Weather.Snow;
            foreach (var n in s.nudges)
                if (n.month == day && n.kind == SimCore.NudgeKind.Rain) d.rainNudgeId = n.id;
            if (w == Weather.Clear && d.rainNudgeId >= 0) w = Weather.KeeperRain;
            d.weather = forcedWeather ?? w;
            if (forcedWeather.HasValue && forcedWeather.Value == Weather.KeeperRain && d.rainNudgeId < 0 && nudgeIds.Count > 0)
                foreach (var id in nudgeIds) { d.rainNudgeId = id; break; }
            d.scenes.Reverse(); // chronicle order
            // The era festival's year (era-moment.md §6, #91): every evening is a festival evening (tables, the ring
            // dance) unless the day already has its own festival.
            if (sim.FestivalOn && !d.scenes.Exists(x => x.kind == SceneKind.Festival))
                d.scenes.Add(new Scene { kind = SceneKind.Festival, day = day, start = FestivalEveningFrom, end = FestivalEveningTo, place = gather,
                    a = -1, b = -1, chronicleId = -1, aPartner = -1, aFriend = -1, aParent = -1 });
            bool festival = false;
            foreach (var sc in d.scenes) festival |= sc.kind == SceneKind.Festival;
            d.rest = LifeClock.IsRestDay(day) && !festival;
            d.feast = !festival && box.feastChance > 0f && R(1, day, 911) < box.feastChance;
            d.supper = sim.SupperOn(day);
            d.announce = box.announceChance > 0f && R(1, day, 912) < box.announceChance;
            d.pace = (1f - sim.OutputPenalty) * (d.weather == Weather.Fog ? 0.8f : 1f);
            d.calls = CallsOf(d);
            d.reasons = ReasonsOf(d);

            // The storyteller: in winter the eldest tells the founding story (eldestStoryAge); otherwise an elder by turns.
            d.teller = null;
            Person eldest = null;
            int elders = 0;
            foreach (var p in people)
            {
                if (p.stage != LifeStage.Elder) continue;
                elders++;
                if (p.n != null && (eldest == null || p.age > eldest.age)) eldest = p;
            }
            if (d.season == Season.Winter && eldest != null && eldest.age >= sim.Config.eldestStoryAge) d.teller = eldest;
            else if (elders > 0)
            {
                int k = (int)(H(2, day, 913) % (uint)elders);
                foreach (var p in people)
                    if (p.stage == LifeStage.Elder && k-- == 0) { d.teller = p; break; }
            }
            // #717: the Keeper's pick (or the one "Let them decide" picked) tells the story at the fire this evening; the rule above
            // picks the teller on every other day.
            d.tellerPicked = false; d.tellerManner = 0;
            if (sim.StoryTellerOn(day, out int pickedId, out int manner) && byKey.TryGetValue(pickedId, out var picked) && picked.Grown)
            {
                d.teller = picked; d.tellerPicked = true; d.tellerManner = manner;
            }
            // The camp's night owl: someone keeps the fire.
            dayFireKeeper = null;
            if (era == Era.Camp)
            {
                int adults = 0;
                foreach (var p in people) if (p.Adult) adults++;
                if (adults > 0)
                {
                    int k = (int)(H(3, day, 914) % (uint)adults);
                    foreach (var p in people)
                        if (p.Adult && k-- == 0) { dayFireKeeper = p; break; }
                    if (d.tellerPicked && dayFireKeeper == d.teller) // #717: tonight's teller tells; the next grown-up keeps the fire
                        foreach (var p in people) if (p.Adult && p != d.teller) { dayFireKeeper = p; break; }
                }
            }
            PlanGlassVisits(d); // #92
        }

        Seg[] DayOf(Person p)
        {
            if (dayCache.TryGetValue(p.key, out var segs)) return segs;
            if (buildDepth > 3) return new[] { new Seg { start = 0f, end = 24f, kind = ActivityKind.SitOut, place = p.home, from = p.home, chronicleId = -1 } };
            buildDepth++;
            float paceWas = walkPace;
            var bWas = b; float btWas = bt; var curWas = bcur; // #1013: a day built inside another's (SitsStill, CopyMaster...) leaves that build's cursor alone
            walkPace = PaceFor(p); // #788: a frail elder's walks in their day take longer
            try { segs = BuildDay(p, dayInfo); }
            finally { buildDepth--; walkPace = paceWas; b = bWas; bt = btWas; bcur = curWas; }
            KeepDoorsQuiet(p, segs);
            segs = KeepSleepersIn(p, segs);
            dayCache[p.key] = segs;
            return segs;
        }

        // ======================================================================== the builder

        List<Seg> b = new List<Seg>(48);
        float bt;
        Place bcur;

        /// <summary>The shortest stay worth walking to, in view hours (#109).</summary>
        const float MinStay = 0.05f;

        /// <summary>The share of its route's time a re-routed walk or a carry must get, else it is dropped (#109): at dawn's
        /// fast clock a walk given its full time already shows at 1.6x the pace.</summary>
        const float WalkSlack = 0.85f;

        /// <summary>How much of the stay after it a walk short of time may eat into, arriving late (#109; it was half, and a
        /// long walk to a quarrel on the green still rushed at 2x).</summary>
        const float LateShare = 0.75f;

        void Begin(Place at) { b = new List<Seg>(48); bt = 0f; bcur = at; }

        void Push(ActivityKind k, float start, float end, Place place, Place from, Prop prop, PersonRef partner, TripType trip, ActivitySource src = ActivitySource.Schedule, int chronicle = -1, bool copies = false, bool still = false)
        {
            if (end <= start + 1e-4f) return;
            b.Add(new Seg { start = start, end = end, kind = k, place = place, from = from, prop = prop, water = prop == Prop.Buckets || prop == Prop.EmptyBucket ? WaterNow : WaterKind.None, partner = partner, trip = trip, src = src, chronicleId = chronicle, copies = copies, still = still });
        }

        /// <summary>Stay at a place doing <paramref name="k"/> until <paramref name="until"/>; walks there first if needed
        /// (every walk has a destination, rule 3).</summary>
        void At(ActivityKind k, float until, Place place, Prop prop = Prop.None, PersonRef partner = default, TripType trip = TripType.Errand)
        {
            if (until <= bt + 1e-4f) return;
            if (place != bcur)
            {
                // The walk takes its route's time. A stay too short to walk there and still be there a moment is skipped:
                // they carry on from where they are (a walk squeezed into half the stay rushed at 3-5x, #109).
                float w = WalkHours(bcur, place);
                if (w > until - bt - MinStay) return;
                Push(ActivityKind.Walk, bt, bt + w, place, bcur, Prop.None, PersonRef.None, trip);
                bt += w;
            }
            Push(k, bt, until, place, place, prop, partner.IsNone ? PersonRef.None : partner, TripType.None, still: true);
            bt = until;
            bcur = place;
        }

        /// <summary>A move with or without a load.</summary>
        void Move(ActivityKind k, Place to, float until, Prop prop, TripType trip)
        {
            if (until <= bt + 1e-4f) return;
            Push(k, bt, until, to, bcur, prop, PersonRef.None, trip);
            bt = until;
            bcur = to;
        }

        static PersonRef Ref(Person p) => p == null ? PersonRef.None : p.who;

        // ======================================================================== the day

        Seg[] BuildDay(Person p, DayInfo d)
        {
            Begin(p.home);
            switch (p.stage)
            {
                case LifeStage.Baby: BabyDay(p, d); break;
                case LifeStage.Kid: KidDay(p, d); break;
                case LifeStage.Elder: ElderDay(p, d); break;
                default: AdultDay(p, d); break;
            }
            if (bt < 24f) At(ActivityKind.Sleep, 24f, p.home);
            var list = b;
            Unlock(p, d, list); // #993: everyone's marks a little apart, before the layers go on top

            // Layers, lowest first: relationships and owls colour the schedule; role beats beat it; weather; scenes beat all.
            if (p.Grown) Relationships(p, d, list);
            if (p.frail > 0f) FrailSeat(p, d, list); // #788: the elder's two spells at their door in their last days...
            if (p.stage != LifeStage.Baby) FrailVisits(p, d, list); // ...and the family who sit beside them
            if (p.Adult) NightOwls(p, d, list);
            GlassLayer(p, d, list); // #92: the people at the glass, by belief stage
            if (p.n != null && p.role != null && p.Grown) RoleBeats(p, d, list);
            if (p.trails != null) Trail(p, list);
            if (eraReady && p == leader) Put(list, Mk(ActivityKind.LookAtGlass, 18.3f, 19.1f, gather, Prop.None, ActivitySource.RoleBeat), d);
            if (eraReady && p == leader && era == Era.Village) Put(list, Mk(ActivityKind.PacePlans, 18.3f, 19.1f, gather, Prop.Plans, ActivitySource.RoleBeat), d);
            WeatherLayer(p, d, list);
            foreach (var sc in d.scenes) SceneLayer(sc, p, d, list, false);
            if (p.n != null) LastEveningIndoors(p, d, list); // #789: after the last evening the elder stays in until the night takes them
            return KeepVisitsToTheSeat(p, Stitch(p, list)); // #788: the family sits at the door only while the elder does
        }

        Seg Mk(ActivityKind k, float start, float end, Place place, Prop prop = Prop.None, ActivitySource src = ActivitySource.Schedule, PersonRef partner = default, Place from = default, int chronicle = -1)
            => new Seg { kind = k, start = start, end = end, place = place, from = from.IsNone ? place : from, prop = prop, src = src, partner = partner.IsNone ? PersonRef.None : partner, chronicleId = chronicle };

        /// <summary>Lay <paramref name="s"/> over the day, trimming what it covers.</summary>
        static void Put(List<Seg> list, Seg s, DayInfo d)
        {
            if (s.end <= s.start) return;
            for (int i = list.Count - 1; i >= 0; i--)
            {
                var o = list[i];
                if (o.end <= s.start || o.start >= s.end) continue;
                list.RemoveAt(i);
                bool walk = ActivityInfo.IsMove(o.kind) && o.from != o.place; // #64: an interrupted walk
                if (o.start < s.start) { var a = o; a.end = s.start; a.cut |= walk; list.Insert(i, a); i++; }
                if (o.end > s.end) { var c = o; c.start = s.end; c.resumed |= walk; list.Insert(i, c); }
            }
            int at = 0;
            while (at < list.Count && list[at].start < s.start) at++;
            list.Insert(at, s);
        }

        /// <summary>Joins the layers up: whoever must be somewhere else walks there first (rule 3); tiny slivers merge.</summary>
        Seg[] Stitch(Person p, List<Seg> list)
        {
            var outList = new List<Seg>(list.Count + 8);
            Place cur = p.home;
            float t = 0f;
            for (int i = 0; i < list.Count; i++)
            {
                var s = list[i];
                if (s.start < t) s.start = t;
                if (s.end <= s.start + 1e-4f && i + 1 < list.Count) continue; // a walk before it ran on through all of it (#109)
                bool isMove = ActivityInfo.IsMove(s.kind) && !s.still;
                // #64: a walk a later layer interrupted never ends at its old destination. Its first part heads for the
                // interruption's place instead; its rest re-routes from wherever the interruption left them.
                if (isMove && s.resumed)
                {
                    InterruptedWalks++;
                    if (s.place == cur) continue; // already there: what came before stretches over it
                    s.from = cur;
                    if (!TakeTheWalksTime(ref s, list, i, outList, cur)) continue;
                }
                // A plain walk from a place a later layer took away (the walk home from the tavern after a courting hour
                // on the green replaced the drink): it sets off from where they are, or, already there, is dropped (#110).
                if (s.kind == ActivityKind.Walk && !s.resumed && !s.cut && !s.from.IsNone && s.from != s.place && s.from != cur)
                {
                    if (s.place == cur) continue;
                    s.from = cur;
                    if (!TakeTheWalksTime(ref s, list, i, outList, cur)) continue;
                }
                if (isMove && s.cut && i + 1 < list.Count)
                {
                    InterruptedWalks++;
                    var n = list[i + 1];
                    bool nMove = ActivityInfo.IsMove(n.kind);
                    Place to = !nMove ? n.place : !n.from.IsNone && n.from != n.place && !n.resumed ? n.from : Place.None;
                    if (to == fire && ActivityInfo.GroupOf(s.kind) == ActivityGroup.Carry) to = stash; // #150: never set down in the fire
                    if (to.IsNone || to == cur) continue; // the next thing starts from here: wait here instead
                    float w = WalkHours(cur, to);
                    if (w <= s.end - s.start) s.start = s.end - w; // set off just in time; what came before stretches
                    else
                    {
                        // Short of time: set off earlier (#109), then arrive late, eating into what comes next; when even that
                        // is over before they could get there (a quarrel on the green at 17:15 for one coming from the mill),
                        // they walk on through it to what follows.
                        s.start = SetOffEarlier(outList, cur, s.start, w - (s.end - s.start), true);
                        float stayEnd = StayEnd(list, i + 1);
                        s.end = Math.Max(s.end, s.start + w > stayEnd - MinStay && i + 2 < list.Count ? s.start + w : Math.Min(s.start + w, n.start + (stayEnd - n.start) * LateShare));
                    }
                    s.place = to;
                    s.from = cur;
                }
                if (s.end - s.start < 0.02f && outList.Count > 0) { var last = outList[outList.Count - 1]; last.end = s.end; outList[outList.Count - 1] = last; t = s.end; continue; }
                bool move = ActivityInfo.IsMove(s.kind) && !s.still;
                if (move && !s.from.IsNone && s.from != cur && s.from != s.place)
                {
                    // A carry starts where its load is: walk there first (a role beat may have moved the person away). The walk
                    // sets off early enough to take its route's time, eating into the stay before it (at most half of it);
                    // only what that can't give comes out of the carry, at most half of it (a walk to the load squeezed into
                    // half the carry rushed at 2-3x, #109).
                    float need = WalkHours(cur, s.from);
                    float start = SetOffEarlier(outList, cur, s.start, need, false);
                    // No time left for the walk there and the carry (the water after the bell rung at dawn): a plain carry is
                    // dropped, they carry on from where they are.
                    if (s.src == ActivitySource.Schedule && i + 1 < list.Count &&
                        s.end - (start + need) < Math.Min(WalkHours(s.from, s.place), s.end - s.start) * WalkSlack) continue;
                    start = SetOffEarlier(outList, cur, s.start, need, true);
                    float arrive = Math.Min(start + need, s.start + (s.end - s.start) * 0.5f);
                    outList.Add(new Seg { start = start, end = arrive, kind = ActivityKind.Walk, place = s.from, from = cur, src = s.src, trip = TripType.Errand, chronicleId = -1, partner = PersonRef.None });
                    s.start = Math.Max(s.start, arrive);
                }
                else if (move) s.from = cur;
                else if (s.place != cur)
                {
                    // The walk there takes its route's time, setting off in the time of any stay skipped before it. A plain
                    // stay a layer left too short to walk to and still be there a moment (the last minutes of chopping in the
                    // woods after a beat at the fields) is skipped: the next thing sets off from here (#109). A beat or a
                    // scene keeps its place: the walk to it takes half of it at most, and PaceNightWalks has it set off earlier.
                    // #1036: a duty at a set time (the bell rung for the lunch call) sets off early enough to be there when it starts:
                    // the walk may take all but a moment of the stay before it (from the far tannery it arrived for the ring's last minutes).
                    bool onTime = s.src != ActivitySource.Schedule && AtSetTime(s.kind);
                    float need = WalkHours(cur, s.place);
                    float start = SetOffEarlier(outList, cur, s.start, need, false, onTime, onTime);
                    if (s.src == ActivitySource.Schedule && need > s.end - start - MinStay && i + 1 < list.Count) continue;
                    start = SetOffEarlier(outList, cur, s.start, need, true, onTime, onTime);
                    float arrive = Math.Min(start + need, s.src == ActivitySource.Schedule ? s.end - MinStay : s.start + (s.end - s.start) * 0.5f);
                    outList.Add(new Seg { start = start, end = arrive, kind = ActivityKind.Walk, place = s.place, from = cur, src = s.src, trip = TripType.Errand, chronicleId = -1, partner = PersonRef.None });
                    s.start = Math.Max(s.start, arrive);
                }
                // #1009 at the real arrival: a layer before it (a scene, a beat) kept them away past the talk's first quarter: they chat at
                // the edge. #1036: whichever walk brought them (a walk a chat on the way cut arrives late too, eating into the talk).
                if (s.kind == ActivityKind.Listen && s.src == ActivitySource.Schedule && s.start > LateToTalk + 1e-3f && s.place == SupperAt(false)) s.kind = ActivityKind.Chat;
                if (s.start > t && outList.Count > 0 && outList[outList.Count - 1].end < s.start) { var last = outList[outList.Count - 1]; last.end = s.start; outList[outList.Count - 1] = last; }
                if (!move) s.from = s.place;
                outList.Add(s);
                cur = s.place;
                t = s.end;
            }
            if (outList.Count == 0 || outList[0].start > 0f)
                outList.Insert(0, new Seg { start = 0f, end = outList.Count > 0 ? outList[0].start : 24f, kind = ActivityKind.Sleep, place = p.home, from = p.home, chronicleId = -1, partner = PersonRef.None });
            var lastSeg = outList[outList.Count - 1];
            if (lastSeg.end < 24f) { lastSeg.end = 24f; outList[outList.Count - 1] = lastSeg; }
            // #64: a walk that runs straight on into a walk to a beat or a scene from its end (the beat starts just as they
            // arrive) is one walk, from the first start to the last end, timed by its own route.
            for (int i = outList.Count - 1; i > 0; i--)
            {
                var a = outList[i - 1];
                var c = outList[i];
                if (a.kind != ActivityKind.Walk || c.kind != ActivityKind.Walk || !a.Moving || !c.Moving || c.from != a.place) continue;
                if (c.src == ActivitySource.Schedule && a.src == ActivitySource.Schedule) continue; // the plain day's own shape
                if (a.from == c.place)
                {
                    // There and straight back: they stay where they were.
                    if (i < 2 || outList[i - 2].Moving || outList[i - 2].place != a.from) continue;
                    var stay = outList[i - 2];
                    stay.end = c.end;
                    outList[i - 2] = stay;
                    outList.RemoveAt(i);
                    outList.RemoveAt(i - 1);
                    i--;
                    continue;
                }
                var m = c;
                m.from = a.from;
                m.start = a.start;
                m.trip = a.trip != TripType.Errand ? a.trip : c.trip;
                m.src = c.src != ActivitySource.Schedule ? c.src : a.src;
                float w = WalkHours(m.from, m.place);
                if (i >= 2 && w < m.end - m.start)
                {
                    m.start = m.end - w; // set off just in time: what came before stretches
                    var before = outList[i - 2];
                    before.end = m.start;
                    outList[i - 2] = before;
                }
                outList[i - 1] = m;
                outList.RemoveAt(i);
            }
            // Merge neighbours that are the same thing (two work blocks of the same loop read as one); #1010: two steps of a task stay two (the next row).
            for (int i = outList.Count - 1; i > 0; i--)
            {
                var a = outList[i - 1];
                var c = outList[i];
                if (a.kind != c.kind || a.place != c.place || a.from != c.from || a.prop != c.prop || a.partner != c.partner || a.src != c.src ||
                    a.chronicleId != c.chronicleId || a.copies != c.copies || a.faces != c.faces || a.taskStep != c.taskStep || ActivityInfo.IsMove(a.kind)) continue;
                a.end = c.end; if (c.taskEnd != TaskEnd.None) a.taskEnd = c.taskEnd;
                outList[i - 1] = a;
                outList.RemoveAt(i);
            }
            PaceNightWalks(outList);
            // #1036: the passes above can still move an arrival (a walk run on, a night walk paced): one who reaches the evening talk
            // past its first quarter chats at the edge (#1009), never listens from the middle
            var talk = SupperAt(false);
            for (int i = 0; i < outList.Count; i++)
                if (outList[i].kind == ActivityKind.Listen && outList[i].src == ActivitySource.Schedule && outList[i].start > LateToTalk + 1e-3f && outList[i].place == talk)
                { var c = outList[i]; c.kind = ActivityKind.Chat; outList[i] = c; }
            return outList.ToArray();
        }

        /// <summary>A walk Stitch re-routed from where the person is (the rest of a walk a storm or a beat interrupted, a walk
        /// whose origin a layer took away) keeps only the leftover of the old walk's time: it sets off earlier, eating into
        /// the plain stay before it (at most half), and arrives late, eating into the stay after it (LateShare). A resumed walk
        /// of 0.02 h across the town rushed at 6x (#109). A plain walk that still can't get most of its time, or whose plain
        /// stay would be over before they got there, is dropped (Stitch then skips that stay as well and they carry on from
        /// where they are): false.</summary>
        bool TakeTheWalksTime(ref Seg s, List<Seg> list, int i, List<Seg> outList, Place cur)
        {
            float w = WalkHours(s.from, s.place);
            if (s.end - s.start >= w) return true;
            float start = SetOffEarlier(outList, cur, s.start, w - (s.end - s.start), false), end = s.end;
            bool plain = s.src == ActivitySource.Schedule && i + 1 < list.Count;
            if (i + 1 < list.Count && !list[i + 1].Moving)
            {
                var n = list[i + 1];
                float stayEnd = StayEnd(list, i + 1);
                if (plain && n.src == ActivitySource.Schedule && n.place == s.place && start + w > stayEnd - MinStay && i + 2 < list.Count) return false;
                end = Math.Max(end, Math.Min(start + w, n.start + (stayEnd - n.start) * LateShare));
            }
            if (plain && end - start < w * WalkSlack) return false;
            s.start = SetOffEarlier(outList, cur, s.start, w - (s.end - s.start), true);
            s.end = end;
            return true;
        }

        /// <summary>How much earlier than <paramref name="start"/> a walk from <paramref name="cur"/> can set off to gain up to
        /// <paramref name="gain"/> view hours: first the gap before it (the time of a stay Stitch skipped), then, with
        /// <paramref name="eat"/>, at most half of the plain stays at <paramref name="cur"/> just before it (beats and scenes
        /// keep their time). With <paramref name="commit"/> what came before ends where the walk sets off (cut short, or
        /// stretched over the rest of the gap).</summary>
        static float SetOffEarlier(List<Seg> outList, Place cur, float start, float gain, bool commit, bool eat = true, bool whole = false)
        {
            if (outList.Count == 0) return start;
            float free = Math.Min(start, outList[outList.Count - 1].end);
            float s0 = Math.Max(start - Math.Max(0f, gain), free);
            int first = outList.Count;
            if (eat && gain > 0f && s0 <= free + 1e-5f)
            {
                while (first > 0 && !outList[first - 1].Moving && outList[first - 1].place == cur && outList[first - 1].src == ActivitySource.Schedule) first--;
                // at most half the stays before it; #1036: all but a moment of them (<paramref name="whole"/>) for a duty at a set time
                float keep = whole ? Math.Min(MinStay, (free - outList[Math.Min(first, outList.Count - 1)].start) * 0.5f) : 0f;
                if (first < outList.Count) s0 = Math.Min(free, Math.Max(start - gain, whole ? outList[first].start + keep : outList[first].start + (free - outList[first].start) * 0.5f));
            }
            if (!commit) return s0;
            while (outList.Count > first + 1 && first < outList.Count && outList[outList.Count - 1].start >= s0) outList.RemoveAt(outList.Count - 1);
            var last = outList[outList.Count - 1];
            last.end = s0;
            outList[outList.Count - 1] = last;
            return s0;
        }

        /// <summary>#1036: a duty that starts at a set time, which the walk there must not make late: the bell (the morning one, the
        /// lunch call's).</summary>
        static bool AtSetTime(ActivityKind k) => k == ActivityKind.RingBell;

        /// <summary>The end of the stay at <paramref name="j"/> with the pieces after it at the same place (a stay a layer
        /// split, the storm's shelter in one piece per hour of the plain day).</summary>
        static float StayEnd(List<Seg> list, int j)
        {
            float e = list[j].end;
            for (int k = j + 1; k < list.Count && !list[k].Moving && list[k].place == list[j].place; k++) e = list[k].end;
            return e;
        }

        /// <summary>
        /// A walk shown in less than 60 % of the real seconds its route needs at <see cref="RealWalkSpeed"/> (one that falls
        /// in the fast night hours: everyone heading home at 20:00) sets off earlier instead, eating into the stays before it
        /// (at most half of them), or, right after another walk, arrives later, eating into the stays after it. Day walks
        /// are untouched: at work-hour and evening rates they already take their time (#30).
        /// </summary>
        void PaceNightWalks(List<Seg> list)
        {
            const float RushPace = 1.9f; // just under the 2x the rush tests allow
            float speed = RealWalkSpeed;
            for (int i = 1; i < list.Count; i++)
            {
                var s = list[i];
                if (!s.Moving || s.from == s.place) continue;
                var route = RouteBetween(s.from, s.place);
                if (route == null || route.len <= 1e-4f) continue;
                float need = Math.Min(route.len / speed, MaxWalk * LifeClock.RealSecondsPerViewHour(LifeClock.WorkStart));
                // #206: the floor is 60 % of the time, but a long walk's time is capped: one trimmed a little under the cap is over twice the pace while it still passes the 60 %.
                float enough = Math.Max(need * 0.6f, Math.Min(need, route.len / speed / RushPace));
                if (LifeClock.RealSecondsBetween(s.start, s.end) >= enough) continue;
                // The stays before it (the evening on the green, in slivers of chat and listening): set off within their
                // later half.
                int first = i;
                while (first > 0 && !list[first - 1].Moving) first--;
                if (first < i)
                {
                    float lo = list[first].start + (s.start - list[first].start) * 0.5f, hi = s.start;
                    if (lo < hi)
                    {
                        for (int k = 0; k < 24; k++) // the latest start that gives the walk its time
                        {
                            float mid = (lo + hi) * 0.5f;
                            if (LifeClock.RealSecondsBetween(mid, s.end) >= need) lo = mid; else hi = mid;
                        }
                        s.start = lo;
                        list[i] = s;
                        for (int m = i - 1; m >= first; m--)
                        {
                            var prev = list[m];
                            if (prev.start >= lo - 1e-4f) { list.RemoveAt(m); i--; continue; }
                            prev.end = lo;
                            list[m] = prev;
                            break;
                        }
                    }
                }
                if (LifeClock.RealSecondsBetween(s.start, s.end) >= enough) continue;
                // Nothing to set off earlier from (it follows another walk, a night round): arrive later instead, within the
                // first half of the stays after it (usually sleep).
                int last = i;
                while (last + 1 < list.Count && !list[last + 1].Moving) last++;
                if (last == i) continue;
                float lo2 = s.end, hi2 = s.end + (list[last].end - s.end) * 0.5f;
                if (LifeClock.RealSecondsBetween(s.start, hi2) < need * 0.6f) continue;
                for (int k = 0; k < 24; k++) // the earliest end that gives the walk its time
                {
                    float mid = (lo2 + hi2) * 0.5f;
                    if (LifeClock.RealSecondsBetween(s.start, mid) >= need) hi2 = mid; else lo2 = mid;
                }
                s.end = hi2;
                list[i] = s;
                for (int m = i + 1; m <= last; m++)
                {
                    var next = list[m];
                    if (next.end <= hi2 + 1e-4f) { list.RemoveAt(m); m--; last--; continue; }
                    next.start = hi2;
                    list[m] = next;
                    break;
                }
            }
        }

        // ---------------------------------------------------------------- babies and kids

        void BabyDay(Person p, DayInfo d)
        {
            var carer = p.parent ?? (p.n == null ? null : p.partner);
            // #1008: a little drift every day, as for everyone (waking and bedtime); what a baby does moves with its household (#1011).
            At(ActivityKind.Sleep, 6.2f + R(p.key, d.day, 1) * 0.6f, p.home);
            At(ActivityKind.Toddle, 18.7f + R(p.key, d.day, 2) * 0.6f, p.home, Prop.None, Ref(carer));
        }

        void KidDay(Person p, DayInfo d)
        {
            int k = p.key;
            long day = d.day;
            At(ActivityKind.Sleep, 6f + R(k, day, 1) * 0.6f, p.home);
            At(ActivityKind.Play, 7f, p.home, Prop.Ball);
            if (p.mentor != null && !d.rest)
            {
                CopyMaster(p, 7f, 12f);
                if (bt < 12f) At(ActivityKind.WatchWork, 12f, bcur, Prop.None, Ref(p.mentor)); // the master walked off: watch from here
            }
            else
            {
                At(PlayKind(p, d, 10), 10f, PlayPlace(p, d, 10, near: true), PlayProp(p, d, 10));
                if (d.teller != null && d.teller != p && d.teller.stage == LifeStage.Elder) At(ActivityKind.ListenStory, 11f, gather, Prop.None, Ref(d.teller));
                var snack = KidBerryPlace(p, d);
                float call = KidLunch(p, d); // #1009: the lunch call, when there is one: a game is dropped quickly
                if (!snack.IsNone) At(ActivityKind.Eat, call, snack, Prop.None); // P8 #288: a few berries straight from the bush
                else At(PlayKind(p, d, 11), call, PlayPlace(p, d, 11, near: false), PlayProp(p, d, 11));
            }
            float lunchEnd = (d.calls.lunchCalled ? d.calls.lunch : 12f) + 0.5f + R(k, day, 83) * 0.7f; // #197: kids do not all sit down at once
            // Midday (village on): carry the meal basket out to a parent in the field.
            var parentField = p.parent != null && p.parent.Adult && era != Era.Camp && !d.rest ? FieldOf(p.parent, d) : Place.None;
            if (!parentField.IsNone)
            {
                // The basket takes as long as the walk out there (from the hill it rushed at 2.6x in 0.3 h, #109).
                Move(ActivityKind.Carry, parentField, Math.Max(12.3f, bt + WalkHours(bcur, parentField)), Prop.Basket, TripType.HomeToWork);
                At(ActivityKind.Eat, lunchEnd, parentField, Prop.Basket, Ref(p.parent));
            }
            else At(ActivityKind.Eat, lunchEnd, MealPlace(p.parent ?? p, d), Prop.None, Ref(p.parent));
            float t = Math.Max(13f, lunchEnd);
            int block = 0;
            while (t < 17f)
            {
                float end = Math.Min(17f, t + 1.25f + R(PlayBlockKey, day, 20 + block) * 0.75f); // #358: one length for every kid that day: the kids at the green play together for a block (a play group)
                if (17f - end < 0.5f) end = 17f;
                At(PlayKind(p, d, 20 + block), end, PlayPlace(p, d, 20 + block, near: block % 2 == 0), PlayProp(p, d, 20 + block));
                t = end; block++;
            }
            float home = 19.3f + R(k, day, 2) * 0.3f - box.homeEarlyHours;
            // #589: supper played out: the kids eat with their family, at home with a basket or at the fire round the pot.
            if (d.supper == SupperPick.Baskets)
            {
                At(ActivityKind.Eat, Math.Max(home, 18.9f), p.home, Prop.Basket, p.parent != null ? Ref(p.parent) : default, TripType.Home);
                At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home);
                return;
            }
            if (d.supper == SupperPick.Pot)
            {
                bool table = HasSupperTable; // #986 (B93.c): at the long table they play on until the call, then eat
                At(ActivityKind.Play, table ? SupperCallHour : 18.2f, gather, Prop.Ball, default, TripType.HomeToGreen);
                At(ActivityKind.Eat, Math.Max(home, table ? SupperEatAtLeast : 18.9f), SupperAt(true), Prop.None, p.parent != null ? Ref(p.parent) : default); // #986: at the long table
                At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home);
                return;
            }
            // #404: some evenings the kids dare each other at the lookout tower (one roll for all of them, so they go together)
            if (TowerOpen && (DebugTowerEvenings || R(PlayBlockKey, day, 404) < TowerDareEvening) && R(k, day, 57) < 0.5f)
            {
                At(ActivityKind.Play, home, Place.Land(PlaceKind.Tower), Prop.None, default, TripType.HomeToGreen);
                At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home);
                return;
            }
            if (R(k, day, 56) < 0.45f) { At(ActivityKind.Play, home, p.home, Prop.Ball, default, TripType.Home); At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home); return; } // #197: some play at their own door
            At(ActivityKind.Play, 18.3f, SmallGroups(d), Prop.Ball, default, TripType.HomeToGreen); // #861: the kids' games take the grass edge some warm evenings
            if (d.tellerPicked && d.teller != p) ListenToTheTeller(d, Math.Max(home, TellEnd(d) + 0.05f)); // #717: the whole telling, the kids at the front
            else if (d.teller != null && d.teller != p) At(ActivityKind.ListenStory, Math.Min(home, 19.1f), gather, Prop.None, Ref(d.teller));
            At(ActivityKind.Play, home, SmallGroups(d));
            At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home);
        }

        /// <summary>#358: the afternoon play blocks' key: the same for every kid, so their blocks start and end together.</summary>
        const int PlayBlockKey = 358358;

        ActivityKind PlayKind(Person p, DayInfo d, int salt)
        {
            if (d.weather == Weather.Snow) return R(p.key, d.day, salt + 300) < 0.6f ? ActivityKind.Snowball : ActivityKind.Play;
            if (d.season == Season.Summer && R(p.key, d.day, salt + 300) < 0.3f) return ActivityKind.Swim;
            return ActivityKind.Play;
        }

        Place PlayPlace(Person p, DayInfo d, int salt, bool near)
        {
            float r = R(p.key, d.day, salt + 400);
            if (d.ducks && r < 0.4f) return Place.Land(PlaceKind.Pond);       // chasing the ducks
            if (d.season == Season.Winter && sim != null && PondIce.OnIce(sim, d.day) && r < 0.45f) return Place.Land(PlaceKind.Pond); // #618: sliding on the ice
            if (d.weather == Weather.KeeperRain && d.rainNudgeId >= 0 && r < 0.5f) return Place.Land(PlaceKind.Nudge, d.rainNudgeId); // puddles
            if (d.season == Season.Summer && r < 0.3f) return Place.Land(PlaceKind.Pond);
            if (era != Era.Camp && r > 0.92f) return Place.Land(PlaceKind.Hill);    // running up the Keeper's hill
            return near ? p.home : gather;
        }

        Prop PlayProp(Person p, DayInfo d, int salt) => (H(p.key, d.day, salt + 500) % 3) switch { 0 => Prop.Ball, 1 => Prop.Stick, _ => Prop.None };

        /// <summary>The apprentice works next to the master, copying each stroke a beat late (§4).</summary>
        void CopyMaster(Person p, float from, float to)
        {
            var master = DayOf(p.mentor);
            foreach (var s in master)
            {
                if (s.end <= from || s.start >= to) continue;
                float a = Math.Max(from, s.start), e = Math.Min(to, s.end);
                if (a < bt) a = bt;
                if (e <= a) continue;
                if (a > bt) At(ActivityKind.WatchWork, a, s.Moving ? s.from : s.place, Prop.None, Ref(p.mentor));
                var prop = s.prop;
                if (s.Moving)
                {
                    // The apprentice walks from where they are and takes the route's time, a beat late; a walk the master
                    // finishes after the copying ends (or one the apprentice couldn't finish by then) isn't copied: they go off
                    // to their own work from here. Clipped walks rushed at 5-9x (#109).
                    float until = Math.Max(e, bt + WalkHours(bcur, s.place));
                    if (s.end > to + 1e-4f || until > to + 1e-4f) break;
                    Move(s.kind, s.place, until, prop, s.trip);
                    continue;
                }
                Push(s.kind, a, e, s.place, s.place, prop, p.mentor.who, TripType.None, ActivitySource.Schedule, -1, true, true);
                bt = e; bcur = s.place;
            }
        }

        // ---------------------------------------------------------------- elders

        void ElderDay(Person p, DayInfo d)
        {
            int k = p.key;
            long day = d.day;
            At(ActivityKind.Sleep, 5.5f + R(k, day, 1) * 0.8f, p.home);
            At(ActivityKind.SitOut, 7f, p.home, Prop.Stool);
            // #788 last days: the further in, the less they wander to the fields, the more they sit at their own door on the stool, the earlier they go home.
            float fr = p.frail;
            bool wander = farms.Count > 0 && R(k, day, 3) < 0.4f * (1f - fr);
            if (wander) At(ActivityKind.WatchWork, 9f, PlaceOf(farms[(int)(H(k, day, 4) % (uint)farms.Count)]), Prop.Stick);
            else { var at = FrailSit(p, d, 0, ElderSitPlace(p, d, 0)); At(ActivityKind.SitOut, 9f, at, FrailProp(p, at, Prop.Stick)); } // tester run 1 #3: ElderSitPlace is the gather outside the camp
            bool minds = R(k, day, 5) < 0.4f;
            var mind = FrailSit(p, d, 1, ElderSitPlace(p, d, 1));
            At(minds ? ActivityKind.MindBabies : ActivityKind.SitOut, 10f, minds ? p.home : mind, minds ? Prop.None : FrailProp(p, mind, Prop.None));
            if (d.teller == p && !d.tellerPicked) At(ActivityKind.StoryTell, 11f, gather);
            else { var at = FrailSit(p, d, 2, ElderSitPlace(p, d, 2)); At(ActivityKind.SitOut, 11f, at, Prop.Stool); }
            if (p.hints.sitWithOldChance > 0f && R(k, day, 6) < p.hints.sitWithOldChance && fr < 0.5f) At(ActivityKind.SitWithOld, 12f, gather);
            else { var at = FrailSit(p, d, 3, ElderSitPlace(p, d, 3)); At(ActivityKind.SitOut, 12f, at, FrailProp(p, at, Prop.None)); }
            At(ActivityKind.Eat, 12.9f, MealPlace(p, d), Prop.None, Ref(p.partner));
            At(minds ? ActivityKind.SitOut : ActivityKind.MindBabies, 15f, p.home, minds ? FrailProp(p, p.home, Prop.None) : Prop.None);
            if (farms.Count > 0 && R(k, day, 7) < 0.5f * (1f - fr)) At(ActivityKind.WatchWork, 17f, PlaceOf(farms[(int)(H(k, day, 8) % (uint)farms.Count)]), Prop.Stick);
            else { var at = FrailSit(p, d, 4, ElderSitPlace(p, d, 4)); At(ActivityKind.SitOut, 17f, at, Prop.Stool); }
            float home = 19.4f + R(k, day, 2) * 0.4f - box.homeEarlyHours - p.hints.homeEarlyHours - 0.6f * fr;
            if (StyleOf(p, d) != EveningStyle.Gather || fr >= 0.5f && !d.tellerPicked && R(k, day, 215) < 0.65f) { // #788: most evenings they stay in, some they still come and sit at the edge
             At(d.supper == SupperPick.Baskets ? ActivityKind.Eat : ActivityKind.SitOut, home, p.home, d.supper == SupperPick.Baskets ? Prop.Basket : Prop.Stool, default, TripType.Home); At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home); return; } // #197, #589
            At(ActivityKind.SitOut, TellFrom, gather, Prop.Stool, default, TripType.HomeToGreen);
            if (d.tellerPicked && d.teller == p) { At(ActivityKind.StoryTell, TellerUntil(d), gather); At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home); return; } // #717
            if (d.tellerPicked) ListenToTheTeller(d, Math.Max(home, TellEnd(d) + 0.05f));
            else if (d.supper == SupperPick.Pot && HasSupperTable) // #986 (B93.c): the old wait on the green for the call, then eat at the table
            {
                At(ActivityKind.SitOut, SupperCallHour, gather, Prop.Stool);
                At(ActivityKind.Eat, Math.Max(SupperEatAtLeast, Math.Min(home, SupperEatUntil)), SupperTablePlace);
            }
            else At(d.supper == SupperPick.Pot ? ActivityKind.Eat : d.teller == p ? ActivityKind.StoryTell : ActivityKind.SitOut, Math.Min(home, 19.1f), d.supper == SupperPick.Pot ? SupperAt(true) : gather); // #986
            At(ActivityKind.SitOut, home, d.tellerPicked ? gather : SmallGroups(d)); // #861: the old on the grass edge some warm evenings
            At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home);
        }

        // ---------------------------------------------------------------- working adults

        void AdultDay(Person p, DayInfo d)
        {
            int k = p.key;
            long day = d.day;
            var work = WorkOf(p, d, morning: true);
            bool rest = d.rest && !work.keepsRestDay;
            var sh = ShiftOf(p, d);
            // #1009: the day starts at the morning call (the bell, or first light): each wakes over the stretch after it, a late starter later.
            At(ActivityKind.Sleep, (rest ? 6f : d.calls.bell) + R(k, day, 1) * (rest ? 0.6f : ComeOutHours) + (rest ? 0f : Math.Max(0f, sh.start - LifeClock.WorkStart - 0.3f)), p.home);
            // #208: three of one home stretched at the door together at 05:54 (the Town's worst knot): the lane's first turn stretches
            // outside, the rest inside.
            At(DawnTurn(p, d, 3).rank == 0 ? ActivityKind.Stretch : ActivityKind.Indoors, bt + 0.2f, p.home);

            if (rest) { if (CampSpread) CampRestDay(p, d); else RestDay(p, d); } // tester run 1 #3: the camp's rest day spread out
            else
            {
                // Dawn: water from the well or the stream, a chore at the door, then off to work.
                bool drewWater = !work.fetchFirst && (R(k, day, 2) < 0.3f || forcedWater.Contains(k));
                if (drewWater) // #360: the cheat sends some on top of the dice; #405: the cook draws on the way to work instead
                {
                    var water = WaterPlace; // P8 (#267): the pond once it has water, else the wet low ground
                    // #152: empty on the way out and while they draw; full only once it's drawn.
                    Move(ActivityKind.Walk, water, bt + WalkHours(p.home, water), Prop.EmptyBucket, TripType.HomeToGreen);
                    At(ActivityKind.FetchWater, bt + 0.35f, water, Prop.EmptyBucket); // #360: 3.5 s at dawn: kneel, dip, hold, lift (was 0.2 h = 2 s)
                    Move(ActivityKind.FetchWater, p.home, bt + WalkHours(water, p.home), Prop.Buckets, TripType.Home);
                    EndTaskHere(TaskEnd.Full); // #1010: the buckets are full
                }
                if (work.sweeps && box.sweeperExtraBlocks > 0)
                {
                    // A tidy holder in office (the grump, #28): the sweepers sweep the green at dawn before their round. After
                    // the water there may be no time left before the round: the walk to the green still takes its route's
                    // time and they sweep a little, so the round starts late (a squeezed walk rushed at 4x, #110).
                    float sweepUntil = Math.Max(sh.start - WalkHours(gather, work.site), bt + WalkHours(bcur, gather) + 0.1f);
                    At(ActivityKind.Sweep, sweepUntil, gather, Prop.Broom, default, TripType.HomeToGreen);
                }
                else
                {
                    // #208: the chore used to run from the stretch to its end, so everyone was out at the door together and
                    // knotted the lane between two homes at ~06:30. Each person now stays in until their own start, spread
                    // over the stretch between waking and the old end, and does a short chore (0.35-0.55 h).
                    // #208 (2026-11-07): still 4 at the camp's tent (3 chopping kindling) and 7 at two facing village homes, as housemates
                    // drew their chore and start on their own dice. Now the home's working adults take turns: each its own slot of the
                    // stretch and its own chore (DawnTurn), the chore shortened when the slots are tight, so a home has about one out at a time.
                    if (TakesDownFish(p, d, work)) work.takeDownFirst = true; // #543: the dry fish come down first thing
                    float walk = work.fetchFirst ? FetchFirstHours(p.home, work) : work.takeDownFirst ? TakeDownFirstHours(p.home, work) : WalkHours(p.home, work.site);
                    float leave = sh.start - walk;
                    // #1010 (B4): dawn is 20 real seconds: the turns of 3-5 s each (water, a chore, in, out) were the morning's five things
                    // in twenty seconds. Now the lane's first turn does the one chore, from the stretch until they leave (5-10 s), and the
                    // others stay in (#208: still about one out at a time); one who drew water has done the dawn's job.
                    float choreUntil = bt;
                    var turn = DawnTurn(p, d, 3);
                    if (!drewWater && turn.rank == 0 && turn.chore != ActivityKind.Indoors && leave - 0.05f - bt >= LifeClock.ViewHoursFor(bt, DawnChoreSecondsMin))
                    {
                        At(turn.chore, Math.Min(leave - 0.05f, bt + LifeClock.ViewHoursFor(bt, DawnChoreSecondsMax)), p.home, ChoreProp(turn.chore));
                        EndTaskHere(TaskEnd.RowDone);
                        choreUntil = bt;
                    }
                    // #208 phase B: in the Editor the lane still knotted (worst 8 -> 10 in the Village), as the short chore was
                    // followed by sitting out at the door until work. After the chore they go back in, and step out only just before leaving.
                    if (leave - 0.12f > choreUntil + 0.05f) At(ActivityKind.Indoors, leave - 0.12f, p.home);
                    At(ActivityKind.SitOut, leave, p.home);
                }
                float workFrom = sh.start;
                var round = MorningRound(p, d, sh.start);
                if (round.end > 0f)
                {
                    // #1010 (B4): the role's round of the town is the morning's first task: from the door straight to it (its own layer
                    // walks them there), then to work, instead of a few seconds of work cut off by it.
                    At(ActivityKind.SitOut, round.end, bcur);
                    workFrom = round.end;
                }
                else
                {
                    if (work.fetchFirst) FetchFirst(work); // #405: the well, then the stash by the fire, then the pot
                    else if (work.takeDownFirst) TakeDownFirst(); // #543
                    // The walk to work takes as long as the route does: a late start (the water came first) arrives late.
                    if (bcur != work.site || !work.fetchFirst) Move(ActivityKind.Walk, work.site, Math.Max(sh.start, bt + WalkHours(bcur, work.site)), Prop.None, TripType.HomeToWork);
                }

                if (p.mentor != null) CopyMaster(p, 7f, 9f); // a young apprentice still learns from the master first
                if (!(round.end <= 0f && MorningShopper(p, d, work) && MorningWithShopping(p, d, work, sh))) // #862 (B84.1): the home's morning shopper
                    WorkBlocks(p, d, work, workFrom, sh.lunch, 10, false);
                bool nap = p.hints.napChance > 0f && R(k, day, 4) < p.hints.napChance; // the lazy, after lunch
                // After lunch they walk to the afternoon's work: a role holder's morning duty (the master builder at the
                // mill) may differ from the job they go back to (sweeping the streets, #109).
                var after = WorkOf(p, d, morning: false);
                Midday(p, d, after, nap, sh);
                if (nap) At(ActivityKind.Nap, Math.Max(14f, bt + 0.5f), gather); // straight from lunch to the green (#64)
                float workEnd = sh.end;
                WorkBlocks(p, d, after, bt, workEnd, 30, true);
                if (workEnd < LifeClock.Evening - 0.01f)
                {
                    // #1013 (B7): a lean winter: the grown-ups go out for what the woods still give before dark, the basket home after
                    if (d.reasons.foodLow && p.Adult)
                    {
                        At(ActivityKind.Gather, LifeClock.Evening - 0.5f, ForestEdge, Prop.Basket);
                        Move(ActivityKind.Carry, p.home, LifeClock.Evening - 0.3f, Prop.Basket, TripType.Home);
                        At(ActivityKind.SitOut, LifeClock.Evening, p.home);
                        Evening(p, d);
                        return;
                    }
                    // A short winter day: home by the hearth until the evening gathering (a chore, then a sit).
                    var chore = Chore(p, d, 7);
                    At(chore, Math.Min(LifeClock.Evening - 0.4f, bt + WalkHours(bcur, p.home) + 0.6f), p.home, ChoreProp(chore), default, TripType.Home);
                    if (b.Count > 0 && b[b.Count - 1].kind == chore && chore != ActivityKind.Indoors) EndTaskHere(TaskEnd.Light); // #1010: the light goes
                    At(ActivityKind.SitOut, LifeClock.Evening, p.home);
                }
            }
            Evening(p, d);
        }

        void RestDay(Person p, DayInfo d)
        {
            int k = p.key;
            long day = d.day;
            if (HomeChoreTurn(p, d, 6.7f, 8.5f, 5) < 8.5f - 0.01f) At(ActivityKind.Indoors, 8.5f, p.home); // #208: housemates take turns
            if (churchB != null) At(ActivityKind.Listen, 10.5f, PlaceOf(churchB), Prop.None, default, TripType.Errand); // the service
            else At(ActivityKind.Chat, 10.5f, gather, Prop.None, Ref(p.friend), TripType.HomeToGreen);
            if (marketB != null) RestDayShopping(p, d); // #862: to the plaza once it stands, and the goods home after
            At(ActivityKind.SitOut, 12f, gather);
            At(ActivityKind.Eat, 12.9f, MealPlace(p, d), Prop.None, Ref(p.partner));
            if (p.hints.napChance > 0f && R(k, day, 7) < p.hints.napChance) At(ActivityKind.Nap, 14.5f, gather);
            At(R(k, day, 8) < 0.5f ? ActivityKind.Chat : ActivityKind.SitOut, 15.5f, gather, Prop.None, Ref(p.friend));
            if (R(k, day, 9) < 0.4f && p.hints.hillChance > 0f) At(ActivityKind.LookAtGlass, 16.5f, Place.Land(PlaceKind.Hill));
            At(ActivityKind.Chat, 17f, gather);
        }

        void Midday(Person p, DayInfo d, Work work, bool napAfter, Shift sh)
        {
            var meal = MealPlace(p, d, work.site);
            var with = p.partner != null && p.partner.Adult ? p.partner : null;
            // The walk back to work takes its route's time: from a far inn they finish eating earlier, and arrive late if
            // they got there late (a 0.2 h walk back across the town rushed at 2x, #109).
            float back = !napAfter && meal != work.site ? WalkHours(meal, work.site) : 0f;
            float arrive = bt + (meal != bcur ? WalkHours(bcur, meal) : 0f);
            // #1009: out at a far work site after the call, the lunch they brought from home
            At(ActivityKind.Eat, Math.Min(sh.back - 0.2f, Math.Max(sh.back - back, arrive + 0.3f)), meal, d.calls.lunchCalled && meal == work.site ? Prop.Basket : Prop.None, Ref(with));
            if (napAfter) return; // off to the green for a nap instead of back to work
            if (meal != work.site) { if (bcur != work.site) Move(ActivityKind.Walk, work.site, Math.Max(sh.back, bt + WalkHours(bcur, work.site)), Prop.None, TripType.HomeToWork); }
            else if (CampSpread && !work.chores && work.loop != ActivityKind.Inspect) At(work.loop, sh.back, meal, work.tool); // tester run 1 #3: the camp's work goes on over the meal (the cook at the pot, the picker at the bush)
            else At(ActivityKind.SitOut, sh.back, meal);
        }

        /// <summary>Where a person eats (§3 midday): the fire in the camp; the field edge or the doorstep in the village; the
        /// market and the inn's benches in the town. A couple eats where the first of them does.</summary>
        Place MealPlace(Person p, DayInfo d, Place workSite = default)
        {
            if (p.partner != null && p.partner.key < p.key && p.partner.Grown) p = p.partner;
            if (era == Era.Camp) return workSite == fire ? fire : CampMealPlace(p, d, workSite); // tester run 1 #3: meals in shifts and places
            if (d.calls.lunchCalled) return CalledLunchPlace(workSite); // #1009
            if (era == Era.Village)
            {
                var f = p.Adult ? FieldOf(p, d) : Place.None;
                return f.IsNone ? VillageLunch(p, d, workSite) : f;
            }
            return TownLunch(p, d, workSite.IsNone ? bcur : workSite, !workSite.IsNone);
        }

        /// <summary>#993: a town lunch is the nearest table from where they are, not the town's other side.</summary>
        public const float FarLunchHours = 0.18f, NextNearestShare = 0.35f, NextNearestSlack = 0.05f;

        /// <summary>#993: in a town everyone crossed to the tavern (half) or the market for lunch, wherever they worked, and back again:
        /// the TownLifeWatch probe saw a third of the town walking at midday. Now they eat near where they are: the nearest of their home,
        /// the tavern and the market from the work site (from where they stand without one); about one day in three the next nearest
        /// when it is hardly further; and out at a far work site (the woods, a far field) at the site itself, the lunch brought along.</summary>
        Place TownLunch(Person p, DayInfo d, Place from, bool atWork)
        {
            Place best = Place.None, second = Place.None;
            float bw = float.MaxValue, sw = float.MaxValue;
            void Try(Place c)
            {
                if (c.IsNone) return;
                float w = from.IsNone ? 0.25f : WalkHours(from, c);
                if (w < bw) { second = best; sw = bw; best = c; bw = w; }
                else if (w < sw) { second = c; sw = w; }
            }
            Try(p.home);
            if (tavernB != null) Try(PlaceOf(tavernB));
            if (marketB != null) Try(PlaceOf(marketB));
            if (best.IsNone) return p.home;
            if (atWork && bw > FarLunchHours) return from;
            if (!second.IsNone && sw <= bw + NextNearestSlack && R(p.key, d.day, 40) < NextNearestShare) return second;
            return best;
        }

        /// <summary>#197: a village lunch away from the field. The doorstep alone put nine of fourteen people at their own doors at
        /// midday, which read as one schedule. Now per person (a couple by the first of them) and day: about three in ten eat at
        /// their own door, two in ten by the well, one in ten on the green, one in ten at a neighbour's (a friend's) door, and the
        /// rest, if single, keep to their chore outside at the work site and eat there. Same activities as before, only the places.</summary>
        Place VillageLunch(Person p, DayInfo d, Place workSite)
        {
            float r = R(p.key, d.day, 41);
            var well = wellB != null ? PlaceOf(wellB) : gather;
            if (r < 0.30f) return p.home;
            if (r < 0.50f) return well;
            if (r < 0.60f) return gather;
            if (r < 0.72f)
            {
                var f = p.friend;
                return f != null && f.Grown && !f.home.IsNone && f.home != p.home ? f.home : well;
            }
            bool single = p.partner == null || !p.partner.Grown;
            return single && p.Adult && !workSite.IsNone ? workSite : well;
        }

        Place FieldOf(Person p, DayInfo d)
        {
            if (p.jobBuilding == null || p.jobBuilding.type != BuildingType.Farm) return Place.None;
            if (p.job != JobType.Farmer && p.job != JobType.Gatherer) return Place.None;
            if (d.season == Season.Winter) return Place.None;
            return PlaceOf(p.jobBuilding);
        }

        ActivityKind Chore(Person p, DayInfo d, int salt) => Fit(WithWood(ChoreIndex(p, d, salt) switch
        {
            0 => ActivityKind.SweepStep,
            1 => ActivityKind.HangWashing,
            2 => ActivityKind.ChopKindling,
            _ => ActivityKind.SitOut,
        }), d);

        /// <summary>#705 (B28.e): no washing on a wet day, in winter, or so late the line would stand past 17:00: the day's chore is the step swept
        /// (in winter, a sit at the door). Same swap as <see cref="WithWood"/>.</summary>
        /// #847 (feedback: washing hung during the opening): none while the first run plays either.
        /// #1052 (feedback: a camp's cord held ten cloths and more): the washing is the dawn chore only. A chore later in the day (a camp's water
        /// run, the evening's) hung a second line beside the first, end to end on the one cord; now it sweeps the step.
        ActivityKind Fit(ActivityKind k, DayInfo d) => k != ActivityKind.HangWashing || bt < SlotSpots.DawnEnds && Laundry.ChoreFits(d.season, d.weather, bt) && !(sim?.State?.firstRun?.active ?? false) ? k : d.season == Season.Winter ? ActivityKind.SitOut : ActivityKind.SweepStep;

        /// <summary>#651 (playtest): no kindling to chop before the land has wood (a grown wild wood, the woodcutter's own rule, #285/#573):
        /// that chore turns into sitting out, so nobody swings an axe at nothing.</summary>
        ActivityKind WithWood(ActivityKind k) => k == ActivityKind.ChopKindling && !WoodsStand ? ActivityKind.SitOut : k;

        /// <summary>The chore index (0-3). #521: a small first camp deals them out by rank, so the grown-ups never do the same chore
        /// at once (three chopping kindling at the one tent); everywhere else it stays the person's own hash.</summary>
        uint ChoreIndex(Person p, DayInfo d, int salt)
        {
            uint mine = H(p.key, d.day, salt + 600);
            if (!CampSpread || !p.Adult) return mine % 4;
            int adults = 0, rank = 0;
            foreach (var q in people)
            {
                if (!q.Adult) continue;
                adults++;
                uint h = H(q.key, d.day, salt + 600);
                if (q != p && (h < mine || (h == mine && q.key < p.key))) rank++;
            }
            return adults > 8 ? mine % 4 : (uint)(rank + H(0, d.day, salt + 601) % 4) % 4;
        }

        static readonly ActivityKind[] DawnChores = { ActivityKind.SweepStep, ActivityKind.HangWashing, ActivityKind.ChopKindling, ActivityKind.SitOut };
        readonly List<Person> dawnHouse = new();
        /// <summary>#208: homes whose doors stand this close (box units) share the dawn turns: twice the 0.25 knot the play test counts.</summary>
        const float DawnLane = 0.6f;

        /// <summary>#208: this person's turn at the home's dawn chore: their place among the home's grown-up adults (shuffled per day),
        /// how many share the home, and their chore. Housemates' chores differ (the home's first chore, then the next ones round).</summary>
        (int rank, int count, ActivityKind chore) DawnTurn(Person p, DayInfo d, int salt)
        {
            // The turns are the lane's, not only the home's: the worst knots straddled two facing homes (doors within the knot's reach).
            dawnHouse.Clear();
            bool placed = positions.TryGetPosition(p.home, out float hx, out float hz);
            foreach (var q in people)
            {
                if (q.stage != LifeStage.Adult) continue;
                if (q.home == p.home) { dawnHouse.Add(q); continue; }
                if (placed && positions.TryGetPosition(q.home, out float qx, out float qz) && (qx - hx) * (qx - hx) + (qz - hz) * (qz - hz) < DawnLane * DawnLane) dawnHouse.Add(q);
            }
            if (dawnHouse.Count <= 1) return (0, 1, Chore(p, d, salt));
            long day = d.day;
            dawnHouse.Sort((a, b) => { uint ha = H(a.key, day, 132 + salt), hb = H(b.key, day, 132 + salt); return ha != hb ? ha.CompareTo(hb) : a.key.CompareTo(b.key); });
            int rank = Math.Max(0, dawnHouse.IndexOf(p));
            int first = (int)(H(dawnHouse[0].key, day, 600 + salt) % (uint)DawnChores.Length);
            var turn = DawnChores[(first + rank) % DawnChores.Length];
            if (rank >= DawnChores.Length && turn == ActivityKind.HangWashing) turn = ActivityKind.SweepStep; // #1052: five or more at one door: one line, not two
            return (rank, dawnHouse.Count, Fit(WithWood(turn), d));
        }

        /// <summary>#208: the home's morning chore by turns, between <paramref name="from"/> and <paramref name="end"/>: in until this person's
        /// slot, their own chore (shortened when the slots are tight), and back in. Returns when their chore ends (they are in after it).</summary>
        float HomeChoreTurn(Person p, DayInfo d, float from, float end, int salt)
        {
            int k = p.key;
            long day = d.day;
            var (rank, count, kind) = DawnTurn(p, d, salt);
            float slot = (end - from) / count;
            float len = Math.Min(0.35f + 0.2f * R(k, day, 130 + salt), Math.Max(0.2f, slot - 0.05f));
            if (kind == ActivityKind.HangWashing) len = Math.Max(len, Math.Min(Laundry.ChoreHours, Math.Max(0.2f, slot - 0.05f))); // #705: three cloths take 7 s, stretched to 0.7 h inside the home's window
            float until = end;
            if (end - Math.Max(from, bt) - len > 0.05f)
            {
                // The window is the home's, shared by all (slots cut from each one's own waking did not line up); nobody starts before they're up.
                float start = Math.Max(bt + 0.05f, from + rank * slot + Math.Max(0f, slot - len) * R(k, day, 131 + salt));
                At(ActivityKind.Indoors, start, p.home);
                until = Math.Min(end, start + len);
            }
            At(kind, until, p.home, ChoreProp(kind));
            if (b.Count > 0 && b[b.Count - 1].kind == kind && kind != ActivityKind.Indoors) EndTaskHere(TaskEnd.RowDone); // #1010: a chore at the door, done
            return until;
        }

        static Prop ChoreProp(ActivityKind k) => k switch
        {
            ActivityKind.SweepStep => Prop.Broom,
            ActivityKind.HangWashing => Prop.Cloth,
            ActivityKind.ChopKindling => Prop.Axe,
            _ => Prop.None,
        };

        /// <summary>#405: the view hours the trip to work takes with the fetch first: to the water, the dip, the carry to where
        /// the load is set down, and the step on to the site.</summary>
        float FetchFirstHours(Place from, Work w) =>
            WalkHours(from, w.fetchFrom) + FetchDipHours + Math.Max(0.35f, WalkHours(w.fetchFrom, w.dest)) + (w.dest != w.site ? WalkHours(w.dest, w.site) : 0f);

        /// <summary>#360: the dip at the water (3.5 s at dawn: kneel, dip, hold, lift).</summary>
        const float FetchDipHours = 0.35f;

        /// <summary>#405: on the way to work: out with the empty bucket, the dip, and the full buckets carried to <see cref="Work.dest"/>.</summary>
        void FetchFirst(Work w)
        {
            var src = w.fetchFrom;
            if (src.IsNone) return;
            if (src != bcur) Move(ActivityKind.Walk, src, bt + WalkHours(bcur, src), w.load == Prop.Buckets ? Prop.EmptyBucket : Prop.None, TripType.HomeToWork);
            At(ActivityKind.FetchWater, bt + FetchDipHours, src, w.load == Prop.Buckets ? Prop.EmptyBucket : Prop.None);
            Move(w.load == Prop.Buckets ? ActivityKind.FetchWater : w.carryKind, w.dest, bt + Math.Max(0.35f, WalkHours(src, w.dest)), w.load, TripType.Carry); // the dawn run's walk back, full
        }

        /// <summary>#361: how long the tip at the stash lasts (real seconds: the 1.4 s beat plus the moment the doll takes to stand still at the pile).</summary>
        public const float TipBlockSeconds = 1.8f;

        /// <summary>#361: the view hours a carry of a basket to the camp's stash pile spends tipping it (0 for any other load or place).</summary>
        static float TipHours(Work work, float end)
        {
            if (work.load == Prop.FishBasket && IsFishHangPlace(work.dest)) return BlockHours(end, HangBlockSeconds); // #543: the catch is hung up on the rack
            if (work.load != Prop.Basket || work.dest.kind != PlaceKind.Stash) return 0f;
            return BlockHours(end, TipBlockSeconds);
        }

        /// <summary>The view hours of the last <paramref name="seconds"/> of real time before <paramref name="end"/>, across a phase's change of speed (a block that ends at midday).</summary>
        static float BlockHours(float end, float seconds)
        {
            float h = LifeClock.ViewHoursFor(end - 1e-3f, seconds);
            for (int i = 0; i < 4; i++)
            {
                float real = LifeClock.RealSecondsBetween(Math.Max(0f, end - h), end);
                if (real < 1e-3f || Math.Abs(real - seconds) < 0.01f) break;
                h *= seconds / real;
            }
            return h;
        }

        /// <summary>Real seconds of one step of a task (#1010, B4: 8-20 s).</summary>
        public const float StepSecondsMin = 9f, StepSecondsMax = 18f;
        /// <summary>#1010: the dawn chore, the one thing before work: at least this long, or none.</summary>
        public const float DawnChoreSecondsMin = 4.5f, DawnChoreSecondsMax = 10f;

        /// <summary>#1010 (people-and-narrator B4): the work between two calls is one task: go there, then steps of 9-18 real seconds (on
        /// open ground each step is the next row, a short way over), and a reason to stop the player can see: the basket is full (the
        /// carry to the store ends it), the lunch call, or the light at the end of the day. It replaces the blocks of 1.25-2 view hours,
        /// each a dice roll of site, chore and carry, that made a morning five or seven things in twenty seconds. One task, one site:
        /// a job's other site (the alt) takes the whole task when it's picked; a chore day is two chores, done properly.</summary>
        void WorkBlocks(Person p, DayInfo d, Work work, float from, float to, int salt, bool lastCarries)
        {
            int k = p.key;
            long day = d.day;
            float t = Math.Max(from, bt);
            if (t >= to - 0.01f) return;
            bool alt = work.altShare > 0f && R(k, day, salt + 100) < work.altShare;
            var site = alt ? work.altSite : work.site;
            var loop = alt ? work.altLoop : work.loop;
            var tool = alt ? work.altTool : work.tool;
            ActivityKind choreA = loop, choreB = loop;
            if (work.chores)
            {
                choreA = ChoreOrSweep(p, d, salt); choreB = ChoreOrSweep(p, d, salt + 1);
            }
            // The basket is full: the task ends with the carry to the store (always the day's last, as before; a morning one on the
            // old odds of a carry in one of its blocks).
            bool carry = work.load != Prop.None && (lastCarries || R(k, day, salt + 200) < 1f - (1f - work.carryShare) * (1f - work.carryShare));
            float tip = TipHours(work, to);
            var src = work.fetchFrom.IsNone ? site : work.fetchFrom;
            var dst = work.dest;
            float carryHours = 0f;
            if (carry && (dst != site || !work.fetchFrom.IsNone))
            {
                carryHours = Math.Max(0.35f, WalkHours(src, dst)) + tip + (work.fetchFrom.IsNone ? 0f : WalkHours(site, src));
                // #30: only when the carry fits after a step of work; else the task is the work alone
                if (to - t < carryHours + (bcur != site ? WalkHours(bcur, site) : 0f) + LifeClock.ViewHoursFor(t, StepSecondsMin)) { carry = false; carryHours = 0f; }
            }
            else carry = false;
            float workTo = to - carryHours;
            TaskEnd why = carry ? TaskEnd.Full : lastCarries ? TaskEnd.Light : d.calls.lunchCalled ? TaskEnd.Call : TaskEnd.RowDone;
            int i = 0;
            while (t < workTo - 0.01f)
            {
                float secs = StepSecondsMin + R(k, day, salt + 300 + i) * (StepSecondsMax - StepSecondsMin);
                float end = Math.Min(workTo, t + LifeClock.ViewHoursFor(t, secs));
                if (workTo - end < LifeClock.ViewHoursFor(end, StepSecondsMin * 0.8f)) end = workTo; // no blink at the end: the last step takes the rest
                var kind = work.chores ? (t < (from + workTo) * 0.5f ? choreA : choreB) : loop;
                var prop = !work.chores ? tool : kind == ActivityKind.SweepStep ? Prop.Broom : ChoreProp(kind);
                int n = b.Count;
                At(kind, end, site, prop, Ref(work.with));
                if (b.Count > n) { var s = b[b.Count - 1]; s.taskStep = i; s.taskEnd = !carry && end >= workTo - 1e-3f ? why : TaskEnd.None; b[b.Count - 1] = s; }
                t = Math.Max(end, bt); i++;
            }
            if (carry)
            {
                // #152: off to the water with the empty bucket; any other fetch goes empty-handed.
                if (src != bcur) Move(ActivityKind.Walk, src, Math.Min(to - 0.2f, bt + WalkHours(bcur, src)), work.load == Prop.Buckets ? Prop.EmptyBucket : Prop.None, TripType.Errand);
                Move(work.carryKind, dst, to - tip, work.load, TripType.Carry);
                if (b.Count > 0 && b[b.Count - 1].kind == work.carryKind) EndTaskHere(TaskEnd.Full);
                if (tip > 0f && bcur == dst && bt >= to - tip - 1e-3f) // #361: stand at the pile and tip the basket onto it
                {
                    Push(work.load == Prop.FishBasket ? ActivityKind.HangFish : ActivityKind.TipLoad, bt, to, dst, dst, work.load, PersonRef.None, TripType.None, still: true);
                    EndTaskHere(TaskEnd.Full); // the tip ends it: the basket was full
                    bt = to;
                }
            }
        }

        /// <summary>#1010 (B4): the role's morning round (the chief's walk, the headman's fields, the lord's and the guildmaster's
        /// inspections), when it starts within the first working hour: its span, from its role beats; (0, 0) when there is none.</summary>
        (float start, float end) MorningRound(Person p, DayInfo d, float workStart)
        {
            if (p.n == null || p.role == null || !p.Grown) return (0f, 0f);
            var roundScratch = new List<Seg>(8); // #1013: its own list: a nested day's round can't clear it
            RoleBeats(p, d, roundScratch);
            float s0 = -1f, e0 = 0f;
            foreach (var s in roundScratch)
            {
                if (s.kind != ActivityKind.WalkRound && s.kind != ActivityKind.Inspect) continue;
                if (s0 < 0f) { if (s.start > workStart + 1f || s.end <= workStart - 0.5f) continue; s0 = s.start; e0 = s.end; }
                else if (s.start <= e0 + 0.3f) e0 = Math.Max(e0, s.end);
            }
            return s0 < 0f ? (0f, 0f) : (s0, e0);
        }

        /// <summary>#1010: the last thing pushed ends a task, for this reason.</summary>
        void EndTaskHere(TaskEnd why)
        {
            if (b.Count == 0) return;
            var s = b[b.Count - 1]; s.taskEnd = why; b[b.Count - 1] = s;
        }

        ActivityKind ChoreOrSweep(Person p, DayInfo d, int salt)
        {
            var c = Chore(p, d, salt);
            return c == ActivityKind.SitOut ? ActivityKind.SweepStep : c;
        }

        // ---------------------------------------------------------------- evening and night

        void Evening(Person p, DayInfo d)
        {
            int k = p.key;
            long day = d.day;
            float home = EndOfEvening(p, d);
            var style = StyleOf(p, d);
            // A very tidy holder in office: the sweepers sweep the green again before the evening gathering.
            if (box.sweeperExtraBlocks >= 2 && p.job == JobType.Sweeper && !d.rest) At(ActivityKind.Sweep, 17.5f, gather, Prop.Broom);
            if (style != EveningStyle.Gather) { OtherEvening(p, d, style, home); return; }
            if (!CampEveningRole(p, d)) At(ActivityKind.SitOut, 17.6f, gather, Prop.None, default, TripType.HomeToGreen); // tester run 1 #3: the fire's roles
            if (d.tellerPicked)
            {
                // #717: tonight's story, told by the Keeper's pick. The teller stands at the fire; the rest listen to the end (a short one
                // ends on a laugh), then the evening goes on.
                At(ActivityKind.SitOut, TellFrom, gather);
                if (d.teller == p) At(ActivityKind.StoryTell, TellerUntil(d), gather);
                else ListenToTheTeller(d, TellEnd(d) + (d.tellerManner == SmallChoices.MannerShort ? LaughHours : 0f));
                At(ActivityKind.Chat, home, gather);
                At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home);
                return;
            }
            bool pot = d.supper == SupperPick.Pot;
            bool atTable = pot && HasSupperTable;
            if (atTable) // #986 (B93.c): the bowls are laid at 18.0 and the cook calls at 18.4: they wait on the green, then eat at the table
            {
                At(ActivityKind.Chat, SupperCallHour, gather);
                At(ActivityKind.Eat, Math.Max(SupperEatAtLeast, Math.Min(home, SupperEatUntil)), SupperTablePlace);
            }
            // #1009: one who reaches the talk after its first quarter doesn't stand in for the end of it: they chat at the edge instead
            else At(pot ? ActivityKind.Eat : leader != null && leader != p && bt + WalkHours(bcur, SupperAt(false)) <= LateToTalk ? ActivityKind.Listen : ActivityKind.Chat, pot ? 18.6f : 18.3f, SupperAt(pot), Prop.None, pot ? default : Ref(leader)); // #589: the big pot, bowls round the fire; #986: at the long table from the village on
            ActivityKind free;
            var place = SupperAt(pot); // #986: the song and the talk after the pot supper stay at the table
            float r = R(k, day, 51);
            if (pot && R(k, day, 590) < 0.35f) free = ActivityKind.Sing; // #589: a song over the pot
            else if (pot) { free = r < 0.7f ? ActivityKind.Chat : ActivityKind.SitOut; }
            else if (p.hints.singChance > 0f && R(k, day, 52) < p.hints.singChance) free = ActivityKind.Sing;
            else if (tavernB != null && r < 0.3f) { free = ActivityKind.Drink; place = PlaceOf(tavernB); }
            else free = r < 0.7f ? ActivityKind.Chat : ActivityKind.SitOut;
            At(free, atTable ? Math.Max(SupperEatAtLeast + 0.2f, Math.Min(home, 19.5f)) : Math.Min(home, 19.1f + Lag(p, day, 19.1f)), place, free == ActivityKind.Drink ? Prop.Mug : Prop.None);
            At(ActivityKind.Chat, home, gather);
            At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home);
            if (d.feast && !atTable) Put(b, Mk(ActivityKind.Eat, 17.6f, 19.2f, gather, Prop.None, ActivitySource.RoleBeat), d); // #986: a feast night that is a pot night eats the pot at the long table
        }

        /// <summary>Rivals cross at the fire before the evening talk (17.6).</summary>
        public const float ArgueFrom = 17.2f, ArgueUntil = 17.55f;

        /// <summary>#1012: they cross only if both are done with the day's work by then: a quarrel doesn't cut a late gatherer's last
        /// tip at the stash; on a long day they don't meet at the fire before the talk.</summary>
        bool RivalsCross(Person a, Person b, DayInfo d) => QuarrelDay(a, b, d.day) && ShiftOf(a, d).end <= ArgueFrom && ShiftOf(b, d).end <= ArgueFrom;

        /// <summary>Friends meet every evening both are free; rivals argue at most once a day, not every day; reconciled
        /// pairs and couples sit together; single friends court (rules 7, 8).</summary>
        void Relationships(Person p, DayInfo d, List<Seg> list)
        {
            if (d.tellerPicked) return; // #717: tonight everyone at the fire listens to the Keeper's pick
            // #1012 (B94): a season of missing someone: the evening is the missing sit (alone, or with the one who comes), nothing else
            if (Missing(p) != null && !EveningBusy(p)) { MissingSit(p, d, list); return; }
            TiesEvening(p, d, list);
            MissingSit(p, d, list); // the one who comes to sit with a mourner: last, over their own evening
        }

        void TiesEvening(Person p, DayInfo d, List<Seg> list)
        {
            if (EveningBusy(p)) return;
            if (d.supper == SupperPick.Pot || (d.supper == SupperPick.Baskets && StyleOf(p, d) != EveningStyle.Gather)) return; // #589: everyone eats together / the family eats at home
            var f = p.friend;
            if (f != null && f.Grown && !EveningBusy(f) && (StyleOf(p, d) == EveningStyle.Gather || StyleOf(f, d) == EveningStyle.Gather))
            {
                bool court = p.Adult && f.Adult && p.n.partnerId < 0 && f.n.partnerId < 0 && p.age <= 50f && f.age <= 50f;
                float pl = Math.Abs(PairLag(p, f, d.day, 18.3f)); // #993: each pair its own minute, not every pair at 18.3; #1009: after the evening talk, never in it
                Put(list, Mk(court ? ActivityKind.Court : ActivityKind.Chat, 18.3f + pl, 19.1f + pl, SmallGroups(d), court ? Prop.Flower : Prop.None, ActivitySource.Schedule, f.who), d); // #861: the chatting pairs on the grass edge some warm evenings
            }
            var rv = p.rival;
            if (rv != null && rv.Grown && !EveningBusy(rv) && RivalsCross(p, rv, d) && (StyleOf(p, d) == EveningStyle.Gather || StyleOf(rv, d) == EveningStyle.Gather))
                Put(list, Mk(ActivityKind.Argue, ArgueFrom, ArgueUntil, gather, Prop.None, ActivitySource.Schedule, rv.who), d);
            else if (p == leader)
                foreach (var q in people) // the leader steps between arguing rivals
                    if (q.rival != null && q.key < q.rival.key && q != p && q.rival != p && q.Grown && q.rival.Grown && !EveningBusy(q) && !EveningBusy(q.rival) && RivalsCross(q, q.rival, d))
                    { Put(list, Mk(ActivityKind.Mediate, ArgueFrom + 0.05f, ArgueUntil, gather, Prop.None, ActivitySource.RoleBeat, q.who), d); break; }
            var sit = p.reconciled != null && !EveningBusy(p.reconciled) ? p.reconciled : p.partner != null && p.partner.Grown && !EveningBusy(p.partner) ? p.partner : null;
            // Only while they're still on the green: one who heads home before 19:10 doesn't walk back for a moment's sit
            // (home, back to the green and home again in 0.05 h rushed at 7x, #109).
            float sitUntil = EndOfEvening(p, d) - 0.05f;
            // #1011 (B6): a sit together is a meeting: both of them on the green, until the first one heads home
            if (sit != null && StyleOf(p, d) == EveningStyle.Gather && StyleOf(sit, d) == EveningStyle.Gather) sitUntil = Math.Min(sitUntil, EndOfEvening(sit, d) - 0.05f);
            else sit = null;
            if (sit != null && sitUntil >= 19.15f) Put(list, Mk(ActivityKind.SitTogether, 19.1f, sitUntil, SmallGroups(d), Prop.None, ActivitySource.Schedule, sit.who), d);
        }

        // ---------------------------------------------------------------- #717: tonight's story, told by the Keeper's pick

        /// <summary>#717: the telling starts as the evening gathers (view hours). Slow, with all the voices, it ends late; short, it is over
        /// quickly and the listeners laugh [est; the manners' own gestures wait for the user's spec sign-off].</summary>
        public const float TellFrom = 18.3f, TellSlowUntil = 19.7f, TellShortUntil = 18.85f, LaughHours = 0.15f;

        static float TellEnd(DayInfo d) => d.tellerManner == SmallChoices.MannerShort ? TellShortUntil : TellSlowUntil;
        /// <summary>B76.b: the teller stays at the fire through the laugh (the mock-serious end beat, then laughs too).</summary>
        static float TellerUntil(DayInfo d) => TellEnd(d) + (d.tellerManner == SmallChoices.MannerShort ? LaughHours : 0f);

        /// <summary>#717: listen to the picked teller until the story ends (a short one: a laugh at the end), until <paramref name="until"/>.</summary>
        void ListenToTheTeller(DayInfo d, float until)
        {
            float end = Math.Min(until, TellEnd(d));
            At(ActivityKind.ListenStory, end, gather, Prop.None, Ref(d.teller));
            if (d.tellerManner == SmallChoices.MannerShort) At(ActivityKind.LaughPoint, Math.Min(until, end + LaughHours), gather);
        }

        float EndOfEvening(Person p, DayInfo d)
        {
            // Bedtimes spread over more than an hour (19.2 to 20.3), so the green empties one by one (#197).
            float home = 19.2f + R(p.partner != null ? PairKey(p, p.partner) : p.key, d.day, 50) * 1.1f - box.homeEarlyHours - p.hints.homeEarlyHours;
            return Math.Max(18.4f, home);
        }

        // ---------------------------------------------------------------- minds of their own (#197)

        /// <summary>One adult's working day: when they start, break for lunch, go back and knock off. Each differs per
        /// person and day (a shift: the late starter also lunches later and works on), from the seed and the trait (the
        /// lazy start later), so the box is never all at work or all at the green at once.</summary>
        struct Shift { public float start, lunch, back, end; }

        Shift ShiftOf(Person p, DayInfo d)
        {
            float sf = R(p.key, d.day, 80) + (p.hints.napChance > 0f ? 0.15f : 0f);
            sf = Math.Min(1f, sf);
            int lk = p.partner != null && p.partner.Adult ? PairKey(p, p.partner) : p.key; // a couple eats together
            var s = new Shift { start = LifeClock.WorkStart + sf * 0.9f };
            s.lunch = d.calls.lunchCalled ? FinishThenGo(p, d, s.start, d.calls.lunch) : 11.5f + 0.5f * sf + 0.65f * R(lk, d.day, 81);
            s.back = s.lunch + 0.6f + 0.4f * R(lk, d.day, 82);
            s.end = Math.Max(s.back + 1.2f, LifeClock.AfternoonEnd(d.season) + (sf - 0.5f) * 0.9f);
            if (CampSpread) CampShift(ref s, p, d); // tester run 1 #3
            return s;
        }

        /// <summary>Where a free adult spends the evening: the green and the fire (about four in ten), the tavern, a friend's door,
        /// or their own.</summary>
        enum EveningStyle { Gather, Tavern, Visit, Home, Tower }

        /// <summary>#404: the share of evenings (of those spent at home) someone walks out to the people apart's lookout tower once it stands.</summary>
        public const float TowerEvening = 0.08f;
        /// <summary>#404: the share of evenings the kids dare each other at the tower (about half of them go).</summary>
        public const float TowerDareEvening = 0.2f;

        bool TowerOpen => sim != null && sim.TowerStands;

        /// <summary>Debug (the panel, the tester): half the free evenings go to the tower, and every evening is a dare evening.</summary>
        public static bool DebugTowerEvenings;

        /// <summary>#589: the share of grown-ups who still sit at the fire on a basket-each evening.</summary>
        public const float LingerAtFire = 0.12f;

        EveningStyle StyleOf(Person p, DayInfo d)
        {
            if (d.tellerPicked && d.teller == p) return EveningStyle.Gather; // #717: the Keeper's pick tells the story at the fire
            if (!EveningBusy(p) && Missing(p) != null) return EveningStyle.Gather; // #1012 (B94): a season of missing someone: out where they used to sit
            // #589: supper played out. One big pot: everyone sits down at the fire. A basket each: families eat at home, and only the leader
            // and a few (about one in eight, by the pair's roll) linger at the fire.
            if (d.supper != SupperPick.None && p.Grown && !EveningBusy(p))
            {
                if (d.supper == SupperPick.Pot) return EveningStyle.Gather;
                return p == leader || p == dayFireKeeper || R(p.partner != null ? PairKey(p, p.partner) : p.key, d.day, 589) < LingerAtFire ? EveningStyle.Gather : EveningStyle.Home;
            }
            if (!p.Grown || EveningBusy(p) || p == leader || p == dayFireKeeper || p.hints.singChance > 0f || d.feast) return EveningStyle.Gather; // #607: the fire keeper spends the evening at the fire, not in bed first
            float r = R(p.partner != null ? PairKey(p, p.partner) : p.key, d.day, 54);
            if (r < 0.42f) return EveningStyle.Gather;
            // B86.c.2: on brew day (the fresh bush on a village tavern's stake) more turn in at the door
            float tav = tavernB == null ? 0f : era == Era.Village && BrewDays.IsBrewDay(d.day) ? BrewDays.BrewDayTavernShare : BrewDays.TavernShare;
            if (r < 0.42f + tav) return EveningStyle.Tavern;
            bool friendDoor = p.friend != null && p.friend.Grown && p.friend.home != p.home && !p.friend.home.IsNone;
            if (friendDoor && r < 0.42f + tav + 0.12f) return EveningStyle.Visit;
            if (TowerOpen && r >= 1f - (DebugTowerEvenings ? 0.5f : TowerEvening)) return EveningStyle.Tower; // #404: a couple decides together (the pair's roll)
            return EveningStyle.Home;
        }

        void OtherEvening(Person p, DayInfo d, EveningStyle style, float home)
        {
            int k = p.key;
            var chore = Chore(p, d, 9);
            float late = Math.Min(home, 19.3f);
            if (style == EveningStyle.Tavern)
            {
                At(ActivityKind.Drink, Math.Max(late, bt + 1f), PlaceOf(tavernB), Prop.Mug);
            }
            else if (style == EveningStyle.Tower)
            {
                // #404: out to the lookout tower at dusk: up on the platform or at its foot (the view decides), home to bed
                At(chore, 17.9f, p.home, ChoreProp(chore));
                At(ActivityKind.SitOut, Math.Max(Math.Min(home, 19.6f), bt + 1.1f), Place.Land(PlaceKind.Tower), Prop.None, p.partner != null ? Ref(p.partner) : default);
            }
            else if (style == EveningStyle.Visit)
            {
                At(chore, 17.9f, p.home, ChoreProp(chore));
                At(ActivityKind.Visit, Math.Max(late, bt + 0.8f), p.friend.home, Prop.None, Ref(p.friend));
            }
            else
            {
                At(chore, 18.2f, p.home, ChoreProp(chore));
                if (d.supper == SupperPick.Baskets) // #589: a basket each, on the doorstep with the family
                {
                    At(ActivityKind.Eat, Math.Max(late, bt + 0.6f), p.home, Prop.Basket, p.partner != null ? Ref(p.partner) : default);
                    At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home);
                    return;
                }
                At(R(k, d.day, 55) < 0.5f ? ActivityKind.SitOut : ActivityKind.Chat, Math.Max(late, bt + 0.5f), p.home, Prop.None, p.partner != null ? Ref(p.partner) : default);
            }
            At(ActivityKind.Sleep, 24f, p.home, Prop.None, default, TripType.Home);
        }

        static bool EveningBusy(Person p) => p.role == RoleType.Innkeeper || p.role == RoleType.Captain || p.job == CrowdServer;

        /// <summary>A few night owls so a night open still has life (Choice 2, rule 15): the camp's fire keeper, the tavern's
        /// last drinkers and its server, a fisher by the pond.</summary>
        void NightOwls(Person p, DayInfo d, List<Seg> list)
        {
            int k = p.key;
            // #607: the keeper stays up from the moment their evening ends (it used to be 20.2: bed at 19.8, up again 12 minutes later, back at 23:30)
            if (p == dayFireKeeper) Put(list, Mk(ActivityKind.SitOut, Math.Min(20.2f, EndOfEvening(p, d)), 23f, fire, Prop.Stick), d);
            if (p.job == CrowdServer && tavernB != null) Put(list, Mk(ActivityKind.Serve, 18f, 22f, PlaceOf(tavernB), Prop.Mug), d);
            else if (p.job == JobType.Brewer && tavernB != null) Put(list, Mk(ActivityKind.Serve, 18f, 20f, PlaceOf(tavernB), Prop.Mug), d);
            else if (tavernB != null && !EveningBusy(p) && R(k, d.day, 70) < 0.15f) Put(list, Mk(ActivityKind.Drink, 18.3f + WalkHours(gather, PlaceOf(tavernB)) + Math.Abs(Lag(p, d.day, 18.3f)), 21.8f, PlaceOf(tavernB), Prop.Mug), d); // #993: in one by one; #1009: after the evening talk and the walk over, never out of it
            else if (p.job == JobType.Fisher && (sim == null || sim.FishingWater && !PondIce.Frozen(sim, d.day)) && R(k, d.day, 71) < 0.3f) // #618: no lantern fishing on the ice // P8: no evening fishing in a dry hollow; #421: nor before the fish
                Put(list, Mk(ActivityKind.Fish, 19.7f, 22f, Place.Land(PlaceKind.Pond), Prop.Lantern), d);
        }

        // ---------------------------------------------------------------- weather (rule 14)

        void WeatherLayer(Person p, DayInfo d, List<Seg> list)
        {
            if (p.stage == LifeStage.Baby) return;
            if (d.weather == Weather.Storm)
            {
                // Everyone outdoors shelters under the eaves for the afternoon: the building they are at or heading for when
                // it breaks (or the one they set off from), else home, and they stay there till it passes. A shelter per
                // piece of the plain afternoon sent them from eaves to eaves through the storm, in walks squeezed into the
                // pieces (#109).
                var shelters = new List<Seg>();
                var at = Place.None;
                foreach (var s in list)
                {
                    if (s.end <= 13f || s.start >= 16f || s.kind == ActivityKind.Sleep) continue;
                    if (at.IsNone) at = s.place.IsBuilding ? s.place : ActivityInfo.IsMove(s.kind) && s.from.IsBuilding ? s.from : p.home;
                    shelters.Add(Mk(ActivityKind.Shelter, Math.Max(13f, s.start), Math.Min(16f, s.end), at));
                }
                foreach (var s in shelters) Put(list, s, d);
            }
            else if (d.weather == Weather.Rainbow)
                Put(list, Mk(ActivityKind.Point, 14f, 15.5f, gather), d); // "Nobody worked that afternoon."
            else if (d.weather == Weather.KeeperRain && d.rainNudgeId >= 0 && p.Adult && (p.job == JobType.Gatherer || p.job == JobType.Farmer) && !d.rest)
                Put(list, Mk(p.job == JobType.Gatherer ? ActivityKind.Gather : ActivityKind.Weed, 14f, 15.5f, Place.Land(PlaceKind.Nudge, d.rainNudgeId), Prop.Basket), d);
            if (eraReady && p.Adult && !d.rest && p != leader)
            {
                // The era waits: the people prepare (era-moment §2): seed baskets by the fire, timber and stone on the green.
                var load = era == Era.Camp ? Prop.SeedBag : (p.key & 1) == 0 ? Prop.Log : Prop.Block;
                var pile = era == Era.Camp ? stash : gather; // #150
                Put(list, Mk(ActivityKind.Carry, 15.5f, 15.9f, pile, load, ActivitySource.Schedule, default, Place.None), d);
                Put(list, Mk(ActivityKind.Prepare, 15.9f, 16.6f, pile, load), d);
            }
        }
    }
}
