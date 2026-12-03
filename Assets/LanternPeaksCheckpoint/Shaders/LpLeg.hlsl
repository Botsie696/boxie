#ifndef LP_CP_LEG_INCLUDED
#define LP_CP_LEG_INCLUDED

// "Lantern Peaks" legs (3.12, design 12 - NeonLeg.hlsl hands L == 12 here): every leg is ONE wooden walkway, the same
// way the reference's plank bridges hang between the pillars. Everything is laid out in leg coordinates (u along the
// whole leg, never per cube), so no cube edge ever shows:
//   deck    boards laid ACROSS the walkway on a pitch that never lines up with the cubes, grain, nails, a long timber
//           stringer down both rims, a cross-beam at each end, a thin ink outline round the whole leg
//   sides   a fascia beam under the deck, long siding boards with staggered butt joints, posts at their own spacing,
//           glowing paper lanterns hung between some posts, and on many legs a framed PAINTING (moon and cranes /
//           sunset peaks / a lantern festival) centred on the leg
//   vertical legs  one lattice tower each (frame posts, ties, X-bracing, a lantern at the head), like the reference's
//           lamp towers
// Each leg picks one of three woods (weathered grey, honey, walnut), so neighbours differ while each reads as one piece.
// Faces are shaded here (deck light, screen-left side warm, screen-right side a cool blue shade); the scene light only
// adds cast shadows (left / right look colours have equal luminance on purpose).

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/LanternPeaksCheckpoint/Shaders/LpCommon.hlsl"

void LpWood(int variant, out half3 base, out half3 dark, out half3 light)
{
    if (variant == 0)      { base = NlHex(170, 148, 122); dark = NlHex(96, 80, 68);  light = NlHex(210, 192, 164); }   // weathered grey-brown
    else if (variant == 1) { base = NlHex(204, 156, 96);  dark = NlHex(122, 84, 50);  light = NlHex(236, 196, 136); }   // honey
    else                   { base = NlHex(158, 112, 80);  dark = NlHex(86, 56, 42);   light = NlHex(200, 156, 116); }   // walnut
}

// The face tone. Under the orthographic camera the three visible faces must part by VALUE (the user: the legs were hard
// to read): deck brightest in the last warm light, the side turned to screen-left clearly a step darker and warm, the other
// side a deep cool blue shade - three distinct steps, never two faces alike.
half3 LpTone(half3 c, half sideLit, bool deck)
{
    if (deck) return c * half3(1.12h, 1.07h, 0.98h);
    return lerp(c * half3(0.34h, 0.4h, 0.6h), c * half3(0.74h, 0.66h, 0.56h), sideLit);
}

// A stepped pillar with a house and a curved roof on it, as a silhouette (for the paintings). Returns its SDF.
float LpPillarSil(float2 p, float x0, float w, float top)
{
    float body = SrBox(p - float2(x0, top * 0.5), float2(w * (0.85 + 0.15 * saturate(p.y / max(top, 0.01))), top * 0.5));
    float house = SrBox(p - float2(x0, top + 0.05), float2(w * 0.7, 0.05));
    float eave = SrBox(p - float2(x0, top + 0.11), float2(w * 1.15, 0.012)) - 0.006;
    float roof = SrBox(p - float2(x0, top + 0.14), float2(w * 0.55, 0.03));
    return min(min(body, house), min(eave, roof));
}

