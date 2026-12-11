// #897 (docs/design/animation-specs.md B85, approved 2026-12-04): a house takes its next look in front of the Keeper. The material pile by
// the door, one person hands the new roof up a ladder, another lays it in three strips from the eave up, a brush gives the walls their
// colour, the household comes out to look. Pure builders (the #692 kit: CampScene parts and effects) plus a RoofPlan that says where the
// ladder stands, what the pile holds and where every carried bundle is at any time, so the view (CampLife, Editor phase) and AnimBench draw
// the same thing. Everything that happens to the house itself (a strip swaps, a wall panel turns, the upper storey goes up, the look is done)
// is a UpgradeFx mark: in the plan for tests and AnimBench, and as a CampFxKind.House effect for CampLife.
//
// What is built here (AnimBench first, Editor last): R.a the roofing beat, R.b tent to hut, R.c the painted band, R.d up a storey (this file);
// S.a the staged first new roof (HouseUpgradeScenes.First.cs). L.a the kids watching from the fence rides on R.a (RoofCast.kids).
// Not here: the variant picker on the sim (LookPending, IsCatchUp, LookPendingIsEraFirst), the pile's size by LookPendingSince and the
// CompletePendingLook call: CampLife's, in the Editor phase. Every number is [est] until the owner signs off the AnimLab clips.
using System.Collections.Generic;
using UnityEngine;
using static AquariumCiv.View.CampPose;
using static AquariumCiv.View.CampScenes5;

namespace AquariumCiv.View
{
    /// <summary>#897: what happens to the house in a <see cref="CampFxKind.House"/> effect (<see cref="CampFx.count"/>; the index in
    /// <see cref="CampFx.scale"/>). Appended only.</summary>
    public enum UpgradeFx
    {
        None,
        /// <summary>The ladder swung up against the eave (a Dust at its foot).</summary>
        LadderUp,
        /// <summary>An item leaves the pile (the pile shrinks by one).</summary>
        PileOff,
        /// <summary>Roof strip <c>index</c> (0 eave, 1 middle, 2 ridge) swaps: the old band goes in Chips of the old colour, the new one Pops.</summary>
        Strip,
        /// <summary>R.d: old roof band <c>index</c> pulled off (2 ridge first, then 1, then 0).</summary>
        StripOff,
        /// <summary>Wall panel <c>index</c> (0 left, 1 middle, 2 right, as the camera sees the front) starts its wipe, top to bottom.</summary>
        Panel,
        /// <summary>R.d: the upper storey: 0 the corner posts pop up, 1 the upper walls.</summary>
        Storey,
        /// <summary>CompletePendingLook(): the rest of the new look comes in under a Dust puff.</summary>
        Done,
        /// <summary>R.b: the tent's hide slumps (to 0.15 of its height over 0.8 s), then it is gone (rolled up, a pelt on the pile).</summary>
        TentSlump, TentGone,
        /// <summary>R.b: wall part <c>index</c> stands (A: a hurdle panel; C: a turf course).</summary>
        WallPart,
        /// <summary>R.b A: the daub, half <c>index</c> (0 left, 1 right).</summary>
        Daub,
        /// <summary>R.c: band arc <c>index</c> appears behind the brush.</summary>
        BandArc,
        /// <summary>R.c: the rolled pelt hung over the door; the hurdle stood on the weather side; a kid's dot on the band.</summary>
        PeltUp, HurdleUp, Dot,
        /// <summary>Town A (stone): ground-floor panel <c>index</c> tapped into stone.</summary>
        Stone,
        /// <summary>S.a: a kid drops a small bundle: it bursts in a puff.</summary>
        Drop,
    }

    /// <summary>#897: which beat a house's step plays (B85.0's picker; S.b, the camp's staged first, is R.c held: not built yet).</summary>
    public enum RoofStep { Roofing, TentToHut, CampBand, UpAStorey, FirstRoof }

    /// <summary>#897: the shape of a house as the beat sees it (from the look meshes in F:/GameDev-media/686-houses/houses.py).</summary>
    public enum RoofShape { Hut, Frame, Jetty, Stone }

    /// <summary>#897: the beat's sizes (box units, seconds). [est] until AnimLab.</summary>
    public static class RoofGeo
    {
        /// <summary>One rung (B57.d's <see cref="VillageGeo.RungUp"/>), up and down a rung, the hander's two rungs.</summary>
        public const float RungUp = VillageGeo.RungUp, ClimbPerRung = 0.25f, DownPerRung = 0.2f;
        public const int HandRungs = 2;
        /// <summary>The ladder's top over the eave's edge, its foot out per unit of height, its centre from the door.</summary>
        public const float LadderOver = 0.04f, LadderLean = 0.27f, LadderFromDoor = 0.12f;
        /// <summary>The roofer stands this far in from the gable on the ladder's side; and on the slope this far above a band's lower edge.</summary>
        public const float StandIn = 0.1f, FeetUp = 0.05f;
        /// <summary>Owner 2026-12-04: where the hammer's head lands from a tapper on the slope (the arm at <see cref="TapLow"/>, held head first):
        /// this far along the band toward the roof's middle, this many degrees to the right-arm side of straight ahead (AnimBench, measured).</summary>
        public const float TapReach = 0.2f, TapSide = 21f;
        /// <summary>The roofer's waiting spot beside the ladder's top (along, up the slope).</summary>
        public const float TakeSide = 0.075f, TakeUp = 0.05f;
        /// <summary>One strip's length in R.a and the tall ladder's height.</summary>
        public const float StripSeconds = 6f, TallLadder = 0.52f;
        /// <summary>The tap: 0.6 s each (up 0.35, down 0.15, contact 0.1), three of them; the low and high arm.</summary>
        public const float Tap = 0.6f, TapLow = 60f, TapHigh = 135f;
        /// <summary>The brush: up and down twice in 1.2 s; a panel's wipe 0.6 s behind it.</summary>
        public const float Brush = 1.2f, Wipe = 0.6f;
        /// <summary>The roofer's take of a handed-up bundle (arms x 150 → 60).</summary>
        public const float Take = 0.4f;
    }

