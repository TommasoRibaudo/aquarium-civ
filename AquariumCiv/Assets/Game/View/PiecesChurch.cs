// #923 (church looks, decisions.md 2026-12-07, research 36): the church in the box's lean, a village look and a town look. Set A: the log
// church (split logs under thatch, a white weatherboarded tower with a shingled spire), then the Norman stone church (a squat quoined
// tower, a slate cap and a vane, a nave and a lower chancel). Set C: the small stave church (a walkway with its skirt, a steep shingle roof
// with crossed gable boards, an open ridge turret with its bell), then the tiered stave church (walkway, aisles, a raised nave, dragon
// heads, a ridge tower, a round apse). Ported from the owner-approved Blender builders (F:/GameDev-media/building-looks/church/church.py:
// a2_village, a1_town, c1_village, c1_town) through set A's HouseKit (houses.py's space and helpers), like #894/#895.
// Changes from the renders, each on purpose: every look shows its bell (owner 2026-12-07: a visible bell; the log church's side openings
// and the Norman tower's belfry pairs hang one, the stave turret sits on the roof's ridge, which the roof lift had buried, and the tiered
// church's ridge tower shows one in its front opening); the Norman tower is 0.06 taller (the owner's "the town tower reaches about 0.9");
// the nave slits stand over the logs and staves (the renders hid them under the planks); 2-4 graves (the Norman church's five headstones
// are four); the door lanterns stand by day too (lit at night); the buried ridge rolls are left out. The graves, the door and the dressing's
// anchors are ChurchLooks' (Sim), so the life plan and ChurchDressing read the same numbers.
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class Pieces
    {
        /// <summary>The church on its lot in its look (<see cref="PieceData.houseLook"/> = the <see cref="ChurchLook"/>, set by SimLayout from the
        /// box's lean and era).</summary>
        public static void Church(MeshBuilder mb, PieceData p) => DrawChurchLook(mb, ChurchLookOf(p), p.w, p.d, p.seed);

        public static ChurchLook ChurchLookOf(PieceData p) => (ChurchLook)Mathf.Clamp(p.houseLook, 0, ChurchLooks.Count - 1);

        /// <summary>A church look drawn on a <paramref name="w"/> x <paramref name="d"/> lot (<c>mb.M</c> = the lot's frame: origin its middle on the
        /// ground, local -z its front), scaled by <see cref="ChurchLooks.Fit"/>. Restores <c>mb.M</c>.</summary>
        public static void DrawChurchLook(MeshBuilder mb, ChurchLook look, float w, float d, int seed)
        {
            var saved = mb.M;
            ChurchLooks.Fit(w, d, out float k, out float sx);
            var m = Matrix4x4.identity; // a scale (no TRS: the offline bench runs without the engine)
            m.m00 = k * sx; m.m11 = k; m.m22 = k;
            mb.M = saved * m;
            var use = PartsBegin(mb); // #926: Only draws the town church's bell and its rope alone (CampLife draws them apart in play)
            var kit = new HouseKit(use, seed, Phase(seed));
            kit.Box(new Vector3(0f, 0f, -0.03f), new Vector3(0.3f, 0.5f, 0.06f), Palette.Stone, bare: true); // a footing under the ground: shows only on a slope
            var s = ChurchLooks.SpecOf(look);
            switch (look)
            {
                case ChurchLook.AVillage: LogChurch(kit, s); break;
                case ChurchLook.ATown: NormanChurch(kit, s); break;
                case ChurchLook.CVillage: StaveChurch(kit, s); break;
                default: TieredStaveChurch(kit, s); break;
            }
            kit.FlushFrames();
            kit.LitOff();
            PartsEnd(use, mb);
            mb.M = saved;
        }

        // ---------------- colours (church.py's and houses.py's mixes; Palette only, so the order of the partial files' statics never matters) ----------------
        static Color CMix(Color a, Color b, float t) => Color.LerpUnclamped(a, b, t);
        static readonly Color CGold = Palette.Flowers[1];
        static readonly Color CBronze = CMix(Palette.Flowers[1], Palette.Bark, 0.45f);
        static readonly Color CYew = CMix(Palette.LeafB, Palette.Iron, 0.45f);
        static readonly Color CFlint = CMix(Palette.Stone, Palette.RockDark, 0.35f);
        static readonly Color CMound = CMix(Palette.Loam, Palette.GrassB, 0.4f);
        static readonly Color CShingle = CMix(Palette.WoodLight, Palette.Rock, 0.45f);
        static readonly Color CShingleDark = CMix(CMix(Palette.WoodLight, Palette.Rock, 0.45f), Palette.Bark, 0.3f);
        static readonly Color CTar = CMix(Palette.Timber, Palette.Iron, 0.45f);
        static readonly Color CHole = CMix(Palette.Door, Palette.Iron, 0.6f);
        static readonly Color CThatchDark = CMix(Palette.Thatch, Palette.Bark, 0.38f);
        static readonly Color CSlateDark = CMix(Palette.Slate, Palette.Iron, 0.3f);
        static readonly Color CGlass = Palette.WindowGlass;

        static Vector3 V(float x, float y, float z) => new(x, y, z);

        // ---------------- church.py's helpers ----------------
        /// <summary>A point on a body's face: <paramref name="u"/> along it, <paramref name="v"/> up, <paramref name="outw"/> out of it.</summary>
        static Vector3 FPt(HBody b, int f, float u, float v, float outw)
        {
            b.Face(f, out var o, out var ud, out var nn, out _);
            return o + ud * u + nn * outw + new Vector3(0, 0, v);
        }

        /// <summary>church.py's arch: a round-headed (seg 5) or pointed (seg 2) opening: a rim, then dark glass by day and lit at night
        /// (<paramref name="lit"/> false: a belfry hole, never lit), or <paramref name="fill"/> (a door).</summary>
        static void Arch(HouseKit k, HBody b, int f, float u, float v0, float w, float h, Color? rim, Color? fill = null, bool lit = true, int seg = 5)
        {
            float r = w / 2f, hr = Mathf.Max(0.004f, h - r);
            b.Gap(f, u, w + 0.02f, v0 - 0.01f, v0 + h + 0.01f);
            void Shape(float rr, float outw, Color col)
            {
                var pts = new Vector3[seg + 3];
                pts[0] = FPt(b, f, u - rr, v0 - (rr - r), outw);
                pts[1] = FPt(b, f, u + rr, v0 - (rr - r), outw);
                for (int i = 0; i <= seg; i++)
                {
                    float a = Mathf.PI * i / seg;
                    pts[2 + i] = FPt(b, f, u + rr * Mathf.Cos(a), v0 + hr + rr * Mathf.Sin(a) * (seg == 2 ? 1.25f : 1f), outw);
                }
                k.FlatPoly(col, FPt(b, f, u, v0 + hr * 0.5f, outw - 0.01f), pts, pts.Length);
            }
            if (rim.HasValue) Shape(r + 0.009f, 0.003f, rim.Value);
            if (fill.HasValue) Shape(r, 0.006f, fill.Value);
            else if (lit) { k.LitOn(k.PhaseAt(v0)); Shape(r, 0.006f, CGlass); k.LitOff(); }
            else Shape(r, 0.006f, CHole);
        }

        /// <summary>church.py's slit: a small unglazed opening (a shutter hole, dark by day, warm at night) with a timber sill.</summary>
        static void Slit(HouseKit k, HBody b, int f, float u, float v, float w, float h, float outw = 0f)
        {
            b.Gap(f, u, w + 0.02f, v - h / 2f - 0.01f, v + h / 2f + 0.01f);
            k.Lit(b, f, u, v, w, h, 0.005f, Palette.ShutterHole, k.PhaseAt(v), outw);
            k.FBox(b, f, u, v - h / 2f - 0.004f, w + 0.016f, 0.008f, 0.014f, Palette.Timber, 0f, outw);
        }

        /// <summary>A bronze bell hung from <paramref name="c"/> (8 sides, its crown and its iron hanger).</summary>
        static void Bell(HouseKit k, Vector3 c, float r = 0.02f)
        {
            k.Prism(c + V(0, 0, -r * 1.25f), r, r * 0.62f, r * 0.95f, 8, CBronze, bottom: true);
            k.Prism(c + V(0, 0, -r * 0.3f), r * 0.62f, r * 0.3f, r * 0.35f, 8, CBronze);
            k.Box(c + V(0, 0, r * 0.12f), V(r * 0.35f, r * 0.25f, r * 0.3f), Palette.Iron);
        }

        // ---------------- #926 (B88.c): the town churches' bell rope ----------------
        static readonly Color CRope = CMix(Palette.Straw, Palette.Bark, 0.45f);
        public static readonly Color CSally = CMix(Palette.Ember, Palette.Door, 0.2f), CSallyCream = CMix(Palette.Straw, Color.white, 0.55f);

        /// <summary>A rod from <paramref name="a"/> to <paramref name="b"/>, <paramref name="t"/> thick.</summary>
        static void Rod(HouseKit k, Vector3 a, Vector3 b, float t, Color col)
        {
            var d = b - a;
            if (d.sqrMagnitude < 1e-8f) return;
            k.Box((a + b) * 0.5f, V(t, t, d.magnitude), col, R3.Up(d));
        }

        /// <summary>B88.c: the hook beside the door (always drawn), and the parts that move in the dawn beat: the swinging bell (its own piece
        /// apart in play, its pivot at the hanger, 1.4× its old size) and the rope at rest from the window (the gable slit) to the hook, with
        /// its red sally just above the end. CampLife draws the parts by the hour and leaves them out while the keeper rings (its things swing
        /// and carry them then).</summary>
        static void BellRope(HouseKit k, ChurchLook look)
        {
            var hook = ChurchBellGeo.Hook(look);
            k.Box(hook, V(0.012f, 0.008f, 0.006f), Palette.Iron);
            k.Box(hook + V(0f, -0.004f, 0.006f), V(0.006f, 0.004f, 0.012f), Palette.Iron);
            var pk = PartKit(k);
            if (pk == null) return;
            Bell(pk, ChurchBellGeo.BellAt(look), ChurchBellGeo.BellR(look));
            var path = ChurchBellGeo.RestPath(look);
            for (int i = 0; i + 1 < path.Length; i++) Rod(pk, path[i], path[i + 1], 0.0045f, CRope);
            var end = path[path.Length - 1]; var up = (path[path.Length - 2] - end).normalized;
            // the sally: red between two cream bands (B88.c.0 "a red and cream grip"; Editor phase: all red vanished against the stave
            // church's red door post)
            Rod(pk, end + up * 0.008f, end + up * 0.016f, 0.008f, CSallyCream);
            Rod(pk, end + up * 0.016f, end + up * 0.034f, 0.008f, CSally);
            Rod(pk, end + up * 0.034f, end + up * 0.042f, 0.008f, CSallyCream);
        }

        static void Cross(HouseKit k, float x, float y, float z, float s, Color col, float t)
        {
            k.Box(V(x, y, z + s / 2f), V(t, t, s), col);
            k.Box(V(x, y, z + s * 0.68f), V(s * 0.62f, t, t), col);
        }

        /// <summary>A little gilt cockerel on a rod.</summary>
        static void Vane(HouseKit k, float x, float y, float z)
        {
            k.Box(V(x, y, z + 0.03f), V(0.006f, 0.006f, 0.06f), Palette.Iron);
            k.Box(V(x, y, z + 0.06f), V(0.035f, 0.006f, 0.022f), CGold);
            k.Blob(V(x, y, z + 0.035f), 0.008f, Vector3.one, CGold);
        }

        static void Headstone(HouseKit k, float x, float y, float rz, float tilt, Color col)
        {
            var R = R3.Rot(x: tilt, z: rz);
            k.Box(V(x, y, 0.02f), V(0.032f, 0.01f, 0.04f), col, R);
            k.Prism(V(x, y, 0.04f), 0.016f, 0.016f, 0.01f, 6, col, R * R3.Rot(x: 90f));
        }

        /// <summary>A wooden grave cross over its mound.</summary>
        static void GraveCross(HouseKit k, float x, float y)
        {
            k.Blob(V(x, y + 0.025f, 0f), 0.03f, new Vector3(0.7f, 1.3f, 0.35f), CMound);
            Cross(k, x, y, 0f, 0.055f, Palette.Timber, 0.008f);
        }

        static void Yew(HouseKit k, float x, float y, float s)
        {
            k.Prism(V(x, y, 0), 0.012f * s, 0.01f * s, 0.05f * s, 5, Palette.Bark);
            k.Blob(V(x, y, 0.08f * s), 0.055f * s, new Vector3(1f, 1f, 1.05f), CYew);
            k.Blob(V(x + 0.01f, y - 0.01f, 0.135f * s), 0.035f * s, Vector3.one, CMix(CYew, Palette.LeafB, 0.3f));
        }

        /// <summary>Weatherboard: horizontal laps up a face.</summary>
        static void HBoards(HouseKit k, HBody b, int f, float z0, float z1, Color col, float step = 0.022f)
        {
            b.Face(f, out _, out _, out _, out float len);
            int n = (int)((z1 - z0) / step);
            for (int i = 0; i < n; i++) k.FBox(b, f, 0f, z0 + step * (i + 0.5f), len + 0.006f, step * 0.8f, 0.005f, CMix(col, Palette.Bark, 0.06f * (i % 2)));
        }

        /// <summary>A square (4) or octagonal (8) skirt or spire, axis-aligned, its radii measured to the faces.</summary>
        static void Frustum(HouseKit k, float x, float y, float z, float rb, float rt, float h, Color col, int n = 4)
        {
            float ph = n == 4 ? Mathf.PI / 4f : Mathf.PI / 8f, kk = 1f / Mathf.Cos(Mathf.PI / n);
            k.Prism(V(x, y, z), rb * kk, rt * kk, h, n, col, cap: rt > 1e-5f, phase0: ph, bottom: true);
        }

        /// <summary>Long-and-short corner stones up a block.</summary>
        static void Quoins(HouseKit k, float x, float y, float sx, float sy, float z0, float z1, float step = 0.05f)
        {
            int i = 0;
            for (float z = z0 + 0.02f; z < z1 - 0.01f; z += step, i++)
                foreach (var (cx, cy) in new[] { (-1, -1), (1, -1), (-1, 1), (1, 1) })
                {
                    float a = i % 2 == 1 ? 0.034f : 0.024f, bb = i % 2 == 1 ? 0.024f : 0.034f;
                    k.Box(V(x + cx * (sx / 2f - a / 2f + 0.004f), y + cy * (sy / 2f - bb / 2f + 0.004f), z), V(a, bb, step * 0.8f), Palette.RockLight);
                }
        }

        /// <summary>houses.py's plank_wall: upright planks across a face.</summary>
        static void PlankWall(HouseKit k, HBody b, int f, float z0, float z1, Color[] cols, float step = 0.035f)
        {
            b.Face(f, out _, out _, out _, out float len);
            int n = (int)(len / step);
            for (int i = 0; i < n; i++) k.FBox(b, f, -len / 2f + step * (i + 0.5f), (z0 + z1) / 2f, step * 0.9f, z1 - z0, 0.006f, cols[i % cols.Length]);
        }

        // Finials(k, ...): PiecesTrades.cs has the one copy (#923 and #925 ported the same houses.py finials)

        static void Skirt(HouseKit k, float L, float W, float h, float z) =>
            k.Hip(0f, 0f, z, L, W, h, CShingleDark, oh: 0.025f, t: 0.018f, rim: CMix(CShingleDark, Palette.Iron, 0.2f));

        static void GraveCrosses(HouseKit k, ChurchLooks.Spec s)
        {
            for (int i = 0; i + 1 < s.graves.Length; i += 2) GraveCross(k, s.graves[i], s.graves[i + 1]);
        }

        // ======================== set A ========================
        /// <summary>A village: the log church (Greensted). Walls of upright split logs, a big thatch, a small white weatherboarded tower in
        /// front with a shingled spire and a vane, the door at the tower's foot; a bell in each side opening of the tower; three wooden crosses
        /// in the front corners.</summary>
        static void LogChurch(HouseKit k, ChurchLooks.Spec s)
        {
            const float L = 0.38f, W = 0.25f, wh = 0.18f, rh = 0.25f, ny = 0.08f;
            var logs = new[] { Palette.Bark, CMix(Palette.Bark, Palette.Timber, 0.5f), Palette.Timber };
            k.BeginLong(0f, ny);
            var b = new HBody(0, 0, L, W);
            k.Box(V(0, 0, wh / 2f), V(L, W, wh), Palette.Bark);
            foreach (int f in new[] { Front, Back, Right }) PlankWall(k, b, f, 0f, wh, logs, 0.026f);
            foreach (int f in new[] { Front, Back })
            {
                k.FBox(b, f, 0, 0.012f, L + 0.01f, 0.024f, 0.016f, Palette.Timber);
                k.FBox(b, f, 0, wh - 0.01f, L + 0.01f, 0.02f, 0.014f, Palette.Timber);
                foreach (float u in new[] { -0.1f, 0.08f }) Slit(k, b, f, u, 0.12f, 0.028f, 0.045f, 0.006f);
            }
            k.GableEnds(0, 0, wh, L, W, rh, CMix(Palette.Bark, Palette.Timber, 0.4f));
            k.Gable(0, 0, wh, L, W, rh, Palette.Thatch, oh: 0.07f, ohx: 0.04f, t: 0.05f, rim: CThatchDark, sag: 0.004f, bulge: 0.012f, nseg: 3, nx: 4);
            k.EndLong();
            const float ts = 0.13f, th = 0.36f, ty = ny - L / 2f - ts / 2f + 0.012f;
            var bt = new HBody(0, ty, ts, ts);
            k.Box(V(0, ty, th / 2f), V(ts, ts, th), Palette.Plaster);
            foreach (int f in new[] { Front, Left, Right }) HBoards(k, bt, f, 0.01f, th, CMix(Palette.Plaster, Palette.Canvas, 0.5f));
            k.Door(bt, Front, 0f, s.doorW, s.doorH, HouseKit.DoorKind.Plank);
            Slit(k, bt, Front, 0f, 0.29f, 0.03f, 0.04f);
            foreach (int f in new[] { Left, Right }) // #923: the belfry openings, a bell in each (never lit)
            {
                bt.Gap(f, 0f, 0.05f, 0.27f, 0.33f);
                k.FBox(bt, f, 0f, 0.3f, 0.034f, 0.045f, 0.005f, CHole);
                k.FBox(bt, f, 0f, 0.3f - 0.0265f, 0.05f, 0.008f, 0.014f, Palette.Timber);
                Bell(k, FPt(bt, f, 0f, 0.307f, 0f), 0.013f);
            }
            k.Lantern(bt, Front, 0.06f, 0.16f);
            Frustum(k, 0, ty, th, ts / 2f + 0.012f, ts * 0.32f, 0.035f, CShingleDark);
            Frustum(k, 0, ty, th + 0.035f, ts * 0.32f, 0f, 0.26f, CShingle, 8);
            Vane(k, 0, ty, th + 0.29f);
            GraveCrosses(k, s);
        }

        /// <summary>A town: the Norman stone church. A squat square tower in front (quoins, paired round-headed belfry openings with their bells,
        /// a low slate cap and a gilt vane), the round-arched door at its foot; a stone nave with round-headed windows and a lower chancel;
        /// slate roofs; headstones down the side and a yew at the back.</summary>
        static void NormanChurch(HouseKit k, ChurchLooks.Spec s)
        {
            const float ts = 0.17f, th = 0.68f, ty = -ChurchLooks.DesignD / 2f + 0.02f + ts / 2f; // th: church.py's 0.62, +0.06 (the tower to ~0.9)
            var bt = new HBody(0, ty, ts, ts);
            k.Box(V(0, ty, 0.02f), V(ts + 0.02f, ts + 0.02f, 0.04f), Palette.RockDark);
            k.Box(V(0, ty, th / 2f), V(ts, ts, th), Palette.Stone);
            Quoins(k, 0, ty, ts, ts, 0.04f, th);
            foreach (float z in new[] { 0.28f, 0.54f }) k.Box(V(0, ty, z), V(ts + 0.012f, ts + 0.012f, 0.012f), Palette.RockLight);
            foreach (int f in new[] { Front, Left, Right })
                foreach (float u in new[] { -0.032f, 0.032f })
                {
                    Arch(k, bt, f, u, 0.57f, 0.026f, 0.065f, Palette.RockLight, lit: false);
                    if (f != Right && !(f == Front && u < 0f)) Bell(k, FPt(bt, f, u, 0.613f, 0f), 0.0095f); // #923: the bells seen in the front and the camera-side pairs; #926: the front-left one swings (BellRope)
                }
            Arch(k, bt, Front, 0, 0.37f, 0.03f, 0.055f, Palette.RockLight);
            Arch(k, bt, Front, 0, 0f, s.doorW, s.doorH, Palette.RockLight, Palette.Door);
            foreach (float du in new[] { -0.018f, 0.018f }) k.FBox(bt, Front, du, 0.06f, 0.005f, 0.11f, 0.01f, CMix(Palette.Door, Palette.Iron, 0.3f));
            k.Lantern(bt, Front, 0.068f, 0.18f);
            k.Box(V(0, ty, th + 0.008f), V(ts + 0.02f, ts + 0.02f, 0.016f), Palette.RockLight);
            Frustum(k, 0, ty, th + 0.016f, ts / 2f + 0.012f, 0f, 0.14f, CSlateDark);
            Vane(k, 0, ty, th + 0.15f);
            // the nave and the chancel
            const float nL = 0.36f, nW = 0.27f, nh = 0.25f, nrh = 0.18f, ny = ty + ts / 2f + nL / 2f - 0.01f;
            k.BeginLong(0f, ny);
            var b = new HBody(0, 0, nL, nW);
            k.Box(V(0, 0, 0.02f), V(nL + 0.02f, nW + 0.02f, 0.04f), Palette.RockDark);
            k.Box(V(0, 0, nh / 2f), V(nL, nW, nh), Palette.Stone);
            Quoins(k, 0, 0, nL, nW, 0.04f, nh);
            for (int i = 0; i < 6; i++) k.FBox(b, Back, k.Uni(-nL / 2f + 0.04f, nL / 2f - 0.04f), k.Uni(0.04f, nh - 0.03f), 0.04f, 0.02f, 0.002f, i % 2 == 0 ? Palette.RockDark : Palette.RockLight);
            foreach (int f in new[] { Front, Back })
                foreach (float u in new[] { -0.09f, 0.07f }) Arch(k, b, f, u, 0.11f, 0.04f, 0.1f, Palette.RockLight);
            k.GableEnds(0, 0, nh, nL, nW, nrh, Palette.Stone);
            k.Gable(0, 0, nh, nL, nW, nrh, Palette.Slate, oh: 0.04f, ohx: 0.012f, t: 0.026f, rim: CSlateDark, nseg: 5, nx: 3, bands: new[] { Palette.Slate, CSlateDark });
            k.EndLong();
            const float cL = 0.13f, cW = 0.2f, ch = 0.21f, crh = 0.14f, cy = ny + nL / 2f + cL / 2f - 0.005f;
            k.BeginLong(0f, cy);
            var bc = new HBody(0, 0, cL, cW);
            k.Box(V(0, 0, ch / 2f), V(cL, cW, ch), Palette.Stone);
            Quoins(k, 0, 0, cL, cW, 0.02f, ch);
            foreach (int f in new[] { Front, Back }) Arch(k, bc, f, 0, 0.09f, 0.036f, 0.09f, Palette.RockLight);
            Arch(k, bc, Right, 0, 0.08f, 0.04f, 0.1f, Palette.RockLight);
            k.GableEnds(0, 0, ch, cL, cW, crh, Palette.Stone);
            k.Gable(0, 0, ch, cL, cW, crh, Palette.Slate, oh: 0.035f, ohx: 0.012f, t: 0.024f, rim: CSlateDark, nseg: 4, nx: 2, bands: new[] { Palette.Slate, CSlateDark });
            k.EndLong();
            Cross(k, 0, cy + cL / 2f, ch + crh + 0.02f, 0.05f, Palette.RockLight, 0.012f);
            for (int i = 0; i + 1 < s.graves.Length; i += 2)
                Headstone(k, s.graves[i], s.graves[i + 1], 90f, k.Uni(-8f, 8f), s.graves[i] < 0f ? Palette.RockLight : Palette.Stone);
            Yew(k, 0.165f, 0.3f, 0.9f);
            BellRope(k, ChurchLook.ATown); // #926
        }

        // ======================== set C ========================
        /// <summary>C village: the small stave church (Haltdalen). Upright tarred staves on a low arcaded walkway with its own shingle skirt,
        /// a steep shingle roof with crossed gable boards, an open ridge turret with the bell and a little spire, a carved red door frame.</summary>
        static void StaveChurch(HouseKit k, ChurchLooks.Spec s)
        {
            const float L = 0.3f, W = 0.2f, wh = 0.22f, rh = 0.3f, ny = 0f;
            var staves = new[] { CTar, CMix(CTar, Palette.Timber, 0.4f) };
            var shingles = new[] { CShingle, CShingleDark };
            k.BeginLong(0f, ny);
            var sk = new HBody(0, 0, L + 0.08f, W + 0.08f);
            k.Box(V(0, 0, 0.012f), V(L + 0.1f, W + 0.1f, 0.024f), Palette.Stone);
            k.Box(V(0, 0, 0.05f), V(L + 0.08f, W + 0.08f, 0.1f), CTar);
            foreach (int f in new[] { Front, Back })
                for (int i = 0; i < 5; i++) k.FBox(sk, f, -0.14f + i * 0.07f, 0.06f, 0.04f, 0.05f, 0.004f, CHole);
            k.Door(sk, Left, 0f, s.doorW, s.doorH, HouseKit.DoorKind.Plank);
            foreach (int du in new[] { -1, 1 }) k.FBox(sk, Left, du * 0.052f, (s.doorH + 0.01f) / 2f, 0.016f, s.doorH + 0.01f, 0.016f, Palette.Ember); // #935: the carved frame round the taller door
            k.FBox(sk, Left, 0, s.doorH + 0.015f, 0.12f, 0.018f, 0.016f, Palette.Ember);
            k.Lantern(sk, Left, 0.07f, 0.11f);
            Skirt(k, L + 0.08f, W + 0.08f, 0.06f, 0.1f);
            var b = new HBody(0, 0, L, W);
            k.Box(V(0, 0, wh / 2f), V(L, W, wh), CTar);
            foreach (int f in new[] { Front, Back, Left, Right }) PlankWall(k, b, f, 0.12f, wh, staves, 0.022f);
            foreach (int f in new[] { Front, Back })
                foreach (float u in new[] { -0.08f, 0.08f }) Slit(k, b, f, u, wh - 0.045f, 0.024f, 0.024f, 0.006f);
            k.GableEnds(0, 0, wh, L, W, rh, CTar);
            k.Gable(0, 0, wh, L, W, rh, CShingle, oh: 0.035f, ohx: 0.03f, t: 0.024f, rim: CShingleDark, nseg: 6, nx: 4, bands: shingles, upends: 0.02f);
            Finials(k, 0, wh + 0.03f, rh, new[] { -L / 2f - 0.025f, L / 2f + 0.025f }, Palette.Timber);
            k.EndLong();
            const float cL = 0.1f, cW = 0.14f, ch = 0.18f, crh = 0.2f, cy = ny + L / 2f + 0.04f + cL / 2f - 0.02f;
            k.BeginLong(0f, cy);
            k.Box(V(0, 0, ch / 2f), V(cL, cW, ch), CTar);
            k.GableEnds(0, 0, ch, cL, cW, crh, CTar);
            k.Gable(0, 0, ch, cL, cW, crh, CShingle, oh: 0.03f, ohx: 0.02f, t: 0.022f, rim: CShingleDark, nseg: 4, nx: 2, bands: shingles);
            k.EndLong();
            // the ridge turret: four posts, the bell, a pyramid spire, a cross. #923: on the ridge (church.py's stood 0.08 down in the lifted roof)
            float tz = s.bellZ - 0.075f;
            foreach (var (px, py) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) }) k.Box(V(px * 0.03f, ny + py * 0.03f, tz + 0.045f), V(0.012f, 0.012f, 0.09f), Palette.Timber);
            k.Box(V(0, ny, tz + 0.005f), V(0.075f, 0.075f, 0.02f), CShingleDark);
            Bell(k, V(0, ny, s.bellZ), 0.017f);
            Frustum(k, 0, ny, tz + 0.09f, 0.05f, 0f, 0.16f, CShingleDark);
            Cross(k, 0, ny, tz + 0.25f, 0.05f, Palette.Iron, 0.008f);
            GraveCrosses(k, s);
        }

        /// <summary>C town: the tiered stave church (Borgund). The arcaded walkway and its skirt, the aisle walls and their roof, a raised nave with
        /// a steep roof and dragon-head gable boards, a three-stage ridge tower with a spire and its bell in the front opening, a round apse.</summary>
        static void TieredStaveChurch(HouseKit k, ChurchLooks.Spec s)
        {
            const float ny = -0.02f;
            var staves = new[] { CTar, CMix(CTar, Palette.Timber, 0.4f) };
            k.BeginLong(0f, ny);
            const float sL = 0.46f, sW = 0.32f;
            var sk = new HBody(0, 0, sL, sW);
            k.Box(V(0, 0, 0.012f), V(sL + 0.02f, sW + 0.02f, 0.024f), Palette.Stone);
            k.Box(V(0, 0, 0.05f), V(sL, sW, 0.1f), CTar);
            foreach (int f in new[] { Front, Back })
                for (int i = 0; i < 7; i++) k.FBox(sk, f, -0.18f + i * 0.06f, 0.062f, 0.034f, 0.05f, 0.004f, CHole);
            foreach (int i in new[] { -1, 1 }) k.FBox(sk, Left, i * 0.1f, 0.062f, 0.034f, 0.05f, 0.004f, CHole);
            k.Door(sk, Left, 0f, s.doorW, s.doorH, HouseKit.DoorKind.Plank);
            foreach (int du in new[] { -1, 1 }) k.FBox(sk, Left, du * 0.052f, (s.doorH + 0.01f) / 2f, 0.016f, s.doorH + 0.01f, 0.016f, Palette.Ember); // #935: the carved frame round the taller door
            k.FBox(sk, Left, 0, s.doorH + 0.015f, 0.12f, 0.018f, 0.016f, Palette.Ember);
            k.Lantern(sk, Left, 0.07f, 0.11f);
            Skirt(k, sL, sW, 0.06f, 0.1f);
            const float aL = 0.36f, aW = 0.24f, ah = 0.24f;
            var ba = new HBody(0, 0, aL, aW);
            k.Box(V(0, 0, ah / 2f), V(aL, aW, ah), CTar);
            foreach (int f in new[] { Front, Back, Left }) PlankWall(k, ba, f, 0.15f, ah, staves, 0.022f);
            Skirt(k, aL, aW, 0.05f, ah);
            const float nL = 0.3f, nW = 0.15f, nh = 0.38f, nrh = 0.22f;
            var bn = new HBody(0, 0, nL, nW);
            k.Box(V(0, 0, nh / 2f), V(nL, nW, nh), CTar);
            foreach (int f in new[] { Front, Back, Left }) PlankWall(k, bn, f, ah + 0.04f, nh, staves, 0.02f);
            foreach (int f in new[] { Front, Back })
                foreach (float u in new[] { -0.08f, 0f, 0.08f }) Slit(k, bn, f, u, nh - 0.045f, 0.02f, 0.02f, 0.006f);
            Slit(k, bn, Left, 0, nh - 0.03f, 0.022f, 0.022f, 0.006f);
            k.GableEnds(0, 0, nh, nL, nW, nrh, CTar);
            k.Gable(0, 0, nh, nL, nW, nrh, CShingleDark, oh: 0.03f, ohx: 0.03f, t: 0.022f, rim: CTar, nseg: 6, nx: 4, bands: new[] { CShingle, CShingleDark }, upends: 0.02f);
            Finials(k, 0, nh + 0.03f, nrh, new[] { -nL / 2f - 0.025f, nL / 2f + 0.025f }, Palette.Timber);
            foreach (float x in new[] { -nL / 2f - 0.03f, nL / 2f + 0.03f }) k.Box(V(x, 0, nh + nrh + 0.06f), V(0.014f, 0.014f, 0.05f), Palette.Ember, R3.Rot(y: x < 0f ? 25f : -25f));
            k.EndLong();
            // the apse at the back: a round drum with a cone and a tiny spire
            const float ay = ny + 0.23f + 0.05f;
            k.Prism(V(0, ay, 0), 0.07f, 0.07f, 0.22f, 8, CTar);
            k.Prism(V(0, ay, 0.22f), 0.085f, 0f, 0.12f, 8, CShingleDark);
            k.Prism(V(0, ay, 0.33f), 0.012f, 0f, 0.08f, 4, CShingleDark);
            // the central tower: three stages and a spire on the ridge; #923: the bell in the middle stage's front opening
            const float z = 0.38f + 0.22f - 0.03f;
            k.Box(V(0, ny, z + 0.04f), V(0.08f, 0.08f, 0.08f), CTar);
            Frustum(k, 0, ny, z + 0.08f, 0.065f, 0.04f, 0.03f, CShingleDark);
            k.Box(V(0, ny, z + 0.14f), V(0.06f, 0.06f, 0.06f), CTar);
            foreach (int sx in new[] { -1, 1 }) k.Box(V(sx * 0.031f, ny, z + 0.14f), V(0.004f, 0.03f, 0.035f), CHole);
            k.Box(V(0, ny - 0.031f, z + 0.14f), V(0.03f, 0.004f, 0.035f), CHole);
            // #926: the bell swings in the dawn beat (BellRope draws it, 1.4× and apart in play)
            Frustum(k, 0, ny, z + 0.17f, 0.05f, 0f, 0.2f, CShingleDark);
            Cross(k, 0, ny, z + 0.36f, 0.04f, Palette.Iron, 0.007f);
            GraveCrosses(k, s);
            BellRope(k, ChurchLook.CTown); // #926
        }
    }
}
