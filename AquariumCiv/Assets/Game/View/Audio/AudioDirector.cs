using System;
using System.Collections.Generic;
using System.Globalization;
using AquariumCiv.Audio;
using AquariumCiv.Game;
using AquariumCiv.GameUI;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.View.Moments;
using UnityEngine;
using AudioSettings = AquariumCiv.Audio.AudioSettings;

namespace AquariumCiv.View
{
    /// <summary>
    /// The box's sound (#96): plays every <see cref="Sfx"/> cue through <see cref="CueGate"/> (cooldowns, voices, jitter),
    /// mixes by bus with plain source volumes (<see cref="MixLevels"/>: no AudioMixer asset, so nothing to wire in the
    /// scene), ducks the music under moments and cheers (<see cref="Ducker"/> → <see cref="MusicDirector.ExternalDuck"/>),
    /// runs the five ambience loops (<see cref="Ambience"/>), plays the era moments' cue timelines (<see cref="MomentCues"/>,
    /// with the rebuild wave's rising knocks) and sends the buzzes (<see cref="HapticGate"/>). Follows GameSettings
    /// (Sound, SfxVolume, AmbienceVolume, MusicVolume, Haptics) and the phone's silent switch (silent = no sound at all).
    /// Created on its own when a game clock is in the scene. Debug: the Sound section of the slice debug panel.
    /// </summary>
    public class AudioDirector : MonoBehaviour, Sfx.ISink
    {
        public static bool AutoCreate = true;
        public static AudioDirector Instance { get; private set; }
        /// <summary>Log each cue played to the console (on in the Editor: nobody can listen to the agents' runs).</summary>
        public static bool LogPlays = Application.isEditor;

        const int VoiceCount = CueGate.MaxTotalVoices;

        CueGate gate;
        readonly Ducker ducker = new();
        readonly HapticGate haptics = new();
        readonly AmbienceFader fader = new();
        readonly HowlDip howlDip = new(); // #447: a howl dips the ambience a little at dusk
        Voice[] voices;
        AudioSource[] amb;
        readonly Dictionary<string, AudioClip> clips = new();
        readonly HashSet<string> warned = new();
        readonly List<(float at, string cue, float semitones, float volume)> delayed = new();
        MomentWatch eraWatch, lastWatch;
        AudioSettings settings = AudioSettings.Default;
        AmbienceLevels ambTarget;
        bool ambSnapped;

        class Voice { public AudioSource src; public int id; public CueDef cue; public float baseVolume; }

        /// <summary>Debug: force an ambience layer (0 = follow the box, 1 = on at full, 2 = off).</summary>
        public readonly int[] LayerForce = new int[AmbienceLevels.Count];

        // ---------- what happened (tests, the debug panel) ----------
        public int PlayedCount { get; private set; }
        public int MutedCount { get; private set; }
        public int DroppedCount { get; private set; }
        public int HapticsFired { get; private set; }
        public HapticKind LastHaptic { get; private set; }
        public string LastPlayed { get; private set; } = "";
        /// <summary>The last cues played, oldest first: "t cue clip".</summary>
        public readonly List<string> Recent = new();
        /// <summary>Era-moment cues played, in order (cue ids; tests).</summary>
        public readonly List<string> MomentLog = new();
        public float MusicDuck => ducker.Gain;
        /// <summary>#447: the ambience's level under a howl at dusk (1 none; <see cref="HowlDip.DipGain"/> at the deepest).</summary>
        public float HowlDipGain => howlDip.Gain;
        /// <summary>#692 (B32.d): the ambience's level under a scene (1 none; the quiet visit after a death sets 0.7). Eased at 0.4 a second.</summary>
        public static float SceneDip = 1f;
        float sceneDip = 1f;
        public AudioSettings Settings => settings;
        public AmbienceLevels AmbienceTarget => ambTarget;
        public float AmbienceLevel(int layer) => fader.Level(layer);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap()
        {
            if (!AutoCreate || Instance != null || FindAnyObjectByType<GameClock>() == null) return;
            new GameObject("AudioDirector").AddComponent<AudioDirector>();
        }

        /// <summary>Makes one now if there is none (tests that build their own scene).</summary>
        public static AudioDirector Ensure() => Instance != null ? Instance : new GameObject("AudioDirector").AddComponent<AudioDirector>();

