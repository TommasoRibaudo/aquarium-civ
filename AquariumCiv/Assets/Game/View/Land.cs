using System;
using AquariumCiv.Sim.Settle;
using UnityEngine;

namespace AquariumCiv.View
{
    /// <summary>
    /// The box's land: its size, the ground's height function and the pond. The default is exactly the style kit's
    /// terrain (StyleBox.Height: hills at the back and left, a pond front right, a flat founding spot); the Growth Lab's
    /// presets (mirrored, pond at the back) are the same function with other parameters. Pure maths, no scene state.
    /// </summary>
    [Serializable]
    public class Land
    {
        // Box interior half-size, the ground's base height, the glass top and the pond's water level.
        public const float HX = Sim.Settle.Terrain.HX, HZ = Sim.Settle.Terrain.HZ, G = 1f, GlassTop = 2.95f, WaterY = G - 0.08f;
        /// <summary>The land's z run (#658): front glass, back glass, centre. The box is 6 x 6 but NOT centred on z = 0.</summary>
        public const float ZMin = Sim.Settle.Terrain.ZMin, ZMax = Sim.Settle.Terrain.ZMax, CZ = Sim.Settle.Terrain.CZ;

        /// <summary>The sim's terrain preset this land is drawn from (<see cref="AquariumCiv.Sim.Settle.TerrainSpec.Preset"/>).</summary>
        public int preset;
        public bool mirror;
        public float noiseOffset;
        public Vector2 pond = new(1.75f, -1.15f);
        public Vector2 centre = new(-0.35f, -0.25f);

        public static Land StyleKit() => new();
        public static Land Mirrored() => SimLayout.LandFor(1);
        public static Land BackPond() => SimLayout.LandFor(2);

        [NonSerialized] TerrainSpec spec;
        [NonSerialized] LandColors colors;
        /// <summary>The sim's description of this land: one function draws it and places on it, for every setting (#115).</summary>
        public TerrainSpec Spec => spec ??= TerrainSpec.Preset(preset);
        /// <summary>This land's natural colours (#115).</summary>
        public LandColors Colors => colors ??= LandColors.ForPreset(preset);

        /// <summary>Tester 2026-12-07 (owner "ok"): ground levelled under the plaza's stalls (BoxLayout.groundPads, set by SimLayoutSource);
        /// null: the land as the terrain function has it.</summary>
        [NonSerialized] public GroundPad[] pads;

        public float Height(float x, float z) => pads == null ? Sim.Settle.Terrain.Height(Spec, x, z) : Sim.Settle.Terrain.OnPads(pads, x, z, Sim.Settle.Terrain.Height(Spec, x, z));

        public Vector3 OnGround(float x, float z) => new(x, Height(x, z), z);
        public Vector3 OnGround(Vector2 p) => OnGround(p.x, p.y);

        /// <summary>#658: the glass test and clamp along z. The land runs ZMin..ZMax, not -HZ..HZ.</summary>
        public static bool InZ(float z, float margin = 0f) => Sim.Settle.Terrain.InZ(z, margin);
        /// <summary>How far z is from the nearer of the front and back glass.</summary>
        public static float GlassGapZ(float z) => Mathf.Min(z - ZMin, ZMax - z);
        public static float ClampZ(float z, float margin = 0f) => Sim.Settle.Terrain.ClampZ(z, margin);

        public bool Inside(Vector2 p, float margin) => Mathf.Abs(p.x) <= HX - margin && Sim.Settle.Terrain.InZ(p.y, margin);

        public bool IsWater(float x, float z) => Height(x, z) < WaterY;

        /// <summary>
        /// The pond's shoreline: for each of <paramref name="segments"/> directions from the pond centre, the first point
        /// where the ground rises above the water (found by marching out, then bisecting). The water mesh and the sand
        /// rim follow this smooth curve, so the rim no longer shows the terrain grid's facets (spike polish note).
        /// </summary>
        public Vector2[] Shoreline(int segments = 64)
        {
            var pts = new Vector2[segments];
            var t = Spec; // past the dip's stretched radius (a stream runs long one way) the ground can't be water
            for (int i = 0; i < segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float lo = 0f, hi = 0f;
                for (float r = 0.02f; r < 2.5f; r += 0.02f)
                {
                    var p = pond + dir * r;
                    if (!Inside(p, 0.02f) || t.PondDist(p.x, p.y) >= t.pondR1 || Height(p.x, p.y) >= WaterY) { hi = r; break; }
                    lo = r;
                    hi = r;
                }
                for (int k = 0; k < 12; k++)
                {
                    float m = (lo + hi) * 0.5f;
                    var p = pond + dir * m;
                    if (Inside(p, 0.02f) && Height(p.x, p.y) < WaterY) lo = m; else hi = m;
                }
                pts[i] = pond + dir * hi;
            }
            return pts;
        }

        // ---------------- noise ----------------
        public static float Hash(int x, int z)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + z * 668265263);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777216f;
            }
        }

        public static float Hash3(int a, int b, int c) => Hash(a * 92821 + c * 31, b * 68917 - c * 17);

        public static float Noise(float x, float z)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float xf = x - xi, zf = z - zi;
            float u = xf * xf * (3 - 2 * xf), v = zf * zf * (3 - 2 * zf);
            float a = Hash(xi, zi), b = Hash(xi + 1, zi), c = Hash(xi, zi + 1), d = Hash(xi + 1, zi + 1);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        public static float Fbm(float x, float z) => Noise(x, z) * 0.57f + Noise(x * 2.03f + 17f, z * 2.03f) * 0.29f + Noise(x * 4.1f, z * 4.1f + 31f) * 0.14f;

        public static float Smooth(float a, float b, float x)
        {
            float t = Mathf.Clamp01((x - a) / (b - a));
            return t * t * (3f - 2f * t);
        }
    }
}
