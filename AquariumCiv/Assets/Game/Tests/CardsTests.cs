using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using static AquariumCiv.Tests.SimCoreTests;

namespace AquariumCiv.Tests
{
    /// <summary>The chronicle records the cards need (#59, chronicle-and-history.md §2, §5, §6): ranking, grouping and caps,
    /// merged linked stories, teaser threads and their payoffs, the glass stage, the four lines that know too much, and
    /// proof that none of it touches the economy.</summary>
    public class CardsTests
    {
        static readonly string[] KnowTooMuch = { "mirror for signalling the Keeper", "from the glass's shadow", "the Keeper has a cat", "dreamt of the Keeper's room" };
        static readonly string[] StandIns = { "a stick that throws a shadow", "a better basket", "the Bright One sneezed", "knocked back" };

        static void Watched(SimCore sim, int years, System.Action<SimCore> yearly = null)
        {
            for (int y = 0; y < years; y++)
            {
                sim.Advance(1);
                if (sim.State.eraReady) sim.AdvanceEra();
                yearly?.Invoke(sim);
            }
        }

        /// <summary>A quiet box at month 0 (its own founding lines are at month 0, so a return since 0 doesn't see them).</summary>
        static SimCore Quiet(int seed = 5)
        {
            var sim = NewSim(seed);
            sim.TermFlavourOn = false;
            foreach (var n in sim.State.notables) { n.rivalId = -1; n.friendId = -1; n.partnerId = -1; }
            return sim;
        }

        static ChronicleEntry Add(SimCore sim, long month, string kind, float salience, int a = -1, int b = -1)
        {
            sim.State.month = month;
            var e = sim.Chronicle(kind, $"A {kind} happened.", salience, a);
            e.otherNotableId = b;
            return e;
        }

        static List<Notable> Adults(SimCore sim) => sim.State.notables.Where(n => n.alive && n.age >= 18f).OrderBy(n => n.id).ToList();

        // ---------- the return banner tells recent stories (tester 2026-12-07) ----------
        /// <summary>Tester 2026-12-07: the return banner showed "Greta married Hal" in year 361 and again in year 793, a founder's wedding
        /// centuries old, because an unread card waits for the next open however old it is. Now a return tells only what is recent and about
        /// people alive or lately dead; the old story stays in History.</summary>
        [Test]
        public void TheReturnBannerNeverBringsBackAnOldStoryAboutTheLongDead()
        {
            var sim = Quiet();
            var a = Adults(sim);
            Assume.That(a.Count, Is.GreaterThanOrEqualTo(2), "two grown-ups");
            var oldWedding = Add(sim, 10, "wedding", 0.8f, a[0].id, a[1].id);
            foreach (var n in new[] { a[0], a[1] }) { n.alive = false; n.diedMonth = 40 * 12; }
            long now = 361 * 12;
            var fresh = Add(sim, now - 2 * 12, "festival", 0.6f);
            sim.State.month = now;

            var stack = sim.UnreadCardsCapped(3);
            var shown = stack.cards.Concat(stack.also).SelectMany(c => c.entries).ToList();
            Assert.That(shown, Does.Not.Contain(oldWedding), "a wedding 350 years old, both long dead, never comes back on a return");
            Assert.That(stack.cards.Count, Is.GreaterThan(0), "the stack still comes");
            Assert.That(stack.cards[0].lead, Is.SameAs(fresh), "the banner shows the recent festival");
            Assert.That(sim.State.chronicle, Does.Contain(oldWedding), "the old story stays in History");

            // after the stack closes, the old story is done with: it never comes again (year 793)
            foreach (var c in stack.cards) sim.MarkCardRead(c);
            sim.CompactCardLedger();
            sim.State.month = 793 * 12;
            Assert.That(sim.UnreadCardsCapped(3).cards.SelectMany(c => c.entries), Does.Not.Contain(oldWedding));
            Assert.That(sim.HasUnreadCards, Is.False, "nothing old keeps the History dot lit");
        }

