// #1101 (docs/design/animation-specs.md B98): the one pot over the fire: its sizes, and its scenes as pure builders. What the pot, the
// three poles, the carrying pole and the ladle do is worked out by SoupScenes.Frame from the scene alone, so the box (MealDirector) and
// AnimBench draw the same thing. The beats of #692 (B30) and B54.h are kept where they still fit (CampScenes1, CampScenes6).
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;

namespace AquariumCiv.View
{
    /// <summary>B98: the pot over the fire, box units. The look the owner signed off (docs/design/results/b98).</summary>
    public static class SoupGeo
    {
        /// <summary>The poles' feet round the fire, and where they cross.</summary>
        public const float FeetR = 0.2f, Apex = 0.36f;
        /// <summary>The hung pot's foot, its radius, its height, its rim, and the top of its bail (where the pole or the cord takes it).</summary>
        public const float PotBase = 0.10f, PotR = 0.066f, PotH = 0.078f, Rim = PotBase + PotH, Bail = PotH + 0.045f;
        /// <summary>The fire's stones; the cook's block of wood: how far out, how high.</summary>
        public const float StonesR = 0.14f, BlockFrom = 0.25f, BlockTop = 0.08f;
        /// <summary>The two with the carrying pole stand this far either side, and a little to the front, so the pole passes the front poles.</summary>
        public const float CarryHalf = 0.27f, CarryFront = 0.045f;

        /// <summary>The poles' feet: two to the front, one behind (so the pot shows between the front two).</summary>
        public static Vector2 Foot(int i, Vector2 fire, Vector2 toCam)
        {
            var acr = Across(toCam);
            float a = (i == 0 ? 30f : i == 1 ? 150f : 270f) * Mathf.Deg2Rad;
            return fire + (acr * Mathf.Cos(a) + toCam * Mathf.Sin(a)) * FeetR;
        }

        /// <summary>The cook's block: behind the pot and to the side, so the camera sees the pot and the cook's face.</summary>
        public static Vector2 Block(Vector2 fire, Vector2 toCam) => fire + (Across(toCam) - toCam).normalized * BlockFrom;

        public static Vector2 Across(Vector2 v) => new Vector2(-v.y, v.x);
    }

    /// <summary>What the pot and its things do in one frame of a scene.</summary>
    public struct SoupFrame
    {
        /// <summary>The pot's foot (y: over the ground), and how far it is turned over (0 upright, 180 upside down).</summary>
        public Vector3 pot; public float turn;
        /// <summary>It hangs from the pole between the first two members' hands: draw it under the hands' middle, not at <see cref="pot"/>.</summary>
        public bool onPole;
        /// <summary>The pole is in the first two members' hands.</summary>
        public bool pole;
        /// <summary>0 empty to 1 full, and whether it is only water yet.</summary>
        public float level; public bool water;
        /// <summary>The three poles: 0 folded (a bundle), 1 stood open over the fire; <see cref="polesHeld"/>: the bundle on member <see cref="polesBy"/>'s shoulder.</summary>
        public float open; public bool polesHeld; public int polesBy;
        /// <summary>The cook's block stands by the fire.</summary>
        public bool block;
        /// <summary>The bowls are stacked by the pot.</summary>
        public bool bowls;
        /// <summary>The ladle is in member <see cref="ladleBy"/>'s hands (-1: not), its scoop at <see cref="scoop"/> (y over the ground).</summary>
        public int ladleBy; public Vector3 scoop;
    }

    public static class SoupScenes
    {
        const int Nobody = VillageScenes.Nobody;
        public const float Walk = CampScenes1.Walk, CarryWalk = 0.17f, KidWalk = CampScenes1.KidWalk;
        static Vector3 G(Vector2 p, float h = 0f) => new Vector3(p.x, h, p.y);
        static Vector2 Unit(Vector2 v, Vector2 or) => v.sqrMagnitude > 1e-6f ? v.normalized : or;
        static float Secs(Vector2 a, Vector2 b, float speed) => Mathf.Clamp((b - a).magnitude / speed + 0.25f, 0.35f, 9f);

        /// <summary>What a scene's pot does, by scene second. Set by the builders.</summary>
        public sealed class Plan
        {
            public CampScene scene;
            public System.Func<float, SoupFrame> frame;
            /// <summary>When the soup's phase moves on (the fill done, the pot away).</summary>
            public float done;
        }

        // ------------------------------------------------------------------ walking round the fire
        /// <summary>The way from <paramref name="a"/> to <paramref name="b"/> that keeps <paramref name="clear"/> off the fire's middle.</summary>
        public static List<Vector2> Round(Vector2 a, Vector2 b, Vector2 fire, float clear, Vector2? block = null)
        {
            var way = new List<Vector2>();
            var d = b - a; float len = d.magnitude;
            if (len > 1e-4f)
            {
                float u = Mathf.Clamp01(Vector2.Dot(fire - a, d) / (len * len));
                var near = a + d * u;
                if (u > 0.02f && u < 0.98f && (near - fire).magnitude < clear)
                {
                    float a0 = Mathf.Atan2(a.y - fire.y, a.x - fire.x), a1 = Mathf.Atan2(b.y - fire.y, b.x - fire.x);
                    float turn = Mathf.Repeat(a1 - a0 + Mathf.PI, Mathf.PI * 2f) - Mathf.PI;
                    if (block is { } k && (a - k).magnitude > BlockClear && (b - k).magnitude > BlockClear)
                    {
                        float to = Mathf.Atan2(k.y - fire.y, k.x - fire.x) - a0; // the block in the way: round the other side
                        float along = turn >= 0f ? Mathf.Repeat(to, Mathf.PI * 2f) : Mathf.Repeat(-to, Mathf.PI * 2f);
                        if (along < Mathf.Abs(turn)) turn -= Mathf.Sign(turn) * Mathf.PI * 2f;
                    }
                    int n = Mathf.Max(1, Mathf.CeilToInt(Mathf.Abs(turn) / 0.9f) - 1);
                    for (int i = 1; i <= n; i++) { float t = a0 + turn * i / (n + 1); way.Add(fire + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * (clear * 1.08f)); }
                }
            }
            if (way.Count == 0 && block is { } q && len > 1e-4f)
            {
                float u = Mathf.Clamp01(Vector2.Dot(q - a, d) / (len * len)); var off = a + d * u - q;
                if (u > 0.05f && u < 0.95f && off.magnitude < BlockClear && (a - q).magnitude > BlockClear && (b - q).magnitude > BlockClear) way.Add(q + Unit(q - fire, Vector2.up) * (BlockClear + 0.03f));
            }
            way.Add(b);
            return way;
        }
        const float BlockClear = 0.115f;
        static float PathSecs(Vector2 a, Vector2 b, Vector2 fire, float speed, Vector2? block) { float n = 0.2f; var at = a; foreach (var p in Round(a, b, fire, SoupGeo.StonesR + 0.09f, block)) { n += Mathf.Max(0.12f, (p - at).magnitude / speed); at = p; } return n; }

