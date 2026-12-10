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

        static SmokeTanLot LotNow(bool smoke, out AquariumCiv.Sim.Settle.Lot l)
        {
            var sim = GameClock.Instance.Sim;
            l = smoke ? sim.Settlement.Smokehouse() : sim.Settlement.Tannery();
            Assert.IsNotNull(l, smoke ? "a smokehouse lot" : "a tannery lot");
            return SmokeTanBeats.LotOf(l.x, l.z, l.yaw, l.w, l.d);
        }

        /// <summary>The camera close on a lot (box space), the rig off while the shot is taken (HousePieceShots.Look). Round 2: framed in the
        /// lot's own frame: the camera stands on the lot's side <paramref name="toCam"/> (lot frame: x right, z back; (0, -1) = the front, the
        /// door side) and looks at <paramref name="focus"/> (a lot-frame point; null: the lot's middle).</summary>
        IEnumerator Look(string name, bool smoke, Vector2 toCam, float zoom = 0.1f, float pitch = 22f, Vector2? focus = null)
        {
            var lot = LotNow(smoke, out _);
            var box = Object.FindAnyObjectByType<BoxView>();
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch);
            rig.enabled = false;
            rig.minZoom = 0.03f;
            var at = focus is Vector2 f ? lot.At(f) : lot.mid;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.y) + 0.1f, at.y));
            rig.zoom = zoom; rig.yaw = CampLife.YawFor(lot.Dir(toCam.x, toCam.y)); rig.pitch = pitch;
            rig.Apply();
            yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch;
            rig.enabled = true; rig.Apply();
            CampFrameView.Auto = true;
        }

        static readonly Vector2 Front = new Vector2(0f, -1f), FrontLeft = new Vector2(-0.6f, -1f), FrontRight = new Vector2(0.7f, -1f);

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

        /// <summary>A B91 use cheat: its scene starts, then plays until the doer stands at <paramref name="spot"/> (lot frame, within 0.03 u)
        /// with the scene past its mark <paramref name="mark"/> (s.a, else s.b) so the shot catches the use itself, not the walk to it. Condition
        /// waits only (PlayTestRulesTests).</summary>
        IEnumerator Use(string name, bool smoke, Vector2 spot, bool markB = false)
        {
            Debug.Log($"[878 shot] {name}: {CampCheats.SmokeTanUse(name)}");
            var use = SmokeTanBeats.UseOf[name];
            yield return Until(() => SceneOf(use) != null, 5f, name + "'s scene");
            var s = SceneOf(use);
            var pv = PeopleView.Find();
            var camp = pv.Camp;
            var lot = LotNow(smoke, out _);
            var at = lot.At(spot);
            int key = s.keys[0];
            var who = key > 0 ? AquariumCiv.Life.PersonRef.Notable(key) : AquariumCiv.Life.PersonRef.Crowd(-key - 1);
            float mark = markB ? s.b : s.a;
            yield return Until(() => SceneOf(use) == s && camp.Clock - s.t0 >= mark && pv.TryGetDollPosition(who, out var p) && (p - at).magnitude < 0.03f
                , 45f, $"{name}: the doer at the spot past the mark");
            if (pv.TryGetDollTop(who, out var top))
            {
                var box = Object.FindAnyObjectByType<BoxView>();
                var local = box.transform.InverseTransformPoint(top);
                Debug.Log($"[878 shot] {name}: doer {who} head top {local.y - box.land.Height(at.x, at.y):0.000} u over the ground at the spot (lot scale {lot.k:0.00})");
            }
        }

        [UnityTest, Timeout(600000)]
        public IEnumerator Town()
        {
            yield return OpenBox(BoxStage.Town, 7, livingLand: true);
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(10.5f);
            yield return Building("smokehouse", CampCheats.SmokehouseNow());
            yield return Look("878-smokehouse-day", true, FrontRight, 0.08f, 48f); yield return Look("878-smokehouse-day-side", true, FrontLeft, 0.08f, 48f);
            yield return Use("Hang the rods now", true, SmokehouseB.HatchStand);
            yield return Look("878-smokehouse-hang", true, Front, 0.06f, 46f, SmokehouseB.HatchStand);
            yield return Use("Feed the smoke now", true, SmokehouseB.HatchStand);
            var fr = FishRackView.Instance;
            yield return Until(() => fr != null && fr.ChimneySmoking, 3f, "the chimney smokes during the feed");
            Debug.Log($"[878 shot] chimney: smoking {fr.ChimneySmoking} puffs {fr.SmokePuffs} hide '{fr.HideWhy}' eco {GameClock.Instance.Sim.EcologyOn} fishOnRack {GameClock.Instance.Sim.FishOnRack}");
            yield return Look("878-smokehouse-feed", true, Front, 0.08f, 40f, SmokehouseB.HatchStand);
            yield return Building("tannery", CampCheats.TanneryNow());
            yield return Look("878-tannery-day", false, FrontLeft, 0.08f, 48f); yield return Look("878-tannery-day-side", false, FrontRight, 0.08f, 48f);
            yield return Use("Scrape at the beam now", false, TanneryB.BeamStand, markB: true);
            // the beam stands in the yard at the back right, under its little roof: from the front right, steep over the street's houses
            yield return Look("878-tannery-beam", false, new Vector2(0.45f, -1f), 0.055f, 42f, TanneryB.BeamStand);
            PeopleView.DebugSetHour(21.5f);
            yield return WaitAtMost(() => PeopleView.Find().ViewHour >= 21.4f, 3f);
            yield return new WaitForSecondsRealtime(1f); // the lamps come up
            // every shot from the lot's own front side and steep (40-50 deg), so the street's townhouses and the church don't stand in the way
            yield return Look("878-tannery-night", false, FrontRight, 0.08f, 50f);
            yield return Building("smokehouse", CampCheats.SmokehouseNow());
            yield return Look("878-smokehouse-night", true, FrontRight, 0.08f, 50f);
            Debug.Log("[878 shot] " + CampCheats.SmokeTanStatus());
            AssertNoErrors("878 shots");
            CloseSlice();
        }
    }
}
