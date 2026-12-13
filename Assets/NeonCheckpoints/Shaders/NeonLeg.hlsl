#ifndef NEON_CP_LEG_INCLUDED
#define NEON_CP_LEG_INCLUDED

// Levels 11-16 (MainScene prop camera 3.12): every leg is painted for its level (FlatFaceBlockPixel calls NlLegColor).
//   1 Haunted   tops: weathered planks with ectoplasm glowing in the gaps; sides: haunted clapboard, glowing windows, ghosts
//   2 Snow Neon tops: fresh snow with sparkle + the runner's box trail pressed into it; sides: dark blocks, snow caps,
//               icicles, neon windows and vertical neon signs on some legs
//   3 Shore     tops: wet slate tiles reflecting neon, LED edge strips; sides: towers with lit windows, red neon hanzi signs
//   4 Arcade 84 pixel art: pink pavement / road tops; sides: shopfronts with striped awnings and neon pixel-font signs
//   5 Offworld  tops: glowing orange deck with teal rails; sides: art-deco teal panels, amber windows, portholes, red neon
//   6 Valley    tops: lush grass with flowers; sides: brush-stroked slate with moss and ferns
// Emissive parts are added after the face shading (values over 1 feed the bloom).

// 3.16 Android split (FlatFaceBlockPixel LEGSPLIT_ON): LEGF_NL<level> / LEGF_NLC say which levels this variant holds.
// Defined by the leg shader; anything else that includes this file gets every level.
#ifndef LEGF_NLC
#define LEGF_NLC 1
#endif
#ifndef LEGF_NL8
#define LEGF_NL8 1
#endif
#ifndef LEGF_NL9
#define LEGF_NL9 1
#endif
#ifndef LEGF_NL10
#define LEGF_NL10 1
#endif
#ifndef LEGF_NL11
#define LEGF_NL11 1
#endif
#ifndef LEGF_NL12
#define LEGF_NL12 1
#endif
#ifndef LEGF_NL13
#define LEGF_NL13 1
#endif
#ifndef LEGF_NL14
#define LEGF_NL14 1
#endif
#ifndef LEGF_NL15
#define LEGF_NL15 1
#endif
#ifndef LEGF_NL16
#define LEGF_NL16 1
#endif
#ifndef LEGF_NL17
#define LEGF_NL17 1
#endif
#ifndef LEGF_NL18
#define LEGF_NL18 1
#endif
#ifndef LEGF_NL19
#define LEGF_NL19 1
#endif
#ifndef LEGF_NL21
#define LEGF_NL21 1
#endif
#ifndef LEGF_NL20
#define LEGF_NL20 1
#endif
#ifndef LEGF_NL22
#define LEGF_NL22 1
#endif

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // 8 = level 16, the grand finale "Neo Edo" (three acts)
#include "Assets/TsukiyoCheckpoint/Shaders/TsukiyoLeg.hlsl"  // 9 = level 17 "Tsukiyo" (moonlit hometown fronts)
#include "Assets/MooCheckpoint/Shaders/MooLeg.hlsl"          // 10 = "The Mooooo" (cartoon cow-world legs)
#include "Assets/ApocalypseCheckpoint/Shaders/ApLeg.hlsl"  // 11 = "Apocalypse" (overgrown railway, bridges, viaducts)
#include "Assets/LanternPeaksCheckpoint/Shaders/LpLeg.hlsl"  // 12 = "Lantern Peaks" (wooden walkways between lantern-lit pillars)
#include "Assets/AtlantisCheckpoint/Shaders/UwLeg.hlsl"   // design 14 Atlantis
#include "Assets/CyberCheckpoint/Shaders/CyLeg.hlsl"         // 13 = "Cyber City" (violet legs, long neon writing, lit windows)
#include "Assets/VerdantSpiresCheckpoint/Shaders/VsLeg.hlsl"  // 15 = "Verdant Spires" (printed comic-ink walkways)
#include "Assets/NewFriendCheckpoint/Shaders/NfLeg.hlsl"  // 16 = "New Friend" (grassy turf on warm brick)
#include "Assets/OceanDriveCheckpoint/Shaders/OdLeg.hlsl"  // 17 = "Ocean Drive" (art deco promenade, neon signs, seawall murals)
#include "Assets/ChicagoCheckpoint/Shaders/ChLeg.hlsl"  // 18 = "Chicago" (the elevated L railway: riveted girders, station signs, ink edges)
#include "Assets/SmokeShowCheckpoint/Shaders/SmLeg.hlsl"  // 20 = "Smoke Show" (drift track: skid marks, M kerbs, drift walls, tyre barriers)
#include "Assets/VegasCheckpoint/Shaders/VgLeg.hlsl"  // 19 = "Las Vegas Grand Prix" (F1 street circuit: kerbs, LED boards, catch fences)
#include "Assets/ToyKingdomCheckpoint/Shaders/TkLeg.hlsl"  // 21 = "Toy Kingdom" (toy-brick legs: a colour each, studded rims, two walls, studded corner blocks)
#include "Assets/BlockRainCheckpoint/Shaders/BrLeg.hlsl"  // 22 = "Block Rain" (legs of fitted falling-block pieces: bevelled jewel blocks, gold corner blocks)