        static float Go(CampScene s, int m, float t, Vector2 from, Vector2 to, Vector2 face, Vector2 fire, float speed, PropKind prop = PropKind.None, CampPoseFn pose = null, float clear = SoupGeo.StonesR + 0.09f)
        {
            var at = from;
            foreach (var p in Round(from, to, fire, clear, s.p0 != Vector2.zero ? s.p0 : (Vector2?)null))
            {
                float w = Mathf.Max(0.12f, (p - at).magnitude / speed);
                bool last = p == to;
                var part = s.Part(m, t, t + w + (last ? 0.2f : 0f), p, last ? face : p + (p - at), DollStyle.Stand, pose, prop, speed);
                part.poseWalking = pose != null;
                t += w + (last ? 0.2f : 0f); at = p;
            }
            return t;
        }

        // ------------------------------------------------------------------ poses
        /// <summary>One end of the carrying pole in both hands: low while walking (the pot swings clear of the ground), high to pass it over the fire.</summary>
        static void PolePose(ref DollPose p, float high, float strain)
        {
            float x = Mathf.Lerp(118f, 158f, high);
            p.armL = new Vector3(x, 0f, -5f); p.armR = new Vector3(x, 0f, 5f);
            p.offset.y += 0.028f * high; p.squash = Mathf.Lerp(p.squash, 1.05f, high); p.lean += Mathf.Lerp(-5f, 2f, high);
            p.roll += strain;
        }

        static CampPoseFn PoleWalk(float seed) => (ref DollPose p, float t, float len) => PolePose(ref p, 0f, Mathf.Sin(t * 7f + seed) * 2f);
        static CampPoseFn PoleRaise(float up, float hold) => (ref DollPose p, float t, float len) =>
        {
            float k = In(t, 0f, up) * (1f - In(t, up + hold, len - up - hold));
            PolePose(ref p, k, k * Mathf.Sin(t * 26f) * 1.2f); // up on the toes, a small tremble
        };

        static void BendGrab(ref DollPose p, float t, float len)
        {
            float u = Bump(t, 0f, len);
            p.lean += 34f * u; p.squash = Mathf.Lerp(1f, 0.82f, u); p.armL = new Vector3(20f + 40f * u, 0f, -6f); p.armR = new Vector3(20f + 40f * u, 0f, 6f);
        }

        /// <summary>The poles stood up: the bundle comes off the shoulder, its feet go down (0.4 s), a shove opens them (0.5 s), a pat.</summary>
        static void PlantPoles(ref DollPose p, float t, float len)
        {
            float down = In(t, 0f, 0.4f), open = Bump(t, 0.45f, 0.6f), pat = Bump(t, 1.15f, 0.25f);
            p.armL = Lerp(new Vector3(120f, 0f, -8f), new Vector3(95f, 0f, -8f - 40f * open), down);
            p.armR = Lerp(new Vector3(120f, 0f, 8f), new Vector3(95f + 35f * pat, 0f, 8f + 40f * open), down);
            p.lean += 14f * down * (1f - In(t, len - 0.25f, 0.25f)) + 10f * open;
        }

        /// <summary>The bucket slung: back and down (0.35 s), the sling up and forward (0.2 s), held out while the water flies, shaken twice.</summary>
        static void SlingBucket(ref DollPose p, float t, float len)
        {
            float back = In(t, 0f, 0.35f), fling = In(t, 0.4f, 0.18f), rest = In(t, len - 0.3f, 0.3f);
            float x = Mathf.Lerp(Mathf.Lerp(45f, 8f, back), 128f, fling);
            if (t > 0.85f && t < 1.25f) x += 12f * Mathf.Sin((t - 0.85f) / 0.4f * Mathf.PI * 4f);
            x = Mathf.Lerp(x, 25f, rest);
            p.armL = new Vector3(x, 0f, -8f); p.armR = new Vector3(x, 0f, 8f);
            p.lean += Mathf.Lerp(-12f * back, 20f, fling) * (1f - rest); p.squash = Mathf.Lerp(Mathf.Lerp(1f, 0.93f, back), 1f, fling);
        }
        /// <summary>When the water leaves the bucket (seconds into <see cref="SlingBucket"/>), and how long it flies.</summary>
        const float SlingAt = 0.54f, Fly = 0.32f;

        /// <summary>Food thrown in a piece at a time, underhand, one every <see cref="TossEvery"/> s; the basket on the other arm.</summary>
        static void TossFood(ref DollPose p, float t, float len)
        {
            float u = Mathf.Repeat(t, TossEvery) / TossEvery, dip = Bump(u, 0f, 0.45f), thr = Bump(u, 0.45f, 0.4f);
            p.armL = new Vector3(62f, 0f, 16f);                                             // the basket on the left arm
            p.armR = new Vector3(48f + 14f * dip + 84f * thr, 0f, -20f * dip + 4f * thr);    // into the basket, then up and over
            p.lean += 8f * dip - 3f * thr; p.offset.y += 0.008f * thr;
        }
        const float TossEvery = 0.6f, TossAt = 0.38f;

        /// <summary>B54.h's stir on the block of wood, both hands on the long ladle: slower, with the weight going round with it.</summary>
        public static void StirPose(ref DollPose p, float t, float len)
        {
            float a = t * Mathf.PI * 2f / StirRound;
            p.offset.y += SoupGeo.BlockTop; p.lean += 15f + 4f * Mathf.Sin(a); p.roll += 4f * Mathf.Cos(a);
            p.armL = new Vector3(98f + 9f * Mathf.Sin(a), 0f, -8f + 9f * Mathf.Cos(a)); p.armR = new Vector3(98f + 9f * Mathf.Sin(a), 0f, 8f + 9f * Mathf.Cos(a));
        }
        public const float StirRound = 1.25f;
        static Vector3 StirScoop(Vector2 fire, float t) { float a = t * Mathf.PI * 2f / StirRound; return new Vector3(fire.x + Mathf.Cos(a) * 0.03f, SoupGeo.Rim - 0.02f, fire.y + Mathf.Sin(a) * 0.03f); }

        static void OnBlock(ref DollPose p) => p.offset.y += SoupGeo.BlockTop;
        static CampPoseFn StepUp => (ref DollPose p, float t, float len) => { float k = In(t, 0f, len); p.offset.y += SoupGeo.BlockTop * k + 0.02f * Bump(t, 0f, len); p.lean += 10f * Bump(t, 0f, len); };
        static CampPoseFn StepDown => (ref DollPose p, float t, float len) => { float k = 1f - In(t, 0f, len); p.offset.y += SoupGeo.BlockTop * k + 0.015f * Bump(t, 0f, len); };

        // ------------------------------------------------------------------ the pot's own small motion
        /// <summary>A hung pot set swinging at <paramref name="at"/>: it dies down in about 1.5 s (box units aside).</summary>
        static float Swing(float t, float at, float by) => t < at ? 0f : by * Mathf.Exp(-(t - at) / 0.45f) * Mathf.Sin((t - at) * 8f);

        static SoupFrame Hung(Vector2 fire, float level, bool water = false) => new SoupFrame { pot = G(fire, SoupGeo.PotBase), level = level, water = water, open = 1f, block = true, ladleBy = -1 };

