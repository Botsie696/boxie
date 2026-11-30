// "Lantern Peaks" (3.12, design 12): the backdrop - a wide dusk panorama after the user's reference (stone pillars with
// lantern-lit houses rising out of a sea of cloud, rope bridges strung between them, white birds wheeling).
//   sky       deep dusk blue overhead, teal toward the cloud sea, a lavender / peach afterglow band, faint stars
//   pillars   two parallax layers of stone spires: the far layer pale and blue, the near one darker with pines tufted on
//             the ledges, pagoda-roofed houses on top with warm lit windows, rope bridges with lanterns between them
//   clouds    two billowing cloud banks along the bottom, drifting
//   life      flocks of white birds flapping across, warm fireflies drifting up
// Every layer slides at its own rate as the camera turns and travels (NeonLevelsController _NlBackdrop), so it reads as
// one continuous panorama, never a flat blue sky. A calm grade round the runner keeps the track the clearest thing.
Shader "LanternPeaksCheckpoint/Backdrop"
{
    Properties
    {
        _SkyTop ("Sky top", Color) = (0.06, 0.09, 0.2, 1)
        _SkyMid ("Sky middle", Color) = (0.13, 0.24, 0.42, 1)
        _SkyBottom ("Sky at the cloud sea", Color) = (0.36, 0.58, 0.66, 1)
        _Calm ("Calm: veil, extra near the runner, desaturate, unused", Vector) = (0.04, 0.16, 0.06, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "LpBackdrop"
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
            #include "Assets/LanternPeaksCheckpoint/Shaders/LpCommon.hlsl"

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

            half3 Sky(float2 p, float X, float t, float aa)
            {
                half3 c = lerp((half3)_SkyBottom.rgb, (half3)_SkyMid.rgb, (half)smoothstep(0.22, 0.6, p.y));
                c = lerp(c, (half3)_SkyTop.rgb, (half)smoothstep(0.55, 1.0, p.y));
                // the afterglow: a soft lavender / peach band low over the clouds
                float band = exp(-pow((p.y - 0.36) / 0.08, 2.0)) * (0.6 + 0.4 * LpWash(float2(X * 1.3, 0.5)));
                c = lerp(c, NlHex(186, 150, 182), (half)band * 0.35h);
                c = lerp(c, NlHex(236, 176, 150), (half)(exp(-pow((p.y - 0.31) / 0.035, 2.0)) * 0.22));
                // long painted cloud streaks: flat bands of a lighter and a darker blue (cel, no soft gradient inside)
                float sx = X * 0.9 + t * 0.004;
                float s1 = LpWash(float2(sx * 2.2, p.y * 9.0)) + (1.0 - abs(p.y - 0.62) * 5.0) * 0.3 - 0.72;
                c = lerp(c, lerp(c, NlHex(92, 120, 168), 0.5h), SrFill(-s1, aa * 3.0));
                float s2 = LpWash(float2(sx * 1.6 + 5.0, p.y * 7.0)) + (1.0 - abs(p.y - 0.8) * 5.0) * 0.3 - 0.74;
                c = lerp(c, lerp(c, NlHex(20, 30, 62), 0.45h), SrFill(-s2, aa * 3.0));
                // faint stars high up, twinkling
                float2 sc = float2(X * 60.0, p.y * 60.0);
                float2 si = floor(sc);
                float sh = PixHash2(si + 4.1);
                float2 sq = frac(sc) - 0.5 - (float2(PixHash2(si + 1.3), PixHash2(si + 7.9)) - 0.5) * 0.6;
                half star = SrFill(length(sq) - 0.07, 0.05) * (half)step(0.93, sh) * (half)smoothstep(0.6, 0.85, p.y);
                c += NlHex(220, 228, 255) * star * (half)(0.5 + 0.5 * sin(t * (1.0 + sh * 3.0) + sh * 40.0));
                return c;
            }

            // A pillar of one layer: xy = centre x / half width, z = top height, w = 1 when the cell has one.
            float4 PillarOf(float ci, float cw, float hMin, float hMax, float seed)
            {
                float present = PixHash2(float2(ci, seed)) > 0.22 ? 1.0 : 0.0;
                float cx = (ci + 0.5 + (PixHash2(float2(ci, seed + 1.7)) - 0.5) * 0.45) * cw;
                float w = cw * (0.15 + 0.13 * PixHash2(float2(ci, seed + 2.3)));
                float top = lerp(hMin, hMax, PixHash2(float2(ci, seed + 3.1)));
                return float4(cx, w, top, present);
            }

            // One layer of stone pillars: rgb over, a = coverage. lit / shade = the rock's cel tones, roofC the roofs,
            // near = 1 for the near layer (pines, bridges, more detail).
            half4 Pillars(float2 p, float X, float cw, float hMin, float hMax, float seed, half3 lit, half3 shade, half3 roofC, float near, float t, float aa)
            {
                half3 c = 0;
                half cov = 0;
                float ci0 = floor(X / cw);
                [unroll] for (int j = -1; j <= 1; j++)
                {
                    float ci = ci0 + j;
                    float4 P = PillarOf(ci, cw, hMin, hMax, seed);
                    float dx = X - P.x;
                    float hs = P.w > 0.5 ? 1.0 : 0.0;
                    // the rock: ragged edges, a little wider toward the foot, a broken top
                    // stepped cliff ledges (crisp strata), a gentle lean - never a wavy ribbon
                    float ledgeY = p.y / (cw * 0.22) + ci * 7.3;
                    float rag = 0.16 * (PixHash2(float2(floor(ledgeY), ci)) - 0.5) + 0.06 * (PixHash2(float2(floor(ledgeY * 2.7), ci + 3.0)) - 0.5) + 0.03 * sin(p.y * 6.0 / cw + ci);
                    float wy = P.y * (1.0 + rag) * (1.0 + saturate(P.z - p.y) * 0.25);
                    float topY = P.z;   // a flat top: the houses stand level on it
                    float rock = max(abs(dx) - wy, p.y - topY);
                    half rc = SrFill(rock, aa) * (half)hs;
                    // cel: lit to the left, a crisp terminator, cool shade; vertical cracks
                    float lx = dx / max(wy, 1e-4);
                    half3 rk = lx < -0.15 + 0.2 * (PixHash2(float2(floor(ledgeY), ci + 9.0)) - 0.5) ? lit : shade;   // a stepped terminator
                    rk = lerp(rk, rk * 0.72h, SrLine(frac(dx / (P.y * 0.42) + LpWash(float2(ci, p.y * 14.0 / cw)) * 0.6) - 0.5, 0.04, aa * 3.0 / P.y) * 0.6h);
                    rk = lerp(rk, rk * 0.8h, (half)smoothstep(P.z - 0.04, P.z - 0.3, p.y) * 0.4h);
                    // moss and pine tufts on ledges (near layer)
                    float ledge = LpWash(float2(dx * 18.0 / cw + ci * 5.0, p.y * 22.0 / cw)) - 0.66 + 0.25 * near;
                    rk = lerp(rk, lx < 0.0 ? NlHex(70, 104, 64) : NlHex(36, 62, 56), SrFill(-ledge, aa) * (half)near * (half)step(p.y, P.z - 0.02));
                    // the house on top: walls, a lit window or two, a curved pagoda roof with upturned eaves
                    float hw = P.y * 0.72, hh = P.y * 0.55;
                    float2 hq = float2(dx, p.y - topY - hh * 0.5);
                    float house = SrBox(hq, float2(hw, hh * 0.5));
                    float ry = p.y - topY - hh;
                    float rh = P.y * 0.42;
                    float rf = saturate(ry / rh);
                    float roofW = lerp(hw * 1.55, hw * 0.35, sqrt(rf)) + P.y * 0.18 * (1.0 - smoothstep(0.0, 0.25, rf)) * smoothstep(0.7, 1.0, abs(dx) / (hw * 1.6));
                    float roof = max(abs(dx) - roofW, abs(ry - rh * 0.5) - rh * 0.5);
                    bool tall = PixHash2(float2(ci, seed + 8.8)) > 0.55;
                    // a second storey on some
                    float2 hq2 = float2(dx, ry - rh * 0.8 - hh * 0.35);
                    float house2 = tall ? SrBox(hq2, float2(hw * 0.6, hh * 0.35)) : 1e3;
                    float ry2 = ry - rh * 0.8 - hh * 0.7;
                    float rf2 = saturate(ry2 / (rh * 0.8));
                    float roof2 = tall ? max(abs(dx) - lerp(hw * 1.05, hw * 0.2, sqrt(rf2)), abs(ry2 - rh * 0.4) - rh * 0.4) : 1e3;
                    half hc = SrFill(min(house, house2), aa) * (half)hs;
                    half rfc = SrFill(min(roof, roof2), aa) * (half)hs;
                    half3 wall = lerp(lit, NlHex(214, 196, 160), 0.35h + 0.3h * (half)near) * (dx < 0.0 ? 1.0h : 0.7h);
                    float2 wq = float2(frac(dx / (hw * 0.5)) - 0.5, frac((p.y - topY) / (hh * 0.5)) - 0.5);
                    half win = SrFill(SrBox(wq, float2(0.18, 0.22)), 0.06) * (half)step(PixHash2(floor(float2(dx / (hw * 0.5), (p.y - topY) / (hh * 0.5))) + ci + seed), 0.55);
                    half3 winC = LpLanternGlow() * (half)(0.85 + 0.15 * sin(t * 2.0 + ci * 5.0));
                    wall = lerp(wall, winC, win * SrFill(min(house, house2) + P.y * 0.08, aa));
                    half3 rfCol = lerp(roofC, roofC * 1.5h, (half)step(dx, 0.0)) * (half)(1.0 - 0.25 * step(0.85, frac(ry * 7.0 / P.y)));
                    // a pine leaning off one shoulder (near layer)
                    float side = PixHash2(float2(ci, seed + 5.5)) > 0.5 ? 1.0 : -1.0;
                    float2 tq = float2(dx - side * P.y * 0.95, p.y - P.z + P.y * 0.25);
                    float tr = SrEllipse(tq, float2(P.y * 0.85, P.y * 0.32)) - P.y * 0.08 * (LpWash(tq * 30.0 / cw + ci) - 0.5);
                    float tr2 = SrEllipse(tq - float2(side * P.y * 0.5, P.y * 0.32), float2(P.y * 0.55, P.y * 0.24));
                    half tc = SrFill(min(tr, tr2), aa) * (half)hs * (half)near * (half)step(0.35, PixHash2(float2(ci, seed + 6.6)));
                    half3 treeC = LpCel(NlHex(22, 42, 46), NlHex(46, 78, 60), NlHex(96, 128, 70), saturate(0.55 + tq.y / P.y * 0.8 - tq.x * side / P.y * 0.3), 0.01);

                    c = lerp(c, rk, rc);
                    c = lerp(c, wall, hc);
                    c = lerp(c, rfCol, rfc);
                    c = lerp(c, treeC, tc);
                    half cv = max(max(rc, hc), max(rfc, tc));
                    cov = max(cov, cv);

                    // a rope bridge to the next pillar (near layer), lanterns on it
                    float4 Q = PillarOf(ci + 1.0, cw, hMin, hMax, seed);
                    if (near > 0.5 && P.w > 0.5 && Q.w > 0.5 && PixHash2(float2(ci, seed + 9.4)) > 0.35)
                    {
                        float xa = P.x + P.y * 0.9, xb = Q.x - Q.y * 0.9;
                        float ya = min(P.z, Q.z) - 0.05 - 0.08 * PixHash2(float2(ci, seed + 4.4));
                        float s = saturate((X - xa) / max(xb - xa, 1e-3));
                        float by = ya - 0.04 * (1.0 - pow(s * 2.0 - 1.0, 2.0));
                        half on = (half)step(xa, X) * (half)step(X, xb);
                        half deck = SrLine(p.y - by, 0.0035, aa) * on;
                        half rope = SrLine(p.y - by - 0.016, 0.0015, aa) * on;
                        half posts = SrLine(frac((X - xa) / 0.018) - 0.5, 0.08, 0.05) * (half)step(by, p.y) * (half)step(p.y, by + 0.016) * on;
                        c = lerp(c, NlHex(40, 34, 40), max(deck, max(rope, posts * 0.8h)));
                        cov = max(cov, max(deck, max(rope, posts * 0.8h)));
                        // lanterns hanging from the rope
                        float lu = frac((X - xa) / 0.07) - 0.5;
                        float2 lq = float2(lu * 0.07, p.y - by - 0.008);
                        half lan = SrFill(length(lq * float2(1.0, 0.8)) - 0.004, aa) * on * (half)step(0.04, s) * (half)step(s, 0.96);
                        c = lerp(c, LpLanternGlow(), lan);
                        c += NlHex(255, 150, 70) * (half)exp(-length(lq) * 160.0) * 0.35h * on;
                        cov = max(cov, lan);
                    }
                }
                return half4(c, cov);
            }

            // Billowing cloud bank: rgb, a. y0 = its top line, sc = billow size.
            half4 Clouds(float2 p, float X, float y0, float sc, float seed, float t, half3 litC, half3 midC, half3 shadeC, float aa)
            {
                float bx = X / sc + t * 0.006 + seed;
                float bi = floor(bx), bf = frac(bx);
                float hump = 0.0;
                [unroll] for (int j = -1; j <= 1; j++)
                {
                    float k = bi + j;
                    float hgt = 0.5 + 0.5 * PixHash2(float2(k, seed));
                    float dxh = (bf - j - 0.5) / (0.75 + 0.35 * hgt);
                    hump = max(hump, hgt * sqrt(saturate(1.0 - dxh * dxh)));
                }
                float top = y0 + hump * sc * 0.9 + 0.02 * (LpWash(float2(X * 2.0 + seed, t * 0.01)) - 0.5);
                half cov = SrFill(p.y - top, aa);
                float depth = top - p.y;
                half3 c = depth < sc * 0.18 ? litC : depth < sc * 0.7 ? midC : shadeC;
                c = lerp(c, litC * 1.08h, SrFill(depth - sc * 0.05, aa) * 0.6h);
                // a few soft inner billow lines
                float inner = LpWash(float2(X * 3.0 / sc * 0.2 + seed, p.y * 6.0 / sc * 0.2)) - 0.62;
                c = lerp(c, lerp(c, shadeC, 0.4h), SrFill(-inner, aa * 3.0) * (half)step(sc * 0.25, depth));
                return half4(c, cov);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float level;
                half amt = NlAt(i.uv, level);
                if (amt < 0.001h || abs(level - 12.0) > 0.5) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float pan = (_NlBackdrop.x + _NlBackdrop.z) * A;
                float aa = max(fwidth(p.y), 1e-5) * 1.2;

                half3 c = Sky(p, p.x + pan * 0.2, t, aa);

                // far pillars: pale and blue, lost in the air at their feet
                float Xf = p.x + pan * 0.45 + 17.0;
                half4 far = Pillars(p, Xf, 0.3, 0.5, 0.78, 3.0, NlHex(112, 140, 172), NlHex(76, 100, 140), NlHex(64, 86, 128), 0.0, t, aa);
                far.rgb = lerp(far.rgb, (half3)_SkyBottom.rgb, (half)(0.35 + 0.45 * smoothstep(0.6, 0.25, p.y)));
                c = Over(c, far.rgb, far.a);
                // the back cloud bank
                half4 cb = Clouds(p, p.x + pan * 0.6, 0.27, 0.07, 1.0, t, NlHex(150, 196, 210), NlHex(98, 150, 176), NlHex(66, 106, 146), aa);
                c = Over(c, cb.rgb, cb.a);
                // near pillars: darker stone, pines, houses, bridges with lanterns
                float Xn = p.x + pan * 0.8 + 3.0;
                half4 nr = Pillars(p, Xn, 0.52, 0.42, 0.72, 11.0, NlHex(158, 150, 136), NlHex(60, 74, 104), NlHex(52, 76, 120), 1.0, t, aa);
                nr.rgb = lerp(nr.rgb, (half3)_SkyBottom.rgb, (half)(0.25 * smoothstep(0.45, 0.15, p.y)));
                c = Over(c, nr.rgb, nr.a);
                // the front cloud bank, brighter rims
                half4 cf = Clouds(p, p.x + pan * 1.1, 0.12, 0.1, 7.0, t * 1.3, NlHex(186, 222, 228), NlHex(116, 172, 192), NlHex(70, 116, 156), aa);
                c = Over(c, cf.rgb, cf.a);

                // birds: small flocks of white gulls flapping across (a little parallax of their own)
                [unroll] for (int b = 0; b < 9; b++)
                {
                    float h1 = PixHash2(float2(b, 3.3)), h2 = PixHash2(float2(b, 8.1)), h3 = PixHash2(float2(b, 1.9));
                    float span = A + 0.6;
                    float dir = h3 > 0.5 ? 1.0 : -1.0;
                    float bx = frac(h1 + dir * t * (0.012 + 0.012 * h2) + pan * 0.05) * span - span * 0.5;
                    float by = 0.48 + 0.4 * h2 + 0.015 * sin(t * 0.6 + b * 2.0);
                    float s = 0.012 + 0.012 * h3;
                    float2 q = (p - float2(bx, by)) / s;
                    q.x *= dir;
                    float flap = sin(t * (5.0 + 2.0 * h1) + b * 3.0);
                    float wing = min(SrSeg(q, float2(0.0, 0.0), float2(-1.0, 0.5 * flap + 0.2)), SrSeg(q, float2(0.0, 0.0), float2(1.0, 0.5 * flap + 0.2)));
                    float body = SrEllipse(q - float2(0.15, -0.05), float2(0.4, 0.14));
                    half bird = SrFill(min(wing - 0.13, body), aa / s);
                    c = lerp(c, NlHex(236, 240, 244), bird);
                }
                // fireflies / lantern sparks drifting up
                [unroll] for (int f = 0; f < 10; f++)
                {
                    float h1 = PixHash2(float2(f, 12.1)), h2 = PixHash2(float2(f, 4.7));
                    float fy = frac(h2 + t * (0.008 + 0.01 * h1));
                    float fx = (h1 - 0.5) * A * 1.1 + 0.03 * sin(t * 0.9 + f * 4.0) + pan * 0.9;
                    fx = frac(fx / A + 0.5) * A - A * 0.5;
                    float2 q = p - float2(fx, 0.12 + fy * 0.7);
                    half fl = (half)(exp(-length(q) * 260.0) + exp(-length(q) * 60.0) * 0.25) * (half)(0.6 + 0.4 * sin(t * 5.0 + f * 7.0)) * (half)sin(fy * 3.14159);
                    c += NlHex(255, 190, 100) * fl * 0.9h;
                }

                // calm: a little less colour and contrast round the runner, toward a mid tone
                float2 dd = (i.uv - _NlEye.xy) * float2(A, 1.0);
                half nearR = (half)(1.0 - smoothstep(0.08, 0.36, length(dd)));
                half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                c = lerp(c, l.xxx, (half)_Calm.z * (0.5h + 0.5h * nearR));
                c = lerp(c, (half3)_SkyMid.rgb, saturate((half)_Calm.x + (half)_Calm.y * nearR));
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
