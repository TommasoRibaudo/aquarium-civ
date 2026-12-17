// #894 (#686 set A, decisions.md 2026-12-04): the homes' and taverns' looks of house set A (historic), ported from the owner-approved
// Blender builders in F:/GameDev-media/686-houses/houses.py (v1_wattle, v2_frame, t1_jetty, t2_stone, tavern_v, tavern_t, style PLAIN).
// The builders keep houses.py's own space and numbers (x right, y back: the front is -y, z up; game units) through a small kit
// (HouseKit) that maps each point to the lot's space (x, z, y) and winds every face away from a point inside its part, so houses.py's
// mixed winding (Cycles shades both sides) never shows. The dispatch (DrawHouseLook) also serves set C (#895): BuildHouseSetC.
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class Pieces
    {
        /// <summary>
        /// #895 implements this in its own file (set C, northern). <paramref name="w"/>, <paramref name="d"/>: the lot's size in box units as
        /// <see cref="PieceData.w"/> / <see cref="PieceData.d"/> give it (a home: the lot's w x d, or 0.82 w x 0.85 d for a small one; a tavern:
        /// the lot's). <c>mb.M</c> is the lot's frame on entry (origin = the lot's middle on the ground, +y up, local -z = the front, where the
        /// door goes); the dispatch restores it afterwards. <paramref name="era"/> is Village or Town (the camp keeps its tents and fire);
        /// <paramref name="look"/> 0 or 1 (a tavern: 0). The piece stands on the ground (#894: BoxView no longer sinks a house-look home).
        /// Both sets fit the lot the same way (#895's rule, <see cref="FitHouse"/>): one scale, at most <see cref="HouseKCap"/>, a long
        /// body shortened first. Set <paramref name="built"/> true when it drew; left false, set A's builder draws instead.
        /// </summary>
        static partial void BuildHouseSetC(MeshBuilder mb, Era era, int look, bool tavern, float w, float d, int seed, ref bool built);

        /// <summary>The largest scale a house look is drawn at (1 = the renders' size): set C's KCap (#895), so both sets read the same size.</summary>
        public const float HouseKCap = 0.85f;

        /// <summary>A home in the village or the town, drawn from its lot's house look (#893: <see cref="PieceData.houseSet"/>,
        /// <see cref="PieceData.era"/> = the lot's look era, <see cref="PieceData.houseLook"/>).</summary>
        public static void HomeLook(MeshBuilder mb, PieceData p) => DrawHouseLook(mb, p.houseSet, p.era, p.houseLook, false, p.w, p.d, p.seed);

        /// <summary>The tavern of the village or the town, in the box's set (<see cref="PieceData.houseSet"/>: the box's lean).</summary>
        public static void TavernLook(MeshBuilder mb, PieceData p) => DrawHouseLook(mb, p.houseSet, p.era, 0, true, p.w, p.d, p.seed);

        /// <summary>The dispatch: set C (#895) if it is there, else set A for the same era and look.</summary>
        public static void DrawHouseLook(MeshBuilder mb, HouseSet set, Era era, int look, bool tavern, float w, float d, int seed)
        {
            var saved = mb.M;
            bool built = false;
            if (set == HouseSet.C) BuildHouseSetC(mb, era, look, tavern, w, d, seed, ref built);
            mb.M = saved;
            if (!built) BuildHouseSetA(mb, era, look, tavern, w, d, seed);
            mb.M = saved;
        }

        // ---------------- set A: which design, its size, how it sits on the lot ----------------
        enum ADesign { Wattle, Frame, Jetty, Stone, TavernV, TavernT }

        static ADesign DesignOf(Era era, int look, bool tavern) =>
            tavern ? (era == Era.Town ? ADesign.TavernT : ADesign.TavernV)
                   : era == Era.Town ? (look > 0 ? ADesign.Stone : ADesign.Jetty) : (look > 0 ? ADesign.Frame : ADesign.Wattle);

        /// <summary>A design's ground-floor body (W0 along x, D front to back) and its bounds past the body (houses.py's units): the eaves
        /// left and right, the eave or step in front, the eave behind; the shortest the body may be squeezed to. Side props (a woodpile, a
        /// hurdle, barrels, a chimney at the gable) are left out of the bounds, so they don't shrink the house: #919, each is pulled in to
        /// stay inside the lot (<see cref="HouseKit.Side"/>), or moved or left out where the lot has no room beside the house. The taverns'
        /// hanging sign and ale stake reach a little over the street in front, above head height.</summary>
        struct ASize { public float W0, D, padL, padR, front, back, minFrac; }

        static ASize SizeOf(ADesign k) => k switch
        {
            ADesign.Wattle => new ASize { W0 = 0.44f, D = 0.32f, padL = 0.06f, padR = 0.06f, front = 0.076f, back = 0.06f, minFrac = 0.75f },
            ADesign.Frame => new ASize { W0 = 0.48f, D = 0.34f, padL = 0.05f, padR = 0.05f, front = 0.083f, back = 0.075f, minFrac = 0.75f },
            ADesign.Jetty => new ASize { W0 = 0.46f, D = 0.34f, padL = 0.04f, padR = 0.04f, front = 0.094f, back = 0.05f, minFrac = 0.75f },
            ADesign.Stone => new ASize { W0 = 0.5f, D = 0.36f, padL = 0.03f, padR = 0.03f, front = 0.045f, back = 0.045f, minFrac = 0.85f },
            ADesign.TavernV => new ASize { W0 = 0.72f, D = 0.38f, padL = 0.08f, padR = 0.08f, front = 0.09f, back = 0.08f, minFrac = 0.75f },
            _ => new ASize { W0 = 0.64f, D = 0.38f, padL = 0.04f, padR = 0.04f, front = 0.085f, back = 0.05f, minFrac = 0.75f },
        };

        /// <summary>
        /// #895's fitting rule, shared so both sets read the same size in one box: one scale k = min(<see cref="HouseKCap"/>, the lot's depth
        /// over the drawing's, the lot's width over the drawing's with the body squeezed to <see cref="ASize.minFrac"/>); then the body is
        /// squeezed along x only as far as the lot's width needs (set C rebuilds a shorter body; set A squeezes its drawing along x, the roof
        /// rule holds under any such stretch). The drawing's bounds are centred on the lot; the door is on its front (-z).
        /// Returns the design-to-lot matrix (houses.py's x, y, z to the lot's x, y, z is the kit's, not here); <paramref name="scale"/> is
        /// (k * squeeze, k, k) and <paramref name="frontZ"/> the lot z of the body's front wall.
        /// </summary>
        static Matrix4x4 FitHouse(in ASize a, float w, float d, out Vector3 scale, out float frontZ) => FitHouse(a, w, d, out scale, out frontZ, out _, out _);

        /// <summary><see cref="FitHouse(in ASize, float, float, out Vector3, out float)"/>, with the lot's left and right sides in the drawing's
        /// space (houses.py's x): #919, the side props stay between them (<see cref="HouseKit.Side"/>).</summary>
        static Matrix4x4 FitHouse(in ASize a, float w, float d, out Vector3 scale, out float frontZ, out float lotL, out float lotR)
        {
            if (w <= 0f) w = a.W0 + a.padL + a.padR;
            if (d <= 0f) d = a.D + a.front + a.back;
            float wmin = a.W0 * a.minFrac;
            float k = Mathf.Min(HouseKCap, Mathf.Min(d / (a.D + a.front + a.back), w / (wmin + a.padL + a.padR)));
            float W = Mathf.Clamp(w / k - a.padL - a.padR, wmin, a.W0), fx = W / a.W0;
            float cx = (a.padR - a.padL) / 2f, cy = (a.back - a.front) / 2f;
            scale = new Vector3(k * fx, k, k);
            frontZ = (-a.D / 2f - cy) * k;
            lotL = (-w / 2f + cx * k) / scale.x; lotR = (w / 2f + cx * k) / scale.x; // the lot's x = scale.x * x - cx * k
            var m = Matrix4x4.identity; // a scale and a shift (no TRS: the offline harness runs without the engine)
            m.m00 = scale.x; m.m11 = scale.y; m.m22 = scale.z; m.m03 = -cx * k; m.m23 = -cy * k;
            return m;
        }

        static void BuildHouseSetA(MeshBuilder mb, Era era, int look, bool tavern, float w, float d, int seed)
        {
            var k = DesignOf(era, look, tavern);
            var a = SizeOf(k);
            var saved = mb.M;
            mb.M = saved * FitHouse(a, w, d, out _, out _, out float lotL, out float lotR);
            var kit = new HouseKit(mb, seed, Phase(seed)) { LotL = lotL, LotR = lotR };
            kit.Box(new Vector3(0f, 0f, -0.03f), new Vector3(a.W0 + 0.02f, a.D + 0.02f, 0.06f), k == ADesign.Wattle ? Palette.Timber : Palette.Stone, bare: true); // a footing under the ground: shows only on a slope
            switch (k)
            {
                case ADesign.Wattle: V1Wattle(kit); break;
                case ADesign.Frame: V2Frame(kit); break;
                case ADesign.Jetty: T1Jetty(kit); break;
                case ADesign.Stone: T2Stone(kit); break;
                case ADesign.TavernV: TavernV(kit); break;
                default: TavernT(kit); break;
            }
            kit.FlushFrames();
            mb.M = saved;
        }

        /// <summary>A home's front as CampLife uses it (the door people come out of, the lantern beside it, the mended things: a flower box
        /// under the window, a painted door, herbs by the door), lot-local (y above the ground).</summary>
        public struct HomeFace
        {
            public float frontZ, hw;
            public float doorX, doorY, doorTop;
            public float windowX, windowY, windowH;
            /// <summary>The front window already has a flower box (set A's stone house, set C's stone and boards): CampLife draws none of
            /// its own there (a mend tends it).</summary>
            public bool windowFlowers;
        }

        /// <summary>The front of a home drawn with a house look; false for a camp's tent (CampLife keeps its own numbers). Set C homes use
        /// set C's own door and window (<see cref="SetCFace"/>).</summary>
        public static bool HomeLookFace(PieceData p, out HomeFace f)
        {
            f = default;
            if (p == null || p.kind != PieceKind.Home || p.era == Era.Camp) return false;
            if (p.houseSet == HouseSet.C && SetCFace(p.era, p.houseLook, p.w, p.d, out f)) return true; // #895's own door and window
            var k = DesignOf(p.era, p.houseLook, false);
            var a = SizeOf(k);
            FitHouse(a, p.w, p.d, out var s, out float fz);
            // houses.py: the door's middle (u), its foot and height; the front window's middle and height
            float du, dz0, dh, wu, wv, wh;
            switch (k)
            {
                case ADesign.Wattle: du = 0.08f; dz0 = 0.03f; dh = WattleDoorH; wu = -0.1f; wv = 0.15f; wh = 0.045f; break;
                case ADesign.Frame: du = 0.1f; dz0 = 0.02f; dh = FrameDoorH; wu = -0.13f; wv = 0.2f; wh = 0.065f; break;
                case ADesign.Jetty: du = 0.1f; dz0 = 0.06f; dh = JettyDoorH; wu = -0.12f; wv = 0.19f; wh = 0.07f; break;
                default: du = 0f; dz0 = 0f; dh = StoneDoorH; wu = -0.15f; wv = 0.15f; wh = 0.075f; break;
            }
            f.frontZ = fz;
            f.hw = s.x * a.W0;
            f.doorX = s.x * du; f.doorY = s.y * (dz0 + dh / 2f); f.doorTop = s.y * (dz0 + dh);
            f.windowX = s.x * wu; f.windowY = s.y * wv; f.windowH = s.y * wh;
            f.windowFlowers = k == ADesign.Stone;
            return true;
        }

        // ---------------- the colours (houses.py's palette mixes) ----------------
        static Color Mix(Color a, Color b, float t) => Color.LerpUnclamped(a, b, t);
        static readonly Color HDaub = Mix(Palette.PlasterWarm, Palette.Loam, 0.42f);
        static readonly Color HWattle = Mix(Palette.Bark, Palette.Thatch, 0.35f);
        static readonly Color HThatchOld = Mix(Palette.Thatch, Palette.Loam, 0.38f);
        static readonly Color HThatchDark = Mix(Palette.Thatch, Palette.Bark, 0.38f);
        static readonly Color HTerraDark = Mix(Palette.Terracotta, Palette.Bark, 0.22f);
        static readonly Color HSlateDark = Mix(Palette.Slate, Palette.Iron, 0.3f);
        static readonly Color HBrick = Mix(Palette.Terracotta, Palette.Bark, 0.3f);
        static readonly Color HHole = Mix(Palette.Door, Palette.Iron, 0.6f);
        /// <summary>Set A's horn pane (the village frame house and tavern): pale by day as the approved render (owner 2026-12-04), a #896 window
        /// at night. The one window that is not dark by day (ViewKitTests allows it; the owner judges it on the shots).</summary>
        public static readonly Color HornPane = Mix(Palette.WindowLit, Palette.Canvas, 0.55f);
        static readonly Color HHorn = HornPane;
        static readonly Color HGold = Palette.Flowers[1];
        /// <summary>Window glass by day: #896's dark glass (decisions 2026-12-04: dark by day, lit at night). Every pane goes through
        /// <see cref="HouseKit.Lit"/>, so the night look is #896's window glow, like the rest of the town.</summary>
        static readonly Color HGlass = Palette.WindowGlass;
        static readonly Color HDoorGreen = new Color(0x4F / 255f, 0x7A / 255f, 0x5A / 255f); // t1's painted door (owner 2026-12-04: the door reads against the studs)
        static readonly Color HTavernDoor = Mix(Palette.Tunics[1], Palette.Door, 0.3f);          // a painted door, not timber-brown (the same rule)

        // ---------------- the kit: houses.py's MB + helpers in its own space ----------------
        /// <summary>A 3x3 rotation as three columns (houses.py's mathutils.Matrix), in houses.py's space.</summary>
        struct R3
        {
            public Vector3 x, y, z;
            public static readonly R3 I = new R3 { x = new Vector3(1, 0, 0), y = new Vector3(0, 1, 0), z = new Vector3(0, 0, 1) };
            public Vector3 Mul(Vector3 v) => x * v.x + y * v.y + z * v.z;
            public static R3 operator *(R3 a, R3 b) => new R3 { x = a.Mul(b.x), y = a.Mul(b.y), z = a.Mul(b.z) };
            public static R3 Cols(Vector3 a, Vector3 b, Vector3 c) => new R3 { x = a, y = b, z = c };
            public static R3 RX(float deg) { float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); return Cols(new Vector3(1, 0, 0), new Vector3(0, c, s), new Vector3(0, -s, c)); }
            public static R3 RY(float deg) { float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); return Cols(new Vector3(c, 0, -s), new Vector3(0, 1, 0), new Vector3(s, 0, c)); }
            public static R3 RZ(float deg) { float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); return Cols(new Vector3(c, s, 0), new Vector3(-s, c, 0), new Vector3(0, 0, 1)); }
            /// <summary>houses.py's rotm(x, y, z): Rz @ Ry @ Rx, degrees.</summary>
            public static R3 Rot(float x = 0f, float y = 0f, float z = 0f) => RZ(z) * RY(y) * RX(x);
            /// <summary>The rotation taking +z to <paramref name="d"/> (houses.py: Matrix.Rotation(z.angle(d), 3, z.cross(d))).</summary>
            public static R3 Up(Vector3 d)
            {
                d = d.normalized;
                var k = Vector3.Cross(new Vector3(0, 0, 1), d);
                float s = k.magnitude, c = d.z;
                if (s < 1e-6f) return I;
                k /= s;
                Vector3 R(Vector3 v) => v * c + Vector3.Cross(k, v) * s + k * (Vector3.Dot(k, v) * (1f - c));
                return Cols(R(new Vector3(1, 0, 0)), R(new Vector3(0, 1, 0)), R(new Vector3(0, 0, 1)));
            }
        }

        /// <summary>A wall body: remembers its doors and windows so the timber frame, drawn last, leaves them clear (houses.py's Body).</summary>
        sealed class HBody
        {
            public float cx, cy, w, d;
            public readonly List<Vector4>[] gaps = { new(), new(), new(), new() }; // per face: (u lo, u hi, z lo, z hi)
            public HBody(float cx, float cy, float w, float d) { this.cx = cx; this.cy = cy; this.w = w; this.d = d; }
            public void Gap(int f, float u, float w, float zlo, float zhi) => gaps[f].Add(new Vector4(u - w / 2f, u + w / 2f, zlo, zhi));
            /// <summary>A face's origin (its middle on the ground), along-direction, outward normal and length.</summary>
            public void Face(int f, out Vector3 o, out Vector3 ud, out Vector3 nn, out float len)
            {
                switch (f)
                {
                    case Front: o = new Vector3(cx, cy - d / 2f, 0); ud = new Vector3(1, 0, 0); nn = new Vector3(0, -1, 0); len = w; break;
                    case Back: o = new Vector3(cx, cy + d / 2f, 0); ud = new Vector3(-1, 0, 0); nn = new Vector3(0, 1, 0); len = w; break;
                    case Right: o = new Vector3(cx + w / 2f, cy, 0); ud = new Vector3(0, 1, 0); nn = new Vector3(1, 0, 0); len = d; break;
                    default: o = new Vector3(cx - w / 2f, cy, 0); ud = new Vector3(0, -1, 0); nn = new Vector3(-1, 0, 0); len = d; break;
                }
            }
        }

        const int Front = 0, Back = 1, Right = 2, Left = 3;

        /// <summary>feedback#139: gable ends drawn but still waiting for their roof (never drawn). 0 once every building is built.</summary>
        internal static int GableEndsWaiting => GableRoof.Waiting;

        /// <summary>
        /// feedback#139: a gable roof's shape as both kits' <c>Gable</c> lay it, so its gable ends reach its underside. The roof is lifted
        /// by its thickness plus its slope over 2 cm (the roof lift rule, docs/tooling.md 2026-12-04), and a plain triangle from the wall
        /// top left that lift open: you saw through the house between the gable and the roof. <see cref="Outline"/> follows the underside
        /// (bulge, sag and upturned ends included) and tucks <see cref="Tuck"/> of the roof's thickness up into the slab.
        /// </summary>
        readonly struct GableRoof
        {
            readonly float cx, cy, z0, w, ox, hd, h, oh, t, sag, bulge, upends;
            readonly int nseg, nx;

            /// <summary>How far into the slab an end reaches, as a part of its thickness: hides the slab's non-planar quads, never pokes
            /// through its top.</summary>
            public const float Tuck = 0.35f;

            /// <summary>Gable ends drawn but still waiting for their roof (both kits; 0 once every building is drawn: HouseBench and
            /// HouseLookFitTests check it).</summary>
            public static int Waiting;

            public GableRoof(float cx, float cy, float z0, float w, float ox, float d, float h, float oh, float t, float sag, float bulge, int nseg, int nx, float upends)
            {
                this.cx = cx; this.cy = cy; this.z0 = z0; this.w = w; this.ox = ox; hd = d / 2f; this.h = h; this.oh = oh; this.t = t;
                this.sag = sag; this.bulge = bulge; this.nseg = Mathf.Max(1, nseg); this.nx = Mathf.Max(1, nx); this.upends = upends;
            }

            /// <summary>The gable ends drawn with the same middle, wall top, depth and height belong to this roof.</summary>
            public bool Fits(float x, float y, float z, float d, float hh)
                => Mathf.Abs(x - cx) < 1e-4f && Mathf.Abs(y - cy) < 1e-4f && Mathf.Abs(z - z0) < 1e-4f && Mathf.Abs(d / 2f - hd) < 1e-4f && Mathf.Abs(hh - h) < 1e-4f;

            /// <summary>The slab's top on row <paramref name="i"/> (0 the eave, nseg the ridge) at x: Gable's grid point formula, linear
            /// between its columns (as its faces are).</summary>
            float Top(int i, float x)
            {
                float zl = z0 + t + h * 0.02f / hd, ez = zl - h * oh / hd, u = i / (float)nseg;
                float f = Mathf.Clamp01((x - (cx - w / 2f - ox)) / (w + 2f * ox)) * nx;
                int j = Mathf.Min(nx - 1, (int)f);
                return Mathf.Lerp(Z(j, u, ez, zl), Z(j + 1, u, ez, zl), f - j);
            }

            float Z(int j, float u, float ez, float zl)
            {
                float fj = j / (float)nx, e = 2f * fj - 1f;
                return ez + (zl + h - ez) * u + bulge * Mathf.Sin(Mathf.PI * u) - sag * Mathf.Sin(Mathf.PI * fj) * u + upends * e * e * (0.3f + 0.7f * u);
            }

            /// <summary>The gable at x, in (y, z) from the front wall's foot, up the underside over the ridge, to the back wall's foot.</summary>
            public List<Vector2> Outline(float x)
            {
                var o = new List<Vector2>();
                float tk = t * Tuck, uw = oh / (hd + oh) * nseg; // the wall line's row (fractional)
                int iw = Mathf.Min(nseg - 1, (int)uw);
                float zw = Mathf.Lerp(Top(iw, x), Top(iw + 1, x), uw - iw) - t + tk;
                var up = new List<Vector2>();
                for (int i = iw + 1; i < nseg; i++) up.Add(new Vector2((hd + oh) * (1f - i / (float)nseg), Top(i, x) - t + tk));
                o.Add(new Vector2(cy - hd, z0));
                o.Add(new Vector2(cy - hd, zw));
                foreach (var p in up) o.Add(new Vector2(cy - p.x, p.y));
                o.Add(new Vector2(cy, Top(nseg, x) - t + tk));
                for (int i = up.Count - 1; i >= 0; i--) o.Add(new Vector2(cy + up[i].x, up[i].y));
                o.Add(new Vector2(cy + hd, zw));
                o.Add(new Vector2(cy + hd, z0));
                return o;
            }
        }

        /// <summary>houses.py's PLAIN style (the one set A uses).</summary>
        const float SWonk = 0.5f, SSag = 0.004f, SBulge = 0.012f, STrim = 0.022f;

        sealed class HouseKit
        {
            readonly MeshBuilder mb;
            readonly System.Random rng;
            readonly float p0, p1; // lamp phases: the ground floor, the upper floor (Pieces.House and set C: +0.17 a storey)
            readonly Vector3[] ring = new Vector3[12];
            readonly List<System.Action> frames = new();

            public HouseKit(MeshBuilder mb, int seed, float lampPhase) { this.mb = mb; rng = new System.Random(seed); p0 = lampPhase; p1 = Mathf.Repeat(lampPhase + 0.17f, 1f); }

            /// <summary>#925: the builder, for the trade props' glow (a forge's or an oven's fire: emission 1 by day and night).</summary>
            public MeshBuilder Mb => mb;
            /// <summary>#925: the lamp phase of a window at height <paramref name="v"/> (the ground floor's or the upper floor's).</summary>
            public float PhaseAt(float v) => Ph(v);

            /// <summary>#919: the lot's left and right sides in houses.py's x (<see cref="FitHouse(in ASize, float, float, out Vector3, out float, out float, out float)"/>).</summary>
            public float LotL = -99f, LotR = 99f;

            /// <summary>#919: where a side prop of half-width <paramref name="half"/> drawn at <paramref name="x"/> goes so it stays inside the lot:
            /// pulled in towards the house, never nearer the middle than <paramref name="inner"/> (its x against the wall). NaN when even
            /// there it would leave the lot (the caller leaves it out or moves it).</summary>
            public float Side(float x, float half, float inner)
            {
                if (x >= 0f) { float m = LotR - half; return m < inner ? float.NaN : Mathf.Min(x, m); }
                float n = LotL + half; return n > inner ? float.NaN : Mathf.Max(x, n);
            }

            /// <summary>houses.py's rng.uniform (the house's own dice: wall tilt, stones, chimney wobble).</summary>
            public float Uni(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            Vector3 L(Vector3 p) // houses.py (x, y back, z up) to the lot (x, y up, z back), through the Long frame (#923) when one is open
            {
                if (longOn) p = longR.Mul(p) + longT;
                return new(p.x, p.z, p.y);
            }

            // #923: church.py's Long: a sub-frame turned 90 degrees about z and moved, so Body() and Gable() build a nave whose ridge runs
            // front to back (local x = the lot's depth). Its frames are drawn when it ends (church.py flushes them on exit).
            bool longOn; R3 longR = R3.I; Vector3 longT;
            public void BeginLong(float x, float y, float z = 0f) { longOn = true; longR = R3.RZ(90f); longT = new Vector3(x, y, z); }
            public void EndLong() { FlushFrames(); longOn = false; longR = R3.I; longT = default; }

            /// <summary>#923: the ground-floor lamp phase (church.py's openings light with it).</summary>
            public float Phase0 => p0;

            /// <summary>#923: what is drawn next is a #896 window (its day colour by day, the window glow at night, at <paramref name="phase"/>)
            /// until <see cref="LitOff"/>.</summary>
            public void LitOn(float phase) { mb.lamp = Mathf.Repeat(phase, 1f); mb.emission = MeshBuilder.DayDark; }
            public void LitOff() { mb.lamp = -1f; mb.emission = 0f; }

            /// <summary>#923: a flat polygon (church.py's arches), wound away from <paramref name="inside"/>.</summary>
            public void FlatPoly(Color col, Vector3 inside, Vector3[] p, int n) => Poly(col, inside, p, n);

            Color Jit(Color c)
            {
                float j = 1f + mb.Range(-mb.jitter, mb.jitter);
                return new Color(Mathf.Min(1f, c.r * j), Mathf.Min(1f, c.g * j), Mathf.Min(1f, c.b * j), 1f);
            }

            // ---- faces, wound away from a point inside their part ----
            public void Face(Color col, Vector3 inside, Vector3 a, Vector3 b, Vector3 c)
            {
                Vector3 la = L(a), lb = L(b), lc = L(c), li = L(inside);
                var n = Vector3.Cross(lb - la, lc - la);
                var k = Jit(col);
                if (Vector3.Dot(n, (la + lb + lc) / 3f - li) < 0f) mb.TriC(la, lc, lb, k, k, k);
                else mb.TriC(la, lb, lc, k, k, k);
            }

            public void Face(Color col, Vector3 inside, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
            {
                Vector3 la = L(a), lb = L(b), lc = L(c), ld = L(d), li = L(inside);
                var n = Vector3.Cross(lc - la, ld - lb); // the quad's normal from its diagonals
                var k = Jit(col);
                if (Vector3.Dot(n, (la + lb + lc + ld) / 4f - li) < 0f) { mb.TriC(la, lc, lb, k, k, k); mb.TriC(la, ld, lc, k, k, k); }
                else { mb.TriC(la, lb, lc, k, k, k); mb.TriC(la, lc, ld, k, k, k); }
            }

            void Poly(Color col, Vector3 inside, Vector3[] p, int n)
            {
                var nrm = Vector3.zero; var mid = Vector3.zero;
                for (int i = 0; i < n; i++) { var a = L(p[i]); var b = L(p[(i + 1) % n]); nrm += Vector3.Cross(a, b); mid += a; }
                bool flip = Vector3.Dot(nrm, mid / n - L(inside)) < 0f;
                var k = Jit(col);
                for (int i = 1; i + 1 < n; i++)
                {
                    Vector3 a = L(p[0]), b = L(p[i]), c = L(p[i + 1]);
                    if (flip) mb.TriC(a, c, b, k, k, k); else mb.TriC(a, b, c, k, k, k);
                }
            }

            // ---- solids ----
            public void Box(Vector3 c, Vector3 size, Color col, R3? rot = null, float taper = 1f, bool bottom = false, Color? top = null, bool bare = false)
            {
                var R = rot ?? R3.I;
                float hx = size.x / 2f, hy = size.y / 2f, hz = size.z / 2f;
                Vector3 P(float x, float y, float z, float t) => c + R.Mul(new Vector3(x * hx * t, y * hy * t, z * hz));
                Vector3 b0 = P(-1, -1, -1, 1), b1 = P(1, -1, -1, 1), b2 = P(1, 1, -1, 1), b3 = P(-1, 1, -1, 1);
                Vector3 t0 = P(-1, -1, 1, taper), t1 = P(1, -1, 1, taper), t2 = P(1, 1, 1, taper), t3 = P(-1, 1, 1, taper);
                if (!bare) Face(top ?? col, c, t0, t1, t2, t3);
                Face(col, c, b0, b1, t1, t0); Face(col, c, b1, b2, t2, t1); Face(col, c, b2, b3, t3, t2); Face(col, c, b3, b0, t0, t3);
                if (bottom) Face(col, c, b0, b1, b2, b3);
            }

            public void Prism(Vector3 bas, float rb, float rt, float h, int n, Color col, R3? rot = null, bool cap = true, float phase0 = 0f, Color? top = null, bool bottom = false)
            {
                var R = rot ?? R3.I;
                var inside = bas + R.Mul(new Vector3(0, 0, h * 0.4f));
                Vector3 Ring(int i, float r, float z) { float a = phase0 + 2f * Mathf.PI * i / n; return bas + R.Mul(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z)); }
                var apex = bas + R.Mul(new Vector3(0, 0, h));
                for (int i = 0; i < n; i++)
                {
                    int k = (i + 1) % n;
                    if (rt > 1e-5f) Face(col, inside, Ring(i, rb, 0), Ring(k, rb, 0), Ring(k, rt, h), Ring(i, rt, h));
                    else Face(col, inside, Ring(i, rb, 0), Ring(k, rb, 0), apex);
                }
                if (cap && rt > 1e-5f) { for (int i = 0; i < n; i++) ring[i] = Ring(i, rt, h); Poly(top ?? col, inside, ring, n); }
                if (bottom) { for (int i = 0; i < n; i++) ring[i] = Ring(i, rb, 0); Poly(col, inside, ring, n); }
            }

            /// <summary>A blob (houses.py's ball: a bush on the ale stake), simplified to a jittered icosahedron (20 faces, not 36).</summary>
            public void Blob(Vector3 c, float r, Vector3 sc, Color col) => mb.Ico(L(c), r, new Vector3(sc.x, sc.z, sc.y), col, 0.1f);

            /// <summary>A flat polygon given its top face, thickened down by t (houses.py's thick).</summary>
            public void Thick(Color col, float t, Color? rim, params Vector3[] poly)
            {
                var dn = new Vector3(0, 0, -t);
                var mid = Vector3.zero; foreach (var p in poly) mid += p; mid /= poly.Length;
                var inside = mid + dn / 2f;
                int n = poly.Length;
                for (int i = 0; i < n; i++) ring[i] = poly[i];
                Poly(col, inside, ring, n);
                for (int i = 0; i < n; i++) ring[i] = poly[i] + dn;
                Poly(col * 0.7f, inside, ring, n);
                for (int i = 0; i < n; i++) { var a = poly[i]; var b = poly[(i + 1) % n]; Face(rim ?? col, inside, a, b, b + dn, a + dn); }
            }

            /// <summary>A grid of points (rows from the eave up) thickened down by t, each row in its band colour (houses.py's slab).</summary>
            public void Slab(Vector3[,] G, float t, Color col, Color? rim, Color[] bands)
            {
                int n = G.GetLength(0), m = G.GetLength(1);
                var dn = new Vector3(0, 0, -t);
                var mid = Vector3.zero;
                foreach (var p in G) mid += p;
                mid = mid / G.Length + dn / 2f;
                for (int i = 0; i < n - 1; i++)
                {
                    var c = bands != null ? bands[i % bands.Length] : col;
                    for (int j = 0; j < m - 1; j++)
                    {
                        Vector3 q0 = G[i, j], q1 = G[i, j + 1], q2 = G[i + 1, j + 1], q3 = G[i + 1, j];
                        var ins = (q0 + q1 + q2 + q3) / 4f + dn / 2f;
                        Face(c, ins, q0, q1, q2, q3);
                        Face(c * 0.7f, ins, q0 + dn, q1 + dn, q2 + dn, q3 + dn);
                    }
                }
                void Side(Vector3 a, Vector3 b) => Face(rim ?? col, mid, a, b, b + dn, a + dn);
                for (int j = 0; j < m - 1; j++) { Side(G[0, j], G[0, j + 1]); Side(G[n - 1, j], G[n - 1, j + 1]); }
                for (int i = 0; i < n - 1; i++) { Side(G[i, 0], G[i + 1, 0]); Side(G[i, m - 1], G[i + 1, m - 1]); }
            }

            // ---- lamps: windows and lanterns light at night (NightLamps), each at its own moment ----
            /// <summary>A lamp's phase by its height: the ground floor's, or the upper floor's above 0.27 (houses.py's storey line).</summary>
            float Ph(float v) => v > 0.27f ? p1 : p0;

            /// <summary>#896's window: an opening (glass, a horn pane, a shutter hole, a door line) that shows <paramref name="day"/> by day
            /// and lights with the window glow (<see cref="Palette.WindowLit"/>) at night, at the lamp phase <paramref name="phase"/>
            /// (<see cref="MeshBuilder.Window"/>, <see cref="MeshBuilder.DayDark"/>).</summary>
            public void Lit(HBody b, int f, float u, float v, float w, float h, float depth, Color day, float phase, float outw = 0f)
            {
                mb.lamp = Mathf.Repeat(phase, 1f); mb.emission = MeshBuilder.DayDark;
                FBox(b, f, u, v, w, h, depth, day, 0f, outw);
                mb.lamp = -1f; mb.emission = 0f;
            }

            /// <summary>A glass pane: #896's dark glass by day, the window glow at night.</summary>
            public void Pane(HBody b, int f, float u, float v, float w, float h) => Lit(b, f, u, v, w, h, 0.004f, HGlass, Ph(v));

            /// <summary>A horn pane (the village's frame house and tavern): pale by day, the window glow at night.</summary>
            public void HornPane(HBody b, int f, float u, float v, float w, float h) => Lit(b, f, u, v, w, h, 0.004f, HHorn, Ph(v));

            /// <summary>#896's warm line under a village door at night (the hearth inside); by day the dark gap under the door. Tall enough
            /// to read at the default phone zoom (DoorLineH).</summary>
            public void DoorLine(HBody b, int f, float u, float w, float z0) => Lit(b, f, u, z0 + Pieces.DoorLineH / 2f, w * 0.85f, Pieces.DoorLineH, 0.012f, Palette.ShutterHole, p0 + 0.09f);

            public void LampBox(Vector3 c, Vector3 size, Color col)
            {
                mb.lamp = p0; mb.emission = 0.3f; // like Pieces.Lantern
                Box(c, size, col);
                mb.lamp = -1f; mb.emission = 0f;
            }

            /// <summary>houses.py's fbox: a box on a body's face at (u along it, v up), su x sv, depth out from the wall.</summary>
            public void FBox(HBody b, int f, float u, float v, float su, float sv, float depth, Color col, float ang = 0f, float outw = 0f, float taper = 1f)
            {
                b.Face(f, out var o, out var ud, out var nn, out _);
                var c = o + ud * u + nn * (outw + depth / 2f) + new Vector3(0, 0, v);
                Box(c, new Vector3(su, depth, sv), col, R3.Cols(ud, nn, new Vector3(0, 0, 1)) * R3.RY(ang), taper);
            }

            // ---- roofs ----
            /// <summary>houses.py's gable: two slabs along x. Lifted by its thickness plus its slope over 2 cm so the wall plates never poke
            /// through (docs/tooling.md 2026-12-04).</summary>
            public void Gable(float cx, float cy, float z0, float w, float d, float h, Color col, float oh = 0.06f, float? ohx = null, float t = 0.03f,
                Color? rim = null, float sag = 0f, float bulge = 0f, int nseg = 1, int nx = 1, Color[] bands = null, float upends = 0f)
            {
                float ox = ohx ?? oh, hd = d / 2f;
                Roofed(new GableRoof(cx, cy, z0, w, ox, d, h, oh, t, sag, bulge, nseg, nx, upends));
                z0 += t + h * 0.02f / hd;
                float ez = z0 - h * oh / hd;
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    var G = new Vector3[nseg + 1, nx + 1];
                    for (int i = 0; i <= nseg; i++)
                    {
                        float u = i / (float)nseg, y = cy + sd * (hd + oh) * (1f - u), z = ez + (z0 + h - ez) * u + bulge * Mathf.Sin(Mathf.PI * u);
                        for (int j = 0; j <= nx; j++)
                        {
                            float fj = j / (float)nx, e = 2f * fj - 1f; // #922: upends, the set C roofs' upturned ends (houses.py's gable)
                            G[i, j] = new Vector3(cx - (w / 2f + ox) + (w + 2f * ox) * fj, y, z - sag * Mathf.Sin(Mathf.PI * fj) * u + upends * e * e * (0.3f + 0.7f * u));
                        }
                    }
                    Slab(G, t, col, rim, bands);
                }
            }

            // feedback#139: gable ends wait for their roof (most builders draw them first) and follow its underside
            readonly List<GableRoof> roofs = new();
            readonly List<(float cx, float cy, float z0, float d, float h, System.Action<GableRoof> draw)> ends = new();

            void Roofed(GableRoof r)
            {
                roofs.Add(r);
                for (int i = ends.Count - 1; i >= 0; i--)
                    if (r.Fits(ends[i].cx, ends[i].cy, ends[i].z0, ends[i].d, ends[i].h)) { var e = ends[i]; ends.RemoveAt(i); GableRoof.Waiting--; e.draw(r); }
            }

            /// <summary>The two gable walls under a <see cref="Gable"/> with the same middle, wall top, depth and height, drawn up to
            /// its underside (feedback#139) once that roof is drawn (before or after this call).</summary>
            public void GableEnds(float cx, float cy, float z0, float w, float d, float h, Color col, float inset = 0f)
            {
                void Draw(GableRoof r)
                {
                    var inside = new Vector3(cx, cy, z0 + h * 0.3f);
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        float x = cx + sx * (w / 2f - inset);
                        var o = r.Outline(x);
                        var p = new Vector3[o.Count];
                        for (int i = 0; i < o.Count; i++) p[i] = new Vector3(x, o[i].x, o[i].y);
                        Poly(col, inside, p, p.Length);
                    }
                }
                foreach (var r in roofs) if (r.Fits(cx, cy, z0, d, h)) { Draw(r); return; }
                ends.Add((cx, cy, z0, d, h, Draw)); GableRoof.Waiting++;
            }

            /// <summary>houses.py's hip: four thick faces to a short ridge; <paramref name="smoke"/>: the smoke hole under each hip's apex.
            /// Lifted like <see cref="Gable"/>.</summary>
            public void Hip(float cx, float cy, float z0, float w, float d, float h, Color col, float oh = 0.07f, float t = 0.04f, Color? rim = null, float? ridge = null, bool smoke = false)
            {
                float hd = d / 2f;
                z0 += t + h * 0.02f / hd;
                float ez = z0 - h * oh / hd, ex = w / 2f + oh, ey = hd + oh;
                float rl = Mathf.Max(0f, ridge ?? (w / 2f - hd)), zt = z0 + h;
                Vector3 c1 = new(cx - ex, cy - ey, ez), c2 = new(cx + ex, cy - ey, ez), c3 = new(cx + ex, cy + ey, ez), c4 = new(cx - ex, cy + ey, ez);
                Vector3 r1 = new(cx - rl, cy, zt), r2 = new(cx + rl, cy, zt);
                if (rl > 1e-4f) { Thick(col, t, rim, c1, c2, r2, r1); Thick(col, t, rim, c3, c4, r1, r2); }
                else { Thick(col, t, rim, c1, c2, r2); Thick(col, t, rim, c3, c4, r1); }
                Thick(col, t, rim, c2, c3, r2); Thick(col, t, rim, c4, c1, r1);
                if (!smoke) return;
                var inside = new Vector3(cx, cy, ez);
                foreach (var (r, a, b, sx) in new[] { (r2, c2, c3, 1f), (r1, c4, c1, -1f) })
                {
                    Vector3 p = r + (a - r) * 0.2f, q = r + (b - r) * 0.2f, off = new(sx * 0.006f, 0, 0.004f);
                    Face(HHole, inside, r + off + new Vector3(-sx * 0.004f, 0, -0.01f), p + off, q + off);
                }
            }

            // ---- walls, frames, openings ----
            /// <summary>houses.py's wall: a box tilted a little (PLAIN: half a degree), its top dropped by what the tilt lifts (under the eave).</summary>
            public void Wall(Vector3 c, Vector3 size, Color col)
            {
                float drop = 0.004f + size.x / 2f * Mathf.Sin(SWonk * Mathf.Deg2Rad) + size.y / 2f * Mathf.Sin(SWonk * 0.5f * Mathf.Deg2Rad);
                c -= new Vector3(0, 0, drop / 2f);
                size.z -= drop;
                float ry = Uni(-1f, 1f) * SWonk, rx = Uni(-1f, 1f) * SWonk * 0.5f;
                Box(c, size, col, R3.Rot(x: rx, y: ry));
            }

            /// <summary>houses.py's frame: drawn last, once the body's doors and windows are known.</summary>
            public void Frame(HBody b, int f, float z0, float z1, int posts = 3, bool rail = true, bool braces = false, int close = 0, float tw = STrim, bool plates = true, bool cross = false, float keep = 0f)
                => frames.Add(() => DrawFrame(b, f, z0, z1, posts, rail, braces, close, tw, plates, cross, keep));

            public void FlushFrames() { foreach (var a in frames) a(); frames.Clear(); }

            static List<Vector2> Cut(float a, float c, List<Vector2> holes)
            {
                var segs = new List<Vector2> { new(a, c) };
                foreach (var h in holes)
                {
                    var nxt = new List<Vector2>();
                    foreach (var s in segs)
                    {
                        if (h.y <= s.x || h.x >= s.y) { nxt.Add(s); continue; }
                        if (h.x > s.x) nxt.Add(new Vector2(s.x, h.x));
                        if (h.y < s.y) nxt.Add(new Vector2(h.y, s.y));
                    }
                    segs = nxt;
                }
                return segs;
            }

            /// <summary>houses.py's _frame (fixed 2026-12-04): posts, plates, a rail, braces and close studs on one face, clear of every
            /// opening. A post that lands in an opening moves to its nearer side and becomes its jamb; plates and rails are cut at openings;
            /// a brace that would cross an opening is dropped; close studs keep <paramref name="keep"/> of plaster round openings and posts.</summary>
            void DrawFrame(HBody b, int f, float z0, float z1, int posts, bool rail, bool braces, int close, float tw, bool plates, bool cross, float keep)
            {
                var col = Palette.Timber;
                b.Face(f, out _, out _, out _, out float len);
                float h = z1 - z0;
                var G = new List<Vector4>();
                foreach (var g in b.gaps[f]) if (g.w > z0 && g.z < z1) G.Add(g);
                float lim = len / 2f - tw / 2f;
                bool Hit(Vector4 g, float u, float half) => u + half > g.x && u - half < g.y;
                void VStick(float u, float half, float depth, float wide)
                {
                    var holes = new List<Vector2>();
                    foreach (var g in G) if (Hit(g, u, half)) holes.Add(new Vector2(g.z, g.w));
                    foreach (var s in Cut(z0, z1, holes))
                        if (s.y - s.x > tw * 0.8f) FBox(b, f, u, (s.x + s.y) / 2f, wide, s.y - s.x, depth, col);
                }
                bool AnyHit(float u, float half) { foreach (var g in G) if (Hit(g, u, half)) return true; return false; }
                var placed = new List<float>();
                for (int k = 0; k < posts; k++)
                {
                    float u = -len / 2f + tw / 2f + (len - tw) * k / (posts - 1);
                    Vector4? first = null;
                    foreach (var g in G) if (Hit(g, u, tw / 2f)) { first = g; break; }
                    if (first.HasValue && Mathf.Abs(u) < lim - 1e-6f)
                    {
                        var g = first.Value;
                        float a = g.x - tw / 2f, c = g.y + tw / 2f;
                        bool okA = Mathf.Abs(a) <= lim && !AnyHit(a, tw / 2f), okC = Mathf.Abs(c) <= lim && !AnyHit(c, tw / 2f);
                        if (okA != okC) u = okA ? a : c;
                        else u = Mathf.Abs(a - u) <= Mathf.Abs(c - u) ? a : c;
                    }
                    bool near = false; foreach (var q in placed) if (Mathf.Abs(u - q) < tw * 1.5f) near = true;
                    if (near) continue;
                    placed.Add(u); VStick(u, tw / 2f, 0.012f, tw);
                }
                placed.Sort();
                if (close > 0)
                    for (int k = 0; k + 1 < placed.Count; k++)
                        for (int c = 1; c <= close; c++)
                        {
                            float u = placed[k] + (placed[k + 1] - placed[k]) * c / (close + 1);
                            bool blocked = false;
                            foreach (var g in G) if (u + tw * 0.3f + keep > g.x && u - tw * 0.3f - keep < g.y) blocked = true;
                            foreach (var q in placed) if (Mathf.Abs(u - q) < tw * 1.2f) blocked = true;
                            if (!blocked) VStick(u, tw * 0.3f, 0.009f, tw * 0.6f);
                        }
                void HBeam(float z, float thick, float depth)
                {
                    var holes = new List<Vector2>();
                    foreach (var g in G) if (g.z < z + thick / 2f && g.w > z - thick / 2f) holes.Add(new Vector2(g.x, g.y));
                    foreach (var s in Cut(-len / 2f, len / 2f, holes))
                        if (s.y - s.x > tw) FBox(b, f, (s.x + s.y) / 2f, z, s.y - s.x, thick, depth, col);
                }
                if (plates) { HBeam(z1 - tw / 2f, tw, 0.013f); HBeam(z0 + tw / 2f, tw, 0.013f); }
                if (rail) HBeam(z0 + h * 0.5f, tw * 0.8f, 0.011f);
                if ((braces || cross) && placed.Count > 1)
                {
                    float top = z0 + h * (rail ? 0.5f : 1f);
                    bool Clear(Vector2 p, Vector2 q)
                    {
                        foreach (var g in G)
                            for (int i = 0; i <= 12; i++)
                            {
                                float t = i / 12f, x = p.x + (q.x - p.x) * t, y = p.y + (q.y - p.y) * t;
                                if (g.x - tw < x && x < g.y + tw && g.z - tw < y && y < g.w + tw) return false;
                            }
                        return true;
                    }
                    foreach (var (k, sgn) in new[] { (0, 1), (placed.Count - 1, -1) })
                    {
                        float ua = placed[k], ub = placed[k + sgn], va = z0 + tw, vb = top - tw;
                        float ln = Mathf.Sqrt((ub - ua) * (ub - ua) + (vb - va) * (vb - va)), a = Mathf.Atan2(vb - va, Mathf.Abs(ub - ua)) * Mathf.Rad2Deg;
                        if (Clear(new Vector2(ua, va), new Vector2(ub, vb))) FBox(b, f, (ua + ub) / 2f, (va + vb) / 2f, ln, tw * 0.8f, 0.01f, col, sgn > 0 ? -a : a);
                        if (cross && Clear(new Vector2(ua, vb), new Vector2(ub, va))) FBox(b, f, (ua + ub) / 2f, (va + vb) / 2f, ln, tw * 0.8f, 0.01f, col, sgn > 0 ? a : -a);
                    }
                }
            }

            public enum Win { Hole, Horn, Glazed, White }

            /// <summary>houses.py's window: a shutter hole, a horn pane, or glass in a timber (glazed) or painted (white) frame with glazing
            /// bars and a sill; <paramref name="accent"/>: painted shutters; <paramref name="flowers"/>: a flower box.</summary>
            public void Window(HBody b, int f, float u, float v, float w, float h, Win kind, Color? accent = null, bool flowers = false)
            {
                var T = Palette.Timber;
                b.Gap(f, u, w + 0.03f, v - h / 2f - 0.012f, v + h / 2f + 0.014f);
                switch (kind)
                {
                    case Win.Hole: // the village's first look: no glass; #896's shutter hole, lit from inside at night
                        Lit(b, f, u, v, w, h, 0.004f, Palette.ShutterHole, Ph(v));
                        FBox(b, f, u, v + h / 2f + 0.008f, w + 0.03f, 0.016f, 0.012f, T);
                        FBox(b, f, u - w * 0.8f, v, w * 0.55f, h, 0.008f, Palette.WoodLight, 0f, 0.006f);
                        return;
                    case Win.Horn:
                        HornPane(b, f, u, v, w, h);
                        for (int du = -1; du <= 1; du += 2) FBox(b, f, u + du * w / 2f, v, 0.012f, h + 0.012f, 0.01f, T);
                        FBox(b, f, u, v + h / 2f, w + 0.02f, 0.014f, 0.011f, T); FBox(b, f, u, v - h / 2f, w + 0.02f, 0.014f, 0.011f, T);
                        FBox(b, f, u, v, 0.006f, h, 0.008f, T);
                        FBox(b, f, u - w * 0.85f, v, w * 0.6f, h, 0.008f, Palette.WoodLight, 0f, 0.006f);
                        return;
                }
                var fr = kind == Win.White ? Palette.Plaster : T;
                Pane(b, f, u, v, w, h);
                for (int du = -1; du <= 1; du += 2) FBox(b, f, u + du * w / 2f, v, 0.012f, h + 0.012f, 0.011f, fr);
                FBox(b, f, u, v + h / 2f, w + 0.02f, 0.013f, 0.011f, fr);
                FBox(b, f, u, v, 0.006f, h, 0.008f, fr); FBox(b, f, u, v, w, 0.006f, 0.008f, fr);
                FBox(b, f, u, v - h / 2f - 0.006f, w + 0.03f, 0.012f, 0.02f, fr);
                if (accent.HasValue)
                    for (int du = -1; du <= 1; du += 2) FBox(b, f, u + du * (w * 0.5f + w * 0.3f + 0.008f), v, w * 0.55f, h, 0.008f, accent.Value, 0f, 0.004f);
                if (flowers)
                {
                    FBox(b, f, u, v - h / 2f - 0.022f, w + 0.02f, 0.024f, 0.03f, Palette.WoodLight);
                    for (int k = 0; k < 4; k++) FBox(b, f, u - w / 2f + 0.008f + k * (w - 0.016f) / 3f, v - h / 2f - 0.004f, 0.016f, 0.016f, 0.02f, Palette.Flowers[k % 4], 0f, 0.006f);
                }
            }

            /// <summary>Owner 2026-12-06: the one small window on a house's back wall (every look; the back faces away from the door), in
            /// the look's own style at about 20-40 triangles: a shutter hole under a lintel with a shutter, a horn pane in a timber surround,
            /// or glass in a timber (glazed) or white surround with one glazing bar and a sill. #896: dark by day (the horn pane pale, as on
            /// the front), lit at night.</summary>
            public void BackWindow(HBody b, float u, float v, float w, float h, Win kind)
            {
                var T = Palette.Timber;
                b.Gap(Back, u, w + 0.03f, v - h / 2f - 0.012f, v + h / 2f + 0.014f);
                if (kind == Win.Hole)
                {
                    Lit(b, Back, u, v, w, h, 0.004f, Palette.ShutterHole, Ph(v));
                    FBox(b, Back, u, v + h / 2f + 0.008f, w + 0.03f, 0.016f, 0.012f, T);
                    FBox(b, Back, u - w * 0.8f, v, w * 0.55f, h, 0.008f, Palette.WoodLight, 0f, 0.006f);
                    return;
                }
                var fr = kind == Win.White ? Palette.Plaster : T;
                FBox(b, Back, u, v, w + 0.024f, h + 0.024f, 0.006f, fr);
                Lit(b, Back, u, v, w, h, 0.004f, kind == Win.Horn ? HHorn : HGlass, Ph(v), 0.006f);
                FBox(b, Back, u, v, 0.006f, h, 0.004f, fr, 0f, 0.01f);
                if (kind != Win.Horn) FBox(b, Back, u, v - h / 2f - 0.015f, w + 0.03f, 0.01f, 0.018f, fr);
            }

            public enum DoorKind { Hide, Wide, Plank, Hood, Painted }

            /// <summary>houses.py's door. Every door is painted or light so it reads against the timber at phone size (owner 2026-12-04).</summary>
            public void Door(HBody b, int f, float u, float w, float h, DoorKind kind, float z0 = 0f, Color? accent = null, bool line = false, float hoodTop = 9f)
            {
                var T = Palette.Timber;
                b.Gap(f, u, w + 0.045f, -1f, z0 + h + 0.025f);
                switch (kind)
                {
                    case DoorKind.Hide:
                        FBox(b, f, u, z0 + h / 2f, w, h, 0.004f, HHole);
                        FBox(b, f, u + w * 0.18f, z0 + h * 0.55f, w * 0.7f, h * 0.92f, 0.008f, Palette.Hide, 4f, 0.003f);
                        for (int du = -1; du <= 1; du += 2) FBox(b, f, u + du * (w / 2f + 0.01f), z0 + h / 2f, 0.022f, h + 0.02f, 0.016f, Palette.Bark);
                        FBox(b, f, u, z0 + h + 0.01f, w + 0.05f, 0.02f, 0.016f, Palette.Bark);
                        // research 24 §3.1, #896: at night a warm line shows under the hide
                        DoorLine(b, f, u, w, z0);
                        return;
                    case DoorKind.Wide: // an open doorway: dark by day, the hall's glow at night (#896, like set C's)
                        Lit(b, f, u, z0 + h / 2f, w, h, 0.004f, Palette.ShutterHole, p0);
                        for (int du = -1; du <= 1; du += 2)
                        {
                            FBox(b, f, u + du * (w / 2f + 0.012f), z0 + h / 2f, 0.024f, h + 0.02f, 0.016f, T);
                            FBox(b, f, u + du * (w * 0.5f + 0.07f), z0 + h * 0.47f, 0.1f, h * 0.92f, 0.01f, accent ?? Palette.WoodLight, 0f, 0.004f); // the leaves swung back
                        }
                        FBox(b, f, u, z0 + h + 0.014f, w + 0.08f, 0.028f, 0.02f, T);
                        return;
                }
                var col = accent ?? Palette.WoodLight;
                FBox(b, f, u, z0 + h / 2f, w, h, 0.008f, col);
                if (line) DoorLine(b, f, u, w, z0); // a village house with no glass (#896)
                FBox(b, f, u - w * 0.18f, z0 + h / 2f, 0.006f, h, 0.01f, col * 0.75f);
                FBox(b, f, u + w * 0.18f, z0 + h / 2f, 0.006f, h, 0.01f, col * 0.75f);
                var fr = kind == DoorKind.Painted ? Palette.Stone : T;
                for (int du = -1; du <= 1; du += 2) FBox(b, f, u + du * (w / 2f + 0.01f), z0 + h / 2f, 0.02f, h + 0.02f, 0.014f, fr);
                FBox(b, f, u, z0 + h + 0.01f, w + 0.05f, 0.02f, 0.016f, fr);
                if (kind == DoorKind.Painted)
                {
                    Lit(b, f, u, z0 + h + 0.035f, w * 0.8f, 0.03f, 0.004f, HGlass, p0); // the fanlight: dark glass by day, lit at night
                    FBox(b, f, u, z0 + 0.01f, w + 0.06f, 0.02f, 0.05f, Palette.RockLight);
                }
                if (kind == DoorKind.Hood)
                {
                    b.Face(f, out var o, out var ud, out var nn, out _);
                    var c = o + ud * u + nn * 0.045f + new Vector3(0, 0, Mathf.Min(z0 + h + 0.05f, hoodTop)); // #935: a jetty keeps it under its beam
                    Box(c, new Vector3(w + 0.08f, 0.016f, 0.1f), Palette.Terracotta, R3.Cols(ud, nn, new Vector3(0, 0, 1)) * R3.RX(-60f));
                }
            }

            // ---- chimneys, louvre ----
            public void ChimneyStone(float x, float y, float z0, float z1, float s = 0.075f)
            {
                const int n = 4; float hh = (z1 - z0) / n;
                for (int k = 0; k < n; k++)
                {
                    var c = (k % 4) switch { 0 => Palette.Stone, 1 => Palette.RockDark, 2 => Palette.RockLight, _ => Palette.Rock };
                    float d = s * (1f - 0.04f * k);
                    Box(new Vector3(x + Uni(-1f, 1f) * 0.004f, y, z0 + hh * (k + 0.5f)), new Vector3(d, d, hh), c, R3.Rot(z: Uni(-6f, 6f)));
                }
                Box(new Vector3(x, y, z1 + 0.008f), new Vector3(s + 0.018f, s + 0.018f, 0.016f), Palette.RockDark);
                Box(new Vector3(x, y, z1 + 0.017f), new Vector3(s * 0.5f, s * 0.5f, 0.004f), HHole);
            }

            public void ChimneyBrick(float x, float y, float z0, float z1, float s = 0.065f)
            {
                Box(new Vector3(x, y, (z0 + z1) / 2f), new Vector3(s, s, z1 - z0), HBrick);
                for (int k = 0; k < 3; k++) Box(new Vector3(x, y, z0 + (z1 - z0) * (0.35f + k * 0.22f)), new Vector3(s + 0.004f, s + 0.004f, 0.006f), HTerraDark);
                Box(new Vector3(x, y, z1 + 0.008f), new Vector3(s + 0.016f, s + 0.016f, 0.016f), HTerraDark);
                Prism(new Vector3(x - 0.012f, y, z1 + 0.016f), 0.011f, 0.011f, 0.02f, 6, Palette.Terracotta);
                Prism(new Vector3(x + 0.012f, y, z1 + 0.016f), 0.011f, 0.011f, 0.02f, 6, Palette.Terracotta);
            }

            public void Louvre(float x, float y, float z)
            {
                Box(new Vector3(x, y, z + 0.025f), new Vector3(0.06f, 0.05f, 0.05f), Palette.Timber);
                Box(new Vector3(x, y - 0.026f, z + 0.03f), new Vector3(0.04f, 0.004f, 0.025f), HHole); // dark, never lit (feedback#141)
                Gable(x, y, z + 0.05f, 0.06f, 0.05f, 0.03f, HThatchDark, oh: 0.012f, t: 0.01f);
            }

            // ---- props (people-and-things.md: the woodpile, the hurdle fence, the tavern's trestle and benches, the ale stake, the barrels) ----
            public void Woodpile(float x, float y, float rz, int n)
            {
                var R = R3.Rot(z: rz);
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < n - row; i++)
                    {
                        var c = new Vector3(x, y, 0) + R.Mul(new Vector3(0, (i - (n - 1 - row) * 0.5f) * 0.034f, 0.017f + row * 0.03f));
                        Prism(c - R.Mul(new Vector3(0.06f, 0, 0)), 0.017f, 0.017f, 0.12f, 6, Palette.Bark, R * R3.Rot(y: 90f), top: Palette.WoodLight);
                    }
            }

            public void Barrel(float x, float y, float z = 0f, float r = 0.032f, float h = 0.07f, bool lying = false)
            {
                if (lying)
                {
                    var R = R3.Rot(y: 90f); var b = new Vector3(x - h / 2f, y, z + r);
                    Prism(b, r, r, h, 8, Palette.WoodLight, R, top: Palette.Timber, bottom: true);
                    foreach (float k in new[] { 0.2f, 0.8f }) Prism(b + new Vector3(h * k - 0.003f, 0, 0), r + 0.002f, r + 0.002f, 0.006f, 8, Palette.Iron, R);
                    return;
                }
                Prism(new Vector3(x, y, z), r * 0.92f, r * 0.92f, h, 8, Palette.WoodLight, top: Palette.Timber);
                foreach (float k in new[] { 0.18f, 0.78f }) Prism(new Vector3(x, y, z + h * k), r, r, 0.008f, 8, Palette.Iron, cap: false);
            }

            public void Bench(float x, float y, float ln = 0.16f, float rz = 0f)
            {
                var R = R3.Rot(z: rz);
                Box(new Vector3(x, y, 0.045f), new Vector3(ln, 0.045f, 0.014f), Palette.WoodLight, R);
                for (int s = -1; s <= 1; s += 2) Box(new Vector3(x, y, 0) + R.Mul(new Vector3(s * ln * 0.38f, 0, 0.02f)), new Vector3(0.014f, 0.04f, 0.04f), Palette.Timber, R);
            }

            /// <summary>The tavern's trestle table with mugs and a bench each side.</summary>
            public void Table(float x, float y, float ln = 0.2f, float rz = 0f, int mugs = 3)
            {
                var R = R3.Rot(z: rz);
                Box(new Vector3(x, y, 0.07f), new Vector3(ln, 0.08f, 0.014f), Palette.WoodLight, R);
                for (int s = -1; s <= 1; s += 2) Box(new Vector3(x, y, 0) + R.Mul(new Vector3(s * ln * 0.38f, 0, 0.032f)), new Vector3(0.014f, 0.06f, 0.064f), Palette.Timber, R);
                for (int k = 0; k < mugs; k++)
                    Prism(new Vector3(x, y, 0.077f) + R.Mul(new Vector3((k - (mugs - 1) / 2f) * ln * 0.28f, 0.01f * (k % 2), 0)), 0.009f, 0.009f, 0.02f, 6, k % 2 == 1 ? HGold : Palette.Rock);
                for (int s = -1; s <= 1; s += 2) { var p = new Vector3(x, y, 0) + R.Mul(new Vector3(0, s * 0.085f, 0)); Bench(p.x, p.y, ln * 0.95f, rz); }
            }

            /// <summary>The ale stake: a pole out over the door with a green bush on its end (the village's "ale here").</summary>
            public void AleStake(HBody b, int f, float u, float v)
            {
                b.Face(f, out var o, out var ud, out var nn, out _);
                var bas = o + ud * u + new Vector3(0, 0, v);
                var d = (nn * 0.9f + new Vector3(0, 0, 0.45f)).normalized;
                const float ln = StakeLenA;
                Prism(bas, 0.007f, 0.006f, ln, 5, Palette.Bark, R3.Up(d));
                // B86.c: the bush at the tip is CampLife's own piece (green on brew day, browning through the season): HouseSpots.bush
            }

            /// <summary>The town tavern's hanging sign: an iron bracket, a board with a gold tankard painted on both sides.</summary>
            public void HangSign(HBody b, int f, float u, float v)
            {
                b.Face(f, out var o, out var ud, out var nn, out _);
                var bas = o + ud * u + new Vector3(0, 0, v);
                var R = R3.Cols(ud, nn, new Vector3(0, 0, 1));
                Box(bas + nn * 0.06f, new Vector3(0.012f, 0.12f, 0.012f), Palette.Iron, R);
                Box(bas + nn * 0.035f + new Vector3(0, 0, -0.03f), new Vector3(0.008f, 0.008f, 0.06f), Palette.Iron, R * R3.RX(45f));
                var sc = bas + nn * 0.085f + new Vector3(0, 0, -0.05f);
                for (int k = -1; k <= 1; k += 2) Box(sc + nn * (k * 0.025f) + new Vector3(0, 0, 0.03f), new Vector3(0.003f, 0.003f, 0.02f), Palette.Iron, R);
                Box(sc, new Vector3(0.014f, 0.093f, 0.078f), Palette.Timber, R); // (houses.py's lighter board sat hidden inside this one)
                for (int sx = -1; sx <= 1; sx += 2)
                {
                    var c = sc + ud * (sx * 0.008f);
                    Box(c + new Vector3(0, 0, -0.004f), new Vector3(0.004f, 0.03f, 0.038f), HGold, R);
                    Box(c + nn * 0.02f + new Vector3(0, 0, -0.002f), new Vector3(0.004f, 0.01f, 0.022f), HGold, R);
                    Box(c + new Vector3(0, 0, 0.018f), new Vector3(0.004f, 0.034f, 0.008f), Palette.Plaster, R);
                }
            }

            /// <summary>A lantern on a wall bracket: lit at night like the windows.</summary>
            public void Lantern(HBody b, int f, float u, float v)
            {
                b.Face(f, out var o, out var ud, out var nn, out _);
                var bas = o + ud * u + new Vector3(0, 0, v);
                Box(bas + nn * 0.025f, new Vector3(0.008f, 0.008f, 0.008f), Palette.Iron);
                Box(bas + nn * 0.02f, Mathf.Abs(nn.y) > 0.5f ? new Vector3(0.006f, 0.04f, 0.006f) : new Vector3(0.04f, 0.006f, 0.006f), Palette.Iron);
                LampBox(bas + nn * 0.04f + new Vector3(0, 0, -0.03f), new Vector3(0.026f, 0.026f, 0.034f), Palette.Lamp);
                Box(bas + nn * 0.04f + new Vector3(0, 0, -0.01f), new Vector3(0.032f, 0.032f, 0.008f), Palette.Iron);
            }

            /// <summary>A wattle hurdle fence from a to b (ground x, y): stakes and three woven bands.</summary>
            public void Hurdle(Vector2 a, Vector2 b, float h = 0.07f)
            {
                var d = b - a; int n = Mathf.Max(2, (int)(d.magnitude / 0.07f) + 1);
                for (int k = 0; k < n; k++) { var p = a + d * (k / (float)(n - 1)); Prism(new Vector3(p.x, p.y, 0), 0.006f, 0.005f, h + 0.02f, 5, Palette.Bark); }
                float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg;
                for (int r = 0; r < 3; r++)
                    Box(new Vector3((a.x + b.x) / 2f, (a.y + b.y) / 2f, 0.02f + r * h * 0.33f), new Vector3(d.magnitude, 0.008f, 0.016f), r % 2 == 1 ? HWattle : Mix(HWattle, Palette.Bark, 0.4f), R3.Rot(z: ang));
            }

            public void Pot(float x, float y, Color? col = null) => Prism(new Vector3(x, y, 0), 0.02f, 0.026f, 0.035f, 7, col ?? Palette.Terracotta, top: HHole);
        }

        /// <summary>#935 (owner 2026-12-08, the mix: a bit bigger places, a bit smaller people): the doors 15% taller (0.17 → 0.195, 0.18 →
        /// 0.207) and the wattle hut's walls 13% (0.19 → 0.215); HouseSpots and HomeLookFace read the same numbers. The ale stake keeps its 0.13.</summary>
        internal const float WattleWallH = 0.215f, WattleDoorH = 0.195f, FrameDoorH = 0.207f, JettyDoorH = 0.195f, StoneDoorH = 0.195f,
            HallADoorH = 0.207f, InnADoorH = 0.195f, StakeLenA = 0.13f;

        /// <summary>#919: a <see cref="HouseKit.Woodpile"/> turned 90° (its logs along y): half its width across x with three logs and with two.</summary>
        const float Woodpile3Half = 0.051f, Woodpile2Half = 0.034f;

        // ---------------- the six builders (houses.py, family A, style PLAIN) ----------------
        /// <summary>Village, first look: a wattle hut under a hipped thatch with a smoke hole; a woodpile, a hurdle, a pot. No lit window.</summary>
        static void V1Wattle(HouseKit k)
        {
            const float w = 0.44f, d = 0.32f, wh = WattleWallH;
            var b = new HBody(0, 0, w, d);
            k.Box(new Vector3(0, 0, 0.015f), new Vector3(w + 0.02f, d + 0.02f, 0.03f), Palette.Timber);
            k.Wall(new Vector3(0, 0, 0.03f + wh / 2f), new Vector3(w, d, wh), HDaub);
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                k.Box(new Vector3(sx * (w / 2f - 0.004f), sy * (d / 2f - 0.004f), 0.03f + wh / 2f), new Vector3(0.032f, 0.032f, wh + 0.01f), Palette.Bark, R3.Rot(x: k.Uni(-2f, 2f), y: k.Uni(-2f, 2f)));
            // bare wattle where the daub has fallen away
            k.FBox(b, Right, -0.05f, 0.12f, 0.1f, 0.07f, 0.003f, HWattle);
            for (int r = 0; r < 4; r++) k.FBox(b, Right, -0.05f, 0.095f + r * 0.017f, 0.1f, 0.006f, 0.006f, Mix(HWattle, Palette.Bark, 0.5f));
            k.FBox(b, Front, -0.15f, 0.07f, 0.06f, 0.05f, 0.003f, HWattle);
            k.Door(b, Front, 0.08f, 0.1f, WattleDoorH, HouseKit.DoorKind.Hide, 0.03f);
            k.Window(b, Front, -0.1f, 0.15f, 0.05f, 0.045f, HouseKit.Win.Hole);
            k.BackWindow(b, 0.08f, 0.11f, 0.05f, 0.045f, HouseKit.Win.Hole); // owner 2026-12-06: one small window on the back, low enough to show under the eaves
            k.Hip(0, 0, 0.03f + wh, w, d, 0.3f, HThatchOld, oh: 0.06f, t: 0.05f, rim: HThatchDark, ridge: 0.05f, smoke: true);
            // #919: the woodpile and the hurdle stand inside the lot (they stood up to 0.056 u past its sides): pulled in against the wall, the
            // woodpile two logs wide where three don't fit (houses.py's stood 0.09 off the wall, wider than any home lot's room)
            float wx = k.Side(w / 2f + 0.09f, Woodpile3Half, w / 2f + Woodpile3Half - 0.004f);
            if (!float.IsNaN(wx)) k.Woodpile(wx, 0.04f, 90f, 3);
            else if (!float.IsNaN(wx = k.Side(w / 2f + 0.09f, Woodpile2Half, w / 2f + 0.03f))) k.Woodpile(wx, 0.04f, 90f, 2);
            float hx = k.Side(-w / 2f - 0.12f, 0.008f, -w / 2f - 0.03f);
            if (!float.IsNaN(hx)) k.Hurdle(new Vector2(hx, 0.2f), new Vector2(hx, -0.12f));
            k.Pot(0.2f, -d / 2f - 0.05f);
        }

        /// <summary>Village, second look: a lime-washed timber frame under thatch, a stone chimney at the gable, a horn window, a bench, a
        /// lean-to log store.</summary>
        static void V2Frame(HouseKit k)
        {
            const float w = 0.48f, d = 0.34f, z0 = 0.05f, wh = 0.25f, tw = STrim;
            var b = new HBody(0, 0, w, d);
            var lime = Mix(Palette.Plaster, Palette.PlasterWarm, 0.3f);
            k.Box(new Vector3(0, 0, z0 / 2f), new Vector3(w + 0.04f, d + 0.04f, z0), Palette.Stone);
            for (int i = 0; i < 6; i++) k.Box(new Vector3(-w / 2f + 0.03f + i * (w / 5.4f), -d / 2f - 0.02f, 0.02f + 0.01f * (i % 2)), new Vector3(0.05f, 0.012f, 0.03f), i % 2 == 1 ? Palette.RockLight : Palette.RockDark);
            k.Wall(new Vector3(0, 0, z0 + wh / 2f), new Vector3(w, d, wh), lime);
            k.Frame(b, Front, z0, z0 + wh, posts: 4, braces: true, tw: tw); k.Frame(b, Back, z0, z0 + wh, posts: 4, braces: true, tw: tw);
            k.Frame(b, Right, z0, z0 + wh, posts: 3, tw: tw); k.Frame(b, Left, z0, z0 + wh, posts: 3, tw: tw);
            const float rh = 0.27f, ze = z0 + wh;
            k.GableEnds(0, 0, ze, w, d, rh, lime);
            for (int sx = -1; sx <= 1; sx += 2) k.Box(new Vector3(sx * (w / 2f + 0.006f), 0, ze + rh * 0.4f), new Vector3(0.012f, tw, rh * 0.8f), Palette.Timber);
            k.Gable(0, 0, ze, w, d, rh, Palette.Thatch, oh: 0.075f, ohx: 0.05f, t: 0.045f, rim: HThatchDark, sag: SSag, bulge: SBulge, nseg: 3, nx: 4);
            // (houses.py's ridge roll sits inside the lifted thatch, unseen: left out)
            // #919: the chimney stands against the gable inside the lot (it stood up to 0.018 u past it): set into the wall as far as needed
            float cx = k.Side(w / 2f + 0.035f, 0.045f, w / 2f);
            k.ChimneyStone(float.IsNaN(cx) ? w / 2f : cx, 0.03f, 0f, ze + rh + 0.07f);
            k.Window(b, Front, -0.13f, z0 + 0.15f, 0.07f, 0.065f, HouseKit.Win.Horn);
            k.BackWindow(b, 0.1f, z0 + 0.1f, 0.06f, 0.055f, HouseKit.Win.Horn); // owner 2026-12-06
            k.Window(b, Left, 0f, z0 + 0.15f, 0.06f, 0.055f, HouseKit.Win.Hole);
            k.Door(b, Front, 0.1f, 0.1f, FrameDoorH, HouseKit.DoorKind.Plank, 0.02f, Palette.WoodLight, line: true); // fresh planks: the door reads against the dark frame
            k.Bench(-0.12f, -d / 2f - 0.06f, 0.15f);
            // a lean-to log store on the side. #919: it reached 0.027 u past the lot; it is as deep as the lot's room beside the wall allows
            // (houses.py's 0.093 u at most; s scales its depth), the log pile two logs wide when it is shallow
            float s = Mathf.Clamp01((-k.LotL - w / 2f - 0.002f) / 0.0935f);
            if (s > 0.4f)
            {
                k.Box(new Vector3(-w / 2f - 0.06f * s, 0.02f, 0.06f), new Vector3(0.01f, 0.2f, 0.12f), Palette.Timber);
                k.Box(new Vector3(-w / 2f - 0.045f * s, 0.02f, 0.135f), new Vector3(0.1f * s, 0.22f, 0.012f), HThatchOld, R3.Rot(y: -22f));
                float lx = k.Side(-w / 2f - 0.045f, Woodpile3Half, -w / 2f - Woodpile3Half + 0.006f);
                if (!float.IsNaN(lx)) k.Woodpile(lx, 0.02f, 90f, 3);
                else if (!float.IsNaN(lx = k.Side(-w / 2f - 0.045f, Woodpile2Half, -w / 2f - 0.02f))) k.Woodpile(lx, 0.02f, 90f, 2);
            }
        }

        /// <summary>Town, first look: a jettied timber house on a stone footing, a tile roof, a brick chimney, a green painted door under a
        /// hood on a stone step, a flower box.</summary>
        static void T1Jetty(HouseKit k)
        {
            const float w = 0.46f, d = 0.34f, z0 = 0.07f, g = 0.21f, u = 0.2f, jt = 0.035f, tw = STrim;
            var b = new HBody(0, 0, w, d);
            k.Box(new Vector3(0, 0, z0 / 2f), new Vector3(w + 0.03f, d + 0.03f, z0), Palette.Stone);
            k.Wall(new Vector3(0, 0, z0 + g / 2f), new Vector3(w, d, g), Palette.PlasterWarm);
            k.Frame(b, Front, z0, z0 + g, posts: 4, close: 1, rail: false, tw: tw, keep: 0.03f);
            k.Frame(b, Right, z0, z0 + g, posts: 3, tw: tw); k.Frame(b, Left, z0, z0 + g, posts: 3, tw: tw);
            var bu = new HBody(0, -jt / 2f, w, d + jt); const float zu = z0 + g;
            k.Wall(new Vector3(0, -jt / 2f, zu + u / 2f), new Vector3(w, d + jt, u), Palette.Plaster);
            k.Frame(bu, Front, zu, zu + u, posts: 4, braces: true, tw: tw);
            k.Frame(bu, Right, zu, zu + u, posts: 3, rail: false, tw: tw); k.Frame(bu, Left, zu, zu + u, posts: 3, rail: false, tw: tw);
            k.FBox(bu, Front, 0, zu - 0.006f, w + 0.02f, 0.024f, 0.02f, Palette.Timber);
            for (int i = 0; i < 5; i++) k.FBox(b, Front, -w / 2f + 0.03f + i * (w - 0.06f) / 4f, zu - 0.01f, 0.018f, 0.018f, jt, Palette.Timber); // joist ends
            const float rh = 0.25f, ze = zu + u;
            k.GableEnds(0, -jt / 2f, ze, w, d + jt, rh, Palette.Plaster);
            k.Gable(0, -jt / 2f, ze, w, d + jt, rh, Palette.Terracotta, oh: 0.05f, ohx: 0.04f, t: 0.03f, rim: HTerraDark, sag: SSag * 0.6f, nseg: 6, nx: 3, bands: new[] { Palette.Terracotta, HTerraDark });
            // (houses.py's ridge cap sits inside the lifted roof, unseen: left out)
            k.ChimneyBrick(0.12f, 0.07f, ze, ze + rh + 0.08f);
            k.Window(b, Front, -0.12f, z0 + 0.12f, 0.08f, 0.07f, HouseKit.Win.Glazed);
            k.BackWindow(b, -0.1f, z0 + 0.12f, 0.07f, 0.065f, HouseKit.Win.Glazed); // owner 2026-12-06
            k.Window(bu, Front, -0.12f, zu + 0.11f, 0.075f, 0.07f, HouseKit.Win.Glazed, flowers: true);
            k.Window(bu, Front, 0.12f, zu + 0.11f, 0.075f, 0.07f, HouseKit.Win.Glazed);
            k.Window(bu, Left, 0f, zu + 0.11f, 0.06f, 0.06f, HouseKit.Win.Glazed);
            k.Door(b, Front, 0.1f, 0.095f, JettyDoorH, HouseKit.DoorKind.Hood, z0 - 0.01f, HDoorGreen, hoodTop: zu); // (#935: the taller door's hood stays at the jetty beam) // painted: the door must read against the studs
            k.FBox(b, Front, 0.1f, z0 - 0.012f, 0.13f, 0.02f, 0.05f, Palette.RockLight); // the doorstep
            // #919: houses.py's barrel beside the house stood 0.03 u past the lot (no home lot has room beside the footing): then it stands at
            // the front corner, clear of the step
            float bx = k.Side(w / 2f + 0.05f, 0.034f, w / 2f + 0.015f + 0.034f);
            if (!float.IsNaN(bx)) k.Barrel(bx, -d / 2f + 0.03f);
            else k.Barrel(w / 2f - 0.03f, -d / 2f - 0.05f);
        }

        /// <summary>Town, second look: stone and slate, a plastered upper floor, a dormer, two stone chimneys, painted shutters and flower
        /// boxes, a blue door with a fanlight. (houses.py's wall lantern by the door is left out: CampLife hangs the home's lantern there.)</summary>
        static void T2Stone(HouseKit k)
        {
            const float w = 0.5f, d = 0.36f, g = 0.27f, u = 0.2f;
            var b = new HBody(0, 0, w, d);
            k.Wall(new Vector3(0, 0, g / 2f), new Vector3(w, d, g), Palette.Stone);
            for (int sx = -1; sx <= 1; sx += 2)
                for (int i = 0; i < 5; i++)
                    k.Box(new Vector3(sx * (w / 2f - 0.02f + (i % 2 == 1 ? 0.006f : 0f)), -d / 2f + 0.02f - (i % 2 == 0 ? 0.006f : 0f), 0.03f + i * 0.05f),
                        new Vector3(i % 2 == 1 ? 0.05f : 0.04f, i % 2 == 0 ? 0.05f : 0.04f, 0.045f), Palette.RockLight); // quoins
            for (int i = 0; i < 8; i++) k.FBox(b, Front, k.Uni(-w / 2f + 0.06f, w / 2f - 0.06f), k.Uni(0.03f, g - 0.03f), 0.04f, 0.022f, 0.002f, i % 2 == 1 ? Palette.Rock : Palette.RockDark);
            for (int i = 0; i < 5; i++) k.FBox(b, Right, k.Uni(-d / 2f + 0.04f, d / 2f - 0.04f), k.Uni(0.03f, g - 0.03f), 0.04f, 0.022f, 0.002f, i % 2 == 1 ? Palette.Rock : Palette.RockDark);
            k.Box(new Vector3(0, 0, g), new Vector3(w + 0.025f, d + 0.025f, 0.02f), Palette.RockLight);
            const float zu = g + 0.01f;
            k.Wall(new Vector3(0, 0, zu + u / 2f), new Vector3(w, d, u), Mix(Palette.Plaster, Palette.PlasterWarm, 0.15f));
            k.Frame(b, Front, zu, zu + u, posts: 2, rail: false); k.Frame(b, Right, zu, zu + u, posts: 2, rail: false);
            const float rh = 0.31f, ze = zu + u;
            k.GableEnds(0, 0, ze, w, d, rh, Palette.Stone);
            k.Gable(0, 0, ze, w, d, rh, Palette.Slate, oh: 0.045f, ohx: 0.03f, t: 0.028f, rim: HSlateDark, sag: SSag * 0.4f, nseg: 6, nx: 3, bands: new[] { Palette.Slate, HSlateDark });
            // a dormer on the front slope
            float dy = -d / 2f + 0.07f, dz = ze + rh * (1f - Mathf.Abs(dy) / (d / 2f)) + 0.028f + rh * 0.02f / (d / 2f) - 0.01f;
            k.Box(new Vector3(0f, dy + 0.05f, dz + 0.055f), new Vector3(0.12f, 0.12f, 0.11f), Palette.Plaster);
            var db = new HBody(0, dy + 0.05f, 0.12f, 0.12f);
            k.Face(Palette.Plaster, new Vector3(0, dy + 0.05f, dz + 0.11f), new Vector3(-0.06f, dy - 0.01f, dz + 0.11f), new Vector3(0.06f, dy - 0.01f, dz + 0.11f), new Vector3(0, dy - 0.01f, dz + 0.165f));
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var a = new Vector3(0, dy - 0.03f, dz + 0.175f); var c0 = new Vector3(sx * 0.08f, dy - 0.03f, dz + 0.1f); var back = new Vector3(0, 0.13f, 0);
                k.Thick(Palette.Slate, 0.018f, HSlateDark, a, c0, c0 + back, a + back);
            }
            k.Window(db, Front, 0, dz + 0.06f, 0.06f, 0.06f, HouseKit.Win.White);
            for (int sx = -1; sx <= 1; sx += 2) k.ChimneyStone(sx * (w / 2f - 0.04f), 0.04f, ze, ze + rh * 0.55f + 0.1f, 0.07f);
            var acc = Palette.Tunics[6];
            foreach (float uu in new[] { -0.15f, 0.15f }) k.Window(b, Front, uu, 0.15f, 0.075f, 0.075f, HouseKit.Win.White, acc, true);
            foreach (float uu in new[] { -0.15f, 0f, 0.15f }) k.Window(b, Front, uu, zu + 0.11f, 0.06f, 0.065f, HouseKit.Win.White);
            k.Window(b, Right, 0, 0.15f, 0.07f, 0.07f, HouseKit.Win.White, acc);
            k.BackWindow(b, 0.12f, 0.15f, 0.065f, 0.065f, HouseKit.Win.White); // owner 2026-12-06
            k.Door(b, Front, 0f, 0.09f, StoneDoorH, HouseKit.DoorKind.Painted, 0f, Palette.Tunics[1]);
        }

        /// <summary>The village tavern: a long thatched hall with a louvre, a wide open door, horn windows, an ale stake, a bench along
        /// the front wall, barrels at the front corner.</summary>
        static void TavernV(HouseKit k)
        {
            const float w = 0.72f, d = 0.38f, z0 = 0.04f, wh = 0.24f;
            var b = new HBody(0, 0, w, d);
            k.Box(new Vector3(0, 0, z0 / 2f), new Vector3(w + 0.04f, d + 0.04f, z0), Palette.Stone);
            k.Wall(new Vector3(0, 0, z0 + wh / 2f), new Vector3(w, d, wh), HDaub);
            k.Frame(b, Front, z0, z0 + wh, posts: 6, braces: true); k.Frame(b, Right, z0, z0 + wh, posts: 3); k.Frame(b, Left, z0, z0 + wh, posts: 3);
            const float ze = z0 + wh, rh = 0.32f;
            k.Hip(0, 0, ze, w, d, rh, Palette.Thatch, oh: 0.08f, t: 0.05f, rim: HThatchDark, ridge: 0.2f);
            k.ChimneyStone(-0.1f, 0.03f, ze, ze + rh + 0.1f, 0.09f);
            k.Louvre(0.18f, 0f, ze + rh - 0.01f);
            k.Door(b, Front, 0.04f, 0.13f, HallADoorH, HouseKit.DoorKind.Wide, 0.03f);
            foreach (float uu in new[] { -0.25f, 0.27f }) k.Window(b, Front, uu, z0 + 0.14f, 0.07f, 0.06f, HouseKit.Win.Horn);
            k.BackWindow(b, 0.2f, z0 + 0.1f, 0.06f, 0.055f, HouseKit.Win.Horn); // owner 2026-12-06
            k.AleStake(b, Front, 0.04f, ze - 0.02f);
            // #894 Editor pass: the render's trestle table and side barrels stood 0.1 u into the street and past the lot's side (a tavern lot
            // has no room round the hall): a bench along the front wall under the window and the barrels at the front corner, inside the lot,
            // as set C's mead hall does
            k.Bench(-0.2f, -d / 2f - 0.035f, 0.2f);
            k.Barrel(w / 2f - 0.04f, -d / 2f - 0.045f); k.Barrel(w / 2f - 0.105f, -d / 2f - 0.048f); k.Barrel(w / 2f - 0.07f, -d / 2f - 0.046f, 0.07f);
            k.Pot(0.15f, -d / 2f - 0.04f, Palette.Rock);
        }

        /// <summary>The town tavern: stone below, a jettied plastered upper floor with cross-braced timbers, a tile roof, two brick
        /// chimneys, a carriage arch, a hanging sign, lanterns, a bench under the big window and barrels at the front corner.</summary>
        static void TavernT(HouseKit k)
        {
            const float w = 0.64f, d = 0.38f, z0 = 0.06f, g = 0.23f, u = 0.21f, jt = 0.035f;
            var b = new HBody(0, 0, w, d);
            k.Box(new Vector3(0, 0, z0 / 2f), new Vector3(w + 0.03f, d + 0.03f, z0), Palette.Stone);
            k.Wall(new Vector3(0, 0, z0 + g / 2f), new Vector3(w, d, g), Palette.Stone);
            for (int i = 0; i < 9; i++) k.FBox(b, Front, k.Uni(-w / 2f + 0.05f, w / 2f - 0.05f), k.Uni(z0 + 0.03f, z0 + g - 0.03f), 0.04f, 0.022f, 0.002f, i % 2 == 1 ? Palette.RockLight : Palette.RockDark);
            var bu = new HBody(0, -jt / 2f, w, d + jt); const float zu = z0 + g;
            k.Wall(new Vector3(0, -jt / 2f, zu + u / 2f), new Vector3(w, d + jt, u), Palette.PlasterWarm);
            k.Frame(bu, Front, zu, zu + u, posts: 5, cross: true, rail: true); k.Frame(bu, Left, zu, zu + u, posts: 3); k.Frame(bu, Right, zu, zu + u, posts: 3);
            k.FBox(bu, Front, 0, zu - 0.006f, w + 0.02f, 0.024f, 0.02f, Palette.Timber);
            const float ze = zu + u, rh = 0.26f;
            k.GableEnds(0, -jt / 2f, ze, w, d + jt, rh, Palette.PlasterWarm);
            k.Gable(0, -jt / 2f, ze, w, d + jt, rh, Palette.Terracotta, oh: 0.05f, ohx: 0.04f, t: 0.03f, rim: HTerraDark, sag: SSag * 0.6f, nseg: 6, nx: 4, bands: new[] { Palette.Terracotta, HTerraDark });
            k.ChimneyBrick(-0.18f, 0.06f, ze, ze + rh + 0.1f, 0.08f); k.ChimneyBrick(0.2f, 0.06f, ze, ze + rh + 0.06f);
            foreach (float uu in new[] { -0.22f, 0f, 0.22f }) k.Window(bu, Front, uu, zu + 0.11f, 0.075f, 0.07f, HouseKit.Win.Glazed, flowers: uu != 0f);
            k.Window(b, Front, -0.17f, z0 + 0.11f, 0.15f, 0.08f, HouseKit.Win.Glazed);
            k.BackWindow(b, -0.15f, z0 + 0.11f, 0.07f, 0.065f, HouseKit.Win.Glazed); // owner 2026-12-06
            // a carriage arch on the right
            k.FBox(b, Front, 0.2f, z0 + 0.06f, 0.13f, 0.18f, 0.004f, HHole);
            k.FBox(b, Front, 0.2f, z0 + 0.155f, 0.16f, 0.025f, 0.012f, Palette.RockLight);
            k.Door(b, Front, 0.02f, 0.1f, InnADoorH, HouseKit.DoorKind.Hood, z0 - 0.02f, HTavernDoor);
            k.HangSign(bu, Front, -0.06f, zu + 0.03f);
            k.Lantern(b, Front, -0.06f, z0 + 0.17f); k.Lantern(b, Front, 0.1f, z0 + 0.17f);
            // #894 Editor pass: the table stood 0.16 u into the street and the barrels past the lot's side: a bench under the big window and
            // the barrels at the front right corner, inside the lot (set C's inn: a bench under its gallery)
            k.Bench(-0.17f, -d / 2f - 0.035f, 0.2f);
            k.Barrel(w / 2f - 0.03f, -d / 2f - 0.045f); k.Barrel(w / 2f - 0.03f, -d / 2f - 0.045f, 0.07f);
        }
    }
}
