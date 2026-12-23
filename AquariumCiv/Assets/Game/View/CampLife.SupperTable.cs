// #986 (docs/design/animation-specs.md B93, signed off 2026-12-12): CampLife's side of the village supper at the long table. From the
// village on the pot's cooking stand stands every day on the church forecourt beside the door lane, and the long table's place is beside
// it (Sim.Settle.SupperTable places them; LifePlanner sends the pot night's eaters and the cook there). The table is out only for the pot
// supper and the feasts (owner 2026-12-13, "the table needs to be put away"): four carry it out before (B83.c's carry-out, from the church
// or the nearest barn or house) and put it away after (B83.c backwards: ChurchScenes.TableAway), the evening after or the next morning.
// This draws the table while it is out (B74's long table, one board a year), the stand (three iron legs over a ring of stones, the pot
// hung under the apex: the same pot as the camp's), the embers under it (they glow from the light to the end of the supper, then die over
// a game hour), the bowls the kids laid, and the snow that settles on the table on a snowy pot night until it is brushed off. It plays the
// pot night's beats at their hours (B93.a the light, B93.b the bowls, B93.c the call) and the table's and the stand's life (B93.d/e; the
// table's only while it is out), and carries the "#979 Long table (B93)" cheats. The camp keeps its fire and its pot (B30).
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsSupperTableUse(CampUse u) => u >= CampUse.SupperLight && u <= CampUse.SupperTableAway;
        const int ThingSupperTable = ThingVillageBase + 986, ThingSupperStand = ThingVillageBase + 987;

        /// <summary>B93.a: the light's hours on a pot day (the cook's, after the fill's hours); B93.b the bowls; B93.c the call; the embers
        /// glow until <see cref="EmbersOut"/>, then die over <see cref="EmbersFade"/> view hours.</summary>
        public const float LightFrom = 15.5f, LightTo = 17.8f, BowlsFrom = 18.0f, BowlsTo = 18.3f, CallFrom = 18.4f, CallTo = 18.6f, EmbersOut = 21.5f, EmbersFade = 1f;

        /// <summary>The table's hours (owner 2026-12-13): carried out from <see cref="CarryFrom"/> on a pot day (from <see cref="FeastCarryFrom"/> on a
        /// feast day), put away from <see cref="AwayFrom"/> that evening, else the next morning until <see cref="AwayMorningTo"/> (then it is
        /// simply in). Snow settles on it <see cref="SnowSettle"/> view hours after it is out on a snow day.</summary>
        public const float CarryFrom = 16.6f, CarryTo = 17.9f, FeastCarryFrom = 9f, FeastCarryTo = 10.5f, AwayFrom = 19.8f, AwayTo = 21f, AwayMorningFrom = 7f, AwayMorningTo = 10f, SnowSettle = 0.3f;

        /// <summary>The table is out (set when a carry-out starts, cleared when a put-away starts); the beats themselves say what is drawn.</summary>
        bool supperOut;
        long supperOutDay = long.MinValue;
        float supperOutHour = -1f, supperCarryTriedAt = -99f, supperAwayTriedAt = -99f;
        long supperCarryDay = long.MinValue;
        CampScene supperCarry, supperAway;
        /// <summary>Tests: the carry-outs and put-aways started.</summary>
        public int SupperCarriesStarted { get; private set; }
        public int SupperAwaysStarted { get; private set; }

        long supperLitDay = long.MinValue, supperBowlsDay = long.MinValue, supperCalledDay = long.MinValue, supperSweptDay = long.MinValue, supperRakedDay = long.MinValue;
        CampScene supperBowls, supperSnow;
        readonly List<(float time, int seat)> supperLaid = new();
        float supperCallAt = -1f, supperShowUntil = -1f, supperSteamAt;
        /// <summary>Tests: the pot night's beats started (the light, the bowls, the call) and the life uses.</summary>
        public int SupperLightsStarted { get; private set; }
        public int SupperBowlsStarted { get; private set; }
        public int SupperCallsStarted { get; private set; }
        public int SupperLifeStarted { get; private set; }

        /// <summary>The box's long table now (a village or a town where it fits; false: the camp, or no room).</summary>
        public bool SupperTableNow(out SupperTableSpot t)
        {
            t = default;
            return VillageEra && planner != null && planner.SupperTableSpot(out t);
        }

        bool SupperPotDay => sim != null && sim.SupperOn(now.day) == SupperPick.Pot;

        /// <summary>Is the long table standing at its place now: after a carry-out has set its second half down, until a put-away lifts the first.</summary>
        bool SupperStanding(float time)
        {
            if (supperAway != null && scenes.Contains(supperAway)) return time - supperAway.t0 < supperAway.a;
            if (supperCarry != null && scenes.Contains(supperCarry)) return time - supperCarry.t0 >= supperCarry.a;
            return supperOut;
        }

        /// <summary>Tests and cheats: the long table stands at its place now.</summary>
        public bool SupperTableStandingNow => SupperTableNow(out _) && SupperStanding(clock);

        bool FeastPlaying() => StagedMoments.PlayingRitual(sim, out var sc, out _) && sc.plan?.RitualStaged == RitualKind.Feast;

        /// <summary>The table is wanted out now: a pot day from the carry-out to the put-away, a feast day from the morning's carry-out, a feast playing.</summary>
        bool SupperTableWanted(float h) => FeastPlaying() || h >= CarryFrom && h < AwayFrom && SupperPotDay || h >= FeastCarryFrom && h < AwayFrom && planner.FeastDue();

        void SupperSetOut(bool on)
        {
            if (on && !supperOut) { supperOutDay = now.day; supperOutHour = Hour; }
            supperOut = on;
        }

        /// <summary>Where the table is kept: the church's door when a church stands, else the door of the nearest barn, house or hall (its way out).</summary>
        bool SupperStore(in SupperTableSpot t, out Vector2 door, out Vector2 front)
        {
            if (ChurchNow(out _, out door, out front)) return true;
            door = default; front = Vector2.down;
            var st = sim?.Settlement;
            if (st == null) return false;
            var mid = SupperTableScenes.Mid(t);
            float best = float.MaxValue; Lot pick = null;
            foreach (var l in st.Lots)
            {
                if (l.retired || l.kind is not (LotKind.Outbuilding or LotKind.Hut or LotKind.Cottage or LotKind.SquareHome or LotKind.Tavern or LotKind.Market or LotKind.Workshop)) continue;
                float d = (new Vector2(l.doorX, l.doorZ) - mid).magnitude - (l.kind == LotKind.Outbuilding ? 0.2f : 0f); // a barn first, when near
                if (d < best) { best = d; pick = l; }
            }
            if (pick == null) return false;
            pick.Front(out float fx, out float fz);
            front = new Vector2(fx, fz); door = new Vector2(pick.doorX, pick.doorZ);
            return true;
        }

        /// <summary>B83.c's carry-out to the long table's place: four grown-ups and two kids (the bowls) from the store's door.</summary>
        string TrySupperCarry(IReadOnlyList<PersonActivity> acts, float time, bool force, in SupperTableSpot t)
        {
            if (!SupperStore(t, out var door, out var front)) return "nowhere the table is kept";
            var mid = SupperTableScenes.Mid(t);
            var four = VPick(acts, door, a => IsGrown(a), 4, force);
            if (four.Count < 4) return "four grown-ups needed";
            var kids = VKids(acts, door, 2, force, four);
            var kidAt = new List<Vector2>(); foreach (int k in kids) kidAt.Add(At(k).Value);
            var grownAt = new List<Vector2>(); foreach (int k in four) grownAt.Add(At(k).Value);
            var s = ChurchScenes.TableOut(four[0], four[1], four[2], four[3], kids, kidAt, door, front, mid, SupperTableScenes.Along(t), t.len, time, grownAt);
            Add(Thing(s, ThingSupperTable));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            supperCarry = s; supperCarryDay = now.day; SupperSetOut(true); SupperCarriesStarted++;
            return null;
        }

        /// <summary>The put-away (B83.c backwards): four grown-ups carry the benches and the halves back in at the store's door.</summary>
        string TrySupperAway(IReadOnlyList<PersonActivity> acts, float time, bool force, in SupperTableSpot t)
        {
            if (!SupperStore(t, out var door, out var front)) return "nowhere the table is kept";
            var mid = SupperTableScenes.Mid(t);
            var four = VPick(acts, mid, a => IsGrown(a), 4, force);
            if (four.Count < 4) return "four grown-ups needed";
            var grownAt = new List<Vector2>(); foreach (int k in four) grownAt.Add(At(k).Value);
            var s = ChurchScenes.TableAway(four[0], four[1], four[2], four[3], door, front, mid, SupperTableScenes.Along(t), t.len, time, grownAt, CampUse.SupperTableAway);
            Add(Thing(s, ThingSupperTable));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            supperAway = s; supperOut = false; supperLaid.Clear(); SupperAwaysStarted++;
            return null;
        }

        /// <summary>The table's hours each frame: carry it out when it is wanted (or stand it at once when a supper or a feast begins without
        /// it), put it away after (that evening, else the next morning, else it is simply in by mid-morning).</summary>
        void StepSupperTableHours(IReadOnlyList<PersonActivity> acts, float time, in SupperTableSpot t)
        {
            if (supperCarry != null && !scenes.Contains(supperCarry)) supperCarry = null;
            if (supperAway != null && !scenes.Contains(supperAway)) supperAway = null;
            if (OnlyCheats) return;
            float h = Hour;
            bool wanted = SupperTableWanted(h);
            bool busy = supperCarry != null || supperAway != null || ThingBusy(ThingSupperTable);
            if (wanted && !supperOut && !busy)
            {
                bool potLate = SupperPotDay && h >= BowlsFrom, feastLate = FeastPlaying() || planner.FeastDue() && h >= FeastCarryTo;
                if (potLate || feastLate) { SupperSetOut(true); return; } // it began without the table: it is out (as the church's dressing)
                if (supperCarryDay != now.day && clock - supperCarryTriedAt > 3f
                    && (SupperPotDay && h >= CarryFrom && h < CarryTo || planner.FeastDue() && h >= FeastCarryFrom && h < FeastCarryTo))
                {
                    supperCarryTriedAt = clock;
                    string why = TrySupperCarry(acts, time, false, t);
                    if (why != null) Why(CampUse.ChurchTableOut, "the long table: " + why);
                }
                return;
            }
            if (!wanted && supperOut && !busy)
            {
                bool evening = h >= AwayFrom && h < AwayTo, morning = h >= AwayMorningFrom && h < AwayMorningTo;
                foreach (var a in acts) if (a.place.kind == PlaceKind.SupperTable && !a.moving && !a.enRoute) { evening = morning = false; break; } // someone still at it
                if ((evening || morning) && clock - supperAwayTriedAt > 3f)
                {
                    supperAwayTriedAt = clock;
                    string why = TrySupperAway(acts, time, false, t);
                    if (why != null) Why(CampUse.SupperTableAway, why);
                }
                else if (h >= AwayMorningTo && h < CarryFrom && (supperOutDay < now.day || h >= AwayTo)) { supperOut = false; supperLaid.Clear(); } // nobody on view: it is in
            }
        }

        /// <summary>The embers' glow now (0 out, 1 full): from the light on a pot day (or the call, if nobody lit it on view) to the end of
        /// the supper, then dying over <see cref="EmbersFade"/> hours.</summary>
        public float SupperEmbers
        {
            get
            {
                if (!SupperPotDay && supperLitDay != now.day) return 0f;
                bool lit = supperLitDay == now.day || Hour >= CallFrom;
                if (!lit) return 0f;
                if (Hour < EmbersOut) return Hour < 6f ? 0f : 1f;
                return Mathf.Clamp01(1f - (Hour - EmbersOut) / EmbersFade);
            }
        }

        /// <summary>Snow lies on the table and the benches: it is snowing and the table has stood out <see cref="SnowSettle"/> view hours (a winter
        /// pot night, set out in the snow), until someone brushes it off before the bowls.</summary>
        bool SupperSnowLies(float time)
        {
            if (planner == null || planner.WeatherOn(now.day) != Weather.Snow || !SupperStanding(time)) return false;
            if (supperOutDay != now.day || Hour - supperOutHour < SnowSettle) return false;
            if (supperSweptDay == now.day) return supperSnow != null && scenes.Contains(supperSnow) && time - supperSnow.t0 < supperSnow.a;
            return true;
        }

        // ================================================================== each frame in a village or a town (called from StepVillage)
        void StepSupperTable(IReadOnlyList<PersonActivity> acts, float time)
        {
            if (!SupperTableNow(out var t)) return;
            StepSupperTableHours(acts, time, t);
            // the camp's long table is this table: ConsequencePropsView stands it at this place only while it is out
            foreach (var p in sim.ConsequenceProps)
                if (p.kind == ConsequenceKind.LongTable)
                {
                    if (SupperStanding(time)) ConsequencePropsView.HeldBack.Remove(p.id); else ConsequencePropsView.HeldBack.Add(p.id);
                    break;
                }
            if (supperBowls != null && !scenes.Contains(supperBowls)) supperBowls = null;
            if (supperBowlsDay != now.day && supperBowls == null) supperLaid.Clear();
            // a cheat's call waits for the kids' last bowl
            if (supperCallAt >= 0f && clock >= supperCallAt) { supperCallAt = -1f; TrySupperCall(acts, time, true, t); }
            foreach (var s in scenes)
                if (s.use == CampUse.SupperLight && time - s.t0 >= s.a) supperLitDay = now.day;
            if (OnlyCheats || meals == null) return;
            float h = Hour;
            bool pot = SupperPotDay;
            if (pot)
            {
                if (h >= LightFrom && h < LightTo && supperLitDay != now.day && !doneToday.Contains(CampUse.SupperLight) && !Playing(CampUse.SupperLight)) TrySupperLight(acts, time, false, t);
                // a snowy pot night: the snow that settled on the table is brushed off before the bowls
                if (h >= CarryFrom && h < BowlsTo && SupperSnowLies(time) && supperSweptDay != now.day) { TrySupperUse(CampUse.SupperSnow, acts, time, 1f, t); return; }
                if (h >= BowlsFrom && h < BowlsTo && supperBowlsDay != now.day && supperBowls == null && SupperStanding(time) && !SupperSnowLies(time)) TrySupperBowls(acts, time, false, t);
                else if (h >= CallFrom && h < CallTo && supperCalledDay != now.day && !Playing(CampUse.SupperCall)) TrySupperCall(acts, time, false, t);
                if (h >= 17.5f && h < 21.5f) return; // the pot night's evening is the supper's
            }
            if (h >= LastStart || h < 7f) { if (pot && h >= 19.4f && h < 20.6f && SupperEmbers > 0.5f && planner.WeatherOn(now.day) == Weather.Snow) TrySupperUse(CampUse.SupperWarm, acts, time, 1f, t); return; }
            var season = LifeClock.SeasonOf(now.day);
            var weather = planner.WeatherOn(now.day);
            bool wet = weather is Weather.KeeperRain or Weather.Storm or Weather.Snow;
            if (h >= 7f && h < 10f && supperRakedDay != now.day && sim.SupperOn(now.day - 1) == SupperPick.Pot && TrySupperUse(CampUse.SupperRake, acts, time, 0.5f, t)) return;
            if (!sim.SoupKept(now.day) /* #1101: never on a pot with soup in it */ && (season == Season.Winter || weather == Weather.Snow) && h >= 10f && h < 16f && TrySupperUse(CampUse.SupperDrum, acts, time, 0.25f, t)) return;
            // the table's own life only while it is out (a feast day, a pot evening before the bowls; owner 2026-12-13)
            if (!SupperStanding(time) || supperCarry != null || supperAway != null) return;
            if (h >= 14f && h < 17.5f && !wet && season is Season.Spring or Season.Summer && TrySupperUse(CampUse.SupperOldChat, acts, time, 0.33f, t)) return;
            if (h >= 12f && h < 17.5f && !wet && TrySupperUse(CampUse.SupperUnder, acts, time, 0.25f, t)) return;
            if (h >= 9f && h < 17.5f && weather is not (Weather.KeeperRain or Weather.Storm) && TrySupperUse(CampUse.SupperRest, acts, time, 0.3f, t)) return;
        }

        /// <summary>A life use's roll for the day and its once-a-day gate, then its start.</summary>
        bool TrySupperUse(CampUse u, IReadOnlyList<PersonActivity> acts, float time, float chance, in SupperTableSpot t)
        {
            if (doneToday.Contains(u) || !LifeOk(u) || Playing(u) || ThingBusy(u is CampUse.SupperWarm or CampUse.SupperDrum or CampUse.SupperRake ? ThingSupperStand : ThingSupperTable)) return false;
            if (Roll(u) >= chance) { Why(u, "not today's roll"); return false; }
            if (TryWait(u)) return false;
            TryMark(u);
            string why = StartSupperUse(u, acts, time, false, t);
            if (why != null) { Why(u, why); return false; }
            return true;
        }

        Vector2 SupperToCam(in SupperTableSpot t) => ToCam(SupperTableScenes.Mid(t));

        /// <summary>The cook tonight: whoever the plan has at the stand (the CrowdCook's pot day), else the grown-up nearest it.</summary>
        int SupperCook(IReadOnlyList<PersonActivity> acts, Vector2 stand, bool force)
        {
            foreach (var a in acts)
                if (a.place == LifePlanner.SupperStandPlace && a.kind == ActivityKind.Cook && !byKey.ContainsKey(a.who.Key)) return a.who.Key;
            var one = VPick(acts, stand, a => IsGrown(a), 1, force);
            return one.Count > 0 ? one[0] : Nobody;
        }

        string TrySupperLight(IReadOnlyList<PersonActivity> acts, float time, bool force, in SupperTableSpot t)
        {
            var stand = SupperTableScenes.Stand(t);
            int cook = SupperCook(acts, stand, force);
            if (cook == Nobody) return "no cook";
            var s = SupperTableScenes.StandLight(cook, At(cook).Value, t, SupperToCam(t), time);
            Add(Thing(s, ThingSupperStand));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            doneToday.Add(CampUse.SupperLight); SupperLightsStarted++;
            return null;
        }

        string TrySupperBowls(IReadOnlyList<PersonActivity> acts, float time, bool force, in SupperTableSpot t)
        {
            var stand = SupperTableScenes.Stand(t);
            var kids = VKids(acts, stand, 2, force);
            if (kids.Count == 0) return "no kid on view";
            var at = new List<Vector2>(); foreach (int k in kids) at.Add(At(k).Value);
            int eaters = 0;
            foreach (var a in acts) if (a.kind != ActivityKind.Sleep) eaters++;
            int aSide = Mathf.Clamp((eaters + 1) / 2, 2, SupperTable.Rows(t));
            var s = SupperTableScenes.LayBowls(kids, at, t, SupperToCam(t), aSide, time, supperLaid);
            Add(Thing(s, ThingSupperTable));
            if (!scenes.Contains(s)) { supperLaid.Clear(); return "would run into bedtime or a meal"; }
            supperBowls = s; supperBowlsDay = now.day; SupperBowlsStarted++;
            return null;
        }

        string TrySupperCall(IReadOnlyList<PersonActivity> acts, float time, bool force, in SupperTableSpot t)
        {
            var stand = SupperTableScenes.Stand(t);
            int cook = SupperCook(acts, stand, force);
            if (cook == Nobody) return "no cook";
            var listeners = VPick(acts, stand, a => a.kind != ActivityKind.Sleep, 6, false, new[] { cook });
            var lat = new List<Vector2>();
            for (int i = listeners.Count - 1; i >= 0; i--)
            {
                var p = At(listeners[i]);
                if (p == null || (p.Value - stand).magnitude > 1.5f) listeners.RemoveAt(i);
            }
            foreach (int k in listeners) lat.Add(At(k).Value);
            var s = SupperTableScenes.LadleCall(cook, At(cook).Value, t, SupperToCam(t), listeners, lat, time);
            Add(Thing(s, ThingSupperStand));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            supperCalledDay = now.day; supperLitDay = now.day; SupperCallsStarted++;
            return null;
        }

        string StartSupperUse(CampUse u, IReadOnlyList<PersonActivity> acts, float time, bool force, in SupperTableSpot t)
        {
            var mid = SupperTableScenes.Mid(t); var stand = SupperTableScenes.Stand(t); var toCam = SupperToCam(t);
            CampScene s = null;
            switch (u)
            {
                case CampUse.SupperOldChat:
                {
                    var old = VPick(acts, mid, a => IsOld(a), 2, force);
                    if (old.Count < 2 && force) foreach (int k in VPick(acts, mid, a => IsGrown(a), 2 - old.Count, true, old)) old.Add(k);
                    if (old.Count < 2) return "two old ones needed";
                    s = SupperTableScenes.OldChat(old[0], At(old[0]).Value, old[1], At(old[1]).Value, t, toCam, 12f, time);
                    break;
                }
                case CampUse.SupperRest:
                {
                    var one = VPick(acts, mid, a => IsGrown(a), 1, force);
                    if (one.Count == 0) return "no grown-up on view";
                    s = SupperTableScenes.BenchRest(one[0], At(one[0]).Value, t, toCam, 8f, time);
                    break;
                }
                case CampUse.SupperUnder:
                {
                    var kids = VKids(acts, mid, 2, force);
                    if (kids.Count < 2) return "two kids needed";
                    var along = SupperTableScenes.Along(t);
                    var endA = mid - along * (t.len * 0.5f + 0.06f); var endB = mid + along * (t.len * 0.5f + 0.06f);
                    var old = VPick(acts, mid, a => IsOld(a), 1, false, kids);
                    int o = old.Count > 0 ? old[0] : Nobody;
                    var bench = mid + SupperTableScenes.Cross(t) * SupperTableScenes.NearSide(t, toCam) * SupperTable.BenchOut;
                    s = CampScenes6.TableUnder(kids[0], kids[1], At(kids[0]).Value, At(kids[1]).Value, endA, endB, o, o != Nobody ? At(o).Value : mid, bench, along, toCam, time);
                    s.use = CampUse.SupperUnder;
                    break;
                }
                case CampUse.SupperSnow:
                {
                    var one = VPick(acts, mid, a => IsGrown(a), 1, force);
                    if (one.Count == 0) return "no grown-up on view";
                    s = supperSnow = SupperTableScenes.SnowSweep(one[0], At(one[0]).Value, t, toCam, time);
                    supperSweptDay = now.day;
                    break;
                }
                case CampUse.SupperWarm:
                {
                    var who = VPick(acts, stand, a => IsGrown(a), 3, force);
                    if (who.Count < 2) return "two grown-ups needed";
                    var at = new List<Vector2>(); foreach (int k in who) at.Add(At(k).Value);
                    s = SupperTableScenes.WarmHands(who, at, t, toCam, time);
                    break;
                }
                case CampUse.SupperDrum:
                {
                    var kids = VKids(acts, stand, 3, force);
                    if (kids.Count < 2) return "two kids needed";
                    var at = new List<Vector2>(); foreach (int k in kids) at.Add(At(k).Value);
                    var g = VPick(acts, stand, a => IsGrown(a), 1, false, kids);
                    int grown = g.Count > 0 ? g[0] : Nobody;
                    s = CampScenes6.PotDrum(kids, at, grown, grown != Nobody ? At(grown).Value : stand, stand, toCam, 3f, time);
                    s.use = CampUse.SupperDrum;
                    break;
                }
                case CampUse.SupperRake:
                {
                    int cook = SupperCook(acts, stand, force);
                    if (cook == Nobody) return "no grown-up on view";
                    s = SupperTableScenes.RakeAsh(cook, At(cook).Value, t, toCam, time);
                    supperRakedDay = now.day;
                    break;
                }
                default: return "not a supper table life use: " + u;
            }
            Add(Thing(s, u is CampUse.SupperWarm or CampUse.SupperDrum or CampUse.SupperRake ? ThingSupperStand : ThingSupperTable));
            if (!scenes.Contains(s)) return "would run into bedtime or a meal";
            doneToday.Add(u); SupperLifeStarted++;
            return null;
        }

        string ForceSupperTable(CampUse use)
        {
            if (sim == null || planner == null) return "no box yet";
            if (!VillageEra) return "needs a village";
            if (!SupperTableNow(out var t)) return "no room for the long table on this box";
            var acts = pv.Activities; float time = clock;
            bool tableUse = use is CampUse.SupperBowls or CampUse.SupperOldChat or CampUse.SupperUnder or CampUse.SupperRest or CampUse.SupperSnow;
            if (tableUse && !SupperStanding(time) && supperCarry == null) { SupperSetOut(true); if (use == CampUse.SupperSnow) supperOutHour = Hour - SnowSettle - 0.1f; }
            switch (use)
            {
                case CampUse.SupperTableAway:
                    if (!SupperStanding(time) && supperCarry == null) SupperSetOut(true);
                    return TrySupperAway(acts, time, true, t) ?? "four put the long table away (B83.c backwards)";
                case CampUse.SupperLight: doneToday.Remove(CampUse.SupperLight); return TrySupperLight(acts, time, true, t) ?? "the cook lights the embers under the pot (B93.a)";
                case CampUse.SupperBowls:
                {
                    string r = TrySupperBowls(acts, time, true, t);
                    return r ?? $"kids lay {supperLaid.Count} bowls along the long table (B93.b)";
                }
                case CampUse.SupperCall: return TrySupperCall(acts, time, true, t) ?? "the ladle on the pot: supper (B93.c)";
                default:
                    doneToday.Remove(use);
                    return StartSupperUse(use, acts, time, true, t) ?? use + ": started";
            }
        }

        /// <summary>The cheats' "carry the table out": B83.c's carry-out to the long table's place now (it was in).</summary>
        public string ForceSupperCarryPublic()
        {
            if (sim == null || planner == null) return "no box yet";
            if (!SupperTableNow(out var t)) return VillageEra ? "no room for the long table on this box" : "needs a village";
            if (SupperStanding(clock)) { supperOut = false; supperLaid.Clear(); } // it was out: take it in, so it can be carried out
            forcing = true;
            try { return TrySupperCarry(pv.Activities, clock, true, t) ?? "four carry the long table out, the kids the bowls (B83.c)"; }
            finally { forcing = false; }
        }

        /// <summary>The cheats' "the call and the bowls": the kids lay the bowls, the call follows the last one.</summary>
        public string ForceSupperEveningPublic()
        {
            string r = Force(CampUse.SupperBowls);
            if (supperBowls != null) supperCallAt = clock + supperBowls.a + 0.8f;
            else supperCallAt = clock + 0.5f;
            return r + "; the call follows";
        }

        // ================================================================== drawn
        Mesh supperTableMesh, supperStandHot, supperStandCold, supperEmbersMesh, supperAshMesh, supperSnowMesh;
        int supperTableBoards = -1;
        float supperSnowLen = -1f;

        void DrawSupperTable(Transform root, Material material, ref int used, float time, System.Func<Vector2, float, Vector3> g3)
        {
            if (!SupperTableNow(out var t)) return;
            var mid = SupperTableScenes.Mid(t); var along = SupperTableScenes.Along(t); var stand = SupperTableScenes.Stand(t);
            var rot = Quaternion.FromToRotation(Vector3.right, new Vector3(along.x, 0f, along.y));
            int boards = SupperTable.Boards(sim);
            if (supperTableMesh == null || boards != supperTableBoards) { Free(ref supperTableMesh); supperTableMesh = ConsequenceMeshes.Build(ConsequenceKind.LongTable, boards); supperTableBoards = boards; }
            bool standing = SupperStanding(time);
            // the table half still lying while the put-away carries the first one in
            if (supperAway != null && scenes.Contains(supperAway) && time - supperAway.t0 >= supperAway.a && time - supperAway.t0 < supperAway.b)
            {
                var hm = mid + along * (t.len * 0.25f);
                var lying = VPiece(root, material, used++, ChurchUseMesh(0)); lying.localPosition = g3(hm, 0.062f); lying.localRotation = rot; lying.localScale = Vector3.one;
            }
            if (standing && !PropOf(ConsequenceKind.LongTable, out _)) // a long table the camp chose is this table (ConsequencePropsView stands it here)
            {
                var tp = VPiece(root, material, used++, supperTableMesh); tp.localPosition = g3(mid, 0f); tp.localRotation = rot; tp.localScale = Vector3.one * ConsequenceMeshes.Scale;
            }
            // the snow on the top and the benches until it is brushed off (the bench's after the top)
            if (SupperSnowLies(time) || supperSnow != null && scenes.Contains(supperSnow) && time - supperSnow.t0 < supperSnow.b)
            {
                bool topOn = SupperSnowLies(time);
                if (supperSnowMesh == null || !Mathf.Approximately(supperSnowLen, t.len)) { Free(ref supperSnowMesh); supperSnowMesh = SupperSnowMesh(t.len); supperSnowLen = t.len; }
                if (topOn) { var sp = VPiece(root, material, used++, supperSnowMesh); sp.localPosition = g3(mid, 0f); sp.localRotation = rot; sp.localScale = Vector3.one; }
                else
                {
                    // the top swept, the near bench still white until its sweep
                    var bm = VMeshSupper(1); var sp = VPiece(root, material, used++, bm);
                    int side = SupperTableScenes.NearSide(t, SupperToCam(t));
                    var b = mid + SupperTableScenes.Cross(t) * side * SupperTable.BenchOut;
                    sp.localPosition = g3(b, SupperTableScenes.BenchTop + 0.004f); sp.localRotation = rot; sp.localScale = new Vector3(t.len * 0.9f / 0.3f, 1f, 1f);
                }
            }
            // the stand and the pot: hot (the stew, steam) while the embers glow, cold and empty otherwise
            float glow = SupperEmbers;
            bool hot = glow > 0.5f;
            bool kept = sim.SoupKept(now.day); // #1101 (B98.5): the stew kept going stays warm on the stand's embers, day and night
            if (kept) glow = Mathf.Max(glow, 0.3f);
            supperStandHot ??= SupperStandMesh(true); supperStandCold ??= SupperStandMesh(false);
            var standRot = Quaternion.LookRotation(new Vector3(along.x, 0f, along.y));
            float jolt = SupperPotJolt(time);
            var st = VPiece(root, material, used++, hot || kept ? supperStandHot : supperStandCold);
            st.localPosition = g3(stand, 0f); st.localRotation = standRot; st.localScale = Vector3.one;
            if (jolt > 0f) st.localPosition += Vector3.up * jolt;
            // the embers (or the ash) under it
            supperEmbersMesh ??= SupperEmbersMeshOf(true); supperAshMesh ??= SupperEmbersMeshOf(false);
            var em = VPiece(root, material, used++, glow > 0.02f ? supperEmbersMesh : supperAshMesh);
            em.localPosition = g3(stand, 0f); em.localRotation = standRot;
            em.localScale = glow > 0.02f ? new Vector3(1f, 0.6f + 0.4f * glow + 0.08f * Mathf.Sin(time * 7f) * glow, 1f) * (0.7f + 0.3f * glow) : Vector3.one;
            if ((hot || kept) && time - supperSteamAt > (hot ? 1.6f : 4f))
            {
                supperSteamAt = time;
                HitFx.Puff(PuffKind.Steam, root.TransformPoint(g3(stand, SupperStandPotRim + 0.01f)), Vector3.up, 0.3f);
            }
            // the bowls the kids laid (at their seats on the table top), from the moment each lands to the end of the supper
            bool laidOn = standing && (supperBowlsDay == now.day && Hour < EmbersOut || supperBowls != null);
            if (laidOn)
            {
                float since = supperBowls != null ? time - supperBowls.t0 : float.MaxValue;
                foreach (var (at, seat) in supperLaid)
                {
                    if (since < at) continue;
                    int row = seat / 2, side = (seat & 1) == 0 ? 1 : -1;
                    var b = SupperTableScenes.BowlAt(t, row, side);
                    var bp = VPiece(root, material, used++, VMesh(4));
                    bp.localPosition = g3(new Vector2(b.x, b.z), b.y); bp.localRotation = Quaternion.identity; bp.localScale = Vector3.one;
                }
            }
            // "Long table: show the spot": posts at the table's corners, the stand and the door lane's ends
            if (time < supperShowUntil)
            {
                var cross = SupperTableScenes.Cross(t);
                foreach (int a in new[] { -1, 1 })
                    foreach (int c in new[] { -1, 1 })
                    {
                        var p = mid + along * (a * t.len * 0.5f) + cross * (c * (SupperTable.BenchOut + 0.03f));
                        var pp = VPiece(root, material, used++, VMesh(9)); pp.localPosition = g3(p, 0f); pp.localRotation = Quaternion.identity; pp.localScale = Vector3.one;
                    }
                var spp = VPiece(root, material, used++, VMesh(9)); spp.localPosition = g3(stand, 0.12f); spp.localRotation = Quaternion.identity; spp.localScale = Vector3.one * 1.4f;
                if (sim.Settlement?.ChurchForecourt is { } f)
                {
                    float r = f.yaw * Mathf.Deg2Rad; var fwd = new Vector2(-Mathf.Sin(r), -Mathf.Cos(r));
                    foreach (float k in new[] { -0.5f, 0.5f, 0.9f })
                    {
                        var lp = new Vector2(f.x, f.z) + fwd * (f.d * k);
                        var lpp = VPiece(root, material, used++, VMesh(10)); lpp.localPosition = g3(lp, 0f); lpp.localRotation = Quaternion.identity; lpp.localScale = Vector3.one;
                    }
                }
            }
        }

        /// <summary>The pot's jolt now (box units up) from a ladle call's bangs.</summary>
        float SupperPotJolt(float time)
        {
            foreach (var s in scenes)
            {
                if (s.use != CampUse.SupperCall) continue;
                float u = time - s.t0;
                for (int b = 0; b < SupperTableScenes.Bangs; b++)
                {
                    float d = u - (s.a + b * SupperTableScenes.BangEvery);
                    if (d >= 0f && d < 0.12f) return 0.01f * (1f - d / 0.12f);
                }
            }
            return 0f;
        }

        /// <summary>The pot's rim over the ground, hung under the stand's apex.</summary>
        const float SupperStandPotRim = 0.045f + 0.06f + 0.012f;

        /// <summary>The cooking stand (B93.0): three iron legs 0.2 u high meeting over a ring of five stones, a short chain, and the camp's
        /// stew pot hung under the apex (<paramref name="hot"/>: the stew in it; else empty and dark).</summary>
        static Mesh SupperStandMesh(bool hot)
        {
            var mb = new MeshBuilder(9860 + (hot ? 1 : 0)) { jitter = 0.015f };
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f + 0.3f;
                mb.Ico(new Vector3(Mathf.Cos(a), 0.01f, Mathf.Sin(a)) * 0.065f, 0.021f, new Vector3(1f, 0.7f, 1f), Palette.Rock, 0.2f);
            }
            var iron = new Color(0.16f, 0.15f, 0.15f);
            const float apex = 0.2f;
            for (int i = 0; i < 3; i++)
            {
                float a = i * 2.094f + 0.5f;
                var foot = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 0.095f;
                var top = new Vector3(0f, apex, 0f);
                var dir = top - foot;
                mb.Prism(foot, 0.005f, 0.004f, dir.magnitude, 5, iron, Quaternion.FromToRotation(Vector3.up, dir.normalized));
            }
            mb.Box(new Vector3(0f, (apex + 0.117f) * 0.5f, 0f), new Vector3(0.004f, apex - 0.117f, 0.004f), iron); // the chain to the pot's handle
            mb.Box(new Vector3(0f, 0.117f, 0f), new Vector3(0.11f, 0.004f, 0.004f), iron); // the handle
            MealDirector.AddStewPot(mb, 0.045f, 0.04f, 0.052f, 0.06f, 3651, hot ? null : MealDirector.EmptyStewLook);
            var mesh = mb.ToMesh(hot ? "SupperStand_Hot" : "SupperStand_Cold");
            mesh.hideFlags = HideFlags.DontSave;
            return mesh;
        }

        /// <summary>The embers in the stone ring (glowing orange and red) or the cold ash (grey).</summary>
        static Mesh SupperEmbersMeshOf(bool lit)
        {
            var mb = new MeshBuilder(9862 + (lit ? 1 : 0)) { jitter = 0.01f };
            var cols = lit ? new[] { new Color(1f, 0.45f, 0.08f), new Color(0.95f, 0.22f, 0.05f), new Color(1f, 0.7f, 0.2f) } : new[] { new Color(0.42f, 0.4f, 0.38f), new Color(0.3f, 0.29f, 0.28f), new Color(0.5f, 0.48f, 0.46f) };
            for (int i = 0; i < 7; i++)
            {
                float a = i * 2.39996f, r = 0.012f + 0.006f * (i % 3);
                mb.Ico(new Vector3(Mathf.Cos(a) * r * 1.6f, 0.006f, Mathf.Sin(a) * r * 1.6f), 0.011f, new Vector3(1f, 0.55f, 1f), cols[i % cols.Length], 0.15f);
            }
            if (lit) mb.Box(new Vector3(0f, 0.004f, 0f), new Vector3(0.05f, 0.004f, 0.05f), new Color(0.6f, 0.12f, 0.03f));
            var mesh = mb.ToMesh(lit ? "SupperStand_Embers" : "SupperStand_Ash");
            mesh.hideFlags = HideFlags.DontSave;
            return mesh;
        }

        /// <summary>The snow on the table top and both benches (along local x, the table's length <paramref name="len"/>).</summary>
        static Mesh SupperSnowMesh(float len)
        {
            var mb = new MeshBuilder(9864) { jitter = 0.004f };
            var snow = new Color(0.94f, 0.96f, 1f);
            mb.Box(new Vector3(0f, SupperTableScenes.TableTop + 0.006f, 0f), new Vector3(len * 0.97f, 0.008f, 0.1f * ConsequenceMeshes.Scale * 0.95f), snow);
            foreach (int sz in new[] { -1, 1 })
                mb.Box(new Vector3(0f, SupperTableScenes.BenchTop + 0.004f, sz * SupperTable.BenchOut), new Vector3(len * 0.9f, 0.006f, 0.04f * ConsequenceMeshes.Scale * 0.9f), snow);
            var mesh = mb.ToMesh("SupperTable_Snow");
            mesh.hideFlags = HideFlags.DontSave;
            return mesh;
        }

        /// <summary>Small pieces: 1 a strip of snow on one bench (0.3 long along x).</summary>
        Mesh VMeshSupper(int which)
        {
            int key = 9866_000 + which;
            if (villageMeshes.TryGetValue(key, out var m) && m != null) return m;
            var mb = new MeshBuilder(9866 + which) { jitter = 0.003f };
            mb.Box(Vector3.zero, new Vector3(0.3f, 0.006f, 0.04f * ConsequenceMeshes.Scale * 0.9f), new Color(0.94f, 0.96f, 1f));
            m = mb.ToMesh("SupperTable_BenchSnow"); m.hideFlags = HideFlags.DontSave;
            villageMeshes[key] = m;
            return m;
        }

        /// <summary>"Long table: show the spot" for <paramref name="seconds"/>.</summary>
        public string ShowSupperSpotPublic(float seconds)
        {
            if (!SupperTableNow(out var t)) return VillageEra ? "no room for the long table on this box" : "needs a village";
            supperShowUntil = clock + seconds;
            string[] kinds = { "beside the door lane", "across the forecourt", "on the green's rim", "on the green" };
            return $"the long table {kinds[Mathf.Clamp(t.kind, 0, 3)]}: ({t.x:0.00}, {t.z:0.00}), {t.len:0.00} long, {SupperTable.Boards(sim)} boards; the stand at ({t.standX:0.00}, {t.standZ:0.00})";
        }

        /// <summary>The camera flies to the long table (the cheats').</summary>
        internal static void FlyToSupperTable()
        {
            var cam = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : UnityEngine.Object.FindAnyObjectByType<BoxCamera>();
            if (cam != null) cam.FlyToPlace(LifePlanner.SupperTablePlace);
        }
    }

    public static partial class CampCheats
    {
        static AquariumCiv.Sim.SimCore SupperSim => AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;

        /// <summary>#986 "Village supper at the long table now": tonight's pick is the pot, the hour the light's, the cook lights the embers;
        /// the bowls and the call follow at their hours.</summary>
        public static string SupperTableNow()
        {
            var sim = SupperSim;
            if (sim == null || Camp == null) return "no sim";
            if (sim.State.era == Era.Camp) return "needs a village";
            sim.DebugSupper(SupperPick.Pot);
            PeopleView.DebugSetHour(CampLife.LightFrom + 0.1f);
            CampLife.FlyToSupperTable();
            return "one big pot: " + Do(CampUse.SupperLight);
        }

        /// <summary>#986 "Long table: the call and the bowls now": a pot night at 18.0 h, the kids lay the bowls, the cook calls after the last.</summary>
        public static string SupperCallNow()
        {
            var sim = SupperSim;
            if (sim == null || Camp == null) return "no sim";
            if (sim.State.era == Era.Camp) return "needs a village";
            sim.DebugSupper(SupperPick.Pot);
            PeopleView.DebugSetHour(CampLife.BowlsFrom);
            CampLife.FlyToSupperTable();
            return Camp.ForceSupperEveningPublic();
        }

        /// <summary>#986 "Long table: kids lay the bowls".</summary>
        public static string SupperBowls() { CampLife.FlyToSupperTable(); return Do(CampUse.SupperBowls); }
        /// <summary>#986 "Long table: the old chat" (an afternoon; the table set out for it).</summary>
        public static string SupperOldChat() { PeopleView.DebugSetHour(15f); CampLife.FlyToSupperTable(); return Do(CampUse.SupperOldChat); }
        /// <summary>#986 "Long table: kids under it".</summary>
        public static string SupperUnder() { PeopleView.DebugSetHour(14f); CampLife.FlyToSupperTable(); return Do(CampUse.SupperUnder); }
        /// <summary>#986 "Long table: a rest on the bench".</summary>
        public static string SupperRest() { CampLife.FlyToSupperTable(); return Do(CampUse.SupperRest); }
        /// <summary>#986 "Cooking stand: warm hands": snow, a pot night just eaten, the embers still glowing.</summary>
        public static string SupperWarm()
        {
            var sim = SupperSim; var pv = PeopleView.Find();
            if (sim == null || pv == null || pv.Planner == null) return "no sim";
            if (sim.State.era == Era.Camp) return "needs a village";
            pv.Planner.ForcedWeather = AquariumCiv.Life.Weather.Snow;
            sim.DebugSupper(SupperPick.Pot);
            PeopleView.DebugSetHour(19.5f);
            CampLife.FlyToSupperTable();
            return "snow; " + Do(CampUse.SupperWarm);
        }
        /// <summary>#986 "Long table: snowy pot night, brush it off": a snowy pot evening at 17.4 h, the table set out and white with the
        /// snow that settled on it; the first one there brushes it off before the bowls.</summary>
        public static string SupperSnow()
        {
            var sim = SupperSim; var pv = PeopleView.Find();
            if (sim == null || pv == null || pv.Planner == null) return "no PeopleView";
            if (sim.State.era == Era.Camp) return "needs a village";
            pv.Planner.ForcedWeather = AquariumCiv.Life.Weather.Snow;
            sim.DebugSupper(SupperPick.Pot);
            PeopleView.DebugSetHour(17.4f);
            CampLife.FlyToSupperTable();
            return "snow, a pot night; " + Do(CampUse.SupperSnow);
        }
        /// <summary>#986 "Long table: carry it out" (B83.c's carry-out to the long table's place).</summary>
        public static string SupperCarryOut() { if (Camp == null) return "no PeopleView"; CampLife.FlyToSupperTable(); return Camp.ForceSupperCarryPublic(); }
        /// <summary>#986 "Long table: put it away" (B83.c backwards; set out first when it is in).</summary>
        public static string SupperPutAway() { CampLife.FlyToSupperTable(); return Do(CampUse.SupperTableAway); }
        /// <summary>#986 "Cooking stand: pot drum" (kids, B54.i at the stand).</summary>
        public static string SupperDrum() { CampLife.FlyToSupperTable(); return Do(CampUse.SupperDrum); }
        /// <summary>#986 "Cooking stand: rake the ash".</summary>
        public static string SupperRake() { CampLife.FlyToSupperTable(); return Do(CampUse.SupperRake); }
        /// <summary>#986 "Long table: show the spot": posts at the table's corners and the stand, flowers along the door lane, 30 s.</summary>
        public static string SupperShowSpot() { if (Camp == null) return "no PeopleView"; CampLife.FlyToSupperTable(); return Camp.ShowSupperSpotPublic(30f); }
    }
}
