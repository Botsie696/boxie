#ifndef UW_CP_LEG_INCLUDED
#define UW_CP_LEG_INCLUDED

// "Atlantis" legs (3.12, design 14 - NeonLeg.hlsl hands L == 14 here). The leg keeps checkpoint 2's flat-face shading
// (the look copies Crimson's shadow / edge / seam / grain / softness and re-hues its colours to sand + coral, luminance
// kept, so the edges read with the same depth); `col` arrives already shaded and is dressed as a reef, ONE growth over the
// whole leg in leg coordinates (never per cube):
//   deck   the surface light's caustics dancing over the sand, coral and sea grass creeping in from both rims, now and
//          then a starfish or a shell - the middle stays clear for the runner
//   sides  a crust of coral along the top edge (scalloped, every colour of the reef), barnacles, the caustics fainter
//   vertical legs  coral climbing the column
// AtlantisController hangs kelp ribbons under the legs as geometry.
// The obstacle cap (red = danger) is a red sea mine: rivets, a yellow hazard band, horns.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/AtlantisCheckpoint/Shaders/UwCommon.hlsl"

// A five-armed starfish (q centred, r = size).
float UwStar(float2 q, float r, float rot)
{
    float a = atan2(q.y, q.x) + rot;
    float arm = 0.45 + 0.55 * pow(abs(cos(a * 2.5)), 3.0);
    return length(q) - r * arm;
}

half3 UwLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
    float t = _UwTime.x;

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
    half litMul = lerp(0.7h, 1.0h, saturate(PixLum(col) / lumMax)) * tintMax;   // reef growth takes the block's light

    half3 c = col;
    if (nWS.y > 0.6)
    {
        float x = lvl && !cap ? u : posOS.x + 0.5 + serial;
        float yy = lvl && !cap ? lat : posOS.y + 0.5;
        float2 p = float2(x, yy);
        // the surface light dancing on the sand (world space, so it runs on across legs and moves with the water)
        float cs = UwCaustic(wp.xz * 0.16 + float2(0.0, t * 0.01), t * 0.45);
        c += NlHex(150, 236, 255) * (half)cs * 0.22h * tintMax;
        // reef creeping in from both rims: sea grass first, coral knobs on it; the middle stays clear
        float g = SrNoise2(float2(x * 1.6 + serial * 3.1, yy * 3.0));
        float rim = min(yy, 1.0 - yy);
        float gd = rim - (0.04 + 0.12 * g) + 0.03 * abs(sin(x * 21.0 + g * 9.0));
        c = lerp(c, c * 0.7h, SrFill(gd - 0.04, aa) * 0.6h);
        c = lerp(c, UwWeed(p * 1.4 + serial, 0.75h) * litMul, SrFill(gd, aa));
        float2 kc = p / 0.17;
        float2 ki = floor(kc);
        float kh = PixHash2(ki + serial * 1.3);
        float2 kq = (frac(kc) - 0.5 - (float2(PixHash2(ki + 2.1), PixHash2(ki + 5.7)) - 0.5) * 0.5) * 0.17;
        float knob = length(kq) - 0.04;
        half onWeed = SrFill(gd + 0.025, aa) * (kh > 0.55 ? 1.0h : 0.0h);
        c = lerp(c, UwCoral(kh * 3.7) * 0.45h * litMul, SrFill(knob - 0.012, aa) * onWeed);
        c = lerp(c, UwCoral(kh * 3.7) * litMul, SrFill(knob, aa) * onWeed);
        // a starfish or a shell, rarely, inside the rim band
        float2 sc = float2(x / 2.3, 0.0);
        float si = floor(sc.x);
        float sh = PixHash2(float2(si, serial + 8.0));
        if (sh > 0.62)
        {
            float side = sh > 0.81 ? 0.16 : 0.84;
            float2 sq = float2((frac(sc.x) - 0.5) * 2.3, yy - side);
            if (sh > 0.74)
            {
                float st = UwStar(sq, 0.085, sh * 9.0);
                c = lerp(c, NlHex(120, 40, 30) * tintMax, SrFill(st - 0.012, aa));
                c = lerp(c, lerp(NlHex(255, 140, 70), NlHex(255, 196, 120), (half)saturate(0.5 - length(sq) * 4.0)) * litMul, SrFill(st, aa));
            }
            else
            {
                float shell = SrEllipse(sq, float2(0.07, 0.055));
                c = lerp(c, NlHex(120, 80, 70) * tintMax, SrFill(shell - 0.01, aa));
                half3 sc2 = lerp(NlHex(255, 226, 210), NlHex(240, 160, 160), (half)step(0.5, frac(atan2(sq.y + 0.06, sq.x) * 2.2)));
                c = lerp(c, sc2 * litMul, SrFill(shell, aa));
            }
        }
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

    // faint caustics on the walls too (stretched, as light falling across a vertical face)
    float cw = UwCaustic(float2(dot(wp.xz, float2(0.7, 0.7)) * 0.16, wp.y * 0.1) + seed, t * 0.4);
    c += NlHex(140, 226, 255) * (half)cw * 0.08h * tintMax * (half)saturate(y);

    float cover, edge = 0.86;
    if (lvl)
    {
        // a crust of coral along the top edge, scalloped, deeper in places
        float deep = SrNoise2(float2(x * 0.8 + seed * 7.0, seed));
        edge = 0.86 - 0.32 * deep * deep - 0.07 * sqrt(saturate(1.0 - pow((frac(x / 0.42) - 0.5) * 2.0, 2.0)));
        cover = y - edge;
    }
    else
    {
        cover = SrNoise2(float2(x * 0.5 + seed * 5.0, y * 2.2 + seed)) - 0.56;
    }
    c = lerp(c, c * 0.6h, (half)smoothstep(-0.09, -0.01, cover));    // the crust's shadow on the block
    half inCrust = SrFill(-cover, aa);
    // the crust is made of round coral heads in the reef colours, each with a lit top and dark polyps
    // one coral colour per stretch of ~2 cubes (never confetti), sea grass between the stretches
    float stretch = floor(x / 2.1 + SrNoise2(float2(x * 0.4, seed)) * 0.6);
    float hh = PixHash2(float2(stretch, seed * 2.0 + 1.0));
    half3 head = UwCoral(hh * 3.7 + 0.03);
    // rounded coral heads along the stretch: lit tops, a darker underside
    float2 hc = float2(x / 0.42, 0.0);
    float hq = (frac(hc.x) - 0.5) * 0.42;
    float hump = sqrt(saturate(1.0 - (hq * hq) / (0.21 * 0.21)));
    head *= (half)(0.7 + 0.45 * saturate((y - (edge - 0.1)) * 6.0 + hump * 0.4)) * (sideLit * 0.35h + 0.65h);
    half3 crust = lerp(UwWeed(p * 2.0 + seed, sideLit * 0.7h), head, (half)step(0.28, hh));
    c = lerp(c, crust * litMul, inCrust);
    // barnacles dotted below the crust
    float2 bc = p / 0.11;
    float2 bi = floor(bc);
    float bh = PixHash2(bi + seed * 5.0);
    float2 bq = (frac(bc) - 0.5 - (float2(PixHash2(bi + 1.3), PixHash2(bi + 7.9)) - 0.5) * 0.4) * 0.11;
    half barn = SrFill(length(bq) - 0.022, aa) * (bh > 0.9 ? 1.0h : 0.0h) * (1.0h - inCrust);
    c = lerp(c, NlHex(226, 216, 196) * litMul * 0.85h, barn);
    c = lerp(c, NlHex(60, 50, 60) * tintMax, SrFill(length(bq) - 0.008, aa) * barn);
    return c;
}

