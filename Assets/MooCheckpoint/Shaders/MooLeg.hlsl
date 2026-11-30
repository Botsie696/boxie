#ifndef MOO_CP_LEG_INCLUDED
#define MOO_CP_LEG_INCLUDED

// "The Mooooo" legs (3.12, design 10 - NeonLeg.hlsl hands L == 10 here). Built in checkpoint 2's spirit (big flat colour,
// shading carries the depth, the leg reads at a glance) but cartoon and multicoloured:
//   * EVERY VISIBLE FACE ITS OWN SHADE - the deck warm and light, the side turned to screen-left in the leg's colour, the
//     side turned to screen-right a cool purple shadow of it - so each leg reads as a solid 3D block on the dark sky
//   * a hard cel step toward the foot, a bounce-light lip under the deck, thick plum ink round the LEG's outline only
//     (top edge, foot, the two ends - never between cubes)
//   * ONE design over the whole leg (leg coordinates u = 0..L, never per cube), picked per leg so neighbours differ:
//       0 cow hide   Holstein / Jersey / lilac hide; big wobbly patches wrapped round the whole leg (over the deck edge and
//                    down the far side); a cow's pink muzzle on the leg's end caps
//       1 MOOOO      a sky / mint / lilac leg that says "MOOOO...!" along its length - the longer the leg, the more O's
//       2 milkshake  strawberry / chocolate / banana / blueberry with a cream milk deck; drips run down both sides
//       3 meadow     a grass deck with mown stripes; earth sides under a grass fringe, a white picket fence, daisies
// Vertical legs (the path climbing / dropping) get the same designs on one frame over the whole column.
// The obstacle pillar cap (red = danger) is a red barn block: white trim and X brace.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/MooCheckpoint/Shaders/MooCommon.hlsl"

half3 MoInk() { return NlHex(46, 24, 44); }
half3 MoCream() { return NlHex(255, 248, 230); }

// Every leg wears the cow hide, wrapped over the whole leg (user request 2026-11-29); neighbours differ by hide colour
// (Holstein / Jersey / lilac) and patch layout. The other designs below stay in the file but are not picked.
int MoDesign(float serial) { return 0; }

half3 MoBody(int design, int variant)
{
    if (design == 0) return variant == 0 ? NlHex(250, 246, 236) : variant == 1 ? NlHex(226, 166, 104) : NlHex(214, 196, 246);
    if (design == 1) return variant == 0 ? NlHex(96, 200, 244) : variant == 1 ? NlHex(116, 220, 172) : NlHex(186, 150, 240);
    if (design == 2) return variant == 0 ? NlHex(248, 140, 182) : variant == 1 ? NlHex(160, 100, 64) : variant == 2 ? NlHex(255, 214, 86) : NlHex(122, 150, 236);
    return NlHex(118, 200, 74);
}

half3 MoSpotCol(int variant) { return variant == 0 ? NlHex(36, 30, 38) : variant == 1 ? NlHex(104, 56, 30) : NlHex(98, 66, 168); }

// The three visible faces, each its own shade: 0 deck (warm, light), 1 side to screen-left (the colour), 2 side to
// screen-right (a cool purple shadow of it). `sideLit` blends 1 -> 2 smoothly while the camera swings.
half3 MoTone(half3 base, half sideLit, bool deck)
{
    if (deck) return lerp(base, NlHex(255, 246, 220), 0.18h);
    return lerp(base * half3(0.6h, 0.55h, 0.76h), base, sideLit);
}

