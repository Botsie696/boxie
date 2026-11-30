// Unlit flat-face shading for the Boxy characters: bright, scene-light independent (like the default totem).
Shader "Characters/BoxyFlatBright"
{
    Properties
    {
        _BaseMap ("Texture", 2D) = "white" {}
        _BaseColor ("Colour", Color) = (1,1,1,1)
        _Brightness ("Brightness", Range(0.5, 2)) = 1.25
        _Saturation ("Saturation", Range(0, 2)) = 1.15
        _TopShade ("Faces up", Range(0, 1.5)) = 1.05
        _LitShade ("Lit side", Range(0, 1.2)) = 0.9
        _ShadeShade ("Shade side", Range(0, 1)) = 0.68
        _BottomShade ("Faces down", Range(0, 1)) = 0.5
        _RimColor ("Rim Colour", Color) = (1, 0.97, 0.9, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.25
        _EmissionColor ("Emission", Color) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        Pass
        {
            Name "Unlit"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST; half4 _BaseColor; half _Brightness, _Saturation;
                half _TopShade, _LitShade, _ShadeShade, _BottomShade;
                half4 _RimColor; half _RimStrength; half4 _EmissionColor;
            CBUFFER_END

            struct A { float4 pos : POSITION; float3 n : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 wp : TEXCOORD2; };

            V vert(A i)
            {
                V o; VertexPositionInputs p = GetVertexPositionInputs(i.pos.xyz);
                o.pos = p.positionCS; o.wp = p.positionWS;
                o.n = TransformObjectToWorldNormal(i.n); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n);
                half3 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half l = dot(c, half3(0.299, 0.587, 0.114));
                c = lerp(l.xxx, c, _Saturation);
                // fixed key from the front-left: lit vs shade sides, then up / down faces
                half side = lerp(_ShadeShade, _LitShade, saturate(dot(n.xz, normalize(float2(-0.6, -0.8))) * 0.5 + 0.5));
                half shade = n.y > 0 ? lerp(side, _TopShade, n.y * n.y) : lerp(side, _BottomShade, n.y * n.y);
                c *= shade * _Brightness;
                float3 v = normalize(GetCameraPositionWS() - i.wp);
                half rim = pow(1 - saturate(dot(n, v)), 3) * _RimStrength;
                c = lerp(c, _RimColor.rgb, rim) + _EmissionColor.rgb;
                return half4(c, 1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
    }
}
