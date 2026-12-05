#ifndef VG_CP_LEG_INCLUDED
#define VG_CP_LEG_INCLUDED

// "Las Vegas Grand Prix" legs (3.15, design 19 - NeonLeg.hlsl hands L == 19 here): every leg is a piece of the F1 STREET
// CIRCUIT, drawn like the comic panel behind it - flat colour, ink on the edges. The block is checkpoint 2's leg shading
// re-hued by VegasBuilder (dark asphalt on top, barrier white on the lit side, night blue in shade). Dressed ONCE over the
// whole leg in leg coordinates (u along the leg, never per cube):
//   deck    fresh asphalt with grain, a darker rubbered racing line, white edge lines, BLUE / WHITE kerbs at the leg's ends
//           (the corners - never red), and on some legs: the chequered start line with grid slots, a DRS line, a
//           painted LAS VEGAS word, a pit-lane speed line (dashed white)
//   sides   a street-circuit wall: a concrete barrier at the foot (blue / white Tecpro blocks), an LED sponsor board on the
//           web (letters that glow brighter at night: LAS VEGAS, GRAND PRIX, SPEED, DRS, PIT, NEON ...; a chequered
//           band, a colour chase), a catch fence along the top (mesh, posts)
//   ends    a chequered flag plate
//   vertical legs  a lighting / TV TRUSS: two silver chords, triangulated bracing, a floodlight band at the head
// No red on a leg (red = danger is the obstacles').

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/VegasCheckpoint/Shaders/VgCommon.hlsl"

// ---------------------------------------------------------------- board words (letters A = 0 .. Z = 25, -1 none)
static const int kVgWords[60] = {
    11, 0, 18, -1, 21, 4, 6, 0, 18, -1,    // LAS VEGAS
    6, 17, 0, 13, 3, -1, 15, 17, 8, 23,    // GRAND PRIX
    18, 15, 4, 4, 3, -1, -1, -1, -1, -1,   // SPEED
    3, 17, 18, -1, 25, 14, 13, 4, -1, -1,  // DRS ZONE
    13, 4, 14, 13, -1, 13, 8, 6, 7, 19,    // NEON NIGHT
    15, 8, 19, -1, 11, 0, 13, 4, -1, -1    // PIT LANE
};

int VgWordLen(int w)
{
    int n = 0;
    [unroll] for (int i = 0; i < 10; i++) if (kVgWords[w * 10 + i] >= 0) n = i + 1;   // spaces (-1) inside a word count
    return n;
}

// The word in block letters: q in texels (x along, y up from the baseline, 5 rows), 4 texels per letter.
half VgWord(float2 q, int w, float aaT)
{
    int n = VgWordLen(w);
    if (q.x < 0.0 || q.y < 0.0 || q.y >= 5.0 || q.x >= n * 4.0 - 1.0) return 0;
    int i = (int)floor(q.x / 4.0);
    float cx = q.x - i * 4.0;
    if (cx >= 3.0 || i >= n) return 0;
    return VgLetterAt(float2(cx, q.y), kVgWords[w * 10 + min(i, 9)], aaT);
}

// The sponsor board colours (no red): electric blue, magenta, gold, cyan, lime, violet.
half3 VgBoardColour(float h)
{
    int k = (int)floor(frac(h) * 6.0);
    return k == 0 ? NlHex(40, 140, 255) : k == 1 ? NlHex(255, 60, 200) : k == 2 ? NlHex(255, 200, 40)
         : k == 3 ? NlHex(40, 230, 240) : k == 4 ? NlHex(170, 255, 60) : NlHex(150, 90, 255);
}

