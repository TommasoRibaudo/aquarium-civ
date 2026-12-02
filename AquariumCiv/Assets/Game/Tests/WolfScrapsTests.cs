using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using NUnit.Framework;
using Terrain = AquariumCiv.Sim.Settle.Terrain;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #442 / #443 (animation-specs B22, B23): the wolves' plans as the planner checks them (<see cref="WolfScraps"/>), pure, because
    /// AnimBench has no quadrupeds: the thief's way to the rack (outside the tent ring, 0.3 u from everyone, the rack at the camp's edge
    /// the one point inside the firelight), the thorn ring and the stake, the grey wolf's spot by the pile (0.2 u from it, 1.3 u from the fire
    /// at first, nearer over a year, never nearer than 1.0 u), the trailing wolf (it walks the hunters' way 1.0 u behind, stops when they stop,
    /// never nearer than 0.6 u), the ravens' kill's drive-off (the hunters stop 0.6 u off, the wolf backs off 0.5 u and goes, 0.3 u from
    /// every hunter all the way), and the sim's side (no thief in a town: its racks go, #878; the answers counted for the view; the cheats).
    /// </summary>
    public class WolfScrapsTests
    {
        static WolfGround Fire() => new WolfGround { fireX = 0f, fireZ = 0f };

        /// <summary>A camp: tents at 0.45 u round the fire (each with its ring), the den off at (2, 2).</summary>
        static WolfGround Camp()
        {
            var g = Fire();
            foreach (float deg in new[] { 200f, 260f, 320f })
            {
                float a = deg * MathF.PI / 180f;
                g.ring.Add(MathF.Cos(a) * 0.45f); g.ring.Add(MathF.Sin(a) * 0.45f); g.ring.Add(0.15f + WolfRules.TentPad);
            }
            return g;
        }

        static float D(float ax, float az, float bx, float bz) => Terrain.Dist(ax, az, bx, bz);

        // ================================================================ B22.a the thief
        [Test]
        public void Thief_ComesOutOfTheDark_ToTheRacksFarSide_NeverInTheTentRing_Never0_3FromAnyone()
        {
            var g = Camp();
            float rx = 0.62f * MathF.Cos(1.449f), rz = 0.62f * MathF.Sin(1.449f); // FishRackSpot.Distance, the first gap
            var people = new List<float> { 0.3f, 0f, -0.2f, 0.25f, 0.1f, 0.3f }; // round the fire
            var p = WolfScraps.Thief(g, rx, rz, 2f, 2f, people);
            Assert.IsTrue(p.ok, p.why);
            Assert.AreEqual(WolfScraps.GrabGap, D(p.gx, p.gz, rx, rz), 1e-3f, "it snaps the strip at the rack");
            Assert.Greater(D(p.gx, p.gz, 0f, 0f), D(rx, rz, 0f, 0f), "on the far side from the fire");
            Assert.GreaterOrEqual(D(p.sx, p.sz, 0f, 0f), WolfRules.FirelightEdge, "it comes out of the dark");
            Assert.GreaterOrEqual(D(p.ox, p.oz, 0f, 0f), WolfRules.FirelightEdge, "and goes back into it");
            foreach (var (x, z) in p.Points())
            {
                Assert.IsFalse(WolfRules.InTentRing(x, z, g.ring), $"({x:0.00},{z:0.00}) among the tents");
                Assert.IsFalse(WolfRules.NearPerson(x, z, people), $"({x:0.00},{z:0.00}) within 0.3 u of someone");
                Assert.IsTrue(WolfRules.OnLand(x, z));
            }
            // two stops on the way in, in order
            Assert.Less(D(p.sx, p.sz, p.ax, p.az), D(p.sx, p.sz, p.bx, p.bz));
            Assert.Less(D(p.sx, p.sz, p.bx, p.bz), D(p.sx, p.sz, p.gx, p.gz));
        }

        [Test]
        public void Thief_SomeoneStandsBehindTheRack_ItTurnsRound_OrDoesNotCome()
        {
            var g = Camp();
            float rx = 0f, rz = 0.62f;
            var behind = new List<float> { 0f, 0.82f }; // right where it would grab
            var p = WolfScraps.Thief(g, rx, rz, 0f, 2.5f, behind);
            if (p.ok) foreach (var (x, z) in p.Points()) Assert.IsFalse(WolfRules.NearPerson(x, z, behind), "never within 0.3 u");
            // tents all round the rack: no way in
            var shut = Fire();
            for (int k = 0; k < 12; k++) { float a = k * MathF.PI / 6f; shut.ring.Add(rx + MathF.Cos(a) * 0.3f); shut.ring.Add(rz + MathF.Sin(a) * 0.3f); shut.ring.Add(0.2f); }
            Assert.IsFalse(WolfScraps.Thief(shut, rx, rz, 0f, 2.5f, null).ok, "no clear way: no scene");
        }

        // ================================================================ B22.b the answers
        [Test]
        public void ThornRing_SixBundlesRoundTheRack_TheStakeOnTheFireSide_LitAtNight()
        {
            var ring = WolfScraps.ThornRing(0f, 0f, 0f, 0.62f);
            Assert.AreEqual(WolfScraps.ThornBundles, ring.Count);
            foreach (var (x, z) in ring) Assert.AreEqual(WolfScraps.ThornRadius, D(x, z, 0f, 0.62f), 1e-4f);
            var st = WolfScraps.TorchStake(0f, 0f, 0f, 0.62f);
            Assert.Less(D(st.x, st.z, 0f, 0f), 0.62f, "on the camp's side of the rack");
            Assert.IsTrue(WolfScraps.TorchLit(21f)); Assert.IsTrue(WolfScraps.TorchLit(2f)); Assert.IsFalse(WolfScraps.TorchLit(12f));
        }

        // ================================================================ B22.c the grey wolf at the bone spot
        [Test]
        public void GreyWolf_Lies0_2FromThePile_NeverNearerTheFireThan1_0_Never0_3FromAnyone_OutsideTheTents()
        {
            var g = Camp();
            var pile = (x: 0.15f, z: 1.12f);
            foreach (float lieR in new[] { 1.3f, 1.15f, 1.0f, 0.8f })
            {
                float lx = 0.3f * lieR / 1.3f, lz = lieR;
                var people = new List<float> { 0.1f, 0.35f, -0.25f, 0.2f };
                Assert.IsTrue(WolfScraps.LieSpot(g, pile.x, pile.z, lx, lz, 2f, 2.5f, people, out float x, out float z));
                Assert.GreaterOrEqual(D(x, z, 0f, 0f), WolfRules.FirelightEdge - 1e-4f, $"lie {lieR}: never nearer than the firelight's edge");
                Assert.AreEqual(WolfScraps.LieFromPile, D(x, z, pile.x, pile.z), 0.05f, "0.2 u from the pile");
                Assert.IsFalse(WolfRules.InTentRing(x, z, g.ring));
                Assert.IsFalse(WolfRules.NearPerson(x, z, people));
            }
            // a kid who walks right up to its spot: it lies elsewhere or stays in the trees
            var kid = new List<float> { 0.3f, 1.25f };
            if (WolfScraps.LieSpot(g, pile.x, pile.z, 0.3f, 1.3f, 2f, 2.5f, kid, out float kx, out float kz)) Assert.IsFalse(WolfRules.NearPerson(kx, kz, kid));
            Assert.Greater(WolfScraps.StaySeconds(1f), WolfScraps.StaySeconds(0f), "it stays longer each visit over the year");
        }

        [Test]
        public void GreyWolf_TheSim_1_3AtFirst_NearerOverAYear_Never1_0Past_BoneSpotOutsideTheRing()
        {
            var sim = WolfPackTests.Pack();
            Assert.IsTrue(sim.DebugScrapsPath());
            Assert.IsTrue(sim.GreyWolfAtBoneSpot);
            Assert.AreEqual(1.3f, sim.GreyWolfFromFire, 1e-4f);
            Assert.IsTrue(sim.WolfBoneSpot(out float bx, out float bz));
            var g = sim.WolfGroundNow();
            Assert.IsFalse(WolfRules.InTentRing(bx, bz, g.ring), "the bone spot outside the tent ring");
            Assert.GreaterOrEqual(D(bx, bz, g.fireX, g.fireZ), 1.0f, ">= 1.0 u from the fire");
            float last = sim.GreyWolfFromFire;
            sim.DebugWolvesBold();
            for (int m = 0; m < 24; m++)
            {
                sim.State.month++;
                float now = sim.GreyWolfFromFire;
                Assert.LessOrEqual(now, last + 1e-5f, "never farther again");
                Assert.GreaterOrEqual(now, WolfRules.FirelightEdge - 1e-5f, "never nearer than the light's edge");
                last = now;
            }
            Assert.AreEqual(WolfRules.FirelightEdge, last, 1e-4f, "1.0 u after a year");
            Assert.IsTrue(sim.GreyWolfSpot(new List<float>(), out float gx, out float gz));
            Assert.GreaterOrEqual(D(gx, gz, g.fireX, g.fireZ), WolfRules.FirelightEdge - 1e-4f);
        }

        // ================================================================ B23.a the trailing wolf
        static List<float> Walk(float x0, float z0, float x1, float z1, int n)
        {
            var r = new List<float>();
            for (int i = 0; i <= n; i++) { float k = i / (float)n; r.Add(x0 + (x1 - x0) * k); r.Add(z0 + (z1 - z0) * k); }
            return r;
        }

        [Test]
        public void Trail_WalksTheHuntersWay_1_0Behind_StopsWhenTheyStop_Never0_6Nearer()
        {
            var path = Walk(0f, 0f, 0f, 3f, 60);
            var p = WolfScraps.TrailPoint(path, 1.0f);
            Assert.AreEqual(0f, p.x, 1e-4f); Assert.AreEqual(2.0f, p.z, 1e-3f, "1.0 u behind the last hunter, on their way");
            // they stop: the trace stops growing, so does the wolf
            var same = WolfScraps.TrailPoint(path, 1.0f);
            Assert.AreEqual(p.z, same.z, 1e-6f);
            // a bend: still the arc length along their way
            var bend = Walk(0f, 0f, 0f, 1f, 20); bend.AddRange(Walk(0f, 1f, 1f, 1f, 20));
            var b = WolfScraps.TrailPoint(bend, 1.5f);
            Assert.AreEqual(0f, b.x, 1e-3f); Assert.AreEqual(0.5f, b.z, 1e-3f);
            // a short way: the start
            var s = WolfScraps.TrailPoint(Walk(0f, 0f, 0f, 0.2f, 4), 1f);
            Assert.AreEqual(0f, s.z, 1e-6f);
            Assert.AreEqual(1.0f, WolfScraps.TrailBehind(1.0f));
            Assert.AreEqual(WolfScraps.TrailFloor, WolfScraps.TrailBehind(0.2f), "never nearer than 0.6 u");
            // the check: nearer a hunter than the gap, inside the firelight, or among the tents is refused
            var g = Camp();
            var hunters = new List<float> { 0f, 3f };
            Assert.IsTrue(WolfScraps.TrailOk(0f, 2.0f, g, hunters, 1.0f, null));
            Assert.IsFalse(WolfScraps.TrailOk(0f, 2.2f, g, hunters, 1.0f, null), "nearer than the trail distance");
            Assert.IsFalse(WolfScraps.TrailOk(0f, 0.5f, g, hunters, 1.0f, null), "inside the firelight");
        }

        /// <summary>Pass 2 (#443, c7fb42eb's clip): the trailing wolf waited the whole stalk (the trace zigzagged between hunters), then stood
        /// still while the hunters walked back into it (nearest 0.13 u, 532 rule breaks). Walks WolfTrailView's own steps (TrailSpot,
        /// GiveWay, StepToward) over a stalk out of the camp with two jittering hunters, a stop, and the walk home straight over the wolf.</summary>
        [Test]
        public void Trail_FallsInEarly_AndGivesWayWhenTheHuntersComeBack_Never0_3Near()
        {
            var g = Camp();
            var others = new List<float> { 0.3f, 0f, -0.25f, -0.1f };
            var trace = new List<float>(); var hunters = new List<float>();
            float wx = 0f, wz = 0f; bool placed = false; int placedAt = -1, frames = 0;
            float minPeople = float.MaxValue, minFireTrailing = float.MaxValue;
            const float dt = 0.05f, behind = 1.0f, den = 3f;
            (float x, float z) Hunter(int i, int f)
            {
                // out to (0, 3.0) in 300 frames, a 60-frame stop, then home to (0, 0.35) along the same way in 300 frames
                float t = f < 300 ? f / 300f : f < 360 ? 1f : 1f - (f - 360) / 300f;
                float z = 0.35f + t * 2.65f, side = (i == 0 ? 0.1f : -0.1f) + 0.06f * MathF.Sin(f * 0.9f + i * 2f);
                return (side, z);
            }
            for (int f = 0; f < 660; f++, frames++)
            {
                hunters.Clear();
                for (int i = 0; i < 2; i++) { var h = Hunter(i, f); hunters.Add(h.x); hunters.Add(h.z); }
                float mx = (hunters[0] + hunters[2]) / 2f, mz = (hunters[1] + hunters[3]) / 2f;
                int n = trace.Count / 2;
                if (n == 0 || D(trace[(n - 1) * 2], trace[(n - 1) * 2 + 1], mx, mz) > 0.03f) { trace.Add(mx); trace.Add(mz); }
                bool spot = WolfScraps.TrailSpot(trace, g, hunters, behind, others, out float tx, out float tz);
                if (!placed)
                {
                    if (!spot) continue;
                    placed = true; placedAt = f; wx = tx; wz = tz;
                }
                else
                {
                    float step = WolfScraps.TrailTrot * dt;
                    if (WolfScraps.GiveWay(wx, wz, den, den, step * 1.4f, g, hunters, null, out float gx, out float gz, behind) && !WolfRules.NearPerson(gx, gz, others)) { wx = gx; wz = gz; }
                    else if (WolfScraps.GiveWay(wx, wz, den, den, step * 1.4f, g, hunters, others, out gx, out gz)) { wx = gx; wz = gz; }
                    else if (spot && WolfScraps.StepToward(wx, wz, tx, tz, step, g, hunters, behind, others, out float sx, out float sz)) { wx = sx; wz = sz; }
                }
                minPeople = MathF.Min(minPeople, WolfScraps.NearestPerson(wx, wz, hunters, others));
                Assert.IsFalse(WolfRules.InTentRing(wx, wz, g.ring), $"frame {f}: among the tents");
                Assert.IsTrue(WolfRules.OnLand(wx, wz), $"frame {f}: off the land");
                if (f < 300) minFireTrailing = MathF.Min(minFireTrailing, D(wx, wz, g.fireX, g.fireZ));
            }
            Assert.IsTrue(placed, "the wolf fell in behind the hunters");
            Assert.Less(placedAt, 200, "it falls in during the stalk, not after it (it waited the whole stalk)");
            Assert.GreaterOrEqual(minPeople, WolfRules.PersonGap, "never within 0.3 u of anyone, even when the hunters walk home over it");
            Assert.GreaterOrEqual(minFireTrailing, WolfRules.FirelightEdge - 1e-3f, "out of the firelight while it trails");
        }

        [Test]
        public void Trail_TheSim_1_0_ThenCloserOnTheScrapsPath_To0_6()
        {
            var sim = WolfPackTests.Pack();
            Assert.IsTrue(sim.DebugTrailReady());
            Assert.AreEqual(1.0f, sim.WolfTrailDistance, 1e-5f);
            sim.DebugScrapsPath(); sim.DebugWolvesBold();
            Assert.AreEqual(0.6f, sim.WolfTrailDistance, 1e-4f);
            Assert.GreaterOrEqual(WolfScraps.TrailBehind(sim.WolfTrailDistance), WolfScraps.TrailFloor);
        }

        /// <summary>polish-p9 Pass 4 (#443, live: nearest hunter 0.76-0.79 u, a zig-zag to the bundle, the hunt over 0.14 u short of it).
        /// The whole deer hunt as WolfTrailView plays it, through <see cref="WolfScraps.TrailWalk"/>: three hunters stalk out of the camp at a
        /// walk, stop at the kill, the pole runner runs back to the fire and out again (0.55 u/s, straight down their way and at the wolf),
        /// they tie it, and carry it home slowly; the bundle stays at the kill. The wolf trails at 1.0 u and never nearer, waits aside after
        /// the shot, takes the bundle once they have gone (well before they are home plus 15 s), and its way is smooth (no step turns more than
        /// the cap allows, no lateral zig-zag).</summary>
        [Test]
        public void Trail_Pass4_Smooth_NeverInside1_0_TakesTheBundleAtTheKill()
        {
            var g = Camp();
            var others = new List<float> { 0.35f, 0.1f, -0.3f, -0.15f };
            const float dt = 1f / 30f, behind = 1.0f, walk = 0.28f, run = 0.55f, carry = 0.2f, denX = 2.4f, denZ = 3.2f;
            float killX = 0.7f, killZ = 3.0f, fireX = 0f, fireZ = 0.3f;
            var hx = new float[3]; var hz = new float[3];
            for (int i = 0; i < 3; i++) { hx[i] = -0.12f + 0.12f * i; hz[i] = 0.45f; }
            // the script: (phase end in seconds)
            float tOut = D(0f, 0.45f, killX, killZ) / walk, tStop = tOut + 4f, tRunOut = tStop + D(killX, killZ, fireX, fireZ) / run, tPole = tRunOut + 1f,
                  tRunBack = tPole + D(killX, killZ, fireX, fireZ) / run, tTie = tRunBack + 3f, tHome = tTie + D(killX, killZ, 0f, 0.55f) / carry, tEnd = tHome + 15f;
            void Toward(int i, float tx, float tz, float speed)
            {
                float dx = tx - hx[i], dz = tz - hz[i], d = MathF.Sqrt(dx * dx + dz * dz), s = MathF.Min(d, speed * dt);
                if (d > 1e-5f) { hx[i] += dx / d * s; hz[i] += dz / d * s; }
            }
            var trace = new List<float>(); var hunters = new List<float>();
            var w = new WolfScraps.TrailWalk();
            bool placed = false, aside = false, toBundle = false, taken = false; float toBundleT = -1f, asideX = 0f, asideZ = 0f, takenAt = -1f, lastH = float.NaN;
            float minTrail = float.MaxValue, minAll = float.MaxValue, maxTurn = 0f; int zig = 0; float segTurn = 0f, prevSeg = 0f, segStart = 0f;
            int frames = (int)(tEnd / dt);
            for (int f = 0; f < frames; f++)
            {
                float t = f * dt;
                for (int i = 0; i < 3; i++)
                {
                    float jx = 0.04f * MathF.Sin(t * 2.3f + i * 2f), ox = killX - 0.12f + 0.12f * i + jx;
                    if (t < tOut) Toward(i, ox, killZ, walk);
                    else if (t < tStop) { }
                    else if (i == 1 && t < tRunOut) Toward(i, fireX, fireZ, run);
                    else if (i == 1 && t < tPole) { }
                    else if (i == 1 && t < tRunBack) Toward(i, killX, killZ - 0.12f, run);
                    else if (t < tTie) { }
                    else if (t < tHome) Toward(i, -0.12f + 0.12f * i, 0.55f, carry);
                }
                hunters.Clear(); for (int i = 0; i < 3; i++) { hunters.Add(hx[i]); hunters.Add(hz[i]); }
                float mx = (hx[0] + hx[1] + hx[2]) / 3f, mz = (hz[0] + hz[1] + hz[2]) / 3f;
                int n = trace.Count / 2;
                if (!aside && (n == 0 || D(trace[(n - 1) * 2], trace[(n - 1) * 2 + 1], mx, mz) > 0.03f)) { trace.Add(mx); trace.Add(mz); }
                bool spot = WolfScraps.TrailSpot(trace, g, hunters, behind, others, out float tx, out float tz);
                if (!placed) { if (!spot) continue; placed = true; w.Place(tx, tz, mx, mz); continue; }
                if (taken) break;
                bool bundleDown = t >= tTie;
                if (!aside && t >= tStop) { aside = true; WolfScraps.TrailAside(g, killX, killZ, fireX, fireZ, w.x, w.z, behind, hunters, others, out asideX, out asideZ); }
                bool far = true; for (int i = 0; i < 3; i++) if (D(hx[i], hz[i], killX, killZ) < behind + 0.25f) far = false;
                if (bundleDown && far && !toBundle) { toBundle = true; toBundleT = t; }
                bool hasAim = spot; float ax = tx, az = tz, cruise = WolfScraps.TrailTrot, gap = behind;
                if (aside) { hasAim = true; ax = asideX; az = asideZ; }
                if (toBundle)
                {
                    gap = WolfRules.PersonGap;
                    hasAim = t - toBundleT >= WolfScraps.BundleWait && WolfScraps.BundleSpot(g, killX, killZ, w.x, w.z, hunters, others, out ax, out az);
                    if (hasAim && D(w.x, w.z, ax, az) < WolfScraps.BundleArrive) { taken = true; takenAt = t; }
                }
                float px = w.x, pz = w.z;
                w.Step(dt, hasAim, ax, az, cruise, gap, g, hunters, others, toBundle ? 0.3f : WolfScraps.TrailSmooth);
                float near = WolfScraps.NearestPerson(w.x, w.z, hunters, null);
                if (!toBundle) minTrail = MathF.Min(minTrail, near);
                minAll = MathF.Min(minAll, WolfScraps.NearestPerson(w.x, w.z, hunters, others));
                Assert.IsTrue(WolfRules.OnLand(w.x, w.z), $"t {t:0.00}: off the land");
                Assert.IsFalse(WolfRules.InTentRing(w.x, w.z, g.ring), $"t {t:0.00}: among the tents");
                if (w.Moved)
                {
                    float h = MathF.Atan2(w.x - px, w.z - pz);
                    if (!float.IsNaN(lastH))
                    {
                        float d = h - lastH; while (d > MathF.PI) d -= 2f * MathF.PI; while (d < -MathF.PI) d += 2f * MathF.PI;
                        maxTurn = MathF.Max(maxTurn, MathF.Abs(d) * 180f / MathF.PI);
                        // the zig-zag: a turn of 15 degrees or more one way, then 15 or more back, inside a second
                        if (MathF.Sign(d) != MathF.Sign(segTurn) && MathF.Abs(d) > 1e-4f)
                        {
                            if (MathF.Abs(segTurn) * 180f / MathF.PI >= 15f && MathF.Abs(prevSeg) * 180f / MathF.PI >= 15f && t - segStart < 1f) zig++;
                            if (MathF.Abs(segTurn) * 180f / MathF.PI >= 2f) { prevSeg = segTurn; segStart = t; }
                            segTurn = 0f;
                        }
                        segTurn += d;
                    }
                    lastH = h;
                }
                else lastH = float.NaN; // it stood (and turned in place): the next step starts a new line
            }
            TestContext.WriteLine($"nearest a hunter while trailing {minTrail:0.000}, anyone {minAll:0.000}, max turn a frame {maxTurn:0.0} deg, zig-zags {zig}, bundle taken at {takenAt:0.0} s (they are home at {tHome:0.0} s)");
            Assert.IsTrue(placed, "it fell in behind them");
            Assert.GreaterOrEqual(minTrail, behind - 1e-3f, "never nearer a hunter than the trail distance while it trails");
            Assert.GreaterOrEqual(minAll, WolfRules.PersonGap, "never within 0.3 u of anyone");
            Assert.LessOrEqual(maxTurn, 2f * WolfScraps.TrailTurn * dt + 0.5f, "no step turns more than the cap (twice the trail's while it gives way)");
            Assert.LessOrEqual(zig, 1, "no lateral zig-zag");
            Assert.IsTrue(taken, "it reached the bundle at the kill and took it");
            Assert.Less(takenAt, tEnd, "in the scene's time");
        }

        // ================================================================ B23.b the ravens' kill: take it
        [Test]
        public void TakeIt_HuntersStop0_6Off_TheWolfBacksOff0_5AndGoes_0_3FromEveryHunterAllTheWay()
        {
            var g = Camp();
            var from = new List<float> { 0.2f, 0.9f, 0.35f, 0.95f, 0.05f, 0.95f };
            float wx = 0.3f, wz = 2.4f;
            var p = WolfScraps.TakeIt(g, wx, wz, from, 1.5f, 3.2f);
            Assert.IsTrue(p.ok, p.why);
            for (int i = 0; i < 3; i++) Assert.GreaterOrEqual(D(p.stopX[i], p.stopZ[i], wx, wz), WolfScraps.ShoutAt - 1e-3f, "they stop 0.6 u off");
            Assert.AreEqual(WolfScraps.BackOff, D(p.bx, p.bz, wx, wz), 0.02f, "it backs off 0.5 u");
            var stops = new List<float>(); for (int i = 0; i < 3; i++) { stops.Add(p.stopX[i]); stops.Add(p.stopZ[i]); }
            foreach (var (x, z) in WolfScraps.KillPoints(p))
            {
                Assert.IsFalse(WolfRules.NearPerson(x, z, stops), "no wolf touches anyone");
                Assert.IsFalse(WolfRules.InTentRing(x, z, g.ring));
            }
            Assert.Greater(D(p.ax, p.az, p.stopX[0], p.stopZ[0]), D(p.bx, p.bz, p.stopX[0], p.stopZ[0]), "and goes, away from them");
        }

        // ================================================================ the sim's side
        [Test]
        public void Town_NoRack_NoThief()
        {
            var sim = WolfPackTests.Pack();
            Assert.IsTrue(sim.RackStands);
            sim.State.era = Era.Town;
            Assert.IsFalse(sim.RackStands, "owner 2026-12-01: the town's racks go (#878)");
            Assert.IsFalse(sim.DebugMeatThiefNow(), "the thief only targets a rack");
            sim.DebugWolvesBold();
            int t0 = sim.WolfThefts;
            for (int m = 0; m < 3 * 12; m++) { sim.State.food = sim.FoodCap; sim.Step(); }
            Assert.AreEqual(t0, sim.WolfThefts, "no theft in a town");
            Assert.IsNull(sim.DebugThiefChoiceNow());
        }

        [Test]
        public void Answers_Counted_ForTheView_AndTheCheatAsksAgain()
        {
            var sim = WolfPackTests.Pack(7, new SimConfig { ecology = true, dilemmas = true });
            WolfPackTests.OnlyLifeChoices(sim);
            var d = sim.DebugThiefChoiceNow();
            Assert.IsNotNull(d, "a theft made and the choice asked");
            int a0 = sim.ThiefAnswers;
            Assert.IsTrue(sim.AnswerDilemma(d.id, 0, DilemmaPath.Card));
            Assert.AreEqual(a0 + 1, sim.ThiefAnswers);
            Assert.AreEqual(WolfWay.Chase, sim.WolfWayTaken);
            var again = sim.DebugThiefChoiceNow();
            Assert.IsNotNull(again, "the cheat asks it again");
            Assert.IsTrue(sim.AnswerDilemma(again.id, 1, DilemmaPath.Card));
            Assert.AreEqual(WolfWay.Scraps, sim.WolfWayTaken);
            // the kill
            var k = sim.DebugWolfKillNow();
            Assume.That(k, Is.Not.Null, "a kill to ask about");
            var kd = sim.DebugRaiseLifeChoice(LifeChoices.Kill);
            Assume.That(kd, Is.Not.Null, "the kill's choice can be asked");
            int k0 = sim.KillAnswers;
            Assert.IsTrue(sim.AnswerDilemma(kd.id, 0, DilemmaPath.Card));
            Assert.AreEqual(k0 + 1, sim.KillAnswers);
            Assert.IsTrue(sim.KillAnswerTaken);
            Assert.IsNotNull(sim.KillAnswered, "the kill the view plays the answer at");
        }

        [Test]
        public void LetThemDecide_BoldChiefsShare_TheWordsAreTheApprovedOnes()
        {
            CollectionAssert.AreEquivalent(new[] { "the brave", "the kind", "the dreamer", "the joker", "the singer", "the loud" }, LifeChoices.BoldTraits);
            Assert.AreEqual("to chase them off", LifeChoices.ThiefDef.options[0].label);
            Assert.AreEqual("to leave them the scraps", LifeChoices.ThiefDef.options[1].label);
            Assert.AreEqual("to take their meat", LifeChoices.KillDef.options[0].label);
            Assert.AreEqual("to leave it to them", LifeChoices.KillDef.options[1].label);
        }
    }
}
