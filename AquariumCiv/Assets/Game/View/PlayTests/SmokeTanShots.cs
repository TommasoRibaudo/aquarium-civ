// #878 look-first shots: the chimney smokehouse and the tanner's house in a town, by day, a use playing, and at night.
//   bash Tools/shot.sh SmokeTanShots.Town      Files: Temp/agent/878-*.png.
using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Explicit("shots: bash Tools/shot.sh SmokeTanShots.Town")]
    public class SmokeTanShots : PlayTestBase
    {
        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); }

        [TearDown]
        public void Restore() { DayLightDriver.DebugPauseClock(false); }

        /// <summary>The camera close on a lot (box space) from a ground direction, the rig off while the shot is taken (HousePieceShots.Look).</summary>
        IEnumerator Look(string name, bool smoke, float yawTurn = 30f, float zoom = 0.1f)
        {
            var sim = GameClock.Instance.Sim;
            var l = smoke ? sim.Settlement.Smokehouse() : sim.Settlement.Tannery();
            Assert.IsNotNull(l, smoke ? "a smokehouse lot" : "a tannery lot");
            var box = Object.FindAnyObjectByType<BoxView>();
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch);
            rig.enabled = false;
            rig.minZoom = 0.03f;
            rig.target = box.transform.TransformPoint(new Vector3(l.x, box.land.Height(l.x, l.z) + 0.1f, l.z));
            var from = new Vector2(-l.x, -l.z).normalized; // from the middle of the box out to the lot: its front faces the town
            float r = yawTurn * Mathf.Deg2Rad, c = Mathf.Cos(r), sn = Mathf.Sin(r);
            rig.zoom = zoom; rig.yaw = CampLife.YawFor(new Vector2(from.x * c - from.y * sn, from.x * sn + from.y * c)); rig.pitch = 22f;
            rig.Apply();
            yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch;
            rig.enabled = true; rig.Apply();
            CampFrameView.Auto = true;
        }

        /// <summary>A building cheat ("Smokehouse now", "Tannery now"): the box rebuilt, the camera's flight to it over (no fixed wait).</summary>
        IEnumerator Building(string what, string r)
        {
            Debug.Log($"[878 shot] {what}: {r}");
            yield return Frames(3);
            var rig = Camera.main.GetComponent<BoxCamera>();
            yield return WaitAtMost(() => rig == null || !rig.IsFlying, 6f);
        }

        static CampScene SceneOf(CampUse use)
        {
            var pv = PeopleView.Find();
            CampScene r = null;
            if (pv != null && pv.Camp != null) foreach (var s in pv.Camp.Scenes) if (s.use == use) r = s;
            return r;
        }

        /// <summary>A B91 use cheat: its scene starts, then plays until its beat (the scene's mark a, else <paramref name="into"/> s of the
        /// camp clock) so the shot catches the use itself, not the walk to it.</summary>
        IEnumerator Use(string name, float into)
        {
            Debug.Log($"[878 shot] {name}: {CampCheats.SmokeTanUse(name)}");
            var use = SmokeTanBeats.UseOf[name];
            yield return Until(() => SceneOf(use) != null, 5f, name + "'s scene");
            var s = SceneOf(use);
            var camp = PeopleView.Find().Camp;
            float at = s.a > 0f ? s.a : into;
            yield return WaitAtMost(() => SceneOf(use) != s || camp.Clock - s.t0 >= at, 15f);
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Town()
        {
            yield return OpenBox(BoxStage.Town, 7, livingLand: true);
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(10.5f);
            yield return Building("smokehouse", CampCheats.SmokehouseNow());
            yield return Look("878-smokehouse-day", true); yield return Look("878-smokehouse-day-side", true, -60f);
            yield return Use("Hang the rods now", 3f);
            yield return Look("878-smokehouse-hang", true, 0f, 0.08f);
            yield return Use("Feed the smoke now", 3f);
            var fr = FishRackView.Instance;
            yield return WaitAtMost(() => fr == null || fr.ChimneySmoking, 3f);
            Debug.Log($"[878 shot] chimney: view {(fr != null)} smoking {fr?.ChimneySmoking} puffs {fr?.SmokePuffs} hide '{fr?.HideWhy}' eco {GameClock.Instance.Sim.EcologyOn} fishOnRack {GameClock.Instance.Sim.FishOnRack}");
            yield return Look("878-smokehouse-feed", true, 0f, 0.08f);
            yield return Building("tannery", CampCheats.TanneryNow());
            yield return Look("878-tannery-day", false); yield return Look("878-tannery-day-side", false, -60f);
            yield return Use("Scrape at the beam now", 3f);
            yield return Look("878-tannery-beam", false, 0f, 0.08f);
            PeopleView.DebugSetHour(21.5f);
            yield return WaitAtMost(() => PeopleView.Find().ViewHour >= 21.4f, 3f);
            yield return new WaitForSecondsRealtime(1f); // the lamps come up
            yield return Look("878-tannery-night", false);
            yield return Building("smokehouse", CampCheats.SmokehouseNow());
            yield return Look("878-smokehouse-night", true);
            Debug.Log("[878 shot] " + CampCheats.SmokeTanStatus());
            AssertNoErrors("878 shots");
            CloseSlice();
        }
    }
}
