// #431 (docs/design/animation-specs.md B18): the duck pen's and the fish pond's build scenes, as pure CampScene builders (the #692 kit).
// B18.a: 2-3 villagers drive the stakes in a ring 0.4 u across at the pond's edge (Hammer strikes, Chips) and weave branches between them
// (both arms x 60 <-> 80, 2 s per span), then the gate's two stakes. B18.b: a small pool dug with the stick (Dust), the short cut that joins
// it to the pond closed with stones (Jolt), and 3-4 fish moved in with a basket (wade, scoop, carry, tip in: Rings). The everyday life (the
// keeper's feed, the egg over the fence, the scoop, the kid's evening herding) is the planner's (Life/LifePlanner.Pens.cs) and the pen's
// ducks and the pond's fish are drawn by View/PenLife.cs. Every spot comes from the director (View/CampLife.Pens.cs): the pen's or pond's
// lot. The poses are named (PoseOf) so the AnimBench clips step them (Tools/AnimBench/clips/431-*). Every number [est].
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;

namespace AquariumCiv.View
{
    public static class PenScenes
    {
        /// <summary>A grown-up's walk (box units a second); a wade is half of it.</summary>
        public const float Walk = 0.22f, Wade = 0.11f;
        /// <summary>B18.a: strikes a stake takes, their beat (s), seconds per woven span, and how far out from the ring a builder stands.</summary>
        public const int StakeStrikes = 3;
        public const float StrikeEvery = 0.5f, WeaveSpan = 2f, StandOut = 0.035f;
        /// <summary>#917: the first contact of <see cref="StakeDrivePose"/> (s into it; its hit window opens at 0.82 of a beat).</summary>
        public const float FirstHit = 0.82f * StrikeEvery;
        /// <summary>B18.a: the pen's ring radius (Settlement.PenRingRadius; 0.4 u across) and its gate's half opening (deg, Pieces.PenGateHalf).</summary>
        public const float RingR = 0.2f, GateHalf = 16f;
        public const int Stakes = 16;
        /// <summary>B18.b: the dig's spots and seconds, the stones across the cut, the fish trips (2 a trip), the wade's sink.</summary>
        public const float DigSeconds = 2.4f, StoneSeconds = 1.1f, ScoopSeconds = 1.4f, TipSeconds = 0.8f, WadeSink = 0.04f;
        public const int DigSpots = 3, CutStones = 3, FishTrips = 2;
        public const float NodSeconds = 0.5f;

        // ================================================================== the geometry
        /// <summary>The way along the ring's right from <paramref name="front"/> (the lot's -z, the gate's side).</summary>
        static Vector2 Right(Vector2 front) => new Vector2(-front.y, front.x);
        /// <summary>A point on the ring at <paramref name="deg"/> (0 = the gate's middle), as Pieces.PenPoint in the lot's frame.</summary>
        public static Vector2 RingPoint(Vector2 centre, Vector2 front, float deg, float r = RingR)
        {
            float a = deg * Mathf.Deg2Rad;
            return centre + Right(front) * (Mathf.Sin(a) * r) + front * (Mathf.Cos(a) * r);
        }
        /// <summary>The stakes' angles round the ring (the gate's gap left out), as Pieces.PenSpans' ends.</summary>
        public static float StakeAngle(int i) => GateHalf + i * (360f - 2f * GateHalf) / Stakes;

        static Vector3 G(Vector2 p, float h = 0f) => new Vector3(p.x, h, p.y);
        static Vector2 Unit(Vector2 v, Vector2 fb) => v.sqrMagnitude > 1e-6f ? v.normalized : fb;
        static float WalkTime(Vector2 a, Vector2 b, float speed) => Mathf.Clamp((b - a).magnitude / speed + 0.2f, 0.3f, 9f);

        // ================================================================== the poses (named for AnimBench)
        public static CampPoseFn PoseOf(string name) => name switch
        {
            "StakeDrive" => StakeDrivePose, "Weave" => WeavePose, "Dig" => DigPose, "SetStone" => SetStonePose, "Scoop" => ScoopPose,
            "TipIn" => TipInPose, "ScoopRim" => ScoopRimPose, "Wade" => WadePose, "ReachOver" => ReachOverPose, "Throw" => ThrowPose, "StickOut" => StickOutPose,
            "StandBack" => StandBackPose, "Nod" => NodPose, "Watch" => WatchPose,
            _ => null,
        };

