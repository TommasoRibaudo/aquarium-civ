using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Life;
using AquariumCiv.Sim;
using NUnit.Framework;

namespace AquariumCiv.View.ShowMe.Tests
{
    /// <summary>#1014 (people-and-narrator B8): the narrator picks the person, then a line that fits them. Nobody asleep, indoors or walking
    /// alone speaks; at night only the watch, the tavern and the fire; a moment's step first, then people together, then work, then alone;
    /// the pinned, then the named, a background villager about one line in three; a trait line is anyone's with the trait; a festival's
    /// dance line falls to a dancer; nothing fits, nothing is said.</summary>
    public class NarratorTests
    {
        static BubbleRules NoWarmUp => new BubbleRules { warmUpSeconds = 0f };

        static Situation Person(int id, ActivityKind kind, PlaceKind place = PlaceKind.Green, float hour = 10f, bool walking = false, bool together = false,
            bool inScene = false, bool pinned = false, bool indoors = false, string trait = null, bool livingFoodShort = false) => new Situation
        {
            who = id >= 0 ? PersonRef.Notable(id) : PersonRef.Crowd(-id - 1), kind = kind, place = place, hour = hour, age = AgeBand.Adult,
            walking = walking, together = together, inScene = inScene, pinned = pinned, indoors = indoors, trait = trait, livingFoodShort = livingFoodShort,
        };

        [Test]
        public void NobodyAsleepIndoorsOrWalkingAloneSpeaks_AndAtNightOnlyTheWatchTheTavernAndTheFire()
        {
            Assert.AreEqual("asleep", Narrator.Silent(Person(1, ActivityKind.Sleep, PlaceKind.Home)));
            Assert.AreEqual("indoors", Narrator.Silent(Person(1, ActivityKind.Indoors, PlaceKind.Home, indoors: true)));
            Assert.AreEqual("walking alone", Narrator.Silent(Person(1, ActivityKind.Walk, walking: true)));
            Assert.IsNull(Narrator.Silent(Person(1, ActivityKind.Walk, walking: true, together: true)), "walking with someone, they talk");
            Assert.AreEqual("night", Narrator.Silent(Person(1, ActivityKind.SitOut, PlaceKind.Home, 22f)));
            Assert.IsNull(Narrator.Silent(Person(1, ActivityKind.Drink, PlaceKind.Tavern, 22f)), "the tavern");
            Assert.IsNull(Narrator.Silent(Person(1, ActivityKind.SitOut, PlaceKind.Fire, 2f)), "the fire");
            Assert.IsNull(Narrator.Silent(Person(1, ActivityKind.NightRound, PlaceKind.Road, 23f)), "the watch");
        }

        [Test]
        public void AMomentsStepFirst_ThenTogether_ThenWork_ThenAlone_ThePinnedBeforeTheNamedBeforeTheRest()
        {
            var alone = Person(1, ActivityKind.SitOut);
            var working = Person(2, ActivityKind.Hoe, PlaceKind.Field);
            var together = Person(3, ActivityKind.Chat, together: true);
            var dancing = Person(4, ActivityKind.Dance, inScene: true);
            var order = Narrator.Order(new[] { alone, working, together, dancing }, false, null, 0, 0, 0);
            CollectionAssert.AreEqual(new[] { 4, 3, 2, 1 }, order.Select(s => s.who.notableId).ToArray());

            var named = Person(5, ActivityKind.Chat, together: true);
            var pinned = Person(6, ActivityKind.Chat, together: true, pinned: true);
            var crowd = Person(-1, ActivityKind.Chat, together: true);
            Assert.AreEqual(6, Narrator.Order(new[] { named, crowd, pinned }, false, null, 0, 0, 0)[0].who.notableId, "the pinned first");
            Assert.IsFalse(Narrator.Order(new[] { named, crowd }, false, null, 0, 0, 0).Any(s => s.who.IsCrowd), "not the crowd's turn");
            Assert.IsTrue(Narrator.Order(new[] { named, crowd }, true, null, 0, 0, 0)[0].who.IsCrowd, "the crowd's turn is theirs");
        }

        [Test]
        public void ATraitLineIsAnyonesWithTheTrait_NotJustTheLowestId()
        {
            var sim = ShowMeTests.SimIn(Era.Town, 1234);
            // a trait whose line this stage asks nothing more of the speaker (no place, no work): any grown-up with the trait may say it
            var open = PeopleVoice.TraitLinesNow(sim).FirstOrDefault(x => x.line.who == null && PeopleVoice.TraitLines.First(l => l.id == x.line.id).who == null);
            Assume.That(open.line != null, "a trait line to say");
            string trait = open.line.trait;
            var grown = sim.State.notables.Where(n => n.alive && n.age >= SimCore.AdultAge).OrderBy(n => n.id).ToList();
            Assume.That(grown.Count >= 2);
            grown[0].trait = trait; grown[1].trait = trait; // two with the trait: the lowest id is asleep, the other is out
            var wb = new WorldBubbles(sim, NoWarmUp);
            var onScreen = new List<Situation>
            {
                Person(grown[0].id, ActivityKind.Sleep, PlaceKind.Home, trait: trait),
                Person(grown[1].id, ActivityKind.SitOut, PlaceKind.Fire, trait: trait, together: true),
            };
            WorldBubble got = null;
            for (double t = 0; t < 4000 && got == null; t += 5)
            {
                var b = wb.Next(t, null, onScreen);
                if (b != null && b.source == BubbleSource.TraitVoice) got = b;
            }
            Assert.IsNotNull(got, "a trait line was said");
            Assert.AreEqual(grown[1].id, got.speaker.notableId, "by the one awake with the trait: " + got);
        }