        // ================================================================== B98 (B30.a adapted) the pot brought to the fire and filled
        /// <summary>
        /// Fresh: at the stash the helper turns the pot the right way up while the cook takes the three poles to the fire and stands them over it;
        /// the two carry the pot on a pole, lift it over the flames on their toes and let it swing onto the cord; then the helper slings a bucket of water in
        /// and the cook throws the food in, a piece at a time, each with a splash. <paramref name="kept"/> (the stew kept going): only the water and
        /// the food, from what is left. <paramref name="helper"/> <see cref="Nobody"/>: the cook does it all, the empty pot in both arms.
        /// </summary>
        public static Plan Fill(int cook, int helper, Vector2 cookAt, Vector2 helperAt, Vector2 stash, Vector2 fire, Vector2 toCam, bool fish, bool kept, float left, float t0, bool back = false)
        {
            toCam = Unit(toCam, Vector2.down); var acr = SoupGeo.Across(toCam);
            var s = new CampScene(CampUse.PotFill, t0, fire) { followReach = 0.3f }; if (kept) s.p0 = SoupGeo.Block(fire, toCam);
            int c = s.Add(cook); bool two = helper != Nobody; int h = two ? s.Add(helper) : c;
            var fromStash = Unit(fire - stash, Vector2.right); var pileSide = SoupGeo.Across(fromStash);
            var potAt = back ? PotAside(stash, fire, toCam) : PotAway(stash, fire); if (back) { kept = false; two = helper != Nobody; }
            float cs = 0f, hs = 0f; var cp = cookAt; var hp = two ? helperAt : cookAt;
            float polesUp = -1f, polesFrom = -1f, upright = -1f, lift = -1f, hang = -1f, off = -1f;
            SoupFrame FillFrame(float t)
            {
                var f = Hung(fire, 0f);
                f.polesBy = 0; f.open = polesUp < 0f ? 1f : In(t, polesUp, 0.5f); f.polesHeld = t >= polesFrom && t < polesUp; f.block = t >= off + 0.3f;
                if (t < upright) { f.pot = G(potAt); f.turn = 180f; f.bowls = true; }
                else if (t < lift) { float u = In(t, upright, 0.55f); f.pot = G(potAt, 0.05f * Mathf.Sin(u * Mathf.PI)); f.turn = 180f * (1f - u); f.bowls = true; }
                else if (t < hang) { f.onPole = true; f.pole = two; f.bowls = true; }
                else { f.bowls = true; f.pole = two && t < off; float k = 1f - In(t, hang, 0.22f); f.pot += G(toCam * (SoupGeo.CarryFront * k) + acr * Swing(t, hang + 0.15f, 0.016f), 0.02f * k); }
                return f;
            }
            if (!kept)
            {
                // the cook: the poles to the fire
                var pick = stash + fromStash * 0.1f - pileSide * 0.1f;
                cs = Go(s, c, cs, cp, pick, stash, fire, Walk);
                s.Part(c, cs, cs + 0.5f, pick, stash, DollStyle.Stand, BendGrab); cs += 0.5f; polesFrom = cs - 0.2f;
                var stand = fire + toCam * (SoupGeo.FeetR + 0.07f);
                cs = Go(s, c, cs, pick, stand, fire, fire, Walk * 0.9f, PropKind.None, (ref DollPose p, float t, float l) => { p.armR = new Vector3(125f, 0f, 14f); p.armL = new Vector3(95f, 0f, 8f); p.lean -= 3f; });
                s.Part(c, cs, cs + 1.5f, stand, fire, DollStyle.Stand, PlantPoles);
                polesUp = cs + 0.45f; s.Fx(cs + 0.4f, CampFxKind.Dust, G(stand - toCam * 0.07f), 0.4f, 2); s.Fx(cs + 0.95f, CampFxKind.Dust, G(fire + toCam * 0.1f), 0.3f, 1);
                cs += 1.5f; cp = stand;
                // the helper (the cook alone: after the poles): the pot turned the right way up
                if (!two) { hs = cs; hp = cp; }
                var by = back ? fire - acr * 0.3f + toCam * 0.2f : potAt - fromStash * 0.02f + pileSide * 0.11f; // hanging it back: clear of the cook at the poles
                float wh = Secs(hp, by, Walk);
                if (two) hs = Mathf.Max(0f, cs - 1.2f - wh); // busy as the poles go up, not waiting about
                hs = Go(s, h, hs, hp, by, potAt, fire, Walk); hp = by;
                if (back) upright = 0f;
                else
                {
                    s.Part(h, hs, hs + 1f, by, potAt, DollStyle.Stand, BendGrab); upright = hs + 0.25f; hs += 1f;
                    s.Fx(upright + 0.55f, CampFxKind.Dust, G(potAt), 0.5f, 2); s.Fx(upright + 0.55f, CampFxKind.Jolt, G(potAt));
                }
                if (two)
                {
                    // the pole through the bail, up, and over: side by side with the front, so the pole goes in between the front two poles
                    Vector2 A(Vector2 mid) => mid + acr * SoupGeo.CarryHalf; Vector2 B(Vector2 mid) => mid - acr * SoupGeo.CarryHalf;
                    cs = Go(s, c, cs, cp, A(potAt), potAt, fire, Walk);
                    float t = back ? cs - 0.8f : hs; if (hs < t) s.Part(h, hs, t, hp, fire, DollStyle.Stand); float hh = Go(s, h, t, hp, B(potAt), potAt, fire, Walk); t = Mathf.Max(cs, hh);
                    if (cs < t) s.Part(c, cs, t, A(potAt), potAt, DollStyle.Stand); if (hh < t) s.Part(h, hh, t, B(potAt), potAt, DollStyle.Stand);
                    CampPoseFn take = (ref DollPose p, float u, float l) => { float k = In(u, 0.45f, l - 0.45f), d = 1f - k; PolePose(ref p, 0f, 0f); p.armL = Lerp(new Vector3(45f, 0f, -5f), p.armL, k); p.armR = Lerp(new Vector3(45f, 0f, 5f), p.armR, k); p.lean += 30f * d * In(u, 0f, 0.4f); p.squash = Mathf.Lerp(0.84f, 1f, k); };
                    s.Part(c, t, t + 1.1f, A(potAt), potAt, DollStyle.Stand, take); s.Part(h, t, t + 1.1f, B(potAt), potAt, DollStyle.Stand, take);
                    lift = t + 0.45f; t += 1.1f;
                    var mid = potAt;
                    var front = fire + toCam * (SoupGeo.FeetR + 0.2f);
                    var way = Round(potAt, front, fire, SoupGeo.CarryHalf + 0.17f); way.Add(fire + toCam * SoupGeo.CarryFront);
                    for (int i = 0; i < way.Count; i++)
                    {
                        bool last = i == way.Count - 1;
                        float w = Mathf.Max(0.2f, (way[i] - mid).magnitude / (last ? CarryWalk * 0.75f : CarryWalk));
                        CampPoseFn pose = last ? (ref DollPose p, float u, float l) => { float k = In(u, 0f, 0.6f); PolePose(ref p, k, k * Mathf.Sin(u * 24f)); } : PoleWalk(i);
                        foreach (var (m, at, face) in new[] { (c, A(way[i]), way[i]), (h, B(way[i]), way[i]) })
                        { var part = s.Part(m, t, t + w, at, face, DollStyle.Stand, pose, PropKind.None, last ? CarryWalk * 0.75f : CarryWalk); part.poseWalking = true; part.step = last; }
                        t += w; mid = way[i];
                    }
                    s.Part(c, t, t + 1.3f, A(mid), fire, DollStyle.Stand, (ref DollPose p, float u, float l) => { float k = 1f - In(u, 0.8f, 0.4f); PolePose(ref p, k, k * Mathf.Sin(u * 26f) * 1.3f); });
                    s.Part(h, t, t + 1.3f, B(mid), fire, DollStyle.Stand, (ref DollPose p, float u, float l) => { float k = 1f - In(u, 0.8f, 0.4f); PolePose(ref p, k, -k * Mathf.Sin(u * 26f) * 1.3f); });
                    hang = t + 0.5f; off = t + 1.15f; s.Fx(hang + 0.1f, CampFxKind.Sparks, G(fire, 0.05f), 0.6f); s.Fx(hang + 0.05f, CampFxKind.Jolt, G(fire));
                    t += 1.3f; cs = hs = t; cp = A(mid); hp = B(mid);
                }
                else
                {
                    // alone: the pot in both arms, up on the toes, onto the cord
                    lift = hs - 0.2f;
                    var stand1 = fire + toCam * (SoupGeo.StonesR + 0.06f);
                    hs = Go(s, h, hs, hp, stand1, fire, fire, CarryWalk, PropKind.None, HugPot);
                    s.Part(h, hs, hs + 1.4f, stand1, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => { HugPot(ref p, u, l); float k = Bump(u, 0f, l); p.offset.y += 0.03f * k; p.armL.x += 45f * k; p.armR.x += 45f * k; p.lean += 14f * k; });
                    hang = hs + 0.75f; off = hang; s.Fx(hang + 0.1f, CampFxKind.Sparks, G(fire, 0.05f), 0.6f); hs += 1.4f; cs = hs; cp = hp = stand1;
                }
            }
            if (back) // spit night over: only hung back, as full as it was
            {
                s.Part(c, cs, cs + 0.7f, cp, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => { p.lean += 14f * Bump(u, 0f, 0.35f) + 10f * Bump(u, 0.35f, 0.35f); });
                if (two) s.Part(h, hs, hs + 0.7f, hp, fire, DollStyle.Stand);
                return new Plan { scene = s, done = hang, frame = t => { var f = FillFrame(t); f.level = left; f.water = false; f.turn = 0f; f.bowls = false; if (t < lift) f.pot = G(potAt); return f; } };
            }
            // the water: the bucket from the pile, slung in from outside the stones
            var bucketFrom = stash + fromStash * 0.11f + pileSide * 0.06f;
            var wstand = fire - acr * SoupGeo.BlockFrom + toCam * 0.03f;
            float ht = Go(s, h, hs, hp, bucketFrom, stash, fire, Walk, PropKind.BucketEmpty);
            s.Part(h, ht, ht + 0.5f, bucketFrom, stash, DollStyle.Stand, BendGrab, PropKind.Bucket); ht += 0.5f;
            ht = Go(s, h, ht, bucketFrom, wstand, fire, fire, Walk * 0.8f, PropKind.Bucket, (ref DollPose p, float u, float l) => { p.lean -= 4f; p.armR = new Vector3(20f, 0f, 22f); p.roll += Mathf.Sin(u * 6f) * 2f; });
            s.Part(h, ht, ht + SlingAt, wstand, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => SlingBucket(ref p, u, 1.6f), PropKind.Bucket);
            s.Part(h, ht + SlingAt, ht + 1.6f, wstand, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => SlingBucket(ref p, u + SlingAt, 1.6f), PropKind.BucketEmpty);
            float water = ht + SlingAt + Fly; s.a = water;
            Throw(s, h, ht + SlingAt, wstand, fire, 6, true);
            s.Fx(water, CampFxKind.Droplets, G(fire, SoupGeo.Rim), 0.6f, 5); s.Fx(water + 0.05f, CampFxKind.PotSteam, G(fire), 0.9f); s.Fx(water, CampFxKind.Jolt, G(fire));
            ht += 1.6f;
            // the food, once the water is in
            var kind = fish ? PropKind.FishBasket : PropKind.Basket;
            var basketFrom = stash + fromStash * 0.11f - pileSide * 0.06f;
            var fstand = fire + acr * SoupGeo.BlockFrom + toCam * 0.03f;
            if (!two) { cs = ht; cp = wstand; }
            else if (kept) cs = Mathf.Max(cs, water - 0.5f - Secs(cp, basketFrom, Walk) - 0.5f - Secs(basketFrom, fstand, Walk));
            cs = Go(s, c, cs, cp, basketFrom, stash, fire, Walk);
            s.Part(c, cs, cs + 0.5f, basketFrom, stash, DollStyle.Stand, BendGrab, kind); cs += 0.5f;
            cs = Go(s, c, cs, basketFrom, fstand, fire, fire, Walk, kind);
            if (cs < water + 0.4f) { s.Part(c, cs, water + 0.4f, fstand, fire, DollStyle.Stand, null, kind); cs = water + 0.4f; }
            const int Pieces = 4;
            s.Part(c, cs, cs + Pieces * TossEvery, fstand, fire, DollStyle.Stand, TossFood, kind);
            for (int i = 0; i < Pieces; i++)
            {
                float at = cs + i * TossEvery + TossAt;
                Throw(s, c, at, fstand, fire, 1, false);
                s.Fx(at + Fly, CampFxKind.Droplets, G(fire, SoupGeo.Rim), 0.4f, 2);
            }
            float food0 = cs + TossAt + Fly, food1 = cs + (Pieces - 1) * TossEvery + TossAt + Fly; s.b = food0;
            cs += Pieces * TossEvery;
            if (two && ht < cs) { s.Part(h, ht, cs, wstand, fire, DollStyle.Stand, null, PropKind.BucketEmpty); ht = cs; }
            s.Part(c, cs, cs + 0.7f, fstand, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => { p.lean += 14f * Bump(u, 0f, 0.35f) + 10f * Bump(u, 0.35f, 0.35f); }); // two nods: good
            if (two) s.Part(h, ht, ht + 0.7f, wstand, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => { p.lean += 12f * Bump(u, 0.2f, 0.4f); }, PropKind.BucketEmpty);
            cs += 0.7f;
            var plan = new Plan { scene = s, done = food1 };
            plan.frame = t =>
            {
                var f = Hung(fire, 0f);
                f.level = t < water ? (kept ? left : 0f) : Mathf.Lerp(kept ? Mathf.Lerp(left, 1f, 0.6f) : 0.7f, 1f, Mathf.Clamp01((t - food0) / Mathf.Max(0.1f, food1 - food0)));
                f.water = !kept && t >= water && t < food0;
                if (kept) return f;
                var m = FillFrame(t); m.level = f.level; m.water = f.water;
                return m;
            };
            return plan;
        }

