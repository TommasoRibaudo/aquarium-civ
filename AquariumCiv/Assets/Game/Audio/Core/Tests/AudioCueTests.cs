using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.View.Moments;
using NUnit.Framework;

namespace AquariumCiv.Audio.Tests
{
    /// <summary>#96: the pure sound model (cues, gate, mix and duck, ambience, the moment timeline, haptics). Runs in
    /// Unity and in Tools/SimTests (dotnet test).</summary>
    public class AudioCueTests
    {
        // ---------- the library ----------

        [Test]
        public void EveryCueHasClipsAndSaneNumbers()
        {
            Assert.That(CueLibrary.All.Count, Is.GreaterThan(30));
            foreach (var c in CueLibrary.All.Values)
            {
                Assert.That(c.clips, Is.Not.Empty, c.id);
                Assert.That(c.volume, Is.InRange(0.05f, 1f), c.id);
                Assert.That(c.maxVoices, Is.GreaterThanOrEqualTo(1), c.id);
                Assert.That(c.pitchJitter, Is.InRange(0f, 3f), c.id);
                if (c.bus == SoundBus.Ui) Assert.That(c.volume, Is.LessThanOrEqualTo(0.6f), $"{c.id}: UI stays under the world");
                if (c.bus == SoundBus.Ambience && c.id != CueLibrary.LooseStone) Assert.That(c.loop, Is.True, c.id); // the loose stone is the barren bed's one-shot (#280)
            }
        }

        [Test]
        public void EveryClipFileIsInTheProject()
        {
            string root = ResourcesDir();
            if (root == null) Assert.Inconclusive("Assets/Audio/Resources not found from here");
            foreach (var c in CueLibrary.All.Values)
                foreach (var clip in c.clips)
                {
                    if (clip.StartsWith("proc:")) continue;
                    bool found = new[] { ".ogg", ".wav", ".mp3" }.Any(ext => File.Exists(Path.Combine(root, clip + ext)));
                    Assert.That(found, Is.True, $"{c.id}: {clip} missing under {root}");
                }
        }

        [Test]
        public void EveryMomentAudioIdIsMapped()
        {
            foreach (var def0 in new[] { MomentLibrary.For(Era.Village), MomentLibrary.For(Era.Town), MomentLibrary.LastMoment() })
            {
                var def = def0;
                foreach (var b in def.beats)
                {
                    if (string.IsNullOrEmpty(b.audio)) continue;
                    Assert.That(MomentCues.AudioIds.ContainsKey(b.audio), Is.True, $"{def.id}/{b.id}: '{b.audio}'");
                    foreach (var (cue, _) in MomentCues.AudioIds[b.audio]) Assert.That(CueLibrary.Get(cue), Is.Not.Null, cue);
                }
            }
        }

        [Test]
        public void GesturesMapToCues()
        {
            Assert.That(CueLibrary.ForGesture(KeeperGesture.FullClean), Is.EqualTo(CueLibrary.FullClean));
            Assert.That(CueLibrary.ForGesture(KeeperGesture.FlickTrash), Is.EqualTo(CueLibrary.MessFlick));
            Assert.That(CueLibrary.ForGesture(KeeperGesture.Glance), Is.Null);
            foreach (KeeperGesture g in Enum.GetValues(typeof(KeeperGesture)))
            {
                var id = CueLibrary.ForGesture(g);
                if (id != null) Assert.That(CueLibrary.Get(id), Is.Not.Null, g.ToString());
            }
        }

        // ---------- the gate ----------

        static CueDef Test(string id, int voices = 2, float cooldown = 0f, bool steal = false, int prio = 50, float len = 1f, params string[] clips)
            => new CueDef(id, SoundBus.World, 0.5f, clips.Length > 0 ? clips : new[] { "a" }) { maxVoices = voices, cooldown = cooldown, steal = steal, priority = prio, length = len };

        static CueGate Gate(params CueDef[] cues)
        {
            var d = cues.ToDictionary(c => c.id);
            return new CueGate(7, id => d.TryGetValue(id, out var c) ? c : null);
        }

        [Test]
        public void UnknownCueDoesNotPlay()
        {
            Assert.That(new CueGate().TryPlay("nope", 0f, out _), Is.False);
        }

        [Test]
        public void CooldownDropsRepeats()
        {
            var g = Gate(Test("t", voices: 5, cooldown: 0.2f));
            Assert.That(g.TryPlay("t", 0f, out _), Is.True);
            Assert.That(g.TryPlay("t", 0.1f, out _), Is.False);
            Assert.That(g.TryPlay("t", 0.25f, out _), Is.True);
        }

        [Test]
        public void VoiceLimitDropsOrSteals()
        {
            var g = Gate(Test("drop", voices: 2), Test("steal", voices: 1, steal: true));
            Assert.That(g.TryPlay("drop", 0f, out _), Is.True);
            Assert.That(g.TryPlay("drop", 0.1f, out _), Is.True);
            Assert.That(g.TryPlay("drop", 0.2f, out _), Is.False, "third voice dropped");
            Assert.That(g.TryPlay("drop", 1.05f, out _), Is.True, "the first has ended");

            Assert.That(g.TryPlay("steal", 0f, out var first), Is.True);
            Assert.That(g.TryPlay("steal", 0.1f, out var second), Is.True);
            Assert.That(second.stolenVoice, Is.EqualTo(first.voice));
            Assert.That(g.Active(0.2f, "steal"), Is.EqualTo(1));
        }

