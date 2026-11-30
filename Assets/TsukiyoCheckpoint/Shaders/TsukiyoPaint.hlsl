#ifndef TSUKIYO_CP_PAINT_INCLUDED
#define TSUKIYO_CP_PAINT_INCLUDED

// Level 17 "Tsukiyo": THE backdrop at a screen point. The reference painting is split into depth layers that slide at
// their own speed when the camera turns or travels (a seamless repeating panorama: a 180 degree turn slides the land a
// whole painting wide, so a turn shows the other side of the valley):
//   sky      TySky.png  - the sky alone (behind the peaks filled in), slowest, with drifting ink clouds
//   moon     TyMoon.png - does NOT slide: it follows the runner, so the valley turns under it
//   land     TyScene.png (alpha = sky) - the peaks, pines and painted village, full speed
//   mist     two drifting bands between land and valley, at their own speed
//   valley   the land fades into the valley mist below (where the 3D cliffs stand), grade + vignette keep it under the legs
// The backdrop quad draws exactly this, and everything in the valley (cliffs, village, villagers) sinks into exactly this
// with depth - through slow drifting fog banks - instead of taking the chasm fog: forms emerge from the painting, never a
// grey panel pasted over it. TsukiyoController writes every global each frame from the backdrop material.

#include "Assets/PropCameraLooks/LookTransition/Shaders/LookChasmFog.hlsl"
#include "Assets/TsukiyoCheckpoint/Shaders/TsukiyoCommon.hlsl"

float4 _TyMap;     // x land window centre px (slides, unbounded), y top px (drifts), z visible width px (breathes), w motion
float4 _TyMap2;    // x sky window centre px (slides slower), y mist slide px, z fog bank drift (world units), w unused
float4 _TyPic;     // x picture width px, y height px, z window centre px at rest, w top px at rest
float4 _TyMoonPx;  // xy the painted moon's centre px, z its radius px, w its disc share of TyMoon.png
float4 _TyFade;    // x fade-to-valley start px, y end px, z mist band y px, w mist band half height px
float4 _TyGrade;   // x desaturate, y brightness, z vignette, w unused
float4 _TyMist;    // rgb mist colour
TEXTURE2D(_TySceneTex); SAMPLER(sampler_TySceneTex);
TEXTURE2D(_TySkyTex); SAMPLER(sampler_TySkyTex);
TEXTURE2D(_TyMoonTex); SAMPLER(sampler_TyMoonTex);

// Overlapped repeat: copies of the painting every (W - B) px, each one's right edge cross-fading into the next one's left
// edge over B px (both edges of the reference are dark cliffs, so the join reads as one more ravine - no mirror fold).
// Returns the two picture u's to sample and the weight of the second.
#define TY_SEAM 150.0
float3 TyTile(float x, float W)
{
    float P = W - TY_SEAM;
    float f = x - floor(x / P) * P;                          // 0..P inside this copy
    float w = smoothstep(0.0, TY_SEAM, f);                   // in the overlap the previous copy's end still shows
    return float3((f + P) / W, f / W, w);
}

half4 TyTileSample(TEXTURE2D_PARAM(tex, smp), float x, float v, float W)
{
    float3 tt = TyTile(x, W);
    half4 a = SAMPLE_TEXTURE2D_LOD(tex, smp, float2(min(tt.x, 1.0), v), 0.0);
    half4 b = SAMPLE_TEXTURE2D_LOD(tex, smp, float2(tt.y, v), 0.0);
    return lerp(a, b, (half)tt.z);
}

