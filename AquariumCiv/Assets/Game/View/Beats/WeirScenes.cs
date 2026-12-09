// #432 (docs/design/animation-specs.md B19; research 18 §5.5): the weir's build scene and the morning lift, as pure CampScene builders (the
// #692 kit). The build: two villagers take the stakes from the bundle on the bank, wade into the canal's mouth and drive them in along the
// fence's two arms (Hammer strikes, a Ring on the water at each), weave the wattle, and one sets the basket trap in the gap. The lift (each
// morning at view hour 7, ~25 s): the two wade knee-deep to the trap from either side, bend (lean 35) and lift it together (both arms x 60
// -> 120 in 0.8 s, Back), the water pours out (Droplets 10, aimed down); 2 in 3 mornings 1-3 fish flap inside (one flips out and back:
// View/WeirLife.cs draws them), they carry it to the bank between them and tip it into a basket (Squash), and set the trap back in (Ring);
// 1 in 3 it is empty: they look at each other, shrug, and set it straight back. Every spot comes from the director (View/CampLife.Weir.cs):
// the weir's lot. The poses are named (PoseOf) so the AnimBench clips step them (Tools/AnimBench/clips/432-*). Every number [est].
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;

namespace AquariumCiv.View
{
    public static class WeirScenes
    {
        /// <summary>A grown-up's walk and wade (box units a second), and how deep a wade sinks the doll (knee-deep).</summary>
        public const float Walk = 0.22f, Wade = 0.09f, WadeSink = 0.04f;
        /// <summary>The build: strikes a stake takes and their beat (s), seconds of wattle per arm, the trap's set-down.</summary>
        public const int StakeStrikes = 2;
        public const float StrikeEvery = 0.5f, WeaveSeconds = 2.4f, SetSeconds = 1.0f;
        /// <summary>#917: the first contact of <see cref="StakePose"/> (s into it; its hit window opens at 0.82 of a beat).</summary>
        public const float FirstHit = 0.82f * StrikeEvery;
        /// <summary>#917 (owner 2026-12-08, "they should just hammer it in"): once at the first stake a builder drives the whole arm in one
        /// rhythm, the hits <see cref="StrikeEvery"/> apart from the first stake to the last. Between stakes they side-step to the next stand
        /// while the hammer goes up (the first <see cref="StepSeconds"/> of the next stake's strikes, done before its first contact at
        /// <see cref="FirstHit"/>): knee-deep, the feet unseen, so a glide (CampPart.glide), never a walk.</summary>
        public const float StepSeconds = 0.3f;
        /// <summary>The lift: the bend (lean 35), the lift together (0.8 s, Back), the look at what is inside, the flip of one fish (from the
        /// look's start, its length), the empty trap's look and shrug, the tip into the basket, the trap set back in, the end beat.</summary>
        public const float BendSeconds = 0.6f, LiftSeconds = 0.8f, LookSeconds = 3.5f, FlipAt = 0.7f, FlipSeconds = 0.6f,
            FaceSeconds = 0.9f, ShrugSeconds = 0.8f, TipSeconds = 0.9f, EndSeconds = 2.0f;
        /// <summary>Where the two stand to lift: down the canal from the trap, and either side of it (inside the 0.1 u channel).</summary>
        public const float LiftDown = 0.03f, LiftSide = 0.065f;
        /// <summary>Carrying the trap between them: how far apart they walk (along the canal), and the bank basket's spot past the bank point.</summary>
        public const float CarryApart = 0.045f, BasketOut = 0.05f;
        /// <summary>The lifted trap's height (box units over the ground) at the top of the lift.</summary>
        public const float HoldHeight = 0.075f;

