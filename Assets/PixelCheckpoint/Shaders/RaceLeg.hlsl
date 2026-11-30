#ifndef RACE_LEG_INCLUDED
#define RACE_LEG_INCLUDED

// FAST MODE legs (RunnerPowerFX: the power diamond's autopilot and the run-start BOOST). The legs the autopilot drives are
// painted as RACE LEGS over whatever theme the level has - ONE design over the whole leg (leg coordinates from _ToonLeg,
// never per cube), so the player sees the fast stretch coming and knows it is fast time:
//   deck   two gold racing stripes the whole length, a double chevron >> racing ahead along the middle, a black-and-white
//          checkered finish line across the leg's far end
//   sides  a hot orange-to-gold band with white speed streaks streaming back along the whole leg, ink top and foot
//   column (a vertical leg) the same band with the streaks running down it
// RunnerPowerFX writes _RaceLegs = (first driven leg serial, last driven leg serial, amount 0..1, time); zero = off.

float4 _RaceLegs;

half3 RaceHex(float r, float g, float b) { return SrLin(half3(r, g, b) / 255.0h); }

half RaceAt(float4 leg)
{
    if (_RaceLegs.z < 0.001 || leg.w < 0.5) return 0.0h;
    float s = floor(leg.z + 0.5);
    return (s >= _RaceLegs.x - 0.5 && s <= _RaceLegs.y + 0.5) ? (half)_RaceLegs.z : 0.0h;
}

half3 RaceLeg(half3 col, float3 posOS, float3 nOS, float3 nWS, float3 wp, float4 leg, half tintMax)
{
    float L = max(leg.y, 1.0);
    float u = leg.x + posOS.z;                 // along the leg; the runner runs toward +u
    float t = _RaceLegs.w;
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float lat = dot(posOS, latOS) + 0.5;
    float v = dot(posOS, upOS) + 0.5;
    float3 camR = UNITY_MATRIX_V[0].xyz;
    half sideLit = (half)smoothstep(-0.3, 0.3, -dot(nWS, camR));
    half3 hot = RaceHex(255, 104, 24), gold = RaceHex(255, 210, 52), white = RaceHex(255, 252, 240), ink = RaceHex(24, 16, 22);
    half3 c = col;

    if (nWS.y > 0.6 && lvl && !cap)
    {
        float m = abs(lat - 0.5);
        // racing stripes, inked
        c = lerp(c, ink, SrFill(abs(m - 0.31) - 0.075, aa));
        c = lerp(c, gold, SrFill(abs(m - 0.31) - 0.052, aa));
        // >> chevrons sliding forward along the middle
        float cu = frac((u - t * 5.0) / 1.5) * 1.5 - 0.75;
        float arm = 0.17 - m * 0.85;
        float ch = min(abs(cu - arm), abs(cu - arm + 0.24)) - 0.055;
        half chev = SrFill(ch, aa) * (half)step(m, 0.19);
        c = lerp(c, ink, SrFill(ch - 0.022, aa) * (half)step(m, 0.21));
        c = lerp(c, white, chev);
        // checkered finish across the far end
        float fu = u - (L - 0.8);
        if (fu > 0.0)
        {
            float2 g = floor(float2(lat * 4.0, fu / 0.4));
            half chk = (half)step(0.5, frac((g.x + g.y) * 0.5));
            c = lerp(white, ink, chk);
            c = lerp(c, ink, SrFill(abs(fu) - 0.03, aa));
        }
        c *= tintMax;
    }
    else if (abs(nWS.y) <= 0.6 && !cap)
    {
        // a hot band; speed streaks streaming back along the whole leg (down a column)
        float across = lvl ? v : ((an.x > 0.5 ? posOS.y : posOS.x) + 0.5);
        float x = u;
        half3 band = lerp(hot, gold, (half)smoothstep(0.15, 0.85, lvl ? v : 0.5));
        c = band * lerp(0.72h, 1.0h, sideLit);
        [unroll] for (int k = 0; k < 3; k++)
        {
            float yy = lvl ? 0.28 + 0.2 * k : 0.25 + 0.25 * k;
            float coord = across;
            float dash = frac((x + t * (7.0 + 2.0 * k) + k * 0.37) / (1.3 + 0.5 * k));
            half streak = SrLine(coord - yy, 0.02, aa) * (half)step(dash, 0.5) * (half)smoothstep(0.0, 0.12, dash);
            c = lerp(c, white, streak);
        }
        if (lvl)
        {
            c = lerp(c, ink, SrFill(0.958 - v, aa));
            c = lerp(c, ink, SrFill(v - 0.04, aa));
        }
        c *= tintMax;
    }
    else if (cap)
    {
        // the leg's end caps: checkered
        float2 g = floor((posOS.xy + 0.5) * 4.0);
        c = lerp(white, ink, (half)step(0.5, frac((g.x + g.y) * 0.5))) * tintMax;
    }
    return c;
}

#endif
