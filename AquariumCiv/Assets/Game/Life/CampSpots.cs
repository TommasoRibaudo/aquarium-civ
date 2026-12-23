using System;
using System.Collections.Generic;

namespace AquariumCiv.Life
{
    /// <summary>
    /// fb4 #540: where the things round a camp's fire stand so they never overlap. Pure geometry (x/z in world units, angle as the
    /// stash uses it: x = cos, z = sin from the fire). The fixed things: the soup pot turned over by the stash (<see cref="PotAway"/>), the crumb's
    /// flat stone (fire + (0.34, 0.1)), the stash stand and pile (<see cref="CampStash"/>), the ring of seats (0.3) and the hide rack
    /// (<see cref="LifePlanner.HideFrameDistance"/> out, a bar across the line from the fire). The rack's side is the seed's, nudged off
    /// the stash and the stone; the Keeper's stew pot (a prop the sim drops somewhere in a ring) is moved to the nearest free spot.
    /// </summary>
    public static class CampSpots
    {
        public struct Disc { public float x, z, r; public Disc(float x, float z, float r) { this.x = x; this.z = z; this.r = r; } }

        /// <summary>Mirrors Pieces.RackHalfLength(2) and Pieces.RackHalfDepth (a view test pins them).</summary>
        public const float RackHalfLength = 0.22f, RackHalfDepth = 0.2f;
        /// <summary>#543: the fish rack's footprint (mirrors <see cref="FishRackSpot"/>: a slim bar, half length and half depth) and how far from the fire it stands.</summary>
        public const float FishHalfLength = FishRackSpot.HalfLength, FishHalfDepth = FishRackSpot.HalfDepth, FishDistance = FishRackSpot.Distance;
        /// <summary>The log seats round the fire (Pieces.Firepit: at these angles, 0.4 out, 0.3 long), and the room each takes.</summary>
        public static readonly float[] SeatAngles = { 0.4f, 2.5f, 4.6f };
        public const float SeatRadius = 0.4f, SeatRoom = 0.14f;
        /// <summary>The room two racks need between their middles, round the fire (radians).</summary>
        public const float RackGap = 1.0f;

        /// <summary>The room a prop of the Keeper's takes (bigger than life: 1.5x), and the nearest one stands to the fire (clear of the ring of seats).</summary>
        public const float PropRadius = 0.16f, MinFireDistance = 0.55f;
        /// <summary>#1101 (B98): where the soup pot lies upside down when it is away (mirrors <c>SoupScenes.PotAway</c>; a view test pins them), and its room.</summary>
        public static void PotAway(float fx, float fz, out float x, out float z)
        {
            CampStash.At(fx, fz, CampStash.PileRadius, out float sx, out float sz);
            float dx = -(float)Math.Cos(CampStash.Angle), dz = -(float)Math.Sin(CampStash.Angle);
            x = sx - dz * 0.24f - dx * 0.02f; z = sz + dx * 0.24f - dz * 0.02f;
        }
        public const float PotRoom = 0.1f;
        /// <summary>The crumb's flat stone (RelicProps: fire + (0.34, 0.1)).</summary>
        public const float StoneX = 0.34f, StoneZ = 0.10f, StoneRoom = 0.14f;

        /// <summary>The fixed things by the fire, as discs (the rack is separate: <see cref="DistanceToRack"/>).</summary>
        public static void FireSide(float fx, float fz, List<Disc> into)
        {
            PotAway(fx, fz, out float ox, out float oz); into.Add(new Disc(ox, oz, PotRoom));
            into.Add(new Disc(fx + StoneX, fz + StoneZ, StoneRoom));
            CampStash.At(fx, fz, CampStash.StandRadius, out float sx, out float sz);
            into.Add(new Disc(sx, sz, 0.12f));
            CampStash.At(fx, fz, CampStash.PileRadius, out float px, out float pz);
            into.Add(new Disc(px, pz, CampStash.PileExtent + 0.06f));
        }

        /// <summary>Distance from a point to the rack's footprint (0 inside it). The rack stands <paramref name="dist"/> from the fire at
        /// <paramref name="angle"/>, its bar across that line.</summary>
        public static float DistanceToRack(float fx, float fz, float angle, float dist, float px, float pz)
            => DistanceToRack(fx, fz, angle, dist, px, pz, RackHalfDepth, RackHalfLength + 0.035f);

