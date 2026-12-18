// #1034 (docs/design/animation-specs.md B95, waiting for sign-off): the goat pen's nanny and her kid, and the family tending them. The
// people's new motions as named poses (AnimBench clips Tools/AnimBench/clips/1034-*.json), PoseOf names them. The scene builders follow
// once the clips are signed off. Every number [est] until AnimLab.
using UnityEngine;
using static AquariumCiv.View.CampPose;

namespace AquariumCiv.View
{
    public static class GoatScenes
    {
        /// <summary>B95.b: milking, two pulls a second (one hand, then the other).</summary>
        public const float MilkPullsPerSecond = 2f;

        static Vector3 Lerp(Vector3 a, Vector3 b, float k) => Vector3.LerpUnclamped(a, b, k);

        /// <summary>B95.b: kneeling at the nanny's side, both hands under her (x 50, a little in), pulling in turn: each hand dips 12 deg and
        /// back, half a beat apart, the body rocking a touch with them. Eases in over 0.4 s.</summary>
        public static void MilkPose(ref DollPose p, float t, float len) => Milk(ref p, t, In(t, 0.1f, 0.4f), t);

        /// <summary>B95.b: milking on from a part before it (no ease-in: the hands are already there).</summary>
        public static void MilkOnPose(ref DollPose p, float t, float len) => Milk(ref p, t, 1f, 1f);

        static void Milk(ref DollPose p, float t, float k, float kneel)
        {
            BerryRabbitScenes.KneelPose(ref p, kneel, 1f); // down onto the knees over 0.3 s, the hands under her after it
            float w = Mathf.PI * 2f * MilkPullsPerSecond * 0.5f * t; // each hand pulls once a second, the two half a second apart
            float r = Mathf.Max(0f, Mathf.Sin(w)), l = Mathf.Max(0f, Mathf.Sin(w + Mathf.PI));
            p.armR = Lerp(p.armR, new Vector3(50f - 12f * r, 0f, 4f), k);
            p.armL = Lerp(p.armL, new Vector3(50f - 12f * l, 0f, -4f), k);
            p.lean += 8f * k; p.roll += 2f * (r - l) * k;
        }

        /// <summary>B95.b: the kid goat pushes in: the near hand moves it aside (out to the side and back, 0.7 s), the other keeps milking.</summary>
        public static void ShooAsidePose(ref DollPose p, float t, float len)
        {
            Milk(ref p, t, 1f, 1f);
            float u = Bump(t, 0.1f, Mathf.Min(0.7f, len - 0.1f));
            p.armL = Lerp(p.armL, new Vector3(40f, 0f, -55f), u);
            p.yaw -= 18f * u;
        }

        /// <summary>B95.b: done: the hands come back from under her (0.35 s) while the knees straighten (the kneel's stand-up, 0.5 s).</summary>
        public static void MilkUpPose(ref DollPose p, float t, float len)
        {
            var r = p.armR; var l = p.armL;
            Milk(ref p, 0f, 1f, 1f);
            float back = In(t, 0f, 0.35f);
            p.armR = Lerp(p.armR, r, back); p.armL = Lerp(p.armL, l, back);
            float up = In(t, 0.1f, 0.5f);
            p.squash = Mathf.Lerp(p.squash, 1f, up); p.offset.y += 0.03f * up; p.lean -= 26f * up;
        }

        /// <summary>B95.d: leading a goat on a rope: the near arm held back and low (the rope from the fist to the goat's neck), a small
        /// tug now and then (every 1.6 s), a glance back after each; the walk runs underneath.</summary>
        public static void LeadPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f);
            float tug = Bump(Mathf.Repeat(t, 1.6f), 1.1f, 0.3f);
            p.armL = Lerp(p.armL, new Vector3(-30f + 10f * tug, 0f, -22f), k);
            p.lean += 4f * k + 4f * tug;
            p.yaw -= 30f * Bump(Mathf.Repeat(t, 1.6f), 1.25f, 0.35f) * k;
        }

        /// <summary>B95.d: the stake tapped in, kneeling, three taps (the mend's taps on a stake), the other hand holding it.</summary>
        public static void StakeTapPose(ref DollPose p, float t, float len) => CampScenes6.PenMendTapPose(ref p, t, len);

        /// <summary>B95.c: an armful of greens lifted over the rail (both arms up to x 105, 0.5 s), then let go (the arms open out, 0.3 s)
        /// and come down (0.4 s). The prop is the bundle in the arms until the open.</summary>
        public static void FeedOverRailPose(ref DollPose p, float t, float len)
        {
            float up = In(t, 0f, 0.5f), open = In(t, 0.6f, 0.3f), down = In(t, 1.0f, 0.4f);
            float x = Mathf.Lerp(Mathf.Lerp(p.armR.x, 105f, up), 20f, down);
            p.armR = new Vector3(x, 0f, 10f + 35f * open * (1f - down));
            p.armL = new Vector3(x, 0f, -10f - 35f * open * (1f - down));
            p.lean -= 6f * up * (1f - down);
            p.offset.y += 0.008f * up * (1f - down); // up on the toes to reach over
        }

        /// <summary>AnimBench and AnimLab: a pose by name (the clips' <c>"pose"</c>), null when unknown.</summary>
        public static CampPoseFn PoseOf(string name) => name switch
        {
            "Milk" => MilkPose, "MilkOn" => MilkOnPose, "MilkUp" => MilkUpPose, "ShooAside" => ShooAsidePose, "Lead" => LeadPose, "StakeTap" => StakeTapPose, "FeedOverRail" => FeedOverRailPose,
            _ => null
        };
    }
}