        // #195: the day's birds: the loop swells and thins, and separate calls come at random times on one pooled source.
        BirdSong birdSong;
        AudioSource birdSource;
        AudioClip[] birdClips;
        float birdVolume;
        int birdLayer = -1;
        readonly BareLatch bareLatch = new();
        /// <summary>A call's level against the loop's cue volume: over the bed, not on top of everything.</summary>
        const float BirdCallGain = 0.9f;
        /// <summary>Calls played so far, the loop's swell, and how the last one sounded (tests, the debug panel).</summary>
        public int BirdCallsPlayed { get; private set; }
        public float BirdSwell => birdSong != null ? birdSong.Swell : 1f;

        // #520: the barren wind's second voice (the same clip, lower, own gain wander) so the 40 s loop never lines up with itself.
        BarrenWind barrenWind;
        AudioSource windB;
        int barrenLayer = -1;
        public string BarrenWindStatus => barrenWind != null ? barrenWind.ToString() : "n/a";

        // #331: the sand's hiss as occasional gusts (SandGusts) on one pooled source: a random offset into one of four cuts, faded in and out.
        SandGusts sandGusts;
        AudioSource gustSource;
        AudioClip[] gustClips;
        int hissLayer = -1;
        float gustT, gustDur, gustIn, gustOut, gustVolume;
        /// <summary>Gusts played so far and how the last one was set (tests, the debug panel).</summary>
        public int SandGustsPlayed { get; private set; }
        public string LastSandGust { get; private set; } = "none yet";
        public bool GustSounding => gustSource != null && gustSource.isPlaying;

        // #315: the pond's frogs: single croaks on one pooled source (never two at once), not the recorded chorus loop.
        FrogCroaker frogCroak;
        AudioSource frogSource;
        AudioLowPassFilter frogLowPass;
        AudioClip[] frogClips;
        float frogVolume;
        int frogLayer = -1;
        BoxCamera zoomCam;
        float zoomCamLook;
        /// <summary>Croaks played so far and how the last one was set (tests, the debug panel).</summary>
        public int FrogCroaksPlayed { get; private set; }
        public string LastFrogCall { get; private set; } = "none yet";
        /// <summary>Debug: the zoom (0 whole box .. 1 closest) the frogs and voices hear, or -1 for the camera's own.</summary>
        public static float ForcedZoom01 = -1f;

        /// <summary>0 whole box .. 1 closest, from the box camera (or <see cref="ForcedZoom01"/>); looked up twice a second.</summary>
        public float Zoom01
        {
            get
            {
                if (ForcedZoom01 >= 0f) return ForcedZoom01;
                if (zoomCam == null && Time.unscaledTime >= zoomCamLook)
                {
                    zoomCamLook = Time.unscaledTime + 0.5f;
                    var cam = Camera.main;
                    zoomCam = cam != null ? cam.GetComponent<BoxCamera>() : null;
                }
                return ChatterView.Zoom01Of(zoomCam);
            }
        }

