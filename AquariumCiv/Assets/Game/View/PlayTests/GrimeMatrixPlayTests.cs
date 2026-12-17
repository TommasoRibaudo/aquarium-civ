using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Sim;
using AquariumCiv.View.ShowMe;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AquariumCiv.View.PlayTests
{
    /// <summary>The glass measures GrimeLookPlayTests uses (Apply a grime level at an hour, the front pane's real Opacity). The river/desert/
    /// small-phone measure runs were removed in #989 (shots and measures, not checks).</summary>
    [Category("GrimeMatrix")]
    public class GrimeMatrixPlayTests : PlayTestBase
    {
        internal static IEnumerator Apply(float level, float hour)
        {
            var care = CareView.Instance;
            GameClock.Instance.ActiveSim.State.grime = level;
            yield return Frames(3);               // the view's own sync first, so a ResetTo isn't undone by it
            foreach (var m in care.Masks) m.ResetTo(level);
            PeopleView.DebugSetHour(hour);
            yield return Frames(6);
        }

        /// <summary>What the front pane really lets through, from the real shader at the real hour: the pane alone over black and over
        /// white, no post, so alpha = 1 - (white - black). Over its part above the ground, in linear values.</summary>
        internal static void Opacity(out float mean, out float p95)
        {
            var cam = Camera.main;
            var data = cam.GetComponent<UniversalAdditionalCameraData>();
            var panes = Resources.FindObjectsOfTypeAll<Renderer>().Where(r => r.name.StartsWith("Glass") && r.enabled && r.gameObject.activeInHierarchy).ToArray();
            var front = panes.First(r => r.name == "GlassFront");
            var b = front.bounds;
            Vector2 lo = cam.WorldToScreenPoint(new Vector3(b.min.x, 1.2f, b.center.z)), hi = cam.WorldToScreenPoint(new Vector3(b.max.x, b.max.y - 0.1f, b.center.z));
            int x0 = Mathf.RoundToInt(Mathf.Min(lo.x, hi.x)) + 8, x1 = Mathf.RoundToInt(Mathf.Max(lo.x, hi.x)) - 8;
            int y0 = Mathf.RoundToInt(Mathf.Min(lo.y, hi.y)) + 8, y1 = Mathf.RoundToInt(Mathf.Max(lo.y, hi.y)) - 8;
            var (flags, bg, mask, post) = (cam.clearFlags, cam.backgroundColor, cam.cullingMask, data.renderPostProcessing);
            foreach (var p in panes) if (p != front) p.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.cullingMask = 1 << CareView.GlassLayer;
            data.renderPostProcessing = false;
            cam.backgroundColor = Color.black;
            var dark = Render(true);
            cam.backgroundColor = Color.white;
            var light = Render(true);
            (cam.clearFlags, cam.backgroundColor, cam.cullingMask, data.renderPostProcessing) = (flags, bg, mask, post);
            foreach (var p in panes) p.enabled = true;
            var ca = dark.GetPixels32(); var cb = light.GetPixels32();
            var seen = new List<float>();
            for (int y = Mathf.Max(0, y0); y < Mathf.Min(dark.height, y1); y += 3)
                for (int x = Mathf.Max(0, x0); x < Mathf.Min(dark.width, x1); x += 3)
                {
                    int i = y * dark.width + x;
                    float a = 1f - (cb[i].g - ca[i].g) / 255f;
                    if (a >= 0.03f) seen.Add(a); // the pane is a slanted shape in this rectangle: clean glass is 0.05, the rest isn't glass
                }
            seen.Sort();
            mean = seen.Count > 0 ? seen.Average() : 0f; // #775: a faded clean pane shows nothing at all
            p95 = seen.Count > 0 ? seen[(int)(seen.Count * 0.95f)] : 0f;
            Object.Destroy(dark); Object.Destroy(light);
        }

        static Texture2D Render(bool linear = false)
        {
            var cam = Camera.main;
            int w = Screen.width, h = Screen.height;
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, linear ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB, 1);
            var keep = cam.targetTexture;
            cam.targetTexture = rt;
            cam.Render();
            cam.targetTexture = keep;
            var active = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            tex.Apply();
            RenderTexture.active = active;
            RenderTexture.ReleaseTemporary(rt);
            return tex;
        }
    }
}
