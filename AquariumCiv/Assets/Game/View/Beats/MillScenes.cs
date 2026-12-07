// #930 (docs/design/animation-specs.md B89, signed off 2026-12-07): people use the new mills (#924). The miller walks the post mill's tail
// pole round and the whole body turns into the wind (B89.a.1, kids help: a.2); the town's miller cranks the smock's cap round from the stage
// (a.3); the cloths are set on the sails at dawn and furled at dusk (b.1, b.2); village kids sit on the post mill's bottom rung and, now and
// then, one climbs to the 3rd (c.1, c.2). Pure builders (the #692 kit): a CampScene for the people and a MillPlan for the mill (its body's
// turn, the sails held and crept a quarter at a time, each cloth's set), which WindView plays in the box and AnimBench (Tools/AnimBench
// src/MillClip.cs, "millScene") plays offline, so both show the same thing. Every spot is a number of the mill as drawn
// (View/Pieces.Mills.Consts.cs): the lot's middle is the post, the lot's -z the front where the sails are. Every number [est] until the
// owner's clip review.
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;

namespace AquariumCiv.View
{
    /// <summary>#930: the mills' spots and rules (B89.0, B89.1), in the mill's own space (x right, z back, the post at the origin).</summary>
    public static class MillGeo
    {
        // ---------------- turning (B89.a)
        /// <summary>B89.1: the miller turns the mill when the wind is this many degrees off its facing; a turn is this many degrees (owner
        /// 2026-12-07: 20-40, and it stays turned).</summary>
        public const float SwingAt = 35f, TurnMin = 20f, TurnMax = 40f;
        /// <summary>The turn a mill needs for a wind <paramref name="off"/> degrees off its facing (signed: the way round).</summary>
        public static float TurnFor(float off) => Mathf.Sign(off) * Mathf.Clamp(Mathf.Abs(off), TurnMin, TurnMax);

        /// <summary>The tail pole's end on the ground plan (the lot's x, z) and its radius about the post (0.18: the lot's half width).</summary>
        public static Vector2 PoleEnd => new(Pieces.PostTailEnd.x, Pieces.PostTailEnd.z);
        public static float PoleR => PoleEnd.magnitude;
        /// <summary>The push bar across the pole's end (the mesh's box, R3.RZ(-40): along (sin 40, cos 40) on the ground plan, 0.05 long, 0.1
        /// up). The miller's hands go on its outer half, a kid's on its middle (B89.0: "a helper's spot beside him", B89.a.2 "0.05 inside him").</summary>
        public static readonly Vector2 BarDir = new(0.6428f, 0.7660f);
        public const float BarHalf = 0.025f, BarY = 0.1f;
        public static Vector2 MillerHands => PoleEnd + BarDir * (BarHalf * 0.8f);
        public static Vector2 KidHands => PoleEnd - BarDir * (BarHalf * 0.2f);
        /// <summary>How far in front of the doll its hands are on the bar (the push's arms and lean, measured in AnimBench) and, for a second kid,
        /// how far behind the miller it pushes on his back.</summary>
        public const float PushReach = 0.12f, KidReach = 0.088f, BackPush = 0.075f;
        public const float PushArm = 100f, PushLean = 25f, KidPushArm = 130f, KidPushLean = 30f, KidBackArm = 82f;
        /// <summary>The walk round: the miller's top pace on the circle (above the 0.05 u/s a doll walks at, so the steps never slide: short
        /// steps, DollMotion.Cadence's slowest), and the share of the push spent getting the mill moving and stopping it.</summary>
        public const float PushSpeed = 0.058f, PushRamp = 0.07f, PushSample = 0.2f;
        /// <summary>How long after the pushers start the body follows (PeopleView walks a doll toward its part's spot a little behind it).</summary>
        public const float Gives = 0.12f;

        /// <summary>A point of the lot (<paramref name="local"/>: the mill's own x, z) on the ground, the lot's middle at <paramref name="post"/>,
        /// turned by <paramref name="yaw"/> degrees as Quaternion.Euler(0, yaw, 0) turns it (the box's piece yaw).</summary>
        public static Vector2 At(Vector2 post, float yaw, Vector2 local) => post + Rot(local, yaw);
        public static Vector2 Rot(Vector2 v, float yaw)
        {
            float r = yaw * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r);
            return new Vector2(v.x * c + v.y * s, -v.x * s + v.y * c);
        }
        /// <summary>The mill's front (where the sails are) for a body yaw.</summary>
        public static Vector2 Front(float yaw) => Rot(new Vector2(0f, -1f), yaw);

        /// <summary>Where a pusher stands and faces (the mill's own axes) for a turn whose sign is <paramref name="sign"/>.</summary>
        public struct Grip
        {
            /// <summary>The spot; the way it walks round (the circle's tangent there, unit); the pose's yaw that turns the body from that
            /// heading to face its hands (a doll walking faces along its walk: PeopleView); the hands' spot.</summary>
            public Vector2 spot, walk, hands; public float yaw;
            /// <summary>Where the body faces (the hands' way).</summary>
            public Vector2 Face => Rot(walk, yaw);
        }
        /// <summary>The spot a doll whose hands reach <paramref name="reach"/> in front of it stands to hold <paramref name="hands"/> while it
        /// walks round the post: on the circle through it, behind the hands, the body turned <see cref="Grip.yaw"/> off the walk.</summary>
        public static Grip GripAt(Vector2 hands, float reach, float sign)
        {
            float rH = hands.magnitude, phH = Mathf.Atan2(hands.x, hands.y), d = Mathf.Atan(reach / rH);
            float rP = Mathf.Sqrt(rH * rH + reach * reach), phP = phH - sign * d;
            var spot = new Vector2(Mathf.Sin(phP), Mathf.Cos(phP)) * rP;
            return new Grip { spot = spot, hands = hands, walk = new Vector2(Mathf.Cos(phP), -Mathf.Sin(phP)) * sign, yaw = sign * d * Mathf.Rad2Deg };
        }
        /// <summary>Who pushes where: 0 the miller (the bar's outer half), 1 a kid (the bar's middle), 2 a second kid (the miller's back).</summary>
        public static Grip Pusher(int who, float sign)
        {
            if (who == 0) return GripAt(MillerHands, PushReach, sign);
            if (who == 1) return GripAt(KidHands, KidReach, sign);
            var m = GripAt(MillerHands, PushReach, sign).spot;
            var spot = Rot(m, -sign * BackPush / m.magnitude * Mathf.Rad2Deg); // behind him round the circle
            float ph = Mathf.Atan2(spot.x, spot.y);
            return new Grip { spot = spot, hands = m, walk = new Vector2(Mathf.Cos(ph), -Mathf.Sin(ph)) * sign, yaw = 0f };
        }