        void Awake()
        {
            if (Instance != null && Instance != this) { Destroy(gameObject); return; }
            Instance = this;
            gate = new CueGate(Environment.TickCount);
            voices = new Voice[VoiceCount];
            for (int i = 0; i < VoiceCount; i++) voices[i] = new Voice { src = Source("Voice" + i, false) };
            amb = new AudioSource[AmbienceLevels.Count];
            for (int i = 0; i < amb.Length; i++)
            {
                amb[i] = Source("Amb_" + AmbienceLevels.CueIds[i], true);
                var c = CueLibrary.Get(AmbienceLevels.CueIds[i]);
                amb[i].clip = Clip(c.clips[0]);
                if (AmbienceLevels.CueIds[i] == CueLibrary.AmbWind) amb[i].pitch = 0.8f; // the storm's wind: the calm loop, lower and louder
            }
            birdLayer = Array.IndexOf(AmbienceLevels.CueIds, CueLibrary.AmbBirds);
            birdSource = Source("BirdCalls", false);
            birdClips = new AudioClip[CareSound.BirdCalls];
            for (int i = 0; i < birdClips.Length; i++) birdClips[i] = Clip("proc:bird" + i);
            birdSong = new BirdSong(Environment.TickCount, birdClips.Length);
            frogLayer = Array.IndexOf(AmbienceLevels.CueIds, CueLibrary.AmbFrogs);
            frogSource = Source("FrogCroaks", false);
            frogLowPass = frogSource.gameObject.AddComponent<AudioLowPassFilter>();
            frogLowPass.cutoffFrequency = FrogCroaker.NearCutoff;
            frogClips = new AudioClip[FrogCroaker.ClipCount];
            for (int i = 0; i < frogClips.Length; i++) frogClips[i] = Clip("proc:frog" + i);
            frogCroak = new FrogCroaker(Environment.TickCount + 315);
            barrenLayer = Array.IndexOf(AmbienceLevels.CueIds, CueLibrary.AmbBarren);
            windB = Source("Amb_barren_windB", true);
            windB.clip = amb[barrenLayer].clip;
            barrenWind = new BarrenWind(Environment.TickCount + 520);
            hissLayer = Array.IndexOf(AmbienceLevels.CueIds, CueLibrary.AmbSandHiss);
            gustSource = Source("SandGusts", false);
            var gustCue = CueLibrary.Get(CueLibrary.AmbSandHiss);
            gustClips = new AudioClip[Math.Min(SandGusts.ClipCount, gustCue.clips.Count)];
            for (int i = 0; i < gustClips.Length; i++) gustClips[i] = Clip(gustCue.clips[i]);
            sandGusts = new SandGusts(Environment.TickCount + 331);
            eraWatch = new MomentWatch(this, () => MomentPlayer.Instance != null ? MomentPlayer.Instance.Director : null, () => MomentPlayer.Instance != null ? MomentPlayer.Instance.Wave : null);
            lastWatch = new MomentWatch(this, () => BoxCompleteController.Instance != null ? BoxCompleteController.Instance.Director : null, () => null);
            var missing = CheckClips();
            if (missing.Count > 0) Debug.LogWarning("[Audio] missing clips: " + string.Join(", ", missing));
            Sfx.Sink = this;
            ReadSettings();
        }

        void OnDestroy()
        {
            if (Instance != this) return;
            Instance = null;
            if (Sfx.Sink == (Sfx.ISink)this) Sfx.Sink = null;
            MusicDirector.ExternalDuck = 1f;
        }

        AudioSource Source(string name, bool loop)
        {
            var go = new GameObject(name) { hideFlags = HideFlags.DontSave };
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.loop = loop; s.spatialBlend = 0f; s.volume = 0f;
            return s;
        }

        // ================================================================== Sfx.ISink
        public void Play(string cue, float semitones, float volume, float delay)
        {
            if (delay > 0f) { delayed.Add((Time.unscaledTime + delay, cue, semitones, volume)); return; }
            PlayNow(cue, semitones, volume);
        }

        public void Haptic(HapticKind kind) => Buzz(kind);

        public float Gain(SoundBus bus) => MixLevels.Bus(bus, settings, ducker.Gain);

        /// <summary>Plays a cue now; false when the gate drops it (cooldown, voices) or it is unknown.</summary>
        public bool PlayNow(string cueId, float semitones = 0f, float volume = 1f)
        {
            var cue = CueLibrary.Get(cueId);
            if (cue == null) { WarnOnce("cue:" + cueId, $"[Audio] unknown cue '{cueId}'"); return false; }
            float now = Time.unscaledTime;
            if (!gate.TryPlay(cueId, now, out var req, semitones, volume)) { DroppedCount++; return false; }
            if (req.haptic != HapticKind.None) Buzz(req.haptic);
            float bus = Gain(cue.bus);
            if (bus <= 0f) { MutedCount++; gate.Stop(req.voice); Note(now, cue.id, req.clip + " (muted)"); return true; }
            var clip = Clip(req.clip);
            if (clip == null) { gate.Stop(req.voice); return false; }
            if (req.stolenVoice > 0) foreach (var v in voices) if (v.id == req.stolenVoice) { v.src.Stop(); v.id = 0; }
            var voice = FreeVoice();
            voice.id = req.voice; voice.cue = cue; voice.baseVolume = req.volume;
            voice.src.clip = clip;
            voice.src.pitch = req.pitch;
            voice.src.volume = req.volume * bus;
            voice.src.Play();
            PlayedCount++;
            Note(now, cue.id, $"{req.clip} vol {req.volume * bus:0.00} pitch {req.pitch:0.00}");
            return true;
        }

