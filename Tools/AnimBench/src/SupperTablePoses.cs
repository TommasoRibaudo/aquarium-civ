// B93 (#986, docs/design/animation-specs.md): the four new motions of the village supper at the long table, as named poses for the
// AnimBench clips 979-stand-light, 979-lay-bowls, 979-ladle-call and 979-table-snow. Spec sign-off only: these live in AnimBench, not in
// the game; once the owner signs B93 off they move to View/Beats (a SupperTableScenes beside the other *Scenes) and the clips keep their
// names. Every number [est].
using UnityEngine;
using static AquariumCiv.View.CampPose;

namespace AquariumCiv.View
{
    public static class SupperTableScenes
    {
        static float Hit(float t, float at) => t >= at && t < at + 0.1f ? 1f : 0f;
        static void Kneel(ref DollPose p, float k) { p.squash = Mathf.Lerp(p.squash, 0.72f, k); p.offset.y -= 0.03f * k; p.lean += 18f * k; }

        /// <summary>B93.a.3: kneeling at the stone ring, an armful of sticks pushed in under the pot (arms x 40 → 85, 0.6 s); the hit as the
        /// sticks go down.</summary>
        public static void StandFeedPose(ref DollPose p, float t, float len)
        {
            Kneel(ref p, In(t, 0f, 0.3f));
            float k = In(t, 0.3f, len * 0.75f - 0.3f);
            p.armL = Lerp(new Vector3(40f, 0f, -16f), new Vector3(85f, 0f, -6f), k); p.armR = Lerp(new Vector3(40f, 0f, 16f), new Vector3(85f, 0f, 6f), k);
            p.lean += 10f * k; p.hit = Hit(t, len * 0.75f);
        }

        /// <summary>B93.a.3: still kneeling, two blows at the embers (lean 40, head down; each blow 0.3 s: a draw back, then the puff forward,
        /// a little squash); the hit (sparks) on the second blow. Hands on the knees.</summary>
        public static void StandBlowPose(ref DollPose p, float t, float len)
        {
            Kneel(ref p, 1f);
            p.armL = new Vector3(55f, 0f, -22f); p.armR = new Vector3(55f, 0f, 22f);
            p.lean += 22f * In(t, 0f, 0.25f);
            for (int i = 0; i < 2; i++)
            {
                float a = 0.3f + i * 0.45f;
                p.lean -= 6f * Bump(t, a, 0.15f); // draw in
                p.lean += 8f * Bump(t, a + 0.15f, 0.2f); // the puff
                p.squash -= 0.05f * Bump(t, a + 0.15f, 0.2f);
            }
            p.hit = Hit(t, 0.3f + 0.45f + 0.2f);
        }

        /// <summary>B93.a.3: up from the kneel (0.5 s), the hands brushed on the front.</summary>
        public static void StandRisePose(ref DollPose p, float t, float len)
        {
            Kneel(ref p, 1f - In(t, 0f, Mathf.Min(0.5f, len)));
            float b = Bump(t, 0.4f, 0.5f);
            p.armL = Lerp(p.armL, new Vector3(30f, 0f, 10f), b); p.armR = Lerp(p.armR, new Vector3(30f, 0f, -10f), b);
        }

        /// <summary>B93.b: the bowl stack held in both arms before the chest (arms x 90, in), walking or standing.</summary>
        public static void BowlStackPose(ref DollPose p, float t, float len)
        {
            p.armL = new Vector3(88f, 0f, 8f); p.armR = new Vector3(88f, 0f, -8f);
        }

        /// <summary>B93.b: one bowl set at a seat: both hands, the stack in them, reach out over the bench to the table top (x 88 → 105;
        /// a lean 12), 0.36 s, and the top bowl `Pop`s onto the seat (the hit). A kid's shoulder is at the table top's height, so the
        /// reach is forward, not down.</summary>
        public static void LayBowlPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, Mathf.Min(0.36f, len));
            p.armL = Lerp(new Vector3(88f, 0f, 8f), new Vector3(105f, 0f, 2f), b);
            p.armR = Lerp(new Vector3(88f, 0f, -8f), new Vector3(105f, 0f, -2f), b);
            p.lean += 12f * b; p.hit = Hit(t, 0.17f);
        }

        /// <summary>B93.c.1: the ladle banged on the pot's rim three times (arm x 150 → 95, 0.3 s a bang, the contact at the low end); the
        /// left hand on the hip; a little lean into each bang.</summary>
        public static void LadleCallPose(ref DollPose p, float t, float len)
        {
            p.armL = new Vector3(25f, 0f, -45f);
            float u = Mathf.Repeat(t, 0.3f), n = Mathf.Floor(t / 0.3f);
            if (n >= 3f) { p.armR = Lerp(new Vector3(95f, 0f, 10f), new Vector3(160f, 0f, 20f), In(t, 0.9f, 0.4f)); return; } // the ladle up: "supper!"
            // up over 0.2 s, down fast in 0.07, rest on the rim 0.03
            float x = u < 0.2f ? Mathf.Lerp(95f, 150f, Smooth(u / 0.2f)) : u < 0.27f ? Mathf.Lerp(150f, 95f, (u - 0.2f) / 0.07f) : 95f;
            p.armR = new Vector3(x, 0f, 10f);
            p.lean += 5f * Bump(u, 0.18f, 0.12f);
            p.hit = u >= 0.27f && u < 0.3f ? 1f : 0f;
        }

        /// <summary>B93.e: the forearm sweep of the snow off the table top (arm x 80, swept across z ∓50, three sweeps in 1.2 s), leaning
        /// over the table; the hit at the end of each sweep (a white puff flies off).</summary>
        public static void SnowSweepPose(ref DollPose p, float t, float len)
        {
            float into = In(t, 0f, 0.2f);
            p.lean += 25f * into;
            p.armL = Lerp(p.armL, new Vector3(40f, 0f, -20f), into);
            float u = Mathf.Repeat(t, 0.4f), n = Mathf.Floor(t / 0.4f);
            float z = n >= 3f ? 14f : Mathf.Lerp(-50f, 50f, Smooth(u / 0.4f)) * (n % 2f == 0f ? 1f : -1f);
            p.armR = Lerp(p.armR, new Vector3(n >= 3f ? 20f : 80f, 0f, z), into);
            p.hit = n < 3f && u >= 0.32f && u < 0.4f ? 1f : 0f;
        }

        /// <summary>B93.e: a sweep along the bench (lower: lean 40, arm x 60).</summary>
        public static void BenchSweepPose(ref DollPose p, float t, float len)
        {
            SnowSweepPose(ref p, t, len);
            p.lean += 15f * In(t, 0f, 0.2f);
            p.armR.x -= 20f * In(t, 0f, 0.2f);
        }

        public static CampPoseFn PoseOf(string name) => name switch
        {
            "StandFeed" => StandFeedPose,
            "StandBlow" => StandBlowPose,
            "StandRise" => StandRisePose,
            "BowlStack" => BowlStackPose,
            "LayBowl" => LayBowlPose,
            "LadleCall" => LadleCallPose,
            "SnowSweep" => SnowSweepPose,
            "BenchSweep" => BenchSweepPose,
            _ => null,
        };
    }
}