        /// <summary>The fence (the weir's frame: local x across the canal, local -z down it; View/PiecesWeir.cs draws it from these): half its
        /// span across the canal, how far the V's point sits down the canal from its arms' ends, the gap left at the point for the trap (half),
        /// the stakes' spacing; the trap's spot in the gap.</summary>
        public const float HalfSpan = 0.1f, VDepth = 0.035f, GapHalf = 0.026f, StakeGap = 0.019f;
        public static readonly Vector3 TrapLocal = new Vector3(0f, 0f, -VDepth - 0.012f);
        /// <summary>The outer end of one arm of the V (on the bank) and its inner end beside the gap.</summary>
        public static Vector3 ArmEnd(int side) => new Vector3(side * HalfSpan, 0f, 0f);
        public static Vector3 ArmTip(int side) => new Vector3(side * GapHalf, 0f, -VDepth);

        static Vector2 Right(Vector2 down) => new Vector2(-down.y, down.x);
        static Vector3 G(Vector2 p, float h = 0f) => new Vector3(p.x, h, p.y);
        static Vector2 Unit(Vector2 v, Vector2 fb) => v.sqrMagnitude > 1e-6f ? v.normalized : fb;
        static float WalkTime(Vector2 a, Vector2 b, float speed) => Mathf.Clamp((b - a).magnitude / speed + 0.2f, 0.3f, 9f);

        // ================================================================== the poses (named for AnimBench)
        public static CampPoseFn PoseOf(string name) => name switch
        {
            "WeirWade" => WadePose, "WeirStake" => StakePose, "WeirStakeOn" => StakeOnPose, "WeirWeave" => WeavePose, "WeirSet" => SetPose, "WeirBendLift" => BendLiftPose,
            "WeirHold" => HoldPose, "WeirShrug" => ShrugPose, "WeirCarry" => CarryPose, "WeirCarryWade" => CarryWadePose, "WeirTip" => TipPose, "WeirStandBack" => StandBackPose,
            _ => null,
        };

        /// <summary>Knee-deep in the canal (the doll sinks <see cref="WadeSink"/>).</summary>
        public static void WadePose(ref DollPose p, float t, float len) { p.offset.y -= WadeSink; }

        /// <summary>B19 build: a stake driven into the bed, knee-deep: the hammer up (arm x 150) and down (x 95), the hit at the bottom
        /// (the Ring on the water answers it), the other hand steadying the stake.</summary>
        public static void StakePose(ref DollPose p, float t, float len) => Strike(ref p, t, In(t, 0f, 0.2f));

        /// <summary>#917: the next stake along the arm, the rhythm unbroken: <see cref="StakePose"/> with the steadying hand already on the
        /// stakes (no reach from rest at each stake), laid over the side step to it (<see cref="StepSeconds"/>, as the hammer goes up).</summary>
        public static void StakeOnPose(ref DollPose p, float t, float len) => Strike(ref p, t, 1f);

        static void Strike(ref DollPose p, float t, float steady)
        {
            p.offset.y -= WadeSink;
            float ph = Mathf.Repeat(t / StrikeEvery, 1f);
            float up = ph < 0.6f ? Smooth(ph / 0.6f) : 1f - Smooth((ph - 0.6f) / 0.25f);
            p.armR = new Vector3(Mathf.Lerp(95f, 150f, up), 0f, 8f);
            p.armL = Lerp(p.armL, new Vector3(70f, 0f, -12f), steady);
            p.lean += 10f + 8f * (1f - up);
            if (ph > 0.82f && ph < 0.9f) p.hit = 1f;
        }

        /// <summary>B19 build: the wattle woven along an arm, knee-deep: both arms x 60 <-> 80 in turn, a small lean.</summary>
        public static void WeavePose(ref DollPose p, float t, float len)
        {
            p.offset.y -= WadeSink;
            float w = Mathf.Sin(t * Mathf.PI * 2f / 0.8f);
            p.armL = new Vector3(70f + 10f * w, 0f, -18f); p.armR = new Vector3(70f - 10f * w, 0f, 18f);
            p.lean += 16f; p.roll += 3f * w;
        }

