using System;
using System.Collections.Generic;
using System.Diagnostics;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.SimTests
{
    [Explicit("bench, #655")]
    public class PositionAtBench
    {
        [Test]
        public void VillagePositionAtPerFrame()
        {
            var cfg = new SimConfig { ecology = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(7, cfg));
            for (int i = 0; i < 12 * 14; i++) sim.Step();
            sim.ForceNextEra();
            for (int i = 0; i < 12 * 14; i++) sim.Step();
            var planner = LifePlanner.Wired(sim);
            var acts = new List<PersonActivity>();
            var t = new ViewTime(sim.State.month, 6.6f);
            planner.PlanAll(t, acts);
            TestContext.Out.WriteLine($"era {sim.State.era}, pop {sim.State.population}, planned {acts.Count}");
            const float dt = 1f / 60f;
            var sw = new Stopwatch();
            for (int sec = 0; sec < 60; sec++)
            {
                sw.Restart();
                int calls = 0;
                for (int f = 0; f < 60; f++)
                {
                    t = LifeClock.Advance(t, dt);
                    if (f % 12 == 0) planner.PlanAll(t, acts);
                    foreach (var a in acts) { planner.PositionAt(a.who, t, out _, out _); calls++; }
                }
                if (sec == 59)
                {
                    var bf = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
                    var ty = typeof(LifePlanner);
                    var byKey = (System.Collections.IDictionary)ty.GetField("byKey", bf).GetValue(planner);
                    object person = null; foreach (System.Collections.DictionaryEntry e in byKey) { person = e.Value; break; }
                    void Time(string name, Action act) { var w = Stopwatch.StartNew(); for (int i = 0; i < 2000; i++) act(); TestContext.Out.WriteLine($"  {name}: {w.Elapsed.TotalMilliseconds * 1000 / 2000:0.0} us/call"); }
                    var sync = ty.GetMethod("Sync", bf); var ens = ty.GetMethod("EnsureDay", bf); var prune = ty.GetMethod("PruneLive", bf);
                    var blocks = ty.GetMethod("BlocksOf", bf); var plan = ty.GetMethod("PlanPos", bf);
                    Time("PositionAt", () => planner.PositionAt(acts[0].who, t, out _, out _));
                    Time("Sync", () => sync.Invoke(planner, null));
                    Time("EnsureDay", () => ens.Invoke(planner, new object[] { t.day }));
                    Time("PruneLive", () => prune.Invoke(planner, new object[] { t }));
                    Time("BlocksOf", () => blocks.Invoke(planner, new object[] { person }));
                    Time("PlanPos", () => plan.Invoke(planner, new object[] { person, t.hour, 0f, 0f }));
                    Time("reflection only (Sync)", () => sync.Invoke(planner, null));
                    Time("sim.EcoPondCells", () => { var _ = sim.EcoPondCells; });
                    Time("sim.EcoGrownTrees", () => { var _ = sim.EcoGrownTrees; });
                    Time("sim.BeliefStage", () => { var _ = sim.BeliefStage; });
                    Time("sim.BeliefHalfNow", () => { var _ = sim.BeliefHalfNow; });
                    Time("sim.Settlement", () => { var _ = sim.Settlement; });
                    Time("RackSites.Moves", () => { var _ = RackSites.Moves(sim); });
                    Time("planner.IsValidPlace(fire)", () => planner.IsValidPlace(Place.Land(PlaceKind.Fire)));
                    Time("positions.TryGetPosition(fire)", () => planner.Positions.TryGetPosition(Place.Land(PlaceKind.Fire), out _, out _));
                }
                if (sec % 10 == 0 || sec == 59) TestContext.Out.WriteLine($"second {sec}: {sw.Elapsed.TotalMilliseconds / 60:0.000} ms/frame for {acts.Count} people, hour {t.hour:0.0}");
            }
        }
    }
}
