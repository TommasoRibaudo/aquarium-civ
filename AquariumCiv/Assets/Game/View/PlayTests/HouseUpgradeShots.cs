// #897 (B85) the house upgrade beat in the real box, for the eye: set A and set C, a village and a town, 750x1334 portrait. Each shot
// method plays the beat on a home facing the camera and takes frames through it (the pile, the ladder up, the strips, the panels, done).
// Shots: GameDev-media/anims-1209/897/shots/ (the first GameDev-media folder above the project). Run one: bash Tools/shot.sh HouseUpgradeShots.VillageA
using System.Collections;
using System.IO;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Explicit("Screenshots for the eye: run by hand (#897)"), Category("HouseUpgradeShots")]
    public class HouseUpgradeShots : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance.Sim;
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        /// <summary>GameDev-media/anims-1209/897/shots/ in the first folder above the project that holds a GameDev-media (main or a worktree).</summary>
        internal static string Out
        {
            get
            {
                var d = new DirectoryInfo(Application.dataPath);
                while (d != null && !Directory.Exists(Path.Combine(d.FullName, "GameDev-media"))) d = d.Parent;
                string root = d != null ? Path.Combine(d.FullName, "GameDev-media") : Path.Combine(Application.dataPath, "..", "Temp", "agent");
                return Path.Combine(root, "anims-1209", "897", "shots").Replace('\\', '/') + "/";
            }
        }

        const float Zoom = 0.13f;

        [TearDown]
        public void Restore() { CampLife.OnlyCheats = false; DayLightDriver.DebugPauseClock(false); }

        [UnityTest, Timeout(900000)] public IEnumerator VillageA() { yield return Beat(BoxStage.Village, HouseSet.A, "village-A"); }
        [UnityTest, Timeout(900000)] public IEnumerator VillageC() { yield return Beat(BoxStage.Village, HouseSet.C, "village-C"); }
        [UnityTest, Timeout(900000)] public IEnumerator TownA() { yield return Beat(BoxStage.Town, HouseSet.A, "town-A"); }
        [UnityTest, Timeout(900000)] public IEnumerator TownC() { yield return Beat(BoxStage.Town, HouseSet.C, "town-C"); }
        /// <summary>R.b (a village home back to a tent) and R.d (a town home back to a village house).</summary>
        [UnityTest, Timeout(900000)] public IEnumerator CatchUpVillageA() { yield return Beat(BoxStage.Village, HouseSet.A, "tenthut-A", catchUp: true); }
        [UnityTest, Timeout(900000)] public IEnumerator CatchUpTownC() { yield return Beat(BoxStage.Town, HouseSet.C, "storey-C", catchUp: true); }

        IEnumerator Beat(BoxStage stage, HouseSet set, string name, bool catchUp = false)
        {
            Directory.CreateDirectory(Out);
            yield return OpenBox(stage, 7, false, 750, 1334);
            CampLife.OnlyCheats = true;
            DayLightDriver.DebugPauseClock(true);
            Debug.Log("[897] " + CampCheats.HouseSetAll(set == HouseSet.A ? 0 : 1, 2));
            Debug.Log("[897] " + CampCheats.AllHomesToLook(0));
            PeopleView.DebugSetHour(11f);
            yield return Frames(5);
            // the pile first (no beat)
            if (!catchUp)
            {
                Debug.Log("[897] pile: " + CampCheats.RoofingPileNow());
                yield return new WaitForSecondsRealtime(1f); // the camera's fly-in after the box opens
                var pend = Sim.Settlement.LookPending;
                Assert.IsNotNull(pend, "a home is pending");
                yield return Front(Out + name + "-0pile", PieceAt(pend), Zoom);
            }
            string r = catchUp ? CampCheats.RoofingCatchUp() : CampCheats.PlayRoofing();
            Debug.Log("[897] play: " + r);
            var camp = PeopleView.Find().Camp;
            var plan = camp.UpgradePlanNow(out _, out var scene);
            Assert.IsNotNull(plan, "the beat plays: " + r);
            var lot = Sim.Settlement.LookPending;
            var piece = PieceAt(lot);
            float len = scene.Length;
            Debug.Log($"[897] {name}: {plan.step}, {len:0.0} s; " + camp.UpgradeStatus());
            float[] at = { 0.12f, 0.3f, 0.5f, 0.68f, 0.86f };
            for (int i = 0; i < at.Length; i++)
            {
                float want = at[i] * len;
                yield return Until(() => camp.UpgradePlanNow(out float u, out _) == null || u >= want, len + 10f, $"{name} at {want:0} s");
                yield return Front(Out + $"{name}-{i + 1}", piece, Zoom);
                { var pv = PeopleView.Find(); var h = plan.house; Debug.Log($"[897] probe {name}-{i + 1}: house c ({h.centre.x:0.00},{h.centre.y:0.00}) front ({h.front.x:0.00},{h.front.y:0.00}) eave {h.eave:0.000} ridge {h.TopY(1f):0.000} ladder ({plan.ladderFoot.x:0.00},{plan.ladderFoot.y:0.00}) | roofer " + pv.DebugSpotOf(ChatterView.RefOf(scene.keys[0])) + " | hander " + pv.DebugSpotOf(ChatterView.RefOf(scene.keys[1]))); }
            }
            yield return Until(() => camp.UpgradePlanNow(out _, out _) == null, len + 20f, name + " ends");
            yield return Frames(5);
            yield return Front(Out + name + "-9done", piece, Zoom);
            Debug.Log("[897] after: " + camp.UpgradeStatus());
            CloseSlice();
        }

        static PieceData PieceAt(Lot l) => Box.layout.pieces.First(p => p.kind == PieceKind.Home && Mathf.Abs(p.x - l.x) < 1e-3f && Mathf.Abs(p.z - l.z) < 1e-3f);

        /// <summary>A shot of <paramref name="at"/>'s front (its local -z, the door side), from a little to the side.</summary>
        static IEnumerator Front(string file, PieceData at, float zoom, float pitch = 40f)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.z) + 0.14f, at.z));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + at.yaw + 25f); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.25f);
            yield return Shot(file);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            CampFrameView.Auto = true;
        }
    }
}
