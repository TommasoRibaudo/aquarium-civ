using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;

namespace AquariumCiv.Tests
{
    /// <summary>The slice's sim: determinism, catch-up, time, and the care layer as Gate 1 decided it.</summary>
    public class SimCoreTests
    {
        internal static SimCore NewSim(int seed = 42, SimConfig cfg = null)
        {
            cfg ??= new SimConfig();
            return new SimCore(cfg, SimCore.NewWorld(seed, cfg));
        }

        internal static uint Fnv(string s)
        {
            uint h = 2166136261;
            foreach (char c in s) { h ^= c; h *= 16777619; }
            return h;
        }

        /// <summary>#893: the house-look line is left out: it names the household of the home nearest the green, which comes from placement
        /// (floats that differ between Mono and CoreCLR), and it is text only (HouseLookTests shows the economy is unchanged).</summary>
        internal static uint Fingerprint(SimState s)
        {
            string fp = s.population + "|" + s.month + "|" + s.rng.state + "|" + s.econRng.state + "|" + s.storyRng.state + "|" +
                        string.Join(",", s.buildings.Select(b => b.type + b.slot)) + "|" + string.Join("/", s.chronicle.Where(c => c.kind != "wish" && c.kind != SimCore.HouseLookKind).Select(c => c.text)) + "|" +
                        string.Join(",", s.notables.Select(n => n.FullName + n.age.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture)));
            return Fnv(fp);
        }

        /// <summary>A fingerprint of the slice world (seed 1234, 48 h). If this fails, a change altered the simulation:
        /// fine when meant (update the number in the same commit and say why), a bug when not.
        /// Eras (#23): nobody watches here, so the box stays a camp at its plateau and builds only camp types, and the
        /// chronicle notes that the village is ready.
        /// Life stages (#43): elders now start at 90, so nobody in these 48 years takes an apprentice.
        /// Notable counts (#26): the camp starts with 3 notables and births stop at 4 (was 5 and 12).
        /// Families (#26, user 2026-10-29): a normal 55–80 lifespan again (elders 45, eldest 60), and children under 16
        /// don't count against the era's max (familyRoom 2), so the camp has children; parents with fewer children first.
        /// Roles (#27): the founders choose a chief and the chronicle tells the camp's role stories; the text (and the ids
        /// the new lines take) change, the economy, the dice and the notables don't (JobTests.Economy is unchanged).
        /// Term flavour (#28): the chief's trait adds term lines and codas to the chronicle text; term lines take their own
        /// ids, so nothing else changes (JobTests.Economy is unchanged).
        /// Cards (#59): the lines that know too much wait for the town (a stand-in is told in their place) and the strange
        /// light is the Bright One's until the Lamp is used: text only, swapped after the dice, so with the cards off the
        /// number is the old one (and CardsTests shows the economy is the same).
        /// Read-through (#61): each era's own words, repeated events told in turn, roofed buildings for storms and pranks,
        /// codas never about the holder's own feud, the gossip's pairs, seasoned priests: text and roles only, the dice are
        /// drawn as before (JobTests.Economy and the pre-roles pins are unchanged).</summary>
        [Test]
        public void SliceWorldFingerprint()
        {
            var sim = NewSim(1234, new SimConfig { historyPruneYears = 0 });
            sim.Advance(48);
            Assert.AreEqual(Era.Camp, sim.State.era);
            Assert.IsTrue(sim.State.eraReady, "the camp waits at the village threshold");
            Assert.AreEqual(3632319809u, Fingerprint(sim.State), "slice world fingerprint"); // text batch 1 (2026-12-24): History wording only (no dice moved). #1033: only a wedded couple has children (a couple's own dice, off the economy's stream), singles court, a crowd spouse; the yearly rise's dice moved off the stream too. #1012: the story roll's friendship and rivalry are a rare spark and life makes the ties (the story stream moved; the two marks wait for a year with no other first);  #788/#790: the glance line "is slowing down" joins the chronicle once per elder, in its own id range (text only, no dice drawn, shared ids unchanged); #722 (3.3): the first snow says the spec's line with a kid (text only, the dice as before); #716: office and role lines (text only); #715: the weather and trait stories left the story stream; #82fix: quarrels gated on the box (text only); #67: job_fill lines; #74: the first "lost" story is the Left Sandal's (text only)
            var noRelics = NewSim(1234, new SimConfig { historyPruneYears = 0 });
            noRelics.RelicsOn = false;
            noRelics.Advance(48);
            Assert.AreEqual(3632319809u, Fingerprint(noRelics.State), "the same world without #74's relics: only the text moved");
            var before = NewSim(1234, new SimConfig { historyPruneYears = 0 });
            before.CardsOn = false;
            before.RelicsOn = false;
            before.Advance(48);
            Assert.AreEqual(3632319809u, Fingerprint(before.State), "the same world with #59's text swaps off"); // #715: the swapped lines (trait stand-ins, the strange light) are gone, so the same as with them on
        }

        [Test]
        public void SameSeedProducesSameWorld()
        {
            var a = NewSim(); var b = NewSim();
            a.Advance(48); b.Advance(48);
            Assert.AreEqual(JsonUtility.ToJson(a.State), JsonUtility.ToJson(b.State));
        }

        [Test]
        public void CatchUpEqualsLiveStepping()
        {
            var offline = NewSim(); var live = NewSim();
            offline.Advance(48);
            for (int i = 0; i < 48 * 60; i++) live.Advance(1.0 / 60); // one call per real minute
            Assert.AreEqual(JsonUtility.ToJson(offline.State.buildings), JsonUtility.ToJson(live.State.buildings));
            Assert.AreEqual(offline.State.population, live.State.population);
            Assert.AreEqual(string.Join("\n", offline.State.chronicle.Select(e => e.text)), string.Join("\n", live.State.chronicle.Select(e => e.text)));
        }