half NlTrail(float serial, float3 wp)
{
    if (serial < _NlRun.w - 0.5) return 1.0h;
    if (abs(serial - _NlRun.w) < 0.5 && _NlSegA.w > 0.5)
    {
        float3 d = _NlSegB.xyz - _NlSegA.xyz;
        d /= max(length(d), 1e-3);
        float tp = dot(wp - _NlSegA.xyz, d), tr = dot(_NlRun.xyz - _NlSegA.xyz, d);
        return (half)(1.0 - smoothstep(tr - 0.1, tr + 0.3, tp));
    }
    return 0.0h;
}

// ------------------------------------------------------------------ tops
void NlTop(int L, float2 p, float edge, float serial, float key, int kind, float aa, float3 wp, float t, inout half3 c, inout half3 e)
{
    float2 q = float2(frac(p.x) - 0.5, p.y - 0.5);
    if (L == 1)
    {
        float pl = p.x * 3.0, pi = floor(pl), pf = frac(pl);
        float n = SrNoise2(float2(p.y * 3.0, pi * 3.1 + key));
        half3 wood = lerp(NlHex(150, 128, 96), NlHex(214, 190, 146), (half)n);
        wood *= (half)(0.82 + 0.3 * NlHash(float2(pi, key)));
        wood *= (half)(1.0 + (SrNoise2(float2(p.y * 34.0, pi * 7.0)) - 0.5) * 0.3);
        c = wood;
        float gap = min(pf, 1.0 - pf) / 3.0;
        half pulse = (half)(0.65 + 0.35 * sin(t * 2.2 + p.x * 1.7 + serial));
        half g = SrLine(gap, 0.012, aa);
        c = lerp(c, NlHex(30, 50, 30), g);
        e += NlHex(120, 255, 150) * g * pulse * 1.6h;
        float2 nq = float2(pf - 0.5, abs(p.y - 0.5) - 0.38);
        c = lerp(c, NlHex(40, 36, 30), SrFill(length(nq * float2(1.0 / 3.0, 1.0)) - 0.018, aa));
        // a spectral hand print now and then
        if (NlHash(float2(floor(p.x), key)) > 0.82)
        {
            float2 hq = q * float2(1.0, 1.0);
            float palm = SrEllipse(hq - float2(0.0, -0.05), float2(0.12, 0.14));
            float fing = 1e3;
            [unroll] for (int f = 0; f < 4; f++) fing = min(fing, SrSeg(hq, float2(-0.09 + f * 0.06, 0.06), float2(-0.12 + f * 0.08, 0.24)) - 0.025);
            half hp = SrFill(min(palm, fing), aa);
            e += NlHex(150, 255, 170) * hp * pulse * 0.9h;
        }
        half moss = SrFill(edge - 0.06 - 0.03 * SrNoise2(float2(p.x * 9.0, serial)), aa);
        e += NlHex(110, 255, 140) * SrLine(edge - 0.02, 0.008, aa) * pulse * 1.4h;   // a ghost-green glow along both edges
        c = lerp(c, NlHex(50, 70, 40), moss);
        e += NlHex(90, 230, 120) * moss * 0.25h * pulse;
    }
    else if (L == 2)
    {
        float n = SrFbm(p * float2(2.0, 3.0) + key);
        c = lerp(NlHex(186, 204, 228), NlHex(246, 248, 255), (half)n);
        // neon light falling on the snow
        float glowN = SrNoise2(p * 0.35 + float2(key, 0.0));
        c = lerp(c, c * NlHex(255, 170, 200) * 1.25h, (half)smoothstep(0.55, 0.8, glowN) * 0.6h);
        c = lerp(c, c * NlHex(150, 240, 255) * 1.2h, (half)smoothstep(0.62, 0.85, 1.0 - glowN) * 0.5h);
        // the trail of the box: a pressed groove with ridges and square imprints
        half tr = NlTrail(serial, wp);
        float off = abs(p.y - 0.5);
        half groove = SrFill(off - 0.3 - 0.015 * SrNoise2(float2(p.x * 12.0, 3.0)), aa) * tr;
        half ridge = SrLine(off - 0.33, 0.035, aa) * tr;
        half3 packed = NlHex(140, 160, 196) * (half)(0.9 + 0.15 * SrNoise2(p * 18.0));
        float stamp = min(frac(p.x * 2.0), 1.0 - frac(p.x * 2.0)) / 2.0;
        packed *= 1.0h - SrLine(stamp, 0.01, aa) * 0.25h;
        packed *= 1.0h - SrLine(off - 0.22, 0.008, aa) * 0.2h;
        c = lerp(c, packed, groove);
        c = lerp(c, NlHex(255, 255, 255), ridge * 0.8h);
        // sparkle
        float2 sp = floor(p * 40.0);
        half twinkle = (half)step(0.985, NlHash(sp + key)) * (half)(0.5 + 0.5 * sin(t * 6.0 + NlHash(sp) * 30.0));
        e += half3(1.2h, 1.25h, 1.4h) * twinkle * (1.0h - groove);
    }
    else if (L == 3)
    {
        float2 tq = frac(p * float2(2.0, 2.0));
        float grout = min(min(tq.x, 1.0 - tq.x), min(tq.y, 1.0 - tq.y)) / 2.0;
        c = NlHex(150, 166, 168) * (half)(0.85 + 0.25 * NlHash(floor(p * 2.0) + key));   // pale stone promenade: reads over the dark sea
        c = lerp(c, NlHex(12, 18, 22), SrLine(grout, 0.008, aa));
        // wet reflections: long smears of pink and teal neon
        float r1 = SrNoise2(float2(p.x * 0.6 + t * 0.05, p.y * 5.0) + key);
        float r2 = SrNoise2(float2(p.x * 0.4 - t * 0.04, p.y * 4.0 + 9.0) + key);
        e += NlHex(255, 60, 120) * (half)smoothstep(0.62, 0.9, r1) * 0.55h;
        e += NlHex(40, 230, 220) * (half)smoothstep(0.65, 0.92, r2) * 0.45h;
        // LED edge strips with running lights
        half strip = SrFill(edge - 0.045, aa);
        c = lerp(c, NlHex(10, 14, 16), strip);
        half run = (half)(0.35 + 0.65 * step(0.6, frac(p.x * 4.0 - t * 1.5)));
        e += (kind % 2 == 1 ? NlHex(255, 70, 160) : NlHex(60, 255, 240)) * SrLine(edge - 0.022, 0.012, aa) * run * 2.0h;
    }
    else if (L == 4)
    {
        float2 px = floor(p * 16.0);
        float2 f = frac(p * 16.0);
        bool road = kind == 0;
        if (road)
        {
            c = NlHex(52, 50, 70) * (half)(0.9 + 0.2 * NlHash(px + key));
            half dash = (half)(abs(px.y - 7.5) < 1.0 && fmod(px.x, 8.0) < 4.0);
            c = lerp(c, NlHex(255, 214, 70), dash);
            c = lerp(c, NlHex(230, 230, 240), (half)(px.y < 1.0 || px.y > 14.0));
        }
        else
        {
            float2 tile = floor(px / 4.0);
            half chk = (half)fmod(tile.x + tile.y, 2.0);
            c = lerp(NlHex(206, 150, 190), NlHex(176, 128, 172), chk);
            c = lerp(c, NlHex(120, 84, 130), (half)(fmod(px.x, 4.0) < 1.0 || fmod(px.y, 4.0) < 1.0) * 0.6h);
            c = lerp(c, NlHex(80, 70, 110), (half)(px.y < 1.0 || px.y > 14.0));
            // little pixel things on the pavement: gum, a puddle, a manhole
            if (NlHash(float2(floor(p.x), key + 3.0)) > 0.7)
            {
                float2 m = px - float2(floor(p.x) * 16.0 + 8.0, 8.0);
                c = lerp(c, NlHex(70, 70, 90), (half)(dot(m, m) < 10.0));
                c = lerp(c, NlHex(110, 110, 130), (half)(dot(m, m) < 10.0 && fmod(m.x + m.y, 2.0) < 0.5));
            }
        }
        // neon kerb: one pixel line in pink / cyan, chasing
        half kerb = (half)(px.y < 1.0 || px.y > 14.0);
        half chase = (half)(fmod(px.x + floor(t * 10.0), 6.0) < 3.0);
        e += lerp(NlHex(255, 60, 200), NlHex(60, 240, 255), chase) * kerb * 1.6h;
    }
    else if (L == 5)
    {
        c = lerp(NlHex(214, 74, 40), NlHex(246, 130, 60), (half)SrFbm(p * float2(1.5, 3.0) + key));
        float2 pq = frac(p * float2(1.0, 2.0));
        half panel = SrLine(min(min(pq.x, 1.0 - pq.x), min(pq.y, 1.0 - pq.y)) / 2.0, 0.008, aa);
        c = lerp(c, NlHex(110, 30, 30), panel * 0.8h);
        // rivets
        float2 rq = (pq - 0.5) * float2(1.0, 0.5);
        c = lerp(c, NlHex(250, 214, 120), SrFill(length(abs(rq) - float2(0.42, 0.2)) - 0.03, aa));
        // teal rails with a light pulse running down them
        half rails = SrLine(abs(p.y - 0.5) - 0.2, 0.025, aa);
        c = lerp(c, NlHex(20, 70, 80), rails);
        e += NlHex(80, 255, 230) * rails * (half)(0.6 + 0.8 * step(0.85, frac(p.x * 0.5 - t * 0.8))) * 0.9h;
        half rim = SrFill(edge - 0.05, aa);
        c = lerp(c, NlHex(40, 20, 50), rim);
        e += NlHex(255, 200, 80) * SrLine(edge - 0.05, 0.008, aa) * 1.2h;
    }
    else if (L == 6)
    {
        // Valley: a warm sandstone cobble path (reads clearly over the green valley), grass and flowers on its edges
        float2 sg = p * float2(4.0, 3.0);
        float rowI = floor(sg.y);
        sg.x += rowI * 0.5;
        float2 si = floor(sg), sf = frac(sg) - 0.5;
        float hs = NlHash(si + key);
        half3 stone = lerp(NlHex(196, 172, 128), NlHex(232, 214, 172), (half)hs);
        stone *= (half)(0.9 + 0.15 * SrNoise2(p * 18.0 + key));
        float sd = SrBox(sf, float2(0.42, 0.4)) - 0.05;
        c = lerp(NlHex(92, 110, 58), stone, SrFill(sd / 4.0, aa));                   // moss in the joints
        c = lerp(c, c * 1.12h, (half)smoothstep(0.1, 0.4, -sf.y) * SrFill(sd / 4.0, aa));   // a lit edge on each stone
        float gEdge = 0.14 + 0.05 * SrNoise2(float2(p.x * 7.0, key));
        half grass = SrFill(edge - gEdge, aa);
        half3 g = lerp(NlHex(70, 140, 44), NlHex(140, 196, 70), (half)SrNoise2(p * float2(20.0, 30.0)));
        float2 gp = p * float2(26.0, 30.0);
        g *= 1.0h - SrLine(frac(gp.x + (frac(gp.y) - 0.5) * 0.4) - 0.5, 0.05, 0.08) * 0.25h;
        c = lerp(c, g, grass);
        float2 fi = floor(p * 9.0);
        half fl = SrFill(length(frac(p * 9.0) - 0.5) - 0.1, aa * 9.0) * (half)step(0.86, NlHash(fi + key)) * grass;
        c = lerp(c, NlHash(fi) > 0.5 ? NlHex(255, 236, 120) : NlHex(250, 250, 244), fl);
    }
    else
    {
        // Grimoire: old parchment pages with lines of glowing runes, a gold-tooled leather edge
        float n = SrFbm(p * float2(2.0, 3.0) + key);
        c = lerp(NlHex(196, 160, 104), NlHex(236, 210, 156), (half)n);
        c *= (half)(1.0 - 0.25 * smoothstep(0.15, 0.0, edge));
        float ry = frac(p.y * 5.0);
        float rx = p.x * 7.0;
        float rid = floor(rx) + floor(p.y * 5.0) * 13.0 + key;
        float2 rq = float2(frac(rx), ry);
        float rune = min(SrSeg(rq, float2(0.2, 0.25), float2(0.5, 0.75)), SrSeg(rq, float2(0.5, 0.75), float2(0.8, 0.25)));
        if (NlHash1(rid) > 0.5) rune = min(rune, abs(length(rq - 0.5) - 0.22));
        if (NlHash1(rid + 3.0) > 0.6) rune = min(rune, SrSeg(rq, float2(0.2, 0.5), float2(0.8, 0.5)));
        half on = SrLine(rune / 7.0, 0.006, aa) * (half)step(0.15, edge) * (half)step(0.35, NlHash1(rid + 9.0));
        half pulse = (half)(0.6 + 0.4 * sin(t * 2.0 + p.x * 0.8 + p.y * 3.0));
        c = lerp(c, NlHex(90, 40, 16), on);
        e += NlHex(255, 150, 50) * on * pulse * 0.9h;
        half trim = SrFill(edge - 0.06, aa);
        c = lerp(c, NlHex(70, 30, 20), trim);
        c = lerp(c, NlHex(230, 180, 80), SrLine(edge - 0.03, 0.007, aa) * trim);
    }
}

