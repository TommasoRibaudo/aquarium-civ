using System;
using System.Collections.Generic;

namespace AquariumCiv.Sim.Settle
{
    /// <summary>
    /// Tester 2026-12-07: a trade lot's drawn yard reaches past its lot (the town workshop's trade props draw 1.25x out in front of the eaves,
    /// PiecesTown.TradeWorkshop), and the town's fountain reaches past the well's lot (its basin, VillageGeo.FountainR). The lot gap alone let
    /// the weaver's cloth-line post stand in the fountain's basin (living-land town, seed 7, 0.034 u). The placer keeps a trade lot's drawn yard
    /// clear of the square furniture: every fountain or well (and the first well's kept spot), the church square's furniture
    /// (<see cref="SquareFurniture"/>) and the plaza's stall counters (<see cref="TownStalls"/>), both ways (a well placed after the workshop
    /// keeps its basin off the yard). Pure and shared: the SimTests measure the same shapes.
    /// </summary>
    public static class TradeYards
    {
        /// <summary>The town fountain's basin radius as drawn (PiecesTown.Fountain's octagon, VillageGeo.FountainR); the village well's rim is
        /// smaller (0.13), so one radius covers both looks.</summary>
        public const float FountainR = 0.16f;
        /// <summary>How far the drawn yard keeps from a fountain's basin, a bench or a stall [est]: a hand's width, so the two never read as one.</summary>
        public const float FurnitureClear = 0.03f;

        /// <summary>The town workshop's yard in the lot's own frame (x right, z back; the front is −z): its middle at (0.3 w, −0.2 d) as
        /// PiecesTown.TradeWorkshop puts it, and the union of the three trades' props (the weaver's loom and cloth line, the tanner's frames and
        /// vats, the cooper's barrels and hoop staves) at 1.25x: x −0.171..+0.175, z −0.238..+0.211 about that middle, rounded up.</summary>
        public const float WorkshopYardX = 0.3f, WorkshopYardZ = -0.2f, WorkshopX0 = -0.175f, WorkshopX1 = 0.18f, WorkshopZ0 = -0.242f, WorkshopZ1 = 0.215f;

        /// <summary>Does a lot of <paramref name="kind"/> draw a yard that may reach past its lot? Only the workshop's does (#925 left the shop,
        /// the bakery, the guildhall and the smithy inside their lots).</summary>
        public static bool HasYard(LotKind kind) => kind == LotKind.Workshop;

        /// <summary>The drawn yard of a <paramref name="kind"/> lot at (<paramref name="x"/>, <paramref name="z"/>, <paramref name="yaw"/>,
        /// <paramref name="w"/> × <paramref name="d"/>) as a rect of the lot's yaw: its world middle and its full size. False when the kind has
        /// none.</summary>
        public static bool Yard(LotKind kind, float x, float z, float yaw, float w, float d, out float yx, out float yz, out float yw, out float yd)
        {
            yx = yz = yw = yd = 0f;
            if (!HasYard(kind)) return false;
            float lx = WorkshopYardX * w + (WorkshopX0 + WorkshopX1) * 0.5f, lz = WorkshopYardZ * d + (WorkshopZ0 + WorkshopZ1) * 0.5f;
            yw = WorkshopX1 - WorkshopX0; yd = WorkshopZ1 - WorkshopZ0;
            // the lot's own frame to the world (SiteMap.Corners): x → (cos, −sin), z → (sin, cos)
            float r = yaw * (MathF.PI / 180f), cs = MathF.Cos(r), sn = MathF.Sin(r);
            yx = x + lx * cs + lz * sn;
            yz = z - lx * sn + lz * cs;
            return true;
        }

        public static bool Yard(Lot l, out float yx, out float yz, out float yw, out float yd) => Yard(l.kind, l.x, l.z, l.yaw, l.w, l.d, out yx, out yz, out yw, out yd);

        /// <summary>The fountains (or wells) a yard must keep off: every standing well lot, and the first well's kept spot while no open well
        /// stands there yet (SimLayout draws its stand-in there).</summary>
        public static void Fountains(Settlement st, List<(float x, float z)> into)
        {
            into.Clear();
            bool open = false;
            foreach (var l in st.Lots)
            {
                if (l.retired || l.kind != LotKind.Well) continue;
                into.Add((l.x, l.z));
                if (l.open) open = true;
            }
            if (!open) into.Add((st.GreenX + Settlement.FirstWellDX, st.GreenZ + Settlement.FirstWellDZ));
        }

        /// <summary>How far a drawn yard (world middle, the lot's yaw, full size) stands from a fountain's basin at (<paramref name="fx"/>,
        /// <paramref name="fz"/>): &lt; 0 when they overlap.</summary>
        public static float GapToFountain(float yx, float yz, float yaw, float yw, float yd, float fx, float fz) =>
            SiteMap.PointRectDist(fx, fz, yx, yz, yaw, yw, yd) - FountainR;

