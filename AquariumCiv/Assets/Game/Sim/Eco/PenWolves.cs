using System;
using System.Collections.Generic;
using AquariumCiv.Sim.Settle;

namespace AquariumCiv.Sim.Eco
{
    /// <summary>
    /// #446 (animation-specs B26): the wolves at the duck pen, as a pure planner (no Unity, no dice): every point the view draws comes from
    /// here, and SimTests walks them.
    /// <list type="bullet">
    /// <item><b>The night</b> (<see cref="Plan"/>): two wolves come out of the dark on the den's side, trot once round the pen
    /// <see cref="FenceGap"/> outside its fence in <see cref="CircleSeconds"/>, one behind the other, and go back the way they came. Nothing
    /// is taken (the sim's circling takes nothing).</item>
    /// <item><b>The tracks</b> (<see cref="Prints"/>): the paw prints they leave round the pen, drawn like the rabbit tracks.</item>
    /// <item><b>The thorn fence</b> (<see cref="ThornRing"/>, <see cref="TorchStake"/>): bundles of thorny branches in a ring just outside the
    /// stakes, the gate left open, and a torch stake beside the gate.</item>
    /// <item><b>The dogs keep watch</b> (<see cref="Guard"/>): the dog asleep outside the gate; the wolves come toward the pen, stop well short,
    /// the dog trots out and barks, they turn back.</item>
    /// </list>
    /// The hard rules (decisions.md 2026-11-07/08, the P9 rules block): a wolf never touches a person (<see cref="WolfRules.PersonGap"/> from
    /// everyone), never comes in among the tents (<see cref="WolfRules.InTentRing"/>), stays on the land and out of the water, and is never
    /// killed. A point that breaks a rule is pushed out from the pen (up to <see cref="PushMax"/>); a circuit that can't be kept is not
    /// planned (the wolves stay in the trees: nothing is drawn, the morning still finds the tracks). Every number is [est].
    /// </summary>
    public static class PenWolves
    {
        /// <summary>The wolves trot this far outside the fence (the stake ring), once round in this many seconds, the second this many
        /// seconds behind the first; they come out of the dark from this far beyond the circuit, at these trots in and out.</summary>
        public const float FenceGap = 0.2f, CircleSeconds = 10f, Lag = 0.8f, ComeFrom = 0.9f, TrotIn = 0.22f, TrotOut = 0.3f;
        /// <summary>Points on the circuit; a point that breaks a rule is pushed out by this step, at most this far.</summary>
        public const int Samples = 24;
        public const float PushStep = 0.05f, PushMax = 0.25f, MinComeFrom = 0.15f, MinGap = 0.07f;
        /// <summary>How long the ducks huddle before the wolves are in sight and after they are gone (s).</summary>
        public const float HuddleLead = 1.2f, HuddleAfter = 2f;

        /// <summary>A wolf may stand here: on the land, not in the water, outside the tent ring, <see cref="WolfRules.PersonGap"/> from everyone.</summary>
        public static bool Ok(float x, float z, WolfGround g, IReadOnlyList<float> people, Func<float, float, bool> wet) =>
            WolfRules.OnLand(x, z) && (wet == null || !wet(x, z)) && !WolfRules.InTentRing(x, z, g.ring) && !WolfRules.NearPerson(x, z, people);

        /// <summary>The radii a circuit point tries in turn: the fence gap, then wider out to <see cref="PushMax"/>, then in to
        /// <see cref="MinGap"/> from the fence (the water's edge, a tent close by).</summary>
        static IEnumerable<float> Radii(float ringR)
        {
            float r0 = ringR + FenceGap;
            for (float r = r0; r <= r0 + PushMax + 1e-4f; r += PushStep) yield return r;
            for (float r = r0 - PushStep; r >= ringR + MinGap - 1e-4f; r -= PushStep * 0.5f) yield return r;
        }

