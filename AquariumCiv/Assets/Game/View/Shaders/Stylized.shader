// The box's master material (ported from the style-kit spike, docs/design/spikes/style-kit.md; research 07 §4.1).
// One shader for every solid thing in the box.
// Albedo = vertex colour (the palette lives in the meshes), vertex alpha = baked AO, UV0.x = wind sway, UV0.y = emission,
// UV1 = (lamp flag, lamp phase) (1000 + x, y: a paved face's stone grid, #861): lamps (windows, lanterns) light with the global _AC_LampLevel (0 = day, 1 = night,
// set by NightLamps), each at its own moment in the dusk, flickering as it comes on and, rarely, once it is on.
// #896: a lamp face with emission below 0 (MeshBuilder.DayDark) is a window dark by day: its vertex colour is the day look (dark glass,
// a shutter hole), unlit by any glow, and at night it lights with the window glow (WindowLitColour) instead of its own colour.
// Lighting: wrapped diffuse into a soft two-band ramp, shadows tinted cool instead of black, ambient from SH, a height
// gradient (cooler low, warmer high) to fake bounce light, and a faint rim. No textures, no specular: cheap on phones.
Shader "AquariumCiv/View/Stylized"
{
    Properties
    {
        _ShadowTint ("Shadow tint", Color) = (0.55, 0.6, 0.78, 1)
        _Wrap ("Light wrap", Range(0, 1)) = 0.45
        _BandAt ("Band position", Range(0, 1)) = 0.42
        _BandSoft ("Band softness", Range(0.01, 0.5)) = 0.16
        _Ambient ("Ambient strength", Range(0, 2)) = 0.75
        _AO ("AO strength", Range(0, 1)) = 0.9
        _LowTint ("Low tint", Color) = (0.9, 0.93, 1.02, 1)
        _HighTint ("High tint", Color) = (1.05, 1.0, 0.94, 1)
        _GroundY ("Gradient start (world y)", Float) = 0.6
        _HeightRange ("Gradient height", Float) = 1.6
        _Rim ("Rim", Range(0, 1)) = 0.18
        _Emission ("Emission boost", Float) = 3
        _Wind ("Wind strength", Float) = 0.018
        _WindSpeed ("Wind speed", Float) = 1.4
        _LampBoost ("Lamp brightness at night", Float) = 2.2
        _SeasonSnow ("Snow settles on this material (the land: 1, indoors, no seasons: -1)", Float) = 0
        [HideInInspector] _SrcBlend ("Src blend", Float) = 1
        [HideInInspector] _DstBlend ("Dst blend", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ShadowTint;
            half _Wrap, _BandAt, _BandSoft, _Ambient, _AO;
            half4 _LowTint, _HighTint;
            float _GroundY, _HeightRange;
            half _Rim, _Emission;
            float _Wind, _WindSpeed;
            half _LampBoost;
            half _SeasonSnow;
        CBUFFER_END

        // Globals (not per material): the night level every lamp in the box follows; the day's extra ambient strength (added to
        // _Ambient, 0 by day and in edit mode); the lamps that light their neighbours, nearest the view first (xyz, w = how lit,
        // DayLightDriver), with _AC_LampParams = (1 / reach^2, strength, flicker held, pool size); how far each part of the box's
        // frame has faded (#162; the frame's vertices say which part in UV1.x = -1 - part).
        float _AC_LampLevel;
        float _AC_AmbientBoost;
        float4 _AC_LampPos[8];
        float4 _AC_LampParams;
        float _AC_FrameFade[8];

        // #357 hit answers: the shake centres of the bushes and trees baked into the land (HitFx fills them; _AC_ShakeCount is 0 when none,
        // and then the vertex shader skips all of it). A: x, z, age in s (< 0 waits), tan of the sway angle. B: Hz, tau s, reach u, base y.
        // C: direction x, z (away from whoever struck). Only vertices with a sway weight (leaves, grass) move.
        float _AC_ShakeCount;
        float4 _AC_ShakeA[16];
        float4 _AC_ShakeB[16];
        float4 _AC_ShakeC[16];

        // The hunt's safety net (GrassHide): up to 4 hunters (xyz = their feet, w = how much, 0..1); _AC_HideDir = (x, z unit vector toward the
        // camera, radius u). Tall grass and reeds (sway weight >= 1.5: the marker is 1 + the real weight) on the camera side of a hunter and
        // within the radius flatten to the ground, so a clump never stands between the camera and the hunter. _AC_HideCount 0 = off.
        float _AC_HideCount;
        float4 _AC_FireSoup; // #1101 (MealDirector.Soup): x the camp's fire let down to embers, y a pot hangs over it
        float4 _AC_HidePos[4];
        float4 _AC_HideDir[4];

        // #576 seasons: _AC_Season = (spring, summer, autumn, winter) weights summing to 1 (SeasonLook; all 0 = no season, neutral) and
        // _AC_Snow 0..1. Both written a few times a minute, not per object. The vertex shader recolours what is green (grass, leaves, moss)
        // by season, and lays snow on the up-facing land (materials with _SeasonSnow 1: the ground and what is built into it); people,
        // dolls and props keep their colours. Green people's clothes are safe: outside the land only vertices that sway (foliage) change.
        float4 _AC_Season;
        float _AC_Snow;

        float Hash21(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }
        float VNoise(float2 q)
        {
            float2 i = floor(q), f = frac(q);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(Hash21(i), Hash21(i + float2(1, 0)), f.x), lerp(Hash21(i + float2(0, 1)), Hash21(i + float2(1, 1)), f.x), f.y);
        }

        half3 SeasonColour(half3 c, float3 p, float3 nWS, float sway, float2 lamp)
        {
            half tot = (half)(_AC_Season.x + _AC_Season.y + _AC_Season.z + _AC_Season.w);
            if (tot < 0.01 || _SeasonSnow < -0.5 || (lamp.x > 0.5 && lamp.x < 500.0)) return c; // no season set, an indoor thing (#1118: the Keeper's plant), or a lamp / flame / frame part (paving: 1000 up)
            half land = _SeasonSnow;
            half l = dot(c, half3(0.30, 0.59, 0.11));
            half foliage = (sway > 0.01 || land > 0.5) ? saturate((c.g / max(c.r, 0.02) - 0.9) * 3.0) * step(c.b * 1.15, c.g) : 0;
            half3 col = c;
            if (foliage > 0.001)
            {
                float h = Hash21(floor(p.xz * 7.0));                       // a patch of leaves turns together: gold here, red there
                half3 spring = c * half3(1.3, 1.32, 0.62); // fresh, lighter, yellower
                half3 gold = l * half3(2.0, 1.3, 0.28);
                half3 red = l * half3(2.1, 0.55, 0.22);
                half3 autumn = lerp(gold, red, smoothstep(0.4, 0.9, h)) * 1.12;
                if (sway < 0.01) autumn = l * half3(1.75, 1.35, 0.6);     // the ground's grass dries to straw
                half3 winter = lerp(c, half3(l, l, l) * half3(1.0, 1.04, 1.1) * 1.45 + 0.05, 0.85);
                half3 tinted = (spring * _AC_Season.x + c * half3(0.8, 0.95, 0.78) * _AC_Season.y + autumn * _AC_Season.z + winter * _AC_Season.w) / tot;
                col = lerp(c, tinted, foliage);
            }
            if (land > 0.5 && _AC_Snow > 0.001)
            {
                // a light dusting, not a blanket (#576 round 2): only flat natural ground (steep roofs, grey stones and white canvas
                // stay as they are), in soft patches that grow with the snow and leave the meadow showing through
                half up = smoothstep(0.82, 0.96, nWS.y);
                half mx = max(c.r, max(c.g, c.b));
                half sat = (mx - min(c.r, min(c.g, c.b))) / (mx + 1e-3);
                half natural = smoothstep(0.22, 0.38, sat) * (1.0 - smoothstep(0.7, 0.9, sat));
                half h = VNoise(p.xz * 2.0) * 0.65 + VNoise(p.xz * 5.0) * 0.35; // soft drifts, bilinear value noise
                half t = 1.0 - _AC_Snow * 0.5;
                half earth = saturate((c.r - c.g) / max(c.r, 0.02) * 6.0);
                half amt = smoothstep(t + 0.1 * earth, t + 0.22 + 0.1 * earth, h) * up * natural * (1.0 - 0.35 * earth);
                col = lerp(col, half3(0.7, 0.76, 0.86), amt * 0.75);
                // #861 dress 2 (owner 2026-12-02: "the earth paths stay olive-yellow against the white"): the grass goes near white in
                // winter through the foliage tint above, but bare earth is not foliage and took only the thin dusting, so every path,
                // trail and worn ring stayed yellow. The ground's own vertices (lamp.y = GroundFlag, BoxView.BuildChunk; never the
                // desert's sand: BoxView leaves the flag off there) lie under snow like the grass's, a little thinner where the earth
                // is darker (a path's walked middle is the darker dirt, its sides the lighter path colour): a trodden line
                if (abs(lamp.y - 7.0) < 0.5 && lamp.x < 0.5)
                {
                    half earthy = saturate((c.r - c.g) / max(c.r, 0.02) * 12.0 + 0.3) * step(0.001, c.r - c.g * 0.97);
                    half trod = saturate((0.66 - l) * 5.0);
                    half3 white = half3(l, l, l) * half3(1.0, 1.04, 1.1) * 1.45 + 0.05;
                    half cover = earthy * up * _AC_Snow * (0.92 - 0.32 * trod) * (0.88 + 0.12 * h);
                    col = lerp(col, white, cover);
                }
            }
            return col;
        }

        float3 HideNear(float3 p)
        {
            int n = (int)_AC_HideCount;
            [loop] for (int i = 0; i < n; i++)
            {
                float4 c = _AC_HidePos[i];
                float4 dr = _AC_HideDir[i];
                float2 d = p.xz - c.xz;
                float side = smoothstep(-0.06, 0.04, dot(d, dr.xy));
                float nearK = 1.0 - smoothstep(dr.z * 0.55, dr.z, length(d));
                p.y = c.y + (p.y - c.y) * (1.0 - 0.92 * c.w * side * nearK);
            }
            return p;
        }

        float Hash11(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

        // A light's slow breathing, 0.89..1: two sines a few seconds long (0.31 and 0.53 Hz), each lamp on its own phase. A fire
        // burns unevenly, but the walls, people and things round it bounce the light and smooth that out to a slow rise and fall.
        float Breath(float seed)
        {
            float t = _Time.y;
            return 1.0 - 0.07 * (0.5 + 0.5 * sin(6.2832 * 0.31 * t + seed * 6.2832)) - 0.04 * (0.5 + 0.5 * sin(6.2832 * 0.53 * t + seed * 17.0));
        }

        // How lit a lamp is (0..1). Each lamp has a threshold in the dusk set by its phase; it fades on smoothly as the dusk
        // crosses it, then breathes. No flicker (#214).
        // #896: Palette.WindowLit (#FFD98A) as the meshes carry it (vertex colours are not converted to linear): the night colour of a
        // window that is dark by day.
        static const half3 WindowLitColour = half3(1.0, 0.851, 0.541);

        half LampOn(float2 lamp)
        {
            if (lamp.x < 0.5 || lamp.x > 1.5) return 0; // 2 and up is a flame, not a lamp
            // Soft glow (the Keeper's tree): phase 2 + strength. No dusk threshold per lamp; it rises smoothly with the night level
            // and breathes slowly, and its strength is the share of the warm lit colour mixed in (small = barely there).
            if (lamp.y > 1.5) return (half)((lamp.y - 2.0) * smoothstep(0.15, 0.85, _AC_LampLevel) * (_AC_LampParams.z > 0.5 ? 1.0 : Breath(0.37)));
            float t0 = 0.12 + lamp.y * 0.6 - 0.08 * _AC_Season.w; // #889: in winter the windows light a little earlier in the evening
            float x = saturate((_AC_LampLevel - t0) / 0.14);
            if (_AC_LampParams.z > 0.5) return (half)x; // the clock runs fast (time-lapse): no breathing either
            return (half)(smoothstep(0.0, 1.0, x) * Breath(lamp.y));
        }

        // The lamps' light on what stands near them, per vertex: at most 8 loops of a few instructions, no URP additional light, no
        // new variant. The soft end of (1 - d^2 / reach^2)^2 needs no square root.
        half LampLight(float3 p, float3 n)
        {
            if (_AC_LampParams.y <= 0.0) return 0;
            half sum = 0;
            for (int i = 0; i < 8; i++)
            {
                float3 d = _AC_LampPos[i].xyz - p;
                float k = saturate(1.0 - dot(d, d) * _AC_LampParams.x);
                sum += (half)(k * k * _AC_LampPos[i].w * (0.65 + 0.35 * saturate(dot(n, d) * 2.0)));
            }
            return sum * (half)_AC_LampParams.y;
        }

        float3 Sway(float3 positionWS, float weight)
        {
            float t = _Time.y * _WindSpeed;
            float2 w = float2(sin(t + positionWS.x * 1.7 + positionWS.z * 0.9), cos(t * 0.83 + positionWS.z * 1.3 + positionWS.x * 0.4));
            positionWS.xz += w * _Wind * weight;
            return positionWS;
        }

        // A damped sway about the base, away from the stroke: a vertex height h above the base moves h * tan(angle) * wobble, fading with the
        // distance from the centre (exp(-(d/reach)^2)). Same maths as ShakeMath.SwayOffset.
        float3 Shake(float3 p, float weight)
        {
            if (weight < 0.01 || _AC_ShakeCount < 0.5) return p;
            int n = (int)_AC_ShakeCount;
            [loop] for (int i = 0; i < n; i++)
            {
                float4 a = _AC_ShakeA[i];
                if (a.z < 0.0) continue;
                float4 b = _AC_ShakeB[i];
                float2 d = p.xz - a.xy;
                float k = exp(-dot(d, d) / (b.z * b.z));
                float s = a.w * exp(-a.z / b.y) * sin(6.2832 * b.x * a.z);
                p.xz += _AC_ShakeC[i].xy * (s * max(p.y - b.w, 0.0) * k);
            }
            return p;
        }

        // Flame flicker (the fire pit): UV1.x = 2 + height weight (0 at the flame's foot, 1 at its tip), UV1.y = the fire's
        // phase. Stretch +-6 % and wobble sideways 0.004 u, both scaled by the weight; two slow sines at 0.37 and 0.61 Hz (periods of about 2 s and 3 s: a fire breathes, it doesn't jitter: #214).
        // The glow shader's halo and ground pool use the same n(), so they breathe with the flames.
        float FlameNoise(float phase)
        {
            float t = _Time.y;
            return 0.5 * (sin(6.2832 * 0.37 * t + phase * 6.2832) + sin(6.2832 * 0.61 * t + phase * 17.0));
        }

        float3 Displace(float3 positionWS, float swayWeight, float2 lamp)
        {
            if (lamp.x > 1.5 && lamp.x < 500.0) // a flame (1000 up: a paved face, MeshBuilder.TriPave)
            {
                float w = saturate(lamp.x - 2.0);
                float n = FlameNoise(lamp.y);
                float ph = lamp.y * 6.2832 + positionWS.x * 23.0 + positionWS.z * 17.0;
                float t = _Time.y;
                positionWS.y -= w * 0.2 * saturate(0.45 * _AC_FireSoup.y + 0.4 * _AC_FireSoup.x); // #1101: lower under the pot, a lick over the embers
                positionWS.y += w * 0.3 * 0.06 * n; // height weight x flame height x stretch
                positionWS.xz += 0.004 * w * float2(sin(t * 0.8 + ph), cos(t * 0.6 + ph * 1.3));
                return positionWS;
            }
            if (swayWeight > 1.5) // tall grass / reed marker
            {
                swayWeight -= 1.0;
                if (_AC_HideCount > 0.5) positionWS = HideNear(positionWS);
            }
            return Shake(Sway(positionWS, swayWeight), swayWeight);
        }

        // #861 tweak: paving's stones (MeshBuilder.TriPave): UV1 = (1000 + across, along) in stones; rows along, every other row offset
        // half a stone; a thin grout joint, each stone a shade of its own, a soft bevel. Where a stone is under about two pixels the pattern
        // fades to its average (no shimmer on a phone). The vertex colour is the stone's.
        half3 PaveStones(half3 c, float2 g, out half joint)
        {
            float row = floor(g.y);
            float u = g.x + 0.5 * fmod(abs(row), 2.0);
            float2 f = float2(frac(u), frac(g.y));
            float2 w = fwidth(float2(u, g.y));
            float2 e = min(f, 1.0 - f);                          // to the nearest joint, in stones
            float2 jw = float2(0.045, 0.06);                     // half a joint [est]: about 4.5 mm either way on 10 x 7.5 cm setts
            float2 m = smoothstep(jw - w * 0.75, jw + w * 0.75, e); // 0 in the joint, 1 on the stone
            half h = (half)Hash21(float2(floor(u), row) + 17.0);
            half3 sc = c * (0.9 + 0.2 * h) * (0.93 + 0.07 * saturate(min(e.x, e.y) * 3.0));
            half3 r = lerp(c * 0.62, sc, (half)(m.x * m.y));
            half fade = saturate(1.6 - max(w.x, w.y) * 3.0);
            joint = (half)(1.0 - m.x * m.y) * fade;
            return lerp(c * 0.89, r, fade);
        }

        // #861 (owner 2026-12-02): snow on the paving (squares, the town centre, paved roads, the church door's step). The vertex recolour
        // (SeasonColour) leaves grey stone bare (its "natural" test), and a slab's faces are too big for vertex patches, so it is laid here per
        // pixel: the same drifts as the grass's, a little thinner (walked and swept), settling in the joints first.
        // Dress 2 (owner 2026-12-02: "the setts only get a faint dusting"): the old threshold (1 - 0.42 snow) left most stones bare even in
        // deep winter, and its grey-blue snow (0.7, 0.76, 0.86) was close to the stone's own grey. Now the cover grows to nearly all the
        // paving by deep winter, in the winter grass's near-white; the walked patches (the noise's lows) and one stone in ten show
        // through, and the joints' lines show faintly under it.
        half3 PaveSnow(half3 albedo, float3 p, float3 n, half joint, float2 g)
        {
            if (_SeasonSnow < 0.5 || _AC_Snow < 0.001) return albedo;
            half up = smoothstep(0.82, 0.96, n.y);
            half h = VNoise(p.xz * 2.0) * 0.65 + VNoise(p.xz * 5.0) * 0.35;
            half t = 1.05 - _AC_Snow * 0.8;                       // deep winter 0.25: only the walked patches stay clear
            half lying = smoothstep(t - 0.12, t + 0.18, h);
            half inJoints = smoothstep(t - 0.3, t, h) * joint;    // the joints hold it before the stones do
            float row = floor(g.y);
            half sh = (half)Hash21(float2(floor(g.x + 0.5 * fmod(abs(row), 2.0)), row) + 41.0);
            half peek = step(0.9, sh) * 0.5;                      // a stone here and there swept or trodden half bare
            half amt = saturate(max(lying * (1.0 - peek), inJoints)) * up;
            half3 snow = half3(0.88, 0.91, 0.97);
            snow = lerp(snow, snow * 0.86, joint * 0.5 * lying);  // the joints' lines under it
            return lerp(albedo, snow, amt * 0.95);
        }

        // #889 (owner 2026-12-02: "make winter more wintry, especially buildings"): snow on what is built (roofs, sills, ledges, wall and
        // fence tops, bridge decks, stall awnings), per pixel, from the face's world normal: flat tops fill first, roofs (n.y ~0.65..0.85)
        // take a ragged cover that grows with _AC_Snow, walls and undersides never. The vertex's UV1 says built (MeshBuilder.BuiltFlag,
        // laid by BoxView.PieceMesh / FieldMesh / the bridges); people, animals, props, water, glass and the UI never carry it. Shader-only:
        // no per-frame CPU work, the same two season globals the land and the paving read.
        half3 BuiltSnow(half3 albedo, float3 p, float3 n, half ao)
        {
            if (_SeasonSnow < 0.5 || _AC_Snow < 0.001) return albedo;
            // the snowcap look (owner pick, 2026-12-03): roofs mostly white with a ragged edge. The slope ramp starts at n.y 0.5 and is
            // full at 0.8; a pitched roof gets at most 0.86 of the cover, a flat top all of it.
            half slope = smoothstep(0.5, 0.8, n.y);
            half flat = smoothstep(0.9, 0.97, n.y);
            half cover = _AC_Snow * slope * lerp(0.86, 1.0, flat) * smoothstep(0.35, 0.75, ao); // the baked AO: little under eaves and awnings
            half h = VNoise(p.xz * 9.0 + p.y * 5.0) * 0.6 + VNoise(p.xz * 23.0 - p.y * 11.0) * 0.4;
            half thr = 1.0 - cover;
            half amt = smoothstep(thr - 0.06, thr + 0.04, h) * step(0.001, cover);
            half3 snow = lerp(half3(0.74, 0.8, 0.9), half3(0.9, 0.93, 0.98), smoothstep(thr, thr + 0.14, h)); // a cool rim where it thins
            return lerp(albedo, snow, amt);
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            Blend [_SrcBlend] [_DstBlend]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 lamp : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : COLOR;
                float4 uv : TEXCOORD2; // x sway, y emission, z lamp on, w frame opacity
                half2 fog : TEXCOORD3; // x fog, y lamp light
                float3 pave : TEXCOORD4; // #861 tweak: xy the stone grid, z 1 on a paved face
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = Displace(TransformObjectToWorld(v.positionOS.xyz), v.uv.x, v.lamp);
                o.positionWS = p;
                o.positionCS = TransformWorldToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = half4(SeasonColour(v.color.rgb, TransformObjectToWorld(v.positionOS.xyz), o.normalWS, v.uv.x, v.lamp), v.color.a);
                float opacity = v.lamp.x < -0.5 ? 1.0 - _AC_FrameFade[(int)(-v.lamp.x - 0.5)] : 1.0;
                // #671: a frame part faded all the way is not drawn at all: at alpha 0 it still wrote depth, and its edges cut the
                // wet/snow overlays of the ground behind it (a pale band down the gone corner post when zoomed in)
                if (opacity < 0.01) o.positionCS = float4(0, 0, 0, 1);
                o.uv = float4(v.uv, LampOn(v.lamp), opacity);
                o.pave = v.lamp.x > 500.0 ? float3(v.lamp.x - 1000.0, v.lamp.y, 1.0) : float3(0.0, 0.0, 0.0);
                // #889: a built thing's plain face (UV1 = (0, BuiltFlag)), not swaying (leaves, crops) and not glowing: winter's snow (BuiltSnow)
                if (abs(v.lamp.x) < 0.5 && abs(v.lamp.y - 8.0) < 0.5 && v.uv.x < 0.01 && v.uv.y < 0.01) o.pave.z = 2.0;
                o.fog = half2(ComputeFogFactor(o.positionCS.z), LampLight(p, o.normalWS));
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 albedo = i.color.rgb;
                if (i.pave.z > 1.5) albedo = BuiltSnow(albedo, i.positionWS, normalize(i.normalWS), i.color.a);
                else if (i.pave.z > 0.5) { half joint; albedo = PaveStones(albedo, i.pave.xy, joint); albedo = PaveSnow(albedo, i.positionWS, normalize(i.normalWS), joint, i.pave.xy); }
                half ao = lerp(1, i.color.a, _AO);
                float3 n = normalize(i.normalWS);
                Light light = GetMainLight(TransformWorldToShadowCoord(i.positionWS));
                half ndl = dot(n, light.direction);
                half wrapped = saturate((ndl + _Wrap) / (1 + _Wrap));
                half band = smoothstep(_BandAt - _BandSoft, _BandAt + _BandSoft, wrapped);
                half lit = band * lerp(1, light.shadowAttenuation, 0.85);
                half3 direct = lerp(_ShadowTint.rgb * 0.55, light.color, lit);
                half3 ambient = SampleSH(n) * (_Ambient + _AC_AmbientBoost);
                half3 col = albedo * (direct * (0.55 + 0.45 * ao) + ambient * ao + half3(1.0, 0.78, 0.45) * i.fog.y);
                half h = saturate((i.positionWS.y - _GroundY) / _HeightRange);
                col *= lerp(_LowTint.rgb, _HighTint.rgb, h);
                float3 viewDir = normalize(GetWorldSpaceViewDir(i.positionWS));
                half rim = pow(1 - saturate(dot(n, viewDir)), 3) * _Rim * (0.3 + 0.7 * lit);
                col += rim * light.color * (albedo + 0.25);
                col = lerp(col, albedo * _Emission, saturate(i.uv.y));
                half3 lampAlbedo = i.uv.y < -0.5 ? WindowLitColour : albedo; // #896: a window dark by day lights with the window glow
                col = lerp(col, lampAlbedo * half3(1.0, 0.78, 0.45) * _LampBoost, i.uv.z); // warm, so lit windows stay amber after tonemapping
                col = MixFog(col, i.fog.x);
                return half4(col, i.uv.w);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 lamp : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = Displace(TransformObjectToWorld(v.positionOS.xyz), v.uv.x, v.lamp);
                float3 n = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - p);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(p, n, lightDir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, cs.w * UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, cs.w * UNITY_NEAR_CLIP_VALUE);
                #endif
                // #577: a frame part the camera has faded away casts no shadow either (a shadow can't be half there: gone from half faded).
                if (v.lamp.x < -0.5 && _AC_FrameFade[(int)(-v.lamp.x - 0.5)] > 0.5) cs = float4(0, 0, 0, 1);
                o.positionCS = cs;
                return o;
            }

            half4 frag(Varyings i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float2 lamp : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformWorldToHClip(Displace(TransformObjectToWorld(v.positionOS.xyz), v.uv.x, v.lamp));
                return o;
            }
            half4 frag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
    }
}
