using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>polish-p9 Pass 5 (#441, live Pass 4: village seed 4242, "White wolf now" at 17.4): 20 people not in the scene stood under 0.45 u
    /// from the fire every frame (tavern drinkers, a kid at play, a kindling chopper, walkers into the fire place), and the cast came to 0.33 u on
    /// a walk leg. The box built as the live one; while the scene plays the planner's point for everyone is off the fire
    /// (<see cref="LifePlanner.SceneFireKeep"/>: the cast 0.39, the rest 0.45, opening out from the fire's keep over 0.6 s).
    /// #1056: the box plants its own wood now (no stray seed from outside) and seed 4245 grows the village with a tavern that 4242 did.</summary>
    public class WhiteWolfFireKeepTests
    {
        /// <summary>#1056: no stray seed falls from outside any more, so the box's wood is the Keeper's: the tree near the camp, then every
        /// earned seed round it, as a player plants them.</summary>
        static void Plant(SimCore sim)
        {
            var e = sim.State.eco; var land = sim.EcoGround;
            for (int k = 0; e.treeCell < 0 && sim.CanPlantTree && k < 12; k++)
            {
                float a = k / 12f * 6.2832f;
                if (sim.PlantTree(land.campX + 0.9f * (float)System.Math.Cos(a), land.campZ + 0.9f * (float)System.Math.Sin(a))) break;
            }
            for (int k = 0; e.treeCell >= 0 && sim.SeedsInPouch > 0 && k < 8; k++)
            {
                int n = e.seedSteps - sim.SeedsInPouch; float a = n * 2.4f, r = 0.2f + 0.03f * n;
                if (!sim.PlantTree(SiteMap.CXc(e.treeCell) + r * (float)System.Math.Cos(a), SiteMap.CZc(e.treeCell) + r * (float)System.Math.Sin(a))) break;
            }
        }

        internal static SimCore WolfVillage(int seed, out HeldMoment moment)
        {
            var cfg = new SimConfig { ecology = true, settle = true, moments = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            sim.DebugPlaceNearCamp(LifeSpecies.Thicket); sim.DebugPlaceNearCamp(LifeSpecies.Rabbits);
            for (int m = 0; m < 120 * 12 && sim.State.era < Era.Village; m++) { Plant(sim); sim.Step(); if (sim.State.eraReady) sim.AdvanceEra(); }
            if (sim.State.era < Era.Village) Assert.IsTrue(sim.ForceNextEra(), "a village");
            // grown as the live one: a tavern by the fire and a full crowd
            for (int m = 0; m < 80 * 12 && (sim.Settlement.Standing().All(l => l.kind != LotKind.Tavern) || sim.State.notables.Count(n => n.alive) < 12) && sim.State.era == Era.Village; m++) { Plant(sim); sim.Step(); }
            sim.DebugPlaceNearCamp(LifeSpecies.Thicket); sim.DebugPlaceNearCamp(LifeSpecies.Rabbits);
            sim.DebugReadyWolves();
            Assert.GreaterOrEqual(sim.DebugPlaceWolves(), 0, "wolves placed");
            Assert.IsTrue(sim.DebugWhiteWolfNow(), "the white wolf howls");
            sim.Step();
            var e = sim.State.chronicle.LastOrDefault(x => x.kind == SimCore.WhiteWolfKind);
            Assert.IsNotNull(e, "the white wolf's line");
            moment = sim.MomentOfEntry(e.id);
            Assert.IsNotNull(moment, "held as a moment");
            return sim;
        }

        [Test]
        public void WhileTheWhiteWolfPlays_NobodyOutsideItNearTheFire_TheCastOffItOnEveryLeg()
        {
            var sim = WolfVillage(4245, out var moment);
            var planner = LifePlanner.Wired(sim);
            var at = new ViewTime(sim.State.month, 17.4f);
            var sc = planner.StageHeldMoment(moment, at);
            Assert.IsNotNull(sc, planner.LastHeldWhyNot);
            float fx = sc.plan.geo.fireX, fz = sc.plan.geo.fireZ;
            var cast = new HashSet<int>(sc.plan.members.Select(m => m.key));
            TestContext.WriteLine($"era {sim.State.era}, {planner.People.Count} people, cast {cast.Count}, fire ({fx:0.00},{fz:0.00}), taverns {sim.Settlement.Standing().Count(l => l.kind == LotKind.Tavern)}");
            float minBy = 99f, minCast = 99f, minByPlanned = 99f; int byPlannedNear = 0, frames = 0;
            var who = new Dictionary<int, string>();
            for (float s = 0f; s < sc.plan.Duration; s += 0.1f)
            {
                var t = LifeClock.Advance(at, s);
                if (!planner.HeldMomentPlaying(sc, t)) break;
                frames++;
                foreach (var p in planner.People)
                {
                    if (!planner.PositionAt(p, t, out float x, out float z)) continue;
                    float d = Terrain.Dist(x, z, fx, fz);
                    bool inIt = cast.Contains(p.Key);
                    float want = LifePlanner.RampKeep(inIt ? LifePlanner.WhiteWolfCastKeep : LifePlanner.WhiteWolfBystanderKeep, s);
                    Assert.AreEqual(want, planner.SceneFireKeep(p, t, out _, out _), 1e-4f, $"{p} at {s:0.0} s: the ring");
                    Assert.GreaterOrEqual(d, want - 1e-3f, $"{p} ({(inIt ? "cast" : "not in it")}, {planner.Plan(p, t).kind} at {planner.Plan(p, t).place.kind}) {d:0.00} u from the fire at {s:0.0} s");
                    if (s >= LifePlanner.SceneKeepRamp) { if (inIt) minCast = System.Math.Min(minCast, d); else minBy = System.Math.Min(minBy, d); }
                    if (!inIt && planner.PositionAtPlanned(p, t, out float px, out float pz))
                    {
                        float dp = Terrain.Dist(px, pz, fx, fz);
                        minByPlanned = System.Math.Min(minByPlanned, dp);
                        if (dp < LifePlanner.WhiteWolfBystanderKeep) { byPlannedNear++; var a = planner.Plan(p, t); who[p.Key] = $"{a.kind}@{a.place.kind}{(a.moving ? " walking" : "")} {dp:0.00}"; }
                    }
                }
            }
            TestContext.WriteLine($"{frames} frames: by the plan alone {byPlannedNear} bystander-frames inside 0.45 (min {minByPlanned:0.00}): {string.Join(", ", who.Select(kv => kv.Key + " " + kv.Value))}");
            TestContext.WriteLine($"kept: bystanders min {minBy:0.00}, cast min {minCast:0.00}");
            Assert.Greater(frames, 20);
            Assert.Greater(byPlannedNear, 0, "the box reproduces the live one: uses by the fire while the scene plays");
            Assert.GreaterOrEqual(minBy, LifePlanner.WhiteWolfBystanderKeep - 1e-3f);
            Assert.GreaterOrEqual(minCast, LifePlanner.WhiteWolfCastKeep - 1e-3f);
            // over: no ring
            var after = LifeClock.Advance(at, sc.plan.Duration + 1f);
            foreach (var p in planner.People) Assert.AreEqual(0f, planner.SceneFireKeep(p, after, out _, out _));
        }

        [Test]
        public void TheRingOpensOutFromTheFiresKeep_NeverAJump()
        {
            Assert.AreEqual(CrowdAvoid.FireKeep, LifePlanner.RampKeep(0.45f, 0f), 1e-5f);
            Assert.AreEqual(0.45f, LifePlanner.RampKeep(0.45f, LifePlanner.SceneKeepRamp), 1e-5f);
            float speed = (0.45f - CrowdAvoid.FireKeep) / LifePlanner.SceneKeepRamp;
            Assert.LessOrEqual(speed, 0.35f, "opens at about a walk's pace (u/s)");
            float x = -0.45f + 0.3f, z = 0.05f;
            LifePlanner.PushOut(ref x, ref z, -0.45f, 0.05f, 0.45f);
            Assert.AreEqual(0.45f, Terrain.Dist(x, z, -0.45f, 0.05f), 1e-4f);
            Assert.AreEqual(0.05f, z, 1e-5f, "straight out from the middle");
        }
    }
}