        [Test]
        public void ARecentDeathAndAStoryJustBeforeItStillCome()
        {
            var sim = Quiet();
            var a = Adults(sim);
            Assume.That(a.Count, Is.GreaterThanOrEqualTo(2), "two grown-ups");
            long now = 50 * 12;
            var wedding = Add(sim, now - 3 * 12, "wedding", 0.7f, a[0].id, a[1].id);
            var death = Add(sim, now - 6, "death", 0.7f, a[0].id);
            a[0].alive = false; a[0].diedMonth = now - 6;
            sim.State.month = now;
            var shown = sim.UnreadCardsCapped(3).cards.SelectMany(c => c.entries).ToList();
            Assert.That(shown, Does.Contain(death), "a death half a year ago is told");
            Assert.That(sim.CardFresh(wedding), Is.True, "a wedding three years ago, one of the pair dead half a year: still recent");
            sim.State.month = now + (SimCore.CardDeadYears + 1) * 12;
            Assert.That(sim.CardFresh(wedding), Is.False, "once the death is old news, the wedding is History only");
        }

        // ---------- ranking, grouping, caps ----------
        [Test]
        public void TheCapScalesWithTimeAwayAndTheRestGoToAlso()
        {
            var sim = Quiet();
            string[] kinds = { "wedding", "friendship", "storm", "keeper", "invention", "naming", "apprentice", "snow", "festival", "role_won" };
            for (int i = 0; i < kinds.Length; i++) Add(sim, 1 + i, kinds[i], 0.5f + i * 0.02f);

            foreach (var (hours, cap) in new[] { (0.5, 1), (1.0, 2), (4.0, 2), (8.0, 2), (24.0, 3) })
            {
                var r = sim.ReturnCards(0, hours);
                Assert.AreEqual(cap, r.cap, $"{hours} h");
                Assert.AreEqual(cap, r.cards.Count, $"{hours} h");
                Assert.AreEqual(kinds.Length - cap, r.also.Count, "the rest wait in Also…");
                Assert.AreEqual(System.Math.Min(3, r.also.Count), r.alsoHeadlines.Count);
                Assert.AreEqual(System.Math.Max(0, r.also.Count - 3), r.alsoMore);
                Assert.IsTrue(r.cards.Any(c => c.lead.kind == "role_won"), "the best makes the stack");
                Assert.IsTrue(r.also.All(a => a.score <= r.cards.Max(c => c.score)));
                Assert.IsTrue(r.alsoHeadlines.All(h => h.Length <= 50));
            }
            Assert.AreEqual(0, sim.ReturnCards(20, 24).cards.Count, "nothing after month 20");
        }

        [Test]
        public void GoodNewsFirstThenTheRestThenDeaths_AndAWishIsNeverACard()
        {
            var sim = Quiet();
            var a = Adults(sim);
            Add(sim, 1, "death", 0.85f, a[0].id);
            Add(sim, 2, "storm", 0.5f);
            Add(sim, 3, "wish", 0.6f, a[1].id);
            Add(sim, 4, "rainbow", 0.42f);
            Add(sim, 5, "wedding", 0.7f);
            Add(sim, 6, "era-ready", 0.8f);
            Add(sim, 7, "coming_of_age", 0.95f, a[1].id);
            Add(sim, 8, "rivalry", 0.58f);
            sim.State.eraReady = true;

            var r = sim.ReturnCardsCapped(0, 7);
            CollectionAssert.AreEqual(new[] { "era-ready", "wedding", "rivalry", "storm", "rainbow", "death" }, r.cards.Select(c => c.lead.kind).ToArray());
            Assert.AreEqual(CardKind.EraReady, r.cards[0].kind);
            Assert.AreEqual(CardKind.Legend, r.cards[5].kind);
            Assert.AreEqual(CardTone.Sad, r.cards[5].tone);
            Assert.IsFalse(r.cards.Concat(r.also).Any(c => c.lead.kind == "coming_of_age"), "never a card");
            Assert.IsFalse(r.cards.Concat(r.also).Any(c => c.lead.kind == "wish"), "#718: an old save's wish is never a card");

            // Under an hour: era ready still comes; the death outscores the wedding, but good news keeps its slot.
            r = sim.ReturnCardsCapped(0, 3);
            CollectionAssert.AreEqual(new[] { "era-ready", "wedding", "death" }, r.cards.Select(c => c.lead.kind).ToArray());

            // Once the era is watched, era-ready is plain good news.
            sim.State.eraReady = false;
            Assert.AreEqual(CardKind.Story, sim.ReturnCardsCapped(0, 7).cards.First(c => c.lead.kind == "era-ready").kind);
        }