    /// <summary>#897: a house's frame for the beat: where its camera-facing long side is, its sizes, its door and the ladder's side.
    /// The worked slope is the one over <see cref="front"/>; a fraction f of it runs from the eave's edge (0) to the ridge (1).</summary>
    public struct RoofHouse
    {
        public Vector2 centre, front;
        public float w, d, eave, rise, over, thick, doorU;
        /// <summary>The roof's lift off the wall plate past its thickness (docs/tooling.md 2026-12-04: the builders lift every roof by
        /// <c>t + h * 0.02 / (d/2)</c> so the plates never poke through): <c>rise * 0.02 / Half</c> for a house drawn by the game's looks
        /// (<see cref="HouseLookFrames"/>); 0 for the AnimBench shapes of <see cref="Of"/> (the approved clips).</summary>
        public float lift;
        /// <summary>The ladder's side along the front (+1 or −1).</summary>
        public int side;
        /// <summary>Along the front, left to right as the camera sees it.</summary>
        public Vector2 Along => new Vector2(-front.y, front.x);
        public float Half => d * 0.5f;
        /// <summary>From the ridge line out to the eave's edge, on the ground.</summary>
        public float Run => Half + over;
        public Vector2 Ground(float u, float outFromWall) => centre + front * (Half + outFromWall) + Along * u;
        /// <summary>The roof's top surface at fraction <paramref name="f"/> up the worked slope.</summary>
        public float TopY(float f) => eave + thick + lift + rise * (1f - (1f - f) * Run / Half);
        public Vector2 RoofXZ(float u, float f) => centre + front * (Run * (1f - f)) + Along * u;
        public Vector3 Roof(float u, float f) { var p = RoofXZ(u, f); return new Vector3(p.x, TopY(f), p.y); }
        public float EdgeY => TopY(0f);
        public float RidgeY => eave + thick + lift + rise;
        public float LadderU => Mathf.Clamp(doorU + side * RoofGeo.LadderFromDoor, -w * 0.5f + 0.03f, w * 0.5f - 0.03f);
        public float LadderTopY => EdgeY + RoofGeo.LadderOver;
        public int Rungs => Mathf.Max(1, Mathf.CeilToInt(EdgeY / RoofGeo.RungUp - 0.15f));
        public float LadderOut => over + LadderTopY * RoofGeo.LadderLean;
        public Vector2 LadderFoot => Ground(LadderU, LadderOut);
        public Vector2 LadderTopXZ => Ground(LadderU, over);
        /// <summary>Where a climber stands at rung height <paramref name="y"/> (on the ladder, a body's depth out from it).</summary>
        public Vector2 OnLadder(float y) => Vector2.Lerp(LadderFoot, LadderTopXZ, Mathf.Clamp01(y / LadderTopY)) + front * 0.035f;
        /// <summary>The roofer's working spot on band <paramref name="band"/> (u, f).</summary>
        public float StandU => side * (w * 0.5f - RoofGeo.StandIn);
        public float BandF(int band) => band / 3f + RoofGeo.FeetUp;
        public float TakeU => LadderU - side * RoofGeo.TakeSide;
        /// <summary>The pile: beside the door on the ladder's side, at the ladder's foot, off the wall.</summary>
        public Vector2 PileAt => Ground(LadderU + side * 0.1f, 0.09f);
        public Vector2 DoorAt => Ground(doorU, 0f);
        public Vector2 ToCam => front;
        /// <summary>Wall panel <paramref name="i"/>'s middle along the front (0 left, 1 middle, 2 right).</summary>
        public float PanelU(int i) => (i - 1) * w / 3f;

        public static RoofHouse Of(RoofShape shape, Vector2 centre, Vector2 front, int side = 1)
        {
            var h = new RoofHouse { centre = centre, front = Unit(front, Vector2.down), side = side >= 0 ? 1 : -1 };
            switch (shape)
            {   // houses.py v1_wattle, v2_frame, t1_jetty, t2_stone
                case RoofShape.Hut: h.w = 0.44f; h.d = 0.32f; h.eave = 0.22f; h.rise = 0.3f; h.over = 0.06f; h.thick = 0.05f; h.doorU = 0.08f; break;
                case RoofShape.Frame: h.w = 0.48f; h.d = 0.34f; h.eave = 0.3f; h.rise = 0.27f; h.over = 0.075f; h.thick = 0.045f; h.doorU = 0.1f; break;
                case RoofShape.Jetty: h.w = 0.46f; h.d = 0.375f; h.eave = 0.48f; h.rise = 0.25f; h.over = 0.05f; h.thick = 0.03f; h.doorU = 0.1f; break;
                default: h.w = 0.5f; h.d = 0.36f; h.eave = 0.48f; h.rise = 0.31f; h.over = 0.045f; h.thick = 0.028f; h.doorU = 0.1f; break;
            }
            return h;
        }
    }

    /// <summary>#897: where a carried thing is for a while: on the pile, in a member's hands, passed from one to another (an arc), laid down.</summary>
    public enum RoofLegKind { Pile, Held, Pass, Laid }

    public struct RoofLeg
    {
        public float from, to;
        public RoofLegKind kind;
        /// <summary>Held: who holds it. Pass: who gives it (<see cref="toMember"/> takes it).</summary>
        public int member, toMember;
        /// <summary>Laid / Pile: where it lies (x, height, z).</summary>
        public Vector3 at;
        /// <summary>Pass: the arc's height.</summary>
        public float h;
    }

    /// <summary>#897: one bundle (straw, a shingle stack, tiles, a timber, a hurdle, a turf square) from the pile to the roof.</summary>
    public sealed class RoofItem
    {
        public readonly List<RoofLeg> legs = new();
        /// <summary>Drawn at this scale (a kid's small bundle 0.6).</summary>
        public float scale = 1f;
        /// <summary>What it is (0 the step's roofing, 1 a timber, 2 a hurdle panel, 3 a turf square, 4 the rolled tent).</summary>
        public int kind;
        public float End => legs.Count > 0 ? legs[legs.Count - 1].to : 0f;
        public bool At(float t, out RoofLeg leg)
        {
            foreach (var l in legs) if (t >= l.from && t < l.to) { leg = l; return true; }
            leg = default; return false;
        }
    }

    public struct HouseMark { public float time; public UpgradeFx what; public int index; }

    /// <summary>#897: a hit in the beat (the third tap, a brush's first stroke) and what it is aimed at (a strip, a panel, a post).</summary>
    public struct RoofHit { public int member; public float time, len; public UpgradeFx what; public int index; public Vector3 at; }

    /// <summary>#897: everything the view draws besides the people: the house's frame, the ladder, the pile, the carried bundles, the marks.</summary>
    public sealed class RoofPlan
    {
        public RoofStep step;
        public RoofHouse house;
        /// <summary>R.d: the house as it ends (the two-storey frame the new roof goes on). Else the same as <see cref="house"/>.</summary>
        public RoofHouse after;
        public int roofer = -1, hander = -1;
        /// <summary>The ladder: lifted off the pile at <see cref="ladderLift"/>, leaning at the eave from <see cref="ladderUp"/> (it stays).</summary>
        public float ladderLift = -1f, ladderUp = -1f;
        public float ladderTopY;
        public Vector2 ladderFoot, ladderTop;
        /// <summary>Where the pile stands, and where the ladder lies before it is lifted (on the pile, or by the house in S.a).</summary>
        public Vector2 pileAt, ladderLies;
        public int pileStart;
        public readonly List<RoofItem> items = new();
        public readonly List<HouseMark> marks = new();
        public readonly List<RoofHit> hits = new();
        public float doneAt = -1f;

        public RoofPlan(RoofStep step, RoofHouse house) { this.step = step; this.house = house; after = house; }

        /// <summary>How many marks of <paramref name="what"/> have happened by <paramref name="t"/>.</summary>
        public int Count(UpgradeFx what, float t) { int n = 0; foreach (var m in marks) if (m.what == what && m.time <= t) n++; return n; }
        /// <summary>When the mark <paramref name="what"/> <paramref name="index"/> happens (−1: never).</summary>
        public float When(UpgradeFx what, int index = 0) { foreach (var m in marks) if (m.what == what && m.index == index) return m.time; return -1f; }
        /// <summary>Items still on the pile at <paramref name="t"/>.</summary>
        public int PileAt(float t)
        {
            int n = 0;
            foreach (var it in items) if (it.legs.Count > 0 && it.legs[0].kind == RoofLegKind.Pile && t >= it.legs[0].from && t < it.legs[0].to) n++;
            return n;
        }

