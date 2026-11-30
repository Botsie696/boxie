#ifndef VS_CP_LEG_INCLUDED
#define VS_CP_LEG_INCLUDED

// "Verdant Spires" legs (3.12, design 15 - NeonLeg.hlsl hands L == 15 here): every leg is ONE printed comic-book walkway
// of the tower city, laid out in leg coordinates (u along the whole leg, never per cube):
//   deck    long riveted deck plates (joints on their own spacing), a grated centre strip, rivet rows and an ink rim
//   sides   a riveted cornice, panels with staggered seams and little dark portholes, a cable sagging between brackets,
//           glowing orb lamps on some brackets, moss creeping over the cornice now and then, and on many legs a framed
//           comic POSTER (a domed spire under drifting birds / a glowing orb / a hooded wanderer)
//   vertical legs  one tower column each: ring bands, windows, a cable down its side, an orb lamp at its head
// Faces are printed: lit face flat, the other in halftone mid tone, a hatched shade toward the foot - thin olive ink on
// every edge of the LEG (never between cubes). Three paints per leg (ochre / sage / rust), so neighbours differ.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/VerdantSpiresCheckpoint/Shaders/VsCommon.hlsl"

half3 VsPaint(int variant)
{
    return variant == 0 ? NlHex(214, 164, 34) : variant == 1 ? NlHex(150, 160, 84) : NlHex(208, 118, 44);
}

// A comic poster: p.x in -xw..xw, p.y 0..1. Ink frame drawn by the caller.
half3 VsPoster(int pick, float2 p, float xw, float aa, float t, float seed, inout half3 glow)
{
    half3 ink = VsInk();
    half3 c = lerp(NlHex(206, 222, 150), NlHex(240, 238, 196), (half)saturate(p.y));   // pale green mist sky
    c = lerp(c, lerp(c, ink, 0.25h), VsHalftone(p * 26.0, 0.25 + 0.25 * (1.0 - p.y), aa * 26.0) * 0.6h);
    if (pick == 0)
    {
        // a domed spire, birds drifting past
        float x0 = -xw * 0.3;
        float body = SrBox(p - float2(x0, 0.32), float2(0.09 + 0.02 * (0.5 - p.y), 0.32));
        float dome = length((p - float2(x0, 0.66)) * float2(1.0, 1.4)) - 0.12;
        dome = max(dome, 0.64 - p.y);
        float ant = SrSeg(p, float2(x0, 0.74), float2(x0, 0.92)) - 0.006;
        float tw = min(min(body, dome), ant);
        c = lerp(c, ink, SrFill(tw - 0.012, aa));
        c = lerp(c, NlHex(214, 164, 34), SrFill(body, aa));
        c = lerp(c, NlHex(232, 150, 40), SrFill(dome, aa));
        c = lerp(c, lerp(NlHex(214, 164, 34), ink, 0.4h), VsHatch((p - float2(x0, 0.0)) * 60.0, 0.6, aa * 60.0) * SrFill(body, aa) * (half)step(x0 + 0.02, p.x));
        // a far tower in mist
        c = lerp(c, NlHex(150, 180, 110), SrFill(SrBox(p - float2(xw * 0.55, 0.3), float2(0.06, 0.3)), aa));
        [unroll] for (int b = 0; b < 4; b++)
        {
            float2 bc = float2(frac(t * 0.03 + b * 0.27 + seed) * (xw * 2.0 + 0.2) - xw - 0.1, 0.7 + 0.08 * sin(b * 2.3) + 0.01 * sin(t + b));
            float2 q = p - bc;
            float fl = 0.012 * sin(t * 5.0 + b * 1.7);
            float v = min(SrSeg(q, float2(-0.025, 0.012 + fl), float2(0.0, 0.0)), SrSeg(q, float2(0.0, 0.0), float2(0.025, 0.012 + fl)));
            c = lerp(c, ink, SrLine(v, 0.004, aa));
        }
    }
    else if (pick == 1)
    {
        // a big glowing orb lamp on a bracket
        float2 oc = float2(xw * 0.1, 0.52);
        c = lerp(c, ink, SrFill(SrSeg(p, float2(-xw, 0.82), oc + float2(0.0, 0.16)) - 0.01, aa));
        c = VsOrb(c, p - oc, 0.15, aa, sin(t * 3.0 + seed), glow);
        c = lerp(c, ink, SrLine(length(p - oc) - 0.24, 0.006, aa) * 0.6h);
    }
    else
    {
        // the hooded wanderer seen from behind, looking up at the city
        float2 q = p - float2(0.0, 0.0);
        float cloak = SrEllipse(q - float2(0.0, 0.36), float2(0.16, 0.33));
        cloak = max(cloak, -(q.y - 0.05));
        float head = length((q - float2(0.0, 0.76)) * float2(1.0, 0.9)) - 0.09;
        float fig = min(cloak, head);
        c = lerp(c, NlHex(214, 164, 34), SrFill(SrBox(p - float2(-xw * 0.65, 0.4), float2(0.07, 0.42)), aa));   // a spire behind
        c = lerp(c, ink, SrFill(fig - 0.014, aa));
        c = lerp(c, NlHex(214, 108, 26), SrFill(cloak, aa));
        c = lerp(c, lerp(NlHex(214, 108, 26), ink, 0.45h), VsHatch(q * 70.0, 0.55, aa * 70.0) * SrFill(cloak, aa) * (half)step(0.03, q.x));
        c = lerp(c, NlHex(236, 196, 60), SrFill(head, aa));
        c = lerp(c, NlHex(220, 60, 30), SrLine(q.x - 0.02, 0.008, aa) * SrFill(head + 0.02, aa));
    }
    return c;
}

