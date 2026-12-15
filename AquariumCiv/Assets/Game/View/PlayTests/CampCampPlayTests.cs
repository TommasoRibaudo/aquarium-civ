// #692 part 5 (B40-B53): the rest of the camp in the real box.
// - CampCampUses.EachUseStartsAndLeavesItsMark (category CampCamp, ~6 min): the debug panel's camp cheats, one after another in a lived-in
//   camp (the land ready, fish and hides on the racks, puddles): each starts and its scene ends with no console error (#989: a cheat test
//   checks only that its cheat plays; what a use leaves, a toy on a tent, a crown, a dam, is logged). The houses-only uses never play in tents.
// - CampCampUses.ACampLivesADay (#989): a camp as played, one view day, nothing forced: the work and the meals happen, no error; the uses that
//   came up by themselves are logged.
using System;
using System.Collections;
using System.Linq;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("CampCamp")]
    public class CampCampUses : PlayTestBase
    {
        readonly System.Collections.Generic.List<string> failed = new();

        /// <summary>Starts the use (a second press when the first set its thing up), waits for its scene to end, and records a cheat that did not
        /// start or a scene that never ended (the test fails at the end with every miss listed). <paramref name="left"/> is logged only (#989).</summary>
        IEnumerator Play(PeopleView pv, CampUse use, Func<string> cheat, Func<bool> left, string what, bool retry = true)
        {
            // the run takes ~10 min: keep the view in the day, or the camp goes to bed (people in tents can't be cast, a crown comes off at night)
            if (pv.Now.hour < 9f || pv.Now.hour > 15.5f) { PeopleView.DebugSetHour(11f); yield return Frames(30); }
            int before = pv.Camp.Started.TryGetValue(use, out int n) ? n : 0;
            string r = cheat();
            Debug.Log($"[692p5 uses] {use}: {r}");
            int after = pv.Camp.Started.TryGetValue(use, out int m) ? m : 0;
            if (after == before && retry)
            {   // the cheat set its thing up first (the rack, the hides, puddles): once more
                yield return Frames(60);
                r = cheat();
                Debug.Log($"[692p5 uses] {use} (again): {r}");
                after = pv.Camp.Started.TryGetValue(use, out m) ? m : 0;
            }
            if (after <= before) { failed.Add($"{use} did not start ({r})"); yield break; }
            var s = pv.Camp.Scenes.LastOrDefault(x => x.use == use);
            float len = s != null ? s.Length : 10f;
            float t0 = Time.time; bool done = false;
            while (Time.time - t0 < len + 15f && (s == null ? Time.time - t0 < len + 1f : pv.Camp.Scenes.Contains(s))) { yield return null; done |= left != null && left(); }
            Debug.Log($"[692p5 uses] {use} after {Time.time - t0:0.0} s{(left != null ? $", {what}: {done}" : "")}: {pv.Camp.CampMarks()}");
            if (s != null && pv.Camp.Scenes.Contains(s)) failed.Add($"{use}: the scene never ended ({len:0} s long)");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator EachUseStartsAndLeavesItsMark()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(750, 1334, seed: 4242);
            Debug.Log("[692p5 uses] " + CampCheats.StageCamp(10f, 3));
            yield return new WaitForSeconds(2f);
            Debug.Log("[692p5 uses] " + CampCheats.LandReady());
            yield return new WaitForSeconds(3f);
            Debug.Log("[692p5 uses] " + CampCheats.LandReady());
            Debug.Log("[692p5 uses] " + CampCheats.FishStay()); // the fish stay ("Fish on the rack" sends someone to take them down: SneakFish then found it empty)
            Debug.Log("[692p5 uses] " + EcoDebug.ShowRack(3));
            yield return new WaitForSeconds(2f);
            var pv = PeopleView.Find();
            var camp = pv.Camp;
            yield return Play(pv, CampUse.TentToy, CampCheats.TentToy, () => camp.TentThingsNow > 0, "a toy on a tent's pole");
            yield return Play(pv, CampUse.TentPeek, CampCheats.TentPeek, null, "");
            // #692 p5 notes: the lantern round and the doorway sit are houses-only: never in the tent phase, not even by the cheat
            foreach (var (use, cheat) in new (CampUse, Func<string>)[] { (CampUse.LightLanterns, CampCheats.LightLanterns), (CampUse.TentDoorSit, CampCheats.TentDoorSit) })
            {
                int n0 = camp.Started.TryGetValue(use, out int a0) ? a0 : 0;
                string why = cheat();
                Debug.Log($"[692p5 uses] {use} (houses only): {why}");
                if ((camp.Started.TryGetValue(use, out int a1) ? a1 : 0) != n0) failed.Add($"{use} played in the tent phase");
            }
            if (camp.LitNow > 0) failed.Add("a lantern lit in the camp");
            yield return Play(pv, CampUse.ChaseMoths, CampCheats.ChaseMoths, null, ""); // at the fire now
            yield return Play(pv, CampUse.CountStash, CampCheats.CountStash, null, "");
            yield return Play(pv, CampUse.SnackSneak, CampCheats.SnackSneak, null, "");
            yield return Play(pv, CampUse.BerryWipe, CampCheats.BerryKid, null, "");
            Debug.Log("[692p5 uses] " + CampCheats.HangMeat());
            if (camp.StripsNow <= 0) failed.Add("no meat strips on the rack");
            yield return Play(pv, CampUse.TendRacks, CampCheats.TendRacks, null, "", true);
            yield return Play(pv, CampUse.CountFish, CampCheats.CountFish, null, "", true);
            yield return Play(pv, CampUse.SneakFish, CampCheats.SneakFish, null, "", true);
            yield return Play(pv, CampUse.DuckUnderHides, CampCheats.DuckUnderHides, null, "", true);
            yield return Play(pv, CampUse.ClimbTree, CampCheats.ClimbTree, null, "");
            yield return Play(pv, CampUse.TreeNap, CampCheats.TreeNap, null, "");
            yield return Play(pv, CampUse.TrunkLean, CampCheats.TrunkLean, null, "");
            yield return Play(pv, CampUse.HangSwing, CampCheats.HangSwing, () => camp.SwingHung, "the swing hung");
            yield return Play(pv, CampUse.Swing, CampCheats.Swing, null, "");
            yield return Play(pv, CampUse.Crown, CampCheats.Crown, () => camp.Worn5Now > 0, "a crown worn");
            yield return Play(pv, CampUse.PullWeed, CampCheats.PullWeed, null, "");
            yield return Play(pv, CampUse.StoneGift, CampCheats.StoneGift, () => camp.GiftsNow > 0, "a gift at the stone");
            yield return Play(pv, CampUse.PathChat, CampCheats.PathChat, null, "");
            yield return Play(pv, CampUse.PathRace, CampCheats.PathRace, null, "");
            yield return Play(pv, CampUse.HillDusk, CampCheats.HillDusk, null, "");
            yield return Play(pv, CampUse.HillRoll, CampCheats.HillRoll, null, "");
            yield return Play(pv, CampUse.FollowStream, CampCheats.FollowStream, null, "");
            yield return Play(pv, CampUse.BuildDam, CampCheats.BuildDam, () => camp.DamStonesNow >= 5, "five dam stones");
            Debug.Log("[692p5 uses] " + EcoDebug.PuddlesNow());
            yield return new WaitForSeconds(2f);
            yield return Play(pv, CampUse.PuddleLook, CampCheats.PuddleLook, null, "", true);
            yield return Play(pv, CampUse.PuddleRace, CampCheats.PuddleRace, null, "", true);
            Debug.Log("[692p5 uses] " + CampCheats.PondReady());
            yield return new WaitForSeconds(4f);
            yield return Play(pv, CampUse.SkipStones, CampCheats.SkipStones, null, "");
            yield return Play(pv, CampUse.LeafBoat, CampCheats.LeafBoat, () => camp.BoatsNow > 0, "a leaf boat on the water");
            yield return Play(pv, CampUse.FeetInWater, CampCheats.FeetInWater, null, "");
            yield return Play(pv, CampUse.CutReeds, CampCheats.CutReeds, null, "");
            yield return Play(pv, CampUse.ReedWhistle, CampCheats.ReedWhistle, null, "");
            yield return Play(pv, CampUse.HouseCampBand, CampCheats.PlayRoofing, () => camp.UpgradesCompleted > 0, "the tent's painted band done", false); // #897 R.c
            // last: placing the thicket and the rabbits starts their arrival, which holds everyone for a while
            Debug.Log("[692p5 uses] " + CampCheats.ThicketReady());
            yield return new WaitForSeconds(3f);
            yield return Play(pv, CampUse.ThicketPeek, CampCheats.ThicketPeek, null, "");
            Debug.Log("[692p5 uses] misses: " + string.Join(" | ", failed));
            CloseSlice();
            Assert.IsEmpty(failed, string.Join(" | ", failed));
            AssertNoErrors("the camp cheats");
        }

        static bool WorkKind(ActivityKind k) => k >= ActivityKind.Gather && k <= ActivityKind.Prepare
            || k is ActivityKind.SweepStep or ActivityKind.HangWashing or ActivityKind.ChopKindling or ActivityKind.MindBabies or ActivityKind.Carry or ActivityKind.FetchWater
                or ActivityKind.FeedFire or ActivityKind.ScrapeHide or ActivityKind.HangFish or ActivityKind.TakeDownFish;

        /// <summary>#989: the camp as played (living land, natural life), the land and the pond ready, one view day with nothing forced. A
        /// player sees the work and the meals happen and nothing break; which uses came up is logged (a census), not asserted.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator ACampLivesADay()
        {
            yield return OpenBoxAsPlayed(BoxStage.Camp, 4242, 750, 1334);
            Debug.Log("[camp day] " + CampCheats.LandReady());
            Debug.Log("[camp day] " + CampCheats.PondReady());
            yield return Frames(30);
            float work = 0f, eat = 0f;
            yield return WatchDays(1f, pv =>
            {
                foreach (var a in pv.Activities)
                    if (WorkKind(a.kind)) work += Time.deltaTime;
                    else if (a.kind == ActivityKind.Eat) eat += Time.deltaTime;
                return true;
            });
            var pv2 = PeopleView.Find();
            Debug.Log($"[camp day] {pv2.Activities.Count} people, view {pv2.Now}; person-seconds at work {work:0}, eating {eat:0}; uses: "
                + string.Join(", ", pv2.Camp.Started.OrderBy(k => k.Key).Select(k => k.Key + " x" + k.Value)));
            CloseSlice();
            Assert.Greater(work, 0f, "the camp's work got done (somebody worked)");
            Assert.Greater(eat, 0f, "the camp ate");
            AssertNoErrors("a camp's day");
        }
    }
}
