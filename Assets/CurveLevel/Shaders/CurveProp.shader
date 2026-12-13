// Side quests: the code-made 3D props (QuestShapes meshes) - donuts, neon, blocks, paper craft, map islands.
// Vertex colour = albedo, vertex ALPHA = glow (0 lit .. 1 full neon, x _GlowBoost for bloom).
// Lit in VIEW space (the light always comes from the screen's top left, whichever way the camera turns): soft wrap
// diffuse, a glossy highlight (_Spec, e.g. glazed donuts), a rim, optional paper grain. No textures, one pass, Cull Off
// (the flat paper cut-outs are seen from both sides).
Shader "CurveLevel/Prop"
{
    Properties
    {
        _Ambient ("Ambient", Range(0, 1.5)) = 0.62
        _Diffuse ("Diffuse", Range(0, 1.5)) = 0.55
        _Spec ("Gloss Highlight", Range(0, 2)) = 0
        _SpecPower ("Gloss Tightness", Range(2, 128)) = 36
        _Rim ("Rim", Range(0, 1)) = 0.15
        _RimColor ("Rim Colour", Color) = (1, 1, 1, 1)
        _GlowBoost ("Glow Boost (HDR)", Range(1, 8)) = 3
        _Dim ("Dim (background depth)", Range(0, 1)) = 0
        _DimColor ("Dim Towards", Color) = (0, 0, 0, 1)
        _Grain ("Paper Grain", Range(0, 0.3)) = 0
        _Saturation ("Saturation", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        Pass
        {
            Name "CurveProp"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _RimColor, _DimColor;
                half _Ambient, _Diffuse, _Spec, _SpecPower, _Rim, _GlowBoost, _Dim, _Grain, _Saturation;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalVS : TEXCOORD0; half4 color : TEXCOORD1; float3 positionOS : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalVS = mul((float3x3)UNITY_MATRIX_V, TransformObjectToWorldNormal(v.normalOS));
                o.color = v.color;
                o.positionOS = v.positionOS.xyz;
                return o;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalVS);
                n = front ? n : -n;
                if (n.z < 0) n = -n;   // view space: +z points at the camera - a face is always lit from our side
                const float3 L = normalize(float3(-0.45, 0.65, 0.62));
                half diff = saturate(dot(n, L) * 0.6h + 0.4h);
                half3 base = i.color.rgb;
                half3 col = base * (_Ambient + _Diffuse * diff);
                float3 h = normalize(L + float3(0, 0, 1));
                col += _Spec * pow(saturate(dot(n, h)), _SpecPower);
                col += _RimColor.rgb * _Rim * pow(1.0h - saturate(n.z), 3.0h);
                if (_Grain > 0.001h) col *= 1.0h - _Grain * (half)Hash(floor(i.positionOS * 60.0));
                half lum = dot(col, half3(0.299h, 0.587h, 0.114h));
                col = lerp(lum.xxx, col, _Saturation);
                col = lerp(col, _DimColor.rgb, _Dim);
                // neon parts glow. The game renders LDR (no HDR on phones), so the boosted colour keeps its hue instead of
                // clipping to white: scaled down to the brightest channel, with a little white-hot core
                half3 neon = base * _GlowBoost;
                half m = max(neon.r, max(neon.g, neon.b));
                if (m > 1.0h) neon = lerp(neon / m, 1.0h.xxx, saturate((m - 1.0h) * 0.06h));
                col = lerp(col, neon, i.color.a);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