        /// <summary>The turn's progress (0 to 1) over its time (0 to 1): a short heave to get it moving, a steady walk, a short stop
        /// (<see cref="PushRamp"/> each end).</summary>
        public static float TurnProgress(float u)
        {
            u = Mathf.Clamp01(u);
            float r = PushRamp, k = 2f * r * (1f - r);
            if (u < r) return u * u / k;
            if (u > 1f - r) return 1f - (1f - u) * (1f - u) / k;
            return (u - r * 0.5f) / (1f - r);
        }
        /// <summary>How long a post mill's push takes to turn it <paramref name="by"/> degrees (the miller's walk round at <see cref="PushSpeed"/>).</summary>
        public static float PushSeconds(float by) => Mathf.Abs(by) * Mathf.Deg2Rad * Pusher(0, 1f).spot.magnitude / (PushSpeed * (1f - PushRamp));
        /// <summary>The smock's crank (B89.a.3): its seconds per degree of the cap's turn, at least <see cref="CrankMin"/> s.</summary>
        public const float CrankPerDeg = 0.13f, CrankMin = 4f, CrankHz = 1.2f;

        // ---------------- the ladder (B89.c)
        /// <summary>The post mill's rung <paramref name="k"/> (1 the bottom) as drawn: its height and its z (the back).</summary>
        public static float RungY(int k) => Pieces.PostBodyY * (1f - RungU(k));
        public static float RungZ(int k) => Pieces.PostBodyD * 0.5f + (Pieces.PostLadderFoot.z - Pieces.PostBodyD * 0.5f) * RungU(k);
        static float RungU(int k) => (Pieces.PostLadderRungs + 1 - k) / (Pieces.PostLadderRungs + 1f);
        /// <summary>The rung seats (c.1): 1-2 kids side by side on the bottom rung, facing out; the climber's spot just behind the rungs.</summary>
        public static Vector2 RungSeat(int i, int n) => new((n < 2 ? 0f : i == 0 ? -0.026f : 0.026f), RungZ(1) + 0.014f);
        public static Vector2 RungClimb(int k) => new(0f, RungZ(k) + 0.035f);
        /// <summary>The highest rung a kid climbs (B89.1: never above the 3rd).</summary>
        public const int KidTopRung = 3;

        // ---------------- the cloths (B89.b)
        /// <summary>The cloths by the hour when no one is seen doing it (no miller, a skip): set from <see cref="SetBy"/>, furled from
        /// <see cref="FurlBy"/>. The miller's own slots: <c>OpenSails</c> 5.7-6.3 h at dawn, <c>CloseSails</c> <see cref="CloseFrom"/> to
        /// <see cref="CloseTo"/> (B89.b.2's 19.0-19.5 h moved before the first bedtimes, 19.2 h, and CampLife's last start, 18.2 h).</summary>
        public const float SetBy = 6.4f, FurlBy = 18.6f, CloseFrom = 17.4f, CloseTo = 17.9f;
        public static bool ClothsSet(float hour) => hour >= SetBy && hour < FurlBy;
        /// <summary>The sails held: the brake (eases the sails to a stop with a sail's end down), a quarter turn's creep, a cloth's set or
        /// furl (B89.b: 1.2 s, 1 s to furl), the ramp back up to the wind's pace after the last.</summary>
        public const float Brake = 2.5f, Quarter = 2f, ClothSet = 1.2f, ClothFurl = 1f, Ramp = 2f, MinCreep = 25f;
        /// <summary>The rest angle of sail 0 about the hub (Pieces.MillSails: mills.py's SAIL_TURN, the smock's 15 less).</summary>
        public static float SailRest(bool town) => Pieces.MillSailTurn - (town ? Pieces.SmockSailTurnLess : 0f);
        /// <summary>Sail <paramref name="sail"/>'s angle about the windshaft (degrees, as Quaternion.Euler(0, 0, a) turns "up") when WindView has
        /// turned the sails by <paramref name="spin"/> from their base angle <paramref name="baseAngle"/>: 180 = pointing down.</summary>
        public static float SailAngle(int sail, float spin, float baseAngle, bool town) => baseAngle - spin - SailRest(town) - 90f * sail;
        /// <summary>The spins at which a sail points straight down: every 90 degrees from this.</summary>
        public static float DownPhase(float baseAngle, bool town) => baseAngle - 180f - SailRest(town);
        /// <summary>Which sail points down (or nearest) at <paramref name="spin"/>.</summary>
        public static int DownSail(float spin, float downPhase) => (int)Mathf.Repeat(Mathf.Round((downPhase - spin) / 90f), 4f);
        /// <summary>The first spin at or after <paramref name="from"/> with a sail pointing down.</summary>
        public static float NextDown(float from, float downPhase) => from + Mathf.Repeat(downPhase - from, 90f);

