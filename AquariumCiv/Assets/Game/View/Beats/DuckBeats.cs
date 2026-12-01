// #428 (docs/design/animation-specs.md B15): the ducks' scenes as pure timelines. B15.a the egg run (a gatherer wades to the nest, lifts an
// egg, the mother duck stands and charges, the gatherer runs out with the egg held high, the duck stops at the bank), B15.b the feathers (the
// fletcher picks up feathers on the bank after the moult; from the next day the arrows show white tips), B15.c the ducklings (the mother with
// 3-5 ducklings in a line, a kid copying the waddle behind them). B15.d (feeding) is #692's CampScenes4.FeedDucks.
// Pure: Mathf, Vector2/3, DollPose and the CampScene kit, so EditMode tests and AnimBench run them (View/Tests/DuckBeatsTests.cs).
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;

namespace AquariumCiv.View
{
    /// <summary>#428: what a scene's duck does in a frame (PondLife poses it; AnimBench draws it).</summary>
    public enum DuckAct { Swim, Sit, Stand, Charge, Stop, Shake, SwimBack, Waddle, Slide }

    /// <summary>#428: one frame of a scene's duck: where (box x, z), the hop above the water or ground, the facing (deg), the wings'
    /// spread (deg, 0 folded), the neck stretched (0..1), the tail's shake (deg) and whether it is on land.</summary>
    public struct DuckFrame
    {
        public Vector2 pos;
        public float hop, yaw, wing, neck, tail;
        public DuckAct act;
        public bool onLand;
    }

    public static class DuckBeats
    {
        // ================================================================== B15.a the egg run [est where the spec gives no number]
        /// <summary>Knee-deep: the doll sinks this much in the water (spec); the wade's pace (u/s) and a ring every step (s).</summary>
        public const float Sink = 0.04f, WadeSpeed = 0.12f, RingEvery = 0.35f;
        /// <summary>The nest sits this far out from the bank in the reeds [est: long enough for the spec's 0.6 u chase].</summary>
        public const float NestOut = 0.5f;
        /// <summary>The gatherer stands this far short of the nest to reach in.</summary>
        public const float Reach = 0.07f;
        /// <summary>The bend (lean 35 over 0.4 s), the duck's stand (0.2 s), the charge's wing beat (6 Hz), its hop (0.03 u every 0.25 s).</summary>
        public const float BendLean = 35f, BendSeconds = 0.4f, StandSeconds = 0.2f, FlapHz = 6f, HopH = 0.03f, HopEvery = 0.25f;
        /// <summary>The gatherer's flinch before the run, the run's pace in the water and on the bank (u/s), the knees-up bob, how far up
        /// the bank they run, and the arm holding the egg high (x 165).</summary>
        public const float Flinch = 0.25f, RunWater = 0.3f, RunLand = 0.42f, RunBob = 0.03f, RunUp = 0.3f, HeldHigh = 165f;
        /// <summary>The charge's pace (about 0.6 u in 1.5 s); the duck keeps at least this far behind the gatherer (the spec's floor is 0.05).</summary>
        public const float ChargeSpeed = 0.4f, KeepBehind = 0.09f, SpecFloor = 0.05f;
        /// <summary>At the bank: the duck stops (0.3 s), shakes its tail (0.6 s, ±25 deg at 8 Hz), swims back (u/s).</summary>
        public const float StopSeconds = 0.3f, ShakeSeconds = 0.6f, SwimBack = 0.08f;
        /// <summary>The laugh on the bank and the kids' cheer.</summary>
        public const float LaughSeconds = 2.2f;
        /// <summary>Spec rule: eggs are taken only from a nest of 3 or more (the ducks never drop below their floor, #422).</summary>
        public const int NestMin = 3;
        /// <summary>The egg's size (u) and look (white).</summary>
        public const float EggSize = 0.025f;

