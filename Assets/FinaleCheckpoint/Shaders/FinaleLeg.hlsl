#ifndef FINALE_CP_LEG_INCLUDED
#define FINALE_CP_LEG_INCLUDED

// Level 16 "Neo Edo" legs (NeonLeg.hlsl hands design 8 here), built like checkpoint 2: every leg one solid colour from its
// act's palette (neighbours differ), shaded like a block - light top with a bevel and white lip, sides darkening to the
// foot under a shadow line - and ONE mark per side: a brush kanji + hanko seal (acts 0-2: Idol, Tengu, Oni) or a creepy
// mark (act 3: claw slashes, dripping ooze, stitches, a watching eye). The pattern helpers below are also used by Tsukiyo.

#include "Assets/FinaleCheckpoint/Shaders/FinaleCommon.hlsl"

// ---------------------------------------------------------------- pattern distances (pattern units)

// Seigaiha: fans of radius R=0.5 in rows R/2 apart, every row offset by R, lower rows in front. Ring-line coverage.
half FnSeigaiha(float2 p, float rings, float w, float aa)
{
    const float R = 0.5;
    float base = floor(p.y / (R * 0.5));
    float rr = -1.0;
    [unroll] for (int k = -2; k <= 0; k++)
    {
        float row = base + k;
        float off = fmod(abs(row), 2.0) * R;
        float cy = row * R * 0.5;
        float cx0 = floor((p.x - off) / (2.0 * R) + 0.5) * 2.0 * R + off;
        [unroll] for (int dx = -1; dx <= 1; dx++)
        {
            float2 c = float2(cx0 + dx * 2.0 * R, cy);
            float d = length(p - c);
            if (rr < 0.0 && d < R && p.y >= cy) rr = d;
        }
    }
    if (rr < 0.0) return 0.0h;
    float s = rr / R * rings;
    float dl = abs(frac(s + 0.5) - 0.5) * R / rings;
    return max(SrLine(dl, w, aa), SrFill(rr - R * 0.14, aa));
}

// Shippo: circles of radius 0.5 on the lattice and on the cell centres (overlapping lenses). Distance to the nearest line.
float FnShippo(float2 p)
{
    float2 f = floor(p);
    float d = abs(length(p - (f + 0.5)) - 0.5);
    d = min(d, abs(length(p - f) - 0.5));
    d = min(d, abs(length(p - f - float2(1, 0)) - 0.5));
    d = min(d, abs(length(p - f - float2(0, 1)) - 0.5));
    d = min(d, abs(length(p - f - float2(1, 1)) - 0.5));
    return d;
}

// Kikko: hexagon cells (flat-to-flat 1). Returns distance to the cell edge; g = offset from the cell centre.
float FnKikko(float2 p, out float2 g)
{
    const float2 r = float2(1.0, 1.7320508);
    const float2 h = r * 0.5;
    float2 a = p - r * floor(p / r) - h;
    float2 b = (p - h) - r * floor((p - h) / r) - h;
    g = dot(a, a) < dot(b, b) ? a : b;
    float2 ag = abs(g);
    return 0.5 - max(dot(ag, float2(0.5, 0.8660254)), ag.x);
}

// Hitomezashi sashiko: dashed running stitches on a grid; each row / column starts on a random beat. Distance (grid units).
float FnHitomezashi(float2 q, float seed)
{
    float d = 1e3;
    float jy = round(q.y), ix = round(q.x);
    float ph = step(0.5, NlHash(float2(jy, seed)));
    float pv = step(0.5, NlHash(float2(ix, seed + 7.7)));
    float fx = frac(q.x), fy = frac(q.y);
    bool onH = fmod(floor(q.x) + ph, 2.0) < 0.5 && fx > 0.12 && fx < 0.88;
    bool onV = fmod(floor(q.y) + pv, 2.0) < 0.5 && fy > 0.12 && fy < 0.88;
    if (onH) d = min(d, abs(q.y - jy));
    if (onV) d = min(d, abs(q.x - ix));
    return d;
}

