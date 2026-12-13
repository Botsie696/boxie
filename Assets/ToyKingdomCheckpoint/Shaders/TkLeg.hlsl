#ifndef TK_CP_LEG_INCLUDED
#define TK_CP_LEG_INCLUDED

// "Toy Kingdom" legs (design 21 - NeonLeg.hlsl hands L == 21 here), 12-12 round 2: built like the BRICK SKIES side quest's
// track (CurveLevel/Shaders/CurveBeam.shader, _PAT_STUDS), which the user loved - every leg is a row of real toy bricks:
//   bricks  2 x 4 bricks two cubes long from the leg's start, each in one of the quest's four colours (red, yellow, blue,
//           purple), never the same colour as the brick before it, a dark joint between bricks; every leg's run of
//           colours is its own (seeded by its serial). All in leg coordinates (u along the leg), never per cube.
//   deck    big round studs, two across the leg (the quest's 0.5 pitch), standing up off the face (parallax), each with a
//           lit side, a cap and a gloss spot; a dark seam + soft shade along every edge of the leg (faces read apart)
//   corner  the leg's END cube - the corner block - is a 2 x 2 brick of its own: studs all round (its sides and end face
//           too), but the half the runner leaves by is a smooth tile (ToonLegDesigns writes the next turn's side into
//           _ToonLeg.w: 1 unknown, 2 exit on +lat, 3 exit on -lat)
//   sides   plain toy plastic in the brick's colour, the open-bottom groove along the foot and the top
//   vertical legs  a column of the same bricks, studs on top
// No glow, no motion: the track stays the clearest thing on screen.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/ToyKingdomCheckpoint/Shaders/TkCommon.hlsl"

static const float kTkPitch = 0.5;     // stud pitch on a leg: a cube = 2 x 2 studs, a 2-cube brick = a 2 x 4 (the quest's scale)
static const float kTkStudR = 0.15;    // stud radius
static const float kTkStudH = 0.09;    // stud height

// Which brick of the leg the point u (cubes from the leg's start) is in, and its colour: two cubes a brick from the start,
// the corner block (block = true: the last cube) a brick of its own. The colour index steps by 1 or 3 from brick to brick
// (k = b + 2 * coin + offset), so two neighbours never match. jd = distance (cubes) to the nearest end of the brick.
half3 TkLegBrick(float u, float L, float serial, bool block, out float jd)
{
    float cs = block ? L - 1.0 : L;            // where the corner block starts
    float b, s, e;
    if (u >= cs) { b = ceil(cs * 0.5); s = cs; e = L; }
    else { b = floor(u * 0.5); s = b * 2.0; e = min(s + 2.0, cs); }
    jd = min(u - s, e - u);
    float coin = floor(NlHash(float2(b, serial * 0.37 + 3.7)) * 2.0);
    float off = floor(NlHash(float2(serial, 11.3)) * 4.0);
    return TkBrick(b + 2.0 * coin + off);
}

// One stud of the deck grid in its own brick's colour sc, over the face colour c.
half3 TkDeckStudShade(half3 c, half3 sc, float2 p, float2 cell, float2 sh, float2 lt, float aa, half lod)
{
    half4 s = TkStud(p - (cell + 0.5) * kTkPitch, kTkStudR, sh, lt, aa);
    half3 side = sc * lerp(0.62h, 0.95h, s.z);
    half3 o = lerp(c, side, s.x * lod);
    o = lerp(o, sc * 1.08h, s.y * lod);
    o = lerp(o, (half3)min(sc * 1.25h + 0.18h, 1.0h), s.w * 0.7h * lod);
    return o;
}

// One stud of a grid over a face of one colour.
half3 TkGridStud(half3 c, float2 p, float2 cell, float2 sh, float2 lt, float aa, half lod)
{
    half4 s = TkStud(p - (cell + 0.5) * kTkPitch, kTkStudR, sh, lt, aa);
    return TkStudShade(c, s, lod);
}

