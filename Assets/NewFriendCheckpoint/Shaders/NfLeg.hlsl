#ifndef NF_CP_LEG_INCLUDED
#define NF_CP_LEG_INCLUDED

// "New Friend" legs (3.12, design 16 - NeonLeg.hlsl hands L == 16 here): soft grassy turf on warm brick. The look copies
// checkpoint 2's flat-face shading (edges / seams / softness, the depth the user likes) re-hued to grass green on top and
// terracotta on the sides; `col` arrives shaded and is dressed ONCE over the whole leg, in leg coordinates (never per cube):
//   deck   shaded grass in fine strokes, a slow lighter wave of wind rolling along it (calm, relaxing), a few clover
//          flowers near the rims - the middle stays smooth for the runner
//   sides  grass blades spilling over the top edge (lit at the root, darker at the tips), their soft shadow on the brick,
//          faint brick courses below
//   vertical legs  moss patches climbing the brick
// The obstacle cap (red = danger) is a red jelly with sleepy eyes.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/NewFriendCheckpoint/Shaders/NfCommon.hlsl"

half3 NfLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
    float t = _NlBackdrop.y;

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
    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half litK = saturate(PixLum(col) / lumMax);

    half3 c = col;
    if (nWS.y > 0.6)
    {
        float x = lvl && !cap ? u : posOS.x + 0.5 + serial;
        float yy = lvl && !cap ? lat : posOS.y + 0.5;
        // grass in fine strokes along the leg, a little darker toward the rims
        float stroke = SrNoise2(float2(x * 9.0, yy * 34.0 + serial)) * 0.6 + SrNoise2(float2(x * 23.0, yy * 70.0)) * 0.4;
        float rim = min(yy, 1.0 - yy);
        half shadeK = (half)(0.82 + 0.22 * stroke) * (half)lerp(0.86, 1.0, smoothstep(0.0, 0.18, rim));
        c *= shadeK;
        // a slow wave of wind rolling along the grass: a soft lighter band
        float wave = sin(x * 0.55 - t * 0.9 + yy * 1.5 + serial * 0.7) * 0.5 + 0.5;
        c = lerp(c, c * 1.16h + NlHex(16, 22, 6) * tintMax, (half)(smoothstep(0.75, 1.0, wave) * 0.6));
        // clover flowers near the rims
        float2 fc = float2(x, yy) / 0.19;
        float2 fi = floor(fc);
        float fh = PixHash2(fi + serial);
        float2 fq = (frac(fc) - 0.5 - (float2(PixHash2(fi + 2.1), PixHash2(fi + 5.7)) - 0.5) * 0.5) * 0.19;
        half nearRim = (half)(1.0 - smoothstep(0.12, 0.2, rim));
        float petal = length(fq) - 0.03 * (0.8 + 0.25 * cos(atan2(fq.y, fq.x) * 5.0));
        half fl = SrFill(petal, aa) * (fh > 0.8 ? 1.0h : 0.0h) * nearRim;
        c = lerp(c, (fh > 0.92 ? NlHex(255, 214, 90) : NlHex(255, 250, 240)) * (half)lerp(0.8, 1.0, litK) * tintMax, fl);
        c = lerp(c, NlHex(255, 190, 60) * tintMax, SrFill(length(fq) - 0.009, aa) * fl);
        return c;
    }
    if (nWS.y < -0.6) return c;

    float ca = 0.5, hb = 0.0;
    if (!lvl) FnColumnFrame(posOS, nWS, legW, u, L, ca, hb);
    bool sideA = cap ? true : dot(nOS, latOS) > 0.0;
    float x = !lvl ? hb : cap ? lat : u;
    float y = !lvl ? ca : v;
    float seed = serial * 0.37 + (!lvl ? (sideLit > 0.5h ? 0.0 : 3.1) : (sideA ? 0.0 : 3.1) + (cap ? 7.7 : 0.0));

    // faint brick courses
    float row = floor(y / 0.25);
    float bx = frac(x / 0.5 + row * 0.5);
    float fy = frac(y / 0.25);
    half mortar = max((half)(1.0 - smoothstep(0.03, 0.06, min(fy, 1.0 - fy))), (half)(1.0 - smoothstep(0.02, 0.05, min(bx, 1.0 - bx))));
    c = lerp(c, c * 0.84h, mortar * 0.6h);

    if (lvl)
    {
        // grass blades spilling over the top edge: a row of soft points, longer here and there, swaying a touch
        float bw = 0.07;
        float bi = floor(x / bw);
        float bf = frac(x / bw) - 0.5;
        float len = 0.1 + 0.12 * PixHash2(float2(bi, seed)) + 0.1 * smoothstep(0.55, 0.9, SrNoise2(float2(x * 0.6, seed)));
        float sway = sin(t * 1.1 + bi * 0.7 + seed) * 0.08;
        float tip = 1.0 - len * (1.0 - abs(bf + sway * (1.0 - y)) * 2.0);
        float edge = max(tip, 1.0 - len * 0.45);
        half inGrass = (half)smoothstep(edge - 0.01, edge + 0.01, y);
        c = lerp(c, c * 0.62h, (half)smoothstep(edge - 0.09, edge - 0.01, y) * (1.0h - inGrass));   // its shadow
        half3 g = NfGrass((half)saturate((y - edge) / max(1.0 - edge, 0.02) * 0.8 + 0.25 + sideLit * 0.25)) * (half)lerp(0.72, 1.0, litK) * tintMax;
        c = lerp(c, g, inGrass);
    }
    else
    {
        float moss = SrNoise2(float2(x * 0.6 + seed * 5.0, y * 2.0 + seed)) - 0.6;
        c = lerp(c, NfGrass(sideLit * 0.6h + 0.2h) * (half)lerp(0.72, 1.0, litK) * tintMax, SrFill(-moss, aa));
    }
    return c;
}

// ---------------------------------------------------------------- the obstacle pillar cap: a red jelly, sleepy eyes

half3 NfObstacle(int block, float3 d, float3 n)
{
    half3 red = NlHex(232, 44, 52);
    if (block == 0) return red * 1.5h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = lerp(red * 1.15h, red * 0.8h, (half)saturate(length(q - float2(-0.15, 0.2)) * 1.6));
    c = lerp(c, half3(1, 0.85h, 0.85h), SrFill(length(q - float2(-0.2, 0.25)) - 0.06, aa) * 0.8h);   // a jelly gleam
    if (!top && !bottom)
    {
        // two sleepy eyes (half-closed lids) and a tiny mouth
        [unroll] for (int k = -1; k <= 1; k += 2)
        {
            float2 e = q - float2(0.16 * k, 0.06);
            float eye = length(e) - 0.08;
            c = lerp(c, NlHex(60, 14, 22), SrFill(eye - 0.02, aa));
            c = lerp(c, NlHex(255, 245, 235), SrFill(eye, aa) * (half)step(e.y, 0.0));
            c = lerp(c, NlHex(40, 10, 16), SrFill(length(e - float2(0.0, -0.035)) - 0.035, aa) * (half)step(e.y, 0.0));
        }
        c = lerp(c, NlHex(60, 14, 22), SrLine(length(q - float2(0.0, -0.12)) - 0.04, 0.012, aa) * (half)step(q.y, -0.12));
    }
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    c = lerp(c, NlHex(80, 20, 30), SrFill(fr - 0.04, aa));
    return c * (top ? 1.0h : bottom ? 0.4h : 0.85h);
}

#endif