// Cow patches in unwrapped leg space: x along the leg (units), s round the leg (0..3: near side foot -> deck -> far side
// foot). Wobbly blobs spread over the whole leg, a few cells left empty.
half MoSpots(float2 p, float seed, float aa)
{
    const float cell = 1.6;
    float i0 = floor(p.x / cell);
    float d = 1e3;
    [unroll] for (int k = -1; k <= 1; k++)
    {
        float i = i0 + k;
        [unroll] for (int j = 0; j < 2; j++)
        {
            float h1 = NlHash(float2(i, seed + j * 5.1)), h2 = NlHash(float2(i, seed + 3.3 + j * 5.1)), h3 = NlHash(float2(i, seed + 7.7 + j * 5.1));
            float2 c = float2((i + 0.15 + 0.7 * h1) * cell, j == 0 ? lerp(0.15, 1.45, h2) : lerp(1.55, 2.85, h2));
            float r = lerp(0.3, 0.6, h3);
            float2 q = p - c;
            float a = atan2(q.y, q.x);
            float rr = r * (1.0 + 0.17 * sin(a * 3.0 + h1 * 6.28) + 0.09 * sin(a * 5.0 + h2 * 6.28));
            float dd = length(q * float2(0.8, 1.0)) - rr;
            d = min(d, h3 < 0.18 ? 1e3 : dd);   // a few cells stay empty
        }
    }
    return SrFill(d, aa);
}

// "MOOO...!" along a strip: x = reading position (0..len), y = height (0..1). Bold cream letters, ink outline, drop shadow.
half3 MoWord(half3 c, half3 shadowC, float x, float y, float len, float seed, float aa)
{
    const float pitch = 0.62;
    int n = (int)max(2.0, floor((len - 0.25) / pitch));
    float start = (len - n * pitch) * 0.5;
    float fi = floor((x - start) / pitch);
    if (fi < 0.0 || fi >= n) return c;
    int i = (int)fi;
    int ch = i == 0 ? 0 : (i == n - 1 && n >= 4 ? 2 : 1);
    float2 q = float2(x - start - (fi + 0.5) * pitch, y - 0.5 - 0.035 * sin(fi * 1.9 + seed * 6.28));
    q = SrRot(q, 0.09 * sin(fi * 2.7 + seed * 3.1));
    const float stroke = 0.07;
    float g = MoGlyph(ch, q), gs = MoGlyph(ch, q - float2(0.045, -0.05));
    c = lerp(c, shadowC, SrFill(gs - stroke - 0.02, aa));
    c = lerp(c, MoInk(), SrFill(g - stroke - 0.032, aa));
    c = lerp(c, MoCream(), SrFill(g - stroke, aa));
    c = lerp(c, NlHex(255, 255, 255), SrFill(length(q - float2(-0.08, 0.16)) - 0.025, aa) * (ch == 1 ? 1.0h : 0.0h));
    return c;
}

// Milk running down from the top of a strip: y = height (0..1, 1 = top), x along it. Returns the milk coverage and,
// in `edge`, a thin outline round it.
half MoMilk(float x, float y, float top, float seed, float maxLen, float aa, out half edge)
{
    const float cell = 0.36;
    float i0 = floor(x / cell);
    float d = top - y;   // the milk band (negative inside)
    [unroll] for (int k = -1; k <= 1; k++)
    {
        float i = i0 + k;
        float h1 = NlHash(float2(i, seed)), h2 = NlHash(float2(i, seed + 9.1));
        float len = 0.05 + maxLen * h1 * h1;
        float cx = (i + 0.5 + (h2 - 0.5) * 0.4) * cell;
        float w = 0.065 + 0.03 * h2;
        float body = max(abs(x - cx) - w, (top - len) - y);
        float bulb = length(float2((x - cx) * 0.9, y - (top - len))) - w * 1.3;
        float dd = min(body, bulb);
        float hh = saturate(0.5 + 0.5 * (dd - d) / 0.05);                    // smooth union: blobby joins
        d = lerp(dd, d, hh) - 0.05 * hh * (1.0 - hh);
    }
    edge = SrLine(d, 0.014, aa);
    return SrFill(d, aa);
}