        [Test]
        public void FullMixGivesWayByPriority()
        {
            var cues = Enumerable.Range(0, CueGate.MaxTotalVoices).Select(i => Test("low" + i, prio: 10)).ToList();
            cues.Add(Test("high", prio: 90));
            cues.Add(Test("lower", prio: 5));
            var g = Gate(cues.ToArray());
            for (int i = 0; i < CueGate.MaxTotalVoices; i++) Assert.That(g.TryPlay("low" + i, 0f, out _), Is.True);
            Assert.That(g.TryPlay("lower", 0.1f, out _), Is.False, "lower priority than everything sounding");
            Assert.That(g.TryPlay("high", 0.1f, out var p), Is.True);
            Assert.That(p.stolenVoice, Is.GreaterThan(0));
            Assert.That(g.Active(0.1f), Is.EqualTo(CueGate.MaxTotalVoices));
        }

        [Test]
        public void NeverTheSameClipTwiceInARow()
        {
            var g = Gate(Test("c", voices: 99, len: 0.01f, clips: new[] { "x", "y", "z" }));
            string last = null;
            for (int i = 0; i < 200; i++)
            {
                Assert.That(g.TryPlay("c", i, out var p), Is.True);
                Assert.That(p.clip, Is.Not.EqualTo(last));
                last = p.clip;
            }
        }

        [Test]
        public void JitterStaysInRangeAndSemitonesShiftPitch()
        {
            var c = Test("j", voices: 99, len: 0.01f);
            c.pitchJitter = 1f; c.volumeJitter = 0.1f;
            var g = Gate(c);
            float lo = Pitch.FromSemitones(-1f) - 1e-4f, hi = Pitch.FromSemitones(1f) + 1e-4f;
            for (int i = 0; i < 100; i++)
            {
                g.TryPlay("j", i, out var p);
                Assert.That(p.pitch, Is.InRange(lo, hi));
                Assert.That(p.volume, Is.InRange(0.45f - 1e-4f, 0.55f + 1e-4f));
            }
            c.pitchJitter = 0f;
            g.TryPlay("j", 500f, out var up);
            Assert.That(g.TryPlay("j", 501f, out up, semitones: 12f), Is.True);
            Assert.That(up.pitch, Is.EqualTo(2f).Within(1e-4f));
        }

        [Test]
        public void LoopHoldsItsVoiceUntilStopped()
        {
            var g = new CueGate();
            Assert.That(g.TryPlay(CueLibrary.WipeRub, 0f, out var rub), Is.True);
            Assert.That(g.TryPlay(CueLibrary.WipeRub, 100f, out _), Is.False, "one rub at a time, however long");
            g.Stop(rub.voice);
            Assert.That(g.TryPlay(CueLibrary.WipeRub, 100f, out _), Is.True);
        }

        [Test]
        public void TheChordDucksAndTheTapDoesNot()
        {
            var g = new CueGate();
            g.TryPlay(CueLibrary.UiTap, 0f, out _);
            Assert.That(g.AnyDucking(0.01f), Is.False);
            g.TryPlay(CueLibrary.Chord, 0f, out var chord);
            Assert.That(g.AnyDucking(0.5f), Is.True);
            Assert.That(chord.haptic, Is.EqualTo(HapticKind.Success));
            Assert.That(g.AnyDucking(10f), Is.False);
        }

        // ---------- #447: the wolves', the dogs' and the ravens' voices ----------

        [Test]
        public void WildVoicesArePresentOnTheWorldBusAndNeverJumpScareLoud()
        {
            Assert.That(CueLibrary.WildVoices.Length, Is.EqualTo(8));
            foreach (var id in CueLibrary.WildVoices)
            {
                var c = CueLibrary.Get(id);
                Assert.That(c, Is.Not.Null, id);
                Assert.That(c.bus, Is.EqualTo(SoundBus.World), id + ": a voice in the box, not UI or a moment");
                Assert.That(c.volume, Is.LessThanOrEqualTo(CueLibrary.WildMaxVolume), id + ": never at a jump scare's volume");
                Assert.That(c.volume * (1f + c.volumeJitter), Is.LessThanOrEqualTo(CueLibrary.WildMaxVolume * 1.1f), id + ": jitter included");
                Assert.That(c.ducksMusic, Is.False, id + ": the wild voices don't duck the music");
                Assert.That(c.haptic, Is.EqualTo(HapticKind.None), id + ": no buzz");
                Assert.That(c.loop, Is.False, id);
                Assert.That(c.cooldown, Is.GreaterThan(0f), id + ": a scene can't machine-gun it");
                foreach (var clip in c.clips) Assert.That(clip, Does.StartWith("Sfx/Eco/"), id + ": a recording (assets-log 2026-12-01)");
            }
            // the guard bark is the sharper one: a touch louder and above the dog's everyday bark in the mix
            Assert.That(CueLibrary.Get(CueLibrary.GuardBark).volume, Is.GreaterThan(CueLibrary.Get(CueLibrary.DogBark).volume));
            Assert.That(CueLibrary.Get(CueLibrary.GuardBark).priority, Is.GreaterThan(CueLibrary.Get(CueLibrary.DogBark).priority));
            // the child's howl is small: quieter than the wolves'
            Assert.That(CueLibrary.Get(CueLibrary.ChildHowl).volume, Is.LessThan(CueLibrary.Get(CueLibrary.WolfHowlSolo).volume));
            Assert.That(CueLibrary.Get(CueLibrary.RavenCall).clips.Count, Is.EqualTo(2), "two takes, never the same twice in a row");
        }

