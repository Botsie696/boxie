#ifndef TSUKIYO_CP_COMMON_INCLUDED
#define TSUKIYO_CP_COMMON_INCLUDED

// Level 17 of MainScene prop camera 3.12 - "Tsukiyo" (moonlit night): design 9 of the Neon level system (_NlLook == 9).
// The reference: an ink-wash night valley (grey karst peaks, a full moon, pagodas with glowing windows, red maples) with
// anime villagers pointing at the runner. TsukiyoController writes the globals; all zero = nothing changes anywhere.
//   legs      TsukiyoLeg.hlsl   (NeonLeg.hlsl / NeonObstacle.hlsl hand design 9 there)
//   rocks     TsukiyoRock.hlsl  (PixelRockLitForwardPass: ink-wash charcoal karst, moss tops)
//   backdrop  TsukiyoBackdrop.shader (the painting, its moon lifted out and redrawn following the runner)
//   props     TsukiyoProp.shader (pagodas, houses, torii, lanterns, pines, maples)  +  TsukiyoCard.shader (the villagers)

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _TyMoon;      // xy moon centre (viewport 0..1), z radius (screen heights), w halo strength
float4 _TyPan;       // x backdrop pan -1..1 (camera heading), y vertical drift -1..1, z breathe -1..1, w wind gust 0..1
float4 _TyLightDir;  // xyz moonlight direction (world, toward the moon), w rim strength
TEXTURE2D(_TyKanji); SAMPLER(sampler_TyKanji);

// How much of level 17 shows on this pixel (its side of the look wipe).
half TyAt(float2 screenUV)
{
    half w = LTWipeAt(screenUV);
    half a = abs(_NlLook.x - 9.0) < 0.5 ? 1.0h : 0.0h;
    half b = abs(_NlLook.y - 9.0) < 0.5 ? 1.0h : 0.0h;
    return lerp(a, b, w);
}

// sRGB hex -> linear
half3 TyHex(float r, float g, float b) { return SrLin(half3(r, g, b) / 255.0h); }

float3 TyLight()
{
    float3 l = _TyLightDir.xyz;
    return dot(l, l) > 1e-4 ? normalize(l) : normalize(float3(-0.45, 0.75, 0.5));
}

// Atlas TyKanji.png (4 x 4, white on black, red channel), row 0 at the top:
//   0 月  1 夜  2 山  3 雲 |  4 花  5 光  6 静  7 風 |  8 夢  9 桜 10 祭 11 魂 | 12 灯 13 道 14 里 15 危
// q: 0..1 inside the cell, y up. Returns glyph coverage 0..1.
half TyKanji(int idx, float2 q, float lod)
{
    if (any(q < 0.0) || any(q > 1.0)) return 0.0h;
    float2 cell = float2(idx & 3, 3 - (idx >> 2));
    return (half)SAMPLE_TEXTURE2D_LOD(_TyKanji, sampler_TyKanji, (cell + q) * 0.25, lod).r;
}

// The same glyph painted with a brush: the stroke wobbles a little and the ink breaks up in dry streaks.
half TyBrush(int idx, float2 q, float lod, float seed)
{
    float2 w = float2(SrNoise2(q * 3.0 + seed), SrNoise2(q * 3.0 + seed + 5.1)) - 0.5;
    half k = TyKanji(idx, q + w * 0.035, lod);
    half dry = (half)smoothstep(0.2, 0.55, SrNoise2(float2(q.x * 34.0, q.y * 5.0) + seed * 3.0));
    return k * lerp(0.6h, 1.0h, dry);
}

#endif
