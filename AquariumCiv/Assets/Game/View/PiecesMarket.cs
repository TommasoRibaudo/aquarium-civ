// #922 (building looks wave 1, research 35, decisions 2026-12-06): the market's looks, ported from the owner-approved Blender builders in
// F:/GameDev-media/building-looks/market/market.py (a_v1_booth, c_v1_bod, a_t1_house, a_t2_stone, c_t1_hall, c_t2_row, a_s1_canvas,
// a_s2_shutter, c_s1_red, c_s2_sail and their small parts) on houses.py's helpers. Like the house looks (#894/#895) the builders keep
// the script's own space and numbers (x right, y back: the front is -y, z up; game units) through the house kit (HouseKit, which maps each
// point to the lot as (x, z, y) and winds every face away from its part's middle).
// What differs from the renders, on purpose:
// - Windows go through #896's mechanism (dark glass or a shutter hole by day, lit at night: HouseKit.Window / Lit); lanterns are lamps.
// - The goods the renders lay on the lot's trestles are drawn always (the mesh does not change by the hour); the stalls' goods are
//   StallProps' (by the stock, bare before the setting out and after the packing up), drawn by StallGoods below.
// - Board walls are cut round their windows and doors (set C's rule 2), drawn after them; the logs of the C store are cut round its
//   back window's hole, which the render's logs hid.
// - Parts the roof's lift buried (the ridge caps of AT1 and CT1) and the sacks inside AT2's solid arcade are left out (docs/tooling.md
//   2026-12-04: parts the lift buried).
// - CS2's posts and ridge stand 0.045 back of the counter's middle (the render's 0.01 put a tarred post in the way out from under the
//   counter, B54.s); CT2 has a door in its right gable end for the setting-out crate (B84.a, research 35 §5); its right window moves off.
// - The stalls' stock stands at the counter's back ends (x +-0.11, as the renders), and StallGoods' level crates stand at the front
//   corners (x +-0.09), clear of the stallholder's spot (0.09 behind the counter) and the shopper's (0.12 in front).
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>#922: the market lot's look. Village: AV1 (A, a thatched booth on posts), CV1 (C, a turf-roofed log store with a shutter
    /// counter). Town: AT1 (A, a timber market house on braced posts), AT2 (A, a stone arcade hall), CT1 (C, a red hall on white posts), CT2
    /// (C, a row of three shutter booths under one shingle roof).</summary>
    public enum MarketLook { AV1, CV1, AT1, AT2, CT1, CT2 }

    /// <summary>#922: a town stall's design: AS1 (a canvas booth), AS2 (an A shutter booth), CS1 (a C red booth), CS2 (a sailcloth tilt).</summary>
    public enum StallDesign { AS1, AS2, CS1, CS2 }

    public static partial class Pieces
    {
        /// <summary>#922: the stallholder's spot behind a stall's counter and the shopper's in front of it (lot-local z; MarketScenes'
        /// BehindCounter and BeforeCounter): no stall part may stand there (MarketLookTests).</summary>
        public const float StallSellerZ = 0.09f, StallShopperZ = -0.12f;

        /// <summary>#922: the market lot's drawing reaches this far from the lot's middle at scale 1 (x half-width, the front, the back), in the
        /// script's numbers: every look fits the smallest market lot (0.54 x 0.40); a smaller one draws it smaller.</summary>
        const float MarketHalfW = 0.27f, MarketHalfD = 0.2f;

        /// <summary>#922: the market lot's look on a <paramref name="w"/> x <paramref name="d"/> lot (mb.M: the lot's frame, the front at
        /// local -z), at scale 1 where it fits.</summary>
        public static void DrawMarketLook(MeshBuilder mb, MarketLook look, float w, float d, int seed)
        {
            var saved = mb.M;
            float k = MarketScale(w, d);
            var m = Matrix4x4.identity; m.m00 = k; m.m11 = k; m.m22 = k; // a scale only (no TRS: the offline bench runs without the engine)
            mb.M = saved * m;
            var use = PartsBegin(mb); // B87: Only draws CV1's fish alone
            var kit = new HouseKit(use, seed, Phase(seed));
            var mk = new Mk(kit, Phase(seed), seed);
            switch (look)
            {
                case MarketLook.AV1: mk.AV1Booth(); break;
                case MarketLook.CV1: mk.CV1Store(); break;
                case MarketLook.AT1: mk.AT1House(); break;
                case MarketLook.AT2: mk.AT2Stone(); break;
                case MarketLook.CT1: mk.CT1Hall(); break;
                default: mk.CT2Row(); break;
            }
            kit.FlushFrames();
            PartsEnd(use, mb);
            mb.lamp = -1f; mb.emission = 0f;
            mb.M = saved;
        }

        /// <summary>The scale the market look is drawn at on a w x d lot (1 on every market lot Encyclopedia makes).</summary>
        public static float MarketScale(float w, float d) => Mathf.Min(1f, Mathf.Min(w > 0f ? w / (2f * MarketHalfW) : 1f, d > 0f ? d / (2f * MarketHalfD) : 1f));

        /// <summary>#922 (B84.a): where the setting-out crate is fetched, lot-local (x, z; the front at -z), when the look's door is not the
        /// front middle the sim's door point stands before (Lot.doorX/doorZ): CT2's door is in its right gable end. False for every other look.</summary>
        public static bool MarketDoorLocal(MarketLook look, float w, float d, out Vector2 at)
        {
            at = default;
            if (look != MarketLook.CT2) return false;
            at = new Vector2(CT2W / 2f + 0.07f, 0f) * MarketScale(w, d);
            return true;
        }

        const float CT2W = 0.46f;

        /// <summary>#922: a town stall (the plaza's or the green rim's): its counter top at <see cref="MarketGeo.CounterTop"/>, inside the
        /// stall footprint (TownStalls.StallW x StallD), open under the counter end to end (B54.s), the stock at the back ends. Local -z is the
        /// customer side. <paramref name="seed"/>: the stall's dyed cloth or shutter colour.</summary>
        public static void DrawStall(MeshBuilder mb, StallDesign design, int seed)
        {
            var use = PartsBegin(mb); // B87: Only draws the AS2 / CS1 shutter alone
            var kit = new HouseKit(use, seed, Phase(seed));
            var mk = new Mk(kit, Phase(seed), seed);
            switch (design)
            {
                case StallDesign.AS1: mk.AS1Canvas(); break;
                case StallDesign.AS2: mk.Booth(Palette.Timber, Palette.WoodLight, MkShingle, MkShingleDark, Mix(mk.Dye, Palette.WoodLight, 0.45f), Palette.Timber, null); break;
                case StallDesign.CS1: mk.Booth(Palette.Plaster, MkFaluRed, MkShingle, MkShingleDark, Mix(MkFaluRed, Palette.Bark, 0.08f), Palette.Plaster, Palette.Plaster); break;
                default: mk.CS2Sail(); break;
            }
            PartsEnd(use, mb);
            mb.lamp = -1f; mb.emission = 0f;
        }

        /// <summary>#154 (moved from StallProps for #922): what's on a stall's counter by its stock: produce heaps on the left, pots on the
        /// right, loaves over the front edge; a crate of goods per level (1-3) on the ground at the front corners (x +-0.09; the third on
        /// the left one), so the level reads past the awning at the default zoom and the shopper's spot 0.12 in front stays free (#922: the
        /// crates stood across the front at 0.14, where the shopper stops).</summary>
        public static void StallGoods(MeshBuilder mb, int produce, int goods, int bread)
        {
            const float Top = 0.1f; // MarketGeo.CounterTop
            for (int i = 0; i < produce * 3; i++)
            {
                int row = i / 3, n = i % 3;
                float y = Top + 0.034f + (row == 2 ? 0.066f : row == 1 ? 0.03f : 0f);
                float z = row == 0 ? -0.04f : row == 1 ? -0.008f : -0.024f;
                mb.Ico(new Vector3(-0.112f + n * 0.05f, y, z), 0.036f, Vector3.one, n == 1 ? Palette.Wheat : Palette.Ember, 0.1f);
            }
            // #922: the pots and loaves a little narrower and closer, so the third stays on the counter (it stood 0.014 past the stall's side)
            for (int i = 0; i < goods; i++)
                mb.Prism(new Vector3(0.03f + i * 0.046f, Top, -0.018f), 0.028f, 0.02f, 0.08f, 6, Color.Lerp(Palette.Terracotta, Palette.SoilLight, i * 0.25f), topCol: Palette.Door);
            for (int i = 0; i < bread; i++)
                mb.Ico(new Vector3(0.03f + i * 0.046f, Top + 0.02f, -0.056f), 0.026f, new Vector3(1.25f, 0.75f, 0.9f), new Color(0.73f, 0.45f, 0.2f), 0.08f);
            int level = Mathf.Max(produce, Mathf.Max(goods, bread));
            var fill = new[] { Palette.Ember, Palette.Wheat, Palette.Terracotta };
            for (int i = 0; i < level; i++)
            {
                float x = i == 1 ? StallCrateX : -StallCrateX, y = i == 2 ? StallCrateH : 0f;
                mb.Box(new Vector3(x, y + StallCrateH / 2f, StallCrateZ), new Vector3(0.06f, StallCrateH, 0.055f), Palette.WoodLight);
                mb.Ico(new Vector3(x - 0.013f, y + StallCrateH + 0.012f, StallCrateZ), 0.02f, Vector3.one, fill[i % fill.Length], 0.1f);
                mb.Ico(new Vector3(x + 0.013f, y + StallCrateH + 0.012f, StallCrateZ), 0.02f, Vector3.one, fill[(i + 1) % fill.Length], 0.1f);
            }
        }

        /// <summary>#922: the level crates' middle (x +-, z) and height: the front corners, inside the stall's width, clear of the shopper.</summary>
        public const float StallCrateX = 0.09f, StallCrateZ = -0.105f, StallCrateH = 0.05f;

        // ---------------- colours (houses.py's derived palette; set C's moderate falu red, #895) ----------------
        static readonly Color MkCanvas = Mix(Palette.Canvas, Palette.Loam, 0.18f);
        static readonly Color MkShingle = Mix(Palette.WoodLight, Palette.Rock, 0.45f);
        static readonly Color MkShingleDark = Mix(MkShingle, Palette.Bark, 0.3f);
        static readonly Color MkTar = Mix(Palette.Timber, Palette.Iron, 0.45f);
        static readonly Color MkFaluRed = Mix(Palette.Terracotta, Palette.Ember, 0.2f);
        static readonly Color MkLog = Mix(Palette.Timber, Palette.Bark, 0.5f);

        /// <summary>One market drawing: market.py's builders and small parts on the house kit.</summary>
        sealed class Mk
        {
            readonly HouseKit k;
            readonly float p0;
            /// <summary>The stall's one dyed colour (market.py's stall_seed: a tunic colour, by the stall's seed).</summary>
            public readonly Color Dye;

            public Mk(HouseKit k, float phase, int seed) { this.k = k; p0 = phase; Dye = Palette.Tunics[Mathf.Abs(seed) % Palette.Tunics.Length]; }

            static Vector3 V(float x, float y, float z) => new(x, y, z);
            static Vector3 S(float x, float y, float z) => new(x, y, z);

            // ================================================================ small parts
            void Post(float x, float y, float z0, float h, float s = 0.022f, Color? col = null, float tilt = 0f)
            {
                R3? r = null;
                if (tilt > 0f) { float rx = k.Uni(-tilt, tilt), ry = k.Uni(-tilt, tilt); r = R3.Rot(x: rx, y: ry); }
                k.Box(V(x, y, z0 + h / 2f), S(s, s, h), col ?? Palette.Timber, r);
            }

            /// <summary>A flat board from the front edge (y0, z0) to the back edge (y1, z1), w wide, t thick (a pent roof, a canvas tilt).</summary>
            void Slope(float cx, float w, float y0, float z0, float y1, float z1, float t, Color col, Color? rim = null) =>
                k.Thick(col, t, rim, V(cx - w / 2f, y0, z0), V(cx + w / 2f, y0, z0), V(cx + w / 2f, y1, z1), V(cx - w / 2f, y1, z1));

            /// <summary>The market counter every stall keeps: its top at 0.1 (MarketGeo.CounterTop), open between its legs (B54.s).</summary>
            void Counter(float cx = 0f, float cy = 0f, float w = 0.26f, float d = 0.12f, Color? top = null, Color? legs = null, bool boards = false)
            {
                var t = top ?? Palette.WoodLight;
                k.Box(V(cx, cy, 0.0925f), S(w, d, 0.015f), t);
                if (boards) for (int s = -1; s <= 1; s += 2) k.Box(V(cx, cy + s * d / 6f, 0.1003f), S(w, 0.003f, 0.0012f), Mix(t, Palette.Bark, 0.4f));
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        k.Box(V(cx + sx * (w / 2f - 0.012f), cy + sy * (d / 2f - 0.012f), 0.0425f), S(0.014f, 0.014f, 0.085f), legs ?? Palette.WoodLight);
            }

            void Trestle(float cx, float cy, float w = 0.24f, float d = 0.1f, float rz = 0f)
            {
                var R = R3.Rot(z: rz); var o = V(cx, cy, 0f);
                k.Box(o + R.Mul(V(0f, 0f, 0.093f)), S(w, d, 0.014f), Palette.WoodLight, R);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        k.Box(o + R.Mul(V(sx * (w / 2f - 0.025f), sy * 0.02f, 0.043f)), S(0.012f, 0.012f, 0.095f), Palette.Timber, R * R3.Rot(x: sy * 14f));
            }

            /// <summary>houses.py's ball (a UV sphere, scaled per axis).</summary>
            void Ball(Vector3 c, float r, Color col, Vector3? sc = null, int seg = 6, int rings = 4)
            {
                var s = sc ?? Vector3.one;
                Vector3 Pt(int i, int j)
                {
                    float th = Mathf.PI * i / rings, ph = 2f * Mathf.PI * j / seg;
                    return c + new Vector3(Mathf.Sin(th) * Mathf.Cos(ph) * r * s.x, Mathf.Sin(th) * Mathf.Sin(ph) * r * s.y, Mathf.Cos(th) * r * s.z);
                }
                for (int i = 0; i < rings; i++)
                    for (int j = 0; j < seg; j++)
                    {
                        Vector3 a = Pt(i, j), b = Pt(i, j + 1), cc = Pt(i + 1, j + 1), dd = Pt(i + 1, j);
                        if (i == 0) k.Face(col, c, a, cc, dd);
                        else if (i == rings - 1) k.Face(col, c, a, b, cc);
                        else k.Face(col, c, a, b, cc, dd);
                    }
            }

            void Apples(float x, float y, float z, int n = 3, Color? col = null, float r = 0.014f)
            {
                for (int i = 0; i < n; i++) Ball(V(x + (i - (n - 1) / 2f) * r * 1.8f, y + 0.006f * (i % 2), z + r), r, col ?? Palette.Ember, null, 5, 3);
            }

            void Basket(float x, float y, float z = 0f, float r = 0.03f, Color? fill = null)
            {
                k.Prism(V(x, y, z), r * 0.8f, r, r * 1.1f, 7, HWattle, top: Mix(HWattle, Palette.Bark, 0.3f));
                if (fill.HasValue) Ball(V(x, y, z + r * 1.05f), r * 0.85f, fill.Value, S(1f, 1f, 0.45f), 6, 3);
            }

            void Sack(float x, float y, float z = 0f, float r = 0.026f, Color? col = null)
            {
                var c = col ?? Palette.Canvas;
                Ball(V(x, y, z + r * 1.2f), r, c, S(1f, 1f, 1.3f), 6, 4);
                k.Prism(V(x, y, z + r * 2.4f), r * 0.35f, r * 0.2f, r * 0.5f, 5, c);
            }

            void Cheese(float x, float y, float z = 0f) => k.Prism(V(x, y, z), 0.022f, 0.022f, 0.016f, 8, HGold, top: Mix(HGold, Palette.Plaster, 0.4f));

            void Bolt(float x, float y, float z, Color col, float ln = 0.06f) => k.Prism(V(x - ln / 2f, y, z + 0.012f), 0.012f, 0.012f, ln, 6, col, R3.Rot(y: 90f));

            void Pot(float x, float y, float z) => k.Prism(V(x, y, z), 0.016f, 0.012f, 0.035f, 6, Palette.Terracotta, top: HHole);

            /// <summary>A horn lantern hung from a beam: pale by day, a lamp at night.</summary>
            void LampHung(float x, float y, float z)
            {
                k.Box(V(x, y, z + 0.02f), S(0.004f, 0.004f, 0.04f), Palette.Iron);
                k.LampBox(V(x, y, z - 0.01f), S(0.026f, 0.026f, 0.032f), HHorn);
                k.Box(V(x, y, z + 0.008f), S(0.032f, 0.032f, 0.008f), Palette.Iron);
            }

            /// <summary>A small vent high in a gable end, always dark (owner 2026-12-11, feedback#141: only real windows light up).</summary>
            void VentGlint(HBody gb, int f, float v, float w, float h) => k.FBox(gb, f, 0f, v, w, h, 0.006f, Palette.ShutterHole, 0f, 0.002f); // dark, never lit (feedback#141)

            /// <summary>A shutter-board front (the medieval shop and market booth): the lower shutter folded down onto two legs is the counter
            /// (its top at 0.1), the upper one propped up as a little awning. yf = the front face; the counter reaches drop in front of it.</summary>
            void Shutters(float cx, float yf, float zhi, float w, Color outer, Color? edge = null, float drop = 0.06f, float up = 0.08f, float ang = 62f)
            {
                k.Box(V(cx, yf - drop / 2f, 0.0935f), S(w, drop, 0.013f), Palette.WoodLight);
                for (int s = -1; s <= 1; s += 2) k.Box(V(cx, yf - drop / 2f + s * drop / 5f, 0.1004f), S(w, 0.003f, 0.0012f), Mix(Palette.WoodLight, Palette.Bark, 0.4f));
                for (int sx = -1; sx <= 1; sx += 2) k.Box(V(cx + sx * (w / 2f - 0.01f), yf - drop + 0.008f, 0.0435f), S(0.012f, 0.012f, 0.087f), Palette.Timber);
                PropShutter(cx, w, yf, zhi, up, ang, outer, edge, w, V(0f, yf - drop + 0.006f, 0.1f));
            }

            /// <summary>The propped shutter itself: a board hinged at (yh, zh), turned ang about x, with an edge trim, and two props from the
            /// counter's front corners (<paramref name="foot"/>: their foot's y and z) to its tip.</summary>
            void PropShutter(float cx, float w, float yh, float zh, float up, float ang, Color board, Color? edge, float propW, Vector3 foot, float propInset = 0.01f, HouseKit kit = null)
            {
                var k = kit ?? this.k;
                float a = ang * Mathf.Deg2Rad, sa = Mathf.Sin(a), ca = Mathf.Cos(a);
                var c = V(cx, yh - sa * up / 2f, zh + ca * up / 2f);
                var R = R3.Rot(x: ang);
                k.Box(c, S(w, 0.01f, up), board, R);
                if (edge.HasValue) k.Box(c + V(0f, -sa * (up / 2f - 0.006f), ca * (up / 2f - 0.006f)), S(w + 0.004f, 0.013f, 0.012f), edge.Value, R);
                if (propW <= 0f) return; // shut: no props (B87.a lays them under the counter)
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    var q0 = V(cx + sx * (propW / 2f - propInset), foot.y, foot.z);
                    var q1 = V(cx + sx * (propW / 2f - propInset), yh - sa * up, zh + ca * up);
                    var dq = q1 - q0;
                    k.Prism(q0, 0.003f, 0.003f, dq.magnitude, 4, Palette.Timber, R3.Up(dq));
                }
            }

            /// <summary>Horizontal logs over a wall face, cut round its openings (draw them first).</summary>
            void LogsFace(HBody b, int f, float z0, float z1, int n = 6)
            {
                b.Face(f, out _, out _, out _, out float L);
                for (int i = 0; i < n; i++)
                {
                    float zc = z0 + (z1 - z0) * (i + 0.5f) / n, hh = (z1 - z0) / n * 0.82f;
                    CutFBox(b, f, new Vector4(-L / 2f - 0.015f, L / 2f + 0.015f, zc - hh / 2f, zc + hh / 2f), 0.008f, i % 2 == 0 ? Palette.Bark : Mix(Palette.Timber, Palette.Bark, 0.5f));
                }
            }

            /// <summary>Upright boards over a wall face, cut round its doors and windows (set C's rule 2: draw the openings first).</summary>
            void PlankWall(HBody b, int f, float z0, float z1, Color[] cols, float step = 0.035f)
            {
                b.Face(f, out _, out _, out _, out float L);
                int n = (int)(L / step);
                for (int i = 0; i < n; i++)
                {
                    float u = -L / 2f + step * (i + 0.5f), hw = step * 0.45f;
                    CutFBox(b, f, new Vector4(u - hw, u + hw, z0, z1), 0.006f, cols[i % cols.Length]);
                }
            }

            /// <summary>A rectangle on a face (u from, u to, z from, z to) less the face's openings, in boxes.</summary>
            void CutFBox(HBody b, int f, Vector4 r, float depth, Color col)
            {
                var parts = new System.Collections.Generic.List<Vector4> { r };
                foreach (var g in b.gaps[f])
                {
                    var next = new System.Collections.Generic.List<Vector4>();
                    foreach (var p in parts)
                    {
                        if (g.y <= p.x || g.x >= p.y || g.w <= p.z || g.z >= p.w) { next.Add(p); continue; }
                        if (g.x > p.x) next.Add(new Vector4(p.x, g.x, p.z, p.w));
                        if (g.y < p.y) next.Add(new Vector4(g.y, p.y, p.z, p.w));
                        float lo = Mathf.Max(p.x, g.x), hi = Mathf.Min(p.y, g.y);
                        if (g.z > p.z) next.Add(new Vector4(lo, hi, p.z, g.z));
                        if (g.w < p.w) next.Add(new Vector4(lo, hi, g.w, p.w));
                    }
                    parts = next;
                }
                foreach (var p in parts)
                    if (p.y - p.x > 0.004f && p.w - p.z > 0.004f) k.FBox(b, f, (p.x + p.y) / 2f, (p.z + p.w) / 2f, p.y - p.x, p.w - p.z, depth, col);
            }

            void FishRack(float x, float y, float rz)
            {
                var R = R3.Rot(z: rz); var o = V(x, y, 0f);
                for (int s = -1; s <= 1; s += 2) k.Box(o + R.Mul(V(s * 0.07f, 0f, 0.09f)), S(0.012f, 0.012f, 0.18f), Palette.Bark, R);
                k.Box(o + R.Mul(V(0f, 0f, 0.175f)), S(0.16f, 0.01f, 0.01f), Palette.Bark, R);
                // B87.b: the fish follow the day (CampLife draws them apart in play: the catch hung at 7 h, sold, taken in at 16 h)
                var fk = PartKit(k);
                if (fk == null) return;
                int n = TradeParts == PartsMode.Only ? Mathf.Clamp(PartsFish, 0, 5) : 5;
                for (int i = 0; i < n; i++) fk.Box(o + R.Mul(V(-0.055f + i * 0.0275f, 0f, 0.14f)), S(0.012f, 0.005f, 0.06f), i % 2 == 0 ? Palette.RockLight : Palette.Stone, R);
            }

            /// <summary>Crossed gable boards (the "horns") at the ridge's ends (houses.py's finials).</summary>
            void Finials(float cy, float ze, float rh, float x0, float x1)
            {
                foreach (float x in new[] { x0, x1 })
                    for (int s = -1; s <= 1; s += 2)
                        k.Box(V(x, cy - s * 0.01f, ze + rh - 0.02f) + V(0f, s * 0.03f, 0.04f), S(0.014f, 0.012f, 0.11f), Palette.Timber, R3.Rot(x: 38f * s));
            }

            // ================================================================ the village market lot
            /// <summary>AV1: a thatched market booth on earthfast posts, a trestle counter along its open front, a hurdle at its back (the
            /// village roof rules: the roof bigger than the walls, posts in the ground, no tile).</summary>
            public void AV1Booth()
            {
                const float w = 0.38f, d = 0.22f, ze = 0.235f;
                foreach (float x in new[] { -w / 2f, 0f, w / 2f })
                    foreach (float y in new[] { -d / 2f, d / 2f }) Post(x, y, 0f, ze + 0.02f, 0.026f, Palette.Bark, 2.5f);
                k.Hip(0f, 0f, ze, w, d, 0.19f, HThatchOld, oh: 0.06f, t: 0.05f, rim: HThatchDark, ridge: 0.07f);
                k.Hurdle(new Vector2(-w / 2f + 0.01f, d / 2f - 0.005f), new Vector2(w / 2f - 0.01f, d / 2f - 0.005f), 0.12f);
                const float fy = -d / 2f - 0.035f;
                Trestle(-0.07f, fy, 0.2f, 0.09f); Trestle(0.13f, fy + 0.01f, 0.12f, 0.08f, 6f);
                Apples(-0.13f, fy, 0.1f); Cheese(-0.07f, fy - 0.01f, 0.1f); Cheese(-0.035f, fy + 0.01f, 0.1f);
                Basket(0f, fy, 0.1f, 0.022f, Palette.Straw); Bolt(0.13f, fy + 0.01f, 0.1f, Mix(Palette.Tunics[1], Palette.Canvas, 0.4f), 0.07f);
                Sack(-0.12f, 0.05f); Sack(-0.07f, 0.06f);
                Basket(0.11f, 0.04f, 0f, 0.03f, Palette.Ember); Basket(0.16f, 0f, 0f, 0.026f, Palette.LeafB);
                LampHung(0f, -d / 2f - 0.01f, ze - 0.03f);
                for (int i = 0; i < 3; i++) k.Prism(V(w / 2f + 0.02f - i * 0.004f, -d / 2f - 0.06f + i * 0.03f, 0f), 0.02f, 0.022f, 0.03f, 6, Palette.Terracotta, top: HHole);
            }

            /// <summary>CV1: a low log market store with a turf roof (the Skibotn market stores: unpainted logs, turf), its front opened by
            /// shutters (the lower one the counter, the upper one a little awning); a fish rack at its side, a vent glint in each gable.</summary>
            public void CV1Store()
            {
                const float w = 0.36f, d = 0.22f, z0 = 0.02f, wh = 0.16f;
                var b = new HBody(0f, 0f, w, d);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2) k.Box(V(sx * (w / 2f - 0.02f), sy * (d / 2f - 0.02f), 0.01f), S(0.05f, 0.05f, 0.02f), Palette.RockDark);
                k.Box(V(0f, 0f, z0 + wh / 2f), S(w, d, wh), MkLog);
                // the openings first, so the logs leave them clear: the counter hatch, the back window (a shutter hole)
                b.Gap(Front, 0f, 0.2f, z0 + 0.105f - 0.0375f, z0 + 0.105f + 0.0375f);
                k.FBox(b, Front, 0f, z0 + 0.105f, 0.2f, 0.075f, 0.004f, HHole, 0f, 0.006f);
                k.BackWindow(b, 0f, z0 + 0.1f, 0.045f, 0.04f, HouseKit.Win.Hole);
                foreach (int f in new[] { Front, Back, Left, Right }) LogsFace(b, f, z0, z0 + wh, 5);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2) k.Box(V(sx * (w / 2f + 0.01f), sy * (d / 2f + 0.01f), z0 + wh / 2f), S(0.02f, 0.02f, wh), Palette.Bark);
                Shutters(0f, -d / 2f - 0.008f, z0 + 0.145f, 0.21f, Palette.Timber, null, 0.06f, 0.07f);
                const float rh = 0.17f;
                k.GableEnds(0f, 0f, z0 + wh, w, d, rh, MkLog);
                k.Gable(0f, 0f, z0 + wh, w, d, rh, Palette.GrassB, oh: 0.05f, ohx: 0.02f, t: 0.05f, rim: Palette.Loam, bulge: 0.015f, nseg: 3, nx: 4,
                    bands: new[] { Palette.GrassB, Palette.GrassA, Palette.GrassC }, upends: 0.03f);
                var gb = new HBody(0f, 0f, w, d);
                foreach (int f in new[] { Right, Left }) VentGlint(gb, f, z0 + wh + rh * 0.45f, 0.04f, 0.025f);
                Apples(-0.06f, -d / 2f - 0.04f, 0.1f, 3, Palette.Straw); Cheese(0.04f, -d / 2f - 0.035f, 0.1f);
                FishRack(w / 2f + 0.06f, 0.02f, 90f);
                k.Barrel(-w / 2f - 0.045f, -0.05f);
            }

            // ================================================================ the town market lot
            /// <summary>AT1: the timber market house on posts (Ledbury 1617, Titchfield c.1620, Thaxted): an open selling floor on posts with
            /// curved braces on stone pads, a close-studded jettied hall above, a peg-tile roof, a bell louvre on the ridge.</summary>
            public void AT1House()
            {
                const float w = 0.44f, d = 0.28f, jt = 0.03f, zf = 0.19f, u = 0.17f;
                k.Box(V(0f, 0f, 0.006f), S(w + 0.02f, d + 0.02f, 0.012f), Palette.RockLight);
                for (int yi = 0; yi < 2; yi++)
                {
                    float y = yi == 0 ? -d / 2f + 0.015f : d / 2f - 0.015f;
                    for (int i = 0; i < 5; i++)
                    {
                        float x = -w / 2f + 0.015f + i * (w - 0.03f) / 4f;
                        k.Box(V(x, y, 0.022f), S(0.042f, 0.042f, 0.02f), Palette.Stone); Post(x, y, 0.032f, zf - 0.032f, 0.026f);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            if ((i == 0 && s < 0) || (i == 4 && s > 0)) continue;
                            k.Box(V(x + s * 0.026f, y, zf - 0.035f), S(0.055f, 0.016f, 0.013f), Palette.Timber, R3.Rot(y: -s * 42f));
                        }
                    }
                }
                for (int sx = -1; sx <= 1; sx += 2) { k.Box(V(sx * (w / 2f - 0.015f), 0f, 0.022f), S(0.042f, 0.042f, 0.02f), Palette.Stone); Post(sx * (w / 2f - 0.015f), 0f, 0.032f, zf - 0.032f, 0.026f); }
                k.Box(V(0f, -jt / 2f, zf - 0.008f), S(w + 0.02f, d + jt + 0.02f, 0.026f), Palette.Timber);
                for (int i = 0; i < 6; i++) k.Box(V(-w / 2f + 0.03f + i * (w - 0.06f) / 5f, -d / 2f - jt + 0.005f, zf - 0.02f), S(0.018f, 0.02f, 0.018f), Palette.Timber);
                var bu = new HBody(0f, -jt / 2f, w, d + jt);
                k.Wall(V(0f, -jt / 2f, zf + u / 2f), S(w, d + jt, u), Palette.Plaster);
                k.Frame(bu, Front, zf, zf + u, posts: 5, close: 1, rail: false, tw: STrim, keep: 0.03f);
                k.Frame(bu, Back, zf, zf + u, posts: 4, braces: true, tw: STrim);
                foreach (int f in new[] { Left, Right }) k.Frame(bu, f, zf, zf + u, posts: 3, rail: false, tw: STrim);
                foreach (float uu in new[] { -0.13f, 0.13f }) k.Window(bu, Front, uu, zf + 0.09f, 0.08f, 0.065f, HouseKit.Win.Glazed, flowers: uu < 0f);
                k.Window(bu, Left, 0f, zf + 0.09f, 0.06f, 0.06f, HouseKit.Win.Glazed); k.Window(bu, Right, 0f, zf + 0.09f, 0.06f, 0.06f, HouseKit.Win.Glazed);
                k.Window(bu, Back, 0f, zf + 0.09f, 0.06f, 0.06f, HouseKit.Win.Glazed);
                const float ze = zf + u, rh = 0.2f;
                k.GableEnds(0f, -jt / 2f, ze, w, d + jt, rh, Palette.Plaster);
                k.Gable(0f, -jt / 2f, ze, w, d + jt, rh, Palette.Terracotta, oh: 0.028f, ohx: 0.04f, t: 0.03f, rim: HTerraDark, sag: SSag * 0.6f, nseg: 6, nx: 3,
                    bands: new[] { Palette.Terracotta, HTerraDark });
                // (market.py's ridge cap sits inside the lifted roof, unseen: left out)
                BellLouvre(-jt / 2f, ze + rh + 0.01f);
                // the selling floor: two trestles, sacks and a basket in the shade
                Trestle(-0.09f, -0.06f, 0.16f, 0.08f); Trestle(0.11f, -0.06f, 0.14f, 0.08f);
                Apples(-0.12f, -0.06f, 0.1f); Cheese(-0.05f, -0.06f, 0.1f); Bolt(0.11f, -0.06f, 0.1f, Mix(Palette.Tunics[0], Palette.Canvas, 0.35f));
                foreach (float x in new[] { -0.15f, -0.1f, 0.13f }) Sack(x, 0.06f);
                Basket(0.05f, 0.07f, 0f, 0.026f, Palette.Straw);
                LampHung(0f, -d / 2f - jt - 0.005f, zf - 0.04f);
            }

            /// <summary>AT1's bell louvre on the ridge (B87: the bell rung to open the market): a timber box with a louvre hole each side, the
            /// bell inside, a slate cap.</summary>
            void BellLouvre(float y, float tz)
            {
                k.Box(V(0f, y, tz + 0.04f), S(0.065f, 0.065f, 0.08f), Palette.Timber);
                for (int f = -1; f <= 1; f += 2) k.Box(V(0f, y + f * 0.0335f, tz + 0.05f), S(0.035f, 0.003f, 0.04f), HHole);
                Ball(V(0f, y, tz + 0.045f), 0.014f, HGold, null, 5, 3);
                k.Prism(V(0f, y, tz + 0.08f), 0.06f, 0f, 0.07f, 4, Palette.Slate, phase0: Mathf.PI / 4f);
            }

            /// <summary>AT2: the stone market hall: an arcade of three arches below, stone above with glazed windows, a hipped slate roof and
            /// a bell lantern (the town's stone-and-slate look, as the A town house b).</summary>
            public void AT2Stone()
            {
                const float w = 0.44f, d = 0.29f, g = 0.19f, u = 0.16f;
                var b = new HBody(0f, 0f, w, d);
                k.Box(V(0f, 0f, g / 2f), S(w, d, g), Palette.Stone);
                foreach (float uu in new[] { -0.14f, 0f, 0.14f })
                {
                    k.FBox(b, Front, uu, 0.075f, 0.095f, 0.15f, 0.004f, HHole);
                    k.FBox(b, Front, uu, 0.16f, 0.115f, 0.026f, 0.012f, Palette.RockLight);
                }
                foreach (int f in new[] { Left, Right })
                {
                    k.FBox(b, f, 0f, 0.075f, 0.1f, 0.15f, 0.004f, HHole);
                    k.FBox(b, f, 0f, 0.16f, 0.12f, 0.026f, 0.012f, Palette.RockLight);
                }
                k.FBox(b, Back, 0f, 0.075f, 0.1f, 0.15f, 0.004f, HHole);
                for (int i = 0; i < 10; i++)
                {
                    int f = i < 6 ? Front : Right;
                    float uu = i < 6 ? k.Uni(-0.2f, 0.2f) : k.Uni(-0.12f, 0.12f), vv = k.Uni(0.2f, g + u - 0.03f);
                    k.FBox(b, f, uu, vv, 0.04f, 0.022f, 0.002f, i % 2 == 0 ? Palette.RockDark : Palette.Rock);
                }
                k.Box(V(0f, 0f, g + 0.008f), S(w + 0.025f, d + 0.025f, 0.016f), Palette.RockLight);
                k.Box(V(0f, 0f, g + 0.016f + u / 2f), S(w, d, u), Palette.Stone);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int i = 0; i < 4; i++) k.Box(V(sx * (w / 2f - 0.018f), -d / 2f + 0.018f - (i % 2 == 1 ? 0.004f : 0f), g + 0.04f + i * 0.035f), S(0.04f, 0.04f, 0.03f), Palette.RockLight);
                const float zu = g + 0.016f;
                foreach (float uu in new[] { -0.14f, 0f, 0.14f }) k.Window(b, Front, uu, zu + 0.085f, 0.07f, 0.075f, HouseKit.Win.White, flowers: uu != 0f);
                k.Window(b, Left, 0f, zu + 0.085f, 0.06f, 0.07f, HouseKit.Win.White); k.Window(b, Right, 0f, zu + 0.085f, 0.06f, 0.07f, HouseKit.Win.White);
                k.Window(b, Back, 0f, zu + 0.085f, 0.06f, 0.07f, HouseKit.Win.White);
                const float ze = zu + u;
                k.Hip(0f, 0f, ze, w, d, 0.2f, Palette.Slate, oh: 0.038f, t: 0.03f, rim: HSlateDark, ridge: 0.09f);
                const float tz = ze + 0.2f + 0.02f; // the bell lantern
                k.Prism(V(0f, 0f, tz), 0.045f, 0.045f, 0.07f, 8, Palette.Plaster);
                for (int i = 0; i < 4; i++)
                    k.Box(V(Mathf.Cos(i * Mathf.PI / 2f) * 0.044f, Mathf.Sin(i * Mathf.PI / 2f) * 0.044f, tz + 0.04f), i % 2 == 0 ? S(0.014f, 0.026f, 0.035f) : S(0.026f, 0.014f, 0.035f), HHole);
                k.Prism(V(0f, 0f, tz + 0.07f), 0.058f, 0f, 0.08f, 8, HSlateDark);
                k.Box(V(0f, 0f, tz + 0.17f), S(0.004f, 0.004f, 0.04f), Palette.Iron); k.Box(V(0.012f, 0f, tz + 0.18f), S(0.024f, 0.003f, 0.012f), HGold);
                // (market.py's sacks and baskets stood inside the solid arcade, unseen: left out)
                k.Lantern(b, Front, -0.07f, 0.2f); k.Lantern(b, Front, 0.07f, 0.2f);
            }

            /// <summary>CT1: the falu-red market hall on white posts: an open selling floor, a red board hall above with white trim and
            /// windows, a tile roof and a white bell turret with a shingle spire (the C town board house, raised on posts).</summary>
            public void CT1Hall()
            {
                const float w = 0.44f, d = 0.28f, zf = 0.17f, u = 0.18f;
                k.Box(V(0f, 0f, 0.006f), S(w + 0.02f, d + 0.02f, 0.012f), Palette.RockLight);
                for (int yi = 0; yi < 2; yi++)
                {
                    float y = yi == 0 ? -d / 2f + 0.015f : d / 2f - 0.015f;
                    for (int i = 0; i < 4; i++)
                    {
                        float x = -w / 2f + 0.015f + i * (w - 0.03f) / 3f;
                        k.Box(V(x, y, 0.022f), S(0.04f, 0.04f, 0.02f), Palette.Stone); Post(x, y, 0.032f, zf - 0.032f, 0.026f, Palette.Plaster);
                        for (int s = -1; s <= 1; s += 2)
                        {
                            if ((i == 0 && s < 0) || (i == 3 && s > 0)) continue;
                            k.Box(V(x + s * 0.024f, y, zf - 0.03f), S(0.05f, 0.016f, 0.012f), Palette.Plaster, R3.Rot(y: -s * 42f));
                        }
                    }
                }
                k.Box(V(0f, 0f, zf - 0.006f), S(w + 0.02f, d + 0.02f, 0.022f), Palette.Plaster);
                var b = new HBody(0f, 0f, w, d);
                k.Box(V(0f, 0f, zf + 0.005f + u / 2f), S(w, d, u), MkFaluRed);
                // the windows first, so the boards leave them clear
                foreach (float uu in new[] { -0.14f, 0f, 0.14f }) k.Window(b, Front, uu, zf + 0.095f, 0.065f, 0.075f, HouseKit.Win.White, flowers: uu == 0f);
                k.Window(b, Left, 0f, zf + 0.095f, 0.06f, 0.07f, HouseKit.Win.White); k.Window(b, Right, 0f, zf + 0.095f, 0.06f, 0.07f, HouseKit.Win.White);
                k.Window(b, Back, 0f, zf + 0.095f, 0.06f, 0.07f, HouseKit.Win.White);
                var boards = new[] { MkFaluRed, Mix(MkFaluRed, Palette.Bark, 0.15f) };
                foreach (int f in new[] { Front, Back, Left, Right }) PlankWall(b, f, zf + 0.005f, zf + u, boards, 0.03f);
                foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) k.Box(V(sx * (w / 2f + 0.006f), sy * (d / 2f + 0.006f), zf + u / 2f), S(0.024f, 0.024f, u), Palette.Plaster);
                const float ze = zf + u, rh = 0.2f;
                k.GableEnds(0f, 0f, ze, w, d, rh, MkFaluRed);
                k.Gable(0f, 0f, ze, w, d, rh, Palette.Terracotta, oh: 0.05f, ohx: 0.04f, t: 0.03f, rim: HTerraDark, nseg: 6, nx: 3, bands: new[] { Palette.Terracotta, HTerraDark });
                // (market.py's ridge cap sits inside the lifted roof, unseen: left out)
                for (int sx = -1; sx <= 1; sx += 2) k.Box(V(sx * (w / 2f + 0.038f), 0f, ze + rh * 0.5f), S(0.012f, d * 0.95f, 0.02f), Palette.Plaster);
                const float tz = ze + rh + 0.01f; // the bell turret (B87)
                k.Box(V(0f, 0f, tz + 0.045f), S(0.07f, 0.07f, 0.09f), Palette.Plaster);
                for (int f = -1; f <= 1; f += 2) k.Box(V(0f, f * 0.0355f, tz + 0.055f), S(0.035f, 0.003f, 0.045f), HHole);
                Ball(V(0f, 0f, tz + 0.05f), 0.014f, HGold, null, 5, 3);
                k.Prism(V(0f, 0f, tz + 0.09f), 0.055f, 0f, 0.11f, 4, MkShingleDark, phase0: Mathf.PI / 4f);
                k.Box(V(0f, 0f, tz + 0.22f), S(0.004f, 0.004f, 0.04f), Palette.Iron);
                Trestle(-0.09f, -0.05f, 0.16f, 0.08f); Trestle(0.11f, -0.05f, 0.14f, 0.08f);
                Apples(-0.12f, -0.05f, 0.1f, 3, Palette.Straw); Cheese(-0.05f, -0.05f, 0.1f); Pot(0.11f, -0.05f, 0.1f);
                k.Barrel(-0.14f, 0.06f); k.Barrel(-0.08f, 0.07f); Sack(0.12f, 0.06f);
                LampHung(0f, -d / 2f - 0.005f, zf - 0.04f);
            }

            /// <summary>CT2: a row of market booths under one roof (the row of market sheds the crown had built at Jokkmokk in 1602; the
            /// church-town rows): falu-red boards, white trim, three shutter fronts, a shingle roof with finials. #922: a door in the right
            /// gable end, where the setting-out crate is fetched (B84.a; <see cref="MarketDoorLocal"/>).</summary>
            public void CT2Row()
            {
                const float w = CT2W, d = 0.24f, z0 = 0.03f, wh = 0.2f;
                var b = new HBody(0f, 0f, w, d);
                k.Box(V(0f, 0f, z0 / 2f), S(w + 0.02f, d + 0.02f, z0), Palette.Stone);
                k.Box(V(0f, 0f, z0 + wh / 2f), S(w, d, wh), MkFaluRed);
                // the openings first: the end door, the end and back windows
                k.Door(b, Right, 0f, 0.085f, 0.16f, HouseKit.DoorKind.Plank, z0, Palette.WoodLight);
                k.FBox(b, Right, 0f, z0 - 0.008f, 0.12f, 0.016f, 0.028f, Palette.RockLight); // the doorstep (inside the lot)
                k.Window(b, Left, 0f, z0 + 0.12f, 0.06f, 0.06f, HouseKit.Win.White);
                k.Window(b, Back, -0.12f, z0 + 0.12f, 0.06f, 0.06f, HouseKit.Win.White); k.Window(b, Back, 0.12f, z0 + 0.12f, 0.06f, 0.06f, HouseKit.Win.White);
                var boards = new[] { MkFaluRed, Mix(MkFaluRed, Palette.Bark, 0.15f) };
                foreach (int f in new[] { Back, Left, Right }) PlankWall(b, f, z0, z0 + wh, boards, 0.03f);
                foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) k.Box(V(sx * (w / 2f + 0.006f), sy * (d / 2f + 0.006f), z0 + wh / 2f), S(0.024f, 0.024f, wh), Palette.Plaster);
                float[] bays = { -0.15f, 0f, 0.15f };
                for (int i = 0; i < 3; i++)
                {
                    float uu = bays[i];
                    k.FBox(b, Front, uu, z0 + 0.105f, 0.11f, 0.085f, 0.004f, HHole, 0f, 0.002f);
                    for (int j = 0; j < 3; j++) k.FBox(b, Front, uu - 0.037f + j * 0.037f, z0 + 0.035f, 0.034f, 0.07f, 0.006f, j % 2 == 0 ? MkFaluRed : Mix(MkFaluRed, Palette.Bark, 0.15f));
                    Shutters(uu, -d / 2f - 0.004f, z0 + 0.15f, 0.12f, Mix(MkFaluRed, Palette.Bark, 0.1f), Palette.Plaster, 0.055f, 0.07f);
                    float gy = -d / 2f - 0.03f;
                    if (i == 0) Apples(uu, gy, 0.1f);
                    else if (i == 1) Bolt(uu, gy, 0.1f, Mix(Palette.Tunics[1], Palette.Canvas, 0.35f), 0.07f);
                    else { Cheese(uu - 0.025f, gy, 0.1f); Pot(uu + 0.03f, gy, 0.1f); }
                }
                foreach (float uu in new[] { -0.075f, 0.075f }) k.FBox(b, Front, uu, z0 + wh / 2f, 0.022f, wh, 0.01f, Palette.Plaster);
                k.FBox(b, Front, 0f, z0 + wh - 0.01f, w, 0.02f, 0.012f, Palette.Plaster);
                const float ze = z0 + wh, rh = 0.2f;
                k.GableEnds(0f, 0f, ze, w, d, rh, MkFaluRed);
                k.Gable(0f, 0f, ze, w, d, rh, MkShingle, oh: 0.05f, ohx: 0.03f, t: 0.03f, rim: MkShingleDark, nseg: 6, nx: 5, bands: new[] { MkShingle, MkShingleDark }, upends: 0.025f);
                for (int sx = -1; sx <= 1; sx += 2) k.Box(V(sx * (w / 2f + 0.03f), 0f, ze + rh * 0.5f), S(0.012f, d * 0.95f, 0.02f), Palette.Plaster);
                Finials(0f, ze + 0.02f, rh, -w / 2f - 0.02f, w / 2f + 0.02f);
                k.Box(V(0f, 0f, ze + rh + 0.03f), S(0.004f, 0.004f, 0.06f), Palette.Iron); k.Box(V(0.014f, 0f, ze + rh + 0.05f), S(0.028f, 0.003f, 0.016f), HGold);
                LampHung(-0.0775f, -d / 2f - 0.03f, z0 + wh - 0.02f); LampHung(0.0775f, -d / 2f - 0.03f, z0 + wh - 0.02f);
            }

            // ================================================================ the stalls (footprint 0.30 x 0.22; counter 0.26 x 0.12, top 0.1)
            /// <summary>Stock behind the counter at its ends (x +-0.11), inside the footprint and clear of the stallholder (x 0, y +0.09).</summary>
            void StallStock()
            {
                Sack(-0.112f, 0.08f, 0f, 0.024f);
                Basket(0.11f, 0.08f, 0f, 0.026f, Palette.Straw);
            }

            /// <summary>AS1: a timber booth under a plain canvas tilt (the medieval fair booth): undyed canvas, one dyed hanging cloth for
            /// the stall's colour, a counter on legs. No stripes.</summary>
            public void AS1Canvas()
            {
                var dye = Mix(Dye, Palette.Canvas, 0.35f);
                Counter(boards: true);
                k.Box(V(0f, -0.061f, 0.068f), S(0.26f, 0.004f, 0.036f), dye);
                for (int sx = -1; sx <= 1; sx += 2) { Post(sx * 0.13f, -0.055f, 0f, 0.25f, 0.016f); Post(sx * 0.13f, 0.1f, 0f, 0.3f, 0.016f); }
                Slope(0f, 0.29f, -0.095f, 0.255f, 0.102f, 0.305f, 0.008f, MkCanvas, Mix(MkCanvas, Palette.Bark, 0.25f));
                k.Box(V(0f, -0.096f, 0.236f), S(0.29f, 0.004f, 0.034f), dye); // the valance
                StallStock();
            }

            /// <summary>AS2 / CS1: the shutter-board booth (the Horsham shop, Lavenham, Burford: the lower shutter folds down to the
            /// stall-board, the upper one props up): plank ends, a shingle pent roof, the upper shutter propped out over the counter.</summary>
            public void Booth(Color postC, Color sideC, Color roofC, Color roofRim, Color shutC, Color? edgeC, Color? bargeboard)
            {
                Counter(top: Palette.WoodLight, legs: postC == Palette.Plaster ? Palette.Timber : postC, boards: true);
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    Post(sx * 0.135f, -0.06f, 0f, 0.27f, 0.018f, postC); Post(sx * 0.135f, 0.1f, 0f, 0.3f, 0.018f, postC);
                    for (int i = 0; i < 4; i++) k.Box(V(sx * 0.135f, -0.04f + i * 0.04f, 0.2f), S(0.008f, 0.036f, 0.13f), i % 2 == 0 ? sideC : Mix(sideC, Palette.Bark, 0.15f));
                }
                Slope(0f, 0.29f, -0.08f, 0.285f, 0.1f, 0.315f, 0.018f, roofC, roofRim);
                for (int i = 0; i < 3; i++) k.Box(V(0f, -0.06f + i * 0.06f, 0.288f + i * 0.009f), S(0.29f, 0.004f, 0.003f), roofRim, R3.Rot(x: 8.5f));
                if (bargeboard.HasValue) k.Box(V(0f, -0.081f, 0.276f), S(0.29f, 0.006f, 0.016f), bargeboard.Value);
                // the upper shutter, hinged under the roof's front edge and propped out over the counter (B87: up at the setting out)
                // B87.1: down (hanging from its hinge, no props) outside 8-16 h; CampLife draws it apart in play
                var sk = PartKit(k);
                if (sk != null) PropShutter(0f, 0.27f, -0.075f, 0.272f, 0.085f, PartShut ? 180f : 104f, shutC, edgeC, PartShut ? 0f : 0.27f, V(0f, -0.06f, 0.1f), 0.01f, sk);
                StallStock();
            }

            /// <summary>CS2: a sailcloth tilt over a ridge pole on two tarred posts (the harbour and winter-market booth), a tarred counter,
            /// stockfish hung under the ridge. Ends open. #922: the posts and ridge 0.045 back (the render's 0.01 stood in the way out from
            /// under the counter).</summary>
            public void CS2Sail()
            {
                const float ry = 0.045f;
                Counter(top: Mix(Palette.WoodLight, MkTar, 0.25f), legs: MkTar, boards: true);
                k.Box(V(0f, -0.061f, 0.068f), S(0.26f, 0.004f, 0.036f), Mix(Dye, Palette.Canvas, 0.4f));
                for (int sx = -1; sx <= 1; sx += 2) Post(sx * 0.138f, ry, 0f, 0.34f, 0.018f, MkTar);
                k.Prism(V(-0.145f, ry, 0.335f), 0.008f, 0.008f, 0.29f, 6, MkTar, R3.Rot(y: 90f));
                Slope(0f, 0.29f, -0.105f, 0.235f, ry, 0.335f, 0.008f, MkCanvas, Mix(MkCanvas, Palette.Bark, 0.25f));
                k.Thick(Mix(MkCanvas, Palette.Stone, 0.15f), 0.008f, Mix(MkCanvas, Palette.Bark, 0.25f),
                    V(-0.145f, 0.1f, 0.265f), V(0.145f, 0.1f, 0.265f), V(0.145f, ry, 0.335f), V(-0.145f, ry, 0.335f));
                for (int sx = -1; sx <= 1; sx += 2)
                    foreach (var (sy, z) in new[] { (-0.105f, 0.235f), (0.1f, 0.265f) }) k.Box(V(sx * 0.13f, sy, z / 2f), S(0.003f, 0.003f, z), Palette.Bark, R3.Rot(y: sx * 6f)); // guy lines
                for (int i = 0; i < 4; i++) k.Box(V(-0.06f + i * 0.04f, ry, 0.29f), S(0.01f, 0.005f, 0.07f), i % 2 == 0 ? Palette.RockLight : Palette.Stone); // stockfish
                k.Barrel(0.11f, 0.075f, 0f, 0.026f, 0.06f); Sack(-0.112f, 0.08f, 0f, 0.024f);
            }
        }
    }
}
