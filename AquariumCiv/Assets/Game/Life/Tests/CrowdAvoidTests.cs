using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#189: people walk round the fire and don't walk through each other (the pure rules; the view draws them).</summary>
    public class CrowdAvoidTests
    {
        static float Hyp(float a, float b) => (float)Math.Sqrt(a * a + b * b);
        static float Hyp(double a, double b) => (float)Math.Sqrt(a * a + b * b);

        static readonly Solid Fire = new Solid(0f, 0f, CrowdAvoid.FireRadius);
        static readonly Solid[] Solids = { Fire };

        sealed class Walker
        {
            public int key;
            public float sx, sz, vx, vz;      // planned start and velocity (units per second)
            public float ox, oz;               // the eased offset
            public float x, z;                 // where the doll is drawn
            public float px, pz;               // the last drawn point, for the step size
            public float maxStep;
        }

        /// <summary>Walk a crowd for <paramref name="seconds"/> at 30 fps with the view's loop, calling <paramref name="each"/>
        /// every frame.</summary>
        static void Run(CrowdAvoid av, List<Walker> ws, float seconds, Action<float> each, IReadOnlyList<Solid> solids = null)
        {
            const float dt = 1f / 30f;
            for (float t = 0f; t < seconds; t += dt)
            {
                av.Clear();
                foreach (var w in ws) av.Add(w.key, w.x, w.z, true, w.vx, w.vz);
                av.Build();
                for (int i = 0; i < ws.Count; i++)
                {
                    var w = ws[i];
                    av.Push(i, out float pushX, out float pushZ);
                    CrowdAvoid.Ease(ref w.ox, ref w.oz, pushX, pushZ, dt);
                    float x = w.sx + w.vx * t + w.ox, z = w.sz + w.vz * t + w.oz;
                    if (solids != null) CrowdAvoid.KeepOut(ref x, ref z, solids, w.vx, w.vz);
                    if (t > 0f) w.maxStep = Math.Max(w.maxStep, Hyp(x - w.x, z - w.z));
                    w.x = x; w.z = z;
                }
                each(t);
            }
        }

        static float MinPair(List<Walker> ws)
        {
            float best = float.MaxValue;
            for (int i = 0; i < ws.Count; i++)
                for (int j = i + 1; j < ws.Count; j++) best = Math.Min(best, Hyp(ws[i].x - ws[j].x, ws[i].z - ws[j].z));
            return best;
        }

        [Test]
        public void APointInTheFireIsPushedToItsRimAndOneOutsideIsLeftAlone()
        {
            float x = 0.05f, z = 0.02f;
            CrowdAvoid.KeepOut(ref x, ref z, Solids);
            Assert.AreEqual(CrowdAvoid.FireRadius, Hyp(x, z), 1e-4);
            float ax = 0.5f, az = 0.1f;
            CrowdAvoid.KeepOut(ref ax, ref az, Solids);
            Assert.AreEqual((0.5f, 0.1f), (ax, az));
            float cx = 0f, cz = 0f; // the very middle: still goes somewhere
            CrowdAvoid.KeepOut(ref cx, ref cz, Solids, 1f, 0f);
            Assert.AreEqual(CrowdAvoid.FireRadius, Hyp(cx, cz), 1e-4);
        }

        [Test]
        public void AWholeCampWalksPastTheFireAndNobodyIsOnIt()
        {
            // 12 people crossing the camp from the west to the east on lines 0..0.22 either side of the fire's middle.
            var ws = new List<Walker>();
            for (int i = 0; i < 12; i++)
                ws.Add(new Walker { key = 100 + i, sx = -1.2f - 0.03f * i, sz = (i - 5.5f) * 0.04f, vx = 0.5f, vz = 0f });
            foreach (var w in ws) { w.x = w.sx; w.z = w.sz; }
            var av = new CrowdAvoid();
            float closest = float.MaxValue;
            Run(av, ws, 7f, _ => { foreach (var w in ws) closest = Math.Min(closest, Hyp(w.x, w.z)); }, Solids);
            Assert.GreaterOrEqual(closest, CrowdAvoid.FireRadius - 1e-3f, "nobody gets onto the fire");
            foreach (var w in ws) Assert.Greater(w.x, 1f, "and they all got across");
        }

        [Test]
        public void ADrawnWalkNeverJumpsExceptAtTheVeryMiddle()
        {
            // Off the middle line the push out is continuous: no frame moves more than a walk's step plus a little.
            for (float z0 = 0.05f; z0 < 0.2f; z0 += 0.015f) // the rim speeds up by r / z0 near the middle
            {
                var w = new Walker { key = 1, sx = -1f, sz = z0, vx = 0.5f };
                w.x = w.sx; w.z = w.sz;
                Run(new CrowdAvoid(), new List<Walker> { w }, 4f, _ => { }, Solids);
                Assert.Less(w.maxStep, 0.5f / 30f * (CrowdAvoid.FireRadius / z0) * 1.2f + 0.01f, $"walk at z {z0}");
            }
        }

        [Test]
        public void AGroupWalkingToTheSameSpotSpreadsOut()
        {
            // 8 people leave one doorstep for one spot on almost the same point.
            var ws = new List<Walker>();
            for (int i = 0; i < 8; i++)
                ws.Add(new Walker { key = 40 + i, sx = -1f + 0.004f * i, sz = 0.003f * (i % 3), vx = 0.5f, vz = 0.02f * (i % 2) });
            foreach (var w in ws) { w.x = w.sx; w.z = w.sz; }
            var av = new CrowdAvoid();
            float startMin = MinPair(ws);
            Assert.Less(startMin, 0.02f);
            float latestBelow = 0f;
            Run(av, ws, 3.0f, t => { if (MinPair(ws) < CrowdAvoid.Personal * 0.8f) latestBelow = t; });
            Assert.GreaterOrEqual(MinPair(ws), CrowdAvoid.Personal * 0.9f, "they end up a body apart");
            Assert.Less(latestBelow, 1.5f, "and it takes a second or so, not the whole walk");
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var w in ws) { lo = Math.Min(lo, w.z); hi = Math.Max(hi, w.z); }
            Assert.Greater(hi - lo, 0.25f, "they fan out across the way");
            foreach (var w in ws) Assert.LessOrEqual(Hyp(w.ox, w.oz), CrowdAvoid.MaxOffset + 1e-4);
        }

        [Test]
        public void AWalkerGoesRoundSomeoneStanding()
        {
            var av = new CrowdAvoid();
            var walker = new Walker { key = 1, sx = -1f, sz = 0.01f, vx = 0.5f };
            walker.x = walker.sx; walker.z = walker.sz;
            float standX = 0f, standZ = 0f, closest = float.MaxValue;
            const float dt = 1f / 30f;
            for (float t = 0f; t < 4f; t += dt)
            {
                av.Clear();
                av.Add(2, standX, standZ, false);
                av.Add(1, walker.x, walker.z, true, 1f, 0f);
                av.Build();
                av.Push(1, out float px, out float pz);
                CrowdAvoid.Ease(ref walker.ox, ref walker.oz, px, pz, dt);
                walker.x = walker.sx + walker.vx * t + walker.ox; walker.z = walker.sz + walker.oz;
                closest = Math.Min(closest, Hyp(walker.x - standX, walker.z - standZ));
            }
            Assert.GreaterOrEqual(closest, CrowdAvoid.Personal * 0.6f, "the one standing is not walked through");
            av.Clear(); av.Add(2, 0f, 0f, false); av.Build();
            av.Push(0, out float sx, out float sz);
            Assert.AreEqual((0f, 0f), (sx, sz), "and a standing person is never pushed");
        }

        /// <summary>#203: walkers on the view's loop, offset eased, doll following, through the frame-to-frame turn of their way. A real mid-walk frame
        /// on the phone (30 fps) and at 60.</summary>
        static float WorstTurn(List<Walker> ws, float dt, float seconds, out float gap)
        {
            var av = new CrowdAvoid();
            float worst = 0f, end = 0f;
            var was = new Dictionary<int, (float x, float z)>();
            foreach (var w in ws) { w.x = w.sx; w.z = w.sz; }
            for (float t = 0f; t < seconds; t += dt)
            {
                av.Clear();
                foreach (var w in ws) av.Add(w.key, w.x, w.z, true, w.vx, w.vz);
                av.Build();
                for (int i = 0; i < ws.Count; i++)
                {
                    var w = ws[i];
                    av.Push(i, out float px, out float pz);
                    CrowdAvoid.Ease(ref w.ox, ref w.oz, px, pz, dt);
                    float ax = w.x, az = w.z;
                    CrowdAvoid.Follow(ref w.x, ref w.z, w.sx + w.vx * t + w.ox, w.sz + w.vz * t + w.oz, 1f * dt, dt);
                    float sx = w.x - ax, sz = w.z - az;
                    if (t > 1f && was.TryGetValue(w.key, out var s))
                    {
                        float cross = s.x * sz - s.z * sx, dot = s.x * sx + s.z * sz;
                        worst = Math.Max(worst, Math.Abs((float)Math.Atan2(cross, dot)) * 57.3f / dt);
                    }
                    was[w.key] = (sx, sz);
                }
                end = MinPair(ws);
            }
            gap = end;
            return worst;
        }

        [TestCase(1f / 30f), TestCase(1f / 60f)]
        public void ThreeWalkingSideBySideGoStraight(float dt)
        {
            var ws = new List<Walker>();
            for (int i = 0; i < 3; i++) ws.Add(new Walker { key = 10 + i, sx = -1f, sz = (i - 1) * 0.07f, vx = 0.31f });
            float turn = WorstTurn(ws, dt, 6f, out float gap);
            Assert.Less(turn, 60f, "degrees a second off their way, once they've settled");
            Assert.GreaterOrEqual(gap, CrowdAvoid.Personal * 0.8f, "and they do keep apart");
        }

        [TestCase(1f / 30f), TestCase(1f / 60f)]
        public void ANeighbourDriftingAcrossTheMiddleDoesNotFlipTheSidestep(float dt)
        {
            // One overtaking another on almost the same line: the old side flipped at 0.15 off the middle.
            var ws = new List<Walker>
            {
                new Walker { key = 1, sx = -1.0f, sz = 0.02f, vx = 0.42f },
                new Walker { key = 2, sx = -0.7f, sz = 0f, vx = 0.31f },
            };
            Assert.Less(WorstTurn(ws, dt, 6f, out _), 200f);
        }

        [Test]
        public void TwoMeetingHeadOnPassOnOppositeSides()
        {
            var ws = new List<Walker>
            {
                new Walker { key = 1, sx = -1f, sz = 0f, vx = 0.31f },
                new Walker { key = 2, sx = 1f, sz = 0f, vx = -0.31f },
            };
            foreach (var w in ws) { w.x = w.sx; w.z = w.sz; }
            float closest = float.MaxValue;
            Run(new CrowdAvoid(), ws, 6f, _ => closest = Math.Min(closest, MinPair(ws)));
            Assert.Greater(closest, CrowdAvoid.Personal * 0.5f, "nobody walks through anybody");
            Assert.Greater(ws[0].x, 0.5f, "and both got past");
            Assert.Less(ws[1].x, -0.5f);
        }

        [Test]
        public void ANeighbourCountsOnceWhateverCellsTheyShare()
        {
            // Two of the nine cells round someone can land in one bucket of the grid: the push must not count anyone twice.
            for (int k = 0; k < 400; k++)
            {
                float x = k * 0.137f, z = k * 0.091f;
                var av = new CrowdAvoid();
                av.Add(1, x, z, true, 1f, 0f);
                av.Add(2, x + 0.05f, z + 0.03f, false);
                av.Build();
                av.Push(0, out float px, out float pz);
                float over = CrowdAvoid.Personal - Hyp(0.05f, 0.03f);
                Assert.LessOrEqual(Hyp(px, pz), over * 1.01f, $"at {x}, {z}");
            }
        }

        [Test]
        public void TheOffsetSettlesTheSameAtAnyFrameRate()
        {
            // Closed like the view's loop: the push shrinks as the offset clears the overlap.
            float At(int fps)
            {
                float ox = 0f, oz = 0f, dt = 1f / fps;
                for (int i = 0; i < fps / 4; i++) CrowdAvoid.Ease(ref ox, ref oz, 0.05f - ox, 0f, dt);
                return ox;
            }
            Assert.AreEqual(At(30), At(60), 0.003f);
        }

        [Test]
        public void OffsetsFadeBackWhenNobodyIsNear()
        {
            float ox = 0.2f, oz = 0.1f;
            for (int i = 0; i < 300; i++) CrowdAvoid.Ease(ref ox, ref oz, 0f, 0f, 1f / 30f);
            Assert.Less(Hyp(ox, oz), 0.01);
        }

        [Test]
        public void ATownsWorthOfPeopleCostsNothingToCheckAndAllocatesNothing()
        {
            var av = new CrowdAvoid();
            var rng = new Random(7);
            var xs = new float[300]; var zs = new float[300];
            for (int i = 0; i < 300; i++) { xs[i] = (float)rng.NextDouble() * 5f; zs[i] = (float)rng.NextDouble() * 4f; }
            void Frame()
            {
                av.Clear();
                for (int i = 0; i < 300; i++) av.Add(i, xs[i], zs[i], i % 2 == 0, 1f, 0f);
                av.Build();
                for (int i = 0; i < 300; i++) av.Push(i, out _, out _);
            }
            Frame(); Frame();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int f = 0; f < 200; f++) Frame();
            long after = GC.GetAllocatedBytesForCurrentThread();
            sw.Stop();
            Assert.AreEqual(before, after, "no allocation per frame");
            Assert.Less(sw.Elapsed.TotalMilliseconds / 200.0, 1.0, "under a millisecond a frame for 300 people");
        }

        [Test]
        public void ItIsTheSameEveryTime()
        {
            (float, float) Once()
            {
                var ws = new List<Walker>();
                for (int i = 0; i < 6; i++) ws.Add(new Walker { key = i, sx = -1f + 0.003f * i, sz = 0f, vx = 0.5f });
                foreach (var w in ws) { w.x = w.sx; w.z = w.sz; }
                Run(new CrowdAvoid(), ws, 2f, _ => { }, Solids);
                return (ws[3].x, ws[3].z);
            }
            Assert.AreEqual(Once(), Once());
        }

        /// <summary>polish-p9 Pass 4 (#441, the white wolf's crowd walked straight through the fire, 0.27 u from its middle): a walk that
        /// follows <see cref="CrowdAvoid.RoundFire"/> each step goes round the fire's ring, never inside it, and still reaches its spot;
        /// one that starts inside the ring (a bystander's slot) leaves it first.</summary>
        [Test]
        public void RoundFire_AWalkAcrossTheFireGoesRoundTheRing_AndArrives()
        {
            const float r = 0.42f, speed = 0.3f, dt = 0.02f;
            foreach (var (px, pz, tx, tz) in new[] { (-0.7f, 0.02f, 0.65f, 0f), (0.1f, -0.8f, -0.05f, 0.7f), (0.2f, 0.05f, -0.6f, 0f), (0.6f, 0.6f, -0.5f, -0.55f), (-0.9f, 0.5f, -0.5f, 0.9f) })
            {
                float x = px, z = pz, min = float.MaxValue; bool startedInside = MathF.Sqrt(x * x + z * z) < r, outside = !startedInside;
                int steps = 0;
                for (; steps < 2000; steps++)
                {
                    float gx = tx, gz = tz;
                    if (CrowdAvoid.RoundFire(x, z, tx, tz, 0f, 0f, r, out float wx, out float wz)) { gx = wx; gz = wz; }
                    float dx = gx - x, dz = gz - z, d = MathF.Sqrt(dx * dx + dz * dz);
                    if (MathF.Sqrt((tx - x) * (tx - x) + (tz - z) * (tz - z)) < 0.005f) break;
                    float s = MathF.Min(d, speed * dt);
                    if (d > 1e-6f) { x += dx / d * s; z += dz / d * s; }
                    float fd = MathF.Sqrt(x * x + z * z);
                    if (fd >= r) outside = true;
                    if (outside) min = MathF.Min(min, fd);
                }
                Assert.Less(steps, 2000, $"from ({px}, {pz}) it reaches ({tx}, {tz})");
                Assert.GreaterOrEqual(min, r - 0.01f, $"from ({px}, {pz}): never back inside the fire's ring once out of it (nearest {min:0.000})");
            }
            Assert.IsFalse(CrowdAvoid.RoundFire(-0.7f, 0.6f, 0.7f, 0.6f, 0f, 0f, r, out _, out _), "a way clear of the ring is walked straight");
        }

        /// <summary>Tester 2026-12-07: a point inside a building's body box is pushed out to its rim along the ray from the middle, turned
        /// boxes too; outside it nothing moves, and the push is continuous (a doll easing across never jumps more than its step, but near the middle).</summary>
        [Test]
        public void KeepOutBox_PushesOutToTheRim_AlongTheRay()
        {
            foreach (float yaw in new[] { 0f, 37f, -120f })
            {
                float r = yaw * (float)Math.PI / 180f, c = (float)Math.Cos(r), s = (float)Math.Sin(r);
                (float x, float z) W(float u, float v) => (0.5f + u * c + v * s, -0.2f - u * s + v * c); // box-local to the box's frame
                var (ox, oz) = W(0.15f, 0.05f);
                float x = ox, z = oz;
                Assert.IsTrue(CrowdAvoid.KeepOutBox(ref x, ref z, 0.5f, -0.2f, 0.2f, 0.12f, yaw), "inside: pushed");
                var (ex, ez) = W(0.2f, 0.2f / 3f); // the ray (3, 1) meets the right side
                Assert.AreEqual(ex, x, 1e-4f, $"yaw {yaw}"); Assert.AreEqual(ez, z, 1e-4f, $"yaw {yaw}");
                var (fx, fz) = W(0.05f, 0.1f); // the ray (1, 2) meets the back
                x = fx; z = fz;
                CrowdAvoid.KeepOutBox(ref x, ref z, 0.5f, -0.2f, 0.2f, 0.12f, yaw);
                var (gx, gz) = W(0.06f, 0.12f);
                Assert.AreEqual(gx, x, 1e-4f); Assert.AreEqual(gz, z, 1e-4f);
                var (hx, hz) = W(0.21f, 0f);
                x = hx; z = hz;
                Assert.IsFalse(CrowdAvoid.KeepOutBox(ref x, ref z, 0.5f, -0.2f, 0.2f, 0.12f, yaw), "outside: left alone");
                Assert.AreEqual(hx, x); Assert.AreEqual(hz, z);
                x = 0.5f; z = -0.2f;
                CrowdAvoid.KeepOutBox(ref x, ref z, 0.5f, -0.2f, 0.2f, 0.12f, yaw);
                var (mx, mz) = W(0f, -0.12f);
                Assert.AreEqual(mx, x, 1e-4f, "the very middle: out of the front"); Assert.AreEqual(mz, z, 1e-4f);
            }
            // continuous: a point eased across the box off its middle line moves along the rim in small steps
            float px = float.NaN, pz = 0f, worst = 0f;
            for (int i = 0; i <= 200; i++)
            {
                float x = -0.25f + i * 0.0025f, z = 0.04f;
                CrowdAvoid.KeepOutBox(ref x, ref z, 0f, 0f, 0.2f, 0.12f, 0f);
                if (!float.IsNaN(px)) worst = Math.Max(worst, Hyp(x - px, z - pz));
                px = x; pz = z;
            }
            Assert.Less(worst, 0.06f, "no jump across the body while crossing off its middle");
        }
    }
}