        static void HugPot(ref DollPose p, float t, float len) { p.armL = new Vector3(72f, 0f, 16f); p.armR = new Vector3(72f, 0f, -16f); p.lean -= 7f; p.roll += Mathf.Sin(t * 6f) * 2f; }

        /// <summary>Things thrown into the pot along an arc: a slop of water or a piece of food.</summary>
        static void Throw(CampScene s, int member, float at, Vector2 from, Vector2 fire, int n, bool water)
        {
            var d = Unit(fire - from, Vector2.up); var side = SoupGeo.Across(d);
            for (int i = 0; i < n; i++)
            {
                float a = n == 1 ? 0f : (i / (float)(n - 1) - 0.5f);
                s.arcs.Add(new CampArc { member = member, from = at + (water ? i * 0.018f : 0f), seconds = Fly, to = G(fire + side * a * 0.03f, SoupGeo.Rim - 0.01f), h = 0.05f, water = water });
            }
        }

        // ================================================================== B98 (B54.h, B9.d) the cook stirs from the block
        /// <summary>Up onto the block of wood, the long ladle in both hands, <paramref name="stirFor"/> s round and round, then a taste: the ladle up to the
        /// mouth, a think, a nod. On the kept-warm pot (<paramref name="slow"/>) one slow stir and the taste.</summary>
        public static Plan Stir(int cook, Vector2 at, Vector2 fire, Vector2 toCam, float level, float stirFor, float t0, bool onBlock = false)
        {
            toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.BigPot, t0, fire) { holdFocus = true };
            int m = s.Add(cook);
            var block = SoupGeo.Block(fire, toCam); var foot = block + (block - fire).normalized * 0.09f; s.p0 = block;
            float t = 0f;
            if (!onBlock) { t = Go(s, m, 0f, at, foot, fire, fire, Walk); s.Part(m, t, t + 0.5f, block, fire, DollStyle.Stand, StepUp, PropKind.None, 0.2f).poseWalking = true; t += 0.5f; }
            float s0 = t; s.a = t + 0.3f; s.c = t;
            s.Part(m, t, t + stirFor, block, fire, DollStyle.Stand, StirPose); 
            for (float q = 0.6f; q < stirFor; q += StirRound) s.Fx(t + q, CampFxKind.PotSteam, G(fire), 0.35f);
            t += stirFor; float taste = t;
            s.Part(m, t, t + 2.2f, block, fire, DollStyle.Stand, (ref DollPose p, float u, float l) =>
            {
                OnBlock(ref p);
                float up = In(u, 0f, 0.5f) * (1f - In(u, 1.6f, 0.4f)), sip = Bump(u, 0.55f, 0.45f), nod = Bump(u, 1.15f, 0.25f) + Bump(u, 1.4f, 0.25f);
                p.armR = Lerp(new Vector3(98f, 0f, 8f), new Vector3(122f, 0f, -26f), up); p.armL = Lerp(new Vector3(98f, 0f, -8f), new Vector3(30f, 0f, -14f), up);
                p.lean += Mathf.Lerp(15f, 2f, up) - 10f * sip + 13f * nod;
            });
            t += 2.2f; s.d = t;
            s.Part(m, t, t + 0.4f, foot, foot + (foot - fire), DollStyle.Stand, StepDown, PropKind.None, 0.25f).poseWalking = true; t += 0.4f;
            var plan = new Plan { scene = s, done = t };
            plan.frame = q =>
            {
                var f = Hung(fire, level);
                if (q >= s0 && q < s.d)
                {
                    f.ladleBy = 0; var inPot = StirScoop(fire, q - s0);
                    var out1 = (block - fire).normalized; var mouth = G(block - out1 * 0.05f, SoupGeo.BlockTop + 0.155f);
                    f.scoop = Vector3.Lerp(inPot, mouth, In(q, taste + 0.05f, 0.45f) * (1f - In(q, taste + 1.6f, 0.4f)));
                }
                if (q >= s0 && q < taste) f.pot += G(new Vector2(Mathf.Cos((q - s0) * 5f), Mathf.Sin((q - s0) * 5f)) * 0.002f);
                return f;
            };
            return plan;
        }