        Voice FreeVoice()
        {
            Voice best = null;
            foreach (var v in voices)
            {
                if (!v.src.isPlaying) return v;
                if (best == null || v.src.time > best.src.time) best = v; // the one furthest through its clip
            }
            best.src.Stop();
            return best;
        }

        void Note(float now, string cue, string what)
        {
            LastPlayed = cue;
            Recent.Add(string.Format(CultureInfo.InvariantCulture, "{0:0.00} {1} {2}", now, cue, what));
            if (Recent.Count > 40) Recent.RemoveAt(0);
            if (LogPlays) Debug.Log($"[Audio] {cue}: {what}");
        }

        // ================================================================== clips
        AudioClip Clip(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (clips.TryGetValue(path, out var c)) return c;
            c = path.StartsWith("proc:") ? CareSound.MakeProc(path.Substring(5)) : Resources.Load<AudioClip>(path);
            if (c == null) WarnOnce(path, "[Audio] missing clip " + path);
            clips[path] = c;
            return c;
        }

        /// <summary>Makes or loads now every clip whose path starts so, so the first play doesn't pay for it (#144's babble).</summary>
        public int Preload(string prefix)
        {
            int n = 0;
            foreach (var cue in CueLibrary.All.Values)
                foreach (var p in cue.clips)
                    if (p.StartsWith(prefix)) { Clip(p); n++; }
            return n;
        }

        /// <summary>Every clip the cue library names that does not load (empty = all good).</summary>
        public List<string> CheckClips()
        {
            var missing = new List<string>();
            foreach (var cue in CueLibrary.All.Values)
                foreach (var p in cue.clips)
                {
                    if (clips.TryGetValue(p, out var c) ? c == null : (p.StartsWith("proc:") ? CareSound.MakeProc(p.Substring(5)) : Resources.Load<AudioClip>(p)) == null)
                        if (!missing.Contains(p)) missing.Add(p);
                }
            return missing;
        }

        void WarnOnce(string key, string msg) { if (warned.Add(key)) Debug.LogWarning(msg); }

        // ================================================================== every frame
        void ReadSettings()
        {
            settings = new AudioSettings
            {
                sound = GameSettings.Sound,
                sfx = GameSettings.SfxVolume,
                ambience = GameSettings.AmbienceVolume,
                music = GameSettings.MusicVolume,
                deviceSilent = DeviceSilent.IsSilent,
            };
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime, now = Time.unscaledTime;
            ReadSettings();
            if (Sfx.Sink != (Sfx.ISink)this) Sfx.Sink = this;

            for (int i = delayed.Count - 1; i >= 0; i--)
                if (delayed[i].at <= now) { var d = delayed[i]; delayed.RemoveAt(i); PlayNow(d.cue, d.semitones, d.volume); }

            eraWatch.Tick();
            lastWatch.Tick();
            bool inMoment = eraWatch.Playing || lastWatch.Playing;
            ducker.Tick(dt, gate.AnyDucking(now), inMoment);
            MusicDirector.ExternalDuck = ducker.Gain;

            // one-shots follow the settings while they sound (Sound off mid-cheer silences it)
            foreach (var v in voices)
                if (v.cue != null && v.src.isPlaying) v.src.volume = v.baseVolume * Gain(v.cue.bus);

            UpdateAmbience(dt, inMoment);
        }

