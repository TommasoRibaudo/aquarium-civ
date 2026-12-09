// #441 (animation-specs B21): the people's beats at the howl, the eyes and the white wolf (pure: Mathf, Vector3, DollPose and the beat kit,
// so Tools/AnimBench compiles it). The timings are Sim/Eco/WolfNight.cs's; the view laying them over the people is View/WolfNightView.cs, and
// the white wolf's (a staged moment) View/Beats/MomentBeats.cs. AnimBench clips: Tools/AnimBench/clips/441-*.json. Every number [est].
using AquariumCiv.Sim.Eco;
using UnityEngine;

namespace AquariumCiv.View
{
    public static class HowlBeats
    {
        static float In(float t, float from, float len) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - from) / Mathf.Max(1e-4f, len)));
        static Vector3 Lerp(Vector3 a, Vector3 b, float k) => Vector3.LerpUnclamped(a, b, k);

        /// <summary>A sitter's loop pose (DollMotion's Sit: the body down 0.03, squashed to 0.78).</summary>
        public static bool Sitting(in DollPose p) => p.squash < 0.86f && p.offset.y < -0.015f && !p.lying;

        // ------------------------------------------------------------------ B21.a
        /// <summary>B21.a: everyone at the fire stops and listens: turns <paramref name="turn"/> degrees toward the wood in 0.4 s (a sitter
        /// at most <see cref="WolfNight.SitTurnMax"/>: the head, on a peg doll the body's yaw), the hands still, the head up a touch; back over
        /// the last 0.5 s of <paramref name="len"/>.</summary>
        public static void Listen(ref DollPose p, float t, float len, float turn, bool sitting)
        {
            if (t < 0f || t > len) return;
            if (sitting) turn = Mathf.Clamp(turn, -WolfNight.SitTurnMax, WolfNight.SitTurnMax);
            float k = In(t, 0f, 0.4f) * (1f - In(t, len - 0.5f, 0.5f));
            p.yaw += turn * k;
            p.lean -= 3f * k;
            var restL = sitting ? new Vector3(35f, 0f, -10f) : new Vector3(0f, 0f, -12f);
            var restR = sitting ? new Vector3(35f, 0f, 10f) : new Vector3(0f, 0f, 12f);
            p.armL = Lerp(p.armL, restL, 0.7f * k); p.armR = Lerp(p.armR, restR, 0.7f * k); // the hands go still
            p.hit = 0f;
        }

        /// <summary>
        /// B21.a, the kid (<paramref name="t"/> seconds from the stand): up from the sit (0.4 s), the hands cupped to the mouth (both arms
        /// x 130, 0.3 s), the howl back (head up 40 degrees: the whole peg tips back 14 and stretches, 2 s, a small sway), pulled down by the
        /// arm (0.5 s, toward <paramref name="pullSide"/>: -1 the grown-up on the left, +1 the right), sitting still, then the grin when the
        /// wolves answer (two bounces, the arms up a little, 1.6 s).
        /// </summary>
        public static void KidHowlBack(ref DollPose p, float t, float pullSide = 1f)
        {
            if (t < 0f) return;
            const float stand = WolfNight.KidStand, cup = WolfNight.KidCup, howl = WolfNight.KidHowl, pull = WolfNight.PullDown;
            float tCup = stand, tHowl = stand + cup, tPull = tHowl + howl, tSat = tPull + pull;
            float tGrin = WolfNight.GrinAt - WolfNight.KidFrom, tEnd = tGrin + WolfNight.GrinSeconds;
            if (t > tEnd + 0.4f) return;
            var under = p;
            float up = In(t, 0f, stand) * (1f - In(t, tPull, pull));          // standing
            float cupK = In(t, tCup, cup) * (1f - In(t, tPull, pull * 0.6f)); // the hands at the mouth
            float howlK = In(t, tHowl, 0.35f) * (1f - In(t, tPull - 0.1f, 0.3f));
            // up: from the sit to standing straight
            p.offset = Lerp(under.offset, Vector3.zero, up);
            p.squash = Mathf.Lerp(under.squash, 1f, up) + 0.05f * howlK;
            p.lean = Mathf.Lerp(under.lean, 0f, up) - 14f * howlK + Mathf.Sin((t - tHowl) * 5f) * 1.5f * howlK;
            var cupL = new Vector3(130f, 0f, 8f); var cupR = new Vector3(130f, 0f, -8f);
            p.armL = Lerp(Lerp(under.armL, new Vector3(0f, 0f, -14f), up), cupL, cupK);
            p.armR = Lerp(Lerp(under.armR, new Vector3(0f, 0f, 14f), up), cupR, cupK);
            // pulled down: the arm on the grown-up's side out toward them, a tip that way
            float tug = In(t, tPull, pull * 0.5f) * (1f - In(t, tSat, 0.5f));
            if (pullSide < 0f) p.armL = Lerp(p.armL, new Vector3(30f, 0f, -55f), tug); else p.armR = Lerp(p.armR, new Vector3(30f, 0f, 55f), tug);
            p.roll += 8f * pullSide * tug;
            // the grin: two little bounces, the arms up a little, a lean back
            float grin = In(t, tGrin, 0.2f) * (1f - In(t, tEnd - 0.4f, 0.4f));
            if (grin > 0f)
            {
                float u = t - tGrin;
                float bounce = u < 0.8f ? Mathf.Abs(Mathf.Sin(u / 0.4f * Mathf.PI)) : 0f;
                p.squash += 0.06f * bounce * grin;
                p.lean -= 6f * grin;
                p.armL = Lerp(p.armL, new Vector3(30f, 0f, -30f), grin); p.armR = Lerp(p.armR, new Vector3(30f, 0f, 30f), grin);
            }
            p.hit = 0f;
        }

        /// <summary>B21.a, the grown-up beside the kid (<paramref name="t"/> seconds from the pull): the arm on the kid's side (<paramref name="side"/>
        /// -1 left, +1 right) up to the kid's arm (0.25 s), the tug down (0.25 s, a lean that way), back to the loop (0.5 s).</summary>
        public static void PullDown(ref DollPose p, float t, float side = 1f)
        {
            if (t < 0f || t > 1.0f) return;
            float reach = In(t, 0f, 0.25f), tug = In(t, 0.25f, 0.25f), back = In(t, 0.5f, 0.5f);
            var arm = side < 0f ? p.armL : p.armR;
            var up = new Vector3(95f, 0f, 35f * side);
            var down = new Vector3(40f, 0f, 30f * side);
            var a = Lerp(Lerp(Lerp(arm, up, reach), down, tug), arm, back);
            if (side < 0f) p.armL = a; else p.armR = a;
            float lean = (4f * reach + 6f * tug) * (1f - back);
            p.lean += lean; p.roll += 6f * side * tug * (1f - back);
            p.hit = 0f;
        }

        // ------------------------------------------------------------------ B21.b
        /// <summary>B21.b: someone at the fire throws a stick on it (<paramref name="t"/> seconds in): the wind-up (the right arm back, a lean
        /// back, <see cref="WolfNight.StickWind"/> s), the throw (the arm forward to x 105, a lean in: the release, the stick's 0.4 s arc
        /// starts here), the follow-through, back to the loop by 1.4 s.</summary>
        public static void StickThrow(ref DollPose p, float t)
        {
            if (t < 0f || t > 1.4f) return;
            float w = WolfNight.StickWind;
            var arm = p.armR; float lean = p.lean;
            var back = new Vector3(-35f, 0f, 14f); var fwd = new Vector3(105f, 0f, 8f); var after = new Vector3(70f, 0f, 8f);
            if (t < w) { float k = In(t, 0f, w); p.armR = Lerp(arm, back, k); p.lean = lean - 6f * k; }
            else if (t < w + 0.15f) { float k = Mathf.Clamp01((t - w) / 0.15f); k = 1f - (1f - k) * (1f - k); p.armR = Lerp(back, fwd, k); p.lean = lean - 6f + 16f * k; }
            else if (t < w + 0.55f) { float k = In(t, w + 0.15f, 0.4f); p.armR = Lerp(fwd, after, k); p.lean = lean + 10f - 4f * k; }
            else { float k = In(t, w + 0.55f, 0.5f); p.armR = Lerp(after, arm, k); p.lean = lean + 6f * (1f - k); }
            p.hit = 0f;
        }

        /// <summary>When the stick leaves the hand (seconds into <see cref="StickThrow"/>) and when it lands on the fire.</summary>
        public const float StickRelease = WolfNight.StickWind;
        public const float StickLands = WolfNight.StickWind + WolfNight.StickT;

        // ------------------------------------------------------------------ B21.d
        /// <summary>B21.d, the grown-up: a crouch and a lean (the antic), then up with the kid on the back, the arms back round its legs (0.6 s), held.</summary>
        public static readonly Beat CarryLift = new Beat(
            Beat.Step(BeatPhase.Antic, 0.2f, Ease.Smooth, PoseKey.Hold.Squash(0.9f).Lean(18f).Arms(-30f, 18f)),
            Beat.Step(BeatPhase.Act, 0.4f, Ease.Out, PoseKey.Hold.Squash(1f).Lean(8f).Arms(-50f, 22f)),
            Beat.Step(BeatPhase.Hold, 0.4f, Ease.Linear, PoseKey.Hold.Lean(6f)));

        /// <summary>B21.d, the kid: a little crouch with the arms up, then up onto the grown-up's back (0.6 s), the arms round the neck, held.</summary>
        public static readonly Beat RideUp = new Beat(
            Beat.Step(BeatPhase.Antic, 0.15f, Ease.Smooth, PoseKey.Hold.Squash(0.9f).Arms(70f, 10f)),
            Beat.Step(BeatPhase.Act, 0.45f, Ease.Back, PoseKey.Hold.Squash(1f).Offset(0f, RideUpY, RideBackZ).Lean(-4f).Arms(80f, 12f)),
            Beat.Step(BeatPhase.Hold, 0.4f, Ease.Linear, PoseKey.Hold));

        /// <summary>How high the kid sits on the back (doll units, the kid's own scale) and how far behind the grown-up's middle.</summary>
        public const float RideUpY = 0.11f, RideBackZ = 0.0f;

        // ------------------------------------------------------------------ AnimBench (the clips' "pose" names)
        /// <summary>The beats by name for AnimBench's <c>"pose"</c> (Tools/AnimBench/src/Clip.cs falls back here after LastEveningScenes).</summary>
        public static CampPoseFn PoseOf(string name) => name switch
        {
            "ListenSit" => (ref DollPose p, float t, float len) => Listen(ref p, t, Mathf.Max(len, 0.01f), 45f, true),
            "ListenSitL" => (ref DollPose p, float t, float len) => Listen(ref p, t, Mathf.Max(len, 0.01f), -45f, true),
            "ListenStand" => (ref DollPose p, float t, float len) => Listen(ref p, t, Mathf.Max(len, 0.01f), 110f, false),
            "KidHowlBack" => (ref DollPose p, float t, float len) => KidHowlBack(ref p, t, 1f),
            "KidHowlBackL" => (ref DollPose p, float t, float len) => KidHowlBack(ref p, t, -1f),
            "PullDownR" => (ref DollPose p, float t, float len) => PullDown(ref p, t, 1f),
            "PullDownL" => (ref DollPose p, float t, float len) => PullDown(ref p, t, -1f),
            "StickThrow" => (ref DollPose p, float t, float len) => StickThrow(ref p, t),
            "CarryLift" => (ref DollPose p, float t, float len) => CarryLift.Apply(ref p, t),
            "RideUp" => (ref DollPose p, float t, float len) => RideUp.Apply(ref p, t),
            _ => null,
        };
    }
}