        static float Walk => CampScenes1.Walk;
        static float KidWalk => CampScenes1.KidWalk;
        static float WalkTime(Vector2 a, Vector2 b, float speed) => Mathf.Clamp((b - a).magnitude / speed + 0.25f, 0.4f, 7f);
        static Vector3 G(Vector2 p, float h = 0f) => new Vector3(p.x, h, p.y);
        static float YawOf(Vector2 d) => Mathf.Atan2(d.x, d.y) * Mathf.Rad2Deg;

        /// <summary>B15.a's timeline (scene seconds) and where things are. Build with <see cref="EggRun"/>.</summary>
        public sealed class EggRunPlan
        {
            public Vector2 from, bank, toWater, nest, stand, runTo, duckStart, stopAt;
            /// <summary>The gatherer reaches the bank, the nest (the wade ends), lifts the egg (the hit), the duck has stood, the flinch ends
            /// (the run starts), the bank is reached running, the run ends up the bank, the laugh ends.</summary>
            public float walkEnd, wadeEnd, liftAt, standEnd, runAt, bankAt, runEnd, laughEnd;
            /// <summary>The duck: in place on the nest, stopped at the bank, the shake ends, back on the nest.</summary>
            public float duckSettled, duckStopAt, shakeEnd, duckHome;
            /// <summary>Along the line nest → bank (u): the bank, the duck's stop.</summary>
            public float lineBank, lineStop;
            public float Length => Mathf.Max(laughEnd, duckHome);

            Vector2 Line(float s) => nest + toWater * -s; // toWater points from the bank to the water: the line runs back toward the bank

            /// <summary>The gatherer along the line (u from the nest toward the bank) while in the water or running out; the wade's too.</summary>
            public float GathererLine(float u)
            {
                float sStand = Reach, sBank = lineBank;
                if (u < walkEnd) return sBank + 0.05f;
                if (u < wadeEnd) return Mathf.Lerp(sBank, sStand, (u - walkEnd) / Mathf.Max(1e-4f, wadeEnd - walkEnd));
                if (u < runAt) return sStand;
                if (u < bankAt) return sStand + (u - runAt) * RunWater;
                return Mathf.Min(sBank + RunUp, sBank + (u - bankAt) * RunLand);
            }

            /// <summary>The gatherer's spot (box x, z) by the plan (PeopleView glides them along the parts' targets: close to this).</summary>
            public Vector2 Gatherer(float u)
            {
                if (u < walkEnd) return Vector2.Lerp(from, bank, Smooth((u) / Mathf.Max(1e-4f, walkEnd)));
                return Line(GathererLine(u));
            }

            /// <summary>The mother duck at scene second <paramref name="u"/>.</summary>
            public DuckFrame Duck(float u)
            {
                var f = new DuckFrame { act = DuckAct.Sit, pos = nest, yaw = YawOf(-toWater) };
                if (u < duckSettled)
                {   // she paddles to her nest while the gatherer walks out
                    float k = Smooth(u / Mathf.Max(1e-4f, duckSettled));
                    f.pos = Vector2.Lerp(duckStart, nest, k); f.act = DuckAct.Swim;
                    var d = nest - duckStart; if (d.sqrMagnitude > 1e-6f) f.yaw = YawOf(d);
                    if (k >= 1f) f.act = DuckAct.Sit;
                    return f;
                }
                if (u < liftAt) return f; // on the nest, facing the one wading up
                if (u < standEnd)
                {   // P2: she stands up the moment the egg comes up, wings out
                    float k = In(u, liftAt, StandSeconds);
                    f.act = DuckAct.Stand; f.wing = 60f * k; f.neck = 0.5f * k; f.hop = 0.012f * k;
                    return f;
                }
                if (u < duckStopAt)
                {   // the charge: flapping, hopping, neck out; never closer than KeepBehind to the gatherer
                    float c = u - standEnd;
                    float s = Mathf.Min(c * ChargeSpeed, Mathf.Min(GathererLine(u) - KeepBehind, lineStop));
                    f.pos = Line(Mathf.Max(0f, s)); f.act = DuckAct.Charge;
                    f.wing = 55f + 35f * Mathf.Sin(c * FlapHz * 2f * Mathf.PI);
                    f.hop = HopH * Mathf.Abs(Mathf.Sin(c / HopEvery * Mathf.PI));
                    f.neck = 1f;
                    return f;
                }
                if (u < duckStopAt + StopSeconds)
                {
                    float k = In(u, duckStopAt, StopSeconds);
                    f.pos = stopAt; f.act = DuckAct.Stop; f.wing = 55f * (1f - k); f.neck = 1f - k;
                    return f;
                }
                if (u < shakeEnd)
                {
                    float c = u - duckStopAt - StopSeconds;
                    f.pos = stopAt; f.act = DuckAct.Shake; f.tail = 25f * Mathf.Sin(c * 8f * 2f * Mathf.PI) * (1f - c / ShakeSeconds);
                    return f;
                }
                if (u < duckHome)
                {
                    float k = (u - shakeEnd) / Mathf.Max(1e-4f, duckHome - shakeEnd);
                    f.pos = Vector2.Lerp(stopAt, nest, Smooth(k)); f.act = DuckAct.SwimBack; f.yaw = YawOf(toWater);
                    return f;
                }
                return f;
            }
        }

