using System.Collections;
using System.IO;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #963 (feedback#132): the mister's spray starts at the finger and falls to the land or water below it, at the default camera
    /// on a 750x1334 phone. Shots for the owner's look (Explicit): <c>bash Tools/shot.sh MistFallShots.Land_FallsBelowTheFinger</c> and
    /// <c>MistFallShots.Pond_FallsAndSplashes</c>. Out: Temp/agent/963/ (stills, a frame run for a gif, and where the finger was).
    /// </summary>
    [Explicit("Shots for the owner's sign-off (#963): run one with Tools/shot.sh"), Category("EcoMistView")]
    public class MistFallShots : PlayTestBase
    {
        const int W = 750, H = 1334;
        static string Out => Shots + "963/";

        IEnumerator OpenWithMister()
        {
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(W, H, seed: 4242);
            GameUiPanel.AcceptInputUnfocused(true);
            Assert.IsTrue(GameClock.Instance.Sim.EcologyOn, "a living-land box");
            PeopleView.DebugSetHour(10f);
            var hud = GameHud.Instance;
            if (hud.CleanMode) hud.SetCleanMode(false);
            hud.SetHand(GameHud.KitTool.Mister);
            yield return Frames(10);
            Assert.AreEqual(GameHud.KitTool.Mister, hud.Hand, "the mister in hand");
            Directory.CreateDirectory(Out);
        }

        /// <summary>Holds a finger at <paramref name="finger"/>: a still the moment the first drops are mid-fall, a frame run, and a still of
        /// the spray landing (the splash) once it has run a while. Writes where the finger, nozzle and landing are on screen.</summary>
        IEnumerator HoldAndShoot(Vector2 finger, string name)
        {
            var box = Object.FindAnyObjectByType<BoxView>();
            var mist = EcoMistView.Instance;
            Assert.IsTrue(mist.Aim(finger, out var land, out var nozzle), "the finger is over the land");
            int id = touchId++;
            BeginTouch(id, finger, queueEventOnly: true);
            void Wobble() => MoveTouch(id, finger + new Vector2(Mathf.Sin(Time.unscaledTime * 9f), 0f), delta: Vector2.zero, queueEventOnly: true);
            float t = 0f;
            while (!mist.Spraying) { Assert.Less(t, 2f, "the mister sprays within 2 s of the press"); t += Time.unscaledDeltaTime; Wobble(); yield return null; }
            // the first drops are on their way down: none has reached the land yet (the fastest falls in FallSeconds at the top speed)
            for (int i = 0; i < 4; i++) { Wobble(); yield return null; }
            yield return Shot(Out + name + "_1_midfall");
            int f = 0; float t0 = Time.unscaledTime;
            while (Time.unscaledTime - t0 < 1.2f)
            {
                Wobble(); yield return null;
                if ((f++ % 2) == 0) ScreenCapture.CaptureScreenshot(Out + $"{name}_frames_{f:000}.png");
            }
            yield return Shot(Out + name + "_2_landing");
            var c = Camera.main;
            Vector3 S(Vector3 local) => c.WorldToScreenPoint(box.transform.TransformPoint(local));
            var sn = S(mist.LastNozzle); var sl = S(mist.LastMist);
            string line = $"[963] {name}: finger {finger} | nozzle on screen ({sn.x:0},{sn.y:0}) | lands ({sl.x:0},{sl.y:0}) | fall {mist.FallHeight:0.00} u, "
                        + $"{(finger.y - sl.y) / Screen.height:P0} of the screen height below the finger | over water {mist.OverWater} | zoom {c.GetComponent<BoxCamera>().zoom:0.00} | " + mist.AimWhy;
            Debug.Log(line);
            File.AppendAllText(Out + "where.txt", line + "\n");
            Assert.That(sn.y - sl.y, Is.GreaterThan(0.05f * Screen.height), "the fall reads: it spans 5 % of the screen at least");
            if (!mist.ByTheGlass) Assert.That(Vector2.Distance(new Vector2(sn.x, sn.y), finger), Is.LessThan(0.02f * Screen.height), "the spray starts at the finger");
            else Assert.That(Vector2.Distance(new Vector2(sl.x, sl.y), finger), Is.LessThan(0.03f * Screen.height), "by the front glass it lands on the spot touched (owner's option A)");
            Assert.That(sn.y, Is.GreaterThanOrEqualTo(finger.y - 0.02f * Screen.height), "and never starts below the finger");
            EndTouch(id, finger, delta: Vector2.zero, queueEventOnly: true);
            yield return Frames(30);
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Land_FallsBelowTheFinger()
        {
            yield return OpenWithMister();
            var sim = GameClock.Instance.Sim;
            var mist = EcoMistView.Instance;
            var map = sim.Settlement.Map;
            Assert.IsTrue(mist.FingerFor(map.greenX + 0.6f, map.greenZ - 0.2f, out var finger), "a finger whose spray lands by the camp's green");
            yield return Shot(Out + "land_0_before");
            yield return HoldAndShoot(finger, "land");
            Assert.IsFalse(mist.OverWater, "on the land");
            CloseSlice();
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Pond_FallsAndSplashes()
        {
            yield return OpenWithMister();
            var box = Object.FindAnyObjectByType<BoxView>();
            var mist = EcoMistView.Instance;
            var rig = Camera.main.GetComponent<BoxCamera>();
            var (t0, y0, p0, z0) = (rig.target, rig.yaw, rig.pitch, rig.zoom);
            Debug.Log("[963] " + EcoDebug.WaterBreaksNow());
            yield return Until(() => box.layout.eco.pondCells > 0, 10f, "a pond");
            var fw = FirstWaterView.Instance;
            yield return WaitAtMost(() => fw == null || !fw.Playing, 20f); // the first water's moment plays out
            yield return WaitAtMost(() => !rig.IsFlying, 5f);
            rig.EaseTo(t0, y0, p0, z0, 0.01f); // back to the default view the shots are about
            yield return WaitAtMost(() => !rig.IsFlying, 3f);
            yield return Frames(20);
            float x = 0f, z = 0f;
            bool found = fw != null && fw.PondSpot(out x, out z) && box.WaterDrawnAt(x, z);
            if (!found)
            {
                float sx = 0f, sz = 0f; int n = 0;
                for (int c = 0; c < AquariumCiv.Sim.Settle.SiteMap.N; c++) { float cx = AquariumCiv.Sim.Settle.SiteMap.CXc(c), cz = AquariumCiv.Sim.Settle.SiteMap.CZc(c); if (box.WaterDrawnAt(cx, cz)) { sx += cx; sz += cz; n++; } }
                Assert.Greater(n, 3, "a pond is drawn");
                x = sx / n; z = sz / n;
                found = box.WaterDrawnAt(x, z);
                for (int c = 0; !found && c < AquariumCiv.Sim.Settle.SiteMap.N; c++) { float cx = AquariumCiv.Sim.Settle.SiteMap.CXc(c), cz = AquariumCiv.Sim.Settle.SiteMap.CZc(c); if (box.WaterDrawnAt(cx, cz)) { x = cx; z = cz; found = true; } }
            }
            Assert.IsTrue(found, "a point on the drawn pond");
            // the spray lands below the finger on screen, so a far bit of the pond may have no finger that reaches it (the finger would sit
            // past the back glass): take the pond spot first, then the drawn water cells from the front back, the first one a finger reaches
            bool reach = mist.FingerFor(x, z, out var finger);
            if (!reach)
            {
                var cells = new System.Collections.Generic.List<(float x, float z)>();
                for (int c = 0; c < AquariumCiv.Sim.Settle.SiteMap.N; c++) { float cx = AquariumCiv.Sim.Settle.SiteMap.CXc(c), cz = AquariumCiv.Sim.Settle.SiteMap.CZc(c); if (box.WaterDrawnAt(cx, cz)) cells.Add((cx, cz)); }
                cells.Sort((a, b) => a.z.CompareTo(b.z));
                for (int i = 0; !reach && i < cells.Count; i += 3) { x = cells[i].x; z = cells[i].z; reach = mist.FingerFor(x, z, out finger) && box.WaterDrawnAt(x, z); }
            }
            Assert.IsTrue(reach, "a finger whose spray lands on the pond");
            yield return Shot(Out + "pond_0_before");
            yield return HoldAndShoot(finger, "pond");
            Assert.IsTrue(mist.OverWater, "the spray lands on the pond and splashes there");
            CloseSlice();
        }
    }
}
