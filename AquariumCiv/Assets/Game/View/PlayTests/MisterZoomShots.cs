using System.Collections;
using System.IO;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Lighting;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #1050 (feedback#148): the mister's fall goes with the zoom (6% of the screen height close in, 1.5% at the farthest, where the
    /// water lands about under the finger), and a drag wets the whole way the finger went, wider when zoomed out. Shots for the owner's
    /// look (Explicit): <c>bash Tools/shot.sh MisterZoomShots.Fall_ByZoom</c> and <c>MisterZoomShots.Drag_WetsTheWay</c>.
    /// Out: Temp/agent/1050/ (stills and where.txt with the measured fall and band).
    /// </summary>
    [Explicit("Shots for the owner's sign-off (#1050): run one with Tools/shot.sh"), Category("EcoMistView")]
    public class MisterZoomShots : PlayTestBase
    {
        const int W = 750, H = 1334;
        static string Out => Shots + "1050/";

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

        /// <summary>The camera at <paramref name="zoom"/>, looking at box-local (x, z).</summary>
        static IEnumerator ZoomTo(float zoom, float x, float z)
        {
            var rig = Camera.main.GetComponent<BoxCamera>();
            var box = Object.FindAnyObjectByType<BoxView>();
            yield return WaitAtMost(() => !rig.IsFlying, 5f);
            rig.EaseTo(box.transform.TransformPoint(box.land.OnGround(x, z)), rig.yaw, rig.pitch, zoom, 0.01f);
            yield return Until(() => !rig.IsFlying, 3f, "the camera settles");
            yield return Frames(20);
        }

        static void Log(string line) { Debug.Log("[1050] " + line); File.AppendAllText(Out + "where.txt", line + "\n"); }

        IEnumerator HoldAt(Vector2 finger, string name, float zoom)
        {
            var box = Object.FindAnyObjectByType<BoxView>();
            var mist = EcoMistView.Instance;
            int id = touchId++;
            BeginTouch(id, finger, queueEventOnly: true);
            void Wobble() => MoveTouch(id, finger + new Vector2(Mathf.Sin(Time.unscaledTime * 9f), 0f), delta: Vector2.zero, queueEventOnly: true);
            float t = 0f;
            while (!mist.Spraying) { Assert.Less(t, 2f, "the mister sprays within 2 s of the press"); t += Time.unscaledDeltaTime; Wobble(); yield return null; }
            for (int i = 0; i < 40; i++) { Wobble(); yield return null; }
            yield return Shot(Out + name);
            var c = Camera.main;
            Vector3 S(Vector3 local) => c.WorldToScreenPoint(box.transform.TransformPoint(local));
            var sn = S(mist.LastNozzle); var sl = S(mist.LastMist);
            float share = (sn.y - sl.y) / Screen.height, off = Vector2.Distance(finger, new Vector2(sl.x, sl.y)) / Screen.height;
            Log($"{name}: zoom {c.GetComponent<BoxCamera>().zoom:0.00} | fall {mist.FallHeight:0.00} u = {share:P1} of the screen height (asked {mist.FallShare:P1}) | lands {off:P1} of the screen from the finger | by the glass {mist.ByTheGlass} | {mist.AimWhy}");
            EndTouch(id, finger, delta: Vector2.zero, queueEventOnly: true);
            yield return Frames(30);
            Assert.AreEqual(MistFall.ShareForZoom(zoom), mist.FallShare, 1e-4f);
            if (!mist.ByTheGlass) Assert.AreEqual(mist.FallShare, share, 0.006f, "the fall spans the zoom's share of the screen");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator Fall_ByZoom()
        {
            yield return OpenWithMister();
            var map = GameClock.Instance.Sim.Settlement.Map;
            float x = map.greenX + 0.6f, z = map.greenZ - 0.2f;
            var mist = EcoMistView.Instance;
            foreach (var (zoom, name) in new[] { (MistFall.ZoomNear, "fall_near"), (1f, "fall_box"), (MistFall.ZoomFar, "fall_far") })
            {
                yield return ZoomTo(zoom, x, z);
                Assert.IsTrue(mist.FingerFor(x, z, out var finger), "a finger whose spray lands by the camp's green");
                yield return HoldAt(finger, name, zoom);
            }
            CloseSlice();
        }

        /// <summary>Drags the finger across the land in one quick stroke, then checks the sim's wet ground along the way it landed.</summary>
        IEnumerator Drag(string name, float zoom, float x0, float x1, float z)
        {
            var sim = GameClock.Instance.Sim;
            var mist = EcoMistView.Instance;
            Assert.IsTrue(mist.FingerFor(x0, z, out var a), "a finger for the stroke's start");
            Assert.IsTrue(mist.FingerFor(x1, z, out var b), "a finger for the stroke's end");
            int id = touchId++;
            BeginTouch(id, a, queueEventOnly: true);
            float t = 0f;
            while (!mist.Misting) { Assert.Less(t, 2f, "the mister starts within 2 s of the press"); t += Time.unscaledDeltaTime; MoveTouch(id, a + new Vector2(Mathf.Sin(Time.unscaledTime * 9f), 0f), delta: Vector2.zero, queueEventOnly: true); yield return null; }
            float t0 = Time.unscaledTime, dur = 0.8f; // a quick sweep: the old pulses left round patches with dry ground between
            var last = a;
            while (Time.unscaledTime - t0 < dur)
            {
                var p = Vector2.Lerp(a, b, (Time.unscaledTime - t0) / dur);
                MoveTouch(id, p, delta: p - last, queueEventOnly: true); last = p;
                yield return null;
            }
            for (int i = 0; i < 20; i++) { MoveTouch(id, b, delta: Vector2.zero, queueEventOnly: true); yield return null; }
            EndTouch(id, b, delta: Vector2.zero, queueEventOnly: true);
            yield return Frames(40);
            yield return Shot(Out + name);
            // the landed way: every cell along it is wet; and how wide the band is across it, at its middle
            int dry = 0, n = 0;
            for (float px = x0 + 0.2f; px <= x1 - 0.2f; px += SiteMap.Cell, n++)
                if (sim.EcoWetAt(Cell(px, z)) < 0.2f) dry++;
            float xm = (x0 + x1) * 0.5f, width = 0f;
            for (float dz = -2f; dz <= 2f; dz += SiteMap.Cell) if (sim.EcoWetAt(Cell(xm, z + dz)) > 0.05f) width += SiteMap.Cell;
            Log($"{name}: zoom {zoom:0.00} | stroke x {x0:0.00}..{x1:0.00} at z {z:0.00} | {dry} dry of {n} cells along it | band {width:0.00} u wide | reach x{mist.LastReach:0.00} | pulses {mist.MistPulses}");
            Assert.AreEqual(0, dry, "a drag wets the whole way: no dry gaps");
            BandWidth = width;
        }

        /// <summary>Some finger's spray lands within the smallest mist's reach of the spot.</summary>
        static bool Reached(EcoMistView mist, float x, float z) =>
            mist.FingerFor(x, z, out var f) || (mist.Aim(f, out var l, out _) && new Vector2(l.x - x, l.z - z).magnitude < 0.35f); // half of the smallest mist's reach

        /// <summary>The slow way, for the few spots <see cref="Reached"/> misses (a hill's shoulder, a corner): any finger round the spot.</summary>
        static bool Searched(EcoMistView mist, Vector2 at, float x, float z)
        {
            for (int j = -2; j <= 12; j++)
                for (int i = -4; i <= 4; i++)
                    if (mist.Aim(at + new Vector2(i, j) * (Screen.height * 0.008f), out var l, out _) && new Vector2(l.x - x, l.z - z).magnitude < 0.4f) return true;
            return false;
        }

        /// <summary>#1083: over the zooms, turns and tilts, how much of the land on screen no finger can rain on, before and after; and a still
        /// of the spray at the far glass.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Back_CanBeRainedOn()
        {
            yield return OpenWithMister();
            var box = Object.FindAnyObjectByType<BoxView>(); var rig = Camera.main.GetComponent<BoxCamera>(); var mist = EcoMistView.Instance;
            int worst = 0;
            try
            {
                foreach (float zoom in new[] { 0.45f, 0.8f, 1f, 1.3f })
                    foreach (float yaw in new[] { -30f, 0f, 30f })
                        foreach (float pitch in new[] { 26f, 40f })
                        {
                            rig.EaseTo(box.transform.TransformPoint(box.land.OnGround(0f, zoom < 0.6f ? Land.ZMax - 0.8f : 0f)), yaw, pitch, zoom, 0.01f);
                            yield return Until(() => !rig.IsFlying, 3f, "the camera settles");
                            yield return Frames(3);
                            int seen = 0, was = 0, now = 0;
                            for (float x = -Land.HX + 0.1f; x < Land.HX; x += 0.2f)
                                for (float z = Land.ZMin + 0.1f; z < Land.ZMax; z += 0.2f)
                                {
                                    var s = Camera.main.WorldToScreenPoint(box.transform.TransformPoint(box.land.OnGround(x, z)));
                                    if (s.x < 10 || s.x > Screen.width - 10 || s.y < Screen.height * 0.13f || s.y > Screen.height * 0.88f) continue;
                                    seen++;
                                    EcoMistView.OverTheBack = false; if (!Reached(mist, x, z)) was++;
                                    EcoMistView.OverTheBack = true; if (!Reached(mist, x, z) && !Searched(mist, new Vector2(s.x, s.y), x, z)) { now++; bool any = mist.FingerFor(x, z, out var f) | mist.Aim(f, out var l, out _); Log($"  left: ({x:0.0},{z:0.0}) {(any ? $"off by {new Vector2(l.x - x, l.z - z).magnitude:0.00} at ({l.x:0.00},{l.z:0.00})" : "no aim")} {mist.AimWhy}"); }
                                }
                            worst = Mathf.Max(worst, now);
                            Log($"back: zoom {rig.zoom:0.00} yaw {rig.yaw:0} pitch {rig.pitch:0} | {seen} spots on screen | out of reach before {was}, now {now}");
                        }
            }
            finally { EcoMistView.OverTheBack = true; }
            yield return ZoomTo(1f, 0f, 0f);
            Assert.IsTrue(mist.FingerFor(0.3f, Land.ZMax - 0.1f, out var finger), "a finger that rains on the far edge");
            int id = touchId++;
            BeginTouch(id, finger, queueEventOnly: true);
            for (int i = 0; i < 90; i++) { MoveTouch(id, finger + new Vector2(Mathf.Sin(i * 0.4f), 0f), delta: Vector2.zero, queueEventOnly: true); yield return null; }
            yield return Shot(Out + "back_rain");
            bool sprayed = mist.Spraying; var at = mist.LastMist;
            EndTouch(id, finger, delta: Vector2.zero, queueEventOnly: true);
            yield return Frames(10);
            Assert.IsTrue(sprayed, "a real finger there sprays");
            Assert.Greater(at.z, Land.ZMax - 0.25f, "and it lands at the far edge");
            Assert.AreEqual(0, worst, "land on screen no finger can rain on");
            CloseSlice();
        }

        /// <summary>#1093: the spray by the front pane and by the right one, low and close: nothing of it is drawn outside.</summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Glass_KeepsTheRainIn()
        {
            yield return OpenWithMister();
            var box = Object.FindAnyObjectByType<BoxView>(); var rig = Camera.main.GetComponent<BoxCamera>(); var mist = EcoMistView.Instance;
            foreach (var (name, x, z, yaw) in new[] { ("front", 0f, Land.ZMin + 0.12f, 0f), ("right", Land.HX - 0.12f, 0f, -30f) })
            {
                rig.EaseTo(box.transform.TransformPoint(box.land.OnGround(x, z)), yaw, 26f, 0.5f, 0.01f);
                yield return Until(() => !rig.IsFlying, 3f, "the camera settles");
                yield return Frames(10);
                Assert.IsTrue(mist.FingerFor(x, z, out var finger), "a finger that rains by the " + name + " glass");
                int id = touchId++;
                BeginTouch(id, finger, queueEventOnly: true);
                for (int i = 0; i < 90; i++) { MoveTouch(id, finger + new Vector2(Mathf.Sin(i * 0.4f), 0f), delta: Vector2.zero, queueEventOnly: true); yield return null; }
                Assert.IsTrue(mist.Spraying, "it sprays");
                yield return Shot(Out + "glass-" + name + "-after");
                Vector3 a = box.transform.TransformPoint(new Vector3(-Land.HX, 0f, Land.ZMin)), b = box.transform.TransformPoint(new Vector3(Land.HX, 0f, Land.ZMax));
                var parts = mist.GetComponentsInChildren<ParticleSystemRenderer>();
                Assert.GreaterOrEqual(parts.Length, 3, "the drops, the flecks and the haze");
                foreach (var r in parts)
                {
                    var v = r.sharedMaterial.GetVector("_Inside");
                    Assert.AreEqual(Mathf.Min(a.x, b.x), v.x, 1e-3f, r.name); Assert.AreEqual(Mathf.Min(a.z, b.z), v.y, 1e-3f, r.name);
                    Assert.AreEqual(Mathf.Max(a.x, b.x), v.z, 1e-3f, r.name); Assert.AreEqual(Mathf.Max(a.z, b.z), v.w, 1e-3f, r.name);
                }
                EndTouch(id, finger, delta: Vector2.zero, queueEventOnly: true);
                yield return Frames(20);
            }
            CloseSlice();
        }

        float BandWidth;
        static int Cell(float x, float z) => SiteMap.Index(Mathf.Clamp((int)((x - SiteMap.X0) / SiteMap.Cell), 0, SiteMap.NX - 1), Mathf.Clamp((int)((z - SiteMap.Z0) / SiteMap.Cell), 0, SiteMap.NZ - 1));

        [UnityTest, Timeout(300000)]
        public IEnumerator Drag_WetsTheWay()
        {
            yield return OpenWithMister();
            var map = GameClock.Instance.Sim.Settlement.Map;
            float x = map.greenX, z = map.greenZ - 0.9f;
            yield return ZoomTo(MistFall.ZoomNear + 0.15f, x, z);
            yield return Shot(Out + "drag_near_0_before");
            yield return Drag("drag_near_1_after", MistFall.ZoomNear + 0.15f, x - 0.8f, x + 0.8f, z);
            float near = BandWidth;
            z = map.greenZ + 0.9f;
            yield return ZoomTo(MistFall.ZoomFar, x, z);
            yield return Shot(Out + "drag_far_0_before");
            yield return Drag("drag_far_1_after", MistFall.ZoomFar, x - 1.5f, x + 1.5f, z);
            Assert.Greater(BandWidth, near * 1.3f, "zoomed out the wet band is clearly wider");
            CloseSlice();
        }
    }
}
