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

        // Wind (uv.y = weight; 0 everywhere but the Ocean Drive palms): a slow sway, gusting, its phase per obstacle.
        float3 ThemeSway(float3 p, float w)
        {
            if (w <= 0.0) return p;
            float3 o = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
            float ph = dot(o, float3(0.131, 0.071, 0.113));
            float t = _Time.y;
            float gust = 0.7 + 0.3 * sin(t * 0.31 + ph);
            p.x += sin(t * 0.85 + ph) * 0.09 * w * gust;
            p.z += sin(t * 0.63 + ph * 1.7) * 0.06 * w * gust;
            p.y += sin(t * 1.7 + ph + p.x * 3.0) * 0.02 * w * w;
            return p;
        }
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
                VertexPositionInputs p = GetVertexPositionInputs(ThemeSway(i.positionOS.xyz, i.uv.y));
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
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; };
            V vertDepth(A v) { V o; o.positionCS = TransformObjectToHClip(ThemeSway(v.positionOS.xyz, v.uv.y)); return o; }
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
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V vertDN(A v) { V o; o.positionCS = TransformObjectToHClip(ThemeSway(v.positionOS.xyz, v.uv.y)); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 fragDN(V i) : SV_Target { return half4(normalize(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