// A whole face of studs (the corner block's sides and end, the tops of vertical legs): every cell has one.
half3 TkStudWall(half3 c, float2 p, float2 sh, float2 lt, float aa, half lod)
{
    float2 cell = floor(p / kTkPitch);
    // the stud's cast shadow on the plate first
    c *= 1.0h - 0.22h * TkStudShadow(p - (cell + 0.5) * kTkPitch, kTkStudR, lt, kTkStudH, aa) * lod;
    c = TkGridStud(c, p, cell, sh, lt, aa, lod);
    float2 cell2 = floor((p - sh) / kTkPitch);
    if (any(cell2 != cell)) c = TkGridStud(c, p, cell2, sh, lt, aa, lod);
    return c;
}

// The deck's stud cells: all of them (two across), but on the corner block not the half the runner leaves by.
bool TkDeckStud(float2 cell, float cells, float turn, bool block)
{
    if (cell.y < 0.0 || cell.y > 1.0 || cell.x < 0.0 || cell.x >= cells) return false;
    if (!block || turn < 0.5 || cell.x < cells - 2.0) return true;
    float exitRow = turn < 1.5 ? 1.0 : 0.0;
    return abs(cell.y - exitRow) > 0.5;
}

// The quest beam's outline, a little darker (12-12, user: darker edges so the leg's faces read apart): a dark seam right
// on the edge, then a soft shade fading in to the face. d = distance (cubes) to the edge.
half3 TkLegOutline(half3 c, float d, float aa)
{
    c *= (half)lerp(0.84, 1.0, smoothstep(0.05, 0.14, d));
    half seam = SrFill(d - 0.05, aa);
    return lerp(c, NlHex(24, 30, 44), seam * 0.72h);
}

// The joint between two bricks: the quest's soft dark groove (half bright right on it).
half TkLegJoint(float jd) { return (half)lerp(0.5, 1.0, smoothstep(0.0, 0.05, jd)); }

