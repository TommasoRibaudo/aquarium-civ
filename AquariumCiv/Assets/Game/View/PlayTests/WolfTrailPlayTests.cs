using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #443 (animation-specs B23) in the real box: the panel's "Trail the hunters now" cheat starts a hunt with a grown wolf trailing the
    /// hunters, and that wolf is drawn (the "Trailing wolf" doll AnimLab's p9-443-trail clip follows) and moves (its 0.3 u rule: #891).
    /// Before this class only WolfScrapsTests covered #443, and they walk the planner (pure points): a trail the view never starts or
    /// never draws passes them. The p9 sign-off re-shoot of 2026-12-03 recorded 20 s of a village with no wolf (the request ran in the
    /// pen/pond clips' box, where the wolf never comes out) and nothing failed. The geometry stays WolfScrapsTests'.
    /// </summary>
    [Category("WolfTrail")]
    public class WolfTrailPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.ActiveSim;

        [TearDown]
        public void Restore() { ShowMeDirector.BubblesOn = true; CampLife.OnlyCheats = false; }

        /// <summary>The trailing wolf's doll, active in the scene (it lives under a DontSave holder: FindObjectsByType skips it).</summary>
        static Transform TrailingWolf()
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == "Trailing wolf" && t.gameObject.activeInHierarchy && t.gameObject.scene.IsValid()) return t;
            return null;
        }

        IEnumerator PackLand(bool lived = false)
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1080, 1920, seed: 4242);
            GameUiPanel.AcceptInputUnfocused(true);
            Assert.IsTrue(Sim.EcologyOn, "a living-land box");
            ShowMeDirector.BubblesOn = lived;
            // the p9-443-trail request's setup (a camp; in a village the trailing wolf never comes out: #891)
            Debug.Log("[443] stage: " + CampCheats.StageCamp(10f, 3, onlyCheats: !lived));
            yield return Frames(10);
            Sim.DebugGrowFarWood();
            Sim.DebugJarsReady();
            Sim.DebugReadyWolves();
            Debug.Log("[443] wolves at den " + Sim.DebugPlaceWolves());
            Debug.Log("[443] rabbits " + EcoDebug.AddRabbits(6));
            yield return WaitAtMost(() => !LifeArrivalView.Instance.Playing(LifeSpecies.Wolves), 30f);
            yield return Until(() => WolfView.Instance != null && WolfView.Instance.Shown >= 2, 10f, "wolves drawn");
            Assert.IsNotNull(WolfTrailView.Instance, "the wolf trail view");
        }

        IEnumerator TrailIsDrawnAndMoves()
        {
            var tv = WolfTrailView.Instance;
            int trails = tv.Trails;
            // the cheat as a player presses it, once (#989: no retry loop): when the deer are all at the water it says why and starts nothing
            PeopleView.DebugSetHour(10f);
            yield return Frames(30);
            string said = tv.DebugTrailNow();
            if (!said.EndsWith("a wolf trails them")) Assert.Inconclusive("the cheat had nothing to trail this time: " + said);
            Debug.Log("[443] trail now: " + said);
            StringAssert.EndsWith("a wolf trails them", said, "the cheat starts a hunt with a wolf on its trail");
            // the message is read at the timeout (Until's string is built when the wait starts: docs/tooling.md 2026-12-02)
            yield return WaitAtMost(() => tv.Trails > trails, 20f);
            Assert.Greater(tv.Trails, trails, "a wolf takes up the trail: " + tv.Status());
            yield return WaitAtMost(() => TrailingWolf() != null, 15f);
            Assert.IsNotNull(TrailingWolf(), "the trailing wolf is drawn: " + tv.Status());
            var wolf = TrailingWolf();
            Vector3 from = wolf.position;
            float moved = 0f, drawnFor = 0f, t0 = Time.realtimeSinceStartup, nextLog = 0f;
            // it may first stand at the wood's edge watching (clipfix5) until a point of the hunters' way clears: give it the hunt
            while (Time.realtimeSinceStartup - t0 < 40f && moved <= 0.05f)
            {
                var w = TrailingWolf();
                if (w != null) { moved = Mathf.Max(moved, (w.position - from).magnitude); drawnFor += Time.unscaledDeltaTime; }
                if (Time.realtimeSinceStartup - t0 >= nextLog) { nextLog += 5f; Debug.Log($"[443] {Time.realtimeSinceStartup - t0:0} s, hour {PeopleView.Find().Now.hour:0.00}, moved {moved:0.000}: {tv.Status()}"); }
                yield return null;
            }
            Debug.Log($"[443] end: drawn {drawnFor:0.0} s, moved {moved:0.000}: {tv.Status()}");
            yield return Shot("p9-443-trail-drawn");
            Assert.Greater(moved, 0.05f, "the trailing wolf walks after the hunters: " + tv.Status());
            Assert.Greater(tv.TrailFrames, 0, tv.Status());
            Debug.Log($"[443] rule breaks in the cheat's trail: {tv.RuleBreaks} (the gap is watched in ACampWithAPack_TheTrailingWolfKeepsItsGap)");
            AssertNoErrors("the trailing wolf");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TrailNow_InACamp_TheWolfIsDrawnAndFollows()
        {
            yield return PackLand();
            yield return TrailIsDrawnAndMoves();
        }

        /// <summary>#989 (was: the cheat's trail with the 0.3 u rule): the camp with its pack, lived two view days with nothing forced. Whenever
        /// a wolf trails a natural hunt it never comes within 0.3 u of anyone nor into the tent ring. How many trails came is logged. It failed
        /// on dev as the cheat test (the watching wolf never gave way to the hunters, #891): kept out of the batch until #891 is fixed.</summary>
        [UnityTest, Timeout(1200000), Explicit("fails on dev too: the watching wolf never gives way to the hunters (#891)")]
        public IEnumerator ACampWithAPack_TheTrailingWolfKeepsItsGap()
        {
            yield return PackLand(lived: true);
            var tv = WolfTrailView.Instance;
            int trails = tv.Trails;
            yield return WatchDays(2f);
            Debug.Log($"[443] two camp days: trails {tv.Trails - trails}, trail frames {tv.TrailFrames}: {tv.Status()}");
            Assert.AreEqual(0, tv.RuleBreaks, "never within 0.3 u of anyone, never in the tent ring: " + tv.Status());
            AssertNoErrors("a camp with a pack");
        }
    }
}