        [Test]
        public void NoThreeWeddingsInARow()
        {
            var sim = Quiet();
            Add(sim, 1, "wedding", 0.7f); Add(sim, 2, "wedding", 0.7f); Add(sim, 3, "wedding", 0.7f);
            Add(sim, 4, "storm", 0.5f); Add(sim, 5, "friendship", 0.5f);
            var r = sim.ReturnCardsCapped(0, 3);
            Assert.AreEqual(2, r.cards.Count(c => c.lead.kind == "wedding"), "−0.15 per wedding already chosen: 0.7, 0.55, then 0.4 < 0.5");
            Assert.AreEqual(1, r.also.Count(c => c.lead.kind == "wedding"));
        }

        [Test]
        public void GoodNewsAlwaysGetsASlotUnderTheCap()
        {
            var sim = Quiet();
            var a = Adults(sim);
            Add(sim, 1, "death", 0.85f, a[0].id);
            Add(sim, 2, "death", 0.84f, a[1].id);
            Add(sim, 3, "rivalry", 0.58f);
            Add(sim, 4, "rainbow", 0.42f);
            string[] Kinds(int cap) => sim.ReturnCardsCapped(0, cap).cards.Select(c => c.lead.kind + (c.lead.kind == "death" ? c.lead.salience.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) : "")).ToArray();

            CollectionAssert.AreEqual(new[] { "rainbow" }, Kinds(1), "the good news takes the only slot from the death");
            CollectionAssert.AreEqual(new[] { "rainbow", "death0.85" }, Kinds(2), "it replaces the lowest sad card");
            CollectionAssert.AreEqual(new[] { "rainbow", "rivalry", "death0.85" }, Kinds(3));

            // Never in place of era ready: if it fills the cap, the good news comes on top. (#718: an old wish is never a card.)
            Add(sim, 5, "wish", 0.6f, a[2].id);
            Add(sim, 6, "era-ready", 0.8f);
            sim.State.eraReady = true;
            CollectionAssert.AreEqual(new[] { "era-ready", "rainbow" }, Kinds(1));
            CollectionAssert.AreEqual(new[] { "era-ready", "rainbow" }, Kinds(2));
            CollectionAssert.AreEqual(new[] { "era-ready", "rainbow", "death0.85" }, Kinds(3));

            // No good news: nothing to protect.
            var sad = Quiet();
            Add(sad, 1, "death", 0.85f, Adults(sad)[0].id);
            Add(sad, 2, "storm", 0.5f);
            CollectionAssert.AreEqual(new[] { "death" }, sad.ReturnCardsCapped(0, 1).cards.Select(c => c.lead.kind).ToArray());
        }

        [Test]
        public void ASeatTeaserPaysOffOnlyOnThatSeat()
        {
            var sim = Quiet();
            var chief = sim.HolderOf(RoleType.Chief);
            var rival = Adults(sim).First(n => n != chief);
            chief.rivalId = rival.id; rival.rivalId = chief.id;
            rival.age = 30;
            var t = sim.OpenTeaserThread();
            Assert.AreEqual(ThreadSource.Seat, t.source);
            StringAssert.Contains("The chief has noticed", t.teaser);
            int fire = sim.SeatBuilding(RoleType.Chief).id;

            var offices = Add(sim, 5, "role_offices", 0.7f, rival.id);
            offices.text = $"The new village needed people for its offices: {rival.FullName} became miller.";
            var elsewhere = Add(sim, 6, "role_won", 0.75f, rival.id);
            elsewhere.text = $"{rival.FullName} became miller of the village.";
            var stepdown = Add(sim, 7, "role_stepdown", 0.6f, rival.id);
            stepdown.text = $"{rival.FullName} stepped down as chief.";
            stepdown.buildingId = fire;
            sim.ReturnCards(0, 24);
            Assert.AreEqual(ThreadState.Open, t.state, "not the offices line, not another seat, not a step-down");

            var challenge = Add(sim, 8, "role_challenge", 0.85f, rival.id, chief.id);
            challenge.text = $"{rival.FullName} challenged old rival {chief.FullName} at the fire, and won. {rival.FullName} is chief now.";
            challenge.buildingId = fire;
            var card = sim.ReturnCards(0, 24).cards.Single(c => c.entries.Contains(challenge));
            Assert.AreEqual(ThreadState.PaidOff, t.state);
            Assert.AreEqual(challenge.id, t.payoffEntryId);
            Assert.IsTrue(card.paysOffTeaser);
        }