        /// <summary>A new strip's pop: 0.9 → 1.06 → 1 over this long (B85.2 R.a 2, <c>Back</c> 0.35 s).</summary>
        public const float PopSeconds = 0.35f;

        /// <summary>The strip's scale <paramref name="since"/> seconds into its pop.</summary>
        public static float PopScale(float since)
        {
            float u = Mathf.Clamp01(since / PopSeconds);
            return u < 0.6f ? Mathf.Lerp(0.9f, 1.06f, u / 0.6f) : Mathf.Lerp(1.06f, 1f, (u - 0.6f) / 0.4f);
        }

        /// <summary>What of the house's insides shows at <paramref name="t"/> (owner 2026-12-04: an opened house shows rafters over a dark inside,
        /// never an empty shell). R.d: the old roof's bands come off ridge to eave onto bare rafters; the corner posts take the old rafters
        /// away and leave the upper floor (dark boards at the old eave); the upper walls bring the new roof's bare rafters, covered strip by
        /// strip. R.b: the floor and the walls' inner faces while the walls rise, then the bare rafters over a dark attic until the strips are
        /// on. R.a and S.a: only under a strip while it pops in.</summary>
        public HouseShell Shell(float t)
        {
            var sh = new HouseShell { popBand = -1, popScale = 1f, roof = 1 };
            if (step == RoofStep.CampBand) { sh.roof = 0; return sh; }
            int strips = Count(UpgradeFx.Strip, t);
            if (strips > 0)
            {
                float since = t - When(UpgradeFx.Strip, strips - 1);
                if (since < PopSeconds) { sh.popBand = strips - 1; sh.popScale = PopScale(since); }
            }
            int bare = 0;
            bool floorOnly = false, upperFloor = false;
            switch (step)
            {
                case RoofStep.UpAStorey:
                    int storey = Count(UpgradeFx.Storey, t);
                    if (storey == 0) { int off = Count(UpgradeFx.StripOff, t); for (int k = 3 - off; k < 3; k++) bare |= 1 << k; }
                    else if (storey == 1) { sh.roof = 0; upperFloor = true; }
                    else { sh.roof = 2; for (int k = strips; k < 3; k++) bare |= 1 << k; }
                    break;
                case RoofStep.TentToHut:
                    int walls = Count(UpgradeFx.WallPart, t);
                    if (walls >= 3) for (int k = strips; k < 3; k++) bare |= 1 << k;
                    else { sh.roof = 0; floorOnly = walls > 0; }
                    break;
            }
            if (sh.popBand >= 0 && sh.roof != 0) bare |= 1 << sh.popBand;
            sh.rafters = sh.roof != 0 ? bare : 0;
            sh.inside = sh.rafters != 0 || upperFloor ? HouseInside.Attic : floorOnly ? HouseInside.Floor : HouseInside.None;
            return sh;
        }
    }

    /// <summary>#897: the dark inside an opened house shows (the view's house meshes provide both layers under every roof).</summary>
    public enum HouseInside
    {
        None,
        /// <summary>A dark ceiling at the wall plate (the boards of the floor above) and dark fill under the roof (the back slope's underside,
        /// the gables' inner faces).</summary>
        Attic,
        /// <summary>No roof frame yet (R.b's walls rising): the dark floor and the walls' inner faces.</summary>
        Floor,
    }

    /// <summary>#897: the house's insides at a moment (<see cref="RoofPlan.Shell"/>).</summary>
    public struct HouseShell
    {
        /// <summary>Which bands of the standing roof's camera-facing slope show bare rafters and battens (bit k: band k, 0 the eave).</summary>
        public int rafters;
        /// <summary>The roof frame standing: 0 none, 1 the house's own (R.d: the old one), 2 R.d's new roof at the upper eave.</summary>
        public int roof;
        public HouseInside inside;
        /// <summary>The strip popping in (−1 none) and its scale; the rafters and the inside show under it.</summary>
        public int popBand;
        public float popScale;
        public bool Open => rafters != 0 || inside != HouseInside.None;
    }

    /// <summary>#897: who plays the beat and where they start. Keys are people keys (CampScene.Add).</summary>
    public sealed class RoofCast
    {
        public int roofer, hander = VillageScenes.Nobody;
        public Vector2 rooferAt, handerAt;
        /// <summary>The household at home (head first; up to 3): they come out of the door at the done beat.</summary>
        public readonly List<int> household = new();
        public readonly List<bool> householdKid = new();
        /// <summary>L.a: kids watching from the fence (they start on its top rail).</summary>
        public readonly List<int> kids = new();
        public readonly List<Vector2> kidSeats = new();
        public Vector2 fenceFace;
        public float fenceTop = VillageGeo.FenceTop;
        /// <summary>S.a: the neighbours in the line, the line's kids, the eldest (start spots).</summary>
        public readonly List<int> neighbours = new();
        public readonly List<Vector2> neighboursAt = new();
        public readonly List<int> lineKids = new();
        public readonly List<Vector2> lineKidsAt = new();
        public int eldest = VillageScenes.Nobody;
        public Vector2 eldestAt;
        /// <summary>R.c: a kid of the household near the tent who adds a dot (Nobody: none).</summary>
        public int dotKid = VillageScenes.Nobody;
        public Vector2 dotKidAt;
        /// <summary>Hash for the 1-in-2 choices (S.a's dropped bundle).</summary>
        public int seed;
    }

    public static partial class HouseUpgradeScenes
    {
        const int Nobody = VillageScenes.Nobody;

        // ================================================================== the actor: one member's timeline, in order
        /// <summary>One member's timeline built in order: where they are (ground point and height above the ground) and the clock.</summary>
        sealed class Doer
        {
            readonly CampScene s;
            public readonly int m;
            public Vector2 at;
            public float y, t;
            public Doer(CampScene s, int key, Vector2 at, float t = 0f) { this.s = s; m = s.Add(key); this.at = at; this.t = t; }

            /// <summary>Walk on the ground to <paramref name="to"/>.</summary>
            public CampPart WalkTo(Vector2 to, float speed = Walk, PropKind prop = PropKind.None, PropSlot slot = PropSlot.Hand, bool run = false, CampPoseFn pose = null)
            {
                float len = WalkTime(at, to, speed);
                var p = s.Part(m, t, t + len, to, to + (to - at), DollStyle.Stand, pose, prop, speed);
                p.run = run; p.slot = slot; if (pose != null) p.poseWalking = true;
                at = to; t += len; y = 0f;
                return p;
            }

            // The height goes in DollPose.lift (box units, not scaled by the doll, and not blended: PeopleView's style blend starts from the last
            // pose, so a height in offset was counted twice for 0.1 s at each walk-to-stand change: the roofer popped up half a house).
            /// <summary>Stay put for <paramref name="len"/> s doing <paramref name="pose"/> (laid over the height they stand at).</summary>
            public CampPart Do(float len, Vector2 face, CampPoseFn pose = null, PropKind prop = PropKind.None, DollStyle style = DollStyle.Stand, PropSlot slot = PropSlot.Hand)
            {
                float hy = y;
                CampPoseFn fn = hy > 1e-4f || pose != null ? (ref DollPose p, float u, float l) => { p.lift += hy; pose?.Invoke(ref p, u, l); } : null;
                var part = s.Part(m, t, t + len, at, face, style, fn, prop, 0.3f);
                part.slot = slot;
                t += len;
                return part;
            }

