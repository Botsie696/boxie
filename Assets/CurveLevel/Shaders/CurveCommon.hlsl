// Curve level (Assets/CurveLevel): helpers shared by the curved track's shaders.
// Globals are written every frame by CurveGame (nothing here touches the other scenes' shaders).
#ifndef CURVE_COMMON_INCLUDED
#define CURVE_COMMON_INCLUDED

float _CurveRunnerS;    // runner's distance along the track centre line
float _CurveRefY;       // runner's height: the height fog is measured from here
float4 _CurveReveal;    // x = fade-in starts this far ahead, y = over this length, z = fade-out starts this far behind, w = over this length
float4 _CurveFogColor;  // rgb = fog colour (linear), a = max amount
float4 _CurveFog;       // x = fog starts this far below the runner, y = full this far below

static const half kCurveBayer[16] = { 0, 8, 2, 10, 12, 4, 14, 6, 3, 11, 1, 9, 15, 7, 13, 5 };

half CurveBayer(float2 pixel)
{
    uint2 p = (uint2)pixel % 4u;
    return (kCurveBayer[p.y * 4 + p.x] + 0.5h) / 16.0h;
}

// 1 = drawn, 0 = gone: the track materialises ahead of the runner and dissolves behind it.
half CurveTrackVisible(float s)
{
    float ahead = s - _CurveRunnerS;
    half a = 1.0h - saturate((ahead - _CurveReveal.x) / max(_CurveReveal.y, 1e-3));
    half b = 1.0h - saturate((-ahead - _CurveReveal.z) / max(_CurveReveal.w, 1e-3));
    return a * b;
}

// Opaque fade: an ordered dither, so the track stays one opaque, depth-writing draw.
void CurveDitherClip(half visible, float4 positionCS)
{
    clip(visible - CurveBayer(positionCS.xy));
}

half3 CurveHeightFog(half3 col, float3 positionWS)
{
    float dy = _CurveRefY - positionWS.y;
    half f = saturate((dy - _CurveFog.x) / max(_CurveFog.y - _CurveFog.x, 1e-3)) * _CurveFogColor.a;
    return lerp(col, _CurveFogColor.rgb, f);
}

// Flat Monument-Valley tones by which way a surface points RELATIVE TO THE CAMERA (as PropLooks/FlatFaceBlock):
// up = top, sides turned to the screen's left / right = left / right, down = bottom. On a curve the normal turns
// smoothly, so the tones blend round the bend instead of snapping.
half3 CurveFaceTone(float3 n, half3 top, half3 left, half3 right, half3 bottom, half softness, half sharpness)
{
    float3 camRight = normalize(UNITY_MATRIX_V[0].xyz);
    float3 flat = n - float3(0, n.y, 0);
    float side = dot(flat, camRight) / max(length(flat), 1e-4);
    half s = softness > 0.001h ? smoothstep(-softness, softness, side) : step(0.0, side);
    half3 col = lerp(left, right, s);
    col = lerp(col, top, pow(saturate(n.y), sharpness));
    col = lerp(col, bottom, pow(saturate(-n.y), sharpness));
    return col;
}

#endif