half3 VgLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
    half3 ink = VgInk() * tintMax;
    half nt = VgNight();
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
    half3 white = NlHex(244, 244, 240) * tintMax * (half)lerp(0.85, 1.0, litK);
    half3 kerbB = NlHex(30, 110, 230) * tintMax * (half)lerp(0.85, 1.0, litK);

    // =============================================================== the deck: the racing surface
    if (nWS.y > 0.6)
    {
        float x = lvl && !cap ? u : posOS.x + 0.5 + serial * 0.37;
        float yy = lvl && !cap ? lat : posOS.y + 0.5;
        float rim = min(yy, 1.0 - yy);
        // asphalt grain, a darker rubbered racing line weaving along the leg
        c *= (half)(0.94 + 0.1 * SrNoise2(float2(x * 7.0, yy * 7.0) + serial));
        float lineY = 0.5 + 0.16 * sin(x * 0.9 + serial * 1.7);
        c = lerp(c, c * 0.8h, (half)(1.0 - smoothstep(0.06, 0.16, abs(yy - lineY))) * 0.7h);
        // the floodlights at night: the deck reads bright (the race is lit)
        c *= (half)(1.0 + nt * 0.25);
        if (lvl && !cap && hasLeg)
        {
            // the start line + grid slots on a few legs, the DRS line or a painted word on others
            float mid = L * 0.5;
            if (h1 < 0.16 && L >= 3.0)
            {
                float cq = (x - (mid - 0.18)) / 0.12;
                if (cq > 0.0 && cq < 3.0)
                {
                    half chk = (half)fmod(floor(cq) + floor(yy / 0.12), 2.0);
                    c = lerp(white, NlHex(20, 20, 24) * tintMax, chk);
                }
                // grid slots: white brackets, staggered, behind the line
                float gx = x - (mid + 0.4);
                if (gx > 0.0 && gx < L * 0.5 - 0.9)
                {
                    float gs = frac(gx / 0.9);
                    float side = floor(gx / 0.9) % 2.0 < 0.5 ? 0.28 : 0.72;
                    float2 bq = float2(gs * 0.9 - 0.15, yy - side);
                    half br = max(SrFill(SrBox(bq, float2(0.015, 0.13)), aa), SrFill(SrBox(bq - float2(-0.05, 0.13), float2(0.06, 0.012)), aa));
                    br = max(br, SrFill(SrBox(bq - float2(-0.05, -0.13), float2(0.06, 0.012)), aa));
                    c = lerp(c, white, br);
                }
            }
            else if (h1 < 0.32 && L >= 3.0)
            {
                // DRS detection line: a white bar across, "DRS" stencilled after it
                c = lerp(c, white, SrFill(abs(x - mid) - 0.03, aa) * (half)step(0.12, rim));
                const float px = 0.06;
                half txt = VgWord(float2((yy - 0.5) / px + 5.5, (x - mid - 0.15) / px), 3, aa / px);
                c = lerp(c, white, txt * (half)step(0.12, rim) * 0.9h);
            }
            else if (h1 < 0.46 && L >= 4.0)
            {
                // a painted word across the track (VEGAS), read from the runner's view
                const float px = 0.07;
                half txt = VgWord(float2((yy - 0.5) / px + 8.5, (x - mid) / px), 0, aa / px);
                c = lerp(c, lerp(white, NlHex(255, 210, 60) * tintMax, (half)step(0.5, h2)), txt * 0.85h);
            }
        }
        // white edge lines
        c = lerp(c, white, SrFill(abs(rim - 0.1) - 0.016, aa));
        // kerbs: the leg's ends are the corners - blue / white blocks, a raised sausage kerb on the inside
        if (lvl && !cap && hasLeg)
        {
            half kerbZone = SrFill(endD - 0.75, aa) * SrFill(rim - 0.09, aa);
            float kb = frac((x + serial * 0.1) / 0.24);
            half3 kc = lerp(kerbB, white, (half)step(0.5, kb));
            kc = lerp(kc, kc * 0.75h, SrLine(rim - 0.045, 0.004, aa));       // the kerb's lip shading
            c = lerp(c, kc, kerbZone);
        }
        else c = lerp(c, lerp(kerbB, white, (half)step(0.5, frac(x / 0.24))), SrFill(rim - 0.07, aa));
        // ink on the rims and the leg's ends
        c = lerp(c, ink, SrFill(rim - 0.016, aa));
        if (lvl && !cap && hasLeg) c = lerp(c, ink, SrFill(endD - 0.016, aa));
        return c;
    }
    if (nWS.y < -0.6) return col * 0.5h;

    half3 boardC = VgBoardColour(h2) * tintMax;

    // =============================================================== a vertical leg: a lighting / TV truss
    if (!lvl)
    {
        float a = 0.5, hb = 0.0;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        c = col * (half)lerp(0.82, 1.0, smoothstep(0.0, 2.0, hb));
        float fe = min(a, 1.0 - a);
        // two silver chords at the edges
        half3 silver = NlHex(214, 220, 230) * tintMax * (half)lerp(0.8, 1.0, litK);
        half chord = SrFill(fe - 0.14, aa);
        c = lerp(c * 0.32h, c, chord);                         // the dark inside of the truss
        c = lerp(c, silver, chord * 0.8h);
        c = lerp(c, ink, SrLine(fe - 0.14, 0.008, aa));
        // triangulated bracing
        if (fe > 0.14)
        {
            float cell = 0.72;
            float2 lq = float2((a - 0.14) / 0.72, frac(hb / cell));
            float dd = abs(lq.x - (frac(hb / cell * 0.5) < 0.5 ? lq.y : 1.0 - lq.y)) * cell;
            dd = min(dd, abs(frac(hb / cell) - 0.02) * cell);
            half bar = SrFill(dd - 0.035, aa);
            c = lerp(c, silver * 0.9h, bar);
            c = lerp(c, ink, SrLine(dd - 0.035, 0.005, aa) * 0.7h);
        }
        // a base plate, a floodlight band at the head (bright at night)
        c = lerp(c, col * 0.6h, SrFill(hb - 0.22, aa));
        half lamp = SrFill(abs(hb - (L - 0.3)) - 0.08, aa) * (half)step(1.5, L);
        c = lerp(c, lerp(NlHex(240, 240, 220) * tintMax, NlHex(255, 250, 230) * (1.0h + nt * 1.5h), nt), lamp);
        c = lerp(c, ink, SrFill(fe - 0.016, aa));
        return c * (half)lerp(0.88, 1.0, sideLit);
    }

    // =============================================================== the leg's end: a chequered flag plate
    if (cap)
    {
        float2 q = float2(lat - 0.5, v - 0.5);
        float fr = 0.5 - max(abs(q.x), abs(q.y));
        float wave = sin(q.x * 9.0 + t * 3.0) * 0.02;
        half chk = (half)fmod(floor((q.x + 0.5) / 0.2) + floor((q.y + wave + 0.5) / 0.2), 2.0);
        c = lerp(white, NlHex(24, 24, 28) * tintMax, chk);
        c = lerp(c, col * 0.8h, SrFill(fr - 0.08, aa));
        c = lerp(c, ink, SrFill(fr - 0.02, aa));
        return c;
    }

    // =============================================================== a level leg's side: the street-circuit wall
    float x = flip ? L - u : u;              // reads left to right on screen
    float y = v;
    c = col * (half)lerp(0.86, 1.0, smoothstep(0.0, 0.5, y));

    // ---- the concrete barrier at the foot: blue / white Tecpro blocks, a dark gap between, a lit top lip
    {
        float bp = 0.5;
        float bx = frac((x + serial * 0.13) / bp);
        half barrier = SrFill(y - 0.26, aa);
        half3 bc = lerp(kerbB, white, (half)step(0.5, frac((x + serial * 0.13) / (bp * 2.0))));
        bc *= (half)lerp(0.88, 1.0, smoothstep(0.0, 0.24, y));
        bc = lerp(bc, bc * 0.55h, SrLine(min(bx, 1.0 - bx) * bp, 0.012, aa));
        c = lerp(c, bc, barrier);
        c = lerp(c, (half3)min(c * 1.25h + 0.05h, 1.0h), SrLine(y - 0.255, 0.008, aa));
        c = lerp(c, ink, SrLine(y - 0.27, 0.007, aa));
    }

    // ---- the LED sponsor board on the web
    bool web = y > 0.3 && y < 0.72;
    if (web)
    {
        half3 dark = NlHex(16, 18, 30) * tintMax;
        float by = (y - 0.51) / 0.21;               // -1..1 across the board
        c = dark;
        int kind = (int)floor(h3 * 4.0);
        half glow = 1.0h + nt * 0.9h;
        if (kind <= 1)
        {
            // scrolling words in the board colour
            int w = kind == 0 ? (int)floor(h1 * 6.0) % 6 : (int)floor(h2 * 6.0) % 6;
            int n = VgWordLen(w);
            const float px = 0.06;
            float wl = (n * 4.0 - 1.0) * px;
            float period = wl + 0.5;
            float xr = fmod(fmod(x - t * 0.35 * (kind == 0 ? 1.0 : 0.6), period) + period, period);
            half txt = VgWord(float2(xr / px, (y - 0.51) / px + 2.5), w, aa / px);
            c = lerp(c, boardC * glow, txt);
            // LED pixel grid (fine)
            c *= (half)(0.9 + 0.1 * step(0.25, frac(x / 0.02)) * step(0.25, frac(y / 0.02)));
        }
        else if (kind == 2)
        {
            // a chequered band with the board colour stripe
            half chk = (half)fmod(floor(x / 0.09) + floor((y - 0.3) / 0.09), 2.0);
            c = lerp(NlHex(236, 236, 232) * tintMax, NlHex(22, 22, 26) * tintMax, chk);
            c = lerp(c, boardC * glow, SrFill(abs(by) - 0.18, aa / 0.21));
        }
        else
        {
            // a colour chase: bars that run along the board (the Strip's neon)
            float ph = frac(x * 1.6 - t * 0.8 + h1);
            half3 hc = VgHue(frac(x * 0.08 + t * 0.05 + h2)) * tintMax;
            c = lerp(dark, hc * glow, (half)step(0.55, ph) * SrFill(abs(by) - 0.55, aa / 0.21));
            c = lerp(c, boardC * glow, SrFill(abs(abs(by) - 0.8) - 0.06, aa / 0.21));
        }
        c = lerp(c, ink, SrLine(min(y - 0.3, 0.72 - y), 0.008, aa));
    }

    // ---- the catch fence along the top: posts, a mesh, a top cable
    if (y >= 0.72)
    {
        half3 sky = c * 0.75h;
        float fx = frac((x + serial * 0.07) / 0.06), fy = frac((y + x) / 0.06), fz = frac((y - x) / 0.06);
        half mesh = max(SrFill(min(fy, 1.0 - fy) * 0.06 - 0.004, aa), SrFill(min(fz, 1.0 - fz) * 0.06 - 0.004, aa));
        c = lerp(sky, NlHex(200, 206, 214) * tintMax, mesh * 0.6h);
        float px2 = frac((x + serial * 0.07) / 0.8) * 0.8;
        half post = SrFill(abs(px2 - 0.4) - 0.025, aa);
        c = lerp(c, NlHex(220, 224, 232) * tintMax * (half)lerp(0.8, 1.0, litK), post);
        c = lerp(c, NlHex(220, 224, 232) * tintMax, SrFill(abs(y - 0.95) - 0.012, aa));
    }

    // the leg's ends: a post (lit edge + shadow), ink outline all round the side
    if (hasLeg)
    {
        c = lerp(c, col * 0.72h, SrFill(endD - 0.08, aa));
        c = lerp(c, (half3)min(col * 1.3h, 1.0h), SrLine(endD - 0.09, 0.008, aa));
        c = lerp(c, ink, SrFill(endD - 0.018, aa));
    }
    c = lerp(c, ink, SrFill(min(y, 1.0 - y) - 0.018, aa));
    return c;
}

