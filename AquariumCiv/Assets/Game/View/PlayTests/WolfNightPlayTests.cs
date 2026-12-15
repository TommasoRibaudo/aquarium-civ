using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #441 (animation-specs B21) in the real box, from the panel's #441 cheats (#989: each cheat plays; the people's part is logged): the howl
    /// (the chatter hushed, the pack's answer), the eyes at the firelight's edge (the dot pair glowing, never in the tent ring), the Keeper's
    /// knock on the wolves (every wolf within 2 u answers), the white wolf's own scene (it plays out, no rule broken). Timing and geometry are WolfNightTests' (pure) and HowlBeatsTests'; the motion is
    /// AnimBench's 441-* clips. Shots at phone size: Temp/agent/p9-441-*.png.
    /// </summary>
    [Category("WolfNight")]
    public class WolfNightPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.ActiveSim;
        static BoxCamera Cam => Camera.main.GetComponent<BoxCamera>();

        IEnumerator PackLand()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1179, 2556, seed: 4242);
            GameUiPanel.AcceptInputUnfocused(true);
            Assert.IsTrue(Sim.EcologyOn, "a living-land box");
            PeopleView.DebugSetHour(10f);
            foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f), (0.8f, -0.9f) }) EcoDebug.MistBig(x, z);
            EcoDebug.Table(0.3f);
            Sim.DebugGrowFarWood();
            yield return Frames(20);
            Sim.DebugJarsReady();
            Assert.GreaterOrEqual(Sim.DebugPlaceWolves(), 0, "wolves placed");
            yield return WaitAtMost(() => !LifeArrivalView.Instance.Playing(LifeSpecies.Wolves), 30f);
            yield return Until(() => WolfView.Instance != null && WolfView.Instance.Shown >= 2, 10f, "wolves drawn");
            Assert.IsNotNull(WolfNightView.Instance, "the wolf night view");
            Cam.GoHome(0f, true);
            yield return Frames(3);
        }

        /// <summary>#964: the "Wolves" holder (and every doll in it) destroyed under the view, as a box rebuild does: the early-outs' HideAll
        /// and the next frames throw nothing, and the pack is drawn again.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator TheWolvesHolderGoes_NothingThrows_ThePackComesBack()
        {
            yield return PackLand();
            var wv = WolfView.Instance;
            Transform wolves = null;
            // FindObjectsByType skips HideFlags.DontSave objects, and the holder is DontSave
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>()) if (t.name == "Wolves" && t.parent != null && t.gameObject.scene.IsValid()) { wolves = t; break; }
            Assert.IsNotNull(wolves, "the wolves' holder");
            UnityEngine.Object.DestroyImmediate(wolves.gameObject);
            wv.DebugHideAll(); // the early-outs' path, with every doll gone
            Assert.AreEqual(0, wv.Shown, "nothing drawn from dead dolls");
            yield return Frames(5);
            yield return Until(() => wv.Shown >= 2, 10f, "the pack is drawn again: " + wv.Status());
            AssertNoErrors("the wolves' holder destroyed");
        }

        /// <summary>#989: the howl cheat plays: the howl starts, the fire's chatter goes quiet, the pack answers, no wolf breaks its rules.
        /// Who at the fire listens, whether a kid howls back and is pulled down is logged (it depends on who is there).</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator HowlNow_TheFireGoesQuiet_ThePackAnswers()
        {
            yield return PackLand();
            var nv = WolfNightView.Instance; var wv = WolfView.Instance;
            int howls = nv.Howls, answers = wv.Answers;
            Debug.Log("[441] howl: " + nv.DebugHowlNow());
            yield return Until(() => nv.Howls > howls, 15f, "the howl starts: " + nv.Status());
            Assert.IsTrue(ChatterView.Hushed, "the chatter goes off");
            // the pack answers the kid who howls back (B-spec #441): with no kid at the fire tonight there is nothing to answer, and that's fine
            yield return WaitAtMost(() => wv.Answers > answers, 60f);
            if (wv.Answers == answers) Assert.AreEqual(0, nv.KidFrames, "a kid howled back and the pack never answered: " + wv.Status());
            yield return Shot("p9-441-answer");
            Debug.Log($"[441] howl census: listen frames {nv.ListenFrames}, a kid playing {nv.KidPlaying} ({nv.LastWhy}), kid frames {nv.KidFrames}, pull frames {nv.PullFrames}");
            Assert.AreEqual(0, wv.RuleBreaks, wv.Status());
            AssertNoErrors("the howl");
        }

        /// <summary>#989: the eyes cheat plays: a wolf watches at the firelight's edge with its eye dots glowing, never inside the tent ring,
        /// no rule broken. Whether someone throws a stick on the fire (and the eyes go) is logged, not timed.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator EyesNow_TheyGlint_NeverInTheTentRing()
        {
            yield return PackLand();
            var nv = WolfNightView.Instance; var wv = WolfView.Instance;
            Debug.Log("[441] eyes: " + nv.DebugEyesNow());
            yield return Until(() => wv.WatchersNow(null) > 0, 10f, "a wolf watches at the firelight's edge: " + wv.Status());
            yield return Until(() => wv.EyeFrames > 10, 10f, "the eye dots glow: " + wv.Status());
            yield return Shot("p9-441-eyes");
            yield return WaitAtMost(() => wv.WatchersNow(null) == 0, 60f);
            Debug.Log($"[441] eyes census: stick frames {nv.StickFrames}, sticks {nv.Sticks}, throw from the fire {nv.LastThrowFromFire:0.00} u, eyes scared {wv.EyesScared}, watchers now {wv.WatchersNow(null)}");
            Assert.AreEqual(0, wv.EyesInTentRing, "no eye point inside the tent ring");
            Assert.AreEqual(0, wv.RuleBreaks, wv.Status());
            AssertNoErrors("the eyes");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheKnock_EveryWolfWithin2uLooksThenBolts()
        {
            yield return PackLand();
            var wv = WolfView.Instance;
            var at = new System.Collections.Generic.List<Vector3>(); wv.LocalPositions(at);
            Assert.Greater(at.Count, 0);
            var tap = at[0] + new Vector3(0.3f, 0f, 0.2f);
            int within = 0, far = 0;
            foreach (var p in at) if (WolfNight.KnockReaches(tap.x, tap.z, p.x, p.z)) within++; else far++;
            int knocked = wv.KnockAtGround(tap.x, tap.z, tap.x, AquariumCiv.Sim.Settle.Terrain.ZMin); // the front glass, straight in front of the tap
            Assert.AreEqual(within, knocked, "P3: every wolf within 2 u answers, none farther");
            // clipfix5 (#441): wolves under the trees first trot out to a clear spot (KnockStepMax), then look and bolt
            float step = wv.KnockStepMax;
            yield return new WaitForSecondsRealtime(step + WolfNight.AlertSeconds * 0.8f);
            yield return Shot("p9-441-knock-alert");
            yield return Until(() => wv.Shown <= far, WolfNight.AlertSeconds + WolfNight.BoltSeconds + 1f, "they melt into the trees (step " + step.ToString("0.0") + " s): " + wv.Status());
            Assert.AreEqual(0, wv.RuleBreaks, wv.Status());
            AssertNoErrors("the knock");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator WhiteWolfNow_PlaysOut_NoRuleBroken()
        {
            yield return PackLand();
            var nv = WolfNightView.Instance;
            string said = nv.DebugWhiteWolfNow();
            Debug.Log("[441] white wolf: " + said);
            yield return Until(() => nv.WhiteFrames > 0, 20f, "the white wolf is drawn: " + said + "; " + nv.Status());
            var sc = StagedMoments.LastScene;
            Assert.IsNotNull(sc); Assert.AreEqual(MomentKind.WhiteWolf, sc.kind);
            yield return Until(() => StagedMoments.Playing == 0 || PeopleView.Find().Now.hour >= sc.end, 120f, "the scene plays out"); // #989: no beat deadlines
            yield return Shot("p9-441-white-wolf-end");
            Assert.AreEqual(0, nv.WhiteRuleBreaks, nv.Status());
            Assert.IsTrue(Sim.WhiteWolfSeen);
            AssertNoErrors("the white wolf");
        }
    }
}
