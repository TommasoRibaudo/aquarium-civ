// #861 (owner 2026-12-02): the church square's furniture (View/Beats/ChurchSquareDress.cs) keeps to the rim: the middle stays clear for the long
// table, the ritual's ring and the wedding rows (B83.c/d), as DanceClear keeps the rings off the lots. Every variant, the full
// square and a shrunken one; then the real wedding plans on grown towns with a church square (the planner's ring vs the furniture).
using System;
using System.Collections.Generic;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Settle;
using AquariumCiv.View;
using NUnit.Framework;
using UnityEngine;

namespace AnimBenchTests
{
    public class ChurchSquareDressTests
    {
        static readonly Vector2 Front = Vector2.down;

        static (float u, float v) Local(Vector2 c, Vector2 p)
        {
            var side = new Vector2(-Front.y, Front.x);
            return (Vector2.Dot(p - c, side), Vector2.Dot(p - c, Front));
        }

        [Test]
        public void EveryVariant_StandsOnTheRim_ClearOfTheTableTheRingTheRowsAndTheDance([Values(0, 1, 2)] int variant, [Values(1f, 0.8f)] float scale)
        {
            float hw = Encyclopedia.ChurchSquareW * 0.5f * scale, hd = Encyclopedia.ChurchSquareD * 0.5f * scale;
            var c = new Vector2(0.3f, -0.2f);
            var items = new List<SquareItem>();
            ChurchSquareDress.Items(variant, c, Front, hw, hd, items);
            string tag = $"variant {variant} ({SquareFurniture.Names[variant]}) at {scale:0.00}";
            Assert.GreaterOrEqual(items.FindAll(i => i.kind == SquareThing.Bench).Count, scale >= 1f ? 2 : 1, tag + ": benches (two on a full square)");
            TestContext.Progress.WriteLine($"{tag}: {string.Join(", ", items.ConvertAll(i => $"{i.kind} ({Local(c, i.at).u:0.000},{Local(c, i.at).v:0.000})"))}");
            if (variant == 1) // dress 2 (owner 2026-12-02): the pick's tree, two benches and the lamp on the smaller square (0.88 x 0.72) too
                Assert.AreEqual("Tree, Bench, Bench, Lamp", string.Join(", ", items.ConvertAll(i => i.kind.ToString())), tag);
            // the church door (the lot's doorX: 0.07 out of the church's front; the square starts ChurchSquareGap out of it) and what a big day puts there
            var door = c - Front * (hd + Placer.ChurchSquareGap) + Front * 0.07f;
            var side = new Vector2(-Front.y, Front.x);
            var tableMid = c + Front * 0.05f; // CampLife.ChurchTableOut (not in AnimBench)
            const float PoleInset = 0.06f; // CampLife.PoleInset
            var poles = new[] { c - Front * (hd - PoleInset) - side * (hw - PoleInset), c - Front * (hd - PoleInset) + side * (hw - PoleInset) };
            float ring = SquareFurniture.RingR(hw, hd);
            foreach (var it in items)
            {
                foreach (var p in it.Samples())
                {
                    var (u, v) = Local(c, p);
                    // dress 2: in from the kerb and inside the paving's rounded corners (the 2026-12-02 shots had them hanging over)
                    float inset = SquareFurniture.EdgeIn - 1e-3f, rc = AquariumCiv.Sim.SquareCentres.ChurchCorner;
                    Assert.LessOrEqual(Mathf.Abs(u), hw - inset, $"{tag}: the {it.kind} is on the square (across)");
                    Assert.LessOrEqual(Mathf.Abs(v), hd - inset, $"{tag}: the {it.kind} is on the square (along)");
                    float ou = Mathf.Abs(u) - (hw - rc), ov = Mathf.Abs(v) - (hd - rc);
                    Assert.IsFalse(ou > 0f && ov > 0f && Mathf.Sqrt(ou * ou + ov * ov) > rc - inset, $"{tag}: the {it.kind} at ({u:0.00},{v:0.00}) is inside the paving's rounded corner");
                    Assert.GreaterOrEqual((p - c).magnitude, ring + SquareFurniture.RingClear - 1e-3f, $"{tag}: the {it.kind} at ({u:0.00},{v:0.00}) keeps out of the ritual's ring (r {ring:0.00})");
                    var (tu, tv) = Local(tableMid, p);
                    bool onTable = Mathf.Abs(tu) < 0.46f + 0.03f && Mathf.Abs(tv) < PropGeo.BenchOut + 0.06f;
                    Assert.IsFalse(onTable, $"{tag}: the {it.kind} at ({u:0.00},{v:0.00}) keeps off the long table and its benches");
                    for (int g = 0; g < 12; g++)
                        Assert.GreaterOrEqual((p - ChurchScenes.WeddingRowSpot(g, 12, door, Front)).magnitude, 0.06f, $"{tag}: the {it.kind} keeps off the wedding rows");
                    foreach (var pole in poles) Assert.GreaterOrEqual((p - pole).magnitude, 0.03f, $"{tag}: the {it.kind} keeps off a bunting pole");
                }
                // the sitters' spots in front of a bench are on the square and out of the ring too
                if (it.kind == SquareThing.Bench)
                    for (int s = 0; s < SquareItem.Seats; s++)
                    {
                        var (u, v) = Local(c, it.Before(s));
                        Assert.IsTrue(Mathf.Abs(u) <= hw && Mathf.Abs(v) <= hd, $"{tag}: a sitter stands up onto the square");
                    }
            }
            for (int a = 0; a < items.Count; a++)
                for (int b = a + 1; b < items.Count; b++)
                    Assert.Greater((items[a].at - items[b].at).magnitude, items[a].halfLong + items[b].halfLong * 0.5f, $"{tag}: the {items[a].kind} and the {items[b].kind} stand apart");
        }

