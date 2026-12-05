#ifndef CH_CP_LEG_INCLUDED
#define CH_CP_LEG_INCLUDED

// "Chicago" legs (3.12, design 18 - NeonLeg.hlsl hands L == 18 here): the ELEVATED "L" RAILWAY, drawn like the comic panel
// behind it - flat colour, bold navy ink on every edge (the legs read first against the busy city, and belong to it).
// The block is checkpoint 2's leg shading (the depth on the edges the user likes) re-hued by ChicagoBuilder.LRailLegs:
// a pale concrete deck on top, "L green" steel on the lit side, deep green-teal in shade. Dressed ONCE over the whole leg
// in leg coordinates (u along the leg, never per cube):
//   deck    timber ties on their own spacing, two steel running rails (a strong line along the leg - it points the way),
//           a guard rail tread at both rims, station platforms at the leg's ends (planks + a yellow tactile edge), ink rims
//   girder  a RIVETED PLATE GIRDER: top and bottom flanges with rivet rows, stiffener angles on their own spacing (each with
//           its shadow = depth), a stripe in the leg's CTA line colour (brown / green / blue / pink / purple - never red),
//           and on most legs one feature centred on the leg: a CTA station sign (white letters on a dark board: STATE,
//           LAKE, CLARK, WELLS, WABASH ...), a Chicago flag banner, or the open LATTICE girder of the Loop
//   ends    a riveted end plate with a lattice X
//   vertical legs  an L support column: two riveted channels, lattice bars between, batten plates, a base plate
// No red on a leg (red = danger is the obstacles').

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/ChicagoCheckpoint/Shaders/ChCommon.hlsl"

// ---------------------------------------------------------------- station words (letters A = 0 .. Z = 25, -1 none)
static const int kChWords[56] = {
    11, 14, 14, 15, -1, -1, -1,       // LOOP
    18, 19, 0, 19, 4, -1, -1,         // STATE
    11, 0, 10, 4, -1, -1, -1,         // LAKE
    2, 11, 0, 17, 10, -1, -1,         // CLARK
    22, 4, 11, 11, 18, -1, -1,        // WELLS
    22, 0, 1, 0, 18, 7, -1,           // WABASH
    2, 7, 8, 2, 0, 6, 14,             // CHICAGO
    16, 20, 8, 13, 2, 24, -1          // QUINCY
};

int ChWordLen(int w)
{
    int n = 0;
    [unroll] for (int i = 0; i < 7; i++) n += kChWords[w * 7 + i] >= 0 ? 1 : 0;
    return n;
}

// The word in white block letters: q in texels (x along, y up from the baseline, 5 rows), 4 texels per letter.
half ChWord(float2 q, int w, float aaT)
{
    int n = ChWordLen(w);
    if (q.x < 0.0 || q.y < 0.0 || q.y >= 5.0 || q.x >= n * 4.0 - 1.0) return 0;
    int2 c = int2((int)floor(q.x), (int)floor(q.y));
    int i = c.x / 4;
    int cx = c.x - i * 4;
    if (cx > 2 || i >= n) return 0;
    int ch = kChWords[w * 7 + i];
    int row = 4 - c.y;
    int bit = row * 3 + (2 - cx);
    half lit = (half)((kNlFont[ch] >> bit) & 1);
    float2 f = frac(q) - 0.5;
    return lit * SrFill(SrBox(f, float2(0.46, 0.46)), aaT);
}

// The CTA line colours the legs wear (no Red Line - red is danger): brown, green, blue, pink, purple, orange-gold.
half3 ChLineColour(float h)
{
    int k = (int)floor(h * 6.0);
    return k == 0 ? NlHex(118, 74, 46) : k == 1 ? NlHex(40, 150, 84) : k == 2 ? NlHex(40, 160, 220)
         : k == 3 ? NlHex(226, 126, 166) : k == 4 ? NlHex(96, 60, 160) : NlHex(240, 170, 40);
}

// A rivet at q (units): a small dome - lit on top, shaded below, an ink dot edge.
half3 ChRivet(half3 c, float2 q, float r, float aa)
{
    float d = length(q) - r;
    half m = SrFill(d, aa);
    half3 dome = lerp(c * 0.7h, (half3)min(c * 1.45h + 0.05h, 1.0h), (half)saturate(0.5 + q.y / r * 0.7));
    return lerp(c, dome, m);
}

