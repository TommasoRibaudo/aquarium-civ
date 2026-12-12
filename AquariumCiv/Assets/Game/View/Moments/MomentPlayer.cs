using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Sim;
using AquariumCiv.View.Moments;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AquariumCiv.View
{
    /// <summary>
    /// Plays the era moment in the Slice scene (era-moment.md §2–§5, #88): the Unity side of <see cref="MomentDirector"/>.
    /// <list type="bullet">
    /// <item>While an era waits: <b>Watch</b> on the prompt lane (hidden in camera mode, clean mode, with a sheet
    /// open), and the piles in the box (<see cref="WaitingProps"/>). Very grimy glass first offers a wipe; never blocks.</item>
    /// <item>Watch: sheets and clean mode close, the HUD hides, the sim clock holds (<see cref="GameClock.Held"/>), the
    /// camera follows the rail (BoxCamera is switched off and posed from here; two fingers still turn on top of the rail
    /// and eases back on release). A press that stays put hurries the moment (2×); the "Hold to hurry" hint shows for 3 s.</item>
    /// <item>The cheer beat calls <c>SimCore.AdvanceEra</c>, then SimLayoutSource's rebuild wave refreshes the box.</item>
    /// <item>Leaving (app paused) before the cheer drops the moment: it replays next time.</item>
    /// </list>
    /// Keeper's Glass (#170, board 3.6): the prompt, the two asks and the moment's hint, bubble and caption are components; the code sets
    /// only what the safe area moves. At the close of the first era the ask keeps the HUD down, with the caption leading, until it's
    /// answered; then Shape glows once and the new tool's hint shows. Bubbles go through <see cref="GameUiPanel.Bubbles"/>.
    /// Beat staging here is placeholder (puffs on the lots, the view clock for the light); #89/#90/#91
    /// do the real staging through <see cref="BeatStarted"/>. Debug: static <c>Debug*</c> methods (also `script eval`).
    /// </summary>
    public partial class MomentPlayer : MonoBehaviour, IMomentAnchors
    {
        public static MomentPlayer Instance { get; private set; }
        public static bool AutoCreate = true;

        /// <summary>A press that moves less than this fraction of the screen height hurries; more, and it is a drag (one finger: nothing, two fingers: a turn).</summary>
        public const float HurrySlopFraction = 0.02f;
        /// <summary>How long a speech bubble stays, in moment seconds (at most to the end of its beat).</summary>
        public const float BubbleSeconds = 4.5f;

        public MomentDirector Director { get; private set; }
        public readonly GuidedOffset Offset = new();
        public bool Playing => Director != null && Director.State == MomentDirector.Phase.Playing;
        /// <summary>The era waiting state (refreshed twice a second).</summary>
        public WaitingInfo Waiting { get; private set; } = new();
        /// <summary>The glance peek's line while an era waits ("" otherwise), for the glance when it lands.</summary>
        public string Glance => Waiting.waiting ? Waiting.glance : "";

        /// <summary>A beat starts (the staging hooks for #89/#90/#91).</summary>
        public event Action<MomentBeat, int> BeatStarted;
        public event Action<bool> MomentEnded; // true = it played to the end (or past the cheer), false = left before the cheer

        BoxCamera cam;
        bool hudWasVisible = true;
        RebuildWave wave;
        /// <summary>#972: the one home the wave turns (<see cref="AquariumCiv.Sim.Settle.Settlement.EraMomentHome"/>), 0 = none.</summary>
        int waveHome;
        public int WaveHome => waveHome;
        /// <summary>The rebuild wave of the moment playing (null before the wave beat): the AudioDirector adds its knocks.</summary>
        public RebuildWave Wave => wave;
        float lastTime;
        // input
        bool pressDown, pressMoved;
        Vector2 pressStart, lastPos, lastMid, lastVec;
        bool turning;
        // UI
        UIDocument doc;
        VisualElement root, safe;
        GlassAsk wipeOffer, notifyAsk;
        GlassBigPrompt watchButton;
        GlassHint toolHint;
        MomentOverlay overlay;
        float bubbleUntil;
        float toolHintAt, toolHintUntil = -1f;
        float nextRead;
        CameraPose fromPose; // where the player had the camera before the moment (it eases back there after)
        bool hadCamera;
        string toolLine = ""; // the tool beat's hint: once the moment is over and the HUD is back, Shape glows and this shows (mid-moment a press hurries)
        bool wipingForMoment; // clean mode was opened from the wipe offer
        // puffs
        readonly List<(Transform t, float age, float size, float life, float rise)> puffs = new();
        readonly List<(MeshRenderer r, float age)> glows = new();
        MaterialPropertyBlock glowBlock;
        Mesh puffMesh, giftPuffMesh, glowMesh;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            Create();
        }

        public static MomentPlayer Create() => new GameObject("MomentPlayer").AddComponent<MomentPlayer>();

        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        void Awake()
        {
            if (Instance != null) { Destroy(gameObject); return; }
            Instance = this;
            Director = new MomentDirector(Cheer);
            Director.BeatStarted += OnBeat;
            doc = gameObject.AddComponent<UIDocument>();
            doc.panelSettings = GameUiPanel.Settings;
            doc.sortingOrder = 12; // over the HUD, under the feedback sheet
        }

        void OnEnable()
        {
            if (Instance != this) return;
            Build(doc.rootVisualElement);
            UiInput.Add(IsOverUi);
        }

        void OnDisable()
        {
            if (Instance != this) return;
            UiInput.Remove(IsOverUi);
            overlay?.Release();
            GameUiPanel.Toasts.Hold("tool-hint", false);
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            if (Playing) { Director.Leave(); leftByPlayer = true; EndMoment(false); }
            if (puffMesh != null) Destroy(puffMesh);
            if (giftPuffMesh != null) Destroy(giftPuffMesh);
            if (glowMesh != null) Destroy(glowMesh);
            Instance = null;
        }

        void OnApplicationPause(bool pause)
        {
            if (pause && Playing) Leave();
        }

        bool IsOverUi(Vector2 p) => GameUiPanel.Over(root, p);

        // ---------------- watch / leave ----------------
        /// <summary>The Watch button. Very grimy glass first offers a wipe (<paramref name="skipWipeOffer"/> skips it).
        /// <paramref name="replay"/> replays the last era's moment without moving the era (debug, the time-lapse later).</summary>
        public bool Watch(bool skipWipeOffer = false, bool replay = false)
        {
            var sim = Sim;
            if (sim == null || Playing) return false;
            if (!replay && (!sim.State.eraReady || sim.IsFinalEra)) return false;
            if (replay && sim.State.era == Era.Camp) return false;
            if (!replay && !skipWipeOffer && EraWaiting.OfferWipeFirst(sim.State.grime))
            {
                if (!wipeOffer.Ready) UiSound.Play(UiRole.Ask);
                wipeOffer.Ready = true;
                return false;
            }
            wipeOffer.Ready = false;
            var def = MomentLibrary.For(replay ? sim.State.era : sim.NextEra);
            momentEra = (int)def.toEra; momentStart = Time.unscaledTime; momentReplay = replay; leftByPlayer = false;
            var ctx = MomentContext.From(sim, replay);

            var hud = GameHud.Instance;
            if (hud != null)
            {
                hud.CloseSheet();
                hud.SetCleanMode(false);
                hud.SetCameraMode(false);
                hudWasVisible = hud.IsVisible;
                hud.SlideAway();
            }
            cam = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : FindAnyObjectByType<BoxCamera>();
            var from = CameraPose.Default;
            if (cam != null)
            {
                cam.CancelFlight();
                from = new CameraPose(V(cam.target), cam.yaw, cam.pitch, cam.zoom);
                cam.enabled = false;
            }
            fromPose = from; hadCamera = cam != null;
            toolLine = "";
            overlay.HideBubble(); // a relic line still up gives way to the moment
            if (GameClock.Instance != null) GameClock.Instance.Held = true;
            momentOpen = true;
            Offset.Reset();
            pressDown = false;
            wave = null; waveHome = 0;
            KnocksPlayed = 0;
            StillTaken = null; stillTried = false; MaskDanced = false;
            lastTime = 0f;
            var src = SimLayoutSource.Find();
            if (src != null) src.BeginMomentLook(def.toEra - 1, def.toEra); // the box shows the old look until the wave reaches each lot
            Director.Start(def, ctx, from);
            Debug.Log($"[Moment] {(replay ? "replay" : "watch")} {def.id} · {Director.Beats.Count} beats · {Director.Length:0.#} s");
            return true;
        }

        /// <summary>The player leaves mid-moment: before the cheer nothing moved and it replays next time.</summary>
        public MomentDirector.LeaveResult Leave()
        {
            var r = Director.Leave();
            if (r != MomentDirector.LeaveResult.NotPlaying) leftByPlayer = true;
            if (r != MomentDirector.LeaveResult.NotPlaying) EndMoment(r == MomentDirector.LeaveResult.AlreadyCrossed);
            return r;
        }

        bool Cheer()
        {
            var sim = Sim;
            bool ok = sim != null && sim.AdvanceEra();
            // #972: the home the wave turned keeps its new look: its catch-up happens now, and the next one waits the usual months.
            if (ok && waveHome != 0 && SimLayoutSource.Find() is { } src && src.MomentHomeLot == waveHome) sim.Settlement?.EraMomentCatchUp(waveHome);
            if (ok && GameClock.Instance != null) GameClock.Instance.Save();
            Debug.Log($"[Moment] cheer: era {(ok ? "moved to " + sim.State.era : "did not move")}");
            return ok;
        }

        int momentEra; float momentStart; bool momentReplay, leftByPlayer;
        // The director stays Finished after a moment: without this, anyone holding the clock later (the time-lapse) "ended"
        // it again and let the clock go (tester batch 3).
        bool momentOpen;

        void EndMoment(bool crossed)
        {
            momentOpen = false;
            if (!momentReplay) GameClock.Tel.EraMomentEnded(momentEra, leftByPlayer, Time.unscaledTime - momentStart); // #100: watched live or skipped
            ReleaseCamera();
            if (cam != null && hadCamera) cam.EaseTo(new Vector3(fromPose.target.x, fromPose.target.y, fromPose.target.z), fromPose.yaw, fromPose.pitch, fromPose.zoom, 1.4f, firm: true);
            hadCamera = false;
            if (GameClock.Instance != null) GameClock.Instance.Held = false;
            // The close: with the ask up the HUD stays down and the caption leads (spec §4), until it's answered.
            bool asking = notifyAsk != null && notifyAsk.Ready;
            var hud = GameHud.Instance;
            if (hud != null && !asking) hud.SetVisible(hudWasVisible);
            if (overlay != null)
            {
                overlay.SetHint(false);
                overlay.HideBubble();
                if (!asking) overlay.HideCaption();
            }
            wave = null;
            var src = SimLayoutSource.Find();
            if (src != null) src.EndMomentLook();
            Debug.Log($"[Moment] ended ({(crossed ? "crossed" : "left before the cheer: it will replay")})");
            MomentEnded?.Invoke(crossed);
            if (!crossed || momentReplay) toolLine = "";
            else if (toolLine == "") toolLine = UnlockedLine(); // left after the cheer, before the tool's beat
        }

        /// <summary>The tool this moment unlocks, if the tray really has it now: the town's outcrop isn't one of the slice's tools.</summary>
        string UnlockedLine()
        {
            var b = Director.Beats.FirstOrDefault(x => x.Has(BeatAction.ToolUnlock));
            return b != null && Unlocked(b) ? Director.Context.Fill(b.line) : "";
        }

        bool Unlocked(MomentBeat b) => Sim != null && Sim.ShapingUnlocked(b.param);

        const float ToolHintSeconds = 6f;
        /// <summary>The hint waits for the glow: 3 steps of 600 ms.</summary>
        const float GlowSeconds = GlassMotion.GlowSteps * GlassMotion.GlowStepMs / 1000f;

        /// <summary>Back in the box: Shape glows once and keeps its New tag, then the tool's hint. Waits for the HUD, which an ask keeps down.</summary>
        void UpdateNewTool()
        {
            var hud = GameHud.Instance;
            if (hud == null) return;
            if (toolLine != "" && !Playing && !notifyAsk.Ready && hud.IsVisible && !hud.CameraMode)
            {
                hud.SetShapeNew(true);
                toolHint.Word = toolLine;
                toolHintAt = Time.unscaledTime + GlowSeconds;
                toolHintUntil = toolHintAt + ToolHintSeconds;
                toolLine = "";
            }
            float now = Time.unscaledTime;
            bool show = now >= toolHintAt && now < toolHintUntil && hud.ShapeNew && !Playing && hud.IsVisible && !hud.CameraMode && !hud.SheetOpen && !hud.CleanMode && !PromptsBlocked();
            GameUiPanel.Toasts.Hold("tool-hint", show); // the hint has the toast lane: the pin's would run under it
            var d = show ? DisplayStyle.Flex : DisplayStyle.None;
            if (toolHint.style.display != d) toolHint.style.display = d;
        }

        /// <summary>How much of the toast lane the Watch pill takes, its gap included (panel units).</summary>
        const float WatchPillTall = 176f;

        /// <summary>The Watch pill's box on the panel while it's up, else empty (tests).</summary>
        public Rect WatchPillRect => watchButton != null && watchButton.Ready ? watchButton.worldBound : default;

        void ReleaseCamera()
        {
            if (cam != null && !cam.enabled) cam.enabled = true; // BoxCamera re-syncs its targets from the pose on enable
        }

        // ---------------- each frame ----------------
        void Update()
        {
            if (root == null) return;
            if (Time.unscaledTime >= nextRead)
            {
                nextRead = Time.unscaledTime + 0.5f;
                Waiting = EraWaiting.Read(Sim?.State, Sim?.PlaceName);
                var box = FindAnyObjectByType<BoxView>();
                if (box != null)
                {
                    if (!box.TryGetComponent(out WaitingProps props)) props = box.gameObject.AddComponent<WaitingProps>();
                    // the piles stay up through the moment until the cheer moves the era
                    props.Sync(Waiting, Sim);
                    if (!box.TryGetComponent(out FestivalDressing fest)) fest = box.gameObject.AddComponent<FestivalDressing>();
                    fest.Sync(Sim); // the festival year: bunting and tables (#91)
                }
            }
            if (Playing) Play(Mathf.Min(Time.unscaledDeltaTime, 0.1f));
            else if (momentOpen && Director.State == MomentDirector.Phase.Finished && (cam != null && !cam.enabled || (GameClock.Instance != null && GameClock.Instance.Held)))
                EndMoment(true);
            UpdatePuffs(Time.unscaledDeltaTime);
            UpdateGlows(Time.unscaledDeltaTime);
            ApplySafe();
            UpdateWatchButton();
            UpdateNewTool();
            overlay.Tick();
        }

        void ApplySafe()
        {
            var i = GameUiPanel.SafeInsets(Screen.safeArea, Screen.width, Screen.height);
            safe.style.left = i.x; safe.style.top = i.y; safe.style.right = i.z; safe.style.bottom = i.w;
            overlay.ApplySafe(i);
            float toastLane = GameUiPanel.Lane(GameUiPanel.ToastBottom, i.w);
            // Question 23: the free toast lane. A short phone's tank reaches that far down, so there the ask takes the pin's lane.
            float ask = GlassSheet.IsShort(Screen.width, Screen.height) ? GameUiPanel.Lane(GameUiPanel.PinBottom, i.w) : toastLane;
            wipeOffer.style.bottom = ask;
            notifyAsk.style.bottom = ask;
            toolHint.style.bottom = toastLane;
            watchButton.style.bottom = GameUiPanel.PromptLane(i.w);
        }

        /// <summary>#92: the moment's speech bubble for a line said outside an era moment (a relic moment, the people at the
        /// glass), for <paramref name="seconds"/> real seconds. Ignored while an era moment plays (its own lines win) and in
        /// camera mode (no UI).</summary>
        public bool Say(string text, float seconds = BubbleSeconds, string who = null)
        {
            if (overlay == null || Playing || string.IsNullOrEmpty(text)) return false;
            var hud = GameHud.Instance;
            if (hud != null && hud.CameraMode) return false;
            overlay.SayLine(who, text, Mathf.Max(0.5f, seconds), hud != null && hud.IsVisible);
            LastSaid = text;
            return true;
        }

        /// <summary>Takes a <see cref="Say"/> line down now (the shelf opens, a museum visit starts or ends).</summary>
        public void HideSaid()
        {
            if (overlay == null || Playing) return;
            overlay.HideBubble();
        }

        /// <summary>The last line <see cref="Say"/> showed (tests).</summary>
        public string LastSaid { get; private set; } = "";

        void Play(float dt)
        {
            // Input (#587): a press that stays put hurries; one finger that moves does nothing (the rail cannot pan, and it never hurries);
            // two fingers turn on top of the rail (twist = yaw, slide up or down = pitch), and so does a right or middle mouse drag.
            ReadFingers(out int n, out Vector2 fa, out Vector2 fb, out bool mouseTurn);
            bool down = n > 0; Vector2 pos = fa;
            float slop = Screen.height * HurrySlopFraction;
            if (down && !pressDown && !GameUiPanel.Over(root, pos)) { pressDown = true; pressMoved = false; pressStart = lastPos = pos; turning = false; }
            if (!down) { pressDown = false; turning = false; }
            float dragYaw = 0f, dragPitch = 0f;
            bool turnNow = pressDown && (n >= 2 || mouseTurn);
            if (pressDown)
            {
                if ((pos - pressStart).sqrMagnitude > slop * slop) pressMoved = true;
                if (turnNow)
                {
                    pressMoved = true; // a turn never hurries
                    Vector2 mid = n >= 2 ? (fa + fb) * 0.5f : fa, vec = n >= 2 ? fb - fa : Vector2.zero;
                    if (turning)
                    {
                        var dm = mid - lastMid;
                        if (n >= 2) { var t = BoxCameraMath.TwoFingerTurn(lastVec, vec, dm, Screen.height); dragYaw = t.x; dragPitch = t.y; }
                        else { dragYaw = BoxCameraMath.YawDegrees(dm.x, Screen.height); dragPitch = -BoxCameraMath.PitchDegrees(dm.y, Screen.height); }
                    }
                    turning = true; lastMid = mid; lastVec = vec;
                }
                else turning = false;
                lastPos = pos;
            }
            bool hurry = (pressDown && !pressMoved) || DebugHoldHurry;
            Offset.Step(dt, turnNow, dragYaw, dragPitch);

            Director.Tick(dt, hurry);
            if (wave != null)
            {
                foreach (var s in wave.Due(lastTime, Director.Time)) Puff(s);
            }
            lastTime = Director.Time;
            UnrollCobbles();
            TakeStillWhenFramed();

            if (cam != null)
            {
                if (Director.CameraGuided)
                {
                    var p = Director.CameraNow(this, Offset);
                    cam.target = new Vector3(p.target.x, p.target.y, p.target.z);
                    cam.yaw = p.yaw; cam.pitch = p.pitch; cam.zoom = p.zoom;
                    cam.Apply();
                }
                else ReleaseCamera();
            }
            overlay.SetHint(Director.ShowHurryHint);
            if (overlay.LineUp && Director.Time >= bubbleUntil) overlay.HideBubble();
            if (!Playing) EndMoment(true);
        }

        /// <summary>The first two live fingers, or the mouse (a right or middle button = <paramref name="mouseTurn"/>).</summary>
        static void ReadFingers(out int n, out Vector2 a, out Vector2 b, out bool mouseTurn)
        {
            n = 0; a = b = default; mouseTurn = false;
            var ts = Touchscreen.current;
            if (ts != null)
            {
                foreach (var t in ts.touches)
                {
                    if (!t.isInProgress) continue;
                    if (n == 0) a = t.position.ReadValue(); else if (n == 1) b = t.position.ReadValue();
                    n++;
                }
                if (n > 0) return;
            }
            var m = Mouse.current;
            if (m == null) return;
            a = m.position.ReadValue();
            if (m.rightButton.isPressed || m.middleButton.isPressed) { n = 1; mouseTurn = true; }
            else if (m.leftButton.isPressed) n = 1;
        }

        // ---------------- beats (placeholder staging) ----------------
        void OnBeat(MomentBeat b, int index)
        {
            var ctx = Director.Context;
            Debug.Log($"[Moment] beat {b.id} at {Director.Time:0.0} s");
            switch (b.light)
            {
                case MomentLight.Dawn: PeopleView.SetHourGently(6.5f); break;
                case MomentLight.Morning: PeopleView.SetHourGently(8.5f); break;
                case MomentLight.Midday: PeopleView.SetHourGently(12.2f); break;
                case MomentLight.Evening: PeopleView.SetHourGently(18f); break;
                case MomentLight.Dusk: PeopleView.SetHourGently(19.5f); break;
            }
            if (b.Has(BeatAction.AskNotification)) OpenNotifyAsk();
            else if (b.Has(BeatAction.ToolUnlock)) { if (Unlocked(b) && !momentReplay) toolLine = ctx.Fill(b.line); } // shown after the moment: a press now only hurries
            else if (!string.IsNullOrEmpty(b.line))
            {
                overlay.SayMoment(b.Has(BeatAction.LeaderSpeaks) && ctx.leaderPresent ? ctx.leaderName : null, ctx.Fill(b.line));
                bubbleUntil = Mathf.Min(Director.Time + BubbleSeconds, Director.BeatEnd(index)); // moment time: hurrying shortens it, never spills into the next beat
            }
            if (!string.IsNullOrEmpty(b.caption)) overlay.SetCaption(ctx.Fill(b.caption));
            if (b.Has(BeatAction.FestivalStart)) overlay.HideCaption();
            if (b.Has(BeatAction.RebuildWave)) StartWave(b, index);
            Stage(b, index);
            BeatStarted?.Invoke(b, index);
        }

        void StartWave(MomentBeat b, int index)
        {
            var st = Sim?.Settlement;
            if (st == null) return;
            // #972: homes keep their look at an era change and catch up afterwards (#893), so the wave puffs only what really changes:
            // every lot that isn't a home, and the one home that catches up first, which turns in place during the wave. A replay turns
            // no home (its homes already show their own looks).
            waveHome = momentReplay ? 0 : st.EraMomentHome()?.id ?? 0;
            var lots = st.RebuildOrder().Where(l => !l.retired && l.kind != AquariumCiv.Sim.Settle.LotKind.Camp
                                                     && (!AquariumCiv.Sim.Settle.Encyclopedia.IsHome(l.kind) || l.id == waveHome))
                .Select(l => (l.id, new MVec3(l.x, 0f, l.z)));
            var centre = new MVec3(st.Map.greenX, 0f, st.Map.greenZ);
            wave = new RebuildWave(lots, centre, Director.BeatStart(index), Director.BeatEnd(index) - Director.BeatStart(index));
            lastTime = Mathf.Min(lastTime, Director.BeatStart(index) - 1e-3f);
        }

        // A placeholder puff where a lot rebuilds: a pale ball that swells and fades (#89/#90 do the real dust and swap).
        void Puff(RebuildWave.Step s)
        {
            var lot = Sim?.Settlement?.Lots.FirstOrDefault(l => l.id == s.lotId);
            if (lot == null) return;
            var src = SimLayoutSource.Find();
            if (src != null) src.MomentLot(s.lotId); // the lot rebuilds in place, in the new era's look
            if (src != null && s.lotId == waveHome) src.MomentHome(s.lotId); // #972: the first home's tent becomes a hut
            PuffAt(lot.x, lot.z, 1f);
            WaveKnock(s);
        }

        /// <summary>Tester run 6: how long a gift's puffs last and how fast they rise: long enough to catch from the whole-box view.</summary>
        public const float GiftPuffSeconds = 1.2f, GiftPuffRise = 0.35f, PlainPuffSeconds = 0.7f;
        /// <summary>The soft glow at a gift nobody is awake to see (tester run 6), and how long it stays.</summary>
        public const float GiftGlowSeconds = 4f, GiftGlowRadius = 0.8f;
        /// <summary>Puffs and glows still on screen (tests).</summary>
        public int GiftPuffsLive => puffs.Count;
        public int GiftGlowsLive => glows.Count;

        /// <summary>#191: the gift's arrival, where it lands: one puff and a ring of small ones (<paramref name="ring"/> 0 = just the puff), warm and slow so they read over trees.</summary>
        public void GiftPuffs(float x, float z, float size, int ring)
        {
            PuffAt(x, z, size, true);
            for (int i = 0; i < ring; i++)
            {
                float a = i * Mathf.PI * 2f / ring;
                PuffAt(x + Mathf.Cos(a) * 0.42f, z + Mathf.Sin(a) * 0.42f, size * 0.55f, true);
            }
        }

        void PuffAt(float x, float z, float size, bool gift = false)
        {
            var box = FindAnyObjectByType<BoxView>();
            if (box == null) return;
            if (puffMesh == null)
            {
                var mb = new MeshBuilder(5) { jitter = 0.02f };
                mb.Ico(Vector3.zero, 0.1f, Vector3.one, Palette.Plaster, 0.2f);
                puffMesh = mb.ToMesh("MomentPuff");
            }
            if (gift && giftPuffMesh == null)
            {
                var mb = new MeshBuilder(6) { jitter = 0.02f, emission = 0.75f };
                mb.Ico(Vector3.zero, 0.1f, Vector3.one, Palette.Glow, 0.2f, Palette.FireCore);
                giftPuffMesh = mb.ToMesh("GiftPuff");
            }
            var go = new GameObject("MomentPuff") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(box.transform, false);
            go.transform.localPosition = new Vector3(x, box.GroundHeight(x, z) + 0.08f, z);
            go.AddComponent<MeshFilter>().sharedMesh = gift ? giftPuffMesh : puffMesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = box.SolidMaterial;
            go.transform.localScale = Vector3.zero;
            puffs.Add((go.transform, 0f, size, gift ? GiftPuffSeconds : PlainPuffSeconds, gift ? GiftPuffRise : 0f));
        }

        void UpdatePuffs(float dt)
        {
            for (int i = puffs.Count - 1; i >= 0; i--)
            {
                var (t, age, size, life, rise) = puffs[i];
                age += dt;
                if (t == null || age >= life) { if (t != null) Destroy(t.gameObject); puffs.RemoveAt(i); continue; }
                float u = age / life;
                t.localScale = Vector3.one * (Mathf.Sin(u * Mathf.PI) * 2.2f * size);
                if (rise > 0f) t.localPosition += Vector3.up * (rise * dt / life);
                puffs[i] = (t, age, size, life, rise);
            }
        }

        /// <summary>Tester run 6: a gift at night with everyone asleep: a soft warm disc on the ground, so a player at home zoom sees where it landed.</summary>
        public void GiftGlow(float x, float z)
        {
            var box = FindAnyObjectByType<BoxView>();
            var mat = Resources.Load<Material>("ShapingFx");
            if (box == null || mat == null) return;
            if (glowMesh == null) glowMesh = GlowDisc();
            var go = new GameObject("GiftGlow") { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(box.transform, false);
            go.transform.localPosition = new Vector3(x, box.GroundHeight(x, z) + 0.12f, z);
            go.AddComponent<MeshFilter>().sharedMesh = glowMesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            glowBlock ??= new MaterialPropertyBlock();
            glowBlock.SetColor("_Color", new Color(1f, 1f, 1f, 0f));
            r.SetPropertyBlock(glowBlock);
            glows.Add((r, 0f));
        }

        /// <summary>A flat disc, warm and opaque at the middle, clear at the rim. Unit colour: the alpha comes from the block.</summary>
        static Mesh GlowDisc()
        {
            const int n = 24;
            var v = new Vector3[n * 2 + 1];
            var c = new Color[n * 2 + 1];
            var tris = new int[n * 9];
            var warm = Palette.FireCore;
            v[0] = Vector3.zero;
            c[0] = warm;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                int next = (i + 1) % n;
                v[1 + i] = dir * GiftGlowRadius * 0.55f; // full nearly to the middle ring, so it's a pool of light and not a dot
                c[1 + i] = new Color(warm.r, warm.g, warm.b, 0.8f);
                v[1 + n + i] = dir * GiftGlowRadius;
                c[1 + n + i] = new Color(warm.r, warm.g, warm.b, 0f);
                tris[i * 9] = 0; tris[i * 9 + 1] = 1 + i; tris[i * 9 + 2] = 1 + next;
                tris[i * 9 + 3] = 1 + i; tris[i * 9 + 4] = 1 + n + i; tris[i * 9 + 5] = 1 + n + next;
                tris[i * 9 + 6] = 1 + i; tris[i * 9 + 7] = 1 + n + next; tris[i * 9 + 8] = 1 + next;
            }
            var m = new Mesh { name = "GiftGlow", hideFlags = HideFlags.DontSave, vertices = v, colors = c, triangles = tris };
            m.RecalculateBounds();
            return m;
        }

        void UpdateGlows(float dt)
        {
            for (int i = glows.Count - 1; i >= 0; i--)
            {
                var (r, age) = glows[i];
                age += dt;
                if (r == null || age >= GiftGlowSeconds) { if (r != null) Destroy(r.gameObject); glows.RemoveAt(i); continue; }
                float u = age / GiftGlowSeconds;
                glowBlock.SetColor("_Color", new Color(1f, 1f, 1f, 0.85f * Mathf.Min(1f, Mathf.Min(u / 0.2f, (1f - u) / 0.4f))));
                r.SetPropertyBlock(glowBlock);
                glows[i] = (r, age);
            }
        }

        // ---------------- anchors ----------------
        public bool TryGet(MomentAnchor anchor, out MVec3 point)
        {
            point = default;
            var sim = Sim;
            var pv = PeopleView.Find();
            var box = FindAnyObjectByType<BoxView>();
            switch (anchor)
            {
                case MomentAnchor.Box:
                    point = new MVec3(0f, 1f, AquariumCiv.Sim.Settle.Terrain.CZ);
                    return true;
                case MomentAnchor.Hearth:
                case MomentAnchor.Square:
                case MomentAnchor.Steps:
                {
                    var st = sim?.Settlement;
                    if (st == null || box == null) return false;
                    var w = box.transform.TransformPoint(new Vector3(st.Map.greenX, box.GroundHeight(st.Map.greenX, st.Map.greenZ), st.Map.greenZ));
                    point = V(w);
                    return true;
                }
                case MomentAnchor.Leader:
                case MomentAnchor.Elder:
                {
                    if (sim == null || pv == null) return false;
                    var who = anchor == MomentAnchor.Leader ? sim.HolderOf(SimCore.LeaderOf(sim.State.era))
                        : sim.State.notables.Where(n => n.alive).OrderByDescending(n => n.age).FirstOrDefault();
                    if (who == null || !pv.TryGetDollPosition(AquariumCiv.Life.PersonRef.Notable(who.id), out var p)) return false;
                    var w = pv.transform.TransformPoint(new Vector3(p.x, 0f, p.y));
                    point = new MVec3(w.x, 1f, w.z);
                    return true;
                }
                case MomentAnchor.WaveFront:
                {
                    if (wave == null || box == null) return false;
                    int done = wave.DoneBy(Director.Time);
                    if (done == 0) return false;
                    var lot = sim?.Settlement?.Lots.FirstOrDefault(l => l.id == wave.Steps[done - 1].lotId);
                    if (lot == null) return false;
                    point = V(box.transform.TransformPoint(new Vector3(lot.x, 0f, lot.z)));
                    point.y = 1f;
                    return true;
                }
            }
            return false;
        }

        static MVec3 V(Vector3 v) => new(v.x, v.y, v.z);

        // ---------------- UI ----------------
        void Build(VisualElement parent)
        {
            parent.Clear();
            root = new VisualElement { name = "moment-root", pickingMode = PickingMode.Ignore };
            root.AddToClassList("hud-fill");
            parent.Add(root);
            safe = new VisualElement { name = "moment-safe", pickingMode = PickingMode.Ignore };
            safe.AddToClassList("hud-fill");
            root.Add(safe);

            watchButton = new GlassBigPrompt("Watch", () => Watch()) { name = "moment-watch" };
            watchButton.Ready = false;
            safe.Add(watchButton);

            wipeOffer = new GlassAsk(EraWaiting.WipeOffer,
                new GlassButton("Wipe", WipeFirst) { name = "moment-wipe-yes" },
                new GlassButton(EraWaiting.WatchAnyway, () => Watch(true), ButtonKind.Primary, UiRole.Confirm) { name = "moment-wipe-no" }) { name = "moment-wipe" };
            wipeOffer.Ready = false;
            safe.Add(wipeOffer);
            notifyAsk = new GlassAsk(MomentLibrary.NotifyQuestion,
                new GlassButton("Not now", () => AnswerNotify(false)) { name = "moment-notify-no" },
                new GlassButton("Yes", () => AnswerNotify(true), ButtonKind.Secondary, UiRole.Confirm) { name = "moment-notify-yes" }) { name = "moment-notify" };
            notifyAsk.Ready = false;
            safe.Add(notifyAsk);

            toolHint = new GlassHint("") { name = "moment-tool-hint" };
            toolHint.AddToClassList("moment-hint");
            toolHint.style.display = DisplayStyle.None;
            safe.Add(toolHint);

            overlay = new MomentOverlay(root, safe, "moment");
            ApplySafe();
        }

        void WipeFirst()
        {
            wipeOffer.Ready = false;
            wipingForMoment = true;
            if (GameHud.Instance != null) GameHud.Instance.SetCleanMode(true);
        }

        void OpenNotifyAsk()
        {
            notifyAsk.Ready = true;
            overlay.SetCaption(EraWaiting.CloseLine);
            UiSound.Play(UiRole.Ask);
        }

        /// <summary>The caption the evening talk shares with the moments: one plate, one line.</summary>
        public MomentOverlay Overlay => overlay;

        /// <summary>The notification ask is up, waiting for an answer.</summary>
        public bool NotifyAskUp => notifyAsk != null && notifyAsk.Ready;

        /// <summary>The evening talk reached the shelf with an era waiting, the first time (first-session §4): the ask, under its caption.
        /// The caption is already there; the close keeps the HUD down until it's answered.</summary>
        public bool AskAtClose()
        {
            if (notifyAsk == null || notifyAsk.Ready) return false;
            notifyAsk.Ready = true;
            UiSound.Play(UiRole.Ask);
            return true;
        }

        void AnswerNotify(bool yes)
        {
            notifyAsk.Ready = false;
            if (Sim != null) MomentContext.MarkNotifyAsked(Sim.State);
            // The phone's own question comes only after this yes (decisions.md: asked at the first era moment). Its answer is the setting.
            if (yes && GameClock.Instance != null) GameClock.Instance.AskNotifications();
            else EraNotifier.Enabled = false;
            if (GameClock.Instance != null) GameClock.Instance.Save();
            overlay.HideCaption();
            var talk = EveningTalkView.Instance;
            if (talk != null && talk.Open) return; // the close hands the HUD back itself
            if (!Playing && GameHud.Instance != null) GameHud.Instance.SetVisible(hudWasVisible); // the HUD waited for the answer
        }

        /// <summary>The player is inside something else (a person card, the time-lapse, Show me, the first run's sheets):
        /// prompts that float over the world wait (tester batch 3).</summary>
        public static bool PromptsBlocked()
        {
            var card = PersonCardView.Instance;
            if (card != null && (card.AnyOpen || card.BuildingOpen)) return true; // tester run 7: the pill sat under a building's card
            var stack = CardStackView.Instance;
            if (stack != null && stack.Showing) return true; // the peek holds the same lane, the stack covers it
            var recall = RecallPromptView.Instance;
            if (recall != null && recall.IsOpen) return true; // the prompt would stick out over the sheet on a short phone
            if (PulseQuestionView.Instance != null && PulseQuestionView.Instance.IsOpen) return true; // #636
            var tl = TimeLapseView.Find();
            if (tl != null && tl.Active) return true;
            var sm = ShowMeDirector.Instance;
            if (sm != null && sm.Busy) return true;
            var fr = FirstRunView.Instance;
            return fr != null && (fr.CardOpen || fr.NameSheetOpen);
        }

        void UpdateWatchButton()
        {
            var hud = GameHud.Instance;
            // wiping after the offer: once the glass is under the offer's threshold Watch shows in clean mode too (tester
            // batch 2: junk left in the box kept clean mode on and Watch hidden)
            if (hud == null || !hud.CleanMode) wipingForMoment = false;
            bool wipedEnough = wipingForMoment && Sim != null && !EraWaiting.OfferWipeFirst(Sim.State.grime);
            bool hudFree = hud == null || (hud.IsVisible && !hud.CameraMode && (!hud.CleanMode || wipedEnough) && !hud.SheetOpen);
            bool show = Waiting.waiting && !Playing && hudFree && !PromptsBlocked() && !wipeOffer.Ready;
            if (watchButton.Ready != show) watchButton.Ready = show;
            if (show && watchButton.text != Waiting.watchLabel) watchButton.text = Waiting.watchLabel;
            if (hud != null) hud.SetToastClear(show && GlassSheet.IsShort(Screen.width, Screen.height) ? GameUiPanel.ToastBottom + WatchPillTall : 0f); // the pill is in the toast's lane there
            if (hud != null && (hud.CameraMode || hud.SheetOpen) && wipeOffer.Ready) wipeOffer.Ready = false;
            bool pinLane = wipeOffer.Ready && GlassSheet.IsShort(Screen.width, Screen.height);
            if (pinLane != askInPinLane)
            {
                askInPinLane = pinLane;
                if (hud != null) hud.SetPeekUp(pinLane); // the pin and Stories chips step aside, as they do for the peek
            }
        }

        bool askInPinLane;

        // ---------------- debug (debug panel, `script eval`) ----------------
        public static string Status()
        {
            var m = Instance;
            if (m == null) return "no MomentPlayer";
            var d = m.Director;
            var w = m.Waiting;
            string wait = w.waiting ? string.Format(CultureInfo.InvariantCulture, "waiting for the {0} · {1} months · piles {2}", w.next, w.monthsWaited, w.pileLevel) : "no era waiting";
            return d.State == MomentDirector.Phase.Playing
                ? string.Format(CultureInfo.InvariantCulture, "moment {0} · {1:0.0}/{2:0.0} s · beat {3} · ×{4:0.#}{5}", d.Def.id, d.Time, d.Length, d.CurrentBeat?.id, d.Speed, d.Cheered ? " · cheered" : "")
                : wait;
        }

        /// <summary>Debug (#89): the camp lives <paramref name="years"/> without crossing the era (it waits), the glass is
        /// cleaned, so a grown camp's moment can be watched at once.</summary>
        public static string DebugGrow(float years)
        {
            var sim = GameClock.Instance?.Sim;
            if (sim == null) return "no sim";
            string r = GameClock.DebugSkipHours(years);
            sim.CleanAll();
            if (Instance != null) Instance.nextRead = 0f;
            var src = SimLayoutSource.Find();
            if (src != null) src.GetComponent<BoxView>()?.Refresh();
            return r + (sim.State.eraReady ? " · era waits" : "");
        }

        /// <summary>Debug (#90): a grown village waiting for the town. From the camp, crosses into the village (no moment),
        /// then lives <paramref name="years"/>, cleans the glass and makes the town ready if the numbers aren't there yet.</summary>
        public static string DebugGrowVillage(float years)
        {
            var sim = GameClock.Instance?.Sim;
            if (sim == null) return "no sim";
            if (sim.State.era == Era.Camp) { GameClock.DebugSkipHours(12f); sim.ForceNextEra(); }
            if (sim.State.era != Era.Village) return "not a village";
            string r = DebugGrow(years);
            if (!sim.State.eraReady) sim.ForceEraReady();
            if (Instance != null) Instance.nextRead = 0f;
            return r + " · the town waits";
        }

        /// <summary>Debug (#91): start the era festival now (a festival year: bunting, tables, festival evenings) and, if
        /// the box has the Festival Mask, the mask's dance.</summary>
        public static string DebugFestival()
        {
            var sim = GameClock.Instance?.Sim;
            if (sim == null) return "no sim";
            sim.State.festivalUntilMonth = sim.State.month + sim.Config.festivalYears * SimConfig.MonthsPerYear;
            if (Instance != null) { Instance.nextRead = 0f; Instance.StartFestivalScenes(sim, true); }
            return "festival until month " + sim.State.festivalUntilMonth;
        }

        public static string DebugEndFestival()
        {
            var sim = GameClock.Instance?.Sim;
            if (sim == null) return "no sim";
            sim.DebugEndFestival();
            if (Instance != null) Instance.nextRead = 0f;
            var pv = PeopleView.Find();
            if (pv != null && pv.Planner != null) pv.Planner.ClearLive();
            return "festival over";
        }

        public static string DebugEraReady()
        {
            var sim = GameClock.Instance?.Sim;
            if (sim == null) return "no sim";
            return sim.ForceEraReady() ? "era ready: " + sim.NextEra : "already ready, or the last era";
        }

        /// <summary>Debug: pretend the era has waited <paramref name="months"/> (sets the pile level).</summary>
        public static string DebugWaited(long months)
        {
            var sim = GameClock.Instance?.Sim;
            if (sim == null || !sim.State.eraReady) return "no era waiting";
            sim.State.eraReadyMonth = sim.State.month - months;
            if (Instance != null) { Instance.nextRead = 0f; }
            return $"waited {months} months · piles {EraWaiting.PileLevel(months)}";
        }

        /// <summary>Debug: the wipe-first ask, whatever the glass looks like.</summary>
        public static string DebugWipeAsk()
        {
            if (Instance == null) return "no MomentPlayer";
            Instance.wipeOffer.Ready = true;
            return "wipe ask up";
        }

        /// <summary>Debug: the notification ask at the close: the HUD down, the caption leading, until it's answered.</summary>
        public static string DebugNotifyAsk()
        {
            var m = Instance;
            if (m == null) return "no MomentPlayer";
            var hud = GameHud.Instance;
            if (hud != null) { m.hudWasVisible = hud.IsVisible; hud.SetVisible(false); }
            m.OpenNotifyAsk();
            return "notification ask up";
        }

        /// <summary>Debug: a tool arrives: Shape glows once, then the hint.</summary>
        public static string DebugNewTool(string line = "Drag from the water")
        {
            if (Instance == null) return "no MomentPlayer";
            Instance.toolLine = line;
            if (GameHud.Instance != null) GameHud.Instance.SetShapeNew(false);
            return "new tool: " + line;
        }

        /// <summary>Debug: a line in the moment's bubble, to see it wait for the one up (two at once can't happen: <see cref="GameUiPanel.Bubbles"/>).</summary>
        public static string DebugSay(string line = "We remember.", string who = "Greta") =>
            Instance != null && Instance.Say(line, BubbleSeconds, who) ? "said: " + line : "not said";

        public static string DebugWatch(bool skipWipeOffer = true) => Instance == null ? "no MomentPlayer" : Instance.Watch(skipWipeOffer) ? Status() : "nothing to watch";
        public static string DebugReplay() => Instance == null ? "no MomentPlayer" : Instance.Watch(true, replay: true) ? Status() : "no past moment";
        public static string DebugLeave() => Instance == null ? "no MomentPlayer" : "left: " + Instance.Leave();

        /// <summary>Debug: the hurry speed (2 = the design, 4 = for testing).</summary>
        public static string DebugHurry(float factor)
        {
            if (Instance == null) return "no MomentPlayer";
            Instance.Director.HurryFactor = factor;
            return $"hurry ×{factor:0.#}";
        }

        /// <summary>Debug / tests: hurry without a finger (sets the director's speed for the next ticks).</summary>
        public static bool DebugHoldHurry;
    }
}
