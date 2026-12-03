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
        /// <paramref name="dug"/> (0..1): the build scene's progress (the hole first, then the water, then the stones; 1 = finished).</summary>
        public static void FishPond(MeshBuilder mb, Ground ground, float w, float d, int seed, float dug = 1f)
        {
            var c = new Vector3(0f, 0f, PoolBack);
            PondHole(mb, ground, c, Mathf.Clamp01(dug * 2f));
            if (dug > 0.5f) PondWater(mb, ground, c);
            PondCut(mb, ground, c, dug >= 1f);
            if (dug > 0.6f) PondRim(mb, ground, c, seed, Mathf.Clamp01((dug - 0.6f) / 0.4f));
        }

        /// <summary>The dug hole: dark earth, a little bigger than the water.</summary>
        public static void PondHole(MeshBuilder mb, Ground ground, Vector3 c, float k)
        {
            var g = ground(c);
            mb.Ico(g + Vector3.up * 0.002f, 1f, new Vector3(PoolRX * 1.12f * Mathf.Max(0.3f, k), 0.006f, PoolRZ * 1.12f * Mathf.Max(0.3f, k)), Palette.Mud, 0.02f);
        }

        /// <summary>The pool's water: a flat oval just above the ground, the deep colour in its middle.</summary>
        public static void PondWater(MeshBuilder mb, Ground ground, Vector3 c)
        {
            var g = ground(c);
            mb.Ico(g + Vector3.up * 0.007f, 1f, new Vector3(PoolRX, 0.004f, PoolRZ), Palette.Water, 0f);
            mb.Ico(g + Vector3.up * 0.009f, 1f, new Vector3(PoolRX * 0.55f, 0.003f, PoolRZ * 0.55f), Palette.WaterDeep, 0f);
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
