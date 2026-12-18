// #1034 (docs/design/animation-specs.md B95, signed off 2026-12-18): the goat pen's nanny and her kid, and the family tending them. The
// people's new motions as named poses (AnimBench clips Tools/AnimBench/clips/1034-*.json), PoseOf names them, and the care scenes'
// pure builders (CampLife.Goat starts them and moves the goats to them). Every number [est] until AnimLab.
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;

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

        // ================================================================== the care scenes (B95.b-e)
        static float WalkTime(Vector2 a, Vector2 b, float speed) => Mathf.Clamp((b - a).magnitude / speed + 0.25f, 0.4f, 7f);
        const float Walk = CampScenes1.Walk, KidWalk = CampScenes1.KidWalk, KidRun = CampScenes1.KidRun;
        /// <summary>B95.d: the leader's walk with a goat on the rope (the goat follows at this pace, 0.6 the walk).</summary>
        public const float LeadWalk = 0.6f * CampScenes1.Walk;
        /// <summary>The goat a rope's length behind its leader (box units).</summary>
        public const float RopeLength = 0.075f;

        /// <summary>B95.b: a grown-up walks over with the pail <paramref name="gapOut"/> (outside the gap), steps in through it
        /// (<paramref name="gapIn"/>), kneels at the nanny's flank (she stands at <paramref name="goatAt"/>, <paramref name="side"/> the flank's
        /// way out) and milks; the goat kid pushes in once and is moved aside; then up and home with the pail. <see cref="CampScene.p0"/>: where
        /// the nanny stands; <see cref="CampScene.p1"/>: the kneel; a..b: the milking (the nanny stands chewing); c: the kid pushes in.</summary>
        public static CampScene Milk(int who, Vector2 at, Vector2 gapOut, Vector2 gapIn, Vector2 goatAt, Vector2 side, Vector2 toCam, float t0)
        {
            side = Unit(side, Vector2.right); toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.GoatMilk, t0, goatAt) { holdFocus = true };
            int m = s.Add(who);
            var kneel = goatAt + side * 0.07f;
            s.p0 = goatAt; s.p1 = kneel;
            float t = WalkTime(at, gapOut, Walk);
            s.Part(m, 0f, t, gapOut, gapIn, DollStyle.Stand, null, PropKind.Bucket, Walk);
            float w = WalkTime(gapOut, gapIn, 0.15f); // in through the gap, careful
            s.Part(m, t, t + w, gapIn, goatAt, DollStyle.Stand, null, PropKind.Bucket, 0.15f); t += w;
            if (Vector2.Distance(gapIn, kneel) > 0.01f) { w = WalkTime(gapIn, kneel, 0.15f); s.Part(m, t, t + w, kneel, goatAt, DollStyle.Stand, null, PropKind.Bucket, 0.15f); t += w; }
            s.a = t + 0.4f;
            s.Part(m, t, t + 2.4f, kneel, goatAt, DollStyle.Stand, MilkPose, PropKind.Bucket); t += 2.4f;
            s.c = t + 0.1f;
            s.Part(m, t, t + 1f, kneel, goatAt, DollStyle.Stand, ShooAsidePose, PropKind.Bucket); t += 1f;
            s.Part(m, t, t + 2.4f, kneel, goatAt, DollStyle.Stand, MilkOnPose, PropKind.Bucket); t += 2.4f;
            s.b = t;
            s.Part(m, t, t + 0.8f, kneel, goatAt, DollStyle.Stand, MilkUpPose, PropKind.Bucket); t += 0.8f;
            if (Vector2.Distance(gapIn, kneel) > 0.01f) { w = WalkTime(kneel, gapIn, 0.15f); s.Part(m, t, t + w, gapIn, gapOut, DollStyle.Stand, null, PropKind.Bucket, 0.15f); t += w; }
            w = WalkTime(gapIn, gapOut, 0.15f);
            s.Part(m, t, t + w, gapOut, gapOut + toCam, DollStyle.Stand, null, PropKind.Bucket, 0.15f); t += w;
            s.Part(m, t, t + 1.2f, gapOut + toCam * 0.25f, gapOut + toCam, DollStyle.Stand, null, PropKind.Bucket, Walk); // home, the pail level
            return s;
        }

        /// <summary>B95.c: a kid (else a grown-up) carries an armful of greens to the rail and drops it over; both goats come; the goat kid
        /// rears up with its front feet on the rail, and is pushed down gently. <see cref="CampScene.p0"/>: where the greens land (the goats
        /// eat there); a: the drop; c: the goat kid rears up (1.2 s).</summary>
        public static CampScene Feed(int who, bool kid, Vector2 at, Vector2 rail, Vector2 inward, Vector2 toCam, float t0)
        {
            inward = Unit(inward, Vector2.up); toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.GoatFeed, t0, rail) { holdFocus = true };
            int m = s.Add(who);
            float speed = kid ? KidWalk : Walk;
            var st = rail - inward * 0.06f;
            s.p0 = rail + inward * 0.06f;
            float t = WalkTime(at, st, speed);
            s.Part(m, 0f, t, st, rail, DollStyle.Stand, null, PropKind.Bundle, speed);
            s.Part(m, t, t + 0.6f, st, rail, DollStyle.Stand, FeedOverRailPose, PropKind.Bundle);
            s.a = t + 0.6f;
            s.Part(m, t + 0.6f, t + 1.6f, st, rail, DollStyle.Stand, (ref DollPose p, float u, float l) => FeedOverRailPose(ref p, u + 0.6f, l + 0.6f));
            s.Fx(s.a + 0.25f, CampFxKind.Grass, G(s.p0, 0.01f), 0.8f, 6);
            t += 1.6f;
            s.Part(m, t, t + 1.4f, st, rail, DollStyle.Stand); // watches them come
            t += 1.4f;
            s.c = t;
            s.Part(m, t, t + 1.8f, st, rail, DollStyle.Stand, (ref DollPose p, float u, float l) =>
            {   // the goat kid's front feet up on the rail: a hand on its head and down (gently)
                float k = Bump(u, 0.5f, 1.1f); p.armR = Lerp(p.armR, new Vector3(75f - 30f * In(u, 0.9f, 0.5f), 0f, 8f), k); p.lean += 10f * k;
            });
            t += 1.8f;
            if (kid) s.Part(m, t, t + 1.2f, st, rail, DollStyle.Laugh); else s.Part(m, t, t + 0.5f, st, rail, DollStyle.Stand, NodPose);
            t += kid ? 1.2f : 0.5f;
            Go(s, m, t, 1f, st - inward * 0.3f + toCam * 0.1f, st + toCam, speed);
            return s;
        }

        /// <summary>B95.d: out to graze: a kid of the family walks to the gap (<paramref name="gapOut"/>), ties the rope on (1.2 s), leads the
        /// nanny out to <paramref name="stake"/> (the goat kid trots loose behind), taps the stake in (three taps) and ties her, and goes.
        /// a: the rope on (she follows from then); b: at the stake (tethered from then); <see cref="CampScene.p1"/>: the stake.</summary>
        public static CampScene LeadOut(int kid, Vector2 at, Vector2 gapOut, Vector2 stake, Vector2 toCam, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.GoatLeadOut, t0, (gapOut + stake) * 0.5f) { holdFocus = true };
            int m = s.Add(kid);
            s.p0 = gapOut; s.p1 = stake;
            float t = WalkTime(at, gapOut, KidWalk);
            s.Part(m, 0f, t, gapOut, gapOut - toCam, DollStyle.Stand, null, PropKind.None, KidWalk);
            s.Part(m, t, t + 1.2f, gapOut, gapOut - toCam, DollStyle.Stand, FiddleHandsPose); t += 1.2f; // the rope round her neck
            s.a = t;
            var from = gapOut + Unit(stake - gapOut, toCam) * 0.02f;
            var tapAt = stake + Unit(gapOut - stake, -toCam) * 0.1f; // stands short of the stake, the goat behind
            float w = WalkTime(from, tapAt, LeadWalk);
            s.Part(m, t, t + w, tapAt, tapAt + (tapAt - gapOut), DollStyle.Stand, LeadPose, PropKind.None, LeadWalk).poseWalking = true; t += w;
            s.Part(m, t, t + 1.8f, tapAt, stake, DollStyle.Stand, StakeTapPose, PropKind.Hammer); // three taps
            for (int i = 0; i < 3; i++) s.Fx(t + 0.3f + i * 0.6f, CampFxKind.Dust, G(stake, 0.01f), 0.4f, 2);
            t += 1.8f;
            s.b = t;
            s.Part(m, t, t + 0.8f, tapAt, stake, DollStyle.Stand, FiddleHandsPose); t += 0.8f; // tied
            Go(s, m, t, 1f, tapAt + toCam * 0.3f, tapAt + toCam, KidWalk);
            return s;
        }

        /// <summary>B95.d: back in: the kid walks to the stake, pulls it (kneeling, 1 s), leads her back to the gap and lets her in.
        /// a: the rope off the stake (she follows from then); b: at the gap (she goes in, the pen holds them again).</summary>
        public static CampScene LeadIn(int kid, Vector2 at, Vector2 stake, Vector2 gapOut, Vector2 toCam, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.GoatLeadIn, t0, (gapOut + stake) * 0.5f) { holdFocus = true };
            int m = s.Add(kid);
            s.p0 = gapOut; s.p1 = stake;
            var by = stake + Unit(at - stake, toCam) * 0.06f;
            float t = WalkTime(at, by, KidWalk);
            s.Part(m, 0f, t, by, stake, DollStyle.Stand, null, PropKind.None, KidWalk);
            s.Part(m, t, t + 1f, by, stake, DollStyle.Stand, (ref DollPose p, float u, float l) => { KneelPose(ref p, u, l); FiddleHandsPose(ref p, u, l); }); t += 1f;
            s.a = t;
            var stop = gapOut + Unit(gapOut - stake, toCam) * 0.03f;
            float w = WalkTime(by, stop, LeadWalk);
            s.Part(m, t, t + w, stop, stop + (stop - by), DollStyle.Stand, LeadPose, PropKind.None, LeadWalk).poseWalking = true; t += w;
            s.Part(m, t, t + 1.2f, stop, gapOut, DollStyle.Stand, FiddleHandsPose); // the rope off, she goes in
            s.b = t + 0.3f; t += 1.2f;
            Go(s, m, t, 1f, stop + toCam * 0.3f, stop + toCam, KidWalk);
            return s;
        }

        /// <summary>B95.e: two kids crouch near the goat kid (out grazing by its mother, <paramref name="goatKid"/>); it hops sideways away
        /// (to <see cref="CampScene.p0"/>), they chase it a few steps, laugh, and it goes back to its mother. a: the hop away; b: it goes back.</summary>
        public static CampScene KidChase(int kidA, int kidB, Vector2 atA, Vector2 atB, Vector2 goatKid, Vector2 away, Vector2 toCam, float t0)
        {
            away = Unit(away, Vector2.right); toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.GoatKidChase, t0, goatKid) { holdFocus = true };
            var side = new Vector2(-away.y, away.x);
            s.p0 = goatKid + away * 0.24f; // the dolls are big beside it: room to be seen
            float t = 0f;
            for (int i = 0; i < 2; i++)
            {
                int m = s.Add(i == 0 ? kidA : kidB);
                var from = i == 0 ? atA : atB;
                var near = goatKid + toCam * 0.15f + side * (i == 0 ? 0.07f : -0.07f);
                float w = WalkTime(from, near, KidWalk);
                s.Part(m, 0f, w, near, goatKid, DollStyle.Stand, null, PropKind.None, KidWalk);
                t = Mathf.Max(t, w);
            }
            for (int m = 0; m < 2; m++) { float w = s.parts[m][0].to; if (w < t) s.Part(m, w, t, s.parts[m][0].pos, goatKid, DollStyle.Stand); }
            for (int m = 0; m < 2; m++) s.Part(m, t, t + 1.5f, s.parts[m][0].pos, goatKid, DollStyle.Crouch, CrouchPose);
            t += 1.5f;
            s.a = t;
            for (int m = 0; m < 2; m++)
            {
                var chase = s.p0 + toCam * 0.14f + side * (m == 0 ? 0.06f : -0.06f);
                float w = Mathf.Max(0.6f, WalkTime(s.parts[m][0].pos, chase, KidRun));
                var p = s.Part(m, t + 0.2f, t + 0.2f + w, chase, s.p0, DollStyle.Stand, null, PropKind.None, KidRun); p.run = true;
                s.Part(m, t + 0.2f + w, t + 2f + w, chase, s.p0, DollStyle.Laugh);
                s.b = Mathf.Max(s.b, t + 1.2f + w);
                Go(s, m, t + 2f + w, 1f, chase + toCam * 0.3f + side * (m == 0 ? 0.1f : -0.1f), chase + toCam, KidWalk);
            }
            return s;
        }

        /// <summary>AnimBench and AnimLab: a pose by name (the clips' <c>"pose"</c>), null when unknown.</summary>
        public static CampPoseFn PoseOf(string name) => name switch
        {
            "Milk" => MilkPose, "MilkOn" => MilkOnPose, "MilkUp" => MilkUpPose, "ShooAside" => ShooAsidePose, "Lead" => LeadPose, "StakeTap" => StakeTapPose, "FeedOverRail" => FeedOverRailPose,
            _ => null
        };
    }
}
