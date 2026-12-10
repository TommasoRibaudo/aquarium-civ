// Tester 2026-12-10 (#878 round 3) look-first shots: the village mill before and after the town turn; the Keeper's Show me caption at
// three phone sizes (the feedback button out of its way); "Smokehouse now" and "Tannery now" flown in.
//   bash Tools/shot.sh SmokeTanRound3Shots.<Method>      Files: Temp/agent/878r3/*.png.
using System.Collections;
using AquariumCiv.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AquariumCiv.View.PlayTests
{
    [Explicit("shots: bash Tools/shot.sh SmokeTanRound3Shots.<Method>")]
    public class SmokeTanRound3Shots : PlayTestBase
    {
        const string Dir = "878r3/";

        [UnityTest, Timeout(300000)]
        public IEnumerator Windmill()
        {
            yield return OpenBox(BoxStage.Village, 7, livingLand: true, w: 1080, h: 1920);
            yield return Frames(30);
            var box = Object.FindAnyObjectByType<BoxView>();
            var wind = WindView.Instance;
            var mill = wind != null ? wind.BodyOf(0) : null;
            Assert.IsNotNull(mill, "a village mill");
            var rig = Camera.main.GetComponent<BoxCamera>();
            rig.DebugFlyIn(mill.position, 0.45f);
            yield return WaitAtMost(() => !rig.IsFlying, 6f);
            yield return Shot(Dir + "mill-village");
            GameClock.Instance.ActiveSim.ForceNextEra();
            box.Rebuild();
            yield return Frames(45);
            Debug.Log("[878r3 shot] magenta after the town turn: " + string.Join(", ", SmokeTanRound3PlayTests.Magenta()));
            yield return Shot(Dir + "mill-town-turn");
            CloseSlice();
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator ShowMeKeeper()
        {
            foreach (var (w, h) in new[] { (1080, 1920), (1080, 2400), (1640, 2360) })
            {
                yield return OpenBox(BoxStage.Town, 7, w: w, h: h);
                PeopleView.DebugSetHour(10.5f);
                yield return Frames(20);
                yield return SmokeTanRound3PlayTests.KeeperShowMe();
                yield return TapAt(AquariumCiv.GameUI.GameUiPanel.ScreenCenter(CardStackView.Instance.Root.Q("cards-showme")));
                var d = ShowMeDirector.Instance;
                yield return Until(() => d.CaptionUp, 12f, "the echo's caption");
                yield return WaitAtMost(() => !d.CaptionUp, 1.5f); // ~1.5 s after landing, as the tester shot it (or as the line ends)
                Debug.Log($"[878r3 shot] {w}x{h}: caption in the top row {ShowMeDirector.CaptionInTopRow()}");
                yield return Shot($"{Dir}keeper-mid-{w}x{h}");
                CloseSlice();
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator FlyIns()
        {
            foreach (int seed in new[] { 7, 3 }) // #878 round 4: seed 7 (the tester's) and one other town
            {
                yield return OpenBox(BoxStage.Town, seed, livingLand: true, w: 1080, h: 1920);
                ShowMeDirector.BubblesOn = false;
                PeopleView.DebugSetHour(10.5f);
                var rig = Camera.main.GetComponent<BoxCamera>();
                foreach (bool smoke in new[] { true, false })
                {
                    string what = smoke ? "smokehouse" : "tannery";
                    Debug.Log($"[878r3 shot] seed {seed}: " + (smoke ? CampCheats.SmokehouseNow() : CampCheats.TanneryNow()));
                    yield return Frames(3);
                    yield return WaitAtMost(() => !rig.IsFlying, 6f);
                    yield return Frames(10);
                    Debug.Log($"[878r3 shot] seed {seed}: {what} landed at yaw {rig.yaw:0} pitch {rig.pitch:0}: " + CampCheats.FlyInReport(smoke) + " | search " + CampCheats.LastSearch);
                    yield return Shot(Dir + $"{what}-now-seed{seed}");
                }
                CloseSlice();
            }
        }
    }
}
