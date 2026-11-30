// Levels 11-15 (MainScene prop camera 3.12): the animated painting behind everything, like the Spice Route's backdrop - a
// screen-filling quad at the far plane after the opaque scene (it only shows where nothing else was drawn).
//   1 Haunted (11)  a foggy green haunted night, a few sheet ghosts drifting up, crooked houses with flickering windows
//   3 Shore (12)    a teal sea with swells and foam on a curved beach, cruise ships from above, a lantern-lit promenade,
//                   rounded neon towers that dissolve into the sea fog as they rise
//   5 Offworld (13) a starry purple sky, planets, retro-futurist spires, a saucer tower, a monorail
//   6 Valley (14)   fields in perspective, a river, a natural mountain with lit and shaded faces, mist, clouds
//   7 Grimoire (15) a horned sorcerer reading a glowing book whose eyes follow the runner, twisted trees, gold glyphs
// Shore, Valley and Grimoire can use a painted picture as their base instead (NeonCheckpoints/Textures).
// A calm grade at the end keeps every painting behind the legs (level 10 style: the legs are the brightest thing).
// Driven by NeonLevelsController (_NlLook, _NlBackdrop). Nothing shows when the globals are zero.
Shader "NeonCheckpoints/Backdrop"
{
    Properties
    {
        _TexShore ("Shore Picture (optional)", 2D) = "black" {}
        _TexValley ("Valley Picture (optional)", 2D) = "black" {}
        _TexGrim ("Grimoire Picture (optional)", 2D) = "black" {}
        _TexOn ("Pictures On (shore, valley, grimoire)", Vector) = (0, 0, 0, 0)
        _TexAspect ("Picture Aspects", Vector) = (0.5625, 0.5625, 0.5625, 0)
        _GrimEyes ("Grimoire Eyes (uv: left xy, right zw)", Vector) = (0.46, 0.64, 0.54, 0.64)
        _GrimBook ("Grimoire Book (uv xy, glow radius, eye radius)", Vector) = (0.5, 0.33, 0.12, 0.012)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "NeonBackdrop"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float2 p = v.uv * 2.0 - 1.0;
                #if UNITY_REVERSED_Z
                    o.positionCS = float4(p, 1e-6, 1.0);
                #else
                    o.positionCS = float4(p, 1.0 - 1e-6, 1.0);
                #endif
                o.uv = v.uv;
                #if UNITY_UV_STARTS_AT_TOP
                    if (_ProjectionParams.x < 0) o.uv.y = 1.0 - o.uv.y;
                #endif
                return o;
            }

            float Wrap(float x, float period) { return (frac(x / period + 0.5) - 0.5) * period; }
            void Over(inout float3 c, float3 col, float k) { c = lerp(c, col, saturate(k)); }
            float Fill(float d, float aa) { return 1.0 - smoothstep(-aa, aa, d); }
            float Ln(float d, float w, float aa) { return 1.0 - smoothstep(w - aa, w + aa, abs(d)); }
            float H1(float x) { return NlHash1(x); }

            // ============================================================ 1 Haunted

            void GhostShape(float2 q, float t, float s, out float d, out float face)
            {
                float tail = saturate(-q.y / 4.0);
                float cx = sin(q.y * 1.3 + t * 3.0 + s * 6.0) * 0.5 * tail + sin(q.y * 3.1 - t * 4.0 + s) * 0.12 * tail;
                float x = q.x - cx;
                if (q.y > 0.0) d = length(float2(x, q.y)) - 1.0;
                else
                {
                    float hw = 1.0 + 0.3 * sin(tail * 3.1416) - 1.25 * pow(tail, 0.8);
                    // ragged hem flames along the tail
                    hw += 0.12 * sin(q.y * 5.0 - t * 6.0 + s * 3.0) * tail;
                    d = (abs(x) - max(hw, 0.0)) * 0.8;
                    d = max(d, -q.y - 4.0);
                }
                float arm1 = SrSeg(q, float2(-0.7, -0.55), float2(-1.35 + 0.15 * sin(t * 4.0 + s * 9.0), 0.35 + 0.3 * sin(t * 3.0 + s))) - 0.12 * saturate(1.2 - length(q - float2(-0.7, -0.55)) * 0.5);
                float arm2 = SrSeg(q, float2(0.7, -0.55), float2(1.3, 0.1 + 0.35 * sin(t * 3.5 + s * 4.0))) - 0.11 * saturate(1.2 - length(q - float2(0.7, -0.55)) * 0.5);
                d = min(d, min(arm1, arm2));
                float eyes = min(SrEllipse(q - float2(-0.36, 0.12), float2(0.15, 0.25)), SrEllipse(q - float2(0.36, 0.12), float2(0.15, 0.25)));
                float mouth = SrEllipse(q - float2(0.0, -0.5), float2(0.18 + 0.05 * sin(s * 7.0), 0.28 + 0.1 * sin(t * 5.0 + s * 3.0)));
                face = min(eyes, mouth);
            }

            void Ghosts(inout float3 c, float2 P, float W, float aa, float t, int layer, int count)
            {
                float rMin = layer == 0 ? 0.016 : layer == 1 ? 0.03 : 0.055;
                float rMax = layer == 0 ? 0.026 : layer == 1 ? 0.045 : 0.075;
                float alphaL = layer == 0 ? 0.5 : layer == 1 ? 0.55 : 0.32;
                float span = W + 0.6;
                [loop] for (int i = 0; i < count; i++)
                {
                    float s = i * 7.13 + layer * 31.7;
                    float h1 = H1(s), h2 = H1(s + 1.7), h3 = H1(s + 3.3), h4 = H1(s + 5.9);
                    float r = lerp(rMin, rMax, h1);
                    float speed = (0.025 + 0.05 * h2) * (layer == 2 ? 0.7 : 1.0);
                    float y = frac(h3 + t * speed) * 1.9 - 0.45;
                    float crazy = step(0.6, h4);
                    float x = h2 * span - 0.3 + sin(t * (0.5 + h1) + s) * 0.08 + cos(t * (0.9 + h3 * 0.8) + s * 3.0) * 0.04;
                    // loop-the-loops for the crazy ones
                    x += crazy * cos(t * 1.6 + s) * 0.07;
                    y += crazy * sin(t * 1.6 + s) * 0.07;
                    x = Wrap(P.x - x, span);
                    float2 d0 = float2(x, P.y - y);
                    if (dot(d0, d0) > r * r * 30.0) continue;
                    float tilt = -cos(t * (0.5 + h1) + s) * 0.35 - crazy * sin(t * 1.6 + s) * 0.6;
                    float2 q = SrRot(d0, -tilt) / r;
                    float d, face;
                    GhostShape(q, t, s, d, face);
                    float tail = saturate(-q.y / 4.0);
                    float bright = lerp(0.65, 1.25, H1(s + 8.1));
                    float3 tintC = h4 < 0.35 ? float3(0.75, 0.95, 0.6) : h4 < 0.6 ? float3(0.85, 0.98, 0.72) : h4 < 0.85 ? float3(0.7, 0.95, 0.85) : float3(0.95, 0.97, 0.85);
                    float fill = Fill(d * r, aa) * alphaL * (1.0 - tail * 0.85);
                    float core = saturate(1.0 - length(q - float2(0.0, 0.2)) * 0.35);
                    float sketch = 0.9 + 0.2 * SrNoise2(q * float2(3.0, 9.0) + s);
                    float3 gcol = tintC * bright * (0.7 + 0.4 * core) * sketch;
                    float glow = exp(-max(d, 0.0) * 1.6) * (1.0 - tail) * 0.28 * alphaL * bright;
                    c += tintC * glow * 0.6;
                    Over(c, gcol, fill);
                    float fm = Fill(face * r, aa) * step(q.y, 0.8) * step(-1.0, q.y) * fill / max(alphaL, 0.01);
                    Over(c, float3(0.2, 0.28, 0.16) * (0.6 + 0.2 * bright), fm * alphaL * 1.2);
                }
            }

            void Houses(inout float3 c, float2 P, float W, float aa, float t, float base, float scale, float seed, float3 ink, float haze)
            {
                float cw = 0.2 * scale;
                float px = P.x + seed * 3.1;
                float ci = floor(px / cw);
                [unroll] for (int k = -1; k <= 1; k++)
                {
                    float id = ci + k;
                    float lx = px - (id + 0.5) * cw;
                    float h = H1(id + seed), h2 = H1(id * 1.3 + seed + 4.0);
                    float w = cw * (0.32 + 0.14 * h2);
                    float bh = scale * (0.06 + 0.07 * h);
                    float lean = (h2 - 0.5) * 0.25;
                    float2 q = float2(lx - (P.y - base) * lean, P.y - base);
                    float body = SrBox(q - float2(0.0, bh * 0.5), float2(w, bh * 0.5));
                    float roofH = scale * (0.04 + 0.04 * h2);
                    float roof = max(abs(q.x) * roofH / (w * 1.15) + (q.y - bh - roofH), -(q.y - bh + 0.002));
                    float shape = min(body, roof);
                    // tower with a spire on some
                    if (h > 0.55)
                    {
                        float tx = w * 0.7 * (h2 > 0.5 ? 1.0 : -1.0);
                        float tw = w * 0.28, th = bh + roofH * 1.6;
                        shape = min(shape, SrBox(q - float2(tx, th * 0.5), float2(tw, th * 0.5)));
                        shape = min(shape, max(abs(q.x - tx) * 3.5 * scale / tw * 0.02 + (q.y - th - scale * 0.07), -(q.y - th)));
                    }
                    float chim = SrBox(q - float2(-w * 0.5, bh + roofH * 0.6), float2(w * 0.08, roofH * 0.5));
                    shape = min(shape, chim);
                    float inside = Fill(shape, aa);
                    if (inside < 0.001) continue;
                    float3 col = ink * (0.8 + 0.25 * SrNoise2(q * 60.0 + id));
                    // windows
                    float2 wq = float2(q.x / (w * 2.0) + 0.5, q.y / bh);
                    float2 wg = frac(wq * float2(3.0, 2.0));
                    float2 wi = floor(wq * float2(3.0, 2.0));
                    float lit = step(0.45, H1(wi.x * 3.0 + wi.y * 7.0 + id * 13.0 + seed));
                    float win = step(0.38, wg.x) * step(wg.x, 0.62) * step(0.35, wg.y) * step(wg.y, 0.7) * step(0.0, wq.x) * step(wq.x, 1.0) * step(0.05, wq.y) * step(wq.y, 0.95);
                    float fl = 0.7 + 0.3 * sin(t * 7.0 + id * 5.0 + wi.x) * sin(t * 2.3 + wi.y * 3.0);
                    col = lerp(col, lerp(float3(0.9, 0.85, 0.4), float3(0.6, 1.0, 0.5), H1(id + wi.x)) * fl, win * lit);
                    col = lerp(col, c, haze);
                    Over(c, col, inside);
                }
            }

            float3 Haunted(float2 P, float2 uv, float W, float aa, float t)
            {
                float2 gc = float2(W * 0.55, 0.58);
                float2 gd = (P - gc) * float2(1.3, 1.0);
                float g = exp(-dot(gd, gd) * 4.5);
                float3 c = lerp(float3(0.03, 0.06, 0.05), float3(0.1, 0.17, 0.12), saturate(uv.y * 0.5 + 0.25));
                c = lerp(c, float3(0.46, 0.58, 0.34), g * 0.6);
                // swirling ectoplasm smoke, drifting up
                float2 sp = P * float2(2.4, 1.7) + float2(0.0, -t * 0.06);
                float2 warp = float2(SrFbm(sp + t * 0.04), SrFbm(sp + 5.2 - t * 0.03));
                float smoke = SrFbm(sp * 1.4 + warp * 2.0);
                c += float3(0.22, 0.36, 0.2) * smoothstep(0.42, 0.85, smoke) * (0.3 + g * 0.7);
                // long curling wisps
                float wisp = sin(P.y * 9.0 + warp.x * 6.0 + P.x * 3.0 - t * 0.6);
                c += float3(0.18, 0.3, 0.16) * smoothstep(0.93, 1.0, wisp) * smoothstep(0.3, 0.7, smoke);
                // dark corners (the painting's vignette)
                float vig = smoothstep(0.35, 1.0, length((uv - 0.5) * float2(1.0, 1.3)));
                c *= 1.0 - vig * 0.55;

                Ghosts(c, P, W, aa, t, 0, 7);
                // fog banks drifting across, thickest low down (between the far ghosts and the houses)
                float fogA = SrFbm(float2(P.x * 2.2 + t * 0.035, P.y * 5.0 + 3.0));
                float fogB = SrFbm(float2(P.x * 3.5 - t * 0.025, P.y * 8.0 + 9.0));
                float3 fogC = float3(0.36, 0.48, 0.38);
                c = lerp(c, fogC, smoothstep(0.45, 0.8, fogA) * 0.45 * (1.0 - smoothstep(0.35, 0.95, P.y)));
                Houses(c, P, W, aa, t, 0.12, 0.8, 11.0, float3(0.05, 0.08, 0.06), 0.35);
                Ghosts(c, P, W, aa, t, 1, 3);
                c = lerp(c, fogC, smoothstep(0.5, 0.85, fogB) * 0.35);
                Houses(c, P, W, aa, t, -0.02, 1.25, 3.0, float3(0.035, 0.05, 0.04), 0.25);
                // ground fog rolling over the near houses, and an overall haze
                c = lerp(c, fogC * 0.9, smoothstep(0.3, 0.75, SrFbm(float2(P.x * 4.0 + t * 0.05, P.y * 12.0))) * 0.5 * (1.0 - smoothstep(0.0, 0.25, P.y)));
                c = lerp(c, fogC * 0.7, 0.18);
                // floating motes
                float2 mp = P * 55.0 + float2(0.0, -t * 1.5);
                float2 mi = floor(mp);
                float mote = step(0.985, NlHash(mi)) * Fill(length(frac(mp) - 0.5) - 0.12, 0.08);
                c += float3(0.5, 0.9, 0.5) * mote * (0.5 + 0.5 * sin(t * 3.0 + NlHash(mi + 2.0) * 20.0));
                return c;
            }

            // ============================================================ 3 Shore
            // Aerial night shore: a teal sea with swells rolling onto a curved beach, cruise ships seen from above (decks, lit
            // cabins, foam wakes), a lantern-lit promenade, and the neon city as rounded towers that dissolve into the sea fog
            // as they rise (no hard tops); the far city is only a glow in the mist.

            float ShoreX(float y, float W) { return W * 0.55 + 0.32 * (y - 0.3) + 0.04 * sin(y * 5.0 + 1.0); }

            void Ship(inout float3 c, float2 P, float aa, float t, float2 at, float len, float ang)
            {
                float2 q = SrRot(P - at, -ang) / len;   // along +x, length 1, bow at +0.5
                if (abs(q.x) > 1.7 || abs(q.y) > 0.7) return;
                float behind = -q.x - 0.42;
                if (behind > 0.0)
                {
                    float spread = behind * 0.3 + 0.04;
                    float edgeW = abs(abs(q.y) - spread);
                    float foam = (1.0 - smoothstep(0.0, 0.03 + behind * 0.03, edgeW)) + (1.0 - smoothstep(0.0, spread, abs(q.y))) * 0.4;
                    foam *= (1.0 - smoothstep(0.1, 1.2, behind)) * (0.55 + 0.45 * SrNoise2(q * float2(12.0, 30.0) + float2(t * 2.0, 0.0)));
                    c = lerp(c, float3(0.78, 0.93, 0.9), saturate(foam) * 0.5);
                }
                c += float3(1.0, 0.75, 0.45) * exp(-length(q * float2(1.0, 2.6)) * 4.0) * 0.1;
                float hull = SrBox(q - float2(-0.08, 0.0), float2(0.36, 0.1)) - 0.03;
                hull = min(hull, max(SrEllipse(q - float2(0.28, 0.0), float2(0.24, 0.13)), -(q.x - 0.26)));
                float inH = Fill(hull * len, aa);
                if (inH < 0.001) return;
                float3 col = float3(0.78, 0.8, 0.83);
                float d1 = SrBox(q - float2(-0.1, 0.0), float2(0.3, 0.075)) - 0.01;
                float d2 = SrBox(q - float2(-0.08, 0.0), float2(0.2, 0.05)) - 0.01;
                col = lerp(col, float3(0.9, 0.91, 0.93), Fill(d1 * len, aa));
                col = lerp(col, float3(0.97, 0.97, 0.99), Fill(d2 * len, aa));
                col = lerp(col, float3(0.15, 0.62, 0.68), Fill((SrBox(q - float2(-0.3, 0.0), float2(0.05, 0.035)) - 0.008) * len, aa));
                col = lerp(col, float3(0.7, 0.15, 0.15), Fill(SrEllipse(q - float2(0.04, 0.0), float2(0.035, 0.026)) * len, aa));
                float rows = step(0.065, abs(q.y)) * step(abs(q.y), 0.11) * step(abs(q.x + 0.06), 0.4);
                float cab = step(0.45, frac(q.x * 42.0)) * rows;
                col = lerp(col, float3(1.0, 0.8, 0.45) * 1.25, cab * step(0.25, NlHash(float2(floor(q.x * 42.0), sign(q.y)))));
                col *= 1.0 - Ln(hull * len, 0.0008, aa) * 0.45;
                Over(c, col, inH);
            }

            void CityTowers(inout float3 c, float lx, float y, float W, float aa, float t, float3 fog)
            {
                float cw = 0.075, ch = 0.11;
                float colI = floor(lx / cw);
                float fx = frac(lx / cw);
                float j = floor(y / ch);
                [unroll] for (int k = 0; k <= 2; k++)
                {
                    float2 id = float2(colI, j - k);
                    float h = NlHash(id + 3.1), h2 = NlHash(id + 8.7), h3 = NlHash(id + 1.3);
                    float baseY = id.y * ch + h3 * ch * 0.3;
                    if (h < 0.22 || lx < ShoreX(baseY, W) + 0.2 + 0.05 * h2) continue;   // the promenade stays open
                    float th = ch * (1.2 + 2.3 * h);
                    float w0 = 0.1 + 0.12 * h2, w1 = 0.9 - 0.1 * h;
                    float ty = y - baseY;
                    if (ty < 0.0 || ty > th || fx < w0 || fx > w1) continue;
                    float u = (fx - w0) / (w1 - w0);
                    float v = ty / th;
                    float round_ = sin(u * 3.1416);
                    float3 colr = lerp(float3(0.04, 0.09, 0.1), float3(0.12, 0.2, 0.21), round_);
                    float2 wg = frac(float2(u * 7.0, ty * 140.0));
                    float2 wi = floor(float2(u * 7.0, ty * 140.0));
                    float lit = step(0.45, NlHash(wi + id * 7.0));
                    float win = step(0.25, wg.x) * step(wg.x, 0.75) * step(0.3, wg.y) * step(wg.y, 0.7);
                    colr = lerp(colr, (NlHash(wi + 2.0) < 0.85 ? float3(1.0, 0.72, 0.42) : float3(0.5, 1.0, 0.95)) * (0.5 + 0.5 * round_), win * lit * 0.85);
                    colr = lerp(colr, colr * 0.6, step(0.82, frac(ty * 35.0)));
                    colr += float3(0.25, 1.0, 0.9) * Ln(v - (0.35 + 0.3 * h2), 0.006, 0.004) * step(0.5, h) * 0.7;
                    if (h2 > 0.55)
                    {
                        float sx = u - (h > 0.6 ? 0.25 : 0.75);
                        float band = step(abs(sx), 0.12) * step(0.22, v) * step(v, 0.78);
                        float g = NlHanzi(float2(sx / 0.24 + 0.5, frac(ty / 0.035)), floor(ty / 0.035) + id.x * 5.0 + id.y, 0.1, 0.12);
                        colr = lerp(colr, float3(0.2, 0.02, 0.04), band);
                        colr += float3(1.0, 0.2, 0.25) * band * (g * 1.4 + 0.1);
                    }
                    colr = lerp(colr, fog, smoothstep(0.5, 1.0, v) * 0.85);   // the top dissolves into the fog
                    colr = lerp(colr, fog, saturate(baseY * 0.55));          // far towers are hazier
                    c = colr;
                }
            }

            float3 Shore(float2 P, float2 uv, float W, float aa, float t)
            {
                float y = P.y;
                float PX = 1.8;
                float lx = frac((P.x + 0.3) / PX) * PX;
                float3 fog = float3(0.3, 0.52, 0.5);
                float xs = ShoreX(y, W);
                float landEnd = xs + 1.15;
                float sd = lx - xs;
                // sea
                float depth = saturate(-sd * 2.5);
                float3 c = lerp(float3(0.2, 0.52, 0.5), float3(0.06, 0.27, 0.3), depth);
                float ph = -sd * 70.0 - t * 1.3 + SrNoise2(float2(y * 6.0, lx * 4.0)) * 4.0;
                c = lerp(c, float3(0.75, 0.92, 0.88), smoothstep(0.85, 1.0, sin(ph)) * (1.0 - smoothstep(0.0, 0.3, -sd)) * 0.5);
                c += float3(0.05, 0.1, 0.1) * (SrNoise2(float2(lx * 40.0 - t * 0.3, y * 120.0)) - 0.5);
                float2 si = floor(P * float2(140.0, 180.0));
                c += float3(0.5, 0.8, 0.75) * step(0.995, NlHash(si)) * (0.5 + 0.5 * sin(t * 4.0 + NlHash(si + 1.0) * 30.0)) * step(sd, 0.0);
                float2 bp = float2(lx * 22.0 + t * 0.12, y * 26.0);
                float2 bi = floor(bp);
                float boat = step(0.95, NlHash(bi)) * Fill(length((frac(bp) - 0.5) * float2(1.0, 1.8)) - 0.1, 0.08) * step(sd, -0.1);
                c += lerp(float3(1.0, 0.8, 0.5), float3(1.0, 0.45, 0.5), NlHash(bi + 4.0)) * boat * 0.7;
                Ship(c, float2(lx, y), aa, t, float2(ShoreX(0.22, W) - 0.22 + 0.02 * sin(t * 0.05), 0.22), 0.17, 0.5);
                Ship(c, float2(lx, y), aa, t, float2(ShoreX(0.6, W) - 0.3 + 0.03 * sin(t * 0.03 + 1.0), 0.6), 0.1, 0.45);
                // beach, people, umbrellas, then the promenade
                float roll = 0.01 * sin(t * 0.8 + y * 5.0);
                if (sd > -roll && lx < landEnd)
                {
                    float3 sand = lerp(float3(0.6, 0.54, 0.45), float3(0.4, 0.36, 0.32), saturate(sd * 10.0));
                    sand = lerp(sand, float3(0.3, 0.45, 0.42), (1.0 - saturate((sd + roll) * 50.0)) * 0.7);
                    sand *= 0.9 + 0.15 * SrNoise2(float2(lx * 80.0, y * 100.0));
                    float2 cp = float2(lx * 150.0, y * 190.0);
                    float2 ci = floor(cp);
                    float person = step(0.8, NlHash(ci)) * step(0.02, sd) * step(sd, 0.12) * Fill(length(frac(cp) - 0.5) - 0.22, 0.15);
                    sand = lerp(sand, lerp(float3(0.1, 0.1, 0.12), float3(0.85, 0.3, 0.3), step(0.85, NlHash(ci + 7.0))), person);
                    float2 up = float2(lx * 48.0, y * 60.0);
                    float2 ui = floor(up);
                    float umb = step(0.86, NlHash(ui + 3.0)) * Fill(length(frac(up) - 0.5) - 0.3, 0.12) * step(0.03, sd) * step(sd, 0.11);
                    float3 uc = NlHash(ui) < 0.45 ? float3(1.0, 0.55, 0.25) : NlHash(ui) < 0.75 ? float3(1.0, 0.3, 0.3) : float3(0.95, 0.95, 0.9);
                    sand = lerp(sand, uc, umb);
                    if (sd > 0.13)
                    {
                        sand = lerp(float3(0.12, 0.18, 0.19), float3(0.17, 0.23, 0.24), NlHash(floor(float2(lx * 60.0, y * 60.0))));
                        float2 lp = float2(lx * 55.0, y * 55.0);
                        float2 li = floor(lp);
                        float lamp = step(0.88, NlHash(li + 21.0));
                        float r = length(frac(lp) - 0.5);
                        sand += lerp(float3(1.0, 0.65, 0.35), float3(1.0, 0.4, 0.55), NlHash(li + 2.0)) * lamp * (exp(-r * 5.0) * 0.45 + Fill(r - 0.07, 0.08) * 1.1);
                    }
                    c = sand;
                }
                float foam = Ln(sd + roll, 0.005 + 0.004 * SrNoise2(float2(y * 40.0, t * 0.5)), aa) + Ln(sd + 0.022 + roll * 1.4, 0.0025, aa) * 0.7;
                c = lerp(c, float3(0.95, 1.0, 0.98), saturate(foam) * step(lx, landEnd));
                CityTowers(c, lx, y, W, aa, t, fog);
                // the far side melts into fog (no skyline band), sea mist drifting through
                float fogK = smoothstep(0.55, 1.0, y) * 0.75 + smoothstep(0.55, 0.85, SrFbm(float2(P.x * 3.0 + t * 0.02, y * 6.0))) * 0.15;
                c = lerp(c, fog, saturate(fogK));
                c += float3(1.0, 0.7, 0.5) * step(0.985, NlHash(floor(P * float2(160.0, 220.0)))) * smoothstep(0.72, 0.92, y) * 0.45;
                return c;
            }

            // ============================================================ 5 Offworld

            float3 Planet(float2 P, float2 at, float r, float3 a, float3 b, float aa, float t, inout float cover)
            {
                float2 q = (P - at) / r;
                float d = length(q);
                float band = sin(q.y * 9.0 + SrNoise2(q * 3.0) * 2.0);
                float3 col = lerp(a, b, band * 0.5 + 0.5);
                col *= 0.55 + 0.6 * saturate(dot(normalize(float3(q, sqrt(saturate(1.0 - d * d)))), normalize(float3(-0.5, 0.6, 0.6))));
                float crater = step(0.75, NlHash(floor(q * 6.0))) * Fill(length(frac(q * 6.0) - 0.5) - 0.22, 0.1);
                col *= 1.0 - crater * 0.25;
                cover = Fill(d * r - r, aa);
                return col;
            }

            void Spires(inout float3 c, float2 P, float aa, float t, float base, float scale, float seed, float3 haze, float hazeK, int layer)
            {
                float cw = 0.11 * scale;
                float px = P.x + seed;
                float id = floor(px / cw);
                float lx = frac(px / cw) - 0.5;
                float h = H1(id + seed * 3.0), h2 = H1(id * 1.9 + seed + 2.0);
                float w = (0.18 + 0.2 * h2);
                float th = scale * (0.25 + 0.4 * h);
                float y = P.y - base;
                float ux = lx / w;
                float d = abs(lx) - w;
                // cylinder body with a rounded capsule top and a needle on some
                float capR = w * cw;
                float body = max(d * cw, y - th);
                float cap = length(float2(lx * cw, (y - th) * 1.0)) - capR * (h2 > 0.5 ? 1.4 : 1.0);
                float needle = max(abs(lx * cw) - 0.002 * scale, max(y - th - scale * 0.12 * h2, -(y - th)));
                float s = min(min(body, cap), needle);
                s = max(s, -y);
                float inside = Fill(s, aa);
                if (inside < 0.001) return;
                float3 col = lerp(float3(0.1, 0.35, 0.38), float3(0.2, 0.55, 0.5), ux * 0.5 + 0.5);
                col *= 0.6 + 0.55 * saturate(1.0 - abs(ux + 0.3));
                float2 wg = frac(float2(ux * 4.0, y / scale * 40.0));
                float2 wi = floor(float2(ux * 4.0, y / scale * 40.0));
                float lit = step(0.35, NlHash(wi + id * 9.0 + seed));
                float win = step(0.2, wg.x) * step(wg.x, 0.8) * step(0.3, wg.y) * step(wg.y, 0.75) * step(y, th);
                float3 wc = NlHash(wi + 2.0) < 0.6 ? float3(1.0, 0.72, 0.25) : NlHash(wi + 2.0) < 0.85 ? float3(1.0, 0.4, 0.2) : float3(0.5, 1.0, 0.6);
                col = lerp(col, wc * 1.2, win * lit);
                // deco rings
                float ring = Ln(frac(y / (scale * 0.08)) - 0.5, 0.06, 0.05) * step(y, th);
                col = lerp(col, float3(0.95, 0.75, 0.3), ring * 0.7);
                // a vertical red neon sign on some
                if (h2 > 0.62 && layer > 0)
                {
                    float band = step(abs(ux - 0.45), 0.2) * step(th * 0.3, y) * step(y, th * 0.85);
                    float cellH = 0.05 * scale;
                    float g = NlHanzi(float2((ux - 0.45) / 0.4 + 0.5, frac(y / cellH)), floor(y / cellH) + id, 0.1, 0.12);
                    col = lerp(col, float3(0.3, 0.02, 0.05), band);
                    col += float3(1.0, 0.25, 0.25) * band * (g * 1.8 + 0.2) * (0.9 + 0.1 * sin(t * 9.0 + id));
                }
                // ink outline
                col *= 1.0 - Ln(s, 0.0015 * scale, aa) * 0.7;
                col *= 0.92 + 0.12 * SrNoise2(P * float2(400.0, 60.0));   // gouache hatching
                col = lerp(col, haze, hazeK);
                Over(c, col, inside);
            }

            float3 Offworld(float2 P, float2 uv, float W, float aa, float t)
            {
                float3 c = lerp(float3(0.35, 0.08, 0.3), float3(0.04, 0.02, 0.08), smoothstep(0.2, 0.95, uv.y));
                float neb = SrFbm(P * float2(3.0, 4.0) + float2(t * 0.005, 0.0));
                c += float3(0.22, 0.04, 0.24) * smoothstep(0.5, 0.85, neb) * smoothstep(0.3, 0.8, uv.y);
                c += float3(0.1, 0.05, 0.25) * smoothstep(0.55, 0.9, SrFbm(P * 6.0 + 4.0));
                float2 si = floor(P * 220.0);
                float star = step(0.992, NlHash(si)) * (0.5 + 0.5 * sin(t * 4.0 + NlHash(si + 1.0) * 40.0));
                c += float3(1.0, 0.95, 0.85) * star * smoothstep(0.45, 0.7, uv.y);
                float cover;
                float3 pc = Planet(P, float2(Wrap(P.x - W * 0.22, 1.6) + P.x, 0.83), 0.055, float3(0.95, 0.75, 0.25), float3(0.85, 0.55, 0.2), aa, t, cover);
                Over(c, pc, cover);
                pc = Planet(P, float2(Wrap(P.x - W * 0.8, 1.6) + P.x, 0.74), 0.035, float3(0.6, 0.8, 0.85), float3(0.85, 0.85, 0.9), aa, t, cover);
                Over(c, pc, cover);
                float3 haze = float3(0.45, 0.2, 0.45);
                Spires(c, P, aa, t, 0.3, 0.75, 9.0, haze, 0.68, 0);
                // the saucer tower
                float2 sq = float2(Wrap(P.x - W * 0.5, 1.6), P.y);
                float stalk = SrBox(sq - float2(0.0, 0.35), float2(0.03, 0.3));
                float saucer = SrEllipse(sq - float2(0.0, 0.66), float2(0.14, 0.04));
                float dome = SrEllipse(sq - float2(0.0, 0.7), float2(0.06, 0.06));
                float sd = min(min(stalk, saucer), dome);
                float sIn = Fill(sd, aa);
                float3 scol = float3(0.15, 0.5, 0.45) * (0.7 + 0.5 * saturate(1.0 - abs(sq.x / 0.12)));
                float ringBand = step(abs(sq.y - 0.66), 0.018) * step(saucer, 0.0);
                int2 tp = int2((int)floor((sq.x + 0.1) * 160.0), (int)floor((sq.y - 0.66 + 0.016) * 160.0));
                float txt = NlText(tp, 10);
                scol = lerp(scol, float3(1.0, 0.7, 0.3), ringBand);
                scol = lerp(scol, float3(0.3, 1.0, 0.4) * 1.8, ringBand * txt);
                float2 wg = frac(float2(sq.x * 120.0, sq.y * 90.0));
                scol = lerp(scol, float3(1.0, 0.75, 0.3) * 1.2, step(0.5, NlHash(floor(float2(sq.x * 120.0, sq.y * 90.0)))) * step(0.3, wg.x) * step(wg.x, 0.7) * step(0.3, wg.y) * step(wg.y, 0.7) * step(stalk, 0.0));
                scol += float3(0.4, 1.0, 0.5) * Ln(sq.y - 0.62, 0.003, aa) * step(abs(sq.x), 0.12);
                scol *= 1.0 - Ln(sd, 0.0015, aa) * 0.7;
                Over(c, scol, sIn);
                Spires(c, P, aa, t, 0.12, 1.1, 2.0, haze, 0.38, 1);
                // the street glow and the monorail
                float street = smoothstep(0.16, 0.0, P.y);
                c = lerp(c, float3(0.95, 0.35, 0.18) * (0.8 + 0.3 * SrNoise2(P * float2(30.0, 80.0))), street);
                float railY = 0.1;
                c = lerp(c, float3(0.15, 0.08, 0.2), step(abs(P.y - railY + 0.012), 0.004));
                float trainX = Wrap(P.x - (frac(t * 0.05) * 2.4 - 0.6), 2.4);
                float2 tq = float2(trainX, P.y - railY);
                float train = SrBox(tq - float2(-0.12, 0.012), float2(0.14, 0.014)) - 0.006;
                float nose = SrEllipse(tq - float2(0.02, 0.012), float2(0.03, 0.02));
                float tr = min(train, nose);
                float3 tcol = float3(0.2, 0.55, 0.65);
                tcol = lerp(tcol, float3(1.0, 0.85, 0.5) * 1.3, step(0.5, frac(tq.x * 90.0)) * step(abs(tq.y - 0.015), 0.004) * step(tq.x, -0.01));
                tcol = lerp(tcol, float3(0.95, 0.5, 0.2), step(abs(tq.y - 0.004), 0.002));
                tcol *= 1.0 - Ln(tr, 0.0015, aa) * 0.7;
                Over(c, tcol, Fill(tr, aa));
                c += float3(1.0, 0.9, 0.6) * exp(-length((tq - float2(0.05, 0.01)) * float2(1.0, 3.0)) * 40.0) * 1.2;
                // flying cars with light trails
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float fy = 0.35 + 0.08 * i + 0.02 * sin(t * 0.5 + i);
                    float dir = fmod(i, 2.0) < 1.0 ? 1.0 : -1.0;
                    float fx = Wrap(P.x - (frac(t * (0.03 + 0.01 * i) * dir + H1(i)) * (W + 0.4) - 0.2), W + 0.4);
                    float trail = exp(-abs(P.y - fy) * 900.0) * saturate(1.0 + fx * dir * 8.0) * step(fx * dir, 0.0);
                    float head = exp(-length(float2(fx, P.y - fy)) * 600.0);
                    c += (fmod(i, 3.0) < 1.0 ? float3(1.0, 0.4, 0.3) : float3(0.4, 1.0, 0.9)) * (trail * 0.35 + head * 1.5);
                }
                return c;
            }

            // ============================================================ 6 Valley
            // Looking down into a green valley: fields in true perspective (they shrink and haze toward the horizon), a winding
            // river, villages, cloud shadows; a big mountain on the right whose ridge is a natural noisy profile with a lit
            // west face and a shaded east face, its foot melting into valley mist; a soft dark cliff framing the left; a far
            // blue plain under drifting clouds.

            float3 Fields(float2 fp, float t)
            {
                float2 g = fp * float2(1.2, 1.9) + float2(SrNoise2(fp * 0.7), SrNoise2(fp * 0.7 + 9.0)) * 0.9;   // warped: irregular fields
                float2 gi = floor(g), gf = frac(g);
                float f1 = 8.0, f2 = 8.0;
                float2 best = 0;
                [unroll] for (int vy = -1; vy <= 1; vy++)
                [unroll] for (int vx = -1; vx <= 1; vx++)
                {
                    float2 o = float2(vx, vy);
                    float2 pt = o + float2(NlHash(gi + o), NlHash(gi + o + 17.0)) * 0.8 + 0.1 - gf;
                    float dd = dot(pt, pt);
                    if (dd < f1) { f2 = f1; f1 = dd; best = gi + o; } else if (dd < f2) f2 = dd;
                }
                float hp = NlHash(best);
                float3 c = hp < 0.3 ? float3(0.45, 0.68, 0.2) : hp < 0.55 ? float3(0.62, 0.8, 0.26) : hp < 0.8 ? float3(0.34, 0.55, 0.18) : float3(0.76, 0.84, 0.36);
                c *= 0.92 + 0.16 * NlHash(best + 5.0);
                c *= 0.95 + 0.1 * SrNoise2(g * 6.0);
                float ra = NlHash(best + 3.0) * 3.14;
                c *= 0.95 + 0.05 * sin(dot(g, float2(cos(ra), sin(ra))) * 40.0);
                float edge = sqrt(f2) - sqrt(f1);
                c = lerp(c, float3(0.22, 0.4, 0.16), smoothstep(0.05, 0.015, edge) * 0.55);
                c = lerp(c, lerp(float3(0.12, 0.3, 0.1), float3(0.22, 0.42, 0.15), SrNoise2(g * 9.0)), step(0.86, NlHash(best + 9.0)));   // woods
                // villages: a few white houses in some fields
                float2 vp = g * 9.0;
                float vil = step(0.9, NlHash(best + 13.0)) * step(0.55, NlHash(floor(vp))) * Fill(length(frac(vp) - 0.5) - 0.22, 0.12);
                c = lerp(c, lerp(float3(0.95, 0.93, 0.86), float3(0.55, 0.32, 0.22), step(0.6, NlHash(floor(vp) + 1.0))), vil);
                // the river and a road
                float rx = 0.9 * sin(fp.y * 0.35) + 0.35 * sin(fp.y * 0.9 + 1.0);
                float glint = 0.75 + 0.25 * sin(fp.y * 8.0 - t * 1.5);
                c = lerp(c, float3(0.55, 0.74, 0.72) * glint, Fill(abs(fp.x - rx) - 0.035, 0.02));
                c = lerp(c, float3(0.86, 0.83, 0.7), Fill(abs(fp.x - (rx + 1.4 + 0.4 * sin(fp.y * 0.6))) - 0.01, 0.012) * 0.7);
                // moving cloud shadows
                float cs = SrFbm(fp * 0.25 + float2(t * 0.03, t * 0.012));
                c *= 1.0 - smoothstep(0.52, 0.75, cs) * 0.3;
                return c;
            }

            float3 Valley(float2 P, float2 uv, float W, float aa, float t)
            {
                float y = uv.y;
                float sx = (uv.x - _NlBackdrop.x) * W;      // screen x: the mountains frame the screen
                // sky
                float3 c = lerp(float3(0.66, 0.76, 0.8), float3(0.45, 0.6, 0.74), smoothstep(0.86, 1.0, y));
                float horizon = 0.8;
                if (y < horizon)
                {
                    float d = horizon - y;
                    float zf = 1.0 / (d + 0.07);
                    float2 fp = float2((P.x - W * 0.5) * zf * 3.6 + _NlBackdrop.z * 4.0, zf * 3.2 + _NlBackdrop.w * 3.0);
                    float3 fl = Fields(fp, t);
                    float haze = saturate((zf - 1.4) / 9.0);
                    c = lerp(fl, float3(0.62, 0.74, 0.74), haze * 0.9);
                }
                // the far blue plain at the horizon with bright fields
                float plain = smoothstep(0.76, 0.8, y) * (1.0 - smoothstep(0.84, 0.87, y));
                float3 pc = lerp(float3(0.32, 0.5, 0.68), float3(0.62, 0.78, 0.4), step(0.62, SrFbm(float2(P.x * 14.0, y * 60.0))) * 0.7);
                c = lerp(c, lerp(pc, float3(0.62, 0.74, 0.78), 0.35), plain);
                // a low, hazy far range on the horizon only (never over the valley floor)
                float far1 = 0.8 + 0.035 * (1.0 - abs(SrNoise2(float2(P.x * 6.0, 2.0)) * 2.0 - 1.0)) + 0.02 * SrFbm(float2(P.x * 3.0, 7.0));
                float far2 = 0.8 + 0.018 * SrFbm(float2(P.x * 9.0 + 4.0, 3.0));
                c = lerp(c, float3(0.5, 0.62, 0.7), Fill(y - far1, aa) * step(0.79, y) * 0.75);
                c = lerp(c, float3(0.42, 0.56, 0.6), Fill(y - far2, aa) * step(0.79, y) * 0.8);
                // low mist drifting through the valley
                float mist = SrFbm(float2(P.x * 3.0 + t * 0.03, y * 9.0));
                c = lerp(c, float3(0.88, 0.93, 0.92), smoothstep(0.55, 0.85, mist) * 0.35 * smoothstep(0.2, 0.45, y) * (1.0 - smoothstep(0.7, 0.8, y)));
                // big clouds across the top: bright tops, grey undersides, drifting
                float cl2 = SrFbm(float2(P.x * 2.0 + t * 0.012, y * 3.2)) + (y - 0.88) * 2.6;
                float cloud = smoothstep(0.58, 0.72, cl2) * 0.85;
                float3 cloudC = lerp(float3(0.5, 0.56, 0.6), float3(0.97, 0.97, 0.96), smoothstep(0.55, 0.95, cl2 + (y - 0.92) * 1.5));
                c = lerp(c, cloudC, cloud);
                // birds circling
                [unroll] for (int i = 0; i < 3; i++)
                {
                    float a = t * 0.3 + i * 2.1;
                    float2 bp = float2(W * (0.3 + 0.2 * i) + cos(a) * 0.08, 0.55 + sin(a) * 0.03 + 0.05 * i);
                    float2 dd = float2(sx - bp.x, P.y - bp.y);
                    float flap = 0.5 + 0.4 * sin(t * 6.0 + i);
                    float wing = min(SrSeg(dd, float2(-0.008, 0.006 * flap), 0), SrSeg(dd, 0, float2(0.008, 0.006 * flap))) - 0.0008;
                    Over(c, float3(0.08, 0.1, 0.08), Fill(wing, aa));
                }
                return c;
            }

            // ============================================================ 7 Grimoire

            float Arc(float2 q, float2 c, float R, float a0, float a1, float w0, float w1)
            {
                float2 d = q - c;
                float a = atan2(d.y, d.x);
                float k = saturate((a - a0) / (a1 - a0));
                float inside = step(min(a0, a1), a) * step(a, max(a0, a1));
                float dd = abs(length(d) - R) - lerp(w0, w1, k);
                return inside > 0.5 ? dd : 1e3;
            }

            // A twisted branch growing from an edge: its centre line is a function of x (cheap), tapering.
            float Branch(float2 P, float x0, float y0, float len, float slope, float thick, float seed, float t)
            {
                float dx = (P.x - x0) * sign(len);
                if (dx < 0.0 || dx > abs(len)) return 1e3;
                float k = dx / abs(len);
                float cy = y0 + slope * dx + 0.03 * sin(dx * 28.0 + seed) + 0.012 * sin(dx * 70.0 + seed * 3.0) + 0.004 * sin(t * 0.8 + seed) * k;
                return abs(P.y - cy) - thick * (1.0 - k * 0.92);
            }

            float3 Grimoire(float2 P, float2 uv, float W, float aa, float t)
            {
                // painterly teal ground, lighter round the figure
                float2 cc = float2(W * 0.5, 0.5);
                float lightK = exp(-dot((P - cc) * float2(1.6, 1.0), (P - cc) * float2(1.6, 1.0)) * 3.0);
                float3 c = lerp(float3(0.07, 0.2, 0.2), float3(0.36, 0.6, 0.52), lightK);
                c *= 0.9 + 0.18 * SrFbm(P * float2(6.0, 9.0));
                c += float3(0.05, 0.08, 0.06) * (NlHash(floor(P * 300.0)) - 0.5);
                // floating gold swirls and candles
                [unroll] for (int i = 0; i < 16; i++)
                {
                    float s = i * 3.71;
                    float sxp = H1(s) < 0.5 ? H1(s + 7.0) * W * 0.3 : W * (0.7 + 0.3 * H1(s + 7.0));   // mostly beside the figure
                    float2 sp = float2(Wrap(P.x - sxp, W + 0.2), P.y - frac(H1(s + 1.0) + t * 0.01 * (1.0 + H1(s + 2.0))) * 1.2 + 0.1);
                    float r = length(sp);
                    if (r > 0.09) continue;
                    float a = atan2(sp.y, sp.x) + t * 0.5 * (H1(s + 4.0) - 0.5);
                    float sw = abs(frac(a / 6.2832 - r * 30.0) - 0.5) / 30.0;
                    Over(c, float3(0.86, 0.66, 0.3), Ln(sw, 0.0018, aa) * step(r, 0.05 + 0.025 * H1(s + 5.0)) * 0.8);
                }
                [unroll] for (int j = 0; j < 6; j++)
                {
                    float s = j * 5.13 + 2.0;
                    float2 cp = float2(Wrap(P.x - (H1(s) * W), W + 0.2), P.y - (0.45 + 0.45 * H1(s + 1.0) + 0.015 * sin(t * 0.7 + s)));
                    float candle = SrBox(cp, float2(0.006, 0.022));
                    Over(c, float3(0.95, 0.8, 0.5), Fill(candle, aa));
                    float2 fq = cp - float2(0.002 * sin(t * 11.0 + s), 0.032);
                    c += float3(1.0, 0.7, 0.3) * (Fill(SrEllipse(fq, float2(0.004, 0.009)), aa) * 1.5 + exp(-length(fq) * 60.0) * 0.4);
                }

                // ---- the sorcerer (huge, centred, breathing; reads, then lifts his eyes to you) ----
                float breathe = 1.0 + 0.012 * sin(t * 1.1);
                float2 Pr = float2((uv.x - _NlBackdrop.x) * W, P.y);   // the giant and the frame stay put on screen: he always faces you
                float2 q = (Pr - float2(W * 0.5, 0.5)) / (0.46 * breathe);
                float look = smoothstep(0.2, 0.5, sin(t * 0.35)) ;   // 0 reading, 1 looking up at you
                float2 headC = float2(0.0, 0.42 - 0.04 * (1.0 - look));
                float3 ink = float3(0.05, 0.1, 0.11);
                // cloak
                float cloak = max(abs(q.x) - (0.34 + (0.2 - q.y) * 0.55), q.y - (0.24 + 0.025 * abs(sin(q.x * 40.0))));
                cloak = min(cloak, SrEllipse(q - float2(0.0, 0.2), float2(0.42, 0.1)));
                float3 robe = float3(0.08, 0.16, 0.17) * (0.8 + 0.4 * SrNoise2(q * float2(14.0, 3.0)));
                float emb = abs(frac(atan2(q.y + 0.1, q.x) * 1.6 - length(q) * 9.0) - 0.5);
                robe = lerp(robe, float3(0.55, 0.45, 0.25), Ln(emb, 0.04, 0.05) * step(abs(q.x), 0.22) * step(-0.15, q.y) * step(q.y, 0.15) * 0.35);
                Over(c, robe, Fill(cloak * 0.46, aa));
                // a shaggy fur mantle over the shoulders
                float2 mq = q - float2(0.0, 0.2);
                float mang = atan2(mq.y, mq.x);
                float mantle = SrEllipse(mq, float2(0.33, 0.13)) - 0.03 * pow(abs(sin(mang * 11.0)), 3.0) * step(mq.y, 0.02);
                float3 mfur = float3(0.16, 0.24, 0.22) * (0.7 + 0.5 * SrNoise2(float2(mang * 30.0, length(mq) * 25.0)));
                Over(c, mfur, Fill(mantle * 0.46, aa));
                // horns
                float2 hq = float2(abs(q.x), q.y) - headC;
                float horn = Arc(hq, float2(0.28, 0.16), 0.16, -1.1, 3.14, 0.008, 0.05);
                horn = min(horn, Arc(hq, float2(0.36, 0.05), 0.07, -3.14, -1.9, 0.004, 0.012));
                float3 hornC = float3(0.14, 0.2, 0.22) * (0.85 + 0.15 * step(0.5, frac(atan2(hq.y - 0.16, hq.x - 0.28) * 5.0))) * (0.8 + 0.3 * saturate((hq.y - 0.1) * 3.0));
                float hr = (length(hq - float2(0.28, 0.16)) - 0.16) / 0.05;                       // across the horn: -1 inner .. +1 outer
                hornC *= 0.7 + 0.5 * smoothstep(-0.8, 0.9, hr);                                   // round: lit outer curve, dark inner
                hornC *= 0.8 + 0.25 * step(0.5, frac(atan2(hq.y - 0.16, hq.x - 0.28) * 9.0));      // ridges
                Over(c, hornC, Fill(horn * 0.46, aa));
                Over(c, ink, Ln(horn * 0.46, 0.0015, aa) * 0.8);
                // ears
                float2 eq = SrRot(hq - float2(0.24, 0.02), 0.35);
                float ear = SrEllipse(eq, float2(0.15, 0.04));
                Over(c, float3(0.22, 0.3, 0.28), Fill(ear * 0.46, aa));
                Over(c, float3(0.75, 0.42, 0.25), Fill(SrEllipse(eq - float2(0.01, 0.0), float2(0.11, 0.018)) * 0.46, aa) * 0.8);
                // shaggy head with a long snout and beard
                float2 hd = q - headC;
                float ang = atan2(hd.y, hd.x);
                // fur spikes all round, longer below the eyes (the shaggy goat face of the reference)
                float spikes = 0.035 * pow(abs(sin(ang * 9.0)), 3.0) * smoothstep(0.4, -0.7, sin(ang)) + 0.01 * abs(sin(ang * 23.0));
                float head = SrEllipse(hd - float2(0.0, 0.01), float2(0.19, 0.15)) - spikes;
                float tufts = min(SrSeg(float2(abs(hd.x), hd.y), float2(0.14, -0.03), float2(0.23, -0.15)) - 0.03, SrSeg(float2(abs(hd.x), hd.y), float2(0.12, -0.08), float2(0.17, -0.22)) - 0.022);
                float snout = SrEllipse(hd - float2(0.0, -0.14), float2(0.058, 0.17));
                float beard = max(abs(hd.x) * 2.6 + (hd.y + 0.22), -(hd.y + 0.45)) + 0.012 * sin(hd.y * 90.0 + hd.x * 40.0);
                float face = min(min(min(head, tufts), snout), beard * 0.6);
                float strands = SrNoise2(float2(ang * 34.0, length(hd) * 22.0));
                float3 fur = lerp(float3(0.18, 0.27, 0.25), float3(0.36, 0.48, 0.42), strands);
                fur *= 0.8 + 0.35 * smoothstep(-0.25, 0.1, hd.y);                                           // lit from the book below
                fur = lerp(fur, float3(0.62, 0.66, 0.54), step(beard * 0.6, 0.0) * step(hd.y, -0.22) * 0.75);   // pale beard
                fur = lerp(fur, float3(0.1, 0.15, 0.14), Fill(min(SrEllipse(hd - float2(-0.075, 0.03), float2(0.07, 0.05)), SrEllipse(hd - float2(0.075, 0.03), float2(0.07, 0.05))) * 0.46, aa * 3.0) * 0.6);   // deep sockets
                fur += float3(0.6, 0.35, 0.1) * exp(-length(hd - float2(0.0, -0.35)) * 6.0) * 0.25;            // book light on the chin
                Over(c, fur, Fill(face * 0.46, aa));
                // glowing eyes that follow the runner
                float2 target = float2(_NlEye.x * W, _NlEye.y);
                [unroll] for (int k = -1; k <= 1; k += 2)
                {
                    float2 ec = headC + float2(0.075 * k, 0.03);
                    float2 ed = q - ec;
                    float eye = SrEllipse(ed, float2(0.05, 0.034));
                    float2 dirE = target - (float2(W * 0.5, 0.5) + ec * 0.46);
                    float2 pup = normalize(dirE + 1e-4) * float2(0.022, 0.012) * look + float2(0.0, -0.012) * (1.0 - look);
                    float lid = ed.y - (0.022 - 0.02 * (1.0 - look)) - ed.x * 0.55 * k;   // angry brow, low at the inner corner
                    float3 eyeC = float3(1.0, 0.72, 0.18) * 1.3;
                    float inE = Fill(eye * 0.46, aa) * Fill(lid * 0.46, aa);
                    Over(c, eyeC, inE);
                    Over(c, float3(0.2, 0.06, 0.02), Fill(SrEllipse(ed - pup, float2(0.014, 0.018)) * 0.46, aa) * inE);
                    c += float3(1.0, 0.6, 0.15) * exp(-length(ed) * 30.0) * 0.35;
                    Over(c, ink, Ln(lid * 0.46, 0.0025, aa) * step(abs(ed.x), 0.06) * step(abs(ed.y), 0.05));
                }
                // the open book, glowing; a page turns now and then
                float2 bq = q - float2(0.0, -0.2);
                float book = SrBox(bq, float2(0.3, 0.16));
                float3 page = lerp(float3(0.95, 0.55, 0.2), float3(1.0, 0.8, 0.45), saturate(1.0 - length(bq) * 2.5));
                float glyph = Ln(frac(bq.y * 22.0) - 0.5, 0.12, 0.1) * step(0.5, NlHash(floor(float2(bq.x * 26.0, bq.y * 22.0))));
                page = lerp(page, float3(0.55, 0.22, 0.08), glyph * 0.6 * step(0.02, abs(bq.x)));
                page = lerp(page, float3(0.5, 0.2, 0.08), Ln(bq.x, 0.004, aa));
                float flip = frac(t * 0.12);
                float pw = cos(saturate(flip * 6.0) * 3.1416);   // the turning page's width, +1 right .. -1 left
                float turning = step(flip, 0.17) * step(0.0, bq.x * sign(pw)) * step(abs(bq.x), 0.3 * abs(pw)) * step(abs(bq.y), 0.155);
                page = lerp(page, float3(1.0, 0.88, 0.6), turning * 0.8);
                Over(c, float3(0.35, 0.12, 0.06), Fill((book - 0.012) * 0.46, aa));
                Over(c, page * 1.25, Fill(book * 0.46, aa));
                c += float3(1.0, 0.55, 0.2) * exp(-length(bq * float2(0.8, 1.2)) * 3.0) * 0.25;
                // knobbly hands on the book
                [unroll] for (int m = -1; m <= 1; m += 2)
                {
                    float2 hq2 = bq - float2(0.3 * m, -0.02);
                    float hand = SrEllipse(hq2, float2(0.07, 0.09));
                    hand = min(hand, SrSeg(hq2, float2(0.0, 0.05), float2(-0.08 * m, 0.1)) - 0.02);
                    hand = min(hand, SrSeg(hq2, float2(0.0, 0.0), float2(-0.1 * m, 0.03)) - 0.02);
                    float3 skin = float3(0.38, 0.5, 0.42) * (0.8 + 0.3 * SrNoise2(hq2 * 40.0));
                    Over(c, skin, Fill(hand * 0.46, aa));
                }
                // embers rising from the pages
                float2 ep = float2(q.x * 30.0, q.y * 30.0 - t * 1.2);
                float ember = step(0.97, NlHash(floor(ep))) * Fill(length(frac(ep) - 0.5) - 0.12, 0.1) * step(-0.1, q.y) * step(q.y, 0.5) * step(abs(q.x), 0.35);
                c += float3(1.0, 0.65, 0.25) * ember;

                // ---- twisted trees framing the edges and the bottom ----
                float tree = 1e3;
                float dl = P.x - (_NlBackdrop.x * W);   // trees ride the yaw too (they are part of the painting)
                float2 TP = Pr;
                [unroll] for (int b = 0; b < 5; b++)
                {
                    float s = b * 2.3 + 1.0;
                    tree = min(tree, Branch(TP, -0.01, 0.12 + 0.2 * b, W * (0.18 + 0.14 * H1(s)), 0.5 * (H1(s + 1.0) - 0.2), 0.008, s, t));
                    tree = min(tree, Branch(TP, W + 0.01, 0.2 + 0.19 * b, -W * (0.16 + 0.14 * H1(s + 2.0)), 0.5 * (H1(s + 3.0) - 0.2), 0.008, s + 5.0, t));
                }
                float trunkL = Pr.x - (0.018 + 0.012 * sin(P.y * 9.0));
                float trunkR = (W - 0.018 + 0.012 * sin(P.y * 7.0 + 2.0)) - Pr.x;
                tree = min(tree, min(trunkL, trunkR));
                float bush = SrFbm(float2(P.x * 9.0, P.y * 6.0)) - 0.5 + (P.y - 0.08) * 6.0;
                float mound = SrEllipse(Pr - float2(W * 0.5, -0.05), float2(W * 0.45, 0.12));
                Over(c, float3(0.03, 0.07, 0.07), Fill(tree, aa));
                Over(c, float3(0.04, 0.1, 0.09), Fill(bush * 0.02, aa) * step(abs(P.x - W * 0.5), W * 0.5 + 1.0) * step(0.25, abs(P.x - W * 0.5) / max(W, 0.01)));
                // the hill with the book's warm light on it, and the little cat
                float3 hill = lerp(float3(0.1, 0.22, 0.14), float3(0.55, 0.5, 0.22), saturate(1.0 - length((Pr - float2(W * 0.5, 0.06)) * float2(1.0, 3.0)) * 3.0));
                Over(c, hill, Fill(mound, aa));
                float2 cq = (Pr - float2(W * 0.6, 0.075)) / 0.03;
                float cat = min(SrEllipse(cq, float2(0.55, 0.75)), length(cq - float2(0.05, 0.95)) - 0.42);
                cat = min(cat, max(abs(cq.x - 0.25) * 2.0 + (cq.y - 1.55), -(cq.y - 1.1)));
                cat = min(cat, max(abs(cq.x + 0.2) * 2.0 + (cq.y - 1.55), -(cq.y - 1.1)));
                float tailA = cq.x - 0.5;
                cat = min(cat, abs(length(cq - float2(1.0, 0.3 + 0.1 * sin(t * 2.0))) - 0.5) - 0.12 + step(cq.y, 0.2) * 9.0);
                Over(c, float3(0.04, 0.05, 0.05), Fill(cat * 0.03, aa));
                return c;
            }

            // ============================================================ painted base images (optional)
            // Drop Shore.png / Valley.png / Grimoire.png (your own or licensed art) in NeonCheckpoints/Textures and run
            // Tools > Neon Levels > Build Assets: the picture becomes the base and these layers keep it alive. Without a
            // picture the procedural painting above is used.
            TEXTURE2D(_TexShore); SAMPLER(sampler_TexShore);
            TEXTURE2D(_TexValley); SAMPLER(sampler_TexValley);
            TEXTURE2D(_TexGrim); SAMPLER(sampler_TexGrim);
            float4 _TexOn;      // x shore, y valley, z grimoire: 1 = a picture is assigned
            float4 _TexAspect;  // width / height of each picture
            float4 _GrimEyes;   // the sorcerer's eye centres in the picture (uv): xy left, zw right
            float4 _GrimBook;   // xy book centre (uv), z book glow radius, w eye radius (uv height)

            float Sway() { return sin(_NlBackdrop.x * 5.818); }   // yaw parallax as a gentle sway (pictures don't wrap)

            float2 CoverUV(float2 uv, float sa, float ia)
            {
                float2 q = uv - 0.5;
                if (sa < ia) q.x *= sa / ia; else q.y *= ia / sa;
                q.x += (0.5 - 0.5 * min(sa / ia, 1.0)) * 0.85 * Sway();
                return q + 0.5;
            }

            float2 ScreenOfImage(float2 iu, float sa, float ia)
            {
                float2 q = iu - 0.5;
                q.x -= (0.5 - 0.5 * min(sa / ia, 1.0)) * 0.85 * Sway();
                if (sa < ia) q.x /= sa / ia; else q.y /= ia / sa;
                return q + 0.5;
            }

            float3 ShoreImage(float2 uv, float W, float t)
            {
                float2 iu = CoverUV(uv, W, _TexAspect.x);
                float3 b = SAMPLE_TEXTURE2D(_TexShore, sampler_TexShore, iu).rgb;
                float lum = dot(b, float3(0.3, 0.59, 0.11));
                float sea = saturate(((b.g + b.b) * 0.5 - b.r - 0.03) * 8.0) * (1.0 - smoothstep(0.5, 0.75, lum));
                float2 n = float2(SrNoise2(iu * float2(40.0, 80.0) + float2(t * 0.35, t * 0.2)), SrNoise2(iu * float2(40.0, 80.0) + 7.0 - t * 0.3)) - 0.5;
                float3 c = lerp(b, SAMPLE_TEXTURE2D(_TexShore, sampler_TexShore, iu + n * 0.0035).rgb, sea);
                c += float3(0.55, 0.8, 0.75) * smoothstep(0.93, 1.0, sin((iu.x - iu.y * 0.5) * 140.0 - t * 2.0 + SrNoise2(iu * 25.0) * 6.0)) * sea * 0.1;
                float warm = smoothstep(0.55, 0.85, lum) * step(sea, 0.3);
                c *= lerp(1.0, 0.85 + 0.3 * sin(t * 3.0 + NlHash(floor(iu * 260.0)) * 40.0), warm * 0.5);
                c = lerp(c, float3(0.32, 0.52, 0.5), smoothstep(0.5, 0.85, SrFbm(iu * float2(3.0, 5.0) + float2(t * 0.02, 0.0))) * 0.22 * smoothstep(0.3, 1.0, iu.y));
                return c;
            }

            float3 ValleyImage(float2 uv, float W, float t)
            {
                float2 iu = CoverUV(uv, W, _TexAspect.y);
                float top = smoothstep(0.7, 0.9, iu.y);
                float3 c = SAMPLE_TEXTURE2D(_TexValley, sampler_TexValley, iu + float2(sin(t * 0.05) * 0.01 * top, 0.0)).rgb;
                c *= 1.0 - smoothstep(0.52, 0.75, SrFbm(iu * float2(3.0, 4.0) + float2(t * 0.025, t * 0.01))) * 0.22 * (1.0 - top);
                float mist = SrFbm(float2(iu.x * 3.0 + t * 0.03, iu.y * 9.0));
                c = lerp(c, float3(0.88, 0.93, 0.92), smoothstep(0.55, 0.85, mist) * 0.25 * smoothstep(0.15, 0.4, iu.y) * (1.0 - smoothstep(0.6, 0.75, iu.y)));
                float cl = SrFbm(float2(iu.x * 2.0 + t * 0.012, iu.y * 3.0)) + (iu.y - 0.85) * 2.5;
                return lerp(c, float3(0.95, 0.96, 0.95), smoothstep(0.55, 0.75, cl) * 0.4);
            }

            float3 GrimImage(float2 uv, float W, float t)
            {
                float ia = _TexAspect.z;
                float2 iu = CoverUV(uv, W, ia);
                float2 ctr = _GrimBook.xy + float2(0.0, 0.15);
                float2 dc = iu - ctr;
                float br = 0.006 * sin(t * 1.1) * exp(-dot(dc, dc) * 12.0);   // breathing
                float3 c = SAMPLE_TEXTURE2D(_TexGrim, sampler_TexGrim, ctr + dc * (1.0 - br)).rgb;
                float warm = smoothstep(0.35, 0.6, c.r - c.b * 0.8);
                c *= lerp(1.0, 0.85 + 0.3 * sin(t * 9.0 + NlHash(floor(iu * 60.0)) * 30.0), warm * 0.3);   // candles flicker
                float bd = length((iu - _GrimBook.xy) * float2(ia, 1.0));
                c += float3(1.0, 0.55, 0.2) * exp(-bd / max(_GrimBook.z, 1e-3) * 2.0) * (0.1 + 0.07 * sin(t * 1.7));
                float rE = max(_GrimBook.w, 1e-3);
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float2 e = k == 0 ? _GrimEyes.xy : _GrimEyes.zw;
                    float2 es = ScreenOfImage(e, W, ia);
                    float2 dir = normalize(float2((_NlEye.x - es.x) * W, _NlEye.y - es.y) + 1e-4);
                    float2 d = float2((iu.x - e.x) * ia, iu.y - e.y);
                    float inE = Fill(length(d) - rE, rE * 0.15);
                    c = lerp(c, float3(1.0, 0.72, 0.2) * 1.15, inE);
                    c = lerp(c, float3(0.15, 0.05, 0.02), Fill(length((d - dir * rE * 0.45) * float2(1.4, 1.0)) - rE * 0.42, rE * 0.1) * inE);
                    c += float3(1.0, 0.6, 0.15) * exp(-length(d) / rE * 1.5) * 0.25;
                }
                return c;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float level;
                half amt = NlAt(input.uv, level);
                if (amt < 0.001h || level < 0.5 || level > 7.5) return half4(0, 0, 0, 0);   // 8 = the finale draws its own backdrop
                int L = (int)(level + 0.5);
                float aspect = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 uv = input.uv;
                uv.x += _NlBackdrop.x;
                float2 P = float2(uv.x * aspect, uv.y);
                float aa = max(fwidth(P.y), 1e-4) * 1.2;
                float3 c;
                [branch] if (L == 1) c = Haunted(P, uv, aspect, aa, t);
                else if (L == 3) c = _TexOn.x > 0.5 ? ShoreImage(input.uv, aspect, t) : Shore(P, uv, aspect, aa, t);
                else if (L == 5) c = Offworld(P, uv, aspect, aa, t);
                else if (L == 6) c = _TexOn.y > 0.5 ? ValleyImage(input.uv, aspect, t) : Valley(P, uv, aspect, aa, t);
                else c = _TexOn.z > 0.5 ? GrimImage(input.uv, aspect, t) : Grimoire(P, uv, aspect, aa, t);
                // calm grade: the painting stays behind the legs (a little less colour, a veil of the level's air)
                float3 calmCol = L == 1 ? float3(0.12, 0.2, 0.16) : L == 3 ? float3(0.25, 0.42, 0.42) : L == 5 ? float3(0.2, 0.1, 0.25) : L == 6 ? float3(0.66, 0.74, 0.74) : float3(0.15, 0.3, 0.28);
                float lumC = dot(c, float3(0.299, 0.587, 0.114));
                c = lerp(c, lumC.xxx, 0.15);
                c = lerp(c, calmCol, L == 6 ? 0.18 : 0.14);
                float3 lin = SrLin((half3)max(c, 0.0));
                return half4(lin * amt, amt);
            }
            ENDHLSL
        }
    }
}
