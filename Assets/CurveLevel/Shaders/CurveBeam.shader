// Curve level: the one continuous curved leg (a square beam with rounded bends), in level 2 (Crimson)'s tones.
//   uv.x  0..1 across the face (the pale rim runs along both long edges of every face)
//   uv.y  distance along the track centre line (fade in ahead / out behind, distance tint)
Shader "CurveLevel/Beam"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.92, 0.09, 0.30, 1)
        _LeftColor ("Left Side", Color) = (0.54, 0.14, 0.31, 1)
        _RightColor ("Right Side", Color) = (0.78, 0.10, 0.30, 1)
        _BottomColor ("Bottom", Color) = (0.31, 0.16, 0.29, 1)
        _SideSoftness ("Side Softness (round the bends)", Range(0, 1)) = 0.35
        _TopSharpness ("Top Sharpness", Range(1, 16)) = 6
        _EdgeColor ("Rim Colour", Color) = (0.62, 0.52, 0.78, 1)
        _EdgeStrength ("Rim Strength", Range(0, 1)) = 0.5
        _EdgeWidth ("Rim Width (units)", Range(0.002, 0.2)) = 0.03
        _AheadDim ("Dimmer this far ahead (share)", Range(0, 1)) = 0.18
        _AheadDimDistance ("Dim Distance", Float) = 40
        _TravelledColor ("Travelled Tint", Color) = (0.84, 0.80, 0.90, 1)
        _TravelledBlend ("Travelled Blend Length", Float) = 3
        _Grain ("Grain", Range(0, 0.2)) = 0.06
        _GrainScale ("Grain Scale", Float) = 9
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "CurveCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _TopColor, _LeftColor, _RightColor, _BottomColor, _EdgeColor, _TravelledColor;
            half _SideSoftness, _TopSharpness, _EdgeStrength, _EdgeWidth, _AheadDim, _Grain;
            float _AheadDimDistance, _TravelledBlend, _GrainScale;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "CurveBeam"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            float CurveHash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            half4 frag(Varyings i) : SV_Target
            {
                CurveDitherClip(CurveTrackVisible(i.uv.y), i.positionCS);

                float3 n = normalize(i.normalWS);
                half3 col = CurveFaceTone(n, _TopColor.rgb, _LeftColor.rgb, _RightColor.rgb, _BottomColor.rgb, _SideSoftness, _TopSharpness);

                // soft printed grain, anchored to the world so it slides past with the track
                float3 g = floor(i.positionWS * _GrainScale);
                col *= 1.0h - _Grain * (half)CurveHash(g);

                // pale rim along both long edges of each face
                float d = min(i.uv.x, 1.0 - i.uv.x);
                float aa = fwidth(d) + 1e-4;
                half edge = 1.0h - smoothstep(_EdgeWidth - aa, _EdgeWidth + aa, d);
                col = lerp(col, _EdgeColor.rgb, edge * _EdgeStrength);

                // distance cues (PathDepthShading's ahead keys / travelled colour)
                float ahead = i.uv.y - _CurveRunnerS;
                col *= 1.0h - _AheadDim * (half)saturate(ahead / max(_AheadDimDistance, 1e-3));
                col *= lerp(half3(1, 1, 1), _TravelledColor.rgb, (half)saturate(-ahead / max(_TravelledBlend, 1e-3)));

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
            half frag(Varyings i) : SV_Target { CurveDitherClip(CurveTrackVisible(i.uv.y), i.positionCS); return 0; }
            ENDHLSL
        }
    }
}
