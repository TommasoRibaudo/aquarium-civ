using System.Collections;
using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #705 (B28): the washing line, through the real cheats ("Laundry now", "Take in the washing"). A home's doer hangs cloths one by one on a cord between
    /// two stakes; the line stays while the cloths dry; then the same hand takes it in and the stakes come out. Shots (1179x2556) go to Temp/agent/705/.
    /// </summary>
    [Category("Laundry")]
    public class LaundryPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.Sim;

        /// <summary>Runs the cheat at <paramref name="hour"/> and checks it plays (#989: a cheat test, nobody's plans wiped): the stakes stand, cloths hang, and the
        /// line comes down clean.</summary>
        IEnumerator Watch(float hour, string tag)
        {
            PeopleView.DebugSetHour(hour);
            yield return Frames(20);
            var pv = PeopleView.Find();
            string said = LaundryCheats.LaundryNow();
            StringAssert.Contains("laundry:", said);
            int maxCloths = 0; bool stakes = false, taking = false, hanging = false;
            float t0 = Time.realtimeSinceStartup; bool shotMid = false, shotFull = false;
            while (Time.realtimeSinceStartup - t0 < 60f)
            {
                yield return null;
                foreach (var a in pv.Activities) { if (a.kind == ActivityKind.HangWashing) hanging = true; if (a.kind == ActivityKind.TakeInWashing) taking = true; }
                if (pv.Washing.StakesUp) stakes = true;
                maxCloths = Mathf.Max(maxCloths, pv.Washing.ClothsShown);
                if (!shotMid && pv.Washing.ClothsShown == 2) { shotMid = true; yield return Shot($"705/{tag}_hanging"); }
                if (!shotFull && maxCloths >= 3 && !HangingNow(pv) && pv.Washing.ClothsShown >= 3) { shotFull = true; yield return Shot($"705/{tag}_hung"); }
                if (taking && pv.Washing.Visible == 0) break;
                if (taking && !shotFull) { shotFull = true; }
            }
            Assert.IsTrue(stakes, "the stakes and the cord stand");
            Debug.Log($"[laundry] {tag}: hanging {hanging}, taking in {taking}, cloths at most {maxCloths}");
            Assert.Greater(maxCloths, 0, "cloths hang on the line");
            Assert.AreEqual(0, pv.Washing.Visible, "the line is gone after the take-in");
        }

        static bool HangingNow(PeopleView pv) { foreach (var a in pv.Activities) if (a.kind == ActivityKind.HangWashing) return true; return false; }

        [UnityTest, Timeout(900000)]
        public IEnumerator TheCheatHangsALineThenTakesItIn_ByDay()
        {
            yield return OpenSlice(seed: 4242);
            Sim.ForceNextEra(); yield return Frames(3);
            Sim.ForceNextEra(); yield return Frames(3);
            yield return WaitAtMost(() => MomentPlayerIdle(), 90f);
            yield return Watch(9f, "day");
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        /// <summary>#1052 (feedback: a camp's cord held ten cloths and more): a camp as played, on a dry summer morning, once its washing is up.
        /// One load on the cord (a big home's five at most), and the shot shows it (Temp/agent/1052/camp_line.png).</summary>
        [UnityTest, Timeout(900000), Explicit("shot, #1052 (the rule itself: LaundryTests.ACampsCordHoldsOneLoad)")]
        public IEnumerator ACampsWashingIsOneLoad_Shot()
        {
            yield return OpenBoxAsPlayed(BoxStage.Camp);
            var pv = PeopleView.Find();
            var planner = pv.Planner;
            planner.ForcedSeason = Season.Summer; planner.ForcedWeather = Weather.Clear;
            bool shot = false;
            for (int i = 0; i < 10 && !shot; i++)
            {
                var lines = planner.LaundryOn(pv.Now.day);
                if (lines.Count == 0) { PeopleView.DebugSkipHours(24f); yield return Frames(5); continue; }
                var first = lines[0];
                PeopleView.DebugSetHour(first.leave + 0.15f);
                yield return Frames(30);
                int onCord = 0;
                foreach (var l in planner.LaundryOn(pv.Now.day))
                    if (l.home == first.home && pv.Now.hour >= l.start && pv.Now.hour < (l.Taken ? l.TakeEnd : l.fadeAt)) onCord += l.cloths;
                Debug.Log($"[laundry] #1052 camp day {pv.Now.day} {pv.Now.hour:0.00}: {onCord} cloths on {first.home}'s cord, {pv.Washing.Visible} lines drawn");
                Assert.LessOrEqual(onCord, Laundry.BigCapacity, "one load on a home's cord");
                yield return Shot("1052/camp_line");
                shot = true;
            }
            Assert.IsTrue(shot, "no washing in ten dry summer days");
            planner.ForcedSeason = null; planner.ForcedWeather = null;
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }

        static bool MomentPlayerIdle() { var src = SimLayoutSource.Find(); return (MomentPlayer.Instance == null || !MomentPlayer.Instance.Playing) && (src == null || (!src.MomentLook && !src.WaveRunning)); }

        [UnityTest, Timeout(900000)]
        public IEnumerator EveryHomesLineStandsClearOfThePaths()
        {
            yield return OpenSlice(seed: 4242);
            for (int i = 0; i < 3; i++) { Sim.ForceNextEra(); yield return Frames(3); yield return WaitAtMost(() => MomentPlayerIdle(), 90f); }
            for (int m = 0; m < 24; m++) Sim.Step();
            PeopleView.DebugSetHour(9f);
            yield return Frames(30);
            var pv = PeopleView.Find();
            int homes = 0;
            foreach (var l in Sim.Settlement.Lots)
            {
                if (l.retired || l.open || l.buildingId <= 0) continue;
                var home = new Place(PlaceKind.Home, l.buildingId);
                if (!pv.TryGetLineAnchor(home, out var an)) continue;
                homes++;
                for (int k = -2; k <= 2; k++)
                {
                    var p = an.centre + an.along * (k * LaundryLines.Pitch);
                    Assert.IsFalse(RackSites.PathAt(Sim, p.x, p.y), $"home {l.buildingId}: the cord crosses a path at {p}");
                }
            }
            Assert.Greater(homes, 0, "some home has a line spot");
            Assert.IsEmpty(errors, string.Join("\n", errors));
        }
    }
}
