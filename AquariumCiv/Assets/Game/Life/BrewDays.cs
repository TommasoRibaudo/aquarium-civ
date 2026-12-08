// B86.c (docs/design/animation-specs.md; owner 2026-12-04, Q4 ★): brew day, once a season per village tavern. A view day is a sim month, so
// a season is three view days (~15 real minutes); brew day is the season's second day [est]. Nothing is saved: the day says it, so a
// returning Keeper sees a green or a brown bush whether or not the hanging was watched. Pure (Tools/SimTests compiles it).
namespace AquariumCiv.Life
{
    public static class BrewDays
    {
        /// <summary>[est] On brew day the tavern's evening share (LifePlanner.StyleOf) goes from 0.22 to this: the bench fills, the door fan is busy.</summary>
        public const float BrewDayTavernShare = 0.35f;
        /// <summary>The ordinary evening share of grown-ups who go to the tavern.</summary>
        public const float TavernShare = 0.22f;
        /// <summary>[est] View days for the bush to brown from fresh green to the season's end.</summary>
        public const float BrownDays = 3f;

        /// <summary>The day's place in its season: 0, 1 or 2 (winter is months 11, 0, 1; spring 2–4; summer 5–7; autumn 8–10).</summary>
        public static int InSeason(long day) => (AquariumCiv.Sim.SeasonCalendar.OfMonth(day) + 1) % 3;

        /// <summary>Is <paramref name="day"/> a brew day (the season's second day)?</summary>
        public static bool IsBrewDay(long day) => InSeason(day) == 1;

        /// <summary>The last brew day on or before <paramref name="day"/>.</summary>
        public static long LastOnOrBefore(long day)
        {
            for (long d = day; d > day - 4; d--) if (IsBrewDay(d)) return d;
            return day - 3;
        }

        /// <summary>The bush's brown (0 fresh green, 1 the season's end) at <paramref name="hour"/> of <paramref name="day"/>, the fresh bush hung on
        /// <paramref name="brewDay"/> at <paramref name="hungAt"/> h (before that it is the last season's).</summary>
        public static float Brown(long day, float hour, long brewDay, float hungAt)
        {
            float days = (day - brewDay) + (hour - hungAt) / 24f;
            if (days < 0f) days += 3f; // before the hanging: the last season's bush
            return days <= 0f ? 0f : days >= BrownDays ? 1f : days / BrownDays;
        }
    }
}
