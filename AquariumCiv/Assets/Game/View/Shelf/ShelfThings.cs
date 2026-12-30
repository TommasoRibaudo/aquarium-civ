using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Lighting;
using AquariumCiv.Sim;
using UnityEngine;
using UnityEngine.Rendering;

namespace AquariumCiv.View
{
    /// <summary>
    /// #1118 (docs/design/shelf-items.md): the Keeper's room feels lived in. A plant on a small wall shelf and one pinned drawing per era
    /// (they never go back: a finished town keeps its wall in the next box), the window's light on the wall by the hour, the Keeper's tools
    /// (the one in hand is not here) and a mug of tea, hot when the game opens.
    /// They stand right of the box, where the default view sees past it; the other boxes stand on the left. When a new box is set down there
    /// (the last moment) they slide along the shelf, and when the camera looks through them from the right they duck out of the way.
    /// </summary>
    public class ShelfThings : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static ShelfThings Instance { get; private set; }

        /// <summary>Tea: hot this long after the game opens, then the steam thins out until it is gone (seconds). [est]</summary>
        public const float HotFor = 90f, ColdAt = 240f;
        /// <summary>Away longer than this and there is a fresh mug. [est]</summary>
        public const float FreshAfter = 60f;
        /// <summary>How far the things slide to clear the new box's place (ShelfProps.SlotStep), and how long it takes.</summary>
        public const float Aside = 7.9f, AsideSeconds = 1.6f, DuckSeconds = 0.25f;
        /// <summary>A sun lower than this throws no longer shadow: the shadow casters shrink with it, or dusk lays them across the whole box.</summary>
        const float LongestShadowPitch = 30f;

        // cheats (the debug panel)
        public static bool DebugHide;
        public static int DebugLevel;

        BoxView box;
        Camera view;
        Transform root, low, shadow;
        MeshFilter wall, lowMesh, lowSoft, shadowMesh;
        Material solid, soft;
        int level = -1, toolKey = -1;
        float teaAge, pausedAt = -1f, aside, duck;
        static readonly int WindowId = Shader.PropertyToID("_Window"), SteamId = Shader.PropertyToID("_Steam");

