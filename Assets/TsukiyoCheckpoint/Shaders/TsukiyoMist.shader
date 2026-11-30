// Level 17 "Tsukiyo": a drifting wisp of valley mist (big, soft, slow particle behind the path). A soft oval broken up
// by scrolling noise so it reads as a ragged ink-wash fog bank, alpha blended, the particle's colour and alpha.
Shader "TsukiyoCheckpoint/Mist"
{
    Properties { _Tint ("Tint", Color) = (1, 1, 1, 1) }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-30" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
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
            #include "Assets/TsukiyoCheckpoint/Shaders/TsukiyoCommon.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
            CBUFFER_END
            struct A { float4 positionOS : POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float4 uv : TEXCOORD0; half4 color : COLOR; };
            V Vert(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; o.color = v.color; return o; }
            half4 Frag(V i) : SV_Target
            {
                float2 p = (i.uv.xy - 0.5) * 2.0;
                float seed = i.uv.z * 10.0;   // the particle's stable random (custom vertex stream)
                float t = _Time.y * 0.05;
                float body = 1.0 - smoothstep(0.25, 1.0, length(p * float2(0.8, 1.6)));
                float n = SrFbm(p * float2(1.4, 2.6) + float2(t + seed, seed * 0.7));
                half a = (half)(body * smoothstep(0.35, 0.75, n + body * 0.25));
                return half4(i.color.rgb * _Tint.rgb, a * i.color.a * _Tint.a);
            }
            ENDHLSL
        }
    }
}