// ------------------------------------------------------------------ sides (x along the leg in cubes, y 0 bottom .. 1 top)
void NlSide(int L, float x, float y, float serial, float key, int kind, float aa, float t, inout half3 c, inout half3 e)
{
    float2 p = float2(x, y);
    float2 q = float2(frac(x) - 0.5, y - 0.5);
    float cell = floor(x);
    if (L == 1)
    {
        float b = y * 5.0;
        c = lerp(NlHex(40, 54, 50), NlHex(66, 80, 70), (half)SrNoise2(float2(x * 6.0, floor(b) * 3.0 + key)));
        c *= 1.0h - SrLine(frac(b) / 5.0, 0.006, aa) * 0.5h;
        c *= (half)(0.9 + 0.2 * (1.0 - frac(b)));
        // corner posts, a carved fretwork trim under the eaves, a hanging lantern now and then
        c = lerp(c, NlHex(24, 30, 26), SrFill(min(frac(x), 1.0 - frac(x)) - 0.045, aa));
        float zz = abs(frac(x * 6.0) - 0.5) * 0.1;
        c = lerp(c, NlHex(186, 196, 160), SrLine(y - 0.76 - zz, 0.011, aa) + SrLine(y - 0.83, 0.008, aa));
        if (NlHash(float2(cell, key + 7.0)) > 0.78)
        {
            float2 lq = q - float2(0.32, 0.12 + 0.01 * sin(t * 2.0 + cell));
            half lan = SrFill(SrBox(lq, float2(0.035, 0.05)) - 0.01, aa);
            c = lerp(c, NlHex(30, 36, 30), SrLine(lq.x, 0.004, aa) * (half)step(0.05, lq.y) * (half)step(lq.y, 0.3));
            c = lerp(c, NlHex(40, 50, 40), lan);
            e += NlHex(140, 255, 150) * (lan * 1.6h + (half)exp(-length(lq) * 14.0) * 0.5h);
        }
        if (kind < 4 && fmod(cell + serial, 2.0) < 1.0)
        {
            float2 wq = q - float2(0.0, -0.06);
            float win = SrArch(wq + float2(0.0, 0.22), 0.17, 0.3, 0.1);
            half inW = SrFill(win, aa);
            half fl = (half)(0.75 + 0.25 * sin(t * 9.0 + cell * 3.0) * sin(t * 3.7 + serial));
            half3 lit = lerp(NlHex(180, 255, 140), NlHex(255, 230, 130), (half)NlHash(float2(cell, key)));
            c = lerp(c, NlHex(20, 26, 22), SrLine(win, 0.03, aa));
            c = lerp(c, lit * 0.35h, inW);
            e += lit * inW * fl * 0.9h;
            c = lerp(c, NlHex(20, 26, 22), inW * (half)saturate(SrLine(wq.x, 0.012, aa) + SrLine(wq.y + 0.02, 0.012, aa)));
            // a ghost peeking in some windows
            if (NlHash(float2(cell, key + 5.0)) > 0.55)
            {
                float2 gq = (wq - float2(0.0, 0.02 + 0.03 * sin(t * 2.0 + cell))) / 0.12;
                float body = min(length(gq - float2(0.0, 0.3)) - 0.55, SrBox(gq - float2(0.0, -0.3), float2(0.55 + 0.1 * sin(gq.y * 6.0 + t * 5.0), 0.6)));
                half gh = SrFill(body * 0.12, aa) * inW;
                c = lerp(c, NlHex(235, 255, 225), gh);
                e += NlHex(200, 255, 200) * gh * 0.8h;
                half eyes = SrFill(min(SrEllipse(gq - float2(-0.2, 0.35), float2(0.1, 0.16)), SrEllipse(gq - float2(0.2, 0.35), float2(0.1, 0.16))) * 0.12, aa);
                c = lerp(c, NlHex(30, 40, 30), eyes * gh);
                e *= 1.0h - eyes * gh;
            }
        }
        // ectoplasm dripping from the top edge
        float drip = 0.86 - 0.12 * pow(saturate(sin(x * 7.0 + key) * 0.5 + 0.5), 6.0) - 0.04 * SrNoise2(float2(x * 14.0, key));
        half oz = SrFill(drip - y, aa);
        c = lerp(c, NlHex(90, 160, 90), oz);
        e += NlHex(90, 255, 130) * oz * (half)(0.5 + 0.3 * sin(t * 2.0 + x)) * 0.8h;
    }
    else if (L == 2)
    {
        c = lerp(NlHex(22, 30, 46), NlHex(36, 46, 66), (half)SrNoise2(p * float2(3.0, 6.0) + key));
        bool neonLeg = kind != 1;
        if (neonLeg)
        {
            float2 wg = float2(frac(x * 3.0), frac(y * 2.4 - 0.05));
            float2 wi = float2(floor(x * 3.0), floor(y * 2.4 - 0.05));
            half isWin = (half)(wg.x > 0.18 && wg.x < 0.82 && wg.y > 0.2 && wg.y < 0.8 && wi.y >= 0.0 && wi.y < 2.0);
            float h = NlHash(wi + key);
            half3 wc = h < 0.35 ? NlHex(255, 90, 170) : h < 0.6 ? NlHex(80, 230, 255) : h < 0.85 ? NlHex(255, 200, 120) : NlHex(10, 14, 20);
            half blink = (half)step(0.08, frac(t * 0.3 + h * 7.0));
            c = lerp(c, wc * 0.4h, isWin);
            e += wc * isWin * (h < 0.85 ? 1.3h : 0.0h) * blink;
        }
        if (fmod(cell + serial, 4.0) < 1.0)
        {
            // a vertical neon sign: hanzi in pink on a dark board
            float2 sq = float2(q.x + 0.25, y);
            half board = SrFill(SrBox(sq - float2(0.0, 0.42), float2(0.12, 0.34)), aa);
            c = lerp(c, NlHex(14, 10, 18), board);
            float2 gq = float2((sq.x + 0.1) / 0.2, frac((y - 0.1) / 0.3));
            half glyph = NlHanzi(gq, floor((y - 0.1) / 0.3) + cell * 3.0 + key, 0.07, 0.04) * board;
            half fl = (half)(0.8 + 0.2 * step(0.1, frac(t * 0.7 + cell * 0.31)));
            e += NlHex(255, 50, 110) * glyph * 2.2h * fl;
            e += NlHex(255, 50, 110) * SrLine(SrBox(sq - float2(0.0, 0.42), float2(0.12, 0.34)), 0.008, aa) * 1.5h * fl;
        }
        // snow cap and icicles
        float cap = 0.84 + 0.04 * SrNoise2(float2(x * 9.0, key));
        float icicle = abs(frac(x * 7.0) - 0.5) * 2.0;
        float iceY = cap - 0.16 * (1.0 - icicle) * step(0.55, NlHash(float2(floor(x * 7.0), key + 1.0)));
        half snow = SrFill(cap - y, aa);
        half icy = SrFill(iceY - y, aa) * (1.0h - snow);
        c = lerp(c, NlHex(236, 242, 255), snow);
        c = lerp(c, NlHex(170, 210, 240), icy);
        e += NlHex(120, 180, 255) * icy * 0.25h;
    }
    else if (L == 3)
    {
        c = lerp(NlHex(16, 26, 30), NlHex(30, 46, 52), (half)SrNoise2(p * float2(2.0, 5.0) + key));
        // rows of small warm windows
        float2 wg = float2(frac(x * 6.0), frac(y * 4.0));
        float2 wi = float2(floor(x * 6.0), floor(y * 4.0));
        half win = (half)(wg.x > 0.25 && wg.x < 0.75 && wg.y > 0.3 && wg.y < 0.75);
        float h = NlHash(wi + key);
        c = lerp(c, NlHex(8, 12, 14), win);
        e += (h < 0.5 ? NlHex(255, 190, 110) : h < 0.65 ? NlHex(120, 240, 255) : half3(0, 0, 0)) * win * 0.9h;
        if (kind <= 2)
        {
            // big red neon hanzi, one per cube, on a dark sign
            float2 sq = q - float2(0.0, 0.0);
            float bx = SrBox(sq, float2(0.34, 0.36));
            half board = SrFill(bx, aa);
            c = lerp(c, NlHex(30, 6, 10), board);
            half g = NlHanzi(sq / 0.6 + 0.5, cell + serial * 5.0 + key, 0.055, 0.03) * board;
            half fl = (half)(0.85 + 0.15 * sin(t * 13.0 + cell * 2.0));
            half3 neon = kind == 1 ? NlHex(255, 120, 60) : NlHex(255, 40, 60);
            c = lerp(c, neon * 0.5h, g);
            e += neon * g * 2.6h * fl + neon * SrLine(bx, 0.01, aa) * 1.4h;
        }
        else if (kind == 3)
        {
            // a pink banner of characters along the leg
            float by = y - 0.62;
            half band = SrFill(abs(by) - 0.12, aa);
            c = lerp(c, NlHex(40, 8, 30), band);
            float2 gq = float2(frac(x * 3.0), (by + 0.1) / 0.2);
            half g = NlHanzi(gq, floor(x * 3.0) + key, 0.06, 0.05) * band;
            e += NlHex(255, 80, 200) * (g * 2.2h + SrLine(abs(by) - 0.12, 0.01, aa) * 1.2h);
        }
        e += NlHex(60, 255, 230) * SrLine(y - 0.95, 0.012, aa) * 1.2h;
    }
    else if (L == 4)
    {
        float2 px = floor(float2(x, y) * 16.0);
        float lx = px.x - cell * 16.0;
        half3 wall = NlHash(float2(cell, key)) > 0.5 ? NlHex(70, 60, 120) : NlHex(60, 90, 130);
        c = wall;
        // brick pixels
        c *= (half)(0.92 + 0.12 * step(0.5, frac((px.x + floor(px.y / 2.0) * 2.0) / 4.0)));
        // shop window
        half winA = (half)(px.y >= 1.0 && px.y <= 7.0 && lx >= 2.0 && lx <= 13.0);
        float h = NlHash(float2(cell, key + 9.0));
        half3 inside = h < 0.33 ? NlHex(255, 120, 220) : h < 0.66 ? NlHex(90, 230, 255) : NlHex(255, 200, 90);
        c = lerp(c, inside * 0.45h, winA);
        // pixel figures / cabinets inside
        half fig = (half)(fmod(lx + floor(t * 2.0 + h * 5.0), 5.0) < 2.0 && px.y <= 5.0 && NlHash(float2(px.x, cell)) > 0.4);
        c = lerp(c, NlHex(30, 20, 50), fig * winA);
        e += inside * winA * (1.0h - fig) * 0.9h;
        c = lerp(c, NlHex(30, 26, 44), (half)((px.y == 0.0 || px.y == 8.0 || lx == 1.0 || lx == 14.0) && px.y <= 8.0 && lx >= 1.0 && lx <= 14.0));
        // sign band with a word
        half bandA = (half)(px.y >= 9.0 && px.y <= 14.0);
        c = lerp(c, NlHex(20, 14, 30), bandA);
        float wx = fmod(px.x + 64.0 * 100.0, 32.0);
        int word = (int)fmod(floor(px.x / 32.0) * 3.0 + serial + (kind == 2 ? 3.0 : 0.0), 10.0);
        half txt = NlText(int2((int)wx - 4, (int)px.y - 9), word) * bandA;
        half3 neon = fmod(floor(px.x / 32.0) + serial, 3.0) < 1.0 ? NlHex(255, 70, 200) : fmod(floor(px.x / 32.0) + serial, 3.0) < 2.0 ? NlHex(70, 240, 255) : NlHex(255, 230, 80);
        half blink = (half)(0.75 + 0.25 * step(0.5, frac(t * 1.5 + serial * 0.37)));
        e += neon * txt * 2.4h * blink;
        // awning stripes on top
        half awn = (half)(px.y >= 15.0);
        c = lerp(c, fmod(px.x, 4.0) < 2.0 ? NlHex(255, 90, 160) : NlHex(250, 240, 250), awn);
    }
    else if (L == 5)
    {
        c = lerp(NlHex(24, 110, 110), NlHex(50, 160, 140), (half)SrFbm(p * float2(2.0, 3.0) + key));
        float2 wg = float2(frac(x * 5.0), frac(y * 5.0));
        float2 wi = float2(floor(x * 5.0), floor(y * 5.0));
        half win = (half)(wg.x > 0.2 && wg.x < 0.8 && wg.y > 0.25 && wg.y < 0.8 && wi.y >= 1.0 && wi.y <= 3.0);
        float h = NlHash(wi + key);
        half3 amber = h < 0.5 ? NlHex(255, 196, 70) : h < 0.8 ? NlHex(255, 130, 50) : NlHex(120, 255, 200);
        c = lerp(c, NlHex(10, 40, 44), win);
        e += amber * win * 1.1h;
        if (kind == 1 || kind == 4)
        {
            float2 pq = q - float2(0.0, 0.05);
            half port = SrFill(length(pq) - 0.2, aa);
            c = lerp(c, NlHex(250, 210, 100), SrLine(length(pq) - 0.2, 0.03, aa));
            c = lerp(c, NlHex(20, 40, 60), port);
            e += NlHex(120, 255, 240) * port * (half)(0.5 + 0.5 * smoothstep(0.2, 0.0, length(pq - float2(0.06, 0.06)))) * 1.4h;
        }
        // deco bands: red neon below the cornice, gold trim, ink lines
        e += NlHex(255, 50, 60) * SrLine(y - 0.88, 0.02, aa) * 2.0h;
        c = lerp(c, NlHex(240, 190, 90), SrFill(abs(y - 0.95) - 0.04, aa));
        c = lerp(c, NlHex(20, 20, 40), SrLine(y - 0.12, 0.01, aa));
        c *= (half)(0.92 + 0.12 * SrNoise2(p * float2(40.0, 6.0)));   // gouache hatching
    }
    else if (L == 6)
    {
        // slate with diagonal brush strokes, moss over the top, ferns hanging
        float s = SrNoise2(float2((x + y * 0.6) * 9.0, (y - x * 0.3) * 1.5) + key);
        c = lerp(NlHex(36, 52, 52), NlHex(84, 104, 96), (half)s);
        c *= (half)(0.85 + 0.25 * SrNoise2(p * float2(2.0, 0.8) + key));
        float mossY = 0.78 - 0.14 * pow(saturate(SrNoise2(float2(x * 3.0, key))), 2.0) - 0.06 * sin(x * 11.0);
        half moss = SrFill(mossY - y, aa);
        c = lerp(c, lerp(NlHex(60, 130, 40), NlHex(120, 190, 60), (half)SrNoise2(p * 12.0)), moss);
        float fx = frac(x * 2.0) - 0.5;
        float fy = 0.8 - y;
        half fern = (half)step(0.5, NlHash(float2(floor(x * 2.0), key))) * SrLine(fx - 0.05 * sin(fy * 20.0), 0.02 + 0.03 * saturate(fy * 3.0), aa) * (half)step(0.0, fy) * (half)step(fy, 0.35);
        c = lerp(c, NlHex(70, 150, 50), fern);
    }
    else
    {
        // Grimoire: dark teal carved wood with golden swirl glyphs, a candle burning on some cubes
        c = lerp(NlHex(24, 52, 50), NlHex(44, 84, 78), (half)SrNoise2(float2(x * 3.0, y * 12.0) + key));
        float2 sq = q - float2(0.0, 0.0);
        float a = atan2(sq.y, sq.x);
        float r = length(sq);
        float spiral = abs(frac((a / 6.2832) - r * 3.2 + NlHash(float2(cell, key)) ) - 0.5) / 3.2;
        half sw = SrLine(spiral, 0.012, aa) * (half)step(r, 0.33) * (half)step(0.05, r);
        c = lerp(c, NlHex(220, 170, 80), sw);
        e += NlHex(255, 170, 60) * sw * 0.25h;
        if (NlHash(float2(cell, key + 2.0)) > 0.7)
        {
            float2 cq = q - float2(0.3, -0.18);
            half candle = SrFill(SrBox(cq, float2(0.035, 0.12)), aa);
            c = lerp(c, NlHex(240, 225, 190), candle);
            float fl = 0.02 * sin(t * 13.0 + cell);
            float2 fq = cq - float2(fl, 0.17);
            half flame = SrFill(SrEllipse(fq, float2(0.025, 0.05)), aa);
            e += NlHex(255, 190, 80) * (flame * 2.2h + (half)exp(-length(fq) * 18.0) * 0.6h);
        }
        c = lerp(c, NlHex(200, 150, 70), SrLine(y - 0.93, 0.012, aa));
        c = lerp(c, NlHex(12, 26, 26), SrLine(y - 0.06, 0.02, aa));
    }
}

