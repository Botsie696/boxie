#ifndef VG_CP_COMMON_INCLUDED
#define VG_CP_COMMON_INCLUDED

// "Las Vegas Grand Prix" (MainScene prop camera 3.15, design 19 of the Neon levels): a LIVE night race on the Strip, as a
// comic-book panel. Same panorama technique as Chicago (ChCommon.hlsl): the city is baked once (Tools > Neon Levels >
// Las Vegas > Bake panorama) from a viewpoint 190 m over the circuit's infield as a 360 degree CYLINDRICAL panorama:
// ring u 0..1 = the bearing (0 north, clockwise), screen height Y -> tan(view elevation) = kVgT0 + Y * (kVgT1 - kVgT0).
// Two textures: _VgCity (rgb the day colour, a = 1 solid / 0.5 water / 0 sky) and _VgLights (rgb the night lights:
// windows, neon, the floodlit track, street lights; a = what moves there: 0.25 the race track - the F1 cars are drawn
// live on it - 0.5 the Sphere's LED skin - the eye - 0.75 LED screens, 1 neon that chases / cycles its colour).
// The level runs from Vegas daylight through golden hour into the neon night (_VgDay.x).
// VegasController writes the globals while the level is on screen; without it they are zero = no change anywhere.
// Colour rules: the track first. The painting is calmed round the runner; no red decoration on a leg (red = danger).

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

static const float VgLevel = 19.0;
static const float kVgT0 = -1.6;
static const float kVgT1 = 0.7;
static const float kVgCamH = 190.0;          // = VgCityPlan.CamHeight
static const float kVgRing = 2.7318;         // 2 pi / (kVgT1 - kVgT0)
static const float kVgHorizon = 0.69565;     // -kVgT0 / (kVgT1 - kVgT0)

float4 _VgDay;      // x time of day 0 daylight .. 0.45 golden hour .. 1 neon night, y calm, z cars on, w lights-out flash
float4 _VgPano;     // x ring pan 0..1 (camera yaw + orbit), y lift (screen heights), z travel slide (screen heights), w unused
float4 _VgAir;      // rgb the haze props sink into (linear), w the runner's eased height (world y)
float4 _VgLight;    // xyz world direction of the key light (props), w unused
float4 _VgSlab;     // depth slab for the props
float4 _VgCityMap;  // x 1 when the panorama is set, y its top (screen heights), z 1 / width, w 1 / height
TEXTURE2D(_VgCity); SAMPLER(sampler_VgCity);
TEXTURE2D(_VgLights); SAMPLER(sampler_VgLights);

// ---------------------------------------------------------------- the look wipe
half VgAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - VgLevel) < 0.5 ? amt : 0.0h;
}

// ---------------------------------------------------------------- the hour
half3 VgInk()     { return NlHex(26, 24, 48); }
half VgTime()     { return (half)saturate(_VgDay.x); }
half VgGold()     { half t = VgTime(); return (half)(smoothstep(0.1, 0.42, t) * (1.0 - smoothstep(0.55, 0.8, t))); }
half VgNight()    { return (half)smoothstep(0.5, 0.85, VgTime()); }   // evening is fully set by 0.85 (the level opens at 0.82)
// how bright the city's lights are: a little by day (the screens and the marquees never sleep), more at golden hour, all at night
half VgGlow()     { return (half)lerp(lerp(0.1, 0.42, (float)VgGold()), 1.65, (float)VgNight()); }

// The sky at screen height Y: a deep desert blue by day, peach and violet at golden hour, indigo with a magenta city glow
// at the horizon by night (the fourth reference).
half3 VgSky(float Y)
{
    half g = VgGold(), n = VgNight();
    float h = Y - kVgHorizon;
    half3 zen = lerp(lerp(NlHex(38, 98, 192), NlHex(58, 66, 148), g), NlHex(20, 26, 78), n);   // blue hour (the user's evening reference): deep navy up top
    half3 mid = lerp(lerp(NlHex(86, 156, 226), NlHex(170, 116, 168), g), NlHex(42, 56, 130), n);
    half3 low = lerp(lerp(NlHex(170, 210, 238), NlHex(255, 156, 112), g), NlHex(84, 74, 158), n);
    half3 rim = lerp(lerp(NlHex(240, 228, 206), NlHex(255, 200, 124), g), NlHex(196, 98, 168), n);   // the city's pink-violet glow on the horizon
    half3 c = lerp(mid, zen, (half)smoothstep(0.08, 0.36, h));
    c = lerp(low, c, (half)smoothstep(0.0, 0.13, h));
    c = lerp(rim, c, (half)smoothstep(-0.01, 0.035, h));
    return c;
}

half3 VgHaze() { return lerp(lerp(NlHex(226, 214, 196), NlHex(250, 182, 142), VgGold()), NlHex(62, 66, 136), VgNight()); }

// What the night does to the day's paint: cooler and much darker, warm at golden hour.
half3 VgNightTint()
{
    half3 t = lerp(half3(1.0h, 1.0h, 1.0h), half3(1.1h, 0.9h, 0.8h), VgGold());
    return lerp(t, half3(0.23h, 0.25h, 0.47h), VgNight());   // dusk: the buildings still read, blue-violet
}