// ---------------------------------------------------------------- the obstacle pillar cap: a red sea mine

half3 UwObstacle(int block, float3 d, float3 n)
{
    half3 red = NlHex(230, 36, 40);
    if (block == 0) return red * 1.5h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = red * (half)(0.9 + 0.2 * saturate(0.5 - length(q - float2(-0.15, 0.15))));
    // the yellow hazard band round the middle
    c = lerp(c, NlHex(255, 210, 60), SrFill(abs(q.y) - 0.07, aa) * (top || bottom ? 0.0h : 1.0h));
    c = lerp(c, NlHex(40, 24, 30), SrFill(abs(frac((q.x + q.y) * 6.0) - 0.5) - 0.18, aa * 6.0) * SrFill(abs(q.y) - 0.07, aa) * (top || bottom ? 0.0h : 1.0h));
    // rivets in the corners and a horn in the middle of the face
    float2 rq = abs(q) - 0.36;
    c = lerp(c, NlHex(255, 200, 190), SrFill(length(rq) - 0.035, aa));
    float horn = length(q) - 0.11;
    c = lerp(c, NlHex(70, 22, 26), SrFill(horn, aa) * (top ? 1.0h : 0.0h));
    c = lerp(c, NlHex(255, 230, 150), SrFill(length(q) - 0.05, aa) * (top ? 1.0h : 0.0h));
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    c = lerp(c, NlHex(70, 22, 26), SrFill(fr - 0.04, aa));
    return c * (top ? 1.0h : bottom ? 0.4h : 0.82h);
}

#endif
