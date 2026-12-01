using System.Collections;
using System.IO;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#860: the lumber mill (design B, the owner's pick of 2026-12-01) in a grown village and in a town, for the owner's eye.
    /// Shots to Temp/agent/860/ingame_*.png. Explicit: bash Tools/shot.sh LumbermillShots.VillageAndTown</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("Shots")]
    public class LumbermillShots : PlayTestBase
    {
        static readonly string Dir = Application.dataPath + "/../Temp/agent/860/";

        static IEnumerator Snap(string name)
        {
            Directory.CreateDirectory(Dir);
            yield return new WaitForEndOfFrame();
            var t = ScreenCapture.CaptureScreenshotAsTexture();
            File.WriteAllBytes(Dir + name + ".png", t.EncodeToPNG());
            Object.Destroy(t);
        }

        IEnumerator AtTheMill(string name)
        {
            PeopleView.DebugSetHour(11f);
            yield return Frames(20);
            var box = Object.FindAnyObjectByType<BoxView>();
            var mill = box.layout.pieces.FirstOrDefault(p => p.kind == PieceKind.Lumbermill);
            Assert.IsNotNull(mill, name + ": a lumber mill stands");
            Fb5PassShots.Look(mill.Pos.x, mill.Pos.y, 0.3f, 46f);
            yield return Frames(45); // the camera is set at once (Look applies it); a few frames for the chunks and the light
            yield return Snap("ingame_" + name + "_close");
            Fb5PassShots.Look(mill.Pos.x, mill.Pos.y, 0.55f, 48f);
            yield return Frames(45);
            yield return Snap("ingame_" + name + "_village");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator VillageAndTown()
        {
            yield return OpenBox(BoxStage.Village, 7, livingLand: false, w: 1179, h: 2556);
            yield return AtTheMill("village");
            yield return OpenBox(BoxStage.Town, 7, livingLand: false, w: 1179, h: 2556);
            yield return AtTheMill("town");
        }
    }
}