        [Test]
        public void OneRealHourIsOneGameYear()
        {
            var sim = NewSim();
            sim.Advance(1);
            Assert.AreEqual(12, sim.State.month);
        }

        [Test]
        public void AddMessIsCappedLikeNaturalMess()
        {
            var sim = NewSim();
            sim.AddMess(0.7f, 0.7f);
            sim.AddMess(0.7f, 0.7f);
            Assert.AreEqual(1f, sim.State.grime);
            Assert.AreEqual(1f, sim.State.overgrowth);
            sim.CleanAll();
            Assert.AreEqual(0f, sim.MessLevel);
        }

        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void MessIsCappedAndNothingIsLost()
        {
            var sim = NewSim();
            sim.Advance(48);
            int buildings = sim.State.buildings.Count;
            sim.Advance(24 * 30); // a month of neglect
            Assert.LessOrEqual(sim.State.grime, 1f);
            Assert.LessOrEqual(sim.State.overgrowth, 1f);
            Assert.GreaterOrEqual(sim.State.buildings.Count, buildings, "neglect must never remove buildings");
            Assert.GreaterOrEqual(sim.State.population, 5, "the civ never collapses");
        }

        [Test]
        public void WorkPaceDropIsLinearAndCappedAtAQuarter()
        {
            var sim = NewSim();
            sim.State.grime = sim.State.overgrowth = 0.5f; // mess level 0.5
            Assert.AreEqual(0.125f, sim.OutputPenalty, 1e-5f);
            sim.AddMess(1f, 1f);
            Assert.AreEqual(0.25f, sim.OutputPenalty, 1e-5f);
            Assert.AreEqual(75, CareConfig.WorkPacePercent(sim));
            Assert.AreEqual(0, CareConfig.SunlightPercent(sim));
        }

        [Test]
        public void GlassIsTwoThirdsOfTheMess()
        {
            var sim = NewSim();
            sim.State.overgrowth = 0f;
            sim.State.grime = 1f;
            Assert.AreEqual(2f / 3f, sim.MessLevel, 1e-5f);
        }

        [Test]
        public void MessNeverTouchesMood()
        {
            // Gate 1: the pace drop is the whole cost.
            var cfg = new SimConfig();
            var clean = NewSim(7, cfg); var messy = NewSim(7, cfg);
            for (int i = 0; i < 12; i++)
            {
                clean.CleanAll(); messy.State.grime = messy.State.overgrowth = 1f;
                clean.Step(); messy.Step();
            }
            Assert.AreEqual(clean.State.mood, messy.State.mood, 1e-5f);
            Assert.IsFalse(messy.State.chronicle.Any(e => e.kind == "grumble"), "the people never scold the Keeper");
        }

        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void MessSlowsGrowthOnlySlightly()
        {
            int popClean = 0, popMessy = 0;
            for (int seed = 1; seed <= 40; seed++)
            {
                var clean = NewSim(seed); var messy = NewSim(seed);
                for (int h = 0; h < 48; h++) { clean.CleanAll(); clean.Advance(1); messy.Advance(1); }
                popClean += clean.State.population; popMessy += messy.State.population;
            }
            TestContext.WriteLine($"mean pop clean {popClean / 40f:0.0}, neglected {popMessy / 40f:0.0}");
            Assert.Less(popMessy, popClean, "neglect must slow growth on average");
            Assert.Greater(popMessy, popClean * 0.75f, "...but only slightly");
        }

        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void NotablesAgeWithTheCalendarAndDieOnlyOfOldAge()
        {
            var sim = NewSim();
            var founder = sim.State.notables[0];
            float startAge = founder.age;
            sim.Advance(10); // 10 game years
            Assert.AreEqual(startAge + 10f, founder.age, 1e-3f, "a person's age matches the calendar");
            Assert.That(founder.lifespan, Is.GreaterThanOrEqualTo(sim.Config.lifespanMin).And.LessThan(sim.Config.lifespanMax), "a normal lifespan");
            sim.Advance(24 * 14);
            foreach (var n in sim.State.notables.Where(n => !n.alive))
                Assert.GreaterOrEqual(n.age, n.lifespan, $"{n.FullName} died before their lifespan");
            Assert.GreaterOrEqual(sim.State.notables.Count(n => n.alive), sim.NotablesWanted.min - 1);
        }

        [Test]
        public void VillageGrowsOverAFewDays()
        {
            var sim = NewSim();
            sim.Advance(72);
            Assert.Greater(sim.State.population, 10);
            Assert.Greater(sim.State.buildings.Count, 4);
            Assert.Greater(sim.State.chronicle.Count, 5);
        }

        [Test]
        public void AWeekAwayCatchesUpQuickly()
        {
            // §5.2: a long absence must not stall the open. Generous bound for the Editor; the phone measure comes later.
            var sim = NewSim();
            var sw = System.Diagnostics.Stopwatch.StartNew();
            sim.Advance(24 * 7);
            sw.Stop();
            TestContext.WriteLine($"a week away: {sim.State.month} months in {sw.ElapsedMilliseconds} ms");
            // Shared CI runners are slow and noisy (it took 2.15 s there twice on 2026-11-03): a looser bound on CI, the real one here.
            // The Unity container on CI doesn't get CI/GITHUB_ACTIONS: its working folder (/github/workspace) gives it away.
            bool ci = System.Environment.GetEnvironmentVariable("CI") == "true" || System.Environment.GetEnvironmentVariable("GITHUB_ACTIONS") == "true"
                || System.Environment.CurrentDirectory.StartsWith("/github/");
            Assert.Less(sw.ElapsedMilliseconds, ci ? 8000 : 2000);
        }
    }
}
