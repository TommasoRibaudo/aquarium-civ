using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #1077: while the tweezers or the spade is in hand, everything it can take is softly marked, before any touch: the weeds and the tufts
    /// round the tree (tweezers), the seedlings, young trees and bushes (spade: <see cref="SimCore.EcoCanLandscape"/>). One mesh for all marks,
    /// rebuilt only when the targets change. In a box full of targets only the ones nearest the view's middle are marked, fading outward.
    /// The spade's ring stays "this one".
    /// </summary>
    public class ToolMarksView : MonoBehaviour
    {
        public enum Look { Off, Glow, Rim, Pip }

        /// <summary>The look of the marks: a soft pool of light on the ground under the thing, a thin ring round its foot, or a small
        /// drop of light floating over it.</summary>
        public static Look Style = Look.Glow; // the owner's pick, 2026-12-22
        public static bool AutoCreate = true;
        public static ToolMarksView Instance { get; private set; }

        /// <summary>Most targets marked at once. [est]</summary>
        public const int Most = 40;
        static readonly Color Honey = new(1f, 0.68f, 0.18f, 1f), Cream = new(1f, 0.95f, 0.74f, 1f), Dark = new(0.2f, 0.12f, 0.05f, 1f);
        /// <summary>The marks grow as the camera backs off, so they read at full view as close in: 1 up to this zoom, then with it. [est]</summary>
        const float PlainZoom = 0.35f;
        BoxCamera rig;
        float grow = 1f;

        struct Mark { public Vector3 at; public float r, top; }

        BoxView box;
        GameHud hud;
        MessProps props;
        GameObject go;
        MeshRenderer mr;
        Mesh mesh;
        Material mat;
        MaterialPropertyBlock mpb;
        readonly List<Mark> marks = new();
        readonly List<(float d, Mark m)> order = new();
        readonly List<Vector2> drawn = new();
        readonly List<Vector3> verts = new();
        readonly List<Color32> cols = new();
        readonly List<int> tris = new();
        float nextLook, fade;
        int stamp;
        Look built;
        GameHud.KitTool tool;

        /// <summary>How many things are marked now (0 with neither tool in hand).</summary>
        public int Marked => go != null && go.activeSelf ? marks.Count : 0;
        /// <summary>Is a mark on this box-local spot (tests)?</summary>
        public bool MarkedAt(float x, float z, float within = 0.06f)
        {
            if (Marked == 0) return false;
            foreach (var m in marks) if (new Vector2(m.at.x - x, m.at.z - z).magnitude <= within) return true;
            return false;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            var b = FindAnyObjectByType<BoxView>();
            if (b != null && b.GetComponent<ToolMarksView>() == null) b.gameObject.AddComponent<ToolMarksView>();
        }

        void OnEnable()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            box = GetComponent<BoxView>();
            GameHud.NothingFor = Nothing;
        }

        void OnDisable()
        {
            if (Instance == this) { Instance = null; GameHud.NothingFor = null; }
            if (go != null) Destroy(go);
            if (mesh != null) Destroy(mesh);
            go = null; mesh = null;
        }

        /// <summary>Has this tool nothing to work on in the whole box?</summary>
        bool Nothing(GameHud.KitTool t)
        {
            var sim = GameClock.Instance != null ? GameClock.Instance.Sim : null;
            if (sim == null || !sim.EcologyOn) return false;
            if (t == GameHud.KitTool.Tweezers)
            {
                props ??= GetComponent<MessProps>() ?? FindAnyObjectByType<MessProps>();
                if (props == null) return false;
                foreach (var p in props.AllPieces) if (!p.leaving && p.t != null) return false;
                return true;
            }
            if (t != GameHud.KitTool.Landscape) return false;
            for (int c = 0; c < SiteMap.N; c++) if (sim.EcoCanLandscape(c)) return false;
            return true;
        }

        void LateUpdate()
        {
            var sim = GameClock.Instance != null ? GameClock.Instance.Sim : null;
            hud ??= GameHud.Instance;
            var hand = hud != null ? hud.Hand : GameHud.KitTool.None;
            bool on = Style != Look.Off && sim != null && sim.EcologyOn && box != null && box.land != null && Camera.main != null
                && (hand == GameHud.KitTool.Tweezers || hand == GameHud.KitTool.Landscape);
            if (!on) { if (go != null && go.activeSelf) go.SetActive(false); stamp = 0; fade = 0f; nextLook = 0f; marks.Clear(); return; }
            float now = Time.unscaledTime;
            if (hand != tool) { tool = hand; nextLook = 0f; stamp = 0; fade = 0f; }
            if (now >= nextLook)
            {
                nextLook = now + 0.15f;
                int s = Collect(sim, hand);
                if (s != stamp || built != Style) { stamp = s; built = Style; Build(); }
            }
            if (go == null) return;
            if (go.activeSelf != marks.Count > 0) go.SetActive(marks.Count > 0);
            fade = Mathf.MoveTowards(fade, 1f, Time.unscaledDeltaTime / 0.35f);
            // a slow soft breath, as the placing glow's
            mpb ??= new MaterialPropertyBlock();
            mpb.SetColor(ColorId, new Color(1f, 1f, 1f, fade * (0.86f + 0.14f * Mathf.Sin(now * 2.4f))));
            mr.SetPropertyBlock(mpb);
        }
        static readonly int ColorId = Shader.PropertyToID("_Color");

        int Collect(SimCore sim, GameHud.KitTool hand)
        {
            order.Clear(); marks.Clear();
            var cam = Camera.main;
            if (rig == null) rig = cam.GetComponent<BoxCamera>();
            grow = rig != null ? Mathf.Clamp(Mathf.Round(rig.zoom / PlainZoom * 5f) / 5f, 1f, 3.4f) : 1f;
            var ray = cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            var o = box.transform.InverseTransformPoint(ray.origin); var d = box.transform.InverseTransformDirection(ray.direction);
            float t = d.y < -1e-3f ? (0.9f - o.y) / d.y : 0f;
            // the middle in quarter-unit steps, so a drifting camera doesn't rebuild every look
            var mid = new Vector2(Mathf.Round((o.x + d.x * t) * 4f) / 4f, Mathf.Round((o.z + d.z * t) * 4f) / 4f);
            void Add(Vector3 at, float r, float top) => order.Add(((new Vector2(at.x, at.z) - mid).sqrMagnitude, new Mark { at = at, r = r, top = top }));
            if (hand == GameHud.KitTool.Tweezers)
            {
                props ??= GetComponent<MessProps>() ?? FindAnyObjectByType<MessProps>();
                if (props != null)
                    foreach (var p in props.AllPieces)
                        if (!p.leaving && p.t != null) Add(box.transform.InverseTransformPoint(p.t.position), 0.17f, 0.17f);
            }
            else
                for (int c = 0; c < SiteMap.N; c++)
                {
                    if (!sim.EcoCanLandscape(c)) continue;
                    var cv = (EcoCover)sim.State.eco.cover[c];
                    var at = new Vector3(SiteMap.CXc(c), 0f, SiteMap.CZc(c));
                    Add(at, cv == EcoCover.Bush ? 0.13f : cv == EcoCover.Seedling ? 0.09f : 0.13f, cv == EcoCover.Bush ? 0.2f : cv == EcoCover.Seedling ? 0.14f : 0.34f);
                }
            order.Sort((a, b) => a.d.CompareTo(b.d));
            int h = 17 + (int)hand * 31 + Mathf.RoundToInt(grow * 10f) * 1009;
            for (int i = 0; i < order.Count && i < Most; i++)
            {
                var m = order[i].m;
                marks.Add(m);
                h = unchecked(h * 486187739 + Mathf.RoundToInt(m.at.x * 100f) * 7919 + Mathf.RoundToInt(m.at.z * 100f));
            }
            return h == 0 ? 1 : h;
        }

        void Build()
        {
            if (go == null)
            {
                go = new GameObject("ToolMarks");
                go.transform.SetParent(box.transform, false);
                mesh = new Mesh { name = "ToolMarks" };
                mesh.MarkDynamic();
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                mr = go.AddComponent<MeshRenderer>();
                mat = ShapingView.LoadFx();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                mr.receiveShadows = false;
            }
            verts.Clear(); cols.Clear(); tris.Clear();
            bool full = order.Count > Most; // more than are marked: the outer ones fade out, so there is no edge between marked and not
            float wide = Mathf.Sqrt(grow); // the ring opens a little; its line and the drop keep their size on screen
            drawn.Clear();
            for (int i = 0; i < marks.Count; i++)
            {
                // zoomed out, things that stand together share a mark (a thicket is a few rings, not a tangle)
                bool near = false;
                foreach (var q in drawn) if ((new Vector2(marks[i].at.x, marks[i].at.z) - q).magnitude < marks[i].r * (grow > 1f ? 1.7f * wide : 0.9f)) { near = true; break; }
                if (near) continue;
                drawn.Add(new Vector2(marks[i].at.x, marks[i].at.z));
                float a = full ? Mathf.Clamp01((marks.Count - i) / (Most * 0.4f)) : 1f;
                var m = marks[i];
                switch (Style)
                {
                    case Look.Glow:
                        Disc(m.at, m.r * 1.35f * wide, a);
                        Band(m.at, m.r * 1.15f * wide, m.r * 1.35f * wide, Honey, 0.95f * a, 0f, 0.002f);
                        Band(m.at, m.r * 0.95f * wide, m.r * 1.15f * wide, Honey, 0f, 0.95f * a, 0.002f);
                        break;
                    case Look.Rim:
                        float rr = m.r * wide, lw = 0.009f * grow;
                        Band(m.at, rr - lw * 0.9f, rr + lw * 1.9f, Dark, 0.6f * a, 0.6f * a, 0f);
                        Band(m.at, rr, rr + lw, Honey, a, a, 0.002f);
                        break;
                    case Look.Pip:
                        Pip(m.at, m.top, a);
                        break;
                }
            }
            mesh.Clear();
            mesh.SetVertices(verts); mesh.SetColors(cols); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
        }

        float Y(float x, float z) => box.land.Height(Mathf.Clamp(x, -Land.HX, Land.HX), Land.ClampZ(z)) + 0.014f;

        int V(Vector3 p, Color c, float a) { Color l = c.linear; l.a = a; verts.Add(p); cols.Add(l); return verts.Count - 1; }

        /// <summary>A pool of light: full in the middle, gone at the edge.</summary>
        void Disc(Vector3 c, float r, float a)
        {
            const int seg = 20;
            int mid = V(new Vector3(c.x, Y(c.x, c.z), c.z), Cream, 0.6f * a);
            int b = verts.Count;
            for (int k = 0; k < 2; k++)
                for (int i = 0; i < seg; i++)
                {
                    float ang = i * Mathf.PI * 2f / seg, rr = r * (k == 0 ? 0.6f : 1f), x = c.x + Mathf.Cos(ang) * rr, z = c.z + Mathf.Sin(ang) * rr;
                    V(new Vector3(x, Y(x, z), z), Cream, k == 0 ? 0.6f * a : 0f);
                }
            for (int i = 0; i < seg; i++)
            {
                int n = (i + 1) % seg;
                tris.Add(mid); tris.Add(b + n); tris.Add(b + i);
                tris.Add(b + i); tris.Add(b + n); tris.Add(b + seg + n);
                tris.Add(b + i); tris.Add(b + seg + n); tris.Add(b + seg + i);
            }
        }

        void Band(Vector3 c, float r0, float r1, Color col, float a0, float a1, float up)
        {
            const int seg = 24;
            int b = verts.Count;
            for (int i = 0; i < seg; i++)
            {
                float ang = i * Mathf.PI * 2f / seg, cs = Mathf.Cos(ang), sn = Mathf.Sin(ang);
                V(new Vector3(c.x + cs * r0, Y(c.x + cs * r0, c.z + sn * r0) + up, c.z + sn * r0), col, a0);
                V(new Vector3(c.x + cs * r1, Y(c.x + cs * r1, c.z + sn * r1) + up, c.z + sn * r1), col, a1);
            }
            for (int i = 0; i < seg; i++)
            {
                int o = b + i * 2, n = b + (i + 1) % seg * 2;
                tris.Add(o); tris.Add(n); tris.Add(n + 1); tris.Add(o); tris.Add(n + 1); tris.Add(o + 1);
            }
        }

        /// <summary>A small drop of light over the thing: a double cone, dark-edged from any side.</summary>
        void Pip(Vector3 c, float top, float a)
        {
            float y = Y(c.x, c.z) + top + 0.052f * grow;
            void Cone(float r, float hi, float lo, Color col, float al)
            {
                int t = V(new Vector3(c.x, y + hi, c.z), col, al), u = V(new Vector3(c.x, y - lo, c.z), col, al), b = verts.Count;
                for (int i = 0; i < 6; i++) { float g = i * Mathf.PI / 3f; V(new Vector3(c.x + Mathf.Cos(g) * r, y, c.z + Mathf.Sin(g) * r), col, al); }
                for (int i = 0; i < 6; i++) { int n = (i + 1) % 6; tris.Add(t); tris.Add(b + n); tris.Add(b + i); tris.Add(u); tris.Add(b + i); tris.Add(b + n); }
            }
            Cone(0.026f * grow, 0.02f * grow, 0.052f * grow, Dark, 0.7f * a);
            Cone(0.019f * grow, 0.014f * grow, 0.04f * grow, Honey, a);
        }
    }
}
