using AquariumCiv.Sim;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// #861 step 2b (branch vs/861-step2b-townhouses, for the owner to compare): one narrow house of a terrace on a square
    /// (Sim.Settle.LotKind.Terrace; a row is 2 or 3 of these side by side, each its own Home piece, so every home use finds its door). Drawn
    /// in the house style and palette of <see cref="House"/>: stone footing, plaster walls with timber posts and bands, a gable roof along
    /// the front, one door and one window on the ground floor, an upper window on a second storey. The houses share their side walls: a
    /// house's walls and roof run the full width of its lot (no overhang at a shared side), only a row's two ends get the footing's lip, the
    /// roof's overhang, the gable's side window. Each house varies by its seed: one or two storeys (the row's roofline steps), the roof's
    /// pitch, terracotta or slate, the plaster's shade. Door and window sit where the home uses look for them (CampLife.HomeFront:
    /// the door at +0.18 of the width, the window at -0.2). Every size [est].
    /// </summary>
    public static partial class Pieces
    {
        /// <summary>A terrace house's <see cref="PieceData.variant"/>: <see cref="TerraceUnit"/> plus 1 when the row ends at its left (local
        /// -x) and 2 when it ends at its right.</summary>
        public const int TerraceUnit = 10, TerraceLeftEnd = 1, TerraceRightEnd = 2;

        public static bool IsTerraceHouse(PieceData p) => p.kind == PieceKind.Home && p.variant >= TerraceUnit && p.era != Era.Camp;

        /// <summary>[est] the terrace door (narrower than a cottage's 0.1 u) and the ground-floor window.</summary>
        public const float TerraceDoorW = 0.06f, TerraceDoorH = 0.16f, TerraceWindowW = 0.045f;

        public static void TerraceHouse(MeshBuilder mb, PieceData p)
        {
            float w = p.w, d = p.d;
            int ends = p.variant - TerraceUnit;
            bool left = (ends & TerraceLeftEnd) != 0, right = (ends & TerraceRightEnd) != 0;
            int storeys = p.storeys > 0 ? p.storeys : 2;
            float hd = Mathf.Min(d * 0.9f, 0.32f);
            float wallH = storeys > 1 ? 0.2f : 0.27f;
            float roofH = Mathf.Clamp(hd * 0.62f, 0.16f, 0.26f) * (0.85f + 0.3f * Land.Hash3(p.seed, 41, 5));
            var wall = TerraceWall(p.seed);
            var roof = Land.Hash3(p.seed, 5, 9) < 0.55f ? Palette.Terracotta : Palette.Slate;
            float cz = -d / 2f + 0.02f + hd / 2f, fz = cz - hd / 2f; // the house's middle and its front wall (CampLife.HomeFront's frontZ)
            float lx = -w / 2f, rx = w / 2f; // the shared sides run to the lot's edge
            float lip = 0.025f;

            // footing: a lip all round only where the row ends
            float fl = lx - (left ? lip : 0f), fr = rx + (right ? lip : 0f);
            mb.Box(new Vector3((fl + fr) / 2f, 0.05f, cz), new Vector3(fr - fl, 0.1f, hd + 0.05f), Palette.Stone);
            float y0 = 0.1f, hw = w * 0.92f; // hw: the width the home uses measure the door and window by
            float phase = Phase(p.seed);
            for (int s = 0; s < storeys; s++)
            {
                var c = new Vector3(0f, y0 + wallH / 2f, cz);
                mb.Box(c, new Vector3(w, wallH, hd), s == 0 ? wall : Color.Lerp(wall, Palette.PlasterWarm, 0.4f));
                // timber: a post at each front corner (two houses' posts meet on a shared side), a band under the eaves of each storey
                foreach (float x in new[] { lx + 0.012f, rx - 0.012f })
                {
                    mb.Box(new Vector3(x, y0 + wallH / 2f, fz - 0.004f), new Vector3(0.024f, wallH, 0.02f), Palette.Timber);
                    mb.Box(new Vector3(x, y0 + wallH / 2f, fz + hd + 0.004f), new Vector3(0.024f, wallH, 0.02f), Palette.Timber);
                }
                mb.Box(new Vector3(0f, y0 + wallH - 0.015f, fz - 0.003f), new Vector3(w, 0.03f, 0.012f), Palette.Timber);
                float wy = y0 + wallH * 0.6f;
                mb.emission = 0.35f;
                mb.lamp = Mathf.Repeat(phase + s * 0.17f, 1f);
                if (s == 0) mb.Box(new Vector3(-hw * 0.2f, wy, fz - 0.006f), new Vector3(TerraceWindowW, 0.065f, 0.012f), Palette.WindowLit);
                else mb.Box(new Vector3(0f, wy, fz - 0.006f), new Vector3(0.05f, 0.06f, 0.012f), Palette.WindowLit);
                // a side window only in a row's end wall (the others are shared)
                if (left) mb.Box(new Vector3(lx - 0.006f, wy, cz), new Vector3(0.012f, 0.06f, 0.06f), Palette.WindowLit);
                if (right) mb.Box(new Vector3(rx + 0.006f, wy, cz), new Vector3(0.012f, 0.06f, 0.06f), Palette.WindowLit);
                mb.emission = 0f;
                mb.lamp = -1f;
                if (s == 0) mb.Box(new Vector3(-hw * 0.2f, wy - 0.042f, fz - 0.012f), new Vector3(TerraceWindowW + 0.02f, 0.012f, 0.02f), Palette.Timber); // sill
                y0 += wallH;
            }
            // the roof: two pitched slabs along the front, overhanging front and back; at the sides only where the row ends
            float top = y0, oh = 0.05f, half = hd / 2f + oh;
            float rl = lx - (left ? 0.04f : 0f), rr = rx + (right ? 0.04f : 0f);
            float slope = Mathf.Sqrt(half * half + roofH * roofH), ang = Mathf.Atan2(roofH, half) * Mathf.Rad2Deg;
            for (int s = -1; s <= 1; s += 2)
                mb.Box(new Vector3((rl + rr) / 2f, top + roofH / 2f, cz + s * half / 2f), new Vector3(rr - rl, 0.03f, slope), roof, Quaternion.Euler(s * ang, 0, 0), true);
            // the gables (seen where the row ends, or above a lower neighbour)
            foreach (int s in new[] { -1, 1 })
            {
                float x = s < 0 ? lx : rx;
                var a = new Vector3(x, top, cz - hd / 2f); var b = new Vector3(x, top + roofH * (hd / 2f) / half, cz); var c = new Vector3(x, top, cz + hd / 2f);
                if (s > 0) mb.Tri(a, b, c, wall); else mb.Tri(c, b, a, wall);
            }
            // the door, at +0.18 of the width like every home's (CampLife.HouseDoor)
            mb.Box(new Vector3(hw * 0.18f, 0.1f + TerraceDoorH / 2f, fz - 0.006f), new Vector3(TerraceDoorW, TerraceDoorH, 0.012f), Palette.Door);
            // a little chimney on some, at the back of the ridge
            if (Land.Hash3(p.seed, 43, 7) < 0.4f)
                mb.Box(new Vector3(-w * 0.18f, top + roofH * 0.8f, cz + hd * 0.18f), new Vector3(0.045f, roofH * 0.8f, 0.045f), Palette.Stone);
        }

        /// <summary>The plaster's shade per house: the two plasters and a warm pink (the plaster with a little terracotta).</summary>
        static Color TerraceWall(int seed)
        {
            float h = Land.Hash3(seed, 6, 2);
            return h < 0.34f ? Palette.PlasterWarm : h < 0.67f ? Palette.Plaster : Color.Lerp(Palette.PlasterWarm, Palette.Terracotta, 0.18f);
        }
    }
}
