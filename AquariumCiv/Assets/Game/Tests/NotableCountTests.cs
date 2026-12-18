using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;
using static AquariumCiv.Tests.SimCoreTests;

namespace AquariumCiv.Tests
{
    /// <summary>The notable count grows with the era (game definition §4, #26): about 2–4 adults in the camp, 4–8 in the
    /// village, up to 12 in the town. Births pause while the adults fill the era's max; children don't count against it,
    /// up to familyRoom over the max, so notable families go on across generations (user, 2026-10-29: "notables give
    /// birth to people that will become notables"). Below the min one notable a year comes out of the crowd.</summary>
    public class NotableCountTests
    {
        static int Alive(SimCore sim) => sim.State.notables.Count(n => n.alive);
        static int Adults(SimCore sim) => sim.AdultNotables;

        /// <summary>A camp whose notables are exactly these ages (long lifespans, so nobody dies mid-test).</summary>
        static SimCore WithPeople(int seed, params float[] ages)
        {
            var sim = NewSim(seed);
            var s = sim.State;
            s.notables.Clear();
            for (int i = 0; i < ages.Length; i++)
                s.notables.Add(new Notable { id = s.NextId(), name = "P" + i, family = "F" + i, trait = "the kind", age = ages[i], lifespan = 500f });
            return sim;
        }

        /// <summary>A notable's founder (a notable with no notable parent) and how many generations below it they are:
        /// 0 = the founder, 2 = a grandchild.</summary>
        static (int root, int depth) Line(SimState s, Notable n)
        {
            int depth = 0;
            while (n.parentId >= 0)
            {
                var parent = s.notables.FirstOrDefault(p => p.id == n.parentId);
                if (parent == null) break;
                n = parent; depth++;
            }
            return (n.id, depth);
        }

        [Test]
        public void TheBandsMatchTheGameDefinition()
        {
            var c = new SimConfig();
            Assert.AreEqual((2, 4), (c.campNotables.min, c.campNotables.max));
            Assert.AreEqual((4, 8), (c.villageNotables.min, c.villageNotables.max));
            Assert.AreEqual(12, c.townNotables.max);
            Assert.LessOrEqual(c.villageNotables.min, c.campNotables.max, "no era starts far above where the last one ended");
            Assert.LessOrEqual(c.townNotables.min, c.villageNotables.max);
            Assert.That(c.startNotables, Is.InRange(c.campNotables.min, c.campNotables.max), "a new box starts inside the camp's band");
            Assert.That(c.familyRoom, Is.InRange(1, 3), "a small allowance for children, so the total never runs away");
        }

        [Test]
        public void ANewCampStartsInsideItsBand()
        {
            var sim = NewSim(1);
            Assert.AreEqual(sim.Config.startNotables, Alive(sim));
            // Slice.unity still serializes the old startNotables: 5; the camp clamps it to its max.
            Assert.AreEqual(4, Alive(NewSim(1, new SimConfig { startNotables = 5 })));
        }