        [Test]
        public void ThePinnedPersonAndAViewedCardScoreHigher()
        {
            var sim = Quiet();
            var a = Adults(sim);
            Add(sim, 1, "storm", 0.6f);
            Add(sim, 2, "invention", 0.5f, a[0].id);
            Add(sim, 3, "song", 0.5f, a[1].id);
            sim.State.pinnedNotableId = a[0].id;
            var r = sim.ReturnCardsCapped(0, 3, new[] { a[1].id });
            CollectionAssert.AreEqual(new[] { "invention", "storm", "song" }, r.cards.Select(c => c.lead.kind).ToArray());
            Assert.AreEqual(0.65f, r.cards[0].score, 1e-5f);
            Assert.AreEqual(0.55f, r.cards[2].score, 1e-5f);
        }

        // ---------- linked stories ----------
        [Test]
        public void AWeddingAndTheFirstChildAreOneCard()
        {
            var sim = Quiet();
            var a = Adults(sim);
            var mum = a[0]; var dad = a[1];
            mum.partnerId = dad.id; dad.partnerId = mum.id;
            var wedding = Add(sim, 10, "wedding", 0.7f, mum.id, dad.id);
            sim.State.month = 20;
            var child = sim.DebugBirth();
            Assert.AreEqual(mum.id, child.parentId);
            sim.State.month = 30;
            sim.DebugBirth(); // a second child: not linked

            var r = sim.ReturnCards(5, 24);
            Assert.AreEqual(2, r.cards.Count, "wedding + first child merged, the second child alone");
            var merged = r.cards.First(c => c.entries.Count == 2);
            CollectionAssert.AreEqual(new[] { "wedding", "birth" }, merged.entries.Select(e => e.kind).ToArray());
            Assert.AreEqual(wedding, merged.lead);
            Assert.AreEqual(sim.FindThread(wedding.threadId).source, ThreadSource.Link);
            CollectionAssert.IsSubsetOf(new[] { mum.id, dad.id, child.id }, merged.people);

            // On a later return the child's card remembers the wedding the player already saw.
            var later = sim.ReturnCards(15, 24).cards.First(c => c.entries[0].notableId == child.id);
            Assert.AreEqual(wedding, later.before);
            StringAssert.Contains(child.name, later.headline);
        }

        [Test]
        public void ARivalryAndItsMakingUpAreOneCard_AndLostLinksToFound()
        {
            var sim = Quiet();
            var a = Adults(sim);
            Add(sim, 1, "rivalry", 0.58f, a[0].id, a[1].id);
            Add(sim, 2, "storm", 0.5f);
            Add(sim, 3, "reconcile", 0.55f, a[1].id, a[0].id);
            var lost = Add(sim, 4, "lost", 0.6f, a[0].id);
            var found = Add(sim, 9, "found", 0.6f, a[0].id);
            var r = sim.ReturnCards(0, 24);
            Assert.AreEqual(3, r.cards.Count);
            Assert.IsTrue(r.cards.Any(c => c.entries.Select(e => e.kind).SequenceEqual(new[] { "rivalry", "reconcile" })));
            Assert.IsTrue(r.cards.Any(c => c.entries.Contains(lost) && c.entries.Contains(found)));

            // The relic hook links any two entries.
            var x = Add(sim, 10, "relic", 0.8f, a[1].id);
            var y = Add(sim, 11, "storm", 0.5f);
            sim.LinkStories(x, y);
            Assert.AreEqual(1, sim.ReturnCards(9, 24).cards.Count(c => c.entries.Contains(x) && c.entries.Contains(y)));
        }

        // ---------- teasers ----------
        static (SimCore sim, Notable a, Notable b) Sweethearts()
        {
            var sim = Quiet();
            var ad = Adults(sim);
            var a = ad[0]; var b = ad[1];
            if (a.family == b.family) b.family = NameData.Families.First(f => f != a.family);
            a.age = 25; b.age = 26;
            a.friendId = b.id; b.friendId = a.id;
            return (sim, a, b);
        }

