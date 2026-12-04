using AquariumCiv.Audio;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #447: the wolves', the dogs' and the ravens' voices, each a one-line call with where it comes from. The level falls with the
    /// ground distance from what the camera looks at (<see cref="MixLevels.Distance"/>: the far wood is quieter); the cues themselves
    /// stay under <see cref="CueLibrary.WildMaxVolume"/> (owner, 2026-12-01: never jump-scare loud); a howl at dusk dips the ambience a
    /// little (AudioDirector's <see cref="HowlDip"/>). The scenes in View/Beats ask through <see cref="CampScene.Sound"/>
    /// (a <see cref="CampFxKind.Sound"/> effect); views call these directly.
    /// <para>Wired: the kid's howl back (#441, B21.a: WolfNightView) calls <see cref="ChildHowl"/> at the kid, then the wolves' short answer
    /// <see cref="SoloHowl"/> at the den; the white wolf (#441, B21.d) leads with <see cref="SoloHowl"/> and the pack's <see cref="Chorus"/>
    /// joins; the ravens over a kill (#440, B20: PackHuntView) call <see cref="Ravens"/> as they come and every few seconds while on it;
    /// #443's drive-off (KillTake) barks when the camp has a grown dog. Still to build: the lost pup (#444, B24.a) calls
    /// <see cref="PupWhine"/> at the pup.</para>
    /// </summary>
    public static class WolfSounds
    {
        /// <summary>The cue a scene's <see cref="WildSound"/> plays.</summary>
        public static string CueOf(WildSound w) => w switch
        {
            WildSound.Bark => CueLibrary.DogBark,
            WildSound.GuardBark => CueLibrary.GuardBark,
            WildSound.PupWhine => CueLibrary.PupWhine,
            WildSound.PupYips => CueLibrary.PupYips,
            WildSound.SoloHowl => CueLibrary.WolfHowlSolo,
            WildSound.Chorus => CueLibrary.WolfHowl,
            WildSound.ChildHowl => CueLibrary.ChildHowl,
            WildSound.Ravens => CueLibrary.RavenCall,
            _ => null,
        };

        /// <summary>Debug and tests: the last play's distance gain.</summary>
        public static float LastGain { get; private set; } = 1f;

        /// <summary>One wolf howls (it leads; the chorus joins).</summary>
        public static void SoloHowl(Vector3 at, float delay = 0f) => Play(CueLibrary.WolfHowlSolo, at, 1f, 0f, delay);
        /// <summary>The pack's chorus (the #425 recording).</summary>
        public static void Chorus(Vector3 at, float delay = 0f, float semitones = 0f) => Play(CueLibrary.WolfHowl, at, 1f, semitones, delay);
        /// <summary>#441 (B21.a): a kid howls back, small and cute.</summary>
        public static void ChildHowl(Vector3 at, float delay = 0f) => Play(CueLibrary.ChildHowl, at, 1f, 0f, delay);
        /// <summary>A pup or a litter's yips (play, the race).</summary>
        public static void PupYips(Vector3 at, float delay = 0f) => Play(CueLibrary.PupYips, at, 1f, 0f, delay);
        /// <summary>A pup's whine (shooed off the meat; #444's lost pup).</summary>
        public static void PupWhine(Vector3 at, float delay = 0f) => Play(CueLibrary.PupWhine, at, 1f, 0f, delay);
        /// <summary>The dog's bark (the hunt's flush).</summary>
        public static void Bark(Vector3 at, float delay = 0f) => Play(CueLibrary.DogBark, at, 1f, 0f, delay);
        /// <summary>B25.b: the sharper guard bark at a wolf.</summary>
        public static void GuardBark(Vector3 at, float delay = 0f) => Play(CueLibrary.GuardBark, at, 1f, 0f, delay);
        /// <summary>#440 (B20): the ravens' calls over a kill.</summary>
        public static void Ravens(Vector3 at, float delay = 0f) => Play(CueLibrary.RavenCall, at, 1f, 0f, delay);

        /// <summary>A scene's <see cref="WildSound"/> at <paramref name="at"/> (world).</summary>
        public static void Play(WildSound what, Vector3 at, float volume = 1f) => Play(CueOf(what), at, volume);

        /// <summary>Any cue at <paramref name="at"/> (world), quieter with the distance from the camera's focus.</summary>
        public static void Play(string cue, Vector3 at, float volume = 1f, float semitones = 0f, float delay = 0f)
        {
            if (string.IsNullOrEmpty(cue)) return;
            LastGain = GainAt(at);
            Sfx.Play(cue, semitones, volume * LastGain, delay);
        }

        /// <summary>The distance gain for a sound at <paramref name="at"/> (world): the ground distance to what the camera looks at
        /// (BoxCamera's target). 1 with no box camera.</summary>
        public static float GainAt(Vector3 at)
        {
            var cam = Cam();
            if (cam == null) return 1f;
            var f = cam.target;
            return MixLevels.Distance(new Vector2(at.x - f.x, at.z - f.z).magnitude);
        }

        /// <summary>The debug panel's "Play: &lt;cue&gt;" (#447): the cue at the camera's focus, or (<paramref name="far"/>) from the far
        /// wood's corner, with the gain it got and the ambience's howl dip.</summary>
        public static string DebugPlay(string cue, bool far)
        {
            var cam = Cam();
            var at = cam != null ? cam.target : Vector3.zero;
            if (far) at = new Vector3(at.x > 0f ? -Land.HX + 0.3f : Land.HX - 0.3f, at.y, Land.ZMax - 0.3f);
            int before = Sfx.Asked;
            Play(cue, at);
            var ad = AudioDirector.Instance;
            return Sfx.Asked > before
                ? $"{cue} at gain {LastGain:0.00}{(ad != null ? $" (ambience dip {ad.HowlDipGain:0.00}, played {ad.LastPlayed})" : " (no AudioDirector)")}"
                : cue + " not asked";
        }

        static BoxCamera cached;
        static BoxCamera Cam()
        {
            if (cached != null) return cached;
            cached = Camera.main != null ? Camera.main.GetComponent<BoxCamera>() : null;
            if (cached == null) cached = Object.FindAnyObjectByType<BoxCamera>();
            return cached;
        }
    }
}
