// #878 (B91.a and B91.b, docs/design/animation-specs.md, signed off by the owner 2026-12-09 with B91.11's option B: the chimney smokehouse):
// people use the smokehouse, as pure CampScene builders on B86's kit (HouseUse, HouseThing, HousePieceScenes.Who). In the town the catch goes to
// the fish table (not the camp's rack): the smoker splits the fish and salts them from the salt barrel, carries them to the hearth hatch on the
// chimney's front and hangs them on its rods, feeds the hearth (an alder log, then chips: the chimney's smoke thickens) and fans it, checks a fish
// (a thumb, a sniff, a nod), takes the smoked ones down into the basket; a hunter hangs meat strips beside the fish; the berries dry on the trays
// in the slatted lean-to (no ladder in B). Life: a kid sneaks a fish, kids watch the tall plume (B: no low smoke to run through), the warm wall
// at the chimney's foot, a smoked fish shared, the smell sniffed, the pup at the fish table. Every spot comes from the director (a
// SmokeTanLot and SmokehouseB's lot numbers); every pose is a named static method, so the AnimBench clips (Tools/AnimBench/clips/878-smoke-*,
// written by Tools/AnimBench.Tests/SmokeTanClipTests) step the same timelines. Every number [est] until the AnimLab sign-off.
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;
using Who = AquariumCiv.View.HousePieceScenes.Who;
using SH = AquariumCiv.View.SmokehouseB;

namespace AquariumCiv.View
{
    public static class SmokehouseScenes
    {
        /// <summary>The fx count base, so these effects never read as another kit's (house pieces 300, market parts 400, shop 500, church bell 600).</summary>
        public const int FxBase = 700;
        internal static void Do(CampScene s, float t, SmokeTanFx what, Vector3 at, int member = -1, float value = 0f) =>
            s.Fx(t, CampFxKind.Village, at, value, FxBase + (int)what, CampAnchor.Ground, member);
        /// <summary>The smokehouse / tannery effect an fx carries (None: not one of these).</summary>
        public static SmokeTanFx FxOf(CampFx f) => f.kind == CampFxKind.Village && f.count >= FxBase && f.count < FxBase + 100 ? (SmokeTanFx)(f.count - FxBase) : SmokeTanFx.None;
        internal static Vector2 G2(Vector3 v) => new Vector2(v.x, v.z);
        internal static float Hit(float t, float at) => t >= at && t < at + 0.1f ? 1f : 0f;

        /// <summary>a.2: fish split per catch (3-5); a.4: one hangs every 0.8 s; a.7: one comes down every 0.75 s.</summary>
        public const int MinFish = 3, MaxFish = 5;
        /// <summary>a.5: the smoke stays thick this long after the feed (the puff rate x2).</summary>
        public const float ThickFor = 10f;
        /// <summary>The hatch's hook <paramref name="i"/> of <paramref name="n"/> on a rod at height <paramref name="h"/> (lot units, x, h, z).</summary>
        public static Vector3 Hook(SmokeTanLot lot, int i, int n, float h)
        {
            float span = SH.RodHalf * 1.6f, x = n <= 1 ? 0f : -span * 0.5f + span * i / (n - 1);
            return lot.At3(SH.Hatch.x + x, h, SH.Hatch.y - 0.012f);
        }
        static Vector3 OnTable(SmokeTanLot lot, int i, int n) { float x = n <= 1 ? 0f : -0.035f + 0.07f * i / (n - 1); return lot.At3(SH.Table.x + x, SH.TableTop + 0.004f, SH.Table.y); }

