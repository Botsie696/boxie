#ifndef BR_CP_COMMON_INCLUDED
#define BR_CP_COMMON_INCLUDED

// "Block Rain" (3.15 / 3.16, design 22 of the Neon levels; plays right after The Mooooo - StartLevelAB): a twilight world
// built of falling blocks. The BLOCK DROP side quest's idea grown into a level: pieces drift down onto block islands and
// hill rows, a giant falling-block game is played far away on the horizon, the legs are built of fitted pieces.
// Shared globals, the palette and the tile helpers. BlockRainController writes the globals every frame while the level is
// on screen; zero = nothing of ours drawn.
//
// Palette (sRGB; NlHex makes them linear): jewel blocks (aqua, sun, grape, lime, coral, azure, tangerine, rose) against a
// twilight sky (deep indigo -> violet -> a warm peach horizon), so the bright track always reads first.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _BrLight;   // xyz light direction (world, camera relative: from the upper left behind the camera), w unused
float4 _BrWorld;   // x level progress 0..1, y the far game's line-clear flash 0..1, z seconds since its last piece locked, w unused

static const float kBrLevel = 22.0;

half3 BrSkyTop()   { return NlHex(26, 22, 78); }
half3 BrSkyMid()   { return NlHex(92, 62, 170); }
half3 BrSkyLow()   { return NlHex(255, 170, 150); }
half3 BrHaze()     { return NlHex(236, 196, 214); }
half3 BrInk()      { return NlHex(24, 20, 52); }
half3 BrWhite()    { return NlHex(250, 248, 255); }

// The eight jewel block colours.
half3 BrJewel(float i)
{
    int k = (int)fmod(fmod(i, 8.0) + 8.0, 8.0);
    if (k == 0) return NlHex(52, 220, 210);     // aqua
    if (k == 1) return NlHex(255, 196, 58);     // sun
    if (k == 2) return NlHex(158, 100, 255);    // grape
    if (k == 3) return NlHex(132, 222, 76);     // lime
    if (k == 4) return NlHex(255, 96, 118);     // coral
    if (k == 5) return NlHex(66, 146, 255);     // azure
    if (k == 6) return NlHex(255, 138, 60);     // tangerine
    return NlHex(255, 116, 206);                // rose
}

// 1 where this pixel is on Block Rain's side of the look wipe.
half BrAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - kBrLevel) < 0.5 ? amt : 0.0h;
}

float3 BrLightDir()
{
    float3 l = _BrLight.xyz;
    return dot(l, l) > 1e-4 ? normalize(l) : normalize(float3(-0.55, 0.75, -0.35));
}

// One bevelled block face. f = position inside the tile (0..1 both ways, x right, y up as seen), c = the block's colour.
// A lit bevel along the top / left, a shaded one along the bottom / right, a soft face gradient, a slanted gloss streak and
// a little inner square (the jewel). aa in tile units.
half3 BrTile(half3 c, float2 f, float aa, half gloss)
{
    float e = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
    half bevel = (half)smoothstep(0.0, 0.13 + aa, e);
    // which bevel: top / left lit, bottom / right in shade
    half litSide = (half)saturate(((1.0 - f.x) + f.y - 1.0) * 6.0 + 0.5);
    half3 bevC = lerp(c * 0.62h, (half3)min(c * 1.32h + 0.08h, 1.0h), litSide);
    half3 face = c * (half)lerp(0.9, 1.06, f.y);
    half3 o = lerp(bevC, face, bevel);
    // the jewel: a slightly raised inner square
    float ei = max(abs(f.x - 0.5), abs(f.y - 0.5));
    half inner = SrLine(ei - 0.27, 0.012, aa);
    o = lerp(o, (half3)min(c * 1.18h + 0.04h, 1.0h), inner * 0.35h);
    // slanted gloss streak across the top left
    float g = f.x + (1.0 - f.y);
    half streak = (half)(1.0 - smoothstep(0.0, 0.08 + aa, abs(g - 0.42) - 0.06)) * (half)step(e, 0.42);
    o += streak * gloss * 0.22h;
    // the dark gap round the block
    o = lerp(o, BrInk(), SrFill(e - 0.018, aa) * 0.8h);
    return o;
}
#endif
