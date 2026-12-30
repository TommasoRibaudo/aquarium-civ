using System.Collections;
using AquariumCiv.GameUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#1118 the things on the Keeper's shelf in the real scene.</summary>
    [Category("ShelfThingsPlay")]
    public class ShelfThingsPlayTests : PlayTestBase
    {
        public override void TearDown() { ShelfThings.DebugHide = false; ShelfThings.DebugLevel = 0; base.TearDown(); }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheShelfFollowsTheGame()
        {
            yield return OpenBox(BoxStage.Village, 7);
            var s = ShelfThings.Instance;
            Assert.IsNotNull(s, "the shelf things came with the scene");
            Assert.AreEqual(2, s.Level, "a village");
            Assert.IsTrue(s.HasSpade && s.HasTweezers && s.HasMister);
            var hud = GameHud.Instance;
            foreach (var t in new[] { GameHud.KitTool.Mister, GameHud.KitTool.Tweezers, GameHud.KitTool.Landscape })
            {
                hud.SetHand(t);
                if (hud.Hand != t) continue; // not in this box's kit yet
                yield return Until(() => !(t == GameHud.KitTool.Mister ? s.HasMister : t == GameHud.KitTool.Tweezers ? s.HasTweezers : s.HasSpade), 2f, $"{t} left the shelf");
            }
            hud.SetHand(GameHud.KitTool.None);
            yield return Until(() => s.HasSpade && s.HasTweezers && s.HasMister, 2f, "the tools are back");

            Assert.Greater(s.Steam, 0.9f, "hot when the game opens");
            ShelfThings.DebugTea(false);
            yield return null; yield return null;
            Assert.AreEqual(0f, s.Steam, 0.01f);

            DayLightDriver.DebugPauseClock(true);
            PeopleView.DebugSetHour(12f); yield return Frames(3);
            float noon = s.WindowStrength;
            PeopleView.DebugSetHour(23f); yield return Frames(3);
            Assert.Greater(noon, s.WindowStrength + 0.2f, "the window is brighter at noon than at night");

            ShelfThings.DebugLevel = 3; yield return Frames(2);
            Assert.AreEqual(3, s.Level);
            ShelfThings.DebugHide = true; yield return Frames(2);
            Assert.IsFalse(s.Shown);
            AssertNoErrors("shelf things");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator TheyMakeRoomForTheNewBox()
        {
            yield return OpenBox(BoxStage.Town, 7);
            var s = ShelfThings.Instance;
            Assert.AreEqual(0f, s.AsideNow);
            BoxCompleteController.DebugMoment();
            yield return Until(() => BoxCompleteController.Instance.Playing, 5f, "the last moment plays");
            yield return Until(() => s.AsideNow >= 1f, 5f, "the things slid aside");
            Assert.Greater(ShelfThingsMesh.LowBounds.min.x + ShelfThings.Aside, ShelfProps.SlotStep + Land.HX + BoxCameraMath.HullSide, "clear of the new box");
            AssertNoErrors("shelf things aside");
        }
    }
}