        // ---------------- the smock's stage (B89.a.3, b.1)
        /// <summary>The stage's floor (<see cref="Pieces.SmockStageY"/> and its boards) and the ring people stand on (inside the rail at 0.19,
        /// outside the smock's 0.143).</summary>
        public const float StageFloor = 0.174f, StageStand = 0.166f;
        /// <summary>The door under the stage (the lot's front) and the spot outside it; the winch spot on the stage (beside the winch at the back).</summary>
        public static readonly Vector2 SmockDoor = new(0f, -0.2f), WinchSpot = new(0.06f, 0.154f), Winch = new(-0.01f, 0.152f);
        /// <summary>How long the miller is inside, climbing the stair (implied: the stage is outside) or coming down it.</summary>
        public const float StairUp = 3f, StairDown = 2.5f;
        /// <summary>The post mill's cloth spot: on the ground in front, under the sails' lowest ends (0.22 up: a grown-up's reach ~0.26).</summary>
        public static readonly Vector2 PostClothSpot = new(-0.025f, -0.225f);
    }

    /// <summary>#930: what the mill itself does in a scene (its body's turn, the sails held and crept, the cloths), on the scene's clock.
    /// Pure: WindView plays it in the box from the sails' spin and the wind at the scene's start; AnimBench the same from the clip's.</summary>
    public sealed class MillPlan
    {
        /// <summary>The body's turn: its yaw offset from the lot's (degrees) before and after, and when it turns.</summary>
        public float turn0, turn1, turnFrom = -1f, turnTo = -1f;
        /// <summary>The creak: the body settles (squash 0.98) for a moment when the push ends.</summary>
        public float creak = -1f;
        public bool town;
        /// <summary>The sails: braked from <see cref="holdAt"/> to a stop with a sail down, crept a quarter turn at each of <see cref="quarters"/>,
        /// let go at <see cref="releaseAt"/> (negative: they stay still, the cloths furled). <see cref="parkedBefore"/>: they stood still before
        /// (furled for the night).</summary>
        public float holdAt = -1f, releaseAt = -1f;
        public bool parkedBefore;
        public readonly List<float> quarters = new();
        /// <summary>Each cloth set or furled: when, which sail in order (0: the first one brought down), set or furled.</summary>
        public readonly List<(float t, int order, bool set)> cloths = new();
        public float End;

        public const float CreakSeconds = 0.08f;

        public float TurnAt(float t)
        {
            if (turnFrom < 0f) return turn0;
            return Mathf.Lerp(turn0, turn1, MillGeo.TurnProgress((t - turnFrom) / Mathf.Max(1e-3f, turnTo - turnFrom)));
        }
        public float SquashAt(float t) => creak >= 0f && t >= creak && t < creak + CreakSeconds ? 0.98f : 1f;
        public bool Turning(float t) => turnFrom >= 0f && t >= turnFrom && t < turnTo;

        float Moving(float w) => Mathf.Max(w, MillGeo.MinCreep);
        /// <summary>Where the brake stops the sails (a sail's end down), from the spin <paramref name="spin0"/> at the scene's start and the
        /// wind's pace <paramref name="w"/> (degrees a second).</summary>
        public float Stop(float spin0, float w, float downPhase)
        {
            float h = parkedBefore ? spin0 : spin0 + w * Mathf.Max(0f, holdAt);
            return MillGeo.NextDown(parkedBefore ? h : h + Moving(w) * MillGeo.Brake / 3f, downPhase);
        }

        /// <summary>The sails' spin at <paramref name="t"/> (WindView's angle: they turn with the wind before the hold, then the brake, the
        /// quarters, the ramp back up after the release).</summary>
        public float SpinAt(float t, float spin0, float w, float downPhase)
        {
            float run = parkedBefore ? 0f : w;
            if (holdAt < 0f || t < holdAt) return spin0 + run * Mathf.Max(0f, t);
            float h = spin0 + run * holdAt, stop = Stop(spin0, w, downPhase), d = stop - h;
            float a;
            float u = (t - holdAt) / MillGeo.Brake;
            if (u < 1f)
            {   // a cubic from the wind's pace to a stop on a sail down (never backwards: the stop is at least a third of the brake's run ahead)
                float v0 = run * MillGeo.Brake, u2 = u * u, u3 = u2 * u;
                return h + d * (3f * u2 - 2f * u3) + v0 * (u - 2f * u2 + u3);
            }
            a = stop;
            foreach (float q in quarters) if (t > q) a += 90f * Easing.Apply(Ease.Smooth, (t - q) / MillGeo.Quarter);
            if (releaseAt < 0f || t < releaseAt) return a;
            float r = t - releaseAt, R = MillGeo.Ramp;
            return a + (r < R ? w * r * r / (2f * R) : w * (R * 0.5f + (r - R)));
        }
        public bool Held(float t) => holdAt >= 0f && t >= holdAt && (releaseAt < 0f || t < releaseAt + MillGeo.Ramp);

        /// <summary>Sail <paramref name="sail"/>'s cloth at <paramref name="t"/> (0 furled, 1 set), from <paramref name="before"/>.</summary>
        public float ClothAt(int sail, float t, float before, float spin0, float w, float downPhase)
        {
            if (cloths.Count == 0) return before;
            int first = MillGeo.DownSail(Stop(spin0, w, downPhase), downPhase);
            float v = before;
            foreach (var c in cloths)
            {
                if ((int)Mathf.Repeat(first - c.order, 4f) != sail || t < c.t) continue;
                float len = c.set ? MillGeo.ClothSet : MillGeo.ClothFurl;
                v = Mathf.Lerp(v, c.set ? 1f : 0f, Smooth((t - c.t) / len));
            }
            return v;
        }
        /// <summary>The sail that comes down for the <paramref name="order"/>-th cloth.</summary>
        public int SailOf(int order, float spin0, float w, float downPhase) => (int)Mathf.Repeat(MillGeo.DownSail(Stop(spin0, w, downPhase), downPhase) - order, 4f);
    }

    public static class MillScenes
    {
        const int Nobody = VillageScenes.Nobody;

        // ================================================================== poses (new: B89.11)
        /// <summary>A look up at the sails (lean back 14).</summary>
        public static void LookUpPose(ref DollPose p, float t, float len) { p.lean -= 14f * In(t, 0f, 0.25f) * (1f - In(t, len - 0.2f, 0.2f)); }
        /// <summary>The push bar lifted off its rest: both arms 0 → x <see cref="MillGeo.PushArm"/> (0.3 s).</summary>
        public static void BarLiftPose(ref DollPose p, float t, float len) { float k = In(t, 0f, len); Arms(ref p, MillGeo.PushArm * k, 12f); }
        /// <summary>Leaning into the bar: arms on it, lean 0 → <see cref="MillGeo.PushLean"/>.</summary>
        public static void LeanInPose(ref DollPose p, float t, float len) { Arms(ref p, MillGeo.PushArm, 12f); p.lean += MillGeo.PushLean * In(t, 0f, len); }
        /// <summary>The push (walking round, poseWalking): both hands on the bar, leaning in, a little bob each short step (the walk's own).</summary>
        public static void PushPose(ref DollPose p, float t, float len) { Arms(ref p, MillGeo.PushArm, 12f); p.lean = MillGeo.PushLean; } // set, not added: the walk's start lean (DollMotion) would tip the hands off the bar
        /// <summary>The push with the body turned <paramref name="yaw"/> off the walk, toward the bar (MillGeo.Grip).</summary>
        public static CampPoseFn Push(float yaw) => (ref DollPose p, float t, float len) => { PushPose(ref p, t, len); p.yaw += yaw; };
        public static CampPoseFn KidPush(float yaw) => (ref DollPose p, float t, float len) => { KidPushPose(ref p, t, len); p.yaw += yaw; };
        /// <summary>A second kid pushes on the miller's back (both hands low and forward, leaning in).</summary>
        public static void KidBackPose(ref DollPose p, float t, float len) { Arms(ref p, MillGeo.KidBackArm, 14f); p.lean = MillGeo.KidPushLean; }
        /// <summary>A kid's push: both hands up on the bar, leaning in harder.</summary>
        public static void KidPushPose(ref DollPose p, float t, float len) { Arms(ref p, MillGeo.KidPushArm, 10f); p.lean = MillGeo.KidPushLean; }
        public static void KidReachPose(ref DollPose p, float t, float len) { float k = In(t, 0f, len); Arms(ref p, MillGeo.KidPushArm * k, 10f); p.lean += MillGeo.KidPushLean * k; }
        public static CampPoseFn KidReach(float arm) => (ref DollPose p, float t, float len) => { float k = In(t, 0f, len); Arms(ref p, arm * k, 10f); p.lean += MillGeo.KidPushLean * k; };
        /// <summary>The bar set down: arms and lean back to rest (0.4 s).</summary>
        public static void BarDownPose(ref DollPose p, float t, float len) { float k = 1f - In(t, 0f, len); Arms(ref p, MillGeo.PushArm * k, 12f * k); p.lean += MillGeo.PushLean * k; }
        public static void KidLetGoPose(ref DollPose p, float t, float len) { float k = 1f - In(t, 0f, len); Arms(ref p, MillGeo.KidPushArm * k, 10f * k); p.lean += MillGeo.KidPushLean * k; }
        /// <summary>New (B89.a.1): the brow wipe: the right forearm across the forehead (arm x 150, swung in z 25 → -15), the head down a little.</summary>
        public static void BrowWipePose(ref DollPose p, float t, float len)
        {
            float k = Bump(t, 0f, len), sweep = Mathf.Lerp(25f, -15f, In(t, len * 0.25f, len * 0.5f));
            p.armR = Lerp(p.armR, new Vector3(150f, 0f, sweep), Mathf.Min(1f, k * 1.6f)); p.lean += 6f * k;
        }
        /// <summary>The kid who slips: down on the bottom (seated, 0.4 s).</summary>
        public static void SlipPose(ref DollPose p, float t, float len) { float k = In(t, 0f, 0.12f); p.offset.y = -0.03f * k; p.squash = Mathf.Lerp(1f, 0.78f, k); p.lean -= 18f * Bump(t, 0f, 0.3f); }
        /// <summary>New (B89.a.3): the crank: the right arm round in a small circle (r ~0.02 at the hand) at <see cref="MillGeo.CrankHz"/>, the
        /// left on the winch's frame, a lean into each down-stroke.</summary>
        public static void CrankPose(ref DollPose p, float t, float len)
        {
            float a = t * MillGeo.CrankHz * Mathf.PI * 2f;
            p.armR = new Vector3(78f + 14f * Mathf.Sin(a), 0f, 10f + 14f * Mathf.Cos(a));
            p.armL = new Vector3(70f, 0f, -10f);
            p.lean += 10f + 5f * Mathf.Sin(a);
        }
        /// <summary>New (B89.b.1): reach up to the sail (both arms x 150 → <paramref name="up"/>), then pull the cloth down the lattice with it
        /// (the arms come down to <paramref name="down"/> as it grows), over the part.</summary>
        public static CampPoseFn ClothPull(float up, float down, bool furl) => (ref DollPose p, float t, float len) =>
        {
            float k = In(t, 0f, len);
            float x = furl ? Mathf.Lerp(down, up, k) : Mathf.Lerp(up, down, k);
            Arms(ref p, x, 8f); p.lean -= 6f;
        };
        public static CampPoseFn ReachUp(float up) => (ref DollPose p, float t, float len) => { float k = In(t, 0f, len); Arms(ref p, Mathf.Lerp(20f, up, k), 8f); p.lean -= 10f * k; };
        /// <summary>The tie at the sail's end: hands at <paramref name="at"/>, two little tugs (0.2 s each).</summary>
        public static CampPoseFn TiePose(float at) => (ref DollPose p, float t, float len) =>
        {
            float tug = Bump(t, 0f, 0.2f) + Bump(t, 0.22f, 0.2f);
            Arms(ref p, at - 10f * tug, 6f); p.lean -= 4f * tug;
        };
        /// <summary>A step back to watch the sails creep round (head up).</summary>
        public static void WatchSailsPose(ref DollPose p, float t, float len) { p.lean -= 12f * In(t, 0f, 0.3f); }
        /// <summary>On the stage (the smock): the feet on its floor.</summary>
        public static CampPoseFn OnStage(CampPoseFn inner) => (ref DollPose p, float t, float len) => { inner?.Invoke(ref p, t, len); p.lift += MillGeo.StageFloor; };

        // the ladder
        /// <summary>c.1: sat on the bottom rung, facing out: the head nods ±20 in step with the sails over the body, the legs swing (B54.k's roll).</summary>
        public static CampPoseFn RungSit(float perSail, float phase) => (ref DollPose p, float t, float len) =>
        {
            Seated(ref p); p.lift += VillageGeo.SeatLift(MillGeo.RungY(1) + 0.006f) + 0.03f;
            p.yaw += 20f * Mathf.Sin((t / perSail + phase) * Mathf.PI * 2f);
            p.lean -= 16f;
            p.roll += 5f * Mathf.Sin((t + phase) * Mathf.PI * 2f);
        };
        /// <summary>The hop onto the rung (0.3 s): up 0.05 over it, landing seated on it.</summary>
        public static void RungHopOnPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len);
            p.lift += (VillageGeo.SeatLift(MillGeo.RungY(1) + 0.006f) + 0.03f) * k + 0.05f * Bump(t, 0f, len);
            p.offset.y += -0.03f * k; p.squash = Mathf.Lerp(1f, 0.78f, k);
        }
        public static void RungHopOffPose(ref DollPose p, float t, float len)
        {
            float k = 1f - In(t, 0f, len);
            p.lift += (VillageGeo.SeatLift(MillGeo.RungY(1) + 0.006f) + 0.03f) * k + 0.03f * Bump(t, 0f, len);
            p.offset.y += -0.03f * k; p.squash = Mathf.Lerp(1f, 0.78f, k);
        }
        /// <summary>c.2: the climb from rung <paramref name="from"/> to <paramref name="to"/> (0.4 s a rung), hands and feet alternating.</summary>
        public static CampPoseFn RungClimb(int from, int to) => (ref DollPose p, float t, float len) =>
        {
            float k = In(t, 0f, len), y = Mathf.Lerp(MillGeo.RungY(from), MillGeo.RungY(to), k);
            float ph = Mathf.Sin(t / 0.4f * Mathf.PI * 2f);
            p.lift += y;
            p.armL = new Vector3(135f + 20f * ph, 0f, -8f); p.armR = new Vector3(135f - 20f * ph, 0f, 8f);
            p.lean += 8f;
        };
        /// <summary>c.2: on the 3rd rung, holding on with one hand, looking up then out over the box (a slow head turn ±40).</summary>
        public static void RungLookOutPose(ref DollPose p, float t, float len)
        {
            p.lift += MillGeo.RungY(MillGeo.KidTopRung);
            p.armL = new Vector3(140f, 0f, -8f);
            p.armR = Lerp(new Vector3(140f, 0f, 8f), new Vector3(60f, 0f, 30f), In(t, 0.6f, 0.3f));
            p.lean -= 12f * Bump(t, 0f, 1f);
            p.yaw += 40f * Mathf.Sin(Mathf.Clamp01((t - 0.8f) / Mathf.Max(0.5f, len - 1f)) * Mathf.PI * 2f);
        }
        /// <summary>c.2: the jump off the bottom rung (a hop down, arms up, a squash on landing).</summary>
        public static void RungJumpPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len * 0.7f);
            p.lift += MillGeo.RungY(1) * (1f - k) + 0.03f * Bump(t, 0f, len * 0.7f);
            p.armL = Lerp(p.armL, new Vector3(150f, 0f, -20f), Bump(t, 0f, len)); p.armR = Lerp(p.armR, new Vector3(150f, 0f, 20f), Bump(t, 0f, len));
            p.squash *= 1f - 0.12f * Bump(t, len * 0.65f, len * 0.35f);
        }

        static void Arms(ref DollPose p, float x, float z) { p.armL = new Vector3(x, 0f, -z); p.armR = new Vector3(x, 0f, z); }

        // ================================================================== B89.a.1 + a.2: into the wind (post mill)
        /// <summary>B89.a.1: the miller walks to the tail pole's end, looks up at the sails, lifts the push bar, leans in and walks the pole round
        /// <paramref name="by"/> degrees about the post (the whole body and its sails turn with it: <paramref name="plan"/>), sets the bar down,
        /// wipes the brow and looks up once more. a.2: 1-2 kids (<paramref name="kids"/>) run up and push beside him, in step; one slips and
        /// sits at the end (<paramref name="slip"/>), and they laugh. <paramref name="yaw0"/>: the body's yaw before (the lot's yaw plus its
        /// turn so far); <paramref name="turn0"/>: that turn. <see cref="CampScene.a"/>: the push starts; <see cref="CampScene.b"/>: it ends.</summary>
        public static CampScene IntoTheWind(int miller, Vector2 at, IList<int> kids, IList<Vector2> kidsAt, Vector2 post, float yaw0, float turn0, float by, bool slip, float t0, out MillPlan plan)
        {
            float sign = by >= 0f ? 1f : -1f;
            var s = new CampScene(CampUse.MillTurn, t0, post) { holdFocus = true };
            int nk = kids == null ? 0 : Mathf.Min(2, kids.Count);
            var who = new int[nk + 1]; var g = new MillGeo.Grip[nk + 1];
            who[0] = s.Add(miller); g[0] = MillGeo.Pusher(0, sign);
            for (int i = 0; i < nk; i++) { who[i + 1] = s.Add(kids[i]); g[i + 1] = MillGeo.Pusher(i + 1, sign); }
            // where each stands (at the body's yaw y) and faces its hands
            Vector2 Spot(int k, float y) => MillGeo.At(post, y, g[k].spot);
            Vector2 FaceAt(int k, float y) => Spot(k, y) + MillGeo.Rot(g[k].Face, y);
            int m = who[0];
            var end0 = MillGeo.At(post, yaw0, MillGeo.PoleEnd);
            float t = WalkTime(at, Spot(0, yaw0), Walk);
            s.Part(m, 0f, t, Spot(0, yaw0), FaceAt(0, yaw0), DollStyle.Stand, null, PropKind.None, Walk);
            float kidsIn = 0f;
            for (int i = 1; i <= nk; i++)
            {
                float kt = WalkTime(kidsAt[i - 1], Spot(i, yaw0), KidRun);
                var p = s.Part(who[i], 0f, kt, Spot(i, yaw0), FaceAt(i, yaw0), DollStyle.Stand, null, PropKind.None, KidRun); p.run = true;
                kidsIn = Mathf.Max(kidsIn, kt);
            }
            var up0 = Spot(0, yaw0) + (Spot(0, yaw0) - post); // the sails are over the body: he looks up past it
            s.Part(m, t, t + 0.6f, Spot(0, yaw0), FaceAt(0, yaw0), DollStyle.Stand, LookUpPose); t += 0.6f;
            s.Part(m, t, t + 0.3f, Spot(0, yaw0), FaceAt(0, yaw0), DollStyle.Stand, BarLiftPose); t += 0.3f;
            float lean = Mathf.Max(0.3f, kidsIn + 0.4f - t); // the kids' hands on the bar before the push
            s.Part(m, t, t + lean, Spot(0, yaw0), FaceAt(0, yaw0), DollStyle.Stand, LeanInPose); t += lean;
            for (int i = 1; i <= nk; i++)
            {
                var ps = s.parts[who[i]]; float kt = ps[ps.Count - 1].to;
                if (t - 0.4f > kt) s.Part(who[i], kt, t - 0.4f, Spot(i, yaw0), FaceAt(i, yaw0), DollStyle.Stand, LookUpPose);
                s.Part(who[i], Mathf.Max(kt, t - 0.4f), t, Spot(i, yaw0), FaceAt(i, yaw0), DollStyle.Stand, i == 1 ? KidReach(MillGeo.KidPushArm) : KidReach(MillGeo.KidBackArm));
            }
            // the push: short parts along the circle, the yaw on the plan's own clock; each faces along its walk, the pose turns the body to its hands
            plan = new MillPlan { turn0 = turn0, turn1 = turn0 + by };
            float D = MillGeo.PushSeconds(by);
            plan.turnFrom = t + MillGeo.Gives; plan.turnTo = t + D + MillGeo.Gives; s.a = t; // the mill gives a beat after the push starts (the dolls catch up their spots: PeopleView)
            int n = Mathf.Max(3, Mathf.CeilToInt(D / MillGeo.PushSample));
            for (int j = 0; j < n; j++)
            {
                float ta = t + D * j / n, tb = t + D * (j + 1) / n;
                float ya = yaw0 + by * MillGeo.TurnProgress((float)j / n), yb = yaw0 + by * MillGeo.TurnProgress((float)(j + 1) / n);
                for (int k = 0; k <= nk; k++)
                {
                    var a = Spot(k, ya); var b = Spot(k, yb);
                    var pose = k == 0 ? Push(g[0].yaw) : k == 1 ? KidPush(g[1].yaw) : KidBackPose;
                    var pp = s.Part(who[k], ta, tb, b, b + MillGeo.Rot(g[k].walk, yb), DollStyle.Stand, pose, PropKind.None, (b - a).magnitude / (tb - ta) + 1e-4f);
                    pp.poseWalking = true;
                }
            }
            t += D; s.b = t; plan.creak = t;
            float yaw1 = yaw0 + by;
            var end1 = MillGeo.At(post, yaw1, MillGeo.PoleEnd);
            s.Part(m, t, t + 0.4f, Spot(0, yaw1), FaceAt(0, yaw1), DollStyle.Stand, BarDownPose);
            s.Part(m, t + 0.4f, t + 1.0f, Spot(0, yaw1), FaceAt(0, yaw1), DollStyle.Stand, BrowWipePose);
            s.Part(m, t + 1.0f, t + 1.6f, Spot(0, yaw1), end1, DollStyle.Stand, LookUpPose);
            var away = Spot(0, yaw1) + (Spot(0, yaw1) - post).normalized * 0.3f;
            Go(s, m, t + 1.6f, 1.4f, away, away + (away - post), Walk);
            for (int i = 1; i <= nk; i++)
            {
                var ks = Spot(i, yaw1); var kf = FaceAt(i, yaw1);
                float kt = t;
                s.Part(who[i], kt, kt + 0.3f, ks, kf, DollStyle.Stand, KidLetGoPose); kt += 0.3f;
                if (slip && i == nk) { s.Part(who[i], kt, kt + 0.5f, ks, kf, DollStyle.Stand, SlipPose); kt += 0.5f; s.c = kt; }
                s.Part(who[i], kt, kt + 0.8f, ks, Spot(0, yaw1), DollStyle.Laugh, null); kt += 0.8f;
                var ka = ks + (ks - post).normalized * 0.35f + MillGeo.Rot(g[i].walk, yaw1) * 0.12f * i;
                var pr = s.Part(who[i], kt, kt + 1.2f, ka, ka + (ka - post), DollStyle.Laugh, null, PropKind.None, KidRun); pr.run = true;
            }
            plan.End = s.Length;
            return s;
        }

        // ================================================================== B89.a.3: the cap round (smock mill)
        /// <summary>B89.a.3: the town's miller goes in at the door, is up on the stage after <see cref="MillGeo.StairUp"/> s (the stair is inside),
        /// walks round to the winch and cranks it: the cap and its sails turn <paramref name="by"/> degrees about the smock, the tail pole's end
        /// sliding along the back rail; down and out of the door. <paramref name="lotYaw"/>: the lot's yaw (the stage does not turn).</summary>
        public static CampScene CapRound(int miller, Vector2 at, Vector2 post, float lotYaw, float turn0, float by, float t0, out MillPlan plan)
        {
            var s = new CampScene(CampUse.MillTurn, t0, post) { holdFocus = true };
            int m = s.Add(miller);
            var door = MillGeo.At(post, lotYaw, MillGeo.SmockDoor);
            float t = WalkTime(at, door, Walk);
            s.Part(m, 0f, t, door, post, DollStyle.Stand, null, PropKind.None, Walk);
            var spot = MillGeo.At(post, lotYaw, MillGeo.WinchSpot); var winch = MillGeo.At(post, lotYaw, MillGeo.Winch);
            s.Part(m, t, t + MillGeo.StairUp, spot, winch, DollStyle.Hidden); t += MillGeo.StairUp;
            s.Part(m, t, t + 0.6f, spot, winch, DollStyle.Stand, OnStage(LookUpPose)); t += 0.6f;
            float D = Mathf.Max(MillGeo.CrankMin, Mathf.Abs(by) * MillGeo.CrankPerDeg);
            plan = new MillPlan { town = true, turn0 = turn0, turn1 = turn0 + by, turnFrom = t, turnTo = t + D };
            s.a = t;
            s.Part(m, t, t + D, spot, winch, DollStyle.Stand, OnStage(CrankPose)); t += D;
            s.b = t; plan.creak = t;
            s.Part(m, t, t + 0.6f, spot, winch, DollStyle.Stand, OnStage(BrowWipePose)); t += 0.6f;
            s.Part(m, t, t + MillGeo.StairDown, door, post, DollStyle.Hidden); t += MillGeo.StairDown;
            var away = door + (door - post).normalized * 0.3f;
            Go(s, m, t, 1.4f, away, away + (away - post), Walk);
            plan.End = s.Length;
            return s;
        }

        // ================================================================== B89.b: the cloths
        /// <summary>B89.b.1 (<paramref name="set"/>) and b.2: the miller sets the four cloths at dawn or furls them at dusk. The post mill's from
        /// the ground in front, under the sails' lowest ends; the smock's from the stage (in at the door, up the stair). The sails are braked
        /// so one sail's end is down as the miller gets there; each cloth is pulled down the lattice (or rolled up it) and tied at the end, then
        /// the sails creep a quarter turn to bring the next one down. Set: the sails are let go to turn with the wind; furled: they stay still
        /// for the night. <paramref name="bodyYaw"/>: the body's (the cap's) yaw now. <see cref="CampScene.a"/>: the first cloth.</summary>
        public static CampScene Cloths(int miller, Vector2 at, Vector2 post, float lotYaw, float bodyYaw, bool town, bool set, float t0, out MillPlan plan)
        {
            var s = new CampScene(CampUse.MillCloths, t0, post) { holdFocus = true };
            int m = s.Add(miller);
            plan = new MillPlan { town = town, parkedBefore = set };
            var front = MillGeo.Front(bodyYaw);
            Vector2 spot, face; float t;
            if (town)
            {
                var door = MillGeo.At(post, lotYaw, MillGeo.SmockDoor);
                t = WalkTime(at, door, Walk);
                s.Part(m, 0f, t, door, post, DollStyle.Stand, null, PropKind.None, Walk);
                spot = post + front * MillGeo.StageStand; face = spot + front;
                s.Part(m, t, t + MillGeo.StairUp, spot, face, DollStyle.Hidden); t += MillGeo.StairUp;
            }
            else
            {
                spot = MillGeo.At(post, bodyYaw, MillGeo.PostClothSpot); face = spot - front;
                t = WalkTime(at, spot, Walk);
                s.Part(m, 0f, t, spot, face, DollStyle.Stand, null, PropKind.None, Walk);
            }
            plan.holdAt = Mathf.Max(0f, t - MillGeo.Brake);
            if (t < plan.holdAt + MillGeo.Brake) { var w = Wrap(town, LookUpPose); s.Part(m, t, plan.holdAt + MillGeo.Brake, spot, face, DollStyle.Stand, w); t = plan.holdAt + MillGeo.Brake; }
            // the reach: the smock's sail end passes at the stage's floor (reach out and down the lattice), the post mill's 0.22 up (reach high)
            float up = town ? 120f : 168f, down = town ? 40f : 150f, tie = town ? 45f : 160f;
            float cloth = set ? MillGeo.ClothSet : MillGeo.ClothFurl;
            s.a = t + 0.4f;
            for (int k = 0; k < 4; k++)
            {
                s.Part(m, t, t + 0.4f, spot, face, DollStyle.Stand, Wrap(town, ReachUp(set ? up : down))); t += 0.4f;
                plan.cloths.Add((t, k, set));
                s.Part(m, t, t + cloth, spot, face, DollStyle.Stand, Wrap(town, ClothPull(up, down, !set))); t += cloth;
                s.Part(m, t, t + 0.45f, spot, face, DollStyle.Stand, Wrap(town, TiePose(set ? tie : up))); t += 0.45f;
                if (k == 3) break;
                plan.quarters.Add(t + 0.15f);
                s.Part(m, t, t + MillGeo.Quarter + 0.3f, spot, face, DollStyle.Stand, Wrap(town, WatchSailsPose)); t += MillGeo.Quarter + 0.3f;
            }
            s.b = t;
            if (set) plan.releaseAt = t + 0.2f;
            s.Part(m, t, t + 0.9f, spot, face, DollStyle.Stand, Wrap(town, WatchSailsPose)); t += 0.9f;
            if (town)
            {
                var door = MillGeo.At(post, lotYaw, MillGeo.SmockDoor);
                s.Part(m, t, t + MillGeo.StairDown, door, post, DollStyle.Hidden); t += MillGeo.StairDown;
                var away = door + (door - post).normalized * 0.3f;
                Go(s, m, t, 1.4f, away, away + (away - post), Walk);
            }
            else
            {
                var away = spot + (spot - post).normalized * 0.3f + new Vector2(-front.y, front.x) * 0.15f;
                Go(s, m, t, 1.4f, away, away + (away - post), Walk);
            }
            plan.End = s.Length;
            return s;
        }

        static CampPoseFn Wrap(bool town, CampPoseFn f) => town ? OnStage(f) : f;

        // ================================================================== B89.c: kids on the ladder (post mill)
        /// <summary>B89.c.1: 1-2 kids (4+) walk to the post mill's ladder, hop onto the bottom rung and sit facing out, the head nodding with the
        /// sails, the legs swinging, <paramref name="sitFor"/> s, then hop down and run off. c.2 (<paramref name="climb"/>): the first kid (6+)
        /// gets up a third of the way in, climbs two rungs to the 3rd (never higher), holds on and looks out over the box, climbs down backwards
        /// and jumps the last rung, then sits back down. <paramref name="bodyYaw"/>: the body's yaw now (the ladder turns with it).
        /// <see cref="CampScene.a"/>: sat; <see cref="CampScene.c"/>: on the 3rd rung (−1: no climb).</summary>
        public static CampScene Ladder(IList<int> kids, IList<Vector2> at, Vector2 post, float bodyYaw, float sailDegPerSec, float sitFor, bool climb, float t0)
        {
            int n = Mathf.Min(2, kids.Count);
            var seat0 = MillGeo.At(post, bodyYaw, MillGeo.RungSeat(0, n));
            var s = new CampScene(CampUse.MillLadder, t0, seat0) { holdFocus = true, c = -1f };
            var outward = MillGeo.Rot(new Vector2(0f, 1f), bodyYaw);
            float t = 0f;
            var seats = new Vector2[n]; var foot = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                s.Add(kids[i]);
                seats[i] = MillGeo.At(post, bodyYaw, MillGeo.RungSeat(i, n));
                foot[i] = seats[i] + outward * 0.05f;
                t = Mathf.Max(t, WalkTime(at[i], foot[i], KidWalk));
            }
            for (int i = 0; i < n; i++) s.Part(i, 0f, t, foot[i], seats[i], DollStyle.Stand, null, PropKind.None, KidWalk);
            for (int i = 0; i < n; i++) s.Part(i, t, t + 0.3f, seats[i], seats[i] + outward, DollStyle.Stand, RungHopOnPose, PropKind.None, 0.25f).poseWalking = true;
            t += 0.3f; s.a = t;
            float per = 90f / Mathf.Max(8f, Mathf.Abs(sailDegPerSec));
            for (int i = 0; i < n; i++)
            {
                float tt = t;
                var sit = RungSit(per, i * 0.23f);
                if (climb && i == 0)
                {
                    float upAt = t + sitFor * 0.33f;
                    s.Part(i, tt, upAt, seats[i], seats[i] + outward, DollStyle.Sit, sit); tt = upAt;
                    var c1 = MillGeo.At(post, bodyYaw, MillGeo.RungClimb(1)); var c3 = MillGeo.At(post, bodyYaw, MillGeo.RungClimb(MillGeo.KidTopRung));
                    // stand up on the bottom rung and turn to the ladder
                    s.Part(i, tt, tt + 0.4f, c1, post, DollStyle.Stand, (ref DollPose p, float u, float l) => { p.lift += MillGeo.RungY(1); }, PropKind.None, 0.2f).poseWalking = true; tt += 0.4f;
                    float climbUp = 0.4f * (MillGeo.KidTopRung - 1);
                    s.Part(i, tt, tt + climbUp, c3, post, DollStyle.Stand, RungClimb(1, MillGeo.KidTopRung), PropKind.None, (c3 - c1).magnitude / climbUp + 0.01f).poseWalking = true; tt += climbUp;
                    s.c = tt;
                    s.Part(i, tt, tt + 3f, c3, post, DollStyle.Stand, RungLookOutPose); tt += 3f;
                    s.Part(i, tt, tt + climbUp, c1, post, DollStyle.Stand, RungClimb(MillGeo.KidTopRung, 1), PropKind.None, (c3 - c1).magnitude / climbUp + 0.01f).poseWalking = true; tt += climbUp;
                    var land = foot[i] + outward * 0.03f;
                    s.Part(i, tt, tt + 0.5f, land, post, DollStyle.Stand, RungJumpPose, PropKind.None, 0.2f).poseWalking = true; tt += 0.5f;
                    s.Part(i, tt, tt + 0.6f, land, seats[(i + 1) % n], DollStyle.Laugh); tt += 0.6f;
                    s.Part(i, tt, tt + 0.3f, seats[i], seats[i] + outward, DollStyle.Stand, RungHopOnPose, PropKind.None, 0.25f).poseWalking = true; tt += 0.3f;
                }
                float end = t + sitFor;
                if (end > tt) s.Part(i, tt, end, seats[i], seats[i] + outward, DollStyle.Sit, sit);
                tt = Mathf.Max(end, tt);
                s.Part(i, tt, tt + 0.35f, foot[i], foot[i] + outward, DollStyle.Stand, RungHopOffPose, PropKind.None, 0.2f).poseWalking = true; tt += 0.35f;
                var away = foot[i] + outward * 0.3f + new Vector2(-outward.y, outward.x) * (i == 0 ? 0.12f : -0.12f);
                var pr = s.Part(i, tt, tt + 1.2f, away, away + (away - post), DollStyle.Stand, null, PropKind.None, KidRun); pr.run = true;
            }
            return s;
        }

        // ================================================================== names (AnimLab, the tests)
        static readonly (string name, CampPoseFn fn)[] Named =
        {
            ("MillLookUp", LookUpPose), ("BarLift", BarLiftPose), ("LeanIn", LeanInPose), ("Push", PushPose), ("KidPush", KidPushPose),
            ("KidReach", KidReachPose), ("BarDown", BarDownPose), ("KidLetGo", KidLetGoPose), ("BrowWipe", BrowWipePose), ("Slip", SlipPose),
            ("Crank", CrankPose), ("WatchSails", WatchSailsPose), ("RungHopOn", RungHopOnPose), ("RungHopOff", RungHopOffPose),
            ("RungLookOut", RungLookOutPose), ("RungJump", RungJumpPose),
        };
        public static CampPoseFn PoseOf(string name) { foreach (var (n, f) in Named) if (n == name) return f; return null; }
        public static string NameOf(CampPoseFn fn) { foreach (var (n, f) in Named) if (f == fn) return n; return null; }
    }
}