half3 TkLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
{
    half tintMax = max(max(tint.r, tint.g), max(tint.b, 1e-3h));
    float aa = max(length(fwidth(posOS)) * 0.75, 1e-4);   // in cube units

    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
    float3 legW = normalize(float3(unity_ObjectToWorld._m02, unity_ObjectToWorld._m12, unity_ObjectToWorld._m22));
    bool hasLeg = leg.w > 0.5;
    float L = hasLeg ? max(leg.y, 1.0) : 6.0;
    float u = hasLeg ? leg.x + posOS.z : frac((dot(origin, legW) + posOS.z) / 6.0) * 6.0;
    float3 lateral = origin - legW * dot(origin, legW);
    float serial = hasLeg ? floor(leg.z + 0.5) : floor(frac(dot(round(lateral * 2.0), float3(0.173, 0.311, 0.071))) * 977.0);
    float turn = hasLeg ? floor(leg.w + 0.5) - 1.0 : 0.0;   // 0 unknown, 1 out on +lat, 2 out on -lat

    float3 an = abs(nOS);
    bool cap = an.z > 0.5;
    float3 upOS = normalize(mul((float3x3)unity_WorldToObject, float3(0, 1, 0)));
    bool lvl = abs(upOS.z) < 0.5;
    float3 latOS = lvl ? normalize(cross(upOS, float3(0, 0, 1))) : float3(1, 0, 0);
    float v = dot(posOS, upOS) + 0.5;
    float lat = dot(posOS, latOS) + 0.5;
    float endD = hasLeg && lvl ? min(u, L - u) : 9.0;
    bool block = hasLeg && lvl && L >= 2.0;                 // the leg ends in a corner block
    bool corner = block && u > L - 1.0;                     // ... and this pixel is on it

    float3 camR = UNITY_MATRIX_V[0].xyz;
    bool flip = dot(legW, camR) < 0.0;
    float3 V = unity_OrthoParams.w > 0.5 ? -UNITY_MATRIX_V[2].xyz : normalize(_WorldSpaceCameraPos - wp);
    float3 Lw = TkLightDir();
    float3 latW = normalize(cross(float3(0, 1, 0), legW));
    half lod = (half)saturate((kTkStudR / aa - 1.2) * 0.6);

    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half litK = saturate(PixLum(col) / lumMax);
    half shade = (half)lerp(0.72, 1.0, litK) * tintMax;

    // =============================================================== a vertical leg: a column of the same bricks
    if (!lvl)
    {
        float a = 0.5, hb = 0.0;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        float jd;
        half3 bc = TkLegBrick(clamp(hb, 0.0, L - 0.01), L, serial, false, jd) * shade;
        if (abs(nWS.y) > 0.6)
        {
            // its top (and foot): a 2 x 2 studded brick top
            float2 p = float2(posOS.x, posOS.y) + 0.5;
            float2 sh = TkStudShift(V, float3(0, 1, 0), float3(1, 0, 0), float3(0, 0, 1), kTkStudH);
            half3 c = nWS.y > 0.0 ? TkStudWall(bc, p, sh, float2(Lw.x, Lw.z), aa, lod) : bc * 0.5h;
            return TkLegOutline(c, 0.5 - max(abs(p.x - 0.5), abs(p.y - 0.5)), aa);
        }
        half3 c = bc * TkLegJoint(jd) * 0.92h;
        return TkLegOutline(c, min(a, 1.0 - a), aa);
    }

    float jd;
    half3 bc = TkLegBrick(u, L, serial, block, jd) * shade;

    // =============================================================== the deck: studs two across, the corner's way out smooth
    if (nWS.y > 0.6)
    {
        if (cap)
        {
            // a cube seen end-on: a plain 2 x 2 studded top
            float2 p = float2(posOS.x, posOS.y) + 0.5;
            float2 sh = TkStudShift(V, float3(0, 1, 0), float3(1, 0, 0), float3(0, 0, 1), kTkStudH);
            return TkStudWall(bc, p, sh, float2(Lw.x, Lw.z), aa, lod);
        }
        float2 p = float2(u, lat);
        float2 sh = TkStudShift(V, float3(0, 1, 0), legW, latW, kTkStudH);
        float2 lt = normalize(float2(dot(Lw, legW), dot(Lw, latW)) + 1e-4);
        float cells = floor(L / kTkPitch + 0.5);
        half3 c = bc * TkLegJoint(jd);
        // the corner block's way out: a smooth glossy tile over that half, a groove round it
        if (corner && turn > 0.5)
        {
            float ex = turn < 1.5 ? lat - 0.5 : 0.5 - lat;          // > 0 on the exit half
            half tile = (half)step(0.0, ex);
            half3 tc = (half3)min(c * 1.08h + 0.04h, 1.0h);
            tc = lerp(tc, (half3)min(tc * 1.12h + 0.05h, 1.0h), (half)(1.0 - smoothstep(0.0, 0.14, abs(ex - 0.25))) * 0.4h);
            c = lerp(c, tc, tile);
            c = lerp(c, c * 0.6h, SrLine(ex, 0.012, aa));
        }
        // studs: the shadow, then the stud under this pixel and the one whose top may lean over it (its own brick's colour)
        float2 cell = floor(p / kTkPitch);
        if (TkDeckStud(cell, cells, turn, block))
        {
            c *= 1.0h - 0.2h * TkStudShadow(p - (cell + 0.5) * kTkPitch, kTkStudR, lt, kTkStudH, aa) * lod;
            c = TkDeckStudShade(c, bc, p, cell, sh, lt, aa, lod);
        }
        float2 cell2 = floor((p - sh) / kTkPitch);
        if (any(cell2 != cell) && TkDeckStud(cell2, cells, turn, block))
        {
            float jd2;
            half3 sc = TkLegBrick((cell2.x + 0.5) * kTkPitch, L, serial, block, jd2) * shade;
            c = TkDeckStudShade(c, sc, p, cell2, sh, lt, aa, lod);
        }
        c = TkLegOutline(c, min(min(lat, 1.0 - lat), endD), aa);
        return c;
    }
    // the underside: dark plastic with the round tubes of a brick's bottom
    if (nWS.y < -0.6)
    {
        float2 p = float2(posOS.x, posOS.z) + 0.5;
        float2 tq = frac(p / 0.5) - 0.5;
        half3 c = bc * 0.42h;
        c = lerp(c, bc * 0.6h, SrLine(length(tq) - 0.3, 0.05, aa / 0.5));
        return c;
    }

    // =============================================================== the leg's end faces: the corner block's is studded
    if (cap)
    {
        float2 p = float2(lat, v);
        half3 c = bc;
        if (block && u > L - 0.5)
        {
            float3 ax = normalize(cross(float3(0, 1, 0), nWS) + 1e-5);
            float2 sh = TkStudShift(V, nWS, -ax, float3(0, 1, 0), kTkStudH);
            float2 lt = normalize(float2(dot(Lw, -ax), Lw.y) + 1e-4);
            c = TkStudWall(bc, p, sh, lt, aa, lod);
        }
        return TkLegOutline(c * 0.92h, 0.5 - max(abs(lat - 0.5), abs(v - 0.5)), aa);
    }

    // =============================================================== a level leg's sides: the bricks' plain sides
    float x = flip ? L - u : u;              // reads left to right on screen
    float y = v;
    half3 c = bc;
    if (corner)
    {
        // the corner block: studs all round
        float3 ax = flip ? -legW : legW;
        float2 sh = TkStudShift(V, nWS, ax, float3(0, 1, 0), kTkStudH);
        float2 lt = normalize(float2(dot(Lw, ax), Lw.y) + 1e-4);
        c = TkStudWall(bc, float2(x, y), sh, lt, aa, lod);
    }
    c *= TkLegJoint(jd) * 0.92h;             // the sides a step below the deck, so the faces read apart
    // the open-bottom groove along the foot (and the plate line along the top)
    c *= (half)lerp(0.82, 1.0, smoothstep(0.0, 0.06, min(y, 1.0 - y)));
    return TkLegOutline(c, min(min(y, 1.0 - y), endD), aa);
}