        /// <summary>B15.a: the gatherer walks from <paramref name="from"/> to the bank, wades out to the nest (<see cref="NestOut"/> into the
        /// water from <paramref name="bank"/>), the mother paddles to her nest from <paramref name="duckStart"/> meanwhile.</summary>
        public static EggRunPlan EggRun(Vector2 from, Vector2 bank, Vector2 toWater, Vector2 duckStart)
        {
            toWater = toWater.sqrMagnitude > 1e-6f ? toWater.normalized : Vector2.up;
            var p = new EggRunPlan { from = from, bank = bank, toWater = toWater, duckStart = duckStart };
            p.nest = bank + toWater * NestOut;
            p.lineBank = NestOut;
            p.lineStop = NestOut - 0.05f;
            p.stand = p.nest - toWater * Reach;
            p.stopAt = p.nest - toWater * p.lineStop;
            p.runTo = bank - toWater * RunUp;
            p.walkEnd = WalkTime(from, bank, Walk);
            p.wadeEnd = p.walkEnd + (NestOut - Reach) / WadeSpeed;
            p.duckSettled = Mathf.Max(0.5f, Mathf.Min(p.wadeEnd - 0.8f, (duckStart - p.nest).magnitude / 0.1f + 0.5f));
            p.liftAt = p.wadeEnd + BendSeconds;
            p.standEnd = p.liftAt + StandSeconds;
            p.runAt = p.liftAt + Flinch;
            p.bankAt = p.runAt + (NestOut - Reach) / RunWater;
            p.runEnd = p.bankAt + RunUp / RunLand;
            p.laughEnd = p.runEnd + 0.3f + LaughSeconds;
            // the duck reaches its stop when its own charge or the gatherer's lead lets it
            float stopT = p.standEnd;
            for (float u = p.standEnd; u < p.standEnd + 6f; u += 0.01f)
            {
                stopT = u;
                if (Mathf.Min((u - p.standEnd) * ChargeSpeed, p.GathererLine(u) - KeepBehind) >= p.lineStop) break;
            }
            p.duckStopAt = stopT;
            p.shakeEnd = p.duckStopAt + StopSeconds + ShakeSeconds;
            p.duckHome = p.shakeEnd + p.lineStop / SwimBack;
            return p;
        }

        // ---------------------------------------------------------------- B15.a the gatherer's poses
        /// <summary>Knee-deep: sunk <see cref="Sink"/> (eased in over the first step).</summary>
        public static void WadePose(ref DollPose p, float t, float len) { p.offset.y -= Sink * In(t, 0f, 0.3f); }