        [Test]
        public void ATeasedCoupleWhoMarryIsAPayoffCard()
        {
            var (sim, a, b) = Sweethearts();
            var t = sim.OpenTeaserThread();
            Assert.AreEqual(ThreadSource.Couple, t.source);
            StringAssert.Contains(a.FullName, t.teaser);
            StringAssert.Contains("keep sitting together", t.teaser);
            Assert.AreEqual(t.teaser, sim.CurrentTeaser, "the peek shows the teaser");
            Assert.AreNotEqual(t.teaser, sim.OpenTeaser(), "never the same one twice in a row");

            var wedding = Add(sim, 30, "wedding", 0.7f, b.id, a.id);
            var card = sim.ReturnCards(0, 24).cards.Single(c => c.entries.Contains(wedding));
            Assert.AreEqual(ThreadState.PaidOff, t.state);
            Assert.AreEqual(wedding.id, t.payoffEntryId);
            Assert.AreEqual(t.id, wedding.threadId);
            Assert.IsTrue(card.paysOffTeaser);
            Assert.AreEqual(t.teaser, card.teaser, "the old teaser, grey, above the headline");
            Assert.AreEqual(0.7f + SimCore.TeaserPayoffBoost, card.score, 1e-5f);

            // The first child joins the same story.
            a.partnerId = b.id; b.partnerId = a.id;
            sim.State.month = 40;
            var child = sim.DebugBirth();
            Assert.AreEqual(1, sim.ReturnCards(0, 24).cards.Count(c => c.entries.Contains(wedding) && c.entries.Any(e => e.notableId == child.id)));
            Assert.AreEqual(t.id, sim.State.chronicle.Last(e => e.kind == "birth").threadId);
        }

        [Test]
        public void ADeathEndsATeaserGently()
        {
            var (sim, a, b) = Sweethearts();
            var t = sim.OpenTeaserThread();
            a.alive = false;
            var death = Add(sim, 12, "death", 0.85f, a.id);
            var card = sim.ReturnCards(0, 24).cards.Single(c => c.entries.Contains(death));
            Assert.AreEqual(ThreadState.Died, t.state);
            Assert.AreEqual(CardKind.Legend, card.kind);
            Assert.AreEqual(t.teaser, card.teaser);
            Assert.AreEqual($"{b.name} never did ask {a.name}.", card.endLine);
            Assert.IsFalse(card.paysOffTeaser);
            Assert.IsNull(sim.CurrentTeaser);
        }

        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [TestCase(1)]
        [TestCase(7)]
        [TestCase(77)]
        [TestCase(1234)]
        public void InACenturyEveningTalkTeasersPayOff(int seed)
        {
            var sim = NewSim(seed);
            var said = new List<(string line, Era era)>();
            Watched(sim, 100, s => { var l = s.OpenTeaser(); if (l != null) said.Add((l, s.State.era)); });
            var teasers = sim.State.threads.Where(t => t.source != ThreadSource.Link).ToList();
            var paid = teasers.Where(t => t.state == ThreadState.PaidOff).ToList();
            TestContext.WriteLine($"seed {seed}: {said.Count} said, {teasers.Count} threads, {paid.Count} paid, {teasers.Count(t => t.state == ThreadState.Died)} ended, " +
                                  string.Join(", ", teasers.GroupBy(t => t.source).Select(g => $"{g.Key} {g.Count()}")));
            foreach (var t in paid.Take(6)) TestContext.WriteLine($"  \"{t.teaser}\" -> {sim.State.chronicle.First(e => e.id == t.payoffEntryId).text}");

            Assert.Greater(said.Count, 60); // #715: with nothing pending there is no teaser (the slice-of-life lines are gone)
            Assert.Greater(paid.Count, 0, "something teased came true");
            for (int i = 1; i < said.Count; i++) Assert.AreNotEqual(said[i - 1].line, said[i].line, "never the same one twice in a row");
            Assert.IsFalse(said.Any(x => x.era < Era.Town && x.line.ToLowerInvariant().Contains("glass")), "the people don't say glass before the town");
            foreach (var t in paid)
            {
                var e = sim.State.chronicle.Single(x => x.id == t.payoffEntryId);
                Assert.Greater(e.month, t.month, "the payoff came after the talk");
                Assert.IsTrue(sim.PaysOffATeaser(e));
                if (t.notableId >= 0 && t.source != ThreadSource.Era && t.source != ThreadSource.Gift)
                    Assert.IsTrue(e.notableId == t.notableId || e.otherNotableId == t.notableId || e.notableId == t.otherNotableId, $"{t.teaser} -> {e.text}");
            }
            Assert.AreEqual(sim.State.threads.Count, sim.State.threads.Select(t => t.id).Distinct().Count());
            Assert.IsTrue(sim.State.chronicle.All(e => e.threadId >= 0), "every entry looked at");
        }

