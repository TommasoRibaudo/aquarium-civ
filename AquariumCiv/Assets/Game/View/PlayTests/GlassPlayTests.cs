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
    /// The people at the glass and the relic moments (#92) in the real Slice scene at a portrait phone size: each relic's
    /// moment plays without an error and gives its cast back to their day; the kids at the window in stage 2; a tap on the
    /// glass in the town is a knock (nobody knocks back: LifeGlassTests) (#718: the Lens and the tap-back are gone). Screenshots go to Temp/agent. Run alone
    /// (one InputTestFixture class per run); it backs up and restores the slice's save file.
    /// </summary>
    [Category("GlassPlay")]
    public class GlassPlayTests : PlayTestBase
    {
        IEnumerator Open(int w = 1179, int h = 2556, int seed = 0) => OpenSlice(w, h, seed);
        void Close() => CloseSlice();

        /// <summary>Grow the fresh box into <paramref name="era"/> (no relic moments: a skip is a catch-up).</summary>
        static IEnumerator GrowInto(Era era)
        {
            var sim = GameClock.Instance.Sim;
            for (int i = 0; i < 20 && sim.State.era < era; i++) { SimLayoutSource.DebugSkipYears(10f); yield return null; }
            Assume.That(sim.State.era, Is.EqualTo(era), "the box grows into the " + era);
            sim.CleanAll(); // forty years of grime would hide the people behind the glass
            yield return null; yield return null;
        }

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

        // #888: EachRelicMomentPlaysAndGivesItsCastBackToTheirDay is gone. Its plan side (cast, lines, the moment ends) is
        // LifeGlassTests.EachRelicMomentPlays (EditMode); BigRelicsAndARelicMomentNudgesTheCamera below plays one in the scene; and the
        // relic events are out of the game for now (decisions 2026-11-07 and 2026-11-10; the Left Sandal is removed).

        [UnityTest]
        public IEnumerator Stage2KidsComeToTheWindow()
        {
            yield return Open(seed: 1234); // a random box can have no kids in reach of the window at that hour
            try
            {
                var sim = GameClock.Instance.Sim;
                var pv = PeopleView.Find();
                yield return GrowInto(Era.Village);
                sim.DebugSetBelief(2, false);
                PeopleView.DebugSetHour(14.2f);
                yield return null;
                var planner = pv.Planner;
                Assert.AreEqual(2, planner.BeliefStageSeen);
                // Whoever is near enough to the window comes: try a few afternoon hours (each box is a new seed).
                int n = 0;
                for (float h = 14.2f; n == 0 && h < 17f; h += 0.4f)
                {
                    PeopleView.DebugSetHour(h);
                    yield return null;
                    n = planner.GatherAtGlass(pv.Now, true);
                }
                Debug.Log($"[GlassPlay] {n} kids come to the window at {pv.Now}");
                Assert.Greater(n, 0, "kids come to the window");
                pv.timeScale = 4f;
                yield return Until(() => pv.Activities.Count(a => a.kind == ActivityKind.PressHands && !a.moving) >= Math.Min(2, n), 20f, "pv.Activities.Count(a => a.kind == ActivityKind.PressHands && !a.mo...");
                pv.timeScale = 1f;
                var at = pv.Activities.Where(a => a.kind == ActivityKind.PressHands && !a.moving).ToList();
                Assert.IsNotEmpty(at, "hands on the glass");
                Assert.IsTrue(at.All(a => a.place.kind == PlaceKind.Glass && a.facesGlass));
                yield return Look(planner.GlassPlace, 0.25f);
                for (int i = 0; i < 20; i++) yield return null;
                yield return Shot("glass_stage2_kids");
                Assert.IsEmpty(errors, string.Join(" | ", errors));
            }
            finally { Close(); }
        }

        /// <summary>User 2026-10-30 (#92): relic props read at default zoom, and a relic moment off-screen or too small to see
        /// nudges the camera there; a press on the box, or one already in close-up, doesn't get pulled.</summary>
        [UnityTest]
        public IEnumerator BigRelicsAndARelicMomentNudgesTheCamera()
        {
            yield return Open();
            try
            {
                var sim = GameClock.Instance.Sim;
                var pv = PeopleView.Find();
                var glass = GlassVoice.Instance;
                var cam = Camera.main.GetComponent<BoxCamera>();
                yield return GrowInto(Era.Village);
                EnsureScholar(sim);
                PeopleView.DebugSetHour(10f);
                yield return null;
                cam.FlyTo(Vector3.zero, 1f, 0.01f);
                yield return null; yield return null;

                int before = glass.Nudges;
                Debug.Log("[GlassPlay] " + GlassVoice.DebugPlayMoment(RelicId.KeeperDoll));
                Assert.IsNotNull(glass.LastMoment, "the moment plays");
                Assert.Greater(glass.Nudges, before, "from the whole box the camera nudges closer");
                Assert.IsTrue(cam.IsFlying, "gently");
                float t = 0f;
                while (cam.IsFlying && t < 4f) { t += Time.unscaledDeltaTime; yield return null; }
                Assert.LessOrEqual(cam.zoom, BoxCamera.NudgeZoom + 0.02f);
                Assert.GreaterOrEqual(cam.pitch, BoxCamera.NudgePitch - 3f, "from over the rim, not through the front pane");
                Assert.IsTrue(pv.Planner.Positions.TryGetPosition(glass.LastMoment.spot, out float x, out float z));
                var world = pv.transform.TransformPoint(new Vector3(x, 0f, z));
                var v = Camera.main.WorldToViewportPoint(world);
                Assert.IsTrue(v.x > 0.1f && v.x < 0.9f && v.y > 0.1f && v.y < 0.9f, $"the moment is on screen ({v})");
                Assert.IsFalse(cam.NudgeToward(world), "framed and close: no nudge");
                yield return new WaitForSecondsRealtime(1f);
                yield return Shot("relic_nudged");

                var props = glass.GetComponent<RelicProps>();
                Assert.IsTrue(props.Made.TryGetValue(RelicId.KeeperDoll, out var doll), "the doll stands");
                float h = doll.GetComponent<Renderer>().bounds.size.y;
                Assert.Greater(h, 0.45f, "taller than a person, it reads at default zoom");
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
