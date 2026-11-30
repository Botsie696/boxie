#ifndef TSUKIYO_CP_ROCK_INCLUDED
#define TSUKIYO_CP_ROCK_INCLUDED

// Level 17 "Tsukiyo": the background generator's cliffs (PixelRockLit) painted as the reference's ink-wash karst -
// charcoal and slate in three flat sumi values from the moonlight, long vertical dry-brush strokes, pale moonlit rims on
// the faces toward the moon, dark moss on the flat tops (the props stand there). The chasm fog below still applies, so
// the pass then sinks the rock into the backdrop painting itself with depth (TyBackdrop, no chasm fog).

#include "Assets/TsukiyoCheckpoint/Shaders/TsukiyoPaint.hlsl"

half3 TyRockColor(float3 wp, float3 n, float2 suv)
{
    float3 L = TyLight();
    float big = SrNoise2(wp.xz * 0.045 + wp.y * 0.02);
    float ndl = dot(n, L) + (big - 0.5) * 0.45;
    float2 nh = n.xz;
    float2 tg = dot(nh, nh) > 1e-4 ? normalize(float2(-nh.y, nh.x)) : float2(1, 0);
    float a = dot(wp.xz, tg) * 0.9;
    float y = wp.y * 0.9;
    // long vertical brush strokes and dry-brush breaks
    half stroke = (half)SrNoise2(float2(a * 1.1, y * 0.09));
    half dry = (half)SrNoise2(float2(a * 4.0, y * 0.35));
    half l = (half)saturate(smoothstep(-0.35, 0.6, ndl) * 0.85 + (stroke - 0.5) * 0.5);
    half v = (floor(l * 3.0h) + smoothstep(0.35h, 0.65h, frac(l * 3.0h))) / 3.0h;
    half3 deep = TyHex(30, 32, 38), mid = TyHex(70, 74, 82), lit = TyHex(138, 142, 150);
    half3 c = v < 0.5h ? lerp(deep, mid, v * 2.0h) : lerp(mid, lit, v * 2.0h - 1.0h);
    c = lerp(c, deep * 0.8h, (half)smoothstep(0.62, 0.8, dry) * 0.5h);                       // ink-dark dry strokes
    c = lerp(c, TyHex(196, 202, 210), (half)(smoothstep(0.72, 0.95, ndl + (dry - 0.5) * 0.3)) * 0.55h);   // moonlit rim
    // karst: long vertical cracks inked down the faces, pale dry-brush scumble between them, faint strata
    float crackN = SrNoise2(float2(a * 0.55, y * 0.012));
    half crack = (half)(1.0 - smoothstep(0.0, 0.035, abs(frac(a * 0.32 + crackN * 1.6) - 0.5) - 0.44));
    c = lerp(c, deep * 0.55h, crack * 0.75h * (half)step(0.35, SrNoise2(float2(a * 0.3, y * 0.05))));
    half scumble = (half)smoothstep(0.6, 0.85, SrNoise2(float2(a * 2.2, y * 0.6)) * dry);
    c = lerp(c, lit * 0.9h, scumble * 0.35h * (half)saturate(ndl + 0.6));
    c *= 1.0h - (half)(smoothstep(0.45, 0.5, abs(frac(y * 0.11 + big) - 0.5)) * 0.12);
    // moss on the flat tops
    half top = (half)smoothstep(0.55, 0.8, n.y + (big - 0.5) * 0.3);
    half3 moss = lerp(TyHex(34, 40, 40), TyHex(66, 74, 70), (half)SrNoise2(wp.xz * 0.6));
    moss = lerp(moss, TyHex(150, 156, 164), (half)smoothstep(0.7, 0.95, SrNoise2(wp.xz * 1.7 + 4.0)) * 0.35h);   // moonlit stones in the moss
    c = lerp(c, moss, top * 0.85h);
    return c;
}

#endif
