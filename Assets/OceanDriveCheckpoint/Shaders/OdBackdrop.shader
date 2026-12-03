// "Ocean Drive" (3.12, design 17): the painting behind everything - a Miami bay at sunset. It turns from golden hour to
// pink sunset to neon dusk as the runner goes through the level (_OdDusk.x).
//   sky       violet top, pink, orange at the horizon; streaky cirrus lit from below; stars come out at dusk
//   sun       a big low sun, faint retro stripes across its lower half, sinking as dusk falls
//   far       the downtown skyline on the far shore - lit windows (more at dusk), neon crowns, red blinkers - a causeway
//             bridge with arches, a row of small palms along the far beach
//   bay       the water mirrors the sky and skyline, a glitter road under the sun, speedboats with white wakes, a yacht
//   life      FAR OFF and small: flamingo flocks flying in a line, a helicopter (searchlight at dusk), a plane towing a
//             banner, gulls; city searchlights sweep at dusk
//   near      big palm silhouettes framing the view, swaying
//   vice      (2026-12-01) a Vice-blue sky at the start, towering cumulus lit gold / pink (a gap kept round the sun), the
//             near skyline in pastels (coral towers with a mural, teal glass, cream deco) until dusk, a boulevard of tall
//             slim palms in front of the towers, dense palm groves on the far beach, small palm islets out in the bay
// Everything slides as the camera turns and travels (_NlBackdrop), each layer at its own rate; motion is slow. A calm
// veil round the runner keeps the track the clearest thing on screen. No warm fog anywhere (the user: no yellow fading).
Shader "OceanDriveCheckpoint/Backdrop"
{
    Properties
    {
        _Calm ("Calm: veil, extra near the runner, desaturate, unused", Vector) = (0.0, 0.14, 0.06, 0)
        _Life ("Life: flamingos, helicopter, plane, boats", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "OdBackdrop"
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
            #include "Assets/OceanDriveCheckpoint/Shaders/OdCommon.hlsl"
            #include "Assets/OceanDriveCheckpoint/Shaders/OdPaint.hlsl"   // Dusk3, SkyAt (shared with the islands haze)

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


            // One skyline layer at panorama x X, height above the horizon yr. Returns coverage in a, colour in rgb.
            half4 Skyline(float X, float yr, half d, float t, float aa, float seed, float scale)
            {
                const float w = 0.034;
                float ci = floor(X / w);
                float cluster = smoothstep(0.38, 0.62, SrNoise2(float2(X * 1.3 + seed, 3.0)));
                float h = (0.025 + 0.15 * pow(PixHash2(float2(ci, seed)), 1.6)) * cluster * scale;
                float bw = w * lerp(0.32, 0.47, PixHash2(float2(ci, seed + 3.0)));
                float lx = X - (ci + 0.5) * w;
                if (h < 0.012 || yr < 0.0) return 0;
                float body = max(abs(lx) - bw, yr - h);
                // a stepped crown on some towers, a spire on a few
                float typ = PixHash2(float2(ci, seed + 7.0));
                if (typ > 0.6) body = min(body, max(abs(lx) - bw * 0.6, yr - h - 0.012));
                if (typ > 0.86) body = min(body, max(abs(lx) - 0.0012, yr - h - 0.035));
                half cov = SrFill(body, aa);
                if (cov <= 0.0h) return 0;
                half3 tower = Dusk3(NlHex(156, 92, 168), NlHex(108, 58, 140), NlHex(46, 30, 92), d);
                // the near skyline in Vice pastels while the sun is up: coral pink towers (some with a painted mural),
                // teal glass, cream deco; they fall back to violet silhouettes as dusk comes
                if (scale > 0.9)
                {
                    float hue = PixHash2(float2(ci, seed + 11.0));
                    half3 pastel = hue < 0.28 ? NlHex(236, 120, 156) : (hue < 0.52 ? NlHex(96, 176, 204) : (hue < 0.68 ? NlHex(240, 206, 186) : tower));
                    if (hue < 0.14)
                    {
                        // the mural: sunset bands across the middle of the face
                        float mx = lx / bw;
                        half band = (half)(step(abs(mx + 0.1), 0.55) * step(h * 0.25, yr) * step(yr, h * 0.7));
                        float bi = floor((yr / h) * 9.0 + mx * 1.5);
                        half3 mc = fmod(bi, 3.0) < 1.0 ? NlHex(255, 80, 140) : (fmod(bi, 3.0) < 2.0 ? NlHex(255, 190, 90) : NlHex(60, 200, 170));
                        pastel = lerp(pastel, mc, band * 0.85h);
                    }
                    tower = lerp(tower, pastel, (half)(1.0 - smoothstep(0.2, 0.75, d)) * 0.75h);
                }
                tower = lerp(tower * 1.18h, tower * 0.82h, (half)saturate(lx / bw * 0.5 + 0.5));   // the sun is on the left
                // windows
                float2 wg = float2(lx / 0.0055, yr / 0.0075);
                float2 wi = floor(wg);
                half win = (half)step(abs(frac(wg.x) - 0.5), 0.28) * (half)step(abs(frac(wg.y) - 0.5), 0.25) * (half)step(yr, h - 0.006);
                half on = (half)step(PixHash(float3(wi, ci + seed)), 0.08 + 0.5 * d);
                half3 wc = PixHash2(wi + ci) > 0.85 ? NlHex(140, 230, 255) : NlHex(255, 206, 140);
                tower = lerp(tower, wc * (0.5h + d), win * on);
                // neon crowns on a few
                if (typ > 0.45 && typ < 0.6)
                    tower += OdNeon(PixHash2(float2(ci, seed + 9.0)) > 0.5 ? 1.0 : 0.0) * SrLine(yr - h + 0.004, 0.0015, aa) * (0.6h + 1.4h * d);
                // a red blinker on the tall ones
                if (h > 0.12) tower += NlHex(255, 40, 40) * SrFill(length(float2(lx, yr - h - (typ > 0.86 ? 0.035 : 0.0))) - 0.0022, aa) * (half)step(0.5, frac(t * 0.6 + ci * 0.37)) * 3.0h;
                return half4(tower, cov);
            }

            // A flamingo in flight (side view, flying left): q relative to the body, s = its size.
            half Flamingo(float2 q, float s, float flap, float aa)
            {
                q /= s;
                float a = aa / s;
                float d = SrEllipse(q, float2(0.5, 0.18));
                d = min(d, SrSeg(q, float2(-0.4, 0.05), float2(-1.3, 0.12)) - 0.06);     // the long neck, stretched forward
                d = min(d, length(q - float2(-1.35, 0.12)) - 0.12);                       // head
                d = min(d, SrSeg(q, float2(-1.45, 0.1), float2(-1.62, -0.02)) - 0.04);   // the bent beak
                d = min(d, SrSeg(q, float2(0.4, -0.02), float2(1.6, -0.1)) - 0.035);      // legs trailing behind
                float2 wt = float2(0.1, 0.9 * flap);
                d = min(d, SrSeg(q, float2(-0.15, 0.05), wt) - 0.1);                       // the wing, beating
                d = min(d, SrSeg(q, wt, wt + float2(0.5, 0.25 * flap)) - 0.06);
                return SrFill(d, a);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float level;
                half amt = NlAt(i.uv, level);
                if (amt < 0.001h || abs(level - OdLevel) > 0.5) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                half d = OdDuskK();
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float pan = (_NlBackdrop.x + _NlBackdrop.z) * A;
                float lift = clamp(_NlBackdrop.w * 0.1, -0.08, 0.08);
                float aa = max(fwidth(p.y), 1e-5) * 1.2;
                float hy = 0.36 - lift * 0.3;                 // the horizon (the far shore)
                float s = saturate((p.y - hy) / (1.0 - hy));

                // ---------------------------------------------------------------- sky
                half3 c = SkyAt(s, d);
                float sunX = (-0.13 + 0.07 * sin(pan * 0.35)) * A;          // the sun stays in view, drifting a little as the camera turns
                float sunY = hy + lerp(0.075, 0.005, d);
                float2 sq = p - float2(sunX, sunY);
                half3 glowC = Dusk3(NlHex(255, 210, 120), NlHex(255, 150, 100), NlHex(255, 90, 120), d);
                c += glowC * (half)(exp(-length(sq * float2(0.8, 2.4)) * 5.0) * 0.55);
                // stars at dusk
                {
                    float2 g = p * 90.0;
                    float2 gi = floor(g);
                    float2 gd = frac(g) - (float2(PixHash2(gi + 3.7), PixHash2(gi + 9.1)) * 0.6 + 0.2);
                    half st = (half)step(0.93, PixHash2(gi)) * SrFill(length(gd) - 0.06, 0.05) * (half)(0.6 + 0.4 * sin(t * 2.0 + gi.x * 3.1));
                    c += NlHex(255, 240, 255) * st * (half)smoothstep(0.45, 0.9, s) * (half)smoothstep(0.4, 1.0, d) * 0.8h;
                }
                // the sun: a big disc, faint retro stripes across its lower half
                {
                    float r = 0.085;
                    float sd = length(sq) - r;
                    half3 sunC = lerp(NlHex(255, 246, 170), Dusk3(NlHex(255, 150, 70), NlHex(255, 96, 80), NlHex(255, 70, 110), d), (half)saturate(0.5 - sq.y / r * 0.6));
                    half gap = (half)step(sq.y, -0.01) * (half)step(0.62, frac((sq.y + t * 0.004) * 55.0)) * (half)saturate(-sq.y / r * 2.0);
                    c = lerp(c, sunC, SrFill(sd, aa) * (1.0h - gap * 0.85h));
                }
                // cirrus streaks, lit from below
                {
                    float X = p.x + pan * 0.12 + t * 0.003;
                    float n = SrFbm(float2(X * 1.7, p.y * 13.0 + 0.4 * sin(X * 2.0)));
                    float n2 = SrFbm(float2(X * 3.1 + 7.0, p.y * 26.0));
                    half band = (half)(smoothstep(0.44, 0.62, n * 0.75 + n2 * 0.25) * smoothstep(0.04, 0.12, s) * (1.0 - smoothstep(0.75, 0.98, s)));
                    half3 lit = Dusk3(NlHex(255, 168, 112), NlHex(255, 110, 150), NlHex(236, 80, 150), d);
                    half3 dark = Dusk3(NlHex(150, 80, 160), NlHex(110, 50, 140), NlHex(52, 26, 90), d);
                    half under = (half)saturate((0.7 - s) * 1.8 + n2 * 0.4 - 0.2);
                    c = lerp(c, lerp(dark, lit, under), band * 0.85h);
                    // a low cloud bank at the horizon, its edge glowing
                    float bank = SrFbm(float2((p.x + pan * 0.16) * 2.5 + t * 0.002, 4.0)) * 0.05 + 0.012;
                    half bk = SrFill(p.y - hy - bank, aa) * (half)step(hy, p.y);
                    c = lerp(c, lerp(dark, lit, 0.35h), bk * 0.7h);
                    c += lit * SrLine(p.y - hy - bank, 0.0025, aa) * 0.35h * (half)step(hy, p.y);
                }
                // towering cumulus over the far shore, lit gold / pink by the low sun (the trailer's Vice sky). A gap is kept
                // round the sun so it always sets between two cloud towers.
                {
                    float X = p.x + pan * 0.14 + t * 0.0015;
                    float big = SrFbm(float2(X * 0.75, 11.0));
                    float Hc = (0.1 + 0.3 * smoothstep(0.36, 0.62, big)) * smoothstep(0.1, 0.3, abs(p.x - sunX));   // above the towers (up to ~0.18)
                    Hc += (0.03 * SrNoise2(float2(X * 7.0, 2.0)) + 0.012 * SrNoise2(float2(X * 19.0, 5.0))) * step(0.05, Hc);   // the cauliflower top
                    float cy = p.y - hy;
                    if (Hc > 0.05 && cy > -0.01 && cy < Hc + 0.02)
                    {
                        half cov = SrFill(cy - Hc, aa * 2.0);
                        float k = saturate(cy / Hc);
                        float puff = SrFbm(float2(X * 16.0, p.y * 16.0));
                        half3 topC = Dusk3(NlHex(255, 240, 226), NlHex(255, 186, 196), NlHex(150, 84, 166), d);
                        half3 midC = Dusk3(NlHex(255, 176, 150), NlHex(238, 116, 164), NlHex(96, 46, 132), d);
                        half3 botC = Dusk3(NlHex(186, 120, 178), NlHex(132, 64, 142), NlHex(44, 24, 84), d);
                        half3 cc = lerp(botC, midC, (half)smoothstep(0.0, 0.5, k + (puff - 0.5) * 0.35));
                        cc = lerp(cc, topC, (half)smoothstep(0.55, 1.0, k + (puff - 0.5) * 0.4));
                        cc *= (half)(1.08 - 0.16 * saturate((p.x - sunX) * 0.8));        // the sun's side is brighter
                        c = lerp(c, cc, cov * 0.9h);
                    }
                }
                // city searchlights sweeping at dusk
                {
                    float X = p.x + pan * 0.3;
                    float ci = floor(X / 1.7);
                    float bx = (ci + 0.5) * 1.7 + (PixHash2(float2(ci, 81.0)) - 0.5) * 0.8;
                    float ang = sin(t * 0.25 + ci * 2.0) * 0.45;
                    float2 o = float2(X - bx, p.y - hy - 0.06);
                    float2 dir = float2(sin(ang), cos(ang));
                    float along = dot(o, dir);
                    float across = abs(dot(o, float2(dir.y, -dir.x)));
                    half beam = (half)(step(0.0, along) * (1.0 - smoothstep(0.004 + along * 0.06, 0.01 + along * 0.09, across)) * exp(-along * 2.2));
                    c += NlHex(200, 200, 255) * beam * (half)smoothstep(0.45, 1.0, d) * 0.22h;
                }

                // ---------------------------------------------------------------- far life (small, slow, far off)
                // flamingo flocks flying left in a loose line
                if (_Life.x > 0.5 && p.y > hy + 0.12 && p.y < 0.86)
                {
                    float W = 1.35;
                    float X = p.x + pan * 0.22 + t * 0.012;
                    float ci = floor(X / W);
                    float fh = PixHash2(float2(ci, 51.0));
                    if (fh > 0.25)
                    {
                        float2 head = float2((ci + 0.3 + fh * 0.4) * W, hy + 0.2 + 0.25 * PixHash2(float2(ci, 52.0)) + 0.006 * sin(t * 0.4 + ci));
                        half fl = 0;
                        [unroll] for (int k = 0; k < 6; k++)
                        {
                            float2 bp = head + float2(k * 0.03 + 0.008 * sin(k * 2.1), -k * 0.007 + 0.006 * sin(k * 1.7 + ci) + 0.0015 * sin(t * 1.3 + k));
                            float flap = sin(t * 3.4 + k * 0.9 + ci);
                            fl = max(fl, Flamingo(float2(X, p.y) - bp, 0.0085, flap, aa));
                        }
                        half3 pinkF = Dusk3(NlHex(255, 140, 178), NlHex(255, 120, 176), NlHex(255, 96, 168), d);
                        c = lerp(c, pinkF, fl * 0.95h);
                    }
                }
                // a helicopter, its searchlight sweeping the bay at dusk
                if (_Life.y > 0.5)
                {
                    float W = 2.3;
                    float X = p.x + pan * 0.26;
                    float ci = floor(X / W);
                    float2 hp = float2((ci + 0.5) * W + 0.25 * sin(t * 0.045 + ci * 3.0), hy + 0.3 + 0.03 * sin(t * 0.11 + ci));
                    float2 q = float2(X, p.y) - hp;
                    if (abs(q.x) < 0.08 && q.y > -0.4 && q.y < 0.03)
                    {
                        float dir = cos(t * 0.045 + ci * 3.0) > 0.0 ? 1.0 : -1.0;
                        float2 hq = float2(q.x * dir, q.y);
                        float body = SrEllipse(hq - float2(0.004, 0.0), float2(0.011, 0.0052));
                        body = min(body, SrSeg(hq, float2(-0.004, 0.001), float2(-0.024, 0.003)) - 0.0012);
                        body = min(body, length(hq - float2(-0.025, 0.003)) - 0.0028);
                        body = min(body, SrSeg(hq, float2(-0.006, -0.0075), float2(0.012, -0.0075)) - 0.0007);
                        body = min(body, SrSeg(hq, float2(0.004, 0.0055), float2(0.004, 0.0075)) - 0.0008);
                        float rot = abs(hq.y - 0.0078) - 0.0007;
                        rot = max(rot, abs(hq.x - 0.004) - 0.022 * (0.6 + 0.4 * abs(sin(t * 40.0))));
                        half3 dark = Dusk3(NlHex(80, 40, 90), NlHex(60, 28, 80), NlHex(20, 12, 34), d);
                        // the searchlight cone toward the water
                        float2 bq = q - float2(0.008 * dir, -0.006);
                        float ang = 0.25 * sin(t * 0.4 + ci);
                        float2 bd = float2(sin(ang), -cos(ang));
                        float along = dot(bq, bd);
                        float across = abs(dot(bq, float2(bd.y, -bd.x)));
                        half beam = (half)(step(0.0, along) * (1.0 - smoothstep(along * 0.12, along * 0.2 + 0.002, across)) * exp(-along * 5.0));
                        c += NlHex(255, 250, 230) * beam * (half)smoothstep(0.3, 0.8, d) * 0.3h;
                        c = lerp(c, dark, SrFill(min(body, rot), aa));
                        c += NlHex(255, 50, 60) * SrFill(length(hq - float2(-0.026, 0.006)) - 0.0018, aa) * (half)step(0.6, frac(t * 0.9 + ci)) * 3.0h;
                    }
                }
                // a small plane towing a banner
                if (_Life.z > 0.5)
                {
                    float W = 2.9;
                    float X = p.x + pan * 0.24 - t * 0.008;
                    float ci = floor(X / W);
                    float2 pp = float2((ci + 0.5) * W, hy + 0.44 + 0.04 * PixHash2(float2(ci, 61.0)));
                    float2 q = float2(X, p.y) - pp;
                    if (abs(q.x - 0.05) < 0.1 && abs(q.y) < 0.03)
                    {
                        half3 dark = Dusk3(NlHex(90, 50, 100), NlHex(64, 32, 86), NlHex(24, 14, 40), d);
                        float pl = SrEllipse(q, float2(0.009, 0.0024));
                        pl = min(pl, SrSeg(q, float2(-0.002, 0.0), float2(0.003, 0.009)) - 0.0012);   // wing (seen at a slant)
                        pl = min(pl, SrSeg(q, float2(0.008, 0.0), float2(0.011, 0.005)) - 0.001);     // tail
                        c = lerp(c, dark, SrFill(pl, aa));
                        float tow = SrSeg(q, float2(0.01, 0.0), float2(0.03, -0.002));
                        c = lerp(c, dark, SrLine(tow, 0.0004, aa) * 0.7h);
                        float bx = q.x - 0.03;
                        float wave = 0.002 * sin(bx * 120.0 - t * 6.0);
                        float banner = max(abs(bx - 0.035) - 0.035, abs(q.y + 0.002 - wave) - 0.0055);
                        half stripe = (half)step(0.5, frac(bx * 70.0));
                        half3 bc = lerp(NlHex(255, 110, 170), NlHex(255, 240, 230), stripe * 0.6h) * (0.55h + 0.45h * (1.0h - d));
                        c = lerp(c, bc, SrFill(banner, aa));
                    }
                }

                // ---------------------------------------------------------------- the far shore
                {
                    // the skyline (two depths)
                    half4 far = Skyline(p.x + pan * 0.26 + 11.0, p.y - hy, d, t, aa, 5.0, 0.7);
                    c = lerp(c, lerp(far.rgb, SkyAt(0.1, d), 0.45h), far.a);
                    half4 sk = Skyline(p.x + pan * 0.32 + 3.0, p.y - hy, d, t, aa, 1.0, 1.0);
                    c = lerp(c, sk.rgb, sk.a);
                    // the causeway bridge with arches, lit at dusk
                    float X = p.x + pan * 0.36;
                    float bz = frac(X / 3.1);
                    if (bz < 0.55 && p.y > hy - 0.002 && p.y < hy + 0.03)
                    {
                        float deckY = hy + 0.016;
                        float deck = abs(p.y - deckY) - 0.0026;
                        float ax = frac(X / 0.045) - 0.5;
                        float arch = max(-(sqrt(max(0.0, 0.25 - ax * ax)) * 0.045 * 0.55 - (deckY - 0.003 - p.y)), deckY - 0.003 - p.y);
                        arch = max(arch, hy - p.y);
                        float bridge = min(deck, max(-arch, max(deckY - p.y - 0.016, p.y - deckY)));
                        half3 bc = Dusk3(NlHex(130, 70, 130), NlHex(96, 50, 120), NlHex(40, 24, 70), d);
                        c = lerp(c, bc, SrFill(bridge, aa));
                        c += NlHex(255, 200, 140) * SrFill(length(float2((frac(X / 0.012) - 0.5) * 0.012, p.y - deckY - 0.004)) - 0.0012, aa) * d * 1.5h;
                    }
                    // a boulevard of tall slim palms rising in front of the towers (the Miami waterfront), hazy with distance
                    {
                        float BX = p.x + pan * 0.36 + 7.0;
                        const float bwid = 0.05;
                        float bc = floor(BX / bwid);
                        if (p.y > hy - 0.004 && p.y < hy + 0.16)
                        {
                            half bp = 0;
                            [unroll] for (int k = -1; k <= 1; k++)
                            {
                                float cc = bc + k;
                                float ph = PixHash2(float2(cc, 47.0));
                                if (ph > 0.3 && SrNoise2(float2(cc * 0.09, 8.0)) > 0.38)
                                {
                                    float fx = (cc + 0.5) * bwid + (ph - 0.5) * bwid * 0.5;
                                    bp = max(bp, OdPalm(float2(BX - fx, p.y - hy + 0.003), 0.085 + 0.06 * ph, (ph - 0.65) * 0.35, sin(t * 0.7 + cc), aa));
                                }
                            }
                            half3 bpc = lerp(Dusk3(NlHex(120, 64, 130), NlHex(92, 40, 112), NlHex(36, 18, 62), d), SkyAt(0.12, d), 0.25h);
                            c = lerp(c, bpc, bp);
                        }
                    }
                    // small palms along the far beach (in front of the skyline): dense groves
                    float PX = p.x + pan * 0.4 + 2.0;
                    const float pw = 0.034;
                    float pc = floor(PX / pw);
                    if (p.y > hy - 0.005 && p.y < hy + 0.08)
                    {
                        half palms = 0;
                        [unroll] for (int k = -1; k <= 1; k++)
                        {
                            float cc = pc + k;
                            float ph = PixHash2(float2(cc, 91.0));
                            float grove = SrNoise2(float2(cc * 0.11, 4.0));
                            if (ph > 0.15 && grove > 0.3)
                            {
                                float fx = (cc + 0.5) * pw + (ph - 0.5) * pw * 0.6;
                                palms = max(palms, OdPalm(float2(PX - fx, p.y - hy + 0.002), 0.035 + 0.03 * ph, (ph - 0.6) * 0.6, sin(t * 0.8 + cc), aa));
                            }
                        }
                        c = lerp(c, Dusk3(NlHex(110, 50, 110), NlHex(80, 30, 96), NlHex(30, 14, 50), d), palms);
                    }
                }

                // ---------------------------------------------------------------- the bay
                if (p.y < hy)
                {
                    float wy = hy - p.y;
                    float X = p.x + pan * 0.45;
                    half3 refl = SkyAt(saturate(wy * 2.2), d) * 0.78h;
                    // the skyline mirrored, wobbling
                    // the skyline mirrored: soft, broken into horizontal ripples (no zig-zag)
                    float row = floor(wy * 260.0);
                    float wob = (PixHash2(float2(row, floor(t * 2.0))) - 0.5) * 0.004 * smoothstep(0.0, 0.03, wy);
                    half4 sk = Skyline(p.x + pan * 0.32 + 3.0 + wob, wy * 1.05, d, t, aa * 3.0, 1.0, 1.0);
                    half rip = (half)(0.55 + 0.45 * step(0.35, PixHash2(float2(row, floor(p.x * 60.0 + t)))));
                    refl = lerp(refl, lerp(refl, sk.rgb, 0.55h), sk.a * rip * (half)(1.0 - smoothstep(0.0, 0.16, wy)));
                    half3 deep = Dusk3(NlHex(70, 40, 130), NlHex(52, 26, 110), NlHex(20, 12, 56), d);
                    half3 w = lerp(refl, deep, (half)smoothstep(0.02, 0.3, wy));
                    // waves: streaks squeezed toward the horizon
                    float z = 1.0 / (wy + 0.035);
                    float wn = SrNoise2(float2(X * z * 0.6 + t * 0.05, z * 2.2 + t * 0.1));
                    w *= 0.92h + 0.16h * (half)wn;
                    // the glitter road under the sun
                    float gx = abs(p.x - sunX) / (0.05 + wy * 0.6);
                    half road = (half)exp(-gx * gx * 3.0);
                    half glint = (half)step(0.72, SrNoise2(float2(X * z * 2.4 + t * 0.4, z * 6.0 - t * 0.3)));
                    w += glowC * road * (glint * 1.6h + 0.25h) * (half)(1.0 - d * 0.5) * (half)(1.0 - smoothstep(0.1, 0.36, wy));
                    // speedboats with white V wakes
                    if (_Life.w > 0.5)
                    {
                        float BW = 0.9;
                        float BX = p.x + pan * 0.45 - t * 0.02;
                        float bi = floor(BX / BW);
                        float bh = PixHash2(float2(bi, 71.0));
                        if (bh > 0.35)
                        {
                            float2 bp = float2((bi + 0.5) * BW, hy - 0.025 - 0.12 * PixHash2(float2(bi, 72.0)));
                            float2 q = float2(BX, p.y) - bp;
                            float sc = 1.0 + (hy - bp.y) * 8.0;                          // nearer = bigger
                            q /= sc;
                            float boat = SrEllipse(q, float2(0.007, 0.0016));
                            boat = min(boat, SrEllipse(q - float2(-0.001, 0.0018), float2(0.003, 0.0012)));
                            w = lerp(w, NlHex(250, 246, 255) * (0.7h + 0.3h * (1.0h - d)), SrFill(boat, aa / sc));
                            float wk = q.x - 0.006;
                            float spread = abs(q.y + 0.0005) - wk * 0.12;
                            half wake = (half)(step(0.0, wk) * exp(-wk * 40.0)) * SrLine(spread, 0.0007, aa / sc);
                            w += NlHex(255, 240, 250) * wake * 0.8h;
                            w += NlHex(255, 250, 250) * (half)(step(0.0, wk) * exp(-wk * 90.0)) * SrFill(abs(q.y + 0.0005) - 0.0011, aa / sc) * 0.6h;
                        }
                        // a white yacht near the far shore, its portholes lit at dusk
                        float YX = p.x + pan * 0.4 - t * 0.004;
                        float yi = floor(YX / 3.3);
                        float2 yq = float2(YX - (yi + 0.62) * 3.3, p.y - hy + 0.012);
                        float hull = max(SrBox(yq, float2(0.032, 0.004)), -(yq.y + 0.004 - (yq.x + 0.032) * 0.15));
                        float deck2 = SrBox(yq - float2(-0.004, 0.0065), float2(0.02, 0.0028));
                        float deck3 = SrBox(yq - float2(-0.008, 0.011), float2(0.011, 0.0022));
                        half yacht = SrFill(min(hull, min(deck2, deck3)), aa);
                        w = lerp(w, NlHex(236, 232, 250) * (0.55h + 0.45h * (1.0h - d)), yacht);
                        half ports = (half)step(0.5, frac(yq.x * 260.0)) * SrFill(abs(yq.y - 0.0065) - 0.0008, aa) * SrFill(abs(yq.x + 0.004) - 0.018, aa);
                        w += NlHex(255, 210, 150) * ports * d * 2.0h;
                    }
                    c = w;
                }

                // ---------------------------------------------------------------- little palm islets out in the bay (far, small)
                {
                    float IX = p.x + pan * 0.42 + 5.0;
                    const float IW = 0.75;
                    float ii = floor(IX / IW);
                    float ih = PixHash2(float2(ii, 83.0));
                    float iy = hy - 0.01 - 0.04 * PixHash2(float2(ii, 84.0));
                    float sc = 1.0 + (hy - iy) * 7.0;                              // nearer = bigger
                    float2 iq = float2(IX - (ii + 0.5 + (ih - 0.7) * 0.4) * IW, p.y - iy);
                    if (ih > 0.45 && abs(iq.x) < 0.06 * sc && iq.y > -0.01 && iq.y < 0.07 * sc)
                    {
                        half3 sandC = Dusk3(NlHex(250, 214, 170), NlHex(236, 160, 150), NlHex(70, 44, 96), d);
                        half3 palmC = Dusk3(NlHex(70, 40, 84), NlHex(58, 26, 74), NlHex(22, 12, 38), d);
                        float isl = max(SrEllipse(iq, float2(0.032 * sc, 0.006 * sc)), -iq.y - 0.0015);
                        half ip = 0;
                        [unroll] for (int k = 0; k < 3; k++)
                        {
                            float ox = (k - 1) * 0.015 * sc + (PixHash2(float2(ii, 85.0 + k)) - 0.5) * 0.008 * sc;
                            float ph = PixHash2(float2(ii, 88.0 + k));
                            ip = max(ip, OdPalm(float2(iq.x - ox, iq.y - 0.003 * sc), (0.026 + 0.022 * ph) * sc, (ph - 0.5) * 0.7, sin(t * 0.7 + k + ii), aa));
                        }
                        c = lerp(c, sandC, SrFill(isl, aa));
                        c = lerp(c, palmC, ip);
                    }
                }

                // ---------------------------------------------------------------- near palms framing the view
                {
                    const float W = 1.45;
                    float X = p.x + pan * 1.0 + 0.5;
                    float ci = floor(X / W);
                    half palm = 0;
                    half rim = 0;
                    [unroll] for (int k = 0; k <= 1; k++)
                    {
                        float cc = ci + (frac(X / W) > 0.5 ? k : -k);
                        float ph = PixHash2(float2(cc, 33.0));
                        if (ph < 0.25) continue;
                        float fx = (cc + 0.5) * W + (ph - 0.5) * 0.4;
                        float H = 0.7 + 0.25 * ph;
                        float lean = (ph - 0.55) * 0.9;
                        float2 q = float2(X - fx, p.y + 0.05);
                        half pm = OdPalm(q, H, lean, sin(t * 0.6 + cc * 2.0), aa);
                        half pr = OdPalm(q + float2(0.006, -0.004), H, lean, sin(t * 0.6 + cc * 2.0), aa);
                        palm = max(palm, pm);
                        rim = max(rim, pm * (1.0h - pr));
                    }
                    half3 pc = Dusk3(NlHex(70, 30, 80), NlHex(54, 20, 70), NlHex(20, 10, 36), d);
                    c = lerp(c, pc, palm * 0.92h);
                    c += Dusk3(NlHex(255, 150, 90), NlHex(255, 100, 140), NlHex(255, 60, 170), d) * rim * 0.7h;
                }

                // calm round the runner
                float2 dd = (i.uv - _NlEye.xy) * float2(A, 1.0);
                half nearR = (half)(1.0 - smoothstep(0.08, 0.34, length(dd)));
                half lum = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                c = lerp(c, lum.xxx, (half)_Calm.z * (0.5h + 0.5h * nearR));
                c = lerp(c, SkyAt(0.45, d) * 0.9h, saturate((half)_Calm.x + (half)_Calm.y * nearR));
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
