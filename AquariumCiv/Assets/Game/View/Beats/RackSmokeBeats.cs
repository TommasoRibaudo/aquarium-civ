// #429 B16.c The smoking rack (animation-specs B16.c). Pure: Mathf, Vector3 and DollPose only, so Tools/AnimBench compiles it.
// The view side (the small smoky fire under the rack, the puffs) is View/FishRackView.cs and View/FishRackPieces.cs.
using AquariumCiv.Life;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// The camp's fish rack smokes: grey <c>Steam</c> puffs drift up from the small fire under it every <see cref="PuffEvery"/> s while fish hang
    /// on it. The hanger's beat (<c>ActivityKind.HangFish</c>, <c>LifePlanner.HangBlockSeconds</c>): the day's fish go up one at a time (a reach
    /// to the bar, arm x 150, 0.6 s each; the fish Pops on, <see cref="FishRackSpot.HangFraction"/>), then a hand fans the smoke under the rack
    /// (arm z 80 to 40 and back at 2 Hz, 2 s), bent over the low fire.
    /// </summary>
    public static class RackSmokeBeats
    {
        /// <summary>One grey puff every this many seconds (spec 0.8 s), and its size.</summary>
        public const float PuffEvery = 0.8f, PuffScale = 0.8f;
        /// <summary>A reach to the bar: seconds, and the arm from the basket (low) to the bar (spec: arm x 150).</summary>
        public const float ReachSeconds = 0.6f, ReachLow = 70f, ReachHigh = 150f;
        /// <summary>The fan: 2 Hz, the right arm out 40 to 80 degrees.</summary>
        public const float FanHz = 2f, FanIn = 40f, FanOut = 80f;

        /// <summary>The puffs due in (from, to] of a clock: one every <see cref="PuffEvery"/> s.</summary>
        public static int PuffsBetween(float from, float to)
            => to <= from ? 0 : Mathf.FloorToInt(to / PuffEvery) - Mathf.FloorToInt(from / PuffEvery);

        /// <summary>Is the hanger fanning <paramref name="since"/> seconds into the hang beat (after the hanging)?</summary>
        public static bool Fanning(float since) => since >= FishRackSpot.HangSeconds;

        /// <summary>The hang beat laid over the pose, <paramref name="since"/> seconds in: reaches to the bar, one every 0.6 s, the basket held low in the
        /// left hand; then the fan, bent over the fire.</summary>
        public static void HangAndFan(ref DollPose p, float since)
        {
            if (!Fanning(since))
            {
                float u = Mathf.Repeat(Mathf.Max(0f, since), ReachSeconds) / ReachSeconds;
                float up = Mathf.Sin(u * Mathf.PI); // up to the bar and back down for the next fish
                p.armR = new Vector3(Mathf.Lerp(ReachLow, ReachHigh, up), 0f, 10f);
                p.armL = new Vector3(40f, 0f, -14f);
                p.lean = Mathf.Lerp(2f, -6f, up);
                p.offset = new Vector3(0f, up * 0.006f, 0f); // up on the toes at the top
                return;
            }
            float f = since - FishRackSpot.HangSeconds;
            float w = 0.5f + 0.5f * Mathf.Sin(f * FanHz * Mathf.PI * 2f);
            float ease = Mathf.Clamp01(f / 0.25f); // from the last reach into the fan
            p.armR = Vector3.Lerp(new Vector3(ReachLow, 0f, 10f), new Vector3(55f, 0f, Mathf.Lerp(FanIn, FanOut, w)), ease);
            p.armL = new Vector3(25f, 0f, -16f);
            p.lean = Mathf.Lerp(0f, 18f, ease); // bent over the low fire
            p.offset = Vector3.zero;
            p.roll = (w - 0.5f) * 3f * ease;
        }
    }
}
