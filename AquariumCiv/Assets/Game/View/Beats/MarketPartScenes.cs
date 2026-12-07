// B87 (docs/design/animation-specs.md, #922 / #928, signed off by the owner 2026-12-07 with the starred answer on all four questions):
// people use the new market's parts, as pure CampScene builders on B86's kit (HouseUse, HouseThing, HousePieceScenes.Who). The parts: the
// propped shutter of the shutter stalls AS2 / CS1 (up at setting-out, down at packing-up; down outside 8-16 h), the canvas tug of AS1 / CS2,
// CT2's three booth shutters, the market bell of AT1 / CT1 (the first stallholder rings it at 8 h; AT2 has no bell: a clap), and CV1's fish
// rack (the morning catch hung, one sold, a kid pokes one, the rest taken in). The moving parts are HouseThings: a Board kept at its hinge and
// turned by its tilt (deg from hanging down, outward), the Bell's swing, the Rope's end, the Sticks (props), the Fish. Every pose is a named
// static method (PoseOf / NameOf), so the AnimBench clips (Tools/AnimBench/clips/b87-*, written from these builders by
// Tools/AnimBench.Tests/MarketPartClipTests) step the same timelines. Every number [est] until the owner signs the clips off.
//
// The doll's reach (PegDoll: shoulder 0.12 up, arm 0.075): hands reach ~0.2 u standing, ~0.25 with a hop. The stall's shutter hangs from a
// hinge 0.272 up (its edge 0.187 when down: in reach), and propped up its edge is 0.251 up (out of reach): it is pushed up by hand from the
// hanging edge and swings on, and it is caught with a little hop to be let down.
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;
using Who = AquariumCiv.View.HousePieceScenes.Who;

namespace AquariumCiv.View
{
    /// <summary>B87.0: the parts as drawn (box units at scale 1; PiecesMarket's numbers) [est].</summary>
    public static class MarketPartGeo
    {
        /// <summary>AS2 / CS1 (PiecesMarket.Booth's PropShutter): the hinge's distance out from the stall's middle and its height; the board's
        /// length and half width; the propped tilt (the piece's 104 deg: 180 − 104 from hanging down); the props' x and their feet (out, up).</summary>
        public const float StallHingeOut = 0.075f, StallHingeH = 0.272f, StallBoard = 0.085f, StallHalfW = 0.135f, StallUpTilt = 76f,
            StallPropX = 0.125f, StallPropFootOut = 0.06f, StallPropFootH = 0.1f;
        /// <summary>CT2's booths (PiecesMarket.CT2Row's Shutters): three fronts 0.15 apart, the hinge on the front face, 0.17 up, a 0.07 board
        /// propped at 62 deg (118 from hanging down), half width 0.06.</summary>
        public const float BoothGap = 0.15f, BoothHingeOut = 0.004f, BoothHingeH = 0.17f, BoothBoard = 0.07f, BoothHalfW = 0.06f, BoothUpTilt = 118f;
        /// <summary>The shutter's swing up (ease-out) and its slow let-down (B87.a), seconds.</summary>
        public const float UpSeconds = 0.8f, DownSeconds = 1f;
        /// <summary>B87.1 (★ Q1): the stalls' shutters are up 8-16 view hours and drawn down outside them.</summary>
        public const float OpenHour = 8f, CloseHour = 16f;
        public static bool ShutterUpAt(float hour) => hour >= OpenHour && hour < CloseHour;
        /// <summary>The beats' windows after the hours (CampLife.TryMarketParts: the shutter goes up 8-9 h, down 16-17 h).</summary>
        public const float BeatWindow = 1f;
        static int ShutterPart(float h) => h < OpenHour ? 0 : h < CloseHour ? 1 : 2;
        /// <summary>B87.1: is a stall's shutter drawn up at <paramref name="hour"/> between beats? Today's last shutter beat
        /// (<paramref name="beat"/>: up or down, at <paramref name="beatHour"/>) holds until the next hour mark (8 or 16); else by the hour,
        /// shut through the morning window until the stallholder props it and up through the evening one until they let it down.</summary>
        public static bool ShutterShownUp(float hour, bool beat, bool beatUp, float beatHour)
        {
            if (beat && ShutterPart(beatHour) == ShutterPart(hour)) return beatUp;
            if (hour >= OpenHour && hour < OpenHour + BeatWindow) return false;
            if (hour >= CloseHour && hour < CloseHour + BeatWindow) return true;
            return ShutterUpAt(hour);
        }
        /// <summary>AT1 (PiecesMarket.AT1House): the bell rope's foot just outside the hall's left back corner (lot-local, x from the middle, z
        /// from the middle toward the back; the open ground floor is 0.19 high, too low for a grown-up doll of 0.213 to stand under), the eave
        /// corner it hangs from and the height its end rests at; the louvre's bell (height, its z).</summary>
        public const float RopeX = -0.245f, RopeZ = 0.165f, RopeTop = 0.36f, RopeEnd = 0.14f, BellH = 0.615f, BellZ = -0.015f;
        /// <summary>CT1's belfry is higher (the bell 0.68 up).</summary>
        public const float BellHCT1 = 0.68f;
        /// <summary>A pull: down (arms x 150 → 60, the knee bend) and back up; the bell's swing each pull.</summary>
        public const float PullDown = 0.35f, PullUp = 0.25f, BellSwing = 25f;
        /// <summary>CV1's fish rack (PiecesMarket.FishRack at x w/2 + 0.06, turned 90: the bar runs front to back): its middle, the bar's
        /// height and half length; the fish hang 0.03 below the bar, 0.0275 apart.</summary>
        public const float RackX = 0.24f, RackZ = 0f, RackBar = 0.175f, RackHalf = 0.08f, FishBelow = 0.03f, FishGap = 0.0275f;
        /// <summary>The most fish on the rack (as drawn).</summary>
        public const int RackFish = 5;
        /// <summary>B87.b: the morning's catch (CampLife.TryRack hangs 3 at 7-8 h) and the hours the rack carries fish (taken in at 16 h).</summary>
        public const int RackCatch = 3;
        public const float RackHang = 7f, RackIn = 16f;
        static int RackPart(float h) => h < RackHang ? 0 : h < RackIn ? 1 : 2;
        /// <summary>B87.b: the fish drawn on CV1's rack at <paramref name="hour"/> between beats. Today's last rack beat (at
        /// <paramref name="beatHour"/>, leaving <paramref name="beatFish"/>) holds until the next hour mark (7 or 16); else the catch is up
        /// 8-16 h (empty through the hanging window, still up through the taking-in one) and the rack bare at night.</summary>
        public static int RackFishShown(float hour, bool beat, int beatFish, float beatHour)
        {
            if (beat && RackPart(beatHour) == RackPart(hour)) return beatFish;
            if (hour >= RackHang + BeatWindow && hour < RackIn) return RackCatch;
            if (hour >= RackIn && hour < RackIn + BeatWindow) return beat ? beatFish : RackCatch;
            return 0;
        }
    }

