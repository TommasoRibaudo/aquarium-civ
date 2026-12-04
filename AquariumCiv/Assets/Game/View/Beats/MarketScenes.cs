// #862 (docs/design/animation-specs.md B84.a-e): the market plaza's beats, as pure CampScene builders (the #692 kit): the stallholder
// setting out and packing up, a shopper browsing, a buy (1 in 4 haggled first), the shopping carried home (1 in 3 shown to someone met on
// the way), and the kids at the fruit stall (shooed off or given one). Every spot comes from the director (View/CampLife.Market.cs), from
// the plaza's stalls (SimLayout.PlazaStallSpots). What a beat shows in the hands or on a counter (a goods dot, the coin, the crate) is a
// MarketFx effect that CampLife.Market draws. The poses are named (PoseOf) so AnimBench clips can step them (Tools/AnimBench/clips/862-*).
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;

namespace AquariumCiv.View
{
    /// <summary>#862: what a <see cref="CampFxKind.Village"/> effect of a market scene does (its count is 100 + this; CampLife.Market draws it).</summary>
    public enum MarketFx
    {
        None,
        /// <summary>B84.a: the crate set on the counter; a goods dot pops onto the counter (value: which of 3); the crate taken off again.</summary>
        CrateDown, GoodsOut, GoodsIn, CrateUp,
        /// <summary>B84.b: a goods dot into the shopper's hand; back onto the counter.</summary>
        PickUp, PutBack,
        /// <summary>B84.c: the goods from the stallholder's hand to the shopper's; the coin on the counter; swept in; into the basket.</summary>
        HandOver, Coin, CoinSwept, IntoBasket,
        /// <summary>B84.d: the goods are gone from the basket at the home door.</summary>
        Unpacked,
        /// <summary>B84.e: the fruit held out to the kid; a piece shared to another kid (member: who).</summary>
        FruitGive, FruitShare,
    }

    /// <summary>#862: sizes for the market's beats (box units) [est].</summary>
    public static class MarketGeo
    {
        /// <summary>The counter's top (Pieces.MarketStall: 0.1 u) and how far a goods dot sits in from its front edge.</summary>
        public const float CounterTop = 0.1f, OnCounter = 0.03f;
        /// <summary>The fx count base, so market effects never read as a <see cref="VillageFx"/>.</summary>
        public const int FxBase = 100;
    }

    public static class MarketScenes
    {
        const int Nobody = VillageScenes.Nobody;
        /// <summary>#862: a stallholder stands this far behind the counter's middle; a shopper this far in front of it (B84.b: 0.12 u).</summary>
        public const float BehindCounter = 0.09f, BeforeCounter = 0.12f;
        /// <summary>B84.b: a browser's pace (walk × 0.7).</summary>
        public const float BrowseWalk = Walk * 0.7f;
        /// <summary>[est] B84.c: the share of buys haggled first (1 in 4); B84.d: of trips home shown to someone met (1 in 3); B84.e: shooed (1 in 2).</summary>
        public const float HaggleShare = 0.25f, ShowShare = 1f / 3f, ShooShare = 0.5f;

        static void Do(CampScene s, float t, MarketFx what, Vector2 at, float h = 0f, int member = -1, float value = 0f) =>
            s.Fx(t, CampFxKind.Village, G(at, h), value, MarketGeo.FxBase + (int)what, CampAnchor.Ground, member);

        /// <summary>The market effect an fx carries (None: not a market one).</summary>
        public static MarketFx FxOf(CampFx f) => f.kind == CampFxKind.Village && f.count >= MarketGeo.FxBase ? (MarketFx)(f.count - MarketGeo.FxBase) : MarketFx.None;

