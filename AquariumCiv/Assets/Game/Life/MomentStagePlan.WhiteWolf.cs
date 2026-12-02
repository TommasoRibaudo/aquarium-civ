// #441 (animation-specs B21.d): the white wolf, a pure moment with no choice. Pure (System and the Life/Sim types), as the rest of the plan.
using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;

namespace AquariumCiv.Life
{
    public sealed partial class MomentStagePlan
    {
        /// <summary>B21.d: the most people who come out to look.</summary>
        public const int MaxWhiteWolf = 16;
        /// <summary>The watchers' rows: across the way to the high ground, this far apart (a row farther out fans a little wider, by
        /// <see cref="RowFan"/> a row); at most <see cref="PerRow"/> to a row, the rows <see cref="RowGap"/> apart; the kids' rows this far ahead
        /// of the grown-ups'; the first row this far out from the fire toward the wolf (at most 0.4 of the way) [est]. polish-p9 Pass 2: the
        /// village clip packed 13-21 dolls within 0.6 u of the fire (the rows' middle 0.35 u out, up to 16 in one row): fewer to a row, more rows,
        /// farther out.</summary>
        public const float WatchGap = 0.15f, KidRowAhead = 0.12f, WatchFromFire = 0.55f, RowGap = 0.17f, RowFan = 0.12f;
        public const int PerRow = 6;
        /// <summary>No watcher's spot nearer the fire's middle than this: past the view's push-out ring (<see cref="FireClear"/>, 0.3) with a
        /// margin, so no spot is ever moved by it (the clip: 0.27 u after the push-out and the stacking round it).</summary>
        public const float WatchFireClear = 0.42f;
        /// <summary>No watcher nearer the white wolf's spot than this (the 0.3 u rule with a wide margin).</summary>
        public const float WatchWolfClear = 0.75f;
        /// <summary>The kid stands this far beside the grown-up before the lift; on the back it is this far behind their middle.</summary>
        public const float LiftBeside = 0.09f, RideBehind = 0.03f;

        /// <summary>B21.d (the view reads these): when the white wolf starts its sit-howl and when it turns to go (plan seconds), the kid
        /// lifted onto a grown-up's back (keys, 0 none) and when.</summary>
        public float whiteHowlAt = -1f, whiteGoAt = -1f, liftAt = -1f;
        public int liftKid, liftCarrier;

