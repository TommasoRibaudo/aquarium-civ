using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>
    /// #655 (the phone runs hot): where a frame's cost goes in the real camp and village, one layer off at a time (the glass, shadows,
    /// post-processing, the people's scripts), so the cuts follow numbers. VSync off and no frame cap, medians over a fixed window.
    /// Editor numbers, not a phone's: compare the rows with each other, not with the device. Run by hand; each run appends to
    /// Temp/agent/frame-cost.tsv.
    /// </summary>
    [Category("FrameCost"), Explicit("Measures for a few minutes; run by hand, #655")]
    public class FrameCostProbe : PlayTestBase
    {
        const int Window = 300;

        static float Median(List<float> v) { var s = v.OrderBy(x => x).ToList(); return s.Count == 0 ? 0f : s[s.Count / 2]; }

        IEnumerator Measure(string box, string label)
        {
            using var main = ProfilerRecorder.StartNew(ProfilerCategory.Internal, "Main Thread", 15);
            using var update = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "BehaviourUpdate", 15);
            using var late = ProfilerRecorder.StartNew(ProfilerCategory.Scripts, "LateBehaviourUpdate", 15);
            using var draws = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Draw Calls Count");
            using var setPass = ProfilerRecorder.StartNew(ProfilerCategory.Render, "SetPass Calls Count");
            using var tris = ProfilerRecorder.StartNew(ProfilerCategory.Render, "Triangles Count");
            string[] parts = { "People.Replan", "People.Animate", "People.Scenes", "People.Dolls", "People.Look", "People.Place", "People.Hooks", "People.PositionAt", "People.Slot" };
            var rec = parts.Select(n => ProfilerRecorder.StartNew(ProfilerCategory.Scripts, n, 15)).ToArray();
            var sums = new double[parts.Length];
            var ms = new List<float>(); var mt = new List<float>(); var sc = new List<float>(); var dc = new List<float>(); var sp = new List<float>(); var tr = new List<float>();
            yield return Frames(20);
            for (int i = 0; i < Window; i++)
            {
                yield return null;
                ms.Add(Time.unscaledDeltaTime * 1000f);
                mt.Add(main.LastValue / 1e6f);
                sc.Add((update.LastValue + late.LastValue) / 1e6f);
                dc.Add(draws.LastValue); sp.Add(setPass.LastValue); tr.Add(tris.LastValue);
                for (int k = 0; k < rec.Length; k++) sums[k] += rec[k].LastValue / 1e6;
            }
            foreach (var r in rec) r.Dispose();
            string people = string.Join("	", parts.Select((n, k) => $"{n.Substring(7)} {sums[k] / Window:0.00}"));
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm}\t{box}\t{label}\tframeMs {Median(ms):0.00}\tmainMs {Median(mt):0.00}\tscriptsMs {Median(sc):0.00}\tdraws {Median(dc):0}\tsetpass {Median(sp):0}\ttris {Median(tr) / 1000f:0}k	people avg ms: {people}";
            Debug.Log("[FrameCost] " + line);
            Directory.CreateDirectory(Shots);
            File.AppendAllText(Shots + "frame-cost.tsv", line + "\n");
        }

        /// <summary>Each layer off in turn, measured, and put back.</summary>
        IEnumerator Layers(string box)
        {
            yield return Frames(60);
            yield return Measure(box, "all on");

            var bv = UnityEngine.Object.FindAnyObjectByType<BoxView>();
            var glass = bv != null && bv.Root != null
                ? bv.Root.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Glass") || t.name == "Lid").Select(t => t.gameObject).Where(g => g.activeSelf).ToList()
                : new List<GameObject>();
            foreach (var g in glass) g.SetActive(false);
            yield return Measure(box, $"glass off ({glass.Count} panes)");
            foreach (var g in glass) g.SetActive(true);

            var lights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Where(l => l.shadows != LightShadows.None).ToList();
            var was = lights.Select(l => l.shadows).ToList();
            foreach (var l in lights) l.shadows = LightShadows.None;
            yield return Measure(box, $"shadows off ({lights.Count} lights)");
            for (int i = 0; i < lights.Count; i++) lights[i].shadows = was[i];

            var cam = Camera.main != null ? Camera.main.GetUniversalAdditionalCameraData() : null;
            if (cam != null)
            {
                bool post = cam.renderPostProcessing;
                cam.renderPostProcessing = false;
                yield return Measure(box, "post off");
                cam.renderPostProcessing = post;
            }

            var pv = PeopleView.Find();
            Debug.Log($"[FrameCost] {box}: {pv?.Activities.Count} people planned");
            if (pv != null)
            {
                pv.enabled = false;
                yield return Measure(box, "people's scripts off");
                pv.enabled = true;
            }
            yield return Measure(box, "all on again");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator WhereTheFrameGoes()
        {
            int vs = QualitySettings.vSyncCount, fps = Application.targetFrameRate;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            try
            {
                yield return OpenBox(BoxStage.Camp, seed: 7, livingLand: true);
                AquariumCiv.Game.GameClock.Instance.ActiveSim.CleanAll();
                yield return Layers("camp");
                yield return OpenBox(BoxStage.Village, seed: 7, livingLand: true);
                AquariumCiv.Game.GameClock.Instance.ActiveSim.CleanAll();
                yield return Layers("village");
            }
            finally
            {
                QualitySettings.vSyncCount = vs;
                Application.targetFrameRate = fps;
            }
            AssertNoErrors("frame cost probe");
        }
    }
}
