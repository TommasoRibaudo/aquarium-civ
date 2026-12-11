// #878 (B91; decisions.md 2026-12-09, owner): the town's smokehouse and tannery, the owner's picks of research 25's options: smokehouse B (the
// chimney smokehouse, Bornholm) and tannery B (the tanner's house with a drying loft, Schiltach), one shape each coloured by the box's house set
// (A or C). Ported line for line from the Blender builders smoke_B / tan_B in
// F:/GameDev-media/building-looks/smokehouse-tannery/smoketan.py (with houses.py's helpers) through set A's kit (HouseKit, PiecesHouseLooks.cs),
// in the script's own space (x right, y back: the front is -y, z up; game units on a 0.46 x 0.40 design lot, Life.SmokeTanSpots).
// Windows and the lamp are #896 lamps (dark by day, lit at night); the hearth's embers glow. The smoke is not in the mesh: the game's own
// grey puffs rise from the chimney's top (FishRackView, SmokeTanSpots.Smoke.ChimneyTop). The script's ridge caps and frozen puffs are left out
// (the caps sit inside the lifted roof, docs/tooling.md 2026-12-04).
using AquariumCiv.Life;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class Pieces
    {
        // ---------------- colours (smoketan.py's: all palette or mixes of it) ----------------
        static readonly Color STDry = new(0.40f, 0.24f, 0.11f), STDryBelly = new(0.62f, 0.42f, 0.20f), STDryTail = new(0.30f, 0.18f, 0.08f); // FishRackPieces' dry fish
        static readonly Color STFresh = new(0.43f, 0.55f, 0.62f), STFreshBelly = new(0.86f, 0.89f, 0.88f);                                     // and the fresh one
        static readonly Color STGold = Mix(STDryBelly, Palette.Flowers[1], 0.45f);                       // the hot-smoked herring, gold-brown
        static readonly Color STBerry = Mix(new Color(0.55f, 0.12f, 0.38f), new Color(0.17f, 0.05f, 0.13f), 0.35f); // the berries half dried
        static readonly Color STHide = Mix(Palette.Hide, Palette.Canvas, 0.55f);           // a scraped, pale hide
        static readonly Color STShingle = Mix(Palette.WoodLight, Palette.Rock, 0.45f), STShingleDark = Mix(STShingle, Palette.Bark, 0.3f);
        static readonly Color STTar = Mix(Palette.Timber, Palette.Iron, 0.45f);
        static readonly Color STFalu = Mix(Palette.Terracotta, Palette.Ember, 0.35f);

        /// <summary>#878: which of the two buildings (the piece's kind says it; this is for the benches and tests).</summary>
        public enum SmokeTanLook { Smokehouse, Tannery }

        /// <summary>#878: the design's scale on a w x d lot (one scale, centred: nothing past the lot), the spots' too.</summary>
        static Matrix4x4 FitSmokeTan(float w, float d)
        {
            float k = SmokeTanSpots.Scale(w, d);
            var m = Matrix4x4.identity; m.m00 = k; m.m11 = k; m.m22 = k; // no TRS: the offline bench runs without the engine
            return m;
        }

        /// <summary>#878: draws the town's smokehouse (B) or tannery (B) in set <paramref name="set"/>'s colours on a w x d lot. <c>mb.M</c> is the
        /// lot's frame (origin = the lot's middle on the ground, local -z = the front); restored afterwards.</summary>
        public static void DrawSmokeTan(MeshBuilder mb, SmokeTanLook look, HouseSet set, float w, float d, int seed)
        {
            var saved = mb.M;
            mb.M = saved * FitSmokeTan(w, d);
            var k = new HouseKit(mb, seed, Phase(seed));
            var rng = new System.Random(5);
            if (look == SmokeTanLook.Smokehouse) SmokehouseB(k, set == HouseSet.C, rng);
            else TanneryB(k, set == HouseSet.C, rng);
            k.FlushFrames();
            mb.lamp = -1f; mb.emission = 0f; mb.sway = 0f;
            mb.M = saved;
        }

        // ---------------- smoketan.py's small helpers ----------------
        static void STRod(HouseKit k, Vector3 a, Vector3 b, float r, Color col, int n = 6)
        {
            var dd = b - a;
            k.Prism(a, r, r, dd.magnitude, n, col, R3.Up(dd));
        }

        static void STFish(HouseKit k, Vector3 top, int kind, float ang) // kind 0 dry, 1 fresh, 2 gold
        {
            Color back = kind == 0 ? STDry : kind == 1 ? STFresh : STGold;
            Color belly = kind == 0 ? STDryBelly : kind == 1 ? STFreshBelly : Mix(STGold, Palette.Plaster, 0.25f);
            Color tail = kind == 1 ? Mix(STFresh, Palette.Iron, 0.2f) : STDryTail;
            var R = R3.Rot(z: ang);
            k.Box(top + new Vector3(0, 0, -0.008f), new Vector3(0.013f, 0.004f, 0.009f), tail, R);
            k.Box(top + new Vector3(0, 0, -0.03f), new Vector3(0.015f, 0.007f, 0.034f), back, R, 0.55f);
            k.Box(top + new Vector3(0, 0, -0.051f), new Vector3(0.011f, 0.0074f, 0.012f), belly, R);
        }

        static void STFishRod(HouseKit k, float x0, float x1, float y, float z, int kind, float step, Color col, int n)
        {
            STRod(k, new Vector3(x0, y, z), new Vector3(x1, y, z), 0.004f, col, 5);
            for (int i = 0; i < n; i++) STFish(k, new Vector3(x0 + step * (i + 0.5f), y, z), kind, (i % 3 - 1) * 8f);
        }

        static void STLogs(HouseKit k, float x, float y, float rz, int n = 4, float r = 0.011f, float ln = 0.075f)
        {
            var R = R3.Rot(z: rz);
            for (int row = 0; row < 3; row++)
                for (int i = 0; i < n - row; i++)
                {
                    var c = new Vector3(x, y, 0) + R.Mul(new Vector3(0, (i - (n - 1 - row) * 0.5f) * r * 2.05f, r + row * r * 1.8f));
                    k.Prism(c - R.Mul(new Vector3(ln / 2f, 0, 0)), r, r, ln, 6, Mix(Palette.Bark, Palette.Rock, 0.25f), R * R3.Rot(y: 90f), top: Mix(Palette.WoodLight, Palette.Straw, 0.35f));
                }
        }

        static void STStump(HouseKit k, float x, float y, float h, float r) => k.Prism(new Vector3(x, y, 0), r * 1.1f, r, h, 7, Palette.Bark, top: Palette.WoodLight);

        static void STTub(HouseKit k, float x, float y, float r, float h, Color top)
        {
            k.Prism(new Vector3(x, y, 0), r * 0.95f, r, h, 9, Palette.WoodLight, top: top);
            foreach (float f in new[] { 0.25f, 0.75f }) k.Prism(new Vector3(x, y, h * f), r * 0.99f + 0.002f, r * 0.99f + 0.002f, 0.006f, 9, Palette.Iron, cap: false);
        }

        static void STBasket(HouseKit k, float x, float y, float r, float h, Color top) => k.Prism(new Vector3(x, y, 0), r * 0.8f, r, h, 8, HWattle, top: top);

        /// <summary>A flat trodden patch on the ground (smoketan.py's patch: a jittered ring fanned from its middle).</summary>
        static void STPatch(HouseKit k, float x, float y, float rx, float ry, Color col, int seed, int n = 14, float z = 0.003f)
        {
            var rng = new System.Random(seed);
            var pts = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                float a = 2f * Mathf.PI * i / n;
                pts[i] = new Vector3(x + Mathf.Cos(a) * rx * (0.92f + 0.12f * (float)rng.NextDouble()), y + Mathf.Sin(a) * ry * (0.92f + 0.12f * (float)rng.NextDouble()), z);
            }
            var c = new Vector3(x, y, z); var below = new Vector3(x, y, z - 0.01f);
            for (int i = 0; i < n; i++) k.Face(col, below, c, pts[i], pts[(i + 1) % n]);
        }

        static void STBarkSlab(HouseKit k, Vector3 c, System.Random rng, float sz = 1f)
        {
            float U(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var col = rng.Next(2) == 0 ? Palette.Bark : Mix(Palette.Bark, Palette.WoodLight, 0.35f);
            k.Box(c, new Vector3(0.04f * sz, 0.022f * sz, 0.007f), col, R3.Rot(z: U(0f, 180f), x: U(-25f, 25f), y: U(-20f, 20f)));
        }

        // ================================================================ the smokehouse (B)
        /// <summary>smoke_B: a low hut (A limewash on a stone footing under thatch, C tarred boards under shingle) with one tall white tapering
        /// chimney over the hearth, its hatch open on three rods of gold fish over the embers; the slatted lean-to on the left with the berry
        /// trays; the fish table, salt barrel, alder logs, rods leaning on the wall, the fish basket. #878 adds (B91.11) the bench at the
        /// chimney's foot (b.3's warm wall) and the lamp by the door (lit at night; the script drew it only in its night render).</summary>
        static void SmokehouseB(HouseKit k, bool c, System.Random rng)
        {
            Color walls = c ? STTar : Palette.Plaster, roof = c ? STShingle : Palette.Thatch, rim = c ? STShingleDark : HThatchDark;
            Color[] bands = c ? new[] { STShingle, STShingleDark } : new[] { Palette.Thatch, HThatchOld, Palette.Thatch };
            STPatch(k, 0f, -0.01f, 0.21f, 0.18f, Palette.Path, 5);
            const float cx = -0.045f, cy = 0.07f, w = 0.2f, d = 0.18f, wh = 0.2f, rh = 0.14f;
            var b = new HBody(cx, cy, w, d);
            k.Box(new Vector3(cx, cy, wh / 2f), new Vector3(w, d, wh), walls);
            if (c)
            {
                var boards = new[] { STTar, Mix(STTar, Palette.Timber, 0.35f) };
                foreach (int f in new[] { Front, Back, Left }) Planks(k, b, f, 0f, wh, boards, 0.03f);
                foreach (var (sx, sy) in new[] { (-1, -1), (-1, 1) }) k.Box(new Vector3(cx + sx * (w / 2f + 0.004f), cy + sy * (d / 2f + 0.004f), wh / 2f), new Vector3(0.022f, 0.022f, wh), Palette.Timber);
            }
            else k.Box(new Vector3(cx, cy, 0.015f), new Vector3(w + 0.012f, d + 0.012f, 0.03f), Palette.Stone); // a stone footing under the limewash
            k.GableEnds(cx, cy, wh, w, d, rh, walls);
            k.Gable(cx, cy, wh, w, d, rh, roof, 0.035f, 0.02f, c ? 0.024f : 0.03f, rim, nseg: 4, nx: 3, bands: bands);
            k.Door(b, Front, -0.03f, 0.08f, 0.18f, HouseKit.DoorKind.Plank);
            k.Window(b, Left, 0f, 0.11f, 0.05f, 0.045f, HouseKit.Win.Hole); // the script's shut board: a shutter hole here, so it lights at night (#896)
            // the chimney: a wide hearth block on the right, then a tall tapering stack, white (limewashed) in both sets
            const float hx = 0.125f, hy = 0.065f, hw = 0.15f, hd = 0.15f;
            var ledge = Mix(Palette.Plaster, Palette.Stone, 0.4f);
            k.Box(new Vector3(hx, hy, 0.11f), new Vector3(hw, hd, 0.22f), Palette.Plaster);
            k.Box(new Vector3(hx, hy, 0.015f), new Vector3(hw + 0.012f, hd + 0.012f, 0.03f), Palette.Stone);
            k.Box(new Vector3(hx, hy, 0.22f + 0.19f), new Vector3(hw, hd, 0.38f), Palette.Plaster, null, 0.42f);
            const float zt = 0.6f, tw = hw * 0.42f;
            k.Box(new Vector3(hx, hy, zt + 0.008f), new Vector3(tw + 0.02f, tw + 0.02f, 0.016f), ledge);
            k.Box(new Vector3(hx, hy, zt + 0.017f), new Vector3(tw * 0.6f, tw * 0.6f, 0.004f), HHole);
            k.Box(new Vector3(hx, hy - hd / 2f - 0.002f, 0.225f), new Vector3(hw + 0.004f, 0.012f, 0.012f), ledge); // the ledge where the stack starts
            // the hearth hatch on the front: dark, rods of small gold fish over the embers; its two doors open
            const float fy = hy - hd / 2f;
            k.Box(new Vector3(hx, fy - 0.002f, 0.105f), new Vector3(0.1f, 0.006f, 0.15f), HHole);
            foreach (float zz in new[] { 0.17f, 0.14f, 0.11f }) STFishRod(k, hx - 0.046f, hx + 0.046f, fy - 0.007f, zz, 2, 0.016f, Palette.Iron, 5);
            k.Mb.emission = 0.8f; // the embers glow by day and night (the forge's and oven's rule, PiecesTrades.Glow)
            k.Box(new Vector3(hx, fy - 0.005f, 0.04f), new Vector3(0.07f, 0.006f, 0.016f), Mix(Palette.Ember, Palette.Fire, 0.4f));
            k.Mb.emission = 0f;
            k.Box(new Vector3(hx, fy - 0.008f, 0.028f), new Vector3(0.1f, 0.012f, 0.01f), Palette.RockDark);
            for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(hx + s * 0.074f, fy - 0.035f, 0.105f), new Vector3(0.008f, 0.06f, 0.14f), Palette.Door, R3.Rot(z: s * 25f));
            for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(hx + s * 0.056f, fy - 0.006f, 0.105f), new Vector3(0.012f, 0.012f, 0.16f), Palette.Timber);
            k.Box(new Vector3(hx, fy - 0.006f, 0.187f), new Vector3(0.124f, 0.012f, 0.014f), Palette.Timber);
            // the berry loft: a slatted lean-to on the left, trays of berries seen through the gaps
            const float lx0 = -0.205f, lx1 = cx - w / 2f, ly0 = cy - d / 2f + 0.02f, ly1 = cy + d / 2f - 0.01f;
            float mx = (lx0 + lx1) / 2f, my = (ly0 + ly1) / 2f;
            k.Box(new Vector3(mx, my, 0.075f), new Vector3(lx1 - lx0 - 0.01f, ly1 - ly0 - 0.01f, 0.15f), Mix(HHole, Palette.Timber, 0.3f));
            foreach (float zz in new[] { 0.04f, 0.08f, 0.12f })
            {
                k.Box(new Vector3(mx + 0.002f, my, zz), new Vector3(lx1 - lx0 - 0.006f, ly1 - ly0 - 0.006f, 0.006f), Palette.WoodLight);
                k.Box(new Vector3(mx + 0.002f, my, zz + 0.005f), new Vector3(lx1 - lx0 - 0.016f, ly1 - ly0 - 0.016f, 0.004f), STBerry);
            }
            var slat = c ? STTar : Mix(Palette.WoodLight, Palette.Timber, 0.3f);
            for (int i = 0; i < 2; i++) k.Box(new Vector3(lx0 + 0.01f + i * 0.02f, ly0, 0.07f), new Vector3(0.011f, 0.008f, 0.14f), slat);   // the script's int(0.0599.. / 0.02) = 2
            for (int i = 0; i < 7; i++) k.Box(new Vector3(lx0, ly0 + 0.01f + i * 0.02f, 0.07f), new Vector3(0.008f, 0.011f, 0.14f), slat);
            foreach (float yy in new[] { ly0, ly1 }) k.Box(new Vector3(lx0, yy, 0.07f), new Vector3(0.016f, 0.016f, 0.14f), Palette.Timber);
            const float lz0 = 0.205f, lz1 = 0.165f;
            k.Thick(roof, 0.02f, rim, new Vector3(lx0 - 0.018f, ly0 - 0.025f, lz1), new Vector3(lx1 + 0.005f, ly0 - 0.025f, lz0),
                new Vector3(lx1 + 0.005f, ly1 + 0.02f, lz0), new Vector3(lx0 - 0.018f, ly1 + 0.02f, lz1));
            // the yard: the fish table, the salt barrel, an alder woodpile, empty rods leaning on the wall
            const float tx = 0.02f, ty = -0.12f;
            for (int s = -1; s <= 1; s += 2) STStump(k, tx + s * 0.04f, ty, 0.062f, 0.018f);
            k.Box(new Vector3(tx, ty, 0.068f), new Vector3(0.12f, 0.055f, 0.012f), Palette.WoodLight);
            for (int i = 0; i < 4; i++) k.Box(new Vector3(tx - 0.035f + i * 0.022f, ty + 0.004f * (i % 2), 0.077f), new Vector3(0.01f, 0.034f, 0.006f), STFresh, R3.Rot(z: 4f * (i - 1.5f)));
            k.Barrel(-0.12f, -0.12f);
            k.Box(new Vector3(-0.12f, -0.12f, 0.072f), new Vector3(0.05f, 0.05f, 0.004f), Palette.Plaster); // salt heaped in it
            STLogs(k, 0.175f, -0.13f, 90f, 4);
            for (int i = 0; i < 3; i++)
                STRod(k, new Vector3(-0.105f + i * 0.012f, cy - d / 2f - 0.035f, 0f), new Vector3(-0.1f + i * 0.012f, cy - d / 2f - 0.004f, 0.16f), 0.0035f, i % 2 == 1 ? Palette.Iron : Palette.Timber, 5);
            STBasket(k, 0.07f, -0.17f, 0.024f, 0.03f, STFresh);
            // B91.11: the warm wall's bench at the chimney's foot (its right side, facing out), and the lamp by the door (lit at night)
            k.Bench(0.209f, hy, 0.13f, 90f); // 0.13 long: two seats 0.07 apart
            var lamp = new Vector3(cx + 0.04f, cy - d / 2f - 0.015f, 0.17f);
            k.Box(lamp + new Vector3(0, 0, 0.022f), new Vector3(0.03f, 0.03f, 0.008f), Palette.Iron);
            k.LampBox(lamp, new Vector3(0.024f, 0.024f, 0.032f), Palette.Lamp);
        }

        // ================================================================ the tannery (B)
        /// <summary>tan_B: a tall narrow house (A plaster and timber frame on a stone footing, C stone below and falu red boards above) whose top
        /// storey is an open slatted loft hung with hides, three more over a rail out front; two round vats and the scraping beam under a little
        /// roof in the yard; the bench by the door; a heap of bark slabs.</summary>
        static void TanneryB(HouseKit k, bool c, System.Random rng)
        {
            Color upper = c ? STFalu : Palette.Plaster, slat = c ? STTar : Palette.Timber, roof = c ? STShingle : Palette.Thatch, rim = c ? STShingleDark : HThatchDark;
            float U(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            STPatch(k, 0f, -0.01f, 0.21f, 0.18f, Mix(Palette.Path, Palette.Mud, 0.3f), 9);
            const float cx = -0.072f, cy = 0.045f, w = 0.25f, d = 0.19f, g = 0.21f, u = 0.15f, l = 0.11f;
            var b = new HBody(cx, cy, w, d);
            if (!c)
            {
                k.Box(new Vector3(cx, cy, 0.02f), new Vector3(w + 0.016f, d + 0.016f, 0.04f), Palette.Stone);
                k.Box(new Vector3(cx, cy, g / 2f + 0.02f), new Vector3(w, d, g - 0.04f), Palette.PlasterWarm);
                k.Frame(b, Front, 0.04f, g, 4, false, tw: 0.02f); k.Frame(b, Left, 0.04f, g, 3, false, tw: 0.02f);
            }
            else
            {
                k.Box(new Vector3(cx, cy, g / 2f), new Vector3(w, d, g), Palette.Stone);
                for (int i = 0; i < 7; i++) k.FBox(b, Front, U(-w / 2f + 0.04f, w / 2f - 0.04f), U(0.03f, g - 0.03f), 0.04f, 0.022f, 0.002f, i % 2 == 0 ? Palette.RockDark : Palette.RockLight);
                for (int i = 0; i < 4; i++) k.FBox(b, Left, U(-d / 2f + 0.04f, d / 2f - 0.04f), U(0.03f, g - 0.03f), 0.04f, 0.022f, 0.002f, i % 2 == 0 ? Palette.RockDark : Palette.RockLight);
            }
            var bu = new HBody(cx, cy, w, d); const float zu = g;
            k.Box(new Vector3(cx, cy, zu + u / 2f), new Vector3(w, d, u), upper);
            if (!c)
            {
                k.Frame(bu, Front, zu, zu + u, 4, true, true, tw: 0.02f); k.Frame(bu, Left, zu, zu + u, 3, tw: 0.02f);
            }
            else
            {
                var boards = new[] { STFalu, Mix(STFalu, Palette.Bark, 0.15f) };
                foreach (int f in new[] { Front, Left, Right }) Planks(k, bu, f, zu, zu + u, boards, 0.03f); // the back's boards left out (the trades' C houses' rule, and the 5500 budget): the red wall shows
                foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    k.Box(new Vector3(cx + sx * (w / 2f + 0.005f), cy + sy * (d / 2f + 0.005f), zu + u / 2f), new Vector3(0.022f, 0.022f, u), Palette.Plaster);
            }
            k.FBox(b, Front, 0f, zu, w + 0.02f, 0.018f, 0.016f, Palette.Timber);
            // the loft: open on the front and the camera's side, slats with gaps, hides hanging inside
            const float zl = zu + u;
            k.Box(new Vector3(cx, cy + 0.01f, zl + l / 2f), new Vector3(w - 0.03f, d - 0.04f, l), Mix(HHole, Palette.Timber, 0.25f));
            k.Box(new Vector3(cx, cy, zl + 0.006f), new Vector3(w + 0.01f, d + 0.01f, 0.012f), Palette.Timber);
            for (int i = 0; i < 6; i++)
            {
                float x = cx - w / 2f + 0.035f + i * (w - 0.07f) / 5f;
                k.Box(new Vector3(x, cy - d / 2f + 0.035f, zl + l / 2f - 0.006f), new Vector3(0.05f, 0.004f, l - 0.03f), i % 2 == 0 ? Palette.Hide : STHide, R3.Rot(z: (i % 3 - 1) * 6f));
            }
            for (int i = 0; i < 3; i++)
                k.Box(new Vector3(cx - w / 2f + 0.035f, cy - d / 2f + 0.05f + i * 0.05f, zl + l / 2f - 0.006f), new Vector3(0.004f, 0.04f, l - 0.03f), i % 2 == 0 ? STHide : Palette.Hide);
            for (int i = 0; i < 10; i++) k.Box(new Vector3(cx - w / 2f + 0.012f + i * 0.024f, cy - d / 2f, zl + l / 2f), new Vector3(0.012f, 0.008f, l), slat);
            for (int i = 0; i < 7; i++) k.Box(new Vector3(cx - w / 2f, cy - d / 2f + 0.012f + i * 0.024f, zl + l / 2f), new Vector3(0.008f, 0.012f, l), slat);
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) }) k.Box(new Vector3(cx + sx * w / 2f, cy + sy * d / 2f, zl + l / 2f), new Vector3(0.02f, 0.02f, l), Palette.Timber);
            k.Box(new Vector3(cx + w / 2f - 0.004f, cy, zl + l / 2f), new Vector3(0.008f, d, l), upper); // the right side closed
            k.Box(new Vector3(cx, cy + d / 2f - 0.004f, zl + l / 2f), new Vector3(w, 0.008f, l), upper);
            const float ze = zl + l, rh = 0.17f;
            k.GableEnds(cx, cy, ze, w, d, rh, upper);
            k.Gable(cx, cy, ze, w, d, rh, Palette.Terracotta, 0.022f, 0.022f, 0.028f, HTerraDark, nseg: 5, nx: 3, bands: new[] { Palette.Terracotta, HTerraDark });
            STRod(k, new Vector3(cx - w / 2f - 0.01f, cy - d / 2f - 0.022f, zl + 0.065f), new Vector3(cx + w / 2f + 0.01f, cy - d / 2f - 0.022f, zl + 0.065f), 0.005f, Palette.Timber, 5);
            for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(cx + s * (w / 2f - 0.02f), cy - d / 2f - 0.012f, zl + 0.065f), new Vector3(0.01f, 0.024f, 0.01f), Palette.Timber);
            float[] us = { -0.085f, -0.015f, 0.06f };
            for (int i = 0; i < 3; i++)
            {
                var col = i == 1 ? Palette.Hide : STHide;
                k.Box(new Vector3(cx + us[i], cy - d / 2f - 0.027f, zl + 0.037f), new Vector3(0.055f, 0.004f, 0.06f), col, R3.Rot(z: (i - 1) * 4f));
                k.Box(new Vector3(cx + us[i], cy - d / 2f - 0.017f, zl + 0.06f), new Vector3(0.055f, 0.004f, 0.02f), Mix(col, Palette.Bark, 0.2f));
            }
            // door, windows (#896: dark by day, lit at night), the lantern
            var win = c ? HouseKit.Win.White : HouseKit.Win.Glazed;
            k.Door(b, Front, 0.06f, 0.085f, 0.18f, HouseKit.DoorKind.Plank);
            k.Window(b, Front, -0.06f, 0.12f, 0.06f, 0.055f, win);
            k.Window(bu, Front, -0.06f, zu + 0.08f, 0.055f, 0.055f, win);
            k.Window(bu, Front, 0.06f, zu + 0.08f, 0.055f, 0.055f, win);
            k.Window(bu, Left, 0f, zu + 0.08f, 0.05f, 0.05f, win);
            k.Lantern(b, Front, 0f, 0.17f);
            // the yard (right): two round vats, the beam under a little roof, a bark heap
            STTub(k, 0.15f, -0.13f, 0.045f, 0.06f, Mix(Palette.Mud, HHole, 0.4f));
            STTub(k, 0.165f, -0.035f, 0.038f, 0.055f, Mix(Palette.Ember, Palette.Bark, 0.55f));
            const float rx0 = 0.085f, rx1 = 0.215f, ry0 = 0.05f, ry1 = 0.17f;
            foreach (float x in new[] { rx0, rx1 })
            {
                k.Prism(new Vector3(x, ry0, 0), 0.007f, 0.007f, 0.25f, 6, Palette.Timber); // #878 round 2: 0.08 higher, a tall tanner's head clears it at the beam
                k.Prism(new Vector3(x, ry1, 0), 0.007f, 0.007f, 0.225f, 6, Palette.Timber);
            }
            k.Thick(roof, 0.018f, rim, new Vector3(rx0 - 0.012f, ry0 - 0.02f, 0.26f), new Vector3(rx1 + 0.012f, ry0 - 0.02f, 0.26f),
                new Vector3(rx1 + 0.012f, ry1 + 0.015f, 0.235f), new Vector3(rx0 - 0.012f, ry1 + 0.015f, 0.235f));
            Vector3 a = new(0.1f, 0.07f, 0.01f), bb = new(0.2f, 0.13f, 0.085f);
            STRod(k, a, bb, 0.012f, Mix(Palette.WoodLight, Palette.Bark, 0.3f), 8);
            for (int s = -1; s <= 1; s += 2) STRod(k, new Vector3(0.2f + s * 0.02f, 0.14f, 0f), new Vector3(0.195f, 0.128f, 0.08f), 0.005f, Palette.Timber, 5);
            var mid = a + (bb - a) * 0.7f; var dd = (bb - a).normalized;
            float yaw = Mathf.Atan2(dd.y, dd.x) * Mathf.Rad2Deg, ang = Mathf.Atan2(dd.z, Mathf.Sqrt(dd.x * dd.x + dd.y * dd.y)) * Mathf.Rad2Deg;
            k.Box(mid + new Vector3(0, 0, 0.012f), new Vector3(0.06f, 0.035f, 0.005f), STHide, R3.Rot(z: yaw) * R3.Rot(y: -ang));
            k.Bench(cx - 0.04f, cy - d / 2f - 0.05f, 0.12f);
            for (int i = 0; i < 8; i++) STBarkSlab(k, new Vector3(-0.175f + U(-0.02f, 0.02f), -0.12f + U(-0.03f, 0.03f), 0.008f + i * 0.003f), rng);
        }
    }
}
