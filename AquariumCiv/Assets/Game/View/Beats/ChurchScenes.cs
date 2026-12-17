// #861 (docs/design/animation-specs.md B83.a-d): the church's beats, as pure CampScene builders (the #692 kit): dressing the church for a big
// day and taking it down next morning, the service seen from outside (in, the kid who slips out and is fetched, the stream out and the
// chat), the long table carried out in two halves with its benches and bowls, the ones who wait outside, and the wedding at the church
// (two rows, in, out, petals, the ring dance). Every spot comes from the director (the church's door on the ground and the way out of it
// toward the church square). What a beat shows on the church or in the hands (the garland, the bunting, the poles, the door swinging, the
// notes, the table halves, the petals) is a ChurchFx effect the director draws. Every pose is a named static method (PoseOf / NameOf), so
// AnimBench clips step the same timelines (Tools/AnimBench/clips/861-*, generated from these builders by Tools/AnimBench.Tests/ChurchClipTests).
// Every number [est].
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;

namespace AquariumCiv.View
{
    /// <summary>#861: what a <see cref="CampFxKind.Village"/> effect of a church scene does (its count is <see cref="ChurchGeo.FxBase"/> + this).
    /// The effect's <see cref="CampFx.scale"/> carries the value named below; <see cref="CampFx.member"/> who does it.</summary>
    public enum ChurchFx
    {
        None,
        /// <summary>B83.a: the garland is lifted and slung between the two carriers' hands (members: the two; drawn between their hands until <see cref="GarlandUp"/>).</summary>
        GarlandCarry,
        /// <summary>B83.a: the garland pops onto the door frame (the hit). It stays until <see cref="GarlandDown"/>.</summary>
        GarlandUp,
        /// <summary>B83.a: the kid's flowers tucked into the garland's middle.</summary>
        FlowersTucked,
        /// <summary>B83.a: a bunting pole goes up (value 0: the left one, 1: the right one, seen from the square), <see cref="ChurchGeo.PoleOut"/> from the door.</summary>
        PoleUp,
        /// <summary>B83.a: the bunting unrolls from the tower to pole (value) over <see cref="ChurchGeo.BuntingSeconds"/>, behind the walker (member).</summary>
        BuntingOut,
        /// <summary>B83.a: the two lanterns hung at the door.</summary>
        LanternsUp,
        /// <summary>B83.a next morning: the garland taken down (into the basket), the bunting rolled in (value: which), a pole down (value), the lanterns off.</summary>
        GarlandDown, BuntingIn, PoleDown, LanternsDown,
        /// <summary>B83.b: the door swings open (80 deg over 0.5 s); shut again. The windows' light follows "anyone inside" (the director's own count).</summary>
        DoorOpen, DoorShut,
        /// <summary>B83.b/d: a song: notes rise from the door (and the windows).</summary>
        Notes,
        /// <summary>B83.c: a table half lifted at the door (value: which half, 0 or 1; members carry it between them), set down end to end (the hit).</summary>
        HalfLift, HalfDown,
        /// <summary>B83.c: a bench set down (value 0..3); a bowl set on the table (value: which).</summary>
        BenchDown, BowlDown,
        /// <summary>B83.d: a handful of petals thrown over the pair (at: where they land).</summary>
        Petals,
    }

    /// <summary>#861: sizes for the church's beats (box units) [est].</summary>
    public static class ChurchGeo
    {
        /// <summary>The fx count base, so church effects never read as a <see cref="VillageFx"/> or a <see cref="MarketFx"/> (100).</summary>
        public const int FxBase = 200;
        /// <summary>B83.a: the door frame's top (Pieces.Church: the door box is 0.16 u tall, from 0.02 u) and the garland's half width.</summary>
        public const float FrameTop = 0.18f, GarlandHalf = 0.07f;
        /// <summary>B83.a: the dressers stand this far out from the door, the garland's ends this far to each side; the poles 0.4 u out each side.</summary>
        public const float DressOut = 0.06f, DressSide = 0.075f, PoleOut = 0.4f, PoleFront = 0.12f;
        /// <summary>B83.a: the bunting unrolls over this long (2 s each).</summary>
        public const float BuntingSeconds = 2f;
        /// <summary>B83.b: a step through the door (the doll is hidden this far inside), the gap between two going in (one at a time).</summary>
        public const float Inside = 0.05f, InGap = 0.5f, OutGap = 0.3f;
        /// <summary>B83.b: the service inside (a church day's first part is <see cref="ShortInside"/>), the kid comes out after <see cref="KidOutAfter"/>.</summary>
        public const float InsideFor = 22f, ShortInside = 6f, KidOutAfter = 6f;
        /// <summary>B83.b: the latecomer's pace (walk × 1.6).</summary>
        public const float Hurry = CampScenes1.Walk * 1.6f;
        /// <summary>B83.b: the chat after (10–20 s).</summary>
        public const float ChatMin = 10f, ChatMax = 20f;
        /// <summary>B83.c: the wait outside: a loose row 0.1 u apart.</summary>
        public const float RowGap = 0.1f;
        /// <summary>B83.d: the path between the two rows (0.15 u), the rows' spacing along it, the dance ring's radius and its centre's distance out.</summary>
        public const float Aisle = 0.15f, RowStep = 0.13f, DanceR = 0.32f, DanceOut = 0.55f;
        /// <summary>B83.d: the beats' lengths (wait, in, inside, out, dance).</summary>
        public const float WedWait = 6f, WedIn = 6f, WedInside = 4f, WedOut = 4f, WedDance = 8f;
    }

    public static class ChurchScenes
    {
        const int Nobody = VillageScenes.Nobody;

        static void Do(CampScene s, float t, ChurchFx what, Vector2 at, float h = 0f, int member = -1, float value = 0f) =>
            s.Fx(t, CampFxKind.Village, G(at, h), value, ChurchGeo.FxBase + (int)what, CampAnchor.Ground, member);

        /// <summary>The church effect an fx carries (None: not a church one).</summary>
        public static ChurchFx FxOf(CampFx f) => f.kind == CampFxKind.Village && f.count >= ChurchGeo.FxBase && f.count < ChurchGeo.FxBase + 100 ? (ChurchFx)(f.count - ChurchGeo.FxBase) : ChurchFx.None;

        static float H(int a, int b, int salt) => BeatHash.U01(a, b, 8610 + salt);
        static Vector2 Side(Vector2 front) => new Vector2(-front.y, front.x);

