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
    /// #441 (animation-specs B21) in the real box, from the panel's #441 cheats: the howl with the kid (the chatter hushed, the listeners turned,
    /// the kid's beat, the pull-down, the pack's answer), the eyes at the firelight's edge (the dot pair glowing, the stick, the eyes out, never in
    /// the tent ring), the Keeper's knock on the wolves (every wolf within 2 u answers), the white wolf's own scene (the doll on the high ground,
    /// the pack joining, the kid on a back, no rule broken). Timing and geometry are WolfNightTests' (pure) and HowlBeatsTests'; the motion is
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

        [UnityTest, Timeout(600000)]
        public IEnumerator HowlNow_TheFireGoesQuiet_AKidHowlsBack_ThePackAnswers()
        {
            yield return PackLand();
            var nv = WolfNightView.Instance; var wv = WolfView.Instance;
            int howls = nv.Howls, answers = wv.Answers;
            Debug.Log("[441] howl: " + nv.DebugHowlNow());
            yield return Until(() => nv.Howls > howls, 15f, "the howl starts: " + nv.Status());
            Assert.IsTrue(ChatterView.Hushed, "the chatter goes off");
            yield return Until(() => nv.ListenFrames > 0, 3f, "someone at the fire listens: " + nv.Status());
            Assume.That(nv.KidPlaying, "a kid and a grown-up at the fire: " + nv.LastWhy);
            yield return Until(() => nv.KidFrames > 20, 4f, "the kid's beat: " + nv.Status());
            yield return new WaitForSeconds(WolfNight.KidHowlAt - WolfNight.KidFrom + 0.6f);
            yield return Shot("p9-441-howl-back");
            yield return Until(() => nv.PullFrames > 0, 5f, "the grown-up pulls the kid down: " + nv.Status());
            yield return Until(() => wv.Answers > answers, 4f, "the pack answers: " + wv.Status());
            yield return Shot("p9-441-answer");
            Assert.AreEqual(0, wv.RuleBreaks, wv.Status());
            AssertNoErrors("howl with the kid");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator EyesNow_TheyGlint_AStickOnTheFire_TheyGo()
        {
            yield return PackLand();
            var nv = WolfNightView.Instance; var wv = WolfView.Instance;
            Debug.Log("[441] eyes: " + nv.DebugEyesNow());
            yield return Until(() => wv.WatchersNow(null) > 0, 10f, "a wolf watches at the firelight's edge: " + wv.Status());
            yield return Until(() => wv.EyeFrames > 10, 3f, "the eye dots glow: " + wv.Status());
            yield return Shot("p9-441-eyes");
            yield return Until(() => nv.StickFrames > 0, 16f, "someone walks up to the fire and throws a stick: " + nv.Status());
            Assert.Less(nv.LastThrowFromFire, 0.5f, "polish-p9 Pass 2: the throw is seen next to the fire (the clip's thrower stood 1.01 u off, off screen): " + nv.Status());
            yield return Until(() => nv.Sticks > 0, 3f, "it lands on the fire: " + nv.Status());
            yield return Shot("p9-441-flare");
            yield return Until(() => wv.WatchersNow(null) == 0, 4f, "the eyes are gone: " + wv.Status());
            Assert.Greater(wv.EyesScared, 0);
            Assert.AreEqual(0, wv.EyesInTentRing, "no eye point inside the tent ring");
            Assert.AreEqual(0, wv.RuleBreaks, wv.Status());
            AssertNoErrors("eyes and the stick");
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
        public IEnumerator WhiteWolfNow_OnTheHighGround_EveryoneLooks_ThenItIsGone()
        {
            yield return PackLand();
            var nv = WolfNightView.Instance;
            string said = nv.DebugWhiteWolfNow();
            Debug.Log("[441] white wolf: " + said);
            yield return Until(() => nv.WhiteFrames > 0, 20f, "the white wolf is drawn: " + said + "; " + nv.Status());
            var sc = StagedMoments.LastScene;
            Assert.IsNotNull(sc); Assert.AreEqual(MomentKind.WhiteWolf, sc.kind);
            float Secs() => LifeClock.RealSecondsBetween(sc.start, PeopleView.Find().Now.hour);
            yield return Until(() => Secs() >= sc.plan.whiteHowlAt + 2f, 40f, "the white wolf howls, the pack below");
            yield return Shot("p9-441-white-wolf-howl");
            yield return Until(() => StagedMoments.Playing == 0 || PeopleView.Find().Now.hour >= sc.end, 60f, "the scene plays out");
            yield return Shot("p9-441-white-wolf-end");
            Assert.AreEqual(0, nv.WhiteRuleBreaks, nv.Status());
            Assert.IsTrue(Sim.WhiteWolfSeen);
            AssertNoErrors("the white wolf");
        }
    }
}
