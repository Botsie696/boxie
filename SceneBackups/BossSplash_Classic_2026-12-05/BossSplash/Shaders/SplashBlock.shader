// BOSS GAMES splash: the blocks the characters lay down as they draw the letters (and the confetti cubes the Totem
// throws up). A toy block in flat faces like the game's rail - top lit, front a little darker, sides tinted toward the
// night's violet, a soft lit bevel on every edge - plus a white flash as a block pops up and the sheen that runs over the
// finished logo (_SplashSheen, rig-local x; set globally by BossSplash with _SplashOrigin).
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _Shade;
                half _Flash;
            CBUFFER_END
            float4 _SplashOrigin;
            float _SplashSheen;

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionOS : TEXCOORD0;
                float3 normalOS : TEXCOORD1;
                float3 positionWS : TEXCOORD2;
                float3 normalWS : TEXCOORD3;
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.positionOS = i.positionOS.xyz;
                o.normalOS = i.normalOS;
                o.normalWS = TransformObjectToWorldNormal(i.normalOS);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                float3 p = i.positionOS;                       // the unit cube: -0.5..0.5
                float3 an = abs(i.normalOS);
                float2 f = an.x > 0.5 ? p.yz : (an.y > 0.5 ? p.xz : p.xy);   // where on its face
                float2 af = abs(f);
                float toEdge = 0.5 - max(af.x, af.y);
                float bevel = 1.0 - smoothstep(0.0, 0.09, toEdge);

                half3 c = _Color.rgb;
                half3 top = lerp(c, half3(1, 1, 1), 0.16);
                half3 front = c * 0.80;
                half3 back = lerp(c * 0.55, _Shade.rgb, 0.35);
                half3 side = lerp(c * 0.60, _Shade.rgb, 0.30);
                half3 under = lerp(c * 0.35, _Shade.rgb, 0.55);

                // blend by how the face points in the world (spinning confetti shades the same way)
                float wTop = saturate(n.y), wUnder = saturate(-n.y), wFront = saturate(-n.z), wBack = saturate(n.z), wSide = abs(n.x);
                half3 col = (top * wTop + under * wUnder + front * wFront + back * wBack + side * wSide)
                          / max(1e-3, wTop + wUnder + wFront + wBack + wSide);

                // the walls darken toward the ground, the top glows a touch in the middle
                float vert = saturate(p.y + 0.5);
                col *= lerp(1.0, lerp(0.72, 1.0, vert), 1.0 - wTop);
                col *= 1.0 + wTop * 0.08 * (1.0 - saturate(length(f) * 2.0));
                // a lit bevel: strong on the top, faint on the walls
                col = lerp(col, lerp(c, half3(1, 1, 1), 0.55), bevel * (0.18 + 0.42 * wTop));

                // the sheen: a diagonal band that runs left to right over the finished logo
                float lx = (i.positionWS.x - _SplashOrigin.x) + (i.positionWS.z - _SplashOrigin.z) * 0.55;
                float sh = exp(-pow((lx - _SplashSheen) / 0.85, 2.0));
                col = lerp(col, half3(1, 1, 1), sh * (0.25 + 0.30 * wTop));

                col = lerp(col, half3(1, 1, 1), _Flash);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