// ---------------------------------------------------------------- panorama coordinates
float2 VgRingAt(float2 suv)
{
    float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
    float px = (suv.x - 0.5) * A;
    return float2(frac(_VgPano.x + (px + _VgPano.z) / kVgRing), suv.y + _VgPano.y);
}

float VgTanAt(float Y) { return kVgT0 + Y * (kVgT1 - kVgT0); }

half4 VgCityRaw(float2 rp)
{
    if (_VgCityMap.x < 0.5 || rp.y > _VgCityMap.y || rp.y < 0.0) return 0;
    float2 uv = float2(rp.x, rp.y / _VgCityMap.y);
    return SAMPLE_TEXTURE2D_LOD(_VgCity, sampler_VgCity, uv, 0);
}

half4 VgLightsRaw(float2 rp)
{
    if (_VgCityMap.x < 0.5 || rp.y > _VgCityMap.y || rp.y < 0.0) return 0;
    float2 uv = float2(rp.x, rp.y / _VgCityMap.y);
    return SAMPLE_TEXTURE2D_LOD(_VgLights, sampler_VgLights, uv, 0);
}

half VgCover(half a, float Y) { return Y > kVgHorizon + 0.002 ? a : saturate(a * 2.0h); }
half VgWater(half a) { return (half)(1.0 - saturate(abs(a - 0.5h) * 9.0h)) * (half)step(0.3, a); }
// the lights' alpha: what moves there (0.25 track, 0.5 Sphere, 0.75 screens, 1 chasing neon)
half VgId(half a, float id) { return (half)(1.0 - saturate(abs(a - id) * 8.0h)); }

// The painting at a screen point without its moving parts: what props fade into.
half3 VgPaintingAt(float2 suv)
{
    float2 rp = VgRingAt(suv);
    half3 sky = VgSky(rp.y);
    half4 city = VgCityRaw(rp);
    half3 lit = city.rgb * VgNightTint() + VgLightsRaw(rp).rgb * VgGlow() * 1.6h;   // the lights are stored halved
    half3 c = lerp(sky, lit, VgCover(city.a, rp.y));
    return lerp(c, VgHaze(), 0.12h);
}

// Calm round the runner on screen: toward the haze, less contrast, so the legs always read first.
half3 VgCalm(half3 c, float2 suv, half amount)
{
    float2 dd = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
    half nearR = (half)(1.0 - smoothstep(0.1, 0.42, length(dd)));
    half k = saturate(amount * (0.35h + 0.65h * nearR));
    half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    half3 flat = lerp(c, l.xxx, 0.35h);
    return lerp(c, lerp(flat, VgHaze(), 0.3h), k);
}

// ---------------------------------------------------------------- digits 0-9 (3 x 5, bit 14 = top left) for boards
static const int kVgDigit[10] = { 31599, 11415, 29671, 29647, 23497, 31183, 31215, 29266, 31727, 31695 };

half VgDigitAt(float2 q, int d, float aaT)
{
    if (q.x < 0.0 || q.y < 0.0 || q.x >= 3.0 || q.y >= 5.0) return 0;
    int2 c = int2((int)floor(q.x), (int)floor(q.y));
    int bit = c.y * 3 + (2 - c.x);   // y up from the bottom row; the top row is the high bits
    half lit = (half)((kVgDigit[clamp(d, 0, 9)] >> bit) & 1);
    float2 f = frac(q) - 0.5;
    return lit * SrFill(SrBox(f, float2(0.46, 0.46)), aaT);
}

// A letter A..Z (kNlFont) at q (texels, 3 x 5, y up).
half VgLetterAt(float2 q, int ch, float aaT)
{
    if (ch < 0 || q.x < 0.0 || q.y < 0.0 || q.x >= 3.0 || q.y >= 5.0) return 0;
    int2 c = int2((int)floor(q.x), (int)floor(q.y));
    int bit = c.y * 3 + (2 - c.x);   // y up from the bottom row; the top row is the high bits
    half lit = (half)((kNlFont[ch] >> bit) & 1);
    float2 f = frac(q) - 0.5;
    return lit * SrFill(SrBox(f, float2(0.46, 0.46)), aaT);
}

// A five-pointed star (distance, < 0 inside): r = point radius.
float VgStar5(float2 p, float r)
{
    const float2 k1 = float2(0.809016994, -0.587785252);
    const float2 k2 = float2(-k1.x, k1.y);
    p.x = abs(p.x);
    p -= 2.0 * max(dot(k1, p), 0.0) * k1;
    p -= 2.0 * max(dot(k2, p), 0.0) * k2;
    p.x = abs(p.x);
    p.y -= r;
    const float rf = 0.45;
    float2 ba = rf * float2(-k1.y, k1.x) - float2(0, 1);
    float h = clamp(dot(p, ba) / dot(ba, ba), 0.0, r);
    return length(p - ba * h) * sign(p.y * ba.x - p.x * ba.y);
}

// A hue (0..1) -> saturated rgb (neon).
half3 VgHue(float h)
{
    float3 k = saturate(abs(frac(h + float3(0.0, 2.0 / 3.0, 1.0 / 3.0)) * 6.0 - 3.0) - 1.0);
    return (half3)k;
}

#endif
