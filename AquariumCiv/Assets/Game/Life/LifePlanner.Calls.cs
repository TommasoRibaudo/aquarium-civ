using System;
using System.Collections.Generic;
using AquariumCiv.Sim;

namespace AquariumCiv.Life
{
    /// <summary>#1009: the day's shared calls (people-and-narrator §B3). The only times the whole village moves at once, each with a
    /// sign the player sees or hears: the morning bell (the bell-ringer's dawn bell; first light before anyone rings one), the lunch
    /// call (the same bell at noon: no bell, no call, and lunch stays on each person's own time), the supper call
    /// (<see cref="LifePlanner.SupperCallHour"/>, #986) and the big moments. At a call each person finishes what they hold, then goes.</summary>
    public struct DayCalls
    {
        /// <summary>The morning call: the day starts here.</summary>
        public float bell;
        /// <summary>The lunch call's hour, when <see cref="lunchCalled"/>.</summary>
        public float lunch;
        /// <summary>Someone rings the bell this morning (else first light is the sign).</summary>
        public bool bellRung;
        /// <summary>A lunch call today: a bell-ringer, a working day, a village or town.</summary>
        public bool lunchCalled;
        /// <summary>Who rings (a person key), -1 for none.</summary>
        public int ringer;
    }

    /// <summary>#1009: the day's reasons (people-and-narrator §B2), one record per day that the planner, the lines and the narrator all
    /// read, so they can't disagree. The season and the weather are <c>DayInfo.season</c> / <c>weather</c>; this holds the rest.</summary>
    public struct DayReasons
    {
        /// <summary>The store is low for the town's size (<see cref="SimCore.FoodLowPerPerson"/>), or empty.</summary>
        public bool foodLow, hungry;
        /// <summary>Homes with people in them, and those fuller than <see cref="LifePlanner.CrowdedHome"/>.</summary>
        public int households, crowdedHomes;
        /// <summary>Keys of people missing someone: their partner or friend died within <see cref="LifePlanner.MissingMonths"/>.</summary>
        public int[] missing;
        /// <summary>Rival pairs (person keys) who quarrelled yesterday evening: what is left over from yesterday.</summary>
        public (int a, int b)[] quarrelledYesterday;
        public bool Misses(int key) => missing != null && System.Array.IndexOf(missing, key) >= 0;
    }

    public sealed partial class LifePlanner
    {
        /// <summary>A home fuller than this is crowded [est: a couple, three kids].</summary>
        public const int CrowdedHome = 5;
        /// <summary>A loss is missed for about a season (§B5: "the tie becomes 'missed' for about a season").</summary>
        public const int MissingMonths = 3;
        /// <summary>Rivals quarrel on about one evening in three (it was the literal 0.35 in two places).</summary>
        const float QuarrelOdds = 0.35f;

        bool QuarrelDay(Person a, Person b, long day) => R(PairKey(a, b), day, 60) < QuarrelOdds;

        DayReasons ReasonsOf(DayInfo d)
        {
            var r = new DayReasons();
            if (sim != null)
            {
                r.hungry = sim.State.food <= 0.001f;
                r.foodLow = sim.State.food < sim.State.population * SimCore.FoodLowPerPerson;
            }
            var homes = new Dictionary<Place, int>();
            foreach (var p in people)
            {
                if (p.home.IsNone) continue;
                homes.TryGetValue(p.home, out int c);
                homes[p.home] = c + 1;
            }
            r.households = homes.Count;
            foreach (var c in homes.Values) if (c > CrowdedHome) r.crowdedHomes++;
            var missing = new List<int>();
            if (sim != null)
            {
                var lost = new Dictionary<int, long>();
                foreach (var n in sim.State.notables) if (!n.alive && n.diedMonth >= 0) lost[n.id] = n.diedMonth;
                bool Recent(int id) => id >= 0 && lost.TryGetValue(id, out long m) && m <= d.day && d.day - m <= MissingMonths;
                foreach (var p in people) if (p.n != null && (Recent(p.n.partnerId) || Recent(p.n.friendId))) missing.Add(p.key);
            }
            r.missing = missing.ToArray();
            var q = new List<(int, int)>();
            foreach (var p in people)
                if (p.rival != null && p.key < p.rival.key && p.Grown && p.rival.Grown && QuarrelDay(p, p.rival, d.day - 1)) q.Add((p.key, p.rival.key));
            r.quarrelledYesterday = q.ToArray();
            return r;
        }

