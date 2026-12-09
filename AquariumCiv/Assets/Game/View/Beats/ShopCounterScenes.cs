// B90 (docs/design/animation-specs.md, #925 / #932, signed off by the owner 2026-12-07): people use the shop counter, as pure CampScene builders
// on B86's kit (HouseUse, HouseThing, HousePieceScenes.Who). The counter is the shop's lower shutter: hinged at the opening's sill, it stands
// up closed (by night, the bar across it) and is swung down onto its brackets as the counter at 8 (the bakery's hatch at 7, ★ Q1/Q2); A2's
// upper shutter is pushed up and propped as a canopy. The household above keeps the counter (★ Q3): out of the door to open up, then in the
// opening (behind the counter, the head under the lintel: the AnimLab check of #932). The owner's 2026-12-07 call on b90-open-shut / b90-serve
// ("the seller is huge and clipping"): while they open, shut or serve from inside they are drawn smaller, to fit under the lintel
// (ShopCounter.FitUnder, CampPart.fit); the lean and the shoo (signed off as they were) keep them full size. Serving over it: a point at a good, a tiny gold coin
// on the counter (★ Q4, a look only: the sim has no money), the parcel over, a nod each; a second customer waits a step behind. A neighbour
// leans on its end to chat; kids hang on it and are shooed off (1 time in 3 the bolder one is given an apple). Every pose is a named static
// method, so the AnimBench clips (Tools/AnimBench/clips/b90-*, written by Tools/AnimBench.Tests/ShopCounterClipTests) step the same
// timelines. Every number [est] until the owner signs the clips off.
//
// The counters are low for the dolls (B90.0's scale note): a town counter's top is 0.04-0.07 up, a grown-up's hip; a kid's waist.
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;
using Who = AquariumCiv.View.HousePieceScenes.Who;

namespace AquariumCiv.View
{
    /// <summary>B90.0 [est].</summary>
    public static class ShopGeo
    {
        /// <summary>B90.1 (★ Q1, Q2): the counter is down 8-16 view hours (the bakery's hatch 7-14).</summary>
        public const float OpenHour = 8f, CloseHour = 16f, BakeryOpen = 7f, BakeryClose = 14f;
        public static bool CounterDownAt(float hour, bool bakery) => bakery ? hour >= BakeryOpen && hour < BakeryClose : hour >= OpenHour && hour < CloseHour;
        /// <summary>The open and shut beats' windows after the hours (CampLife.TryShops).</summary>
        public const float BeatWindow = 0.6f;
        /// <summary>B90.1: is a shop's (bakery's) counter drawn down at <paramref name="hour"/> between beats? Today's last open / shut beat
        /// (<paramref name="beatDown"/> at <paramref name="beatHour"/>) holds until the next hour mark; else by the hour, shut through the
        /// opening window until the keeper lets it down and down through the closing one until they put it up.</summary>
        public static bool CounterShownDown(float hour, bool bakery, bool beat, bool beatDown, float beatHour)
        {
            float open = bakery ? BakeryOpen : OpenHour, close = bakery ? BakeryClose : CloseHour;
            int Part(float h) => h < open ? 0 : h < close ? 1 : 2;
            if (beat && Part(beatHour) == Part(hour)) return beatDown;
            if (hour >= open && hour < open + BeatWindow) return false;
            if (hour >= close && hour < close + BeatWindow) return true;
            return CounterDownAt(hour, bakery);
        }
        /// <summary>The counter (the lower shutter) as drawn: out from the wall (PiecesTrades.Counter's 0.06 at the trades' fit, ~0.67).</summary>
        public const float Depth = 0.04f;
        /// <summary>The flap's tilt (deg from hanging down, outward): down as the counter 90, up closed 180. A2's canopy: closed 0, propped 105.</summary>
        public const float FlapDown = 90f, FlapUp = 180f, CanopyUp = 105f;
        /// <summary>The swing down onto the brackets and up shut (B90.a: a `Back` 0.3-0.5 s).</summary>
        public const float SwingDown = 0.5f, SwingUp = 0.35f;
        /// <summary>Where a customer stands (out from the counter's front), a second in the queue behind them, the keeper inside the wall.</summary>
        public const float CustomerOut = 0.075f, QueueBack = 0.07f, KeeperIn = 0.03f;
        /// <summary>The coin (a 0.012 u disc, view only).</summary>
        public const float CoinR = 0.006f;
        /// <summary>B90 fix (owner 2026-12-07, "the seller is huge and clipping": shrink the one in the shop so they fit): the gap kept between
        /// the keeper's hat and the lintel while they stand in the opening (<see cref="ShopCounter.FitUnder"/>) [est].</summary>
        public const float HeadRoom = PegDoll.HeadRoom; // #935: the shared rule's
        /// <summary>#935: a shop door's half width (TradeLook's 0.09 wide door at the trades' fit, ~0.67, and its frame).</summary>
        public const float DoorHalf = 0.04f;
    }

