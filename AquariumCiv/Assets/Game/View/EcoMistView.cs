using AquariumCiv.Audio;
using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Sim;
using UnityEngine;
using UnityEngine.InputSystem;

namespace AquariumCiv.View
{
    /// <summary>
    /// P8 misting (keepers-hands.md §3.1, #244): hold a finger still on the land and a fine mist drifts down there; the
    /// sim wets the ground at once and its core greens live (the user, 2026-11-02: an answer to every early mist). No hand
    /// or bottle is shown. <b>A temporary input</b> until the kit button (#249) is signed off: it never claims a press,
    /// it only takes over a press that stays still for <see cref="holdDelay"/>, and while it mists the camera holds still
    /// (<see cref="BoxCamera.HoldOrbitUntil"/>). Sliding the finger then mists along the way. Only while the living
    /// land is on, outside the other tools' modes and sheets.
    /// </summary>
    [DefaultExecutionOrder(-15)]
    public class EcoMistView : MonoBehaviour, ICameraGate
    {
        public static bool AutoCreate = true;
        public static EcoMistView Instance { get; private set; }

        [Tooltip("A press that stays within the slop this long starts the mist (seconds).")] public float holdDelay = 0.4f; // longer than a tap (GlassVoice.TapMaxSeconds 0.35): a hold never also opens a card
        [Tooltip("How far a finger may wander before the hold is a drag (share of screen height).")] public float slop = 0.02f;
        [Tooltip("The sim is told about the mist this often while it runs (seconds).")] public float pulseSeconds = 0.25f;
        [Tooltip("The box refreshes (rebuilds the greened chunk) this often while misting, and when it ends (seconds).")] public float refreshSeconds = 1.2f;

        BoxView box;
        BoxCamera cam;
        GameHud hud;
        ParticleSystem mist, splash, haze, ripples;
        Material dropMat, rippleMat;
        /// <summary>#944 follow-up: the pond rings' own wet albedo. The droplets' 0.4 (mock a) keeps them dark on the land, but a pale ring
        /// that dark is lost on the water; the rings stay lit by the land's light (no glow at dusk), only paler.</summary>
        public const float RippleAlbedo = 0.85f;
        MistSound sound;
        bool pressed, misting;
        float pressT, pulseT, refreshT;
        Vector2 pressPos;
        bool dirty;
        // How long the finger has stayed about one spot (seconds): the mist reaches further the longer it lingers and only a long
        // dwell soaks the ground to puddles. Sliding on resets it.
        float dwell;
        Vector3 dwellAt;
        bool dwellOn;
        [Tooltip("While the mister is held, chunk rebuilds skip the AO bake and go one a frame; AO catches up when the finger lifts (#277).")] public bool cheapStrokes = true;
        /// <summary>The old nozzle's height over the ground (box units), straight over the land point; since #963 the nozzle sits on the
        /// finger's ray (<see cref="Aim"/>) and this is only the speeds' reference (MistFall.BaseHeight).</summary>
        public const float NozzleHeight = 0.5f;

        /// <summary>How long the finger has lingered about one spot (seconds), for tests and the debug panel.</summary>
        public float Dwell => dwell;
        /// <summary>How far the spray reaches now (box units), from the sim's radius for this dwell.</summary>
        public float SprayRadius { get; private set; }
        public MistSound Sound => sound;
        /// <summary>The droplets are flying (tests).</summary>
        public bool Spraying => mist != null && mist.isEmitting;
        public bool Misting => misting;
        public int MistPulses { get; private set; }
        /// <summary>The last point misted on the ground (box-local), for tests and the debug panel.</summary>
        public Vector3 LastMist { get; private set; }

        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            var b = FindAnyObjectByType<BoxView>();
            if (b != null && b.GetComponent<EcoMistView>() == null) b.gameObject.AddComponent<EcoMistView>();
        }