        // ================================================================== the poses (named for AnimBench)
        /// <summary>a.1: the basket set down at the table (arms x 40 → 10, bent; the hit: it lands and jolts).</summary>
        public static void SetBasketPose(ref DollPose p, float t, float len)
        {
            float d = Bump(t, 0f, len), k = In(t, 0.1f, 0.35f);
            p.lean += 30f * d; p.squash -= 0.08f * d;
            p.armR = Lerp(new Vector3(40f, 0f, 10f), new Vector3(10f, 0f, 10f), k); p.armL = new Vector3(p.armR.x, 0f, -10f);
            p.hit = Hit(t, 0.45f);
        }
        /// <summary>a.2: a fish from the basket at the smoker's side (bent, the arm down x 20), up and laid on the table (x 72; the hit).</summary>
        public static void TakeFishPose(ref DollPose p, float t, float len)
        {
            float down = Bump(t, 0f, 0.55f), up = In(t, 0.35f, 0.25f) * (1f - In(t, len - 0.15f, 0.15f) * 0.5f);
            p.lean += 32f * down + 14f * up; p.yaw -= 35f * down;
            p.armR = Lerp(Lerp(new Vector3(25f, 0f, 10f), new Vector3(15f, 0f, -20f), down), new Vector3(72f, 0f, -4f), up);
            p.armL = new Vector3(40f, 0f, -10f); p.hit = Hit(t, 0.62f);
        }
        /// <summary>a.2 (new: the split): three quick strokes over the fish (the right arm x 100 ↔ 70 at 3 Hz for 1 s), the left hand holding it;
        /// the last stroke is the hit (the fish pops open: two halves).</summary>
        public static void SplitPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.12f) * (1f - In(t, len - 0.1f, 0.1f));
            p.lean += 18f * k;
            p.armR = Lerp(new Vector3(72f, 0f, -4f), new Vector3(85f + 15f * Mathf.Cos(t * 3f * Mathf.PI * 2f), 0f, -6f), k);
            p.armL = Lerp(p.armL, new Vector3(62f, 0f, -14f), k); p.hit = Hit(t, len - 0.2f);
        }
        /// <summary>a.3: a hand into the salt barrel (bent, x 40; the hit at the salt).</summary>
        public static void SaltDipPose(ref DollPose p, float t, float len)
        {
            float d = Bump(t, 0f, len);
            p.lean += 30f * d; p.armR = Lerp(new Vector3(25f, 0f, 10f), new Vector3(42f, 0f, 2f), d); p.hit = Hit(t, len * 0.45f);
        }
        /// <summary>a.3: the salt sprinkled over the split fish (B17.c's spread at half the swing: the arm out x 70, swept side to side at 2 Hz).</summary>
        public static void SprinklePose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f));
            p.lean += 14f * k; p.armR = Lerp(new Vector3(25f, 0f, 10f), new Vector3(70f, 0f, 18f * Mathf.Sin(t * 2f * Mathf.PI * 2f)), k);
            p.armL = new Vector3(20f, 0f, -12f);
        }
        /// <summary>a.4: the empty basket picked up off the ground (bent 35, both arms x 20 → 45).</summary>
        public static void PickBasketPose(ref DollPose p, float t, float len)
        {
            float d = Bump(t, 0f, len), k = In(t, len * 0.45f, len * 0.4f);
            p.lean += 34f * d; var a = Lerp(new Vector3(20f, 0f, 10f), new Vector3(45f, 0f, 10f), k); p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z);
        }
        /// <summary>a.4: a split fish off the table into the basket on the chest (x 72 → 40).</summary>
        public static void GatherFishPose(ref DollPose p, float t, float len)
        {
            float out_ = Bump(t, 0f, len);
            p.lean += 16f * out_; p.armR = Lerp(new Vector3(45f, 0f, -6f), new Vector3(74f, 0f, -2f), out_); p.armL = new Vector3(55f, 0f, 12f);
        }
        /// <summary>a.5: a log taken from the stack (bent 35, both hands x 30 → 50).</summary>
        public static void TakeLogPose(ref DollPose p, float t, float len)
        {
            float d = Bump(t, 0f, len), k = In(t, len * 0.5f, len * 0.3f);
            p.lean += 35f * d; var a = Lerp(new Vector3(30f, 0f, 8f), new Vector3(50f, 0f, 4f), k); p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z);
        }
        /// <summary>a.5 (R ChoreBeats.Feed at the hearth hatch): crouched at the embers, the armful drawn back (x 34), both arms push it in (x 96,
        /// the hit), the hands held out to the heat (x 78), back.</summary>
        public static void FeedHearthPose(ref DollPose p, float t, float len)
        {
            float c = In(t, 0f, 0.3f) * (1f - In(t, len - 0.3f, 0.3f)), push = In(t, 0.4f, 0.2f) * (1f - In(t, 0.75f, 0.35f) * 0.3f);
            p.squash = Mathf.Lerp(p.squash, 0.76f, c); p.offset.y -= 0.02f * c; p.lean += 24f * c + 10f * push;
            var a = Lerp(new Vector3(34f, 0f, 8f), new Vector3(94f, 0f, 6f), push); a = Lerp(new Vector3(20f, 0f, 10f), a, c);
            p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.hit = Hit(t, 0.6f);
        }
        /// <summary>a.5: a handful of chips from the basket by the logs (bent, the right hand x 30 → 55).</summary>
        public static void TakeChipsPose(ref DollPose p, float t, float len)
        {
            float d = Bump(t, 0f, len); p.lean += 32f * d; p.armR = Lerp(new Vector3(25f, 0f, 10f), new Vector3(30f, 0f, 0f), d); p.armR.x += 25f * In(t, len * 0.6f, len * 0.3f);
        }
        /// <summary>a.5 (B16.c's fan): standing at the hatch, both hands flap at it (x 65 ↔ 95 at 3 Hz, out of step), a lean in.</summary>
        public static void FanPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f)), f = Mathf.Sin(t * 3f * Mathf.PI * 2f);
            p.lean += 14f * k; p.armR = Lerp(p.armR, new Vector3(80f + 15f * f, 0f, 6f), k); p.armL = Lerp(p.armL, new Vector3(80f - 15f * f, 0f, -6f), k);
        }
        /// <summary>a.6: the fish held up before the face (x 95), pressed with the left thumb (x 80, a bump), then sniffed (the head down to it,
        /// three quick nods).</summary>
        public static void PressSniffPose(ref DollPose p, float t, float len)
        {
            float press = Bump(t, 0.1f, 0.45f), sniff = In(t, 0.6f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f));
            p.armR = new Vector3(95f - 10f * sniff, 0f, -10f - 10f * sniff); p.armL = Lerp(new Vector3(40f, 0f, -10f), new Vector3(82f, 0f, 10f), press);
            p.lean += sniff * (10f + 6f * Mathf.Abs(Mathf.Sin((t - 0.6f) * 3.3f * Mathf.PI)));
        }
        /// <summary>a.6: a nod, the fish still in the hand (0.5 s).</summary>
        public static void NodFishPose(ref DollPose p, float t, float len) { p.armR = new Vector3(62f, 0f, 6f); p.lean += 12f * Bump(t, 0.05f, Mathf.Min(0.45f, len - 0.05f)); }
        /// <summary>a.6: hung back on its rod (x 62 → 146; the hit) or (done) dropped into the basket at the feet (bent, x 30).</summary>
        public static void HangBackPose(ref DollPose p, float t, float len)
        {
            float up = In(t, 0f, 0.3f) * (1f - In(t, len - 0.2f, 0.2f));
            p.armR = Lerp(new Vector3(62f, 0f, 6f), new Vector3(146f, 0f, 4f), up); p.hit = Hit(t, 0.32f);
        }
        public static void IntoBasketPose(ref DollPose p, float t, float len)
        {
            float d = Bump(t, 0f, len); p.lean += 30f * d; p.armR = Lerp(new Vector3(62f, 0f, 6f), new Vector3(30f, 0f, 4f), d); p.hit = Hit(t, len * 0.5f);
        }
        /// <summary>a.8: a meat strip off the shoulder (the right hand back over it, x 160 out 30) and up onto the middle rod (x 140; the hit).</summary>
        public static void HangStripPose(ref DollPose p, float t, float len)
        {
            float back = Bump(t, 0f, 0.3f), up = In(t, 0.22f, 0.2f) * (1f - In(t, len - 0.12f, 0.12f));
            p.armR = Lerp(Lerp(new Vector3(30f, 0f, 10f), new Vector3(160f, 0f, -30f), back), new Vector3(140f, 0f, 4f), up);
            p.armL = new Vector3(120f, 0f, 30f); p.hit = Hit(t, 0.36f);
        }
        /// <summary>a.9 (B5.a's tip at arm's height): the basket raised to the tray (both arms x 60 → 100) and tipped (lean back 6; the hit).</summary>
        public static void TipTrayPose(ref DollPose p, float t, float len)
        {
            float up = In(t, 0f, 0.35f) * (1f - In(t, len - 0.25f, 0.25f)), tip = Bump(t, 0.4f, 0.4f);
            var a = Lerp(new Vector3(30f, 0f, 8f), new Vector3(100f + 12f * tip, 0f, 6f), up); p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z);
            p.lean -= 6f * tip; p.hit = Hit(t, 0.55f);
        }
        /// <summary>a.9 (R B17.c's spread, arms only): both hands over the tray, spreading the berries flat (x 85, swept ±25 out of step, 1.5 Hz).</summary>
        public static void SpreadTrayPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f)), s = Mathf.Sin(t * 1.5f * Mathf.PI * 2f);
            p.lean += 10f * k; p.armR = Lerp(p.armR, new Vector3(86f, 0f, 25f * s), k); p.armL = Lerp(p.armL, new Vector3(86f, 0f, 25f * s), k);
        }
        /// <summary>a.9 (autumn): a scoop of dried berries off the tray (x 86, the hit) into the sack held open at the hip (x 30).</summary>
        public static void ScoopTrayPose(ref DollPose p, float t, float len)
        {
            float o = Bump(t, 0f, len); p.armR = Lerp(new Vector3(30f, 0f, -10f), new Vector3(86f, 0f, 4f), o); p.armL = new Vector3(30f, 0f, -16f); p.lean += 8f * o; p.hit = Hit(t, len * 0.45f);
        }
        /// <summary>a.9: the full sack swung up onto the shoulder (both arms x 30 → 140 → the shoulder hold), a small squash.</summary>
        public static void ShoulderSackPose(ref DollPose p, float t, float len)
        {
            float up = Bump(t, 0f, len); p.squash -= 0.08f * Bump(t, 0f, len * 0.5f); p.armR = Lerp(new Vector3(30f, 0f, 10f), new Vector3(140f, 0f, -10f), up); p.armL = new Vector3(p.armR.x, 0f, 10f);
        }

        // ---- B91.b life
        /// <summary>b.1 (B42.d): on tiptoe (feet up 0.012), creeping, arms out a little, a look round.</summary>
        public static void TiptoePose(ref DollPose p, float t, float len)
        {
            p.lift += 0.012f; p.lean += 10f; p.armL = new Vector3(20f, 0f, -34f); p.armR = new Vector3(20f, 0f, 34f); p.yaw += 25f * Mathf.Sin(t * 2.6f);
        }
        /// <summary>b.1: one fish grabbed out of the basket (bent 30, x 25 → 70; quick).</summary>
        public static void GrabFishPose(ref DollPose p, float t, float len)
        {
            float d = Bump(t, 0f, len); p.lean += 30f * d; p.armR = Lerp(new Vector3(20f, 0f, 10f), new Vector3(25f, 0f, 0f), d); p.armR.x += 45f * In(t, len * 0.55f, len * 0.3f);
        }
        /// <summary>b.1: busy at the hatch, the back to the yard (both hands up at the rods, x 130, turning the fish: no hit).</summary>
        public static void TendHatchPose(ref DollPose p, float t, float len) { p.armR = new Vector3(130f + 10f * Mathf.Sin(t * 4f), 0f, 4f); p.armL = new Vector3(118f - 8f * Mathf.Sin(t * 3f), 0f, -6f); }
        /// <summary>b.1: the smoker turns and points (x 90 at the kid, a lean back).</summary>
        public static void HeyPose(ref DollPose p, float t, float len) { float b = In(t, 0f, 0.15f) * (1f - In(t, len - 0.15f, 0.15f)); p.armR = Lerp(new Vector3(30f, 0f, 10f), new Vector3(90f, 0f, 0f), b); p.lean -= 8f * b; }
        /// <summary>b.1: given up, hands on the hips (B42.d's HipsPose).</summary>
        public static void HipsPose(ref DollPose p, float t, float len) { p.armL = new Vector3(-12f, 0f, -55f); p.armR = new Vector3(-12f, 0f, 55f); p.lean -= 4f; }
        /// <summary>b.1 / b.4: eating (Taste: the fish to the mouth x 110, little bites).</summary>
        public static void EatFishPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.25f); p.armR = Lerp(new Vector3(40f, 0f, 6f), new Vector3(112f, 0f, -22f + 4f * Mathf.Sin(t * 12f)), k); p.lean -= 4f * k; p.squash -= 0.03f * Mathf.Abs(Mathf.Sin(t * 6f)) * k;
        }
        /// <summary>b.1 / b.4 seated: eating (as <see cref="EatFishPose"/>).</summary>
        public static void SitEatPose(ref DollPose p, float t, float len) { SitWarm(ref p); EatFishPose(ref p, t, len); }
        /// <summary>b.2 (B91.11 B: kids watch the plume): necks back (lean back 22), looking up the chimney.</summary>
        public static void LookUpPlumePose(ref DollPose p, float t, float len) { float k = In(t, 0f, 0.35f) * (1f - In(t, len - 0.25f, 0.25f)); p.lean -= 22f * k; p.armL = new Vector3(10f, 0f, -20f); p.armR = new Vector3(10f, 0f, 20f); }
        /// <summary>b.2: one points up at it (x 165), necks back.</summary>
        public static void PointUpPose(ref DollPose p, float t, float len) { float k = In(t, 0f, 0.25f) * (1f - In(t, len - 0.2f, 0.2f)); p.lean -= 18f * k; p.armR = Lerp(new Vector3(20f, 0f, 10f), new Vector3(165f, 0f, 4f), k); p.offset.y += 0.008f * Bump(t, 0.2f, 0.3f); }
        /// <summary>b.2 / b.5 / life: a laugh (a hop of the shoulders, a hand to the mouth: MarketPartScenes' giggle).</summary>
        public static void GigglePose(ref DollPose p, float t, float len) => MarketPartScenes.GigglePose(ref p, t, len);
        /// <summary>b.3: seated on the warm-wall bench (its seat), the back to the warm stones.</summary>
        static void SitWarm(ref DollPose p) { Seated(ref p); p.lift += HousePieceGeo.Lift(SH.WarmSeat); }
        public static void SitWarmPose(ref DollPose p, float t, float len) { SitWarm(ref p); p.armL = new Vector3(45f, 0f, 6f); p.armR = new Vector3(45f, 0f, -6f); p.lean -= 6f; }
        /// <summary>b.3: seated, turned round to the warm chimney (yaw 75), both palms flat on it (x 60, 1 s), then back to the lap.</summary>
        public static void PalmsToWallPose(ref DollPose p, float t, float len)
        {
            SitWarm(ref p);
            float k = In(t, 0f, 0.35f) * (1f - In(t, len - 0.35f, 0.35f));
            p.yaw += 75f * k; p.armR = Lerp(new Vector3(45f, 0f, -6f), new Vector3(62f, 0f, 8f), k); p.armL = Lerp(new Vector3(45f, 0f, 6f), new Vector3(62f, 0f, -8f), k); p.lean += 6f * k;
        }
        /// <summary>b.3 (B44.b's nap against the wall): the old one's head drops (lean 18, slowly), a slow breathing bob.</summary>
        public static void DozeWallPose(ref DollPose p, float t, float len)
        {
            SitWarm(ref p); float k = In(t, 0f, 1.2f); p.lean += 18f * k - 6f; p.squash -= 0.02f * Mathf.Abs(Mathf.Sin(t * 1.4f)) * k; p.armL = new Vector3(40f, 0f, 10f); p.armR = new Vector3(40f, 0f, -10f);
        }
        /// <summary>b.4: the sitter tears the fish in two (both hands apart, x 70, out ±10 → ±40, 0.3 s).</summary>
        public static void TearPose(ref DollPose p, float t, float len)
        {
            SitWarm(ref p); float k = In(t, 0f, 0.2f), apart = In(t, 0.3f, 0.3f);
            p.armR = Lerp(new Vector3(45f, 0f, -6f), new Vector3(72f, 0f, -10f + 40f * apart), k); p.armL = Lerp(new Vector3(45f, 0f, 6f), new Vector3(72f, 0f, 10f - 40f * apart), k);
        }
        /// <summary>b.4: half given back (the right arm out x 80 to the smoker).</summary>
        public static void GiveHalfPose(ref DollPose p, float t, float len) { SitWarm(ref p); float b = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f)); p.armR = Lerp(new Vector3(72f, 0f, 30f), new Vector3(82f, 0f, 0f), b); p.armL = new Vector3(60f, 0f, -20f); }
        /// <summary>b.5: the smell: the head up (lean back 10), three quick sniffs (nods up), then a smile (a nod).</summary>
        public static void SniffAirPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f)); p.lean -= k * (10f + 5f * Mathf.Abs(Mathf.Sin(t * 3.3f * Mathf.PI)));
            p.armL = new Vector3(15f, 0f, -16f); p.armR = new Vector3(15f, 0f, 16f);
        }

        static readonly (string name, CampPoseFn fn)[] Poses =
        {
            ("SmkSetBasket", SetBasketPose), ("SmkTakeFish", TakeFishPose), ("SmkSplit", SplitPose), ("SmkSaltDip", SaltDipPose), ("SmkSprinkle", SprinklePose),
            ("SmkPickBasket", PickBasketPose), ("SmkGatherFish", GatherFishPose), ("SmkTakeLog", TakeLogPose), ("SmkFeedHearth", FeedHearthPose),
            ("SmkTakeChips", TakeChipsPose), ("SmkFan", FanPose), ("SmkPressSniff", PressSniffPose), ("SmkNodFish", NodFishPose), ("SmkHangBack", HangBackPose),
            ("SmkIntoBasket", IntoBasketPose), ("SmkHangStrip", HangStripPose), ("SmkTipTray", TipTrayPose), ("SmkSpreadTray", SpreadTrayPose),
            ("SmkScoopTray", ScoopTrayPose), ("SmkShoulderSack", ShoulderSackPose), ("SmkTiptoe", TiptoePose), ("SmkGrabFish", GrabFishPose), ("SmkHey", HeyPose),
            ("SmkHips", HipsPose), ("SmkEatFish", EatFishPose), ("SmkSitEat", SitEatPose), ("SmkLookUpPlume", LookUpPlumePose), ("SmkPointUp", PointUpPose),
            ("SmkGiggle", GigglePose), ("SmkSitWarm", SitWarmPose), ("SmkPalmsToWall", PalmsToWallPose), ("SmkDozeWall", DozeWallPose), ("SmkTear", TearPose),
            ("SmkGiveHalf", GiveHalfPose), ("SmkSniffAir", SniffAirPose), ("SmkTendHatch", TendHatchPose),
        };
        public static CampPoseFn PoseOf(string name) { foreach (var (n, f) in Poses) if (n == name) return f; return null; }
        public static string NameOf(CampPoseFn fn) { if (fn == null) return null; foreach (var (n, f) in Poses) if (f == fn) return n; return null; }

        static CampScene Scene(CampUse use, float t0, SmokeTanLot lot) => new CampScene(use, t0, lot.mid) { holdFocus = true, p0 = lot.mid, p1 = lot.outward };

        // ================================================================== B91.a work
        /// <summary>a.1 (every catch, the FishChain carry with its destination moved to the smokehouse): the fisher walks the fish basket from
        /// <paramref name="from"/> (the shore) to the fish table and sets it down at the smoker's side (it jolts), then walks off.
        /// <see cref="CampScene.a"/>: the basket down.</summary>
        public static HouseUse CatchIn(int fisher, Vector2 from, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.SmokeCatch, t0, lot));
            var s = u.scene;
            var w = new Who(u, fisher, from);
            var basketAt = lot.At(SH.BasketAt);
            var stand = basketAt + lot.Dir(0.045f, -0.02f) * 0.05f;
            w.Go(stand, basketAt, 0f, null, PropKind.FishBasket, PropSlot.Arms);
            var set = w.Do(0.6f, SetBasketPose, DollStyle.Stand, basketAt, PropKind.FishBasket, PropSlot.Arms);
            s.a = set.from + 0.45f;
            var b = u.Thing(HouseThingKind.Basket); b.Ground(set.to, basketAt, 0f);
            Do(s, s.a, SmokeTanFx.Jolt, lot.At3(SH.BasketAt, 0f), w.m, 1f);
            w.Do(0.3f);
            w.Go(from + lot.Dir(1f, 0f) * 0.1f);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>a.2 + a.3 (after a.1): the smoker behind the table takes <paramref name="fish"/> fish (3-5) from the basket one by one, lays each
        /// on the table and splits it (three quick strokes; it pops open), then walks to the salt barrel, a hand into the salt, back, and sprinkles
        /// it over the row (B17.c's spread at half the swing). <see cref="CampScene.a"/>: the first split; <see cref="CampScene.b"/>: salted.</summary>
        public static HouseUse SplitAndSalt(int smoker, Vector2 from, SmokeTanLot lot, int fish, float t0)
        {
            fish = Mathf.Clamp(fish, MinFish, MaxFish);
            var u = new HouseUse(Scene(CampUse.SmokeSplit, t0, lot));
            var s = u.scene;
            var w = new Who(u, smoker, from);
            var stand = lot.At(SH.TableStand); var table = lot.At(SH.Table);
            var basket = u.Thing(HouseThingKind.Basket); basket.Ground(0f, lot.At(SH.BasketAt), 0f);
            if ((from - stand).sqrMagnitude > 1e-6f) w.Go(stand, table); else w.face = table;
            for (int i = 0; i < fish; i++)
            {
                var at = OnTable(lot, i, fish);
                var take = w.Do(0.8f, TakeFishPose, DollStyle.Stand, table);
                var whole = u.Thing(HouseThingKind.FishFlat);
                whole.Held(take.from + 0.25f, w.m, HouseGrip.HandR, 0f);
                whole.Ground(take.from + 0.62f, G2(at), at.y, 0.1f);
                var sp = w.Do(1.0f, SplitPose, DollStyle.Stand, table);
                if (i == 0) s.a = sp.to - 0.2f;
                whole.Gone(sp.to - 0.2f);
                var open = u.Thing(HouseThingKind.FishOpen); open.Ground(sp.to - 0.2f, G2(at), at.y);
            }
            var salt = lot.At(SH.Salt);
            w.Go(lot.At(SH.SaltStand), salt);
            w.Do(0.7f, SaltDipPose, DollStyle.Stand, salt);
            w.Go(stand, table);
            var spr = w.Do(1.4f, SprinklePose, DollStyle.Stand, table);
            for (int k = 0; k < 2; k++) s.Fx(spr.from + 0.4f + k * 0.5f, CampFxKind.Dust, lot.At3(SH.Table.x - 0.02f + 0.04f * k, SH.TableTop + 0.01f, SH.Table.y), 0.4f);
            s.b = spr.to;
            w.Do(0.6f);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>a.4 (R HangFish, B16.c, at the hearth hatch: B91.11): the smoker picks up the basket, gathers the <paramref name="fish"/> split
        /// fish off the table into it, carries it to the hatch on the chimney's front and hangs them on the top rod one by one (each hit: it hangs
        /// and sways). <see cref="CampScene.a"/>: the first fish up.</summary>
        public static HouseUse HangAtHatch(int smoker, Vector2 from, SmokeTanLot lot, int fish, float t0)
        {
            fish = Mathf.Clamp(fish, MinFish, MaxFish);
            var u = new HouseUse(Scene(CampUse.SmokeHang, t0, lot));
            var s = u.scene;
            var w = new Who(u, smoker, from);
            var table = lot.At(SH.Table); var basketAt = lot.At(SH.BasketAt);
            var basket = u.Thing(HouseThingKind.Basket); basket.Ground(0f, basketAt, 0f);
            var lying = new HouseThing[fish];
            for (int i = 0; i < fish; i++) { var at = OnTable(lot, i, fish); lying[i] = u.Thing(HouseThingKind.FishOpen); lying[i].Ground(0f, G2(at), at.y); }
            w.Go(basketAt + lot.Dir(-0.4f, 0.9f) * 0.05f, basketAt);
            var pick = w.Do(0.7f, PickBasketPose, DollStyle.Stand, basketAt);
            basket.Gone(pick.from + 0.35f);
            w.Go(lot.At(SH.TableStand), table, 0f, null, PropKind.FishBasket, PropSlot.Arms);
            for (int i = 0; i < fish; i++)
            {
                var g = w.Do(0.5f, GatherFishPose, DollStyle.Stand, table, PropKind.FishBasket, PropSlot.Arms);
                lying[i].Held(g.from + 0.2f, w.m, HouseGrip.HandR, 0.08f); lying[i].Gone(g.from + 0.42f);
            }
            var hatch = lot.At(SH.Hatch);
            w.Go(lot.At(SH.HatchStand), hatch, 0f, null, PropKind.FishBasket, PropSlot.Arms);
            for (int i = 0; i < fish; i++)
            {
                var hook = Hook(lot, i, fish, SH.RodTop);
                var hang = w.Do(0.8f, MarketPartScenes.HangFishPose, DollStyle.Stand, hatch, PropKind.FishBasket, PropSlot.Arms);
                if (i == 0) s.a = hang.from + 0.5f;
                var f = u.Thing(HouseThingKind.Fish); f.outward = lot.Right;
                f.Held(hang.from + 0.15f, w.m, HouseGrip.HandR, 0f);
                f.Ground(hang.from + 0.5f, G2(hook), hook.y, 0.12f);
                Sway(f, hook, hang.from + 0.62f, 5f);
                Do(s, hang.from + 0.5f, SmokeTanFx.FishHung, hook, w.m, 0f);
            }
            w.Do(0.5f, null, DollStyle.Stand, hatch, PropKind.FishBasket, PropSlot.Arms);
            w.Go(lot.At(SH.TableStand), table);
            HousePieceScenes.Done(s);
            return u;
        }

        internal static void Sway(HouseThing f, Vector3 hook, float t, float deg)
        {
            var g = G2(hook);
            f.Ground(t, g, hook.y, 0.15f, 0f, deg); f.Ground(t + 0.15f, g, hook.y, 0.3f, 0f, -deg * 0.6f); f.Ground(t + 0.45f, g, hook.y, 0.3f, 0f, deg * 0.3f); f.Ground(t + 0.75f, g, hook.y, 0.3f, 0f, 0f);
        }
        /// <summary>The fish hanging at the hatch now (<paramref name="n"/> on the top rod).</summary>
        public static HouseThing[] HatchFish(HouseUse u, SmokeTanLot lot, int n)
        {
            var f = new HouseThing[n];
            for (int i = 0; i < n; i++) { var h = Hook(lot, i, n, SH.RodTop); f[i] = u.Thing(HouseThingKind.Fish); f[i].outward = lot.Right; f[i].Ground(0f, G2(h), h.y); }
            return f;
        }

        /// <summary>a.5 (R ChoreBeats.Feed + B16.c's fan; morning and evening while fish hang): the smoker takes an alder log from the stack, crouches
        /// at the hatch and pushes it into the embers (the hit), takes a handful of chips and pushes them in too (the chimney's smoke thickens
        /// for <see cref="ThickFor"/> s: <see cref="SmokeTanFx.SmokeThick"/>), stands and fans the hatch 2 s. <see cref="CampScene.a"/>: the log in;
        /// <see cref="CampScene.b"/>: the smoke thickens.</summary>
        public static HouseUse FeedTheSmoke(int smoker, Vector2 from, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.SmokeFeed, t0, lot));
            var s = u.scene;
            var w = new Who(u, smoker, from);
            var logs = lot.At(SH.Logs); var hatch = lot.At(SH.Hatch);
            var embers = lot.At3(SH.Hatch.x, SH.Embers, SH.Hatch.y - 0.01f);
            w.Go(lot.At(SH.LogsStand), logs);
            var take = w.Do(0.7f, TakeLogPose, DollStyle.Stand, logs);
            var log = u.Thing(HouseThingKind.Log); log.Ground(0f, logs, 0.02f); log.Held(take.from + 0.35f, w.m, HouseGrip.Hands, 0.1f);
            w.Go(lot.At(SH.FireCrouch), hatch);
            var feed = w.Do(1.4f, FeedHearthPose, DollStyle.Stand, hatch);
            log.Ground(feed.from + 0.6f, G2(embers), embers.y, 0.12f); log.Gone(feed.from + 0.9f);
            s.a = feed.from + 0.6f;
            s.Fx(s.a, CampFxKind.Sparks, embers, 0.6f);
            w.Go(lot.At(SH.LogsStand), logs);
            w.Do(0.6f, TakeChipsPose, DollStyle.Stand, logs);
            w.Go(lot.At(SH.FireCrouch), hatch);
            var feed2 = w.Do(1.4f, FeedHearthPose, DollStyle.Stand, hatch);
            s.b = feed2.from + 0.6f;
            s.Fx(s.b, CampFxKind.Dust, embers, 0.4f);
            Do(s, s.b, SmokeTanFx.SmokeThick, lot.At3(SH.Chimney, SH.ChimneyTop), w.m, ThickFor);
            w.Move(lot.At(SH.HatchStand), 0.3f, null, hatch);
            w.Do(2.0f, FanPose, DollStyle.Stand, hatch);
            w.Do(0.5f);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>a.6 (once a day): at the hatch the smoker lifts one fish off the rod, presses it with a thumb, sniffs it (three quick nods),
        /// nods and hangs it back; <paramref name="done"/> (1 time in 3): it goes into the basket at the feet instead. <paramref name="n"/>: fish
        /// hanging. <see cref="CampScene.a"/>: the fish off the rod.</summary>
        public static HouseUse CheckAFish(int smoker, Vector2 from, SmokeTanLot lot, int n, bool done, float t0)
        {
            n = Mathf.Clamp(n, 1, MaxFish);
            var u = new HouseUse(Scene(CampUse.SmokeCheck, t0, lot));
            var s = u.scene;
            var hung = HatchFish(u, lot, n);
            var w = new Who(u, smoker, from);
            var hatch = lot.At(SH.Hatch);
            if (done) { var b = u.Thing(HouseThingKind.Basket); b.Ground(0f, lot.At(SH.HatchStand) + lot.Dir(-1f, -0.3f) * 0.05f, 0f); }
            int which = n / 2;
            w.Go(lot.At(SH.HatchStand), hatch);
            var take = w.Do(0.75f, MarketPartScenes.TakeFishPose, DollStyle.Stand, hatch);
            hung[which].Held(take.from + 0.3f, w.m, HouseGrip.HandR, 0.1f);
            s.a = take.from + 0.3f;
            Do(s, s.a, SmokeTanFx.FishOff, Hook(lot, which, n, SH.RodTop), w.m, 0f);
            w.Do(1.6f, PressSniffPose, DollStyle.Stand, hatch);
            w.Do(0.5f, NodFishPose, DollStyle.Stand, hatch);
            if (done)
            {
                var drop = w.Do(0.7f, IntoBasketPose, DollStyle.Stand, hatch);
                hung[which].Ground(drop.from + 0.35f, lot.At(SH.HatchStand) + lot.Dir(-1f, -0.3f) * 0.05f, 0.02f, 0.12f);
                Do(s, drop.from + 0.35f, SmokeTanFx.Count, lot.At3(SH.HatchStand, 0f), w.m, 1f);
            }
            else
            {
                var hb = w.Do(0.7f, HangBackPose, DollStyle.Stand, hatch);
                var hook = Hook(lot, which, n, SH.RodTop);
                hung[which].Ground(hb.from + 0.32f, G2(hook), hook.y, 0.1f);
                Sway(hung[which], hook, hb.from + 0.42f, 4f);
                Do(s, hb.from + 0.32f, SmokeTanFx.FishHung, hook, w.m, 0f);
            }
            w.Do(0.6f);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>a.7 (R TakeDownFish, when FishDryOn > 0): the smoker brings the empty basket to the hatch, takes the <paramref name="n"/>
        /// smoked fish down into it one by one (a Count fx each), and carries it to <paramref name="store"/> (the stash / the town's store).
        /// <see cref="CampScene.a"/>: the first fish down; <see cref="CampScene.b"/>: the last.</summary>
        public static HouseUse TakeDown(int smoker, Vector2 from, SmokeTanLot lot, int n, Vector2 store, float t0)
        {
            n = Mathf.Clamp(n, 1, MaxFish);
            var u = new HouseUse(Scene(CampUse.SmokeTakeDown, t0, lot));
            var s = u.scene;
            var hung = HatchFish(u, lot, n);
            var w = new Who(u, smoker, from);
            var hatch = lot.At(SH.Hatch);
            w.Go(lot.At(SH.HatchStand), hatch, 0f, null, PropKind.FishBasket, PropSlot.Arms);
            for (int i = n - 1; i >= 0; i--)
            {
                var take = w.Do(0.75f, MarketPartScenes.TakeFishPose, DollStyle.Stand, hatch, PropKind.FishBasket, PropSlot.Arms);
                hung[i].Held(take.from + 0.3f, w.m, HouseGrip.HandR, 0.1f); hung[i].Gone(take.to - 0.05f);
                if (i == n - 1) s.a = take.from + 0.3f;
                if (i == 0) s.b = take.from + 0.3f;
                Do(s, take.from + 0.3f, SmokeTanFx.Count, Hook(lot, i, n, SH.RodTop), w.m, -1f);
            }
            w.Do(0.4f, null, DollStyle.Stand, hatch, PropKind.FishBasket, PropSlot.Arms);
            if ((store - w.at).sqrMagnitude > 1e-6f) w.Go(store, null, 0f, null, PropKind.FishBasket, PropSlot.Arms);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>a.8 (after a deer hunt's carry home, R B42.a's meat moved): the hunter brings <paramref name="strips"/> meat strips over the
        /// shoulder to the hatch and hangs them on the middle rod beside the fish (0.5 s a strip, each a hit). <see cref="CampScene.a"/>: the first.</summary>
        public static HouseUse MeatIn(int hunter, Vector2 from, SmokeTanLot lot, int strips, float t0)
        {
            strips = Mathf.Clamp(strips, 1, 4);
            var u = new HouseUse(Scene(CampUse.SmokeMeat, t0, lot));
            var s = u.scene;
            var w = new Who(u, hunter, from);
            var hatch = lot.At(SH.Hatch);
            var meat = new HouseThing[strips];
            for (int i = 0; i < strips; i++) { meat[i] = u.Thing(HouseThingKind.Strip); meat[i].outward = lot.Right; meat[i].Held(0f, w.m, HouseGrip.Back, 0f); }
            w.Go(lot.At(SH.HatchStand), hatch);
            for (int i = 0; i < strips; i++)
            {
                var h = Hook(lot, i, strips, SH.RodMid);
                var hang = w.Do(0.6f, HangStripPose, DollStyle.Stand, hatch);
                if (i == 0) s.a = hang.from + 0.36f;
                meat[i].Held(hang.from + 0.1f, w.m, HouseGrip.HandR, 0.1f);
                meat[i].Ground(hang.from + 0.36f, G2(h), h.y, 0.08f);
                Sway(meat[i], h, hang.from + 0.44f, 4f);
                Do(s, hang.from + 0.36f, SmokeTanFx.FishHung, h, w.m, 1f);
            }
            w.Do(0.5f, null, DollStyle.Stand, hatch);
            w.Go(from);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>a.9 (late summer, <c>SpreadMonth</c>; B91.11: in the slatted lean-to, no ladder): the gatherer carries the berry basket to the
        /// lean-to, raises it to the middle tray and tips it (the hit), then spreads the berries flat with both hands (B17.c, 2 s), and walks
        /// off. <see cref="CampScene.a"/>: the tip.</summary>
        public static HouseUse BerriesToLoft(int gatherer, Vector2 from, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.SmokeBerries, t0, lot));
            var s = u.scene;
            var w = new Who(u, gatherer, from);
            var loft = lot.At(SH.Loft);
            w.Go(lot.At(SH.LoftStand), loft, 0f, null, PropKind.Basket);
            var tip = w.Do(1.1f, TipTrayPose, DollStyle.Stand, loft, PropKind.Basket);
            s.a = tip.from + 0.55f;
            s.Fx(s.a, CampFxKind.Dust, lot.At3(SH.Loft.x, SH.TrayMid + 0.01f, SH.Loft.y + 0.02f), 0.5f);
            w.Do(2.0f, SpreadTrayPose, DollStyle.Stand, loft);
            w.Do(0.4f);
            w.Go(from);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>a.9 (early autumn, <c>SackMonth</c>): the gatherer fills a sack at the lean-to (three scoops off the trays, each a hit), swings it
        /// onto the shoulder and carries it to <paramref name="store"/>. <see cref="CampScene.a"/>: the first scoop.</summary>
        public static HouseUse SackTheLoft(int gatherer, Vector2 from, SmokeTanLot lot, Vector2 store, float t0)
        {
            var u = new HouseUse(Scene(CampUse.SmokeSack, t0, lot));
            var s = u.scene;
            var w = new Who(u, gatherer, from);
            var loft = lot.At(SH.Loft);
            w.Go(lot.At(SH.LoftStand), loft, 0f, null, PropKind.Sack);
            for (int i = 0; i < 3; i++)
            {
                var sc = w.Do(0.7f, ScoopTrayPose, DollStyle.Stand, loft, PropKind.Sack);
                if (i == 0) s.a = sc.from + 0.32f;
                s.Fx(sc.from + 0.32f, CampFxKind.Dust, lot.At3(SH.Loft.x, (i == 1 ? SH.TrayTop : SH.TrayMid) + 0.01f, SH.Loft.y + 0.02f), 0.3f);
            }
            w.Do(0.6f, ShoulderSackPose, DollStyle.Stand, loft, PropKind.Sack);
            w.Go(store, null, 0f, null, PropKind.Sack, PropSlot.Shoulder);
            HousePieceScenes.Done(s);
            return u;
        }

        // ================================================================== B91.b life
        /// <summary>b.1 (R B42.d, moved; rare: 1 day in 4, one fish a day): the take-down basket stands by the hatch while the smoker works at it; a
        /// kid creeps up on tiptoe, grabs one fish (a Count fx: -1) and runs behind the hut; the smoker turns, points, chases 0.4 u, gives up
        /// hands on hips and laughs; behind the hut the kid shares it with <paramref name="friend"/> (both eat). <see cref="CampScene.a"/>: the grab.</summary>
        public static HouseUse SneakFish(int smoker, int kid, Vector2 kidAt, int friend, Vector2 friendAt, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.SmokeSneak, t0, lot));
            var s = u.scene;
            var hatch = lot.At(SH.Hatch);
            var basketAt = lot.At(SH.HatchStand) + lot.Dir(-1f, -0.4f) * 0.07f;
            var basket = u.Thing(HouseThingKind.Basket); basket.Ground(0f, basketAt, 0f);
            var fish = u.Thing(HouseThingKind.FishFlat); fish.Ground(0f, basketAt, 0.03f);
            var k = new Who(u, smoker, lot.At(SH.HatchStand)); k.face = hatch;
            var a = new Who(u, kid, kidAt, true);
            var grabAt = basketAt + lot.Dir(-1f, -0.5f) * 0.045f;
            a.Go(grabAt, basketAt, KidWalk * 0.45f, TiptoePose);
            var grab = a.Do(0.5f, GrabFishPose, DollStyle.Stand, basketAt);
            s.a = grab.from + 0.25f;
            fish.Held(s.a, a.m, HouseGrip.HandR, 0.08f);
            Do(s, s.a, SmokeTanFx.Count, new Vector3(basketAt.x, 0f, basketAt.y), a.m, -1f);
            var behind = lot.At(SH.Behind);
            var run = lot.At(-0.25f, -0.05f);
            a.Go(run, null, 0f, null, PropKind.None, PropSlot.Hand, true);
            a.Go(behind, null, 0f, null, PropKind.None, PropSlot.Hand, true);
            k.Until(s.a - 0.1f, TendHatchPose);
            k.face = k.at + Unit(grabAt - k.at, Vector2.left);
            k.Do(0.5f, HeyPose, DollStyle.Stand, grabAt);
            var chase = k.at + Unit(run - k.at, Vector2.left) * 0.4f;
            k.Go(chase, run, 0.42f, null, PropKind.None, PropSlot.Hand, true);
            k.Do(1.4f, HipsPose, DollStyle.Stand, behind);
            k.Do(1.0f, null, DollStyle.Laugh, behind);
            k.Go(lot.At(SH.HatchStand), hatch);
            if (friend != VillageScenes.Nobody)
            {
                var f = new Who(u, friend, friendAt, true);
                var fs = behind + lot.Dir(-1f, 0f) * 0.06f;
                f.Until(Mathf.Max(0f, a.t - WalkTime(friendAt, fs, KidWalk)));
                f.Go(fs, behind);
                f.Until(a.t);
                f.Do(2f, EatFishPose, DollStyle.Stand, behind);
            }
            float eat = a.t; fish.Gone(eat + 0.1f);
            a.face = behind + lot.Dir(-1f, 0f); a.Do(2f, EatFishPose, DollStyle.Stand, behind + lot.Dir(-1f, 0f), PropKind.Fish);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>b.2 (B91.11 B: kids watch the plume; sometimes, the smoke thick after a.5): two kids playing near stop before the yard, necks
        /// back, one points up at the tall plume, both giggle and run on. <see cref="CampScene.a"/>: they look up.</summary>
        public static HouseUse WatchThePlume(int kidA, Vector2 aAt, int kidB, Vector2 bAt, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.SmokePlume, t0, lot));
            var s = u.scene;
            var plume = lot.At(SH.Chimney);
            var a = new Who(u, kidA, aAt, true); var b = new Who(u, kidB, bAt, true);
            var sa = lot.At(SH.PlumeWatch) + lot.Right * -0.04f; var sb = lot.At(SH.PlumeWatch) + lot.Right * 0.05f + lot.outward * 0.02f;
            a.Go(sa, plume, 0f, null, PropKind.None, PropSlot.Hand, true); b.Go(sb, plume, 0f, null, PropKind.None, PropSlot.Hand, true);
            float t = Mathf.Max(a.t, b.t) + 0.1f; a.Until(t); b.Until(t);
            s.a = t;
            a.Do(1.6f, LookUpPlumePose, DollStyle.Stand, plume);
            b.Do(0.3f, LookUpPlumePose, DollStyle.Stand, plume); b.Do(1.3f, PointUpPose, DollStyle.Stand, plume);
            b.face = b.at + Unit(a.at - b.at, Vector2.left); b.Do(0.6f, GigglePose); a.Do(0.6f, null, DollStyle.Laugh);
            a.Go(sa + lot.Right * -0.5f + lot.outward * 0.1f, null, 0f, null, PropKind.None, PropSlot.Hand, true);
            b.Go(sb + lot.Right * -0.45f + lot.outward * 0.15f, null, 0f, null, PropKind.None, PropSlot.Hand, true);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>b.5 (sometimes, the smoke thick): someone walking past within 0.3 u stops at the yard's edge, lifts the head, sniffs three times,
        /// smiles (a nod) and walks on to <paramref name="to"/>. <see cref="CampScene.a"/>: the sniff.</summary>
        public static HouseUse SniffTheSmoke(int who, Vector2 from, Vector2 to, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.SmokeSniff, t0, lot));
            var s = u.scene;
            var w = new Who(u, who, from);
            var stop = lot.At(0.05f, -0.29f);
            w.Go(stop, lot.At(SH.Chimney));
            var sn = w.Do(1.0f, SniffAirPose, DollStyle.Stand, lot.At(SH.Chimney));
            s.a = sn.from;
            w.Do(0.5f, MarketPartScenes.NodPose);
            w.Go(to);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>The warm-wall bench's seat <paramref name="i"/> (0..1, SmokeTanSpots' WarmBench / WarmBench2) and the stand before it.</summary>
        public static Vector2 WarmSeat(SmokeTanLot lot, int i) => lot.At(SH.WarmSeats[Mathf.Clamp(i, 0, SH.WarmSeats.Length - 1)]);
        static Vector2 WarmFace(SmokeTanLot lot, Vector2 seat) => seat + lot.Dir(1f, 0f);

        /// <summary>b.3 (cold months, evenings; often in winter): <paramref name="sitters"/> walk to the warm-wall bench at the chimney's foot and sit
        /// with their backs to the warm stones; each turns round and lays both palms flat on the chimney (1 s), back to the lap; <paramref name="dozer"/>
        /// (an old one, or Nobody) dozes off (B44.b). <see cref="CampScene.a"/>: all seated.</summary>
        public static HouseUse WarmWall(int[] sitters, Vector2[] at, int dozer, SmokeTanLot lot, float sitFor, float t0)
        {
            var u = new HouseUse(Scene(CampUse.SmokeWarmWall, t0, lot));
            var s = u.scene;
            var ws = new Who[sitters.Length];
            float seated = 0f;
            for (int i = 0; i < sitters.Length && i < 2; i++)
            {
                ws[i] = new Who(u, sitters[i], at[i]);
                var seat = WarmSeat(lot, i);
                ws[i].Until(0.4f * i);
                ws[i].Go(seat + lot.Dir(1f, 0f) * 0.05f, seat);
                ws[i].Move(seat, 0.35f, SitWarmPose, WarmFace(lot, seat));
                seated = Mathf.Max(seated, ws[i].t);
            }
            s.a = seated;
            for (int i = 0; i < ws.Length && i < 2; i++)
            {
                var w = ws[i]; w.Until(seated, SitWarmPose);
                bool dz = sitters[i] == dozer;
                w.Do(0.6f + 0.9f * i, SitWarmPose, DollStyle.Stand, WarmFace(lot, w.at));
                w.Do(1.6f, PalmsToWallPose, DollStyle.Stand, WarmFace(lot, w.at));
                w.Until(seated + sitFor, dz ? DozeWallPose : SitWarmPose);
            }
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>b.4 (sometimes, at a.7 with someone on the warm-wall bench): the smoker comes over with one smoked fish and holds it out (B7.b);
        /// the sitter tears it in two and gives half back; both eat. <paramref name="sitter"/> is seated on <paramref name="seat"/> (0..2) from the
        /// start. <see cref="CampScene.a"/>: the hand-over; <see cref="CampScene.b"/>: the tear.</summary>
        public static HouseUse ShareAFish(int smoker, Vector2 from, int sitter, int seat, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.SmokeShare, t0, lot));
            var s = u.scene;
            var at = WarmSeat(lot, seat);
            var si = new Who(u, sitter, at); si.face = WarmFace(lot, at);
            var k = new Who(u, smoker, from);
            var fish = u.Thing(HouseThingKind.FishFlat); fish.Held(0f, k.m, HouseGrip.HandR, 0f);
            var give = at + lot.Dir(1f, -0.2f) * 0.085f;
            k.Go(give, at);
            si.Until(k.t - 0.4f, SitWarmPose);
            si.Do(0.4f, SitWarmPose, DollStyle.Stand, give);
            var o = k.Do(0.6f, MarketPartScenes.HandOutPose, DollStyle.Stand, at);
            si.Do(0.6f, SitWarmPose, DollStyle.Stand, give);
            s.a = o.from + 0.3f;
            fish.Held(s.a, si.m, HouseGrip.Hands, 0.15f);
            var tear = si.Do(0.8f, TearPose, DollStyle.Stand, give);
            s.b = tear.from + 0.45f;
            fish.Gone(s.b);
            var halfA = u.Thing(HouseThingKind.FishOpen); halfA.Held(s.b, si.m, HouseGrip.HandR, 0f);
            var halfB = u.Thing(HouseThingKind.FishOpen); halfB.Held(s.b, si.m, HouseGrip.HandL, 0f);
            k.Until(tear.to, null);
            var gv = si.Do(0.6f, GiveHalfPose, DollStyle.Stand, give);
            k.Do(0.6f, MarketPartScenes.TakeHandPose, DollStyle.Stand, at);
            halfA.Held(gv.from + 0.3f, k.m, HouseGrip.HandR, 0.15f);
            halfB.Held(gv.from + 0.3f, si.m, HouseGrip.HandR, 0.1f);
            si.Do(2.0f, SitEatPose, DollStyle.Stand, give);
            k.Do(2.0f, EatFishPose, DollStyle.Stand, at);
            halfA.Gone(k.t); halfB.Gone(si.t);
            k.Go(from);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>b.6 / d.9 (R B56 + B90.d's shoo; rare, a dog lives in the town): the dog creeps to <paramref name="table"/> (front paws up: it
        /// lifts 0.02), the worker at <paramref name="workerAt"/> (at <paramref name="work"/>) turns and shoos it (both hands flapping, a head shake), it drops and trots off to
        /// <paramref name="off"/>. The dog is a <see cref="HouseThingKind.Dog"/> stand-in here: the game's dog (DogScenes) plays its B56 part on
        /// the scene's times. <see cref="CampScene.a"/>: paws up; <see cref="CampScene.b"/>: the shoo.</summary>
        public static HouseUse PupShooed(int worker, Vector2 workerAt, Vector2 workFace, CampPoseFn work, Vector2 dogFrom, Vector2 table, Vector2 off, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.SmokePup, t0, lot));
            var s = u.scene;
            var w = new Who(u, worker, workerAt); w.face = workFace;
            var dog = u.Thing(HouseThingKind.Dog); dog.outward = Unit(table - dogFrom, Vector2.up);
            var near = table + Unit(dogFrom - table, Vector2.down) * 0.06f;
            float creep = (near - dogFrom).magnitude / 0.12f;
            dog.Ground(0f, dogFrom, 0f); dog.Ground(0.2f, near, 0f, creep);
            s.a = 0.2f + creep + 0.1f;
            dog.Ground(s.a, near, 0.02f, 0.2f);
            w.Until(s.a + 0.5f, work);
            w.face = w.at + Unit(near - w.at, lot.outward);
            var sh = w.Do(0.9f, ShopCounterScenes.ShooPose, DollStyle.Stand, near);
            s.b = sh.from;
            dog.Ground(sh.from + 0.35f, near, 0f, 0.15f);
            dog.Ground(sh.from + 0.55f, off, 0f, (off - near).magnitude / 0.35f);
            w.Do(0.6f, MarketPartScenes.NodPose, DollStyle.Stand, near);
            w.face = workFace; w.Do(1.0f, null, DollStyle.Stand, workFace);
            w.Until(sh.from + 0.55f + (off - near).magnitude / 0.35f + 0.2f);
            HousePieceScenes.Done(s);
            return u;
        }
    }
}
