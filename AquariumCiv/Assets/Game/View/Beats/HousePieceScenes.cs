// B86 (docs/design/animation-specs.md, #894 / #895 follow-up, approved by the owner 2026-12-04 with the starred answer on all four questions):
// how people use the new house pieces, as pure CampScene builders (the #692 kit). The pieces: the taverns' seats (a), the mead hall's porch (b),
// the ale stake (c), the barrels (d), the home woodpile (e), the hurdle fence (f) and the inn's gallery (g). Every spot comes from the director
// (the piece's numbers in HousePieceGeo and a HouseFront: the front wall's middle on the ground and the way out of it). What the hands carry
// that the doll kit has no prop for (a mug, the ale bush, a log one by one, a cloth, a barrel rolled and stood up, the spigot, the trestle) is a
// HouseThing: where it is, step by step (on the ground at a point, in a hand, between two people's hands, rolled before someone, gone). Every
// pose is a named static method (PoseOf / NameOf), so the AnimBench clips (Tools/AnimBench/clips/b86-*, written from these builders by
// Tools/AnimBench.Tests/HousePieceClipTests) step the same timelines. Every number [est] until the owner signs the clips off.
//
// Owner 2026-12-04: a mallet strikes head first (the barrel's spigot, the hurdle's stake): the beat stands a mallet's length off the work
// (CampPose.StrikeStand) and lands the contact at the low end of the swing (CampPose.Tap). Beats are short, cute and literal.
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;

