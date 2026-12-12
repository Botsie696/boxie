// Curve level: the soft dark footprint under an obstacle on the beam face (fake contact shadow / ambient occlusion),
// so the obstacle reads as standing ON the track. Mesh = CurveMeshes.FaceStrip:
//   uv0 = (across 0..1, surface distance), uv1 = (0..1 along, strip length, track distance, 0)
Shader "CurveLevel/Shadow"
{
    Properties
    {
        _Color ("Shadow (rgb, a = strength)", Color) = (0.03, 0.01, 0.07, 0.6)
        _EdgeSoftness ("Edge Softness (across)", Range(0.01, 1)) = 0.45
        _EndSoftness ("End Softness (units)", Range(0.01, 2)) = 0.35
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-10" }

        Pass
        {
            Name "CurveShadow"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "CurveCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _EdgeSoftness, _EndSoftness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv0 : TEXCOORD0; float4 uv1 : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv0 = v.uv0;
                o.uv1 = v.uv1;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half across = 1.0h - smoothstep(1.0h - _EdgeSoftness, 1.0h, abs(i.uv0.x * 2.0h - 1.0h));
                float along = i.uv1.x * i.uv1.y;                     // surface distance from the strip's start
                half ends = saturate(along / _EndSoftness) * saturate((i.uv1.y - along) / _EndSoftness);
                half a = _Color.a * across * ends * CurveTrackVisible(i.uv1.z);
                return half4(_Color.rgb, a);
            }
            ENDHLSL
        }
    }
}