        /// <summary>Which rule a point breaks, in words ("" none).</summary>
        public static string WhyNot(float x, float z, WolfGround g, IReadOnlyList<float> people, Func<float, float, bool> wet) =>
            !WolfRules.OnLand(x, z) ? "the glass" : wet != null && wet(x, z) ? "the water" : WolfRules.InTentRing(x, z, g.ring) ? "the tents" : WolfRules.NearPerson(x, z, people) ? "people" : "";

        /// <summary>One wolf's way as timed points (scene seconds from the night's start).</summary>
        public struct Night
        {
            public bool ok;
            public string why;
            public float cx, cz;
            /// <summary>The first wolf's way: points and the time it reaches each (the second follows <see cref="Lag"/> behind).</summary>
            public List<(float t, float x, float z)> way;
            /// <summary>When the first wolf starts round the pen and when it is back where it began.</summary>
            public float tRound, tRoundEnd;
            /// <summary>Circuit points in the shallows (the pen's shore side).</summary>
            public int wades;
            /// <summary>The whole night, the second wolf gone too.</summary>
            public float Length => way == null || way.Count == 0 ? 0f : way[^1].t + Lag;
        }

        static (float x, float z) Dir(float ax, float az, float bx, float bz)
        {
            float dx = bx - ax, dz = bz - az, l = MathF.Sqrt(dx * dx + dz * dz);
            return l > 1e-5f ? (dx / l, dz / l) : (0f, 1f);
        }

        /// <summary>
        /// The night round the pen whose middle is (<paramref name="cx"/>, <paramref name="cz"/>) and whose stake ring has radius
        /// <paramref name="ringR"/>: the wolves come from the den's side (<paramref name="denX"/>, <paramref name="denZ"/>), trot once round,
        /// and leave the way they came. <paramref name="people"/>: everyone drawn (x, z pairs); <paramref name="wet"/>: the water (null none).
        /// Not ok (with why) when a point of the circuit can't be kept.
        /// </summary>
        public static Night Plan(WolfGround g, float cx, float cz, float ringR, float denX, float denZ, IReadOnlyList<float> people, Func<float, float, bool> wet)
        {
            var n = new Night { cx = cx, cz = cz, way = new List<(float, float, float)>() };
            var (ox, oz) = Dir(cx, cz, denX, denZ);
            float a0 = MathF.Atan2(oz, ox);
            // the circuit: Samples points from the den's side round (anticlockwise), each pushed out until it is allowed
            var loop = new List<(float x, float z)>();
            float r0 = ringR + FenceGap;
            for (int i = 0; i < Samples; i++)
            {
                float a = a0 + i * MathF.PI * 2f / Samples;
                float ca = MathF.Cos(a), sa = MathF.Sin(a);
                bool found = false;
                foreach (float r in Radii(ringR))
                {
                    float x = cx + ca * r, z = cz + sa * r;
                    if (!Ok(x, z, g, people, wet)) continue;
                    loop.Add((x, z)); found = true; break;
                }
                // the pen stands on the shore: where only the water is left they wade the shallows at the fence gap (B26: once round)
                if (!found && Ok(cx + ca * r0, cz + sa * r0, g, people, null)) { loop.Add((cx + ca * r0, cz + sa * r0)); found = true; n.wades++; }
                if (!found) { n.ok = false; n.why = $"no way round the pen at {(a - a0) * 180f / MathF.PI:0} deg ({WhyNot(cx + ca * r0, cz + sa * r0, g, people, wet)})"; return n; }
            }
            // the in-between points (a step out of the ring can leave a gap): checked too
            for (int i = 0; i < Samples; i++)
            {
                var p = loop[i]; var q = loop[(i + 1) % Samples];
                if (!SegOk(p.x, p.z, q.x, q.z, g, people, null)) { n.ok = false; n.why = "the way round the pen crosses tents or people"; return n; }
            }
            // out of the dark on the den's side: as far out as the way in is clear
            float come = ComeFrom;
            var s0 = loop[0];
            while (come > MinComeFrom && !SegOk(s0.x + ox * come, s0.z + oz * come, s0.x, s0.z, g, people, wet)) come -= 0.05f;
            float sx = s0.x + ox * come, sz = s0.z + oz * come;
            if (!SegOk(sx, sz, s0.x, s0.z, g, people, wet)) { sx = s0.x; sz = s0.z; } // nowhere clear beyond: they appear at the circuit
            float t = 0f;
            n.way.Add((t, sx, sz));
            t += Dist(sx, sz, s0.x, s0.z) / TrotIn;
            n.way.Add((t, s0.x, s0.z));
            n.tRound = t;
            float len = 0f;
            for (int i = 0; i < Samples; i++) len += Dist(loop[i].x, loop[i].z, loop[(i + 1) % Samples].x, loop[(i + 1) % Samples].z);
            float sp = len / CircleSeconds;
            for (int i = 1; i <= Samples; i++)
            {
                var p = loop[i - 1]; var q = loop[i % Samples];
                t += Dist(p.x, p.z, q.x, q.z) / sp;
                n.way.Add((t, q.x, q.z));
            }
            n.tRoundEnd = t;
            t += Dist(s0.x, s0.z, sx, sz) / TrotOut;
            n.way.Add((t, sx, sz));
            n.ok = true; n.why = "";
            return n;
        }

