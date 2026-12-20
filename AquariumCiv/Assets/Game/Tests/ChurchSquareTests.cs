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
    /// #861 (animation-specs.md B83.0, B83.f "Layout"): the church square and the grown town square. The church comes with its own paved
    /// square in front of its door (an open lot, <see cref="LotKind.ChurchSquare"/>): squared with the church, on free ground, walked on, never
    /// over another lot; an old save with a church gets it once on load (SettleState.Version 2 → 3) and nothing already built moves. The grown
    /// town's square paves only free cells: never a lot or beside one, a yard, or the statue's ring; no building moves.
    /// </summary>
    public class ChurchSquareTests
    {
        static readonly (int seed, int preset)[] Runs = { (7, 0), (11, 1), (1, 2) };

        static void Log(string s)
        {
#if UNITY_2017_1_OR_NEWER
            Debug.Log("[ChurchSquare] " + s);
#else
            TestContext.WriteLine("[ChurchSquare] " + s);
#endif
        }

        static void Month(SimCore sim)
        {
            sim.Step();
            sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        /// <summary>A box grown until its church stands (and a year more), or null by year 60.</summary>
        static SimCore WithChurch(int seed, int preset, int extraYears = 1)
        {
            var cfg = new SimConfig { terrainPreset = preset, settle = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            while (sim.Settlement.Church() == null && sim.State.month < 60 * 12L) Month(sim);
            if (sim.Settlement.Church() == null) return null;
            for (int m = 0; m < 12 * extraYears; m++) Month(sim);
            return sim;
        }

        static List<int> CellsOf(Lot l)
        {
            var cells = new List<int>();
            SiteMap.RectCells(l.x, l.z, l.yaw, l.w, l.d, 0f, cells);
            return cells;
        }

        /// <summary>Why <paramref name="sq"/> breaks B83.0's rules for the church square (null: it keeps them).</summary>
        static string Broken(Settlement st, Lot sq)
        {
            var map = st.Map;
            var church = st.Church();
            if (church == null) return "no church";
            if (System.Math.Abs(System.Math.IEEERemainder(sq.yaw - church.yaw, 360.0)) > 0.01) return $"not squared with the church ({sq.yaw:0} vs {church.yaw:0})";
            church.Front(out float fx, out float fz);
            // its back edge is the church's front (the gap), and the church's door is on it
            float back = (sq.x - church.x) * fx + (sq.z - church.z) * fz - sq.d / 2f;
            if (System.Math.Abs(back - (church.d / 2f + Placer.ChurchSquareGap)) > 0.01f) return $"not before the door (back edge {back:0.000} out, church front {church.d / 2f:0.000})";
            float across = System.Math.Abs((sq.x - church.x) * -fz + (sq.z - church.z) * fx);
            if (across > sq.w / 2f - ChurchDressing_DoorHalf) return $"the door isn't on it ({across:0.00} across)";
            var cells = CellsOf(sq);
            foreach (int c in cells)
            {
                if (map.lot[c] != sq.id) return $"cell {c} is lot {map.lot[c]}'s";
                if (map.YardAt(c) || map.CommonsAt(c)) return $"yard or commons cell {c}";
                if (map.Water(c)) return $"water cell {c}";
                if (!st.Net.Passable(c)) return $"cell {c} isn't walked on";
                if (Terrain.Dist(SiteMap.CXc(c), SiteMap.CZc(c), map.greenX, map.greenZ) < SiteMap.GreenR - Placer.ChurchSquareGreenRim) return $"cell {c} takes the green's middle";
            }
            foreach (var o in st.Lots)
            {
                if (o.retired || o.open || o.id == sq.id) continue;
                if (SiteMap.RectGap(o.x, o.z, o.yaw, o.w, o.d, sq.x, sq.z, sq.yaw, sq.w, sq.d) < 0f) return $"overlaps lot {o.id} ({o.kind})";
            }
            if (!SettleChecks.ReachFromGreen(map)[sq.door]) return "its front isn't on the way from the green";
            return null;
        }
        const float ChurchDressing_DoorHalf = 0.04f;

        [Category("Slow")]
        [Test]
        public void TheChurchComesWithItsSquare_BeforeTheDoor_OnFreeGround_WalkedOn()
        {
            int squares = 0, churches = 0;
            foreach (var (seed, preset) in Runs)
            {
                var sim = WithChurch(seed, preset);
                if (sim == null) { Log($"seed {seed}: no church by year 60"); continue; }
                churches++;
                var st = sim.Settlement;
                var sq = st.ChurchSquare();
                var church = st.Church();
                Log($"seed {seed}: church at ({church.x:0.00},{church.z:0.00}) {Terrain.Dist(church.x, church.z, st.GreenX, st.GreenZ):0.00} from the green; square {(sq == null ? "none" : $"{sq.w:0.00} x {sq.d:0.00}")}");
                if (sq == null) continue;
                squares++;
                Assert.IsNull(Broken(st, sq), $"seed {seed}: {Broken(st, sq)}");
                // #979: a church beside the green: its square is the forecourt onto the green, the green the rest of the room
                if (st.ChurchByGreen)
                    Assert.Less(Terrain.Dist(sq.x, sq.z, st.GreenX, st.GreenZ) - sq.d * 0.5f, TownSquare.GrownR + 0.05f, "the forecourt opens onto the green: room for the table and the ring");
                else Assert.GreaterOrEqual(sq.w, Encyclopedia.ChurchSquareW * 0.8f - 1e-3f, "room for the table and the ring");
                Assert.AreEqual(1, st.Lots.Count(l => !l.retired && l.kind == LotKind.ChurchSquare), "one per box");
                Assert.AreEqual(Settlement.ChurchSquareLotId, sq.id, "its own id (the town's other lots don't re-roll)");
                // the church is still reached from the green (its door stands on the square)
                Assert.IsTrue(SettleChecks.ReachFromGreen(st.Map)[church.door], $"seed {seed}: the church's door is reached over the square");
                Assert.AreEqual(0, SettleChecks.Check(st, sim.State.buildings).overlaps, "no lot overlaps another");
            }
            Assert.Greater(churches, 0, "a run built its church");
            Assert.AreEqual(churches, squares, "every church came with its square");
        }

        [Category("Slow")]
        [Test]
        public void TheSquareIsNeverWornIntoAPath()
        {
            var sim = WithChurch(7, 0, 4);
            Assume.That(sim, Is.Not.Null);
            var sq = sim.Settlement.ChurchSquare();
            Assume.That(sq, Is.Not.Null);
            foreach (int c in CellsOf(sq)) Assert.Less(sim.Settlement.Map.tier[c], PathNet.Trail, $"cell {c} on the church square wore into a path");
        }

        /// <summary>The save of a box from before #861: no church square, its cells open again, settle version 2.</summary>
        static string OldSave(SimCore sim, out string lotsBefore)
        {
            var st0 = sim.State.settle;
            var sq = sim.Settlement.ChurchSquare();
            if (sq != null)
            {
                foreach (int c in CellsOf(sq)) if (st0.lot[c] == sq.id) st0.lot[c] = 0;
                st0.lots.Remove(sq);
            }
            st0.version = 2;
            lotsBefore = JsonUtility.ToJson(new LotList { lots = st0.lots });
            return JsonUtility.ToJson(sim.State);
        }

        [Category("Slow")]
        [Test]
        public void AnOldSaveWithAChurchGetsItsSquareOnce_AndNothingElseMoves()
        {
            int migrated = 0;
            foreach (var (seed, preset) in Runs)
            {
                var sim = WithChurch(seed, preset);
                if (sim == null || sim.Settlement.ChurchSquare() == null) continue;
                var json = OldSave(sim, out var lotsBefore);
                SimCore Load(string j) => new SimCore(sim.Config, JsonUtility.FromJson<SimState>(j));
                var a = Load(json);
                var w = a.Settlement; // the first use migrates
                Assert.AreEqual(SettleState.Version, a.State.settle.version);
                var sq = w.ChurchSquare();
                Assert.IsNotNull(sq, $"seed {seed}: the old box gets its church square on load (the ground it had is free)");
                Assert.IsNull(Broken(w, sq), $"seed {seed}: {Broken(w, sq)}");
                var others = a.State.settle.lots.Where(l => l.id != sq.id).ToList();
                Assert.AreEqual(lotsBefore, JsonUtility.ToJson(new LotList { lots = others }), $"seed {seed}: nothing already built moves");
                var again = Load(JsonUtility.ToJson(a.State)); _ = again.Settlement;
                Assert.AreEqual(JsonUtility.ToJson(a.State), JsonUtility.ToJson(again.State), "no second migration");
                var b = Load(json); _ = b.Settlement;
                Assert.AreEqual(JsonUtility.ToJson(a.State), JsonUtility.ToJson(b.State), "deterministic");
                migrated++;
            }
            Assert.Greater(migrated, 0, "at least one run's box had a church square to migrate");
        }

        [Category("Slow")]
        [Test]
        public void AnOldSaveWithTheGroundTakenGetsNoSquare_AndTheChurchStays()
        {
            var sim = WithChurch(7, 0);
            Assume.That(sim, Is.Not.Null);
            var json = OldSave(sim, out _);
            // a lot on the ground before the door: a later home took it in the old box
            var state = JsonUtility.FromJson<SimState>(json);
            var church = state.settle.lots.First(l => l.kind == LotKind.Church && !l.retired);
            church.Front(out float fx, out float fz);
            int blockId = 999_000;
            var block = new Lot { id = blockId, kind = LotKind.Hut, x = church.doorX + fx * 0.15f, z = church.doorZ + fz * 0.15f, yaw = church.yaw, w = 0.3f, d = 0.3f, door = -1 };
            var cells = new List<int>(); SiteMap.RectCells(block.x, block.z, block.yaw, block.w, block.d, 0f, cells);
            foreach (int c in cells) if (state.settle.lot[c] == 0) state.settle.lot[c] = blockId;
            state.settle.lots.Add(block);
            var a = new SimCore(sim.Config, state);
            Assert.IsNull(a.Settlement.ChurchSquare(), "no room before the door: no square");
            Assert.IsNotNull(a.Settlement.Church(), "the church stays");
            Assert.AreEqual(SettleState.Version, a.State.settle.version, "migrated (once) all the same");
        }

        [Category("Slow")]
        [Test]
        public void TheGrownSquarePavesOnlyFreeCells_AndNoBuildingMoves()
        {
            int paved = 0;
            Placer.GrowingCentre = false; // the old rule's widening at 34 heads (#1057's grown centre replaces it when the switch is on)
            try
            {
                foreach (var (seed, preset) in Runs)
                {
                    var sim = MarketPlazaTests.Town(seed, preset);
                    var st = sim.Settlement; var map = st.Map;
                    string before = JsonUtility.ToJson(new LotList { lots = st.Lots });
                    (float x, float z)? statue = (map.greenX + 0.5f, map.greenZ); // a statue on the ring (B81: 0.4 to 0.9 u out)
                    var cells = new List<int>();
                    TownSquare.DebugGrown = false;
                    TownSquare.GrownCells(st, sim.State.population, statue, cells);
                    Assert.AreEqual(0, cells.Count, "a town's square is the green alone");
                    TownSquare.DebugGrown = true;
                    TownSquare.GrownCells(st, sim.State.population, statue, cells);
                    foreach (int c in cells)
                    {
                        float x = SiteMap.CXc(c), z = SiteMap.CZc(c);
                        Assert.LessOrEqual(Terrain.Dist(x, z, map.greenX, map.greenZ), TownSquare.GrownR + 1e-3f);
                        Assert.AreEqual(0, map.lot[c], $"cell {c} is under a lot");
                        Assert.IsFalse(map.YardAt(c) || map.CommonsAt(c), $"cell {c} is a yard or the commons");
                        Assert.IsTrue(TownSquare.Free(map, c), $"cell {c} is beside a lot or a yard");
                        Assert.GreaterOrEqual(Terrain.Dist(x, z, statue.Value.x, statue.Value.z), StatueSpot.Clear, $"cell {c} is in the statue's clear ring");
                    }
                    Assert.AreEqual(before, JsonUtility.ToJson(new LotList { lots = st.Lots }), "no building moves");
                    Log($"seed {seed}: the grown square paves {cells.Count} free cells past the green");
                    paved += cells.Count;
                }
            }
            finally { TownSquare.DebugGrown = null; Placer.GrowingCentre = true; }
            Assert.Greater(paved, 0, "the grown square widens somewhere");
        }

        [Test]
        public void TheSquareGrowsAtThirtyFour()
        {
            Assert.AreEqual(SiteMap.GreenR, TownSquare.Radius(33));
            Assert.AreEqual(TownSquare.GrownR, TownSquare.Radius(34));
            Assert.Greater(TownSquare.EdgeR(20), TownSquare.Radius(20), "the grass edge is past the paving");
        }

        class LotList { public List<Lot> lots; }
    }
}
