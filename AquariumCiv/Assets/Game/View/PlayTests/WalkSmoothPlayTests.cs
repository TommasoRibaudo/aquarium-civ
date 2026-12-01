using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#203 on the real scene: a group walking, close up, a few frames apart, to look at. (#823: the smoothness, crowd and doors
    /// measurements tick the people by hand and moved to EditMode: AquariumCiv.View.Tests.WalkSmoothViewTests and
    /// AquariumCiv.Life.Tests.VillageDoorsTests.)</summary>
    [Category("WalkSmooth")]
    public class WalkSmoothPlayTests : PlayTestBase
    {
        const int Seed = 1234;
        static SimCore Sim => GameClock.Instance.ActiveSim;
        static PeopleView People => PeopleView.Find();

        IEnumerator Village(int w = 1080, int h = 1920)
        {
            yield return OpenSlice(w, h, Seed);
            ShowMeDirector.BubblesOn = false;
            StringAssert.Contains("the town waits", MomentPlayer.DebugGrowVillage(30f));
            yield return Frames(3);
            Sim.CleanAll();
            yield return Frames(4);
        }

        const string Look = "C:/Users/User/AppData/Local/Temp/claude/F--GameDev/0b07151d-6b1f-42ed-8a84-5cd49b334010/scratchpad/bundle4-shots/";

        static IEnumerator LookShot(string name)
        {
            yield return new WaitForEndOfFrame();
            var tex = ScreenCapture.CaptureScreenshotAsTexture();
            Directory.CreateDirectory(Look);
            File.WriteAllBytes(Look + name + ".png", tex.EncodeToPNG());
            Object.Destroy(tex);
        }

        /// <summary>A group on the move, close up, a few frames apart, to look at.</summary>
        [UnityTest, Timeout(170000)]
        public IEnumerator AFrameStripOfAGroupWalking()
        {
            yield return Village();
            var pv = People;
            pv.SetHour(10f);
            StringAssert.Contains("at the glass", GlassVoice.DebugGather(12));
            yield return new WaitForSecondsRealtime(1.2f);
            var who = pv.Activities.Where(a => a.moving && pv.TryGetDollTop(a.who, out _)).Select(a => a.who).ToList();
            Assume.That(who.Count, Is.GreaterThan(2));
            pv.TryGetDollFeet(who[0], out var at);
            var cam = Camera.main.GetComponent<BoxCamera>();
            cam.EaseTo(at, cam.yaw, 50f, cam.minZoom, 0.1f);
            yield return new WaitForSecondsRealtime(0.3f);
            for (int i = 0; i < 6; i++)
            {
                if (pv.TryGetDollFeet(who[0], out at)) cam.target = at;
                yield return new WaitForSecondsRealtime(0.17f);
                yield return LookShot($"strip-{i}");
            }
            AssertNoErrors("strip");
        }
    }
}