// Uzumaki: an Archimedean spiral line around the origin out to radius R. Distance to the line.
float FnSpiral(float2 q, float R, float pitch, float rot)
{
    float r = length(q);
    float a = atan2(q.y, q.x) + rot;
    float s = r / pitch - a / 6.2831853;
    float d = abs(frac(s + 0.5) - 0.5) * pitch;
    return r > R ? max(d, r - R) : d;
}

// Sakura blossom: five notched petals of radius R. Signed distance (negative inside).
float FnSakura(float2 p, float R, float rot)
{
    float a = atan2(p.y, p.x) + rot;
    const float seg = 6.2831853 / 5.0;
    float la = (frac(a / seg + 0.5) - 0.5) * seg;
    float edge = R * (0.58 + 0.42 * cos(la * 2.1)) - R * 0.2 * exp(-la * la * 140.0);
    return length(p) - edge;
}

// ---------------------------------------------------------------- the leg (checkpoint 2's build: solid colour, shading = depth)

// Each act's four leg colours (sRGB) - picked per leg so neighbours differ - and the colour of its writing.
half3 FnLegBase(int act, int pick)
{
    if (act == 0) return pick == 0 ? FnHex(214, 32, 62) : pick == 1 ? FnHex(22, 150, 152) : pick == 2 ? FnHex(84, 44, 128) : FnHex(40, 30, 44);
    if (act == 1) return pick == 0 ? FnHex(44, 60, 146) : pick == 1 ? FnHex(52, 46, 60) : pick == 2 ? FnHex(156, 26, 44) : FnHex(18, 112, 122);
    if (act == 2) return pick == 0 ? FnHex(204, 30, 48) : pick == 1 ? FnHex(30, 140, 112) : pick == 2 ? FnHex(34, 46, 100) : FnHex(34, 26, 32);
    return pick == 0 ? FnHex(140, 18, 40) : pick == 1 ? FnHex(78, 30, 96) : pick == 2 ? FnHex(22, 38, 40) : FnHex(214, 204, 172);
}

half3 FnLegInk(int act, int pick)
{
    if (act == 3) return pick == 3 ? FnHex(120, 14, 30) : FnHex(214, 236, 120);
    return pick == 1 && act == 0 ? FnHex(255, 214, 90) : FnHex(252, 246, 236);
}

int FnLegKanji(int act, float h)
{
    int k = (int)floor(h * 4.0);
    if (act == 0) return k == 0 ? 13 : k == 1 ? 5 : k == 2 ? 14 : 4;     // 歌 夢 愛 桜
    if (act == 1) return k == 0 ? 2 : k == 1 ? 3 : k == 2 ? 0 : 9;       // 天 狗 侍 風
    if (act == 2) return k == 0 ? 1 : k == 1 ? 8 : k == 2 ? 6 : 7;       // 鬼 龍 魂 刀
    return k == 0 ? 1 : k == 1 ? 6 : k == 2 ? 11 : 10;                    // 鬼 魂 終 危
}

