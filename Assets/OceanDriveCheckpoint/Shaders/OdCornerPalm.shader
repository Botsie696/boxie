// "Ocean Drive" (3.12, design 17): the corner props - cartoon palm clusters on a sand island with a red-cement curb
// (ObstacleThemes312.CornerPalms, OceanDriveBuilder.BuildCornerPalms). Vertex colour rgb = colour (linear), uv.x = glow,
// uv.y = wind weight: the trunks bend a little, the fronds sway slowly, gusting, each cluster on its own phase.
// Lit like the islands (OdProp): flat cartoon light from the low sun, a violet shade, a pink sunset rim.
// CornerPropFader fades it with the legs (_BaseColor.a + the blend properties below), as the Cyber TV tree does.
Shader "OceanDriveCheckpoint/CornerPalm"
{
    Properties
    {
        _BaseColor ("Base Colour (alpha = fade)", Color) = (1, 1, 1, 1)
        _EmissionColor ("Emission (glow boost)", Color) = (1, 1, 1, 1)
        _Sway ("Wind", Range(0, 2)) = 1
        [HideInInspector] _Surface ("__surface", Float) = 0
        [HideInInspector] _Blend ("__blend", Float) = 0
        [HideInInspector] _SrcBlend ("__src", Float) = 1
        [HideInInspector] _DstBlend ("__dst", Float) = 0
        [HideInInspector] _SrcBlendAlpha ("__srcA", Float) = 1
        [HideInInspector] _DstBlendAlpha ("__dstA", Float) = 0
        [HideInInspector] _ZWrite ("__zw", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "OdCornerPalm"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/OceanDriveCheckpoint/Shaders/OdCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
                float _Sway;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; half4 color : COLOR; float3 nWS : TEXCOORD0; float glow : TEXCOORD1; };

            V Vert(A v)
            {
                V o;
                float3 p = v.positionOS.xyz;
                float w = v.uv.y * _Sway;
                if (w > 0.0)
                {
                    float3 org = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                    float ph = dot(org, float3(0.131, 0.071, 0.113));
                    float t = _Time.y;
                    float gust = 0.7 + 0.3 * sin(t * 0.29 + ph);
                    p.x += sin(t * 0.8 + ph) * 0.16 * w * gust;
                    p.z += sin(t * 0.6 + ph * 1.7) * 0.11 * w * gust;
                    p.y += sin(t * 1.6 + ph + p.x * 2.0) * 0.035 * w * w;
                }
                o.positionCS = TransformObjectToHClip(p);
                o.color = v.color;
                o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.glow = v.uv.x;
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.nWS);
                half d = OdDuskK();
                half3 base = i.color.rgb;
                float3 L = normalize(_OdLight.xyz + float3(0, 1e-4, 0));
                half lit = (half)smoothstep(-0.05, 0.25, dot(n, L));
                half3 sunC = lerp(NlHex(255, 232, 200), NlHex(255, 178, 206), d);
                half3 shadeC = lerp(NlHex(160, 140, 210), NlHex(100, 88, 178), d);
                half3 c = base * lerp(shadeC, sunC * 1.1h, lit);
                c *= (half)(0.92 + 0.1 * saturate(n.y));
                float3 V = -UNITY_MATRIX_V[2].xyz;
                half fres = (half)pow(1.0 - saturate(abs(dot(n, V))), 3.0);
                half back = (half)saturate(dot(n, -L) * 0.5 + 0.5);
                c += lerp(NlHex(255, 140, 100), NlHex(255, 80, 176), d) * fres * back * 0.4h;
                // the neon: unlit and bright for the bloom, brighter after dark
                c = lerp(c, base * (1.4h + 1.4h * d) * (half)max(_EmissionColor.r, 1.0), (half)saturate(i.glow));
                return half4(c * _BaseColor.rgb, _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
