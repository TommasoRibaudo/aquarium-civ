using System;

namespace AquariumCiv.Lighting
{
    /// <summary>
    /// #963 (feedback#132: the spray landed right under the finger, so all you saw was a burst at one point): the mister's spray
    /// leaves the nozzle where the finger touches, up the finger's ray toward the camera, and falls straight down onto the land or
    /// water below it, so on screen the drops fall from the finger down to where they land. Pure floats so it runs outside Unity
    /// (EditMode and Tools/SimTests). Heights and distances are in box units.
    /// </summary>
    public static class MistFall
    {
        /// <summary>The fall spans about this share of the screen height, whatever the zoom: clear of the fingertip. [est]</summary>
        public const float ScreenShare = 0.09f;
        /// <summary>The nozzle's height over the land, at least and at most (box units). The most stays under the glass rim
        /// (Land.GlassTop - Land.G = 1.95); the least is the old nozzle's 0.5 less a little, close in. [est]</summary>
        public const float MinHeight = 0.4f, MaxHeight = 1.6f;
        /// <summary>The old nozzle height (EcoMistView.NozzleHeight) the droplets' speeds and streaks were tuned for.</summary>
        public const float BaseHeight = 0.5f;

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>The nozzle height whose fall spans <paramref name="share"/> of the screen height: a drop of height h at distance
        /// <paramref name="distance"/> from the camera, seen along a ray that points down by <paramref name="rayDown"/> (minus the ray
        /// direction's y, 0..1), spans h cos(p) / (2 d tan(fov / 2)) of the screen. Clamped to <see cref="MinHeight"/>..<see cref="MaxHeight"/>.</summary>
        public static float HeightFor(float distance, float fovDeg, float rayDown, float share = ScreenShare)
        {
            float cosP = (float)Math.Sqrt(Math.Max(0f, 1f - rayDown * rayDown));
            if (cosP < 0.05f) return MaxHeight; // looking straight down: a fall shows no length, take the most
            float h = share * 2f * distance * (float)Math.Tan(fovDeg * 0.5f * Math.PI / 180.0) / cosP;
            return Clamp(h, MinHeight, MaxHeight);
        }

        /// <summary>The share of the screen height a fall of <paramref name="height"/> spans (the inverse of <see cref="HeightFor"/>, unclamped).</summary>
        public static float ShareOf(float height, float distance, float fovDeg, float rayDown)
        {
            float cosP = (float)Math.Sqrt(Math.Max(0f, 1f - rayDown * rayDown));
            float span = 2f * distance * (float)Math.Tan(fovDeg * 0.5f * Math.PI / 180.0);
            return span > 1e-6f ? height * cosP / span : 0f;
        }

        /// <summary>How far back up the finger's ray (toward the camera) the nozzle sits, so it is <paramref name="height"/> over the
        /// hit: <c>height / rayDown</c> on flat land, cut short so the point below it stays on the land (x in xMin..xMax, z in
        /// zMin..zMax). (hx, hz) is the ray's hit on the land, (dx, dz) the ray direction's x and z (pointing away from the camera).</summary>
        public static float BackAlongRay(float hx, float hz, float dx, float dz, float rayDown, float height,
                                         float xMin, float xMax, float zMin, float zMax)
        {
            if (rayDown < 0.02f || height <= 0f) return 0f;
            float s = height / rayDown;
            // the point below the nozzle is (hx - dx s, hz - dz s)
            s = Limit(hx, -dx, s, xMin, xMax);
            s = Limit(hz, -dz, s, zMin, zMax);
            return s > 0f ? s : 0f;
        }

        static float Limit(float p0, float v, float s, float lo, float hi)
        {
            if (v > 1e-6f) return Math.Min(s, (hi - p0) / v);
            if (v < -1e-6f) return Math.Min(s, (lo - p0) / v);
            return s;
        }

        /// <summary>Seconds a drop leaving down at <paramref name="speed"/> takes to fall <paramref name="height"/> under
        /// <paramref name="gravity"/> (h = v t + g t^2 / 2).</summary>
        public static float FallSeconds(float height, float speed, float gravity)
        {
            if (height <= 0f) return 0f;
            if (gravity < 1e-5f) return speed > 1e-5f ? height / speed : float.PositiveInfinity;
            return (float)((-speed + Math.Sqrt(speed * speed + 2.0 * gravity * height)) / gravity);
        }

        /// <summary>How much faster the drops leave a higher nozzle than the old half-unit one: with the square root of the height, so
        /// a longer fall also lasts a little longer (from the most height about 1.8x the old third of a second) and the eye can follow it. [est]</summary>
        public static float SpeedScale(float height) => height <= BaseHeight ? 1f : (float)Math.Sqrt(height / BaseHeight);
    }
}