        [Test]
        public void AFestivalsDanceLineFallsToADancer_ItsMealLineToAnEater()
        {
            var sim = ShowMeTests.SimIn(Era.Village, 7);
            var ids = sim.State.notables.Where(n => n.alive && n.age >= SimCore.AdultAge).Select(n => n.id).Take(3).ToList();
            Assume.That(ids.Count == 3);
            var wb = new WorldBubbles(sim, NoWarmUp) { HeldNow = new HeldMoment { id = 91, kind = MomentKind.Festival, personA = -1, personB = -1 } };
            var onScreen = new List<Situation>
            {
                Person(ids[0], ActivityKind.Watch, inScene: true, together: true),
                Person(ids[1], ActivityKind.Dance, inScene: true, together: true),
                Person(ids[2], ActivityKind.Eat, inScene: true, together: true),
            };
            var said = new List<WorldBubble>();
            for (double t = 0; t < 1200; t += 2) { var b = wb.Next(t, null, onScreen); if (b != null) said.Add(b); }
            foreach (var b in said) TestContext.WriteLine($"{b.speaker}: {b.text} [{b.who}]");
            var dance = said.Where(b => b.text.Contains("dance") || b.text.Contains("Round again")).ToList();
            var eat = said.Where(b => b.text.Contains("Eat up") || b.text.Contains("stew") || b.text.Contains("Pass the")).ToList();
            Assert.IsNotEmpty(dance, "the dance's lines are said");
            Assert.IsTrue(dance.All(b => b.speaker.notableId == ids[1]), "by the dancer");
            Assert.IsNotEmpty(eat, "the meal's lines are said");
            Assert.IsTrue(eat.All(b => b.speaker.notableId == ids[2]), "by the eater");
        }

        [Test]
        public void NothingFits_NothingIsSaid_AndNobodySpeaksTwiceInARow()
        {
            var sim = ShowMeTests.SimIn(Era.Town, 1234);
            var wb = new WorldBubbles(sim, NoWarmUp);
            var ids = sim.State.notables.Where(n => n.alive && n.age >= SimCore.AdultAge).Select(n => n.id).Take(2).ToList();
            var asleep = new List<Situation> { Person(ids[0], ActivityKind.Sleep, PlaceKind.Home, 2f), Person(ids[1], ActivityKind.SitOut, PlaceKind.Home, 23f) };
            for (double t = 0; t < 600; t += 5) Assert.IsNull(wb.Next(t, null, asleep), "the night at home: silence");

            var one = new List<Situation> { Person(ids[0], ActivityKind.Chat, together: true) };
            var said = new List<double>();
            for (double t = 600; t < 1200; t += 1) if (wb.Next(t, null, one) != null) said.Add(t);
            Assume.That(said.Count > 0, "they spoke");
            for (int i = 1; i < said.Count; i++) Assert.GreaterOrEqual(said[i] - said[i - 1], wb.rules.speakerGapSeconds, "a gap per person");
        }

        [Test]
        public void ALeanLineIsSaidBySomeoneLivingIt()
        {
            var sim = ShowMeTests.SimIn(Era.Village, 7);
            sim.State.food = 0f;
            Assume.That(sim.NextWant().foodLow, "a lean village");
            var ids = sim.State.notables.Where(n => n.alive && n.age >= SimCore.AdultAge).Select(n => n.id).Take(2).ToList();
            var wb = new WorldBubbles(sim, NoWarmUp);
            var onScreen = new List<Situation>
            {
                Person(ids[0], ActivityKind.Chat, together: true),
                Person(ids[1], ActivityKind.Gather, PlaceKind.ForestEdge, livingFoodShort: true),
            };
            var lean = new List<WorldBubble>();
            for (double t = 0; t < 2400; t += 2) { var b = wb.Next(t, null, onScreen); if (b != null && b.source == BubbleSource.Want && b.wantCase == WantCase.FoodLow) lean.Add(b); }
            Assert.AreEqual(1, lean.Count, "once a visit");
            Assert.AreEqual(ids[1], lean[0].speaker.notableId, "by the one out gathering");
        }
    }
}
