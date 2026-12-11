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
    /// <summary>#968 looks: each weed option (blades, A dead tangle, B wilted dock, C creeping mat) beside the grass, close and at the home view,
    /// in summer and in winter. Shots (1179x2556) to Temp/agent/968/&lt;season&gt;_&lt;look&gt;_*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("WeedShots")]
    public class WeedShots968 : PlayTestBase
    {
        static readonly string Dir = UnityEngine.Application.dataPath + "/../Temp/agent/968/";
        static readonly string[] Tags = { "0-blades", "A-tangle", "B-wilt", "C-creeper" };

        static IEnumerator Grab(string name)
        {
            Directory.CreateDirectory(Dir);
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Dir + name + ".png", t.EncodeToPNG());
            Object.Destroy(t);
        }

        IEnumerator Looks(string season, MessProps mp)
        {
            var rig = Camera.main.GetComponent<BoxCamera>();
            Vector3 at = default, one = default; int found = 0;
            foreach (var r in mp.GetComponentsInChildren<Renderer>()) if (r.name.StartsWith("Weeds")) { if (found == 0) one = r.transform.position; at += r.transform.position; found++; }
            if (found > 0) at /= found; // the middle of the patches
            Assert.Greater(found, 0, "a weed patch stands");
            float yaw = rig.yaw, pitch = rig.pitch;
            for (int look = 0; look < Tags.Length; look++)
            {
                MessProps.WeedLook = look;
                yield return null; yield return null;
                rig.EaseTo(at, yaw, pitch, 0.5f, 0.01f);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Grab($"{season}_{Tags[look]}_close");
                rig.EaseTo(one, yaw, pitch, 0.12f, 0.01f);
                yield return new WaitForSecondsRealtime(1.5f);
                yield return Grab($"{season}_{Tags[look]}_patch");
            }
            MessProps.WeedLook = 0;
            Debug.Log($"[968 shots] {season}: {SeasonLook.Word(GameClock.Instance.ActiveSim.State.month)}");
        }

        [UnityTest, Timeout(400000)]
        public IEnumerator Options()
        {
            ShowMeDirector.BubblesOn = false;
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1179, 2556, seed: 4242);
            var sim = GameClock.Instance.ActiveSim;
            Debug.Log("[968 shots] " + CampCheats.StageCamp(11f, 4)); // a lived-in camp: the grass is up round it
            yield return new WaitForSecondsRealtime(2f);
            Debug.Log("[968 shots] " + EcoDebug.SkipToNextSeason()); // the green season
            PeopleView.DebugSetHour(12f);
            sim.State.overgrowth = 0.6f;
            yield return new WaitForSecondsRealtime(3f);
            var mp = Object.FindFirstObjectByType<MessProps>();
            Assert.IsNotNull(mp);
            yield return Looks("summer", mp);
            Debug.Log("[968 shots] " + EcoDebug.SkipToNextSeason());
            Debug.Log("[968 shots] " + EcoDebug.SkipToNextSeason());
            Debug.Log("[968 shots] " + EcoDebug.SkipToNextSeason()); // winter
            PeopleView.DebugSetHour(12f);
            sim.State.overgrowth = 0.6f;
            yield return new WaitForSecondsRealtime(3f);
            yield return Looks("winter", mp);
            ShowMeDirector.BubblesOn = true;
            CloseSlice();
        }
    }
}
