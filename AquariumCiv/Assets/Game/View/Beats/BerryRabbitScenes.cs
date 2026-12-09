// #430 (docs/design/animation-specs.md B17, signed off 2026-12-01): the small scenes for berries and rabbits as pure builders. B17.a (the
// berry kid) is CampScenes5.BerryWipe. Here: B17.b the songbird shooed off the bush being picked, B17.c the drying mat (the spread in late
// summer, the sack to the stash in autumn), B17.d the rabbit snare (set at dusk, checked the next morning). Pure (Mathf, Vector2/3, DollPose,
// the beat kit), so EditMode tests and Tools/AnimBench (its clips name the poses through PoseOf) step the same code. View/CampLife.Berries.cs
// picks who and when and draws the bird, the mat, the patch and the stake. Every number [est] unless the spec gives it.
using UnityEngine;
using static AquariumCiv.View.CampPose;

namespace AquariumCiv.View
{
    public static class BerryRabbitScenes
    {
        const int Nobody = VillageScenes.Nobody;
        const float Walk = CampScenes1.Walk;
        static float WalkTime(Vector2 a, Vector2 b, float speed) => Mathf.Clamp((b - a).magnitude / speed + 0.25f, 0.4f, 9f);
        static Vector2 Unit(Vector2 v, Vector2 fallback) => v.sqrMagnitude > 1e-6f ? v.normalized : fallback;
        public static Vector2 Rot(Vector2 v, float deg) { float r = deg * Mathf.Deg2Rad, c = Mathf.Cos(r), s = Mathf.Sin(r); return new Vector2(v.x * c - v.y * s, v.x * s + v.y * c); }

