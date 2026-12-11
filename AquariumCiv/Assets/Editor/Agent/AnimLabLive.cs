// #353 AnimLab, live clips: the real game in play mode (a play group of real kids, a hunt with the real herd), for what a
// staged AnimBench clip can't show. One play-mode session for every live clip in the queue:
//   EnterPlay()  (edit mode)  an empty scene, then play mode (a domain reload; nothing below survives it, state is on disk)
//   Load(seed)   (play mode)  a sandboxed save (the player's is never touched), the seed, the Slice scene, every bootstrap,
//                             the first run skipped; Status() says "ready" when it's up
//   the request's own setup code (live.setup, through `script eval`): cheats that start the scene state
//   Begin(json)               PeopleView.HandDriven, Time.captureDeltaTime = 1/fps: every frame the game moves exactly one
//                             step (PeopleView.Tick by hand, everything else on the capture clock) and both cameras render
//                             through URP post into out/<clip>/frames, as the edit-mode lab does; Status() says "done"
//   ExitPlay()
// Tools/animlab.sh live drives it with bounded calls, then post.py makes the same videos and sheets.
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using AquariumCiv.Life;
using AquariumCiv.View;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace AquariumCiv.EditorTools
{
    /// <summary>What a live request asks for ("live" in the clip JSON; prep.py passes it as JSON).</summary>
    [System.Serializable]
    public sealed class LiveSpec
    {
        public string clip, outDir;
        /// <summary>Seconds stepped before recording (unrecorded), then recorded, at fps.</summary>
        public float warm = 1f, seconds = 6f, fps = 30f;
        /// <summary>#692 p5 retakes: ≥ 0 keeps warming (unrecorded, at most 30 s more) until the camp use playing now is this many seconds before
        /// its hit (<c>CampScene.a</c>), so a long walk to the spot is not the clip. −1: off.</summary>
        public float lead = -1f;
        /// <summary>p9 reshoot: keep warming (unrecorded, at most 30 s more) until the follow finds its thing ("camp", "church", "house", "fire", "go:...").</summary>
        public bool waitFollow;
        /// <summary>p9 reshoot: each shot hides the roofs, walls and trees that stand between the camera and the focus (not the dolls).</summary>
        public bool cutaway;
        /// <summary>p9 reshoot: the wolves' views (WolfView, PackHuntView, WolfTrailView, WolfNightView) run on Time.unscaledTime, which
        /// Time.captureDeltaTime does not slow: each frame waits until 1/fps of real time has passed, so they keep the game's pace (keep fps
        /// low enough that a frame renders in under 1/fps).</summary>
        public bool realtime;
        /// <summary>p9 reshoot: objects hidden in every shot, by name prefix ('|' between them; e.g. "RitualBubbles", the symbol bubbles that
        /// BubblesOn = false leaves on).</summary>
        public string hide = "";
        /// <summary>#897 retakes (2026-12-09): objects the cutaway never hides, by name prefix ('|' between them; e.g. "House upgrade", the
        /// beat's own walls and roof, which a higher close camera cut away as if they stood in front of the focus).</summary>
        public string keep = "";
        /// <summary>"hunt" (whoever is on a hunt step), "play" (the kids at play), a doll name substring, or "" (the fixed focus).</summary>
        public string follow = "";
        public float fx, fz, span = 1.5f, closeSpan = 0.6f, yaw = 28f, pitch = 34f;
        /// <summary>The close camera's pitch (negative: <see cref="pitch"/>, as before).</summary>
        public float closePitch = -1f;
        /// <summary>2026-12-03 move-out reshoot: the near clip plane sits this many spans in front of the focus (0 = off), so roofs and tree
        /// crowns between the camera and the movers are cut off; the cutaway hides whole renderers only, and the box's houses and trees are
        /// drawn in shared chunk meshes it can't hide.</summary>
        public float nearCut = 0f;
        /// <summary>#897 retakes (2026-12-09): the close camera's own near cut (spans; −1 = <see cref="nearCut"/>). The wide shot needs the
        /// cut to drop the roofs in front of it; at the close shot's short span the same 0.3 sliced the dolls standing a step in front of the door.</summary>
        public float closeNearCut = -1f;
        /// <summary>#897 retakes: the close camera aims this far (box units) above the focus, so a beat on a roof is in frame (the "camp"
        /// focus is on the ground in front of the house; the roofer's head was cut by the frame's top).</summary>
        public float closeLift = 0f;
        /// <summary>#926 (2026-12-09): the wide camera aims this far (box units) above the focus (a church's bell tower in frame).</summary>
        public float lift = 0f;
        public int dw = 480, dh = 360, cw = 360, ch = 360;
    }

    public static class AnimLabLive
    {
        /// <summary>#695: a setup step can turn the camera to a thing's front (CampCheats.FrontYaw); null: the request's yaw.</summary>
        public static float? YawOverride;
        const string SlicePath = "Assets/Game/Scenes/Slice.unity";
        static string SaveDir => Path.Combine(LabBatch.Root, "save");
        static string PrevScenePath => Path.Combine(LabBatch.Root, "prev-scene.txt");

        static string state = "idle";
        static LiveSpec spec;
        static int loadFrame = -1, frame, warmFrames, recFrames;
        static bool leadMet, followMet, followMissed;
        static double realStart;
        static int lateFrames;
        static Renderer[] cutRenderers;
        static int cutListFrame = -999;
        static readonly List<Renderer> cutHidden = new List<Renderer>();
        static Vector3 aimTarget;
        static Camera cam;
        static Texture2D readback;
        static readonly Dictionary<(int, int), Texture2D> readbacks = new Dictionary<(int, int), Texture2D>();
        static Vector2 followAt;
        static bool followSet;
        static string goSeen = "";
        /// <summary>#861 step 2b: the "moveout" follow's people (the newest move to a square house: its household), found once per clip.</summary>
        static readonly List<int> moveKeys = new List<int>();
        static bool moveKeysSet;
        static int ecologyWas = -1;

        // ------------------------------------------------------------------ session

        public static string EnterPlay()
        {
            if (EditorApplication.isPlaying) return "already playing";
            for (int i = 0; i < SceneManager.sceneCount; i++)
                if (SceneManager.GetSceneAt(i).isDirty) return $"ERROR: scene '{SceneManager.GetSceneAt(i).name}' has unsaved changes";
            var active = SceneManager.GetActiveScene();
            if (!File.Exists(PrevScenePath) && !string.IsNullOrEmpty(active.path)) File.WriteAllText(PrevScenePath, active.path);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            EditorApplication.EnterPlaymode();
            return "entering play mode";
        }

        /// <summary><paramref name="ecology"/>: 1 = the living land on (P8), 0 = off, -1 = the Editor's pref as it is. The pref is
        /// put back as soon as the box has read it.</summary>
        public static string Load(int seed, int ecology = 1)
        {
            YawOverride = null; AquariumCiv.View.CampLife.LabCamYaw = null;
            if (!EditorApplication.isPlaying) return "ERROR: not in play mode";
            // 2026-12-07 (b87-shutter-up snapped shut at 9.7 s, then 14.1 s): nobody touches a live clip, so after ~20 s idle in the
            // first sitting the session close (EveningTalkView) began, set the hour to the evening, cleared the live scenes and gathered
            // everyone at the fire, mid-clip. Off for every live clip, as PlayTestBase.OpenSlice does; ExitPlay puts it back.
            AquariumCiv.View.EveningTalkView.AutoStart = false;
            ecologyWas = -1;
            if (ecology >= 0)
            {
                ecologyWas = AquariumCiv.Game.GameClock.EcologyPref ? 1 : 0;
                AquariumCiv.Game.GameClock.EcologyPref = ecology == 1;
            }
            if (Directory.Exists(SaveDir)) Directory.Delete(SaveDir, true);
            Directory.CreateDirectory(SaveDir);
            AquariumCiv.Game.GameClock.SaveFolderOverride = SaveDir;
            if (seed != 0) AquariumCiv.Game.GameClock.DebugNextSeed = seed;
            EditorSceneManager.LoadSceneAsyncInPlayMode(SlicePath, new LoadSceneParameters(LoadSceneMode.Single));
            state = "loading";
            loadFrame = Time.frameCount;
            Runner.Ensure();
            return "loading " + SlicePath;
        }

        public static string Status() => spec != null && state == "recording"
            ? $"recording {frame}/{warmFrames + recFrames}" : state;

        public static string ExitPlay()
        {
            Stop();
            AquariumCiv.View.EveningTalkView.AutoStart = true;
            AquariumCiv.Sim.Settle.ChurchLooks.DebugOverride = -1; // #926: a clip's church look (setup cheat) must not outlive the run: it is static and leaked into ChurchLotTests
            if (EditorApplication.isPlaying) EditorApplication.ExitPlaymode();
            return "exiting play mode";
        }

        /// <summary>The [RuntimeInitializeOnLoadMethod(AfterSceneLoad)] methods: Unity runs them after the first scene only (PlayTests' Bootstraps).</summary>
        static int RunBootstraps()
        {
            int n = 0;
            foreach (var a in System.AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = a.GetName().Name;
                if (!name.StartsWith("AquariumCiv.") || name.Contains("Tests")) continue;
                foreach (var t in a.GetTypes())
                    foreach (var m in t.GetMethods(BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                    {
                        var at = m.GetCustomAttribute<RuntimeInitializeOnLoadMethodAttribute>();
                        if (at != null && at.loadType == RuntimeInitializeLoadType.AfterSceneLoad) { m.Invoke(null, null); n++; }
                    }
            }
            TimeLapseView.Ensure();
            return n;
        }

        // ------------------------------------------------------------------ one clip

        public static string Begin(string json)
        {
            if (!EditorApplication.isPlaying) return "ERROR: not in play mode"; // a driver left running after play mode stopped
            if (state != "ready" && state != "done") return "ERROR: not ready (" + state + ")";
            var s = JsonUtility.FromJson<LiveSpec>(json);
            var pv = PeopleView.Find();
            if (pv == null) return "ERROR: no PeopleView";
            Directory.CreateDirectory(Path.Combine(s.outDir, "frames"));
            spec = s;
            frame = 0;
            warmFrames = Mathf.RoundToInt(s.warm * s.fps);
            leadMet = s.lead < 0f;
            followMet = !s.waitFollow; followMissed = false;
            lateFrames = 0;
            cutListFrame = -999;
            recFrames = Mathf.RoundToInt(s.seconds * s.fps) + 1;
            followSet = false; closeSet = false; followY = float.NaN; goSeen = ""; moveKeysSet = false; moveKeys.Clear();
            pv.HandDriven = true;
            Time.captureDeltaTime = 1f / s.fps;
            if (cam == null)
            {
                var go = new GameObject("AnimLabLiveCamera"); // DontDestroyOnLoad only: a DontSave root outlives play mode (LeakCheck)
                Object.DontDestroyOnLoad(go);
                cam = go.AddComponent<Camera>();
                cam.enabled = false;
                var main = Camera.main;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = main != null ? main.backgroundColor : new Color(0.9f, 0.86f, 0.8f);
                cam.fieldOfView = 22f;
                cam.nearClipPlane = 0.05f;
                cam.farClipPlane = 60f;
                if (main != null) cam.cullingMask = main.cullingMask;
                var data = go.AddComponent<UniversalAdditionalCameraData>();
                data.renderPostProcessing = true;
                data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            }
            state = "recording";
            return $"recording {s.clip}: {warmFrames} warm + {recFrames} frames";
        }

        static void Stop()
        {
            var pv = PeopleView.Find();
            if (pv != null) pv.HandDriven = false;
            Time.captureDeltaTime = 0f;
            HitFx.DrawCamera = null;
        }

        /// <summary>#708/#709: the height the cameras aim at for the "glass" and "nest" follows (NaN = the ground there).</summary>
        static float followY = float.NaN;

        /// <summary>#708/#709 follows: "fish" (the school's centre on the water), "glass" (the fish on the pond's wall, aimed at their height),
        /// "nest" (the nest in its bush). False for any other follow.</summary>
        static bool ThingFocus(out Vector3 world)
        {
            world = default;
            var box = Object.FindAnyObjectByType<BoxView>();
            if (box == null || box.Root == null) return false;
            if (spec.follow == "nest")
            {
                var nv = NestView.Instance;
                if (nv == null || !nv.NestShown && !nv.BirdShown) return false;
                world = box.Root.TransformPoint(nv.NestLocal);
                return true;
            }
            if (spec.follow == "church") // #926: the town church's door yard (the rope's hook and the keeper's spot), held still
            {
                var pvh = PeopleView.Find();
                if (pvh == null || !pvh.Camp.BellRopeGeo(out var rope)) return false;
                var f = rope.door + rope.outward * 0.1f;
                world = box.Root.TransformPoint(new Vector3(f.x, box.SurfaceHeight(f.x, f.y), f.y));
                return true;
            }
            if (spec.follow == "house") // #897 retakes: the house a beat upgrades (its door yard, held still); else the camp use's focus
            {
                var pvh = PeopleView.Find();
                var plan = pvh != null ? pvh.Camp.UpgradePlanNow(out _, out _) : null;
                if (plan != null && plan.house.w > 0f)
                {
                    var f = plan.house.Ground(0f, 0.1f);
                    world = box.Root.TransformPoint(new Vector3(f.x, box.SurfaceHeight(f.x, f.y), f.y));
                    return true;
                }
                var fh = pvh != null ? pvh.Camp.FocusNow() : null;
                if (plan == null || !(fh is Vector2 f2)) return false;
                world = box.Root.TransformPoint(new Vector3(f2.x, box.SurfaceHeight(f2.x, f2.y), f2.y));
                return true;
            }
            if (spec.follow == "camp") // #692: the camp use playing now (its focus: the fire, the pot, the pole)
            {
                var pvc = PeopleView.Find();
                var fc = pvc != null ? pvc.Camp.FocusNow() : null;
                if (!(fc is Vector2 f)) return false;
                world = box.Root.TransformPoint(new Vector3(f.x, box.SurfaceHeight(f.x, f.y), f.y));
                return true;
            }
            if (spec.follow == "fishgrab")
            {
                var pv = PeopleView.Find();
                if (pv == null || !pv.KidPlay.FishGrabSpot(out var e)) return false;
                world = box.Root.TransformPoint(new Vector3(e.x, box.SurfaceHeight(e.x, e.y), e.y));
                return true;
            }
            if (spec.follow == "fire") // sign-off p9: the camp's fire (the howl, the eyes)
            {
                var pvf = PeopleView.Find();
                if (pvf == null || pvf.Planner == null || !pvf.Planner.FirePoint(out float x, out float z)) return false;
                world = box.Root.TransformPoint(new Vector3(x, box.SurfaceHeight(x, z), z));
                return true;
            }
            if (spec.follow == "eyes") // polish-p9 (#441/#446): the wolves watching at the fire's edge, with the fire in the wide view (the eyes clip
            {                          // followed only the fire and showed no wolf); found once a wolf watches
                var pve = PeopleView.Find(); var wv = AquariumCiv.View.WolfView.Instance;
                if (pve == null || pve.Planner == null || wv == null || !pve.Planner.FirePoint(out float x, out float z)) return false;
                var watch = new List<Vector3>();
                if (wv.WatchersNow(watch) == 0) return false;
                var c = Vector3.zero; foreach (var w in watch) c += w; c /= watch.Count;
                float mx = x + (c.x - x) * 0.9f, mz = z + (c.z - z) * 0.9f; // nearer the wolves: the close camera holds them, the wide one the fire too
                world = box.Root.TransformPoint(new Vector3(mx, box.SurfaceHeight(mx, mz), mz));
                return true;
            }
            if (spec.follow.StartsWith("go:")) // sign-off p9: the middle of every active object whose name holds one of the '|' parts (wolves, ravens)
            {
                var parts = spec.follow.Substring(3).Split('|');
                var sum = Vector3.zero; int n = 0;
                var names = new System.Text.StringBuilder();
                // Resources.FindObjectsOfTypeAll: FindObjectsByType skips HideFlags.DontSave objects, and the wolves' holders are DontSave
                foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                {
                    if (!t.gameObject.activeInHierarchy || !t.gameObject.scene.IsValid()) continue;
                    foreach (var part in parts) if (part.Length > 0 && t.name.StartsWith(part)) { sum += t.position; n++; names.Append(t.name).Append(' '); break; }
                }
                // polish-p9 resume (#441): say when the follow's matches change (what the camera aims at, and when it loses them)
                string seen = n + ": " + names;
                if (seen != goSeen) { goSeen = seen; Debug.Log($"[AnimLab] go: follow frame {frame}: {seen}"); }
                if (n == 0) return false;
                world = sum / n;
                return true;
            }
            var fv = FishView.Instance;
            if (fv == null || fv.School == null || fv.School.fish.Count == 0) return false;
            if (spec.follow == "fish")
            {
                var c = fv.School.Centre;
                world = box.Root.TransformPoint(new Vector3(c.x, box.layout.eco.waterY, c.y));
                return true;
            }
            if (spec.follow == "glass")
            {
                var sum = Vector3.zero; int n = 0;
                foreach (var f in fv.School.fish) if (f.SideDrawn) { sum += fv.School.SidePosition(f); n++; }
                if (n == 0) return false;
                world = box.Root.TransformPoint(sum / n);
                return true;
            }
            return false;
        }

        /// <summary>waitFollow: the follow has its thing (a thing follow's focus, or a doll on a hunt step / at play / wading with the spear).</summary>
        static bool FollowFound(PeopleView pv)
        {
            if (spec.follow == "moveout")
            {
                foreach (var a in pv.Activities) if (MoveKeys(pv).Contains(a.who.Key) && pv.TryGetDollFeet(a.who, out _)) return true;
                return false;
            }
            if (spec.follow is "hunt" or "play" or "spear")
            {
                foreach (var a in pv.Activities)
                    if (spec.follow == "hunt" ? a.hunt != HuntPhase.None : spec.follow == "play" ? a.kind == ActivityKind.Play : SpearFishingView.Wading(a.who.Key))
                        return true;
                return false;
            }
            return ThingFocus(out _);
        }

        /// <summary>#861 step 2b "moveout" follow: the household of the newest move to a square house (LifePlanner.MoveOutCast), the movers
        /// the cheat "Move a young household to the square now" sets walking.</summary>
        static List<int> MoveKeys(PeopleView pv)
        {
            if (moveKeysSet) return moveKeys;
            var sim = AquariumCiv.Game.GameClock.Instance != null ? AquariumCiv.Game.GameClock.Instance.Sim : null;
            var moves = sim?.State.settle?.moves;
            if (moves == null || moves.Count == 0 || pv.Planner == null) return moveKeys; // no move yet: look again next frame
            var m = moves[moves.Count - 1];
            pv.Planner.MoveOutCast(m, moveKeys, out _, out _);
            moveKeysSet = true;
            // the camera stands over the square, looking from the square at the new house's front: the open paving between it and
            // the movers' last steps, no roofs in the way (2026-12-03 owner: the first clip's close camera was behind roofs and trees)
            var st = sim.Settlement;
            var to = st.Lots.Find(l => l.id == m.toLot);
            var sq = st.ChurchSquare();
            var box = Object.FindAnyObjectByType<BoxView>();
            if (to != null && sq != null && box != null)
            {
                var a = box.Root.TransformPoint(new Vector3(to.x, 0f, to.z));
                var b = box.Root.TransformPoint(new Vector3(sq.x, 0f, sq.z));
                var toCam = new Vector2(b.x - a.x, b.z - a.z);
                if (toCam.sqrMagnitude > 1e-6f) YawOverride = AquariumCiv.View.CampLife.YawFor(toCam.normalized);
            }
            Debug.Log($"[AnimLab] moveout follow: {moveKeys.Count} movers ({string.Join(",", moveKeys)}), yaw {(YawOverride.HasValue ? YawOverride.Value.ToString("0") : "spec")}");
            return moveKeys;
        }

        /// <summary>Where the cameras look this frame: the followed doll (eased), else the spec's focus.</summary>
        static Vector2 Focus(PeopleView pv)
        {
            var want = new Vector2(spec.fx, spec.fz);
            if (spec.follow is "fish" or "glass" or "nest" or "fishgrab" or "camp" or "church" or "house" or "fire" or "eyes" || spec.follow.StartsWith("go:"))
            {
                if (ThingFocus(out var w))
                {
                    want = new Vector2(w.x, w.z);
                    followY = spec.follow is "fish" or "fishgrab" or "camp" or "church" or "house" or "fire" or "eyes" ? float.NaN : (float.IsNaN(followY) ? w.y : Mathf.Lerp(followY, w.y, 0.08f));
                }
                else if (followSet) want = followAt; // polish-p9 resume (#441): lost (the knocked wolves gone into the trees): hold, never swing to (fx, fz)
            }
            else if (!string.IsNullOrEmpty(spec.follow))
            {
                var pts = new List<Vector3>();
                foreach (var a in pv.Activities)
                {
                    bool pick = spec.follow == "hunt" ? a.hunt != HuntPhase.None : spec.follow == "play" ? a.kind == ActivityKind.Play
                        : spec.follow == "moveout" ? MoveKeys(pv).Contains(a.who.Key) : spec.follow == "spear" && SpearFishingView.Wading(a.who.Key);
                    if (pick && pv.TryGetDollFeet(a.who, out var w)) pts.Add(w);
                }
                if (pts.Count == 0 && spec.follow != "hunt" && spec.follow != "play" && spec.follow != "spear" && spec.follow != "moveout")
                    foreach (var v in Resources.FindObjectsOfTypeAll<PegDollView>())
                        if (v.gameObject.activeInHierarchy && v.name.Contains(spec.follow)) { pts.Add(v.transform.position); break; }
                if (pts.Count > 0)
                {
                    var c = Vector3.zero;
                    foreach (var p in pts) c += p;
                    c /= pts.Count;
                    want = new Vector2(c.x, c.z);
                }
                else if (followSet) want = followAt; // polish-p9 resume: a lost doll holds the camera where it was
            }
            followAt = followSet ? Vector2.Lerp(followAt, want, 0.08f) : want;
            followSet = true;
            return followAt;
        }

        /// <summary>The close camera's focus: for "moveout" the first mover still walking (the grown-up with the bundle; the movers spread
        /// out, and their middle is empty ground), eased; else the wide camera's focus.</summary>
        static Vector2 CloseFocus(PeopleView pv, Vector2 wide)
        {
            if (spec.follow != "moveout") return wide;
            var want = closeSet ? closeAt : wide;
            foreach (int key in MoveKeys(pv))
            {
                bool found = false;
                foreach (var a in pv.Activities)
                    if (a.who.Key == key && pv.TryGetDollFeet(a.who, out var w)) { want = new Vector2(w.x, w.z); found = true; break; }
                if (found) break;
            }
            closeAt = closeSet ? Vector2.Lerp(closeAt, want, 0.15f) : want;
            closeSet = true;
            return closeAt;
        }
        static Vector2 closeAt;
        static bool closeSet;

        static void Aim(Vector2 focus, float span, float aspect, float pitch = -1f, float nearCut = -1f, float lift = 0f)
        {
            if (pitch < 0f) pitch = spec.pitch;
            if (nearCut < 0f) nearCut = spec.nearCut;
            float y = 0f;
            var box = Object.FindAnyObjectByType<BoxView>();
            if (box != null) y = box.SurfaceHeight(focus.x, focus.y);
            var target = float.IsNaN(followY) ? new Vector3(focus.x, y + 0.07f, focus.y) : new Vector3(focus.x, followY, focus.y); // #708/#709: the glass fish, the nest
            target.y += lift;
            float hfov = 2f * Mathf.Atan(Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * 0.5f) * aspect);
            float dist = span * 0.5f / Mathf.Tan(hfov * 0.5f);
            cam.transform.position = target + Quaternion.Euler(pitch, YawOverride ?? AquariumCiv.View.CampLife.LabCamYaw ?? spec.yaw, 0) * Vector3.back * dist;
            cam.transform.LookAt(target);
            cam.nearClipPlane = nearCut > 0f ? Mathf.Max(0.05f, dist - nearCut * span) : 0.05f;
            cam.aspect = aspect;
            aimTarget = target;
        }

        static void Shoot(int w, int h, string path)
        {
            var rt = RenderTexture.GetTemporary(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB, 1);
            cam.targetTexture = rt;
            HitFx.DrawCamera = cam; // #692 p3: the puffs' outlines and floors sized for this shot, not the far game camera
            if (HitFx.Instance != null) HitFx.Instance.Redraw();
            if (spec.cutaway || !string.IsNullOrEmpty(spec.hide)) CutAway(w / (float)h);
            cam.Render();
            foreach (var r in cutHidden) if (r != null) r.enabled = true;
            cutHidden.Clear();
            cam.targetTexture = null;
            var keep = RenderTexture.active;
            RenderTexture.active = rt;
            // #692: one readback per size (the two cameras alternate 480x360 and 360x360): a new one each frame without destroying the
            // last leaked ~2 MB a frame, 23 GB over a few clips, and the Editor died out of memory (tooling.md 2026-11-15)
            var key = (w, h);
            if (!readbacks.TryGetValue(key, out readback) || readback == null)
                readbacks[key] = readback = new Texture2D(w, h, TextureFormat.RGB24, false) { hideFlags = HideFlags.DontSave };
            readback.ReadPixels(new Rect(0, 0, w, h), 0, 0);
            readback.Apply(false);
            RenderTexture.active = keep;
            RenderTexture.ReleaseTemporary(rt);
            File.WriteAllBytes(path, readback.EncodeToJPG(92));
        }

        /// <summary>p9 reshoot (cutaway): hide every renderer whose bounds a ray from the camera to the focus (and four rays to the frame's
        /// middle edges) crosses before it reaches the scene: roofs, walls, trees. Dolls and big things (the ground, the glass) stay.</summary>
        static void CutAway(float aspect)
        {
            if (cutRenderers == null || frame - cutListFrame > 30)
            {
                var all = new List<Renderer>(); // FindObjectsByType skips HideFlags.DontSave objects (the box's pieces, the bubbles)
                foreach (var r in Resources.FindObjectsOfTypeAll<Renderer>()) if (r.gameObject.scene.IsValid()) all.Add(r);
                cutRenderers = all.ToArray();
                cutListFrame = frame;
            }
            var hideParts = string.IsNullOrEmpty(spec.hide) ? new string[0] : spec.hide.Split('|');
            var keepParts = string.IsNullOrEmpty(spec.keep) ? new string[0] : spec.keep.Split('|');
            var from = cam.transform.position;
            float dist = Vector3.Distance(from, aimTarget);
            float half = Mathf.Tan(cam.fieldOfView * Mathf.Deg2Rad * 0.5f) * dist * 0.8f;
            var up = cam.transform.up * half; var right = cam.transform.right * half * aspect;
            var aims = new[] { aimTarget, aimTarget + up, aimTarget - up * 0.6f, aimTarget + right, aimTarget - right };
            foreach (var r in cutRenderers)
            {
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                bool named = false;
                foreach (var part in hideParts) if (part.Length > 0 && r.name.StartsWith(part)) { named = true; break; }
                if (named) { r.enabled = false; cutHidden.Add(r); continue; }
                if (!spec.cutaway || r is ParticleSystemRenderer) continue;
                var b = r.bounds;
                if (b.size.x > 2.5f || b.size.z > 2.5f) continue; // the ground, the water, the glass
                if (r.GetComponentInParent<PegDollView>() != null) continue;
                if (FollowedPart(r.transform)) continue;
                bool kept = false;
                foreach (var part in keepParts) if (part.Length > 0 && r.name.StartsWith(part)) { kept = true; break; }
                if (kept) continue; // clipfix5 verify: never the followed things themselves (the knocked wolves were cut away at the focus)
                foreach (var a in aims)
                {
                    var dir = a - from; float len = dir.magnitude;
                    if (b.IntersectRay(new Ray(from, dir / len), out float hit) && hit < len - 0.25f && b.max.y > a.y + 0.04f)
                    { r.enabled = false; cutHidden.Add(r); break; }
                }
            }
        }

        /// <summary>clipfix5 verify: is this under an object a "go:" follow names (a wolf's QuadDoll has no component to tell it by)?</summary>
        static bool FollowedPart(Transform t)
        {
            if (spec.follow == null || !spec.follow.StartsWith("go:")) return false;
            var parts = spec.follow.Substring(3).Split('|');
            for (; t != null; t = t.parent) foreach (var part in parts) if (part.Length > 0 && t.name.StartsWith(part)) return true;
            return false;
        }

        /// <summary>One game frame: step the people by hand, then (past the warm-up) render both cameras.</summary>
        static void Step()
        {
            if (state == "loading")
            {
                if (Time.frameCount - loadFrame < 90 || PeopleView.Find() == null) return;
                if (ecologyWas >= 0) { AquariumCiv.Game.GameClock.EcologyPref = ecologyWas == 1; ecologyWas = -1; }
                int n = RunBootstraps();
                FirstRunView.DebugSkipAll();
                state = "ready";
                Debug.Log($"[AnimLab] live scene ready ({n} bootstraps)");
                return;
            }
            if (state != "recording" || spec == null) return;
            var pv = PeopleView.Find();
            if (pv == null) { state = "ERROR: PeopleView gone"; Stop(); return; }
            pv.Tick(1f / spec.fps);
            if (frame == warmFrames && !followMet)
            {
                bool found = FollowFound(pv);
                if (!found && warmFrames < Mathf.RoundToInt((spec.warm + 30f) * spec.fps)) warmFrames++;
                else
                {
                    followMet = true; followSet = false; closeSet = false;
                    // polish-p9 (#443): a follow that never found its thing records a clip with no subject (20 s of village, no wolf): say so,
                    // and end the clip as an ERROR so animlab.sh does not post it as done
                    followMissed = !found;
                    Debug.Log(found ? $"[AnimLab] follow found: recording from {warmFrames / spec.fps:0.0} s"
                                    : $"[AnimLab] follow NOT found: '{spec.follow}' matched nothing in 30 s");
                }
            }
            if (frame == warmFrames && followMet && !leadMet)
            {
                var until = pv.Camp.UntilA;
                if ((until == null || until.Value > spec.lead) && warmFrames < Mathf.RoundToInt((spec.warm + 30f) * spec.fps)) warmFrames++;
                else { leadMet = true; followSet = false; closeSet = false; /* the camera snaps onto the use, not easing in from the last focus */ Debug.Log($"[AnimLab] lead met: recording from {warmFrames / spec.fps:0.0} s ({(until.HasValue ? until.Value.ToString("0.0") : "no scene")} s before the hit)"); }
            }
            if (frame >= warmFrames)
            {
                int f = frame - warmFrames;
                var focus = Focus(pv);
                string dir = Path.Combine(spec.outDir, "frames");
                Aim(focus, spec.span, spec.dw / (float)spec.dh, -1f, -1f, spec.lift);
                Shoot(spec.dw, spec.dh, Path.Combine(dir, $"d_{f:00000}.jpg"));
                Aim(CloseFocus(pv, focus), spec.closeSpan, spec.cw / (float)spec.ch, spec.closePitch, spec.closeNearCut, spec.closeLift);
                Shoot(spec.cw, spec.ch, Path.Combine(dir, $"c_{f:00000}.jpg"));
            }
            else Focus(pv);
            if (spec.realtime)
            {
                if (frame == 0) realStart = Time.realtimeSinceStartupAsDouble;
                double due = realStart + (frame + 1) / (double)spec.fps;
                while (Time.realtimeSinceStartupAsDouble < due) { }
                if (Time.realtimeSinceStartupAsDouble > due + 0.5 / spec.fps) lateFrames++;
            }
            frame++;
            if (frame >= warmFrames + recFrames)
            {
                Stop();
                if (spec.realtime) Debug.Log($"[AnimLab] realtime: {lateFrames} of {frame} frames rendered slower than 1/{spec.fps:0} s");
                WriteMeta();
                state = followMissed ? $"ERROR: the follow '{spec.follow}' never found its thing (waitFollow gave up after 30 s): no subject in the clip" : "done";
            }
        }

        /// <summary>A track.json / lab.json stand-in, so post.py treats a live clip like a staged one (no hits: the live game has no track).</summary>
        static void WriteMeta()
        {
            var inv = CultureInfo.InvariantCulture;
            Directory.CreateDirectory(Path.Combine(spec.outDir, "bench"));
            float dur = (recFrames - 1) / spec.fps;
            File.WriteAllText(Path.Combine(spec.outDir, "bench", "track.json"), string.Format(inv,
                "{{\"format\":\"animlab-live/1\",\"clip\":\"{0}\",\"fps\":{1},\"duration\":{2},\"frames\":{3},\"sheet\":{{\"from\":0,\"to\":{2},\"frames\":24,\"columns\":6}},\"hits\":[]}}",
                spec.clip, spec.fps, dur, recFrames));
        }

        /// <summary>Calls <see cref="Step"/> once per game frame, after every Update (so PeopleView's hand tick is the frame's last).</summary>
        sealed class Runner : MonoBehaviour
        {
            static Runner instance;
            public static void Ensure()
            {
                if (instance != null) return;
                var go = new GameObject("AnimLabLiveRunner"); // DontDestroyOnLoad only: dies with play mode
                Object.DontDestroyOnLoad(go);
                instance = go.AddComponent<Runner>();
            }
            void LateUpdate() => Step();
        }
    }
}
