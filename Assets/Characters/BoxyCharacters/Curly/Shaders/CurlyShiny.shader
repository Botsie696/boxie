// Curly: the textured hero's shader. Lit the way the totem and the Heroes are (HeroShading: one tone per facing relative to
// the camera - up brightest, the lit camera side, the shade side, the bottom darkest), so it sits in every level's light the
// same as the totem, never dark in a scene without lights. On top: a saturation / brightness lift so the painted textures read
// as bright as the totem's yellow, the normal map for the dread / metal relief, a glossy highlight from the smoothness map
// (eye, metal, headband shine), metal tinted reflections, a rim light and the totem's contact colour on the rail.
Shader "Characters/CurlyShiny"
{
    Properties
    {
        _BaseMap ("Base Colour", 2D) = "white" {}
        [Normal] _BumpMap ("Normal", 2D) = "bump" {}
        _MaskMap ("Metallic (R) Smoothness (A)", 2D) = "black" {}
        _Tint ("Tint", Color) = (1, 1, 1, 1)

        [Header(Bright like the totem)]
        _Brightness ("Brightness", Range(0.2, 2)) = 1.22
        _Saturation ("Saturation", Range(0, 2)) = 1.6
        _Contrast ("Contrast", Range(0.5, 1.6)) = 1.1
        _Glow ("Glow lift", Range(0, 0.6)) = 0.14

        [Header(Tones (the totem s))]
        _TopShade ("Facing up", Range(0, 1.5)) = 1
        _LitShade ("Lit side", Range(0, 1.2)) = 0.9
        _ShadeShade ("Shade side", Range(0, 1.2)) = 0.74
        _BottomShade ("Facing down", Range(0, 1)) = 0.5
        _TopSharpness ("Top / side sharpness", Range(0.5, 16)) = 2.5
        _SideSoft ("Lit / shade softness", Range(0.02, 1)) = 0.35
        _NormalStrength ("Normal map strength", Range(0, 1.5)) = 0.7
        _ToneFromNormalMap ("Normal map share in the tones", Range(0, 1)) = 0.45

        [Header(Shine)]
        _Shine ("Highlight strength", Range(0, 3)) = 1.1
        _ShineFloor ("Smoothness floor (everything a bit glossy)", Range(0, 1)) = 0.35
        _MetalShine ("Metal reflection", Range(0, 2)) = 0.6
        _Rim ("Rim light", Range(0, 1)) = 0.32
        _RimPower ("Rim power", Range(0.5, 8)) = 2.6
        _RimColor ("Rim colour", Color) = (1, 0.95, 0.88, 1)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Tint, _RimColor;
            half _Brightness, _Saturation, _Contrast, _Glow;
            half _TopShade, _LitShade, _ShadeShade, _BottomShade, _TopSharpness, _SideSoft, _NormalStrength, _ToneFromNormalMap;
            half _Shine, _ShineFloor, _MetalShine, _Rim, _RimPower;
            float _Cull;
        CBUFFER_END
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_BumpMap); SAMPLER(sampler_BumpMap);
        TEXTURE2D(_MaskMap); SAMPLER(sampler_MaskMap);
        #include "Assets/Characters/Heroes/Shaders/HeroShading.hlsl"
        ENDHLSL

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 tangentOS : TANGENT; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float4 tangentWS : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                VertexNormalInputs n = GetVertexNormalInputs(v.normalOS, v.tangentOS);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.uv = TRANSFORM_TEX(v.uv, _BaseMap);
                o.normalWS = n.normalWS;
                o.tangentWS = float4(n.tangentWS, v.tangentOS.w * GetOddNegativeScale());
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _Tint.rgb;
                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, i.uv);
                half metal = mask.r;
                half smooth = max(mask.a, _ShineFloor);

                // bright like the totem: lift saturation and contrast round mid grey
                half lum = dot(albedo, half3(0.2126h, 0.7152h, 0.0722h));
                albedo = max(0.0h, lerp(lum.xxx, albedo, _Saturation));
                albedo = max(0.0h, (albedo - 0.18h) * _Contrast + 0.18h);

                float3 nGeo = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                half3 tn = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, i.uv), _NormalStrength);
                float3 bit = cross(nGeo, i.tangentWS.xyz) * i.tangentWS.w;
                float3 n = normalize(tn.x * i.tangentWS.xyz + tn.y * bit + tn.z * nGeo);

                float3 toneN = normalize(lerp(nGeo, n, _ToneFromNormalMap));
                half tone = HeroTone(toneN, _TopShade, _LitShade, _ShadeShade, _BottomShade, _TopSharpness, _SideSoft) * _Brightness;

                // a key light fixed to the camera: from above, on the lit side (the side HeroTone lights)
                float3 camRight = normalize(UNITY_MATRIX_V[0].xyz);
                float3 camUp = normalize(UNITY_MATRIX_V[1].xyz);
                float3 toCam = normalize(UNITY_MATRIX_V[2].xyz);
                float side = _DCPlayer.x < 0 ? -1.0 : 1.0;
                float3 L = normalize(camUp * 0.75 + camRight * (0.45 * side) + toCam * 0.6);
                float3 H = normalize(L + toCam);
                half gloss = exp2(lerp(3.0h, 9.0h, smooth * smooth));   // 8 .. 512
                half spec = pow(saturate(dot(n, H)), gloss) * (gloss + 8.0h) / 32.0h;
                spec *= _Shine * smooth * smooth;
                half3 specCol = lerp(half3(1, 1, 1), albedo * 1.4h + 0.1h, metal);

                half nv = saturate(dot(n, toCam));
                half rim = pow(1.0h - nv, _RimPower) * _Rim;
                // metal: darker diffuse, a soft top-lit reflection instead
                half3 diffuse = albedo * lerp(1.0h, 0.55h, metal);
                half sky = saturate(dot(n, ShadeUp()) * 0.5h + 0.5h);
                half3 metalRefl = albedo * (_MetalShine * metal * lerp(0.35h, 1.15h, sky));

                half3 col = diffuse * tone + metalRefl * tone + (_Glow * tone) * (0.07h + 0.93h * albedo);
                col += spec * specCol;
                col += rim * _RimColor.rgb * (0.25h + 0.75h * albedo + 0.25h * smooth);
                col = HeroContact(col, nGeo, i.positionWS);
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
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V vertDepth(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half fragDepth(V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vertDN
            #pragma fragment fragDN
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V vertDN(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 fragDN(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
