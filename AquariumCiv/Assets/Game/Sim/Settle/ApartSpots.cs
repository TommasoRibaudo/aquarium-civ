using System;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>
    /// Where the camp of a group that lives apart (#231) may stand: pure, on the site map. Moved here from Life/ApartLife (#404) so the sim
    /// places the gift tower by the camp the view draws (a shore family's camp keeps to the shore). <c>ApartLife</c> forwards to it.
    /// </summary>
    public static class ApartSpots
    {
        /// <summary>Box units: the camp's reach (fire, shelter, a rack or a boat, and the people round them) that must stay clear.</summary>
        public const float Footprint = 0.3f;
        /// <summary>Box units: a nudged camp keeps this far from the glass, so it isn't lost behind the side panes and the frame.</summary>
        public const float GlassMargin = 0.75f;
        /// <summary>Box units: a nudged camp looks first this far or more from the settlement's green (apart, not its outskirts).</summary>
        public const float AwayFromGreen = 1.4f;

        /// <summary>A cell the camp may cover: dry, no lot or yard ring, no path (a trail or more, or laid), not the green, commons or yard,
        /// not a rock, and not hard against the glass.</summary>
        public static bool CellFree(SiteMap map, int c)
        {
            if (c < 0) return false;
            int i = SiteMap.I(c), j = SiteMap.J(c);
            if (i < 2 || j < 2 || i >= SiteMap.NX - 2 || j >= SiteMap.NZ - 2) return false;
            if (map.Water(c) || map.Reserved(c)) return false; // #418: never on the thicket
            if (map.lot != null && map.lot[c] != 0) return false;
            if (map.ring != null && map.ring[c] != 0) return false;
            if (map.wear != null && map.wear[c] >= PathNet.TTrail) return false;
            const byte block = SiteMap.FLaid | SiteMap.FGreen | SiteMap.FCommons | SiteMap.FYard | SiteMap.FRock;
            return (map.flags[c] & block) == 0;
        }

        /// <summary>Box units: the camp's own clearing: no tree within this of the fire (a camp under the canopy can't be seen).</summary>
        public const float Clearing = 0.4f;
        /// <summary>Box units: the clearing reaches this much further towards the front glass, where the Keeper looks from.</summary>
        public const float FrontView = 0.35f;

        /// <summary>A camp can stand at (x, z): every cell within <paramref name="r"/> is free (<see cref="CellFree"/>), no wood within
        /// <see cref="Clearing"/> (a camp under the canopy can't be seen), and not within <see cref="GlassMargin"/> of the glass (seen through
        /// the side panes and the frame, it's lost).</summary>
        public static bool FootprintFree(SiteMap map, float x, float z, float r = Footprint, bool waterOk = false, bool[] avoid = null, float avoidR = Footprint)
        {
            if (Math.Abs(x) > Terrain.HX - GlassMargin || !Terrain.InZ(z, GlassMargin)) return false;
            float reach = Math.Max(r, Clearing + FrontView);
            int n = (int)Math.Ceiling(reach / SiteMap.Cell);
            for (int dj = -n; dj <= n; dj++)
                for (int di = -n; di <= n; di++)
                {
                    float px = x + di * SiteMap.Cell, pz = z + dj * SiteMap.Cell;
                    float d2 = (px - x) * (px - x) + (pz - z) * (pz - z);
                    int c = SiteMap.CellAt(px, pz);
                    if (avoid != null && c >= 0 && avoid[c] && d2 <= avoidR * avoidR + 1e-6f) return false; // #539: where the pond will be
                    if (d2 <= r * r + 1e-6f && !CellFree(map, c) && !(waterOk && c >= 0 && map.pond[c])) return false; // a shore camp's water side is its own
                    if (c < 0 || !map.Forest(c)) continue;
                    if (d2 <= Clearing * Clearing + 1e-6f) return false;
                    // nor between it and the Keeper: the box is looked at from its front (-z), and a tree there hides the camp
                    float fz = pz - (z - FrontView);
                    if ((px - x) * (px - x) + fz * fz <= Clearing * Clearing + 1e-6f) return false;
                }
            return true;
        }

        /// <summary>Where the camp is drawn: its home spot while that is clear, else the nearest clear cell centre (<paramref name="moved"/>
        /// says so; the nearest anywhere in the box). No map (settling off), or nowhere
        /// clear at all: the spot as it is.</summary>
        public static (float x, float z) FreeSpot(SiteMap map, float x, float z, out bool moved, float r = Footprint, bool shore = false, bool[] avoid = null, float avoidR = Footprint)
        {
            moved = false;
            if (map == null) return (x, z);
            // #404: a shore family lives by the water (their boat goes out from there). Their spot sat next to the pond, so its footprint
            // always took a water cell and the camp was nudged inland, away from the water, for good. While the pond has water they keep
            // to a dry spot with water within ShoreReach, the water side counting as clear.
            if (shore && AnyPond(map))
            {
                if (ShoreFree(map, x, z, r, avoid, avoidR)) return (x, z);
                for (int pass = 0; pass < 2; pass++)
                {
                    float best = float.MaxValue; (float x, float z) at = (x, z);
                    for (int c = 0; c < SiteMap.N; c++)
                    {
                        float px = SiteMap.CXc(c), pz = SiteMap.CZc(c);
                        float d = (px - x) * (px - x) + (pz - z) * (pz - z);
                        if (d >= best || !CellFree(map, c)) continue;
                        if (pass == 0 && (px - map.greenX) * (px - map.greenX) + (pz - map.greenZ) * (pz - map.greenZ) < AwayFromGreen * AwayFromGreen) continue;
                        if (!ShoreFree(map, px, pz, r, avoid, avoidR)) continue;
                        best = d; at = (px, pz);
                    }
                    if (best < float.MaxValue) { moved = (at.x - x) * (at.x - x) + (at.z - z) * (at.z - z) > 1e-6f; return at; }
                }
            }
            if (FootprintFree(map, x, z, r, false, avoid, avoidR)) return (x, z);
            // Apart means apart: first look only where it is well away from the settlement's green, then anywhere.
            for (int pass = 0; pass < 2; pass++)
            {
                float best = float.MaxValue; (float x, float z) at = (x, z);
                for (int c = 0; c < SiteMap.N; c++)
                {
                    float px = SiteMap.CXc(c), pz = SiteMap.CZc(c);
                    float d = (px - x) * (px - x) + (pz - z) * (pz - z);
                    if (d >= best || !CellFree(map, c)) continue;
                    if (pass == 0 && (px - map.greenX) * (px - map.greenX) + (pz - map.greenZ) * (pz - map.greenZ) < AwayFromGreen * AwayFromGreen) continue;
                    if (!FootprintFree(map, px, pz, r, false, avoid, avoidR)) continue;
                    best = d; at = (px, pz);
                }
                if (best < float.MaxValue) { moved = true; return at; }
            }
            // #960 (feedback: in a town at year 95 the camp stood past the back glass): nowhere has a full clearing any more (the town
            // filled the box), so the camp stayed on its home spot, which sits hard against the glass. It takes the nearest open cell
            // that keeps GlassMargin instead (no clearing asked), else its home spot pulled in to the margin: never against the glass.
            {
                float best = float.MaxValue; (float x, float z) at = (x, z);
                for (int c = 0; c < SiteMap.N; c++)
                {
                    float px = SiteMap.CXc(c), pz = SiteMap.CZc(c);
                    float d = (px - x) * (px - x) + (pz - z) * (pz - z);
                    if (d >= best || !CellFree(map, c) || !Terrain.InBox(px, pz, GlassMargin)) continue;
                    best = d; at = (px, pz);
                }
                if (best == float.MaxValue) at = (Math.Max(-Terrain.HX + GlassMargin, Math.Min(Terrain.HX - GlassMargin, x)), Terrain.ClampZ(z, GlassMargin));
                moved = (at.x - x) * (at.x - x) + (at.z - z) * (at.z - z) > 1e-6f;
                return at;
            }
        }

        // ------------------------------------------------------------------ #960: the camp's pieces stay inside the glass

        /// <summary>Box units: how far every camp piece's footprint keeps from the glass rim (the lots' and props' <see cref="Terrain.GlassMargin"/>).</summary>
        public const float PieceGlass = Terrain.GlassMargin;

        /// <summary>One camp piece's footprint: its centre and half-extents along the camp's side (<c>a</c>) and back (<c>b</c>) axes
        /// (every piece is drawn square to them), as the view's meshes measure (ApartProps, CampScale 0.75).</summary>
        public struct CampPiece { public string name; public float x, z, a, b; }

        /// <summary>Where a camp's pieces stand round its fire (the view draws these): <c>back</c> points away from the settlement (a shore
        /// hut: away from the water), <c>side</c> across it; the shelter on one side, the woodpile (a shore hut's fish rack) on the other,
        /// the cutter's own two logs beyond the pile (<c>chopOwn</c>; else the cutter works at the pile). <c>shift</c>: how far the whole
        /// camp was pulled in from the glass when no way round fitted.</summary>
        public struct CampLayout
        {
            public string kind;
            public float fireX, fireZ, backX, backZ, sideX, sideZ, shelterX, shelterZ, workX, workZ, chopX, chopZ, shift;
            public bool chopOwn;
        }

        /// <summary>The camp's layout at (x, z), facing (<paramref name="backX"/>, <paramref name="backZ"/>) (#578/#404 offsets). #960: the
        /// pieces keep <see cref="PieceGlass"/> from the glass: the camp first swaps its sides, then gives up the cutter's own spot, then
        /// (not a shore hut, whose back is the water's) turns 30 degrees at a time; if nothing fits it is pulled in whole.
        /// <paramref name="wet"/> (may be null): ground the cutter can't stand on.</summary>
        public static CampLayout Layout(string kind, float x, float z, float backX, float backZ, Func<float, float, bool> wet = null)
        {
            float l = (float)Math.Sqrt(backX * backX + backZ * backZ);
            if (l < 1e-5f) { backX = 0f; backZ = 1f; } else { backX /= l; backZ /= l; }
            bool shore = kind == ApartKind.ShoreHut;
            CampLayout first = default; bool any = false;
            int turns = shore ? 1 : 12;
            for (int t = 0; t < turns; t++)
            {
                int k = (t + 1) / 2; float deg = (t % 2 == 1 ? 1f : -1f) * 30f * k; // 0, +30, -30, +60, -60, ... 180
                float r = deg * (float)Math.PI / 180f, cs = (float)Math.Cos(r), sn = (float)Math.Sin(r);
                float bx = backX * cs - backZ * sn, bz = backX * sn + backZ * cs;
                for (int s = 0; s < 2; s++)
                    for (int own = shore ? 1 : 0; own < 2; own++)
                    {
                        var c = Build(kind, x, z, bx, bz, s == 0 ? 1f : -1f, own == 0, wet);
                        if (!any) { first = c; any = true; }
                        if (Overshoot(c, out _, out _) <= 1e-5f) return c;
                    }
            }
            // nothing fits: the first way round, pulled in by what it lacks
            Overshoot(first, out float dx, out float dz);
            first.fireX += dx; first.fireZ += dz; first.shelterX += dx; first.shelterZ += dz;
            first.workX += dx; first.workZ += dz; first.chopX += dx; first.chopZ += dz;
            first.shift = (float)Math.Sqrt(dx * dx + dz * dz);
            return first;
        }

        static CampLayout Build(string kind, float x, float z, float bx, float bz, float sign, bool chopOwn, Func<float, float, bool> wet)
        {
            var c = new CampLayout { kind = kind, fireX = x, fireZ = z, backX = bx, backZ = bz, sideX = -bz * sign, sideZ = bx * sign };
            if (kind == ApartKind.ShoreHut)
            {
                c.shelterX = x + bx * 0.3f; c.shelterZ = z + bz * 0.3f;
                c.workX = x + c.sideX * 0.26f; c.workZ = z + c.sideZ * 0.26f; // the fish rack
                c.chopX = c.workX; c.chopZ = c.workZ;
                return c;
            }
            c.shelterX = x - c.sideX * 0.3f + bx * 0.08f; c.shelterZ = z - c.sideZ * 0.3f + bz * 0.08f; // beside the fire, not back under the trees
            c.workX = x + c.sideX * 0.3f; c.workZ = z + c.sideZ * 0.3f;                                  // the woodpile
            c.chopX = c.workX + c.sideX * 0.45f; c.chopZ = c.workZ + c.sideZ * 0.45f;                    // #578: where the cutter cuts
            c.chopOwn = chopOwn && (wet == null || !wet(c.chopX, c.chopZ));
            if (!c.chopOwn) { c.chopX = c.workX - bx * 0.14f; c.chopZ = c.workZ - bz * 0.14f; }
            return c;
        }

        /// <summary>The footprints of the camp's pieces (the fire, the shelter, the woodpile or fish rack, the pile of logs the travellers bring,
        /// the cutter's own two). Not the shore family's boat: it lies on the water.</summary>
        public static CampPiece[] Pieces(CampLayout c)
        {
            CampPiece P(string n, float x, float z, float a, float b) => new CampPiece { name = n, x = x, z = z, a = a, b = b };
            var fire = P("Fire", c.fireX, c.fireZ, 0.14f, 0.14f);
            if (c.kind == ApartKind.ShoreHut)
                return new[] { fire, P("Hut", c.shelterX, c.shelterZ, 0.18f, 0.18f), P("FishRack", c.workX, c.workZ, 0.03f, 0.11f) };
            var pile = P("PileLogs", c.workX - c.backX * 0.255f, c.workZ - c.backZ * 0.255f, 0.1f, 0.11f); // ApartProps.Logs(n, n, 0.34) x 0.75
            var lean = P("LeanTo", c.shelterX + c.backX * 0.06f, c.shelterZ + c.backZ * 0.06f, 0.2f, 0.15f);
            var wood = P("Woodpile", c.workX + c.sideX * 0.03f, c.workZ + c.sideZ * 0.03f, 0.13f, 0.1f);
            if (!c.chopOwn) return new[] { fire, lean, wood, pile };
            return new[] { fire, lean, wood, pile, P("ChopLogs", c.chopX - c.sideX * 0.1f, c.chopZ - c.sideZ * 0.1f, 0.045f, 0.1f) };
        }

        /// <summary>The gap between a piece's footprint and the nearest glass (negative: it crosses the rim).</summary>
        public static float GlassGap(CampLayout c, CampPiece p)
        {
            float ex = Math.Abs(c.sideX) * p.a + Math.Abs(c.backX) * p.b, ez = Math.Abs(c.sideZ) * p.a + Math.Abs(c.backZ) * p.b;
            return Math.Min(Math.Min(p.x - ex + Terrain.HX, Terrain.HX - (p.x + ex)), Math.Min(p.z - ez - Terrain.ZMin, Terrain.ZMax - (p.z + ez)));
        }

        /// <summary>How far the layout's pieces reach past <see cref="PieceGlass"/> (0 when they all keep it), and the move (dx, dz) that pulls them in.</summary>
        static float Overshoot(CampLayout c, out float dx, out float dz)
        {
            float lo = 0f, hi = 0f, back = 0f, front = 0f;
            foreach (var p in Pieces(c))
            {
                float ex = Math.Abs(c.sideX) * p.a + Math.Abs(c.backX) * p.b, ez = Math.Abs(c.sideZ) * p.a + Math.Abs(c.backZ) * p.b;
                lo = Math.Max(lo, (-Terrain.HX + PieceGlass) - (p.x - ex));
                hi = Math.Max(hi, (p.x + ex) - (Terrain.HX - PieceGlass));
                front = Math.Max(front, (Terrain.ZMin + PieceGlass) - (p.z - ez));
                back = Math.Max(back, (p.z + ez) - (Terrain.ZMax - PieceGlass));
            }
            dx = lo - hi; dz = front - back;
            return Math.Max(Math.Max(lo, hi), Math.Max(front, back));
        }

        /// <summary>#404: how near the water a shore family's camp stands.</summary>
        public const float ShoreReach = 0.35f;

        public static bool AnyPond(SiteMap map) { for (int c = 0; c < SiteMap.N; c++) if (map.pond[c]) return true; return false; }

        /// <summary>A dry spot whose footprint is clear but for water, with the water within <see cref="ShoreReach"/>.</summary>
        public static bool ShoreFree(SiteMap map, float x, float z, float r, bool[] avoid = null, float avoidR = Footprint)
        {
            if (!CellFree(map, SiteMap.CellAt(x, z)) || !FootprintFree(map, x, z, r, true, avoid, avoidR)) return false;
            var w = WaterWay(map, x, z, ShoreReach);
            return w.x != 0f || w.z != 0f;
        }

        /// <summary>The way to the nearest water within <paramref name="reach"/> (a unit vector), or (0, 0) when there is none.</summary>
        public static (float x, float z) WaterWay(SiteMap map, float x, float z, float reach = 0.8f)
        {
            if (map == null) return (0f, 0f);
            int n = (int)Math.Ceiling(reach / SiteMap.Cell);
            float best = float.MaxValue, bx = 0f, bz = 0f;
            for (int dj = -n; dj <= n; dj++)
                for (int di = -n; di <= n; di++)
                {
                    float px = x + di * SiteMap.Cell, pz = z + dj * SiteMap.Cell;
                    int c = SiteMap.CellAt(px, pz);
                    if (c < 0 || !map.pond[c]) continue;
                    float d = di * di + dj * dj;
                    if (d < best) { best = d; bx = px - x; bz = pz - z; }
                }
            if (best == float.MaxValue) return (0f, 0f);
            float l = (float)Math.Sqrt(bx * bx + bz * bz);
            return l < 1e-5f ? (0f, 0f) : (bx / l, bz / l);
        }
    }
}
