using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>#1084: the pond from above and through the glass at the corner, from a puddle to full, with the old section and the new one.
    /// <c>bash Tools/shot.sh PondSectionShots.YoungToFull</c>: Temp/agent/pond-*.png.</summary>
    [Explicit("Screenshots for the eye: run by hand"), Category("PondShots")]
    public class PondSectionShots : PlayTestBase
    {
        [UnityTest, Timeout(600000)]
        public IEnumerator YoungToFull()
        {
            UseLivingLand(true);
            yield return OpenSlice(seed: 4242);
            DayLightDriver.DebugPauseClock(true);
            PeopleView.DebugSetHour(11f);
            var sim = GameClock.Instance.Sim; var box = Object.FindAnyObjectByType<BoxView>(); var rig = Camera.main.GetComponent<BoxCamera>();
            CampFrameView.Auto = false;
            rig.minZoom = 0.1f; rig.minYaw = -360f; rig.maxYaw = 360f;
            try
            {
                foreach (float under in new[] { 0.265f, 0.26f, 0.25f, 0.24f, 0.1f })
                {
                    sim.DebugSetTable(sim.EcoFloodLine - under);
                    sim.DebugSkipSeasons(1);
                    foreach (bool on in new[] { false, true })
                    {
                        BoxView.SectionAsSheet = on;
                        box.Refresh();
                        box.DebugRedrawWater();
                        rig.target = box.transform.TransformPoint(box.land.OnGround(Land.HX - 0.7f, Land.ZMin + 0.7f));
                        rig.yaw = Mathf.DeltaAngle(0f, box.transform.eulerAngles.y - 35f); rig.pitch = 34f; rig.zoom = 0.42f; rig.Apply();
                        yield return new WaitForSecondsRealtime(1f);
                        Debug.Log($"[1084] shot {under:0.00} under the flood line, {(on ? "after" : "before")}: {box.layout.eco.pondCells} cells");
                        yield return Shot($"pond-{under * 1000f:000}-{(on ? "after" : "before")}");
                    }
                }
            }
            finally { BoxView.SectionAsSheet = true; CampFrameView.Auto = true; }
        }
    }
}
