using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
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
                        yield return Close($"{Dir}{tag}-{label}", mill, Near(era), 30f);
                        if (label == "noon")
                        {
                            yield return Close($"{Dir}{tag}-{label}-back", mill, Near(era), 30f, 180f); // the ladder and the tail pole
                            yield return Close($"{Dir}{tag}-{label}-far", mill, 0.3f, 40f);
                        }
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
                            yield return Close($"{Dir}{tag}-turning{i}", mill, Near(era), 30f);
                            yield return new WaitForSecondsRealtime(0.4f);
                        }
                        Assert.AreNotEqual(a0, WindView.Instance.Angle, "the sails turn in the wind");
                        Debug.Log($"[924] {tag} turning: {WindView.Status()}");
                    }
                }
            CampCheats.MillLookReset();
            WindView.Held = -1f;
        }

        /// <summary>The close shot's zoom: one building fills the frame (tooling.md 2026-12-07: ~0.14 a building; the smock mill is taller).</summary>
        static float Near(Era era) => era == Era.Town ? 0.17f : 0.15f;

        /// <summary>B57.h in the village box: two kids race the sails' shadow round the mill's foot; three shots from the player's side and
        /// one from behind, so the race is seen to keep clear of the ladder and the tail pole.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator ShadowRace()
        {
            // VillageUses' path (VillagePlayTests): a lived-in camp grown into a village, whose kids the village uses can pick
            UseLivingLand(true);
            GameUiPanel.AcceptInputUnfocused(true);
            yield return OpenSlice(1179, 2556, seed: 4242);
            Debug.Log("[924] " + CampCheats.StageVillage(10f, false, 6));
            yield return Until(() => Box != null && Box.layout.pieces.Any(p => p.kind == PieceKind.Windmill && p.era != Era.Camp), 10f, "the village's windmill stands");
            var mill = Box.layout.pieces.First(p => p.kind == PieceKind.Windmill && p.era != Era.Camp);
            PeopleView.DebugSetHour(11f);
            // the kids join the village's pick a moment after the stage: ask until the race starts
            var pv = PeopleView.Find();
            string why = null;
            yield return Until(() => { why = CampCheats.SailShadow(); return pv.Camp.Scenes.Any(x => x.use == CampUse.SailShadow); }, 10f, "the race started");
            Debug.Log("[924] shadow race: " + why);
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSecondsRealtime(1f);
                yield return Close($"{Dir}shadow-race{i}", mill, 0.24f, 45f, i == 3 ? 180f : 0f);
            }
        }

        /// <summary>A shot of the mill from in front and a little to the side (its local -z: the sails and the sack corner);
        /// <paramref name="turn"/> 180: from behind.</summary>
        IEnumerator Close(string name, PieceData at, float zoom, float pitch, float turn = 0f)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.z) + 0.35f, at.z));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + at.yaw + 20f + turn); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            CampFrameView.Auto = true;
        }
    }
}
