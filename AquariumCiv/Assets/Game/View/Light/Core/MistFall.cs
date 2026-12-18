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
        /// <summary>#1050 (owner, 2026-12-18): the fall spans this share of the screen height at the nearest zoom (detail: the fall shows)
        /// and at the farthest (the water lands about under the finger, so the whole box can be aimed at). Was 9% at every zoom.</summary>
        public const float NearShare = 0.06f, FarShare = 0.015f;
        /// <summary>The share at the full box view (zoom 1), for the tests that keep the old call.</summary>
        public static float ScreenShare => ShareForZoom(1f);
        /// <summary>The nozzle's height over the land, at least and at most (box units). The most stays under the glass rim
        /// (Land.GlassTop - Land.G = 1.95); the least only keeps a drop's fall from being nothing (#1050: was 0.4, which held the
        /// far fall well above the owner's 1-2%). [est]</summary>
        public const float MinHeight = 0.05f, MaxHeight = 1.6f;
        /// <summary>The camera's zoom range (CameraReach.MinZoom..MaxZoom, copied: this file builds outside Unity): 1 = the whole box.</summary>
        public const float ZoomNear = 0.2f, ZoomFar = 1.3f;

        /// <summary>0 at the nearest zoom, 1 at the farthest.</summary>
        public static float Far01(float zoom) => Clamp((zoom - ZoomNear) / (ZoomFar - ZoomNear), 0f, 1f);

        /// <summary>#1050: the fall's share of the screen height at this camera zoom: <see cref="NearShare"/> close in, easing down to
        /// <see cref="FarShare"/> as the camera pulls back (straight in the zoom, which goes with the camera's distance).</summary>
        public static float ShareForZoom(float zoom) => NearShare + (FarShare - NearShare) * Far01(zoom);

        /// <summary>#1050: how much wider the mist reaches at this zoom than close in: 1 at the nearest, <see cref="FarReach"/> at the
        /// farthest, so zoomed out a few sweeps water the box. [est]</summary>
        public static float ReachForZoom(float zoom) => 1f + (FarReach - 1f) * Far01(zoom);
        public const float FarReach = 1.8f;
        /// <summary>The old nozzle height (EcoMistView.NozzleHeight) the droplets' speeds and streaks were tuned for.</summary>
        public const float BaseHeight = 0.5f;

        static float Clamp(float v, float lo, float hi) => v < lo ? lo : v > hi ? hi : v;

        /// <summary>The nozzle height whose fall spans <paramref name="share"/> of the screen height: a drop of height h at distance
        /// <paramref name="distance"/> from the camera, seen along a ray that points down by <paramref name="rayDown"/> (minus the ray
        /// direction's y, 0..1), spans h cos(p) / (2 d tan(fov / 2)) of the screen. Clamped to <see cref="MinHeight"/>..<see cref="MaxHeight"/>.</summary>
        public static float HeightFor(float distance, float fovDeg, float rayDown, float share = -1f)
        {
            if (share < 0f) share = ScreenShare;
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
