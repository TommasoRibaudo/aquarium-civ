// #429 B16.b Spearing (animation-specs B16.b). Pure: Mathf, Vector3 and DollPose only, so Tools/AnimBench compiles it.
// The view side (the strike's splash point, the fish on the spear, the miss's splash in the face, the shadow drawn close) is View/SpearFishingView.cs.
using AquariumCiv.Life;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// A spearer's block (the camp fisher's other way to fish: knee-deep in the shallows, <c>ActivityKind.Fish</c> with <c>Prop.Spear</c>) as a
    /// schedule on the block's own seconds, hashed per fisher. They stand very still, the spear raised (arm x 150) and the head down, for 3-6 s
    /// while the shadows drift close; then the strike: the arm comes down 150 -> 40 in 0.12 s (Snap) with a lean of 30, the Contact is the
    /// splash (droplets 8 and 2 rings from HitFx; the fish near it dart). A hit (one in three at a full pond, fewer near the floor, none at it:
    /// <see cref="FishBites.SpearHits"/>) brings the spear up high with a fish wriggling on it, held 1.2 s; a miss brings it up empty, a splash
    /// in the face and a shake of the head. A strike every 8-14 s. The last <see cref="FishBeats.EndSeconds"/> are B8's end beat: the catch is
    /// held up on the fish stick (or a stretch with nothing caught).
    /// </summary>
    public static class SpearBeats
    {
        const int Salt = 429;

        /// <summary>Knee-deep: the doll sinks this much (adult units) and stands this far out from the bank stand (0.06 back from the edge), so 0.08 in.</summary>
        public const float Sink = 0.04f, WadeIn = 0.14f;
        /// <summary>Where the strike lands: out from the feet along the way they face, and to the spear hand's side (adult units; where the shaft goes
        /// into the water at the Contact, measured in AnimBench 429-spear: the hand 0.074 out and 0.054 to the side, the point 0.135 out).</summary>
        public const float StrikeReach = 0.1f, StrikeSide = 0.05f;
        /// <summary>The still wait before the first strike (spec 3-6 s), and the strikes' spacing (8-14 s).</summary>
        public const float FirstMin = 3f, FirstMax = 6f, GapMin = 8f, GapMax = 14f;
        /// <summary>The caught fish held up high on the spear, and its wriggle (Wobble 25 degrees, 6 Hz, tau 0.5 s).</summary>
        public const float HoldUpSeconds = 1.2f, WobbleDeg = 25f, WobbleHz = 6f, WobbleTau = 0.5f;
        /// <summary>The miss's head shake: yaw +-20 at 4 Hz for 0.5 s.</summary>
        public const float ShakeDeg = 20f, ShakeHz = 4f, ShakeSeconds = 0.5f;
        /// <summary>How long before a strike the nearest shadow drifts to the spot under the spear (B16.a's drift close), seconds.</summary>
        public const float LureLead = 1.4f;
        /// <summary>The spear's point, degrees above level in the doll's frame: aimed down at the water while waiting and on the strike, up high with the catch.</summary>
        public const float WaitUp = -48f, StrikeUp = -72f, HoldUpUp = 72f, MissUp = -20f;

        public static readonly Beat HitBeat, MissBeat;

        static SpearBeats()
        {
            // antic (the spear up a little more) 0.25, the strike 0.12 (Snap), contact, a held moment after it
            var antic = Beat.Step(BeatPhase.Antic, 0.25f, Ease.Out, PoseKey.Hold.ArmR(162f, 0f, 6f).Lean(4f));
            var act = Beat.Step(BeatPhase.Act, 0.12f, Ease.Snap, PoseKey.Hold.ArmR(40f, 0f, 6f).ArmL(70f, 0f, -20f).Lean(30f).Squash(1.03f));
            var contact = Beat.Step(BeatPhase.Contact, 0.06f, Ease.Linear, PoseKey.Hold);
            var hold = Beat.Step(BeatPhase.Hold, 0.15f, Ease.Linear, PoseKey.Hold.Squash(1f));
            HitBeat = new Beat(antic, act, contact, hold,
                // the spear comes up high with the fish on it, held up (HoldUp), then back to the raised wait
                Beat.Step(BeatPhase.Follow, 0.35f, Ease.Back, PoseKey.Hold.ArmR(168f, 0f, 10f).ArmL(30f, 0f, -24f).Lean(-8f)),
                Beat.Step(BeatPhase.Hold, HoldUpSeconds, Ease.Linear, PoseKey.Hold),
                Beat.Step(BeatPhase.Settle, 0.5f, Ease.Smooth, PoseKey.Base));
            // a miss: up empty, the splash in the face, the head shaken (yaw +-20 at 4 Hz, 0.5 s), back to the wait
            float q = 1f / (ShakeHz * 4f); // a quarter swing
            MissBeat = new Beat(antic, act, contact, hold,
                Beat.Step(BeatPhase.Follow, 0.25f, Ease.Out, PoseKey.Hold.ArmR(118f, 0f, 8f).ArmL(50f, 0f, -30f).Lean(-6f).Squash(0.97f)),
                Beat.Step(BeatPhase.Follow, q, Ease.Smooth, PoseKey.Hold.Yaw(ShakeDeg)),
                Beat.Step(BeatPhase.Follow, 2f * q, Ease.Smooth, PoseKey.Hold.Yaw(-ShakeDeg)),
                Beat.Step(BeatPhase.Follow, 2f * q, Ease.Smooth, PoseKey.Hold.Yaw(ShakeDeg)),
                Beat.Step(BeatPhase.Follow, 2f * q, Ease.Smooth, PoseKey.Hold.Yaw(-ShakeDeg)),
                Beat.Step(BeatPhase.Follow, q, Ease.Smooth, PoseKey.Hold.Yaw(0f).Squash(1f)),
                Beat.Step(BeatPhase.Settle, 0.45f, Ease.Smooth, PoseKey.Base));
        }

        // ---------------------------------------------------------------- the schedule

        /// <summary>When strike <paramref name="k"/> begins (block seconds): the first after a still wait of 3-6 s, then every 8-14 s.</summary>
        public static float StrikeAt(int key, int k)
        {
            if (k < 0) return float.NegativeInfinity;
            float t = BeatHash.Range(FirstMin, FirstMax, key, Salt, 1);
            for (int j = 0; j < k; j++) t += BeatHash.Range(GapMin, GapMax, key, Salt, 10 + j);
            return t;
        }

        /// <summary>The latest strike that has begun by <paramref name="s"/>, or -1.</summary>
        public static int StrikeIndexAt(int key, float s)
        {
            int k = -1;
            while (k < 4096 && StrikeAt(key, k + 1) <= s) k++;
            return k;
        }

        /// <summary>Does strike <paramref name="k"/> hit at this bite rate?</summary>
        public static bool Hit(int key, int k, float rate) => FishBites.SpearHits(key, k, rate);

        /// <summary>The first strike after <paramref name="s"/> (and, with <paramref name="wantHit"/>, the first of those that hits; -1 if none hits soon).</summary>
        public static int NextStrike(int key, float s, bool wantHit, float rate)
        {
            int k = StrikeIndexAt(key, s) + 1;
            if (!wantHit) return k;
            for (int i = 0; i < 64; i++, k++) if (Hit(key, k, rate)) return k;
            return -1;
        }

        /// <summary>Seconds into a strike when the spear meets the water (the Contact).</summary>
        public static float ContactAt => HitBeat.ContactAt;
        /// <summary>Seconds into a hit when the fish is up on the spear, and when it is off it again (the end of the hold-up).</summary>
        public static float FishUpFrom => HitBeat.ContactAt;
        public static float FishUpUntil => HitBeat.StartOf(BeatPhase.Settle);

        /// <summary>Fish speared by block second <paramref name="s"/> (the hits whose Contact has passed).</summary>
        public static int HitsBy(int key, float s, float rate)
        {
            int n = 0;
            for (int k = 0; k < 4096 && StrikeAt(key, k) + ContactAt <= s; k++) if (Hit(key, k, rate)) n++;
            return n;
        }

        /// <summary>Is the end beat playing (the block's last seconds)? No strike starts in it.</summary>
        public static bool Ending(float left) => FishBeats.Ending(left);

        /// <summary>Is the catch on the fish stick in the hand (the end beat, with at least one hit)? The spear is put by and the stick shown.</summary>
        public static bool HoldsFish(int key, float s, float left, float rate)
            => left <= FishBeats.EndSeconds - FishBeats.FishInHandAt && HitsBy(key, s, rate) > 0;

        /// <summary>Is a speared fish up on the spear now (from the Contact to the end of the hold-up), and its wriggle (degrees)?</summary>
        public static bool FishOnSpear(int key, float s, float left, float rate, out float wobble)
        {
            wobble = 0f;
            if (Ending(left)) return false;
            int k = StrikeIndexAt(key, s);
            if (k < 0 || !Hit(key, k, rate)) return false;
            float rel = s - StrikeAt(key, k);
            if (rel < FishUpFrom || rel >= FishUpUntil) return false;
            float u = rel - FishUpFrom;
            wobble = WobbleDeg * Mathf.Sin(u * WobbleHz * Mathf.PI * 2f) * Mathf.Exp(-u / WobbleTau);
            return true;
        }

        // ---------------------------------------------------------------- the pose

        /// <summary>The wait: the spear raised (arm x 150), the free arm out for balance, the head down over the water, and still.</summary>
        public static void Wait(ref DollPose pose)
        {
            pose.armR = new Vector3(150f, 0f, 6f);
            pose.armL = new Vector3(40f, 0f, -18f);
            pose.lean = 10f; pose.yaw = 0f; pose.roll = 0f; pose.squash = 1f;
            pose.offset = Vector3.zero; pose.extend = false; pose.hit = 0f;
        }

        /// <summary>The spearing laid over the doll: <paramref name="s"/> is the block's seconds, <paramref name="left"/> the seconds to its end,
        /// <paramref name="rate"/> the block's bite rate.</summary>
        public static void Apply(ref DollPose pose, float s, int key, float left, float rate)
        {
            Wait(ref pose);
            if (Ending(left))
            {
                float rel = FishBeats.EndSeconds - left;
                bool fish = HitsBy(key, s, rate) > 0;
                (fish ? FishBeats.EndWithFish : FishBeats.EndEmpty).Apply(ref pose, rel);
                if (fish && rel > 0.65f) pose.roll += Mathf.Sin((rel - 0.65f) * Mathf.PI * 2f * 0.9f) * 3f; // B8's proud little sway
                return;
            }
            int k = StrikeIndexAt(key, s);
            if (k < 0) return;
            float r = s - StrikeAt(key, k);
            var beat = Hit(key, k, rate) ? HitBeat : MissBeat;
            if (r < beat.Duration) beat.Apply(ref pose, r);
        }

        /// <summary>The spear's point, degrees above level in the doll's frame (PegDollView.AimSpear): down at the water while waiting, further down
        /// on the strike, straight up with a fish on it, a little up after a miss, back down as the beat settles.</summary>
        public static float SpearUp(float s, int key, float left, float rate)
        {
            if (Ending(left)) return WaitUp;
            int k = StrikeIndexAt(key, s);
            if (k < 0) return WaitUp;
            float r = s - StrikeAt(key, k);
            bool hit = Hit(key, k, rate);
            var beat = hit ? HitBeat : MissBeat;
            if (r >= beat.Duration) return WaitUp;
            float act = beat.StartOf(BeatPhase.Act), contact = beat.ContactAt, settle = beat.StartOf(BeatPhase.Settle);
            float up = hit ? HoldUpUp : MissUp;
            float follow = beat.StartOf(BeatPhase.Follow);
            if (r < act) return WaitUp;
            if (r < contact) return Mathf.Lerp(WaitUp, StrikeUp, Easing.Apply(Ease.Snap, (r - act) / Mathf.Max(1e-3f, contact - act)));
            if (r < follow) return StrikeUp;
            float rise = hit ? 0.35f : 0.25f;
            if (r < follow + rise) return Mathf.Lerp(StrikeUp, up, Easing.Apply(Ease.Smooth, (r - follow) / rise));
            if (r < settle) return up;
            return Mathf.Lerp(up, WaitUp, Easing.Apply(Ease.Smooth, (r - settle) / Mathf.Max(1e-3f, beat.Duration - settle)));
        }
    }
}
