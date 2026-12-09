using System;
using System.Collections.Generic;

namespace AquariumCiv.Life
{
    /// <summary>A solid thing on the ground people go round: a circle on the box floor.</summary>
    public struct Solid
    {
        public float x, z, r;
        public Solid(float x, float z, float r) { this.x = x; this.z = z; this.r = r; }
    }

    /// <summary>
    /// #189: people walk round the fire and don't walk through each other, pure (no engine types, no sim writes, nothing the
    /// planner plans changes: a person's planned point stays what it was and only the doll drawn is eased aside).
    ///
    /// Two small rules, both continuous in the planned point so nobody ever jumps:
    /// <list type="bullet">
    /// <item><b>Solids</b> (<see cref="KeepOut"/>): a point inside a solid's circle is pushed straight out to its rim, so a
    /// walk straight at the fire slides round its edge. Standing people at the fire's ring (0.3 out) are outside it already.</item>
    /// <item><b>Space</b> (<see cref="Push"/>, <see cref="Ease"/>): a walker closer than <see cref="Personal"/> to anyone is
    /// eased away from them (a standing person doesn't move, two walkers share it). Two on exactly one point split to either
    /// side of their way by key, so a group heading for one spot fans out instead of sharing a line.</item>
    /// </list>
    /// Per frame, the view adds everyone's drawn point (<see cref="Add"/>), calls <see cref="Build"/>, then per walker asks
    /// <see cref="Push"/>, eases that walker's offset with <see cref="Ease"/> and moves the doll with <see cref="Follow"/>. Cost is
    /// linear: a uniform grid with one reused set of arrays, no allocation after warm-up.
    /// <para>#203: walkers side by side jittered, so nothing here may change in a step. The push grows from nothing at
    /// <see cref="Personal"/>, the side eases through the middle (<see cref="SideBand"/>), the offset grows and fades on one law with no
    /// branch between them, and the doll lags it a little, which rounds what is left, corners of a route included.</para>
    /// </summary>
    public sealed class CrowdAvoid
    {
        /// <summary>Nobody walks closer than this to anyone (a doll is about 0.1 wide).</summary>
        public const float Personal = 0.11f;
        /// <summary>The fire: nobody stands or walks within this of its middle (the log seats are further out).</summary>
        public const float FireRadius = 0.2f;
        /// <summary>B3 tester fixes: the fire's solid for walkers and the feet drawn (people slid round its 0.2 rim, and a hop's circle or a
        /// lean took them to 0.13): nobody's feet come within this of a fire's middle. The fire's ring (0.3) and every use spot (0.3,
        /// <c>FireClear</c>) are outside it.</summary>
        public const float FireKeep = 0.27f;
        /// <summary>The most a walker is eased aside from their planned point.</summary>
        public const float MaxOffset = 0.3f;
        /// <summary>Easing a walker's offset: how fast it grows (per second, of the overlap) and fades back when clear.</summary>
        public const float Grow = 14f, Fade = 1.2f;
        /// <summary>#203: a push this big holds the offset: under it the fade comes back bit by bit, so a pressed group keeps its space and nothing flips.</summary>
        public const float PressHolds = 0.008f;
        /// <summary>#203: how fast a doll closes on where it should be (per second): about 70 ms behind.</summary>
        public const float FollowRate = 14f;
        /// <summary>#203: the width of the middle a sidestep eases through (the cosine off the way), and how far off dead ahead a tie reaches.</summary>
        public const float SideBand = 0.15f, SideTie = 0.05f;

        float[] xs = new float[64], zs = new float[64], hx = new float[64], hz = new float[64];
        int[] keys = new int[64], cellX = new int[64], cellZ = new int[64];
        bool[] moving = new bool[64];
        int n;
        const int Cells = 256;
        readonly int[] head = new int[Cells];
        int[] next = new int[64];

        public int Count => n;

        public void Clear() { n = 0; }

        /// <summary>Add a person at the point they are drawn. headX/headZ is the way they walk (any length; 0 for
        /// standing). Returns their index for <see cref="Push"/>.</summary>
        public int Add(int key, float x, float z, bool walking, float headX = 0f, float headZ = 0f)
        {
            if (n == xs.Length)
            {
                int m = n * 2;
                Array.Resize(ref xs, m); Array.Resize(ref zs, m); Array.Resize(ref hx, m); Array.Resize(ref hz, m);
                Array.Resize(ref keys, m); Array.Resize(ref cellX, m); Array.Resize(ref cellZ, m); Array.Resize(ref moving, m); Array.Resize(ref next, m);
            }
            xs[n] = x; zs[n] = z; hx[n] = headX; hz[n] = headZ; keys[n] = key; moving[n] = walking;
            return n++;
        }

        static int CellOf(int cx, int cz)
        {
            unchecked { return (int)(((uint)cx * 73856093u) ^ ((uint)cz * 19349663u)) & (Cells - 1); }
        }