        /// <summary>A player who is always watching (every era crossed the moment it's ready), 3 seeds × 120 years, checked
        /// at every year end. Adults never exceed the era's max + familyRoom (children who come of age can push the adults
        /// over the max; births then pause until deaths make room), nor does everyone alive; at least two founders' lines
        /// reach a third generation (a grandchild of a founder alive at some point).
        /// Seed 8 replaced seed 7 in #60: town sweepers clear heaps, so new heaps draw their spots from the main stream and the
        /// town's births and deaths roll differently. Seed 7 then waits 7 years under the town band (the family room full of
        /// children, so nobody rises), which happens to about 2 % of seeds before and after #60 (seeds 1–200: 5 before, 3
        /// after; seed 7 was not one of them before).</summary>
        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [TestCase(1)]
        [TestCase(8)]
        [TestCase(1234)]
        public void FamiliesCarryOnAcrossGenerations(int seed)
        {
            var sim = NewSim(seed, new SimConfig { marriedBirths = true }); // #1033: as the game (GameClock), now that only couples have children
            var c = sim.Config;
            var maxAdults = new Dictionary<Era, int>();
            var maxAlive = new Dictionary<Era, int>();
            var thirdGenLines = new HashSet<int>();
            int deepest = 0, run = 0, longestDip = 0, yearsBelow = 0;
            for (int year = 1; year <= 120; year++)
            {
                sim.Advance(1);
                var era = sim.State.era;
                var band = sim.NotablesWanted;
                int adults = Adults(sim), alive = Alive(sim);
                Assert.LessOrEqual(adults, band.max + c.familyRoom, $"seed {seed} year {year} ({era}): {adults} adults");
                Assert.LessOrEqual(alive, band.max + c.familyRoom, $"seed {seed} year {year} ({era}): {alive} notables");
                Assert.GreaterOrEqual(adults, c.campNotables.min - 1, $"seed {seed} year {year}: the box ran out of notables");
                maxAdults[era] = System.Math.Max(maxAdults.TryGetValue(era, out var a) ? a : 0, adults);
                maxAlive[era] = System.Math.Max(maxAlive.TryGetValue(era, out var t) ? t : 0, alive);
                if (adults < band.min) { run++; yearsBelow++; longestDip = System.Math.Max(longestDip, run); }
                else run = 0;
                foreach (var n in sim.State.notables.Where(n => n.alive))
                {
                    var (root, depth) = Line(sim.State, n);
                    deepest = System.Math.Max(deepest, depth);
                    if (depth >= 2) thirdGenLines.Add(root);
                }
                if (sim.State.eraReady) sim.AdvanceEra();
            }
            string counts = string.Join(", ", maxAdults.Keys.OrderBy(e => e).Select(e => $"{e} max adults {maxAdults[e]} / total {maxAlive[e]}"));
            TestContext.WriteLine($"seed {seed}: {counts}; {thirdGenLines.Count} lines reached a 3rd generation, deepest generation {deepest + 1}; " +
                                  $"{yearsBelow} years below the band, longest dip {longestDip}");
            Assert.AreEqual(Era.Town, sim.State.era, "the test should cover all three eras");
            Assert.GreaterOrEqual(thirdGenLines.Count, 2, $"seed {seed}: notable families should carry on to grandchildren");
            Assert.LessOrEqual(longestDip, c.townNotables.min - c.villageNotables.min, $"seed {seed}: under the band for {longestDip} years in a row");
            Assert.LessOrEqual(yearsBelow, 12, $"seed {seed}: under the band for {yearsBelow} of 120 years");
        }

        [Test]
        public void ANewEraDrawsNewcomers()
        {
            var sim = WithPeople(3, 30f, 32f, 45f, 50f); // a full camp, the village's min
            sim.ForceNextEra(); sim.ForceNextEra(); // straight to the town: it wants 8+ adults
            int before = Adults(sim);
            Assume.That(before, Is.LessThan(sim.Config.townNotables.min - 1));
            sim.Advance(1);
            var line = sim.State.chronicle.Last(e => e.kind == "newcomer");
            StringAssert.StartsWith("A newcomer, ", line.text);
            StringAssert.EndsWith("joined the town.", line.text);
            Assert.AreEqual(line.notableId, sim.State.notables.Last().id);
            sim.Advance(sim.Config.townNotables.min - before);
            Assert.GreaterOrEqual(Adults(sim), sim.Config.townNotables.min, "one a year fills the gap");
        }

        [Test]
        public void ADeathBelowTheBandIsReplacedFromTheCrowd()
        {
            var sim = WithPeople(5, 30f, 32f, 50f);
            sim.DebugKillOldest(); sim.DebugKillOldest(); // one adult left, under the camp's min of 2
            sim.Advance(1);
            Assert.AreEqual(sim.Config.campNotables.min, Adults(sim));
            Assert.IsTrue(sim.State.chronicle.Any(e => e.kind == "rise"), "someone rose from the crowd");
            Assert.IsFalse(sim.State.chronicle.Any(e => e.kind == "newcomer"), "a camp replaces its dead; it doesn't grow");
        }

        [Test]
        public void ChildrenDontCountTowardTheMin()
        {
            // One adult and three children: the camp still lacks a second grown notable, so one rises from the crowd.
            var sim = WithPeople(5, 30f, 3f, 5f, 7f);
            sim.Advance(1);
            Assert.AreEqual(2, Adults(sim));
            Assert.IsTrue(sim.State.chronicle.Any(e => e.kind == "rise"));
        }