half3 TyBackdrop(float2 suv)
{
    float motion = _TyMap.w;
    float t = _NlBackdrop.y * motion;
    float A = _ScreenParams.x / _ScreenParams.y;
    float2 P = float2(suv.x * A, suv.y);                      // screen-height units, y up
    float W = max(_TyPic.x, 1.0), H = max(_TyPic.y, 1.0);
    float s = A / max(_TyMap.z, 1.0);                        // screen units per picture px
    float sx = (P.x - A * 0.5) / s, sy = (1.0 - P.y) / s;
    float landY = _TyMap.y + sy, skyY = _TyPic.w + sy * 0.97;

    // ---------------------------------------------------- sky layer (slowest) + its clouds
    half3 c = TyTileSample(TEXTURE2D_ARGS(_TySkyTex, sampler_TySkyTex), _TyMap2.x + sx, saturate(1.0 - skyY / H), W).rgb;
    float2 cp = float2((_TyMap2.x + sx) * 0.0022 + t * 0.011, P.y * 3.6 - t * 0.002);
    half cloudN = (half)smoothstep(0.56, 0.74, SrFbm(cp * 2.2));

    // ---------------------------------------------------- the moon: fixed to the runner, behind the land
    float2 moonP = float2(A * 0.5 + (_TyMoonPx.x - _TyPic.z) * s, 1.0 - (_TyMoonPx.y - _TyPic.w) * s) + _TyMoon.xy;
    float R = _TyMoonPx.z * s * max(_TyMoon.z, 0.05);
    float2 mq = (P - moonP) / max(R, 1e-4);
    float md = length(mq);
    float out_ = max(md - 1.0, 0.0);
    half halo = (half)(exp(-out_ * 1.4) * 0.28 + exp(-out_ * 5.0) * 0.3) * (half)_TyMoon.w;
    c += TyHex(206, 214, 230) * halo;
    half4 mt = SAMPLE_TEXTURE2D_LOD(_TyMoonTex, sampler_TyMoonTex, saturate(mq * _TyMoonPx.w * 0.5 + 0.5), 0.0);
    c = lerp(c, mt.rgb * 1.04h, mt.a * (half)step(md, 1.25));
    c = lerp(c, lerp(TyHex(86, 90, 100), TyHex(188, 194, 206), (half)saturate(halo * 2.5h)), cloudN * 0.5h * (half)smoothstep(0.5, 0.8, P.y));

    // ---------------------------------------------------- land layer (full speed), over the sky
    half4 land = TyTileSample(TEXTURE2D_ARGS(_TySceneTex, sampler_TySceneTex), _TyMap.x + sx, saturate(1.0 - landY / H), W);
    half cover = (1.0h - land.a) * (half)step(landY, H) + (half)step(H, landY);
    half3 landC = land.rgb + TyHex(206, 214, 230) * halo * 0.2h;
    c = lerp(c, landC, cover);

    // ---------------------------------------------------- mist through the valley: a standing veil + drifting wisps; a thinner band higher up
    float mx = _TyMap2.y + sx;
    float mb = (landY - _TyFade.z) / max(_TyFade.w, 1.0);
    half band = (half)exp(-mb * mb * 1.6);
    float mn = SrFbm(float2(mx * 0.011 + t * 0.03, landY * 0.026));
    c = lerp(c, _TyMist.rgb, band * ((half)smoothstep(0.32, 0.72, mn) * 0.34h + 0.1h));
    float mb2 = (landY - 380.0) / 60.0;
    half band2 = (half)exp(-mb2 * mb2 * 1.6);
    float mn2 = SrFbm(float2(mx * 0.016 - t * 0.02, landY * 0.04 + 3.0));
    c = lerp(c, _TyMist.rgb * 0.92h, band2 * (half)smoothstep(0.45, 0.78, mn2) * 0.25h * cover);

    // ---------------------------------------------------- the painted lights flicker, a step under the legs
    half warm = (half)saturate((c.r - max(c.g, c.b) * 1.5h) * 5.0h);
    half fl = (half)(0.9 + 0.1 * sin(t * 3.7 + mx * 0.06) * sin(t * 2.1 + landY * 0.05));
    c *= lerp(1.0h, fl * 0.85h, warm);

    // ---------------------------------------------------- the valley below; grade + vignette
    c = lerp(c, ChasmFogColor(suv), (half)smoothstep(_TyFade.x, _TyFade.y, landY));
    half lum = PixLum(c);
    c = lerp(c, lum.xxx, (half)_TyGrade.x);
    c *= (half)_TyGrade.y;
    float2 vq = suv - 0.5;
    return c * (1.0h - (half)(_TyGrade.z * dot(vq, vq) * 1.6));
}

half3 TyPainting(float2 suv) { return TyBackdrop(suv); }

// The calm zone round the runner on screen (_NlEye = the runner in viewport space): the valley sinks further into the
// painting there, so the legs ahead are always read against calm, quiet ground (a focus area, like depth of field).
half TyCalm(float2 suv, float inner, float outer)
{
    float A = _ScreenParams.x / _ScreenParams.y;
    float2 d = (suv - _NlEye.xy) * float2(A, 1.0);
    return (half)(1.0 - smoothstep(inner, outer, length(d)));
}

// How far a point has sunk into the painting: nothing near the track, all of it deep in the valley - and the line
// between undulates with slow fog banks drifting across the cliffs.
half TyDissolve(float3 wp, float nearBelow, float farBelow, half most)
{
    float below = _NlRun.y - wp.y;
    float2 q = wp.xz * 0.035 + float2(_TyMap2.z, _TyMap2.z * 0.37);
    float bank = SrFbm(q) - 0.5;
    below += bank * (farBelow - nearBelow) * 0.25;
    return (half)smoothstep(nearBelow, farBelow, below) * most;
}

#endif