namespace AquariumCiv.View
{
    /// <summary>B86.0: the pieces as drawn (box units at the fit cap k = 0.85; a smaller lot draws them smaller) [est].</summary>
    public static class HousePieceGeo
    {
        /// <summary>A tavern bench's seat top, its distance out from the wall, its half length; two seats this far apart (B74's spacing).</summary>
        public const float BenchTop = 0.038f, BenchOut = 0.045f, BenchHalf = 0.085f, SeatGap = 0.07f;
        /// <summary>Where a drinker stands before sitting (out from the bench's line), and the server before the bench (bent over it).</summary>
        public const float SeatStand = 0.07f, ServeStand = 0.1f;
        /// <summary>A barrel: radius and height; a stack is two high.</summary>
        public const float BarrelR = 0.027f, BarrelH = 0.06f;
        /// <summary>Owner 2026-12-07 (b86-barrels: "the rolled barrel sits 90 degrees turned, behind the one who is pushing it"): a barrel rolled
        /// before a doll (<see cref="HouseGrip.Front"/>) lies this far ahead of the doll's body, on its side, its axis across the way they go.</summary>
        public const float RollAhead = 0.075f;
        /// <summary>The ground point under a barrel rolled before a doll standing at <paramref name="body"/> and facing <paramref name="facing"/>
        /// (the doll's front: local −z).</summary>
        public static Vector3 RolledAt(Vector3 body, Vector3 facing) => body + Flat(facing) * RollAhead;
        /// <summary>A barrel's middle above the ground point <paramref name="ground"/> under it, tilted <paramref name="tilt"/> deg (0 standing, 90 lying).</summary>
        public static Vector3 BarrelMid(Vector3 ground, float tilt) { float r = tilt * Mathf.Deg2Rad; return ground + Vector3.up * (BarrelH * 0.5f * Mathf.Cos(r) + BarrelR * Mathf.Sin(r)); }
        /// <summary>The barrel's rotation (its mesh: the foot at the origin, the axis up): <paramref name="tilt"/> tips it over sideways about
        /// <paramref name="facing"/>, so lying its axis runs across the way it rolls; <paramref name="rolled"/> (u along the facing) turns it about
        /// its axis, the top going forward, as a barrel rolled along the ground does.</summary>
        public static Quaternion BarrelRot(Vector3 facing, float tilt, float rolled) =>
            Quaternion.Euler(0f, YawOf(facing), 0f) * Quaternion.Euler(0f, 0f, tilt) * Quaternion.Euler(0f, -rolled / BarrelR * Mathf.Rad2Deg, 0f);
        /// <summary>The barrel mesh's foot for its middle at <paramref name="mid"/> and the rotation <paramref name="rot"/>.</summary>
        public static Vector3 BarrelFoot(Vector3 mid, Quaternion rot) => mid - rot * Vector3.up * (BarrelH * 0.5f);
        static float YawOf(Vector3 v) { v = Flat(v); return Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; }
        static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-8f ? v.normalized : Vector3.forward; }
        /// <summary>The home woodpile: its top (two rows of logs) and half its length along the wall.</summary>
        public const float PileTop = 0.055f, PileHalf = 0.05f;
        /// <summary>The pile's low logs: the bottom row's top (a log 0.034 thick at k 0.85). Owner 2026-12-07 round 3 (b86-woodpile: a kid on the
        /// pile's top overlapped the hut's eave three times; the pile can't move, the huts fill their lots): a kid sits on the low outer logs instead.</summary>
        public const float PileLow = 0.029f;
        /// <summary>Round 3: where the kid sits: this far from the pile's middle, out from the wall (on the outer low log's outer edge, past it a
        /// little on a two-log pile: the seat, not the body, is on the logs), facing away from the wall.</summary>
        public const float PileSitOut = 0.042f;
        /// <summary>The hurdle's top at its middle (0.06–0.077 along the run).</summary>
        public const float HurdleTop = 0.07f;
        /// <summary>The mead hall's footing lip at the open door (kids sit on it) and its porch: the posts' half spacing and distance out, the roof's edge and its height there.</summary>
        public const float StepTop = 0.034f, PorchPostX = 0.085f, PorchPostOut = 0.07f, PorchEdgeOut = 0.11f, PorchEdgeH = 0.19f;
        /// <summary>The mead hall's porch roof (SetCHouse.MeadHall at its largest, k 0.85): its half width, its top at the wall and its thickness.
        /// Owner 2026-12-07 round 2 (b86-porch: "the guy in the middle's head is clipped"): a grown-up's head (0.17 up, 0.043 round, a hat on it)
        /// doesn't fit under it; only a kid stands under the porch roof (<see cref="PorchUnder"/>).</summary>
        public const float PorchHalf = 0.119f, PorchWallH = 0.255f, PorchRoofT = 0.017f;
        /// <summary>A grown-up's straw hat (PegDoll: village fieldwork): its brim's radius, and its crown's top above the doll's head middle.</summary>
        public const float HatBrim = 0.075f, HatTop = 0.06f;
        /// <summary>The porch roof's underside <paramref name="o"/> u out from the front wall (it slopes down to <see cref="PorchEdgeH"/> at the edge).</summary>
        public static float PorchUnder(float o) => Mathf.Lerp(PorchWallH, PorchEdgeH, Mathf.Clamp01(o / PorchEdgeOut)) - PorchRoofT;
        /// <summary>The inn's gallery: its floor's height, depth and the rail's height above the floor; the rail spots' spacing.</summary>
        public const float GalleryFloor = 0.23f, GalleryDeep = 0.085f, RailUp = 0.06f, RailGap = 0.15f;
        /// <summary>Where a gallery leaner stands (out from the wall), and the street spot below a rail spot.</summary>
        public const float GalleryStand = 0.045f, StreetBelow = 0.15f;
        /// <summary>g.0: the stair inside, implied: in at the street door, hidden this long, out at the gallery door.</summary>
        public const float StairSeconds = 4f;
        /// <summary>A step in through a door (the doll is hidden this far inside the wall).</summary>
        public const float Inside = 0.05f;
        /// <summary>The ale stake: the bush this far out from the wall; its underside at set A (village hall) and set C (mead hall).</summary>
        public const float BushOut = 0.1f, BushLowA = 0.233f, BushLowC = 0.2f, BushR = 0.027f;
        /// <summary>c.3: the bush is low enough for one jump (set C) at or below this.</summary>
        public const float OneJumpBelow = 0.21f;
        /// <summary>A sitter's lift on a seat of this top (the Sit loop sits on the ground at −0.03, so +0.03: PropGeo.SeatLift).</summary>
        public static float Lift(float top) => PropGeo.SeatLift(top) + 0.03f;
    }

    /// <summary>B86: a house's front as the director sees it: the front wall's middle on the ground, the way out of it (the lot's −z), the
    /// door's place along the wall. Along the wall, + is to the right as seen from the street.</summary>
    public struct HouseFront
    {
        public Vector2 mid, outward;
        public float doorX;
        public HouseFront(Vector2 mid, Vector2 outward, float doorX) { this.mid = mid; this.outward = Unit(outward, Vector2.down); this.doorX = doorX; }
        public Vector2 Right => new Vector2(-outward.y, outward.x);
        /// <summary>A point <paramref name="x"/> along the wall and <paramref name="o"/> out from it.</summary>
        public Vector2 At(float x, float o) => mid + Right * x + outward * o;
        public Vector2 Door(float o = 0f) => At(doorX, o);
        /// <summary>Just inside the door (hidden there).</summary>
        public Vector2 Inside => At(doorX, -HousePieceGeo.Inside);
    }

    /// <summary>B86: a bench, a pile's top or the gallery's rail as a line of spots: its middle, along (to the right) and the way its front faces.</summary>
    public struct HouseSeat
    {
        public Vector2 at, along, facing;
        public float halfLong, top;
        public HouseSeat(Vector2 at, Vector2 along, Vector2 facing, float halfLong, float top) { this.at = at; this.along = Unit(along, Vector2.right); this.facing = Unit(facing, Vector2.down); this.halfLong = halfLong; this.top = top; }
        public Vector2 Seat(float x) => at + along * x;
        public Vector2 Before(float x, float o) => Seat(x) + facing * o;
    }

    /// <summary>B86: what a <see cref="HouseThing"/> is (the view draws it; AnimBench draws a small stand-in).</summary>
    public enum HouseThingKind { Mug, Bush, Log, Cloth, Barrel, Spigot, Table, Panel }

    /// <summary>B86: where a thing is from <see cref="HouseHold.t"/> on: on the ground at a point (y: its height), in a member's right or left
    /// hand, between both their hands, between two members' hands (<see cref="HouseHold.member2"/>'s left), rolled on the ground before a
    /// member, on a member's back, or gone.</summary>
    public enum HouseGrip { Ground, HandR, HandL, Hands, Pair, Front, Back, Gone }

    public struct HouseHold
    {
        public float t;
        public HouseGrip grip;
        public int member, member2;
        /// <summary>The ground point (x, height, z) for <see cref="HouseGrip.Ground"/>.</summary>
        public Vector3 at;
        /// <summary>Seconds it takes to get there from where it was (0: it jumps), and the arc's height on the way.</summary>
        public float move, arc;
        /// <summary>A barrel's tilt from upright (0 standing, 90 lying), reached over <see cref="move"/>.</summary>
        public float tilt;
    }

    /// <summary>B86: one small thing a beat moves about (a mug, the bush, a log...), step by step.</summary>
    public sealed class HouseThing
    {
        public HouseThingKind kind;
        /// <summary>The ale bush's brown (0 fresh green, 1 the season's end).</summary>
        public float brown;
        public readonly List<HouseHold> path = new();
        public HouseThing(HouseThingKind kind, float brown = 0f) { this.kind = kind; this.brown = brown; }
        public HouseThing Ground(float t, Vector2 at, float h, float move = 0f, float arc = 0f, float tilt = 0f) { path.Add(new HouseHold { t = t, grip = HouseGrip.Ground, at = new Vector3(at.x, h, at.y), move = move, arc = arc, tilt = tilt, member = -1, member2 = -1 }); return this; }
        public HouseThing Held(float t, int member, HouseGrip grip, float move = 0.2f, float arc = 0f, float tilt = 0f, int member2 = -1) { path.Add(new HouseHold { t = t, grip = grip, member = member, member2 = member2, move = move, arc = arc, tilt = tilt }); return this; }
        public HouseThing Gone(float t) { path.Add(new HouseHold { t = t, grip = HouseGrip.Gone, member = -1, member2 = -1 }); return this; }
        /// <summary>The step the thing is in at scene second <paramref name="u"/> (null before its first).</summary>
        public HouseHold? At(float u) { HouseHold? h = null; foreach (var s in path) if (s.t <= u + 1e-4f) h = s; return h; }
    }

    /// <summary>B86: a use playing now: its CampScene (the cast's parts and effects) and the things it moves.</summary>
    public sealed class HouseUse
    {
        public readonly CampScene scene;
        public readonly List<HouseThing> things = new();
        /// <summary>Where each member (by key) starts (the director's spot for them when the use begins).</summary>
        public readonly Dictionary<int, Vector2> starts = new();
        public HouseUse(CampScene scene) { this.scene = scene; }
        public HouseThing Thing(HouseThingKind kind, float brown = 0f) { var t = new HouseThing(kind, brown); things.Add(t); return t; }
    }

    /// <summary>B86: what a <see cref="CampFxKind.Village"/> effect of a house-piece use does (its count is <see cref="HousePieceScenes.FxBase"/> + this);
    /// <see cref="CampFx.scale"/> carries the value named below.</summary>
    public enum HouseFx
    {
        None,
        /// <summary>A piece jolts (a small wobble: the bench under a set-down, a post knocked, the pile, a barrel patted, the hurdle).</summary>
        Jolt,
        /// <summary>c.1: the fresh bush is tied on (it pops green and shakes); its brown goes to 0 (the brew day is today).</summary>
        BushFresh,
        /// <summary>c.3: the bush bobs (pitch 10 → 0 deg).</summary>
        BushBob,
        /// <summary>d.3: the spigot knocked in (a spurt).</summary>
        SpigotIn,
        /// <summary>e.1: the smoke at the smoke hole or chimney thickens for 10 s (×1.5).</summary>
        SmokeUp,
        /// <summary>e.1/e.2: the pile's top row shows one log fewer / more (value: the change).</summary>
        PileLogs,
        /// <summary>f.1: the leaning middle stake pushed straight (12 → 0 deg); a tap drives it in.</summary>
        StakeStraight, StakeTap,
        /// <summary>f.2: the middle third of the run swapped for the fresh panel.</summary>
        PanelNew,
        /// <summary>f.4: the hurdle wobbles (roll 6 → 0 deg) where a kid clipped it.</summary>
        HurdleWobble,
        /// <summary>g.0: the gallery door opens (the pane darkens) and shuts.</summary>
        GalleryDoorOpen, GalleryDoorShut,
    }

    public static class HousePieceScenes
    {
        const int Nobody = VillageScenes.Nobody;
        /// <summary>The fx count base, so house-piece effects never read as a VillageFx, MarketFx or ChurchFx (300).</summary>
        public const int FxBase = 300;
        static float G => GalleryLift;
        /// <summary>The gallery floor's height in the box (CampLife sets it from the inn as drawn; AnimBench keeps the spec's).</summary>
        public static float GalleryLift = HousePieceGeo.GalleryFloor;

        static void Do(CampScene s, float t, HouseFx what, Vector2 at, float h = 0f, int member = -1, float value = 0f) =>
            s.Fx(t, CampFxKind.Village, CampScenes5.G(at, h), value, FxBase + (int)what, CampAnchor.Ground, member);

        /// <summary>The house-piece effect an fx carries (None: not one of these).</summary>
        public static HouseFx FxOf(CampFx f) => f.kind == CampFxKind.Village && f.count >= FxBase && f.count < FxBase + 100 ? (HouseFx)(f.count - FxBase) : HouseFx.None;

        static float H(int a, int b, int salt) => BeatHash.U01(a, b, 8686 + salt);

        // ================================================================== a cursor over one member's timeline
        /// <summary>One member's timeline, built in order: walks, holds, hides.</summary>
        sealed class Who
        {
            readonly CampScene s;
            public readonly int m;
            public float t;
            public Vector2 at, face;
            public readonly bool kid;
            /// <summary>The last part was a <see cref="CampPart.step"/>: the hold after it keeps the step's facing and no walking legs (the step's
            /// speed would otherwise linger a moment as a walk turned the way it went).</summary>
            bool stepped;
            public Who(HouseUse u, int key, Vector2 at, bool kid = false) { s = u.scene; m = s.Add(key); u.starts[key] = at; this.at = at; face = at + Vector2.down; this.kid = kid; }
            float Pace => kid ? KidWalk : Walk;
            /// <summary>Walk to <paramref name="to"/> at the member's pace (or <paramref name="speed"/>), the pose laid over the walk if given.</summary>
            public CampPart Go(Vector2 to, Vector2? faceAfter = null, float speed = 0f, CampPoseFn pose = null, PropKind prop = PropKind.None, PropSlot slot = PropSlot.Hand, bool run = false)
            {
                if (speed <= 0f) speed = run ? KidRun : Pace;
                float len = WalkTime(at, to, speed);
                var f = faceAfter ?? (to + Dir(at, to, face - at));
                var p = s.Part(m, t, t + len, to, f, DollStyle.Stand, pose, prop, speed);
                p.slot = slot; p.run = run; p.poseWalking = pose != null;
                t += len; at = to; face = f; stepped = false;
                return p;
            }
            /// <summary>A short move of exactly <paramref name="len"/> seconds under a pose (a hop, a step up, a shuffle).</summary>
            public CampPart Move(Vector2 to, float len, CampPoseFn pose, Vector2? faceAfter = null, PropKind prop = PropKind.None, PropSlot slot = PropSlot.Hand)
            {
                float d = (to - at).magnitude;
                var f = faceAfter ?? face;
                var p = s.Part(m, t, t + len, to, f, DollStyle.Stand, pose, prop, Mathf.Max(0.02f, d / Mathf.Max(0.05f, len) * 1.02f));
                p.slot = slot; p.poseWalking = true; p.step = true;
                t += len; at = to; face = f; stepped = true;
                return p;
            }
            /// <summary>Hold a move (and a pose over it) here for <paramref name="len"/> seconds.</summary>
            public CampPart Do(float len, CampPoseFn pose = null, DollStyle style = DollStyle.Stand, Vector2? faceTo = null, PropKind prop = PropKind.None, PropSlot slot = PropSlot.Hand)
            {
                if (faceTo.HasValue) face = faceTo.Value;
                var p = s.Part(m, t, t + len, at, face, style, pose, prop);
                p.slot = slot; p.step = stepped;
                t += len;
                return p;
            }
            /// <summary>Hidden (indoors) for <paramref name="len"/> seconds; <paramref name="comeOutAt"/>: where they are when seen again (the gallery door).</summary>
            public CampPart Hide(float len, Vector2? comeOutAt = null)
            {
                if (comeOutAt.HasValue) at = comeOutAt.Value;
                var p = s.Part(m, t, t + len, at, face, DollStyle.Hidden);
                t += len;
                return p;
            }
            public void Until(float u, CampPoseFn pose = null, DollStyle style = DollStyle.Stand, PropKind prop = PropKind.None) { if (u > t + 1e-3f) Do(u - t, pose, style, null, prop); }
        }

        /// <summary>Come out of the door: hidden just inside for <paramref name="wait"/> s, then a step out.</summary>
        static void ComeOut(Who w, HouseFront f, float wait, float o = 0.06f) { w.at = f.Inside; w.face = f.Door(1f); w.Hide(Mathf.Max(0.05f, wait)); w.Go(f.Door(o)); }
        /// <summary>Go in at the door: walk to it, then hidden just inside.</summary>
        static void GoIn(Who w, HouseFront f, float stay = 0.6f, PropKind prop = PropKind.None) { w.Go(f.Door(0.0f), f.Door(-1f), 0f, null, prop); w.at = f.Inside; w.Hide(stay); }

        // ================================================================== the poses (named for AnimBench)
        static float Seat(float top) => HousePieceGeo.Lift(top);
        static void SitOn(ref DollPose p, float top) { Seated(ref p); p.lift += Seat(top); }
        /// <summary>The sip (B9.a): arm x 30 → 110, head back (lean −10), held 0.6 s, down; over 1.4 s from <paramref name="at"/>.</summary>
        static void Sip(ref DollPose p, float t, float at, float rest = 30f)
        {
            float k = In(t, at, 0.35f) * (1f - In(t, at + 0.95f, 0.35f));
            p.armR = Lerp(new Vector3(rest, 0f, 12f), new Vector3(135f, 0f, -22f), k); p.lean -= 10f * k;
        }
        /// <summary>Sips at <paramref name="first"/> and every <paramref name="every"/> s after, turned <paramref name="turn"/> deg toward the neighbour between them (B7.a's chat bob).</summary>
        static void SipChat(ref DollPose p, float t, float first, float every, float turn, float rest = 30f)
        {
            float c = Mathf.Repeat(t - first, every);
            Sip(ref p, c + (t < first ? -10f : 0f), 0f, rest);
            float chat = 1f - Bump(c, 0f, 1.4f);
            p.yaw += turn * chat; p.offset.y += 0.004f * Mathf.Abs(Mathf.Sin(t * 5f)) * chat;
        }

        // ---- a. the taverns' seats ----
        /// <summary>f.3/f.4 (owner 2026-12-04): up from the row, the weeding's end beat: straightens (lean 25 → 0), a hand to the small of the back,
        /// a look along the row (0.8 s).</summary>
        public static void UpFromRowPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.35f);
            p.lean += Mathf.Lerp(25f, -6f, k) * (1f - In(t, len - 0.2f, 0.2f)); p.squash = Mathf.Lerp(0.9f, 1f, k);
            p.armL = new Vector3(-30f * Bump(t, 0.25f, 0.5f), 0f, -20f); p.yaw += 15f * Bump(t, 0.3f, 0.45f);
        }
        /// <summary>f.4 (owner 2026-12-04): the wave-off from the patch: the right hand up and flapping out (x 100, z 20 ↔ 60 at 3 Hz), a head shake.</summary>
        public static void WaveOffPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.2f) * (1f - In(t, len - 0.25f, 0.25f));
            p.armR = Lerp(p.armR, new Vector3(100f, 0f, 40f + 20f * Mathf.Sin(t * 6f * Mathf.PI)), k); p.yaw += 8f * Mathf.Sin(t * 4f * Mathf.PI) * k; p.lean += 4f * k;
        }
        /// <summary>a.1: sitting down onto the bench (0.3 s, Back): the lift to the seat, a little squash on landing.</summary>
        public static void BenchSitDownPose(ref DollPose p, float t, float len)
        {
            float k = Easing.Apply(Ease.Back, Mathf.Clamp01(t / Mathf.Max(0.05f, len)));
            Seated(ref p); p.lift += Seat(HousePieceGeo.BenchTop) * Mathf.Min(1f, k); p.lean += 10f * (1f - k); p.squash -= 0.05f * Bump(t, len * 0.6f, len * 0.4f);
        }
        /// <summary>a.1: seated, the mug taken from the seat beside (arm x 40 down and out, the hit as it reaches the hand).</summary>
        public static void BenchTakeMugPose(ref DollPose p, float t, float len)
        {
            SitOn(ref p, HousePieceGeo.BenchTop);
            float k = Bump(t, 0f, len);
            p.armR = Lerp(new Vector3(30f, 0f, 12f), new Vector3(40f, 0f, 40f), k); p.lean += 12f * k; p.roll += 8f * k;
        }
        /// <summary>a.1: seated with a mug, sipping every 5.5 s, turned toward the neighbour on the right between sips.</summary>
        public static void BenchSipAPose(ref DollPose p, float t, float len) { SitOn(ref p, HousePieceGeo.BenchTop); SipChat(ref p, t, 1.2f, 5.5f, -25f); }
        /// <summary>a.1: seated with a mug, sipping every 4.6 s (out of step with A), turned toward the neighbour on the left between sips.</summary>
        public static void BenchSipBPose(ref DollPose p, float t, float len) { SitOn(ref p, HousePieceGeo.BenchTop); SipChat(ref p, t, 3.1f, 4.6f, 25f); }
        /// <summary>The clink (new: two arms to one point), seated: the mug raised toward the other (arm x 105, 0.3 s; toward &lt; 0: the
        /// neighbour on the doll's left, the right arm reaches across) → the hit at 0.35 s
        /// (they meet), held, then a sip together.</summary>
        static void Clink(ref DollPose p, float t, float len, float toward)
        {
            float up = In(t, 0f, 0.3f) * (1f - In(t, 0.75f, 0.2f));
            p.armR = Lerp(new Vector3(30f, 0f, 12f), new Vector3(105f, 0f, toward < 0f ? -30f : 25f), up); p.yaw += toward * In(t, 0f, 0.3f) * (1f - In(t, len - 0.3f, 0.3f));
            p.roll += 6f * Mathf.Sign(toward) * up;
            if (t >= 0.32f && t < 0.5f) p.hit = 1f;
            if (t >= 0.9f) Sip(ref p, t, 0.9f);
        }
        public static void BenchClinkLPose(ref DollPose p, float t, float len) { SitOn(ref p, HousePieceGeo.BenchTop); Clink(ref p, t, len, -35f); }
        public static void BenchClinkRPose(ref DollPose p, float t, float len) { SitOn(ref p, HousePieceGeo.BenchTop); Clink(ref p, t, len, 35f); }
        /// <summary>a.2: the parent hands the mug down to the kid on the bench end (B7.b: arm out x 70, turned 40 deg to them), and takes it back.</summary>
        public static void BenchHandDownPose(ref DollPose p, float t, float len)
        {
            SitOn(ref p, HousePieceGeo.BenchTop);
            float k = In(t, 0f, 0.35f) * (1f - In(t, 0.6f, 0.3f)) + In(t, len - 0.7f, 0.3f) * (1f - In(t, len - 0.3f, 0.3f));
            p.armR = Lerp(new Vector3(30f, 0f, 12f), new Vector3(70f, 0f, 45f), k); p.yaw -= 40f * In(t, 0f, 0.3f) * (1f - In(t, len - 0.25f, 0.25f)); p.lean += 6f * k;
        }
        /// <summary>a.2: the parent laughs at the kid's shudder (seated, 0.6 s: shoulders bobbing, leaning back).</summary>
        public static void BenchSitLaughPose(ref DollPose p, float t, float len)
        {
            SitOn(ref p, HousePieceGeo.BenchTop); float b = Bump(t, 0f, len);
            p.lean -= 10f * b; p.offset.y += 0.008f * Mathf.Abs(Mathf.Sin(t * 14f)) * b; p.yaw -= 25f * b;
        }
        /// <summary>a.2: a kid climbs onto the bench's end: two hops (+0.02, then the seat), 0.4 s, hands on the seat.</summary>
        public static void BenchKidClimbPose(ref DollPose p, float t, float len)
        {
            float u = Mathf.Clamp01(t / Mathf.Max(0.05f, len)), top = HousePieceGeo.BenchTop;
            float h = u < 0.5f ? 0.02f * Smooth(u * 2f) + 0.012f * Mathf.Sin(u * 2f * Mathf.PI) : Mathf.Lerp(0.02f, top, Smooth((u - 0.5f) * 2f)) + 0.012f * Mathf.Sin((u - 0.5f) * 2f * Mathf.PI);
            p.lift += h; p.lean += 20f * Bump(u, 0f, 1f); p.armL = new Vector3(60f, 0f, -10f); p.armR = new Vector3(60f, 0f, 10f);
            p.squash = Mathf.Lerp(1f, 0.82f, In(u, 0.75f, 0.25f));
        }
        /// <summary>a.2 (B54.k's swing): on the bench end, legs swinging (roll ±5 deg at 1.5 Hz, a 0.01 bob), looking up at the parent (turned 30 deg).</summary>
        public static void BenchKidSwingPose(ref DollPose p, float t, float len)
        {
            SitOn(ref p, HousePieceGeo.BenchTop);
            float w = Mathf.Sin(t * 1.5f * Mathf.PI * 2f);
            p.roll += 5f * w; p.offset.y += 0.01f * Mathf.Abs(w); p.yaw += 30f; p.lean -= 8f;
            p.armL = new Vector3(20f, 0f, -30f); p.armR = new Vector3(20f, 0f, 30f);
        }
        /// <summary>a.2: the kid takes the mug in both hands (x 100), one sip (x 140), then a big shudder (squash 0.9 ↔ 1 twice in 0.4 s), the mug held back up to the parent.</summary>
        public static void BenchKidSipPose(ref DollPose p, float t, float len)
        {
            SitOn(ref p, HousePieceGeo.BenchTop);
            float take = In(t, 0f, 0.35f) * (1f - In(t, len - 0.35f, 0.35f));
            float sip = In(t, 0.7f, 0.3f) * (1f - In(t, 1.2f, 0.25f));
            float x = Mathf.Lerp(20f, 95f, take) + 45f * sip;
            p.armL = new Vector3(x, 0f, -6f); p.armR = new Vector3(x, 0f, 6f); p.lean -= 10f * sip; p.yaw += 30f * (1f - take);
            float sh = Bump(t, 1.5f, 0.4f);
            p.squash *= 1f - 0.1f * Mathf.Abs(Mathf.Sin((t - 1.5f) / 0.4f * Mathf.PI * 2f)) * (sh > 0f ? 1f : 0f);
            p.roll += 7f * Mathf.Sin(t * 40f) * sh;
            if (t >= len - 0.55f) { float back = In(t, len - 0.55f, 0.25f); p.armR = Lerp(p.armR, new Vector3(110f, 0f, -20f), back); p.yaw += 30f * back; }
        }
        /// <summary>a.2: the hop down off the bench end (0.4 s): from the seat to the ground in a small arc, arms out.</summary>
        public static void BenchKidHopDownPose(ref DollPose p, float t, float len)
        {
            float k = Mathf.Clamp01(t / Mathf.Max(0.05f, len));
            p.lift += Mathf.Lerp(Seat(HousePieceGeo.BenchTop) - 0.02f, 0f, k) + 0.03f * Mathf.Sin(k * Mathf.PI);
            p.armL = new Vector3(60f, 0f, -60f); p.armR = new Vector3(60f, 0f, 60f); p.squash -= 0.12f * Bump(t, len * 0.8f, len * 0.2f);
        }
        /// <summary>a.1: up from the bench (0.5 s): a hand on the knee, the lift back to the ground, a lean forward.</summary>
        public static void BenchStandUpPose(ref DollPose p, float t, float len)
        {
            // still on the seat's height while the step takes them off its front edge (the first third), then down to the ground
            float k = In(t, len * 0.3f, len * 0.7f);
            p.offset.y = Mathf.Lerp(-0.03f, p.offset.y, k); p.lift += Seat(HousePieceGeo.BenchTop) * (1f - k); p.squash = Mathf.Lerp(0.78f, 1f, k); p.lean += 18f * Bump(t, 0f, len);
            p.armL = Lerp(new Vector3(40f, 0f, -6f), p.armL, k);
        }
        /// <summary>a.3: three mugs hugged to the chest while walking (arms x 60, a little lean back).</summary>
        public static void CarryArmsPose(ref DollPose p, float t, float len) { p.armL = new Vector3(62f, 0f, 22f); p.armR = new Vector3(62f, 0f, -22f); p.lean -= 4f; }
        /// <summary>a.3: three mugs set on the seat one by one: bent over the bench (lean 40, squash 0.9), the right hand down to the seat at 0.3, 0.7, 1.1 s (the hits).</summary>
        public static void SetMugsPose(ref DollPose p, float t, float len)
        {
            float b = In(t, 0f, 0.25f) * (1f - In(t, len - 0.25f, 0.25f));
            p.lean += 40f * b; p.squash = Mathf.Lerp(1f, 0.9f, b);
            p.armL = Lerp(p.armL, new Vector3(55f, 0f, 22f), b);
            float dip = 0f;
            for (int i = 0; i < 3; i++) { dip = Mathf.Max(dip, Bump(t, 0.12f + i * 0.4f, 0.36f)); if (t >= 0.26f + i * 0.4f && t < 0.36f + i * 0.4f) p.hit = 1f; }
            p.armR = Lerp(new Vector3(55f, 0f, -18f), new Vector3(12f, 0f, 14f), dip * b);
        }
        /// <summary>a.3: the seat wiped with a cloth (bent over, the arm side to side ±0.04 u: arm z ±25 at 2 passes a second, 1 s).</summary>
        public static void WipePose(ref DollPose p, float t, float len)
        {
            float b = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f));
            p.lean += 38f * b; p.squash = Mathf.Lerp(1f, 0.9f, b);
            p.armR = new Vector3(15f, 0f, 14f + 30f * Mathf.Sin(t * Mathf.PI * 2f * 2f) * b);
        }
        /// <summary>a.4: a mug picked up off the seat (bent, the arm down x 15 and back up to the arms, the hit as the hand reaches it).</summary>
        public static void PickMugPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.lean += 40f * b; p.squash = Mathf.Lerp(1f, 0.9f, b);
            p.armR = Lerp(new Vector3(62f, 0f, -22f), new Vector3(12f, 0f, 14f), b); p.armL = new Vector3(62f, 0f, 22f);
            if (t >= len * 0.45f && t < len * 0.6f) p.hit = 1f;
        }
        /// <summary>a.4: the forgotten drop tipped out of the last mug (the hand rolled out 60 deg, 0.6 s).</summary>
        public static void TipMugPose(ref DollPose p, float t, float len)
        {
            float k = Bump(t, 0f, len);
            p.armR = new Vector3(70f, 0f, 14f + 50f * k); p.armL = new Vector3(62f, 0f, 22f); p.lean += 6f * k;
        }

        // ---- a.5 the trestle out (B27's pair carry) ----
        /// <summary>a.5: the trestle carried between two (arms forward and down x 50, a lean back under the weight).</summary>
        public static void TrestleCarryPose(ref DollPose p, float t, float len) { p.armL = new Vector3(52f, 0f, -8f); p.armR = new Vector3(52f, 0f, 8f); p.lean -= 6f; }
        /// <summary>a.5: the trestle set down (both bend, the hit as its legs touch).</summary>
        public static void TrestleDownPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.lean += 30f * b; p.squash = Mathf.Lerp(1f, 0.88f, b); p.armL = Lerp(new Vector3(52f, 0f, -8f), new Vector3(20f, 0f, -8f), b); p.armR = Lerp(new Vector3(52f, 0f, 8f), new Vector3(20f, 0f, 8f), b);
            if (t >= len * 0.45f && t < len * 0.6f) p.hit = 1f;
        }

        // ---- b. the mead hall porch ----
        /// <summary>b.1: the broom knocked on a porch post twice (arm x 90 → 60, the hits as it meets the post).</summary>
        public static void BroomKnockPose(ref DollPose p, float t, float len)
        {
            float a = Bump(t, 0.05f, 0.35f), b = Bump(t, 0.5f, 0.35f);
            p.armR = new Vector3(Mathf.Lerp(60f, 95f, Mathf.Max(a, b)), 0f, 10f);
            p.armL = new Vector3(55f, 0f, -8f);
            if ((t >= 0.32f && t < 0.42f) || (t >= 0.77f && t < 0.87f)) p.hit = 1f;
        }
        /// <summary>b.2 (new: <c>PostLean</c>): a shoulder against a porch post (roll 12 toward it, lean −5), the near arm hanging (x 20), the mug
        /// hand at x 70; chatting toward the bench, a sip every 5 s. The post is on the doll's left.</summary>
        public static void PostLeanPose(ref DollPose p, float t, float len)
        {
            float k = Easing.Apply(Ease.Back, Mathf.Clamp01(t / 0.4f));
            p.roll -= 12f * k; p.lean -= 5f * k; p.offset.x -= 0.012f * k;
            p.armL = new Vector3(20f, 0f, -8f);
            SipChat(ref p, t, 2.2f, 5f, 20f, 70f);
        }
        /// <summary>b.2: <see cref="PostLeanPose"/> mirrored: the post on the doll's right, the mug in the left hand.</summary>
        public static void PostLeanRPose(ref DollPose p, float t, float len) { PostLeanPose(ref p, t, len); Mirror(ref p); }
        /// <summary>The pose mirrored left for right (arms swapped, roll, yaw and the side offset turned over).</summary>
        static void Mirror(ref DollPose p)
        {
            var l = p.armL; var r = p.armR;
            p.armL = new Vector3(r.x, -r.y, -r.z); p.armR = new Vector3(l.x, -l.y, -l.z);
            p.roll = -p.roll; p.yaw = -p.yaw; p.offset.x = -p.offset.x;
        }
        /// <summary>b.2: off the post (a push, roll back, 0.3 s Back).</summary>
        public static void PostPushOffPose(ref DollPose p, float t, float len)
        {
            float k = 1f - Easing.Apply(Ease.Back, Mathf.Clamp01(t / Mathf.Max(0.05f, len)));
            p.roll -= 12f * k; p.offset.x -= 0.012f * k; p.armL = new Vector3(20f + 40f * Bump(t, 0f, len), 0f, -30f * Bump(t, 0f, len)); p.armR = new Vector3(70f, 0f, 12f);
        }
        public static void PostPushOffRPose(ref DollPose p, float t, float len) { PostPushOffPose(ref p, t, len); Mirror(ref p); }
        /// <summary>b.3 (B54.d): pressed close under the porch, shoulders up (squash 0.95), arms in, looking out at the rain (a slow look round).</summary>
        public static void ShelterPose(ref DollPose p, float t, float len)
        {
            p.squash = 0.95f; p.armL = new Vector3(25f, 0f, 6f); p.armR = new Vector3(25f, 0f, -6f); p.yaw += 15f * Mathf.Sin(t * 0.7f); p.offset.y += 0.003f * Mathf.Abs(Mathf.Sin(t * 9f));
        }
        /// <summary>b.3 (B74): the budge for the third (a 0.04 u hop aside, 0.3 s), then the shelter again.</summary>
        public static void BudgePose(ref DollPose p, float t, float len) { p.offset.y += 0.02f * Bump(t, 0f, Mathf.Min(0.3f, len)); p.squash = 0.95f; p.armL = new Vector3(25f, 0f, 6f); p.armR = new Vector3(25f, 0f, -6f); }
        /// <summary>b.3: when the rain stops, a hand held out past the eave (arm x 90, 0.8 s), palm up.</summary>
        public static void HandOutPose(ref DollPose p, float t, float len) { float k = Bump(t, 0f, len); p.armR = Lerp(p.armR, new Vector3(90f, 0f, 8f), k); p.lean -= 6f * k; p.yaw -= 10f * k; }
        /// <summary>b.4: kids on the footing's lip (+0.034), legs swinging (a.2's swing), chins in hands (B54.u: arms x 120 to the face).</summary>
        public static void StepSitPose(ref DollPose p, float t, float len)
        {
            SitOn(ref p, HousePieceGeo.StepTop);
            float w = Mathf.Sin(t * 1.5f * Mathf.PI * 2f);
            p.roll += 5f * w; p.offset.y += 0.008f * Mathf.Abs(w); p.lean += 10f;
            p.armL = new Vector3(122f, 0f, 8f); p.armR = new Vector3(122f, 0f, -8f);
        }
        /// <summary>b.4: leaning aside (roll 15, 0.3 s) to let a grown-up through the door, and back. The door is on the kid's right (<see cref="StepAsideRPose"/>: left).</summary>
        public static void StepAsideLPose(ref DollPose p, float t, float len) { SitOn(ref p, HousePieceGeo.StepTop); float k = Bump(t, 0f, len); p.roll += 15f * k; p.offset.x -= 0.015f * k; p.armL = new Vector3(122f * (1f - k), 0f, 8f); p.armR = new Vector3(122f * (1f - k), 0f, -8f); }
        public static void StepAsideRPose(ref DollPose p, float t, float len) { SitOn(ref p, HousePieceGeo.StepTop); float k = Bump(t, 0f, len); p.roll -= 15f * k; p.offset.x += 0.015f * k; p.armL = new Vector3(122f * (1f - k), 0f, 8f); p.armR = new Vector3(122f * (1f - k), 0f, -8f); }
        /// <summary>b.4 / a.2: up off a low seat (0.4 s).</summary>
        public static void StepUpPose(ref DollPose p, float t, float len) { float k = In(t, 0f, len); p.lift += (Seat(HousePieceGeo.StepTop) - 0.03f) * (1f - k); p.squash = Mathf.Lerp(0.78f, 1f, k); p.lean += 14f * Bump(t, 0f, len); }
        /// <summary>b.4 / a.2: sitting down onto the step's lip (0.3 s).</summary>
        public static void StepSitDownPose(ref DollPose p, float t, float len) { float k = In(t, 0f, len); Seated(ref p); p.lift += Seat(HousePieceGeo.StepTop) * k; p.lean += 10f * (1f - k); }

        // ---- c. the ale stake ----
        /// <summary>c.1: on tiptoe under the bush, both arms up (x 170): the old bush unhooked (the hit at 0.45 of the part).</summary>
        public static void UnhookPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.3f) * (1f - In(t, len - 0.2f, 0.2f));
            p.offset.y += 0.02f * u; p.armL = Lerp(p.armL, new Vector3(168f, 0f, -6f), u); p.armR = Lerp(p.armR, new Vector3(168f, 0f, 6f), u); p.lean -= 4f * u;
            p.armR.x -= 12f * Bump(t, len * 0.45f, len * 0.3f); // a tug down
            if (t >= len * 0.45f && t < len * 0.6f) p.hit = 1f;
        }
        /// <summary>c.1: the fresh bush tied on (FiddleHandsPose at x 170, on tiptoe) → the hit at 1.2 s: it pops green.</summary>
        public static void TieBushPose(ref DollPose p, float t, float len)
        {
            float u = In(t, 0f, 0.3f) * (1f - In(t, len - 0.2f, 0.2f)), f = Mathf.Sin(t * 4f * Mathf.PI * 2f) * 10f * u * (t < 1.15f ? 1f : 0f);
            p.offset.y += 0.02f * u; p.armL = Lerp(p.armL, new Vector3(170f + f, 0f, -6f), u); p.armR = Lerp(p.armR, new Vector3(170f - f, 0f, 6f), u);
            if (t >= 1.2f && t < 1.35f) p.hit = 1f;
        }
        /// <summary>A bend to the ground and up (lean 45, squash 0.88, both hands down: the hit at the bottom), picking something up.</summary>
        public static void BendPickPose(ref DollPose p, float t, float len)
        {
            float b = Bump(t, 0f, len);
            p.lean += 45f * b; p.squash = Mathf.Lerp(1f, 0.88f, b); p.armL = Lerp(p.armL, new Vector3(10f, 0f, -8f), b); p.armR = Lerp(p.armR, new Vector3(10f, 0f, 8f), b);
        }
        /// <summary>c.1: stepped back, hands on hips, looking up at the new bush (1 s).</summary>
        public static void HipsLookUpPose(ref DollPose p, float t, float len) { HipsPose(ref p, t, len); p.lean -= 16f * In(t, 0f, 0.3f); }
        /// <summary>c.1: the old bush tossed in at the door (arm x 40 → 130, released at 0.3 s).</summary>
        public static void TossPose(ref DollPose p, float t, float len) { float k = In(t, 0f, 0.3f); p.armR = new Vector3(Mathf.Lerp(30f, 130f, k) - 30f * In(t, 0.35f, 0.3f), 0f, 10f); p.lean += 8f * Bump(t, 0.15f, 0.4f); }
        /// <summary>c.2: a passer-by stops and looks up at the bush (LookUp, 1 s), then nods (8 deg, 0.3 s).</summary>
        public static void LookUpNodPose(ref DollPose p, float t, float len) { p.lean -= 18f * In(t, 0f, 0.3f) * (1f - In(t, len - 0.45f, 0.2f)); p.lean += 8f * Bump(t, len - 0.35f, 0.3f); }
        /// <summary>c.3: a kid looks up at the bush (lean back 18, 0.6 s).</summary>
        public static void KidLookUpPose(ref DollPose p, float t, float len) { p.lean -= 18f * In(t, 0f, 0.25f) * (1f - In(t, len - 0.15f, 0.15f)); p.armR = new Vector3(40f * Bump(t, 0.2f, 0.4f), 0f, 14f); }
        /// <summary>A kid's jump for the bush: crouch (squash 0.8, 0.2 s), up (<paramref name="hop"/> u, one arm x 175, 0.35 s), the landing's squash.</summary>
        static void Jump(ref DollPose p, float t, float len, float hop, bool touch)
        {
            float crouch = Bump(t, 0f, 0.3f), air = Bump(t, 0.2f, 0.45f), land = Bump(t, 0.62f, 0.22f);
            p.squash = 1f - 0.2f * crouch - 0.15f * land; p.lift += hop * air;
            float reach = In(t, 0.15f, 0.15f) * (1f - In(t, 0.62f, 0.2f));
            p.armR = Lerp(new Vector3(30f, 0f, 14f), new Vector3(175f, 0f, 4f), reach); p.armL = new Vector3(30f + 40f * air, 0f, -40f * air);
            if (touch && t >= 0.4f && t < 0.5f) p.hit = 1f;
        }
        /// <summary>c.3: the first try misses by a hair (the hand stops just under the leaves).</summary>
        public static void JumpMissPose(ref DollPose p, float t, float len) => Jump(ref p, t, len, 0.06f, false);
        /// <summary>c.3: the second try (a bigger hop) → the hit: the bush bobs.</summary>
        public static void JumpTouchPose(ref DollPose p, float t, float len) => Jump(ref p, t, len, 0.12f, true);
        /// <summary>c.3 (set C's lower bush): one ordinary jump touches it.</summary>
        public static void JumpTouchLowPose(ref DollPose p, float t, float len) => Jump(ref p, t, len, 0.06f, true);
        /// <summary>c.3 (B82's HelpUp): a grown-up lifts a kid under the arms (arms x 95 → 140 and back, 2 s).</summary>
        public static void LiftKidPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0.2f, 0.5f) * (1f - In(t, len - 0.6f, 0.5f));
            p.armL = new Vector3(Mathf.Lerp(70f, 140f, k), 0f, -4f); p.armR = new Vector3(Mathf.Lerp(70f, 140f, k), 0f, 4f); p.lean += 14f * Bump(t, 0f, 0.5f) - 6f * k; p.squash -= 0.06f * Bump(t, 0f, 0.4f);
        }
        /// <summary>c.3: the lifted kid rises (0.12 u) with one arm up (x 175) and touches the bush at the top (the hit).</summary>
        public static void LiftedKidPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0.2f, 0.5f) * (1f - In(t, len - 0.6f, 0.5f));
            p.lift += 0.12f * k; p.armR = Lerp(new Vector3(30f, 0f, 14f), new Vector3(175f, 0f, 4f), In(t, 0.5f, 0.3f) * (1f - In(t, len - 0.6f, 0.3f))); p.armL = new Vector3(20f, 0f, -50f * k);
            if (t >= 0.95f && t < 1.1f) p.hit = 1f;
        }

        // ---- d. barrels ----
        /// <summary>d.1/d.2: rolling a barrel along the ground (lean 25, both arms down to it x 70), walking.</summary>
        public static void RollPose(ref DollPose p, float t, float len) { p.lean += 25f; p.armL = new Vector3(70f, 0f, 14f); p.armR = new Vector3(70f, 0f, -14f); p.squash = 0.96f; }
        /// <summary>d.1: the rolling barrel stopped with a hand flat on it (arm out to x 85, a little more lean, 0.4 s: the hit once it is still).</summary>
        public static void StopBarrelPose(ref DollPose p, float t, float len)
        {
            RollPose(ref p, t, len); float k = Bump(t, 0f, len);
            p.armR = new Vector3(Mathf.Lerp(70f, 85f, k), 0f, 4f); p.lean += 8f * k;
            if (t >= 0.22f && t < 0.32f) p.hit = 1f;
        }
        /// <summary>d.1 (new: the tip upright): both arms x 90 → 40 under it, lean 30 → 10, the barrel turns 90 deg over 0.5 s (the hit as it lands on end).</summary>
        public static void TipUprightPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0.1f, 0.5f);
            p.lean += Mathf.Lerp(32f, 8f, k); p.squash = Mathf.Lerp(0.9f, 1f, k);
            p.armL = Lerp(new Vector3(40f, 0f, 14f), new Vector3(95f, 0f, 14f), k); p.armR = Lerp(new Vector3(40f, 0f, -14f), new Vector3(95f, 0f, -14f), k);
            if (t >= 0.6f && t < 0.72f) p.hit = 1f;
        }
        /// <summary>d.2: tipped onto its side (the reverse of the tip upright: arms x 95 → 40, lean 10 → 32).</summary>
        public static void TipDownPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0.1f, 0.5f);
            p.lean += Mathf.Lerp(8f, 32f, k); p.armL = Lerp(new Vector3(95f, 0f, 14f), new Vector3(60f, 0f, 14f), k); p.armR = Lerp(new Vector3(95f, 0f, -14f), new Vector3(60f, 0f, -14f), k);
        }
        /// <summary>d.1: two pats on the barrel's top (arm x 60, 0.25 s each: the hits).</summary>
        public static void PatTopPose(ref DollPose p, float t, float len)
        {
            float a = Bump(t, 0f, 0.25f), b = Bump(t, 0.3f, 0.25f);
            p.armR = new Vector3(Mathf.Lerp(80f, 48f, Mathf.Max(a, b)), 0f, 6f); p.lean += 22f;
            if ((t >= 0.1f && t < 0.18f) || (t >= 0.4f && t < 0.48f)) p.hit = 1f;
        }
        /// <summary>d.4: the mug set on the stack's top (arm x 75, the hit as it touches).</summary>
        public static void SetOnPose(ref DollPose p, float t, float len) { float k = Bump(t, 0f, len); p.armR = Lerp(new Vector3(30f, 0f, 12f), new Vector3(78f, 0f, 30f), k); p.lean += 10f * k; if (t >= len * 0.45f && t < len * 0.6f) p.hit = 1f; }
        /// <summary>d.4: the mug taken back off the stack, seated on the barrel (arm x 75 out to the side).</summary>
        public static void BarrelTakeBackPose(ref DollPose p, float t, float len) { SitOn(ref p, HousePieceGeo.BarrelH); float k = Bump(t, 0f, len); p.armR = Lerp(new Vector3(30f, 0f, 12f), new Vector3(60f, 0f, 70f), k); p.roll += 10f * k; }
        /// <summary>d.4: up onto a standing barrel (+0.06, both hands on its rim, 0.4 s, a squash as the seat lands).</summary>
        public static void BarrelHopUpPose(ref DollPose p, float t, float len)
        {
            float k = Easing.Apply(Ease.Back, Mathf.Clamp01(t / Mathf.Max(0.05f, len)));
            float lift = Seat(HousePieceGeo.BarrelH);
            p.lift += Mathf.Lerp(0f, lift - 0.03f, Mathf.Min(1f, k)) + 0.02f * Mathf.Sin(Mathf.Clamp01(t / len) * Mathf.PI);
            p.armL = new Vector3(30f, 0f, 20f); p.armR = new Vector3(30f, 0f, -20f); p.squash = Mathf.Lerp(1f, 0.82f, Mathf.Min(1f, k)) - 0.06f * Bump(t, len * 0.7f, len * 0.3f);
        }
        /// <summary>d.4: perched on the barrel with the mug, sipping as a.1 (every 5 s); now and then the heels drum (a 0.01 bob twice at 4 Hz).</summary>
        public static void BarrelSipPose(ref DollPose p, float t, float len)
        {
            SitOn(ref p, HousePieceGeo.BarrelH); SipChat(ref p, t, 1.5f, 5f, 15f);
            float c = Mathf.Repeat(t - 3.6f, 5f); if (t >= 3.6f && c < 0.5f) p.offset.y += 0.01f * Mathf.Abs(Mathf.Sin(c * 4f * Mathf.PI * 2f));
        }
        /// <summary>d.4: down off the barrel (0.4 s, a squash on landing).</summary>
        public static void BarrelHopDownPose(ref DollPose p, float t, float len)
        {
            float k = Mathf.Clamp01(t / Mathf.Max(0.05f, len));
            p.lift += Mathf.Lerp(Seat(HousePieceGeo.BarrelH) - 0.03f, 0f, k) + 0.02f * Mathf.Sin(k * Mathf.PI); p.squash -= 0.12f * Bump(t, len * 0.75f, len * 0.25f);
            p.armL = new Vector3(50f, 0f, -40f); p.armR = new Vector3(50f, 0f, 40f);
        }
        /// <summary>d.3: the spigot set to the barrel (crouched, FiddleHandsPose low, 0.8 s).</summary>
        public static void SpigotSetPose(ref DollPose p, float t, float len) { KneelPose(ref p, t, len); float u = In(t, 0f, 0.2f), f = Mathf.Sin(t * 4f * Mathf.PI * 2f) * 10f * u; p.armL = new Vector3(55f + f, 0f, 10f); p.armR = new Vector3(55f - f, 0f, -10f); }
        /// <summary>d.3: two mallet strikes on the spigot, kneeling (owner 2026-12-04: head first, the contact at the low end of the swing), 0.6 s each.</summary>
        public static void SpigotTapPose(ref DollPose p, float t, float len) { KneelPose(ref p, 1f, len); Tap(ref p, t, 0.6f, 105f, 150f); p.armL = new Vector3(60f, 0f, -12f); }
        /// <summary>d.3: the first mug drawn at the spigot (bent low, arm x 30, 1 s).</summary>
        public static void DrawMugPose(ref DollPose p, float t, float len) { KneelPose(ref p, 1f, len); p.armR = new Vector3(48f, 0f, 8f); p.armL = new Vector3(48f, 0f, -8f); }
        /// <summary>d.3 (B7.b): the mug held out to the first one in (arm x 80, across the body toward their right hand), and let go.</summary>
        public static void HoldOutPose(ref DollPose p, float t, float len) { float k = In(t, 0f, 0.3f) * (1f - In(t, len - 0.3f, 0.3f)); p.armR = Lerp(new Vector3(30f, 0f, 12f), new Vector3(82f, 0f, -30f), k); p.lean += 8f * k; } // across, to the taker's right hand
        /// <summary>d.3 (B7.b): the mug taken (arm x 80 reaching, back to x 30), then a sip (B9.a) and a nod.</summary>
        public static void TakeSipNodPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f) * (1f - In(t, 0.6f, 0.3f));
            p.armR = Lerp(new Vector3(20f, 0f, 12f), new Vector3(82f, 0f, -30f), k); // across the body: to the giver's right hand, face to face
            if (t >= 1f) Sip(ref p, t, 1f);
            p.lean += 10f * Bump(t, 2.5f, 0.35f);
        }
        /// <summary>d.3: those watching clap once (both hands meet at x 85, 0.6 s).</summary>
        public static void ClapOncePose(ref DollPose p, float t, float len)
        {
            float meet = Bump(t, 0f, Mathf.Min(0.6f, len));
            p.armL = new Vector3(80f, 0f, Mathf.Lerp(-35f, 4f, meet)); p.armR = new Vector3(80f, 0f, Mathf.Lerp(35f, -4f, meet)); p.offset.y += 0.006f * meet;
        }
        /// <summary>d.5: crouched behind the barrels (squash 0.6), a peek round the gable side (lean 20 sideways, 0.5 s) at 1.2 s, ducking back.</summary>
        public static void HideCrouchPose(ref DollPose p, float t, float len)
        {
            p.squash = 0.62f; p.offset.y -= 0.01f; p.armL = new Vector3(40f, 0f, 20f); p.armR = new Vector3(40f, 0f, -20f);
            float peek = Bump(t, 1.2f, 0.7f); p.roll += 22f * peek; p.offset.x += 0.03f * peek;
        }
        /// <summary>d.5: found: pops up (hop 0.04, arms up x 160), laughing.</summary>
        public static void FoundPopPose(ref DollPose p, float t, float len)
        {
            float h = Bump(t, 0f, 0.4f); p.offset.y += 0.04f * h; p.squash = Mathf.Lerp(0.62f, 1f, In(t, 0f, 0.15f));
            p.armL = new Vector3(160f, 0f, -20f); p.armR = new Vector3(160f, 0f, 20f); p.offset.y += 0.008f * Mathf.Abs(Mathf.Sin(t * 12f)) * In(t, 0.4f, 0.1f);
        }
        /// <summary>d.5: the seeker counting, eyes covered (arms x 140 to the face).</summary>
        public static void CountEyesPose(ref DollPose p, float t, float len) { p.armL = new Vector3(140f, 0f, 10f); p.armR = new Vector3(140f, 0f, -10f); p.lean += 6f + 3f * Mathf.Sin(t * 3f); }

        // ---- e. the home woodpile ----
        /// <summary>e.1: three logs lifted off the pile one by one into the arms (bent, lean 35, squash 0.9; the right arm x 30 down to the pile and back to 80, 0.35 s apart: the hits).</summary>
        public static void LogsUpPose(ref DollPose p, float t, float len)
        {
            float b = In(t, 0f, 0.2f) * (1f - In(t, len - 0.2f, 0.2f));
            p.lean += 35f * b; p.squash = Mathf.Lerp(1f, 0.9f, b);
            float dip = 0f;
            for (int i = 0; i < 3; i++) { dip = Mathf.Max(dip, Bump(t, 0.15f + i * 0.35f, 0.32f)); if (t >= 0.27f + i * 0.35f && t < 0.35f + i * 0.35f) p.hit = 1f; }
            p.armL = Lerp(p.armL, new Vector3(80f, 0f, 22f), In(t, 0.4f, 0.3f));
            p.armR = Lerp(new Vector3(80f, 0f, -22f), new Vector3(18f, 0f, 10f), dip * b);
        }
        /// <summary>e.1: straightening up under the armful with a small stagger back (0.3 s).</summary>
        public static void StaggerPose(ref DollPose p, float t, float len) { CarryArmsHighPose(ref p, t, len); p.lean -= 10f * Bump(t, 0f, len); p.roll += 5f * Mathf.Sin(t * 20f) * Bump(t, 0f, len); }
        /// <summary>e.1/e.2: an armful of logs hugged high (arms x 80), walking.</summary>
        public static void CarryArmsHighPose(ref DollPose p, float t, float len) { p.armL = new Vector3(80f, 0f, 24f); p.armR = new Vector3(80f, 0f, -24f); p.lean -= 6f; }
        /// <summary>e.2: a log laid on the pile (arm x 60, a push 0.04 u: the hit; 0.5 s each).</summary>
        public static void LayLogPose(ref DollPose p, float t, float len)
        {
            float k = Bump(t, 0f, len);
            p.lean += 25f * k; p.armR = Lerp(new Vector3(80f, 0f, -24f), new Vector3(60f, 0f, 6f), k); p.armL = Lerp(new Vector3(80f, 0f, 24f), new Vector3(60f, 0f, -6f), k); p.offset.z -= 0.02f * Bump(t, len * 0.4f, len * 0.3f);
            if (t >= len * 0.5f && t < len * 0.62f) p.hit = 1f;
        }
        /// <summary>e.2: the pile's end squared with two pats (arms x 50, 0.25 s each).</summary>
        public static void PatEndsPose(ref DollPose p, float t, float len)
        {
            float a = Bump(t, 0f, 0.25f), b = Bump(t, 0.3f, 0.25f); float x = Mathf.Lerp(70f, 48f, Mathf.Max(a, b));
            p.armL = new Vector3(x, 0f, -4f); p.armR = new Vector3(x, 0f, 4f); p.lean += 20f;
            if ((t >= 0.1f && t < 0.18f) || (t >= 0.4f && t < 0.48f)) p.hit = 1f;
        }
        /// <summary>e.3 (B57.i): sitting on the pile's top, whittling a twig (arm x 60 ↔ 50 at 2 Hz).</summary>
        public static void PileWhittlePose(ref DollPose p, float t, float len)
        {
            SitOn(ref p, HousePieceGeo.PileTop); p.lean += 12f;
            p.armL = new Vector3(55f, 0f, 14f); p.armR = new Vector3(55f + 8f * Mathf.Sin(t * 2f * Mathf.PI * 2f), 0f, -14f);
        }
        /// <summary>e.3: sitting on the pile's top, chatting toward the door (a slow look, the talk bob).</summary>
        public static void PileSitChatPose(ref DollPose p, float t, float len) { SitOn(ref p, HousePieceGeo.PileTop); p.yaw += 25f + 8f * Mathf.Sin(t * 0.8f); p.offset.y += 0.004f * Mathf.Abs(Mathf.Sin(t * 5f)); p.armR = new Vector3(45f + 20f * Mathf.Abs(Mathf.Sin(t * 2.6f)), 0f, 12f); }
        /// <summary>e.3 / e.4: down off the pile (0.4 s).</summary>
        public static void PileDownPose(ref DollPose p, float t, float len) { float k = Mathf.Clamp01(t / Mathf.Max(0.05f, len)); p.lift += Mathf.Lerp(Seat(HousePieceGeo.PileTop) - 0.03f, 0f, k); p.squash = Mathf.Lerp(0.8f, 1f, k); p.lean += 12f * Bump(t, 0f, len); }
        /// <summary>e.3: sitting down onto the pile's top (0.4 s).</summary>
        public static void PileSitDownPose(ref DollPose p, float t, float len) { float k = In(t, 0f, len); Seated(ref p); p.lift += Seat(HousePieceGeo.PileTop) * k; p.lean += 12f * (1f - k); }
        /// <summary>e.4 (owner 2026-12-07 round 3: the kid sits on the low logs, never on top): the kid, turned away from the wall, backs up onto
        /// the outer low log (<see cref="HousePieceGeo.PileLow"/>) in one hop (0.45 s, a.2's climb onto the bench end, hands back on the logs),
        /// settling into the sit and its forward hunch (<see cref="PileHunch"/>) as it lands.</summary>
        public static void PileSitUpPose(ref DollPose p, float t, float len)
        {
            float u = Mathf.Clamp01(t / Mathf.Max(0.05f, len)), k = Smooth(u);
            p.offset.y -= 0.03f * k; p.squash = Mathf.Lerp(1f, 0.78f, k); // into Seated
            p.lift += Seat(HousePieceGeo.PileLow) * k + 0.012f * Mathf.Sin(u * Mathf.PI);
            p.lean += PileHunch * k; p.armL = new Vector3(-25f, 0f, -20f); p.armR = new Vector3(-25f, 0f, 20f);
        }
        /// <summary>e.4: on the outer low log, legs swinging (a.2's swing: roll ±5 deg at 1.5 Hz, alternating, a small bob), chin in hands
        /// (b.4's porch kids, arms x 120) over a forward hunch, and a slow small look round (yaw ±15).</summary>
        public static void PileSwingPose(ref DollPose p, float t, float len)
        {
            SitOn(ref p, HousePieceGeo.PileLow);
            float w = Mathf.Sin(t * 1.5f * Mathf.PI * 2f);
            p.roll += 5f * w; p.offset.y += 0.004f * Mathf.Abs(w); p.lean += PileHunch; p.yaw += 15f * Mathf.Sin(t * 0.9f);
            float c = In(t, 0f, 0.35f); // the hands come up from the logs to the chin
            p.armL = Lerp(new Vector3(-25f, 0f, -20f), new Vector3(120f, 0f, 8f), c); p.armR = Lerp(new Vector3(-25f, 0f, 20f), new Vector3(120f, 0f, -8f), c);
        }
        /// <summary>e.4: sitting on the low logs the kid leans forward this far (elbows to the knees, chin in hands): owner 2026-12-07 round 3,
        /// the hut's eave comes down to a sitting kid's head height right over the pile, so the head stays out past it.</summary>
        public const float PileHunch = 32f;
        /// <summary>e.4: the hop down off the low log, forward and away from the wall (0.4 s): out of the hunch, a small arc (0.012 u), arms
        /// forward, the squash on landing.</summary>
        public static void PileHopDownPose(ref DollPose p, float t, float len)
        {
            float u = Mathf.Clamp01(t / Mathf.Max(0.05f, len)), k = Smooth(u);
            p.offset.y -= 0.03f * (1f - k); p.squash = Mathf.Lerp(0.78f, 1f, k);
            p.lift += Seat(HousePieceGeo.PileLow) * (1f - k) + 0.012f * Mathf.Sin(u * Mathf.PI);
            p.lean += PileHunch * (1f - k);
            float a = Smooth(Mathf.Clamp01(u * 2.5f)); // the hands down from the chin, forward
            p.armL = Lerp(new Vector3(120f, 0f, 8f), new Vector3(60f, 0f, -30f), a); p.armR = Lerp(new Vector3(120f, 0f, -8f), new Vector3(60f, 0f, 30f), a);
            p.squash -= 0.15f * Bump(t, len * 0.8f, len * 0.2f);
        }
        /// <summary>e.4: the landing's squash and the look back.</summary>
        public static void LandPose(ref DollPose p, float t, float len) { p.squash -= 0.15f * Bump(t, 0f, Mathf.Min(0.3f, len)); }
        /// <summary>e.4: a look at the door (turned 40 deg, 0.5 s), "did anyone see?".</summary>
        public static void GlanceDoorPose(ref DollPose p, float t, float len) { p.yaw += 40f * Bump(t, 0f, len); p.squash -= 0.04f * Bump(t, 0f, len); }
        /// <summary>e.4 (B54.c at kid scale): the log pushed back onto the pile (crouched, arms x 60, a push: the hit).</summary>
        public static void PushLogPose(ref DollPose p, float t, float len)
        {
            CrouchPose(ref p, t, len); float k = Bump(t, 0.1f, len - 0.1f);
            p.armL = new Vector3(Mathf.Lerp(30f, 70f, k), 0f, -6f); p.armR = new Vector3(Mathf.Lerp(30f, 70f, k), 0f, 6f); p.lean += 10f * k;
            if (t >= len * 0.55f && t < len * 0.7f) p.hit = 1f;
        }

        // ---- f. the hurdle ----
        /// <summary>f.1 (B58.j): kneeling, both hands on the leaning stake, pushed straight (lean 20, the hit as it comes upright).</summary>
        public static void PushStakePose(ref DollPose p, float t, float len)
        {
            KneelPose(ref p, 1f, len);
            float push = In(t, 0.1f, 0.6f) * (1f - In(t, 0.85f, 0.35f));
            p.lean += 6f * push - 14f; p.armL = new Vector3(Mathf.Lerp(115f, 128f, push), 0f, 16f); p.armR = new Vector3(Mathf.Lerp(115f, 128f, push), 0f, -16f); // both hands on the stake's top, before the chest
            if (t >= 0.7f && t < 0.82f) p.hit = 1f;
        }
        /// <summary>f.1: three mallet taps on the stake, kneeling (head first, the contact at the low end of the swing), 0.5 s each.</summary>
        public static void StakeTapPose(ref DollPose p, float t, float len) { KneelPose(ref p, 1f, len); Tap(ref p, t, 0.5f, 132f, 165f); p.armL = new Vector3(70f, 0f, -12f); }
        /// <summary>f.1: up off the knees with a nod (0.8 s).</summary>
        public static void KneelUpNodPose(ref DollPose p, float t, float len) { KneelPose(ref p, 1f - In(t, 0f, len), len); NodPose(ref p, Mathf.Max(0f, t - 0.4f), len); }
        /// <summary>f.1/f.2: down onto the knees (0.4 s).</summary>
        public static void KneelDownPose(ref DollPose p, float t, float len) => KneelPose(ref p, t, len);
        /// <summary>f.1: the knee shuffle back a mallet's length, mallet taken up (0.4 s).</summary>
        public static void KneelShufflePose(ref DollPose p, float t, float len) { KneelPose(ref p, 1f, len); p.lean -= 8f * Bump(t, 0f, len); }
        /// <summary>f.3 (B58.k's lean): hands on the hurdle's top (arms x 30, lean 15), chatting over it in turns (A talks first).</summary>
        public static void HurdleLeanAPose(ref DollPose p, float t, float len) => HurdleLean(ref p, t, 0f);
        public static void HurdleLeanBPose(ref DollPose p, float t, float len) => HurdleLean(ref p, t, 2.2f);
        static void HurdleLean(ref DollPose p, float t, float shift)
        {
            float k = In(t, 0f, 0.4f);
            p.lean += 15f * k; p.armL = Lerp(p.armL, new Vector3(32f, 0f, -6f), k); p.armR = Lerp(p.armR, new Vector3(32f, 0f, 6f), k);
            float phase = Mathf.Repeat(t + shift, 4.4f);
            if (phase < 2.2f) { p.offset.y += 0.005f * Mathf.Abs(Mathf.Sin(phase * 6f)) * k; p.armR = Lerp(p.armR, new Vector3(55f + 15f * Mathf.Abs(Mathf.Sin(phase * 3f)), 0f, 12f), Bump(phase, 0.3f, 1.6f) * k); }
            else p.lean += 6f * Bump(phase, 2.8f, 0.5f);
        }
        /// <summary>f.3: the shared laugh to end (both lean back 10, shoulders bobbing, 1 s).</summary>
        public static void HurdleLaughPose(ref DollPose p, float t, float len)
        {
            float k = Bump(t, 0f, len); p.lean += 15f * (1f - In(t, 0f, 0.3f)) - 10f * k; p.offset.y += 0.009f * Mathf.Abs(Mathf.Sin(t * 14f)) * k;
            p.armL = new Vector3(32f * (1f - k), 0f, -6f - 30f * k); p.armR = new Vector3(32f * (1f - k), 0f, 6f + 30f * k);
        }
        /// <summary>f.4 (new: the hop over a hurdle): running at it, hands on the top (arms x 40), over (hop 0.08, lean 30, roll 15), 0.45 s.</summary>
        public static void HurdleHopPose(ref DollPose p, float t, float len)
        {
            float k = Mathf.Clamp01(t / Mathf.Max(0.05f, len));
            p.lift += 0.085f * Mathf.Sin(k * Mathf.PI); p.lean += 30f * Mathf.Sin(k * Mathf.PI); p.roll += 15f * Mathf.Sin(k * Mathf.PI);
            float hands = Bump(k, 0.15f, 0.55f); p.armL = new Vector3(Mathf.Lerp(60f, 40f, hands), 0f, -10f); p.armR = new Vector3(Mathf.Lerp(60f, 40f, hands), 0f, 10f);
            if (k >= 0.35f && k < 0.5f) p.hit = 1f; // the hands on the top
        }
        /// <summary>f.4: the clipped top: a guilty look back (yaw 150, 0.4 s in, held, back).</summary>
        public static void LookBackPose(ref DollPose p, float t, float len) { float k = In(t, 0f, 0.35f) * (1f - In(t, len - 0.3f, 0.3f)); p.yaw += 150f * k; p.squash -= 0.06f * k; p.armR = new Vector3(60f * k, 0f, 14f); }
        /// <summary>f.4: a kid climbs onto the hurdle's top (0.6 s, hands then a knee).</summary>
        public static void HurdleClimbPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, len); Seated(ref p); p.lift += Seat(HousePieceGeo.HurdleTop) * k; p.squash = Mathf.Lerp(1f, 0.78f, k);
            p.armL = new Vector3(110f * (1f - k), 0f, -12f); p.armR = new Vector3(110f * (1f - k), 0f, 12f); p.lean += 12f * Bump(t, 0f, len);
        }
        /// <summary>f.4 (B58.k's sit): on the hurdle's top, legs swinging, hands on the top beside.</summary>
        public static void HurdleSitPose(ref DollPose p, float t, float len)
        {
            SitOn(ref p, HousePieceGeo.HurdleTop); float w = Mathf.Sin(t * 1.5f * Mathf.PI * 2f);
            p.roll += 5f * w; p.offset.y += 0.008f * Mathf.Abs(w); p.armL = new Vector3(10f, 0f, -35f); p.armR = new Vector3(10f, 0f, 35f);
        }
        /// <summary>f.4: sliding off the top (0.5 s).</summary>
        public static void HurdleSlideOffPose(ref DollPose p, float t, float len)
        {
            float k = Mathf.Clamp01(t / Mathf.Max(0.05f, len)); p.lift += Mathf.Lerp(Seat(HousePieceGeo.HurdleTop) - 0.03f, 0f, Smooth(k)); p.squash = Mathf.Lerp(0.8f, 1f, k);
            p.armL = new Vector3(20f, 0f, -40f); p.armR = new Vector3(20f, 0f, 40f); p.squash -= 0.1f * Bump(t, len * 0.8f, len * 0.2f);
        }
        /// <summary>f.2: the old panel pulled out (lean 30, arms x 60, a pull back 0.6 s: the hit as it comes free).</summary>
        public static void PanelPullPose(ref DollPose p, float t, float len) { float k = Bump(t, 0f, len); p.lean += 30f * k - 10f * Bump(t, len * 0.5f, len * 0.4f); p.armL = new Vector3(60f, 0f, -8f); p.armR = new Vector3(60f, 0f, 8f); if (t >= len * 0.5f && t < len * 0.62f) p.hit = 1f; }
        /// <summary>f.2: the fresh panel leant in (arms x 90, set down: the hit, a squash).</summary>
        public static void PanelSetPose(ref DollPose p, float t, float len) { float k = Bump(t, 0f, len); p.armL = new Vector3(90f - 40f * k, 0f, -8f); p.armR = new Vector3(90f - 40f * k, 0f, 8f); p.lean += 20f * k; p.squash -= 0.06f * Bump(t, len * 0.5f, len * 0.3f); if (t >= len * 0.55f && t < len * 0.68f) p.hit = 1f; }
        /// <summary>f.2: the panel carried on the back (bent forward a little, hands up at the shoulders).</summary>
        public static void PanelBackPose(ref DollPose p, float t, float len) { p.lean += 12f; p.armL = new Vector3(150f, 0f, -20f); p.armR = new Vector3(150f, 0f, 20f); }

        // ---- g. the inn's gallery (every pose up there carries the floor's lift) ----
        /// <summary>g.0: out of the gallery door (the doll steps 0.05 u out onto the floor, Back 0.3 s).</summary>
        public static void GalleryStepOutPose(ref DollPose p, float t, float len) { p.lift += G; p.squash -= 0.05f * Bump(t, len * 0.6f, len * 0.4f); }
        /// <summary>g.0: walking along the gallery floor.</summary>
        public static void GalleryWalkPose(ref DollPose p, float t, float len) { p.lift += G; }
        /// <summary>g.2 (B58.h's rail lean): hands on the rail (arms x 25, lean 10), looking down at the street, a sip every 6 s (A) / 5 s (B), chatting between.</summary>
        public static void GalleryLeanAPose(ref DollPose p, float t, float len) => GalleryLean(ref p, t, 2.1f, 6f, -20f);
        public static void GalleryLeanBPose(ref DollPose p, float t, float len) => GalleryLean(ref p, t, 4.4f, 5f, 20f);
        static void GalleryLean(ref DollPose p, float t, float first, float every, float turn)
        {
            p.lift += G; float k = In(t, 0f, 0.4f);
            p.lean += 12f * k; p.armL = Lerp(p.armL, new Vector3(28f, 0f, -4f), k);
            SipChat(ref p, t, first, every, turn * k, 28f);
        }
        /// <summary>g.3: the leaner waves down to a friend (arm x 150 waving, leaning over a little, 1 s), then raises the mug (arm x 120, held 0.4 s: the toast at a distance), then laughs.</summary>
        public static void GalleryWaveToastPose(ref DollPose p, float t, float len)
        {
            p.lift += G; p.lean += 14f; p.armL = new Vector3(28f, 0f, -4f);
            float wave = In(t, 0f, 0.2f) * (1f - In(t, 1.0f, 0.2f));
            p.armR = Lerp(new Vector3(28f, 0f, 12f), new Vector3(150f, 0f, 14f + 18f * Mathf.Sin(t * 14f)), wave);
            float toast = In(t, 1.2f, 0.25f) * (1f - In(t, 2.05f, 0.25f));
            if (toast > 0f) p.armR = Lerp(p.armR, new Vector3(122f, 0f, 10f), toast);
            float laugh = Bump(t, 2.3f, Mathf.Max(0.6f, len - 2.3f)); p.offset.y += 0.008f * Mathf.Abs(Mathf.Sin(t * 14f)) * laugh; p.lean -= 18f * laugh;
        }
        /// <summary>g.3: the friend below looks up (0.8 s), waves (1 s), then raises an empty hand as if holding a mug (arm x 120, held 0.4 s), then laughs.</summary>
        public static void StreetWaveToastPose(ref DollPose p, float t, float len)
        {
            float look = In(t, 0f, 0.3f); p.lean -= 18f * look;
            float wave = In(t, 0.8f, 0.2f) * (1f - In(t, 1.8f, 0.2f));
            p.armR = Lerp(p.armR, new Vector3(0f, 0f, 155f + 20f * Mathf.Sin(t * 14f)), wave);
            float toast = In(t, 2.0f, 0.25f) * (1f - In(t, 2.85f, 0.25f));
            if (toast > 0f) p.armR = Lerp(p.armR, new Vector3(122f, 0f, 10f), toast);
            float laugh = Bump(t, 3.1f, Mathf.Max(0.6f, len - 3.1f)); p.offset.y += 0.01f * Mathf.Abs(Mathf.Sin(t * 14f)) * laugh;
        }
        /// <summary>g.0: back in at the gallery door (a step back to it, the lift kept).</summary>
        public static void GalleryStepInPose(ref DollPose p, float t, float len) { p.lift += G; }
        /// <summary>g.1: a cloth shaken out over the rail (both arms x 100 ↔ 60, 3 shakes at 3 Hz).</summary>
        public static void ShakeClothPose(ref DollPose p, float t, float len) { p.lift += G; float w = Mathf.Sin(t * 3f * Mathf.PI * 2f) * (t < 1f ? 1f : 0f); p.armL = new Vector3(80f + 20f * w, 0f, -6f); p.armR = new Vector3(80f + 20f * w, 0f, 6f); p.lean += 10f; }
        /// <summary>g.1: the cloth draped over the rail (arms x 90 → 40: the hit as it lands).</summary>
        public static void DrapePose(ref DollPose p, float t, float len) { p.lift += G; float k = In(t, 0f, len); p.armL = new Vector3(Mathf.Lerp(95f, 40f, k), 0f, -6f); p.armR = new Vector3(Mathf.Lerp(95f, 40f, k), 0f, 6f); p.lean += 14f * Bump(t, 0f, len); if (t >= len * 0.55f && t < len * 0.7f) p.hit = 1f; }
        /// <summary>g.4: a kid sat on the gallery floor behind the rail, face between the balusters (Peek: forward 0.02), waving small at people below.</summary>
        public static void GalleryKidPose(ref DollPose p, float t, float len)
        {
            Seated(ref p); p.lift += G + 0.03f; p.offset.z -= 0.02f; p.lean += 10f;
            float w = Bump(Mathf.Repeat(t, 3f), 0.8f, 1.2f); p.armR = Lerp(new Vector3(40f, 0f, 10f), new Vector3(0f, 0f, 115f + 15f * Mathf.Sin(t * 10f)), w);
        }
        /// <summary>g.4: the parent beckons (arm x 70, a curl 0.3 s, twice).</summary>
        public static void BeckonPose(ref DollPose p, float t, float len) { p.lift += G; p.armR = new Vector3(70f + 30f * Mathf.Abs(Mathf.Sin(t * Mathf.PI / 0.3f)), 0f, 10f); p.yaw += 30f; }

        // ---- the table of names ----
        static readonly (string name, CampPoseFn fn)[] Poses =
        {
            ("HouseBenchSitDown", BenchSitDownPose), ("HouseBenchTakeMug", BenchTakeMugPose), ("HouseBenchSipA", BenchSipAPose), ("HouseBenchSipB", BenchSipBPose),
            ("HouseClinkL", BenchClinkLPose), ("HouseClinkR", BenchClinkRPose), ("HouseHandDown", BenchHandDownPose), ("HouseSitLaugh", BenchSitLaughPose),
            ("HouseKidClimb", BenchKidClimbPose), ("HouseKidSwing", BenchKidSwingPose), ("HouseKidSip", BenchKidSipPose), ("HouseKidHopDown", BenchKidHopDownPose),
            ("HouseBenchStandUp", BenchStandUpPose), ("HouseCarryArms", CarryArmsPose), ("HouseSetMugs", SetMugsPose), ("HouseWipe", WipePose),
            ("HousePickMug", PickMugPose), ("HouseTipMug", TipMugPose), ("HouseTrestleCarry", TrestleCarryPose), ("HouseTrestleDown", TrestleDownPose),
            ("HouseBroomKnock", BroomKnockPose), ("PostLean", PostLeanPose), ("PostLeanR", PostLeanRPose), ("HousePostPushOff", PostPushOffPose), ("HousePostPushOffR", PostPushOffRPose), ("HouseShelter", ShelterPose),
            ("HouseBudge", BudgePose), ("HouseHandOut", HandOutPose), ("HouseStepSit", StepSitPose), ("HouseStepAsideL", StepAsideLPose),
            ("HouseStepAsideR", StepAsideRPose), ("HouseStepUp", StepUpPose), ("HouseStepSitDown", StepSitDownPose),
            ("HouseUnhook", UnhookPose), ("HouseTieBush", TieBushPose), ("HouseBendPick", BendPickPose), ("HouseHipsLookUp", HipsLookUpPose),
            ("HouseToss", TossPose), ("HouseLookUpNod", LookUpNodPose), ("HouseKidLookUp", KidLookUpPose), ("HouseJumpMiss", JumpMissPose),
            ("HouseJumpTouch", JumpTouchPose), ("HouseJumpTouchLow", JumpTouchLowPose), ("HouseLiftKid", LiftKidPose), ("HouseLiftedKid", LiftedKidPose),
            ("HouseRoll", RollPose), ("HouseStopBarrel", StopBarrelPose), ("HouseTipUpright", TipUprightPose), ("HouseTipDown", TipDownPose),
            ("HousePatTop", PatTopPose), ("HouseSetOn", SetOnPose), ("HouseBarrelTakeBack", BarrelTakeBackPose), ("HouseBarrelHopUp", BarrelHopUpPose),
            ("HouseBarrelSip", BarrelSipPose), ("HouseBarrelHopDown", BarrelHopDownPose), ("HouseSpigotSet", SpigotSetPose), ("HouseSpigotTap", SpigotTapPose),
            ("HouseDrawMug", DrawMugPose), ("HouseHoldOut", HoldOutPose), ("HouseTakeSipNod", TakeSipNodPose), ("HouseClapOnce", ClapOncePose),
            ("HouseHideCrouch", HideCrouchPose), ("HouseFoundPop", FoundPopPose), ("HouseCountEyes", CountEyesPose),
            ("HouseLogsUp", LogsUpPose), ("HouseStagger", StaggerPose), ("HouseCarryArmsHigh", CarryArmsHighPose), ("HouseLayLog", LayLogPose),
            ("HousePatEnds", PatEndsPose), ("HousePileWhittle", PileWhittlePose), ("HousePileSitChat", PileSitChatPose), ("HousePileDown", PileDownPose),
            ("HousePileSitDown", PileSitDownPose), ("HousePileSitUp", PileSitUpPose), ("HousePileSwing", PileSwingPose),
            ("HousePileHopDown", PileHopDownPose), ("HouseLand", LandPose), ("HouseGlanceDoor", GlanceDoorPose), ("HousePushLog", PushLogPose),
            ("HousePushStake", PushStakePose), ("HouseStakeTap", StakeTapPose), ("HouseKneelUpNod", KneelUpNodPose), ("HouseKneelDown", KneelDownPose),
            ("HouseKneelShuffle", KneelShufflePose), ("HouseHurdleLeanA", HurdleLeanAPose), ("HouseHurdleLeanB", HurdleLeanBPose), ("HouseHurdleLaugh", HurdleLaughPose),
            ("HouseHurdleHop", HurdleHopPose), ("HouseLookBack", LookBackPose), ("HouseHurdleClimb", HurdleClimbPose), ("HouseHurdleSit", HurdleSitPose),
            ("HouseHurdleSlideOff", HurdleSlideOffPose), ("HousePanelPull", PanelPullPose), ("HousePanelSet", PanelSetPose), ("HousePanelBack", PanelBackPose),
            ("HouseGalleryStepOut", GalleryStepOutPose), ("HouseGalleryWalk", GalleryWalkPose), ("HouseGalleryLeanA", GalleryLeanAPose), ("HouseGalleryLeanB", GalleryLeanBPose),
            ("HouseGalleryWaveToast", GalleryWaveToastPose), ("HouseStreetWaveToast", StreetWaveToastPose), ("HouseGalleryStepIn", GalleryStepInPose),
            ("HouseShakeCloth", ShakeClothPose), ("HouseDrape", DrapePose), ("HouseGalleryKid", GalleryKidPose), ("HouseBeckon", BeckonPose),
            ("HouseKneel", KneelPose), ("HouseNod", NodPose), ("HouseCrouch", CrouchPose), ("HouseHips", HipsPose), ("HouseWaveOff", WaveOffPose), ("HouseUpFromRow", UpFromRowPose),
        };

        /// <summary>The poses by name (AnimBench clips' <c>"pose"</c>).</summary>
        public static CampPoseFn PoseOf(string name)
        {
            foreach (var (n, f) in Poses) if (n == name) return f;
            return null;
        }

        /// <summary>The name of one of these poses (null: not one of them).</summary>
        public static string NameOf(CampPoseFn fn)
        {
            if (fn == null) return null;
            foreach (var (n, f) in Poses) if (f == fn) return n;
            return null;
        }

        /// <summary>Fills the holes in each member's timeline (they stand where the part before left them; hidden stays hidden), as ChurchScenes does.</summary>
        static void Done(CampScene s) => ChurchScenes.FillGaps(s);

        // ================================================================== B86.a the taverns' seats
        /// <summary>a.1 (+ a.2): the evening drinkers fill the bench: each walks up before a seat, turns its back to the wall (0.3 s), sits (0.3 s,
        /// Back) and takes a mug off the seat (a.3 left them there: <paramref name="mugsAt"/>, else they bring one); they sip out of step and chat
        /// (B7.a); after <see cref="ClinkAfter"/> s a pair clinks (the hit, droplets) and sips together. A kid (<paramref name="kid"/>, else
        /// <see cref="VillageScenes.Nobody"/>) of the drinker on the right climbs onto the free end, swings the legs, gets one sip from the parent's
        /// mug and shudders (the parent laughs), and hops down after 8–12 s. After <paramref name="sitFor"/> s they stand; the last stretches and they
        /// go, the mugs left on the seat (a.4 clears them). <see cref="CampScene.a"/>: all seated; <see cref="CampScene.b"/>: the clink.</summary>
        public static HouseUse BenchDrink(IReadOnlyList<int> keys, IReadOnlyList<Vector2> at, HouseSeat bench, HouseFront front, float sitFor, float t0,
            IReadOnlyList<Vector2> mugsAt = null, int kid = Nobody, Vector2 kidAt = default)
        {
            var u = new HouseUse(new CampScene(CampUse.TavernBench, t0, bench.at) { holdFocus = true, p0 = bench.at, p1 = bench.facing });
            var s = u.scene;
            int n = Mathf.Min(2, Mathf.Min(keys.Count, at.Count));
            bool withKid = kid != Nobody && n == 2;
            float shift = withKid ? -0.02f : 0f;
            var seatX = new float[n];
            for (int i = 0; i < n; i++) seatX[i] = n == 1 ? shift : (i - 0.5f) * HousePieceGeo.SeatGap + shift;
            var w = new Who[n];
            var mug = new HouseThing[n];
            float sat = 0f;
            for (int i = 0; i < n; i++)
            {
                w[i] = new Who(u, keys[i], at[i]);
                w[i].t = i * 0.6f + 2f * H(keys[i], 0, 1); // B86.1: each starts 0–2 s after the one before (never in step)
                if (w[i].t > 0f) s.Part(w[i].m, 0f, w[i].t, at[i], at[i] + bench.facing, DollStyle.Stand);
                bool own = mugsAt == null || i >= mugsAt.Count;
                mug[i] = u.Thing(HouseThingKind.Mug);
                if (own) mug[i].Held(0f, w[i].m, HouseGrip.HandR, 0f);
                else mug[i].Ground(0f, mugsAt[i], bench.top);
                w[i].Go(bench.Before(seatX[i], HousePieceGeo.SeatStand), bench.Seat(seatX[i]));
                w[i].Do(0.3f, null, DollStyle.Stand, bench.Before(seatX[i], 1f)); // turns its back to the wall
                w[i].Move(bench.Seat(seatX[i]), 0.35f, BenchSitDownPose, bench.Before(seatX[i], 1f));
                if (!own)
                {
                    var take = w[i].Do(0.5f, BenchTakeMugPose, DollStyle.Sit);
                    mug[i].Held(take.from + 0.25f, w[i].m, HouseGrip.HandR, 0.15f, 0.01f);
                }
                sat = Mathf.Max(sat, w[i].t);
            }
            s.a = sat;
            const float ClinkAt = ClinkAfter;
            float clink = sat + ClinkAt, up = sat + Mathf.Max(ClinkAt + 3f, sitFor);
            s.b = clink;
            // the kid: comes early, climbs onto the free end beside the parent (the right seat), swings, one sip, a shudder, down after 8–12 s
            int parent = n - 1;
            float handFrom = -1f, handLen = 2.3f;
            if (withKid)
            {
                var kw = new Who(u, kid, kidAt, true);
                float endX = bench.halfLong - 0.012f;
                float arrive = sat - 0.4f;
                var foot = bench.Before(endX + 0.02f, 0.07f);
                kw.t = Mathf.Max(0f, arrive - WalkTime(kidAt, foot, KidWalk));
                if (kw.t > 0f) s.Part(kw.m, 0f, kw.t, kidAt, kidAt + bench.facing, DollStyle.Stand);
                kw.Go(foot, bench.Seat(endX));
                kw.Do(0.25f, null, DollStyle.Stand, bench.Before(endX, 1f));
                kw.Move(bench.Seat(endX), 0.45f, BenchKidClimbPose, bench.Before(endX, 1f));
                float swing1 = 1.8f + 0.6f * H(kid, 0, 2);
                // the hand-down waits until after the clink
                handFrom = Mathf.Max(kw.t + swing1, clink + 1.8f);
                kw.Until(handFrom, BenchKidSwingPose, DollStyle.Sit);
                kw.Do(handLen, BenchKidSipPose, DollStyle.Sit);
                float stay = 8f + 4f * H(kid, 0, 3);
                float down = Mathf.Max(kw.t + 1.2f, arrive + stay);
                kw.Until(down, BenchKidSwingPose, DollStyle.Sit);
                kw.Move(bench.Before(endX + 0.03f, 0.1f), 0.4f, BenchKidHopDownPose, bench.Before(endX, 1f));
                kw.Do(0.25f, LandPose);
                kw.Go(bench.Before(endX + 0.4f, 0.45f), null, KidRun, null, PropKind.None, PropSlot.Hand, true);
                // the parent's mug goes down to the kid's hands and back
                mug[parent].Held(handFrom + 0.4f, kw.m, HouseGrip.Hands, 0.25f, 0.01f);
                mug[parent].Held(handFrom + handLen - 0.3f, w[parent].m, HouseGrip.HandR, 0.25f, 0.01f);
                up = Mathf.Max(up, kw.t + 1f);
            }
            // seated: sips and chat, the clink, (the hand-down and the laugh), more sips
            for (int i = 0; i < n; i++)
            {
                CampPoseFn sip = i == 0 ? BenchSipAPose : BenchSipBPose;
                if (n == 2)
                {
                    w[i].Until(clink, sip, DollStyle.Sit);
                    w[i].Do(1.8f, i == 0 ? BenchClinkLPose : BenchClinkRPose, DollStyle.Sit); // the left one turns right (toward +along), the right one left
                }
                if (withKid && i == parent)
                {
                    w[i].Until(handFrom, sip, DollStyle.Sit);
                    w[i].Do(handLen, BenchHandDownPose, DollStyle.Sit);
                    w[i].Do(0.7f, BenchSitLaughPose, DollStyle.Sit);
                }
                w[i].Until(up + 0.6f * i, sip, DollStyle.Sit);
            }
            if (n == 2) s.Fx(clink + 0.35f, CampFxKind.Droplets, CampScenes5.G(bench.Before(0f + shift, 0.05f), 0.15f), 0.3f, 2);
            // up, the mugs left on the seat; the last one stretches; away
            for (int i = 0; i < n; i++)
            {
                var stand = bench.Before(seatX[i], HousePieceGeo.SeatStand);
                mug[i].Ground(w[i].t, bench.Seat(seatX[i] + (i == 0 ? -0.03f : 0.03f)), bench.top, 0.25f, 0.01f);
                w[i].Do(0.3f, BenchTakeMugPose, DollStyle.Sit);
                w[i].Move(stand, 0.5f, BenchStandUpPose);
                if (i == n - 1) w[i].Do(1f, null, DollStyle.Stretch);
                var away = bench.Before(seatX[i] + (i == 0 ? -0.35f : 0.35f), 0.5f);
                w[i].Go(away, away + bench.facing);
            }
            Done(s);
            return u;
        }

        /// <summary>a.1: the clink comes this long after all are seated.</summary>
        public const float ClinkAfter = 3.5f;

        /// <summary>a.3: the tavern's server (or the innkeeper) comes out of the door with three mugs in the arms, sets them on the bench one by one
        /// (lean, arm down, 0.4 s apart: the hits, each pops onto the seat), wipes the seat (1 s) and goes in. The mugs stay on the seat
        /// (<see cref="MugSpots"/>) for a.1. <see cref="CampScene.a"/>: the first mug down.</summary>
        public static HouseUse SetOutMugs(int server, HouseSeat bench, HouseFront front, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.TavernMugs, t0, bench.at) { holdFocus = true, p0 = bench.at, p1 = bench.facing });
            var s = u.scene;
            var w = new Who(u, server, front.Inside);
            ComeOut(w, front, 0.3f);
            var mugs = new HouseThing[3];
            for (int i = 0; i < 3; i++) mugs[i] = u.Thing(HouseThingKind.Mug).Held(0f, w.m, HouseGrip.Hands, 0f);
            var stand = bench.Before(0f, HousePieceGeo.ServeStand);
            w.Go(stand, bench.at, 0f, CarryArmsPose);
            var set = w.Do(1.6f, SetMugsPose, DollStyle.Stand, bench.at);
            s.a = set.from + 0.26f;
            var spots = MugSpots(bench);
            for (int i = 0; i < 3; i++) mugs[i].Ground(set.from + 0.26f + i * 0.4f, spots[i], bench.top, 0.12f);
            var cloth = u.Thing(HouseThingKind.Cloth).Held(w.t, w.m, HouseGrip.HandR, 0f);
            w.Do(1.1f, WipePose);
            cloth.Gone(w.t);
            GoIn(w, front);
            Done(s);
            return u;
        }

        /// <summary>a.3: where the three mugs stand on the bench (the two seats and between them).</summary>
        public static Vector2[] MugSpots(HouseSeat bench) => new[] { bench.Seat(-HousePieceGeo.SeatGap * 0.5f - 0.02f), bench.Seat(HousePieceGeo.SeatGap * 0.5f - 0.02f), bench.Seat(HousePieceGeo.BenchHalf - 0.02f) };

        /// <summary>a.4: at closing the server walks the bench and picks up each mug left (bent, the hit, it jumps to the arms), tips a forgotten drop
        /// out of the last (roll 60, droplets) and goes in at the door.</summary>
        public static HouseUse ClearMugs(int server, IReadOnlyList<Vector2> mugsAt, HouseSeat bench, HouseFront front, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.TavernMugs, t0, bench.at) { holdFocus = true, p0 = bench.at, p1 = bench.facing });
            var s = u.scene;
            var w = new Who(u, server, front.Inside);
            ComeOut(w, front, 0.3f);
            for (int i = 0; i < mugsAt.Count; i++)
            {
                var m = u.Thing(HouseThingKind.Mug).Ground(0f, mugsAt[i], bench.top);
                float x = Vector2.Dot(mugsAt[i] - bench.at, bench.along);
                w.Go(bench.Before(x, HousePieceGeo.ServeStand), bench.Seat(x));
                var pick = w.Do(0.7f, PickMugPose);
                m.Held(pick.from + 0.35f, w.m, i == mugsAt.Count - 1 ? HouseGrip.HandR : HouseGrip.Hands, 0.15f);
                if (i == mugsAt.Count - 1)
                {
                    var tip = w.Do(0.6f, TipMugPose);
                    s.Fx(tip.from + 0.3f, CampFxKind.Droplets, CampScenes5.G(w.at + bench.facing * 0.02f, 0.06f), 0.25f, 1);
                }
                m.Gone(1e4f);
            }
            GoIn(w, front);
            foreach (var th in u.things) th.path[th.path.Count - 1] = new HouseHold { t = w.t - 0.6f, grip = HouseGrip.Gone, member = -1, member2 = -1 };
            Done(s);
            return u;
        }

        /// <summary>a.5 (Q2 ★): on a warm dry summer evening the server and one drinker carry the trestle out of the door between them (B27's pair
        /// carry) and set it 0.12 u in front of the bench along the wall (the hit); <paramref name="carryOut"/> false: at closing they carry it in.
        /// Never on a path cell (the director checks). <see cref="CampScene.a"/>: set down (or lifted).</summary>
        public static HouseUse Trestle(int server, int helper, Vector2 helperAt, HouseSeat bench, HouseFront front, bool carryOut, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.TavernTrestle, t0, bench.at) { holdFocus = true, p0 = bench.at, p1 = bench.facing });
            var s = u.scene;
            var a = new Who(u, server, front.Inside); var b = new Who(u, helper, helperAt);
            var table = bench.Before(0f, 0.12f);
            var along = bench.along;
            var aEnd = table - along * 0.1f + bench.facing * 0.0f; var bEnd = table + along * 0.1f;
            var th = u.Thing(HouseThingKind.Table);
            if (carryOut)
            {
                ComeOut(a, front, 0.3f, 0.03f);
                b.Go(front.Door(0.06f) + along * 0.08f, front.Door(1f));
                GoIn(b, front, Mathf.Max(0.4f, a.t - b.t + 0.6f));
                b.at = front.Door(0.04f) + along * 0.0f; b.t = Mathf.Max(a.t, b.t);
                a.Until(b.t);
                th.Held(a.t, a.m, HouseGrip.Pair, 0f, 0f, 0f, b.m);
                a.Go(aEnd, aEnd + bench.facing, Walk * 0.8f, TrestleCarryPose);
                b.Go(bEnd, bEnd + bench.facing, Walk * 0.8f, TrestleCarryPose);
                float meet = Mathf.Max(a.t, b.t); a.Until(meet, TrestleCarryPose); b.Until(meet, TrestleCarryPose);
                a.Do(0.7f, TrestleDownPose, DollStyle.Stand, table); b.Do(0.7f, TrestleDownPose, DollStyle.Stand, table);
                th.Ground(meet + 0.35f, table, 0f, 0.2f);
                s.a = meet + 0.35f;
                a.Go(bench.Before(-0.3f, 0.3f)); b.Go(bench.Before(0.3f, 0.3f));
            }
            else
            {
                th.Ground(0f, table, 0f);
                a.Go(aEnd, table); b.Go(bEnd, table);
                float meet = Mathf.Max(a.t, b.t); a.Until(meet); b.Until(meet);
                a.Do(0.7f, TrestleDownPose, DollStyle.Stand, table); b.Do(0.7f, TrestleDownPose, DollStyle.Stand, table);
                th.Held(meet + 0.35f, a.m, HouseGrip.Pair, 0.2f, 0f, 0f, b.m);
                s.a = meet + 0.35f;
                a.Go(front.Door(0.02f) - along * 0.06f, front.Door(-1f), Walk * 0.8f, TrestleCarryPose);
                b.Go(front.Door(0.12f) + along * 0.04f, front.Door(-1f), Walk * 0.8f, TrestleCarryPose);
                float door = Mathf.Max(a.t, b.t);
                a.at = front.Inside; a.Until(door); a.Hide(0.8f); b.Go(front.Door(0f), front.Door(-1f), Walk * 0.8f, TrestleCarryPose); b.at = front.Inside; b.Hide(0.8f);
                th.Gone(door + 0.2f);
            }
            Done(s);
            return u;
        }

        // ================================================================== B86.b the mead hall porch
        /// <summary>b.1: the innkeeper's morning sweep moves under the porch: out with the broom, the step swept left of the door then right
        /// (the sweep, 2 s each), the broom knocked twice on the right post (the hits: the post jolts, a little dust), in.</summary>
        public static HouseUse PorchSweep(int keeper, HouseFront front, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.PorchSweep, t0, front.Door(0.05f)) { holdFocus = true, p0 = front.Door(0f), p1 = front.outward });
            var s = u.scene;
            var w = new Who(u, keeper, front.Inside);
            ComeOut(w, front, 0.3f, 0.04f);
            var left = front.At(front.doorX - 0.05f, 0.05f); var right = front.At(front.doorX + 0.05f, 0.05f);
            w.Go(left, left - front.Right, 0f, null, PropKind.Broom);
            w.Do(2f, null, DollStyle.Sweep, left - front.Right * 0.3f + front.outward * 0.2f, PropKind.Broom);
            w.Go(right, right + front.Right, 0f, null, PropKind.Broom);
            w.Do(2f, null, DollStyle.Sweep, right + front.Right * 0.3f + front.outward * 0.2f, PropKind.Broom);
            var post = front.At(front.doorX + HousePieceGeo.PorchPostX, HousePieceGeo.PorchPostOut);
            var knockAt = post + front.outward * 0.03f - front.Right * 0.1f;
            w.Go(knockAt, post, 0f, null, PropKind.Broom);
            var k = w.Do(1f, BroomKnockPose, DollStyle.Stand, post, PropKind.Broom);
            Do(s, k.from + 0.34f, HouseFx.Jolt, post); Do(s, k.from + 0.79f, HouseFx.Jolt, post);
            s.Fx(k.from + 0.34f, CampFxKind.Dust, CampScenes5.G(post, 0.02f), 0.3f, 2); s.Fx(k.from + 0.79f, CampFxKind.Dust, CampScenes5.G(post, 0.02f), 0.3f, 2);
            GoIn(w, front, 0.6f, PropKind.Broom);
            Done(s);
            return u;
        }

        /// <summary>b.2: an evening drinker with a mug leans a shoulder on a porch post (its outer side: new <c>PostLean</c>), chatting with the one on
        /// the nearer bench (<paramref name="sitter"/>, sipping as a.1, else nobody), sips; after 10–15 s pushes off and goes.
        /// <paramref name="side"/>: −1 the left post, +1 the right. <see cref="CampScene.a"/>: leaning.</summary>
        public static HouseUse PorchLean(int drinker, Vector2 at, int sitter, Vector2 sitterAt, HouseSeat bench, HouseFront front, int side, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.PorchLean, t0, front.Door(0.05f)) { holdFocus = true, p0 = front.Door(0f), p1 = front.outward });
            var s = u.scene;
            side = side < 0 ? -1 : 1;
            var post = front.At(front.doorX + side * HousePieceGeo.PorchPostX, HousePieceGeo.PorchPostOut);
            // its outer side: the post on the doll's left (PostLeanPose leans left), so it faces the way that puts the post there
            var spot = post + front.Right * (side * 0.045f) + front.outward * 0.0f;
            var w = new Who(u, drinker, at);
            var mug = u.Thing(HouseThingKind.Mug).Held(0f, w.m, side < 0 ? HouseGrip.HandR : HouseGrip.HandL, 0f);
            Who sw = null;
            if (sitter != Nobody)
            {
                sw = new Who(u, sitter, sitterAt);
                var sm = u.Thing(HouseThingKind.Mug).Held(0f, sw.m, HouseGrip.HandR, 0f);
                sw.Go(bench.Before(0f, HousePieceGeo.SeatStand), bench.Seat(0f));
                sw.Do(0.3f, null, DollStyle.Stand, bench.Before(0f, 1f));
                sw.Move(bench.Seat(0f), 0.35f, BenchSitDownPose, bench.Before(0f, 1f));
                w.t = sw.t - 1f;
                s.Part(w.m, 0f, w.t, at, at + front.outward, DollStyle.Stand);
            }
            // facing the street: the left post is on the doll's left (PostLean), the right post on its right (PostLeanR)
            var faceDir = front.outward;
            w.Go(spot, spot + faceDir);
            var lean = w.Do(10f + 5f * H(drinker, 0, 5), side < 0 ? PostLeanPose : PostLeanRPose, DollStyle.Stand, spot + faceDir);
            s.a = lean.from;
            w.Do(0.35f, side < 0 ? PostPushOffPose : PostPushOffRPose);
            var away = front.At(front.doorX + side * 0.5f, 0.45f);
            w.Go(away);
            mug.Gone(w.t);
            if (sw != null) { sw.Until(w.t + 1f, BenchSipAPose, DollStyle.Sit); }
            Done(s);
            return u;
        }

        /// <summary>b.3: rain starts: up to three outside hurry in under the porch (<c>Run</c>); two stand either side of the porch, by its posts,
        /// shoulders up, looking out (B54.d); a third squeezes in last under the porch roof between them and the others budge
        /// (B74's hop aside); after <paramref name="rainFor"/> s one holds a hand out past the eave (0.8 s) and they go. Owner 2026-12-07 ("a little
        /// bunched up"): one group, but every body clear of the next and of the posts (a grown-up's peg is 0.11 u across, the posts 0.17 apart: only
        /// one fits between them). Owner 2026-12-07 round 2 ("the guy in the middle's head is clipped": a grown-up's head is higher than the porch
        /// roof's underside, <see cref="HousePieceGeo.PorchUnder"/>): the two at the sides stand with their heads and hats clear of the porch roof's
        /// ends (<see cref="HousePieceGeo.PorchHalf"/>), in front of the benches, and only a kid (<paramref name="kids"/>; one of the three is put third if there is one) squeezes in
        /// under the roof between the posts; three grown-ups: the third stands just out past the roof's edge, the drips on their back.
        /// <see cref="CampScene.a"/>: the third in; <see cref="CampScene.b"/>: the hand out.</summary>
        public static HouseUse PorchShelter(IReadOnlyList<int> keys, IReadOnlyList<Vector2> at, HouseFront front, float rainFor, float t0, IReadOnlyList<bool> kids = null)
        {
            var u = new HouseUse(new CampScene(CampUse.PorchShelter, t0, front.Door(0.05f)) { holdFocus = true, p0 = front.Door(0f), p1 = front.outward });
            var s = u.scene;
            int n = Mathf.Min(3, Mathf.Min(keys.Count, at.Count));
            bool Kid(int i) => kids != null && i < kids.Count && kids[i];
            var order = new[] { 0, 1, 2 };
            if (n == 3 && !Kid(2)) for (int i = 0; i < 2; i++) if (Kid(i)) { order[i] = 2; order[2] = i; break; } // a kid takes the middle
            bool kidMid = n == 3 && Kid(order[2]);
            // the sides: a grown-up's head and a straw hat's brim (0.075 round) clear of the porch roof's ends, the body in front of the benches
            // (their inner ends 0.2 from the door: no grown-up fits between them and the porch) and the head out from under the hall's eave;
            // the middle: a kid under the roof by its edge (seen from the street, its head below the edge, not behind it), else a grown-up just out
            // past its edge (the hat's brim clear of it)
            const float Out = 0.1f, Budge = 0.02f;
            const float Side = HousePieceGeo.PorchHalf + HousePieceGeo.HatBrim + 0.016f; // + a walk's sway
            var mid = kidMid ? front.At(front.doorX, 0.085f) : front.At(front.doorX, HousePieceGeo.PorchEdgeOut + HousePieceGeo.HatBrim + 0.005f);
            var spots = new[] { front.At(front.doorX - Side, Out), front.At(front.doorX + Side, Out), mid };
            var budged = new[] { front.At(front.doorX - Side - Budge, Out), front.At(front.doorX + Side + Budge, Out) };
            // in and out past the porch posts (±0.085, 0.07 out): the two at the sides outside them, the third between them
            Vector2 Gate(int i) => front.At(front.doorX + (i == 0 ? -0.24f : i == 1 ? 0.24f : 0f), i < 2 ? 0.2f : 0.17f);
            var w = new Who[n];
            float third = 0f;
            for (int i = 0; i < n; i++)
            {
                int o = order[i];
                w[i] = new Who(u, keys[o], at[o], Kid(o));
                if (i == 2) { w[i].t = 1.6f; s.Part(w[i].m, 0f, w[i].t, at[o], at[o] + front.outward, DollStyle.Stand); }
                if (i < 2 || kidMid) w[i].Go(Gate(i), null, KidRun * 0.8f, null, PropKind.None, PropSlot.Hand, true);
                w[i].Go(spots[i], spots[i] + front.outward, KidRun * 0.6f, null, PropKind.None, PropSlot.Hand, true);
                if (i == 2) third = w[i].t;
            }
            s.a = third;
            float end = Mathf.Max(third, Mathf.Max(w[0].t, n > 1 ? w[1].t : 0f)) + rainFor;
            for (int i = 0; i < n; i++)
            {
                if (i < 2 && n == 3)
                {
                    w[i].Until(third - 0.35f, ShelterPose);
                    w[i].Move(budged[i], 0.3f, BudgePose, budged[i] + front.outward);
                }
                w[i].Until(end, ShelterPose);
            }
            int lead = n == 3 ? 2 : 0;
            var hand = w[lead].Do(0.9f, HandOutPose);
            s.b = hand.from;
            for (int i = 0; i < n; i++)
            {
                w[i].Until(hand.to + 0.25f * i, null);
                var away = front.At(front.doorX + (i == 0 ? -0.6f : i == 1 ? 0.6f : 0.1f), 0.6f);
                if (i < 2 || kidMid) w[i].Go(Gate(i));
                w[i].Go(away);
            }
            Done(s);
            return u;
        }

        /// <summary>b.4: 1–2 kids sit on the footing's lip beside the open door while their parents drink, legs swinging, chins in hands, watching
        /// the street; a grown-up (<paramref name="passer"/>, else nobody) comes to the door and the kid nearer it leans aside to let them pass, and
        /// back. After <paramref name="sitFor"/> s they hop up and go. <see cref="CampScene.a"/>: the lean aside.</summary>
        public static HouseUse PorchKids(IReadOnlyList<int> kids, IReadOnlyList<Vector2> at, int passer, Vector2 passerAt, HouseFront front, float sitFor, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.PorchKids, t0, front.Door(0.05f)) { holdFocus = true, p0 = front.Door(0f), p1 = front.outward });
            var s = u.scene;
            int n = Mathf.Min(2, Mathf.Min(kids.Count, at.Count));
            // either side of the door, on the lip (0.03 u out), past the porch posts (±0.085: in the way of the door's edge side), still under the roof
            var seats = new[] { front.At(front.doorX - 0.13f, 0.03f), front.At(front.doorX + 0.13f, 0.03f) };
            var w = new Who[n];
            float sat = 0f;
            for (int i = 0; i < n; i++)
            {
                w[i] = new Who(u, kids[i], at[i], true);
                w[i].t = 0.5f * i;
                if (w[i].t > 0f) s.Part(w[i].m, 0f, w[i].t, at[i], at[i] + front.outward, DollStyle.Stand);
                w[i].Go(seats[i] + front.outward * 0.06f, seats[i]);
                w[i].Do(0.25f, null, DollStyle.Stand, seats[i] + front.outward);
                w[i].Move(seats[i], 0.3f, StepSitDownPose);
                sat = Mathf.Max(sat, w[i].t);
            }
            float aside = sat + 2.5f, end = sat + Mathf.Max(5f, sitFor);
            if (passer != Nobody)
            {
                var pw = new Who(u, passer, passerAt);
                var mouth = front.Door(0.12f);
                pw.t = Mathf.Max(0f, aside - WalkTime(passerAt, mouth, Walk) - 0.1f);
                if (pw.t > 0f) s.Part(pw.m, 0f, pw.t, passerAt, passerAt + front.outward, DollStyle.Stand);
                pw.Go(mouth, front.Door(-1f));
                aside = pw.t;
                GoIn(pw, front, 1f);
            }
            s.a = aside;
            for (int i = 0; i < n; i++)
            {
                if (passer != Nobody)
                {
                    w[i].Until(aside, StepSitPose, DollStyle.Sit);
                    w[i].Do(0.9f, i == 0 ? StepAsideLPose : StepAsideRPose, DollStyle.Sit);
                }
                w[i].Until(end + 0.3f * i, StepSitPose, DollStyle.Sit);
                w[i].Move(seats[i] + front.outward * 0.05f, 0.4f, StepUpPose);
                var away = front.At(front.doorX + (i == 0 ? -0.5f : 0.5f), 0.5f);
                w[i].Go(away, null, KidRun, null, PropKind.None, PropSlot.Hand, true);
            }
            Done(s);
            return u;
        }

        // ================================================================== B86.c the ale stake (+ d.3 tapping the barrel)
        /// <summary>
        /// c.1 + c.2 + d.3, brew day (Q4 ★: once a season per village tavern). The innkeeper comes out with a green bush in the arms and sets it
        /// down; on tiptoe under the stake (<paramref name="bush"/>: its tip on the ground plan, <paramref name="bushLow"/>: its underside) they
        /// unhook the old brown bush (it drops, brown bits), lift the fresh one and tie it on (the hit: it pops green and shakes), step back hands on
        /// hips looking up, and toss the old one in at the door. Passers-by (c.2) stop, look up, nod and turn in to the door fan. Then (d.3) the new
        /// barrel is rolled out of the door, stood on end beside the frame (<paramref name="tapAt"/>), a spigot set to it and knocked in with a
        /// mallet (two strikes, head first, a spurt); the first mug is drawn and held out to the first passer in, who takes it, sips and nods;
        /// the others clap once.
        /// <see cref="CampScene.a"/>: the bush tied; <see cref="CampScene.b"/>: the first spigot strike.
        /// </summary>
        public static HouseUse BrewDay(int keeper, HouseFront front, Vector2 bush, float bushLow, Vector2 tapAt, IReadOnlyList<int> passers, IReadOnlyList<Vector2> passerFrom, IReadOnlyList<Vector2> passerTo, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.BrewDay, t0, front.Door(0.1f)) { holdFocus = true, p0 = bush, p1 = front.outward });
            var s = u.scene;
            var w = new Who(u, keeper, front.Inside);
            var fresh = u.Thing(HouseThingKind.Bush, 0f).Held(0f, w.m, HouseGrip.Hands, 0f);
            float tipH = bushLow + HousePieceGeo.BushR;
            var old = u.Thing(HouseThingKind.Bush, 1f).Ground(0f, bush, tipH);
            ComeOut(w, front, 0.4f);
            var setDown = front.Door(0.1f) - front.Right * 0.07f;
            w.Go(front.Door(0.13f) - front.Right * 0.03f, setDown);
            var put = w.Do(0.7f, BendPickPose, DollStyle.Stand, setDown);
            fresh.Ground(put.from + 0.35f, setDown, 0.015f, 0.15f);
            // under the stake, facing the wall: the bush is above the hands
            var under = bush + front.outward * 0.015f;
            w.Go(under, bush - front.outward);
            var un = w.Do(0.9f, UnhookPose);
            old.Held(un.from + 0.4f, w.m, HouseGrip.Hands, 0.1f);
            var oldDown = under + front.outward * 0.04f + front.Right * 0.06f;
            old.Ground(un.to - 0.05f, oldDown, 0.015f, 0.35f, 0.03f);
            s.Fx(un.to + 0.3f, CampFxKind.Grass, CampScenes5.G(oldDown, 0.01f), 0.3f, 3);
            w.Go(setDown + front.outward * 0.07f, setDown);
            var pick = w.Do(0.7f, BendPickPose);
            fresh.Held(pick.from + 0.35f, w.m, HouseGrip.Hands, 0.15f);
            w.Go(under, bush - front.outward);
            var tie = w.Do(1.6f, TieBushPose);
            fresh.Ground(tie.from + 1.2f, bush, tipH, 0.12f);
            s.a = tie.from + 1.2f;
            Do(s, s.a, HouseFx.BushFresh, bush, tipH);
            w.Go(under + front.outward * 0.12f, bush, Walk * 0.6f);
            w.Do(1f, HipsLookUpPose, DollStyle.Stand, bush);
            w.Go(oldDown + front.outward * 0.06f, oldDown);
            var pick2 = w.Do(0.6f, BendPickPose);
            old.Held(pick2.from + 0.3f, w.m, HouseGrip.HandR, 0.15f);
            var toss = w.Do(0.7f, TossPose, DollStyle.Stand, front.Door(-1f));
            old.Ground(toss.from + 0.3f, front.Inside, 0.04f, 0.4f, 0.06f); old.Gone(toss.from + 0.7f);
            // d.3: in for the barrel, rolled out, stood on end beside the frame
            GoIn(w, front, 1.2f);
            var barrel = u.Thing(HouseThingKind.Barrel);
            barrel.Held(w.t, w.m, HouseGrip.Front, 0f, 0f, 90f);
            w.at = front.Door(0.02f); w.face = front.Door(1f);
            // out of the door and round in a little curve, so it ends rolled along the wall toward its spot, the innkeeper behind it
            w.Go(front.Door(0.12f) - front.Right * 0.08f, null, 0.12f, RollPose);
            var rollTo = tapAt + front.outward * 0.03f - front.Right * 0.075f;
            w.Go(rollTo, null, 0.12f, RollPose);
            w.Do(0.4f, StopBarrelPose, DollStyle.Stand);
            var tipU = w.Do(0.9f, TipUprightPose, DollStyle.Stand);
            barrel.Ground(tipU.from + 0.1f, tapAt, 0f, 0.5f, 0f, 0f);
            s.Fx(tipU.from + 0.62f, CampFxKind.Dust, CampScenes5.G(tapAt, 0.01f), 0.4f, 3);
            // the spigot on the barrel's street side, near its foot
            var spigotAt = tapAt + front.outward * HousePieceGeo.BarrelR;
            var spigot = u.Thing(HouseThingKind.Spigot);
            w.Go(spigotAt + front.outward * 0.075f, spigotAt, Walk * 0.6f);
            var set = w.Do(0.8f, SpigotSetPose, DollStyle.Stand, spigotAt);
            spigot.Held(set.from, w.m, HouseGrip.HandR, 0f); spigot.Ground(set.to - 0.15f, spigotAt, 0.022f, 0.12f);
            var strikeAt = StrikeStand(spigotAt, front.outward, KneelTapReach, KneelTapSide, out var aim);
            w.Move(strikeAt, 0.4f, KneelShufflePose, aim, PropKind.Hammer);
            var tap = w.Do(1.2f, SpigotTapPose, DollStyle.Stand, aim, PropKind.Hammer);
            s.b = tap.from + 0.3f;
            for (int i = 0; i < 2; i++) { Do(s, tap.from + 0.3f + 0.6f * i, HouseFx.SpigotIn, spigotAt, 0.022f); }
            s.Fx(tap.from + 0.95f, CampFxKind.Droplets, CampScenes5.G(spigotAt + front.outward * 0.02f, 0.022f), 0.3f, 3);
            w.Move(spigotAt + front.outward * 0.07f, 0.3f, KneelShufflePose, spigotAt);
            var mug = u.Thing(HouseThingKind.Mug);
            var draw = w.Do(1.1f, DrawMugPose, DollStyle.Stand, spigotAt);
            mug.Ground(draw.from, spigotAt + front.outward * 0.02f, 0.004f); mug.Held(draw.to - 0.2f, w.m, HouseGrip.HandR, 0.2f);
            s.Fx(draw.from + 0.3f, CampFxKind.Droplets, CampScenes5.G(spigotAt + front.outward * 0.02f, 0.02f), 0.25f, 4);
            w.Do(0.4f, KneelUpNodPose);
            // c.2: the passers-by: each walks by, stops near the bush once it is fresh, looks up, nods and turns in to the door fan
            int n = Mathf.Min(passers.Count, Mathf.Min(passerFrom.Count, passerTo.Count));
            var pw = new Who[n];
            for (int i = 0; i < n; i++)
            {
                pw[i] = new Who(u, passers[i], passerFrom[i]);
                var stop = front.At(Vector2.Dot(bush - front.mid, front.Right) + (i - (n - 1) * 0.5f) * 0.13f, 0.32f + 0.04f * (i % 2));
                float arrive = s.a + 0.6f + 1.3f * i;
                pw[i].t = Mathf.Max(0f, arrive - WalkTime(passerFrom[i], stop, Walk));
                if (pw[i].t > 0f) s.Part(pw[i].m, 0f, pw[i].t, passerFrom[i], stop, DollStyle.Stand);
                pw[i].Go(stop, bush);
                pw[i].Do(0.2f);
                pw[i].Do(1.35f, LookUpNodPose, DollStyle.Stand, bush);
                pw[i].Go(passerTo[i], front.Door(0f));
            }
            // the hand-off: the keeper turns to the first one in and holds the mug out; they take it, sip and nod; the others clap once
            if (n > 0)
            {
                var first = pw[0];
                float give = Mathf.Max(w.t, first.t) + 0.2f;
                var meet = first.at + (w.at - first.at).normalized * 0.12f;
                first.Until(give);
                w.Until(give, null, DollStyle.Stand);
                var keeperStand = first.at + (w.at - first.at).normalized * 0.13f;
                w.Go(keeperStand, first.at, Walk * 0.8f);
                give = Mathf.Max(w.t, first.t);
                w.Until(give); first.Until(give);
                w.Do(1.0f, HoldOutPose, DollStyle.Stand, first.at);
                var take = first.Do(3.0f, TakeSipNodPose, DollStyle.Stand, keeperStand);
                mug.Held(take.from + 0.35f, first.m, HouseGrip.HandR, 0.2f, 0.01f);
                for (int i = 1; i < n; i++) { pw[i].Until(take.from + 2.5f, null, DollStyle.Stand); pw[i].Do(0.7f, ClapOncePose, DollStyle.Stand, first.at); }
                w.Do(2f, HipsPose, DollStyle.Stand, first.at);
            }
            Done(s);
            return u;
        }

        /// <summary>c.3: 1–2 kids jump to touch the ale bush: the first looks up, jumps and misses by a hair, jumps again higher and touches it (the
        /// hit: the bush bobs, two leaf bits), lands and runs off laughing. Set C's lower bush (<see cref="HousePieceGeo.OneJumpBelow"/>): one jump is
        /// enough. A second kid (else nobody) misses twice and a grown-up within reach (<paramref name="helper"/>, else nobody) lifts them to touch
        /// it (B82's HelpUp). Owner 2026-12-07 ("a little bunched up"): while the first one jumps, the second kid and the grown-up watch from their
        /// own spots a little apart, off to the side the first one doesn't run off to. <see cref="CampScene.a"/>: the first touch.</summary>
        public static HouseUse BushJump(int kidA, Vector2 aAt, int kidB, Vector2 bAt, int helper, Vector2 helperAt, Vector2 bush, float bushLow, HouseFront front, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.BushJump, t0, bush) { holdFocus = true, p0 = bush, p1 = front.outward });
            var s = u.scene;
            float tipH = bushLow + HousePieceGeo.BushR;
            bool one = bushLow <= HousePieceGeo.OneJumpBelow;
            u.Thing(HouseThingKind.Bush, 0.3f).Ground(0f, bush, tipH);
            var under = bush + front.outward * 0.02f;
            var a = new Who(u, kidA, aAt, true);
            a.Go(under, bush - front.outward, 0f, null, PropKind.None, PropSlot.Hand, true);
            a.Do(0.6f, KidLookUpPose, DollStyle.Stand, bush - front.outward);
            if (!one) { a.Do(0.9f, JumpMissPose); a.Do(0.35f); }
            var touch = a.Do(0.9f, one ? JumpTouchLowPose : JumpTouchPose);
            s.a = touch.from + 0.4f;
            Do(s, s.a, HouseFx.BushBob, bush, tipH); s.Fx(s.a, CampFxKind.Leaves, CampScenes5.G(bush, tipH - 0.02f), 0.3f, 2);
            a.Do(0.8f, null, DollStyle.Laugh, under + front.outward);
            a.Go(under + front.outward * 0.3f - front.Right * 0.4f, null, KidRun, null, PropKind.None, PropSlot.Hand, true);
            if (kidB != Nobody)
            {
                var b = new Who(u, kidB, bAt, true);
                b.Go(WatchKid(under, front), bush);
                b.Until(a.t - 1.2f);
                b.Go(under, bush - front.outward, 0f, null, PropKind.None, PropSlot.Hand, true);
                b.Do(0.5f, KidLookUpPose, DollStyle.Stand, bush - front.outward);
                b.Do(0.9f, JumpMissPose); b.Do(0.3f); b.Do(0.9f, JumpMissPose);
                if (helper != Nobody)
                {
                    var h = new Who(u, helper, helperAt);
                    var behind = under + front.outward * 0.075f;
                    var watch = WatchGrown(under, front);
                    h.Go(watch, bush);
                    h.Until(b.t - WalkTime(watch, behind, Walk) + 0.4f);
                    h.Go(behind, bush - front.outward);
                    float lift = Mathf.Max(h.t, b.t) + 0.2f;
                    h.Until(lift); b.Until(lift, null, DollStyle.Stand);
                    h.Do(2.1f, LiftKidPose, DollStyle.Stand, bush - front.outward);
                    var lifted = b.Do(2.1f, LiftedKidPose, DollStyle.Stand, bush - front.outward);
                    Do(s, lifted.from + 1f, HouseFx.BushBob, bush, tipH);
                    h.Do(0.8f, null, DollStyle.Laugh);
                    h.Go(behind + front.outward * 0.3f + front.Right * 0.3f);
                }
                b.Do(0.8f, null, DollStyle.Laugh, under + front.outward);
                b.Go(under + front.outward * 0.3f - front.Right * 0.5f, null, KidRun, null, PropKind.None, PropSlot.Hand, true);
            }
            Done(s);
            return u;
        }

        /// <summary>c.3: where the second kid and the grown-up watch the first one jump (owner 2026-12-07: spread, not bunched): out in the street on
        /// the bush's right (the first one runs off to the left), 0.17 u apart.</summary>
        public static Vector2 WatchKid(Vector2 under, HouseFront front) => under + front.outward * 0.22f + front.Right * 0.17f;
        public static Vector2 WatchGrown(Vector2 under, HouseFront front) => under + front.outward * 0.33f + front.Right * 0.3f;

        // ================================================================== B86.d barrels
        /// <summary>d.1: the brewer rolls a full barrel in (<see cref="RollPose"/>, at a slow walk), stops it with a hand, tips it upright beside the
        /// stack (<paramref name="spot"/>: the day's extra barrel; the barrel turns 90 deg over 0.5 s, dust) and pats its top twice.
        /// <see cref="CampScene.a"/>: standing.</summary>
        public static HouseUse BarrelRollIn(int brewer, Vector2 from, Vector2 spot, HouseFront front, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.BarrelIn, t0, spot) { holdFocus = true, p0 = spot, p1 = front.outward });
            var s = u.scene;
            var w = new Who(u, brewer, from);
            var barrel = u.Thing(HouseThingKind.Barrel).Held(0f, w.m, HouseGrip.Front, 0f, 0f, 90f);
            var dirIn = Dir(from, spot, front.Right);
            var stop = spot - dirIn * 0.075f;
            w.Go(stop, spot, 0.13f, RollPose);
            w.Do(0.4f, StopBarrelPose, DollStyle.Stand, spot);
            var tip = w.Do(0.9f, TipUprightPose, DollStyle.Stand, spot);
            barrel.Ground(tip.from + 0.1f, spot, 0f, 0.5f, 0f, 0f);
            s.a = tip.from + 0.62f;
            s.Fx(s.a, CampFxKind.Dust, CampScenes5.G(spot, 0.01f), 0.4f, 3);
            var pat = w.Do(0.6f, PatTopPose);
            Do(s, pat.from + 0.14f, HouseFx.Jolt, spot); Do(s, pat.from + 0.44f, HouseFx.Jolt, spot);
            w.Go(stop - dirIn * 0.45f + front.outward * 0.2f);
            Done(s);
            return u;
        }

        /// <summary>d.2: the innkeeper's morning roll, now from the stack to the door: out, the day's extra barrel (<paramref name="spot"/>) tipped onto
        /// its side, rolled along the front at walk pace and in at the door (both hidden). <see cref="CampScene.a"/>: on its side.</summary>
        public static HouseUse BarrelToDoor(int keeper, Vector2 spot, HouseFront front, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.BarrelOut, t0, spot) { holdFocus = true, p0 = spot, p1 = front.outward });
            var s = u.scene;
            var w = new Who(u, keeper, front.Inside);
            var barrel = u.Thing(HouseThingKind.Barrel).Ground(0f, spot, 0f);
            ComeOut(w, front, 0.3f);
            var toDoor = Dir(spot, front.Door(0f), -front.Right);
            var at = spot - toDoor * 0.075f + front.outward * 0.0f;
            w.Go(at, spot);
            var tip = w.Do(0.9f, TipDownPose, DollStyle.Stand, spot);
            barrel.Held(tip.from + 0.1f, w.m, HouseGrip.Front, 0.5f, 0f, 90f);
            s.a = tip.from + 0.6f;
            w.Go(front.Door(0.06f), front.Door(-1f), 0.14f, RollPose);
            w.Go(front.Door(0f), front.Door(-1f), 0.1f, RollPose);
            w.at = front.Inside; w.Hide(0.6f);
            barrel.Gone(w.t - 0.6f);
            Done(s);
            return u;
        }

        /// <summary>d.4: a drinker with the bench full perches on a standing barrel (never the stacked one): the mug set on the stack, up onto the
        /// barrel (+0.06, hands on its rim), sits, the mug taken back, sips as a.1 and the heels drum now and then; after <paramref name="sitFor"/> s,
        /// down and away. <paramref name="stackTop"/>: where the mug waits (on the stack, at that height). <see cref="CampScene.a"/>: perched.</summary>
        public static HouseUse BarrelPerch(int drinker, Vector2 at, Vector2 barrel, Vector2 stackTop, float stackH, HouseFront front, float sitFor, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.BarrelPerch, t0, barrel) { holdFocus = true, p0 = barrel, p1 = front.outward });
            var s = u.scene;
            var w = new Who(u, drinker, at);
            var mug = u.Thing(HouseThingKind.Mug).Held(0f, w.m, HouseGrip.HandR, 0f);
            var before = barrel + front.outward * 0.06f;
            w.Go(before, stackTop);
            var set = w.Do(0.6f, SetOnPose, DollStyle.Stand, stackTop);
            mug.Ground(set.from + 0.3f, stackTop, stackH, 0.15f);
            w.Do(0.25f, null, DollStyle.Stand, barrel + front.outward);
            w.Move(barrel, 0.45f, BarrelHopUpPose, barrel + front.outward);
            s.a = w.t;
            var take = w.Do(0.6f, BarrelTakeBackPose, DollStyle.Sit);
            mug.Held(take.from + 0.3f, w.m, HouseGrip.HandR, 0.15f);
            var sip = w.Do(Mathf.Max(5f, sitFor), BarrelSipPose, DollStyle.Sit);
            for (float d = 3.6f; d < sip.Len; d += 5f) Do(s, sip.from + d + 0.06f, HouseFx.Jolt, barrel);
            w.Move(barrel + front.outward * 0.08f, 0.45f, BarrelHopDownPose);
            w.Go(barrel + front.outward * 0.4f - front.Right * 0.3f);
            Done(s);
            return u;
        }

        /// <summary>d.5: kids' hide and seek near the tavern: the stack is a cover: the hider crouches at its gable side, peeks round as the seeker
        /// (counting at <paramref name="countAt"/>) looks, ducks back; found, pops up laughing. <see cref="CampScene.a"/>: found.</summary>
        public static HouseUse BarrelHide(int hider, Vector2 hAt, int seeker, Vector2 sAt, Vector2 cover, Vector2 countAt, HouseFront front, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.BarrelHide, t0, cover) { holdFocus = true, p0 = cover, p1 = front.outward });
            var s = u.scene;
            var h = new Who(u, hider, hAt, true); var k = new Who(u, seeker, sAt, true);
            k.Go(countAt, countAt + front.Right); k.Do(4f, CountEyesPose, DollStyle.Stand, countAt + front.Right * 0.0f + front.outward);
            h.Go(cover, cover + front.outward, KidRun, null, PropKind.None, PropSlot.Hand, true);
            h.Do(4.2f - h.t > 0.5f ? 4.2f - h.t : 0.5f, CrouchPose);
            var look = k.Go(cover + front.outward * 0.35f - front.Right * 0.15f, cover);
            h.Until(look.to - 1.2f, CrouchPose);
            h.Do(2.4f, HideCrouchPose, DollStyle.Stand, cover + front.outward);
            k.Until(h.t - 0.2f, null, DollStyle.Look);
            k.Go(cover + front.outward * 0.12f, cover, KidWalk * 0.7f);
            float found = Mathf.Max(h.t, k.t);
            h.Until(found, HideCrouchPose); k.Until(found);
            s.a = found;
            h.Do(1f, FoundPopPose); k.Do(1f, null, DollStyle.Laugh, cover);
            h.Go(cover + front.outward * 0.4f + front.Right * 0.3f, null, KidRun, null, PropKind.None, PropSlot.Hand, true);
            k.Go(cover + front.outward * 0.5f + front.Right * 0.2f, null, KidRun, null, PropKind.None, PropSlot.Hand, true);
            Done(s);
            return u;
        }

        // ================================================================== B86.e the home woodpile
        /// <summary>e.1: a household grown-up fetches an armful for the fire: at the pile's open end (<paramref name="end"/>, facing it along
        /// <paramref name="into"/>), bends and lifts three logs one by one into the arms (the hits), straightens with a small stagger back and
        /// walks in at the door; the smoke thickens soon after; the pile shows a log fewer. <see cref="CampScene.a"/>: the third log up.</summary>
        public static HouseUse WoodFetch(int who, Vector2 at, Vector2 end, Vector2 into, HouseFront front, float t0, bool fromHome = false)
        {
            into = Unit(into, front.Right);
            var u = new HouseUse(new CampScene(CampUse.WoodFetch, t0, end) { holdFocus = true, p0 = end, p1 = into });
            var s = u.scene;
            var w = new Who(u, who, at);
            if (fromHome) ComeOut(w, front, 0.4f); // the household: out of their own door for the fire's wood, and back in with it
            var stand = end - into * 0.06f;
            // a pile against the side wall (a home lot's, #919) stands behind the front: out round the hut's corner first, as on the way back
            float side0 = Vector2.Dot(stand - front.mid, front.Right);
            if (fromHome && Vector2.Dot(stand - front.mid, front.outward) < 0.05f) w.Go(front.At(side0, 0.07f));
            w.Go(stand, end);
            var logs = new HouseThing[3];
            for (int i = 0; i < 3; i++) logs[i] = u.Thing(HouseThingKind.Log).Ground(0f, end + into * (0.015f + 0.02f * i), HousePieceGeo.PileTop - 0.012f);
            var lift = w.Do(1.4f, LogsUpPose, DollStyle.Stand, end);
            for (int i = 0; i < 3; i++) logs[i].Held(lift.from + 0.3f + i * 0.35f, w.m, HouseGrip.Hands, 0.15f, 0.01f);
            s.a = lift.from + 1.0f;
            Do(s, lift.to, HouseFx.PileLogs, end, 0f, -1, -1f);
            w.Move(stand - into * 0.02f, 0.3f, StaggerPose);
            // round the hut's corner (a pile beside the wall stands behind the front), then in at the door
            float side = Vector2.Dot(stand - front.mid, front.Right);
            if (Vector2.Dot(stand - front.mid, front.outward) < 0.05f) w.Go(front.At(side, 0.07f));
            GoIn(w, front, 0.6f);
            foreach (var l in logs) l.Gone(w.t - 0.6f);
            Do(s, w.t + 1.5f, HouseFx.SmokeUp, front.mid, 0.3f);
            Done(s);
            return u;
        }

        /// <summary>e.2: after <c>ChopKindling</c> the chopper gathers the split halves from the block (2 trips, in the arms), lays them on the pile
        /// one at a time (a push, the hit: the pile jolts) and squares the end with two pats; the top row refills.</summary>
        public static HouseUse WoodStack(int who, Vector2 at, Vector2 block, Vector2 end, Vector2 into, float t0)
        {
            into = Unit(into, Vector2.right);
            var u = new HouseUse(new CampScene(CampUse.WoodStackHome, t0, end) { holdFocus = true, p0 = end, p1 = into });
            var s = u.scene;
            var w = new Who(u, who, at);
            var stand = end - into * 0.06f;
            for (int trip = 0; trip < 2; trip++)
            {
                w.Go(block + Dir(block, end, into) * 0.06f, block);
                var pick = w.Do(0.7f, BendPickPose, DollStyle.Stand, block);
                var a = u.Thing(HouseThingKind.Log).Ground(0f, block, 0.02f).Held(pick.from + 0.35f, w.m, HouseGrip.Hands, 0.15f);
                var b = u.Thing(HouseThingKind.Log).Ground(0f, block + into * 0.01f, 0.02f).Held(pick.from + 0.4f, w.m, HouseGrip.Hands, 0.15f);
                w.Go(stand, end, 0f, CarryArmsHighPose);
                foreach (var l in new[] { a, b })
                {
                    var lay = w.Do(0.5f, LayLogPose, DollStyle.Stand, end);
                    l.Ground(lay.from + 0.25f, end + into * (0.02f + 0.02f * trip), HousePieceGeo.PileTop - 0.01f, 0.15f);
                    Do(s, lay.from + 0.25f, HouseFx.Jolt, end);
                    Do(s, lay.from + 0.25f, HouseFx.PileLogs, end, 0f, -1, 1f);
                }
            }
            w.Do(0.6f, PatEndsPose);
            w.Go(stand - into * 0.3f);
            Done(s);
            return u;
        }

        /// <summary>e.3 (B57.i): at the evening sit-out a grown-up sits on the pile's top (open piles only) and whittles a twig, or chats with the one at
        /// the door (<paramref name="partner"/>, else nobody: whittling). <see cref="CampScene.a"/>: seated.</summary>
        public static HouseUse PileSit(int who, Vector2 at, Vector2 top, Vector2 facing, int partner, HouseFront front, float sitFor, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.WoodSit, t0, top) { holdFocus = true, p0 = top, p1 = facing });
            var s = u.scene;
            var w = new Who(u, who, at);
            facing = Unit(facing, front.outward);
            w.Go(top + facing * 0.06f, top);
            w.Do(0.25f, null, DollStyle.Stand, top + facing);
            w.Move(top, 0.4f, PileSitDownPose, top + facing);
            s.a = w.t;
            if (partner != Nobody)
            {
                var p = new Who(u, partner, front.Inside);
                ComeOut(p, front, w.t - 0.5f, 0.05f);
                p.Do(sitFor, null, DollStyle.Talk, top);
                GoIn(p, front);
                w.Do(sitFor, PileSitChatPose, DollStyle.Sit);
            }
            else
            {
                var sit = w.Do(sitFor, PileWhittlePose, DollStyle.Sit, null, PropKind.Twig);
                for (float d = 1f; d < sitFor; d += 2.5f) s.Fx(sit.from + d, CampFxKind.Chips, CampScenes5.G(top + facing * 0.05f, 0.05f), 0.2f, 2);
            }
            w.Move(top + facing * 0.07f, 0.4f, PileDownPose);
            w.Go(top + facing * 0.4f);
            Done(s);
            return u;
        }

        /// <summary>e.4 (owner 2026-12-07 round 3: the pile sits under the hut's eave and can't move, the huts fill their lots, so a kid on its top
        /// overlapped the roof; the kid sits on the low logs instead): a kid comes up to the pile's outer side, turns its back to it and hops up
        /// onto the outer low log (<see cref="HousePieceGeo.PileSitOut"/> off the middle, out from the wall), sits facing away from the wall a few
        /// seconds (<paramref name="sitFor"/>) swinging the legs and looking round, then hops down away from the wall. With
        /// <paramref name="logRolls"/> (1 time in 3) a log rolls off as they hop down: the kid looks at it, looks at the door, puts it back and
        /// runs off. <paramref name="away"/>: the way out from the house wall the pile stands against (no wall known: <paramref name="facing"/>);
        /// <paramref name="wallGap"/>: the pile's middle's distance from it. <see cref="CampScene.a"/>: seated; <see cref="CampScene.b"/>: the landing.</summary>
        public static HouseUse PileClimb(int kid, Vector2 at, Vector2 top, Vector2 facing, HouseFront front, bool logRolls, float t0, Vector2 away = default, float wallGap = float.PositiveInfinity, float sitFor = 4f)
        {
            var u = new HouseUse(new CampScene(CampUse.WoodClimb, t0, top) { holdFocus = true, p0 = top, p1 = facing });
            var s = u.scene;
            facing = Unit(facing, front.outward);
            bool wall = away.sqrMagnitude > 1e-8f && wallGap < 10f;
            away = wall ? away.normalized : facing;
            // along the pile's side, toward the street where that isn't straight out (the log rolls that way, clear of the landing)
            var along = facing - away * Vector2.Dot(facing, away);
            along = along.sqrMagnitude > 1e-4f ? along.normalized : Rot(away, 90f);
            var seat = top + away * HousePieceGeo.PileSitOut;
            var w = new Who(u, kid, at, true);
            var foot = seat + away * 0.06f;
            w.Go(foot, seat, 0f, null, PropKind.None, PropSlot.Hand, true);
            w.Do(0.35f, null, DollStyle.Stand, foot + away); // turned round, the back to the logs
            w.Move(seat, 0.45f, PileSitUpPose, seat + away); // backs up onto the low log
            s.a = w.t;
            w.Do(sitFor, PileSwingPose, DollStyle.Sit);
            var land = seat + away * 0.08f;
            HouseThing log = logRolls ? u.Thing(HouseThingKind.Log).Ground(0f, top, HousePieceGeo.PileTop - 0.01f) : null;
            var hop = w.Move(land, 0.4f, PileHopDownPose, land + away);
            s.b = w.t;
            s.Fx(s.b, CampFxKind.Dust, CampScenes5.G(land, 0.005f), 0.35f, 3);
            w.Do(0.3f, LandPose);
            if (logRolls)
            {
                var rest = seat + away * 0.05f + along * 0.09f;
                log.Ground(hop.from + 0.1f, rest, 0.012f, 0.6f, 0.02f);
                Do(s, hop.from + 0.1f, HouseFx.PileLogs, top, 0f, -1, -1f);
                s.Fx(hop.from + 0.7f, CampFxKind.Dust, CampScenes5.G(rest, 0.005f), 0.3f, 2);
                w.Do(0.6f, null, DollStyle.Stand, rest);
                w.Do(0.6f, GlanceDoorPose, DollStyle.Stand, front.Door(0f));
                var push = rest + Dir(top, rest, away) * 0.05f;
                w.Go(push, rest, KidWalk * 0.6f);
                var p = w.Do(0.8f, PushLogPose, DollStyle.Stand, top);
                log.Ground(p.from + 0.45f, top, HousePieceGeo.PileTop - 0.01f, 0.35f, 0.02f);
                Do(s, p.from + 0.8f, HouseFx.PileLogs, top, 0f, -1, 1f);
            }
            var off = wall && Vector2.Dot(away, facing) < 0.9f ? away * 0.25f + facing * 0.3f : facing * 0.35f + Rot(facing, -90f) * 0.25f;
            w.Go(w.at + off, null, KidRun, null, PropKind.None, PropSlot.Hand, true);
            Done(s);
            return u;
        }

        // ================================================================== B86.f the hurdle
        /// <summary>f.1 (B58.j): a household grown-up kneels at the hurdle's middle stake on the hut side, pushes it straight (the hit: 12 → 0 deg) and
        /// taps it in with a mallet (three strikes, head first: the hits, bark chips). <paramref name="hutSide"/>: from the hurdle toward the hut.
        /// <see cref="CampScene.a"/>: straight; <see cref="CampScene.b"/>: the last tap.</summary>
        public static HouseUse HurdleMend(int who, Vector2 at, Vector2 stake, Vector2 hutSide, float t0)
        {
            hutSide = Unit(hutSide, Vector2.right);
            var u = new HouseUse(new CampScene(CampUse.HurdleMend, t0, stake) { holdFocus = true, p0 = stake, p1 = hutSide });
            var s = u.scene;
            var w = new Who(u, who, at);
            // the gap to the wall is only 0.1 u: kneel in it at 0.05, and for the mallet shuffle back along the run (a mallet's length off, as
            // the fence fix) rather than across it, which would be inside the hut
            var kneel = stake + hutSide * 0.05f;
            var along = Rot(hutSide, 90f);
            w.Go(kneel, stake);
            w.Do(0.4f, KneelDownPose);
            var push = w.Do(1.2f, PushStakePose);
            s.a = push.from + 0.72f;
            Do(s, s.a, HouseFx.StakeStraight, stake, HousePieceGeo.HurdleTop);
            var tapAt = StrikeStand(stake, (along * 0.18f + hutSide * 0.05f).normalized, KneelTapReach, KneelTapSide, out var aim);
            w.Move(tapAt, 0.6f, KneelShufflePose, aim, PropKind.Hammer);
            var tap = w.Do(1.5f, StakeTapPose, DollStyle.Stand, aim, PropKind.Hammer);
            for (int i = 0; i < 3; i++)
            {
                float hit = tap.from + 0.25f + 0.5f * i;
                s.Fx(hit, CampFxKind.Chips, CampScenes5.G(stake, HousePieceGeo.HurdleTop + 0.015f), 0.35f, 3);
                Do(s, hit, HouseFx.StakeTap, stake, HousePieceGeo.HurdleTop);
                s.b = hit;
            }
            w.Do(0.8f, KneelUpNodPose, DollStyle.Stand, null, PropKind.Hammer);
            w.Go(at, null, 0f, null, PropKind.Hammer);
            Done(s);
            return u;
        }

        /// <summary>f.2 (rare, spring): a fresh woven panel carried on the back, the faded middle panel pulled out (it lies on the ground), the new one
        /// leant in (the hit) and its two stakes tapped (two strikes each, head first); the old panel onto the woodpile (<paramref name="pile"/>). From the far side (the hut side is 0.1 u to the wall).
        /// <see cref="CampScene.a"/>: the new panel in.</summary>
        public static HouseUse HurdlePanel(int who, Vector2 at, Vector2 middle, Vector2 along, Vector2 hutSide, Vector2 pile, float t0)
        {
            hutSide = Unit(hutSide, Vector2.right); along = Unit(along, Vector2.up);
            var u = new HouseUse(new CampScene(CampUse.HurdlePanel, t0, middle) { holdFocus = true, p0 = middle, p1 = hutSide });
            var s = u.scene;
            // the wall is only 0.1 u off the hut side: the panel is swapped from the far side, where it can lie down and a mallet has its length
            var side = -hutSide;
            var w = new Who(u, who, at);
            var fresh = u.Thing(HouseThingKind.Panel).Held(0f, w.m, HouseGrip.Back, 0f);
            var old = u.Thing(HouseThingKind.Panel, 1f).Ground(0f, middle, 0.04f);
            var stand = middle + side * 0.08f;
            w.Go(stand, middle, 0f, PanelBackPose);
            fresh.Ground(w.t + 0.2f, stand + side * 0.03f + along * 0.12f, 0.005f, 0.3f);
            var pull = w.Do(0.9f, PanelPullPose, DollStyle.Stand, middle);
            old.Ground(pull.from + 0.45f, stand + side * 0.05f - along * 0.12f, 0.005f, 0.3f);
            w.Go(stand + along * 0.1f, stand + side * 0.03f + along * 0.12f, Walk * 0.6f);
            var pick = w.Do(0.7f, BendPickPose);
            fresh.Held(pick.from + 0.35f, w.m, HouseGrip.Hands, 0.15f);
            w.Go(stand, middle, Walk * 0.6f);
            var set = w.Do(1f, PanelSetPose, DollStyle.Stand, middle);
            fresh.Ground(set.from + 0.55f, middle, 0.04f, 0.2f);
            s.a = set.from + 0.55f;
            Do(s, s.a, HouseFx.PanelNew, middle);
            foreach (int k in new[] { -1, 1 })
            {
                var stake = middle + along * (k * 0.045f);
                var tapAt = StrikeStand(stake, side, KneelTapReach, KneelTapSide, out var aim);
                w.Go(tapAt, aim, Walk * 0.6f, null, PropKind.Hammer);
                var tap = w.Do(1f, StakeTapPose, DollStyle.Stand, aim, PropKind.Hammer);
                for (int i = 0; i < 2; i++) s.Fx(tap.from + 0.25f + 0.5f * i, CampFxKind.Chips, CampScenes5.G(stake, HousePieceGeo.HurdleTop), 0.3f, 2);
                w.Do(0.4f, KneelUpNodPose, DollStyle.Stand, null, PropKind.Hammer);
            }
            var oldAt = stand + side * 0.05f - along * 0.12f;
            w.Go(oldAt + side * 0.06f, oldAt);
            var p2 = w.Do(0.7f, BendPickPose);
            old.Held(p2.from + 0.35f, w.m, HouseGrip.Hands, 0.15f);
            w.Go(pile + Dir(pile, oldAt, side) * 0.1f, pile);
            var toss = w.Do(0.7f, TossPose, DollStyle.Stand, pile);
            old.Ground(toss.from + 0.3f, pile, HousePieceGeo.PileTop, 0.4f, 0.05f);
            Done(s);
            return u;
        }

        /// <summary>f.3: two grown-ups lean on the hurdle's middle from either side, hands on its top, and chat over it (6–10 s, in turns), a shared
        /// laugh to end (both lean back), then each goes their way. <see cref="CampScene.a"/>: both leaning; <see cref="CampScene.b"/>: the laugh.</summary>
        public static HouseUse HurdleChat(int a, Vector2 aAt, int b, Vector2 bAt, Vector2 middle, Vector2 hutSide, float chatFor, float t0, bool aWeeds = false)
        {
            hutSide = Unit(hutSide, Vector2.right);
            var u = new HouseUse(new CampScene(CampUse.HurdleChat, t0, middle) { holdFocus = true, p0 = middle, p1 = hutSide });
            var s = u.scene;
            var wa = new Who(u, a, aAt); var wb = new Who(u, b, bAt);
            const float Off = 0.06f;
            var sa = middle + hutSide * Off; var sb = middle - hutSide * Off;
            // (owner 2026-12-04) the household one weeds the patch inside the hurdle (the Weed move: Pick) until the neighbour passing
            // outside comes up to the fence; then up to it, and back to the row after
            float weed = 0f;
            if (aWeeds) { weed = Mathf.Max(2.5f, WalkTime(bAt, sb, Walk) - WalkTime(aAt, sa, Walk) - 0.3f); wa.Do(weed, null, DollStyle.Pick, aAt + Dir(aAt, sa, hutSide) * 0.1f); wa.Do(0.8f, UpFromRowPose, DollStyle.Stand, sb); }
            wa.Go(sa, middle); wb.Go(sb, middle);
            float both = Mathf.Max(wa.t, wb.t);
            wa.Until(both); wb.Until(both);
            s.a = both;
            float chat = Mathf.Clamp(chatFor, 6f, 10f);
            wa.Do(chat, HurdleLeanAPose, DollStyle.Stand, middle); wb.Do(chat, HurdleLeanBPose, DollStyle.Stand, middle);
            s.b = wa.t;
            wa.Do(1f, HurdleLaughPose); wb.Do(1f, HurdleLaughPose);
            wa.Go(aAt); wb.Go(bAt); // back the way each came (the hut side is a narrow gap to the wall)
            if (aWeeds) { wa.Do(2.5f, null, DollStyle.Pick, aAt + Dir(aAt, sa, hutSide) * 0.1f); wa.Do(0.8f, UpFromRowPose); } // back to the row
            Done(s);
            return u;
        }

        /// <summary>f.4: kids at play: the first runs at the hurdle, hands on its top, hops over and lands (<paramref name="clips"/>, 1 time in 4: it
        /// clips the top, the hurdle wobbles and the kid looks back guiltily); the second (else nobody) climbs onto the top and sits swinging, then
        /// slides off. <paramref name="point"/>: the climb point on the line; <paramref name="from"/>: the side they come from (unit). Owner 2026-12-04:
        /// the hurdle closes a veg patch, so they land by the cabbages, <paramref name="waver"/> (the grown-up weeding there, else nobody) looks up and
        /// waves them off, and they hop back out and run home; the sitter slides off the street side.
        /// <see cref="CampScene.a"/>: over.</summary>
        public static HouseUse HurdleClimb(int kidA, Vector2 aAt, int kidB, Vector2 bAt, Vector2 point, Vector2 from, bool clips, float sitFor, float t0,
            int waver = Nobody, Vector2 waverAt = default)
        {
            from = Unit(from, Vector2.left);
            var u = new HouseUse(new CampScene(CampUse.HurdleClimb, t0, point) { holdFocus = true, p0 = point, p1 = from });
            var s = u.scene;
            var a = new Who(u, kidA, aAt, true);
            var runUp = point + from * 0.07f; var landAt = point - from * 0.08f;
            a.Go(runUp, point, 0f, null, PropKind.None, PropSlot.Hand, true);
            var hop = a.Move(landAt, 0.45f, HurdleHopPose, landAt - from);
            s.a = a.t;
            a.Do(0.3f, LandPose);
            if (clips) { Do(s, hop.from + 0.2f, HouseFx.HurdleWobble, point, HousePieceGeo.HurdleTop); a.Do(0.9f, LookBackPose); }
            float landed = a.t;
            // (owner 2026-12-04) in among the cabbages: the grown-up in the patch looks up and waves them off; back over and away
            if (waver != Nobody)
            {
                var g = new Who(u, waver, waverAt);
                g.Until(landed - 1.1f, null, DollStyle.Pick);
                g.Do(0.8f, UpFromRowPose, DollStyle.Stand, landAt);
                g.Do(1.4f, WaveOffPose, DollStyle.Stand, landAt);
                a.Until(landed + 0.9f, KidLookUpPose);
                g.Do(2.5f, null, DollStyle.Pick, waverAt + (waverAt - landAt).normalized * 0.1f);
                g.Do(0.8f, UpFromRowPose);
            }
            a.Do(0.25f, null, DollStyle.Stand, runUp);
            a.Move(runUp, 0.45f, HurdleHopPose, runUp + from);
            a.Do(0.25f, LandPose);
            a.Go(aAt, null, KidRun, null, PropKind.None, PropSlot.Hand, true);
            if (kidB != Nobody)
            {
                var b = new Who(u, kidB, bAt, true);
                var seat = point + Rot(from, 90f) * 0.07f;
                b.t = 0.8f; s.Part(b.m, 0f, b.t, bAt, seat, DollStyle.Stand);
                b.Go(seat + from * 0.06f, seat);
                b.Do(0.2f, null, DollStyle.Stand, seat + from);
                b.Move(seat, 0.6f, HurdleClimbPose, seat + from);
                b.Do(Mathf.Max(2f, sitFor), HurdleSitPose, DollStyle.Sit);
                // off the street side again (the patch is not for sliding into)
                b.Move(seat + from * 0.07f, 0.5f, HurdleSlideOffPose, seat + from);
                b.Go(bAt, null, KidRun, null, PropKind.None, PropSlot.Hand, true);
            }
            Done(s);
            return u;
        }

        // ================================================================== B86.g the inn's gallery
        /// <summary>The gallery's rail spot <paramref name="i"/> (−1, 0, +1: x −0.15, 0, +0.15 along the front) where a leaner stands.</summary>
        public static Vector2 RailSpot(HouseFront f, int i) => f.At(i * HousePieceGeo.RailGap, HousePieceGeo.GalleryStand);
        /// <summary>g.0: the gallery door (the middle upper window, Q1 ★), where they step out.</summary>
        public static Vector2 GalleryDoor(HouseFront f, float o = 0.0f) => f.At(0f, o);

        /// <summary>g.0 (Q1 ★): up to the gallery: in at the street door, the stair inside (hidden <see cref="HousePieceGeo.StairSeconds"/> s), out at
        /// the gallery door (a step out, Back) and along the floor to a rail spot.</summary>
        static void GoUp(Who w, CampScene s, HouseFront f, Vector2 rail)
        {
            w.Go(f.Door(0f), f.Door(-1f));
            w.at = f.Inside; w.Hide(0.3f);
            w.Hide(HousePieceGeo.StairSeconds - 0.3f, GalleryDoor(f, 0.0f));
            Do(s, w.t - 0.15f, HouseFx.GalleryDoorOpen, GalleryDoor(f), G);
            w.face = GalleryDoor(f, 1f);
            w.Move(GalleryDoor(f, 0.035f), 0.3f, GalleryStepOutPose, GalleryDoor(f, 1f));
            Do(s, w.t + 0.4f, HouseFx.GalleryDoorShut, GalleryDoor(f), G);
            w.Go(rail, rail + f.outward, Walk * 0.8f, GalleryWalkPose);
        }

        /// <summary>g.0: back in by the gallery door (along the floor, a step in, hidden).</summary>
        static void GoDownIn(Who w, CampScene s, HouseFront f, float stay = 1f)
        {
            w.Go(GalleryDoor(f, 0.035f), GalleryDoor(f, -1f), Walk * 0.8f, GalleryWalkPose);
            Do(s, w.t, HouseFx.GalleryDoorOpen, GalleryDoor(f), G);
            w.Move(GalleryDoor(f, 0.0f), 0.3f, GalleryStepInPose, GalleryDoor(f, -1f));
            w.at = f.At(0f, -HousePieceGeo.Inside); w.Hide(stay);
            Do(s, w.t - stay + 0.3f, HouseFx.GalleryDoorShut, GalleryDoor(f), G);
        }

        /// <summary>
        /// g.0 + g.2 + g.3: the evening's first two drinkers go up (in at the street door, out at the gallery door), lean on the rail with a cup
        /// (hands on the rail, looking down, sips, a chat). A friend (else nobody) walks by below, stops, looks up and waves; the first leaner waves
        /// back down and raises the mug, the friend raises an empty hand as if holding one (a toast across the height), both laugh; the friend goes
        /// in at the door and 4 s later steps out on the gallery to the third rail spot. After <paramref name="leanFor"/> s they go in by the gallery
        /// door. <see cref="CampScene.a"/>: the first at the rail; <see cref="CampScene.b"/>: the toast.
        /// </summary>
        public static HouseUse GalleryEvening(IReadOnlyList<int> keys, IReadOnlyList<Vector2> at, int friend, Vector2 friendFrom, HouseFront front, float leanFor, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.GalleryLean, t0, front.At(0f, 0.05f)) { holdFocus = true, p0 = front.mid, p1 = front.outward });
            var s = u.scene;
            int n = Mathf.Min(2, Mathf.Min(keys.Count, at.Count));
            var w = new Who[n];
            var railOf = new[] { -1, 0 };
            for (int i = 0; i < n; i++)
            {
                w[i] = new Who(u, keys[i], at[i]);
                w[i].t = 1.2f * i;
                if (w[i].t > 0f) s.Part(w[i].m, 0f, w[i].t, at[i], front.Door(0f), DollStyle.Stand);
                u.Thing(HouseThingKind.Mug).Held(0f, w[i].m, HouseGrip.HandR, 0f);
                GoUp(w[i], s, front, RailSpot(front, railOf[i]));
            }
            s.a = w[0].t;
            float leaned = n > 1 ? w[1].t : w[0].t;
            float end = leaned + Mathf.Max(14f, leanFor);
            float toast = -1f;
            if (friend != Nobody && n > 0)
            {
                var f = new Who(u, friend, friendFrom);
                var below = RailSpot(front, railOf[0]) + front.outward * (HousePieceGeo.StreetBelow - HousePieceGeo.GalleryStand + 0.06f);
                float arrive = leaned + 2.5f;
                f.t = Mathf.Max(0f, arrive - WalkTime(friendFrom, below, Walk));
                if (f.t > 0f) s.Part(f.m, 0f, f.t, friendFrom, below, DollStyle.Stand);
                f.Go(below, RailSpot(front, railOf[0]));
                var wave = f.Do(4.2f, StreetWaveToastPose, DollStyle.Stand, RailSpot(front, railOf[0]));
                toast = wave.from + 0.6f; // the leaner sees the wave and answers
                s.b = toast + 1.4f;
                // in at the door below, out on the gallery at the third rail spot
                GoUp(f, s, front, RailSpot(front, 1));
                f.Until(end - 0.5f, GalleryLeanBPose);
                GoDownIn(f, s, front);
            }
            for (int i = 0; i < n; i++)
            {
                CampPoseFn lean = i == 0 ? GalleryLeanAPose : GalleryLeanBPose;
                if (i == 0 && toast >= 0f)
                {
                    w[i].Until(toast, lean);
                    w[i].Do(3.4f, GalleryWaveToastPose, DollStyle.Stand, RailSpot(front, railOf[i]) + front.outward);
                }
                w[i].Until(end + 0.8f * i, lean);
                GoDownIn(w[i], s, front);
            }
            Done(s);
            return u;
        }

        /// <summary>g.1: the innkeeper goes up with two folded cloths over the arm, shakes each out over the rail (3 shakes, a puff below) and drapes
        /// it over the rail (the hit: it hangs 0.06 u down the front), then goes in. (At noon the reverse: <see cref="ClothsIn"/>.)
        /// <see cref="CampScene.a"/>: the first cloth on.</summary>
        public static HouseUse GalleryAir(int keeper, Vector2 at, HouseFront front, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.GalleryAir, t0, front.At(0f, 0.05f)) { holdFocus = true, p0 = front.mid, p1 = front.outward });
            var s = u.scene;
            var w = new Who(u, keeper, at);
            var cloths = new[] { u.Thing(HouseThingKind.Cloth).Held(0f, w.m, HouseGrip.Hands, 0f), u.Thing(HouseThingKind.Cloth).Held(0f, w.m, HouseGrip.Hands, 0f) };
            GoUp(w, s, front, RailSpot(front, -1));
            for (int i = 0; i < 2; i++)
            {
                var spot = RailSpot(front, i == 0 ? -1 : 1);
                if (i == 1) w.Go(spot, spot + front.outward, Walk * 0.8f, GalleryWalkPose);
                var sh = w.Do(1.1f, ShakeClothPose, DollStyle.Stand, spot + front.outward);
                s.Fx(sh.from + 0.5f, CampFxKind.Dust, CampScenes5.G(spot + front.outward * 0.1f, G - 0.03f), 0.3f, 2);
                var dr = w.Do(0.8f, DrapePose);
                var hang = spot + front.outward * (HousePieceGeo.GalleryDeep - HousePieceGeo.GalleryStand + 0.005f);
                cloths[i].Ground(dr.from + 0.44f, hang, G + HousePieceGeo.RailUp - 0.03f, 0.2f);
                if (i == 0) s.a = dr.from + 0.44f;
            }
            GoDownIn(w, s, front);
            Done(s);
            return u;
        }

        /// <summary>g.1 at noon: the cloths taken in (the reverse of <see cref="GalleryAir"/>: up, each lifted off the rail into the arms, in).</summary>
        public static HouseUse ClothsIn(int keeper, Vector2 at, HouseFront front, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.GalleryAir, t0, front.At(0f, 0.05f)) { holdFocus = true, p0 = front.mid, p1 = front.outward });
            var s = u.scene;
            var w = new Who(u, keeper, at);
            var hangs = new HouseThing[2];
            for (int i = 0; i < 2; i++) hangs[i] = u.Thing(HouseThingKind.Cloth).Ground(0f, RailSpot(front, i == 0 ? -1 : 1) + front.outward * (HousePieceGeo.GalleryDeep - HousePieceGeo.GalleryStand + 0.005f), G + HousePieceGeo.RailUp - 0.03f);
            GoUp(w, s, front, RailSpot(front, -1));
            for (int i = 0; i < 2; i++)
            {
                var spot = RailSpot(front, i == 0 ? -1 : 1);
                if (i == 1) w.Go(spot, spot + front.outward, Walk * 0.8f, GalleryWalkPose);
                var d = w.Do(0.8f, DrapePose, DollStyle.Stand, spot + front.outward);
                hangs[i].Held(d.from + 0.44f, w.m, HouseGrip.Hands, 0.2f);
            }
            GoDownIn(w, s, front);
            Done(s);
            return u;
        }

        /// <summary>g.4: 1–2 kids of a drinker up on the gallery (<paramref name="parent"/>, standing at <paramref name="parentRail"/>) go up, sit on the
        /// floor behind the rail (never on or over it), faces between the balusters, and wave small at people below; after 8–12 s the parent beckons
        /// and they go in. <see cref="CampScene.a"/>: sat.</summary>
        public static HouseUse GalleryKids(IReadOnlyList<int> kids, IReadOnlyList<Vector2> at, int parent, int parentRail, HouseFront front, float t0)
        {
            var u = new HouseUse(new CampScene(CampUse.GalleryKids, t0, front.At(0f, 0.05f)) { holdFocus = true, p0 = front.mid, p1 = front.outward });
            var s = u.scene;
            int n = Mathf.Min(2, Mathf.Min(kids.Count, at.Count));
            var w = new Who[n];
            float sat = 0f;
            for (int i = 0; i < n; i++)
            {
                w[i] = new Who(u, kids[i], at[i], true);
                w[i].t = 0.6f * i; if (w[i].t > 0f) s.Part(w[i].m, 0f, w[i].t, at[i], front.Door(0f), DollStyle.Stand);
                var spot = RailSpot(front, parentRail) + front.Right * (i == 0 ? 0.07f : -0.07f) + front.outward * 0.01f;
                GoUp(w[i], s, front, spot);
                sat = Mathf.Max(sat, w[i].t);
            }
            s.a = sat;
            float stay = 8f + 4f * H(kids[0], 0, 9);
            if (parent != Nobody)
            {
                var pw = new Who(u, parent, RailSpot(front, parentRail));
                pw.Do(sat + stay - 0.5f, GalleryLeanAPose, DollStyle.Stand, RailSpot(front, parentRail) + front.outward);
                pw.Do(1.2f, BeckonPose);
                pw.Do(2f, GalleryLeanAPose);
            }
            for (int i = 0; i < n; i++)
            {
                w[i].Until(sat + stay + 0.8f + 0.3f * i, GalleryKidPose, DollStyle.Sit);
                GoDownIn(w[i], s, front);
            }
            Done(s);
            return u;
        }
    }
}