        [Test]
        public void TheHowlsDipTheAmbienceTheBarksDoNot()
        {
            foreach (var id in new[] { CueLibrary.WolfHowl, CueLibrary.WolfHowlSolo, CueLibrary.ChildHowl })
                Assert.That(CueLibrary.Get(id).ducksAmbience, Is.True, id);
            foreach (var id in new[] { CueLibrary.DogBark, CueLibrary.GuardBark, CueLibrary.PupYips, CueLibrary.PupWhine, CueLibrary.RavenCall, CueLibrary.Cheer })
                Assert.That(CueLibrary.Get(id).ducksAmbience, Is.False, id);
            var g = new CueGate();
            g.TryPlay(CueLibrary.DogBark, 0f, out _);
            Assert.That(g.AnyAmbienceDucking(0.1f), Is.False);
            g.TryPlay(CueLibrary.WolfHowlSolo, 0f, out _);
            Assert.That(g.AnyAmbienceDucking(3f), Is.True, "while the howl sounds");
            Assert.That(g.AnyDucking(3f), Is.False, "the music is left alone");
            Assert.That(g.AnyAmbienceDucking(8f), Is.False, "gone after it");
        }

        [Test]
        public void AHowlDipsTheAmbienceALittleAtDuskOnly()
        {
            var d = new HowlDip();
            for (int i = 0; i < 20; i++) d.Tick(0.1f, true, 12f);
            Assert.That(d.Gain, Is.EqualTo(1f), "midday: no dip");
            for (int i = 0; i < 20; i++) d.Tick(0.1f, true, 19f);
            Assert.That(d.Gain, Is.EqualTo(HowlDip.DipGain).Within(1e-4f), "dusk: down within 2 s");
            Assert.That(HowlDip.DipGain, Is.InRange(0.6f, 0.85f), "a little (about -1.5 to -4.5 dB), not a hush");
            d.Tick(0.5f, false, 19f);
            Assert.That(d.Gain, Is.GreaterThan(HowlDip.DipGain).And.LessThan(1f), "eases back, no cut");
            for (int i = 0; i < 40; i++) d.Tick(0.1f, false, 19f);
            Assert.That(d.Gain, Is.EqualTo(1f));
            Assert.That(HowlDip.IsDusk(18.5f) && HowlDip.IsDusk(21f) && !HowlDip.IsDusk(17f) && !HowlDip.IsDusk(23f), Is.True);
            // with the bus: the ambience goes down a little, the music not at all
            var s = AudioSettings.Default;
            Assert.That(MixLevels.Bus(SoundBus.Ambience, s) * HowlDip.DipGain, Is.GreaterThan(0.5f * MixLevels.Bus(SoundBus.Ambience, s)));
        }

        [Test]
        public void TheFarWoodIsQuieterNeverLouderNeverGone()
        {
            Assert.That(MixLevels.Distance(0f), Is.EqualTo(1f));
            Assert.That(MixLevels.Distance(MixLevels.NearDistance), Is.EqualTo(1f));
            Assert.That(MixLevels.Distance(MixLevels.FarDistance), Is.EqualTo(MixLevels.FarGain).Within(1e-4f));
            Assert.That(MixLevels.Distance(50f), Is.EqualTo(MixLevels.FarGain).Within(1e-4f), "never gone");
            Assert.That(MixLevels.Distance(float.NaN), Is.EqualTo(1f));
            float prev = 1f;
            for (float d = 0f; d < 7f; d += 0.1f)
            {
                float g = MixLevels.Distance(d);
                Assert.That(g, Is.LessThanOrEqualTo(prev + 1e-6f), "falls with distance at " + d);
                Assert.That(g, Is.InRange(MixLevels.FarGain - 1e-4f, 1f));
                prev = g;
            }
            Assert.That(MixLevels.Distance(3f), Is.LessThan(0.8f), "the far wood (3 u off) is clearly quieter");
        }

#if UNITY_2017_1_OR_NEWER // needs UnityEngine.AudioClip data: Unity only, not Tools/SimTests
        [Test]
        public void WildVoiceFilesSitAtTheHowlsLoudness()
        {
            // #447: every file normalised to the #425 howl's active level (about -18 dB RMS over its loud part), peaks well under full scale
            float refRms = ActiveRmsDb("Sfx/Eco/wolf_howl", out _);
            foreach (var id in CueLibrary.WildVoices)
                foreach (var clip in CueLibrary.Get(id).clips)
                {
                    float rms = ActiveRmsDb(clip, out float peak);
                    Assert.That(peak, Is.LessThan(-3f), clip + ": peak dBFS");
                    Assert.That(rms, Is.InRange(refRms - 8f, refRms + 1.5f), clip + ": active level against the howl's");
                }
        }

        static float ActiveRmsDb(string path, out float peakDb)
        {
            var c = UnityEngine.Resources.Load<UnityEngine.AudioClip>(path);
            Assert.IsNotNull(c, path);
            c.LoadAudioData();
            if (c.loadState != UnityEngine.AudioDataLoadState.Loaded) Assert.Inconclusive(path + ": audio data not loaded in this run (" + c.loadState + ")");
            var data = new float[c.samples * c.channels];
            Assert.IsTrue(c.GetData(data, 0), path + ": GetData");
            int hop = c.frequency / 20; var frames = new List<double>(); double peak = 0;
            for (int i = 0; i + hop <= data.Length; i += hop)
            {
                double sum = 0; for (int j = i; j < i + hop; j++) { sum += data[j] * data[j]; peak = Math.Max(peak, Math.Abs(data[j])); }
                frames.Add(Math.Sqrt(sum / hop));
            }
            double max = frames.Max(), keepSum = 0; int n = 0;
            foreach (var f in frames) if (20 * Math.Log10(f + 1e-12) > 20 * Math.Log10(max) - 20) { keepSum += f * f; n++; }
            peakDb = (float)(20 * Math.Log10(peak + 1e-12));
            return (float)(20 * Math.Log10(Math.Sqrt(keepSum / Math.Max(1, n)) + 1e-12));
        }
#endif

