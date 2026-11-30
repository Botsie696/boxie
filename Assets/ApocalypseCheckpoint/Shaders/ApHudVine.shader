// "Apocalypse": creepers hanging from the game HUD's pills (score, pause, coins, diamonds) while the runner is in the
// level. A RawImage child of each pill (ApocalypseController.ScanHud): uv = hundredths of the reference pixels, x across,
// y from -height (bottom) to 0 (where the creeper hangs from). Same painted leaves as the creepers on the legs.
Shader "ApocalypseCheckpoint/HudVine"
{
    Properties
    {
        [PerRendererData] _MainTex ("Texture", 2D) = "white" {}
        _Scale ("Leaf size", Float) = 1.6
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Stencil { Ref [_Stencil] Comp [_StencilComp] Pass [_StencilOp] ReadMask [_StencilReadMask] WriteMask [_StencilWriteMask] }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/ApocalypseCheckpoint/Shaders/ApCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Scale;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };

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
                float seed = floor(i.uv.x / 37.0 + 0.5) * 1.37 + 2.0;
                float2 q = float2(i.uv.x, -i.uv.y);
                // a slow sway, more toward the tips
                q.x += 0.03 * sin(_Time.y * 1.1 + seed * 3.0) * q.y * q.y * 1.6;
                float sc = max(_Scale, 0.05);
                float aa = max(fwidth(q.y), 1e-4) / sc;
                float leafId; half stem;
                float len = 0.55 + 1.0 * frac(seed * 0.37);
                // the bushy top is lifted mostly above the pill: a thin fringe on its rim, strands hanging past it
                float2 qc = float2(q.x, q.y + 0.2 * sc) / sc;
                half cov = ApCreeper(qc, len / sc + 0.2, seed, aa, leafId, stem) * (half)step(0.0, q.y);
                half3 c = ApLeafCol(q / sc * 0.9 + seed * 3.0, (half)(0.45 + 0.55 * leafId - saturate(q.y) * 0.2));
                c = lerp(c, NlHex(26, 60, 44), stem);
                #ifdef UNITY_COLORSPACE_GAMMA
                    c = LinearToSRGB(c);
                #endif
                return half4(c, cov * i.color.a);
            }
            ENDHLSL
        }
    }
}
