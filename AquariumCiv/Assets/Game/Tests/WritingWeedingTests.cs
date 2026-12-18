using System.Collections.Generic;
using System.Linq;
using AquariumCiv.Sim;
using NUnit.Framework;
using UnityEngine;
using static AquariumCiv.Tests.SimCoreTests;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// Research 21's weeding (#714 to #721; docs/design/writing-events.md). #714: no choice changes the economy (the leans are gone);
    /// the asks name who they are about (the travellers, the young people, the one who saw the wolves); the travellers' camp of their
    /// own is for good; one white-stag rule; the headman's well callbacks need a well; the pond family brings a boat (old saves
    /// migrate), and since 2026-11-16 a goat pen with one goat beside it. Pure C#, so it also runs in Tools/SimTests.
    /// </summary>
    public class WritingWeedingTests
    {
        static SimCore Raised(DilemmaDef def)
        {
            for (int s = 1; s <= 12; s++)
            {
                var sim = DilemmaContentTests.RaisedWithin40Years(def, s);
                if (sim != null) return sim;
            }
            return null;
        }

        static int SeedOf(DilemmaDef def)
        {
            for (int s = 1; s <= 12; s++) if (DilemmaContentTests.RaisedWithin40Years(def, s) != null) return s;
            return -1;
        }

        // ---------- #714: no leans ----------

        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void NoOptionHasALean_EachDilemmaBothWaysMakesTheSameFoodAndWood()
        {
            foreach (var def in DilemmaDefs.All)
            {
                // strangers who join add hands and mouths: that is who they are, not a lean
                if (def.options.Any(o => o.strangers > 0 && string.IsNullOrEmpty(o.apart))) continue;
                int seed = SeedOf(def);
                Assert.Greater(seed, 0, def.id);
                var a = DilemmaContentTests.RaisedWithin40Years(def, seed);
                var b = DilemmaContentTests.RaisedWithin40Years(def, seed);
                Assert.IsTrue(a.AnswerDilemma(a.State.dilemmas[0].id, 0, DilemmaPath.Card), def.id);
                Assert.IsTrue(b.AnswerDilemma(b.State.dilemmas[0].id, 1, DilemmaPath.Card), def.id);
                for (int m = 0; m < 24; m++)
                {
                    a.Step(); b.Step();
                    Assert.AreEqual(a.State.food, b.State.food, 1e-3f, $"{def.id} month {m}: the same food either way");
                    Assert.AreEqual(a.State.wood, b.State.wood, 1e-3f, $"{def.id} month {m}: the same wood either way");
                }
            }
        }

        [Test]
        public void AnOldSaveWithALeanAGoatPenAndTheOldCallbackIdsStillLoads()
        {
            var sim = NewSim(15, new SimConfig { dilemmas = true });
            var json = JsonUtility.ToJson(sim.State);
            // a save from before #714: a lean list and the pond family's goat pen
            json = json.Substring(0, json.Length - 1)
                + ",\"dilemmaLeans\":[{\"lean\":0,\"fromMonth\":3,\"untilMonth\":39,\"dilemmaId\":1}]}";
            var old = JsonUtility.FromJson<SimState>(json);
            old.consequenceProps.Add(new ConsequenceProp { id = 1, dilemmaId = 1, option = 0, kind = ConsequenceKind.LegacyGoatFence, placed = true });
            var back = new SimCore(new SimConfig { dilemmas = true }, old);
            // 2026-11-16 "Bring a pen back": the old pen is their boat, and a goat pen comes back beside it
            Assert.AreEqual(2, back.ConsequenceProps.Count, "the boat and the pen");
            var boat = back.ConsequenceProps[0];
            Assert.AreEqual(ConsequenceKind.ShoreBoat, boat.kind, "the old goat pen is their boat");
            Assert.IsTrue(boat.placed, "the boat keeps the old pen's spot");
            var pen = back.GoatPenProp;
            Assert.IsNotNull(pen);
            Assert.AreEqual(2, pen.id);
            Assert.AreEqual(1, pen.dilemmaId); Assert.AreEqual(0, pen.option);
            Assert.AreEqual(PropAnchor.Fire, pen.anchor);
            Assert.IsTrue(back.HasGoatPen, "the box has its pen as it loads: the goat may be named");
            Assert.AreEqual("their boat, upside down by the fire", KeeperChoices.PropName(ConsequenceKind.ShoreBoat));
            for (int m = 0; m < 12; m++) back.Step();
            Assert.IsTrue(pen.placed, "the pen is placed within the year");
            Assert.AreEqual(2, back.PenGoats, "#1034: the pen placed after the load comes with the nanny and her kid");
            CollectionAssert.DoesNotContain(ConsequenceKind.All, ConsequenceKind.LegacyGoatFence);
            // loading again adds no second pen
            var again = new SimCore(new SimConfig { dilemmas = true }, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(back.State)));
            Assert.AreEqual(1, again.ConsequenceProps.Count(p => p.kind == ConsequenceKind.GoatPen));
        }

        /// <summary>2026-11-16: a box that took "a home here" after #714 (a boat and no pen) gets its pen on load; the other answer does not.</summary>
        [Test]
        public void ABoatOnlySaveGetsItsGoatPenOnLoad()
        {
            var def = DilemmaDefs.All.Single(d => d.id == "village_hill_family");
            int home = System.Array.FindIndex(def.options, o => o.label == "a home here");
            for (int option = 0; option < 2; option++)
            {
                var sim = Raised(def);
                Assert.IsNotNull(sim);
                Assert.IsTrue(sim.AnswerDilemma(sim.OpenDilemma.id, option, DilemmaPath.Card));
                sim.State.consequenceProps.RemoveAll(p => p.kind == ConsequenceKind.GoatPen); // as a save from between #714 and now
                var back = new SimCore(new SimConfig { dilemmas = true }, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));
                Assert.AreEqual(option == home, back.HasGoatPen, option == home ? "the boat's family brings its pen back" : "the far-shore family has no pen");
            }
        }

        [Test]
        public void NobodyInAnAskComesFromOutsideTheBox()
        {
            // the closed world (feedback rule; writing-events.md §3): people live in the tank, nothing comes from beyond it
            foreach (var d in DilemmaDefs.All)
                foreach (var t in new[] { d.question }.Concat(d.askedBy?.Values ?? Enumerable.Empty<string>()).Concat(d.options.SelectMany(o => new[] { o.hint, o.label })))
                    foreach (var w in new[] { "past the sky wall", "behind the keeper's window", "beyond", "outside", "far-away", "the world" })
                        StringAssert.DoesNotContain(w, (t ?? "").ToLowerInvariant(), d.id);
        }

        [Test]
        public void TheRenamedCallbackIdsAndTheGoatOnlyWithItsPen()
        {
            var ids = DilemmaDefs.All.SelectMany(d => d.options).SelectMany(o => o.callbacks).Select(c => c.id).ToList();
            CollectionAssert.Contains(ids, "hill_neighbours_fish"); CollectionAssert.Contains(ids, "spring_timber_sunset");
            CollectionAssert.Contains(ids, "hill_joined_boat");
            CollectionAssert.DoesNotContain(ids, "hill_neighbours_eggs"); CollectionAssert.DoesNotContain(ids, "spring_timber_squirrels");
            foreach (var d in DilemmaDefs.All)
                foreach (var o in d.options)
                {
                    // 2026-11-16 "Bring a pen back": only the option that brings the pen names the goat, and the goat's callback needs the pen
                    if (o.prop2 == ConsequenceKind.GoatPen)
                    {
                        StringAssert.Contains("goat", o.done);
                        foreach (var c in o.callbacks.Where(c => (c.text + c.fallback).Contains("goat"))) Assert.AreEqual(ConsequenceKind.GoatPen, c.needsProp, c.id);
                        StringAssert.DoesNotContain("goat", o.label + o.hint, d.id);
                        continue;
                    }
                    foreach (var t in new[] { o.label, o.hint, o.done }.Concat(o.callbacks.SelectMany(c => new[] { c.text, c.fallback })))
                        StringAssert.DoesNotContain("goat", t ?? "", d.id);
                }
        }

        // ---------- #714: name who is asked about ----------

        [Test]
        public void VillageSpringNamesTwoYoungPeopleAndTheAnswerIsAboutThem()
        {
            var def = DilemmaDefs.All.Single(d => d.id == "village_spring");
            for (int opt = 0; opt < 2; opt++)
            {
                var sim = Raised(def);
                Assert.IsNotNull(sim);
                var d = sim.State.dilemmas[0];
                var y1 = sim.State.notables.Single(n => n.id == d.youngA);
                var y2 = sim.State.notables.Single(n => n.id == d.youngB);
                Assert.AreNotEqual(y1.id, y2.id);
                Assert.That(y1.age, Is.GreaterThanOrEqualTo(SimCore.AdultAge)); Assert.That(y2.age, Is.GreaterThanOrEqualTo(SimCore.AdultAge));
                var younger = sim.State.notables.Where(n => n.alive && n.age >= SimCore.AdultAge && n.age < 20f).ToList();
                if (younger.Count >= 2) Assert.That(y1.age < 20f && y2.age < 20f, "just came of age, when there are two such");
                string q = sim.QuestionOf(d);
                StringAssert.Contains(y1.name, q); StringAssert.Contains(y2.name, q);
                StringAssert.DoesNotContain("young ones", q);
                Assert.IsTrue(sim.AnswerDilemma(d.id, opt, DilemmaPath.Card));
                var done = sim.State.chronicle.Single(e => e.id == d.answerEntryId).text;
                StringAssert.Contains(y1.name, done); StringAssert.Contains(y2.name, done);
                Assert.IsTrue(y1.chosenByKeeper && y2.chosenByKeeper, "both are sent by the Keeper");
                var cb = sim.DebugFireCallbackNow();
                Assert.IsNotNull(cb);
                StringAssert.DoesNotContain("{", cb.text);
            }
        }

        // ---------- #714: the headman's meetings by the well ----------

        [Test]
        public void TheMeetingsByTheWellAreNeverToldWithoutAWell()
        {
            var def = DilemmaDefs.All.Single(d => d.id == "village_headman");
            foreach (var o in def.options)
                foreach (var c in o.callbacks.Where(c => c.text.Contains("well")))
                {
                    Assert.AreEqual(BuildingType.Well, c.needsBuilding, c.id);
                    StringAssert.DoesNotContain("well", c.fallback, c.id);
                }
            var sim = Raised(def);
            Assert.IsNotNull(sim);
            var d = sim.State.dilemmas[0];
            Assert.IsTrue(sim.AnswerDilemma(d.id, 0, DilemmaPath.Card));
            sim.State.buildings.RemoveAll(b => b.type == BuildingType.Well);
            ChronicleEntry e;
            while ((e = sim.DebugFireCallbackNow()) != null) StringAssert.DoesNotContain("by the well", e.text);
        }

        // ---------- #714: the woodpile it asks about exists ----------

        [Test]
        public void TheWinterRitualsWaitForTheFirstWildWoodOnALivingLand_AndTheCutChoiceIsNeverAsked()
        {
            var cfg = new SimConfig { ecology = true, dilemmas = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(7, cfg));
            Assume.That(sim.NewStartOn, "a living land");
            Assert.IsFalse(DilemmaDefs.All.Any(d => d.id == "camp_winter"), "feedback#129: cut");
            Assert.AreEqual("no such dilemma", sim.DilemmaWhyNot("camp_winter"));
            sim.DebugBuild(BuildingType.Lumbermill);
            sim.Step();
            Assert.IsEmpty(sim.Rituals.ToArray(), "no woodpile yet: no winter customs");
            sim.State.newStart.firstWildWoodMonth = sim.State.month;
            sim.Step();
            CollectionAssert.AreEqual(new[] { RitualKind.Berrying, RitualKind.Woodpile }, sim.Rituals.ToArray(), "both, on their own");
            Assert.IsTrue(sim.ConsequenceProps.Any(p => p.kind == ConsequenceKind.WoodpileRoof), "the woodpile's roof is queued");
            Assert.IsFalse(sim.ConsequenceProps.Any(p => p.kind == ConsequenceKind.Baskets), "#967: no stack of berry baskets");
        }

        [Test]
        public void TheBasketStackIsGone_FromEveryChoiceAndFromAnOldSave()
        {
            // #967 (owner 2026-12-11, feedback#134): nothing leaves the stack of berry baskets, and an old save's stack is dropped on load
            foreach (var def in DilemmaDefs.All.Concat(DilemmaDefs.Retired).Concat(SmallChoices.All))
                foreach (var o in def.options)
                    Assert.AreNotEqual(ConsequenceKind.Baskets, o.prop, $"{def.id}: {o.label}");
            CollectionAssert.DoesNotContain(ConsequenceKind.All, ConsequenceKind.Baskets);
            var sim = NewSim(3, new SimConfig { dilemmas = true });
            sim.State.consequenceProps = new System.Collections.Generic.List<ConsequenceProp>
            {
                new ConsequenceProp { id = 1, dilemmaId = -1, kind = ConsequenceKind.Baskets, anchor = PropAnchor.Fire, placed = true },
                new ConsequenceProp { id = 2, dilemmaId = -1, kind = ConsequenceKind.WoodpileRoof, anchor = PropAnchor.Fire, placed = true },
            };
            var loaded = new SimCore(new SimConfig { dilemmas = true }, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));
            Assert.IsFalse(loaded.ConsequenceProps.Any(p => p.kind == ConsequenceKind.Baskets), "the old stack is dropped");
            Assert.IsTrue(loaded.ConsequenceProps.Any(p => p.kind == ConsequenceKind.WoodpileRoof), "the other things stay");
        }

        [Test]
        public void TheWinterRitualsNeedTheStoriesSwitch()
        {
            var cfg = new SimConfig { dilemmas = false };
            var sim = new SimCore(cfg, SimCore.NewWorld(7, cfg));
            sim.DebugBuild(BuildingType.Lumbermill);
            for (int m = 0; m < 24; m++) sim.Step();
            Assert.IsEmpty(sim.Rituals.ToArray(), "stories off (Editor runs): as before");
        }

        [Test]
        public void AnOldSavesCampWinter_OpenLapsesOnLoad_AnsweredGetsTheOtherRitualToo()
        {
            var cfg = new SimConfig { dilemmas = true };
            var old = WinterCamp(false);
            old.State.dilemmas.Add(new Dilemma { id = 900, defId = "camp_winter", state = DilemmaState.Open, month = old.State.month });
            var loaded = new SimCore(cfg, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(old.State)));
            Assert.AreEqual(DilemmaState.Lapsed, loaded.FindDilemma(900).state);
            Assert.IsNull(loaded.OpenDilemma, "it no longer holds the open slot");

            var answered = WinterCamp(false);
            answered.State.dilemmas.Add(new Dilemma { id = 901, defId = "camp_winter", state = DilemmaState.Answered, end = DilemmaEnd.Answered, option = 0, month = answered.State.month, endMonth = answered.State.month });
            answered.State.customs.Add(RitualKind.CustomOf(RitualKind.Berrying));
            var back = new SimCore(cfg, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(answered.State)));
            Assert.IsNotNull(back.DilemmaDefOf(back.FindDilemma(901)), "the old answer still reads in the book");
            back.Step();
            CollectionAssert.AreEqual(new[] { RitualKind.Berrying, RitualKind.Woodpile }, back.Rituals.ToArray());
        }

        /// <summary>A camp with its woodpile (ecology off: no wild wood to wait for); stepped once when <paramref name="step"/>.</summary>
        static SimCore WinterCamp(bool step = true)
        {
            var cfg = new SimConfig { dilemmas = true };
            var sim = new SimCore(cfg, SimCore.NewWorld(7, cfg));
            sim.DebugBuild(BuildingType.Lumbermill);
            if (step) sim.Step();
            return sim;
        }

        // ---------- #714: one white-stag rule ----------

        [Test]
        public void TheWhiteStagLetThemDecideIsTheChiefsTrait()
        {
            foreach (var (trait, hunt) in new[] { ("the kind", false), ("the dreamer", false), ("the brave", true), ("the grump", true) })
            {
                var sim = PlacedLifeTests.Camp(9, 30);
                foreach (var n in sim.State.notables) n.trait = trait;
                Assert.IsTrue(sim.DebugWhiteStagNow());
                Assert.AreEqual(hunt, sim.WhiteStagLetThemDecide(), trait);
            }
        }

        // ---------- #716: office and role lines name only things in the box ----------

        static readonly string[] Missing = { "goat", "sheep", "chimney", "hat day", "sack race", "egg-and-spoon", "turns to glass", "see over the glass", "the hill", "very large dog" };

        /// <summary>A source file of the sim, found from the Unity project root (the Editor's working folder) or the repo (dotnet test).</summary>
        static string SimSource(string file)
        {
            foreach (var root in new[] { System.IO.Directory.GetCurrentDirectory(), TestContext.CurrentContext.TestDirectory })
                for (var d = new System.IO.DirectoryInfo(root); d != null; d = d.Parent)
                    foreach (var rel in new[] { "Assets/Game/Sim/" + file, "AquariumCiv/Assets/Game/Sim/" + file })
                    {
                        var p = System.IO.Path.Combine(d.FullName, rel);
                        if (System.IO.File.Exists(p)) return System.IO.File.ReadAllText(p);
                    }
            Assert.Fail("source not found: " + file);
            return null;
        }

        [Test]
        public void NoOfficeOrRoleLineNamesAThingTheBoxNeverHas()
        {
            foreach (var t in SimCore.AllTermText())
                foreach (var w in Missing) StringAssert.DoesNotContain(w, t.ToLowerInvariant(), t);
            foreach (var file in new[] { "SimCore.Office.cs", "SimCore.Roles.cs" })
            {
                // the tables and inline lines, comments left out
                var code = string.Join("\n", SimSource(file).Split('\n').Select(l => { int c = l.IndexOf("//"); return c >= 0 ? l.Substring(0, c) : l; }));
                foreach (var w in Missing) StringAssert.DoesNotContain(w, code.ToLowerInvariant(), file);
            }
        }

        static (SimCore sim, Notable chief) CampChief(int seed, string trait, bool ecology = false)
        {
            var cfg = new SimConfig { ecology = ecology };
            var sim = ecology ? new SimCore(cfg, SimCore.NewWorld(seed, cfg)) : NewSim(seed, cfg);
            var chief = sim.HolderOf(RoleType.Chief);
            Assume.That(chief, Is.Not.Null);
            chief.trait = trait; chief.age = 20f; chief.lifespan = 200f;
            return (sim, chief);
        }

        /// <summary>Every term line this chief tells over <paramref name="years"/> years, asked for every season.</summary>
        static List<string> TermLines(SimCore sim, int years)
        {
            var told = new List<string>();
            for (int m = 0; m < years * SimConfig.MonthsPerYear; m++)
            {
                sim.Step();
                if (m % 3 == 0 && sim.DebugTermStory(RoleType.Chief) is ChronicleEntry e) told.Add(e.text);
            }
            told.AddRange(sim.State.chronicle.Where(e => e.kind.StartsWith("term_")).Select(e => e.text));
            return told;
        }

        [Test]
        public void ACampTinkererHasNoDeviceLine_TheWeathervaneIsTownOnly()
        {
            var (sim, _) = CampChief(7, "the tinkerer");
            Assert.IsNull(sim.DebugTermStory(RoleType.Chief), "no device line is true of a camp");
            Assert.IsEmpty(TermLines(sim, 3).Where(t => t.Contains("weathervane") || t.Contains("cart")));
        }

        [Test]
        public void ACampGrumpPutsTheFireLowNotTheLamps()
        {
            var (sim, _) = CampChief(7, "the grump");
            var lines = TermLines(sim, 12);
            Assert.IsEmpty(lines.Where(t => t.Contains("lamps out")), "no lamps in a camp");
            Assume.That(lines.Any(t => t.Contains("made a rule")));
            Assert.IsTrue(lines.Where(t => t.Contains("made a rule")).All(t => t.Contains("the fire goes low early")));
        }

        [Test]
        public void TheDreamersWalkNeedsTheKeepersTree_TheLoudToastNeedsDucks()
        {
            var (dreamer, _) = CampChief(7, "the dreamer"); // ecology off: no Keeper's tree, no ducks
            Assert.IsEmpty(TermLines(dreamer, 12).Where(t => t.Contains("Keeper's tree") || t.Contains("over the glass")));
            var (loud, _) = CampChief(7, "the loud");
            var lines = TermLines(loud, 12);
            Assert.IsEmpty(lines.Where(t => t.Contains("ducks")), "no ducks on the pond, no toast that scares them");
            Assert.IsEmpty(lines.Where(t => t.Contains("far side of the glass")));
        }

        [Test]
        public void ACampWorrierRingsTheFireWithStones()
        {
            var (sim, _) = CampChief(7, "the worrier");
            var lines = TermLines(sim, 12);
            Assert.IsEmpty(lines.Where(t => t.Contains("lanterns hung")), "the lantern line is the village's");
        }

        // ---------- #721: the rituals replay every year ----------

        static SimCore WithChoice(string defId, int option)
        {
            var def = DilemmaDefs.All.Single(d => d.id == defId);
            var sim = Raised(def);
            Assert.IsNotNull(sim, defId);
            Assert.IsTrue(sim.AnswerDilemma(sim.State.dilemmas[0].id, option, DilemmaPath.Card));
            return sim;
        }

        [TestCase("village_harvest", 0, RitualKind.Feast)]
        [TestCase("village_harvest", 1, RitualKind.Offering)]
        public void EachAnswerBringsItsRitualBackEveryYearInItsSeason_WithANamedLeader(string defId, int option, string ritual)
        {
            var sim = WithChoice(defId, option);
            CollectionAssert.AreEqual(new[] { ritual }, sim.Rituals.Where(k => k != RitualKind.Berrying && k != RitualKind.Woodpile).ToArray(), "only the chosen ritual");
            Played(sim, ritual);
        }

        [TestCase(RitualKind.Berrying)]
        [TestCase(RitualKind.Woodpile)]
        public void EachWinterRitualComesBackEveryYearInItsSeason_WithANamedLeader(string ritual) => Played(WinterCamp(), ritual); // feedback#129: no choice

        static void Played(SimCore sim, string ritual)
        {
            var played = new List<(string kind, Notable lead, ChronicleEntry e, int cal)>();
            sim.RitualPlayed += (k, lead, e) => { if (k == ritual) played.Add((k, lead, e, sim.CalendarMonth)); };
            for (int m = 0; m < 6 * SimConfig.MonthsPerYear; m++) { sim.Step(); if (sim.State.eraReady) sim.AdvanceEra(); }
            Assert.That(played.Count, Is.InRange(5, 6), "once a year");
            Assert.IsTrue(played.All(p => p.kind == ritual && p.cal == RitualKind.MonthOf(ritual)), "in its season");
            Assert.IsTrue(played.All(p => p.lead != null && p.e.text.Length > 0 && !p.e.text.Contains("{")), "a named leader");
            Assert.AreEqual(SimCore.RitualFirstKind(ritual), played[0].e.kind, "a card the first time");
            Assert.IsTrue(played.Skip(1).All(p => p.e.kind == SimCore.RitualYearKind(ritual)), "History after");
            Assert.AreEqual("custom", SimCore.GroupOf(played[0].e.kind));
            Assert.AreEqual("hidden", SimCore.GroupOf(played[1].e.kind), "never a card again");
            foreach (var p in played) foreach (var w in new[] { "hill", "goat", "glass", "tank" }) StringAssert.DoesNotContain(w, p.e.text.ToLowerInvariant());
        }

        [Test]
        public void ARitualSurvivesASaveAndAnEraChange_AndALapseStartsIt()
        {
            var sim = WinterCamp();
            for (int m = 0; m < 2 * SimConfig.MonthsPerYear; m++) sim.Step();
            int before = sim.RitualTimes(RitualKind.Berrying);
            Assert.GreaterOrEqual(before, 1);
            var back = new SimCore(new SimConfig { dilemmas = true }, JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State)));
            Assert.IsTrue(back.ForceNextEra());
            for (int m = 0; m < 2 * SimConfig.MonthsPerYear; m++) back.Step();
            Assert.Greater(back.RitualTimes(RitualKind.Berrying), before, "still every autumn, in the village");
            Assert.AreEqual(1, back.State.chronicle.Count(e => e.kind == SimCore.RitualFirstKind(RitualKind.Berrying)), "the card only once");

            var def = DilemmaDefs.All.Single(d => d.id == "village_harvest");
            var lapsed = Raised(def);
            Assert.IsTrue(lapsed.DebugLapseDilemma());
            Assert.AreEqual(1, lapsed.Rituals.Count(k => k == RitualKind.Feast || k == RitualKind.Offering), "the people's pick starts a ritual too");
        }

        [Test]
        public void TheTownGrowsTheRituals_AndTheOfferingBasketIsEmptyInSpring()
        {
            var sim = WithChoice("village_harvest", 1);
            for (int m = 0; m < 2 * SimConfig.MonthsPerYear; m++) sim.Step();
            Assert.IsTrue(sim.State.chronicle.Any(e => e.text.Contains(sim.KeeperTreeGrown ? "Keeper's tree" : "tallest tree") && e.kind.StartsWith("ritual_offering")), "#723: the Keeper's tree once it stands, else the tallest tree");
            Assert.IsTrue(sim.State.chronicle.Any(e => e.kind == "ritual_offering_empty"), "the basket is empty in spring");
            Assert.AreEqual("hidden", SimCore.GroupOf("ritual_offering_empty"));
        }

        [Test]
        public void TheDebugCheatPlaysEachRitualNow()
        {
            var sim = NewSim(3, new SimConfig { dilemmas = true });
            foreach (var k in RitualKind.All)
            {
                var e = sim.DebugPlayRitual(k);
                Assert.IsNotNull(e, k);
                Assert.AreEqual(SimCore.RitualFirstKind(k), e.kind);
                Assert.IsFalse(string.IsNullOrEmpty(RitualKind.Caption(k)));
            }
            Assert.IsNull(sim.DebugPlayRitual("nope"));
        }

        /// <summary>#721 Editor pass: a ritual played while the Keeper watches is a held moment (no card), named by its line; away, it is held
        /// too and waits for the Keeper (B3 tester fixes); a held ritual not staged within its season is History.</summary>
        [Test]
        public void AWatchedRitualIsAHeldMoment_AwayItIsItsLine()
        {
            var sim = NewSim(3, new SimConfig { dilemmas = true, moments = true });
            for (int m = 0; m < 12; m++) sim.Advance(1.0 / 12);
            foreach (var k in RitualKind.All)
            {
                var e = sim.DebugPlayRitual(k);
                var held = sim.MomentOfEntry(e.id);
                Assert.IsNotNull(held, k + ": held for the Keeper");
                Assert.AreEqual(MomentKind.Ritual, held.kind);
                Assert.AreEqual(k, sim.RitualOfEntry(e.id));
                Assert.AreEqual(e.notableId, held.personA, "led by its named person");
                Assert.IsTrue(sim.MomentHidesCard(e), "watched live, not a card");
            }
            Assert.IsNull(SimCore.RitualOfLine("ritual_offering_empty"), "the empty basket is a line, not a moment");
            Assert.AreEqual(RitualKind.Feast, SimCore.RitualOfLine(SimCore.RitualYearKind(RitualKind.Feast)));

            var away = NewSim(4, new SimConfig { dilemmas = true, moments = true });
            for (int m = 0; m < 12; m++) away.Advance(1.0 / 12);
            away.State.customs ??= new List<string>();
            away.State.customs.Add(RitualKind.CustomOf(RitualKind.Woodpile));
            away.CatchUp(2.0);
            var line = away.State.chronicle.LastOrDefault(x => SimCore.RitualOfLine(x.kind) == RitualKind.Woodpile);
            Assume.That(line, Is.Not.Null, "autumn came while away");
            // B3 tester fixes: held moments wait for the Keeper (decisions.md 2026-11-06, "hold, stage, ask"): away, the ritual is held too; it
            // waits while its season lasts and is History after
            var awayHeld = away.MomentOfEntry(line.id);
            Assert.IsNotNull(awayHeld, "away: the ritual waits for the Keeper");
            // #1012: a fuller queue may card it (QueueFull, the queue's own cap); the season rule is what this checks
            bool inSeason = away.State.month - line.month <= MomentRules.RitualHoldMonths;
            if (inSeason && awayHeld.state == HeldMomentState.Carded) Assert.AreEqual(MomentCardReason.QueueFull, awayHeld.cardReason, "within its season only a full queue cards it");
            else Assert.AreEqual(inSeason ? HeldMomentState.Waiting : HeldMomentState.Carded, awayHeld.state, "it waits within its season, History after");

            var stale = NewSim(5, new SimConfig { dilemmas = true, moments = true });
            for (int m = 0; m < 12; m++) stale.Advance(1.0 / 12);
            var se = stale.DebugPlayRitual(RitualKind.Feast);
            var sm = stale.MomentOfEntry(se.id);
            for (int m = 0; m <= MomentRules.RitualHoldMonths; m++) stale.Step();
            Assert.AreEqual(HeldMomentState.Carded, sm.state, "its season is over: History");
        }

        [Test]
        public void TheFeastCallbackCountsTheSeats()
        {
            var sim = WithChoice("village_harvest", 0);
            ChronicleEntry e;
            var told = new List<string>();
            while ((e = sim.DebugFireCallbackNow()) != null) told.Add(e.text);
            Assert.IsTrue(told.All(t => !t.Contains("{")), string.Join(" / ", told));
            Assert.IsTrue(told.Any(t => t.Contains("seats now")), string.Join(" / ", told));
        }

        // ---------- #720: LandWords keeps the era's nouns, no phrase swaps ----------

        /// <summary>#720: every choice, callback and chronicle line, rendered on both lands over years and eras, never says the old
        /// misfires ("the warmest spot", "chose the camp") or a thing no box has (goat, hens, kitten); LandWords only turns the camp's
        /// huts into tents.</summary>
        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void NoLineOnEitherLandSaysAGoatOrAPatchedPhrase()
        {
            string[] bad = { "the warmest spot", "chose the camp", "hens", "kitten" }; // "goat": gated on the pen since 2026-11-16 (below, and ContentRules.Gates)
            var defs = DilemmaDefs.All.Concat(SmallChoices.All).Concat(LifeChoices.All).ToList();
            foreach (bool living in new[] { false, true })
                foreach (int seed in new[] { 1, 2 })
                {
                    var cfg = new SimConfig { dilemmas = true, ecology = living };
                    var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
                    var told = new List<string>();
                    sim.Chronicled += e => { told.Add(e.text); if (!sim.HasGoatPen) StringAssert.DoesNotContain("goat", e.text.ToLowerInvariant(), "no pen, no goat"); };
                    for (int y = 0; y < 50; y++) { sim.Advance(1); if (sim.State.eraReady) sim.AdvanceEra(); if (y % 12 == 0) foreach (var d in defs) told.AddRange(DilemmaContentTests.AllText(d).Select(t => sim.LandWords(DilemmaContentTests.Fill(t)))); }
                    foreach (var t in told.Where(x => !string.IsNullOrEmpty(x)))
                        foreach (var w in bad) StringAssert.DoesNotContain(w, t.ToLowerInvariant(), $"{(living ? "living land" : "slice")} seed {seed}: \"{t}\"");
                }
            var camp = new SimCore(new SimConfig { ecology = true }, SimCore.NewWorld(3, new SimConfig { ecology = true }));
            Assume.That(camp.State.era == Era.Camp && camp.EcologyOn);
            Assert.AreEqual("The Keeper chose the woodpile.", camp.LandWords("The Keeper chose the woodpile."), "no phrase swaps");
            Assert.AreEqual("the tent across the pond", camp.LandWords("the hut across the pond"), "the camp's tents stay (era nouns)");
            Assert.AreEqual("They moved in with a goat.", camp.LandWords("They moved in with a goat."), "a bad line is fixed at its source, not patched");
        }

        // ---------- #718: the shaping-only text is gone ----------

        [Test]
        public void NobodyMakesAWish_AndAnOldSavesOpenWishStillCloses()
        {
            var sim = NewSim(1); // the slice (no ecology): wishes used to come every few years
            for (int y = 0; y < 30; y++) { sim.Advance(1); if (y % 3 == 0) sim.PlaceNudge(SimCore.NudgeKind.Rain, 0.2f, 0.1f); }
            Assert.AreEqual(0, sim.State.wishes.Count, "no wish in 30 years");
            Assert.IsFalse(sim.State.chronicle.Any(e => e.kind == "wish"));

            var old = NewSim(2);
            var n = old.State.notables.First(x => x.alive);
            old.State.wishes.Add(new Wish { id = 1, notableId = n.id, kind = SimCore.NudgeKind.Rain, month = old.State.month, state = WishState.Open });
            var back = new SimCore(new SimConfig(), JsonUtility.FromJson<SimState>(JsonUtility.ToJson(old.State)));
            back.Step();
            Assert.AreNotEqual(WishState.Open, back.State.wishes.Single().state, "an old open wish closes quietly, at once (#718 Editor pass)");
            Assert.IsFalse(back.ReturnCardsCapped(0, 7).cards.Any(c => c.lead.kind == "wish"), "and is never a card");
        }

        [Test]
        public void NoSkyCrumbNoLensNoTapBackNoGiftTeaser_TheDollHoldsTheCloth()
        {
            var sim = NewSim(4);
            for (int y = 0; y < 60; y++)
            {
                sim.Advance(1);
                if (sim.State.eraReady) sim.AdvanceEra();
                if (y % 2 == 0) sim.PlaceNudge(y % 4 == 0 ? SimCore.NudgeKind.Lamp : SimCore.NudgeKind.Rain, 0.1f * (y % 5), -0.1f);
                sim.OpenTeaser();
            }
            Assert.IsNull(sim.FindRelic(RelicId.SkyCrumb)); Assert.IsNull(sim.FindRelic(RelicId.Lens));
            Assert.IsNull(sim.DebugGiveRelic(RelicId.SkyCrumb)); Assert.IsNull(sim.DebugGiveRelic(RelicId.Lens));
            CollectionAssert.AreEquivalent(new[] { RelicId.FestivalMask, RelicId.KeeperDoll, RelicId.LeftSandal }, RelicId.All, "the book's three");
            Assert.IsNull(typeof(SimCore).GetMethod("KeeperTapped"), "#718: the tap-back is gone");
            Assert.IsNull(typeof(SimCore).GetMethod("DebugForceWish"), "#718: no wish can be made");
            Assert.IsFalse(sim.State.threads.Any(t => t.source == ThreadSource.Gift), "no gift teaser");
            Assert.AreEqual("cloth", sim.DollProp);
            foreach (int no in new[] { 9, 10, 13, 19, 20, 32, 33, 34, 39 }) Assert.IsFalse(SimCore.LineBank.Any(l => l.no == no), $"bank line {no}");
            foreach (var e in sim.State.chronicle) foreach (var w in new[] { "Sky Bread", "Eye-Glass", "knocked" }) StringAssert.DoesNotContain(w, e.text);
            foreach (Era era in new[] { Era.Camp, Era.Village }) StringAssert.DoesNotContain("Sky Bread", sim.EraTitle(era));
        }

        // ---------- #715: the story stream ----------

        /// <summary>The story stream's kinds (SimCore.Story.cs), the kept ones and the dropped ones.</summary>
        public static readonly string[] StoryKinds =
            new[] { "wedding", "friendship", "rivalry", "reconcile", "apprentice", "elder", "naming", "anniversary", "snow", "lost" }
            .Concat(SimCore.DroppedStoryKinds).ToArray();

        /// <summary>How many entries of each story kind a box tells in <paramref name="years"/> years, the eras advanced when ready.</summary>
        public static Dictionary<string, int> StoryCounts(bool ecology, int seed, int years = 100)
        {
            var cfg = new SimConfig { ecology = ecology };
            var sim = new SimCore(cfg, SimCore.NewWorld(seed, cfg));
            for (int m = 0; m < years * SimConfig.MonthsPerYear; m++)
            {
                sim.Step();
                if (sim.State.eraReady) sim.AdvanceEra();
            }
            var c = StoryKinds.ToDictionary(k => k, k => 0);
            foreach (var e in sim.State.chronicle) if (c.ContainsKey(e.kind)) c[e.kind]++;
            return c;
        }

        [Test]
        public void NoSliceOfLifeTeaser_AndTheRivalryTeaserSaysAgainOnlyOnARepeat()
        {
            var sim = NewSim(5);
            for (int m = 0; m < 240; m++) { sim.Step(); sim.OpenTeaser(); if (sim.State.eraReady) sim.AdvanceEra(); }
            Assert.IsFalse(sim.State.threads.Any(t => t.source == ThreadSource.Slice), "no slice-of-life teaser is ever opened");
            foreach (var t in sim.State.threads) StringAssert.DoesNotContain("raft", t.teaser);

            var box = NewSim(5);
            var adults = box.State.notables.Where(n => n.alive && n.age >= SimCore.AdultAge).OrderBy(n => n.id).ToList();
            foreach (var n in adults) { n.friendId = -1; n.rivalId = -1; n.partnerId = -1; }
            // the chief's rival has a teaser of its own that comes first (the seat): the quarrel is between two who aren't the chief
            int chief = (box.State.roles ?? new List<RoleSeat>()).Where(r => r.role == RoleType.Chief).Select(r => r.holderId).DefaultIfEmpty(-1).First();
            adults = adults.Where(n => n.id != chief).ToList();
            var a = adults[0]; var b = adults[1];
            a.rivalId = b.id; b.rivalId = a.id;
            box.State.chronicle.Add(new ChronicleEntry { id = 900001, month = box.State.month, kind = "rivalry", text = "x", notableId = a.id, otherNotableId = b.id });
            string first = box.OpenTeaser();
            if (first != null && first.Contains("aren't speaking"))
            {
                StringAssert.EndsWith("aren't speaking.", first, "the first quarrel");
                box.State.chronicle.Add(new ChronicleEntry { id = 900002, month = box.State.month, kind = "reconcile", text = "y", notableId = a.id, otherNotableId = b.id });
                box.State.teaserThreadId = -1;
                foreach (var t in box.State.threads) t.state = ThreadState.Died;
                string again = box.OpenTeaser();
                Assume.That(again, Does.Contain("aren't speaking"));
                StringAssert.EndsWith("aren't speaking again.", again, "after they made up once");
            }
            else Assert.Fail("another teaser came first: " + first);
        }

        [Test]
        public void AnOldSaveWithDroppedStoryKindsLoadsAndKeepsThem()
        {
            var sim = NewSim(9);
            sim.State.chronicle.Add(new ChronicleEntry { id = 900010, month = 3, kind = "storm", text = "A great storm rattled the glass.", salience = 0.5f });
            sim.State.chronicle.Add(new ChronicleEntry { id = 900011, month = 4, kind = "invention", text = "Ada invented a bucket that pours itself.", salience = 0.62f });
            var back = JsonUtility.FromJson<SimState>(JsonUtility.ToJson(sim.State));
            var box = new SimCore(new SimConfig(), back);
            for (int m = 0; m < 24; m++) box.Step();
            Assert.IsTrue(box.State.chronicle.Any(e => e.kind == "storm" && e.text.Contains("storm")), "an old storm stays in History");
            Assert.IsTrue(box.State.chronicle.Any(e => e.kind == "invention"));
        }

        [Test]
        public void NoGoatsPiesOrSackRacesInTheStoryText()
        {
            var lines = SimCore.FestivalLines.Concat(SimCore.CampFestivalLines);
            foreach (var t in lines) foreach (var w in new[] { "goat", "pies", "sack race" }) StringAssert.DoesNotContain(w, t);
            var sim = NewSim(7);
            for (int m = 0; m < 100 * 12; m++) { sim.Step(); if (sim.State.eraReady) sim.AdvanceEra(); }
            foreach (var e in sim.State.chronicle.Where(e => StoryKinds.Contains(e.kind) || e.kind == "festival" || e.kind == "era_festival"))
                foreach (var w in new[] { "goat", "pies", "sack race", "in the hills" }) StringAssert.DoesNotContain(w, e.text, e.kind);
        }

        [Category("Slow")] // #819: over 0.5 s in dotnet SimTests; the fast tier skips it, CI and the nightly run keep it
        [Test]
        public void TheStoryStreamTellsNoneOfTheDroppedKinds_A100YearRun()
        {
            foreach (bool eco in new[] { true, false })
            {
                var counts = StoryCounts(eco, 7);
                foreach (var k in SimCore.DroppedStoryKinds) Assert.AreEqual(0, counts.TryGetValue(k, out var n) ? n : 0, $"{k} (ecology {eco})");
                Assert.Greater(counts.Values.Sum(), 10, "the stream still tells stories");
            }
        }
    }
}
