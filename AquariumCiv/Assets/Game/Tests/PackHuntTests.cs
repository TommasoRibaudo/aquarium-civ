using System;
using System.Collections.Generic;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using NUnit.Framework;
using Terrain = AquariumCiv.Sim.Settle.Terrain;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #440 (animation-specs B20): the pack's hunt as a plan (<see cref="PackHuntPlan"/>) and its sight rule (<see cref="PackSight"/>),
    /// pure, because AnimBench has no quadrupeds: the timeline (trot in a line, the antic at 1.2 u, the 0.6 u rush, the pant and the trot
    /// back, the catch behind the cover, the wolves lying down after 20 s, the ravens within 5 s on their circle), the line-of-sight rule
    /// (with no cover the chase always misses), the tent-ring rule, and the sim's side (a kill counts toward the deer's floor; no chase at
    /// the floor; the cheat's catch and miss).
    /// </summary>
    public class PackHuntTests
    {
        const float G = 1f; // the land's height
        // the default camera's eye, box-local: in front of the box (low z), high up
        const float Ex = 0f, Ey = 6f, Ez = -6f;

        static WolfGround Fire() => new WolfGround { fireX = 0f, fireZ = 0f };

        static List<PackCover> OneTree() => new List<PackCover> { PackCover.Tree(1.8f, G, 2.3f, 0.16f, 101) };

        static bool OkSpot(float x, float z, WolfGround g) => WolfRules.OnLand(x, z) && !WolfRules.InTentRing(x, z, g.ring) && Terrain.Dist(x, z, g.fireX, g.fireZ) >= 1.2f;

        static PackHuntPlan Catch(WolfGround g, out float kx, out float kz)
        {
            var covers = OneTree();
            Assert.IsTrue(PackSight.FindKillSpot(Ex, Ey, Ez, 1.9f, 2.8f, PackHuntPlan.KillReach, covers, (x, z) => OkSpot(x, z, g), out kx, out kz, out float yaw, out int by), "the tree hides a spot");
            var p = PackHuntPlan.Make(1.5f, 1.5f, 2.5f, 2.8f, true, true, kx, kz, yaw, 3, g, 7, out string why);
            Assert.IsNotNull(p, why);
            return p;
        }

        static PackHuntPlan Miss(WolfGround g)
        {
            var p = PackHuntPlan.Make(1.5f, 1.5f, 2.5f, 2.8f, false, false, 0f, 0f, 0f, 3, g, 7, out string why);
            Assert.IsNotNull(p, why);
            return p;
        }

        static float Dist(PackWolfPose a, float x, float z) => Terrain.Dist(a.x, a.z, x, z);

        // ================================================================ the timeline
        [Test]
        public void Approach_ThreeWolvesTrotInALine_ThenStopAt1_2FromTheHerd_HeadsLow1s()
        {
            var p = Miss(Fire());
            Assert.AreEqual(3, p.wolves);
            float t = 2f;
            var w0 = p.Wolf(0, t); var w1 = p.Wolf(1, t); var w2 = p.Wolf(2, t);
            Assert.AreEqual(PackAct.Trot, w0.act);
            Assert.AreEqual(PackHuntPlan.Spacing, Terrain.Dist(w0.x, w0.z, w1.x, w1.z), 0.005f, "0.12 u apart");
            Assert.AreEqual(PackHuntPlan.Spacing, Terrain.Dist(w1.x, w1.z, w2.x, w2.z), 0.005f);
            // the trot's speed
            var w0b = p.Wolf(0, t + 1f);
            Assert.AreEqual(PackHuntPlan.TrotSpeed, Terrain.Dist(w0.x, w0.z, w0b.x, w0b.z), 0.005f);
            // the antic
            var a = p.Wolf(0, p.tAntic + 0.01f);
            Assert.AreEqual(PackAct.Stand, a.act);
            Assert.AreEqual(1.2f, Dist(a, p.herdX, p.herdZ), 0.01f, "the deer look up at 1.2 u");
            var a2 = p.Wolf(0, p.tRush - 0.01f);
            Assert.AreEqual(PackAct.Stand, a2.act);
            Assert.Less(Terrain.Dist(a.x, a.z, a2.x, a2.z), 1e-3f, "still for the antic");
            Assert.AreEqual(PackHuntPlan.AnticSeconds, p.tRush - p.tAntic, 1e-4f);
        }

        [Test]
        public void TheTest_TheWolvesRush0_6At1_6PerSecond()
        {
            var p = Miss(Fire());
            var r0 = p.Wolf(0, p.tRush); var r1 = p.Wolf(0, p.tRushEnd);
            Assert.AreEqual(PackHuntPlan.RushLen, Terrain.Dist(r0.x, r0.z, r1.x, r1.z), 0.01f, "a 0.6 u rush");
            Assert.AreEqual(PackHuntPlan.RushLen / PackHuntPlan.RushSpeed, p.tRushEnd - p.tRush, 1e-4f);
            Assert.AreEqual(PackAct.Rush, p.Wolf(0, (p.tRush + p.tRushEnd) * 0.5f).act);
        }

        [Test]
        public void Miss_TheWolvesSlowStopPant2s_ThenTrotBackIntoTheTrees()
        {
            var p = Miss(Fire());
            Assert.IsFalse(p.catches);
            Assert.IsFalse(p.Prey(p.tRush, out _), "a miss: the herd is the deer view's");
            Assert.AreEqual(PackAct.Slow, p.Wolf(0, p.tRushEnd + 0.05f).act);
            var s0 = p.Wolf(0, p.tSlowEnd + 0.01f); var s1 = p.Wolf(0, p.tPantEnd - 0.01f);
            Assert.AreEqual(PackAct.Pant, s0.act);
            Assert.AreEqual(PackHuntPlan.PantSeconds, p.tPantEnd - p.tSlowEnd, 1e-4f, "pants 2 s");
            Assert.Less(Terrain.Dist(s0.x, s0.z, s1.x, s1.z), 1e-3f, "stands while it pants");
            var b = p.Wolf(0, p.tPantEnd + 2f);
            Assert.AreEqual(PackAct.TrotBack, b.act);
            Assert.Greater(Dist(b, p.herdX, p.herdZ), Dist(s1, p.herdX, p.herdZ) + 0.3f, "back the way it came");
            Assert.AreEqual(PackAct.Gone, p.Wolf(0, p.tEnd + 0.01f).act, "gone into the trees: the pack's view draws it again");
            // the slow comes to a stop without a jump
            float prev = PackHuntPlan.RushSpeed;
            for (float t = p.tRushEnd; t < p.tSlowEnd; t += 0.02f)
            {
                var x0 = p.Wolf(0, t); var x1 = p.Wolf(0, t + 0.02f);
                float v = Terrain.Dist(x0.x, x0.z, x1.x, x1.z) / 0.02f;
                Assert.LessOrEqual(v, prev + 0.05f, "slows");
                prev = v;
            }
        }

        [Test]
        public void Catch_TheDoeLagsAndGoesDownAtTheHiddenSpot_TheWolvesRoundItOnTheFarSide_LieDownAfter20s()
        {
            var p = Catch(Fire(), out float kx, out float kz);
            Assert.IsTrue(p.catches);
            Assert.IsTrue(p.Prey(1f, out var g)); Assert.AreEqual(PreyAct.Graze, g.act);
            Assert.IsTrue(p.Prey(p.tAntic + 0.2f, out var al)); Assert.AreEqual(PreyAct.Alert, al.act, "heads up at the antic");
            Assert.IsTrue(p.Prey(p.tRush + 0.05f, out var lag)); Assert.AreEqual(PreyAct.Alert, lag.act, "it lags the herd's bolt");
            Assert.IsTrue(p.Prey(p.tRush + PackHuntPlan.PreyLag + 0.1f, out var bo)); Assert.AreEqual(PreyAct.Bolt, bo.act);
            Assert.LessOrEqual(p.preySpeed, QuadSpeeds.DeerBolt + 1e-3f, "no faster than a deer's bound");
            Assert.IsTrue(p.Prey(p.tDown + 0.01f, out var dn));
            Assert.AreEqual(PreyAct.Down, dn.act);
            Assert.AreEqual(0f, Terrain.Dist(dn.x, dn.z, kx, kz), 1e-3f, "down at the hidden spot");
            // the wolves reach it as it goes down, then stand round it beyond the carcass, heads down
            Assert.AreEqual(PackAct.Rush, p.Wolf(0, p.tDown - 0.05f).act);
            float ax = MathF.Sin(p.killYaw), az = MathF.Cos(p.killYaw);
            for (int i = 0; i < p.wolves; i++)
            {
                var w = p.Wolf(i, p.tDown + PackHuntPlan.SettleSeconds + 0.5f);
                Assert.AreEqual(PackAct.HeadsDown, w.act);
                Assert.AreEqual(PackHuntPlan.RingR, Dist(w, kx, kz), 0.005f);
                Assert.Greater((w.x - kx) * ax + (w.z - kz) * az, 0.05f, $"wolf {i} on the far side from the camera");
                Assert.AreEqual(PackAct.Lie, p.Wolf(i, p.tDown + PackHuntPlan.LieAfter + 0.1f).act, "lies down after 20 s");
            }
            Assert.AreEqual(PackAct.Gone, p.Wolf(0, p.tEnd + 0.01f).act);
            Assert.LessOrEqual(p.tRavens - p.tDown, 5f, "the ravens within 5 s");
        }

        [Test]
        public void Ravens_CircleR0_2At0_35Up4sACircle_ThenLandAndHopRoundTheKill()
        {
            const float kx = 1f, kz = 2f;
            int n = 3;
            Assert.IsFalse(PackHuntPlan.Raven(0, n, -0.1f, kx, kz, 7).visible, "not before they come");
            for (int i = 0; i < n; i++)
            {
                float t0 = PackHuntPlan.RavenArrive + 0.3f;
                var a = PackHuntPlan.Raven(i, n, t0, kx, kz, 7);
                Assert.IsTrue(a.flying);
                Assert.AreEqual(PackHuntPlan.RavenRadius, Terrain.Dist(a.x, a.z, kx, kz), 1e-3f, "r 0.2");
                Assert.AreEqual(PackHuntPlan.RavenHeight, a.y, 0.025f, "0.35 up");
                var b = PackHuntPlan.Raven(i, n, t0 + PackHuntPlan.RavenCircle, kx, kz, 7);
                Assert.Less(Terrain.Dist(a.x, a.z, b.x, b.z), 1e-3f, "a circle in 4 s");
                var h = PackHuntPlan.Raven(i, n, t0 + PackHuntPlan.RavenCircle * 0.5f, kx, kz, 7);
                Assert.Greater(Terrain.Dist(a.x, a.z, h.x, h.z), 0.35f, "half a circle away");
                // landed: on the ground round the kill, hopping on
                float land = PackHuntPlan.RavenArrive + PackHuntPlan.RavenCircles * PackHuntPlan.RavenCircle + PackHuntPlan.RavenLand;
                var seen = new HashSet<int>();
                for (float u = land + 0.01f; u < land + 30f; u += 0.1f)
                {
                    var g = PackHuntPlan.Raven(i, n, u, kx, kz, 7);
                    Assert.IsFalse(g.flying);
                    Assert.LessOrEqual(g.y, PackHuntPlan.RavenHopLift + 1e-4f);
                    float d = Terrain.Dist(g.x, g.z, kx, kz);
                    Assert.That(d, Is.InRange(0.17f, 0.3f), "round the kill and the lying wolves");
                    seen.Add((int)(g.x * 100f) * 1000 + (int)(g.z * 100f));
                }
                Assert.Greater(seen.Count, 8, "they hop about");
            }
        }

        // ================================================================ the line of sight
        [Test]
        public void Sight_TheTreeHidesTheKill_AndTheDeerLyingThereIsHidden()
        {
            var covers = OneTree();
            var g = Fire();
            Assert.IsTrue(PackSight.FindKillSpot(Ex, Ey, Ez, 1.9f, 2.8f, PackHuntPlan.KillReach, covers, (x, z) => OkSpot(x, z, g), out float kx, out float kz, out float yaw, out int by));
            Assert.AreEqual(0, by);
            Assert.IsTrue(PackSight.KillHidden(Ex, Ey, Ez, kx, G, kz, yaw, covers, out _));
            Assert.Greater(kz, 2.3f, "behind the tree from the camera");
            Assert.LessOrEqual(Terrain.Dist(kx, kz, 1.9f, 2.8f), PackHuntPlan.KillReach);
            // without the tree the same spot is in plain sight
            Assert.IsFalse(PackSight.KillHidden(Ex, Ey, Ez, kx, G, kz, yaw, new List<PackCover>(), out _));
            // and a spot in front of the tree is seen
            Assert.IsFalse(PackSight.KillHidden(Ex, Ey, Ez, 1.8f, G, 1.9f, 0f, covers, out _));
        }

        [Test]
        public void Sight_NoCover_TheChaseAlwaysMisses()
        {
            var g = Fire();
            Assert.IsFalse(PackSight.FindKillSpot(Ex, Ey, Ez, 1.9f, 2.8f, PackHuntPlan.KillReach, new List<PackCover>(), null, out _, out _, out _, out _));
            // a little bush can't hide a deer from the camera's height
            var bush = new List<PackCover> { PackCover.Bush(1.9f, G, 2.7f, 0.05f, 9) };
            Assert.IsFalse(PackSight.FindKillSpot(Ex, Ey, Ez, 1.9f, 2.8f, PackHuntPlan.KillReach, bush, null, out _, out _, out _, out _));
            // cover too far from the sim's kill doesn't count
            var far = new List<PackCover> { PackCover.Tree(-2f, G, 2.3f, 0.16f, 5) };
            Assert.IsFalse(PackSight.FindKillSpot(Ex, Ey, Ez, 1.9f, 2.8f, PackHuntPlan.KillReach, far, null, out _, out _, out _, out _));
            // the catch the sim wanted plays as a miss
            var p = PackHuntPlan.Make(1.5f, 1.5f, 2.5f, 2.8f, true, false, 0f, 0f, 0f, 2, g, 3, out string why);
            Assert.IsNotNull(p, why);
            Assert.IsFalse(p.catches);
            Assert.AreEqual(2, p.wolves);
        }

        [Test]
        public void Sight_AKillSpotNeverInTheTentRingOrTheFirelight()
        {
            var g = Fire();
            var covers = OneTree();
            Assert.IsTrue(PackSight.FindKillSpot(Ex, Ey, Ez, 1.9f, 2.8f, PackHuntPlan.KillReach, covers, (x, z) => OkSpot(x, z, g), out float kx, out float kz, out _, out _));
            g.ring.Add(kx); g.ring.Add(kz); g.ring.Add(0.3f); // a tent there now
            if (PackSight.FindKillSpot(Ex, Ey, Ez, 1.9f, 2.8f, PackHuntPlan.KillReach, covers, (x, z) => OkSpot(x, z, g), out float x2, out float z2, out _, out _))
                Assert.IsFalse(WolfRules.InTentRing(x2, z2, g.ring), "another hidden spot, outside the ring");
            g.ring.Add(1.9f); g.ring.Add(2.9f); g.ring.Add(1.0f); // the whole wood's edge is camp now
            Assert.IsFalse(PackSight.FindKillSpot(Ex, Ey, Ez, 1.9f, 2.8f, PackHuntPlan.KillReach, covers, (x, z) => OkSpot(x, z, g), out _, out _, out _, out _));
        }

        // ================================================================ the tent-ring rule
        [Test]
        public void Rules_EveryWolfPointOutsideTheTentRingAndPastTheFirelight_ATentInTheWayTurnsTheApproach()
        {
            var g = Fire();
            var plain = Miss(g);
            // a tent right on the plain approach line
            float sx = plain.herdX + plain.dirX * 1.6f, sz = plain.herdZ + plain.dirZ * 1.6f;
            g.ring.Add(sx); g.ring.Add(sz); g.ring.Add(0.35f);
            var p = PackHuntPlan.Make(1.5f, 1.5f, 2.5f, 2.8f, false, false, 0f, 0f, 0f, 3, g, 7, out string why);
            Assert.IsNotNull(p, why);
            Assert.Greater(MathF.Abs(p.dirX * plain.dirZ - p.dirZ * plain.dirX) + (1f - (p.dirX * plain.dirX + p.dirZ * plain.dirZ)), 0.1f, "another way in");
            Assert.IsTrue(p.KeepsRules(g, out why), why);
            for (float t = 0f; t <= p.tEnd; t += 0.05f)
                for (int i = 0; i < p.wolves; i++)
                {
                    var w = p.Wolf(i, t);
                    if (w.act == PackAct.Gone) continue;
                    Assert.IsFalse(WolfRules.InTentRing(w.x, w.z, g.ring), $"wolf {i} at {t:0.00} s");
                    Assert.GreaterOrEqual(Terrain.Dist(w.x, w.z, 0f, 0f), WolfRules.FirelightEdge - 1e-3f);
                }
            var c = Catch(g, out _, out _);
            Assert.IsTrue(c.KeepsRules(g, out why), why);
        }

        [Test]
        public void Rules_NoWayInOutsideTheRing_NoHunt()
        {
            var g = Fire();
            g.ring.Add(1.5f); g.ring.Add(1.5f); g.ring.Add(1.4f); // the herd stands among the tents
            Assert.IsNull(PackHuntPlan.Make(1.5f, 1.5f, 2.5f, 2.8f, false, false, 0f, 0f, 0f, 3, g, 7, out string why));
            Assert.IsNotNull(why);
            Assert.IsNull(PackHuntPlan.Make(1.5f, 1.5f, 2.5f, 2.8f, false, false, 0f, 0f, 0f, 1, Fire(), 7, out _), "a lone wolf doesn't hunt the herd");
        }

        [Test]
        public void Rules_AWolfNeverPlannedWithin0_3OfAPerson()
        {
            var g = Fire();
            var plain = Miss(g);
            var at = plain.Wolf(0, plain.tAntic + 0.5f);
            var people = new List<float> { at.x, at.z }; // someone stands where the plain plan's antic was
            var p = PackHuntPlan.Make(1.5f, 1.5f, 2.5f, 2.8f, false, false, 0f, 0f, 0f, 3, g, 7, out string why, people);
            Assert.IsNotNull(p, why);
            for (float t = 0f; t <= p.tEnd; t += 0.05f)
                for (int i = 0; i < p.wolves; i++)
                {
                    var w = p.Wolf(i, t);
                    if (w.act != PackAct.Gone) Assert.IsFalse(WolfRules.NearPerson(w.x, w.z, people), $"wolf {i} at {t:0.00} s");
                }
        }

        // ================================================================ the sim's side
        [Test]
        public void Sim_TheCatchTakesADeerThroughTheFloor_TheMissTakesNone_NoChaseAtTheFloor()
        {
            var sim = WolfPackTests.Pack();
            int deer = sim.EcoDeerCount, chases = sim.WolfChases, kills = sim.WolfKillCount;
            Assert.IsTrue(sim.DeerToSpareForWolves);
            Assert.IsTrue(sim.DebugPackHuntNow(false, out var none));
            Assert.IsNull(none);
            Assert.AreEqual(chases + 1, sim.WolfChases);
            Assert.AreEqual(kills, sim.WolfKillCount);
            Assert.AreEqual(deer, sim.EcoDeerCount, "a miss takes none");
            Assert.IsFalse(sim.WolfChaseCaught);
            Assert.IsTrue(sim.DebugPackHuntNow(true, out var k));
            Assert.IsNotNull(k);
            Assert.AreEqual(LifeSpecies.Deer, k.Prey);
            Assert.AreEqual(deer - 1, sim.EcoDeerCount, "the kill counts toward the deer's floor");
            Assert.IsTrue(sim.WolfChaseCaught);
            Assert.AreSame(k, sim.RavensKill, "the ravens' kill");
            sim.DebugToFloor(LifeSpecies.Deer);
            Assert.IsFalse(sim.DeerToSpareForWolves);
            int c2 = sim.WolfChases;
            Assert.IsFalse(sim.DebugPackHuntNow(true, out _), "no chase when the herd is at its floor");
            Assert.AreEqual(c2, sim.WolfChases);
        }
    }

    /// <summary>The quadruped's speeds the plan is held to (QuadMotion.BoltSpeedDeer, View; restated here so the pure tests can read it).</summary>
    static class QuadSpeeds
    {
        public const float DeerBolt = 1.4f;
    }
}
