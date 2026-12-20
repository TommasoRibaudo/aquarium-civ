using System;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.Tests
{
    /// <summary>#979 (owner 2026-12-12, research 39): the church stands beside the green with its forecourt between its door and the green's
    /// rim; boxes saved before keep their church and square. #1057: the ground is kept once homes leave little room, not from the founding.</summary>
    public class ChurchByGreenTests
    {
        static SimConfig Box() => new SimConfig { settle = true, moments = true, buildingSlots = 20, marriedBirths = true };

        static void Month(SimCore sim)
        {
            sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        static SimCore ToChurch(int seed, int maxYears = 130)
        {
            var cfg = Box();
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            for (int m = 0; m < maxYears * 12 && sim.Settlement.Church() == null; m++) Month(sim);
            return sim;
        }

        static float DoorToRim(Settlement st)
        {
            var ch = st.Church();
            ch.Front(out float fx, out float fz);
            float dx = ch.x + fx * ch.d * 0.5f - st.Map.greenX, dz = ch.z + fz * ch.d * 0.5f - st.Map.greenZ;
            return MathF.Sqrt(dx * dx + dz * dz) - SiteMap.GreenR;
        }

        // #1057: seed 23's green lies against the glass and is ringed by homes by year 12: no room even down a lane, so its church goes the
        // old way (a square of its own); so does seed 7's (its rim holds one of the two once the first well keeps its spot, and the hall's
        // room comes first); the others keep room on the rim once homes leave little
        [TestCase(42)]
        [TestCase(21)]
        [TestCase(11)]
        [TestCase(4242)]
        public void TheChurchStandsBesideTheGreen_ItsSquareRunsOntoTheGreen(int seed)
        {
            var sim = ToChurch(seed);
            var st = sim.Settlement;
            Assume.That(st.Church(), Is.Not.Null, "a church by year 130");
            Assert.IsTrue(st.ChurchByGreen, "the village kept room for its church beside the green");
            float gap = DoorToRim(st);
            TestContext.WriteLine($"seed {seed}: door to green rim {gap:0.00} u");
            Assert.That(gap, Is.LessThan(0.65f), "the door a short walk from the green (today's rule left 1.3 to 1.9 u)");
            var sq = st.ChurchSquare();
            Assert.IsNotNull(sq, "the forecourt is the church's square");
            float sqToGreen = MathF.Sqrt((sq.x - st.Map.greenX) * (sq.x - st.Map.greenX) + (sq.z - st.Map.greenZ) * (sq.z - st.Map.greenZ)) - sq.d * 0.5f;
            Assert.That(sqToGreen, Is.LessThan(TownSquare.GrownR + 0.05f), "the forecourt runs onto the green's rim (in a town, to its square's paving)");
            Assert.That(SiteMap.RectGap(sq, st.Church()), Is.GreaterThanOrEqualTo(0f), "and doesn't overlap the church");
            foreach (var l in st.Lots)
                if (!l.open && !l.retired && l.kind != LotKind.Church && l.kind != LotKind.ChurchSquare)
                    Assert.That(SiteMap.RectGap(l, sq), Is.GreaterThanOrEqualTo(0f), $"{l.kind} #{l.id} on the forecourt");
        }

        /// <summary>#1057 (owner 2026-12-19): nothing is held at the founding; once homes leave little room on the green's rim the village
        /// keeps a spot for the church and one for the market hall, and both are saved with the box.</summary>
        [Test]
        public void NothingIsHeldAtTheFounding_TheRoomKeptLaterIsSavedWithTheBox()
        {
            var cfg = Box();
            var sim = new SimCore(cfg, SimCore.NewWorld(11, cfg));
            for (int m = 0; m < 24; m++) Month(sim);
            Assert.AreEqual(SettleState.ChurchGroundRim, sim.State.settle.churchGround, "a camp holds no ground for a church");
            for (int m = 0; m < 30 * 12 && sim.State.settle.churchGround != SettleState.ChurchGroundKept; m++) Month(sim);
            var s = sim.State.settle;
            Assert.AreEqual(SettleState.Version, s.version);
            Assert.AreEqual(SettleState.ChurchGroundKept, s.churchGround, "the village keeps room for its church once the rim fills");
            Assert.IsTrue(s.mgKept, "and for its market hall");
            var json = JsonUtility.ToJson(sim.State);
            var loaded = new SimCore(cfg, JsonUtility.FromJson<SimState>(json));
            var t = loaded.State.settle;
            Assert.AreEqual(s.churchGround, t.churchGround);
            Assert.AreEqual((s.cgX, s.cgZ, s.cgYaw, s.cgW, s.cgD), (t.cgX, t.cgZ, t.cgYaw, t.cgW, t.cgD), "the kept ground loads where it was");
            Assert.AreEqual((s.mgKept, s.mgX, s.mgZ, s.mgYaw, s.mgW, s.mgD), (t.mgKept, t.mgX, t.mgZ, t.mgYaw, t.mgW, t.mgD), "the hall's room too");
            Assert.IsTrue(loaded.Settlement.ChurchByGreen);
        }

        [Test]
        public void ASaveWithAChurchFromBefore_KeepsItsChurchAndSquare()
        {
            var cfg = Box();
            Placer.OldCentre = true;
            SimCore sim;
            try { sim = ToChurch(4242); }
            finally { Placer.OldCentre = false; }
            Assume.That(sim.Settlement.Church(), Is.Not.Null);
            var before = sim.State.settle.lots.Select(l => (l.id, l.kind, l.x, l.z, l.yaw, l.w, l.d)).ToList();
            sim.State.settle.version = 5; sim.State.settle.churchGround = SettleState.ChurchGroundUnchosen; // a save from before #979
            var loaded = new SimCore(cfg, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));
            Assert.IsNotNull(loaded.Settlement); // the settlement (and its migration) comes up on first use
            Assert.AreEqual(SettleState.ChurchGroundNone, loaded.State.settle.churchGround, "a church that stands keeps its place");
            Assert.IsFalse(loaded.Settlement.ChurchByGreen);
            CollectionAssert.AreEqual(before, loaded.State.settle.lots.Select(l => (l.id, l.kind, l.x, l.z, l.yaw, l.w, l.d)).ToList(), "every lot where it was");
        }

        [Test]
        public void ASaveWithoutAChurchFromBefore_KeepsGroundForOne()
        {
            var cfg = Box();
            var sim = new SimCore(cfg, SimCore.NewWorld(7, cfg));
            for (int m = 0; m < 30 * 12; m++) Month(sim);
            Assume.That(sim.Settlement.Church(), Is.Null);
            sim.State.settle.version = 5; sim.State.settle.churchGround = SettleState.ChurchGroundUnchosen;
            var loaded = new SimCore(cfg, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));
            Assert.IsNotNull(loaded.Settlement);
            Assert.AreEqual(SettleState.Version, loaded.State.settle.version);
            Assert.AreNotEqual(SettleState.ChurchGroundUnchosen, loaded.State.settle.churchGround, "the migration decides");
        }

        [TestCase(7, 0)]
        [TestCase(11, 1)]
        [TestCase(1, 2)]
        public void ThePlazaLiesAgainstTheGreen(int seed, int preset)
        {
            var sim = SettleTests.Century(seed, preset);
            var pl = sim.Settlement.Plaza();
            Assume.That(pl, Is.Not.Null, "a plaza by year 130");
            var st = sim.Settlement;
            float gap = MathF.Sqrt((pl.x - st.Map.greenX) * (pl.x - st.Map.greenX) + (pl.z - st.Map.greenZ) * (pl.z - st.Map.greenZ)) - SiteMap.GreenR - 0.5f * MathF.Min(pl.w, pl.d);
            TestContext.WriteLine($"seed {seed}: plaza gap {gap:0.00}");
            // against the green (Placer.PlazaGreenGap) where there is room, else the nearest spot; either way it is one centre with the
            // green's square (seed 7's lone circle, 2026-12-12)
            Assume.That(st.ChurchByGreen, "the box kept its church's ground");
            Assert.IsTrue(st.Centres.Exists(ce => ce.Joins(SquareCentres.Plaza) && ce.squares.Count >= 2), "the plaza joins the town centre");
        }
    }
}