        void OnEnable()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            box = GetComponent<BoxView>();
            EcoSurface.Ensure(box); // the wet ground, shoots, green patch and puddles this mist leaves
            PuddleLife.Ensure(box); // and the people and rabbit who use its puddles
            sound = GetComponent<MistSound>() ?? gameObject.AddComponent<MistSound>();
            WarmUp();
        }

        /// <summary>#296: the spray's particle systems are made at load and each draws one invisible droplet once, so the first
        /// spray of a session makes nothing and compiles nothing (the tester measured a 120-135 ms frame there).</summary>
        void WarmUp()
        {
            if (mist != null) return;
            mist = MakeSpray(false); splash = MakeSpray(true); haze = MakeHaze(); ripples = MakeRipples();
            var at = box != null && box.land != null ? box.transform.TransformPoint(box.land.OnGround(0f, 0f) + Vector3.up * 0.2f) : transform.position;
            foreach (var ps in new[] { mist, splash, haze, ripples })
            {
                ps.transform.position = at;
                ps.Emit(new ParticleSystem.EmitParams { position = at, applyShapeToPosition = false, startColor = new Color32(255, 255, 255, 0), startSize = 0.001f, startLifetime = 0.05f, velocity = Vector3.zero }, 1);
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }
            WarmedUp = true;
        }

        /// <summary>The spray was made and drawn once at load (tests).</summary>
        public bool WarmedUp { get; private set; }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            cam?.RemoveGate(this);
            if (box != null && box.deferAO) { box.deferAO = false; box.FlushAo(); }
            sound?.SetSpray(0f);
            if (mist != null) Destroy(mist.gameObject);
            if (splash != null) Destroy(splash.gameObject);
            if (haze != null) Destroy(haze.gameObject);
            if (ripples != null) Destroy(ripples.gameObject);
            mist = splash = haze = ripples = null;
        }

        bool Usable(SimCore sim)
        {
            if (sim == null || !sim.EcologyOn || box == null) return false;
            hud ??= GameHud.Instance;
            // The first run hides the HUD until it's done, and its first mist is this gesture (#248): hidden only blocks outside it.
            if (hud != null && ((!hud.IsVisible && !sim.State.firstRun.active) || hud.CleanMode || hud.CameraMode || hud.SheetOpen)) return false;
            // In the first run the mist is its own step's: not while wiping or naming (build 15: misting on the name step hid "Name it").
            // A hold that began on the mist step keeps spraying while the finger stays down after the step moves on (#295: it
            // cut out ~1 s in, as the first green came); a new press on the name step still does nothing.
            if (sim.State.firstRun.active && sim.State.firstRun.step != (int)FirstRunStep.Rain && !misting) return false;
            var shaping = ShapingView.Instance;
            if (shaping != null && shaping.ShapeMode) return false;
            var cards = PersonCardView.Instance;
            if (cards != null && (cards.AnyOpen || cards.BuildingOpen)) return false;
            return true;
        }

        /// <summary>How long this frame's Update took (ms), for the frame-time tests (#296).</summary>
        public double LastUpdateMs { get; private set; }
        readonly System.Diagnostics.Stopwatch updateWatch = new();

        void Update()
        {
            updateWatch.Restart();
            Step();
            LastUpdateMs = updateWatch.Elapsed.TotalMilliseconds;
        }

        void Step()
        {
            var sim = Sim;
            _ = Cam; // registers the camera gate
            float dt = Time.unscaledDeltaTime;
            // The glass shows the air's humidity (keepers-hands §5.1): eased, so a wipe clears it over a moment, not a frame.
            if (box != null)
            {
                float want = sim != null && sim.EcologyOn ? sim.EcoDroplets : 0f;
                if (Mathf.Abs(want - box.Droplets) > 0.001f) box.SetDroplets(Mathf.MoveTowards(box.Droplets, want, dt * 0.8f));
            }
            int n = ReadPointer(out var pos);
            // #518: a press a second finger joined is the camera's until every finger is up (the finger left after a pinch never mists)
            if (n == 0) spoiled = false; else if (n > 1) spoiled = true;
            hud ??= GameHud.Instance;
            var hand = hud != null ? hud.Hand : GameHud.KitTool.None;
            // the tweezers are CareView's (#311), the life tool LifePlaceView's (#423), the seed SeedPlaceView's (#518): no hold-to-mist under them
            if (hand == GameHud.KitTool.Tweezers || hand == GameHud.KitTool.Life || hand == GameHud.KitTool.Seed || hand == GameHud.KitTool.Bush || hand == GameHud.KitTool.Landscape) { if (misting) EndMist(); pressed = false; return; }
            float now = Time.unscaledTime;
            if (n != 1 || spoiled || !Usable(sim))
            {
                // #518: the mister in hand waits a moment for a second finger; a tap quicker than that mists on its lift
                if (n == 0 && pressed && !misting && hand == GameHud.KitTool.Mister && !float.IsPositiveInfinity(pressT) && Usable(sim)) TapMist(sim, pressLast);
                if (misting && !(n == 0 && now < tapTailUntil)) EndMist();
                pressed = false;
                return;
            }
            bool inHand = hand == GameHud.KitTool.Mister; // the mister in hand: one finger mists at once and a drag mists along (keepers-hands 3.1)
            if (!pressed)
            {
                if (misting) EndMist(); // the tail of a tap's mist
                pressed = true; pressT = now; pressPos = pressLast = pos;
                if (UiInput.Over(pos)) pressT = float.PositiveInfinity; // a press on the UI is the UI's
                return;
            }
            pressLast = pos;
            if (!misting)
            {
                if (float.IsPositiveInfinity(pressT)) return;
                if (!inHand && (pos - pressPos).magnitude > slop * Mathf.Max(1, Screen.height)) { pressT = float.PositiveInfinity; return; } // a drag: the camera's
                if (!inHand && now - pressT < holdDelay) return;
                if (inHand && now - pressT < KitPress.SecondFingerGrace) return; // #518: a second finger may still land (a pan, a pinch)
                BeginMist();
            }
            var bc = Cam; if (bc != null) bc.HoldOrbitUntil = now + 0.25f;
            if (!Aim(pos, out var at, out var nozzle)) return;
            // Lingering: the same spot (within a quarter unit) keeps adding to the dwell; moving on starts it again.
            if (!dwellOn || (at - dwellAt).sqrMagnitude > DwellSlop * DwellSlop) { dwellAt = at; dwell = 0f; dwellOn = true; }
            dwell += dt;
            SprayRadius = sim.EcoMistRadius(dwell) * Reach;
            Spray(at, nozzle);
            pulseT += dt; refreshT += dt;
            // #1050: each pulse wets the stroke from the last pulse's spot to this one, so a drag leaves one unbroken band
            if (pulseT >= pulseSeconds) { Pulse(sim, at, pulseT, dwell, strokeOn ? strokeAt : at, Reach); pulseT = 0f; }
            if (refreshT >= (cheapStrokes ? StrokeRefreshSeconds : refreshSeconds) && dirty) { refreshT = 0f; dirty = false; box.Refresh(); }
        }

        // #1050: where the last pulse of this stroke misted (the next pulse wets the way from there)
        Vector3 strokeAt;
        bool strokeOn;
        /// <summary>#1050: the last pulse's stroke start and reach (tests).</summary>
        public Vector3 LastStrokeFrom { get; private set; }
        public float LastReach { get; private set; } = 1f;
        const float DwellSlop = 0.25f, StrokeRefreshSeconds = 1f; // #655: one rebuild pass a second while misting (was 0.35 s: a few a second, 4-40 ms each)

        void BeginMist()
        {
            misting = true; pulseT = pulseSeconds; refreshT = 0f; // on a person too: they get wet (tester: a hold there did nothing)
            dwell = 0f; dwellOn = false; strokeOn = false;
            // #277: while the finger is down the chunks rebuild without the AO bake, one a frame; the tint under the finger comes
            // first (EcoSurface) and the mesh follows. The AO catches up when the finger lifts.
            if (cheapStrokes && box != null) box.deferAO = true;
            Sfx.Haptic(HapticKind.Light); // one soft tick as the spray starts
        }

        BoxCamera Cam
        {
            get
            {
                if (cam == null && Camera.main != null) { cam = Camera.main.GetComponent<BoxCamera>(); cam?.AddGate(this); }
                return cam;
            }
        }

        /// <summary>The camera leaves one finger to the kit's mister and seed while one is in hand (two fingers still turn and zoom the view).</summary>
        public bool ClaimsPress(Vector2 screenPos)
        {
            hud ??= GameHud.Instance;
            if (hud == null || hud.Hand == GameHud.KitTool.None || UiInput.Over(screenPos)) return false;
            var sim = Sim;
            return sim != null && sim.EcologyOn && (hud.Hand == GameHud.KitTool.Mister ? Aim(screenPos, out _, out _) : Ground(screenPos, out _));
        }

        // ---------- #518: guards and the mister's quick tap ----------
        bool spoiled;
        Vector2 pressLast;
        float tapTailUntil = -9f;

        /// <summary>A tap with the mister in hand quicker than <see cref="KitPress.SecondFingerGrace"/>: one pulse where its spray lands, and the
        /// spray runs a moment longer so the tap is seen.</summary>
        void TapMist(SimCore sim, Vector2 pos)
        {
            if (!Aim(pos, out var at, out var nozzle)) return;
            BeginMist();
            dwellAt = at; dwellOn = true; dwell = Mathf.Max(Time.unscaledDeltaTime, 1f / 60f);
            SprayRadius = sim.EcoMistRadius(dwell) * Reach;
            Spray(at, nozzle);
            Pulse(sim, at, pulseSeconds, dwell, at, Reach);
            tapTailUntil = Time.unscaledTime + 0.25f;
        }

        void EndMist()
        {
            misting = false;
            dwellOn = false; dwell = 0f; strokeOn = false;
            if (mist != null) mist.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (splash != null) splash.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (haze != null) haze.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (ripples != null) ripples.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            sound?.SetSpray(0f);
            // The finger is up: the AO the stroke skipped is baked now, a chunk a frame (BoxView.CatchUp).
            if (box != null && box.deferAO) { box.deferAO = false; box.FlushAo(); box.CatchUp(); dirty = true; }
            if (dirty) { dirty = false; box.Refresh(); }
        }

        /// <summary>Mists the ground at a box-local point for this long (also the debug panel's "mist here" and tests).
        /// <paramref name="hold"/> is how long the finger has lingered there: it sets the reach and what soaks to puddles
        /// (default: the same as <paramref name="seconds"/>, a whole hold in one go).</summary>
        public void Pulse(SimCore sim, Vector3 at, float seconds, float hold = -1f) => Pulse(sim, at, seconds, hold, at, 1f);

        /// <summary>#1050: <see cref="Pulse(SimCore, Vector3, float, float)"/> along the stroke from <paramref name="from"/> (the last pulse's
        /// spot) to <paramref name="at"/>, with the wet band widened by <paramref name="reach"/> (the zoom's, <see cref="Reach"/>).</summary>
        public void Pulse(SimCore sim, Vector3 at, float seconds, float hold, Vector3 from, float reach)
        {
            if (sim == null || !sim.EcologyOn) return;
            int greened = sim.MistStroke(from.x, from.z, at.x, at.z, seconds, hold < 0f ? seconds : hold, reach).Count;
            strokeAt = at; strokeOn = misting;
            LastStrokeFrom = from; LastReach = reach;
            MistPulses++;
            LastMist = at;
            if (hud != null && hud.Hand == GameHud.KitTool.Mister) GameHud.NoteMisterUsed(); // its hint has done its job
            dirty = true;
            // The first mist of a box is its first answer (tester: too small at the default zoom): the camera leans in on it.
            if (greened > 0 && !leaned && sim.State.firstRun.active)
            {
                leaned = true;
                var bc = Cam;
                if (bc != null && !bc.IsFlying) bc.FlyTo(box.transform.TransformPoint(at), 0.62f, 1.4f);
            }
            if (greened > 0 && !sim.CatchingUp) GlassVoice.SayFirstMist(sim); // #564: the glass voice's first line, once
            // keepers-hands §2.1: every early mist gets an answer. Those near it stand in it, hands out and faces up; the
            // kids splash about (the rain's reaction, at the mist's spot). Once every couple of seconds while it runs.
            if (Time.unscaledTime - lastReact > 2f)
            {
                var pv = PeopleView.Find();
                if (pv != null && pv.Planner != null) { pv.Planner.ReactAt(AquariumCiv.Life.KeeperGesture.Rain, pv.Now, at.x, at.z, 1.4f); lastReact = Time.unscaledTime; Reactions++; }
            }
        }

        float lastReact = -99f;
        bool leaned;
        /// <summary>Times the people were asked to react to a mist (tests).</summary>
        public int Reactions { get; private set; }

        // ---------------- the spray itself: droplets from a nozzle at the finger down to the ground below it ----------------
        /// <summary>#963: where the finger's spray starts and lands, box-local. The nozzle sits on the finger's ray, up toward the camera,
        /// high enough that its fall spans <see cref="AquariumCiv.Lighting.MistFall.ScreenShare"/> of the screen; the drops fall straight down from it, so
        /// <paramref name="land"/> (where the ground is misted) shows on screen below the finger instead of under it. Over the drawn pond
        /// the land point is on the water's surface.</summary>
        /// <summary>#963: the last aim was by the front glass: its nozzle was raised over the finger (owner's option A).</summary>
        public bool ByTheGlass { get; private set; }

        /// <summary>#963: the last aim's numbers (tests and the shots).</summary>
        public string AimWhy { get; private set; } = "";

        /// <summary>#1050: the camera's zoom now (1 = the whole box; 1 with no box camera).</summary>
        float Zoom => Cam != null ? Cam.zoom : 1f;
        /// <summary>#1050: the share of the screen height the last aim's fall was sized for (tests and the shots).</summary>
        public float FallShare { get; private set; }
        /// <summary>#1050: how much wider than close in the mist reaches at this zoom (1 close in).</summary>
        public float Reach => AquariumCiv.Lighting.MistFall.ReachForZoom(Zoom);

        public bool Aim(Vector2 screen, out Vector3 land, out Vector3 nozzle)
        {
            land = nozzle = default;
            var c = Camera.main;
            if (c == null || box == null || box.land == null) return false;
            bool onLand = Ground(screen, out var hit);
            float over = 0f;
            if (!onLand && !(OverTheBack && OverLand(screen, out hit, out over))) return false;
            var ray = c.ScreenPointToRay(screen);
            var o = box.transform.InverseTransformPoint(ray.origin);
            var d = box.transform.InverseTransformDirection(ray.direction).normalized;
            float down = -d.y;
            // the fall's height from the real camera: how many screen heights one unit up at the hit spans there (the field-of-view
            // formula, MistFall.HeightFor, came out five times too short in the game's camera, 2026-12-10), then the share asked for
            Vector3 W(Vector3 local) => c.WorldToScreenPoint(box.transform.TransformPoint(local));
            float perUnit = (W(hit + Vector3.up).y - W(hit).y) / Mathf.Max(1f, c.pixelHeight);
            // #1050: the share goes with the zoom (6% close in down to 1.5% at the farthest: there the water lands about under the finger)
            float share = AquariumCiv.Lighting.MistFall.ShareForZoom(Zoom);
            FallShare = share;
            float h = perUnit > 1e-4f ? Mathf.Clamp(share / perUnit, AquariumCiv.Lighting.MistFall.MinHeight, AquariumCiv.Lighting.MistFall.MaxHeight)
                                      : AquariumCiv.Lighting.MistFall.HeightFor((hit - o).magnitude, c.fieldOfView, down, share);
            const float m = 0.05f; // Ground's own clamp from the glass
            if (!onLand)
            {
                // #1083: the spray lands below the finger, so the land by the far glass is under a finger held above that land, where the ray
                // meets no ground: the nozzle goes on the ray where it passes over the land, the fall's height up or as low as the ray gets there
                if (perUnit * over > share + OverSlack) return false; // well up on the far glass: not the land's
                float up = Mathf.Max(0f, h - over) / Mathf.Max(0.02f, down);
                nozzle = hit - d * up;
                nozzle.x = Mathf.Clamp(nozzle.x, -Land.HX + m, Land.HX - m); nozzle.z = Land.ClampZ(nozzle.z, m);
                land = box.land.OnGround(nozzle.x, nozzle.z);
                if (box.layout.eco.on && box.WaterDrawnAt(land.x, land.z)) land.y = Mathf.Max(land.y, box.layout.eco.waterY);
                ByTheGlass = false;
                AimWhy = $"over the back: zoom {Zoom:0.00} share {share:P1} h {h:0.00} over {over:0.00}";
                return true;
            }
            float s = AquariumCiv.Lighting.MistFall.BackAlongRay(hit.x, hit.z, d.x, d.z, down, h, -Land.HX + m, Land.HX - m, Land.ZMin + m, Land.ZMax - m);
            nozzle = hit - d * s;
            land = box.land.OnGround(nozzle.x, nozzle.z);
            if (box.layout.eco.on && box.WaterDrawnAt(land.x, land.z)) land.y = Mathf.Max(land.y, box.layout.eco.waterY);
            // owner, 2026-12-10 (#963, option A): by the front glass there is no land in front of the touched spot for the fall to reach, so
            // the height the ray can't give is added straight up: at the glass itself the spray starts above the finger and falls onto the
            // spot touched; further in it moves smoothly to "starts at the finger, lands below it"
            float lack = h - (nozzle.y - land.y);
            ByTheGlass = lack > 0.01f;
            if (ByTheGlass) nozzle.y += lack;
            AimWhy = $"zoom {Zoom:0.00} share {share:P1} per unit {perUnit:P1} dist {(hit - o).magnitude:0.00} fov {c.fieldOfView:0.0} down {down:0.00} h {h:0.00} back {s:0.00} hit ({hit.x:0.00},{hit.y:0.00},{hit.z:0.00}) raised {Mathf.Max(0f, lack):0.00}";
            return true;
        }

        /// <summary>#963: the screen point a finger holds so the spray lands on box-local (x, z): a few steps of "aim, see where it
        /// lands, move the finger by the miss" (tests and the shots). False when no finger lands within 0.1 u of it.</summary>
        public bool FingerFor(float x, float z, out Vector2 screen)
        {
            screen = default;
            var c = Camera.main;
            if (c == null || box == null || box.land == null) return false;
            Vector2 S(Vector3 local) { var p = c.WorldToScreenPoint(box.transform.TransformPoint(local)); return new Vector2(p.x, p.y); }
            var want = box.land.OnGround(x, z);
            var goal = S(want);
            screen = goal;
            float miss = float.MaxValue;
            for (int i = 0; i < 8; i++)
            {
                if (!Aim(screen, out var land, out _)) return false;
                miss = new Vector2(land.x - x, land.z - z).magnitude;
                if (miss < 0.02f) break;
                screen += goal - S(box.land.OnGround(land.x, land.z));
            }
            return miss < 0.1f;
        }

        /// <summary>#963: the last nozzle point (box-local), for tests and the shots.</summary>
        public Vector3 LastNozzle { get; private set; }
        /// <summary>#963: how far the drops fall now (box units, nozzle to the land or water).</summary>
        public float FallHeight { get; private set; }
        ParticleSystemRenderer mistR;
        const float DropSpeedMin = 1.1f, DropSpeedMax = 1.6f, DropGravity = 0.25f, DropStreak = 0.035f;

        static readonly int InsideId = Shader.PropertyToID("_Inside");
        /// <summary>#1093: the panes, for the shader: near the glass the cone and the haze reach past it, and what is outside isn't drawn.</summary>
        void KeepInside(Material m)
        {
            if (m == null) return;
            Vector3 a = box.transform.TransformPoint(new Vector3(-Land.HX, 0f, Land.ZMin)), b = box.transform.TransformPoint(new Vector3(Land.HX, 0f, Land.ZMax));
            m.SetVector(InsideId, new Vector4(Mathf.Min(a.x, b.x), Mathf.Min(a.z, b.z), Mathf.Max(a.x, b.x), Mathf.Max(a.z, b.z)));
        }

        void Spray(Vector3 at, Vector3 nozzleAt)
        {
            if (mist == null) WarmUp();
            var nozzle = box.transform.TransformPoint(nozzleAt);
            mist.transform.position = nozzle;
            LastNozzle = nozzleAt;
            KeepInside(dropMat); KeepInside(rippleMat);
            // #687 (the user, 2026-11-15: "water thrown over the pond shows water hitting water, a splash"): over the drawn pond the flecks
            // land on the water's surface and hop a little higher, and small rings spread and fade where the drops land
            OverWater = box.layout.eco.on && box.WaterDrawnAt(at.x, at.z);
            var landAt = OverWater ? new Vector3(at.x, box.layout.eco.waterY, at.z) : at;
            splash.transform.position = box.transform.TransformPoint(landAt + Vector3.up * (OverWater ? 0.003f : 0.01f));
            var hop = splash.velocityOverLifetime;
            hop.y = OverWater ? new ParticleSystem.MinMaxCurve(0.22f, 0.45f) : new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
            ripples.transform.position = box.transform.TransformPoint(landAt + Vector3.up * 0.002f);
            haze.transform.position = box.transform.TransformPoint(at + Vector3.up * 0.10f);
            // The droplets land across most of the reach: the cone opens as the mist widens with the dwell.
            float spread = Mathf.Max(0.2f, SprayRadius * 0.62f);
            float fall = Mathf.Max(0.05f, nozzleAt.y - landAt.y);
            FallHeight = fall;
            float cone = Mathf.Clamp(Mathf.Atan(spread / fall) * Mathf.Rad2Deg, 8f, 55f);
            var sh = mist.shape; sh.angle = cone;
            // #1050: a short fall (zoomed out) can't open the cone wide enough for a wide reach: the nozzle itself widens to make up the rest
            sh.radius = Mathf.Max(0.03f, spread - fall * Mathf.Tan(cone * Mathf.Deg2Rad));
            // #963: from higher the drops leave faster (the fall still lasts about as long, a little longer) and live until they reach
            // the land; their streaks keep the old length.
            float k = AquariumCiv.Lighting.MistFall.SpeedScale(fall);
            float g = Physics.gravity.magnitude * DropGravity / Mathf.Max(0.01f, box.transform.lossyScale.y);
            var mm = mist.main;
            mm.startSpeed = new ParticleSystem.MinMaxCurve(DropSpeedMin * k, DropSpeedMax * k);
            mm.startLifetime = new ParticleSystem.MinMaxCurve(AquariumCiv.Lighting.MistFall.FallSeconds(fall, DropSpeedMax * k, g),
                                                              AquariumCiv.Lighting.MistFall.FallSeconds(fall, DropSpeedMin * k * Mathf.Cos(cone * Mathf.Deg2Rad), g) * 1.05f);
            if (mistR == null) mistR = mist.GetComponent<ParticleSystemRenderer>();
            mistR.velocityScale = DropStreak / k;
            var sp = splash.shape; sp.radius = spread * 0.9f;
            var hz = haze.shape; hz.radius = spread * 0.75f;
            var rs = ripples.shape; rs.radius = spread * 0.8f;
            if (!mist.isEmitting) { mist.Play(); splash.Play(); haze.Play(); }
            if (OverWater && !ripples.isEmitting) ripples.Play();
            else if (!OverWater && ripples.isEmitting) ripples.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            sound?.SetSpray(Mathf.Lerp(0.7f, 1f, Mathf.InverseLerp(0.7f, 1f, SprayRadius / Mathf.Max(1f, Reach))));
        }

        /// <summary>The droplets: small, quick, stretched into streaks along their fall, pale blue-white and soft (not smoke), or
        /// the ground-level flecks where they land.</summary>
        ParticleSystem MakeSpray(bool ground)
        {
            var go = new GameObject(ground ? "MistSplash" : "MistSpray") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            var em = ps.emission;
            var sh = ps.shape;
            var r = go.GetComponent<ParticleSystemRenderer>();
            dropMat ??= EcoSurface.MakeMaterial("EcoDrop", 4, 5, 10);
            r.sharedMaterial = dropMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            if (!ground)
            {
                // fine droplets: many, small and see-through, so the spray reads as a falling mist, not a white tuft (tester run 1)
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.30f, 0.42f); // Spray sets both for each fall (#963)
                main.startSpeed = new ParticleSystem.MinMaxCurve(DropSpeedMin, DropSpeedMax);   // down: a half-unit fall in a third of a second
                main.startSize = new ParticleSystem.MinMaxCurve(0.0055f, 0.0105f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.70f, 0.86f, 1f, 0.42f), new Color(0.88f, 0.96f, 1f, 0.62f));
                main.gravityModifier = DropGravity;
                main.maxParticles = 1200;
                em.rateOverTime = 640f;
                sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30f; sh.radius = 0.03f;
                sh.rotation = new Vector3(90f, 0f, 0f); // pointing down
                r.renderMode = ParticleSystemRenderMode.Stretch;
                r.velocityScale = DropStreak; r.lengthScale = 1.6f;
            }
            else
            {
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.26f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(0.04f, 0.16f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.007f, 0.013f);
                main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.78f, 0.9f, 1f, 0.38f), new Color(1f, 1f, 1f, 0.5f));
                main.gravityModifier = 0.4f;
                main.maxParticles = 300;
                em.rateOverTime = 110f;
                sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.4f; sh.radiusThickness = 1f;
                sh.rotation = new Vector3(-90f, 0f, 0f); // the circle lies flat; the fleck hops up
                var vel = ps.velocityOverLifetime; vel.space = ParticleSystemSimulationSpace.World;
                // #299: every axis in the same mode (two constants), set before the module turns on, or Unity logs "Particle
                // Velocity curves must all be in the same mode" when y alone is a range and x/z keep their default single constant.
                vel.x = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.y = new ParticleSystem.MinMaxCurve(0.1f, 0.3f);
                vel.z = new ParticleSystem.MinMaxCurve(0f, 0f);
                vel.enabled = true;
                r.renderMode = ParticleSystemRenderMode.Billboard;
            }
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(ground ? 0f : 0.85f, 1f) });
            col.color = g;
            return ps;
        }

        /// <summary>#687: the spray lands on the pond now (tests, the shots).</summary>
        public bool OverWater { get; private set; }

        /// <summary>#687: where drops hit the pond, small flat rings on the water: each starts small, spreads and fades in about half a second.</summary>
        ParticleSystem MakeRipples()
        {
            var go = new GameObject("MistRipples") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 0.7f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.026f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.95f, 1f, 0.7f), new Color(1f, 1f, 1f, 0.85f));
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 12f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.3f; sh.radiusThickness = 1f; sh.rotation = new Vector3(-90f, 0f, 0f);
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 1f, 1f, 5f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0.9f, 0f), new GradientAlphaKey(0.45f, 0.4f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (rippleMat == null) { rippleMat = EcoSurface.MakeMaterial("EcoDrop", 4, 5, 10); if (rippleMat != null) { rippleMat.name = "EcoRipple"; rippleMat.SetFloat("_DropAlbedo", RippleAlbedo); } }
            r.sharedMaterial = rippleMat;
            r.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        /// <summary>A faint haze where the mist hangs over the ground: a few big, soft, nearly clear puffs that swell and fade.</summary>
        ParticleSystem MakeHaze()
        {
            var go = new GameObject("MistHaze") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.duration = 1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.26f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.86f, 0.93f, 1f, 0.10f), new Color(0.95f, 0.98f, 1f, 0.16f));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.maxParticles = 60;
            var em = ps.emission; em.rateOverTime = 24f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.4f; sh.radiusThickness = 1f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.3f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            var r = go.GetComponent<ParticleSystemRenderer>();
            dropMat ??= EcoSurface.MakeMaterial("EcoDrop", 4, 5, 10);
            r.sharedMaterial = dropMat;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.sortingFudge = 10f; // behind the droplets
            return ps;
        }

        // ---------------- input ----------------
        static int ReadPointer(out Vector2 a)
        {
            a = default;
            int n = 0;
            var ts = Touchscreen.current;
            if (ts != null)
            {
                foreach (var t in ts.touches)
                {
                    if (!t.isInProgress) continue;
                    if (n == 0) a = t.position.ReadValue();
                    n++;
                }
                if (n > 0) return n;
            }
            var m = Mouse.current;
            if (m == null) return 0;
            a = m.position.ReadValue();
            return m.leftButton.isPressed ? 1 : (m.rightButton.isPressed || m.middleButton.isPressed) ? 2 : 0;
        }

        /// <summary>The ground under a screen point, box-local: marches the ray down to the land.</summary>
        /// <summary>The land point (box-local) under a screen point, for the other kit tools (the tweezers, #311).</summary>
        public bool GroundPoint(Vector2 screen, out Vector3 at) => Ground(screen, out at);

        /// <summary>#1083: off only for the before measurement (tests).</summary>
        public static bool OverTheBack = true;
        /// <summary>#1083: how far past the fall's own share (of the screen height) a finger above the far land still rains on its edge. [est]</summary>
        const float OverSlack = 0.05f;

        /// <summary>#1083: where a ray that meets no ground passes lowest over the land (box-local), and how high over it.</summary>
        bool OverLand(Vector2 screen, out Vector3 at, out float over)
        {
            at = default; over = float.MaxValue;
            var c = Camera.main;
            if (c == null) return false;
            var ray = c.ScreenPointToRay(screen);
            var o = box.transform.InverseTransformPoint(ray.origin);
            var d = box.transform.InverseTransformDirection(ray.direction).normalized;
            if (d.y >= 0f) return false;
            for (float t = 0f; t < 30f; t += 0.02f)
            {
                var p = o + d * t;
                if (p.y < 0f) break;
                const float Rim = 0.15f; // a finger a little past the land's side edge or corner is still the edge's
                if (Mathf.Abs(p.x) > Land.HX + Rim || !Land.InZ(p.z, -Rim)) continue;
                float k = p.y - box.land.Height(Mathf.Clamp(p.x, -Land.HX, Land.HX), Land.ClampZ(p.z));
                if (k < over) { over = k; at = p; }
            }
            return over < float.MaxValue;
        }

        bool Ground(Vector2 screen, out Vector3 at)
        {
            at = default;
            var c = Camera.main;
            if (c == null) return false;
            var ray = c.ScreenPointToRay(screen);
            var o = box.transform.InverseTransformPoint(ray.origin);
            var d = box.transform.InverseTransformDirection(ray.direction).normalized;
            float prev = 0f;
            for (float t = 0f; t < 30f; t += 0.02f)
            {
                var p = o + d * t;
                if (Mathf.Abs(p.x) > Land.HX + 1f && t > 5f && p.y < 0f) break;
                if (Mathf.Abs(p.x) <= Land.HX && Land.InZ(p.z) && p.y <= box.land.Height(p.x, p.z))
                {
                    // one bisection pass between the last two samples
                    float lo = prev, hi = t;
                    for (int k = 0; k < 8; k++) { float m = (lo + hi) * 0.5f; var q = o + d * m; if (q.y <= box.land.Height(q.x, q.z)) hi = m; else lo = m; }
                    at = o + d * hi;
                    at.x = Mathf.Clamp(at.x, -Land.HX + 0.05f, Land.HX - 0.05f); at.z = Land.ClampZ(at.z, 0.05f);
                    return true;
                }
                prev = t;
            }
            return false;
        }
    }
}