        // ================================================================== the poses (named for AnimBench)
        /// <summary>B84.a: one lift from the crate to the counter: arm x 90 → 60 over <paramref name="len"/> (the dot pops at the end).</summary>
        public static void LiftPose(ref DollPose p, float t, float len)
        {
            float u = Smooth(t / Mathf.Max(0.05f, len));
            p.armR = Lerp(new Vector3(90f, 0f, 6f), new Vector3(60f, 0f, 6f), u);
            p.armL = Lerp(p.armL, new Vector3(50f, 0f, -10f), 0.6f);
            p.lean += 10f * Bump(t, 0f, len);
        }
        /// <summary>B84.a: behind the counter, both hands on it (arms x 60), a small sway.</summary>
        public static void HandsOnCounterPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.3f);
            p.armL = Lerp(p.armL, new Vector3(60f, 0f, -12f), u); p.armR = Lerp(p.armR, new Vector3(60f, 0f, 12f), u);
            p.roll += 2f * Mathf.Sin(t * 1.3f);
        }
        /// <summary>B84.a: the crate set down on the counter (a squash 0.9 dip, lean 15).</summary>
        public static void SetDownPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.squash = 1f - 0.1f * b; p.lean += 15f * b;
            p.armL = new Vector3(70f - 20f * b, 0f, -16f); p.armR = new Vector3(70f - 20f * b, 0f, 16f);
            if (t > len * 0.45f && t < len * 0.6f) p.hit = 1f;
        }
        /// <summary>B84.b: lean in over the counter (lean 20, 0.4 s in).</summary>
        public static void LeanInPose(ref DollPose p, float t, float len) { p.lean += 20f * In(t, 0f, 0.4f); }
        /// <summary>B84.b: the item held up to look at (arm x 120, 1 s), the head tilted (roll 10), then lowered.</summary>
        public static void LookAtItemPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f));
            p.armR = Lerp(p.armR, new Vector3(120f, 0f, -4f), u);
            p.roll += 10f * u; p.lean += 6f * u;
        }
        /// <summary>B84.b: put it back (the arm down to the counter, a small squash).</summary>
        public static void PutBackPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.armR = Lerp(p.armR, new Vector3(70f, 0f, 4f), b); p.lean += 14f * b; p.squash = 1f - 0.05f * b;
            if (t > len * 0.45f && t < len * 0.6f) p.hit = 1f;
        }
        /// <summary>B84.b: the stallholder leans toward the shopper (lean 15) and spreads a hand over the goods (arm z −60 out, 0.6 s).</summary>
        public static void SpreadHandPose(ref DollPose p, float t, float len)
        {
            p.lean += 15f * In(t, 0f, 0.3f);
            float b = Bump(t, 0.2f, 0.6f);
            p.armL = Lerp(p.armL, new Vector3(70f, 0f, -60f), b);
        }
        /// <summary>B84.c beat 1: a point at the goods (arm x 90).</summary>
        public static void PointAtPose(ref DollPose p, float t, float len) { float u = In(t, 0f, 0.2f) * (1f - In(t, len - 0.15f, 0.15f)); p.armR = Lerp(p.armR, new Vector3(90f, 0f, 2f), u); p.lean += 6f * u; }
        /// <summary>B84.c beat 2 (B7.b's hand-over): the arm out across the counter (x 80) and back.</summary>
        public static void HandAcrossPose(ref DollPose p, float t, float len) { float b = Bump(t, 0f, len); p.armR = Lerp(p.armR, new Vector3(82f, 0f, 4f), b); p.lean += 12f * b; }
        /// <summary>B84.c beat 3: the coin put on the counter (arm down x 65, the hit as it lands).</summary>
        public static void PayPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len * 0.7f);
            p.armR = Lerp(p.armR, new Vector3(65f, 0f, 2f), b); p.lean += 14f * b;
            if (t > len * 0.3f && t < len * 0.42f) p.hit = 1f;
        }
        /// <summary>B84.c beat 3: the stallholder sweeps the coin in (arm z, 0.4 s).</summary>
        public static void SweepCoinPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, Mathf.Min(len, 0.4f));
            p.armR = new Vector3(Mathf.Lerp(p.armR.x, 62f, b), 0f, Mathf.Lerp(p.armR.z, -30f + 50f * Mathf.Clamp01(t / 0.4f), b));
            p.lean += 10f * b;
        }
        /// <summary>B84.c beat 4: the goods into the basket on the left arm (a squash dip, the right hand down to it).</summary>
        public static void IntoBasketPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.armR = Lerp(p.armR, new Vector3(40f, 0f, -24f), b); p.squash = 1f - 0.06f * b; p.lean += 8f * b;
        }
        /// <summary>B84.c beat 5 (B30.d's nod): a nod (lean 10, 0.35 s).</summary>
        public static void NodOncePose(ref DollPose p, float t, float len) { p.lean += 10f * Bump(t, 0.05f, 0.35f); }
        /// <summary>B84.c haggling, the shopper: two head jabs (lean ±8 at 0.5 s), the right hand up flat (arm x 100).</summary>
        public static void HaggleShopperPose(ref DollPose p, float t, float len)
        {
            p.lean += 8f * (Bump(t, 0.1f, 0.3f) + Bump(t, 0.9f, 0.3f));
            float u = In(t, 0.3f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f));
            p.armR = Lerp(p.armR, new Vector3(100f, 0f, 0f), u);
        }
        /// <summary>B84.c haggling, the stallholder: two head jabs (between the shopper's), then both arms out (z ±60): "what can I do?".</summary>
        public static void HaggleHolderPose(ref DollPose p, float t, float len)
        {
            p.lean += 8f * (Bump(t, 0.5f, 0.3f) + Bump(t, 1.3f, 0.3f));
            float u = In(t, 0.8f, 0.25f) * (1f - In(t, len - 0.2f, 0.2f));
            p.armL = Lerp(p.armL, new Vector3(30f, 0f, -60f), u); p.armR = Lerp(p.armR, new Vector3(30f, 0f, 60f), u);
        }
        /// <summary>B84.d: the full basket on the arm, held lower, a heavier walk (the bob × 0.8, a lean back).</summary>
        public static void CarryFullPose(ref DollPose p, float t, float len)
        {
            p.offset.y *= 0.8f; p.lean -= 4f; p.roll += 3f * Mathf.Sin(t * 5.2f);
            p.armL = new Vector3(18f, 0f, -18f);
        }
        /// <summary>B84.d: the basket lifted to show what's in it (x 100, 1 s).</summary>
        public static void ShowBasketPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f));
            p.armL = Lerp(new Vector3(18f, 0f, -18f), new Vector3(100f, 0f, 4f), u); p.lean -= 4f * u;
        }
        /// <summary>B84.d: the one shown leans in (lean 18) and nods.</summary>
        public static void LeanInNodPose(ref DollPose p, float t, float len) { p.lean += 18f * In(t, 0f, 0.3f) * (1f - In(t, len - 0.2f, 0.2f)) + 8f * Bump(t, len * 0.6f, 0.3f); }
        /// <summary>B84.e: a slow sneaky reach toward the fruit (arm x 100), crouched a little.</summary>
        public static void ReachPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, len * 0.8f);
            p.armR = Lerp(p.armR, new Vector3(100f, 0f, 2f), u); p.lean += 16f * u; p.squash = 1f - 0.08f * u;
        }
        /// <summary>B84.e (B17.b's shoo): two flaps of the hand toward the kid.</summary>
        public static void ShooAwayPose(ref DollPose p, float t, float len)
        {
            float k = Bump(t, 0f, len);
            p.armR = Lerp(p.armR, new Vector3(75f, 0f, 10f - 60f * Mathf.Abs(Mathf.Sin(t / len * 2f * Mathf.PI))), k); p.lean += 6f * k;
        }
        /// <summary>B84.e: one piece held out to the kid (arm x 80, a lean down).</summary>
        public static void HoldOutPose(ref DollPose p, float t, float len) { float b = Bump(t, 0f, len); p.armR = Lerp(p.armR, new Vector3(80f, 0f, 4f), b); p.lean += 18f * b; }
        /// <summary>B84.e: sitting on the plaza's edge, legs dangling, the head turning after the buying.</summary>
        public static void SitWatchPose(ref DollPose p, float t, float len)
        {
            Seated(ref p);
            p.yaw += 25f * Mathf.Sin(t * 0.9f); p.roll += 3f * Mathf.Sin(t * 2.1f);
        }

        /// <summary>B84.e tag (B2.a's touch): a beat after they stop, the chaser's right arm shoots out (0.1 s), the hit at <see cref="TagHitAt"/>, held, back.</summary>
        public static void TagTouchPose(ref DollPose p, float t, float len)
        {
            float u = In(t, TagHitAt - 0.1f, 0.1f) * (1f - In(t, TagHitAt + 0.35f, 0.35f));
            p.armR = Lerp(p.armR, new Vector3(95f, 0f, 8f), u); p.armL = Lerp(p.armL, new Vector3(40f, 0f, -14f), u); p.lean += 20f * u;
            if (t >= TagHitAt && t < TagHitAt + 0.1f) p.hit = 1f;
        }
        /// <summary>B84.e tag (B2.a's Flinch): the touched runner jolts back 0.04 u, squash 0.9, arms up to the chest, then laughs it off.</summary>
        public static void TaggedPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.12f) * (1f - In(t, 0.45f, 0.3f)); // from the hit (the director starts it there)
            p.offset.z += 0.04f * u; p.squash *= 1f - 0.1f * u; p.lean -= 10f * u;
            p.armL = Lerp(p.armL, new Vector3(70f, 0f, -30f), u); p.armR = Lerp(p.armR, new Vector3(70f, 0f, 30f), u);
        }
        /// <summary>B84.e tag (B2.a's wind-up): the new chaser spins once (0.4 s) and bounces twice.</summary>
        public static void TagWindUpPose(ref DollPose p, float t, float len)
        {
            p.yaw += 360f * In(t, 0f, 0.4f);
            float b = Bump(t, 0.4f, 0.25f) + Bump(t, 0.65f, 0.25f);
            p.offset.y += 0.02f * b; p.squash *= 1f - 0.06f * Bump(t, 0.35f, 0.1f);
        }
        /// <summary>B84.e tag's end beat (B2.a): dropped on the ground, panting (a quick breath bob).</summary>
        public static void PantPose(ref DollPose p, float t, float len) { Seated(ref p); p.lean += 8f + 4f * Mathf.Sin(t * 9f); p.offset.y += 0.002f * Mathf.Abs(Mathf.Sin(t * 9f)); }
        /// <summary>B84.e under the counter (B54.s): on hands and knees.</summary>
        public static void CrawlUnderPose(ref DollPose p, float t, float len) => CampScenes6.CrawlPose(ref p, t, len);
        /// <summary>B84.e under the counter (B54.s): stopped under the middle, giggling (a bob, the head turning).</summary>
        public static void GiggleUnderPose(ref DollPose p, float t, float len) { CampScenes6.CrawlPose(ref p, t, len); p.offset.y += 0.004f * Mathf.Abs(Mathf.Sin(t * 14f)); p.yaw += 25f * Mathf.Sin(t * 2.5f); }
        /// <summary>B84.e: the stallholder bends to look under the counter (lean 35, the head down), and straightens, shaking the head.</summary>
        public static void PeerUnderPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.4f) * (1f - In(t, len - 0.5f, 0.4f));
            p.lean += 35f * u; p.armL = Lerp(p.armL, new Vector3(60f, 0f, -12f), u); p.armR = Lerp(p.armR, new Vector3(60f, 0f, 12f), u);
            p.yaw += 15f * Mathf.Sin(t * 5f) * (1f - u);
        }

        /// <summary>The poses by name (AnimBench clips' <c>"pose"</c>).</summary>
        public static CampPoseFn PoseOf(string name) => name switch
        {
            "MarketLift" => LiftPose, "HandsOnCounter" => HandsOnCounterPose, "SetDown" => SetDownPose,
            "LeanIn" => LeanInPose, "LookAtItem" => LookAtItemPose, "PutBack" => PutBackPose, "SpreadHand" => SpreadHandPose,
            "PointAt" => PointAtPose, "HandAcross" => HandAcrossPose, "Pay" => PayPose, "SweepCoin" => SweepCoinPose,
            "IntoBasket" => IntoBasketPose, "NodOnce" => NodOncePose, "HaggleShopper" => HaggleShopperPose, "HaggleHolder" => HaggleHolderPose,
            "CarryFull" => CarryFullPose, "ShowBasket" => ShowBasketPose, "LeanInNod" => LeanInNodPose,
            "Reach" => ReachPose, "ShooAway" => ShooAwayPose, "HoldOut" => HoldOutPose, "SitWatch" => SitWatchPose,
            "TagTouch" => TagTouchPose, "Tagged" => TaggedPose, "Pant" => PantPose, "CrawlUnder" => CrawlUnderPose, "GiggleUnder" => GiggleUnderPose,
            "PeerUnder" => PeerUnderPose, "TagWindUp" => TagWindUpPose,
            _ => null,
        };

        // ================================================================== B84.a setting out / packing up
        /// <summary>B84.a: the stallholder carries the crate from the hall's door (<paramref name="hallDoor"/>) to behind the counter (<paramref name="counter"/>,
        /// its customer side toward <paramref name="front"/>), sets it on the counter, lifts the goods out one by one (3 lifts, a dot pops onto the counter
        /// each), and stands behind the counter, hands on it. <paramref name="packUp"/>: the same backwards (16 h): the goods back in, the crate to the hall.
        /// <see cref="CampScene.a"/>: the crate on the counter; <see cref="CampScene.b"/>: the last lift.</summary>
        public static CampScene SetOut(int holder, Vector2 at, Vector2 hallDoor, Vector2 counter, Vector2 front, bool packUp, float t0)
        {
            front = Unit(front, Vector2.down);
            var behind = counter - front * BehindCounter;
            var s = new CampScene(packUp ? CampUse.StallPackUp : CampUse.StallSetOut, t0, counter) { holdFocus = true, p0 = counter, p1 = front };
            int m = s.Add(holder);
            float t = 0f;
            var onCounter = counter + front * 0.0f;
            if (!packUp)
            {
                float w = WalkTime(at, hallDoor, Walk);
                s.Part(m, 0f, w, hallDoor, hallDoor + (hallDoor - at), DollStyle.Stand, null, PropKind.None, Walk); t = w;
                s.Part(m, t, t + 0.5f, hallDoor, counter, DollStyle.Stand, CrouchPose); t += 0.5f; // lift the crate
                float w2 = WalkTime(hallDoor, behind, Walk);
                var carry = s.Part(m, t, t + w2, behind, counter, DollStyle.Stand, null, PropKind.Block, Walk); carry.slot = PropSlot.Arms; t += w2;
                var down = s.Part(m, t, t + 0.6f, behind, counter, DollStyle.Stand, SetDownPose, PropKind.Block); down.slot = PropSlot.Arms;
                s.a = t + 0.3f; Do(s, s.a, MarketFx.CrateDown, onCounter, MarketGeo.CounterTop); t += 0.6f;
                for (int i = 0; i < 3; i++)
                {
                    s.Part(m, t, t + 0.8f, behind, counter, DollStyle.Stand, LiftPose);
                    Do(s, t + 0.75f, MarketFx.GoodsOut, onCounter, MarketGeo.CounterTop, m, i);
                    t += 0.8f;
                }
                s.b = t;
                s.Part(m, t, t + 2.5f, behind, counter, DollStyle.Stand, HandsOnCounterPose); t += 2.5f;
                return s;
            }
            // packing up: from behind the counter
            float w0 = WalkTime(at, behind, Walk);
            s.Part(m, 0f, w0, behind, counter, DollStyle.Stand, null, PropKind.None, Walk); t = w0;
            for (int i = 2; i >= 0; i--)
            {
                s.Part(m, t, t + 0.8f, behind, counter, DollStyle.Stand, (ref DollPose p, float u, float l) => LiftPose(ref p, l - u, l));
                Do(s, t + 0.1f, MarketFx.GoodsIn, onCounter, MarketGeo.CounterTop, m, i);
                t += 0.8f;
            }
            s.b = t;
            var up = s.Part(m, t, t + 0.6f, behind, counter, DollStyle.Stand, SetDownPose, PropKind.Block); up.slot = PropSlot.Arms;
            s.a = t + 0.3f; Do(s, s.a, MarketFx.CrateUp, onCounter, MarketGeo.CounterTop); t += 0.6f;
            float wb = WalkTime(behind, hallDoor, Walk);
            var back = s.Part(m, t, t + wb, hallDoor, hallDoor + (hallDoor - behind), DollStyle.Stand, null, PropKind.Block, Walk); back.slot = PropSlot.Arms; t += wb;
            s.Part(m, t, t + 0.5f, hallDoor, hallDoor + (hallDoor - behind), DollStyle.Stand, CrouchPose);
            return s;
        }

        // ================================================================== B84.b browsing
        /// <summary>B84.b: the shopper walks the stalls slowly (walk × 0.7), stops 0.12 u in front of each counter in <paramref name="counters"/> (1 or 2),
        /// leans in, picks one item up (a dot into the hand), holds it up to look at it (1 s, the head tilted), puts it back and moves on. Each counter's
        /// stallholder (<paramref name="holders"/>, <see cref="Nobody"/>: none) leans toward them and spreads a hand over the goods.
        /// <see cref="CampScene.a"/>: the first pick-up.</summary>
        public static CampScene Browse(int shopper, Vector2 at, IList<(Vector2 counter, Vector2 front)> counters, IList<int> holders, IList<Vector2> holderAt, float t0)
        {
            int n = Mathf.Clamp(counters.Count, 1, 2);
            var s = new CampScene(CampUse.StallBrowse, t0, counters[0].counter) { holdFocus = true };
            int m = s.Add(shopper);
            float t = 0f; var cur = at;
            for (int i = 0; i < n; i++)
            {
                var (counter, front) = counters[i];
                front = Unit(front, Vector2.down);
                var stand = counter + front * BeforeCounter;
                float w = WalkTime(cur, stand, BrowseWalk);
                s.Part(m, t, t + w, stand, counter, DollStyle.Stand, null, PropKind.Basket, BrowseWalk).slot = PropSlot.Arms; t += w;
                int h = i < holders.Count && holders[i] != Nobody ? s.Add(holders[i]) : -1;
                var hAt = h >= 0 ? holderAt[i] : default;
                if (h >= 0) s.Part(h, t, t + 1.0f, hAt, stand, DollStyle.Stand, SpreadHandPose);
                s.Part(m, t, t + 0.4f, stand, counter, DollStyle.Stand, LeanInPose, PropKind.Basket).slot = PropSlot.Arms;
                Do(s, t + 0.4f, MarketFx.PickUp, counter, MarketGeo.CounterTop, m);
                if (i == 0) s.a = t + 0.4f;
                s.Part(m, t + 0.4f, t + 1.6f, stand, counter, DollStyle.Stand, LookAtItemPose, PropKind.Basket).slot = PropSlot.Arms;
                s.Part(m, t + 1.6f, t + 2.1f, stand, counter, DollStyle.Stand, PutBackPose, PropKind.Basket).slot = PropSlot.Arms;
                Do(s, t + 1.85f, MarketFx.PutBack, counter, MarketGeo.CounterTop, m);
                if (h >= 0) s.Part(h, t + 1.0f, t + 2.1f, hAt, stand, DollStyle.Stand, HandsOnCounterPose);
                t += 2.1f; cur = stand;
            }
            s.b = t;
            return s;
        }

        // ================================================================== B84.c buying
        /// <summary>B84.c: at the chosen stall: (haggled: two head jabs each, the shopper's hand up flat, the stallholder's arms out, 2 s) the shopper points
        /// at the goods (0.6 s), the stallholder hands them across (1 s, the dot hand to hand), the shopper puts a coin on the counter and the stallholder
        /// sweeps it in (1 s), the goods go into the basket (0.5 s), a nod each (0.6 s), and the shopper turns away. <see cref="CampScene.a"/>: the hand-over,
        /// <see cref="CampScene.b"/>: the coin's landing.</summary>
        public static CampScene Buy(int shopper, Vector2 at, int holder, Vector2 holderAt, Vector2 counter, Vector2 front, bool haggle, float t0)
        {
            front = Unit(front, Vector2.down);
            var stand = counter + front * BeforeCounter;
            var behind = counter - front * BehindCounter;
            var s = new CampScene(CampUse.StallBuy, t0, counter) { holdFocus = true, kind = haggle ? 1 : 0 };
            int m = s.Add(shopper);
            int h = holder != Nobody ? s.Add(holder) : -1;
            float w = WalkTime(at, stand, Walk);
            s.Part(m, 0f, w, stand, counter, DollStyle.Stand, null, PropKind.Basket, Walk).slot = PropSlot.Arms;
            if (h >= 0) s.Part(h, 0f, w, behind, stand, DollStyle.Stand, HandsOnCounterPose, PropKind.None, Walk);
            float t = w;
            void Both(float len, CampPoseFn shopperPose, CampPoseFn holderPose)
            {
                s.Part(m, t, t + len, stand, behind, DollStyle.Stand, shopperPose, PropKind.Basket).slot = PropSlot.Arms;
                if (h >= 0) s.Part(h, t, t + len, behind, stand, DollStyle.Stand, holderPose);
                t += len;
            }
            if (haggle) Both(2f, HaggleShopperPose, HaggleHolderPose);
            Both(0.6f, PointAtPose, HandsOnCounterPose);                       // 1 point
            s.a = t + 0.5f;
            Do(s, s.a, MarketFx.HandOver, counter, MarketGeo.CounterTop, h >= 0 ? h : m);
            Both(1f, HandAcrossPose, HandAcrossPose);                          // 2 hand over
            s.b = t + 0.35f;
            Do(s, s.b, MarketFx.Coin, counter, MarketGeo.CounterTop, m);
            Do(s, t + 0.75f, MarketFx.CoinSwept, counter, MarketGeo.CounterTop, h >= 0 ? h : m);
            float pay = t;
            s.Part(m, t, t + 1f, stand, behind, DollStyle.Stand, PayPose, PropKind.Basket).slot = PropSlot.Arms;   // 3 pay
            if (h >= 0) { s.Part(h, t, t + 0.55f, behind, stand, DollStyle.Stand, HandsOnCounterPose); s.Part(h, t + 0.55f, t + 1f, behind, stand, DollStyle.Stand, SweepCoinPose); }
            t = pay + 1f;
            Do(s, t + 0.25f, MarketFx.IntoBasket, stand, 0.06f, m);
            Both(0.5f, IntoBasketPose, HandsOnCounterPose);                    // 4 into the basket
            Both(0.6f, NodOncePose, NodOncePose);                              // 5 a nod each
            var away = stand + front * 0.25f;
            s.Part(m, t, t + 0.8f, away, away + front, DollStyle.Stand, null, PropKind.FoodBasket, Walk).slot = PropSlot.Arms;
            if (h >= 0) s.Part(h, t, t + 0.8f, behind, stand, DollStyle.Stand, HandsOnCounterPose);
            return s;
        }

        // ================================================================== B84.d carrying it home
        /// <summary>B84.d: the shopper walks home with the full basket (held lower, a heavier walk); with <paramref name="neighbour"/> (≠ <see cref="Nobody"/>,
        /// 1 trip in 3) they meet on the way: both stop, the basket is lifted to show (x 100, 1 s), the other leans in and nods; then on home, where the
        /// goods are gone from the basket at the door. <see cref="CampScene.a"/>: the show (−1: none).</summary>
        public static CampScene CarryHome(int shopper, Vector2 at, Vector2 door, int neighbour, Vector2 neighbourAt, float t0)
        {
            var s = new CampScene(CampUse.ShopCarry, t0, door) { followReach = 1.2f, a = -1f };
            int m = s.Add(shopper);
            const float Heavy = Walk * 0.85f;
            float t = 0f; var cur = at;
            if (neighbour != Nobody)
            {
                int o = s.Add(neighbour);
                var meet = Vector2.Lerp(at, door, 0.4f);
                var dir = Unit(door - at, Vector2.right);
                var side = new Vector2(-dir.y, dir.x);
                var mine = meet; var theirs = meet + dir * 0.1f + side * 0.02f;
                float w = WalkTime(at, mine, Heavy);
                var walk = s.Part(m, 0f, w, mine, theirs, DollStyle.Stand, CarryFullPose, PropKind.FoodBasket, Heavy); walk.slot = PropSlot.Arms; walk.poseWalking = true;
                float wo = WalkTime(neighbourAt, theirs, Walk);
                s.Part(o, Mathf.Max(0f, w - wo), w, theirs, mine, DollStyle.Stand, null, PropKind.None, Walk);
                t = w; cur = mine;
                s.a = t;
                s.Part(m, t, t + 1f, mine, theirs, DollStyle.Stand, ShowBasketPose, PropKind.FoodBasket).slot = PropSlot.Arms;
                s.Part(o, t, t + 1.2f, theirs, mine, DollStyle.Stand, LeanInNodPose);
                t += 1.2f;
                s.Part(m, t, t + 0.6f, mine, theirs, DollStyle.Talk, null, PropKind.FoodBasket).slot = PropSlot.Arms;
                s.Part(o, t, t + 0.6f, theirs, mine, DollStyle.Talk);
                t += 0.6f;
                s.Part(m, t, t + 0.35f, mine, theirs, DollStyle.Stand, NodOncePose, PropKind.FoodBasket).slot = PropSlot.Arms; // the talk's end beat
                s.Part(o, t, t + 0.35f, theirs, mine, DollStyle.Stand, NodOncePose);
                t += 0.35f;
            }
            float wh = WalkTime(cur, door, Heavy);
            var home = s.Part(m, t, t + wh, door, door + (door - cur), DollStyle.Stand, CarryFullPose, PropKind.FoodBasket, Heavy); home.slot = PropSlot.Arms; home.poseWalking = true;
            t += wh;
            Do(s, t, MarketFx.Unpacked, door, 0f, m);
            s.Part(m, t, t + 0.4f, door, door + (door - cur), DollStyle.Stand, NodOncePose, PropKind.Basket).slot = PropSlot.Arms;
            s.b = t;
            return s;
        }

        // ================================================================== B84.e the kids hang about
        /// <summary>B84.e: 2–3 kids wander in and sit on the plaza's edge (<paramref name="seats"/>), legs dangling, heads turning after the buying; then
        /// kid 0 sneaks to the produce stall (<paramref name="counter"/>, its customer side <paramref name="front"/>) and reaches, slowly. <paramref name="shoo"/>:
        /// the stallholder shoos them (two flaps) and the kid runs back laughing; else the stallholder holds out one piece, the kid takes it, runs back and
        /// shares it with the others (B7.b). No stallholder: the kid looks round and runs back. <see cref="CampScene.a"/>: the reach's end.</summary>
        public static CampScene Kids(IList<int> kids, IList<Vector2> at, IList<Vector2> seats, Vector2 seatFace, int holder, Vector2 holderAt, Vector2 counter, Vector2 front, bool shoo, float t0)
        {
            int n = Mathf.Min(kids.Count, seats.Count);
            front = Unit(front, Vector2.down);
            var s = new CampScene(CampUse.StallKids, t0, counter) { holdFocus = true, kind = shoo ? 1 : 0 };
            float t = 0f;
            for (int i = 0; i < n; i++)
            {
                s.Add(kids[i]);
                t = Mathf.Max(t, WalkTime(at[i], seats[i], KidWalk));
            }
            for (int i = 0; i < n; i++) s.Part(i, 0f, t, seats[i], seatFace, DollStyle.Stand, null, PropKind.None, KidWalk);
            const float Watch = 3.5f;
            for (int i = 0; i < n; i++) { float ph = i * 0.7f; s.Part(i, t, t + Watch, seats[i], seatFace, DollStyle.Stand, (ref DollPose p, float u, float l) => SitWatchPose(ref p, u + ph, l)); }
            t += Watch;
            int h = holder != Nobody ? s.Add(holder) : -1;
            var behind = counter - front * BehindCounter;
            if (h >= 0) s.Part(h, 0f, t, behind, counter + front, DollStyle.Stand, HandsOnCounterPose);
            // the sneak: kid 0 creeps to the counter's corner and reaches
            var reachAt = counter + front * 0.09f;
            float creep = WalkTime(seats[0], reachAt, KidWalk * 0.6f);
            s.Part(0, t, t + creep, reachAt, counter, DollStyle.Stand, CrouchPose, PropKind.None, KidWalk * 0.6f).poseWalking = true;
            for (int i = 1; i < n; i++) s.Part(i, t, t + creep + 1.4f, seats[i], reachAt, DollStyle.Stand, (ref DollPose p, float u, float l) => { Seated(ref p); p.lean += 10f; });
            if (h >= 0) s.Part(h, t, t + creep, behind, counter + front, DollStyle.Stand, HandsOnCounterPose);
            t += creep;
            s.Part(0, t, t + 1.4f, reachAt, counter, DollStyle.Stand, ReachPose);
            s.a = t + 1.4f;
            if (h >= 0) s.Part(h, t, t + 1.0f, behind, reachAt, DollStyle.Stand, HandsOnCounterPose);
            t += 1.4f;
            var flee = seats[0] + (seats[0] - counter).normalized * 0.04f;
            if (h < 0 || shoo)
            {
                if (h >= 0) s.Part(h, t - 0.4f, t + 0.8f, behind, reachAt, DollStyle.Stand, ShooAwayPose);
                var run = s.Part(0, t, t + 0.9f, flee, counter, DollStyle.Laugh, null, PropKind.None, KidRun); run.run = true;
                for (int i = 1; i < n; i++) s.Part(i, t, t + 0.9f, seats[i], seats[0], DollStyle.Laugh);
                t += 0.9f;
                for (int i = 0; i < n; i++) s.Part(i, t, t + 1.6f, i == 0 ? flee : seats[i], counter, DollStyle.Laugh);
                if (h >= 0) s.Part(h, t, t + 1.6f, behind, counter + front, DollStyle.Stand, HandsOnCounterPose);
                t += 1.6f;
                s.b = t;
            }
            else
            {
                s.Part(h, t - 0.3f, t + 1.0f, behind, reachAt, DollStyle.Stand, HoldOutPose);
                Do(s, t + 0.4f, MarketFx.FruitGive, counter, MarketGeo.CounterTop, 0);
                s.Part(0, t, t + 1.0f, reachAt, behind, DollStyle.Stand, HandAcrossPose);
                t += 1.0f;
                s.Part(0, t, t + 0.4f, reachAt, behind, DollStyle.Stand, NodOncePose);
                t += 0.4f;
                float back = WalkTime(reachAt, flee, KidRun);
                var run = s.Part(0, t, t + back, flee, seats[n > 1 ? 1 : 0], DollStyle.Stand, null, PropKind.None, KidRun); run.run = true;
                s.Part(h, t, t + back + 2.4f, behind, counter + front, DollStyle.Stand, HandsOnCounterPose);
                t += back;
                for (int i = 1; i < n; i++)
                {
                    float g0 = t + (i - 1) * 0.8f;
                    int me = i;
                    Do(s, g0 + 0.4f, MarketFx.FruitShare, seats[me], 0f, me);
                    s.Part(0, g0, g0 + 0.8f, flee, seats[me], DollStyle.Stand, HandAcrossPose);
                    s.Part(me, s.a, g0 + 0.8f, seats[me], flee, DollStyle.Stand, (ref DollPose p, float u, float l) => { Seated(ref p); float r = Bump(u, Mathf.Max(0f, l - 0.8f), 0.8f); p.armR = Lerp(p.armR, new Vector3(80f, 0f, 6f), r); });
                }
                t += Mathf.Max(0, n - 1) * 0.8f;
                for (int i = 0; i < n; i++) s.Part(i, t, t + 2f, i == 0 ? flee : seats[i], counter, DollStyle.Laugh);
                t += 2f;
                s.b = t;
            }
            // off they go
            for (int i = 0; i < n; i++)
            {
                var from = i == 0 ? flee : seats[i];
                var away = from + (from - counter).normalized * 0.3f;
                Go(s, i, t, 1.2f, away, away + (away - counter), KidWalk);
            }
            return s;
        }
    
        // ================================================================== B84.e the kids' tag round the stalls (B2.a, kept on the plaza)
        /// <summary>B84.e tag round the stalls [est]: rounds a tag is played on the plaza, the seconds of one, and how far round the course a runner gets in one.</summary>
        public const int TagRounds = 3;
        public const float TagRun = 2.4f, TagHold = 1.15f, TagHitAt = 0.45f, TagStride = 1.6f, TagTouchGap = 0.09f, TagJolt = 0.04f;

        /// <summary>A spot on the plaza's tag course: the oval inside the stalls (half-axes <paramref name="rx"/> along <paramref name="ax"/> and
        /// <paramref name="rz"/> across it), at angle <paramref name="th"/> (radians).</summary>
        public static Vector2 OnCourse(Vector2 c, Vector2 ax, float rx, float rz, float th) => c + ax * (rx * Mathf.Cos(th)) + new Vector2(-ax.y, ax.x) * (rz * Mathf.Sin(th));

        /// <summary>B84.e (B2.a's tag, kept on the plaza): the kids run in to spots round the course (the oval in front of the counters, round the
        /// stalls' middle); each round they all run round it the same way, the chaser gaining on the kid ahead and touching them (its arm out, the
        /// hit; the runner jolts back); the touched kid chases next. After <see cref="TagRounds"/> touches they drop and pant, laughing, then wander
        /// off. <see cref="CampScene.a"/>: the first touch; <see cref="CampScene.b"/>: the drop.</summary>
        public static CampScene StallTag(IList<int> kids, IList<Vector2> at, Vector2 centre, Vector2 along, float rx, float rz, int seed, float t0)
        {
            int n = kids.Count;
            along = Unit(along, Vector2.right);
            var s = new CampScene(CampUse.StallTag, t0, centre) { holdFocus = true };
            var th = new float[n];
            float a0 = BeatHash.U01(seed, 0, 8625) * Mathf.PI * 2f;
            float t = 0f;
            for (int i = 0; i < n; i++)
            {
                s.Add(kids[i]);
                th[i] = a0 + i * Mathf.PI * 2f / n;
                t = Mathf.Max(t, WalkTime(at[i], OnCourse(centre, along, rx, rz, th[i]), KidRun));
            }
            for (int i = 0; i < n; i++) { var p = OnCourse(centre, along, rx, rz, th[i]); s.Part(i, 0f, t, p, centre, DollStyle.Stand, null, PropKind.None, KidRun).run = true; }
            // B2.a's wind-up: the first chaser spins once and bounces twice; the others back off a step, waving
            int chaser = BeatHash.Pick(n, seed, 1, 8625);
            s.Part(chaser, t, t + 0.9f, OnCourse(centre, along, rx, rz, th[chaser]), centre, DollStyle.Stand, TagWindUpPose);
            for (int i = 0; i < n; i++) if (i != chaser) s.Part(i, t, t + 0.9f, OnCourse(centre, along, rx, rz, th[i]), centre, DollStyle.Wave);
            t += 0.9f;
            float r = Mathf.Max(rx, rz), touch = TagTouchGap / Mathf.Max(0.05f, r); // the touch, as an angle on the course
            for (int round = 0; round < TagRounds; round++)
            {
                // the target: the kid next ahead (the way they run: increasing angle)
                int target = -1; float gap = float.MaxValue;
                for (int i = 0; i < n; i++)
                {
                    if (i == chaser) continue;
                    float g = Mathf.Repeat(th[i] - th[chaser], Mathf.PI * 2f);
                    if (g < gap) { gap = g; target = i; }
                }
                if (target < 0) break;
                float run = TagRun;
                // in quarters, so the run follows the oval (a Part walks a straight line to its spot)
                var from = (float[])th.Clone();
                for (int q = 1; q <= 4; q++)
                {
                    float k = q / 4f;
                    for (int i = 0; i < n; i++)
                    {
                        float go = i == chaser ? TagStride + gap - touch : TagStride;
                        float a = from[i] + go * k, aPrev = from[i] + go * (k - 0.25f);
                        var to = OnCourse(centre, along, rx, rz, a);
                        float speed = (to - OnCourse(centre, along, rx, rz, aPrev)).magnitude / (run * 0.25f);
                        var face = OnCourse(centre, along, rx, rz, a + 0.3f);
                        s.Part(i, t + run * (k - 0.25f), t + run * k, to, face, DollStyle.Stand, null, PropKind.None, Mathf.Max(0.05f, speed)).run = true;
                    }
                }
                for (int i = 0; i < n; i++) th[i] = from[i] + (i == chaser ? TagStride + gap - touch : TagStride);
                t += run;
                if (round == 0) s.a = t;
                var cp = OnCourse(centre, along, rx, rz, th[chaser]); var tp = OnCourse(centre, along, rx, rz, th[target]);
                float hold = TagHold;
                s.Part(chaser, t, t + hold, cp, tp, DollStyle.Stand, TagTouchPose);
                // the runner stops, is touched, and jolts back (B2.a's Flinch: 0.04 u, from the hit)
                var jolt = tp + Unit(tp - cp, along) * TagJolt;
                s.Part(target, t, t + TagHitAt, tp, cp, DollStyle.Stand);
                s.Part(target, t + TagHitAt, t + hold, jolt, cp, DollStyle.Stand, TaggedPose, PropKind.None, TagJolt / 0.12f);
                for (int i = 0; i < n; i++) if (i != chaser && i != target) s.Part(i, t, t + hold, OnCourse(centre, along, rx, rz, th[i]), tp, DollStyle.Laugh);
                t += hold;
                chaser = target;
            }
            // the end beat: they drop and pant, laughing
            s.b = t;
            for (int i = 0; i < n; i++) { float ph = i * 0.5f; s.Part(i, t, t + 2.2f, OnCourse(centre, along, rx, rz, th[i]), centre, DollStyle.Stand, (ref DollPose p, float u, float l) => PantPose(ref p, u + ph, l)); }
            t += 2.2f;
            for (int i = 0; i < n; i++)
            {
                var from = OnCourse(centre, along, rx, rz, th[i]);
                var away = from + Unit(from - centre, along) * 0.3f;
                Go(s, i, t, 1.2f, away, away + (away - centre), KidWalk);
            }
            return s;
        }

        // ================================================================== B84.e play under the counters (B54.s's under-the-table)
        /// <summary>B84.e (B54.s's under-the-table, at a stall): two kids crawl in at one end of the counter (between its legs, under the top), stop
        /// under the middle and giggle, then crawl out at the far end laughing and run off. The stallholder (<see cref="VillageScenes.Nobody"/>: none)
        /// stands at the counter, bends to look under it when they giggle, and straightens, shaking the head. <paramref name="counter"/>: the
        /// counter's middle, its customer side toward <paramref name="front"/>. <see cref="CampScene.a"/>: both under the counter.</summary>
        public static CampScene StallUnder(int kidA, int kidB, Vector2 atA, Vector2 atB, int holder, Vector2 holderAt, Vector2 counter, Vector2 front, float t0)
        {
            front = Unit(front, Vector2.down);
            var along = new Vector2(-front.y, front.x);
            var endA = counter - along * UnderEnd; var endB = counter + along * UnderEnd;
            var s = CampScenes6.TableUnder(kidA, kidB, atA, atB, endA, endB, Nobody, default, counter, along, front, t0);
            s.use = CampUse.StallUnder; s.focus = counter;
            if (holder != Nobody)
            {
                int h = s.Add(holder);
                var behind = counter - front * BehindCounter;
                float end = s.Length;
                s.Part(h, 0f, s.a, behind, counter + front, DollStyle.Stand, HandsOnCounterPose);
                s.Part(h, s.a, s.a + 2.2f, behind, counter + front, DollStyle.Stand, PeerUnderPose);
                s.Part(h, s.a + 2.2f, Mathf.Max(s.a + 2.4f, end), behind, counter + front, DollStyle.Stand, HandsOnCounterPose);
            }
            return s;
        }

        /// <summary>B84.e: where the kids go in and come out, along the counter from its middle (its top is 0.26 u long: just past its ends).</summary>
        public const float UnderEnd = 0.18f;
    }
}
