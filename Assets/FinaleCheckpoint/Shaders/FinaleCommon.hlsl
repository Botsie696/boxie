#ifndef FINALE_CP_COMMON_INCLUDED
#define FINALE_CP_COMMON_INCLUDED

// Level 16 of MainScene prop camera 3.12 - the grand finale "Neo Edo" (design 8 of the Neon level system, _NlLook == 8).
// Four acts in one level, a quarter of its legs each (endless legs after it keep cycling):
//   act 0  IDOL   pop-idol poster: sunflower yellow, teal hair, red / black floral kimono
//   act 1  TENGU  street samurai in a tengu mask: hot orange, red mask, indigo + charcoal armour
//   act 2  ONI    ukiyo-e oni samurai: rice-paper cream, crimson, jade lamellae, gold swirls
//   act 3  CLOWN  the green-lit horror clown: glowing eyes, drifting hair, a mouth that slowly works
// Each leg picks its act from its own serial (the path ahead already shows the next act); the backdrop follows the
// runner's act through an ink-brush wipe. FinaleController writes the globals; all zero = nothing changes anywhere.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _FnAct;    // x first leg serial of the finale level, y legs per act, z act of the runner, w 1 while on screen
float4 _FnTear;   // x act before, y act after, z eased blend 0..1, w raw wipe progress 0..1
float4 _FnPan;    // x horizontal pan -1..1 (camera heading), y vertical drift -1..1, z breathe -1..1, w unused
float4 _FnGaze;   // xy where the painted eyes look (viewport), z alertness 0..1 (a sharp turn), w unused
TEXTURE2D(_FnKanji); SAMPLER(sampler_FnKanji);   // 4 x 4 kanji atlas, white on black (red channel)

// Atlas cells (row 0 at the top):  0 侍  1 鬼  2 天  3 狗 | 4 桜  5 夢  6 魂  7 刀 | 8 龍  9 風 10 危 11 終 | 12 忍 13 歌 14 愛 15 祭
// q: 0..1 inside the cell, y up. Returns glyph coverage 0..1.
half FnKanji(int idx, float2 q, float lod)
{
    if (any(q < 0.0) || any(q > 1.0)) return 0.0h;
    float2 cell = float2(idx & 3, 3 - (idx >> 2));
    return (half)SAMPLE_TEXTURE2D_LOD(_FnKanji, sampler_FnKanji, (cell + q) * 0.25, lod).r;
}

// Which act a leg (serial) belongs to: halves of the level, Tengu (1) then Oni (2), cycling after it.
// The Idol (0) and the Clown (3) were cut by the user; their code is kept, benched. Must match FinaleController.Acts.
int FnActOf(float serial)
{
    float k = floor((serial - _FnAct.x) / max(_FnAct.y, 1.0));
    return 1 + (int)fmod(max(k, 0.0), 2.0);
}

// sRGB hex -> linear (same as NlHex)
half3 FnHex(float r, float g, float b) { return SrLin(half3(r, g, b) / 255.0h); }

#endif
