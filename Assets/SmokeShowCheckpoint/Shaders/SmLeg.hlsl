#ifndef SM_CP_LEG_INCLUDED
#define SM_CP_LEG_INCLUDED

// "Smoke Show" legs (3.15, design 20 - NeonLeg.hlsl hands L == 20 here): every leg is a piece of a DRIFT TRACK, flat comic
// colour with ink on the edges, over checkpoint 2's leg shading (the depth on the edges the user likes) re-hued by
// SmokeShowBuilder: dark asphalt deck, a white drift wall on the lit side, M navy in the shade. Dressed ONCE over the whole
// leg in leg coordinates (u along the leg, never per cube):
//   deck    asphalt with grain, TANDEM DRIFT skid marks (two black tyre lines weaving along the leg, broken here and there),
//           a faint haze of tyre smoke, white edge lines, M kerbs at the leg's ends (light blue / dark blue / white blocks,
//           a raised lip), and on some legs painted chevrons pointing along, or a chequered start strip
//   sides   one of three walls, the whole leg long: a WHITE DRIFT WALL with black tyre scuffs and an M-stripe band (light
//           blue, dark blue, navy), a NAVY WALL with white speed slashes and a light-blue line, or a TYRE BARRIER (rows of
//           tyres, painted light blue / white); a silver armco rail on posts along the top, a dark kick plate at the foot
//   ends    a chequered plate
//   vertical legs  a column of stacked tyres with painted sidewalls
// No red on a leg (red = danger is the obstacles').

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/SmokeShowCheckpoint/Shaders/SmCommon.hlsl"

