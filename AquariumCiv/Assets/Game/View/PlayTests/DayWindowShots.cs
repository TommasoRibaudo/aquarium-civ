using System.Collections;
using System.Linq;
using AquariumCiv.Game;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#896: windows dark by day, lit at night. A grown village and a town at noon, at dusk (19 h, lamps coming on one by one)
    /// and at night, the framed view and a close look at the homes by the green. Shots: Temp/agent/896-{tag}-*.png, the tag being
    /// <see cref="Tag"/>, so a before and an after sit side by side.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("DayWindowShots")]
    public class DayWindowShots : PlayTestBase
    {
        const string Dir = "896-";
        /// <summary>Name prefix of this run's files ("before", "after").</summary>
        public static string Tag = "after";

        public override void Setup() { base.Setup(); System.IO.Directory.CreateDirectory(Shots); }

        [UnityTest, Timeout(600000)]
        public IEnumerator Village() { yield return Hours(BoxStage.Village, "village"); }

        [UnityTest, Timeout(600000)]
        public IEnumerator Town() { yield return Hours(BoxStage.Town, "town"); }

        IEnumerator Hours(BoxStage stage, string name)
        {
            yield return OpenBox(stage);
            DayLightDriver.DebugPauseClock(true);
            var box = Object.FindAnyObjectByType<BoxView>();
            var homes = box.layout.pieces.Where(p => p.kind == PieceKind.Home).ToList();
            Assert.Greater(homes.Count, 0, "a grown box has homes");
            var green = homes.Aggregate(Vector2.zero, (s, p) => s + p.Pos) / homes.Count;
            var near = homes.OrderBy(p => (p.Pos - green).sqrMagnitude).First();
            var rig = Camera.main.GetComponent<BoxCamera>();
            foreach (var (hour, label) in new[] { (12f, "noon"), (19f, "dusk"), (21.5f, "night") })
            {
                PeopleView.DebugSetHour(hour);
                yield return new WaitForSecondsRealtime(1f);
                CampFrameView.Auto = true;
                yield return Shot($"{Dir}{Tag}-{name}-{label}");
                CampFrameView.Auto = false;
                var keep = (rig.target, rig.zoom, rig.minZoom);
                rig.minZoom = 0.1f;
                rig.target = box.transform.TransformPoint(new Vector3(near.x, box.land.Height(near.x, near.z) + 0.15f, near.z));
                rig.zoom = 0.22f; rig.Apply();
                yield return new WaitForSecondsRealtime(0.5f);
                yield return Shot($"{Dir}{Tag}-{name}-{label}-close");
                rig.target = keep.target; rig.zoom = keep.zoom; rig.minZoom = keep.minZoom; rig.Apply();
                CampFrameView.Auto = true;
                Debug.Log($"[896] {name} {label}: lamps {NightLamps.Level:0.00}, {DayLightDriver.Status()}");
            }
        }
    }
}
