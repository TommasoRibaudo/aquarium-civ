using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #432 (animation-specs.md B19; research 18 §5.5): the weir where the canal leaves the pond, code-built from the <see cref="Palette"/>
    /// like the other pieces. Local space: origin = the lot's centre on the land (the canal is carved below it), local -z = down the canal (away from the pond),
    /// local x = across it. A shallow V of stakes pointing down the canal with a low wattle between them, its two arms reaching the banks
    /// and leaving a gap at the point, where the basket trap sits (the trap itself is drawn and lifted by View/WeirLife.cs, so the morning
    /// lift can take it out). The water runs between the stakes: the canal's flow and every path stay as they were. Every size [est].
    /// </summary>
    public static partial class Pieces
    {
        /// <summary>Pieces stand on the uncarved land (BoxView.LotGround), but the canal is carved 0.045 below it (BoxView.GroundHeight): each
        /// stake reaches <see cref="WeirStakeDeep"/> below the land, down to the canal's bed, and <see cref="WeirStakeH"/> above it. The fence's
        /// sizes live with the beats (pure, for AnimBench): <see cref="WeirScenes"/>.</summary>
        public const float WeirHalfSpan = WeirScenes.HalfSpan, WeirV = WeirScenes.VDepth, WeirGapHalf = WeirScenes.GapHalf, WeirStakeGap = WeirScenes.StakeGap,
            WeirStakeH = 0.06f, WeirStakeDeep = 0.05f, WeirTrapLen = 0.075f, WeirTrapR = 0.022f;
        public static Vector3 WeirTrapAt => WeirScenes.TrapLocal;

        /// <summary>B19: the weir. <paramref name="built"/> false: not built yet, a bundle of stakes lies on the bank on side
        /// <paramref name="bankSide"/> (+1 local +x, -1 local -x) for the build scene to drive in.</summary>
        public static void Weir(MeshBuilder mb, Ground ground, int seed, bool built, int bankSide)
        {
            if (!built)
            {
                WeirBundle(mb, ground, new Vector3(bankSide * (WeirHalfSpan + 0.05f), 0f, 0.02f), seed);
                return;
            }
            int k = 0;
            foreach (int side in new[] { -1, 1 })
            {
                var end = WeirArmEnd(side); var tip = WeirArmTip(side);
                int n = Mathf.Max(2, Mathf.RoundToInt(Vector3.Distance(end, tip) / WeirStakeGap) + 1);
                for (int i = 0; i < n; i++) WeirStake(mb, ground, Vector3.Lerp(end, tip, i / (float)(n - 1)), seed, k++);
                WeirWattle(mb, ground, end, tip, seed, side);
            }
        }

        /// <summary>The outer end of one arm of the V (on the bank) and its inner end beside the gap.</summary>
        public static Vector3 WeirArmEnd(int side) => WeirScenes.ArmEnd(side);
        public static Vector3 WeirArmTip(int side) => WeirScenes.ArmTip(side);

        /// <summary>One stake: a thin pole, a little crooked, driven into the bed (from <see cref="WeirStakeDeep"/> below the land), its top cut pale.</summary>
        public static void WeirStake(MeshBuilder mb, Ground ground, Vector3 at, int seed, int i)
        {
            float h = WeirStakeH * (0.88f + 0.2f * Land.Hash3(seed, i, 4322));
            var g = ground(at);
            var tilt = Quaternion.Euler(Land.Hash3(seed, i, 4323) * 8f - 4f, 0f, Land.Hash3(seed, i, 4324) * 8f - 4f);
            mb.Box(g + Vector3.up * ((h - WeirStakeDeep) / 2f), new Vector3(0.013f, h + WeirStakeDeep, 0.013f), Palette.Timber, tilt);
            mb.Box(g + Vector3.up * h, new Vector3(0.014f, 0.005f, 0.014f), Palette.WoodLight, tilt);
        }

        /// <summary>The wattle between an arm's stakes: two low courses of woven branches, light and dark (the water runs through them).</summary>
        public static void WeirWattle(MeshBuilder mb, Ground ground, Vector3 a, Vector3 b, int seed, int side)
        {
            var dir = b - a;
            if (dir.sqrMagnitude < 1e-6f) return;
            var rot = Quaternion.LookRotation(dir.normalized, Vector3.up);
            for (int k = 0; k < 2; k++)
            {
                float y = -0.012f + k * 0.026f; // just over the canal's water (its bed is 0.045 under the land)
                var mid = (ground(a) + ground(b)) * 0.5f;
                var col = (k + (side > 0 ? 1 : 0)) % 2 == 0 ? Palette.Bark : Color.Lerp(Palette.Bark, Palette.Straw, 0.45f);
                mb.Box(mid + Vector3.up * y, new Vector3(0.008f, 0.014f, dir.magnitude), col, rot);
            }
        }

        /// <summary>The stakes for the build, lying in a bundle on the bank, tied with a twist of bark.</summary>
        public static void WeirBundle(MeshBuilder mb, Ground ground, Vector3 at, int seed)
        {
            var g = ground(at);
            var rot = Quaternion.Euler(90f, 20f, 0f);
            for (int i = 0; i < 5; i++)
            {
                var off = new Vector3((i % 3 - 1) * 0.012f, 0.007f + (i / 3) * 0.011f, (Land.Hash3(seed, i, 4325) - 0.5f) * 0.02f);
                mb.Box(g + off, new Vector3(0.011f, 0.011f, WeirStakeH), Palette.Timber, rot);
            }
            mb.Box(g + Vector3.up * 0.012f, new Vector3(0.04f, 0.02f, 0.008f), Palette.Bark, Quaternion.Euler(0f, 20f, 0f));
        }

        /// <summary>B19: the basket trap: a woven cone (its mouth toward the pond, local +z), light and dark rings, as View/WeirLife.cs draws it
        /// in the gap or lifted between two people. Built about its own middle, its axis along local z.</summary>
        public static void WeirTrap(MeshBuilder mb)
        {
            const int rings = 4;
            for (int i = 0; i < rings; i++)
            {
                float u = i / (float)(rings - 1);
                float r = Mathf.Lerp(WeirTrapR, WeirTrapR * 0.35f, u);
                var col = i % 2 == 0 ? Color.Lerp(Palette.Bark, Palette.Straw, 0.55f) : Palette.Bark;
                mb.Ico(new Vector3(0f, 0f, Mathf.Lerp(WeirTrapLen * 0.4f, -WeirTrapLen * 0.45f, u)), 1f, new Vector3(r, r, WeirTrapLen / rings * 0.75f), col, 0.08f);
            }
        }
    }
}