        /// <summary>The trap set down into the gap (or back in after the lift): bend (lean 35), both arms down (x 120 -> 50), the hit as it
        /// meets the water.</summary>
        public static void SetPose(ref DollPose p, float t, float len)
        {
            p.offset.y -= WadeSink;
            float k = In(t, 0f, len * 0.6f);
            p.lean += 35f * Bump(t, 0f, len);
            p.armL = Lerp(new Vector3(120f, 0f, -16f), new Vector3(50f, 0f, -16f), k); p.armR = Lerp(new Vector3(120f, 0f, 16f), new Vector3(50f, 0f, 16f), k);
            if (t > len * 0.55f && t < len * 0.67f) p.hit = 1f;
        }

        /// <summary>B19 the lift: bend (lean 35 over <see cref="BendSeconds"/>, both hands down to the trap, x 60), then lift it together: both
        /// arms x 60 -> 120 over <see cref="LiftSeconds"/> on a Back ease, the body straightening. The hit is the grip at the bend's bottom
        /// (the hands on the trap in the water: a Ring); the water pours out as it clears (the director's Droplets).</summary>
        public static void BendLiftPose(ref DollPose p, float t, float len)
        {
            p.offset.y -= WadeSink;
            float bend = In(t, 0f, BendSeconds);
            float u = Mathf.Clamp01((t - BendSeconds) / LiftSeconds);
            float lift = Easing.Apply(Ease.Back, u);
            p.lean += 35f * bend * (1f - Mathf.Clamp01(lift));
            float x = Mathf.LerpUnclamped(60f, 120f, lift);
            p.armL = Lerp(p.armL, new Vector3(x, 0f, -16f), bend); p.armR = Lerp(p.armR, new Vector3(x, 0f, 16f), bend);
            if (t > BendSeconds - 0.12f && t < BendSeconds) p.hit = 1f; // the grip
        }

        /// <summary>The trap held up between them (arms x 120), looking in: a small nod down at it.</summary>
        public static void HoldPose(ref DollPose p, float t, float len)
        {
            p.offset.y -= WadeSink;
            p.armL = new Vector3(120f, 0f, -16f); p.armR = new Vector3(120f, 0f, 16f);
            p.lean += 6f + 4f * Bump(t, 0.2f, 0.6f);
        }

        /// <summary>The empty trap: still held low in one hand each (x 75), the shoulders up and the free hands out (z +/-50): a shrug.</summary>
        public static void ShrugPose(ref DollPose p, float t, float len)
        {
            p.offset.y -= WadeSink;
            float u = Bump(t, 0f, len);
            p.armR = new Vector3(75f, 0f, 16f);
            p.armL = Lerp(new Vector3(75f, 0f, -16f), new Vector3(30f, 0f, -55f), u);
            p.offset.y += 0.007f * u; p.roll += 4f * u;
        }

        /// <summary>Carrying the trap between them on the bank (arms x 80; <see cref="CarryWadePose"/> in the water).</summary>
        public static void CarryPose(ref DollPose p, float t, float len)
        {
            p.armL = new Vector3(80f, 0f, -16f); p.armR = new Vector3(80f, 0f, 16f);
            p.lean += 4f;
        }

        /// <summary>Carrying the trap between them through the water (knee-deep).</summary>
        public static void CarryWadePose(ref DollPose p, float t, float len) { CarryPose(ref p, t, len); p.offset.y -= WadeSink; }

        /// <summary>The trap tipped into the basket on the bank (arms x 80 -> 125, lean 20), the hit as the fish slide out (the basket squashes).</summary>
        public static void TipPose(ref DollPose p, float t, float len)
        {
            float k = Bump(t, 0f, len);
            p.armL = new Vector3(80f + 45f * k, 0f, -16f); p.armR = new Vector3(80f + 45f * k, 0f, 16f); p.lean += 20f * k;
            if (t > len * 0.45f && t < len * 0.58f) p.hit = 1f;
        }