        void UpdateAmbience(float dt, bool inMoment)
        {
            var sim = GameClock.Instance != null ? GameClock.Instance.Sim : null;
            var pv = PeopleView.Find();
            var planner = pv != null ? pv.Planner : null;
            var input = new AmbienceInput
            {
                era = sim != null ? sim.State.era : Era.Camp,
                hour = pv != null ? pv.Now.hour : 12f,
                weather = planner != null ? planner.WeatherOn(pv.Now.day) : Weather.Clear,
                season = planner != null ? planner.SeasonOn(pv.Now.day) : Season.Summer,
                mess01 = sim != null ? Mathf.Clamp01(sim.MessLevel) : 0f,
                grime01 = sim != null ? Mathf.Clamp01(sim.State.grime) : 0f, // #685: on a living land the flies hear the glass only
                inMoment = inMoment,
                festival = sim != null && sim.FestivalOn && pv != null && pv.Now.hour >= LifeClock.Evening,
            };
            if (sim != null && sim.EcologyOn)
            {
                // P8 (#247): the barren bed follows the bare land and never comes back (nothing dies back): keep the lowest seen.
                float ecoBare = bareLatch.Update(sim.EcoBareShare);
                input.eco = true;
                input.bare01 = ecoBare;
                input.ecoGreen = sim.EcoMilestoneMonth(AquariumCiv.Sim.Eco.EcoMilestones.FirstGreen) >= 0;
                input.ecoBirds = sim.EcoMilestoneMonth(AquariumCiv.Sim.Eco.EcoMilestones.FirstBird) >= 0;
                input.ecoWater = sim.EcoPondCells > 0;
                input.water01 = sim.EcoTable01;
            }
            else bareLatch.Reset();
            ambTarget = Ambience.Targets(input);
            var target = ambTarget;
            for (int i = 0; i < LayerForce.Length; i++)
                if (LayerForce[i] != 0) target.Set(i, LayerForce[i] == 1 ? 1f : 0f);
            if (!ambSnapped) { fader.Snap(target); ambSnapped = true; } else fader.Tick(dt, target);

            float bus = Gain(SoundBus.Ambience);
            sceneDip = Mathf.MoveTowards(sceneDip, Mathf.Clamp01(SceneDip), dt * 0.4f); // #692 B32.d: the hush under a quiet visit, eased in and out
            bus *= sceneDip;
            bus *= howlDip.Tick(dt, gate.AnyAmbienceDucking(Time.unscaledTime), input.hour); // #447
            for (int i = 0; i < amb.Length; i++)
            {
                var src = amb[i];
                if (src.clip == null) continue;
                float v = fader.Level(i) * CueLibrary.Get(AmbienceLevels.CueIds[i]).volume * bus;
                if (i == birdLayer) v *= birdSong.Swell;
                if (i == frogLayer && LayerForce[i] != 1) v = 0f; // #315: no chorus loop, only single croaks (UpdateFrogs)
                if (i == hissLayer) v = 0f;                        // #331: no constant hiss, only gusts (UpdateGusts)
                if (i == barrenLayer) { UpdateBarrenWind(dt, src, v); continue; }
                src.volume = v;
                if (v > 0.001f && !src.isPlaying)
                {
                    if (src.time <= 0f) src.time = UnityEngine.Random.Range(0f, src.clip.length * 0.9f); // layers sharing a clip never line up
                    src.Play();
                }
                else if (v <= 0.001f && src.isPlaying) src.Pause();
            }
            UpdateBirds(dt, inMoment, bus);
            UpdateFrogs(dt, inMoment, bus);
            UpdateGusts(dt, inMoment, bus);
            UpdateStones(dt, inMoment);
        }

        // #520: two voices of the barren wind, each with its own wandering gain and pitch; voice B starts at its own random offset.
        void UpdateBarrenWind(float dt, AudioSource a, float v)
        {
            barrenWind.Tick(dt);
            a.volume = v * barrenWind.GainA; a.pitch = barrenWind.PitchOfA;
            windB.volume = v * barrenWind.GainB; windB.pitch = barrenWind.PitchOfB;
            if (v > 0.001f)
            {
                if (!a.isPlaying) { if (a.time <= 0f) a.time = UnityEngine.Random.Range(0f, a.clip.length * 0.9f); a.Play(); }
                if (!windB.isPlaying) { if (windB.time <= 0f) windB.time = UnityEngine.Random.Range(0f, windB.clip.length * 0.9f); windB.Play(); }
            }
            else { if (a.isPlaying) a.Pause(); if (windB.isPlaying) windB.Pause(); }
        }

        // #331: the gust rate and level come from the hiss layer (the bare share); one gust at a time, its envelope here.
        void UpdateGusts(float dt, bool inMoment, float bus)
        {
            if (gustSource.isPlaying)
            {
                gustT += dt;
                float env = gustT >= gustDur ? 0f : Mathf.Min(1f, gustT / Mathf.Max(0.01f, gustIn), (gustDur - gustT) / Mathf.Max(0.01f, gustOut));
                gustSource.volume = gustVolume * env * bus; // a gust under way follows the settings
                if (gustT >= gustDur) gustSource.Stop();
            }
            if (hissLayer < 0 || inMoment || LayerForce[hissLayer] == 2) return;
            if (!sandGusts.Tick(dt, fader.Level(hissLayer), out var gust)) return;
            PlayGust(gust, fader.Level(hissLayer));
        }

