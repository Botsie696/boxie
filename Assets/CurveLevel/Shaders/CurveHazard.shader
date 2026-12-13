// Curve level: the curved obstacles (guard fins along a bend, crescent blades across a face) and the runner's
// shatter shards. Body colour comes from the vertex colour, shaded in flat camera-relative tones like the track;
// vertex alpha marks the glowing edges.
//   uv0.y  track centre-line distance (fade in with the track) - ignored when _UseReveal is 0 (shards)
Shader "CurveLevel/Hazard"
{
    Properties
    {
        _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [HDR] _GlowColor ("Glow (vertex alpha)", Color) = (2.4, 0.45, 0.8, 1)
        _GlowPulse ("Glow Pulse", Range(0, 1)) = 0.25
        _GlowPower ("Glow Falloff (1 = linear, higher = only the tips)", Range(1, 6)) = 1
        _TopTone ("Tone: up", Range(0, 2)) = 1
        _LeftTone ("Tone: screen-left side", Range(0, 2)) = 0.62
        _RightTone ("Tone: screen-right side", Range(0, 2)) = 0.82
        _BottomTone ("Tone: down", Range(0, 2)) = 0.42
        _UseReveal ("Fade With The Track", Range(0, 1)) = 1
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest (Always = never hidden by the track: quest pickups)", Float) = 4
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "CurveCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor, _GlowColor;
            half _GlowPulse, _GlowPower, _TopTone, _LeftTone, _RightTone, _BottomTone, _UseReveal;
        CBUFFER_END

        half CurveHazardVisible(float s)
        {
            return lerp(1.0h, CurveTrackVisible(s), _UseReveal);
        }
        ENDHLSL

        Pass
        {
            Name "CurveHazard"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest [_ZTest]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; half4 color : TEXCOORD2; float2 uv : TEXCOORD3; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                CurveDitherClip(CurveHazardVisible(i.uv.y), i.positionCS);
                float3 n = normalize(i.normalWS);
                half3 tone = CurveFaceTone(n, _TopTone.xxx, _LeftTone.xxx, _RightTone.xxx, _BottomTone.xxx, 0.3h, 3.0h);
                half3 col = i.color.rgb * _BaseColor.rgb * tone;
                half pulse = 1.0h - _GlowPulse * (0.5h + 0.5h * sin(_Time.y * 5.0));
                col += _GlowColor.rgb * pow(saturate(i.color.a), _GlowPower) * pulse;
                col = CurveHeightFog(col, i.positionWS);
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half frag(Varyings i) : SV_Target { CurveDitherClip(CurveHazardVisible(i.uv.y), i.positionCS); return 0; }
            ENDHLSL
        }
    }
}
