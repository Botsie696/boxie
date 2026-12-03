#ifndef OD_CP_LEG_INCLUDED
#define OD_CP_LEG_INCLUDED

// "Ocean Drive" legs (3.12, design 17 - NeonLeg.hlsl hands L == 17 here). The block is checkpoint 2's leg shading (the
// look copies Crimson's shadow / rim / softness, the depth the user likes) re-hued: a sun-bleached cream promenade on top,
// mint / aqua stucco on the lit side, deep teal on the shade side - cool, light faces that stand clear of the warm pink
// and violet painting behind. Dressed ONCE over the whole leg in leg coordinates (u along the leg, never per cube):
//   deck    concrete slabs on their own spacing with terrazzo chips, a red-cement curb band along both rims (Ocean Drive's
//           sidewalks) behind a white curb lip, palm shadows swaying across, wet patches holding the sunset, a zebra
//           crossing at both ends, and a neon tube along both outer edges (the leg's outline, brighter at dusk)
//   side A  an ART DECO HOTEL FRONT: an eyebrow ledge with a neon tube under it, ribbon windows (more lit as dusk falls),
//           streamline speed lines, and on most legs a long NEON SIGN (OCEAN / HOTEL / MOTEL / SURF ... + a neon flamingo,
//           one letter buzzing)
//   side B  a SEAWALL + MURAL: coral limestone blocks below, a long sunset mural above (sun, palms, waves), lamp row on top
//   ends    an art deco sunburst panel
//   vertical legs  ONE deco tower: fins, eyebrow ledges, and a VERTICAL neon sign with its letters stacked
// No red on a leg except the curb's soft coral (red = danger is the obstacles').

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/OceanDriveCheckpoint/Shaders/OdCommon.hlsl"

// Per-leg stucco shift of the mint base (luminance kept): mint, aqua, seafoam.
half3 OdStucco(int variant)
{
    half3 m = variant == 0 ? half3(1.0h, 1.0h, 1.0h) : variant == 1 ? half3(0.82h, 1.0h, 1.22h) : half3(1.1h, 1.02h, 0.86h);
    return m / dot(m, half3(0.2126h, 0.7152h, 0.0722h));
}

// The mural on side B: x along the leg (units), y 0..1 up the mural band.
half3 OdMural(float x, float y, float serial, float t, float aa)
{
    // sky: orange at the horizon to pink to violet
    half3 c = lerp(NlHex(255, 150, 70), NlHex(250, 80, 140), (half)smoothstep(0.3, 0.65, y));
    c = lerp(c, NlHex(120, 60, 170), (half)smoothstep(0.65, 1.0, y));
    // a sun every ~7 units, striped in its lower half
    float sp = 7.0;
    float si = floor((x + serial * 2.3) / sp);
    float sx = (si + 0.5) * sp - serial * 2.3 + (PixHash2(float2(si, serial)) - 0.5) * 2.0;
    float2 sq = float2((x - sx) / 2.2, y - 0.42);
    float sun = length(sq * float2(1.0, 2.2)) - 0.3;
    half sunM = SrFill(sun, aa) * (half)(1.0 - step(sq.y, 0.0) * step(0.55, frac(sq.y * 14.0)));
    c = lerp(c, lerp(NlHex(255, 236, 120), NlHex(255, 120, 90), (half)saturate(0.5 - sq.y * 2.0)), sunM);
    // waves along the bottom: teal bands
    float wv = y - 0.3 - 0.025 * sin(x * 4.0 + serial);
    c = lerp(c, NlHex(40, 170, 190), SrFill(wv, aa));
    c = lerp(c, NlHex(30, 110, 160), SrFill(wv + 0.1 + 0.02 * sin(x * 5.3 + 1.0), aa));
    c = lerp(c, NlHex(255, 240, 230), SrLine(wv, 0.012, aa) * 0.8h);
    // palms standing on the waterline here and there
    float pw = 2.6;
    float pi = floor((x + serial * 1.1) / pw);
    float ph = PixHash2(float2(pi, serial + 5.0));
    if (ph > 0.3)
    {
        float px = (pi + 0.25 + ph * 0.5) * pw - serial * 1.1;
        half palm = OdPalm(float2((x - px) / 3.2, y - 0.24), 0.62 + 0.18 * ph, (ph - 0.6) * 0.5, sin(t * 0.8 + pi), aa / 3.2);
        c = lerp(c, NlHex(50, 24, 70), palm);
    }
    return c;
}