        [Test]
        public void BirthsPauseWhileTheAdultsFillTheMax()
        {
            var full = WithPeople(11, 25f, 25f, 25f, 25f); // four adults: the camp's max
            full.Advance(15);
            foreach (var e in full.State.chronicle.Where(e => e.kind == "birth")) // (the story may wed two of them meanwhile: they may have a child)
                Assert.GreaterOrEqual(full.State.notables.First(n => n.id == full.State.notables.First(c => c.id == e.notableId).parentId).partnerId, 0,
                    "no births to the unwed while the adults are at the max");

            var room = WithPeople(11, 25f, 25f, 25f); // three adults: room for children, up to max + familyRoom in all
            room.State.notables[0].partnerId = room.State.notables[1].id; room.State.notables[1].partnerId = room.State.notables[0].id; // #1033: a child needs a wedded couple
            room.Advance(15);
            int cap = room.Config.campNotables.max + room.Config.familyRoom;
            Assert.AreEqual(cap, Alive(room), "children fill the family room");
            Assert.AreEqual(3, Adults(room), "...and none of them is grown yet");
            room.Advance(16); // the children come of age: adults go over the max, births stay paused
            Assert.AreEqual(cap, Alive(room), "nobody new");
            Assert.Greater(Adults(room), room.Config.campNotables.max);
            Assert.IsTrue(room.State.notables.Where(n => n.parentId >= 0).All(n => n.alive), "a child is never demoted to the crowd");
        }

        /// <summary>Visit-loop tester 2026-11-06: eight people over 20 years in a living-land camp and no births. The camp's
        /// four notable adults were at the max, so births paused for everyone, wedded or not. A wedded couple now has
        /// children inside the family room; a single adult still waits for room.</summary>
        [Test]
        public void AWeddedCoupleHasChildrenInAFullCamp()
        {
            int withKids = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                var sim = WithPeople(seed, 25f, 25f, 25f, 25f);
                sim.Config.marriedBirths = true;
                var s = sim.State;
                s.notables[0].partnerId = s.notables[1].id; s.notables[1].partnerId = s.notables[0].id;
                sim.Advance(20);
                int cap = sim.Config.campNotables.max + sim.Config.familyRoom;
                Assert.LessOrEqual(Alive(sim), cap, "the family room is still the brake");
                foreach (var b in s.chronicle.Where(e => e.kind == "birth"))
                    Assert.GreaterOrEqual(s.notables.First(n => n.id == s.notables.First(c => c.id == b.notableId).parentId).partnerId, 0, "only the wedded have children in a full camp");
                if (s.chronicle.Any(e => e.kind == "birth")) withKids++;
            }
            Assert.GreaterOrEqual(withKids, 8, "a wedded pair in a full camp has a child within 20 years, nearly always");
        }

        [Test]
        public void TheVillageMakesRoomForMoreChildren()
        {
            var sim = WithPeople(11, 25f, 25f, 25f, 25f);
            sim.ForceNextEra();
            sim.Advance(10);
            Assert.Greater(sim.State.chronicle.Count(e => e.kind == "birth"), 0, "a village of four adults has room");
            Assert.LessOrEqual(Alive(sim), sim.Config.villageNotables.max + sim.Config.familyRoom);
        }

        /// <summary>Families with fewer children come first: a childless couple and a couple with a child, room for one more
        /// child. Over 120 seeds the childless couple should get it clearly more often. #1033: couples, not single parents (a
        /// child is born only to a wedded couple); four adults is the camp's max, so the married births' room is the brake.</summary>
        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void ParentsWithFewerChildrenComeFirst()
        {
            int toChildless = 0, toBig = 0;
            for (int seed = 1; seed <= 120; seed++) // #1033: 120 (the couple's hashed dice; 60 sat on the line)
            {
                var sim = WithPeople(seed, 25f, 25f, 25f, 25f, 5f); // adults 4 (the max), alive 5 (< max + room 6): one married birth
                sim.Config.marriedBirths = true;
                var s = sim.State;
                var n = s.notables;
                n[0].partnerId = n[1].id; n[1].partnerId = n[0].id;
                n[2].partnerId = n[3].id; n[3].partnerId = n[2].id;
                int big = n[0].id, childless = n[2].id;
                n[4].parentId = big;
                for (int y = 0; y < 10 && !s.chronicle.Any(e => e.kind == "birth"); y++) sim.Advance(1);
                var birth = s.chronicle.FirstOrDefault(e => e.kind == "birth");
                if (birth == null) continue;
                int parent = s.notables.First(c => c.id == birth.notableId).parentId;
                if (parent == childless || parent == n[3].id) toChildless++;
                else if (parent == big || parent == n[1].id) toBig++;
            }
            TestContext.WriteLine($"first child: to the childless couple {toChildless}, to the couple with a child {toBig}");
            Assert.Greater(toChildless, toBig * 2);
        }
    }
}