// ---------------------------------------------------------------- the obstacle pillar cap: red, the five start lights

half3 VgObstacle(int block, float3 d, float3 n)
{
    half3 red = NlHex(232, 40, 52);
    if (block == 0) return red * 1.5h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float2 q = uv - 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = red;
    if (!top && !bottom)
    {
        // a black gantry panel with five red start lights, blinking one after another
        float panel = SrBox(q - float2(0.0, 0.05), float2(0.42, 0.15));
        c = lerp(c, NlHex(20, 18, 24), SrFill(panel, aa));
        float on = fmod(floor(_Time.y * 2.0), 7.0);
        [unroll] for (int i = 0; i < 5; i++)
        {
            float2 lq = q - float2((i - 2.0) * 0.16, 0.05);
            half lit = (half)step(i + 0.5, on);
            c = lerp(c, lerp(NlHex(90, 14, 20), NlHex(255, 70, 70) * 1.6h, lit), SrFill(length(lq) - 0.06, aa));
        }
        c = lerp(c, NlHex(255, 246, 240), SrLine(panel, 0.012, aa));
    }
    else
    {
        c = lerp(c, NlHex(255, 240, 236), (half)step(0.5, frac((q.x + q.y) * 3.0)) * 0.85h);
    }
    float fr = 0.5 - max(abs(q.x), abs(q.y));
    c = lerp(c, NlHex(70, 12, 24), SrFill(fr - 0.04, aa));
    return c * (top ? 1.0h : bottom ? 0.4h : 0.85h);
}

#endif