half3 OdLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
    float t = _NlBackdrop.y;
    half dusk = OdDuskK();
    half neonK = OdNeonK();

    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 legW = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
    bool hasLeg = leg.w > 0.5;
    float L = hasLeg ? max(leg.y, 1.0) : 6.0;
    float u = hasLeg ? leg.x + posOS.z : frac((dot(origin, legW) + posOS.z) / 6.0) * 6.0;
    float3 lateral = origin - legW * dot(origin, legW);
    float serial = hasLeg ? floor(leg.z + 0.5) : floor(frac(dot(round(lateral * 2.0), float3(0.173, 0.311, 0.071))) * 977.0);
    float h1 = NlHash1(serial * 0.71 + 3.0), h2 = NlHash1(serial * 1.37 + 9.0);
    int variant = (int)fmod(serial, 3.0);
    half3 neon = OdNeon(h2 < 0.62 ? 0.0 : 1.0);           // mostly pink, sometimes cyan
    half3 neon2 = OdNeon(h2 < 0.62 ? 1.0 : 0.0);

    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float v = dot(posOS, upOS) + 0.5;
    float lat = dot(posOS, latOS) + 0.5;
    float endD = hasLeg && lvl ? min(u, L - u) : 9.0;

    float3 camR = UNITY_MATRIX_V[0].xyz;
    half sideLit = (half)smoothstep(-0.3, 0.3, -dot(nWS, camR));
    bool flip = dot(legW, camR) < 0.0;

    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half litK = saturate(PixLum(col) / lumMax);

    half3 c = col;
    half3 e = 0;

    // =============================================================== the deck
    if (nWS.y > 0.6)
    {
        float x = lvl && !cap ? u : posOS.x + 0.5 + serial * 0.37;
        float yy = lvl && !cap ? lat : posOS.y + 0.5;
        float rim = min(yy, 1.0 - yy);
        // sun-bleached concrete slabs (their own spacing), each a touch different
        const float sl = 2.6;
        float sj = (x + serial * 0.53) / sl;
        float sf = frac(sj) * sl;
        c *= (half)(0.96 + 0.07 * PixHash2(float2(floor(sj), serial)));
        // terrazzo chips: sparse pink and teal flecks
        float2 tc = floor(float2(x, yy) * 9.0);
        float th = PixHash2(tc + serial * 3.1);
        float2 tq = frac(float2(x, yy) * 9.0) - 0.5;
        half chip = SrFill(length(tq) - 0.22, aa * 9.0);
        c = lerp(c, c * half3(1.0h, 0.72h, 0.78h), chip * (half)step(0.94, th) * 0.6h);
        c = lerp(c, c * half3(0.72h, 0.95h, 0.98h), chip * (half)step(th, 0.04) * 0.6h);
        // slab joints, only in the middle part
        c = lerp(c, c * 0.84h, SrFill(min(sf, sl - sf) - 0.012, aa) * (half)step(0.15, rim));
        // the red-cement curb band along both rims, a white curb lip inside it
        half band = SrFill(rim - 0.125, aa);
        c = lerp(c, c * half3(0.96h, 0.55h, 0.52h), band);
        c = lerp(c, c * 0.8h, band * (half)step(0.5, frac(x / 0.5 + serial)) * SrFill(rim - 0.11, aa) * 0.25h);   // its paver joints
        c = lerp(c, (half3)min(c * 1.25h + 0.08h, 1.0h), SrLine(rim - 0.138, 0.013, aa));

        // palm shadows swaying across the deck - a palm stands beside the walk every few units
        const float ps = 4.6;
        float pi = floor((x + serial * 1.7) / ps);
        float ph = PixHash2(float2(pi, serial + 4.0));
        if (ph > 0.3)
        {
            float cx = (pi + 0.3 + 0.4 * ph) * ps - serial * 1.7;
            float side = ph > 0.65 ? -0.25 : 1.25;
            float2 q = float2(x - cx, yy - side);
            float sw = sin(t * 0.9 + pi * 1.3) * 0.12;
            float r = length(q);
            float a = atan2(q.y, q.x) + sw;
            float frond = r - (0.95 + 0.45 * pow(abs(cos(a * 3.5)), 3.0)) + 0.08 * sin(r * 28.0) * smoothstep(0.4, 1.0, r);
            float trunk = SrSeg(float2(x - cx, yy), float2(0.0, side), float2(0.9, side < 0.5 ? -0.25 : 1.25)) - 0.04;
            half sh = max(SrFill(frond, aa * 2.0) * (half)step(0.25, r), SrFill(trunk, aa * 2.0));
            c = lerp(c, c * half3(0.62h, 0.56h, 0.8h), sh * 0.55h);
        }

        // wet patches near the rims holding the sunset (a slow sheen)
        float wet = SrNoise2(float2(x * 0.7 + serial, yy * 3.0)) - 0.62 + (0.2 - rim) * 0.8;
        half wetM = SrFill(-wet, aa * 4.0) * (half)step(0.03, rim);
        half3 skyRef = lerp(NlHex(255, 150, 90), NlHex(230, 70, 160), (half)saturate(dusk * 1.2 + 0.2 * sin(x * 0.4 + t * 0.2)));
        c = lerp(c, lerp(c * 0.8h, skyRef * tintMax, 0.45h), wetM * 0.7h);
        e += skyRef * wetM * (half)(0.15 * smoothstep(0.6, 1.0, sin(x * 3.0 - t * 1.5 + yy * 9.0))) * 0.6h;

        // a zebra crossing at both ends of the leg
        if (lvl && !cap && hasLeg)
        {
            half zone = SrFill(endD - 0.7, aa) * (half)step(0.05, endD);
            half bar = (half)step(0.5, frac(yy * 7.0 + 0.25)) * (half)step(0.15, rim);
            c = lerp(c, NlHex(250, 246, 240) * tintMax * (half)lerp(0.8, 1.0, litK), zone * bar * 0.85h);
        }

        // the neon outline along both outer edges, and a bright lip just inside it
        c = lerp(c, (half3)min(c * 1.3h + 0.06h, 1.0h), SrLine(rim - 0.012, 0.01, aa));
        e += neon * SrLine(rim - 0.032, 0.008, aa) * neonK * (half)OdFlicker(serial * 3.0, t);
        return c + e;
    }
    if (nWS.y < -0.6) return col * 0.55h;

    half3 base = col * OdStucco(variant);

    // =============================================================== a vertical leg: one art deco tower
    if (!lvl)
    {
        float a, hb;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        c = base * (half)lerp(0.72, 1.0, smoothstep(0.0, 2.5, hb));     // darker toward its foot
        // fins at both edges
        float fe = min(a, 1.0 - a);
        c = lerp(c, c * 1.15h, SrFill(fe - 0.1, aa));
        c = lerp(c, c * 0.7h, SrLine(fe - 0.1, 0.01, aa));
        // eyebrow ledges every 1.3, their shadow under them
        float bi = frac(hb / 1.3) * 1.3;
        c = lerp(c, c * 0.58h, SrFill(abs(bi - 1.18) - 0.06, aa));
        c = lerp(c, (half3)min(c * 1.3h + 0.05h, 1.0h), SrFill(abs(bi - 1.26) - 0.03, aa));
        bool hasSign = L > 1.6 && h1 > 0.2;
        if (hasSign)
        {
            // a vertical neon sign down the middle: the word's letters stacked, a dark board, a tube frame
            int word = (int)floor(h2 * 10.0) % 10;
            int n = OdWordLen(word);
            float cellH = 0.66;
            float fromTop = (L - 0.35) - hb;
            float li = floor(fromTop / cellH);
            float2 q = float2((a - 0.5) / 0.08 + 1.5, (frac(fromTop / cellH) * cellH - 0.08) / 0.1);
            q.y = 5.0 - q.y;
            half board = SrFill(SrBox(float2(a - 0.5, 0.0), float2(0.19, 1.0)), aa) * (half)step(0.0, fromTop) * (half)step(hb, L - 0.2);
            c = lerp(c, NlHex(30, 22, 44) * tintMax, board * 0.9h);
            half3 tube = neon;
            int ch = (li >= 0.0 && li < n) ? OdLetter(word, (int)li) : -1;
            int2 px = int2((int)floor(q.x), (int)floor(q.y));
            half lit = OdGlyph(px, ch) * board;
            float2 f = frac(q) - 0.5;
            half core = lit * SrFill(SrBox(f, float2(0.2, 0.2)) - 0.18, aa / 0.08);
            half fl = OdFlicker(serial + li * 3.7, t);
            e += tube * (core * 2.0h + lit * 0.35h) * neonK * fl;
            c = lerp(c, tube, core * 0.5h);
            e += neon2 * SrLine(abs(a - 0.5) - 0.19, 0.012, aa) * board * neonK * 0.8h;
        }
        else
        {
            // windows between the ledges
            float2 wq = float2(frac(a * 3.0) - 0.5, bi - 0.55);
            half win = SrFill(SrBox(wq, float2(0.25, 0.32)), aa * 3.0) * (half)step(0.15, fe);
            half on = (half)step(PixHash2(float2(floor(a * 3.0), floor(hb / 1.3) + serial)), 0.2 + 0.55 * dusk);
            c = lerp(c, lerp(NlHex(30, 60, 90), NlHex(255, 190, 110), on) * tintMax, win);
            e += NlHex(255, 170, 90) * win * on * 0.5h * dusk;
        }
        // a neon crown at the head
        if (L > 2.0) e += neon * SrLine(hb - (L - 0.12), 0.02, aa) * neonK;
        return c * (half)lerp(0.85, 1.0, sideLit) + e;
    }

    // =============================================================== a leg's end: an art deco sunburst
    if (cap)
    {
        float2 q = float2(lat - 0.5, v - 0.5);
        c = base;
        float2 o = q - float2(0.0, -0.45);
        float ang = atan2(o.y, o.x);
        half ray = (half)step(0.5, frac(ang * 3.0 / 3.14159));
        c = lerp(c, c * 1.18h, ray * SrFill(length(o) - 0.7, aa));
        c = lerp(c, c * 0.6h, SrLine(length(o) - 0.7, 0.02, aa));
        float fr = 0.5 - max(abs(q.x), abs(q.y));
        c = lerp(c, c * 0.6h, SrFill(fr - 0.05, aa));
        e += neon * SrLine(fr - 0.05, 0.012, aa) * neonK * 0.8h;
        return c + e;
    }

    // =============================================================== a level leg's side
    bool sideA = dot(nOS, latOS) > 0.0;
    if (h1 > 0.5) sideA = !sideA;            // which side is the hotel varies by leg
    float x = flip ? L - u : u;              // reads left to right on screen
    float y = v;
    c = base * (half)lerp(0.74, 1.0, smoothstep(0.0, 0.6, y));       // darker toward the foot

    // shared: the eyebrow ledge under the top edge (its shadow, its lit lip) and the neon tube beneath it
    c = lerp(c, c * 0.55h, SrFill(abs(y - 0.885) - 0.03, aa));
    c = lerp(c, (half3)min(c * 1.22h + 0.04h, 1.0h), SrFill(abs(y - 0.948) - 0.022, aa));
    c = lerp(c, c * 0.4h, SrLine(y - 0.975, 0.012, aa));

    if (sideA)
    {
        // ---- ART DECO HOTEL FRONT
        e += neon * SrLine(y - 0.835, 0.011, aa) * neonK * (half)OdFlicker(serial, t);
        // streamline speed lines low on the wall
        [unroll] for (int s = 0; s < 3; s++) c = lerp(c, c * 0.78h, SrLine(y - (0.16 + s * 0.055), 0.008, aa));
        // the sign plate (most legs): centred on the leg, as long as the leg allows
        float signLen = hasLeg && L >= 3.0 && h1 > 0.12 && h1 < 0.88 ? min(L - 1.2, 7.5) : 0.0;
        float sx0 = (L - signLen) * 0.5;
        float sxr = x - sx0;
        bool inSign = signLen > 0.0 && sxr > 0.0 && sxr < signLen && y > 0.34 && y < 0.76;
        if (signLen > 0.0)
        {
            float2 bq = float2(sxr - signLen * 0.5, y - 0.55);
            float bd = SrBox(bq, float2(signLen * 0.5, 0.2));
            c = lerp(c, NlHex(26, 20, 40) * tintMax, SrFill(bd, aa) * 0.92h);
            e += neon2 * SrLine(bd + 0.025, 0.01, aa) * neonK * 0.7h;     // the board's tube frame
            if (inSign)
            {
                // the word repeated with a neon flamingo between
                int word = (int)floor(h2 * 10.0) % 10;
                int n = OdWordLen(word);
                const float px = 0.07;
                float wl = (n * 4.0 - 1.0) * px;
                float period = wl + 0.62;
                float xi = floor((sxr - 0.25) / period);
                float xr = (sxr - 0.25) - xi * period;
                half fl = OdFlicker(serial * 1.3 + xi * 5.1 + floor(xr / (4.0 * px)), t);
                if (xr < wl)
                {
                    half2 wn = OdWordNeon(float2(xr / px, (y - 0.55) / px + 2.5), word, aa / px);
                    e += neon * (wn.x * 2.2h + wn.y * 0.3h) * neonK * fl;
                    c = lerp(c, neon, wn.x * 0.45h);
                }
                else
                {
                    float2 fq = float2((xr - wl - 0.31) / 0.36, (y - 0.55) / 0.36);
                    half fn = OdFlamingoNeon(fq, 0.03, aa / 0.36);
                    e += OdPink() * fn * 2.0h * neonK * fl;
                }
            }
        }
        // ribbon windows, outside the sign (on short legs: everywhere)
        if (!inSign)
        {
            float wi = floor(x / 0.62);
            float2 wq = float2(frac(x / 0.62) * 0.62 - 0.31, y - 0.56);
            float wd = SrBox(wq, float2(0.21, 0.12));
            half win = SrFill(wd, aa) * (half)step(0.3, endD);
            half on = (half)step(PixHash2(float2(wi, serial)), 0.15 + 0.6 * dusk);
            half3 glass = lerp(NlHex(40, 80, 110), NlHex(255, 160, 130), (half)saturate(0.5 - wq.y * 3.0) * (1.0h - dusk) * 0.6h);
            c = lerp(c, c * 0.62h, SrFill(wd - 0.035, aa) * (half)step(0.3, endD));    // the frame recess
            c = lerp(c, lerp(glass, NlHex(255, 196, 120), on) * tintMax * (half)lerp(0.75, 1.0, litK), win);
            e += NlHex(255, 170, 90) * win * on * dusk * 0.6h;
            // porthole windows between them now and then
            float2 pq = float2(frac(x / 0.62 + 0.5) * 0.62 - 0.31, y - 0.27);
            half port = SrFill(length(pq) - 0.055, aa) * (half)step(0.6, PixHash2(float2(wi, serial + 2.0)));
            c = lerp(c, NlHex(30, 50, 70) * tintMax, port);
        }
    }
    else
    {
        // ---- SEAWALL + MURAL
        // a row of round lamps on the top lip, glowing warm at dusk
        float lx = frac(x / 1.3) * 1.3 - 0.65;
        half lamp = SrFill(length(float2(lx, y - 0.85)) - 0.035, aa);
        c = lerp(c, NlHex(255, 230, 190) * tintMax, lamp);
        e += NlHex(255, 190, 110) * (lamp * 1.5h + (half)exp(-length(float2(lx, (y - 0.85) * 1.5)) * 22.0) * 0.5h) * (0.3h + 0.9h * dusk);
        // the mural, framed by a thin white border
        float my = (y - 0.38) / 0.4;
        if (my > 0.0 && my < 1.0)
        {
            half3 m = OdMural(x, my, serial, t, aa / 0.4) * (half)lerp(0.55, 0.92, litK) * tintMax;
            c = lerp(c, m, SrFill(-min(my, 1.0 - my) + 0.0, aa) * (half)step(0.15, endD));
        }
        c = lerp(c, NlHex(250, 245, 240) * tintMax * (half)lerp(0.6, 1.0, litK), (SrLine(y - 0.38, 0.008, aa) + SrLine(y - 0.78, 0.008, aa)) * (half)step(0.15, endD));
        // coral limestone seawall blocks below
        if (y < 0.36)
        {
            float row = floor(y / 0.12);
            float bx = frac(x / 0.75 + row * 0.5 + serial * 0.13);
            float fy = frac(y / 0.12);
            half joint = max(SrFill(min(fy, 1.0 - fy) * 0.12 - 0.008, aa), SrFill(min(bx, 1.0 - bx) * 0.75 - 0.008, aa));
            half3 stone = c * half3(1.18h, 0.98h, 0.9h) * (half)(0.92 + 0.12 * PixHash2(float2(floor(x / 0.75 + row * 0.5), row + serial)));
            c = lerp(stone, c * 0.55h, joint);
        }
    }
    // the leg's ends: a darker pilaster so every leg reads as one piece
    if (hasLeg) c = lerp(c, c * 0.7h, SrFill(endD - 0.08, aa));
    return c + e;
}

// ---------------------------------------------------------------- the obstacle pillar cap: red, with a life ring

half3 OdObstacle(int block, float3 d, float3 n)
{
    half3 red = NlHex(232, 40, 56);
    if (block == 0) return red * 1.5h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = red;
    if (!top && !bottom)
    {
        // a white life ring with red quarters
        float r = length(q);
        float ring = abs(r - 0.25) - 0.08;
        half quarter = (half)step(0.5, frac(atan2(q.y, q.x) / 1.5708 + 0.125));
        c = lerp(c, lerp(NlHex(255, 246, 240), NlHex(200, 30, 46), quarter), SrFill(ring, aa));
        c = lerp(c, NlHex(90, 14, 28), SrLine(ring, 0.01, aa));
    }
    else
    {
        c = lerp(c, NlHex(255, 240, 236), (half)step(0.5, frac(q.x * 3.0 + 0.25)) * 0.8h);
    }
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    c = lerp(c, NlHex(90, 16, 30), SrFill(fr - 0.04, aa));
    return c * (top ? 1.0h : bottom ? 0.4h : 0.85h);
}

#endif
