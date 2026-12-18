using System.Collections.Generic;
using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #895 (house looks, decisions 2026-12-04): set C, the northern line: turf hut -> tarred plank longhouse (village), red board
    /// house -> ochre boards over stone (town), the mead hall and the board inn with a gallery. Ported from the #686 Blender
    /// builders (<c>F:/GameDev-media/686-houses/houses.py</c>: c_v1_turf, c_v2_plank, c_t1_boards, c_t2_stoneboards, c_tavern_v,
    /// c_tavern_t and their helpers, style C = PLAIN: 3.5 % colour jitter, no wonk). The builders are written in the script's own
    /// space (x right, y back, the front at -y, z up) and units; <see cref="SetCHouse.U"/> maps that to the lot (Unity: y up, the
    /// front at local -z), scaled evenly to fit the lot. Every face is wound away from its part's centre, so the script's mixed
    /// windings (Cycles drew both sides) come out right.
    /// Rules kept from the port brief: every roof slab is lifted by its thickness plus its slope over 2 cm (<see cref="SetCHouse.Gable"/>);
    /// boards and trims are cut round the doors and windows, which are drawn first; windows are dark glass (or a dark shutter
    /// hole) by day and lamps at night (<see cref="MeshBuilder.lamp"/>, the night level of <see cref="NightLamps"/>), like the
    /// shared house builder's.
    /// </summary>
    public static partial class Pieces
    {
        static partial void BuildHouseSetC(MeshBuilder mb, Era era, int look, bool tavern, float w, float d, int seed, ref bool built)
        {
            if (era != Era.Village && era != Era.Town) return;
            var c = new SetCHouse(mb, seed, Phase(seed));
            bool town = era == Era.Town;
            if (tavern) { if (town) c.Inn(w, d); else c.MeadHall(w, d); }
            else if (town) { if (look == 0) c.Boards(w, d); else c.StoneBoards(w, d); }
            else if (look == 0) c.Turf(w, d);
            else c.Plank(w, d);
            c.Done();
            built = true;
        }

        /// <summary>#894/#895: a set C home's door and front window in the lot (for CampLife's door, lantern and mended things: the
        /// numbers of <see cref="SetCHouse.Turf"/>, <see cref="SetCHouse.Plank"/>, <see cref="SetCHouse.Boards"/> and
        /// <see cref="SetCHouse.StoneBoards"/>; keep them in step). The turf hut has no window: its "window" is the turf beside the door.</summary>
        static bool SetCFace(Era era, int look, float lw, float ld, out HomeFace f)
        {
            f = default;
            if (era != Era.Village && era != Era.Town) return false;
            float W0, D, padL, padR, front, back, minFrac = 0.75f, bodyD, du, dz0, dh, wu, wv, wh;
            if (era == Era.Village && look == 0) { W0 = 0.6f; D = 0.3f; padL = padR = 0.03f; front = 0.11f; back = 0.05f; bodyD = D + 0.048f; du = -0.12f; dz0 = 0f; dh = 0.15f; wu = 0.12f; wv = 0.08f; wh = 0.04f; }
            else if (era == Era.Village) { W0 = 0.56f; D = 0.32f; padL = padR = 0.035f; front = 0.085f; back = 0.05f; bodyD = D; du = 0.06f; dz0 = 0.02f; dh = SetCHouse.DoorH; wu = -0.15f; wv = 0.17f; wh = 0.045f; }
            else if (look == 0) { W0 = 0.46f; D = 0.34f; padL = padR = 0.055f; front = 0.09f; back = 0.05f; bodyD = D; du = 0.1f; dz0 = 0.05f; dh = SetCHouse.DoorH; wu = -0.12f; wv = 0.17f; wh = 0.075f; }
            else { W0 = 0.5f; D = 0.36f; padL = padR = 0.03f; front = 0.07f; back = 0.045f; minFrac = 0.85f; bodyD = D; du = 0f; dz0 = 0f; dh = SetCHouse.DoorH; wu = 0f; wv = 0.14f; wh = 0.075f; }
            float W = SetCHouse.FitOf(lw, ld, W0, D, padL, padR, front, back, out float k, out float cx, out float cy, minFrac), fx = W / W0;
            if (era == Era.Town && look != 0) wu = -Mathf.Min(0.15f, W / 2f - 0.1f); // StoneBoards' left window
            else wu *= fx;
            du *= fx;
            f.frontZ = (-bodyD / 2f - cy) * k;
            f.hw = W * k;
            f.doorX = (du - cx) * k; f.doorY = (dz0 + dh / 2f) * k; f.doorTop = (dz0 + dh) * k;
            f.windowX = (wu - cx) * k; f.windowY = wv * k; f.windowH = wh * k;
            f.windowFlowers = era == Era.Town && look != 0; // StoneBoards' ground windows have their flower boxes
            return true;
        }

        /// <summary>#895: one set C building, drawn in the Blender script's space and units.</summary>
        sealed class SetCHouse
        {
            /// <summary>The largest scale a set C house is drawn at (1 = the renders' size). The lots are smaller than the
            /// designs (a home lot is about 0.41 x 0.46 u, the turf hut 0.64 long with its eaves): a long house is drawn at
            /// most at this scale and shortened (never below <c>ShortenMin</c> of its length) to fit the lot's width.</summary>
            public const float KCap = 0.85f;

            // ---- #935 (owner 2026-12-08, the mix: a bit bigger places, a bit smaller people; numbers in the script's space)
            /// <summary>The doors 15% taller (0.17 → 0.195; the turf hut's hide door stays: its roof is the limit there).</summary>
            public const float DoorH = 0.195f;
            /// <summary>The mead hall's porch: the posts' height (their middle), the roof's edge (out from the wall, its top) and its wall end (its
            /// top), its half width and thickness; the hall's eave is cut back over the porch (<see cref="PorchNotch"/> either side of the door).</summary>
            public const float PorchPostZ = 0.11f, PorchPostH = 0.28f, PorchEdgeOut = 0.13f, PorchEdgeZ = 0.25f, PorchWallZ = 0.31f, PorchWallOut = -0.01f,
                PorchHalf = 0.14f, PorchT = 0.02f, PorchNotch = 0.145f;
            /// <summary>The porch roof's underside <paramref name="o"/> out from the front wall (script units).</summary>
            public static float PorchUnderAt(float o) => Mathf.Lerp(PorchWallZ, PorchEdgeZ, Mathf.Clamp01((o - PorchWallOut) / (PorchEdgeOut - PorchWallOut))) - PorchT;
            /// <summary>The ale stake 20% longer (0.13 → 0.155): its bush hangs further out and higher.</summary>
            public const float StakeLen = 0.155f;
            /// <summary>The inn: the upper storey 14% taller (0.21 → 0.24), the gallery 40% deeper (0.1 → 0.14, its rail out with it), its door
            /// 33% taller (0.15 → 0.2: it fills the taller storey).</summary>
            public const float InnUpper = 0.24f, GalleryDeep = 0.14f, GalleryDoorH = 0.2f;
            const float ShortenMin = 0.75f, Jit = 0.035f; // Jit: STYLE['C'] = PLAIN

            const int Front = 0, Back = 1, Right = 2, Left = 3;

            // ---- colours: the script's derived palette (all mixes of Palette colours) ----
            static Color Mix(Color a, Color b, float t) => Color.Lerp(a, b, t);
            static Color Hex(int rgb) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
            static readonly Color Gold = Hex(0xF0C75E);
            static readonly Color Hole = Mix(Palette.Door, Palette.Iron, 0.6f);
            static readonly Color Shingle = Mix(Palette.WoodLight, Palette.Rock, 0.45f);
            static readonly Color ShingleDark = Mix(Shingle, Palette.Bark, 0.3f);
            static readonly Color Tar = Mix(Palette.Timber, Palette.Iron, 0.45f);
            /// <summary>The town board house's red. The script's was Terracotta 35 % toward Ember; kept moderate (20 %) so a mixed
            /// town doesn't read Scandinavian (#895). The one value to tune on the shots.</summary>
            static readonly Color FaluRed = Mix(Palette.Terracotta, Palette.Ember, 0.2f);
            static readonly Color Ochre = Mix(Palette.Thatch, Palette.PlasterWarm, 0.35f);
            /// <summary>Day glass: #896's dark glass; lit with the window glow at night (<see cref="Lit"/>).</summary>
            static readonly Color Glass = Palette.WindowGlass;
            static readonly Color TerraDark = Mix(Palette.Terracotta, Palette.Bark, 0.22f);
            static readonly Color SlateDark = Mix(Palette.Slate, Palette.Iron, 0.3f);
            static readonly Color Brick = Mix(Palette.Terracotta, Palette.Bark, 0.3f);
            static Color Dark(Color c) => new(c.r * 0.7f, c.g * 0.7f, c.b * 0.7f, 1f);

            readonly MeshBuilder mb;
            readonly System.Random rng;
            readonly float p0, p1; // lamp phases: ground floor, upper floor (Pieces.House: +0.17 a storey)
            float k = 1f, cx, cy;

            public SetCHouse(MeshBuilder mb, int seed, float phase)
            {
                this.mb = mb;
                rng = new System.Random(seed * 7919 + 895);
                p0 = phase; p1 = Mathf.Repeat(phase + 0.17f, 1f);
            }

            public void Done() { mb.lamp = -1f; mb.emission = 0f; }

            /// <summary>#896's window mechanism for every opening (glass, a shutter hole, an open doorway, the door line, the smoke hole
            /// and vents): <paramref name="draw"/>'s faces show their own colour by day and light with the window glow
            /// (<see cref="Palette.WindowLit"/>) at night, at <paramref name="phase"/> (<see cref="MeshBuilder.DayDark"/>).</summary>
            void Lit(float phase, System.Action draw)
            {
                mb.lamp = Mathf.Repeat(phase, 1f); mb.emission = MeshBuilder.DayDark;
                draw();
                mb.lamp = -1f; mb.emission = 0f;
            }

            /// <summary>#896's warm line under a village door at night (the hearth inside), <see cref="Pieces.DoorLineH"/> tall so it reads
            /// at the default phone zoom; by day the dark gap under the door.</summary>
            void DoorLine(Body b, int f, float u, float w, float z0) =>
                Lit(p0 + 0.09f, () => FBox(b, f, u, z0 + Pieces.DoorLineH / 2f, w * 0.85f, Pieces.DoorLineH, 0.012f, Palette.ShutterHole));

            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);

            /// <summary>Script space (x right, y back, z up) to the lot's local space (x right, y up, z back), fitted.</summary>
            Vector3 U(Vector3 p) => new((p.x - cx) * k, p.z * k, (p.y - cy) * k);

            /// <summary>
            /// Picks the scale and the body length for a lot of <paramref name="w"/> x <paramref name="d"/>: the drawing spans
            /// [-W/2 - padL, W/2 + padR] across and [-D/2 - front, D/2 + back] in depth (eaves and props included), centred on the lot.
            /// Returns W, the body length to build with.
            /// </summary>
            float Fit(float w, float d, float W0, float D, float padL, float padR, float front, float back, float minFrac = ShortenMin)
            {
                if (Raw) { k = 1f; cx = cy = 0f; return W0; }
                return FitOf(w, d, W0, D, padL, padR, front, back, out k, out cx, out cy, minFrac);
            }

            /// <summary>#925: draw at the script's own size and place (no fit to a lot): a trade building fits the home and its trade props
            /// together (<c>mb.M</c> carries that fit).</summary>
            public bool Raw;

            /// <summary><see cref="Fit"/> without a house: the scale <paramref name="k"/>, the script-space centre and the body length W.</summary>
            public static float FitOf(float w, float d, float W0, float D, float padL, float padR, float front, float back, out float k, out float cx, out float cy, float minFrac = ShortenMin)
            {
                if (w <= 0f) w = W0 + padL + padR;
                if (d <= 0f) d = D + front + back;
                float Wmin = W0 * minFrac;
                k = Mathf.Min(KCap, d / (D + front + back), w / (Wmin + padL + padR));
                float W = Mathf.Clamp(w / k - padL - padR, Wmin, W0);
                cx = (padR - padL) / 2f; cy = (back - front) / 2f;
                return W;
            }

            // ---------------- faces ----------------
            /// <summary>A flat polygon (script space), wound so it faces away from <paramref name="inside"/>; one colour jitter for the
            /// whole face (the script's per-face jitter).</summary>
            void Face(Vector3[] pts, Color col, Vector3 inside)
            {
                int n = pts.Length;
                if (n < 3) return;
                var u = new Vector3[n];
                Vector3 cen = Vector3.zero, nrm = Vector3.zero;
                for (int i = 0; i < n; i++) { u[i] = U(pts[i]); cen += u[i]; }
                cen /= n;
                for (int i = 0; i < n; i++) nrm += Vector3.Cross(u[i], u[(i + 1) % n]); // Newell: the same sense as Cross(b - a, c - a)
                bool flip = Vector3.Dot(nrm, cen - U(inside)) < 0f;
                float j = 1f + R(-Jit, Jit);
                var c = new Color(Mathf.Min(1f, col.r * j), Mathf.Min(1f, col.g * j), Mathf.Min(1f, col.b * j), 1f);
                for (int i = 1; i < n - 1; i++)
                {
                    if (flip) mb.TriC(u[0], u[i + 1], u[i], c, c, c);
                    else mb.TriC(u[0], u[i], u[i + 1], c, c, c);
                }
            }

            void Face(Color col, Vector3 inside, params Vector3[] pts) => Face(pts, col, inside);

            // ---------------- rotations (script space, right-handed, degrees) ----------------
            static Matrix4x4 Rx(float deg) { float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); var m = Matrix4x4.identity; m.m11 = c; m.m12 = -s; m.m21 = s; m.m22 = c; return m; }
            static Matrix4x4 Ry(float deg) { float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); var m = Matrix4x4.identity; m.m00 = c; m.m02 = s; m.m20 = -s; m.m22 = c; return m; }
            static Matrix4x4 Rz(float deg) { float a = deg * Mathf.Deg2Rad, c = Mathf.Cos(a), s = Mathf.Sin(a); var m = Matrix4x4.identity; m.m00 = c; m.m01 = -s; m.m10 = s; m.m11 = c; return m; }
            /// <summary>The script's rotm: Rz @ Ry @ Rx.</summary>
            static Matrix4x4 Rot(float x = 0f, float y = 0f, float z = 0f) => Rz(z) * Ry(y) * Rx(x);
            static Matrix4x4 Cols(Vector3 a, Vector3 b, Vector3 c)
            {
                var m = Matrix4x4.identity;
                m.SetColumn(0, new Vector4(a.x, a.y, a.z, 0f)); m.SetColumn(1, new Vector4(b.x, b.y, b.z, 0f)); m.SetColumn(2, new Vector4(c.x, c.y, c.z, 0f));
                return m;
            }
            /// <summary>The rotation taking +z to <paramref name="d"/> (the script's Matrix.Rotation(z.angle(d), 3, z.cross(d))).</summary>
            static Matrix4x4 FromZ(Vector3 d)
            {
                d.Normalize();
                var axis = Vector3.Cross(Vector3.forward, d); // Unity's forward is (0, 0, 1): the script's z here
                float s = axis.magnitude, c = d.z;
                if (s < 1e-6f) return c > 0f ? Matrix4x4.identity : Rx(180f);
                axis /= s;
                float t = 1f - c, x = axis.x, y = axis.y, z = axis.z;
                var m = Matrix4x4.identity;
                m.m00 = c + x * x * t; m.m01 = x * y * t - z * s; m.m02 = x * z * t + y * s;
                m.m10 = y * x * t + z * s; m.m11 = c + y * y * t; m.m12 = y * z * t - x * s;
                m.m20 = z * x * t - y * s; m.m21 = z * y * t + x * s; m.m22 = c + z * z * t;
                return m;
            }

            // ---------------- primitives (the script's MB) ----------------
            void Box(Vector3 c, Vector3 size, Color col, Matrix4x4? rot = null, float taper = 1f, Color? top = null)
            {
                var m = rot ?? Matrix4x4.identity;
                var h = size * 0.5f;
                Vector3 P(float x, float y, float z, float t) => c + m.MultiplyVector(new Vector3(x * h.x * t, y * h.y * t, z * h.z));
                var b = new[] { P(-1, -1, -1, 1f), P(1, -1, -1, 1f), P(1, 1, -1, 1f), P(-1, 1, -1, 1f) };
                var t4 = new[] { P(-1, -1, 1, taper), P(1, -1, 1, taper), P(1, 1, 1, taper), P(-1, 1, 1, taper) };
                Face(t4, top ?? col, c);
                for (int i = 0; i < 4; i++) { int j = (i + 1) % 4; Face(col, c, b[i], b[j], t4[j], t4[i]); }
            }

            void Prism(Vector3 bs, float rb, float rt, float h, int n, Color col, Matrix4x4? rot = null, bool cap = true, Color? top = null, bool bottom = false)
            {
                var m = rot ?? Matrix4x4.identity;
                Vector3 Ring(float r, float z, int i) { float a = 2f * Mathf.PI * i / n; return bs + m.MultiplyVector(new Vector3(Mathf.Cos(a) * r, Mathf.Sin(a) * r, z)); }
                var inside = bs + m.MultiplyVector(new Vector3(0f, 0f, h * 0.4f));
                var apex = bs + m.MultiplyVector(new Vector3(0f, 0f, h));
                var T = new Vector3[n]; var B = new Vector3[n];
                for (int i = 0; i < n; i++) { B[i] = Ring(rb, 0f, i); T[i] = Ring(rt, h, i); }
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    if (rt > 1e-5f) Face(col, inside, B[i], B[j], T[j], T[i]);
                    else Face(col, inside, B[i], B[j], apex);
                }
                if (cap && rt > 1e-5f) Face(T, top ?? col, inside);
                if (bottom) Face(B, col, inside);
            }

            void Ball(Vector3 c, float r, Color col, Vector3 sc, int seg = 6, int rings = 4)
            {
                Vector3 Pt(int i, int kk)
                {
                    float th = Mathf.PI * i / rings, ph = 2f * Mathf.PI * kk / seg;
                    return c + new Vector3(Mathf.Sin(th) * Mathf.Cos(ph) * r * sc.x, Mathf.Sin(th) * Mathf.Sin(ph) * r * sc.y, Mathf.Cos(th) * r * sc.z);
                }
                for (int i = 0; i < rings; i++)
                    for (int kk = 0; kk < seg; kk++)
                    {
                        Vector3 a = Pt(i, kk), b = Pt(i, kk + 1), cc = Pt(i + 1, kk + 1), dd = Pt(i + 1, kk);
                        if (i == 0) Face(col, c, a, cc, dd);
                        else if (i == rings - 1) Face(col, c, a, b, cc);
                        else Face(col, c, a, b, cc, dd);
                    }
            }

            /// <summary>A flat polygon with a thickness below it (the script's thick).</summary>
            void Thick(Vector3[] poly, float t, Color col, Color? rim = null)
            {
                var dn = new Vector3(0f, 0f, -t);
                var cen = Vector3.zero; foreach (var p in poly) cen += p; cen /= poly.Length;
                var mid = cen + dn * 0.5f;
                Face(poly, col, mid);
                var low = new Vector3[poly.Length];
                for (int i = 0; i < poly.Length; i++) low[i] = poly[i] + dn;
                Face(low, Dark(col), cen);
                for (int i = 0; i < poly.Length; i++) { var a = poly[i]; var b = poly[(i + 1) % poly.Length]; Face(rim ?? col, mid, a, b, b + dn, a + dn); }
            }

            /// <summary>A grid sheet with a thickness below it (the script's slab): rows of <paramref name="bands"/> colours.</summary>
            void Slab(Vector3[][] G, float t, Color col, Color? rim, Color[] bands)
            {
                int n = G.Length, m = G[0].Length;
                var dn = new Vector3(0f, 0f, -t);
                var gc = Vector3.zero;
                for (int i = 0; i < n; i++) for (int j = 0; j < m; j++) gc += G[i][j];
                gc /= n * m;
                var mid = gc + dn * 0.5f;
                for (int i = 0; i < n - 1; i++)
                {
                    var c = bands != null ? bands[i % bands.Length] : col;
                    for (int j = 0; j < m - 1; j++)
                    {
                        Vector3 a = G[i][j], b = G[i][j + 1], e = G[i + 1][j + 1], f = G[i + 1][j];
                        var qc = (a + b + e + f) * 0.25f;
                        Face(c, qc + dn * 0.5f, a, b, e, f);
                        Face(Dark(c), qc, a + dn, b + dn, e + dn, f + dn);
                    }
                }
                var per = new List<Vector3>();
                for (int j = 0; j < m; j++) per.Add(G[0][j]);
                for (int i = 1; i < n; i++) per.Add(G[i][m - 1]);
                for (int j = m - 2; j >= 0; j--) per.Add(G[n - 1][j]);
                for (int i = n - 2; i > 0; i--) per.Add(G[i][0]);
                for (int q = 0; q < per.Count; q++) { var a = per[q]; var b = per[(q + 1) % per.Count]; Face(rim ?? col, mid, a, b, b + dn, a + dn); }
            }

            // ---------------- roofs ----------------
            /// <summary>
            /// A gable roof along x over walls whose top is at <paramref name="z0"/>. Rule 1 (tooling.md 2026-12-04): the slab is
            /// lifted by its thickness plus its slope over 2 cm, so its underside rests on the wall plate and no plate, lintel or
            /// post standing proud of the wall pokes through the roof.
            /// </summary>
            public void Gable(float gx, float gy, float z0, float w, float d, float h, Color col, float oh = 0.06f, float ohx = -1f, float t = 0.03f,
                Color? rim = null, float sag = 0f, float bulge = 0f, int nseg = 1, int nx = 1, Color[] bands = null, float upends = 0f)
            {
                if (ohx < 0f) ohx = oh;
                float hd = d / 2f;
                Roofed(new GableRoof(gx, gy, z0, w, ohx, d, h, oh, t, sag, bulge, nseg, nx, upends));
                z0 += t + h * 0.02f / hd;
                float ez = z0 - h * oh / hd;
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    var G = new Vector3[nseg + 1][];
                    for (int i = 0; i <= nseg; i++)
                    {
                        float u = i / (float)nseg, y = gy + sd * (hd + oh) * (1f - u), z = ez + (z0 + h - ez) * u + bulge * Mathf.Sin(Mathf.PI * u);
                        G[i] = new Vector3[nx + 1];
                        for (int j = 0; j <= nx; j++)
                        {
                            float fj = j / (float)nx, e = 2f * fj - 1f;
                            G[i][j] = new Vector3(gx - (w / 2f + ohx) + (w + 2f * ohx) * fj, y, z - sag * Mathf.Sin(Mathf.PI * fj) * u + upends * e * e * (0.3f + 0.7f * u));
                        }
                    }
                    Slab(G, t, col, rim, bands);
                }
            }

            /// <summary>The top of a <see cref="Gable"/>'s ridge (its middle, no bulge).</summary>
            static float RidgeTop(float z0, float d, float h, float t) => z0 + t + h * 0.02f / (d / 2f) + h;

            // feedback#139: gable ends wait for their roof (every builder draws them first) and follow its underside
            readonly List<GableRoof> roofs = new();
            readonly List<(float gx, float gy, float z0, float d, float h, System.Action<GableRoof> draw)> ends = new();

            void Roofed(GableRoof r)
            {
                roofs.Add(r);
                for (int i = ends.Count - 1; i >= 0; i--)
                    if (r.Fits(ends[i].gx, ends[i].gy, ends[i].z0, ends[i].d, ends[i].h)) { var e = ends[i]; ends.RemoveAt(i); GableRoof.Waiting--; e.draw(r); }
            }

            /// <summary>The two gable walls under a <see cref="Gable"/> with the same middle, wall top, depth and height, drawn up to its
            /// underside (feedback#139) once that roof is drawn (before or after this call).</summary>
            void GableEnds(float gx, float gy, float z0, float w, float d, float h, Color col)
            {
                void Draw(GableRoof r)
                {
                    var inside = new Vector3(gx, gy, z0 + h / 3f);
                    for (int sx = -1; sx <= 1; sx += 2)
                    {
                        float x = gx + sx * w / 2f;
                        var o = r.Outline(x);
                        var p = new Vector3[o.Count];
                        for (int i = 0; i < o.Count; i++) p[i] = new Vector3(x, o[i].x, o[i].y);
                        Face(p, col, inside);
                    }
                }
                foreach (var r in roofs) if (r.Fits(gx, gy, z0, d, h)) { Draw(r); return; }
                ends.Add((gx, gy, z0, d, h, Draw)); GableRoof.Waiting++;
            }

            // ---------------- walls, openings, trims ----------------
            /// <summary>A wall block's four faces; remembers its openings (u from, u to, z from, z to per face) so boards and
            /// trims leave them clear (rule 2).</summary>
            sealed class Body
            {
                public readonly float cx, cy, w, d;
                public readonly List<Vector4>[] gaps = { new(), new(), new(), new() };
                public Body(float cx, float cy, float w, float d) { this.cx = cx; this.cy = cy; this.w = w; this.d = d; }
                public void Gap(int f, float u, float w, float zlo, float zhi) => gaps[f].Add(new Vector4(u - w / 2f, u + w / 2f, zlo, zhi));
                public bool Hits(int f, float ulo, float uhi, float zlo, float zhi)
                {
                    foreach (var g in gaps[f]) if (uhi > g.x && ulo < g.y && zhi > g.z && zlo < g.w) return true;
                    return false;
                }
                /// <summary>A face's origin (its middle on the ground), along-vector, outward normal and length.</summary>
                public void Face(int f, out Vector3 o, out Vector3 ud, out Vector3 nn, out float L)
                {
                    switch (f)
                    {
                        case Front: o = new Vector3(cx, cy - d / 2f, 0f); ud = new Vector3(1, 0, 0); nn = new Vector3(0, -1, 0); L = w; return;
                        case Back: o = new Vector3(cx, cy + d / 2f, 0f); ud = new Vector3(-1, 0, 0); nn = new Vector3(0, 1, 0); L = w; return;
                        case Right: o = new Vector3(cx + w / 2f, cy, 0f); ud = new Vector3(0, 1, 0); nn = new Vector3(1, 0, 0); L = d; return;
                        default: o = new Vector3(cx - w / 2f, cy, 0f); ud = new Vector3(0, -1, 0); nn = new Vector3(-1, 0, 0); L = d; return;
                    }
                }
            }

            /// <summary>A box on a wall face: u along it, v up, <paramref name="depth"/> out of it (the script's fbox).</summary>
            void FBox(Body b, int f, float u, float v, float su, float sv, float depth, Color col, float ang = 0f, float outward = 0f, float taper = 1f)
            {
                b.Face(f, out var o, out var ud, out var nn, out _);
                var c = o + ud * u + nn * (outward + depth / 2f) + new Vector3(0f, 0f, v);
                Box(c, new Vector3(su, depth, sv), col, Cols(ud, nn, Vector3.forward) * Ry(ang), taper);
            }

            /// <summary>The rectangle (u from, u to, z from, z to) minus the face's openings: the pieces left.</summary>
            static List<Vector4> Cut(Vector4 r, List<Vector4> gaps)
            {
                var parts = new List<Vector4> { r };
                foreach (var g in gaps)
                {
                    var next = new List<Vector4>();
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
                return parts;
            }

            /// <summary>A wall face's rectangle in boxes, cut round its openings.</summary>
            void CutBox(Body b, int f, Vector4 r, float depth, Color col, float outward = 0f)
            {
                foreach (var p in Cut(r, b.gaps[f]))
                    if (p.y - p.x > 0.004f && p.w - p.z > 0.006f)
                        FBox(b, f, (p.x + p.y) / 2f, (p.z + p.w) / 2f, p.y - p.x, p.w - p.z, depth, col, outward: outward);
            }

            /// <summary>Upright boards over a wall face, cut round its doors and windows (draw the openings first).</summary>
            void PlankWall(Body b, int f, float z0, float z1, Color[] cols, float step = 0.035f)
            {
                b.Face(f, out _, out _, out _, out float L);
                int n = (int)(L / step);
                for (int i = 0; i < n; i++)
                {
                    float u = -L / 2f + step * (i + 0.5f), hw = step * 0.45f;
                    CutBox(b, f, new Vector4(u - hw, u + hw, z0, z1), 0.006f, cols[i % cols.Length]);
                }
            }

            /// <summary>A horizontal trim across a whole face, cut at its openings.</summary>
            void TrimH(Body b, int f, float z, float thick, float depth, Color col)
            {
                b.Face(f, out _, out _, out _, out float L);
                CutBox(b, f, new Vector4(-L / 2f, L / 2f, z - thick / 2f, z + thick / 2f), depth, col);
            }

            /// <summary>A window. Kinds: "hole" (a dark shutter hole, a shutter swung open beside it) and "white" (dark glass in a
            /// white frame with glazing bars and a sill; painted shutters with <paramref name="accent"/>, a flower box with
            /// <paramref name="flowers"/>). The glass or the hole is a lamp: dark by day, lit at night.</summary>
            void Window(Body b, int f, float u, float v, float w, float h, string kind, float phase, Color? accent = null, bool flowers = false)
            {
                var T = Palette.Timber;
                // shutters that would cover a door (drawn first) are left off (rule 2)
                bool[] shut = { true, true };
                if (accent.HasValue)
                    for (int s = 0; s < 2; s++)
                    {
                        float su = u + (s * 2 - 1) * (w * 0.5f + w * 0.3f + 0.008f), hw = w * 0.275f;
                        shut[s] = !b.Hits(f, su - hw, su + hw, v - h / 2f, v + h / 2f);
                    }
                b.Gap(f, u, w + 0.03f, v - h / 2f - 0.012f, v + h / 2f + 0.014f);
                Lit(phase, () => FBox(b, f, u, v, w, h, 0.004f, kind == "hole" ? Palette.ShutterHole : Glass));
                if (kind == "hole")
                {
                    FBox(b, f, u, v + h / 2f + 0.008f, w + 0.03f, 0.016f, 0.012f, T);
                    FBox(b, f, u - w * 0.8f, v, w * 0.55f, h, 0.008f, Palette.WoodLight, outward: 0.006f);
                    return;
                }
                var fr = Palette.Plaster;
                for (int s = -1; s <= 1; s += 2) FBox(b, f, u + s * w / 2f, v, 0.012f, h + 0.012f, 0.011f, fr);
                FBox(b, f, u, v + h / 2f, w + 0.02f, 0.013f, 0.011f, fr);
                FBox(b, f, u, v, 0.006f, h, 0.008f, fr); FBox(b, f, u, v, w, 0.006f, 0.008f, fr);
                FBox(b, f, u, v - h / 2f - 0.006f, w + 0.03f, 0.012f, 0.02f, fr);
                if (accent.HasValue)
                    for (int s = 0; s < 2; s++)
                        if (shut[s]) FBox(b, f, u + (s * 2 - 1) * (w * 0.5f + w * 0.3f + 0.008f), v, w * 0.55f, h, 0.008f, accent.Value, outward: 0.004f);
                if (flowers)
                {
                    FBox(b, f, u, v - h / 2f - 0.022f, w + 0.02f, 0.024f, 0.03f, Palette.WoodLight);
                    for (int i = 0; i < 4; i++) FBox(b, f, u - w / 2f + 0.008f + i * (w - 0.016f) / 3f, v - h / 2f - 0.004f, 0.016f, 0.016f, 0.02f, Palette.Flowers[i % 4], outward: 0.006f);
                }
            }

            /// <summary>Owner 2026-12-06: the one small window on a house's back wall (every look; the back faces away from the door), in
            /// the look's own style at about 20-40 triangles: "hole" (a shutter hole under a lintel, a shutter swung open beside it) or
            /// "white" (dark glass in a white surround, one glazing bar, a sill). Dark by day, lit at night (#896), like the fronts.
            /// Draw it before the back's boards (rule 2).</summary>
            /// <summary>B86 g.0 (owner 2026-12-04, Q1 ★): the inn's middle upper window as a glazed door onto the gallery: its white frame runs
            /// down to the gallery floor (<paramref name="z0"/>), a kick panel under the glass, one glazing bar; dark glass by day, lit at night
            /// like the windows (#896). People go in at the street door and step out here (the stair inside, implied); CampLife darkens the
            /// opening while it stands open (<see cref="HouseSpots.galleryDoorX"/>).</summary>
            void GalleryDoor(Body b, float u, float z0, float w, float h, float phase)
            {
                b.Gap(Front, u, w + 0.03f, z0, z0 + h + 0.014f);
                Lit(phase, () => FBox(b, Front, u, z0 + h / 2f, w, h, 0.004f, Glass));
                var fr = Palette.Plaster;
                for (int s = -1; s <= 1; s += 2) FBox(b, Front, u + s * w / 2f, z0 + h / 2f, 0.012f, h + 0.012f, 0.011f, fr);
                FBox(b, Front, u, z0 + h, w + 0.02f, 0.013f, 0.011f, fr);
                FBox(b, Front, u, z0 + h * 0.22f, w, h * 0.44f, 0.009f, fr); // the kick panel (no glass below the hands)
                FBox(b, Front, u, z0 + h * 0.72f, 0.006f, h * 0.56f, 0.008f, fr); // the glazing bars
                FBox(b, Front, u, z0 + h * 0.72f, w, 0.006f, 0.008f, fr);
            }

            void BackWindow(Body b, float u, float v, float w, float h, string kind, float phase, float outward = 0f, bool shutter = true)
            {
                b.Gap(Back, u, w + 0.03f, v - h / 2f - 0.012f, v + h / 2f + 0.014f);
                if (kind == "hole")
                {
                    Lit(phase, () => FBox(b, Back, u, v, w, h, 0.004f, Palette.ShutterHole, outward: outward));
                    FBox(b, Back, u, v + h / 2f + 0.008f, w + 0.03f, 0.016f, 0.012f, Palette.Timber, outward: outward);
                    if (shutter) FBox(b, Back, u - w * 0.8f, v, w * 0.55f, h, 0.008f, Palette.WoodLight, outward: outward + 0.006f);
                    return;
                }
                var fr = Palette.Plaster;
                FBox(b, Back, u, v, w + 0.024f, h + 0.024f, 0.006f, fr, outward: outward);
                Lit(phase, () => FBox(b, Back, u, v, w, h, 0.004f, Glass, outward: outward + 0.006f));
                FBox(b, Back, u, v, 0.006f, h, 0.004f, fr, outward: outward + 0.01f);
                FBox(b, Back, u, v - h / 2f - 0.015f, w + 0.03f, 0.01f, 0.018f, fr, outward: outward);
            }

            /// <summary>A small vent high in each gable end under a little board hood, always dark. Owner 2026-12-11 (feedback#141): the
            /// night glint it had (2026-12-06) read as a light floating on the roof; only real windows light up.</summary>
            void GableVents(float W, float D, float ze, float rh, float outward)
            {
                var gb = new Body(0f, 0f, W, D);
                float v = ze + rh * 0.42f;
                foreach (int f in new[] { Right, Left })
                {
                    FBox(gb, f, 0f, v, 0.045f, 0.03f, 0.004f, Palette.ShutterHole, outward: outward);
                    FBox(gb, f, 0f, v + 0.022f, 0.065f, 0.012f, 0.012f, Palette.Timber, outward: outward);
                }
            }

            /// <summary>A door. Kinds: "hide" (a hide flap over a dark hole), "wide" (an open double door, leaves swung back),
            /// "plank", "hood" (plank under a tiled hood), "painted" (a painted door, stone frame, a fanlight and a step). Dark
            /// holes and the fanlight are lamps: a warm glow at the door at night.</summary>
            void Door(Body b, int f, float u, float w, float h, string kind, float z0 = 0f, Color? accent = null, bool line = false)
            {
                var T = Palette.Timber;
                b.Gap(f, u, w + 0.045f, -1f, z0 + h + 0.025f);
                if (kind == "hide")
                {
                    Lit(p0, () => FBox(b, f, u, z0 + h / 2f, w, h, 0.004f, Palette.ShutterHole));
                    FBox(b, f, u + w * 0.18f, z0 + h * 0.55f, w * 0.7f, h * 0.92f, 0.008f, Palette.Hide, ang: 4f, outward: 0.003f);
                    for (int s = -1; s <= 1; s += 2) FBox(b, f, u + s * (w / 2f + 0.01f), z0 + h / 2f, 0.022f, h + 0.02f, 0.016f, Palette.Bark);
                    FBox(b, f, u, z0 + h + 0.01f, w + 0.05f, 0.02f, 0.016f, Palette.Bark);
                    return;
                }
                if (kind == "wide")
                {
                    Lit(p0, () => FBox(b, f, u, z0 + h / 2f, w, h, 0.004f, Palette.ShutterHole));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        FBox(b, f, u + s * (w / 2f + 0.012f), z0 + h / 2f, 0.024f, h + 0.02f, 0.016f, T);
                        FBox(b, f, u + s * (w * 0.5f + 0.07f), z0 + h * 0.47f, 0.1f, h * 0.92f, 0.01f, Palette.Door, outward: 0.004f); // leaves swung back on the wall
                    }
                    FBox(b, f, u, z0 + h + 0.014f, w + 0.08f, 0.028f, 0.02f, T);
                    return;
                }
                var col = accent ?? Palette.Door;
                FBox(b, f, u, z0 + h / 2f, w, h, 0.008f, col);
                if (line) DoorLine(b, f, u, w, z0); // a village house with no glass (#896)
                FBox(b, f, u - w * 0.18f, z0 + h / 2f, 0.006f, h, 0.01f, Dark(col));
                FBox(b, f, u + w * 0.18f, z0 + h / 2f, 0.006f, h, 0.01f, Dark(col));
                var frc = kind == "painted" ? Palette.Stone : T;
                for (int s = -1; s <= 1; s += 2) FBox(b, f, u + s * (w / 2f + 0.01f), z0 + h / 2f, 0.02f, h + 0.02f, 0.014f, frc);
                FBox(b, f, u, z0 + h + 0.01f, w + 0.05f, 0.02f, 0.016f, frc);
                if (kind == "painted")
                {
                    Lit(p0, () => FBox(b, f, u, z0 + h + 0.035f, w * 0.8f, 0.03f, 0.004f, Glass));
                    FBox(b, f, u, z0 + 0.01f, w + 0.06f, 0.02f, 0.05f, Palette.RockLight);
                }
                if (kind == "hood")
                {
                    b.Face(f, out var o, out var ud, out var nn, out _);
                    var c = o + ud * u + nn * 0.045f + new Vector3(0f, 0f, z0 + h + 0.05f);
                    Box(c, new Vector3(w + 0.08f, 0.016f, 0.1f), Palette.Terracotta, Cols(ud, nn, Vector3.forward) * Rx(-60f));
                }
            }

            // ---------------- chimneys, vents ----------------
            void ChimneyBrick(float x, float y, float z0, float z1, float s = 0.065f)
            {
                Box(new Vector3(x, y, (z0 + z1) / 2f), new Vector3(s, s, z1 - z0), Brick);
                for (int i = 0; i < 3; i++) Box(new Vector3(x, y, z0 + (z1 - z0) * (0.35f + i * 0.22f)), new Vector3(s + 0.004f, s + 0.004f, 0.006f), TerraDark);
                Box(new Vector3(x, y, z1 + 0.008f), new Vector3(s + 0.016f, s + 0.016f, 0.016f), TerraDark);
                Prism(new Vector3(x - 0.012f, y, z1 + 0.016f), 0.011f, 0.011f, 0.02f, 6, Palette.Terracotta);
                Prism(new Vector3(x + 0.012f, y, z1 + 0.016f), 0.011f, 0.011f, 0.02f, 6, Palette.Terracotta);
            }

            void Louvre(float x, float y, float z, Color col)
            {
                Box(new Vector3(x, y, z + 0.025f), new Vector3(0.06f, 0.05f, 0.05f), Palette.Timber);
                Box(new Vector3(x, y - 0.026f, z + 0.03f), new Vector3(0.04f, 0.004f, 0.025f), Hole); // dark, never lit (feedback#141)
                Gable(x, y, z + 0.05f, 0.06f, 0.05f, 0.03f, col, oh: 0.012f, t: 0.01f);
            }

            /// <summary>Crossed gable boards (the "horns") at the ridge's ends.</summary>
            void Finials(float gy, float ze, float rh, float[] xs, Color col)
            {
                foreach (float x in xs)
                    for (int s = -1; s <= 1; s += 2)
                    {
                        var a = new Vector3(x, gy - s * 0.01f, ze + rh - 0.02f);
                        Box(a + new Vector3(0f, s * 0.03f, 0.04f), new Vector3(0.014f, 0.012f, 0.11f), col, Rot(x: 38f * s));
                    }
            }

            // ---------------- props ----------------
            void Woodpile(float x, float y, float rz, int n)
            {
                var m = Rot(z: rz);
                for (int row = 0; row < 2; row++)
                    for (int i = 0; i < n - row; i++)
                    {
                        var c = new Vector3(x, y, 0f) + m.MultiplyVector(new Vector3(0f, (i - (n - 1 - row) * 0.5f) * 0.034f, 0.017f + row * 0.03f));
                        Prism(c - m.MultiplyVector(new Vector3(0.06f, 0f, 0f)), 0.017f, 0.017f, 0.12f, 6, Palette.Bark, m * Ry(90f), top: Palette.WoodLight);
                    }
            }

            void Barrel(float x, float y, float z = 0f, float r = 0.032f, float h = 0.07f)
            {
                Prism(new Vector3(x, y, z), r * 0.92f, r * 0.92f, h, 8, Palette.WoodLight, top: Palette.Timber);
                foreach (float f in new[] { 0.18f, 0.78f }) Prism(new Vector3(x, y, z + h * f), r, r, 0.008f, 8, Palette.Iron, cap: false);
            }

            void Bench(float x, float y, float ln, float rz = 0f)
            {
                var m = Rot(z: rz);
                Box(new Vector3(x, y, 0.045f), new Vector3(ln, 0.045f, 0.014f), Palette.WoodLight, m);
                for (int s = -1; s <= 1; s += 2) Box(new Vector3(x, y, 0f) + m.MultiplyVector(new Vector3(s * ln * 0.38f, 0f, 0.02f)), new Vector3(0.014f, 0.04f, 0.04f), Palette.Timber, m);
            }

            /// <summary>#935 (owner 2026-12-08, the mix): the hall's eave is cut back where the porch roof covers it. Of the roof triangles
            /// made since <paramref name="from"/>, those whose middle is over |x| &lt; <paramref name="half"/> and wholly in front of the wall line
            /// <paramref name="wallY"/> (script space) are dropped, and a closing board fills the slab's open edge along the wall from the wall
            /// plate <paramref name="ze"/> up to the roof's top there (<paramref name="top"/>). The porch roof (its wall end tucked up to the
            /// hall roof) hides the cut from the street.</summary>
            void NotchEave(int from, float half, float wallY, float ze, float top, Color col)
            {
                int w = from;
                for (int t = from; t < mb.tris.Count; t += 3)
                {
                    Vector3 c = (mb.verts[mb.tris[t]] + mb.verts[mb.tris[t + 1]] + mb.verts[mb.tris[t + 2]]) / 3f;
                    float back = Mathf.Max(mb.verts[mb.tris[t]].z, Mathf.Max(mb.verts[mb.tris[t + 1]].z, mb.verts[mb.tris[t + 2]].z));
                    float sx = c.x / k + cx, sy = back / k + cy; // lot space back to script space (the triangle's back-most corner)
                    if (Mathf.Abs(sx) < half && sy < wallY + 0.001f) continue; // wholly in front of the wall (one reaching behind it stays: no hole)
                    mb.tris[w] = mb.tris[t]; mb.tris[w + 1] = mb.tris[t + 1]; mb.tris[w + 2] = mb.tris[t + 2]; w += 3;
                }
                mb.tris.RemoveRange(w, mb.tris.Count - w);
                Box(new Vector3(0f, wallY - 0.004f, (ze + top) / 2f), new Vector3(2f * half, 0.012f, top - ze), col);
            }

            /// <summary>The ale stake: a pole out of the wall with a green bush at its tip (the sign of a brewhouse).</summary>
            void AleStake(Body b, int f, float u, float v)
            {
                b.Face(f, out var o, out var ud, out var nn, out _);
                var bs = o + ud * u + new Vector3(0f, 0f, v);
                var dir = (nn * 0.9f + new Vector3(0f, 0f, 0.45f)).normalized;
                const float ln = StakeLen;
                Prism(bs, 0.007f, 0.006f, ln, 5, Palette.Bark, FromZ(dir));
                // B86.c: the bush at the tip is CampLife's own piece (green on brew day, browning through the season): HouseSpots.bush
            }

            /// <summary>A hanging sign on an iron arm out of the wall, a gold tankard painted on both sides.</summary>
            void HangSign(Body b, int f, float u, float v)
            {
                b.Face(f, out var o, out var ud, out var nn, out _);
                var bs = o + ud * u + new Vector3(0f, 0f, v);
                var m = Cols(ud, nn, Vector3.forward);
                Box(bs + nn * 0.06f, new Vector3(0.012f, 0.12f, 0.012f), Palette.Iron, m);
                Box(bs + nn * 0.035f + new Vector3(0f, 0f, -0.03f), new Vector3(0.008f, 0.008f, 0.06f), Palette.Iron, m * Rx(45f));
                var sc = bs + nn * 0.085f + new Vector3(0f, 0f, -0.05f);
                for (int s = -1; s <= 1; s += 2) Box(sc + nn * (s * 0.025f) + new Vector3(0f, 0f, 0.03f), new Vector3(0.003f, 0.003f, 0.02f), Palette.Iron, m);
                Box(sc, new Vector3(0.014f, 0.093f, 0.078f), Palette.Timber, m); // (the script's light board inside it never shows: left out)
                for (int s = -1; s <= 1; s += 2)
                {
                    var c = sc + ud * (s * 0.008f);
                    Box(c + new Vector3(0f, 0f, -0.004f), new Vector3(0.004f, 0.03f, 0.038f), Gold, m);
                    Box(c + nn * 0.02f + new Vector3(0f, 0f, -0.002f), new Vector3(0.004f, 0.01f, 0.022f), Gold, m);
                    Box(c + new Vector3(0f, 0f, 0.018f), new Vector3(0.004f, 0.034f, 0.008f), Palette.Plaster, m);
                }
            }

            /// <summary>A wall lantern: its lamp lights at night (emission and lamp like <see cref="Pieces.Lantern"/>).</summary>
            void WallLantern(Body b, int f, float u, float v)
            {
                b.Face(f, out var o, out var ud, out var nn, out _);
                var bs = o + ud * u + new Vector3(0f, 0f, v);
                Box(bs + nn * 0.025f, new Vector3(0.008f, 0.008f, 0.008f), Palette.Iron);
                Box(bs + nn * 0.02f, Mathf.Abs(nn.y) > 0.5f ? new Vector3(0.006f, 0.04f, 0.006f) : new Vector3(0.04f, 0.006f, 0.006f), Palette.Iron);
                mb.emission = 0.3f; mb.lamp = p0;
                Box(bs + nn * 0.04f + new Vector3(0f, 0f, -0.03f), new Vector3(0.026f, 0.026f, 0.034f), Palette.Lamp);
                mb.emission = 0f; mb.lamp = -1f;
                Box(bs + nn * 0.04f + new Vector3(0f, 0f, -0.01f), new Vector3(0.032f, 0.032f, 0.008f), Palette.Iron);
            }

            /// <summary>Plinth or lowest course: a box from <paramref name="top"/> down to 3 cm under the ground, so a lot on a
            /// slight slope shows no gap under the house.</summary>
            void Footing(float w, float d, float top, Color col) => Box(new Vector3(0f, 0f, (top - 0.03f) / 2f), new Vector3(w, d, top + 0.03f), col);

            // ======================== the six buildings ========================
            /// <summary>Village, first look: a turf hut, low turf walls in three courses, a grass roof whose ridge turns up at both
            /// ends (the boat-shaped ridge), boarded gables, a hide door under a little grass canopy on two posts, a woodpile.</summary>
            public void Turf(float lw, float ld)
            {
                const float W0 = 0.6f, D = 0.3f, wh = 0.12f, rh = 0.22f, g0 = 0.024f;
                // the script's hurdle fence on the side is left out: the lot has no room beside a long hut
                float W = Fit(lw, ld, W0, D, 0.03f, 0.03f, 0.11f, 0.05f), fx = W / W0;
                var b = new Body(0f, 0f, W + 2f * g0, D + 2f * g0); // the door sits on the outer turf course
                Door(b, Front, -0.12f * fx, 0.09f, 0.15f, "hide");
                // owner 2026-12-06: a small shutter hole in the back, in the middle turf course (its own face, inside the outer course)
                BackWindow(new Body(0f, 0f, W + 0.024f, D + 0.024f), 0.1f * fx, 0.06f, 0.045f, 0.035f, "hole", p0, 0.004f, false);
                var courses = new[] { Palette.Moss, Palette.Loam, Mix(Palette.Moss, Palette.Loam, 0.5f) };
                for (int i = 0; i < 3; i++)
                {
                    float g = 0.012f * (2 - i), lo = i == 0 ? -0.03f : wh * i / 3f, hi = wh * (i + 1) / 3f;
                    Box(new Vector3(0f, 0f, (lo + hi) / 2f), new Vector3(W + g * 2f, D + g * 2f, hi - lo), courses[i], Rot(z: R(-0.6f, 0.6f)));
                }
                GableEnds(0f, 0f, wh, W, D, rh, Mix(Palette.Timber, Palette.Bark, 0.5f));
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int i = 0; i < 5; i++)
                        Box(new Vector3(sx * (W / 2f + 0.004f), -D / 2f + 0.05f + i * 0.05f, wh + rh * 0.3f), new Vector3(0.006f, 0.03f, rh * 0.5f * (1f - Mathf.Abs(i - 2) / 3f)), i % 2 == 0 ? Palette.Timber : Palette.Bark);
                Gable(0f, 0f, wh, W, D, rh, Palette.GrassB, oh: 0.05f, ohx: 0.02f, t: 0.055f, rim: Palette.Loam, bulge: 0.02f, nseg: 3, nx: 5, upends: 0.035f,
                    bands: new[] { Palette.GrassB, Palette.GrassA, Palette.GrassC });
                GableVents(W, D, wh, rh, 0.008f); // the gable vents, over the boards
                // the smoke hole: the script's sat under the lifted roof; here it sits on the ridge, dark (never lit: feedback#141)
                Box(new Vector3(0.1f * fx, 0f, RidgeTop(wh, D, rh, 0.055f) + 0.004f), new Vector3(0.05f, 0.04f, 0.022f), Hole);
                for (int i = 0; i < 2; i++) Box(new Vector3(-0.12f * fx + (i * 2 - 1) * 0.06f, -D / 2f - 0.03f, 0.08f), new Vector3(0.02f, 0.02f, 0.16f), Palette.Timber);
                Box(new Vector3(-0.12f * fx, -D / 2f - 0.035f, 0.16f), new Vector3(0.15f, 0.06f, 0.012f), Palette.GrassB, Rot(x: 10f));
                Woodpile(0.15f * fx, -D / 2f - 0.06f, 0f, 3);
            }

            /// <summary>Village, second look: a tarred plank longhouse on a stone footing, corner posts, a shingle roof with
            /// upturned ends, crossed gable boards, a red door frame, a shuttered hole, a louvre, a bench by the door.</summary>
            public void Plank(float lw, float ld)
            {
                const float W0 = 0.56f, D = 0.32f, z0 = 0.04f, wh = 0.2f, rh = 0.26f;
                float W = Fit(lw, ld, W0, D, 0.035f, 0.035f, 0.085f, 0.05f), fx = W / W0;
                var b = new Body(0f, 0f, W, D);
                Footing(W + 0.03f, D + 0.03f, z0, Palette.Stone);
                Box(new Vector3(0f, 0f, z0 + wh / 2f), new Vector3(W, D, wh), Tar);
                float du = 0.06f * fx;
                Door(b, Front, du, 0.1f, DoorH, "plank", z0 - 0.02f, Palette.Door, line: true);
                for (int s = -1; s <= 1; s += 2) FBox(b, Front, du + s * 0.065f, z0 + 0.09f, 0.016f, 0.2f, 0.014f, Palette.Ember);
                FBox(b, Front, du, z0 + 0.2f, 0.15f, 0.02f, 0.014f, Palette.Ember);
                Window(b, Front, -0.15f * fx, z0 + 0.13f, 0.05f, 0.045f, "hole", p0);
                BackWindow(b, 0.1f * fx, z0 + 0.13f, 0.05f, 0.045f, "hole", p0); // owner 2026-12-06
                var boards = new[] { Palette.Timber, Mix(Palette.Timber, Palette.WoodLight, 0.4f), Tar };
                for (int f = 0; f < 4; f++) PlankWall(b, f, z0, z0 + wh, boards);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        Box(new Vector3(sx * (W / 2f + 0.004f), sy * (D / 2f + 0.004f), z0 + wh / 2f), new Vector3(0.03f, 0.03f, wh), Palette.Bark);
                float ze = z0 + wh;
                GableEnds(0f, 0f, ze, W, D, rh, Tar);
                Gable(0f, 0f, ze, W, D, rh, Shingle, oh: 0.05f, ohx: 0.03f, t: 0.03f, rim: ShingleDark, nseg: 6, nx: 5, upends: 0.025f, bands: new[] { Shingle, ShingleDark });
                Finials(0f, ze + 0.02f, rh, new[] { -W / 2f - 0.02f, W / 2f + 0.02f }, Palette.Timber);
                GableVents(W, D, ze, rh, 0f); // the gable vents (dark: feedback#141)
                Bench(-0.14f * fx, -D / 2f - 0.06f, 0.15f);
                Louvre(-0.1f * fx, 0f, ze + rh - 0.01f, ShingleDark);
            }

            /// <summary>Town, first look: a two-storey red board house, white corner boards, a white band between the floors,
            /// white-framed windows, a tiled roof with white barge boards, a brick chimney, a door under a tiled hood.</summary>
            public void Boards(float lw, float ld)
            {
                const float W0 = 0.46f, D = 0.34f, z0 = 0.06f, g = 0.21f, u = 0.2f, rh = 0.25f;
                float W = Fit(lw, ld, W0, D, 0.055f, 0.055f, 0.09f, 0.05f), fx = W / W0;
                var b = new Body(0f, 0f, W, D);
                Footing(W + 0.03f, D + 0.03f, z0, Palette.Stone);
                Box(new Vector3(0f, 0f, z0 + (g + u) / 2f), new Vector3(W, D, g + u), FaluRed);
                Door(b, Front, 0.1f * fx, 0.095f, DoorH, "hood", z0 - 0.01f, Mix(Palette.Slate, Palette.Plaster, 0.2f));
                Window(b, Front, -0.12f * fx, z0 + 0.11f, 0.075f, 0.075f, "white", p0);
                Window(b, Front, -0.12f * fx, z0 + g + 0.11f, 0.07f, 0.07f, "white", p1, flowers: true);
                Window(b, Front, 0.12f * fx, z0 + g + 0.11f, 0.07f, 0.07f, "white", p1);
                Window(b, Left, 0f, z0 + g + 0.11f, 0.06f, 0.06f, "white", p1);
                BackWindow(b, 0.1f * fx, z0 + 0.11f, 0.065f, 0.065f, "white", p0); // owner 2026-12-06
                var boards = new[] { FaluRed, Mix(FaluRed, Palette.Bark, 0.15f) };
                foreach (int f in new[] { Front, Right, Left }) PlankWall(b, f, z0, z0 + g + u, boards, 0.03f);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        Box(new Vector3(sx * (W / 2f + 0.006f), sy * (D / 2f + 0.006f), z0 + (g + u) / 2f), new Vector3(0.026f, 0.026f, g + u), Palette.Plaster);
                TrimH(b, Front, z0 + g, 0.02f, 0.014f, Palette.Plaster);
                float ze = z0 + g + u;
                GableEnds(0f, 0f, ze, W, D, rh, FaluRed);
                Gable(0f, 0f, ze, W, D, rh, Palette.Terracotta, oh: 0.05f, ohx: 0.04f, t: 0.03f, rim: TerraDark, nseg: 6, nx: 3, bands: new[] { Palette.Terracotta, TerraDark });
                // (the script's ridge cap sat under the lifted roof and never showed: left out)
                // the white board across each gable end, under the roof's verge. Tester 2026-12-04: the script's board (D * 0.95 long, at
                // W/2 + 0.045, past the verge's 0.04) stuck out past both roof slopes as a stray pale plank; it now stands under the verge
                // and ends where the roof's underside comes down to it (Gable's slope: the same lift and eave drop)
                {
                    const float oh = 0.05f, t = 0.03f, bh = 0.02f;
                    float hd = D / 2f, zl = ze + t + rh * 0.02f / hd, ez = zl - rh * oh / hd, zc = ze + rh * 0.5f;
                    float uEnd = (zc + bh / 2f + t - ez) / (zl + rh - ez), half = (hd + oh) * (1f - uEnd);
                    for (int sx = -1; sx <= 1; sx += 2) Box(new Vector3(sx * (W / 2f + 0.034f), 0f, zc), new Vector3(0.012f, 2f * half, bh), Palette.Plaster);
                }
                ChimneyBrick(-0.12f * fx, 0.07f, ze, ze + rh + 0.08f);
                Barrel(W / 2f - 0.035f, -D / 2f - 0.05f); // the script's barrel stood beside the house; the lot has no room there
            }

            /// <summary>Town, second look: a stone ground floor, ochre boards above, white-framed windows with green shutters and
            /// flower boxes, a red painted door with a fanlight and a step, a wall lantern, a slate roof.</summary>
            public void StoneBoards(float lw, float ld)
            {
                const float W0 = 0.5f, D = 0.36f, g = 0.25f, u = 0.21f, rh = 0.3f;
                float W = Fit(lw, ld, W0, D, 0.03f, 0.03f, 0.07f, 0.045f, 0.85f), fx = W / W0;
                var b = new Body(0f, 0f, W, D);
                var bu = new Body(0f, 0f, W + 0.01f, D + 0.01f); // the board storey (the script made a new body for each call, so its boards covered the upper windows)
                Footing(W, D, g, Palette.Stone);
                Box(new Vector3(0f, 0f, g + u / 2f), new Vector3(W + 0.01f, D + 0.01f, u), Ochre);
                Door(b, Front, 0f, 0.09f, DoorH, "painted", 0f, Palette.Tunics[0]);
                float wu = Mathf.Min(0.15f, W / 2f - 0.1f);
                for (int s = -1; s <= 1; s += 2) Window(b, Front, s * wu, 0.14f, 0.075f, 0.075f, "white", p0, Palette.Tunics[3], true);
                BackWindow(b, wu, 0.14f, 0.065f, 0.065f, "white", p0); // owner 2026-12-06
                foreach (float uu in new[] { -0.15f, 0f, 0.15f }) Window(bu, Front, uu * fx, g + 0.11f, 0.06f, 0.065f, "white", p1);
                for (int i = 0; i < 9; i++)
                {
                    float pu = R(-W / 2f + 0.05f, W / 2f - 0.05f), pv = R(0.03f, g - 0.03f);
                    var col = i % 2 == 0 ? Palette.RockDark : Palette.RockLight;
                    if (!b.Hits(Front, pu - 0.02f, pu + 0.02f, pv - 0.011f, pv + 0.011f)) FBox(b, Front, pu, pv, 0.04f, 0.022f, 0.002f, col);
                }
                var boards = new[] { Ochre, Mix(Ochre, Palette.WoodLight, 0.2f) };
                foreach (int f in new[] { Front, Right, Left }) PlankWall(bu, f, g, g + u, boards, 0.03f);
                for (int sx = -1; sx <= 1; sx += 2) Box(new Vector3(sx * (W / 2f + 0.01f), -(D / 2f + 0.01f), g + u / 2f), new Vector3(0.026f, 0.026f, u), Palette.Plaster);
                float ze = g + u;
                GableEnds(0f, 0f, ze, W, D, rh, Ochre);
                Gable(0f, 0f, ze, W, D, rh, Palette.Slate, oh: 0.045f, ohx: 0.03f, t: 0.028f, rim: SlateDark, nseg: 6, nx: 3, bands: new[] { Palette.Slate, SlateDark });
                // (the script's ridge cap and its two stone chimneys sat under the lifted roof and never showed: left out)
                WallLantern(b, Front, 0.085f, 0.2f);
            }

            /// <summary>The village tavern: a long tarred mead hall, a shingle roof with upturned ends and red crossed gable boards,
            /// two louvres, an open double door under a shingled porch on two posts, an ale stake, benches along the front wall.</summary>
            public void MeadHall(float lw, float ld)
            {
                const float W0 = 0.78f, D = 0.38f, z0 = 0.04f, wh = 0.2f, rh = 0.32f;
                float W = Fit(lw, ld, W0, D, 0.045f, 0.045f, 0.135f, 0.06f), fx = W / W0;
                var b = new Body(0f, 0f, W, D);
                Footing(W + 0.03f, D + 0.03f, z0, Palette.Stone);
                Box(new Vector3(0f, 0f, z0 + wh / 2f), new Vector3(W, D, wh), Tar);
                Door(b, Front, 0f, 0.13f, DoorH, "wide", z0 - 0.02f);
                BackWindow(b, 0.2f * fx, z0 + 0.13f, 0.05f, 0.045f, "hole", p0); // owner 2026-12-06
                var boards = new[] { Palette.Timber, Mix(Palette.Timber, Palette.WoodLight, 0.4f), Tar };
                foreach (int f in new[] { Front, Left, Right }) PlankWall(b, f, z0, z0 + wh, boards);
                float ze = z0 + wh;
                GableEnds(0f, 0f, ze, W, D, rh, Tar);
                int g0 = mb.tris.Count;
                Gable(0f, 0f, ze, W, D, rh, Shingle, oh: 0.06f, ohx: 0.04f, t: 0.034f, rim: ShingleDark, nseg: 7, nx: 6, upends: 0.04f, bands: new[] { Shingle, ShingleDark });
                NotchEave(g0, PorchNotch, -D / 2f, ze, ze + 0.034f + rh * 0.02f / (D / 2f) + 0.004f, ShingleDark); // #935: the porch covers the cut
                Finials(0f, ze + 0.03f, rh, new[] { -W / 2f - 0.03f, W / 2f + 0.03f }, Palette.Ember);
                // the porch: two posts and a shingled lean-to roof over the door
                for (int s = -1; s <= 1; s += 2) Box(new Vector3(s * 0.1f, -D / 2f - 0.08f, PorchPostZ), new Vector3(0.024f, 0.024f, PorchPostH), Palette.Timber);
                Thick(new[] { new Vector3(-PorchHalf, -D / 2f - PorchEdgeOut, PorchEdgeZ), new Vector3(PorchHalf, -D / 2f - PorchEdgeOut, PorchEdgeZ), new Vector3(PorchHalf, -D / 2f - PorchWallOut, PorchWallZ), new Vector3(-PorchHalf, -D / 2f - PorchWallOut, PorchWallZ) },
                    PorchT, Shingle, ShingleDark);
                AleStake(b, Front, 0.2f * fx, ze - 0.03f);
                for (int s = -1; s <= 1; s += 2) Louvre(s * 0.15f * fx, 0f, ze + rh - 0.01f, ShingleDark);
                // benches along the front wall, either side of the porch, under the eaves (the script's table in front and the barrels
                // beside the hall don't fit the lot); one barrel by the right bench
                for (int s = -1; s <= 1; s += 2) Bench(s * (W / 2f - 0.085f), -D / 2f - 0.035f, 0.13f);
                Barrel(W / 2f - 0.045f, -D / 2f - 0.1f);
            }

            /// <summary>The town tavern: a board inn on a stone footing, ochre boards, white corner boards and windows, a slate roof
            /// and a brick chimney, a gallery across the front on posts with a white rail, a hanging sign on the side, a wall
            /// lantern and a bench under the gallery.</summary>
            public void Inn(float lw, float ld)
            {
                const float W0 = 0.64f, D = 0.38f, z0 = 0.05f, g = 0.22f, u = InnUpper, rh = 0.26f;
                float W = Fit(lw, ld, W0, D, 0.045f, 0.135f, 0.15f, 0.05f), fx = W / W0;
                var b = new Body(0f, 0f, W, D);
                float zg = z0 + g, du = 0.08f * fx, dw = 0.11f, wu = -0.18f * fx;
                Footing(W + 0.03f, D + 0.03f, z0, Palette.Stone);
                Box(new Vector3(0f, 0f, z0 + (g + u) / 2f), new Vector3(W, D, g + u), Ochre);
                Door(b, Front, du, dw, DoorH, "plank", z0 - 0.02f);
                Window(b, Front, wu, z0 + 0.11f, 0.13f, 0.08f, "white", p0);
                foreach (float uu in new[] { -0.2f, 0.2f }) Window(b, Front, uu * fx, zg + 0.135f, 0.07f, 0.075f, "white", p1);
                GalleryDoor(b, 0f, zg + 0.008f, 0.075f, GalleryDoorH, p1); // B86 g.0: the middle upper window is the gallery's door
                BackWindow(b, 0.15f * fx, z0 + 0.11f, 0.07f, 0.07f, "white", p0); // owner 2026-12-06
                var boards = new[] { Ochre, Mix(Ochre, Palette.WoodLight, 0.25f) };
                foreach (int f in new[] { Front, Right, Left }) PlankWall(b, f, z0, z0 + g + u, boards, 0.03f);
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        Box(new Vector3(sx * (W / 2f + 0.006f), sy * (D / 2f + 0.006f), z0 + (g + u) / 2f), new Vector3(0.026f, 0.026f, g + u), Palette.Plaster);
                float ze = z0 + g + u;
                GableEnds(0f, 0f, ze, W, D, rh, Ochre);
                Gable(0f, 0f, ze, W, D, rh, Palette.Slate, oh: 0.05f, ohx: 0.04f, t: 0.03f, rim: SlateDark, nseg: 6, nx: 4, bands: new[] { Palette.Slate, SlateDark });
                // (the script's ridge cap sat under the lifted roof and never showed: left out)
                ChimneyBrick(-0.2f * fx, 0.06f, ze, ze + rh + 0.1f, 0.08f);
                // the gallery: a floor, posts (none in front of the door: a post there moves to the door's side), a white rail
                float gw = W * 0.9f, gy = -D / 2f - GalleryDeep + 0.005f;
                Box(new Vector3(0f, -D / 2f - GalleryDeep / 2f, zg), new Vector3(gw, GalleryDeep, 0.016f), Palette.Timber);
                float doorHalf = (dw + 0.045f) / 2f + 0.012f;
                for (int i = 0; i < 5; i++)
                {
                    float px = -gw / 2f + i * gw / 4f;
                    if (Mathf.Abs(px - du) < doorHalf) px = px < du ? du - doorHalf : du + doorHalf;
                    Box(new Vector3(px, gy, (zg - 0.03f) / 2f), new Vector3(0.02f, 0.02f, zg + 0.03f), Palette.Timber);
                }
                Box(new Vector3(0f, gy - 0.002f, zg + 0.07f), new Vector3(gw, 0.012f, 0.012f), Palette.Plaster);
                for (int i = 0; i < 13; i++) Box(new Vector3(-gw / 2f + i * gw / 12f, gy - 0.002f, zg + 0.035f), new Vector3(0.006f, 0.006f, 0.07f), Palette.Plaster);
                HangSign(b, Right, -0.1f, zg);
                // the lantern between the big window and the door (at the script's u = 0 it would sit on the door's jamb once the inn is shortened)
                WallLantern(b, Front, (wu + 0.08f + du - dw / 2f - 0.02f) / 2f, z0 + 0.17f);
                // a bench under the gallery, before the big window (the script's table in front and the barrels at the side don't fit the lot)
                Bench(wu, -D / 2f - 0.05f, 0.14f);
            }
        }
    }
}
