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
    /// <summary>#923 the church looks in the game: the village box with the log church and the small stave church, the town box with the
    /// Norman church and the tiered stave church (the debug panel's "Church look" cheat), each framed whole and close on its front, at noon
    /// and at night (the windows lit). Logs the church's lot, look and triangles. Shots: Temp/agent/church-look-*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("ChurchLookShots")]
    public class ChurchLookShots : PlayTestBase
    {
        const string Dir = "church-look-";

        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); }

        public override void TearDown() { CampCheats.SetChurchLook(-1); base.TearDown(); }

        static SimCore Sim => GameClock.Instance.Sim;
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [UnityTest, Timeout(900000)]
        public IEnumerator Village() { yield return Stage(BoxStage.Village, "village", ChurchLook.AVillage, ChurchLook.CVillage); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Town() { yield return Stage(BoxStage.Town, "town", ChurchLook.ATown, ChurchLook.CTown); }

        /// <summary>#923 the church day on each look (a town box: church days are a town's): the church dressed (the garland on the C
        /// skirts, the bunting tied to the gable, the doorway), then B83.c's wait outside, the row by the door's step. Shots:
        /// church-look-day-&lt;look&gt;-dressed / -wait.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator Day()
        {
            yield return OpenBox(BoxStage.Town);
            var pv = PeopleView.Find();
            Assert.IsNotNull(pv, "PeopleView");
            var lot = Sim.Settlement.Church();
            if (lot == null) { Assert.Inconclusive("the town box has no church"); yield break; }
            PeopleView.DebugSetHour(10f);
            foreach (var look in new[] { ChurchLook.AVillage, ChurchLook.CVillage, ChurchLook.ATown, ChurchLook.CTown })
            {
                Debug.Log("[923] " + CampCheats.SetChurchLook((int)look));
                CampLife.DressedDay = pv.Now.day;
                yield return Frames(5);
                var church = Box.layout.pieces.First(p => p.kind == PieceKind.Church);
                yield return Front($"{Dir}day-{look}-dressed", church, 0.13f);
                Debug.Log("[923] wait outside: " + CampCheats.ChurchWaitOutside());
                yield return WaitAtMost(() => DollsBy(church) >= 3, 15f);
                Debug.Log($"[923] {look}: {DollsBy(church)} dolls by the church");
                yield return Front($"{Dir}day-{look}-wait", church, 0.13f);
            }
        }

        /// <summary>The dolls standing within the church's lot (or just before its door).</summary>
        static int DollsBy(PieceData church)
        {
            var pv = PeopleView.Find();
            if (pv == null) return 0;
            int n = 0;
            foreach (var a in pv.Activities)
                if (pv.TryGetDollFeet(a.who, out var w))
                {
                    var l = Box.Root.InverseTransformPoint(w);
                    if (Vector2.Distance(new Vector2(l.x, l.z), church.Pos) < church.d / 2f + 0.2f) n++;
                }
            return n;
        }

        IEnumerator Stage(BoxStage stage, string name, params ChurchLook[] looks)
        {
            yield return OpenBox(stage);
            var lot = Sim.Settlement.Church();
            // seed 7's 14-year village has no church yet: an older village, else the town's lot in the village looks
            if (lot == null && stage == BoxStage.Village) { yield return OpenBox(stage, villageYears: 24f); lot = Sim.Settlement.Church(); }
            if (lot == null && stage == BoxStage.Village) { Debug.Log("[923] no village church: the town's lot"); yield return OpenBox(BoxStage.Town); lot = Sim.Settlement.Church(); }
            DayLightDriver.DebugPauseClock(true);
            if (lot == null) { Assert.Inconclusive($"the {name} box has no church"); yield break; }
            Debug.Log($"[923] {name}: church lot {lot.w:0.00} x {lot.d:0.00}, lean {Sim.Settlement.Lean}, era {Sim.State.era}, its own look {ChurchLooks.Of(Sim.Settlement.Lean, Sim.State.era)}");
            foreach (var look in looks)
            {
                Debug.Log("[923] " + CampCheats.SetChurchLook((int)look));
                for (int f = 0; f < 5; f++) yield return null;
                var church = Box.layout.pieces.FirstOrDefault(p => p.kind == PieceKind.Church);
                Assert.IsNotNull(church, "the church piece");
                Assert.AreEqual((int)look, church.houseLook, "the cheat's look is the piece's");
                var mb = new MeshBuilder(1);
                Pieces.Church(mb, church);
                Debug.Log($"[923] {name} {look}: {mb.TriangleCount} triangles on {church.w:0.00} x {church.d:0.00}");
                foreach (var (hour, label) in new[] { (12f, "noon"), (21.5f, "night") })
                {
                    PeopleView.DebugSetHour(hour);
                    yield return new WaitForSecondsRealtime(1f);
                    CampFrameView.Auto = true;
                    yield return new WaitForSecondsRealtime(0.3f);
                    yield return Shot($"{Dir}{name}-{look}-{label}");
                    yield return Front($"{Dir}{name}-{look}-{label}-front", church, stage == BoxStage.Town ? 0.15f : 0.11f);
                }
            }
        }

        /// <summary>A close shot of <paramref name="at"/>'s front (its local -z, where the door is), from a little to the side.</summary>
        IEnumerator Front(string name, PieceData at, float zoom, float pitch = 28f)
        {
            var box = Box;
            var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            var keep = (rig.target, rig.zoom, rig.minZoom, rig.yaw, rig.pitch, rig.minYaw, rig.maxYaw);
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f;
            // The rig springs its target back into the pan bounds every frame (tooling.md 2026-12-07): off for the shot, so the pose set
            // here is the pose shot.
            rig.enabled = false;
            rig.target = box.transform.TransformPoint(new Vector3(at.x, box.land.Height(at.x, at.z) + 0.3f, at.z));
            rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y + at.yaw + 20f); rig.pitch = pitch;
            rig.zoom = zoom; rig.Apply();
            yield return null;
            yield return Shot(name);
            rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.yaw = keep.yaw; rig.pitch = keep.pitch; rig.minYaw = keep.minYaw; rig.maxYaw = keep.maxYaw; rig.Apply();
            rig.enabled = true;
            CampFrameView.Auto = true;
        }
    }
}