        void PlayGust(in SandGust g, float level)
        {
            var clip = gustClips[Mathf.Clamp(g.clip, 0, gustClips.Length - 1)];
            if (clip == null) return;
            gustSource.clip = clip;
            gustSource.pitch = g.pitch;
            gustSource.panStereo = g.pan;
            // A random offset into the cut, leaving room for the whole gust (pitch shortens or lengthens it a little).
            float room = Mathf.Max(0f, clip.length - g.duration * g.pitch - 0.1f);
            gustSource.time = g.startFrac * room;
            gustT = 0f; gustDur = Mathf.Min(g.duration, (clip.length - gustSource.time) / g.pitch); gustIn = g.fadeIn; gustOut = g.fadeOut;
            gustVolume = g.gain * Mathf.Clamp01(level) * CueLibrary.Get(CueLibrary.AmbSandHiss).volume;
            gustSource.volume = 0f;
            gustSource.Play();
            SandGustsPlayed++;
            LastSandGust = $"clip {g.clip} at {gustSource.time:0.0}s for {gustDur:0.0}s gain {g.gain:0.00} level {level:0.00} pitch {g.pitch:0.00} pan {g.pan:0.00}";
        }

        /// <summary>Debug (#331): a sand gust now, at the hiss level (full when the layer is forced on, at least 0.5 otherwise so it can be heard on a green box).</summary>
        public static string DebugSandGust()
        {
            var a = Instance;
            if (a == null) return "no AudioDirector";
            if (a.gustSource.isPlaying) return "a gust is still sounding (one at a time)";
            float level = Mathf.Max(0.5f, a.fader.Level(a.hissLayer));
            a.PlayGust(a.sandGusts.Now(), level);
            return "sand gust: " + a.LastSandGust;
        }

        // #280: loose stones, rare one-shots on the barren bed. The gap is long when the bed is faint and about 14 s when it is full;
        // none once the bed is gone (it never comes back), none while a moment plays or a layer is forced off.
        float stoneTimer = 9f;
        public int StonesPlayed { get; private set; }
        void UpdateStones(float dt, bool inMoment)
        {
            int bi = Array.IndexOf(AmbienceLevels.CueIds, CueLibrary.AmbBarren);
            float level = fader.Level(bi);
            if (level < 0.05f || inMoment || LayerForce[bi] == 2) { stoneTimer = Mathf.Max(stoneTimer, 6f); return; }
            stoneTimer -= dt * level;
            if (stoneTimer > 0f) return;
            stoneTimer = UnityEngine.Random.Range(11f, 22f);
            if (PlayNow(CueLibrary.LooseStone, 0f, 1f)) StonesPlayed++;
        }

        void UpdateBirds(float dt, bool inMoment, float bus)
        {
            float level = birdLayer >= 0 ? fader.Level(birdLayer) : 0f;
            if (birdSong.Tick(dt, inMoment ? 0f : level, out var call)) PlayBird(call, level);
            birdSource.volume = birdVolume * bus; // a call under way follows the settings
        }

        void UpdateFrogs(float dt, bool inMoment, float bus)
        {
            frogSource.volume = frogVolume * bus; // a croak under way follows the settings
            float level = frogLayer >= 0 && !inMoment ? fader.Level(frogLayer) : 0f;
            if (inMoment) level *= 0.4f;
            // A croak goes with a frog on the bank or a pad: with none sitting there is nothing to call, so none sounds.
            var pond = PondLife.Instance;
            Vector3 at = default;
            bool frogSits = pond != null && pond.FrogsSitting > 0;
            bool busy = frogSource.isPlaying || !frogSits;
            if (!frogCroak.Tick(dt, level, Zoom01, busy, out var call)) return;
            if (!pond.TryCroak(out at)) return;
            PlayFrog(call, level, at);
        }

