#ifndef OD_CP_COMMON_INCLUDED
#define OD_CP_COMMON_INCLUDED

// "Ocean Drive" (MainScene prop camera 3.12, design 17 of the Neon levels): a Miami beach-front at sunset - art deco
// hotels in mint and aqua with pink neon, red-cement sidewalks, palm trees everywhere, the bay, a far skyline, flamingos,
// helicopters and banner planes far off. The level slowly turns from golden hour to pink sunset to neon dusk as the runner
// goes through it (_OdDusk.x 0 -> 1, OceanDriveController).
//   OdLeg.hlsl       the legs (one promenade design per leg; side A an art deco hotel front, side B a seawall + mural)
//   OdBackdrop       the painting behind everything
//   OdProp           the palm islands below the track (the background rocks, dressed)

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

static const float OdLevel = 17.0;

float4 _OdDusk;    // x dusk 0 (golden hour) .. 1 (neon dusk), y neon flicker seed, zw unused
float4 _OdLight;   // xyz light direction (world, toward the light), w unused

half OdDuskK() { return (half)saturate(_OdDusk.x); }

// 1 where this pixel is on Ocean Drive's side of the look wipe.
half OdAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - OdLevel) < 0.5 ? amt : 0.0h;
}

// ---------------------------------------------------------------- neon
half3 OdPink() { return NlHex(255, 60, 172); }
half3 OdCyan() { return NlHex(48, 232, 255); }
half3 OdNeon(float pick) { return pick < 0.5 ? OdPink() : OdCyan(); }

// How strongly the neon burns: on through the whole level, brighter as dusk falls.
half OdNeonK() { return 0.75h + 1.35h * OdDuskK(); }

// A tube flicker: mostly steady, now and then a dying buzz (seed picks which).
half OdFlicker(float seed, float t)
{
    float h = PixHash2(float2(seed, 41.0));
    if (h < 0.8) return 1.0h;
    float f = sin(t * 23.0 + seed * 7.0) * sin(t * 3.1 + seed);
    float off = step(0.55, frac(t * 0.37 + h * 5.0)) * step(0.3, f);
    return (half)(1.0 - off * 0.85);
}

// ---------------------------------------------------------------- sign words (3x5 pixel font of NeonCommon)
// 10 words, 6 letters each (-1 = none): 0 OCEAN 1 HOTEL 2 MOTEL 3 SURF 4 BEACH 5 PALMS 6 SUNSET 7 DINER 8 CAFE 9 DISCO
static const int kOdWords[60] = {
    14, 2, 4, 0,13,-1,    7,14,19, 4,11,-1,   12,14,19, 4,11,-1,   18,20,17, 5,-1,-1,    1, 4, 0, 2, 7,-1,
    15, 0,11,12,18,-1,   18,20,13,18, 4,19,    3, 8,13, 4,17,-1,    2, 0, 5, 4,-1,-1,    3, 8,18, 2,14,-1 };

int OdWordLen(int word)
{
    int n = 0;
    [unroll] for (int i = 0; i < 6; i++) n += kOdWords[word * 6 + i] >= 0 ? 1 : 0;
    return n;
}

int OdLetter(int word, int i) { return i < 0 || i > 5 ? -1 : kOdWords[word * 6 + i]; }

// One glyph texel: px.x 0..2, px.y 0..4 from the BOTTOM.
half OdGlyph(int2 px, int ch)
{
    if (ch < 0 || px.x < 0 || px.x > 2 || px.y < 0 || px.y > 4) return 0;
    int row = 4 - px.y;   // row 0 (top) is the high bits
    int bit = row * 3 + (2 - px.x);
    return (half)((kNlFont[ch] >> bit) & 1);
}

// Neon lettering for a word: q in texel units (x from the word's left edge, y 0..5 from its bottom). Returns
// x = the tube core, y = the halo round it.
half2 OdWordNeon(float2 q, int word, float aaT)
{
    int n = OdWordLen(word);
    if (q.x < -1.0 || q.y < -1.0 || q.y > 6.0 || q.x > n * 4.0) return 0;
    int2 c = int2((int)floor(q.x), (int)floor(q.y));
    int i = c.x >= 0 ? c.x / 4 : -1;
    int cx = c.x - i * 4;
    half lit = (cx <= 2 && i >= 0 && i < n) ? OdGlyph(int2(cx, c.y), OdLetter(word, i)) : 0.0h;
    float2 f = frac(q) - 0.5;
    half core = lit * SrFill(SrBox(f, float2(0.2, 0.2)) - 0.18, aaT);
    return half2(core, lit);
}

// A neon flamingo (the motel's sign): q centred, unit = its height. Returns the tube line.
half OdFlamingoNeon(float2 q, float w, float aa)
{
    float d = SrEllipse(q - float2(0.05, 0.05), float2(0.22, 0.12));                    // body
    d = min(d, SrSeg(q, float2(-0.12, 0.1), float2(-0.14, 0.32)));                        // neck, an S
    d = min(d, SrSeg(q, float2(-0.14, 0.32), float2(-0.06, 0.42)));
    d = min(d, length(q - float2(-0.04, 0.44)) - 0.035);                                   // head
    d = min(d, SrSeg(q, float2(-0.01, 0.44), float2(0.05, 0.38)));                        // the bent beak
    d = min(d, SrSeg(q, float2(0.04, -0.06), float2(0.04, -0.46)));                       // the standing leg
    d = min(d, SrSeg(q, float2(0.09, -0.05), float2(0.17, -0.22)));                       // the folded leg
    d = min(d, SrSeg(q, float2(0.17, -0.22), float2(0.07, -0.26)));
    d = min(d, SrSeg(q, float2(0.27, 0.06), float2(0.18, 0.12)));                         // the tail
    return SrLine(d, w, aa);
}

// A palm silhouette (painting / mural): q relative to the foot, H its height; lean bends the trunk; sway rocks the crown.
// Returns coverage.
half OdPalm(float2 q, float H, float lean, float sway, float aa)
{
    float2 u = q / H;
    if (u.y < -0.02 || u.y > 1.25 || abs(u.x) > 0.75) return 0;
    float ua = aa / H;
    // the trunk: a curve, thinner toward the top, ringed
    float bend = lean * u.y * u.y;
    float tw = lerp(0.032, 0.018, saturate(u.y));
    float trunk = abs(u.x - bend) - tw;
    trunk = max(trunk, u.y - 1.0);
    trunk = max(trunk, -u.y);
    half cov = SrFill(trunk, ua);
    // the crown: fronds radiating from the top, drooping
    float2 c = u - float2(lean, 1.0);
    float r = length(c);
    float a = atan2(c.y, c.x);
    half fr = 0;
    [unroll] for (int k = 0; k < 7; k++)
    {
        float fa = -0.35 + k * 0.62 + sway * 0.12 + 0.05 * sin(k * 2.7);
        float2 dir = float2(cos(fa), sin(fa));
        float along = dot(c, dir);
        float len = 0.36 + 0.08 * sin(k * 1.9);
        float2 ctr = dir * along - float2(0.0, 1.3 * along * along);   // the frond droops toward its tip
        float off = length(c - ctr);
        float width = 0.055 * (1.0 - saturate(along / len)) * (0.6 + 0.4 * abs(sin(along * 60.0)));
        float fd = max(off - width, max(-along, along - len));
        fr = max(fr, SrFill(fd, ua));
    }
    return max(cov, fr);
}

#endif