        /// <summary>Index everyone added since <see cref="Clear"/>.</summary>
        public void Build()
        {
            for (int c = 0; c < Cells; c++) head[c] = -1;
            for (int i = 0; i < n; i++)
            {
                cellX[i] = (int)Math.Floor(xs[i] / Personal);
                cellZ[i] = (int)Math.Floor(zs[i] / Personal);
                int c = CellOf(cellX[i], cellZ[i]);
                next[i] = head[c]; head[c] = i;
            }
        }

        /// <summary>How far to move walker i now to clear everyone nearer than <see cref="Personal"/> (box units; (0, 0)
        /// when clear or standing). Not a walk: the view eases its offset toward this with <see cref="Ease"/>.</summary>
        public void Push(int i, out float px, out float pz)
        {
            px = pz = 0f;
            if (!moving[i]) return;
            int cx = cellX[i], cz = cellZ[i];
            for (int ox = -1; ox <= 1; ox++)
                for (int oz = -1; oz <= 1; oz++)
                    for (int j = head[CellOf(cx + ox, cz + oz)]; j >= 0; j = next[j])
                    {
                        if (j == i || cellX[j] != cx + ox || cellZ[j] != cz + oz) continue; // a bucket is shared: one neighbour counts once
                        float dx = xs[i] - xs[j], dz = zs[i] - zs[j];
                        float d2 = dx * dx + dz * dz;
                        if (d2 >= Personal * Personal) continue;
                        float d = (float)Math.Sqrt(d2);
                        float share = moving[j] ? 0.5f : 1f;
                        if (d < 1e-4f)
                        {
                            // On top of each other: split to either side of the way, the lower key to the left.
                            float ax = hx[i] + hx[j], az = hz[i] + hz[j];
                            float al = (float)Math.Sqrt(ax * ax + az * az);
                            if (al < 1e-4f) { ax = 1f; az = 0f; } else { ax /= al; az /= al; }
                            float side = keys[i] < keys[j] ? 1f : -1f;
                            dx = -az * side; dz = ax * side; d = 0f;
                        }
                        else
                        {
                            dx /= d; dz /= d;
                            // Head-on, straight back would only hold them up: ease half of it into a sidestep, to the side
                            // they are already on. Dead ahead a tie decides: two meeting both keep left, two going one way split by
                            // key. The side runs through zero, so a neighbour drifting across the middle doesn't flip it (#203).
                            float hl = (float)Math.Sqrt(hx[i] * hx[i] + hz[i] * hz[i]);
                            if (hl > 1e-4f)
                            {
                                float ux = hx[i] / hl, uz = hz[i] / hl, lx = -uz, lz = ux;
                                float lat = dx * lx + dz * lz;
                                float jl = (float)Math.Sqrt(hx[j] * hx[j] + hz[j] * hz[j]);
                                float meet = jl > 1e-4f ? Math.Max(0f, -(ux * hx[j] + uz * hz[j]) / jl) : 0f;
                                float key = keys[i] < keys[j] ? 1f : -1f;
                                float side = Math.Max(-1f, Math.Min(1f, (lat + (key + (1f - key) * meet) * SideTie) / SideBand));
                                dx += lx * side * 0.9f; dz += lz * side * 0.9f;
                                float dl = (float)Math.Sqrt(dx * dx + dz * dz);
                                dx /= dl; dz /= dl;
                            }
                        }
                        float over = (Personal - d) * share;
                        px += dx * over; pz += dz * over;
                    }
        }

        /// <summary>One frame of a walker's offset (ox, oz from their planned point): grows with the push and always fades a little, so
        /// it settles where the two balance instead of chattering on and off at the edge of someone's space. The same at any frame
        /// rate, and never more than <see cref="MaxOffset"/>.</summary>
        public static void Ease(ref float ox, ref float oz, float pushX, float pushZ, float dt)
        {
            float press = (float)Math.Sqrt(pushX * pushX + pushZ * pushZ);
            float grow = 1f - (float)Math.Exp(-Grow * dt), keep = (float)Math.Exp(-Fade * dt * Math.Max(0f, 1f - press / PressHolds));
            ox = ox * keep + pushX * grow;
            oz = oz * keep + pushZ * grow;
            float len = (float)Math.Sqrt(ox * ox + oz * oz);
            if (len > MaxOffset) { ox *= MaxOffset / len; oz *= MaxOffset / len; }
        }

        /// <summary>One frame of a doll closing on where it should be: a short lag (<see cref="FollowRate"/>), at most <paramref name="most"/> this
        /// frame. A small step or corner in what it follows becomes a curve.</summary>
        public static void Follow(ref float x, ref float z, float wantX, float wantZ, float most, float dt)
        {
            float k = 1f - (float)Math.Exp(-FollowRate * dt);
            float dx = (wantX - x) * k, dz = (wantZ - z) * k;
            float len = (float)Math.Sqrt(dx * dx + dz * dz);
            if (len > most && len > 0f) { dx *= most / len; dz *= most / len; }
            x += dx; z += dz;
        }

