// "Toy Kingdom" (design 21, level 3 of 3.15 / 3.16): the painting behind everything - a world built of toy bricks under a
// bright blue sky. Every shape is a BRICK BUILD (studs along every top edge, joints between the courses):
//   sky       clear toy blue; candy brick CLOUDS (stacked bricks in white, yellow, pink, sky blue, mint, lilac, studs on top)
//             drifting slowly in two layers; tiny bricks FLOATING far away, turning and bobbing; brick hot-air balloons
//   far       stepped brick mountains with white plate snowcaps, pale with the distance
//   landmarks (along the panorama, so every turn of the camera shows something) a CASTLE on a stepped hill (towers with
//             stepped red / blue roofs, waving flags), a GOLDEN GATE brick bridge between two hills over a bay with cars
//             crossing, a stepped RAINBOW arch, a WINDMILL hill with turning sails
//   hills     THREE rows of studded brick hills, far to near (each lower, bigger, faster), crowded with brick houses and
//             block trees, each row filling the screen below its crest, and a pale valley haze over the bottom - the way
//             Brick Meadow's backdrop does it (12-12: the user did not want a ground plane seen far below)
// Everything slides as the camera turns and travels (_NlBackdrop), each layer at its own rate; motion is slow. A calm veil
// round the runner keeps the track the clearest thing on screen. No red near the track: red shows only far away.
Shader "ToyKingdomCheckpoint/Backdrop"
{
    Properties
    {
        _Calm ("Calm: veil on the hill rows below the horizon, extra round the runner, sky veil, unused", Vector) = (0.3, 0.16, 0.0, 0)
        _Life ("Life: floating bricks, balloons, cars, sails", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "TkBackdrop"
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
            #include "Assets/ToyKingdomCheckpoint/Shaders/TkCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Calm, _Life;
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

            float H1(float x) { return PixHash2(float2(x, x * 0.618 + 3.1)); }

            // A row of stud bumps standing on the line y = top (side view): pitch, coverage.
            half StudBumps(float x, float y, float top, float pitch, float aa)
            {
                float fx = (frac(x / pitch) - 0.5) * pitch;
                float d = max(abs(fx) - pitch * 0.3, max(top - y, y - top - pitch * 0.24));
                return SrFill(d, aa);
            }

            // Plastic shading of a block face seen from the side: lighter at the top of each course, a joint line under it.
            half3 Course(half3 c, float fy, float jd, float aa)
            {
                c *= (half)lerp(0.86, 1.05, fy);
                return lerp(c, c * 0.62h, SrLine(jd, 0.0006, aa));
            }

            // a cloud brick's candy colour (brick bi of course row): mostly white, the rest soft bright toy colours
            half3 CloudBrick(float bi, float row, float seed)
            {
                float h = H1(bi * 3.7 + row * 11.0 + seed * 1.3);
                return h < 0.3 ? NlHex(255, 255, 255) : (h < 0.44 ? NlHex(255, 216, 96) : (h < 0.58 ? NlHex(255, 156, 196)
                     : (h < 0.72 ? NlHex(124, 202, 255) : (h < 0.86 ? NlHex(140, 228, 152) : NlHex(196, 164, 255)))));
            }

            // ------------------------------------------------------------ a brick cloud: three courses of candy bricks
            // q = relative to the cloud's foot centre, s = its size (screen units). rgb + coverage.
            half4 BrickCloud(float2 q, float s, float seed, float aa)
            {
                q /= s;
                float a = aa / s;
                if (q.y < -0.05 || q.y > 0.9 || abs(q.x) > 1.35) return 0;
                float row = floor(q.y / 0.25);
                float w0 = 1.0, w1 = 0.55 + 0.3 * H1(seed + 1.0), w2 = 0.25 + 0.2 * H1(seed + 2.0);
                float o1 = (H1(seed + 3.0) - 0.5) * 0.5, o2 = o1 + (H1(seed + 4.0) - 0.5) * 0.4;
                bool three = H1(seed + 5.0) > 0.35;
                float w = row < 0.5 ? w0 : (row < 1.5 ? w1 : (three ? w2 : -1.0));
                float o = row < 0.5 ? 0.0 : (row < 1.5 ? o1 : o2);
                half cov = row < 2.5 && w > 0.0 ? SrFill(max(abs(q.x - o) - w, max(-q.y, q.y - (row + 1.0) * 0.25)), a) : 0.0h;
                // the studs on top of the course below, where this course does not cover them
                float rb = row - 1.0;
                half stud = 0.0h;
                half3 sc = NlHex(255, 255, 255);
                if (rb >= 0.0 && rb <= 2.0)
                {
                    float wb = rb < 0.5 ? w0 : (rb < 1.5 ? w1 : (three ? w2 : -1.0));
                    float ob = rb < 0.5 ? 0.0 : (rb < 1.5 ? o1 : o2);
                    if (wb > 0.0)
                        stud = StudBumps(q.x - ob + 7.0, q.y, (rb + 1.0) * 0.25, 0.16, a) * (half)step(abs(q.x - ob), wb - 0.05) * (1.0h - cov);
                    sc = CloudBrick(floor((q.x + rb * 0.21) / 0.42), rb, seed) * 1.06h;   // a stud is its brick's colour
                }
                float fy = frac(q.y / 0.25);
                // each brick its own candy colour, the underside a touch shaded
                half3 c = CloudBrick(floor((q.x + row * 0.21) / 0.42), row, seed) * (half)lerp(0.8, 1.0, saturate(0.35 + q.y * 0.9));
                c *= (half)lerp(0.9, 1.04, fy);
                c = lerp(c, c * 0.8h, SrLine(min(fy, 1.0 - fy) * 0.25, 0.006, a));
                float jx = frac((q.x + row * 0.21) / 0.42);
                c = lerp(c, c * 0.84h, SrLine(min(jx, 1.0 - jx) * 0.42, 0.005, a));
                c = lerp(c, sc, stud * (1.0h - cov));
                return half4(c, max(cov, stud));
            }

            // ------------------------------------------------------------ a tiny brick floating far away (side view, tilted)
            half4 FloatBrick(float2 q, float s, float ang, half3 col, float aa)
            {
                q = SrRot(q, ang) / s;
                float a = aa / s;
                float wbody = 1.0, hb = 0.6;
                half body = SrFill(SrBox(q, float2(wbody, hb * 0.5)), a);
                half studs = StudBumps(q.x + 7.0 + 0.25, q.y, hb * 0.5, 0.5, a) * (half)step(abs(q.x), wbody);
                half cov = max(body, studs);
                if (cov <= 0.0h) return 0;
                half3 c = col * (half)lerp(0.72, 1.08, saturate(q.y / hb + 0.5));
                c = lerp(c, col * 1.15h, studs * (1.0h - body));
                return half4(c, cov);
            }

            // ------------------------------------------------------------ a house (side view) on ground at ly = 0
            half4 House(float lx, float ly, float s, float seed, float aa)
            {
                lx /= s; ly /= s;
                float a = aa / s;
                if (abs(lx) > 1.4 || ly < -0.1 || ly > 2.2) return 0;
                float hw = 0.8 + 0.3 * H1(seed), wh = 0.7 + 0.35 * H1(seed + 1.0);
                float wk = H1(seed + 2.0);
                half3 wall = wk < 0.3 ? NlHex(248, 246, 238) : (wk < 0.55 ? NlHex(255, 222, 90) : (wk < 0.75 ? NlHex(150, 214, 246) : NlHex(255, 190, 210)));
                float rk = H1(seed + 3.0);
                half3 roof = rk < 0.4 ? TkRed() : (rk < 0.65 ? NlHex(46, 116, 230) : (rk < 0.85 ? NlHex(53, 178, 76) : NlHex(255, 138, 34)));
                half cw = SrFill(max(abs(lx) - hw, max(-ly, ly - wh)), a);
                half3 c = wall * (half)lerp(0.82, 1.0, saturate(ly / wh));
                float fy = frac(ly / 0.2);
                c = lerp(c, c * 0.8h, SrLine(min(fy, 1.0 - fy) * 0.2, 0.012, a));
                // windows + the door
                float wx = frac((lx + 2.0) / 0.5) - 0.5;
                half win = SrFill(SrBox(float2(wx * 0.5, ly - wh * 0.62), float2(0.09, 0.1)), a) * (half)step(abs(lx), hw - 0.12);
                c = lerp(c, NlHex(60, 120, 200), win);
                c = lerp(c, NlHex(122, 74, 42), SrFill(SrBox(float2(lx - hw * 0.35 * (H1(seed + 6.0) - 0.5), ly - 0.18), float2(0.11, 0.2)), a));
                // a stepped roof: three courses, studs on each
                half cr = 0.0h;
                half3 rc = roof;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float rw = hw * (1.12 - k * 0.32), y0 = wh + k * 0.22;
                    half rk2 = SrFill(max(abs(lx) - rw, max(y0 - ly, ly - y0 - 0.22)), a);
                    half st = StudBumps(lx + 7.0, ly, y0 + 0.22, 0.2, a) * (half)step(abs(lx), rw - 0.06) * (half)step(k == 2 ? 0.0 : hw * (1.12 - (k + 1) * 0.32), abs(lx));
                    cr = max(cr, max(rk2, st));
                    rc = lerp(rc, roof * (half)lerp(0.78, 1.05, saturate((ly - y0) / 0.22)), rk2);
                }
                half cov = max(cw, cr);
                c = lerp(c, rc, cr * (1.0h - cw));
                return half4(c, cov);
            }

            // ------------------------------------------------------------ a block tree (side view): trunk + stacked crowns
            half4 Tree(float lx, float ly, float s, float seed, float aa)
            {
                lx /= s; ly /= s;
                float a = aa / s;
                if (abs(lx) > 1.2 || ly < -0.1 || ly > 2.6) return 0;
                half3 trunkC = NlHex(122, 74, 42);
                half ct = SrFill(max(abs(lx) - 0.12, max(-ly, ly - 0.9)), a);
                half3 c = trunkC * (half)lerp(0.8, 1.0, saturate(lx * 4.0 + 0.5));
                half cov = ct;
                float typ = H1(seed + 1.0);
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float w = (k == 0 ? 0.95 : (k == 1 ? 0.72 : 0.42)) * (0.85 + 0.3 * H1(seed + k * 3.0));
                    float y0 = 0.75 + k * 0.42, h = 0.42;
                    float ck = H1(seed + k * 7.0 + 11.0);
                    half3 cc = typ < 0.55 ? (ck < 0.5 ? TkGrass() : TkGrassD())
                                          : (ck < 0.25 ? TkGrass() : (ck < 0.5 ? NlHex(255, 138, 34) : (ck < 0.75 ? NlHex(255, 203, 31) : NlHex(46, 116, 230))));
                    // a crown course: two or three blocks side by side, joints between them
                    half cb = SrFill(max(abs(lx) - w, max(y0 - ly, ly - y0 - h)), a);
                    half st = StudBumps(lx + 7.0, ly, y0 + h, 0.2, a) * (half)step(abs(lx), w - 0.06);
                    if (k < 2) st *= (half)step((k == 0 ? 0.72 : 0.42) * 1.15, abs(lx));
                    half3 blk = cc * (half)lerp(0.78, 1.06, saturate((ly - y0) / h));
                    float jx = frac((lx + 7.0 + k * 0.2) / 0.5);
                    blk = lerp(blk, blk * 0.7h, SrLine(min(jx, 1.0 - jx) * 0.5, 0.015, a));
                    c = lerp(c, blk, max(cb, st));
                    cov = max(cov, max(cb, st));
                }
                return half4(c, cov);
            }

            // ------------------------------------------------------------ stepped hills with houses and trees on them
            // X = the layer's panorama coordinate, yr = height above its base line. Returns rgb + coverage.
            half4 Hills(float X, float yr, float seed, float scale, float amp, float aa, half3 grassC, half3 grassD, bool dress)
            {
                float bw = 0.022 * max(scale / 0.9, 1.0);   // nearer rows: bigger blocks, bricks stay 2:1
                float xq = (floor(X / bw) + 0.5) * bw;
                float n = SrFbm(float2(xq * 2.2 + seed, seed * 1.7));
                float bh = 0.011 * scale;
                float h = floor((0.03 + 0.11 * n * amp) * scale / bh) * bh;
                half4 o = 0;
                half body = SrFill(yr - h, aa);
                half stud = StudBumps(X + 7.0, yr, h, bw * 0.5, aa) * (1.0h - body);
                if (body > 0.0h || stud > 0.0h)
                {
                    float fy = frac(yr / bh);
                    half3 c = lerp(grassD, grassC, (half)saturate(yr / max(h, 1e-3) * 1.2));
                    // under the green courses the hill is BUILT: sand / tan bricks, now and then a bright one (like the islands)
                    if (h - yr > max(bh * 2.0, h * 0.45))
                    {
                        float br = floor(yr / bh);
                        float bi = floor(X / bw + br * 0.5);
                        float hb = H1(bi * 1.31 + br * 7.7 + seed);
                        c = hb < 0.45 ? NlHex(226, 200, 140) : (hb < 0.72 ? NlHex(204, 174, 112) : (hb < 0.86 ? NlHex(240, 224, 174)
                          : lerp(TkAny(floor(H1(bi + br * 3.0 + seed * 2.0) * 8.0)), NlHex(226, 200, 140), 0.25h)));
                    }
                    c = Course(c, fy, min(fy, 1.0 - fy) * bh, aa);
                    float fx = frac(X / bw + floor(yr / bh) * 0.5);
                    c = lerp(c, c * 0.8h, SrLine(min(fx, 1.0 - fx) * bw, 0.0005, aa));
                    o = half4(lerp(c, grassC * 1.1h, stud), max(body, stud));
                }
                if (!dress) return o;
                // houses and trees standing on the hill: one per cell, at the hill's height there
                float cw = 0.06 * max(scale, 0.9);   // a cell per house / tree, wider on the nearer, bigger rows
                [loop] for (int k = 0; k < 3; k++)
                {
                    float ci = floor(X / cw) + (float)k - 1.0;
                    float hx = (ci + 0.3 + 0.4 * H1(ci + seed)) * cw;
                    float hq = (floor(hx / bw) + 0.5) * bw;
                    float hh = floor((0.03 + 0.11 * amp * SrFbm(float2(hq * 2.2 + seed, seed * 1.7))) * scale / bh) * bh;
                    float pick = H1(ci * 1.37 + seed);
                    half4 it = 0;
                    float sz = 0.018 * scale * (0.8 + 0.4 * H1(ci + seed + 5.0));
                    [branch] if (pick < 0.45) it = House(X - hx, yr - hh + 0.001, sz, ci + seed, aa);
                    else if (pick < 0.92) it = Tree(X - hx, yr - hh + 0.001, sz, ci + seed, aa);
                    o.rgb = lerp(o.rgb, it.rgb, it.a);
                    o.a = max(o.a, it.a);
                }
                return o;
            }

            // ------------------------------------------------------------ the castle on its stepped hill (local coords)
            half4 Castle(float2 q, float t, float aa)
            {
                if (abs(q.x) > 0.3 || q.y < -0.02 || q.y > 0.36) return 0;
                half3 wallC = NlHex(240, 208, 130), wallD = NlHex(206, 168, 96);
                half4 o = 0;
                // the hill: three green courses, a white stair up the front
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float w = 0.27 - k * 0.06, y0 = k * 0.018;
                    half hc = SrFill(max(abs(q.x) - w, max(y0 - q.y, q.y - y0 - 0.018)), aa);
                    half st = StudBumps(q.x + 7.0, q.y, y0 + 0.018, 0.008, aa) * (half)step(abs(q.x), w);
                    half3 g = lerp(TkGrassD(), TkGrass(), (half)saturate((q.y - y0) / 0.018));
                    o.rgb = lerp(o.rgb, g, max(hc, st)); o.a = max(o.a, max(hc, st));
                }
                float sx = q.x + 0.02;
                half stair = SrFill(max(abs(sx) - 0.012, max(-q.y, q.y - 0.054)), aa);
                o.rgb = lerp(o.rgb, lerp(NlHex(230, 236, 240), NlHex(180, 190, 200), (half)step(0.5, frac(q.y / 0.006))), stair);
                // the curtain wall with crenels and a gate
                float wy = 0.054;
                half wall = SrFill(max(abs(q.x) - 0.15, max(wy - q.y, q.y - wy - 0.07)), aa);
                half cren = SrFill(max(abs(q.x) - 0.15, max(wy + 0.07 - q.y, q.y - wy - 0.08)), aa) * (half)step(0.5, frac(q.x / 0.014));
                half3 wc = lerp(wallD, wallC, (half)saturate((q.y - wy) / 0.08));
                float fy = frac((q.y - wy) / 0.009);
                wc = lerp(wc, wc * 0.82h, SrLine(min(fy, 1.0 - fy) * 0.009, 0.0005, aa));
                o.rgb = lerp(o.rgb, wc, max(wall, cren)); o.a = max(o.a, max(wall, cren));
                half gate = SrFill(length(float2(q.x + 0.02, max(q.y - wy - 0.022, 0.0))) - 0.016, aa) * (half)step(wy, q.y);
                o.rgb = lerp(o.rgb, NlHex(80, 50, 40), gate);
                // five towers: body, crenels, a stepped roof, a flag
                [unroll] for (int i = 0; i < 5; i++)
                {
                    float tx = (i - 2.0) * 0.066 + (i == 2 ? 0.0 : 0.006 * (i - 2.0));
                    float th = i == 2 ? 0.25 : (i == 1 || i == 3 ? 0.19 : 0.15);
                    float tw = i == 2 ? 0.03 : 0.022;
                    float2 tq = float2(q.x - tx, q.y - wy);
                    half tb = SrFill(max(abs(tq.x) - tw, max(-tq.y, tq.y - th)), aa);
                    half3 tc = lerp(wallD, wallC, (half)saturate(0.4 + tq.x / tw * 0.4));
                    float tfy = frac(tq.y / 0.009);
                    tc = lerp(tc, tc * 0.82h, SrLine(min(tfy, 1.0 - tfy) * 0.009, 0.0005, aa));
                    half win = SrFill(length(float2(tq.x, max(tq.y - th * 0.7, 0.0))) - 0.0055, aa) * (half)step(th * 0.62, tq.y) * (half)step(tq.y, th * 0.78);
                    tc = lerp(tc, NlHex(60, 40, 50), win);
                    half3 roofC = (i % 2 == 0) ? TkRed() : NlHex(46, 116, 230);
                    half rr = 0.0h;
                    half3 rc = roofC;
                    [unroll] for (int k = 0; k < 4; k++)
                    {
                        float rw = tw * (1.25 - k * 0.3), ry = th + k * 0.012;
                        half rk = SrFill(max(abs(tq.x) - rw, max(ry - tq.y, tq.y - ry - 0.012)), aa);
                        rr = max(rr, rk);
                        rc = lerp(rc, roofC * (half)lerp(0.75, 1.05, saturate((tq.y - ry) / 0.012)), rk);
                    }
                    rr = max(rr, StudBumps(tq.x + 7.0, tq.y, th + 0.048, 0.006, aa) * (half)step(abs(tq.x), tw * 0.2));
                    // the flag: a pole and a waving pennant
                    float py = tq.y - th - 0.05;
                    half pole = SrFill(max(abs(tq.x) - 0.0012, max(-py, py - 0.03)), aa);
                    float fx = tq.x;
                    float wave = 0.003 * sin(fx * 300.0 - t * 4.0 + i);
                    half flag = SrFill(max(max(-fx, fx - 0.022), abs(py - 0.024 - wave) - 0.006 * (1.0 - fx / 0.022)), aa);
                    half3 flagC = (i % 2 == 0) ? NlHex(255, 203, 31) : TkRed();
                    half tov = max(tb, rr);
                    half3 cc = lerp(tc, rc, rr * (1.0h - tb));
                    o.rgb = lerp(o.rgb, cc, tov); o.a = max(o.a, tov);
                    o.rgb = lerp(o.rgb, NlHex(90, 90, 100), pole); o.a = max(o.a, pole);
                    o.rgb = lerp(o.rgb, flagC, flag); o.a = max(o.a, flag);
                }
                return o;
            }

            // ------------------------------------------------------------ the golden gate brick bridge over a bay
            half4 Bridge(float2 q, float t, float aa, half life)
            {
                if (abs(q.x) > 0.36 || q.y < -0.03 || q.y > 0.22) return 0;
                half3 orange = NlHex(236, 92, 46), orangeD = NlHex(186, 60, 36);
                half4 o = 0;
                // the bay under it
                half bay = SrFill(max(abs(q.x) - 0.3, max(-q.y - 0.03, q.y - 0.004)), aa);
                float wv = frac((q.x * 60.0 + t * 0.15) + floor(q.y / 0.006) * 0.37);
                half3 wc = lerp(NlHex(46, 150, 236), NlHex(28, 112, 210), (half)saturate(-q.y / 0.03));
                wc = lerp(wc, NlHex(220, 242, 255), (half)(step(0.82, wv) * step(0.5, frac(q.y / 0.006))) * 0.7h);
                o = half4(wc, bay);
                // the two hills it joins
                [unroll] for (int e = 0; e < 2; e++)
                {
                    float ex = (e == 0 ? -1.0 : 1.0);
                    float2 hq = float2(q.x * ex - 0.29, q.y + 0.03);
                    [unroll] for (int k = 0; k < 4; k++)
                    {
                        float w = 0.08 - k * 0.012, y0 = k * 0.014;
                        float cx = 0.0 + k * 0.012;
                        half hc = SrFill(max(abs(hq.x - cx) - w, max(y0 - hq.y, hq.y - y0 - 0.014)), aa);
                        half st = StudBumps(hq.x + 7.0, hq.y, y0 + 0.014, 0.007, aa) * (half)step(abs(hq.x - cx), w);
                        o.rgb = lerp(o.rgb, lerp(TkGrassD(), TkGrass(), (half)saturate((hq.y - y0) / 0.014)), max(hc, st));
                        o.a = max(o.a, max(hc, st));
                    }
                }
                // the deck with its railing and cars
                float dy = q.y - 0.03;
                half deck = SrFill(max(abs(q.x) - 0.3, abs(dy) - 0.005), aa);
                o.rgb = lerp(o.rgb, lerp(orangeD, orange, (half)saturate(dy / 0.01 + 0.5)), deck); o.a = max(o.a, deck);
                float cx = frac(q.x * 18.0 - t * 0.05 * life);
                half car = SrFill(max(abs(cx - 0.5) * 0.055 - 0.004, abs(dy - 0.008) - 0.0025), aa) * (half)step(abs(q.x), 0.29);
                half3 carC = TkAny(floor(q.x * 18.0 - t * 0.05 * life));
                o.rgb = lerp(o.rgb, carC, car); o.a = max(o.a, car);
                // the towers: two legs with cross beams, stepped tops
                [unroll] for (int i = 0; i < 2; i++)
                {
                    float tx = (i == 0 ? -0.15 : 0.15);
                    float2 tq = float2(q.x - tx, q.y);
                    half legs = SrFill(max(abs(abs(tq.x) - 0.009) - 0.004, max(-tq.y - 0.03, tq.y - 0.19)), aa);
                    half beams = 0.0h;
                    [unroll] for (int b = 0; b < 3; b++) beams = max(beams, SrFill(max(abs(tq.x) - 0.013, abs(tq.y - 0.08 - b * 0.045) - 0.0035), aa));
                    half cap = SrFill(max(abs(tq.x) - 0.015, abs(tq.y - 0.192) - 0.004), aa);
                    half studs = StudBumps(tq.x + 7.0, tq.y, 0.196, 0.006, aa) * (half)step(abs(tq.x), 0.015);
                    half tw = max(max(legs, beams), max(cap, studs));
                    half3 tc = lerp(orangeD, orange, (half)saturate(0.5 + tq.x * 40.0));
                    float fy = frac(tq.y / 0.008);
                    tc = lerp(tc, tc * 0.8h, SrLine(min(fy, 1.0 - fy) * 0.008, 0.0004, aa));
                    o.rgb = lerp(o.rgb, tc, tw); o.a = max(o.a, tw);
                }
                // the main cables: stepped (brick courses) catenaries tower to tower and down to the shore, hangers below
                float ax = abs(q.x);
                float cy;
                if (ax < 0.15) cy = 0.035 + 0.15 * pow(ax / 0.15, 2.0);
                else cy = 0.185 - (ax - 0.15) / 0.14 * 0.15;
                float cyq = floor(cy / 0.004) * 0.004;
                half cable = SrFill(max(abs(q.y - cyq) - 0.0022, ax - 0.29), aa);
                o.rgb = lerp(o.rgb, orange * 1.05h, cable); o.a = max(o.a, cable);
                float hx = frac(q.x / 0.008);
                half hanger = SrFill(min(hx, 1.0 - hx) * 0.008 - 0.0006, aa) * (half)step(0.035, q.y) * (half)step(q.y, cyq) * (half)step(ax, 0.29);
                o.rgb = lerp(o.rgb, orangeD, hanger * 0.8h); o.a = max(o.a, hanger * 0.8h);
                return o;
            }

            // ------------------------------------------------------------ a stepped brick rainbow
            half4 Rainbow(float2 q, float aa)
            {
                float r = length(q);
                if (r > 0.2 || q.y < 0.0) return 0;
                float band = floor((r - 0.1) / 0.0165);
                if (band < 0.0 || band > 5.0) return 0;
                // the courses: the arc broken into short bricks
                float ang = atan2(q.y, q.x);
                float ra = 0.1 + band * 0.0165;
                half cov = SrFill(abs(r - ra - 0.0083) - 0.0078, aa);
                half3 c = band < 0.5 ? NlHex(126, 90, 224) : (band < 1.5 ? NlHex(46, 116, 230) : (band < 2.5 ? NlHex(53, 178, 76) : (band < 3.5 ? NlHex(255, 203, 31) : (band < 4.5 ? NlHex(255, 138, 34) : TkRed()))));
                float fa = frac(ang / 0.13 + band * 0.5);
                c = lerp(c, c * 0.72h, SrLine(min(fa, 1.0 - fa) * 0.13 * r, 0.0005, aa));
                c *= (half)lerp(0.85, 1.06, saturate((r - ra) / 0.0165));
                return half4(c, cov);
            }

            // ------------------------------------------------------------ the windmill hill
            half4 Windmill(float2 q, float t, float aa, half life)
            {
                if (abs(q.x) > 0.13 || q.y < -0.01 || q.y > 0.27) return 0;
                half4 o = 0;
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float w = 0.12 - k * 0.03, y0 = k * 0.016;
                    half hc = SrFill(max(abs(q.x) - w, max(y0 - q.y, q.y - y0 - 0.016)), aa);
                    half st = StudBumps(q.x + 7.0, q.y, y0 + 0.016, 0.008, aa) * (half)step(abs(q.x), w);
                    o.rgb = lerp(o.rgb, lerp(TkGrassD(), TkGrass(), (half)saturate((q.y - y0) / 0.016)), max(hc, st));
                    o.a = max(o.a, max(hc, st));
                }
                // the tower: white bricks narrowing, a red stepped cap
                float ty = q.y - 0.048;
                float tw = 0.028 - ty * 0.06;
                half tower = SrFill(max(abs(q.x) - tw, max(-ty, ty - 0.12)), aa);
                half3 tc = lerp(NlHex(220, 226, 232), NlHex(252, 252, 250), (half)saturate(0.5 + q.x / tw * 0.5));
                float fy = frac(ty / 0.009);
                tc = lerp(tc, tc * 0.82h, SrLine(min(fy, 1.0 - fy) * 0.009, 0.0005, aa));
                o.rgb = lerp(o.rgb, tc, tower); o.a = max(o.a, tower);
                half cap = SrFill(max(abs(q.x) - 0.022 + (ty - 0.12) * 0.5, max(0.12 - ty, ty - 0.145)), aa);
                o.rgb = lerp(o.rgb, TkRed(), cap); o.a = max(o.a, cap);
                // the sails: four plates turning slowly round the hub
                float2 hq = q - float2(0.0, 0.048 + 0.11);
                float ang = t * 0.5 * life;
                half sails = 0.0h;
                [unroll] for (int s = 0; s < 4; s++)
                {
                    float2 sq = SrRot(hq, ang + s * 1.5708);
                    sails = max(sails, SrFill(max(abs(sq.x - 0.006) - 0.008, max(-sq.y + 0.008, sq.y - 0.085)), aa));
                    sails = max(sails, SrFill(max(abs(sq.x) - 0.0015, max(-sq.y, sq.y - 0.085)), aa));
                }
                o.rgb = lerp(o.rgb, NlHex(255, 248, 236), sails); o.a = max(o.a, sails);
                half hub = SrFill(length(hq) - 0.006, aa);
                o.rgb = lerp(o.rgb, NlHex(122, 74, 42), hub); o.a = max(o.a, hub);
                return o;
            }

            // ------------------------------------------------------------ a brick hot-air balloon
            half4 Balloon(float2 q, float seed, float aa)
            {
                if (abs(q.x) > 0.05 || q.y < -0.03 || q.y > 0.1) return 0;
                // a stepped circle: each course a brick row, its width the circle's at that height
                float row = floor((q.y - 0.02) / 0.0085);
                float yc = (row + 0.5) * 0.0085 + 0.02 - 0.05;
                float w = sqrt(max(0.0, 0.045 * 0.045 - yc * yc));
                half body = SrFill(max(abs(q.x) - w, max(0.02 - q.y, q.y - 0.1)), aa) * (half)step(0.0, w - 0.001);
                half3 c = fmod(row + floor(seed * 3.0), 3.0) < 1.0 ? NlHex(255, 203, 31) : (fmod(row + floor(seed * 3.0), 3.0) < 2.0 ? NlHex(255, 125, 182) : NlHex(47, 184, 234));
                c *= (half)lerp(0.78, 1.08, saturate(0.5 - q.x / max(w, 1e-3) * 0.45));
                half basket = SrFill(SrBox(q - float2(0.0, -0.016), float2(0.01, 0.007)), aa);
                half ropes = SrFill(abs(abs(q.x) - 0.009 - (q.y + 0.009) * 0.3) - 0.0006, aa) * (half)step(-0.009, q.y) * (half)step(q.y, 0.022);
                half4 o = half4(c, body);
                o.rgb = lerp(o.rgb, NlHex(122, 74, 42), basket); o.a = max(o.a, basket);
                o.rgb = lerp(o.rgb, NlHex(90, 70, 60), ropes); o.a = max(o.a, ropes);
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float level;
                half amt = NlAt(i.uv, level);
                if (amt < 0.001h || abs(level - kTkLevel) > 0.5) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float pan = (_NlBackdrop.x + _NlBackdrop.z) * A;
                float lift = clamp(_NlBackdrop.w * 0.1, -0.08, 0.08);
                float aa = max(fwidth(p.y), 1e-5) * 1.2;
                float hy = 0.44 - lift * 0.3;
                half life = (half)_Life.x;
                // ---------------------------------------------------------- three rows of brick hills, NEAR to far
                // Each row fills everything below its crest (Brick Meadow's way: no ground plane seen far below), so they are
                // drawn front to back and a pixel a nearer row covers skips the rows (and the sky) behind it.
                half3 front = 0;
                half fa = 0.0h;
                half veil = (half)_Calm.x * 0.35h;   // the rows below the horizon sit a little back from the track
                [loop] for (int r = 0; r < 3; r++)
                {
                    // row r: base line, its tallest reach (crest + houses / trees), panorama rate + offset, seed, block size,
                    // height, grass colours, haze
                    float base = r == 0 ? hy - 0.22 : (r == 1 ? hy - 0.1 : hy - 0.012);
                    float reach = r == 0 ? 0.3 : (r == 1 ? 0.26 : 1.0);
                    if (fa >= 0.999h) break;
                    if (p.y > base + reach) continue;
                    float par = r == 0 ? 1.0 : (r == 1 ? 0.8 : 0.62);
                    float off = r == 0 ? 8.1 : (r == 1 ? 3.7 : 0.0);
                    float seed = r == 0 ? 37.0 : (r == 1 ? 23.0 : 11.0);
                    float scale = r == 0 ? 2.0 : (r == 1 ? 1.4 : 0.9);
                    float amp = r == 0 ? 0.6 : (r == 1 ? 0.8 : 1.0);
                    half3 gc = r == 0 ? NlHex(76, 190, 96) : (r == 1 ? NlHex(146, 210, 72) : TkGrass());
                    half3 gd = r == 0 ? NlHex(46, 150, 72) : (r == 1 ? NlHex(102, 170, 52) : TkGrassD());
                    half3 hzc = r == 0 ? NlHex(214, 236, 250) : (r == 1 ? lerp(TkSkyLow(), NlHex(214, 236, 250), 0.5h) : TkSkyLow());
                    half hz = r == 0 ? veil : (r == 1 ? veil + 0.05h : 0.1h);
                    half4 hr = Hills(p.x + pan * par + off, p.y - base, seed, scale, amp, aa, gc, gd, true);
                    hr.rgb = lerp(hr.rgb, hzc, hz);
                    front += (1.0h - fa) * hr.a * hr.rgb;
                    fa += (1.0h - fa) * hr.a;
                }

                half3 c = TkSkyLow();
                if (fa < 0.999h && p.y >= hy - 0.02)
                {
                    // ---------------------------------------------------------- sky
                    float s = saturate((p.y - hy) / (1.0 - hy));
                    c = lerp(TkSkyLow(), TkSkyMid(), (half)smoothstep(0.0, 0.4, s));
                    c = lerp(c, TkSkyTop(), (half)smoothstep(0.35, 1.0, s));
                    // tiny bricks floating far away: one per cell, drifting, turning, bobbing
                    if (s > 0.08)
                    {
                        float dr = t * 0.006 * _Life.x;
                        float2 g = float2(p.x + pan * 0.08 + dr, p.y + 0.4) / 0.11;
                        float2 gc = floor(g);
                        float hb = NlHash(gc + 31.0);
                        if (hb < 0.42)
                        {
                            float2 ctr = (gc + 0.2 + 0.6 * float2(NlHash(gc + 1.0), NlHash(gc + 2.0))) * 0.11;
                            ctr.y += 0.006 * sin(t * 0.4 + hb * 40.0);
                            float2 q = float2(p.x + pan * 0.08 + dr, p.y + 0.4) - ctr;
                            float sz = 0.006 + 0.007 * NlHash(gc + 3.0);
                            half4 fb = FloatBrick(q, sz, sin(t * 0.15 + hb * 20.0) * 0.6 + hb * 6.0, TkAny(floor(NlHash(gc + 4.0) * 8.0)), aa);
                            fb.rgb = lerp(fb.rgb, TkSkyMid(), 0.3h);
                            // none near the runner (12-12: bricks between the legs made the track hard to read): the
                            // track's next turns sit round it; the 3D floaters keep clear of the whole track on the C# side
                            float2 de = (i.uv - _NlEye.xy) * float2(A, 1.0);
                            fb.a *= (half)smoothstep(0.2, 0.4, length(de));
                            c = lerp(c, fb.rgb, fb.a);
                        }
                    }
                    // far brick clouds (slow) then near ones (a little faster)
                    [unroll] for (int L2 = 0; L2 < 2; L2++)
                    {
                        float k = L2 == 0 ? 0.1 : 0.2;
                        float cw = L2 == 0 ? 0.34 : 0.5;
                        float X = p.x + pan * k + t * (0.0016 + 0.0012 * L2);
                        float ci = floor(X / cw);
                        [unroll] for (int j = 0; j < 2; j++)
                        {
                            float cj = ci - j;
                            if (NlHash(float2(cj, 5.0 + L2)) > 0.8) continue;
                            float cx = (cj + 0.25 + 0.5 * NlHash(float2(cj, 1.0 + L2))) * cw;
                            float cy = hy + (L2 == 0 ? 0.2 : 0.3) + 0.22 * NlHash(float2(cj, 2.0 + L2));
                            float sz = (L2 == 0 ? 0.045 : 0.07) * (0.7 + 0.6 * NlHash(float2(cj, 3.0 + L2)));
                            half4 bc = BrickCloud(float2(X - cx, p.y - cy), sz, cj * 3.1 + L2 * 7.0, aa);
                            if (L2 == 0) bc.rgb = lerp(bc.rgb, TkSkyMid(), 0.25h);
                            c = lerp(c, bc.rgb, bc.a);
                        }
                    }
                    // a brick hot-air balloon now and then, rising and falling slowly
                    {
                        float X = p.x + pan * 0.22 + t * 0.002;
                        float bw = 0.9;
                        float bi = floor(X / bw);
                        if (NlHash(float2(bi, 41.0)) < 0.6)
                        {
                            float bx = (bi + 0.3 + 0.4 * NlHash(float2(bi, 42.0))) * bw;
                            float by = hy + 0.26 + 0.14 * NlHash(float2(bi, 43.0)) + 0.02 * sin(t * 0.25 + bi);
                            half4 bl = Balloon(float2(X - bx, p.y - by) / (0.7 + 0.5 * NlHash(float2(bi, 44.0))), NlHash(float2(bi, 45.0)), aa * 1.5);
                            c = lerp(c, bl.rgb, bl.a);
                        }
                    }
                    // stepped brick mountains with white snowcaps, pale with the distance
                    {
                        float X = p.x + pan * 0.3;
                        const float bw = 0.03;
                        float xq = (floor(X / bw) + 0.5) * bw;
                        float n = SrFbm(float2(xq * 1.6, 3.0));
                        const float bh = 0.012;
                        float h = floor((0.03 + 0.17 * n * n) / bh) * bh;
                        float yr = p.y - hy;
                        half body = SrFill(yr - h, aa);
                        half stud = StudBumps(X + 7.0, yr, h, bw * 0.5, aa) * (1.0h - body);
                        if (body > 0.0h || stud > 0.0h)
                        {
                            half3 mc = lerp(NlHex(120, 160, 210), NlHex(160, 196, 232), (half)saturate(yr / 0.15));
                            half snow = (half)step(0.1, h) * (half)step(h - bh * 2.0, yr);
                            mc = lerp(mc, NlHex(248, 250, 255), snow);
                            float fy = frac(yr / bh);
                            mc = Course(mc, fy, min(fy, 1.0 - fy) * bh, aa);
                            float fx = frac(X / bw + floor(yr / bh) * 0.5);
                            mc = lerp(mc, mc * 0.88h, SrLine(min(fx, 1.0 - fx) * bw, 0.0005, aa));
                            mc = lerp(mc, TkSkyLow(), 0.3h);
                            c = lerp(c, lerp(mc, snow > 0.5h ? NlHex(255, 255, 255) : mc * 1.06h, stud), max(body, stud));
                        }
                    }
                    // the landmarks: castle, golden gate bridge, rainbow, windmill - along the panorama
                    {
                        float X = p.x + pan * 0.45;
                        const float P = 1.25;
                        float li = floor(X / P);
                        float lx = X - li * P;
                        float yr = p.y - hy;
                        float pick = fmod(li + 400.0, 4.0);
                        half4 lm = 0;
                        // two landmarks in each stretch, so one is nearly always in view: kinds 0 castle, 1 bridge, 2 windmill,
                        // 3 rainbow; slot 2 shows (pick + 2) mod 4. Sizes: local units / S.
                        [loop] for (int sl = 0; sl < 2; sl++)
                        {
                            float kind = sl == 0 ? pick : fmod(pick + 2.0, 4.0);
                            float S = kind < 0.5 ? (sl == 0 ? 0.55 : 0.45) : (kind < 1.5 ? (sl == 0 ? 0.5 : 0.42)
                                    : (kind < 2.5 ? (sl == 0 ? 0.6 : 0.5) : (sl == 0 ? 0.7 : 0.6)));
                            float2 q = float2(lx - (sl == 0 ? 0.3 : 0.92), yr) / S;
                            float a2 = aa / S;
                            half4 b;
                            [branch] if (kind < 0.5) b = Castle(q, t, a2);
                            else if (kind < 1.5) b = Bridge(q, t, a2, life);
                            else if (kind < 2.5) b = Windmill(q, t, a2, life);
                            else b = Rainbow(q, a2);
                            if (sl == 0) lm = b;
                            else { lm.rgb = lerp(lm.rgb, b.rgb, b.a); lm.a = max(lm.a, b.a); }
                        }
                        lm.rgb = lerp(lm.rgb, TkSkyLow(), 0.16h);
                        c = lerp(c, lm.rgb, lm.a);
                    }
                    // the sky's own calm veil
                    c = lerp(c, TkSkyLow(), (half)_Calm.z);
                }
                c = front + (1.0h - fa) * c;
                // the valley haze over the hills' feet: the bottom of the screen goes pale, as in Brick Meadow
                half vh = (half)saturate((0.26 - p.y) / 0.26);
                c = lerp(c, NlHex(214, 236, 250), vh * 0.85h);

                // the calm round the runner: a pale veil and less colour, so the track and runner read first
                float2 dd = (i.uv - _NlEye.xy) * float2(A, 1.0);
                half near = (half)(1.0 - smoothstep(0.06, 0.32, length(dd)));
                half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                c = lerp(c, lerp(l.xxx, NlHex(220, 238, 250), 0.5h), near * (half)_Calm.y);
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
