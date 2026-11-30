// Soul cubes: a textured, carved character surface (Heech's terracotta body, glossy hair, the eye). Same bright,
// light-independent face tones as SoulFlat (the game's look), but with an albedo map, a normal map whose carvings are
// lit by a fixed key light from the camera's upper left (so grooves always read, in any scene), a soft specular
// highlight for glossy parts (hair, eyeball, gold) and a gloss mask in the albedo's alpha.
Shader "SoulCubes/SoulCarved"
{
    Properties
    {
        _BaseMap ("Albedo (A = gloss mask)", 2D) = "white" {}
        _BaseColor ("Colour", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Carving normals", 2D) = "bump" {}
        _BumpScale ("Carving depth", Range(0, 3)) = 1
        _Relief ("Carving light", Range(0, 2)) = 0.9
        _ToneAmount ("Face tones", Range(0, 1)) = 0.8
        _Gloss ("Highlight", Range(0, 2)) = 0.25
        _GlossPower ("Highlight tightness", Range(2, 256)) = 24
        _Rim ("Rim light", Range(0, 1)) = 0.12
        _Brightness ("Brightness", Range(0.5, 2)) = 1.1
        _TopShade ("Top tone", Range(0, 1.5)) = 1.05
        _LitShade ("Lit side tone", Range(0, 1.5)) = 0.95
        _ShadeShade ("Shaded side tone", Range(0, 1.5)) = 0.74
        _BottomShade ("Bottom tone", Range(0, 1.5)) = 0.55
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST, _BumpMap_ST;
            half4 _BaseColor;
            half _BumpScale, _Relief, _ToneAmount, _Gloss, _GlossPower, _Rim, _Brightness;
            half _TopShade, _LitShade, _ShadeShade, _BottomShade, _Cull;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "SoulCarved"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"
            #include "SoulCommon.hlsl"

            TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                float sign = v.tangentOS.w * GetOddNegativeScale();
                o.tangentWS = float4(TransformObjectToWorldDir(v.tangentOS.xyz), sign);
                return o;
            }

            half4 frag(Varyings i, bool facing : SV_IsFrontFace) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv);
                half3 col = tex.rgb * _BaseColor.rgb;

                float3 ng = normalize(i.normalWS) * (facing ? 1.0 : -1.0);
                float3 n = ng;
                if (dot(i.tangentWS.xyz, i.tangentWS.xyz) > 1e-6)
                {
                    half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _BumpScale);
                    float3 t = normalize(i.tangentWS.xyz);
                    float3 b = cross(ng, t) * i.tangentWS.w;
                    n = normalize(nTS.x * t + nTS.y * b + nTS.z * ng);
                }

                half tone = SoulTone(n, _TopShade, _LitShade, _ShadeShade, _BottomShade);
                col *= lerp(1.0, tone, _ToneAmount);

                // a fixed key light from the camera's upper left, in front: only the carvings' difference to the flat
                // surface is used, so the overall brightness stays the game's tone
                float3 camRight = UNITY_MATRIX_V[0].xyz, camUp = UNITY_MATRIX_V[1].xyz, camBack = UNITY_MATRIX_V[2].xyz;
                float3 L = normalize(-0.45 * camRight + 0.75 * camUp + 0.55 * camBack);
                float relief = dot(n, L) - dot(ng, L);
                col *= saturate(1.0 + relief * _Relief * 1.6);

                float3 V = normalize(GetCameraPositionWS() - i.positionWS);
                float3 H = normalize(L + V);
                half spec = pow(saturate(dot(n, H)), _GlossPower) * _Gloss * tex.a;
                half rim = pow(1.0 - saturate(dot(n, V)), 3.0) * _Rim;
                col = col * _Brightness + spec + rim * col;
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #define SOUL_SHADOW_PASS
            #include "SoulPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            #include "SoulPasses.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDN
            #include "SoulPasses.hlsl"
            ENDHLSL
        }
    }
    FallBack Off
}