// Act 3's marks on a leg side (x along, y up, one per side): claw slashes, ooze dripping from the eave, stitches, an eye.
half3 FnScary(int kind, float x, float y, float mid, float L, float t, float h, float aa, half3 c, inout half3 e)
{
    half3 blood = FnHex(120, 6, 20), gash = FnHex(30, 4, 10), sick = FnHex(214, 236, 120);
    if (kind == 0)
    {
        // three claw slashes torn across the middle
        [unroll] for (int i = 0; i < 3; i++)
        {
            float2 a0 = float2(mid - 0.55 + i * 0.32, 0.82), a1 = float2(mid - 0.1 + i * 0.32, 0.2);
            float d = SrSeg(float2(x, y), a0, a1);
            float along = saturate(dot(float2(x, y) - a0, a1 - a0) / dot(a1 - a0, a1 - a0));
            float wdt = 0.05 * sin(along * 3.14159);
            c = lerp(c, blood, SrFill(d - wdt - 0.018, aa));
            c = lerp(c, gash, SrFill(d - wdt * 0.55, aa));
        }
    }
    else if (kind == 1)
    {
        // ooze dripping from under the top edge, the drops creeping down
        float di = floor(x / 0.23);
        float dh = NlHash(float2(di, h * 31.0));
        float len = 0.15 + dh * 0.45 + 0.04 * sin(t * 0.8 + dh * 9.0);
        float cx = (di + 0.5) * 0.23 + (dh - 0.5) * 0.08;
        float body = max(abs(x - cx) - 0.03 * (1.0 - smoothstep(0.86 - len, 0.86, y) * 0.4), max(y - 0.88, (0.86 - len) - y));
        float bulb = length(float2(x - cx, y - (0.86 - len))) - 0.05;
        half m = SrFill(min(body, bulb), aa);
        c = lerp(c, sick * 0.75h, m);
        e += sick * m * 0.18h;
        c = lerp(c, sick, SrFill(abs(y - 0.88) - 0.03, aa));
    }
    else if (kind == 2)
    {
        // a stitched wound along the leg
        float wy = 0.5 + 0.08 * sin(x * 3.1 + h * 6.28);
        c = lerp(c, blood, SrFill(abs(y - wy) - 0.03, aa));
        c = lerp(c, gash, SrFill(abs(y - wy) - 0.012, aa));
        float sx = frac(x / 0.14) - 0.5;
        float st = min(SrSeg(float2(sx * 0.14, y - wy), float2(-0.04, -0.09), float2(0.04, 0.09)), SrSeg(float2(sx * 0.14, y - wy), float2(0.04, -0.09), float2(-0.04, 0.09)));
        c = lerp(c, FnHex(30, 24, 20), SrLine(st, 0.01, aa));
    }
    else
    {
        // one glowing eye, watching, blinking now and then
        float2 q = float2(x - mid, y - 0.52);
        float blink = smoothstep(0.0, 0.08, abs(frac(t * 0.13 + h) - 0.5) - 0.42);
        float lid = abs(q.y) - 0.15 * (1.0 - pow(saturate(abs(q.x) / 0.34), 2.0)) * (0.15 + 0.85 * blink);
        half eye = SrFill(max(lid, abs(q.x) - 0.34), aa);
        c = lerp(c, gash, SrFill(max(lid - 0.03, abs(q.x) - 0.38), aa));
        c = lerp(c, sick, eye);
        float2 pq = q - float2(0.06 * sin(t * 0.5 + h * 6.0), 0.0);
        c = lerp(c, FnHex(16, 10, 12), SrFill(SrEllipse(pq, float2(0.035, 0.11)), aa) * eye);
        e += sick * eye * 0.35h;
    }
    return c;
}

// The across / height frame of a VERTICAL leg's side face: a = 0..1 left to right as the camera sees the face (so writing is
// never mirrored), hb = height above the leg's foot (0..L) - one coordinate system over the whole leg, never per cube.
void FnColumnFrame(float3 posOS, float3 nWS, float3 legW, float u, float L, out float a, out float hb)
{
    float3 rightWS = cross(normalize(float3(nWS.x, 0.0, nWS.z) + 1e-5), float3(0, 1, 0));
    float3 rightOS = normalize(mul((float3x3)unity_WorldToObject, rightWS));
    a = dot(posOS, rightOS) + 0.5;
    hb = legW.y < 0.0 ? L - u : u;
}