        // ================================================================== the poses (named for AnimBench)
        /// <summary>B83.a (B27's pair carry): the garland slung between two, arms forward and down (x 70), a little lean back.</summary>
        public static void GarlandCarryPose(ref DollPose p, float t, float len)
        {
            p.armL = Lerp(p.armL, new Vector3(70f, 0f, -10f), 0.9f); p.armR = Lerp(p.armR, new Vector3(70f, 0f, 10f), 0.9f); p.lean -= 4f;
        }
        /// <summary>B83.a beat 2: reach up at the door frame (arms x 165, on tiptoe, 0.6 s); the garland pops on at 0.45 of it (the hit).</summary>
        public static void ReachUpPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.25f) * (1f - In(t, len - 0.12f, 0.12f));
            p.armL = Lerp(p.armL, new Vector3(165f, 0f, -8f), u); p.armR = Lerp(p.armR, new Vector3(165f, 0f, 8f), u);
            p.offset.y += 0.012f * u; p.lean -= 6f * u;
            if (t >= len * 0.45f && t < len * 0.62f) p.hit = 1f;
        }
        /// <summary>B83.a beat 3: the kid holds the flowers up (arm x 140), on tiptoe.</summary>
        public static void HandUpPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.2f) * (1f - In(t, len - 0.15f, 0.15f));
            p.armR = Lerp(p.armR, new Vector3(140f, 0f, 4f), u); p.offset.y += 0.01f * u;
        }
        /// <summary>B83.a beat 3: the bunch tucked into the garland's middle (arm x 160, a squash as it goes in: the hit).</summary>
        public static void TuckPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.25f) * (1f - In(t, len - 0.15f, 0.15f));
            p.armR = Lerp(p.armR, new Vector3(160f, 0f, 6f), u); p.offset.y += 0.01f * u;
            float b = Bump(t, len * 0.45f, len * 0.3f);
            p.squash = 1f - 0.08f * b;
            if (t >= len * 0.5f && t < len * 0.65f) p.hit = 1f;
        }
        /// <summary>B83.a beat 4: a pole stood up and pushed into the ground (both hands x 110 → 90, a squash at the plant: the hit).</summary>
        public static void PoleRaisePose(ref DollPose p, float t, float len)
        {
            float k = t / Mathf.Max(0.05f, len);
            p.armL = Lerp(new Vector3(60f, 0f, -6f), new Vector3(120f, 0f, -6f), Smooth(k * 1.6f)); p.armR = Lerp(new Vector3(60f, 0f, 6f), new Vector3(110f, 0f, 6f), Smooth(k * 1.6f));
            float b = Bump(t, len * 0.6f, len * 0.3f);
            p.squash = 1f - 0.1f * b; p.lean += 10f * b;
            if (t >= len * 0.68f && t < len * 0.8f) p.hit = 1f;
        }
        /// <summary>B83.a beat 4: walking the bunting line out, one arm up holding it (x 130), looking back at it (walking too).</summary>
        public static void LineOutPose(ref DollPose p, float t, float len)
        {
            p.armR = Lerp(p.armR, new Vector3(130f, 0f, 10f), In(t, 0f, 0.2f)); p.yaw += 15f * Mathf.Sin(t * 1.5f);
        }
        /// <summary>B83.a: a hand steadying a pole (arm x 100), a look up along the line.</summary>
        public static void HoldPolePose(ref DollPose p, float t, float len) { p.armL = Lerp(p.armL, new Vector3(100f, 0f, -4f), In(t, 0f, 0.3f)); p.lean -= 5f; }
        /// <summary>B83.a: the priest at the door, hands together, a nod now and then.</summary>
        public static void WatchPose(ref DollPose p, float t, float len)
        {
            p.armL = Lerp(p.armL, new Vector3(45f, 0f, 30f), 0.9f); p.armR = Lerp(p.armR, new Vector3(45f, 0f, -30f), 0.9f);
            p.lean += 6f * Bump(Mathf.Repeat(t, 3.2f), 2.4f, 0.6f); p.yaw += 10f * Mathf.Sin(t * 0.6f);
        }
        /// <summary>Into the basket / out of it (a crouch, arms down x 60: the hit as it goes in).</summary>
        public static void BasketDropPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.squash = 1f - 0.15f * b; p.lean += 25f * b; p.armR = Lerp(p.armR, new Vector3(60f, 0f, 6f), b);
            if (t >= len * 0.45f && t < len * 0.6f) p.hit = 1f;
        }
        /// <summary>B83.b: the latecomer's small hop at the step.</summary>
        public static void StepHopPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.offset.y += 0.02f * b; p.squash = 1f - 0.06f * Bump(t, len * 0.8f, len * 0.2f); p.lean += 8f;
        }
        /// <summary>B83.b: sitting on the step, legs swinging, looking about.</summary>
        public static void StepSitPose(ref DollPose p, float t, float len)
        {
            Seated(ref p); p.lean += 6f * Mathf.Sin(t * 3.4f); p.yaw += 20f * Mathf.Sin(t * 0.9f);
        }
        /// <summary>B83.b: the parent bends and takes the kid's hand (arm x 50 down, lean 15).</summary>
        public static void TakeHandPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.3f);
            p.armR = Lerp(p.armR, new Vector3(50f, 0f, 20f), u); p.lean += 15f * Bump(t, 0f, len);
        }
        /// <summary>B83.b: the kid held by the hand (arm up x 60 toward the parent).</summary>
        public static void HeldHandPose(ref DollPose p, float t, float len) { p.armL = Lerp(p.armL, new Vector3(60f, 0f, -25f), In(t, 0f, 0.2f)); }
        /// <summary>B83.c (P6): waiting outside, the weight shifting from foot to foot; three phases so a row is never in step.</summary>
        public static void WaitShiftAPose(ref DollPose p, float t, float len) => Shift(ref p, t, 0f, 2.6f);
        public static void WaitShiftBPose(ref DollPose p, float t, float len) => Shift(ref p, t, 1.1f, 3.1f);
        public static void WaitShiftCPose(ref DollPose p, float t, float len) => Shift(ref p, t, 2.0f, 2.2f);
        static void Shift(ref DollPose p, float t, float phase, float period)
        {
            float w = Mathf.Sin((t + phase) * Mathf.PI * 2f / period);
            p.roll += 4f * w; p.offset.x += 0.006f * w; p.yaw += 6f * Mathf.Sin((t + phase) * 0.7f);
        }
        /// <summary>B83.c: a baby on the hip while waiting (the left arm round it, x 60), the weight shifting.</summary>
        public static void BabyHipPose(ref DollPose p, float t, float len)
        {
            p.armL = Lerp(p.armL, new Vector3(60f, 0f, 30f), 0.9f); Shift(ref p, t, 0.5f, 2.8f); p.roll -= 4f;
        }
        /// <summary>B83.c: a kid swinging on a parent's hand (the arm up x 70, a sway).</summary>
        public static void SwingOnHandPose(ref DollPose p, float t, float len)
        {
            p.armR = Lerp(p.armR, new Vector3(70f, 0f, 20f), 0.9f); p.roll += 12f * Mathf.Sin(t * 3f); p.lean -= 8f * Mathf.Abs(Mathf.Sin(t * 3f));
        }
        /// <summary>B83.c (B27): a table half carried by two, at waist height (arms x 75), a heavier walk (walking too).</summary>
        public static void HalfCarryPose(ref DollPose p, float t, float len)
        {
            p.armL = Lerp(p.armL, new Vector3(75f, 0f, -12f), 0.95f); p.armR = Lerp(p.armR, new Vector3(75f, 0f, 12f), 0.95f);
            p.squash = 0.97f; p.lean += 6f;
        }
        /// <summary>B83.c: a half set down end to end (a dip, squash 0.88, the hit as it touches).</summary>
        public static void HalfDownPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.armL = new Vector3(75f - 25f * b, 0f, -12f); p.armR = new Vector3(75f - 25f * b, 0f, 12f);
            p.squash = 1f - 0.12f * b; p.lean += 22f * b;
            if (t >= len * 0.45f && t < len * 0.6f) p.hit = 1f;
        }
        /// <summary>B83.c: a bench or the bowls carried in both arms (walking too).</summary>
        public static void ArmsCarryPose(ref DollPose p, float t, float len)
        {
            p.armL = Lerp(p.armL, new Vector3(80f, 0f, -18f), 0.95f); p.armR = Lerp(p.armR, new Vector3(80f, 0f, 18f), 0.95f);
        }
        /// <summary>B83.d: walking hand in hand (B7's hold): the near arm out and down toward the partner (L: the partner is on the left).</summary>
        public static void HoldHandLPose(ref DollPose p, float t, float len) { p.armL = Lerp(p.armL, new Vector3(25f, 0f, -38f), 0.95f); }
        public static void HoldHandRPose(ref DollPose p, float t, float len) { p.armR = Lerp(p.armR, new Vector3(25f, 0f, 38f), 0.95f); }
        /// <summary>B83.d beat 3: a kid peeking round the door frame (a lean in, the head turning).</summary>
        public static void PeekInPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.3f);
            p.lean += 24f * u; p.squash = 1f - 0.08f * u; p.yaw += 12f * Mathf.Sin(t * 2.2f) * u;
        }
        /// <summary>B83.d beat 4: a handful of petals thrown up over the pair (arm x 60 → 150 flick: the hit at the release).</summary>
        public static void PetalThrowPose(ref DollPose p, float t, float len)
        {
            float k = Mathf.Clamp01(t / Mathf.Max(0.1f, len * 0.5f));
            p.armR = Lerp(new Vector3(55f, 0f, 6f), new Vector3(150f, 0f, 6f), Smooth(k)); p.offset.y += 0.012f * Bump(t, len * 0.3f, len * 0.4f);
            if (t >= len * 0.42f && t < len * 0.55f) p.hit = 1f;
        }
        /// <summary>B83.d: clapping at the side (the priest at the dance).</summary>
        public static void ClapPose(ref DollPose p, float t, float len)
        {
            float c = Mathf.Abs(Mathf.Sin(t * 5f));
            p.armL = new Vector3(70f, 0f, 20f - 30f * c); p.armR = new Vector3(70f, 0f, -20f + 30f * c); p.offset.y += 0.004f * c;
        }
        /// <summary>B83.d beat 5: the pair in the middle of the ring, both hands held, turning (a hop on the beat).</summary>
        public static void PairTurnPose(ref DollPose p, float t, float len)
        {
            p.armL = Lerp(p.armL, new Vector3(80f, 0f, -20f), 0.9f); p.armR = Lerp(p.armR, new Vector3(80f, 0f, 20f), 0.9f);
            p.offset.y += 0.015f * Mathf.Abs(Mathf.Sin(t * Mathf.PI / 0.5f)); p.yaw += 40f * Mathf.Sin(t * 1.2f);
        }

        static readonly (string name, CampPoseFn fn)[] Poses =
        {
            ("GarlandCarry", GarlandCarryPose), ("ReachUp", ReachUpPose), ("HandUp", HandUpPose), ("Tuck", TuckPose), ("PoleRaise", PoleRaisePose),
            ("LineOut", LineOutPose), ("HoldPole", HoldPolePose), ("ChurchWatch", WatchPose), ("BasketDrop", BasketDropPose), ("StepHop", StepHopPose),
            ("StepSit", StepSitPose), ("TakeHand", TakeHandPose), ("HeldHand", HeldHandPose), ("WaitShiftA", WaitShiftAPose), ("WaitShiftB", WaitShiftBPose),
            ("WaitShiftC", WaitShiftCPose), ("BabyHip", BabyHipPose), ("SwingOnHand", SwingOnHandPose), ("HalfCarry", HalfCarryPose), ("HalfDown", HalfDownPose),
            ("ArmsCarry", ArmsCarryPose), ("HoldHandL", HoldHandLPose), ("HoldHandR", HoldHandRPose), ("PeekIn", PeekInPose), ("PetalThrow", PetalThrowPose),
            ("Clap", ClapPose), ("PairTurn", PairTurnPose),
            // the church square's benches (owner 2026-12-02): sitting is the long table's bench sit (#693 SitOn), standing on it B57.j's balance
            ("BenchSitDown", BenchSitDownPose), ("BenchSit", BenchSitPose), ("BenchNod", BenchNodPose), ("BenchStandUp", BenchStandUpPose),
            ("BenchChatL", BenchChatLPose), ("BenchChatR", BenchChatRPose), ("BenchLaugh", BenchLaughPose),
            ("BenchClimb", BenchClimbPose), ("BenchBalance", BenchBalancePose), ("BenchWave", BenchWavePose), ("BenchJump", BenchJumpPose),
            // the kit's own, used here (named so a clip can name them)
            ("ChurchCrouch", CrouchPose), ("ChurchHandAcross", MarketScenes.HandAcrossPose),
        };

        /// <summary>The poses by name (AnimBench clips' <c>"pose"</c>).</summary>
        public static CampPoseFn PoseOf(string name)
        {
            foreach (var (n, f) in Poses) if (n == name) return f;
            return null;
        }

        /// <summary>The name of one of these poses (null: not one of them).</summary>
        public static string NameOf(CampPoseFn fn)
        {
            if (fn == null) return null;
            foreach (var (n, f) in Poses) if (f == fn) return n;
            return null;
        }

        // ================================================================== B83.a dressing the church
        /// <summary>B83.a (the morning of a church day): <paramref name="a"/> and <paramref name="b"/> meet out on the square, carry the garland between
        /// them to the door (pair carry), reach up at each side of the door (arms x 165, 0.6 s) and it pops onto the frame (the hit: GarlandUp); the kid
        /// (<see cref="Nobody"/>: none) runs a bunch of flowers to <paramref name="a"/>, who tucks it in the middle (FlowersTucked); <paramref name="a"/> and
        /// <paramref name="b"/> stand the two poles 0.4 u out each side, or at <paramref name="poleAtL"/>/<paramref name="poleAtR"/> (the church square's front corners) (PoleUp 0, 1); <paramref name="a"/> walks the bunting from the door out to each pole
        /// (BuntingOut 0, 1, 2 s each) while <paramref name="b"/> steadies them; <paramref name="b"/> hangs the lanterns (LanternsUp). The priest
        /// (<see cref="Nobody"/>: none) watches from beside the door. <see cref="CampScene.a"/>: the garland's hit; <see cref="CampScene.b"/>: the tuck.</summary>
        public static CampScene Dress(int a, Vector2 pa, int b, Vector2 pb, int kid, Vector2 pk, int priest, Vector2 door, Vector2 front, float time, Vector2 priestAt = default, Vector2? poleAtL = null, Vector2? poleAtR = null)
        {
            front = Unit(front, Vector2.down);
            var side = Side(front);
            var s = new CampScene(CampUse.ChurchDress, time, door + front * 0.25f) { holdFocus = true, p0 = door, p1 = front };
            int ma = s.Add(a), mb = s.Add(b);
            int mk = kid != Nobody ? s.Add(kid) : -1;
            int mp = priest != Nobody ? s.Add(priest) : -1;
            var at = door + front * ChurchGeo.DressOut;
            Vector2 spotA = at - side * ChurchGeo.DressSide, spotB = at + side * ChurchGeo.DressSide;
            // meet out on the square (the garland's basket set there), side by side, the garland's length apart
            var meet = door + front * 0.55f;
            Vector2 meetA = meet - side * ChurchGeo.DressSide, meetB = meet + side * ChurchGeo.DressSide;
            float wa = WalkTime(pa, meetA, Walk), wb = WalkTime(pb, meetB, Walk), t = Mathf.Max(wa, wb);
            Go(s, ma, t - wa, wa, meetA, door, Walk); Go(s, mb, t - wb, wb, meetB, door, Walk);
            if (t - wa > 0f) s.Part(ma, 0f, t - wa, pa, meetA, DollStyle.Stand);
            if (t - wb > 0f) s.Part(mb, 0f, t - wb, pb, meetB, DollStyle.Stand);
            s.Part(ma, t, t + 0.5f, meetA, meetB, DollStyle.Stand, CrouchPose); s.Part(mb, t, t + 0.5f, meetB, meetA, DollStyle.Stand, CrouchPose);
            t += 0.5f;
            Do(s, t, ChurchFx.GarlandCarry, meet, 0.08f, ma);
            float wc = WalkTime(meetA, spotA, Walk * 0.85f);
            var ca = s.Part(ma, t, t + wc, spotA, door, DollStyle.Stand, GarlandCarryPose, PropKind.None, Walk * 0.85f); ca.poseWalking = true;
            var cb = s.Part(mb, t, t + wc, spotB, door, DollStyle.Stand, GarlandCarryPose, PropKind.None, Walk * 0.85f); cb.poseWalking = true;
            t += wc;
            s.Part(ma, t, t + 0.4f, spotA, door, DollStyle.Stand, GarlandCarryPose); s.Part(mb, t, t + 0.4f, spotB, door, DollStyle.Stand, GarlandCarryPose);
            t += 0.4f;
            // beat 2: up onto the frame (the hit)
            s.Part(ma, t, t + 0.6f, spotA, door, DollStyle.Stand, ReachUpPose); s.Part(mb, t, t + 0.6f, spotB, door, DollStyle.Stand, ReachUpPose);
            s.a = t + 0.6f * 0.45f;
            Do(s, s.a, ChurchFx.GarlandUp, door, ChurchGeo.FrameTop, ma);
            t += 0.6f;
            // beat 3: the kid runs the flowers up; a tucks them (the kid set off as they reached the door)
            if (mk >= 0)
            {
                var kidSpot = spotA - side * 0.07f + front * 0.08f;
                float wk = WalkTime(pk, kidSpot, KidRun);
                float k0 = Mathf.Max(0f, t - wk);
                if (k0 > 0f) s.Part(mk, 0f, k0, pk, door, DollStyle.Stand);
                Go(s, mk, k0, wk, kidSpot, spotA, KidRun, true);
                s.Part(ma, t, t + 0.3f, spotA, kidSpot, DollStyle.Stand);
                s.Part(mk, k0 + wk, t + 0.8f, kidSpot, spotA, DollStyle.Stand, HandUpPose);
                s.Part(ma, t + 0.3f, t + 0.8f, spotA, kidSpot, DollStyle.Stand, MarketScenes.HandAcrossPose);
                t += 0.8f;
                s.Part(mk, t, t + 1.2f, kidSpot, door, DollStyle.Stand);
            }
            s.Part(ma, t, t + 0.6f, spotA, door, DollStyle.Stand, TuckPose);
            s.b = t + 0.6f * 0.5f;
            Do(s, s.b, ChurchFx.FlowersTucked, door, ChurchGeo.FrameTop + 0.01f, ma);
            s.Part(mb, t - (mk >= 0 ? 0.8f : 0f), t + 0.6f, spotB, door, DollStyle.Stand);
            t += 0.6f;
            // beat 4: the poles, a to the left one, b to the right one (the poles lie by the door)
            Vector2 poleL = poleAtL ?? door - side * ChurchGeo.PoleOut + front * ChurchGeo.PoleFront, poleR = poleAtR ?? door + side * ChurchGeo.PoleOut + front * ChurchGeo.PoleFront; // #861: the game passes the church square's front corners
            Vector2 standL = poleL + front * 0.045f, standR = poleR + front * 0.045f;
            float wl = WalkTime(spotA, standL, Walk), wr = WalkTime(spotB, standR, Walk);
            Go(s, ma, t, wl, standL, poleL, Walk); Go(s, mb, t, wr, standR, poleR, Walk);
            float tl = t + wl, tr = t + wr;
            s.Part(ma, tl, tl + 1.0f, standL, poleL, DollStyle.Stand, PoleRaisePose); Do(s, tl + 0.72f, ChurchFx.PoleUp, poleL, 0f, ma, 0f);
            s.Part(mb, tr, tr + 1.0f, standR, poleR, DollStyle.Stand, PoleRaisePose); Do(s, tr + 0.72f, ChurchFx.PoleUp, poleR, 0f, mb, 1f);
            t = Mathf.Max(tl, tr) + 1.0f;
            if (tl + 1f < t) s.Part(ma, tl + 1f, t, standL, poleL, DollStyle.Stand, HoldPolePose);
            if (tr + 1f < t) s.Part(mb, tr + 1f, t, standR, poleR, DollStyle.Stand, HoldPolePose);
            // the bunting: a walks back to the door, then the line out to the left pole (2 s), back, and out to the right one; b steadies each pole
            var lineStart = door + front * 0.04f;
            float wd = WalkTime(standL, lineStart, Walk);
            Go(s, ma, t, wd, lineStart, door, Walk);
            s.Part(mb, t, t + wd, standR, poleR, DollStyle.Stand, HoldPolePose);
            t += wd;
            for (int k = 0; k < 2; k++)
            {
                var pole = k == 0 ? poleL : poleR;
                var end = pole + front * 0.05f;
                Do(s, t, ChurchFx.BuntingOut, pole, 0f, ma, k);
                var line = s.Part(ma, t, t + ChurchGeo.BuntingSeconds, end, end + (end - lineStart), DollStyle.Stand, LineOutPose, PropKind.None, (end - lineStart).magnitude / ChurchGeo.BuntingSeconds);
                line.poseWalking = true;
                if (k == 0)
                {
                    // b crosses to the left pole's foot while a walks out, then holds it
                    s.Part(mb, t, t + ChurchGeo.BuntingSeconds, standR, poleR, DollStyle.Stand, HoldPolePose);
                }
                t += ChurchGeo.BuntingSeconds;
                s.Part(ma, t, t + 0.4f, end, pole, DollStyle.Stand, HoldPolePose);
                if (k == 0) s.Part(mb, t, t + 0.4f, standR, poleR, DollStyle.Stand, HoldPolePose);
                t += 0.4f;
                if (k == 0)
                {
                    float back = WalkTime(end, lineStart, Walk);
                    Go(s, ma, t, back, lineStart, door, Walk);
                    s.Part(mb, t, t + back + ChurchGeo.BuntingSeconds + 0.4f, standR, poleR, DollStyle.Stand, HoldPolePose);
                    t += back;
                }
            }
            // the lanterns: b hangs one each side of the door
            var lampAt = spotB + front * 0.03f;
            float wlamp = WalkTime(standR, lampAt, Walk);
            Go(s, mb, t, wlamp, lampAt, door, Walk); t += wlamp;
            s.Part(mb, t, t + 0.6f, lampAt, door, DollStyle.Stand, ReachUpPose);
            Do(s, t + 0.3f, ChurchFx.LanternsUp, door, ChurchGeo.FrameTop - 0.04f, mb);
            s.Part(ma, t - wlamp, t + 0.6f, poleR + front * 0.05f, door, DollStyle.Stand);
            t += 0.6f;
            // an end beat: both step back and look up at it
            Vector2 lookA = door + front * 0.4f - side * 0.08f, lookB = door + front * 0.4f + side * 0.08f;
            Go(s, ma, t, WalkTime(poleR, lookA, Walk), lookA, door, Walk); Go(s, mb, t, WalkTime(lampAt, lookB, Walk), lookB, door, Walk);
            float te = t + Mathf.Max(WalkTime(poleR, lookA, Walk), WalkTime(lampAt, lookB, Walk));
            s.Part(ma, te, te + 1.5f, lookA, door, DollStyle.LookUp); s.Part(mb, te, te + 1.5f, lookB, door, DollStyle.LookUp);
            if (mp >= 0)
            {
                var pr = door + side * 0.16f + front * 0.12f;
                var pFrom = priestAt == default ? pr : priestAt;
                float wp = WalkTime(pFrom, pr, Walk);
                if ((pFrom - pr).sqrMagnitude > 1e-6f) Go(s, mp, 0f, wp, pr, door + front, Walk); else wp = 0f;
                s.Part(mp, wp, te + 1.5f, pr, door + front * 0.5f, DollStyle.Stand, WatchPose);
            }
            FillGaps(s);
            return s;
        }

        /// <summary>B83.a next morning: one grown-up takes it all down into a basket, the dressing backwards (about 6 s once at the door): the
        /// garland off the frame (GarlandDown, the hit), the lanterns (LanternsDown), the bunting rolled in walking to the left pole (BuntingIn 0) and
        /// its pole pulled (PoleDown 0), across to the right one (BuntingIn 1, PoleDown 1), and the lot into the basket. <see cref="CampScene.a"/>: the garland's hit.</summary>
        public static CampScene Undress(int a, Vector2 pa, Vector2 door, Vector2 front, float time, Vector2? poleAtL = null, Vector2? poleAtR = null)
        {
            front = Unit(front, Vector2.down);
            var side = Side(front);
            var s = new CampScene(CampUse.ChurchUndress, time, door + front * 0.25f) { holdFocus = true, p0 = door, p1 = front };
            int m = s.Add(a);
            var spot = door + front * ChurchGeo.DressOut;
            float t = WalkTime(pa, spot, Walk);
            var walk = s.Part(m, 0f, t, spot, door, DollStyle.Stand, null, PropKind.Basket, Walk); walk.slot = PropSlot.Hand;
            s.Part(m, t, t + 0.6f, spot, door, DollStyle.Stand, ReachUpPose, PropKind.Basket);
            s.a = t + 0.27f;
            Do(s, s.a, ChurchFx.GarlandDown, door, ChurchGeo.FrameTop, m);
            Do(s, t + 0.45f, ChurchFx.LanternsDown, door, ChurchGeo.FrameTop - 0.04f, m);
            t += 0.6f;
            Vector2 poleL = poleAtL ?? door - side * ChurchGeo.PoleOut + front * ChurchGeo.PoleFront, poleR = poleAtR ?? door + side * ChurchGeo.PoleOut + front * ChurchGeo.PoleFront; // #861: the game passes the church square's front corners
            Vector2 endL = poleL + front * 0.05f, endR = poleR + front * 0.05f;
            Do(s, t, ChurchFx.BuntingIn, poleL, 0f, m, 0f);
            var w1 = s.Part(m, t, t + 1.2f, endL, poleL, DollStyle.Stand, LineOutPose, PropKind.Basket, (endL - spot).magnitude / 1.2f); w1.poseWalking = true;
            t += 1.2f;
            s.Part(m, t, t + 0.5f, endL, poleL, DollStyle.Stand, BasketDropPose, PropKind.Basket); Do(s, t + 0.25f, ChurchFx.PoleDown, poleL, 0f, m, 0f);
            t += 0.5f;
            Do(s, t, ChurchFx.BuntingIn, poleR, 0f, m, 1f);
            var w2 = s.Part(m, t, t + 1.6f, endR, poleR, DollStyle.Stand, LineOutPose, PropKind.Basket, (endR - endL).magnitude / 1.6f); w2.poseWalking = true;
            t += 1.6f;
            s.Part(m, t, t + 0.5f, endR, poleR, DollStyle.Stand, BasketDropPose, PropKind.Basket); Do(s, t + 0.25f, ChurchFx.PoleDown, poleR, 0f, m, 1f);
            t += 0.5f;
            s.Part(m, t, t + 0.6f, endR, door, DollStyle.Stand, BasketDropPose, PropKind.Basket);
            s.b = t + 0.3f;
            t += 0.6f;
            var away = endR + front * 0.3f;
            Go(s, m, t, WalkTime(endR, away, Walk), away, away + front, Walk).prop = PropKind.Basket;
            FillGaps(s);
            return s;
        }

        // ================================================================== B83.b the service
        /// <summary>B83.b: the door opens (DoorOpen); <paramref name="keys"/> (from <paramref name="at"/>) arrive in twos and threes, gather before the door
        /// and step in one at a time (hidden inside); the last one hurries (walk × 1.6) with a small hop at the step. Inside: notes from the door.
        /// <paramref name="kidSlips"/> (1 service in 2): <paramref name="kid"/> (one of the keys) comes out after 6 s, sits on the step, then hops
        /// about by the door, and <paramref name="parent"/> (one of the keys) comes out, takes the hand, and both go back in. The end: out in a
        /// stream 0.3 s apart, standing about in small groups on the square chatting 10–20 s, then the door shuts (DoorShut). <paramref name="shortService"/>
        /// (the first part of a church day, B83.c/d): 6 s inside, no kid, no chat. <see cref="CampScene.a"/>: the last one in; <see cref="CampScene.b"/>: the first one out.</summary>
        public static CampScene Service(IReadOnlyList<int> keys, IReadOnlyList<Vector2> at, int kid, int parent, Vector2 door, Vector2 front, bool kidSlips, float time, bool shortService = false)
        {
            front = Unit(front, Vector2.down);
            var side = Side(front);
            int n = Mathf.Min(keys.Count, at.Count);
            var s = new CampScene(CampUse.ChurchService, time, door + front * 0.3f) { holdFocus = true, p0 = door, p1 = front, kind = shortService ? 1 : 0 };
            var m = new int[n];
            for (int i = 0; i < n; i++) m[i] = s.Add(keys[i]);
            int mk = -1, mpar = -1;
            for (int i = 0; i < n; i++) { if (keys[i] == kid) mk = i; if (keys[i] == parent) mpar = i; }
            bool slips = kidSlips && !shortService && mk >= 0 && mpar >= 0 && mk != mpar;
            Do(s, 0f, ChurchFx.DoorOpen, door, 0f);
            var step = door + front * 0.06f;
            // arrivals: groups of 2 and 3 in turn, each group 1.2 s after the one before, to a spot before the door
            var reach = new float[n];
            var wait = new Vector2[n];
            int g = 0, inGroup = 0, groupSize = 2;
            for (int i = 0; i < n; i++)
            {
                bool late = i == n - 1 && n > 2;
                float lane = ((i % 3) - 1) * 0.09f;
                wait[i] = door + front * (0.22f + 0.07f * (g % 2)) + side * lane;
                float start = g * 1.2f;
                float speed = late ? ChurchGeo.Hurry : Walk;
                if (late) start = Mathf.Max(start, 4f);
                float w = WalkTime(at[i], wait[i], speed);
                if (start > 0f) s.Part(m[i], 0f, start, at[i], door, DollStyle.Stand);
                Go(s, m[i], start, w, wait[i], door, speed);
                reach[i] = start + w;
                if (++inGroup >= groupSize) { g++; inGroup = 0; groupSize = groupSize == 2 ? 3 : 2; }
            }
            // in one at a time, in the order they came
            float tIn = 0f;
            var inside = new Vector2[n];
            float lastIn = 0f;
            for (int i = 0; i < n; i++)
            {
                bool late = i == n - 1 && n > 2;
                inside[i] = door - front * (ChurchGeo.Inside + 0.012f * i);
                float go = Mathf.Max(reach[i], tIn);
                if (go > reach[i]) s.Part(m[i], reach[i], go, wait[i], door, DollStyle.Stand, i % 3 == 0 ? WaitShiftAPose : i % 3 == 1 ? (CampPoseFn)WaitShiftBPose : WaitShiftCPose);
                float speed = late ? ChurchGeo.Hurry : Walk;
                float w = WalkTime(wait[i], step, speed);
                if (late)
                {
                    // the latecomer goes straight in: a hurried walk and a hop up the step
                    Go(s, m[i], go, w, step, door, speed);
                    s.Part(m[i], go + w, go + w + 0.35f, step, door, DollStyle.Stand, StepHopPose);
                    w += 0.35f;
                }
                else Go(s, m[i], go, w, step, door, speed);
                float inAt = go + w;
                s.Part(m[i], inAt, inAt + 0.3f, inside[i], door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                tIn = inAt + ChurchGeo.InGap - w; // the next sets off so they reach the step InGap later
                tIn = Mathf.Max(tIn, go + 0.2f);
                lastIn = Mathf.Max(lastIn, inAt);
            }
            s.a = lastIn;
            float insideFor = shortService ? ChurchGeo.ShortInside : ChurchGeo.InsideFor;
            float outAt = lastIn + insideFor;
            for (float tn = lastIn + 0.8f; tn < outAt; tn += 2.2f) Do(s, tn, ChurchFx.Notes, door, ChurchGeo.FrameTop);
            // while inside: hidden (one long part each, the kid's and the parent's broken by the slip)
            var inUntil = new float[n];
            for (int i = 0; i < n; i++) inUntil[i] = -1f;
            if (slips)
            {
                // the kid's first stretch in
                float kidIn = FirstHidden(s, m[mk]);
                float kOut = Mathf.Max(lastIn, kidIn) + ChurchGeo.KidOutAfter;
                HoldHidden(s, m[mk], kidIn + 0.3f, kOut, inside[mk], door);
                var stepSit = door + front * 0.07f + side * 0.06f;
                Go(s, m[mk], kOut, WalkTime(inside[mk], stepSit, KidWalk), stepSit, stepSit + front, KidWalk);
                float t = kOut + WalkTime(inside[mk], stepSit, KidWalk);
                s.Part(m[mk], t, t + 3f, stepSit, stepSit + front, DollStyle.Sit, StepSitPose); t += 3f;
                var hop = door + front * 0.22f + side * 0.14f;
                Go(s, m[mk], t, WalkTime(stepSit, hop, KidWalk), hop, door, KidWalk); t += WalkTime(stepSit, hop, KidWalk);
                s.Part(m[mk], t, t + 3.5f, hop, hop + side, DollStyle.Hop); t += 3.5f;
                s.Part(m[mk], t, t + 0.5f, hop, door, DollStyle.HopBack); t += 0.5f; // caught: the hop's end beat as the parent comes
                // the parent comes out and fetches them
                float parIn = FirstHidden(s, m[mpar]);
                float pOut = t - 1.2f;
                HoldHidden(s, m[mpar], parIn + 0.3f, pOut, inside[mpar], door);
                var by = hop + front * 0.02f - side * 0.09f;
                Go(s, m[mpar], pOut, 1.2f, by, hop, Walk);
                s.Part(m[mk], t, t + 0.8f, hop, by, DollStyle.Stand, HeldHandPose);
                s.Part(m[mpar], t, t + 0.8f, by, hop, DollStyle.Stand, TakeHandPose);
                t += 0.8f;
                float back = WalkTime(hop, step, Walk * 0.8f);
                var kb = s.Part(m[mk], t, t + back, step + side * 0.04f, door, DollStyle.Stand, HeldHandPose, PropKind.None, Walk * 0.8f); kb.poseWalking = true;
                var pb = s.Part(m[mpar], t, t + back, step - side * 0.04f, door, DollStyle.Stand, HoldHandRPose, PropKind.None, Walk * 0.8f); pb.poseWalking = true;
                t += back;
                s.Part(m[mk], t, t + 0.3f, inside[mk], door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                s.Part(m[mpar], t, t + 0.3f, inside[mpar], door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                inUntil[mk] = inUntil[mpar] = t + 0.3f;
                outAt = Mathf.Max(outAt, t + 3f);
            }
            for (int i = 0; i < n; i++) HoldHidden(s, m[i], inUntil[i] >= 0f ? inUntil[i] : FirstHidden(s, m[i]) + 0.3f, outAt + i * ChurchGeo.OutGap, inside[i], door);
            // out in a stream, 0.3 s apart, to small groups on the square, a chat, then off
            s.b = outAt;
            float end = outAt;
            int groups = Mathf.Max(1, (n + 2) / 3);
            for (int i = 0; i < n; i++)
            {
                float o = outAt + i * ChurchGeo.OutGap;
                int gi = i % groups;
                float ga = groups == 1 ? 0f : (gi / (float)(groups - 1) - 0.5f) * 0.6f;
                var gc = door + front * 0.42f + side * ga;
                int within = i / groups;
                var spot = gc + Rot(front, within * 120f + 30f * gi) * 0.07f;
                float w = WalkTime(step, spot, Walk);
                Go(s, m[i], o, w, spot, gc, Walk);
                if (shortService) { end = Mathf.Max(end, o + w); continue; }
                float chat = Mathf.Lerp(ChurchGeo.ChatMin, ChurchGeo.ChatMax, H(gi, n, 1));
                float until = Mathf.Max(outAt + n * ChurchGeo.OutGap + chat, o + w + ChurchGeo.ChatMin);
                s.Part(m[i], o + w, until, spot, gc, DollStyle.Talk);
                // the talk's end beat: a laugh or a wave goodbye, then off across the square
                s.Part(m[i], until, until + 0.8f, spot, gc, H(i, n, 3) < 0.5f ? DollStyle.Laugh : DollStyle.Wave);
                var off = spot + Unit(spot - gc, front) * 0.25f + front * 0.25f;
                float wo = WalkTime(spot, off, Walk);
                Go(s, m[i], until + 0.8f, wo, off, off + front, Walk);
                end = Mathf.Max(end, until + 0.8f + wo);
            }
            Do(s, outAt + n * ChurchGeo.OutGap + 0.5f, ChurchFx.DoorShut, door, 0f);
            FillGaps(s);
            return s;
        }

        /// <summary>When member <paramref name="m"/> first goes hidden (in), else 0.</summary>
        static float FirstHidden(CampScene s, int m)
        {
            foreach (var p in s.parts[m]) if (p.style == DollStyle.Hidden) return p.from;
            return 0f;
        }

        static void HoldHidden(CampScene s, int m, float from, float to, Vector2 inside, Vector2 door)
        {
            if (to > from + 1e-3f) s.Part(m, from, to, inside, inside - (door - inside), DollStyle.Hidden, null, PropKind.None, CampScenes5.Snap);
        }

        // ================================================================== B83.c the long table carried out, waiting outside
        /// <summary>B83.c (before the feast's beat 1): four grown-ups go in at the door and carry the long table out in two halves, each half between a
        /// pair (B27's pair carry: HalfLift, value 0 / 1, members the pair), and set the halves end to end at <paramref name="tableMid"/> ±
        /// <paramref name="tableAlong"/> × len/4 (HalfDown, the hit); then each fetches a bench (BenchDown 0..3, on the long sides); the kids carry the
        /// bowls out (BowlDown). <see cref="CampScene.a"/>: the second half's hit; <see cref="CampScene.b"/>: the last bench.</summary>
        public static CampScene TableOut(int a1, int a2, int b1, int b2, IReadOnlyList<int> kids, IReadOnlyList<Vector2> kidAt, Vector2 door, Vector2 front, Vector2 tableMid, Vector2 tableAlong, float tableLen, float time, IReadOnlyList<Vector2> grownAt = null)
        {
            front = Unit(front, Vector2.down);
            tableAlong = Unit(tableAlong, Side(front));
            var across = new Vector2(-tableAlong.y, tableAlong.x);
            if (Vector2.Dot(across, front) < 0f) across = -across; // the far side is toward the door
            var s = new CampScene(CampUse.ChurchTableOut, time, tableMid) { holdFocus = true, p0 = tableMid, p1 = tableAlong };
            var who = new[] { a1, a2, b1, b2 };
            var m = new int[4];
            for (int i = 0; i < 4; i++) m[i] = s.Add(who[i]);
            var step = door + front * 0.06f;
            float half = tableLen * 0.5f;
            // all four go in (from where they stand; the default: on the square)
            float t = 0f;
            var inside = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                var from = grownAt != null && i < grownAt.Count ? grownAt[i] : door + front * 0.5f + Side(front) * ((i - 1.5f) * 0.1f);
                inside[i] = door - front * (ChurchGeo.Inside + 0.012f * i);
                float go = i * 0.4f;
                float w = WalkTime(from, step, Walk);
                if (go > 0f) s.Part(m[i], 0f, go, from, door, DollStyle.Stand);
                Go(s, m[i], go, w, step, door, Walk);
                s.Part(m[i], go + w, go + w + 0.3f, inside[i], door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                t = Mathf.Max(t, go + w + 0.3f);
            }
            t += 1.0f; // inside, lifting the halves
            float set2 = 0f;
            for (int k = 0; k < 2; k++)
            {
                int f = 2 * k, r = 2 * k + 1; // the front carrier and the back one
                float t0 = t + k * 1.6f;
                HoldHidden(s, m[f], FirstHidden(s, m[f]) + 0.3f, t0, inside[f], door);
                HoldHidden(s, m[r], FirstHidden(s, m[r]) + 0.3f, t0, inside[r], door);
                var halfMid = tableMid + tableAlong * (k == 0 ? -1f : 1f) * half * 0.5f;
                var dir = Unit(halfMid - door, front);
                // out of the door end first, the half lengthwise between them, then turned to lie along the table
                var outF = step + dir * (half * 0.5f + 0.06f);
                Do(s, t0, ChurchFx.HalfLift, door, 0.07f, m[f], k);
                s.Part(m[f], t0, t0 + 0.4f, step, outF, DollStyle.Stand, HalfCarryPose, PropKind.None, Snap);
                s.Part(m[r], t0, t0 + 0.4f, inside[r], step, DollStyle.Hidden, null, PropKind.None, Snap);
                t0 += 0.4f;
                // the outer carrier just past the table's end; the inner one beside the joint (pair 0 on the near side, pair 1 on the far side, so they never meet)
                var endF = halfMid + tableAlong * (k == 0 ? -1f : 1f) * (half * 0.5f + 0.04f);
                var endR = halfMid - tableAlong * (k == 0 ? -1f : 1f) * (half * 0.5f - 0.02f) + across * (k == 0 ? -1f : 1f) * 0.05f;
                float w = WalkTime(step, endR, Walk * 0.8f) + 0.3f;
                var cf = s.Part(m[f], t0, t0 + w, endF, endR, DollStyle.Stand, HalfCarryPose, PropKind.None, (endF - step).magnitude / Mathf.Max(0.3f, w - 0.25f)); cf.poseWalking = true;
                var cr = s.Part(m[r], t0, t0 + w, endR, endF, DollStyle.Stand, HalfCarryPose, PropKind.None, (endR - step).magnitude / Mathf.Max(0.3f, w - 0.25f)); cr.poseWalking = true;
                t0 += w;
                s.Part(m[f], t0, t0 + 0.6f, endF, endR, DollStyle.Stand, HalfDownPose); s.Part(m[r], t0, t0 + 0.6f, endR, endF, DollStyle.Stand, HalfDownPose);
                Do(s, t0 + 0.3f, ChurchFx.HalfDown, halfMid, 0f, m[f], k);
                set2 = Mathf.Max(set2, t0 + 0.3f);
                t0 += 0.6f;
                s.Part(m[f], t0, t0 + 0.4f, endF, endR, DollStyle.Stand); s.Part(m[r], t0, t0 + 0.4f, endR, endF, DollStyle.Stand);
            }
            s.a = set2;
            t = set2 + 0.7f;
            // the benches: each goes back in and brings one out to a long side (two near, two far)
            float lastBench = t;
            for (int i = 0; i < 4; i++)
            {
                var cur = PosAt(s, m[i], t);
                float go = t + i * 0.5f;
                float w = WalkTime(cur, step, Walk);
                Go(s, m[i], go, w, step, door, Walk);
                s.Part(m[i], go + w, go + w + 0.6f, inside[i], door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                float o = go + w + 0.6f;
                var bench = tableMid + tableAlong * ((i % 2 == 0 ? -1f : 1f) * half * 0.5f) + across * (i < 2 ? -1f : 1f) * 0.14f;
                var stand = bench + across * (i < 2 ? -1f : 1f) * 0.035f;
                float wb = WalkTime(step, stand, Walk * 0.9f);
                var c = s.Part(m[i], o, o + wb, stand, bench, DollStyle.Stand, ArmsCarryPose, PropKind.Log, Walk * 0.9f); c.slot = PropSlot.Arms; c.poseWalking = true;
                o += wb;
                var d = s.Part(m[i], o, o + 0.6f, stand, bench, DollStyle.Stand, HalfDownPose, PropKind.Log); d.slot = PropSlot.Arms;
                Do(s, o + 0.3f, ChurchFx.BenchDown, bench, 0f, m[i], i);
                o += 0.6f;
                s.Part(m[i], o, o + 1.0f, stand, tableMid, DollStyle.Stand);
                lastBench = Mathf.Max(lastBench, o);
            }
            s.b = lastBench;
            // the kids bring the bowls (from the door, set along the table)
            int nk = kids == null ? 0 : Mathf.Min(kids.Count, kidAt?.Count ?? 0);
            for (int j = 0; j < nk; j++)
            {
                int mk = s.Add(kids[j]);
                float go = set2 + 0.5f + j * 0.7f;
                float w = WalkTime(kidAt[j], step, KidWalk);
                if (go > 0f) s.Part(mk, 0f, go, kidAt[j], door, DollStyle.Stand);
                Go(s, mk, go, w, step + Side(front) * (0.03f * (j - nk * 0.5f)), door, KidWalk);
                var kin = door - front * (ChurchGeo.Inside + 0.06f + 0.012f * j);
                s.Part(mk, go + w, go + w + 0.5f, kin, door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                float o = go + w + 0.5f;
                float along = (j + 0.5f) / nk - 0.5f;
                var place = tableMid + tableAlong * along * tableLen * 0.8f + across * (j % 2 == 0 ? -1f : 1f) * 0.02f;
                var stand = place - across * 0.065f;
                float wb = WalkTime(step, stand, KidWalk);
                var c = s.Part(mk, o, o + wb, stand, place, DollStyle.Stand, ArmsCarryPose, PropKind.Bowl, KidWalk); c.poseWalking = true;
                o += wb;
                s.Part(mk, o, o + 0.5f, stand, place, DollStyle.Stand, BasketDropPose, PropKind.Bowl);
                Do(s, o + 0.25f, ChurchFx.BowlDown, place, 0.08f, mk, j);
                o += 0.5f;
                s.Part(mk, o, o + 1.0f, stand, place, DollStyle.Cheer); // done: a little cheer
            }
            FillGaps(s);
            return s;
        }

        /// <summary>#986 (B93, owner 2026-12-13 "the table needs to be put away"): B83.c's carry-out played backwards, so the long table is
        /// out only for the pot supper and the feasts. The four walk to the benches and carry them in one each (back to the door, in), come
        /// out again, and lift the halves in their pairs (the second pair 1.6 s after the first); each half goes in through the door lengthwise,
        /// the pair's inner one first. Then all four come out and go. Fx: HalfLift (value 0 / 1, member the outer carrier) at the lift,
        /// HalfDown (same value) as the half goes in at the door. <see cref="CampScene.a"/>: the first lift (the table is gone from its place:
        /// half 1 lies there alone until <see cref="CampScene.b"/>, its lift); <see cref="CampScene.c"/>: the last one out of the door.
        /// <paramref name="use"/>: the scene's use (the supper table's own, <see cref="CampUse.SupperTableAway"/>).</summary>
        public static CampScene TableAway(int a1, int a2, int b1, int b2, Vector2 door, Vector2 front, Vector2 tableMid, Vector2 tableAlong, float tableLen, float time, IReadOnlyList<Vector2> grownAt, CampUse use)
        {
            front = Unit(front, Vector2.down);
            tableAlong = Unit(tableAlong, Side(front));
            var across = new Vector2(-tableAlong.y, tableAlong.x);
            if (Vector2.Dot(across, front) < 0f) across = -across; // the far side is toward the door (as the carry-out)
            var s = new CampScene(use, time, tableMid) { holdFocus = true, p0 = tableMid, p1 = tableAlong, d = tableLen };
            var who = new[] { a1, a2, b1, b2 };
            var m = new int[4];
            for (int i = 0; i < 4; i++) m[i] = s.Add(who[i]);
            var step = door + front * 0.06f;
            float half = tableLen * 0.5f;
            var inside = new Vector2[4];
            for (int i = 0; i < 4; i++) inside[i] = door - front * (ChurchGeo.Inside + 0.012f * i);
            // 1 the benches: each walks to one (two near, two far), stoops, lifts it into the arms and carries it in
            float t = 0f;
            for (int i = 0; i < 4; i++)
            {
                var from = grownAt != null && i < grownAt.Count ? grownAt[i] : tableMid + across * ((i < 2 ? -1f : 1f) * 0.3f);
                var bench = tableMid + tableAlong * ((i % 2 == 0 ? -1f : 1f) * half * 0.5f) + across * (i < 2 ? -1f : 1f) * 0.14f;
                var stand = bench + across * (i < 2 ? -1f : 1f) * 0.035f;
                float go = i * 0.5f;
                float w = WalkTime(from, stand, Walk);
                if (go > 0f) s.Part(m[i], 0f, go, from, tableMid, DollStyle.Stand);
                Go(s, m[i], go, w, stand, bench, Walk);
                float o = go + w;
                s.Part(m[i], o, o + 0.6f, stand, bench, DollStyle.Stand, HalfDownPose);
                o += 0.6f;
                float wb = WalkTime(stand, step, Walk * 0.9f);
                var c = s.Part(m[i], o, o + wb, step, door, DollStyle.Stand, ArmsCarryPose, PropKind.Log, Walk * 0.9f); c.slot = PropSlot.Arms; c.poseWalking = true;
                o += wb;
                s.Part(m[i], o, o + 0.6f, inside[i], door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                o += 0.6f;
                t = Mathf.Max(t, o);
            }
            // 2 the halves: out again in their pairs, the outer one to the table's end, the inner one beside the joint (as they set it down)
            float lift0 = float.MaxValue, lift1 = 0f, lastIn = 0f;
            for (int k = 0; k < 2; k++)
            {
                int f = 2 * k, r = 2 * k + 1;
                float t0 = t + k * 1.6f;
                HoldHidden(s, m[f], FirstHidden(s, m[f]) + 0.6f, t0, inside[f], door);
                HoldHidden(s, m[r], FirstHidden(s, m[r]) + 0.6f, t0, inside[r], door);
                var halfMid = tableMid + tableAlong * (k == 0 ? -1f : 1f) * half * 0.5f;
                var endF = halfMid + tableAlong * (k == 0 ? -1f : 1f) * (half * 0.5f + 0.04f);
                var endR = halfMid - tableAlong * (k == 0 ? -1f : 1f) * (half * 0.5f - 0.02f) + across * (k == 0 ? -1f : 1f) * 0.05f;
                float wf = WalkTime(step, endF, Walk), wr = WalkTime(step, endR, Walk);
                Go(s, m[f], t0, wf, endF, endR, Walk);
                Go(s, m[r], t0 + 0.3f, wr, endR, endF, Walk);
                float at = t0 + Mathf.Max(wf, wr + 0.3f);
                if (wf < at - t0) s.Part(m[f], t0 + wf, at, endF, endR, DollStyle.Stand);
                if (wr + 0.3f < at - t0) s.Part(m[r], t0 + 0.3f + wr, at, endR, endF, DollStyle.Stand);
                // stoop and lift together (the hit at the lift)
                s.Part(m[f], at, at + 0.6f, endF, endR, DollStyle.Stand, HalfDownPose); s.Part(m[r], at, at + 0.6f, endR, endF, DollStyle.Stand, HalfDownPose);
                Do(s, at + 0.3f, ChurchFx.HalfLift, halfMid, 0.07f, m[f], k);
                lift0 = Mathf.Min(lift0, at + 0.3f); lift1 = Mathf.Max(lift1, at + 0.3f);
                at += 0.6f;
                // carried to the door, the inner one leading, the half lengthwise between them; the inner one in first, the outer one after
                var dir = Unit(halfMid - door, front);
                var outF = step + dir * (half * 0.5f + 0.06f);
                float w = WalkTime(endR, step, Walk * 0.8f) + 0.3f;
                var cr = s.Part(m[r], at, at + w, step, outF, DollStyle.Stand, HalfCarryPose, PropKind.None, (endR - step).magnitude / Mathf.Max(0.3f, w - 0.25f)); cr.poseWalking = true;
                var cf = s.Part(m[f], at, at + w, outF, step, DollStyle.Stand, HalfCarryPose, PropKind.None, (endF - outF).magnitude / Mathf.Max(0.3f, w - 0.25f)); cf.poseWalking = true;
                at += w;
                s.Part(m[r], at, at + 0.4f, inside[r], door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                s.Part(m[f], at, at + 0.4f, step, door, DollStyle.Stand, HalfCarryPose, PropKind.None, Snap);
                at += 0.4f;
                Do(s, at, ChurchFx.HalfDown, door, 0f, m[f], k);
                s.Part(m[f], at, at + 0.5f, inside[f], door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                s.Part(m[r], at, at + 0.5f, inside[r], door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                lastIn = Mathf.Max(lastIn, at + 0.5f);
            }
            s.a = lift0; s.b = lift1;
            // 3 out of the door again, a step aside each, and off
            for (int i = 0; i < 4; i++)
            {
                float o = lastIn + 0.4f + i * 0.35f;
                HoldHidden(s, m[i], PosAtHiddenEnd(s, m[i], lastIn), o, inside[i], door);
                var off = step + front * 0.12f + Side(front) * ((i - 1.5f) * 0.08f);
                s.Part(m[i], o, o + 0.3f, step, door + front, DollStyle.Stand, null, PropKind.None, Snap);
                Go(s, m[i], o + 0.3f, WalkTime(step, off, Walk), off, off + front, Walk);
                s.Part(m[i], o + 0.3f + WalkTime(step, off, Walk), o + 1.3f + WalkTime(step, off, Walk), off, off + front, DollStyle.Stand);
                s.c = Mathf.Max(s.c, o + 0.3f);
            }
            FillGaps(s);
            return s;
        }

        /// <summary>The end of member <paramref name="m"/>'s last part that ends by <paramref name="u"/> (where a hold may start).</summary>
        static float PosAtHiddenEnd(CampScene s, int m, float u)
        {
            float end = 0f;
            foreach (var p in s.parts[m]) if (p.to <= u + 1e-3f) end = Mathf.Max(end, p.to);
            return end;
        }

        /// <summary>Where member <paramref name="m"/> stands at scene second <paramref name="u"/> (the last part begun).</summary>
        public static Vector2 PosAt(CampScene s, int m, float u)
        {
            CampPart last = null;
            foreach (var p in s.parts[m]) if (p.from <= u && (last == null || p.from >= last.from)) last = p;
            return last != null ? last.pos : Vector2.zero;
        }

        /// <summary>B83.c "waiting outside": <paramref name="keys"/> stand in a loose row by the door (0.1 u apart, to one side of it), shifting their weight
        /// out of step (P6), for <paramref name="dur"/> s; then they go in one at a time (the next stream). <paramref name="babyKey"/> holds a baby on
        /// the hip and <paramref name="swingKid"/> swings on the hand of the one before it (both optional). <see cref="CampScene.a"/>: the first one in.</summary>
        public static CampScene WaitOutside(IReadOnlyList<int> keys, IReadOnlyList<Vector2> at, Vector2 door, Vector2 front, float dur, float time, int babyKey = Nobody, int swingKid = Nobody)
        {
            front = Unit(front, Vector2.down);
            var side = Side(front);
            int n = Mathf.Min(keys.Count, at.Count);
            var s = new CampScene(CampUse.ChurchWait, time, door + front * 0.2f) { holdFocus = true, p0 = door, p1 = front };
            var m = new int[n];
            var spot = new Vector2[n];
            float t = 0f;
            for (int i = 0; i < n; i++)
            {
                m[i] = s.Add(keys[i]);
                float jitter = (H(keys[i], i, 2) - 0.5f) * 0.03f;
                spot[i] = door + front * (0.13f + jitter) + side * (0.14f + ChurchGeo.RowGap * i);
                float w = WalkTime(at[i], spot[i], Walk);
                Go(s, m[i], 0f, w, spot[i], spot[i] + front, Walk);
                t = Mathf.Max(t, w);
            }
            var step = door + front * 0.06f;
            float goIn = t + dur;
            for (int i = 0; i < n; i++)
            {
                float arrive = WalkTime(at[i], spot[i], Walk);
                CampPoseFn pose = keys[i] == babyKey ? BabyHipPose : keys[i] == swingKid ? SwingOnHandPose : i % 3 == 0 ? WaitShiftAPose : i % 3 == 1 ? WaitShiftBPose : (CampPoseFn)WaitShiftCPose;
                var face = spot[i] + front * 0.6f - side * 0.4f; // half turned to the door
                float leave = goIn + i * ChurchGeo.InGap;
                s.Part(m[i], arrive, leave, spot[i], face, DollStyle.Stand, pose, keys[i] == babyKey ? PropKind.Bundle : PropKind.None).slot = PropSlot.Arms;
                float w = WalkTime(spot[i], step, Walk);
                Go(s, m[i], leave, w, step, door, Walk);
                s.Part(m[i], leave + w, leave + w + 0.5f, door - front * (ChurchGeo.Inside + 0.012f * i), door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                if (i == 0) s.a = leave + w;
            }
            FillGaps(s);
            return s;
        }

        // ================================================================== B83.d the wedding at the church
        /// <summary>B83.d: guest <paramref name="i"/> of <paramref name="n"/>'s place in the two rows: alternate sides of a path <see cref="ChurchGeo.Aisle"/> wide,
        /// running out from the door, the first (the kids, at the front: the caller lists them first) nearest the door.</summary>
        public static Vector2 WeddingRowSpot(int i, int n, Vector2 door, Vector2 front)
        {
            front = Unit(front, Vector2.down);
            var side = Side(front);
            int k = i / 2;
            float sgn = (i & 1) == 0 ? -1f : 1f;
            return door + front * (0.16f + ChurchGeo.RowStep * k) + side * sgn * (ChurchGeo.Aisle * 0.5f + 0.06f);
        }

        /// <summary>B83.d: 1 the guests (kids first: <paramref name="kidCount"/>) take their places in two rows from the door, the pair at the path's far end and
        /// the priest at the door (6 s); 2 the priest goes in, the pair walk the path hand in hand and go in, the guests follow (6 s); 3 inside: notes,
        /// two kids outside peek round the door frame (4 s); 4 the pair come out first, hand in hand, the guests back in their rows throw petals (4 s);
        /// 5 the ring dance on the square with the pair in the middle (8 s), the priest clapping by the door. <see cref="CampScene.a"/>: the pair in;
        /// <see cref="CampScene.b"/>: the pair out.</summary>
        public static CampScene WeddingRows(int a, int b, int priest, IReadOnlyList<int> guests, IReadOnlyList<Vector2> guestAt, Vector2 door, Vector2 front, float time, int kidCount = 0, Vector2 pairAt = default, Vector2 priestAt = default)
        {
            front = Unit(front, Vector2.down);
            var side = Side(front);
            int n = Mathf.Min(guests.Count, guestAt.Count);
            var s = new CampScene(CampUse.ChurchWedding, time, door + front * 0.4f) { holdFocus = true, p0 = door, p1 = front };
            int ma = s.Add(a), mb = s.Add(b);
            int mp = priest != Nobody ? s.Add(priest) : -1;
            var mg = new int[n];
            for (int i = 0; i < n; i++) mg[i] = s.Add(guests[i]);
            int rows = (n + 1) / 2;
            float pathEnd = 0.16f + ChurchGeo.RowStep * rows + 0.08f;
            Vector2 startA = door + front * pathEnd - side * 0.045f, startB = door + front * pathEnd + side * 0.045f;
            var step = door + front * 0.06f;
            var priestSpot = door + front * 0.1f;
            // 1 waiting: all walk to their places
            float t = 0f;
            var row = new Vector2[n];
            var from0 = pairAt == default ? door + front * (pathEnd + 0.3f) : pairAt;
            float wa = WalkTime(from0, startA, Walk), wb = WalkTime(from0 + side * 0.08f, startB, Walk);
            Go(s, ma, 0f, wa, startA, door, Walk); Go(s, mb, 0f, wb, startB, door, Walk);
            t = Mathf.Max(wa, wb);
            if (mp >= 0)
            {
                var pf = priestAt == default ? door - front * ChurchGeo.Inside : priestAt;
                float wp = WalkTime(pf, priestSpot, Walk);
                Go(s, mp, 0f, wp, priestSpot, door + front, Walk); t = Mathf.Max(t, wp);
            }
            for (int i = 0; i < n; i++)
            {
                row[i] = WeddingRowSpot(i, n, door, front);
                bool kid = i < kidCount;
                float w = WalkTime(guestAt[i], row[i], kid ? KidWalk : Walk);
                Go(s, mg[i], 0f, w, row[i], row[i] - side * Mathf.Sign(Vector2.Dot(row[i] - door, side)), kid ? KidWalk : Walk);
                t = Mathf.Max(t, w);
            }
            float t1 = t + ChurchGeo.WedWait;
            // standing and waiting (out of step); the pair holding hands
            s.Part(ma, Mathf.Max(wa, 0f), t1, startA, door, DollStyle.Stand, HoldHandRPose);
            s.Part(mb, Mathf.Max(wb, 0f), t1, startB, door, DollStyle.Stand, HoldHandLPose);
            if (mp >= 0) s.Part(mp, FirstEnd(s, mp), t1, priestSpot, door + front, DollStyle.Stand, WatchPose);
            for (int i = 0; i < n; i++)
            {
                var face = row[i] - side * Mathf.Sign(Vector2.Dot(row[i] - door, side));
                s.Part(mg[i], FirstEnd(s, mg[i]), t1, row[i], face, DollStyle.Stand, i % 3 == 0 ? WaitShiftAPose : i % 3 == 1 ? WaitShiftBPose : (CampPoseFn)WaitShiftCPose);
            }
            // 2 in: the priest first, then the pair up the path hand in hand, then the guests, nearest the door first
            t = t1;
            var pin = door - front * ChurchGeo.Inside;
            if (mp >= 0)
            {
                Go(s, mp, t, WalkTime(priestSpot, step, Walk), step, door, Walk);
                float pi = t + WalkTime(priestSpot, step, Walk);
                s.Part(mp, pi, pi + 0.3f, pin, door - front, DollStyle.Hidden, null, PropKind.None, Snap);
            }
            float pathW = WalkTime(startA, step, Walk * 0.6f);
            var wa2 = s.Part(ma, t + 0.6f, t + 0.6f + pathW, step - side * 0.045f, door, DollStyle.Stand, HoldHandRPose, PropKind.None, Walk * 0.6f); wa2.poseWalking = true;
            var wb2 = s.Part(mb, t + 0.6f, t + 0.6f + pathW, step + side * 0.045f, door, DollStyle.Stand, HoldHandLPose, PropKind.None, Walk * 0.6f); wb2.poseWalking = true;
            float pairIn = t + 0.6f + pathW;
            s.a = pairIn;
            s.Part(ma, pairIn, pairIn + 0.3f, door - front * (ChurchGeo.Inside + 0.02f), door - front, DollStyle.Hidden, null, PropKind.None, Snap);
            s.Part(mb, pairIn, pairIn + 0.3f, door - front * (ChurchGeo.Inside + 0.03f), door - front, DollStyle.Hidden, null, PropKind.None, Snap);
            // the peeking kids (the first two guests, kids when there are any) stay outside
            int peekers = Mathf.Min(2, n);
            float lastIn = pairIn;
            var gin = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                gin[i] = door - front * (ChurchGeo.Inside + 0.04f + 0.012f * i);
                if (i < peekers) continue;
                float go = pairIn + 0.2f + (i - peekers) * 0.25f;
                float w = WalkTime(row[i], step, Walk);
                s.Part(mg[i], t1, go, row[i], door, DollStyle.Stand, WaitShiftAPose);
                Go(s, mg[i], go, w, step, door, Walk);
                s.Part(mg[i], go + w, go + w + 0.3f, gin[i], door - front, DollStyle.Hidden, null, PropKind.None, Snap);
                lastIn = Mathf.Max(lastIn, go + w + 0.3f);
            }
            float t3 = Mathf.Max(t1 + ChurchGeo.WedIn, lastIn);
            // 3 inside: notes from the door; two kids peek round the frame
            for (float tn = t3; tn < t3 + ChurchGeo.WedInside; tn += 1f) Do(s, tn, ChurchFx.Notes, door, ChurchGeo.FrameTop);
            for (int i = 0; i < peekers; i++)
            {
                var peek = door + front * 0.05f + side * (i == 0 ? -1f : 1f) * 0.08f;
                float w = WalkTime(row[i], peek, KidWalk);
                s.Part(mg[i], t1, pairIn, row[i], door, DollStyle.Stand, WaitShiftBPose);
                Go(s, mg[i], pairIn, w, peek, door, KidWalk);
                s.Part(mg[i], pairIn + w, t3 + ChurchGeo.WedInside, peek, door - side * (i == 0 ? -1f : 1f) * 0.05f, DollStyle.Peek, PeekInPose);
            }
            float t4 = t3 + ChurchGeo.WedInside;
            // everyone inside stays hidden till then
            if (mp >= 0) HoldHidden(s, mp, FirstHidden(s, mp) + 0.3f, t4 + 0.6f, pin, door);
            HoldHidden(s, ma, pairIn + 0.3f, t4, door - front * (ChurchGeo.Inside + 0.02f), door);
            HoldHidden(s, mb, pairIn + 0.3f, t4, door - front * (ChurchGeo.Inside + 0.03f), door);
            // 4 out: the pair first, hand in hand, to the path's middle; the guests back to their rows; petals
            var pairStop = door + front * (0.16f + ChurchGeo.RowStep * Mathf.Max(0, rows - 1) * 0.5f);
            float pw = WalkTime(step, pairStop, Walk * 0.6f);
            var oa = s.Part(ma, t4, t4 + pw, pairStop - side * 0.045f, pairStop + front, DollStyle.Stand, HoldHandRPose, PropKind.None, Walk * 0.6f); oa.poseWalking = true;
            var ob = s.Part(mb, t4, t4 + pw, pairStop + side * 0.045f, pairStop + front, DollStyle.Stand, HoldHandLPose, PropKind.None, Walk * 0.6f); ob.poseWalking = true;
            s.b = t4;
            float tout = t4 + pw;
            var back = new float[n];
            for (int i = peekers; i < n; i++)
            {
                float o = t4 + 0.5f + (i - peekers) * 0.15f;
                HoldHidden(s, mg[i], FirstHidden(s, mg[i]) + 0.3f, o, gin[i], door);
                float w = WalkTime(step, row[i], Walk * 1.3f);
                Go(s, mg[i], o, w, row[i], pairStop, Walk * 1.3f);
                back[i] = o + w;
                tout = Mathf.Max(tout, o + w);
            }
            for (int i = 0; i < peekers; i++)
            {
                float w = WalkTime(PosAt(s, mg[i], t4), row[i], KidWalk);
                Go(s, mg[i], t4, w, row[i], pairStop, KidWalk);
                back[i] = t4 + w;
            }
            if (mp >= 0) { Go(s, mp, t4 + 0.6f, 0.5f, priestSpot, pairStop, Walk); }
            float t5 = Mathf.Max(t4 + ChurchGeo.WedOut, tout + 0.3f);
            s.Part(ma, t4 + pw, t5 + 1.2f, pairStop - side * 0.045f, pairStop + side, DollStyle.Stand, HoldHandRPose);
            s.Part(mb, t4 + pw, t5 + 1.2f, pairStop + side * 0.045f, pairStop - side, DollStyle.Stand, HoldHandLPose);
            for (int i = 0; i < n; i++)
            {
                float o = back[i];
                float throwAt = Mathf.Max(o, t4 + pw + 0.25f * (i % 4));
                if (throwAt > o) s.Part(mg[i], o, throwAt, row[i], pairStop, DollStyle.Stand);
                s.Part(mg[i], throwAt, throwAt + 0.7f, row[i], pairStop, DollStyle.Stand, PetalThrowPose);
                Do(s, throwAt + 0.33f, ChurchFx.Petals, pairStop, 0.15f, mg[i]);
                s.Part(mg[i], throwAt + 0.7f, t5 + 1.2f, row[i], pairStop, DollStyle.Cheer);
            }
            if (mp >= 0) s.Part(mp, t4 + 1.1f, t5 + 1.2f, priestSpot, pairStop, DollStyle.Stand, ClapPose);
            // 5 the ring dance on the square, the pair in the middle
            t = t5 + 1.2f;
            var centre = door + front * ChurchGeo.DanceOut;
            float r = ChurchGeo.DanceR;
            float tr = 0f;
            for (int i = 0; i < n; i++)
            {
                float ang = Mathf.Atan2(-front.y, -front.x) + Mathf.PI / Mathf.Max(n, 1) + i * Mathf.PI * 2f / Mathf.Max(n, 1);
                var spot = centre + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * r;
                float w = WalkTime(row[i], spot, Walk * 1.2f);
                Go(s, mg[i], t, w, spot, centre, Walk * 1.2f);
                tr = Mathf.Max(tr, w);
            }
            float pc = WalkTime(pairStop, centre, Walk);
            Go(s, ma, t, pc, centre - side * 0.05f, centre + side, Walk); Go(s, mb, t, pc, centre + side * 0.05f, centre - side, Walk);
            tr = Mathf.Max(tr, pc);
            float d0 = t + tr, d1 = d0 + ChurchGeo.WedDance;
            for (int i = 0; i < n; i++)
                s.Part(mg[i], FirstEndAfter(s, mg[i], t), d1, PosAt(s, mg[i], t + 0.01f), centre, DollStyle.RingDance);
            s.Part(ma, t + pc, d1, centre - side * 0.05f, centre + side, DollStyle.Stand, PairTurnPose);
            s.Part(mb, t + pc, d1, centre + side * 0.05f, centre - side, DollStyle.Stand, PairTurnPose);
            if (mp >= 0) s.Part(mp, t5 + 1.2f, d1, priestSpot, centre, DollStyle.Stand, ClapPose);
            // the dance's end beat: everyone cheers the pair
            for (int i = 0; i < n; i++) s.Part(mg[i], d1, d1 + 1f, PosAt(s, mg[i], d1 - 0.01f), centre, DollStyle.Cheer);
            s.Part(ma, d1, d1 + 1f, centre - side * 0.05f, centre + front, DollStyle.Wave); s.Part(mb, d1, d1 + 1f, centre + side * 0.05f, centre + front, DollStyle.Wave);
            if (mp >= 0) s.Part(mp, d1, d1 + 1f, priestSpot, centre, DollStyle.Cheer);
            s.c = d0;
            FillGaps(s);
            return s;
        }

        /// <summary>Every member's parts in time order, with no hole between two (a hole would hand the doll back to its plan mid-scene): a
        /// hole is held where the part before it left them (unseen if they were inside); before the first, they stay where the plan has them.</summary>
        public static void FillGaps(CampScene s)
        {
            for (int m = 0; m < s.parts.Count; m++)
            {
                var l = s.parts[m];
                l.Sort((x, y) => x.from.CompareTo(y.from));
                var add = new List<CampPart>();
                if (l.Count > 0 && l[0].from > 1e-3f) add.Add(new CampPart { from = 0f, to = l[0].from, keepSpot = true, style = DollStyle.Stand, roofs = s.roofs });
                for (int i = 1; i < l.Count; i++)
                {
                    var a = l[i - 1];
                    if (l[i].from <= a.to + 1e-3f) continue;
                    add.Add(new CampPart { from = a.to, to = l[i].from, pos = a.pos, face = a.face, keepSpot = a.keepSpot, prop = a.prop, slot = a.slot, speed = a.speed, roofs = s.roofs, fit = a.fit, fitDeep = a.fitDeep,
                        style = a.style == DollStyle.Hidden || a.style == DollStyle.Sit ? a.style : DollStyle.Stand });
                }
                if (add.Count == 0) continue;
                l.AddRange(add);
                l.Sort((x, y) => x.from.CompareTo(y.from));
            }
        }

        // ================================================================== the church square's benches (owner 2026-12-02)
        /// <summary>The sitter's lift on a church square bench (the long table's bench sit, #693's SitOn: on the ground at −0.03, so +0.03).</summary>
        static float BenchLift => PropGeo.SeatLift(PropGeo.BenchTop) + 0.03f;
        /// <summary>Sitting down onto the bench (0.5 s): seated, the lift rising to the seat, a little squash as they land (the hit).</summary>
        public static void BenchSitDownPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len * 0.8f);
            Seated(ref p); p.lift += BenchLift * k; p.squash -= 0.06f * Bump(t, len * 0.85f, len * 0.3f); p.lean += 10f * (1f - k);
        }
        /// <summary>Sitting on the bench: a slow sway, the head turning now and then.</summary>
        public static void BenchSitPose(ref DollPose p, float t, float len)
        {
            Seated(ref p); p.lift += BenchLift; p.lean += 3f * Mathf.Sin(t * 0.7f); p.yaw += 10f * Mathf.Sin(t * 0.35f);
        }
        /// <summary>Sitting, a slow nod every 4 s (an old one dozing in the sun after the service).</summary>
        public static void BenchNodPose(ref DollPose p, float t, float len)
        {
            Seated(ref p); p.lift += BenchLift; p.lean += 14f * Bump(Mathf.Repeat(t, 4f), 2.6f, 1.0f);
            p.armL = Lerp(p.armL, new Vector3(30f, 0f, 25f), 0.8f); p.armR = Lerp(p.armR, new Vector3(30f, 0f, -25f), 0.8f); // hands in the lap
        }
        /// <summary>Up from the bench (0.5 s): a hand on the knee, the lift down to the ground, a lean forward.</summary>
        public static void BenchStandUpPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len);
            p.lift += BenchLift * (1f - k) - 0.03f * (1f - k); p.lean += 18f * Bump(t, len * 0.4f, len * 0.5f);
            p.armR = Lerp(p.armR, new Vector3(40f, 0f, 6f), 1f - k);
        }
        static void BenchChat(ref DollPose p, float t, float turn)
        {
            Seated(ref p); p.lift += BenchLift; p.yaw += turn;
            // talking in turns of 2.5 s: this one's hand up while it's theirs (the other half of the time they listen, a nod)
            float phase = Mathf.Repeat(t + (turn > 0f ? 0f : 2.5f), 5f);
            if (phase < 2.5f) { float g = Mathf.Abs(Mathf.Sin(phase * 2.6f)); p.armR = Lerp(p.armR, new Vector3(55f + 25f * g, 0f, 12f), In(phase, 0f, 0.3f) * (1f - In(phase, 2.2f, 0.3f))); }
            else p.lean += 6f * Bump(phase, 3.6f, 0.5f);
        }
        /// <summary>Chatting on the bench, turned toward the one on the right (+20 deg) / the left (−20 deg); talking in turns.</summary>
        public static void BenchChatLPose(ref DollPose p, float t, float len) => BenchChat(ref p, t, 20f);
        public static void BenchChatRPose(ref DollPose p, float t, float len) => BenchChat(ref p, t, -20f);
        /// <summary>A laugh on the bench (1.2 s): leaning back, shoulders bobbing.</summary>
        public static void BenchLaughPose(ref DollPose p, float t, float len)
        {
            Seated(ref p); p.lift += BenchLift; p.lean -= 12f * Bump(t, len * 0.5f, len * 0.5f); p.offset.y += 0.006f * Mathf.Abs(Mathf.Sin(t * 14f)) * Bump(t, len * 0.5f, len * 0.5f);
        }
        /// <summary>A kid climbs onto the bench's end (0.5 s): a knee up, the lift to the seat, arms forward then out.</summary>
        public static void BenchClimbPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len);
            p.lift += PropGeo.BenchTop * k; p.lean += 20f * Bump(t, len * 0.4f, len * 0.5f);
            p.armL = Lerp(new Vector3(70f, 0f, -10f), new Vector3(20f, 0f, -90f), k); p.armR = Lerp(new Vector3(70f, 0f, 10f), new Vector3(20f, 0f, 90f), k);
        }
        /// <summary>Walking along the seat, arms out, wobbling (B57.j's log balance: roll ±8 deg at 2 Hz).</summary>
        public static void BenchBalancePose(ref DollPose p, float t, float len)
        {
            p.lift += PropGeo.BenchTop;
            float w = Mathf.Sin(t * 2f * Mathf.PI * 2f);
            p.roll += 8f * w; p.armL = new Vector3(20f, 0f, -90f + 14f * w); p.armR = new Vector3(20f, 0f, 90f + 14f * w);
        }
        /// <summary>Standing tall on the bench's end, waving both arms over the head ("look at me").</summary>
        public static void BenchWavePose(ref DollPose p, float t, float len)
        {
            p.lift += PropGeo.BenchTop; float w = Mathf.Sin(t * 9f);
            p.armL = new Vector3(165f, 0f, -20f + 15f * w); p.armR = new Vector3(165f, 0f, 20f - 15f * w); p.offset.y += 0.006f * Mathf.Abs(w);
        }
        /// <summary>The jump off (0.45 s): from the seat to the ground in an arc, arms out.</summary>
        public static void BenchJumpPose(ref DollPose p, float t, float len)
        {
            float k = Mathf.Clamp01(t / Mathf.Max(0.05f, len));
            p.lift += Mathf.Lerp(PropGeo.BenchTop, 0f, k) + 0.06f * Mathf.Sin(k * Mathf.PI);
            p.armL = new Vector3(60f, 0f, -60f); p.armR = new Vector3(60f, 0f, 60f);
        }

        /// <summary>
        /// The church square's benches, sat on (owner 2026-12-02): one or two (old ones after the rest-day service, or a pair in the evening) walk to the
        /// bench, stand before their seat, turn and sit down; sit <paramref name="seconds"/> (the old ones dozing with a slow nod, now and then a word;
        /// <paramref name="chat"/>: the pair turned to each other, talking in turns, a laugh halfway); then up (a hand on the knee) and away together.
        /// <see cref="CampScene.a"/>: seated; <see cref="CampScene.b"/>: up.
        /// </summary>
        public static CampScene BenchSit(IReadOnlyList<int> keys, IReadOnlyList<Vector2> at, SquareItem bench, float seconds, float time, bool chat)
        {
            int n = Mathf.Min(SquareItem.Seats, Mathf.Min(keys.Count, at.Count));
            var s = new CampScene(chat ? CampUse.ChurchBenchChat : CampUse.ChurchBenchSit, time, bench.at) { holdFocus = true, p0 = bench.at, p1 = bench.facing };
            var m = new int[n];
            float sit = 0f;
            for (int i = 0; i < n; i++)
            {
                m[i] = s.Add(keys[i]);
                int seat = n == 1 ? (H(keys[i], 0, 31) < 0.5f ? 0 : 1) : i;
                var before = bench.Before(seat);
                float w = WalkTime(at[i], before, Walk);
                Go(s, m[i], 0f, w, before, before + bench.facing, Walk);
                sit = Mathf.Max(sit, w);
            }
            sit += 0.3f;
            s.a = sit + 0.5f;
            float up = s.a + Mathf.Max(6f, seconds);
            s.b = up;
            for (int i = 0; i < n; i++)
            {
                int seat = n == 1 ? (H(keys[i], 0, 31) < 0.5f ? 0 : 1) : i;
                var seatAt = bench.Seat(seat); var face = seatAt + bench.facing;
                float arrive = FirstEnd(s, m[i]);
                s.Part(m[i], arrive, sit, bench.Before(seat), face, DollStyle.Stand); // a moment, turned out
                s.Part(m[i], sit, s.a, seatAt, face, DollStyle.Sit, BenchSitDownPose, PropKind.None, 0.2f);
                if (chat)
                {
                    float half = s.a + (up - s.a) * 0.5f;
                    CampPoseFn talk = seat == 0 ? BenchChatLPose : BenchChatRPose;
                    s.Part(m[i], s.a, half, seatAt, face, DollStyle.Sit, talk);
                    s.Part(m[i], half, half + 1.2f, seatAt, face, DollStyle.Sit, BenchLaughPose);
                    s.Part(m[i], half + 1.2f, up, seatAt, face, DollStyle.Sit, talk);
                }
                else
                {
                    float mid = s.a + (up - s.a) * (0.45f + 0.1f * i);
                    s.Part(m[i], s.a, mid, seatAt, face, DollStyle.Sit, BenchNodPose);
                    s.Part(m[i], mid, up, seatAt, face + bench.Across * (seat == 0 ? 0.6f : -0.6f), DollStyle.Sit, BenchSitPose); // a word to the other, or a look round
                }
                s.Part(m[i], up, up + 0.5f, bench.Before(seat), face, DollStyle.Stand, BenchStandUpPose, PropKind.None, 0.15f).poseWalking = true;
                var away = bench.at + bench.facing * 0.35f + bench.Across * (seat == 0 ? -0.06f : 0.06f);
                Go(s, m[i], up + 0.5f + 0.2f * i, WalkTime(bench.Before(seat), away, Walk), away, away + bench.facing, Walk);
            }
            FillGaps(s);
            return s;
        }

        /// <summary>
        /// A kid on the church square's bench (owner 2026-12-02): runs to one end, climbs up (0.5 s), walks the seat to the other end arms out and wobbling
        /// (B57.j's balance), stands tall and waves both arms (1.2 s), jumps off (a bounce, dust), a laugh and off. <see cref="CampScene.a"/>: up on it;
        /// <see cref="CampScene.b"/>: the landing.
        /// </summary>
        public static CampScene BenchKid(int kid, Vector2 at, SquareItem bench, float time)
        {
            var s = new CampScene(CampUse.ChurchBenchKid, time, bench.at) { holdFocus = true, p0 = bench.at, p1 = bench.facing };
            int m = s.Add(kid);
            var across = bench.Across;
            float sideSign = Vector2.Dot(at - bench.at, across) >= 0f ? 1f : -1f; // climb on at the near end
            var endA = bench.at + across * (sideSign * (bench.halfLong - 0.03f)); var endB = bench.at - across * (sideSign * (bench.halfLong - 0.03f));
            var foot = endA + across * (sideSign * 0.06f);
            float t = WalkTime(at, foot, KidWalk);
            Go(s, m, 0f, t, foot, endA, KidWalk);
            s.Part(m, t, t + 0.5f, endA, endB, DollStyle.Stand, BenchClimbPose, PropKind.None, 0.15f).poseWalking = true; t += 0.5f;
            s.a = t;
            const float Pace = 0.08f;
            float len = Mathf.Max(1f, (endB - endA).magnitude / Pace);
            s.Part(m, t, t + len, endB, endB - across * sideSign, DollStyle.Stand, BenchBalancePose, PropKind.None, Pace).poseWalking = true; t += len;
            s.Part(m, t, t + 1.2f, endB, endB + bench.facing, DollStyle.Stand, BenchWavePose); t += 1.2f;
            var land = endB + bench.facing * 0.12f;
            s.Part(m, t, t + 0.45f, land, land + bench.facing, DollStyle.Stand, BenchJumpPose, PropKind.None, 0.3f).poseWalking = true; t += 0.45f;
            s.b = t;
            s.Fx(t, CampFxKind.Dust, G(land, 0.005f), 0.4f, 3);
            s.Part(m, t, t + 0.8f, land, land + bench.facing, DollStyle.Laugh); t += 0.8f;
            var away = land + bench.facing * 0.3f;
            Go(s, m, t, WalkTime(land, away, KidRun), away, away + bench.facing, KidRun, true);
            FillGaps(s);
            return s;
        }

        /// <summary>The end of member <paramref name="m"/>'s first part (their arrival).</summary>
        static float FirstEnd(CampScene s, int m) => s.parts[m].Count > 0 ? s.parts[m][0].to : 0f;

        /// <summary>The end of the member's last part that began at or after <paramref name="u"/> and before the next (the walk begun at <paramref name="u"/>).</summary>
        static float FirstEndAfter(CampScene s, int m, float u)
        {
            float e = u;
            foreach (var p in s.parts[m]) if (p.from >= u - 1e-4f && p.from <= u + 1e-4f) e = Mathf.Max(e, p.to);
            return e;
        }
    }
}