        // ================================================================== B98 (B30.b) the bowls go out
        /// <summary>The giver up on the block fills a bowl for each taker in turn: the ladle down into the pot, up, across into the bowl, and hands it down to the
        /// one who steps up; fresh each time they carry it home (<paramref name="home"/>), else they sit back down by the fire with it.</summary>
        public static Plan Serve(int giver, Vector2 giverAt, IList<int> takers, IList<Vector2> takersAt, IList<Vector2> goTo, bool home, Vector2 fire, Vector2 toCam, float from, float to, float t0, bool onBlock = false, float eatFor = 0f)
        {
            toCam = Unit(toCam, Vector2.down); var acr = SoupGeo.Across(toCam);
            var s = new CampScene(CampUse.Ladle, t0, fire) { holdFocus = true };
            int g = s.Add(giver);
            var block = SoupGeo.Block(fire, toCam); var out1 = (block - fire).normalized; var foot = block + out1 * 0.09f; s.p0 = block;
            var queue = SoupGeo.Across(out1); if (Vector2.Dot(queue, toCam) < 0f) queue = -queue; // the takers come up on the camera's side
            float t = 0f;
            if (!onBlock) { t = Go(s, g, 0f, giverAt, foot, fire, fire, Walk); s.Part(g, t, t + 0.5f, block, fire, DollStyle.Stand, StepUp, PropKind.None, 0.2f).poseWalking = true; t += 0.5f; }
            var dips = new List<float>(); float stir0 = t;
            var spot = block + queue * 0.15f + out1 * 0.02f;
            for (int i = 0; i < takers.Count; i++)
            {
                int k = s.Add(takers[i]);
                var wait = spot + queue * 0.2f + out1 * 0.1f;
                float w = PathSecs(takersAt[i], i == 0 ? spot : wait, fire, Walk, block);
                if (i == 0 && t < w - CampScenes1.DipSeconds + 0.4f) { float till = w - CampScenes1.DipSeconds + 0.4f; s.Part(g, t, till, block, fire, DollStyle.Stand, StirPose); t = till; }
                float dip = t; dips.Add(dip);
                float give = dip + CampScenes1.DipSeconds, ks;
                if (i == 0) ks = Go(s, k, Mathf.Max(0f, give - 0.2f - w), takersAt[i], spot, block, fire, Walk);
                else
                {
                    ks = Go(s, k, Mathf.Max(0f, dip + 0.2f - w), takersAt[i], wait, block, fire, Walk); // the last one is on their way off with their bowl
                    float up = Mathf.Max(ks, give - 1.1f); if (ks < up) s.Part(k, ks, up, wait, block, DollStyle.Stand);
                    s.Part(k, up, up + 0.9f, spot, block, DollStyle.Stand, null, PropKind.None, Walk); ks = up + 0.9f;
                }
                if (ks < give) s.Part(k, ks, give, spot, block, DollStyle.Stand);
                s.Part(k, give, give + 0.8f, spot, block, DollStyle.Stand, (ref DollPose p, float u, float l) => { float r = In(u, 0f, 0.3f); p.armL = new Vector3(105f * r, 0f, 6f); p.armR = new Vector3(105f * r, 0f, -6f); }, PropKind.None);
                s.Part(k, give + 0.8f, give + 1.15f, spot, block, DollStyle.Stand, (ref DollPose p, float u, float l) => { p.lean += 12f * Bump(u, 0f, l); HoldBowl(ref p); }, PropKind.Bowl);
                float back = Go(s, k, give + 1.15f, spot, goTo[i], home ? goTo[i] + (goTo[i] - fire) : fire, fire, Walk * 0.85f, PropKind.Bowl, (ref DollPose p, float u, float l) => HoldBowl(ref p));
                if (!home) s.Part(k, back, back + 2f, goTo[i], fire, DollStyle.Sit, (ref DollPose p, float u, float l) => { Seated(ref p); HoldBowl(ref p); float sip = Bump(u, 0.7f, 0.9f); p.armL.x += 45f * sip; p.armR.x += 45f * sip; p.lean -= 8f * sip; }, PropKind.Bowl);
                if (eatFor > 0f) { float e0 = home ? back : back + 2f; s.Part(k, e0, e0 + eatFor, goTo[i], home ? goTo[i] + (goTo[i] - fire) : fire, DollStyle.EatMeal, null, PropKind.Bowl); } // the box: the meal itself (B9.a)
                s.Part(g, dip, give, block, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => { CampScenes1.DipPose(ref p, u, l); OnBlock(ref p); p.lean *= 0.6f; p.armR.x += 45f * (1f - In(u, 0.65f, 0.35f)); }, PropKind.Bowl);
                s.Part(g, give, give + 0.8f, block, spot, DollStyle.Stand, (ref DollPose p, float u, float l) => { OnBlock(ref p); float r = Bump(u, 0f, l); p.lean += 22f * r; p.armL = new Vector3(70f - 8f * r, 0f, 6f); p.armR = new Vector3(70f - 8f * r, 0f, -6f); }, PropKind.Bowl);
                s.Fx(dip + CampScenes1.PourAt, CampFxKind.Droplets, G(block - out1 * 0.05f, SoupGeo.BlockTop + 0.11f), 0.25f, 1);
                s.Fx(dip + 0.6f, CampFxKind.PotSteam, G(fire), 0.5f);
                t = give + 0.8f;
            }
            s.Part(g, t, t + 0.4f, foot, foot + out1, DollStyle.Stand, StepDown, PropKind.None, 0.25f).poseWalking = true; t += 0.4f;
            var plan = new Plan { scene = s, done = t };
            plan.frame = q =>
            {
                var f = Hung(fire, from);
                if (dips.Count > 0 && q >= stir0 && q < dips[0]) { f.ladleBy = 0; f.scoop = StirScoop(fire, q - stir0); }
                int n = 0;
                foreach (float d in dips)
                {
                    float u = q - d;
                    if (u > 0.6f) n++;
                    if (u < 0f || u > CampScenes1.DipSeconds) continue;
                    f.ladleBy = 0;
                    var inPot = G(fire, SoupGeo.Rim - 0.03f); var bowl = G(block - out1 * 0.055f, SoupGeo.BlockTop + 0.15f);
                    float over = In(u, 0.65f, 0.4f) * (1f - In(u, 1.45f, 0.3f));
                    f.scoop = Vector3.Lerp(inPot, bowl, over) + Vector3.up * (0.045f * Mathf.Sin(over * Mathf.PI) + 0.03f * (1f - In(u, 0f, 0.4f)));
                }
                f.level = Mathf.Lerp(from, to, dips.Count == 0 ? 0f : n / (float)dips.Count);
                return f;
            };
            return plan;
        }
        static void HoldBowl(ref DollPose p) { p.armL = new Vector3(66f, 0f, 14f); p.armR = new Vector3(66f, 0f, -14f); }