// A vertical leg's side: the whole column is ONE nobori banner. Dyed deep at the foot to light at the head, a contrasting
// stripe with gold piping down its length, a crest at the head, the act's word in brush kanji down the middle and its seal;
// the clown act pours ooze from the head instead, with one eye watching from the middle. Rounded into its vertical edges.
half3 FnColumn(int act, int pick, half3 base, half3 inkC, float a, float hb, float L, float h1, float h2, float t, float aa, float fw, inout half3 e)
{
    half3 ink = FnHex(14, 10, 14), white = FnHex(255, 250, 244), gold = FnHex(240, 196, 92);
    float s = saturate(hb / L);
    half3 c = lerp(base * 0.5h, lerp(base, white, 0.2h), (half)smoothstep(0.0, 1.0, s));
    c *= (half)(1.0 + 0.07 * sin(hb * 0.32 - t * 0.5 + h1 * 6.28));              // a slow sheen sliding down the banner
    float lod = log2(max(fw * 256.0 / 0.66, 1.0));
    if (act < 3)
    {
        // the stripe down the left of the banner, gold piping beside it
        half3 band = FnLegBase(act, (pick + 2) & 3);
        band = lerp(band * 0.55h, lerp(band, white, 0.15h), (half)smoothstep(0.0, 1.0, s));
        c = lerp(c, band, SrFill(abs(a - 0.15) - 0.075, aa));
        c = lerp(c, gold, SrLine(a - 0.25, 0.012, aa));
        // a crest at the head: a ring with a blossom
        if (L > 3.0)
        {
            float2 cq = float2(a - 0.6, hb - (L - 1.05));
            c = lerp(c, inkC, SrLine(length(cq) - 0.27, 0.028, aa));
            c = lerp(c, inkC, SrFill(FnSakura(cq, 0.19, h2 * 6.28), aa) * 0.9h);
        }
        // the word: up to three glyphs down the middle (two words on a long leg), a seal under it
        float top = L > 3.0 ? L - 1.75 : L - 0.6;
        int nG = (int)clamp(floor((top - 0.4) / 0.8), 1.0, 3.0);
        int words = L > 14.0 ? 2 : 1;
        for (int w = 0; w < 2; w++)
        {
            if (w >= words) break;
            float head = w == 0 ? top : L * 0.42;
            for (int g = 0; g < 3; g++)
            {
                if (g >= nG) break;
                float gy = head - g * 0.8;
                int kj = FnLegKanji(act, frac(h1 + g * 0.29 + w * 0.47));
                c = lerp(c, inkC, FnKanji(kj, float2(a - 0.61, hb - gy) / 0.68 + 0.5, lod) * 0.95h);
            }
            float2 sq = float2(a - 0.61, hb - (head - nG * 0.8 + 0.1));
            c = lerp(c, act == 2 && pick == 0 ? gold : FnHex(214, 34, 40), SrFill(SrBox(sq, float2(0.08, 0.08)), aa) * (L > 2.5 ? 1.0h : 0.0h));
        }
    }
    else
    {
        // ooze poured over the head of the column, three runs of different length creeping down the whole leg
        half3 sick = FnHex(214, 236, 120), gash = FnHex(30, 4, 10);
        for (int i = 0; i < 3; i++)
        {
            float hi = NlHash1(h1 * 17.0 + i * 3.7);
            float cx = 0.2 + 0.3 * i + (hi - 0.5) * 0.1;
            float len = L * (0.25 + 0.6 * hi) + 0.4 * sin(t * 0.45 + hi * 9.0);
            float wd = 0.045 + 0.03 * hi;
            float body = max(abs(a - cx) - wd * (0.75 + 0.25 * smoothstep(L - len, L, hb)), (L - len) - hb);
            float bulb = length(float2(a - cx, hb - (L - len))) - wd * 1.5;
            half m = SrFill(min(body, bulb), aa);
            c = lerp(c, sick * 0.72h, m);
            e += sick * m * 0.16h;
        }
        c = lerp(c, sick, SrFill((L - hb) - 0.32, aa));
        // claw slashes low on the column
        if (L > 4.0)
        {
            float y0 = L * 0.22;
            for (int j = 0; j < 3; j++)
            {
                float2 a0 = float2(0.2 + j * 0.25, y0 + 0.9), a1 = float2(0.35 + j * 0.25, y0 - 0.4);
                float d = SrSeg(float2(a, hb), a0, a1);
                float along = saturate(dot(float2(a, hb) - a0, a1 - a0) / dot(a1 - a0, a1 - a0));
                float wdt = 0.05 * sin(along * 3.14159);
                c = lerp(c, FnHex(120, 6, 20), SrFill(d - wdt - 0.018, aa));
                c = lerp(c, gash, SrFill(d - wdt * 0.55, aa));
            }
        }
        // one eye, halfway down, watching and blinking
        c = FnScary(3, a, hb - L * 0.55 + 0.52, 0.5, 1.0, t, h2, aa, c, e);
    }
    // depth: rounded into the vertical edges, a lit lip down the left edge, ink round the edges and both ends of the leg,
    // a lacquer cap at the head, shade gathering at the foot
    float ed = min(a, 1.0 - a);
    c *= (half)lerp(0.7, 1.05, smoothstep(0.0, 0.3, ed));
    c = lerp(c, lerp(c, white, 0.55h), SrFill(abs(a - 0.065) - 0.016, aa) * 0.8h);
    c = lerp(c, ink, SrFill(a - 0.03, aa));
    c = lerp(c, ink, SrFill(0.97 - a, aa));
    c = lerp(c, FnHex(28, 20, 24), SrFill((L - hb) - 0.22, aa));
    c = lerp(c, gold, SrLine((L - hb) - 0.24, 0.015, aa));
    c *= (half)lerp(0.55, 1.0, smoothstep(0.0, min(3.0, L * 0.4), hb));
    c = lerp(c, ink, SrFill(hb - 0.04, aa));
    return c;
}