// Meadow side: earth below, a grass fringe, a white picket fence along the whole strip, daisies.
half3 MoMeadowSide(half3 tone, half sideLit, float x, float y, float seed, float aa)
{
    half3 soil = MoTone(NlHex(150, 96, 58), sideLit, false), grass = MoTone(NlHex(112, 196, 70), sideLit, false);
    float fringe = 0.6 + 0.05 * abs(frac(x / 0.17 + seed) * 2.0 - 1.0) + 0.03 * sin(x * 1.3 + seed * 9.0);
    half3 c = lerp(soil, grass, SrFill(fringe - y, aa));
    // pebbles in the earth
    float2 pc = float2(x / 0.55, y / 0.3);
    float2 pi = floor(pc);
    float ph = NlHash(pi + seed);
    float2 pq = (frac(pc) - 0.5 - (float2(NlHash(pi + 3.1), NlHash(pi + 7.3)) - 0.5) * 0.4) * float2(0.55, 0.3);
    c = lerp(c, soil * 0.7h, SrFill(SrEllipse(pq, float2(0.06, 0.035)), aa) * (ph > 0.55 ? 1.0h : 0.0h) * SrFill(y - fringe + 0.06, aa));
    // the fence: pickets every 0.45 with pointed tops, two rails
    half3 wood = MoTone(NlHex(255, 250, 238), sideLit, false);
    float fx = frac(x / 0.45 + seed) - 0.5;
    float pk = max(abs(fx * 0.45) - 0.055, max(0.12 - y, y - (0.74 - abs(fx * 0.45) * 0.9)));
    float rails = min(SrBox(float2(0.0, y - 0.3), float2(1e3, 0.028)), SrBox(float2(0.0, y - 0.56), float2(1e3, 0.028)));
    float fence = min(pk, rails);
    c = lerp(c, MoInk(), SrFill(fence - 0.022, aa));
    c = lerp(c, wood, SrFill(fence, aa));
    // daisies along the grass edge
    float di = floor(x / 1.3 + seed * 3.0);
    float dh = NlHash(float2(di, seed + 2.0));
    float2 dq = float2(x - ((di - seed * 3.0) + 0.3 + 0.4 * dh) * 1.3, y - fringe + 0.02);
    float petals = length(dq) - 0.075 * (0.75 + 0.25 * abs(cos(atan2(dq.y, dq.x) * 2.5)));
    c = lerp(c, MoInk(), SrFill(petals - 0.015, aa));
    c = lerp(c, MoCream(), SrFill(petals, aa));
    c = lerp(c, NlHex(255, 200, 40), SrFill(length(dq) - 0.03, aa));
    return c;
}

