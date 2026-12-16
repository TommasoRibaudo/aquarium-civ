// S-ritual (B72-B77) in the real scene:
// - RitualScenes (category Ritual721): one case per debug-panel cheat (#989): each ritual's cheat plays its own staged plan (not the
//   festival's stand-in) and ends; the spring empty basket's run, the boat's two uses and the picked teller (slow, short) start and end.
// - RitualWorkShare (category RitualWork, ~8 min): 5 view days from late summer at x16 with the rituals kept and the boat by the fire,
//   natural uses on: under 5 % of the work minutes go to the rituals and the boat, no meal or sleep is lost.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#989: each ritual / boat / teller cheat of the debug panel plays and ends, one case at a time, in a camp where natural life
    /// runs (no OnlyCheats, no added grown-ups, the evening talk as in play). Only "the cheat plays" is asserted; the beats themselves are
    /// signed off in AnimLab, and what life does around them is logged.</summary>
    [Category("Ritual721")]
    public class RitualScenes : PlayTestBase
    {
        IEnumerator Ritual(PeopleView pv, string ritual, Func<string> cheat, string what)
        {
            StagedMoments.StopAll();
            yield return Frames(30);
            if (pv.Now.hour < 8f || pv.Now.hour > 11.5f) { PeopleView.DebugSetHour(9f); yield return Frames(30); }
            string r = cheat();
            Debug.Log($"[ritual] {what}: {r}");
            var sc = StagedMoments.LastScene;
            Assert.IsNotNull(sc, $"{what}: the cheat staged a scene ({r})");
            Assert.AreEqual(MomentKind.Ritual, sc.kind, $"{what}: a ritual is staged ({r})");
            Assert.AreEqual(ritual, sc.plan.RitualStaged, $"{what}: its own plan, not the festival's stand-in ({MomentStagePlan.LastWhyNot})");
            yield return Until(() => StagedMoments.Playing == 0, sc.plan.Duration + 30f, $"{what} ends");
            Debug.Log($"[ritual] {what} over; {StagedMoments.DebugStatus()}");
        }

        IEnumerator Use(PeopleView pv, CampUse use, Func<string> cheat, float hour)
        {
            if (Mathf.Abs(pv.Now.hour - hour) > 0.5f) { PeopleView.DebugSetHour(hour); yield return Frames(30); }
            int before = pv.Camp.Started.TryGetValue(use, out int n) ? n : 0;
            string r = cheat();
            Debug.Log($"[ritual] {use}: {r}");
            int now = pv.Camp.Started.TryGetValue(use, out int m) ? m : 0;
            Assert.Greater(now, before, $"{use} started ({r})");
            var s = pv.Camp.Scenes.LastOrDefault(x => x.use == use);
            if (s != null) yield return Until(() => !pv.Camp.Scenes.Contains(s), s.Length + 30f, $"{use} ends");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheCheatPlaysAndEnds([Values("berrying", "woodpile", "feast", "offering", "offering-empty", "boat-sort", "boat-house", "teller-slow", "teller-short")] string which)
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            Debug.Log("[ritual] " + CampCheats.StageCamp(9f, 4, onlyCheats: false));
            Debug.Log("[ritual] " + ConsequenceCheats.PlaceEvery());
            Debug.Log("[ritual] " + EcoDebug.AddBushes(6));
            Debug.Log("[ritual] " + CampCheats.GrowTree());
            if (which == "boat-house") Debug.Log("[ritual] " + AquariumCiv.Game.GameClock.Instance.Sim.DebugAddKids(2) + " kids came"); // the cheat's own note: two kids first
            yield return Frames(60);
            var pv = PeopleView.Find();
            switch (which)
            {
                case "berrying": yield return Ritual(pv, RitualKind.Berrying, () => StagedMoments.DebugPlayRitualNow(RitualKind.Berrying), "berrying"); break;
                case "woodpile": yield return Ritual(pv, RitualKind.Woodpile, StagedMoments.DebugLogLineDrop, "the log line (a log dropped)"); break;
                case "feast": yield return Ritual(pv, RitualKind.Feast, StagedMoments.DebugFeastBoard, "the long table (a board added)"); break;
                case "offering": yield return Ritual(pv, RitualKind.Offering, () => StagedMoments.DebugPlayRitualNow(RitualKind.Offering), "the offering to the Keeper's tree"); break;
                case "offering-empty": yield return Use(pv, CampUse.OfferingEmpty, StagedMoments.DebugOfferingEmpty, pv.Now.hour); break; // B75.b: the spring line, the empty basket
                case "boat-sort": yield return Use(pv, CampUse.BoatSort, CampCheats.BoatSort, 11f); break; // B77
                case "boat-house": yield return Use(pv, CampUse.BoatHouse, CampCheats.BoatHouse, 11f); break;
                default: // B76: the picked teller, slow or short
                {
                    // a tent the morning's staging started is raised first: the cheat's jump to the evening would carry it, and its builders, into the story
                    float ts = pv.timeScale; pv.timeScale = 16f;
                    yield return Until(() => CampView.Instance == null || CampView.Instance.RaisingsActive == 0, 120f, "the morning's tent stands");
                    pv.timeScale = ts;
                    int manner = which == "teller-slow" ? 0 : 1;
                    Debug.Log("[ritual] " + SliceDebugPanel.DebugStoryTonight(manner));
                    float until = (manner == 0 ? LifePlanner.TellSlowUntil : LifePlanner.TellShortUntil) - 0.05f;
                    bool told = false; int frames = 0, telling = 0;
                    var drewAs = new Dictionary<DollStyle, int>();
                    var seq = new List<DollStyle>();
                    float t0 = Time.realtimeSinceStartup;
                    while (Time.realtimeSinceStartup - t0 < 120f && pv.Now.hour < until)
                    {
                        var drawn = pv.Camp.TellerNow >= 0 ? pv.StyleOf(pv.Camp.TellerNow) : DollStyle.Stand;
                        if (pv.Camp.TellerNow >= 0)
                        {
                            told = true; frames++;
                            var drew = drawn;
                            seq.Add(drew);
                            if (drew == DollStyle.Tell) telling++;
                            drewAs[drew] = drewAs.TryGetValue(drew, out int n) ? n + 1 : 1;
                        }
                        yield return null;
                    }
                    // #1012: from a seat across the fire the teller first walks over to the telling spot: the share counts from there
                    int s0 = 0, firstWalk = seq.IndexOf(DollStyle.Walk);
                    if (firstWalk >= 0 && firstWalk < 10) { s0 = firstWalk; while (s0 < seq.Count && seq[s0] == DollStyle.Walk) s0++; }
                    int counted = seq.Count - s0, tellingThere = seq.Skip(s0).Count(x => x == DollStyle.Tell);
                    float share = counted > 0 ? tellingThere / (float)counted : 0f;
                    Debug.Log($"[ritual] {which}: {pv.Camp.TellerStatus()} drawn telling {share:P0} of {frames} frames ({string.Join(", ", drewAs.Select(kv => kv.Key + " " + kv.Value))})");
                    Assert.IsTrue(told, $"{which}: the cheat's teller told it");
                    // #993: the share of the telling, not the last frame: a passer-by's nudge (a step aside, drawn as a walk) on the last frame failed it
                    Assert.GreaterOrEqual(share, 0.8f, $"{which}: the teller is drawn telling through the story");
                    break;
                }
            }
            CloseSlice();
        }
    }

    /// <summary>S-ritual (D rules, as VillageWorkShare): 5 view days through the ritual months, the rituals kept, the boat by the fire.</summary>
    [Category("RitualWork")]
    public class RitualWorkShare : PlayTestBase
    {
        static bool WorkKind(ActivityKind k) => k >= ActivityKind.Gather && k <= ActivityKind.Prepare
            || k is ActivityKind.SweepStep or ActivityKind.HangWashing or ActivityKind.ChopKindling or ActivityKind.MindBabies or ActivityKind.Carry or ActivityKind.FetchWater
                or ActivityKind.RollBarrel or ActivityKind.FeedFire or ActivityKind.ScrapeHide or ActivityKind.HangFish or ActivityKind.TakeDownFish or ActivityKind.MoveRack
                or ActivityKind.TakeInWashing;

        [UnityTest, Timeout(900000)]
        public IEnumerator RitualsAndTheBoat_TakeFreeTimeOnly_WorkWithin5PercentOver5ViewDays()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            Debug.Log("[ritual work] " + CampCheats.StageCamp(7f, 4, onlyCheats: false));
            Debug.Log("[ritual work] " + ConsequenceCheats.PlaceEvery());
            Debug.Log("[ritual work] " + EcoDebug.AddBushes(6));
            var sim = AquariumCiv.Game.GameClock.Instance.Sim;
            // keep one of each pair (berrying, the feast) and the offering's pair partner off; start in calendar month 7
            foreach (var k in new[] { RitualKind.Berrying, RitualKind.Feast }) if (!sim.State.customs.Contains(RitualKind.CustomOf(k))) sim.State.customs.Add(RitualKind.CustomOf(k));
            for (int i = 0; i < 12 && sim.CalendarMonth != 7; i++) AquariumCiv.Game.GameClock.DebugSkipHours(1.0 / 12.0 + 0.001);
            if (AquariumCiv.Game.GameClock.Instance != null) AquariumCiv.Game.GameClock.Instance.config.moments = true;
            yield return Frames(10);
            var pv = PeopleView.Find();
            pv.timeScale = 16f;
            float work = 0f, taken = 0f, takenRitual = 0f, eat = 0f, eatTaken = 0f, sleep = 0f, sleepTaken = 0f;
            int days = 0, rituals = 0; float hourWas = pv.Now.hour; float t0 = Time.realtimeSinceStartup;
            bool InRitual(int key) => StagedMoments.PlayingRitual(sim, out var sc, out float s) && sc.plan.StepAt(key, s, out _, out _);
            bool InUse(int key) => pv.Camp.Cued(key) && pv.Camp.Scenes.Any(x => x.use >= CampUse.OfferingEmpty && x.keys.Contains(key));
            bool wasRitual = false; long playedDay = -1;
            while (days < 5 && Time.realtimeSinceStartup - t0 < 780f)
            {
                yield return null;
                float dt = Time.deltaTime * pv.timeScale;
                if (pv.Now.hour < hourWas - 12f) { days++; AquariumCiv.Game.GameClock.DebugSkipHours(1.0 / 12.0 + 0.001); Debug.Log($"[ritual work] day {pv.Now.day} (month {sim.CalendarMonth}): rituals {rituals}, {string.Join(", ", pv.Camp.Started.Where(kv => kv.Key >= CampUse.OfferingEmpty).Select(kv => $"{kv.Key} x{kv.Value}"))}"); }
                hourWas = pv.Now.hour;
                // the month's ritual, played at 10:00 as the Keeper would watch it (the sim queues it only for a watching Keeper)
                int cal = sim.CalendarMonth;
                string want = cal == 8 ? RitualKind.Berrying : cal == 9 ? RitualKind.Feast : cal == 10 ? RitualKind.Woodpile : null;
                if (want != null && pv.Now.hour >= 10f && pv.Now.hour < 11f && playedDay != pv.Now.day && StagedMoments.Playing == 0)
                { playedDay = pv.Now.day; pv.timeScale = 1f; Debug.Log("[ritual work] " + StagedMoments.DebugPlayRitualNow(want)); }
                if (pv.timeScale < 16f && StagedMoments.Playing == 0 && playedDay == pv.Now.day) pv.timeScale = 16f;
                bool r = StagedMoments.PlayingRitual(sim, out _, out _);
                if (r && !wasRitual) rituals++;
                wasRitual = r;
                foreach (var a in pv.Activities)
                {
                    bool inRitual = InRitual(a.who.Key), cued = inRitual || InUse(a.who.Key);
                    if (WorkKind(a.kind)) { work += dt; if (inRitual) takenRitual += dt; else if (cued) taken += dt; }
                    else if (a.kind == ActivityKind.Eat) { eat += dt; if (cued) eatTaken += dt; }
                    else if (a.kind == ActivityKind.Sleep) { sleep += dt; if (cued) sleepTaken += dt; }
                }
            }
            pv.timeScale = 1f;
            var uses = string.Join(", ", pv.Camp.Started.Where(kv => kv.Key >= CampUse.OfferingEmpty).Select(kv => $"{kv.Key} x{kv.Value}"));
            float yearWork = work * 12f / Mathf.Max(1, days); // a view day is a sim month: the year's three rituals against a year's work
            Debug.Log($"[ritual work] {days} view days; rituals staged {rituals}; uses {uses}; work {work:0} s, in a boat or basket use {taken:0.0} s ({100f * taken / Mathf.Max(1f, work):0.0} %), in the year's rituals {takenRitual:0.0} s ({100f * takenRitual / Mathf.Max(1f, yearWork):0.0} % of a year's work); meals {eat:0} ({eatTaken:0.0}); sleep {sleep:0} ({sleepTaken:0.0})");
            Assert.GreaterOrEqual(days, 5, "ran 5 view days");
            Assert.Greater(work, 0f);
            Assert.GreaterOrEqual(rituals, 2, "the month's rituals played");
            Assert.Less(taken / work, 0.05f, "under 5 % of work minutes in a boat or basket use");
            Assert.Less(takenRitual / yearWork, 0.05f, "the year's rituals take under 5 % of a year's work minutes (they come once a year each)");
            Assert.Less(eat > 0f ? eatTaken / eat : 0f, 0.05f, "no meal lost");
            Assert.LessOrEqual(sleep > 0f ? sleepTaken / sleep : 0f, 0.02f, "no sleep lost");
            CloseSlice();
        }
    }
}
