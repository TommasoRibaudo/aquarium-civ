using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.Life.Tests
{
    /// <summary>
    /// #878 (B91, decisions.md 2026-12-09): the town's smokehouse and tannery. One of each per town, laid out the day the box becomes a town;
    /// an older town's save gets both once on load (SettleState.Version 4 → 5) and nothing already built moves. The fish rack smokes in the
    /// village too; in a town with its smokehouse and tannery no fish rack or hide rack stands: the fish are hung and taken down at the
    /// smokehouse's hatch and the hides scraped at the tannery's beam.
    /// </summary>
    public class SmokeTanTownTests
    {
        static readonly (int seed, int preset)[] Runs = { (7, 0), (11, 1) };

        static void Month(SimCore sim)
        {
            sim.Step();
            sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        static SimCore GrowTown(int seed, int preset, int years = 55)
        {
            var cfg = new SimConfig { terrainPreset = preset, settle = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            while (sim.State.month < years * 12L && sim.State.era != Era.Town) Month(sim);
            for (int m = 0; m < 36 && sim.State.era == Era.Town; m++) Month(sim); // three town years
            return sim;
        }

        static int Count(SimCore sim, LotKind k) => sim.State.settle.lots.Count(l => l.kind == k && !l.retired);

        [Category("Slow")]
        [Test]
        public void ATownHasOneSmokehouseAndOneTannery()
        {
            int towns = 0;
            foreach (var (seed, preset) in Runs)
            {
                var sim = GrowTown(seed, preset);
                if (sim.State.era != Era.Town) continue; // Mono and .NET grow some seeds differently
                towns++;
                Assert.AreEqual(1, Count(sim, LotKind.Smokehouse), $"seed {seed}: one smokehouse");
                Assert.AreEqual(1, Count(sim, LotKind.Tannery), $"seed {seed}: one tannery");
                Assert.AreEqual(0, sim.Settlement.EnsureTownWork(), "asking again lays out nothing");
            }
            if (towns == 0) Assert.Ignore("no run grew a town on this runtime");
        }

        [Test]
        public void AVillageHasNeither()
        {
            var cfg = new SimConfig { ecology = true, settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(5, cfg));
            Assert.IsTrue(sim.ForceNextEra());
            Assert.AreEqual(Era.Village, sim.State.era);
            Assert.AreEqual(0, Count(sim, LotKind.Smokehouse) + Count(sim, LotKind.Tannery));
            Assert.IsFalse(sim.Settlement.WantsTownWork(LotKind.Smokehouse));
        }

        /// <summary>The save of a town from before #878: no smokehouse or tannery lots, their cells open again, settle version 4.</summary>
        static string OldSave(SimCore sim, out string lotsBefore)
        {
            var st0 = sim.State.settle;
            foreach (var l in st0.lots.Where(l => l.kind == LotKind.Smokehouse || l.kind == LotKind.Tannery).ToList())
            {
                var cells = new List<int>();
                SiteMap.RectCells(l.x, l.z, l.yaw, l.w, l.d, 0f, cells);
                foreach (int c in cells) if (st0.lot[c] == l.id) st0.lot[c] = 0;
                st0.lots.Remove(l);
            }
            st0.version = 4;
            lotsBefore = JsonUtility.ToJson(new LotList { lots = st0.lots });
            return JsonUtility.ToJson(sim.State);
        }

        [Category("Slow")]
        [Test]
        public void AnOldTownSaveGetsBothOnce_AndNothingElseMoves()
        {
            var sim = GrowTown(7, 0);
            if (sim.State.era != Era.Town) Assert.Ignore("seed 7: no town on this runtime");
            var json = OldSave(sim, out var lotsBefore);
            SimCore Load(string j) => new SimCore(sim.Config, JsonUtility.FromJson<SimState>(j));
            var a = Load(json);
            var w = a.Settlement; // the first use migrates
            Assert.AreEqual(SettleState.Version, a.State.settle.version);
            Assert.IsNotNull(w.Smokehouse(), "the old town gets its smokehouse on load");
            Assert.IsNotNull(w.Tannery(), "and its tannery");
            var others = a.State.settle.lots.Where(l => l.kind != LotKind.Smokehouse && l.kind != LotKind.Tannery).ToList();
            Assert.AreEqual(lotsBefore, JsonUtility.ToJson(new LotList { lots = others }), "nothing already built moves");
            var again = Load(JsonUtility.ToJson(a.State)); _ = again.Settlement;
            Assert.AreEqual(JsonUtility.ToJson(a.State), JsonUtility.ToJson(again.State), "no second migration");
        }

        static IEnumerable<PersonActivity> Days(LifePlanner planner, long from, long to)
        {
            var l = new List<PersonActivity>();
            for (long d = from; d < to; d++)
                foreach (var who in planner.People)
                {
                    l.Clear();
                    planner.DaySchedule(who, d, l);
                    foreach (var a in l) yield return a;
                }
        }

        [Test]
        public void TheVillageKeepsItsRacks_TheTownsGoToTheBuildings()
        {
            var cfg = new SimConfig { ecology = true, settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(5, cfg));
            Assert.IsTrue(sim.ForceNextEra());
            var planner = LifePlanner.Wired(sim);
            var t = new ViewTime(1, 9f);
            Assert.IsTrue(planner.TryGetFishRack(t, out _), "the fish rack smokes in the village too (until the smokehouse comes)");
            Assert.IsTrue(planner.HideFrame(out _, out _, out _, out _), "the village keeps its hide rack");
            Assert.IsFalse(planner.SmokehouseInUse);

            Assert.IsTrue(sim.ForceNextEra());
            Assert.AreEqual(Era.Town, sim.State.era);
            sim.State.festivalUntilMonth = sim.State.month; // an ordinary year (the era's festival days are all dancing)
            Assert.IsNull(sim.Settlement.Smokehouse(), "laid out at the town's first year's turn, after its first buildings found their lots");
            Assert.AreEqual(2, sim.Settlement.EnsureTownWork(), "the year's turn lays both out (Settlement.Yearly)");
            planner.Invalidate();
            Assert.IsNotNull(sim.Settlement.Smokehouse(), "the town lays out its smokehouse");
            Assert.IsNotNull(sim.Settlement.Tannery(), "and its tannery");
            Assert.IsTrue(planner.SmokehouseInUse && planner.TanneryInUse);
            Assert.IsFalse(planner.TryGetFishRack(t, out _), "no fish rack in the town");
            Assert.IsFalse(planner.HideFrame(out _, out _, out _, out _), "no hide rack in the town");
            Assert.IsTrue(planner.Positions.TryGetPosition(Place.Land(PlaceKind.Smokehouse, (int)SmokeTanSpots.Smoke.Hatch), out float hx, out float hz));
            var sh = sim.Settlement.Smokehouse();
            Assert.Less(System.Math.Abs(hx - sh.x) + System.Math.Abs(hz - sh.z), sh.w + sh.d, "the hatch spot is on the smokehouse's lot");

            Assert.AreEqual(6, planner.DebugRackNow(new ViewTime(2, 9f)), "the take-down runs at the smokehouse");
            foreach (var a in Days(planner, 2, 12))
            {
                Assert.AreNotEqual(PlaceKind.FishRack, a.place.kind, $"{a.kind}: no fish rack in the town");
                Assert.AreNotEqual(PlaceKind.HideRack, a.place.kind, $"{a.kind}: no hide rack in the town");
                if (a.kind == ActivityKind.HangFish || a.kind == ActivityKind.TakeDownFish) Assert.AreEqual(PlaceKind.Smokehouse, a.place.kind);
            }
        }

        [Category("Slow")]
        [Test]
        public void TheDaysTannerScrapesAtTheTannery()
        {
            var sim = GrowTown(7, 0);
            if (sim.State.era != Era.Town) Assert.Ignore("seed 7: no town on this runtime");
            sim.State.festivalUntilMonth = sim.State.month;
            var planner = LifePlanner.Wired(sim);
            Assert.IsTrue(planner.TanneryInUse);
            int tanning = 0;
            foreach (var a in Days(planner, 2, 9))
            {
                Assert.AreNotEqual(PlaceKind.HideRack, a.place.kind, $"{a.kind}: no hide rack in the town");
                if (a.kind == ActivityKind.ScrapeHide) { Assert.AreEqual(PlaceKind.Tannery, a.place.kind); tanning++; }
            }
            Assert.Greater(tanning, 0, "the day's tanner scrapes at the tannery");
        }

        /// <summary>Tester 2026-12-10: a living town with no catch (no fish placed) never used its smokehouse: every smoke use waited on fish
        /// hanging. The day's smoker keeps its fire on working days, no cheats, so the feeding, the check and the smoke's life uses play.</summary>
        [Test]
        public void ATownWithNoCatchStillKeepsItsSmokehouseFire()
        {
            var cfg = new SimConfig { ecology = true, settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(5, cfg));
            sim.State.eco.campGateMonth = 0; // past the tribe's first days: the camp's work (CampCheats.StageCamp opens the gate too)
            Assert.IsTrue(sim.ForceNextEra());
            Assert.IsTrue(sim.ForceNextEra());
            sim.State.festivalUntilMonth = sim.State.month;
            sim.Settlement.EnsureTownWork();
            var planner = LifePlanner.Wired(sim);
            Assert.IsTrue(planner.SmokehouseInUse);
            Assert.IsFalse(sim.FishingWater, "no catch in this town");
            int stints = 0, litDays = 0;
            for (long d = 2; d < 9; d++)
            {
                bool lit = false;
                for (float h = 6f; h < 20f; h += 0.5f) lit |= planner.SmokehouseFireKept(new ViewTime(d, h));
                if (lit) litDays++;
            }
            foreach (var a in Days(planner, 2, 9))
                if (a.place.kind == PlaceKind.Smokehouse && a.kind == ActivityKind.FeedFire) stints++;
            Assert.Greater(stints, 0, "the day's smoker works at the smokehouse with no cheats");
            Assert.GreaterOrEqual(litDays, 4, "its fire smokes on most days of a week (the rest days excepted)");
            Assert.IsFalse(planner.SmokehouseFireKept(new ViewTime(3, 2f)), "not in the night");
        }

        /// <summary>Tester 2026-12-10: the tanner walked from the bench to the beam through the house. A walk between any two of a building's
        /// spots goes round its walls.</summary>
        [Test]
        public void WalksBetweenTheSpotsGoRoundTheWalls()
        {
            void Check(float[] body, SmokeTanSpots.Spot a, SmokeTanSpots.Spot b, string what)
            {
                var pts = new List<(float x, float z)> { (a.x, a.z) };
                int n = SmokeTanSpots.Around(body, a.x, a.z, b.x, b.z, out float c1x, out float c1z, out float c2x, out float c2z);
                if (n >= 1) pts.Add((c1x, c1z));
                if (n == 2) pts.Add((c2x, c2z));
                pts.Add((b.x, b.z));
                for (int i = 0; i + 1 < pts.Count; i++)
                    Assert.IsFalse(SmokeTanSpots.Crosses(body[0] + 0.004f, body[1] + 0.004f, body[2] - 0.004f, body[3] - 0.004f, pts[i].x, pts[i].z, pts[i + 1].x, pts[i + 1].z), $"{what}: leg {i} through the walls");
            }
            Assert.IsTrue(SmokeTanSpots.Crosses(SmokeTanSpots.TanBody[0], SmokeTanSpots.TanBody[1], SmokeTanSpots.TanBody[2], SmokeTanSpots.TanBody[3],
                -0.14f, -0.1f, -0.15f, 0.25f), "a walk from the bench to behind the house crosses it straight");
            foreach (SmokeTanSpots.Tan a in System.Enum.GetValues(typeof(SmokeTanSpots.Tan)))
                foreach (SmokeTanSpots.Tan b in System.Enum.GetValues(typeof(SmokeTanSpots.Tan)))
                    if (a != SmokeTanSpots.Tan.LoftRail && b != SmokeTanSpots.Tan.LoftRail) Check(SmokeTanSpots.TanBody, SmokeTanSpots.Of(a), SmokeTanSpots.Of(b), $"tannery {a} -> {b}");
            foreach (SmokeTanSpots.Smoke a in System.Enum.GetValues(typeof(SmokeTanSpots.Smoke)))
                foreach (SmokeTanSpots.Smoke b in System.Enum.GetValues(typeof(SmokeTanSpots.Smoke)))
                    if (a != SmokeTanSpots.Smoke.ChimneyTop && b != SmokeTanSpots.Smoke.ChimneyTop) Check(SmokeTanSpots.SmokeBody, SmokeTanSpots.Of(a), SmokeTanSpots.Of(b), $"smokehouse {a} -> {b}");
        }

        [System.Serializable]
        class LotList { public List<Lot> lots; }
    }
}