            /// <summary>Move in a straight line to <paramref name="to"/> at height <paramref name="y1"/> over <paramref name="len"/> s (a climb, a shuffle,
            /// a step onto the roof): the ground point and the height go together, linearly, so the feet stay on the rung or the slope.</summary>
            public CampPart Move(Vector2 to, float y1, float len, Vector2 face, CampPoseFn pose = null, PropKind prop = PropKind.None, PropSlot slot = PropSlot.Hand)
            {
                float y0 = y, dist = (to - at).magnitude;
                CampPoseFn fn = (ref DollPose p, float u, float l) => { p.lift += Mathf.Lerp(y0, y1, Mathf.Clamp01(u / Mathf.Max(1e-4f, l))); pose?.Invoke(ref p, u, l); };
                var part = s.Part(m, t, t + len, to, face, DollStyle.Stand, fn, prop, Mathf.Max(0.01f, dist / len + 1e-3f));
                part.poseWalking = true; part.slot = slot;
                at = to; y = y1; t += len;
                return part;
            }

            public void Until(float time, Vector2 face, CampPoseFn pose = null, PropKind prop = PropKind.None, DollStyle style = DollStyle.Stand)
            {
                if (time > t + 1e-3f) Do(time - t, face, pose, prop, style);
            }
        }

        static void Mark(CampScene s, RoofPlan plan, float t, UpgradeFx what, int index, Vector3 at)
        {
            plan.marks.Add(new HouseMark { time = t, what = what, index = index });
            s.Fx(t, CampFxKind.House, at, index, (int)what);
        }

        // ================================================================== poses
        /// <summary>B85.2 N <c>RoofStand</c>: on the slope, lean +12 into it, knees bent (squash 0.9), the near arm down on the roof (x 40).
        /// The height is the caller's (<see cref="Doer"/>: the slope's surface where they stand).</summary>
        public static void RoofStandPose(ref DollPose p, float t, float len)
        {
            p.lean += 12f; p.squash = Mathf.Min(p.squash, 0.9f);
            p.armL = new Vector3(40f, 0f, -16f);
        }

        /// <summary>The climb (B57.d's arms x 120, alternating a little per rung, one rung every <paramref name="per"/> s).</summary>
        static CampPoseFn ClimbPose(float per) => (ref DollPose p, float t, float len) =>
        {
            float a = Mathf.Sin(t / per * Mathf.PI) * 14f;
            p.armL = new Vector3(120f + a, 0f, -14f); p.armR = new Vector3(120f - a, 0f, 14f);
        };

        /// <summary>The three taps (B57.d, on the roof): each 0.6 s, the hammer up (0.35 s), down (0.15 s), the contact held 0.1 s; the hit on
        /// the last contact. Over <see cref="RoofStandPose"/>.</summary>
        public static void TapsPose(ref DollPose p, float t, float len)
        {
            RoofStandPose(ref p, t, len);
            int k = Mathf.Min(2, Mathf.FloorToInt(t / RoofGeo.Tap));
            float w = t - k * RoofGeo.Tap;
            float a = w < 0.35f ? Mathf.Lerp(RoofGeo.TapLow, RoofGeo.TapHigh, Smooth(w / 0.35f)) : w < 0.5f ? Mathf.Lerp(RoofGeo.TapHigh, RoofGeo.TapLow, (w - 0.35f) / 0.15f) : RoofGeo.TapLow;
            if (k == 0 && w < 0.35f) a = Mathf.Lerp(80f, RoofGeo.TapHigh, Smooth(w / 0.35f)); // from the lay's arms
            p.armR = new Vector3(a, 0f, 10f);
            p.lean += 6f * (w >= 0.35f && w < 0.6f ? 1f : 0f);
            if (k == 2 && w >= 0.5f) p.hit = 1f;
        }

        /// <summary>The lay: lean +20, both arms push the bundle out onto the roof (x 70 → 100), 0.5 s.</summary>
        static void LayPose(ref DollPose p, float t, float len)
        {
            RoofStandPose(ref p, t, len);
            float k = In(t, 0f, len * 0.7f);
            p.lean += 20f * Bump(t, 0f, len);
            p.armL = Lerp(new Vector3(80f, 0f, -12f), new Vector3(100f, 0f, -10f), k); p.armR = Lerp(new Vector3(80f, 0f, 12f), new Vector3(100f, 0f, 10f), k);
        }

        /// <summary>The take: both arms reach down-forward (x 60) to the hand-up, then bring it in to the chest (x 85).</summary>
        static void TakePose(ref DollPose p, float t, float len)
        {
            RoofStandPose(ref p, t, len);
            float r = In(t, 0f, 0.2f), back = In(t, len * 0.5f, len * 0.5f);
            var reach = Lerp(new Vector3(40f, 0f, 14f), new Vector3(60f, 0f, 12f), r);
            p.armR = Lerp(reach, new Vector3(85f, 0f, 12f), back); p.armL = Lerp(new Vector3(reach.x, 0f, -reach.z), new Vector3(85f, 0f, -12f), back);
            p.lean += 14f * r * (1f - back);
        }

        /// <summary>Holding a bundle at the chest (arms x 85).</summary>
        static void HoldPose(ref DollPose p, float t, float len) { p.armL = new Vector3(85f, 0f, -12f); p.armR = new Vector3(85f, 0f, 12f); }

        /// <summary>The hand-up (B7.b upward): both arms rise to x 160 with the bundle (0.3 s), held a beat while it's taken.</summary>
        public static void HandUpPose(ref DollPose p, float t, float len)
        {
            float k = In(t, 0f, 0.3f);
            p.armL = Lerp(new Vector3(85f, 0f, -12f), new Vector3(160f, 0f, -8f), k); p.armR = Lerp(new Vector3(85f, 0f, 12f), new Vector3(160f, 0f, 8f), k);
            p.offset.y += 0.01f * k;
        }

        /// <summary>The lift off the pile: lean 30, both hands down (x 30), up to the chest by the end (0.8 s).</summary>
        static void LiftPose(ref DollPose p, float t, float len)
        {
            float down = Bump(t, 0f, len * 1.1f), up = In(t, len * 0.55f, len * 0.4f);
            p.lean += 30f * down; p.squash = Mathf.Min(p.squash, 1f - 0.1f * down);
            p.armL = Lerp(new Vector3(30f, 0f, -12f), new Vector3(85f, 0f, -12f), up); p.armR = Lerp(new Vector3(30f, 0f, 12f), new Vector3(85f, 0f, 12f), up);
        }

        /// <summary>Holding the ladder's foot steady (both hands on a rail, x 75).</summary>
        static void SteadyPose(ref DollPose p, float t, float len) { p.armL = new Vector3(75f, 0f, -6f); p.armR = new Vector3(75f, 0f, 6f); p.lean += 4f; }

