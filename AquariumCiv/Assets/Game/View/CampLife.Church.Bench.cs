// #861 (owner 2026-12-02, "people use everything"): the church square's benches in use. The furniture is ChurchSquareDress (laid by SimLayout);
// the beats are ChurchScenes.BenchSit / BenchKid (AnimBench clips Tools/AnimBench/clips/861-bench-*). Natural starts (the D rules: free time only):
// the old ones sit after the rest-day lunch (13-13.5 h starts; dress 2: from 11 h lunch at 12 h cut one away), a pair chats on a bench in the late afternoon (1 day in 2), a kid climbs one and walks
// it (daytime, 1 day in 3, not in winter); none in the rain. Cheats: "Church benches: ..." in the #861 block of SliceDebugPanel. View-only.
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public sealed partial class CampLife
    {
        static bool IsChurchBenchUse(CampUse u) => u is CampUse.ChurchBenchSit or CampUse.ChurchBenchChat or CampUse.ChurchBenchKid;
        const int ThingChurchBench = ThingChurch + 1;
        /// <summary>[est] the view hours the old ones' sit may start, after the rest-day lunch (dress 2, the 2026-12-02 shots: a sit from 11 h runs
        /// over an hour of view time, so their meal at 12 h took one away and left the other sitting alone; their afternoon at home is free till 15 h); the pair's chat (before <see cref="LastStart"/>); the share of days
        /// with an evening chat and with a kid on a bench.</summary>
        public const float BenchSitFrom = 13f, BenchSitTo = 13.5f, BenchChatFrom = 16.8f, BenchChatShare = 0.5f, BenchKidShare = 0.34f;
        long benchSitDay = long.MinValue, benchChatDay = long.MinValue, benchKidDay = long.MinValue;
        readonly List<SquareItem> benchTmp = new();

        /// <summary>The church square's benches as drawn now (empty: no church square).</summary>
        List<SquareItem> ChurchBenches()
        {
            benchTmp.Clear();
            if (!ChurchSquareNow(out var sq, out _, out var front)) return benchTmp;
            ChurchSquareDress.Benches(SquareFurniture.Variant, new Vector2(sq.x, sq.z), front, sq.w * 0.5f, sq.d * 0.5f, benchTmp);
            return benchTmp;
        }

        /// <summary>The bench nearest <paramref name="p"/> (the church door for the ones coming out), or one by the day's hash.</summary>
        bool PickBench(Vector2 p, int salt, bool nearest, out SquareItem bench)
        {
            var list = ChurchBenches();
            bench = default;
            if (list.Count == 0) return false;
            if (!nearest) { bench = list[(int)(BeatHash.U01((int)(now.day & 0x7fffffff), salt, 8619) * list.Count) % list.Count]; return true; }
            float best = float.MaxValue;
            foreach (var b in list) { float d = (b.at - p).sqrMagnitude; if (d < best) { best = d; bench = b; } }
            return true;
        }

        bool IsOld(in PersonActivity a) => planner.StageOf(a.who) == LifeStage.Elder;

        // ================================================================== natural starts (StepVillage, after TryChurch)
        bool TryChurchBench(IReadOnlyList<PersonActivity> acts, float time, float h)
        {
            if (ThingBusy(ThingChurchBench) || !ChurchSquareNow(out _, out var door, out _)) return false;
            var weather = planner.WeatherOn(now.day);
            if (weather is Weather.KeeperRain or Weather.Storm or Weather.Snow) return false;
            int day = (int)(now.day & 0x7fffffff);
            if (planner.IsRestDay(now.day) && h >= BenchSitFrom && h < BenchSitTo && benchSitDay != now.day)
            {
                benchSitDay = now.day;
                if (StartBench(CampUse.ChurchBenchSit, acts, time, false, door) == null) return true;
            }
            if (h >= BenchChatFrom && h < LastStart && benchChatDay != now.day)
            {
                benchChatDay = now.day;
                if (BeatHash.U01(day, 861, 8620) < BenchChatShare && StartBench(CampUse.ChurchBenchChat, acts, time, false, door) == null) return true;
            }
            if (h >= 9.5f && h < 16.5f && benchKidDay != now.day && LifeClock.SeasonOf(now.day) != Season.Winter)
            {
                benchKidDay = now.day;
                if (BeatHash.U01(day, 861, 8621) < BenchKidShare && StartBench(CampUse.ChurchBenchKid, acts, time, false, door) == null) return true;
            }
            return false;
        }

        /// <summary>Starts a bench use; null when it started, else why not. <paramref name="force"/> (the cheats): anyone drawn, and grown-ups when no old one is.</summary>
        string StartBench(CampUse use, IReadOnlyList<PersonActivity> acts, float time, bool force, Vector2 door)
        {
            switch (use)
            {
                case CampUse.ChurchBenchSit:
                {
                    var old = VPick(acts, door, a => IsOld(a), 2, force);
                    if (old.Count == 0 && force) old = VPick(acts, door, a => IsGrown(a), 2, true);
                    if (old.Count == 0) return "no old one free by the church";
                    if (!PickBench(door, 0, true, out var bench)) return "no church square bench";
                    var at = new List<Vector2>(); foreach (int k in old) at.Add(At(k).Value);
                    float secs = BeatHash.Range(16f, 26f, (int)(now.day & 0x7fffffff), old[0], 8622);
                    Add(Thing(ChurchScenes.BenchSit(old, at, bench, secs, time, false), ThingChurchBench));
                    return null;
                }
                case CampUse.ChurchBenchChat:
                {
                    if (!PickBench(door, 1, false, out var bench)) return "no church square bench";
                    var two = VPick(acts, bench.at, a => IsGrown(a), 2, force);
                    if (two.Count < 2) return "two grown-ups needed";
                    var at = new List<Vector2> { At(two[0]).Value, At(two[1]).Value };
                    float secs = BeatHash.Range(14f, 22f, (int)(now.day & 0x7fffffff), two[0], 8623);
                    Add(Thing(ChurchScenes.BenchSit(two, at, bench, secs, time, true), ThingChurchBench));
                    return null;
                }
                case CampUse.ChurchBenchKid:
                {
                    if (!PickBench(door, 2, false, out var bench)) return "no church square bench";
                    int kid = VKid(acts, bench.at, force);
                    if (kid == Nobody && force) kid = BusyKid(acts, bench.at); // the cheat: a town's kids are mostly in some camp use by day
                    if (kid == Nobody) return "no kid free";
                    Add(Thing(ChurchScenes.BenchKid(kid, At(kid).Value, bench, time), ThingChurchBench));
                    return null;
                }
            }
            return "not a bench use: " + use;
        }

        /// <summary>The cheat's fallback (2026-12-02 shots: all four kids of seed 7's town were in CrustWait / TentDoorSit at 10 h and 14.5 h, and
        /// "kid climbs" said "no kid free"): the nearest kid in an ordinary camp use (not a cheat's, a story's, a hunt, a tent or a held spot);
        /// <see cref="Add"/> takes them out of it.</summary>
        int BusyKid(IReadOnlyList<PersonActivity> acts, Vector2 near)
        {
            int best = Nobody; float bd = float.MaxValue;
            foreach (var a in acts)
            {
                if (!IsKid(a) || a.hunt != HuntPhase.None || a.tent != TentPhase.None || HeldElsewhere(a) || !(At(a.who.Key) is Vector2 p)) continue;
                if (byKey.TryGetValue(a.who.Key, out var s) && (s == forced || StoryHeld(s))) continue;
                float d = (p - near).sqrMagnitude;
                if (d < bd) { bd = d; best = a.who.Key; }
            }
            return best;
        }

        string ForceChurchBench(CampUse use)
        {
            if (!ChurchSquareNow(out _, out var door, out _)) return "no church square ('Jump: a town box', then 'Church square now')";
            foreach (var s in new List<CampScene>(scenes)) if (s.thing == ThingChurchBench) { foreach (int k in s.keys) byKey.Remove(k); scenes.Remove(s); }
            Index();
            return StartBench(use, pv.Activities, clock, true, door);
        }
    }

    public static partial class CampCheats
    {
        /// <summary>#861 "Church benches: sit now": one or two old ones (else grown-ups) sit on the church square's bench nearest the door, as after the service.</summary>
        public static string ChurchBenchSitNow() => Do(CampUse.ChurchBenchSit);
        /// <summary>#861 "Church benches: chat": a pair sits on a bench and talks in turns, a laugh halfway (the evening use).</summary>
        public static string ChurchBenchChatNow() => Do(CampUse.ChurchBenchChat);
        /// <summary>#861 "Church benches: kid climbs": a kid climbs a bench, walks it arms out, waves from the end and jumps off.</summary>
        public static string ChurchBenchKidNow() => Do(CampUse.ChurchBenchKid);
    }
}
