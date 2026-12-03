using AquariumCiv.Life;
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;
using AquariumCiv.Sim.Settle;
using NUnit.Framework;

namespace AquariumCiv.Tests
{
    /// <summary>
    /// p9-ui-polish (tester p9, C_446_pen_choice): the pen's choice asked at night showed one empty ring and no second answer (the hunters
    /// asleep, so the fence side had nobody and nothing to hang its ring and tag from). Every two-answer choice the wolves stage lays out two
    /// answers, each with someone standing for it, apart, in view, and each with words for its tag; by day and at night.
    /// </summary>
    public class ChoiceAnswersInViewTests
    {
        static readonly float[] Hours = { 10f, 1.6f, 22.5f };

        static SimCore Box(bool dog)
        {
            var sim = WolfPackTests.Pack(7, new SimConfig { ecology = true, dilemmas = true });
            if (dog) { sim.DebugAdoptPup(); for (int i = 0; i <= SimCore.DogGrownMonths; i++) sim.Step(); }
            return sim;
        }

        static void AssertTwoLabelledAnswersInView(SimCore sim, Dilemma d, string what)
        {
            Assert.IsNotNull(d, what + ": raised");
            var v = sim.ViewOfDilemma(d);
            Assert.IsNotNull(v?.options, what);
            Assert.AreEqual(2, v.options.Length, what + ": two answers");
            for (int i = 0; i < 2; i++)
            {
                var o = v.options[i];
                string word = !string.IsNullOrEmpty(o.touch) ? o.touch : o.label;
                Assert.IsFalse(string.IsNullOrWhiteSpace(word), $"{what}: answer {i} has words for its tag");
            }
            foreach (float hour in Hours)
            {
                var planner = LifePlanner.Wired(sim);
                var st = planner.StageChoice(v, new ViewTime(sim.State.month, hour), 1f, 0f, 0f, -1f);
                Assert.IsNotNull(st, $"{what} at {hour}h: {planner.ChoiceWhyNot}");
                for (int i = 0; i < 2; i++)
                {
                    var s = st.sides[i];
                    Assert.Greater(s.people.Count, 0, $"{what} at {hour}h: someone stands for answer {i} (its ring and tag hang from them)");
                    Assert.IsTrue(WolfNight.InView(s.x, s.z), $"{what} at {hour}h: answer {i}'s ring ({s.x:0.00}, {s.z:0.00}) in view");
                    foreach (var (_, x, z) in s.people) Assert.IsTrue(WolfNight.InView(x, z), $"{what} at {hour}h: answer {i}'s person ({x:0.00}, {z:0.00}) in view");
                }
                Assert.Greater(Terrain.Dist(st.sides[0].x, st.sides[0].z, st.sides[1].x, st.sides[1].z), 0.15f, $"{what} at {hour}h: the two answers apart");
            }
        }

        [Test]
        public void ThePenChoice_TwoLabelledAnswers_InView_DayAndNight()
        {
            var sim = Box(true);
            sim.DebugDuckPenNow();
            Assume.That(sim.Settlement?.DuckPen(), Is.Not.Null);
            Assume.That(sim.GrownDogs, Is.GreaterThan(0));
            Assert.IsTrue(sim.DebugWolvesAtPenNow());
            AssertTwoLabelledAnswersInView(sim, sim.DebugRaiseLifeChoice(LifeChoices.Pen), "the pen");
        }

        [Test]
        public void TheThiefChoice_TwoLabelledAnswers_InView_DayAndNight()
        {
            var sim = Box(false);
            sim.DebugMeatThiefNow();
            AssertTwoLabelledAnswersInView(sim, sim.DebugRaiseLifeChoice(LifeChoices.Thief), "the thief");
        }

        [Test]
        public void TheKillChoice_TwoLabelledAnswers_InView_DayAndNight()
        {
            var sim = Box(false);
            Assume.That(sim.DebugWolfKillNow(), Is.Not.Null);
            AssertTwoLabelledAnswersInView(sim, sim.DebugRaiseLifeChoice(LifeChoices.Kill), "the ravens' kill");
        }
    }
}