        [Test]
        public void NoTeaserWhileAnEraWaits()
        {
            var sim = NewSim(3);
            sim.ForceEraReady();
            Assert.IsNull(sim.OpenTeaser(), "the era-ready state replaces the teaser");
            Assert.IsNotNull(sim.DebugOpenTeaser());
            Assert.IsTrue(sim.State.eraReady);
        }

        // ---------- the glass stage ----------
        [Test]
        public void TheGlassStageMovesWithTheErasAndTheRelics()
        {
            var sim = NewSim(9);
            var changes = new List<int>();
            sim.GlassStageChanged += s => changes.Add(s);
            Assert.AreEqual(1, sim.GlassStage);
            Assert.IsFalse(sim.GlassNudged);

            Assert.AreEqual(1, sim.GlassRelicFound("left_sandal"), "a relic that says nothing about the glass");
            Assert.IsFalse(sim.GlassNudged);
            Assert.AreEqual(1, sim.GlassRelicFound(SimCore.GlassRelic.KeeperDoll), "a later stage's relic never moves the people ahead of the era");
            Assert.IsFalse(sim.GlassNudged, "the doll opens stage 2's later half, not stage 1's");
            Assert.AreEqual(1, sim.GlassRelicFound(SimCore.GlassRelic.SkyCrumb), "the camp's own relic opens stage 1's later half");
            Assert.IsTrue(sim.GlassNudged);
            Assert.AreEqual(1, sim.GlassRelicFound(SimCore.GlassRelic.SkyCrumb));
            CollectionAssert.IsEmpty(changes, "relics never move the stage");

            sim.ForceNextEra(); // village: the era opens stage 2, and the doll found in the camp counts now
            Assert.AreEqual(2, sim.GlassStage);
            Assert.IsTrue(sim.GlassNudged, "remembered from the camp");
            sim.ForceNextEra(); // town
            Assert.AreEqual(3, sim.GlassStage);
            Assert.IsFalse(sim.GlassNudged, "no Lens yet");
            Assert.AreEqual(3, sim.GlassRelicFound(SimCore.GlassRelic.Lens));
            Assert.IsTrue(sim.GlassNudged);
            CollectionAssert.AreEqual(new[] { 2, 3 }, changes);
            sim.GlassRelicFound(SimCore.GlassRelic.SkyCrumb);
            Assert.AreEqual(3, sim.GlassStage, "never back");
            Assert.IsTrue(sim.State.storyFlags.Contains("relic:sky_crumb") && sim.State.storyFlags.Contains("relic:keeper_doll") && sim.State.storyFlags.Contains("relic:lens"));

            var loaded = new SimCore(sim.Config, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));
            Assert.AreEqual(3, loaded.GlassStage);