        /// <summary>
        /// B21.d: at dusk a white wolf stands on the high ground at the wood's edge (<see cref="MomentGeometry.ridgeX"/>); everyone comes out
        /// and stands looking, in two rows between the fire and the wolf (the kids in front), all facing it. It howls (5 s) once they are out;
        /// a kid is lifted onto a grown-up's back (0.6 s) a second into it; it turns and is gone; they stand on, still (the end beat: nobody
        /// speaks). Never nearer the wolf than the fire's side of the rows (the wolf stays past the firelight's edge, the rule's).
        /// </summary>
        bool WhiteWolf(MomentCast c)
        {
            if (!geo.hasRidge) return Fail("no high ground for the white wolf");
            float fx = geo.fireX, fz = geo.fireZ;
            var all = new List<MomentPerson>();
            if (c.hasOfficiant) all.Add(c.officiant);
            foreach (var g in c.grown) if (all.Count < MaxWhiteWolf) all.Add(g);
            foreach (var k in c.kids) if (all.Count < MaxWhiteWolf) all.Add(k);
            all.RemoveAll(p => GoAt(p.key, 0f, 1.5f) + p.walk + 0.5f > MaxGather);
            if (all.Count == 0) return Fail("nobody to come out and look");
            float ux = geo.ridgeX - fx, uz = geo.ridgeZ - fz, ul = (float)Math.Sqrt(ux * ux + uz * uz);
            if (ul < 1e-3f) { ux = Gx; uz = Gz; ul = 1f; }
            ux /= ul; uz /= ul;
            float px = -uz, pz = ux;
            float from = Math.Max(WatchFireClear, Math.Min(WatchFromFire, ul * 0.4f));
            float cx = fx + ux * from, cz = fz + uz * from;
            centreX = cx; centreZ = cz;

            var grown = all.FindAll(p => !p.kid);
            var kids = all.FindAll(p => p.kid);
            // the rows' spots, from the middle outward: never on a building's footprint or in the fire's ring, a row's gap from every other
            // (sign-off shots 2026-12-02: a straight 16-wide row ran through the houses round a village green, and a near ridge put it in
            // the fire, where the view's push-out stacked several on one point); whoever gets no spot stays home
            var taken = new List<(float x, float z)>();
            bool Free(float x, float z) =>
                !(geo.blocked != null && geo.blocked(x, z)) && Dist(x, z, fx, fz) >= WatchFireClear && Dist(x, z, geo.ridgeX, geo.ridgeZ) >= WatchWolfClear
                && !taken.Exists(q => Dist(q.x, q.z, x, z) < WatchGap * 0.9f);
            // the rows outward from the first (toward the wolf), at most PerRow to a row, each fanned a little wider; when the way out is short
            // (the high ground near), the rows go back past the fire's far side
            int rowsUsed = 0;
            List<(float x, float z)> Slots(int n, float ahead0)
            {
                var r = new List<(float x, float z)>();
                for (int row = 0; r.Count < n && row < 10; row++)
                {
                    int ri = row < 4 ? row : 3 - row; // 0, 1, 2, 3, then -1, -2, ...
                    float ahead = ahead0 + ri * RowGap, gap = WatchGap * (1f + RowFan * Math.Abs(ri));
                    int inRow = 0;
                    for (int k = 0; inRow < PerRow && r.Count < n && k < 4 * PerRow; k++)
                    {
                        int sgn = (k & 1) == 1 ? 1 : -1;
                        float o = (k + 1) / 2 * sgn * gap + ((row & 1) == 1 ? gap * 0.5f : 0f); // the rows stagger, so the row behind looks between
                        float x = cx + px * o + ux * ahead, z = cz + pz * o + uz * ahead;
                        ClampIn(ref x, ref z, 0.12f);
                        if (!Free(x, z)) continue;
                        r.Add((x, z)); taken.Add((x, z)); inRow++;
                        rowsUsed = Math.Max(rowsUsed, ri + 1);
                    }
                }
                return r;
            }
            var grownAt = Slots(grown.Count, 0f);
            if (grownAt.Count < grown.Count) grown.RemoveRange(grownAt.Count, grown.Count - grownAt.Count);
            int grownRows = Math.Max(1, rowsUsed);
            var kidsAt = Slots(kids.Count, (grownRows - 1) * RowGap + KidRowAhead);
            // the lift's kid takes no row spot (beside its grown-up), so the last kid's spot is spare when one is lifted
            if (kidsAt.Count < kids.Count - (grown.Count > 0 && kids.Count > 0 ? 1 : 0)) kids.RemoveRange(kidsAt.Count + (grown.Count > 0 ? 1 : 0), kids.Count - kidsAt.Count - (grown.Count > 0 ? 1 : 0));
            if (grown.Count + kids.Count == 0) return Fail("no open ground between the fire and the high ground");
            all = new List<MomentPerson>(grown); all.AddRange(kids);

            // the lift: the first kid and the grown-up nearest it; the kid stands beside them, not in the kids' row
            MomentPerson? liftK = null, liftG = null;
            if (kids.Count > 0 && grown.Count > 0)
            {
                liftK = kids[0];
                float best = float.MaxValue;
                foreach (var g in grown) { float d = Dist(g.x, g.z, kids[0].x, kids[0].z); if (d < best) { best = d; liftG = g; } }
                kids.RemoveAt(0);
            }

            float gather = 3f;
            foreach (var p in all) gather = Math.Max(gather, GoAt(p.key, 0f, 1.5f) + p.walk + 0.5f);
            float tH = Math.Max(gather, WolfNight.StandFirst);
            float tLift = tH + WolfNight.LiftAfter, tLifted = tLift + WolfNight.LiftSeconds;
            float tGo = tH + WolfNight.WhiteHowl + WolfNight.LeaveAfter, tEnd = tGo + WolfNight.LeaveSeconds + WolfNight.StillAfter;
            whiteHowlAt = tH; whiteGoAt = tGo;

            for (int i = 0; i < grown.Count; i++)
            {
                var g = grown[i];
                var m = Add(g, c.hasOfficiant && g.key == c.officiant.key ? MomentRole.Leader : MomentRole.Guest);
                var (x, z) = grownAt[i];
                Put(m, Facing(Travel(m, GoAt(m.key, 0f, 1.5f), tH, x, z), geo.ridgeX, geo.ridgeZ));
                if (liftG.HasValue && g.key == liftG.Value.key)
                {
                    liftCarrier = g.key; liftAt = tLift;
                    Put(m, Facing(Here(m, StageBeat.Stand, ActivityKind.Watch, tH, tLift), geo.ridgeX, geo.ridgeZ));
                    var lift = Facing(Here(m, StageBeat.PiggyLift, ActivityKind.Watch, tLift, tEnd), geo.ridgeX, geo.ridgeZ); lift.endBeat = true;
                    Put(m, lift);
                    // the kid: beside them first, then up onto the back
                    var k = liftK.Value;
                    var km = Add(k, MomentRole.Kid);
                    liftKid = k.key;
                    float bx = x + px * LiftBeside, bz = z + pz * LiftBeside, rx = x - ux * RideBehind, rz = z - uz * RideBehind;
                    if (Dist(bx, bz, fx, fz) < WatchFireClear || geo.blocked != null && geo.blocked(bx, bz)) { bx = x - px * LiftBeside; bz = z - pz * LiftBeside; } // the other side
                    if (Dist(rx, rz, fx, fz) < FireClear) { rx = x; rz = z; }
                    Put(km, Facing(Travel(km, GoAt(km.key, 0f, 1.5f), tH, bx, bz), geo.ridgeX, geo.ridgeZ));
                    Put(km, Facing(Here(km, StageBeat.Stand, ActivityKind.Watch, tH, tLift), geo.ridgeX, geo.ridgeZ));
                    Put(km, Facing(Step(StageBeat.PiggyRide, ActivityKind.Watch, tLift, tLifted, bx, bz, rx, rz), geo.ridgeX, geo.ridgeZ));
                    var ride = Facing(Step(StageBeat.PiggyRide, ActivityKind.Watch, tLifted, tEnd, rx, rz, rx, rz), geo.ridgeX, geo.ridgeZ);
                    ride.cue = -WolfNight.LiftSeconds; // the same lift, held: the beat goes on from where the first half left it
                    ride.endBeat = true;
                    Put(km, ride);
                    continue;
                }
                var still = Facing(Here(m, StageBeat.Stand, ActivityKind.Watch, tH, tEnd), geo.ridgeX, geo.ridgeZ); still.endBeat = true;
                Put(m, still);
            }
            for (int i = 0; i < kids.Count; i++)
            {
                var m = Add(kids[i], MomentRole.Kid);
                var (x, z) = kidsAt[i];
                Put(m, Facing(Travel(m, GoAt(m.key, 0f, 1.5f), tH, x, z), geo.ridgeX, geo.ridgeZ));
                var still = Facing(Here(m, StageBeat.Stand, ActivityKind.Watch, tH, tEnd), geo.ridgeX, geo.ridgeZ); still.endBeat = true;
                Put(m, still);
            }
            return true;
        }

    }
}
