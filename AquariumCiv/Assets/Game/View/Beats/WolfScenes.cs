// #443 (docs/design/animation-specs.md B23): the people's parts with the wolves at the ravens' kill, and the thorn ring #446 lays round the
// duck pen, as pure builders on #694's kit (CampScene parts, the visiting wolf's track: CampScene.quads actor 1). #442's meat thief, its
// thorn ring at the rack, the bone pile and the grey wolf at the scraps (B22) were cut 2026-12-03 (owner). View/CampLife.Wolves.cs casts and
// draws them; the wolves' points come from Sim/Eco/WolfScraps.cs (the hard rules: a wolf never touches a person, keeps 0.3 u, is never
// killed, never comes in among the tents). The poses are named for AnimBench (PoseOf). Every number is [est] until AnimBench and AnimLab.
using System.Collections.Generic;
using AquariumCiv.Sim.Eco;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;

namespace AquariumCiv.View
{
    public static class WolfScenes
    {
        const int Wolf = 1;
        /// <summary>No one in an optional part (a crowd member's key is negative, so −1 is a person).</summary>
        public const int Nobody = VillageScenes.Nobody;
        static Vector2 V(float x, float z) => new Vector2(x, z);

        // ================================================================== the people's poses (AnimBench: PoseOf)
        /// <summary>A shout: two head jabs every 0.9 s.</summary>
        public static void Jab(ref DollPose p, float t, float len) { float c = Mathf.Repeat(t, 0.9f); p.lean += 10f * (Bump(c, 0f, 0.22f) + Bump(c, 0.35f, 0.22f)); }

        /// <summary>B23.b (was B22.a's): both arms waved over the head (z ∓150 ↔ ∓100 at 3 Hz), shouting.</summary>
        public static void WaveArms(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.2f) * (1f - In(t, len - 0.25f, 0.25f)), w = Mathf.Sin(t * 3f * Mathf.PI * 2f);
            p.armL = Lerp(p.armL, new Vector3(15f, 0f, -125f - 25f * w), u);
            p.armR = Lerp(p.armR, new Vector3(15f, 0f, 125f - 25f * w), u);
            Jab(ref p, t, len);
        }

        /// <summary>B26's thorn fence (was B22.b's): kneeling, both hands weaving the thorny branches (arms x 60 ↔ 80, side to side, B18.a).</summary>
        public static void Weave(ref DollPose p, float t, float len)
        {
            KneelPose(ref p, t, len);
            float w = Mathf.Sin(t * 1.6f * Mathf.PI * 2f), u = In(t, 0f, 0.3f);
            p.armL = Lerp(p.armL, new Vector3(70f + 10f * w, 0f, -12f + 8f * w), u);
            p.armR = Lerp(p.armR, new Vector3(70f - 10f * w, 0f, 12f + 8f * w), u);
            p.yaw += 10f * w * u;
        }

        /// <summary>B26: a bundle of thorns set down (a crouch, both arms down and forward).</summary>
        public static void SetDown(ref DollPose p, float t, float len)
        {
            CrouchPose(ref p, t, len);
            float u = Bump(t, 0f, len);
            p.armL = Lerp(p.armL, new Vector3(50f, 0f, -10f), u); p.armR = Lerp(p.armR, new Vector3(50f, 0f, 10f), u);
        }