        // ================================================================== B98 (B30.c) a kid tries to look in
        /// <summary>The kid runs up outside the stones and can't see in: a stretch on tiptoe, two jumps, a third with a wave; the pot blows steam, the flinch, the wipe,
        /// the grin; the cook (if any) shoos with the ladle and the kid runs off, looks back and hops.</summary>
        public static Plan Peek(int kid, int cook, Vector2 kidAt, Vector2 cookAt, Vector2 fire, Vector2 toCam, float level, float t0)
        {
            toCam = Unit(toCam, Vector2.down); var acr = SoupGeo.Across(toCam);
            var s = new CampScene(CampUse.PotPeek, t0, fire) { holdFocus = true };
            int k = s.Add(kid);
            var spot = fire - acr * (SoupGeo.StonesR + 0.07f) + toCam * 0.02f;
            float t = Go(s, k, 0f, kidAt, spot, fire, fire, KidWalk);
            s.Part(k, t, t + 0.9f, spot, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => { float up = In(u, 0f, 0.35f); p.offset.y += 0.022f * up; p.squash = Mathf.Lerp(1f, 1.12f, up); p.lean += -6f * up; p.roll += Mathf.Sin(u * 9f) * 3f * up; p.armL = new Vector3(20f, 0f, -30f * up); p.armR = new Vector3(20f, 0f, 30f * up); }); t += 0.9f;
            const int Jumps = 3; const float Each = 0.55f;
            s.Part(k, t, t + Jumps * Each, spot, fire, DollStyle.Stand, (ref DollPose p, float u, float l) =>
            {
                float v = Mathf.Repeat(u, Each) / Each; int n = Mathf.FloorToInt(u / Each);
                float crouch = Bump(v, 0f, 0.3f), air = Bump(v, 0.28f, 0.6f);
                p.squash = 1f - 0.16f * crouch + 0.06f * air; p.offset.y += (0.045f + 0.018f * n) * air; p.lean += 10f * crouch + 6f * air;
                p.armL = new Vector3(30f + 100f * air, 0f, -18f); p.armR = new Vector3(30f + 100f * air, 0f, 18f);
            });
            for (int i = 0; i < Jumps; i++) s.Fx(t + (i + 0.9f) * Each, CampFxKind.Dust, G(spot), 0.25f, 1);
            t += Jumps * Each;
            s.Fx(t - 0.32f, CampFxKind.PotSteam, G(fire), 1.3f);
            s.Part(k, t, t + 1.4f, spot, fire, DollStyle.Stand, CampScenes1.SteamFace); t += 1.4f;
            int c = -1; float shoo = t - 0.5f; var block = SoupGeo.Block(fire, toCam); s.p0 = block;
            if (cook != Nobody)
            {
                c = s.Add(cook);
                s.Part(c, 0f, shoo, block, fire, DollStyle.Stand, StirPose, PropKind.None, Walk);
                s.Part(c, shoo, shoo + 1f, block, spot, DollStyle.Stand, (ref DollPose p, float u, float l) => { OnBlock(ref p); float a = In(u, 0f, 0.2f) * (1f - In(u, l - 0.2f, 0.2f)); p.armR = Lerp(new Vector3(60f, 0f, 6f), new Vector3(100f, 0f, 10f - 50f * Mathf.Sin(u * Mathf.PI * 4f)), a); p.armL = new Vector3(20f, 0f, -40f * a); p.lean += 8f * a; });
                s.Part(c, shoo + 1f, shoo + 3.2f, block, fire, DollStyle.Stand, StirPose);
            }
            s.Part(k, t, t + 0.5f, spot, fire, DollStyle.Laugh); t += 0.5f;
            var away = spot - acr * 0.32f + toCam * 0.22f;
            float wr = Secs(spot, away, CampScenes1.KidRun);
            s.Part(k, t, t + wr, away, away + (away - spot), DollStyle.Laugh, null, PropKind.None, CampScenes1.KidRun).run = true; t += wr;
            s.Part(k, t, t + 0.4f, away, fire, DollStyle.Stand); s.Part(k, t + 0.4f, t + 1f, away, fire, DollStyle.Hop); s.Part(k, t + 1f, t + 1.4f, away, fire, DollStyle.Stand); t += 1.4f;
            if (c >= 0) { var last = s.parts[c][s.parts[c].Count - 1]; last.to = Mathf.Max(last.to, t); } // up there to the scene's end: her next stir goes on from it
            var plan = new Plan { scene = s, done = t };
            plan.frame = q =>
            {
                var f = Hung(fire, level);
                if (c < 0) return f;
                f.ladleBy = c;
                float a = In(q, shoo, 0.2f) * (1f - In(q, shoo + 0.8f, 0.25f));
                var d = (spot - block).normalized; var side = SoupGeo.Across(d);
                var wave = G(block + d * 0.17f + side * (0.07f * Mathf.Sin((q - shoo) * Mathf.PI * 4f)), SoupGeo.BlockTop + 0.2f);
                f.scoop = Vector3.Lerp(StirScoop(fire, q), wave, a);
                return f;
            };
            return plan;
        }

