using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#924 mill looks in the game (the Editor phase): the village's post mill and the town's smock mill in set A and C colours,
    /// from the game's camera and close at phone zoom, at noon and at night (windows dark by day, lit at night), and the sails turning in a
    /// brisk wind (three shots 0.4 s apart, and the angle logged). The look and colours are held with the debug panel's "Mill" cheats
    /// (<see cref="CampCheats.MillLookEra"/>, <see cref="CampCheats.MillLookSet"/>), which are reset at the end. Logs the mill's triangles.
    /// Shots: GameDev-media/building-looks/mills/editor/ (AC_MEDIA overrides the media root from a worktree).</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("MillLookShots")]
    public class MillLookShots : PlayTestBase
    {
        static string Dir => Media + "building-looks/mills/editor/";

        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Dir); }

        public override void TearDown()
        {
            CampCheats.MillLookReset();
            WindView.Held = -1f;
            base.TearDown();
        }

        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [UnityTest, Timeout(900000)]
        public IEnumerator Village() { yield return Mills(BoxStage.Village, "village"); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Town() { yield return Mills(BoxStage.Town, "town"); }

        IEnumerator Mills(BoxStage stage, string name)
        {
            yield return OpenBox(stage, villageYears: 20f);
            DayLightDriver.DebugPauseClock(true);
            var mill = Box.layout.pieces.FirstOrDefault(p => p.kind == PieceKind.Windmill && p.era != Era.Camp);
            Assert.IsNotNull(mill, $"the {name} box has a windmill");
            foreach (var era in new[] { Era.Village, Era.Town })
                foreach (var set in new[] { HouseSet.A, HouseSet.C })
                {
                    Debug.Log("[924] " + CampCheats.MillLookEra(era) + " / " + CampCheats.MillLookSet(set));
                    yield return null;
                    mill = Box.layout.pieces.First(p => p.kind == PieceKind.Windmill && p.era != Era.Camp);
                    Assert.AreEqual(era, mill.era, "the cheat holds the look");
                    Assert.AreEqual(set, mill.houseSet, "the cheat holds the colours");
                    var tris = new MeshBuilder(1); Pieces.MillLook(tris, mill, true);
                    Debug.Log($"[924] {name} box, {era} mill, set {set}: {tris.TriangleCount} triangles with its sails; {WindView.Status()}");
                    string tag = $"{name}-{(era == Era.Town ? "smock" : "post")}{set}";
                    WindView.Held = 0f; // the sails still for the look shots
                    foreach (var (hour, label) in new[] { (12f, "noon"), (21.5f, "night") })
                    {
                        PeopleView.DebugSetHour(hour);
                        yield return new WaitForSecondsRealtime(1f);
                        yield return Close($"{Dir}{tag}-{label}", mill, 0.3f, 30f);
                        if (label == "noon") yield return Close($"{Dir}{tag}-{label}-far", mill, 0.6f, 40f);
                    }
                    if (set == HouseSet.A)
                    {
                        // the sails turning: a brisk wind, three shots 0.4 s apart; the angle has to move
                        PeopleView.DebugSetHour(12f);
                        WindView.Held = AquariumCiv.Life.WindDrift.Brisk;
                        yield return new WaitForSecondsRealtime(1f);
                        float a0 = WindView.Instance.Angle;
                        for (int i = 0; i < 3; i++)
                        {
                            yield return Close($"{Dir}{tag}-turning{i}", mill, 0.3f, 30f);
                            yield return new WaitForSecondsRealtime(0.4f);
                        }
                        Assert.AreNotEqual(a0, WindView.Instance.Angle, "the sails turn in the wind");
                        Debug.Log($"[924] {tag} turning: {WindView.Status()}");
                    }
                }
            CampCheats.MillLookReset();
            WindView.Held = -1f;
        }

        /// <summary>A shot of the mill from in front and a little to the side (its local -z: the sails and the sack corner).</summary>
        IEnumerator Close(string name, PieceData at, float zoom, float pitch)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.z) + 0.35f, at.z));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + at.yaw + 20f); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            CampFrameView.Auto = true;
        }
    }
}