half3 MoLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float fw = length(fwidth(wp));
    float aa = max(fw * 0.75, 1e-4);

    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 legW = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
    bool hasLeg = leg.w > 0.5;
    float L = hasLeg ? max(leg.y, 1.0) : 6.0;
    float u = hasLeg ? leg.x + posOS.z : frac((dot(origin, legW) + posOS.z) / 6.0) * 6.0;
    float3 lateral = origin - legW * dot(origin, legW);
    float serial = hasLeg ? floor(leg.z + 0.5) : floor(frac(dot(round(lateral * 2.0), float3(0.173, 0.311, 0.071))) * 977.0);
    float h1 = NlHash1(serial * 1.31 + 7.0), h2 = NlHash1(serial * 2.17 + 3.0);
    int design = MoDesign(serial);
    int variant = design == 0 ? (int)fmod(serial, 3.0) : (int)floor(h1 * (design == 2 ? 4.0 : design == 3 ? 1.0 : 3.0));
    half3 base = MoBody(design, variant);

    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float v = dot(posOS, upOS) + 0.5;
    float lat = dot(posOS, latOS) + 0.5;
    float endD = hasLeg && lvl ? min(u, L - u) : 1.0;

    // screen-left / screen-right: which way this face turns as the camera sees it
    float3 camR = UNITY_MATRIX_V[0].xyz;
    half sideLit = (half)smoothstep(-0.3, 0.3, -dot(nWS, camR));
    // reading direction of words: left to right on screen
    bool flip = dot(legW, camR) < 0.0;

    // the scene light still darkens shadowed faces (cast shadows); left / right colours are equal on purpose
    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half k = saturate(PixLum(col) / lumMax);
    half shadeMul = lerp(0.68h, 1.0h, k) * tintMax;

    half3 ink = MoInk();
    half3 c;
    if (nWS.y > 0.6)
    {
        // ---- the deck
        float edge = (lvl && !cap) ? min(lat, 1.0 - lat) : 0.5 - max(abs(posOS.x), abs(posOS.y));
        edge = min(edge, endD);
        float x = lvl ? u : posOS.x + 0.5;
        float yy = lvl ? lat : posOS.y + 0.5;
        if (design == 0)
        {
            c = MoTone(base, 1.0h, true);
            c = lerp(c, MoTone(MoSpotCol(variant), 1.0h, true), MoSpots(float2(x, 1.0 + (1.0 - yy)), serial * 3.7, aa));
        }
        else if (design == 2)
        {
            c = MoTone(MoCream(), 1.0h, true);
            // a few sprinkles near the edges only (the runner's lane stays clean)
            float2 sc = float2(x / 0.42, yy / 0.25);
            float2 si = floor(sc);
            float sh = NlHash(si + serial);
            float2 sq = (frac(sc) - 0.5) * float2(0.42, 0.25);
            float sd = SrSeg(SrRot(sq, sh * 6.28), float2(-0.05, 0.0), float2(0.05, 0.0)) - 0.018;
            half3 sCol = sh < 0.33 ? NlHex(255, 120, 160) : sh < 0.66 ? NlHex(110, 190, 255) : NlHex(255, 210, 60);
            half side = (half)step(0.5, abs(yy - 0.5) * 2.0);
            c = lerp(c, sCol, SrFill(sd, aa) * (sh > 0.55 ? 1.0h : 0.0h) * side);
            // the flavour peeks out at the deck's rims
            c = lerp(c, MoTone(base, 1.0h, true), SrFill(edge - 0.09 - 0.025 * sin(x * 9.0 + serial), aa));
        }
        else if (design == 3)
        {
            c = MoTone(base, 1.0h, true);
            c *= (half)(1.0 + 0.07 * (step(0.5, frac(yy * 1.5 + 0.25)) * 2.0 - 1.0));   // mown stripes along the leg
        }
        else c = MoTone(base, 1.0h, true);
        // cartoon shine: long rounded dashes near one rim, a sparkle now and then
        float dash = frac(x / 2.3 + h2);
        float sy = yy - 0.8;
        half shine = SrFill(SrBox(float2((dash - 0.5) * 2.3, sy), float2(0.55, 0.0)) - 0.035, aa);
        c = lerp(c, NlHex(255, 255, 255), shine * 0.75h);
        // bevel and ink round the deck
        c *= (half)lerp(0.86, 1.0, smoothstep(0.0, 0.16, edge));
        c = lerp(c, ink, SrFill(edge - 0.035, aa));
        c *= tintMax;
        return c;
    }
    if (nWS.y < -0.6) return base * 0.3h * tintMax;

    if (!lvl)
    {
        // ---- a vertical leg: one design over the whole column (a = across as the camera sees it, hb = height)
        float a, hb;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        c = MoTone(base, sideLit, false);
        float faceSeed = serial * 1.7 + (sideLit > 0.5h ? 0.0 : 31.0);
        if (design == 0)
            c = lerp(c, MoTone(MoSpotCol(variant), sideLit, false), MoSpots(float2(hb, a * 1.4 + 0.2), faceSeed, aa));
        else if (design == 1)
        {
            // the word stacked down the column, M at the head
            float row = 0.62;
            float fromTop = L - hb;
            int n = (int)max(2.0, floor((L - 0.2) / row));
            float fi = floor((fromTop - 0.1) / row);
            if (fi >= 0.0 && fi < n)
            {
                int ch = fi < 0.5 ? 0 : (fi > n - 1.5 && n >= 4 ? 2 : 1);
                float2 q = float2(a - 0.5, (0.1 + (fi + 0.5) * row) - fromTop);
                float g = MoGlyph(ch, q), gs = MoGlyph(ch, q - float2(0.045, -0.05));
                c = lerp(c, MoTone(base * 0.55h, sideLit, false), SrFill(gs - 0.09, aa));
                c = lerp(c, ink, SrFill(g - 0.102, aa));
                c = lerp(c, MoTone(MoCream(), sideLit, false), SrFill(g - 0.07, aa));
            }
        }
        else if (design == 2)
        {
            half edge;
            half m = MoMilk(a * 1.0, hb, L - 0.15, faceSeed, L * 0.6, aa, edge);
            c = lerp(c, MoTone(MoCream(), sideLit, false), m);
            c = lerp(c, ink * 0.6h + c * 0.4h, edge);
        }
        else
        {
            // a vine climbing the column with leaves and daisies
            c = MoTone(NlHex(150, 96, 58), sideLit, false);
            float vx = 0.5 + 0.22 * sin(hb * 2.1 + h1 * 6.28);
            c = lerp(c, MoTone(NlHex(70, 150, 60), sideLit, false), SrLine(a - vx, 0.035, aa));
            float li = floor(hb / 0.55);
            float lh = NlHash(float2(li, serial));
            float2 lq = float2(a - vx - (fmod(li, 2.0) < 0.5 ? 0.13 : -0.13), hb - (li + 0.5) * 0.55);
            c = lerp(c, MoTone(NlHex(120, 210, 80), sideLit, false), SrFill(SrEllipse(SrRot(lq, fmod(li, 2.0) < 0.5 ? 0.6 : -0.6), float2(0.11, 0.05)), aa));
            float2 dq = float2(a - vx, hb - (li + 0.5) * 0.55);
            half daisy = SrFill(length(dq) - 0.08 * (0.75 + 0.25 * abs(cos(atan2(dq.y, dq.x) * 2.5))), aa) * (lh > 0.7 ? 1.0h : 0.0h);
            c = lerp(c, MoCream(), daisy);
            c = lerp(c, NlHex(255, 200, 40), SrFill(length(dq) - 0.03, aa) * daisy);
        }
        // depth: cel step toward the foot, rounded vertical edges, ink at the corners and both ends
        c *= (half)lerp(0.8, 1.0, smoothstep(0.0, 0.25, min(a, 1.0 - a)));
        c *= (half)lerp(0.82, 1.0, step(min(2.5, L * 0.3), hb));
        c = lerp(c, ink, SrFill(min(a, 1.0 - a) - 0.035, aa));
        c = lerp(c, ink, SrFill(min(hb, L - hb) - 0.05, aa));
        return c * shadeMul;
    }

    // ---- a side of a level leg, or an end cap
    float x = cap ? lat : (flip ? L - u : u);
    float y = v;
    bool sideA = cap ? true : dot(nOS, latOS) > 0.0;
    c = MoTone(base, sideLit, false);
    if (cap)
    {
        if (design == 0)
        {
            // a cow's muzzle on the leg's end: pink nose, two nostrils, a shine
            float2 q = float2(lat - 0.5, v - 0.36);
            float muzzle = SrEllipse(q, float2(0.36, 0.25));
            c = lerp(c, ink, SrFill(muzzle - 0.03, aa));
            c = lerp(c, MoTone(NlHex(246, 160, 170), sideLit, false), SrFill(muzzle, aa));
            float nos = min(SrEllipse(q - float2(-0.13, 0.0), float2(0.06, 0.085)), SrEllipse(q - float2(0.13, 0.0), float2(0.06, 0.085)));
            c = lerp(c, NlHex(120, 40, 60), SrFill(nos, aa));
            c = lerp(c, NlHex(255, 230, 235), SrFill(length(q - float2(-0.17, 0.13)) - 0.04, aa));
            c = lerp(c, MoTone(MoSpotCol(variant), sideLit, false), SrFill(SrEllipse(float2(lat - 0.78, v - 0.82), float2(0.26, 0.2)), aa));
        }
        else if (design == 2)
        {
            half edge;
            half m = MoMilk(lat * 1.6, v, 0.8, serial + 5.0, 0.35, aa, edge);
            c = lerp(c, MoTone(MoCream(), sideLit, false), m);
            c = lerp(c, ink * 0.6h + c * 0.4h, edge);
        }
        else if (design == 3) c = MoMeadowSide(c, sideLit, lat, v, serial * 0.13, aa);
        c = lerp(c, ink, SrFill(0.5 - max(abs(lat - 0.5), abs(v - 0.5)) - 0.04, aa));
        return c * shadeMul;
    }

    if (design == 0)
    {
        // unwrapped round the leg: the near side 0..1 up, the deck 1..2, the far side 2..3 down
        float s = sideA ? y : 2.0 + (1.0 - y);
        c = lerp(c, MoTone(MoSpotCol(variant), sideLit, false), MoSpots(float2(u, s), serial * 3.7, aa));
    }
    else if (design == 1)
        c = MoWord(c, MoTone(base * 0.55h, sideLit, false), x, y, L, h2, aa);
    else if (design == 2)
    {
        half edge;
        half m = MoMilk(u, y, 0.8, serial + (sideA ? 0.0 : 17.0), 0.55, aa, edge);
        c = lerp(c, MoTone(MoCream(), sideLit, false), m);
        c = lerp(c, ink * 0.55h + c * 0.45h, edge);
        c = lerp(c, NlHex(255, 255, 255), SrFill(SrBox(float2(frac(u / 1.7 + h1) * 1.7 - 0.85, y - 0.9), float2(0.35, 0.0)) - 0.02, aa) * 0.6h);
    }
    else
        c = MoMeadowSide(c, sideLit, u, y, serial * 0.13 + (sideA ? 0.0 : 0.5), aa);

    // depth: a hard cel step toward the foot, a shadow line under the deck with a bounce-lit lip, plum ink outline
    c *= (half)lerp(0.8, 1.0, smoothstep(0.26 - aa * 2.0, 0.26 + aa * 2.0, y));
    c = lerp(c, c * 0.55h, SrFill(abs(y - 0.9) - 0.022, aa));
    c = lerp(c, c * 1.18h + 0.03h, SrFill(abs(y - 0.94) - 0.012, aa));
    c = lerp(c, ink, SrFill(0.962 - y, aa));
    c = lerp(c, ink, SrFill(y - 0.035, aa));
    c = lerp(c, ink, SrFill(endD - 0.04, aa));
    return c * shadeMul;
}