// One leg = one solid colour, lit like a block: a lighter top with a bevel and a white lip, sides that darken toward the
// foot with a shadow line under the top edge, ink-dark ends. Then ONE mark per side: a brush kanji with a hanko seal
// (acts 0-2) or a creepy mark (act 3). Shading carries the depth; the leg reads at a glance (checkpoint 2's legs).
half3 FnLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float fw = length(fwidth(wp));
    float aa = max(fw * 0.75, 1e-4);
    float t = _NlBackdrop.y;

    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 legW = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
    bool hasLeg = leg.w > 0.5;
    float L = hasLeg ? max(leg.y, 1.0) : 6.0;
    float u = hasLeg ? leg.x + posOS.z : frac((dot(origin, legW) + posOS.z) / 6.0) * 6.0;
    float3 lateral = origin - legW * dot(origin, legW);
    float serial = hasLeg ? floor(leg.z + 0.5) : floor(frac(dot(round(lateral * 2.0), float3(0.173, 0.311, 0.071))) * 977.0);
    int act = hasLeg ? FnActOf(serial) : (int)_FnAct.z;
    float h1 = NlHash1(serial * 1.31 + 7.0), h2 = NlHash1(serial * 2.17 + 3.0), h3 = NlHash1(serial * 0.73 + 11.0);
    int pick = (int)fmod(serial * 3.0 + floor(serial / 7.0), 4.0);
    half3 base = FnLegBase(act, pick);
    half3 inkC = FnLegInk(act, pick);

    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float v = dot(posOS, upOS) + 0.5;
    float lat = dot(posOS, latOS) + 0.5;
    float endD = hasLeg && lvl ? min(u, L - u) : 1.0;

    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half k = saturate(PixLum(col) / lumMax);
    half shadeMul = lerp(0.62h, 1.0h, k) * tintMax;

    half3 ink = FnHex(14, 10, 14);
    half3 c, e = 0;
    if (nWS.y > 0.6)
    {
        // top: the colour lifted toward white, a soft bevel darkening to the rims, a white lip, an ink edge
        float edge = (lvl && !cap) ? min(lat, 1.0 - lat) : 0.5 - max(abs(posOS.x), abs(posOS.y));
        edge = min(edge, endD);
        half3 topC = lerp(base, FnHex(255, 250, 244), 0.3h);
        c = topC * (half)lerp(0.78, 1.08, smoothstep(0.0, 0.42, edge));
        c *= (half)(1.0 + 0.05 * sin(u * 0.9 + h1 * 6.28));                       // a slow lacquer sheen along the leg
        c = lerp(c, FnHex(255, 252, 246), SrFill(edge - 0.07, aa) * 0.85h);
        c = lerp(c, ink, SrFill(edge - 0.03, aa));
        c *= tintMax;
    }
    else if (nWS.y < -0.6)
    {
        c = base * 0.3h * tintMax;
    }
    else if (!lvl)
    {
        // a vertical leg (the path climbing / dropping): one banner over the whole column, never per cube
        float a, hb;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        c = FnColumn(act, pick, base, inkC, a, hb, L, h1, h2, t, aa, fw, e);
        c *= shadeMul;
        e *= lerp(0.8h, 1.0h, k) * tintMax;
    }
    else
    {
        float x = cap ? lat : u;
        float y = v;
        bool sideA = cap ? true : dot(nOS, latOS) > 0.0;
        float LL = !cap ? L : 1.0;
        float mid = LL * (sideA ? 0.5 : 0.5 + 0.18 * (h3 - 0.5));
        // the block's own shading: light under the top, deep toward the foot
        c = base * (half)lerp(0.55, 1.12, smoothstep(0.0, 0.9, y));
        float lod = log2(max(fw * 256.0 / 0.62, 1.0));
        if (act < 3)
        {
            // one brush kanji (a different one per side) and its seal; long legs repeat it every ~4 cubes
            float n = max(1.0, round(LL / 4.0));
            float stp = LL / n;
            float gx = (floor(x / stp) + 0.5) * stp + (sideA ? 0.0 : 0.35);
            float2 q = float2(-(x - gx), y - 0.5) / 0.62 + 0.5;
            int kj = FnLegKanji(act, sideA ? h1 : h2);
            half g = FnKanji(kj, q, lod);
            c = lerp(c, inkC, g * 0.95h);
            float2 sq = float2(x - gx - 0.42, y - 0.3);
            half seal = SrFill(SrBox(sq, float2(0.07, 0.07)), aa);
            c = lerp(c, act == 2 && pick == 0 ? FnHex(250, 210, 90) : FnHex(214, 34, 40), seal * (LL > 1.5 ? 1.0h : 0.0h));
        }
        else
        {
            int kind = (int)floor((sideA ? h1 : h2) * 4.0);
            c = FnScary(kind, x, y, mid, LL, t, sideA ? h1 : h2, aa, c, e);
        }
        // depth: a shadow line under the top edge, a bright lip above it, ink at the foot and the ends
        c = lerp(c, c * 0.45h, SrFill(abs(y - 0.885) - 0.025, aa));
        c = lerp(c, lerp(base, FnHex(255, 250, 244), 0.55h), SrFill(abs(y - 0.94) - 0.014, aa));
        c = lerp(c, ink, SrFill(0.962 - y, aa));
        c = lerp(c, ink, SrFill(y - 0.035, aa));
        if (lvl && !cap) c = lerp(c, ink, SrFill(endD - 0.035, aa));
        c *= shadeMul;
        e *= lerp(0.8h, 1.0h, k) * tintMax;
    }
    return c + e;
}

// ---------------------------------------------------------------- the obstacle pillar cap (red = danger)

half3 FnObstacle(int block, float3 d, float3 n)
{
    float t = _NlBackdrop.y;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = FnHex(230, 28, 42);
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    c = lerp(c, FnHex(16, 10, 12), SrFill(fr - 0.08, aa));
    c = lerp(c, FnHex(244, 196, 80), SrLine(fr - 0.1, 0.018, aa));
    float lod = log2(max(aa * 256.0 / 0.64, 1.0));
    half kj = FnKanji(top ? 1 : 10, q / 0.64 + 0.5, lod);
    c = lerp(c, FnHex(255, 246, 236), kj);
    half shade = top ? 1.0h : bottom ? 0.4h : 0.82h;
    half pulse = (half)(0.5 + 0.5 * sin(t * 4.0));
    return c * shade + FnHex(255, 30, 40) * (half)step(0.08, fr) * (1.0h - kj) * (0.25h + 0.25h * pulse);
}

#endif
