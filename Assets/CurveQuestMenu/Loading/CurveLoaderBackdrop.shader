// The quest loading screen's sky (CurveLoader): a quad filling the loader camera's view - the game's night gradient
// (Crimson indigo -> plum, tinted by the quest's own colour), a soft glow under the ring and a few faint squares drifting
// up (the game's cubes, far away). One draw, no textures, no keywords.
Shader "CurveLoader/Backdrop"
{
    Properties
    {
        _TopCol ("Top", Color) = (0.1, 0.075, 0.24, 1)
        _BottomCol ("Bottom", Color) = (0.22, 0.1, 0.3, 1)
        _GlowCol ("Glow", Color) = (0.5, 0.12, 0.3, 1)
        _GlowPos ("Glow centre (uv)", Vector) = (0.5, 0.56, 0, 0)
        _GlowSize ("Glow size", Float) = 0.42
        _SquareCol ("Squares (rgb, a = strength)", Color) = (0.75, 0.6, 1, 0.12)
        _Aspect ("Aspect (w / h)", Float) = 0.5
        _T ("Time (unscaled, set by CurveLoader)", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Background" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopCol, _BottomCol, _GlowCol, _SquareCol;
                float4 _GlowPos;
                float _GlowSize, _Aspect, _T;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes a)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(a.positionOS.xyz);
                o.uv = a.uv;
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // one layer of drifting squares: cells, a square in about half of them, slowly turning
            float Squares(float2 uv, float cells, float speed, float seed)
            {
                float2 q = float2(uv.x * _Aspect, uv.y - _T * speed) * cells;
                float2 c = floor(q);
                float2 f = frac(q) - 0.5;
                float h = Hash(c + seed);
                if (h < 0.5) return 0.0;
                float2 off = (float2(Hash(c + seed + 3.1), Hash(c + seed + 7.7)) - 0.5) * 0.36;
                float a = (Hash(c + seed + 1.3) - 0.5) * 1.2 + _T * (h - 0.75) * 0.8;
                float2 r = f - off;
                float cs = cos(a), sn = sin(a);
                r = float2(cs * r.x - sn * r.y, sn * r.x + cs * r.y);
                float size = 0.09 + 0.09 * Hash(c + seed + 5.5);
                float d = max(abs(r.x), abs(r.y)) - size;
                float w = 0.012;
                float fill = 1.0 - smoothstep(-w, w, d);
                float rim = 1.0 - smoothstep(0.0, w * 1.6, abs(d + w));
                return fill * 0.3 + rim * 0.7;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 uv = i.uv;
                half3 col = lerp(_BottomCol.rgb, _TopCol.rgb, smoothstep(0.0, 1.0, uv.y));
                float2 g = (uv - _GlowPos.xy) * float2(_Aspect, 1.0);
                col += _GlowCol.rgb * exp(-dot(g, g) / max(1e-4, _GlowSize * _GlowSize));
                float s = Squares(uv, 3.2, 0.035, 0.0) + 0.55 * Squares(uv, 6.0, 0.02, 17.0);
                col += _SquareCol.rgb * _SquareCol.a * s;
                float2 v = uv - 0.5;
                col *= 1.0 - dot(v * float2(1.0, 0.8), v * float2(1.0, 0.8)) * 0.9;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