        /// <summary>B18.a: the stake driven in: the hammer up (arm x 150) and down (x 95) on <see cref="StrikeEvery"/>, the hit at the bottom,
        /// the body dipping into each strike.</summary>
        public static void StakeDrivePose(ref DollPose p, float t, float len)
        {
            float ph = Mathf.Repeat(t / StrikeEvery, 1f);
            float up = ph < 0.6f ? Smooth(ph / 0.6f) : 1f - Smooth((ph - 0.6f) / 0.25f);
            p.armR = new Vector3(Mathf.Lerp(95f, 150f, up), 0f, 8f);
            p.armL = Lerp(p.armL, new Vector3(70f, 0f, -12f), In(t, 0f, 0.2f)); // the other hand steadies the stake
            p.lean += 8f + 8f * (1f - up);
            if (ph > 0.82f && ph < 0.9f) p.hit = 1f;
        }
        /// <summary>B18.a: branches woven between two stakes: both arms x 60 <-> 80 in turn (one pushes the branch in, the other pulls it
        /// through), a small lean, the whole span in <see cref="WeaveSpan"/> s.</summary>
        public static void WeavePose(ref DollPose p, float t, float len)
        {
            float w = Mathf.Sin(t * Mathf.PI * 2f / 0.8f);
            p.armL = new Vector3(70f + 10f * w, 0f, -18f); p.armR = new Vector3(70f - 10f * w, 0f, 18f);
            p.lean += 14f; p.roll += 3f * w;
        }
        /// <summary>B18.b (spare: the build scene digs with the berry kit's DollStyle.DigRoot): digging with the stick: crouched, both hands on it, jabbing down (arm x 70 <-> 40) twice a second, a hit each jab.</summary>
        public static void DigPose(ref DollPose p, float t, float len)
        {
            float d = In(t, 0f, 0.25f);
            p.squash = Mathf.Lerp(1f, 0.8f, d); p.offset.y -= 0.012f * d; p.lean += 28f * d;
            float ph = Mathf.Repeat(t / 0.5f, 1f), jab = ph < 0.6f ? Smooth(ph / 0.6f) : 1f - Smooth((ph - 0.6f) / 0.4f);
            p.armR = new Vector3(Mathf.Lerp(70f, 40f, 1f - jab), 0f, 10f); p.armL = new Vector3(Mathf.Lerp(70f, 40f, 1f - jab), 0f, -10f);
            if (t > 0.25f && ph > 0.95f) p.hit = 1f;
        }
        /// <summary>B18.b: a stone set across the cut: a deep crouch, both arms down (x 50), the hit as it lands.</summary>
        public static void SetStonePose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.squash = 1f - 0.22f * b; p.offset.y -= 0.016f * b; p.lean += 32f * b;
            p.armL = new Vector3(Mathf.Lerp(40f, 50f, b), 0f, -10f); p.armR = new Vector3(Mathf.Lerp(40f, 50f, b), 0f, 10f);
            if (t > len * 0.5f && t < len * 0.62f) p.hit = 1f;
        }
        /// <summary>Knee-deep in the water (the doll sinks <see cref="WadeSink"/>).</summary>
        public static void WadePose(ref DollPose p, float t, float len) { p.offset.y -= WadeSink; }
        /// <summary>B18.b: the basket dipped and scooped up (lean 35 down, both arms x 50 -> 90), the hit at the bottom of the dip.</summary>
        public static void ScoopPose(ref DollPose p, float t, float len)
        {
            p.offset.y -= WadeSink;
            float dn = In(t, 0f, len * 0.4f), upk = In(t, len * 0.55f, len * 0.4f);
            p.lean += 35f * dn * (1f - upk);
            p.armL = Lerp(new Vector3(50f, 0f, -14f), new Vector3(90f, 0f, -14f), upk); p.armR = Lerp(new Vector3(50f, 0f, 14f), new Vector3(90f, 0f, 14f), upk);
            if (t > len * 0.4f && t < len * 0.5f) p.hit = 1f;
        }
        /// <summary>B18.b's everyday scoop from the fish pond's rim (no wading): the scoop's dip and lift, standing on the bank.</summary>
        public static void ScoopRimPose(ref DollPose p, float t, float len) { ScoopPose(ref p, t, len); p.offset.y += WadeSink; }
        /// <summary>B18.b: the basket tipped into the pool (arms x 90 -> 120, lean 20), the hit as the fish slide out.</summary>
        public static void TipInPose(ref DollPose p, float t, float len)
        {
            float k = Bump(t, 0f, len);
            p.armL = new Vector3(90f + 30f * k, 0f, -14f); p.armR = new Vector3(90f + 30f * k, 0f, 14f); p.lean += 20f * k;
            if (t > len * 0.45f && t < len * 0.58f) p.hit = 1f;
        }
        /// <summary>B18.a eggs from the pen: a villager reaches over the fence (arm x 120 out and down, lean 25) and back with the egg.</summary>
        public static void ReachOverPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.armR = Lerp(p.armR, new Vector3(125f, 0f, 6f), b); p.lean += 25f * b;
            if (t > len * 0.45f && t < len * 0.55f) p.hit = 1f;
        }
        /// <summary>B15.d's throw (the feed, B18.b's feeding): the arm back (x 40) and out (x 110) once a second (a scatter, no contact: no hit).</summary>
        public static void ThrowPose(ref DollPose p, float t, float len)
        {
            float ph = Mathf.Repeat(t, 1f);
            float k = ph < 0.6f ? -Smooth(ph / 0.6f) : Smooth((ph - 0.6f) / 0.2f) * 2f - 1f;
            p.armR = new Vector3(75f + 35f * k, 0f, 10f); p.armL = Lerp(p.armL, new Vector3(45f, 0f, -20f), 0.8f); // the basket on the other arm

        }
        /// <summary>B18.a herding: the kid's stick held out low to the side (arm x 60, z 40).</summary>
        public static void StickOutPose(ref DollPose p, float t, float len) { p.armR = Lerp(p.armR, new Vector3(60f, 0f, 40f), In(t, 0f, 0.3f)); }
        /// <summary>A look into the hole and a nod (each dig's end beat).</summary>
        public static void NodPose(ref DollPose p, float t, float len) { p.lean += 12f * Bump(t, 0f, Mathf.Min(0.4f, len)); }
        /// <summary>The end beat: stand back, hands at the hips (arms a little back and out, z ±<see cref="HipsOut"/>), a nod.
        /// Sign-off 2026-12-03 (owner: "one of the people is tposing"): it was z ±70, arms nearly level, and the digger held it ~13 s while
        /// the carrier worked; now the arms stay low and the long wait is <see cref="WatchPose"/>.</summary>
        public static void StandBackPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.3f);
            p.armL = Lerp(p.armL, new Vector3(-18f, 0f, -HipsOut), u); p.armR = Lerp(p.armR, new Vector3(-18f, 0f, HipsOut), u);
            p.lean += 8f * Bump(t, 0.5f, 0.35f);
        }
        /// <summary>How far out the arms go for hands at the hips (deg; rest is 14). No pen or pond pose goes past <see cref="MaxArmOut"/>.</summary>
        public const float HipsOut = 34f, MaxArmOut = 45f;
        /// <summary>Waiting while the others work (the digger while the carrier closes the cut and brings the fish; a builder while the gate
        /// goes in): arms at rest, a slow look-and-nod every <see cref="WatchNodEvery"/> s.</summary>
        public static void WatchPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.3f);
            p.armL = Lerp(p.armL, new Vector3(4f, 0f, -14f), u); p.armR = Lerp(p.armR, new Vector3(4f, 0f, 14f), u);
            float c = Mathf.Repeat(t, WatchNodEvery);
            p.lean += 3f * u + 7f * Bump(c, WatchNodEvery - 1f, 0.6f);
            p.yaw += 10f * Mathf.Sin(t * 0.7f) * u;
        }
        public const float WatchNodEvery = 3.2f;

        // ================================================================== B18.a the pen's build
        /// <summary>B18.a: <paramref name="builders"/> (2-3; from <paramref name="at"/>) drive the ring's stakes round the pen at
        /// <paramref name="centre"/> (its gate toward <paramref name="front"/>), each on its own stretch of the ring, then weave the spans the same way
        /// (<see cref="WeaveSpan"/> s each), and the first builder sets the gate's two stakes and stands back. <see cref="CampScene.a"/>: the
        /// last stake driven; <see cref="CampScene.b"/>: the weave done; <see cref="CampScene.c"/>: the gate set.</summary>
        public static CampScene PenBuild(IList<int> builders, IList<Vector2> at, Vector2 centre, Vector2 front, float t0)
        {
            front = Unit(front, Vector2.down);
            var s = new CampScene(CampUse.PenBuild, t0, centre) { holdFocus = true, p0 = centre, p1 = front };
            int n = Mathf.Clamp(builders.Count, 1, 3);
            var ms = new int[n]; var cur = new Vector2[n]; var t = new float[n];
            for (int b = 0; b < n; b++) { ms[b] = s.Add(builders[b]); cur[b] = at[b]; }
            // the stakes: each builder takes its own stretch of the ring (contiguous, so they never crowd each other)
            for (int i = 0; i <= Stakes; i++)
            {
                int b = Mathf.Min(n - 1, i * n / (Stakes + 1)), m = ms[b];
                var stake = RingPoint(centre, front, StakeAngle(i));
                var stand = StrikeStand(stake, stake - centre, StakeReach, StakeSide, out var aim); // owner 2026-12-04: a hammer's length out, so the head lands on the stake
                float w = WalkTime(cur[b], stand, Walk);
                s.Part(m, t[b], t[b] + w, stand, aim, DollStyle.Stand, null, PropKind.Hammer, Walk); t[b] += w;
                float turn = TurnBeat(cur[b], stand, w, aim, FirstHit); // #917: turn to the stake first, then strike
                if (turn > 0f) { s.Part(m, t[b], t[b] + turn, stand, aim, DollStyle.Stand, null, PropKind.Hammer); t[b] += turn; }
                float strike = StakeStrikes * StrikeEvery;
                s.Part(m, t[b], t[b] + strike, stand, aim, DollStyle.Stand, StakeDrivePose, PropKind.Hammer);
                for (int k = 0; k < StakeStrikes; k++) s.Fx(t[b] + (k + 0.86f) * StrikeEvery, CampFxKind.Chips, G(stake, 0.1f), 0.4f, 3);
                t[b] += strike; cur[b] = stand;
            }
            float staked = 0f; foreach (var x in t) staked = Mathf.Max(staked, x);
            s.a = staked;
            for (int b = 0; b < n; b++)
            {
                // a builder done with their stretch first watches the others finish (no gap: a gap hands the doll back to the plan)
                if (t[b] < staked - 1e-4f) s.Part(ms[b], t[b], staked, cur[b], centre, DollStyle.Stand, WatchPose);
                t[b] = staked;
            }
            var spanDone = new float[Stakes];
            // the weave, span by span: from outside the ring at the span's middle
            for (int i = 0; i < Stakes; i++)
            {
                int b = Mathf.Min(n - 1, i * n / Stakes), m = ms[b];
                float mid = (StakeAngle(i) + StakeAngle(i + 1)) * 0.5f;
                var span = RingPoint(centre, front, mid);
                var stand = RingPoint(centre, front, mid, RingR + StandOut);
                float w = WalkTime(cur[b], stand, Walk);
                s.Part(m, t[b], t[b] + w, stand, span, DollStyle.Stand, null, PropKind.Stick, Walk); t[b] += w;
                s.Part(m, t[b], t[b] + WeaveSpan, stand, span, DollStyle.Stand, WeavePose, PropKind.Stick); t[b] += WeaveSpan;
                spanDone[i] = t[b];
                cur[b] = stand;
            }
            float woven = 0f; foreach (var x in t) woven = Mathf.Max(woven, x);
            s.b = woven;
            spanTimes.Add(s, spanDone);
            // the gate: two taller stakes either side of the opening (the first builder), then everyone stands back
            int g = ms[0]; float tg = woven;
            foreach (float deg in new[] { -GateHalf, GateHalf })
            {
                var stake = RingPoint(centre, front, deg);
                var stand = StrikeStand(stake, stake - centre, StakeReach, StakeSide, out var aim); // owner 2026-12-04: the head lands on the stake
                float w = WalkTime(cur[0], stand, Walk);
                s.Part(g, tg, tg + w, stand, aim, DollStyle.Stand, null, PropKind.Hammer, Walk); tg += w;
                float turn = TurnBeat(cur[0], stand, w, aim, FirstHit); // #917: turn to the stake first, then strike
                if (turn > 0f) { s.Part(g, tg, tg + turn, stand, aim, DollStyle.Stand, null, PropKind.Hammer); tg += turn; }
                s.Part(g, tg, tg + StakeStrikes * StrikeEvery, stand, aim, DollStyle.Stand, StakeDrivePose, PropKind.Hammer);
                for (int k = 0; k < StakeStrikes; k++) s.Fx(tg + (k + 0.86f) * StrikeEvery, CampFxKind.Chips, G(stake, 0.12f), 0.4f, 3);
                tg += StakeStrikes * StrikeEvery; cur[0] = stand;
            }
            s.c = tg;
            for (int b = 0; b < n; b++)
            {
                float from = b == 0 ? tg : t[b];
                var back = cur[b] + Unit(cur[b] - centre, front) * 0.08f;
                float w = WalkTime(cur[b], back, Walk);
                s.Part(ms[b], from, from + w, back, centre, DollStyle.Stand, null, PropKind.None, Walk);
                float end = Mathf.Max(from + w, tg);
                if (end > from + w) s.Part(ms[b], from + w, end, back, centre, DollStyle.Stand, WatchPose); // watching the gate go in
                s.Part(ms[b], end, end + 1.6f, back, centre, DollStyle.Stand, StandBackPose);
            }
            return s;
        }

        /// <summary>Each pen build's span weave end times (scene seconds, by span index round the ring, as Pieces.PenSpans).</summary>
        static readonly System.Runtime.CompilerServices.ConditionalWeakTable<CampScene, float[]> spanTimes = new();

        /// <summary>Sign-off 2026-12-03 (owner: "I did not see the weaved rail, just the sticks"): the spans woven by scene second
        /// <paramref name="u"/> of a <see cref="PenBuild"/> scene, as a bit mask (bit i = span i, Pieces.PenSpans' order). The box draws
        /// them as they are done (CampLife.Pens), not all at once at the scene's end. 0 for any other scene.</summary>
        public static int WovenSpans(CampScene s, float u)
        {
            if (s == null || !spanTimes.TryGetValue(s, out var done)) return 0;
            int m = 0;
            for (int i = 0; i < done.Length && i < 30; i++) if (u >= done[i]) m |= 1 << i;
            return m;
        }

        // ================================================================== B18.b the fish pond's dig
        /// <summary>B18.b: the digger (from <paramref name="at0"/>) digs the pool at <paramref name="pool"/> with the stick (<see cref="DigSpots"/>
        /// spots, Dust), then the cut toward the pond at <paramref name="cut"/>; the carrier (from <paramref name="at1"/>; the digger with
        /// <see cref="VillageScenes.Nobody"/>) closes the cut with <see cref="CutStones"/> stones (Jolt), and moves the fish in: wades out at
        /// <paramref name="shore"/> (knee-deep toward <paramref name="water"/>), scoops (Ring), carries the basket to the pool and tips it in
        /// (Rings), <see cref="FishTrips"/> times. <see cref="CampScene.a"/>: the hole dug; <see cref="CampScene.b"/>: the cut closed;
        /// <see cref="CampScene.c"/>: the last fish in.</summary>
        public static CampScene PondDig(int digger, Vector2 at0, int carrier, Vector2 at1, Vector2 pool, Vector2 cut, Vector2 shore, Vector2 water, float t0)
        {
            var toCut = Unit(cut - pool, Vector2.down);
            var s = new CampScene(CampUse.PondDig, t0, pool) { holdFocus = true, p0 = pool, p1 = cut };
            int d = s.Add(digger);
            int c = carrier != VillageScenes.Nobody ? s.Add(carrier) : d;
            var right = Right(toCut);
            float t = 0f; var cur = at0;
            for (int i = 0; i < DigSpots; i++)
            {
                var spot = pool + right * ((i - 1) * 0.07f) - toCut * 0.02f;
                var stand = spot - toCut * 0.035f + right * 0.01f;
                float w = WalkTime(cur, stand, Walk);
                s.Part(d, t, t + w, stand, spot, DollStyle.Stand, null, PropKind.Stick, Walk); t += w;
                s.Part(d, t, t + DigSeconds, stand, spot, DollStyle.DigRoot, null, PropKind.Stick);
                for (int k = 0; k < 4; k++) s.Fx(t + 0.5f + k * 0.5f, CampFxKind.Dust, G(spot, 0.01f), 0.5f, 2);
                t += DigSeconds;
                s.Part(d, t, t + NodSeconds, stand, spot, DollStyle.Stand, NodPose, PropKind.Stick); t += NodSeconds; cur = stand;
            }
            s.a = t;
            // the cut, dug toward the pond
            {
                var stand = cut + right * 0.04f;
                float w = WalkTime(cur, stand, Walk);
                s.Part(d, t, t + w, stand, cut, DollStyle.Stand, null, PropKind.Stick, Walk); t += w;
                s.Part(d, t, t + DigSeconds, stand, cut, DollStyle.DigRoot, null, PropKind.Stick);
                for (int k = 0; k < 4; k++) s.Fx(t + 0.5f + k * 0.5f, CampFxKind.Dust, G(cut, 0.01f), 0.5f, 2);
                t += DigSeconds; cur = stand;
            }
            // the stones across the cut (the carrier, or the digger again)
            float tc = c == d ? t : Mathf.Max(0f, t - DigSeconds);
            var ccur = c == d ? cur : at1;
            for (int i = 0; i < CutStones; i++)
            {
                var stone = cut + right * ((i - 1) * 0.018f);
                var stand = stone + right * (0.07f + i * 0.012f) - toCut * 0.02f; // beside the cut
                float w = WalkTime(ccur, stand, Walk);
                s.Part(c, tc, tc + w, stand, stone, DollStyle.Stand, null, PropKind.Block, Walk).slot = PropSlot.Arms; tc += w;
                s.Part(c, tc, tc + StoneSeconds, stand, stone, DollStyle.Stand, SetStonePose, PropKind.Block).slot = PropSlot.Arms;
                s.Fx(tc + StoneSeconds * 0.55f, CampFxKind.Jolt, G(stone, 0.01f), 0.6f);
                s.Fx(tc + StoneSeconds * 0.55f, CampFxKind.Dust, G(stone, 0.01f), 0.4f, 2);
                tc += StoneSeconds; ccur = stand;
            }
            s.b = tc;
            // the fish carried over: wade, scoop, carry, tip in
            var wade = shore + Unit(water - shore, toCut) * 0.08f;
            for (int i = 0; i < FishTrips; i++)
            {
                float w = WalkTime(ccur, shore, Walk);
                s.Part(c, tc, tc + w, shore, water, DollStyle.Stand, null, PropKind.Basket, Walk).slot = PropSlot.Arms; tc += w;
                float ww = WalkTime(shore, wade, Wade);
                var wp = s.Part(c, tc, tc + ww, wade, water, DollStyle.Stand, WadePose, PropKind.Basket, Wade); wp.slot = PropSlot.Arms; wp.poseWalking = true;
                s.Fx(tc + ww * 0.5f, CampFxKind.WaterRing, G(Vector2.Lerp(shore, wade, 0.5f), 0.005f), 0.5f); tc += ww;
                s.Part(c, tc, tc + ScoopSeconds, wade, water, DollStyle.Stand, ScoopPose, PropKind.Basket).slot = PropSlot.Arms;
                s.Fx(tc + ScoopSeconds * 0.45f, CampFxKind.WaterRing, G(wade + Unit(water - shore, toCut) * 0.05f, 0.005f), 0.8f);
                s.Fx(tc + ScoopSeconds * 0.8f, CampFxKind.WaterDrops, G(wade, 0.1f), 0.6f, 6);
                tc += ScoopSeconds;
                var rim = pool + right * 0.18f + toCut * 0.03f; // beside the pool, off the cut
                float wb = WalkTime(wade, rim, Walk);
                s.Part(c, tc, tc + wb, rim, pool, DollStyle.Stand, null, PropKind.Basket, Walk).slot = PropSlot.Arms; tc += wb;
                s.Part(c, tc, tc + TipSeconds, rim, pool, DollStyle.Stand, TipInPose, PropKind.Basket).slot = PropSlot.Arms;
                s.Fx(tc + TipSeconds * 0.5f, CampFxKind.WaterRing, G(pool, 0.005f), 0.7f);
                s.Fx(tc + TipSeconds * 0.6f, CampFxKind.WaterRing, G(pool + right * 0.04f, 0.005f), 0.5f);
                tc += TipSeconds; ccur = rim;
            }
            s.c = tc;
            s.Part(c, tc, tc + 1.6f, ccur, pool, DollStyle.Stand, StandBackPose);
            if (c != d)
            {
                // the digger watches the carrier at work (was the hands-on-hips beat held all that while: the owner's T-pose), then the end beat together
                var watch = cur + right * 0.05f;
                if (tc > t) s.Part(d, t, tc, watch, pool, DollStyle.Stand, WatchPose);
                s.Part(d, Mathf.Max(t, tc), Mathf.Max(t, tc) + 1.6f, watch, pool, DollStyle.Stand, StandBackPose);
            }
            return s;
        }
    }
}