        // ================================================================== B98 (B30.d) a sniff in passing
        /// <summary>B30.d's sniff (three wafts of the hand, the head back, the pats on the belly) from outside the stones.</summary>
        public static Plan Sniff(int walker, Vector2 at, Vector2 fire, Vector2 toCam, float level, float t0)
        {
            toCam = Unit(toCam, Vector2.down); var acr = SoupGeo.Across(toCam);
            var s = new CampScene(CampUse.PotSniff, t0, fire) { holdFocus = true, p0 = SoupGeo.Block(fire, toCam) };
            int m = s.Add(walker);
            var spot = fire - acr * (SoupGeo.StonesR + 0.07f) + toCam * 0.02f;
            float t = Go(s, m, 0f, at, spot, fire, fire, Walk);
            s.Part(m, t, t + CampScenes1.SniffSeconds, spot, fire, DollStyle.Stand, CampScenes1.SniffNodPose);
            s.Fx(t + 0.3f, CampFxKind.PotSteam, G(fire), 0.8f); s.Fx(t + 1.4f, CampFxKind.PotSteam, G(fire), 0.6f);
            t += CampScenes1.SniffSeconds;
            var on = spot - acr * 0.3f + toCam * 0.25f;
            t = Go(s, m, t, spot, on, on + (on - spot), fire, Walk);
            return new Plan { scene = s, done = t, frame = q => Hung(fire, level) };
        }

        // ================================================================== B98 (B30.e adapted) the pot put away
        /// <summary>Where the pot lies upside down: on the fire's side of the stash, out of the way of the pile.</summary>
        public static Vector2 PotAway(Vector2 stash, Vector2 fire) { var d = Unit(fire - stash, Vector2.right); return stash + SoupGeo.Across(d) * 0.24f - d * 0.02f; }

