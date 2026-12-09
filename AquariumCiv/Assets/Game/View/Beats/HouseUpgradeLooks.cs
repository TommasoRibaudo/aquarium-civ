// #897 Editor-phase prep (docs/design/animation-specs.md B85.0, B85.1): the bridge from the sim's pending house to the approved beats.
// - HouseLookFrames: a home's roof and front as the game's house looks draw them on dev (set A: PiecesHouseLooks.cs V1Wattle, V2Frame,
//   T1Jetty, T2Stone; set C: PiecesHouseSetC.cs Turf, Plank, Boards, StoneBoards), fitted to the lot the same way (Pieces.FitHouse /
//   SetCHouse.FitOf: one scale k <= 0.85, the body shortened along x first), with #935's taller wattle walls and the roof lift rule
//   (docs/tooling.md 2026-12-04: every roof sits t + h * 0.02 / (d/2) over its wall plate). RoofHouse.Of keeps the houses.py shapes the
//   owner approved in AnimBench (k = 1, no lift); the box plays the beats on these frames. Keep the numbers in step with the builders:
//   View/Tests/HouseLookFramesTests.cs checks them against Pieces.HomeLookFace and Pieces.HouseSpotsOf.
// - HouseUpgradePick: which beat a pending house plays (B85.0's table) and what it is made of (B85.1's colours, by palette name: the
//   same names AnimBench's clips use), and the pile's size by how long the house has waited.
// Pure: no engine calls beyond Mathf/Vector2 (AnimBench compiles it).
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>#897: one house look's frame in its builder's own units (houses.py's: x right, y back, z up), before the lot's fit.</summary>
    public struct HouseLookFrame
    {
        /// <summary>The nearest AnimBench shape (set C maps to the set A shape of the same storeys and roof).</summary>
        public RoofShape shape;
        /// <summary>The fit's inputs (the builder's own): the body's length and depth, the bounds past it, the shortest the body may be.</summary>
        public float W0, D, padL, padR, front, back, minFrac;
        /// <summary>The roof's body: its middle (script y; the jetty's upper floor stands forward) and its depth front to back.</summary>
        public float roofCy, roofD;
        /// <summary>The wall plate's height, the roof's rise to the ridge, its overhang over the front, its thickness; the door's middle along x.</summary>
        public float eave, rise, over, t, doorU;
        /// <summary>A hipped roof (set A's wattle hut): its front slope is a trapezoid, not a rectangle (the strips taper toward the ridge).</summary>
        public bool hip;
    }

    /// <summary>#897: the roof frames of the homes' house looks, as the game draws them (see the file's header).</summary>
    public static class HouseLookFrames
    {
        /// <summary>The largest scale a house look is drawn at (Pieces.HouseKCap = SetCHouse.KCap).</summary>
        public const float KCap = 0.85f;
        /// <summary>#935 (PiecesHouseLooks.WattleWallH): the wattle hut's walls, 13% taller since 2026-12-08.</summary>
        public const float WattleWallH = 0.215f;

        /// <summary>The frame of a home in <paramref name="set"/>, <paramref name="era"/> (village or town; a camp has tents), look 0 or 1.</summary>
        public static HouseLookFrame Of(HouseSet set, Era era, int look)
        {
            bool town = era == Era.Town, second = look > 0;
            if (set == HouseSet.C)
            {
                if (!town && !second) return new HouseLookFrame { shape = RoofShape.Hut, W0 = 0.6f, D = 0.3f, padL = 0.03f, padR = 0.03f, front = 0.11f, back = 0.05f, minFrac = 0.75f, roofD = 0.3f, eave = 0.12f, rise = 0.22f, over = 0.05f, t = 0.055f, doorU = -0.12f }; // Turf
                if (!town) return new HouseLookFrame { shape = RoofShape.Frame, W0 = 0.56f, D = 0.32f, padL = 0.035f, padR = 0.035f, front = 0.085f, back = 0.05f, minFrac = 0.75f, roofD = 0.32f, eave = 0.04f + 0.2f, rise = 0.26f, over = 0.05f, t = 0.03f, doorU = 0.06f }; // Plank
                if (!second) return new HouseLookFrame { shape = RoofShape.Jetty, W0 = 0.46f, D = 0.34f, padL = 0.055f, padR = 0.055f, front = 0.09f, back = 0.05f, minFrac = 0.75f, roofD = 0.34f, eave = 0.06f + 0.21f + 0.2f, rise = 0.25f, over = 0.05f, t = 0.03f, doorU = 0.1f }; // Boards
                return new HouseLookFrame { shape = RoofShape.Stone, W0 = 0.5f, D = 0.36f, padL = 0.03f, padR = 0.03f, front = 0.07f, back = 0.045f, minFrac = 0.85f, roofD = 0.36f, eave = 0.25f + 0.21f, rise = 0.3f, over = 0.045f, t = 0.028f, doorU = 0f }; // StoneBoards
            }
            if (!town && !second) return new HouseLookFrame { shape = RoofShape.Hut, W0 = 0.44f, D = 0.32f, padL = 0.06f, padR = 0.06f, front = 0.076f, back = 0.06f, minFrac = 0.75f, roofD = 0.32f, eave = 0.03f + WattleWallH, rise = 0.3f, over = 0.06f, t = 0.05f, doorU = 0.08f, hip = true }; // V1Wattle
            if (!town) return new HouseLookFrame { shape = RoofShape.Frame, W0 = 0.48f, D = 0.34f, padL = 0.05f, padR = 0.05f, front = 0.083f, back = 0.075f, minFrac = 0.75f, roofD = 0.34f, eave = 0.05f + 0.25f, rise = 0.27f, over = 0.075f, t = 0.045f, doorU = 0.1f }; // V2Frame
            if (!second) return new HouseLookFrame { shape = RoofShape.Jetty, W0 = 0.46f, D = 0.34f, padL = 0.04f, padR = 0.04f, front = 0.094f, back = 0.05f, minFrac = 0.75f, roofCy = -0.0175f, roofD = 0.34f + 0.035f, eave = 0.07f + 0.21f + 0.2f, rise = 0.25f, over = 0.05f, t = 0.03f, doorU = 0.1f }; // T1Jetty
            return new HouseLookFrame { shape = RoofShape.Stone, W0 = 0.5f, D = 0.36f, padL = 0.03f, padR = 0.03f, front = 0.045f, back = 0.045f, minFrac = 0.85f, roofD = 0.36f, eave = 0.27f + 0.01f + 0.2f, rise = 0.31f, over = 0.045f, t = 0.028f, doorU = 0f }; // T2Stone
        }

        /// <summary>The fit (Pieces.FitHouse = SetCHouse.FitOf): the scale <paramref name="k"/>, the drawing's centre (script units) and the body
        /// length it is drawn at. A lot size of 0 means the drawing's own.</summary>
        public static float Fit(in HouseLookFrame f, float lotW, float lotD, out float k, out float cx, out float cy)
        {
            if (lotW <= 0f) lotW = f.W0 + f.padL + f.padR;
            if (lotD <= 0f) lotD = f.D + f.front + f.back;
            float wmin = f.W0 * f.minFrac;
            k = Mathf.Min(KCap, Mathf.Min(lotD / (f.D + f.front + f.back), lotW / (wmin + f.padL + f.padR)));
            cx = (f.padR - f.padL) / 2f; cy = (f.back - f.front) / 2f;
            return Mathf.Clamp(lotW / k - f.padL - f.padR, wmin, f.W0);
        }

        /// <summary>The beat's frame of a home drawn in <paramref name="set"/>, <paramref name="era"/>, <paramref name="look"/> on a lot of
        /// <paramref name="lotW"/> x <paramref name="lotD"/> (PieceData.w, d) whose middle is <paramref name="lotMid"/> and whose front (the door's
        /// side, lot-local −z) faces <paramref name="lotFront"/>. With lotMid 0 and lotFront (0, −1) the result is in lot-local x, z.</summary>
        public static RoofHouse House(HouseSet set, Era era, int look, float lotW, float lotD, Vector2 lotMid, Vector2 lotFront, int side = 1)
        {
            var f = Of(set, era, look);
            float W = Fit(f, lotW, lotD, out float k, out float cx, out float cy), fx = W / f.W0;
            var front = lotFront.sqrMagnitude > 1e-8f ? lotFront.normalized : Vector2.down;
            var along = new Vector2(-front.y, front.x);
            float lx = -cx * k, lz = (f.roofCy - cy) * k; // the roof body's middle, lot-local (z back)
            var h = new RoofHouse
            {
                centre = lotMid + along * lx - front * lz,
                front = front,
                side = side >= 0 ? 1 : -1,
                w = W * k,
                d = f.roofD * k,
                eave = f.eave * k,
                rise = f.rise * k,
                over = f.over * k,
                thick = f.t * k,
                lift = f.rise * 0.02f / (f.roofD * 0.5f) * k,
                doorU = f.doorU * fx * k,
            };
            return h;
        }

        /// <summary>Lot-local (x, z back) of a frame's door foot on its front wall (the roof body's front: the jetty's upper wall line).</summary>
        public static Vector2 DoorLocal(in RoofHouse lotLocal) => new Vector2(lotLocal.centre.x + lotLocal.doorU, lotLocal.centre.y - lotLocal.Half);
    }

    /// <summary>#897: what a pending house's beat is (B85.0) and what its new look is made of (B85.1).</summary>
    public struct UpgradeBeat
    {
        public RoofStep step;
        /// <summary>The era's staged first (S.a in a village or town; S.b, R.c held, in the camp): a held moment, the neighbours' line.</summary>
        public bool held;
        /// <summary>R.a in the town for set A: the ground floor tapped into stone.</summary>
        public bool stone;
        public HouseSet set;
        public Era fromEra, toEra;
        public int fromLook, toLook;
        /// <summary>The colours by palette name (render.py's PAL and _derived; CampLife maps them to Palette): old and new roof, old and new walls,
        /// the town A ground floor's new stone (or null), the walls' kind ("course": turf laid in courses), the pile's items; R.c's tent and band.</summary>
        public string roofOld, roofNew, wallOld, wallNew, lowNew, walls, item, tent, band;
        /// <summary>A short line for the cheat's toast: "A: wattle hut → timber frame".</summary>
        public string Name;
    }

    public static class HouseUpgradePick
    {
        /// <summary>B85.0: the beat for a home stepping from (<paramref name="fromEra"/>, <paramref name="fromLook"/>) to (<paramref name="toEra"/>,
        /// <paramref name="toLook"/>) in <paramref name="set"/> (Settlement.NextLookOf), staged if <paramref name="eraFirst"/>
        /// (Settlement.LookPendingIsEraFirst: never a catch-up).</summary>
        public static UpgradeBeat Pick(HouseSet set, Era fromEra, int fromLook, Era toEra, int toLook, bool eraFirst)
        {
            bool c = set == HouseSet.C, catchUp = toEra > fromEra;
            var b = new UpgradeBeat { set = set, fromEra = fromEra, toEra = toEra, fromLook = fromLook, toLook = toLook, held = eraFirst && !catchUp };
            if (!catchUp && toEra == Era.Camp)
            {
                b.step = RoofStep.CampBand; b.tent = "Hide"; b.band = "Ochre"; b.item = "Hide";
                b.Name = $"{set}: tent → painted band" + (b.held ? " (the camp's first: S.b)" : "");
                return b;
            }
            if (catchUp && fromEra == Era.Camp)
            {
                // R.b: tent to hut (a camp → town catch-up, not in B85, plays the same beat on the town house's frame [est])
                b.step = RoofStep.TentToHut; b.tent = "Hide";
                if (c) { b.roofOld = b.roofNew = "Turf"; b.wallOld = b.wallNew = "Loam"; b.walls = "course"; b.item = "Turf"; }
                else { b.roofOld = b.roofNew = "ThatchOld"; b.wallOld = "Wattle"; b.wallNew = "Daub"; b.item = "ThatchOld"; }
                b.Name = $"{set}: tent → {(toEra == Era.Town ? (c ? "red board house" : "jettied house") : c ? "turf hut" : "wattle hut")}";
                return b;
            }
            if (catchUp)
            {
                // R.d: up a storey (village → town)
                b.step = RoofStep.UpAStorey;
                b.roofNew = "Terracotta"; b.item = "Terracotta";
                if (c) { b.roofOld = fromLook > 0 ? "Shingle" : "Turf"; b.wallOld = fromLook > 0 ? "Tar" : "Loam"; b.wallNew = "FaluRed"; }
                else { b.roofOld = fromLook > 0 ? "Thatch" : "ThatchOld"; b.wallOld = fromLook > 0 ? "Plaster" : "Daub"; b.wallNew = "Plaster"; }
                b.Name = $"{set}: {(c ? fromLook > 0 ? "plank longhouse" : "turf hut" : fromLook > 0 ? "timber frame" : "wattle hut")} → {(c ? "red board house" : "jettied house")}";
                return b;
            }
            // R.a (S.a if the era's first): a second look in the village or the town
            b.step = b.held ? RoofStep.FirstRoof : RoofStep.Roofing;
            if (toEra == Era.Town)
            {
                b.roofOld = "Terracotta"; b.roofNew = "Slate"; b.item = "Slate";
                if (c) { b.wallOld = "FaluRed"; b.wallNew = "Ochre"; }
                else { b.wallOld = "PlasterWarm"; b.wallNew = "Plaster"; b.lowNew = "Stone"; b.stone = true; }
                b.Name = $"{set}: {(c ? "red board house → ochre boards on stone" : "jettied house → stone and slate")}";
            }
            else if (c) { b.roofOld = "Turf"; b.roofNew = "Shingle"; b.wallOld = "Loam"; b.wallNew = "Tar"; b.item = "Shingle"; b.Name = "C: turf hut → plank longhouse"; }
            else { b.roofOld = "ThatchOld"; b.roofNew = "Thatch"; b.wallOld = "Daub"; b.wallNew = "Plaster"; b.item = "Thatch"; b.Name = "A: wattle hut → timber frame"; }
            if (b.held) b.Name += " (the era's first: S.a)";
            return b;
        }

        /// <summary>B85.1: the pile's items while the house waits <paramref name="waited"/> months of its <paramref name="maxMonths"/>
        /// (HouseLooks.CatchUpPendingMaxMonths or PendingMaxMonths): two at first, three from a third of the wait, four from two thirds. The era's
        /// staged first has the bigger pile (B85.3: 6–8 items, 0.6–0.8 u out toward the green) [est].</summary>
        public static int PileItems(float waited, int maxMonths, bool first = false)
        {
            float u = maxMonths > 0 ? Mathf.Clamp01(waited / maxMonths) : 1f;
            int step = u >= 2f / 3f ? 2 : u >= 1f / 3f ? 1 : 0;
            return (first ? 6 : 2) + step;
        }

        /// <summary>B85.1/B85.0: the pile at its full size (the "material pile now" cheat, and the beat's own start: four items).</summary>
        public static int PileFull(bool first) => first ? 8 : 4;
    }
}
