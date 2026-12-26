using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #446 (animation-specs B26; decisions.md 2026-11-07/08): the wolves at the duck pen. Once only; every wolf point (the night round the
    /// pen, the guarded night) stays outside the tent ring, on the land, out of the water and 0.3 u from everyone; the second answer only
    /// with a dog; the pen is safe from then on. The sim's side (WolfPackTests.Choices_ThePen_*) is the circling's month and the choice.
    /// </summary>
    public class PenWolvesTests
    {
        /// <summary>A wooded camp with the wolves placed and the duck pen built on its own lot (null: no ground for the lot on this seed).</summary>
        static SimCore PenBox(int seed, out Lot pen, bool dog = false)
        {
            var sim = WolfPackTests.Pack(seed, new SimConfig { ecology = true, dilemmas = true });
            if (dog) { sim.DebugAdoptPup(); for (int i = 0; i <= SimCore.DogGrownMonths; i++) sim.Step(); }
            sim.DebugDuckPenNow();
            pen = sim.Settlement?.DuckPen();
            return sim;
        }

        static readonly int[] Seeds = { 7, 11, 21, 42, 3, 5 };

        static (float x, float z) Den(SimCore sim) => (SiteMap.CXc(sim.WolfDen), SiteMap.CZc(sim.WolfDen));

        /// <summary>The villagers the test stands round the pen at night: one 0.75 u off the far side (out late), one at a tent's door.</summary>
        static List<float> People(SimCore sim, Lot pen)
        {
            pen.Front(out float fx, out float fz);
            var g = sim.WolfGroundNow();
            var p = new List<float> { pen.x - fx * 0.75f, pen.z - fz * 0.75f };
            if (g.ring.Count >= 3) { p.Add(g.ring[0]); p.Add(g.ring[1]); }
            return p;
        }

        static void AssertRules(SimCore sim, IEnumerable<(float x, float z)> pts, IReadOnlyList<float> people, string what, bool wades = false)
        {
            var g = sim.WolfGroundNow();
            int n = 0;
            foreach (var (x, z) in pts)
            {
                n++;
                Assert.IsFalse(WolfRules.InTentRing(x, z, g.ring), $"{what}: ({x:0.00}, {z:0.00}) inside the tent ring");
                Assert.IsTrue(WolfRules.OnLand(x, z), $"{what}: ({x:0.00}, {z:0.00}) off the land");
                if (!wades) Assert.IsFalse(sim.Settlement.WaterAt(x, z), $"{what}: ({x:0.00}, {z:0.00}) in the water");
                for (int k = 0; k + 1 < people.Count; k += 2)
                    Assert.GreaterOrEqual(Terrain.Dist(x, z, people[k], people[k + 1]), WolfRules.PersonGap - 1e-4f, $"{what}: ({x:0.00}, {z:0.00}) within 0.3 u of a person");
            }
            Assert.Greater(n, 10, what + ": points walked");
        }

        [Test]
        public void TheNight_TwoWolvesOnceRoundThePen_OutsideTheTentRing_AwayFromPeople_TheFenceGapKept()
        {
            int planned = 0, tried = 0;
            foreach (int seed in Seeds)
            {
                var sim = PenBox(seed, out var pen);
                if (pen == null) continue;
                tried++;
                var people = People(sim, pen);
                var (dx, dz) = Den(sim);
                var n = PenWolves.Plan(sim.WolfGroundNow(), pen.x, pen.z, Settlement.PenRingRadius, dx, dz, people, sim.Settlement.WaterAt);
                if (!n.ok) { TestContext.WriteLine($"seed {seed}: {n.why}"); continue; }
                planned++;
                AssertRules(sim, PenWolves.Points(n), people, $"seed {seed} night", true);
                Assert.LessOrEqual(n.wades, PenWolves.Samples / 2, "the shallows on the shore side only");
                Assert.IsFalse(sim.Settlement.WaterAt(n.way[0].x, n.way[0].z), "they come out of the dark on dry land");
                // once round: from the round's start back to it, every point at least the fence gap outside the stakes, the 10 s kept
                Assert.AreEqual(PenWolves.CircleSeconds, n.tRoundEnd - n.tRound, 0.01f, "once round in 10 s");
                float minR = float.MaxValue, turned = 0f, lastA = float.NaN;
                for (float t = n.tRound; t <= n.tRoundEnd; t += 0.05f)
                {
                    Assert.IsTrue(PenWolves.At(n, 0, t, out float x, out float z, out _, out _));
                    minR = System.Math.Min(minR, Terrain.Dist(x, z, pen.x, pen.z));
                    float a = (float)System.Math.Atan2(z - pen.z, x - pen.x);
                    if (!float.IsNaN(lastA)) { float d = a - lastA; if (d > System.MathF.PI) d -= 2f * System.MathF.PI; if (d < -System.MathF.PI) d += 2f * System.MathF.PI; turned += d; }
                    lastA = a;
                }
                Assert.GreaterOrEqual(minR, Settlement.PenRingRadius + PenWolves.MinGap - 0.01f, "outside the fence (0.2 u off it where the ground allows)");
                Assert.AreEqual(2f * System.MathF.PI, System.Math.Abs(turned), 0.3f, "once round, no more");
                // the second wolf follows on the same way, and both are gone at the end
                Assert.IsTrue(PenWolves.At(n, 1, n.tRound + PenWolves.Lag, out float x1, out float z1, out _, out _));
                Assert.IsTrue(PenWolves.At(n, 0, n.tRound, out float x0, out float z0, out _, out _));
                Assert.AreEqual(x0, x1, 1e-3f); Assert.AreEqual(z0, z1, 1e-3f);
                Assert.IsFalse(PenWolves.At(n, 1, n.Length + 0.1f, out _, out _, out _, out _), "gone");
                // the ducks huddle while the wolves are out, not before or long after
                Assert.AreEqual(1f, PenWolves.Huddle(n, n.tRound + 3f), 1e-4f);
                Assert.AreEqual(0f, PenWolves.Huddle(n, -5f));
                Assert.AreEqual(0f, PenWolves.Huddle(n, n.Length + PenWolves.HuddleAfter + 0.1f));
                // the tracks lie round the pen, outside the stakes
                var prints = PenWolves.Prints(n);
                Assert.Greater(prints.Count, 40, "paw prints right round");
                foreach (var (px, pz, _) in prints) Assert.Greater(Terrain.Dist(px, pz, pen.x, pen.z), Settlement.PenRingRadius + PenWolves.MinGap - PenWolves.PrintSide - 0.005f, "outside the stakes");
            }
            TestContext.WriteLine($"the night planned on {planned} of {tried} boxes with a pen lot");
            Assert.GreaterOrEqual(planned * 2, tried, "the night plays on most boxes");
        }

        [Test]
        public void TheNight_SomeoneOnTheWayRound_TheWolvesGoWider_OrStayInTheTrees_NeverNear()
        {
            var sim = PenBox(7, out var pen);
            Assume.That(pen, Is.Not.Null, "a pen lot on seed 7");
            var (dx, dz) = Den(sim);
            float r = Settlement.PenRingRadius + PenWolves.FenceGap;
            foreach (float deg in new[] { 0f, 90f, 180f, 270f })
            {
                float a = deg * System.MathF.PI / 180f;
                var people = new List<float> { pen.x + System.MathF.Cos(a) * r, pen.z + System.MathF.Sin(a) * r };
                var n = PenWolves.Plan(sim.WolfGroundNow(), pen.x, pen.z, Settlement.PenRingRadius, dx, dz, people, sim.Settlement.WaterAt);
                if (n.ok) AssertRules(sim, PenWolves.Points(n), people, $"someone at {deg} deg", true);
                else StringAssert.Contains("no way", n.why);
            }
        }

        [Test]
        public void TheDogsKeepWatch_TheWolvesStopShort_TheDogBetween_TheRulesKept()
        {
            int planned = 0;
            foreach (int seed in new[] { 7, 11, 21, 42 })
            {
                var sim = PenBox(seed, out var pen);
                if (pen == null) continue;
                pen.Front(out float fx, out float fz);
                var people = People(sim, pen);
                var (dx, dz) = Den(sim);
                var p = PenWolves.Guard(sim.WolfGroundNow(), pen.x, pen.z, Settlement.PenRingRadius, fx, fz, dx, dz, people, sim.Settlement.WaterAt);
                if (!p.ok) { TestContext.WriteLine($"seed {seed}: {p.why}"); continue; }
                planned++;
                AssertRules(sim, PenWolves.Points(p), people, $"seed {seed} guard");
                foreach (var (x, z) in PenWolves.Points(p))
                {
                    Assert.GreaterOrEqual(Terrain.Dist(x, z, pen.x, pen.z), PenWolves.GuardStopR - 0.01f, "the wolves never come up to the pen");
                    Assert.GreaterOrEqual(Terrain.Dist(x, z, p.barkX, p.barkZ), WolfRules.PersonGap - 1e-3f, "nor up to the dog");
                }
                // the dog's bed is outside the gate; its way out never crosses the pen
                Assert.Greater(Terrain.Dist(p.bedX, p.bedZ, pen.x, pen.z), Settlement.PenRingRadius);
                Assert.Greater(PenWolves.SegNear(p.roundX, p.roundZ, p.barkX, p.barkZ, pen.x, pen.z), Settlement.PenRingRadius, "round the pen, not through it");
            }
            Assert.Greater(planned, 1, "the guarded night plays on most boxes");
        }

        [Test]
        public void TheThornFence_RingsThePen_TheGateLeftOpen_TheStakeBesideIt()
        {
            float cx = 0.3f, cz = -0.2f, fx = 0f, fz = -1f, r = Settlement.PenRingRadius;
            var ring = PenWolves.ThornRing(cx, cz, r, fx, fz);
            Assert.AreEqual(PenWolves.ThornBundles, ring.Count);
            foreach (var (x, z) in ring)
            {
                Assert.AreEqual(r + PenWolves.ThornOut, Terrain.Dist(x, z, cx, cz), 1e-3f);
                float dot = ((x - cx) * fx + (z - cz) * fz) / (r + PenWolves.ThornOut);
                Assert.Less(dot, (float)System.Math.Cos(PenWolves.GateHalf * System.Math.PI / 180.0) + 1e-3f, "the gate left free");
            }
            var (sx, sz) = PenWolves.TorchStake(cx, cz, r, fx, fz);
            Assert.Greater(Terrain.Dist(sx, sz, cx, cz), r + 0.05f, "outside the pen");
            Assert.Less(Terrain.Dist(sx, sz, cx + fx * r, cz + fz * r), 0.16f, "by the gate");
        }

        [Test]
        public void OnceOnly_TheDogAnswerOnlyWithADog_ThePenSafeAfter_EitherWay()
        {
            // no dog: the circling once, the people's thorn fence, no card
            var nodog = PenBox(7, out _);
            Assert.IsTrue(nodog.DebugWolvesAtPenNow());
            long first = nodog.PenCircledMonth;
            Assert.IsFalse(nodog.DebugWolvesAtPenNow(), "once");
            for (int i = 0; i < 6; i++) nodog.Step();
            Assert.AreEqual(first, nodog.PenCircledMonth, "never again");
            Assert.AreEqual(PenGuard.Fence, nodog.DuckPenGuard, "to build a thorn fence");
            Assert.IsNull(nodog.DebugRaiseLifeChoice(LifeChoices.Pen), "no dog: no 'the dogs keep watch'");
            Assert.IsFalse(nodog.PenOpenToWolves, "safe");
            // a dog: the card, the dogs keep watch, safe
            var dog = PenBox(7, out _, true);
            Assume.That(dog.GrownDogs, Is.GreaterThan(0));
            Assert.IsTrue(dog.DebugWolvesAtPenNow());
            Assert.AreEqual(PenGuard.None, dog.DuckPenGuard, "with a dog the people wait for the Keeper");
            var d = dog.DebugRaiseLifeChoice(LifeChoices.Pen);
            Assert.IsNotNull(d, "with a dog the choice is asked");
            Assert.IsTrue(dog.AnswerDilemma(d.id, 1, DilemmaPath.Card));
            Assert.AreEqual(PenGuard.Dogs, dog.DuckPenGuard);
            Assert.IsFalse(dog.PenOpenToWolves, "safe from then on");
            Assert.IsNull(dog.DebugRaiseLifeChoice(LifeChoices.Pen), "asked once");
        }
    
        [Test]
        public void TheChoice_StagedAtThePen_TheFenceSideOnTheTracks_TheDogsSideAtTheGate_NoSimWrites()
        {
            var sim = PenBox(7, out var pen, true);
            Assume.That(pen, Is.Not.Null);
            Assume.That(sim.GrownDogs, Is.GreaterThan(0));
            Assert.IsTrue(sim.DebugWolvesAtPenNow());
            var d = sim.DebugRaiseLifeChoice(LifeChoices.Pen);
            Assert.IsNotNull(d);
            var planner = AquariumCiv.Life.LifePlanner.Wired(sim);
            var v = sim.ViewOfDilemma(d);
            string before = UnityEngine.JsonUtility.ToJson(sim.State);
            var st = planner.StageChoice(v, new AquariumCiv.Life.ViewTime(sim.State.month, 10f), 1f, 0f, 0f, -1f);
            Assert.IsNotNull(st, planner.ChoiceWhyNot);
            Assert.IsTrue(AquariumCiv.Life.LifePlanner.IsWolfChoice(st.defId));
            pen.Front(out float fx, out float fz);
            Assert.Greater(st.sides[0].people.Count, 0, "someone on the tracks for the fence");
            // polish-p9 Pass 3: the pair walks to the pen's stand by the gate, then straight to its spot; on the far side that step ran into
            // the stakes and both stood on the gate. Now the fence side is round from the gate, and the step from the gate clears the ring.
            foreach (var (_, x, z) in st.sides[0].people)
            {
                float gx = pen.doorX, gz = pen.doorZ, sx = x - gx, sz = z - gz, len2 = sx * sx + sz * sz;
                float u = len2 > 1e-8f ? System.Math.Clamp(((pen.x - gx) * sx + (pen.z - gz) * sz) / len2, 0f, 1f) : 0f;
                float clear = Terrain.Dist(gx + u * sx, gz + u * sz, pen.x, pen.z);
                Assert.Greater(clear, Settlement.PenRingRadius + 0.04f, $"the step from the gate ({gx:0.00}, {gz:0.00}) to ({x:0.00}, {z:0.00}) clears the stakes");
                Assert.Greater(Terrain.Dist(x, z, pen.x, pen.z), Settlement.PenRingRadius + 0.1f, "out on the prints, outside the stakes");
            }
            Assert.IsTrue(st.sides[0].props.Contains(AquariumCiv.Life.Prop.Thorns), "an armful of thorny branches");
            foreach (var (_, x, z) in st.sides[1].people)
                Assert.Greater((x - pen.x) * fx + (z - pen.z) * fz, 0f, "the dogs' side by the gate");
            for (int i = 0; i < 2; i++)
            {
                Assert.IsTrue(WolfNight.InView(st.sides[i].x, st.sides[i].z), $"side {i}'s ring in view, not under the glass rim");
                foreach (var (_, x, z) in st.sides[i].people) Assert.IsTrue(WolfNight.InView(x, z), $"side {i}: ({x:0.00}, {z:0.00}) in view");
            }
            Assert.AreEqual(before, UnityEngine.JsonUtility.ToJson(sim.State), "staging never writes the sim");
        }

        /// <summary>polish-p9 Pass 2 (village, seed 4242: the pen at (-2.41, -0.67) by the left pane): the fence side's ring stood on the
        /// front glass rim with nobody in it. Whichever way the gate faces, both sides (and the fence pair) are in view, and apart.</summary>
        [Test]
        public void TheChoiceSides_ByTheGlass_TurnRoundThePenIntoView()
        {
            float px = -2.41f, pz = -0.67f;
            foreach (var (fx, fz) in new[] { (1f, 0f), (-1f, 0f), (0f, -1f), (0f, 1f), (0.7071f, -0.7071f) })
            foreach (float cz in new[] { pz, Terrain.ZMin + 0.45f })
            {
                Assert.IsTrue(PenWolves.SideSpot(px, cz, fx, fz, 0.36f, 0f, null, null, null, out float dx, out float dz), $"dogs' side, gate ({fx}, {fz}), pen z {cz}");
                Assert.IsTrue(PenWolves.SideSpot(px, cz, -fx, -fz, 0.42f, 0.16f, null, null, (dx, dz), out float tx, out float tz), $"fence side, gate ({fx}, {fz}), pen z {cz}");
                Assert.IsTrue(WolfNight.InView(dx, dz) && WolfNight.InView(tx, tz), $"({dx:0.00}, {dz:0.00}) / ({tx:0.00}, {tz:0.00}) in view");
                Assert.GreaterOrEqual(Terrain.Dist(dx, dz, tx, tz), PenWolves.SidesApart - 1e-4f);
                Assert.AreEqual(0.42f, Terrain.Dist(tx, tz, px, cz), 1e-4f, "on the prints' ring round the pen");
            }
            // the water and the buildings are kept off too
            Assert.IsTrue(PenWolves.SideSpot(0f, 0f, 1f, 0f, 0.42f, 0.16f, (x, z) => x > 0.2f, (x, z) => z > 0.2f, null, out float wx, out float wz));
            Assert.LessOrEqual(wx, 0.2f); Assert.LessOrEqual(wz, 0.2f);
        }
    }
}