            // The era alone moves it too.
            var plain = NewSim(9);
            plain.ForceNextEra();
            Assert.AreEqual(2, plain.GlassStage);
            Assert.AreEqual(2, plain.State.glassStage);
            // An old save without the field still reads the era's stage.
            plain.State.glassStage = 1;
            Assert.AreEqual(2, plain.GlassStage);
        }

        // ---------- the four lines that know too much ----------
        static List<string> ForcedStories(SimCore sim, int rounds)
        {
            var texts = new List<string>();
            string[] traits = { "the clever", "the gossip", "the dreamer" };
            for (int i = 0; i < rounds; i++)
            {
                int k = 0;
                foreach (var n in sim.State.notables.Where(n => n.alive)) n.trait = traits[k++ % traits.Length];
                int before = sim.State.chronicle.Count;
                sim.ForceStory();
                texts.AddRange(sim.State.chronicle.Skip(before).Select(e => e.text));
                sim.State.month += 16 * SimConfig.MonthsPerYear; // past every Fresh window
            }
            return texts;
        }


        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [TestCase(1)]
        [TestCase(7)]
        [TestCase(77)]
        [TestCase(1234)]
        [TestCase(4242)]
        public void InACenturyTheFourLinesNeverComeBeforeTheTown(int seed)
        {
            var sim = NewSim(seed);
            int early = 0;
            sim.Chronicled += e =>
            {
                if (sim.State.era == Era.Town) return;
                early++;
                foreach (var k in KnowTooMuch) StringAssert.DoesNotContain(k, e.text, $"year {e.month / 12} ({sim.State.era})");
                StringAssert.DoesNotContain("Keeper's lamp", e.text);
            };
            Watched(sim, 100);
            Assert.Greater(early, 20);
        }


        // ---------- the economy, and saves ----------
        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [TestCase(1)]
        [TestCase(7)]
        [TestCase(77)]
        [TestCase(1234)]
        public void TheEconomyIsTheSameWithAndWithoutTheCards(int seed)
        {
            var off = NewSim(seed); off.CardsOn = false;
            var on = NewSim(seed);
            Watched(off, 120);
            Watched(on, 120, s => { s.OpenTeaser(); s.ReturnCards(s.State.month - 12, 1); });
            Assert.AreEqual(Era.Town, on.State.era);
            Assert.Greater(on.State.threads.Count, 30); // #715: fewer stories, fewer threads. #61: term lines rest longer once told, so fewer office teasers pay off and reopen

            // Same runtime: the economy, the dice and the notables are identical.
            Assert.AreEqual(JobTests.Economy(off.State), JobTests.Economy(on.State), "economy, dice and notables");
            Assert.AreEqual(off.State.chronicle.Select(e => e.id + e.kind), on.State.chronicle.Select(e => e.id + e.kind), "the same stories, same ids");

            // The texts differ only where a line that knows too much was told before the town (or the early strange light).
            var stripped = JsonUtility.FromJson<SimState>(JsonUtility.ToJson(on.State));
            int swapped = 0;
            for (int i = 0; i < stripped.chronicle.Count; i++)
            {
                var a = off.State.chronicle[i]; var b = stripped.chronicle[i];
                if (a.text != b.text)
                {
                    swapped++;
                    Assert.IsTrue(KnowTooMuch.Any(a.text.Contains) || a.text.Contains("Keeper's lamp"), $"{a.text} / {b.text}");
                    b.text = a.text;
                }
                Assert.AreEqual(-1, a.threadId);
                b.threadId = -1;
            }
            TestContext.WriteLine($"seed {seed}: {swapped} lines swapped, {on.State.threads.Count} threads");
            stripped.threads = off.State.threads;
            stripped.threadNextId = off.State.threadNextId;
            stripped.teaserThreadId = off.State.teaserThreadId;
            Assert.AreEqual(JsonUtility.ToJson(off.State), JsonUtility.ToJson(stripped), "the whole box: notables, links, jobs, roles, ids, dice");
        }

        [Test]
        public void CardRecordsSurviveASave()
        {
            var sim = NewSim(77);
            Watched(sim, 40, s => s.OpenTeaser());
            var loaded = new SimCore(sim.Config, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));
            Assert.AreEqual(JsonUtility.ToJson(sim.State), JsonUtility.ToJson(loaded.State));
            Assert.Greater(loaded.State.threads.Count, 5);
            Assert.AreEqual(sim.CurrentTeaser, loaded.CurrentTeaser);

            Watched(sim, 30, s => s.OpenTeaser());
            Watched(loaded, 30, s => s.OpenTeaser());
            Assert.AreEqual(JsonUtility.ToJson(sim.State), JsonUtility.ToJson(loaded.State), "a loaded box goes on the same way");
            var a = sim.ReturnCardsCapped(sim.State.month - 240, 7); var b = loaded.ReturnCardsCapped(loaded.State.month - 240, 7);
            Assert.AreEqual(a.cards.Select(c => c.headline + c.teaser + c.score), b.cards.Select(c => c.headline + c.teaser + c.score));

            // A save from before the cards: entries not looked at, no threads. The links come back on load.
            var old = JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State));
            old.threads = new List<StoryThread>(); old.threadNextId = 0; old.teaserThreadId = -1;
            foreach (var e in old.chronicle) e.threadId = -1;
            var oldSim = new SimCore(sim.Config, old);
            var r = oldSim.ReturnCardsCapped(0, 7);
            Assert.AreEqual(7, r.cards.Count);
            Assert.IsTrue(old.chronicle.All(e => e.threadId >= 0));
            Assert.Greater(old.threads.Count, 0, "the story links are rebuilt");
            Assert.IsTrue(old.threads.All(t => t.source == ThreadSource.Link), "teasers aren't invented after the fact");
        }
    }
}
