using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#986 (B93, signed off 2026-12-12): the village's long table and the pot's cooking stand on the church forecourt, beside the door
    /// lane; the big-pot supper eaten at it from the village on; the camp keeps its fire.</summary>
    public class SupperTableTests
    {
        static SimCore Make(int seed, Era era, int moreYears = 0)
        {
            var cfg = new SimConfig();
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            if (era == Era.Camp) for (int m = 0; m < 36 && !sim.State.eraReady; m++) sim.Step();
            else
                for (int m = 0; m < 120 * 12 && sim.State.era < era; m++)
                {
                    sim.Step();
                    if (sim.State.eraReady) sim.AdvanceEra();
                }
            Assert.AreEqual(era, sim.State.era);
            for (int m = 0; m < 24 + moreYears * 12; m++) sim.Step();
            return sim;
        }

        static IEnumerable<(float x, float z)> Footprint(SupperTableSpot t)
        {
            for (int i = 0; i <= 8; i++)
                for (int j = -2; j <= 2; j++)
                {
                    float along = -t.len * 0.5f + t.len * i / 8f, across = (SupperTable.BenchOut + 0.03f) * j / 2f;
                    yield return (t.x + t.ax * along + t.CrossX * across, t.z + t.az * along + t.CrossZ * across);
                }
            for (int i = 0; i < 8; i++) yield return (t.standX + MathF.Cos(i * MathF.PI / 4f) * 0.09f, t.standZ + MathF.Sin(i * MathF.PI / 4f) * 0.09f);
        }

        [TestCase(3, Era.Village)]
        [TestCase(7, Era.Village)]
        [TestCase(11, Era.Village)]
        [TestCase(3, Era.Town)]
        [TestCase(7, Era.Town)]
        [TestCase(11, Era.Town)]
        public void TheTableStandsOnOpenGround_BesideTheDoorLane_NeverOnALotOrTheWell(int seed, Era era)
        {
            var sim = Make(seed, era);
            var st = sim.Settlement;
            var log = new List<string>();
            SupperTable.Debug = log.Add;
            bool ok;
            try { ok = SupperTable.For(sim, out var t0); } finally { SupperTable.Debug = null; }
            if (!ok)
                foreach (var g in log.GroupBy(l => l.Substring(0, 2) + l.Substring(l.LastIndexOf(':'))).OrderByDescending(g => g.Count()).Take(40))
                    TestContext.WriteLine($"  {g.Count()} x {g.Key}");
            Assert.IsTrue(SupperTable.For(sim, out var t), "a village has its supper table");
            TestContext.WriteLine($"seed {seed} {era}: kind {t.kind} at ({t.x:0.00},{t.z:0.00}) len {t.len:0.00} stand ({t.standX:0.00},{t.standZ:0.00}); church {(st.Church() != null)}, square {(st.ChurchSquare() != null)}, by green {st.ChurchByGreen}");
            foreach (var (x, z) in Footprint(t))
            {
                int c = SiteMap.CellAt(x, z);
                Assert.That(c, Is.GreaterThanOrEqualTo(0));
                Assert.IsFalse(st.Map.Water(c), $"({x:0.00},{z:0.00}) on water");
                int lot = st.Map.lot[c];
                Assert.That(lot == 0 || lot == Settlement.ChurchSquareLotId, $"({x:0.00},{z:0.00}) on lot {lot}");
                foreach (var l in st.Lots)
                {
                    if (l.retired || l.kind == LotKind.ChurchSquare) continue;
                    float yr = l.yaw * MathF.PI / 180f, dx = x - l.x, dz = z - l.z;
                    bool inA = Math.Abs(dx * MathF.Cos(yr) + dz * MathF.Sin(yr)) <= l.w * 0.5f && Math.Abs(-dx * MathF.Sin(yr) + dz * MathF.Cos(yr)) <= l.d * 0.5f;
                    bool inB = Math.Abs(dx * MathF.Cos(yr) - dz * MathF.Sin(yr)) <= l.w * 0.5f && Math.Abs(dx * MathF.Sin(yr) + dz * MathF.Cos(yr)) <= l.d * 0.5f;
                    Assert.IsFalse(inA || inB, $"({x:0.00},{z:0.00}) inside the {l.kind} lot");
                }
            }
            // the door lane: from the church's door across the forecourt onto the green stays clear
            var sq = st.ChurchSquare(); var ch = st.Church();
            if (st.ChurchForecourt is { } f && !(sq != null && ch != null))
            {
                float r = f.yaw * MathF.PI / 180f, fx = -MathF.Sin(r), fz = -MathF.Cos(r);
                foreach (var (x, z) in Footprint(t))
                    Assert.That(SupperTable.SegDist(x, z, f.x - fx * f.d * 0.5f, f.z - fz * f.d * 0.5f, f.x + fx * f.d * 0.5f, f.z + fz * f.d * 0.5f), Is.GreaterThanOrEqualTo(0.075f), "off the door lane");
            }
        }

        [Test]
        public void TheCampHasNoSupperTable()
        {
            var sim = Make(3, Era.Camp);
            Assert.IsFalse(SupperTable.For(sim, out _));
            Assert.IsFalse(LifePlanner.Wired(sim).HasSupperTable);
        }

        [TestCase(3)]
        [TestCase(7)]
        public void OnAPotNight_TheVillageEatsAtTheLongTable_NobodyOnTheGreen(int seed)
        {
            var sim = Make(seed, Era.Village);
            var planner = LifePlanner.Wired(sim);
            Assume.That(planner.HasSupperTable, "the table fits");
            sim.DebugSupper(SupperPick.Pot);
            var acts = new List<PersonActivity>();
            planner.PlanAll(new ViewTime(sim.State.month, 18.95f), acts);
            int atTable = 0, eatGreen = 0, eaters = 0;
            foreach (var a in acts)
            {
                if (a.kind != ActivityKind.Eat) continue;
                eaters++;
                if (a.place.kind == PlaceKind.SupperTable) atTable++;
                if (a.place.kind == PlaceKind.Green || a.place.kind == PlaceKind.Fire) eatGreen++;
            }
            Assert.That(eaters, Is.GreaterThan(3), "enough eaters to tell");
            Assert.That(atTable * 100, Is.GreaterThanOrEqualTo(eaters * 80), $"most eat at the long table ({atTable}/{eaters})");
            Assert.That(eatGreen, Is.EqualTo(0), "nobody eats the pot supper on the green");
        }

        /// <summary>#986 (Editor run 2026-12-13: they walked to the table and never sat): stepped through the pot evening, everyone who walks to the
        /// long table arrives and eats there (still, not walking), nobody eats there before the call, and at 18.95 h (the cheat's hour) most of
        /// the village is eating at it.</summary>
        [TestCase(3, 0)]
        [TestCase(7, 0)]
        [TestCase(7, 12)] // the PlayTest's grown village: a tavern, a feast night on the pot night
        public void OnAPotNight_TheyArriveAfterTheCall_AndEatAtTheTable(int seed, int moreYears)
        {
            var sim = Make(seed, Era.Village, moreYears);
            sim.DebugEndFestival();
            var planner = LifePlanner.Wired(sim);
            Assume.That(planner.HasSupperTable, "the table fits");
            sim.DebugSupper(SupperPick.Pot);
            var acts = new List<PersonActivity>();
            var walked = new HashSet<int>(); var ate = new HashSet<int>();
            int earlyEat = 0, most = 0, crowdAte = 0, crowdWalked = 0;
            for (float h = 17.0f; h < 19.8f; h += 0.05f)
            {
                planner.PlanAll(new ViewTime(sim.State.month, h), acts);
                int eating = 0;
                foreach (var a in acts)
                {
                    if (a.place.kind != PlaceKind.SupperTable || a.place.index == 1) continue;
                    if (a.moving) { walked.Add(a.who.Key); continue; }
                    if (a.kind != ActivityKind.Eat) continue;
                    ate.Add(a.who.Key); eating++;
                    if (h < LifePlanner.SupperCallHour - 1e-3f) earlyEat++;
                }
                if (Math.Abs(h - 18.95f) < 0.026f) most = eating;
            }
            foreach (int k in ate) if (k < 0) crowdAte++;
            foreach (int k in walked) if (k < 0) crowdWalked++;
            var never = walked.Where(k => !ate.Contains(k)).ToList();
            TestContext.WriteLine($"seed {seed} +{moreYears} y: walked {walked.Count}, ate {ate.Count}, at 18.95 h {most} eating; never ate: {string.Join(", ", never)}");
            Assert.That(ate.Count, Is.GreaterThan(3), "the village eats at the long table");
            Assert.That(never.Count * 10, Is.LessThanOrEqualTo(walked.Count), "who walks to the table sits down to eat there");
            Assert.That(earlyEat, Is.EqualTo(0), "nobody eats before the call");
            Assert.That(most * 100, Is.GreaterThanOrEqualTo(ate.Count * 70), "at 18.95 h most of them are eating");
            Assert.That(crowdAte, Is.GreaterThan(0), "the crowd eats at the table too");
            Assert.That(crowdAte, Is.EqualTo(crowdWalked), $"every one of the crowd who walks to the table eats there ({crowdAte}/{crowdWalked})");
        }

        /// <summary>#986 (2026-12-13 Editor run: at 18.5 h a moment on the green pulled 10 of 12 walkers, most of them the crowd, off to watch):
        /// the pot supper holds the box from the bowls to the end of the talk at the table, so a held moment, a story or a hug (the view's
        /// BusyReason) waits for it; one that would run into it waits too; the camp, a night without the pot and a box without the table don't.</summary>
        [Test]
        public void ThePotSupperHoldsTheBox_NothingStagedStartsOverIt()
        {
            var sim = Make(7, Era.Village, 12);
            sim.DebugEndFestival();
            var planner = LifePlanner.Wired(sim);
            Assume.That(planner.HasSupperTable, "the table fits");
            long day = sim.State.month;
            Assert.IsFalse(planner.PotSupperOn(new ViewTime(day, 18.5f)), "no pot tonight: nothing held");
            sim.DebugSupper(SupperPick.Pot);
            foreach (float h in new[] { 18.0f, 18.45f, 18.5f, 18.95f, 19.3f, 19.45f })
                Assert.IsTrue(planner.PotSupperOn(new ViewTime(day, h)), $"{h} h: the supper holds the box");
            foreach (float h in new[] { 9f, 15f, 19.5f, 20f })
                Assert.IsFalse(planner.PotSupperOn(new ViewTime(day, h)), $"{h} h: the box is free");
            Assert.IsTrue(planner.PotSupperOn(new ViewTime(day, 17.98f), LifePlanner.RitualSeconds), "a moment that would run into the supper waits");
            Assert.IsFalse(planner.PotSupperOn(new ViewTime(day, 12f), LifePlanner.RitualSeconds), "a moment at noon goes ahead");
            var camp = Make(3, Era.Camp);
            camp.DebugSupper(SupperPick.Pot);
            Assert.IsFalse(LifePlanner.Wired(camp).PotSupperOn(new ViewTime(camp.State.month, 18.5f)), "the camp eats round its fire: nothing held");
        }

        [TestCase(3)]
        public void OnAPotDay_TheCookStirsAtTheStand(int seed)
        {
            var sim = Make(seed, Era.Village);
            var planner = LifePlanner.Wired(sim);
            Assume.That(planner.HasSupperTable, "the table fits");
            sim.DebugSupper(SupperPick.Pot);
            var acts = new List<PersonActivity>();
            int atStand = 0;
            for (float h = 9f; h < 17f; h += 0.25f)
            {
                planner.PlanAll(new ViewTime(sim.State.month, h), acts);
                foreach (var a in acts) if (a.place == LifePlanner.SupperStandPlace && a.kind == ActivityKind.Cook) atStand++;
            }
            Assert.That(atStand, Is.GreaterThan(0), "the cook stirs the pot at its stand on a pot day");
            sim.DebugSupper(SupperPick.Baskets);
            atStand = 0;
            for (float h = 9f; h < 17f; h += 0.25f)
            {
                planner.PlanAll(new ViewTime(sim.State.month, h), acts);
                foreach (var a in acts) if (a.place == LifePlanner.SupperStandPlace) atStand++;
            }
            Assert.That(atStand, Is.EqualTo(0), "no stirring at the stand without the pot");
        }

        [Test]
        public void TheSeatsAreOnTheBenches_TwoARow_AndTheOverflowStandsAtTheFoot()
        {
            var t = new SupperTableSpot { x = 0f, z = 0f, ax = 1f, az = 0f, len = SupperTable.LengthFor(0) };
            int rows = SupperTable.Rows(t);
            Assert.That(rows, Is.GreaterThanOrEqualTo(5), "the first year's table seats ten or more");
            var seen = new HashSet<(int, int)>();
            for (int i = 0; i < rows * 2 + 6; i++)
            {
                SupperTable.Seat(t, i, out float x, out float z, out float fx, out float fz, out bool bench);
                Assert.IsTrue(seen.Add(((int)MathF.Round(x * 100f), (int)MathF.Round(z * 100f))), $"seat {i} has its own spot");
                if (i < rows * 2)
                {
                    Assert.IsTrue(bench);
                    Assert.That(Math.Abs(Math.Abs(z) - SupperTable.BenchOut), Is.LessThan(1e-4f), "on a bench");
                    Assert.That(Math.Abs(x), Is.LessThanOrEqualTo(t.len * 0.5f), "along the table");
                    Assert.That(fz * z, Is.LessThanOrEqualTo(0f), "faces across the table");
                }
                else
                {
                    Assert.IsFalse(bench);
                    Assert.That(x, Is.GreaterThan(t.len * 0.5f), "past the table's foot");
                }
            }
        }

        /// <summary>The top-down placement render's data (Tools: plot with the scratch script): lots, the green, the forecourt, the table and
        /// the stand, per seed and era. Writes $SUPPER_DUMP.</summary>
        [Explicit("dump for the placement render")]
        [TestCase(3, Era.Village)]
        [TestCase(7, Era.Village)]
        [TestCase(11, Era.Village)]
        [TestCase(3, Era.Town)]
        [TestCase(7, Era.Town)]
        [TestCase(11, Era.Town)]
        public void DumpPlacement(int seed, Era era)
        {
            var path = Environment.GetEnvironmentVariable("SUPPER_DUMP");
            Assume.That(path, Is.Not.Null);
            var sim = Make(seed, era);
            var st = sim.Settlement;
            var sb = new System.Text.StringBuilder();
            var inv = System.Globalization.CultureInfo.InvariantCulture;
            string F(float v) => v.ToString("0.###", inv);
            sb.Append("{\"seed\":").Append(seed).Append(",\"era\":\"").Append(era).Append("\",\"green\":[").Append(F(st.Map.greenX)).Append(',').Append(F(st.Map.greenZ)).Append("],\"lots\":[");
            bool first = true;
            foreach (var l in st.Lots)
            {
                if (l.retired) continue;
                if (!first) sb.Append(','); first = false;
                sb.Append("{\"k\":\"").Append(l.kind).Append("\",\"x\":").Append(F(l.x)).Append(",\"z\":").Append(F(l.z)).Append(",\"yaw\":").Append(F(l.yaw))
                  .Append(",\"w\":").Append(F(l.w)).Append(",\"d\":").Append(F(l.d)).Append(",\"open\":").Append(l.open ? "true" : "false").Append('}');
            }
            sb.Append(']');
            if (st.ChurchForecourt is { } f) sb.Append(",\"fore\":{\"x\":").Append(F(f.x)).Append(",\"z\":").Append(F(f.z)).Append(",\"yaw\":").Append(F(f.yaw)).Append(",\"w\":").Append(F(f.w)).Append(",\"d\":").Append(F(f.d)).Append('}');
            var blocked = new List<string>();
            SupperTable.Debug = blocked.Add;
            bool ok;
            SupperTableSpot t;
            try { ok = SupperTable.Find(st, SupperTable.LengthFor(SupperTable.Boards(sim)) + 0.0001f, out t); } finally { SupperTable.Debug = null; }
            if (ok) sb.Append(",\"table\":{\"x\":").Append(F(t.x)).Append(",\"z\":").Append(F(t.z)).Append(",\"ax\":").Append(F(t.ax)).Append(",\"az\":").Append(F(t.az)).Append(",\"len\":").Append(F(t.len))
                .Append(",\"sx\":").Append(F(t.standX)).Append(",\"sz\":").Append(F(t.standZ)).Append(",\"kind\":").Append(t.kind).Append('}');
            sb.Append(",\"walk\":[");
            for (int c = 0; c < SiteMap.N; c++) { if (c > 0) sb.Append(','); sb.Append(st.Map.Water(c) ? 2 : st.Map.lot[c] != 0 ? 1 : st.WalkCost(c) == 0 ? 3 : 0); }
            sb.Append("]}");
            System.IO.File.WriteAllText(System.IO.Path.Combine(path, $"{seed}-{era}.json"), sb.ToString());
        }
    }
}