        /// <summary>The empty pot scraped (the cook's arm deep in it, from the block), lifted off with the pole, carried to the stash and set down; the two roll it over
        /// (up on its rim, over, a thump and dust), the cook pats its foot; a kid (if any) brings the bowls and stacks them; the helper folds the poles away.</summary>
        public static Plan Away(int cook, int helper, int kid, Vector2 cookAt, Vector2 helperAt, Vector2 kidAt, Vector2 stash, Vector2 fire, Vector2 toCam, float t0, bool aside = false, float left = 0f, bool onBlock = false)
        {
            toCam = Unit(toCam, Vector2.down); var acr = SoupGeo.Across(toCam);
            if (aside) kid = Nobody;
            var s = new CampScene(CampUse.PotOff, t0, fire) { followReach = 0.6f };
            int c = s.Add(cook); bool two = helper != Nobody; int h = two ? s.Add(helper) : -1; int k = kid != Nobody ? s.Add(kid) : -1;
            var potAt = aside ? PotAside(stash, fire, toCam) : PotAway(stash, fire); var block = SoupGeo.Block(fire, toCam); var foot = block + (block - fire).normalized * 0.09f; s.p0 = block;
            Vector2 A(Vector2 mid) => mid + acr * SoupGeo.CarryHalf; Vector2 B(Vector2 mid) => mid - acr * SoupGeo.CarryHalf;
            float t = 0f, sc0 = -1f, sc1 = -1f; var cAt = cookAt;
            if (!aside)
            {
                cAt = foot;
                if (!onBlock) { t = Go(s, c, 0f, cookAt, foot, fire, fire, Walk); s.Part(c, t, t + 0.5f, block, fire, DollStyle.Stand, StepUp, PropKind.None, 0.2f).poseWalking = true; t += 0.5f; }
                sc0 = t; sc1 = t + 1.8f;
                s.Part(c, t, t + 1.8f, block, fire, DollStyle.Stand, StirPose); t += 1.8f;
                for (int i = 0; i < 3; i++) s.Fx(sc0 + 0.3f + i * 0.55f, CampFxKind.Jolt, G(fire));
                s.Part(c, t, t + 0.4f, foot, fire, DollStyle.Stand, StepDown, PropKind.None, 0.25f).poseWalking = true; t += 0.4f;
            }
            var at0 = fire + toCam * SoupGeo.CarryFront;
            float lift, down, polesDown = -1f, polesTo = -1f, turn;
            if (two)
            {
                float cc = Go(s, c, t, cAt, A(at0), fire, fire, Walk);
                float wh = Secs(helperAt, B(at0), Walk);
                float hh = Go(s, h, Mathf.Max(0f, cc - wh), helperAt, B(at0), fire, fire, Walk);
                t = Mathf.Max(cc, hh); if (cc < t) s.Part(c, cc, t, A(at0), fire, DollStyle.Stand); if (hh < t) s.Part(h, hh, t, B(at0), fire, DollStyle.Stand);
                foreach (var (m, p0) in new[] { (c, A(at0)), (h, B(at0)) }) s.Part(m, t, t + 1f, p0, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => { float q = In(u, 0f, 0.5f); PolePose(ref p, q, q * Mathf.Sin(u * 26f) * 1.2f); });
                lift = t + 0.7f; t += 1f;
                var front = fire + toCam * (SoupGeo.FeetR + 0.2f); var mid = at0;
                var way = new List<Vector2> { front }; way.AddRange(Round(front, potAt, fire, SoupGeo.CarryHalf + 0.17f));
                for (int i = 0; i < way.Count; i++)
                {
                    bool first = i == 0; float sp = first ? CarryWalk * 0.75f : CarryWalk, w = Mathf.Max(0.2f, (way[i] - mid).magnitude / sp);
                    CampPoseFn pose = first ? (ref DollPose p, float u, float l) => { float q = 1f - In(u, l - 0.6f, 0.6f); PolePose(ref p, q, q * Mathf.Sin(u * 24f)); } : PoleWalk(i);
                    foreach (var (m, p1) in new[] { (c, A(way[i])), (h, B(way[i])) }) { var part = s.Part(m, t, t + w, p1, way[i], DollStyle.Stand, pose, PropKind.None, sp); part.poseWalking = true; part.step = first; }
                    t += w; mid = way[i];
                }
                CampPoseFn put = (ref DollPose p, float u, float l) => { float q = In(u, 0f, 0.5f); PolePose(ref p, 0f, 0f); p.armL = Lerp(p.armL, new Vector3(45f, 0f, -5f), q); p.armR = Lerp(p.armR, new Vector3(45f, 0f, 5f), q); p.lean += 30f * Bump(u, 0f, l); p.squash = Mathf.Lerp(1f, 0.84f, Bump(u, 0f, l)); };
                s.Part(c, t, t + 0.9f, A(potAt), potAt, DollStyle.Stand, put); s.Part(h, t, t + 0.9f, B(potAt), potAt, DollStyle.Stand, put);
                down = t + 0.5f; t += 0.9f;
                // in close, and over it goes
                var ca = potAt + acr * 0.115f; var ha = potAt - acr * 0.115f;
                s.Part(c, t, t + 0.7f, ca, potAt, DollStyle.Stand, null, PropKind.None, Walk); s.Part(h, t, t + 0.7f, ha, potAt, DollStyle.Stand, null, PropKind.None, Walk); t += 0.7f;
                turn = aside ? float.MaxValue : t + 0.25f;
                if (!aside) { s.Part(c, t, t + 1.3f, ca, potAt, DollStyle.Stand, HeaveOver); s.Part(h, t, t + 1.3f, ha, potAt, DollStyle.Stand, HeaveOver); t += 1.3f; }
                s.Part(c, t, t + 1.1f, ca, potAt, DollStyle.Stand, PatPot);
                // the helper: the poles, folded and brought back
                var stand = fire + toCam * (SoupGeo.FeetR + 0.07f);
                float hp = Go(s, h, t, ha, stand, fire, fire, Walk);
                s.Part(h, hp, hp + 0.9f, stand, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => PlantPoles(ref p, 0.9f - u, 1.5f)); polesDown = hp + 0.15f; hp += 0.9f;
                var pick = stash + Unit(fire - stash, Vector2.right) * 0.1f;
                hp = Go(s, h, hp, stand, pick, stash, fire, Walk * 0.9f, PropKind.None, (ref DollPose p, float u, float l) => { p.armR = new Vector3(125f, 0f, 14f); p.armL = new Vector3(95f, 0f, 8f); p.lean -= 3f; });
                s.Part(h, hp, hp + 0.6f, pick, stash, DollStyle.Stand, BendGrab); polesTo = hp + 0.25f;
            }
            else
            {
                var stand1 = fire + toCam * (SoupGeo.StonesR + 0.06f);
                t = Go(s, c, t, cAt, stand1, fire, fire, Walk);
                s.Part(c, t, t + 1f, stand1, fire, DollStyle.Stand, (ref DollPose p, float u, float l) => { HugPot(ref p, u, l); float q = Bump(u, 0f, l); p.offset.y += 0.03f * q; p.armL.x += 45f * q; p.armR.x += 45f * q; p.lean += 14f * q; }); lift = t + 0.5f; t += 1f;
                var ca = potAt + acr * 0.115f;
                t = Go(s, c, t, stand1, ca, potAt, fire, CarryWalk, PropKind.None, HugPot); down = t + 0.1f; turn = aside ? float.MaxValue : t + 0.45f;
                if (!aside) { s.Part(c, t, t + 1.5f, ca, potAt, DollStyle.Stand, (ref DollPose p, float u, float l) => HeaveOver(ref p, u - 0.2f, l - 0.2f)); t += 1.5f; }
                s.Part(c, t, t + 1.1f, ca, potAt, DollStyle.Stand, PatPot); polesDown = t; polesTo = t;
            }
            s.Fx(down, CampFxKind.Dust, G(potAt), 0.4f, 2); s.Fx(down, CampFxKind.Jolt, G(potAt));
            if (!aside) s.Fx(turn + 0.75f, CampFxKind.Dust, G(potAt), 0.8f, 4); if (!aside) s.Fx(turn + 0.75f, CampFxKind.Jolt, G(potAt));
            float bowls = t + 0.2f; s.b = bowls;
            if (k >= 0)
            {
                var stack = BowlsAt(potAt, toCam); var ks = stack + (stack - potAt).normalized * 0.075f;
                float w = Secs(kidAt, ks, KidWalk) + 0.3f, k0 = Mathf.Max(0f, t + 1.4f - w); // once the helper has gone for the poles
                float kt = Go(s, k, k0, kidAt, ks, stack, fire, KidWalk, PropKind.BowlEmpty);
                s.Part(k, kt, kt + 0.9f, ks, stack, DollStyle.Stand, BendGrab, PropKind.BowlEmpty); bowls = kt + 0.45f; s.b = bowls; s.Fx(bowls, CampFxKind.Dust, G(stack), 0.3f, 1);
                s.Part(k, kt + 0.9f, kt + 1.4f, ks, stack, DollStyle.Hop); s.Part(k, kt + 1.4f, kt + 1.8f, ks, stack, DollStyle.Stand);
            }
            var plan = new Plan { scene = s, done = aside ? down : turn + 0.75f };
            plan.frame = q =>
            {
                var f = Hung(fire, left);
                f.polesBy = two ? 1 : 0; f.bowls = !aside && q >= bowls; f.block = q < lift;
                f.open = 1f - In(q, polesDown, 0.5f); f.polesHeld = q >= polesDown + 0.5f && q < polesTo;
                if (q >= sc0 && q < sc1) { f.ladleBy = 0; f.scoop = StirScoop(fire, (q - sc0) * 1.6f) + Vector3.down * 0.045f; }
                if (q < lift) { if (sc0 >= 0f && q >= sc0) f.pot += G(acr * (0.006f * Mathf.Sin(q * 11f) * (q < sc1 ? 1f : Mathf.Exp(-(q - sc1) / 0.3f)))); }
                else if (q < down) { f.onPole = true; f.pole = two; }
                else
                {
                    float u = Mathf.Clamp01((q - turn) / 0.75f), e = u < 0.55f ? 90f * Smooth(u / 0.55f) : 90f + 90f * Mathf.Pow((u - 0.55f) / 0.45f, 2f); // up onto its rim, then it falls over by itself
                    f.turn = e; f.pot = G(potAt, 0.03f * Mathf.Sin(u * Mathf.PI)); f.pole = two && q < down + 0.2f;
                }
                return f;
            };
            return plan;
        }

        /// <summary>Spit night: where the kept pot stands, still full: to the front, on the side away from the stash.</summary>
        public static Vector2 PotAside(Vector2 stash, Vector2 fire, Vector2 toCam) { var a = SoupGeo.Across(toCam); if (Vector2.Dot(stash - fire, a) > 0f) a = -a; return fire + a * 0.3f + toCam * 0.32f; }

        /// <summary>The bowls' place beside the pot that is put away: to the front, so the stack shows.</summary>
        public static Vector2 BowlsAt(Vector2 potAt, Vector2 toCam) => potAt + (toCam - SoupGeo.Across(toCam)).normalized * 0.12f;

        /// <summary>Hands under the rim, a heave up (0.45 s), the push, and the jump back from the thump.</summary>
        static void HeaveOver(ref DollPose p, float t, float len)
        {
            float bend = In(t, 0f, 0.25f) * (1f - In(t, 0.4f, 0.3f)), push = Bump(t, 0.45f, 0.45f), jump = Bump(t, 1.0f, 0.22f);
            p.lean += 30f * bend + 12f * push - 8f * jump; p.squash = Mathf.Lerp(1f, 0.84f, bend); p.offset.y += 0.015f * jump;
            float x = Mathf.Lerp(Mathf.Lerp(30f, 45f, bend), 92f, In(t, 0.35f, 0.35f)) * (1f - 0.6f * In(t, 0.95f, 0.2f));
            p.armL = new Vector3(x, 0f, -6f - 25f * jump); p.armR = new Vector3(x, 0f, 6f + 25f * jump);
        }

        static void PatPot(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.2f) * (1f - In(t, len - 0.25f, 0.25f)), pat = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 3f));
            p.lean += 14f * k; p.armR = Lerp(p.armR, new Vector3(48f + 16f * pat, 0f, 0f), k);
        }
    }
}
