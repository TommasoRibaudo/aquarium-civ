using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;
using static AquariumCiv.Tests.SimCoreTests;

namespace AquariumCiv.Tests
{
    /// <summary>#67: when a job opens and no notable holds it, a suitable notable takes it (one chronicle line), without
    /// churn and without touching the economy.</summary>
    public class JobFillTests
    {
        static bool Worker(Notable n, SimCore sim) => n.alive && n.age >= 16f && n.age < sim.Config.retireAge;

        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void AnOpenJobGetsSomeoneWithinAYearOverManyYears()
        {
            int worstStreak = 0;
            foreach (int seed in new[] { 3, 11, 29 })
            {
                var sim = NewSim(seed);
                var empty = new System.Collections.Generic.Dictionary<string, int>();
                int fills = 0;
                for (int m = 0; m < 12 * 120; m++)
                {
                    sim.Step();
                    if (sim.State.eraReady) sim.AdvanceEra();
                    var workers = sim.State.notables.Where(n => Worker(n, sim)).ToList();
                    foreach (var job in sim.OpenJobs())
                    {
                        // fillable: no holder, and a crowded job exists to take someone from
                        bool vacant = !workers.Any(n => n.job == job);
                        bool fillable = workers.GroupBy(n => n.job).Any(g => g.Key != JobType.Elder && g.Count() >= 2);
                        empty[job] = vacant && fillable ? (empty.TryGetValue(job, out int c) ? c + 1 : 1) : 0;
                        if (empty[job] > worstStreak) { worstStreak = empty[job]; TestContext.WriteLine($"seed {seed} month {m} {job} streak {worstStreak} era {sim.State.era}"); }
                    }
                }
                fills = sim.State.chronicle.Count(e => e.kind == "job_fill");
                TestContext.WriteLine($"seed {seed}: {fills} job_fill lines, worst vacant streak so far {worstStreak} months");
                Assert.LessOrEqual(fills, 15, $"seed {seed}: job-change spam");
            }
            Assert.LessOrEqual(worstStreak, 12, "an open job stayed empty for more than a year while someone could take it");
        }

        [Test]
        public void TheFarmOpeningPullsOneGathererToTheFields()
        {
            var sim = NewSim(5);
            sim.ForceNextEra();
            sim.State.buildings.RemoveAll(b => b.type == BuildingType.Farm);
            sim.Step();
            var workers = sim.State.notables.Where(x => Worker(x, sim)).ToList();
            Assert.GreaterOrEqual(workers.Count, 3);
            foreach (var n in workers) { sim.DebugSetJob(n, JobType.Fisher); n.jobChangedMonth = -1000000; } // a crowded, valid job, free to move
            Assert.IsNotNull(sim.DebugBuild(BuildingType.Farm));
            sim.Step();
            var farmers = workers.Where(n => n.job == JobType.Farmer).ToList();
            Assert.AreEqual(1, farmers.Count);
            var line = sim.State.chronicle.Single(e => e.kind == "job_fill" && e.text.Contains("farm opened"));
            StringAssert.Contains("farm opened", line.text);
            StringAssert.Contains(farmers[0].FullName, line.text);
            sim.Step();
            Assert.AreEqual(1, workers.Count(n => n.job == JobType.Farmer), "no more than one farmer is drawn");
        }

        [Test]
        public void NobodyLeavesAJobTheyAloneHold()
        {
            var sim = NewSim(5); // camp era: gatherer, hunter, fisher, woodcutter need nothing built; the toolmaker needs the camp
            var workers = sim.State.notables.Where(x => Worker(x, sim)).ToList();
            var jobs = new[] { JobType.Fisher, JobType.Woodcutter, JobType.Gatherer };
            for (int i = 0; i < workers.Count; i++)
            {
                if (i < jobs.Length) sim.DebugSetJob(workers[i], jobs[i]);
                else workers[i].alive = false; // everyone left holds a job alone
            }
            workers = workers.Take(jobs.Length).ToList();
            Assert.AreEqual(jobs.Length, workers.Count, "need three workers for this test");
            var before = workers.Select(w => w.job).ToList();
            int lines = sim.State.chronicle.Count(e => e.kind == "job_fill");
            sim.Step(); // one month: no one is yet of age to make a crowd
            CollectionAssert.AreEqual(before, workers.Select(w => w.job).ToList());
            Assert.AreEqual(lines, sim.State.chronicle.Count(e => e.kind == "job_fill"));
        }

