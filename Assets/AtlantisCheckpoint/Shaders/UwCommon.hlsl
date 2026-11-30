#ifndef UW_CP_COMMON_INCLUDED
#define UW_CP_COMMON_INCLUDED

// "Atlantis" (MainScene prop camera 3.12, design 14 of the Neon levels): a drowned city deep under the sea. Coral reefs
// in every colour (the user's reference: a diver in a blue canyon of red / orange / yellow / purple coral), kelp forests
// with schools of orange fish (reference 3), a giant orange octopus far away (reference 2), sunken Atlantean towers, arch
// bridges, little submarine cars on traffic lanes - all behind the track, dark-blue themed, the legs the brightest thing.
// The level ARRIVES as water filling the screen from below (LookWipe mode 2, see LookTransitionDirector.RisingFill).
// AtlantisController writes the globals while the level is on screen; without it they are zero = no change.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _UwAir;     // rgb the deep water colour (linear), w the runner's eased height (world y)
float4 _UwLight;   // xyz world direction toward the surface light (from above), w how deep below the runner things are lost
float4 _UwTime;    // x time (repeats), y sway strength, z bob strength, w unused
float4 _UwSlab;    // x / y view depth range of the scene that maps into the slab, z slab start (view depth), w slab depth

static const float UwLevel = 14.0;

// 1 where this pixel is on Atlantis' side of the look wipe.
half UwAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - UwLevel) < 0.5 ? amt : 0.0h;
}

// Caustics: the dancing net of light the surface throws on everything that faces up. p in world units / ~4, 0..1 out.
float UwCaustic(float2 p, float t)
{
    p = p * 6.2831853;
    float2 i = p;
    float c = 1.0;
    const float inten = 0.005;
    [unroll] for (int n = 0; n < 3; n++)
    {
        float tt = t * (1.0 - 3.5 / (float)(n + 1));
        i = p + float2(cos(tt - i.x) + sin(tt + i.y), sin(tt - i.y) + cos(tt + i.x));
        c += 1.0 / length(float2(p.x / (sin(i.x + tt) / inten), p.y / (cos(i.y + tt) / inten)));
    }
    c /= 3.0;
    c = 1.17 - pow(abs(c), 1.4);
    return saturate(pow(abs(c), 8.0));
}

// The reef palette (sRGB picks from the reference). k 0..1 picks one; never pure red (red = danger on the track).
half3 UwCoral(float k)
{
    k = frac(k) * 7.0;
    return k < 1.0 ? NlHex(255, 108, 72)     // coral orange-red
         : k < 2.0 ? NlHex(255, 160, 56)     // orange
         : k < 3.0 ? NlHex(255, 214, 72)     // yellow
         : k < 4.0 ? NlHex(214, 86, 196)     // magenta
         : k < 5.0 ? NlHex(132, 90, 222)     // violet
         : k < 6.0 ? NlHex(72, 206, 120)     // reef green
         :           NlHex(255, 128, 150);   // pink
}

// Sea grass / kelp: three flat greens (deep olive shade, kelp green, sunlit lime).
half3 UwWeed(float2 p, half lit)
{
    float v = SrNoise2(p * 3.0) * 0.5 + PixHash2(floor(p * 9.0)) * 0.2 + lit * 0.55 - 0.2;
    return v < 0.3 ? NlHex(20, 58, 52) : v < 0.6 ? NlHex(44, 120, 86) : NlHex(130, 196, 92);
}

// Painted stone of the drowned city / the reef rocks: blue-grey in soft dabs, darker in the cracks.
half3 UwStone(half3 c, float2 p)
{
    float v = SrNoise2(p * 0.9) * 0.6 + SrNoise2(p * 3.1 + 7.0) * 0.4 - 0.5;
    return c * (half)(1.0 + v * 0.35);
}

// Depth in the water: what is deep below the runner sinks into the dark water colour (the one fog this level has - real
// water does this, and the references are all built on it). near / far = units below the runner.
half3 UwDeep(half3 c, float wy, float near, float far)
{
    half k = (half)smoothstep(near, far, _UwAir.w - wy);
    return lerp(c, (half3)_UwAir.rgb, k * 0.9h);
}

#endif