half3 NlLegColor(float level, float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    int L = (int)(level + 0.5);
    if (LEGF_NL8 && L == 8) return FnLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);
    if (LEGF_NL9 && L == 9) return TyLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);   // Tsukiyo
    if (LEGF_NL10 && L == 10) return MoLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // The Mooooo
    if (LEGF_NL11 && L == 11) return ApLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Apocalypse
    if (LEGF_NL12 && L == 12) return LpLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Lantern Peaks
    if (LEGF_NL14 && L == 14) return UwLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Atlantis
    if (LEGF_NL13 && L == 13) return CyLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Cyber City
    if (LEGF_NL15 && L == 15) return VsLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Verdant Spires
    if (LEGF_NL16 && L == 16) return NfLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // New Friend
    if (LEGF_NL17 && L == 17) return OdLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Ocean Drive
    if (LEGF_NL18 && L == 18) return ChLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Chicago
    if (LEGF_NL19 && L == 19) return VgLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Las Vegas
    if (LEGF_NL20 && L == 20) return SmLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Smoke Show
    if (LEGF_NL21 && L == 21) return TkLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Toy Kingdom
    if (LEGF_NL22 && L == 22) return BrLegColor(posOS, nOS, nWS, wp, col, lLeft, lRight, tint, leg);  // Block Rain
    if (!LEGF_NLC) return col;   // classic levels 1-7 not in this variant (never reached: the keywords follow the globals)
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
    float t = _NlBackdrop.y;

    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 legW = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
    bool hasLeg = leg.w > 0.5;
    float u = hasLeg ? leg.x + posOS.z : dot(origin, legW) + posOS.z + 500.0;
    float3 lateral = origin - legW * dot(origin, legW);
    float serial = hasLeg ? floor(leg.z + 0.5) : floor(frac(dot(round(lateral * 2.0), float3(0.173, 0.311, 0.071))) * 977.0);
    float key = serial * 1.37 + L * 11.0;
    int kind = (int)fmod(serial * 5.0, 6.0);

    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float v = dot(posOS, upOS) + 0.5;
    float lat = dot(posOS, latOS) + 0.5;

    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half k = saturate(PixLum(col) / lumMax);
    half shadeMul = lerp(0.62h, 1.0h, k) * tintMax;

    half3 c = col, e = 0;
    if (nWS.y > 0.6)
    {
        float2 p = (lvl && !cap) ? float2(u, lat) : posOS.xy + 0.5;
        float edge = (lvl && !cap) ? min(lat, 1.0 - lat) : 0.5 - max(abs(posOS.x), abs(posOS.y));
        NlTop(L, p, edge, serial, key, kind, aa, wp, t, c, e);
        // every level: a bright lip along both edges and a slightly brighter deck than the painting behind it
        c = lerp(c, c * 1.3h + 0.06h, SrLine(edge - 0.014, 0.011, aa));
        c *= 1.1h;
        c *= tintMax;
    }
    else if (nWS.y < -0.6)
    {
        c = (L == 2 ? NlHex(20, 26, 40) : L == 6 ? NlHex(30, 40, 38) : L == 5 ? NlHex(30, 20, 40) : NlHex(16, 18, 24)) * tintMax;
    }
    else
    {
        float x = lvl ? (cap ? lat + 977.0 * sign(nOS.z) : u) : ((an.x > 0.5 ? posOS.y : posOS.x) + 0.5) + (an.x > 0.5 ? 31.0 : 57.0);
        float y = lvl ? v : frac(-wp.y);
        NlSide(L, x, y, serial, key, kind, aa, t, c, e);
        // every level: darker toward the bottom and a dark seam under the top edge, so the top reads as the path
        c *= lerp(0.62h, 1.0h, (half)smoothstep(0.0, 0.55, y));
        c = lerp(c, c * 0.35h, SrLine(y - 0.975, 0.02, aa));
        c = lerp(c * half3(0.86h, 0.88h, 1.0h), c, k);
        c *= shadeMul;
        e *= lerp(0.8h, 1.0h, k);
    }
    return c + e;
}

#endif
