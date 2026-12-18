using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;
using static AquariumCiv.Tests.SimCoreTests;

namespace AquariumCiv.Tests
{
    /// <summary>Life stages. For the slice notables live a normal lifespan (user, 2026-10-29: "for this playthrough make
    /// the notables live like the others, for the final game we will expand it"); masters take apprentices from 50.
    /// These tests check the config's values against each other, so the final game's long-life profile (110–160, elders
    /// 90, eldest 120) passes them too. Adulthood (16), parenthood (20–40) and marriage (≤ 50) are fixed.</summary>
    public class LifeStageTests
    {

        /// <summary>A sim whose notables are exactly these ages (long lifespans, so nobody dies mid-test).</summary>
        static SimCore WithPeople(int seed, params float[] ages)
        {
            var sim = NewSim(seed);
            var s = sim.State;
            s.notables.Clear();
            for (int i = 0; i < ages.Length; i++)
                s.notables.Add(new Notable { id = s.NextId(), name = "P" + i, family = "F" + i, trait = "the kind", age = ages[i], lifespan = 500f });
            return sim;
        }

        static List<ChronicleEntry> ForceStories(SimCore sim, int times, string kind)
        {
            var found = new List<ChronicleEntry>();
            for (int i = 0; i < times; i++)
            {
                int before = sim.State.chronicle.Count;
                sim.ForceStory();
                found.AddRange(sim.State.chronicle.Skip(before).Where(e => e.kind == kind));
                foreach (var n in sim.State.notables) { n.mentorId = -1; n.partnerId = -1; } // keep everyone eligible
            }
            return found;
        }

        [Test]
        public void TheStagesFitTheLifespan()
        {
            var c = new SimConfig();
            Assert.AreEqual((55f, 80f), (c.lifespanMin, c.lifespanMax), "the slice's notables live like the others");
            Assert.AreEqual(50f, c.masterAge, "user: apprentices from 50");
            Assert.AreEqual(1f, c.notableAgeFactor, "notables age with the calendar");
            Assert.Less(c.lifespanMin, c.lifespanMax);
            Assert.Less(c.elderAge, c.lifespanMin, "everyone lives long enough to be an elder");
            Assert.Less(c.eldestStoryAge, c.lifespanMax, "some live long enough to tell the founding story");
            Assert.Less(c.elderAge, c.eldestStoryAge, "the eldest's story comes after elderhood begins");
            Assert.GreaterOrEqual(c.masterAge, SimCore.ParentMinAge, "a master is a grown parent, not a youth");
            Assert.Less(c.masterAge, c.lifespanMin, "everyone lives long enough to take an apprentice");
        }

        [Test]
        public void MastersFromFiftyTakeApprentices()
        {
            // User, 2026-10-29: "apprentices 50". Masters in their prime mentor, not only the elders.
            var sim = WithPeople(7, 40f, 55f, 10f, 12f);
            var apprenticed = ForceStories(sim, 300, "apprentice");
            Assert.IsNotEmpty(apprenticed, "the 55-year-old should take an apprentice sometimes");
            int masterId = sim.State.notables.First(n => n.age == 55f).id;
            Assert.IsTrue(apprenticed.All(e => e.otherNotableId == masterId), "only the master mentors");

            var noMasters = WithPeople(7, 40f, 49f, 10f, 12f);
            Assert.IsEmpty(ForceStories(noMasters, 300, "apprentice"), "nobody under the master age mentors");
        }

        [Test]
        public void TheEldestTellsTheFoundingStoryOnlyWhenOldEnough()
        {
            float storyAge = new SimConfig().eldestStoryAge;
            var young = WithPeople(3, storyAge - 1f, 40f, 30f, 8f, 6f); // #1012: two kids to tell it to (the lines are about "the children")
            young.State.month = 12 * 50; // winter
            Assert.IsEmpty(ForceStories(young, 300, "elder"), "a year short is not old enough");

            var old = WithPeople(3, storyAge + 5f, 40f, 30f, 8f, 6f);
            old.State.month = 12 * 50;
            var told = ForceStories(old, 300, "elder");
            Assert.IsNotEmpty(told);
            Assert.IsTrue(told.All(e => e.notableId == old.State.notables[0].id));
        }

        [Test]
        public void MarriageAgeIsUnchanged()
        {
            Assert.IsNotEmpty(ForceStories(WithPeople(5, 45f, 50f), 300, "wedding"), "people up to 50 still marry");
            Assert.IsEmpty(ForceStories(WithPeople(5, 51f, 60f), 300, "wedding"), "...and not after");
        }

        [Test]
        public void ParenthoodAgeIsUnchanged()
        {
            // Three people (inside the camp's band, so nobody new rises and births have room) over ten years.
            // #1033: a child is born only to a wedded couple, so the first two of each are wed
            var over = Wed(WithPeople(11, 41f, 45f, 50f));
            over.Advance(10);
            Assert.IsFalse(over.State.chronicle.Any(e => e.kind == "birth"), "no children after 40");

            var parents = Wed(WithPeople(11, 20f, 22f, 25f));
            parents.Advance(10);
            Assert.IsTrue(parents.State.chronicle.Any(e => e.kind == "birth"), "children from 20 to 40");
        }

        /// <summary>#1033: the first two people are wed (a child needs a wedded couple).</summary>
        static SimCore Wed(SimCore sim)
        {
            var n = sim.State.notables;
            n[0].partnerId = n[1].id; n[1].partnerId = n[0].id;
            return sim;
        }

        [Test]
        public void AdulthoodIsUnchanged()
        {
            var sim = WithPeople(13, 15.5f, 30f, 30f, 30f, 30f);
            sim.Advance(1);
            Assert.IsTrue(sim.State.chronicle.Any(e => e.kind == "coming_of_age" && e.notableId == sim.State.notables[0].id), "adult at 16");
        }

        /// <summary>The death roll: a notable dies in the year their age reaches the lifespan drawn at birth, and of
        /// nothing else. So every death is of old age, within [lifespanMin, lifespanMax) (plus the year it takes to notice).</summary>
        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void NotablesDieOnlyOfOldAgeWithinTheLifespan()
        {
            var deathAges = new List<float>();
            var c = new SimConfig();
            for (int seed = 1; seed <= 12; seed++)
            {
                var sim = NewSim(seed);
                sim.Advance(c.lifespanMax * 2); // the founders and their children's generation die
                foreach (var n in sim.State.notables)
                {
                    Assert.That(n.lifespan, Is.GreaterThanOrEqualTo(c.lifespanMin).And.LessThan(c.lifespanMax), n.FullName);
                    if (n.alive) { Assert.Less(n.age, n.lifespan, $"{n.FullName} outlived their lifespan"); continue; }
                    Assert.GreaterOrEqual(n.age, n.lifespan, $"{n.FullName} died young");
                    Assert.Less(n.age - n.lifespan, c.notableAgeFactor + 1e-3f, $"{n.FullName} died late");
                    deathAges.Add(n.age);
                }
            }
            Assert.Greater(deathAges.Count, 30, "enough deaths to judge");
            TestContext.WriteLine($"{deathAges.Count} deaths, ages {deathAges.Min():0}–{deathAges.Max():0}, mean {deathAges.Average():0.0}");
            Assert.That(deathAges.Min(), Is.GreaterThanOrEqualTo(c.lifespanMin));
            Assert.That(deathAges.Max(), Is.LessThan(c.lifespanMax + c.notableAgeFactor));
        }
    }
}
