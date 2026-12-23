using System;
using AquariumCiv.Sim;

namespace AquariumCiv.Life
{
    /// <summary>#1101 (docs/design/animation-specs.md B98.2): the soup is always in one of these.</summary>
    public enum SoupPhase : byte
    {
        /// <summary>The pot lies upside down by the stash, the bowls stacked beside it.</summary>
        Away,
        /// <summary>Over a low fire: water, then food goes in.</summary>
        Filling,
        /// <summary>Over the flames, full and bubbling.</summary>
        Cooking,
        /// <summary>Over the flames; it goes down as the bowls go out.</summary>
        Serving,
        /// <summary>Over the embers, what is left, a thin wisp of steam.</summary>
        KeptWarm,
    }

    /// <summary>The one answer to "what is the soup doing now" (<see cref="Soup.At"/>).</summary>
    public readonly struct SoupNow
    {
        public readonly SoupPhase phase;
        /// <summary>How full the pot is, 0 to 1.</summary>
        public readonly float level;
        /// <summary>The spit has the fire: the kept pot stands on the stones beside it.</summary>
        public readonly bool beside;

        public SoupNow(SoupPhase phase, float level, bool beside = false) { this.phase = phase; this.level = level; this.beside = beside; }

        public bool Away => phase == SoupPhase.Away;
        /// <summary>It hangs over the fire.</summary>
        public bool OverFire => !Away && !beside;
        /// <summary>It bubbles and steams.</summary>
        public bool Boiling => OverFire && (phase == SoupPhase.Cooking || phase == SoupPhase.Serving);
        /// <summary>The fire under it is let down to embers.</summary>
        public bool Embers => OverFire && phase == SoupPhase.KeptWarm;
        public override string ToString() => $"{phase} {level:0.00}{(beside ? " beside" : "")}";
    }

    /// <summary>
    /// #1101 (B98): the soup's one set of rules, pure. The pot's look, the steam, the cook, the bowls, the kids and the village stand all read
    /// <see cref="At"/>; nobody works the soup's state out for themselves. While somebody watches, the view lets it change only in a person's hands
    /// and shows this answer at once after a jump. Hours and levels are [est].
    /// </summary>
    public static class Soup
    {
        /// <summary>The pot is hung up (or topped up); it cooks; the bowls go out; supper is over.</summary>
        public const float FillFrom = 15f, CookFrom = 16f, ServeFrom = 18.4f, ServeUntil = 19.3f;
        /// <summary>A kept pot after supper, and the next afternoon before it is topped up: never empty.</summary>
        public const float LeftAfterSupper = 0.6f, LeftNextDay = 0.4f;

        /// <param name="kept">The Keeper's supper pick is the stew kept going (<see cref="SimCore.SoupKept"/>).</param>
        /// <param name="fire">A fire burns.</param>
        /// <param name="spit">Meat turns on the spit this evening.</param>
        public static SoupNow At(bool kept, bool fire, bool spit, float hour)
        {
            if (!fire) return new SoupNow(SoupPhase.Away, 0f);
            hour = Clamp(hour, 0f, 24f);
            if (!kept)
            {
                if (spit || hour < FillFrom || hour >= ServeUntil) return new SoupNow(SoupPhase.Away, 0f);
                if (hour < CookFrom) return new SoupNow(SoupPhase.Filling, Ramp(hour, FillFrom, CookFrom, 0f, 1f));
                if (hour < ServeFrom) return new SoupNow(SoupPhase.Cooking, 1f);
                return new SoupNow(SoupPhase.Serving, Ramp(hour, ServeFrom, ServeUntil, 1f, 0f));
            }
            if (spit && hour >= FillFrom) return new SoupNow(SoupPhase.KeptWarm, LeftNextDay, true);
            if (hour < FillFrom) return new SoupNow(SoupPhase.KeptWarm, Ramp(hour + 24f, ServeUntil, FillFrom + 24f, LeftAfterSupper, LeftNextDay));
            if (hour < CookFrom) return new SoupNow(SoupPhase.Filling, Ramp(hour, FillFrom, CookFrom, LeftNextDay, 1f));
            if (hour < ServeFrom) return new SoupNow(SoupPhase.Cooking, 1f);
            if (hour < ServeUntil) return new SoupNow(SoupPhase.Serving, Ramp(hour, ServeFrom, ServeUntil, 1f, LeftAfterSupper));
            return new SoupNow(SoupPhase.KeptWarm, Ramp(hour, ServeUntil, FillFrom + 24f, LeftAfterSupper, LeftNextDay));
        }

        /// <summary>The box's soup on this view day.</summary>
        public static SoupNow For(SimCore sim, long day, float hour, bool fire, bool spit) => At(sim != null && sim.SoupKept(day), fire, spit, hour);

        static float Clamp(float v, float a, float b) => Math.Max(a, Math.Min(b, v));
        static float Ramp(float h, float h0, float h1, float a, float b) => a + (b - a) * Clamp((h - h0) / (h1 - h0), 0f, 1f);
    }
}