        static float Dist(float ax, float az, float bx, float bz) => Terrain.Dist(ax, az, bx, bz);

        static bool SegOk(float ax, float az, float bx, float bz, WolfGround g, IReadOnlyList<float> people, Func<float, float, bool> wet)
        {
            int steps = Math.Max(1, (int)MathF.Ceiling(Dist(ax, az, bx, bz) / 0.03f));
            for (int i = 0; i <= steps; i++)
            {
                float f = i / (float)steps;
                if (!Ok(ax + (bx - ax) * f, az + (bz - az) * f, g, people, wet)) return false;
            }
            return true;
        }

        /// <summary>Wolf <paramref name="wolf"/> (0 the first, 1 the second) at scene second <paramref name="t"/>: where, which way it goes,
        /// whether it is out (false before it comes and after it has gone).</summary>
        public static bool At(in Night n, int wolf, float t, out float x, out float z, out float dirX, out float dirZ)
        {
            x = z = dirX = 0f; dirZ = 1f;
            if (!n.ok || n.way == null || n.way.Count < 2) return false;
            float u = t - wolf * Lag;
            if (u < 0f || u > n.way[^1].t) return false;
            for (int i = 1; i < n.way.Count; i++)
            {
                var a = n.way[i - 1]; var b = n.way[i];
                if (u > b.t && i < n.way.Count - 1) continue;
                float f = b.t - a.t > 1e-5f ? Math.Clamp((u - a.t) / (b.t - a.t), 0f, 1f) : 1f;
                x = a.x + (b.x - a.x) * f; z = a.z + (b.z - a.z) * f;
                (dirX, dirZ) = Dir(a.x, a.z, b.x, b.z);
                return true;
            }
            return false;
        }

        /// <summary>How much the ducks huddle (0..1) at scene second <paramref name="t"/>: from just before the wolves come until a little after
        /// the second has gone.</summary>
        public static float Huddle(in Night n, float t)
        {
            if (!n.ok) return 0f;
            float end = n.Length;
            if (t < -HuddleLead || t > end + HuddleAfter) return 0f;
            float up = Math.Clamp((t + HuddleLead) / HuddleLead, 0f, 1f), down = Math.Clamp((end + HuddleAfter - t) / HuddleAfter, 0f, 1f);
            return Math.Min(up, down);
        }

        /// <summary>Points along both wolves' whole ways every 0.03 u (the tests walk them).</summary>
        public static List<(float x, float z)> Points(in Night n)
        {
            var r = new List<(float x, float z)>();
            if (!n.ok) return r;
            for (int i = 1; i < n.way.Count; i++)
            {
                var a = n.way[i - 1]; var b = n.way[i];
                int steps = Math.Max(1, (int)MathF.Ceiling(Dist(a.x, a.z, b.x, b.z) / 0.03f));
                for (int k = 0; k <= steps; k++) { float f = k / (float)steps; r.Add((a.x + (b.x - a.x) * f, a.z + (b.z - a.z) * f)); }
            }
            return r;
        }

