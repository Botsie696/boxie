// "Apocalypse" (3.12, design 11): the backdrop - the reference's gouache sky over a drowned, overgrown city.
//   sky      cerulean, a towering cream / peach cumulus bank, violet-pink cloud across the top, a few birds - all laid
//            in flat brush dabs (thresholded noise, no gradients inside a cloud)
//   towers   two depth layers of ruined high-rises: broken stepped tops, window grids, rust, trees and creepers on
//            their roofs; the far layer already half lost in the haze
//   canopy   treetops along the bottom, sinking into the same pale air the 3D buildings sink into (_ApHaze)
// The whole strip slides as the camera turns and travels (NeonLevelsController _NlBackdrop), each layer at its own rate.
// A calm grade round the runner keeps the track the clearest thing on screen.
Shader "ApocalypseCheckpoint/Backdrop"
{
    Properties
    {
        _SkyTop ("Sky top", Color) = (0.19, 0.47, 0.78, 1)
        _SkyMid ("Sky middle", Color) = (0.27, 0.65, 0.86, 1)
        _SkyBottom ("Sky at the horizon", Color) = (0.8, 0.9, 0.86, 1)
        _Calm ("Calm: veil, extra near the runner, desaturate, unused", Vector) = (0.04, 0.2, 0.08, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "ApBackdrop"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/ApocalypseCheckpoint/Shaders/ApCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SkyTop, _SkyMid, _SkyBottom;
                float4 _Calm;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float2 p = v.uv * 2.0 - 1.0;
                #if UNITY_REVERSED_Z
                    o.positionCS = float4(p, 1e-6, 1.0);
                #else
                    o.positionCS = float4(p, 1.0 - 1e-6, 1.0);
                #endif
                o.uv = v.uv;
                #if UNITY_UV_STARTS_AT_TOP
                    if (_ProjectionParams.x < 0) o.uv.y = 1.0 - o.uv.y;
                #endif
                return o;
            }

            half3 Over(half3 c, half3 top, half a) { return lerp(c, top, a); }

            // The sky. X slides with the camera.
            half3 Sky(float2 p, float X, float t)
            {
                half3 c = lerp((half3)_ApHaze.rgb, (half3)_SkyMid.rgb, (half)smoothstep(0.12, 0.62, p.y));
                c = lerp(c, (half3)_SkyTop.rgb, (half)smoothstep(0.55, 1.0, p.y));
                c = ApPaint(c, float2(X, p.y) * 26.0, 0.22h);

                // the cumulus bank: a big rising mass, lit cream from the upper left, peach and rose in its shade
                float2 q = float2(X * 1.5 + t * 0.003, p.y * 2.1);
                float n = SrFbm(q) + 0.5 * SrNoise2(q * 0.55 + 7.0);
                float dab = (ApDabs(float2(X, p.y) * 34.0) - 0.5) * 0.09 + (ApDabs(float2(X, p.y) * 13.0 + 3.0) - 0.5) * 0.1;
                float mass = n + dab - abs(p.y - 0.44) * 1.5;
                float lightSide = SrFbm(q + float2(-0.12, 0.14)) + 0.5 * SrNoise2((q + float2(-0.12, 0.14)) * 0.55 + 7.0) - abs(p.y + 0.07 - 0.44) * 1.5;
                float shade = mass - lightSide;        // > 0 where the cloud turns away from the light
                half3 cloud = shade > 0.035 ? NlHex(226, 150, 160) : shade > -0.01 ? NlHex(248, 196, 160) : shade > -0.05 ? NlHex(255, 226, 190) : NlHex(255, 244, 222);
                cloud = lerp(cloud, NlHex(170, 150, 200), (half)step(0.085, shade));
                c = lerp(c, cloud, (half)smoothstep(0.5, 0.53, mass));

                // violet and pink cloud across the top (scattered dabs)
                float2 q2 = float2(X * 2.4 - t * 0.005, p.y * 5.0);
                float n2 = SrFbm(q2 + 3.0) + (ApDabs(float2(X, p.y) * 22.0 + 9.0) - 0.5) * 0.22 - (1.0 - p.y) * 1.25;
                half3 topC = n2 > 0.42 ? NlHex(132, 112, 178) : n2 > 0.3 ? NlHex(186, 132, 186) : NlHex(236, 160, 182);
                c = lerp(c, topC, (half)step(0.2, n2));

                // birds: tiny dark ticks drifting
                float2 bc = float2((X + t * 0.006) / 0.09, p.y / 0.05);
                float2 bi = floor(bc);
                float bh = PixHash2(bi);
                float2 bq = (frac(bc) - 0.5) * float2(0.09, 0.05) - (float2(PixHash2(bi + 1.7), PixHash2(bi + 4.1)) - 0.5) * float2(0.05, 0.025);
                float flap = 0.0025 * sin(t * 5.0 + bh * 40.0);
                float bird = min(SrSeg(bq, float2(0, 0), float2(-0.005, 0.003 + flap)), SrSeg(bq, float2(0, 0), float2(0.005, 0.003 + flap)));
                c = lerp(c, NlHex(40, 44, 70), SrFill(bird - 0.0011, 0.0008) * (bh > 0.9 && p.y > 0.55 ? 0.8h : 0.0h));
                return c;
            }

            // One layer of ruined towers. w = column width, base / hMin / hMax heights (screen heights), detail = window scale.
            half4 Towers(float2 p, float X, float w, float base, float hMin, float hMax, float seed, half3 lit, half3 shadeC, float detail, float aa)
            {
                float fi = floor(X / w);
                float cx = frac(X / w);
                float h1 = PixHash2(float2(fi, seed)), h2 = PixHash2(float2(fi, seed + 5.0)), h3 = PixHash2(float2(fi, seed + 9.0));
                if (h1 < 0.22) return half4(0, 0, 0, 0);
                float hw = 0.3 + 0.17 * h2;                         // half width, share of the column
                float bx = (cx - 0.5) / hw;                         // -1..1 across the tower
                float top = base + lerp(hMin, hMax, h3 * h3);
                // the broken top: steps knocked out of it, more on some towers
                float stp = floor((bx * 0.5 + 0.5) * (4.0 + floor(h1 * 4.0)));
                top -= (hMax - hMin) * 0.22 * PixHash2(float2(stp + fi * 7.0, seed + 2.0)) * (h2 > 0.35 ? 1.0 : 0.25);
                float dx = (1.0 - abs(bx)) * hw * w, dy = top - p.y;
                half cov = SrFill(-min(dx, dy), aa);
                // two faces: lit to the left, shade to the right
                float split = (h1 - 0.5) * 0.9;
                half3 c = bx < split ? lit : shadeC;
                float2 wp2 = float2((bx < split ? bx : bx + 3.0) * hw * w, p.y);
                c = ApPaint(c, wp2 * detail * 0.55, 0.5h);
                // windows
                float2 wc = wp2 * detail * float2(1.0, 1.25);
                float2 wf = frac(wc) - 0.5;
                half win = SrFill(SrBox(wf, float2(0.24, 0.3)), aa * detail * 1.2) * (PixHash2(floor(wc) + seed) > 0.18 ? 1.0h : 0.0h);
                c = lerp(c, c * half3(0.5h, 0.6h, 0.72h), win * 0.85h);
                // rust and stains
                float rn = SrNoise2(float2(wp2.x * detail * 0.5 + seed, p.y * detail * 0.14));
                c = lerp(c, NlHex(214, 116, 56), (half)step(0.7, rn + (ApDabs(wp2 * detail * 0.8) - 0.5) * 0.2) * 0.75h);
                // trees and creepers taking the roof and spilling down the faces
                float hump = SrNoise2(float2(X * 30.0 / (w * 9.0) + seed, seed));
                float crown = 0.018 * (hMax / 0.3) * smoothstep(0.35, 0.75, hump) * (0.6 + 0.4 * sin(X * 260.0 / (w * 9.0) + seed));
                float spill = 0.05 * (hMax / 0.3) * SrNoise2(float2(X * 55.0 / (w * 9.0) + seed, p.y * 9.0));
                float fol = max(p.y - top - crown, top - spill - p.y);       // < 0 inside the foliage band
                half folCov = SrFill(fol, aa) * SrFill(-dx, aa) * (hump > 0.3 ? 1.0h : 0.0h);
                half3 leaf = ApLeafCol(float2(X, p.y) * detail * 0.22 + seed, bx < split ? 0.8h : 0.3h);
                c = lerp(c, leaf, folCov);
                return half4(c, max(cov, folCov));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float level;
                half amt = NlAt(i.uv, level);
                if (amt < 0.001h || abs(level - 11.0) > 0.5) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float pan = (_NlBackdrop.x + _NlBackdrop.z) * A;
                float lift = _NlBackdrop.w * 0.15;
                float aa = max(fwidth(p.y), 1e-5) * 1.2;

                half3 c = Sky(float2(p.x, p.y + lift * 0.2), p.x + pan * 0.35, t);
                half3 haze = (half3)_ApHaze.rgb;

                // far towers: pale, already half in the haze
                half4 far = Towers(p, p.x + pan * 0.6 + 31.0, 0.105, 0.2, 0.18, 0.56, 3.0, NlHex(232, 226, 210), NlHex(168, 190, 200), 150.0, aa);
                far.rgb = lerp(far.rgb, haze, (half)(0.45 + 0.4 * smoothstep(0.45, 0.1, p.y)));
                c = Over(c, far.rgb, far.a);
                // near towers: cream and rust, clear windows
                half4 nr = Towers(p, p.x + pan + 7.0, 0.19, 0.02, 0.2, 0.5, 11.0, NlHex(240, 222, 188), NlHex(132, 150, 164), 110.0, aa);
                nr.rgb = lerp(nr.rgb, haze, 0.12h);
                c = Over(c, nr.rgb, nr.a);

                // the canopy along the bottom, sinking into the pale air
                float Xc = p.x + pan * 1.25;
                float cn = 0.2 + 0.13 * SrFbm(float2(Xc * 5.0, 2.0)) + 0.025 * abs(sin(Xc * 90.0 + SrNoise2(float2(Xc * 30.0, 1.0)) * 6.0));
                half3 leaf = ApLeafCol(float2(Xc, p.y) * 22.0, (half)saturate((p.y - cn + 0.12) * 9.0));
                leaf = lerp(leaf, NlHex(30, 92, 70), (half)smoothstep(cn, cn - 0.3, p.y) * 0.7h);   // deeper green below, never a fog
                c = Over(c, leaf, SrFill(p.y - cn, aa));

                // calm: a little less colour and contrast round the runner, toward a mid tone
                float2 dd = (i.uv - _NlEye.xy) * float2(A, 1.0);
                half nearR = (half)(1.0 - smoothstep(0.08, 0.36, length(dd)));
                half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                c = lerp(c, l.xxx, (half)_Calm.z * (0.5h + 0.5h * nearR));
                half3 mid = lerp((half3)_SkyMid.rgb, haze, 0.5h) * 0.86h;
                c = lerp(c, mid, saturate((half)_Calm.x + (half)_Calm.y * nearR));
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