        /// <summary>The same for a rack of its own size: half depth across the line from the fire, half length along its bar.</summary>
        public static float DistanceToRack(float fx, float fz, float angle, float dist, float px, float pz, float halfDepth, float halfLength)
        {
            float ux = (float)Math.Cos(angle), uz = (float)Math.Sin(angle);
            float rx = px - fx - ux * dist, rz = pz - fz - uz * dist;
            float across = rx * ux + rz * uz;          // along the line from the fire (the rack's depth)
            float along = rx * -uz + rz * ux;          // along the bar
            float dx = Math.Max(0f, Math.Abs(across) - halfDepth), dz = Math.Max(0f, Math.Abs(along) - halfLength);
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        static bool RackClearOfDiscs(float fx, float fz, float angle, float dist, List<Disc> discs)
        {
            foreach (var d in discs)
                if (DistanceToRack(fx, fz, angle, dist, d.x, d.z) < d.r) return false;
            return true;
        }

        /// <summary>The rack's angle: the seed's (<paramref name="seedAngle"/>), or the nearest one to it that leaves the stash, the stone
        /// and the pot clear (scans both ways in 5 degree steps).</summary>
        public static float RackAngle(float fx, float fz, float seedAngle, float dist, Func<float, float, bool> onPath = null)
        {
            float a = RackAngleScan(fx, fz, seedAngle, dist, onPath, out bool found);
            if (!found && onPath != null) a = RackAngleScan(fx, fz, seedAngle, dist, null, out found); // #700: no angle clear of paths: the old answer
            return a;
        }

        static float RackAngleScan(float fx, float fz, float seedAngle, float dist, Func<float, float, bool> onPath, out bool found)
        {
            found = true;
            var discs = new List<Disc>(); FireSide(fx, fz, discs);
            const float step = 5f * (float)(Math.PI / 180.0);
            for (int k = 0; k <= 36; k++)
                foreach (int s in new[] { 1, -1 })
                {
                    float a = seedAngle + s * k * step;
                    if (RackClearOfDiscs(fx, fz, a, dist, discs) && (onPath == null || !RackOnPath(fx, fz, a, dist, RackHalfDepth, RackHalfLength + 0.035f, onPath))) return a;
                    if (k == 0) break;
                }
            found = false;
            return seedAngle;
        }

        /// <summary>#700: does any part of a rack's footprint (as <see cref="DistanceToRack"/> measures it) lie on a path cell? Samples the
        /// footprint every 0.04 (a path cell is 0.1 wide), edges included.</summary>
        public static bool RackOnPath(float fx, float fz, float angle, float dist, float halfDepth, float halfLength, Func<float, float, bool> onPath)
        {
            if (onPath == null) return false;
            float ux = (float)Math.Cos(angle), uz = (float)Math.Sin(angle);
            float cx = fx + ux * dist, cz = fz + uz * dist;
            int na = Math.Max(1, (int)Math.Ceiling(halfDepth / 0.04f)), nb = Math.Max(1, (int)Math.Ceiling(halfLength / 0.04f));
            for (int i = -na; i <= na; i++)
                for (int j = -nb; j <= nb; j++)
                {
                    float across = halfDepth * i / na, along = halfLength * j / nb;
                    if (onPath(cx + ux * across - uz * along, cz + uz * across + ux * along)) return true;
                }
            return false;
        }

        /// <summary>The angle between two directions round the fire, 0 to pi.</summary>
        public static float AngleGap(float a, float b) => Gap(a, b);

        static float Gap(float a, float b)
        {
            float d = Math.Abs(a - b) % 6.2831853f;
            return d > 3.1415927f ? 6.2831853f - d : d;
        }

        /// <summary>The seats as discs (the hide rack ignores them; the fish rack and the props do not).</summary>
        public static void Seats(float fx, float fz, List<Disc> into)
        {
            foreach (float a in SeatAngles) into.Add(new Disc(fx + (float)Math.Cos(a) * SeatRadius, fz + (float)Math.Sin(a) * SeatRadius, SeatRoom));
        }

        /// <summary>#543: the fish rack's angle. It starts in the free gap (83 or 323 degrees) farther from the hide rack (<paramref name="hideAngle"/>,
        /// the angle <see cref="RackAngle"/> gave it) and moves the least that leaves it clear of the stash, the stone, the pot, the seats
        /// and the hide rack (<see cref="RackGap"/> round the fire).</summary>
        public static float FishRackAngle(float fx, float fz, float hideAngle, Func<float, float, bool> onPath = null)
        {
            float a = FishRackAngleScan(fx, fz, hideAngle, onPath, out bool found);
            if (!found && onPath != null) a = FishRackAngleScan(fx, fz, hideAngle, null, out found); // #700: nowhere clear of paths: the old answer
            return a;
        }

        static float FishRackAngleScan(float fx, float fz, float hideAngle, Func<float, float, bool> onPath, out bool found)
        {
            found = true;
            var discs = new List<Disc>(); FireSide(fx, fz, discs); Seats(fx, fz, discs);
            float start = Gap(FishRackSpot.Gaps[0], hideAngle) >= Gap(FishRackSpot.Gaps[1], hideAngle) ? FishRackSpot.Gaps[0] : FishRackSpot.Gaps[1];
            const float step = 5f * (float)(Math.PI / 180.0);
            for (int k = 0; k <= 36; k++)
                foreach (int sgn in new[] { 1, -1 })
                {
                    float a = start + sgn * k * step;
                    bool ok = Gap(a, hideAngle) >= RackGap;
                    for (int i = 0; i < discs.Count && ok; i++)
                        ok = DistanceToRack(fx, fz, a, FishDistance, discs[i].x, discs[i].z, FishHalfDepth, FishHalfLength) >= discs[i].r;
                    if (ok && onPath != null) ok = !RackOnPath(fx, fz, a, FishDistance, FishHalfDepth, FishHalfLength, onPath);
                    if (ok) return a;
                    if (k == 0) break;
                }
            found = false;
            return start;
        }

        /// <summary>Is a prop of the Keeper's at (x, z) clear of the fire, the seats, the fixed things, the rack and the extra discs
        /// (tents, other props)?</summary>
        public static bool Clear(float fx, float fz, float rackAngle, float rackDist, float x, float z, List<Disc> fixedDiscs, List<Disc> extra, float fishAngle = float.NaN, Func<float, float, bool> onPath = null)
        {
            if (onPath != null && onPath(x, z)) return false; // #700: a prop of the Keeper's never stands on a path
            float dx = x - fx, dz = z - fz;
            if (dx * dx + dz * dz < MinFireDistance * MinFireDistance) return false;
            if (DistanceToRack(fx, fz, rackAngle, rackDist, x, z) < PropRadius) return false;
            if (!float.IsNaN(fishAngle) && DistanceToRack(fx, fz, fishAngle, FishDistance, x, z, FishHalfDepth, FishHalfLength) < PropRadius) return false; // #543
            foreach (var d in fixedDiscs) if (Dist(x, z, d.x, d.z) < d.r + PropRadius * 0.6f) return false;
            if (extra != null) foreach (var d in extra) if (Dist(x, z, d.x, d.z) < d.r + PropRadius) return false;
            return true;
        }

        static float Dist(float ax, float az, float bx, float bz) => (float)Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));