        // ------------------------------------------------------------------ the tracks (the morning after)
        /// <summary>The paw prints' spacing along the way, the side step of the two feet, the print's size (box units).</summary>
        public const float PrintStep = 0.045f, PrintSide = 0.012f, PrintR = 0.009f;

        /// <summary>The prints round the pen: both wolves' circuits (the second a little outside the first), left and right feet in turn,
        /// each with the way it points (radians, atan2(dx, dz) as the rabbit prints). Deterministic.</summary>
        public static List<(float x, float z, float yaw)> Prints(in Night n)
        {
            var r = new List<(float x, float z, float yaw)>();
            if (!n.ok) return r;
            // the round only (the way in and out is in the grass): points 1 .. Samples + 1 of the way
            var pts = n.way.GetRange(1, n.way.Count - 2);
            for (int wolf = 0; wolf < 2; wolf++)
            {
                float outBy = wolf * 0.035f, next = wolf * PrintStep * 0.5f, walked = 0f; int foot = wolf;
                for (int i = 1; i < pts.Count; i++)
                {
                    var a = pts[i - 1]; var b = pts[i];
                    float len = Dist(a.x, a.z, b.x, b.z);
                    var (dx, dz) = Dir(a.x, a.z, b.x, b.z);
                    var (rx, rz) = Dir(n.cx, n.cz, (a.x + b.x) * 0.5f, (a.z + b.z) * 0.5f); // outward
                    float yaw = MathF.Atan2(dx, dz);
                    while (next <= walked + len)
                    {
                        float s = next - walked, side = (foot++ % 2 == 0 ? 1f : -1f) * PrintSide;
                        r.Add((a.x + dx * s + rx * outBy + dz * side, a.z + dz * s + rz * outBy - dx * side, yaw));
                        next += PrintStep;
                    }
                    walked += len;
                }
            }
            return r;
        }

        // ------------------------------------------------------------------ the thorn fence
        /// <summary>Thorn bundles round the pen, this far outside the stakes, the gate's opening (half, deg) left free; the torch stake this far
        /// out from the gate and this far to its side.</summary>
        public const int ThornBundles = 12;
        public const float ThornOut = 0.04f, GateHalf = 20f, StakeOut = 0.09f, StakeSide = 0.09f;

        /// <summary>The bundles' middles round the pen (the gate is <paramref name="frontX"/>, <paramref name="frontZ"/> from the middle).</summary>
        public static List<(float x, float z)> ThornRing(float cx, float cz, float ringR, float frontX, float frontZ)
        {
            var r = new List<(float x, float z)>();
            float a0 = MathF.Atan2(frontZ, frontX);
            float span = 360f - 2f * GateHalf;
            for (int i = 0; i < ThornBundles; i++)
            {
                float a = a0 + (GateHalf + (i + 0.5f) * span / ThornBundles) * MathF.PI / 180f;
                r.Add((cx + MathF.Cos(a) * (ringR + ThornOut), cz + MathF.Sin(a) * (ringR + ThornOut)));
            }
            return r;
        }

        /// <summary>The torch stake beside the gate, outside it.</summary>
        public static (float x, float z) TorchStake(float cx, float cz, float ringR, float frontX, float frontZ) =>
            (cx + frontX * (ringR + StakeOut) - frontZ * StakeSide, cz + frontZ * (ringR + StakeOut) + frontX * StakeSide);

        // ------------------------------------------------------------------ the morning choice's two sides
        /// <summary>The two choice sides stand at least this far apart [est].</summary>
        public const float SidesApart = 0.35f;
        static readonly float[] SideTurns = { 0f, 30f, -30f, 60f, -60f, 90f, -90f, 120f, -120f, 150f, -150f, 180f };

