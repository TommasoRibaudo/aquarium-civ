using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// The people at the glass in the real Slice scene at a portrait phone size: the kids at the window in stage 2 (watched over a
    /// lived day, #989); a tap on the
    /// glass in the town is a knock (nobody knocks back: LifeGlassTests) (#718: the Lens and the tap-back are gone). Screenshots go to Temp/agent. Run alone
    /// (one InputTestFixture class per run); it backs up and restores the slice's save file.
    /// </summary>
    [Category("GlassPlay")]
    public class GlassPlayTests : PlayTestBase
    {
        IEnumerator Open(int w = 1179, int h = 2556, int seed = 0) => OpenSlice(w, h, seed);
        void Close() => CloseSlice();

        static void EnsureScholar(SimCore sim)
        {
            if (sim.Scholars.Count > 0) return;
            var n = sim.State.notables.Where(x => x.alive && x.age >= SimCore.AdultAge && x.age < 55f).OrderBy(x => x.id).FirstOrDefault();
            if (n != null) n.trait = "the clever";
        }

        /// <summary>Fly the camera to a place the planner knows, close in.</summary>
        static IEnumerator Look(Place place, float zoom = 0.3f)
        {
            var cam = Camera.main.GetComponent<BoxCamera>();
            cam.FlyToPlace(place, zoom, 0.4f);
            yield return new WaitForSecondsRealtime(0.7f);
        }

        // #888: EachRelicMomentPlaysAndGivesItsCastBackToTheirDay is gone (its plan side is LifeGlassTests.EachRelicMomentPlays, EditMode).
        // #989: BigRelicsAndARelicMomentNudgesTheCamera is gone too: the relic events are out of the game (decisions 2026-11-07 and
        // 2026-11-10; the Left Sandal is removed).

        /// <summary>#989 (tests watch life): a village at belief stage 2 lives a view day as played, nothing forced. Whoever comes to the
        /// window stands at the glass and faces it (hands on the pane, never in mid-air); whether the kids came today is logged, not
        /// asserted (the planner gathers them once a day when some are near enough).</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator Stage2KidsAtTheWindow_StandAtTheGlass()
        {
            yield return OpenBoxAsPlayed(BoxStage.Village, seed: 1234);
            try
            {
                var sim = GameClock.Instance.Sim;
                sim.CleanAll(); // grime would hide the people behind the glass
                sim.DebugSetBelief(2, false);
                PeopleView.DebugSetHour(9f);
                yield return Frames(2);
                var pv = PeopleView.Find();
                Assert.AreEqual(2, pv.Planner.BeliefStageSeen, "the planner sees belief stage 2");
                int framesAt = 0; var who = new HashSet<string>(); var bad = new List<string>();
                yield return WatchDays(1f, v =>
                {
                    foreach (var a in v.Activities)
                    {
                        if (a.kind != ActivityKind.PressHands || a.moving) continue;
                        framesAt++; who.Add(a.who.Key.ToString());
                        if ((a.place.kind != PlaceKind.Glass || !a.facesGlass) && bad.Count < 5) bad.Add($"{a.who.Key} at {a.place.kind}, faces glass {a.facesGlass}, {v.Now}");
                    }
                    return true;
                });
                Debug.Log($"[GlassPlay] a stage-2 day: {who.Count} at the window ({framesAt} frames of hands on the glass){(who.Count == 0 ? "; nobody came today (logged, not a failure)" : "")}");
                Assert.IsEmpty(bad, "hands on the glass are at the glass, facing it: " + string.Join(" | ", bad));
                if (who.Count > 0)
                {
                    yield return Look(pv.Planner.GlassPlace, 0.25f);
                    yield return Shot("glass_stage2_kids");
                }
                Assert.IsEmpty(errors, string.Join(" | ", errors));
            }
            finally { Close(); }
        }

        /// <summary>#888 rewrite: a cached town (no forty-year growth), the people held still while the taps land (a doll walking under
        /// the spot turned a tap into a card), the camera settled first. "Nobody knocks back" is a plan check:
        /// LifeGlassTests.AKnockInTheTownGetsNoKnockBack.</summary>
        [UnityTest]
        public IEnumerator ATapOnTheGlassInTheTownIsAKnock()
        {
            yield return OpenBox(BoxStage.Town);
            try
            {
                var sim = GameClock.Instance.Sim;
                var pv = PeopleView.Find();
                var glass = GlassVoice.Instance;
                Assert.IsNotNull(glass, "the glass layer is on the box");
                sim.CleanAll(); // grime would turn the glass under the finger into a wipe
                EnsureScholar(sim);
                sim.DebugSetBelief(3, true);
                PeopleView.DebugSetHour(10f);
                var cam = Camera.main.GetComponent<BoxCamera>();
                yield return Until(() => !cam.IsFlying && !cam.Gliding, 5f, "the camera settled");
                pv.timeScale = 0f; // nobody walks under the spot between the pick and the taps
                yield return Frames(2);
                // Glass with no doll behind it: a tap on a doll opens their card instead.
                var centre = new Vector2(-1f, -1f);
                for (float fy = 0.3f; fy <= 0.7f && centre.x < 0f; fy += 0.03f)
                    for (float fx = 0.15f; fx <= 0.85f; fx += 0.05f)
                    {
                        var p = new Vector2(Screen.width * fx, Screen.height * fy);
                        if (!CareView.Instance.GlassAt(p) || PersonCardView.Instance.Pick(p) > 0) continue;
                        centre = p;
                        break;
                    }
                Assert.GreaterOrEqual(centre.x, 0f, "some glass has no doll behind it");
                // One tap first, its own knock: the first knock's work (the people's marks, the first sound) can make one long frame, and a
                // frame longer than GlassVoice.TapGap between two taps split the three into two knocks (issue: "of three taps, was 2").
                int warm = glass.Knocks;
                yield return TapAt(centre);
                yield return Until(() => glass.Knocks > warm, 3f, "the warm-up tap is a knock");
                Assert.AreEqual(1, glass.LastTaps, "the warm-up knock is one tap");
                yield return Frames(3);
                // Three quick taps: one knock of three.
                int before = glass.Knocks;
                for (int i = 0; i < 3; i++) yield return TapAt(centre);
                yield return Until(() => glass.Knocks > before, 3f, "glass.Knocks > before");
                Assert.AreEqual(before + 1, glass.Knocks, "the taps are one knock");
                Assert.AreEqual(3, glass.LastTaps, "of three taps");
                Assert.IsFalse(PersonCardView.Instance.IsOpen, "no card opened under the taps");
                // Clean mode: a tap is a wipe, never a knock.
                GameHud.Instance.SetCleanMode(true);
                yield return null;
                yield return TapAt(centre);
                yield return new WaitForSecondsRealtime(GlassVoice.TapGap + 0.2f);
                Assert.AreEqual(before + 1, glass.Knocks, "no knock in clean mode");
                GameHud.Instance.SetCleanMode(false);
                pv.timeScale = 1f;
                Assert.IsEmpty(errors, string.Join(" | ", errors));
            }
            finally { Close(); }
        }
    }
}
