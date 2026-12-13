// #986 (docs/design/animation-specs.md B93, signed off 2026-12-12): the village supper at the long table, the pot on its cooking stand, as
// pure CampScene builders (the #692 kit) and named poses. The four new motions (the blow on the embers, the bowls laid along the table, the
// ladle banged on the pot, the forearm sweep of the snow) are the approved AnimBench clips 979-stand-light, 979-lay-bowls, 979-ladle-call
// and 979-table-snow (PoseOf names them). Every spot comes from the director (View/CampLife.SupperTable.cs): the table's
// Sim.Settle.SupperTableSpot. Every number [est] until AnimLab.
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;
using UnityEngine;
using static AquariumCiv.View.CampPose;

namespace AquariumCiv.View
{
    public static class SupperTableScenes
    {
        public const float Walk = CampScenes1.Walk, KidWalk = CampScenes1.KidWalk;
        /// <summary>The table top's height and the benches' (the B74 long table at its mesh scale).</summary>
        public const float TableTop = PropGeo.TableTop, BenchTop = PropGeo.BenchTop;
        /// <summary>Where a doll kneels at the stone ring (from the stand's middle), and where the cook stands to bang the ladle on the rim.</summary>
        public const float KneelOff = 0.13f, CallOff = 0.12f;
        /// <summary>B93.b: a kid laying bowls stands this far out from the table's middle line (just behind the bench), a side step between
        /// seats, the reach, and the wait after it; a bowl sits this far in from the table's edge.</summary>
        public const float LayOut = SupperTable.BenchOut + 0.03f, StepSeconds = 0.45f, LaySeconds = 0.36f, LayRest = 0.09f, BowlIn = 0.045f;
        /// <summary>B93.c.1: the bangs (0.3 s each, the contact 0.27 s in), the ladle held up after.</summary>
        public const int Bangs = 3;
        public const float BangEvery = 0.3f, BangHit = 0.27f, CallSeconds = 1.4f;
        /// <summary>B93.e: the forearm sweeps (0.4 s each, three), the bench's, the sit after.</summary>
        public const float SweepSeconds = 1.4f, SitSeconds = 3f;

        static Vector2 Unit(Vector2 v, Vector2 fb) => v.sqrMagnitude > 1e-6f ? v.normalized : fb;
        static float WalkTime(Vector2 a, Vector2 b, float speed) => Mathf.Clamp((b - a).magnitude / speed + 0.25f, 0.4f, 9f);
        static Vector3 G(Vector2 p, float h = 0f) => new Vector3(p.x, h, p.y);
        static float Hit(float t, float at) => t >= at && t < at + 0.1f ? 1f : 0f;
        static void Kneel(ref DollPose p, float k) { p.squash = Mathf.Lerp(p.squash, 0.72f, k); p.offset.y -= 0.03f * k; p.lean += 18f * k; }

