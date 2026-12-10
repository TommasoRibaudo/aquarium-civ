using System;

namespace AquariumCiv.Life
{
    /// <summary>#878 (B91, owner 2026-12-09: smokehouse B and tannery B, animation-specs.md B91.11): the named spots on the town's smokehouse
    /// and tannery, shared by the planner (where the work goes, <see cref="PlaceKind.Smokehouse"/> / <see cref="PlaceKind.Tannery"/>, the
    /// place index = the spot) and the beats (View/Beats). Pure geometry in the lot's own frame, in the design's units: x right, z back, the
    /// front (the door side, the camera side) is -z, on the design lot <see cref="DesignW"/> x <see cref="DesignD"/> (smoketan.py's, the
    /// lumber mill's 0.6 x 0.5 x 0.77). A lot of another size draws the design at <see cref="Scale"/> about its middle (View/PiecesSmokeTan.cs),
    /// so a spot is (x, z) x Scale from the lot's middle, then turned by the lot's yaw (<see cref="ToBox"/>).
    /// Each spot is where a person stands (<c>x, z</c>), the point they face (<c>lookX, lookZ</c>), and the height of the thing they work at
    /// (<c>h</c>: a tray, a vat's rim, a rod).</summary>
    public static class SmokeTanSpots
    {
        public const float DesignW = 0.46f, DesignD = 0.40f;

        /// <summary>The design's scale on a w x d lot (the piece and the spots share it).</summary>
        public static float Scale(float w, float d) => Math.Min(w / DesignW, d / DesignD);

        /// <summary>One spot: stand at (x, z), face (lookX, lookZ), the thing's height h (design units, lot frame, front = -z).</summary>
        public readonly struct Spot
        {
            public readonly float x, z, lookX, lookZ, h;
            public Spot(float x, float z, float lookX, float lookZ, float h) { this.x = x; this.z = z; this.lookX = lookX; this.lookZ = lookZ; this.h = h; }
        }

        // ---------------------------------------------------------------- the smokehouse (B: the chimney smokehouse)
        /// <summary>The smokehouse's spots (B91.11). The place index of <see cref="PlaceKind.Smokehouse"/> is the spot's int (-1 = the door).</summary>
        public enum Smoke
        {
            /// <summary>Before the hut's plank door (front, left of the chimney).</summary>
            Door,
            /// <summary>Before the hearth hatch on the chimney's front: hang the rods (a.4), feed the hearth (a.5, the fire at h 0.04), check
            /// (a.6), take down (a.7), the meat (a.8). The rods hang 0.11 / 0.14 / 0.17 up (h = the middle one).</summary>
            Hatch,
            /// <summary>Behind the fish table, facing the camera: split (a.2), salt by hand (a.3).</summary>
            Table,
            /// <summary>The fish basket at the table's foot (a.1's carry ends here, a.7's take-down basket).</summary>
            Basket,
            /// <summary>Beside the salt barrel (a.3's other way: the split fish into the brine).</summary>
            SaltBarrel,
            /// <summary>Before the alder logs (a.5's fuel: pick up one log).</summary>
            Logs,
            /// <summary>Before the slatted lean-to on the left: the berry trays at 0.04 / 0.08 / 0.12 (a.9, no ladder).</summary>
            Loft,
            /// <summary>The bench at the chimney's foot, its right side (b.3's warm wall; b.4's sitter): the first of two seats, facing +x.</summary>
            WarmBench,
            /// <summary>The empty rods leaning on the hut's front wall (B91.e: the fish rack's bar becomes a rod here).</summary>
            Rods,
            /// <summary>The chimney's top (h ~0.62): the smoke's puffs rise from here (x, z = the chimney's middle; look = the same).</summary>
            ChimneyTop,
            /// <summary>The second seat on the warm bench.</summary>
            WarmBench2,
        }

