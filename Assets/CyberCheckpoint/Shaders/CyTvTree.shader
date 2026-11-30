// "Cyber City" (3.12, design 13): the corner prop - a TREE OF TELEVISIONS after the user's reference: old CRT sets
// heaped on a trunk of twisted black cables, cables dangling, every screen glowing pink / cyan static, now and then one
// of them tuning in to an ad (CyScreen). Stands in the corner gaps of the turns (CornerPropSet).
// Vertex colour: r = 1 on a screen (uv = screen uv), g = the set's index / 16, b = 0 casing, 0.5 neon trim, 1 cable.
// CornerPropFader fades it with the legs (_BaseColor.a + the blend properties below), as the Neon pylon does.
Shader "CyberCheckpoint/TvTree"
{
    Properties
    {
        _BaseColor ("Base Colour (alpha = fade)", Color) = (1, 1, 1, 1)
        _EmissionColor ("Emission (glow boost)", Color) = (1, 1, 1, 1)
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
            Name "TvTree"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/CyberCheckpoint/Shaders/CyCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float3 normalWS : TEXCOORD1; float3 positionOS : TEXCOORD2; };

            V Vert(A v)
            {
                V o;
                float3 pos = v.positionOS.xyz;
                // dangling cable ends sway a little (b = 1 and below the crown's underside: the hanging bits)
                if (v.color.b > 0.75h && v.uv.y > 0.5)
                {
                    float ph = _NlBackdrop.y * 1.3 + pos.x * 3.0 + pos.z * 2.0;
                    pos.xz += float2(sin(ph), cos(ph * 0.8)) * 0.04 * (v.uv.y - 0.5);
                }
                o.positionCS = TransformObjectToHClip(pos);
                o.uv = v.uv;
                o.color = v.color;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.positionOS = pos;
                return o;
            }

            half4 Frag(V i) : SV_Target
            {
                float t = _NlBackdrop.y;
                float3 n = normalize(i.normalWS);
                float3 camRight = normalize(UNITY_MATRIX_V[0].xyz);
                half tone = n.y > 0.6 ? 1.0h : (dot(n, camRight) < 0.0 ? 0.8h : 0.5h);
                float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float seed = floor(frac(dot(round(origin), float3(0.173, 0.311, 0.071))) * 97.0);
                half3 c;
                if (i.color.r > 0.5h)
                {
                    float set = floor(i.color.g * 16.0 + 0.5);
                    float aa = max(fwidth(i.uv.x) + fwidth(i.uv.y), 1e-4);
                    // the curved glass of a CRT: darker toward its corners
                    float2 q = i.uv - 0.5;
                    half vign = (half)(1.0 - 0.9 * pow(saturate(length(q * float2(1.0, 1.2)) * 1.25), 3.0));
                    // most sets show static; one or two tune in to an ad for a few seconds, taking turns
                    float slot = floor(t * 0.25 + set * 0.37 + seed);
                    bool tuned = NlHash(float2(slot, set + seed)) > 0.72;
                    half3 s = tuned ? CyScreen((int)floor(NlHash(float2(slot, set)) * 7.99), i.uv, set + seed, t, aa) : CyStatic(i.uv, set * 7.1 + seed, t);
                    // a tint per set, as in the reference (pink sets, cyan sets)
                    s *= fmod(set, 2.0) < 1.0 ? half3(1.15h, 0.8h, 1.1h) : half3(0.8h, 1.05h, 1.15h);
                    c = s * vign * 1.25h * (half)max(_EmissionColor.r, 1.0);
                }
                else if (i.color.b > 0.75h)
                {
                    // cables: black rubber with a cold sheen and the screens' glow on them
                    c = NlHex(16, 14, 24) * tone;
                    c += NlHex(255, 46, 190) * (half)(0.06 + 0.06 * sin(i.positionOS.y * 4.0 + t));
                    c += NlHex(34, 220, 255) * (half)(0.05 * saturate(n.x + n.z));
                }
                else if (i.color.b > 0.25h)
                {
                    // the neon trim round the planter
                    c = NlHex(34, 226, 255) * 1.8h;
                }
                else
                {
                    // the casings: scuffed grey-violet plastic and metal, lit by the screens next to them
                    c = NlHex(64, 58, 80) * tone;
                    c *= (half)(0.85 + 0.3 * SrNoise2(i.positionOS.xy * 9.0 + i.positionOS.z * 3.0));
                    c += NlHex(255, 46, 190) * (half)(0.07 * saturate(n.y * 0.5 + 0.5)) + NlHex(34, 220, 255) * 0.04h;
                }
                return half4(c * _BaseColor.rgb, _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
