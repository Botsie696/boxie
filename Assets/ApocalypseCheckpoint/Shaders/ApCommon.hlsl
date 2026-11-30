#ifndef AP_CP_COMMON_INCLUDED
#define AP_CP_COMMON_INCLUDED

// "Apocalypse" (MainScene prop camera 3.12, design 11 of the Neon levels): an overgrown, abandoned city painted in thick
// gouache - a railway running over rusted bridges and viaducts between ruined towers, everything taken back by plants.
// ApocalypseController writes the globals while the level is on screen; without it they are zero = no change.
// The paint: every surface is broken into irregular brush dabs (ApDabs) that swing warm in the light and cool in the
// shade (ApPaint), and foliage is four flat greens laid in dabs (ApLeafCol) - no gradients, no outlines.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _ApLight;   // xyz world direction toward the sun, w unused
float4 _ApHaze;    // rgb the distance haze (linear), w the runner's height (world y)
float4 _ApWind;    // x time, y sway strength, zw unused

// 1 where this pixel is on Apocalypse's side of the look wipe.
half ApAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - 11.0) < 0.5 ? amt : 0.0h;
}

// Irregular brush dabs: a skewed grid pushed around by noise, one flat value per dab (p: 1 unit = one dab).
float ApDabs(float2 p)
{
    float2 q = float2(p.x + p.y * 0.35, p.y * 1.55 - p.x * 0.22);
    q += (SrNoise2(p * 0.83 + 3.7) - 0.5) * 1.3;
    return PixHash2(floor(q));
}

// Paint a flat colour: big and small dabs, warm where lighter, cool where darker.
half3 ApPaint(half3 c, float2 p, half amount)
{
    float v = ApDabs(p) * 0.62 + ApDabs(p * 2.7 + 11.3) * 0.38 - 0.5;
    half3 swing = v > 0.0 ? c * half3(1.12h, 1.04h, 0.86h) : c * half3(0.8h, 0.9h, 1.12h);
    c = lerp(c, swing, (half)saturate(abs(v) * 2.0) * amount);
    return c * (half)(1.0 + v * 0.5 * amount);
}

// Foliage: four flat greens in dabs (deep teal shade, leaf green, sunlit lime, yellow highlight). lit 0..1 pushes it sunward.
half3 ApLeafCol(float2 p, half lit)
{
    float v = ApDabs(p * 5.0) * 0.6 + ApDabs(p * 11.0 + 5.0) * 0.4;
    v = v * 0.85 + lit * 0.45 - 0.22;
    half3 c = v < 0.3 ? NlHex(22, 70, 60) : v < 0.55 ? NlHex(62, 132, 52) : v < 0.8 ? NlHex(140, 190, 56) : NlHex(216, 226, 98);
    return c;
}

// Distance haze: things far below the track sink into the pale air (the painting's aerial perspective).
half3 ApSink(half3 c, float3 wp, float near, float far)
{
    half k = (half)smoothstep(near, far, _ApHaze.w - wp.y);
    return lerp(c, (half3)_ApHaze.rgb, k * 0.85h);
}

// The creeper curtain: a bushy mass at the top, stems hanging to different lengths, leaves on both sides of each.
// q.x across, q.y down from the top (world units / scale), len = the longest stem. Returns coverage; `leafId` varies per leaf.
half ApCreeper(float2 q, float len, float seed, float aa, out float leafId, out half stem)
{
    const float cw = 0.24;
    float k0 = floor(q.x / cw);
    float cov = 0.0;
    leafId = 0.0;
    stem = 0.0h;
    [unroll] for (int j = -1; j <= 1; j++)
    {
        float k = k0 + j;
        float h1 = PixHash2(float2(k, seed)), h2 = PixHash2(float2(k, seed + 3.7));
        float sl = len * (0.25 + 0.75 * h1 * h1) * (h2 > 0.2 ? 1.0 : 0.3);
        float cx = (k + 0.5 + (h2 - 0.5) * 0.7) * cw + 0.06 * sin(q.y * 2.6 + h1 * 6.28);
        float dx = q.x - cx;
        if (q.y < sl)
        {
            float s = SrFill(abs(dx) - 0.014, aa);
            if (s > cov) { cov = s; stem = 1.0h; }
        }
        // leaves: one every 0.15 down the stem, alternating sides, pointing down and out
        float li = floor(q.y / 0.15);
        [unroll] for (int m = 0; m <= 1; m++)
        {
            float l = li + m - 0.0;
            float ly = (l + 0.5) * 0.15;
            float ok = (ly > sl + 0.05 || l < 0.0) ? 0.0 : 1.0;
            float lh = PixHash2(float2(l + k * 13.0, seed + 1.1));
            float side = fmod(l + k, 2.0) < 0.5 ? 1.0 : -1.0;
            float2 lq = float2(dx - side * 0.07, q.y - ly);
            lq = SrRot(lq, side * (0.7 + 0.5 * lh));
            float ld = SrEllipse(lq, float2(0.045 + 0.02 * lh, 0.085 + 0.03 * lh));
            float lc = SrFill(ld, aa) * (lh > 0.12 ? 1.0 : 0.0) * ok;
            if (lc > 0.5) { stem = 0.0h; leafId = lh; }
            cov = max(cov, lc);
        }
    }
    // the bushy mass where it hangs from
    float topEdge = 0.16 + 0.22 * SrNoise2(float2(q.x * 2.2 + seed * 9.0, seed)) + 0.07 * abs(sin(q.x * 16.0 + seed * 5.0));
    float tm = SrFill(q.y - topEdge, aa);
    if (tm > 0.5) { stem = 0.0h; leafId = ApDabs(q * 7.0 + seed); }
    return (half)max(cov, tm);
}

#endif