        // ================================================================== the table's geometry (shared with the director)
        public static Vector2 Mid(in SupperTableSpot t) => new Vector2(t.x, t.z);
        public static Vector2 Along(in SupperTableSpot t) => new Vector2(t.ax, t.az);
        public static Vector2 Cross(in SupperTableSpot t) => new Vector2(t.CrossX, t.CrossZ);
        public static Vector2 Stand(in SupperTableSpot t) => new Vector2(t.standX, t.standZ);
        /// <summary>The bench side (+1 or −1 along <see cref="Cross"/>) nearer the camera.</summary>
        public static int NearSide(in SupperTableSpot t, Vector2 toCam) => Vector2.Dot(Cross(t), toCam) >= 0f ? 1 : -1;
        /// <summary>A seat's middle-line point (where its bowl goes, before the side) for row <paramref name="row"/>.</summary>
        public static Vector2 RowMid(in SupperTableSpot t, int row) => new Vector2(t.HeadX, t.HeadZ) + Along(t) * (SupperTable.SeatIn + row * SupperTable.SeatGap);
        /// <summary>Seat <paramref name="i"/> (SupperTable.Seat's order: even on the +1 bench) as a point and the point it faces.</summary>
        public static Vector2 Seat(in SupperTableSpot t, int i, out Vector2 face, out bool onBench)
        {
            SupperTable.Seat(t, i, out float x, out float z, out float fx, out float fz, out onBench);
            face = new Vector2(fx, fz);
            return new Vector2(x, z);
        }
        /// <summary>Where the bowl of seat (<paramref name="row"/>, <paramref name="side"/>) sits on the table top (x, z; y the top).</summary>
        public static Vector3 BowlAt(in SupperTableSpot t, int row, int side)
        {
            var p = RowMid(t, row) + Cross(t) * side * (0.075f - BowlIn * 0.5f);
            return new Vector3(p.x, TableTop, p.y);
        }
        /// <summary>The seat index of (row, side): SupperTable.Seat puts row r's +1 seat at 2r, its −1 seat at 2r+1.</summary>
        public static int SeatIndex(int row, int side) => row * 2 + (side > 0 ? 0 : 1);
        /// <summary>The bowl stack's spot beside the stand (B30.e's stack), on the camera's side.</summary>
        public static Vector2 StackAt(in SupperTableSpot t, Vector2 toCam) => Stand(t) + Cross(t) * NearSide(t, toCam) * 0.14f;
        /// <summary>Where the cook kneels at the stone ring (the camera's side of it, away from the table).</summary>
        public static Vector2 KneelAt(in SupperTableSpot t, Vector2 toCam)
        {
            var d = Unit(toCam * 0.8f - Along(t) * 0.6f, Vector2.down);
            return Stand(t) + d * KneelOff;
        }