        /// <summary>The tannery's spots (B91.11). The place index of <see cref="PlaceKind.Tannery"/> is the spot's int (-1 = the door).</summary>
        public enum Tan
        {
            /// <summary>Before the house's door (c.7 and c.8 go in here: the hides reappear on the loft's rail).</summary>
            Door,
            /// <summary>Beside the lime vat (front right, the bigger, mud-topped one): c.1 drop the hide in, c.2 stir, c.3 lift; d.2's peek.</summary>
            VatLime,
            /// <summary>Beside the bark vat (behind it, ember-brown): c.5's bark goes in here (no pit, no tread).</summary>
            VatBark,
            /// <summary>At the beam's high end under its little roof, facing down the slope: c.4 scrape (Jost Amman's pose).</summary>
            Beam,
            /// <summary>The bench by the door, facing the camera: d.8 (and d.6's break: B has no bark heap to sit on), the first of two seats.</summary>
            Bench,
            /// <summary>The heap of bark slabs (front left): c.5 pick up an armful.</summary>
            BarkHeap,
            /// <summary>The loft's rail over the front (h ~0.425): where a stretched hide reappears (c.7, a step the camera does not see).</summary>
            LoftRail,
            /// <summary>The second seat on the bench.</summary>
            Bench2,
        }

        public static Spot Of(Smoke s) => s switch
        {
            Smoke.Door => new Spot(-0.075f, -0.065f, -0.075f, -0.02f, 0.18f),
            Smoke.Hatch => new Spot(0.125f, -0.08f, 0.125f, -0.01f, 0.14f),
            Smoke.Table => new Spot(0.02f, -0.07f, 0.02f, -0.12f, 0.074f),
            Smoke.Basket => new Spot(0.1f, -0.15f, 0.07f, -0.17f, 0.03f),
            Smoke.SaltBarrel => new Spot(-0.075f, -0.12f, -0.12f, -0.12f, 0.074f),
            Smoke.Logs => new Spot(0.13f, -0.175f, 0.175f, -0.13f, 0.05f),
            Smoke.Loft => new Spot(-0.175f, -0.045f, -0.175f, 0.04f, 0.08f),
            Smoke.WarmBench => new Spot(0.209f, 0.03f, 0.3f, 0.03f, 0.045f), // #878 tier: the seats 0.07 apart (0.05 put two sitters in one spot)
            Smoke.WarmBench2 => new Spot(0.209f, 0.10f, 0.3f, 0.10f, 0.045f),
            Smoke.Rods => new Spot(-0.09f, -0.07f, -0.09f, -0.03f, 0.16f),
            _ => new Spot(0.125f, 0.065f, 0.125f, 0.065f, 0.62f), // ChimneyTop
        };

        public static Spot Of(Tan s) => s switch
        {
            Tan.Door => new Spot(-0.012f, -0.09f, -0.012f, -0.05f, 0.18f),
            Tan.VatLime => new Spot(0.09f, -0.13f, 0.15f, -0.13f, 0.06f),
            Tan.VatBark => new Spot(0.11f, -0.035f, 0.165f, -0.035f, 0.055f),
            Tan.Beam => new Spot(0.218f, 0.142f, 0.1f, 0.07f, 0.085f),
            Tan.Bench => new Spot(-0.14f, -0.1f, -0.14f, -0.2f, 0.045f),
            Tan.Bench2 => new Spot(-0.085f, -0.1f, -0.085f, -0.2f, 0.045f),
            Tan.BarkHeap => new Spot(-0.175f, -0.175f, -0.175f, -0.12f, 0.03f),
            _ => new Spot(-0.072f, -0.072f, -0.072f, -0.072f, 0.425f), // LoftRail
        };

        /// <summary>A lot-frame design point (x, z) on a lot centred at (lotX, lotZ) turned by <paramref name="yawDeg"/>, w x d: the box's
        /// point (SimLayout.Local's turn: local x → (cos, −sin), local z → (sin, cos), after <see cref="Scale"/>).</summary>
        public static void ToBox(float lotX, float lotZ, float yawDeg, float w, float d, float x, float z, out float bx, out float bz)
        {
            float k = Scale(w, d), r = yawDeg * (float)(Math.PI / 180.0), c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            x *= k; z *= k;
            bx = lotX + x * c + z * s;
            bz = lotZ - x * s + z * c;
        }
    
