using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #431 (animation-specs.md B18): the village's duck pen and fish pond, code-built from the <see cref="Palette"/> like the other pieces.
    /// Each part is its own method so the owner can pick the look from renders (stake, weave, gate, straw, pool, rim, cut). Local space as
    /// every piece: origin = the lot's centre on the ground, local -z = the front (the pen's gate, the pool's cut: toward the water when the
    /// shore allows). Every size [est].
    /// </summary>
    public static partial class Pieces
    {
        // ---------------------------------------------------------------- the duck pen (B18.a)
        /// <summary>The pen's stake ring radius (0.4 u across, the spec), the stakes' height, how many stand round it, and the gate's half
        /// opening (an angle each side of local -z).</summary>
        public const float PenR = 0.2f, PenStakeH = 0.12f, PenGateHalf = 16f;
        public const int PenStakes = 16;
        /// <summary>A duck pen piece's variant from this one up carries the woven spans' mask (variant - this): 0 finished, 1 stakes only.</summary>
        public const int PenMaskVariant = 4;
        /// <summary>The straw nest inside the ring beside the gate (local; 35 deg off the gate, 0.13 in): the keeper reaches over the fence to it.</summary>
        public static readonly Vector3 PenNestAt = new(0.075f, 0f, -0.106f);

        /// <summary>B18.a: a ring of stakes with branches woven between them, a gate of two taller stakes at the front, its woven leaf swung
        /// open against the outside, and a straw nest inside beside the gate (the keeper reaches over the fence to it). <paramref name="woven"/> (0..1) draws the weave up to that share
        /// of the spans (the build scene's progress; 1 = finished). <paramref name="wovenMask"/> (0 or more) instead names the spans woven
        /// (bit i = span i): the build scene weaves several stretches of the ring at once (sign-off 2026-12-03: the weave shows as it is done).</summary>
        public static void DuckPen(MeshBuilder mb, Ground ground, float w, float d, int seed, float woven = 1f, int wovenMask = -1)
        {
            var spans = PenSpans();
            int weaveN = Mathf.RoundToInt(Mathf.Clamp01(woven) * spans.Length);
            for (int i = 0; i < spans.Length; i++)
            {
                var (a0, a1) = spans[i];
                PenStake(mb, ground, PenPoint(a0), seed, i, false);
                bool on = wovenMask >= 0 ? (wovenMask & (1 << i)) != 0 : i < weaveN;
                if (on) PenWeave(mb, ground, PenPoint(a0), PenPoint(a1), seed, i);
            }
            PenStake(mb, ground, PenPoint(spans[spans.Length - 1].a1), seed, spans.Length, false);
            PenGate(mb, ground, seed);
            PenStraw(mb, ground, PenNestAt, seed);
        }

        /// <summary>The ring's spans (start and end angle, degrees, 0 = local -z, counter-clockwise seen from above), the gate's gap left out.</summary>
        public static (float a0, float a1)[] PenSpans()
        {
            var r = new (float, float)[PenStakes];
            float step = (360f - 2f * PenGateHalf) / PenStakes;
            for (int i = 0; i < PenStakes; i++) r[i] = (PenGateHalf + i * step, PenGateHalf + (i + 1) * step);
            return r;
        }

        /// <summary>A point on the stake ring at angle <paramref name="deg"/> (0 = the gate's middle, local -z).</summary>
        public static Vector3 PenPoint(float deg)
        {
            float a = deg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Sin(a) * PenR, 0f, -Mathf.Cos(a) * PenR);
        }

        /// <summary>One stake: a thin pole, a little crooked, its top cut pale.</summary>
        public static void PenStake(MeshBuilder mb, Ground ground, Vector3 at, int seed, int i, bool gate)
        {
            float h = gate ? PenStakeH * 1.3f : PenStakeH * (0.92f + 0.16f * Land.Hash3(seed, i, 4311));
            var g = ground(at);
            var tilt = Quaternion.Euler(Land.Hash3(seed, i, 4312) * 8f - 4f, 0f, Land.Hash3(seed, i, 4313) * 8f - 4f);
            mb.Box(g + Vector3.up * (h / 2f), new Vector3(0.016f, h, 0.016f), Palette.Timber, tilt);
            mb.Box(g + Vector3.up * h, new Vector3(0.017f, 0.006f, 0.017f), Palette.WoodLight, tilt);
        }

        /// <summary>The branches woven between two stakes: three courses, light and dark in turn, each bowing in and out a little (the weave).</summary>
        public static void PenWeave(MeshBuilder mb, Ground ground, Vector3 a, Vector3 b, int seed, int i)
        {
            var ga = ground(a); var gb = ground(b);
            var dir = gb - ga;
            if (dir.sqrMagnitude < 1e-6f) return;
            var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            var outward = ((ga + gb) * 0.5f); outward.y = 0f; outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : Vector3.forward;
            for (int k = 0; k < 3; k++)
            {
                float y = 0.028f + k * 0.03f, bow = ((i + k) % 2 == 0 ? 1f : -1f) * 0.004f;
                var col = (i + k) % 2 == 0 ? Palette.Bark : Color.Lerp(Palette.Bark, Palette.Straw, 0.45f);
                mb.Box((ga + gb) * 0.5f + Vector3.up * y + outward * bow, new Vector3(0.012f, 0.018f, dir.magnitude + 0.01f), col, rot);
            }
        }

        /// <summary>The gate: two taller stakes either side of the opening, and the woven leaf hinged on the left one, swung open against the
        /// outside of the ring (the ducks come and go by day).</summary>
        public static void PenGate(MeshBuilder mb, Ground ground, int seed)
        {
            var l = PenPoint(-PenGateHalf); var r = PenPoint(PenGateHalf);
            PenStake(mb, ground, l, seed, 90, true);
            PenStake(mb, ground, r, seed, 91, true);
            float leaf = Vector3.Distance(l, r);
            var hinge = ground(l);
            var along = Quaternion.Euler(0f, -100f, 0f) * (r - l).normalized; // swung out, back along the ring
            var rot = Quaternion.LookRotation(along, Vector3.up);
            for (int k = 0; k < 3; k++)
                mb.Box(hinge + along * (leaf / 2f) + Vector3.up * (0.03f + k * 0.03f), new Vector3(0.01f, 0.018f, leaf), k % 2 == 0 ? Palette.WoodLight : Palette.Bark, rot);
            mb.Box(hinge + along * leaf + Vector3.up * 0.05f, new Vector3(0.012f, 0.1f, 0.012f), Palette.WoodLight, rot);
        }

        /// <summary>A straw nest inside the pen (where the tame ducks lay), a pale egg in it.</summary>
        public static void PenStraw(MeshBuilder mb, Ground ground, Vector3 at, int seed)
        {
            var g = ground(at);
            mb.Ico(g + Vector3.up * 0.008f, 0.04f, new Vector3(1.2f, 0.3f, 1f), Palette.Straw, 0.3f);
            mb.Ico(g + Vector3.up * 0.018f + new Vector3(0.008f, 0f, -0.004f), 0.011f, new Vector3(1f, 1.25f, 1f), Palette.Plaster, 0.05f);
        }

        // ---------------------------------------------------------------- the fish pond (B18.b)
        /// <summary>The pool's half sizes (across, deep), its middle's offset back from the lot's centre, and the cut's width and length.</summary>
        public const float PoolRX = 0.14f, PoolRZ = 0.1f, PoolBack = 0.02f, CutW = 0.05f, CutLen = 0.1f;

        /// <summary>B18.b: a small pool dug beside the pond, its rim of stones, the short cut toward the pond at the front closed with stones.
        /// <paramref name="dug"/> (0..1): the build scene's progress (the hole first, then the water, then the stones; 1 = finished).
        /// Sign-off 2026-12-03 (owner: "the fish pond does not read"): the hole is a dug hollow with banks of turned earth round it, and the
        /// water lies level over the hollow's highest ground (it was a thin oval at the middle's height, lost under the slope and the reeds),
        /// shallow-bright at the edge and deep in the middle like the main pond; the fish swim on it (View/PenLife.cs, <see cref="PoolWaterTop"/>).</summary>
        public static void FishPond(MeshBuilder mb, Ground ground, float w, float d, int seed, float dug = 1f)
        {
            var c = new Vector3(0f, 0f, PoolBack);
            float top = PoolGroundTop(p => ground(p).y, c);
            PondHole(mb, ground, c, Mathf.Clamp01(dug * 2f), top, seed);
            if (dug > 0.5f) PondWater(mb, ground, c, top);
            PondCut(mb, ground, c, dug >= 1f);
            if (dug > 0.6f) PondRim(mb, ground, c, seed, Mathf.Clamp01((dug - 0.6f) / 0.4f));
        }

        /// <summary>The water's top over the pool's highest ground (box units): the fish swim just above it.</summary>
        public const float PoolWaterTop = 0.009f;
        /// <summary>The most the pool's level is lifted over its middle's ground on a slope.</summary>
        public const float PoolMaxLift = 0.012f;

        /// <summary>The highest ground under the pool (its middle and the four ends of its oval), so the water lies level over a slope.
        /// <paramref name="height"/> reads the ground at a point in the same frame as <paramref name="c"/> (the lot's local frame here,
        /// the box's in PenLife, with <paramref name="right"/> and <paramref name="front"/> the lot's axes there).</summary>
        public static float PoolGroundTop(System.Func<Vector3, float> height, Vector3 c, Vector3? right = null, Vector3? front = null)
        {
            var r = right ?? Vector3.right; var f = front ?? Vector3.back;
            float top = height(c);
            top = Mathf.Max(top, height(c + r * PoolRX)); top = Mathf.Max(top, height(c - r * PoolRX));
            top = Mathf.Max(top, height(c + f * PoolRZ)); top = Mathf.Max(top, height(c - f * PoolRZ));
            return Mathf.Min(top, height(c) + PoolMaxLift); // a steep lot: the banks hide a little lift, not a floating sheet
        }

        /// <summary>The dug hole: a dark hollow a little bigger than the water, and banks of turned earth heaped round it (fewer and lower
        /// while it is dug, <paramref name="k"/> 0..1), the cut's side left open.</summary>
        public static void PondHole(MeshBuilder mb, Ground ground, Vector3 c, float k, float top, int seed)
        {
            float s = Mathf.Max(0.3f, k);
            var g = ground(c); g.y = top;
            Disc(mb, g + Vector3.up * 0.003f, PoolRX * 1.14f * s, PoolRZ * 1.14f * s, Color.Lerp(Palette.Mud, Palette.RockDark, 0.35f), Palette.Mud);
            const int n = 12;
            int shown = Mathf.RoundToInt(Mathf.Lerp(4f, n, k));
            for (int i = 0; i < shown; i++)
            {
                float a = (i + 0.5f) / n * Mathf.PI * 2f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 180f)) < 22f) continue; // the cut's side (local -z)
                var p = c + new Vector3(Mathf.Sin(a) * PoolRX * 1.32f, 0f, Mathf.Cos(a) * PoolRZ * 1.38f);
                float h = Land.Hash3(seed, i, 4322);
                var col = Color.Lerp(Palette.Mud, Palette.Dirt, 0.35f + 0.3f * h);
                mb.Ico(ground(p) + Vector3.up * 0.004f, 0.03f + 0.012f * h, new Vector3(1.4f, 0.32f * (0.6f + 0.4f * k), 1f), col, 0.3f, Palette.Mud);
            }
        }

        /// <summary>The pool's water: level over the hollow (<paramref name="top"/>), bright and shallow at its edge, deep in the middle.</summary>
        public static void PondWater(MeshBuilder mb, Ground ground, Vector3 c, float top)
        {
            var g = ground(c); g.y = top + PoolWaterTop;
            Disc(mb, g, PoolRX, PoolRZ, Palette.WaterDeep, Color.Lerp(Palette.Water, Color.white, 0.12f));
            Disc(mb, g + Vector3.up * 0.0006f, PoolRX * 0.6f, PoolRZ * 0.6f, Color.Lerp(Palette.WaterDeep, Palette.PondBed, 0.3f), Palette.WaterDeep);
        }

        /// <summary>A flat oval facing up (a fan of <paramref name="sides"/> triangles), <paramref name="mid"/> at the middle shading to
        /// <paramref name="edge"/> at the rim, as the main pond's water.</summary>
        static void Disc(MeshBuilder mb, Vector3 centre, float rx, float rz, Color mid, Color edge, int sides = 18)
        {
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                var p0 = centre + new Vector3(Mathf.Sin(a0) * rx, 0f, Mathf.Cos(a0) * rz);
                var p1 = centre + new Vector3(Mathf.Sin(a1) * rx, 0f, Mathf.Cos(a1) * rz);
                if (Vector3.Cross(p1 - centre, p0 - centre).y > 0) mb.TriC(centre, p1, p0, mid, edge, edge);
                else mb.TriC(centre, p0, p1, mid, edge, edge);
            }
        }

        /// <summary>The rim: stones round the pool (all of them when <paramref name="k"/> is 1; the build lays them one by one).</summary>
        public static void PondRim(MeshBuilder mb, Ground ground, Vector3 c, int seed, float k)
        {
            const int n = 14;
            int shown = Mathf.RoundToInt(k * n);
            for (int i = 0; i < shown; i++)
            {
                float a = (i + 0.5f) / n * Mathf.PI * 2f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, 180f)) < 14f) continue; // the cut's mouth (local -z)
                var p = c + new Vector3(Mathf.Sin(a) * PoolRX * 1.12f, 0f, Mathf.Cos(a) * PoolRZ * 1.15f);
                var col = Land.Hash3(seed, i, 4320) < 0.5f ? Palette.Rock : Palette.RockLight;
                mb.Ico(ground(p) + Vector3.up * 0.01f, 0.018f + 0.008f * Land.Hash3(seed, i, 4321), new Vector3(1.2f, 0.7f, 1f), col, 0.25f, Palette.RockDark);
            }
        }

        /// <summary>The cut toward the pond at the front: a short channel, wet, with stones piled across its mouth once it is closed.</summary>
        public static void PondCut(MeshBuilder mb, Ground ground, Vector3 c, bool closed)
        {
            var mouth = c + new Vector3(0f, 0f, -PoolRZ);
            var mid = mouth + new Vector3(0f, 0f, -CutLen / 2f);
            mb.Box(ground(mid) + Vector3.up * 0.004f, new Vector3(CutW, 0.006f, CutLen), closed ? Palette.Mud : Palette.Water);
            if (!closed) return;
            for (int i = 0; i < 3; i++)
                mb.Ico(ground(mid + new Vector3((i - 1) * CutW * 0.36f, 0f, -CutLen * 0.2f)) + Vector3.up * 0.012f, 0.017f, new Vector3(1.1f, 0.8f, 1f), Palette.Stone, 0.25f, Palette.RockDark);
        }
    }
}
