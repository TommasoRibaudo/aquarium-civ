// #442 / #443 (docs/design/animation-specs.md B22, B23): the people's parts with the wolves at the rack, the bone spot and the ravens' kill,
// as pure builders on #694's kit (CampScene parts, the visiting wolf's track: CampScene.quads actor 1). View/CampLife.Wolves.cs casts and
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
        /// <summary><see cref="CampScene.kind"/> of a scene whose visiting wolf is the grey wolf (B22.c: the pale silver face, wolf id 0).</summary>
        public const int GreyKind = 442;
        static Vector2 V(float x, float z) => new Vector2(x, z);

        // ================================================================== the people's poses (AnimBench: PoseOf)
        /// <summary>A shout: two head jabs every 0.9 s.</summary>
        public static void Jab(ref DollPose p, float t, float len) { float c = Mathf.Repeat(t, 0.9f); p.lean += 10f * (Bump(c, 0f, 0.22f) + Bump(c, 0.35f, 0.22f)); }

        /// <summary>B22.a antic: a hunter stands, points at the wolf (arm x 90) and shouts (two head jabs).</summary>
        public static void PointShout(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.2f);
            p.armR = Lerp(p.armR, new Vector3(90f, 0f, 4f), u);
            Jab(ref p, t, len);
        }

        /// <summary>B22.a act: both arms waved over the head (z ∓150 ↔ ∓100 at 3 Hz), shouting.</summary>
        public static void WaveArms(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.2f) * (1f - In(t, len - 0.25f, 0.25f)), w = Mathf.Sin(t * 3f * Mathf.PI * 2f);
            p.armL = Lerp(p.armL, new Vector3(15f, 0f, -125f - 25f * w), u);
            p.armR = Lerp(p.armR, new Vector3(15f, 0f, 125f - 25f * w), u);
            Jab(ref p, t, len);
        }

        /// <summary>B22.a act: the burning stick held up (right arm x 160) and swung a little; the left arm waves (z −150 ↔ −100 at 3 Hz).</summary>
        public static void TorchUp(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f)), w = Mathf.Sin(t * 3f * Mathf.PI * 2f);
            p.armR = Lerp(p.armR, new Vector3(160f + 8f * Mathf.Sin(t * 2.2f * Mathf.PI), 0f, 14f), u);
            p.armL = Lerp(p.armL, new Vector3(15f, 0f, -125f - 25f * w), u);
            Jab(ref p, t, len);
        }

        /// <summary>The end beat: a shrug (both arms out and up a little, the shoulders bob once).</summary>
        public static void Shrug(ref DollPose p, float t, float len)
        {
            float u = Bump(t, 0f, Mathf.Min(len, 1.2f));
            p.armL = Lerp(p.armL, new Vector3(30f, 0f, -55f), u); p.armR = Lerp(p.armR, new Vector3(30f, 0f, 55f), u);
            p.offset.y += 0.01f * u; p.yaw += 6f * Mathf.Sin(t * 5f) * u;
        }

        /// <summary>B22.b, chase them off: kneeling, both hands weaving the thorny branches (arms x 60 ↔ 80, side to side, B18.a).</summary>
        public static void Weave(ref DollPose p, float t, float len)
        {
            KneelPose(ref p, t, len);
            float w = Mathf.Sin(t * 1.6f * Mathf.PI * 2f), u = In(t, 0f, 0.3f);
            p.armL = Lerp(p.armL, new Vector3(70f + 10f * w, 0f, -12f + 8f * w), u);
            p.armR = Lerp(p.armR, new Vector3(70f - 10f * w, 0f, 12f + 8f * w), u);
            p.yaw += 10f * w * u;
        }

        /// <summary>B22.b: a bundle of thorns set down (a crouch, both arms down and forward).</summary>
        public static void SetDown(ref DollPose p, float t, float len)
        {
            CrouchPose(ref p, t, len);
            float u = Bump(t, 0f, len);
            p.armL = Lerp(p.armL, new Vector3(50f, 0f, -10f), u); p.armR = Lerp(p.armR, new Vector3(50f, 0f, 10f), u);
        }

        /// <summary>B22.b: the torch stake driven in: both hands on it, two pushes down.</summary>
        public static void DriveStake(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.2f), push = Mathf.Max(Bump(t, 0.2f, 0.45f), Bump(t, 0.8f, 0.45f));
            p.armL = Lerp(p.armL, new Vector3(95f - 30f * push, 0f, -8f), u); p.armR = Lerp(p.armR, new Vector3(95f - 30f * push, 0f, 8f), u);
            p.lean += 12f * push; p.offset.y -= 0.008f * push;
        }

        /// <summary>B22.b, leave the scraps: the bowl tipped out on the ground (a crouch, both hands at the bowl, tipped forward).</summary>
        public static void TipBowl(ref DollPose p, float t, float len)
        {
            CrouchPose(ref p, t, len);
            float u = In(t, 0f, 0.3f), tip = In(t, 0.4f, 0.4f);
            p.armL = Lerp(p.armL, new Vector3(55f + 25f * tip, 0f, -14f), u); p.armR = Lerp(p.armR, new Vector3(55f + 25f * tip, 0f, 14f), u);
            p.lean += 10f * tip;
        }

        /// <summary>B22.c: sitting still, watching; now and then the head turns a little to the one beside and nods (the murmur).</summary>
        public static void WatchSit(ref DollPose p, float t, float len)
        {
            Seated(ref p);
            float c = Mathf.Repeat(t + 1.3f, 5.5f), turn = Bump(c, 0f, 1.6f);
            p.yaw += 14f * turn; p.lean += 4f * Bump(c, 0.5f, 0.5f);
        }

        /// <summary>B22.c: the kid edges closer: up on the toes, leaning in, the arms held back.</summary>
        public static void KidEdge(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.25f);
            p.lean += 14f * u; p.offset.y += 0.004f * u * (1f + Mathf.Sin(t * 9f));
            p.armL = Lerp(p.armL, new Vector3(-25f, 0f, -18f), u); p.armR = Lerp(p.armR, new Vector3(-25f, 0f, 18f), u);
        }

        /// <summary>B22.c: the kid pulled back by the arm: the left arm out to the grown-up, leaning back, the feet dragging.</summary>
        public static void KidPulled(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.15f) * (1f - In(t, len - 0.2f, 0.2f));
            p.armL = Lerp(p.armL, new Vector3(60f, 0f, -40f), u); p.lean -= 14f * u;
        }

        /// <summary>B22.c: the grown-up reaches out (right arm x 70) and pulls the kid back by the arm.</summary>
        public static void PullBack(ref DollPose p, float t, float len)
        {
            float reach = In(t, 0f, 0.3f), pull = In(t, 0.35f, 0.35f);
            p.armR = Lerp(p.armR, new Vector3(70f - 30f * pull, 0f, 18f), reach * (1f - In(t, len - 0.2f, 0.2f)));
            p.lean += 14f * reach - 20f * pull * (1f - In(t, len - 0.3f, 0.3f));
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
            "WolfPointShout" => PointShout,
            "WolfWaveArms" => WaveArms,
            "WolfTorchUp" => TorchUp,
            "WolfShrug" => Shrug,
            "ThornWeave" => Weave,
            "ThornSetDown" => SetDown,
            "DriveStake" => DriveStake,
            "TipBowl" => TipBowl,
            "WatchSit" => WatchSit,
            "KidEdge" => KidEdge,
            "KidPulled" => KidPulled,
            "PullBack" => PullBack,
            "BowUp" => BowUp,
            "KillTie" => Tie,
            "LookOver" => LookOver,
            _ => null,
        };

        // ================================================================== B22.a the meat thief
        /// <summary>
        /// B22.a: the thief comes out of the dark low and slow along <paramref name="path"/>, stops twice; at its second stop the hunter
        /// (<paramref name="who"/>[0]) stands, points and shouts; everyone stands and waves both arms; the torch-bearer (<paramref name="who"/>[1]
        /// when there is one) takes a burning stick from the fire and holds it up; the wolf reaches the rack, snaps a strip off
        /// (<see cref="CampScene.a"/>) and trots off with it, tail up; the people look after it, one shrugs, one laughs. A hide when
        /// <paramref name="hide"/>. <paramref name="at"/>: where each stands now (by the fire).
        /// </summary>
        public static CampScene MeatThief(IList<int> who, IList<Vector2> at, in WolfScraps.ThiefPath path, Vector2 rack, Vector2 fire, Vector2 toCam, float t0, bool hide = false)
        {
            toCam = Unit(toCam, Vector2.down);
            var S = V(path.sx, path.sz); var A = V(path.ax, path.az); var B = V(path.bx, path.bz); var G = V(path.gx, path.gz); var O = V(path.ox, path.oz);
            var s = new CampScene(CampUse.MeatThief, t0, Vector2.Lerp(fire, rack, 0.65f)) { holdFocus = true, p0 = rack };
            float sp = WolfScraps.SlinkSpeed;
            float tA = (A - S).magnitude / sp, tA2 = tA + WolfScraps.StopSeconds;
            float tB = tA2 + (B - A).magnitude / sp, tB2 = tB + WolfScraps.StopSeconds;
            float tG = tB2 + (G - B).magnitude / sp;
            s.Quad(Wolf, 0f, 0.01f, S, rack, QuadAct.HeadDown);
            s.Quad(Wolf, 0.01f, tA, A, rack, QuadAct.HeadDown, sp);
            s.Quad(Wolf, tA, tA2, A, fire, QuadAct.Alert);
            s.Quad(Wolf, tA2, tB, B, rack, QuadAct.HeadDown, sp);
            s.Quad(Wolf, tB, tB2, B, fire, QuadAct.Alert);
            s.Quad(Wolf, tB2, tG, G, rack, QuadAct.HeadDown, sp);
            var ms = new List<int>(); foreach (int k in who) ms.Add(s.Add(k));
            // the antic: the hunter sees it at its second stop
            float seen = tB + 0.2f;
            float waveAt = seen + 1.1f;
            for (int i = 0; i < ms.Count; i++) s.Stay(ms[i], 0f, i == 0 ? seen : waveAt, DollStyle.Sit);
            s.Part(ms[0], seen, waveAt, at[0], G, DollStyle.Stand, PointShout);
            // the torch: the second takes a burning stick from the fire (a crouch at the fire), then holds it up
            int torch = ms.Count > 1 ? 1 : -1;
            float torchUp = waveAt;
            Vector2 torchAt = default;
            if (torch > 0)
            {
                var take = fire + Unit(at[torch] - fire, toCam) * 0.13f;
                float w = WalkTime(at[torch], take, Walk * 1.4f);
                s.Part(ms[torch], waveAt, waveAt + w, take, fire, DollStyle.Stand, null, PropKind.None, Walk * 1.4f);
                s.Part(ms[torch], waveAt + w, waveAt + w + 0.5f, take, fire, DollStyle.Stand, CrouchPose);
                torchUp = waveAt + w + 0.5f;
                torchAt = fire + Unit(G - fire, toCam) * Mathf.Min(0.42f, Mathf.Max(0.2f, (G - fire).magnitude - 0.6f)); // [est] a step toward the wolf, never within 0.6 u of it
                float w2 = WalkTime(take, torchAt, Walk);
                s.Part(ms[torch], torchUp, torchUp + w2, torchAt, G, DollStyle.Stand, TorchUp, PropKind.Stick, Walk).poseWalking = true;
                torchUp += w2;
            }
            // the snap: once the waving has gone on a moment and the wolf is at the rack
            float snap = Mathf.Max(tG + 0.3f, waveAt + WolfScraps.WaveBeforeSnap);
            s.a = snap;
            s.Quad(Wolf, tG, snap - 0.35f, G, rack, QuadAct.Alert);
            s.Quad(Wolf, snap - 0.35f, snap, G, rack, QuadAct.HeadDown);
            float off = (O - G).magnitude / WolfScraps.TrotOff;
            var held = hide ? QuadHeld.Hide : QuadHeld.Strip;
            s.Quad(Wolf, snap, snap + 0.25f, G, O, QuadAct.Stand, 0.3f, held);
            s.Quad(Wolf, snap + 0.25f, snap + 0.25f + off, O, O + (O - G), QuadAct.Stand, WolfScraps.TrotOff, held);
            float gone = snap + 0.25f + off;
            // everyone waves (the hunter keeps on shouting and waving) until the wolf is gone
            for (int i = 0; i < ms.Count; i++)
            {
                if (i == torch) continue;
                s.Part(ms[i], waveAt, gone, at[i], G, DollStyle.Stand, i == 0 ? (CampPoseFn)WaveArms : WaveArms);
            }
            if (torch > 0)
            {
                s.Part(ms[torch], torchUp, gone, torchAt, G, DollStyle.Stand, TorchUp, PropKind.Stick);
                s.Tip(ms[torch], torchUp - 0.4f, gone + WolfScraps.LookAfter + 0.5f, CampTipKind.Ember, 2.2f);
            }
            // the end beat: they stand looking after it; one shrugs, one laughs
            float look = WolfScraps.LookAfter;
            for (int i = 0; i < ms.Count; i++)
            {
                var stand = i == torch ? torchAt : at[i];
                if (i == 0) s.Part(ms[i], gone, gone + look, stand, O, DollStyle.Stand, Shrug);
                else if (i == ms.Count - 1) { s.Part(ms[i], gone, gone + 0.8f, stand, O, DollStyle.Stand); s.Part(ms[i], gone + 0.8f, gone + look, stand, O, DollStyle.Laugh); }
                else s.Part(ms[i], gone, gone + look, stand, O, DollStyle.Stand, null, i == torch ? PropKind.Stick : PropKind.None);
            }
            return s;
        }

        // ================================================================== B22.b the answers
        /// <summary>B22.b, chase them off: the hunters carry armfuls of thorny branches to the rack and lay them in a ring round it (one bundle
        /// each turn: <see cref="CampScene.a"/> the first laid, <see cref="CampScene.b"/> the step), kneel and weave them (6 s), then one drives
        /// the torch stake in by it (<see cref="CampScene.c"/>). They step back and look at it.</summary>
        public static CampScene ThornRing(IList<int> who, IList<Vector2> at, Vector2 rack, IList<Vector2> ring, Vector2 stake, Vector2 fire, float t0)
        {
            var s = new CampScene(CampUse.ThornRing, t0, rack) { holdFocus = true, p0 = rack, p1 = stake };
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

        /// <summary>B22.b, leave them the scraps: the elder carries a bowl of scraps out to the bone spot at the camp's edge, crouches and
        /// tips it out (<see cref="CampScene.a"/>: the pile is there), stands a moment looking toward the wood, and walks back to the fire.</summary>
        public static CampScene BonePile(int elder, Vector2 at, Vector2 spot, Vector2 fire, Vector2 wood, float t0)
        {
            var s = new CampScene(CampUse.BonePile, t0, Vector2.Lerp(fire, spot, 0.6f)) { holdFocus = true, p0 = spot };
            int m = s.Add(elder);
            var stand = spot + Unit(fire - spot, Vector2.down) * 0.1f;
            float w = WalkTime(at, stand, Walk * 0.8f);
            s.Part(m, 0f, w, stand, spot, DollStyle.Stand, null, PropKind.Bowl, Walk * 0.8f);
            s.Part(m, w, w + 1.4f, stand, spot, DollStyle.Stand, TipBowl, PropKind.Bowl);
            s.a = w + 0.9f;
            s.Part(m, w + 1.4f, w + 3.4f, stand, wood, DollStyle.Stand);
            var home = fire + Unit(stand - fire, Vector2.down) * 0.35f;
            float wb = WalkTime(stand, home, Walk * 0.8f);
            s.Part(m, w + 3.4f, w + 3.4f + wb, home, fire, DollStyle.Stand, null, PropKind.None, Walk * 0.8f);
            s.Part(m, w + 3.4f + wb, w + 4.4f + wb, home, fire, DollStyle.Stand);
            return s;
        }

        // ================================================================== B22.c the grey wolf at the bone spot
        /// <summary>
        /// B22.c: at dusk the grey wolf comes out of the dark (<paramref name="from"/>) to the pile, sniffs, takes a bone (<see cref="CampScene.a"/>)
        /// and lies down at <paramref name="lie"/> (0.2 u from the pile) to chew for <paramref name="stay"/> s; the people at the fire
        /// (<paramref name="watchers"/>) sit still and watch, murmuring; the kid (<see cref="Nobody"/> none) edges two steps closer at <see cref="CampScene.b"/>
        /// and the grown-up beside it (<see cref="Nobody"/> none) pulls it back by the arm (<see cref="CampScene.c"/>). Then the wolf gets up and goes with the bone.
        /// </summary>
        public static CampScene GreyWolf(Vector2 from, Vector2 pile, Vector2 lie, IList<int> watchers, IList<Vector2> at, int kid, Vector2 kidAt, int grown, Vector2 grownAt, float stay, Vector2 fire, float t0)
        {
            var s = new CampScene(CampUse.GreyWolfScraps, t0, Vector2.Lerp(fire, lie, 0.6f)) { holdFocus = true, p0 = pile, p1 = lie, kind = GreyKind };
            var by = pile + Unit(from - pile, Vector2.up) * 0.1f;
            float sp = WolfScraps.SlinkSpeed * 1.2f;
            float tIn = (by - from).magnitude / sp;
            s.Quad(Wolf, 0f, 0.01f, from, pile, QuadAct.Stand);
            s.Quad(Wolf, 0.01f, tIn, by, pile, QuadAct.Stand, sp);
            s.Quad(Wolf, tIn, tIn + 1.2f, by, pile, QuadAct.Sniff);
            s.Quad(Wolf, tIn + 1.2f, tIn + 1.6f, by, pile, QuadAct.HeadDown);
            s.a = tIn + 1.6f;
            float tl = (lie - by).magnitude / 0.12f + 0.2f;
            s.Quad(Wolf, tIn + 1.6f, tIn + 1.6f + tl, lie, fire, QuadAct.Stand, 0.12f, QuadHeld.Bone);
            float chew0 = tIn + 1.6f + tl;
            s.Quad(Wolf, chew0, chew0 + stay, lie, fire + (lie - fire).normalized * 0.01f + Rot(lie - fire, 90f).normalized * 0.3f, QuadAct.Chew, 0.12f, QuadHeld.Bone);
            float up = chew0 + stay;
            float outT = (from - lie).magnitude / 0.22f;
            s.Quad(Wolf, up, up + 0.6f, lie, from, QuadAct.Stand, 0.12f, QuadHeld.Bone);
            s.Quad(Wolf, up + 0.6f, up + 0.6f + outT, from, from + (from - lie), QuadAct.Stand, 0.22f, QuadHeld.Bone);
            float end = up + 0.6f + outT;
            for (int i = 0; i < watchers.Count; i++)
            {
                int m = s.Add(watchers[i]);
                s.Part(m, 0f, end, at[i], lie, DollStyle.Sit, WatchSit);
            }
            if (kid != Nobody)
            {
                int mk = s.Add(kid);
                float edge = chew0 + Mathf.Min(4f, stay * 0.3f);
                s.b = edge;
                s.Part(mk, 0f, edge, kidAt, lie, DollStyle.Sit, WatchSit);
                var dir = Unit(lie - kidAt, Vector2.up);
                var a1 = kidAt + dir * WolfScraps.KidStep; var a2 = a1 + dir * WolfScraps.KidStep;
                s.Part(mk, edge, edge + 0.4f, kidAt, lie, DollStyle.Stand, KidEdge);
                s.Part(mk, edge + 0.4f, edge + 1.1f, a1, lie, DollStyle.Stand, KidEdge, PropKind.None, 0.1f).poseWalking = true;
                s.Part(mk, edge + 1.1f, edge + 1.5f, a1, lie, DollStyle.Stand, KidEdge);
                s.Part(mk, edge + 1.5f, edge + 2.2f, a2, lie, DollStyle.Stand, KidEdge, PropKind.None, 0.1f).poseWalking = true;
                s.Part(mk, edge + 2.2f, edge + 2.6f, a2, lie, DollStyle.Stand, KidEdge);
                float pull = edge + 2.6f;
                s.c = pull;
                s.Part(mk, pull, pull + 0.9f, kidAt, lie, DollStyle.Stand, KidPulled, PropKind.None, 0.25f).poseWalking = true;
                s.Part(mk, pull + 0.9f, end, kidAt, lie, DollStyle.Sit, WatchSit);
                if (grown != Nobody)
                {
                    int mg = s.Add(grown);
                    s.Part(mg, 0f, pull - 0.3f, grownAt, lie, DollStyle.Sit, WatchSit);
                    s.Part(mg, pull - 0.3f, pull + 1.1f, grownAt, a2, DollStyle.Sit, PullBack);
                    s.Part(mg, pull + 1.1f, end, grownAt, lie, DollStyle.Sit, WatchSit);
                }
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
