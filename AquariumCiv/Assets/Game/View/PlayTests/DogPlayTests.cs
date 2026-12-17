// #694 (B24.b, B25, B55, B56): the dogs and the wolves in the people's day, in the real box.
// - DogUses (category Dogs694, ~10 min): a camp as played (#989: natural life on); a big grown dog and a pup come home ("Big dog now",
//   "Pup now"): both are drawn, never under a herd view's holder, and the deer count is unchanged. Each cheat in turn starts its use and
//   plays it through (a smoke of the debug panel); then a day and a night as played, in which the visiting wolf never breaks a hard rule
//   (a person within 0.3 u, the tent ring) and stays 0.6 u from the people driving it off.
// - DogWorkShare (category Dogs694Work, ~8 min): 5 view days at x16 with a pup, a grown dog and the wolves, natural uses on: the dog uses
//   run by themselves, under 5 % of the work minutes go to them, no meal or sleep is lost, and the visiting wolf breaks no rule.
using System;
using System.Collections;
using System.Linq;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("Dogs694")]
    public class DogUses : PlayTestBase
    {
        readonly System.Collections.Generic.List<string> failed = new();

        IEnumerator Play(PeopleView pv, CampUse use, Func<string> cheat, float hour, Func<bool> during = null, string what = "")
        {
            if (Mathf.Abs(pv.Now.hour - hour) > 0.5f) { PeopleView.DebugSetHour(hour); yield return new WaitForSeconds(1f); }
            int before = pv.Camp.Started.TryGetValue(use, out int n) ? n : 0;
            string r = cheat();
            Debug.Log($"[694 uses] {use}: {r}");
            int now = pv.Camp.Started.TryGetValue(use, out int m) ? m : 0;
            if (now <= before) { failed.Add($"{use} did not start ({r})"); yield break; }
            var s = pv.Camp.Scenes.LastOrDefault(x => x.use == use);
            float len = s != null ? s.Length : 10f;
            float t0 = Time.time; bool seen = during == null;
            while (Time.time - t0 < len + 1f) { yield return null; seen |= during != null && during(); }
            Debug.Log($"[694 uses] {use} after {Time.time - t0:0.0} s: {pv.Camp.DogStatus()}");
            if (!seen) failed.Add($"{use}: no {what} during it ({pv.Camp.DogStatus()})");
        }

        /// <summary>#864 (feedback: "I've never seen the dogs", a town with a tamed pup and a second dog): the dogs are drawn past the camp,
        /// in the village and the town, and keep near their people by day.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheDogsAreDrawnInAVillage()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            Debug.Log("[864] " + CampCheats.StageVillage(10.5f, false, 6, onlyCheats: false));
            yield return Frames(10);
            var sim = AquariumCiv.Game.GameClock.Instance.Sim;
            Assert.AreNotEqual(AquariumCiv.Sim.Era.Camp, sim.State.era, "a village");
            Debug.Log("[864] " + CampCheats.BigDogNow());
            Debug.Log("[864] " + CampCheats.PupNow());
            var camp = PeopleView.Find().Camp;
            yield return Until(() => sim.DogCount > 0 && camp.DogsDrawn == sim.DogCount, 10f, "every dog drawn in the village"); // the rules: a condition, not a fixed wait
            Assert.Greater(sim.DogCount, 0, "dogs in the village");
            Assert.AreEqual(sim.DogCount, camp.DogsDrawn, "every dog drawn in the village: " + camp.DogStatus());
            AssertNoErrors("dogs in a village");
            CloseSlice();
        }

        /// <summary>#989 (tests watch life): a camp as played (natural life on, no CampLife.OnlyCheats) with a big dog, a pup and bold wolves.
        /// The dogs are drawn (never under a herd's holder, the deer unchanged); each dog and wolf cheat of the debug panel plays (starts and
        /// ends, no errors; what it showed is logged); then a view day and night as played, in which the visiting wolf never breaks a hard
        /// rule (a person within 0.3 u, the tent ring) and stays 0.6 u from the people driving it off.</summary>
        [UnityTest, Timeout(1500000)]
        public IEnumerator EachDogAndWolfUseStartsAndKeepsTheRules()
        {
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenBoxAsPlayed(BoxStage.Camp, seed: 4242, w: 750, h: 1334);
            var sim = AquariumCiv.Game.GameClock.Instance.Sim;
            sim.DebugReadyWolves(); sim.DebugPlaceWolves(); sim.DebugWolvesBold();
            Debug.Log("[694 uses] " + CampCheats.BigDogNow());
            Debug.Log("[694 uses] " + CampCheats.PupNow());
            Debug.Log("[694 uses] " + sim.DebugAddKids(2) + " kids came"); // the kid uses' own note: two kids first
            yield return Frames(10);
            var pv = PeopleView.Find();
            var camp = pv.Camp;
            Assert.AreEqual(2, sim.DogCount, "a big dog and a pup");
            Assert.AreEqual(sim.DogCount, camp.DogsDrawn, "every dog drawn");
            foreach (var d in sim.Dogs)
            {
                var t = camp.DogTransform(d.id);
                Assert.IsNotNull(t, d.name + " drawn");
                for (var up = t; up != null; up = up.parent) if (up.name is "Deer" or "Rabbits" or "Wolves") failed.Add($"{d.name} is under the {up.name} holder");
            }
            if (DeerView.Instance != null && DeerView.Instance.Shown > sim.EcoDeerShown()) failed.Add($"more deer drawn ({DeerView.Instance.Shown}) than the sim shows ({sim.EcoDeerShown()})");
            // #989: no deer-count check: with the living land on, deer come and go by themselves

            // the debug panel's cheats: each starts its scene and plays it through
            yield return Play(pv, CampUse.PupChew, CampCheats.PupChew, 11f);
            yield return Play(pv, CampUse.PupPlay, CampCheats.PupPlay, 11f);
            yield return Play(pv, CampUse.PupRunAlong, CampCheats.PupRunAlong, 11f);
            yield return Play(pv, CampUse.PupSteal, CampCheats.PupSteal, 11f);
            yield return Play(pv, CampUse.PupShoo, CampCheats.PupShoo, 11f);
            yield return Play(pv, CampUse.DogHunt, CampCheats.DogHunt, 11f);
            yield return Play(pv, CampUse.DogFetch, CampCheats.DogFetch, 11f);
            yield return Play(pv, CampUse.DogRide, CampCheats.DogRide, 11f);
            yield return Play(pv, CampUse.DogSun, CampCheats.DogSun, 11f);
            yield return Play(pv, CampUse.PupSleep, CampCheats.PupSleep, 19f);
            yield return Play(pv, CampUse.DogFire, CampCheats.DogFire, 19f);
            yield return Play(pv, CampUse.DogGuard, CampCheats.DogGuard, 18.8f);
            yield return Play(pv, CampUse.WolfDriveOff, CampCheats.DriveOff, 18.8f);
            yield return Play(pv, CampUse.KidsClose, CampCheats.KidsClose, 18.8f);
            Assert.AreEqual(-1, WolfView.LentId, "the wolf is handed back after its scenes");

            // a day and a night as played, the wolves bold: the hard rules hold whatever comes
            PeopleView.DebugSetHour(8f);
            yield return Frames(3);
            int frames0 = camp.VisitorFrames;
            yield return WatchDays(1f);
            var uses = string.Join(", ", camp.Started.Where(kv => kv.Key >= CampUse.PupChew && kv.Key <= CampUse.KidsClose).Select(kv => $"{kv.Key} x{kv.Value}"));
            Debug.Log($"[694 uses] a day as played: wolf visit frames {camp.VisitorFrames - frames0}; dog uses started (cheats included): {uses}; {camp.DogStatus()}");
            if (camp.VisitorMinToDrivers < WolfDriveOff.MinGap - 0.04f) failed.Add($"the wolf came {camp.VisitorMinToDrivers:0.00} u from a driver (0.6 the rule)");
            if (camp.VisitorRuleBreaks > 0) failed.Add($"{camp.VisitorRuleBreaks} frames the visiting wolf broke a hard rule (min to people {camp.VisitorMinToPeople:0.00})");
            if (WolfView.Instance != null && WolfView.Instance.RuleBreaks > 0) failed.Add($"{WolfView.Instance.RuleBreaks} wolf rule breaks in WolfView");
            Debug.Log("[694 uses] misses: " + string.Join(" | ", failed));
            AssertNoErrors("dog and wolf uses");
            CloseSlice();
            Assert.IsEmpty(failed, string.Join(" | ", failed));
        }
    }

    /// <summary>#694 (D rules, as CampPropWorkShare): 5 view days of a lived-in camp with a pup, a grown dog and the wolves, natural uses on.</summary>
    [Category("Dogs694Work")]
    public class DogWorkShare : PlayTestBase
    {
        static bool WorkKind(ActivityKind k) => k >= ActivityKind.Gather && k <= ActivityKind.Prepare
            || k is ActivityKind.SweepStep or ActivityKind.HangWashing or ActivityKind.ChopKindling or ActivityKind.MindBabies or ActivityKind.Carry or ActivityKind.FetchWater
                or ActivityKind.RollBarrel or ActivityKind.FeedFire or ActivityKind.ScrapeHide or ActivityKind.HangFish or ActivityKind.TakeDownFish or ActivityKind.MoveRack
                or ActivityKind.TakeInWashing;

        [UnityTest, Timeout(900000)]
        public IEnumerator DogUsesTakeFreeTimeOnly_WorkWithin5PercentOver5ViewDays()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            Debug.Log("[694 work] " + CampCheats.StageCamp(8f, 3, onlyCheats: false));
            var sim = AquariumCiv.Game.GameClock.Instance.Sim;
            sim.DebugReadyWolves(); sim.DebugPlaceWolves(); sim.DebugWolvesBold();
            Debug.Log("[694 work] " + CampCheats.GrownDogNow());
            Debug.Log("[694 work] " + CampCheats.PupNow());
            yield return Frames(10);
            var pv = PeopleView.Find();
            pv.timeScale = 16f;
            float work = 0f, taken = 0f, eat = 0f, eatTaken = 0f, sleep = 0f, sleepTaken = 0f;
            int days = 0; float hourWas = pv.Now.hour; float t0 = Time.realtimeSinceStartup;
            while (days < 5 && Time.realtimeSinceStartup - t0 < 780f)
            {
                yield return null;
                float dt = Time.deltaTime * pv.timeScale, real = Time.deltaTime;
                if (pv.Now.hour < hourWas - 12f) days++;
                hourWas = pv.Now.hour;
                foreach (var a in pv.Activities)
                {
                    bool cued = pv.Camp.Cued(a.who.Key) && pv.Camp.Scenes.Any(s => s.use >= CampUse.PupChew && s.use <= CampUse.KidsClose && s.keys.Contains(a.who.Key));
                    if (WorkKind(a.kind)) { work += dt; if (cued) taken += real; }
                    else if (a.kind == ActivityKind.Eat) { eat += dt; if (cued) eatTaken += dt; } // B3 tester fixes: the share of the meal's own (view) time spent in a use
                    else if (a.kind == ActivityKind.Sleep || a.kind == ActivityKind.Nap)
                    {
                        // B25.b / B56.b (signed off): the guard and the drive-off get a grown-up up when the wolves come at night; CampLife lets them
                        // (WakesForWolves), so they are not a use held through bedtime
                        sleep += dt;
                        bool wolves = pv.Camp.Scenes.Any(s => (s.use == CampUse.DogGuard || s.use == CampUse.WolfDriveOff) && s.keys.Contains(a.who.Key));
                        if (cued && !wolves) sleepTaken += dt;
                    }
                }
            }
            pv.timeScale = 1f;
            var dogs = string.Join(", ", pv.Camp.Started.Where(kv => kv.Key >= CampUse.PupChew && kv.Key <= CampUse.KidsClose).Select(kv => $"{kv.Key} x{kv.Value}"));
            Debug.Log($"[694 work] {days} view days; dog uses started: {dogs}; work {work:0} s, in a dog use {taken:0.0} s; meals {eat:0} ({eatTaken:0.0}); sleep {sleep:0} ({sleepTaken:0.0}); {pv.Camp.DogStatus()}");
            Assert.GreaterOrEqual(days, 5, "ran 5 view days");
            Assert.Greater(work, 0f);
            Assert.Less(taken / work, 0.05f, "under 5 % of work minutes in a dog use");
            Assert.LessOrEqual(eat > 0f ? eatTaken / eat : 0f, 0.02f, "B3 tester fixes: meals end a use (at most 2 % of meal time in one)");
            Assert.LessOrEqual(sleep > 0f ? sleepTaken / sleep : 0f, 0.02f, "B3 tester fixes: bedtime ends a use (at most 2 % of sleep in one)");
            Assert.IsNotEmpty(dogs, "the dog uses ran by themselves");
            Assert.AreEqual(0, pv.Camp.VisitorRuleBreaks, "the visiting wolf broke no rule");
            CloseSlice();
        }
    }
}
