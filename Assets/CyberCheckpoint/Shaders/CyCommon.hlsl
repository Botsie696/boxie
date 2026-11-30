#ifndef CY_CP_COMMON_INCLUDED
#define CY_CP_COMMON_INCLUDED

// "Cyber City" (MainScene prop camera 3.12, design 13 of the Neon levels): a rain-soaked cyberpunk megacity at night -
// canyons of towers wrapped in neon, giant screens playing ads, skyways full of traffic, flying cars, hologram signs,
// rocks sprayed with neon art, violet mist far below. Built after the user's reference (a vertical neon canyon in rain)
// and their corner-prop reference (a tree of glowing CRT televisions on a trunk of cables).
// CyberController writes the globals while the level is on screen; without it they are zero = no change.
//
// Colour rules (the track first): the city is DARK (ink navy / violet) with neon accents; RED is kept for danger
// (obstacles) - decoration uses pink, magenta, cyan, electric blue, violet and amber only. Everything near the runner on
// screen is calmed (darker, less colour) so the legs always read first.

#include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

float4 _CyAir;     // rgb the mist (linear), w the runner's eased height (world y)
float4 _CyLight;   // xyz world direction of the key light (the magenta glow, upper left), w unused

static const float CyLevel = 13.0;

// 1 where this pixel is on Cyber City's side of the look wipe.
half CyAt(float2 suv)
{
    float level;
    half amt = NlAt(suv, level);
    return abs(level - CyLevel) < 0.5 ? amt : 0.0h;
}

// The five neon tubes of the city (never red). k in 0..1 picks one.
half3 CyNeon(float k)
{
    k = frac(k);
    return k < 0.26 ? NlHex(255, 46, 160)       // hot pink
         : k < 0.5  ? NlHex(34, 226, 255)       // cyan
         : k < 0.66 ? NlHex(170, 90, 255)       // violet
         : k < 0.82 ? NlHex(255, 190, 60)       // amber
         :            NlHex(70, 120, 255);      // electric blue
}

// A pseudo katakana: two to four bold strokes in a unit cell (q in 0..1). Returns the stroke distance (< 0 = ink).
float CyKanaD(float2 q, float seed)
{
    float h1 = NlHash1(seed), h2 = NlHash1(seed + 3.3), h3 = NlHash1(seed + 7.9), h4 = NlHash1(seed + 11.1);
    float d = 1e3;
    if (h1 > 0.35) d = min(d, SrSeg(q, float2(0.16, 0.84), float2(0.84, 0.84)));                         // the roof stroke
    if (h2 > 0.5)  d = min(d, SrSeg(q, float2(0.84, 0.84), float2(0.7, 0.4)));                           // its hook
    d = min(d, SrSeg(q, float2(0.5 + (h3 - 0.5) * 0.4, 0.95), float2(0.5 - (h4 - 0.5) * 0.3, 0.42)));    // a down stroke
    if (h3 > 0.45) d = min(d, SrSeg(q, float2(0.5, 0.5), float2(0.14, 0.08)));                           // a sweep left
    else           d = min(d, SrSeg(q, float2(0.5, 0.5), float2(0.86, 0.1)));                            // or right
    if (h4 > 0.6)  d = min(d, SrSeg(q, float2(0.2, 0.55), float2(0.8, 0.55)));
    if (h1 < 0.25) d = min(d, SrSeg(q, float2(0.22, 0.32), float2(0.32, 0.2)));                          // a tick
    if (h2 < 0.2)  d = min(d, abs(SrBox(q - 0.5, float2(0.3, 0.32))));                                   // a box (a kanji now and then)
    return d;
}

half CyKana(float2 q, float seed, float w, float aa) { return SrLine(CyKanaD(q, seed), w, aa); }

// One word of the pixel font (NeonCommon) centred at uv (uv 0..1 across the box, height share h of the box).
half CyWord(float2 uv, int word, float h)
{
    int n = NlWordLen(word);
    float tw = n * 4.0 - 1.0;
    float s = min(0.86 / tw, h / 5.0);
    float2 px = floor(float2((uv.x - 0.5) / s + tw * 0.5, (uv.y - 0.5) / s + 2.5));
    return NlText(int2(px), word);
}