        static void Month(SimCore sim)
        {
            sim.Step(); sim.State.simHours = sim.State.month * sim.Config.StepHours;
            if (sim.State.eraReady) sim.AdvanceEra();
        }

        /// <summary>The real wedding on the church square (LifePlanner's ring), on grown towns: no dancer on the furniture.</summary>
        [TestCase(7), TestCase(1), TestCase(11)]
        public void TheWeddingRingOnTheChurchSquare_MissesTheFurniture(int seed)
        {
            var cfg = new SimConfig { settle = true, moments = true, buildingSlots = 30 };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            for (int guard = 0; guard < 12 * 140 && (sim.State.era != Era.Town || sim.Settlement.ChurchSquare() == null); guard++) Month(sim);
            var sq = sim.Settlement.ChurchSquare(); var church = sim.Settlement.Church();
            Assume.That(sq != null && church != null, "a town with its church square");
            church.Front(out float fx, out float fz);
            var items = new List<SquareItem>();
            ChurchSquareDress.Items(SquareFurniture.Variant, new Vector2(sq.x, sq.z), new Vector2(fx, fz), sq.w * 0.5f, sq.d * 0.5f, items);
            var m = sim.DebugQueueMoment(MomentKind.Wedding);
            Assume.That(m, Is.Not.Null, "a wedding could be queued");
            var planner = LifePlanner.Wired(sim);
            var sc = planner.StageHeldMoment(m, new ViewTime(sim.State.month, 10f));
            Assume.That(sc, Is.Not.Null, planner.LastHeldWhyNot);
            var plan = sc.plan;
            int checkedPoints = 0;
            for (float turn = 0f; turn < 360f; turn += 10f)
                foreach (float k in new[] { 0.6f, 1f })
                {
                    double a = turn * Math.PI / 180.0;
                    var p = new Vector2(plan.centreX + (float)Math.Cos(a) * plan.ringRadius * k, plan.centreZ + (float)Math.Sin(a) * plan.ringRadius * k);
                    foreach (var it in items)
                    {
                        float near = 1e9f;
                        foreach (var q in it.Samples()) near = Mathf.Min(near, (q - p).magnitude);
                        Assert.GreaterOrEqual(near, 0.04f, $"seed {seed}: a dancer at ({p.x:0.00},{p.y:0.00}) (ring r {plan.ringRadius:0.00} at {plan.centreX:0.00},{plan.centreZ:0.00}) is on the {it.kind} (square {sq.w:0.00}x{sq.d:0.00} at {sq.x:0.00},{sq.z:0.00} yaw {sq.yaw:0})");
                    }
                    checkedPoints++;
                }
            Assert.Greater(checkedPoints, 0);
            TestContext.Progress.WriteLine($"seed {seed}: square {sq.w:0.00}x{sq.d:0.00} at ({sq.x:0.00},{sq.z:0.00}), ring r {plan.ringRadius:0.00} at ({plan.centreX:0.00},{plan.centreZ:0.00})");
        }
    }
}