        /// <summary>The end beat: on the bank, hands on hips (arms z +/-70), a nod.</summary>
        public static void StandBackPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.3f);
            p.armL = Lerp(p.armL, new Vector3(-10f, 0f, -70f), u); p.armR = Lerp(p.armR, new Vector3(-10f, 0f, 70f), u);
            p.lean += 8f * Bump(t, 0.5f, 0.35f);
        }

        // ================================================================== the geometry (the lot's frame, as Pieces.Weir)
        /// <summary>A point in the weir's frame: <paramref name="centre"/> the lot's middle, <paramref name="down"/> down the canal (the lot's
        /// front); local x across (Pieces' local +x is the right of the front), local z up the canal.</summary>
        public static Vector2 Local(Vector2 centre, Vector2 down, Vector3 local) => centre + Right(down) * local.x - down * local.z;

        /// <summary>The trap's spot in the water (TrapLocal in the weir's frame).</summary>
        public static Vector2 TrapAt(Vector2 centre, Vector2 down) => Local(centre, down, TrapLocal);

        /// <summary>Where the bank basket stands: past the bank point, away from the water.</summary>
        public static Vector2 BasketAt(Vector2 centre, Vector2 bank) => bank + Unit(bank - centre, Vector2.right) * BasketOut;

        // ================================================================== the build (once)
        /// <summary>B19 build: <paramref name="builders"/> (1-2; from <paramref name="at"/>) take stakes from the bundle by <paramref name="bank"/>,
        /// wade into the canal's mouth (the weir at <paramref name="centre"/>, its point down the canal along <paramref name="down"/>) and each
        /// drive one arm's stakes (Rings at each strike), then weave that arm's wattle; the first then fetches the trap from the bank and sets it
        /// in the gap (a Ring). Both wade out and stand back on the bank. <see cref="CampScene.a"/>: the last stake driven (the fence stands);
        /// <see cref="CampScene.b"/>: the wattle woven; <see cref="CampScene.c"/>: the trap set (WeirLife shows it from then).</summary>
        public static CampScene WeirBuild(IList<int> builders, IList<Vector2> at, Vector2 centre, Vector2 down, Vector2 bank, float t0)
        {
            down = Unit(down, Vector2.down);
            var s = new CampScene(CampUse.WeirBuild, t0, centre) { holdFocus = true, p0 = centre, p1 = down };
            int n = Mathf.Clamp(builders.Count, 1, 2);
            var ms = new int[n]; var cur = new Vector2[n]; var t = new float[n];
            for (int b = 0; b < n; b++) { ms[b] = s.Add(builders[b]); cur[b] = at[b]; }
            var right = Right(down);
            var edge = centre + Unit(bank - centre, right) * 0.06f; // the water's edge on the bank's side
            // the stakes: each builder an arm (one builder: both arms in turn)
            for (int side = -1, k = 0; side <= 1; side += 2, k++)
            {
                int b = Mathf.Min(n - 1, k), m = ms[b];
                // to the bundle, the stakes under the arm
                float w = WalkTime(cur[b], bank, Walk);
                s.Part(m, t[b], t[b] + w, bank, centre, DollStyle.Stand, null, PropKind.Stick, Walk); t[b] += w;
                w = WalkTime(bank, edge, Walk);
                s.Part(m, t[b], t[b] + w, edge, centre, DollStyle.Stand, null, PropKind.Hammer, Walk); t[b] += w;
                cur[b] = edge;
                var end = ArmEnd(side); var tip = ArmTip(side);
                int stakes = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(end, tip) / StakeGap) + 1);
                for (int i = 0; i < stakes; i++)
                {
                    var stake = Local(centre, down, Vector3.Lerp(end, tip, i / (float)(stakes - 1)));
                    var stand = StrikeStand(stake, down, StakeReach, StakeSide, out var aim); // on the downstream side of the fence, a hammer's length off (owner 2026-12-04: the head lands on the stake)
                    float strike = StakeStrikes * StrikeEvery;
                    if (i == 0)
                    {
                        // the wade in to the first stake, and #917's turn to it (they wade in facing away), then strike
                        float ww = WalkTime(cur[b], stand, Wade);
                        var wp = s.Part(m, t[b], t[b] + ww, stand, aim, DollStyle.Stand, WadePose, PropKind.Hammer, Wade); wp.poseWalking = true;
                        s.Fx(t[b] + ww * 0.5f, CampFxKind.WaterRing, G(Vector2.Lerp(cur[b], stand, 0.5f), 0.005f), 0.4f);
                        t[b] += ww;
                        float turn = TurnBeat(cur[b], stand, ww, aim, FirstHit);
                        if (turn > 0f) { s.Part(m, t[b], t[b] + turn, stand, aim, DollStyle.Stand, WadePose, PropKind.Hammer); t[b] += turn; }
                        s.Part(m, t[b], t[b] + strike, stand, aim, DollStyle.Stand, StakePose, PropKind.Hammer);
                    }
                    else
                    {
                        // #917 (owner 2026-12-08: "they should just hammer it in"): the next stake on the beat, side-stepping to it as the
                        // hammer goes up (every stand faces the same way along the arm, so no turn); no walk between stakes
                        var sp = s.Part(m, t[b], t[b] + strike, stand, aim, DollStyle.Stand, StakeOnPose, PropKind.Hammer, (stand - cur[b]).magnitude / StepSeconds);
                        sp.glide = true;
                    }
                    for (int q = 0; q < StakeStrikes; q++) s.Fx(t[b] + (q + 0.86f) * StrikeEvery, CampFxKind.WaterRing, G(stake, 0.005f), 0.5f);
                    t[b] += strike; cur[b] = stand;
                }
            }
            float staked = 0f; foreach (var x in t) staked = Mathf.Max(staked, x);
            s.a = staked;
            // the wattle: each along the arm they staked
            for (int side = -1, k = 0; side <= 1; side += 2, k++)
            {
                int b = Mathf.Min(n - 1, k), m = ms[b];
                if (t[b] < staked && n > 1) { s.Part(m, t[b], staked, cur[b], centre, DollStyle.Stand, WadePose, PropKind.Stick); t[b] = staked; } // both weave once the fence stands
                var mid = Local(centre, down, (ArmEnd(side) + ArmTip(side)) * 0.5f);
                var stand = mid + down * 0.035f;
                float ww = WalkTime(cur[b], stand, Wade);
                var wp = s.Part(m, t[b], t[b] + ww, stand, mid, DollStyle.Stand, WadePose, PropKind.Stick, Wade); wp.poseWalking = true;
                t[b] += ww;
                s.Part(m, t[b], t[b] + WeaveSeconds, stand, mid, DollStyle.Stand, WeavePose, PropKind.Stick);
                t[b] += WeaveSeconds; cur[b] = stand;
            }
            float woven = 0f; foreach (var x in t) woven = Mathf.Max(woven, x);
            s.b = woven;
            // the trap: the first builder fetches it from the bank and sets it in the gap
            {
                int m = ms[0]; float tb = t[0];
                var trap = TrapAt(centre, down);
                var stand = trap + down * 0.04f;
                float w = WalkTime(cur[0], edge, Wade);
                var wp = s.Part(m, tb, tb + w, edge, bank, DollStyle.Stand, WadePose, PropKind.None, Wade); wp.poseWalking = true; tb += w;
                w = WalkTime(edge, bank, Walk);
                s.Part(m, tb, tb + w, bank, bank + (bank - centre), DollStyle.Stand, null, PropKind.None, Walk); tb += w;
                w = WalkTime(bank, edge, Walk);
                s.Part(m, tb, tb + w, edge, trap, DollStyle.Stand, null, PropKind.Basket, Walk).slot = PropSlot.Arms; tb += w;
                w = WalkTime(edge, stand, Wade);
                var cp = s.Part(m, tb, tb + w, stand, trap, DollStyle.Stand, WadePose, PropKind.Basket, Wade); cp.slot = PropSlot.Arms; cp.poseWalking = true; tb += w;
                s.Part(m, tb, tb + SetSeconds, stand, trap, DollStyle.Stand, SetPose, PropKind.Basket).slot = PropSlot.Arms;
                s.Fx(tb + SetSeconds * 0.6f, CampFxKind.WaterRing, G(trap, 0.005f), 0.8f);
                tb += SetSeconds; t[0] = tb; cur[0] = stand;
            }
            s.c = t[0];
            // out of the water, onto the bank, stand back
            var onBank = new float[n]; var backAt = new Vector2[n];
            for (int b = 0; b < n; b++)
            {
                float from = t[b];
                backAt[b] = bank + down * (b == 0 ? -0.05f : 0.05f);
                float w = WalkTime(cur[b], edge, Wade);
                var wp = s.Part(ms[b], from, from + w, edge, bank, DollStyle.Stand, WadePose, PropKind.None, Wade); wp.poseWalking = true; from += w;
                w = WalkTime(edge, backAt[b], Walk);
                s.Part(ms[b], from, from + w, backAt[b], centre, DollStyle.Stand, null, PropKind.None, Walk); from += w;
                onBank[b] = from;
            }
            float done = s.c; foreach (var x in onBank) done = Mathf.Max(done, x);
            for (int b = 0; b < n; b++) s.Part(ms[b], onBank[b], done + EndSeconds, backAt[b], centre, DollStyle.Stand, StandBackPose); // the end beat together
            return s;
        }

        // ================================================================== the morning lift
        /// <summary>B19 the morning lift: <paramref name="a"/> and <paramref name="b"/> (from <paramref name="atA"/>, <paramref name="atB"/>) walk to
        /// the water's edge, wade knee-deep to either side of the trap, bend and lift it together (Droplets 10, aimed down, at the top).
        /// <paramref name="fish"/> &gt; 0: they look in (the fish flap, one flips out and back: WeirLife), carry it between them to the basket by
        /// <paramref name="bank"/>, tip it in (the basket squashes) and set the trap back in the gap (Ring). <paramref name="fish"/> 0: they look
        /// at each other, shrug, and set it straight back. Then out onto the bank and stand back (the end beat). <see cref="CampScene.kind"/>:
        /// the fish; <see cref="CampScene.a"/>: the lift's start (the bend); <see cref="CampScene.b"/>: the tip (-1 empty);
        /// <see cref="CampScene.c"/>: the trap back in; <see cref="CampScene.d"/>: the carry's start (-1 empty); <see cref="CampScene.p0"/>: the
        /// trap's spot, <see cref="CampScene.p1"/>: the bank basket's.</summary>
        public static CampScene WeirLift(int a, Vector2 atA, int b, Vector2 atB, Vector2 centre, Vector2 down, Vector2 bank, int fish, float t0)
        {
            down = Unit(down, Vector2.down);
            var right = Right(down);
            var trap = TrapAt(centre, down);
            var basket = BasketAt(centre, bank);
            var s = new CampScene(CampUse.WeirLift, t0, trap) { holdFocus = true, kind = fish, p0 = trap, p1 = basket, b = -1f, d = -1f };
            int ma = s.Add(a), mb = s.Add(b);
            var bankDir = Unit(bank - centre, right);
            var edge = centre + bankDir * 0.06f;
            // either side of the trap, a little down the canal (the bank side one is A)
            var spotA = trap + down * LiftDown + bankDir * LiftSide;
            var spotB = trap + down * LiftDown - bankDir * LiftSide;
            var edgeA = edge + down * 0.03f; var edgeB = edge - down * 0.03f;
            // the approach: to the water's edge, then wade in (B goes round the trap's far side)
            float tA = WalkTime(atA, edgeA, Walk), tB = WalkTime(atB, edgeB, Walk);
            s.Part(ma, 0f, tA, edgeA, trap, DollStyle.Stand, null, PropKind.None, Walk);
            s.Part(mb, 0f, tB, edgeB, trap, DollStyle.Stand, null, PropKind.None, Walk);
            float wA = WalkTime(edgeA, spotA, Wade), wB = WalkTime(edgeB, spotB, Wade);
            var pa = s.Part(ma, tA, tA + wA, spotA, trap, DollStyle.Stand, WadePose, PropKind.None, Wade); pa.poseWalking = true;
            var pb = s.Part(mb, tB, tB + wB, spotB, trap, DollStyle.Stand, WadePose, PropKind.None, Wade); pb.poseWalking = true;
            s.Fx(tA + wA * 0.5f, CampFxKind.WaterRing, G(Vector2.Lerp(edgeA, spotA, 0.5f), 0.005f), 0.5f);
            s.Fx(tB + wB * 0.5f, CampFxKind.WaterRing, G(Vector2.Lerp(edgeB, spotB, 0.5f), 0.005f), 0.5f);
            float ready = Mathf.Max(tA + wA, tB + wB);
            if (ready > tA + wA) s.Part(ma, tA + wA, ready, spotA, trap, DollStyle.Stand, WadePose);
            if (ready > tB + wB) s.Part(mb, tB + wB, ready, spotB, trap, DollStyle.Stand, WadePose);
            // the bend and the lift, together
            float lift = ready, top = lift + BendSeconds + LiftSeconds;
            s.a = lift;
            s.Part(ma, lift, top, spotA, trap, DollStyle.Stand, BendLiftPose);
            s.Part(mb, lift, top, spotB, trap, DollStyle.Stand, BendLiftPose);
            s.Fx(lift + BendSeconds + LiftSeconds * 0.4f, CampFxKind.Droplets, G(trap, HoldHeight * 0.8f), 0.9f, 10);
            s.Fx(lift + BendSeconds - 0.06f, CampFxKind.WaterRing, G(trap, 0.005f), 0.6f); // the grip
            s.Fx(lift + BendSeconds + LiftSeconds * 0.4f, CampFxKind.WaterRing, G(trap, 0.005f), 0.9f);
            float t = top;
            if (fish > 0)
            {
                // the answer: they look in while the fish flap (one flips out and back)
                s.Part(ma, t, t + LookSeconds, spotA, trap, DollStyle.Stand, HoldPose);
                s.Part(mb, t, t + LookSeconds, spotB, trap, DollStyle.Stand, HoldPose);
                s.Fx(t + FlipAt + FlipSeconds, CampFxKind.Droplets, G(trap, HoldHeight + 0.02f), 0.4f, 3);
                t += LookSeconds;
                // the carry: side by side, the trap between them, out of the water to the basket
                s.d = t;
                var standA = basket - bankDir * 0.045f + down * CarryApart;
                var standB = basket - bankDir * 0.045f - down * CarryApart;
                var outA = edge + down * CarryApart; var outB = edge - down * CarryApart;
                float wo = Mathf.Max(WalkTime(spotA, outA, Wade), WalkTime(spotB, outB, Wade));
                var ca = s.Part(ma, t, t + wo, outA, basket, DollStyle.Stand, CarryWadePose, PropKind.None, Wade); ca.poseWalking = true;
                var cb = s.Part(mb, t, t + wo, outB, basket, DollStyle.Stand, CarryWadePose, PropKind.None, Wade); cb.poseWalking = true;
                t += wo;
                float wl = Mathf.Max(WalkTime(outA, standA, Walk), WalkTime(outB, standB, Walk));
                ca = s.Part(ma, t, t + wl, standA, basket, DollStyle.Stand, CarryPose, PropKind.None, Walk); ca.poseWalking = true;
                cb = s.Part(mb, t, t + wl, standB, basket, DollStyle.Stand, CarryPose, PropKind.None, Walk); cb.poseWalking = true;
                t += wl;
                // the tip: into the basket (its Squash is WeirLife's, at b)
                s.Part(ma, t, t + TipSeconds, standA, basket, DollStyle.Stand, TipPose);
                s.Part(mb, t, t + TipSeconds, standB, basket, DollStyle.Stand, TipPose);
                s.b = t + TipSeconds * 0.5f;
                s.Fx(s.b, CampFxKind.Droplets, G(basket, 0.05f), 0.4f, 4);
                t += TipSeconds;
                // the trap back: both carry it back into the water, and set it in the gap
                wl = Mathf.Max(WalkTime(standA, outA, Walk), WalkTime(standB, outB, Walk));
                ca = s.Part(ma, t, t + wl, outA, trap, DollStyle.Stand, CarryPose, PropKind.None, Walk); ca.poseWalking = true;
                cb = s.Part(mb, t, t + wl, outB, trap, DollStyle.Stand, CarryPose, PropKind.None, Walk); cb.poseWalking = true;
                t += wl;
                wo = Mathf.Max(WalkTime(outA, spotA, Wade), WalkTime(outB, spotB, Wade));
                ca = s.Part(ma, t, t + wo, spotA, trap, DollStyle.Stand, CarryWadePose, PropKind.None, Wade); ca.poseWalking = true;
                cb = s.Part(mb, t, t + wo, spotB, trap, DollStyle.Stand, CarryWadePose, PropKind.None, Wade); cb.poseWalking = true;
                t += wo;
            }
            else
            {
                // empty: they look at each other (the trap still held), then shrug
                s.Part(ma, t, t + FaceSeconds, spotA, spotB, DollStyle.Stand, HoldPose);
                s.Part(mb, t, t + FaceSeconds, spotB, spotA, DollStyle.Stand, HoldPose);
                t += FaceSeconds;
                s.Part(ma, t, t + ShrugSeconds, spotA, spotB, DollStyle.Stand, ShrugPose);
                s.Part(mb, t + 0.15f, t + 0.15f + ShrugSeconds, spotB, spotA, DollStyle.Stand, ShrugPose);
                s.Part(mb, t, t + 0.15f, spotB, spotA, DollStyle.Stand, HoldPose);
                s.Part(ma, t + ShrugSeconds, t + ShrugSeconds + 0.15f, spotA, spotB, DollStyle.Stand, HoldPose);
                t += ShrugSeconds + 0.15f;
            }
            // the trap set back in the gap (the Ring), then out onto the bank and the end beat
            s.Part(ma, t, t + SetSeconds, spotA, trap, DollStyle.Stand, SetPose);
            s.Part(mb, t, t + SetSeconds, spotB, trap, DollStyle.Stand, SetPose);
            s.c = t + SetSeconds * 0.6f;
            s.Fx(s.c, CampFxKind.WaterRing, G(trap, 0.005f), 0.8f);
            t += SetSeconds;
            var endA = bank + down * 0.05f; var endB = bank - down * 0.05f;
            float oA = WalkTime(spotA, edgeA, Wade), oB = WalkTime(spotB, edgeB, Wade) + 0.3f;
            pa = s.Part(ma, t, t + oA, edgeA, bank, DollStyle.Stand, WadePose, PropKind.None, Wade); pa.poseWalking = true;
            pb = s.Part(mb, t, t + oB, edgeB, bank, DollStyle.Stand, WadePose, PropKind.None, Wade); pb.poseWalking = true;
            float eA = t + oA + WalkTime(edgeA, endA, Walk), eB = t + oB + WalkTime(edgeB, endB, Walk);
            s.Part(ma, t + oA, eA, endA, trap, DollStyle.Stand, null, PropKind.None, Walk);
            s.Part(mb, t + oB, eB, endB, trap, DollStyle.Stand, null, PropKind.None, Walk);
            float end = Mathf.Max(eA, eB);
            s.Part(ma, eA, end + EndSeconds, endA, trap, DollStyle.Stand, StandBackPose);
            s.Part(mb, eB, end + EndSeconds, endB, trap, DollStyle.Stand, StandBackPose);
            return s;
        }
    }
}
