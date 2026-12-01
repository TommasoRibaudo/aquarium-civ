using System;
using AquariumCiv.Sim;

namespace AquariumCiv.Life
{
    /// <summary>
    /// #429: how often the pond's fish bite, as the line and the spear play it (animation-specs B8, B16.b). Pure, hashed per fisher, never the
    /// sim's stream. The sim says how readily the fish bite now (<see cref="SimCore.FishBiteRate"/>: 1 with the pond full, down to 0.15 one fish
    /// above the floor, 0 at the floor or while the take pauses); a fisher's view latches it at the start of their block, so a bite never
    /// comes or goes while it plays.
    /// <list type="bullet">
    /// <item><b>The line</b> (<c>View/Beats/FishBeats.cs</c>): every group of 2-4 tugs ends in a bite tug; at a rate under 1 only some groups
    /// bite (<see cref="Bites"/>), the others stay plain tugs, so the bites come about 1/rate times further apart. At 0 nothing bites: the
    /// fisher sits and waits.</item>
    /// <item><b>The spear</b> (<c>View/Beats/SpearBeats.cs</c>): every strike is made; one in three hits at a full pond, fewer near the floor,
    /// none at it (<see cref="SpearHits"/>).</item>
    /// </list>
    /// A bite's or a hit's fish is taken from the stock when it lands (<see cref="SimCore.FishCatch"/>), which never goes below the floor.
    /// </summary>
    public static class FishBites
    {
        /// <summary>At a full pond one strike in three hits (B16.b).</summary>
        public const float SpearHitShare = 1f / 3f;
        /// <summary>The most tug groups a schedule looks through for a bite (a rate of 0.15 needs about 7 a bite).</summary>
        public const int MaxGroups = 400;

        static float U01(int key, int k, int salt) => (LifePlanner.Mix(key, k, 0, salt) >> 8) * (1f / 16777216f);

        /// <summary>Does tug group <paramref name="group"/> of this fisher end in a bite at <paramref name="rate"/>? Always at 1, never at 0;
        /// a group that bites at a rate bites at every higher rate.</summary>
        public static bool Bites(int key, int group, float rate) => rate >= 1f || rate > 0f && U01(key, group, 4291) < rate;

        /// <summary>Does strike <paramref name="k"/> of this spearer hit at <paramref name="rate"/>? One in three at 1, none at 0.</summary>
        public static bool SpearHits(int key, int k, float rate) => rate > 0f && U01(key, k, 4292) < SpearHitShare * Math.Min(1f, rate);

        /// <summary>The rate a fisher's block starts with: the sim's, or 1 with no sim (the old pond).</summary>
        public static float Rate(SimCore sim) => sim == null ? 1f : Math.Max(0f, Math.Min(1f, sim.FishBiteRate));
    }
}