        void PlayFrog(in FrogCall call, float level, Vector3 at)
        {
            frogSource.clip = frogClips[call.clip];
            frogSource.pitch = call.pitch;
            frogSource.panStereo = call.pan;
            frogLowPass.cutoffFrequency = call.cutoffHz;
            float away = 1f;
            var cam = Camera.main;
            if (cam != null)
            {
                var vp = cam.WorldToViewportPoint(at);
                if (vp.z <= 0f || vp.x < 0f || vp.x > 1f || vp.y < 0f || vp.y > 1f) away = 0.6f; // a frog off screen is farther
            }
            frogVolume = call.volume * away * Mathf.Lerp(0.6f, 1f, Mathf.Clamp01(level)) * CueLibrary.Get(CueLibrary.AmbFrogs).volume * FrogCroaker.Gain;
            frogSource.volume = frogVolume * Gain(SoundBus.Ambience);
            frogSource.Play();
            FrogCroaksPlayed++;
            LastFrogCall = $"clip {call.clip} vol {frogSource.volume:0.000} cutoff {call.cutoffHz:0} Hz pitch {call.pitch:0.00} zoom {Zoom01:0.00}";
        }

        /// <summary>Debug (#315): a croak now from a frog on view (none sitting: says so). Never over one still sounding.</summary>
        public static string DebugFrog()
        {
            var a = Instance;
            if (a == null) return "no AudioDirector";
            if (a.frogSource.isPlaying) return "a croak is still sounding (one at a time)";
            var pond = PondLife.Instance;
            if (pond == null || !pond.TryCroak(out var at)) return "no frog sits on the bank yet (try 'Frogs now')";
            a.PlayFrog(a.frogCroak.Now(a.Zoom01), 1f, at);
            return "frog: " + a.LastFrogCall;
        }

        void PlayBird(in BirdCall call, float level)
        {
            birdSource.clip = birdClips[call.clip];
            birdSource.pitch = call.pitch;
            birdSource.panStereo = call.pan;
            birdVolume = call.volume * level * CueLibrary.Get(CueLibrary.AmbBirds).volume * BirdCallGain;
            birdSource.volume = birdVolume * Gain(SoundBus.Ambience);
            birdSource.Play();
            BirdCallsPlayed++;
        }

        /// <summary>#709 (B71): the nest's bird chirps (it lands, it scolds): one of the bird calls, pitched up a little, not too loud.</summary>
        public static void NestChirp(int n, float pitch = 1.15f)
        {
            var a = Instance;
            if (a == null || a.birdClips == null || a.birdClips.Length == 0 || a.birdClips[0] == null) return;
            a.PlayBird(new BirdCall { clip = ((n % a.birdClips.Length) + a.birdClips.Length) % a.birdClips.Length, volume = 0.7f, pitch = pitch, pan = 0f }, 1f);
        }

        /// <summary>Debug (#195): one of the five calls now, at full day level.</summary>
        public static string DebugBirdCall(int clip = -1)
        {
            var a = Instance;
            if (a == null) return "no AudioDirector";
            int c = clip >= 0 ? clip : a.BirdCallsPlayed % a.birdClips.Length;
            a.PlayBird(new BirdCall { clip = c, volume = 1f, pitch = 1f, pan = 0f }, 1f);
            return $"bird call {c}, loop swell {a.BirdSwell:0.00}";
        }

        /// <summary>A layer's source is sounding (tests).</summary>
        public bool LayerPlaying(int i) => amb != null && amb[i].isPlaying && amb[i].volume > 0.001f;
        /// <summary>The loudest source volume right now, one-shots and ambience (tests: Sound off → 0).</summary>
        public float LoudestSource()
        {
            float m = 0f;
            foreach (var v in voices) if (v.src.isPlaying) m = Mathf.Max(m, v.src.volume);
            foreach (var a in amb) if (a.isPlaying) m = Mathf.Max(m, a.volume);
            return m;
        }

        // ================================================================== era moments
        /// <summary>Follows one MomentDirector: a fresh <see cref="MomentCues"/> for each moment it starts, the wave's
        /// knocks once the wave beat has built them, and the cues due each frame.</summary>
        class MomentWatch
        {
            readonly AudioDirector owner;
            readonly Func<MomentDirector> director;
            readonly Func<RebuildWave> wave;
            MomentDef def;
            MomentCues cues;
            RebuildWave waveAdded;
            float t, lastReal;
            public bool Playing { get; private set; }

            public MomentWatch(AudioDirector owner, Func<MomentDirector> director, Func<RebuildWave> wave)
            { this.owner = owner; this.director = director; this.wave = wave; }

