// Themed obstacle-leg pillars of 3.12 (ObstacleThemes312.cs). Flat-shaded, vertex coloured:
//   vertex colour rgb = the part's colour, a = how much the stage obstacle colour (_BaseColor, set per renderer by
//   LegStageColors) multiplies it; uv.x = glow (0 = lit by the face shading, 1 = unlit and bright for the bloom).
// Shading is by the OBJECT-space normal (+y = out of the rail face), so an obstacle reads the same on any face.
Shader "Boxie/ObstacleTheme312"
{
    Properties
    {
        _BaseColor ("Stage Tint", Color) = (0.9, 0.28, 0.3, 1)
        _Brightness ("Brightness", Range(0.3, 1.6)) = 1
        _GlowBoost ("Glow Boost", Range(1, 4)) = 1.8
        _ShadeSide ("Across-leg Side Shade", Range(0, 1)) = 0.8
        _ShadeDown ("Underside Shade", Range(0, 1)) = 0.6
        _TopLift ("Top Lift", Range(1, 1.3)) = 1.08
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _BaseColor;
            half _Brightness;
            half _GlowBoost;
            half _ShadeSide;
            half _ShadeDown;
            half _TopLift;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; half4 color : COLOR; float3 normalOS : TEXCOORD0; float glow : TEXCOORD1; float fog : TEXCOORD2; };

            V vert(A i)
            {
                V o;
                VertexPositionInputs p = GetVertexPositionInputs(i.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.color = i.color;
                o.normalOS = i.normalOS;
                o.glow = i.uv.x;
                o.fog = ComputeFogFactor(p.positionCS.z);
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.normalOS);
                half up = (half)saturate(n.y), down = (half)saturate(-n.y);
                half side = lerp(_ShadeSide, 1.0h, (half)abs(n.z));      // faces along the leg a touch brighter than across
                half shade = lerp(side, _TopLift, up) * lerp(1.0h, _ShadeDown, down);
                half3 base = i.color.rgb;
                half3 lit = lerp(base, base * _BaseColor.rgb, i.color.a) * shade * _Brightness;
                half3 glow = base * _GlowBoost;
                half3 c = lerp(lit, glow, (half)saturate(i.glow));
                c = MixFog(c, i.fog);
                return half4(c, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V vertDepth(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half4 fragDepth(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vertDN
            #pragma fragment fragDN
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V vertDN(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 fragDN(V i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