        [Test]
        public void ElderAndChildrenAreNeverPicked()
        {
            var sim = NewSim(5);
            sim.ForceNextEra();
            sim.State.buildings.RemoveAll(b => b.type == BuildingType.Farm);
            sim.Step();
            sim.DebugBuild(BuildingType.Farm);
            sim.Step();
            foreach (var n in sim.State.notables.Where(x => x.alive && (x.age < 16f || x.age >= sim.Config.retireAge)))
                Assert.AreNotEqual(JobType.Farmer, n.job);
        }

        /// <summary>Tester 2026-12-07: "Jump: a town box" raised its bakery last and jobs fill once a month, so the bakery stood without a baker
        /// for minutes. The staged town (the game's own recipe) has its baker at once, and every open job is held.</summary>
        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests (the staging lives 27 years)
        [Test]
        public void Tester1207_AStagedTownsBakeryHasABaker()
        {
            var sim = MarketPlazaTests.StagedTown(7);
            Assert.AreEqual(Era.Town, sim.State.era);
            Assert.That(sim.Count(BuildingType.Bakery), Is.GreaterThan(0), "a bakery stands");
            var workers = sim.State.notables.Where(n => Worker(n, sim)).ToList();
            TestContext.WriteLine(string.Join(", ", workers.GroupBy(n => n.job).Select(g => $"{g.Key} x{g.Count()}")));
            Assert.That(workers.Count(n => n.job == JobType.Baker), Is.GreaterThan(0), "the bakery has a baker");
            foreach (var job in new[] { JobType.Farmer, JobType.Woodcutter, JobType.Stallholder })
                Assert.That(workers.Any(n => n.job == job), Is.True, $"the staged town's {job} job is held (not everyone a sweeper)");
        }

        /// <summary>Tester 2026-12-07: the debug panel's "+Bakery" (SimCore.DebugBuild) fills the baker's job the same moment, even from someone who
        /// changed jobs lately; the month's own pass still waits (one a month, the three-year wait).</summary>
        [Test]
        public void Tester1207_DebugBuildFillsTheJobAtOnce_TheMonthStillWaits()
        {
            var sim = NewSim(5);
            sim.ForceNextEra(); sim.ForceNextEra();
            Assert.AreEqual(Era.Town, sim.State.era);
            sim.State.buildings.RemoveAll(b => b.type == BuildingType.Bakery);
            sim.Step();
            var workers = sim.State.notables.Where(x => Worker(x, sim)).ToList();
            Assume.That(workers.Count, Is.GreaterThanOrEqualTo(3));
            foreach (var n in workers) { sim.DebugSetJob(n, JobType.Sweeper); n.jobChangedMonth = sim.State.month; } // all changed just now
            // the month's pass: a bakery raised by the economy (not the debug build) waits for the three-year rule
            var twin = NewSim(5); twin.ForceNextEra(); twin.ForceNextEra(); twin.State.buildings.RemoveAll(b => b.type == BuildingType.Bakery); twin.Step();
            var tw = twin.State.notables.Where(x => Worker(x, twin)).ToList();
            foreach (var n in tw) { twin.DebugSetJob(n, JobType.Sweeper); n.jobChangedMonth = twin.State.month; }
            twin.State.buildings.Add(new Building { id = twin.State.NextId(), type = BuildingType.Bakery, slot = -1, foundedMonth = twin.State.month });
            twin.Step();
            Assert.That(tw.Count(n => n.job == JobType.Baker), Is.EqualTo(0), "normal play: nobody who changed lately takes the bakery in the month's pass");
            // the debug build: the baker now, one only
            sim.DebugBuild(BuildingType.Bakery);
            Assert.That(workers.Count(n => n.job == JobType.Baker), Is.EqualTo(1), "the debug build's baker is there at once");
            Assert.That(sim.State.chronicle.Count(e => e.kind == "job_fill" && e.text.Contains("bakery opened")), Is.EqualTo(1));
        }

        [Test]
        public void FillingDrawsNoDiceAndIsDeterministic()
        {
            var a = NewSim(21); var b = NewSim(21);
            for (int m = 0; m < 12 * 60; m++) { a.Step(); b.Step(); if (a.State.eraReady) a.AdvanceEra(); if (b.State.eraReady) b.AdvanceEra(); }
            Assert.AreEqual(string.Join(",", a.State.notables.Select(n => n.job)), string.Join(",", b.State.notables.Select(n => n.job)));
            Assert.AreEqual(JobTests.Economy(a.State), JobTests.Economy(b.State));
        }
    }
}