        /// <summary>B26: the torch stake driven in: both hands on it, two pushes down.</summary>
        public static void DriveStake(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.2f), push = Mathf.Max(Bump(t, 0.2f, 0.45f), Bump(t, 0.8f, 0.45f));
            p.armL = Lerp(p.armL, new Vector3(95f - 30f * push, 0f, -8f), u); p.armR = Lerp(p.armR, new Vector3(95f - 30f * push, 0f, 8f), u);
            p.lean += 12f * push; p.offset.y -= 0.008f * push;
        }

        /// <summary>B23.b: a bow held up high (arm x 165) while shouting.</summary>
        public static void BowUp(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.2f) * (1f - In(t, len - 0.25f, 0.25f)), w = Mathf.Sin(t * 3f * Mathf.PI * 2f);
            p.armR = Lerp(p.armR, new Vector3(165f, 0f, 10f + 6f * w), u);
            p.armL = Lerp(p.armL, new Vector3(15f, 0f, -125f - 25f * w), u);
            Jab(ref p, t, len);
        }

        /// <summary>B23.b: the kill tied to the pole (a crouch, both hands working).</summary>
        public static void Tie(ref DollPose p, float t, float len) { CrouchPose(ref p, t, len); FiddleHandsPose(ref p, t, len); }

        /// <summary>B23.b, leave it: standing at the wood's edge looking at the kill a moment; the lead lowers the hand from the brow.</summary>
        public static void LookOver(ref DollPose p, float t, float len)
        {
            float u = Bump(t, 0.2f, Mathf.Max(0.4f, len - 0.4f));
            p.armR = Lerp(p.armR, new Vector3(120f, 0f, -30f), u * 0.8f); p.lean -= 3f * u;
        }

        /// <summary>AnimBench and AnimLab name the poses.</summary>
        public static CampPoseFn PoseOf(string name) => name switch
        {
            "WolfWaveArms" => WaveArms,
            "ThornWeave" => Weave,
            "ThornSetDown" => SetDown,
            "DriveStake" => DriveStake,
            "BowUp" => BowUp,
            "KillTie" => Tie,
            "LookOver" => LookOver,
            _ => null,
        };

        // ================================================================== the thorn ring (B26's thorn fence; was B22.b's at the rack)
        /// <summary>#446's thorn fence (PenWolfScenes.Thorns; first built for #442's rack, cut 2026-12-03): the villagers carry armfuls of
        /// thorny branches to <paramref name="rack"/> (the middle) and lay them in a ring round it (one bundle each turn: <see cref="CampScene.a"/>
        /// the first laid, <see cref="CampScene.b"/> the step), kneel and weave them (6 s), then one drives the torch stake in by it
        /// (<see cref="CampScene.c"/>). They step back and look at it.</summary>
        public static CampScene ThornRing(IList<int> who, IList<Vector2> at, Vector2 rack, IList<Vector2> ring, Vector2 stake, Vector2 fire, float t0)
        {
            var s = new CampScene(CampUse.PenThorns, t0, rack) { holdFocus = true, p0 = rack, p1 = stake };
            var ms = new List<int>(); foreach (int k in who) ms.Add(s.Add(k));
            int n = ms.Count;
            float walkIn = 0f;
            var first = new Vector2[n];
            for (int i = 0; i < n; i++) { first[i] = ring[i % ring.Count]; walkIn = Mathf.Max(walkIn, WalkTime(at[i], first[i] + (first[i] - rack).normalized * 0.06f, Walk)); }
            for (int i = 0; i < n; i++)
            {
                var p = s.Part(ms[i], 0f, walkIn, first[i] + (first[i] - rack).normalized * 0.06f, rack, DollStyle.Stand, null, PropKind.StickBundle, Walk);
                p.slot = PropSlot.Arms;
            }
            // laying the ring: the bundles in turn, one each, round the rack
            const float step = 0.9f;
            s.a = walkIn + 0.5f; s.b = step;
            float t = walkIn;
            for (int b = 0; b < ring.Count; b++)
            {
                int i = b % n;
                var spot = ring[b] + (ring[b] - rack).normalized * 0.06f;
                float tb = walkIn + b * step;
                var go = s.Part(ms[i], Mathf.Max(t, tb - 0.6f), tb, spot, rack, DollStyle.Stand, null, PropKind.StickBundle, Walk * 1.3f); go.slot = PropSlot.Arms;
                s.Part(ms[i], tb, tb + step * 0.9f, spot, rack, DollStyle.Stand, SetDown);
            }
            float laid = walkIn + ring.Count * step + 0.2f;
            // the weave: kneeling at the ring, both hands (6 s)
            for (int i = 0; i < n; i++)
            {
                var spot = ring[(i * ring.Count / Mathf.Max(1, n) + 1) % ring.Count];
                var kneel = spot + (spot - rack).normalized * 0.07f;
                float w = WalkTime(s.parts[i][^1].pos, kneel, Walk);
                s.Part(ms[i], laid, laid + w, kneel, rack, DollStyle.Stand, null, PropKind.None, Walk);
                s.Part(ms[i], laid + w, laid + w + WolfScraps.WeaveSeconds, kneel, rack, DollStyle.Stand, Weave);
                t = Mathf.Max(t, laid + w + WolfScraps.WeaveSeconds);
            }
            // the torch stake by it
            var by = stake + (stake - rack).normalized * 0.07f;
            float sw = WalkTime(s.parts[0][^1].pos, by, Walk);
            s.Part(ms[0], t, t + sw, by, stake, DollStyle.Stand, null, PropKind.Stick, Walk);
            s.Part(ms[0], t + sw, t + sw + 1.4f, by, stake, DollStyle.Stand, DriveStake);
            s.c = t + sw + 0.6f;
            for (int i = 1; i < n; i++) s.Part(ms[i], t, t + sw + 1.4f, s.parts[i][^1].pos, rack, DollStyle.Stand);
            float end = t + sw + 1.4f;
            for (int i = 0; i < n; i++)
            {
                var back = s.parts[i][^1].pos + (s.parts[i][^1].pos - rack).normalized * 0.12f;
                Go(s, ms[i], end, 0.8f, back, rack, Walk);
                s.Part(ms[i], end + 0.8f, end + 2.6f, back, rack, DollStyle.Stand, i == 0 ? (CampPoseFn)NodPose : null);
            }
            return s;
        }

        // ================================================================== B23.b the ravens' kill
        /// <summary>
        /// B23.b, take it: the hunters walk over from <paramref name="at"/> in a line to <paramref name="plan"/>'s stops (0.6 u from the wolf),
        /// shout and wave, the lead with the bow held up high (<see cref="CampScene.a"/>); the wolf at the kill looks up, backs off 0.5 u, stands,
        /// then trots away; the hunters go to the kill, tie it to the pole (<see cref="CampScene.b"/>) and carry it home between two of them
        /// (<see cref="CampScene.c"/>: the carry starts; the third walks ahead with the bows).
        /// </summary>
        public static CampScene KillTake(IList<int> who, IList<Vector2> at, in WolfScraps.KillPlan plan, Vector2 kill, Vector2 home, float t0)
        {
            var W = V(plan.wx, plan.wz); var Bk = V(plan.bx, plan.bz); var Aw = V(plan.ax, plan.az);
            var s = new CampScene(CampUse.KillTake, t0, Vector2.Lerp(home, kill, 0.6f)) { p0 = kill, followReach = 1.2f };
            var ms = new List<int>(); foreach (int k in who) ms.Add(s.Add(k));
            int n = ms.Count;
            float walk = 0f;
            for (int i = 0; i < n; i++) walk = Mathf.Max(walk, WalkTime(at[i], V(plan.stopX[i], plan.stopZ[i]), Walk));
            for (int i = 0; i < n; i++)
            {
                var stop = V(plan.stopX[i], plan.stopZ[i]);
                s.Part(ms[i], 0f, walk, stop, W, DollStyle.Stand, null, i == 1 ? PropKind.Pole : PropKind.Bow, Walk);
            }
            s.Quad(Wolf, 0f, walk, W, kill, QuadAct.HeadDown);
            float shout = walk; s.a = shout;
            for (int i = 0; i < n; i++)
                s.Part(ms[i], shout, shout + WolfScraps.ShoutSeconds, V(plan.stopX[i], plan.stopZ[i]), W, DollStyle.Stand, i == 0 ? (CampPoseFn)BowUp : WaveArms, i == 0 ? PropKind.Bow : i == 1 ? PropKind.Pole : PropKind.None);
            s.Quad(Wolf, shout, shout + 0.5f, W, V(plan.stopX[0], plan.stopZ[0]), QuadAct.Alert);
            float back = (Bk - W).magnitude / 0.14f + 0.1f;
            s.Quad(Wolf, shout + 0.5f, shout + 0.5f + back, Bk, V(plan.stopX[0], plan.stopZ[0]), QuadAct.Alert, 0.14f);
            float stand = shout + 0.5f + back;
            s.Quad(Wolf, stand, stand + WolfScraps.StandSeconds, Bk, V(plan.stopX[0], plan.stopZ[0]), QuadAct.Stand);
            float away = (Aw - Bk).magnitude / 0.3f + 0.1f;
            s.Quad(Wolf, stand + WolfScraps.StandSeconds, stand + WolfScraps.StandSeconds + away, Aw, Aw + (Aw - Bk), QuadAct.Stand, 0.3f);
            float go = Mathf.Max(shout + WolfScraps.ShoutSeconds, stand + WolfScraps.StandSeconds + away * 0.5f);
            // to the kill and tie it
            var across = Rot(Unit(kill - home, Vector2.up), 90f);
            float tie = go;
            for (int i = 0; i < n; i++)
            {
                var spot = kill + across * ((i - (n - 1) * 0.5f) * 0.12f) - Unit(kill - home, Vector2.up) * 0.08f;
                float w = WalkTime(s.parts[i][^1].pos, spot, Walk);
                s.Part(ms[i], go, go + w, spot, kill, DollStyle.Stand, null, i == 1 ? PropKind.Pole : PropKind.Bow, Walk);
                tie = Mathf.Max(tie, go + w);
            }
            s.b = tie;
            for (int i = 0; i < n; i++) s.Part(ms[i], tie, tie + 2f, s.parts[i][^1].pos, kill, DollStyle.Stand, Tie);
            // the carry home: two carriers one behind the other, the pole on the shoulders; the third ahead with the bows
            float carry = tie + 2f; s.c = carry;
            var dirHome = Unit(home - kill, Vector2.down);
            var dest = home + Rot(dirHome, 90f) * 0.0f - dirHome * 0.35f;
            float cw = WalkTime(kill, dest, Walk * 0.75f);
            for (int i = 0; i < n; i++)
            {
                float off = i == 0 ? 0.11f : i == 1 ? -0.11f : 0.4f;
                var a0 = kill + dirHome * off; var a1 = dest + dirHome * off;
                var pk = i < 2 ? PropKind.Pole : PropKind.Bow;
                var st = s.Part(ms[i], carry, carry + 0.6f, a0, a1, DollStyle.Stand, null, pk, Walk);
                if (i < 2) st.slot = PropSlot.Shoulder;
                var mv = s.Part(ms[i], carry + 0.6f, carry + 0.6f + cw, a1, a1 + dirHome, DollStyle.Stand, null, pk, Walk * 0.75f);
                if (i < 2) mv.slot = PropSlot.Shoulder;
                s.Part(ms[i], carry + 0.6f + cw, carry + 1.6f + cw, a1, home, DollStyle.Stand, i == 2 ? (CampPoseFn)NodPose : null);
            }
            s.d = carry + 0.6f + cw; // set down at home
            return s;
        }

        /// <summary>B23.b, leave it: the hunters walk to the wood's edge (<paramref name="edge"/>), stand a moment looking at the kill (the
        /// wolf there eats on, head down), then turn and walk home.</summary>
        public static CampScene KillLeave(IList<int> who, IList<Vector2> at, Vector2 edge, Vector2 kill, Vector2 wolf, Vector2 home, float t0)
        {
            var s = new CampScene(CampUse.KillLeave, t0, Vector2.Lerp(edge, kill, 0.4f)) { p0 = kill, followReach = 1.0f };
            var ms = new List<int>(); foreach (int k in who) ms.Add(s.Add(k));
            int n = ms.Count;
            var across = Rot(Unit(kill - edge, Vector2.up), 90f);
            float walk = 0f;
            var spots = new Vector2[n];
            for (int i = 0; i < n; i++) { spots[i] = edge + across * ((i - (n - 1) * 0.5f) * WolfScraps.LineGap); walk = Mathf.Max(walk, WalkTime(at[i], spots[i], Walk)); }
            for (int i = 0; i < n; i++) s.Part(ms[i], 0f, walk, spots[i], kill, DollStyle.Stand, null, i == 1 ? PropKind.Pole : PropKind.Bow, Walk);
            s.a = walk;
            for (int i = 0; i < n; i++) s.Part(ms[i], walk, walk + 2.6f, spots[i], kill, DollStyle.Stand, i == 0 ? (CampPoseFn)LookOver : null, i == 1 ? PropKind.Pole : PropKind.Bow);
            float back = walk + 2.6f;
            for (int i = 0; i < n; i++)
            {
                var h = home + across * ((i - (n - 1) * 0.5f) * 0.14f) + Unit(edge - home, Vector2.down) * 0.35f;
                float w = WalkTime(spots[i], h, Walk);
                s.Part(ms[i], back, back + w, h, home, DollStyle.Stand, null, i == 1 ? PropKind.Pole : PropKind.Bow, Walk);
                s.Part(ms[i], back + w, back + w + 0.8f, h, home, DollStyle.Stand);
            }
            s.Quad(Wolf, 0f, s.Length, wolf, kill, QuadAct.HeadDown);
            return s;
        }
    }
}