        /// <summary>The bend at the nest (lean 35, 0.4 s), the right arm reaching down into the reeds; the egg comes up at 0.4 s (the hit).</summary>
        public static void BendPose(ref DollPose p, float t, float len)
        {
            p.offset.y -= Sink;
            float k = In(t, 0f, BendSeconds);
            p.lean += BendLean * k;
            p.armR = Lerp(p.armR, new Vector3(45f, 0f, 8f), k);
        }

        /// <summary>Up with the egg (lean back to 0, the arm to x 165 in 0.2 s), the flinch at the duck (a hop back, the other arm up).</summary>
        public static void LiftPose(ref DollPose p, float t, float len)
        {
            p.offset.y -= Sink;
            if (t < 0.1f) p.hit = 1f; // the egg out of the nest: the contact
            float k = In(t, 0f, 0.2f);
            p.lean += BendLean * (1f - k) - 10f * Bump(t, 0.05f, 0.25f);
            p.armR = Lerp(new Vector3(45f, 0f, 8f), new Vector3(HeldHigh, 0f, 8f), k);
            p.armL = Lerp(p.armL, new Vector3(40f, 0f, -35f), Bump(t, 0.05f, Mathf.Max(0.1f, len)));
        }

        /// <summary>The run out of the water: the egg held high, knees up (a 0.03 u bob each step), sunk while in the water.</summary>
        public static void RunWaterPose(ref DollPose p, float t, float len)
        {
            p.offset.y -= Sink * (1f - In(t, Mathf.Max(0f, len - 0.2f), 0.2f));
            RunHigh(ref p, t);
        }

        public static void RunLandPose(ref DollPose p, float t, float len) => RunHigh(ref p, t);

        static void RunHigh(ref DollPose p, float t)
        {
            p.offset.y += RunBob * Mathf.Abs(Mathf.Sin(t * 2.6f * Mathf.PI));
            p.armR = new Vector3(HeldHigh, 0f, 8f);
            p.armL = new Vector3(-25f + 50f * Mathf.Sin(t * 2.6f * Mathf.PI), 0f, -20f);
            p.lean += 8f;
        }

