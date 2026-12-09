// #925 (building looks wave 2, the trades; research 38, decisions.md 2026-12-07 "Trades looks"): the shop, the bakery, the guildhall, the
// smithy, the town workshops' houses and the village trade buildings, ported from the owner-approved Blender builders in
// F:/GameDev-media/building-looks/trades/trades.py (with houses.py's helpers). They are built with set A's kit (HouseKit, PiecesHouseLooks.cs)
// in the script's own space (x right, y back: the front is -y, z up; game units); the village trade buildings reuse the homes' own builders
// (V2Frame, SetCHouse.Plank) and add the trade. Windows and the shop's opening are #896 lamps: dark by day, lit at night.
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    public static partial class Pieces
    {
        // ---------------- which design ----------------
        /// <summary>#925: the shop's and the bakery's four designs (one look per building, no upgrade): the set's two, by
        /// <see cref="PieceData.houseSet"/> and <see cref="PieceData.houseLook"/> (0 = option 1, 1 = option 2).
        /// Shop: A1 the jettied house with an awning, A2 stone with shutters, C1 the red board house with an awning, C2 the stone and boards
        /// store with a porch. Bakery: A1 with a separate bakehouse, A2 the oven in the gable, C1 a log bakehouse, C2 the oven stack.</summary>
        public enum TradeDesign
        {
            ShopA1, ShopA2, ShopC1, ShopC2, BakeryA1, BakeryA2, BakeryC1, BakeryC2,
            /// <summary>The village trade buildings: the set's village home (A: the lime-washed frame, C: the plank longhouse) + the trade.</summary>
            VShopA, VShopC, VBakeryA, VBakeryC, VWorkshopA, VWorkshopC,
            /// <summary>The village guildhall: the village tavern hall's body (A: framed daub under hipped thatch, C: plank and shingles).</summary>
            VGuildA, VGuildC,
            /// <summary>Drawn in the lot's own units (no fit): the guildhall (the shared A tweak), the smithy (village shingle, town stone), a
            /// town workshop's house (the set's frame or boards; its yard stays <see cref="TradeWorkshop"/>'s).</summary>
            Guildhall, SmithyVillage, SmithyTown, WorkshopA, WorkshopC,
        }

        /// <summary>#925: the design a trade piece draws (its kind, era, set and option). False for a camp (it keeps its tent).</summary>
        public static bool TradeDesignOf(PieceKind kind, Era era, HouseSet set, int option, out TradeDesign t)
        {
            t = default;
            if (era == Era.Camp) return false;
            bool c = set == HouseSet.C, town = era == Era.Town, two = option > 0;
            switch (kind)
            {
                case PieceKind.Shop: t = town ? (c ? (two ? TradeDesign.ShopC2 : TradeDesign.ShopC1) : two ? TradeDesign.ShopA2 : TradeDesign.ShopA1) : c ? TradeDesign.VShopC : TradeDesign.VShopA; return true;
                case PieceKind.Bakery: t = town ? (c ? (two ? TradeDesign.BakeryC2 : TradeDesign.BakeryC1) : two ? TradeDesign.BakeryA2 : TradeDesign.BakeryA1) : c ? TradeDesign.VBakeryC : TradeDesign.VBakeryA; return true;
                case PieceKind.Guildhall: t = town ? TradeDesign.Guildhall : c ? TradeDesign.VGuildC : TradeDesign.VGuildA; return true;
                case PieceKind.Smithy: t = town ? TradeDesign.SmithyTown : TradeDesign.SmithyVillage; return true;
                case PieceKind.Workshop: t = town ? (c ? TradeDesign.WorkshopC : TradeDesign.WorkshopA) : c ? TradeDesign.VWorkshopC : TradeDesign.VWorkshopA; return true;
            }
            return false;
        }

        /// <summary>A fitted design's bounds at the script's size (x left to right, y front to back; houses.py's units), eaves, steps and the
        /// trade props included (measured on the ports: <c>Tools/HouseBench trades</c>). The fit (<see cref="FitTrade"/>) draws it at one
        /// scale, at most <see cref="HouseKCap"/>, centred on the lot: nothing past the lot.</summary>
        struct TSize { public float x0, x1, y0, y1; public TSize(float a, float b, float c, float d) { x0 = a; x1 = b; y0 = c; y1 = d; } }

        static bool Fitted(TradeDesign t) => t < TradeDesign.Guildhall;

        static TSize SizeOf(TradeDesign t) => t switch
        {
            TradeDesign.ShopA1 => new TSize(-0.274f, 0.274f, -0.298f, 0.223f),
            TradeDesign.ShopA2 => new TSize(-0.283f, 0.283f, -0.302f, 0.228f),
            TradeDesign.ShopC1 => new TSize(-0.274f, 0.274f, -0.298f, 0.223f),
            TradeDesign.ShopC2 => new TSize(-0.283f, 0.283f, -0.288f, 0.228f),
            TradeDesign.BakeryA1 => new TSize(-0.314f, 0.348f, -0.325f, 0.237f),
            TradeDesign.BakeryA2 => new TSize(-0.263f, 0.388f, -0.335f, 0.229f),
            TradeDesign.BakeryC1 => new TSize(-0.314f, 0.363f, -0.325f, 0.223f),
            TradeDesign.BakeryC2 => new TSize(-0.263f, 0.397f, -0.335f, 0.229f),
            TradeDesign.VShopA => new TSize(-0.336f, 0.325f, -0.271f, 0.248f),
            TradeDesign.VShopC => new TSize(-0.314f, 0.314f, -0.261f, 0.213f),
            TradeDesign.VBakeryA => new TSize(-0.337f, 0.33f, -0.356f, 0.248f),
            TradeDesign.VBakeryC => new TSize(-0.314f, 0.37f, -0.345f, 0.213f),
            TradeDesign.VWorkshopA => new TSize(-0.337f, 0.472f, -0.256f, 0.248f),
            TradeDesign.VWorkshopC => new TSize(-0.314f, 0.512f, -0.246f, 0.213f),
            TradeDesign.VGuildA => new TSize(-0.423f, 0.423f, -0.285f, 0.274f),
            _ => new TSize(-0.394f, 0.394f, -0.286f, 0.253f), // VGuildC
        };

        /// <summary>The design-to-lot matrix of a fitted design (houses.py's x, y, z to the lot is the kit's swap; this is the scale and the
        /// shift): one scale k = min(<see cref="HouseKCap"/>, the lot over the bounds), the bounds centred on the lot. <paramref name="lotL"/>,
        /// <paramref name="lotR"/>: the lot's sides in the design's x (the village homes' side props stay between them, #919).</summary>
        static Matrix4x4 FitTrade(TradeDesign t, float w, float d, out float k, out float lotL, out float lotR)
        {
            var s = SizeOf(t);
            float bw = s.x1 - s.x0, bd = s.y1 - s.y0;
            if (w <= 0f) w = bw;
            if (d <= 0f) d = bd;
            k = Mathf.Min(HouseKCap, Mathf.Min(w / bw, d / bd));
            float cx = (s.x0 + s.x1) / 2f, cy = (s.y0 + s.y1) / 2f;
            lotL = -w / (2f * k) + cx; lotR = w / (2f * k) + cx;
            var m = Matrix4x4.identity; // a scale and a shift (no TRS: the offline bench runs without the engine)
            m.m00 = k; m.m11 = k; m.m22 = k; m.m03 = -cx * k; m.m23 = -cy * k;
            return m;
        }

        /// <summary>
        /// #925: draws a shop, bakery, guildhall, smithy or village workshop in its trade look. <c>mb.M</c> is the lot's frame on entry (origin =
        /// the lot's middle on the ground, local -z = the front); restored afterwards. <paramref name="set"/>, <paramref name="option"/>: the
        /// building's set and its option (<see cref="PieceData.houseSet"/>, <see cref="PieceData.houseLook"/>; shared buildings ignore them).
        /// A town workshop draws its house here (<see cref="WorkshopHouse"/>) and its yard in <see cref="TradeWorkshop"/>.
        /// </summary>
        public static void DrawTradeLook(MeshBuilder mb, PieceKind kind, Era era, HouseSet set, int option, float w, float d, int seed, Trade trade = Trade.Weaver)
        {
            if (!TradeDesignOf(kind, era, set, option, out var t)) return;
            var saved = mb.M;
            float lotL = -99f, lotR = 99f;
            if (Fitted(t)) mb.M = saved * FitTrade(t, w, d, out _, out lotL, out lotR);
            var use = PartsBegin(mb); // B87/B90: Only draws the counter alone (the rest goes to a scratch builder)
            var k = new HouseKit(use, seed, Phase(seed)) { LotL = lotL, LotR = lotR };
            switch (t)
            {
                case TradeDesign.ShopA1: ShopA1(k); break;
                case TradeDesign.ShopA2: ShopA2(k); break;
                case TradeDesign.ShopC1: ShopC1(k); break;
                case TradeDesign.ShopC2: ShopC2(k); break;
                case TradeDesign.BakeryA1: BakeryA1(k); break;
                case TradeDesign.BakeryA2: BakeryA2(k); break;
                case TradeDesign.BakeryC1: BakeryC1(k); break;
                case TradeDesign.BakeryC2: BakeryC2(k); break;
                case TradeDesign.VShopA: case TradeDesign.VBakeryA: case TradeDesign.VWorkshopA: VillageTrade(k, use, seed, t, false); break;
                case TradeDesign.VShopC: case TradeDesign.VBakeryC: case TradeDesign.VWorkshopC: VillageTrade(k, use, seed, t, true); break;
                case TradeDesign.VGuildA: VillageGuildhall(k, false); break;
                case TradeDesign.VGuildC: VillageGuildhall(k, true); break;
                case TradeDesign.Guildhall: GuildhallTown(k, w, d, seed); break;
                case TradeDesign.SmithyVillage: SmithyLook(k, w, d, false); break;
                case TradeDesign.SmithyTown: SmithyLook(k, w, d, true); break;
                case TradeDesign.WorkshopA: WorkshopHouseOf(k, w, d, trade, false); break;
                case TradeDesign.WorkshopC: WorkshopHouseOf(k, w, d, trade, true); break;
            }
            k.FlushFrames();
            PartsEnd(use, mb);
            mb.lamp = -1f; mb.emission = 0f; mb.sway = 0f;
            mb.M = saved;
        }

        // ---------------- B87 / B90 (#928, #932): the parts that follow the hour ----------------
        /// <summary>Which of a piece's hour-following parts a draw makes: the AS2 / CS1 stall's upper shutter and its props, CV1's fish on
        /// the rack, a shop's or bakery's counter flap (and A2's canopy). <see cref="PartsMode.All"/>: the piece as it always looked, open
        /// (edit mode, the benches). <see cref="PartsMode.Without"/>: the piece less those parts (the box's chunks in play: CampLife draws
        /// them by the hour, DrawTradeParts). <see cref="PartsMode.Only"/>: just the parts, open or shut (<see cref="PartsShut"/>), with
        /// <see cref="PartsFish"/> fish on the rack.</summary>
        public enum PartsMode { All, Without, Only }
        [System.ThreadStatic] public static PartsMode TradeParts;
        [System.ThreadStatic] public static bool PartsShut;
        [System.ThreadStatic] public static int PartsFish;
        [System.ThreadStatic] static MeshBuilder partsOut;

        /// <summary>The builder a look's kit draws into: <paramref name="mb"/>, or with <see cref="PartsMode.Only"/> a scratch one (thrown
        /// away by <see cref="PartsEnd"/>) while the parts go to <paramref name="mb"/>.</summary>
        static MeshBuilder PartsBegin(MeshBuilder mb)
        {
            if (TradeParts != PartsMode.Only) return mb;
            partsOut = mb;
            var s = MeshBuilder.Rent(1);
            s.M = mb.M;
            return s;
        }

        static void PartsEnd(MeshBuilder used, MeshBuilder mb)
        {
            if (used == mb) return;
            used.Free();
            partsOut = null;
        }

        /// <summary>The kit an hour-following part draws with (null: leave it out), in the look's frame as it is now.</summary>
        static HouseKit PartKit(HouseKit k)
        {
            switch (TradeParts)
            {
                case PartsMode.Without: return null;
                case PartsMode.Only:
                    if (partsOut == null) return null;
                    partsOut.M = k.Mb.M;
                    return new HouseKit(partsOut, 0, 0f);
                default: return k;
            }
        }

        /// <summary>Draw the parts shut (only ever with <see cref="PartsMode.Only"/>).</summary>
        static bool PartShut => TradeParts == PartsMode.Only && PartsShut;

        /// <summary>#925: a town workshop's house (the left of the lot; <see cref="TradeWorkshop"/> draws the yard and the sign): set A a
        /// framed, jettied and braced house, set C falu-red boards with white trim; the tanner's roof is slate.</summary>
        public static void WorkshopHouse(MeshBuilder mb, HouseSet set, Trade trade, float w, float d, int seed) =>
            DrawTradeLook(mb, PieceKind.Workshop, Era.Town, set, 0, w, d, seed, trade);

        // ---------------- the body nobody stands in (tester 2026-12-07) ----------------
        /// <summary>A trade look's body starts at this height: every triangle that reaches above it is the building (walls, roof, eaves,
        /// chimney, tower), not its yard (steps, benches, barrels, counters). The tester's measure of "inside the house" (tooling.md 2026-12-07).</summary>
        public const float BodyAbove = 0.30f;

        /// <summary>
        /// Tester 2026-12-07 (people inside the town workshop's house, inside the guildhall): the ground a trade look's body covers, lot-local
        /// rectangles (x, z middle; x, z half sizes), read off the drawn mesh (every triangle reaching above <see cref="BodyAbove"/>): one for a
        /// house, two for the town guildhall (the hall, and the clock tower in front of it, so the ground beside the tower stays open). The
        /// guildhall's spire eave above <see cref="SpireAbove"/> is over heads and doesn't count. A town workshop's yard (TradeWorkshop) is not
        /// drawn here, only its house. PeopleView keeps the dolls out of them (CrowdAvoid.KeepOutBox). Cached per look and size.
        /// </summary>
        public static void TradeBody(PieceKind kind, Era era, HouseSet set, int option, float w, float d, int seed, Trade trade, List<Vector4> into)
        {
            into.Clear();
            if (!TradeDesignOf(kind, era, set, option, out var t)) return;
            var key = (t, Mathf.RoundToInt(w * 1000f), Mathf.RoundToInt(d * 1000f), trade, seed);
            if (!bodyCache.TryGetValue(key, out var rects))
            {
                var mb = new MeshBuilder(1);
                DrawTradeLook(mb, kind, era, set, option, w, d, seed, trade);
                float split = float.NegativeInfinity, cap = float.PositiveInfinity, towerX = 0f;
                if (t == TradeDesign.Guildhall)
                {   // the tower stands in front of the hall: its own box, everything within its width before the hall's front and its eaves
                    GuildhallTower(w, d, out _, out float ts, out _, out float hd, out float hz);
                    split = hz - hd / 2f - 0.06f;
                    towerX = ts / 2f + 0.03f;
                    cap = SpireAbove;
                }
                Vector2 mn0 = new(float.MaxValue, float.MaxValue), mx0 = new(float.MinValue, float.MinValue), mn1 = mn0, mx1 = mx0;
                var v = mb.verts; var tr = mb.tris;
                float above = BodyFloor(mb);
                for (int i = 0; i + 2 < tr.Count; i += 3)
                {
                    Vector3 a = v[tr[i]], b = v[tr[i + 1]], c = v[tr[i + 2]];
                    if (Mathf.Max(a.y, Mathf.Max(b.y, c.y)) <= above || Mathf.Min(a.y, Mathf.Min(b.y, c.y)) >= cap) continue;
                    foreach (var p in new[] { a, b, c })
                    {
                        var q = new Vector2(p.x, p.z);
                        if (p.z < split && Mathf.Abs(p.x) <= towerX) { mn1 = Vector2.Min(mn1, q); mx1 = Vector2.Max(mx1, q); }
                        else { mn0 = Vector2.Min(mn0, q); mx0 = Vector2.Max(mx0, q); }
                    }
                }
                var list = new List<Vector4>(2);
                if (mx0.x >= mn0.x) list.Add(new Vector4((mn0.x + mx0.x) / 2f, (mn0.y + mx0.y) / 2f, (mx0.x - mn0.x) / 2f, (mx0.y - mn0.y) / 2f));
                if (mx1.x >= mn1.x) list.Add(new Vector4((mn1.x + mx1.x) / 2f, (mn1.y + mx1.y) / 2f, (mx1.x - mn1.x) / 2f, (mx1.y - mn1.y) / 2f));
                rects = list.ToArray();
                bodyCache[key] = rects;
            }
            into.AddRange(rects);
        }

        static readonly Dictionary<(TradeDesign, int, int, Trade, int), Vector4[]> bodyCache = new();

        /// <summary>The height a drawn look's body starts at: <see cref="BodyAbove"/>, or 0.6 of its top on a look drawn smaller than that
        /// (a village look fitted to a narrow lot: the plank longhouse's ridge under 0.30).</summary>
        public static float BodyFloor(MeshBuilder mb)
        {
            float top = 0f;
            foreach (var p in mb.verts) top = Mathf.Max(top, p.y);
            return Mathf.Min(BodyAbove, top * 0.6f);
        }

        // ---------------- the spots people use (CampLife, the B90 spec) ----------------
        /// <summary>#925: where people meet a trade building, lot-local (x, z on the ground; y up). The door people go in at (the bakery's
        /// B58.c crust-wait reads it), the counter a shop or bakery serves over (its middle, its top's height and its length: B90), the bench
        /// (the bench of loaves; the C2 store's porch bench) and the smithy's anvil and tub, the guildhall's tower door.</summary>
        public struct TradeFace
        {
            public Vector2 door;
            public float frontZ;
            public bool hasCounter;
            public Vector2 counter;
            public float counterY, counterLen;
            public bool hasBench;
            public Vector2 bench;
            /// <summary>#935: the shop door's top and the counter opening's top over the ground (0: not known; CampLife keeps B90's counter top
            /// + 0.083 for the opening).</summary>
            public float doorTop, openTop;
        }

        /// <summary>The design's door, counter and bench in its own space (houses.py's x, y; the counter's height z), then fitted to the lot.</summary>
        public static bool TradeLookFace(PieceData p, out TradeFace f) => TradeLookFace(p.kind, p.era, p.houseSet, p.houseLook, p.w, p.d, out f);

        public static bool TradeLookFace(PieceKind kind, Era era, HouseSet set, int option, float w, float d, out TradeFace f)
        {
            f = default;
            if (!TradeDesignOf(kind, era, set, option, out var t)) return false;
            // the door's middle and the body's front (y); the counter's middle (x, y out from the wall), height and length; the bench
            float dx, fy, cx = 0f, cy = 0f, cz = 0f, cl = 0f, bx = 0f, by = 0f, dtop = 0f, otop = 0f;
            bool counter = false, bench = false;
            void Counter(float u, float front, float zc, float len, float outw) { counter = true; cx = u; cy = front - outw / 2f - 0.002f; cz = zc + 0.006f; cl = len; }
            switch (t)
            {
                case TradeDesign.ShopA1: dx = 0.15f; fy = -0.17f; Counter(-0.085f, fy, 0.096f, 0.22f, 0.06f); dtop = 0.06f + ShopDoorH; otop = 0.1f + ShopA1OpenH; break;
                case TradeDesign.ShopA2: dx = 0.14f; fy = -0.18f; Counter(-0.1f, fy, 0.056f, 0.22f, 0.06f); dtop = ShopDoorH; otop = 0.06f + 0.13f; break;
                case TradeDesign.ShopC1: dx = 0.13f; fy = -0.17f; Counter(-0.09f, fy, 0.091f, 0.2f, 0.06f); break;
                case TradeDesign.ShopC2: dx = 0.15f; fy = -0.18f; Counter(-0.11f, fy, 0.058f, 0.2f, 0.06f); bench = true; bx = 0.25f - 0.02f; by = -0.18f - 0.05f; break;
                case TradeDesign.BakeryA1: dx = -0.06f + 0.1f; fy = -0.17f; Counter(-0.15f, fy, 0.101f, 0.15f, 0.06f); bench = true; bx = -0.12f; by = -0.3f; break;
                case TradeDesign.BakeryA2: dx = 0.1f; fy = -0.18f; Counter(-0.11f, fy, 0.056f, 0.15f, 0.06f); bench = true; bx = -0.1f; by = -0.31f; break;
                case TradeDesign.BakeryC1: dx = -0.06f + 0.1f; fy = -0.17f; Counter(-0.16f, fy, 0.083f, 0.15f, 0.06f); bench = true; bx = -0.12f; by = -0.3f; break;
                case TradeDesign.BakeryC2: dx = 0.1f; fy = -0.18f; Counter(-0.1f, fy, 0.058f, 0.15f, 0.06f); bench = true; bx = -0.1f; by = -0.31f; break;
                case TradeDesign.VShopA: dx = 0.1f; fy = -0.17f; Counter(-0.13f, fy, 0.155f, 0.12f, 0.06f); break;
                case TradeDesign.VShopC: dx = 0.06f; fy = -0.16f; Counter(-0.15f, fy, 0.125f, 0.12f, 0.06f); break;
                case TradeDesign.VBakeryA: dx = 0.1f; fy = -0.17f; bench = true; bx = -0.1f; by = -0.17f - 0.16f; break;
                case TradeDesign.VBakeryC: dx = 0.06f; fy = -0.16f; bench = true; bx = -0.1f; by = -0.16f - 0.16f; break;
                case TradeDesign.VWorkshopA: dx = 0.1f; fy = -0.17f; break;
                case TradeDesign.VWorkshopC: dx = 0.06f; fy = -0.16f; break;
                case TradeDesign.VGuildA: case TradeDesign.VGuildC: dx = 0f; fy = -0.19f; bench = true; bx = 0.18f; by = -0.19f - 0.07f; break;
                case TradeDesign.Guildhall:
                {
                    GuildhallTower(w, d, out float ty, out float ts, out _, out _, out _);
                    dx = 0f; fy = ty - ts / 2f; break;
                }
                case TradeDesign.SmithyVillage: case TradeDesign.SmithyTown: dx = SmithyDoorU; fy = 0.04f - d * 0.55f / 2f; break;
                default: // a town workshop's house
                {
                    WorkshopBody(w, d, out float hx, out float hz, out float hw, out float hd);
                    dx = hx + hw * 0.2f; fy = hz - hd / 2f; break;
                }
            }
            if (Fitted(t))
            {
                var m = FitTrade(t, w, d, out _, out _, out _);
                Vector2 Lot(float x, float y) { var q = m.MultiplyPoint3x4(new Vector3(x, 0f, y)); return new Vector2(q.x, q.z); }
                f.door = Lot(dx, fy); f.frontZ = Lot(0f, fy).y;
                if (counter) { f.hasCounter = true; f.counter = Lot(cx, cy); f.counterY = m.m11 * cz; f.counterLen = m.m00 * cl; }
                f.doorTop = m.m11 * dtop; f.openTop = m.m11 * otop;
                if (bench) { f.hasBench = true; f.bench = Lot(bx, by); }
            }
            else
            {
                f.door = new Vector2(dx, fy); f.frontZ = fy;
                if (bench) { f.hasBench = true; f.bench = new Vector2(bx, by); }
            }
            return true;
        }

        /// <summary>#925: the smithy's kept spots (Pieces.Smithy's numbers, unchanged): the anvil on its stump, the quench tub 0.12 to its right, the
        /// forge stack through the roof. Lot-local x, z.</summary>
        public static Vector2 SmithyAnvil(float w, float d) => new(-w * 0.15f, -d * 0.36f);
        public static Vector2 SmithyTub(float w, float d) => SmithyAnvil(w, d) + new Vector2(0.12f, 0f);
        public static Vector2 SmithyStack(float w, float d) => new(w * 0.28f, 0.1f);
        /// <summary>The forge door's middle along the front (the glow of the hearth behind the anvil).</summary>
        const float SmithyDoorU = -0.04f;

        /// <summary>#925: the guildhall's clock tower door (front middle, at the tower's foot), lot-local x, z: kept from TownGuildhall.</summary>
        /// <summary>The one part of a trade look allowed past its lot: the guildhall's slate spire eave, over the street in front by at most
        /// this much, only above <see cref="SpireAbove"/> (high over heads and the street's traffic; the owner approved the spire's width).</summary>
        public const float SpireOverStreet = 0.04f, SpireAbove = 0.8f;

        public static Vector2 GuildhallTowerDoor(float w, float d) { GuildhallTower(w, d, out float ty, out float ts, out _, out _, out _); return new Vector2(0f, ty - ts / 2f); }

        static void GuildhallTower(float w, float d, out float ty, out float ts, out float hw, out float hd, out float hz)
        {
            hw = w * 0.9f; hd = Mathf.Min(d * 0.62f, 0.3f); hz = d / 2f - hd / 2f - 0.03f;
            ts = 0.15f; ty = hz - hd / 2f - 0.05f; // the tower where TownGuildhall had it (its door is a kept spot)
            // the slate eaves inside the lot: the hall 0.1 narrower than the lot, its back 0.032 in (its front stays)
            hw = w - 0.1f; hd -= 0.032f; hz -= 0.016f;
        }

        static void WorkshopBody(float w, float d, out float hx, out float hz, out float hw, out float hd)
        {
            hd = Mathf.Min(0.3f, d * 0.7f); hx = -w * 0.24f + 0.006f; hz = d / 2f - hd / 2f - 0.03f; hw = w * 0.48f - 0.004f; // TradeWorkshop's, left wall 0.008 in (side timbers and short gable eaves inside the lot), right wall 0.004 short of the yard's barrels (#925 Editor pass)
        }

        // ---------------- colours (trades.py's palette mixes) ----------------
        static Color Hx(int rgb) => new(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        static readonly Color TGold = Hx(0xF0C75E);
        static readonly Color TLoaf = Mix(TGold, Palette.WoodLight, 0.45f);
        static readonly Color TLoafDark = Mix(TLoaf, Palette.Bark, 0.3f);
        static readonly Color TWhitewash = Mix(Palette.Plaster, Palette.Stone, 0.15f);
        static readonly Color TSmoke = Mix(Palette.Stone, Palette.Iron, 0.25f);
        /// <summary>Set C's colours as its homes draw them (PiecesHouseSetC.cs: the falu red kept at 20 % toward Ember, #895).</summary>
        static readonly Color TFalu = Mix(Palette.Terracotta, Palette.Ember, 0.2f);
        static readonly Color TFaluDark = Mix(TFalu, Palette.Bark, 0.15f);
        static readonly Color TOchre = Mix(Palette.Thatch, Palette.PlasterWarm, 0.35f);
        static readonly Color TTar = Mix(Palette.Timber, Palette.Iron, 0.45f);
        static readonly Color TShingle = Mix(Palette.WoodLight, Palette.Rock, 0.45f);
        static readonly Color TShingleDark = Mix(TShingle, Palette.Bark, 0.3f);
        static readonly Color TBakeDoor = Hx(0x7A5A3A);
        static readonly Color TNameBoard = Mix(TTar, Palette.Slate, 0.3f);
        /// <summary>Research 38: the canvas and the banners are muted (Canvas mixed toward a tunic colour); the goods carry the colour.</summary>
        static Color Mute(Color c, float t = 0.4f) => Mix(c, Palette.Canvas, t);
        static Color Tun(int i) => Palette.Tunics[i % Palette.Tunics.Length];

        // ---------------- shared trade props ----------------
        static float FrontY(HBody b) => b.cy - b.d / 2f;

        /// <summary>A wide shop opening in the front wall: #896's lamp (dark inside by day, the warm light at night: "the shop opening becomes a
        /// lit window"), a frame or a painted trim round it; the frame keeps clear.</summary>
        static void Opening(HouseKit k, HBody b, float u, float zlo, float w, float h, Color? trim = null)
        {
            b.Gap(Front, u, w + 0.03f, zlo - 0.012f, zlo + h + 0.014f);
            var tc = trim ?? Palette.Timber;
            k.Lit(b, Front, u, zlo + h / 2f, w, h, 0.004f, HHole, k.PhaseAt(zlo + h / 2f));
            for (int du = -1; du <= 1; du += 2) k.FBox(b, Front, u + du * (w / 2f + 0.008f), zlo + h / 2f, 0.016f, h + 0.016f, 0.012f, tc);
            k.FBox(b, Front, u, zlo + h + 0.009f, w + 0.04f, 0.018f, 0.014f, tc);
        }

        /// <summary>A shelf inside the opening with goods on it (seen through it).</summary>
        static void Shelves(HouseKit k, HBody b, float u, float zlo, float w, float h, Color[] goods)
        {
            k.FBox(b, Front, u, zlo + h * 0.55f, w * 0.9f, 0.006f, 0.006f, Palette.WoodLight);
            for (int i = 0; i < 4; i++) k.FBox(b, Front, u - w * 0.33f + i * w * 0.22f, zlo + h * 0.55f + 0.015f, 0.03f, 0.024f, 0.005f, goods[i % goods.Length], 0f, 0.001f);
        }

        delegate void Good(HouseKit k, float x, float y, float z);

        /// <summary>The lower shutter folded down onto two iron brackets: the counter (B90: the spot the shopkeeper serves over), its goods on it.</summary>
        static void Counter(HouseKit look, HBody b, float u, float zc, float w, Good[] goods, float outw = 0.06f, Color? col = null)
        {
            var k = PartKit(look); // B90: the counter follows the hour (CampLife draws it apart in play)
            if (k == null) return;
            float fy = FrontY(b);
            if (PartShut)
            {   // B90.a: shut, the flap folded up against the opening (ShopGeo.FlapUp), its edge on top; the goods taken in
                k.Box(new Vector3(b.cx + u, fy - 0.009f, zc + outw / 2f - 0.006f), new Vector3(w, 0.012f, outw), col ?? Palette.WoodLight);
                k.Box(new Vector3(b.cx + u, fy - 0.009f, zc + outw - 0.006f), new Vector3(w, 0.02f, 0.006f), Palette.Timber);
                return;
            }
            k.Box(new Vector3(b.cx + u, fy - outw / 2f - 0.002f, zc), new Vector3(w, outw, 0.012f), col ?? Palette.WoodLight);
            k.Box(new Vector3(b.cx + u, fy - outw - 0.002f, zc - 0.004f), new Vector3(w, 0.006f, 0.02f), Palette.Timber); // the shutter's edge
            for (int s = -1; s <= 1; s += 2)
                k.Box(new Vector3(b.cx + u + s * w * 0.4f, fy - outw * 0.45f, zc - 0.028f), new Vector3(0.008f, outw * 0.95f, 0.008f), Palette.Iron, R3.Rot(x: -42f));
            for (int i = 0; i < goods.Length; i++)
            {
                float x = b.cx + u - w * 0.36f + i * (w * 0.72f) / Mathf.Max(1, goods.Length - 1);
                goods[i](k, x, fy - outw * 0.5f, zc + 0.006f);
            }
        }

        /// <summary>A canvas awning off the front wall in strips (a muted stripe), a short valance, iron rods back to the wall.</summary>
        static void Awning(HouseKit k, HBody b, float u, float z, float w, float length, Color[] cols, float slope = 24f)
        {
            float fy = FrontY(b); int n = cols.Length < 4 ? cols.Length * 2 : cols.Length;
            float a = slope * Mathf.Deg2Rad, cy = fy - Mathf.Cos(a) * length / 2f - 0.004f, cz = z - Mathf.Sin(a) * length / 2f;
            for (int i = 0; i < n; i++)
            {
                float x = b.cx + u - w / 2f + (i + 0.5f) * w / n;
                var c = cols[i % cols.Length];
                k.Box(new Vector3(x, cy, cz), new Vector3(w / n + 0.0005f, length, 0.008f), c, R3.Rot(x: slope));
                k.Box(new Vector3(x, fy - Mathf.Cos(a) * length - 0.004f, z - Mathf.Sin(a) * length - 0.012f), new Vector3(w / n, 0.004f, 0.024f), c);
            }
            for (int s = -1; s <= 1; s += 2)
                k.Box(new Vector3(b.cx + u + s * (w / 2f - 0.01f), fy - Mathf.Cos(a) * length / 2f, z + 0.02f - Mathf.Sin(a) * length * 0.3f), new Vector3(0.005f, length, 0.005f), Palette.Iron, R3.Rot(x: -12f));
        }

        /// <summary>The upper shutter lifted and propped out over the counter (the medieval shop's other half).</summary>
        static void ShutterCanopy(HouseKit look, HBody b, float u, float ztop, float w, float h)
        {
            var k = PartKit(look); // B90: A2's canopy follows the counter (closed 0, propped 105: ShopGeo.CanopyUp)
            if (k == null) return;
            float fy = FrontY(b); var hinge = new Vector3(b.cx + u, fy - 0.006f, ztop);
            var R = R3.Rot(x: PartShut ? 0f : -105f);
            k.Box(hinge + R.Mul(new Vector3(0, 0, -h / 2f)), new Vector3(w, 0.01f, h), Palette.WoodLight, R);
            k.Box(hinge + R.Mul(new Vector3(0, 0.006f, -h / 2f)), new Vector3(w * 0.2f, 0.004f, h), Palette.Timber, R);
            if (PartShut) return;
            var tip = hinge + R.Mul(new Vector3(0, 0, -h));
            for (int s = -1; s <= 1; s += 2) // props from the wall to the board's outer edge
            {
                var a = new Vector3(b.cx + u + s * w * 0.42f, fy, ztop - 0.07f);
                var c = new Vector3(tip.x + s * w * 0.42f, tip.y + 0.01f, tip.z - 0.004f);
                var dd = c - a;
                k.Prism(a, 0.004f, 0.004f, dd.magnitude, 4, Palette.Timber, R3.Up(dd));
            }
        }

        /// <summary>A small pent roof on the front wall (C2's porch).</summary>
        static void Pentice(HouseKit k, HBody b, float u, float z, float w, float outw, Color col, Color rim, float slope = 30f)
        {
            float fy = FrontY(b), a = slope * Mathf.Deg2Rad, L = outw / Mathf.Cos(a);
            k.Box(new Vector3(b.cx + u, fy - outw / 2f, z - Mathf.Tan(a) * outw / 2f), new Vector3(w, L, 0.016f), col, R3.Rot(x: slope));
            k.Box(new Vector3(b.cx + u, fy - outw, z - Mathf.Tan(a) * outw - 0.004f), new Vector3(w, 0.012f, 0.012f), rim);
        }

        enum SignIcon { Loaf, Scales, Shoe }

        /// <summary>A hanging sign on an iron bracket, painted both sides: a gilded loaf, the shop's scales, the smith's horseshoe.</summary>
        static void TradeSign(HouseKit k, HBody b, float u, float v, SignIcon icon)
        {
            b.Face(Front, out var o, out var ud, out var nn, out _);
            var bas = o + ud * u + new Vector3(0, 0, v);
            var R = R3.Cols(ud, nn, new Vector3(0, 0, 1));
            k.Box(bas + nn * 0.05f, new Vector3(0.01f, 0.1f, 0.01f), Palette.Iron, R);
            k.Box(bas + nn * 0.03f + new Vector3(0, 0, -0.025f), new Vector3(0.007f, 0.007f, 0.05f), Palette.Iron, R * R3.RX(45f));
            var sc = bas + nn * 0.075f + new Vector3(0, 0, -0.045f);
            for (int s = -1; s <= 1; s += 2) k.Box(sc + nn * (s * 0.022f) + new Vector3(0, 0, 0.027f), new Vector3(0.003f, 0.003f, 0.016f), Palette.Iron, R);
            if (icon == SignIcon.Loaf)
            {
                k.Box(sc, new Vector3(0.012f, 0.08f, 0.055f), Palette.Timber, R);
                Ball(k, sc + new Vector3(0, 0, 0.002f), 0.03f, TLoaf, new Vector3(0.9f, 1.35f, 0.7f));
                for (int s = -1; s <= 1; s++) k.Box(sc + nn * (s * 0.014f) + new Vector3(0, 0, 0.018f), new Vector3(0.034f, 0.004f, 0.004f), TLoafDark, R);
                return;
            }
            k.Box(sc, new Vector3(0.013f, 0.088f, 0.073f), Palette.Timber, R); // (the script's lighter board sat inside this one, unseen: left out)
            for (int sx = -1; sx <= 1; sx += 2)
            {
                var c = sc + ud * (sx * 0.007f);
                if (icon == SignIcon.Scales)
                {
                    k.Box(c + new Vector3(0, 0, 0.012f), new Vector3(0.004f, 0.05f, 0.005f), TGold, R);
                    k.Box(c, new Vector3(0.004f, 0.005f, 0.03f), TGold, R);
                    for (int s = -1; s <= 1; s += 2) k.Box(c + nn * (s * 0.022f) + new Vector3(0, 0, -0.008f), new Vector3(0.004f, 0.02f, 0.005f), TGold, R);
                }
                else
                {
                    for (int s = -1; s <= 1; s += 2) k.Box(c + nn * (s * 0.012f) + new Vector3(0, 0, -0.002f), new Vector3(0.004f, 0.008f, 0.035f), Palette.Iron, R);
                    k.Box(c + new Vector3(0, 0, 0.016f), new Vector3(0.004f, 0.032f, 0.008f), Palette.Iron, R);
                }
            }
        }

        /// <summary>houses.py's ball (a loaf, the sign's loaf): seg x rings faces, wound away from its middle.</summary>
        static void Ball(HouseKit k, Vector3 c, float r, Color col, Vector3 sc, int seg = 6, int rings = 3)
        {
            Vector3 Pt(int i, int j)
            {
                float th = Mathf.PI * i / rings, ph = 2f * Mathf.PI * j / seg;
                return c + new Vector3(Mathf.Sin(th) * Mathf.Cos(ph) * r * sc.x, Mathf.Sin(th) * Mathf.Sin(ph) * r * sc.y, Mathf.Cos(th) * r * sc.z);
            }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < seg; j++)
                {
                    Vector3 a = Pt(i, j), b = Pt(i, j + 1), cc = Pt(i + 1, j + 1), dd = Pt(i + 1, j);
                    if (i == 0) k.Face(col, c, a, cc, dd);
                    else if (i == rings - 1) k.Face(col, c, a, b, cc);
                    else k.Face(col, c, a, b, cc, dd);
                }
        }

        static void Loaf(HouseKit k, float x, float y, float z, float r = 0.018f) => Ball(k, new Vector3(x, y, z + r * 0.6f), r, TLoaf, new Vector3(1.35f, 0.9f, 0.7f));
        static Good Bolt(Color col) => (k, x, y, z) => k.Prism(new Vector3(x - 0.022f, y, z + 0.012f), 0.011f, 0.011f, 0.044f, 6, col, R3.Rot(y: 90f), top: Mix(col, Palette.Plaster, 0.3f));
        static Good Jar(Color col) => (k, x, y, z) => k.Prism(new Vector3(x, y, z), 0.011f, 0.009f, 0.026f, 6, col, top: HHole);
        static readonly Good Basket = (k, x, y, z) => k.Prism(new Vector3(x, y, z), 0.016f, 0.02f, 0.018f, 7, HWattle, top: Mix(Palette.Ember, Palette.Canvas, 0.3f));
        static readonly Good SmallLoaf = (k, x, y, z) => Loaf(k, x, y, z, 0.016f);
        static readonly Good[] Loaves = { SmallLoaf, SmallLoaf, SmallLoaf };

        /// <summary>The bench of loaves before the bakery (B58.c's bakery: the loaves set out in the morning).</summary>
        static void LoafBench(HouseKit k, float x, float y, float ln = 0.17f)
        {
            k.Bench(x, y, ln);
            for (int i = 0; i < 3; i++) Loaf(k, x - ln * 0.3f + i * ln * 0.3f, y, 0.052f);
        }

        static void TradeCrates(HouseKit k, float x, float y)
        {
            k.Box(new Vector3(x, y, 0.025f), new Vector3(0.05f, 0.05f, 0.05f), Palette.WoodLight, R3.Rot(z: 8f));
            k.Box(new Vector3(x + 0.055f, y + 0.01f, 0.022f), new Vector3(0.045f, 0.045f, 0.044f), Mix(Palette.WoodLight, Palette.Bark, 0.3f), R3.Rot(z: -12f));
            k.Box(new Vector3(x + 0.02f, y + 0.005f, 0.064f), new Vector3(0.04f, 0.04f, 0.034f), Palette.WoodLight, R3.Rot(z: 20f));
        }

        /// <summary>Faggots for the oven: three bundles of sticks and a straw band.</summary>
        static void WoodBundle(HouseKit k, float x, float y)
        {
            for (int i = 0; i < 3; i++)
                k.Prism(new Vector3(x - 0.06f, y + (i - 1) * 0.022f, 0.015f + (i % 2) * 0.016f), 0.012f, 0.012f, 0.12f, 5, Mix(Palette.Bark, Palette.Thatch, 0.3f), R3.Rot(y: 90f));
            k.Box(new Vector3(x, y, 0.025f), new Vector3(0.008f, 0.07f, 0.036f), Palette.Straw);
        }

        static void Anvil(HouseKit k, float x, float y)
        {
            k.Prism(new Vector3(x, y, 0), 0.03f, 0.028f, 0.055f, 7, Palette.Bark, top: Palette.WoodLight);
            k.Box(new Vector3(x, y, 0.065f), new Vector3(0.07f, 0.03f, 0.02f), Palette.Iron);
            k.Box(new Vector3(x, y, 0.058f), new Vector3(0.03f, 0.022f, 0.012f), Palette.Iron);
            k.Prism(new Vector3(x + 0.035f, y, 0.065f), 0.012f, 0f, 0.04f, 5, Palette.Iron, R3.Rot(y: 90f));
        }

        static void Tub(HouseKit k, float x, float y)
        {
            k.Prism(new Vector3(x, y, 0), 0.035f, 0.032f, 0.06f, 8, Palette.Bark, top: Mix(Palette.Slate, HHole, 0.4f));
            foreach (float f in new[] { 0.2f, 0.75f }) k.Prism(new Vector3(x, y, 0.06f * f), 0.036f, 0.036f, 0.006f, 8, Palette.Iron, cap: false);
        }

        /// <summary>A bread oven's bulge: half a dome out of a wall (<paramref name="alongY"/>: it faces +y, else +x).</summary>
        static void OvenDome(HouseKit k, float x, float y, float z, float r, Color col, bool alongY = false)
        {
            var mid = new Vector3(x, y, z + r * 0.3f);
            Vector3 P(float a, float t)
            {
                float h = Mathf.Cos(t) * r, dx = Mathf.Cos(a) * h, dy = Mathf.Sin(a) * h;
                return new Vector3(x + (alongY ? dy : dx), y + (alongY ? dx : dy), z + Mathf.Sin(t) * r);
            }
            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 8; j++)
                {
                    float a0 = -Mathf.PI / 2f + Mathf.PI * j / 8f, a1 = -Mathf.PI / 2f + Mathf.PI * (j + 1) / 8f;
                    float t0 = Mathf.PI / 2f * i / 3f, t1 = Mathf.PI / 2f * (i + 1) / 3f;
                    if (i == 2) k.Face(col, mid, P(a0, t0), P(a1, t0), P(a0, t1));
                    else k.Face(col, mid, P(a0, t0), P(a1, t0), P(a1, t1), P(a0, t1));
                }
        }

        /// <summary>Stone courses: thin lines across a whole face.</summary>
        static void Courses(HouseKit k, HBody b, int f, float z0, float z1, float step, Color col)
        {
            b.Face(f, out _, out _, out _, out float L);
            for (float z = z0 + step; z < z1 - 0.01f; z += step) k.FBox(b, f, 0, z, L, 0.004f, 0.002f, col);
        }

        /// <summary>Quoins at the named corners, big and small in turn.</summary>
        static void Quoins(HouseKit k, float cx, float cy, float w, float d, float z0, float z1, Color col, int n = 5, bool backToo = false, bool leftOnly = false)
        {
            float hh = (z1 - z0) / n;
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
            {
                if (sy > 0 && !backToo) continue;
                if (leftOnly && sx > 0) continue;
                for (int i = 0; i < n; i++)
                {
                    bool big = i % 2 == 0;
                    k.Box(new Vector3(cx + sx * (w / 2f - 0.012f), cy + sy * (d / 2f - 0.012f), z0 + hh * (i + 0.5f)), new Vector3(big ? 0.04f : 0.032f, big ? 0.032f : 0.04f, hh * 0.92f), col);
                }
            }
        }

        /// <summary>A few odd stones on a face (houses.py's rng.uniform scatter), clear of the openings.</summary>
        static void Stones(HouseKit k, HBody b, int f, int n, float ulo, float uhi, float zlo, float zhi, Color a, Color c)
        {
            for (int i = 0; i < n; i++)
            {
                float u = k.Uni(ulo, uhi), v = k.Uni(zlo, zhi);
                bool hit = false;
                foreach (var g in b.gaps[f]) if (u + 0.02f > g.x && u - 0.02f < g.y && v + 0.011f > g.z && v - 0.011f < g.w) hit = true;
                if (!hit) k.FBox(b, f, u, v, 0.04f, 0.022f, 0.002f, i % 2 == 1 ? c : a);
            }
        }

        /// <summary>Upright boards over a wall face, cut round its doors and windows (draw the openings first; set C's rule 2).</summary>
        static void Planks(HouseKit k, HBody b, int f, float z0, float z1, Color[] cols, float step = 0.035f)
        {
            b.Face(f, out _, out _, out _, out float L);
            int n = (int)(L / step);
            for (int i = 0; i < n; i++)
            {
                float u = -L / 2f + step * (i + 0.5f), hw = step * 0.45f;
                foreach (var p in CutRect(new Vector4(u - hw, u + hw, z0, z1), b.gaps[f]))
                    if (p.y - p.x > 0.004f && p.w - p.z > 0.006f)
                        k.FBox(b, f, (p.x + p.y) / 2f, (p.z + p.w) / 2f, p.y - p.x, p.w - p.z, 0.006f, cols[i % cols.Length]);
            }
        }

        /// <summary>The rectangle (u from, u to, z from, z to) minus a face's openings: the pieces left (PiecesHouseSetC's Cut).</summary>
        static List<Vector4> CutRect(Vector4 r, List<Vector4> gaps)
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

        /// <summary>Crossed gable boards at the ridge's ends (houses.py's finials).</summary>
        static void Finials(HouseKit k, float cy, float ze, float rh, float[] xs, Color col)
        {
            foreach (float x in xs)
                for (int s = -1; s <= 1; s += 2)
                {
                    var a = new Vector3(x, cy - s * 0.01f, ze + rh - 0.02f);
                    k.Box(a + new Vector3(0, s * 0.03f, 0.04f), new Vector3(0.014f, 0.012f, 0.11f), col, R3.Rot(x: 38f * s));
                }
        }

        /// <summary>A louvre on the ridge in a given roof colour (the kit's is thatch): a glow at its vent at night.</summary>
        static void LouvreOf(HouseKit k, float x, float y, float z, Color col)
        {
            k.Box(new Vector3(x, y, z + 0.025f), new Vector3(0.06f, 0.05f, 0.05f), Palette.Timber);
            var vb = new HBody(x, y, 0.06f, 0.05f);
            k.Lit(vb, Front, 0f, z + 0.03f, 0.04f, 0.025f, 0.004f, HHole, k.PhaseAt(0f));
            k.Gable(x, y, z + 0.05f, 0.06f, 0.05f, 0.03f, col, oh: 0.012f, t: 0.01f);
        }

        /// <summary>The fire's own glow (the oven's mouth, the forge's hearth): emission 1 by day and night, like the old smithy's.</summary>
        static void Glow(HouseKit k, HBody b, int f, float u, float v, float su, float sv, float depth)
        {
            k.Mb.emission = 1f;
            k.FBox(b, f, u, v, su, sv, depth, Palette.Fire);
            k.Mb.emission = 0f;
        }

        /// <summary>Set C's white board under each gable's verge (PiecesHouseSetC.Boards, the tester's 2026-12-04 fix: it ends where the
        /// roof's underside comes down to it).</summary>
        static void GableBoards(HouseKit k, float cx, float W, float D, float ze, float rh, float oh = 0.05f, float t = 0.03f)
        {
            const float bh = 0.02f;
            float hd = D / 2f, zl = ze + t + rh * 0.02f / hd, ez = zl - rh * oh / hd, zc = ze + rh * 0.5f;
            float uEnd = (zc + bh / 2f + t - ez) / (zl + rh - ez), half = (hd + oh) * (1f - uEnd);
            for (int sx = -1; sx <= 1; sx += 2) k.Box(new Vector3(cx + sx * (W / 2f + 0.034f), 0f, zc), new Vector3(0.012f, 2f * half, bh), Palette.Plaster);
        }

        // ================================================================ the shop (redo: the set's town home + a shopfront)
        static readonly Color[] TerraBands = { Palette.Terracotta, HTerraDark }, SlateBands = { Palette.Slate, HSlateDark };

        /// <summary>#935 (owner 2026-12-08, the mix): the town shops' doors 15% taller (0.17 → 0.195), shop A1's opening 11% (its top +0.017 u as
        /// drawn: 0.12 → 0.145 tall) under an awning 12% shorter (0.13 → 0.115). TradeLookFace reads the same numbers.</summary>
        internal const float ShopDoorH = 0.195f, ShopA1OpenH = 0.145f;

        /// <summary>A, option 1: the jettied town home (T1Jetty), its ground floor opened into a shop: the lower shutter folded down as the
        /// counter, a canvas awning under the jetty, the door on the right.</summary>
        static void ShopA1(HouseKit k)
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
            k.Gable(0, -jt / 2f, ze, w, d + jt, rh, Palette.Terracotta, oh: 0.05f, ohx: 0.04f, t: 0.03f, rim: HTerraDark, sag: SSag * 0.6f, nseg: 6, nx: 3, bands: TerraBands);
            // (the ridge cap sits inside the lifted roof, unseen: left out, as T1Jetty)
            k.ChimneyBrick(0.12f, 0.07f, ze, ze + rh + 0.08f);
            // the shopfront: a wide opening on the left, the counter, goods, an awning under the jetty
            const float ou = -0.085f, ow = 0.22f, oz = z0 + 0.03f, oh = ShopA1OpenH;
            Opening(k, b, ou, oz, ow, oh);
            Shelves(k, b, ou, oz, ow, oh, new[] { Mute(Tun(1)), Mute(Tun(3)), TGold, Mute(Tun(0)) });
            Counter(k, b, ou, oz - 0.004f, ow, new[] { Bolt(Mute(Tun(1), 0.3f)), Basket, Jar(Palette.Terracotta), Bolt(Mute(Tun(4), 0.3f)) });
            Awning(k, b, ou, zu - 0.02f, ow + 0.04f, 0.115f /* #935: 0.13 → 0.115 */, new[] { Palette.Canvas, Mute(Tun(0), 0.45f) });
            k.Window(bu, Front, -0.12f, zu + 0.11f, 0.075f, 0.07f, HouseKit.Win.Glazed, flowers: true);
            k.Window(bu, Front, 0.12f, zu + 0.11f, 0.075f, 0.07f, HouseKit.Win.Glazed);
            k.Window(bu, Left, 0f, zu + 0.11f, 0.06f, 0.06f, HouseKit.Win.Glazed);
            k.BackWindow(b, -0.1f, z0 + 0.12f, 0.07f, 0.065f, HouseKit.Win.Glazed); // owner 2026-12-06: every house's back has one
            k.Door(b, Front, 0.15f, 0.09f, ShopDoorH, HouseKit.DoorKind.Hood, z0 - 0.01f, HDoorGreen);
            k.FBox(b, Front, 0.15f, z0 - 0.012f, 0.12f, 0.02f, 0.05f, Palette.RockLight); // the doorstep
            // the script's crates stood beside the house, past the lot (a shop lot has no room there): at the front right corner, clear of the step
            TradeCrates(k, w / 2f - 0.07f, -d / 2f - 0.07f);
        }

        /// <summary>A, option 2: the stone-and-slate town home (T2Stone), a stone shopfront with both shutters open: the lower one the counter,
        /// the upper one propped out as a canopy; a painted sign (scales), a lantern.</summary>
        static void ShopA2(HouseKit k)
        {
            const float w = 0.5f, d = 0.36f, g = 0.27f, u = 0.2f;
            var b = new HBody(0, 0, w, d);
            k.Wall(new Vector3(0, 0, g / 2f), new Vector3(w, d, g), Palette.Stone);
            Quoins(k, 0, 0, w, d, 0.005f, g - 0.01f, Palette.RockLight);
            const float ou = -0.1f, ow = 0.22f, oz = 0.06f, oh = 0.13f;
            Opening(k, b, ou, oz, ow, oh, Palette.RockLight);
            k.Door(b, Front, 0.14f, 0.09f, ShopDoorH, HouseKit.DoorKind.Painted, 0f, Tun(1));
            k.Window(b, Right, 0, 0.15f, 0.07f, 0.07f, HouseKit.Win.White, Tun(6));
            Stones(k, b, Front, 6, -w / 2f + 0.04f, w / 2f - 0.04f, 0.03f, g - 0.03f, Palette.RockDark, Palette.Rock);
            Stones(k, b, Right, 5, -d / 2f + 0.04f, d / 2f - 0.04f, 0.03f, g - 0.03f, Palette.RockDark, Palette.Rock);
            k.Box(new Vector3(0, 0, g), new Vector3(w + 0.025f, d + 0.025f, 0.02f), Palette.RockLight);
            const float zu = g + 0.01f;
            k.Wall(new Vector3(0, 0, zu + u / 2f), new Vector3(w, d, u), Mix(Palette.Plaster, Palette.PlasterWarm, 0.15f));
            k.Frame(b, Front, zu, zu + u, posts: 2, rail: false); k.Frame(b, Right, zu, zu + u, posts: 2, rail: false);
            const float rh = 0.31f, ze = zu + u;
            k.GableEnds(0, 0, ze, w, d, rh, Palette.Stone);
            k.Gable(0, 0, ze, w, d, rh, Palette.Slate, oh: 0.045f, ohx: 0.03f, t: 0.028f, rim: HSlateDark, sag: SSag * 0.4f, nseg: 6, nx: 3, bands: SlateBands);
            // (the script's ridge cap and its two stone chimneys sat under the lifted roof, unseen: left out)
            Shelves(k, b, ou, oz, ow, oh, new[] { TGold, Mute(Tun(1)), Palette.Terracotta, Mute(Tun(5)) });
            Counter(k, b, ou, oz - 0.004f, ow, new[] { Jar(Palette.Terracotta), Bolt(Mute(Tun(1), 0.3f)), Basket, Jar(Palette.Rock) });
            ShutterCanopy(k, b, ou, oz + oh + 0.004f, ow, 0.11f);
            foreach (float uu in new[] { -0.15f, 0f, 0.15f }) k.Window(b, Front, uu, zu + 0.11f, 0.06f, 0.065f, HouseKit.Win.White);
            k.BackWindow(b, 0.12f, 0.15f, 0.065f, 0.065f, HouseKit.Win.White);
            TradeSign(k, b, 0.06f, zu, SignIcon.Scales);
            k.Lantern(b, Front, 0.215f, 0.2f);
        }

        /// <summary>C, option 1: the falu-red board town home (SetCHouse.Boards), a shop opening in white trim, the fold-down counter and a
        /// canvas awning.</summary>
        static void ShopC1(HouseKit k)
        {
            const float w = 0.46f, d = 0.34f, z0 = 0.06f, g = 0.21f, u = 0.2f;
            var b = new HBody(0, 0, w, d);
            k.Box(new Vector3(0, 0, z0 / 2f), new Vector3(w + 0.03f, d + 0.03f, z0), Palette.Stone);
            k.Box(new Vector3(0, 0, z0 + (g + u) / 2f), new Vector3(w, d, g + u), TFalu);
            const float ou = -0.09f, ow = 0.2f, oz = z0 + 0.035f, oh = 0.12f;
            Opening(k, b, ou, oz, ow, oh, Palette.Plaster);
            k.Door(b, Front, 0.13f, 0.09f, 0.17f, HouseKit.DoorKind.Hood, z0 - 0.01f, Mix(Palette.Slate, Palette.Plaster, 0.2f));
            foreach (float uu in new[] { -0.12f, 0.12f }) k.Window(b, Front, uu, z0 + g + 0.11f, 0.07f, 0.07f, HouseKit.Win.White, flowers: uu < 0f);
            k.Window(b, Left, 0, z0 + g + 0.11f, 0.06f, 0.06f, HouseKit.Win.White);
            k.BackWindow(b, 0.1f, z0 + 0.11f, 0.065f, 0.065f, HouseKit.Win.White);
            var boards = new[] { TFalu, TFaluDark };
            foreach (int f in new[] { Front, Right, Left }) Planks(k, b, f, z0, z0 + g + u, boards, 0.03f);
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                k.Box(new Vector3(sx * (w / 2f + 0.006f), sy * (d / 2f + 0.006f), z0 + (g + u) / 2f), new Vector3(0.026f, 0.026f, g + u), Palette.Plaster);
            k.FBox(b, Front, 0, z0 + g, w, 0.02f, 0.014f, Palette.Plaster);
            const float ze = z0 + g + u, rh = 0.25f;
            k.GableEnds(0, 0, ze, w, d, rh, TFalu);
            k.Gable(0, 0, ze, w, d, rh, Palette.Terracotta, oh: 0.05f, ohx: 0.04f, t: 0.03f, rim: HTerraDark, nseg: 6, nx: 3, bands: TerraBands);
            GableBoards(k, 0f, w, d, ze, rh);
            k.ChimneyBrick(-0.12f, 0.07f, ze, ze + rh + 0.08f);
            Shelves(k, b, ou, oz, ow, oh, new[] { Mute(Tun(3)), TGold, Mute(Tun(1)), Palette.Canvas });
            Counter(k, b, ou, oz - 0.004f, ow, new[] { Jar(Palette.Rock), Bolt(Mute(Tun(3), 0.3f)), Basket, Jar(Palette.Terracotta) }, col: Palette.Plaster);
            Awning(k, b, ou, z0 + g - 0.005f, ow + 0.04f, 0.13f, new[] { Palette.Canvas, Mute(Tun(3), 0.45f) });
            TradeCrates(k, w / 2f - 0.07f, -d / 2f - 0.07f); // (the script's stood past the lot's side)
        }

        /// <summary>C, option 2: the stone-and-boards town home (SetCHouse.StoneBoards), a country store's front: a white-framed shop window
        /// whose lower shutter folds down as the counter, a long name board, a porch over the door with a bench.</summary>
        static void ShopC2(HouseKit k)
        {
            const float w = 0.5f, d = 0.36f, g = 0.25f, u = 0.21f;
            var b = new HBody(0, 0, w, d);
            var bb = new HBody(0, 0, w + 0.01f, d + 0.01f); // the board storey
            k.Box(new Vector3(0, 0, g / 2f), new Vector3(w, d, g), Palette.Stone);
            k.Box(new Vector3(0, 0, g + u / 2f), new Vector3(w + 0.01f, d + 0.01f, u), TOchre);
            // the shop window: white frame, glazing bars, its lower shutter down as the counter
            const float ou = -0.11f, ow = 0.2f, oz = 0.07f, oh = 0.12f;
            k.Window(b, Front, ou, oz + oh / 2f, ow, oh, HouseKit.Win.White);
            k.FBox(b, Front, ou - ow / 4f, oz + oh / 2f, 0.006f, oh, 0.008f, Palette.Plaster); k.FBox(b, Front, ou + ow / 4f, oz + oh / 2f, 0.006f, oh, 0.008f, Palette.Plaster);
            const float du = 0.15f;
            k.Door(b, Front, du, 0.085f, 0.165f, HouseKit.DoorKind.Painted, 0f, Tun(0));
            Stones(k, b, Front, 7, -w / 2f + 0.03f, w / 2f - 0.03f, 0.03f, g - 0.05f, Palette.RockDark, Palette.RockLight);
            foreach (float uu in new[] { -0.15f, 0f, 0.15f }) k.Window(bb, Front, uu, g + 0.11f, 0.06f, 0.065f, HouseKit.Win.White);
            k.BackWindow(b, 0.12f, 0.14f, 0.065f, 0.065f, HouseKit.Win.White);
            var boards = new[] { TOchre, Mix(TOchre, Palette.WoodLight, 0.2f) };
            foreach (int f in new[] { Front, Right, Left }) Planks(k, bb, f, g, g + u, boards, 0.03f);
            for (int sx = -1; sx <= 1; sx += 2) k.Box(new Vector3(sx * (w / 2f + 0.01f), -(d / 2f + 0.01f), g + u / 2f), new Vector3(0.026f, 0.026f, u), Palette.Plaster);
            const float ze = g + u, rh = 0.3f;
            k.GableEnds(0, 0, ze, w, d, rh, TOchre);
            k.Gable(0, 0, ze, w, d, rh, Palette.Slate, oh: 0.045f, ohx: 0.03f, t: 0.028f, rim: HSlateDark, nseg: 6, nx: 3, bands: SlateBands);
            // (the script's ridge cap and stone chimneys sat under the lifted roof: left out, as StoneBoards)
            Counter(k, b, ou, oz - 0.012f, ow, new[] { Jar(Palette.Rock), Bolt(Mute(Tun(3), 0.3f)), Basket, Jar(Palette.Terracotta) }, col: Palette.Plaster);
            // the name board under the boards, most of the front's length
            k.FBox(b, Front, -0.02f, g - 0.025f, 0.36f, 0.035f, 0.012f, TNameBoard);
            for (int i = 0; i < 7; i++) k.FBox(b, Front, -0.16f + i * 0.045f, g - 0.025f, 0.026f, 0.012f, 0.016f, Palette.Plaster);
            // the porch over the door: two posts, a slate pent roof, a bench under it (turned along the wall)
            for (int s = -1; s <= 1; s += 2) k.Box(new Vector3(du + s * 0.075f, -d / 2f - 0.085f, 0.1f), new Vector3(0.016f, 0.016f, 0.2f), Palette.Plaster);
            Pentice(k, b, du, 0.215f, 0.2f, 0.1f, Palette.Slate, HSlateDark, 22f);
            k.Bench(w / 2f - 0.02f, -d / 2f - 0.05f, 0.1f, 90f);
            k.Lantern(b, Front, 0.05f, 0.2f);
        }

        // ================================================================ the bakery (redo)
        /// <summary>A, option 1: the jettied town home with a low stone bakehouse at its side (the oven's dome out of its back, a tall brick
        /// stack, faggots); the bread over the hatch counter, the loaf sign, the bench of loaves. The door on the front right.</summary>
        static void BakeryA1(HouseKit k)
        {
            const float w = 0.42f, d = 0.34f, z0 = 0.07f, g = 0.21f, u = 0.2f, jt = 0.035f, cx = -0.06f, tw = STrim;
            var b = new HBody(cx, 0, w, d);
            k.Box(new Vector3(cx, 0, z0 / 2f), new Vector3(w + 0.03f, d + 0.03f, z0), Palette.Stone);
            k.Wall(new Vector3(cx, 0, z0 + g / 2f), new Vector3(w, d, g), Palette.PlasterWarm);
            k.Frame(b, Front, z0, z0 + g, posts: 4, close: 1, rail: false, tw: tw, keep: 0.03f); k.Frame(b, Left, z0, z0 + g, posts: 3, tw: tw);
            var bu = new HBody(cx, -jt / 2f, w, d + jt); const float zu = z0 + g;
            k.Wall(new Vector3(cx, -jt / 2f, zu + u / 2f), new Vector3(w, d + jt, u), Palette.Plaster);
            k.Frame(bu, Front, zu, zu + u, posts: 4, braces: true, tw: tw);
            k.Frame(bu, Left, zu, zu + u, posts: 3, rail: false, tw: tw); k.Frame(bu, Right, zu, zu + u, posts: 3, rail: false, tw: tw);
            k.FBox(bu, Front, 0, zu - 0.006f, w + 0.02f, 0.024f, 0.02f, Palette.Timber);
            for (int i = 0; i < 5; i++) k.FBox(b, Front, -w / 2f + 0.03f + i * (w - 0.06f) / 4f, zu - 0.01f, 0.018f, 0.018f, jt, Palette.Timber);
            const float rh = 0.25f, ze = zu + u;
            k.GableEnds(cx, -jt / 2f, ze, w, d + jt, rh, Palette.Plaster);
            k.Gable(cx, -jt / 2f, ze, w, d + jt, rh, Palette.Terracotta, oh: 0.05f, ohx: 0.04f, t: 0.03f, rim: HTerraDark, nseg: 6, nx: 3, bands: TerraBands);
            // the bakehouse: a low stone house on the right, set back, its oven's dome out of its back, a tall brick stack
            const float ox = cx + w / 2f + 0.085f, oy = 0.05f, obw = 0.17f, obd = 0.22f, obh = 0.15f;
            var ob = new HBody(ox, oy, obw, obd);
            k.Box(new Vector3(ox, oy, obh / 2f), new Vector3(obw, obd, obh), Palette.Stone);
            k.FBox(ob, Front, 0.0f, 0.06f, 0.07f, 0.11f, 0.002f, HHole); // the bakehouse's open door
            Glow(k, ob, Front, 0.0f, 0.05f, 0.05f, 0.04f, 0.004f);      // the oven's mouth through it
            ob.Gap(Front, 0f, 0.1f, -1f, 0.13f);
            Stones(k, ob, Front, 4, -0.07f, 0.07f, 0.03f, obh - 0.03f, Palette.RockDark, Palette.RockLight);
            k.Gable(ox, oy, obh, obw, obd, 0.1f, Palette.Terracotta, oh: 0.03f, ohx: 0.025f, t: 0.025f, rim: HTerraDark, nseg: 3, nx: 2, bands: TerraBands);
            k.GableEnds(ox, oy, obh, obw, obd, 0.1f, Palette.Stone);
            OvenDome(k, ox, oy + obd / 2f, 0f, 0.085f, Palette.RockLight, alongY: true);
            k.ChimneyBrick(ox + 0.03f, oy + obd / 2f - 0.02f, 0.1f, 0.56f, 0.07f);
            WoodBundle(k, ox + 0.02f, oy - obd / 2f - 0.05f);
            // the house front: the bread hatch and its counter (left), the door (right), the loaf sign over the door
            const float ou = -0.09f, owd = 0.15f, oz = z0 + 0.035f, ohh = 0.1f;
            Opening(k, b, ou, oz, owd, ohh);
            Shelves(k, b, ou, oz, owd, ohh, new[] { TLoaf });
            Counter(k, b, ou, oz - 0.004f, owd, Loaves);
            k.Door(b, Front, 0.1f, 0.09f, 0.17f, HouseKit.DoorKind.Hood, z0 - 0.01f, TBakeDoor);
            k.FBox(b, Front, 0.1f, z0 - 0.012f, 0.12f, 0.02f, 0.05f, Palette.RockLight);
            TradeSign(k, bu, 0.03f, zu + 0.02f, SignIcon.Loaf);
            k.Window(bu, Front, -0.11f, zu + 0.11f, 0.07f, 0.07f, HouseKit.Win.Glazed, flowers: true);
            k.Window(bu, Front, 0.11f, zu + 0.11f, 0.07f, 0.07f, HouseKit.Win.Glazed);
            k.Window(bu, Left, 0f, zu + 0.11f, 0.06f, 0.06f, HouseKit.Win.Glazed);
            k.BackWindow(b, -0.1f, z0 + 0.12f, 0.07f, 0.065f, HouseKit.Win.Glazed);
            LoafBench(k, cx - 0.06f, -d / 2f - 0.13f); // before the hatch, clear of the door (B58.c's kids wait there)
        }

        /// <summary>A, option 2: the stone-and-slate town home with the oven built in: a big brick oven stack up the right gable, the oven's
        /// dome out of the wall under a little slate weathering; the hatch counter, the loaf sign, the bench of loaves.</summary>
        static void BakeryA2(HouseKit k)
        {
            const float w = 0.46f, d = 0.36f, g = 0.27f, u = 0.2f;
            var b = new HBody(0, 0, w, d);
            k.Wall(new Vector3(0, 0, g / 2f), new Vector3(w, d, g), Palette.Stone);
            Quoins(k, 0, 0, w, d, 0.005f, g - 0.01f, Palette.RockLight, leftOnly: true);
            const float ou = -0.11f, owd = 0.15f, oz = 0.06f, ohh = 0.11f;
            Opening(k, b, ou, oz, owd, ohh, Palette.RockLight);
            k.Door(b, Front, 0.1f, 0.09f, 0.17f, HouseKit.DoorKind.Painted, 0f, TBakeDoor);
            Stones(k, b, Front, 6, -w / 2f + 0.05f, w / 2f - 0.05f, 0.03f, g - 0.03f, Palette.RockDark, Palette.Rock);
            k.Box(new Vector3(0, 0, g), new Vector3(w + 0.025f, d + 0.025f, 0.02f), Palette.RockLight);
            const float zu = g + 0.01f;
            k.Wall(new Vector3(0, 0, zu + u / 2f), new Vector3(w, d, u), Mix(Palette.Plaster, Palette.PlasterWarm, 0.3f));
            k.Frame(b, Front, zu, zu + u, posts: 2, rail: false); k.Frame(b, Left, zu, zu + u, posts: 2, rail: false);
            const float rh = 0.29f, ze = zu + u;
            k.GableEnds(0, 0, ze, w, d, rh, Palette.Stone);
            k.Gable(0, 0, ze, w, d, rh, Palette.Slate, oh: 0.045f, ohx: 0.03f, t: 0.028f, rim: HSlateDark, nseg: 6, nx: 3, bands: SlateBands);
            // the oven stack: wide at the foot (the oven), up the right gable, a smoke-grey cap
            const float sx = w / 2f + 0.045f;
            k.Box(new Vector3(sx, 0.02f, 0.09f), new Vector3(0.09f, 0.2f, 0.18f), HBrick);
            for (int i = 0; i < 3; i++) k.Box(new Vector3(sx, 0.02f, 0.04f + i * 0.05f), new Vector3(0.094f, 0.204f, 0.006f), HTerraDark);
            OvenDome(k, sx + 0.045f, 0.02f, 0f, 0.075f, Palette.RockLight);
            k.Box(new Vector3(sx - 0.005f, 0.02f, 0.18f + 0.03f), new Vector3(0.1f, 0.22f, 0.012f), Palette.Slate, R3.Rot(y: -18f)); // its slate weathering
            k.Box(new Vector3(sx - 0.01f, 0.02f, (0.18f + ze + rh + 0.12f) / 2f), new Vector3(0.07f, 0.08f, ze + rh + 0.12f - 0.18f), HBrick);
            for (int i = 0; i < 4; i++) k.Box(new Vector3(sx - 0.01f, 0.02f, 0.3f + i * 0.13f), new Vector3(0.074f, 0.084f, 0.006f), HTerraDark);
            k.Box(new Vector3(sx - 0.01f, 0.02f, ze + rh + 0.13f), new Vector3(0.09f, 0.1f, 0.02f), TSmoke);
            // (the script's stone chimney on the left gable sat under the lifted roof: left out)
            Shelves(k, b, ou, oz, owd, ohh, new[] { TLoaf });
            Counter(k, b, ou, oz - 0.004f, owd, Loaves);
            TradeSign(k, b, 0.02f, zu, SignIcon.Loaf);
            foreach (float uu in new[] { -0.13f, 0f, 0.13f }) k.Window(b, Front, uu, zu + 0.11f, 0.06f, 0.065f, HouseKit.Win.White);
            k.BackWindow(b, -0.1f, 0.15f, 0.065f, 0.065f, HouseKit.Win.White);
            k.Lantern(b, Front, 0.175f, 0.2f);
            LoafBench(k, -0.1f, -d / 2f - 0.13f); // before the hatch, clear of the door
        }

        /// <summary>C's separate bakehouse (bagarstuga): a log hut, its gable door with the oven's glow, a big whitewashed oven chimney.</summary>
        static void Bakstuga(HouseKit k, float ox, float oy, float ow, float od)
        {
            var ob = new HBody(ox, oy, ow, od); const float oh = 0.14f;
            k.Box(new Vector3(ox, oy, oh / 2f), new Vector3(ow, od, oh), TTar);
            k.FBox(ob, Front, -0.02f, 0.06f, 0.055f, 0.11f, 0.004f, HHole);
            Glow(k, ob, Front, -0.02f, 0.04f, 0.035f, 0.03f, 0.005f);
            for (int i = 0; i < 5; i++) // log courses with their ends at the corners (they stop at the door)
            {
                float z = 0.014f + i * 0.028f;
                var c = i % 2 == 1 ? Mix(Palette.Timber, TTar, 0.5f) : Palette.Timber;
                if (z < 0.125f)
                {
                    k.FBox(ob, Front, (-ow / 2f - 0.01f + (-0.02f - 0.035f)) / 2f, z, (-0.02f - 0.035f) - (-ow / 2f - 0.01f), 0.022f, 0.006f, c);
                    k.FBox(ob, Front, (ow / 2f + 0.01f + (-0.02f + 0.035f)) / 2f, z, (ow / 2f + 0.01f) - (-0.02f + 0.035f), 0.022f, 0.006f, c);
                }
                else k.FBox(ob, Front, 0, z, ow + 0.02f, 0.022f, 0.006f, c);
                k.FBox(ob, Right, 0, z, od + 0.02f, 0.022f, 0.006f, c);
            }
            k.GableEnds(ox, oy, oh, ow, od, 0.1f, TTar);
            k.Gable(ox, oy, oh, ow, od, 0.1f, TShingle, oh: 0.03f, ohx: 0.025f, t: 0.022f, rim: TShingleDark, nseg: 3, nx: 2, bands: new[] { TShingle, TShingleDark });
            k.Box(new Vector3(ox + 0.02f, oy + 0.03f, 0.27f), new Vector3(0.085f, 0.085f, 0.3f), TWhitewash);
            k.Box(new Vector3(ox + 0.02f, oy + 0.03f, 0.425f), new Vector3(0.1f, 0.1f, 0.014f), Palette.Stone);
        }

        /// <summary>C, option 1: the falu-red board town home with its own log bakehouse beside it, a whitewashed oven chimney; the hatch
        /// counter, the loaf sign, the bench of loaves.</summary>
        static void BakeryC1(HouseKit k)
        {
            const float w = 0.42f, d = 0.34f, z0 = 0.06f, g = 0.21f, u = 0.2f, cx = -0.06f;
            var b = new HBody(cx, 0, w, d);
            k.Box(new Vector3(cx, 0, z0 / 2f), new Vector3(w + 0.03f, d + 0.03f, z0), Palette.Stone);
            k.Box(new Vector3(cx, 0, z0 + (g + u) / 2f), new Vector3(w, d, g + u), TFalu);
            const float ou = -0.1f, owd = 0.15f, oz = z0 + 0.035f, ohh = 0.1f;
            k.Window(b, Front, ou, oz + ohh / 2f, owd, ohh, HouseKit.Win.White); // the bread hatch: a glazed shop window, its shutter the counter
            k.Door(b, Front, 0.1f, 0.09f, 0.17f, HouseKit.DoorKind.Hood, z0 - 0.01f, Mix(Palette.Slate, Palette.Plaster, 0.2f));
            foreach (float uu in new[] { -0.11f, 0.11f }) k.Window(b, Front, uu, z0 + g + 0.11f, 0.07f, 0.07f, HouseKit.Win.White, flowers: uu < 0f);
            k.BackWindow(b, 0.1f, z0 + 0.11f, 0.065f, 0.065f, HouseKit.Win.White);
            var boards = new[] { TFalu, TFaluDark };
            foreach (int f in new[] { Front, Left }) Planks(k, b, f, z0, z0 + g + u, boards, 0.03f);
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                k.Box(new Vector3(cx + sx * (w / 2f + 0.006f), sy * (d / 2f + 0.006f), z0 + (g + u) / 2f), new Vector3(0.026f, 0.026f, g + u), Palette.Plaster);
            k.FBox(b, Front, 0, z0 + g, w, 0.02f, 0.014f, Palette.Plaster);
            const float ze = z0 + g + u, rh = 0.25f;
            k.GableEnds(cx, 0, ze, w, d, rh, TFalu);
            k.Gable(cx, 0, ze, w, d, rh, Palette.Terracotta, oh: 0.05f, ohx: 0.04f, t: 0.03f, rim: HTerraDark, nseg: 6, nx: 3, bands: TerraBands);
            GableBoards(k, cx, w, d, ze, rh);
            Bakstuga(k, cx + w / 2f + 0.1f, 0.06f, 0.17f, 0.2f);
            WoodBundle(k, cx + w / 2f + 0.11f, -0.12f);
            Counter(k, b, ou, oz - 0.012f, owd, Loaves, col: Palette.Plaster);
            TradeSign(k, b, 0.03f, z0 + g, SignIcon.Loaf);
            LoafBench(k, cx - 0.06f, -d / 2f - 0.13f); // before the hatch, clear of the door (B58.c's kids wait there)
        }

        /// <summary>C, option 2: the stone-and-boards town home with the oven built in: a broad whitewashed oven chimney up the right gable, the
        /// oven's whitewashed bulge at its foot; the hatch counter, the loaf sign, the bench of loaves.</summary>
        static void BakeryC2(HouseKit k)
        {
            const float w = 0.46f, d = 0.36f, g = 0.25f, u = 0.21f;
            var b = new HBody(0, 0, w, d);
            var bb = new HBody(0, 0, w + 0.01f, d + 0.01f);
            k.Box(new Vector3(0, 0, g / 2f), new Vector3(w, d, g), Palette.Stone);
            k.Box(new Vector3(0, 0, g + u / 2f), new Vector3(w + 0.01f, d + 0.01f, u), TOchre);
            const float ou = -0.1f, owd = 0.15f, oz = 0.07f, ohh = 0.1f;
            k.Window(b, Front, ou, oz + ohh / 2f, owd, ohh, HouseKit.Win.White);
            k.Door(b, Front, 0.1f, 0.09f, 0.17f, HouseKit.DoorKind.Painted, 0f, Tun(0));
            Stones(k, b, Front, 7, -w / 2f + 0.05f, w / 2f - 0.05f, 0.03f, g - 0.03f, Palette.RockDark, Palette.RockLight);
            foreach (float uu in new[] { -0.13f, 0f, 0.13f }) k.Window(bb, Front, uu, g + 0.11f, 0.06f, 0.065f, HouseKit.Win.White);
            k.BackWindow(b, -0.1f, 0.14f, 0.065f, 0.065f, HouseKit.Win.White);
            var boards = new[] { TOchre, Mix(TOchre, Palette.WoodLight, 0.2f) };
            foreach (int f in new[] { Front, Left }) Planks(k, bb, f, g, g + u, boards, 0.03f);
            for (int sx = -1; sx <= 1; sx += 2) k.Box(new Vector3(sx * (w / 2f + 0.01f), -(d / 2f + 0.01f), g + u / 2f), new Vector3(0.026f, 0.026f, u), Palette.Plaster);
            const float ze = g + u, rh = 0.3f;
            k.GableEnds(0, 0, ze, w, d, rh, TOchre);
            k.Gable(0, 0, ze, w, d, rh, Palette.Slate, oh: 0.045f, ohx: 0.03f, t: 0.028f, rim: HSlateDark, nseg: 6, nx: 3, bands: SlateBands);
            const float sx2 = w / 2f + 0.05f;
            k.Box(new Vector3(sx2, 0.02f, 0.1f), new Vector3(0.1f, 0.22f, 0.2f), TWhitewash);
            OvenDome(k, sx2 + 0.05f, 0.02f, 0f, 0.075f, TWhitewash);
            k.Box(new Vector3(sx2 - 0.005f, 0.02f, 0.215f), new Vector3(0.11f, 0.24f, 0.012f), Palette.Slate, R3.Rot(y: -18f));
            k.Box(new Vector3(sx2 - 0.01f, 0.02f, (0.2f + ze + rh + 0.12f) / 2f), new Vector3(0.08f, 0.09f, ze + rh + 0.12f - 0.2f), TWhitewash);
            k.Box(new Vector3(sx2 - 0.01f, 0.02f, ze + rh + 0.13f), new Vector3(0.1f, 0.11f, 0.02f), Palette.Stone);
            Counter(k, b, ou, oz - 0.012f, owd, Loaves, col: Palette.Plaster);
            TradeSign(k, b, 0.02f, g - 0.01f, SignIcon.Loaf);
            k.Lantern(b, Front, 0.175f, 0.2f);
            LoafBench(k, -0.1f, -d / 2f - 0.13f); // before the hatch, clear of the door
        }

        // ================================================================ tweaks, drawn in the lot's own units
        /// <summary>The town guildhall, the shared A tweak (owner 2026-12-07): the same massing (a stone ground floor, an upper storey, the
        /// clock tower in front), now coursed stone with quoins, a framed and braced upper storey, trimmed windows, a slate spire, a gilded
        /// clock ring and muted banners. The tower door stays at the tower's foot, front middle.</summary>
        static void GuildhallTown(HouseKit k, float w, float d, int seed)
        {
            GuildhallTower(w, d, out float ty, out float ts, out float hw, out float hd, out float hz);
            var b = new HBody(0, hz, hw, hd); var bu = new HBody(0, hz, hw + 0.03f, hd + 0.03f);
            k.Box(new Vector3(0, hz, 0.04f), new Vector3(hw + 0.04f, hd + 0.04f, 0.08f), Palette.RockDark);
            k.Box(new Vector3(0, hz, 0.08f + 0.09f), new Vector3(hw, hd, 0.18f), Palette.Stone);
            Courses(k, b, Front, 0.08f, 0.26f, 0.045f, Palette.Rock); Courses(k, b, Right, 0.08f, 0.26f, 0.045f, Palette.Rock);
            Quoins(k, 0, hz, hw, hd, 0.08f, 0.26f, Palette.RockLight, 4);
            k.Box(new Vector3(0, hz, 0.26f), new Vector3(hw + 0.035f, hd + 0.035f, 0.016f), Palette.RockLight);
            const float zu = 0.265f, uh = 0.16f;
            k.Box(new Vector3(0, hz, zu + uh / 2f), new Vector3(hw + 0.03f, hd + 0.03f, uh), Palette.Plaster);
            k.Frame(bu, Front, zu, zu + uh, posts: 6, braces: true, tw: 0.02f); k.Frame(bu, Right, zu, zu + uh, posts: 3, tw: 0.02f); k.Frame(bu, Left, zu, zu + uh, posts: 3, tw: 0.02f);
            const float ze = zu + uh, rh = 0.2f;
            k.GableEnds(0, hz, ze, hw + 0.03f, hd + 0.03f, rh, Palette.Plaster);
            k.Gable(0, hz, ze, hw + 0.03f, hd + 0.03f, rh, Palette.Slate, oh: 0.045f, ohx: 0.03f, t: 0.026f, rim: HSlateDark, nseg: 5, nx: 3, bands: SlateBands);
            foreach (float x in new[] { -0.17f, -0.09f, 0.09f, 0.17f })
            {
                k.Window(bu, Front, x * hw / 0.468f, zu + 0.08f, 0.045f, 0.06f, HouseKit.Win.Glazed);
                k.Window(b, Front, x * hw / 0.468f, 0.17f, 0.04f, 0.07f, HouseKit.Win.White);
            }
            k.Window(bu, Right, 0f, zu + 0.08f, 0.045f, 0.06f, HouseKit.Win.Glazed); k.Window(b, Right, 0f, 0.17f, 0.04f, 0.07f, HouseKit.Win.White);
            k.BackWindow(b, 0.1f, 0.17f, 0.045f, 0.065f, HouseKit.Win.White);
            // the clock tower
            const float th = 0.72f;
            var tb = new HBody(0, ty, ts, ts);
            k.Box(new Vector3(0, ty, th / 2f), new Vector3(ts, ts, th), Palette.Stone);
            k.Box(new Vector3(0, ty, 0.02f), new Vector3(ts + 0.03f, ts + 0.03f, 0.04f), Palette.RockDark);
            k.Door(tb, Front, 0, 0.07f, 0.15f, HouseKit.DoorKind.Plank, 0f, Mix(Tun(1), Palette.Slate, 0.4f)); // no step: the tower stands near the lot's front
            tb.Gap(Front, 0f, 0.05f, 0.38f, 0.46f); // a flush window (no sill, for the same reason)
            k.Lit(tb, Front, 0f, 0.42f, 0.035f, 0.07f, 0.004f, HGlass, k.PhaseAt(0.42f));
            k.FBox(tb, Front, 0f, 0.42f, 0.051f, 0.086f, 0.003f, Palette.Plaster);
            Courses(k, tb, Front, 0.04f, th, 0.06f, Palette.Rock); Courses(k, tb, Right, 0.04f, th, 0.06f, Palette.Rock);
            Quoins(k, 0, ty, ts, ts, 0.04f, th, Palette.RockLight, 9);
            foreach (float z in new[] { 0.3f, th - 0.005f }) k.Box(new Vector3(0, ty, z), new Vector3(ts + 0.02f, ts + 0.02f, 0.02f), Palette.RockDark);
            const float cz = th - 0.1f;
            k.Prism(new Vector3(0, ty - ts / 2f - 0.002f, cz), 0.05f, 0.05f, 0.008f, 10, Palette.Plaster, R3.Rot(x: 90f), phase0: 0.3f);
            k.Prism(new Vector3(0, ty - ts / 2f - 0.002f, cz), 0.056f, 0.056f, 0.005f, 10, TGold, R3.Rot(x: 90f), cap: false, phase0: 0.3f);
            k.Box(new Vector3(0, ty - ts / 2f - 0.012f, cz + 0.015f), new Vector3(0.007f, 0.004f, 0.034f), Palette.Iron);
            k.Box(new Vector3(0.012f, ty - ts / 2f - 0.012f, cz), new Vector3(0.026f, 0.004f, 0.007f), Palette.Iron);
            const float by = th + 0.01f;
            foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                k.Box(new Vector3(sx * (ts / 2f - 0.015f), ty + sy * (ts / 2f - 0.015f), by + 0.05f), new Vector3(0.03f, 0.03f, 0.1f), Palette.Stone);
            k.Prism(new Vector3(0, ty, by + 0.02f), 0.03f, 0.018f, 0.05f, 6, TGold); // the bell
            k.Box(new Vector3(0, ty, by + 0.11f), new Vector3(ts + 0.03f, ts + 0.03f, 0.02f), HSlateDark);
            k.Prism(new Vector3(0, ty, by + 0.12f), ts * 0.8f, 0f, 0.26f, 8, Palette.Slate, phase0: Mathf.PI / 8f); // the approved spire: over the street by up to SpireOverStreet
            k.Prism(new Vector3(0, ty, by + 0.12f), ts * 0.82f, ts * 0.72f, 0.03f, 8, HSlateDark, cap: false, phase0: Mathf.PI / 8f);
            k.Blob(new Vector3(0, ty, by + 0.39f), 0.016f, Vector3.one, TGold);
            k.Mb.sway = 0.35f; // the banners stir in the wind, as before
            for (int s = -1; s <= 1; s += 2) // muted banners on iron arms
            {
                float x = s * hw * 0.3f; var col = Mute(s > 0 ? Tun(0) : Tun(1), 0.4f);
                k.Mb.sway = 0f;
                k.Box(new Vector3(x, hz - hd / 2f - 0.04f, zu + 0.13f), new Vector3(0.07f, 0.006f, 0.006f), Palette.Iron);
                k.Mb.sway = 0.35f;
                k.Box(new Vector3(x, hz - hd / 2f - 0.022f, zu + 0.04f), new Vector3(0.05f, 0.006f, 0.16f), col);
                k.Box(new Vector3(x, hz - hd / 2f - 0.024f, zu + 0.04f), new Vector3(0.012f, 0.007f, 0.16f), Mute(TGold, 0.3f));
            }
            k.Mb.sway = 0f;
        }

        /// <summary>A town workshop's narrow house, tweaked (TradeWorkshop's massing: 0.48 of the lot wide on its left, two storeys of 0.19, a
        /// 0.2 roof): set A a framed and jettied house with braces and glazed windows, set C falu-red boards with white trim. Terracotta,
        /// the tanner's slate. The yard and the sign are TradeWorkshop's, unchanged.</summary>
        static void WorkshopHouseOf(HouseKit k, float lw, float ld, Trade trade, bool c)
        {
            WorkshopBody(lw, ld, out float hx, out float hz, out float hw, out float hd);
            var b = new HBody(hx, hz, hw, hd); const float z0 = 0.04f;
            Color roof = trade == Trade.Tanner ? Palette.Slate : Palette.Terracotta, rim = trade == Trade.Tanner ? HSlateDark : HTerraDark;
            k.Box(new Vector3(hx, hz, z0 / 2f), new Vector3(hw + 0.02f, hd + 0.02f, z0), Palette.Stone);
            HBody bu; float ze; HouseKit.Win kind; Color gcol;
            if (c)
            {
                const float H2 = 0.38f;
                k.Box(new Vector3(hx, hz, z0 + H2 / 2f), new Vector3(hw, hd, H2), TFalu);
                k.Door(b, Front, hw * 0.2f, 0.075f, 0.15f, HouseKit.DoorKind.Plank, z0 - 0.01f, Mix(Palette.Slate, Palette.Plaster, 0.2f)); // (no hood: the house stands near the lot's front)
                k.Window(b, Front, -hw * 0.22f, z0 + 0.11f, 0.055f, 0.06f, HouseKit.Win.White);
                foreach (float uu in new[] { -hw * 0.22f, hw * 0.22f }) k.Window(b, Front, uu, z0 + 0.29f, 0.055f, 0.06f, HouseKit.Win.White);
                k.Window(b, Right, 0f, z0 + 0.11f, 0.05f, 0.055f, HouseKit.Win.White); k.Window(b, Right, 0f, z0 + 0.29f, 0.05f, 0.055f, HouseKit.Win.White);
                k.BackWindow(b, 0f, z0 + 0.11f, 0.05f, 0.055f, HouseKit.Win.White);
                foreach (int f in new[] { Front, Right, Left }) Planks(k, b, f, z0, z0 + H2, new[] { TFalu, TFaluDark }, 0.026f);
                foreach (var (sx, sy) in new[] { (-1, -1), (1, -1), (1, 1), (-1, 1) })
                    k.Box(new Vector3(hx + sx * (hw / 2f - 0.002f), hz + sy * (hd / 2f - 0.002f), z0 + H2 / 2f), new Vector3(0.022f, 0.022f, H2), Palette.Plaster); // (inset: inside the lot)
                k.FBox(b, Front, 0, z0 + 0.19f, hw, 0.016f, 0.012f, Palette.Plaster);
                ze = z0 + H2; bu = b; kind = HouseKit.Win.White; gcol = TFalu;
            }
            else
            {
                const float g = 0.19f, jt = 0.025f;
                k.Wall(new Vector3(hx, hz, z0 + g / 2f), new Vector3(hw, hd, g), Palette.PlasterWarm);
                k.Frame(b, Front, z0, z0 + g, posts: 3, rail: true, tw: 0.018f); k.Frame(b, Right, z0, z0 + g, posts: 3, tw: 0.018f); k.Frame(b, Left, z0, z0 + g, posts: 3, tw: 0.018f);
                bu = new HBody(hx, hz - jt / 2f, hw, hd + jt); const float zu = z0 + g;
                k.Wall(new Vector3(hx, hz - jt / 2f, zu + 0.19f / 2f), new Vector3(hw, hd + jt, 0.19f), Palette.Plaster);
                k.Frame(bu, Front, zu, zu + 0.19f, posts: 3, braces: true, tw: 0.018f); k.Frame(bu, Right, zu, zu + 0.19f, posts: 3, rail: false, tw: 0.018f); k.Frame(bu, Left, zu, zu + 0.19f, posts: 3, rail: false, tw: 0.018f);
                k.FBox(bu, Front, 0, zu - 0.005f, hw + 0.01f, 0.02f, 0.016f, Palette.Timber);
                ze = zu + 0.19f; kind = HouseKit.Win.Glazed; gcol = Palette.Plaster;
                k.Door(b, Front, hw * 0.2f, 0.075f, 0.15f, HouseKit.DoorKind.Plank, z0 - 0.01f, Palette.WoodLight);
                k.Window(b, Front, -hw * 0.22f, z0 + 0.11f, 0.055f, 0.06f, kind);
                foreach (float uu in new[] { -hw * 0.22f, hw * 0.22f }) k.Window(bu, Front, uu, z0 + 0.19f + 0.1f, 0.055f, 0.06f, kind);
                k.Window(b, Right, 0f, z0 + 0.11f, 0.05f, 0.055f, kind); k.Window(bu, Right, 0f, z0 + 0.29f, 0.05f, 0.055f, kind);
                k.BackWindow(b, 0f, z0 + 0.11f, 0.05f, 0.055f, kind);
            }
            const float rh = 0.2f;
            k.GableEnds(hx, bu.cy, ze, hw, bu.d, rh, gcol);
            k.Gable(hx, bu.cy, ze, hw, bu.d, rh, roof, oh: 0.025f, ohx: 0.01f, t: 0.026f, rim: rim, nseg: 5, nx: 2, bands: new[] { roof, rim });
            k.ChimneyBrick(hx + hw * 0.25f, hz + 0.06f, ze, ze + rh + 0.06f, 0.055f);
        }

        /// <summary>The smithy, tweaked, shared by both sets; its massing and spots kept (Pieces.Smithy: the house 0.8 x 0.55 of the lot, 0.04
        /// back; the stack at (0.28 w, 0.1); the anvil at (-0.15 w, -0.36 d), the tub 0.12 to its right). Village: rubble and tarred boards
        /// under shingles (owner 2026-12-07), a wide open forge door with the hearth's glow; town: coursed stone, quoins, trimmed windows,
        /// slate, a horseshoe sign.</summary>
        static void SmithyLook(HouseKit k, float w, float d, bool town)
        {
            float hw = w * 0.8f, hd = d * 0.55f; const float hy = 0.04f, wh = 0.24f;
            var b = new HBody(0, hy, hw, hd);
            // the wide forge door with the hearth's glow inside: dark by day, the fire's light at night (#896)
            const float du = SmithyDoorU, dw = 0.13f, dh = 0.17f;
            b.Gap(Front, du, dw + 0.03f, -1f, dh + 0.02f);
            k.Lit(b, Front, du, dh / 2f, dw, dh, 0.006f, HHole, k.PhaseAt(0f));
            Glow(k, b, Front, du + 0.03f, 0.05f, 0.05f, 0.035f, 0.007f);
            var tc = town ? Palette.RockLight : Palette.Timber;
            for (int s = -1; s <= 1; s += 2) k.FBox(b, Front, du + s * (dw / 2f + 0.01f), dh / 2f, 0.02f, dh + 0.01f, 0.014f, tc);
            k.FBox(b, Front, du, dh + 0.012f, dw + 0.05f, 0.024f, 0.016f, tc);
            if (town)
            {
                k.Window(b, Front, 0.11f, 0.14f, 0.05f, 0.06f, HouseKit.Win.White); k.Window(b, Right, 0f, 0.14f, 0.05f, 0.06f, HouseKit.Win.White);
                k.Window(b, Left, 0f, 0.14f, 0.05f, 0.06f, HouseKit.Win.White);
                k.BackWindow(b, 0.05f, 0.14f, 0.05f, 0.055f, HouseKit.Win.White);
                k.Box(new Vector3(0, hy, wh / 2f), new Vector3(hw, hd, wh), Palette.Stone);
                Courses(k, b, Front, 0f, wh, 0.04f, Palette.Rock); Courses(k, b, Right, 0f, wh, 0.04f, Palette.Rock); Courses(k, b, Left, 0f, wh, 0.04f, Palette.Rock);
                Quoins(k, 0, hy, hw, hd, 0f, wh, Palette.RockLight, 5);
                k.Box(new Vector3(0, hy, wh), new Vector3(hw + 0.02f, hd + 0.02f, 0.014f), Palette.RockLight);
            }
            else
            {
                k.Window(b, Front, 0.11f, 0.16f, 0.05f, 0.045f, HouseKit.Win.Hole); k.Window(b, Right, 0f, 0.16f, 0.05f, 0.045f, HouseKit.Win.Hole);
                k.BackWindow(b, 0.05f, 0.16f, 0.05f, 0.045f, HouseKit.Win.Hole);
                k.Box(new Vector3(0, hy, 0.05f), new Vector3(hw + 0.01f, hd + 0.01f, 0.1f), Palette.Stone);
                for (int i = 0; i < 8; i++)
                {
                    int f = i % 3 == 0 ? Front : i % 3 == 1 ? Right : Left;
                    float u = k.Uni(-0.12f, 0.12f), v = k.Uni(0.02f, 0.08f);
                    if (f == Front && Mathf.Abs(u - du) < dw / 2f + 0.04f) u = du + dw / 2f + 0.06f; // not over the forge door
                    k.FBox(b, f, u, v, 0.04f, 0.025f, 0.003f, i % 2 == 1 ? Palette.RockLight : Palette.RockDark);
                }
                k.Box(new Vector3(0, hy, 0.1f + (wh - 0.1f) / 2f), new Vector3(hw, hd, wh - 0.1f), TTar);
                var boards = new[] { Palette.Timber, Mix(Palette.Timber, Palette.WoodLight, 0.4f), TTar };
                foreach (int f in new[] { Front, Right, Left }) Planks(k, b, f, 0.1f, wh, boards, 0.03f);
            }
            const float rh = 0.18f;
            if (town)
            {
                k.GableEnds(0, hy, wh, hw, hd, rh, Palette.Stone);
                k.Gable(0, hy, wh, hw, hd, rh, Palette.Slate, oh: 0.04f, ohx: 0.03f, t: 0.026f, rim: HSlateDark, nseg: 5, nx: 3, bands: SlateBands);
            }
            else
            {
                k.GableEnds(0, hy, wh, hw, hd, rh, TTar);
                k.Gable(0, hy, wh, hw, hd, rh, TShingle, oh: 0.045f, ohx: 0.03f, t: 0.026f, rim: TShingleDark, nseg: 6, nx: 4, bands: new[] { TShingle, TShingleDark }, upends: 0.015f);
            }
            // the forge stack where it was (0.28 w, 0.1), stone, through the roof
            var st = SmithyStack(w, d);
            if (town)
            {
                k.Box(new Vector3(st.x, st.y, 0.3f), new Vector3(0.09f, 0.09f, 0.6f), Palette.Stone);
                for (int i = 0; i < 7; i++) k.Box(new Vector3(st.x, st.y, 0.06f + i * 0.08f), new Vector3(0.094f, 0.094f, 0.006f), Palette.Rock);
                k.Box(new Vector3(st.x, st.y, 0.61f), new Vector3(0.11f, 0.11f, 0.022f), Palette.RockLight);
                k.Box(new Vector3(st.x, st.y, 0.623f), new Vector3(0.05f, 0.05f, 0.004f), HHole);
            }
            else k.ChimneyStone(st.x, st.y, 0f, 0.58f, 0.09f);
            var a = SmithyAnvil(w, d);
            Anvil(k, a.x, a.y); var t = SmithyTub(w, d); Tub(k, t.x, t.y);
            if (town) TradeSign(k, b, hw / 2f - 0.025f, 0.235f, SignIcon.Shoe);
        }

        // ---- the village trade buildings (rare: the economy builds them at town sizes): the set's village home + the trade
        /// <summary>The set's village home (A: <see cref="V2Frame"/>; C: <see cref="SetCHouse.Plank"/>, drawn unfitted in the same space) plus
        /// the trade: a shop's counter under the front window with a little hood and crates; a bakery's oven bulge and stack at the gable, the
        /// loaf sign and the bench of loaves; a workshop's open shed with a bench and a woodpile, crates.</summary>
        static void VillageTrade(HouseKit k, MeshBuilder mb, int seed, TradeDesign t, bool c)
        {
            if (c) { var h = new SetCHouse(mb, seed, Phase(seed)) { Raw = true }; h.Plank(0f, 0f); h.Done(); }
            else { V2Frame(k); k.FlushFrames(); }
            float d = c ? 0.32f : 0.34f, w = c ? 0.56f : 0.48f;
            var b = new HBody(0, 0, w, d);
            switch (t)
            {
                case TradeDesign.VShopA: case TradeDesign.VShopC:
                {
                    float wu = c ? -0.15f : -0.13f, zc = (c ? 0.17f : 0.2f) - 0.045f;
                    Counter(k, b, wu, zc, 0.12f, new[] { Bolt(Mute(Tun(1), 0.3f)), Basket, Jar(Palette.Terracotta) });
                    k.Box(new Vector3(wu, -d / 2f - 0.05f, zc + 0.12f), new Vector3(0.16f, 0.1f, 0.01f), c ? TShingleDark : HThatchOld, R3.Rot(x: 25f));
                    TradeCrates(k, c ? 0.19f : 0.16f, -d / 2f - 0.07f);
                    break;
                }
                case TradeDesign.VBakeryA: case TradeDesign.VBakeryC:
                {
                    float x = w / 2f + 0.06f;
                    var col = c ? TWhitewash : Palette.Stone;
                    OvenDome(k, w / 2f, -0.04f, 0f, 0.1f, col);
                    k.Box(new Vector3(x - 0.02f, 0.1f, 0.3f), new Vector3(0.08f, 0.08f, 0.6f), col);
                    k.Box(new Vector3(x - 0.02f, 0.1f, 0.6f), new Vector3(0.095f, 0.095f, 0.016f), Palette.RockDark);
                    TradeSign(k, b, c ? 0.06f : 0.1f, c ? 0.24f : 0.26f, SignIcon.Loaf);
                    LoafBench(k, -0.1f, -d / 2f - 0.16f);
                    break;
                }
                default:
                {
                    float sx = w / 2f + 0.13f;
                    for (int s = -1; s <= 1; s += 2)
                        for (int q = -1; q <= 1; q += 2) k.Box(new Vector3(sx + s * 0.07f, q * 0.08f, 0.075f), new Vector3(0.016f, 0.016f, 0.15f), Palette.Timber);
                    k.Box(new Vector3(sx, 0f, 0.165f), new Vector3(0.2f, 0.22f, 0.02f), c ? TShingle : HThatchOld, R3.Rot(y: 12f));
                    k.Box(new Vector3(sx, 0f, 0.05f), new Vector3(0.12f, 0.05f, 0.012f), Palette.WoodLight);
                    k.Woodpile(sx, 0.06f, 0f, 2);
                    TradeCrates(k, sx - 0.03f, -d / 2f - 0.05f);
                    break;
                }
            }
        }

        /// <summary>The village guildhall: the village tavern hall's body (A: framed daub under hipped thatch; C: the plank hall under shingles
        /// with crossed gable boards), without the ale stake or the tables; a muted banner on a pole and a bench by the door.</summary>
        static void VillageGuildhall(HouseKit k, bool c)
        {
            float w, d;
            if (c)
            {
                w = 0.7f; d = 0.38f; const float z0 = 0.04f, wh = 0.2f;
                var b = new HBody(0, 0, w, d);
                k.Box(new Vector3(0, 0, z0 / 2f), new Vector3(w + 0.03f, d + 0.03f, z0), Palette.Stone);
                k.Box(new Vector3(0, 0, z0 + wh / 2f), new Vector3(w, d, wh), TTar);
                k.Door(b, Front, 0f, 0.12f, 0.17f, HouseKit.DoorKind.Plank, z0 - 0.02f, Palette.Door, line: true);
                for (int s = -1; s <= 1; s += 2) k.FBox(b, Front, s * 0.075f, z0 + 0.09f, 0.016f, 0.2f, 0.014f, Palette.Ember);
                b.Gap(Front, 0f, 0.17f, -1f, z0 + 0.2f);
                foreach (float uu in new[] { -0.22f, 0.22f }) k.Window(b, Front, uu, z0 + 0.13f, 0.05f, 0.045f, HouseKit.Win.Hole);
                k.BackWindow(b, 0.2f, z0 + 0.13f, 0.05f, 0.045f, HouseKit.Win.Hole);
                var boards = new[] { Palette.Timber, Mix(Palette.Timber, Palette.WoodLight, 0.4f), TTar };
                foreach (int f in new[] { Front, Left, Right }) Planks(k, b, f, z0, z0 + wh, boards);
                const float ze = z0 + wh, rh = 0.32f;
                k.GableEnds(0, 0, ze, w, d, rh, TTar);
                k.Gable(0, 0, ze, w, d, rh, TShingle, oh: 0.06f, ohx: 0.04f, t: 0.034f, rim: TShingleDark, nseg: 7, nx: 6, bands: new[] { TShingle, TShingleDark }, upends: 0.04f);
                Finials(k, 0f, ze + 0.03f, rh, new[] { -w / 2f - 0.03f, w / 2f + 0.03f }, Palette.Timber);
                LouvreOf(k, -0.15f, 0f, ze + rh - 0.01f, TShingleDark); LouvreOf(k, 0.15f, 0f, ze + rh - 0.01f, TShingleDark);
            }
            else
            {
                w = 0.68f; d = 0.38f; const float z0 = 0.04f, wh = 0.24f;
                var b = new HBody(0, 0, w, d);
                k.Box(new Vector3(0, 0, z0 / 2f), new Vector3(w + 0.04f, d + 0.04f, z0), Palette.Stone);
                k.Wall(new Vector3(0, 0, z0 + wh / 2f), new Vector3(w, d, wh), Mix(Palette.Plaster, Palette.PlasterWarm, 0.3f));
                k.Frame(b, Front, z0, z0 + wh, posts: 6, braces: true); k.Frame(b, Right, z0, z0 + wh, posts: 3); k.Frame(b, Left, z0, z0 + wh, posts: 3);
                const float ze = z0 + wh, rh = 0.32f;
                k.Hip(0, 0, ze, w, d, rh, Palette.Thatch, oh: 0.08f, t: 0.05f, rim: HThatchDark, ridge: 0.18f);
                k.Louvre(0f, 0f, ze + rh - 0.01f);
                k.Door(b, Front, 0f, 0.11f, 0.18f, HouseKit.DoorKind.Plank, 0.03f, Palette.WoodLight, line: true);
                foreach (float uu in new[] { -0.22f, 0.22f }) k.Window(b, Front, uu, z0 + 0.14f, 0.07f, 0.06f, HouseKit.Win.Horn);
                k.BackWindow(b, 0.2f, z0 + 0.1f, 0.06f, 0.055f, HouseKit.Win.Horn);
            }
            var pole = new Vector3(-w / 2f + 0.02f, -d / 2f - 0.08f, 0f);
            k.Box(pole + new Vector3(0, 0, 0.27f), new Vector3(0.016f, 0.016f, 0.54f), Palette.Timber);
            k.Mb.sway = 0.4f;
            k.Box(pole + new Vector3(0.045f, 0, 0.44f), new Vector3(0.08f, 0.006f, 0.13f), Mute(Tun(1), 0.4f));
            k.Mb.sway = 0f;
            k.Bench(0.18f, -d / 2f - 0.07f, 0.15f);
        }
    }
}
