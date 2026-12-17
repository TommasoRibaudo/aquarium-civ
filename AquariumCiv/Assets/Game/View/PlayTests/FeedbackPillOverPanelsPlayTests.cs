using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#702 (playtest 1, batch 2; moved out of the explicit Playtest1BPlaythrough for #989): the Feedback pill takes a real touch
    /// with every panel open (nothing, the kit, the life chooser, settings, a person card, a moment, photo mode, the quick question), and
    /// opens its sheet.</summary>
    [Category("FeedbackPill")]
    public class FeedbackPillOverPanelsPlayTests : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.ActiveSim;

        static VisualElement FindPill(VisualElement hit)
        {
            for (var e = hit; e != null; e = e.parent) if (e.name == "hud-feedback") return e;
            return hit;
        }

        IEnumerator TapPillOpensSheet(string what)
        {
            var fb = FeedbackUI.Instance; var pill = fb.Pill;
            yield return Frames(4);
            Assert.AreEqual(DisplayStyle.Flex, pill.resolvedStyle.display, what);
            var at = GameUiPanel.ScreenCenter(pill);
            var panelPt = RuntimePanelUtils.ScreenToPanel(pill.panel, new Vector2(at.x, Screen.height - at.y));
            Assert.AreEqual(pill, FindPill(pill.panel.Pick(panelPt)), $"{what}: the pill is what a touch at its place reaches");
            yield return TapAt(at);
            yield return WaitAtMost(() => fb.IsOpen, 4f);
            Assert.IsTrue(fb.IsOpen, $"{what}: tapping Feedback opens the sheet");
            fb.Close();
            yield return Frames(4);
            Assert.IsFalse(fb.IsOpen);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator TheFeedbackPillTakesATapOverEveryPanel()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1179, 2556, seed: 4242);
            GameUiPanel.AcceptInputUnfocused(true);
            Assert.IsNotNull(FeedbackUI.Instance?.Pill, "the Feedback pill is there (test build)");
            yield return Frames(10);
            var hud = GameHud.Instance; var fb = FeedbackUI.Instance;
            try
            {
                yield return TapPillOpensSheet("nothing open");
                yield return TapAt(GameUiPanel.ScreenCenter(hud.Root, "hud-clean"));
                yield return WaitAtMost(() => hud.OpenSheet == GameHud.Kit, 2f);
                Assert.AreEqual(GameHud.Kit, hud.OpenSheet);
                yield return TapPillOpensSheet("the kit");
                Assert.IsNull(hud.OpenSheet, "the HUD's sheet shut when Feedback opened");
                Sim.DebugJarsReady();
                yield return new WaitForSecondsRealtime(0.5f);
                yield return TapAt(GameUiPanel.ScreenCenter(hud.Root, "hud-clean"));
                yield return WaitAtMost(() => hud.LifeRowOpen, 2f); // #668: the tiles are on the kit's shelves
                Assert.IsTrue(hud.LifeRowOpen);
                yield return TapPillOpensSheet("the life chooser");
                yield return TapAt(GameUiPanel.ScreenCenter(hud.Root, "hud-settings"));
                yield return WaitAtMost(() => hud.OpenSheet == GameHud.Settings, 4f);
                yield return new WaitForSecondsRealtime(0.6f);
                yield return TapPillOpensSheet("the settings sheet");
                var who = Sim.State.notables.First(n => n.alive).id;
                Assert.IsTrue(PersonCardView.Instance.Open(who, false));
                yield return new WaitForSecondsRealtime(0.8f);
                yield return TapPillOpensSheet("the person card");
                PersonCardView.Instance.Close();
                yield return Frames(6);
                var mp = MomentPlayer.Instance;
                Sim.State.grime = 0f;
                Assert.IsTrue(Sim.ForceEraReady());
                yield return null;
                MomentPlayer.DebugHurry(4f);
                MomentPlayer.DebugHoldHurry = true;
                Assert.IsTrue(mp.Watch(true), "the moment starts");
                yield return Until(() => mp.Playing, 3f, "the moment is playing");
                yield return TapPillOpensSheet("a moment");
                MomentPlayer.DebugHoldHurry = false;
                if (mp.Playing) mp.Leave();
                yield return Frames(10);
                hud.SetCameraMode(true);
                yield return new WaitForSecondsRealtime(0.4f);
                Assert.IsTrue(hud.CameraMode, "photo mode is on");
                yield return TapPillOpensSheet("photo mode");
                hud.SetCameraMode(false);
                yield return Frames(6);
                StringAssert.StartsWith("asking", PulseQuestionView.DebugAsk("know"));
                yield return Until(() => PulseQuestionView.Instance.IsOpen, 5f, "the quick question is up");
                yield return new WaitForSecondsRealtime(0.8f);
                yield return TapPillOpensSheet("the quick-question sheet");
                AssertNoErrors("the pill");
            }
            finally
            {
                MomentPlayer.DebugHoldHurry = false;
                if (fb != null && fb.IsOpen) fb.Close();
                CloseSlice();
            }
        }
    }
}
