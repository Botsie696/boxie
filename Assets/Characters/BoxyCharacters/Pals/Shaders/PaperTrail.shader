// Pals: a Paper.io-style painted trail. Drawn on FaceHuggingTrail's ribbon (flat on the leg face) instead of the glow ribbon
// when the worn skin brings a trail material (CubeSkin.trailMaterial). The pattern tile (Trails/Trail_<Name>.png, 256 x 128:
// x along the trail, y across) is laid by DISTANCE travelled (uv2.x), so it stays painted on the ground like Paper.io's
// territory paint while the runner moves on. Tile alpha 0.62 = paint, 1.0 = a motif (bubbles, hearts, bolts...): motifs get
// a little twinkle and a glow at the head. The ribbon fades toward the tail and pops in with a squash at the runner.
// Same per-frame block names as Runner/TrailFX Face Ribbon (_HeadColor.. _Intensity, _Flash) so RunnerTrailFX's speed /
// boost flashes still read on it.
Shader "Pals/PaperTrail"
{
    Properties
    {
        _PatternTex ("Pattern Tile (RGBA)", 2D) = "white" {}
        _TileLength ("Tile Length (world)", Range(0.2, 6)) = 1.7
        _Opacity ("Opacity", Range(0, 1)) = 0.92
        _EdgeSoft ("Edge Softness", Range(0.01, 0.4)) = 0.08
        _TailPower ("Tail Fade Power", Range(0.2, 4)) = 0.9
        _HeadGlow ("Head Glow", Range(0, 2)) = 0.55
        _MotifGlow ("Motif Glow", Range(0, 2)) = 0.25
        _Twinkle ("Motif Twinkle", Range(0, 1)) = 0.35
        _TwinkleSpeed ("Twinkle Speed", Range(0, 12)) = 4
        _Brightness ("Brightness", Range(0.2, 2.5)) = 1.15
        [HDR] _HeadColor ("Head Colour (block)", Color) = (1, 1, 1, 1)
        [HDR] _MidColor ("Mid Colour (block)", Color) = (1, 1, 1, 1)
        [HDR] _TailColor ("Tail Colour (block)", Color) = (1, 1, 1, 0)
        _GradientTint ("Tint by the skin's trail colours", Range(0, 1)) = 0
        _Intensity ("Intensity", Range(0, 4)) = 1
        _Flash ("Flash", Range(0, 2)) = 0
        [HDR] _FlashColor ("Flash Colour", Color) = (1, 1, 1, 1)
        _CameraPull ("Pull Toward Camera", Range(0, 0.2)) = 0.02
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "PaperTrail"
            Tags { "LightMode" = "UniversalForward" }
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _PatternTex_ST;
                float _TileLength;
                half _Opacity, _EdgeSoft, _TailPower, _HeadGlow, _MotifGlow, _Twinkle, _TwinkleSpeed, _Brightness;
                half4 _HeadColor, _MidColor, _TailColor;
                half _GradientTint, _Intensity, _Flash;
                half4 _FlashColor;
                float _CameraPull;
            CBUFFER_END
            TEXTURE2D(_PatternTex); SAMPLER(sampler_PatternTex);

            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings { float4 positionCS : SV_POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float dist : TEXCOORD1; };

            Varyings Vert(Attributes input)
            {
                Varyings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                positionWS += GetWorldSpaceNormalizeViewDir(positionWS) * _CameraPull;
                o.positionCS = TransformWorldToHClip(positionWS);
                o.color = input.color;
                o.uv = input.uv;
                o.dist = input.uv2.x;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half t = saturate(i.uv.x);
                half across = abs(i.uv.y * 2.0h - 1.0h);                 // 0 centre .. 1 edge
                half edge = saturate((1.0h - across) / _EdgeSoft);       // soft paper edge

                float2 uv = float2(i.dist / _TileLength, i.uv.y);
                half4 tile = SAMPLE_TEXTURE2D(_PatternTex, sampler_PatternTex, uv);
                half motif = saturate((tile.a - 0.62h) / 0.38h);

                half3 grad = t < 0.5h ? lerp(_HeadColor.rgb, _MidColor.rgb, t * 2.0h) : lerp(_MidColor.rgb, _TailColor.rgb, t * 2.0h - 1.0h);
                half3 col = tile.rgb * lerp(half3(1, 1, 1), grad, _GradientTint);

                // motifs twinkle out of step with each other (by where they lie), brightest near the runner
                half tw = 0.5h + 0.5h * sin(_Time.y * _TwinkleSpeed + i.dist * 3.1h + i.uv.y * 5.0h);
                col *= 1.0h + motif * (_MotifGlow + _Twinkle * tw) ;
                half head = saturate(1.0h - t / 0.18h);
                col += col * head * head * _HeadGlow;
                col = col * _Brightness * _Intensity * i.color.rgb;
                col += _FlashColor.rgb * (_Flash * 0.6h * (1.0h - t));

                half fade = pow(1.0h - t, _TailPower) * i.color.a;
                half a = saturate(lerp(tile.a, 1.0h, 0.25h) * edge * fade * _Opacity);
                return half4(col * a, a);
            }
            ENDHLSL
        }
    }
}
