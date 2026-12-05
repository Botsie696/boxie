#ifndef CY_CP_LEG_INCLUDED
#define CY_CP_LEG_INCLUDED

// "Cyber City" legs (3.12, design 13 - NeonLeg.hlsl hands L == 13 here). The block is checkpoint 2's leg shading (the
// look copies Crimson's shadow / rim / grain / softness) in an electric violet instead of red, so the faces read exactly
// as level 2's do: a bright deck, a mid right side, a deep left side. On top of it, ONE composition per leg laid out in
// leg coordinates (u along the whole leg, never per cube):
//   deck    a dark bevel along both rims with a neon tube just inside, chase lights running toward the leg's end, faint
//           panel seams on a pitch that never lines up with the cubes - the middle stays clean for the runner
//   sides   a LONG NEON SIGN along the leg: a dark board framed in a neon tube, a run of glowing kana or a word repeated
//           (NEON, RAMEN, HOTEL, CLUB ...) - one letter flickers like a dying tube; under it a row of lit windows; a neon
//           tube along the top edge so the leg's silhouette is outlined (its depth reads at a glance)
//   ends    a neon frame
//   vertical legs  ONE vertical sign over the whole column (stacked kana, a tube frame), like the reference's signs
// Neon is emissive (> 1, it blooms); it ignores cast shadows mostly. No red anywhere on a leg (red = danger).

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/CyberCheckpoint/Shaders/CyCommon.hlsl"

// The words a leg's sign may repeat: NEON, CLUB, RAMEN, HOTEL, SUSHI, DISCO, CINEMA, RADIO.
static const int kCyLegWords[8] = { 5, 4, 16, 15, 20, 9, 3, 8 };

// CORNER DEPTH (2026-12-04, the user: depth on the corners of the legs, not distracting, keep the bright legs). Stylised
// depth without real geometry: a fake bevel (the face eases off over the last few % toward each edge, like a rounded
// block), occlusion where one leg meets the next at a turn, and the neon tubes set IN from the edges so their bloom does
// not sit on the silhouette (glow on an edge flattens it). Tune here (fractions of one cube):
static const float kCyBevel     = 0.07;    // bevel width
static const half  kCyBevelDark = 0.3h;    // how much the deck / end face darkens at the very edge
static const half  kCyShoulder  = 0.3h;    // the faint highlight where the deck's bevel starts
static const float kCyTubeInset = 0.1;     // the edge tubes' distance in from the edge (was 0.075 deck / 0.085 side)
static const half  kCyChase     = 0.6h;    // chase lights on the deck tubes (was 0.9)
static const half  kCyEndShade  = 0.72h;   // the sides at a leg's ends (1 = off)

// One glyph of the leg's writing at (x along the run, y 0..1 up the band). kind 0 = kana run, else a word (pixel font).
half CyLegWriting(float x, float y, float serial, int word, bool kana, float aa)
{
    if (kana)
    {
        const float cw = 0.44;
        float gi = floor(x / cw);
        // a gap (a dot) every so often, so the run reads as words
        float run = fmod(gi + floor(NlHash1(serial) * 5.0), 7.0);
        float2 q = float2(frac(x / cw) * 1.18 - 0.09, y * 1.12 - 0.06);
        if (run > 5.5) return SrFill(length(q - 0.5) - 0.09, aa / cw);
        return CyKana(q, gi * 2.3 + serial * 7.1, 0.1, aa / cw);
    }
    // a word in the pixel font, repeated with a kana pair between
    int n = NlWordLen(word);
    const float px = 0.068;                  // one font texel (5 rows ~ 0.34)
    float wl = (n * 4.0 - 1.0) * px;
    float period = wl + 1.1;
    float xi = floor(x / period);
    float xr = x - xi * period;
    if (xr < wl)
    {
        float2 p = float2(xr / px, (y - 0.5) * 0.34 / px + 2.5);
        return NlText(int2((int)floor(p.x), (int)floor(p.y)), word);
    }
    float k = (xr - wl - 0.15) / 0.4;
    if (k < 0.0 || k >= 2.0) return 0.0h;
    float2 q = float2(frac(k) * 1.2 - 0.1, y * 1.12 - 0.06);
    return CyKana(q, floor(k) + xi * 5.0 + serial * 3.3, 0.1, aa / 0.4);
}

