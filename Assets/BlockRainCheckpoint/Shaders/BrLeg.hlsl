#ifndef BR_CP_LEG_INCLUDED
#define BR_CP_LEG_INCLUDED

// "Block Rain" legs (design 22 - NeonLeg.hlsl hands L == 22 here): every leg is built of FALLING-BLOCK PIECES laid end to
// end, as the BLOCK DROP side quest's track is (CurveLevel/Shaders/CurveBeam.shader, _PAT_BLOCKS) - one level up:
//   pieces  1 to 4 cubes long (a new piece starts on every 4th cube and now and then between), each in one jewel colour,
//           never the colour of the piece before it (the colour steps by 3 x the piece's length round 8); every leg's run
//           is its own (seeded by its serial). All in leg coordinates (u along the leg), never per cube mesh.
//   cells   every cube of a piece is a bevelled block (lit bevel top-left, shaded bottom-right, a jewel square, a gloss
//           streak); a deep dark gap between pieces, a shallow seam between the cells of one piece
//   corner  the leg's END cube - the corner block - is a gold 2 x 2 block of its own; the half the runner leaves by is one
//           smooth bright tile (ToonLegDesigns writes the next turn's side into _ToonLeg.w: 1 unknown, 2 +lat, 3 -lat)
//   vertical legs  a column of the same pieces
// No motion: the track stays the clearest thing on screen.
// 2026-12-12 HARD BLOCKS (user: "legs too bright, need to contrast the background so it's understood, don't dim it ... not
// glossy, harder"): the track has its own SATURATED jewels (BrLegJewel - the world around keeps the soft pastel ones) and
// every cell is a hard, matte falling-block cell: a thick ink frame (the twilight sky's indigo), a stepped bevel with hard
// edges, a flat face and an engraved inner square - no gradient, no gloss streak. Side faces sit a step darker than the deck,
// so the leg reads as a solid dark-framed bar against the pale hills instead of melting into them.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
#include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnColumnFrame
#include "Assets/BlockRainCheckpoint/Shaders/BrCommon.hlsl"

// The track's own jewels: saturated, never pastel (the floaters, islands and hills keep BrJewel's soft ones).
half3 BrLegJewel(float i)
{
    int k = (int)fmod(fmod(i, 8.0) + 8.0, 8.0);
    if (k == 0) return NlHex(0, 196, 186);      // teal
    if (k == 1) return NlHex(255, 178, 0);      // sun
    if (k == 2) return NlHex(128, 62, 248);     // grape
    if (k == 3) return NlHex(84, 196, 34);      // lime
    if (k == 4) return NlHex(248, 52, 86);      // coral red
    if (k == 5) return NlHex(28, 110, 248);     // azure
    if (k == 6) return NlHex(255, 110, 14);     // tangerine
    return NlHex(236, 60, 172);                 // magenta
}

// A hard, matte falling-block cell. f = inside the cell (0..1, x right, y up as seen); joinL / joinR = that edge runs on
// into the next cell of the same piece (no frame, no bevel there - a fine seam only). Ink frame, then a stepped bevel (light
// strip top / left, dark strip bottom / right, hard edges), a flat face, an engraved inner square.
half3 BrHardCell(half3 c, float2 f, float aa, bool joinL, bool joinR)
{
    const float big = 9.0;
    float dL = joinL ? big : f.x, dR = joinR ? big : 1.0 - f.x, dT = 1.0 - f.y, dB = f.y;
    float e = min(min(dL, dR), min(dT, dB));
    half lit = (half)saturate((min(dB, dR) - min(dT, dL)) / (2.0 * aa) + 0.5);
    half3 o = c;
    o = lerp(o, lerp(c * 0.56h, (half3)min(c * 1.16h + 0.04h, 1.0h), lit), SrFill(e - 0.17, aa));
    float ei = max(abs(f.x - 0.5), abs(f.y - 0.5));
    if (!joinL && !joinR) o = lerp(o, c * 0.76h, SrLine(ei - 0.2, 0.014, aa));
    if (joinL) o = lerp(o, c * 0.62h, SrLine(f.x, 0.012, aa));
    if (joinR) o = lerp(o, c * 0.62h, SrLine(1.0 - f.x, 0.012, aa));
    return lerp(o, BrInk(), SrFill(e - 0.055, aa));
}
half3 BrHardTile(half3 c, float2 f, float aa) { return BrHardCell(c, f, aa, false, false); }

// A piece starts at cube i: every 4th cube, and about 2 in 5 of the others.
bool BrStarts(float i, float serial) { return fmod(i + 400.0, 4.0) < 0.5 || NlHash(float2(i, serial * 0.41 + 7.3)) < 0.4; }

// The piece the cube `cell` belongs to: its first and one-past-last cube and its colour. Corner block (block, last cube) =
// a piece of its own.
half3 BrLegPiece(float cell, float L, float serial, bool block, out float s, out float e)
{
    float cs = block ? L - 1.0 : L;
    s = cs; e = L;
    if (cell >= cs) return NlHex(255, 190, 40);
    s = cell;
    [unroll] for (int k = 0; k < 3; k++) { if (BrStarts(s, serial)) break; s -= 1.0; }
    e = cell + 1.0;
    [unroll] for (int k2 = 0; k2 < 3; k2++) { if (e >= cs || BrStarts(e, serial)) break; e += 1.0; }
    e = min(e, cs);
    float off = floor(NlHash(float2(serial, 11.3)) * 8.0);
    return BrLegJewel(s * 3.0 + off);
}