            public void Tick()
            {
                var d = director();
                Playing = d != null && d.State == MomentDirector.Phase.Playing;
                if (!Playing) { cues = null; def = null; return; }
                if (cues == null || d.Def != def || d.RealTime < lastReal)
                {
                    def = d.Def;
                    cues = new MomentCues(def, d.Context);
                    waveAdded = null;
                    t = -0.001f;
                    owner.MomentLog.Clear();
                    foreach (var u in cues.Unknown) owner.WarnOnce("moment:" + u, $"[Audio] moment {def.id}: no cue for audio id '{u}'");
                    Debug.Log($"[Audio] moment {def.id}: {cues.Entries.Count} cues");
                }
                lastReal = d.RealTime;
                var w = wave();
                if (w != null && w != waveAdded)
                {
                    var beat = def.beats.Find(b => b.Has(BeatAction.RebuildWave) && d.Context.Plays(b));
                    cues.AddWave(w, beat);
                    waveAdded = w;
                }
                foreach (var e in cues.Due(t, d.Time))
                {
                    owner.MomentLog.Add(e.cue);
                    owner.PlayNow(e.cue, e.semitones);
                }
                t = d.Time;
            }
        }

        // ================================================================== haptics
        void Buzz(HapticKind kind)
        {
            if (!haptics.TryBuzz(kind, Time.unscaledTime, GameSettings.Haptics, out var pattern)) return;
            HapticsFired++;
            LastHaptic = kind;
            HapticOut.Fire(kind, pattern);
        }

        // ================================================================== debug (the slice debug panel, `script eval`)
        public static string Status()
        {
            var a = Instance;
            if (a == null) return "audio: no AudioDirector";
            var s = a.settings;
            var t = a.ambTarget;
            return string.Format(CultureInfo.InvariantCulture,
                "audio: sound {0}{1} · sfx {2:0.00} amb {3:0.00} music {4:0.00} · duck {5:0.00}\nbuses: ui/care/world {6:0.00} amb {7:0.00} music {8:0.00}\namb now: calm {9:0.00} birds {10:0.00} crickets {11:0.00} rain {12:0.00} wind {13:0.00} flies {19:0.00} sand-gust rate {20:0.00} (gusts {21}, next in {22:0}s)\nbarren wind (#520): bed {23:0.00} {24}\nplayed {14} (muted {15}, dropped {16}) · buzzes {17} · last {18}",
                s.sound ? "on" : "OFF", s.deviceSilent ? " (phone silent)" : "", s.sfx, s.ambience, s.music, a.ducker.Gain,
                a.Gain(SoundBus.Care), a.Gain(SoundBus.Ambience), a.Gain(SoundBus.Music),
                a.fader.Level(0), a.fader.Level(1), a.fader.Level(2), a.fader.Level(3), a.fader.Level(4),
                a.PlayedCount, a.MutedCount, a.DroppedCount, a.HapticsFired, a.LastPlayed, a.fader.Level(5), a.fader.Level(a.hissLayer), a.SandGustsPlayed, a.sandGusts.SecondsToNext, a.fader.Level(a.barrenLayer), a.BarrenWindStatus);
        }

        public static string DebugPlay(string cue)
        {
            var a = Instance;
            if (a == null) return "no AudioDirector";
            bool ok = a.PlayNow(cue);
            return ok ? $"played {cue}" : $"{cue} dropped (cooldown/voices) or unknown";
        }

        /// <summary>Cycles a layer: follow the box → on → off.</summary>
        public static string DebugCycleLayer(int i)
        {
            var a = Instance;
            if (a == null) return "no AudioDirector";
            a.LayerForce[i] = (a.LayerForce[i] + 1) % 3;
            return $"{AmbienceLevels.CueIds[i]}: {LayerForceName(a.LayerForce[i])}";
        }

        public static string LayerForceName(int f) => f == 1 ? "on" : f == 2 ? "off" : "auto";

        public static string DebugCheckClips()
        {
            var a = Instance;
            if (a == null) return "no AudioDirector";
            var m = a.CheckClips();
            return m.Count == 0 ? $"all {CueLibrary.All.Count} cues' clips load" : "missing: " + string.Join(", ", m);
        }

        public static string DebugBuzz(HapticKind k)
        {
            var a = Instance;
            if (a == null) return "no AudioDirector";
            int before = a.HapticsFired;
            a.Buzz(k);
            return a.HapticsFired > before ? $"buzz {k}" : $"buzz {k} not sent (haptics {(GameSettings.Haptics ? "on" : "off")}, gap)";
        }
    }
}
