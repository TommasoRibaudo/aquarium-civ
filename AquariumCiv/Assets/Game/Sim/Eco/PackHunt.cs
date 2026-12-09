using System;
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim.Eco
{
    /// <summary>#440 (B20): what a hunting wolf is doing at a moment of the pack's hunt. <see cref="Gone"/>: the scene is over for it (back
    /// to the pack, <c>WolfView</c> draws it again).</summary>
    public enum PackAct : byte { Trot, Stand, Rush, Slow, Pant, TrotBack, HeadsDown, Lie, Gone }

    /// <summary>#440: the lagging deer of a catch: grazing, its head up at the wolves, the bolt, down behind the cover.</summary>
    public enum PreyAct : byte { Graze, Alert, Bolt, Down }

    /// <summary>One hunting wolf at one moment (box units; yaw in radians, atan2(dx, dz) like the views). <see cref="fade"/> 1 drawn,
    /// 0 gone into the trees.</summary>
    public struct PackWolfPose
    {
        public float x, z, yaw, since, fade;
        public PackAct act;
    }

    public struct PackPreyPose
    {
        public float x, z, yaw, since;
        public PreyAct act;
    }

    /// <summary>One raven: where (y above the ground), which way, flying or on the ground, its wing beat (0..1 of a flap) and a hop's lift.</summary>
    public struct RavenPose
    {
        public float x, y, z, yaw, wing;
        public bool visible, flying;
    }

    /// <summary>#440: a thing that hides what is behind it from the camera: a bush's or a tree crown's sphere (box units, absolute
    /// heights). <see cref="cell"/> is its site cell (the shake), <see cref="tree"/> a crown, else a bush.</summary>
    public struct PackCover
    {
        public float x, z, groundY, centreY, r;
        public int cell;
        public bool tree;

        /// <summary>A bush as BoxView.Eco draws it (Pieces.Bush: an ico of radius r at 0.5 r up, squashed to 0.8 r tall).</summary>
        public static PackCover Bush(float x, float groundY, float z, float r, int cell) =>
            new PackCover { x = x, z = z, groundY = groundY, centreY = groundY + 0.5f * r, r = 0.8f * r, cell = cell };

        /// <summary>A grown tree from its spot radius (0.16 s): the crown's main ico, radius 0.2 s at 0.42 s up (Pieces.Tree), a little
        /// smaller to stay on the safe side.</summary>
        public static PackCover Tree(float x, float groundY, float z, float spotR, int cell)
        {
            float s = spotR / 0.16f;
            return new PackCover { x = x, z = z, groundY = groundY, centreY = groundY + 0.42f * s, r = 0.19f * s, cell = cell, tree = true };
        }
    }

    /// <summary>
    /// #440 the line-of-sight rule of B20 ("the doe goes down there, out of sight"): a kill point is hidden when the lying deer (its middle,
    /// both ends and its top) can't be seen from the default camera's eye, every sight line passing through a bush or a tree crown. With no
    /// such spot near the sim's kill the chase plays as a miss. Pure: no Unity.
    /// </summary>
    public static class PackSight
    {
        /// <summary>The lying deer: its half length along its yaw, the heights sampled (above the ground).</summary>
        public const float HalfBody = 0.08f, LowY = 0.035f, TopY = 0.07f;

        /// <summary>Does the segment from the eye to the point pass through the cover's sphere?</summary>
        public static bool Blocks(float ex, float ey, float ez, float px, float py, float pz, in PackCover c)
        {
            float dx = px - ex, dy = py - ey, dz = pz - ez;
            float len2 = dx * dx + dy * dy + dz * dz;
            if (len2 < 1e-8f) return false;
            float s = ((c.x - ex) * dx + (c.centreY - ey) * dy + (c.z - ez) * dz) / len2;
            s = Math.Clamp(s, 0f, 1f);
            float qx = ex + dx * s - c.x, qy = ey + dy * s - c.centreY, qz = ez + dz * s - c.z;
            return qx * qx + qy * qy + qz * qz < c.r * c.r;
        }

        /// <summary>Is the point hidden from the eye by any cover (the first one that hides it in <paramref name="by"/>, else -1)?</summary>
        public static bool Hidden(float ex, float ey, float ez, float px, float py, float pz, IReadOnlyList<PackCover> covers, out int by)
        {
            by = -1;
            if (covers == null) return false;
            for (int k = 0; k < covers.Count; k++)
                if (Blocks(ex, ey, ez, px, py, pz, covers[k])) { by = k; return true; }
            return false;
        }

        /// <summary>Is a deer lying at (x, groundY, z) along <paramref name="yaw"/> hidden: its middle, both ends and its top?</summary>
        public static bool KillHidden(float ex, float ey, float ez, float x, float groundY, float z, float yaw, IReadOnlyList<PackCover> covers, out int by)
        {
            by = -1;
            float fx = MathF.Sin(yaw) * HalfBody, fz = MathF.Cos(yaw) * HalfBody;
            if (!Hidden(ex, ey, ez, x, groundY + LowY, z, covers, out by)) return false;
            if (!Hidden(ex, ey, ez, x, groundY + TopY, z, covers, out _)) return false;
            if (!Hidden(ex, ey, ez, x + fx, groundY + LowY, z + fz, covers, out _)) return false;
            return Hidden(ex, ey, ez, x - fx, groundY + LowY, z - fz, covers, out _);
        }

        static readonly float[] Stretch = { 1f, 0.8f, 1.25f, 0.6f, 1.5f, 1.8f };

        /// <summary>
        /// The kill spot nearest (<paramref name="nearX"/>, <paramref name="nearZ"/>) within <paramref name="reach"/> that a cover hides from
        /// the eye: for each cover, the ground point its crown or bush shadows from the eye (and a few points along that line), the deer lying
        /// along the sight line, kept only when <paramref name="ok"/> allows it (on the land, outside the tent ring, past the firelight) and
        /// <see cref="KillHidden"/> holds. False when no cover hides one (the chase misses). Deterministic.
        /// </summary>
        public static bool FindKillSpot(float ex, float ey, float ez, float nearX, float nearZ, float reach, IReadOnlyList<PackCover> covers,
            Func<float, float, bool> ok, out float x, out float z, out float yaw, out int cover)
        {
            x = z = yaw = 0f; cover = -1;
            if (covers == null) return false;
            float best = float.MaxValue;
            for (int k = 0; k < covers.Count; k++)
            {
                var c = covers[k];
                if (Terrain.Dist(c.x, c.z, nearX, nearZ) > reach + 0.4f) continue;
                float ty = c.groundY + LowY, denom = ey - c.centreY;
                if (denom <= 1e-3f) continue;
                float t = (ey - ty) / denom;
                float sx = ex + (c.x - ex) * t, sz = ez + (c.z - ez) * t;
                float ax = sx - c.x, az = sz - c.z, off = MathF.Sqrt(ax * ax + az * az);
                if (off < 1e-4f) { ax = c.x - ex; az = c.z - ez; off = MathF.Sqrt(ax * ax + az * az); if (off < 1e-4f) continue; ax /= off; az /= off; off = 0f; }
                else { ax /= off; az /= off; }
                float y = MathF.Atan2(ax, az); // along the sight line: the body runs away from the camera
                foreach (float f in Stretch)
                {
                    float d = MathF.Max(off * f, c.tree ? 0.06f : c.r * 0.6f);
                    float px = c.x + ax * d, pz = c.z + az * d;
                    float dn = Terrain.Dist(px, pz, nearX, nearZ);
                    if (dn > reach || dn >= best) continue;
                    if (ok != null && !ok(px, pz)) continue;
                    if (!KillHidden(ex, ey, ez, px, c.groundY, pz, y, covers, out _)) continue;
                    best = dn; x = px; z = pz; yaw = y; cover = k;
                }
            }
            return cover >= 0;
        }
    }

    /// <summary>
    /// #440 (animation-specs B20, signed off 2026-12-01): the pack's hunt as a plan the view plays, pure and deterministic so its timeline,
    /// its geometry and its rules are tested without Unity (AnimBench has no quadrupeds).
    /// <list type="number">
    /// <item><b>Approach</b>: 2-3 wolves <c>Trot</c> in a line, <see cref="Spacing"/> apart, toward the herd at the wood's edge.</item>
    /// <item><b>Antic</b>: at <see cref="AnticDist"/> from the herd the deer lift their heads; the wolves stop, heads low, <see cref="AnticSeconds"/>.</item>
    /// <item><b>The test</b>: the wolves rush <see cref="RushLen"/> at <see cref="RushSpeed"/>; the herd bolts.</item>
    /// <item><b>Miss</b> (3 in 4, the sim's dice): they slow and stop, pant <see cref="PantSeconds"/>, then trot back into the trees.</item>
    /// <item><b>Catch</b>: the lagging old doe or fawn runs for the trees and goes down behind the cover (<see cref="PackSight"/>); the wolves
    /// close in and stand round it on the far side, heads down; after <see cref="LieAfter"/> they lie down. Within
    /// <see cref="RavensAfter"/> s 2-3 ravens circle the spot (r <see cref="RavenRadius"/>, <see cref="RavenHeight"/> up, a circle in
    /// <see cref="RavenCircle"/> s), then land and hop round it.</item>
    /// </list>
    /// Every wolf point of the plan is on the land, outside the tent ring and past the firelight's edge (<see cref="KeepsRules"/>); a plan
    /// that can't keep them in any approach direction is not made (no scene).
    /// </summary>
    public sealed class PackHuntPlan
    {
        // ---------------------------------------------------------------- the numbers (B20; [est] until the owner's clip)
        public const float TrotSpeed = 0.2f, Spacing = 0.12f, ApproachLen = 1.0f, AnticDist = 1.2f, AnticSeconds = 1.0f;
        public const float RushLen = 0.6f, RushSpeed = 1.6f, SlowLen = 0.25f, PantSeconds = 2.0f, BackSeconds = 4.0f, FadeSeconds = 0.6f;
        /// <summary>The lagging deer starts its bolt this long after the herd's; the wolves settle round the kill in <see cref="SettleSeconds"/>.</summary>
        public const float PreyLag = 0.15f, SettleSeconds = 0.8f, RingR = 0.13f;
        public const float LieAfter = 20f, LieHold = 40f;
        public const float RavensAfter = 3f, RavenArrive = 1.5f, RavenCircle = 4f, RavenCircles = 2f, RavenLand = 1.0f;
        public const float RavenRadius = 0.2f, RavenHeight = 0.35f, RavenHopEvery = 1.3f, RavenHop = 0.25f, RavenHopLift = 0.03f;
        /// <summary>People this near the chase or the kill turn to it (B20 "People").</summary>
        public const float PeopleReach = 2.5f;
        /// <summary>How far from the sim's kill cell the hidden spot may be.</summary>
        public const float KillReach = 0.6f;

        public bool catches;
        public int wolves;
        public float herdX, herdZ, dirX, dirZ;
        public float killX, killZ, killYaw;
        public int seed;
        /// <summary>Times (seconds from the plan's start): the antic, the rush, its end, the deer down (catch), the pant (miss), the end.</summary>
        public float tAntic, tRush, tRushEnd, tDown, tSlowEnd, tPantEnd, tBackEnd, tEnd, tRavens;
        public float preyX, preyZ, preySpeed;

        readonly List<float> px = new(), pz = new(), cum = new();
        float total, sSlowEnd;

        public float StartX => px[0];
        public float StartZ => pz[0];

        /// <summary>When people turn to the chase, and until when; when the hunter points at the ravens (catch only; -1 none).</summary>
        public float TurnFrom => tAntic;
        public float TurnUntil => catches ? tDown + 6f : tPantEnd;
        public float PointFrom => catches ? tRavens + 1.5f : -1f;
        public float PointUntil => catches ? tRavens + 5.5f : -1f;
        /// <summary>The middle of the chase (where the people look).</summary>
        public float LookX => catches ? killX : herdX + dirX * 0.6f;
        public float LookZ => catches ? killZ : herdZ + dirZ * 0.6f;

        /// <summary>
        /// The plan for a hunt at the herd (<paramref name="hx"/>, <paramref name="hz"/>): a catch when <paramref name="catchWanted"/> and
        /// a hidden kill spot was found (<paramref name="hasKill"/>), else a miss. The wolves come from the far side of the herd from the
        /// kill (a catch drives it toward the trees) or from the den (a miss), turned a little either way until every wolf point keeps the
        /// rules on <paramref name="g"/> (and keeps 0.4 u from <paramref name="people"/> as they stand now, x, z pairs). Null when no
        /// direction does (<paramref name="why"/> says).
        /// </summary>
        public static PackHuntPlan Make(float hx, float hz, float denX, float denZ, bool catchWanted, bool hasKill, float kx, float kz, float kYaw,
            int wolfCount, WolfGround g, int seed, out string why, IReadOnlyList<float> people = null)
        {
            why = null;
            if (wolfCount < 2) { why = "fewer than two wolves"; return null; }
            bool catches = catchWanted && hasKill;
            // from the den's side, along the wood's edge; a catch also drives the herd toward the cover (the wolves come from between the
            // den's side and the far side from the kill)
            Unit(denX - hx, denZ - hz, 1f, 0f, out float ax, out float az);
            float bx = ax, bz = az;
            if (catches)
            {
                Unit(hx - kx, hz - kz, ax, az, out float cx, out float cz);
                float sx = ax + cx, sz = az + cz;
                if (sx * sx + sz * sz < 0.09f) { sx = -cz; sz = cx; if (sx * ax + sz * az < 0f) { sx = -sx; sz = -sz; } } // the den behind the kill: come in from the side
                Unit(sx, sz, ax, az, out bx, out bz);
            }
            foreach (float a in Turns)
            {
                float c = MathF.Cos(a), s = MathF.Sin(a);
                var p = new PackHuntPlan
                {
                    catches = catches, wolves = Math.Min(3, wolfCount), herdX = hx, herdZ = hz,
                    dirX = bx * c - bz * s, dirZ = bx * s + bz * c, killX = kx, killZ = kz, killYaw = kYaw, seed = seed,
                };
                p.Build();
                if (p.KeepsRules(g, out why, people)) return p;
            }
            why = "no approach keeps the wolves outside the tent ring and past the firelight (" + why + ")";
            return null;
        }

        static readonly float[] Turns = { 0f, 0.5f, -0.5f, 1.0f, -1.0f, 1.5f, -1.5f, 2.2f, -2.2f, MathF.PI };

        void Add(float x, float z)
        {
            if (px.Count > 0) cum.Add(cum[cum.Count - 1] + Terrain.Dist(px[px.Count - 1], pz[pz.Count - 1], x, z)); else cum.Add(0f);
            px.Add(x); pz.Add(z);
        }

        void Build()
        {
            px.Clear(); pz.Clear(); cum.Clear();
            Add(herdX + dirX * (AnticDist + ApproachLen), herdZ + dirZ * (AnticDist + ApproachLen)); // S: in the trees' edge
            Add(herdX + dirX * AnticDist, herdZ + dirZ * AnticDist);                                   // A: the antic
            Add(herdX + dirX * (AnticDist - RushLen), herdZ + dirZ * (AnticDist - RushLen));           // R: the rush's end
            tAntic = ApproachLen / TrotSpeed;
            tRush = tAntic + AnticSeconds;
            tRushEnd = tRush + RushLen / RushSpeed;
            if (catches)
            {
                float ax = MathF.Sin(killYaw), az = MathF.Cos(killYaw); // away from the camera: the wolves stand beyond the carcass
                Add(killX + ax * RingR, killZ + az * RingR);
                total = cum[cum.Count - 1];
                tDown = tRushEnd + (total - cum[2]) / RushSpeed;
                preyX = herdX + dirX * 0.12f; preyZ = herdZ + dirZ * 0.12f; // the rear of the herd, nearest the wolves
                float run = Terrain.Dist(preyX, preyZ, killX, killZ);
                preySpeed = run / MathF.Max(0.2f, tDown - tRush - PreyLag);
                tRavens = tDown + RavensAfter;
                tSlowEnd = tPantEnd = tBackEnd = tDown;
                tEnd = tDown + LieAfter + LieHold + FadeSeconds;
            }
            else
            {
                Add(herdX + dirX * (AnticDist - RushLen - SlowLen), herdZ + dirZ * (AnticDist - RushLen - SlowLen));
                total = cum[cum.Count - 1];
                tSlowEnd = tRushEnd + 2f * SlowLen / RushSpeed; // an ease out from the rush's speed to a stop
                tPantEnd = tSlowEnd + PantSeconds;
                tBackEnd = tPantEnd + BackSeconds;
                tEnd = tBackEnd + FadeSeconds;
                tDown = tRavens = -1f;
                sSlowEnd = total;
            }
        }

        /// <summary>The leader's distance along the path at <paramref name="t"/>.</summary>
        public float LeadS(float t)
        {
            if (t <= tAntic) return TrotSpeed * MathF.Max(0f, t);
            if (t <= tRush) return ApproachLen;
            if (t <= tRushEnd) return ApproachLen + RushSpeed * (t - tRush);
            float s3 = ApproachLen + RushLen;
            if (catches) return MathF.Min(total, s3 + RushSpeed * (t - tRushEnd));
            if (t <= tSlowEnd) { float u = (t - tRushEnd) / (tSlowEnd - tRushEnd); return s3 + SlowLen * (1f - (1f - u) * (1f - u)); }
            if (t <= tPantEnd) return sSlowEnd;
            return sSlowEnd - TrotSpeed * MathF.Min(t - tPantEnd, BackSeconds);
        }

        /// <summary>A point of the path at distance <paramref name="s"/> (before its start: on out past it, deeper in the trees) and its
        /// forward heading.</summary>
        public void At(float s, out float x, out float z, out float yaw)
        {
            if (s <= 0f)
            {
                float fx = px[1] - px[0], fz = pz[1] - pz[0], l = MathF.Max(1e-5f, MathF.Sqrt(fx * fx + fz * fz));
                x = px[0] - fx / l * s; z = pz[0] - fz / l * s; yaw = MathF.Atan2(fx, fz);
                return;
            }
            for (int k = 1; k < px.Count; k++)
            {
                if (s > cum[k] && k < px.Count - 1) continue;
                float seg = MathF.Max(1e-5f, cum[k] - cum[k - 1]), u = Math.Clamp((s - cum[k - 1]) / seg, 0f, 1f);
                x = px[k - 1] + (px[k] - px[k - 1]) * u; z = pz[k - 1] + (pz[k] - pz[k - 1]) * u;
                yaw = MathF.Atan2(px[k] - px[k - 1], pz[k] - pz[k - 1]);
                return;
            }
            x = px[px.Count - 1]; z = pz[pz.Count - 1]; yaw = 0f;
        }

        /// <summary>Where wolf <paramref name="i"/> stands round the kill (the leader beyond it, the others to either side, all on its far
        /// side from the camera).</summary>
        public void RingSpot(int i, out float x, out float z)
        {
            float a = killYaw + (i == 0 ? 0f : i == 1 ? 0.95f : -0.95f);
            x = killX + MathF.Sin(a) * RingR; z = killZ + MathF.Cos(a) * RingR;
        }

        /// <summary>Wolf <paramref name="i"/> (0 the leader) at <paramref name="t"/> seconds into the plan.</summary>
        public PackWolfPose Wolf(int i, float t)
        {
            var p = new PackWolfPose { fade = 1f };
            float si = LeadS(t) - Spacing * i;
            At(si, out p.x, out p.z, out p.yaw);
            float faceHerd = MathF.Atan2(-dirX, -dirZ);
            if (t < tAntic) { p.act = PackAct.Trot; p.since = t; }
            else if (t < tRush) { p.act = PackAct.Stand; p.since = t - tAntic; p.yaw = faceHerd; }
            else if (t < tRushEnd || (catches && t < tDown)) { p.act = PackAct.Rush; p.since = t - tRush; }
            else if (catches)
            {
                float u = t - tDown;
                RingSpot(i, out float rx, out float rz);
                At(total - Spacing * i, out float fx, out float fz, out _);
                float k = Smooth(u / SettleSeconds);
                p.x = fx + (rx - fx) * k; p.z = fz + (rz - fz) * k;
                p.yaw = MathF.Atan2(killX - rx, killZ - rz);
                if (u < LieAfter) { p.act = PackAct.HeadsDown; p.since = u; }
                else if (u < LieAfter + LieHold) { p.act = PackAct.Lie; p.since = u - LieAfter; }
                else { p.act = PackAct.Lie; p.since = u - LieAfter; p.fade = 1f - Math.Clamp((u - LieAfter - LieHold) / FadeSeconds, 0f, 1f); if (p.fade <= 0f) p.act = PackAct.Gone; }
            }
            else if (t < tSlowEnd) { p.act = PackAct.Slow; p.since = t - tRushEnd; }
            else if (t < tPantEnd) { p.act = PackAct.Pant; p.since = t - tSlowEnd; p.yaw = faceHerd; }
            else
            {
                p.act = PackAct.TrotBack; p.since = t - tPantEnd; p.yaw = MathF.Atan2(dirX, dirZ);
                if (t > tBackEnd) { p.fade = 1f - Math.Clamp((t - tBackEnd) / FadeSeconds, 0f, 1f); if (p.fade <= 0f) p.act = PackAct.Gone; }
            }
            return p;
        }

        /// <summary>The lagging deer of a catch (false on a miss: the herd is the deer view's).</summary>
        public bool Prey(float t, out PackPreyPose p)
        {
            p = default;
            if (!catches) return false;
            float awayYaw = MathF.Atan2(-dirX, -dirZ);
            if (t < tAntic) { p.x = preyX; p.z = preyZ; p.yaw = awayYaw + 0.9f; p.act = PreyAct.Graze; p.since = t; return true; }
            float t0 = tRush + PreyLag;
            if (t < t0) { p.x = preyX; p.z = preyZ; p.yaw = awayYaw + 0.9f; p.act = PreyAct.Alert; p.since = t - tAntic; return true; }
            float dx = killX - preyX, dz = killZ - preyZ, run = MathF.Sqrt(dx * dx + dz * dz);
            if (t < tDown)
            {
                float d = MathF.Min(run, preySpeed * (t - t0)), u = run > 1e-5f ? d / run : 1f;
                p.x = preyX + dx * u; p.z = preyZ + dz * u; p.yaw = MathF.Atan2(dx, dz); p.act = PreyAct.Bolt; p.since = t - t0;
                return true;
            }
            p.x = killX; p.z = killZ; p.yaw = killYaw; p.act = PreyAct.Down; p.since = t - tDown;
            return true;
        }

        /// <summary>
        /// Raven <paramref name="i"/> of <paramref name="n"/>, <paramref name="u"/> seconds after the ravens come (a catch's
        /// <see cref="tRavens"/>; the view keeps them while the sim's kill is open): a glide in, <see cref="RavenCircles"/> circles over the
        /// spot, the landing, then hops round it for good. Pure.
        /// </summary>
        public static RavenPose Raven(int i, int n, float u, float kx, float kz, int seed)
        {
            var r = new RavenPose();
            if (u < 0f || n <= 0) return r;
            r.visible = true;
            float ph0 = MathF.PI * 2f * i / n + 0.4f * Hash(seed, i, 1);
            float circleEnd = RavenArrive + RavenCircles * RavenCircle, landEnd = circleEnd + RavenLand;
            float Theta(float v) => ph0 + MathF.PI * 2f * (v - RavenArrive) / RavenCircle;
            if (u < circleEnd)
            {
                float th = Theta(MathF.Max(u, RavenArrive));
                float cx = kx + MathF.Cos(th) * RavenRadius, cz = kz + MathF.Sin(th) * RavenRadius, cy = RavenHeight + 0.02f * MathF.Sin(u * 1.7f + i);
                r.flying = true; r.wing = Frac(u * (u < RavenArrive ? 2.5f : 1.6f) + 0.3f * i);
                if (u < RavenArrive)
                {   // the glide in from high over the wood
                    float ea = ph0 + 0.6f, ex = kx + MathF.Cos(ea) * 1.0f, ez = kz + MathF.Sin(ea) * 1.0f, ey = 0.9f;
                    float k = Smooth(u / RavenArrive);
                    r.x = ex + (cx - ex) * k; r.z = ez + (cz - ez) * k; r.y = ey + (cy - ey) * k;
                    r.yaw = MathF.Atan2(cx - ex, cz - ez);
                }
                else { r.x = cx; r.z = cz; r.y = cy; r.yaw = MathF.Atan2(-MathF.Sin(th), MathF.Cos(th)); }
                return r;
            }
            Spot(i, 0, kx, kz, seed, ph0, out float g0x, out float g0z);
            if (u < landEnd)
            {
                float th = Theta(circleEnd);
                float cx = kx + MathF.Cos(th) * RavenRadius, cz = kz + MathF.Sin(th) * RavenRadius;
                float k = Smooth((u - circleEnd) / RavenLand);
                r.x = cx + (g0x - cx) * k; r.z = cz + (g0z - cz) * k; r.y = RavenHeight * (1f - k);
                r.yaw = MathF.Atan2(g0x - cx, g0z - cz); r.flying = k < 0.95f; r.wing = Frac(u * 2.2f);
                return r;
            }
            float every = RavenHopEvery + 0.4f * Hash(seed, i, 2);
            float v = u - landEnd;
            int h = (int)MathF.Floor(v / every) + 1;
            float w = v - (h - 1) * every;
            Spot(i, h - 1, kx, kz, seed, ph0, out float ax, out float az);
            Spot(i, h, kx, kz, seed, ph0, out float bx, out float bz);
            if (w < RavenHop)
            {
                float k = w / RavenHop;
                r.x = ax + (bx - ax) * k; r.z = az + (bz - az) * k; r.y = RavenHopLift * MathF.Sin(k * MathF.PI);
                r.yaw = MathF.Atan2(bx - ax, bz - az); r.wing = 0.25f * MathF.Sin(k * MathF.PI); // a half-open flick of the wings
            }
            else { r.x = bx; r.z = bz; r.y = 0f; r.yaw = MathF.Atan2(kx - bx, kz - bz) + 0.6f * (Hash(seed, i * 31 + h, 3) - 0.5f); }
            return r;
        }

        /// <summary>The <paramref name="h"/>-th ground spot of a raven: on a ring round the kill (round the lying wolves), stepping on.</summary>
        static void Spot(int i, int h, float kx, float kz, int seed, float ph0, out float x, out float z)
        {
            float a = ph0 + h * (i % 2 == 0 ? 0.55f : -0.55f) + 0.3f * (Hash(seed, i * 977 + h, 4) - 0.5f);
            float rr = 0.2f + 0.08f * Hash(seed, i * 977 + h, 5);
            x = kx + MathF.Cos(a) * rr; z = kz + MathF.Sin(a) * rr;
        }

        /// <summary>
        /// The tent-ring rule (placed-life rules, B20): every wolf point of the plan, sampled every 0.05 s, is on the land, outside the tent
        /// ring and at least the firelight's edge from the fire. False with the first break in <paramref name="why"/>.
        /// </summary>
        public bool KeepsRules(WolfGround g, out string why, IReadOnlyList<float> people = null)
        {
            why = null;
            for (float t = 0f; t <= tEnd; t += 0.05f)
                for (int i = 0; i < wolves; i++)
                {
                    var w = Wolf(i, t);
                    if (w.act == PackAct.Gone) continue;
                    if (!WolfRules.OnLand(w.x, w.z)) { why = $"wolf {i} off the land at {t:0.00} s"; return false; }
                    if (g != null && g.Wet(w.x, w.z)) { why = $"wolf {i} in the water at {t:0.00} s"; return false; } // tester p9: round the pond
                    if (g != null && WolfRules.InTentRing(w.x, w.z, g.ring)) { why = $"wolf {i} inside the tent ring at {t:0.00} s"; return false; }
                    if (g != null && Terrain.Dist(w.x, w.z, g.fireX, g.fireZ) < WolfRules.FirelightEdge - 1e-4f) { why = $"wolf {i} inside the firelight at {t:0.00} s"; return false; }
                    if (WolfRules.NearPerson(w.x, w.z, people, WolfRules.PersonGap + 0.1f)) { why = $"wolf {i} near a person at {t:0.00} s"; return false; }
                }
            return true;
        }

        static void Unit(float x, float z, float fx, float fz, out float ux, out float uz)
        {
            float l = MathF.Sqrt(x * x + z * z);
            if (l < 1e-3f) { ux = fx; uz = fz; return; }
            ux = x / l; uz = z / l;
        }

        static float Smooth(float u) { u = Math.Clamp(u, 0f, 1f); return u * u * (3f - 2f * u); }
        static float Frac(float v) => v - MathF.Floor(v);
        static float Hash(int seed, int a, int b) => RabbitHerd.F((uint)seed, (uint)a, (uint)(4400 + b));
    }
}
