using System;
using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.Life.Tests
{
    /// <summary>#1010, tasks (people-and-narrator §B4): work is a task, go there, steps of 8-20 s, a reason to stop the player can
    /// see. These watch the plans as played (sampled each half real second); nothing is forced.</summary>
    public class TaskTests
    {
        static (SimCore sim, LifePlanner planner) Grown(int seed, Era era, int extraYears)
        {
            var cfg = new SimConfig { settle = true, moments = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            long end = -1;
            for (int guard = 0; guard < 12 * 140; guard++)
            {
                sim.Step();
                sim.State.simHours = sim.State.month * sim.Config.StepHours;
                if (sim.State.eraReady && sim.State.era < era) sim.AdvanceEra();
                if (sim.State.era == era)
                {
                    if (end < 0) end = sim.State.month + 12L * extraYears;
                    if (sim.State.month >= end) break;
                }
            }
            Assert.AreEqual(era, sim.State.era, "grown");
            return (sim, LifePlanner.Wired(sim));
        }

        static bool IsWork(in PersonActivity a) =>
            a.source == ActivitySource.Schedule && a.Group is ActivityGroup.Work or ActivityGroup.Chore or ActivityGroup.Carry;

        struct Step { public float secs; public ActivityKind kind; public TaskEnd end; public float hour; }
        sealed class Task { public readonly List<Step> steps = new(); public float secs; public TaskEnd why; public string endedBy; public PersonRef who; public long day; }

        const float Dt = 0.5f;
        const float StepLo = 8f, StepHi = 20f;

        /// <summary>One person's tasks over the working stretch of a day, from first light to 17, read as the player sees it.</summary>
        static List<Task> TasksOf(LifePlanner pl, PersonRef who, long day)
        {
            var tasks = new List<Task>();
            Task cur = null; Step? st = null; (ActivityKind, Place, int) key = default;
            var t = new ViewTime(day, 5f);
            while (t.day == day && t.hour < 17f)
            {
                var a = pl.Plan(who, t);
                if (IsWork(a))
                {
                    var k = (a.kind, a.place, a.taskStep);
                    if (cur == null) { cur = new Task { who = who, day = day }; tasks.Add(cur); }
                    if (st == null || !k.Equals(key)) { if (st != null) cur.steps.Add(st.Value); st = new Step { kind = a.kind, hour = t.hour }; key = k; }
                    var s = st.Value; s.secs += Dt; if (a.taskEnd != TaskEnd.None) s.end = a.taskEnd; st = s;
                    cur.secs += Dt;
                }
                else if (a.moving && cur != null && a.kind == ActivityKind.Walk) cur.secs += Dt; // a walk inside the task (to the store)
                else if (cur != null)
                {
                    if (st != null) cur.steps.Add(st.Value);
                    cur.why = cur.steps.Count > 0 ? cur.steps[^1].end : TaskEnd.None; cur.endedBy = a.kind + "/" + a.source;
                    cur = null; st = null;
                }
                t = LifeClock.Advance(t, Dt);
            }
            if (cur != null) { if (st != null) cur.steps.Add(st.Value); cur.why = cur.steps.Count > 0 ? cur.steps[^1].end : TaskEnd.None; cur.endedBy = "17:00"; }
            return tasks;
        }

        static string Hist(IEnumerable<float> xs, float bin)
            => string.Join(" ", xs.GroupBy(x => (int)(x / bin)).OrderBy(g => g.Key).Select(g => $"{g.Key * bin:0}:{g.Count()}"));

        [TestCase(7, Era.Town)]
        [TestCase(11, Era.Village)]
        [TestCase(5, Era.Camp)]
        public void WorkIsATask_StepsOfSeconds_AndAReasonToStop(int seed, Era era)
        {
            var (sim, pl) = Grown(seed, era, 6);
            var tasks = new List<Task>();
            int days = 0;
            for (long day = sim.State.month; days < 3; day++)
            {
                days++;
                foreach (var who in pl.People) if (pl.StageOf(who) == LifeStage.Adult && !string.IsNullOrEmpty(pl.JobOf(who))) tasks.AddRange(TasksOf(pl, who, day)); // the working grown-ups
            }
            var steps = tasks.SelectMany(x => x.steps).ToList();
            var full = tasks.Where(x => x.endedBy != "17:00").ToList();
            float Median(IEnumerable<float> v) { var a = v.OrderBy(x => x).ToList(); return a.Count == 0 ? 0f : a[a.Count / 2]; }
            // a blink is a run of 3 s or less that isn't a step: the beats of a carry (the dip at the water, the basket tipped, the fish hung) are steps
            static bool Beat(ActivityKind k) => k is ActivityKind.FetchWater or ActivityKind.TipLoad or ActivityKind.HangFish;
            float blinks = steps.Count(s => s.secs <= 3f && !Beat(s.kind)) / (float)Math.Max(1, steps.Count);
            float longSteps = steps.Count(s => s.secs > 25f) / (float)Math.Max(1, steps.Count);
            float withWhy = full.Count(x => x.why != TaskEnd.None) / (float)Math.Max(1, full.Count);
            TestContext.WriteLine($"{era} seed {seed}: {tasks.Count} tasks, {steps.Count} steps over {days} days");
            TestContext.WriteLine($"task s: median {Median(tasks.Select(x => x.secs)):0.0}; histogram {Hist(tasks.Select(x => x.secs), 15)}");
            TestContext.WriteLine($"step s: median {Median(steps.Select(s => s.secs)):0.0}; histogram {Hist(steps.Select(s => s.secs), 5)}; blinks {blinks:P0}, over 25 s {longSteps:P0}");
            TestContext.WriteLine("why: " + string.Join(", ", full.GroupBy(x => x.why).Select(g => $"{g.Key} {g.Count()}")));
            TestContext.WriteLine("ended by (no reason): " + string.Join(", ", full.Where(x => x.why == TaskEnd.None).GroupBy(x => x.endedBy).OrderByDescending(g => g.Count()).Take(10).Select(g => $"{g.Key} {g.Count()}")));
            TestContext.WriteLine("no reason, last step: " + string.Join(", ", full.Where(x => x.why == TaskEnd.None).GroupBy(x => $"{x.steps[^1].kind}@{(int)x.steps[^1].hour}>{x.endedBy}").OrderByDescending(g => g.Count()).Take(12).Select(g => $"{g.Key} {g.Count()}")));
            TestContext.WriteLine("short tasks (<30 s) by kind: " + string.Join(", ", tasks.Where(x => x.secs < 30f && x.steps.Count > 0).GroupBy(x => x.steps[0].kind).OrderByDescending(g => g.Count()).Take(10).Select(g => $"{g.Key} {g.Count()}")));
            TestContext.WriteLine("blinks: " + string.Join(", ", tasks.SelectMany(x => x.steps.Select((st, i) => (st, i, n: x.steps.Count))).Where(z => z.st.secs <= 3f && !Beat(z.st.kind)).GroupBy(z => $"{z.st.kind}@{(int)z.st.hour} {(z.i == 0 ? "first" : z.i == z.n - 1 ? "last" : "mid")}").OrderByDescending(g => g.Count()).Take(14).Select(g => $"{g.Key} {g.Count()}")));
            TestContext.WriteLine("long steps by kind: " + string.Join(", ", steps.Where(s => s.secs > 25f).GroupBy(s => s.kind).OrderByDescending(g => g.Count()).Take(10).Select(g => $"{g.Key} {g.Count()}")));
            // The day's work (from 7, after the dawn's one job), as the spec asks: a task is about a minute or more, its steps seconds.
            var worked = tasks.Where(x => x.steps.Count > 0 && x.steps[0].hour >= 7f && x.endedBy != "17:00").ToList();
            var whole = worked.Where(x => !x.endedBy.StartsWith("Argue") && !x.endedBy.EndsWith("RoleBeat") && !x.endedBy.EndsWith("Scene")).ToList();
            float dayMedian = Median(whole.Select(x => x.secs));
            float stepMedian = Median(worked.SelectMany(x => x.steps).Where(s => !Beat(s.kind)).Select(s => s.secs));
            float reasons = whole.Count(x => x.why != TaskEnd.None) / (float)Math.Max(1, whole.Count);
            TestContext.WriteLine($"day's work: {whole.Count} whole tasks, median {dayMedian:0.0} s, steps median {stepMedian:0.0} s, with a reason {reasons:P0}");
            Assert.That(stepMedian, Is.InRange(StepLo, StepHi), "a step of work is seconds (8-20 s), not a block of half a minute");
            Assert.LessOrEqual(longSteps, 0.03f, "hardly a step over 25 s");
            Assert.LessOrEqual(blinks, 0.03f, "blinks (3 s or less, not a beat) near none");
            Assert.That(dayMedian, Is.InRange(50f, 95f), "a task of work is about a minute or more (60-90 s), not 20 s blocks");
            Assert.GreaterOrEqual(reasons, 0.95f, "a task ends for a reason the player sees (the basket full, the row done, the call, the light)");
        }
    }
}