// ---------------------------------------------------------------- the obstacle pillar cap: a red barn block (red = danger)

half3 MoObstacle(int block, float3 d, float3 n)
{
    float t = _NlBackdrop.y;
    half3 red = NlHex(232, 36, 44);
    if (block == 0) return red * 1.6h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 white = NlHex(255, 248, 236), ink = NlHex(46, 18, 24);
    half3 c = red;
    c = lerp(c, red * 0.72h, SrLine(frac(uv.x * 4.0) - 0.5, 0.02, aa) * (top ? 0.0h : 1.0h));   // barn boards
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    float xb = min(abs(q.x - q.y), abs(q.x + q.y)) * 0.7071;
    half inner = (half)step(0.1, fr);
    c = lerp(c, ink, max(SrFill(fr - 0.125, aa), SrFill(xb - 0.075, aa) * inner));
    c = lerp(c, white, max(SrFill(fr - 0.1, aa), SrFill(xb - 0.055, aa) * inner));
    c = lerp(c, ink, SrFill(fr - 0.02, aa));
    half shade = top ? 1.0h : bottom ? 0.4h : 0.84h;
    half pulse = (half)(0.5 + 0.5 * sin(t * 4.0));
    half redPart = (half)(1.0 - max(SrFill(fr - 0.1, aa), SrFill(xb - 0.055, aa) * inner));
    return c * shade + NlHex(255, 40, 50) * redPart * (half)step(0.03, fr) * (0.2h + 0.25h * pulse);
}

#endif
