// #1118 the soft parts of the Keeper's room (ShelfThings): one small alpha-blended mesh per place, no textures.
// UV0 = 0..1 over the quad, UV1.x = the kind:
//   0  the window's light on the wall: six panes, leaf shadows moving slowly over them (_Window = colour, strength)
//   1  the tea's steam: a quad standing on POSITION, turned to the camera (UV1.yz = its size), two curling threads (_Steam)
//   2  the soft shade under a thing on the shelf (_Contact)
// Drawn before the glass, so the box's glass still lies over what is seen through it.
Shader "AquariumCiv/View/ShelfSoft"
{
    Properties
    {
        _Window ("Window light (a: strength)", Color) = (1, 0.98, 0.9, 0.6)
        _Steam ("Steam (a: strength)", Color) = (1, 1, 1, 0.5)
        _Contact ("Contact shade (a: strength)", Color) = (0.2, 0.14, 0.1, 0.5)
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-20" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha, Zero One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Window, _Steam, _Contact;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float3 data : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half kind : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = TransformObjectToWorld(v.positionOS.xyz);
                if (v.data.x > 0.5 && v.data.x < 1.5)
                    p += UNITY_MATRIX_V[0].xyz * ((v.uv.x - 0.5) * v.data.y) + float3(0, v.uv.y * v.data.z, 0);
                o.positionCS = TransformWorldToHClip(p);
                o.uv = v.uv;
                o.kind = v.data.x;
                return o;
            }

            // a leafy branch outside the window: x, y, turn, size
            static const float4 Leaf[10] =
            {
                float4(0.88, 0.92, 0.4, 1.0), float4(0.80, 0.86, 2.3, 1.1), float4(0.72, 0.90, 1.2, 0.9), float4(0.66, 0.81, 2.7, 1.1), float4(0.86, 0.76, 0.9, 1.0),
                float4(0.58, 0.88, 0.2, 0.9), float4(0.74, 0.70, 1.9, 0.9), float4(0.52, 0.74, 2.5, 1.0), float4(0.82, 0.62, 0.6, 0.8), float4(0.46, 0.60, 1.4, 0.8)
            };

            half Bar(float d, float w) { return (half)smoothstep(w, w + 0.025, abs(d)); }

            half Panes(float2 q)
            {
                float2 w = float2((q.x - 0.14 - 0.16 * q.y) / 0.56, (q.y - 0.1) / 0.8);
                float2 e = smoothstep(0.0, 0.05, w) * smoothstep(0.0, 0.05, 1.0 - w);
                half m = (half)(e.x * e.y) * Bar(w.x - 0.5, 0.025) * Bar(w.y - 0.34, 0.012) * Bar(w.y - 0.67, 0.012);
                if (m < 0.01) return 0;
                float t = _Time.y;
                half shade = 0;
                [unroll] for (int i = 0; i < 10; i++)
                {
                    float4 l = Leaf[i];
                    float2 c = l.xy + float2(0.022 * sin(t * 0.55 + i * 1.7), 0.016 * sin(t * 0.41 + i * 2.3)) + 0.02 * sin(t * 0.5);
                    float s, k; sincos(l.z + 0.22 * sin(t * 0.47 + i), s, k);
                    float2 d = q - c;
                    d = float2(d.x * k + d.y * s, -d.x * s + d.y * k) / (float2(0.075, 0.034) * l.w);
                    shade = max(shade, (half)(1.0 - smoothstep(0.3, 1.25, dot(d, d))));
                }
                return m * (1.0 - 0.85 * shade);
            }

            half Thread(float2 q, float at, float ph)
            {
                float t = _Time.y;
                float mid = at + 0.1 * q.y * sin(q.y * 8.0 + ph - t * 0.9) + 0.05 * sin(q.y * 4.0 + ph - t * 0.6);
                float d = (q.x - mid) / (0.03 + 0.07 * q.y);
                return (half)exp(-d * d);
            }

            half4 frag(Varyings i) : SV_Target
            {
                if (i.kind < 0.5) return half4(_Window.rgb, _Window.a * Panes(i.uv));
                if (i.kind < 1.5)
                {
                    half m = saturate(Thread(i.uv, 0.42, 0.0) + 0.8 * Thread(i.uv, 0.58, 1.8));
                    return half4(_Steam.rgb, _Steam.a * m * smoothstep(0.0, 0.18, i.uv.y) * (1.0 - smoothstep(0.35, 1.0, i.uv.y)));
                }
                half r = saturate(1.25 - length(i.uv - 0.5) * 2.7);
                return half4(_Contact.rgb, _Contact.a * r * sqrt(r));
            }
            ENDHLSL
        }
    }
}
