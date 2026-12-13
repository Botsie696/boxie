#ifndef TK_CP_COMMON_INCLUDED
#define TK_CP_COMMON_INCLUDED

// "Toy Kingdom" (3.15 / 3.16, design 21 of the Neon levels, level 3 right after Crimson): a world built ENTIRELY of toy
// bricks - legs, islands, houses, castles, trees, clouds, bridges, the far bricks drifting in the sky. Shared globals,
// the palette and the brick helpers (studs drawn with a little parallax so they stand up off a flat face, brick seams).
// ToyKingdomController writes the globals every frame while the level is on screen; zero = nothing of ours drawn.
//
// Palette (sRGB; NlHex makes them linear). Toy plastic: clean, saturated, a little gloss. 12-12 round 2: the legs are built
// of the BRICK SKIES quest's four brick colours (red among them, as the user asked); the obstacles stand apart by shape
// (tall red towers with white plates and a glowing crown, toy cars) rather than by colour alone.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _TkLight;   // xyz light direction (world, camera relative: from the upper left behind the camera), w unused
float4 _TkWorld;   // x level progress 0..1, yzw unused (12-12: the ground plane they drove was replaced by hill rows)

static const float kTkLevel = 21.0;

half3 TkRed()      { return NlHex(227, 36, 43); }
half3 TkWhite()    { return NlHex(246, 246, 242); }
half3 TkInk()      { return NlHex(30, 36, 58); }
half3 TkSkyTop()   { return NlHex(52, 140, 232); }
half3 TkSkyMid()   { return NlHex(118, 196, 246); }
half3 TkSkyLow()   { return NlHex(206, 238, 255); }
half3 TkGrass()    { return NlHex(76, 186, 70); }
half3 TkGrassD()   { return NlHex(40, 140, 62); }
half3 TkWater()    { return NlHex(40, 150, 235); }

// The legs' brick colours: the Brick Skies quest track's four (CurveSceneBuilder Theme Bricks patA..patD).
half3 TkBrick(float i)
{
    int k = (int)fmod(fmod(i, 4.0) + 4.0, 4.0);
    if (k == 0) return NlHex(227, 36, 43);      // red
    if (k == 1) return NlHex(255, 203, 31);     // yellow
    if (k == 2) return NlHex(46, 116, 230);     // blue
    return NlHex(138, 92, 230);                 // purple
}

// Any palette colour (for the world: includes red and white).
half3 TkAny(float i)
{
    int k = (int)fmod(fmod(i, 8.0) + 8.0, 8.0);
    if (k == 0) return NlHex(227, 36, 43);
    if (k == 1) return NlHex(255, 203, 31);
    if (k == 2) return NlHex(46, 116, 230);
    if (k == 3) return NlHex(53, 178, 76);
    if (k == 4) return NlHex(255, 138, 34);
    if (k == 5) return NlHex(246, 246, 242);
    if (k == 6) return NlHex(47, 184, 234);
    return NlHex(255, 125, 182);
}

// 1 where this pixel is on Toy Kingdom's side of the look wipe.
half TkAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - kTkLevel) < 0.5 ? amt : 0.0h;
}

float3 TkLightDir()
{
    float3 l = _TkLight.xyz;
    return dot(l, l) > 1e-4 ? normalize(l) : normalize(float3(-0.55, 0.75, -0.35));
}

// A stud on a flat face, drawn so it stands up: q = the point relative to the stud's foot centre (face units), r its
// radius, sh = where its top disc shows on the face (the view's parallax: -Vt * height / Vn), lt = the light in face
// coordinates. Returns x body coverage, y top-disc coverage, z the body's light (0 shade side .. 1 lit side), w a gloss
// spot on the top disc.
half4 TkStud(float2 q, float r, float2 sh, float2 lt, float aa)
{
    float2 ab = sh;
    float h = saturate(dot(q, ab) / max(dot(ab, ab), 1e-6));
    float2 cp = ab * h;
    float dBody = length(q - cp) - r;
    float dTop = length(q - sh) - r;
    half body = SrFill(dBody, aa);
    half top = SrFill(dTop, aa);
    float2 nn = (q - cp) / max(length(q - cp), 1e-5);
    half lit = (half)saturate(0.55 + 0.6 * dot(nn, lt));
    half gloss = SrFill(length(q - sh + lt * r * 0.38) - r * 0.32, aa) * top;
    return half4(body, top, lit, gloss);
}

// Shades one stud over a face colour c (the stud is the same plastic). `lod` 0..1 fades it out when it is only a few
// pixels across (no shimmer far away).
half3 TkStudShade(half3 c, half4 s, half lod)
{
    half3 side = c * lerp(0.62h, 0.95h, s.z);
    half3 o = lerp(c, side, s.x * lod);
    o = lerp(o, c * 1.08h, s.y * lod);
    o = lerp(o, (half3)min(c * 1.25h + 0.18h, 1.0h), s.w * 0.7h * lod);
    // the thin dark line where the top disc meets the body
    return o;
}

// Stud parallax on a face: V (pixel -> camera, world), the face normal and two face axes (world). height in face units.
float2 TkStudShift(float3 V, float3 n, float3 ax, float3 ay, float height)
{
    float vn = max(dot(V, n), 0.28);
    float2 vt = float2(dot(V, ax), dot(V, ay));
    float2 sh = -vt * (height / vn);
    float l = length(sh);
    return l > height * 2.2 ? sh * (height * 2.2 / l) : sh;
}

// The darker shadow a stud casts on the face (a soft offset disc).
half TkStudShadow(float2 q, float r, float2 lt, float height, float aa)
{
    return SrFill(length(q + lt * height * 0.9) - r * 1.05, aa * 2.0);
}

// A brick-joint line (the hairline between two bricks): d = distance to the joint, w its half width.
half TkJoint(float d, float w, float aa) { return SrLine(d, w, aa); }

// Running bond: x along, y up (face units), brick length bl, height bh. Returns the brick's cell id (xy) and the distance
// to the nearest joint (z) and the position in the brick 0..1 (w = y in brick).
float4 TkBond(float x, float y, float bl, float bh, float offset)
{
    float row = floor(y / bh);
    float xs = x / bl + (fmod(row, 2.0) < 1.0 ? 0.0 : 0.5) + offset;
    float col = floor(xs);
    float fx = frac(xs), fy = frac(y / bh);
    float d = min(min(fx, 1.0 - fx) * bl, min(fy, 1.0 - fy) * bh);
    return float4(col, row, d, fy);
}

#endif
