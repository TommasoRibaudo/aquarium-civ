// #878 (B91.c and B91.d, docs/design/animation-specs.md, signed off by the owner 2026-12-09 with B91.11's option B: the tanner's house with a
// drying loft): people use the tannery, as pure CampScene builders on B86's kit. A hunter drops a rolled hide into the lime vat; the tanner stirs
// it with the long pole, lifts a hide out and hauls it over the scraping beam's high end and scrapes it down the slope (R ScrapeHide); a helper
// breaks bark on the heap and tips it into the bark vat (B: no bark pit, no tread); the stretched hides dry indoors (B91.11): carried in at the
// door, they show on the loft's rail, a step the camera does not see; the dry leather comes out folded. Life: kids pinch their noses (fond,
// never at the tanner), the dare at a vat's rim, the tanner washes at the bank, a break on the bark heap, the leather shown, the bench by the
// door (d.3 and d.4 cut in B: no frame, no lean-to; d.9 the dog: SmokehouseScenes.PupShooed at the beam). Every pose is a named static method
// (AnimBench clips Tools/AnimBench/clips/878-tan-*, written by Tools/AnimBench.Tests/SmokeTanClipTests). Every number [est].
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;
using Who = AquariumCiv.View.HousePieceScenes.Who;
using TB = AquariumCiv.View.TanneryB;

namespace AquariumCiv.View
{
    public static class TanneryScenes
    {
        static void Do(CampScene s, float t, SmokeTanFx what, Vector3 at, int member = -1, float value = 0f) => SmokehouseScenes.Do(s, t, what, at, member, value);
        static Vector2 G2(Vector3 v) => new Vector2(v.x, v.z);
        static float Hit(float t, float at) => SmokehouseScenes.Hit(t, at);
        static CampScene Scene(CampUse use, float t0, SmokeTanLot lot) => new CampScene(use, t0, lot.mid) { holdFocus = true, p0 = lot.mid, p1 = lot.outward };

        /// <summary>c.2: the stir's pushes (1 Hz, 3 s); c.4: the scrape's length (6 s, ScrapeBeat's strokes); the long pole's length.</summary>
        public const float StirFor = 3f, ScrapeFor = 6f, PoleLength = 0.26f;
        /// <summary>A hide (rolled on the shoulder, in the vat, over the beam, on the rail) and the folded leather: half widths.</summary>
        public const float HideHalf = 0.028f, LeatherHalf = 0.016f;

