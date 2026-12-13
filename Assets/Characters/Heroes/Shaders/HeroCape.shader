// Heroes: a hero's cloth (HeroCloth builds and simulates the mesh: capes, scarves, ribbons). The totem cape's flat two-sided
// shading (DepthCues37/RunnerCape) with a design per character, all from the cloth's uv (x across, y 0 at the shoulders .. 1
// at the hem) - no textures:
//   _Pattern  0 plain  1 bands across  2 stripes down  3 emblem disc  4 chevrons  5 checks  6 dots  7 diagonal slash
//             8 flames rising from the hem  9 stars  10 ring emblem  11 lightning bolt
//   _HemShape 0 straight  1 torn  2 swallowtail  3 point  4 scallops      (cut out of the hem with alpha clip)
// _Glow lifts the pattern colour over 1 (neon trims pick up bloom).
Shader "Heroes/HeroCape"
{
    Properties
    {
        _OuterColor ("Outside", Color) = (0.98, 0.95, 0.88, 1)
        _OuterColor2 ("Outside at the hem (gradient)", Color) = (0.98, 0.95, 0.88, 1)
        _LiningColor ("Lining", Color) = (0.93, 0.42, 0.34, 1)
        _PatternColor ("Pattern", Color) = (0.2, 0.2, 0.2, 1)
        _HemColor ("Hem Band", Color) = (0.93, 0.42, 0.34, 1)
        _HemWidth ("Hem Band Width", Range(0, 0.4)) = 0.1
        _CollarColor ("Collar Band", Color) = (1, 1, 1, 1)
        _CollarWidth ("Collar Band Width", Range(0, 0.4)) = 0
        [IntRange] _Pattern ("Pattern", Range(0, 11)) = 0
        _PatternScale ("Pattern Scale", Range(0.5, 12)) = 4
        _PatternSize ("Pattern Size", Range(0.02, 0.9)) = 0.5
        [IntRange] _HemShape ("Hem Shape", Range(0, 4)) = 0
        _HemDepth ("Hem Cut Depth", Range(0, 0.5)) = 0.18
        _Glow ("Pattern glow", Range(0, 4)) = 0
        _TopShade ("Facing up", Range(0, 1.5)) = 1
        _LitShade ("Lit side", Range(0, 1)) = 0.78
        _ShadeShade ("Shade side", Range(0, 1)) = 0.56
        _BottomShade ("Facing down", Range(0, 1)) = 0.4
        _ShoulderShade ("Shade at the shoulders", Range(0, 1)) = 0.3
        _Brightness ("Brightness", Range(0.2, 1.6)) = 1.05
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
            half4 _OuterColor, _OuterColor2, _LiningColor, _PatternColor, _HemColor, _CollarColor;
            half _HemWidth, _CollarWidth, _Pattern, _PatternScale, _PatternSize, _HemShape, _HemDepth, _Glow;
            half _TopShade, _LitShade, _ShadeShade, _BottomShade, _ShoulderShade, _Brightness;
        CBUFFER_END
        float4 _DCPlayer;   // x = +1 the camera's right side is lit, -1 the left (DepthCueController)
        #include "Assets/Characters/Heroes/Shaders/ShadeUp.hlsl"

        float HeroHash(float x) { return frac(sin(x * 127.1) * 43758.5453); }

        // Where the cloth ends for this column (uv.y past it is cut away).
        float HemEdge(float2 uv)
        {
            float x = uv.x;
            if (_HemShape < 0.5) return 1.0;
            if (_HemShape < 1.5)
            {
                float k = x * 7.0;
                float c = floor(k), f = frac(k);
                return 1.0 - _HemDepth * (0.15 + 0.85 * lerp(HeroHash(c), HeroHash(c + 1.0), f * f));
            }
            if (_HemShape < 2.5) return 1.0 - _HemDepth * (1.0 - abs(x * 2.0 - 1.0));
            if (_HemShape < 3.5) return 1.0 - _HemDepth * abs(x * 2.0 - 1.0);
            return 1.0 - _HemDepth * (1.0 - abs(sin(x * 3.14159 * 3.0)));
        }

        float HeroStar(float2 p, float r)
        {
            float a = atan2(p.x, p.y), l = length(p);
            float k = cos(floor(0.5 + a / 1.2566) * 1.2566 - a) * l;
            return k - r * 0.55 + (l - r) * 0.35;
        }

        // 0..1: how much of the pattern colour is at this point.
        half PatternMask(float2 uv)
        {
            float aa = max(fwidth(uv.y), fwidth(uv.x)) * 1.5 + 1e-4;
            if (_Pattern < 0.5) return 0;
            if (_Pattern < 1.5) { float f = abs(frac(uv.y * _PatternScale) - 0.5); return smoothstep(aa * _PatternScale, 0.0, f - _PatternSize * 0.5); }
            if (_Pattern < 2.5) { float f = abs(frac(uv.x * _PatternScale + 0.5) - 0.5); return smoothstep(aa * _PatternScale, 0.0, f - _PatternSize * 0.5); }
            if (_Pattern < 3.5) return smoothstep(aa, 0.0, length((uv - float2(0.5, 0.45)) * float2(1.0, 1.25)) - _PatternSize * 0.5);
            if (_Pattern < 4.5) { float f = abs(frac((uv.y + abs(uv.x - 0.5) * 0.9) * _PatternScale) - 0.5); return smoothstep(aa * _PatternScale, 0.0, f - _PatternSize * 0.5); }
            if (_Pattern < 5.5) { float2 c = floor(uv * float2(_PatternScale, _PatternScale * 1.25)); return fmod(c.x + c.y, 2.0); }
            if (_Pattern < 6.5)
            {
                float2 g = uv * float2(_PatternScale, _PatternScale * 1.25);
                g.x += fmod(floor(g.y), 2.0) * 0.5;
                return smoothstep(aa * _PatternScale, 0.0, length(frac(g) - 0.5) - _PatternSize * 0.5);
            }
            if (_Pattern < 7.5) { float f = abs((uv.x - 0.5) * 0.8 + (uv.y - 0.5)); return smoothstep(aa, 0.0, f - _PatternSize * 0.25); }
            if (_Pattern < 8.5)
            {
                float h = 0.55 + 0.25 * sin(uv.x * _PatternScale * 6.283) + 0.2 * sin(uv.x * _PatternScale * 13.7 + 1.3);
                return smoothstep(aa * 2.0, 0.0, (1.0 - uv.y) - _PatternSize * h);
            }
            if (_Pattern < 9.5)
            {
                float2 g = uv * float2(_PatternScale, _PatternScale * 1.25);
                g.x += fmod(floor(g.y), 2.0) * 0.5;
                return smoothstep(aa * _PatternScale, 0.0, HeroStar(frac(g) - 0.5, _PatternSize * 0.5));
            }
            if (_Pattern < 10.5)
            {
                float l = length((uv - float2(0.5, 0.45)) * float2(1.0, 1.25));
                return smoothstep(aa, 0.0, abs(l - _PatternSize * 0.5) - _PatternSize * 0.13);
            }
            // lightning bolt
            float2 p = (uv - float2(0.5, 0.45)) / max(_PatternSize, 0.05);
            float x0 = p.y > 0.0 ? 0.18 - p.y * 0.55 : -0.18 - p.y * 0.55;
            float bolt = abs(p.x - x0) - 0.17;
            float bar = max(abs(p.y) - 0.09, abs(p.x) - 0.36);
            return smoothstep(aa * 2.0, 0.0, max(min(bolt, bar), abs(p.y) - 0.55));
        }
        ENDHLSL

        Pass
        {
            Name "Cape"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float edge = HemEdge(i.uv);
                clip(edge - i.uv.y);
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                half3 col;
                half glow = 0;
                if (front)
                {
                    col = lerp(_OuterColor.rgb, _OuterColor2.rgb, smoothstep(0.25, 1.0, i.uv.y));
                    half m = PatternMask(i.uv) * _PatternColor.a;
                    col = lerp(col, _PatternColor.rgb, m);
                    glow = m * _Glow;
                    half hem = step(edge - _HemWidth, i.uv.y) * step(0.001, _HemWidth);
                    col = lerp(col, _HemColor.rgb, hem);
                    glow *= 1.0 - hem;
                    col = lerp(col, _CollarColor.rgb, step(i.uv.y, _CollarWidth));
                }
                else col = _LiningColor.rgb;

                float3 upAxis = ShadeUp();   // world up; the ridden face's normal on a curve level
                float side = ShadeSideOf(n, upAxis) * (_DCPlayer.x < 0 ? -1.0 : 1.0);
                half sideTone = lerp(_ShadeShade, _LitShade, smoothstep(-0.35, 0.35, side));
                float ny = dot(n, upAxis);
                half up = smoothstep(0.2, 0.9, ny);
                half down = smoothstep(0.2, 0.9, -ny);
                half tone = lerp(lerp(sideTone, _TopShade, up), _BottomShade, down);
                tone *= 1.0 - _ShoulderShade * (1.0 - smoothstep(0.0, 0.35, i.uv.y));
                return half4(col * tone * _Brightness * (1.0 + glow), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            struct A { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            V vertDepth(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half fragDepth(V i) : SV_Target { clip(HemEdge(i.uv) - i.uv.y); return i.positionCS.z; }
            ENDHLSL
        }
    }
    FallBack Off
}
