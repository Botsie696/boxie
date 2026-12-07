// "Smoke Show" (3.15, design 20): the backdrop - a drift show painted like the user's car posters, ALIVE:
//   sky       navy with an M-colour SPEED BURST (red, white, light blue, M blue streaks from the vanishing point running
//             outward, like the M4 poster), comic smoke clouds drifting by
//   arena     at the horizon: grandstands (camera flashes popping in the crowd), light towers that strobe, a far city with
//             neon signs (the yellow-car poster's street) - its own slow parallax
//   floor     the arena floor in perspective: M-colour speed stripes converging on the vanishing point, dashes rushing at
//             you, donut skid marks
//   the cars  THE USER'S CARS (SmCars.png: the M2, the M4, the Supra, the GT-R, the yellow muscle car - cut out, every logo
//             painted out, a generic bolt badge instead) standing on the floor in five depth rows, each row at its own
//             parallax (true ground perspective: the nearer, the faster it slides, the bigger):
//               far row     small cars doing burnouts, their smoke rising in tall columns into the sky
//               lane A      cars CRUISING slowly to the left (mostly BMWs - the M2 re-painted: white, M blue, yellow, green,
//                           grey), headlights on, indicators blinking, a little exhaust smoke
//               mid row     burnouts
//               lane B      cruising slowly to the right
//               near row    the big hero cars doing burnouts: live tyre smoke billowing out of the rear wheels (white, M
//                           light blue, M dark blue, red or all three M colours), the car shaking and swaying like a
//                           drift, headlights flashing, turbo flames popping from the exhausts, the muscle car's roof
//                           bar flashing red / blue, a light-blue underglow pulsing on some
//   air       C# slots (SmokeShowController): jets with contrails, a stunt plane trailing M-colour smoke, bird flocks; car
//             parts flying out of the smoke (tyres, nuts, a spoiler, a hubcap, a turbo)
// Readability first: drawn on a far-plane quad (a leg always draws over it), a calm veil toward a navy-blue mid tone,
// harder round the runner, a little less colour there.
// Driven by SmokeShowController (_SmPan, _SmFx, _SmFlash, _SmLife*, _SmPart*) and NeonLevelsController (_NlLook,
// _NlBackdrop, _NlEye).
Shader "SmokeShowCheckpoint/Backdrop"
{
    Properties
    {
        _CarTex ("The cars (SmCars.png atlas, rgba)", 2D) = "black" {}
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "SmBackdrop"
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
            #include "Assets/SmokeShowCheckpoint/Shaders/SmCommon.hlsl"

            TEXTURE2D(_CarTex);
            SAMPLER(sampler_CarTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _CarTex_ST;
            CBUFFER_END

            float4 _SmLife[8];    // xy screen position (p units: x from the screen centre in screen heights, y 0..1), z kind (0 jet, 1 birds, 2 stunt plane), w size
            float4 _SmLifeB[8];   // xy heading (unit), z seed, w alpha
            float4 _SmPart[6];    // xy screen position, z rotation (radians), w kind (0 tyre, 1 nut, 2 spoiler, 3 hubcap, 4 turbo)
            float4 _SmPartB[6];   // x size (screen heights), y alpha, zw spare
            float4 _SmRow[5];     // the depth rows, far to near: x depth (1 / (horizon - ground y)), y spacing (ground units), z fill 0..1, w car height (world)
            float4 _SmRowB[5];    // x speed (ground units / s, cruising lanes), y kind (0 burnouts, 1 cruising lane), z row id (hash seed), w far flag (tall smoke columns)

            // ---------------------------------------------------------------- the car atlas (SmCars.json)
            // 0 M2 (white, M stripes, 3/4 front, drifting left)   1 M4 (orange, from the front)   2 Supra (orange, 3/4, flames)
            // 3 GT-R (pink, 3/4 front right)   4 muscle car (yellow, low close angle, cut at its right edge)
            static const float4 kRect[5] = { float4(0.31348, 0.09082, 0.25928, 0.22656), float4(0.65039, 0.68945, 0.25439, 0.29883),
                                             float4(0.3252, 0.52344, 0.31934, 0.46484), float4(0.00586, 0.02148, 0.30176, 0.2959),
                                             float4(0.00586, 0.3291, 0.31348, 0.65918) };
            static const float kAsp[5] = { 2.291, 1.7019, 1.3733, 2.0408, 0.9508 };
            // rear wheel xy, front wheel zw (card uv, y up)
            static const float4 kWheel[5] = { float4(0.9428, 0.0574, 0.5778, 0.041), float4(0.0401, 0.0683, 0.9599, 0.0683),
                                              float4(0.8953, 0.5429, 0.6017, 0.0878), float4(0.0476, 0.1944, 0.2934, 0.0752),
                                              float4(0.0444, 0.2911, 0.98, 0.3) };
            // headlights A xy, B zw
            static const float4 kLight[5] = { float4(0.0626, 0.7623, 0.3953, 0.6475), float4(0.1387, 0.4658, 0.8431, 0.4845),
                                              float4(0.4099, 0.2156, 0.0756, 0.3832), float4(0.4378, 0.5643, 0.8587, 0.7367),
                                              float4(0.6065, 0.4824, 0.6065, 0.4824) };
            // exhaust xy, ground contact zw
            static const float4 kExh[5] = { float4(0.9893, 0.3115, 0.5921, 0.0287), float4(0.5, 0.0124, 0.5, 0.0124),
                                            float4(0.9651, 0.6467, 0.5407, 0.0279), float4(0.0138, 0.4765, 0.5023, 0.0376),
                                            float4(0.0059, 0.3418, 0.3609, 0.0042) };
            // smoke heading A xy (from the rear wheel), B zw (from the front wheel / the second side; 0 = none)
            static const float4 kSmoke[5] = { float4(1.0, 0.2, 0.0, 0.0), float4(-1.0, 0.3, 1.0, 0.3), float4(0.8, 0.55, 0.0, 0.0),
                                              float4(-1.0, 0.26, 0.0, 0.0), float4(-1.0, 0.22, 0.75, 0.6) };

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

            float H1(float x) { return NlHash1(x); }
            half4 Over(half4 dst, half4 src) { return half4(src.rgb + dst.rgb * (1.0h - src.a), src.a + dst.a * (1.0h - src.a)); }
            half3 OverC(half3 c, half4 src) { return src.rgb + c * (1.0h - src.a); }

            // ---------------------------------------------------------------- smoke
            void SmokeTones(int s, out half3 hi, out half3 mid, out half3 sh)
            {
                if (s == 1)      { hi = NlHex(226, 244, 255); mid = NlHex(129, 196, 255); sh = NlHex(62, 124, 198); }
                else if (s == 2) { hi = NlHex(150, 190, 236); mid = NlHex(54, 106, 178); sh = NlHex(22, 54, 110); }
                else if (s == 3) { hi = NlHex(255, 226, 222); mid = NlHex(240, 92, 102); sh = NlHex(170, 28, 44); }
                else if (s == 5) { hi = NlHex(255, 250, 255); mid = NlHex(226, 202, 234); sh = NlHex(156, 128, 190); }
                else             { hi = NlHex(252, 253, 255); mid = NlHex(204, 228, 247); sh = NlHex(118, 164, 218); }
            }

            // A burnout plume: 7 billows leave the source, travel `dir` x `len` and rise by `rise` (eased), growing, and
            // thin away at the end, melted together (smooth union) into one cloud with lumpy edges. Comic three-tone
            // shading lit from the upper left, a thin ink edge. Premultiplied, times `alpha`.
            // scheme 0 white, 1 M light blue, 2 M dark blue, 3 red, 4 all three M colours (billow by billow), 5 lilac.
            half4 Plume(float2 p, float2 s, float2 dir, float len, float r0, float rise, float t, float rate, float seed, int scheme, float alpha, float aa)
            {
                float2 b1 = s + dir * len + float2(0.0, rise);
                if (SrSeg(p, s, b1) > r0 * 2.4 + aa) return half4(0, 0, 0, 0);
                float d = 1e3, nearD = 1e3, bestK = 0.0, wSum = 1e-5, rSum = 0.0;
                float2 cSum = 0;
                float km = r0 * 1.1;
                [loop] for (int i = 0; i < 7; i++)
                {
                    float a = frac(t * rate + i * (1.0 / 7.0) + seed);
                    float2 c = s + dir * (len * a) + float2(0.0, rise * a * a);
                    c += float2(sin(t * 0.9 + i * 2.3 + seed * 7.0), cos(t * 0.7 + i * 1.7 + seed * 3.0)) * (r0 * 0.25 * a);
                    float r = r0 * (0.35 + 1.65 * sqrt(a)) * (0.85 + 0.3 * frac(i * 0.618 + seed * 1.7));
                    r *= 1.0 - smoothstep(0.78, 1.0, a);
                    float di = length(p - c) - r;
                    float hh = max(km - abs(d - di), 0.0) / km;
                    d = min(d, di) - hh * hh * km * 0.25;
                    float w = exp2(-max(di, 0.0) / (r0 * 0.35)) * step(1e-4, r);
                    wSum += w; cSum += c * w; rSum += r * w;
                    if (di < nearD) { nearD = di; bestK = i; }
                }
                d += (SrNoise2(p * (2.2 / max(r0, 0.01)) + seed * 13.0 + float2(0.0, -t * 0.3)) - 0.5) * r0 * 0.14;
                if (d > aa) return half4(0, 0, 0, 0);
                float2 n = (p - cSum / wSum) / max(rSum / wSum, 1e-4);
                float lit = dot(n, float2(-0.55, 0.83)) + 0.3 * (1.0 - saturate(dot(n, n)));
                int sc = scheme == 4 ? (int)fmod(bestK + floor(seed * 3.0), 3.0) + 1 : scheme;
                half3 hi, mid, sh;
                SmokeTones(sc, hi, mid, sh);
                half3 col = lerp(sh, mid, (half)smoothstep(-0.3, -0.18, lit));
                col = lerp(col, hi, (half)smoothstep(0.3, 0.42, lit));
                col = lerp(col, SmInk(), SrLine(d, r0 * 0.025, aa) * 0.55h);
                half a = SrFill(d, aa) * (half)alpha;
                return half4(col * a, a);
            }

            // Turbo / anti-lag flame from an exhaust: a flickering cone, white-yellow core, orange, a red tip, blue at the root.
            half4 Flame(float2 p, float2 s, float2 dir, float L, float t, float seed, float on, float aa)
            {
                if (on < 0.02) return half4(0, 0, 0, 0);
                float2 q = p - s;
                float x = dot(q, dir) / L, y = dot(q, float2(-dir.y, dir.x)) / L;
                if (x < -0.08 || x > 1.15 || abs(y) > 0.4) return half4(0, 0, 0, 0);
                float fl = SrNoise2(float2(x * 6.0 - t * 22.0, y * 9.0 + seed * 5.0));
                float w = 0.2 * (1.0 - saturate(x / (0.6 + 0.5 * on))) * (0.75 + 0.5 * fl) * on * smoothstep(-0.05, 0.12, x);
                float d = (abs(y) - w) * L;
                half a = SrFill(d, aa);
                if (a < 0.01h) return half4(0, 0, 0, 0);
                float k = abs(y) / max(w, 1e-4);
                half3 col = lerp(NlHex(255, 250, 210) * 2.2h, NlHex(255, 150, 40) * 1.8h, (half)smoothstep(0.25, 0.7, k));
                col = lerp(col, NlHex(240, 50, 40) * 1.4h, (half)smoothstep(0.55, 0.95, x));
                col = lerp(NlHex(90, 170, 255) * 2.0h, col, (half)smoothstep(0.0, 0.14, x));
                return half4(col * a, a);
            }

            // A headlight flare: a hot core and four spikes (bloom takes it further).
            half3 Flare(float2 p, float2 c, float s, half k)
            {
                float2 d = (p - c) / s;
                float g = exp(-length(d) * 3.0) + 0.55 * exp(-abs(d.y) * 14.0 - abs(d.x) * 1.4) + 0.55 * exp(-abs(d.x) * 14.0 - abs(d.y) * 1.4);
                return NlHex(225, 240, 255) * (half)(g * k);
            }

            // ---------------------------------------------------------------- sky
            half3 Sky(float2 p, float h, float t, float aa)
            {
                float y = p.y - h;
                half3 c = lerp(NlHex(52, 118, 206), NlHex(22, 52, 118), (half)saturate(y / 0.22));
                c = lerp(c, SmNavy(), (half)saturate((y - 0.16) / 0.24));
                float Xs = p.x + _SmPan.x * 0.012;
                // the speed burst: rays out of the vanishing point (0, h), dashes running outward
                float2 v = float2(p.x, max(y, 1e-3));
                float ang = atan2(v.y, v.x) / 3.14159265;         // 0 right .. 1 left
                float rr = length(v);
                float N = 40.0;
                float id = floor(ang * N);
                float hr = H1(id * 1.31 + 7.0), hw = H1(id * 2.17 + 3.0), hd = H1(id * 0.73 + 11.0);
                float cx = frac(ang * N) - 0.5;
                float wd = 0.1 + 0.32 * hw;
                // long streaks running outward, thin at their inner end, a gap now and then
                float dash = frac(log(rr + 0.02) * 0.9 - t * (0.16 + 0.18 * hd) + hd * 5.0);
                float taper = smoothstep(0.0, 0.3, dash);
                half ray = SrFill(abs(cx) - wd * (0.3 + 0.7 * taper), fwidth(ang * N) * 0.8 + 1e-4);
                ray *= (half)step(dash, 0.8) * (half)smoothstep(0.03, 0.12, rr) * (half)(1.0 - smoothstep(0.3, 0.55, y));
                half3 rc = hr < 0.3 ? SmRed() : hr < 0.54 ? SmWhite() : hr < 0.72 ? SmLight() : hr < 0.86 ? SmMBlue() : SmDark();
                ray *= hr < 0.94 ? (half)_SmFlash.w : 0.0h;     // ray strength (controller)
                c = lerp(c, rc, ray);
                // comic clouds drifting along a band above the arena (white, light-blue shade, a red rim on some)
                float cy = h + 0.2;
                if (abs(p.y - cy) < 0.16)
                {
                    float cell = 0.55;
                    float X = Xs * 1.0 + p.x * 0.0 - t * 0.006;
                    float k0 = floor(X / cell);
                    [unroll] for (int j = 0; j < 2; j++)
                    {
                        float k = k0 + j;
                        float hk = H1(k * 3.7 + 1.0);
                        if (hk > 0.7) continue;
                        float2 cc = float2((k + 0.5) * cell + (hk - 0.35) * 0.2 - X + p.x, cy + (H1(k * 1.9) - 0.5) * 0.1);
                        float best = 1e3, br = 1.0;
                        float2 bc = cc;
                        [unroll] for (int b = 0; b < 5; b++)
                        {
                            float2 o = float2((b - 2.0) * 0.055, (b == 2 ? 0.03 : b == 1 || b == 3 ? 0.012 : -0.01)) * (0.8 + 0.4 * hk);
                            float r = (b == 2 ? 0.05 : b == 1 || b == 3 ? 0.04 : 0.028) * (0.8 + 0.4 * hk);
                            float d = length(p - cc - o) - r;
                            if (d < best) { best = d; br = r; bc = cc + o; }
                        }
                        best = max(best, cc.y - 0.022 - p.y);       // flat bottom
                        if (best < aa)
                        {
                            float2 n = (p - bc) / br;
                            float lit = dot(n, float2(-0.5, 0.86));
                            half3 cl = lerp(NlHex(120, 170, 224), NlHex(246, 250, 255), (half)smoothstep(-0.2, -0.05, lit));
                            cl = lerp(cl, NlHex(236, 92, 104), (half)(smoothstep(0.55, 0.75, -lit) * step(0.4, hk)));
                            cl = lerp(cl, SmInk(), SrLine(best, 0.0025, aa) * 0.8h);
                            c = lerp(c, cl, SrFill(best, aa) * 0.92h);
                        }
                    }
                }
                return c;
            }

            // ---------------------------------------------------------------- air (C# slots)
            half3 Air(half3 c, float2 p, float t, float aa)
            {
                [loop] for (int i = 0; i < 8; i++)
                {
                    float4 L = _SmLife[i], B = _SmLifeB[i];
                    if (B.w < 0.01) continue;
                    float2 pos = L.xy, dir = B.xy;
                    float s = L.w;
                    int kind = (int)(L.z + 0.5);
                    float2 q = p - pos;
                    float along = dot(q, dir), across = dot(q, float2(-dir.y, dir.x));
                    if (kind == 0)
                    {
                        // a jet: silver body, swept wings, a contrail behind it
                        if (along < -s * 9.0 || along > s * 1.2 || abs(across) > s * 1.2) continue;
                        if (along < -s * 0.6)
                        {
                            float tw = s * (0.06 + 0.12 * saturate(-along / (s * 9.0)));
                            half a = SrFill(abs(across) - tw, aa) * (half)(1.0 - saturate(-along / (s * 9.0))) * 0.75h;
                            c = lerp(c, SmWhite(), a * (half)B.w);
                        }
                        float body = SrEllipse(float2(along, across), float2(s * 0.62, s * 0.09));
                        float wing = SrSeg(float2(along, abs(across)), float2(s * 0.08, 0.0), float2(-s * 0.18, s * 0.55)) - s * 0.06;
                        float tail = SrSeg(float2(along, abs(across)), float2(-s * 0.48, 0.0), float2(-s * 0.6, s * 0.22)) - s * 0.04;
                        float d = min(body, min(wing, tail));
                        half3 jc = lerp(NlHex(200, 214, 232), NlHex(250, 252, 255), (half)step(0.0, across));
                        jc = lerp(jc, SmInk(), SrLine(d, s * 0.02, aa));
                        c = lerp(c, jc, SrFill(d, aa) * (half)B.w);
                    }
                    else if (kind == 2)
                    {
                        // the stunt plane: three M-colour smoke ribbons streaming behind it, waving
                        if (along < -s * 14.0 || along > s * 1.2 || abs(across) > s * 2.0) continue;
                        if (along < -s * 0.4)
                        {
                            float k = saturate(-along / (s * 14.0));
                            float wv = sin(along / s * 0.9 - t * 2.0 + B.z * 6.0) * s * 0.35 * k;
                            [unroll] for (int r = 0; r < 3; r++)
                            {
                                float off = (r - 1.0) * s * (0.16 + 0.3 * k) + wv;
                                float w = s * (0.07 + 0.14 * k);
                                half a = SrFill(abs(across - off) - w, aa) * (half)(1.0 - k * k) * 0.9h;
                                half3 rc = r == 0 ? SmLight() : r == 1 ? SmDark() : SmRed();
                                c = lerp(c, rc, a * (half)B.w);
                            }
                        }
                        float body = SrEllipse(float2(along, across), float2(s * 0.42, s * 0.08));
                        float wing = SrBox(float2(along - s * 0.05, across), float2(s * 0.1, s * 0.5));
                        float d = min(body, wing);
                        half3 pc = lerp(NlHex(240, 60, 60), NlHex(255, 255, 255), (half)step(0.03 * s, abs(across)));
                        pc = lerp(pc, SmInk(), SrLine(d, s * 0.02, aa));
                        c = lerp(c, pc, SrFill(d, aa) * (half)B.w);
                    }
                    else
                    {
                        // a flock: five little birds in a V, flapping out of step
                        if (length(q) > s * 6.0) continue;
                        [unroll] for (int b = 0; b < 5; b++)
                        {
                            float side = b == 0 ? 0.0 : (b % 2 == 0 ? 1.0 : -1.0);
                            float rank = floor((b + 1) / 2);
                            float2 bp = pos - dir * (rank * s * 1.6) + float2(-dir.y, dir.x) * side * rank * s * 1.4;
                            float2 bq = p - bp;
                            float flap = sin(t * 7.0 + b * 1.3 + B.z * 9.0) * 0.6;
                            float2 wl = float2(-s * 0.55, s * 0.3 * flap), wr = float2(s * 0.55, s * 0.3 * flap);
                            float d = min(SrSeg(bq, float2(0, 0), wl), SrSeg(bq, float2(0, 0), wr));
                            d = min(d, SrSeg(bq, wl, wl + float2(-s * 0.25, -s * 0.18 * flap)));
                            d = min(d, SrSeg(bq, wr, wr + float2(s * 0.25, -s * 0.18 * flap)));
                            c = lerp(c, SmInk(), SrLine(d, s * 0.07, aa) * (half)B.w);
                        }
                    }
                }
                return c;
            }

            // ---------------------------------------------------------------- the arena at the horizon
            half3 Arena(half3 c, float2 p, float h, float t, float aa)
            {
                float y = p.y - h;
                if (y < -0.002 || y > 0.24) return c;
                // the far city: blocks with lit windows and neon signs (depth 34)
                float bx = p.x * 34.0 + _SmPan.x;
                float bk = floor(bx / 1.6);
                float bh = 0.05 + 0.13 * H1(bk * 1.7 + 2.0) * H1(bk * 0.31 + 9.0) + 0.02 * H1(bk);
                float bf = frac(bx / 1.6);
                half3 bcol = lerp(NlHex(26, 40, 92), NlHex(36, 56, 120), (half)H1(bk * 5.1));
                if (y < bh && bf > 0.06)
                {
                    c = bcol;
                    float2 wq = float2(frac(bx * 2.2), frac(y * 120.0));
                    half win = (half)(step(0.35, wq.x) * step(wq.x, 0.75) * step(0.4, wq.y) * step(H1(floor(bx * 2.2) * 3.1 + floor(y * 120.0) * 7.7), 0.33));
                    c = lerp(c, NlHex(255, 214, 120), win * 0.7h);
                    // a neon sign on some (pink, teal, yellow), flickering
                    float hs = H1(bk * 2.9 + 4.0);
                    if (hs < 0.55)
                    {
                        float sy = bh * (0.45 + 0.3 * H1(bk * 8.3)), sh = 0.012;
                        half sgn = SrFill(SrBox(float2((bf - 0.5) * 1.6 / 34.0, y - sy), float2(0.5 / 34.0, sh)), aa);
                        half3 nc = hs < 0.2 ? NlHex(255, 70, 190) : hs < 0.4 ? NlHex(40, 230, 220) : NlHex(255, 210, 60);
                        half on = (half)step(0.12, frac(t * (0.3 + hs) + hs * 7.0));
                        c = lerp(c, nc * (1.0h + on * 1.2h), sgn * (0.5h + 0.5h * on));
                    }
                }
                // the grandstands (depth 16): a stepped silhouette, crowd speckles, camera flashes popping
                float sx = p.x * 16.0 + _SmPan.x;
                float sk = floor(sx / 3.0);
                float sf = frac(sx / 3.0);
                float st = 0.032 + 0.012 * H1(sk * 3.3) + 0.01 * smoothstep(0.1, 0.0, abs(sf - 0.5) - 0.35);
                if (y < st)
                {
                    half3 stand = lerp(NlHex(18, 28, 66), NlHex(30, 46, 98), (half)saturate(y / st));
                    float2 cq = float2(sx * 9.0, y * 260.0);
                    float2 ci = floor(cq);
                    float hc = H1(ci.x * 0.37 + ci.y * 1.91);
                    half3 crowd = hc < 0.33 ? NlHex(129, 196, 255) : hc < 0.6 ? NlHex(240, 240, 250) : hc < 0.75 ? NlHex(231, 70, 80) : stand;
                    half seat = (half)(step(length(frac(cq) - 0.5), 0.32) * step(0.006, y) * step(y, st - 0.008));
                    c = lerp(stand, crowd * 0.55h, seat);
                    // camera flashes in the crowd
                    float fh = H1(ci.x * 1.13 + ci.y * 0.77 + floor(t * 6.0) * 0.131);
                    half flash = (half)(step(fh, 0.004 + 0.03 * _SmFlash.x) * seat);
                    c += NlHex(255, 255, 255) * flash * 4.0h;
                    // the roof line + an M-colour banner band along the front
                    c = lerp(c, SmInk(), SrLine(y - st, 0.0015, aa));
                    half band = SrFill(abs(y - 0.0045) - 0.0035, aa);
                    float bs = frac(sx * 0.5);
                    half3 bc = bs < 0.33 ? SmLight() : bs < 0.66 ? SmDark() : SmRed();
                    c = lerp(c, bc, band * 0.85h);
                }
                // light towers (every 7 units): a pole, a lamp head that strobes in turns
                float lx = p.x * 16.0 + _SmPan.x;
                float lk = floor(lx / 7.0 + 0.5);
                float ld = (lx - lk * 7.0) / 16.0;
                float top = 0.15 + 0.03 * H1(lk * 2.3);
                if (abs(ld) < 0.03 && y < top + 0.03)
                {
                    half pole = SrFill(abs(ld) - 0.0016, aa) * (half)step(y, top);
                    c = lerp(c, NlHex(40, 52, 90), pole);
                    float2 hq = float2(ld, y - top - 0.008);
                    float head = SrBox(hq, float2(0.011, 0.007));
                    c = lerp(c, NlHex(30, 34, 60), SrFill(head, aa));
                    float ph = frac(t * 0.9 - lk * 0.37 + _SmFlash.y);
                    half lamp = (half)(0.35 + 0.65 * step(ph, 0.18));
                    [unroll] for (int b = 0; b < 3; b++)
                        c += NlHex(220, 236, 255) * SrFill(length(hq - float2((b - 1.0) * 0.007, 0.0)) - 0.0028, aa) * lamp * 3.0h;
                    c += NlHex(150, 200, 255) * (half)(exp(-length(hq) * 90.0) * lamp) * 0.6h;
                }
                return c;
            }

            // ---------------------------------------------------------------- the floor
            half3 Floor(float2 p, float h, float t, float aa)
            {
                float dy = max(h - p.y, 1e-3);
                float gz = 1.0 / dy;                          // depth
                float gx = p.x * gz + _SmPan.x;               // across
                half far = (half)saturate((gz - 2.0) / 22.0);
                half3 c = lerp(NlHex(16, 28, 70), NlHex(52, 98, 176), far);
                // speed stripes along the depth: M colours, some dashed and rushing at you
                float sid = floor(gx / 0.55);
                float hs = H1(sid * 1.77 + 5.0), hw = H1(sid * 0.61 + 2.0);
                float sf = frac(gx / 0.55) - 0.5;
                float saa = fwidth(gx / 0.55) + 1e-4;
                half stripe = SrFill(abs(sf) - (0.08 + 0.3 * hw), saa);
                half3 sc = hs < 0.28 ? SmRed() : hs < 0.5 ? SmWhite() : hs < 0.68 ? SmMBlue() : hs < 0.82 ? SmLight() : hs < 0.94 ? SmDark() : c;
                float dash = frac(gz * 0.22 + t * (0.9 + 0.6 * hw) + hs * 3.0);
                stripe *= hw > 0.45 ? (half)step(dash, 0.6) : 1.0h;
                c = lerp(c, sc, stripe * (half)lerp(0.75, 0.35, far));
                // donut skid marks: dark rings on the ground
                float fgx = max(fwidth(gx) * 2.0, 0.02);
                float2 g = float2(gx, gz);
                float2 cell = floor(g / float2(5.0, 3.0));
                float hd = H1(cell.x * 3.1 + cell.y * 7.3);
                if (hd < 0.55)
                {
                    float2 cc = (cell + 0.5 + (float2(H1(cell.x + 2.0), H1(cell.y + 5.0)) - 0.5) * 0.4) * float2(5.0, 3.0);
                    float ring = abs(length((g - cc) * float2(1.0, 1.6)) - 1.2);
                    float ring2 = abs(length((g - cc - float2(0.3, 0.1)) * float2(1.0, 1.6)) - 1.0);
                    half mark = (half)(1.0 - smoothstep(0.04, 0.14, min(ring, ring2) / fgx));
                    c = lerp(c, NlHex(10, 14, 34), mark * 0.45h * (1.0h - far));
                }
                // the near floor darkens (the spotlights are on the cars)
                c *= (half)lerp(0.8, 1.0, saturate(p.y / max(h, 0.1)));
                return c;
            }

            // ---------------------------------------------------------------- the cars
            // The M2 re-painted for more BMWs: its white body (light, colourless pixels) tinted, the M stripes kept.
            half3 Repaint(half3 c, int paint)
            {
                if (paint <= 0) return c;
                half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                half mx = max(c.r, max(c.g, c.b)), mn = min(c.r, min(c.g, c.b));
                half white = (half)(smoothstep(0.35, 0.6, l) * (1.0 - smoothstep(0.08, 0.2, (mx - mn) / max(mx, 1e-3))));
                half3 pc = paint == 1 ? NlHex(31, 100, 200) : paint == 2 ? NlHex(242, 194, 48) : paint == 3 ? NlHex(29, 120, 88) : NlHex(80, 88, 104);
                return lerp(c, pc * (half)(0.45 + 0.75 * l), white);
            }

            // One car on the floor at screen ground point G, height H. burn > 0 = a burnout (smoke, shake, sway, flames);
            // lane = cruising (a little exhaust smoke, indicators). Everything is drawn into c (back to front).
            void Car(float2 p, inout half3 c, int car, bool mir, float2 G, float H, float seed, float t, float burn, float lane,
                     int scheme, int paint, float rowFar, float cell, float aa)
            {
                float asp = kAsp[car];
                float W = H * asp;
                float4 ex = kExh[car];
                float2 gA = float2(mir ? 1.0 - ex.z : ex.z, ex.w);
                // reach of the car + its smoke (cheap early out)
                float reach = max(W, H) * 0.75 + (burn > 0.0 ? (rowFar > 0.5 ? H * 5.5 : min(W * 1.2, cell * 1.3)) : W * 0.7);
                if (length(p - (G + float2((0.5 - gA.x) * W, H * 0.5))) > reach) return;

                float sway = burn * 0.04 * sin(t * 1.1 + seed * 6.28) + lane * 0.012 * sin(t * 0.8 + seed * 4.0);
                float2 shake = H * float2(sin(t * 43.0 + seed * 9.0), sin(t * 37.0 + seed * 5.0)) * (0.005 * burn + 0.0015 * lane);
                float2 o = G + shake;
                // card uv -> screen
                #define SM_TO_SCREEN(uvA) (o + SrRot(((uvA) - gA) * float2(W, H), sway))
                float4 wh = kWheel[car];
                float4 sm = kSmoke[car];
                float sgn = mir ? -1.0 : 1.0;
                float2 rearUV = float2(mir ? 1.0 - wh.x : wh.x, wh.y);
                float2 frontUV = float2(mir ? 1.0 - wh.z : wh.z, wh.w);

                // the shadow on the floor + an underglow on some
                float2 sq = (p - G) / float2(W * 0.55, H * 0.07);
                c *= (half)lerp(1.0, 0.45, saturate(1.0 - length(sq)) * (1.0 - rowFar * 0.5));
                float hg = H1(seed * 17.0 + 2.0);
                if (hg < 0.4)
                {
                    half pulse = (half)(0.5 + 0.5 * sin(t * 3.0 + seed * 9.0));
                    c += SmLight() * (half)(exp(-dot(sq * 0.8, sq * 0.8) * 2.0) * 0.5) * pulse;
                }

                // smoke behind the car
                float rate = burn > 0.0 ? (rowFar > 0.5 ? 0.06 : 0.2 + 0.06 * hg) : 0.45;
                if (burn > 0.0 || lane > 0.0)
                {
                    // the far row's smoke leans downwind (to the right), whichever way the car faces
                    float2 dA = rowFar > 0.5 ? normalize(float2(1.0, 0.25)) : normalize(float2(sm.x * sgn, sm.y));
                    // sized to the row's spacing (a plume never reaches past the next car but one)
                    float len = burn > 0.0 ? (rowFar > 0.5 ? min(H * 1.4, cell * 0.8) : min(W * 0.9, cell * 0.85)) : W * 0.5;
                    float rise = burn > 0.0 ? (rowFar > 0.5 ? H * 3.2 : H * 0.55) : H * 0.25;
                    float r0 = burn > 0.0 ? min(rowFar > 0.5 ? H * 0.32 : H * 0.16, cell * 0.2) : H * 0.07;
                    float alpha = (burn > 0.0 ? (rowFar > 0.5 ? 0.72 : 0.92) : 0.6) * _SmFx.w;
                    float2 src = SM_TO_SCREEN(lane > 0.0 ? float2(mir ? 1.0 - ex.x : ex.x, ex.y) : rearUV);
                    half4 pl = Plume(p, src, dA, len, r0, rise, t, rate, seed, lane > 0.0 ? 0 : scheme, alpha, aa);
                    c = OverC(c, pl);
                    if (burn > 0.0 && dot(sm.zw, sm.zw) > 0.01)
                    {
                        float2 dB = normalize(float2(sm.z * sgn, sm.w));
                        half4 pb = Plume(p, SM_TO_SCREEN(frontUV), dB, len * 0.9, r0 * 0.95, rise, t, rate * 1.07, seed + 0.37, scheme, alpha, aa);
                        c = OverC(c, pb);
                    }
                }

                // the card
                float2 q = SrRot(p - o, -sway);
                float2 uv = float2(q.x / W, q.y / H) + gA;
                if (all(uv > 0.0) && all(uv < 1.0))
                {
                    float2 cu = float2(mir ? 1.0 - uv.x : uv.x, uv.y);
                    float4 r = kRect[car];
                    float px = 1.0 / max(_ScreenParams.y, 1.0);   // one pixel in p units: explicit gradients (this runs in branches)
                    half4 s = (half4)SAMPLE_TEXTURE2D_GRAD(_CarTex, sampler_CarTex, r.xy + cu * r.zw, float2(r.z / W * px, 0.0), float2(0.0, r.w / H * px));
                    half3 col = car == 0 ? Repaint(s.rgb, paint) : s.rgb;
                    col *= (half)lerp(1.0, 0.82, rowFar);          // far cars sit a step back
                    c = lerp(c, col, s.a);
                }

                // tyre smoke churning over the driven wheel(s) (in front of the body)
                if (burn > 0.0 && rowFar < 0.5)
                {
                    float2 wsp = SM_TO_SCREEN(rearUV);
                    [unroll] for (int k = 0; k < 3; k++)
                    {
                        float2 wc = wsp + float2(sin(t * 3.1 + k * 2.1 + seed * 4.0), 0.5 + 0.5 * cos(t * 2.3 + k * 1.7)) * H * float2(0.05, 0.05) + float2((k - 1.0) * H * 0.06 * sgn * sm.x, H * 0.02);
                        float d = length(p - wc) - H * (0.06 + 0.02 * sin(t * 4.0 + k));
                        half3 hi, mid, sh;
                        SmokeTones(scheme == 4 ? k + 1 : scheme, hi, mid, sh);
                        half3 pc = lerp(mid, hi, (half)smoothstep(-0.3, 0.3, dot(normalize(p - wc + 1e-5), float2(-0.55, 0.83))));
                        pc = lerp(pc, SmInk(), SrLine(d, H * 0.004, aa) * 0.7h);
                        c = lerp(c, pc, SrFill(d, aa) * 0.92h);
                    }
                }

                // turbo flames from the exhaust (pops), the Supra's always flickering
                if (burn > 0.0 && rowFar < 0.5)
                {
                    float fp = frac(t * 0.21 + seed * 3.7);
                    float on = car == 2 ? 0.55 + 0.45 * step(fp, 0.25) : (step(fp, 0.09) + step(abs(fp - 0.14), 0.025)) * 1.0;
                    float2 es = SM_TO_SCREEN(float2(mir ? 1.0 - ex.x : ex.x, ex.y));
                    float2 ed = normalize(float2(sm.x * sgn, sm.y * 0.4));
                    if (car != 1) c = OverC(c, Flame(p, es, ed, W * 0.22, t, seed, on, aa));
                }

                // headlights: on, with a double flash every few seconds (flashing cars), indicators when cruising
                float4 lt = kLight[car];
                float fp2 = frac(t * 0.16 + seed * 2.3);
                half flash = (half)(0.22 + 1.3 * (step(fp2, 0.05) + step(abs(fp2 - 0.1), 0.025)));
                float fs = H * 0.05;
                c += Flare(p, SM_TO_SCREEN(float2(mir ? 1.0 - lt.x : lt.x, lt.y)), fs, flash);
                if (car != 4) c += Flare(p, SM_TO_SCREEN(float2(mir ? 1.0 - lt.z : lt.z, lt.w)), fs, flash);
                if (lane > 0.0)
                {
                    half blink = (half)(step(0.5, frac(t * 1.4 + seed)) * step(H1(seed * 5.0), 0.5));
                    c += NlHex(255, 170, 40) * (half)exp(-length(p - SM_TO_SCREEN(float2(mir ? 1.0 - lt.x : lt.x, lt.y - 0.12))) / (H * 0.03)) * blink * 1.5h;
                }
                // the muscle car's roof bar: red / blue, alternating
                if (car == 4)
                {
                    float2 bar = SM_TO_SCREEN(float2(mir ? 0.5163 : 0.4837, 0.9719));
                    half ph = (half)step(0.5, frac(t * 2.2));
                    float2 off = float2(W * 0.09, 0.0);
                    c += NlHex(255, 50, 60) * (half)exp(-length(p - bar + off) / (H * 0.025)) * ph * 2.5h;
                    c += NlHex(60, 140, 255) * (half)exp(-length(p - bar - off) / (H * 0.025)) * (1.0h - ph) * 2.5h;
                }
                #undef SM_TO_SCREEN
            }

            // One depth row: cars spaced G ground units apart at depth gz (screen ground y = h - 1/gz), moving v units / s.
            // kind 0 = burnouts, 1 = a cruising lane. Draws the car of this pixel's cell and its two neighbours.
            void Row(float2 p, inout half3 c, float h, float gz, float spacing, float v, float fill, int kind, float rowId,
                     float worldH, float rowFar, float t, float aa)
            {
                float yg = h - 1.0 / gz;
                if (p.y > yg + worldH / gz * 7.5 || p.y < yg - worldH / gz * 0.3) return;
                float off = v * t;
                float gx = p.x * gz + _SmPan.x - off;
                float k0 = floor(gx / spacing + 0.5);
                float period = 360.0 / spacing;
                float cell = spacing / gz;
                // this cell's car and both neighbours, always in the same (ascending) order: no seams where they overlap
                [unroll] for (int j = -1; j <= 1; j++)
                {
                    float k = k0 + j;
                    float kk = fmod(fmod(k, period) + period, period);
                    float hs = H1(kk * 1.37 + rowId * 17.0);
                    if (hs > fill) continue;
                    float h2 = H1(kk * 2.71 + rowId * 5.0), h3 = H1(kk * 0.53 + rowId * 11.0), h4 = H1(kk * 3.91 + rowId * 3.0);
                    int car;
                    bool mir;
                    int paint = 0;
                    if (kind == 1)
                    {
                        // cruising: mostly BMWs (the M2 in five paints), a GT-R or a Supra now and then; nose to where it goes
                        car = h2 < 0.62 ? 0 : h2 < 0.82 ? 3 : 2;
                        bool left = v < 0.0;
                        mir = car == 3 ? left : !left;
                        paint = car == 0 ? (int)floor(h3 * 5.0) : 0;
                    }
                    else
                    {
                        car = h2 < 0.28 ? 0 : h2 < 0.5 ? 1 : h2 < 0.68 ? 2 : h2 < 0.84 ? 3 : 4;
                        if (car == 4 && rowFar > 0.5) car = 1;       // the cut-off muscle car only up close
                        mir = h3 < 0.5 && car != 4;
                        paint = car == 0 ? (int)floor(h4 * 3.0) : 0;
                    }
                    float gc = k * spacing + (h4 - 0.5) * spacing * 0.3;
                    float2 G = float2((gc + off - _SmPan.x) / gz, yg + (h3 - 0.5) * 0.15 / gz);
                    float H = worldH / gz * (0.88 + 0.24 * h2);
                    int scheme = car == 3 ? 5 : (int)floor(H1(kk * 4.3 + rowId) * 5.0);
                    Car(p, c, car, mir, G, H, frac(kk * 0.618 + rowId * 0.31), t, kind == 0 ? 1.0 : 0.0, kind == 1 ? 1.0 : 0.0, scheme, paint, rowFar, cell, aa);
                }
            }

            // ---------------------------------------------------------------- flying parts (C# slots)
            half3 Parts(half3 c, float2 p, float aa)
            {
                [loop] for (int i = 0; i < 6; i++)
                {
                    float4 P = _SmPart[i], B = _SmPartB[i];
                    if (B.y < 0.01) continue;
                    float s = B.x;
                    float2 q = p - P.xy;
                    if (dot(q, q) > s * s * 1.6) continue;
                    q = SrRot(q, -P.z) / s;
                    int kind = (int)(P.w + 0.5);
                    float d;
                    half3 col;
                    if (kind == 0)
                    {
                        // a tyre: black ring, grey rim, a red stripe
                        float r = length(q);
                        d = r - 0.5;
                        col = r < 0.26 ? NlHex(190, 196, 206) : NlHex(26, 26, 32);
                        col = lerp(col, NlHex(231, 40, 50), (half)(step(abs(r - 0.29), 0.025)));
                        float spoke = abs(frac(atan2(q.y, q.x) / 6.2832 * 5.0) - 0.5);
                        col = lerp(col, NlHex(90, 96, 110), (half)(step(r, 0.25) * step(spoke, 0.12)));
                    }
                    else if (kind == 1)
                    {
                        // a nut: a hexagon with a hole
                        float2 a = abs(q);
                        d = max(a.x * 0.866 + a.y * 0.5, a.y) - 0.38;
                        col = length(q) < 0.15 ? NlHex(30, 40, 70) : NlHex(206, 212, 224);
                    }
                    else if (kind == 2)
                    {
                        // a spoiler: a wing with two endplates
                        d = min(SrBox(q, float2(0.5, 0.07)), min(SrBox(q - float2(-0.42, -0.12), float2(0.04, 0.16)), SrBox(q - float2(0.42, -0.12), float2(0.04, 0.16))));
                        col = NlHex(28, 30, 40);
                    }
                    else if (kind == 3)
                    {
                        // a hubcap: chrome disc, five spokes
                        float r = length(q);
                        d = r - 0.45;
                        float spoke = abs(frac(atan2(q.y, q.x) / 6.2832 * 5.0) - 0.5);
                        col = lerp(NlHex(226, 232, 242), NlHex(120, 130, 150), (half)(step(spoke, 0.1) * step(0.1, r)));
                    }
                    else
                    {
                        // a turbo: the snail housing, its spiral, the outlet
                        float r = length(q - float2(-0.05, 0.0));
                        d = min(r - 0.36, SrBox(q - float2(0.3, 0.2), float2(0.16, 0.1)));
                        float spiral = abs(frac(r * 6.0 - atan2(q.y, q.x - 0.05) / 6.2832) - 0.5);
                        col = lerp(NlHex(206, 210, 220), NlHex(120, 126, 140), (half)step(spiral, 0.14));
                        col = lerp(col, NlHex(255, 140, 40), (half)step(r, 0.08));
                    }
                    half a = SrFill(d * s, aa) * (half)B.y;
                    col = lerp(col, SmInk(), SrLine(d * s, s * 0.04, aa));
                    c = lerp(c, col, a);
                }
                return c;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                half amt = SmAt(i.uv);
                if (amt < 0.001h) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float aa = max(fwidth(p.y), 1e-5) * 1.2;
                float h = 0.6 + _SmPan.y;

                half3 c = p.y >= h ? Sky(p, h, t, aa) : Floor(p, h, t, aa);
                if (p.y > h) c = Air(c, p, t, aa);
                c = Arena(c, p, h, t, aa);
                float ls = max(_SmFlash.z, 0.0);
                // the depth rows, far to near (SmokeShowController.rows)
                [loop] for (int r = 0; r < 5; r++)
                {
                    float4 R = _SmRow[r], B = _SmRowB[r];
                    if (R.x <= 0.0) continue;
                    Row(p, c, h, R.x, R.y, B.x * ls, R.z, (int)(B.y + 0.5), B.z, R.w, B.w, t, aa);
                }
                c = Parts(c, p, aa);

                c = SmCalm(c, i.uv, 1.0h);
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
