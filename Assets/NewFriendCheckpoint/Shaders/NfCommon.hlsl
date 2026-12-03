#ifndef NF_CP_COMMON_INCLUDED
#define NF_CP_COMMON_INCLUDED

// "New Friend" (MainScene prop camera 3.12, design 16 of the Neon levels): a cosy, RELAXING cartoon street at dusk. Huge
// soft blob giants (our own design - round, freckled, stubby ears) stand at the end of the street and peek over the roofs;
// their big googly eyes follow the runner. Little blob critters watch from the pavement. Glowing paper lanterns hang
// across, warm windows, a teal-green misty sky. Few pieces, big shapes, flat cartoon shading, nothing fast.
// The legs are grassy turf: shaded grass on top, blades spilling over the edges onto warm brick (NfLeg.hlsl).

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

static const float NfLevel = 16.0;

// 1 where this pixel is on New Friend's side of the look wipe.
half NfAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - NfLevel) < 0.5 ? amt : 0.0h;
}

float NfSmin(float a, float b, float k)
{
    float h = saturate(0.5 + 0.5 * (b - a) / k);
    return lerp(b, a, h) - k * h * (1.0 - h);
}

// The giants' and critters' colours (soft, warm, friendly; no pure red). k 0..1 picks one.
half3 NfBlobCol(float k)
{
    k = frac(k) * 6.0;
    return k < 1.0 ? NlHex(255, 128, 58)    // pumpkin orange
         : k < 2.0 ? NlHex(255, 196, 84)    // honey
         : k < 3.0 ? NlHex(110, 200, 180)   // mint teal
         : k < 4.0 ? NlHex(196, 150, 230)   // lilac
         : k < 5.0 ? NlHex(255, 160, 140)   // peach
         :           NlHex(150, 210, 110);  // lime
}

// Grass: three greens from shade to sunlit tips, plus a warm lantern-lit tint. v 0..1 = how lit.
half3 NfGrass(half v)
{
    half3 c = v < 0.33h ? NlHex(40, 96, 52) : v < 0.66h ? NlHex(84, 156, 66) : NlHex(156, 206, 92);
    return c;
}

#endif