        /// <summary>A side's spot <paramref name="dist"/> out from the pen's middle (<paramref name="cx"/>, <paramref name="cz"/>), starting the
        /// way (<paramref name="dirX"/>, <paramref name="dirZ"/>) and turning round the pen until the spot and both its people (<paramref name="pair"/>
        /// apart, across the way) are in view at the game camera (<see cref="WolfNight.InView"/>: not under the glass rim), dry and off other
        /// buildings, and <see cref="SidesApart"/> from <paramref name="avoid"/>. False: none is (the first way's spot).</summary>
        public static bool SideSpot(float cx, float cz, float dirX, float dirZ, float dist, float pair, Func<float, float, bool> wet, Func<float, float, bool> blocked,
                                    (float x, float z)? avoid, out float x, out float z)
        {
            float a0 = MathF.Atan2(dirZ, dirX);
            x = cx + MathF.Cos(a0) * dist; z = cz + MathF.Sin(a0) * dist;
            foreach (float t in SideTurns)
            {
                float a = a0 + t * MathF.PI / 180f, ux = MathF.Cos(a), uz = MathF.Sin(a);
                float sx = cx + ux * dist, sz = cz + uz * dist;
                if (avoid is (float ax, float az) && Terrain.Dist(sx, sz, ax, az) < SidesApart) continue;
                bool ok = true;
                for (int k = -1; k <= 1 && ok; k++)
                {
                    float px = sx - uz * pair * 0.5f * k, pz = sz + ux * pair * 0.5f * k;
                    ok = WolfNight.InView(px, pz) && (wet == null || !wet(px, pz)) && (blocked == null || !blocked(px, pz));
                }
                if (!ok) continue;
                x = sx; z = sz; return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ the dogs keep watch
        /// <summary>The dog sleeps this far outside the gate; the wolves stop this far from the pen's middle; the dog stops this far short of
        /// them to bark (the wolves keep at least <see cref="WolfRules.PersonGap"/> from the dog too); they back off this far.</summary>
        public const float DogOut = 0.08f, GuardStopR = 0.85f, DogShort = 0.32f, BackOff = 0.18f, GuardSide = 0.09f;

        public struct GuardPlan
        {
            public bool ok;
            public string why;
            /// <summary>The dog's bed outside the gate, the point it trots round by (the pen between: else its bed), where it barks.</summary>
            public float bedX, bedZ, roundX, roundZ, barkX, barkZ;
            /// <summary>The wolves' way: out of the dark, the stop, the step back, away (the second wolf <see cref="GuardSide"/> to the side).</summary>
            public float startX, startZ, stopX, stopZ, backX, backZ, awayX, awayZ;
            public float dirX, dirZ;
        }

        /// <summary>The dog's bed outside the gate.</summary>
        public static (float x, float z) DogBed(float cx, float cz, float ringR, float frontX, float frontZ) =>
            (cx + frontX * (ringR + DogOut), cz + frontZ * (ringR + DogOut));

        /// <summary>
        /// The guarded night: the wolves come from the den's side toward the pen and stop <see cref="GuardStopR"/> from its middle; the dog
        /// trots from its bed (round the pen when the pen is between) to <see cref="DogShort"/> short of them and barks; they back off and go.
        /// Tries the den's way first, then turned up to 90 deg either side. Not ok when no way keeps the rules.
        /// </summary>
        public static GuardPlan Guard(WolfGround g, float cx, float cz, float ringR, float frontX, float frontZ, float denX, float denZ, IReadOnlyList<float> people, Func<float, float, bool> wet)
        {
            var (bx, bz) = DogBed(cx, cz, ringR, frontX, frontZ);
            var (ox, oz) = Dir(cx, cz, denX, denZ);
            for (int k = 0; k < 13; k++)
            {
                float deg = (k % 2 == 0 ? 1 : -1) * ((k + 1) / 2) * 15f;
                float a = deg * MathF.PI / 180f, c = MathF.Cos(a), s = MathF.Sin(a);
                float dx = ox * c - oz * s, dz = ox * s + oz * c;
                var p = new GuardPlan { bedX = bx, bedZ = bz, dirX = dx, dirZ = dz };
                p.stopX = cx + dx * GuardStopR; p.stopZ = cz + dz * GuardStopR;
                p.backX = p.stopX + dx * BackOff; p.backZ = p.stopZ + dz * BackOff;
                float come = ComeFrom;
                while (come > MinComeFrom && !SegOk(p.stopX + dx * come, p.stopZ + dz * come, p.stopX, p.stopZ, g, people, wet)) come -= 0.05f;
                p.startX = p.stopX + dx * come; p.startZ = p.stopZ + dz * come;
                p.awayX = p.startX + dx * 0.3f; p.awayZ = p.startZ + dz * 0.3f;
                if (!WolfRules.OnLand(p.awayX, p.awayZ)) { p.awayX = p.startX; p.awayZ = p.startZ; }
                if (!SegOk(p.startX, p.startZ, p.stopX, p.stopZ, g, people, wet) || !SegOk(p.stopX, p.stopZ, p.awayX, p.awayZ, g, people, wet)) continue;
                // the second wolf, beside the first
                float sx = -dz * GuardSide, sz = dx * GuardSide;
                if (!SegOk(p.startX + sx, p.startZ + sz, p.stopX + sx, p.stopZ + sz, g, people, wet) || !SegOk(p.stopX + sx, p.stopZ + sz, p.awayX + sx, p.awayZ + sz, g, people, wet)) continue;
                // the dog: to DogShort short of the stop, round the pen when the pen lies between its bed and there
                p.barkX = cx + dx * (GuardStopR - DogShort); p.barkZ = cz + dz * (GuardStopR - DogShort);
                float rx = bx, rz = bz;
                if (SegNear(bx, bz, p.barkX, p.barkZ, cx, cz) < ringR + 0.06f)
                {
                    // round the side nearer the camera's way is not known here: the side the stop leans to
                    float side = (frontX * dz - frontZ * dx) >= 0f ? 1f : -1f;
                    float mx = (frontX + dx), mz = (frontZ + dz), ml = MathF.Sqrt(mx * mx + mz * mz);
                    if (ml < 1e-3f) { mx = -frontZ * side; mz = frontX * side; ml = 1f; }
                    rx = cx + mx / ml * (ringR + 0.12f); rz = cz + mz / ml * (ringR + 0.12f);
                }
                p.roundX = rx; p.roundZ = rz;
                p.ok = true; p.why = "";
                return p;
            }
            return new GuardPlan { ok = false, why = "no clear way for the wolves to the pen (tents, water or people)", bedX = bx, bedZ = bz };
        }

        /// <summary>The nearest a segment comes to a point.</summary>
        public static float SegNear(float ax, float az, float bx, float bz, float px, float pz)
        {
            float abx = bx - ax, abz = bz - az, l2 = abx * abx + abz * abz;
            float f = l2 < 1e-8f ? 0f : Math.Clamp(((px - ax) * abx + (pz - az) * abz) / l2, 0f, 1f);
            return Dist(ax + abx * f, az + abz * f, px, pz);
        }

        /// <summary>The guarded night's wolf points (both wolves' ways, every 0.03 u), for the tests.</summary>
        public static List<(float x, float z)> Points(in GuardPlan p)
        {
            var r = new List<(float x, float z)>();
            if (!p.ok) return r;
            float sx = -p.dirZ * GuardSide, sz = p.dirX * GuardSide;
            for (int w = 0; w < 2; w++)
            {
                float ox = w * sx, oz = w * sz;
                void Seg(float ax, float az, float bx, float bz)
                {
                    int steps = Math.Max(1, (int)MathF.Ceiling(Dist(ax, az, bx, bz) / 0.03f));
                    for (int k = 0; k <= steps; k++) { float f = k / (float)steps; r.Add((ax + (bx - ax) * f + ox, az + (bz - az) * f + oz)); }
                }
                Seg(p.startX, p.startZ, p.stopX, p.stopZ); Seg(p.stopX, p.stopZ, p.backX, p.backZ); Seg(p.backX, p.backZ, p.awayX, p.awayZ);
            }
            return r;
        }
    }
}
