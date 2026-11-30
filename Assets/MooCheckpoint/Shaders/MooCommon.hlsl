#ifndef MOO_CP_COMMON_INCLUDED
#define MOO_CP_COMMON_INCLUDED

// "The Mooooo" (MainScene prop camera 3.12, design 10 of the Neon levels): shared globals and helpers.
// MooController writes the globals every frame while the level is on screen; without it they are zero = no change.
//
// Readability first (the background must never fight the legs, the runner or the next leg):
//   * every character, island, bird and particle is drawn in a thin DEPTH SLAB just in front of the far plane (MoClip):
//     the screen position is the real 3D one, only the depth is pushed back, so a leg ALWAYS draws over them - nothing
//     in this level can ever hide a piece of track, however the camera turns
//   * a calm veil pulls them toward the backdrop's tone, and harder close to the runner on screen (MoCalm), so the
//     brightest, cleanest, most saturated thing round the runner is always the track
//   * they are only drawn on this level's side of the portal wipe (MoAt)

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _MoSlab;    // x / y view depth range of the scene that maps into the slab, z slab start (view depth), w slab depth
float4 _MoLight;   // xyz world light direction (toward the light), w rim strength
float4 _MoVeil;    // rgb the backdrop tone the veil pulls toward (linear), w base veil 0..1
float4 _MoFocus;   // x extra veil round the runner, y inner radius, z outer radius (height-relative screen units), w desaturate
float4 _MoRim;     // rgb rim light colour, w unused

// Clip position with the depth pushed into the slab (screen x / y unchanged - orthographic camera).
float4 MoClip(float3 wp)
{
    float3 vp = TransformWorldToView(wp);
    if (_MoSlab.w > 0.0)
    {
        float d = -vp.z;
        float k = saturate((d - _MoSlab.x) / max(_MoSlab.y - _MoSlab.x, 1e-3));
        vp.z = -(_MoSlab.z + k * _MoSlab.w);
    }
    return TransformWViewToHClip(vp);
}

// 1 where this pixel is on The Mooooo's side of the look wipe.
half MoAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - 10.0) < 0.5 ? amt : 0.0h;
}

// The calm veil: toward the backdrop tone, more of it near the runner on screen, a little less colour.
half3 MoCalm(half3 c, float2 suv, half strength)
{
    float2 dd = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
    half near = (half)(1.0 - smoothstep(_MoFocus.y, _MoFocus.z, length(dd)));
    half v = saturate((half)_MoVeil.w + (half)_MoFocus.x * near) * strength;
    half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    c = lerp(c, l.xxx, (half)_MoFocus.w * (0.5h + 0.5h * near) * strength);
    return lerp(c, (half3)_MoVeil.rgb, v);
}

half3 MoCalm(half3 c, float2 suv) { return MoCalm(c, suv, 1.0h); }

// Two-tone cel light with a warm rim: lit side in the colour, shadow side pulled cool and purple.
half3 MoCel(half3 base, float3 n, float3 V, half soft)
{
    float3 L = normalize(_MoLight.xyz + 1e-5);
    float ndl = dot(n, L);
    half lit = (half)smoothstep(-0.08 - soft, 0.08 + soft, ndl);
    half3 shadow = base * half3(0.56h, 0.52h, 0.7h);
    half3 c = lerp(shadow, base, lit);
    c *= 1.0h + 0.08h * (half)smoothstep(0.55, 0.75, ndl);          // a touch brighter where the light faces it
    half rim = (half)smoothstep(0.62, 0.72, 1.0 - saturate(dot(n, V)));
    c += (half3)_MoRim.rgb * rim * lit * (half)_MoLight.w;
    return c;
}

// ---------------------------------------------------------------- cartoon letters (M, O, !) for the legs and bubbles
// q = glyph-local position (glyph ~0.48 wide, 0.54 tall, centred). Returns the distance to the glyph's centre line.
float MoGlyph(int ch, float2 q)
{
    if (ch == 0)   // M
    {
        float d = SrSeg(q, float2(-0.21, -0.25), float2(-0.21, 0.25));
        d = min(d, SrSeg(q, float2(-0.21, 0.25), float2(0.0, -0.04)));
        d = min(d, SrSeg(q, float2(0.0, -0.04), float2(0.21, 0.25)));
        return min(d, SrSeg(q, float2(0.21, 0.25), float2(0.21, -0.25)));
    }
    if (ch == 1) return abs(SrEllipse(q, float2(0.2, 0.25)));        // O
    // !
    float bar = SrSeg(q, float2(0.0, -0.02), float2(0.0, 0.26));
    return min(bar, length(q - float2(0.0, -0.22)) - 0.005);
}

#endif
