// Curve level: the one continuous curved leg (a square beam with rounded bends), in level 2 (Crimson)'s tones.
//   uv.x  0..1 across the face (the pale rim runs along both long edges of every face)
//   uv.y  distance along the track centre line (fade in ahead / out behind, distance tint)
Shader "CurveLevel/Beam"
{
    Properties
    {
        _TopColor ("Top", Color) = (0.92, 0.09, 0.30, 1)
        _LeftColor ("Left Side", Color) = (0.54, 0.14, 0.31, 1)
        _RightColor ("Right Side", Color) = (0.78, 0.10, 0.30, 1)
        _BottomColor ("Bottom", Color) = (0.31, 0.16, 0.29, 1)
        _SideSoftness ("Side Softness (round the bends)", Range(0, 1)) = 0.35
        _TopSharpness ("Top Sharpness", Range(1, 16)) = 6
        _EdgeColor ("Rim Colour", Color) = (0.62, 0.52, 0.78, 1)
        _EdgeStrength ("Rim Strength", Range(0, 1)) = 0.5
        _EdgeWidth ("Rim Width (units)", Range(0.002, 0.2)) = 0.03
        _SeamColor ("Corner Seam Colour", Color) = (0.06, 0.03, 0.08, 1)
        _SeamStrength ("Corner Seam Strength", Range(0, 1)) = 0
        _SeamWidth ("Corner Seam Width (units)", Range(0.005, 0.15)) = 0.045
        _FaceContrast ("Face Contrast (after the pattern)", Range(0, 1)) = 0
        _LitSideA ("Lit: side facing +x+z", Range(0, 1)) = 0.84
        _LitSideB ("Lit: side facing -x-z", Range(0, 1)) = 0.66
        _LitBottom ("Lit: bottom", Range(0, 1)) = 0.48
        _AheadDim ("Dimmer this far ahead (share)", Range(0, 1)) = 0.18
        _AheadDimDistance ("Dim Distance", Float) = 40
        _TravelledColor ("Travelled Tint", Color) = (0.84, 0.80, 0.90, 1)
        _TravelledBlend ("Travelled Blend Length", Float) = 3
        _Grain ("Grain", Range(0, 0.2)) = 0.06
        _GrainScale ("Grain Scale", Float) = 9
        [KeywordEnum(None, Sprinkle, Stripe, Blocks, Paper, Studs)] _Pat ("World Pattern", Float) = 0
        _PatA ("Pattern Colour A", Color) = (1, 1, 1, 1)
        _PatB ("Pattern Colour B", Color) = (1, 0.8, 0.2, 1)
        _PatC ("Pattern Colour C", Color) = (0.3, 0.8, 1, 1)
        _PatD ("Pattern Colour D", Color) = (0.5, 1, 0.4, 1)
        _PatScale ("Pattern Scale", Float) = 1
        _PatGlow ("Pattern Glow (HDR boost)", Range(0, 4)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "CurveCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _TopColor, _LeftColor, _RightColor, _BottomColor, _EdgeColor, _TravelledColor, _SeamColor;
            half4 _PatA, _PatB, _PatC, _PatD;
            half _SideSoftness, _TopSharpness, _EdgeStrength, _EdgeWidth, _AheadDim, _Grain, _PatGlow;
            half _SeamStrength, _SeamWidth, _FaceContrast, _LitSideA, _LitSideB, _LitBottom;
            float _AheadDimDistance, _TravelledBlend, _GrainScale, _PatScale;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "CurveBeam"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _PAT_NONE _PAT_SPRINKLE _PAT_STRIPE _PAT_BLOCKS _PAT_PAPER _PAT_STUDS

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 positionWS : TEXCOORD0; float3 normalWS : TEXCOORD1; float2 uv : TEXCOORD2; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.uv = v.uv;
                return o;
            }

            float CurveHash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Hash2(float2 p)
            {
                float3 q = frac(float3(p.xyx) * 0.1031);
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            half3 PatPick(float h)
            {
                return h < 0.25 ? _PatA.rgb : h < 0.5 ? _PatB.rgb : h < 0.75 ? _PatC.rgb : _PatD.rgb;
            }

            // which face of the square beam (0 top, 1 right, 2 bottom, 3 left - from the normal, round the bends too)
            float FaceId(float3 n)
            {
                float3 a = abs(n);
                return a.y > max(a.x, a.z) ? (n.y > 0 ? 0 : 2) : (dot(n, float3(1, 0, 1)) > 0 ? 1 : 3);
            }

            // the world's print on the beam: uv.x across a face (0..1 = one unit), uv.y along the track (units)
            half3 WorldPattern(half3 col, float3 n, float2 uv, out half glow)
            {
                glow = 0;
            #if defined(_PAT_SPRINKLE)
                // icing on top, sprinkles scattered over it (little rounded bars at random angles)
                float2 g = float2(uv.x * 4.0, uv.y * 3.2 * _PatScale);
                float2 cell = floor(g), f = frac(g) - 0.5;
                float h = Hash2(cell + FaceId(n) * 17.0);
                float ang = h * 6.2831;
                float2 dir = float2(cos(ang), sin(ang));
                float along = dot(f, dir), across = dot(f, float2(-dir.y, dir.x));
                float2 o = float2(Hash2(cell + 3.1) - 0.5, Hash2(cell + 7.7) - 0.5) * 0.35;
                along -= dot(o, dir); across -= dot(o, float2(-dir.y, dir.x));
                float d = length(float2(max(abs(along) - 0.16, 0.0), across)) - 0.055;
                float aa = fwidth(d) + 1e-4;
                half m = (half)(1.0 - smoothstep(-aa, aa, d)) * (half)step(0.35, Hash2(cell + 11.3));
                col = lerp(col, PatPick(Hash2(cell + 5.3)), m * (half)saturate(0.35 + n.y));
                glow = m * 0.25h;
            #elif defined(_PAT_STRIPE)
                // candy-cane: diagonal stripes wrapping round all four faces, a soft glossy edge
                float face = FaceId(n);
                float s = frac((uv.y * 0.9 + (uv.x + face) * 0.55) * _PatScale);
                float aa = fwidth(s) * 1.5 + 1e-4;
                half m = (half)(smoothstep(0.0, aa, s) * (1.0 - smoothstep(0.42 - aa, 0.42, s)));
                col = lerp(col, _PatA.rgb, m);
                // a thin neon pinstripe in the white
                half pin = (half)(1.0 - smoothstep(0.0, aa * 2.0, abs(s - 0.71) - 0.02));
                col = lerp(col, _PatB.rgb, pin * 0.85h);
                glow = pin;
            #elif defined(_PAT_BLOCKS)
                // the beam is built from painted falling blocks: one-unit cells, each its own colour, bevelled
                float face = FaceId(n);
                float2 g = float2(uv.x, uv.y * _PatScale);
                float2 cell = float2(floor(g.y), face);
                half3 c = PatPick(Hash2(cell + 0.5));
                c = lerp(c, _TopColor.rgb, 0.15h);
                float2 f = float2(frac(g.y), g.x);
                float edge = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
                half bevel = (half)smoothstep(0.0, 0.09, edge);
                half lit = (half)(face < 0.5 ? 1.12 : face > 2.5 ? 0.78 : face > 1.5 ? 0.6 : 0.92);
                c *= lit * lerp(0.62h, 1.0h, bevel);
                // the paint's light top-left shine on each block
                half shine = (half)(1.0 - smoothstep(0.0, 0.18, length(f - float2(0.22, 0.22)) - 0.06));
                col = c + shine * 0.12h;
            #elif defined(_PAT_PAPER)
                // card stock: fibres along the track, a few torn darker flecks, a cut shadow inside the rim
                float fib = Hash2(floor(float2(uv.x * 40.0, uv.y * 6.0)));
                float fleck = step(0.985, Hash2(floor(float2(uv.x * 14.0, uv.y * 14.0)) + FaceId(n) * 3.0));
                col *= 1.0h - 0.06h * (half)fib;
                col = lerp(col, _PatA.rgb, (half)fleck * 0.5h);
                float d = min(uv.x, 1.0 - uv.x);
                col *= lerp(0.84h, 1.0h, (half)smoothstep(0.03, 0.12, d));
            #elif defined(_PAT_STUDS)
                // toy bricks: every two units along the track one brick in its own toy colour, a dark joint between them;
                // round studs on top at the kit's pitch (0.5), each with a light cap, a soft shadow and a shine spot
                float face = FaceId(n);
                float along = uv.y * _PatScale;
                half3 c = PatPick(Hash2(float2(floor(along * 0.5), 3.7)));
                float fb = frac(along * 0.5) * 2.0;
                half seam = (half)smoothstep(0.0, 0.05, min(fb, 2.0 - fb));
                half lit = (half)(face < 0.5 ? 1.0 : face > 2.5 ? 0.82 : face > 1.5 ? 0.62 : 0.92);
                c *= lit * lerp(0.5h, 1.0h, seam);
                if (face < 0.5)
                {
                    float2 f = frac(float2(uv.x * 2.0, along * 2.0)) - 0.5;
                    float r = length(f);
                    float aa = fwidth(r) + 1e-4;
                    half disc = 1.0h - (half)smoothstep(0.3 - aa, 0.3 + aa, r);
                    half shadow = 1.0h - (half)smoothstep(0.3 - aa, 0.3 + aa, length(f - float2(0.08, -0.08)));
                    c *= 1.0h - 0.25h * saturate(shadow - disc);
                    half rim = (half)saturate(1.0 - abs(r - 0.27) / 0.035);
                    c = lerp(c, c * 1.18h + 0.05h, disc);
                    c *= 1.0h - rim * disc * 0.12h;
                    c += (1.0h - (half)smoothstep(0.0, 0.09, length(f - float2(-0.1, 0.1)))) * 0.14h * disc;
                }
                else
                {
                    // the brick's open-bottom groove along the lower edge of the sides
                    c *= lerp(0.82h, 1.0h, (half)smoothstep(0.0, 0.06, min(uv.x, 1.0 - uv.x)));
                }
                col = c;
            #endif
                return col;
            }

            half4 frag(Varyings i) : SV_Target
            {
                CurveDitherClip(CurveTrackVisible(i.uv.y), i.positionCS);

                float3 n = normalize(i.normalWS);
                half3 col = CurveFaceTone(n, _TopColor.rgb, _LeftColor.rgb, _RightColor.rgb, _BottomColor.rgb, _SideSoftness, _TopSharpness);
                half patGlow;
                col = WorldPattern(col, n, i.uv, patGlow);

                // the four faces read apart even under a bold print (candy stripes, blocks): top brightest, the two sides
                // at their own mid tones, the bottom darkest - smooth round the bends (no switch mid-curve)
                half up = (half)saturate(n.y), dn = (half)saturate(-n.y), sd = 1.0h - (half)abs(n.y);
                half sideK = (half)saturate(dot(n.xz, float2(0.7071, 0.7071)) * 0.5 + 0.5);
                half lit = up + dn * _LitBottom + sd * lerp(_LitSideB, _LitSideA, sideK);
                col *= lerp(1.0h, lit / max(up + dn + sd, 1e-3h), _FaceContrast);

                // soft printed grain, anchored to the world so it slides past with the track
                float3 g = floor(i.positionWS * _GrainScale);
                col *= 1.0h - _Grain * (half)CurveHash(g);

                // a dark seam right on each corner of the beam (the faces' outline: which face the runner is on), then the
                // pale rim just inside it along both long edges of each face
                float d = min(i.uv.x, 1.0 - i.uv.x);
                float aa = fwidth(d) + 1e-4;
                float seamW = _SeamWidth * step(0.001, _SeamStrength);
                half seam = 1.0h - (half)smoothstep(seamW - aa, seamW + aa, d);
                half edge = (1.0h - (half)smoothstep(seamW + _EdgeWidth - aa, seamW + _EdgeWidth + aa, d)) * (1.0h - seam);
                col = lerp(col, _EdgeColor.rgb, edge * _EdgeStrength);
                col = lerp(col, _SeamColor.rgb, seam * _SeamStrength);

                // distance cues (PathDepthShading's ahead keys / travelled colour)
                float ahead = i.uv.y - _CurveRunnerS;
                col *= 1.0h - _AheadDim * (half)saturate(ahead / max(_AheadDimDistance, 1e-3));
                col *= lerp(half3(1, 1, 1), _TravelledColor.rgb, (half)saturate(-ahead / max(_TravelledBlend, 1e-3)));

                col *= 1.0h + patGlow * _PatGlow;
                col = CurveHeightFog(col, i.positionWS);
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.uv = v.uv; return o; }
            half frag(Varyings i) : SV_Target { CurveDitherClip(CurveTrackVisible(i.uv.y), i.positionCS); return 0; }
            ENDHLSL
        }
    }
}