// The painting inside a frame: p.x in -xw..xw, p.y 0 (bottom) .. 1 (top). Moves slowly (_NlBackdrop.y time).
half3 LpPicture(int pick, float2 p, float xw, float aa, float t, float seed, inout half3 glow)
{
    half3 ink = LpInk();
    half3 c;
    if (pick == 0)
    {
        // MOON AND CRANES: a night sky, a big moon, house pillars, a cloud sea, two cranes flying across
        c = lerp(NlHex(70, 128, 168), NlHex(22, 36, 80), (half)saturate(p.y * 1.1));
        float2 mq = p - float2(xw * 0.42, 0.68);
        float md = length(mq) - 0.15;
        c = lerp(c, NlHex(110, 150, 196), (half)exp(-max(md, 0.0) * 12.0) * 0.6h);
        c = lerp(c, NlHex(255, 244, 206), SrFill(md, aa));
        glow += NlHex(255, 236, 190) * SrFill(md, aa) * 0.3h;
        float pil = min(LpPillarSil(p, -xw * 0.62, 0.09, 0.5), min(LpPillarSil(p, -xw * 0.12, 0.07, 0.34), LpPillarSil(p, xw * 0.78, 0.08, 0.42)));
        c = lerp(c, NlHex(30, 44, 74), SrFill(pil, aa));
        // lit windows in the pillar houses
        float2 wq = float2(frac(p.x * 22.0) - 0.5, frac(p.y * 18.0) - 0.5);
        half win = SrFill(SrBox(wq, float2(0.18, 0.2)), aa * 22.0) * (half)step(PixHash2(floor(float2(p.x * 22.0, p.y * 18.0)) + seed), 0.18) * SrFill(pil + 0.012, aa);
        c = lerp(c, NlHex(255, 190, 96), win);
        glow += NlHex(255, 170, 80) * win * 0.5h;
        float cb = 0.2 + 0.04 * sin(p.x * 9.0 + t * 0.4 + seed) + 0.025 * sin(p.x * 23.0 - t * 0.3);
        c = lerp(c, NlHex(96, 150, 176), SrFill(p.y - cb, aa));
        c = lerp(c, NlHex(176, 216, 226), SrLine(p.y - cb + 0.025, 0.02, aa) * 0.8h);   // the lit tops of the cloud
        [unroll] for (int k = 0; k < 2; k++)
        {
            float span = xw * 2.0 + 0.6;
            float2 cc = float2(frac(t * 0.025 + k * 0.41 + seed * 0.13) * span - span * 0.5, 0.56 + 0.12 * k + 0.02 * sin(t * 0.7 + k));
            float2 q = (p - cc) * (k == 0 ? 1.0 : 1.3);
            float flap = sin(t * 3.0 + k * 2.0);
            float bd = SrEllipse(q, float2(0.055, 0.014));
            bd = min(bd, SrSeg(q, float2(0.045, 0.0), float2(0.08, 0.02)) - 0.006);
            bd = min(bd, SrSeg(q, float2(-0.02, 0.0), float2(0.04, 0.09 * flap)) - 0.012);
            bd = min(bd, SrSeg(q, float2(-0.02, 0.0), float2(-0.06, 0.08 * flap)) - 0.01);
            c = lerp(c, NlHex(250, 248, 240), SrFill(bd, aa));
            c = lerp(c, NlHex(230, 40, 40), SrFill(length(q - float2(0.078, 0.022)) - 0.009, aa));
        }
    }
    else if (pick == 1)
    {
        // SUNSET PEAKS: an orange-to-violet sky, a low sun, three ranges of peaks, a flock in a V
        c = lerp(NlHex(255, 176, 108), NlHex(232, 110, 128), (half)saturate(p.y * 1.6 - 0.2));
        c = lerp(c, NlHex(106, 88, 152), (half)saturate(p.y * 2.0 - 1.0));
        float sd = length(p - float2(-xw * 0.25, 0.45)) - 0.13;
        c = lerp(c, NlHex(255, 232, 160), SrFill(sd, aa));
        glow += NlHex(255, 200, 120) * SrFill(sd, aa) * 0.3h;
        [unroll] for (int k = 0; k < 3; k++)
        {
            float kk = k;
            float h = 0.5 - kk * 0.12 + 0.12 * abs(sin(p.x * (3.0 + kk * 1.7) + seed + kk * 2.0)) + 0.05 * sin(p.x * 11.0 + kk);
            half3 pc = k == 0 ? NlHex(170, 124, 172) : k == 1 ? NlHex(98, 86, 140) : NlHex(42, 46, 86);
            c = lerp(c, pc, SrFill(p.y - h, aa));
        }
        [unroll] for (int b = 0; b < 5; b++)
        {
            float2 bc = float2(xw * 0.15 + abs(b - 2.0) * 0.07 + 0.03 * sin(t * 0.3), 0.74 - abs(b - 2.0) * 0.04 + (b - 2.0) * 0.01);
            float2 q = p - bc;
            float fl = 0.012 * sin(t * 4.0 + b);
            float v = min(SrSeg(q, float2(-0.025, 0.01 + fl), float2(0.0, 0.0)), SrSeg(q, float2(0.0, 0.0), float2(0.025, 0.01 + fl)));
            c = lerp(c, ink, SrLine(v, 0.004, aa));
        }
    }
    else
    {
        // LANTERN FESTIVAL: deep blue, a house on a pillar, sky lanterns drifting up
        c = lerp(NlHex(40, 72, 118), NlHex(16, 22, 52), (half)saturate(p.y));
        float pil = LpPillarSil(p, -xw * 0.5, 0.11, 0.42);
        c = lerp(c, NlHex(28, 34, 60), SrFill(pil, aa));
        half hw = SrFill(SrBox(p - float2(-xw * 0.5, 0.47), float2(0.04, 0.018)), aa);
        c = lerp(c, NlHex(255, 196, 100), hw);
        glow += NlHex(255, 170, 80) * hw * 0.6h;
        float cb = 0.14 + 0.03 * sin(p.x * 12.0 + t * 0.35);
        c = lerp(c, NlHex(70, 110, 150), SrFill(p.y - cb, aa));
        [unroll] for (int k = 0; k < 7; k++)
        {
            float h1 = PixHash2(float2(k, seed)), h2 = PixHash2(float2(k, seed + 3.1));
            float y = frac(h2 + t * (0.012 + 0.01 * h1)) * 1.1 - 0.05;
            float2 lc = float2((h1 * 2.0 - 1.0) * xw * 0.9 + 0.02 * sin(t * 0.8 + k), y);
            float2 q = p - lc;
            float r = 0.025 + 0.015 * h2;
            float ld = SrEllipse(q, float2(r * 0.8, r));
            half lk = SrFill(ld, aa) * (half)smoothstep(0.0, 0.15, y) * (half)(1.0 - smoothstep(0.85, 1.0, y));
            c = lerp(c, NlHex(255, 200, 110), lk);
            c += NlHex(255, 150, 70) * (half)exp(-max(length(q) - r, 0.0) * 40.0) * 0.2h * (half)smoothstep(0.0, 0.15, y);
            glow += NlHex(255, 170, 80) * lk * 0.6h;
        }
    }
    return c;
}

