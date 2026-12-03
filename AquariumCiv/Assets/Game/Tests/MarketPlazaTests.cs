using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;
using UnityEngine;
using Terrain = AquariumCiv.Sim.Settle.Terrain; // not UnityEngine.Terrain

namespace AquariumCiv.Tests
{
    /// <summary>
    /// #862 (animation-specs.md B84.0, B84.f): the town's market plaza. It comes with the town's market, beside the hall, never on the green,
    /// a lot, a yard or a path, flat, reachable, one per box; no new shop takes the green's rim; an old town save gets its plaza once on load
    /// (SettleState.Version 1 → 2) and nothing already built moves.
    /// </summary>
    public class MarketPlazaTests
    {
        static readonly (int seed, int preset)[] Runs = { (7, 0), (11, 1), (1, 2) };

        static void Log(string s)
        {
#if UNITY_2017_1_OR_NEWER
            Debug.Log("[Plaza] " + s);
#else
            TestContext.WriteLine("[Plaza] " + s);
#endif
        }

        static void Month(SimCore sim)
        {
            sim.Step();
            sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        /// <summary>A box grown to a town with its market hall (the market is added by hand if the town hasn't built one by year 40).</summary>
        internal static SimCore Town(int seed, int preset, int years = 55)
        {
            var cfg = new SimConfig { terrainPreset = preset, settle = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            while (sim.State.month < years * 12L) Month(sim);
            Assume.That(sim.State.era, Is.EqualTo(Era.Town), $"seed {seed}: a town by year {years}");
            if (!sim.Settlement.Has(LotKind.Market))
            {
                for (int slot = 0; slot < cfg.buildingSlots && sim.AddBuildingAt(BuildingType.Market, slot) == null; slot++) { }
                Month(sim);
            }
            Assume.That(sim.Settlement.Has(LotKind.Market), $"seed {seed}: the town has its market hall");
            return sim;
        }

        static List<int> CellsOf(Lot l)
        {
            var cells = new List<int>();
            SiteMap.RectCells(l.x, l.z, l.yaw, l.w, l.d, 0f, cells);
            return cells;
        }

        /// <summary>Why <paramref name="p"/> breaks B84.0's ground rules (null: it keeps them).</summary>
        static string Broken(Settlement st, Lot p)
        {
            var map = st.Map;
            float slope = 0f;
            var cells = CellsOf(p);
            foreach (int c in cells)
            {
                if (map.Green(c)) return $"green cell {c}";
                if (map.lot[c] != p.id) return $"cell {c} is lot {map.lot[c]}'s";
                if (map.YardAt(c) || map.CommonsAt(c)) return $"yard or commons cell {c}";
                if (map.Laid(c) || map.tier[c] >= PathNet.PathTier) return $"path cell {c}";
                if (map.Water(c)) return $"water cell {c}";
                slope += map.slope[c];
            }
            if (slope / cells.Count > Encyclopedia.PlazaMaxSlope) return $"slope {slope / cells.Count:0.00}";
            float dg = Terrain.Dist(p.x, p.z, map.greenX, map.greenZ);
            if (dg < Encyclopedia.PlazaGreenMin - 1e-3f || dg > Encyclopedia.PlazaGreenMax + 1e-3f) return $"green distance {dg:0.00}";
            if (p.door < 0 || !st.Net.Passable(p.door)) return "its open side isn't on the way";
            foreach (var o in st.Lots)
            {
                if (o.retired || o.open || o.id == p.id) continue;
                if (SiteMap.RectGap(o.x, o.z, o.yaw, o.w, o.d, p.x, p.z, p.yaw, p.w, p.d) < 0f) return $"overlaps lot {o.id} ({o.kind})";
            }
            return null;
        }

        [Category("Slow")]
        [Test]
        public void ThePlazaComesWithTheTownsMarket_BesideTheHall_OffTheGreen_Flat_OnePerBox()
        {
            int placed = 0;
            foreach (var (seed, preset) in Runs)
            {
                var sim = Town(seed, preset);
                var st = sim.Settlement;
                var plazas = st.Lots.Where(l => l.kind == LotKind.Plaza && !l.retired).ToList();
                Log($"seed {seed}/{preset}: {plazas.Count} plaza(s) {string.Join(", ", plazas.Select(p => $"#{p.id} at {p.x:0.00},{p.z:0.00} yaw {p.yaw:0}"))}");
                Assert.LessOrEqual(plazas.Count, 1, $"seed {seed}: one plaza per box");
                if (plazas.Count == 0) { Assert.IsTrue(st.WantsPlaza(), "no plaza only while one is still wanted (no ground fitted)"); continue; }
                placed++;
                var p = plazas[0];
                Assert.AreEqual(0, p.buildingId, "the plaza is no economy building");
                Assert.IsNull(Broken(st, p), $"seed {seed}: {Broken(st, p)}");
                var hall = st.Lots.First(l => l.kind == LotKind.Market && !l.retired);
                float gap = SiteMap.RectGap(hall.x, hall.z, hall.yaw, hall.w, hall.d, p.x, p.z, p.yaw, p.w, p.d);
                Log($"seed {seed}: {gap:0.00} u from the hall");
                Assert.Less(gap, 1.0f, $"seed {seed}: beside the market hall (gap {gap:0.00})");
                // ten more years: still the one plaza, where it was
                float x = p.x, z = p.z;
                for (int m = 0; m < 120; m++) Month(sim);
                Assert.AreEqual(1, st.Lots.Count(l => l.kind == LotKind.Plaza && !l.retired), $"seed {seed}: still one plaza");
                Assert.AreEqual((x, z), (p.x, p.z), "lots never move");
            }
            Assert.Greater(placed, 0, "at least one of the runs' towns found room for its plaza");
        }

        [Category("Slow")]
        [Test]
        public void NoNewShopTakesTheGreensRim()
        {
            foreach (var (seed, preset) in Runs)
            {
                var sim = Town(seed, preset, 60);
                var st = sim.Settlement;
                int shops = 0;
                foreach (var l in st.Lots)
                {
                    if (l.retired || l.kind != LotKind.Shop) continue;
                    shops++;
                    foreach (int c in CellsOf(l)) Assert.IsFalse(st.Map.Green(c), $"seed {seed}: shop #{l.id} stands on a green cell");
                    float dg = Terrain.Dist(l.x, l.z, st.Map.greenX, st.Map.greenZ);
                    Assert.Greater(dg, SiteMap.GreenR, $"seed {seed}: shop #{l.id} off the green's rim ({dg:0.00} from the middle)");
                }
                Log($"seed {seed}/{preset}: {shops} shops, plaza {(st.Plaza() != null ? "yes" : "no")}");
            }
        }

        /// <summary>The save of a box from before #862: no plaza lot, its cells open again, settle version 1.</summary>
        static string OldSave(SimCore sim, out string lotsBefore)
        {
            var st0 = sim.State.settle;
            var p = sim.Settlement.Plaza();
            if (p != null)
            {
                foreach (int c in CellsOf(p)) if (st0.lot[c] == p.id) st0.lot[c] = 0;
                st0.lots.Remove(p);
            }
            st0.version = 1;
            lotsBefore = JsonUtility.ToJson(new LotList { lots = st0.lots });
            return JsonUtility.ToJson(sim.State);
        }

        [Category("Slow")]
        [Test]
        public void AnOldSaveWithAMarketGetsItsPlazaOnce_AndNothingElseMoves()
        {
            int migrated = 0;
            foreach (var (seed, preset) in Runs)
            {
                var cfg = new SimConfig { terrainPreset = preset, settle = true, buildingSlots = 30 };
                var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                while (!sim.Settlement.Has(LotKind.Market) && sim.State.month < 40 * 12L) Month(sim);
                for (int m = 0; m < 12; m++) Month(sim);
                if (sim.Settlement.Plaza() == null) continue;
                var json = OldSave(sim, out var lotsBefore);

                SimCore Load(string j) => new SimCore(cfg, JsonUtility.FromJson<SimState>(j));
                var a = Load(json);
                var w = a.Settlement; // the first use migrates
                Assert.AreEqual(SettleState.Version, a.State.settle.version);
                var plaza = w.Plaza();
                Assert.IsNotNull(plaza, $"seed {seed}: the old box gets its plaza on load");
                Assert.IsNull(Broken(w, plaza), $"seed {seed}: {Broken(w, plaza)}");
                var others = a.State.settle.lots.Where(l => l.id != plaza.id).ToList();
                Assert.AreEqual(lotsBefore, JsonUtility.ToJson(new LotList { lots = others }), $"seed {seed}: nothing already built moves");
                // only once: a migrated save loads unchanged, and the same old save migrates the same way
                var again = Load(JsonUtility.ToJson(a.State)); _ = again.Settlement;
                Assert.AreEqual(JsonUtility.ToJson(a.State), JsonUtility.ToJson(again.State), "no second migration");
                var b = Load(json); _ = b.Settlement;
                Assert.AreEqual(JsonUtility.ToJson(a.State), JsonUtility.ToJson(b.State), "deterministic");
                Log($"seed {seed}: migrated, plaza #{plaza.id}");
                migrated++;
            }
            Assert.Greater(migrated, 0, "at least one run's box had a plaza to migrate");
        }

        [Category("Slow")]
        [Test]
        public void AnOldGrownTownSaveMigratesOnce_AndNothingMoves()
        {
            var sim = Town(7, 0);
            var json = OldSave(sim, out var lotsBefore);
            var a = new SimCore(sim.Config, JsonUtility.FromJson<SimState>(json));
            var w = a.Settlement;
            Assert.AreEqual(SettleState.Version, a.State.settle.version, "migrated once either way");
            var others = a.State.settle.lots.Where(l => l.kind != LotKind.Plaza).ToList();
            Assert.AreEqual(lotsBefore, JsonUtility.ToJson(new LotList { lots = others }), "nothing already built moves");
            Log($"a full town at year 55: plaza on load {(w.Plaza() != null ? "found room" : "none (stalls stay on the green)")}");
        }

        [Test]
        public void AMigrationStepOnlyAdds_AVillageSaveGetsNoPlaza()
        {
            var cfg = new SimConfig { settle = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(7, cfg));
            while (sim.State.month < 12 * 12L) Month(sim);
            Assume.That(sim.State.era, Is.LessThan(Era.Town));
            sim.State.settle.version = 1;
            var before = string.Join(";", sim.State.settle.lots.Select(l => l.id + ":" + l.x + "," + l.z));
            var a = new SimCore(cfg, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));
            _ = a.Settlement;
            Assert.AreEqual(SettleState.Version, a.State.settle.version, "the version moves on");
            Assert.IsNull(a.Settlement.Plaza(), "no plaza before the town");
            Assert.AreEqual(before, string.Join(";", a.State.settle.lots.Select(l => l.id + ":" + l.x + "," + l.z)), "nothing moves, nothing is added");
        }

        [Test]
        public void TheStallsGrowFromThreeToFive()
        {
            Assert.AreEqual(3, TownStalls.PlazaStalls(22));
            Assert.AreEqual(3, TownStalls.PlazaStalls(33));
            Assert.AreEqual(4, TownStalls.PlazaStalls(34));
            Assert.AreEqual(5, TownStalls.PlazaStalls(46));
            Assert.AreEqual(5, TownStalls.PlazaStalls(90));
        }

        /// <summary>Tester p9: three and four stalls on the plaza keep a person's width (<see cref="TownStalls.StallGap"/>) between their
        /// footprints (they heaped into one, shoppers standing in them), or as much as the plaza's depth leaves behind a side counter flush
        /// with the open front (0.08 in a full 0.72 x 0.62 plaza). polish-p9 resume: and every counter stands inside the plaza (the side ones
        /// stood past the open front, on the green: 0.11 out of seed 7's 0.61 x 0.53 plaza, PeopleViewTests.ADay's slot on the market lot).</summary>
        [TestCase(3, 0.72f, 0.62f), TestCase(4, 0.72f, 0.62f), TestCase(3, 0.61f, 0.53f), TestCase(4, 0.61f, 0.53f)]
        public void TesterP9_PlazaStalls_KeepAPersonsWidthApart(int n, float w, float d)
        {
            float hw = w * 0.5f, hd = d * 0.5f;
            float room = d - TownStalls.StallInset - TownStalls.StallD - TownStalls.StallW, gap = System.Math.Min(TownStalls.StallGap, room);
            var spots = TownStalls.PlazaLocalSpots(w, d, n);
            Assert.AreEqual(n, spots.Count);
            var boxes = new List<(float x0, float x1, float z0, float z1)>();
            foreach (var (x, z) in spots)
            {
                bool side = TownStalls.IsSide(w, x);
                float ax = (side ? TownStalls.StallD : TownStalls.StallW) * 0.5f, az = (side ? TownStalls.StallW : TownStalls.StallD) * 0.5f;
                boxes.Add((x - ax, x + ax, z - az, z + az));
                Assert.LessOrEqual(System.Math.Abs(x) + ax, hw + 1e-4f, "inside the plaza's width");
                Assert.LessOrEqual(System.Math.Abs(z) + az, hd + 1e-4f, "inside the plaza's depth");
            }
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    var a = boxes[i]; var b = boxes[j];
                    float gx = System.Math.Max(a.x0 - b.x1, b.x0 - a.x1), gz = System.Math.Max(a.z0 - b.z1, b.z0 - a.z1);
                    Assert.GreaterOrEqual(System.Math.Max(gx, gz), gap - 1e-4f, $"stalls {i} and {j} of {n} ({w} x {d})");
                }
        }

        [System.Serializable]
        class LotList { public List<Lot> lots; }
    }
}