    /// <summary>B90: a shop's counter as the director sees it (Pieces.TradeLookFace's counter, door and bench, lot → world).</summary>
    public struct ShopCounter
    {
        /// <summary>The counter's middle (ground), the street side, the door (ground, on the wall).</summary>
        public Vector2 mid, outward, door;
        public float top, len, depth;
        /// <summary>The opening's top (the lintel; the keeper's head is under it or behind the wall above it).</summary>
        public float lintel;
        /// <summary>A2's upper shutter propped as a canopy (its hinge at the lintel, its board's length; 0: none).</summary>
        public float canopy;
        public bool bakery, hasBench;
        /// <summary>The bakery's bench of loaves before the hatch.</summary>
        public Vector2 bench;
        public Vector2 Right => new Vector2(-outward.y, outward.x);
        /// <summary>A point <paramref name="x"/> along the counter and <paramref name="o"/> out from its middle.</summary>
        public Vector2 At(float x, float o) => mid + Right * x + outward * o;
        /// <summary>The wall's face behind the counter (the flap's hinge line).</summary>
        public Vector2 Wall => At(0f, -depth * 0.5f - 0.002f);
        /// <summary>#935: the shop door's top over the ground (0: not known; the door's roof: <see cref="DoorRoof"/>).</summary>
        public float doorTop;
        public HouseFront Front => new HouseFront(Wall, outward, Vector2.Dot(door - Wall, Right)) { doorTop = doorTop };
        /// <summary>#935: the shop door as a roof people step under (none with no <see cref="doorTop"/>).</summary>
        public CampRoof DoorRoof => CampRoof.Door(door, outward, ShopGeo.DoorHalf, doorTop);
        /// <summary>The keeper's spot in the opening (inside the wall); a customer's before the counter (x along).</summary>
        public Vector2 Keeper => At(0f, -depth * 0.5f - ShopGeo.KeeperIn);
        public Vector2 Customer(float x = 0f) => At(x, depth * 0.5f + ShopGeo.CustomerOut);
        /// <summary>A good's place on the counter (i of n), at <see cref="top"/>.</summary>
        public Vector3 Good(int i, int n) { var g = At(-len * 0.34f + i * len * 0.68f / Mathf.Max(1, n - 1), 0f); return new Vector3(g.x, top + 0.006f, g.y); }
        /// <summary>The flap's top edge when closed (up), where a hand lets it down.</summary>
        public Vector3 FlapEdgeUp => new Vector3(Wall.x, top + depth, Wall.y);
        public Vector3 FlapEdgeDown { get { var g = At(0f, depth * 0.5f); return new Vector3(g.x, top, g.y); } }
        public Vector3 BarSeat => new Vector3(Wall.x + outward.x * 0.006f, top + depth * 0.6f, Wall.y + outward.y * 0.006f);
        /// <summary>B90 fix: how tall the keeper in the opening may be drawn (feet on the floor inside to the hat's crown): the lintel less
        /// <see cref="ShopGeo.HeadRoom"/>. A town counter's lintel is 0.13-0.15 over the ground, a dressed grown-up 0.23 (more zoomed out), so
        /// they are drawn ~0.6 of their size in there (PegDoll.SizeToFit); out of the door they are themselves again.</summary>
        public float FitUnder => lintel - ShopGeo.HeadRoom;
        public Vector3 CanopyEdge(float tilt) { float a = tilt * Mathf.Deg2Rad; var g = Wall + outward * canopy * Mathf.Sin(a); return new Vector3(g.x, lintel - canopy * Mathf.Cos(a), g.y); }
    }

    public enum ShopFx
    {
        None,
        /// <summary>The counter (or the wall, a knock) jolts (value: deg).</summary>
        Jolt,
        /// <summary>The counter is down and its goods may show / up and bare.</summary>
        Opened, Closed,
    }

    public static class ShopCounterScenes
    {
        public const int FxBase = 500;
        static void Do(CampScene s, float t, ShopFx what, Vector3 at, int member = -1, float value = 0f) =>
            s.Fx(t, CampFxKind.Village, at, value, FxBase + (int)what, CampAnchor.Ground, member);
        public static ShopFx FxOf(CampFx f) => f.kind == CampFxKind.Village && f.count >= FxBase && f.count < FxBase + 100 ? (ShopFx)(f.count - FxBase) : ShopFx.None;
        static Vector2 G2(Vector3 v) => new Vector2(v.x, v.z);
        static float Hit(float t, float at) => t >= at && t < at + 0.1f ? 1f : 0f;

