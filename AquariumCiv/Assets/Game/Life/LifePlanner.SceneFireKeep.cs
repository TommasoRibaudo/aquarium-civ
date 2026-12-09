// polish-p9 Pass 5 (#441): while the white wolf plays, everyone keeps off the fire: the cast past the watchers' walk ring, everyone else
// out of a wider ring, whatever use or walk put them there (the tavern's seats by a village fire, a kid's game round it, the kindling,
// a walk into the fire place). Pure (System and the Life/Sim types).
using System;
using AquariumCiv.Sim;

namespace AquariumCiv.Life
{
    public sealed partial class LifePlanner
    {
        /// <summary>polish-p9 Pass 5 (#441): while the white wolf plays nobody outside it comes nearer the fire's middle than this (live Pass 4:
        /// tavern drinkers, a kid at play, a kindling chopper and walkers into the fire place 0.27-0.44 u from it, every frame).</summary>
        public const float WhiteWolfBystanderKeep = 0.45f;
        /// <summary>polish-p9 Pass 5 (#441): nor anyone in it, on any walk leg (Pass 4: 0.33 u on the way to the rows; the spots are 0.42 off).</summary>
        public const float WhiteWolfCastKeep = 0.39f;
        /// <summary>The rings open out from the fire's own keep (<see cref="CrowdAvoid.FireKeep"/>) over this many real seconds from the
        /// scene's start, so whoever stood close walks out (about a walk's pace), never jumps.</summary>
        public const float SceneKeepRamp = 0.6f;

        /// <summary>polish-p9 Pass 5 (#441): how far from the scene's fire <paramref name="who"/> keeps at <paramref name="t"/> (0: no such
        /// scene playing, or one on a church square). <paramref name="fx"/>, <paramref name="fz"/>: the fire's middle.</summary>
        public float SceneFireKeep(PersonRef who, ViewTime t, out float fx, out float fz)
        {
            fx = fz = 0f;
            if (heldScenes.Count == 0) return 0f;
            for (int i = heldScenes.Count - 1; i >= 0; i--)
            {
                var sc = heldScenes[i];
                if (sc.kind != MomentKind.WhiteWolf || sc.plan == null || sc.plan.geo.onSquare) continue;
                if (t.day != sc.day || t.hour < sc.start || t.hour >= sc.end || !HeldMomentPlaying(sc, t)) continue;
                bool cast = sc.plan.Member(who.Key) != null && !sc.released.Contains(who.Key);
                float s = LifeClock.RealSecondsBetween(sc.start, t.hour);
                fx = sc.plan.geo.fireX; fz = sc.plan.geo.fireZ;
                return RampKeep(cast ? WhiteWolfCastKeep : WhiteWolfBystanderKeep, s);
            }
            return 0f;
        }

        /// <summary>The ring <paramref name="r"/> as it opens out from the fire's keep over <see cref="SceneKeepRamp"/> seconds.</summary>
        public static float RampKeep(float r, float secs)
            => CrowdAvoid.FireKeep + (r - CrowdAvoid.FireKeep) * Math.Max(0f, Math.Min(1f, secs / SceneKeepRamp));

        /// <summary>The point (x, z) moved out to <paramref name="r"/> from (fx, fz) when inside it (straight out from the middle).</summary>
        public static void PushOut(ref float x, ref float z, float fx, float fz, float r)
        {
            float dx = x - fx, dz = z - fz, d = (float)Math.Sqrt(dx * dx + dz * dz);
            if (r <= 0f || d >= r) return;
            if (d < 1e-4f) { dx = 0f; dz = -1f; d = 1f; }
            x = fx + dx / d * r; z = fz + dz / d * r;
        }
    }
}