// One cell of a piece. f = inside the cube (0..1), joinL / joinR = the cell's left / right neighbour is of the same piece.
half3 BrLegCell(half3 c, float2 f, bool joinL, bool joinR, float aa) { return BrHardCell(c, f, aa, joinL, joinR); }

// The leg's outer edge: a thin dark seam right on it.
half3 BrLegOutline(half3 c, float d, float aa) { return lerp(c, BrInk(), SrFill(d - 0.05, aa) * 0.92h); }

half3 BrLegColor(float3 posOS, float3 nOS, float3 nWS, float3 wp, half3 col, half3 lLeft, half3 lRight, half3 tint, float4 leg)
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

    half lumMax = max(max(PixLum(lLeft), PixLum(lRight)) * tintMax, 1e-3h);
    half litK = saturate(PixLum(col) / lumMax);
    half shade = (half)lerp(0.74, 1.0, litK) * tintMax;

    // =============================================================== a vertical leg: a column of the same pieces
    if (!lvl)
    {
        float a = 0.5, hb = 0.0;
        FnColumnFrame(posOS, nWS, legW, u, L, a, hb);
        float h = clamp(hb, 0.0, L - 0.01);
        float cell = floor(h), s, e;
        half3 pc = BrLegPiece(cell, L, serial, false, s, e) * shade;
        if (abs(nWS.y) > 0.6)
        {
            float2 p = float2(posOS.x, posOS.y) + 0.5;
            half3 c = nWS.y > 0.0 ? BrHardTile(pc, p, aa) : pc * 0.4h;
            return BrLegOutline(c, 0.5 - max(abs(p.x - 0.5), abs(p.y - 0.5)), aa);
        }
        half3 c = BrHardTile(pc * 0.8h, float2(a, frac(h)), aa);
        return BrLegOutline(c, min(a, 1.0 - a), aa);
    }

    float cell = clamp(floor(u), 0.0, L - 1.0), s, e;
    half3 pc = BrLegPiece(cell, L, serial, block, s, e) * shade;
    bool joinL = cell > s, joinR = cell + 1.0 < e;

    // =============================================================== the deck: one bevelled block per cube
    if (nWS.y > 0.6)
    {
        if (cap)
        {
            float2 p = float2(posOS.x, posOS.y) + 0.5;
            return BrHardTile(pc, p, aa);
        }
        float fu = u - cell;
        half3 c;
        if (corner)
        {
            // the corner block: a gold 2 x 2 block; the half the runner leaves by one smooth bright tile
            float2 q = float2(fu, lat) * 2.0;
            c = BrHardTile(pc, frac(q), aa * 2.0);
            if (turn > 0.5)
            {
                float ex = turn < 1.5 ? lat - 0.5 : 0.5 - lat;          // > 0 on the exit half
                float2 f2 = float2(fu, turn < 1.5 ? (lat - 0.5) * 2.0 : (0.5 - lat) * 2.0);
                half3 tc = BrHardTile((half3)min(pc * 1.1h + 0.05h, 1.0h), float2(f2.x, f2.y), aa * 2.0);
                c = lerp(c, tc, (half)step(0.0, ex));
            }
        }
        else c = BrLegCell(pc, float2(flip ? 1.0 - fu : fu, lat), flip ? joinR : joinL, flip ? joinL : joinR, aa);
        return BrLegOutline(c, min(min(lat, 1.0 - lat), endD), aa);
    }
    // the underside: dark, a faint grid
    if (nWS.y < -0.6)
    {
        half3 c = pc * 0.32h;
        c = lerp(c, BrInk(), SrLine(min(frac(u), 1.0 - frac(u)), 0.02, aa));
        return c;
    }

    // =============================================================== the leg's end faces
    if (cap)
    {
        float2 p = float2(lat, v);
        half3 pcap = pc * 0.82h;   // end faces: a step under the deck
        half3 c = corner || (block && u > L - 0.5) ? BrHardTile(pcap, frac(p * 2.0), aa * 2.0) : BrHardTile(pcap, p, aa);
        return BrLegOutline(c, 0.5 - max(abs(lat - 0.5), abs(v - 0.5)), aa);
    }

    // =============================================================== a level leg's sides: the pieces' cells, side on
    float x = flip ? L - u : u;              // reads left to right on screen
    float fx = frac(x);
    half3 c;
    half3 ps = pc * 0.7h;   // the long sides: a clear step darker than the deck (solid bar, reads against the pale hills)
    if (corner) c = BrHardTile(ps, frac(float2(fx, v) * 2.0), aa * 2.0);
    else c = BrLegCell(ps, float2(fx, v), flip ? joinR : joinL, flip ? joinL : joinR, aa);
    return BrLegOutline(c, min(min(v, 1.0 - v), endD), aa);
}

// ---------------------------------------------------------------- the obstacle pillar blocks: hot red blocks, a white band
half3 BrObstacle(int block, float3 d, float3 n)
{
    half3 red = NlHex(240, 40, 60);
    if (block == 0) return red * 1.5h;
    bool top = n.y > 0.7, bottom = n.y < -0.7;
    float3 right = normalize(cross(abs(n.y) > 0.7 ? float3(0, 0, 1) : n, float3(0, 1, 0)));
    float2 uv = top || bottom ? d.xz + 0.5 : float2(dot(d, right), d.y) + 0.5;
    float aa = max(fwidth(uv.x) + fwidth(uv.y), 1e-4);
    half3 c = BrHardTile(red, saturate(uv), aa);
    if (!top && !bottom) c = lerp(c, BrWhite(), SrFill(abs(uv.y - 0.5) - 0.07, aa) * 0.9h);
    return c;
}
#endif