        /// <summary>The square furniture a yard must keep off, as small footprints (world middle, yaw, full size): the church square's benches,
        /// tree, planters and lamp (<see cref="SquareFurniture.Items"/>, from the church's front) and the plaza's stall counters at the most it
        /// ever sets up (<see cref="TownStalls"/>).</summary>
        public static void Furniture(Settlement st, List<(float x, float z, float yaw, float w, float d)> into)
        {
            into.Clear();
            var church = st.Church();
            foreach (var l in st.Lots)
            {
                if (l.retired) continue;
                if (l.kind == LotKind.ChurchSquare && church != null)
                {
                    church.Front(out float fx, out float fz);
                    SquareItems(l, fx, fz, into);
                }
                else if (l.kind == LotKind.Plaza) Stalls(l, into);
            }
        }

        [ThreadStatic] static List<SquareSpot> spots;

        /// <summary>The church square <paramref name="sq"/>'s furniture with the church door facing (<paramref name="fx"/>, <paramref name="fz"/>).</summary>
        public static void SquareItems(Lot sq, float fx, float fz, List<(float x, float z, float yaw, float w, float d)> into)
        {
            var tmp = spots ??= new List<SquareSpot>();
            SquareFurniture.Items(SquareFurniture.Variant, sq.x, sq.z, fx, fz, sq.w * 0.5f, sq.d * 0.5f, tmp);
            foreach (var s in tmp)
            {
                // a spot's facing (fx, fz) is its local −z (its front), as a lot's: yaw from it, long side across
                float yaw = MathF.Atan2(-s.fx, -s.fz) * (180f / MathF.PI);
                into.Add((s.x, s.z, yaw, s.halfLong * 2f, s.halfDeep * 2f));
            }
        }

        /// <summary>The plaza <paramref name="p"/>'s stall counters at the most it ever sets up.</summary>
        public static void Stalls(Lot p, List<(float x, float z, float yaw, float w, float d)> into)
        {
            int n = TownStalls.PlazaStalls(int.MaxValue / 2, p.w, p.d);
            float r = p.yaw * (MathF.PI / 180f), cs = MathF.Cos(r), sn = MathF.Sin(r);
            foreach (var (sx, sz) in TownStalls.PlazaLocalSpots(p.w, p.d, n))
            {
                var f = TownStalls.Footprint(p.w, sx, sz);
                float lx = (f.x0 + f.x1) * 0.5f, lz = (f.z0 + f.z1) * 0.5f;
                into.Add((p.x + lx * cs + lz * sn, p.z - lx * sn + lz * cs, p.yaw, f.x1 - f.x0, f.z1 - f.z0));
            }
        }

        /// <summary>Why a <paramref name="kind"/> lot at this rect would put a drawn yard on square furniture or a fountain on a yard (null:
        /// clear). A workshop checks its yard against every fountain and the furniture; a well checks its basin against every workshop's yard.</summary>
        public static string Clash(Settlement st, LotKind kind, float x, float z, float yaw, float w, float d)
        {
            if (Yard(kind, x, z, yaw, w, d, out float yx, out float yz, out float yw, out float yd))
            {
                var fs = Fs;
                Fountains(st, fs);
                foreach (var (fx, fz) in fs)
                    if (GapToFountain(yx, yz, yaw, yw, yd, fx, fz) < FurnitureClear) return "fountain";
                var fu = Fu;
                Furniture(st, fu);
                foreach (var t in fu)
                    if (SiteMap.RectGap(yx, yz, yaw, yw, yd, t.x, t.z, t.yaw, t.w, t.d) < FurnitureClear) return "furniture";
            }
            else if (kind == LotKind.Well)
            {
                foreach (var o in st.Lots)
                {
                    if (o.retired || !Yard(o, out float ox, out float oz, out float ow, out float od)) continue;
                    if (GapToFountain(ox, oz, o.yaw, ow, od, x, z) < FurnitureClear) return "yard";
                }
            }
            else if (kind == LotKind.Plaza)
            {
                var fu = Fu;
                fu.Clear();
                Stalls(new Lot { kind = LotKind.Plaza, x = x, z = z, yaw = yaw, w = w, d = d }, fu);
                if (YardOnAny(st, fu)) return "yard";
            }
            return null;
        }

        /// <summary>Does any standing workshop's yard come within <see cref="FurnitureClear"/> of one of <paramref name="things"/>?</summary>
        static bool YardOnAny(Settlement st, List<(float x, float z, float yaw, float w, float d)> things)
        {
            foreach (var o in st.Lots)
            {
                if (o.retired || !Yard(o, out float ox, out float oz, out float ow, out float od)) continue;
                foreach (var t in things)
                    if (SiteMap.RectGap(ox, oz, o.yaw, ow, od, t.x, t.z, t.yaw, t.w, t.d) < FurnitureClear) return true;
            }
            return false;
        }

        [ThreadStatic] static List<(float, float)> fsT;
        [ThreadStatic] static List<(float, float, float, float, float)> fuT;
        static List<(float x, float z)> Fs => fsT ??= new List<(float, float)>();
        static List<(float x, float z, float yaw, float w, float d)> Fu => fuT ??= new List<(float, float, float, float, float)>();
    }
}
