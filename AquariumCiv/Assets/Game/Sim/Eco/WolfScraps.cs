using System;
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim.Eco
{
    /// <summary>
    /// #442 / #443 (animation-specs B22, B23): the wolves' points of the meat thief, the scraps path's grey wolf, the trailing wolf and the
    /// ravens' kill, as a pure planner (no Unity, no dice): every point a scene draws goes through these checks, and SimTests walks them.
    /// The hard rules (decisions.md 2026-11-07/08): a wolf never touches a person (the planner keeps <see cref="WolfRules.PersonGap"/>),
    /// never comes in among the tents (<see cref="WolfRules.InTentRing"/>), is never killed. The one point inside the firelight's edge is the
    /// thief's grab at the rack (spec P9 rules: "the closest they get: the bone spot, the rack at the camp's edge"); everything else keeps
    /// <see cref="WolfRules.FirelightEdge"/>. Every number is [est] until AnimBench and the AnimLab clip.
    /// </summary>
    public static class WolfScraps
    {
        // ------------------------------------------------------------------ B22.a the meat thief
        /// <summary>The thief comes out of the dark from this far beyond the rack, stops twice on the way (at these shares of its walk, for
        /// <see cref="StopSeconds"/>), and stands this far off the rack's middle (on its far side from the fire) to snap a strip; it trots
        /// off with it this far.</summary>
        public const float ComeFrom = 1.0f, StopA = 0.35f, StopB = 0.7f, StopSeconds = 0.9f, GrabGap = 0.17f, AwayFar = 1.1f;
        /// <summary>The thief's slow, low walk (box units a second) and its trot off.</summary>
        public const float SlinkSpeed = 0.1f, TrotOff = 0.3f;
        /// <summary>The waving goes on this long before the wolf snaps the strip; the people stand looking after it this long.</summary>
        public const float WaveBeforeSnap = 1.6f, LookAfter = 2.4f;

        /// <summary>The thief's walk: out of the dark (<see cref="sx"/>), two stops, the grab at the rack, off into the dark with the strip.</summary>
        public struct ThiefPath
        {
            public bool ok;
            public string why;
            public float sx, sz, ax, az, bx, bz, gx, gz, ox, oz;
            /// <summary>Every point on its walk, every <paramref name="step"/> box units (the tests and the view's rule count).</summary>
            public List<(float x, float z)> Points(float step = 0.04f)
            {
                var r = new List<(float, float)>();
                Seg(r, sx, sz, gx, gz, step); Seg(r, gx, gz, ox, oz, step);
                return r;
            }
        }

        static void Seg(List<(float, float)> r, float ax, float az, float bx, float bz, float step)
        {
            float len = Terrain.Dist(ax, az, bx, bz); int n = Math.Max(1, (int)Math.Ceiling(len / step));
            for (int i = 0; i <= n; i++) { float k = i / (float)n; r.Add((ax + (bx - ax) * k, az + (bz - az) * k)); }
        }

        /// <summary>The thief's point may stand here: on the land, outside the tent ring, 0.3 u from everyone (the firelight's floor is
        /// waived for its walk to the rack: the rack stands at the camp's edge, inside the light).</summary>
        public static bool ThiefOk(float x, float z, WolfGround g, IReadOnlyList<float> people) =>
            WolfRules.OnLand(g, x, z) && !WolfRules.InTentRing(x, z, g.ring) && !WolfRules.NearPerson(x, z, people);

        /// <summary>Plans the thief at the rack (<paramref name="rackX"/>, <paramref name="rackZ"/>), coming from the den's side: the grab
        /// point on the rack's far side from the fire (turned up to ±90 degrees in 15 degree steps until it is clear), the way in from
        /// <see cref="ComeFrom"/> farther out, and the way off. Every point keeps <see cref="ThiefOk"/> with <paramref name="people"/>
        /// (x, z pairs) and the way in and off stays outside the firelight's edge except its last stretch to the rack.</summary>
        public static ThiefPath Thief(WolfGround g, float rackX, float rackZ, float denX, float denZ, IReadOnlyList<float> people)
        {
            var p = new ThiefPath();
            float ox = rackX - g.fireX, oz = rackZ - g.fireZ, ol = MathF.Sqrt(ox * ox + oz * oz);
            if (ol < 1e-4f) { ox = denX - g.fireX; oz = denZ - g.fireZ; ol = MathF.Max(1e-4f, MathF.Sqrt(ox * ox + oz * oz)); }
            ox /= ol; oz /= ol;
            // lean toward the den: the side it comes from
            float dx = denX - rackX, dz = denZ - rackZ;
            float side = MathF.Sign(-oz * dx + ox * dz);
            for (int k = 0; k < 13; k++)
            {
                float deg = (k % 2 == 0 ? 1 : -1) * side * ((k + 1) / 2) * 15f;
                if (side == 0f) deg = (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * 15f;
                float r = deg * MathF.PI / 180f, c = MathF.Cos(r), s = MathF.Sin(r);
                float ux = ox * c - oz * s, uz = ox * s + oz * c;
                float gx = rackX + ux * GrabGap, gz = rackZ + uz * GrabGap;
                float sx = gx + ux * ComeFrom, sz = gz + uz * ComeFrom;
                // off: out along the same way, bent toward the den
                float awx = ux + (dx * 0.3f), awz = uz + (dz * 0.3f), al = MathF.Max(1e-4f, MathF.Sqrt(awx * awx + awz * awz));
                float fx = gx + awx / al * AwayFar, fz = gz + awz / al * AwayFar;
                for (int t = 0; t < 10 && !WolfRules.OnLand(g, sx, sz); t++) { sx -= ux * 0.08f; sz -= uz * 0.08f; }
                for (int t = 0; t < 10 && !WolfRules.OnLand(g, fx, fz); t++) { fx -= awx / al * 0.08f; fz -= awz / al * 0.08f; }
                var tryP = new ThiefPath { ok = true, sx = sx, sz = sz, gx = gx, gz = gz, ox = fx, oz = fz,
                    ax = sx + (gx - sx) * StopA, az = sz + (gz - sz) * StopA, bx = sx + (gx - sx) * StopB, bz = sz + (gz - sz) * StopB };
                bool fine = Terrain.Dist(sx, sz, gx, gz) > 0.4f;
                foreach (var (x, z) in tryP.Points()) if (!ThiefOk(x, z, g, people)) { fine = false; break; }
                if (fine) return tryP;
            }
            p.why = "no clear way to the rack (tents or people all round it)";
            return p;
        }

        // ------------------------------------------------------------------ B22.b the two outcomes
        /// <summary>The thorn ring round the rack: this many thorny bundles laid in a ring this far round the rack's middle, the torch stake
        /// this far out from the ring on the camp's side, and the weave's length (B18.a's weave, 6 s).</summary>
        public const int ThornBundles = 6;
        public const float ThornRadius = 0.27f, StakeOut = 0.08f, WeaveSeconds = 6f;

        /// <summary>The thorn bundles' points round the rack (box x, z), the first on the far side from the fire.</summary>
        public static List<(float x, float z)> ThornRing(float fireX, float fireZ, float rackX, float rackZ)
        {
            var r = new List<(float, float)>();
            float a0 = MathF.Atan2(rackZ - fireZ, rackX - fireX);
            for (int i = 0; i < ThornBundles; i++)
            {
                float a = a0 + i * (MathF.PI * 2f / ThornBundles);
                r.Add((rackX + MathF.Cos(a) * ThornRadius, rackZ + MathF.Sin(a) * ThornRadius));
            }
            return r;
        }

        /// <summary>The torch stake by the ring: on the ring's fire side, a little to the right (box x, z).</summary>
        public static (float x, float z) TorchStake(float fireX, float fireZ, float rackX, float rackZ)
        {
            float a = MathF.Atan2(fireZ - rackZ, fireX - rackX) + 0.5f, r = ThornRadius + StakeOut;
            return (rackX + MathF.Cos(a) * r, rackZ + MathF.Sin(a) * r);
        }

        /// <summary>The torch stake is lit each night (view hours).</summary>
        public static bool TorchLit(float hour) => hour >= 18.5f || hour < 5.5f;

        // ------------------------------------------------------------------ B22.c the grey wolf at the bone spot
        /// <summary>It comes at dusk (view hours), lies this far from the pile (the spec: 0.2 u) and stays a visit this long at first, longer
        /// as it grows bold (<see cref="StaySeconds"/>).</summary>
        public const float DuskFrom = 17.6f, DuskTo = 19.6f, LieFromPile = 0.2f, StayMin = 14f, StayMore = 12f;
        /// <summary>The kid edges two steps closer (this far each), then a grown-up pulls them back.</summary>
        public const float KidStep = 0.06f, KidSteps = 2;

        /// <summary>The visit's length: <see cref="StayMin"/> at first, up to <see cref="StayMore"/> more over a year (<paramref name="year01"/>).</summary>
        public static float StaySeconds(float year01) => StayMin + StayMore * Math.Clamp(year01, 0f, 1f);

        /// <summary>Where the grey wolf lies by the pile: <see cref="LieFromPile"/> from the pile, on the side away from the fire and toward
        /// <paramref name="lieX"/>/<paramref name="lieZ"/> (the sim's <c>GreyWolfSpot</c>: its distance from the fire over the year). Never
        /// nearer the fire than the firelight's edge, outside the tent ring, 0.3 u from everyone; false when no point is safe (it stays in
        /// the trees).</summary>
        public static bool LieSpot(WolfGround g, float pileX, float pileZ, float lieX, float lieZ, float denX, float denZ, IReadOnlyList<float> people, out float x, out float z)
        {
            float dx = lieX - pileX, dz = lieZ - pileZ, l = MathF.Sqrt(dx * dx + dz * dz);
            if (l < 1e-4f) { dx = pileX - g.fireX; dz = pileZ - g.fireZ; l = MathF.Max(1e-4f, MathF.Sqrt(dx * dx + dz * dz)); }
            x = pileX + dx / l * LieFromPile; z = pileZ + dz / l * LieFromPile;
            if (Terrain.Dist(x, z, g.fireX, g.fireZ) < WolfRules.FirelightEdge)
            {   // keep the floor: slide round the pile, away from the fire
                float ax = pileX - g.fireX, az = pileZ - g.fireZ, al = MathF.Max(1e-4f, MathF.Sqrt(ax * ax + az * az));
                x = pileX + ax / al * LieFromPile; z = pileZ + az / al * LieFromPile;
            }
            return WolfRules.Keep(ref x, ref z, denX, denZ, g, people, WolfRules.FirelightEdge);
        }

        // ------------------------------------------------------------------ B23.a the wolf trailing the hunters
        /// <summary>The trailing wolf never comes nearer the hunters than this (the scraps path's nearest, 0.6 u, is the sim's
        /// <c>WolfTrailDistance</c>); it keeps <see cref="TrailFloor"/> however bold.</summary>
        public const float TrailFloor = 0.6f;
        /// <summary>Hunters moving slower than this (box units a second) count as stopped: so does the wolf.</summary>
        public const float StopSpeed = 0.02f;
        /// <summary>After the carry leaves the kill the wolf waits this long, trots to the bundle, sniffs, takes it and trots off.</summary>
        public const float BundleWait = 2.5f, BundleSniff = 0.8f, TrailTrot = 0.22f;

        /// <summary>The point <paramref name="behind"/> box units back along <paramref name="path"/> (x, z pairs, oldest first: the rearmost
        /// hunter's trace), or its first point when the path is shorter. The wolf walks the hunters' own way, so it stops when they stop.</summary>
        public static (float x, float z) TrailPoint(IReadOnlyList<float> path, float behind)
        {
            if (path == null || path.Count < 2) return (0f, 0f);
            int n = path.Count / 2;
            float left = MathF.Max(0f, behind);
            float px = path[(n - 1) * 2], pz = path[(n - 1) * 2 + 1];
            for (int i = n - 2; i >= 0; i--)
            {
                float qx = path[i * 2], qz = path[i * 2 + 1];
                float d = Terrain.Dist(px, pz, qx, qz);
                if (d >= left && d > 1e-6f) { float k = left / d; return (px + (qx - px) * k, pz + (qz - pz) * k); }
                left -= d; px = qx; pz = qz;
            }
            return (path[0], path[1]);
        }

        /// <summary>How far the trailing wolf keeps behind (the sim's distance, never under <see cref="TrailFloor"/>).</summary>
        public static float TrailBehind(float simDistance) => MathF.Max(TrailFloor, simDistance);

        /// <summary>The trailing wolf may stand here: on the land, outside the tent ring and the firelight's edge, and at least
        /// <paramref name="gap"/> from every hunter and 0.3 u from everyone else (x, z pairs).</summary>
        public static bool TrailOk(float x, float z, WolfGround g, IReadOnlyList<float> hunters, float gap, IReadOnlyList<float> others) =>
            WolfRules.Allowed(x, z, g, others, WolfRules.FirelightEdge) && !WolfRules.NearPerson(x, z, hunters, gap - 1e-3f);

        /// <summary>Pass 2 fix (#443): the trailing wolf's spot. Walks back along the hunters' way (<paramref name="path"/>, x, z pairs,
        /// oldest first) from its newest point, every 0.05 u, and takes the first point that is <see cref="TrailOk"/>: at least
        /// <paramref name="behind"/> in a straight line from <b>every</b> hunter, out of the firelight and the tents, 0.3 u from everyone
        /// else. (The old spot, <paramref name="behind"/> of arc length back, sat within 1 u of a hunter whenever the trace zigzagged or the
        /// hunters lingered, so the wolf waited the whole stalk.) False when no point of the way is clear yet: it waits in the trees.</summary>
        public static bool TrailSpot(IReadOnlyList<float> path, WolfGround g, IReadOnlyList<float> hunters, float behind, IReadOnlyList<float> others,
                                     out float x, out float z)
        {
            x = z = 0f;
            if (path == null || path.Count < 2) return false;
            int n = path.Count / 2;
            float px = path[(n - 1) * 2], pz = path[(n - 1) * 2 + 1];
            if (TrailOk(px, pz, g, hunters, behind, others)) { x = px; z = pz; return true; }
            for (int i = n - 2; i >= 0; i--)
            {
                float qx = path[i * 2], qz = path[i * 2 + 1], d = Terrain.Dist(px, pz, qx, qz);
                int steps = Math.Max(1, (int)MathF.Ceiling(d / 0.05f));
                for (int s = 1; s <= steps; s++)
                {
                    float k = s / (float)steps, cx = px + (qx - px) * k, cz = pz + (qz - pz) * k;
                    if (TrailOk(cx, cz, g, hunters, behind, others)) { x = cx; z = cz; return true; }
                }
                px = qx; pz = qz;
            }
            return false;
        }

        /// <summary>Anyone nearer the wolf than this and it gives way (it steps off; it never stands while people walk into it).</summary>
        public const float GiveWayAt = 0.5f;

        static readonly float[] Turns = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 120f, -120f, 150f, -150f };

        static float Nearest(float x, float z, IReadOnlyList<float> a, IReadOnlyList<float> b, out float fx, out float fz)
        {
            float m = float.MaxValue; fx = x; fz = z;
            for (int l = 0; l < 2; l++)
            {
                var list = l == 0 ? a : b;
                if (list == null) continue;
                for (int k = 0; k + 1 < list.Count; k += 2)
                {
                    float d = Terrain.Dist(x, z, list[k], list[k + 1]);
                    if (d < m) { m = d; fx = list[k]; fz = list[k + 1]; }
                }
            }
            return m;
        }

        /// <summary>The nearest person of either list (x, z pairs) to (x, z); MaxValue when none.</summary>
        public static float NearestPerson(float x, float z, IReadOnlyList<float> a, IReadOnlyList<float> b) => Nearest(x, z, a, b, out _, out _);

        static bool FireOk(float x, float z, float cx, float cz, WolfGround g)
        {
            float before = Terrain.Dist(x, z, g.fireX, g.fireZ), after = Terrain.Dist(cx, cz, g.fireX, g.fireZ);
            return after >= WolfRules.FirelightEdge - 1e-4f || after >= before;
        }

        /// <summary>A wolf's step of <paramref name="step"/> box units from (x, z) toward (tx, tz) that keeps every rule: on the land,
        /// outside the tent ring, not into the firelight (nor deeper in if it stands there), at least <paramref name="gap"/> from every
        /// person of <paramref name="a"/> and <see cref="WolfRules.PersonGap"/> from <paramref name="b"/>. Tries straight on, then turns of
        /// up to 60° (round the firelight, round a tent), never a step that leaves it farther from the target. False: it stands.</summary>
        public static bool StepToward(float x, float z, float tx, float tz, float step, WolfGround g, IReadOnlyList<float> a, float gap,
                                      IReadOnlyList<float> b, out float nx, out float nz)
        {
            nx = x; nz = z;
            float dx = tx - x, dz = tz - z, d = MathF.Sqrt(dx * dx + dz * dz);
            if (d < 1e-5f) return false;
            float s = MathF.Min(step, d);
            for (int i = 0; i < 5; i++)
            {
                float r = Turns[i] * MathF.PI / 180f, c = MathF.Cos(r), sn = MathF.Sin(r);
                float cx = x + (dx * c - dz * sn) / d * s, cz = z + (dx * sn + dz * c) / d * s;
                if (i > 0 && Terrain.Dist(cx, cz, tx, tz) >= d) continue;
                if (!WolfRules.OnLand(g, cx, cz) || WolfRules.InTentRing(cx, cz, g.ring) || !FireOk(x, z, cx, cz, g)) continue;
                if (WolfRules.NearPerson(cx, cz, a, MathF.Max(gap, WolfRules.PersonGap) - 1e-3f) || WolfRules.NearPerson(cx, cz, b)) continue;
                nx = cx; nz = cz; return true;
            }
            return false;
        }

        /// <summary>When anyone is nearer than <see cref="GiveWayAt"/>, the wolf's step of <paramref name="step"/> away from the nearest
        /// person (straight away, then turns of up to 150°, the den's side first) that leaves it farther from everyone and keeps the land,
        /// tent and firelight rules. False when no one is near, or no such step exists.</summary>
        public static bool GiveWay(float x, float z, float denX, float denZ, float step, WolfGround g, IReadOnlyList<float> a,
                                   IReadOnlyList<float> b, out float nx, out float nz, float within = GiveWayAt)
        {
            nx = x; nz = z;
            float near = Nearest(x, z, a, b, out float fx, out float fz);
            if (near >= within) return false;
            float ax = x - fx, az = z - fz, al = MathF.Sqrt(ax * ax + az * az);
            if (al < 1e-5f) { ax = denX - x; az = denZ - z; al = MathF.Max(1e-5f, MathF.Sqrt(ax * ax + az * az)); }
            ax /= al; az /= al;
            float side = (ax * (denZ - z) - az * (denX - x)) >= 0f ? 1f : -1f; // turn toward the den first
            foreach (float t in Turns)
            {
                float r = side * t * MathF.PI / 180f, c = MathF.Cos(r), sn = MathF.Sin(r);
                float cx = x + (ax * c - az * sn) * step, cz = z + (ax * sn + az * c) * step;
                if (Nearest(cx, cz, a, b, out _, out _) <= near) continue;
                if (!WolfRules.OnLand(g, cx, cz) || WolfRules.InTentRing(cx, cz, g.ring) || !FireOk(x, z, cx, cz, g)) continue;
                nx = cx; nz = cz; return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ B23.a polish-p9 Pass 4: the trailing wolf's own walk
        /// <summary>Pass 4 (#443, the live check: the nearest hunter at 0.76-0.79 u, the wolf zig-zagging to the bundle and 0.14 u short when
        /// the hunt ended): the spot it heads for is low-passed over this many seconds (the lawful point on the hunters' way jumps as they
        /// move); it turns at most <see cref="TrailTurn"/> degrees a second (twice that giving way), speeds up and slows down smoothly, starts
        /// giving way <see cref="TrailComfort"/> before the trail distance (from where the hunters will be in <see cref="TrailLook"/> s), and
        /// gives way at up to <see cref="FleeMax"/> u/s (the pole runner runs at ~0.5).</summary>
        public const float TrailSmooth = 1.2f, TrailTurn = 110f, TrailComfort = 0.4f, TrailLook = 0.9f, TrailAccel = 0.5f, FleeMax = 0.95f;
        /// <summary>After a hit the wolf waits aside: at least the trail distance plus this from the kill and from the way home (kill to fire).</summary>
        public const float AsideMargin = 0.35f;
        /// <summary>It sniffs once this near its spot by the bundle (<see cref="BundleReach"/> from the bundle's middle).</summary>
        public const float BundleArrive = 0.03f, BundleReach = 0.07f;

        /// <summary>
        /// Pass 4 (#443): the trailing wolf's walk, pure so SimTests steps it as WolfTrailView does. One <see cref="Step"/> a frame: the aim
        /// (the lawful trail spot, the spot aside, the bundle) is low-passed; the wolf heads for it at a turn rate it cannot exceed; when a
        /// hunter is (or will be within <see cref="TrailLook"/> s) inside the trail distance plus <see cref="TrailComfort"/> it steers off
        /// their way (sideways to a hunter walking at it, never straight back along their line), as fast as needed; every step keeps the
        /// rules (land, tents, firelight, 0.3 u from everyone; never nearer a hunter inside the trail distance) or slides along them.
        /// </summary>
        public sealed class TrailWalk
        {
            public float x, z;
            /// <summary>Radians, atan2(dx, dz): the way it faces and walks.</summary>
            public float heading, speed;
            public float aimX, aimZ;
            public bool aimed;
            public bool Moved { get; private set; }
            public bool Fleeing { get; private set; }
            /// <summary>The hunters' fastest speed (u/s, smoothed).</summary>
            public float HunterSpeed { get; private set; }
            readonly List<float> lastH = new List<float>(), vel = new List<float>();

            public void Place(float px, float pz, float faceX, float faceZ)
            {
                x = px; z = pz; speed = 0f; aimed = false; lastH.Clear(); vel.Clear(); HunterSpeed = 0f;
                float fx = faceX - px, fz = faceZ - pz;
                if (fx * fx + fz * fz > 1e-8f) heading = MathF.Atan2(fx, fz);
            }

            static float Wrap(float a) { while (a > MathF.PI) a -= 2f * MathF.PI; while (a < -MathF.PI) a += 2f * MathF.PI; return a; }

            static float MinD(float px, float pz, IReadOnlyList<float> list)
            {
                float m = float.MaxValue;
                if (list != null) for (int k = 0; k + 1 < list.Count; k += 2) m = MathF.Min(m, Terrain.Dist(px, pz, list[k], list[k + 1]));
                return m;
            }

            bool Legal(float cx, float cz, WolfGround g, IReadOnlyList<float> hunters, float gap, IReadOnlyList<float> others, float hBefore)
            {
                if (!WolfRules.OnLand(g, cx, cz) || WolfRules.InTentRing(cx, cz, g.ring) || !FireOk(x, z, cx, cz, g)) return false;
                if (WolfRules.NearPerson(cx, cz, others)) return false;
                float h = MinD(cx, cz, hunters);
                return h >= WolfRules.PersonGap && (h >= gap - 1e-3f || h >= hBefore);
            }

            /// <summary>One frame of <paramref name="dt"/> seconds toward the aim (<paramref name="tx"/>, <paramref name="tz"/>; none: it only
            /// gives way). <paramref name="cruise"/>: its walking speed; <paramref name="gap"/>: how near a hunter it may come.</summary>
            public void Step(float dt, bool hasAim, float tx, float tz, float cruise, float gap, WolfGround g, IReadOnlyList<float> hunters,
                             IReadOnlyList<float> others, float smooth = TrailSmooth)
            {
                Moved = false; Fleeing = false;
                if (dt <= 0f) return;
                int hn = hunters == null ? 0 : hunters.Count;
                // the hunters' speeds, from their last frame
                if (lastH.Count == hn && hn > 0)
                {
                    float fastest = 0f;
                    for (int k = 0; k + 1 < hn; k += 2)
                    {
                        float vx = (hunters[k] - lastH[k]) / dt, vz = (hunters[k + 1] - lastH[k + 1]) / dt, v = MathF.Sqrt(vx * vx + vz * vz);
                        if (v > 2f) { vx = vz = 0f; } // a jump, not a walk
                        float kk = 1f - MathF.Exp(-dt / 0.25f);
                        vel[k] += (vx - vel[k]) * kk; vel[k + 1] += (vz - vel[k + 1]) * kk;
                        fastest = MathF.Max(fastest, MathF.Sqrt(vel[k] * vel[k] + vel[k + 1] * vel[k + 1]));
                    }
                    HunterSpeed += (fastest - HunterSpeed) * (1f - MathF.Exp(-dt / 0.4f));
                }
                else { vel.Clear(); for (int k = 0; k < hn; k++) vel.Add(0f); }
                lastH.Clear(); for (int k = 0; k < hn; k++) lastH.Add(hunters[k]);

                // the aim, low-passed
                if (hasAim)
                {
                    if (!aimed) { aimX = tx; aimZ = tz; aimed = true; }
                    else { float k = smooth <= 0f ? 1f : 1f - MathF.Exp(-dt / smooth); aimX += (tx - aimX) * k; aimZ += (tz - aimZ) * k; }
                }
                float sx = 0f, sz = 0f;
                if (hasAim && aimed)
                {
                    float dx = aimX - x, dz = aimZ - z, d = MathF.Sqrt(dx * dx + dz * dz);
                    if (d > 0.012f) { float s = cruise * MathF.Min(1f, d / 0.3f); sx = dx / d * s; sz = dz / d * s; }
                }
                // giving way: from where each hunter is and will be
                float comfort = gap + TrailComfort, fx = 0f, fz = 0f;
                for (int k = 0; k + 1 < hn; k += 2)
                {
                    float hx = hunters[k], hz = hunters[k + 1], vx = vel.Count > k + 1 ? vel[k] : 0f, vz = vel.Count > k + 1 ? vel[k + 1] : 0f;
                    float d0 = Terrain.Dist(x, z, hx, hz), d1 = Terrain.Dist(x, z, hx + vx * TrailLook, hz + vz * TrailLook), d = MathF.Min(d0, d1);
                    if (d >= comfort) continue;
                    float w = MathF.Min(1.5f, (comfort - d) / TrailComfort);
                    float ax = x - hx, az = z - hz, al = MathF.Sqrt(ax * ax + az * az);
                    if (al < 1e-4f) { ax = 1f; az = 0f; al = 1f; }
                    ax /= al; az /= al;
                    float v = MathF.Sqrt(vx * vx + vz * vz);
                    if (v > 0.04f && vx * ax + vz * az > 0f)
                    {   // walking at it: off their line, to the side it is already on
                        float px = -vz / v, pz = vx / v;
                        if (px * ax + pz * az < 0f) { px = -px; pz = -pz; }
                        ax += px * 0.9f; az += pz * 0.9f; al = MathF.Sqrt(ax * ax + az * az); ax /= al; az /= al;
                    }
                    fx += ax * w; fz += az * w;
                }
                if (others != null)
                    for (int k = 0; k + 1 < others.Count; k += 2)
                    {
                        float c2 = WolfRules.PersonGap + 0.2f, d = Terrain.Dist(x, z, others[k], others[k + 1]);
                        if (d >= c2) continue;
                        float ax = x - others[k], az = z - others[k + 1], al = MathF.Max(1e-4f, MathF.Sqrt(ax * ax + az * az));
                        float w = MathF.Min(1.5f, (c2 - d) / 0.2f);
                        fx += ax / al * w; fz += az / al * w;
                    }
                float fl = MathF.Sqrt(fx * fx + fz * fz);
                float wantX = sx, wantZ = sz;
                if (fl > 0.02f)
                {
                    Fleeing = true;
                    float fleeSpeed = MathF.Min(FleeMax, MathF.Max(cruise * 1.5f, HunterSpeed * 1.3f + 0.05f)), m = MathF.Min(1f, fl);
                    wantX = sx * (1f - m) + fx / fl * fleeSpeed * m; wantZ = sz * (1f - m) + fz / fl * fleeSpeed * m;
                }
                float want = MathF.Sqrt(wantX * wantX + wantZ * wantZ);
                // where it may go: the lawful heading nearest the one it wants (a step and a look 0.1 u ahead both keep the rules), so it
                // steers round the firelight, a tent or a hunter's ring before it meets it, never a kink at the edge
                float target = 0f;
                if (want > 1e-3f)
                {
                    float wh = MathF.Atan2(wantX, wantZ), len0 = MathF.Max(0.004f, want * dt), hB = MinD(x, z, hunters);
                    float best = float.NaN, bestErr = float.MaxValue, bestStepOnly = float.NaN, stepErr = float.MaxValue;
                    for (int i = 0; i < 36; i++)
                    {
                        float hh = wh + ((i + 1) / 2) * (10f * MathF.PI / 180f) * ((i & 1) == 1 ? 1f : -1f), err = MathF.Abs(Wrap(hh - wh));
                        float cx = x + MathF.Sin(hh) * len0, cz = z + MathF.Cos(hh) * len0;
                        if (!Legal(cx, cz, g, hunters, gap, others, hB)) continue;
                        if (err < stepErr) { stepErr = err; bestStepOnly = hh; }
                        float qx = x + MathF.Sin(hh) * 0.1f, qz = z + MathF.Cos(hh) * 0.1f;
                        if (err < bestErr && Legal(qx, qz, g, hunters, gap, others, hB)) { bestErr = err; best = hh; }
                    }
                    if (float.IsNaN(best)) best = bestStepOnly;
                    if (!float.IsNaN(best))
                    {
                        float diff = Wrap(best - heading), cap = TrailTurn * (Fleeing ? 2f : 1f) * MathF.PI / 180f * dt;
                        heading = Wrap(heading + Math.Clamp(diff, -cap, cap));
                        target = want * MathF.Max(Fleeing ? 0.35f : 0.1f, MathF.Cos(Math.Clamp(Wrap(best - heading), -MathF.PI / 2f, MathF.PI / 2f)));
                    }
                }
                float acc = (target > speed ? TrailAccel : TrailAccel * 2f) * (Fleeing ? 3f : 1f);
                speed = target > speed ? MathF.Min(target, speed + acc * dt) : MathF.Max(target, speed - acc * dt);
                if (speed < 1e-4f) { speed = 0f; return; }
                float len = speed * dt, cx1 = x + MathF.Sin(heading) * len, cz1 = z + MathF.Cos(heading) * len;
                if (Legal(cx1, cz1, g, hunters, gap, others, MinD(x, z, hunters))) { x = cx1; z = cz1; Moved = true; }
                else speed = 0f; // it stands and keeps turning toward the way it may go
            }
        }

        /// <summary>Pass 4 (#443): after a hit, where the trailing wolf waits for the hunters to go: on rings round the kill
        /// (<paramref name="killX"/>, <paramref name="killZ"/>) at least <paramref name="behind"/> + <see cref="AsideMargin"/> from the kill and
        /// from the way home (the kill to <paramref name="homeX"/>/<paramref name="homeZ"/>: the pole runner's run and the carry), every hunter
        /// <paramref name="behind"/> + 0.2 off, out of the firelight and the tents; the nearest such point to the wolf. False: none.</summary>
        public static bool TrailAside(WolfGround g, float killX, float killZ, float homeX, float homeZ, float wolfX, float wolfZ, float behind,
                                      IReadOnlyList<float> hunters, IReadOnlyList<float> others, out float x, out float z)
        {
            x = wolfX; z = wolfZ;
            float keep = behind + AsideMargin, best = float.MaxValue; bool found = false;
            foreach (float r in new[] { keep + 0.05f, keep + 0.35f, keep + 0.7f, keep + 1.1f })
                for (int k = 0; k < 24; k++)
                {
                    float a = k * MathF.PI / 12f, cx = killX + MathF.Cos(a) * r, cz = killZ + MathF.Sin(a) * r;
                    if (SegDist(cx, cz, killX, killZ, homeX, homeZ) < keep) continue;
                    if (!TrailOk(cx, cz, g, hunters, behind + 0.2f, others)) continue;
                    float d = Terrain.Dist(cx, cz, wolfX, wolfZ);
                    if (d < best) { best = d; x = cx; z = cz; found = true; }
                }
            return found;
        }

        /// <summary>Pass 4 (#443): the wolf's spot by the bundle, <see cref="BundleReach"/> off it: its own side first, then round the bundle
        /// in 30° steps, the first lawful one (0.3 u from everyone, out of the firelight and the tents). False: no way to it.</summary>
        public static bool BundleSpot(WolfGround g, float bx, float bz, float wolfX, float wolfZ, IReadOnlyList<float> hunters, IReadOnlyList<float> others,
                                      out float x, out float z)
        {
            float a0 = MathF.Atan2(wolfZ - bz, wolfX - bx);
            for (int k = 0; k < 12; k++)
            {
                float a = a0 + ((k + 1) / 2) * (MathF.PI / 6f) * ((k & 1) == 1 ? 1f : -1f);
                x = bx + MathF.Cos(a) * BundleReach; z = bz + MathF.Sin(a) * BundleReach;
                if (TrailOk(x, z, g, hunters, WolfRules.PersonGap, others)) return true;
            }
            x = bx; z = bz;
            return false;
        }

        /// <summary>The distance from (px, pz) to the segment (ax, az)-(bx, bz).</summary>
        public static float SegDist(float px, float pz, float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az, l2 = dx * dx + dz * dz;
            float t = l2 < 1e-8f ? 0f : Math.Clamp(((px - ax) * dx + (pz - az) * dz) / l2, 0f, 1f);
            return Terrain.Dist(px, pz, ax + dx * t, az + dz * t);
        }

        // ------------------------------------------------------------------ B23.b the ravens' kill: take it
        /// <summary>The hunters walk over in a line (this far apart), stop at <see cref="ShoutAt"/> from the wolves and shout and wave; the
        /// wolves back off <see cref="BackOff"/>, stand <see cref="StandSeconds"/>, then trot away <see cref="AwayFar"/>.</summary>
        public const float LineGap = 0.13f, ShoutAt = 0.6f, BackOff = 0.5f, StandSeconds = 1.2f, KillAway = 1.0f, ShoutSeconds = 2.2f;

        public struct KillPlan
        {
            public bool ok;
            public string why;
            /// <summary>Where each hunter stops to shout (box x, z), and the wolf's spot by the kill, its backed-off spot and where it goes.</summary>
            public float[] stopX, stopZ;
            public float wx, wz, bx, bz, ax, az;
        }

        /// <summary>The take-it plan: the hunters (starting at <paramref name="fromX"/>/<paramref name="fromZ"/>) come at the wolf by the kill
        /// (<paramref name="wolfX"/>, <paramref name="wolfZ"/>) and stop in a line across their way at <see cref="ShoutAt"/>; the wolf backs off
        /// <see cref="BackOff"/> straight away from them, then trots off toward its den. Every wolf point keeps 0.3 u from every hunter's
        /// stop and their way in (they never close the last 0.6 u), stays on the land and outside the tent ring.</summary>
        public static KillPlan TakeIt(WolfGround g, float wolfX, float wolfZ, IReadOnlyList<float> from, float denX, float denZ)
        {
            int n = from == null ? 0 : from.Count / 2;
            var p = new KillPlan { stopX = new float[n], stopZ = new float[n], wx = wolfX, wz = wolfZ };
            if (n == 0) { p.why = "no hunters"; return p; }
            float cx = 0f, cz = 0f;
            for (int i = 0; i < n; i++) { cx += from[i * 2]; cz += from[i * 2 + 1]; }
            cx /= n; cz /= n;
            float ux = wolfX - cx, uz = wolfZ - cz, ul = MathF.Sqrt(ux * ux + uz * uz);
            if (ul < 1e-4f) { ux = 0f; uz = 1f; ul = 1f; }
            ux /= ul; uz /= ul;
            float stopCx = wolfX - ux * ShoutAt, stopCz = wolfZ - uz * ShoutAt;
            for (int i = 0; i < n; i++)
            {
                float across = (i - (n - 1) * 0.5f) * LineGap;
                p.stopX[i] = stopCx - uz * across; p.stopZ[i] = stopCz + ux * across;
                // a line abreast: the outer ones step back so each keeps ShoutAt
                float d = Terrain.Dist(p.stopX[i], p.stopZ[i], wolfX, wolfZ);
                if (d < ShoutAt) { p.stopX[i] -= ux * (ShoutAt - d + 0.01f); p.stopZ[i] -= uz * (ShoutAt - d + 0.01f); }
            }
            p.bx = wolfX + ux * BackOff; p.bz = wolfZ + uz * BackOff;
            float ax = denX - p.bx, az = denZ - p.bz, al = MathF.Sqrt(ax * ax + az * az);
            if (al < 1e-4f) { ax = ux; az = uz; al = 1f; }
            // away: toward the den but never back past the hunters
            float vx = ax / al, vz = az / al;
            if (vx * ux + vz * uz < 0.2f) { vx = ux; vz = uz; }
            p.ax = p.bx + vx * KillAway; p.az = p.bz + vz * KillAway;
            for (int t = 0; t < 12 && !WolfRules.OnLand(g, p.ax, p.az); t++) { p.ax -= vx * 0.08f; p.az -= vz * 0.08f; }
            for (int t = 0; t < 6 && !WolfRules.OnLand(g, p.bx, p.bz); t++) { p.bx -= ux * 0.08f; p.bz -= uz * 0.08f; }
            var stops = new List<float>();
            for (int i = 0; i < n; i++) { stops.Add(p.stopX[i]); stops.Add(p.stopZ[i]); }
            var pts = new List<(float, float)>();
            Seg(pts, wolfX, wolfZ, p.bx, p.bz, 0.04f); Seg(pts, p.bx, p.bz, p.ax, p.az, 0.04f);
            foreach (var (x, z) in pts)
                if (!WolfRules.OnLand(g, x, z) || WolfRules.InTentRing(x, z, g.ring) || WolfRules.NearPerson(x, z, stops)) { p.why = "the wolf's way off is blocked"; return p; }
            p.ok = true;
            return p;
        }

        /// <summary>Every point on the wolf's way off in a take-it plan (tests).</summary>
        public static List<(float x, float z)> KillPoints(in KillPlan p)
        {
            var r = new List<(float, float)>();
            Seg(r, p.wx, p.wz, p.bx, p.bz, 0.04f); Seg(r, p.bx, p.bz, p.ax, p.az, 0.04f);
            return r;
        }
    }
}
