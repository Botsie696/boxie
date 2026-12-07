#ifndef SM_CP_COMMON_INCLUDED
#define SM_CP_COMMON_INCLUDED

// "Smoke Show" (MainScene prop camera 3.15, design 20 of the Neon levels): shared globals, the M palette and helpers.
// SmokeShowController writes the globals every frame while the level is on screen; without it they are zero = nothing drawn.
//
// The M palette (the user's ask: "M colors" - light blue, dark blue, red - over a navy speed-burst world, the reference
// picture "Drift Racing Car Artwork"): sRGB values, NlHex turns them linear.
//   navy  14 26 60      M blue  28 79 160     light blue 129 196 255     dark blue 22 88 142     red 231 34 46
// Red is for the BACKGROUND only (smoke, rays): a leg never carries red (red = danger is the obstacles').

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _SmPan;     // x ground pan (world units of the arena floor, wraps at 360), y horizon lift (screen heights), z level progress 0..1, w show 0..1
float4 _SmFx;      // x calm veil, y extra veil round the runner, z desaturate round the runner, w smoke opacity
float4 _SmFlash;   // x a camera-flash burst in the stands 0..1, y light-tower strobe phase, z lane speed scale, w speed-burst ray strength

static const float kSmLevel = 20.0;

half3 SmNavy()   { return NlHex(14, 26, 60); }
half3 SmMBlue()  { return NlHex(28, 79, 160); }
half3 SmLight()  { return NlHex(129, 196, 255); }
half3 SmDark()   { return NlHex(22, 88, 142); }
half3 SmRed()    { return NlHex(231, 34, 46); }
half3 SmWhite()  { return NlHex(246, 248, 252); }
half3 SmInk()    { return NlHex(10, 16, 38); }

// 1 where this pixel is on Smoke Show's side of the look wipe.
half SmAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - kSmLevel) < 0.5 ? amt : 0.0h;
}

// The calm grade: toward a soft navy-blue mid tone, harder round the runner on screen, a little less colour there -
// the track, the runner and the next leg always read first.
half3 SmCalm(half3 c, float2 suv, half strength)
{
    float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
    float2 dd = (suv - _NlEye.xy) * float2(A, 1.0);
    half near = (half)(1.0 - smoothstep(0.07, 0.34, length(dd)));
    half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    c = lerp(c, l.xxx, (half)_SmFx.z * near * strength);
    half3 mid = NlHex(52, 84, 140);
    return lerp(c, mid, saturate((half)_SmFx.x + (half)_SmFx.y * near) * strength);
}

#endif
