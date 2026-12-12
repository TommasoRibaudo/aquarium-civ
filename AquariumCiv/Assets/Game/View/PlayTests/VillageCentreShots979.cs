// #979 (research 39 §4): before/after shots of the village centre for the owner's sign-off. Each seed grows twice: today's rule (the church
// where its own square fits) and the prototype (Placer.ChurchByGreen: the church on ground kept beside the green from the start, its
// forecourt joining the green, no fire on the village green). Grown a year at a time until the church stands, then one more year.
// Shots to GameDev-media/village-centre/<seed>-<before|after>-<view>.png at a portrait phone size. Judged by looking at them.
using System.Collections;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using AquariumCiv.Lighting;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    [Category("VillageCentre979"), Explicit("shots, #979 village centre")]
    public class VillageCentreShots979 : PlayTestBase
    {
        static string Out => Media + "village-centre/";
        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.ActiveSim : null;
        static BoxCamera Rig => Camera.main.GetComponent<BoxCamera>();
        static BoxView Box => Object.FindAnyObjectByType<BoxView>();

        [TearDown]
        public void Restore()
        {
            Placer.ChurchByGreen = false;
            var rig = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : null;
            if (rig != null) { rig.minZoom = CameraReach.MinZoom; rig.minYaw = -30f; rig.maxYaw = 55f; }
        }

        static IEnumerator GrowToChurch()
        {
            var sim = Sim;
            var st = sim.Settlement;
            int years = 0;
            for (; years < 130 && st.Church() == null; years++)
            {
                SimLayoutSource.Skip(sim, 1f, true);
                if (years % 10 == 9) yield return null;
            }
            SimLayoutSource.Skip(sim, 1f, true);
            Debug.Log($"[centre979] grew {years + 1} years: year {sim.State.Year:0.0}, {sim.State.era}, pop {sim.State.population}, church {st.Church() != null}, square {st.ChurchSquare() != null}, by green {Placer.ChurchByGreen}");
            yield return Frames(6);
        }

        static Vector2 Middle()
        {
            var st = Sim.Settlement;
            var ch = st.Church();
            var green = new Vector2(st.GreenX, st.GreenZ);
            return ch == null ? green : Vector2.Lerp(green, new Vector2(ch.x, ch.z), 0.5f);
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
            yield return new WaitForSecondsRealtime(1f);
            rig.Apply();
            yield return null;
        }

        IEnumerator Run(int seed, bool after)
        {
            Placer.ChurchByGreen = after;
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            yield return OpenBox(after ? "centre979after-v3" : "centre979before", seed, GrowToChurch);
            GameUiPanel.AcceptInputUnfocused(true);
            ShowMeDirector.BubblesOn = false;
            PeopleView.DebugSetHour(11f);
            yield return new WaitForSecondsRealtime(1f);
            {
                var s = Sim; var st = s.Settlement; var pl = st.Plaza(); var ch = st.Church();
                var log = new System.Text.StringBuilder();
                var list = new System.Collections.Generic.List<SquareCentre>();
                SquareCentres.Compute(st, s.State.era, s.State.population, list, log);
                Debug.Log($"[centre979] seed {seed} {(after ? "after" : "before")}: green ({st.GreenX:0.00},{st.GreenZ:0.00}) plaza {(pl == null ? "none" : $"({pl.x:0.00},{pl.z:0.00})")} church {(ch == null ? "none" : $"({ch.x:0.00},{ch.z:0.00})")} centres {list.Count}\n{log}");
            }
            string tag = $"{Out}{seed}-{(after ? "after" : "before")}";
            var rig = Rig;
            float homeZoom = rig.zoom;
            yield return Aim(null, 28f, 34f, homeZoom);
            yield return Shot($"{tag}-game");
            yield return Aim(Middle(), 28f, 40f, 0.34f);
            yield return Shot($"{tag}-close");
            yield return Aim(Middle(), 0f, 66f, 0.45f);
            yield return Shot($"{tag}-top");
        }

        [UnityTest] public IEnumerator Seed7() { yield return Run(7, false); yield return Run(7, true); }
        [UnityTest] public IEnumerator Seed11() { yield return Run(11, false); yield return Run(11, true); }
        [UnityTest] public IEnumerator Seed4242() { yield return Run(4242, false); yield return Run(4242, true); }
    }
}