half3 CyLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    half glowMul = 0.75h + 0.25h * saturate(tintMax);
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
    float t = _NlBackdrop.y;

    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 legW = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
    bool hasLeg = leg.w > 0.5;
    float L = hasLeg ? max(leg.y, 1.0) : 6.0;
    float u = hasLeg ? leg.x + posOS.z : frac((dot(origin, legW) + posOS.z) / 6.0) * 6.0;
    float3 lateral = origin - legW * dot(origin, legW);
    float serial = hasLeg ? floor(leg.z + 0.5) : floor(frac(dot(round(lateral * 2.0), float3(0.173, 0.311, 0.071))) * 977.0);

    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float v = dot(posOS, upOS) + 0.5;
    float lat = dot(posOS, latOS) + 0.5;

    float h1 = NlHash1(serial * 0.37 + 1.3), h2 = NlHash1(serial * 0.53 + 4.1), h3 = NlHash1(serial * 0.71 + 8.7);
    // Tubes and writing contrast with EVERY face (lilac deck, magenta lit side, indigo shade side): cyan / ice white only.
    // Amber and lime are kept for the turn arrows, red for danger.
    half3 tube = h1 < 0.5 ? NlHex(34, 226, 255) : NlHex(226, 214, 255);
    half3 ink = h2 < 0.55 ? NlHex(150, 245, 255) : NlHex(255, 246, 255);
    half3 c = col;

    // ---------------------------------------------------------------- the deck
    if (nWS.y > 0.6)
    {
        float x = lvl && !cap ? u : posOS.x + 0.5;
        float yy = lvl && !cap ? lat : posOS.y + 0.5;
        float rim = min(yy, 1.0 - yy);
        // DEPTH AT THE CORNERS (the user, 12-04: "add depth to the corner of the legs, so it's not very distracting, I like
        // the bright legs"). The hard bright lip is gone: the deck now ROUNDS over its long edges like a bevelled block -
        // it eases darker toward the edge (the curve turning away from the light) with one soft shoulder highlight where
        // the curve starts. The face stays as bright as before; only the last few % toward the edge change.
        half bev = (half)(1.0 - smoothstep(0.0, kCyBevel, rim));
        c *= 1.0h - kCyBevelDark * bev * bev;
        c += NlHex(40, 34, 64) * (half)(kCyShoulder * SrLine(rim - kCyBevel, 0.012, aa));
        c = lerp(c, c * 0.86h, SrLine(frac(x / 2.65 + h2) - 0.5, 0.004, aa / 2.65) * (half)step(0.12, rim));   // panel seams
        // THE RUNNER'S LANE: a dark asphalt strip down the middle of the deck, where the guide line runs and the runner
        // stands - the bright line (and the runner) read against dark, while the lilac rims still say "this is the top"
        // (the user: the guide line in front was hard to see on the light deck). Proportional to the shaded deck, so cast
        // shadows still show on it.
        if (lvl && !cap)
        {
            float laneD = abs(yy - 0.5) - 0.19;
            c = lerp(c, c * 0.2h + NlHex(10, 8, 24), SrFill(laneD, aa));
            c = lerp(c, c * 1.25h, SrLine(laneD + 0.012, 0.006, aa) * 0.7h);                // a faint kerb line inside its edge
        }
        // the rim tube, set in from the edge (kCyTubeInset) so its bloom no longer sits ON the corner and flattens it
        half tl = SrLine(rim - kCyTubeInset, 0.012, aa);
        c = lerp(c, tube * 1.5h * glowMul, tl * 0.85h);
        // chase lights on the tube, running toward the leg's end (softer: moving lights on the corners caught the eye)
        float cl = frac(x / 0.9 - t * 0.9);
        half chase = SrFill(length(float2((cl - 0.5) * 0.9, rim - kCyTubeInset)) - 0.026, aa) * (half)step(cl, 0.98);
        c = lerp(c, NlHex(255, 255, 255) * 1.5h * glowMul, chase * (half)smoothstep(0.0, 0.6, x) * kCyChase);
        return c;
    }
    if (nWS.y < -0.6) return c * 0.8h;

    float3 camR = UNITY_MATRIX_V[0].xyz;
    half sideLit = (half)smoothstep(-0.3, 0.3, -dot(nWS, camR));

    // ---------------------------------------------------------------- a vertical leg: one sign over the whole column
    if (!lvl)
    {
        float a, hb;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        float edge = min(a, 1.0 - a);
        c *= (half)lerp(0.8, 1.0, smoothstep(0.0, 0.2, edge));                                  // the column rounds into its corners
        c = lerp(c, tube * 1.6h * glowMul, SrLine(edge - 0.07, 0.014, aa));                   // the frame tube
        float top = L - 0.35;
        c = lerp(c, tube * 1.6h * glowMul, SrLine(hb - top, 0.014, aa) * (half)step(0.07, edge));
        c = lerp(c, tube * 1.2h * glowMul, SrLine(hb - 0.3, 0.012, aa) * (half)step(0.07, edge));
        // stacked kana down the middle
        const float gh = 0.6;
        float gy = (top - 0.1 - hb) / gh;
        float gi = floor(gy);
        if (gy > 0.0 && hb > 0.45 && abs(a - 0.5) < 0.31)
        {
            float2 q = float2((a - 0.5) / 0.62 + 0.5, 1.0 - frac(gy));
            half g = CyKana(q * 1.15 - 0.075, gi * 3.1 + serial * 5.3, 0.1, aa / 0.62);
            half fl = (half)(gi == floor(h3 * 5.0) ? step(0.25, frac(t * 0.7 + h2) + 0.2 * sin(t * 37.0)) : 1.0);
            c = lerp(c, ink * 1.9h * glowMul, g * fl);
            c += ink * (half)(0.12 * SrFill(abs(q.x - 0.5) - 0.42, aa)) * glowMul;           // the board's glow
        }
        return c;
    }

    // ---------------------------------------------------------------- the ends: a neon frame
    if (cap)
    {
        float2 q = float2(lat, v) - 0.5;
        float fr = 0.5 - max(abs(q.x), abs(q.y));
        // the end face rounds into the deck and sides like the long edges do; its frame tube sits inside the bevel
        half bev = (half)(1.0 - smoothstep(0.0, kCyBevel * 1.2, fr));
        c *= 1.0h - kCyBevelDark * 1.1h * bev * bev;
        c = lerp(c, tube * 1.3h * glowMul, SrLine(fr - kCyTubeInset - 0.02, 0.013, aa));
        return c;
    }

    // ---------------------------------------------------------------- the sides
    bool sideA = dot(nOS, latOS) > 0.0;
    float x = sideA ? u : L - u;                        // reads left to right on both sides
    c = lerp(c, c * 0.84h, SrLine(frac(u / 1.9 + h3) - 0.5, 0.003, aa / 1.9));           // panel seams
    // DEPTH: the side darkens toward its foot, its top edge catches the light, a neon tube just under it outlines the leg
    c *= (half)lerp(0.62, 1.0, smoothstep(0.0, 0.45, v));
    // the top edge rounds UP into the deck (12-04, replaces the crisp bright lip): over the last few % the side ramps toward
    // the deck's light - strongly on the lit side, a soft rim on the shade side - so the corner reads as a curve, not a line
    half topB = (half)smoothstep(1.0 - kCyBevel, 1.0, v);
    c = lerp(c, c * lerp(1.12h, 1.35h, sideLit) + NlHex(30, 24, 50), topB * topB);
    c = lerp(c, tube * 1.6h * glowMul, SrLine(v - (1.0 - kCyTubeInset), 0.012, aa));

    // the long sign: from 0.55 in from each end of the leg (short legs: the whole length)
    float m0 = L > 2.5 ? 0.55 : 0.2;
    float sx = x - m0, sl = L - 2.0 * m0;
    float by0 = 0.36, by1 = 0.82;
    half inBoard = SrFill(max(max(-sx, sx - sl), max(by0 - v, v - by1)), aa);
    if (inBoard > 0.0h)
    {
        c = lerp(c, c * 0.62h + ink * 0.03h, inBoard);                                      // a darker board, the face colour still showing
        float fr = min(min(sx, sl - sx), min(v - by0, by1 - v));
        c = lerp(c, tube * 1.35h * glowMul, SrLine(fr - 0.03, 0.009, aa) * inBoard);      // its tube frame
        float yy = (v - by0 - 0.07) / (by1 - by0 - 0.14);
        if (yy > 0.0 && yy < 1.0 && sx > 0.12 && sx < sl - 0.12)
        {
            bool kana = h2 < 0.5;
            int word = kCyLegWords[(int)floor(h3 * 7.99)];
            half g = CyLegWriting(sx - 0.12, yy, serial, word, kana, aa);
            // one letter of the leg flickers like a dying tube
            float gi = floor((sx - 0.12) / 0.44);
            half dying = (half)(abs(gi - floor(h1 * 9.0)) < 0.5 ? step(0.3, frac(t * 0.53 + h3) + 0.3 * sin(t * 41.0)) : 1.0);
            c = lerp(c, ink * 2.0h * glowMul, g * dying);
        }
    }
    // a row of lit windows under the sign
    if (v > 0.1 && v < 0.29)
    {
        const float pw = 0.24;
        float wi = floor(u / pw);
        float2 wq = float2(frac(u / pw) - 0.5, (v - 0.195) / 0.19);
        half win = SrFill(SrBox(wq * float2(pw, 0.19), float2(pw * 0.32, 0.05)), aa);
        float wh = NlHash(float2(wi, serial));
        half3 wc = wh < 0.3 ? NlHex(255, 200, 110) : wh < 0.5 ? NlHex(120, 230, 255) : wh < 0.62 ? NlHex(255, 110, 200) : c * 0.4h;
        half on = (half)(wh < 0.62 ? 1.0 : 0.0) * (half)(0.85 + 0.15 * sin(t * 0.5 + wi));
        c = lerp(c, lerp(c * 0.55h, wc * 1.3h * glowMul, on), win);
    }
    // the leg's ends (12-04): the side eases darker over its last ~third of a cube at both ends - where it meets the next
    // leg at a turn (an inside corner: ambient occlusion) or rounds off into its end face (an outside corner) - so every
    // turn's corner reads as a solid block, and the top tube fades into the corner instead of glaring there
    float endD = min(u, L - u);
    c *= (half)lerp(kCyEndShade, 1.0h, (half)smoothstep(0.0, 0.32, endD));
    return c;
}

// ---------------------------------------------------------------- the obstacle pillar cap: a red hazard block

half3 CyObstacle(int block, float3 d, float3 n)
{
    half3 red = NlHex(255, 36, 60);
    float t = _NlBackdrop.y;
    if (block == 0) return red * 1.8h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = NlHex(30, 14, 26);
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    c = lerp(c, red * 1.7h, SrLine(fr - 0.07, 0.03, aa));
    float x = min(SrSeg(q, float2(-0.22, -0.22), float2(0.22, 0.22)), SrSeg(q, float2(-0.22, 0.22), float2(0.22, -0.22)));
    half pulse = (half)(0.8 + 0.4 * sin(t * 5.0));
    c = lerp(c, red * 2.0h * pulse, SrLine(x, 0.055, aa));
    return c * (top ? 1.0h : bottom ? 0.5h : 0.9h);
}

#endif
