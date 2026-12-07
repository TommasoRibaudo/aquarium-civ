// B86 look-first shots (Editor build 2026-12-07): the house pieces as the game draws them, close up. One shot at a time:
//   bash Tools/shot.sh HousePieceShots.Village      (set A: the wattle hut's woodpile and veg patch, the village hall; set C: the mead hall, the turf hut)
//   bash Tools/shot.sh HousePieceShots.Town         (set C: the board inn's gallery and its door, open and shut)
// Files: Temp/agent/b86-*.png.
using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Explicit("shots: bash Tools/shot.sh HousePieceShots.<Method>")]
    public class HousePieceShots : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.Sim;
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();
        static PeopleView Pv => PeopleView.Find();

        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); }

        [TearDown]
        public void Restore() { CampLife.OnlyCheats = false; DayLightDriver.DebugPauseClock(false); }

        IEnumerator SetAll(HouseSet set)
        {
            Debug.Log("[B86] " + CampCheats.HouseSetAll(set == HouseSet.A ? 0 : 1, 0));
            yield return new WaitForSecondsRealtime(1f);
            Debug.Log("[B86] " + CampCheats.HouseStatus());
        }

        /// <summary>The camera close on <paramref name="at"/> (box space), looking at it from <paramref name="from"/> (a direction in the ground
        /// plane), the rig off while the shot is taken (the pan limit would pull it back).</summary>
        IEnumerator Look(string name, Vector2 at, Vector2 from, float zoom = 0.1f, float up = 0.1f, float pitch = 16f)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch);
            rig.enabled = false; // docs/tooling.md 2026-12-07: the pan limits pull a target near the glass back every frame
            rig.minZoom = 0.03f;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.y) + up, at.y));
            rig.zoom = zoom; rig.yaw = CampLife.YawFor(from.normalized); rig.pitch = pitch;
            rig.Apply();
            yield return null;
            yield return new WaitForSecondsRealtime(0.3f);
            Debug.Log($"[B86] shot {name}: target {rig.target} cam {rig.transform.position} yaw {rig.yaw:0}");
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch;
            rig.enabled = true; rig.Apply();
            CampFrameView.Auto = true;
        }

        static Vector2 Turn(Vector2 v, float deg) { float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }

        IEnumerator Site(string name, HouseSpotKind kind, float turn = 30f, float zoom = 0.1f, bool patch = false)
        {
            if (!Pv.Camp.DebugHouseSite(kind, out var front, out var outward, out var patchMid)) { Debug.Log($"[B86] no {kind} in the box"); yield break; }
            yield return Look(name, patch ? patchMid : front, Turn(outward, turn), zoom);
        }

        IEnumerator Cheat(CampUse use, string variant, float wait)
        {
            Debug.Log($"[B86] {use}: " + CampCheats.HousePiece(use, variant));
            yield return new WaitForSeconds(wait);
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator Village()
        {
            yield return OpenBox(BoxStage.Village);
            CampLife.OnlyCheats = true;
            ShowMeDirector.BubblesOn = false;
            Debug.Log($"[B86] {Sim.DebugAddKids(2)} kids came");
            yield return SetAll(HouseSet.A);
            PeopleView.DebugSetHour(11f);
            DayLightDriver.DebugPauseClock(true);
            yield return new WaitForSecondsRealtime(1f);
            yield return Site("b86-wattle-woodpile", HouseSpotKind.WattleA, 70f, 0.08f);
            yield return Site("b86-wattle-patch", HouseSpotKind.WattleA, -35f, 0.08f, true);
            yield return Site("b86-wattle-patch-high", HouseSpotKind.WattleA, -10f, 0.14f, true);
            yield return Site("b86-hall-a", HouseSpotKind.HallA, 25f);
            DayLightDriver.DebugPauseClock(false);
            yield return Cheat(CampUse.TavernBench, null, 6f);
            yield return Site("b86-hall-a-bench-mugs", HouseSpotKind.HallA, 15f, 0.07f);
            yield return Cheat(CampUse.HurdleChat, null, 4f);
            yield return Site("b86-wattle-chat", HouseSpotKind.WattleA, -35f, 0.08f, true);
            yield return Cheat(CampUse.WoodFetch, null, 6f);
            yield return Site("b86-wattle-fetch", HouseSpotKind.WattleA, 70f, 0.08f);
            yield return SetAll(HouseSet.C);
            yield return new WaitForSecondsRealtime(1f);
            yield return Site("b86-mead-c", HouseSpotKind.MeadC, 25f);
            yield return Site("b86-turf-c", HouseSpotKind.TurfC, 30f);
            yield return Cheat(CampUse.PorchLean, null, 6f);
            yield return Site("b86-mead-c-porch", HouseSpotKind.MeadC, 20f, 0.08f);
            CloseSlice();
        }

        [UnityTest, Timeout(1500000)]
        public IEnumerator Town()
        {
            yield return OpenBox(BoxStage.Town);
            CampLife.OnlyCheats = true;
            ShowMeDirector.BubblesOn = false;
            yield return SetAll(HouseSet.C);
            PeopleView.DebugSetHour(10f);
            yield return new WaitForSecondsRealtime(1f);
            yield return Site("b86-inn-c", HouseSpotKind.InnC, 20f);
            yield return Site("b86-inn-c-close", HouseSpotKind.InnC, 0f, 0.07f);
            yield return Cheat(CampUse.GalleryAir, null, 3.2f);
            yield return Site("b86-inn-c-door-open", HouseSpotKind.InnC, 0f, 0.07f);
            yield return Until(() => !Pv.Camp.Playing(CampUse.GalleryAir), 30f, "the blankets are out");
            yield return Site("b86-inn-c-cloths", HouseSpotKind.InnC, 15f, 0.08f);
            yield return Cheat(CampUse.GalleryLean, "friend", 9f);
            yield return Site("b86-inn-c-gallery-lean", HouseSpotKind.InnC, 15f, 0.08f);
            CloseSlice();
        }
    }
}
