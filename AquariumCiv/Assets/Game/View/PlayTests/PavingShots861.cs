// #861 tweak (merged into polish-p9): real game-view shots of grown towns with a church square and a plaza, for the owner's look at the
// paving (the shader-drawn setts, the paved town roads, the paved centre). Explicit (category "Paving861"): each test grows a box of one seed
// the way Tools/SimTests/ChurchSquareProbe grew the offline renders (the sim stepped a year at a time, eras advanced when ready, until a town
// stands with its church square, its plaza and TownSquare.GrownAt people, then two more years), and shoots it at the game's camera
// (34 degrees), a closer 3/4 on the centre, phone zoom far out, and (one test) in winter.
// Shots to Temp/agent/paving/<seed>-<view>.png at a portrait phone size (1179x2556). The pictures are judged by looking at them.
using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Lighting;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("Paving861"), Explicit("shots, #861 paving look")]
    public class PavingShots861 : PlayTestBase
    {
        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.ActiveSim : null;
        static BoxCamera Rig => Camera.main.GetComponent<BoxCamera>();
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [TearDown]
        public void Restore()
        {
            TownSquare.DebugGrown = null;
            var rig = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : null;
            if (rig != null) { rig.minZoom = CameraReach.MinZoom; rig.minYaw = -30f; rig.maxYaw = 55f; }
        }

        static IEnumerator GrowTown()
        {
            var sim = Sim;
            var st = sim.Settlement;
            int years = 0;
            for (; years < 130; years++)
            {
                if (sim.State.era == Era.Town && st.ChurchSquare() != null && st.Plaza() != null && sim.State.population >= TownSquare.GrownAt) break;
                SimLayoutSource.Skip(sim, 1f, true);
                if (years % 10 == 9) yield return null;
            }
            SimLayoutSource.Skip(sim, 1f, true);
            Debug.Log("[paving861] " + SimLayoutSource.DebugSkipYears(1f));
            Debug.Log($"[paving861] grew {years + 2} years: year {sim.State.Year:0.0}, {sim.State.era}, pop {sim.State.population}, church square {st.ChurchSquare() != null}, plaza {st.Plaza() != null}");
            yield return Frames(6);
        }

        IEnumerator Town(int seed)
        {
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            yield return OpenBox("town861", seed, GrowTown);
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(2f);
            var s = Sim; var st = s.Settlement;
            Debug.Log($"[paving861] seed {seed}: year {s.State.Year:0.0}, {s.State.era}, pop {s.State.population}, church square {st.ChurchSquare() != null}, plaza {st.Plaza() != null}");
            Assert.AreEqual(Era.Town, s.State.era, "a town");
        }

        /// <summary>The middle of the town's paved centre (box-local x, z): the church square and the plaza, else the green.</summary>
        static Vector2 Centre()
        {
            var st = Sim.Settlement;
            var a = st.ChurchSquare(); var b = st.Plaza();
            if (a != null && b != null) return new Vector2((a.x + b.x) * 0.5f, (a.z + b.z) * 0.5f);
            if (a != null) return new Vector2(a.x, a.z);
            return new Vector2(st.GreenX, st.GreenZ);
        }

        static IEnumerator Aim(Vector2? at, float yaw, float pitch, float zoom)
        {
            var rig = Rig; var box = Box;
            rig.CancelFlight();
            rig.minZoom = 0.05f; rig.minYaw = -180f; rig.maxYaw = 180f;
            if (at.HasValue)
            {
                var c = at.Value;
                rig.target = box.Root.TransformPoint(new Vector3(c.x, box.SurfaceHeight(c.x, c.y), c.y));
            }
            rig.yaw = yaw; rig.pitch = pitch; rig.zoom = zoom;
            rig.Apply();
            yield return new WaitForSecondsRealtime(1.2f);
            rig.Apply();
            yield return null;
        }

        IEnumerator Views(int seed, string suffix = "")
        {
            var rig = Rig;
            Vector3 home = rig.target; float homeZoom = rig.zoom;
            yield return Aim(null, 28f, 34f, homeZoom);
            yield return Shot($"paving/{seed}-game{suffix}");
            yield return Aim(Centre(), 28f, 40f, 0.32f);
            yield return Shot($"paving/{seed}-close34{suffix}");
            yield return Aim(Centre(), -20f, 34f, 0.18f);
            yield return Shot($"paving/{seed}-closer{suffix}");
            rig.target = home;
            yield return Aim(null, 28f, 34f, CameraReach.MaxZoom);
            yield return Shot($"paving/{seed}-far{suffix}");
        }

        [UnityTest] public IEnumerator Seed7() { yield return Town(7); yield return Views(7); }
        [UnityTest] public IEnumerator Seed11() { yield return Town(11); yield return Views(11); }

        /// <summary>The game's box doesn't reach TownSquare.GrownAt people by itself in 130 years (28): the "Square: next size" cheat shows the grown square.</summary>
        IEnumerator Grown(int seed)
        {
            yield return Town(seed);
            Debug.Log("[paving861] " + CampCheats.SquareNextSize());
            yield return new WaitForSecondsRealtime(1.5f);
            yield return Views(seed, "-grown");
        }
        [UnityTest] public IEnumerator Seed7Grown() { yield return Grown(7); }
        [UnityTest] public IEnumerator Seed11Grown() { yield return Grown(11); }

        [UnityTest]
        public IEnumerator Seed7Winter()
        {
            yield return Town(7);
            yield return Fb5SeasonShots.ToSeason(3, 2f);
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1.5f);
            Debug.Log($"[paving861] winter: season {Shader.GetGlobalVector("_AC_Season")}");
            yield return Views(7, "-winter");
        }
    }
}