    /// <summary>B87: a hinged shutter as the director sees it: the stall's (or booth's) middle on the ground and its way out (the customer
    /// side), the hinge out from the middle and up, the board, the up tilt, and the props (x either side, their feet).</summary>
    public struct StallShutter
    {
        public Vector2 mid, outward;
        public float hingeOut, hingeH, board, halfW, upTilt, propX, propFootOut, propFootH;
        public Vector2 Right => new Vector2(-outward.y, outward.x);
        public Vector2 At(float x, float o) => mid + Right * x + outward * o;
        /// <summary>The hinge's middle on the ground plan.</summary>
        public Vector2 Hinge => At(0f, hingeOut);
        /// <summary>The board's edge at <paramref name="tilt"/> (x along, out from the middle, height).</summary>
        public Vector3 Edge(float tilt, float x = 0f)
        {
            float a = tilt * Mathf.Deg2Rad;
            var g = At(x, hingeOut + board * Mathf.Sin(a));
            return new Vector3(g.x, hingeH - board * Mathf.Cos(a), g.y);
        }
        public Vector3 PropFoot(int side) { var g = At(side * propX, propFootOut); return new Vector3(g.x, propFootH, g.y); }
        public Vector3 PropTop(int side) => Edge(upTilt, side * propX);
        public float PropLength(int side) => (PropTop(side) - PropFoot(side)).magnitude;
        /// <summary>The prop's tilt from upright, outward (its top leans out over the counter).</summary>
        public float PropTilt(int side) { var d = PropTop(side) - PropFoot(side); float o = Vector2.Dot(new Vector2(d.x, d.z), outward); return Mathf.Atan2(o, d.y) * Mathf.Rad2Deg; }
        public bool HasProps => propX > 0f;

        /// <summary>AS2 / CS1 at scale <paramref name="k"/>.</summary>
        public static StallShutter Stall(Vector2 mid, Vector2 outward, float k = 1f) => new StallShutter
        {
            mid = mid, outward = CampScenes5.Unit(outward, Vector2.down), hingeOut = MarketPartGeo.StallHingeOut * k, hingeH = MarketPartGeo.StallHingeH * k,
            board = MarketPartGeo.StallBoard * k, halfW = MarketPartGeo.StallHalfW * k, upTilt = MarketPartGeo.StallUpTilt,
            propX = MarketPartGeo.StallPropX * k, propFootOut = MarketPartGeo.StallPropFootOut * k, propFootH = MarketPartGeo.StallPropFootH * k,
        };
        /// <summary>One of CT2's booths (its front's middle on the ground) at scale <paramref name="k"/>: no hand-set props (they pop in).</summary>
        public static StallShutter Booth(Vector2 front, Vector2 outward, float k = 1f) => new StallShutter
        {
            mid = front, outward = CampScenes5.Unit(outward, Vector2.down), hingeOut = MarketPartGeo.BoothHingeOut * k, hingeH = MarketPartGeo.BoothHingeH * k,
            board = MarketPartGeo.BoothBoard * k, halfW = MarketPartGeo.BoothHalfW * k, upTilt = MarketPartGeo.BoothUpTilt,
        };
    }

    /// <summary>B87.c: the bell as the director sees it: the rope's foot (its end's rest), where it hangs from, the bell (x, height, z) and the
    /// hall's middle (lookers turn to it).</summary>
    public struct MarketBell
    {
        public Vector2 ropeFoot, hall, corner, side;
        public float ropeTop, ropeEnd;
        public Vector3 bell;
        public static MarketBell AT1(Vector2 hall, Vector2 outward, float k = 1f, bool ct1 = false)
        {
            outward = CampScenes5.Unit(outward, Vector2.down); var right = new Vector2(-outward.y, outward.x);
            // lot-local z runs toward the back (−outward)
            var foot = hall + right * (MarketPartGeo.RopeX * k) - outward * (MarketPartGeo.RopeZ * k);
            var b = hall - outward * (MarketPartGeo.BellZ * k);
            // the way back to the plaza: round the hall's corner on the rope's side (its open ground floor is too low to walk under)
            var side = right * Mathf.Sign(MarketPartGeo.RopeX);
            var corner = hall + right * (MarketPartGeo.RopeX * k) + side * (0.045f * k) + outward * (0.2f * k);
            return new MarketBell { ropeFoot = foot, hall = hall, corner = corner, side = side, ropeTop = MarketPartGeo.RopeTop * k, ropeEnd = MarketPartGeo.RopeEnd * k, bell = new Vector3(b.x, (ct1 ? MarketPartGeo.BellHCT1 : MarketPartGeo.BellH) * k, b.y) };
        }
    }

    /// <summary>B87.b: CV1's fish rack: its middle, the way its bar runs (front to back: the store's −outward), the bar's height and half length.</summary>
    public struct FishRack
    {
        public Vector2 mid, along, outward;
        public float bar, half;
        /// <summary>Fish <paramref name="i"/>'s hanging point (its top at the bar), from the front end.</summary>
        public Vector3 Hook(int i) { var g = mid + along * (-MarketPartGeo.FishGap * 2f + i * MarketPartGeo.FishGap); return new Vector3(g.x, bar, g.y); }
        /// <summary>Where the keeper stands to hang fish <paramref name="i"/> (beside the bar, on the side away from the store).</summary>
        public Vector2 HangSpot(int i, Vector2 storeSide) { var h = Hook(i); var n = new Vector2(-along.y, along.x); if (Vector2.Dot(n, storeSide) > 0f) n = -n; return new Vector2(h.x, h.z) + n * 0.065f; }
        /// <summary>The kid's look spot in front of the rack.</summary>
        public Vector2 FrontSpot => mid - along * (half + 0.07f);
        public static FishRack CV1(Vector2 store, Vector2 outward, float k = 1f)
        {
            outward = CampScenes5.Unit(outward, Vector2.down); var right = new Vector2(-outward.y, outward.x);
            return new FishRack { mid = store + right * (MarketPartGeo.RackX * k) - outward * (MarketPartGeo.RackZ * k), along = -outward, outward = outward, bar = MarketPartGeo.RackBar * k, half = MarketPartGeo.RackHalf * k };
        }
    }

    /// <summary>B87: what a <see cref="CampFxKind.Village"/> effect of a market-part use does (count <see cref="MarketPartScenes.FxBase"/> + this).</summary>
    public enum MarketPartFx
    {
        None,
        /// <summary>A piece jolts (the counter as a shutter lands, the canvas tugged straight; value: deg).</summary>
        Jolt,
        /// <summary>The bell rings (value: which pull, 1..3); the view swings the bell piece and puffs a bronze note over it.</summary>
        Ring,
        /// <summary>The stall is open (its goods may go out) / closed for the day.</summary>
        Opened, Closed,
    }

    public static class MarketPartScenes
    {
        /// <summary>The fx count base, so these never read as a MarketFx (100), ChurchFx (200) or HouseFx (300).</summary>
        public const int FxBase = 400;
        static void Do(CampScene s, float t, MarketPartFx what, Vector3 at, int member = -1, float value = 0f) =>
            s.Fx(t, CampFxKind.Village, at, value, FxBase + (int)what, CampAnchor.Ground, member);
        public static MarketPartFx FxOf(CampFx f) => f.kind == CampFxKind.Village && f.count >= FxBase && f.count < FxBase + 100 ? (MarketPartFx)(f.count - FxBase) : MarketPartFx.None;
        static Vector3 G3(Vector2 g, float h) => new Vector3(g.x, h, g.y);