        /// <summary>The brush loop (N): up and down twice per panel (arm x 90 → 150 → 90, 1.2 s). The hit (the brush on the wall) is the first
        /// stroke's top when <paramref name="hit"/>.</summary>
        public static CampPoseFn BrushPose(bool hit) => (ref DollPose p, float t, float len) =>
        {
            float w = Mathf.Repeat(t, RoofGeo.Brush * 0.5f) / (RoofGeo.Brush * 0.5f);
            p.armR = new Vector3(90f + 60f * Mathf.Sin(w * Mathf.PI), 0f, 8f);
            p.armL = new Vector3(20f, 0f, -18f);
            p.lean += 6f;
            if (hit && t >= 0.27f && t < 0.37f) p.hit = 1f;
        };

        /// <summary>The dip in the bucket (arm x 40, a lean, 0.4 s).</summary>
        static void DipPose(ref DollPose p, float t, float len) { float k = Bump(t, 0f, len); p.lean += 26f * k; p.squash = 1f - 0.08f * k; p.armR = Lerp(p.armR, new Vector3(40f, 0f, 8f), k); }

        /// <summary>A look up at the roof (head back: lean −14), arms easy.</summary>
        static void LookUpPose(ref DollPose p, float t, float len) { p.lean -= 14f * In(t, 0f, 0.3f); }

        /// <summary>A cheer: arms up x 170, a bounce of 0.03 u, 0.5 s.</summary>
        static void CheerPose(ref DollPose p, float t, float len)
        {
            float k = Bump(t, 0f, 0.5f);
            p.armL = Lerp(p.armL, new Vector3(170f, 0f, -20f), k); p.armR = Lerp(p.armR, new Vector3(170f, 0f, 20f), k);
            p.offset.y += 0.03f * k;
        }