        /// <summary>Tests and the narrator: the day's reasons.</summary>
        public DayReasons ReasonsOn(long day) { Sync(); EnsureDay(day); return dayInfo.reasons; }

        /// <summary>#1013 (B7): does this person live in a crowded home (more than <see cref="CrowdedHome"/> under one roof)? The same
        /// count as <see cref="DayReasons.crowdedHomes"/>.</summary>
        public bool InCrowdedHome(PersonRef who)
        {
            Sync();
            if (!byKey.TryGetValue(who.Key, out var p) || p.home.IsNone) return false;
            int c = 0;
            foreach (var q in people) if (q.home == p.home) c++;
            return c > CrowdedHome;
        }

        /// <summary>The morning bell: the middle of the bell-ringer's ring (<see cref="ActivityKind.RingBell"/> 5.6-5.9 h, B88).</summary>
        public const float MorningCall = 5.75f;
        /// <summary>People come out over this stretch after the morning call (view hours) [est].</summary>
        public const float ComeOutHours = 0.6f;
        /// <summary>The lunch call's hour, and how far it moves day to day (owner: "about the same time, not exactly") [est].</summary>
        public const float LunchCall = 12f, LunchCallDrift = 0.3f;
        /// <summary>What a person finishes after a call before going (view hours; about 0-8 real seconds at the late morning's pace) [est].</summary>
        public const float FinishHours = 0.5f;
        /// <summary>How long the bell rings for the lunch call (view hours, before the call's hour).</summary>
        public const float NoonRingHours = 0.3f;

        /// <summary>The evening talk (17.6-18.3): reached after this hour, one chats at the edge instead of listening to its end.</summary>
        const float LateToTalk = 17.8f;

        /// <summary>The day's calls, read once into the day's record (<see cref="DayInfo.calls"/>).</summary>
        DayCalls CallsOf(DayInfo d)
        {
            Person ringer = null;
            foreach (var q in people) if (q.role == RoleType.Priest && q.Grown) { ringer = q; break; }
            var c = new DayCalls { bell = ringer != null ? MorningCall : LifeClock.Dawn, ringer = ringer?.key ?? -1, bellRung = ringer != null }; // no bell: first light
            c.lunch = LunchCall + (R(0, d.day, 921) - 0.5f) * LunchCallDrift;
            c.lunchCalled = ringer != null && !d.rest && era != Era.Camp && !CampSpread;
            return c;
        }

        /// <summary>When someone who was busy goes after a call: they finish what is in hand first (their own share of
        /// <see cref="FinishHours"/>, a new one each day), so the move spreads over seconds instead of one.</summary>
        float FinishThenGo(Person p, DayInfo d, float busySince, float call) => Math.Max(busySince, call) + R(p.key, d.day, 922) * FinishHours;

        /// <summary>A kid drops the game quickly at the lunch call (a little after it, their own share); 12 without a call.</summary>
        float KidLunch(Person p, DayInfo d) => d.calls.lunchCalled ? d.calls.lunch + R(p.key, d.day, 923) * FinishHours * 0.4f : 12f;

        /// <summary>The village's eating place: the long table once it stands (#986), else the tavern, else the green.</summary>
        Place EatingPlace => HasSupperTable ? SupperTablePlace : tavernB != null ? PlaceOf(tavernB) : gather;

        /// <summary>#1009 (owner): at the lunch call, people working near the middle eat together at the eating place; further out they eat
        /// the lunch they brought, where they work, with the people working there.</summary>
        Place CalledLunchPlace(Place workSite)
        {
            var eat = EatingPlace;
            if (workSite.IsNone || workSite == eat) return eat;
            return WalkHours(workSite, eat) <= FarLunchHours ? eat : workSite;
        }

        /// <summary>Tests and the narrator: today's calls.</summary>
        public DayCalls CallsOn(long day) { Sync(); EnsureDay(day); return dayInfo.calls; }
    }
}
