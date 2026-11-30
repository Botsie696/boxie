#ifndef VS_CP_COMMON_INCLUDED
#define VS_CP_COMMON_INCLUDED

// "Verdant Spires" (MainScene prop camera 3.12, design 15 of the Neon levels): a city of tall ochre towers with orange
// domes, cables and glowing orbs, overgrown, standing in a soft green mist - after the user's comic-book reference.
// The ART: printed comic ink - flat colours, a dark olive ink line on silhouettes and panel edges, hatching on the
// shaded side, halftone dots in the mid tones, a little paper grain. The MIST: light, green, deeper with distance and
// depth - never so thick that a leg or the track fades.
// VerdantSpiresController writes the globals while the level is on screen; without it they are zero = no change.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _VsLight;   // xyz world direction toward the key light (high, from the upper left), w unused
float4 _VsMist;    // rgb the mist (linear), w the runner's eased height (world y)
float4 _VsWind;    // x time, y sway strength, zw unused

static const float VsLevel = 15.0;

// 1 where this pixel is on Verdant Spires' side of the look wipe.
half VsAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - VsLevel) < 0.5 ? amt : 0.0h;
}

half3 VsInk() { return NlHex(46, 56, 34); }

// Soft wash noise 0..1.
float VsWash(float2 p) { return SrNoise2(p) * 0.62 + SrNoise2(p * 2.7 + 5.3) * 0.38; }

// Halftone: dots on a 45-degree screen whose size follows `dark` (0 none .. 1 merging). p in dot cells.
half VsHalftone(float2 p, float dark, float aa)
{
    float2 q = float2(p.x + p.y, p.y - p.x) * 0.7071;
    float2 f = frac(q) - 0.5;
    float r = sqrt(saturate(dark)) * 0.62;
    return SrFill(length(f) - r, aa);
}

// Hatching: parallel ink strokes at 45 degrees, density follows `dark`. p in stroke units.
half VsHatch(float2 p, float dark, float aa)
{
    float s = frac(p.x * 0.7071 + p.y * 0.7071);
    float w = saturate(dark) * 0.32;
    return SrFill(abs(s - 0.5) - w, aa) * (half)step(0.05, dark);
}

// Paper grain, centred on 0.
half VsGrain(float2 p) { return (half)(PixHash2(floor(p)) - 0.5); }

// The print: flat colour -> a lighter lit band, a mid band with halftone, a shade band with hatching. l = light 0..1,
// p = screen-ish pattern coordinates (stable on the surface), sc = pattern scale.
half3 VsPrint(half3 base, float l, float2 p, float sc, float aa)
{
    half3 lit = base * half3(1.08h, 1.04h, 0.92h);
    half3 mid = base * half3(0.8h, 0.82h, 0.78h);
    half3 shd = base * half3(0.52h, 0.6h, 0.5h);
    half3 c = l > 0.66 ? lit : l > 0.36 ? mid : shd;
    half3 ink = VsInk();
    if (l <= 0.66 && l > 0.36) c = lerp(c, lerp(c, ink, 0.35h), VsHalftone(p * sc, (0.66 - l) * 1.6, aa * sc) * 0.7h);
    if (l <= 0.36) c = lerp(c, lerp(c, ink, 0.55h), VsHatch(p * sc * 0.8, 0.5 + (0.36 - l), aa * sc * 0.8) * 0.8h);
    return c;
}

// A glowing orb lamp (linear, > 1 feeds the bloom): q relative to its centre, r radius. Returns the colour over c and
// adds light to `glow`.
half3 VsOrb(half3 c, float2 q, float r, float aa, float flick, inout half3 glow)
{
    float d = length(q) - r;
    c = lerp(c, VsInk(), SrFill(d - r * 0.25, aa));
    half inO = SrFill(d, aa);
    c = lerp(c, NlHex(255, 250, 170), inO);
    half fl = (half)(0.88 + 0.12 * flick);
    glow += NlHex(255, 236, 120) * inO * 0.6h * fl;
    glow += NlHex(255, 220, 90) * (half)exp(-max(d, 0.0) / (r * 1.2)) * (1.0h - inO) * 0.4h * fl;
    return c;
}

#endif