        // ================================================================== the poses (named for AnimBench)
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
            "AshRake" => AshRakePose,
            "TableTap" => TableTapPose,
            _ => null,
        };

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
            p.hit = Hit(t, BlowHit);
        }
        /// <summary>The second blow's puff (s into <see cref="StandBlowPose"/>): the sparks and the embers catching.</summary>
        public const float BlowHit = 0.3f + 0.45f + 0.2f;

        /// <summary>B93.a.3: up from the kneel (0.5 s), the hands brushed on the front.</summary>
        public static void StandRisePose(ref DollPose p, float t, float len)
        {
            Kneel(ref p, 1f - In(t, 0f, Mathf.Min(0.5f, len)));
            float b = Bump(t, 0.4f, 0.5f);
            p.armL = Lerp(p.armL, new Vector3(30f, 0f, 10f), b); p.armR = Lerp(p.armR, new Vector3(30f, 0f, -10f), b);
        }

        /// <summary>B93.b: the bowl stack held in both arms before the chest (arms x 88, in), walking or standing.</summary>
        public static void BowlStackPose(ref DollPose p, float t, float len)
        {
            p.armL = new Vector3(88f, 0f, 8f); p.armR = new Vector3(88f, 0f, -8f);
        }

        /// <summary>B93.b: one bowl set at a seat: both hands, the stack in them, reach out over the bench to the table top (x 88 → 105;
        /// a lean 12), 0.36 s, and the top bowl `Pop`s onto the seat (the hit). A kid's shoulder is at the table top's height, so the
        /// reach is forward, not down.</summary>
        public static void LayBowlPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, Mathf.Min(LaySeconds, len));
            p.armL = Lerp(new Vector3(88f, 0f, 8f), new Vector3(105f, 0f, 2f), b);
            p.armR = Lerp(new Vector3(88f, 0f, -8f), new Vector3(105f, 0f, -2f), b);
            p.lean += 12f * b; p.hit = Hit(t, LayHit);
        }
        /// <summary>The bowl leaves the hands (s into <see cref="LayBowlPose"/>).</summary>
        public const float LayHit = 0.17f;

        /// <summary>B93.c.1: the ladle banged on the pot's rim three times (arm x 150 → 95, 0.3 s a bang, the contact at the low end); the
        /// left hand on the hip; a little lean into each bang; then the ladle lifted high (x 160).</summary>
        public static void LadleCallPose(ref DollPose p, float t, float len)
        {
            p.armL = new Vector3(25f, 0f, -45f);
            float u = Mathf.Repeat(t, BangEvery), n = Mathf.Floor(t / BangEvery);
            if (n >= Bangs) { p.armR = Lerp(new Vector3(95f, 0f, 10f), new Vector3(160f, 0f, 20f), In(t, 0.9f, 0.4f)); return; } // the ladle up: "supper!"
            // up over 0.2 s, down fast in 0.07, rest on the rim 0.03
            float x = u < 0.2f ? Mathf.Lerp(95f, 150f, Smooth(u / 0.2f)) : u < BangHit ? Mathf.Lerp(150f, 95f, (u - 0.2f) / 0.07f) : 95f;
            p.armR = new Vector3(x, 0f, 10f);
            p.lean += 5f * Bump(u, 0.18f, 0.12f);
            p.hit = u >= BangHit && u < BangEvery ? 1f : 0f;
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

        /// <summary>B93.e: kneeling at the stone ring, the ash raked out with a stick (arm x 70, swept z ±30, three strokes in 1.5 s); a hit
        /// at the end of each stroke (a grey puff).</summary>
        public static void AshRakePose(ref DollPose p, float t, float len)
        {
            Kneel(ref p, In(t, 0f, 0.3f) * (1f - In(t, len - 0.4f, 0.4f)));
            float u = Mathf.Repeat(t - 0.3f, 0.5f), n = Mathf.Floor((t - 0.3f) / 0.5f);
            bool raking = t >= 0.3f && n < 3f;
            p.armR = raking ? new Vector3(70f, 0f, Mathf.Lerp(30f, -30f, Smooth(u / 0.5f))) : new Vector3(40f, 0f, 10f);
            p.armL = new Vector3(45f, 0f, -20f);
            p.lean += raking ? 8f : 0f;
            p.hit = raking && u >= 0.4f && u < 0.5f ? 1f : 0f;
        }

        /// <summary>B93.d: seated on a bench, chatting across the table; now and then a tap on the table top to make a point (arm x 70, two taps
        /// at <see cref="TapAt"/> and the same again 4 s later).</summary>
        public static void TableTapPose(ref DollPose p, float t, float len)
        {
            p.lift += PropGeo.SeatLift(BenchTop);
            p.yaw += 6f * Mathf.Sin(t * 1.3f);
            float c = Mathf.Repeat(t - TapAt, 4f);
            bool tapping = t >= TapAt && c < 0.7f;
            if (tapping)
            {
                float k = Mathf.Repeat(c, 0.35f);
                p.armR = new Vector3(k < 0.2f ? Mathf.Lerp(55f, 85f, k / 0.2f) : 70f, 0f, 8f);
                p.hit = k >= 0.2f && k < 0.28f ? 1f : 0f;
            }
            else p.armR = Lerp(p.armR, new Vector3(30f + 10f * Mathf.Sin(t * 2.1f), 0f, 10f), 0.6f);
        }
        public const float TapAt = 2.5f;

        static void OnBench(ref DollPose p, float t, float len) { p.lift += PropGeo.SeatLift(BenchTop); }

        // ================================================================== B93.a the light (work)
        /// <summary>B93.a.3: the cook kneels at the stone ring with an armful of tinder, pushes it under the pot, blows twice (sparks on the
        /// second: the embers catch, <see cref="CampScene.a"/>), gets up and looks at the pot a moment. Water and food are B30.a's, not here.</summary>
        public static CampScene StandLight(int cook, Vector2 cookAt, in SupperTableSpot t, Vector2 toCam, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var stand = Stand(t); var kneel = KneelAt(t, toCam);
            var s = new CampScene(CampUse.SupperLight, t0, stand) { holdFocus = true };
            int m = s.Add(cook);
            float u = WalkTime(cookAt, kneel, Walk);
            s.Part(m, 0f, u, kneel, stand, DollStyle.Stand, null, PropKind.Tinder, Walk);
            s.Part(m, u, u + 1.0f, kneel, stand, DollStyle.Stand, StandFeedPose, PropKind.Tinder);
            s.Fx(u + 0.75f, CampFxKind.Dust, G(stand, 0.02f), 0.4f);
            u += 1.0f;
            s.Part(m, u, u + 1.2f, kneel, stand, DollStyle.Stand, StandBlowPose);
            s.a = u + BlowHit;
            s.Fx(s.a, CampFxKind.Sparks, G(stand, 0.03f), 0.6f);
            u += 1.2f;
            s.Part(m, u, u + 0.6f, kneel, stand, DollStyle.Stand, StandRisePose);
            u += 0.6f;
            s.Part(m, u, u + 0.9f, kneel, stand, DollStyle.Look);
            return s;
        }

        // ================================================================== B93.b laying the bowls (life, the kids' job)
        /// <summary>B93.b: one or two kids take the bowl stack from beside the stand in both arms, walk to the head seat of their side (the first
        /// on the camera's side, the second on the far side, 0.7 s later), turn to the table and side-step seat to seat, a bowl laid at each
        /// (<paramref name="laid"/>: the scene second it lands and the seat), then round the table's foot and a wave. <see cref="CampScene.a"/>:
        /// the last bowl laid.</summary>
        public static CampScene LayBowls(IList<int> kids, IList<Vector2> at, in SupperTableSpot t, Vector2 toCam, int seatsASide, float t0, List<(float time, int seat)> laid)
        {
            toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.SupperBowls, t0, Mid(t)) { holdFocus = true };
            laid?.Clear();
            int near = NearSide(t, toCam), rows = Mathf.Clamp(seatsASide, 1, SupperTable.Rows(t));
            var stack = StackAt(t, toCam); var along = Along(t); var cross = Cross(t);
            var foot = Mid(t) + along * (t.len * 0.5f + 0.1f);
            s.a = 0f;
            for (int k = 0; k < kids.Count && k < 2; k++)
            {
                int m = s.Add(kids[k]);
                int side = k == 0 ? near : -near;
                float u = k * 0.7f;
                var take = stack + (at[k] - stack).normalized * 0.06f;
                if (k > 0) s.Part(m, 0f, u, at[k], stack, DollStyle.Stand);
                float w = WalkTime(at[k], take, KidWalk);
                s.Part(m, u, u + w, take, stack, DollStyle.Stand, null, PropKind.None, KidWalk); u += w;
                s.Part(m, u, u + 0.5f, take, stack, DollStyle.Crouch); u += 0.5f; // the stack up into the arms
                var tab = t; Vector2 SpotOf(int row) => RowMid(tab, row) + cross * side * LayOut;
                var first = SpotOf(0);
                w = WalkTime(take, first, KidWalk);
                s.Part(m, u, u + w, first, RowMid(t, 0), DollStyle.Stand, BowlStackPose, PropKind.None, KidWalk).poseWalking = true; u += w;
                s.Part(m, u, u + 0.4f, first, RowMid(t, 0), DollStyle.Stand, BowlStackPose); u += 0.4f; // turned to the table
                for (int r = 0; r < rows; r++)
                {
                    var spot = SpotOf(r);
                    if (r > 0)
                    {
                        var step = s.Part(m, u, u + StepSeconds, spot, RowMid(t, r), DollStyle.Stand, BowlStackPose, PropKind.None, LayOut / StepSeconds);
                        step.glide = true; step.poseWalking = true; u += StepSeconds;
                    }
                    s.Part(m, u, u + LaySeconds + LayRest, spot, RowMid(t, r), DollStyle.Stand, LayBowlPose);
                    laid?.Add((u + LayHit, SeatIndex(r, side)));
                    s.a = Mathf.Max(s.a, u + LayHit);
                    u += LaySeconds + LayRest;
                }
                // round the foot, a wave, off to play
                var round = foot + cross * side * 0.05f;
                w = WalkTime(SpotOf(rows - 1), round, KidWalk);
                s.Part(m, u, u + w, round, Mid(t), DollStyle.Stand, null, PropKind.None, KidWalk); u += w;
                s.Part(m, u, u + 1.0f, round, round + toCam, DollStyle.Wave); u += 1.0f;
                CampScenes5.Go(s, m, u, 1f, round + toCam * 0.25f + along * 0.1f, round + toCam, CampScenes1.KidRun, true);
            }
            return s;
        }

        // ================================================================== B93.c the call (work)
        /// <summary>B93.c.1: the cook bangs the ladle on the pot's rim three times and lifts it high; the people on view (<paramref name="listeners"/>)
        /// turn to the stand one after another. The supper itself is the plan's (they walk in to the benches at 18.6 h). <see cref="CampScene.a"/>:
        /// the first contact (the pot jolts at a, a + 0.3, a + 0.6).</summary>
        public static CampScene LadleCall(int cook, Vector2 cookAt, in SupperTableSpot t, Vector2 toCam, IList<int> listeners, IList<Vector2> lat, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var stand = Stand(t);
            var s = new CampScene(CampUse.SupperCall, t0, stand) { holdFocus = true };
            int m = s.Add(cook);
            var spot = stand + Unit(toCam - Along(t) * 0.5f, Vector2.down) * CallOff;
            float u = WalkTime(cookAt, spot, Walk);
            s.Part(m, 0f, u, spot, stand, DollStyle.Stand, null, PropKind.Stick, Walk);
            s.Part(m, u, u + 0.3f, spot, stand, DollStyle.Stand, null, PropKind.Stick); u += 0.3f;
            s.Part(m, u, u + CallSeconds, spot, stand, DollStyle.Stand, LadleCallPose, PropKind.Stick);
            s.a = u + BangHit;
            for (int b = 0; b < Bangs; b++) s.Fx(u + BangHit + b * BangEvery, CampFxKind.Steam, G(stand, PropGeo.PotRim), 0.25f, 2);
            float heard = u + BangHit;
            u += CallSeconds;
            s.Part(m, u, u + 0.6f, spot, stand, DollStyle.Stand, null, PropKind.Stick);
            for (int i = 0; listeners != null && i < listeners.Count; i++)
            {
                int l = s.Add(listeners[i]);
                float h = heard + 0.15f + 0.12f * i;
                s.Part(l, 0f, h, lat[i], lat[i] + toCam * 0.1f, DollStyle.Stand);
                s.Part(l, h, heard + CallSeconds + 0.4f, lat[i], stand, DollStyle.LookUp);
            }
            return s;
        }

        // ================================================================== B93.d the table on other days (life)
        /// <summary>B93.d: two old ones sit across from each other at the table's foot and chat; the first taps the table now and then.</summary>
        public static CampScene OldChat(int a, Vector2 atA, int b, Vector2 atB, in SupperTableSpot t, Vector2 toCam, float chat, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.SupperOldChat, t0, Mid(t)) { holdFocus = true };
            int rows = SupperTable.Rows(t);
            int ma = s.Add(a), mb = s.Add(b);
            var sa = Seat(t, SeatIndex(rows - 1, 1), out var fa, out _); var sb = Seat(t, SeatIndex(rows - 1, -1), out var fb, out _);
            float wa = WalkTime(atA, sa, 0.16f), wb = WalkTime(atB, sb, 0.16f), u = Mathf.Max(wa, wb);
            s.Part(ma, 0f, wa, sa, fa, DollStyle.Stand, null, PropKind.None, 0.16f);
            s.Part(mb, 0f, wb, sb, fb, DollStyle.Stand, null, PropKind.None, 0.16f);
            if (wa < u) s.Part(ma, wa, u, sa, fa, DollStyle.Sit, OnBench);
            if (wb < u) s.Part(mb, wb, u, sb, fb, DollStyle.Sit, OnBench);
            s.Part(ma, u, u + chat, sa, fa, DollStyle.Sit, TableTapPose);
            s.Part(mb, u, u + chat, sb, fb, DollStyle.Sit, (ref DollPose p, float q, float l) => { OnBench(ref p, q, l); p.yaw -= 5f * Mathf.Sin(q * 1.1f); p.armL = Lerp(p.armL, new Vector3(35f, 0f, -12f), 0.5f * Bump(Mathf.Repeat(q, 3f), 0f, 1.2f)); });
            u += chat;
            CampScenes5.Go(s, ma, u, 1f, sa + Cross(t) * 0.2f, sa + toCam, 0.16f);
            CampScenes5.Go(s, mb, u + 0.4f, 1f, sb - Cross(t) * 0.2f, sb + toCam, 0.16f);
            return s;
        }

        /// <summary>B93.d: a grown-up walking past alone sits on the bench's foot end facing the green, looks out a while, goes on.</summary>
        public static CampScene BenchRest(int who, Vector2 at, in SupperTableSpot t, Vector2 toCam, float rest, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.SupperRest, t0, Mid(t));
            int rows = SupperTable.Rows(t), side = NearSide(t, toCam);
            var seat = Seat(t, SeatIndex(rows - 1, side), out _, out _);
            var outward = seat + Cross(t) * side;
            int m = s.Add(who);
            float u = WalkTime(at, seat, Walk);
            s.Part(m, 0f, u, seat, outward, DollStyle.Stand, null, PropKind.None, Walk);
            s.Part(m, u, u + rest, seat, outward, DollStyle.Sit, OnBench);
            u += rest;
            CampScenes5.Go(s, m, u, 1f, seat + Cross(t) * side * 0.25f + Along(t) * 0.15f, outward, Walk);
            return s;
        }

        // ================================================================== B93.e the stand and the table in the cold
        /// <summary>B93.e: the first grown-up out after a snow night sweeps the table top with the forearm (three sweeps; <see cref="CampScene.a"/>
        /// the top clear), then the near bench (<see cref="CampScene.b"/> the bench clear), and sits a moment.</summary>
        public static CampScene SnowSweep(int who, Vector2 at, in SupperTableSpot t, Vector2 toCam, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.SupperSnow, t0, Mid(t)) { holdFocus = true };
            int side = NearSide(t, toCam);
            var mid = Mid(t); var cross = Cross(t); var along = Along(t);
            var spot = mid + cross * side * (SupperTable.BenchOut + 0.07f);
            int m = s.Add(who);
            float u = WalkTime(at, spot, Walk);
            s.Part(m, 0f, u, spot, mid, DollStyle.Stand, null, PropKind.None, Walk);
            s.Part(m, u, u + SweepSeconds, spot, mid, DollStyle.Stand, SnowSweepPose);
            for (int i = 0; i < 3; i++) s.Fx(u + 0.36f + i * 0.4f, CampFxKind.Steam, G(mid + along * ((i - 1) * 0.12f), TableTop + 0.01f), 0.35f, 3);
            u += SweepSeconds; s.a = u;
            s.Part(m, u, u + SweepSeconds, spot, mid, DollStyle.Stand, BenchSweepPose);
            for (int i = 0; i < 3; i++) s.Fx(u + 0.36f + i * 0.4f, CampFxKind.Steam, G(mid + cross * side * SupperTable.BenchOut + along * ((i - 1) * 0.12f), BenchTop + 0.01f), 0.3f, 2);
            u += SweepSeconds; s.b = u;
            var seat = mid + cross * side * SupperTable.BenchOut;
            s.Part(m, u, u + 0.4f, seat, seat + cross * side, DollStyle.Stand, null, PropKind.None, Walk); u += 0.4f;
            s.Part(m, u, u + SitSeconds, seat, seat + cross * side, DollStyle.Sit, OnBench); u += SitSeconds;
            CampScenes5.Go(s, m, u, 1f, seat + cross * side * 0.25f, seat + toCam, Walk);
            return s;
        }

        /// <summary>B93.e: after a winter pot supper two or three grown-ups stand round the glowing stone ring and warm their hands (B29.a's
        /// warm hands, standing), then go home one by one.</summary>
        public static CampScene WarmHands(IList<int> who, IList<Vector2> at, in SupperTableSpot t, Vector2 toCam, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var stand = Stand(t);
            var s = new CampScene(CampUse.SupperWarm, t0, stand) { holdFocus = true };
            float baseA = Mathf.Atan2(toCam.y, toCam.x);
            float u0 = 0f;
            var ms = new int[who.Count]; var spots = new Vector2[who.Count];
            for (int i = 0; i < who.Count; i++)
            {
                ms[i] = s.Add(who[i]);
                float a = baseA + (i - (who.Count - 1) * 0.5f) * 0.9f;
                spots[i] = stand + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.17f;
                float w = WalkTime(at[i], spots[i], Walk);
                s.Part(ms[i], 0f, w, spots[i], stand, DollStyle.Stand, null, PropKind.None, Walk);
                u0 = Mathf.Max(u0, w);
            }
            for (int i = 0; i < who.Count; i++)
            {
                float w = WalkTime(at[i], spots[i], Walk);
                if (w < u0) s.Part(ms[i], w, u0, spots[i], stand, DollStyle.Stand);
                float from = u0 + i * 0.4f;
                if (i > 0) s.Part(ms[i], u0, from, spots[i], stand, DollStyle.Stand);
                s.Part(ms[i], from, from + CampScenes1.WarmSeconds * 1.5f, spots[i], stand, DollStyle.Stand, (ref DollPose p, float q, float l) => CampScenes1.WarmPose(ref p, Mathf.Min(q, CampScenes1.WarmSeconds), CampScenes1.WarmSeconds));
                s.Fx(from + CampScenes1.WarmSeconds - 0.2f, CampFxKind.Steam, new Vector3(0f, 0.01f, 0f), 0.3f, 1, CampAnchor.Head, ms[i]);
                float leave = from + CampScenes1.WarmSeconds * 1.5f + i * 1.2f;
                if (i > 0) s.Part(ms[i], from + CampScenes1.WarmSeconds * 1.5f, leave, spots[i], stand, DollStyle.Stand);
                var away = spots[i] + (spots[i] - stand).normalized * 0.3f;
                CampScenes5.Go(s, ms[i], leave, 1f, away, away + (spots[i] - stand), Walk);
            }
            return s;
        }

        /// <summary>B93.e: the morning after a pot night the cook kneels at the stone ring and rakes the ash out with a stick.</summary>
        public static CampScene RakeAsh(int cook, Vector2 at, in SupperTableSpot t, Vector2 toCam, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var stand = Stand(t); var kneel = KneelAt(t, toCam);
            var s = new CampScene(CampUse.SupperRake, t0, stand);
            int m = s.Add(cook);
            float u = WalkTime(at, kneel, Walk);
            s.Part(m, 0f, u, kneel, stand, DollStyle.Stand, null, PropKind.Stick, Walk);
            s.Part(m, u, u + 2.2f, kneel, stand, DollStyle.Stand, AshRakePose, PropKind.Stick);
            for (int i = 0; i < 3; i++) s.Fx(u + 0.3f + 0.45f + i * 0.5f, CampFxKind.Dust, G(stand + (kneel - stand) * 0.4f, 0.01f), 0.35f);
            u += 2.2f;
            CampScenes5.Go(s, m, u, 1f, kneel + toCam * 0.3f, kneel + toCam, Walk);
            return s;
        }
    }
}