        /// <summary>One clap (B2.e's end clap): hands meet twice in 1 s.</summary>
        static void ClapOncePose(ref DollPose p, float t, float len)
        {
            float c = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f)) * (1f - In(t, len - 0.2f, 0.2f));
            p.armL = new Vector3(80f, 0f, 24f - 34f * c); p.armR = new Vector3(80f, 0f, -24f + 34f * c);
        }

        /// <summary>The pull (R.d): arms x 150 → 60, a lean back at the end.</summary>
        static void PullPose(ref DollPose p, float t, float len)
        {
            RoofStandPose(ref p, t, len);
            float k = In(t, len * 0.3f, len * 0.4f);
            p.armL = Lerp(new Vector3(150f, 0f, -10f), new Vector3(60f, 0f, -14f), k); p.armR = Lerp(new Vector3(150f, 0f, 10f), new Vector3(60f, 0f, 14f), k);
            p.lean -= 14f * Bump(t, len * 0.4f, len * 0.5f);
        }

        static Vector3 G3(Vector2 p, float h) => new Vector3(p.x, h, p.y);

        // ================================================================== the shared pieces of R.a, R.b, R.d and S.a
        /// <summary>R.a 1: the hander walks to the pile, lifts the ladder off it (0.7 s, lean 20) and swings it up against the eave (0.5 s,
        /// <see cref="UpgradeFx.LadderUp"/>), then steadies its foot. Returns when the ladder stands.</summary>
        static float SetLadder(CampScene s, RoofPlan plan, Doer h, RoofHouse house)
        {
            var atPile = plan.ladderLies + house.front * 0.07f;
            if ((h.at - atPile).magnitude > 0.01f) h.WalkTo(atPile);
            plan.ladderLift = h.t;
            h.Do(0.7f, plan.ladderLies, (ref DollPose p, float u, float l) => { FiddleHandsPose(ref p, u, l); p.lean += 20f * Bump(u, 0f, l); });
            var foot = SteadyAt(house);
            h.Move(foot, 0f, 0.5f, house.LadderTopXZ, (ref DollPose p, float u, float l) =>
            {
                float k = In(u, 0f, l);
                p.armL = Lerp(new Vector3(90f, 0f, -10f), new Vector3(150f, 0f, -6f), k); p.armR = Lerp(new Vector3(90f, 0f, 10f), new Vector3(150f, 0f, 6f), k);
            });
            plan.ladderUp = h.t;
            Mark(s, plan, h.t, UpgradeFx.LadderUp, 0, G3(house.LadderFoot, 0f));
            s.Fx(h.t, CampFxKind.Dust, G3(house.LadderFoot, 0.01f), 0.5f, 3);
            h.Do(0.3f, house.LadderTopXZ, SteadyPose);
            return h.t;
        }

        /// <summary>Where the hander steadies the ladder: beside its foot on the gable's side, so the climber is not hidden.</summary>
        static Vector2 SteadyAt(RoofHouse house) => house.LadderFoot + house.Along * (house.side * 0.065f) + house.front * 0.02f;

        /// <summary>Climb from rung height <c>d.y</c> to <paramref name="y1"/> on the ladder, <paramref name="per"/> s a rung.</summary>
        static void Climb(Doer d, RoofHouse house, float y1, float per, PropKind prop = PropKind.None, CampPoseFn over = null)
        {
            int rungs = Mathf.Max(1, Mathf.RoundToInt(Mathf.Abs(y1 - d.y) / RoofGeo.RungUp));
            var climb = ClimbPose(per);
            d.Move(house.OnLadder(y1), y1, rungs * per, house.LadderTopXZ - house.front * 0.2f, (ref DollPose p, float u, float l) => { climb(ref p, u, l); over?.Invoke(ref p, u, l); }, prop);
        }

        /// <summary>From the top of the ladder sideways onto the slope at (u, f): 0.4 s, a small bounce as the feet land.</summary>
        static void StepOnto(Doer d, RoofHouse house, float u, float f)
        {
            var face = house.RoofXZ(u, 1f);
            d.Move(house.RoofXZ(u, f), house.TopY(f), 0.4f, face, (ref DollPose p, float t, float l) =>
            {
                p.offset.y += 0.012f * Bump(t, l * 0.55f, l * 0.45f) - 0.008f * Bump(t, l * 0.8f, l * 0.2f);
                p.armL = new Vector3(60f, 0f, -30f); p.armR = new Vector3(60f, 0f, 30f);
            });
        }

        /// <summary>Two small steps on the slope (0.5 s) to (u, f).</summary>
        static void Shuffle(Doer d, RoofHouse house, float u, float f, float len = 0.5f, PropKind prop = PropKind.None, bool holding = false)
        {
            var face = house.RoofXZ(u, 1f);
            d.Move(house.RoofXZ(u, f), house.TopY(f), len, face, (ref DollPose p, float t, float l) =>
            {
                RoofStandPose(ref p, t, l);
                p.offset.y += 0.008f * Mathf.Abs(Mathf.Sin(t / l * Mathf.PI * 2f));
                if (holding) HoldPose(ref p, t, l);
            }, prop);
        }

        /// <summary>The roofer up the ladder onto the slope's waiting spot beside its top. Returns when they stand there.</summary>
        static float RooferUp(Doer r, RoofHouse house, float from)
        {
            r.WalkTo(house.LadderFoot + house.front * 0.04f);
            r.Until(from, house.LadderTopXZ);
            r.Move(house.OnLadder(0f), 0f, 0.15f, house.LadderTopXZ);
            Climb(r, house, house.Rungs * RoofGeo.RungUp, RoofGeo.ClimbPerRung);
            StepOnto(r, house, house.TakeU, RoofGeo.TakeUp);
            return r.t;
        }

        /// <summary>Down: shuffle to the ladder's top, climb down (0.2 s a rung), step off. The ladder stays.</summary>
        static void RooferDown(Doer r, RoofHouse house)
        {
            Shuffle(r, house, house.TakeU, RoofGeo.TakeUp);
            r.Move(house.OnLadder(house.Rungs * RoofGeo.RungUp), house.Rungs * RoofGeo.RungUp, 0.35f, house.LadderTopXZ, ClimbPose(0.35f));
            Climb(r, house, 0f, RoofGeo.DownPerRung);
            r.WalkTo(house.LadderFoot + house.front * 0.08f + house.Along * (-house.side * 0.06f));
        }

        static RoofItem PileItem(RoofPlan plan, int slot, int kind = 0)
        {
            var it = new RoofItem { kind = kind };
            var spot = plan.pileAt + plan.house.Along * ((slot % 3 - 1) * 0.03f);
            it.legs.Add(new RoofLeg { kind = RoofLegKind.Pile, from = -1f, to = 1e6f, at = G3(spot, 0.04f + 0.02f * (slot / 3)) });
            plan.items.Add(it);
            return it;
        }

        /// <summary>The item leaves the pile into a member's hands at <paramref name="t"/>.</summary>
        static void Lift(CampScene s, RoofPlan plan, RoofItem it, int member, float t)
        {
            var l0 = it.legs[0]; l0.to = t; it.legs[0] = l0;
            it.legs.Add(new RoofLeg { kind = RoofLegKind.Held, from = t, to = 1e6f, member = member });
            Mark(s, plan, t, UpgradeFx.PileOff, plan.Count(UpgradeFx.PileOff, 1e6f), l0.at);
        }

        /// <summary>From the holder's hands to <paramref name="to"/>'s over [<paramref name="a"/>, <paramref name="b"/>].</summary>
        static void Pass(RoofItem it, int to, float a, float b, float h = 0.03f)
        {
            var last = it.legs[it.legs.Count - 1]; int from = last.member; last.to = a; it.legs[it.legs.Count - 1] = last;
            it.legs.Add(new RoofLeg { kind = RoofLegKind.Pass, from = a, to = b, member = from, toMember = to, h = h });
            it.legs.Add(new RoofLeg { kind = RoofLegKind.Held, from = b, to = 1e6f, member = to });
        }

        /// <summary>Laid at <paramref name="at"/> from <paramref name="t"/> until <paramref name="gone"/> (it becomes the strip).</summary>
        static void Lay(RoofItem it, Vector3 at, float t, float gone)
        {
            var last = it.legs[it.legs.Count - 1]; last.to = t; it.legs[it.legs.Count - 1] = last;
            it.legs.Add(new RoofLeg { kind = RoofLegKind.Laid, from = t, to = gone, at = at });
        }

        /// <summary>The roofer at band <paramref name="band"/>'s spot lays what they hold (0.5 s, a Jolt) and taps three times (the hit on the
        /// third: the strip swaps). Returns the swap's time. <paramref name="laid"/>: the items they hold, laid on the band.</summary>
        static float LayAndTap(CampScene s, RoofPlan plan, Doer r, RoofHouse house, int band, IList<RoofItem> laid)
        {
            // owner 2026-12-04 (the head strikes): a hammer held head first reaches ~0.2 u, so the roofer turns across the slope and lays and
            // taps beside them, toward the roof's middle, on the level line of their own band (any pitch: the head lands at the feet's height)
            var tapXZ = r.at - house.Along * (house.side * RoofGeo.TapReach);
            var tapAt = new Vector3(tapXZ.x, house.TopY(house.BandF(band)), tapXZ.y);
            StrikeStand(tapXZ, r.at - tapXZ, RoofGeo.TapReach, RoofGeo.TapSide, out var face);
            r.Do(0.5f, face, LayPose);
            float layT = r.t - 0.1f;
            s.Fx(layT, CampFxKind.Jolt, tapAt, 0.4f);
            float tapsFrom = r.t;
            r.Do(3 * RoofGeo.Tap, face, TapsPose, PropKind.Hammer);
            float swap = tapsFrom + 2 * RoofGeo.Tap + 0.5f;
            for (int i = 0; i < 3; i++) s.Fx(tapsFrom + i * RoofGeo.Tap + 0.5f, CampFxKind.Chips, tapAt, 0.45f, 3);
            foreach (var it in laid) Lay(it, tapAt + new Vector3(0f, 0.01f, 0f), layT, swap);
            Mark(s, plan, swap, UpgradeFx.Strip, band, tapAt);
            plan.hits.Add(new RoofHit { member = r.m, time = swap, len = 0.1f, what = UpgradeFx.Strip, index = band, at = tapAt });
            return swap;
        }

        /// <summary>R.a 2–4 (one strip): the hander lifts an item off the pile (0.8 s), climbs two rungs (0.7 s), hands it up (0.4 s); the roofer
        /// takes it, shuffles up to the band, lays it, taps three times → the strip swaps; then shuffles back to the ladder's top. The hander climbs
        /// down during the taps. Both start at <paramref name="s0"/>. Returns the strip's swap time.</summary>
        static float Strip(CampScene s, RoofPlan plan, Doer h, Doer r, RoofHouse house, int band, float s0, bool last, int handRungs = RoofGeo.HandRungs)
        {
            var it = NextOnPile(plan);
            float up = HandUp(s, plan, h, r, house, it, s0, handRungs * RoofGeo.RungUp);
            // the roofer: waits beside the ladder's top, takes it (0.4 s), up to the band, lays, taps
            var tface = house.OnLadder(handRungs * RoofGeo.RungUp);
            r.Until(up + 0.1f, tface, RoofStandPose);
            r.Do(RoofGeo.Take, tface, TakePose);
            if (band > 0 || (r.at - house.RoofXZ(house.StandU, house.BandF(0))).magnitude > 0.01f) Shuffle(r, house, house.StandU, house.BandF(band), band > 0 ? 0.5f : 0.35f, PropKind.None, true);
            float swap = LayAndTap(s, plan, r, house, band, new[] { it });
            r.Do(0.15f, house.RoofXZ(house.StandU, 1f), RoofStandPose);
            if (!last) Shuffle(r, house, house.TakeU, RoofGeo.TakeUp, 0.5f);
            return swap;
        }

        /// <summary>R.a 2's hander: at the pile lean 30 and lift an item (0.8 s, it pops off the pile into the hands), to the ladder, climb to
        /// <paramref name="rungY"/> (0.3 s a rung), hand it up (arms x 160, 0.4 s: it jumps to <paramref name="r"/>'s hands), climb down during the
        /// taps, back to steady the ladder. Starts at <paramref name="s0"/>; returns when the hand-up starts.</summary>
        static float HandUp(CampScene s, RoofPlan plan, Doer h, Doer r, RoofHouse house, RoofItem it, float s0, float rungY)
        {
            var spot = new Vector2(it.legs[0].at.x, it.legs[0].at.z);
            var atPile = spot + house.front * 0.07f;
            var foot = house.LadderFoot + house.front * 0.04f;
            h.Until(s0, house.LadderTopXZ, SteadyPose);
            if ((h.at - atPile).magnitude > 0.02f) h.WalkTo(atPile);
            h.Do(0.8f, spot, LiftPose);
            Lift(s, plan, it, h.m, h.t - 0.3f);
            h.WalkTo(foot, Walk, PropKind.None, PropSlot.Hand, false, HoldPose);
            h.Move(house.OnLadder(0f), 0f, 0.1f, house.LadderTopXZ, HoldPose);
            Climb(h, house, rungY, 0.3f, PropKind.None, (ref DollPose p, float u, float l) => { p.armR = new Vector3(85f, 0f, 12f); });
            float up = h.t;
            h.Do(0.5f, house.LadderTopXZ, HandUpPose);
            Pass(it, r.m, up + 0.3f, up + 0.42f, 0.02f);
            h.Do(0.2f, house.LadderTopXZ, (ref DollPose p, float u, float l) => { p.armL = new Vector3(120f, 0f, -14f); p.armR = new Vector3(120f, 0f, 14f); });
            Climb(h, house, 0f, RoofGeo.DownPerRung);
            h.WalkTo(atPile); // straight back to the pile for the next one
            return up;
        }

        /// <summary>The next item still on the pile (the pile's items are made with <see cref="Pile"/>).</summary>
        static RoofItem NextOnPile(RoofPlan plan, int kind = 0)
        {
            foreach (var it in plan.items) if (it.legs.Count == 1 && it.legs[0].kind == RoofLegKind.Pile && it.kind == kind) return it;
            return PileItem(plan, plan.items.Count);
        }

        /// <summary>The pile's items at the start (B85.1: full, four for an ordinary beat).</summary>
        static void Pile(RoofPlan plan, int n, int kind = 0)
        {
            for (int i = 0; i < n; i++) PileItem(plan, plan.items.Count, kind);
            plan.pileStart = plan.items.Count;
        }

        /// <summary>R.a 6, the walls: the brush (N: the brush loop) dips and paints the three front panels left to right, each panel's colour wiping
        /// top to bottom behind it. <paramref name="panels"/>: which panels this brusher does, in order. Returns the end.</summary>
        static float Walls(CampScene s, RoofPlan plan, Doer b, RoofHouse house, IList<int> panels, float from, bool dip = true, float per = RoofGeo.Brush, int marked = 3, float shift = 0f)
        {
            b.Until(from, house.DoorAt);
            var bucket = house.Ground(house.PanelU(panels[0]) + shift - 0.05f, 0.05f);
            if (dip)
            {
                b.WalkTo(house.Ground(house.PanelU(panels[0]) + shift, 0.08f), Walk, PropKind.Broom);
                b.Do(0.4f, bucket, DipPose, PropKind.Broom);
                s.Fx(b.t - 0.1f, CampFxKind.Droplets, G3(bucket, 0.03f), 0.4f, 2);
            }
            for (int n = 0; n < panels.Count; n++)
            {
                int i = panels[n];
                bool mark = n < marked; // S.a: the second brusher's shared last panel is the hander's
                var spot = house.Ground(house.PanelU(i) + shift, 0.08f);
                if ((b.at - spot).magnitude > 0.01f) b.WalkTo(spot, Walk, PropKind.Broom);
                var wallAt = house.Ground(house.PanelU(i) + shift, 0f);
                float start = b.t;
                b.Do(per, wallAt, BrushPose(mark), PropKind.Broom);
                if (!mark) continue;
                float wipe = start + 0.27f;
                var hitAt = G3(wallAt, Mathf.Min(house.eave * 0.75f, 0.2f));
                Mark(s, plan, wipe, UpgradeFx.Panel, i, hitAt);
                plan.hits.Add(new RoofHit { member = b.m, time = wipe, len = 0.1f, what = UpgradeFx.Panel, index = i, at = hitAt });
                for (int k = 0; k < 2; k++) s.Fx(wipe + 0.2f + 0.25f * k, CampFxKind.Droplets, hitAt, 0.3f, 2);
            }
            return b.t;
        }

        /// <summary>R.a 7: <see cref="UpgradeFx.Done"/> (CompletePendingLook: the rest of the look under a Dust puff), the household out of the
        /// door one by one (0.5 s apart), 0.15 u out, a look up at the roof (1.2 s); the first nods at <paramref name="nodTo"/>, who nods back.</summary>
        static float Done(CampScene s, RoofPlan plan, RoofHouse house, IList<Doer> household, Doer nodTo, float at, float apart = 0.5f, float step = 0.15f, float look = 1.2f)
        {
            Mark(s, plan, at, UpgradeFx.Done, 0, G3(house.centre, 0f));
            plan.doneAt = at;
            s.Fx(at, CampFxKind.Dust, G3(house.centre + house.front * house.Half, 0.01f), 1.2f, 6);
            float end = at + 1f;
            for (int i = 0; i < household.Count; i++)
            {
                var d = household[i];
                float out0 = at + 0.5f + i * apart;
                d.Until(out0, house.DoorAt + house.front, null, PropKind.None, DollStyle.Hidden);
                var outAt = house.DoorAt + house.front * step + house.Along * ((i - (household.Count - 1) * 0.5f) * 0.09f);
                d.WalkTo(outAt, Walk * 0.8f);
                var roofAt = house.RoofXZ(house.StandU, 0.5f);
                d.Do(look, roofAt, LookUpPose);
                if (i == 0 && nodTo != null)
                {
                    d.Do(0.6f, nodTo.at, NodPose);
                    float nodT = d.t - 0.6f;
                    nodTo.Until(nodT + 0.35f, house.RoofXZ(house.StandU, 0.5f), HipsPose);
                    nodTo.Do(0.6f, d.at, NodPose);
                }
                end = Mathf.Max(end, d.t);
            }
            return end;
        }

        /// <summary>The household go back to their day: in at the door (a kid runs off instead).</summary>
        static void BackToDay(RoofHouse house, IList<Doer> household, IList<bool> kid, float from)
        {
            for (int i = 0; i < household.Count; i++)
            {
                var d = household[i];
                d.Until(from + i * 0.3f, house.DoorAt);
                if (i < kid.Count && kid[i]) d.WalkTo(d.at + house.front * 0.4f + house.Along * 0.3f, KidRun, PropKind.None, PropSlot.Hand, true);
                else d.WalkTo(d.at + house.front * 0.35f - house.Along * (0.25f + 0.1f * i));
            }
        }

        static List<Doer> Household(CampScene s, RoofCast c, RoofHouse house)
        {
            var list = new List<Doer>();
            foreach (int k in c.household) list.Add(new Doer(s, k, house.DoorAt));
            return list;
        }

        // ================================================================== L.a kids watch from the fence
        /// <summary>B85.6 L.a: the kids sit on the fence's top rail (B58.k's sit), look up at the roofer, cheer at each strip's pop (arms x 170,
        /// a bounce 0.03 u, 0.5 s), and at the done beat hop down and run off.</summary>
        static void KidsWatch(CampScene s, RoofPlan plan, RoofCast c, RoofHouse house, float doneAt)
        {
            for (int i = 0; i < c.kids.Count; i++)
            {
                var k = new Doer(s, c.kids[i], c.kidSeats[i]);
                float top = c.fenceTop;
                var face = c.fenceFace;
                float phase = i * 0.37f;
                CampPoseFn sit = (ref DollPose p, float u, float l) =>
                {
                    Seated(ref p); p.lift += VillageGeo.SeatLift(top) + 0.03f; p.lean -= 10f; p.roll += 3f * Mathf.Sin((u + phase) * 2.2f);
                    p.armL = new Vector3(15f, 0f, -24f); p.armR = new Vector3(15f, 0f, 24f);
                };
                foreach (var m in plan.marks)
                {
                    if (m.what != UpgradeFx.Strip) continue;
                    k.Until(m.time + 0.1f + 0.08f * i, face, sit);
                    k.Do(0.55f, face, (ref DollPose p, float u, float l) => { sit(ref p, u, l); CheerPose(ref p, u, l); });
                }
                k.Until(doneAt + 0.4f + 0.2f * i, face, sit);
                // hop down (0.3 s) and run off
                k.Do(0.3f, face, (ref DollPose p, float u, float l) => { float d = 1f - In(u, 0f, l); p.lift += (VillageGeo.SeatLift(top) + 0.03f) * d; p.offset.y += 0.03f * Bump(u, 0f, l); });
                var away = k.at + (k.at - house.centre).normalized * 0.6f + house.Along * (i % 2 == 0 ? 0.3f : -0.3f);
                k.WalkTo(away, KidRun, PropKind.None, PropSlot.Hand, true);
            }
        }

        /// <summary>Town A's stone taps from the ground: the contact arm, and the height on the wall where the head lands (AnimBench, measured).</summary>
        const float StoneTapLow = 90f, StoneTapUp = 0.15f;

        // ================================================================== R.a the roofing beat
        /// <summary>B85.2 R.a (~33 s): the hander sets the ladder, the roofer climbs onto the slope; three strips from the eave up (hand-up, lay,
        /// three taps → the strip swaps); the roofer comes down (the ladder stays); the walls are brushed panel by panel (town A <paramref name="stone"/>:
        /// the roofer taps the ground floor into stone meanwhile); <see cref="UpgradeFx.Done"/>, the household come out and look up.</summary>
        public static CampScene Roofing(RoofCast c, RoofHouse house, bool stone, float t0, out RoofPlan plan)
        {
            var s = new CampScene(CampUse.HouseRoofing, t0, house.Ground(house.LadderU * 0.5f, 0.1f)) { holdFocus = true };
            plan = new RoofPlan(RoofStep.Roofing, house) { pileAt = house.PileAt, ladderLies = house.PileAt };
            Fill(plan);
            Pile(plan, 4);
            var r = new Doer(s, c.roofer, c.rooferAt); var h = new Doer(s, c.hander, c.handerAt);
            plan.roofer = r.m; plan.hander = h.m;
            var hh = Household(s, c, house);
            float stood = SetLadder(s, plan, h, house);
            float onRoof = RooferUp(r, house, stood);
            float s0 = Mathf.Max(onRoof - 1.6f, stood + 0.2f);
            for (int band = 0; band < 3; band++)
            {
                Strip(s, plan, h, r, house, band, s0, band == 2);
                s0 = Mathf.Max(h.t, r.t - 1.6f);
            }
            // R.a 5: down (the ladder stays)
            RooferDown(r, house);
            // R.a 6: the walls
            float wallsFrom = Mathf.Max(h.t, r.t - 0.5f);
            float wallsEnd;
            if (stone)
            {
                // town A: the roofer taps the ground floor into stone (three panels, two taps each, grey Chips, the stones Pop in) while the hander brushes the upper floor
                r.Until(wallsFrom, house.DoorAt);
                for (int i = 0; i < 3; i++)
                {
                    // owner 2026-12-04 (the head strikes): a hammer's reach off the wall, turned so the head lands on the panel
                    var wallAt = house.Ground(house.PanelU(i) + 0.03f, 0f);
                    var spot = StrikeStand(wallAt, house.front, StakeReach, StakeSide, out var aim);
                    r.WalkTo(spot, Walk, PropKind.Hammer);
                    float tapFrom = r.t;
                    r.Do(1.2f, aim, (ref DollPose p, float u, float l) =>
                    {
                        float w = Mathf.Repeat(u, 0.6f);
                        p.armR = new Vector3(w < 0.35f ? Mathf.Lerp(StoneTapLow, 150f, Smooth(w / 0.35f)) : w < 0.5f ? Mathf.Lerp(150f, StoneTapLow, (w - 0.35f) / 0.15f) : StoneTapLow, 0f, 10f);
                        p.lean += 10f;
                        if (u >= 1.1f) p.hit = 1f;
                    }, PropKind.Hammer);
                    var at = G3(wallAt, StoneTapUp);
                    for (int k = 0; k < 2; k++) s.Fx(tapFrom + 0.5f + k * 0.6f, CampFxKind.Chips, at, 0.4f, 3);
                    Mark(s, plan, tapFrom + 1.1f, UpgradeFx.Stone, i, at);
                    plan.hits.Add(new RoofHit { member = r.m, time = tapFrom + 1.1f, len = 0.1f, what = UpgradeFx.Stone, index = i, at = at });
                }
                wallsEnd = Walls(s, plan, h, house, new[] { 0, 1, 2 }, wallsFrom);
                wallsEnd = Mathf.Max(wallsEnd, r.t);
                r.WalkTo(house.Ground(house.LadderU + house.side * 0.1f, 0.22f));
            }
            else
            {
                r.WalkTo(house.Ground(house.LadderU + house.side * 0.05f, 0.24f));
                wallsEnd = Walls(s, plan, h, house, new[] { 0, 1, 2 }, wallsFrom);
                r.Until(wallsEnd, house.Ground(0f, 0f), HipsPose);
            }
            h.WalkTo(house.Ground(house.PanelU(2) + 0.08f, 0.22f), Walk, PropKind.Broom);
            // R.a 7: done, the household out
            float done = wallsEnd + 0.3f;
            r.Until(done, house.RoofXZ(house.StandU, 0.5f), HipsPose);
            h.Until(done, house.RoofXZ(0f, 0.5f), null, PropKind.Broom);
            float end = Done(s, plan, house, hh, r, done);
            h.Until(end, house.RoofXZ(0f, 0.5f), LookUpPose, PropKind.Broom);
            r.Until(end, house.RoofXZ(0f, 0.5f), HipsPose);
            BackToDay(house, hh, c.householdKid, end);
            r.WalkTo(r.at + house.front * 0.3f + house.Along * 0.3f);
            h.WalkTo(h.at + house.front * 0.3f - house.Along * 0.2f, Walk, PropKind.Broom);
            if (c.kids.Count > 0) KidsWatch(s, plan, c, house, done);
            return s;
        }

        /// <summary>The plan's fixed geometry from its house.</summary>
        static void Fill(RoofPlan plan)
        {
            plan.ladderFoot = plan.house.LadderFoot; plan.ladderTop = plan.house.LadderTopXZ; plan.ladderTopY = plan.house.LadderTopY;
        }
    }
}
