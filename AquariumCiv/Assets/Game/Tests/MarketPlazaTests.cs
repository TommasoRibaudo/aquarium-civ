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
            // Ignore, not Assume: Unity's Mono grows some seeds differently from .NET, and an inconclusive fails CI
            if (sim.State.era != Era.Town) Assert.Ignore($"seed {seed}: no town by year {years} on this runtime");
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
                if ((map.Laid(c) || map.tier[c] >= PathNet.PathTier) && !Placer.GrowingCentre) return $"path cell {c}"; // #1057: the stall square opens onto the green, where the paths meet it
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
                if (st.ChurchByGreen) // #979: the plaza is wanted against the green; it may stand off the hall, but joins the town centre
                    Assert.IsTrue(st.Centres.Exists(ce => ce.Joins(SquareCentres.Plaza) && ce.squares.Count >= 2), $"seed {seed}: the plaza joins the town centre");
                else Assert.Less(gap, 1.0f, $"seed {seed}: beside the market hall (gap {gap:0.00})");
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

        /// <summary>The broken rule for <paramref name="n"/> counters on a <paramref name="w"/> × <paramref name="d"/> plaza (null: kept): every counter
        /// inside the plaza, and a person's width (<see cref="TownStalls.StallGap"/>) between any two footprints.</summary>
        static string StallsBroken(int n, float w, float d)
        {
            float hw = w * 0.5f, hd = d * 0.5f;
            var spots = TownStalls.PlazaLocalSpots(w, d, n);
            if (spots.Count != n) return $"{spots.Count} spots for {n}";
            var boxes = spots.Select(s => TownStalls.Footprint(w, s.x, s.z)).ToList();
            foreach (var f in boxes)
                if (f.x0 < -hw - 1e-4f || f.x1 > hw + 1e-4f || f.z0 < -hd - 1e-4f || f.z1 > hd + 1e-4f) return $"a counter out of the plaza ({f.x0:0.000}..{f.x1:0.000}, {f.z0:0.000}..{f.z1:0.000})";
            for (int i = 0; i < n; i++)
                for (int j = i + 1; j < n; j++)
                {
                    var a = boxes[i]; var b = boxes[j];
                    float gx = System.Math.Max(a.x0 - b.x1, b.x0 - a.x1), gz = System.Math.Max(a.z0 - b.z1, b.z0 - a.z1);
                    if (System.Math.Max(gx, gz) < TownStalls.StallGap - 1e-4f) return $"stalls {i} and {j} {System.Math.Max(gx, gz):0.000} apart";
                }
            return null;
        }

        /// <summary>Tester p9: the stalls keep a person's width (<see cref="TownStalls.StallGap"/>) between their footprints (they heaped into one,
        /// shoppers standing in them) and stand inside the plaza (the side ones stood past the open front, on the green: 0.11 out of seed 7's
        /// 0.61 x 0.53 plaza). Sign-off 2026-12-03 (owner: stalls capped at what fits the plaza): every count the plaza is given now keeps
        /// both, at any population; a full 0.72 x 0.62 plaza holds 4 (the back row flush with the back edge), seed 7's 2 (one on each side).</summary>
        [TestCase(0.72f, 0.62f, 4), TestCase(0.61f, 0.53f, 2), TestCase(0.66f, 0.58f, 2), TestCase(0.70f, 0.60f, 2), TestCase(0.72f, 0.60f, 2)]
        public void TesterP9_PlazaStalls_KeepAPersonsWidthApart(float w, float d, int fits)
        {
            Assert.AreEqual(fits, TownStalls.PlazaStalls(90, w, d), $"{w} x {d} holds {fits}");
            foreach (int pop in new[] { 10, 22, 34, 46, 90 })
            {
                int n = TownStalls.PlazaStalls(pop, w, d);
                Assert.That(n, Is.InRange(1, TownStalls.PlazaStalls(pop)), $"pop {pop}: at least 1, never more than the population asks");
                Assert.IsNull(StallsBroken(n, w, d), $"{n} stalls on {w} x {d} (pop {pop})");
            }
        }

        /// <summary>Sign-off 2026-12-03: five never fit, and the cap never places more than <see cref="TownStalls.Fits"/> allows, on any plaza
        /// from tiny to full; there is always at least one counter.</summary>
        [Test]
        public void StallCap_AnyPlazaSize_EveryPlacedCounterFits_AtLeastOne()
        {
            for (float w = 0.40f; w <= 0.80f + 1e-4f; w += 0.01f)
                for (float d = 0.35f; d <= 0.70f + 1e-4f; d += 0.01f)
                {
                    Assert.IsFalse(TownStalls.Fits(w, d, 5) && w < 0.8f, $"five fit {w:0.00} x {d:0.00}?");
                    int n = TownStalls.PlazaStalls(90, w, d);
                    Assert.GreaterOrEqual(n, 1);
                    if (n > 1) Assert.IsNull(StallsBroken(n, w, d), $"{n} on {w:0.00} x {d:0.00}");
                }
        }

        /// <summary>Sign-off 2026-12-03 (owner: market stalls capped at what fits the plaza, no bigger plaza): real towns across several
        /// seeds, seed 7 among them. Whatever the plaza's size, the counters the sim keeps (the walk grid's stall cells), the box and the
        /// people use are the capped count: no two closer than a person's width, all inside the plaza, at most what fits, at least 1.</summary>
        [Category("Slow")]
        [Test]
        public void StallCap_RealTowns_CountersFitThePlaza([Values(7, 11, 1, 3, 23)] int seed)
        {
            int preset = seed == 11 ? 1 : seed == 1 ? 2 : 0;
            var sim = Town(seed, preset);
            var p = sim.Settlement.Plaza();
            Assume.That(p, Is.Not.Null, $"seed {seed}: the town found room for its plaza");
            int n = sim.Settlement.PlazaStallCount(p);
            Log($"seed {seed}/{preset}: plaza {p.w:0.00} x {p.d:0.00}, population {sim.State.population}, wish {TownStalls.PlazaStalls(sim.State.population)}, placed {n}");
            Assert.That(n, Is.InRange(1, TownStalls.PlazaStalls(sim.State.population)));
            Assert.IsTrue(n == 1 || TownStalls.Fits(p.w, p.d, n), $"seed {seed}: {n} fit");
            Assert.IsNull(n == 1 ? null : StallsBroken(n, p.w, p.d), $"seed {seed}");
            for (int k = n + 1; k <= TownStalls.PlazaStalls(sim.State.population); k++)
                Assert.IsFalse(TownStalls.Fits(p.w, p.d, k), $"seed {seed}: {k} would fit too: the cap took too few");
        }

        // ---------------- tester 2026-12-07 (owner "ok"): the plaza's stalls on level ground, off the neighbouring houses ----------------

        /// <summary>A living land staged to a town exactly as the debug panel's "Jump: a town box" does it in the game (CampCheats.StageCamp
        /// then StageVillage, with the game's config: 20 building slots, married births, moments, dilemmas): the big mists, the camp gate, the
        /// camp, the wood and the fire; the village forced, fed and given wood for five three-year skips, the town forced and four more, a
        /// bakery if none stands, four kids.</summary>
        internal static SimCore StagedTown(int seed)
        {
            var cfg = new SimConfig { settle = true, moments = true, ecology = true, marriedBirths = true, dilemmas = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            foreach (var (x, z) in new[] { (-1.6f, 0.6f), (-1.0f, -0.8f), (-2.0f, -0.2f), (1.6f, 0.9f), (0.8f, -0.9f) }) sim.DebugMistBig(x, z);
            sim.DebugOpenCampGate();
            for (int i = 0; i < 12 && sim.State.era != Era.Camp; i++) { var m = sim.Settlement.Map; sim.Mist(m.greenX + 0.5f, m.greenZ, 2f); sim.DebugSkipSeasons(1); }
            sim.DebugGrowFarWood();
            sim.MarkFirstWildWoodSeen();
            if (!sim.StockSetDown) sim.SetDownStock();
            sim.DebugFireStage(2);
            sim.DebugAddKids(2);
            void Grow(int steps)
            {
                for (int i = 0; i < steps; i++)
                {
                    sim.State.population = System.Math.Max(sim.State.population, 26);
                    sim.State.wood = 2000f; sim.State.food = System.Math.Max(sim.State.food, 200f);
                    for (int y = 0; y < 3; y++) { sim.Advance(sim.Config.StepHours * SimConfig.MonthsPerYear); if (sim.State.eraReady) sim.AdvanceEra(); }
                }
            }
            if (sim.State.era == Era.Camp) { sim.ForceNextEra(); Grow(5); }
            if (sim.State.era == Era.Village) { sim.ForceNextEra(); Grow(4); }
            if (!sim.State.buildings.Exists(b => b.type == BuildingType.Bakery)) sim.DebugBuild(BuildingType.Bakery);
            sim.DebugFillOpenJobs(); // as StageVillage
            sim.State.festivalUntilMonth = sim.State.month;
            sim.DebugAddKids(4);
            return sim;
        }

        static readonly int[] StagedSeeds = { 7, 1, 3, 5, 9, 11, 13, 15, 21, 42 };

        /// <summary>The towns the stall tests measure: staged living lands (the tester's box is seed 7) and grown old-slice towns.</summary>
        static IEnumerable<(string what, SimCore sim)> StallTowns()
        {
            foreach (int seed in StagedSeeds) yield return ($"staged living land, seed {seed}", StagedTown(seed));
            foreach (var (seed, preset) in Runs) yield return ($"old slice, seed {seed}/{preset}", Town(seed, preset));
        }

        /// <summary>World corners of each stall footprint the box draws (the settlement's nudged spots), with the plaza.</summary>
        static List<(float x, float z)[]> StallCorners(Settlement st, Lot p, int n)
        {
            var all = new List<(float x, float z)[]>();
            float r = p.yaw * (System.MathF.PI / 180f), cs = System.MathF.Cos(r), sn = System.MathF.Sin(r);
            foreach (var s in st.PlazaStallSpots(p, n))
            {
                var f = TownStalls.Footprint(s.side, s.x, s.z);
                var c = new (float x, float z)[4];
                int k = 0;
                foreach (var (lx, lz) in new[] { (f.x0, f.z0), (f.x1, f.z0), (f.x1, f.z1), (f.x0, f.z1) })
                    c[k++] = (p.x + lx * cs + lz * sn, p.z - lx * sn + lz * cs);
                all.Add(c);
            }
            return all;
        }

        /// <summary>Tester 2026-12-07: the stalls stood on a slope, 0.15 between their corners. The ground under each stall's footprint is
        /// levelled (the view's land with the plaza's pads, Terrain.OnPads): its four corners within 5 mm.</summary>
        [Category("Slow")]
        [Test]
        public void Tester1207_PlazaStalls_StandOnLevelGround()
        {
            var bad = new List<string>();
            int measured = 0;
            foreach (var (what, sim) in StallTowns())
            {
                var st = sim.Settlement; var p = st.Era == Era.Town ? st.Plaza() : null;
                if (p == null) { Log($"{what}: no plaza"); continue; }
                int n = st.PlazaStallCount(p);
                var spec = st.Terrain0;
                var pads = st.PlazaStallPads(p, n);
                int i = 0;
                foreach (var c in StallCorners(st, p, n))
                {
                    float lo = float.MaxValue, hi = float.MinValue, rawLo = float.MaxValue, rawHi = float.MinValue;
                    foreach (var (x, z) in c)
                    {
                        float raw = Terrain.Height(spec, x, z), h = Terrain.OnPads(pads, x, z, raw);
                        lo = System.MathF.Min(lo, h); hi = System.MathF.Max(hi, h); rawLo = System.MathF.Min(rawLo, raw); rawHi = System.MathF.Max(rawHi, raw);
                    }
                    measured++;
                    Log($"{what}: stall {i} corners {hi - lo:0.0000} apart (the land's own {rawHi - rawLo:0.000})");
                    if (hi - lo > 0.005f) bad.Add($"{what}: stall {i} stands on {hi - lo:0.000} of slope");
                    i++;
                }
            }
            Assert.That(measured, Is.GreaterThan(10), "enough stalls measured");
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
        }

        /// <summary>Tester 2026-12-07: the back stall's roof stood against the plank house's side (the plaza 0.01 off its neighbours, the counter
        /// 0.02 in). Every stall's footprint (its roof is inside it) keeps <see cref="TownStalls.HouseClear"/> from every neighbouring building's
        /// lot wherever the plaza has a spot for it that does (checked here by brute force: inside the plaza, a person's width from the other
        /// counters), still inside the plaza and a person's width from the next counter; and no stall stands nearer a house than its plain spot.
        /// A stall the plaza boxes in (no such spot) is logged, not failed: the owner's plan keeps the plaza and its count.</summary>
        [Category("Slow")]
        [Test]
        public void Tester1207_PlazaStallRoofs_ClearOfNeighbouringHouses()
        {
            var bad = new List<string>();
            int measured = 0, boxed = 0;
            foreach (var (what, sim) in StallTowns())
            {
                var st = sim.Settlement; var p = st.Era == Era.Town ? st.Plaza() : null;
                if (p == null) continue;
                int n = st.PlazaStallCount(p);
                var spots = st.PlazaStallSpots(p, n);
                float r = p.yaw * (System.MathF.PI / 180f), cs = System.MathF.Cos(r), sn = System.MathF.Sin(r);
                for (int i = 0; i < spots.Count; i++)
                {
                    var f = TownStalls.Footprint(spots[i].side, spots[i].x, spots[i].z);
                    Assert.That(f.x0 >= -p.w / 2 - 1e-3f && f.x1 <= p.w / 2 + 1e-3f && f.z0 >= -p.d / 2 - 1e-3f && f.z1 <= p.d / 2 + 1e-3f, Is.True, $"{what}: stall {i} inside the plaza");
                    for (int j = i + 1; j < spots.Count; j++)
                    {
                        var g = TownStalls.Footprint(spots[j].side, spots[j].x, spots[j].z);
                        float gap = System.MathF.Max(System.MathF.Max(f.x0 - g.x1, g.x0 - f.x1), System.MathF.Max(f.z0 - g.z1, g.z0 - f.z1));
                        Assert.That(gap, Is.GreaterThanOrEqualTo(TownStalls.StallGap - 1e-3f), $"{what}: stalls {i} and {j} a person's width apart");
                    }
                    float lx = (f.x0 + f.x1) / 2f, lz = (f.z0 + f.z1) / 2f, wx = p.x + lx * cs + lz * sn, wz = p.z - lx * sn + lz * cs;
                    float worst = float.MaxValue; Lot near = null;
                    foreach (var l in st.Lots)
                    {
                        if (l.retired || l.open || l.kind == LotKind.Plaza || l.kind == LotKind.ChurchSquare) continue;
                        float gp = SiteMap.RectGap(wx, wz, p.yaw, f.x1 - f.x0, f.z1 - f.z0, l.x, l.z, l.yaw, l.w, l.d);
                        if (gp < worst) { worst = gp; near = l; }
                    }
                    measured++;
                    var plain = TownStalls.PlazaLocalSpots(p.w, p.d, n)[i];
                    float plainGap = Gap(st, p, spots[i].side, plain.x, plain.z);
                    Log($"{what}: stall {i} {worst:0.000} from {near?.kind} #{near?.id} (its plain spot {plainGap:0.000})");
                    Assert.That(worst, Is.GreaterThanOrEqualTo(System.MathF.Min(plainGap, TownStalls.HouseClear) - 1e-3f), $"{what}: stall {i} no nearer a house than its plain spot");
                    if (worst >= TownStalls.HouseClear - 1e-3f) continue;
                    if (RoomFor(st, p, spots, i)) bad.Add($"{what}: stall {i}'s roof {worst:0.000} from {near.kind} #{near.id}, though the plaza has a spot {TownStalls.HouseClear} clear");
                    else { boxed++; Log($"{what}: stall {i} is boxed in ({worst:0.000})"); }
                }
            }
            Log($"{measured} stalls, {boxed} boxed in by their plaza");
            Assert.That(measured, Is.GreaterThan(10), "enough stalls measured");
            Assert.That(bad, Is.Empty, string.Join("\n", bad));
        }

        /// <summary>The smallest gap from a stall footprint at plaza-frame (<paramref name="x"/>, <paramref name="z"/>) to a neighbouring building's lot.</summary>
        static float Gap(Settlement st, Lot p, bool side, float x, float z)
        {
            float r = p.yaw * (System.MathF.PI / 180f), cs = System.MathF.Cos(r), sn = System.MathF.Sin(r);
            var f = TownStalls.Footprint(side, x, z);
            float lx = (f.x0 + f.x1) / 2f, lz = (f.z0 + f.z1) / 2f, wx = p.x + lx * cs + lz * sn, wz = p.z - lx * sn + lz * cs;
            float worst = float.MaxValue;
            foreach (var l in st.Lots)
                if (!l.retired && !l.open && l.kind != LotKind.Plaza && l.kind != LotKind.ChurchSquare)
                    worst = System.MathF.Min(worst, SiteMap.RectGap(wx, wz, p.yaw, f.x1 - f.x0, f.z1 - f.z0, l.x, l.z, l.yaw, l.w, l.d));
            return worst;
        }

        /// <summary>Brute force: is there a spot within the nudge's reach of stall <paramref name="i"/>'s plain spot, inside the plaza and a
        /// person's width (or the plain spots' gap, if less) from the other counters where they stand, that keeps <see cref="TownStalls.HouseClear"/>?</summary>
        static bool RoomFor(Settlement st, Lot p, List<(float x, float z, bool side)> spots, int i)
        {
            int n = spots.Count;
            var plain = TownStalls.PlazaLocalSpots(p.w, p.d, n);
            float PairGap((float x0, float x1, float z0, float z1) a, (float x0, float x1, float z0, float z1) b) =>
                System.MathF.Max(System.MathF.Max(a.x0 - b.x1, b.x0 - a.x1), System.MathF.Max(a.z0 - b.z1, b.z0 - a.z1));
            bool side = spots[i].side;
            for (float dx = -TownStalls.NudgeMax; dx <= TownStalls.NudgeMax + 1e-4f; dx += 0.0025f)
                for (float dz = -TownStalls.NudgeMax; dz <= TownStalls.NudgeMax + 1e-4f; dz += 0.0025f)
                {
                    float x = plain[i].x + dx, z = plain[i].z + dz;
                    var f = TownStalls.Footprint(side, x, z);
                    if (f.x0 < -p.w / 2 - 1e-4f || f.x1 > p.w / 2 + 1e-4f || f.z0 < -p.d / 2 - 1e-4f || f.z1 > p.d / 2 + 1e-4f) continue;
                    bool ok = true;
                    for (int j = 0; j < n && ok; j++)
                    {
                        if (j == i) continue;
                        float keep = System.MathF.Min(TownStalls.StallGap, PairGap(TownStalls.Footprint(side, plain[i].x, plain[i].z), TownStalls.Footprint(spots[j].side, plain[j].x, plain[j].z)));
                        if (PairGap(f, TownStalls.Footprint(spots[j].side, spots[j].x, spots[j].z)) < keep - 1e-3f) ok = false;
                    }
                    if (ok && Gap(st, p, side, x, z) >= TownStalls.HouseClear + 2e-3f) return true;
                }
            return false;
        }

        /// <summary>The nudge only moves what it must: no neighbours, the plain spots; a neighbour against one side wall moves that wall's
        /// counter in (away from it) and leaves the others.</summary>
        [Test]
        public void Tester1207_Nudge_MovesOnlyTheStallByTheHouse()
        {
            float w = 0.72f, d = 0.62f;
            int n = 3;
            var plain = TownStalls.PlazaLocalSpots(w, d, n);
            var none = TownStalls.NudgedSpots(w, d, n, 0f, 0f, 0f, new List<(float, float, float, float, float)>());
            for (int i = 0; i < n; i++) Assert.That((none[i].x, none[i].z), Is.EqualTo(plain[i]), "no neighbours: no move");
            // a house 0.01 past the plaza's left side (x < -w/2)
            var house = new List<(float, float, float, float, float)> { (-w / 2f - 0.01f - 0.2f, 0f, 0f, 0.4f, 0.4f) };
            var moved = TownStalls.NudgedSpots(w, d, n, 0f, 0f, 0f, house);
            int left = plain.FindIndex(s => s.x < -0.1f);
            Assert.That(moved[left].x, Is.GreaterThan(plain[left].x + 0.02f), "the left wall's counter moves in, away from the house");
            Assert.That(moved[left].side, Is.True, "it stays a side counter");
            for (int i = 0; i < n; i++) if (i != left) Assert.That((moved[i].x, moved[i].z), Is.EqualTo(plain[i]), "the others stay");
            var f = TownStalls.Footprint(true, moved[left].x, moved[left].z);
            Assert.That(f.x0 - (-w / 2f - 0.01f), Is.GreaterThanOrEqualTo(TownStalls.HouseClear - 1e-3f), "and keeps the room from the house");
        }

        /// <summary>The pads: flat inside, the land beyond the skirt, between them in the skirt.</summary>
        [Test]
        public void Tester1207_Pads_AreFlatInsideAndEaseOut()
        {
            var pads = new[] { new GroundPad { x = 0f, z = 0f, yaw = 30f, hw = 0.16f, hd = 0.12f, y = 1.05f } };
            Assert.That(Terrain.OnPads(pads, 0.05f, 0.03f, 1.2f), Is.EqualTo(1.05f).Within(1e-5f), "inside: the pad's level");
            Assert.That(Terrain.OnPads(pads, 0.5f, 0.5f, 1.2f), Is.EqualTo(1.2f).Within(1e-5f), "beyond the skirt: the land");
            float mid = Terrain.OnPads(pads, 0.2f * System.MathF.Cos(30f * (System.MathF.PI / 180f)), -0.2f * System.MathF.Sin(30f * (System.MathF.PI / 180f)), 1.2f); // 0.04 past the long side's end
            Assert.That(mid, Is.InRange(1.05f, 1.2f), "the skirt eases between");
            Assert.That(Terrain.OnPads(null, 0f, 0f, 1.2f), Is.EqualTo(1.2f), "no pads: the land");
        }

        [System.Serializable]
        class LotList { public List<Lot> lots; }
    }
}
