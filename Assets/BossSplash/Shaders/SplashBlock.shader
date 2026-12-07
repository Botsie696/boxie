// BOSS GAMES splash: the blocks the characters lay down as they draw the letters (and the confetti cubes the Totem
// throws up). A candy toy block in flat faces like the game's rail - top lit, front a little darker, sides tinted toward
// the night's violet, a soft round bevel on every edge and a little gloss dot on the top - plus a white flash as a block
// pops up and the sheen that runs over the finished logo (_SplashSheen, rig-local x; set globally by BossSplash with
// _SplashOrigin). GPU-instanced: colour and flash come per block from a MaterialPropertyBlock, so the whole logo and the
// confetti draw in a handful of calls.
Shader "BossSplash/Block"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.8, 0.2, 1)
        _Flash ("Flash (white)", Range(0, 1)) = 0
        _Shade ("Shade tint", Color) = (0.23, 0.14, 0.44, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Shade;
            CBUFFER_END
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
                UNITY_DEFINE_INSTANCED_PROP(float, _Flash)
            UNITY_INSTANCING_BUFFER_END(Props)
            float4 _SplashOrigin;
            float _SplashSheen;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = i.positionOS.xyz;
                o.normalOS = i.normalOS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half3 c = (half3)UNITY_ACCESS_INSTANCED_PROP(Props, _Color).rgb;
                half flash = (half)UNITY_ACCESS_INSTANCED_PROP(Props, _Flash);

                float3 n = normalize(i.normalWS);
                float3 p = i.positionOS;                       // the unit cube: -0.5..0.5
                float3 an = abs(i.normalOS);
                float2 f = an.x > 0.5 ? p.yz : (an.y > 0.5 ? p.xz : p.xy);   // where on its face
                float2 af = abs(f);
                float toEdge = 0.5 - max(af.x, af.y);
                float bevel = 1.0 - smoothstep(0.0, 0.15, toEdge);   // wide and soft: the edges read rounded

                half3 top = lerp(c, half3(1, 1, 1), 0.14);
                half3 front = c * 0.85;
                half3 back = lerp(c * 0.60, _Shade.rgb, 0.30);
                half3 side = lerp(c * 0.66, _Shade.rgb, 0.26);
                half3 under = lerp(c * 0.40, _Shade.rgb, 0.50);

                // blend by how the face points in the world (spinning confetti shades the same way)
                float wTop = saturate(n.y), wUnder = saturate(-n.y), wFront = saturate(-n.z), wBack = saturate(n.z), wSide = abs(n.x);
                half3 col = (top * wTop + under * wUnder + front * wFront + back * wBack + side * wSide)
                          / max(1e-3, wTop + wUnder + wFront + wBack + wSide);

                // the walls darken toward the ground, the top swells a touch in the middle (a pillow)
                float vert = saturate(p.y + 0.5);
                col *= lerp(1.0, lerp(0.76, 1.0, vert), 1.0 - wTop);
                col *= 1.0 + wTop * 0.10 * (1.0 - saturate(length(f) * 2.0));
                // a lit round bevel: strong on the top, faint on the walls
                col = lerp(col, lerp(c, half3(1, 1, 1), 0.5), bevel * bevel * (0.14 + 0.40 * wTop));
                // a gloss dot toward the top's upper-left corner (as the camera sees it), like a sweet
                float2 g = (f - float2(-0.19, 0.17)) * float2(1.0, 1.35);
                col = lerp(col, half3(1, 1, 1), exp(-dot(g, g) * 70.0) * 0.6 * wTop);

                // the sheen: a diagonal band that runs left to right over the finished logo
                float lx = (i.positionWS.x - _SplashOrigin.x) + (i.positionWS.z - _SplashOrigin.z) * 0.55;
                float sh = exp(-pow((lx - _SplashSheen) / 0.85, 2.0));
                col = lerp(col, half3(1, 1, 1), sh * (0.25 + 0.30 * wTop));

                col = lerp(col, half3(1, 1, 1), flash);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
