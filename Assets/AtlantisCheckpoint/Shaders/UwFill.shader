// "Atlantis": the water line of the arrival. While the look wipe runs in its RISING FILL mode (_LTWipe.w = 2: the level
// fills the screen from the bottom like water - LookTransitionDirector.RisingFill), this full-screen overlay draws the
// surface on the wipe's edge: a bright wobbling meniscus with foam, a band of light refracted just under it, bubbles
// boiling up under the line and glints on it. Everything else is the looks' own wipe. Nothing draws outside the fill.
Shader "AtlantisCheckpoint/Fill"
{
    Properties
    {
        _Foam ("Foam colour", Color) = (0.85, 0.97, 1, 1)
        _Band ("Light band under the line", Color) = (0.3, 0.75, 0.85, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+200" "IgnoreProjector" = "True" }
        Pass
        {
            Name "UwFill"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest Always
            Cull Off
            Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/AtlantisCheckpoint/Shaders/UwCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Foam, _Band;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float2 p = v.uv * 2.0 - 1.0;
                #if UNITY_REVERSED_Z
                    o.positionCS = float4(p, 1.0 - 1e-6, 1.0);
                #else
                    o.positionCS = float4(p, 1e-6, 1.0);
                #endif
                o.uv = v.uv;
                #if UNITY_UV_STARTS_AT_TOP
                    if (_ProjectionParams.x < 0) o.uv.y = 1.0 - o.uv.y;
                #endif
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                if (_LTWipe.w < 1.5 || _LTWipe.x < -0.2 || _LTWipe.x > 1.2) return 0;
                float t = _LTWipe.z;
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float y = i.uv.y - LTFillWave(i.uv.x, t);
                float d = y - _LTWipe.x;                       // > 0 above the water line
                float aa = max(fwidth(y), 1e-5) * 1.5;
                half4 o = 0;
                // the band of light refracted just under the surface, and a faint dark line below it
                half band = (half)(smoothstep(-0.07, 0.0, d) * (1.0 - smoothstep(-0.004, 0.0, d)));
                o.rgb += (half3)_Band.rgb * band * 0.35h;
                o.a += band * 0.18h;
                // bubbles boiling up under the line
                float2 g = float2(i.uv.x * A, d) * float2(55.0, 55.0);
                g.y -= t * 2.2;
                float2 gi = floor(g);
                float gh = PixHash2(gi + 3.0);
                float2 gq = frac(g) - 0.5 - (float2(PixHash2(gi + 1.1), PixHash2(gi + 7.3)) - 0.5) * 0.5;
                float br = 0.12 + 0.18 * PixHash2(gi + 9.9);
                half bub = SrLine(length(gq) - br, 0.05, 0.04) * (gh > 0.78 ? 1.0h : 0.0h) * (half)(smoothstep(-0.12, -0.01, d) * (1.0 - smoothstep(-0.005, 0.0, d)));
                o.rgb += (half3)_Foam.rgb * bub * 0.8h;
                o.a += bub * 0.6h;
                // the meniscus: a bright wobbling line with foam lumps, glints sliding along it
                float foam = SrNoise2(float2(i.uv.x * 60.0 + t * 1.5, t * 0.7));
                half meniscus = SrLine(d - 0.003, 0.003 + 0.004 * foam, aa);
                half glint = (half)step(0.86, SrNoise2(float2(i.uv.x * 30.0 - t * 2.0, 3.0))) * meniscus;
                half3 lc = lerp((half3)_Foam.rgb, half3(1, 1, 1), glint);
                o.rgb = lerp(o.rgb, lc, meniscus);
                o.a = max(o.a, meniscus);
                // spray just above the line
                float2 s = float2(i.uv.x * A, d) * 140.0 + float2(0.0, -t * 6.0);
                float2 si = floor(s);
                half spray = SrFill(length(frac(s) - 0.5) - 0.12, 0.08) * (PixHash2(si + 17.0) > 0.93 ? 1.0h : 0.0h) * (half)(1.0 - smoothstep(0.0, 0.03, d)) * (half)step(0.0, d);
                o.rgb += (half3)_Foam.rgb * spray * 0.6h;
                o.a = max(o.a, spray * 0.6h);
                return o;
            }
            ENDHLSL
        }
    }
}
