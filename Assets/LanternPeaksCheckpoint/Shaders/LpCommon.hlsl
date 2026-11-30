#ifndef LP_CP_COMMON_INCLUDED
#define LP_CP_COMMON_INCLUDED

// "Lantern Peaks" (MainScene prop camera 3.12, design 12 of the Neon levels): a village of lantern-lit houses on stone
// pillars rising out of a sea of cloud at dusk, joined by wooden walkways - the runner's legs. Cartoon paint: flat cel
// bands (lit / mid / shade), cool blue-violet shade, warm lantern light, a thin ink line on silhouettes. No gouache dabs.
// LanternPeaksController writes the globals while the level is on screen; without it they are zero = no change.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _LpLight;   // xyz world direction toward the key light (the last of the dusk, upper left), w unused
float4 _LpAir;     // rgb the air colour (linear, the cloud sea's mid tone), w the runner's (eased) height
float4 _LpWind;    // x time, y sway strength, z the camera's yaw (radians), w unused

// 1 where this pixel is on Lantern Peaks' side of the look wipe.
half LpAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - 12.0) < 0.5 ? amt : 0.0h;
}

// Soft painted wash: two octaves of smooth noise, 0..1 (a cartoon background brush, never confetti).
float LpWash(float2 p) { return SrNoise2(p) * 0.62 + SrNoise2(p * 2.7 + 5.3) * 0.38; }

// Three flat cel bands from a 0..1 light value.
half3 LpCel(half3 shade, half3 mid, half3 lit, float l, float aa)
{
    half3 c = lerp(shade, mid, (half)smoothstep(0.36 - aa, 0.36 + aa, l));
    return lerp(c, lit, (half)smoothstep(0.7 - aa, 0.7 + aa, l));
}

// Pine / bush foliage at dusk: four flat greens, deep blue-green in shade, mossy lime where the last light catches.
half3 LpLeafCol(float2 p, half lit)
{
    float v = LpWash(p * 2.2) * 0.55 + lit * 0.6 - 0.12;
    return v < 0.3 ? NlHex(20, 40, 44) : v < 0.52 ? NlHex(36, 66, 58) : v < 0.74 ? NlHex(70, 106, 66) : NlHex(132, 160, 84);
}

// Paper-lantern light (linear, > 1 feeds the bloom).
half3 LpLanternGlow() { return NlHex(255, 178, 84) * 1.6h; }
half3 LpLanternBody() { return NlHex(255, 206, 120); }
half3 LpInk() { return NlHex(22, 26, 44); }

// A small glowing paper lantern drawn in 2D: q = point relative to its centre (y up), r = its half height.
// Returns the colour over c; `glow` gets the additive light (body + soft halo).
half3 LpLantern(half3 c, float2 q, float r, float aa, float flick, inout half3 glow)
{
    float body = SrEllipse(q, float2(r * 0.78, r));
    half3 ink = LpInk();
    c = lerp(c, ink, SrFill(abs(q.x) - r * 0.08, aa) * (half)step(r * 0.9, q.y) * (half)step(q.y, r * 1.7));   // the cord
    c = lerp(c, ink, SrFill(body - r * 0.12, aa));
    half3 paper = lerp(LpLanternBody(), NlHex(255, 140, 60), (half)saturate(abs(q.y) / r * 0.9));
    half inB = SrFill(body, aa);
    c = lerp(c, paper, inB);
    // ribs
    c = lerp(c, NlHex(220, 110, 50), SrLine(frac(q.y / (r * 0.5) + 0.5) - 0.5, 0.06, aa / (r * 0.5)) * inB * 0.5h);
    // caps top and bottom
    c = lerp(c, ink, SrFill(SrBox(q - float2(0.0, r * 0.95), float2(r * 0.42, r * 0.14)), aa));
    c = lerp(c, ink, SrFill(SrBox(q - float2(0.0, -r * 0.95), float2(r * 0.36, r * 0.12)), aa));
    half fl = (half)(0.9 + 0.1 * flick);
    glow += LpLanternGlow() * inB * 0.55h * fl;
    glow += NlHex(255, 150, 70) * (half)exp(-max(length(q) - r, 0.0) / (r * 0.9)) * (1.0h - inB) * 0.45h * fl;
    return c;
}

#endif