// ---------------------------------------------------------------- the screens: what plays on them
// prog 0..7, uv 0..1 on the screen, seed per screen, t time, aa ~ a pixel in uv. Returns emissive colour (> 1 blooms).
//   0 a music visualiser (bars)          1 a giant eye ad, blinking, looking about     2 koi swimming in teal water
//   3 kana rain (columns scrolling)       4 a ramen ad: a bowl, steam, RAMEN           5 a synthwave sunset over a grid
//   6 a spinning holo logo, rings         7 a dancer silhouette under a strobe
half3 CyScreen(int prog, float2 uv, float seed, float t, float aa)
{
    half3 c = 0;
    float2 q = uv - 0.5;
    if (prog == 0)
    {
        c = lerp(NlHex(18, 6, 40), NlHex(40, 10, 70), (half)uv.y);
        float bi = floor(uv.x * 14.0);
        float bx = frac(uv.x * 14.0);
        float lvl = 0.25 + 0.6 * abs(sin(t * (2.0 + NlHash1(bi + seed) * 3.0) + bi * 0.7 + seed)) * (0.6 + 0.4 * sin(t * 0.7 + bi * 0.3));
        half bar = (half)(step(abs(bx - 0.5), 0.36) * step(uv.y, lvl) * step(0.08, uv.y));
        half seg = (half)step(0.3, frac(uv.y * 22.0));
        half3 bc = lerp(NlHex(34, 226, 255), NlHex(255, 46, 160), (half)saturate(uv.y * 1.3));
        c += bc * bar * seg * 1.7h;
        c += bc * (half)(step(abs(uv.y - lvl - 0.03), 0.012) * step(abs(bx - 0.5), 0.36)) * 1.5h;
    }
    else if (prog == 1)
    {
        c = lerp(NlHex(60, 10, 70), NlHex(10, 30, 70), (half)uv.y);
        float blink = smoothstep(0.92, 1.0, sin(t * 0.8 + seed * 7.0));
        float2 eq = q * float2(1.0, 1.7);
        float eye = SrEllipse(eq, float2(0.42, 0.25 * (1.0 - 0.95 * blink)));
        half inE = SrFill(eye, aa);
        c = lerp(c, NlHex(250, 240, 255) * 1.3h, inE);
        float2 look = float2(0.16 * sin(t * 0.5 + seed), 0.05 * sin(t * 0.37 + seed * 2.0));
        float iris = length(eq - look) - 0.17;
        c = lerp(c, NlHex(255, 46, 160) * 1.6h, SrFill(iris, aa) * inE);
        c = lerp(c, NlHex(10, 4, 20), SrFill(length(eq - look) - 0.08, aa) * inE);
        c = lerp(c, NlHex(255, 255, 255) * 2.0h, SrFill(length(eq - look - float2(-0.05, 0.05)) - 0.025, aa) * inE);
        c += NlHex(255, 46, 160) * SrLine(eye, 0.012, aa) * 1.4h;
    }
    else if (prog == 2)
    {
        c = lerp(NlHex(4, 40, 60), NlHex(10, 90, 110), (half)(0.5 + 0.5 * sin(uv.x * 9.0 + uv.y * 7.0 + t)));
        [unroll] for (int k = 0; k < 2; k++)
        {
            float ph = t * (0.5 + 0.2 * k) + seed + k * 3.1;
            float2 fc = float2(0.5 + 0.3 * cos(ph), 0.5 + 0.25 * sin(ph * 1.3));
            float2 dir = normalize(float2(-sin(ph), 1.3 * cos(ph * 1.3)) + 1e-4);
            float2 fq = float2(dot(uv - fc, dir), dot(uv - fc, float2(-dir.y, dir.x)));
            fq.y += 0.03 * sin(fq.x * 30.0 - t * 8.0);
            float body = SrEllipse(fq, float2(0.13, 0.05));
            float tail = SrSeg(fq, float2(-0.12, 0.0), float2(-0.2, 0.0)) - 0.03;
            half f = SrFill(min(body, tail), aa);
            half3 kc = k == 0 ? NlHex(255, 130, 40) : NlHex(255, 240, 240);
            kc = lerp(kc, NlHex(255, 60, 60), (half)step(0.6, SrNoise2(fq * 30.0 + k)) * 0.7h);
            c = lerp(c, kc * 1.4h, f);
        }
        c += NlHex(120, 255, 255) * (half)step(0.93, SrNoise2(uv * 18.0 + float2(t * 0.3, 0.0))) * 0.6h;
    }
    else if (prog == 3)
    {
        c = NlHex(6, 4, 22);
        float cols = 7.0;
        float ci = floor(uv.x * cols);
        float sp = 0.4 + NlHash1(ci + seed) * 0.8;
        float rows = 9.0;
        float sc = uv.y * rows + t * sp * 3.0;
        float ri = floor(sc);
        float2 gq = float2(frac(uv.x * cols), frac(sc));
        half g = CyKana(gq * 1.25 - 0.12, ri * 3.7 + ci * 13.0 + seed, 0.07, 0.05);
        float head = frac(-(t * sp * 0.4) + NlHash1(ci + seed * 3.0) - uv.y * 0.6);
        half3 gc = NlHash1(ci + seed) > 0.5 ? NlHex(255, 46, 160) : NlHex(34, 226, 255);
        c += gc * g * (half)(0.25 + 1.6 * pow(head, 6.0));
    }
    else if (prog == 4)
    {
        c = lerp(NlHex(255, 150, 40), NlHex(255, 60, 120), (half)uv.y) * 0.55h;
        float2 bq = (uv - float2(0.5, 0.4)) * float2(1.0, 1.4);
        float bowl = max(length(bq) - 0.3, bq.y - 0.02);
        c = lerp(c, NlHex(250, 245, 235) * 1.2h, SrFill(bowl, aa));
        c = lerp(c, NlHex(200, 40, 40), SrLine(length(bq) - 0.25, 0.015, aa) * (half)step(bq.y, 0.0) * SrFill(bowl, aa));
        c = lerp(c, NlHex(255, 220, 120) * 1.3h, SrFill(SrBox(bq - float2(0.0, 0.03), float2(0.29, 0.02)), aa));
        [unroll] for (int s = -1; s <= 1; s++)
        {
            float sy = uv.y - 0.48;
            float sx = uv.x - 0.5 - s * 0.1 - 0.03 * sin(sy * 25.0 - t * 3.0 + s);
            c += NlHex(255, 255, 255) * SrLine(sx, 0.01, aa) * (half)(step(0.0, sy) * step(sy, 0.28) * (1.0 - sy / 0.28)) * 0.9h;
        }
        c += NlHex(255, 250, 220) * CyWord(float2(uv.x, (uv.y - 0.82) * 3.0 + 0.5), 16, 0.6) * 1.8h;
    }
    else if (prog == 5)
    {
        c = lerp(NlHex(255, 90, 150), NlHex(40, 10, 80), (half)smoothstep(0.35, 1.0, uv.y));
        float2 sq = uv - float2(0.5, 0.42);
        half sun = SrFill(length(sq) - 0.22, aa);
        half cut = (half)step(0.45, frac(sq.y * 22.0 + t * 0.6)) * (half)step(sq.y, 0.08);
        c = lerp(c, lerp(NlHex(255, 220, 60), NlHex(255, 60, 140), (half)saturate(0.5 - sq.y * 2.5)) * 1.5h, sun * (1.0h - cut));
        if (uv.y < 0.42)
        {
            c = NlHex(16, 4, 40);
            float gy = 0.42 - uv.y;
            float persp = 0.04 / max(gy, 0.004);
            float gz = frac(persp + t * 0.8);
            float gx = frac((uv.x - 0.5) * persp * 6.0);
            half grid = (half)(1.0 - smoothstep(0.0, 0.08 + gy, min(gz, 1.0 - gz))) + (half)(1.0 - smoothstep(0.0, 0.06 + gy * 0.4, min(gx, 1.0 - gx)));
            c += NlHex(255, 46, 200) * saturate(grid) * 1.3h;
        }
    }
    else if (prog == 6)
    {
        c = NlHex(4, 10, 30);
        float a = t * 1.3 + seed;
        float2 rq = SrRot(q, a);
        float tri = max(abs(rq.x) * 0.866 + rq.y * 0.5, -rq.y) - 0.16;
        c += NlHex(34, 226, 255) * SrLine(tri, 0.012, aa) * 1.8h;
        float2 rq2 = SrRot(q, -a * 0.7);
        c += NlHex(255, 46, 160) * SrLine(SrBox(rq2, float2(0.2, 0.2)), 0.01, aa) * 1.5h;
        c += NlHex(170, 90, 255) * SrLine(length(q) - 0.36 - 0.02 * sin(t * 3.0), 0.008, aa) * 1.4h;
        c += NlHex(34, 226, 255) * (half)(0.25 * (1.0 - smoothstep(0.0, 0.4, length(q))));
    }
    else
    {
        half strobe = (half)(0.6 + 0.4 * step(0.5, frac(t * 2.0 + seed)));
        c = lerp(NlHex(40, 0, 70), NlHex(0, 40, 90), (half)uv.x) * strobe;
        float sw = sin(t * 3.0 + seed) * 0.1;
        float2 hq = uv - float2(0.5 + sw * 0.3, 0.72);
        float fig = length(hq) - 0.07;
        fig = min(fig, SrSeg(uv, float2(0.5 + sw * 0.3, 0.64), float2(0.5, 0.38)) - 0.05);
        fig = min(fig, SrSeg(uv, float2(0.5 + sw * 0.2, 0.6), float2(0.3 + sw, 0.78 + sw)) - 0.025);
        fig = min(fig, SrSeg(uv, float2(0.5 + sw * 0.2, 0.6), float2(0.72 - sw, 0.48 - sw)) - 0.025);
        fig = min(fig, SrSeg(uv, float2(0.5, 0.38), float2(0.38 - sw * 0.5, 0.1)) - 0.03);
        fig = min(fig, SrSeg(uv, float2(0.5, 0.38), float2(0.64 + sw * 0.5, 0.1)) - 0.03);
        c = lerp(c, NlHex(10, 0, 20), SrFill(fig, aa));
        c += NlHex(255, 46, 200) * SrLine(fig, 0.01, aa) * 1.6h;
    }
    // the screen itself: scanlines, a rolling bar, now and then a glitch tear
    c *= 0.82h + 0.18h * (half)step(0.5, frac(uv.y * 70.0));
    c *= 1.0h + 0.12h * (half)(1.0 - smoothstep(0.0, 0.06, abs(frac(uv.y - t * 0.15) - 0.5)));
    half glitch = (half)(step(0.985, NlHash1(floor(t * 6.0) + seed)) * step(abs(uv.y - NlHash1(floor(t * 6.0) + seed + 2.0)), 0.06));
    c = lerp(c, c.gbr * 1.4h, glitch);
    return c;
}

