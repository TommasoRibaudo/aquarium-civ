using System;
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim.Eco
{
    /// <summary>
    /// #441 (animation-specs B21): the howl answered, the eyes at the firelight's edge, the Keeper's knock on the wolves, the white wolf.
    /// The pure side: the numbers of each beat, who and when by hashes (no dice), and every wolf point the scenes draw, each one checked
    /// by <see cref="WolfRules"/> (never inside the tent ring, never within 0.3 u of a person, never nearer the fire than its light's edge).
    /// Every number is [est] until AnimBench and the AnimLab clip.
    /// </summary>
    public static class WolfNight
    {
        // ------------------------------------------------------------------ B21.a the howl at dusk
        /// <summary>The chatter bubbles at the fire go off this long when the pack howls; the people stay turned to the wood this long.</summary>
        public const float HushSeconds = 4f, ListenSeconds = 5f;
        /// <summary>The others join the first howl 0.4-1.0 s apart.</summary>
        public const float JoinMin = 0.4f, JoinMax = 1.0f;
        /// <summary>One evening in three a kid howls back.</summary>
        public const int KidEvery = 3;
        /// <summary>The kid's beat, seconds from the pack's first howl: it stands up (0.4 s) once the howl has carried a moment
        /// (<see cref="KidFrom"/>), cups the hands (0.3 s), howls back (head up, 2 s); a grown-up pulls it down by the arm (0.5 s); 1 s later the
        /// wolves answer (a short sit-howl, <see cref="AnswerSeconds"/>) and the kid grins.</summary>
        public const float KidFrom = 1.2f, KidStand = 0.4f, KidCup = 0.3f, KidHowl = 2.0f, PullDown = 0.5f, AnswerAfter = 1.0f, AnswerSeconds = 2.2f, GrinSeconds = 1.6f;
        public const float KidHowlAt = KidFrom + KidStand + KidCup;
        public const float PullAt = KidHowlAt + KidHowl;
        public const float AnswerAt = PullAt + PullDown + AnswerAfter;
        public const float GrinAt = AnswerAt + 0.3f;
        public const float KidEnd = GrinAt + GrinSeconds;
        /// <summary>A sitter turns only the head toward the wood (a peg doll: the body's yaw, at most this far); a stander turns all the way.</summary>
        public const float SitTurnMax = 50f;

        /// <summary>Does a kid howl back this evening (view day <paramref name="day"/>)? One evening in <see cref="KidEvery"/>, by a hash.</summary>
        public static bool KidEvening(int seed, long day) => RabbitHerd.H((uint)seed, (uint)(day & 0x7fffffff), 441) % KidEvery == 0;

        /// <summary>When wolf <paramref name="id"/> joins the first howl (seconds after it): the first howler at once, the others 0.4-1.0 s
        /// after the one before (by a hash).</summary>
        public static float JoinDelay(int seed, int id)
        {
            float t = 0f;
            for (int k = 1; k <= Math.Max(0, id); k++) t += JoinMin + (JoinMax - JoinMin) * RabbitHerd.F((uint)seed, (uint)k, 442);
            return t;
        }

        // ------------------------------------------------------------------ B21.b the eyes and the stick on the fire
        /// <summary>The stick's arc (P0 Log arc): height 0.1 u, 0.4 s; the thrower's wind-up before the release; the fire's flare.</summary>
        public const float StickH = 0.1f, StickT = 0.4f, StickWind = 0.35f, FlareScale = 1.3f;
        /// <summary>The eyes blink out, the wolf backs off 0.3 u (in this long), then goes into the trees.</summary>
        public const float BlinkSeconds = 0.15f, BackOff = 0.3f, BackSeconds = 1.0f, GoSeconds = 0.6f;
        /// <summary>The eyes show this long before someone feeds the fire (the natural night) [est].</summary>
        public const float EyesSeenFor = 2.5f;

        /// <summary>polish-p9 Pass 2 (#441): the thrower walks up to the fire and throws from this far off its middle (a short toss seen next
        /// to the fire; the clip's thrower stood 1.01 u off by a tent under the front glass rim and the stick flew in from off screen). Anyone
        /// still and grown within <see cref="ThrowReach"/> may be the one; one in view (<see cref="InView"/>) before one under the rim.</summary>
        public const float ThrowStand = 0.35f, ThrowReach = 2.5f;
        /// <summary>A person this near the front glass (the camera's side, z = <see cref="Terrain.ZMin"/>) or a side pane stands under the
        /// glass rim at the game's camera [est].</summary>
        public const float RimFront = 0.55f, RimSide = 0.35f;

        /// <summary>Is a person at (x, z) in view at the game camera (not under the front or a side pane's rim)?</summary>
        public static bool InView(float x, float z) => z >= Terrain.ZMin + RimFront && MathF.Abs(x) <= Terrain.HX - RimSide;

        /// <summary>The thrower among the candidates (x, z pairs): the nearest the fire within <see cref="ThrowReach"/> that is in view, else the
        /// nearest within reach at all. −1: nobody.</summary>
        public static int PickThrower(float fireX, float fireZ, IReadOnlyList<float> who)
        {
            int best = -1; float bd = float.MaxValue; bool bestSeen = false;
            for (int k = 0; k + 1 < who.Count; k += 2)
            {
                float d = Terrain.Dist(who[k], who[k + 1], fireX, fireZ);
                if (d > ThrowReach) continue;
                bool seen = InView(who[k], who[k + 1]);
                if (best < 0 || seen && !bestSeen || seen == bestSeen && d < bd) { best = k / 2; bd = d; bestSeen = seen; }
            }
            return best;
        }

        /// <summary>Where the thrower stands to throw: <see cref="ThrowStand"/> from the fire, on the side they come from (the nearest of 12
        /// spots round it), in view, and a body's width (0.15 u) from everyone else (x, z pairs). Falls back to their own side's spot.</summary>
        public static void ThrowSpot(float fireX, float fireZ, float fromX, float fromZ, IReadOnlyList<float> others, out float x, out float z)
        {
            float a0 = MathF.Atan2(fromZ - fireZ, fromX - fireX);
            x = fireX + MathF.Cos(a0) * ThrowStand; z = fireZ + MathF.Sin(a0) * ThrowStand;
            for (int i = 0; i < 12; i++)
            {
                float a = a0 + (i % 2 == 0 ? 1 : -1) * ((i + 1) / 2) * (MathF.PI / 6f);
                float cx = fireX + MathF.Cos(a) * ThrowStand, cz = fireZ + MathF.Sin(a) * ThrowStand;
                if (!InView(cx, cz) || WolfRules.NearPerson(cx, cz, others, 0.15f)) continue;
                x = cx; z = cz; return;
            }
        }
        /// <summary>P0: the eye dots, 0.012 u apart; how far ahead of the wolf's middle and how high the head carries them (an adult wolf, P0's
        /// 0.16 u body and 0.10 u shoulder) [est].</summary>
        public const float EyeGap = 0.012f, EyeAhead = 0.115f, EyeUp = 0.105f;

        /// <summary>The eye dots of a wolf standing at (x, z) facing <paramref name="yawRad"/> (atan2(dx, dz), the view's heading): the left and
        /// the right dot, box x, z.</summary>
        public static void EyePoints(float x, float z, float yawRad, out float lx, out float lz, out float rx, out float rz)
        {
            float fx = MathF.Sin(yawRad), fz = MathF.Cos(yawRad); // forward
            float sx = fz, sz = -fx;                               // the wolf's right
            float hx = x + fx * EyeAhead, hz = z + fz * EyeAhead, g = EyeGap * 0.5f;
            lx = hx - sx * g; lz = hz - sz * g; rx = hx + sx * g; rz = hz + sz * g;
        }

        /// <summary>Where a watching wolf backs off to: <see cref="BackOff"/> farther from the fire along the fire-to-wolf ray. False when that
        /// point breaks a rule (it then goes from where it stands).</summary>
        public static bool BackOffSpot(WolfGround g, float x, float z, IReadOnlyList<float> people, out float bx, out float bz)
        {
            float dx = x - g.fireX, dz = z - g.fireZ, len = MathF.Sqrt(dx * dx + dz * dz);
            if (len < 1e-4f) { dx = 0f; dz = 1f; len = 1f; }
            bx = x + dx / len * BackOff; bz = z + dz / len * BackOff;
            if (WolfRules.Allowed(bx, bz, g, people, WolfRules.FirelightEdge)) return true;
            bx = x; bz = z;
            return false;
        }

        // ------------------------------------------------------------------ B21.c the knock
        /// <summary>The knock reaches wolves within 2 u of the tap; they look toward the glass 0.3 s, then melt into the trees in 1.2 s, and
        /// stay there a while before they are back at their spots.</summary>
        public const float KnockReach = 2f, AlertSeconds = 0.3f, BoltSeconds = 1.2f, GoneSeconds = 20f;
        /// <summary>How far the bolt carries before the trees take it (it fades out over its last 0.4 s) [est].</summary>
        public const float BoltDistance = 0.9f;

        public static bool KnockReaches(float tapX, float tapZ, float wx, float wz) => Terrain.Dist(tapX, tapZ, wx, wz) <= KnockReach;

        /// <summary>clipfix5 (#441, live: three takes showed the knocked wolves inside the den's trees, their look and bolt unreadable): a knocked
        /// wolf under the trees first trots out to a clear spot at this pace (u/s), no crown within <see cref="KnockClearPad"/>, the wolves
        /// <see cref="KnockApart"/> apart.</summary>
        public const float KnockStepSpeed = 0.3f, KnockClearPad = 0.15f, KnockApart = 0.17f;

        /// <summary>clipfix5 (#441): where a knocked wolf stands to look and bolt. Where it stands already when that is clear (lawful, out from under
        /// every crown by <see cref="KnockClearPad"/>, and its bolt lawful all the way, the first half in the open); else the nearest such spot
        /// outside the tree line at the firelight's edge, facing the camp: on rays from the fire toward the wolf (turned up to 80 deg either
        /// side), <see cref="WolfRules.FirelightEdge"/> + 0.15 to + 1.2 u out, <see cref="KnockApart"/> from the spots already
        /// <paramref name="taken"/> (x, z pairs). <paramref name="under"/>(x, z, pad): under a tree's crown. False: no clear spot (it looks
        /// and bolts from where it is).</summary>
        public static bool KnockStand(WolfGround g, float wx, float wz, float denX, float denZ, float glassX, float glassZ, IReadOnlyList<float> people,
                                      Func<float, float, float, bool> under, IReadOnlyList<float> taken, out float x, out float z)
        {
            x = wx; z = wz;
            bool Free(float qx, float qz)
            {
                if (taken == null) return true;
                for (int k = 0; k + 1 < taken.Count; k += 2) if (Terrain.Dist(qx, qz, taken[k], taken[k + 1]) < KnockApart - 1e-4f) return false;
                return true;
            }
            if (Free(wx, wz) && KnockClear(g, wx, wz, denX, denZ, glassX, glassZ, people, under)) return true;
            float bx = wx - g.fireX, bz = wz - g.fireZ, bl = MathF.Sqrt(bx * bx + bz * bz);
            if (bl < 1e-4f) { bx = denX - g.fireX; bz = denZ - g.fireZ; bl = MathF.Sqrt(bx * bx + bz * bz); }
            if (bl < 1e-4f) { bx = 0f; bz = 1f; bl = 1f; }
            bx /= bl; bz /= bl;
            float best = float.MaxValue; bool found = false;
            for (int t = -4; t <= 4; t++)
            {
                float a = t * 20f * MathF.PI / 180f, c = MathF.Cos(a), sn = MathF.Sin(a);
                float dx = bx * c - bz * sn, dz = bx * sn + bz * c;
                for (float d = WolfRules.FirelightEdge + 0.15f; d <= WolfRules.FirelightEdge + 1.2f + 1e-4f; d += 0.05f)
                {
                    float qx = g.fireX + dx * d, qz = g.fireZ + dz * d, dist = Terrain.Dist(qx, qz, wx, wz);
                    if (dist >= best || !Free(qx, qz) || !KnockClear(g, qx, qz, denX, denZ, glassX, glassZ, people, under)) continue;
                    best = dist; x = qx; z = qz; found = true;
                }
            }
            if (!found) { x = wx; z = wz; }
            return found;
        }

        /// <summary>clipfix5 (#441): a knocked wolf can be read here: lawful, no crown within <see cref="KnockClearPad"/>, and its bolt lawful at every
        /// point, the first half out from under the crowns.</summary>
        public static bool KnockClear(WolfGround g, float x, float z, float denX, float denZ, float glassX, float glassZ, IReadOnlyList<float> people,
                                      Func<float, float, float, bool> under)
        {
            if (!WolfRules.Allowed(x, z, g, people, WolfRules.FirelightEdge) || (under != null && under(x, z, KnockClearPad))) return false;
            if (!BoltSpot(g, x, z, glassX, glassZ, denX, denZ, people, out float bx, out float bz)) return false;
            for (int k = 1; k <= 10; k++)
            {
                float f = k / 10f, px = x + (bx - x) * f, pz = z + (bz - z) * f;
                if (!WolfRules.Allowed(px, pz, g, people, WolfRules.FirelightEdge)) return false;
                if (f <= 0.5f && under != null && under(px, pz, 0f)) return false;
            }
            return true;
        }

        /// <summary>Where a knocked wolf bolts to: away from the glass (<paramref name="glassX"/>, <paramref name="glassZ"/>: the knocked side,
        /// box x, z), bent toward the den, <see cref="BoltDistance"/> out, kept by <see cref="WolfRules.Keep"/> (the den the anchor). False when
        /// no safe point (it goes from where it stands).</summary>
        public static bool BoltSpot(WolfGround g, float wx, float wz, float glassX, float glassZ, float denX, float denZ, IReadOnlyList<float> people, out float bx, out float bz)
        {
            float ax = wx - glassX, az = wz - glassZ, al = MathF.Sqrt(ax * ax + az * az);
            float dx = denX - wx, dz = denZ - wz, dl = MathF.Sqrt(dx * dx + dz * dz);
            float vx = (al > 1e-4f ? ax / al : 0f) + (dl > 1e-4f ? dx / dl : 0f), vz = (al > 1e-4f ? az / al : 0f) + (dl > 1e-4f ? dz / dl : 0f);
            float vl = MathF.Sqrt(vx * vx + vz * vz);
            if (vl < 1e-4f) { vx = dl > 1e-4f ? dx / dl : 0f; vz = dl > 1e-4f ? dz / dl : 1f; vl = 1f; }
            bx = wx + vx / vl * BoltDistance; bz = wz + vz / vl * BoltDistance;
            if (WolfRules.Keep(ref bx, ref bz, denX, denZ, g, people, WolfRules.FirelightEdge)) return true;
            bx = wx; bz = wz;
            return false;
        }

        // ------------------------------------------------------------------ B21.d the white wolf
        /// <summary>The white wolf's scene: its sit-howl (5 s), the pack joins below after <see cref="PackJoin"/>, the kid lifted onto a
        /// grown-up's back (0.6 s, <see cref="LiftAfter"/> into the howl), then it turns and is gone (<see cref="LeaveSeconds"/>); the people
        /// stand on, still, a moment more (the end beat: nobody speaks).</summary>
        public const float WhiteHowl = 5f, PackJoin = 0.8f, LiftAfter = 1.0f, LiftSeconds = 0.6f, LeaveAfter = 0.5f, LeaveSeconds = 1.6f, StillAfter = 2.0f;
        /// <summary>It stands this long on the high ground before it howls when the people are already out (the gathering's least).</summary>
        public const float StandFirst = 2.0f;
        /// <summary>The scene plays at dusk only (view hours); it waits for the evening otherwise.</summary>
        public const float WhiteFrom = 17f, WhiteTo = 20f;
        /// <summary>How far from the den the high ground is looked for.</summary>
        public const float RidgeReach = 1.6f;

        public static bool AtDusk(float hour) => hour >= WhiteFrom && hour < WhiteTo;

        /// <summary>The highest ground at the wood's edge near the den (B21.d): a dry cell that is no tree, beside a tree, within
        /// <see cref="RidgeReach"/> of the den, on the land, outside the tent ring and past the firelight's edge (+0.3 u). The highest wins
        /// (heights: the site map's, null all level: the nearest the den). False with no den or no such cell.</summary>
        public static bool WhiteWolfSpot(byte[] cover, float[] height, WolfGround g, int denCell, out float x, out float z)
        {
            x = z = 0f;
            if (cover == null || g == null || denCell < 0 || denCell >= cover.Length) return false;
            float denX = SiteMap.CXc(denCell), denZ = SiteMap.CZc(denCell);
            var nb = new int[8];
            int best = -1; float bestH = float.MinValue, bestD = float.MaxValue;
            for (int c = 0; c < cover.Length; c++)
            {
                var cv = (EcoCover)cover[c];
                if (cv == EcoCover.Water || cv == EcoCover.Tree) continue;
                float cx = SiteMap.CXc(c), cz = SiteMap.CZc(c);
                float dd = Terrain.Dist(cx, cz, denX, denZ);
                if (dd > RidgeReach) continue;
                if (!WolfRules.Allowed(cx, cz, g, null, WolfRules.FirelightEdge + 0.3f)) continue;
                int n = EcoLand.Neighbours8(c, nb);
                bool edge = false;
                for (int k = 0; k < n; k++) if ((EcoCover)cover[nb[k]] == EcoCover.Tree) { edge = true; break; }
                if (!edge) continue;
                float h = height != null && c < height.Length ? height[c] : 0f;
                if (h > bestH + 1e-4f || (MathF.Abs(h - bestH) <= 1e-4f && dd < bestD)) { best = c; bestH = h; bestD = dd; }
            }
            if (best < 0) return false;
            x = SiteMap.CXc(best); z = SiteMap.CZc(best);
            return true;
        }
    }
}