        /// <summary>The spot for a Keeper's prop the sim left at (<paramref name="wantX"/>, <paramref name="wantZ"/>): there if that is
        /// clear, else the nearest clear one on rings round the fire (24 angles). Same answer for the same inputs.</summary>
        public static void Spot(float fx, float fz, float rackAngle, float rackDist, float wantX, float wantZ, List<Disc> extra, out float x, out float z, float fishAngle = float.NaN, Func<float, float, bool> onPath = null)
        {
            var fixedDiscs = new List<Disc>(); FireSide(fx, fz, fixedDiscs);
            x = wantX; z = wantZ;
            if (Clear(fx, fz, rackAngle, rackDist, wantX, wantZ, fixedDiscs, extra, fishAngle, onPath)) return;
            float best = float.MaxValue;
            // B3 tester fixes (4): the inner rings first; a village's crowded fire side looks farther out before it gives up on a clear spot
            foreach (var rings in Rings)
            {
                foreach (float r in rings)
                    for (int i = 0; i < 24; i++)
                    {
                        float a = i / 24f * 6.2831853f;
                        float cx = fx + (float)Math.Cos(a) * r, cz = fz + (float)Math.Sin(a) * r;
                        if (!Clear(fx, fz, rackAngle, rackDist, cx, cz, fixedDiscs, extra, fishAngle, onPath)) continue;
                        float d = Dist(cx, cz, wantX, wantZ);
                        if (d < best) { best = d; x = cx; z = cz; }
                    }
                if (best < float.MaxValue) return;
            }
        }

        static readonly float[][] Rings = { new[] { 0.6f, 0.72f, 0.84f, 0.96f }, new[] { 1.08f, 1.2f, 1.32f } };
    }
}
