#ifndef NEON_CP_COMMON_INCLUDED
#define NEON_CP_COMMON_INCLUDED

// Levels 11-16 of MainScene prop camera 3.12 (premium levels after the Spice Route):
//   1 = 11 Haunted (ghosts)   2 = 12 Snow Neon   3 = 13 Neon Shore   4 = 14 Arcade 84   5 = 15 Offworld   6 = 16 Green Valley
// NeonLevelsController writes the globals every frame. Without it everything is zero = no change in any other scene.

#include "Assets/SpiceRouteCheckpoint/Shaders/SpiceCommon.hlsl"   // Sr* helpers, PixelCommon (LTWipeAt, hashes)

float4 _NlLook;      // x level on the look-A side of the wipe (0 none, 1..6), y on the look-B side, z level of the runner, w unused
float4 _NlRun;       // xyz runner position, w score (serial of the runner's leg)
float4 _NlSegA;      // xyz start of the runner's leg, w 1 when valid
float4 _NlSegB;      // xyz end of the runner's leg
float4 _NlBackdrop;  // x yaw offset (screen widths), y time, zw camera travel
float4 _NlEye;       // xy the runner in viewport space (the Grimoire sorcerer looks at it)

// Level on this pixel's side of the look wipe and how much of it shows.
half NlAt(float2 screenUV, out float level)
{
    half w = LTWipeAt(screenUV);
    float a = _NlLook.x, b = _NlLook.y;
    level = w > 0.5h ? b : a;
    return (half)lerp(a > 0.5 ? 1.0 : 0.0, b > 0.5 ? 1.0 : 0.0, w);
}

float NlHash(float2 p) { return PixHash2(p); }
float NlHash1(float x) { return PixHash2(float2(x, x * 0.618 + 3.1)); }

// ---------------------------------------------------------------- 3x5 pixel font (A..Z), words for signs
static const int kNlFont[26] = { 11245, 27566, 14627, 27502, 31143, 31140, 14699, 23533, 29847, 4714, 23469, 18727, 24557,
                                  27501, 11114, 27556, 11123, 27565, 14478, 29842, 23407, 23402, 23549, 23213, 23186, 29351 };
// 21 words, 6 letters each (-1 = none). 0 ARCADE 1 VIDEO 2 VHS 3 CINEMA 4 CLUB 5 NEON 6 GAMES 7 PIZZA 8 RADIO 9 DISCO
// 10 ORBIT 11 COLONY 12 SPACE 13 LUNA 14 ROCKET 15 HOTEL 16 RAMEN 17 SHOP 18 OPEN 19 CAFE 20 SUSHI
static const int kNlWords[126] = {
     0,17, 2, 0, 3, 4,   21, 8, 3, 4,14,-1,   21, 7,18,-1,-1,-1,    2, 8,13, 4,12, 0,    2,11,20, 1,-1,-1,
    13, 4,14,13,-1,-1,    6, 0,12, 4,18,-1,   15, 8,25,25, 0,-1,   17, 0, 3, 8,14,-1,    3, 8,18, 2,14,-1,
    14,17, 1, 8,19,-1,    2,14,11,14,13,24,   18,15, 0, 2, 4,-1,   11,20,13, 0,-1,-1,   17,14, 2,10, 4,19,
     7,14,19, 4,11,-1,   17, 0,12, 4,13,-1,   18, 7,14,15,-1,-1,   14,15, 4,13,-1,-1,    2, 0, 5, 4,-1,-1,
    18,20,18, 7, 8,-1 };

int NlWordLen(int word)
{
    int n = 0;
    [unroll] for (int i = 0; i < 6; i++) n += kNlWords[word * 6 + i] >= 0 ? 1 : 0;
    return n;
}

// px: texel inside the word (x from its left edge, y from its bottom), 4 texels per letter (3 + gap), 5 rows.
half NlText(int2 px, int word)
{
    int n = NlWordLen(word);
    if (px.x < 0 || px.y < 0 || px.y > 4 || px.x >= n * 4 - 1) return 0;
    int i = px.x / 4, cx = px.x - i * 4;
    if (cx > 2) return 0;
    int ch = kNlWords[word * 6 + i];
    if (ch < 0) return 0;
    int bit = px.y * 3 + (2 - cx);   // row 0 (top) is the high bits
    return (half)((kNlFont[ch] >> bit) & 1);
}

// ---------------------------------------------------------------- a pseudo hanzi: strokes in a unit cell (q in 0..1)
half NlHanzi(float2 q, float seed, float w, float aa)
{
    float h1 = NlHash1(seed), h2 = NlHash1(seed + 7.3), h3 = NlHash1(seed + 13.9), h4 = NlHash1(seed + 21.7);
    float d = 1e3;
    // horizontals
    if (h1 > 0.3) d = min(d, SrSeg(q, float2(0.18, 0.82), float2(0.82, 0.82)));
    d = min(d, SrSeg(q, float2(0.12 + h2 * 0.1, 0.52), float2(0.88 - h3 * 0.1, 0.52)));
    if (h3 > 0.5) d = min(d, SrSeg(q, float2(0.2, 0.18), float2(0.8, 0.18)));
    // verticals
    d = min(d, SrSeg(q, float2(0.5 + (h4 - 0.5) * 0.2, 0.92), float2(0.5 + (h4 - 0.5) * 0.2, 0.08 + h1 * 0.3)));
    if (h2 > 0.55) d = min(d, SrSeg(q, float2(0.25, 0.7), float2(0.25, 0.3)));
    // a box radical
    if (h4 > 0.6) d = min(d, abs(SrBox(q - float2(0.7, 0.3), float2(0.14, 0.12))));
    // sweeping diagonals
    if (h1 < 0.6) d = min(d, SrSeg(q, float2(0.48, 0.48), float2(0.14, 0.1)));
    if (h3 < 0.45) d = min(d, SrSeg(q, float2(0.52, 0.45), float2(0.88, 0.08)));
    if (h2 < 0.3) d = min(d, SrSeg(q, float2(0.3, 0.95), float2(0.42, 0.86)));
    return SrLine(d, w, aa);
}

// sRGB hex -> linear
half3 NlHex(float r, float g, float b) { return SrLin(half3(r, g, b) / 255.0h); }

#endif