        public int Level => level;
        /// <summary>1 hot, 0 cold.</summary>
        public float Steam => 1f - Mathf.InverseLerp(HotFor, ColdAt, teaAge);
        public float AsideNow => aside;
        public bool Ducked => duck > 0.5f;
        public bool Shown => root != null && root.gameObject.activeSelf;
        public bool HasSpade => (toolKey & 1) != 0;
        public bool HasTweezers => (toolKey & 2) != 0;
        public bool HasMister => (toolKey & 4) != 0;
        public float WindowStrength => soft != null ? soft.GetColor(WindowId).a : 0f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            var b = FindAnyObjectByType<BoxView>();
            if (b != null && b.GetComponent<ShelfThings>() == null) b.gameObject.AddComponent<ShelfThings>();
        }

        void OnEnable() { Instance = this; box = GetComponent<BoxView>(); Build(); }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            if (root != null)
            {
                foreach (var f in root.GetComponentsInChildren<MeshFilter>(true)) if (f != shadowMesh && f.sharedMesh != null) Destroy(f.sharedMesh); // the shadow shares the things' mesh
                Destroy(root.gameObject);
            }
            if (solid != null) Destroy(solid);
            if (soft != null) Destroy(soft);
            root = null; level = toolKey = -1;
        }

        void OnApplicationPause(bool pause)
        {
            if (pause) { pausedAt = Time.realtimeSinceStartup; return; }
            if (pausedAt >= 0f && Time.realtimeSinceStartup - pausedAt > FreshAfter) teaAge = 0f;
            pausedAt = -1f;
        }

        void Build()
        {
            if (box == null || root != null) return;
            solid = new Material(box.SolidMaterial) { name = "ShelfThings", hideFlags = HideFlags.DontSave };
            solid.SetFloat("_SeasonSnow", -1f); // indoors: no autumn, no snow
            solid.SetFloat("_Wind", 0.05f); solid.SetFloat("_WindSpeed", 0.9f);
            soft = new Material(Resources.Load<Shader>("ShelfSoft")) { name = "ShelfSoft", hideFlags = HideFlags.DontSave };
            root = Child(transform, "ShelfThings");
            low = Child(root, "On the shelf");
            wall = Part(root, "On the wall", solid, ShadowCastingMode.On);
            Part(root, "Window light", soft, ShadowCastingMode.Off).sharedMesh = ShelfThingsMesh.WindowLight();
            lowMesh = Part(low, "Things", solid, ShadowCastingMode.Off);
            lowSoft = Part(low, "Shade and steam", soft, ShadowCastingMode.Off);
            shadowMesh = Part(low, "Shadow", solid, ShadowCastingMode.ShadowsOnly);
            shadow = shadowMesh.transform;
            Refresh();
            Light();
        }

        static Transform Child(Transform parent, string name)
        {
            var t = new GameObject(name) { hideFlags = HideFlags.DontSave }.transform;
            t.SetParent(parent, false);
            return t;
        }

        static MeshFilter Part(Transform parent, string name, Material mat, ShadowCastingMode shadows)
        {
            var go = Child(parent, name).gameObject;
            var f = go.AddComponent<MeshFilter>();
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat; r.shadowCastingMode = shadows; r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return f;
        }

        /// <summary>How far the Keeper's town has come: 1 camp, 2 village, 3 town; 3 for good once a box is finished.</summary>
        static int LevelNow()
        {
            if (DebugLevel > 0) return Mathf.Clamp(DebugLevel, 1, 3);
            var clock = GameClock.Instance;
            if (clock == null) return 1;
            if (clock.Shelf != null && clock.Shelf.boxes.Any(b => b.museum)) return 3;
            return clock.ActiveSim != null ? Mathf.Clamp((int)clock.ActiveSim.State.era + 1, 1, 3) : 1;
        }

        static int ToolsNow()
        {
            var hand = GameHud.Instance != null ? GameHud.Instance.Hand : GameHud.KitTool.None;
            return (hand != GameHud.KitTool.Landscape ? 1 : 0) | (hand != GameHud.KitTool.Tweezers ? 2 : 0) | (hand != GameHud.KitTool.Mister ? 4 : 0);
        }

        /// <summary>Rebuilds a mesh only when what it shows changed.</summary>
        void Refresh()
        {
            int l = LevelNow(), k = ToolsNow();
            if (l != level)
            {
                level = l;
                var mb = new MeshBuilder(9) { jitter = 0.03f };
                ShelfThingsMesh.Wall(mb, l);
                Swap(wall, mb.ToMesh("ShelfWallThings"));
            }
            if (k != toolKey)
            {
                toolKey = k;
                var mb = new MeshBuilder(9) { jitter = 0.03f };
                ShelfThingsMesh.Low(mb, HasSpade, HasTweezers, HasMister);
                Swap(lowMesh, mb.ToMesh("ShelfLowThings"));
                shadowMesh.sharedMesh = lowMesh.sharedMesh;
                Swap(lowSoft, ShelfThingsMesh.LowSoft(HasMister));
            }
        }

        static void Swap(MeshFilter f, Mesh m)
        {
            var old = f.sharedMesh;
            m.hideFlags = HideFlags.DontSave;
            f.sharedMesh = m;
            if (old != null) Destroy(old);
        }

        void LateUpdate()
        {
            if (root == null) return;
            if (root.gameObject.activeSelf == DebugHide) root.gameObject.SetActive(!DebugHide);
            float dt = Time.unscaledDeltaTime;
            teaAge += dt;
            if (DebugHide) return;
            Refresh();
            var done = BoxCompleteController.Instance;
            aside = Mathf.MoveTowards(aside, done != null && done.Playing ? 1f : 0f, dt / AsideSeconds);
            duck = Mathf.MoveTowards(duck, InTheWay() ? 1f : 0f, dt / DuckSeconds);
            Place();
            Light();
        }

        void Place()
        {
            float up = 1f - Mathf.SmoothStep(0f, 1f, duck);
            low.localPosition = new Vector3(Aside * Mathf.SmoothStep(0f, 1f, aside), ShelfThingsMesh.ShelfY * (1f - up), 0f);
            low.localScale = new Vector3(1f, Mathf.Max(up, 0.001f), 1f);
            if (low.gameObject.activeSelf != up > 0.01f) low.gameObject.SetActive(up > 0.01f);
        }

        /// <summary>Do the things on the shelf stand between the camera and what it looks at?</summary>
        bool InTheWay()
        {
            if (view == null) view = Camera.main;
            if (view == null) return false;
            var rig = view.GetComponent<BoxCamera>();
            if (rig == null || !rig.isActiveAndEnabled) return false;
            return Blocks(transform.InverseTransformPoint(view.transform.position), transform.InverseTransformPoint(rig.target));
        }

        /// <summary>Does the line from the camera to its focus pass through the things (box space)?</summary>
        public static bool Blocks(Vector3 from, Vector3 to)
        {
            var d = to - from;
            return ShelfThingsMesh.LowBounds.IntersectRay(new Ray(from, d), out float at) && at < d.magnitude;
        }

        /// <summary>The nearest of the things along the view, for the camera's near plane; far away when there are none.</summary>
        public static float NearDepth(Vector3 pos, Vector3 forward)
        {
            if (Instance == null || !Instance.Shown) return float.MaxValue;
            return Mathf.Min(Depth(ShelfThingsMesh.LowBounds, pos, forward), Depth(ShelfThingsMesh.WallBounds, pos, forward));
        }

        static float Depth(Bounds b, Vector3 pos, Vector3 forward)
            => Vector3.Dot(b.center - pos, forward) - Mathf.Abs(forward.x) * b.extents.x - Mathf.Abs(forward.y) * b.extents.y - Mathf.Abs(forward.z) * b.extents.z;

        // ---------------- the hour ----------------
        void Light()
        {
            bool drives = DayLightDriver.Driving;
            var v = drives ? DayLightDriver.Instance.Current : default;
            float day = drives ? v.Daylight : 1f, pitch = drives ? v.SunPitch : 42f;
            var sun = drives ? new Color(v.SunColor.R, v.SunColor.G, v.SunColor.B) : new Color(1f, 0.95f, 0.85f);
            soft.SetColor(WindowId, WindowColour(day, drives ? v.SunIntensity : 1.3f, sun));
            var steam = Color.Lerp(new Color(0.6f, 0.66f, 0.85f), Color.white, day);
            steam.a = 0.5f * Steam;
            soft.SetColor(SteamId, steam);
            float k = ShadowHeight(pitch);
            shadow.localScale = new Vector3(1f, k, 1f);
            shadow.localPosition = new Vector3(0f, ShelfThingsMesh.ShelfY * (1f - k), 0f);
        }

        /// <summary>The light on the wall: the sun's colour by day, a faint blue at night, nothing while the sun and the moon change places.</summary>
        public static Color WindowColour(float daylight, float intensity, Color sun)
        {
            float d = Mathf.SmoothStep(0f, 1f, daylight / 0.3f);
            var c = Color.Lerp(new Color(0.62f, 0.72f, 1f), Color.Lerp(sun, Color.white, 0.35f), d);
            float bright = 1f + 0.35f * d * Mathf.Clamp01(intensity / 1.2f); // the wall is bright at noon: the window's light must be brighter still
            c = new Color(c.r * bright, c.g * bright, c.b * bright * Mathf.Lerp(1f, 0.93f, d));
            c.a = Mathf.Lerp(0.16f * Mathf.Clamp01(intensity / 0.3f), 0.58f * Mathf.Clamp01(intensity / 0.75f), d);
            return c;
        }

        /// <summary>How tall the shadow casters stand (1 = as they are), so a low sun's shadow gets no longer than at <see cref="LongestShadowPitch"/>.</summary>
        public static float ShadowHeight(float sunPitch)
            => Mathf.Clamp(Mathf.Tan(Mathf.Max(1f, sunPitch) * Mathf.Deg2Rad) / Mathf.Tan(LongestShadowPitch * Mathf.Deg2Rad), 0.02f, 1f);

        // ---------------- cheats ----------------
        public static string DebugTea(bool hot)
        {
            if (Instance == null) return "no shelf things";
            Instance.teaAge = hot ? 0f : ColdAt;
            return hot ? "a fresh mug" : "the tea is cold";
        }

        public static string DebugStatus() => Instance == null ? "none"
            : $"era {Instance.level}{(DebugLevel > 0 ? " (forced)" : "")} · steam {Instance.Steam:0.0} · window {Instance.WindowStrength:0.00} · aside {Instance.aside:0.0}{(Instance.Ducked ? " · ducked" : "")}";
    }
}