half3 VsLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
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
    float h3 = NlHash1(serial * 0.73 + 11.0);
    int variant = (int)fmod(serial, 3.0);
    half3 paint = VsPaint(variant);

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
    bool flip = dot(legW, camR) < 0.0;

    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half k = saturate(PixLum(col) / lumMax);
    half shadeMul = lerp(0.7h, 1.0h, k) * tintMax;

    half3 ink = VsInk();
    half3 glow = 0;
    half3 c;
    float2 grainP = wp.xz * 40.0 + wp.y * 23.0;

    if (nWS.y > 0.6)
    {
        // ---- the deck: long riveted plates, a grated centre strip
        float x = lvl && !cap ? u : posOS.x + 0.5 + serial * 0.37;
        float yy = lvl && !cap ? lat : posOS.y + 0.5;
        const float plateL = 2.3;
        float pj = (x + serial * 0.61) / plateL;
        float pIdx = floor(pj), pf = frac(pj) * plateL;
        float ph = PixHash2(float2(pIdx, serial));
        c = paint * (half)(1.04 + 0.06 * (ph - 0.5));
        // the grated centre strip
        float cs = abs(yy - 0.5);
        half grate = SrFill(cs - 0.2, aa);
        c = lerp(c, lerp(c * 0.74h, c, (half)step(0.5, frac(x * 9.0))), grate * 0.8h);
        c = lerp(c, ink, SrLine(cs - 0.2, 0.006, aa) * 0.7h);
        // plate joints (ink), a lit lip after each
        c = lerp(c, ink, SrFill(min(pf, plateL - pf) - 0.012, aa));
        c = lerp(c, c * 1.12h, SrFill(abs(pf - 0.04) - 0.02, aa) * 0.6h);
        // rivet rows along both rims
        float rim = min(yy, 1.0 - yy);
        float2 rq = float2(frac(x / 0.42) * 0.42 - 0.21, rim - 0.085);
        c = lerp(c, ink, SrFill(length(rq) - 0.022, aa));
        c = lerp(c, c * 1.25h, SrFill(length(rq + float2(0.008, -0.008)) - 0.01, aa));
        // moss tufts creeping in at the rims now and then
        float moss = VsWash(float2(x * 0.9 + serial, 1.0)) - 0.7 + (0.06 - rim) * 3.0;
        c = lerp(c, NlHex(84, 128, 54), SrFill(-moss, aa) * (half)step(0.5, h3));
        // paper grain, the ink rim, a cross-band at each end
        c *= 1.0h + VsGrain(grainP) * 0.05h;
        if (lvl && !cap && hasLeg) c = lerp(c, ink, SrFill(endD - 0.03, aa));
        c = lerp(c, ink, SrFill(rim - 0.022, aa));
        return c * shadeMul + glow;
    }
    if (nWS.y < -0.6) return paint * half3(0.4h, 0.46h, 0.36h) * tintMax;

    if (!lvl)
    {
        // ---- a vertical leg: ONE tower column
        float a, hb;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        float l = sideLit > 0.5h ? 0.8 : 0.5;
        l -= 0.25 * (1.0 - smoothstep(0.0, 2.5, hb));    // darker toward its foot
        c = VsPrint(paint, l, float2(a, hb), 9.0, aa);
        // ring bands every 1.4, windows between
        float bi = frac(hb / 1.4);
        c = lerp(c, ink, SrFill(abs(bi * 1.4 - 0.05) - 0.03, aa));
        c = lerp(c, c * 0.8h, SrFill(abs(bi * 1.4 - 0.13) - 0.04, aa));
        float2 wq = float2(a - 0.5, (bi - 0.55) * 1.4);
        half win = SrFill(SrBox(wq, float2(0.12, 0.22)), aa) * (half)step(0.35, PixHash2(float2(floor(hb / 1.4), serial)));
        c = lerp(c, ink, SrFill(SrBox(wq, float2(0.12, 0.22)) - 0.03, aa) * win);
        c = lerp(c, NlHex(40, 62, 46), win);
        // a cable down the right side
        c = lerp(c, ink, SrLine(a - 0.82 - 0.03 * sin(hb * 1.3 + serial), 0.012, aa));
        // an orb lamp at its head
        if (L > 2.2) c = VsOrb(c, float2(a - 0.5, hb - (L - 0.5)), 0.16, aa, sin(t * 4.0 + serial), glow);
        float pe = min(a, 1.0 - a);
        c = lerp(c, ink, SrFill(pe - 0.03, aa));
        c *= 1.0h + VsGrain(grainP) * 0.05h;
        return c * shadeMul + glow;
    }

    if (cap)
    {
        // ---- the leg's end: a riveted end plate
        float2 q = float2(lat - 0.5, v - 0.5);
        c = VsPrint(paint, sideLit > 0.5h ? 0.62 : 0.4, q, 9.0, aa);
        float e = 0.5 - max(abs(q.x), abs(q.y));
        float2 rq = abs(q) - 0.36;
        c = lerp(c, ink, SrFill(length(rq) - 0.035, aa));
        c = lerp(c, ink, SrFill(e - 0.04, aa));
        return c * shadeMul;
    }

    // ---- a level leg's side
    bool sideA = dot(nOS, latOS) > 0.0;
    float x = flip ? L - u : u;
    float y = v;
    float l = (sideLit > 0.5h ? 0.8 : 0.52) - 0.22 * (1.0 - smoothstep(0.05, 0.45, y));   // printed shade toward the foot
    c = VsPrint(paint, l, float2(u, y), 9.0, aa);
    // panels with staggered seams (their own spacing), a porthole in some
    float pl = 1.7 + 1.3 * PixHash2(float2(serial, sideA ? 1.0 : 2.0));
    float pj = (u + serial * 0.43) / pl;
    float pf = frac(pj) * pl;
    c = lerp(c, ink, SrFill(min(pf, pl - pf) - 0.012, aa) * (half)step(y, 0.78));
    float2 hq = float2(pf - pl * 0.5, y - 0.42);
    half hole = (half)step(0.55, PixHash2(float2(floor(pj), serial + 4.0)));
    c = lerp(c, ink, SrFill(length(hq) - 0.1, aa) * hole);
    c = lerp(c, NlHex(40, 70, 50), SrFill(length(hq) - 0.07, aa) * hole);
    c = lerp(c, NlHex(150, 210, 140), SrFill(length(hq - float2(-0.02, 0.025)) - 0.018, aa) * hole);
    // the cornice: a riveted band under the deck
    half3 corn = paint * (sideLit > 0.5h ? half3(1.0h, 0.96h, 0.86h) : half3(0.7h, 0.74h, 0.66h));
    c = lerp(c, corn, SrFill(0.8 - y, aa));
    c = lerp(c, ink, SrLine(y - 0.8, 0.008, aa));
    float2 rq = float2(frac(u / 0.5) * 0.5 - 0.25, y - 0.89);
    c = lerp(c, ink, SrFill(length(rq) - 0.02, aa));

    // the posters: one slot per ~10 units, about half the slots
    float nSlots = max(1.0, floor(L / 10.0));
    float slotL = L / nSlots;
    float slot = clamp(floor(u / slotL), 0.0, nSlots - 1.0);
    float W = min(2.6, slotL - 1.4);
    bool hasArt = hasLeg && W >= 1.6 && NlHash1(serial * 1.7 + slot * 3.9 + 2.0) < 0.55;
    float uc = (slot + 0.5) * slotL;
    if (hasArt)
    {
        float2 m = float2(x - (flip ? L - uc : uc), y - 0.42);
        float2 hs = float2(W * 0.5, 0.3);
        float fr = SrBox(m, hs);
        c = lerp(c, ink, SrFill(fr - 0.05, aa));                                      // the ink frame
        c = lerp(c, NlHex(244, 236, 200), SrFill(fr - 0.02, aa));                     // paper margin
        float2 pp = float2(m.x / (hs.y * 2.0), (m.y + hs.y) / (hs.y * 2.0));
        int pick = (int)fmod(serial + slot + (sideA ? 0.0 : 1.0), 3.0);
        half3 g2 = 0;
        half3 pic = VsPoster(pick, pp, (hs.x - 0.02) / (hs.y * 2.0), aa / (hs.y * 2.0), t, serial * 0.37 + slot, g2);
        half inPic = SrFill(fr + 0.02, aa);
        c = lerp(c, pic, inPic);
        glow += g2 * inPic;
    }
    bool clear = !hasArt || abs(u - uc) - W * 0.5 > 0.4;
    // a cable sagging between brackets (every 2.9, its own phase), an orb lamp on some brackets
    const float B = 2.9;
    float bx = u + serial * 0.53;
    float bf = frac(bx / B);
    float sag = 0.7 - 0.12 * (1.0 - pow(bf * 2.0 - 1.0, 2.0));
    c = lerp(c, ink, SrLine(y - sag, 0.012, aa) * (half)(clear ? 1.0 : 0.0) * (half)step(0.35, endD));
    float bu = (bf < 0.5 ? bf : bf - 1.0) * B;     // distance to the nearest bracket
    float bi = floor(bx / B + 0.5);
    if (clear && endD > 0.35)
    {
        c = lerp(c, ink, SrFill(SrBox(float2(bu, y - 0.74), float2(0.04, 0.06)), aa));
        if (PixHash2(float2(bi, serial + (sideA ? 3.0 : 7.0))) > 0.5)
            c = VsOrb(c, float2(bu, y - 0.58), 0.09, aa, sin(t * 4.0 + bi * 1.7), glow);
    }
    // moss spilling over the cornice now and then
    float moss = VsWash(float2(u * 1.1 + serial, 3.0)) - 0.66 + (y - 0.88) * 2.0;
    c = lerp(c, NlHex(70, 112, 48), SrFill(-moss, aa) * (half)step(0.45, h3));
    c = lerp(c, ink, SrLine(moss, 0.01, aa) * (half)step(0.45, h3) * 0.6h);

    // ink round the leg: foot, deck edge, ends
    c *= 1.0h + VsGrain(grainP) * 0.06h;
    c = lerp(c, ink, SrFill(y - 0.035, aa));
    if (hasLeg) c = lerp(c, ink, SrFill(endD - 0.03, aa));
    return c * shadeMul + glow;
}

// ---------------------------------------------------------------- the obstacle pillar cap: a red dome sentinel pod

half3 VsObstacle(int block, float3 d, float3 n)
{
    half3 red = NlHex(246, 50, 20);
    if (block == 0) return red * 1.6h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = red;
    c = lerp(c, red * 0.7h, VsHalftone(uv * 12.0, 0.35, aa * 12.0) * (half)step(0.0, q.x) * 0.6h);
    c = lerp(c, NlHex(255, 220, 200), SrFill(length(q - float2(-0.18, 0.18)) - 0.08, aa));     // a hard highlight
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    c = lerp(c, VsInk(), SrFill(fr - 0.04, aa));
    return c * (top ? 1.0h : bottom ? 0.4h : 0.86h);
}

#endif