        /// <summary>On the bank: the egg brought down in front of the face to look at it, then the laugh.</summary>
        public static void LookAtEggPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f);
            p.armR = Lerp(new Vector3(HeldHigh, 0f, 8f), new Vector3(85f, 0f, 4f), k);
        }

        /// <summary>B15.a's scene: <paramref name="gatherer"/> does the run; <paramref name="kids"/> (0-2) watch from the bank and cheer at the end.
        /// The duck's frames are the plan's (<see cref="EggRunPlan.Duck"/>), the egg the prop <see cref="PropKind.Egg"/>.</summary>
        public static CampScene EggRunScene(int gatherer, Vector2 gatherAt, IList<int> kids, IList<Vector2> kidsAt, Vector2 bank, Vector2 toWater, Vector2 duckStart, float t0, out EggRunPlan plan)
        {
            plan = EggRun(gatherAt, bank, toWater, duckStart);
            var p = plan;
            var s = new CampScene(CampUse.EggRun, t0, p.nest - p.toWater * 0.25f) { holdFocus = true, followReach = 0.4f };
            s.p0 = p.bank; s.p1 = p.toWater;
            int g = s.Add(gatherer);
            var face = p.nest;
            s.Part(g, 0f, p.walkEnd, p.bank, face, DollStyle.Stand, null, PropKind.Basket, Walk).slot = PropSlot.Back;
            var w = s.Part(g, p.walkEnd, p.wadeEnd, p.stand, face, DollStyle.Stand, WadePose, PropKind.Basket, WadeSpeed);
            w.slot = PropSlot.Back; w.poseWalking = true;
            s.Part(g, p.wadeEnd, p.liftAt, p.stand, face, DollStyle.Stand, BendPose, PropKind.Basket).slot = PropSlot.Back;
            s.Part(g, p.liftAt, p.runAt, p.stand, face, DollStyle.Stand, LiftPose, PropKind.Egg);
            var r1 = s.Part(g, p.runAt, p.bankAt, p.bank, p.runTo, DollStyle.Stand, RunWaterPose, PropKind.Egg, RunWater);
            r1.run = true; r1.poseWalking = true;
            var r2 = s.Part(g, p.bankAt, p.runEnd, p.runTo, p.runTo - p.toWater, DollStyle.Stand, RunLandPose, PropKind.Egg, RunLand);
            r2.run = true; r2.poseWalking = true;
            s.Part(g, p.runEnd, p.runEnd + 0.3f, p.runTo, p.nest, DollStyle.Stand, LookAtEggPose, PropKind.Egg);
            s.Part(g, p.runEnd + 0.3f, p.laughEnd, p.runTo, p.nest, DollStyle.Laugh, null, PropKind.Egg);
            // a ring on the water at every step in it (the wade, the run out)
            for (float u = p.walkEnd + RingEvery * 0.5f; u < p.wadeEnd; u += RingEvery) s.Fx(u, CampFxKind.WaterRing, G(p.Gatherer(u), 0.004f), 0.5f);
            for (float u = p.runAt + 0.12f; u < p.bankAt; u += 0.2f) s.Fx(u, CampFxKind.WaterRing, G(p.Gatherer(u), 0.004f), 0.6f);
            s.Fx(p.liftAt, CampFxKind.WaterDrops, G(p.nest, 0.02f), 0.6f);
            // the kids on the bank: watch, then cheer when the gatherer is out
            var across = new Vector2(-p.toWater.y, p.toWater.x);
            for (int i = 0; i < kids.Count && i < 2; i++)
            {
                int m = s.Add(kids[i]);
                var spot = p.bank - p.toWater * 0.22f + across * (i == 0 ? 0.28f : -0.3f);
                float wk = WalkTime(kidsAt[i], spot, KidWalk);
                s.Part(m, 0f, wk, spot, p.nest, DollStyle.Stand, null, PropKind.None, KidWalk);
                s.Part(m, wk, Mathf.Max(wk + 0.1f, p.runEnd + 0.2f + 0.25f * i), spot, p.nest, DollStyle.Stand);
                s.Part(m, Mathf.Max(wk + 0.1f, p.runEnd + 0.2f + 0.25f * i), p.laughEnd, spot, p.runTo, DollStyle.Cheer);
            }
            return s;
        }

        // ================================================================== B15.b feathers to arrows
        /// <summary>3-4 feathers in 6 s: each a bend (0.3 s, the pop into the hand), up to the light (1 s), into the basket (0.1 s); a short
        /// step along the bank between them.</summary>
        public const float PickSeconds = 1.4f, PickBend = 0.3f, HoldLight = 1.0f, PickStep = 0.12f;
        public const int Feathers = 4;

        /// <summary>Bend to the ground by the bank, the right hand down.</summary>
        public static void PickPose(ref DollPose p, float t, float len)
        {
            float k = Bump(t, 0f, len * 2f);
            p.lean += 40f * k;
            p.armR = Lerp(p.armR, new Vector3(55f, 0f, 10f), k);
        }

        /// <summary>The feather held up to the light (arm x 160), the head tipped back a little.</summary>
        public static void LightPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.15f);
            p.armR = Lerp(new Vector3(55f, 0f, 10f), new Vector3(160f, 0f, 6f), k);
            p.lean -= 6f * k;
        }

        /// <summary>The feather into the basket in the left hand.</summary>
        public static void BasketPose(ref DollPose p, float t, float len)
        {
            p.armR = Lerp(new Vector3(160f, 0f, 6f), new Vector3(40f, 0f, -10f), In(t, 0f, len));
            p.armL = new Vector3(30f, 0f, -8f);
        }

        /// <summary>B15.b: the fletcher walks to the bank and picks up <see cref="Feathers"/> feathers along it, each held up to the light.</summary>
        public static CampScene FeatherScene(int fletcher, Vector2 at, Vector2 bank, Vector2 toWater, float t0)
        {
            toWater = toWater.sqrMagnitude > 1e-6f ? toWater.normalized : Vector2.up;
            var across = new Vector2(-toWater.y, toWater.x);
            var s = new CampScene(CampUse.FeatherPick, t0, bank) { holdFocus = true };
            s.p0 = bank; s.p1 = toWater;
            int m = s.Add(fletcher);
            var first = bank - toWater * 0.06f - across * 0.12f;
            float t = WalkTime(at, first, Walk);
            s.Part(m, 0f, t, first, first + toWater, DollStyle.Stand, null, PropKind.Basket, Walk);
            for (int i = 0; i < Feathers; i++)
            {
                var spot = first + across * (0.08f * i);
                if (i > 0) { s.Part(m, t, t + PickStep, spot, spot + toWater, DollStyle.Stand, null, PropKind.Basket, 0.08f / PickStep); t += PickStep; }
                s.Part(m, t, t + PickBend, spot, spot + toWater, DollStyle.Stand, PickPose, PropKind.Basket);
                s.Fx(t + PickBend, CampFxKind.WaterDrops, new Vector3(0f, 0.01f, 0f), 0.25f, 0, CampAnchor.Hand, m); // the small white pop
                s.Part(m, t + PickBend, t + PickBend + HoldLight, spot, spot + toWater, DollStyle.HoldUp, LightPose, PropKind.Feather);
                s.Part(m, t + PickBend + HoldLight, t + PickSeconds, spot, spot + toWater, DollStyle.Stand, BasketPose, PropKind.Basket);
                t += PickSeconds;
            }
            s.Part(m, t, t + 0.8f, first + across * (0.08f * (Feathers - 1)), first, DollStyle.Stand, null, PropKind.Basket);
            return s;
        }

        /// <summary>B15.b "from the next day": the hunters' arrows and quivers show white tips on view days after the one the feathers came
        /// (the sim's fletch month: a view day is a sim month).</summary>
        public static bool ArrowsWhite(long fletchedMonth, long viewDay) => fletchedMonth >= 0 && viewDay > fletchedMonth;

        // ================================================================== B15.c ducklings in a line
        /// <summary>The ducklings: each 0.025 u, 0.04 u apart, each following the one before with a 0.25 s lag; the mother waddles at this pace
        /// on land and swims a little faster.</summary>
        public const float DucklingSize = 0.025f, DucklingGap = 0.04f, DucklingLag = 0.25f, MotherLand = 0.06f, MotherWater = 0.08f;
        /// <summary>The kid follows 0.15 u behind the last duckling, copying the waddle (roll ±10 at 2 Hz, arms out z ∓60), if within 1.5 u.</summary>
        public const float KidBehind = 0.15f, KidReach = 1.5f, WaddleRoll = 10f, WaddleHz = 2f, WingArms = 60f;

        /// <summary>B15.c's path: the mother from <see cref="start"/> on land to the bank, then into the water. Arc length → spot.</summary>
        public sealed class DucklingPlan
        {
            public Vector2 start, bank, swimTo;
            public int count;
            public float landLen, waterLen, slideAt, swimEnd, kidJoin, kidStop, flapEnd, end;
            public Vector2 Dir => (bank - start).sqrMagnitude > 1e-6f ? (bank - start).normalized : Vector2.up;

            /// <summary>The spot <paramref name="s"/> u along the path (behind the start: back along the first leg).</summary>
            public Vector2 At(float s)
            {
                if (s <= landLen) return start + Dir * s;
                var d2 = swimTo - bank;
                float l2 = d2.magnitude;
                return bank + (l2 > 1e-5f ? d2 / l2 : Dir) * Mathf.Min(s - landLen, l2);
            }

            /// <summary>The mother's arc length at scene second <paramref name="u"/> (0 before the start).</summary>
            public float Mother(float u)
            {
                if (u <= 0f) return 0f;
                float land = landLen / MotherLand;
                if (u < land) return u * MotherLand;
                return Mathf.Min(landLen + waterLen, landLen + (u - land) * MotherWater);
            }

            /// <summary>Duckling <paramref name="i"/> (1 = the first behind her): where the mother was <c>0.25 i</c> s ago, <c>0.04 i</c> u further back.</summary>
            public float Duckling(int i, float u) => Mother(u - DucklingLag * i) - DucklingGap * i;

            public bool OnLand(float s) => s < landLen - 0.005f;

            /// <summary>The kid behind the last duckling (never into the water: stops at the edge).</summary>
            public float Kid(float u) => Mathf.Min(Duckling(count, u) - KidBehind, landLen - 0.04f);

            public DuckFrame Frame(int i, float u)
            {
                float s = i == 0 ? Mother(u) : Duckling(i, u);
                float ahead = i == 0 ? Mother(u + 0.1f) : Duckling(i, u + 0.1f);
                var pos = At(s);
                var d = At(Mathf.Max(ahead, s + 0.01f)) - pos;
                bool land = OnLand(s);
                var f = new DuckFrame { pos = pos, yaw = YawOf(d.sqrMagnitude > 1e-8f ? d : Dir), onLand = land, act = land ? DuckAct.Waddle : DuckAct.Swim };
                if (!land && s - landLen < 0.05f) { f.act = DuckAct.Slide; f.hop = -0.01f * (s - landLen) / 0.05f; }
                if (land) f.hop = 0.004f * Mathf.Abs(Mathf.Sin((u + i * 0.13f) * 4f * Mathf.PI));
                return f;
            }
        }

        public static DucklingPlan Ducklings(Vector2 start, Vector2 bank, Vector2 toWater, int count)
        {
            toWater = toWater.sqrMagnitude > 1e-6f ? toWater.normalized : Vector2.up;
            var p = new DucklingPlan { start = start, bank = bank, swimTo = bank + toWater * 0.3f, count = Mathf.Clamp(count, 3, 5) };
            p.landLen = (bank - start).magnitude;
            p.waterLen = 0.3f;
            p.slideAt = p.landLen / MotherLand;
            // the kid joins once the line is out on the bank behind her, and stops when the last duckling slides in
            p.kidJoin = DucklingLag * p.count + 0.5f;
            float lastIn = p.slideAt + DucklingLag * p.count + (DucklingGap * p.count) / MotherWater;
            for (float u = p.slideAt; u < p.slideAt + 10f; u += 0.02f) { lastIn = u; if (p.Duckling(p.count, u) >= p.landLen) break; }
            p.kidStop = lastIn;
            p.flapEnd = p.kidStop + 0.4f + 1.0f;
            p.swimEnd = Mathf.Max(p.flapEnd, p.slideAt + p.waterLen / MotherWater + DucklingLag * p.count + 1.5f);
            p.end = p.swimEnd;
            return p;
        }

        /// <summary>The waddle laid over a part that starts <paramref name="since"/> s into the follow (one clock over the many short parts).</summary>
        public static CampPoseFn Waddle(float since) => (ref DollPose p, float t, float len) => WaddlePose(ref p, t + since, len);

        /// <summary>The kid copying the waddle: the body rolls ±10° at 2 Hz, the arms out like wings (z ∓60); <paramref name="t"/> is seconds into the follow.</summary>
        public static void WaddlePose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f);
            p.roll += WaddleRoll * Mathf.Sin(t * WaddleHz * 2f * Mathf.PI) * k;
            p.armL = Lerp(p.armL, new Vector3(10f, 0f, -WingArms), k);
            p.armR = Lerp(p.armR, new Vector3(10f, 0f, WingArms), k);
        }

        /// <summary>At the water's edge the kid flaps the arms twice (z ∓60 ↔ ∓20, 1 s).</summary>
        public static void FlapPose(ref DollPose p, float t, float len)
        {
            float flap = 0.5f + 0.5f * Mathf.Cos(Mathf.Clamp01(t / 1f) * 2f * 2f * Mathf.PI);
            float z = Mathf.Lerp(20f, WingArms, t < 1f ? flap : 1f);
            p.armL = new Vector3(10f, 0f, -z); p.armR = new Vector3(10f, 0f, z);
        }

        /// <summary>B15.c's scene: <paramref name="kid"/> walks up behind the line and waddles after it to the edge; <paramref name="laugher"/>
        /// (optional, a kid) watches and laughs. The ducks' frames are the plan's (<see cref="DucklingPlan.Frame"/>).</summary>
        public static CampScene DucklingScene(int kid, Vector2 kidAt, int laugher, Vector2 laugherAt, Vector2 start, Vector2 bank, Vector2 toWater, int count, float t0, out DucklingPlan plan)
        {
            plan = Ducklings(start, bank, toWater, count);
            var p = plan;
            var s = new CampScene(CampUse.DucklingLine, t0, Vector2.Lerp(start, bank, 0.6f)) { holdFocus = true };
            s.p0 = bank; s.p1 = toWater;
            int m = s.Add(kid);
            var joinAt = p.At(p.Kid(p.kidJoin));
            // the kid comes up behind the line (a little before it is there) and follows, part by part
            s.Part(m, 0f, p.kidJoin, joinAt, p.At(p.Duckling(p.count, p.kidJoin)), DollStyle.Stand, null, PropKind.None, KidWalk);
            const float step = 0.4f;
            for (float u = p.kidJoin; u < p.kidStop - 1e-3f; u += step)
            {
                float b = Mathf.Min(p.kidStop, u + step);
                var to = p.At(p.Kid(b));
                var part = s.Part(m, u, b, to, to + p.Dir, DollStyle.Stand, Waddle(u - p.kidJoin), PropKind.None, Mathf.Max(MotherLand * 1.15f, 0.05f));
                part.poseWalking = true;
            }
            var edge = p.At(p.Kid(p.kidStop));
            s.Part(m, p.kidStop, p.kidStop + 0.4f, edge, p.swimTo, DollStyle.Stand, Waddle(p.kidStop - p.kidJoin));
            s.Part(m, p.kidStop + 0.4f, p.flapEnd, edge, p.swimTo, DollStyle.Stand, FlapPose);
            if (laugher != VillageScenes.Nobody)
            {
                int l = s.Add(laugher);
                var across = new Vector2(-p.Dir.y, p.Dir.x);
                var spot = Vector2.Lerp(start, bank, 0.5f) + across * 0.3f;
                float wk = WalkTime(laugherAt, spot, KidWalk);
                s.Part(l, 0f, wk, spot, joinAt, DollStyle.Stand, null, PropKind.None, KidWalk);
                s.Part(l, wk, Mathf.Max(wk + 0.1f, p.kidJoin + 1f), spot, joinAt, DollStyle.Stand);
                s.Part(l, Mathf.Max(wk + 0.1f, p.kidJoin + 1f), p.flapEnd, spot, edge, DollStyle.Laugh);
            }
            return s;
        }

        // ================================================================== the ambient line (PondLife, outside the scene)
        /// <summary>The point <paramref name="dist"/> u back along <paramref name="trail"/> (newest first, the mother's recent spots).</summary>
        public static Vector2 TrailPoint(IList<Vector2> trail, float dist)
        {
            if (trail == null || trail.Count == 0) return Vector2.zero;
            for (int i = 1; i < trail.Count; i++)
            {
                float l = (trail[i] - trail[i - 1]).magnitude;
                if (dist <= l) return Vector2.Lerp(trail[i - 1], trail[i], l > 1e-6f ? dist / l : 0f);
                dist -= l;
            }
            return trail[trail.Count - 1];
        }
    }
}