half3 LpLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
    float t = _NlBackdrop.y;

    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 legW = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
    bool hasLeg = leg.w > 0.5;
    float L = hasLeg ? max(leg.y, 1.0) : 6.0;
    float u = hasLeg ? leg.x + posOS.z : frac((dot(origin, legW) + posOS.z) / 6.0) * 6.0;
    float3 lateral = origin - legW * dot(origin, legW);
    float serial = hasLeg ? floor(leg.z + 0.5) : floor(frac(dot(round(lateral * 2.0), float3(0.173, 0.311, 0.071))) * 977.0);
    float h1 = NlHash1(serial * 1.31 + 7.0), h2 = NlHash1(serial * 2.17 + 3.0), h3 = NlHash1(serial * 0.73 + 11.0);
    int variant = (int)fmod(serial, 3.0);
    half3 wood, woodD, woodL;
    LpWood(variant, wood, woodD, woodL);

    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float v = dot(posOS, upOS) + 0.5;
    float lat = dot(posOS, latOS) + 0.5;
    float endD = hasLeg && lvl ? min(u, L - u) : 1.0;

    float3 camR = UNITY_MATRIX_V[0].xyz;
    half sideLit = (half)smoothstep(-0.3, 0.3, -dot(nWS, camR));
    bool flip = dot(legW, camR) < 0.0;   // paintings read left to right on screen

    // the scene light only darkens shadowed faces (cast shadows); left / right colours are equal on purpose
    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half k = saturate(PixLum(col) / lumMax);
    half shadeMul = lerp(0.66h, 1.0h, k) * tintMax;

    half3 ink = LpInk();
    half3 glow = 0;
    half3 c;

    if (nWS.y > 0.6)
    {
        // ---- the deck: boards across the walkway
        float x = lvl && !cap ? u : posOS.x + 0.5 + serial * 0.37;
        float yy = lvl && !cap ? lat : posOS.y + 0.5;
        const float pitch = 0.29;
        float bi = floor(x / pitch), bf = frac(x / pitch);
        float bh = PixHash2(float2(bi, serial * 0.7 + 1.3)), bh2 = PixHash2(float2(bi + 0.5, serial + 9.1));
        c = lerp(wood, woodL, (half)(0.15 + 0.5 * bh));
        c = lerp(c, woodD, (half)(bh2 > 0.86 ? 0.45 : 0.0));                                 // an odd darker board
        // grain along each board, a knot now and then
        float gr = sin((bf * pitch * 70.0) + LpWash(float2(yy * 2.2, bi * 1.7)) * 7.0);
        c = lerp(c, c * 0.84h, SrLine(gr, 0.18, 0.25) * 0.6h);
        float2 kq = float2((bf - 0.5) * pitch, yy - (0.3 + 0.4 * bh));
        c = lerp(c, woodD, SrLine(length(kq * float2(1.0, 0.55)) - 0.035, 0.008, aa) * (half)step(0.72, bh2));
        // gaps between the boards (an ink-dark gap with a lit lip after it)
        float gx = min(bf, 1.0 - bf) * pitch;
        c = lerp(c, c * 1.12h, SrFill(abs(bf * pitch - 0.022) - 0.01, aa) * 0.6h);
        c = lerp(c, woodD * 0.45h, SrFill(gx - 0.011, aa));
        // nails near both rims
        float2 nq = float2((bf - 0.5) * pitch, min(yy, 1.0 - yy) - 0.16);
        c = lerp(c, woodD * 0.5h, SrFill(length(nq) - 0.016, aa));
        // a little lighter down the middle (worn by feet)
        c *= (half)(1.0 + 0.07 * (1.0 - saturate(abs(yy - 0.5) * 2.4)));
        // the stringers: one long timber down each rim, bolts on their own spacing
        float rim = min(yy, 1.0 - yy);
        float2 bq = float2(frac((x + serial * 0.53) / 1.73) * 1.73 - 0.86, rim - 0.04);
        half3 rail = lerp(woodD, wood, 0.45h) * (half)(1.0 + 0.08 * sin(x * 31.0 + LpWash(float2(x * 0.7, yy * 9.0)) * 5.0));
        rail = lerp(rail, ink, SrFill(length(bq) - 0.012, aa) * 0.8h);
        c = lerp(c * 0.82h, c, (half)smoothstep(0.075, 0.1, rim));                           // the stringers' shadow on the boards
        c = lerp(c, rail, SrFill(rim - 0.07, aa));
        // a cross-beam at each end of the leg
        if (lvl && !cap && hasLeg)
        {
            c = lerp(c, lerp(woodD, wood, 0.35h), SrFill(endD - 0.1, aa));
            c = lerp(c, ink, SrFill(endD - 0.014, aa));
        }
        c = lerp(c, ink, SrFill(rim - 0.012, aa));
        // a bright lip just inside the ink outline: the deck's edge catches the light, so the deck parts from its sides
        c = lerp(c, woodL * 1.25h, SrFill(abs(rim - 0.022) - 0.008, aa) * 0.85h);
        c = LpTone(c, 1.0h, true);
        return c * shadeMul + glow;
    }
    if (nWS.y < -0.6) return LpTone(woodD, 0.0h, false) * 0.6h * tintMax;

    if (!lvl)
    {
        // ---- a vertical leg: ONE lattice tower over the whole column
        float a, hb;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        half3 inner = lerp(NlHex(40, 46, 66), NlHex(64, 66, 84), (half)LpWash(float2(a * 3.0, hb * 0.8 + serial)));
        // vertical boards behind the lattice
        float vb = frac(a * 4.0);
        inner = lerp(inner, inner * 0.7h, SrLine(vb, 0.03, aa * 4.0));
        c = inner;
        half3 frame = lerp(woodD, wood, 0.55h);
        // ties every ~1.15, X-bracing between them
        const float tieP = 1.15;
        float ti = floor(hb / tieP), tf = frac(hb / tieP);
        float2 bq = float2(a - 0.5, (tf - 0.5) * tieP);
        float xd = min(abs(bq.x * tieP * 0.95 - bq.y * 0.74), abs(bq.x * tieP * 0.95 + bq.y * 0.74));
        c = lerp(c, frame * 0.85h, SrFill(xd - 0.035, aa));
        c = lerp(c, frame, SrFill(min(tf, 1.0 - tf) * tieP - 0.045, aa));
        c = lerp(c, ink, SrLine(min(tf, 1.0 - tf) * tieP - 0.045, 0.006, aa));
        // the corner posts
        float pe = min(a, 1.0 - a);
        c = lerp(c, frame * (half)(1.0 + 0.1 * sin(hb * 13.0)), SrFill(pe - 0.13, aa));
        c = lerp(c, ink, SrLine(pe - 0.13, 0.007, aa));
        // a lantern at the head of the tower
        if (L > 2.2)
        {
            float2 lq = float2(a - 0.5, hb - (L - 0.55));
            c = LpLantern(c, lq, 0.2, aa, sin(t * 7.0 + serial), glow);
        }
        c = lerp(c, ink, SrFill(pe - 0.012, aa));
        c = LpTone(c, sideLit, false);
        return c * shadeMul + glow;
    }

    if (cap)
    {
        // ---- the leg's end: end grain of the beam (rings), a dark border
        float2 q = float2(lat - 0.5, v - 0.55);
        float ring = frac(length(q * float2(1.0, 1.3)) * 9.0 + LpWash(q * 3.0 + serial) * 0.8);
        c = lerp(woodD, wood, (half)(0.35 + 0.3 * smoothstep(0.3, 0.7, ring)));
        float e = 0.5 - max(abs(lat - 0.5), abs(v - 0.5));
        c = lerp(c, ink, SrFill(e - 0.03, aa));
        c = LpTone(c, sideLit, false);
        return c * shadeMul;
    }

    // ---- a level leg's side
    bool sideA = dot(nOS, latOS) > 0.0;
    float x = flip ? L - u : u;      // reading position on screen
    float y = v;
    c = wood;
    // the siding boards: four rows, butt joints staggered per row on their own lengths
    float row = floor(min(y, 0.799) / 0.2);
    float ry = frac(min(y, 0.799) / 0.2);
    float lenR = 1.5 + 1.6 * PixHash2(float2(row, serial + (sideA ? 0.0 : 5.0)));
    float offR = PixHash2(float2(row + 3.0, serial)) * lenR;
    float sj = (u + offR) / lenR;
    float si = floor(sj);
    float sh = PixHash2(float2(si, row * 7.0 + serial));
    // the siding is stained darker than the deck planks, so the walking surface always pops
    half3 stain = lerp(wood, woodD, 0.42h);
    c = lerp(stain, wood, (half)(0.1 + 0.4 * sh));
    c *= (half)(1.0 + 0.06 * sin(u * 20.0 + LpWash(float2(u * 0.6, row * 3.0 + y * 6.0)) * 6.0));
    c = lerp(c, woodD * 0.6h, SrFill(min(frac(sj), 1.0 - frac(sj)) * lenR - 0.01, aa));        // butt joints
    c = lerp(c, woodD * 0.55h, SrFill(abs(ry * 0.2 - 0.0) - 0.008, aa) * (half)step(0.02, y)); // row gaps
    c = lerp(c, c * 1.1h, SrFill(abs(ry * 0.2 - 0.025) - 0.012, aa) * 0.5h);                  // lit lip under each gap
    // the fascia beam under the deck, a shadow line under it, its lit top lip
    half3 beam = lerp(woodD, wood, 0.5h) * (half)(1.0 + 0.06 * sin(u * 9.0 + LpWash(float2(u * 0.4, 3.0)) * 8.0));
    c = lerp(c, beam, SrFill(0.8 - y, aa));
    c = lerp(c, c * 0.6h, SrFill(abs(y - 0.79) - 0.012, aa));
    c = lerp(c, woodL * 1.15h, SrFill(abs(y - 0.962) - 0.014, aa) * 0.9h);                  // the lit top lip (strong)

    // the paintings: one slot per ~9 units of leg (a long leg gets several, never every slot), each centred in its slot
    float nSlots = max(1.0, floor(L / 9.0));
    float slotL = L / nSlots;
    float slot = clamp(floor(u / slotL), 0.0, nSlots - 1.0);
    float W = min(3.4, slotL - 1.2);
    bool hasArt = hasLeg && W >= 1.8 && NlHash1(serial * 1.31 + slot * 4.7 + 7.0) < 0.62;
    float uc = (slot + 0.5) * slotL;
    float artD = abs(u - uc) - W * 0.5;     // < 0 inside the picture's span
    if (hasArt)
    {
        float2 m = float2(x - (flip ? L - uc : uc), y - 0.43);
        float2 hs = float2(W * 0.5, 0.31);
        float fr = SrBox(m, hs);
        c = lerp(c, c * 0.55h, SrFill(fr - 0.07, aa) * 0.6h);                            // its shadow on the boards
        c = lerp(c, NlHex(48, 30, 26), SrFill(fr - 0.055, aa));                             // the dark frame
        c = lerp(c, NlHex(222, 172, 86), SrLine(fr + 0.018, 0.007, aa));                    // a gold inner line
        float2 pp = float2(m.x / (hs.y * 2.0), (m.y + hs.y) / (hs.y * 2.0));
        int pick = (int)fmod(serial + slot + (sideA ? 0.0 : 1.0), 3.0);
        half3 pic = LpPicture(pick, pp, hs.x / (hs.y * 2.0), aa / (hs.y * 2.0), t, serial * 0.37 + slot * 1.9, glow);
        half inPic = SrFill(fr, aa);
        glow *= inPic;
        c = lerp(c, pic, inPic);
    }
    // posts at their own spacing (none inside the picture), lanterns hung between some of them
    const float P = 2.3;
    float px = u + serial * 0.71 + 0.4;
    float pf = frac(px / P) * P - P * 0.5;
    bool clearOfArt = !hasArt || artD > 0.3;
    if (clearOfArt && endD > 0.35)
    {
        half3 post = lerp(woodD, wood, 0.6h);
        post = lerp(post, post * 1.2h, (half)step(pf, -0.02));
        half pm = SrFill(abs(pf) - 0.075, aa) * (half)step(y, 0.8);
        c = lerp(c, post, pm);
        c = lerp(c, ink, SrLine(abs(pf) - 0.075, 0.006, aa) * (half)step(y, 0.8));
        c = lerp(c, ink, SrFill(length(float2(pf, y - 0.66)) - 0.016, aa) * pm);
        c = lerp(c, ink, SrFill(length(float2(pf, y - 0.18)) - 0.016, aa) * pm);
    }
    float lx = u + serial * 0.71 + 0.4 - P * 0.5;
    float li = floor(lx / P), lf = frac(lx / P) * P - P * 0.5;
    float lanternAt = u - lf;   // the lantern's u
    bool lanternClear = (!hasArt || abs(lanternAt - uc) - W * 0.5 > 0.35) && min(lanternAt, L - lanternAt) > 0.4;
    if (lanternClear && PixHash2(float2(li, serial + (sideA ? 2.0 : 6.0))) > 0.42)
    {
        float2 lq = float2(lf, y - 0.5);
        c = LpLantern(c, lq, 0.12, aa, sin(t * 6.0 + li * 2.3), glow);
    }
    // a little moss on the beam now and then
    float moss = LpWash(float2(u * 1.3 + serial, 2.0)) + (y - 0.86) * 1.2 - 0.62;
    c = lerp(c, LpLeafCol(float2(u, y) * 2.0 + serial, sideLit * 0.8h), SrFill(-moss, aa) * (half)step(0.8, y) * (half)step(0.5, h3));

    // depth: the side darkens toward its foot (the deck above shades it)
    c *= (half)lerp(0.68, 1.0, smoothstep(0.0, 0.55, y));
    // ink round the leg: foot, deck edge, ends
    c = lerp(c, ink, SrFill(y - 0.03, aa));
    if (hasLeg) c = lerp(c, ink, SrFill(endD - 0.03, aa));
    c = LpTone(c, sideLit, false);
    // lantern / painting light is not shaded
    return c * shadeMul + glow;
}

// ---------------------------------------------------------------- the obstacle pillar cap: a red lacquer lantern block

half3 LpObstacle(int block, float3 d, float3 n)
{
    half3 red = NlHex(230, 44, 40);
    if (block == 0) return red * 1.6h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = red * (half)(0.92 + 0.08 * LpWash(uv * 3.0));
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    c = lerp(c, NlHex(232, 180, 80), SrFill(fr - 0.07, aa));      // gold binding
    c = lerp(c, LpInk(), SrFill(fr - 0.025, aa));
    half3 glow = 0;
    if (!top && !bottom) c = LpLantern(c, q * float2(1.0, 1.0), 0.2, aa, sin(_NlBackdrop.y * 6.0), glow);
    return c * (top ? 1.0h : bottom ? 0.4h : 0.84h) + glow;
}

#endif
