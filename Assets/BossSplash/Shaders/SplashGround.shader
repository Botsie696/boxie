// BOSS GAMES splash: the night board the logo is drawn on. A floor of dark blocks (rows like the rail, a soft lip on
// each far edge, faint gaps that fade out where the tiles get small), a stage glow round the logo and a coloured pool
// under each letter as it is drawn (_Pools), soft shadows under the characters (_Shadows), the pit inside the O that the
// Totem dives into (_Hole), a few twinkling lights far out on the board, violet mist toward the horizon.
// Rig-local coordinates: _SplashOrigin (set by BossSplash) is the logo's centre; block centres sit on whole numbers.
Shader "BossSplash/Ground"
{
    Properties
    {
        _Near ("Board near the logo", Color) = (0.09, 0.11, 0.27, 1)
        _Far ("Board far away", Color) = (0.04, 0.06, 0.15, 1)
        _Gap ("Tile gaps", Color) = (0.02, 0.03, 0.1, 1)
        _Mist ("Mist toward the horizon", Color) = (0.18, 0.14, 0.41, 1)
        _Bg ("Background", Color) = (0.02, 0.04, 0.09, 1)
        _HoleColor ("Pit glow", Color) = (1, 0.83, 0.35, 1)
        _Hole ("Pit (xz centre, half size)", Vector) = (0, 0, 1.5, 2.5)
        _HoleAmt ("Pit open", Range(0, 1)) = 0
        _HoleGlow ("Pit glow", Range(0, 3)) = 0
        _Reveal ("Lights up", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry-10" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Near, _Far, _Gap, _Mist, _Bg, _HoleColor;
                float4 _Hole;
                float _HoleAmt, _HoleGlow, _Reveal;
            CBUFFER_END
            float4 _SplashOrigin;
            float _SplashTime;
            float4 _Pools[5];      // xy = rig-local xz centre, z = radius, w = strength (colours already linear)
            float4 _PoolCols[5];
            float4 _Shadows[4];    // xy = centre, z = radius, w = strength

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(i.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                return o;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 g = i.positionWS.xz - _SplashOrigin.xz;
                float2 id = floor(g + 0.5);
                float2 f = g - id;                       // -0.5..0.5 across the tile
                float h = Hash(id);

                // the board: lifted round the logo (an ellipse), dark far away; each tile a touch different
                float2 e = g / float2(16.0, 10.0);
                float nearLogo = exp(-dot(e, e) * 1.1);
                half3 col = lerp(_Far.rgb, _Near.rgb, nearLogo);
                col *= 0.90 + 0.18 * h;

                // tile gaps and a lit lip on each far edge; both fade where tiles get tiny (no shimmer at the horizon)
                float px = max(fwidth(g.x), fwidth(g.y));
                float gridVis = saturate(1.6 - px * 5.0);
                float edge = max(abs(f.x), abs(f.y));
                float w = px * 1.2 + 1e-4;
                float gap = smoothstep(0.455 - w, 0.455 + w, edge) * gridVis;
                col += _Near.rgb * (smoothstep(0.28, 0.45, f.y) * (1.0 - gap) * 0.14 * gridVis);
                col = lerp(col, _Gap.rgb, gap * (0.6 + 0.4 * nearLogo));

                // stage glow + a pool of colour under each letter
                [unroll] for (int k = 0; k < 5; k++)
                {
                    float2 d = (g - _Pools[k].xy) / max(0.01, _Pools[k].z);
                    col += _PoolCols[k].rgb * (_Pools[k].w * exp(-dot(d, d) * 2.0));
                }

                // a few lights far out on the board, twinkling
                float lamp = step(0.968, h);
                float ph = frac(Hash(id + 17.1) + _SplashTime * (0.3 + 0.6 * Hash(id + 3.7)));
                float blink = pow(saturate(sin(ph * 6.2831853) * 0.5 + 0.5), 6.0);
                half3 tint = lerp(half3(0.45, 0.85, 1.0), half3(1.0, 0.55, 0.85), Hash(id + 9.2));
                col += tint * (lamp * exp(-dot(f, f) * 70.0) * blink * 0.9 * (1.0 - nearLogo * 0.8) * gridVis);

                // soft shadows under the characters
                [unroll] for (int s = 0; s < 4; s++)
                {
                    float2 d = (g - _Shadows[s].xy) / max(0.01, _Shadows[s].z);
                    col *= 1.0 - _Shadows[s].w * exp(-dot(d, d) * 2.5);
                }

                // the pit inside the O: dark, warming up from its rim when the Totem bursts out
                float2 hq = abs(g - _Hole.xy) - _Hole.zw;
                float hd = max(hq.x, hq.y);                     // < 0 inside
                float inside = 1.0 - smoothstep(-0.03, 0.03, hd);
                half3 pit = _Bg.rgb * 0.5 + _HoleColor.rgb * (0.22 * _HoleGlow * smoothstep(-1.4, 0.0, hd));
                col = lerp(col, pit, inside * _HoleAmt);
                col += _HoleColor.rgb * (_HoleGlow * 0.5 * exp(-abs(hd) * 5.0) * _HoleAmt);

                // violet mist toward the horizon (the top of the screen), darker right under the camera
                float far = saturate((g.y - 6.0) / 42.0);
                col = lerp(col, _Mist.rgb, far * far * 0.9);
                col *= 1.0 - saturate((-g.y - 9.0) / 22.0) * 0.45;

                col = lerp(_Bg.rgb, col, _Reveal);
                return half4(col, 1);
            }
            ENDHLSL
        }
    }
}
