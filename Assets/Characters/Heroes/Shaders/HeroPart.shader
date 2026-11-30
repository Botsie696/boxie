// Heroes: everything on a hero that is not the block or the cloth - eye discs, hair, hats, horns, plates. Colour comes from
// the vertices (rgb, linear; a = glow: drawn unshaded and pushed over 1 for bloom), so one material draws a whole character's
// parts. Same camera-relative tones as the block, softened for round shapes, plus a thin rim light for shine.
Shader "Heroes/HeroPart"
{
    Properties
    {
        _Tint ("Tint", Color) = (1, 1, 1, 1)
        _Brightness ("Brightness", Range(0.2, 1.6)) = 1.05
        _TopShade ("Facing up", Range(0, 1.5)) = 1
        _LitShade ("Lit side", Range(0, 1.2)) = 0.86
        _ShadeShade ("Shade side", Range(0, 1.2)) = 0.68
        _BottomShade ("Facing down", Range(0, 1)) = 0.45
        _TopSharpness ("Top / side sharpness", Range(0.5, 16)) = 2.5
        _SideSoft ("Lit / shade softness", Range(0.02, 1)) = 0.3
        _Glow ("Glow lift", Range(0, 0.6)) = 0.12
        _Rim ("Rim light", Range(0, 1)) = 0.25
        _RimPower ("Rim power", Range(0.5, 8)) = 2.5
        _Emission ("Glow (vertex alpha) brightness", Range(0, 6)) = 1.6
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half _Brightness, _TopShade, _LitShade, _ShadeShade, _BottomShade, _TopSharpness, _SideSoft;
            half _Glow, _Rim, _RimPower, _Emission;
            float _Cull;
        CBUFFER_END
        #include "HeroShading.hlsl"
        ENDHLSL

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float3 positionWS : TEXCOORD1; half4 color : COLOR; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                half3 col = i.color.rgb * _Tint.rgb;
                half tone = HeroTone(n, _TopShade, _LitShade, _ShadeShade, _BottomShade, _TopSharpness, _SideSoft) * _Brightness;
                float3 toCam = normalize(UNITY_MATRIX_V[2].xyz);
                half rim = pow(1.0 - saturate(dot(n, toCam)), _RimPower) * _Rim;
                half3 lit = col * tone + (_Glow * tone + rim) * (0.07 + 0.93 * col);
                lit = lerp(lit, col * (1.0 + _Emission), i.color.a);
                return half4(lit, 1);
            }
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
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V vertDepth(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half fragDepth(V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vertDN
            #pragma fragment fragDN
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V vertDN(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 fragDN(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