        // ================================================================== the poses (named for AnimBench)
        /// <summary>c.1: the rolled hide off the shoulder and dropped into the lime (arms x 120 → 40, bent 20; the hit: it drops in, a ring).</summary>
        public static void DropHidePose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0.1f, 0.4f); var a = Lerp(new Vector3(120f, 0f, -10f), new Vector3(40f, 0f, 4f), k);
            p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean += 20f * Bump(t, 0.1f, len - 0.1f); p.hit = Hit(t, 0.5f);
        }
        /// <summary>c.2: the long pole taken from where it leans (both hands x 90, a step's lean).</summary>
        public static void TakePolePose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len); var a = Lerp(new Vector3(30f, 0f, 8f), new Vector3(90f, 0f, 4f), b); p.armR = a; p.armL = new Vector3(a.x - 10f, 0f, -a.z); p.lean += 8f * b;
        }
        /// <summary>c.2 (R the cook's stir, B30, scaled to the pole): two-handed, leaning in (20) and back at 1 Hz, the pole pushed down into the
        /// vat on each lean in (the hit, a ring).</summary>
        public static void StirPolePose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f)), c = 0.5f - 0.5f * Mathf.Cos(t * Mathf.PI * 2f);
            p.lean += (4f + 18f * c) * k; p.armR = Lerp(new Vector3(70f, 0f, 4f), new Vector3(60f + 20f * c, 0f, 4f), k); p.armL = new Vector3(p.armR.x + 12f, 0f, -6f);
            float u = Mathf.Repeat(t, 1f); p.hit = u >= 0.45f && u < 0.55f && t < len - 0.3f ? 1f : 0f;
        }
        /// <summary>c.3 (new: the lift): the pole hooks a hide out of the vat (x 60, the hit), hauled up and back (Back ease, x 60 → 120, lean
        /// 20 → -5), dripping.</summary>
        public static void LiftHidePose(ref DollPose p, float t, float len)
        {
            float hook = In(t, 0f, 0.2f), up = Easing.Apply(Ease.Back, Mathf.Clamp01((t - 0.3f) / 0.5f));
            var a = Lerp(Lerp(new Vector3(40f, 0f, 6f), new Vector3(60f, 0f, 4f), hook), new Vector3(118f, 0f, 4f), up);
            p.armR = a; p.armL = new Vector3(a.x + 8f, 0f, -6f); p.lean += Mathf.Lerp(20f * hook, -5f, up); p.hit = Hit(t, 0.2f);
        }
        /// <summary>c.3: the wet hide carried before the body (both arms x 70, a little lean back with the weight).</summary>
        public static void CarryHidePose(ref DollPose p, float t, float len) { p.armR = new Vector3(70f, 0f, -8f); p.armL = new Vector3(70f, 0f, 8f); p.lean -= 5f; }
        /// <summary>c.3: hauled over the beam's high end (arms x 130 → 60, bent 20; the hit: it lands over it).</summary>
        public static void DrapeBeamPose(ref DollPose p, float t, float len)
        {
            float up = Bump(t, 0f, 0.5f), down = In(t, 0.3f, 0.3f);
            var a = Lerp(Lerp(new Vector3(70f, 0f, -8f), new Vector3(130f, 0f, -8f), up), new Vector3(60f, 0f, -4f), down);
            p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean += 20f * down; p.hit = Hit(t, 0.55f);
        }
        /// <summary>c.4 (R ScrapeHide, B42.a, at the beam): ChoreBeats' scrape on a loop, the two-handed knife (the Scraper) pushed down the slope;
        /// each contact a hit (tufts of hair fall).</summary>
        public static void ScrapeBeamPose(ref DollPose p, float t, float len)
        {
            float d = ChoreBeats.ScrapeBeat.Duration;
            if (t > len - 0.25f) { p.lean += 6f; p.armR = new Vector3(100f, 0f, 16f); p.armL = new Vector3(100f, 0f, -16f); p.extend = true; return; }
            ChoreBeats.Scrape(ref p, Mathf.Repeat(t, d)); p.armL = new Vector3(p.armR.x, 0f, -Mathf.Abs(p.armR.z));
        }
        /// <summary>The scrape's contacts in <paramref name="len"/> s (seconds into the pose), for the tufts and the hits' targets.</summary>
        public static int ScrapeContacts(float len, float[] into)
        {
            float d = ChoreBeats.ScrapeBeat.Duration, c = ChoreBeats.ScrapeBeat.ContactAt; int n = 0;
            for (float t = c; t < len - 0.25f && n < into.Length; t += d) into[n++] = t;
            return n;
        }
        /// <summary>c.5: kneeling at the bark heap, the mallet on a slab (CampPose.Tap: x 132 ↔ 165 every 0.5 s, the contact a hit; head first).</summary>
        public static void BarkTapPose(ref DollPose p, float t, float len)
        {
            CampScenes5.KneelPose(ref p, t, len); Tap(ref p, t, 0.5f, 132f, 165f); p.armL = new Vector3(70f, 0f, -12f);
        }
        /// <summary>c.5: the broken bark gathered into an armful (kneeling → up, both arms x 30 → 55 hugging).</summary>
        public static void GatherBarkPose(ref DollPose p, float t, float len)
        {
            float d = 1f - In(t, len * 0.5f, len * 0.4f); p.squash = Mathf.Lerp(1f, 0.74f, d); p.offset.y -= 0.025f * d; p.lean += 25f * d;
            var a = Lerp(new Vector3(30f, 0f, 12f), new Vector3(55f, 0f, -8f), In(t, 0.1f, len * 0.5f)); p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z);
        }
        /// <summary>c.5 (R B5.a's tip): the armful raised over the vat's rim and tipped in (arms x 55 → 110 out; the hit).</summary>
        public static void TipVatPose(ref DollPose p, float t, float len)
        {
            float up = Bump(t, 0f, len); var a = Lerp(new Vector3(55f, 0f, -8f), new Vector3(108f, 0f, 24f), up); p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean += 14f * up; p.hit = Hit(t, len * 0.5f);
        }
        /// <summary>c.8: the folded leather laid on the pile by the door (bent 35, both hands x 40; the hit: it lands).</summary>
        public static void LayLeatherPose(ref DollPose p, float t, float len)
        {
            float d = Bump(t, 0f, len); var a = Lerp(new Vector3(60f, 0f, -6f), new Vector3(38f, 0f, -4f), d); p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean += 35f * d; p.hit = Hit(t, len * 0.5f);
        }
        /// <summary>c.8: the folded leather held before the chest (both hands x 60).</summary>
        public static void HoldLeatherPose(ref DollPose p, float t, float len) { p.armR = new Vector3(60f, 0f, -6f); p.armL = new Vector3(60f, 0f, 6f); }

        // ---- B91.d life
        /// <summary>d.1 (new: hands to the face): a kid's nose pinched, both hands to the face (x 150, elbows in), walking or running past.</summary>
        public static void NosePinchPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.2f) * (1f - In(t, len - 0.15f, 0.15f)); p.armR = Lerp(p.armR, new Vector3(150f, 0f, -26f), k); p.armL = Lerp(p.armL, new Vector3(150f, 0f, 26f), k); p.lean += 6f * k;
        }
        /// <summary>d.1: a grown-up walks a little faster, the head turned away from the yard (yaw 25 for 1 s).</summary>
        public static void TurnAwayPose(ref DollPose p, float t, float len) { p.yaw += 25f * Bump(t, len * 0.3f, Mathf.Min(1.2f, len * 0.6f)); }
        /// <summary>d.2 (R B31.b's creep): bent low, arms out a little, slow.</summary>
        public static void CreepPose(ref DollPose p, float t, float len) { p.squash -= 0.1f; p.lean += 16f; p.armL = new Vector3(30f, 0f, -30f); p.armR = new Vector3(30f, 0f, 30f); }
        /// <summary>d.2: the peek over the vat's rim (lean 25, the hands on the rim x 55, 1 s).</summary>
        public static void PeerRimPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.25f) * (1f - In(t, len - 0.1f, 0.1f)); p.lean += 25f * k; p.lift += 0.006f * k; p.armR = Lerp(p.armR, new Vector3(55f, 0f, 8f), k); p.armL = Lerp(p.armL, new Vector3(55f, 0f, -8f), k);
        }
        /// <summary>d.2: the jump back (a hop, lean back 15, arms up a little) as the tanner turns.</summary>
        public static void JumpBackPose(ref DollPose p, float t, float len) { float b = Bump(t, 0f, len); p.offset.y += 0.02f * b; p.lean -= 15f * b; p.armL = new Vector3(60f, 0f, -30f); p.armR = new Vector3(60f, 0f, 30f); }
        /// <summary>d.2: the others cheer (arms up x 165, a hop).</summary>
        public static void CheerHopPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.15f) * (1f - In(t, len - 0.15f, 0.15f)); p.armR = Lerp(p.armR, new Vector3(165f, 0f, 20f), k); p.armL = Lerp(p.armL, new Vector3(165f, 0f, -20f), k);
            p.offset.y += 0.012f * Mathf.Abs(Mathf.Sin(t * 2.5f * Mathf.PI)) * k;
        }
        /// <summary>d.2: the tanner straightens from the beam and turns to the kids (a look, a lean back, the knife down).</summary>
        public static void TannerLookPose(ref DollPose p, float t, float len) { float k = In(t, 0f, 0.2f); p.lean -= 6f * k; p.armR = new Vector3(40f, 0f, 10f); p.armL = new Vector3(40f, 0f, -10f); }
        /// <summary>d.5 (R B4's kneel at the water): kneeling, scrubbing the arms (x 60 ↔ 40 at 2 Hz, out of step).</summary>
        public static void ScrubArmsPose(ref DollPose p, float t, float len)
        {
            BerryRabbitScenes.KneelPose(ref p, t, len); float f = Mathf.Sin(t * 2f * Mathf.PI * 2f);
            p.armR = new Vector3(50f + 10f * f, 0f, -18f); p.armL = new Vector3(50f - 10f * f, 0f, 18f);
        }
        /// <summary>d.5 (new: the arm sniff): still kneeling, the left arm up to the nose (x 110), the head down to it, then a face: a head shake ±10.</summary>
        public static void SniffArmPose(ref DollPose p, float t, float len)
        {
            BerryRabbitScenes.KneelPose(ref p, 1f, len);
            float up = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f)), shake = t > 0.7f ? 10f * Mathf.Sin((t - 0.7f) * 3f * Mathf.PI * 2f) * (1f - In(t, len - 0.3f, 0.3f)) : 0f;
            p.armL = Lerp(new Vector3(50f, 0f, 18f), new Vector3(110f, 0f, 30f), up); p.armR = new Vector3(30f, 0f, -10f); p.yaw += shake; p.lean += 6f * up;
        }
        /// <summary>d.5: up from the kneel (0.5 s).</summary>
        public static void StandUpPose(ref DollPose p, float t, float len) => BerryRabbitScenes.StandUpPose(ref p, t, len);
        /// <summary>d.6 (R B57.i at the mill's log pile): seated on the bark heap, a cup: sips every 3 s, turned to the neighbour between them.</summary>
        public static void HeapSipPose(ref DollPose p, float t, float len) { Seated(ref p); p.lift += HousePieceGeo.Lift(TB.HeapTop); SipChat(ref p, t, 0.6f, 3f, 12f); }
        public static void HeapSipLatePose(ref DollPose p, float t, float len) { Seated(ref p); p.lift += HousePieceGeo.Lift(TB.HeapTop); SipChat(ref p, t, 1.9f, 3f, -12f); }
        /// <summary>d.8 (R B7.a): seated on the bench by the door, chatting (a bob, a turn to the neighbour; one laughs at 2.5 s).</summary>
        public static void BenchChatPose(ref DollPose p, float t, float len)
        {
            Seated(ref p); p.lift += HousePieceGeo.Lift(TB.BenchSeat); p.yaw += 14f; p.offset.y += 0.004f * Mathf.Abs(Mathf.Sin(t * 5f)); p.armL = new Vector3(40f, 0f, 8f); p.armR = new Vector3(40f, 0f, -8f);
        }
        public static void BenchListenPose(ref DollPose p, float t, float len)
        {
            Seated(ref p); p.lift += HousePieceGeo.Lift(TB.BenchSeat); p.yaw -= 14f; float laugh = Bump(t, 2.5f, 0.7f);
            p.lean -= 8f * laugh; p.offset.y += 0.006f * Mathf.Abs(Mathf.Sin(t * 16f)) * laugh; p.armL = new Vector3(40f, 0f, 8f); p.armR = new Vector3(40f, 0f, -8f);
        }
        /// <summary>d.6 / d.8: sitting down onto a seat of the given top (the step back onto it).</summary>
        public static void SitHeapPose(ref DollPose p, float t, float len) { Seated(ref p); p.lift += HousePieceGeo.Lift(TB.HeapTop); }
        public static void SitBenchPose(ref DollPose p, float t, float len) { Seated(ref p); p.lift += HousePieceGeo.Lift(TB.BenchSeat); }
        /// <summary>d.7 (R B58's show-off): the finished leather held up in both hands (x 110, 1 s).</summary>
        public static void HoldUpLeatherPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f) * (1f - In(t, len - 0.3f, 0.3f)); var a = Lerp(new Vector3(60f, 0f, -6f), new Vector3(110f, 0f, -10f), k); p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean -= 4f * k;
        }
        /// <summary>d.7: the neighbour feels it (the right arm x 60, a rub across: z ±12 at 2 Hz).</summary>
        public static void RubLeatherPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f)); p.armR = Lerp(new Vector3(25f, 0f, 10f), new Vector3(66f, 0f, 12f * Mathf.Sin(t * 2f * Mathf.PI * 2f)), k); p.lean += 8f * k;
        }

        static void Sip(ref DollPose p, float t, float at)
        {
            float k = In(t, at, 0.35f) * (1f - In(t, at + 0.95f, 0.35f));
            p.armR = Lerp(new Vector3(30f, 0f, 12f), new Vector3(135f, 0f, -22f), k); p.lean -= 10f * k;
        }
        static void SipChat(ref DollPose p, float t, float first, float every, float turn)
        {
            float c = Mathf.Repeat(t - first, every);
            Sip(ref p, c + (t < first ? -10f : 0f), 0f);
            float chat = 1f - Bump(c, 0f, 1.4f);
            p.yaw += turn * chat; p.offset.y += 0.004f * Mathf.Abs(Mathf.Sin(t * 5f)) * chat;
        }

        static readonly (string name, CampPoseFn fn)[] Poses =
        {
            ("TanDropHide", DropHidePose), ("TanTakePole", TakePolePose), ("TanStirPole", StirPolePose), ("TanLiftHide", LiftHidePose), ("TanCarryHide", CarryHidePose),
            ("TanDrapeBeam", DrapeBeamPose), ("TanScrapeBeam", ScrapeBeamPose), ("TanBarkTap", BarkTapPose), ("TanGatherBark", GatherBarkPose), ("TanTipVat", TipVatPose),
            ("TanLayLeather", LayLeatherPose), ("TanHoldLeather", HoldLeatherPose), ("TanNosePinch", NosePinchPose), ("TanTurnAway", TurnAwayPose), ("TanCreep", CreepPose),
            ("TanPeerRim", PeerRimPose), ("TanJumpBack", JumpBackPose), ("TanCheerHop", CheerHopPose), ("TanLook", TannerLookPose), ("TanScrubArms", ScrubArmsPose),
            ("TanSniffArm", SniffArmPose), ("TanHeapSip", HeapSipPose), ("TanHeapSipLate", HeapSipLatePose), ("TanBenchChat", BenchChatPose), ("TanBenchListen", BenchListenPose),
            ("TanSitHeap", SitHeapPose), ("TanSitBench", SitBenchPose), ("TanHoldUpLeather", HoldUpLeatherPose), ("TanRubLeather", RubLeatherPose), ("TanStandUp", StandUpPose),
        };
        public static CampPoseFn PoseOf(string name) { foreach (var (n, f) in Poses) if (n == name) return f; return null; }
        public static string NameOf(CampPoseFn fn) { if (fn == null) return null; foreach (var (n, f) in Poses) if (f == fn) return n; return null; }

        // ================================================================== the things
        static HouseThing Pole(HouseUse u, SmokeTanLot lot)
        {
            var p = u.Thing(HouseThingKind.Pole); p.outward = lot.Right; p.length = PoleLength;
            p.Ground(0f, lot.At(TB.PoleRest), 0.125f, 0f, 0f, 15f);
            return p;
        }
        static HouseThing Hide(HouseUse u, float half = HideHalf) { var h = u.Thing(HouseThingKind.Hide); h.halfWidth = half; return h; }
        static Vector3 VatTop(SmokeTanLot lot, bool lime) => lime ? lot.At3(TB.LimeVat, TB.LimeRim - 0.008f) : lot.At3(TB.BarkVat, TB.BarkRim - 0.008f);
        /// <summary>The loft rail's hide spot <paramref name="i"/> (0..2), where a carried-in hide shows.</summary>
        public static Vector3 RailSpot(SmokeTanLot lot, int i) => lot.At3(TB.RailX[Mathf.Clamp(i, 0, 2)], TB.RailUp - 0.03f, TB.RailZ);
        static Vector3 BeamTop(SmokeTanLot lot) => lot.At3(Vector2.Lerp(TB.BeamLow, TB.BeamHigh, 0.8f), Mathf.Lerp(TB.BeamLowUp, TB.BeamHighUp, 0.8f) + 0.012f);

        // ================================================================== B91.c work
        /// <summary>c.1 (a hunt that brings a hide, HidesDrying +1): the hunter carries the rolled hide on the shoulder to the lime vat and drops it in
        /// (a ring, the white top ripples), then walks back. <see cref="CampScene.a"/>: in.</summary>
        public static HouseUse HideIn(int hunter, Vector2 from, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.TanHideIn, t0, lot));
            var s = u.scene;
            var w = new Who(u, hunter, from);
            var vat = lot.At(TB.LimeVat); var top = VatTop(lot, true);
            var hide = Hide(u); hide.Held(0f, w.m, HouseGrip.Back, 0f);
            w.Go(lot.At(TB.LimeStand), vat);
            var drop = w.Do(0.9f, DropHidePose, DollStyle.Stand, vat);
            hide.Held(drop.from + 0.1f, w.m, HouseGrip.Hands, 0.15f);
            s.a = drop.from + 0.5f;
            hide.Ground(s.a, G2(top), top.y, 0.1f); hide.Gone(s.a + 0.45f);
            s.Fx(s.a, CampFxKind.Droplets, top, 0.6f);
            Do(s, s.a, SmokeTanFx.Jolt, top, w.m, 1f);
            w.Do(0.4f);
            w.Go(from);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>c.2 (mornings): the tanner takes the long pole from where it leans, pushes and turns the hides in the lime (3 s, a ring each
        /// push) and leans the pole back. <see cref="CampScene.a"/>: the first push.</summary>
        public static HouseUse StirTheLime(int tanner, Vector2 from, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.TanStir, t0, lot));
            var s = u.scene;
            var w = new Who(u, tanner, from);
            var pole = Pole(u, lot);
            var rest = lot.At(TB.PoleRest); var vat = lot.At(TB.LimeVat); var top = VatTop(lot, true);
            w.Go(rest + lot.Dir(0.2f, -1f) * 0.05f, rest);
            var tp = w.Do(0.6f, TakePolePose, DollStyle.Stand, rest);
            pole.Held(tp.from + 0.3f, w.m, HouseGrip.Hands, 0.15f, 0f, 50f);
            w.Go(lot.At(TB.LimeStand), vat);
            var st = w.Do(StirFor, StirPolePose, DollStyle.Stand, vat);
            for (int i = 0; i < 3; i++) s.Fx(st.from + 0.5f + i, CampFxKind.Droplets, top, 0.45f);
            s.a = st.from + 0.5f;
            w.Go(rest + lot.Dir(0.2f, -1f) * 0.05f, rest);
            var back = w.Do(0.6f, TakePolePose, DollStyle.Stand, rest);
            pole.Ground(back.from + 0.3f, rest, 0.125f, 0.15f, 0f, 15f);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>c.3 + c.4 (every work morning while a hide is in): the pole hooks a hide out of the lime (it drips), the tanner leans the pole on
        /// the vat and carries the hide to the beam, hauls it over the high end, takes the two-handed knife and scrapes down the slope 6 s (tufts of
        /// hair fall each stroke). <see cref="CampScene.a"/>: over the beam; <see cref="CampScene.b"/>: the scrape starts.</summary>
        public static HouseUse BeamWork(int tanner, Vector2 from, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.TanBeam, t0, lot));
            var s = u.scene;
            var w = new Who(u, tanner, from);
            var pole = Pole(u, lot);
            var rest = lot.At(TB.PoleRest); var vat = lot.At(TB.LimeVat); var top = VatTop(lot, true);
            w.Go(rest + lot.Dir(0.2f, -1f) * 0.05f, rest);
            var tp = w.Do(0.6f, TakePolePose, DollStyle.Stand, rest);
            pole.Held(tp.from + 0.3f, w.m, HouseGrip.Hands, 0.15f, 0f, 50f);
            w.Go(lot.At(TB.LimeStand), vat);
            var lift = w.Do(0.9f, LiftHidePose, DollStyle.Stand, vat);
            var hide = Hide(u);
            hide.Ground(lift.from + 0.2f, G2(top), top.y); hide.Held(lift.from + 0.5f, w.m, HouseGrip.Hands, 0.3f);
            s.Fx(lift.from + 0.2f, CampFxKind.Droplets, top, 0.5f); s.Fx(lift.from + 0.75f, CampFxKind.Droplets, top, 0.35f);
            pole.Ground(lift.to, vat + lot.Dir(-1f, -0.6f) * 0.05f, 0.12f, 0.2f, 0f, 25f);
            var beamStand = lot.At(TB.BeamStand); var down = lot.At(TB.BeamLow);
            w.Go(beamStand, down, 0f, CarryHidePose);
            var dr = w.Do(0.8f, DrapeBeamPose, DollStyle.Stand, down);
            var bt = BeamTop(lot);
            s.a = dr.from + 0.55f;
            hide.Ground(s.a, G2(bt), bt.y, 0.15f);
            Do(s, s.a, SmokeTanFx.Jolt, bt, w.m, 1f);
            var sc = w.Do(ScrapeFor, ScrapeBeamPose, DollStyle.Stand, down, PropKind.Scraper);
            s.b = sc.from;
            var hits = new float[16]; int n = ScrapeContacts(ScrapeFor, hits);
            for (int i = 0; i < n; i++) s.Fx(sc.from + hits[i], CampFxKind.Dust, bt + new Vector3(0f, -0.01f, 0f), 0.35f);
            w.Do(0.5f, null, DollStyle.Stand, down, PropKind.Scraper);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>c.5 (a few times a day; B91.11: no pit, no tread): a helper kneels at the bark heap and breaks a slab with the mallet (three
        /// taps, chips), gathers the pieces in an armful and tips them into the bark vat. <see cref="CampScene.a"/>: the first tap;
        /// <see cref="CampScene.b"/>: tipped in.</summary>
        public static HouseUse BarkIn(int helper, Vector2 from, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.TanBark, t0, lot));
            var s = u.scene;
            var w = new Who(u, helper, from);
            var slab = lot.At(TB.BarkHeap) + lot.Dir(1f, -0.6f) * 0.03f;
            var stand = StrikeStand(slab, lot.Dir(0.85f, -0.5f), KneelTapReach + 0.025f, KneelTapSide, out var aim); // the heap's slab sits 0.025 up: a step further off
            var walkFrom = w.at; float t0w = w.t;
            w.Go(stand, aim, 0f, null, PropKind.Hammer);
            float turn = TurnBeat(walkFrom, stand, w.t - t0w, aim, 0.25f); // #917: square to the slab before the mallet goes up
            if (turn > 0f) w.Do(turn, null, DollStyle.Stand, aim, PropKind.Hammer);
            var tap = w.Do(1.6f, BarkTapPose, DollStyle.Stand, aim, PropKind.Hammer);
            s.a = tap.from + 0.25f;
            for (int i = 0; i < 3; i++) s.Fx(tap.from + 0.25f + 0.5f * i, CampFxKind.Dust, lot.At3(slab, 0.02f), 0.4f);
            w.Do(0.9f, GatherBarkPose, DollStyle.Stand, slab, PropKind.Bundle, PropSlot.Arms);
            var vat = lot.At(TB.BarkVat);
            w.Go(lot.At(TB.BarkStand), vat, 0f, null, PropKind.Bundle, PropSlot.Arms);
            var tip = w.Do(0.8f, TipVatPose, DollStyle.Stand, vat, PropKind.Bundle, PropSlot.Arms);
            s.b = tip.from + 0.4f;
            var top = VatTop(lot, false);
            s.Fx(s.b, CampFxKind.Dust, top, 0.5f);
            Do(s, s.b, SmokeTanFx.Jolt, top, w.m, 1f);
            w.Do(0.4f);
            w.Go(from);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>c.7 (B91.11: indoors): when a hide comes out of the liquor the tanner lifts it with the pole, carries it in at the door, and it
        /// shows on the loft's rail (spot <paramref name="rail"/>) while they are inside (<see cref="SmokeTanFx.RailHide"/>); out again.
        /// <see cref="CampScene.a"/>: in at the door; <see cref="CampScene.b"/>: on the rail.</summary>
        public static HouseUse StretchInTheLoft(int tanner, Vector2 from, SmokeTanLot lot, int rail, float t0)
        {
            var u = new HouseUse(Scene(CampUse.TanStretch, t0, lot));
            var s = u.scene;
            var w = new Who(u, tanner, from);
            var pole = Pole(u, lot);
            var rest = lot.At(TB.PoleRest); var vat = lot.At(TB.BarkVat); var top = VatTop(lot, false);
            w.Go(rest + lot.Dir(0.2f, -1f) * 0.05f, rest);
            var tp = w.Do(0.6f, TakePolePose, DollStyle.Stand, rest);
            pole.Held(tp.from + 0.3f, w.m, HouseGrip.Hands, 0.15f, 0f, 50f);
            w.Go(lot.At(TB.BarkStand), vat);
            var lift = w.Do(0.9f, LiftHidePose, DollStyle.Stand, vat);
            var hide = Hide(u);
            hide.Ground(lift.from + 0.2f, G2(top), top.y); hide.Held(lift.from + 0.5f, w.m, HouseGrip.Hands, 0.3f);
            s.Fx(lift.from + 0.2f, CampFxKind.Droplets, top, 0.5f);
            pole.Ground(lift.to, vat + lot.Dir(-1f, -0.4f) * 0.05f, 0.12f, 0.2f, 0f, 25f);
            var door = lot.At(TB.Door); var inside = door + lot.outward * -0.05f;
            w.Go(door + lot.outward * 0.04f, door, 0f, CarryHidePose);
            w.Go(door, inside, 0f, CarryHidePose);
            s.a = w.t;
            w.at = inside; w.Hide(3.0f);
            hide.Gone(s.a + 0.05f);
            var r = RailSpot(lot, rail);
            s.b = s.a + 1.6f;
            var onRail = Hide(u); onRail.Ground(s.b, G2(r), r.y);
            Do(s, s.b, SmokeTanFx.RailHide, r, w.m, rail);
            w.Go(door + lot.outward * 0.07f, door + lot.outward);
            w.Do(0.8f);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>c.8 (B91.11: indoors; when dry): the tanner goes in, the hide leaves the rail (<see cref="SmokeTanFx.RailBare"/>), they come out
        /// with it folded and lay it on the pile by the door (a Count fx). <paramref name="pile"/>: folded pieces already there.
        /// <see cref="CampScene.a"/>: off the rail; <see cref="CampScene.b"/>: on the pile.</summary>
        public static HouseUse LeatherDown(int tanner, Vector2 from, SmokeTanLot lot, int rail, int pile, float t0)
        {
            var u = new HouseUse(Scene(CampUse.TanTakeDown, t0, lot));
            var s = u.scene;
            var w = new Who(u, tanner, from);
            var r = RailSpot(lot, rail);
            var onRail = Hide(u); onRail.Ground(0f, G2(r), r.y);
            var lp = lot.At(TB.Leather);
            for (int i = 0; i < pile; i++) { var l = Hide(u, LeatherHalf); l.Ground(0f, lp, 0.006f + 0.008f * i); }
            var door = lot.At(TB.Door); var inside = door + lot.outward * -0.05f;
            w.Go(door + lot.outward * 0.03f, door);
            w.Go(door, inside);
            float inAt = w.t;
            w.at = inside; w.Hide(2.6f);
            s.a = inAt + 1.0f;
            onRail.Gone(s.a);
            Do(s, s.a, SmokeTanFx.RailBare, r, w.m, rail);
            var folded = Hide(u, LeatherHalf); folded.Held(w.t, w.m, HouseGrip.Hands, 0f);
            w.Go(door + lot.outward * 0.05f, lp, 0f, HoldLeatherPose);
            w.Go(lp + lot.outward * 0.045f + lot.Right * -0.01f, lp, 0f, HoldLeatherPose);
            var lay = w.Do(0.8f, LayLeatherPose, DollStyle.Stand, lp);
            s.b = lay.from + 0.4f;
            folded.Ground(s.b, lp, 0.006f + 0.008f * pile, 0.12f);
            Do(s, s.b, SmokeTanFx.Count, lot.At3(TB.Leather, 0f), w.m, 1f);
            w.Do(0.5f);
            HousePieceScenes.Done(s);
            return u;
        }

        // ================================================================== B91.d life
        /// <summary>d.1 (kids walking past within 0.3 u, often; grown-ups sometimes; fond, never at the tanner): the kids walk along the yard, pinch
        /// their noses (both hands to the face) and run past, stop beyond it and laugh; <paramref name="grown"/> (or Nobody) only walks a little
        /// faster, the head turned away. From <paramref name="from"/> to <paramref name="to"/> along the front. <see cref="CampScene.a"/>: the pinch.</summary>
        public static HouseUse NosesPinched(int[] kids, Vector2[] kidsAt, int grown, Vector2 grownAt, Vector2 to, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.TanNoses, t0, lot));
            var s = u.scene;
            var yardIn = lot.At(-0.05f, -0.32f);
            var along = Unit(to - yardIn, lot.Right);
            s.a = float.MaxValue;
            for (int i = 0; i < kids.Length; i++)
            {
                var k = new Who(u, kids[i], kidsAt[i], true);
                var off = lot.outward * (0.05f * i);
                k.Until(0.35f * i);
                k.Go(yardIn + off - along * 0.03f * i);
                s.a = Mathf.Min(s.a, k.t);
                k.Go(yardIn + off + along * 0.32f, null, 0f, NosePinchPose, PropKind.None, PropSlot.Hand, true);
                k.Go(to + off, null, 0f, null, PropKind.None, PropSlot.Hand, true);
                k.face = k.at + Unit(lot.mid - k.at, -along);
                k.Do(0.3f, null, DollStyle.Stand, lot.mid);
                k.Do(0.8f, i % 2 == 0 ? (CampPoseFn)SmokehouseScenes.GigglePose : null, i % 2 == 0 ? DollStyle.Stand : DollStyle.Laugh, lot.mid);
            }
            if (grown != VillageScenes.Nobody)
            {
                var g = new Who(u, grown, grownAt);
                g.Until(1.4f);
                g.Go(yardIn + lot.outward * 0.12f, null, Walk);
                g.Go(to + lot.outward * 0.14f + along * 0.25f, null, Walk * 1.5f, TurnAwayPose);
            }
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>d.2 (R B31.b and #404's dare; 2-3 kids, sometimes; B91.11: the peek at a vat's rim): the tanner scrapes at the beam; one kid
        /// creeps to the lime vat, peers in, and jumps back when the tanner turns; the others cheer. <see cref="CampScene.a"/>: the peek;
        /// <see cref="CampScene.b"/>: the tanner turns.</summary>
        public static HouseUse TheDare(int tanner, int dare, int[] others, Vector2 kidsAt, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.TanDare, t0, lot));
            var s = u.scene;
            var down = lot.At(TB.BeamLow);
            var t = new Who(u, tanner, lot.At(TB.BeamStand)); t.face = down;
            var bt = BeamTop(lot);
            var hide = Hide(u); hide.Ground(0f, G2(bt), bt.y);
            var d = new Who(u, dare, kidsAt, true);
            var vat = lot.At(TB.LimeVat);
            var rim = vat + Unit(kidsAt - vat, lot.outward) * (TB.LimeR + 0.045f);
            var watch = vat + Unit(kidsAt - vat, lot.outward) * 0.24f;
            var os = new Who[others.Length];
            for (int i = 0; i < others.Length; i++) { os[i] = new Who(u, others[i], kidsAt + lot.Right * (0.06f * (i + 1)), true); os[i].Go(watch + lot.Right * (0.07f * (i == 0 ? 1 : -1)) + lot.outward * 0.03f * i, vat); }
            d.Go(watch, vat);
            d.Go(rim, vat, KidWalk * 0.4f, CreepPose);
            var peer = d.Do(1.1f, PeerRimPose, DollStyle.Stand, vat);
            s.a = peer.from;
            s.b = peer.from + 0.7f;
            t.Until(s.b, ScrapeBeamPose, DollStyle.Stand, PropKind.Scraper);
            t.face = t.at + Unit(rim - t.at, lot.outward);
            t.Do(1.6f, TannerLookPose, DollStyle.Stand, rim, PropKind.Scraper);
            d.Move(rim + Unit(rim - vat, lot.outward) * 0.05f, 0.4f, JumpBackPose, vat);
            d.Go(watch + lot.outward * 0.05f, null, 0f, null, PropKind.None, PropSlot.Hand, true);
            d.face = d.at + Unit(vat - d.at, Vector2.up); d.Do(1.0f, SmokehouseScenes.GigglePose, DollStyle.Stand, vat);
            for (int i = 0; i < os.Length; i++) { os[i].Until(peer.to + 0.1f); os[i].Do(1.2f, CheerHopPose, DollStyle.Stand, vat); }
            t.face = down; t.Do(1.5f, ScrapeBeamPose, DollStyle.Stand, down, PropKind.Scraper);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>d.5 (end of the work day): the tanner kneels at the bank behind the yard, scrubs the arms (droplets), sniffs one arm, pulls a
        /// face (a head shake), scrubs again and goes. <see cref="CampScene.a"/>: kneeling.</summary>
        public static HouseUse TannerWashes(int tanner, Vector2 from, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.TanWash, t0, lot));
            var s = u.scene;
            var w = new Who(u, tanner, from);
            var bank = lot.At(TB.WashBank); var water = lot.At(TB.WashBank.x, TB.WaterZ + 0.05f);
            w.Go(bank, water);
            s.a = w.t;
            var sc = w.Do(2.0f, ScrubArmsPose, DollStyle.Stand, water);
            for (int i = 0; i < 3; i++) s.Fx(sc.from + 0.4f + 0.6f * i, CampFxKind.Droplets, lot.At3(TB.WashBank.x, 0.01f, TB.WaterZ), 0.35f);
            w.Do(1.6f, SniffArmPose, DollStyle.Stand, water);
            var sc2 = w.Do(1.4f, ScrubArmsPose, DollStyle.Stand, water);
            s.Fx(sc2.from + 0.5f, CampFxKind.Droplets, lot.At3(TB.WashBank.x, 0.01f, TB.WaterZ), 0.35f);
            w.Do(0.5f, StandUpPose, DollStyle.Stand, water);
            w.Go(from);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>The bark heap's seats (d.6: two, side by side, facing the camera) and the bench's (d.8).</summary>
        public static Vector2 HeapSeat(SmokeTanLot lot, int i) => lot.At(TB.BarkHeap.x - 0.02f + 0.05f * i, TB.BarkHeap.y - 0.01f);
        public static Vector2 BenchSeat(SmokeTanLot lot, int i) => lot.At(TB.Bench.x - TB.BenchHalf * 0.5f + TB.BenchHalf * i, TB.Bench.y);

        /// <summary>d.6 (R B57.i; the tanner and a helper, midday, often): they sit on the bark heap with a cup each and chat (sips out of step).
        /// d.8 (anyone tired from the yard, or the household in the evening): <paramref name="bench"/> true: the bench by the door, a chat (B7.a).
        /// <see cref="CampScene.a"/>: both seated.</summary>
        public static HouseUse SitAndChat(int a, Vector2 aAt, int b, Vector2 bAt, bool bench, SmokeTanLot lot, float sitFor, float t0)
        {
            var u = new HouseUse(Scene(bench ? CampUse.TanBench : CampUse.TanBreak, t0, lot));
            var s = u.scene;
            var wa = new Who(u, a, aAt); var wb = new Who(u, b, bAt);
            var sa = bench ? BenchSeat(lot, 0) : HeapSeat(lot, 0); var sb = bench ? BenchSeat(lot, 1) : HeapSeat(lot, 1);
            var fa = sa + lot.outward; var fb = sb + lot.outward;
            PropKind cup = bench ? PropKind.None : PropKind.Mug;
            CampPoseFn sit = bench ? SitBenchPose : SitHeapPose;
            wa.Go(sa + lot.outward * 0.05f, fa, 0f, null, cup); wb.Until(0.5f); wb.Go(sb + lot.outward * 0.05f, fb, 0f, null, cup);
            wa.Move(sa, 0.35f, sit, fa, cup); wb.Move(sb, 0.35f, sit, fb, cup);
            float t = Mathf.Max(wa.t, wb.t); wa.Until(t, sit, DollStyle.Stand, cup); wb.Until(t, sit, DollStyle.Stand, cup);
            s.a = t;
            wa.Do(sitFor, bench ? BenchChatPose : HeapSipPose, DollStyle.Stand, fa, cup);
            wb.Do(sitFor, bench ? BenchListenPose : HeapSipLatePose, DollStyle.Stand, fb, cup);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>d.7 (a neighbour passing; sometimes): the tanner comes out of the door with a finished piece from inside (B: the pile is by the
        /// door), holds it up; the neighbour stops, feels it (a rub) and nods; the tanner nods back. <see cref="CampScene.a"/>: held up.</summary>
        public static HouseUse ShowTheLeather(int tanner, int neighbour, Vector2 nAt, Vector2 nTo, SmokeTanLot lot, float t0)
        {
            var u = new HouseUse(Scene(CampUse.TanShow, t0, lot));
            var s = u.scene;
            var door = lot.At(TB.Door);
            var w = new Who(u, tanner, door + lot.outward * -0.05f);
            var n = new Who(u, neighbour, nAt);
            var piece = Hide(u, LeatherHalf); piece.Held(0f, w.m, HouseGrip.Hands, 0f);
            w.Hide(0.5f);
            var show = door + lot.outward * 0.11f;
            w.Go(show, show + lot.outward, 0f, HoldLeatherPose);
            var meet = show + lot.outward * 0.1f;
            n.Go(meet + lot.Right * -0.02f, show);
            float t = Mathf.Max(w.t, n.t); w.Until(t, HoldLeatherPose); n.Until(t);
            w.face = w.at + Unit(n.at - w.at, lot.outward);
            var up = w.Do(1.4f, HoldUpLeatherPose, DollStyle.Stand, n.at);
            s.a = up.from + 0.3f;
            n.Do(0.4f, null, DollStyle.Stand, w.at);
            n.Do(1.2f, RubLeatherPose, DollStyle.Stand, w.at);
            w.Do(0.4f, HoldLeatherPose, DollStyle.Stand, n.at);
            n.Do(0.5f, MarketPartScenes.NodPose, DollStyle.Stand, w.at);
            w.Do(0.5f, MarketPartScenes.NodPose, DollStyle.Stand, n.at);
            n.Go(nTo);
            w.Go(door, door + lot.outward * -1f, 0f, HoldLeatherPose);
            w.at = door + lot.outward * -0.05f; w.Hide(0.5f);
            piece.Gone(w.t - 0.5f);
            HousePieceScenes.Done(s);
            return u;
        }
    }
}