        // ================================================================== the poses (named for AnimBench)
        static float Hit(float t, float at) => t >= at && t < at + 0.1f ? 1f : 0f;
        /// <summary>a: both arms up to the hanging shutter's edge (x 20 → 150, 0.4 s), leaning back a little (the head clear of the board); the hit
        /// as the hands meet it.</summary>
        public static void ReachUpPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len * 0.85f);
            p.armL = Lerp(new Vector3(20f, 0f, -8f), new Vector3(153f, 0f, -6f), k); p.armR = Lerp(new Vector3(20f, 0f, 8f), new Vector3(153f, 0f, 6f), k);
            p.lift += 0.004f * k; p.hit = Hit(t, len - 0.1f);
        }
        /// <summary>a: the push up (arms 150 → 168, on tiptoe 0.008) — the board turns with the hands, then swings on by itself.</summary>
        public static void PushUpPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len);
            p.armL = Lerp(new Vector3(153f, 0f, -6f), new Vector3(168f, 0f, -4f), k); p.armR = Lerp(new Vector3(153f, 0f, 6f), new Vector3(168f, 0f, 4f), k);
            p.lean -= 14f * k; p.lift += 0.004f + 0.006f * Bump(t, 0f, len * 1.6f); p.squash += 0.03f * k;
        }
        /// <summary>a: the step back out from under the swinging board (a beat step), the arms coming down, a look up at it.</summary>
        public static void StepBackPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len);
            p.armL = Lerp(new Vector3(168f, 0f, -4f), new Vector3(30f, 0f, -12f), k); p.armR = Lerp(new Vector3(168f, 0f, 4f), new Vector3(30f, 0f, 12f), k);
            p.lean -= Mathf.Lerp(11f, 14f, k);
        }
        /// <summary>a: the board stops at the top: a look up at it (lean −14), the hands hanging.</summary>
        public static void WatchUpPose(ref DollPose p, float t, float len) { p.lean -= 14f * (1f - In(t, len - 0.2f, 0.2f)); p.armL = new Vector3(30f, 0f, -12f); p.armR = new Vector3(30f, 0f, 12f); }
        static void SetProp(ref DollPose p, float t, float len, float side)
        {
            float up = In(t, 0f, 0.3f) * (1f - In(t, len - 0.2f, 0.2f));
            var arm = Lerp(new Vector3(25f, 0f, 10f * side), new Vector3(118f, 0f, -12f * side), up);
            if (side > 0f) p.armR = arm; else p.armL = new Vector3(arm.x, -arm.y, -arm.z);
            p.lean += 4f * up; p.hit = Hit(t, 0.3f);
        }
        /// <summary>a: a prop set under the board's right corner (the right arm up and out, x 118 z −30, 0.3 s; the hit: it pops in).</summary>
        public static void SetPropRPose(ref DollPose p, float t, float len) => SetProp(ref p, t, len, 1f);
        /// <summary>a: the left prop (mirrored).</summary>
        public static void SetPropLPose(ref DollPose p, float t, float len) => SetProp(ref p, t, len, -1f);
        /// <summary>a: the hands dusted (B54.c's clap-off: two brisk claps at the chest, 0.4 s).</summary>
        public static void ClapOffPose(ref DollPose p, float t, float len)
        {
            float c = Mathf.Abs(Mathf.Sin(t / Mathf.Max(0.1f, len) * Mathf.PI * 2f));
            p.armL = new Vector3(58f, 0f, 18f - 26f * c); p.armR = new Vector3(58f, 0f, -18f + 26f * c); p.lean += 4f;
        }
        static void TakeProp(ref DollPose p, float t, float len, float side)
        {
            float up = In(t, 0f, 0.3f) * (1f - In(t, len - 0.25f, 0.25f) * 0.6f);
            var arm = Lerp(new Vector3(25f, 0f, 10f * side), new Vector3(118f, 0f, -12f * side), up);
            if (side > 0f) p.armR = arm; else p.armL = new Vector3(arm.x, -arm.y, -arm.z);
            p.hit = Hit(t, 0.3f);
        }
        /// <summary>a (packing up): the right prop taken out from under the board (reach, the hit, down to the side with it).</summary>
        public static void TakePropRPose(ref DollPose p, float t, float len) => TakeProp(ref p, t, len, 1f);
        public static void TakePropLPose(ref DollPose p, float t, float len) => TakeProp(ref p, t, len, -1f);
        /// <summary>a (packing up): the props bent down and laid under the counter (lean 30, the hands down, 0.5 s).</summary>
        public static void LayPropsPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.lean += 30f * b; p.squash -= 0.06f * b; p.armL = Lerp(new Vector3(40f, 0f, -10f), new Vector3(20f, 0f, -6f), b); p.armR = Lerp(new Vector3(40f, 0f, 10f), new Vector3(20f, 0f, 6f), b);
        }
        /// <summary>a (packing up): a little hop to catch the propped board's edge (out of reach standing, and they stand just out from under
        /// it so the head clears it): a crouch, the hop (0.07 up), both arms up and forward (x 143); the hit at the top.</summary>
        public static void HopCatchPose(ref DollPose p, float t, float len)
        {
            float crouch = Bump(t, 0f, 0.18f), hop = t > 0.15f && t < len - 0.05f ? Mathf.Sin((t - 0.15f) / (len - 0.2f) * Mathf.PI) : 0f;
            float arms = In(t, 0.05f, 0.2f);
            p.squash -= 0.1f * crouch; p.lift += 0.07f * hop;
            p.armL = Lerp(new Vector3(30f, 0f, -12f), new Vector3(143f, 0f, -4f), arms); p.armR = Lerp(new Vector3(30f, 0f, 12f), new Vector3(143f, 0f, 4f), arms); p.hit = Hit(t, 0.15f + (len - 0.2f) * 0.5f - 0.05f);
        }
        /// <summary>a (packing up): landing with the edge in both hands (the board comes down with them), then lowering it slowly while walking in
        /// under it (arms 160 → 150), and it closes (the Dust).</summary>
        public static void LetDownPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len);
            p.armL = Lerp(new Vector3(143f, 0f, -4f), new Vector3(153f, 0f, -6f), k); p.armR = Lerp(new Vector3(143f, 0f, 4f), new Vector3(153f, 0f, 6f), k);
            p.squash -= 0.05f * Bump(t, 0f, 0.3f);
        }
        /// <summary>a (packing up): the hands come off the closed shutter (arms 150 → 30) and dust off.</summary>
        public static void HandsOffPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len * 0.5f);
            p.armL = Lerp(new Vector3(153f, 0f, -6f), new Vector3(30f, 0f, -12f), k); p.armR = Lerp(new Vector3(153f, 0f, 6f), new Vector3(30f, 0f, 12f), k);
        }
        /// <summary>a (AS1, CS2): the canvas tugged straight (the right arm up x 140, a tug down to 115 with a lean back; the hit: it jolts 3 deg).</summary>
        public static void CanvasTugPose(ref DollPose p, float t, float len)
        {
            float up = In(t, 0f, 0.25f) * (1f - In(t, len - 0.2f, 0.2f)), tug = Bump(t, 0.25f, 0.25f);
            p.armR = Lerp(new Vector3(25f, 0f, 10f), new Vector3(140f - 25f * tug, 0f, 4f), up); p.armL = Lerp(new Vector3(25f, 0f, -10f), new Vector3(120f - 20f * tug, 0f, -4f), up);
            p.lean -= 6f * tug; p.hit = Hit(t, 0.25f);
        }
        /// <summary>c: the rope taken in both hands (arms x 150, 0.4 s; the hit as they close on it).</summary>
        public static void RopeTakePose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len * 0.85f);
            p.armL = Lerp(new Vector3(20f, 0f, -8f), new Vector3(150f, 0f, -3f), k); p.armR = Lerp(new Vector3(20f, 0f, 8f), new Vector3(150f, 0f, 3f), k);
            p.hit = Hit(t, len - 0.1f);
        }
        /// <summary>c: three pulls (each: arms 150 → 60 with a knee bend, squash 0.95, 0.35 s; 0.25 s back up).</summary>
        public static void PullPose(ref DollPose p, float t, float len)
        {
            const float one = MarketPartGeo.PullDown + MarketPartGeo.PullUp;
            float c = Mathf.Repeat(t, one);
            float down = c < MarketPartGeo.PullDown ? Smooth(c / MarketPartGeo.PullDown) : 1f - Smooth((c - MarketPartGeo.PullDown) / MarketPartGeo.PullUp);
            if (t >= one * 3f) down = 0f;
            var a = Mathf.Lerp(150f, 62f, down);
            p.armL = new Vector3(a, 0f, -3f); p.armR = new Vector3(a, 0f, 3f);
            p.squash -= 0.05f * down; p.lean += 6f * down;
        }
        /// <summary>c: the rope let go (arms down), a glance up at the bell.</summary>
        public static void RopeLetGoPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f);
            p.armL = Lerp(new Vector3(150f, 0f, -3f), new Vector3(25f, 0f, -10f), k); p.armR = Lerp(new Vector3(150f, 0f, 3f), new Vector3(25f, 0f, 10f), k);
            p.lean -= 14f * Bump(t, 0.2f, len - 0.2f);
        }
        /// <summary>c: someone near turns their head up to the hall at the ring (LookUp, 0.5 s in, held, down).</summary>
        public static void LookUpHallPose(ref DollPose p, float t, float len) { p.lean -= 16f * In(t, 0f, 0.5f) * (1f - In(t, len - 0.3f, 0.3f)); }
        /// <summary>c (AT2, ★ Q2): two claps at the plaza's edge (arms x 70, 0.9 s), then the arms open (come on).</summary>
        public static void ClapTwicePose(ref DollPose p, float t, float len)
        {
            float c = t < 0.8f ? Mathf.Abs(Mathf.Sin(t / 0.4f * Mathf.PI)) : 0f;
            float open = In(t, 0.85f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f));
            p.armL = Lerp(new Vector3(72f, 0f, 22f - 30f * c), new Vector3(60f, 0f, -40f), open); p.armR = Lerp(new Vector3(72f, 0f, -22f + 30f * c), new Vector3(60f, 0f, 40f), open);
            p.offset.y += 0.004f * c; p.lean -= 4f * open;
        }
        /// <summary>b: one fish hung from the fish basket on the chest (the right hand dips into it, x 40, then up to the bar, x 145; the hit:
        /// it hangs), 0.8 s.</summary>
        public static void HangFishPose(ref DollPose p, float t, float len)
        {
            float dip = Bump(t, 0f, 0.3f), up = In(t, 0.25f, 0.3f) * (1f - In(t, len - 0.2f, 0.2f));
            p.armR = Lerp(Lerp(new Vector3(50f, 0f, -6f), new Vector3(30f, 0f, -20f), dip), new Vector3(145f, 0f, 4f), up);
            p.armL = new Vector3(55f, 0f, 12f); p.lean += 6f * dip - 6f * up; p.hit = Hit(t, 0.5f);
        }
        /// <summary>b: a shopper points at the rack (arm x 90 toward it; MarketScenes.PointAtPose).</summary>
        public static void PointRackPose(ref DollPose p, float t, float len) => MarketScenes.PointAtPose(ref p, t, len);
        /// <summary>b: a fish taken down off the bar (arm x 150, the hit as the hand closes on it, then down to x 60 with it).</summary>
        public static void TakeFishPose(ref DollPose p, float t, float len)
        {
            float up = In(t, 0f, 0.3f), down = In(t, 0.4f, 0.3f);
            p.armR = Lerp(Lerp(new Vector3(30f, 0f, 10f), new Vector3(148f, 0f, 4f), up), new Vector3(62f, 0f, 6f), down); p.hit = Hit(t, 0.3f);
        }
        /// <summary>b: the fish held out to the shopper (B7.b: arm x 80, turned to them; the hit: it moves hand to hand).</summary>
        public static void HandOutPose(ref DollPose p, float t, float len) { float b = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f)); p.armR = Lerp(new Vector3(62f, 0f, 6f), new Vector3(82f, 0f, 2f), b); p.lean += 10f * b; }
        /// <summary>b: the shopper takes it (arm x 80 then back to the side with it).</summary>
        public static void TakeHandPose(ref DollPose p, float t, float len) { float b = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f) * 0.6f); p.armR = Lerp(new Vector3(25f, 0f, 10f), new Vector3(80f, 0f, 2f), b); p.lean += 8f * b; }
        /// <summary>A nod each (0.5 s).</summary>
        public static void NodPose(ref DollPose p, float t, float len) { p.lean += 12f * Bump(t, 0.05f, Mathf.Min(0.45f, len - 0.05f)); }
        /// <summary>b (kids, 1 day in 3): a kid pokes a fish's tail (it hangs above a kid's head: the arm up, x 150, on tiptoe; the hit: it
        /// swings 10 deg).</summary>
        public static void KidPokePose(ref DollPose p, float t, float len) { float b = In(t, 0f, 0.25f) * (1f - In(t, len - 0.2f, 0.2f)); p.armR = Lerp(new Vector3(20f, 0f, 10f), new Vector3(150f, 0f, 0f), b); p.lean -= 8f * b; p.lift += 0.006f * b; p.hit = Hit(t, 0.25f); }
        /// <summary>b: the kid giggles (Laugh: shoulders bobbing, a hand to the mouth, 0.6 s).</summary>
        public static void GigglePose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.lean -= 8f * b; p.offset.y += 0.006f * Mathf.Abs(Mathf.Sin(t * 16f)) * b; p.armR = Lerp(p.armR, new Vector3(120f, 0f, -30f), b);
        }
        /// <summary>b (evening or rain): fish taken down into the basket one by one (the arm up to the bar and back into the basket).</summary>
        public static void UnhangFishPose(ref DollPose p, float t, float len)
        {
            float up = Bump(t, 0f, len * 0.6f), dip = Bump(t, len * 0.55f, len * 0.4f);
            p.armR = Lerp(Lerp(new Vector3(50f, 0f, -6f), new Vector3(146f, 0f, 4f), up), new Vector3(30f, 0f, -20f), dip);
            p.armL = new Vector3(55f, 0f, 12f); p.hit = Hit(t, len * 0.3f);
        }

        static readonly (string name, CampPoseFn fn)[] Poses =
        {
            ("MktReachUp", ReachUpPose), ("MktPushUp", PushUpPose), ("MktStepBack", StepBackPose), ("MktWatchUp", WatchUpPose),
            ("MktSetPropR", SetPropRPose), ("MktSetPropL", SetPropLPose), ("MktClapOff", ClapOffPose), ("MktTakePropR", TakePropRPose),
            ("MktTakePropL", TakePropLPose), ("MktLayProps", LayPropsPose), ("MktHopCatch", HopCatchPose), ("MktLetDown", LetDownPose),
            ("MktHandsOff", HandsOffPose), ("MktCanvasTug", CanvasTugPose), ("MktRopeTake", RopeTakePose), ("MktPull", PullPose),
            ("MktRopeLetGo", RopeLetGoPose), ("MktLookUpHall", LookUpHallPose), ("MktClapTwice", ClapTwicePose), ("MktHangFish", HangFishPose),
            ("MktPointRack", PointRackPose), ("MktTakeFish", TakeFishPose), ("MktHandOut", HandOutPose), ("MktTakeHand", TakeHandPose),
            ("MktNod", NodPose), ("MktKidPoke", KidPokePose), ("MktGiggle", GigglePose), ("MktUnhangFish", UnhangFishPose),
        };
        public static CampPoseFn PoseOf(string name) { foreach (var (n, f) in Poses) if (n == name) return f; return null; }
        public static string NameOf(CampPoseFn fn) { if (fn == null) return null; foreach (var (n, f) in Poses) if (f == fn) return n; return null; }

        // ================================================================== B87.a the propped shutter
        /// <summary>The board of <paramref name="sh"/> as a thing: at its hinge, hanging down (tilt 0) or up.</summary>
        public static HouseThing Board(HouseUse u, StallShutter sh, bool up)
        {
            var b = u.Thing(HouseThingKind.Board);
            b.outward = sh.outward; b.length = sh.board; b.halfWidth = sh.halfW;
            b.Ground(0f, sh.Hinge, sh.hingeH, 0f, 0f, up ? sh.upTilt : 0f);
            return b;
        }
        static HouseThing Prop(HouseUse u, StallShutter sh, int side)
        {
            var p = u.Thing(HouseThingKind.Stick);
            p.outward = sh.outward; p.length = sh.PropLength(side);
            return p;
        }

        /// <summary>a (setting out, 8 h, before B84.a's crate): the stallholder walks to the stall's front, reaches up to the hanging shutter's
        /// edge, pushes it up (it turns with the hands, then swings on up by itself, ease-out, and settles), steps back from under it, sets the
        /// two props one after the other (each pops in under a corner) and dusts the hands; then goes round the stall's end to stand behind the
        /// counter (where B84.a's setting out starts). <see cref="CampScene.a"/>: the board starts up; <see cref="CampScene.b"/>: it is propped.</summary>
        public static HouseUse ShutterUp(int holder, Vector2 at, StallShutter sh, float t0, bool behindAfter = true)
        {
            var u = new HouseUse(new CampScene(CampUse.MarketShutterUp, t0, sh.mid) { holdFocus = true, p0 = sh.mid, p1 = sh.outward });
            var s = u.scene;
            var w = new Who(u, holder, at);
            var board = Board(u, sh, false);
            var props = new[] { Prop(u, sh, -1), Prop(u, sh, 1) };
            props[0].Gone(0f); props[1].Gone(0f);
            PushUp(w, u, sh, board);
            // the props, right then left (each from before its corner, turned to it, set with the right hand)
            for (int k = 0; k < 2; k++)
            {
                int side = k == 0 ? 1 : -1;
                var foot = sh.PropFoot(side);
                var spot = sh.At(side * (sh.propX - 0.02f), sh.hingeOut + 0.12f);
                w.Go(spot, new Vector2(foot.x, foot.z));
                var set = w.Do(0.6f, SetPropRPose);
                props[side > 0 ? 1 : 0].Ground(set.from + 0.3f, new Vector2(foot.x, foot.z), foot.y, 0f, 0f, sh.PropTilt(side));
                Do(s, set.from + 0.3f, MarketPartFx.Jolt, foot, w.m, 2f);
            }
            s.b = w.t;
            w.Do(0.45f, ClapOffPose);
            Do(s, w.t, MarketPartFx.Opened, G3(sh.mid, 0f));
            if (behindAfter) RoundBehind(w, sh);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>The push: the stand under the hinge, the reach (the hit on the board), the push up with the hands, the step back as it swings on.</summary>
        static void PushUp(Who w, HouseUse u, StallShutter sh, HouseThing board, float pushTo = 10f)
        {
            var s = u.scene;
            var stand = sh.At(0f, sh.hingeOut + 0.035f); // the hands (arms 153) meet the hanging edge
            w.Go(stand, sh.mid);
            var reach = w.Do(0.4f, ReachUpPose, DollStyle.Stand, sh.mid);
            float push = reach.to;
            // the board turns with the hands as far as they reach, then swings on up (ease-out), and settles with a small bounce
            board.Ground(push, sh.Hinge, sh.hingeH, 0.3f, 0f, pushTo);
            w.Do(0.3f, PushUpPose, DollStyle.Stand, sh.mid);
            s.a = push + 0.3f;
            board.Ground(push + 0.3f, sh.Hinge, sh.hingeH, MarketPartGeo.UpSeconds * 0.75f, 0f, sh.upTilt + 4f);
            board.Ground(push + 0.3f + MarketPartGeo.UpSeconds * 0.75f, sh.Hinge, sh.hingeH, MarketPartGeo.UpSeconds * 0.25f, 0f, sh.upTilt);
            w.Move(sh.At(0f, sh.hingeOut + 0.12f), 0.3f, StepBackPose, sh.mid);
            w.Do(0.5f, WatchUpPose, DollStyle.Stand, sh.mid);
        }

        /// <summary>Round the stall's nearer end to the stallholder's spot behind the counter (MarketScenes.BehindCounter), facing out (the
        /// nearer end: the far one may have the next stall against it).</summary>
        static void RoundBehind(Who w, StallShutter sh)
        {
            float end = (sh.halfW + 0.07f) * (Vector2.Dot(w.at - sh.mid, sh.Right) < 0f ? -1f : 1f);
            w.Go(sh.At(end, sh.hingeOut + 0.1f));
            w.Go(sh.At(end, -MarketScenes.BehindCounter));
            w.Go(sh.At(0.03f, -MarketScenes.BehindCounter), sh.At(0.03f, 1f));
        }

        /// <summary>a (packing up, 16 h, after B84.a's crate goes back): from behind the counter round to the front; the props taken out one after
        /// the other and laid under the counter; a little hop catches the board's edge, and it is let down slowly while they walk in under it
        /// (ease-in), closing with a small Dust; hands off. <see cref="CampScene.a"/>: the catch; <see cref="CampScene.b"/>: closed.</summary>
        public static HouseUse ShutterDown(int holder, Vector2 at, StallShutter sh, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.MarketShutterDown, t0, sh.mid) { holdFocus = true, p0 = sh.mid, p1 = sh.outward });
            var s = u.scene;
            var w = new Who(u, holder, at);
            var board = Board(u, sh, true);
            var props = new[] { Prop(u, sh, -1), Prop(u, sh, 1) };
            for (int k = 0; k < 2; k++) { int side = k == 0 ? -1 : 1; var f = sh.PropFoot(side); props[k].Ground(0f, new Vector2(f.x, f.z), f.y, 0f, 0f, sh.PropTilt(side)); }
            // behind the counter: round the right end to the front
            if (Vector2.Dot(at - sh.mid, sh.outward) < 0f) { float end = sh.halfW + 0.07f; w.Go(sh.At(end, -MarketScenes.BehindCounter)); w.Go(sh.At(end, sh.hingeOut + 0.1f)); }
            for (int k = 0; k < 2; k++)
            {
                int side = k == 0 ? 1 : -1;
                var foot = sh.PropFoot(side);
                var spot = sh.At(side * (sh.propX - 0.02f), sh.hingeOut + 0.12f);
                w.Go(spot, new Vector2(foot.x, foot.z));
                var take = w.Do(0.55f, TakePropRPose);
                props[side > 0 ? 1 : 0].Held(take.from + 0.3f, w.m, HouseGrip.HandR, 0.12f, 0f, 20f);
            }
            var lay = w.Do(0.5f, LayPropsPose);
            foreach (var p in props) p.Gone(lay.from + 0.3f);
            // the catch: a hop under the propped edge (it stands out of reach), down with it, then in under it as it closes
            var under = sh.At(0f, sh.hingeOut + sh.board * Mathf.Sin(sh.upTilt * Mathf.Deg2Rad) + 0.045f);
            w.Go(under, sh.mid);
            var hop = w.Do(0.5f, HopCatchPose, DollStyle.Stand, sh.mid);
            float caught = hop.from + 0.15f + 0.3f * 0.5f;
            s.a = caught;
            board.Ground(caught, sh.Hinge, sh.hingeH, hop.to - caught + 0.05f, 0f, sh.upTilt - 30f);
            var down = w.Move(sh.At(0f, sh.hingeOut + 0.035f), MarketPartGeo.DownSeconds, LetDownPose, sh.mid);
            board.Ground(down.from + 0.05f, sh.Hinge, sh.hingeH, MarketPartGeo.DownSeconds - 0.05f, 0f, 0f);
            s.b = down.to;
            var edge = sh.Edge(0f);
            s.Fx(down.to, CampFxKind.Dust, edge, 0.6f);
            Do(s, down.to, MarketPartFx.Jolt, edge, w.m, 1f);
            Do(s, down.to, MarketPartFx.Closed, G3(sh.mid, 0f));
            w.Do(0.5f, HandsOffPose, DollStyle.Stand, sh.mid);
            w.Do(0.4f, ClapOffPose);
            w.Go(sh.At(0.35f, sh.hingeOut + 0.25f));
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>a (AS1, CS2: no shutter): the stallholder tugs the canvas straight (arm x 140, the canvas jolts 3 deg) at the front of its
        /// counter, then goes behind it.</summary>
        public static HouseUse CanvasTug(int holder, Vector2 at, Vector2 mid, Vector2 outward, float t0)
        {
            outward = Unit(outward, Vector2.down); var right = new Vector2(-outward.y, outward.x);
            var u = new HouseUse(new CampScene(CampUse.MarketShutterUp, t0, mid) { holdFocus = true, p0 = mid, p1 = outward });
            var s = u.scene;
            var w = new Who(u, holder, at);
            var stand = mid + outward * 0.16f + right * 0.06f;
            w.Go(stand, mid + right * 0.06f);
            var tug = w.Do(0.65f, CanvasTugPose, DollStyle.Stand, mid + right * 0.06f);
            s.a = tug.from + 0.25f;
            Do(s, tug.from + 0.25f, MarketPartFx.Jolt, G3(mid + outward * 0.09f, 0.24f), w.m, 3f);
            w.Do(0.3f);
            float end = MarketPartGeo.StallHalfW + 0.07f;
            w.Go(mid + right * end + outward * 0.16f); w.Go(mid + right * end - outward * MarketScenes.BehindCounter);
            w.Go(mid - outward * MarketScenes.BehindCounter, mid + outward);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>a (CT2): the keeper comes out of the end door (<paramref name="door"/>, hidden inside first) and pushes the three booths'
        /// shutters up one after the other, left to right (in reach: each swings up to 118 deg with the hands, its props pop in), then
        /// walks to the middle booth's front (B84.a's setting out follows). <see cref="CampScene.b"/>: the last one up.</summary>
        public static HouseUse Booths(int keeper, Vector2 door, IReadOnlyList<StallShutter> booths, float t0)
        {
            var mid = booths[booths.Count / 2].mid;
            var u = new HouseUse(new CampScene(CampUse.MarketBooths, t0, mid) { holdFocus = true, p0 = mid, p1 = booths[0].outward });
            var s = u.scene;
            var w = new Who(u, keeper, door);
            w.Hide(0.4f);
            foreach (var sh in booths)
            {
                var board = Board(u, sh, false);
                var stand = sh.At(0f, sh.hingeOut + 0.115f);
                w.Go(stand, sh.mid);
                var reach = w.Do(0.4f, ReachUpPose, DollStyle.Stand, sh.mid);
                board.Ground(reach.to, sh.Hinge, sh.hingeH, MarketPartGeo.UpSeconds, 0f, sh.upTilt);
                w.Do(0.3f, PushUpPose, DollStyle.Stand, sh.mid);
                w.Move(sh.At(0f, sh.hingeOut + 0.16f), 0.3f, StepBackPose, sh.mid);
                Do(s, reach.to + MarketPartGeo.UpSeconds, MarketPartFx.Jolt, sh.Edge(sh.upTilt), w.m, 2f);
                s.b = reach.to + MarketPartGeo.UpSeconds;
            }
            w.Do(0.45f, ClapOffPose);
            Do(s, w.t, MarketPartFx.Opened, G3(mid, 0f));
            HousePieceScenes.Done(s);
            return u;
        }

        // ================================================================== B87.c the market bell
        /// <summary>c (AT1, CT1; every market day at 8 h, the first stallholder to arrive): walks to the rope's foot, takes it in both hands, pulls
        /// three times (the knee bend each pull; the bell swings ±25 deg and a bronze note puffs over it each ring); lets go and glances up;
        /// then walks to their stall (<paramref name="stallAfter"/>). Everyone in <paramref name="near"/> turns their head up to the hall at the
        /// first ring (LookUp 0.5 s) and the stallholders among them (<paramref name="nearTo"/>: where each walks after, or the spot itself to
        /// stay) go to their stalls. <see cref="CampScene.a"/>: the first ring.</summary>
        public static HouseUse Bell(int ringer, Vector2 at, MarketBell bell, Vector2 stallAfter, IReadOnlyList<int> near, IReadOnlyList<Vector2> nearAt, IReadOnlyList<Vector2> nearTo, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.MarketBell, t0, bell.hall) { holdFocus = true, p0 = bell.ropeFoot, p1 = bell.hall });
            var s = u.scene;
            var w = new Who(u, ringer, at);
            var rope = u.Thing(HouseThingKind.Rope); rope.length = bell.ropeTop - bell.ropeEnd;
            rope.Ground(0f, bell.ropeFoot, bell.ropeEnd);
            var b = u.Thing(HouseThingKind.Bell); b.Ground(0f, new Vector2(bell.bell.x, bell.bell.z), bell.bell.y);
            b.outward = Unit(bell.ropeFoot - bell.hall, Vector2.down);
            // they stand out beside the hall (the rope hangs just off its corner post), facing the rope
            var stand = bell.ropeFoot + bell.side * 0.04f;
            w.Go(bell.corner);
            w.Go(stand, bell.ropeFoot);
            var take = w.Do(0.4f, RopeTakePose, DollStyle.Stand, bell.ropeFoot);
            rope.Held(take.from + 0.3f, w.m, HouseGrip.Hands, 0.1f);
            const float one = MarketPartGeo.PullDown + MarketPartGeo.PullUp;
            var pull = w.Do(one * 3f + 0.1f, PullPose, DollStyle.Stand, bell.ropeFoot);
            s.a = pull.from + MarketPartGeo.PullDown;
            for (int i = 0; i < 3; i++)
            {
                float r = pull.from + i * one + MarketPartGeo.PullDown;
                b.Ground(r - 0.15f, new Vector2(bell.bell.x, bell.bell.z), bell.bell.y, 0.2f, 0f, MarketPartGeo.BellSwing);
                b.Ground(r + 0.05f, new Vector2(bell.bell.x, bell.bell.z), bell.bell.y, 0.35f, 0f, -MarketPartGeo.BellSwing * 0.8f);
                Do(s, r, MarketPartFx.Ring, bell.bell, w.m, i + 1);
                s.Fx(r, CampFxKind.Chime, bell.bell + Vector3.up * 0.05f, 1f);
            }
            float last = pull.from + 2f * one + MarketPartGeo.PullDown + 0.4f;
            b.Ground(last, new Vector2(bell.bell.x, bell.bell.z), bell.bell.y, 0.5f, 0f, 8f);
            b.Ground(last + 0.5f, new Vector2(bell.bell.x, bell.bell.z), bell.bell.y, 0.5f, 0f, 0f);
            var let = w.Do(0.9f, RopeLetGoPose, DollStyle.Stand, bell.ropeFoot);
            rope.Ground(let.from + 0.1f, bell.ropeFoot, bell.ropeEnd, 0.3f);
            w.Go(bell.corner);
            w.Go(stallAfter);
            // the ones near look up at the first ring, then the stallholders go to their stalls
            for (int i = 0; i < near.Count; i++)
            {
                var n = new Who(u, near[i], nearAt[i]);
                n.Until(s.a + 0.2f + 0.1f * i, null);
                n.face = n.at + Unit(bell.hall - n.at, Vector2.up);
                n.Do(2.6f, LookUpHallPose, DollStyle.Stand, bell.hall);
                if ((nearTo[i] - nearAt[i]).sqrMagnitude > 1e-4f) n.Go(nearTo[i]);
            }
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>c (AT2, ★ Q2: no bell): the first stallholder claps twice at the plaza's edge and opens the arms; the ones near turn to them;
        /// then all walk to their stalls.</summary>
        public static HouseUse Clap(int opener, Vector2 at, Vector2 edge, Vector2 plaza, Vector2 stallAfter, IReadOnlyList<int> near, IReadOnlyList<Vector2> nearAt, IReadOnlyList<Vector2> nearTo, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.MarketBell, t0, edge) { holdFocus = true, p0 = edge, p1 = plaza });
            var s = u.scene;
            var w = new Who(u, opener, at);
            w.Go(edge, plaza);
            var clap = w.Do(1.3f, ClapTwicePose, DollStyle.Stand, plaza);
            s.a = clap.from + 0.2f;
            w.Go(stallAfter);
            for (int i = 0; i < near.Count; i++)
            {
                var n = new Who(u, near[i], nearAt[i]);
                n.Until(s.a + 0.15f * i, null);
                n.Do(1.2f, NodPose, DollStyle.Stand, edge);
                if ((nearTo[i] - nearAt[i]).sqrMagnitude > 1e-4f) n.Go(nearTo[i]);
            }
            HousePieceScenes.Done(s);
            return u;
        }

        // ================================================================== B87.b the fish rack
        /// <summary>The fish already on the rack (<paramref name="count"/> from the front end), hanging still.</summary>
        public static HouseThing[] RackFish(HouseUse u, FishRack rack, int count)
        {
            var f = new HouseThing[count];
            for (int i = 0; i < count; i++) { var h = rack.Hook(i); f[i] = u.Thing(HouseThingKind.Fish); f[i].outward = rack.along; f[i].Ground(0f, new Vector2(h.x, h.z), h.y); }
            return f;
        }
        static void Swing(HouseThing f, FishRack rack, int i, float t, float deg)
        {
            var h = rack.Hook(i); var g = new Vector2(h.x, h.z);
            f.Ground(t, g, h.y, 0.15f, 0f, deg); f.Ground(t + 0.15f, g, h.y, 0.3f, 0f, -deg * 0.6f); f.Ground(t + 0.45f, g, h.y, 0.3f, 0f, deg * 0.3f); f.Ground(t + 0.75f, g, h.y, 0.3f, 0f, 0f);
        }

        /// <summary>b (every morning in a C village with a catch, after the boats): the keeper carries the fish basket from the shore to the rack and
        /// hangs <paramref name="count"/> fish (2-4) on the bar one by one (each hit: the fish hangs and sways 5 deg), then goes to the store's
        /// counter (<paramref name="counter"/>). <see cref="CampScene.a"/>: the first fish up.</summary>
        public static HouseUse FishHang(int keeper, Vector2 shore, FishRack rack, Vector2 storeSide, Vector2 counter, int count, float t0)
        {
            count = Mathf.Clamp(count, 1, MarketPartGeo.RackFish);
            var u = new HouseUse(new CampScene(CampUse.FishRackHang, t0, rack.mid) { holdFocus = true, p0 = rack.mid, p1 = rack.along });
            var s = u.scene;
            var w = new Who(u, keeper, shore);
            for (int i = 0; i < count; i++)
            {
                var hook = rack.Hook(i);
                var spot = rack.HangSpot(i, storeSide);
                if (i == 0) w.Go(spot, new Vector2(hook.x, hook.z), 0f, null, PropKind.FishBasket, PropSlot.Arms);
                else w.Move(spot, 0.3f, null, new Vector2(hook.x, hook.z), PropKind.FishBasket, PropSlot.Arms);
                var hang = w.Do(0.8f, HangFishPose, DollStyle.Stand, new Vector2(hook.x, hook.z), PropKind.FishBasket, PropSlot.Arms);
                if (i == 0) s.a = hang.from + 0.5f;
                var f = u.Thing(HouseThingKind.Fish); f.outward = rack.along;
                f.Held(hang.from + 0.15f, w.m, HouseGrip.HandR, 0f);
                f.Ground(hang.from + 0.5f, new Vector2(hook.x, hook.z), hook.y, 0.12f);
                Swing(f, rack, i, hang.from + 0.62f, 5f);
            }
            // round the rack's front end (not across the store's corner) to the counter
            var h0 = rack.Hook(0);
            w.Go(rack.FrontSpot + (rack.HangSpot(0, storeSide) - new Vector2(h0.x, h0.z)), counter, 0f, null, PropKind.FishBasket, PropSlot.Arms);
            w.Go(counter, counter + rack.outward, 0f, null, PropKind.FishBasket, PropSlot.Arms);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>b (selling): a shopper at the store's counter points at the rack; the keeper walks over, takes one fish down (the last one) and
        /// holds it out over to them (B84.c's hand-over), a nod each, the shopper walks off with it. <paramref name="onRack"/>: fish there now.</summary>
        public static HouseUse FishSell(int keeper, Vector2 keeperAt, int shopper, Vector2 shopperAt, FishRack rack, Vector2 storeSide, Vector2 counter, int onRack, float t0)
        {
            onRack = Mathf.Clamp(onRack, 1, MarketPartGeo.RackFish);
            var u = new HouseUse(new CampScene(CampUse.FishRackSell, t0, rack.mid) { holdFocus = true, p0 = rack.mid, p1 = rack.along });
            var s = u.scene;
            var fish = RackFish(u, rack, onRack);
            var k = new Who(u, keeper, keeperAt);
            var c = new Who(u, shopper, shopperAt);
            var buy = counter + rack.outward * 0.09f;
            c.Go(buy, counter);
            var hook = rack.Hook(onRack - 1);
            c.face = c.at + Unit(new Vector2(hook.x, hook.z) - c.at, Vector2.right);
            var point = c.Do(0.9f, PointRackPose, DollStyle.Stand, new Vector2(hook.x, hook.z));
            k.Until(point.from + 0.4f);
            var spot = rack.HangSpot(onRack - 1, storeSide);
            var h0 = rack.Hook(0);
            k.Go(rack.FrontSpot + (rack.HangSpot(0, storeSide) - new Vector2(h0.x, h0.z))); // round the rack's front end, not across the store
            k.Go(spot, new Vector2(hook.x, hook.z));
            var take = k.Do(0.75f, TakeFishPose, DollStyle.Stand, new Vector2(hook.x, hook.z));
            fish[onRack - 1].Held(take.from + 0.3f, k.m, HouseGrip.HandR, 0.1f);
            if (onRack > 1) Swing(fish[onRack - 2], rack, onRack - 2, take.from + 0.35f, 4f);
            // over to the shopper (they step toward the rack to meet)
            var meet = Vector2.Lerp(buy, spot, 0.5f);
            k.Go(meet + Unit(spot - buy, Vector2.right) * 0.06f, buy);
            c.Until(k.t - 0.6f);
            c.Go(meet - Unit(spot - buy, Vector2.right) * 0.06f, spot);
            float give = Mathf.Max(k.t, c.t);
            k.Until(give); c.Until(give);
            var o = k.Do(0.6f, HandOutPose, DollStyle.Stand, c.at);
            c.Do(0.6f, TakeHandPose, DollStyle.Stand, k.at);
            fish[onRack - 1].Held(o.from + 0.3f, c.m, HouseGrip.HandR, 0.15f, 0.02f);
            s.a = o.from + 0.3f;
            k.Do(0.5f, NodPose); c.Do(0.5f, NodPose);
            c.Go(c.at + (c.at - k.at).normalized * 0.4f + rack.outward * 0.2f);
k.Go(counter + rack.outward * 0.12f, counter); // out round the store's corner, then in to the counter
                        k.Go(counter, counter + rack.outward);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>b (kids, 1 day in 3): a kid stops in front of the rack, pokes the nearest fish (it swings 10 deg) and runs off giggling.</summary>
        public static HouseUse FishPoke(int kid, Vector2 at, FishRack rack, int onRack, Vector2 runTo, float t0)
        {
            onRack = Mathf.Clamp(onRack, 1, MarketPartGeo.RackFish);
            var u = new HouseUse(new CampScene(CampUse.FishRackPoke, t0, rack.mid) { holdFocus = true, p0 = rack.mid, p1 = rack.along });
            var s = u.scene;
            var fish = RackFish(u, rack, onRack);
            var w = new Who(u, kid, at, true);
            var h0 = rack.Hook(0);
            var spot = new Vector2(h0.x, h0.z) - rack.along * 0.035f;
            w.Go(spot, new Vector2(h0.x, h0.z), 0f, null, PropKind.None, PropSlot.Hand, true);
            w.Do(0.6f, null, DollStyle.Stand, new Vector2(h0.x, h0.z));
            var poke = w.Do(0.6f, KidPokePose, DollStyle.Stand, new Vector2(h0.x, h0.z));
            s.a = poke.from + 0.25f;
            Swing(fish[0], rack, 0, poke.from + 0.27f, 10f);
            w.Do(0.7f, GigglePose);
            w.Go(runTo, null, 0f, null, PropKind.None, PropSlot.Hand, true);
            w.Do(0.6f, GigglePose);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>b (evening or rain): the keeper takes what is left down into the basket, one by one, and carries it in at the store's hatch.</summary>
        public static HouseUse FishTakeIn(int keeper, Vector2 at, FishRack rack, Vector2 storeSide, Vector2 hatch, int onRack, float t0)
        {
            onRack = Mathf.Clamp(onRack, 1, MarketPartGeo.RackFish);
            var u = new HouseUse(new CampScene(CampUse.FishRackIn, t0, rack.mid) { holdFocus = true, p0 = rack.mid, p1 = rack.along });
            var s = u.scene;
            var fish = RackFish(u, rack, onRack);
            var w = new Who(u, keeper, at);
            for (int i = onRack - 1; i >= 0; i--)
            {
                var hook = rack.Hook(i);
                var spot = rack.HangSpot(i, storeSide);
                if (i == onRack - 1) w.Go(spot, new Vector2(hook.x, hook.z), 0f, null, PropKind.FishBasket, PropSlot.Arms);
                else w.Move(spot, 0.3f, null, new Vector2(hook.x, hook.z), PropKind.FishBasket, PropSlot.Arms);
                var un = w.Do(0.8f, UnhangFishPose, DollStyle.Stand, new Vector2(hook.x, hook.z), PropKind.FishBasket, PropSlot.Arms);
                fish[i].Held(un.from + 0.24f, w.m, HouseGrip.HandR, 0.1f);
                fish[i].Gone(un.from + 0.65f);
            }
            w.Go(hatch, hatch - rack.outward, 0f, null, PropKind.FishBasket, PropSlot.Arms);
            w.Hide(0.8f);
            HousePieceScenes.Done(s);
            return u;
        }
    }
}
