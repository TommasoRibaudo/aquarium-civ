using System.Collections.Generic;
using AquariumCiv.Game;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #441 (animation-specs B21): the people's side of the wolves at dusk and at night, and the white wolf. View only: the people's day goes on;
    /// their beats are laid over their poses (<see cref="PeopleView.LifePose"/>, multicast since #440) from <see cref="HowlBeats"/>, on
    /// <see cref="WolfNight"/>'s numbers.
    /// <list type="bullet">
    /// <item><b>B21.a the howl.</b> When the pack starts a howl (<see cref="WolfView.HowlsStarted"/>: the dusk's own, or forced), everyone standing
    /// within the fire's reach goes quiet (<see cref="ChatterView.Hush"/>, 4 s) and turns toward the wood (a sitter only the head: at most 50 degrees).
    /// One evening in three (<see cref="WolfNight.KidEvening"/>) a kid at the fire stands, cups the hands and howls back; the grown-up nearest pulls
    /// it down by the arm; a second later the pack answers (<see cref="WolfView.AnswerHowl"/>) and the kid grins. The child's howl's sound is
    /// #447's (<see cref="KidHowlCue"/>). The dusk howl's own sound is unchanged (silent but once a visit, LifeArrivalView).</item>
    /// <item><b>B21.b the eyes.</b> When a wolf watches at the firelight's edge at night (<see cref="WolfView.WatchersNow"/>; its eye dots glow,
    /// WolfView), after <see cref="WolfNight.EyesSeenFor"/> a grown-up at the fire throws a stick on it (a 0.4 s arc, 0.1 u high): the fire flares,
    /// sparks fly, the eyes blink out and the wolf backs off 0.3 u and goes for the night (<see cref="WolfView.ScareEyes"/>). Once a night. Not while
    /// CampLife's guard or drive-off has a wolf (#694).</item>
    /// <item><b>B21.d the white wolf.</b> A held moment (StagedMoments plays <see cref="MomentKind.WhiteWolf"/> with
    /// <c>MomentStagePlan.WhiteWolf</c>, at dusk only): here the white wolf itself, on the high ground at the wood's edge
    /// (<see cref="SimCore.WhiteWolfSpot"/>): it comes out of the trees, stands, sits and howls 5 s while the pack joins below
    /// (<see cref="WolfView.ForceHowl"/>), then turns and is gone into the trees. The book's line is the sim's chronicle (SimCore.Wolves).</item>
    /// </list>
    /// B21.c (the Keeper's knock on the wolves) is WolfView's, called by GlassVoice's tap.
    /// </summary>
    [DefaultExecutionOrder(8)]
    public class WolfNightView : MonoBehaviour
    {
        public static bool AutoCreate = true;
        public static WolfNightView Instance { get; private set; }

        /// <summary>#447: called as the kid howls back (tests count it). The sound itself is played here (<see cref="WolfSounds.ChildHowl"/> at
        /// the kid, then the pack's short answer <see cref="WolfSounds.SoloHowl"/> from the den at <see cref="WolfNight.AnswerAt"/>).</summary>
        public static System.Action KidHowlCue;

        BoxView box;
        Transform holder, rootSeen;
        float Now => Time.unscaledTime;
        SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        // ---- B21.a
        int seenHowls = -1;
        float howlT0 = -1f, pendingHowlAt = -1f;
        bool forceKid, kidOn, kidCued, answerCued;
        Vector2 kidSpot;
        int kidKey, adultKey;
        float kidSide = 1f, adultSide = 1f;
        Vector2 fire, wood;
        readonly HashSet<int> listeners = new();
        readonly List<PersonRef> whoBuf = new();
        readonly List<float> xs = new(), zs = new();

        // ---- B21.b
        float eyesSince = -1f, stickT0 = -1f;
        bool stickLanded, eyesForced;
        int throwerKey;
        float walkT0 = -1f, walkHold; Vector2 throwAt;
        long stickNight = long.MinValue;
        Transform stickT;
        Vector3 stickFrom;
        readonly List<Vector3> watchBuf = new();

        // ---- B21.d
        QuadDoll white;
        HeldMomentScene whiteScene;
        bool packJoined, whiteVoiced;
        Vector3 whiteAt; float whiteYaw;

        // ---------------------------------------------------------------- for tests and the panel
        public int Howls { get; private set; }
        public int Listeners { get; private set; }
        public int KidHowls { get; private set; }
        public int KidFrames { get; private set; }
        public int PullFrames { get; private set; }
        public int ListenFrames { get; private set; }
        public int Sticks { get; private set; }
        public int StickFrames { get; private set; }
        /// <summary>#441: how far from the fire a grown-up may stand and still throw the stick on it (u). [est] about the camp's ring.</summary>
        public const float ThrowReach = WolfNight.ThrowReach;
        public int WhiteWolves { get; private set; }
        public int WhiteFrames { get; private set; }
        /// <summary>#447: the kid's howls that sounded, and the white wolf's howls that sounded.</summary>
        public int KidHowlsVoiced { get; private set; }
        public int WhiteHowlsVoiced { get; private set; }
        /// <summary>Frames the white wolf stood where the rules forbid (inside the tent ring, near a person, nearer the fire than its edge). Must stay 0.</summary>
        public int WhiteRuleBreaks { get; private set; }
        public string LastWhy { get; private set; } = "";
        public bool HowlPlaying => howlT0 >= 0f;
        public bool KidPlaying => howlT0 >= 0f && kidOn;
        public int KidKey => kidOn ? kidKey : 0;
        public int AdultKey => kidOn ? adultKey : 0;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { KidHowlCue = null; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            Ensure(FindAnyObjectByType<BoxView>());
        }

        public static WolfNightView Ensure(BoxView b)
        {
            if (b == null) return null;
            var v = b.GetComponent<WolfNightView>();
            return v != null ? v : b.gameObject.AddComponent<WolfNightView>();
        }

        void OnEnable()
        {
            if (Instance != null && Instance != this) { enabled = false; return; }
            Instance = this;
            box = GetComponent<BoxView>();
            PeopleView.LifePose += PoseHook;
        }

        void OnDisable()
        {
            if (Instance == this) Instance = null;
            PeopleView.LifePose -= PoseHook;
            if (whitePending >= 0f && Sim != null) Sim.DebugOnlyKind = null;
            whitePending = -1f;
            white?.Destroy(); white = null;
            if (holder != null) Destroy(holder.gameObject);
            holder = null; stickT = null;
        }

        Transform Holder()
        {
            if (holder == null)
            {
                holder = new GameObject("Wolf night") { hideFlags = HideFlags.DontSave }.transform;
                holder.SetParent(box.Root, false);
            }
            return holder;
        }

        void Update()
        {
            var sim = Sim; var pv = PeopleView.Find(); var wv = WolfView.Instance;
            if (box != null && box.Root != null && rootSeen != box.Root) { white?.Destroy(); white = null; holder = null; stickT = null; rootSeen = box.Root; }
            if (sim == null || !sim.EcologyOn || !sim.WolvesPlaced || pv == null || pv.Planner == null || wv == null || box == null || box.Root == null)
            {
                howlT0 = -1f; stickT0 = -1f; HideWhite(); if (stickT != null) stickT.gameObject.SetActive(false);
                if (throwerKey != 0) { pv?.Camp?.StickDone(throwerKey); throwerKey = 0; walkT0 = -1f; }
                return;
            }
            var g = sim.WolfGroundNow();
            fire = new Vector2(g.fireX, g.fireZ);
            wood = sim.WolfDen >= 0 ? new Vector2(SiteMap.CXc(sim.WolfDen), SiteMap.CZc(sim.WolfDen)) : fire + Vector2.up * 2f;

            // B21.a
            if (pendingHowlAt >= 0f && Now >= pendingHowlAt) { pendingHowlAt = -1f; wv.ForceHowl(5f); }
            if (seenHowls < 0) seenHowls = wv.HowlsStarted;
            if (wv.HowlsStarted != seenHowls) { seenHowls = wv.HowlsStarted; StartHowl(sim, pv, wv); }
            if (howlT0 >= 0f)
            {
                float t = Now - howlT0;
                if (kidOn && !kidCued && t >= WolfNight.KidHowlAt) { kidCued = true; KidHowlCue?.Invoke(); WolfSounds.ChildHowl(World(kidSpot)); KidHowlsVoiced++; } // #447: the child's howl
                if (kidOn && kidCued && !answerCued && t >= WolfNight.AnswerAt) { answerCued = true; WolfSounds.SoloHowl(World(wood)); } // #447: the pack's short answer, from the den
                float end = Mathf.Max(WolfNight.ListenSeconds, kidOn ? WolfNight.KidEnd + 0.5f : 0f);
                if (t > end) { howlT0 = -1f; kidOn = false; listeners.Clear(); }
            }

            // B21.b
            StepEyes(sim, pv, wv);

            // B21.d
            StepWhitePending(sim, pv);
            StepWhite(sim, pv, wv);
        }

        // ================================================================== B21.a the howl
        void StartHowl(SimCore sim, PeopleView pv, WolfView wv)
        {
            listeners.Clear(); kidOn = false; kidCued = false; answerCued = false; kidKey = adultKey = 0;
            if (whiteScene != null) { forceKid = false; LastWhy = "the pack joins the white wolf: the moment's people are already looking"; return; } // B21.d has its own beats
            howlT0 = Now; Howls++;
            ChatterView.Hush(WolfNight.HushSeconds);
            pv.StandingNow(whoBuf, xs, zs);
            var moving = new HashSet<int>();
            foreach (var a in pv.Activities) if (a.moving) moving.Add(a.who.Key);
            var camp = pv.Camp;
            for (int i = 0; i < whoBuf.Count; i++)
            {
                int k = whoBuf[i].Key;
                if ((new Vector2(xs[i], zs[i]) - fire).magnitude > ChatterView.FireRadius) continue;
                if (camp != null && camp.Busy(k)) continue; // a camp scene has them (the kids held close, a guard): its own beats
                if (pv.Planner.HeldMomentAt(whoBuf[i], pv.Now, out _, out _, out _, out _)) continue; // a staged moment has them
                listeners.Add(k);
            }
            Listeners += listeners.Count;
            bool kidEve = forceKid || WolfNight.KidEvening(sim.State.seed, pv.Now.day);
            forceKid = false;
            if (!kidEve) { LastWhy = $"a howl: {listeners.Count} listen"; return; }
            // the kid: a kid at the fire, standing still or sat; the grown-up nearest it (within 0.8 u)
            Vector2 kidAt = default; float best = float.MaxValue;
            for (int i = 0; i < whoBuf.Count; i++)
            {
                int k = whoBuf[i].Key;
                if (!listeners.Contains(k) || moving.Contains(k) || pv.Planner.StageOf(whoBuf[i]) != LifeStage.Kid) continue;
                float d = (new Vector2(xs[i], zs[i]) - fire).magnitude;
                if (d < best) { best = d; kidKey = k; kidAt = new Vector2(xs[i], zs[i]); }
            }
            if (kidKey == 0) { LastWhy = "a howl: no kid at the fire"; return; }
            Vector2 adultAt = default; best = 0.8f;
            for (int i = 0; i < whoBuf.Count; i++)
            {
                int k = whoBuf[i].Key;
                if (!listeners.Contains(k) || k == kidKey || pv.Planner.StageOf(whoBuf[i]) == LifeStage.Kid) continue;
                float d = (new Vector2(xs[i], zs[i]) - kidAt).magnitude;
                if (d < best) { best = d; adultKey = k; adultAt = new Vector2(xs[i], zs[i]); }
            }
            if (adultKey == 0) { LastWhy = "a howl: no grown-up beside the kid"; return; }
            kidOn = true; KidHowls++; kidSpot = kidAt;
            // which side each reaches: the kid faces the wood; the doll's +x side (its right arm) in the box (PeopleView: yaw = atan2(dx, dz) + 180)
            float kidYaw = Yaw(kidAt, wood) * Mathf.Deg2Rad;
            var kidRight = new Vector2(Mathf.Cos(kidYaw), -Mathf.Sin(kidYaw));
            kidSide = Vector2.Dot(adultAt - kidAt, kidRight) >= 0f ? 1f : -1f;
            float adultYaw = (pv.DrawnYaw(adultKey) ?? Yaw(adultAt, kidAt)) * Mathf.Deg2Rad;
            var adultRight = new Vector2(Mathf.Cos(adultYaw), -Mathf.Sin(adultYaw));
            adultSide = Vector2.Dot(kidAt - adultAt, adultRight) >= 0f ? 1f : -1f;
            wv.AnswerHowl(WolfNight.AnswerAt);
            LastWhy = $"a howl: {listeners.Count} listen; kid {kidKey} howls back, grown-up {adultKey} pulls them down";
        }

        /// <summary>#447: a ground spot (box x, z) in the world, for a sound's distance.</summary>
        Vector3 World(Vector2 g) => box != null && box.Root != null && box.land != null ? box.Root.TransformPoint(box.land.OnGround(g.x, g.y)) : new Vector3(g.x, 0f, g.y);

        static float Yaw(Vector2 from, Vector2 to) { var d = to - from; return Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg + 180f; }

        /// <summary>The turn from where <paramref name="key"/> faces now to the wood (degrees, signed).</summary>
        float TurnToWood(PeopleView pv, int key) => TurnTo(pv, key, wood);
        float TurnTo(PeopleView pv, int key, Vector2 to)
        {
            var at = pv.DrawnAt(key); var yaw = pv.DrawnYaw(key);
            if (!at.HasValue || !yaw.HasValue) return 0f;
            return Mathf.DeltaAngle(yaw.Value, Yaw(at.Value, to));
        }

        void PoseHook(in PersonActivity a, PegDollView view, ref DollPose pose)
        {
            int key = a.who.Key;
            var pvS = stickT0 >= 0f && key == throwerKey ? PeopleView.Find() : null;
            if (pvS != null && (!a.moving || pvS.Camp != null && pvS.Camp.Busy(key)))
            {   // #441: turned to the fire first (Pass 2: they have walked up to it; held up on the way, from where they stand), then the throw
                var pv0 = pvS;
                if (pv0 != null) pose.yaw += TurnTo(pv0, key, fire) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Now - stickT0) / 0.3f));
                HowlBeats.StickThrow(ref pose, Now - stickT0); StickFrames++;
            }
            if (howlT0 < 0f || a.moving) return;
            float t = Now - howlT0;
            var pv = PeopleView.Find();
            if (pv == null) return;
            if (kidOn && key == kidKey)
            {
                float u = t - WolfNight.KidFrom;
                if (u < 0f || u > WolfNight.KidEnd - WolfNight.KidFrom + 0.4f) { if (t < WolfNight.ListenSeconds) HowlBeats.Listen(ref pose, t, WolfNight.ListenSeconds, TurnToWood(pv, key), HowlBeats.Sitting(pose)); return; }
                float turn = TurnToWood(pv, key);
                HowlBeats.KidHowlBack(ref pose, u, kidSide);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.4f)) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((u - (WolfNight.KidEnd - WolfNight.KidFrom)) / 0.4f)));
                pose.yaw += turn * k;
                KidFrames++;
                return;
            }
            if (!listeners.Contains(key)) return;
            if (t < WolfNight.ListenSeconds) { HowlBeats.Listen(ref pose, t, WolfNight.ListenSeconds, TurnToWood(pv, key), HowlBeats.Sitting(pose)); ListenFrames++; }
            if (kidOn && key == adultKey && t >= WolfNight.PullAt && t < WolfNight.PullAt + 1f) { HowlBeats.PullDown(ref pose, t - WolfNight.PullAt, adultSide); PullFrames++; }
        }

        // ================================================================== B21.b the eyes and the stick
        void StepEyes(SimCore sim, PeopleView pv, WolfView wv)
        {
            float hour = pv.ViewHour;
            long night = hour < WolfPack.NightTo ? pv.Now.day - 1 : pv.Now.day;
            if (stickT0 >= 0f) { StepStick(pv, wv); return; }
            if (walkT0 >= 0f) { StepWalk(pv); return; }
            int n = wv.WatchersNow(watchBuf);
            if (n == 0) { eyesSince = -1f; if (eyesForced) LastWhy = $"eyes at the fire: no wolf watching yet (acts {wv.LastActs}; watch re-picks {wv.WatchRepicks}: {wv.WatchNote})"; return; }
            if (eyesSince < 0f) eyesSince = Now;
            if (WolfView.LentId >= 0 && (pv.Camp == null || pv.Camp.WolfAnsweredNow())) { LastWhy = $"eyes at the fire: wolf {WolfView.LentId} is in a camp scene (#694)"; return; } // CampLife's guard or drive-off has a wolf now (#694)
            if (!eyesForced && stickNight == night) return;
            if (Now - eyesSince < (eyesForced ? 1.5f : WolfNight.EyesSeenFor)) return;
            // the thrower: a grown-up still up, not in a camp scene; the nearest the fire, one in view before one under the glass rim
            pv.StandingNow(whoBuf, xs, zs);
            var moving = new HashSet<int>();
            foreach (var a in pv.Activities) if (a.moving) moving.Add(a.who.Key);
            // polish-p9 Pass 2 (#441): late at night the few still up stand about the camp (the clip's thrower: 1.01 u off, by a tent under the
            // front glass rim, never in frame). Whoever is picked walks up to the fire (WolfNight.ThrowSpot, 0.35 u) and throws from there.
            candKeys.Clear(); candXz.Clear(); othersXz.Clear();
            for (int i = 0; i < whoBuf.Count; i++)
            {
                int k = whoBuf[i].Key;
                bool can = !moving.Contains(k) && pv.Planner.StageOf(whoBuf[i]) != LifeStage.Kid && (pv.Camp == null || !pv.Camp.Busy(k))
                           && !pv.Planner.HeldMomentAt(whoBuf[i], pv.Now, out _, out _, out _, out _);
                if (can) { candKeys.Add(k); candXz.Add(xs[i]); candXz.Add(zs[i]); }
            }
            int c = WolfNight.PickThrower(fire.x, fire.y, candXz);
            if (c < 0) { LastWhy = $"eyes at the fire: nobody still within {ThrowReach} u of the fire to feed it ({whoBuf.Count} up)"; return; }
            int pick = candKeys[c];
            var from = new Vector2(candXz[c * 2], candXz[c * 2 + 1]);
            for (int i = 0; i < whoBuf.Count; i++) if (whoBuf[i].Key != pick) { othersXz.Add(xs[i]); othersXz.Add(zs[i]); }
            WolfNight.ThrowSpot(fire.x, fire.y, from.x, from.y, othersXz, out float sx, out float sz);
            throwAt = new Vector2(sx, sz);
            walkHold = (from - throwAt).magnitude / 0.3f + 4f;
            if (pv.Camp == null || !pv.Camp.StickWalk(pick, throwAt, fire, walkHold + 2f)) { LastWhy = $"eyes at the fire: {pick} can't come to the fire (a scene has them)"; return; }
            throwerKey = pick; walkT0 = Now; stickT0 = -1f; stickLanded = false; stickNight = night; eyesForced = false;
            LastWhy = $"eyes at the firelight: {pick} walks to the fire ({(from - fire).magnitude:0.00} u off) to throw a stick on it";
        }

        readonly List<int> candKeys = new(); readonly List<float> candXz = new(), othersXz = new();
        /// <summary>polish-p9 Pass 2: how far the thrower stood from the fire's middle when the throw began (tests: about 0.35 u).</summary>
        public float LastThrowFromFire { get; private set; } = -1f;

        /// <summary>The thrower walks to the fire; the throw starts once they stand there (or, held up on the way, from where they are).</summary>
        void StepWalk(PeopleView pv)
        {
            var at = pv.DrawnAt(throwerKey);
            bool there = at.HasValue && (at.Value - throwAt).magnitude < 0.06f;
            if (!there && Now - walkT0 < walkHold) return;
            if (!at.HasValue) { LastWhy = $"eyes at the fire: thrower {throwerKey} is not drawn"; pv.Camp?.StickDone(throwerKey); throwerKey = 0; walkT0 = -1f; return; }
            walkT0 = -1f; stickT0 = Now;
            LastThrowFromFire = (at.Value - fire).magnitude;
            LastWhy = $"eyes at the firelight: {throwerKey} throws a stick on the fire from {LastThrowFromFire:0.00} u{(there ? "" : " (held up on the way)")}";
        }

        void StepStick(PeopleView pv, WolfView wv)
        {
            float t = Now - stickT0;
            var root = box.Root;
            if (t >= HowlBeats.StickRelease && t < HowlBeats.StickLands)
            {
                var v = pv.ViewOf(throwerKey);
                if (t - Time.unscaledDeltaTime < HowlBeats.StickRelease || stickFrom == default)
                    stickFrom = v != null && v.armR != null ? root.InverseTransformPoint(v.armR.TransformPoint(new Vector3(0f, -PegDoll.ArmLen * v.scale, 0f))) : box.land.OnGround(fire.x, fire.y) + Vector3.up * 0.08f;
                float k = (t - HowlBeats.StickRelease) / WolfNight.StickT;
                var to = box.land.OnGround(fire.x, fire.y) + Vector3.up * 0.02f;
                var p = Vector3.Lerp(stickFrom, to, k) + Vector3.up * (4f * WolfNight.StickH * k * (1f - k));
                var st = Stick();
                st.localPosition = p;
                st.localRotation = Quaternion.Euler(0f, Yaw(new Vector2(stickFrom.x, stickFrom.z), fire), 0f) * Quaternion.Euler(k * 540f, 0f, 0f); // it turns over in the air
                st.gameObject.SetActive(true);
            }
            else if (stickT != null) stickT.gameObject.SetActive(false);
            if (!stickLanded && t >= HowlBeats.StickLands)
            {
                stickLanded = true; Sticks++;
                var w = root.TransformPoint(box.land.OnGround(fire.x, fire.y));
                var o = PuffOptions.Default; o.fire = true;
                HitFx.Puff(PuffKind.Sparks, w + Vector3.up * 0.02f * root.lossyScale.y, Vector3.up, WolfNight.FlareScale * 1.3f, o); // the flare (as CampLife's Flare)
                HitFx.Puff(PuffKind.Sparks, w + Vector3.up * 0.04f * root.lossyScale.y, Vector3.up, WolfNight.FlareScale, o);         // and the sparks
                wv.ScareEyes();
            }
            if (t > 1.5f) { pv.Camp?.StickDone(throwerKey); stickT0 = -1f; throwerKey = 0; stickFrom = default; if (stickT != null) stickT.gameObject.SetActive(false); }
        }

        Transform Stick()
        {
            if (stickT != null) return stickT;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Thrown stick"; go.hideFlags = HideFlags.DontSave;
            var col = go.GetComponent<Collider>(); if (col != null) Destroy(col);
            go.transform.SetParent(Holder(), false);
            go.transform.localScale = new Vector3(0.012f, 0.012f, 0.07f); // [est] a stick that reads at the camp camera
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = box.SolidMaterial; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var mf = go.GetComponent<MeshFilter>();
            var m = Instantiate(mf.sharedMesh); m.hideFlags = HideFlags.DontSave;
            var cs = new Color[m.vertexCount]; for (int i = 0; i < cs.Length; i++) cs[i] = new Color(0.45f, 0.32f, 0.2f);
            m.colors = cs; mf.sharedMesh = m;
            stickT = go.transform;
            return stickT;
        }

        // ================================================================== B21.d the white wolf
        void StepWhite(SimCore sim, PeopleView pv, WolfView wv)
        {
            HeldMomentScene sc = null;
            foreach (var s in pv.Planner.HeldScenes)
                if (s.kind == MomentKind.WhiteWolf && s.plan != null && s.plan.whiteHowlAt >= 0f && s.day == pv.Now.day && pv.Now.hour < s.end) { sc = s; break; }
            if (sc == null) { HideWhite(); whiteScene = null; return; }
            if (sc != whiteScene)
            {
                whiteScene = sc; packJoined = false; whiteVoiced = false; WhiteWolves++;
                var geo = sc.plan.geo;
                whiteAt = box.land.OnGround(geo.ridgeX, geo.ridgeZ);
                whiteYaw = Mathf.Atan2(fire.x - geo.ridgeX, fire.y - geo.ridgeZ) * Mathf.Rad2Deg;
            }
            var plan = sc.plan;
            float secs = LifeClock.RealSecondsBetween(sc.start, pv.Now.hour);
            if (white == null || white.go == null)
            {
                var look = QuadLook.Of(QuadKind.WhiteWolf, 0);
                white = new QuadDoll(look, Holder(), box.SolidMaterial);
                white.go.name = "White wolf";
            }
            float howl = secs - plan.whiteHowlAt, go = secs - plan.whiteGoAt;
            if (go > WolfNight.LeaveSeconds) { HideWhite(); return; }
            // #447: the white wolf is a once-a-box moment, so it sounds (the owner's one-a-visit rule is the dusk howls'): it leads, the pack joins
            if (!whiteVoiced && howl >= 0f && go < 0f) { whiteVoiced = true; WhiteHowlsVoiced++; WolfSounds.SoloHowl(box.Root.TransformPoint(whiteAt)); }
            if (!packJoined && howl >= WolfNight.PackJoin) { packJoined = true; wv.ForceHowl(WolfNight.WhiteHowl - WolfNight.PackJoin + 0.5f); WolfSounds.Chorus(World(wood)); }
            var at = whiteAt; float yaw = whiteYaw, scale = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(secs / 0.8f)); // out of the trees
            QuadPose p;
            if (go >= 0f)
            {   // it turns (0.5 s) and is gone into the trees, away from the camp, fading
                float turnK = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(go / 0.5f));
                yaw = whiteYaw + 180f * turnK;
                float run = Mathf.Clamp01((go - 0.5f) / (WolfNight.LeaveSeconds - 0.5f));
                var away = new Vector3(Mathf.Sin(yaw * Mathf.Deg2Rad), 0f, Mathf.Cos(yaw * Mathf.Deg2Rad));
                at = box.land.OnGround(whiteAt.x + away.x * 0.35f * run, whiteAt.z + away.z * 0.35f * run);
                scale *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((run - 0.4f) / 0.6f));
                p = QuadPose.Stand(at, yaw);
                if (run > 0f) QuadMotion.Trot(ref p, secs); else QuadMotion.Alert(ref p, 0.3f, 0f, false);
            }
            else
            {
                p = QuadPose.Stand(at, yaw);
                if (howl >= 0f) QuadMotion.SitHowl(ref p, howl, WolfNight.WhiteHowl - 0.8f);
                else QuadMotion.Alert(ref p, 0.3f, 0f, false); // stands and looks down at the camp
            }
            p.scale = scale;
            white.Apply(p); white.SetActive(scale > 0.02f);
            WhiteFrames++;
            // the hard rules, every frame it is drawn
            pv.StandingNow(whoBuf, xs, zs);
            var people = new List<float>(whoBuf.Count * 2);
            for (int i = 0; i < xs.Count; i++) { people.Add(xs[i]); people.Add(zs[i]); }
            if (!WolfRules.Allowed(at.x, at.z, sim.WolfGroundNow(), people, WolfRules.FirelightEdge)) WhiteRuleBreaks++;
        }

        void HideWhite() { if (white != null && white.go != null) white.SetActive(false); }

        // ================================================================== the cheats (SimDebugPanel's #441 block)
        /// <summary>"Howl now (with the kid)": at dusk (the clock skips there if it isn't), the pack howls; everyone at the fire listens and a
        /// kid howls back, is pulled down, and the pack answers.</summary>
        public string DebugHowlNow()
        {
            var sim = Sim; var pv = PeopleView.Find();
            if (sim == null || !sim.EcologyOn) return "no ecology";
            if (!sim.WolvesPlaced) return "no wolves (place them first)";
            if (pv == null || pv.Planner == null) return "no people";
            bool skip = pv.ViewHour < 18f || pv.ViewHour >= 20f;
            if (skip) PeopleView.DebugSetHour(18.3f);
            forceKid = true; pendingHowlAt = Now + (skip ? 6f : 0.3f); // [est] after a skip, give them time to come to the fire
            return $"the pack howls{(skip ? " in a few seconds (skipped to dusk)" : "")}: the fire goes quiet, a kid howls back";
        }

        /// <summary>"Eyes now": at night (the clock skips there), two wolves watch at the firelight's edge; a grown-up throws a stick on the fire.</summary>
        public string DebugEyesNow()
        {
            var sim = Sim; var pv = PeopleView.Find(); var wv = WolfView.Instance;
            if (sim == null || !sim.EcologyOn) return "no ecology";
            if (!sim.WolvesPlaced || wv == null) return "no wolves (place them first)";
            if (pv == null || pv.Planner == null) return "no people";
            bool skip = pv.ViewHour >= WolfPack.NightTo && pv.ViewHour < WolfPack.NightFrom;
            if (skip) PeopleView.DebugSetHour(21f);
            pv.Camp?.EyesTonight(); // the night's drive-off would lend a wolf away and the stick would wait for it (#694)
            sim.AckFirstHowl(); // 21 h is inside the saved first dusk howl's window (18.5-21.5): it would sit the watchers down to howl over the eyes
            wv.ForceEyes(40f); eyesForced = true; eyesSince = -1f;
            return $"eyes at the firelight's edge{(skip ? " (skipped to the night)" : "")}: someone feeds the fire";
        }

        /// <summary>"White wolf now": plays B21.d now (at dusk: the clock skips there), even if the white wolf has been seen.</summary>
        public string DebugWhiteWolfNow()
        {
            var sim = Sim; var pv = PeopleView.Find();
            if (sim == null || !sim.EcologyOn) return "no ecology";
            if (!sim.WolvesPlaced) return "no wolves (place them first)";
            if (pv == null || pv.Planner == null) return "no people";
            if (!sim.MomentsOn && GameClock.Instance != null) GameClock.Instance.config.moments = true;
            if (!sim.MomentsOn) return "moments off";
            if (CampLife.CheatWaitsFor is string wait) return wait;
            int ended = HeldMomentStage.DebugEndPlaying();
            string skipped = ended > 0 ? $" (ended {ended} moment{(ended == 1 ? "" : "s")})" : "";
            if (!WolfNight.AtDusk(pv.ViewHour) || pv.ViewHour > 19f) { PeopleView.DebugSetHour(17.4f); skipped += " (skipped to dusk)"; }
            if (!sim.WhiteWolfSpot(out _, out _)) return "no high ground by the den for the white wolf";
            if (HeldMomentStage.Instance == null) return "no moment stage in the scene";
            // polish-p9 Pass 2: the first press skipped the clock, but the people's view still had the old hour this frame, so the white wolf
            // "waited for the morning" (an empty reason), and the lifted budget then let the next waiting moment (a Newborn) start on its own;
            // the third press played it. Now only the white wolf may start until it does (or 5 s pass), and it is tried again each second.
            sim.DebugOnlyKind = MomentKind.WhiteWolf;
            whitePending = Now + 5f; whiteNextTry = Now + 1f; whiteTries = 0;
            string r = TryWhiteNow(sim, pv, out bool ok);
            if (ok) { EndWhitePending(sim); return r + skipped; }
            return $"the white wolf comes out in a moment ({r}){skipped}";
        }

        float whitePending = -1f, whiteNextTry; int whiteTries;

        void EndWhitePending(SimCore sim) { whitePending = -1f; if (sim != null) sim.DebugOnlyKind = null; }

        /// <summary>One try of the cheat's white wolf: the moment queued (one at a time), due now, the stage asked. The result says what
        /// started or why not (never empty).</summary>
        string TryWhiteNow(SimCore sim, PeopleView pv, out bool ok)
        {
            ok = false;
            whiteTries++;
            // one white wolf waiting at a time: each press raised another, and the spare ones played later in whatever box came next
            if (!sim.WaitingMoments().Exists(m => m.kind == MomentKind.WhiteWolf) && !sim.PlayingMoments().Exists(m => m.kind == MomentKind.WhiteWolf)
                && !sim.DebugWhiteWolfAgain()) return "no wolves";
            pv.Planner.Invalidate();
            sim.DebugMomentDueNow();
            var stage = HeldMomentStage.Instance;
            var started = stage.Check();
            if (started.Exists(m => m.kind == MomentKind.WhiteWolf) || sim.PlayingMoments().Exists(m => m.kind == MomentKind.WhiteWolf))
            {
                ok = true;
                var sc = StagedMoments.LastScene;
                return sc != null && sc.kind == MomentKind.WhiteWolf ? $"the white wolf on the high ground: {sc.CastCount} come out to look, {sc.plan.Duration:0} s" : $"started: {StagedMoments.LastWhy}";
            }
            string why = !string.IsNullOrEmpty(StagedMoments.LastWhy) ? StagedMoments.LastWhy : !string.IsNullOrEmpty(stage.LastWhy) ? stage.LastWhy : sim.MomentWaitReason();
            return string.IsNullOrEmpty(why) ? $"not staged yet (the people's view is at {pv.ViewHour:0.0} h)" : why;
        }

        /// <summary>The cheat's white wolf, tried again each second until it starts (or 5 s: then the panel's status says why).</summary>
        void StepWhitePending(SimCore sim, PeopleView pv)
        {
            if (whitePending < 0f) return;
            if (sim.PlayingMoments().Exists(m => m.kind == MomentKind.WhiteWolf)) { EndWhitePending(sim); LastWhy = "White wolf now: it started"; return; }
            if (Now > whitePending) { EndWhitePending(sim); LastWhy = $"White wolf now: never staged after {whiteTries} tries"; return; }
            if (Now < whiteNextTry) return;
            whiteNextTry = Now + 1f;
            string r = TryWhiteNow(sim, pv, out bool ok);
            LastWhy = "White wolf now: " + r;
            if (ok) EndWhitePending(sim);
        }

        public string Status()
        {
            return $"wolf night (#441): howls {Howls} (listeners {Listeners}, kid howls {KidHowls}; frames: listen {ListenFrames}, kid {KidFrames}, pull {PullFrames}), " +
                   $"sticks {Sticks}, white wolves {WhiteWolves} (frames {WhiteFrames}, rule breaks {WhiteRuleBreaks}); {LastWhy}";
        }
    }
}