// ---------------------------------------------------------------- the obstacle pillar blocks: red bricks, studs on top
half3 TkObstacle(int block, float3 d, float3 n)
{
    half3 red = TkRed();
    if (block == 0) return red * 1.5h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = red;
    if (top)
    {
        float2 q = frac(uv / 0.5) - 0.5;
        float r = length(q * 0.5);
        c = lerp(c, red * 0.62h, SrFill(length(q * 0.5 + float2(0.03, 0.03)) - 0.15, aa));   // the stud's shade
        c = lerp(c, red * 1.12h, SrFill(r - 0.15, aa));
        c = lerp(c, NlHex(255, 200, 200), SrFill(length(q * 0.5 - float2(0.05, 0.05)) - 0.04, aa) * 0.6h);
    }
    else if (!bottom)
    {
        // a white band with the brick's joint: the danger reads, the toy too
        c *= (half)lerp(0.88, 1.04, uv.y);
        c = lerp(c, TkWhite(), SrFill(abs(uv.y - 0.5) - 0.07, aa));
        c = lerp(c, red * 0.5h, SrLine(uv.y - 0.03, 0.02, aa));
    }
    float fr = 0.5 - max(abs(uv.x - 0.5), abs(uv.y - 0.5));
    c = lerp(c, NlHex(120, 14, 24), SrFill(fr - 0.035, aa));
    return c * (top ? 1.0h : bottom ? 0.4h : 0.85h);
}

#endif