        // ================================================================== shared poses (named for AnimBench: PoseOf)
        /// <summary>Kneeling at the ground (squash 0.72, down 0.03, a lean in), easing in over 0.3 s.</summary>
        public static void KneelPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f);
            p.squash = Mathf.Lerp(p.squash, 0.72f, k); p.offset.y -= 0.03f * k; p.lean += 18f * k;
        }

        /// <summary>Up from the kneel (0.5 s).</summary>
        public static void StandUpPose(ref DollPose p, float t, float len)
        {
            float k = 1f - In(t, 0f, Mathf.Min(0.5f, len));
            p.squash = Mathf.Lerp(p.squash, 0.72f, k); p.offset.y -= 0.03f * k; p.lean += 18f * k;
        }

        public static void NodPose(ref DollPose p, float t, float len) { p.lean += 12f * Bump(t, 0f, Mathf.Min(0.5f, len)); }

        // ================================================================== B17.b the songbird
        /// <summary>B17.b: the bird's flight in (s), the gatherer's notice, the shoo's start, its length (two flaps, 0.5 s), how high it flies up
        /// (0.15 u) and how wide and long its one circle is, the drop back, the slump (0.5 s), how long it stays on the bush and its flight off.</summary>
        public const float BirdIn = 1.2f, NoticeAt = 1.4f, ShooAt = 1.7f, ShooLen = 0.5f, BirdUp = 0.15f, CircleR = 0.1f, UpLen = 0.35f,
            CircleLen = 1.8f, DownLen = 0.4f, SlumpLen = 0.5f, SlumpHold = 0.7f, BirdStays = 3.4f, BirdOut = 1.2f;
        /// <summary>The bird answers the first flap (≤ 0.2 s: P2).</summary>
        public const float FlapHit = ShooAt + ShooLen * 0.25f, BirdGoes = FlapHit + 0.05f;
        public const float BirdBack = BirdGoes + UpLen + CircleLen + DownLen;
        public const float SlumpAt = BirdBack;
        public const float BirdLeaves = SlumpAt + SlumpLen + SlumpHold + BirdStays, BirdEnd = BirdLeaves + BirdOut;

        /// <summary>B17.b: where the songbird is <paramref name="u"/> s after its flight in began, as an offset from its perch on the bush (box
        /// units; y up). <paramref name="toCam"/>: the way to the camera (it comes in and leaves across the view). <paramref name="flying"/>: wings
        /// beating; <paramref name="shown"/>: on view.</summary>
        public static Vector3 BirdAt(float u, Vector2 toCam, out bool flying, out bool shown)
        {
            toCam = Unit(toCam, Vector2.down);
            var across = new Vector2(-toCam.y, toCam.x);
            var from = new Vector3(across.x * 0.45f, 0.3f, across.y * 0.45f);
            var away = new Vector3(-across.x * 0.5f, 0.35f, -across.y * 0.5f);
            shown = u >= 0f && u < BirdEnd; flying = false;
            if (!shown) return u < 0f ? from : away;
            if (u < BirdIn) { flying = true; float k = Smooth(u / BirdIn); return Vector3.Lerp(from, Vector3.zero, k) + Vector3.up * 0.04f * Mathf.Sin(k * Mathf.PI); }
            if (u < BirdGoes) return u < NoticeAt ? Vector3.up * (0.004f * Mathf.Max(0f, Mathf.Sin(u * 5f))) : Vector3.zero; // small hops on the twigs, pecking; still once it is seen
            // one circle: up 0.15 u (it starts the circle on the camera's side), round once, back down onto the perch
            var c0 = new Vector3(toCam.x * CircleR, BirdUp, toCam.y * CircleR);
            float a0 = Mathf.Atan2(toCam.y, toCam.x);
            if (u < BirdGoes + UpLen) { flying = true; return Vector3.Lerp(Vector3.zero, c0, Smooth((u - BirdGoes) / UpLen)); }
            if (u < BirdGoes + UpLen + CircleLen)
            {
                flying = true;
                float a = a0 + Mathf.PI * 2f * Smooth((u - BirdGoes - UpLen) / CircleLen);
                return new Vector3(Mathf.Cos(a) * CircleR, BirdUp + 0.015f * Mathf.Sin(a * 2f), Mathf.Sin(a) * CircleR);
            }
            if (u < BirdBack) { flying = true; return Vector3.Lerp(c0, Vector3.zero, Smooth((u - BirdGoes - UpLen - CircleLen) / DownLen)); }
            if (u < BirdLeaves) return Vector3.up * (0.004f * Mathf.Max(0f, Mathf.Sin(u * 5f)));
            flying = true;
            float o = Smooth((u - BirdLeaves) / BirdOut);
            return Vector3.Lerp(Vector3.zero, away, o);
        }

        /// <summary>B17.b: the gatherer stops and looks at the bird (a small lean back, the arms half down).</summary>
        public static void NoticePose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.2f);
            p.lean = Mathf.Lerp(p.lean, -6f, k); p.armL = Lerp(p.armL, new Vector3(30f, 0f, -12f), k); p.armR = Lerp(p.armR, new Vector3(30f, 0f, 12f), k);
            p.extend = false;
        }

        /// <summary>B17.b: the shoo: both arms up in front and flapped out to the sides (z ∓90) twice in 0.5 s; the hit at the first flap's top.</summary>
        public static void ShooPose(ref DollPose p, float t, float len)
        {
            float flap = 0.5f - 0.5f * Mathf.Cos(Mathf.Clamp01(t / ShooLen) * 2f * Mathf.PI * 2f); // 0 → 1 → 0 → 1 → 0, two flaps
            float k = In(t, 0f, 0.08f) * (1f - In(t, len - 0.1f, 0.1f));
            // the spec's z ∓90 read as a flap: the arms swing up and out (x 30 → 125, z ∓15 → ∓55) and back, twice, a little lean in
            p.armL = Lerp(p.armL, new Vector3(Mathf.Lerp(30f, 125f, flap), 0f, Mathf.Lerp(-15f, -55f, flap)), k);
            p.armR = Lerp(p.armR, new Vector3(Mathf.Lerp(30f, 125f, flap), 0f, Mathf.Lerp(15f, 55f, flap)), k);
            p.lean = Mathf.Lerp(p.lean, 8f, k); p.offset.y += 0.008f * flap * k;
            p.hit = Mathf.Abs(t - ShooLen * 0.25f) < 0.04f ? 1f : 0f;
            p.extend = false;
        }

        /// <summary>B17.b: watching it go round (the head and the body turn after the bird, the arms still half up).</summary>
        public static void WatchPose(ref DollPose p, float t, float len)
        {
            p.lean = Mathf.Lerp(p.lean, -12f, In(t, 0f, 0.3f));
            p.yaw += 25f * Mathf.Sin(Mathf.Clamp01((t - UpLen) / CircleLen) * Mathf.PI * 2f);
            p.armL = new Vector3(40f, 0f, -30f); p.armR = new Vector3(40f, 0f, 30f);
            p.extend = false;
        }

        /// <summary>B17.b's end beat: the arms drop and the shoulders slump (0.5 s), held a moment.</summary>
        public static void SlumpPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, SlumpLen);
            p.armL = Lerp(new Vector3(40f, 0f, -30f), new Vector3(4f, 0f, -4f), k); p.armR = Lerp(new Vector3(40f, 0f, 30f), new Vector3(4f, 0f, 4f), k);
            p.lean = Mathf.Lerp(-12f, 14f, k); p.squash = Mathf.Lerp(1f, 0.93f, k); p.offset.y -= 0.004f * k;
            p.extend = false;
        }

        /// <summary>
        /// B17.b: a songbird (0.02 u) lands on the bush the gatherer <paramref name="g"/> picks; they shoo it (two flaps, 0.5 s); it flies up
        /// 0.15 u, circles once and lands back; their arms drop (the slump). <paramref name="lead"/> s of picking first (the cheat walks them in:
        /// <paramref name="gAt"/> to <paramref name="stand"/>; 0 for a gatherer already at it). <see cref="CampScene.c"/>: the bird's clock zero;
        /// <see cref="CampScene.p0"/> the perch (x, z) and <see cref="CampScene.d"/> its height over the ground; <see cref="CampScene.a"/> the
        /// first flap's hit, <see cref="CampScene.b"/> the bird back on the bush.
        /// </summary>
        public static CampScene Songbird(int g, Vector2 gAt, Vector2 stand, Vector2 bush, float perchH, Vector2 toCam, float lead, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.SongbirdShoo, t0, bush) { holdFocus = true };
            int m = s.Add(g);
            float t = 0f;
            if ((gAt - stand).magnitude > 0.03f) { t = WalkTime(gAt, stand, Walk); s.Part(m, 0f, t, stand, bush, DollStyle.Stand, null, PropKind.None, Walk); }
            if (lead > 0f) { s.Part(m, t, t + lead, stand, bush, DollStyle.PickBerry, null, PropKind.Basket); }
            float c = Mathf.Max(0f, t + lead - BirdIn); // the bird lands as the lead's picking ends
            if (lead > 0f) s.Part(m, t + lead, c + NoticeAt, stand, bush, DollStyle.PickBerry, null, PropKind.Basket);
            s.c = c;
            var perch = bush + toCam * 0.03f;
            s.p0 = perch; s.d = perchH;
            s.Part(m, c + NoticeAt, c + ShooAt, stand, perch, DollStyle.Stand, NoticePose, PropKind.None);
            s.Part(m, c + ShooAt, c + ShooAt + ShooLen, stand, perch, DollStyle.Stand, ShooPose, PropKind.None);
            s.Fx(c + BirdGoes, CampFxKind.BushSway, new Vector3(bush.x, 0f, bush.y));
            s.Part(m, c + ShooAt + ShooLen, c + SlumpAt, stand, perch, DollStyle.Stand, (ref DollPose p, float u, float l) => WatchPose(ref p, u + ShooAt + ShooLen - BirdGoes, l), PropKind.None);
            s.Part(m, c + SlumpAt, c + SlumpAt + SlumpLen + SlumpHold, stand, perch, DollStyle.Stand, SlumpPose, PropKind.None);
            s.Fx(c + BirdBack, CampFxKind.BushSway, new Vector3(bush.x, 0f, bush.y), 0.5f);
            s.a = c + FlapHit; s.b = c + BirdBack;
            // the bird's own end (it stays a while, then flies off): a still part for the gatherer, back at the pick, carries the scene's length
            s.Part(m, c + SlumpAt + SlumpLen + SlumpHold, c + BirdEnd, stand, bush, DollStyle.PickBerry, null, PropKind.Basket);
            return s;
        }

        // ================================================================== B17.c the drying mat
        /// <summary>B17.c: the hide mat's size (box units, long side across the camera's view), how far from the tent's middle it lies.</summary>
        public const float MatW = 0.16f, MatD = 0.1f;
        /// <summary>B17.c: the spread: the tip (the berries land at <see cref="TipHit"/>), the kneel and the spread (2 s, arms x 50 ↔ 70 side to
        /// side); the sack: three scoops, the carry, the set-down.</summary>
        public const float TipLen = 1.2f, TipHit = 0.6f, SpreadLen = 2f, ScoopLen = 0.6f, Scoops = 3, SetDownLen = 0.7f;

        /// <summary>B17.c: where the mat lies: off the tent (or the home's door) on the camera's side, a little to the side so the tent never
        /// hides it and it never lies in the door's way.</summary>
        public static Vector2 MatSpot(Vector2 centre, float r, Vector2 toCam) => centre + Rot(Unit(toCam, Vector2.down), 35f) * (r + MatD * 0.5f + 0.06f);

        /// <summary>B17.c: tipping the basket onto the mat (B5.a's tip: lean 35, the arms out front, the basket tilted over), the hit at <see cref="TipHit"/>.</summary>
        public static void TipPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.35f) * (1f - In(t, len - 0.3f, 0.3f));
            float pour = Bump(t, TipHit - 0.25f, 0.6f);
            p.lean += 32f * k; p.squash = Mathf.Lerp(1f, 0.92f, k);
            p.armL = Lerp(p.armL, new Vector3(85f + 25f * pour, 0f, -14f), k); p.armR = Lerp(p.armR, new Vector3(85f + 25f * pour, 0f, 14f), k);
            p.extend = false;
        }

        /// <summary>B17.c: kneeling at the mat, spreading the berries with both hands: arms x 50 ↔ 70, side to side (1 Hz).</summary>
        public static void SpreadPose(ref DollPose p, float t, float len)
        {
            KneelPose(ref p, t, len);
            float k = In(t, 0f, 0.3f) * (1f - In(t, len - 0.25f, 0.25f));
            float sw = Mathf.Sin(t * Mathf.PI * 2f);
            p.armL = Lerp(p.armL, new Vector3(60f - 10f * sw, 0f, -14f + 18f * sw), k);
            p.armR = Lerp(p.armR, new Vector3(60f + 10f * sw, 0f, 14f + 18f * sw), k);
            p.lean += 10f * k; p.roll += 4f * sw * k;
            p.extend = false;
        }

        /// <summary>B17.c (autumn): kneeling, a scoop of dried berries into the sack (arm x 50 → 100), one per <see cref="ScoopLen"/>.</summary>
        public static void ScoopPose(ref DollPose p, float t, float len)
        {
            KneelPose(ref p, t, len);
            float c = Mathf.Repeat(t, ScoopLen) / ScoopLen;
            float k = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f));
            p.armR = Lerp(p.armR, new Vector3(Mathf.Lerp(50f, 100f, Mathf.Sin(c * Mathf.PI)), 0f, 10f), k);
            p.armL = Lerp(p.armL, new Vector3(70f, 0f, -18f), k); // the sack held open
            p.lean += 12f * k;
            p.extend = false;
        }

        /// <summary>B17.c: the sack set down at the stash (lean 30, 0.7 s).</summary>
        public static void SetDownPose(ref DollPose p, float t, float len)
        {
            float k = Bump(t, 0f, len);
            p.lean += 30f * k; p.squash = Mathf.Lerp(1f, 0.9f, k);
            p.armL = Lerp(p.armL, new Vector3(70f, 0f, -12f), k); p.armR = Lerp(p.armR, new Vector3(70f, 0f, 12f), k);
        }

        /// <summary>
        /// B17.c late summer: a gatherer <paramref name="g"/> carries a basket to the mat at <paramref name="mat"/>, tips it out (the berries a
        /// heap at <see cref="CampScene.a"/>), kneels and spreads them with both hands (the patch full at <see cref="CampScene.b"/>), stands
        /// and nods at it.
        /// </summary>
        public static CampScene DryingSpread(int g, Vector2 gAt, Vector2 mat, Vector2 toCam, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.DryingMat, t0, mat) { holdFocus = true, kind = 0 };
            int m = s.Add(g);
            var stand = mat + Rot(toCam, 75f) * (MatW * 0.5f + 0.06f); // at its end as the camera sees it: the body never hides the patch
            float t = WalkTime(gAt, stand, Walk);
            s.Part(m, 0f, t, stand, mat, DollStyle.Stand, null, PropKind.Basket, Walk);
            s.Part(m, t, t + TipLen, stand, mat, DollStyle.Stand, TipPose, PropKind.Basket);
            s.a = t + TipHit;
            t += TipLen;
            s.Part(m, t, t + SpreadLen, stand, mat, DollStyle.Stand, SpreadPose);
            t += SpreadLen;
            s.b = t;
            s.Part(m, t, t + 0.5f, stand, mat, DollStyle.Stand, StandUpPose); t += 0.5f;
            s.Part(m, t, t + 0.8f, stand, mat, DollStyle.Stand, NodPose); t += 0.8f;
            return s;
        }

        /// <summary>
        /// B17.c autumn: the dried berries go into a <c>Sack</c> (three scoops; the patch gone at <see cref="CampScene.b"/>), carried on the
        /// shoulder to the stash <paramref name="pile"/> and set down (<see cref="CampScene.c"/>): the winter food.
        /// </summary>
        public static CampScene DryingSack(int g, Vector2 gAt, Vector2 mat, Vector2 pile, Vector2 toCam, float t0)
        {
            toCam = Unit(toCam, Vector2.down);
            var s = new CampScene(CampUse.DryingMat, t0, mat) { holdFocus = false, kind = 1, followReach = 1.2f };
            int m = s.Add(g);
            var stand = mat + Rot(toCam, 75f) * (MatW * 0.5f + 0.06f);
            float t = WalkTime(gAt, stand, Walk);
            s.Part(m, 0f, t, stand, mat, DollStyle.Stand, null, PropKind.Sack, Walk);
            s.a = t + 0.3f;
            float scoop = ScoopLen * Scoops + 0.3f;
            s.Part(m, t, t + scoop, stand, mat, DollStyle.Stand, ScoopPose, PropKind.Sack);
            t += scoop;
            s.b = t - 0.2f;
            s.Part(m, t, t + 0.5f, stand, mat, DollStyle.Stand, StandUpPose, PropKind.Sack).slot = PropSlot.Shoulder; t += 0.5f;
            var at = pile + Unit(stand - pile, toCam) * 0.12f;
            float w = WalkTime(stand, at, Walk);
            s.Part(m, t, t + w, at, pile, DollStyle.Stand, null, PropKind.Sack, Walk).slot = PropSlot.Shoulder; t += w;
            s.Part(m, t, t + SetDownLen, at, pile, DollStyle.Stand, SetDownPose, PropKind.Sack);
            s.c = t + SetDownLen * 0.5f;
            s.Fx(s.c, CampFxKind.Dust, new Vector3(pile.x, 0.01f, pile.y), 0.4f);
            t += SetDownLen;
            s.Part(m, t, t + 0.6f, at, pile, DollStyle.Stand, NodPose); t += 0.6f;
            return s;
        }

        // ================================================================== B17.d rabbit snares
        /// <summary>B17.d: the set's fiddle at the loop (1.5 s), the lift of the loop at the check, the hold-up (1.2 s, B6), the reset.</summary>
        public const float FiddleLen = 1.5f, LiftLen = 0.8f, HoldUpLen = 1.2f, ResetLen = 1f, StakeH = 0.03f;
        /// <summary>The stake goes in this far into the fiddle.</summary>
        public const float StakeIn = 0.3f;

        /// <summary>B17.d: kneeling at the run, both hands at the ground fiddling with the loop (small quick moves, 5 Hz).</summary>
        public static void FiddlePose(ref DollPose p, float t, float len)
        {
            KneelPose(ref p, t, len);
            float k = In(t, 0f, 0.3f) * (1f - In(t, len - 0.25f, 0.25f));
            float j = Mathf.Sin(t * 5f * Mathf.PI * 2f), j2 = Mathf.Sin(t * 5f * Mathf.PI * 2f + 1.7f);
            p.armL = Lerp(p.armL, new Vector3(55f + 6f * j, 0f, -10f + 6f * j2), k);
            p.armR = Lerp(p.armR, new Vector3(55f + 6f * j2, 0f, 10f + 6f * j), k);
            p.lean += 16f * k;
            p.extend = false;
        }

        /// <summary>B17.d: kneeling, the loop lifted (both hands down to it, then up to the chest), the hit as it leaves the ground.</summary>
        public static void LiftLoopPose(ref DollPose p, float t, float len)
        {
            KneelPose(ref p, t, len);
            float down = In(t, 0f, 0.3f), up = In(t, 0.4f, 0.3f);
            p.armL = Lerp(p.armL, Vector3.Lerp(new Vector3(50f, 0f, -10f), new Vector3(95f, 0f, -10f), up), down);
            p.armR = Lerp(p.armR, Vector3.Lerp(new Vector3(50f, 0f, 10f), new Vector3(95f, 0f, 10f), up), down);
            p.lean += Mathf.Lerp(20f, 4f, up) * down;
            p.extend = false;
        }

        /// <summary>B17.d: an empty loop: the hunter (still kneeling) shrugs (B6's shrug).</summary>
        public static void KneelShrugPose(ref DollPose p, float t, float len) { HuntBeats.Shrug.Apply(ref p, t); KneelPose(ref p, t + 1f, len); }

        /// <summary>B17.d: the B6 hold-up of the catch (the arm high, the rabbit by the scruff), up from the kneel.</summary>
        public static void HoldUpPose(ref DollPose p, float t, float len)
        {
            StandUpPose(ref p, t, len);
            float k = In(t, 0f, 0.3f);
            p.armR = Lerp(p.armR, new Vector3(150f, 0f, 10f), k); p.armL = Lerp(p.armL, new Vector3(0f, 0f, -30f), k);
            p.lean -= 10f * k;
            p.extend = false;
        }

        /// <summary>B17.d: where the hunter kneels at the snare: beside it as the camera sees it, facing it.</summary>
        public static Vector2 SnareStand(Vector2 snare, Vector2 toCam) => snare + Rot(Unit(toCam, Vector2.down), 70f) * 0.07f;

        /// <summary>
        /// B17.d dusk: the hunter <paramref name="h"/> walks to the rabbit run at <paramref name="snare"/> (the meadow's edge), kneels and sets
        /// the loop (a 1.5 s fiddle, both hands at the ground: the stake and loop stand from <see cref="CampScene.a"/>), stands and walks off
        /// toward <paramref name="back"/>.
        /// </summary>
        public static CampScene SnareSet(int h, Vector2 hAt, Vector2 snare, Vector2 back, Vector2 toCam, float t0)
        {
            var s = new CampScene(CampUse.SnareSet, t0, snare) { holdFocus = true };
            int m = s.Add(h);
            var stand = SnareStand(snare, toCam);
            float t = WalkTime(hAt, stand, Walk);
            s.Part(m, 0f, t, stand, snare, DollStyle.Stand, null, PropKind.None, Walk);
            s.Part(m, t, t + FiddleLen, stand, snare, DollStyle.Stand, FiddlePose);
            s.a = t + StakeIn;
            s.Fx(s.a, CampFxKind.Dust, new Vector3(snare.x, 0.005f, snare.y), 0.25f);
            t += FiddleLen;
            s.Part(m, t, t + 0.5f, stand, snare, DollStyle.Stand, StandUpPose); t += 0.5f;
            s.Part(m, t, t + 0.6f, stand, snare, DollStyle.Stand, NodPose); t += 0.6f;
            var off = stand + Unit(back - stand, toCam) * 0.25f;
            s.Part(m, t, t + WalkTime(stand, off, Walk), off, back, DollStyle.Stand, null, PropKind.None, Walk);
            return s;
        }

        /// <summary>
        /// B17.d the next morning: the hunter kneels at the snare and lifts the loop (<see cref="CampScene.a"/>). Empty (2 in 3): a shrug and
        /// the loop reset. <paramref name="caught"/>: a rabbit, held up 1.2 s (B6's hold-up) and carried home on the shoulder to
        /// <paramref name="home"/> (B6). <see cref="CampScene.kind"/> 1 for a catch; <see cref="CampScene.b"/>: the loop set again (empty) or
        /// the rabbit out of it (caught).
        /// </summary>
        public static CampScene SnareCheck(int h, Vector2 hAt, Vector2 snare, Vector2 home, bool caught, Vector2 toCam, float t0)
        {
            var s = new CampScene(CampUse.SnareCheck, t0, snare) { holdFocus = !caught, kind = caught ? 1 : 0, followReach = caught ? 1.2f : 0.6f };
            int m = s.Add(h);
            var stand = SnareStand(snare, toCam);
            float t = WalkTime(hAt, stand, Walk);
            s.Part(m, 0f, t, stand, snare, DollStyle.Stand, null, PropKind.None, Walk);
            s.Part(m, t, t + LiftLen, stand, snare, DollStyle.Stand, LiftLoopPose, caught ? PropKind.None : PropKind.None);
            s.a = t + 0.45f;
            t += LiftLen;
            if (!caught)
            {
                s.Part(m, t, t + 1.6f, stand, snare, DollStyle.Stand, KneelShrugPose); t += 1.6f;
                s.Part(m, t, t + ResetLen, stand, snare, DollStyle.Stand, FiddlePose); t += ResetLen;
                s.b = t - 0.3f;
                s.Part(m, t, t + 0.5f, stand, snare, DollStyle.Stand, StandUpPose); t += 0.5f;
                return s;
            }
            s.b = t;
            s.Part(m, t, t + HoldUpLen, stand, stand + Unit(toCam, Vector2.down), DollStyle.Stand, HoldUpPose, PropKind.Rabbit); t += HoldUpLen;
            var at = home + Unit(stand - home, toCam) * 0.3f;
            s.Part(m, t, t + WalkTime(stand, at, Walk), at, home, DollStyle.Stand, null, PropKind.Rabbit, Walk).slot = PropSlot.Shoulder;
            return s;
        }

        // ================================================================== AnimBench: the poses by name
        public static CampPoseFn PoseOf(string name) => name switch
        {
            "Kneel" => KneelPose, "StandUp" => StandUpPose, "Nod" => NodPose,
            "Notice" => NoticePose, "Shoo" => ShooPose, "WatchBird" => (ref DollPose p, float u, float l) => WatchPose(ref p, u + ShooAt + ShooLen - BirdGoes, l), "Slump" => SlumpPose,
            "TipOnMat" => TipPose, "Spread" => SpreadPose, "Scoop" => ScoopPose, "SetDown" => SetDownPose,
            "Fiddle" => FiddlePose, "LiftLoop" => LiftLoopPose, "KneelShrug" => KneelShrugPose, "HoldUpCatch" => HoldUpPose,
            _ => null,
        };
    }
}
