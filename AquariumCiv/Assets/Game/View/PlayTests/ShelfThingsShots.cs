using System.Collections;
using System.IO;
using AquariumCiv.GameUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#1118 the things on the Keeper's shelf for the eye: Temp/agent/shelf-*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("ShelfThingsShots")]
    public class ShelfThingsShots : PlayTestBase
    {
        public override void Setup() { base.Setup(); Directory.CreateDirectory(Shots); }
        public override void TearDown() { ShelfThings.DebugHide = false; ShelfThings.DebugLevel = 0; base.TearDown(); }

        static BoxCamera Rig => Camera.main.GetComponent<BoxCamera>();

        static IEnumerator Pose(float yaw, float pitch, float zoom, Vector3 at)
        {
            CampFrameView.Auto = false;
            Rig.minZoom = 0.05f;
            Rig.target = at; Rig.yaw = yaw; Rig.pitch = pitch; Rig.zoom = zoom; Rig.Apply();
            yield return Frames(4);
        }
        static readonly Vector3 Home = new(0f, 1f, Land.CZ);

        IEnumerator Hour(float h) { PeopleView.DebugSetHour(h); yield return new WaitForSecondsRealtime(0.4f); }

        [UnityTest, Timeout(600000)]
        public IEnumerator Look()
        {
            yield return OpenBox(BoxStage.Town, 7);
            DayLightDriver.DebugPauseClock(true);
            yield return Hour(12f);
            yield return Pose(28f, 34f, 1f, Home); yield return Shot("shelf-noon");
            yield return Hour(18.5f); yield return Shot("shelf-dusk");
            yield return Hour(23f); yield return Shot("shelf-night");
            yield return Hour(12f);
            yield return Pose(0f, 34f, 1f, Home); yield return Shot("shelf-front");
            yield return Pose(28f, 24f, 0.42f, new Vector3(3.2f, 5.2f, 4.4f)); yield return Shot("shelf-plant");
            yield return Pose(28f, 24f, 0.42f, new Vector3(4.1f, 0.4f, 1.3f)); yield return Shot("shelf-tools");
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Angles()
        {
            yield return OpenBox(BoxStage.Camp, 7);
            DayLightDriver.DebugPauseClock(true);
            yield return Hour(12f);
            yield return Pose(28f, 34f, 1f, Home); yield return Shot("shelf-camp");
            yield return Pose(-30f, 24f, 1f, Home); yield return Shot("shelf-right");
            yield return Pose(55f, 24f, 1.3f, Home); yield return Shot("shelf-left-wide");
            yield return Pose(28f, 68f, 1f, Home); yield return Shot("shelf-top");
            yield return Pose(-30f, 14f, 0.2f, new Vector3(2.4f, 1f, 3f)); yield return new WaitForSecondsRealtime(0.5f); yield return Shot("shelf-corner-low");
            GameHud.Instance.SetHand(GameHud.KitTool.Mister);
            yield return Pose(28f, 34f, 1f, Home); yield return Shot("shelf-mister-in-hand");
        }

        /// <summary>The last moment: the things make room for the new box, then come back beside it. And the shelf view.</summary>
        [UnityTest, Timeout(600000)]
        public IEnumerator Ending()
        {
            yield return OpenBox(BoxStage.Town, 7);
            var c = BoxCompleteController.Instance;
            Debug.Log("[1118] " + BoxCompleteController.DebugMoment());
            yield return Until(() => c.Playing, 5f, "the last moment");
            c.Director.HurryFactor = 3f; MomentPlayer.DebugHoldHurry = true;
            try
            {
                yield return Until(() => c.PickerOpen, 120f, "the picker");
                yield return Frames(20); yield return Shot("shelf-ending-picker");
                BoxCompleteController.DebugPicker();
                yield return Until(() => c.Director.CurrentBeat?.id == "newbox" || !c.Playing, 120f, "the new box");
                yield return Frames(30); yield return Shot("shelf-ending-newbox");
                yield return Until(() => !c.Playing, 90f, "the end");
            }
            finally { MomentPlayer.DebugHoldHurry = false; }
            yield return Until(() => ShelfThings.Instance.AsideNow <= 0f, 5f, "the things are back");
            yield return new WaitForSecondsRealtime(1f); yield return Shot("shelf-ending-box2");
            Assert.AreEqual(3, ShelfThings.Instance.Level, "the wall is kept");
            Debug.Log("[1118] " + BoxCompleteController.DebugShelf());
            yield return new WaitForSecondsRealtime(1f); yield return Shot("shelf-ending-shelfview");
        }

        /// <summary>The motion, for the owner's sign-off: frames at 20 a second of game time.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator Motion()
        {
            yield return OpenBox(BoxStage.Town, 7);
            DayLightDriver.DebugPauseClock(true);
            yield return Hour(12f);
            foreach (var (name, at, zoom) in new[] { ("wall", new Vector3(0.9f, 5.2f, 4.6f), 0.75f), ("tea", new Vector3(4.05f, 0.9f, 0.4f), 0.3f) })
            {
                string dir = Shots + "shelf-motion-" + name;
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
                Directory.CreateDirectory(dir);
                yield return Pose(28f, 24f, zoom, at);
                yield return Frames(20); // the first frames still settle
                yield return Pose(28f, 24f, zoom, at);
                Rig.enabled = false; // or it eases back inside the player's limits
                Time.captureFramerate = 20;
                try { for (int i = 0; i < 160; i++) { yield return new WaitForEndOfFrame(); Save(dir + $"/{i:000}.png"); } }
                finally { Time.captureFramerate = 0; Rig.enabled = true; }
            }
        }

        static void Save(string path)
        {
            var full = ScreenCapture.CaptureScreenshotAsTexture();
            int w = 590, h = 1278;
            var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); // the capture is already sRGB
            Graphics.Blit(full, rt);
            var was = RenderTexture.active; RenderTexture.active = rt;
            var small = new Texture2D(w, h, TextureFormat.RGB24, false, true);
            small.ReadPixels(new Rect(0, 0, w, h), 0, 0); small.Apply();
            RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, small.EncodeToPNG());
            Object.Destroy(full); Object.Destroy(small);
        }
    }
}
