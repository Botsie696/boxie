#ifndef CH_CP_COMMON_INCLUDED
#define CH_CP_COMMON_INCLUDED

// "Chicago" (MainScene prop camera 3.12, design 18 of the Neon levels): the city as a comic-book panel - an aerial view
// of the Loop and the river in bold ink lines and flat cel colour. Teal sky with cream cumulus outlined in ink, terracotta
// and brick blocks with rooftop water tanks, autumn trees, a mint river with tour boats, the John Hancock Center, the
// Willis Tower far off, Lake Michigan, airliners crossing. The legs are the elevated "L" railway.
// ChicagoController writes the globals while the level is on screen; without it they are zero = no change anywhere.
//
// THE PANORAMA ("the city skybox"): the city is baked once (Tools > Neon Levels > Chicago - bake panorama) from a
// viewpoint above the river as a 360 degree CYLINDRICAL panorama: ring u 0..1 = the bearing (0 north, clockwise), and
// screen height Y maps to the tangent of the view's elevation: tan = kChT0 + Y * (kChT1 - kChT0). Verticals stay
// vertical (like an illustration) and the camera's yaw turns the ring, so every heading of the run looks down a
// different street. The ring is kChRing screen heights round.
//
// Colour rules: the track first. The painting is calmed (hazed, less contrast) round the runner; no red decoration on a
// leg (red = danger); ink is a deep navy, never pure black.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

static const float ChLevel = 18.0;
static const float kChT0 = -1.6;            // tan of the view elevation at the bottom of the screen
static const float kChT1 = 0.7;             // ... at the top
static const float kChCamH = 230.0;         // the bake viewpoint's height (metres)
static const float kChRing = 2.7318;        // 2 pi / (kChT1 - kChT0): the ring's width in screen heights (no stretch)
static const float kChHorizon = 0.69565;    // -kChT0 / (kChT1 - kChT0): the horizon's screen height

float4 _ChDay;      // x dusk 0 (afternoon) .. 1 (golden sunset), y the calm amount, z boats on, w unused
float4 _ChPano;     // x ring pan 0..1 (camera yaw), y vertical lift (screen heights), z travel drift (screen heights), w unused
float4 _ChAir;      // rgb the haze colour props sink into (linear), w the runner's eased height (world y)
float4 _ChLight;    // xyz world direction of the key light (props and corner props), w unused
float4 _ChSlab;     // depth slab for the props: x / y view depth range mapped, z slab start, w slab depth
float4 _ChCityMap;  // x 1 when the baked panorama is set, y its top (screen height, bottom = 0), z 1 / width, w 1 / height
TEXTURE2D(_ChCity); SAMPLER(sampler_ChCity);   // the baked panorama: rgb colour, a = 1 solid, 0.5 water, 0 sky

// ---------------------------------------------------------------- the look wipe
half ChAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - ChLevel) < 0.5 ? amt : 0.0h;
}

// ---------------------------------------------------------------- palette (sRGB hex -> linear)
half3 ChInk()   { return NlHex(30, 38, 52); }
half ChDusk()   { return (half)saturate(_ChDay.x); }

// The sky at height Y (screen heights) through the day: teal over a pale aqua horizon in the afternoon, a turquoise
// zenith over peach, coral and rose at sunset (the second reference).
half3 ChSky(float Y)
{
    half d = ChDusk();
    float h = Y - kChHorizon;
    half3 zen = lerp(NlHex(44, 118, 128), NlHex(54, 140, 148), d);
    half3 mid = lerp(NlHex(86, 164, 160), NlHex(108, 186, 176), d);
    half3 low = lerp(NlHex(156, 206, 190), NlHex(250, 178, 128), d);
    half3 rim = lerp(NlHex(236, 214, 178), NlHex(255, 150, 128), d);
    half3 c = lerp(mid, zen, (half)smoothstep(0.08, 0.34, h));
    c = lerp(low, c, (half)smoothstep(0.0, 0.12, h));
    c = lerp(rim, c, (half)smoothstep(-0.01, 0.035, h));
    return c;
}

// The haze far things melt into (the horizon's colour).
half3 ChHaze() { return lerp(NlHex(176, 212, 196), NlHex(238, 190, 160), ChDusk()); }

// ---------------------------------------------------------------- panorama coordinates
// p = the screen point in screen heights, x from the centre. Returns (ring u, Y).
float2 ChRingAt(float2 suv)
{
    float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
    float px = (suv.x - 0.5) * A;
    return float2(frac(_ChPano.x + (px + _ChPano.z) / kChRing), suv.y + _ChPano.y);
}

float ChTanAt(float Y) { return kChT0 + Y * (kChT1 - kChT0); }

// The baked city at ring point (u, Y): rgb, a = cover; water = 1 on open water.
half4 ChCityRaw(float2 rp)
{
    if (_ChCityMap.x < 0.5 || rp.y > _ChCityMap.y || rp.y < 0.0) return 0;
    float2 uv = float2(rp.x, rp.y / _ChCityMap.y);
    return SAMPLE_TEXTURE2D_LOD(_ChCity, sampler_ChCity, uv, 0);
}

// Cover at screen height Y: above the horizon only towers meet the sky (alpha = coverage, anti-aliased); below it the
// ground covers everything and alpha 0.5 means open water.
half ChCover(half a, float Y) { return Y > kChHorizon + 0.002 ? a : saturate(a * 2.0h); }
half ChWater(half a) { return (half)(1.0 - saturate(abs(a - 0.5h) * 9.0h)) * (half)step(0.3, a); }

// The painting's colour at a screen point without its moving parts (sky + baked city): what props fade into.
half3 ChPaintingAt(float2 suv)
{
    float2 rp = ChRingAt(suv);
    half3 sky = ChSky(rp.y);
    half4 city = ChCityRaw(rp);
    half3 c = lerp(sky, city.rgb, ChCover(city.a, rp.y));
    return lerp(c, ChHaze(), 0.14h);
}

// Calm round the runner on screen: toward the haze, less contrast, so the legs always read first.
half3 ChCalm(half3 c, float2 suv, half amount)
{
    float2 dd = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
    half nearR = (half)(1.0 - smoothstep(0.1, 0.42, length(dd)));
    half k = saturate(amount * (0.35h + 0.65h * nearR));
    half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    half3 flat = lerp(c, l.xxx, 0.35h);
    return lerp(c, lerp(flat, ChHaze(), 0.35h), k);
}

// ---------------------------------------------------------------- a six-pointed Chicago star (distance, < 0 inside)
// r = the points' radius: the union of two equilateral triangles (inradius r / 2), one up, one down.
float ChStar(float2 p, float r)
{
    float ax = abs(p.x) * 0.866;
    float up = max(ax + p.y * 0.5, -p.y) - r * 0.5;
    float dn = max(ax - p.y * 0.5, p.y) - r * 0.5;
    return min(up, dn);
}

#endif
