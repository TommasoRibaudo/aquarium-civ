using AquariumCiv.Game;
using AquariumCiv.Sim;

namespace AquariumCiv.View
{
    /// <summary>#1013 debug panel "Troubles": set the sim's state so a trouble can be watched (people-and-narrator B7): a lean winter (the
    /// stores just under the lean line: people gather, the stalls thin, supper is one pot; the next growing month refills them and it ends),
    /// a crowded town (six more people in the homes), and what the town's troubles are now.</summary>
    public static class TroubleCheats
    {
        static SimCore Sim => GameClock.Instance != null ? GameClock.Instance.Sim : null;

        public static string Lean()
        {
            var sim = Sim;
            if (sim == null) return "no living box";
            sim.State.food = sim.State.population * SimCore.FoodLowPerPerson * 0.5f;
            PeopleView.Find()?.Planner?.Invalidate();
            return $"lean: food {sim.State.food:0} for {sim.State.population} people (lean under {sim.State.population * SimCore.FoodLowPerPerson:0}); " + Show();
        }

        public static string Crowded()
        {
            var sim = Sim;
            if (sim == null) return "no living box";
            sim.State.population += 6;
            PeopleView.Find()?.Planner?.Invalidate();
            return "six more people in the homes; " + Show();
        }

        public static string Show()
        {
            var sim = Sim;
            if (sim == null) return "no living box";
            var w = sim.NextWant();
            var pl = PeopleView.Find()?.Planner;
            var r = pl != null ? pl.ReasonsOn(PeopleView.Find().Now.day) : default;
            return $"food {sim.State.food:0}/{sim.FoodCap:0} ({(sim.PoorYear ? "a poor year" : "a good year")}), lean {w.foodLow}, supper {sim.SupperOn(sim.State.month)}; " +
                   $"crowded {w.crowded} (people {sim.State.population}, beds {sim.Housing}), stop {w.stop}; crowded homes {r.crowdedHomes} of {r.households}";
        }
    }
}
