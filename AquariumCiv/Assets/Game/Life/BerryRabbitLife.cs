// #430 (docs/design/animation-specs.md B17.c, B17.d): the rules of the small berry and rabbit scenes, pure (no Unity), so they run in
// Tools/SimTests. View/CampLife.Berries.cs plays the scenes; View/Beats/BerryRabbitScenes.cs builds their timelines.
using AquariumCiv.Sim;
using AquariumCiv.Sim.Eco;

namespace AquariumCiv.Life
{
    /// <summary>#430: when the drying mat lies by a tent and what is on it (B17.c), and when a snare may be set and what a check finds (B17.d).</summary>
    public static class BerryRabbitLife
    {
        // ================================================================== B17.c the drying mat
        /// <summary>B17.c: the calendar month the berries are spread (late summer) and the one they are sacked in (early autumn).</summary>
        public const int SpreadMonth = 7, SackMonth = 8;
        /// <summary>B17.c [est]: the view hour the spread plays (a gatherer back from the bushes mid-morning), and the sack's.</summary>
        public const float SpreadHour = 10f, SackHour = 10.5f;
        /// <summary>B17.c [est]: the berries go from fresh red-purple to dried near-black over this many view hours (a day and a quarter).</summary>
        public const float DryHours = 30f;

        public enum MatStage
        {
            /// <summary>No mat (out of season, no berries, or the town: owner's call 2026-12-01, the smokehouse takes the work, #878).</summary>
            None,
            /// <summary>Late summer before the spread: the hide mat is laid out by the tent, empty.</summary>
            Laid,
            /// <summary>The berries are on it, drying (<see cref="Darkness"/>).</summary>
            Drying,
        }

        /// <summary>B17.c, owner 2026-12-01: the mat belongs to the camp and the village only; in the town it is taken down (the smokehouse's
        /// loft dries the berries, #878).</summary>
        public static bool MatEra(Era era) => era == Era.Camp || era == Era.Village;

        /// <summary>What the mat shows at calendar month <paramref name="calMonth"/>, view hour <paramref name="hour"/>: laid out from the
        /// start of late summer, the berries on it from the spread, gone once they are sacked in early autumn. <paramref name="berries"/>: the
        /// land grows berries (SimCore.BerriesGrow).</summary>
        public static MatStage StageAt(Era era, int calMonth, float hour, bool berries)
        {
            if (!MatEra(era) || !berries) return MatStage.None;
            if (calMonth == SpreadMonth) return hour < SpreadHour ? MatStage.Laid : MatStage.Drying;
            if (calMonth == SackMonth) return hour < SackHour ? MatStage.Drying : MatStage.None;
            return MatStage.None;
        }

        /// <summary>The view hours the berries have been drying at calendar month <paramref name="calMonth"/>, hour <paramref name="hour"/>
        /// (0 before the spread).</summary>
        public static float HoursDrying(int calMonth, float hour) =>
            calMonth == SpreadMonth ? System.Math.Max(0f, hour - SpreadHour) : calMonth == SackMonth ? 24f - SpreadHour + hour : 0f;

        /// <summary>B17.c: how dark the patch is (0 fresh, 1 dried) after <paramref name="hours"/> view hours on the mat.</summary>
        public static float Darkness(float hours) => hours <= 0f ? 0f : hours >= DryHours ? 1f : hours / DryHours;

        /// <summary>B17.c: the spread plays now (natural): late summer, the spread's hour, the mat's era.</summary>
        public static bool SpreadDue(Era era, int calMonth, float hour, bool berries) =>
            MatEra(era) && berries && calMonth == SpreadMonth && hour >= SpreadHour && hour < SpreadHour + 1.5f;

        /// <summary>B17.c: the sack is filled and carried to the stash now (natural): early autumn, the sack's hour, the mat's era.</summary>
        public static bool SackDue(Era era, int calMonth, float hour, bool berries) =>
            MatEra(era) && berries && calMonth == SackMonth && hour >= SackHour - 1.5f && hour < SackHour;

        // ================================================================== B17.d rabbit snares
        /// <summary>B17.d: one check in three finds a rabbit (2 in 3 empty).</summary>
        public const float CatchChance = 1f / 3f;
        /// <summary>B17.d [est]: the snare is set at dusk and checked the next morning (view hours).</summary>
        public const float SetFrom = 17f, SetTo = 18.4f, CheckFrom = 6.6f, CheckTo = 8.6f;

        /// <summary>B17.d: a snare is set only where the Keeper has placed rabbits (#419) and some are left.</summary>
        public static bool CanSet(SimCore sim) => sim != null && sim.EcologyOn && sim.LifeIsPlaced(LifeSpecies.Rabbits) && sim.EcoRabbitCount > 0;

        /// <summary>B17.d: whether the loop set on view day <paramref name="setDay"/> holds a rabbit the next morning (seeded: 1 in 3), before
        /// the floor.</summary>
        public static bool Roll(int seed, long setDay) => PlayGroups.U01(seed, setDay, 4301) < CatchChance;

        /// <summary>B17.d: the check of the loop set on <paramref name="setDay"/>, settled in the sim. A catch counts as a hunt's: it goes
        /// through <see cref="SimCore.HuntCatch"/>, so it respects the rabbits' floor (<see cref="SimCore.HuntFloor"/>) and the spring rule,
        /// lowers the count by one and leaves a hide. <paramref name="force"/> (the cheat) sets the roll; the floor still holds. True: a rabbit.</summary>
        public static bool Check(SimCore sim, long setDay, bool? force = null)
        {
            if (sim == null || !sim.EcologyOn) return false;
            bool roll = force ?? Roll(sim.State.seed, setDay);
            return roll && sim.HuntCatch();
        }
    }
}