        /// <summary>polish-p9 Pass 4 (#441): the round-the-fire point. Someone walking straight from (px, pz) to (tx, tz) whose way passes
        /// within <paramref name="r"/> of the fire (fx, fz) heads for this point instead: inside the ring, out of it (turned up to 40° toward
        /// the goal); outside it, the tangent point on the goal's side, a little on round, so that asked again each step the walk is an arc round
        /// the ring and then straight to the goal. False when the straight way is clear (or the goal itself is inside the ring).</summary>
        public static bool RoundFire(float px, float pz, float tx, float tz, float fx, float fz, float r, out float wx, out float wz)
        {
            wx = tx; wz = tz;
            float ox = px - fx, oz = pz - fz, od = MathF.Sqrt(ox * ox + oz * oz);
            float gx = tx - fx, gz = tz - fz, gd = MathF.Sqrt(gx * gx + gz * gz);
            if (gd < r - 1e-4f) return false;
            float rr = r + RoundMargin;
            float a = MathF.Atan2(oz, ox), b = MathF.Atan2(gz, gx), delta = b - a;
            while (delta > MathF.PI) delta -= 2f * MathF.PI;
            while (delta < -MathF.PI) delta += 2f * MathF.PI;
            if (od < r)
            {
                if (od < 1e-4f) a = b;
                float turn = Math.Clamp(delta, -0.7f, 0.7f);
                wx = fx + MathF.Cos(a + turn) * rr; wz = fz + MathF.Sin(a + turn) * rr;
                return true;
            }
            // does the straight way pass inside the ring?
            float dx = tx - px, dz = tz - pz, l2 = dx * dx + dz * dz;
            float k = l2 < 1e-8f ? 0f : Math.Clamp(-(ox * dx + oz * dz) / l2, 0f, 1f);
            float cx = ox + dx * k, cz = oz + dz * k;
            if (cx * cx + cz * cz >= r * r) return false;
            float side = delta >= 0f ? 1f : -1f;
            float t = od > rr ? MathF.Acos(rr / od) : 0f; // the tangent point's angle off the walker's own
            float ang = a + side * (t + RoundAhead);
            wx = fx + MathF.Cos(ang) * rr; wz = fz + MathF.Sin(ang) * rr;
            return true;
        }

        /// <summary>The round-the-fire walk keeps this far outside the ring, and its point runs this far (radians) round ahead of the tangent.</summary>
        public const float RoundMargin = 0.03f, RoundAhead = 0.25f;

        /// <summary>Move a point outside every solid: one inside is pushed straight out to the rim (continuous along any
        /// walk, so nobody jumps). The heading picks the side at the very middle.</summary>
        /// <summary>
        /// Tester 2026-12-07: a point inside a building's body (a box: middle (<paramref name="cx"/>, <paramref name="cz"/>), half sizes
        /// <paramref name="hx"/>, <paramref name="hz"/> along its own axes, turned by <paramref name="yawDeg"/> as the lots are: local x =
        /// (cos, -sin)) is pushed out to its rim along the ray from the middle, as <see cref="KeepOut"/> pushes out of a circle: continuous
        /// in the point (only the very middle has no way out; it takes the heading's side, else local -z, the front).
        /// </summary>
        public static bool KeepOutBox(ref float x, ref float z, float cx, float cz, float hx, float hz, float yawDeg, float headX = 0f, float headZ = 0f)
        {
            float r = yawDeg * (float)Math.PI / 180f, c = (float)Math.Cos(r), s = (float)Math.Sin(r);
            float dx = x - cx, dz = z - cz;
            float u = dx * c - dz * s, v = dx * s + dz * c; // into the box's own frame
            if (Math.Abs(u) >= hx || Math.Abs(v) >= hz) return false;
            if (Math.Abs(u) < 1e-5f && Math.Abs(v) < 1e-5f)
            {
                float hl = (float)Math.Sqrt(headX * headX + headZ * headZ);
                if (hl < 1e-5f) { u = 0f; v = -1f; }
                else { u = (headX * c - headZ * s) / hl; v = (headX * s + headZ * c) / hl; }
            }
            // out along the ray: the scale that brings the farther of the two to its side
            float k = Math.Min(Math.Abs(u) > 1e-6f ? hx / Math.Abs(u) : float.MaxValue, Math.Abs(v) > 1e-6f ? hz / Math.Abs(v) : float.MaxValue);
            u *= k; v *= k;
            x = cx + u * c + v * s;
            z = cz - u * s + v * c;
            return true;
        }

        public static void KeepOut(ref float x, ref float z, IReadOnlyList<Solid> solids, float headX = 0f, float headZ = 0f)
        {
            for (int s = 0; s < solids.Count; s++)
            {
                var o = solids[s];
                float dx = x - o.x, dz = z - o.z;
                float d2 = dx * dx + dz * dz;
                if (d2 >= o.r * o.r) continue;
                float d = (float)Math.Sqrt(d2);
                if (d < 1e-5f)
                {
                    float hl = (float)Math.Sqrt(headX * headX + headZ * headZ);
                    if (hl < 1e-5f) { dx = 1f; dz = 0f; } else { dx = -headZ / hl; dz = headX / hl; }
                    d = 1f;
                }
                x = o.x + dx / d * o.r;
                z = o.z + dz / d * o.r;
            }
        }
    }
}