        /// <summary>The inverse of <see cref="ToBox"/>: a box point in the lot's design frame (x right, z back).</summary>
        public static void FromBox(float lotX, float lotZ, float yawDeg, float w, float d, float bx, float bz, out float x, out float z)
        {
            float k = Scale(w, d), r = yawDeg * (float)(Math.PI / 180.0), c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            float dx = bx - lotX, dz = bz - lotZ;
            x = (dx * c - dz * s) / k;
            z = (dx * s + dz * c) / k;
        }

        // ---------------- tester 2026-12-10: nobody walks through the walls ----------------
        /// <summary>The walls' footprint in the lot's design frame (x0, z0, x1, z1): the smokehouse's hut and hearth block together
        /// (PiecesSmokeTan.SmokehouseB), the tanner's house (TanneryB). Walks between the spots go round it (<see cref="Around"/>).</summary>
        public static readonly float[] SmokeBody = { -0.145f, -0.02f, 0.2f, 0.16f }, TanBody = { -0.197f, -0.05f, 0.053f, 0.14f };
        /// <summary>How far off the walls a walk round them keeps (design units: a doll's shoulder and a little).</summary>
        public const float BodyMargin = 0.022f;

        /// <summary>The corners (lot frame) a walk from a to b takes round <paramref name="body"/>: none when the straight line keeps out
        /// of it, else one or two of its corners pushed out by <see cref="BodyMargin"/>, the shorter way.</summary>
        public static int Around(float[] body, float ax, float az, float bx, float bz, out float c1x, out float c1z, out float c2x, out float c2z)
        {
            c1x = c1z = c2x = c2z = 0f;
            const float shrink = 0.004f; // a line grazing the wall's face is not through it
            float x0 = body[0] + shrink, z0 = body[1] + shrink, x1 = body[2] - shrink, z1 = body[3] - shrink;
            if (!Crosses(x0, z0, x1, z1, ax, az, bx, bz)) return 0;
            float m = BodyMargin;
            var cx = new[] { body[0] - m, body[2] + m, body[2] + m, body[0] - m };
            var cz = new[] { body[1] - m, body[1] - m, body[3] + m, body[3] + m }; // round the rectangle: 0 front-left, 1 front-right, 2 back-right, 3 back-left
            float best = float.MaxValue; int n = 0;
            for (int i = 0; i < 4; i++)
            {
                if (Crosses(x0, z0, x1, z1, ax, az, cx[i], cz[i]) || Crosses(x0, z0, x1, z1, cx[i], cz[i], bx, bz)) continue;
                float len = Len(ax, az, cx[i], cz[i]) + Len(cx[i], cz[i], bx, bz);
                if (len < best) { best = len; n = 1; c1x = cx[i]; c1z = cz[i]; }
            }
            for (int i = 0; i < 4; i++)
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    int j = (i + dir + 4) % 4;
                    if (Crosses(x0, z0, x1, z1, ax, az, cx[i], cz[i]) || Crosses(x0, z0, x1, z1, cx[j], cz[j], bx, bz)) continue;
                    float len = Len(ax, az, cx[i], cz[i]) + Len(cx[i], cz[i], cx[j], cz[j]) + Len(cx[j], cz[j], bx, bz);
                    if (len < best - 1e-5f) { best = len; n = 2; c1x = cx[i]; c1z = cz[i]; c2x = cx[j]; c2z = cz[j]; }
                }
            return n;
        }

        static float Len(float ax, float az, float bx, float bz) => (float)Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az));

        /// <summary>Does the segment a-b pass through the open rectangle (Liang-Barsky)?</summary>
        public static bool Crosses(float x0, float z0, float x1, float z1, float ax, float az, float bx, float bz)
        {
            float t0 = 0f, t1 = 1f, dx = bx - ax, dz = bz - az;
            bool Clip(float p, float q)
            {
                if (Math.Abs(p) < 1e-9f) return q > 0f;
                float r = q / p;
                if (p < 0f) { if (r > t1) return false; if (r > t0) t0 = r; }
                else { if (r < t0) return false; if (r < t1) t1 = r; }
                return true;
            }
            return Clip(-dx, ax - x0) && Clip(dx, x1 - ax) && Clip(-dz, az - z0) && Clip(dz, z1 - az) && t1 - t0 > 1e-4f;
        }
    }
}
