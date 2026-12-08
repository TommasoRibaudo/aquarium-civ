// #924 (decisions.md 2026-12-07, research 37): the mill looks, ported from the owner-approved Blender builders in
// F:/GameDev-media/building-looks/mills/mills.py (post_mill option 1, smock_mill option 1, sails, watermill_A) through #894's HouseKit
// (PiecesHouseLooks.cs): the script's own space (x right, y back: the front is -y, z up; game units) and numbers, each point mapped to
// the lot's space by the kit. One shared shape per era, coloured by the box's lean (PieceData.houseSet, set by SimLayout from
// Settlement.Lean): the village's open-trestle post mill, the town's smock mill on a stone foot with a low stage, the watermill's
// undershot design in both sets' colours. The sails keep their own mesh and axis (WindView turns them about the hub).
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class Pieces
    {
        // #930: the hubs, the sail lengths, the stage, the ladder foot, the tail pole's end and the body's size are in Pieces.Mills.Consts.cs
        // (the beat files and AnimBench read them).

        /// <summary>#930 (B89.1): which part of a windmill to draw. The live box draws the <see cref="Base"/> in its chunk (the post mill's
        /// trestle, piers, main post and sacks; the smock mill's tower, stage, winch and sacks) and <see cref="WindView"/> draws the
        /// <see cref="Body"/> on a mesh of its own that turns about the post (the post mill's body, roof, ladder and tail pole; the smock's cap,
        /// its roof and tail pole), with the sails; the shelf, the kit shots and the tests draw it <see cref="Whole"/>.</summary>
        public enum MillPart { Whole, Base, Body }

        // ---------------- colours by the lean (mills.py MSKIN), the houses' mixes ----------------
        static readonly Color MTar = Mix(Palette.Timber, Palette.Iron, 0.45f);
        static readonly Color MTarRim = Mix(MTar, Palette.Iron, 0.3f);
        static readonly Color MShingle = Mix(Palette.WoodLight, Palette.Rock, 0.45f);
        static readonly Color MShingleDark = Mix(MShingle, Palette.Bark, 0.3f);
        /// <summary>Set C's falu red, as the C town houses draw it (#895 kept it at 20 % toward Ember; mills.py used the script's 35 %).</summary>
        static readonly Color MFaluRed = Mix(Palette.Terracotta, Palette.Ember, 0.2f);

        struct MillSkin
        {
            public Color body0, body1, roof, roofRim, smock0, smock1, trim, cap, capRim, sailFrameTown, upper0, upper1, wroof, wroofDark;
            public bool c;
        }

        static MillSkin SkinOf(HouseSet set) => set == HouseSet.C
            ? new MillSkin
            {
                c = true, body0 = MTar, body1 = Mix(Palette.Timber, Palette.WoodLight, 0.3f), roof = MShingle, roofRim = MShingleDark,
                smock0 = MFaluRed, smock1 = Mix(MFaluRed, Palette.Bark, 0.15f), trim = Palette.Plaster, cap = MTar, capRim = MTarRim,
                sailFrameTown = Palette.Plaster, upper0 = MFaluRed, upper1 = Mix(MFaluRed, Palette.Bark, 0.15f), wroof = MShingle, wroofDark = MShingleDark,
            }
            : new MillSkin
            {
                c = false, body0 = Mix(Palette.WoodLight, Palette.Rock, 0.3f), body1 = Mix(Palette.WoodLight, Palette.Bark, 0.25f), roof = MTar, roofRim = MTarRim,
                smock0 = MTar, smock1 = Mix(MTar, Palette.Timber, 0.35f), trim = Palette.Plaster, cap = MShingle, capRim = MShingleDark,
                sailFrameTown = Palette.Timber, upper0 = MTar, upper1 = Mix(MTar, Palette.Timber, 0.35f), wroof = Palette.Terracotta, wroofDark = HTerraDark,
            };

        // ---------------- entry points ----------------
        /// <summary>The windmill of a village or town lot (<see cref="PieceData.era"/>), in the box's lean (<see cref="PieceData.houseSet"/>).
        /// <paramref name="sails"/>: draw the sails in (the shelf, the kit shots, tests); the live box leaves them to <see cref="WindView"/>.
        /// <paramref name="part"/> (#930): the live box's chunk draws the <see cref="MillPart.Base"/> only; <see cref="WindView"/> the body.</summary>
        public static void MillLook(MeshBuilder mb, PieceData p, bool sails, MillPart part = MillPart.Whole) => DrawMill(mb, p.era == Era.Town, p.houseSet, p.seed, sails, part);

        public static void DrawMill(MeshBuilder mb, bool town, HouseSet set, int seed, bool sails, MillPart part = MillPart.Whole)
        {
            var kit = new HouseKit(mb, seed, Phase(seed));
            var skin = SkinOf(set);
            // the sails at rest, turned as WindView first poses them (its base angle: seed * 37 * 0.13 degrees about the hub's z; the
            // script's y-rotation is the lot's z-rotation mirrored)
            float turn = -(seed * 37f * 0.13f);
            bool bas = part != MillPart.Body, body = part != MillPart.Base;
            if (town) SmockMill(kit, mb, skin, Phase(seed), sails && body, turn, bas, body);
            else PostMill(kit, skin, Phase(seed), sails && body, turn, bas, body);
            kit.FlushFrames();
        }

        /// <summary>The sails alone about the origin (the hub), at rest: <see cref="WindView"/>'s mesh, which it turns about its local z.
        /// <paramref name="cloth"/> (#930): with their cloths on; WindView draws the frames bare and hangs each cloth on its own
        /// (<see cref="MillCloth"/>), set or furled.</summary>
        public static void MillSails(MeshBuilder mb, bool town, HouseSet set, bool cloth = true)
        {
            var kit = new HouseKit(mb, 7, 0f);
            var skin = SkinOf(set);
            if (town) Sails(kit, Vector3.zero, SmockSailLength, MillSailTurn - SmockSailTurnLess, skin.sailFrameTown, 5, SmockSailWide, cloth);
            else Sails(kit, Vector3.zero, PostSailLength, MillSailTurn, Palette.Timber, 4, PostSailWide, cloth);
        }

        /// <summary>#930 (B89.b): one sail's cloth, set, at rest pointing up the lot's +y from the hub (the origin): <see cref="WindView"/> hangs
        /// four of these on the sails, turned to each sail and scaled along their length from the heel (furled: bunched there; set: the whole
        /// lattice). The heel is the origin, the cloth runs up +y, beside the stock on +x; WindView hangs it <see cref="SailClothOut"/> in front (-z), so
        /// a furled cloth's thickness grows about its own middle.</summary>
        public static void MillCloth(MeshBuilder mb, bool town)
        {
            var kit = new HouseKit(mb, 7, 0f);
            float L = town ? SmockSailLength : PostSailLength, wide = town ? SmockSailWide : PostSailWide, len = L * (SailClothTo - SailClothFrom);
            kit.Box(new Vector3(wide * 0.55f, 0f, len / 2f), new Vector3(wide, 0.005f, len), Palette.Canvas); // script space: z up the sail
        }

        /// <summary>The script-space hub of a mill (x, y back, z up).</summary>
        static Vector3 HubS(Vector3 hub) => new(hub.x, hub.z, hub.y);

        // ---------------- small helpers (mills.py) ----------------
        /// <summary>mills.py's rod: an n-sided prism from a to b.</summary>
        static void Rod(HouseKit k, Vector3 a, Vector3 b, float r, Color col, int n = 6)
        {
            var d = b - a;
            k.Prism(a, r, r, d.magnitude, n, col, R3.Up(d));
        }

        /// <summary>A sack of flour (the script's ball, as a jittered icosahedron like the ale stake's bush) and its tie.</summary>
        static void Sack(HouseKit k, float x, float y, int n)
        {
            k.Blob(new Vector3(x, y, 0.03f), 0.03f, new Vector3(1f, 0.9f, 1.15f), Mix(Palette.Canvas, Palette.Straw, 0.15f * (n % 2)));
            k.Box(new Vector3(x, y, 0.064f), new Vector3(0.022f, 0.018f, 0.012f), Palette.Canvas);
        }

        /// <summary>mills.py's litwin: a small glazed window on a round or octagonal wall, its frame on <paramref name="R"/>'s outside
        /// (-y), dark by day and lit at night (#896).</summary>
        static void LitWin(HouseKit k, MeshBuilder mb, Vector3 c, R3 R, float w, float h, Color frame, float phase)
        {
            mb.lamp = Mathf.Repeat(phase, 1f); mb.emission = MeshBuilder.DayDark;
            k.Box(c, new Vector3(w, 0.008f, h), Palette.WindowGlass, R);
            mb.lamp = -1f; mb.emission = 0f;
            var off = R.Mul(new Vector3(0f, -0.003f, 0f));
            for (int du = -1; du <= 1; du += 2) k.Box(c + off + R.Mul(new Vector3(du * w / 2f, 0f, 0f)), new Vector3(0.01f, 0.01f, h + 0.01f), frame, R);
            k.Box(c + off + R.Mul(new Vector3(0f, 0f, h / 2f)), new Vector3(w + 0.016f, 0.01f, 0.01f), frame, R);
            k.Box(c + off + R.Mul(new Vector3(0f, 0f, -h / 2f - 0.004f)), new Vector3(w + 0.02f, 0.018f, 0.01f), frame, R);
        }

        /// <summary>mills.py's lamp: a lantern under an iron cap (lit at night like <see cref="Lantern"/>).</summary>
        static void MillLamp(HouseKit k, Vector3 c)
        {
            k.Box(c + new Vector3(0f, 0f, 0.022f), new Vector3(0.03f, 0.03f, 0.008f), Palette.Iron);
            k.LampBox(c, new Vector3(0.024f, 0.024f, 0.032f), Palette.Lamp);
        }

        /// <summary>mills.py's ridge_roof: a gable roof whose ridge runs front to back (the post mill's body, the smock's boat cap), with its
        /// gable-end triangles. Lifted so the corner posts and boards (up to 1.2 cm proud of the wall) stay under it (docs/tooling.md
        /// 2026-12-04, the houses' roof rule); the end triangles rise with it, so no slit opens under the verge.</summary>
        static void RidgeRoof(HouseKit k, float cx, float cy, float z0, float w, float d, float h, Color col, Color rim, float oh, float t, Color ends)
        {
            float lift = h / (w / 2f) * 0.012f;
            float hw = w / 2f + oh, y0 = cy - d / 2f - oh, y1 = cy + d / 2f + oh, zt = z0 + lift + h, ze = z0 + lift - h * oh / (w / 2f);
            for (int s = -1; s <= 1; s += 2)
            {
                var a = new Vector3(cx + s * hw, y0, ze); var b = new Vector3(cx, y0, zt);
                k.Thick(col, t, rim, a, new Vector3(a.x, y1, a.z), new Vector3(b.x, y1, b.z), b);
            }
            foreach (float yy in new[] { cy - d / 2f, cy + d / 2f })
            {
                var inside = new Vector3(cx, cy, z0 + h * 0.3f);
                k.Face(ends, inside, new Vector3(cx - w / 2f, yy, z0), new Vector3(cx + w / 2f, yy, z0), new Vector3(cx, yy, z0 + lift + h - 0.004f));
            }
        }

        /// <summary>mills.py's boards_h: weatherboards, horizontal boards across a face.</summary>
        static void BoardsH(HouseKit k, HBody b, int f, float z0, float z1, Color c0, Color c1, float step = 0.03f)
        {
            b.Face(f, out _, out _, out _, out float len);
            int n = Mathf.Max(1, (int)((z1 - z0) / step));
            for (int i = 0; i < n; i++) k.FBox(b, f, 0f, z0 + (i + 0.5f) * (z1 - z0) / n, len + 0.004f, (z1 - z0) / n * 0.86f, 0.005f, i % 2 == 0 ? c0 : c1);
        }

        // ---------------- the sails ----------------
        /// <summary>mills.py's sails: four common sails about <paramref name="hub"/> (script space) in the x-z plane, in front of it (-y): a
        /// stock, the cloth on its lattice, a hemlath and <paramref name="bars"/> bars, and the poll end on the windshaft; turned by
        /// <paramref name="turn"/> degrees about the script's y (the lot's z).</summary>
        static void Sails(HouseKit k, Vector3 hub, float L, float turn, Color frame, int bars, float wide, bool cloth = true)
        {
            k.Prism(hub + new Vector3(0f, 0.03f, 0f), 0.026f, 0.024f, 0.05f, 8, frame, R3.RY(turn) * R3.RX(90f), top: Palette.Iron); // turns with the sails
            for (int s = 0; s < 4; s++)
            {
                var R = R3.RY(turn + 90f * s);
                k.Box(hub + R.Mul(new Vector3(0f, -0.026f, L / 2f)), new Vector3(0.016f, 0.012f, L), frame, R);
                if (cloth) k.Box(hub + R.Mul(new Vector3(wide * 0.55f, -SailClothOut, L * 0.6f)), new Vector3(wide, 0.005f, L * 0.74f), Palette.Canvas, R); // #930: WindView hangs its own (MillCloth)
                k.Box(hub + R.Mul(new Vector3(wide * 1.08f, -0.032f, L * 0.6f)), new Vector3(0.008f, 0.008f, L * 0.76f), frame, R);
                for (int i = 0; i < bars; i++)
                    k.Box(hub + R.Mul(new Vector3(wide * 0.55f, -0.034f, L * (0.26f + 0.68f * i / (bars - 1)))), new Vector3(wide + 0.012f, 0.006f, 0.006f), frame, R);
            }
        }

        // ---------------- the post mill (village) ----------------
        /// <summary>mills.py post_mill, option 1: a weatherboarded body on an open trestle (four stone piers, crosstrees, quarter bars, the
        /// main post), its door at the back up the ladder, the tail pole at the back, the sacks and the miller's spot at the front corner.
        /// A: pale weathered oak and a tarred roof; C: tarred boards, a shingle roof and crossed finials on both gables.</summary>
        static void PostMill(HouseKit k, in MillSkin K, float phase, bool sails, float turn, bool bas = true, bool body = true)
        {
            if (bas) PostTrestle(k);
            if (!body) return;
            PostBody(k, K, phase, sails, turn);
        }

        /// <summary>#930: the post mill's base, which stays: the open trestle (four stone piers, crosstrees, quarter bars), the main post the
        /// body turns on, and the sacks at the front corner (the lot's door side, where the miller works).</summary>
        static void PostTrestle(HouseKit k)
        {
            const float zb0 = PostBodyY;
            foreach (var (x, y) in new[] { (-0.12f, 0f), (0.12f, 0f), (0f, -0.12f), (0f, 0.12f) })
                k.Box(new Vector3(x, y, 0.025f), new Vector3(0.05f, 0.05f, 0.05f), Mathf.Abs(x) > 0f ? Palette.RockLight : Palette.Stone);
            k.Box(new Vector3(0f, 0f, 0.065f), new Vector3(0.27f, 0.03f, 0.03f), Palette.Timber);
            k.Box(new Vector3(0f, 0f, 0.065f), new Vector3(0.03f, 0.27f, 0.03f), Palette.Timber);
            foreach (var (x, y) in new[] { (-0.11f, 0f), (0.11f, 0f), (0f, -0.11f), (0f, 0.11f) })
                Rod(k, new Vector3(x, y, 0.07f), new Vector3(x * 0.15f, y * 0.15f, 0.27f), 0.009f, Palette.Timber);
            k.Prism(new Vector3(0f, 0f, 0.05f), 0.022f, 0.02f, zb0 - 0.03f, 8, Palette.Timber);
            // the sack spot at the front corner (the lot's door side, where the miller works)
            Sack(k, -0.13f, -0.14f, 0);
            Sack(k, -0.085f, -0.15f, 1);
        }

        /// <summary>#930: the post mill's body, which turns on the post (B89.a): the buck and its roof, the door, the windshaft's head, the
        /// ladder up to the back door and the tail pole the miller pushes; the sails too when drawn in.</summary>
        static void PostBody(HouseKit k, in MillSkin K, float phase, bool sails, float turn)
        {
            const float bw = PostBodyW, bd = PostBodyD, zb0 = PostBodyY, bh = PostBodyH;
            // the body (the buck): weatherboarded, the door at the back, the windshaft through the front at the top
            var b = new HBody(0f, 0f, bw, bd);
            k.Box(new Vector3(0f, 0f, zb0 + bh / 2f), new Vector3(bw, bd, bh), K.body0);
            k.Box(new Vector3(0f, 0f, zb0 - 0.008f), new Vector3(bw + 0.03f, bd + 0.02f, 0.016f), Palette.Timber); // the sole under the floor
            foreach (int f in new[] { Front, Left, Right, Back }) BoardsH(k, b, f, zb0, zb0 + bh, K.body0, K.body1);
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                k.Box(new Vector3(sx * (bw / 2f + 0.003f), sy * (bd / 2f + 0.003f), zb0 + bh / 2f), new Vector3(0.016f, 0.016f, bh), Palette.Timber);
            RidgeRoof(k, 0f, 0f, zb0 + bh, bw, bd, 0.075f, K.roof, K.roofRim, 0.022f, 0.018f, K.body0);
            if (K.c) // crossed finials on both gables (the C longhouse's)
                foreach (float yy in new[] { -bd / 2f - 0.02f, bd / 2f + 0.02f })
                    for (int s = -1; s <= 1; s += 2)
                        k.Box(new Vector3(s * 0.022f, yy, zb0 + bh + 0.08f + 0.01f), new Vector3(0.012f, 0.01f, 0.07f), Palette.Timber, R3.RY(-35f * s));
            // a small window on the camera side: a shutter hole by day, lit at night (#896), its shutter swung back
            k.Lit(b, Left, -0.03f, zb0 + bh * 0.55f, 0.05f, 0.05f, 0.004f, Palette.ShutterHole, phase);
            k.FBox(b, Left, -0.03f - 0.045f, zb0 + bh * 0.55f, 0.035f, 0.05f, 0.008f, Palette.WoodLight);
            k.FBox(b, Back, 0f, zb0 + 0.075f, 0.07f, 0.14f, 0.006f, Palette.Door);
            k.Lit(b, Back, 0f, zb0 + DoorLineH / 2f, 0.06f, DoorLineH, 0.009f, Palette.ShutterHole, phase + 0.09f); // the warm line under the door at night
            MillLamp(k, new Vector3(-bw / 2f - 0.02f, bd / 2f - 0.03f, zb0 + 0.03f));
            // the windshaft head and the sails (the live box turns them on their own mesh: WindView)
            var hub = HubS(WindmillHub);
            k.Box(hub + new Vector3(0f, 0.03f, 0f), new Vector3(0.04f, 0.06f, 0.04f), Palette.Timber);
            if (sails) Sails(k, hub, PostSailLength, MillSailTurn + turn, Palette.Timber, 4, PostSailWide);
            // #924: the ladder up to the back door, steeper than the script's so its foot stays inside the lot
            float fy = PostLadderFoot.z;
            for (int s = -1; s <= 1; s += 2) Rod(k, new Vector3(s * 0.045f, bd / 2f, zb0), new Vector3(s * 0.05f, fy, 0f), 0.007f, Palette.WoodLight, 5);
            for (int i = 1; i <= PostLadderRungs; i++)
            {
                float u = i / (PostLadderRungs + 1f);
                k.Box(new Vector3(0f, bd / 2f + (fy - bd / 2f) * u, zb0 * (1f - u)), new Vector3(0.1f, 0.012f, 0.006f), Palette.WoodLight);
            }
            // #924: the tail pole, from under the body's back to the right-hand back corner, ending at hip height with a push bar (the miller
            // turns the whole mill into the wind with it: B89.a)
            var tail = new Vector3(PostTailEnd.x, PostTailEnd.z, PostTailEnd.y);
            Rod(k, new Vector3(0f, bd / 2f - 0.04f, zb0 - 0.02f), tail, 0.011f, Palette.Timber);
            k.Box(tail + new Vector3(0f, 0f, -0.004f), new Vector3(0.012f, 0.05f, 0.012f), Palette.Timber, R3.RZ(-40f));
        }

        // ---------------- the smock mill (town) ----------------
        /// <summary>mills.py smock_mill, option 1: a boarded octagon tapering on a stone foot, a low stage with rails and braces (under the
        /// sails' tips), a boat cap with the tail pole down to the stage's winch, glazed windows lit at night, the door under the stage.
        /// A: a tarred smock, a shingle cap; C: falu red with white corner posts, a tarred cap, white sail frames.</summary>
        static void SmockMill(HouseKit k, MeshBuilder mb, in MillSkin K, float phase, bool sails, float turn, bool bas = true, bool body = true)
        {
            const float zb = 0.1f, ztop = 0.62f, r0 = 0.15f, r1 = 0.1f, ph = Mathf.PI / 8f;
            if (body) SmockCap(k, K, sails, turn, ztop, ph);
            if (!bas) return;
            k.Prism(Vector3.zero, 0.165f, 0.16f, zb, 8, Palette.Stone, phase0: ph, top: Palette.RockLight); // the stone foot
            for (int i = 0; i < 8; i++)
            {
                float a = i * 0.785f + 0.39f;
                k.Box(new Vector3(Mathf.Cos(a) * 0.162f, Mathf.Sin(a) * 0.162f, 0.03f + (i % 2) * 0.04f), new Vector3(0.035f, 0.01f, 0.02f), Palette.RockDark, R3.RZ(a * Mathf.Rad2Deg + 90f));
            }
            for (int i = 0; i < 9; i++) // the smock's boards, in bands
            {
                float za = zb + (ztop - zb) * i / 9f, zz = zb + (ztop - zb) * (i + 1) / 9f;
                float ra = r0 + (r1 - r0) * i / 9f, rb = r0 + (r1 - r0) * (i + 1) / 9f;
                k.Prism(new Vector3(0f, 0f, za), ra, rb, zz - za, 8, i % 2 == 0 ? K.smock0 : K.smock1, cap: false, phase0: ph);
            }
            var corner = K.c ? K.trim : Palette.Timber;
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f + ph;
                Rod(k, new Vector3(Mathf.Cos(a) * r0, Mathf.Sin(a) * r0, zb), new Vector3(Mathf.Cos(a) * r1, Mathf.Sin(a) * r1, ztop), 0.006f, corner, 4);
            }
            // the low stage, where the miller sets the cloths (the sails' tips come down to 0.19); #924: its corners at 0.19, inside the lot
            const float zs = SmockStageY, sr = SmockStageR;
            k.Prism(new Vector3(0f, 0f, zs), sr, sr, 0.014f, 8, Palette.Timber, phase0: ph, top: Palette.WoodLight, bottom: true);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f + ph, c = Mathf.Cos(a), s = Mathf.Sin(a);
                k.Box(new Vector3(c * (sr - 0.003f), s * (sr - 0.003f), zs + 0.03f), new Vector3(0.008f, 0.008f, 0.05f), Palette.Timber);
                Rod(k, new Vector3(c * 0.13f, s * 0.13f, zs + 0.13f), new Vector3(c * (sr - 0.005f), s * (sr - 0.005f), zs), 0.005f, Palette.Timber, 4);
            }
            k.Prism(new Vector3(0f, 0f, zs + 0.05f), sr, sr, 0.008f, 8, Palette.Timber, cap: false, phase0: ph);
            // the door under the stage, lit windows up the front and one on the camera side
            k.Box(new Vector3(0f, -0.152f, 0.075f), new Vector3(0.065f, 0.012f, 0.15f), Palette.Door);
            k.Box(new Vector3(0f, -0.156f, 0.155f), new Vector3(0.085f, 0.01f, 0.014f), K.c ? K.trim : Palette.Timber);
            int n = 0;
            foreach (float z in new[] { 0.3f, 0.46f })
            {
                float r = r0 + (r1 - r0) * (z - zb) / (ztop - zb);
                LitWin(k, mb, new Vector3(0f, -r * 0.924f - 0.004f, z), R3.RX(-5f), 0.036f, 0.045f, K.trim, phase + 0.17f * n++);
            }
            LitWin(k, mb, new Vector3(-0.125f * 0.924f - 0.003f, 0f, 0.36f), R3.RZ(-90f), 0.034f, 0.042f, K.trim, phase + 0.3f);
            MillLamp(k, new Vector3(-0.06f, -0.163f, 0.13f));
            k.Prism(new Vector3(-0.01f, 0.152f, zs + 0.03f), 0.022f, 0.022f, 0.01f, 10, Palette.Timber, R3.RY(90f), top: Palette.WoodLight); // the winch
            // the sacks at the front corner, under the stage (the lot's door side)
            Sack(k, -0.15f, -0.14f, 0);
            Sack(k, -0.112f, -0.157f, 1);
        }

        /// <summary>#930: the smock mill's cap, which turns on the smock (B89.a.3): the boat cap and its roof, the windshaft's head and the
        /// tail pole down to the stage's back rail (early smocks were luffed by hand, before fantails); the sails too when drawn in. The winch
        /// stays on the stage: a turned cap's pole ends on the rail beside it.</summary>
        static void SmockCap(HouseKit k, in MillSkin K, bool sails, float turn, float ztop, float ph)
        {
            const float zs = SmockStageY, sr = SmockStageR;
            k.Prism(new Vector3(0f, 0f, ztop), 0.115f, 0.115f, 0.02f, 8, Palette.Timber, phase0: ph);
            RidgeRoof(k, 0f, 0f, ztop + 0.02f, 0.2f, 0.25f, 0.1f, K.cap, K.capRim, 0.015f, 0.018f, K.cap);
            var hub = HubS(TowerHub);
            k.Box(hub + new Vector3(0f, 0.035f, 0f), new Vector3(0.045f, 0.07f, 0.045f), Palette.Timber);
            // #924: the pole ends on the stage's back rail (the script's ran 0.03 past the lot), the winch on the stage inside it
            float back = sr * 0.924f - 0.006f;
            Rod(k, new Vector3(0f, 0.12f, ztop + 0.02f), new Vector3(0f, back, zs + 0.054f), 0.009f, Palette.Timber);
            for (int s = -1; s <= 1; s += 2) Rod(k, new Vector3(s * 0.03f, 0.12f, ztop + 0.02f), new Vector3(0f, back - 0.01f, zs + 0.15f), 0.005f, Palette.Timber, 4);
            if (sails) Sails(k, hub, SmockSailLength, MillSailTurn - SmockSailTurnLess + turn, K.sailFrameTown, 5, SmockSailWide);
        }

        // ---------------- the watermill (both eras, both leans) ----------------
        /// <summary>The watermill's lot (Encyclopedia: 0.44-0.48 x 0.38-0.42), drawn from mills.py's watermill_A: the owner chose the A undershot
        /// design for both sets (decisions.md 2026-12-07). A: a fieldstone ground floor, tarred weatherboards, red peg tiles; C: the same in
        /// falu red with white corners and white-framed windows, a shingle roof. The town's mill has the lucam (the sack hoist's hood) and
        /// glass; the village's (no box makes one today) is plainer: shingles and shutter holes (research 24 §4.3: no tile in a village).
        /// The wheel is face-on at the front, static (the stream's: WindView turns only sails).</summary>
        public static void WatermillLook(MeshBuilder mb, PieceData p) => DrawWatermill(mb, p.era == Era.Town, p.houseSet, p.w, p.d, p.seed);

        /// <summary>The watermill drawing's bounds in the script's space at scale 1 (x across, y front to back), measured offline
        /// (Tools/HouseBench mills): the fit centres them on the lot.</summary>
        const float WmX0 = -0.263f, WmX1 = 0.235f, WmY0 = -0.193f, WmY1 = 0.22f;

        public static void DrawWatermill(MeshBuilder mb, bool town, HouseSet set, float w, float d, int seed)
        {
            if (w <= 0f) w = 0.46f;
            if (d <= 0f) d = 0.4f;
            float s = Mathf.Min(1f, Mathf.Min((w - 0.008f) / (WmX1 - WmX0), (d - 0.008f) / (WmY1 - WmY0)));
            var saved = mb.M;
            var m = Matrix4x4.identity; // a scale and a shift, the drawing's middle on the lot's (no TRS: the offline bench runs without the engine)
            m.m00 = s; m.m11 = s; m.m22 = s; m.m03 = -(WmX0 + WmX1) / 2f * s; m.m23 = -(WmY0 + WmY1) / 2f * s;
            mb.M = saved * m;
            var kit = new HouseKit(mb, seed, Phase(seed));
            Watermill(kit, SkinOf(set), town);
            kit.FlushFrames();
            mb.M = saved;
        }

        static void Watermill(HouseKit k, in MillSkin K, bool town)
        {
            const float w = 0.4f, d = 0.26f, g = 0.16f, u = 0.14f, cy = 0.04f;
            var rng = new System.Random(21);
            float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
            var b = new HBody(0f, cy, w, d);
            k.Box(new Vector3(0f, cy, g / 2f), new Vector3(w, d, g), Palette.Stone);
            for (int i = 0; i < 7; i++) k.FBox(b, Front, R(-w / 2f + 0.04f, w / 2f - 0.04f), R(0.03f, g - 0.03f), 0.04f, 0.022f, 0.002f, i % 2 == 0 ? Palette.RockDark : Palette.RockLight);
            for (int i = 0; i < 4; i++) k.FBox(b, Left, R(-d / 2f + 0.04f, d / 2f - 0.04f), R(0.03f, g - 0.03f), 0.04f, 0.022f, 0.002f, i % 2 == 0 ? Palette.RockDark : Palette.RockLight);
            var bu = new HBody(0f, cy, w + 0.01f, d + 0.01f);
            k.Box(new Vector3(0f, cy, g + u / 2f), new Vector3(w + 0.01f, d + 0.01f, u), K.upper0);
            foreach (int f in new[] { Front, Left, Right, Back }) BoardsH(k, bu, f, g, g + u, K.upper0, K.upper1, 0.028f);
            if (K.c) // set C: white corner posts on the red boards (the C town houses')
                for (int sx = -1; sx <= 1; sx += 2)
                    for (int sy = -1; sy <= 1; sy += 2)
                        k.Box(new Vector3(sx * (w / 2f + 0.011f), cy + sy * (d / 2f + 0.011f), g + u / 2f), new Vector3(0.02f, 0.02f, u), Palette.Plaster);
            const float ze = g + u, rh = 0.2f;
            Color roof = town ? K.wroof : MShingle, roofDark = town ? K.wroofDark : MShingleDark;
            k.GableEnds(0f, cy, ze, w + 0.01f, d + 0.01f, rh, K.upper0);
            k.Gable(0f, cy, ze, w + 0.01f, d + 0.01f, rh, roof, oh: 0.045f, ohx: 0.03f, t: 0.028f, rim: roofDark, nseg: town ? 6 : 3, nx: 3, bands: new[] { roof, roofDark });
            // (the script's ridge tiles sat under the lifted roof and never showed: left out, docs/tooling.md 2026-12-04)
            var win = town ? (K.c ? HouseKit.Win.White : HouseKit.Win.Glazed) : HouseKit.Win.Hole;
            if (town)
            {
                // the lucam: the sack hoist's hood on the front, its little door
                k.Box(new Vector3(-0.1f, -d / 2f + cy - 0.04f, ze + 0.02f), new Vector3(0.09f, 0.08f, 0.1f), K.upper0);
                RidgeRoof(k, -0.1f, -d / 2f, ze + 0.07f, 0.09f, 0.09f, 0.045f, roof, roofDark, 0.01f, 0.012f, K.upper0);
                k.FBox(bu, Front, -0.1f, ze - 0.01f, 0.045f, 0.06f, 0.05f, Palette.Door);
            }
            k.Window(bu, Front, 0.1f, g + 0.07f, 0.06f, 0.06f, win);
            k.Window(b, Front, -0.12f, 0.09f, 0.06f, 0.055f, win);
            k.Window(bu, Left, 0.06f, g + 0.07f, 0.05f, 0.05f, win);
            k.BackWindow(bu, 0f, g + 0.07f, 0.05f, 0.05f, win); // the house rule: a small window on the back (owner 2026-12-06)
            k.Door(b, Left, -0.04f, 0.09f, 0.15f, HouseKit.DoorKind.Plank, 0f, line: !town);
            MillLamp(k, new Vector3(-w / 2f - 0.02f, -0.02f, 0.17f));
            // the undershot wheel: its axle along y, the wheel face-on to the camera, its paddles dipping into the leat
            var c = new Vector3(0.09f, -d / 2f + cy - 0.06f, 0.12f);
            var RA = R3.RX(90f);
            const float r = 0.13f;
            foreach (float yy in new[] { -0.025f, 0.025f })
            {
                k.Prism(c + new Vector3(0f, yy - 0.006f, 0f), r, r, 0.012f, 14, Palette.Timber, RA, cap: false);
                k.Prism(c + new Vector3(0f, yy - 0.006f, 0f), r - 0.02f, r - 0.02f, 0.012f, 14, Palette.Timber, RA, cap: false);
            }
            for (int i = 0; i < 12; i++)
            {
                float a = i * 30f * Mathf.Deg2Rad;
                k.Box(c + new Vector3(Mathf.Cos(a) * (r - 0.005f), 0f, Mathf.Sin(a) * (r - 0.005f)), new Vector3(0.012f, 0.06f, 0.045f), Palette.WoodLight, R3.RY(-i * 30f));
                if (i % 3 == 0) k.Box(c + new Vector3(Mathf.Cos(a) * r / 2f, 0f, Mathf.Sin(a) * r / 2f), new Vector3(r, 0.014f, 0.012f), Palette.Timber, R3.RY(-i * 30f));
            }
            k.Prism(c + new Vector3(0f, 0.07f, 0f), 0.016f, 0.016f, 0.1f, 8, Palette.Iron, RA);
            // the sacks by the door on the left gable (the camera side), kept inside the lot
            Sack(k, -w / 2f - 0.035f, 0.08f, 0);
            Sack(k, -w / 2f - 0.035f, 0.13f, 1);
        }
    }
}
