using System;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim.Eco
{
    /// <summary>
    /// #495: "where is the water now, and where will it be" for everyone who stands by the eco pond. Pure and read-only (never
    /// writes the save, never rolls dice). The water meant here is the drawn water: the eco cover cells that are
    /// <see cref="EcoCover.Water"/> (<see cref="SimCore.EcoCoverAt"/>), nothing from the settle map's fixed pond.
    ///
    /// API (all x/z in box units, site cells <see cref="SiteMap.Cell"/> = 0.1 u):
    /// <list type="bullet">
    /// <item><see cref="IsWet"/>(sim, x, z): is the point over open water now.</item>
    /// <item><see cref="NearestShore"/>(sim, fromX, fromZ, slot, out x, out z, out faceX, out faceZ): the dry point at the water's edge
    /// nearest (fromX, fromZ), <see cref="StandBack"/> back from the water, and the point one step into the water to face. Re-ask
    /// each day: it follows the pond as it grows. False while there is no open water. <paramref name="slot"/> 0 is the edge's spot,
    /// slots 1, 2, 3... stand beside it (alternating sides) while the shore allows. Use this for fishers and anyone drawing water.</item>
    /// <item><see cref="FutureWater"/>(land, margin): a mask over site cells (<see cref="EcoLand.N"/>) of every cell the pond can ever
    /// cover (the main basin below the flood line, which is the table's cap; EcoModel.Water) plus every cell within
    /// <paramref name="margin"/> units of one. Independent of the pond's size today. Use this to keep a camp clear of where the
    /// pond WILL be (#539); <see cref="InFutureWater"/>(sim, x, z, margin) is the point query on the sim's land.</item>
    /// </list>
    /// </summary>
    public static class PondShore
    {
        /// <summary>How far back from the water's edge someone stands (u).</summary>
        public const float StandBack = 0.06f;
        /// <summary>Spacing of fishers along the shore (u).</summary>
        public const float SlotSpacing = 0.14f;

        public static bool IsWet(SimCore sim, float x, float z)
        {
            int c = SiteMap.CellAt(x, z);
            return c >= 0 && sim.EcoCoverAt(c) == EcoCover.Water;
        }

        static readonly int[] DI = { 1, -1, 0, 0 }, DJ = { 0, 0, 1, -1 };

        static bool Cell(int i, int j, out int c)
        {
            c = -1;
            if (i < 0 || j < 0 || i >= SiteMap.NX || j >= SiteMap.NZ) return false;
            c = j * SiteMap.NX + i;
            return true;
        }

        /// <summary>The dry shore point nearest (fromX, fromZ); false when the pond has no open water (or the ecology is off).</summary>
        public static bool NearestShore(SimCore sim, float fromX, float fromZ, int slot, out float x, out float z, out float faceX, out float faceZ)
        {
            x = z = faceX = faceZ = 0f;
            if (sim == null || !sim.EcologyOn || sim.EcoPondCells <= 0) return false;
            int best = -1, bestDry = -1; float bd = float.MaxValue;
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (sim.EcoCoverAt(c) != EcoCover.Water) continue;
                int ci = c % SiteMap.NX, cj = c / SiteMap.NX, dry = -1; float dd = float.MaxValue;
                for (int k = 0; k < 4; k++)
                {
                    if (!Cell(ci + DI[k], cj + DJ[k], out int o) || sim.EcoCoverAt(o) == EcoCover.Water) continue;
                    // a bank cell: nearest to the asker among this water cell's dry sides
                    float d2 = Terrain.Dist(SiteMap.CXc(o), SiteMap.CZc(o), fromX, fromZ);
                    if (d2 < dd) { dd = d2; dry = o; }
                }
                if (dry < 0) continue;
                if (dd < bd) { bd = dd; best = c; bestDry = dry; }
            }
            if (best < 0) return false;
            float wx = SiteMap.CXc(best), wz = SiteMap.CZc(best), bx = SiteMap.CXc(bestDry), bz = SiteMap.CZc(bestDry);
            float ox = bx - wx, oz = bz - wz, len = (float)Math.Sqrt(ox * ox + oz * oz);
            ox /= len; oz /= len; // the unit step from the water out to the bank (an axis)
            float ex = wx + ox * SiteMap.Cell * 0.5f, ez = wz + oz * SiteMap.Cell * 0.5f; // the water's edge
            float sx = ex + ox * StandBack, sz = ez + oz * StandBack;
            if (slot > 0 && SpreadAlongShore(sim, sx, sz, slot, out float px, out float pz, out float pex, out float pez, out float pox, out float poz))
            { sx = px; sz = pz; ex = pex; ez = pez; ox = pox; oz = poz; } // #765: the n-th person has a spot of their own
            x = sx; z = sz;
            faceX = ex - ox * 0.04f; faceZ = ez - oz * 0.04f; // a little way into the water
            return true;
        }

        // ------------------------------------------------------------------ #429 spearing (polish-p9 Pass 4)
        /// <summary>#429: a spearer's stand and wade point keep this far from the camp's fire; the water the spearer faces (the cell inside the edge
        /// cell) is at least <see cref="SpearDepth"/> deep; the edge cell waded in is at most <see cref="SpearMaxDepth"/> deep (knee-deep); the
        /// spearer wades <see cref="SpearWadeIn"/> out from the stand (SpearBeats.WadeIn at the doll's base size); the stand and the wade point keep
        /// <see cref="SpearGlassClear"/> off the glass.</summary>
        public const float SpearFireClear = 0.6f, SpearDepth = 0.012f, SpearWadeIn = 0.14f, SpearMaxDepth = 0.08f, SpearGlassClear = 0.15f;

        /// <summary>polish-p9 Pass 4 (#429, live: the cheat's spearer "waded" on dry sand 0.27 u from the camp fire, ground 1.029 above the water's
        /// 1.015: the pond place resolved by a stray wet cell beside the fire). The spearer's bank stand on the <b>main</b> water (the largest
        /// connected body of water cells): the edge cell waded in is that water (under the level, at most <see cref="SpearMaxDepth"/>), the cell
        /// beyond it, faced, is at least <see cref="SpearDepth"/> deep and no shallower than the edge (facing deeper water), and neither the stand nor
        /// the wade point is within <see cref="SpearFireClear"/> of the fire or <see cref="SpearGlassClear"/> of the glass. The nearest such point to
        /// (fromX, fromZ); slots 1, 2... take the next ones at least <see cref="SlotSpacing"/> apart. False: no water fit to spear in (the planner
        /// plans no spearing, the cheat says why).
        /// Pass 5 (live: Table(0.3), a 424-cell pond, 382 cells deep enough, refused): Pass 4 asked the edge cell itself to be
        /// <see cref="SpearDepth"/> deep, but a pond's rim cells are always its shallowest (the 42 under 0.012 were exactly the rim): no stand
        /// survived. The wade is in the rim's shallows; the depth is asked of the water faced.</summary>
        public static bool SpearShore(SimCore sim, float fromX, float fromZ, int slot, float fireX, float fireZ, out float x, out float z, out float faceX, out float faceZ)
        {
            x = z = faceX = faceZ = 0f;
            if (sim == null || !sim.EcologyOn || sim.EcoPondCells <= 0) return false;
            var land = sim.EcoGround;
            float level = sim.EcoPondLevel;
            var main = MainWater(sim);
            // the basin's water stands at the pond's level (or its hollow's fill); a cell the debug tools wetted outside a basin has no level to
            // read: its cover is the water, counted as just deep enough
            float Depth(int c) => level < -999f || !land.InBasin(c) ? SpearDepth : MathF.Min(level, land.fill[c]) - land.height[c];
            var cands = new System.Collections.Generic.List<(float d, float sx, float sz, float fx, float fz)>();
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (!main[c]) continue;
                float edge = Depth(c);
                if (edge <= 0f || edge > SpearMaxDepth) continue; // waded in: under the water, knee-deep
                int ci = c % SiteMap.NX, cj = c / SiteMap.NX;
                for (int k = 0; k < 4; k++)
                {
                    if (!Cell(ci + DI[k], cj + DJ[k], out int o) || sim.EcoCoverAt(o) == EcoCover.Water) continue; // the dry bank this side
                    // the water faced: the next cell in, main water, deep enough and no shallower than the edge
                    if (!Cell(ci - DI[k], cj - DJ[k], out int inner) || !main[inner]) continue;
                    float deep = Depth(inner);
                    if (deep < SpearDepth || deep < edge - 1e-4f) continue;
                    float ox = DI[k], oz = DJ[k];
                    float ex = SiteMap.CXc(c) + ox * SiteMap.Cell * 0.5f, ez = SiteMap.CZc(c) + oz * SiteMap.Cell * 0.5f;
                    float sx = ex + ox * StandBack, sz = ez + oz * StandBack, wx = sx - ox * SpearWadeIn, wz = sz - oz * SpearWadeIn;
                    if (Terrain.Dist(sx, sz, fireX, fireZ) < SpearFireClear || Terrain.Dist(wx, wz, fireX, fireZ) < SpearFireClear) continue;
                    if (!Terrain.InBox(sx, sz, SpearGlassClear) || !Terrain.InBox(wx, wz, SpearGlassClear)) continue;
                    cands.Add((Terrain.Dist(sx, sz, fromX, fromZ), sx, sz, ex - ox * 0.04f, ez - oz * 0.04f));
                }
            }
            if (cands.Count == 0) return false;
            cands.Sort((a, b) => a.d.CompareTo(b.d));
            var picked = new System.Collections.Generic.List<int> { 0 };
            for (int i = 1; i < cands.Count && picked.Count <= slot; i++)
            {
                bool apart = true;
                foreach (int j in picked) if (Terrain.Dist(cands[i].sx, cands[i].sz, cands[j].sx, cands[j].sz) < SlotSpacing) { apart = false; break; }
                if (apart) picked.Add(i);
            }
            var pick = cands[picked[Math.Min(Math.Max(0, slot), picked.Count - 1)]];
            x = pick.sx; z = pick.sz; faceX = pick.fx; faceZ = pick.fz;
            return true;
        }

        /// <summary>#429: the largest connected body of water cells (4-neighbour), as a mask over site cells.</summary>
        public static bool[] MainWater(SimCore sim)
        {
            var comp = new int[SiteMap.N];
            var stack = new System.Collections.Generic.Stack<int>();
            int id = 0, bestId = -1, bestN = 0;
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (comp[c] != 0 || sim.EcoCoverAt(c) != EcoCover.Water) continue;
                id++; int n = 0; comp[c] = id; stack.Push(c);
                while (stack.Count > 0)
                {
                    int q = stack.Pop(); n++;
                    int qi = q % SiteMap.NX, qj = q / SiteMap.NX;
                    for (int k = 0; k < 4; k++)
                        if (Cell(qi + DI[k], qj + DJ[k], out int o) && comp[o] == 0 && sim.EcoCoverAt(o) == EcoCover.Water) { comp[o] = id; stack.Push(o); }
                }
                if (n > bestN) { bestN = n; bestId = id; }
            }
            var mask = new bool[SiteMap.N];
            for (int c = 0; c < SiteMap.N; c++) mask[c] = bestId > 0 && comp[c] == bestId;
            return mask;
        }

        /// <summary>#765: the <paramref name="slot"/>-th stand along the shore: every dry bank point by the water is a candidate, and slots 1, 2, 3...
        /// take the candidate nearest slot 0's point that is at least <see cref="SlotSpacing"/> from every earlier slot (so two fishers never
        /// share a spot, round a corner or on a small pond). When the whole shore is too short for that, the point farthest from everyone so far.</summary>
        static bool SpreadAlongShore(SimCore sim, float x0, float z0, int slot, out float sx, out float sz, out float ex, out float ez, out float ox, out float oz)
        {
            sx = sz = ex = ez = ox = oz = 0f;
            var cands = new System.Collections.Generic.List<(float sx, float sz, float ex, float ez, float ox, float oz)>();
            for (int c = 0; c < SiteMap.N; c++)
            {
                if (sim.EcoCoverAt(c) != EcoCover.Water) continue;
                int ci = c % SiteMap.NX, cj = c / SiteMap.NX;
                float wx = SiteMap.CXc(c), wz = SiteMap.CZc(c);
                for (int k = 0; k < 4; k++)
                {
                    if (!Cell(ci + DI[k], cj + DJ[k], out int o) || sim.EcoCoverAt(o) == EcoCover.Water) continue;
                    float ux = DI[k], uz = DJ[k];
                    float eX = wx + ux * SiteMap.Cell * 0.5f, eZ = wz + uz * SiteMap.Cell * 0.5f;
                    float pX = eX + ux * StandBack, pZ = eZ + uz * StandBack;
                    if (IsWet(sim, pX, pZ)) continue;
                    cands.Add((pX, pZ, eX, eZ, ux, uz));
                }
            }
            if (cands.Count == 0) return false;
            var taken = new System.Collections.Generic.List<(float x, float z)> { (x0, z0) };
            var pick = cands[0];
            for (int s = 1; s <= slot; s++)
            {
                int best = -1; float bestFrom = float.MaxValue;
                int far = -1; float farMin = -1f;
                for (int i = 0; i < cands.Count; i++)
                {
                    float min = float.MaxValue;
                    foreach (var t in taken) min = Math.Min(min, Terrain.Dist(cands[i].sx, cands[i].sz, t.x, t.z));
                    if (min > farMin + 1e-5f) { farMin = min; far = i; }
                    if (min < SlotSpacing - 1e-4f) continue;
                    float from = Terrain.Dist(cands[i].sx, cands[i].sz, x0, z0);
                    if (from < bestFrom - 1e-5f) { bestFrom = from; best = i; }
                }
                pick = cands[best >= 0 ? best : far];
                taken.Add((pick.sx, pick.sz));
            }
            sx = pick.sx; sz = pick.sz; ex = pick.ex; ez = pick.ez; ox = pick.ox; oz = pick.oz;
            return true;
        }

        /// <summary>The cells the pond can ever cover, plus everything within <paramref name="margin"/> u of them (true = keep clear).</summary>
        public static bool[] FutureWater(EcoLand land, float margin = 0f)
        {
            var wet = new bool[EcoLand.N];
            var mask = new bool[EcoLand.N];
            if (land == null || land.main == null) return mask;
            float cap = land.main.spill - 0.005f; // EcoModel.Water: the table is capped just under the flood line
            for (int c = 0; c < EcoLand.N; c++)
                wet[c] = land.InBasin(c) && land.height[c] < cap && land.height[c] < land.fill[c];
            int r = Math.Max(0, (int)Math.Ceiling(margin / SiteMap.Cell));
            for (int c = 0; c < EcoLand.N; c++)
            {
                if (!wet[c]) continue;
                int ci = c % SiteMap.NX, cj = c / SiteMap.NX;
                for (int dj = -r; dj <= r; dj++)
                    for (int di = -r; di <= r; di++)
                        if (Cell(ci + di, cj + dj, out int o) && (di * di + dj * dj) * SiteMap.Cell * SiteMap.Cell <= (margin + SiteMap.Cell * 0.5f) * (margin + SiteMap.Cell * 0.5f) + 1e-6f) mask[o] = true;
                mask[c] = true;
            }
            return mask;
        }

        /// <summary>Is the point inside (or within <paramref name="margin"/> u of) the pond's full future extent? False with the ecology off.</summary>
        public static bool InFutureWater(SimCore sim, float x, float z, float margin = 0f)
        {
            if (sim == null || !sim.EcologyOn) return false;
            int c = SiteMap.CellAt(x, z);
            if (c < 0) return false;
            var mask = FutureWater(sim.EcoGround, margin);
            return mask[c];
        }
    }
}
