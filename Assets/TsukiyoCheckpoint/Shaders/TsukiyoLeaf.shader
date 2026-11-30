// Level 17 "Tsukiyo": the drifting things in the air, drawn in the particle quad (no texture), alpha blended:
//   _Shape 0  a falling momiji (seven-lobed maple leaf, a darker vein)
//   _Shape 1  a sakura petal (notched tip, a blush toward the base)
//   _Shape 2  a sky lantern rising (warm paper glowing from inside, dark rim top and bottom; _Tint lifts it into the bloom)
// Fireflies use NeonCheckpoints/Flake.
Shader "TsukiyoCheckpoint/Leaf"
{
    Properties
    {
        _Tint ("Tint (HDR for the lanterns)", Color) = (1, 1, 1, 1)
        _Shape ("Shape (0 maple, 1 petal, 2 sky lantern)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                float _Shape;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            V Vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.color = v.color; return o; }

            half4 Maple(float2 p, half4 col)
            {
                p.y += 0.12;
                float a = atan2(p.x, p.y);
                const float lobes = 7.0;
                float la = abs(frac(a / 6.2831853 * lobes + 0.5) - 0.5) / lobes * 6.2831853;
                float r = 0.42 + 0.48 * pow(saturate(1.0 - la * 2.2), 1.6);
                r *= 1.0 - 0.35 * smoothstep(2.2, 3.1, abs(a));
                float d = length(p) - r;
                float w = fwidth(d) + 1e-4;
                half fill = (half)(1.0 - smoothstep(-w, w, d));
                fill = max(fill, (half)((1.0 - smoothstep(-w, w, abs(p.x) - 0.025)) * step(p.y, -0.2) * step(-0.75, p.y)));
                half vein = (half)(1.0 - smoothstep(0.0, 0.06, abs(frac(a / 6.2831853 * lobes + 0.5) - 0.5) * length(p)));
                return half4(col.rgb * lerp(1.0h, 0.7h, vein * 0.6h), fill * col.a);
            }

            half4 Petal(float2 p, half4 col)
            {
                float2 q = p * float2(1.0, 0.72);
                float d = length(q) - 0.62;
                d = max(d, 0.22 - length(p - float2(0.0, 0.78)));            // the notch at the tip
                float w = fwidth(d) + 1e-4;
                half fill = (half)(1.0 - smoothstep(-w, w, d));
                half blush = (half)smoothstep(0.1, -0.6, p.y);
                half3 c = lerp(col.rgb, col.rgb * half3(1.0h, 0.72h, 0.8h), blush * 0.7h);
                return half4(c, fill * col.a);
            }

            half4 Lantern(float2 p, half4 col)
            {
                float2 q = p * float2(1.5, 1.05);
                float body = length(max(abs(q) - float2(0.5, 0.62), 0.0)) - 0.22;   // a soft rounded paper box
                float w = fwidth(body) + 1e-4;
                half fill = (half)(1.0 - smoothstep(-w, w, body));
                half core = (half)saturate(1.0 - length(p * float2(1.4, 1.0)) * 1.1);
                half3 c = col.rgb * (0.55h + core * 0.9h);
                half rim = (half)(smoothstep(0.62, 0.74, abs(q.y)));
                c = lerp(c, col.rgb * 0.18h, rim);
                half halo = (half)(exp(-max(body, 0.0) * 9.0) * 0.35);
                return half4(c, max(fill, halo) * col.a);
            }

            half4 Frag(V i) : SV_Target
            {
                float2 p = (i.uv - 0.5) * 2.0;
                half4 c = _Shape < 0.5 ? Maple(p, i.color) : _Shape < 1.5 ? Petal(p, i.color) : Lantern(p, i.color);
                return half4(c.rgb * _Tint.rgb, c.a * _Tint.a);
            }
            ENDHLSL
        }
    }
}