        // ================================================================== the poses (named for AnimBench)
        /// <summary>a.1: the bar lifted off its seat (both arms x 62, the hit; up 0.02 to x 78).</summary>
        public static void LiftBarPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.25f), up = In(t, 0.3f, 0.25f);
            var a = Lerp(new Vector3(20f, 0f, 8f), new Vector3(62f + 16f * up, 0f, 0f), k);
            p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean += 6f * k; p.hit = Hit(t, 0.25f);
        }
        /// <summary>a.1: the bar leant against the wall beside the opening (bent, the hands down, 0.5 s).</summary>
        public static void BarAsidePose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.lean += 25f * b; p.armR = Lerp(new Vector3(78f, 0f, 0f), new Vector3(30f, 0f, 6f), In(t, 0f, len)); p.armL = new Vector3(p.armR.x, 0f, -6f);
            p.yaw += 35f * b;
        }
        /// <summary>a.1: one hand on the closed shutter's top edge (x 62, the hit), following it down as it falls onto its brackets (x 62 → 22).</summary>
        public static void SwingDownPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.2f), fall = In(t, 0.2f, ShopGeo.SwingDown);
            p.armR = Lerp(Lerp(new Vector3(20f, 0f, 8f), new Vector3(62f, 0f, 2f), k), new Vector3(22f, 0f, 2f), fall);
            p.lean += 10f * k + 8f * fall; p.hit = Hit(t, 0.2f);
        }
        /// <summary>a.1 (A2): the upper shutter pushed up and out from under its edge (both arms x 112 → 128, the hit) and propped.</summary>
        public static void CanopyUpPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f), push = In(t, 0.3f, 0.35f) * (1f - In(t, len - 0.25f, 0.25f));
            var a = Lerp(new Vector3(20f, 0f, 8f), new Vector3(112f + 16f * push, 0f, 2f), k * (1f - In(t, len - 0.25f, 0.25f)));
            p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean -= 6f * k; p.hit = Hit(t, 0.3f);
        }
        /// <summary>a.1: in the opening, the goods set out one by one (the right arm forward x 50 every 0.4 s, each hit: a good pops on).</summary>
        public static void SetGoodsPose(ref DollPose p, float t, float len)
        {
            float c = Mathf.Repeat(t, 0.4f);
            p.armR = Lerp(new Vector3(30f, 0f, 10f), new Vector3(55f, 0f, 0f), Bump(c, 0f, 0.4f)); p.lean += 12f; p.hit = c >= 0.2f && c < 0.3f && t < len - 0.1f ? 1f : 0f;
        }
        /// <summary>a.2: the goods taken in one by one (the arm out to each and back to the chest).</summary>
        public static void TakeGoodsPose(ref DollPose p, float t, float len)
        {
            float c = Mathf.Repeat(t, 0.4f);
            p.armR = Lerp(new Vector3(50f, 0f, -10f), new Vector3(55f, 0f, 0f), Bump(c, 0f, 0.4f)); p.armL = new Vector3(45f, 0f, 10f); p.lean += 12f; p.hit = c >= 0.15f && c < 0.25f && t < len - 0.1f ? 1f : 0f;
        }
        /// <summary>a.2: both hands under the counter's edge (x 22, the hit), lifting it up shut (x 22 → 100, lean 10 → 0); the knock.</summary>
        public static void LiftFlapPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.2f), up = In(t, 0.25f, ShopGeo.SwingUp);
            var a = Lerp(Lerp(new Vector3(20f, 0f, 8f), new Vector3(22f, 0f, 2f), k), new Vector3(96f, 0f, 2f), up);
            p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean += 14f * k * (1f - up) + 4f * up; p.squash -= 0.05f * k * (1f - up); p.hit = Hit(t, 0.2f);
        }
        /// <summary>a.2 (A2): the canopy's edge taken (x 112, the hit) and lowered shut (x 112 → 70).</summary>
        public static void CanopyDownPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f), down = In(t, 0.3f, 0.5f);
            var a = Lerp(Lerp(new Vector3(20f, 0f, 8f), new Vector3(114f, 0f, 2f), k), new Vector3(60f, 0f, 2f), down);
            p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.lean -= 4f * k; p.hit = Hit(t, 0.3f);
        }
        /// <summary>a.2: the bar taken up from beside the opening (bent) and dropped into its seat (both hands x 90 → 70, the hit), a tug to check.</summary>
        public static void DropBarPose(ref DollPose p, float t, float len)
        {
            float pick = Bump(t, 0f, 0.5f), seat = In(t, 0.45f, 0.3f), tug = Bump(t, len - 0.3f, 0.2f);
            p.yaw += 35f * pick; p.lean += 25f * pick - 5f * tug;
            var a = Lerp(new Vector3(30f, 0f, 6f), Lerp(new Vector3(90f, 0f, 0f), new Vector3(66f, 0f, 0f), seat), In(t, 0.25f, 0.2f));
            p.armR = a; p.armL = new Vector3(a.x, 0f, -a.z); p.hit = Hit(t, 0.7f);
        }
        /// <summary>b: the keeper leans out over the counter (lean 15), the hands resting on it.</summary>
        public static void KeeperLeanPose(ref DollPose p, float t, float len) { float k = In(t, 0f, 0.3f) * (1f - In(t, len - 0.25f, 0.25f)); p.lean += 15f * k; p.armL = Lerp(p.armL, new Vector3(40f, 0f, 10f), k); }
        /// <summary>b: the keeper picks up the good pointed at (arm x 60 down to it, the hit) and holds it out (x 80).</summary>
        public static void PickGoodPose(ref DollPose p, float t, float len)
        {
            float down = Bump(t, 0f, 0.5f), hold = In(t, 0.35f, 0.25f);
            p.lean += 15f + 10f * down; p.armR = Lerp(Lerp(new Vector3(30f, 0f, 8f), new Vector3(48f, 0f, 14f), down), new Vector3(80f, 0f, 2f), hold); p.armL = new Vector3(40f, 0f, 10f); p.hit = Hit(t, 0.22f);
        }
        /// <summary>b: holding the good out over the counter.</summary>
        public static void HoldOutPose(ref DollPose p, float t, float len) { p.lean += 15f; p.armR = new Vector3(80f, 0f, 2f); p.armL = new Vector3(40f, 0f, 10f); }
        /// <summary>b: the customer points at a good (arm x 80 toward it, 0.5 s).</summary>
        public static void PointGoodPose(ref DollPose p, float t, float len) { float b = In(t, 0f, 0.2f) * (1f - In(t, len - 0.15f, 0.15f)); p.armR = Lerp(new Vector3(25f, 0f, 10f), new Vector3(78f, 0f, 0f), b); p.lean += 10f * b; }
        /// <summary>b: the coin put down on the counter (arm x 50, the hit: it pops on).</summary>
        public static void PayCoinPose(ref DollPose p, float t, float len) { float b = Bump(t, 0f, len); p.armR = Lerp(new Vector3(25f, 0f, 10f), new Vector3(52f, 0f, 2f), b); p.lean += 16f * b; p.hit = Hit(t, len * 0.45f); }
        /// <summary>b: the good taken (arm x 78, the hit as it comes over), back to the side with it.</summary>
        public static void TakeGoodPose(ref DollPose p, float t, float len) { float b = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f) * 0.7f); p.armR = Lerp(new Vector3(25f, 0f, 10f), new Vector3(78f, 0f, 0f), b); p.lean += 10f * b; p.hit = Hit(t, 0.2f); }
        /// <summary>b: the coin swept in (arm x 40 → 20 along the counter, the hit: it is gone).</summary>
        public static void SweepCoinPose(ref DollPose p, float t, float len) { float k = In(t, 0f, len); p.lean += 18f; p.armR = new Vector3(Mathf.Lerp(42f, 22f, k), 0f, Mathf.Lerp(20f, -10f, k)); p.hit = Hit(t, len * 0.5f); }
        /// <summary>A nod (0.5 s); the keeper's leaning out.</summary>
        public static void NodPose(ref DollPose p, float t, float len) { p.lean += 12f * Bump(t, 0.05f, Mathf.Min(0.45f, len - 0.05f)); }
        public static void KeeperNodPose(ref DollPose p, float t, float len) { p.lean += 15f; NodPose(ref p, t, len); }
        /// <summary>b.3: the first bread sniffed (the loaf up to the face, the head down to it, a happy squash 0.95 ↔ 1).</summary>
        public static void SniffPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.armR = Lerp(new Vector3(30f, 0f, 8f), new Vector3(100f, 0f, -18f), b); p.lean += 14f * b; p.squash -= 0.05f * Mathf.Abs(Mathf.Sin(t * 9f)) * b;
        }
        /// <summary>b.2: the second customer waits a step behind (B74's idle sway: weight shifting, a look along the goods).</summary>
        public static void WaitSwayPose(ref DollPose p, float t, float len) { p.roll += 3f * Mathf.Sin(t * Mathf.PI); p.yaw += 10f * Mathf.Sin(t * 0.7f); }
        /// <summary>c.1 (new: <c>CounterLean</c>): forearms flat on the counter top (lean 15, arms x 70: the hands at about 0.074, the shop counters' height), the hips back, a chat bob.</summary>
        public static void CounterLeanPose(ref DollPose p, float t, float len)
        {
            float k = Easing.Apply(Ease.Back, Mathf.Clamp01(t / 0.45f)) * (1f - In(t, len - 0.3f, 0.3f));
            p.lean += 15f * k; p.squash -= 0.03f * k; p.offset.z += 0.02f * k;
            p.armL = Lerp(p.armL, new Vector3(70f, 0f, 22f), k); p.armR = Lerp(p.armR, new Vector3(70f, 0f, -22f), k);
            p.offset.y += 0.003f * Mathf.Abs(Mathf.Sin(t * 5f)) * k; p.yaw += 8f * Mathf.Sin(t * 0.9f) * k;
        }
        /// <summary>c.1: the keeper leans out to the leaner (lean 10), chatting (B7.a's bob), a laugh at 3 s.</summary>
        public static void KeeperChatPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f) * (1f - In(t, len - 0.25f, 0.25f)); float laugh = Bump(t, 3f, 0.7f);
            p.lean += 10f * k - 8f * laugh; p.offset.y += (0.003f * Mathf.Abs(Mathf.Sin(t * 5f)) + 0.006f * Mathf.Abs(Mathf.Sin(t * 16f)) * laugh) * k; p.armL = new Vector3(40f, 0f, 10f);
        }
        /// <summary>c.1: the leaner straightens and steps aside for a customer (a beat step, 0.3 s).</summary>
        public static void StepAsidePose(ref DollPose p, float t, float len) { p.lean += 6f * (1f - In(t, 0f, len)); }
        /// <summary>c.1: off the counter with a small wave (WaveSmall: the right hand up x 100, two flaps).</summary>
        public static void WaveSmallPose(ref DollPose p, float t, float len) { float b = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f)); p.armR = Lerp(new Vector3(25f, 0f, 10f), new Vector3(100f, 0f, 30f + 20f * Mathf.Sin(t * 14f)), b); }
        /// <summary>c.1: a laugh (0.6 s) standing.</summary>
        public static void LaughPose(ref DollPose p, float t, float len) { float b = Bump(t, 0f, len); p.lean -= 10f * b; p.offset.y += 0.006f * Mathf.Abs(Mathf.Sin(t * 16f)) * b; }
        /// <summary>d.1: a kid hangs on the counter's edge (it is the kid's waist: arms over it x 120, the chest down on it, lean 42, the feet up
        /// 0.012, a slow swing ±4 at 1 Hz).</summary>
        public static void KidHangPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f) * (1f - In(t, len - 0.15f, 0.15f));
            p.lean += 42f * k; p.lift += 0.012f * k; p.roll += 4f * Mathf.Sin(t * Mathf.PI * 2f) * k;
            p.armL = Lerp(p.armL, new Vector3(118f, 0f, 18f), k); p.armR = Lerp(p.armR, new Vector3(118f, 0f, -18f), k);
        }
        /// <summary>d.1: the second kid reaches for a good (arm x 90 toward it, 0.5 s, held).</summary>
        public static void KidReachPose(ref DollPose p, float t, float len) { float k = In(t, 0.3f, 0.5f) * (1f - In(t, len - 0.2f, 0.2f)); p.armR = Lerp(new Vector3(20f, 0f, 10f), new Vector3(90f, 0f, 0f), k); p.lean += 18f * k; p.lift += 0.006f * k; }
        /// <summary>d.2 (new: the shoo): the keeper leans out and flaps both hands outward (x 60 ↔ 90 at 3 Hz, 0.8 s), a head shake ±10.</summary>
        public static void ShooPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.15f) * (1f - In(t, len - 0.2f, 0.2f)), f = Mathf.Sin(t * 3f * Mathf.PI * 2f);
            p.lean += 14f * k; p.armL = Lerp(p.armL, new Vector3(75f + 15f * f, 0f, 30f), k); p.armR = Lerp(p.armR, new Vector3(75f - 15f * f, 0f, -30f), k);
            p.yaw += 10f * Mathf.Sin(t * 4f * Mathf.PI) * k;
        }
        /// <summary>d.2: off the counter (the feet down, a squash on landing).</summary>
        public static void KidDropPose(ref DollPose p, float t, float len) { p.squash -= 0.12f * Bump(t, len * 0.3f, len * 0.6f); p.armL = new Vector3(50f, 0f, -40f); p.armR = new Vector3(50f, 0f, 40f); }
        /// <summary>d.2: turned, looking back at the shop.</summary>
        public static void LookBackPose(ref DollPose p, float t, float len) { p.lean -= 4f; p.armL = new Vector3(15f, 0f, -12f); p.armR = new Vector3(15f, 0f, 12f); }
        public static void GigglePose(ref DollPose p, float t, float len) => MarketPartScenes.GigglePose(ref p, t, len);
        /// <summary>d.2 (1 time in 3): the keeper holds out something small (an apple: arm x 62).</summary>
        public static void HoldAppleKeeperPose(ref DollPose p, float t, float len) { float b = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f)); p.lean += 15f; p.armR = Lerp(new Vector3(30f, 0f, 8f), new Vector3(70f, 0f, 2f), b); }
        /// <summary>d.2: the bolder kid takes it (arm x 95 up; a hop). A hand-over, so no hit (the clip test asserts the apple changes hands).</summary>
        public static void KidTakePose(ref DollPose p, float t, float len) { float b = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f) * 0.6f); p.armR = Lerp(new Vector3(20f, 0f, 10f), new Vector3(95f, 0f, 0f), b); p.lean += 10f * b; p.offset.y += 0.01f * Bump(t, 0.35f, 0.25f); }

        static readonly (string name, CampPoseFn fn)[] Poses =
        {
            ("ShopLiftBar", LiftBarPose), ("ShopBarAside", BarAsidePose), ("ShopSwingDown", SwingDownPose), ("ShopCanopyUp", CanopyUpPose),
            ("ShopSetGoods", SetGoodsPose), ("ShopTakeGoods", TakeGoodsPose), ("ShopLiftFlap", LiftFlapPose), ("ShopCanopyDown", CanopyDownPose),
            ("ShopDropBar", DropBarPose), ("ShopKeeperLean", KeeperLeanPose), ("ShopPickGood", PickGoodPose), ("ShopHoldOut", HoldOutPose),
            ("ShopPointGood", PointGoodPose), ("ShopPayCoin", PayCoinPose), ("ShopTakeGood", TakeGoodPose), ("ShopSweepCoin", SweepCoinPose),
            ("ShopNod", NodPose), ("ShopKeeperNod", KeeperNodPose), ("ShopSniff", SniffPose), ("ShopWaitSway", WaitSwayPose),
            ("CounterLean", CounterLeanPose), ("ShopKeeperChat", KeeperChatPose), ("ShopStepAside", StepAsidePose), ("ShopWaveSmall", WaveSmallPose),
            ("ShopLaugh", LaughPose), ("ShopKidHang", KidHangPose), ("ShopKidReach", KidReachPose), ("ShopShoo", ShooPose),
            ("ShopKidDrop", KidDropPose), ("ShopLookBack", LookBackPose), ("ShopGiggle", GigglePose), ("ShopHoldApple", HoldAppleKeeperPose),
            ("ShopKidTake", KidTakePose),
        };
        public static CampPoseFn PoseOf(string name) { foreach (var (n, f) in Poses) if (n == name) return f; return null; }
        public static string NameOf(CampPoseFn fn) { if (fn == null) return null; foreach (var (n, f) in Poses) if (f == fn) return n; return null; }

        // ================================================================== the counter's things
        /// <summary>The flap (the lower shutter) as a thing at its hinge: up (closed) or down (the counter).</summary>
        public static HouseThing Flap(HouseUse u, ShopCounter c, bool down)
        {
            var f = u.Thing(HouseThingKind.Board); f.outward = c.outward; f.length = c.depth; f.halfWidth = c.len * 0.5f;
            f.Ground(0f, c.Wall, c.top, 0f, 0f, down ? ShopGeo.FlapDown : ShopGeo.FlapUp);
            return f;
        }
        public static HouseThing Canopy(HouseUse u, ShopCounter c, bool up)
        {
            if (c.canopy <= 0f) return null;
            var f = u.Thing(HouseThingKind.Board); f.outward = c.outward; f.length = c.canopy; f.halfWidth = c.len * 0.5f;
            f.Ground(0f, c.Wall + c.outward * 0.004f, c.lintel, 0f, 0f, up ? ShopGeo.CanopyUp : 0f);
            return f;
        }
        static HouseThing Bar(HouseUse u, ShopCounter c)
        {
            var b = u.Thing(HouseThingKind.Bar); b.outward = c.outward; b.length = c.len * 0.5f; b.halfWidth = c.len * 0.5f;
            return b;
        }
        /// <summary>Where the bar leans by day: against the wall beside the opening (right of it, toward the door).</summary>
        static Vector3 BarAside(ShopCounter c) { var g = c.At(c.len * 0.5f + 0.03f, -c.depth * 0.5f + 0.008f); return new Vector3(g.x, 0.03f, g.y); }
        /// <summary>The goods on the counter now (<paramref name="n"/> of them, the bakery's loaves).</summary>
        public static HouseThing[] Goods(HouseUse u, ShopCounter c, int n, bool on)
        {
            var g = new HouseThing[n];
            for (int i = 0; i < n; i++) { g[i] = u.Thing(c.bakery ? HouseThingKind.Loaf : HouseThingKind.Goods); if (on) { var at = c.Good(i, n); g[i].Ground(0f, G2(at), at.y); } }
            return g;
        }
        public const int GoodsShown = 3;

        // ================================================================== B90.a the shutters
        /// <summary>a.1 (8:00 ± 0.3 h; the bakery's hatch 7:00, a.3): the keeper comes out of the door, lifts the bar off the closed shutter and leans
        /// it on the wall, swings the counter down onto its brackets (a small Dust, the counter jolts), A2: pushes the upper shutter up as the
        /// canopy; the baker also sets the bench of loaves (three, one by one); goes in by the door and appears in the opening, and sets out the
        /// goods one by one. <see cref="CampScene.a"/>: the counter lands; <see cref="CampScene.b"/>: the keeper in the opening.</summary>
        public static HouseUse OpenUp(int keeper, ShopCounter c, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.ShopOpen, t0, c.mid) { holdFocus = true, p0 = c.mid, p1 = c.outward });
            var s = u.scene;
            var front = c.Front;
            var w = new Who(u, keeper, front.Inside);
            var flap = Flap(u, c, false);
            var canopy = Canopy(u, c, false);
            var bar = Bar(u, c); bar.Ground(0f, G2(c.BarSeat), c.BarSeat.y);
            var goods = Goods(u, c, GoodsShown, false);
            HousePieceScenes.ComeOut(w, front, 0.4f);
            var stand = c.At(0.02f, c.depth * 0.5f + 0.07f);
            w.Go(stand, c.mid);
            var lift = w.Do(0.6f, LiftBarPose, DollStyle.Stand, c.mid);
            bar.Held(lift.from + 0.25f, w.m, HouseGrip.Hands, 0.15f);
            var aside = BarAside(c);
            var put = w.Do(0.55f, BarAsidePose, DollStyle.Stand, c.mid);
            bar.Ground(put.from + 0.35f, G2(aside), aside.y, 0.15f, 0f, 75f);
            var sw = w.Do(0.85f, SwingDownPose, DollStyle.Stand, c.mid);
            flap.Ground(sw.from + 0.2f, c.Wall, c.top, ShopGeo.SwingDown, 0f, ShopGeo.FlapDown - 6f);
            flap.Ground(sw.from + 0.2f + ShopGeo.SwingDown, c.Wall, c.top, 0.12f, 0f, ShopGeo.FlapDown);
            s.a = sw.from + 0.2f + ShopGeo.SwingDown;
            s.Fx(s.a, CampFxKind.Dust, c.FlapEdgeDown, 0.5f);
            Do(s, s.a, ShopFx.Jolt, c.FlapEdgeDown, w.m, 1f);
            if (canopy != null)
            {
                var cu = w.Do(0.8f, CanopyUpPose, DollStyle.Stand, c.mid);
                canopy.Ground(cu.from + 0.3f, c.Wall + c.outward * 0.004f, c.lintel, 0.6f, 0f, ShopGeo.CanopyUp);
            }
            if (c.bakery && c.hasBench)
            {
                // a.3: the bench of loaves before the hatch (three, one by one, from the arms)
                var bstand = c.bench + c.outward * 0.06f;
                w.Go(bstand, c.bench);
                var set = w.Do(1.3f, SetGoodsPose, DollStyle.Stand, c.bench);
                for (int i = 0; i < 3; i++)
                {
                    var l = u.Thing(HouseThingKind.Loaf); var at = c.bench + c.Right * ((i - 1) * 0.025f);
                    l.Held(set.from + 0.05f + i * 0.4f, w.m, HouseGrip.HandR, 0f);
                    l.Ground(set.from + 0.2f + i * 0.4f, at, 0.04f, 0.12f);
                }
            }
            // in at the door (HousePieceScenes.GoIn); out of view inside they take the opening's size, so they appear in it already fitting
            w.Go(front.Door(0f), front.Door(-1f));
            w.at = front.Inside; w.fit = c.FitUnder; w.fitDeep = true;
            w.Hide(0.9f);
            w.at = c.Keeper; w.face = c.Keeper + c.outward;
            s.b = w.t;
            var setOut = w.Do(GoodsShown * 0.4f + 0.2f, SetGoodsPose, DollStyle.Stand, c.Keeper + c.outward);
            for (int i = 0; i < goods.Length; i++)
            {
                var at = c.Good(i, goods.Length);
                goods[i].Held(setOut.from + i * 0.4f + 0.05f, w.m, HouseGrip.HandR, 0f);
                goods[i].Ground(setOut.from + i * 0.4f + 0.22f, G2(at), at.y, 0.1f);
            }
            Do(s, w.t, ShopFx.Opened, new Vector3(c.mid.x, c.top, c.mid.y));
            w.Do(1.2f, null, DollStyle.Stand, c.Keeper + c.outward);
            HousePieceScenes.Done(s);
            return u;
        }

        /// <summary>a.2 (16:00 ± 0.3 h; the bakery 14:00): in the opening the goods go in one by one; out by the door; A2 lowers the canopy; the counter
        /// lifted up shut (the knock: the wall jolts); the bar taken up and dropped into its seat; a tug to check; in by the door.
        /// <see cref="CampScene.a"/>: the counter up; <see cref="CampScene.b"/>: barred.</summary>
        public static HouseUse ShutUp(int keeper, ShopCounter c, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.ShopShut, t0, c.mid) { holdFocus = true, p0 = c.mid, p1 = c.outward });
            var s = u.scene;
            var front = c.Front;
            var w = new Who(u, keeper, c.Keeper) { fit = c.FitUnder, fitDeep = true };
            w.face = c.Keeper + c.outward;
            var flap = Flap(u, c, true);
            var canopy = Canopy(u, c, true);
            var bar = Bar(u, c); var aside = BarAside(c); bar.Ground(0f, G2(aside), aside.y, 0f, 0f, 75f);
            var goods = Goods(u, c, GoodsShown, true);
            w.Do(0.6f, null, DollStyle.Stand, c.Keeper + c.outward);
            var take = w.Do(GoodsShown * 0.4f + 0.2f, TakeGoodsPose, DollStyle.Stand, c.Keeper + c.outward);
            for (int i = 0; i < goods.Length; i++) { goods[i].Held(take.from + i * 0.4f + 0.18f, w.m, HouseGrip.HandR, 0.1f); goods[i].Gone(take.from + i * 0.4f + 0.38f); }
            Do(s, w.t, ShopFx.Closed, new Vector3(c.mid.x, c.top, c.mid.y));
            // out by the door (the stair implied: hidden a moment, and back to their own size out of view)
            w.fit = 0f; w.fitDeep = false;
            w.Hide(0.5f, front.Inside);
            w.Go(front.Door(0.06f));
            var stand = c.At(0.02f, c.depth * 0.5f + 0.07f);
            w.Go(stand, c.mid);
            if (canopy != null)
            {
                var cd = w.Do(0.9f, CanopyDownPose, DollStyle.Stand, c.mid);
                canopy.Ground(cd.from + 0.3f, c.Wall + c.outward * 0.004f, c.lintel, 0.5f, 0f, 0f);
            }
            var lf = w.Do(0.25f + ShopGeo.SwingUp + 0.35f, LiftFlapPose, DollStyle.Stand, c.mid);
            flap.Ground(lf.from + 0.25f, c.Wall, c.top, ShopGeo.SwingUp, 0f, ShopGeo.FlapUp + 4f);
            flap.Ground(lf.from + 0.25f + ShopGeo.SwingUp, c.Wall, c.top, 0.1f, 0f, ShopGeo.FlapUp);
            s.a = lf.from + 0.25f + ShopGeo.SwingUp;
            Do(s, s.a, ShopFx.Jolt, new Vector3(c.Wall.x, c.top + c.depth, c.Wall.y), w.m, 1.5f);
            var drop = w.Do(1.1f, DropBarPose, DollStyle.Stand, c.mid);
            bar.Held(drop.from + 0.25f, w.m, HouseGrip.Hands, 0.15f);
            bar.Ground(drop.from + 0.7f, G2(c.BarSeat), c.BarSeat.y, 0.12f);
            s.b = drop.from + 0.7f;
            HousePieceScenes.GoIn(w, front, 0.8f);
            HousePieceScenes.Done(s);
            return u;
        }

        // ================================================================== B90.b serving over the counter
        /// <summary>One serve (b.1) inside a scene: the keeper (in the opening) leans out; the customer at <paramref name="spot"/> points at good
        /// <paramref name="which"/>; the keeper picks it up and holds it out; the coin goes down (it pops on); the good comes over (B7.b's arc
        /// over the counter, 0.04 high); the coin swept in; a nod each. Returns the time it ends; <paramref name="handOver"/>: the hand-over.</summary>
        static float ServeOne(HouseUse u, Who keeper, Who cust, ShopCounter c, HouseThing good, int which, int n, bool sniff, out float handOver)
        {
            var s = u.scene;
            var at = c.Good(which, n);
            float t = Mathf.Max(keeper.t, cust.t);
            keeper.Until(t, null); cust.Until(t, null);
            cust.face = cust.at + Unit(G2(at) - cust.at, c.outward * -1f);
            var point = cust.Do(0.6f, PointGoodPose, DollStyle.Stand, G2(at));
            keeper.Do(0.6f, KeeperLeanPose, DollStyle.Stand, c.Keeper + c.outward);
            var pick = keeper.Do(0.7f, PickGoodPose, DollStyle.Stand, G2(at));
            good.Held(pick.from + 0.22f, keeper.m, HouseGrip.HandR, 0.1f);
            cust.Until(pick.from + 0.2f, null);
            var pay = cust.Do(0.5f, PayCoinPose, DollStyle.Stand, c.At(Vector2.Dot(cust.at - c.mid, c.Right), 0f));
            var coin = u.Thing(HouseThingKind.Coin);
            var coinAt = c.At(Vector2.Dot(cust.at - c.mid, c.Right) * 0.6f, c.depth * 0.2f);
            coin.Held(pay.from + 0.05f, cust.m, HouseGrip.HandR, 0f); coin.Ground(pay.from + 0.225f, coinAt, c.top + 0.003f, 0.08f);
            keeper.Until(pay.to, HoldOutPose);
            var takeG = cust.Do(0.6f, TakeGoodPose, DollStyle.Stand, keeper.at);
            keeper.Do(0.6f, HoldOutPose, DollStyle.Stand, cust.at);
            handOver = takeG.from + 0.2f;
            good.Held(handOver, cust.m, HouseGrip.HandR, 0.25f, 0.04f);
            var sweep = keeper.Do(0.55f, SweepCoinPose, DollStyle.Stand, coinAt);
            coin.Held(sweep.from + 0.29f, keeper.m, HouseGrip.HandR, 0.1f); coin.Gone(sweep.from + 0.47f);
            if (sniff) cust.Do(0.8f, SniffPose);
            float nod = Mathf.Max(keeper.t, cust.t);
            keeper.Until(nod, null); cust.Until(nod, null);
            keeper.Do(0.5f, KeeperNodPose, DollStyle.Stand, cust.at); cust.Do(0.5f, NodPose, DollStyle.Stand, keeper.at);
            return Mathf.Max(keeper.t, cust.t);
        }

        /// <summary>b.1 (+ b.2 with <paramref name="second"/>, b.3 at the bakery: the loaf sniffed): a customer on a Shop errand walks up to the
        /// counter and is served; a second waits a step behind (swaying, looking at the goods), steps up when the first walks off, and is served
        /// too. The goods taken are refilled from inside (the keeper's next set-out is the plan's). <see cref="CampScene.a"/>: the first
        /// hand-over; <see cref="CampScene.b"/>: the coin on the counter.</summary>
        public static HouseUse Serve(int keeper, int customer, Vector2 custAt, int second, Vector2 secondAt, ShopCounter c, float t0, bool sniff = false)
        {
            var u = new HouseUse(new CampScene(CampUse.ShopServe, t0, c.mid) { holdFocus = true, p0 = c.mid, p1 = c.outward });
            var s = u.scene;
            var goods = Goods(u, c, GoodsShown, true);
            var k = new Who(u, keeper, c.Keeper) { fit = c.FitUnder, fitDeep = true }; k.face = c.Keeper + c.outward;
            var a = new Who(u, customer, custAt);
            var spot = c.Customer(-0.02f);
            a.Go(spot, c.mid);
            Who b = null;
            if (second != VillageScenes.Nobody)
            {
                b = new Who(u, second, secondAt);
                b.Until(1.2f, null);
                b.Go(spot + c.outward * ShopGeo.QueueBack + c.Right * 0.03f, c.mid);
            }
            k.Until(a.t - 0.2f, null);
            float end = ServeOne(u, k, a, c, goods[0], 0, GoodsShown, sniff, out float h1);
            s.a = h1;
            foreach (var f in u.things) if (f.kind == HouseThingKind.Coin) { s.b = f.path[1].t; break; }
            if (b != null) b.Until(end, WaitSwayPose);
            a.Go(spot + c.outward * 0.35f - c.Right * 0.3f, null, 0f, null, PropKind.None);
            if (b != null)
            {
                b.Until(a.t - 0.9f, WaitSwayPose);
                b.Go(spot, c.mid);
                ServeOne(u, k, b, c, goods[2], 2, GoodsShown, sniff, out _);
                b.Go(spot + c.outward * 0.35f + c.Right * 0.3f);
            }
            k.Do(0.8f, null, DollStyle.Stand, c.Keeper + c.outward);
            HousePieceScenes.Done(s);
            return u;
        }

        // ================================================================== B90.c a neighbour leans to chat
        /// <summary>c.1 (a grown-up who knows the keeper, counter down, no customer; about once a view day per shop): stops at the counter's left end,
        /// leans on it (CounterLean: forearms flat), the keeper leans out turned to them; they chat, a laugh; a customer coming
        /// (<paramref name="customer"/>, else nobody): the leaner straightens and steps aside 0.05, the customer is served, the leaner leans back;
        /// leaves with a small wave. <see cref="CampScene.a"/>: leaning; <see cref="CampScene.b"/>: the step aside.</summary>
        public static HouseUse Lean(int keeper, int leaner, Vector2 leanerAt, int customer, Vector2 custAt, ShopCounter c, float chatFor, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.ShopLean, t0, c.mid) { holdFocus = true, p0 = c.mid, p1 = c.outward });
            var s = u.scene;
            var goods = Goods(u, c, GoodsShown, true);
            var k = new Who(u, keeper, c.Keeper); k.face = c.Keeper + c.outward;
            var l = new Who(u, leaner, leanerAt);
            // the lean spot: before the counter's left end, turned in to it (the leaner's forearms on its end)
            var end = c.At(-c.len * 0.5f + 0.03f, 0f);
            var spot = c.At(-c.len * 0.5f + 0.03f, c.depth * 0.5f + 0.065f);
            l.Go(spot, end);
            s.a = l.t;
            var lean1 = l.Do(chatFor * 0.45f, CounterLeanPose, DollStyle.Stand, end);
            k.Until(lean1.from, null);
            k.face = k.at + Unit(l.at - k.at, c.outward);
            k.Do(chatFor * 0.45f, KeeperChatPose, DollStyle.Stand, l.at);
            if (customer != VillageScenes.Nobody)
            {
                var cu = new Who(u, customer, custAt);
                var cspot = c.Customer(0.03f);
                cu.Until(Mathf.Max(0.1f, l.t - WalkTime(custAt, cspot, Walk) + 0.3f), null);
                cu.Go(cspot, c.mid);
                // the leaner straightens and steps aside to let them be served (B86.1's door rule), and leans back after
                l.Until(cu.t - 0.3f, CounterLeanPose);
                var aside = spot - c.Right * 0.05f + c.outward * 0.02f;
                s.b = l.t;
                l.Move(aside, 0.35f, StepAsidePose, end);
                ServeOne(u, k, cu, c, goods[1], 1, GoodsShown, false, out _);
                cu.Go(cspot + c.outward * 0.35f + c.Right * 0.35f);
                l.Until(cu.t - 0.8f, null);
                l.Move(spot, 0.35f, StepAsidePose, end);
                k.face = k.at + Unit(l.at - k.at, c.outward);
                float t = Mathf.Max(l.t, k.t);
                l.Until(t, null); k.Until(t, null);
            }
            var lean2 = l.Do(chatFor * 0.45f, CounterLeanPose, DollStyle.Stand, end);
            k.Do(chatFor * 0.45f, KeeperChatPose, DollStyle.Stand, l.at);
            l.Do(0.7f, WaveSmallPose, DollStyle.Stand, k.at);
            l.Go(spot + c.outward * 0.3f - c.Right * 0.4f);
            k.Do(0.6f, null, DollStyle.Stand, c.Keeper + c.outward);
            HousePieceScenes.Done(s);
            return u;
        }

        // ================================================================== B90.d kids shooed off
        /// <summary>d.1 + d.2 (1-2 kids playing near a shop with the counter down, no customer; at most once a view day per shop): a kid runs up and
        /// hangs on the counter's edge, looking along the goods; a second reaches for one; 2.5 s in the keeper leans out and shoos (both hands
        /// flapping, a head shake); the kids drop off and run a few steps along the street front (never behind the counter), turn and look back,
        /// one giggles. <paramref name="gift"/> (1 time in 3): the keeper then holds out an apple and the bolder kid runs back for it and away
        /// again. <see cref="CampScene.a"/>: hanging; <see cref="CampScene.b"/>: the shoo.</summary>
        public static HouseUse Kids(int keeper, int kidA, Vector2 aAt, int kidB, Vector2 bAt, ShopCounter c, bool gift, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.ShopKids, t0, c.mid) { holdFocus = true, p0 = c.mid, p1 = c.outward });
            var s = u.scene;
            var goods = Goods(u, c, GoodsShown, true);
            var k = new Who(u, keeper, c.Keeper); k.face = c.Keeper + c.outward;
            var a = new Who(u, kidA, aAt, true);
            var hangAt = c.At(-0.02f, c.depth * 0.5f + 0.042f);
            a.Go(hangAt, c.At(-0.02f, 0f), 0f, null, PropKind.None, PropSlot.Hand, true);
            s.a = a.t;
            Who b = null;
            if (kidB != VillageScenes.Nobody)
            {
                b = new Who(u, kidB, bAt, true);
                b.Go(c.At(0.05f, c.depth * 0.5f + 0.05f), G2(c.Good(2, GoodsShown)), 0f, null, PropKind.None, PropSlot.Hand, true);
            }
            float shoo = s.a + 2.6f;
            a.Until(shoo + 0.25f, KidHangPose);
            if (b != null) b.Until(shoo + 0.25f, KidReachPose);
            k.Until(shoo, null);
            var sh = k.Do(0.9f, ShooPose, DollStyle.Stand, c.Keeper + c.outward);
            s.b = sh.from;
            // off the counter and away along the street front (never behind the counter), turn and look back, a giggle
            var runA = c.At(-0.42f, c.depth * 0.5f + 0.16f);
            a.Do(0.3f, KidDropPose); a.Go(runA, null, 0f, null, PropKind.None, PropSlot.Hand, true);
            a.face = a.at + Unit(c.mid - a.at, Vector2.up); a.Do(0.5f, LookBackPose, DollStyle.Stand, c.mid); a.Do(0.6f, GigglePose);
            if (b != null)
            {
                var runB = c.At(-0.34f, c.depth * 0.5f + 0.26f);
                b.Do(0.3f, KidDropPose); b.Go(runB, null, 0f, null, PropKind.None, PropSlot.Hand, true);
                b.Do(0.6f, LookBackPose, DollStyle.Stand, c.mid);
            }
            k.Do(0.5f, null, DollStyle.Stand, c.Keeper + c.outward);
            if (gift)
            {
                // 1 time in 3: an apple held out; the bolder kid (A) runs back for it (B7.b at kid height) and away again
                var apple = u.Thing(HouseThingKind.Apple);
                var hold = k.Do(2.6f, HoldAppleKeeperPose, DollStyle.Stand, c.At(-0.02f, 1f));
                apple.Held(hold.from, k.m, HouseGrip.HandR, 0f);
                a.Until(hold.from + 0.4f, null);
                a.Go(hangAt + c.outward * 0.012f, c.At(-0.02f, 0f), 0f, null, PropKind.None, PropSlot.Hand, true);
                var take = a.Do(0.6f, KidTakePose, DollStyle.Stand, k.at);
                apple.Held(take.from + 0.2f, a.m, HouseGrip.HandR, 0.2f, 0.02f);
                a.Go(runA + c.outward * 0.05f, null, 0f, null, PropKind.None, PropSlot.Hand, true);
                a.Do(0.6f, GigglePose);
            }
            HousePieceScenes.Done(s);
            return u;
        }
    }
}
