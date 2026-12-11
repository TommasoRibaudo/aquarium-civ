using System.Collections;
using System.IO;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#968 looks: the creeping-mat weed beside the grass in spring and in deep winter (snow on it), a mid view of the
    /// patches and one patch up close. Shots (1179x2556) to Temp/agent/968/&lt;season&gt;_*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("WeedShots")]
    public class WeedShots968 : PlayTestBase
    {
        static readonly string Dir = UnityEngine.Application.dataPath + "/../Temp/agent/968/";

        static IEnumerator Grab(string name)
        {
            Directory.CreateDirectory(Dir);
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Dir + name + ".png", t.EncodeToPNG());
            Object.Destroy(t);
        }

        IEnumerator Look(string season, MessProps mp)
        {
            var rig = Camera.main.GetComponent<BoxCamera>();
            Vector3 at = default, one = default; int found = 0;
            foreach (var r in mp.GetComponentsInChildren<Renderer>()) if (r.name.StartsWith("Weeds")) { if (found == 0) one = r.transform.position; at += r.transform.position; found++; }
            Assert.Greater(found, 0, "a weed patch stands");
            at /= found;
            float yaw = rig.yaw, pitch = rig.pitch;
            rig.EaseTo(at, yaw, pitch, 0.5f, 0.01f);
            yield return WaitAtMost(() => !rig.IsFlying, 4f); yield return Frames(20);
            yield return Grab($"{season}_mid");
            rig.EaseTo(one, yaw, pitch, 0.12f, 0.01f);
            yield return WaitAtMost(() => !rig.IsFlying, 4f); yield return Frames(20);
            yield return Grab($"{season}_patch");
            Debug.Log($"[968 shots] {season}: {SeasonLook.Word(GameClock.Instance.ActiveSim.State.month)}, snow {SeasonLook.Snow:0.00}");
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator Seasons()
        {
            ShowMeDirector.BubblesOn = false;
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1179, 2556, seed: 4242);
            var sim = GameClock.Instance.ActiveSim;
            Debug.Log("[968 shots] " + CampCheats.StageCamp(11f, 4)); // a lived-in camp: the grass is up round it
            yield return Frames(30);
            Debug.Log("[968 shots] " + EcoDebug.SkipToNextSeason()); // the green season
            PeopleView.DebugSetHour(12f);
            sim.State.overgrowth = 0.6f;
            yield return WaitAtMost(() => UnityEngine.Object.FindFirstObjectByType<MessProps>()?.WeedCount > 0, 5f); yield return Frames(30);
            var mp = Object.FindFirstObjectByType<MessProps>();
            Assert.IsNotNull(mp);
            yield return Look("spring", mp);
            for (int i = 0; i < 3; i++) Debug.Log("[968 shots] " + EcoDebug.SkipToNextSeason()); // deep winter
            PeopleView.DebugSetHour(12f);
            sim.State.overgrowth = 0.6f;
            yield return WaitAtMost(() => UnityEngine.Object.FindFirstObjectByType<MessProps>()?.WeedCount > 0, 5f); yield return Frames(30);
            yield return Look("winter", mp);
            ShowMeDirector.BubblesOn = true;
            CloseSlice();
        }
    }
}
