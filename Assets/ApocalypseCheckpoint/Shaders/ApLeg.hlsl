#ifndef AP_CP_LEG_INCLUDED
#define AP_CP_LEG_INCLUDED

// "Apocalypse" legs (3.12, design 11 - NeonLeg.hlsl hands L == 11 here). The user's call (2026-11-29): the leg is
// CHECKPOINT 2's leg exactly - the same red block with the same flat-face shading (the look copies Crimson's block colours;
// `col` arrives already shaded by FlatFaceBlockPixel and is passed through untouched) - with FOLIAGE grown on it, one
// growth over the whole leg in leg coordinates (never per cube):
//   deck   grass creeping in from both rims, a few tufts across, pale flowers - the middle stays clear red for the runner
//   sides  leaves spilling over the top edge, scalloped and deeper in places, their shadow on the red under them; moss
//   vertical legs  ivy climbing the column
// ApocalypseController hangs the long creepers below the legs as geometry.
// The obstacle pillar cap (red = danger) is a rusted red warning block with a hazard chevron.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/ApocalypseCheckpoint/Shaders/ApCommon.hlsl"

half3 ApLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);

    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 legW = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
    bool hasLeg = leg.w > 0.5;
    float L = hasLeg ? max(leg.y, 1.0) : 6.0;
    float u = hasLeg ? leg.x + posOS.z : frac((dot(origin, legW) + posOS.z) / 6.0) * 6.0;
    float3 lateral = origin - legW * dot(origin, legW);
    float serial = hasLeg ? floor(leg.z + 0.5) : floor(frac(dot(round(lateral * 2.0), float3(0.173, 0.311, 0.071))) * 977.0);

    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float v = dot(posOS, upOS) + 0.5;
    float lat = dot(posOS, latOS) + 0.5;

    float3 camR = UNITY_MATRIX_V[0].xyz;
    half sideLit = (half)smoothstep(-0.3, 0.3, -dot(nWS, camR));
    // the leaves take the same light as the block under them (cast shadows included)
    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half leafMul = lerp(0.72h, 1.0h, saturate(PixLum(col) / lumMax)) * tintMax;

    half3 c = col;   // checkpoint 2's leg, as shaded
    if (nWS.y > 0.6)
    {
        float x = lvl && !cap ? u : posOS.x + 0.5 + serial;
        float yy = lvl && !cap ? lat : posOS.y + 0.5;
        float2 p = float2(x, yy);
        float g = SrNoise2(float2(x * 1.7 + serial * 3.1, yy * 3.0));
        float rim = min(yy, 1.0 - yy);
        float gd = rim - (0.05 + 0.13 * g) + 0.03 * abs(sin(x * 23.0 + g * 9.0));
        float patch = 0.84 - SrNoise2(float2(x * 0.8 + serial * 1.7, yy * 1.4 + 4.0)) + 0.03 * abs(sin(x * 19.0 + yy * 31.0));
        float gr = min(gd, patch);
        c = lerp(c, c * 0.72h, SrFill(gr - 0.04, aa) * 0.7h);
        c = lerp(c, ApLeafCol(p * 1.3 + serial, 0.78h) * tintMax, SrFill(gr, aa));
        float2 fc = p / 0.21;
        float2 fi = floor(fc);
        float fh = PixHash2(fi + serial);
        float2 fq = (frac(fc) - 0.5 - (float2(PixHash2(fi + 2.1), PixHash2(fi + 5.7)) - 0.5) * 0.5) * 0.21;
        half fl = SrFill(length(fq) - 0.034, aa) * (fh > 0.74 ? 1.0h : 0.0h) * SrFill(gr + 0.03, aa);
        c = lerp(c, (fh > 0.87 ? NlHex(255, 250, 236) : NlHex(150, 208, 248)) * tintMax, fl);
        return c;
    }
    if (nWS.y < -0.6) return c;

    float ca = 0.5, hb = 0.0;
    if (!lvl) FnColumnFrame(posOS, nWS, legW, u, L, ca, hb);
    bool sideA = cap ? true : dot(nOS, latOS) > 0.0;
    float x = !lvl ? hb : cap ? lat : u;
    float y = !lvl ? ca : v;
    float seed = serial * 0.37 + (!lvl ? (sideLit > 0.5h ? 0.0 : 3.1) : (sideA ? 0.0 : 3.1) + (cap ? 7.7 : 0.0));
    float2 p = float2(x, y);
    float cover;    // > 0 = leaf
    if (lvl)
    {
        // leaves spilling over the top edge: scalloped, deeper in places
        float deep = SrNoise2(float2(x * 0.9 + seed * 7.0, seed));
        float edge = 0.84 - 0.5 * deep * deep - 0.06 * abs(sin(x * 15.0 + deep * 20.0)) - 0.05 * ApDabs(float2(x * 6.0, seed));
        float moss = SrNoise2(float2(x * 2.1 + seed * 3.0, y * 2.6)) + (y - 0.6) * 0.5 - 0.66;
        cover = max(y - edge, moss);
    }
    else
    {
        // ivy climbing the column
        cover = SrNoise2(float2(x * 0.55 + seed * 5.0, y * 2.4 + seed)) + 0.08 * ApDabs(p * 6.0) - 0.56;
    }
    c = lerp(c, c * 0.62h, (half)smoothstep(-0.1, -0.01, cover));      // the leaves' shadow on the red
    c = lerp(c, ApLeafCol(p + seed * 3.0, sideLit * 0.8h + (half)smoothstep(0.7, 1.0, y) * (lvl ? 0.3h : 0.0h)) * leafMul, SrFill(-cover, aa));
    return c;
}

// ---------------------------------------------------------------- the obstacle pillar cap: a rusted red warning block

half3 ApObstacle(int block, float3 d, float3 n)
{
    half3 red = NlHex(226, 40, 36);
    if (block == 0) return red * 1.5h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = ApPaint(red, uv * 5.0, 0.6h);
    c = lerp(c, NlHex(120, 44, 36), (half)smoothstep(0.6, 0.85, SrNoise2(uv * 4.0 + n.xz * 3.0)) * 0.7h);   // rust
    float chev = abs(q.y + abs(q.x) * 0.7 - 0.08);
    c = lerp(c, NlHex(255, 226, 150), SrLine(chev, 0.06, aa) * (half)step(abs(q.x), 0.34));
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    c = lerp(c, NlHex(70, 22, 26), SrFill(fr - 0.05, aa));
    return c * (top ? 1.0h : bottom ? 0.4h : 0.82h);
}

#endif