half3 ChLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
    half3 ink = ChInk() * tintMax;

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

    // =============================================================== the deck: ties, rails, rims, station platforms
    if (nWS.y > 0.6)
    {
        float x = lvl && !cap ? u : posOS.x + 0.5 + serial * 0.37;
        float yy = lvl && !cap ? lat : posOS.y + 0.5;
        float rim = min(yy, 1.0 - yy);
        c *= (half)(0.97 + 0.05 * SrNoise2(float2(x * 1.3, yy * 2.0) + serial));      // weathered concrete
        bool station = lvl && !cap && hasLeg && endD < 0.9 && L > 3.0;
        if (station)
        {
            // a CTA platform: pale planks across, a yellow tactile strip with bumps along both rims
            float pk = frac(x / 0.22 + serial * 0.3);
            c = lerp(c * 1.04h, c * 0.86h, SrLine(pk - 0.5, 0.05, aa / 0.22));
            half strip = SrFill(abs(rim - 0.1) - 0.045, aa);
            half3 yel = NlHex(244, 196, 52) * tintMax * (half)lerp(0.85, 1.0, litK);
            float2 bq = frac(float2(x, yy) / 0.045) - 0.5;
            yel = lerp(yel, yel * 0.78h, SrFill(length(bq) - 0.22, aa / 0.045));
            c = lerp(c, yel, strip);
            c = lerp(c, ink, SrLine(endD - 0.9, 0.008, aa) * (half)step(0.06, rim) * 0.6h);   // where the platform ends
        }
        else
        {
            // timber ties on their own spacing, a little uneven, between the rims
            const float tp = 0.42;
            float tj = (x + serial * 0.17) / tp;
            float ti = floor(tj);
            float tf = frac(tj) * tp - tp * 0.5 + (NlHash(float2(ti, serial)) - 0.5) * 0.04;
            half tie = SrFill(abs(tf) - 0.07, aa) * SrFill(abs(yy - 0.5) - 0.38, aa);
            // weathered grey timber (a warm brown read as red after the grade - red is the danger colour)
            half3 wood = lerp(NlHex(98, 92, 86), NlHex(128, 120, 108), (half)NlHash(float2(ti, serial + 3.0))) * tintMax * (half)lerp(0.8, 1.0, litK);
            wood *= (half)(0.92 + 0.12 * step(0.5, frac(yy * 11.0 + NlHash(float2(ti, 1.0)) * 3.0)));   // grain
            c = lerp(c, c * 0.78h, SrFill(abs(tf + 0.03) - 0.075, aa) * SrFill(abs(yy - 0.5) - 0.38, aa) * 0.5h);   // its shadow
            c = lerp(c, wood, tie * 0.85h);
            // the running rails: a dark base, a bright steel head (a line pointing along the leg)
            [unroll] for (int r = 0; r < 2; r++)
            {
                float ry = r == 0 ? 0.32 : 0.68;
                c = lerp(c, NlHex(70, 66, 70) * tintMax, SrFill(abs(yy - ry) - 0.03, aa));
                c = lerp(c, NlHex(214, 218, 224) * tintMax * (half)lerp(0.85, 1.0, litK), SrFill(abs(yy - ry - 0.008) - 0.012, aa));
            }
        }
        // the guard-rail tread along both rims: a darker steel band, a bright lit lip, ink on the very edge
        half tread = SrFill(rim - 0.06, aa);
        c = lerp(c, c * 0.72h, tread);
        c = lerp(c, c * 0.9h, tread * (half)step(0.5, frac(x / 0.1)) * 0.5h);
        c = lerp(c, (half3)min(c * 1.35h + 0.06h, 1.0h), SrLine(rim - 0.07, 0.008, aa));
        c = lerp(c, ink, SrFill(rim - 0.016, aa));
        // the ends of the leg: ink too, so each leg reads as one piece
        if (lvl && !cap && hasLeg) c = lerp(c, ink, SrFill(endD - 0.016, aa));
        return c;
    }
    if (nWS.y < -0.6) return col * 0.5h;

    half3 lineC = ChLineColour(h2) * tintMax * (half)lerp(0.7, 1.0, litK);

    // =============================================================== a vertical leg: an L support column
    if (!lvl)
    {
        float a = 0.5, hb = 0.0;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        c = col * (half)lerp(0.8, 1.0, smoothstep(0.0, 2.0, hb));
        float fe = min(a, 1.0 - a);
        // two riveted channels at the edges
        half chan = SrFill(fe - 0.17, aa);
        c = lerp(c, (half3)min(c * 1.12h, 1.0h), chan);
        c = lerp(c, c * 0.6h, SrLine(fe - 0.17, 0.01, aa));
        // the lattice between them: dark gaps behind diagonal bars, a batten plate every 1.2
        float cell = 0.66;
        float yl = hb / cell;
        float ax = (a - 0.17) / 0.66;
        if (fe > 0.17)
        {
            float2 lq = float2(ax, frac(yl));
            float dd = min(abs(lq.x - lq.y), abs(1.0 - lq.x - lq.y)) * cell;
            half bar = SrFill(dd - 0.045, aa);
            c = lerp(c * 0.38h, c, bar);
            c = lerp(c, ink, SrLine(dd - 0.045, 0.006, aa) * 0.7h);
        }
        float bt = frac(hb / 1.32) * 1.32;
        half batten = SrFill(abs(bt - 0.1) - 0.07, aa);
        c = lerp(c, col * 1.05h, batten);
        c = lerp(c, c * 0.55h, SrLine(bt - 0.18, 0.008, aa));
        // rivets down both channels
        float2 rq = float2(fe - 0.085, frac(hb / 0.14) * 0.14 - 0.07);
        c = ChRivet(c, rq, 0.018, aa);
        // a base plate at the foot, a cap at the head, the line colour band under it
        c = lerp(c, col * 0.62h, SrFill(hb - 0.22, aa));
        c = lerp(c, lineC, SrFill(abs(hb - (L - 0.32)) - 0.05, aa) * (half)step(1.5, L));
        // ink on both outer edges
        c = lerp(c, ink, SrFill(fe - 0.016, aa));
        return c * (half)lerp(0.88, 1.0, sideLit);
    }

    // =============================================================== the leg's end: a riveted end plate with a lattice X
    if (cap)
    {
        float2 q = float2(lat - 0.5, v - 0.5);
        float fr = 0.5 - max(abs(q.x), abs(q.y));
        c = col;
        float dx = min(abs(q.x - q.y), abs(q.x + q.y));
        c = lerp(c, c * 1.12h, SrFill(dx - 0.05, aa) * (half)step(0.1, fr));
        c = lerp(c, c * 0.6h, SrLine(dx - 0.05, 0.008, aa) * (half)step(0.1, fr));
        c = lerp(c, c * 0.8h, SrFill(fr - 0.1, aa));
        float2 rq = abs(q) - 0.42;
        c = ChRivet(c, float2(frac(q.x / 0.12 + 0.5) * 0.12 - 0.06, rq.y), 0.016, aa);
        c = lerp(c, ink, SrFill(fr - 0.02, aa));
        return c;
    }

    // =============================================================== a level leg's side: the riveted plate girder
    float x = flip ? L - u : u;              // reads left to right on screen
    float y = v;
    c = col * (half)lerp(0.84, 1.0, smoothstep(0.0, 0.5, y));     // a touch darker toward the foot

    // flanges: top and bottom bands, each with its shadow (depth) and a lit lip
    half topF = SrFill(abs(y - 0.905) - 0.075, aa);
    half botF = SrFill(abs(y - 0.085) - 0.065, aa);
    c = lerp(c, (half3)min(c * 1.1h, 1.0h), topF);
    c = lerp(c, c * 0.92h, botF);
    c = lerp(c, c * 0.55h, SrFill(abs(y - 0.815) - 0.014, aa));     // under the top flange
    c = lerp(c, c * 0.7h, SrFill(abs(y - 0.157) - 0.008, aa));      // on the bottom flange
    c = lerp(c, (half3)min(c * 1.3h + 0.04h, 1.0h), SrLine(y - 0.972, 0.008, aa));
    // rivet rows in both flanges
    float rp = 0.13;
    float rx = frac(x / rp + serial * 0.21) * rp - rp * 0.5;
    c = ChRivet(c, float2(rx, y - 0.905), 0.017, aa);
    c = ChRivet(c, float2(rx, y - 0.085), 0.017, aa);

    // the CTA line colour stripe under the top flange
    c = lerp(c, lineC, SrFill(abs(y - 0.775) - 0.022, aa));

    // the feature, centred on the leg (each leg its own): a station sign, a flag banner, or a lattice girder
    float feat = h1;
    bool web = y > 0.18 && y < 0.745;
    float fLen = hasLeg ? min(L - 1.4, 6.2) : 0.0;
    float fx0 = (L - fLen) * 0.5;
    float fxr = x - fx0;
    bool inFeat = fLen > 1.2 && fxr > 0.0 && fxr < fLen;
    if (feat > 0.62 && hasLeg && L >= 3.0)
    {
        // ---- the open LATTICE girder (the Loop's): the whole web between the end posts
        float ex = min(x, L - x);
        if (web && ex > 0.35)
        {
            float cell = 0.56;
            float2 lq = float2(frac((x - 0.35) / cell), (y - 0.18) / 0.565);
            float dd = min(abs(lq.x - lq.y), abs(1.0 - lq.x - lq.y)) * cell * 0.75;
            half bar = SrFill(dd - 0.04, aa);
            half3 gap = c * 0.3h;                       // the shadow inside the girder
            c = lerp(gap, c, bar);
            c = lerp(c, ink, SrLine(dd - 0.04, 0.006, aa) * 0.8h);
            c = ChRivet(c, float2(frac((x - 0.35) / cell + 0.5) * cell - cell * 0.5, y - 0.465), 0.022, aa);
        }
        c = lerp(c, c * 1.06h, SrFill(ex - 0.35, aa) * (half)web);   // the solid end posts
    }
    else
    {
        // ---- the plate web: stiffener angles on their own spacing, each with its shadow on one side
        const float sp = 0.9;
        float sj = (x + serial * 0.29) / sp;
        float sf = frac(sj) * sp - sp * 0.5;
        half stiff = SrFill(abs(sf) - 0.035, aa) * (half)web * (half)(!inFeat);
        c = lerp(c, c * 0.68h, SrFill(abs(sf - 0.055) - 0.02, aa) * (half)web * (half)(!inFeat));
        c = lerp(c, (half3)min(c * 1.18h, 1.0h), stiff);
        c = lerp(c, ink, SrLine(abs(sf) - 0.035, 0.004, aa) * (half)web * (half)(!inFeat) * 0.6h);
        float2 sq = float2(sf, frac(y / 0.11) * 0.11 - 0.055);
        if (web && !inFeat) c = ChRivet(c, sq, 0.013, aa);

        if (inFeat && web && feat > 0.08)
        {
            float2 bq = float2(fxr - fLen * 0.5, y - 0.46);
            float bd = SrBox(bq, float2(fLen * 0.5, 0.235));
            half board = SrFill(bd, aa);
            if (feat < 0.4)
            {
                // ---- a CTA station sign: white letters on a dark board, the line's bullet, repeated along the board
                half3 dark = NlHex(30, 34, 44) * tintMax;
                c = lerp(c, dark, board);
                int w = (int)floor(h3 * 8.0) % 8;
                int n = ChWordLen(w);
                const float px = 0.072;
                float wl = (n * 4.0 - 1.0) * px;
                float period = wl + 0.7;
                float xr = fmod(max(fxr - 0.32, 0.0), period);
                half txt = ChWord(float2(xr / px, (y - 0.46) / px + 2.5), w, aa / px) * board;
                c = lerp(c, NlHex(246, 244, 236) * tintMax, txt);
                // the line bullet: a round dot in the line colour after each word
                float2 dq = float2(xr - wl - 0.34, y - 0.46);
                c = lerp(c, lineC, SrFill(length(dq) - 0.11, aa) * board);
                c = lerp(c, NlHex(246, 244, 236) * tintMax, SrLine(length(dq) - 0.11, 0.012, aa) * board);
                c = lerp(c, lineC, SrLine(bd + 0.03, 0.008, aa));        // a thin stripe inside the frame
            }
            else
            {
                // ---- a Chicago flag banner: white field, two light blue stripes, four six-pointed stars (ink, not red)
                half3 white = NlHex(244, 242, 234) * tintMax * (half)lerp(0.8, 1.0, litK);
                half3 blue = NlHex(120, 196, 232) * tintMax * (half)lerp(0.8, 1.0, litK);
                float fy = (y - 0.225) / 0.47;              // 0..1 up the banner
                half3 fc = white;
                fc = lerp(fc, blue, SrFill(abs(fy - 0.2) - 0.09, aa / 0.47));
                fc = lerp(fc, blue, SrFill(abs(fy - 0.8) - 0.09, aa / 0.47));
                float cellW = 0.6;
                float sxk = fmod(fxr, cellW * 4.0 + 0.6);
                float si = floor(sxk / cellW);
                float sx = frac(sxk / cellW) - 0.5;
                if (si < 4.0) fc = lerp(fc, ink * 1.4h, SrFill(ChStar(float2(sx * cellW, y - 0.46), 0.11), aa));
                c = lerp(c, fc, board);
            }
            c = lerp(c, ink, SrLine(bd, 0.01, aa));
        }
    }

    // the leg's ends: a column post (lit edge + shadow), ink outline all round the side
    if (hasLeg)
    {
        c = lerp(c, c * 0.72h, SrFill(endD - 0.1, aa));
        c = lerp(c, (half3)min(c * 1.3h, 1.0h), SrLine(endD - 0.11, 0.008, aa));
        c = lerp(c, ink, SrFill(endD - 0.018, aa));
    }
    c = lerp(c, ink, SrFill(min(y, 1.0 - y) - 0.018, aa));
    return c;
}

// ---------------------------------------------------------------- the obstacle pillar cap: red, a railroad crossbuck

half3 ChObstacle(int block, float3 d, float3 n)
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
        // a white railroad crossbuck, inked
        float a1 = SrBox(SrRot(q, 0.62), float2(0.4, 0.06));
        float a2 = SrBox(SrRot(q, -0.62), float2(0.4, 0.06));
        float x = min(a1, a2);
        c = lerp(c, NlHex(255, 246, 240), SrFill(x, aa));
        c = lerp(c, NlHex(70, 12, 24), SrLine(x, 0.012, aa));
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
