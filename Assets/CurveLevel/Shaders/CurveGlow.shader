// Curve level (rescue quest): soft additive glows drawn on a 0..1 quad - halos behind pickups, the cage's beacon column,
// the smash flash, sun rays behind the rescued friend, shooting stars, floating lanterns. Colour = _Color x vertex colour
// (alpha = strength). No texture: the shape is maths on uv.
//   _Shape 0 soft disc, 1 ring, 2 column (soft sides, fades to the top), 3 rays (a slowly turning star), 4 streak (bright head at uv.x = 1)
Shader "CurveLevel/Glow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (1, 0.8, 0.5, 1)
        _Shape ("Shape", Float) = 0
        _Softness ("Softness", Range(0.01, 1)) = 0.5
        _RayCount ("Rays", Float) = 10
        _Spin ("Ray Spin (turns / s)", Float) = 0.05
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }
        Pass
        {
            Name "CurveGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Shape, _Softness, _RayCount, _Spin;
            CBUFFER_END
            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : TEXCOORD0; float2 uv : TEXCOORD1; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float r = length(p);
                half a;
                if (_Shape < 0.5) a = saturate(1.0 - r) ;
                else if (_Shape < 1.5) a = saturate(1.0 - abs(r - 0.7) / max(0.02, _Softness * 0.3));
                else if (_Shape < 2.5) a = saturate(1.0 - abs(p.x)) * saturate(1.0 - i.uv.y) * saturate(i.uv.y * 8.0);
                else if (_Shape < 3.5)
                {
                    float ang = atan2(p.y, p.x) + _Time.y * _Spin * 6.2831853;
                    half rays = pow(saturate(0.5 + 0.5 * cos(ang * _RayCount)), 6.0);
                    a = (rays * 0.8 + 0.25) * saturate(1.0 - r);
                }
                else a = pow(saturate(i.uv.x), 3.0) * saturate(1.0 - abs(p.y));
                a = pow(saturate(a), 1.0 / max(0.05, _Softness * 2.0));
                half3 col = _Color.rgb * i.color.rgb * (a * i.color.a * _Color.a);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
