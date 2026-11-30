// Heroes: the block of a hero character (HeroCharacter). The totem's shading (flat camera-relative tones, a glow lift so
// bloom picks the block up, the contact rim on the rail) with painted faces instead of line designs:
//   _MainTex is a 2x2 atlas   FACE | SIDE      FACE = the face the eye is on (HeroCharacter turns _EyeFace to the face most
//                             TOP  | BACK             toward the camera of front / left / right / top), SIDE = the other
//   side faces, TOP = the head, BACK = under the cape. Tiles are painted as seen from outside: u = to the viewer's right,
//   v = toward the head (+Y); on the top face v = the running direction (+Z).  A = glow mask (drawn unshaded + emissive).
// The cube's edges get a thin bevel line (_Edge: a = strength, bright rgb lights the edge, dark rgb multiplies it down) so
// the corners keep their depth.
Shader "Heroes/HeroBody"
{
    Properties
    {
        _MainTex ("Face Atlas (FACE SIDE / TOP BACK), A = glow", 2D) = "white" {}
        _BottomColor ("Bottom Colour", Color) = (0.3, 0.3, 0.3, 1)

        [Header(Face Shading)]
        _Brightness ("Brightness", Range(0.2, 1.6)) = 1.05
        _TopShade ("Faces pointing up", Range(0, 1.5)) = 1
        _LitShade ("Lit side", Range(0, 1.2)) = 0.86
        _ShadeShade ("Shade side", Range(0, 1.2)) = 0.7
        _BottomShade ("Faces pointing down", Range(0, 1)) = 0.42
        _TopSharpness ("Top / side sharpness", Range(1, 16)) = 8

        [Header(Edges and Glow)]
        _Edge ("Edge line (rgb, a = strength)", Color) = (1, 1, 1, 0.35)
        _EdgeWidth ("Edge Width", Range(0.01, 0.08)) = 0.03
        _Glow ("Glow lift on the faces", Range(0, 0.6)) = 0.2
        _GlowTint ("Glow tint", Color) = (1, 0.86, 0.45, 1)
        _Emission ("Glow mask brightness", Range(0, 6)) = 1.6
        [HideInInspector] _EyeFace ("Eye face (object normal, set by HeroCharacter)", Vector) = (0, 0, 1, 0)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST;
            half4 _BottomColor, _Edge, _GlowTint;
            half _Brightness, _TopShade, _LitShade, _ShadeShade, _BottomShade, _TopSharpness;
            half _EdgeWidth, _Glow, _Emission;
            float4 _EyeFace;
        CBUFFER_END
        #include "HeroShading.hlsl"
        ENDHLSL

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 local      : TEXCOORD0;
                float3 normalOS   : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.local = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 no = normalize(i.normalOS);
                float3 ao = abs(no);
                float3 d = i.local;
                bool eyeFace = dot(no, _EyeFace.xyz) > 0.7;

                // As seen from outside: u to the viewer's right, v toward the head (top face: the running direction).
                float3 upAxis = ao.y > 0.7 ? float3(0, 0, 1) : float3(0, 1, 0);
                float3 right = normalize(cross(no, upAxis));
                float2 uv = float2(dot(d, right), dot(d, upAxis)) + 0.5;
                float2 tile = eyeFace ? float2(0, 0.5)
                            : ao.y > 0.7 ? float2(0, 0)
                            : no.z < -0.7 ? float2(0.5, 0)
                            : float2(0.5, 0.5);
                float2 auv = clamp(uv, 0.006, 0.994) * 0.5 + tile;
                half4 tex = SAMPLE_TEXTURE2D_GRAD(_MainTex, sampler_MainTex, auv, ddx(uv * 0.5), ddy(uv * 0.5));
                if (ao.y > 0.7 && no.y < 0) tex = half4(_BottomColor.rgb, 0);
                half3 col = tex.rgb;

                // Bevel line along the cube's edges.
                float3 e = 0.5 - abs(d);
                float edgeD = min(min(max(e.x, e.y), max(e.y, e.z)), max(e.x, e.z));
                float aa = fwidth(edgeD) + 1e-4;
                half edgeLine = 1.0 - smoothstep(_EdgeWidth * 0.6 - aa, _EdgeWidth + aa, edgeD);
                half3 edgeCol = (_Edge.r + _Edge.g + _Edge.b) > 1.5 ? saturate(col * 1.25 + _Edge.rgb * 0.22) : col * _Edge.rgb;
                col = lerp(col, edgeCol, edgeLine * _Edge.a);

                float3 n = normalize(i.normalWS);
                half tone = HeroTone(n, _TopShade, _LitShade, _ShadeShade, _BottomShade, _TopSharpness, 0.05) * _Brightness;
                half3 lit = col * tone + _Glow * tone * _GlowTint.rgb * (0.35 + 0.65 * col);
                // Glow mask: its own colour, unshaded, pushed over 1 for bloom.
                lit = lerp(lit, col * (1.0 + _Emission), tex.a * (1.0 - edgeLine * _Edge.a));
                lit = HeroContact(lit, n, i.positionWS);
                return half4(lit, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0
            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; };
            V vertShadow(A v)
            {
                V o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }
            half4 fragShadow(V i) : SV_Target { return 0; }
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
            half fragDepth(V i) : SV_Target { return i.positionCS.z; }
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
            half4 fragDN(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
