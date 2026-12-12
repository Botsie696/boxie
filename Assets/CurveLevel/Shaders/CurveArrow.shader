// Curve level: ONE arrow painted on the face you must ride round a bend - from a few units before the bend to its
// end. A thin spine runs the whole way, chevrons flow along it toward the turn, and it ends in an arrowhead.
//   uv0  x = 0..1 across the face strip, y = distance along the strip's own surface (units)
//   uv1  x = 0..1 along the strip, y = strip length (units), z = track centre-line distance (fade in / consumed)
Shader "CurveLevel/Arrow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1.6, 1.55, 1.6, 1)
        _Spacing ("Chevron Spacing (units)", Float) = 1.15
        _Slant ("Chevron Slant", Range(0, 1.5)) = 0.5
        _Thick ("Chevron Thickness", Range(0.05, 0.6)) = 0.3
        _Speed ("Flow Speed (chevrons / s)", Float) = 1.6
        _SpineWidth ("Spine Width (share)", Range(0, 0.3)) = 0.07
        _SpineAlpha ("Spine Opacity", Range(0, 1)) = 0.55
        _HeadLength ("Arrowhead Length (units)", Float) = 1.3
        _StartFade ("Fade-in Length (units)", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CurveArrow"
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
                float _Spacing, _Slant, _Thick, _Speed, _SpineWidth, _SpineAlpha, _HeadLength, _StartFade;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; float4 uv1 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float4 info : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.uv = v.uv;
                o.info = v.uv1;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float x = abs(i.uv.x - 0.5) * 2.0;     // 0 on the spine, 1 at the face edges
                float along = i.uv.y;
                float len = i.info.y;
                float dEnd = len - along;

                // flowing chevrons (tip ahead, arms trailing)
                float p = along / _Spacing - _Time.y * _Speed + x * _Slant;
                float q = frac(p);
                float aa = fwidth(p) * 1.5 + 1e-4;
                half band = smoothstep(0.0, aa, q) * (1.0 - smoothstep(_Thick - aa, _Thick, q));
                band *= 1.0 - smoothstep(0.78, 0.86, x);

                // the spine that makes it one arrow
                float ax = fwidth(x) * 1.5 + 1e-4;
                half spine = 1.0 - smoothstep(_SpineWidth, _SpineWidth + ax, x);

                // arrowhead at the end of the curve
                half inHead = step(dEnd, _HeadLength);
                float edge = dEnd / max(_HeadLength, 1e-3) * 0.95 - x;
                half head = inHead * smoothstep(0.0, ax, edge) * step(0.0, dEnd);

                half a = max(band * 0.92h, spine * _SpineAlpha) * (1.0h - inHead) + head * 0.95h;
                a *= smoothstep(0.0, _StartFade, along);

                // materialises with the track, and is used up as the runner passes over it
                float s = i.info.z;
                a *= CurveTrackVisible(s);
                a *= saturate((s - _CurveRunnerS + 0.7) / 0.9);
                a *= _Color.a;

                half pulse = 1.0h + 0.18h * sin(_Time.y * 6.0 - along * 0.9);
                return half4(_Color.rgb * pulse, saturate(a));
            }
            ENDHLSL
        }
    }
}
