// B86 (docs/design/animation-specs.md B86.0, B86.8): where the house pieces people use stand on a lot, as the house looks draw them. Pure
// numbers from the builders' own constants and their fit (PiecesHouseLooks.FitHouse for set A, SetCHouse.FitOf for set C): the tavern
// benches, the ale stake's bush, the barrel stack, the mead hall's porch, the inn's gallery and its door, a home's woodpile and the wattle
// hut's hurdle line. Keep them in step with V1Wattle, V2Frame, TavernV, TavernT (PiecesHouseLooks.cs) and Turf, MeadHall, Inn
// (PiecesHouseSetC.cs). Lot-local: x to the right as seen from the street, z back (the front is −z), heights above the ground.
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>B86: which house piece a lot draws (the ones with uses).</summary>
    public enum HouseSpotKind { None, WattleA, FrameA, TurfC, HallA, InnA, MeadC, InnC }

    /// <summary>B86.8: a house look's pieces in its lot (lot-local x, z; heights above the ground). Each part is there only when its flag says so.</summary>
    public struct HouseSpots
    {
        public HouseSpotKind kind;
        /// <summary>The fit scale (box units per script unit).</summary>
        public float k;
        /// <summary>The front wall's z, the door's middle and half width.</summary>
        public float frontZ, doorX, doorHalf;
        /// <summary>#935: the door's top over the ground and the lowest roof edge over the step out of it (0: none lower than the door).</summary>
        public float doorTop, eaveLow;
        // ---- the taverns
        /// <summary>The benches along the front: their seat's middle, half length; the seat top (all benches the same).</summary>
        public int benches;
        public Vector2 bench0, bench1;
        public float benchHalf0, benchHalf1, benchTop;
        /// <summary>The ale stake: the bush's middle on the ground plan and its underside's height.</summary>
        public bool stake;
        public Vector2 bush;
        public float bushLow;
        /// <summary>The barrels: the stack's middle (a set A corner stack, or the mead hall's one barrel), a standing barrel to perch on (its top
        /// at <see cref="barrelTop"/>), whether a barrel stands on top (no perching on that one), the stack's gable side (the hide spot).</summary>
        public int barrels;
        public Vector2 stack, perch, hide;
        public float barrelTop;
        public bool stacked;
        /// <summary>The mead hall's porch: the posts at ±<see cref="porchPostX"/> from the door, <see cref="porchPostZ"/>.</summary>
        public bool porch;
        public float porchPostX, porchPostZ, stepTop;
        /// <summary>#935: the porch roof's underside at the wall and at its edge, how far out the edge is and the roof's half width.</summary>
        public float porchWall, porchEdge, porchOut, porchHalf;
        /// <summary>The inn's gallery: its floor's height, half width, the rail's z, the gallery door's x (the middle upper window).</summary>
        public bool gallery;
        public float galleryFloor, galleryHalf, railZ, galleryDoorX;
        /// <summary>#935: the room over the gallery's floor (its door's top: the leaners are drawn as if under it, so they read against the
        /// upper storey).</summary>
        public float galleryRoom;
        // ---- the homes
        /// <summary>The woodpile: its middle, its open end (the fetch spot is out from here), along its logs (toward the open end).</summary>
        public bool pile;
        public Vector2 pileMid, pileEnd, pileAlong;
        /// <summary>The wattle hut's hurdle run (#894's line beside the left wall): its back and front ends; the veg patch closes it outward.</summary>
        public bool hurdle;
        public Vector2 hurdleBack, hurdleFront;
    }

    public static partial class Pieces
    {
        /// <summary>#919's side pull, as <see cref="HouseKit.Side"/> does it (for the spots, without a kit).</summary>
        static float SidePull(float x, float half, float inner, float lotL, float lotR)
        {
            if (x >= 0f) { float m = lotR - half; return m < inner ? float.NaN : Mathf.Min(x, m); }
            float n = lotL + half; return n > inner ? float.NaN : Mathf.Max(x, n);
        }

        /// <summary>B86.8: the pieces of a home or tavern drawn with a house look (false: no look, or a look with no B86 piece).</summary>
        public static bool HouseSpotsOf(PieceData p, out HouseSpots s)
        {
            s = default;
            if (p == null || p.era == Era.Camp || p.era != Era.Village && p.era != Era.Town) return false;
            bool tavern = p.kind == PieceKind.Tavern;
            if (!tavern && p.kind != PieceKind.Home) return false;
            if (p.houseSet == HouseSet.C) return SetCSpots(p, tavern, ref s);
            var design = DesignOf(p.era, tavern ? 0 : p.houseLook, tavern);
            var a = SizeOf(design);
            var m = FitHouse(a, p.w, p.d, out var sc, out float fz, out float lotL, out float lotR);
            Vector2 L(float hx, float hy) => new Vector2(sc.x * hx + m.m03, sc.z * hy + m.m23);
            float K = sc.y;
            s.k = K; s.frontZ = fz;
            switch (design)
            {
                case ADesign.Wattle:
                {
                    const float w = 0.44f;
                    s.kind = HouseSpotKind.WattleA;
                    s.doorX = L(0.08f, 0f).x; s.doorHalf = 0.05f * sc.x;
                    s.doorTop = (0.03f + WattleDoorH) * K; s.eaveLow = EaveOver(0.03f + WattleWallH, 0.3f, 0.16f, K, sc.z);
                    float wx = SidePull(w / 2f + 0.09f, Woodpile3Half, w / 2f + Woodpile3Half - 0.004f, lotL, lotR);
                    if (float.IsNaN(wx)) wx = SidePull(w / 2f + 0.09f, Woodpile2Half, w / 2f + 0.03f, lotL, lotR);
                    if (!float.IsNaN(wx)) { s.pile = true; s.pileMid = L(wx, 0.04f); s.pileEnd = L(wx, -0.02f); s.pileAlong = Vector2.down; }
                    float hx = SidePull(-w / 2f - 0.12f, 0.008f, -w / 2f - 0.03f, lotL, lotR);
                    if (!float.IsNaN(hx)) { s.hurdle = true; s.hurdleBack = L(hx, 0.2f); s.hurdleFront = L(hx, -0.12f); }
                    return true;
                }
                case ADesign.Frame:
                {
                    const float w = 0.48f;
                    s.kind = HouseSpotKind.FrameA;
                    s.doorX = L(0.1f, 0f).x; s.doorHalf = 0.05f * sc.x;
                    s.doorTop = (0.02f + FrameDoorH) * K; s.eaveLow = EaveOver(0.3f, 0.27f, 0.17f, K, sc.z);
                    float room = Mathf.Clamp01((-lotL - w / 2f - 0.002f) / 0.0935f);
                    if (room > 0.4f)
                    {
                        float lx = SidePull(-w / 2f - 0.045f, Woodpile3Half, -w / 2f - Woodpile3Half + 0.006f, lotL, lotR);
                        if (float.IsNaN(lx)) lx = SidePull(-w / 2f - 0.045f, Woodpile2Half, -w / 2f - 0.02f, lotL, lotR);
                        if (!float.IsNaN(lx)) { s.pile = true; s.pileMid = L(lx, 0.02f); s.pileEnd = L(lx, -0.04f); s.pileAlong = Vector2.down; }
                    }
                    return true;
                }
                case ADesign.TavernV:
                {
                    const float w = 0.72f, d = 0.38f, ze = 0.04f + 0.24f;
                    s.kind = HouseSpotKind.HallA;
                    s.doorX = L(0.04f, 0f).x; s.doorHalf = 0.065f * sc.x;
                    s.doorTop = (0.03f + HallADoorH) * K; s.eaveLow = EaveOver(ze, 0.32f, d / 2f, K, sc.z);
                    s.benches = 1; s.bench0 = L(-0.2f, -d / 2f - 0.035f); s.benchHalf0 = 0.1f * sc.x; s.benchTop = 0.052f * K;
                    StakeOf(ref s, L(0.04f, StakeTipY(-d / 2f, StakeLenA)), (ze - 0.02f), K, StakeLenA);
                    s.barrels = 3; s.stacked = true; s.barrelTop = 0.07f * K;
                    s.stack = L(w / 2f - 0.072f, -d / 2f - 0.046f); s.perch = L(w / 2f - 0.105f, -d / 2f - 0.048f); s.hide = L(w / 2f + 0.0f, -d / 2f - 0.045f);
                    return true;
                }
                case ADesign.TavernT:
                {
                    const float w = 0.64f, d = 0.38f;
                    s.kind = HouseSpotKind.InnA;
                    s.doorX = L(0.02f, 0f).x; s.doorHalf = 0.05f * sc.x;
                    s.doorTop = (0.04f + InnADoorH) * K; s.eaveLow = (0.06f + 0.23f - 0.018f) * K; // the jettied upper floor's beam
                    s.benches = 1; s.bench0 = L(-0.17f, -d / 2f - 0.035f); s.benchHalf0 = 0.1f * sc.x; s.benchTop = 0.052f * K;
                    s.barrels = 2; s.stacked = true; s.barrelTop = 0.07f * K;
                    s.stack = L(w / 2f - 0.03f, -d / 2f - 0.045f); s.perch = s.stack; s.hide = L(w / 2f - 0.03f - 0.06f, -d / 2f - 0.02f);
                    return true;
                }
            }
            return false; // the town homes have no B86 piece
        }

        /// <summary>#935: a roof's underside over the step out of a door (Gable / Hip: the slab lifted by its slope over 2 cm, its underside
        /// at the wall plate <paramref name="ze"/> + that lift, falling <paramref name="h"/> / <paramref name="hd"/> per unit out), <see cref="StepOut"/>
        /// out (box units; <paramref name="ky"/> the height scale, <paramref name="kz"/> the depth's).</summary>
        static float EaveOver(float ze, float h, float hd, float ky, float kz) => ky * (ze + h * 0.02f / hd - h / hd * (StepOut / Mathf.Max(0.1f, kz)));
        /// <summary>#935: the step out of a door (Headroom.DoorStep: the doorway's roof reaches this far out).</summary>
        const float StepOut = 0.04f;

        /// <summary>The ale stake's tip (houses.py's AleStake: <paramref name="len"/> (set A 0.13, set C 0.155 since #935) along (0, −0.9, 0.45) normalised out of the wall at <paramref name="wallY"/>).</summary>
        static float StakeTipY(float wallY, float len) => wallY - len * 0.9f / Mathf.Sqrt(0.81f + 0.2025f);
        static void StakeOf(ref HouseSpots s, Vector2 tip, float v, float k, float len)
        {
            float rise = len * 0.45f / Mathf.Sqrt(0.81f + 0.2025f);
            s.stake = true; s.bush = tip;
            s.bushLow = (v + rise - 0.012f - 0.032f * 0.9f) * k; // the bush's ball under the tip: its centre 0.012 down, 0.032 round, squashed 0.9
        }

        static bool SetCSpots(PieceData p, bool tavern, ref HouseSpots s)
        {
            bool town = p.era == Era.Town;
            if (tavern && !town)
            {   // SetCHouse.MeadHall
                const float W0 = 0.78f, D = 0.38f, z0 = 0.04f, wh = 0.2f;
                float W = SetCHouse.FitOf(p.w, p.d, W0, D, 0.045f, 0.045f, 0.135f, 0.06f, out float k, out float cx, out float cy), fx = W / W0;
                Vector2 L(float x, float y) => new Vector2((x - cx) * k, (y - cy) * k);
                s.kind = HouseSpotKind.MeadC; s.k = k; s.frontZ = (-D / 2f - cy) * k;
                s.doorX = L(0f, 0f).x; s.doorHalf = 0.065f * k;
                s.benches = 2; s.bench0 = L(-(W / 2f - 0.085f), -D / 2f - 0.035f); s.bench1 = L(W / 2f - 0.085f, -D / 2f - 0.035f);
                s.benchHalf0 = s.benchHalf1 = 0.065f * k; s.benchTop = 0.052f * k;
                s.porch = true; s.porchPostX = 0.1f * k; s.porchPostZ = (-D / 2f - 0.08f - cy) * k; s.stepTop = z0 * k;
                s.doorTop = (z0 - 0.02f + SetCHouse.DoorH) * k; // the hall's eave is cut back over the porch (SetCHouse.NotchEave): the porch roof is over the step
                s.porchWall = SetCHouse.PorchUnderAt(0f) * k; s.porchEdge = SetCHouse.PorchUnderAt(SetCHouse.PorchEdgeOut) * k;
                s.porchOut = SetCHouse.PorchEdgeOut * k; s.porchHalf = SetCHouse.PorchHalf * k;
                StakeOf(ref s, L(0.2f * fx, StakeTipY(-D / 2f, SetCHouse.StakeLen)), z0 + wh - 0.03f, k, SetCHouse.StakeLen);
                s.barrels = 1; s.stacked = false; s.barrelTop = 0.07f * k;
                s.stack = s.perch = L(W / 2f - 0.045f, -D / 2f - 0.1f); s.hide = L(W / 2f - 0.045f + 0.06f, -D / 2f - 0.1f);
                return true;
            }
            if (tavern)
            {   // SetCHouse.Inn
                const float W0 = 0.64f, D = 0.38f, z0 = 0.05f, g = 0.22f;
                float W = SetCHouse.FitOf(p.w, p.d, W0, D, 0.045f, 0.135f, 0.15f, 0.05f, out float k, out float cx, out float cy), fx = W / W0;
                Vector2 L(float x, float y) => new Vector2((x - cx) * k, (y - cy) * k);
                s.kind = HouseSpotKind.InnC; s.k = k; s.frontZ = (-D / 2f - cy) * k;
                s.doorX = L(0.08f * fx, 0f).x; s.doorHalf = 0.055f * k;
                s.benches = 1; s.bench0 = L(-0.18f * fx, -D / 2f - 0.05f); s.benchHalf0 = 0.07f * k; s.benchTop = 0.052f * k;
                s.doorTop = (z0 - 0.02f + SetCHouse.DoorH) * k; s.eaveLow = (z0 + g - 0.008f) * k; // the gallery's floor over the street door
                s.galleryRoom = (SetCHouse.GalleryDoorH - 0.0065f) * k;
                s.gallery = true; s.galleryFloor = (z0 + g + 0.008f) * k; s.galleryHalf = W * 0.9f / 2f * k; s.railZ = (-D / 2f - 0.137f - cy) * k; s.galleryDoorX = L(0f, 0f).x;
                return true;
            }
            if (!town && p.houseLook == 0)
            {   // SetCHouse.Turf: the woodpile in front, right of the door, its logs along the wall
                const float W0 = 0.6f, D = 0.3f;
                float W = SetCHouse.FitOf(p.w, p.d, W0, D, 0.03f, 0.03f, 0.11f, 0.05f, out float k, out float cx, out float cy), fx = W / W0;
                Vector2 L(float x, float y) => new Vector2((x - cx) * k, (y - cy) * k);
                s.kind = HouseSpotKind.TurfC; s.k = k; s.frontZ = (-(D + 0.048f) / 2f - cy) * k;
                s.doorX = L(-0.12f * fx, 0f).x; s.doorHalf = 0.045f * k;
                s.doorTop = 0.15f * k; s.eaveLow = 0.142f * k; // #935: the turf roof's edge over the door (HouseBench headroom); the hut is left as it is
                s.pile = true; s.pileMid = L(0.15f * fx, -D / 2f - 0.06f); s.pileEnd = L(0.15f * fx + 0.06f, -D / 2f - 0.06f); s.pileAlong = Vector2.right;
                return true;
            }
            return false;
        }
    }
}