half3 SmLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
    half3 ink = SmInk() * tintMax;
    float t = _Time.y;

    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 legW = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
    bool hasLeg = leg.w > 0.5;
    float L = hasLeg ? max(leg.y, 1.0) : 6.0;
    float u = hasLeg ? leg.x + posOS.z : frac((dot(origin, legW) + posOS.z) / 6.0) * 6.0;
    float3 lateral = origin - legW * dot(origin, legW);
    float serial = hasLeg ? floor(leg.z + 0.5) : floor(frac(dot(round(lateral * 2.0), float3(0.173, 0.311, 0.071))) * 977.0);
    float h1 = NlHash1(serial * 0.71 + 3.0), h2 = NlHash1(serial * 1.37 + 9.0), h3 = NlHash1(serial * 2.11 + 1.0);

    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float v = dot(posOS, upOS) + 0.5;
    float lat = dot(posOS, latOS) + 0.5;
    float endD = hasLeg && lvl ? min(u, L - u) : 9.0;

    float3 camR = UNITY_MATRIX_V[0].xyz;
    half sideLit = (half)smoothstep(-0.3, 0.3, -dot(nWS, camR));
    bool flip = dot(legW, camR) < 0.0;

    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half litK = saturate(PixLum(col) / lumMax);
    half3 c = col;
    half shade = (half)lerp(0.82, 1.0, litK);
    half3 white = SmWhite() * tintMax * shade;
    half3 lightB = SmLight() * tintMax * shade;
    half3 darkB = SmDark() * tintMax * shade;
    half3 navy = SmNavy() * tintMax;

    // =============================================================== the deck: the drift track
    if (nWS.y > 0.6)
    {
        float x = lvl && !cap ? u : posOS.x + 0.5 + serial * 0.37;
        float yy = lvl && !cap ? lat : posOS.y + 0.5;
        float rim = min(yy, 1.0 - yy);
        c *= (half)(0.93 + 0.12 * SrNoise2(float2(x * 7.0, yy * 7.0) + serial));
        // tandem drift skid marks: two tyre lines weaving along the leg, a second pair on some legs, broken in places
        [unroll] for (int k = 0; k < 2; k++)
        {
            if (k == 1 && h2 < 0.45) continue;
            float ph = serial * 1.9 + k * 2.4;
            float centre = 0.5 + (0.2 - 0.06 * k) * sin(x * (0.55 + 0.2 * h3) + ph);
            float gap = 0.11 + 0.02 * sin(x * 1.3 + ph);
            float dm = min(abs(yy - centre - gap), abs(yy - centre + gap));
            half mark = (half)(1.0 - smoothstep(0.02, 0.05, dm));
            half brk = (half)smoothstep(0.25, 0.45, SrNoise2(float2(x * 0.8 + k * 7.0, serial)));
            c = lerp(c, c * 0.42h, mark * brk * (0.75h - 0.2h * k));
        }
        // a haze of tyre smoke settling on the track
        half haze = (half)(smoothstep(0.55, 0.85, SrNoise2(float2(x * 0.45 - t * 0.05, yy * 1.3 + serial))) * 0.22);
        c = lerp(c, NlHex(200, 224, 246) * tintMax, haze);
        if (lvl && !cap && hasLeg && L >= 3.0)
        {
            float mid = L * 0.5;
            if (h1 < 0.22)
            {
                // painted chevrons along the centre, light blue, pointing the way the runner goes
                float cx = frac((x - mid) / 0.55);
                float cy = abs(yy - 0.5);
                float chev = abs(cx - 0.5 - cy * 0.8) - 0.09;
                half on = SrFill(chev * 0.55, aa) * (half)step(cy, 0.2) * (half)step(abs(x - mid), L * 0.32);
                c = lerp(c, lightB, on * 0.85h);
            }
            else if (h1 < 0.36)
            {
                // a chequered start strip across the leg
                float cq = (x - (mid - 0.2)) / 0.1;
                if (cq > 0.0 && cq < 4.0)
                {
                    half chk = (half)fmod(floor(cq) + floor(yy / 0.1), 2.0);
                    c = lerp(white, navy, chk);
                }
            }
        }
        c = lerp(c, white, SrFill(abs(rim - 0.1) - 0.015, aa));
        // M kerbs at the leg's ends (the corners): light blue / dark blue / white blocks with a raised lip
        if (lvl && !cap && hasLeg)
        {
            half kerbZone = SrFill(endD - 0.8, aa) * SrFill(rim - 0.09, aa);
            float kb = frac((x + serial * 0.1) / 0.36);
            half3 kc = kb < 0.333 ? lightB : kb < 0.667 ? darkB : white;
            kc = lerp(kc, kc * 0.72h, SrLine(rim - 0.045, 0.004, aa));
            c = lerp(c, kc, kerbZone);
        }
        else
        {
            float kb = frac(x / 0.36);
            c = lerp(c, kb < 0.333 ? lightB : kb < 0.667 ? darkB : white, SrFill(rim - 0.07, aa));
        }
        c = lerp(c, ink, SrFill(rim - 0.016, aa));
        if (lvl && !cap && hasLeg) c = lerp(c, ink, SrFill(endD - 0.016, aa));
        return c;
    }
    if (nWS.y < -0.6) return col * 0.5h;

    // =============================================================== a vertical leg: a column of stacked tyres
    if (!lvl)
    {
        float a = 0.5, hb = 0.0;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        float fe = min(a, 1.0 - a);
        float tq = frac(hb / 0.34);
        float ti = floor(hb / 0.34);
        half3 rub = NlHex(30, 32, 40) * tintMax * (half)lerp(0.8, 1.15, smoothstep(0.0, 0.5, 1.0 - abs(a - 0.35) * 2.0));
        c = rub;
        // tread grooves, the painted sidewall band (light blue / white by turns)
        c = lerp(c, rub * 0.6h, (half)step(0.5, frac(a * 14.0 + ti * 0.5)) * 0.35h);
        half band = SrFill(abs(tq - 0.5) - 0.17, aa / 0.34);
        c = lerp(c, fmod(ti + serial, 2.0) < 1.0 ? lightB : white, band);
        // the gap between tyres + the ink
        c = lerp(c, ink, SrLine(min(tq, 1.0 - tq) * 0.34, 0.012, aa));
        c = lerp(c, ink, SrFill(fe - 0.016, aa));
        return c * (half)lerp(0.86, 1.0, sideLit);
    }

    // =============================================================== the leg's end: a chequered plate
    if (cap)
    {
        float2 q = float2(lat - 0.5, v - 0.5);
        float fr = 0.5 - max(abs(q.x), abs(q.y));
        half chk = (half)fmod(floor((q.x + 0.5) / 0.2) + floor((q.y + 0.5) / 0.2), 2.0);
        c = lerp(white, navy, chk);
        c = lerp(c, col * 0.8h, SrFill(fr - 0.08, aa));
        c = lerp(c, ink, SrFill(fr - 0.02, aa));
        return c;
    }

    // =============================================================== a level leg's side: the wall
    float x = flip ? L - u : u;              // reads left to right on screen
    float y = v;
    int kind = (int)floor(h3 * 3.0);
    if (kind == 0)
    {
        // a white drift wall: tyre scuffs where the cars kissed it, the M-stripe band along its middle
        c = lerp(col, white, 0.35h) * (half)lerp(0.9, 1.0, smoothstep(0.0, 0.6, y));
        float sc = SrNoise2(float2(x * 2.2 + serial, y * 3.0));
        float streak = abs(frac(x * 1.6 - y * 0.9 + serial * 0.3) - 0.5);
        half scuff = (half)(smoothstep(0.62, 0.8, sc) * smoothstep(0.18, 0.05, streak) * step(y, 0.7));
        c = lerp(c, NlHex(40, 40, 48) * tintMax, scuff * 0.6h);
        half b1 = SrFill(abs(y - 0.58) - 0.045, aa), b2 = SrFill(abs(y - 0.48) - 0.045, aa), b3 = SrFill(abs(y - 0.38) - 0.045, aa);
        c = lerp(c, lightB, b1);
        c = lerp(c, darkB, b2);
        c = lerp(c, navy * 1.6h, b3);
    }
    else if (kind == 1)
    {
        // a navy wall with white speed slashes and a light-blue line
        c = lerp(col, navy * 1.5h, 0.55h) * (half)lerp(0.85, 1.0, smoothstep(0.0, 0.6, y));
        float s = frac((x + y * 0.5) / 0.7 + serial * 0.13);
        half slash = SrFill(abs(s - 0.5) - 0.06, aa / 0.7) * (half)step(0.28, y) * (half)step(y, 0.66) * (half)step(0.5, NlHash1(floor((x + y * 0.5) / 0.7) + serial));
        c = lerp(c, white, slash * 0.9h);
        c = lerp(c, lightB, SrFill(abs(y - 0.24) - 0.025, aa));
    }
    else
    {
        // a tyre barrier: rows of tyres, painted sidewalls
        float tx = frac(x / 0.34 + fmod(floor(y / 0.25), 2.0) * 0.5);
        float ty = frac(y / 0.25);
        float2 tq = float2((tx - 0.5) * 0.34, (ty - 0.5) * 0.25);
        float r = length(tq * float2(1.0, 1.3));
        half3 rub = NlHex(30, 32, 40) * tintMax * shade;
        c = lerp(col * 0.4h, rub, SrFill(r - 0.13, aa));
        half sw = SrFill(abs(r - 0.085) - 0.025, aa);
        c = lerp(c, fmod(floor(x / 0.34) + floor(y / 0.25), 3.0) < 1.0 ? white : lightB, sw);
        c = lerp(c, NlHex(10, 12, 20) * tintMax, SrFill(r - 0.045, aa));
        c = lerp(c, ink, SrLine(r - 0.13, 0.006, aa) * 0.8h);
    }
    // the armco rail along the top on posts, the kick plate at the foot
    if (y > 0.74)
    {
        float px = frac((x + serial * 0.07) / 0.9) * 0.9;
        c = lerp(c, NlHex(70, 76, 92) * tintMax, SrFill(abs(px - 0.45) - 0.03, aa) * (half)step(y, 0.95));
        half rail = SrFill(abs(y - 0.85) - 0.06, aa);
        half3 steel = lerp(NlHex(150, 160, 178), NlHex(236, 240, 248), (half)(0.5 + 0.5 * cos((y - 0.85) * 52.0))) * tintMax * shade;
        c = lerp(c, steel, rail);
        c = lerp(c, ink, SrLine(abs(y - 0.85) - 0.06, 0.006, aa) * rail);
    }
    c = lerp(c, NlHex(18, 22, 40) * tintMax, SrFill(y - 0.1, aa));
    if (hasLeg)
    {
        c = lerp(c, col * 0.72h, SrFill(endD - 0.08, aa));
        c = lerp(c, (half3)min(col * 1.3h, 1.0h), SrLine(endD - 0.09, 0.008, aa));
        c = lerp(c, ink, SrFill(endD - 0.018, aa));
    }
    c = lerp(c, ink, SrFill(min(y, 1.0 - y) - 0.018, aa));
    return c * (half)lerp(0.9, 1.0, sideLit);
}

// ---------------------------------------------------------------- the obstacle pillar blocks: red, hazard chevrons
half3 SmObstacle(int block, float3 d, float3 n)
{
    half3 red = NlHex(232, 36, 48);
    if (block == 0) return red * 1.5h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = red;
    if (!top && !bottom)
    {
        // white hazard chevrons on a red board
        float ch = abs(frac(q.x * 2.5 + abs(q.y) * 1.6 + _Time.y * 0.4) - 0.5);
        c = lerp(c, NlHex(255, 246, 240), SrFill(ch - 0.14, aa * 2.5) * (half)step(abs(q.y), 0.3));
    }
    else
    {
        // a tyre ring on top
        float r = length(q);
        c = lerp(c, NlHex(30, 30, 36), SrFill(abs(r - 0.3) - 0.1, aa));
        c = lerp(c, NlHex(255, 240, 236), SrLine(r - 0.3, 0.015, aa));
    }
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    c = lerp(c, NlHex(70, 12, 24), SrFill(fr - 0.04, aa));
    return c * (top ? 1.0h : bottom ? 0.4h : 0.85h);
}

#endif