        // ---------- mix and duck ----------

        [Test]
        public void SettingsDriveTheBuses()
        {
            var s = AudioSettings.Default;
            Assert.That(MixLevels.Bus(SoundBus.Ui, s), Is.EqualTo(1f));
            Assert.That(MixLevels.Bus(SoundBus.Music, s), Is.EqualTo(0.6f).Within(1e-5f));
            s.deviceSilent = true; // a phone on silent: no sound at all (the user's call, 2026-10-30)
            foreach (SoundBus b in Enum.GetValues(typeof(SoundBus))) Assert.That(MixLevels.Bus(b, s), Is.EqualTo(0f), "silent: " + b);
            s.deviceSilent = false;
            s.sound = false;
            foreach (SoundBus b in Enum.GetValues(typeof(SoundBus))) Assert.That(MixLevels.Bus(b, s), Is.EqualTo(0f), b.ToString());
            Assert.That(MixLevels.Decibels(1f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(MixLevels.Decibels(0.5f), Is.EqualTo(-6.02f).Within(0.01f));
            Assert.That(MixLevels.Decibels(0f), Is.EqualTo(-80f));
        }

        [Test]
        public void MusicDucksFastUnderACueAndComesBackSlowly()
        {
            var d = new Ducker();
            for (int i = 0; i < 10; i++) d.Tick(0.05f, true, false); // 0.5 s > Attack
            Assert.That(d.Gain, Is.EqualTo(Ducker.DuckedGain).Within(1e-4f));
            d.Tick(0.3f, false, false);
            Assert.That(d.Gain, Is.EqualTo(Ducker.DuckedGain).Within(1e-4f), "holds a little after the cue");
            for (int i = 0; i < 10; i++) d.Tick(0.1f, false, false);
            Assert.That(d.Gain, Is.GreaterThan(Ducker.DuckedGain).And.LessThan(1f), "rising, not back yet");
            for (int i = 0; i < 40; i++) d.Tick(0.1f, false, false);
            Assert.That(d.Gain, Is.EqualTo(1f));
        }

        [Test]
        public void AMomentTakesTheMusicNearlyAway()
        {
            var d = new Ducker();
            for (int i = 0; i < 20; i++) d.Tick(0.1f, false, true);
            Assert.That(d.Gain, Is.EqualTo(Ducker.MomentGain).Within(1e-4f));
            var s = AudioSettings.Default;
            Assert.That(MixLevels.Bus(SoundBus.Ambience, s, d.Gain), Is.GreaterThan(MixLevels.Bus(SoundBus.Music, s, d.Gain)));
        }

        // ---------- ambience ----------

        static AmbienceInput At(float hour, Weather w = Weather.Clear, Season s = Season.Summer, float mess = 0f, Era era = Era.Camp)
            => new() { hour = hour, weather = w, season = s, mess01 = mess, era = era };

        [Test]
        public void BirdsByDayCricketsByNight()
        {
            var noon = Ambience.Targets(At(10f));
            Assert.That(noon.birds, Is.GreaterThan(0.4f));
            Assert.That(noon.crickets, Is.EqualTo(0f));
            var night = Ambience.Targets(At(23f));
            Assert.That(night.birds, Is.EqualTo(0f));
            Assert.That(night.crickets, Is.GreaterThan(0.9f));
            Assert.That(night.calm, Is.GreaterThan(noon.calm));
            var dawn = Ambience.Targets(At(6f));
            Assert.That(dawn.birds, Is.GreaterThanOrEqualTo(noon.birds), "the dawn chorus");
            var dusk = Ambience.Targets(At(19.5f));
            Assert.That(dusk.birds, Is.GreaterThan(0f));
            Assert.That(dusk.crickets, Is.GreaterThan(0f), "they overlap at dusk");
            Assert.That(Ambience.Targets(At(25f)).crickets, Is.EqualTo(Ambience.Targets(At(1f)).crickets), "wraps at 24");
        }

        [Test]
        public void WeatherSeasonMessAndEraShapeTheLayers()
        {
            var storm = Ambience.Targets(At(10f, Weather.Storm));
            Assert.That(storm.rain, Is.EqualTo(1f));
            Assert.That(storm.wind, Is.GreaterThan(0.5f));
            Assert.That(storm.birds, Is.EqualTo(0f));
            Assert.That(Ambience.Targets(At(10f, Weather.KeeperRain)).rain, Is.GreaterThan(0f));
            Assert.That(Ambience.Targets(At(10f)).rain, Is.EqualTo(0f));
            Assert.That(Ambience.Targets(At(23f, s: Season.Winter)).crickets, Is.EqualTo(0f));
            Assert.That(Ambience.Targets(At(10f, mess: 1f)).birds, Is.LessThan(Ambience.Targets(At(10f)).birds));
            Assert.That(Ambience.Targets(At(10f, era: Era.Town)).birds, Is.LessThan(Ambience.Targets(At(10f)).birds));
            var m = At(10f); m.inMoment = true;
            Assert.That(Ambience.Targets(m).birds, Is.LessThan(Ambience.Targets(At(10f)).birds));
        }

        [Test]
        public void FliesRiseWithMessAndAreGoneWhenClean()
        {
            Assert.That(Ambience.Targets(At(10f, mess: 0f)).flies, Is.EqualTo(0f), "a clean box: no flies");
            Assert.That(Ambience.Targets(At(10f, mess: Ambience.FliesFrom)).flies, Is.EqualTo(0f), "a little mess: still none");
            float some = Ambience.Targets(At(10f, mess: 0.4f)).flies, lots = Ambience.Targets(At(10f, mess: 1f)).flies;
            Assert.That(some, Is.GreaterThan(0f));
            Assert.That(lots, Is.GreaterThan(some), "more mess, more flies");
            Assert.That(Ambience.Flies(1f), Is.EqualTo(1f).Within(1e-4f), "full at the worst mess");
            for (float m = 0f; m < 1f; m += 0.05f) Assert.That(Ambience.Flies(m + 0.05f), Is.GreaterThanOrEqualTo(Ambience.Flies(m)), "never falls as mess grows");
            Assert.That(Ambience.Targets(At(23f, mess: 1f)).flies, Is.LessThan(lots), "quieter at night");
            var m2 = At(10f, mess: 1f); m2.inMoment = true;
            Assert.That(Ambience.Targets(m2).flies, Is.LessThan(lots), "the moment carries");
            var c = CueLibrary.Get(CueLibrary.AmbFlies);
            Assert.That(c.loop && c.bus == SoundBus.Ambience, Is.True);
            Assert.That(c.volume, Is.LessThanOrEqualTo(0.25f), "subtle even at full");
            Assert.That(AmbienceLevels.CueIds, Does.Contain(CueLibrary.AmbFlies));
            Assert.That(AmbienceLevels.CueIds.Length, Is.EqualTo(AmbienceLevels.Count));
        }

        static AmbienceInput Eco(float hour, float bare, bool green = false, bool birds = false, bool water = false)
        {
            var a = At(hour); a.eco = true; a.bare01 = bare; a.ecoGreen = green; a.ecoBirds = birds; a.ecoWater = water;
            return a;
        }

        [Test]
        public void LivingLand_FliesFollowTheGlassOnly_WeedsNeverBuzz()
        {
            // #685: the playtester's "odd sound" was the fly buzz kept on by weeds (and the vine) on a green, clean-glassed land.
            var weedy = Eco(10f, 0.1f, green: true, birds: true); weedy.mess01 = 1f / 3f; weedy.grime01 = 0f; // weeds at the most, glass clean
            Assert.That(Ambience.Targets(weedy).flies, Is.EqualTo(0f), "a living land with weeds and clean glass: no flies");
            Assert.That(Ambience.Targets(weedy).birds, Is.LessThan(Ambience.Targets(Eco(10f, 0.1f, green: true, birds: true)).birds), "the weeds still thin the birds a little");
            var grimy = weedy; grimy.grime01 = 1f; grimy.mess01 = 1f;
            float full = Ambience.Targets(grimy).flies;
            Assert.That(full, Is.GreaterThan(0f), "dirty glass still brings the flies");
            var glassOnly = weedy; glassOnly.grime01 = 1f; glassOnly.mess01 = Ambience.GlassShare;
            Assert.That(Ambience.Targets(glassOnly).flies, Is.EqualTo(full).Within(1e-5f), "the weeds add nothing to the flies");
            var plain = At(10f, mess: Ambience.GlassShare);
            Assert.That(full, Is.EqualTo(Ambience.Targets(plain).flies).Within(1e-5f), "dirty glass buzzes as loud as on a plain box");
            for (float g = 0f; g < 1f; g += 0.05f)
            {
                var lo = weedy; lo.grime01 = g; var hi = weedy; hi.grime01 = g + 0.05f;
                Assert.That(Ambience.Targets(hi).flies, Is.GreaterThanOrEqualTo(Ambience.Targets(lo).flies), "never falls as grime grows");
            }
            Assert.That(Ambience.Targets(At(10f, mess: 0.5f)).flies, Is.GreaterThan(0f), "a plain box (no living land) keeps the slice's rule: mess brings flies");
        }

        [Test]
        public void BarrenBedFadesAsTheLandGreens()
        {
            Assert.That(Ambience.Targets(At(10f)).barren, Is.EqualTo(0f), "the slice (no living land): no barren bed");
            Assert.That(Ambience.Targets(At(23f)).frogs, Is.EqualTo(0f), "... and no frogs");
            var dead = Ambience.Targets(Eco(10f, 1f));
            Assert.That(dead.barren, Is.GreaterThan(0.9f), "a dead box: the barren bed full");
            Assert.That(dead.birds, Is.EqualTo(0f), "no birds before the first bird");
            Assert.That(dead.crickets, Is.EqualTo(0f), "no crickets before the first green");
            Assert.That(Ambience.Targets(Eco(23f, 1f)).crickets, Is.EqualTo(0f), "not even at night");
            Assert.That(dead.calm, Is.LessThan(Ambience.Targets(At(10f)).calm), "the dry wind carries the room");
            float prev = 2f;
            for (float b = 1f; b >= 0f; b -= 0.05f)
            {
                float v = Ambience.Targets(Eco(10f, b, true)).barren;
                Assert.That(v, Is.LessThanOrEqualTo(prev + 1e-5f), "it only fades as the bare share falls");
                prev = v;
            }
            Assert.That(Ambience.Targets(Eco(10f, Ambience.BarrenGoneBelow)).barren, Is.EqualTo(0f), "gone below the threshold");
            Assert.That(Ambience.Targets(Eco(23f, 1f)).barren, Is.LessThan(dead.barren), "quieter at night");
        }

        [Test]
        public void LifeSoundsComeAsTheLandEarnsThem()
        {
            var green = Ambience.Targets(Eco(10f, 0.9f, green: true));
            Assert.That(green.crickets, Is.GreaterThan(0f), "the first green brings a chirr by day");
            Assert.That(Ambience.Targets(Eco(23f, 0.9f, green: true)).crickets, Is.GreaterThan(0.9f), "and the night's crickets");
            Assert.That(green.birds, Is.EqualTo(0f), "still no birds");
            var birds = Ambience.Targets(Eco(10f, 0.5f, true, true));
            Assert.That(birds.birds, Is.GreaterThan(0f), "the first bird: birdsong");
            Assert.That(birds.crickets, Is.EqualTo(0f), "the birds take the day");
            Assert.That(Ambience.Targets(Eco(10f, 0.2f, true, true)).birds, Is.GreaterThan(birds.birds), "more birds as it greens");
            Assert.That(birds.frogs, Is.EqualTo(0f), "no frogs before the water");
            var pond = Ambience.Targets(Eco(23f, 0.2f, true, true, true));
            Assert.That(pond.frogs, Is.GreaterThan(0.5f), "frogs at the pond at night");
            Assert.That(Ambience.Targets(Eco(10f, 0.2f, true, true, true)).frogs, Is.LessThan(pond.frogs), "fewer by day");
            var winter = Eco(23f, 0.2f, true, true, true); winter.season = Season.Winter;
            Assert.That(Ambience.Targets(winter).frogs, Is.EqualTo(0f), "frogs sleep in winter");
            Assert.That(AmbienceLevels.CueIds, Does.Contain(CueLibrary.AmbBarren).And.Contain(CueLibrary.AmbFrogs));
            Assert.That(CueLibrary.Get(CueLibrary.AmbBarren).loop, Is.True);
        }

        [Test]
        public void BarrenLayersFollowTheBareShareAndNeverReturn()
        {
            var latch = new BareLatch();
            float prevWind = 2f, prevHiss = 2f;
            foreach (float b in new[] { 1f, 0.8f, 0.5f, 0.3f, 0.16f, 0.1f, 0.4f, 0.9f, 0.05f })
            {
                float low = latch.Update(b);
                var l = Ambience.Targets(Eco(10f, low, true));
                Assert.That(l.barren, Is.LessThanOrEqualTo(prevWind + 1e-5f), "wind only falls (bare " + b + ")");
                Assert.That(l.sandHiss, Is.LessThanOrEqualTo(prevHiss + 1e-5f), "the sand's hiss only falls");
                prevWind = l.barren; prevHiss = l.sandHiss;
                if (low < Ambience.BarrenGoneBelow) { Assert.AreEqual(0f, l.barren); Assert.AreEqual(0f, l.sandHiss); }
            }
            Assert.AreEqual(0.05f, latch.Low, 1e-6f, "the latch keeps the lowest");
            Assert.AreEqual(0f, Ambience.Targets(Eco(10f, latch.Update(1f), true)).barren, "a bare reading later does not bring the bed back");
            Assert.That(Ambience.Targets(Eco(10f, 1f)).sandHiss, Is.GreaterThan(0.4f), "gusts at their fullest on a dead box");
            Assert.AreEqual(0f, Ambience.Targets(At(10f)).sandHiss, "none in the old slice");
        }

        [Test]
        public void TheSoilTrickleFollowsTheWaterTable()
        {
            float prev = -1f, prevDrips = -1f;
            for (float w = 0f; w <= 1.0001f; w += 0.1f)
            {
                var a = Eco(10f, 0.5f, true); a.water01 = w;
                var l = Ambience.Targets(a);
                Assert.That(l.trickle, Is.GreaterThanOrEqualTo(prev - 1e-5f), "rises with the table");
                Assert.That(l.drips, Is.GreaterThanOrEqualTo(prevDrips - 1e-5f));
                prev = l.trickle; prevDrips = l.drips;
            }
            var dry = Eco(10f, 0.5f, true); Assert.AreEqual(0f, Ambience.Targets(dry).trickle, "nothing below the table's start");
            var full = Eco(10f, 0.5f, true); full.water01 = 1f;
            Assert.That(Ambience.Targets(full).trickle, Is.GreaterThan(0.9f));
            var off = full; off.eco = false; Assert.AreEqual(0f, Ambience.Targets(off).trickle, "not in the old slice");
            full.water01 = 0.2f; Assert.AreEqual(0f, Ambience.Targets(full).drips, "the drips wait for a well-fed table");
        }

        [Test]
        public void FrogsOnlyWithWaterAndTheBoxGetsLouderAsItGreens()
        {
            Assert.AreEqual(0f, Ambience.Targets(Eco(23f, 0.3f, true, true, false)).frogs, "no pond, no frogs");
            Assert.That(Ambience.Targets(Eco(23f, 0.3f, true, true, true)).frogs, Is.GreaterThan(0f));
            Assert.That(Ambience.Targets(Eco(23f, 0.1f, true, true, true)).frogs, Is.GreaterThanOrEqualTo(Ambience.Targets(Eco(23f, 0.9f, true, true, true)).frogs), "more frogs on a greener box");
            Assert.That(Ambience.Targets(Eco(23f, 0.1f, true)).crickets, Is.GreaterThan(Ambience.Targets(Eco(23f, 0.95f, true)).crickets), "fuller crickets on a greener box");
        }

        // File RMS in dBFS (ffmpeg volumedetect, #280), in AmbienceLevels order.
        static readonly float[] FileRmsDb = { -34.8f, -28.8f, -33.8f, float.NaN, -34.8f, float.NaN, -26.2f, -26.2f, -30.1f, -32.2f, -30.1f };

        [Test]
        public void LogTheLayerLevelsForThreeBoxes()
        {
            var boxes = new (string name, AmbienceInput a)[]
            {
                ("barren day", Eco(10f, 1f)),
                ("half green day", WithWater(Eco(10f, 0.5f, true, true), 0.3f)),
                ("pond night", WithWater(Eco(23f, 0.2f, true, true, true), 0.8f)),
            };
            foreach (var (name, a) in boxes)
            {
                var l = Ambience.Targets(a); var sb = new System.Text.StringBuilder("[sound levels] " + name + ":");
                double power = 0;
                for (int i = 0; i < AmbienceLevels.Count; i++)
                {
                    if (float.IsNaN(FileRmsDb[i]) || l[i] <= 0.001f) continue;
                    double db = FileRmsDb[i] + 20 * System.Math.Log10(l[i] * CueLibrary.Get(AmbienceLevels.CueIds[i]).volume);
                    power += System.Math.Pow(10, db / 10);
                    sb.Append($" {AmbienceLevels.CueIds[i].Substring(4)} {db:0.0}");
                }
                sb.Append($" | sum {10 * System.Math.Log10(power + 1e-12):0.0} dB");
                UnityEngine.Debug.Log(sb.ToString());
            }
        }

        static AmbienceInput WithWater(AmbienceInput a, float w) { a.water01 = w; return a; }

#if UNITY_2017_1_OR_NEWER // needs UnityEngine.Resources: Unity only, not Tools/SimTests
        [Test]
        public void EveryAmbienceAndLandClipLoads()
        {
            foreach (var kv in CueLibrary.All)
                foreach (var c in kv.Value.clips)
                    if (!c.StartsWith("proc:")) Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.AudioClip>(c), kv.Key + " -> " + c);
            Assert.IsNotNull(UnityEngine.Resources.Load<UnityEngine.AudioClip>("Ambience/mist_spray_loop"));
            Assert.That(CueLibrary.Get(CueLibrary.LooseStone).clips.Count, Is.EqualTo(3));
        }
#endif

        [Test]
        public void FaderFadesNotCuts()
        {
            var f = new AmbienceFader();
            var target = new AmbienceLevels { rain = 1f };
            f.Tick(1f, target);
            Assert.That(f.Level(3), Is.EqualTo(1f / AmbienceFader.FadeSeconds).Within(1e-4f));
            for (int i = 0; i < 10; i++) f.Tick(1f, target);
            Assert.That(f.Level(3), Is.EqualTo(1f));
            Assert.That(f.Audible(1), Is.False);
            f.Snap(new AmbienceLevels { birds = 0.5f });
            Assert.That(f.Level(1), Is.EqualTo(0.5f));
            Assert.That(f.Level(3), Is.EqualTo(0f));
        }

        // ---------- the moment timeline ----------

        static RebuildWave Wave(int lots, float start, float duration) =>
            new(Enumerable.Range(1, lots).Select(i => (i, new MVec3(i * 0.3f, 0f, 0f))), MVec3.Zero, start, duration);

        [Test]
        public void CampToVillageTimeline()
        {
            var def = MomentLibrary.CampToVillage();
            var ctx = new MomentContext { leaderPresent = true, firstMoment = false };
            var waveBeat = def.beats.First(b => b.Has(BeatAction.RebuildWave));
            int wi = def.beats.IndexOf(waveBeat);
            var wave = Wave(6, waveBeat.start, def.beats[wi + 1].start - waveBeat.start);
            var cues = new MomentCues(def, ctx, wave);

            Assert.That(cues.Unknown, Is.Empty);
            var e = cues.Entries;
            Assert.That(e[0].cue, Is.EqualTo(CueLibrary.Flute));
            Assert.That(e[0].time, Is.EqualTo(0f));
            Assert.That(e.Count(x => x.beat == "elder"), Is.EqualTo(0), "the leader is there: the elder's beat doesn't play");
            Assert.That(e.Count(x => x.beat == "chief" && x.cue == CueLibrary.Drum), Is.EqualTo(2));

            var knocks = e.Where(x => x.cue == CueLibrary.Knock).ToList();
            Assert.That(knocks.Count, Is.EqualTo(6));
            Assert.That(knocks.All(k => k.tick), Is.True, "a light tick per lot");
            for (int i = 1; i < knocks.Count; i++)
            {
                Assert.That(knocks[i].time, Is.GreaterThan(knocks[i - 1].time));
                Assert.That(knocks[i].semitones, Is.GreaterThan(knocks[i - 1].semitones), "a rising scale");
            }
            var cheer = def.beats.First(b => b.Has(BeatAction.Cheer));
            Assert.That(e.Any(x => x.cue == CueLibrary.Chord && x.time == cheer.start), Is.True);
            for (int i = 1; i < e.Count; i++) Assert.That(e[i].time, Is.GreaterThanOrEqualTo(e[i - 1].time), "sorted");
        }

        [Test]
        public void VillageToTownUsesHammersAndTheBell()
        {
            var def = MomentLibrary.VillageToTown();
            var ctx = new MomentContext { leaderPresent = false, somethingCleared = false };
            var waveBeat = def.beats.First(b => b.Has(BeatAction.RebuildWave));
            var cues = new MomentCues(def, ctx);
            cues.AddWave(Wave(4, waveBeat.start, 10f), waveBeat);
            Assert.That(cues.Unknown, Is.Empty);
            Assert.That(cues.Entries.Count(x => x.cue == CueLibrary.Hammer), Is.EqualTo(4));
            Assert.That(cues.Entries.Any(x => x.cue == CueLibrary.Bell), Is.True);
            Assert.That(cues.Entries.Any(x => x.cue == CueLibrary.Fiddle), Is.True, "fiddle in the village and town");
            Assert.That(cues.Entries.Any(x => x.cue == CueLibrary.PauseNote), Is.False, "nothing cleared: no pause note");
        }

        [Test]
        public void DueHandsOutEachCueOnceAndSkipsStaleOnes()
        {
            var def = MomentLibrary.CampToVillage();
            var cues = new MomentCues(def, new MomentContext());
            var seen = new List<MomentCues.Entry>();
            float t = -0.01f;
            while (t < 80f) { float n = t + 1f / 30f; seen.AddRange(cues.Due(t, n)); t = n; }
            Assert.That(seen.Count, Is.EqualTo(cues.Entries.Count), "frame by frame: every cue once");

            // A 10 s hitch: only what's fresh plays, but the chord is never lost.
            var cheer = def.beats.First(b => b.Has(BeatAction.Cheer));
            var jump = cues.Due(cheer.start - 5f, cheer.start + 5f).ToList();
            Assert.That(jump.Any(x => x.cue == CueLibrary.Chord), Is.True);
            Assert.That(jump.All(x => x.cue == CueLibrary.Chord || cheer.start + 5f - x.time <= MomentCues.StaleAfter), Is.True);
        }

        [Test]
        public void UnknownAudioIdsAreReported()
        {
            var def = new MomentDef { id = "t" };
            def.beats.Add(new MomentBeat { id = "a", start = 0f, audio = "kazoo" });
            def.beats.Add(new MomentBeat { id = "b", start = 1f, audio = "chord" });
            var cues = new MomentCues(def, new MomentContext());
            Assert.That(cues.Unknown, Is.EqualTo(new[] { "kazoo" }));
            Assert.That(cues.Entries.Any(x => x.cue == CueLibrary.Chord), Is.True);
        }

        // ---------- haptics ----------

        [Test]
        public void HapticsRespectTheSettingAndTheGap()
        {
            var h = new HapticGate();
            Assert.That(h.TryBuzz(HapticKind.Light, 0f, false, out _), Is.False, "off in settings");
            Assert.That(h.TryBuzz(HapticKind.Light, 0f, true, out var p), Is.True);
            Assert.That(p.ios, Is.EqualTo(HapticPattern.IosKind.ImpactLight));
            Assert.That(h.TryBuzz(HapticKind.Light, 0.02f, true, out _), Is.False, "too soon");
            Assert.That(h.TryBuzz(HapticKind.Success, 0.03f, true, out p), Is.True, "a stronger one cuts in");
            Assert.That(p.ios, Is.EqualTo(HapticPattern.IosKind.NotifySuccess));
            Assert.That(h.TryBuzz(HapticKind.None, 1f, true, out _), Is.False);
        }

        [Test]
        public void LightTicksAreCappedPerSecond()
        {
            var h = new HapticGate();
            int n = 0;
            for (int i = 0; i < 30; i++) if (h.TryBuzz(HapticKind.Selection, i * 0.07f, true, out _) && i * 0.07f < 1f) n++;
            Assert.That(n, Is.LessThanOrEqualTo(HapticGate.MaxTicksPerSecond));
            Assert.That(n, Is.GreaterThan(3));
        }

        [Test]
        public void PatternsAreSoftAndShort()
        {
            foreach (HapticKind k in Enum.GetValues(typeof(HapticKind)))
            {
                var p = HapticMap.For(k);
                if (k == HapticKind.None) { Assert.That(p.IsNone, Is.True); continue; }
                Assert.That(p.androidTimings.Length, Is.EqualTo(p.androidAmplitudes.Length), k.ToString());
                Assert.That(p.AndroidTotalMs, Is.InRange(1L, 150L), k.ToString());
                Assert.That(p.androidAmplitudes.All(a => a >= 0 && a <= 255), Is.True, k.ToString());
                Assert.That(p.ios, Is.Not.EqualTo(HapticPattern.IosKind.None), k.ToString());
            }
        }

        // ---------- helpers ----------

        /// <summary>Assets/Audio/Resources: from the Unity project folder (Unity's working directory) or by walking up
        /// from the test binary (dotnet test in Tools/SimTests).</summary>
        static string ResourcesDir()
        {
            const string rel = "Assets/Audio/Resources";
            if (Directory.Exists(rel)) return Path.GetFullPath(rel);
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null)
            {
                var p = Path.Combine(dir.FullName, "AquariumCiv", rel);
                if (Directory.Exists(p)) return p;
                dir = dir.Parent;
            }
            return null;
        }
    }
}
