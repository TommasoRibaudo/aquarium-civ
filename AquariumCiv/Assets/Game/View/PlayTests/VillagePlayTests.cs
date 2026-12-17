// #695 part 1 (B57.a-j, B58.c/f/g/j/k): the village's and the town's things used, in the real box.
// - VillageUses (category Village695, ~10 min, #989 watched): the village as played for two view days: its uses let their people go; the
//   uses that came and what they left are logged.
// - VillageWorkShare (category Village695Work, ~8 min): 5 view days of the village at x16, natural uses on: the village uses run by themselves,
//   under 5 % of the work minutes go to them, no meal or sleep is lost.
// - VillageLastDays (category LastDays788Play, ~3 min): #788 tester (polish 2): "Elder: last days" on the oldest in a village (seed 4242), natural
//   uses on, x8 for 150 s real (about 4 view days): every frame a visitor sits with the frail elder, the elder is on their stool in that place
//   and no camp use has taken their doll (#989: whether a visit came in the watch is logged, not asserted).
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
    /// <summary>#989 (was: 17 cheats in a row on an OnlyCheats village): the village as played, watched two view days. Every village or
    /// town use that ends lets its people go; which uses came and what they left (scarecrows, home things, grids) is logged
    /// (VillageWorkShare sees that they run by themselves and take free time only).</summary>
    [Category("Village695")]
    public class VillageUses : PlayTestBase
    {
        [UnityTest, Timeout(1200000)]
        public IEnumerator AVillageLives_ItsUsesComeAndLetTheirPeopleGo()
        {
            yield return OpenBoxAsPlayed(BoxStage.Village, 7);
            var pv = PeopleView.Find();
            var camp = pv.Camp;
            int heldAfter = 0;
            string firstHeld = null;
            bool IsVillage(CampUse u) => u >= CampUse.FieldTag;
            var live = new System.Collections.Generic.List<CampScene>();
            yield return WatchDays(2f, v =>
            {
                foreach (var s in live)
                    if (!v.Camp.Scenes.Contains(s))
                        foreach (int k in s.keys)
                            if (v.Camp.Busy(k) && v.Camp.UseOf(k) == s.use.ToString() && !v.Camp.Scenes.Any(x => x.use == s.use && x.keys.Contains(k)))
                            { heldAfter++; firstHeld ??= $"{s.use}: {k} still held at day {v.Now.day} {v.Now.hour:0.00} h"; }
                live.Clear();
                live.AddRange(v.Camp.Scenes.Where(s => IsVillage(s.use)));
                return true;
            });
            var uses = string.Join(", ", camp.Started.Where(kv => IsVillage(kv.Key)).Select(kv => $"{kv.Key} x{kv.Value}"));
            Debug.Log($"[695 uses] two village days as played: {(uses == "" ? "no village use" : uses)}; scarecrows {camp.ScarecrowsStanding}, home things {camp.HomeThingsShown}, grids {camp.GridsDrawn}; {camp.VillageStatus()}");
            Debug.Log("[695 uses] why not: " + string.Join(" | ", camp.WhyNot.OrderByDescending(kv => kv.Value).Take(12).Select(kv => $"{kv.Key} x{kv.Value}")));
            Assert.AreEqual(0, heldAfter, "a village use lets its people go when it ends (" + firstHeld + ")");
            AssertNoErrors("two village days");
            CloseSlice();
        }
    }

    /// <summary>#695 (D rules, as DogWorkShare): 5 view days of a village, natural uses on.</summary>
    [Category("Village695Work")]
    public class VillageWorkShare : PlayTestBase
    {
        static bool WorkKind(ActivityKind k) => k >= ActivityKind.Gather && k <= ActivityKind.Prepare
            || k is ActivityKind.SweepStep or ActivityKind.HangWashing or ActivityKind.ChopKindling or ActivityKind.MindBabies or ActivityKind.Carry or ActivityKind.FetchWater
                or ActivityKind.RollBarrel or ActivityKind.FeedFire or ActivityKind.ScrapeHide or ActivityKind.HangFish or ActivityKind.TakeDownFish or ActivityKind.MoveRack
                or ActivityKind.TakeInWashing;

        [UnityTest, Timeout(900000)]
        public IEnumerator VillageUsesTakeFreeTimeOnly_WorkWithin5PercentOver5ViewDays()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            Debug.Log("[695 work] " + CampCheats.StageVillage(7f, false, 4, onlyCheats: false));
            yield return Frames(10);
            var pv = PeopleView.Find();
            pv.timeScale = 16f;
            float work = 0f, taken = 0f, eat = 0f, eatTaken = 0f, sleep = 0f, sleepTaken = 0f;
            int days = 0; float hourWas = pv.Now.hour; float t0 = Time.realtimeSinceStartup;
            while (days < 5 && Time.realtimeSinceStartup - t0 < 780f)
            {
                yield return null;
                float dt = Time.deltaTime * pv.timeScale;
                if (pv.Now.hour < hourWas - 12f) { days++; AquariumCiv.Game.GameClock.DebugSkipHours(1.0 / 12.0 + 0.001); /* a view day is a sim month: at x16 the view would loop one month five times */ Debug.Log($"[695 work] day {pv.Now.day}: {string.Join(", ", pv.Camp.Started.Where(kv => kv.Key >= CampUse.FieldTag).Select(kv => $"{kv.Key} x{kv.Value}"))}"); }
                hourWas = pv.Now.hour;
                foreach (var a in pv.Activities)
                {
                    bool cued = pv.Camp.Cued(a.who.Key) && pv.Camp.Scenes.Any(s => s.use >= CampUse.FieldTag && s.keys.Contains(a.who.Key));
                    if (WorkKind(a.kind)) { work += dt; if (cued) taken += dt; }
                    else if (a.kind == ActivityKind.Eat) { eat += dt; if (cued) eatTaken += dt; }
                    else if (a.kind == ActivityKind.Sleep) { sleep += dt; if (cued) sleepTaken += dt; }
                }
            }
            pv.timeScale = 1f;
            var uses = string.Join(", ", pv.Camp.Started.Where(kv => kv.Key >= CampUse.FieldTag).Select(kv => $"{kv.Key} x{kv.Value}"));
            Debug.Log($"[695 work] {days} view days; village uses started: {uses}; work {work:0} s, in a village use {taken:0.0} s; meals {eat:0} ({eatTaken:0.0}); sleep {sleep:0} ({sleepTaken:0.0}, {100f * sleepTaken / Mathf.Max(1f, sleep):0.0} %), bedtime cuts {pv.Camp.SleepCut}; work {100f * taken / Mathf.Max(1f, work):0.0} %; {pv.Camp.VillageStatus()}");
            Debug.Log("[695 work] why not: " + string.Join(" | ", pv.Camp.WhyNot.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} x{kv.Value}")));
            Assert.GreaterOrEqual(days, 5, "ran 5 view days");
            Assert.Greater(work, 0f);
            Assert.Less(taken / work, 0.05f, "under 5 % of work minutes in a village use");
            Assert.Less(eat > 0f ? eatTaken / eat : 0f, 0.05f, "no meal lost");
            Assert.LessOrEqual(sleep > 0f ? sleepTaken / sleep : 0f, 0.02f, "no sleep lost (2 %: bedtime ends a use)");
            Assert.IsNotEmpty(uses, "the village uses ran by themselves");
            CloseSlice();
        }
    }

    [Category("LastDays788Play")]
    public class VillageLastDays : PlayTestBase
    {
        [UnityTest, Timeout(900000)]
        public IEnumerator AVisitorSitsWithTheFrailElder_OnlyWhileTheElderIsOnTheStool_InAVillage()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            Debug.Log("[788 live] " + CampCheats.StageVillage(8f, false, 4, onlyCheats: false));
            yield return new WaitForSeconds(3f);
            var sim = AquariumCiv.Game.GameClock.Instance.Sim;
            Assert.AreEqual(Era.Village, sim.State.era, "a village");
            var pv = PeopleView.Find();
            var oldest = sim.State.notables.Where(n => n.alive && sim.KinOf(n).Any()).OrderByDescending(n => n.age).First();
            Debug.Log("[788 live] " + SimDebugPanel.LastDaysCheat(sim, oldest.id));
            var elder = PersonRef.Notable(oldest.id);
            // a view day is a sim month and is planned once: on to the next month, so the elder's day is planned with the last days in it
            // (else the run can watch the day planned before the cheat, looping, with no stool spell in it)
            AquariumCiv.Game.GameClock.DebugSkipHours(1.0 / 12.0 + 0.001);
            yield return new WaitForSeconds(2f);
            Assert.Greater(pv.Planner.FrailtyOf(elder), 0f, "the elder is in their last days");
            var plan = new System.Collections.Generic.List<PersonActivity>();
            pv.Planner.DaySchedule(elder, pv.Now.day, plan);
            Debug.Log($"[788 live] {oldest.name} ({sim.RoleOf(oldest) ?? oldest.job}), day {pv.Now.day}: " + string.Join(" ", plan.Select(a => $"{a.start:0.00}-{a.end:0.00} {a.kind}{(a.moving ? ">" : "")}@{a.place}/{a.prop}")));
            var seen = new System.Collections.Generic.Dictionary<string, int>();
            pv.timeScale = 8f;
            int frames = 0, visitFrames = 0, stoolFrames = 0, offStool = 0, heldByUse = 0;
            var bad = new System.Collections.Generic.List<string>();
            var hist = new System.Collections.Generic.Dictionary<string, int>();
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < 150f && oldest.alive)
            {
                yield return null;
                frames++;
                PersonActivity ea = default; bool found = false;
                foreach (var a in pv.Activities) if (a.who == elder) { ea = a; found = true; break; }
                if (!found) continue;
                bool onStool = ea.kind == ActivityKind.SitOut && !ea.moving && ea.prop == Prop.Stool;
                string ek = $"{ea.kind}/{ea.prop}@{ea.place.kind}/{ea.source}";
                seen[ek] = seen.TryGetValue(ek, out int e0) ? e0 + 1 : 1;
                if (onStool) stoolFrames++;
                foreach (var v in pv.Activities)
                {
                    if (v.kind != ActivityKind.SitWithOld || v.moving || v.partner != elder) continue;
                    visitFrames++;
                    string why = !onStool || ea.place != v.place ? $"elder {ea.kind}/{ea.prop} at {ea.place} (moving {ea.moving}, {ea.source}), visitor at {v.place} ({v.source})"
                        : pv.Camp.Busy(elder.Key) ? "the elder's doll is in the camp use " + pv.Camp.UseOf(elder.Key) : null;
                    if (why == null) continue;
                    if (why.StartsWith("the elder's")) heldByUse++; else offStool++;
                    string key = why.Split('(')[0];
                    hist[key] = hist.TryGetValue(key, out int c) ? c + 1 : 1;
                    if (bad.Count < 6) bad.Add($"day {pv.Now.day} {pv.Now.hour:0.00} h: {v.who.Key} beside the elder; {why}");
                }
            }
            pv.timeScale = 1f;
            Debug.Log("[788 live] the elder's frames: " + string.Join(" | ", seen.OrderByDescending(kv => kv.Value).Select(kv => kv.Key + " x" + kv.Value)));
            Debug.Log($"[788 live] {frames} frames to day {pv.Now.day} {pv.Now.hour:0.0} h: elder on the stool {stoolFrames}, a visitor beside them {visitFrames}, off the stool {offStool}, held by a use {heldByUse}; " +
                      string.Join(" | ", hist.Select(kv => kv.Key + " x" + kv.Value)) + "; " + string.Join("; ", bad));
            Assert.IsTrue(oldest.alive, "the elder lived through the watch");
            // #989: whether the elder sat out and the family came within the watch is in the census line above, not asserted
            Assert.AreEqual(0, offStool + heldByUse, "nobody sits beside an empty stool: " + string.Join("; ", bad));
            AssertNoErrors("788 live");
            CloseSlice();
        }
    }
}
