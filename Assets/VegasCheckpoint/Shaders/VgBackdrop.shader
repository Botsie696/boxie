// "Las Vegas Grand Prix" (3.15, design 19): the backdrop - the Strip as a comic panel, a 360 degree panorama the camera's
// yaw turns (VgCommon.hlsl explains the ring), alive:
//   sky        deep desert blue -> golden hour (a low sun in the west) -> indigo night with stars, a moon and a magenta
//              city glow (_VgDay.x); comic cumulus, few (the desert), purple-lit at night
//   show       fireworks over the skyline (rockets rising, peonies, chrysanthemums, gold willows, rings, crossettes,
//              palms - VegasController spawns them where the camera looks), searchlights sweeping and the Luxor's sky
//              beam at night, airliners from the airport with their lights, the TV helicopter over the race leader (its
//              spotlight at night), a blimp with a scrolling LED band
//   city       the baked Strip (_VgCity) dimmed toward night, its baked lights (_VgLights) brighter and brighter: lit
//              windows, neon crowns, the floodlit track, street lights; the LED screens play, the neon chases and cycles
//   the race   20 F1 cars drawn live on the track (_VgCar), each in its team's livery, speed lines behind, sparks and
//              blinking red rain lights at night; the start gantry's five red lights (_VgRace)
//   Sphere     its LED skin is a giant eye that always looks at the runner (_VgEye), blinking, with a changing iris
//   water      the Bellagio lake shimmers and its fountains dance (_VgJet, _VgFountain); pools glint
// A haze veil and a calm round the runner keep the track the clearest thing on screen.
Shader "VegasCheckpoint/Backdrop"
{
    Properties
    {
        _Calm ("Calm: near runner, veil, sharpen, unused", Vector) = (0.42, 0.08, 0.45, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "VgBackdrop"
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
            #include "Assets/VegasCheckpoint/Shaders/VgCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Calm;
            CBUFFER_END

            float4 _VgCar[20];      // xy ground position (m), zw heading
            float4 _VgCarB[20];     // x team, y speed (m/s), z braking, w shown
            float4 _VgRace;         // x red lights on (0-5), y racing, z lights-out flash, w on the grid
            float4 _VgGantry;       // x ring x (screen heights), y Y, z screen heights per metre there
            float4 _VgEye;          // xyz where the Sphere's eye looks (unit, the city's frame), w lid open 0..1
            float4 _VgEyeB;         // x iris style, y pupil 0..1, z on
            float4 _VgFw[8];        // x ring x, y burst Y, z age (s), w type
            float4 _VgFwB[8];       // x hue, y size (screen heights), z seed, w rise time (s)
            float4 _VgJet[24];      // x ring x, y base Y, z screen heights per metre, w 0..1 along the arc
            float4 _VgFountain;     // x pattern, y time in the show, z amount, w on
            float4 _VgLife[6];      // xy ring point, zw velocity
            float4 _VgLifeB[6];     // x kind (1 airliner, 2 helicopter, 3 blimp), y size, z fade, w seed
            float4 _VgFx;           // x searchlights, y fountains
            float4 _VgBeam;         // the Luxor's beam: x ring x, y apex Y, z half width

            static const float3 kVgSphereC = float3(180.0, 96.0, 900.0);   // = VgCityPlan.SphereCentre
            static const float kVgSphereR = 115.0;

            // team liveries (sRGB 0..255): primary, secondary, accent
            static const float3 kLiv[30] = {
                float3(220, 28, 40), float3(250, 250, 245), float3(255, 214, 0),     // scarlet
                float3(196, 202, 210), float3(24, 26, 30), float3(0, 214, 190),      // silver arrow
                float3(255, 128, 0), float3(26, 28, 34), float3(60, 170, 255),       // papaya
                float3(28, 38, 96), float3(224, 30, 44), float3(255, 200, 0),        // midnight bull
                float3(0, 96, 74), float3(200, 255, 0), float3(240, 240, 240),       // racing green
                float3(22, 84, 210), float3(255, 92, 184), float3(255, 255, 255),    // blue and pink
                float3(12, 44, 128), float3(240, 244, 250), float3(0, 164, 232),     // navy
                float3(244, 244, 244), float3(30, 30, 34), float3(224, 30, 44),      // white and black
                float3(238, 240, 250), float3(40, 72, 210), float3(255, 44, 64),     // white and blue
                float3(28, 28, 30), float3(80, 255, 90), float3(220, 220, 220)       // black and lime
            };
            half3 Liv(int team, int k) { return SrLin((half3)(kLiv[clamp(team, 0, 9) * 3 + k] / 255.0)); }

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

            float WrapX(float dx) { return dx - kVgRing * floor(dx / kVgRing + 0.5); }

            // ------------------------------------------------------------ comic cumulus (few: the desert)
            float CloudD(float2 p, float cx, float by, float wd, float seed)
            {
                float d = 1e3;
                [unroll] for (int j = 0; j < 7; j++)
                {
                    float hj = NlHash1(seed * 7.1 + j * 3.7);
                    float fx = j < 5 ? (j + 0.5) / 5.0 : 0.5 + (j == 5 ? -0.12 : 0.14);
                    float r = j < 5 ? wd * (0.14 + 0.12 * sin(3.14159 * fx)) * (0.82 + 0.36 * hj) : wd * (0.14 + 0.05 * hj);
                    float y = j < 5 ? by + r * (0.5 + 0.3 * hj) : by + wd * (0.25 + 0.08 * hj);
                    d = min(d, length(p - float2(cx + (fx - 0.5) * wd, y)) - r);
                }
                return max(d, by - p.y);
            }

            half4 CloudLayer(float2 p, int N, float baseY, float size, float seed, half hazeK, float aa)
            {
                float cw = kVgRing / N;
                float x = frac(p.x / kVgRing) * kVgRing;
                float ci = floor(x / cw);
                half4 o = 0;
                half g = VgGold(), nt = VgNight();
                [unroll] for (int k = -1; k <= 1; k++)
                {
                    float i = ci + k;
                    float iw = fmod(i + N, N);
                    float h1 = NlHash1(iw * 1.31 + seed), h2 = NlHash1(iw * 2.17 + seed + 4.0), h3 = NlHash1(iw * 3.07 + seed + 9.0);
                    if (h1 < 0.45) continue;
                    float cx = (i + 0.5 + (h2 - 0.5) * 0.4) * cw;
                    float wd = cw * size * (0.55 + 0.5 * h3);
                    float by = baseY + (h2 - 0.5) * 0.03;
                    if (abs(x - cx) > wd * 0.76 || p.y < by - 0.004 || p.y > by + wd * 0.62) continue;
                    float2 q = float2(x, p.y);
                    float d = CloudD(q, cx, by, wd, iw + seed * 13.0);
                    half cov = SrFill(d, aa);
                    if (cov <= 0.0h) continue;
                    float ds = CloudD(q + float2(0.06, -0.09) * wd, cx, by, wd, iw + seed * 13.0);
                    half shade = (half)smoothstep(-0.004, 0.004, ds);
                    half under = (half)(1.0 - smoothstep(0.0, wd * 0.1, q.y - by));
                    half3 body = lerp(lerp(NlHex(250, 248, 240), NlHex(255, 214, 170), g), NlHex(46, 54, 108), nt);   // dusk clouds: slate blue
                    half3 sh = lerp(lerp(NlHex(206, 216, 236), NlHex(240, 140, 130), g), NlHex(28, 32, 74), nt);
                    half3 un = lerp(lerp(NlHex(170, 184, 214), NlHex(170, 110, 150), g), NlHex(226, 112, 150), nt);   // lit pink-orange from below by the city
                    half3 c = lerp(body, sh, shade);
                    c = lerp(c, un, under * 0.85h);
                    half3 ink = lerp(VgInk(), VgSky(p.y), hazeK);
                    c = lerp(c, ink, SrLine(d + aa * 0.9, aa * 0.9, aa));
                    c = lerp(c, VgSky(p.y), hazeK);
                    o.rgb = lerp(o.rgb, c, cov);
                    o.a = max(o.a, cov);
                }
                return o;
            }

            // ------------------------------------------------------------ fireworks
            // A rocket climbs on a sparkling trail, bursts into stars that fly out, slow, droop and fade (by type: 0 peony,
            // 1 chrysanthemum - long trails, 2 gold willow - drooping "fire sticks", 3 ring, 4 crossette - stars split,
            // 5 palm - a few thick comets). Lit additively; by day the cores are saturated paint so they still read.
            void Firework(inout half3 c, float2 p, int i, half nt, float t, float aa)
            {
                float4 A = _VgFw[i], B = _VgFwB[i];
                if (B.y <= 0.0) return;
                float age = A.z, rise = B.w, size = B.y;
                int type = (int)(A.w + 0.5);
                float dx = WrapX(p.x - A.x);
                half3 col = VgHue(B.x);
                if (type == 2 || type == 5) col = NlHex(255, 196, 90);
                col = lerp(col, half3(1.0h, 1.0h, 1.0h), 0.15h);
                half gain = lerp(0.75h, 1.6h, nt);
                if (age < rise)
                {
                    // the rocket and its sparkling trail
                    float k = age / rise;
                    float y0 = kVgHorizon - 0.01;
                    float ry = y0 + (A.y - y0) * (1.0 - (1.0 - k) * (1.0 - k));
                    float rx = sin(age * 9.0 + B.z) * 0.0015;
                    float2 q = float2(dx - rx, p.y - ry);
                    if (abs(q.x) > 0.01 || q.y > 0.01 || q.y < -0.07) return;
                    half head = (half)exp(-length(q) * 900.0);
                    half trail = (half)(exp(-abs(q.x) * 1400.0) * step(q.y, 0.0) * exp(q.y * 40.0)) * (half)step(0.4, NlHash(float2(floor(q.y * 900.0), floor(t * 20.0))));
                    c += NlHex(255, 220, 160) * (head * 2.0h + trail * 0.8h) * gain;
                    return;
                }
                float ba = age - rise;
                float dur = type == 2 ? 4.2 : 3.2;
                float2 q = float2(dx, p.y - A.y);
                float reach = size * 1.35, droopMax = size * (type == 2 ? 1.2 : 0.5) * 1.0;
                if (abs(q.x) > reach + aa * 4.0 || q.y > reach || q.y < -reach - droopMax) return;
                float R = size * (1.0 - exp(-ba * (type == 2 ? 2.2 : 3.2)));
                float droop = size * (type == 2 ? 0.28 : 0.11) * ba * ba;
                half fade = (half)pow(saturate(1.0 - ba / dur), type == 2 ? 1.1 : 1.6);
                half flashK = (half)exp(-ba * 6.0);
                // the burst's flash
                c += col * (half)exp(-length(q) / max(size * 0.25, 1e-4)) * flashK * 0.8h * gain;
                int N = type == 5 ? 9 : type == 3 ? 22 : 26;
                float tl = type == 1 || type == 2 || type == 5 ? 0.55 : 0.18;        // trail length (s)
                half cov = 0.0h, glow = 0.0h;
                [loop] for (int k = 0; k < 26; k++)
                {
                    if (k >= N) break;
                    float h = NlHash1(B.z + k * 1.71);
                    float a = (k + h * 0.4) * 6.2831853 / N + B.z;
                    float2 dir = float2(cos(a), sin(a));
                    if (type == 3) dir.y *= 0.4;                                     // a ring seen at an angle
                    float rk = R * (0.86 + 0.28 * h);
                    float ta = max(ba - tl, 0.0);
                    float Rt = size * (1.0 - exp(-ta * (type == 2 ? 2.2 : 3.2))) * (0.86 + 0.28 * h);
                    float dt2 = size * (type == 2 ? 0.28 : 0.11) * ta * ta;
                    float2 s1 = dir * rk - float2(0.0, droop), s0 = dir * Rt - float2(0.0, dt2);
                    float d = SrSeg(q, s0, s1);
                    float w = size * (type == 5 ? 0.03 : 0.012);
                    cov = max(cov, SrFill(d - w, aa) * (half)saturate(1.0 - length(q - s1) / max(length(s1 - s0), 1e-4) * 0.6));
                    glow += (half)exp(-length(q - s1) / max(size * 0.05, 1e-4));
                    if (type == 4 && ba > 0.7)
                    {
                        // crossette: each star splits in four
                        float sb = ba - 0.7;
                        [unroll] for (int m = 0; m < 4; m++)
                        {
                            float am = m * 1.5708 + a;
                            float2 sp = s1 + float2(cos(am), sin(am)) * size * 0.25 * (1.0 - exp(-sb * 4.0));
                            cov = max(cov, SrFill(length(q - sp) - w, aa));
                        }
                    }
                }
                half tw = (half)lerp(1.0, 0.4 + 0.6 * step(0.5, NlHash(float2(floor(p.x * 900.0), floor(t * 14.0)))), saturate(ba / dur * 1.6));   // crackle at the end
                cov *= fade * tw;
                glow = saturate(glow * 0.35h) * fade;
                c = lerp(c, col, cov * 0.85h);
                c += col * (cov * 0.9h + glow * 0.5h) * gain;
            }

            // ------------------------------------------------------------ searchlights and the Luxor beam
            void Searchlights(inout half3 c, float2 p, half nt, float t)
            {
                if (nt < 0.02h || _VgFx.x < 0.5 || p.y < kVgHorizon - 0.02) return;
                [unroll] for (int i = 0; i < 6; i++)
                {
                    float bx = (i + 0.5) * kVgRing / 6.0 + NlHash1(i * 3.3) * 0.25;
                    float2 base = float2(bx, kVgHorizon - 0.006);
                    float ang = sin(t * (0.25 + 0.08 * i) + i * 1.9) * 0.55;
                    float2 dir = float2(sin(ang), cos(ang));
                    float2 q = float2(WrapX(p.x - base.x), p.y - base.y);
                    float along = dot(q, dir);
                    if (along <= 0.0 || along > 0.7) continue;
                    float across = abs(q.x * dir.y - q.y * dir.x);
                    float w = 0.002 + along * 0.05;
                    half b = (half)(exp(-across / w * 2.2) * (1.0 - along / 0.7) * (0.6 + 0.4 * exp(-along * 4.0)));
                    c += NlHex(200, 220, 255) * b * 0.28h * nt;
                }
                // the Luxor's sky beam, straight up from the pyramid's tip
                float bx2 = WrapX(p.x - _VgBeam.x);
                if (p.y > _VgBeam.y && abs(bx2) < 0.02)
                {
                    float w = max(_VgBeam.z, 0.0012);
                    half b = (half)(exp(-abs(bx2) / w * 1.6) * (0.55 + 0.45 * exp(-(p.y - _VgBeam.y) * 3.0)));
                    c += NlHex(220, 236, 255) * b * 0.9h * nt;
                }
            }

            // ------------------------------------------------------------ sky stuff
            float TriD(float2 p, float2 a, float2 b, float2 cc)
            {
                float2 e0 = b - a, e1 = cc - b, e2 = a - cc;
                float2 v0 = p - a, v1 = p - b, v2 = p - cc;
                float2 pq0 = v0 - e0 * saturate(dot(v0, e0) / dot(e0, e0));
                float2 pq1 = v1 - e1 * saturate(dot(v1, e1) / dot(e1, e1));
                float2 pq2 = v2 - e2 * saturate(dot(v2, e2) / dot(e2, e2));
                float s = sign(e0.x * e2.y - e0.y * e2.x);
                float2 d = min(min(float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)), float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))), float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
                return -sqrt(d.x) * sign(d.y);
            }

            // An airliner: a white sliver with its lights (red / green wingtips, a white strobe, a landing light at night)
            void Airliner(inout half3 c, float2 p, int i, half nt, float t, float aa)
            {
                float4 A = _VgLife[i], B = _VgLifeB[i];
                float s = B.y;
                float dir = A.z < 0.0 ? -1.0 : 1.0;
                float2 q = float2(WrapX(p.x - A.x) * dir, p.y - A.y) / s;
                if (abs(q.x) > 0.8 || abs(q.y) > 0.6) return;
                q = SrRot(q, -atan2(A.w, abs(A.z)));
                float fus = SrSeg(q, float2(-0.45, 0.0), float2(0.45, 0.0)) - 0.065;
                float wing = SrSeg(q, float2(0.05, -0.01), float2(-0.16, -0.24)) - 0.045;
                float fin = SrSeg(q, float2(-0.36, 0.03), float2(-0.47, 0.22)) - 0.045;
                half cov = SrFill(min(fus, min(wing, fin)), aa / s) * (half)B.z;
                half3 jc = lerp(NlHex(178, 188, 202), NlHex(250, 248, 242), (half)smoothstep(-0.06, 0.03, q.y));
                jc = lerp(jc, NlHex(60, 60, 80), nt * 0.8h);
                c = lerp(c, jc, cov);
                half on = (half)B.z;
                c += NlHex(255, 50, 50) * (half)exp(-length(q - float2(-0.16, -0.24)) * s * 1400.0) * on * (0.3h + nt);
                c += NlHex(255, 255, 255) * (half)exp(-length(q - float2(-0.47, 0.22)) * s * 1600.0) * (half)step(frac(t * 1.1 + B.w), 0.08) * on * 1.5h;
                c += NlHex(255, 246, 220) * (half)exp(-length(q - float2(0.42, -0.02)) * s * 700.0) * on * nt * 1.4h;
            }

            // A helicopter (the TV one hangs over the race leader): body, tail boom, the rotor's blur, skids; at night its
            // spotlight beams down at the track.
            void Helicopter(inout half3 c, float2 p, int i, half nt, float t, float aa)
            {
                float4 A = _VgLife[i], B = _VgLifeB[i];
                float s = B.y;
                float2 q = float2(WrapX(p.x - A.x), p.y - A.y) / s;
                if (nt > 0.05h && q.y < 0.0 && q.y > -12.0 && abs(q.x) < 3.0)
                {
                    float w = 0.15 + (-q.y) * 0.18;
                    c += NlHex(230, 240, 255) * (half)(exp(-abs(q.x) / w * 2.0) * exp(q.y * 0.12)) * 0.25h * nt * (half)B.z;
                }
                if (abs(q.x) > 1.2 || abs(q.y) > 0.8) return;
                float bob = sin(t * 2.0 + B.w) * 0.04;
                q.y -= bob;
                float body = SrEllipse(q - float2(0.12, 0.0), float2(0.3, 0.17));
                float boom = SrSeg(q, float2(-0.1, 0.03), float2(-0.75, 0.07)) - 0.04;
                float tail = SrSeg(q, float2(-0.75, 0.07), float2(-0.82, 0.22)) - 0.035;
                float skid = min(SrSeg(q, float2(-0.08, -0.26), float2(0.35, -0.26)) - 0.018, SrSeg(q, float2(0.05, -0.17), float2(0.05, -0.26)) - 0.015);
                float all = min(min(body, boom), min(tail, skid));
                half cov = SrFill(all, aa / s) * (half)B.z;
                half3 hc = lerp(NlHex(240, 240, 236), NlHex(40, 44, 60), nt * 0.7h);
                hc = lerp(hc, NlHex(40, 120, 220), SrFill(abs(q.y + 0.02) - 0.035, aa / s) * SrFill(body, aa / s));
                hc = lerp(hc, NlHex(60, 80, 100), SrFill(SrEllipse(q - float2(0.28, 0.04), float2(0.11, 0.08)), aa / s));
                c = lerp(c, hc, cov);
                c = lerp(c, VgInk(), SrLine(all, aa / s * 0.8, aa / s) * (half)B.z * 0.8h);
                // the rotor blur: a thin flickering disc
                float rot = SrEllipse(q - float2(0.08, 0.22), float2(0.85, 0.035));
                half blur = SrFill(rot, aa / s) * (half)(0.25 + 0.2 * step(0.5, frac(t * 18.0)));
                c = lerp(c, NlHex(60, 64, 76), blur * (half)B.z);
                c += NlHex(255, 60, 60) * (half)exp(-length(q - float2(-0.82, 0.22)) * s * 1500.0) * (half)step(0.5, frac(t * 1.3)) * (half)B.z;
            }

            // A blimp with a scrolling LED band: GRAND PRIX
            void Blimp(inout half3 c, float2 p, int i, half nt, float t, float aa)
            {
                float4 A = _VgLife[i], B = _VgLifeB[i];
                float s = B.y;
                float dir = A.z < 0.0 ? -1.0 : 1.0;
                float2 q = float2(WrapX(p.x - A.x) * dir, p.y - A.y) / s;
                if (abs(q.x) > 0.75 || abs(q.y) > 0.4) return;
                float hull = SrEllipse(q, float2(0.55, 0.17));
                float fins = min(TriD(q, float2(-0.42, 0.04), float2(-0.6, 0.04), float2(-0.62, 0.2)), TriD(q, float2(-0.42, -0.04), float2(-0.6, -0.04), float2(-0.62, -0.2)));
                float gond = SrBox(q - float2(0.05, -0.19), float2(0.08, 0.03));
                float all = min(min(hull, fins), gond);
                half cov = SrFill(all, aa / s) * (half)B.z;
                half3 hc = lerp(lerp(NlHex(236, 236, 240), NlHex(200, 204, 214), (half)smoothstep(0.05, -0.12, q.y)), NlHex(40, 40, 60), nt * 0.75h);
                // the LED band: scrolling letters (GRAND PRIX)
                half band = SrFill(abs(q.y + 0.01) - 0.055, aa / s) * SrFill(hull + 0.02, aa / s);
                static const int msg[10] = { 6, 17, 0, 13, 3, -1, 15, 17, 8, 23 };
                float px = 0.022;
                float2 tq = float2(q.x * dir + t * 0.06, q.y + 0.045) / px;
                int ci = (int)floor(frac(tq.x / 48.0) * 12.0);
                float cx = frac(tq.x / 4.0) * 4.0;
                half txt = VgLetterAt(float2(cx, tq.y), ci < 10 ? msg[min(ci, 9)] : -1, aa / s / px);
                half3 led = lerp(NlHex(30, 20, 40), NlHex(255, 200, 60), txt);
                hc = lerp(hc, led, band);
                c = lerp(c, hc, cov);
                c += NlHex(255, 200, 60) * txt * band * (half)B.z * (0.4h + nt);
                c = lerp(c, VgInk(), SrLine(all, aa / s * 0.8, aa / s) * (half)B.z * 0.7h);
            }

            // ------------------------------------------------------------ the F1 cars, drawn on the ground (metres)
            static const float kCarScale = 4.0;   // comic: bigger than life so they read from the helicopter

            void Car(inout half3 c, inout half3 e, float2 g, int i, half nt, float t, float aa)
            {
                float4 A = _VgCar[i], B = _VgCarB[i];
                if (B.w < 0.5) return;
                float2 d = g - A.xy;
                float v = B.y;
                float reach = 7.0 * kCarScale + v * 0.12;
                if (dot(d, d) > reach * reach) return;
                float2 fw = A.zw, sd = float2(-A.w, A.z);
                float2 q = float2(dot(d, fw), dot(d, sd)) / kCarScale;
                float qa = aa / kCarScale;
                int team = (int)(B.x + 0.5);
                half3 pri = Liv(team, 0), sec = Liv(team, 1), acc = Liv(team, 2);
                // speed lines behind (comic motion), sparks and the rain light at night
                float back = -q.x - 2.8;
                float len = v * 0.045;
                if (back > 0.0 && back < len && abs(q.y) < 0.9)
                {
                    half k = (half)(1.0 - back / len);
                    half ln = (half)step(0.55, frac(q.y * 3.2 + 0.5)) * SrFill(abs(q.y) - 0.85, qa);
                    c = lerp(c, lerp(pri, half3(1.0h, 1.0h, 1.0h), 0.4h), ln * k * k * 0.45h);
                    if (nt > 0.05h && v > 50.0)
                    {
                        float2 sq = float2(back * 3.0 - t * 40.0, q.y * 6.0);
                        float sh = NlHash(floor(sq) + i * 7.0);
                        half spark = (half)step(0.86, sh) * (half)exp(-abs(q.y) * 3.0) * k;
                        e += NlHex(255, 170, 60) * spark * 2.2h * nt;
                    }
                }
                float rl = length(q - float2(-2.85, 0.0));
                e += NlHex(255, 30, 40) * (half)exp(-rl * 5.0) * (half)step(0.5, frac(t * 4.0 + i * 0.37)) * nt * 1.8h;
                // the car's shadow on the asphalt
                float shadow = SrBox(q - float2(-0.2, 0.25), float2(2.7, 0.9));
                c = lerp(c, c * 0.45h, SrFill(shadow, qa * 3.0) * 0.6h);
                // the car, top down
                float fWing = SrBox(q - float2(2.62, 0.0), float2(0.17, 1.0));
                float nose = SrBox(q - float2(1.75, 0.0), float2(0.88, 0.14 + 0.06 * saturate((2.6 - q.x) / 1.7)));
                float tub = SrEllipse(q - float2(-0.15, 0.0), float2(1.3, 0.68));
                float tail = SrBox(q - float2(-1.75, 0.0), float2(0.62, 0.3));
                float rWing = SrBox(q - float2(-2.55, 0.0), float2(0.17, 0.64));
                float wF = SrBox(float2(q.x - 1.85, abs(q.y) - 0.88), float2(0.3, 0.16));
                float wR = SrBox(float2(q.x + 1.72, abs(q.y) - 0.86), float2(0.34, 0.2));
                float body = min(min(nose, tub), tail);
                float all = min(min(min(body, fWing), min(rWing, wF)), wR);
                half cov = SrFill(all, qa);
                if (cov <= 0.0h) return;
                half3 cc = pri;
                cc = lerp(cc, sec, SrFill(SrBox(q - float2(-0.9, 0.0), float2(1.0, 0.1)), qa));          // the engine cover stripe
                cc = lerp(cc, sec, SrFill(abs(q.y) - 0.05, qa) * (half)step(0.9, q.x));                  // the nose stripe
                cc = lerp(cc, NlHex(30, 30, 36), SrFill(SrEllipse(q - float2(0.25, 0.0), float2(0.38, 0.2)), qa));   // the cockpit
                cc = lerp(cc, acc, SrFill(length(q - float2(0.22, 0.0)) - 0.12, qa));                    // the helmet
                cc = lerp(cc, NlHex(20, 20, 24), SrLine(SrEllipse(q - float2(0.32, 0.0), float2(0.34, 0.17)), 0.035, qa));   // the halo
                cc = lerp(cc, acc, SrFill(fWing, qa));
                cc = lerp(cc, sec, SrFill(rWing, qa));
                half3 tyre = NlHex(28, 28, 32);
                tyre = lerp(tyre, NlHex(240, 210, 40), SrLine(abs(abs(q.y) - 0.87) - 0.1, 0.02, qa) * 0.8h);
                cc = lerp(cc, tyre, max(SrFill(wF, qa), SrFill(wR, qa)));
                // comic shine and ink
                cc = lerp(cc, min(cc * 1.4h + 0.08h, 1.0h), SrFill(SrEllipse(q - float2(0.6, 0.3), float2(0.5, 0.08)), qa) * 0.5h);
                cc = lerp(cc, VgInk(), SrLine(all, qa * 0.7, qa));
                cc *= lerp(half3(1.0h, 1.0h, 1.0h), half3(0.75h, 0.75h, 0.9h), nt);   // floodlit at night: a touch cooler
                c = lerp(c, cc, cov);
                e += pri * cov * 0.25h * nt;
            }

            // The start lights on the gantry: five pairs of red lamps, one more each second, then all out.
            void Gantry(inout half3 c, float2 p, half nt, float aa)
            {
                if (_VgRace.w < 0.5 && _VgRace.z < 0.01) return;
                float k = _VgGantry.z * 2.6;                        // screen heights per (exaggerated) metre
                float2 q = float2(WrapX(p.x - _VgGantry.x), p.y - _VgGantry.y) / max(k, 1e-6);
                if (abs(q.x) > 9.0 || abs(q.y) > 3.0) return;
                float panel = SrBox(q, float2(7.6, 1.9));
                c = lerp(c, NlHex(16, 16, 22), SrFill(panel, aa / k));
                [unroll] for (int i = 0; i < 5; i++)
                {
                    float x = (i - 2.0) * 2.9;
                    half on = (half)step(i + 0.5, _VgRace.x);
                    [unroll] for (int r = 0; r < 2; r++)
                    {
                        float2 lq = q - float2(x, r == 0 ? 0.7 : -0.7);
                        float ld = length(lq) - 0.62;
                        c = lerp(c, lerp(NlHex(60, 14, 18), NlHex(255, 50, 50), on), SrFill(ld, aa / k));
                        c += NlHex(255, 40, 40) * (half)exp(-length(lq) * 1.2) * on * 0.9h;
                    }
                }
            }

            // ------------------------------------------------------------ the Sphere's eye
            half3 Iris(int style, float r, float phi, float2 dq, float t, float pupilR)
            {
                half3 c;
                if (style == 1)
                {
                    // the Earth as the iris: continents turning, clouds
                    float z = sqrt(saturate(1.0 - dot(dq, dq)));
                    float lon = atan2(dq.x, z) + t * 0.25, lat = asin(clamp(dq.y, -1.0, 1.0));
                    float land = SrNoise2(float2(lon * 1.8, lat * 2.6) + 3.7);
                    c = land > 0.55 ? lerp(NlHex(70, 160, 70), NlHex(190, 160, 100), (half)step(0.68, land)) : NlHex(30, 90, 200);
                    c = lerp(c, NlHex(250, 250, 255), (half)step(0.7, SrNoise2(float2(lon * 3.0 + t * 0.1, lat * 5.0))) * 0.8h);
                    c *= (half)(0.55 + 0.45 * z);
                }
                else if (style == 2)
                {
                    // a checkered flag, swirling
                    float a = phi + t * 0.8 + r * 1.5;
                    half chk = (half)fmod(floor(r * 4.0) + floor(frac(a / 6.2831853) * 12.0), 2.0);
                    c = lerp(NlHex(245, 245, 245), NlHex(16, 16, 18), chk);
                }
                else if (style == 3)
                {
                    // a racing tyre: rubber, a coloured sidewall band, tread blocks, a spinning rim
                    float a = phi - t * 4.0;
                    c = NlHex(34, 34, 38);
                    half3 band = fmod(floor(t / 6.0), 3.0) < 1.0 ? NlHex(226, 40, 50) : fmod(floor(t / 6.0), 3.0) < 2.0 ? NlHex(250, 212, 40) : NlHex(240, 240, 240);
                    c = lerp(c, band, (half)(step(0.62, r) * step(r, 0.72)));
                    c = lerp(c, NlHex(20, 20, 22), (half)(step(0.88, r) * step(0.5, frac(a / 6.2831853 * 40.0))));
                    if (r < 0.5)
                    {
                        c = NlHex(190, 196, 206);
                        c = lerp(c, NlHex(60, 64, 74), (half)step(0.5, frac(a / 6.2831853 * 6.0 + 0.25)) * (half)step(0.2, r));
                    }
                }
                else if (style == 4)
                {
                    // a neon cat's eye
                    c = lerp(NlHex(255, 230, 90), lerp(NlHex(255, 60, 200), NlHex(130, 60, 255), (half)saturate((r - 0.45) * 2.0)), (half)smoothstep(0.15, 0.5, r));
                    c *= (half)(0.8 + 0.4 * SrNoise2(float2(phi * 5.0, r * 4.0)));
                }
                else if (style == 5)
                {
                    // a roulette wheel: red / black pockets, the green zero, a gold rim, a spinning hub, the ball
                    float a = phi - t * 1.2;
                    float sec = floor(frac(a / 6.2831853) * 37.0);
                    c = sec < 0.5 ? NlHex(20, 150, 70) : fmod(sec, 2.0) < 0.5 ? NlHex(210, 20, 30) : NlHex(20, 20, 24);
                    c = lerp(c, NlHex(230, 186, 70), (half)step(0.93, r));
                    if (r < 0.6)
                    {
                        c = NlHex(130, 70, 36);
                        c = lerp(c, NlHex(240, 200, 90), (half)step(abs(frac(a / 6.2831853 * 4.0) - 0.5), 0.04) * (half)step(0.25, r));
                    }
                }
                else if (style == 6)
                {
                    // a fire
                    float fl = SrNoise2(float2(phi * 4.0, r * 3.0 - t * 2.0));
                    c = lerp(NlHex(255, 60, 20), NlHex(255, 230, 80), (half)saturate(1.0 - r + (fl - 0.5) * 0.8));
                }
                else
                {
                    // a big blue eye: striations, a gold ring round the pupil
                    c = lerp(NlHex(40, 110, 210), NlHex(70, 200, 190), (half)r);
                    c *= (half)(0.75 + 0.5 * SrNoise2(float2(phi * 6.0, r * 2.0)));
                    c = lerp(c, NlHex(230, 170, 60), (half)(1.0 - smoothstep(pupilR + 0.05, pupilR + 0.22, r)));
                }
                c = lerp(c, c * 0.35h, (half)smoothstep(0.86, 1.0, r));     // the dark limbal ring
                return c;
            }

            half3 SphereEye(float3 n, float3 fv, float t, half nt, float pxA)
            {
                float3 L = normalize(_VgEye.xyz);
                int style = (int)(_VgEyeB.x + 0.5);
                float open = _VgEye.w;
                float3 upE = normalize(float3(0, 1, 0) - L * L.y);
                float3 rtE = cross(upE, L);
                float ri = 0.52;
                float ang = acos(clamp(dot(n, L), -1.0, 1.0));
                float2 dq = float2(dot(n, rtE), dot(n, upE)) / sin(ri);
                float r = ang / ri;
                float phi = atan2(dq.y, dq.x);
                float pupilR = lerp(0.22, 0.5, _VgEyeB.y) * (style == 1 ? 0.45 : 1.0);
                // the sclera: white, a blush toward the lids, a few comic veins
                half3 c = lerp(NlHex(248, 246, 242), NlHex(236, 206, 214), (half)smoothstep(0.9, 1.6, ang));
                float vn = SrNoise2(float2(phi * 3.0, ang * 6.0));
                c = lerp(c, NlHex(220, 90, 100), (half)(step(abs(vn - 0.5), 0.015) * step(1.1, ang)) * 0.6h);
                if (r < 1.0)
                {
                    half3 ir = Iris(style, r, phi, dq, t, pupilR);
                    c = ir;
                    if (style == 4)
                    {
                        float slit = abs(dq.x) / max(pupilR * 0.3, 1e-3);
                        if (slit < 1.0 && r < 0.9) c = NlHex(12, 10, 16);
                    }
                    else if (style != 3 && style != 5 && r < pupilR) c = NlHex(10, 10, 14);
                    else if ((style == 3 || style == 5) && r < 0.12) c = NlHex(20, 20, 26);
                }
                c = lerp(c, VgInk(), SrLine(r - 1.0, 0.02, 0.02) * 0.7h);
                // the shine: two white dots up-left, fixed to the light, not the gaze
                float3 rtV = normalize(cross(float3(0, 1, 0), fv));
                float3 upV = cross(fv, rtV);
                float3 hl = normalize(fv + upV * 0.42 - rtV * 0.34);
                float hd = acos(clamp(dot(n, hl), -1.0, 1.0));
                c = lerp(c, half3(1.0h, 1.0h, 1.0h), (half)(1.0 - smoothstep(0.07, 0.09, hd)) * (half)step(r, 1.15));
                float3 hl2 = normalize(fv + upV * 0.2 - rtV * 0.5);
                c = lerp(c, half3(1.0h, 1.0h, 1.0h), (half)(1.0 - smoothstep(0.03, 0.045, acos(clamp(dot(n, hl2), -1.0, 1.0)))) * (half)step(r, 1.15));
                // the lids, fixed to the Sphere as the viewer sees it: an almond opening that blinks shut
                float2 qv = float2(dot(n, -rtV), dot(n, upV));
                float ff = dot(n, fv);
                float yU = open * (0.74 - 0.42 * qv.x * qv.x) - (1.0 - open) * 0.03;
                float yL = -open * (0.58 - 0.32 * qv.x * qv.x) + (1.0 - open) * 0.03;
                float inside = min(yU - qv.y, qv.y - yL);
                half3 skin = lerp(NlHex(70, 34, 96), NlHex(140, 60, 150), (half)saturate(qv.y * 0.5 + 0.5));
                // eyelashes on the upper lid, a crease above it
                float lashX = frac(qv.x * 9.0) - 0.5;
                half lash = SrFill(abs(lashX) - 0.12, 0.03) * (half)step(0.0, qv.y - yU) * (half)step(qv.y - yU, 0.08 + 0.05 * open) * (half)step(abs(qv.x), 0.8);
                skin = lerp(skin, NlHex(20, 10, 30), lash);
                skin = lerp(skin, NlHex(200, 120, 220), SrLine(qv.y - (yU + 0.16 * open + 0.02), 0.012, 0.01) * (half)step(abs(qv.x), 0.7));
                half eyeK = (half)smoothstep(-0.012, 0.012, inside) * (half)step(0.05, ff);
                c = lerp(skin, c, eyeK);
                c = lerp(c, NlHex(20, 10, 30), SrLine(inside, 0.012, 0.012) * (half)step(0.05, ff) * (half)step(abs(qv.x), 0.95));
                // the LED pucks (fine, fade out when tiny)
                float lat = asin(clamp(n.y, -1.0, 1.0)), lon = atan2(n.z, n.x);
                float2 cell = float2(lon, lat) * 46.0;
                half fine = (half)saturate(1.5 - pxA * 46.0 * 2.0);
                half dotK = (half)(1.0 - smoothstep(0.32, 0.5, length(frac(cell) - 0.5)));
                c *= lerp(1.0h, 0.78h + 0.3h * dotK, fine);
                return c * lerp(1.0h, 1.35h, nt);
            }

            // ------------------------------------------------------------ the Bellagio fountains
            void Fountains(inout half3 c, float2 p, half nt, float t, float aa)
            {
                if (_VgFx.y < 0.5 || _VgFountain.z < 0.01) return;
                float amt = _VgFountain.z;
                int pat = (int)(_VgFountain.x + 0.5);
                float st = _VgFountain.y;
                half3 water = lerp(NlHex(236, 246, 255), NlHex(255, 255, 255), nt);
                half gain = lerp(0.0h, 0.35h, nt);   // lit, not a white flare (it blew out under the bloom)
                [loop] for (int j = 0; j < 24; j++)
                {
                    float4 J = _VgJet[j];
                    float dx = WrapX(p.x - J.x);
                    float k = J.z * 1.6;                       // screen heights per metre (a little bigger than life)
                    if (abs(dx) > k * 40.0 || p.y < J.y - k * 2.0 || p.y > J.y + k * 160.0) continue;
                    float u = J.w;
                    float h, lean = 0.0;
                    if (pat == 0) h = 30.0 + 60.0 * (0.5 + 0.5 * sin(st * 2.2 - u * 9.0));
                    else if (pat == 1) { h = 55.0 + 10.0 * sin(st * 1.3 + u * 3.0); lean = sin(st * 1.4 + u * 4.0) * 0.3; }
                    else if (pat == 2) h = 25.0 + 120.0 * saturate(1.0 - frac(st * 0.45 + u * 0.37) * 2.6);
                    else h = 20.0 + 110.0 * smoothstep(0.0, 18.0, st);
                    h *= amt;
                    float2 base = float2(0.0, J.y);
                    float2 top = float2(lean * h * k, J.y + h * k);
                    float2 q = float2(dx, p.y);
                    float d = SrSeg(q, base, top);
                    float w = k * (1.0 + 0.012 * h);
                    half col = (half)exp(-max(d, 0.0) / max(w, 1e-5) * 1.4);
                    // the spray plume at the top, falling back
                    half plume = (half)exp(-length((q - top) / float2(k * (4.0 + h * 0.05), k * (5.0 + h * 0.06))) * 1.5);
                    half a = saturate(col * 0.7h + plume * 0.35h) * (half)saturate(h / 10.0);
                    c = lerp(c, water, a * 0.7h);
                    c += water * a * gain;
                }
            }

            // ------------------------------------------------------------ the frame
            half4 Frag(Varyings i) : SV_Target
            {
                half amt = VgAt(i.uv);
                if (amt < 0.001h) return half4(0, 0, 0, 0);
                float t = _NlBackdrop.y;
                float2 rp = VgRingAt(i.uv);
                float2 p = float2(rp.x * kVgRing, rp.y);
                float aa = max(fwidth(rp.y), 1e-5);
                half g = VgGold(), nt = VgNight();

                // ---- sky
                half3 c = VgSky(rp.y);
                float hy = rp.y - kVgHorizon;
                // stars and a moon at night
                if (nt > 0.01h && hy > 0.03)
                {
                    float2 sq = float2(p.x / 0.006, rp.y / 0.006);
                    float sh = NlHash(floor(sq));
                    float2 sf = frac(sq) - 0.5;
                    half star = (half)step(0.93, sh) * (half)exp(-dot(sf, sf) * 40.0) * (half)(0.6 + 0.4 * sin(t * 3.0 + sh * 40.0));
                    c += star * nt * (half)smoothstep(0.03, 0.12, hy) * 0.9h;
                    float2 mq = float2(WrapX(p.x - kVgRing * 0.62), rp.y - (kVgHorizon + 0.23));
                    float md = length(mq) - 0.028;
                    half3 moon = lerp(NlHex(250, 244, 220), NlHex(220, 210, 190), (half)step(0.6, SrNoise2(mq * 120.0)));
                    c = lerp(c, moon, SrFill(md, aa) * nt);
                    c += NlHex(200, 180, 255) * (half)exp(-max(md, 0.0) * 40.0) * 0.25h * nt;
                }
                // the low sun in the west at golden hour
                {
                    float sy = kVgHorizon + lerp(0.12, -0.04, saturate((VgTime() - 0.2) / 0.5));
                    float2 sq = float2(WrapX(p.x - kVgRing * 0.75), rp.y - sy);
                    float sd = length(sq) - 0.034;
                    half sunK = (half)saturate(g * 1.6h) * (1.0h - nt);
                    c = lerp(c, NlHex(255, 214, 120), SrFill(sd, aa) * sunK);
                    c += NlHex(255, 170, 100) * (half)exp(-max(sd, 0.0) * 18.0) * 0.5h * sunK;
                }

                // ---- clouds, airliners, fireworks, searchlights (all behind the city)
                if (rp.y > kVgHorizon - 0.02)
                {
                    float drift = t * 0.003;
                    float2 cp = float2(p.x * 0.94 + drift, rp.y);
                    half4 farC = CloudLayer(cp + float2(drift * 0.4, 0.0), 11, kVgHorizon + 0.04, 0.7, 3.0, 0.45h, aa);
                    c = lerp(c, farC.rgb, farC.a);
                    [unroll] for (int a = 0; a < 3; a++)
                        if (abs(_VgLifeB[a].x - 1.0) < 0.5) Airliner(c, p, a, nt, t, aa);
                    Searchlights(c, p, nt, t);
                    [loop] for (int f = 0; f < 8; f++) Firework(c, p, f, nt, t, aa);
                    half4 mid = CloudLayer(cp + float2(drift, 0.0), 7, kVgHorizon + 0.12, 0.8, 11.0, 0.15h, aa);
                    c = lerp(c, mid.rgb, mid.a);
                    half4 nearC = CloudLayer(cp + float2(drift * 1.6, 0.0), 4, kVgHorizon + 0.23, 0.85, 23.0, 0.04h, aa);
                    c = lerp(c, nearC.rgb, nearC.a);
                    if (abs(_VgLifeB[5].x - 3.0) < 0.5) Blimp(c, p, 5, nt, t, aa);
                }

                // ---- the baked city
                if (_VgCityMap.x > 0.5)
                {
                    float2 sp = float2(rp.x, max(rp.y, 0.001));
                    half4 c0 = VgCityRaw(sp);
                    float du = _VgCityMap.z, dv = _VgCityMap.w * _VgCityMap.y;
                    half4 n1 = VgCityRaw(sp + float2(du, 0.0)), n2 = VgCityRaw(sp - float2(du, 0.0));
                    half4 n3 = VgCityRaw(sp + float2(0.0, dv)), n4 = VgCityRaw(sp - float2(0.0, dv));
                    half4 avg = (n1 + n2 + n3 + n4) * 0.25h;
                    half3 city = max(c0.rgb + (c0.rgb - avg.rgb) * (half)_Calm.z, 0.0h);
                    half cover = VgCover(c0.a, sp.y);
                    half4 Lt = VgLightsRaw(sp);
                    half3 e = Lt.rgb * 2.0h;                 // stored halved
                    float tv = VgTanAt(sp.y);
                    float dist = kVgCamH / max(-tv, 0.02);
                    float th = sp.x * 6.2831853;
                    float2 rad = float2(sin(th), cos(th));
                    float2 gp = rad * dist;
                    half glow = VgGlow();

                    // what moves there
                    half idTrack = VgId(Lt.a, 0.25), idSphere = VgId(Lt.a, 0.5), idScreen = VgId(Lt.a, 0.75), idNeon = VgId(Lt.a, 1.0);
                    if (idScreen > 0.01h)
                    {
                        // LED screens: colour sweeps, scrolling bars, a waving checkered flag - each screen its own
                        float sk = NlHash1(floor(p.x / 0.05) * 3.1);
                        int mode = (int)floor(frac(t / 7.0 + sk) * 3.0);
                        half3 sc;
                        if (mode == 0) sc = VgHue(frac(p.x * 12.0 + p.y * 4.0 + t * 0.25));
                        else if (mode == 1) sc = lerp(e * 0.6h, VgHue(frac(sk + 0.3)), (half)step(0.5, frac(p.y * 260.0 - t * 1.2)));
                        else
                        {
                            float wv = sin(p.x * 500.0 - t * 4.0) * 0.004;
                            half chk = (half)fmod(floor(p.x * 700.0) + floor((p.y + wv) * 700.0), 2.0);
                            sc = lerp(half3(0.95h, 0.95h, 0.95h), half3(0.05h, 0.05h, 0.06h), chk);
                        }
                        e = lerp(e, sc * 1.3h, idScreen * 0.85h);
                        city = lerp(city, sc * 0.9h, idScreen * (1.0h - nt) * 0.8h);
                    }
                    if (idNeon > 0.01h)
                    {
                        // neon that chases and cycles its colour
                        half lum = max(max(e.r, e.g), e.b);
                        half3 hueC = VgHue(frac(t * 0.08 + p.x * 2.0)) * lum * 1.2h;
                        half chase = (half)(0.55 + 0.6 * step(0.5, frac(p.x * 320.0 + p.y * 120.0 - t * 2.2)));
                        e = lerp(e, lerp(e, hueC, 0.55h) * chase, idNeon);
                    }
                    // the night: the paint dims, the lights come up
                    half3 lit = city * VgNightTint() + e * glow;
                    // screens still play by day
                    lit += e * idScreen * (1.0h - nt) * 0.5h;

                    // the water moves: the lake shimmers, the pools glint
                    half water = min(min(VgWater(c0.a), min(VgWater(n1.a), VgWater(n2.a))), min(VgWater(n3.a), VgWater(n4.a)));
                    if (water > 0.01h)
                    {
                        float2 gq = (gp + float2(-t * 0.6, t * 0.3)) / float2(9.0, 4.0);
                        float2 gw = fwidth(gq);
                        half nearK = (half)saturate(1.6 - max(gw.x, gw.y) * 9.0);
                        float hh = NlHash(floor(gq));
                        half glint = (half)step(0.82, hh) * (half)step(0.5, frac(t * 0.3 + hh * 5.0)) * nearK;
                        lit = lerp(lit, lit * 1.3h + lerp(NlHex(40, 60, 70), NlHex(120, 60, 160), nt) * 0.4h, glint * water);
                        lit *= (half)(0.97 + 0.05 * sin(gp.x * 0.08 + gp.y * 0.11 + t * 0.6));
                    }
                    // the race: the cars on the track
                    if (idTrack > 0.01h && _VgDay.z > 0.5)
                    {
                        float caa = max(length(fwidth(gp)), 0.05) * 0.8;
                        half3 tc = lit, te = 0;
                        [loop] for (int k = 0; k < 20; k++) Car(tc, te, gp, k, nt, t, caa);
                        lit = lerp(lit, tc, idTrack);
                        lit += te * idTrack;
                    }
                    // the Sphere: the eye that looks at you
                    if (idSphere > 0.01h)
                    {
                        float3 O = float3(0.0, kVgCamH, 0.0);
                        float3 D = normalize(float3(rad.x, tv, rad.y));
                        float3 oc = O - kVgSphereC;
                        float b = dot(oc, D);
                        float hq = b * b - (dot(oc, oc) - kVgSphereR * kVgSphereR);
                        float tHit = hq > 0.0 ? -b - sqrt(hq) : -b;
                        float3 P = O + D * tHit;
                        float3 n = normalize(P - kVgSphereC);
                        float3 fv = normalize(O - kVgSphereC);
                        half3 eye = SphereEye(n, fv, t, nt, max(fwidth(n.y), 1e-4));
                        lit = lerp(lit, eye, idSphere);
                    }
                    // the sunset light, and the far ground melting into the horizon
                    lit *= lerp(half3(1.0h, 1.0h, 1.0h), half3(1.06h, 0.94h, 0.9h), g);
                    half farK = (half)smoothstep(kVgHorizon - 0.09, kVgHorizon + 0.004, sp.y) * (half)step(sp.y, kVgHorizon + 0.004);
                    lit = lerp(lit, VgSky(kVgHorizon - 0.004), farK * 0.6h);
                    c = lerp(c, lit, cover);
                }

                // ---- in front of the city: the fountains, the start lights, the TV helicopter
                if (abs(rp.y - kVgHorizon) < 0.25) Fountains(c, p, nt, t, aa);
                Gantry(c, p, nt, aa);
                if (abs(_VgLifeB[3].x - 2.0) < 0.5) Helicopter(c, p, 3, nt, t, aa);
                if (abs(_VgLifeB[4].x - 2.0) < 0.5) Helicopter(c, p, 4, nt, t, aa);

                // lights out: a white flash over everything for a moment
                c += NlHex(255, 240, 220) * (half)(_VgDay.w * _VgDay.w) * 0.12h;

                // ---- calm: a light haze veil everywhere, more round the runner
                c = lerp(c, VgHaze(), (half)_Calm.y * (1.0h - nt * 0.6h));
                c = VgCalm(c, i.uv, (half)_Calm.x);
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
