// #878 (B91, signed off by the owner 2026-12-09 with B91.11's option B for both buildings): the spots the smokehouse and tannery beats use,
// in lot units (x right, z back from the lot's middle; the front, the camera's side, is -z), read off the proposal build
// (F:/GameDev-media/building-looks/smokehouse-tannery/smoketan.py, smoke_B and tan_B, on a 0.46 x 0.40 lot). The port to Pieces exposes the
// real spots: the stands and the points faced are Life/SmokeTanSpots' (the building worker's, shared with the planner); the rest (rod heights,
// the things' places) are the proposal build's. Every number [est].
// Pure: Mathf only, so Tools/AnimBench compiles it.
using AquariumCiv.Life;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>B91: a lot as the director sees it: its middle (world x, z) and its front's way out (the camera's side). A lot point (x right,
    /// z back) is <see cref="At"/>; a height stays a height.</summary>
    public struct SmokeTanLot
    {
        public Vector2 mid, outward;
        /// <summary>The lot's size scale (1: drawn at the proposal's size).</summary>
        public float k;
        public SmokeTanLot(Vector2 mid, Vector2 outward, float k = 1f) { this.mid = mid; this.outward = outward.sqrMagnitude > 1e-8f ? outward.normalized : Vector2.down; this.k = k <= 0f ? 1f : k; }
        public Vector2 Right => new Vector2(-outward.y, outward.x);
        /// <summary>The world point of lot point (<paramref name="x"/>, <paramref name="z"/>).</summary>
        public Vector2 At(float x, float z) => mid + (Right * x - outward * z) * k;
        public Vector2 At(Vector2 lot) => At(lot.x, lot.y);
        public Vector3 At3(float x, float h, float z) { var g = At(x, z); return new Vector3(g.x, h * k, g.y); }
        public Vector3 At3(Vector2 lot, float h) => At3(lot.x, h, lot.y);
        /// <summary>A lot direction (x, z) in the world.</summary>
        public Vector2 Dir(float x, float z) { var d = Right * x - outward * z; return d.sqrMagnitude > 1e-8f ? d.normalized : outward; }
        /// <summary>The lot as drawn in the AnimBench clips: its middle at the origin, the front toward -z.</summary>
        public static SmokeTanLot Bench => new SmokeTanLot(Vector2.zero, Vector2.down);
    }

    /// <summary>B91.11 Smokehouse B, the chimney smokehouse (smoke_B): the hut on the left, the chimney with the hearth hatch on the right, the
    /// slatted lean-to (the berry loft) on the hut's left, the yard in front. Lot units.</summary>
    public static class SmokehouseB
    {
        static Vector2 St(SmokeTanSpots.Smoke s) { var o = SmokeTanSpots.Of(s); return new Vector2(o.x, o.z); }
        static Vector2 Lk(SmokeTanSpots.Smoke s) { var o = SmokeTanSpots.Of(s); return new Vector2(o.lookX, o.lookZ); }
        /// <summary>The hut's door (in the front wall, z -0.02): its middle, half width and top.</summary>
        public static readonly Vector2 Door = Lk(SmokeTanSpots.Smoke.Door), DoorStand = St(SmokeTanSpots.Smoke.Door);
        public const float DoorHalf = 0.04f, DoorTop = 0.18f;
        /// <summary>The hearth hatch on the chimney's front (x 0.125, the face at z -0.01): the three rods' heights (top, middle, low), the rods'
        /// half length, the embers' height. The hang, the check, the take-down and the feed happen here.</summary>
        public static readonly Vector2 Hatch = Lk(SmokeTanSpots.Smoke.Hatch);
        public const float RodTop = 0.17f, RodMid = 0.14f, RodLow = 0.11f, RodHalf = 0.046f, Embers = 0.04f;
        /// <summary>Where the smoker stands at the hatch (hanging, checking, taking down) and crouches to feed the hearth.</summary>
        public static readonly Vector2 HatchStand = St(SmokeTanSpots.Smoke.Hatch), FireCrouch = new Vector2(0.125f, -0.05f);
        /// <summary>The chimney's top (the only place the smoke rises from), its middle.</summary>
        public static readonly Vector2 Chimney = Lk(SmokeTanSpots.Smoke.ChimneyTop);
        public const float ChimneyTop = 0.62f;
        /// <summary>The fish table (a plank on two stumps): its middle, top, half length; the smoker behind it facing the camera; the fish basket at its foot.</summary>
        public static readonly Vector2 Table = Lk(SmokeTanSpots.Smoke.Table), TableStand = St(SmokeTanSpots.Smoke.Table), BasketAt = Lk(SmokeTanSpots.Smoke.Basket);
        public const float TableTop = 0.074f, TableHalf = 0.06f;
        /// <summary>The salt barrel (the brine: split fish drop in) and where the smoker stands at it.</summary>
        public static readonly Vector2 Salt = Lk(SmokeTanSpots.Smoke.SaltBarrel), SaltStand = St(SmokeTanSpots.Smoke.SaltBarrel);
        public const float SaltTop = 0.065f;
        /// <summary>The empty rods leaning on the hut's front wall (one is lifted and carried to the hatch), and where they are taken from.</summary>
        public static readonly Vector2 Rods = Lk(SmokeTanSpots.Smoke.Rods), RodsStand = St(SmokeTanSpots.Smoke.Rods);
        /// <summary>The alder logs (right front) and the chips with them; where the smoker stoops to take one.</summary>
        public static readonly Vector2 Logs = Lk(SmokeTanSpots.Smoke.Logs), LogsStand = St(SmokeTanSpots.Smoke.Logs);
        /// <summary>a.9: the slatted lean-to on the hut's left (x -0.205 .. -0.145, z 0 .. 0.15): its trays at 0.04, 0.08, 0.12 (no ladder); the
        /// gatherer stands before its front.</summary>
        public static readonly Vector2 Loft = Lk(SmokeTanSpots.Smoke.Loft), LoftStand = St(SmokeTanSpots.Smoke.Loft);
        public const float TrayLow = 0.04f, TrayMid = 0.08f, TrayTop = 0.12f;
        /// <summary>b.3 (B91.11: no bench drawn yet, one would be added): the warm-wall bench along the chimney's right face (x 0.2), the sitters'
        /// backs to the warm stones, facing +x; its middle, half length, seat.</summary>
        public static readonly Vector2 WarmBench = (St(SmokeTanSpots.Smoke.WarmBench) + St(SmokeTanSpots.Smoke.WarmBench2)) * 0.5f;
        /// <summary>The two seats (SmokeTanSpots.WarmBench, WarmBench2).</summary>
        public static readonly Vector2[] WarmSeats = { St(SmokeTanSpots.Smoke.WarmBench), St(SmokeTanSpots.Smoke.WarmBench2) };
        public const float WarmHalf = 0.065f, WarmSeat = 0.045f;
        /// <summary>b.1: where a kid shares a sneaked fish, behind the hut (its left back corner, out of the smoker's sight).</summary>
        public static readonly Vector2 Behind = new Vector2(-0.24f, 0.2f);
        /// <summary>b.2: where kids stop to watch the plume (before the yard, necks back).</summary>
        public static readonly Vector2 PlumeWatch = new Vector2(0.02f, -0.3f);
    }

    /// <summary>B91.11 Tannery B, the tanner's house with a drying loft (tan_B): the tall house on the left (door, the loft's rail at 0.42 with
    /// hides over it), two round vats in the yard on the right, the beam under its little roof behind them, the bark heap at the left front,
    /// the bench by the door. Lot units.</summary>
    public static class TanneryB
    {
        static Vector2 St(SmokeTanSpots.Tan s) { var o = SmokeTanSpots.Of(s); return new Vector2(o.x, o.z); }
        static Vector2 Lk(SmokeTanSpots.Tan s) { var o = SmokeTanSpots.Of(s); return new Vector2(o.lookX, o.lookZ); }
        /// <summary>The house's front (z -0.05), its door (its middle on the front, half width, top).</summary>
        public const float FrontZ = -0.05f, DoorHalf = 0.0425f, DoorTop = 0.18f;
        public static readonly Vector2 Door = Lk(SmokeTanSpots.Tan.Door);
        /// <summary>The loft's rail over the front (the hides carried in appear over it: c.7, a step the camera does not see): its height, its
        /// line (z) and the three hide spots along it.</summary>
        public const float RailUp = 0.425f, RailZ = -0.072f;
        public static readonly float[] RailX = { -0.157f, -0.087f, -0.012f };
        /// <summary>The two round vats: the lime (white, the hides go in first) and the bark liquor; their radius and rim.</summary>
        public static readonly Vector2 LimeVat = Lk(SmokeTanSpots.Tan.VatLime), BarkVat = Lk(SmokeTanSpots.Tan.VatBark);
        public const float LimeR = 0.045f, LimeRim = 0.06f, BarkR = 0.038f, BarkRim = 0.055f;
        /// <summary>Where the tanner stands to drop, stir and lift at each vat (the yard side, before them).</summary>
        public static readonly Vector2 LimeStand = St(SmokeTanSpots.Tan.VatLime), BarkStand = St(SmokeTanSpots.Tan.VatBark);
        /// <summary>The scraping beam under its little roof: the low end on the ground, the high end on two legs; the tanner at the high end,
        /// facing down the slope (Jost Amman's pose).</summary>
        public static readonly Vector2 BeamLow = Lk(SmokeTanSpots.Tan.Beam), BeamHigh = new Vector2(0.2f, 0.13f), BeamStand = St(SmokeTanSpots.Tan.Beam);
        public const float BeamLowUp = 0.01f, BeamHighUp = 0.085f;
        /// <summary>The long pole leaning on the house's right front corner.</summary>
        public static readonly Vector2 PoleRest = new Vector2(0.062f, -0.058f);
        /// <summary>The bark heap (left front: d.6's seats, c.5's slabs broken on it).</summary>
        public static readonly Vector2 BarkHeap = Lk(SmokeTanSpots.Tan.BarkHeap), BarkHeapStand = St(SmokeTanSpots.Tan.BarkHeap);
        public const float HeapTop = 0.03f;
        /// <summary>The bench by the door (d.8): its middle, half length, seat; it faces the camera.</summary>
        public static readonly Vector2 Bench = (St(SmokeTanSpots.Tan.Bench) + St(SmokeTanSpots.Tan.Bench2)) * 0.5f;
        /// <summary>The two seats (SmokeTanSpots.Bench, Bench2): d.8, and d.6's break (B has no bark heap to sit on: the building worker's call).</summary>
        public static readonly Vector2[] BenchSeats = { St(SmokeTanSpots.Tan.Bench), St(SmokeTanSpots.Tan.Bench2) };
        public const float BenchHalf = 0.06f, BenchSeat = 0.045f;
        /// <summary>The folded leather (c.8) laid by the door, and the wash spot (d.5) on the bank behind the lot (the water at +z).</summary>
        public static readonly Vector2 Leather = new Vector2(0.035f, -0.085f), WashBank = new Vector2(0.12f, 0.235f);
        /// <summary>The water's edge behind the lot (the bank the tanner kneels at).</summary>
        public const float WaterZ = 0.27f;
    }

    /// <summary>B91: what a <see cref="CampFxKind.Village"/> effect of a smokehouse or tannery use does (its count is
    /// <see cref="SmokehouseScenes.FxBase"/> + this); <see cref="CampFx.scale"/> carries the value named below.</summary>
    public enum SmokeTanFx
    {
        None,
        /// <summary>a.5: the chimney's smoke thickens (the puff rate x2) for 10 s.</summary>
        SmokeThick,
        /// <summary>A fish (value: the rod, 0 top 1 middle 2 low) hangs at the hatch / leaves it; meat strips the same.</summary>
        FishHung, FishOff,
        /// <summary>The count moves (a.7 take-down, a.8 meat, c.8 leather, b.1 one fish): value = the change.</summary>
        Count,
        /// <summary>A piece jolts (the table under the basket, the vat's top when a hide drops in, a hide drummed).</summary>
        Jolt,
        /// <summary>c.7: a hide shows on the loft rail (value: the rail spot); c.8: it is gone from it.</summary>
        RailHide, RailBare,
        /// <summary>B91.e: the rack is gone from the camp (value: 0 fish rack, 1 hide rack, 2 the drying mat).</summary>
        RackGone,
    }
}