// TV static (the corner tree's screens and dead screens): coloured noise blocks in pink / cyan, flickering.
half3 CyStatic(float2 uv, float seed, float t)
{
    float2 cell = floor(uv * float2(28.0, 22.0));
    float f = floor(t * 12.0);
    float n = NlHash(cell + float2(f * 1.7, seed));
    float band = SrNoise2(float2(uv.y * 4.0 - t * 0.6, seed));
    half3 a = NlHex(255, 46, 190), b = NlHex(34, 220, 255);
    half3 c = lerp(a, b, (half)step(0.45, band + (n - 0.5) * 0.4));
    c *= (half)(0.35 + 0.9 * n);
    c = lerp(c, NlHex(255, 255, 255), (half)step(0.94, n) * 0.6h);
    return c * (0.85h + 0.15h * (half)step(0.5, frac(uv.y * 60.0)));
}

// Calm round the runner: a little darker and less colourful where the runner is on screen (dd = screen offset, aspect-correct).
half3 CyCalm(half3 c, float2 suv, half amount)
{
    float2 dd = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
    half nearR = (half)(1.0 - smoothstep(0.08, 0.36, length(dd)));
    half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
    half k = saturate(amount * (0.45h + 0.8h * nearR));
    return lerp(c, lerp(c, l.xxx, 0.55h) * 0.55h, k);
}

#endif
