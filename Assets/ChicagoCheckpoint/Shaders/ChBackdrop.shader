// "Chicago" (3.12, design 18): the backdrop - the city as a comic panel, a 360 degree panorama the camera's yaw turns
// (every heading looks down a different street; ChCommon.hlsl explains the ring).
//   sky        teal over a pale aqua horizon; at the level's end a turquoise zenith over peach / coral (_ChDay.x)
//   clouds     comic cumulus: puffy lobes on flat bases, cream with peach shading and lavender undersides, bold ink
//              outlines and the inner lobe curls of the reference; three layers drifting slowly
//   flights    airliners crossing slowly with contrails (one near, two far), a white Chicago star on the tail
//   life       (ChicagoController spawns it where the camera looks, _ChLife*) far jets laying contrails that form a moment
//              behind them, spread, wobble, break into puffs and fade (pink-gold at sunset), strobes blinking; Vs of
//              Canada geese flying south for the autumn; gulls wheeling low over the river and the lake. Red warning
//              lights on the Willis / Hancock antennas and Trump's spire, cloud shadows drifting over the city, skyline
//              windows lighting up toward sunset (_ChFx)
//   city       the BAKED panorama (_ChCity): Hancock, Willis far off, Trump, Marina City, Wrigley, Tribune, Navy Pier, the
//              lake, the river, autumn trees, water tanks - sharpened a little (it is drawn ~1.5x up on a tall phone)
//   water      the baked water (alpha 0.5) MOVES: comic ripple marks and glints drifting slowly, laid on the real ground
//              plane (perspective-correct); tour boats, water taxis and barges crawl along the river and sailboats on the
//              lake (ChicagoController moves them, _ChBoat), hidden behind bridges and banks by the water mask
// A haze veil and a calm round the runner keep the track the clearest thing on screen.
Shader "ChicagoCheckpoint/Backdrop"
{
    Properties
    {
        _Calm ("Calm: near runner, veil, sharpen, unused", Vector) = (0.45, 0.12, 0.45, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "ChBackdrop"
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
            #include "Assets/ChicagoCheckpoint/Shaders/ChCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Calm;
            CBUFFER_END

            // boats (ChicagoController): xy ground position (metres from the viewpoint, x east, y north), zw heading;
            // B: x length (m), y type (0 tour boat, 1 water taxi, 2 barge, 3 sailboat), z seed, w 1 = shown
            float4 _ChBoat[12];
            float4 _ChBoatB[12];

            // sky life (ChicagoController): xy a jet's nose / a flock's lead or centre (ring screen heights, Y), zw velocity
            // (screen heights / s); B: x age (s), y the age its contrail stops being laid, z size (screen heights), w kind
            // (0 off, 1 jet, 2 geese, 3 gulls); C: x contrail life (s) | the gulls' wheel radius, y fade, z seed, w birds
            float4 _ChLife[8];
            float4 _ChLifeB[8];
            float4 _ChLifeC[8];
            float4 _ChFx;       // x cloud shadows, y tower beacons on, z skyline lights at sunset, w unused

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

            // ------------------------------------------------------------ comic cumulus
            // One cloud's signed distance at p (screen heights): lobes along a flat base. Writes the inner lobe curls.
            float CloudD(float2 p, float cx, float by, float wd, float seed, float lineW, out float curl)
            {
                float d = 1e3;
                curl = 1e3;
                float2 cs[8];
                float rs[8];
                [unroll] for (int j = 0; j < 8; j++)
                {
                    float fx, r, y;
                    float hj = NlHash1(seed * 7.1 + j * 3.7);
                    if (j < 6)
                    {
                        fx = (j + 0.5) / 6.0;
                        r = wd * (0.13 + 0.12 * sin(3.14159 * fx)) * (0.82 + 0.36 * hj);
                        y = by + r * (0.5 + 0.3 * hj);
                    }
                    else
                    {
                        fx = 0.5 + (j == 6 ? -0.1 : 0.12) + (hj - 0.5) * 0.1;
                        r = wd * (0.13 + 0.05 * hj);
                        y = by + wd * (0.24 + 0.08 * hj);
                    }
                    cs[j] = float2(cx + (fx - 0.5) * wd, y);
                    rs[j] = r;
                    d = min(d, length(p - cs[j]) - r);
                }
                d = max(d, by - p.y);                                  // the flat base
                // the curls: a short stroke on the crown of some lobes where they overlap the others (inside the cloud) - only the
                // top of the arc, so it reads as a puff's edge, not a drawn circle
                [unroll] for (int k = 0; k < 8; k++)
                {
                    float2 q = p - cs[k];
                    float ad = abs(length(q) - rs[k]);
                    float up = step(0.62, q.y / rs[k]) * step(abs(q.x), rs[k] * 0.72) * step(0.45, NlHash1(seed * 3.3 + k * 1.9));
                    curl = min(curl, up > 0.5 && d < -lineW * 2.5 ? ad : 1e3);
                }
                return d;
            }

            // One layer of clouds: N cells round the ring (they wrap with it). Returns rgb + coverage.
            half4 CloudLayer(float2 p, int N, float baseY, float size, float seed, half hazeK, float aa, bool curls)
            {
                float cw = kChRing / N;
                float x = frac(p.x / kChRing) * kChRing;
                float ci = floor(x / cw);
                half4 o = 0;
                half d2best = 0;
                [unroll] for (int k = -1; k <= 1; k++)
                {
                    float i = ci + k;
                    float iw = fmod(i + N, N);
                    float h1 = NlHash1(iw * 1.31 + seed), h2 = NlHash1(iw * 2.17 + seed + 4.0), h3 = NlHash1(iw * 3.07 + seed + 9.0);
                    if (h1 < 0.22) continue;
                    float cx = (i + 0.5 + (h2 - 0.5) * 0.4) * cw;
                    float wd = cw * size * (0.6 + 0.5 * h3);
                    float by = baseY + (h2 - 0.5) * 0.035 + (h3 - 0.5) * 0.02;
                    if (abs(x - cx) > wd * 0.76 || p.y < by - 0.004 || p.y > by + wd * 0.62) continue;   // outside its box
                    float2 q = float2(x, p.y);
                    float curl;
                    float lw = aa * 0.9;
                    float d = CloudD(q, cx, by, wd, iw + seed * 13.0, lw, curl);
                    half cov = SrFill(d, aa);
                    if (cov <= 0.0h) continue;
                    // shading: the side away from the light (lower right) and the underside
                    float c2;
                    float ds = CloudD(q + float2(0.06, -0.09) * wd, cx, by, wd, iw + seed * 13.0, lw, c2);
                    half shade = (half)smoothstep(-0.004, 0.004, ds);
                    half under = (half)(1.0 - smoothstep(0.0, wd * 0.09, q.y - by));
                    half dk = ChDusk();
                    half3 body = lerp(NlHex(248, 238, 200), NlHex(255, 222, 176), dk);
                    half3 sh = lerp(NlHex(238, 180, 152), NlHex(244, 140, 124), dk);
                    half3 un = lerp(NlHex(162, 170, 190), NlHex(150, 112, 150), dk);
                    half3 c = lerp(body, sh, shade);
                    c = lerp(c, un, under * 0.85h);
                    // a few warm hatch strokes in the shade
                    float hs = frac((q.x + q.y) * 140.0 / max(wd * 3.0, 0.05));
                    c = lerp(c, c * 0.9h, shade * (half)step(0.8, hs) * 0.6h);
                    // ink: the outline and the lobe curls
                    half3 ink = lerp(ChInk(), ChSky(p.y), hazeK);
                    c = lerp(c, ink, SrLine(d + lw, lw, aa));
                    if (curls) c = lerp(c, ink, SrLine(curl, lw * 0.8, aa) * 0.9h);
                    c = lerp(c, ChSky(p.y), hazeK);
                    o.rgb = lerp(o.rgb, c, cov);
                    o.a = max(o.a, cov);
                }
                return o;
            }

            // ------------------------------------------------------------ airliners
            float TriD(float2 p, float2 a, float2 b, float2 c)
            {
                float2 e0 = b - a, e1 = c - b, e2 = a - c;
                float2 v0 = p - a, v1 = p - b, v2 = p - c;
                float2 pq0 = v0 - e0 * saturate(dot(v0, e0) / dot(e0, e0));
                float2 pq1 = v1 - e1 * saturate(dot(v1, e1) / dot(e1, e1));
                float2 pq2 = v2 - e2 * saturate(dot(v2, e2) / dot(e2, e2));
                float s = sign(e0.x * e2.y - e0.y * e2.x);
                float2 d = min(min(float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                                   float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                                   float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
                return -sqrt(d.x) * sign(d.y);
            }

            // A plane at local q (length 1, nose toward +x). Returns rgb + coverage.
            half4 Plane(float2 q, float aa, half hazeK, float Y)
            {
                if (abs(q.x) > 0.6 || abs(q.y) > 0.42) return 0;
                float fus = SrSeg(q, float2(-0.44, 0.0), float2(0.39, 0.0)) - 0.052;
                float fin = TriD(q, float2(-0.47, 0.03), float2(-0.33, 0.03), float2(-0.5, 0.21));
                float tail = TriD(q, float2(-0.38, -0.01), float2(-0.5, -0.09), float2(-0.47, 0.0));
                float wingF = min(TriD(q, float2(-0.02, 0.03), float2(-0.13, 0.03), float2(-0.25, 0.17)), TriD(q, float2(-0.02, 0.03), float2(-0.25, 0.17), float2(-0.2, 0.17)));
                float wingN = min(TriD(q, float2(0.08, -0.03), float2(-0.14, -0.03), float2(-0.33, -0.34)), TriD(q, float2(0.08, -0.03), float2(-0.33, -0.34), float2(-0.25, -0.34)));
                float eng = SrEllipse(q - float2(-0.07, -0.13), float2(0.065, 0.028));
                float all = min(min(min(fus, fin), min(tail, wingF)), min(wingN, eng));
                half cov = SrFill(all, aa);
                if (cov <= 0.0h) return 0;
                half3 white = NlHex(246, 242, 230), belly = NlHex(184, 192, 206), wingC = NlHex(170, 180, 196), teal = NlHex(40, 138, 150);
                half3 c = wingC * 0.8h;                                           // the far wing (behind)
                c = lerp(c, wingC, SrFill(wingN, aa));
                c = lerp(c, NlHex(110, 120, 136), SrFill(eng, aa));
                c = lerp(c, lerp(belly, white, (half)smoothstep(-0.03, 0.01, q.y)), SrFill(fus, aa));
                c = lerp(c, teal, SrFill(abs(q.y - 0.004) - 0.009, aa) * SrFill(fus, aa));   // the cheatline
                // windows and the cockpit
                float wx = frac((q.x + 0.3) / 0.034);
                c = lerp(c, NlHex(40, 52, 70), SrFill(length(float2((wx - 0.5) * 0.034, q.y - 0.022)) - 0.007, aa) * (half)step(-0.3, q.x) * (half)step(q.x, 0.3));
                c = lerp(c, NlHex(40, 52, 70), SrFill(SrBox(q - float2(0.37, 0.022), float2(0.022, 0.009)), aa));
                c = lerp(c, teal, SrFill(fin, aa));
                c = lerp(c, NlHex(246, 242, 230), SrFill(ChStar(q - float2(-0.44, 0.11), 0.05), aa));   // a Chicago star on the tail
                c = lerp(c, wingC, SrFill(tail, aa));
                // ink outlines on every part
                half3 ink = lerp(ChInk(), ChSky(Y), hazeK);
                float edges = min(min(abs(fus), abs(fin)), min(min(abs(wingN), abs(eng)), min(abs(tail), abs(wingF))));
                c = lerp(c, ink, SrLine(edges, aa * 0.9, aa));
                c = lerp(c, ChSky(Y), hazeK);
                return half4(c, cov);
            }

            // A plane crossing the ring: x (screen heights), altitude Y, speed, size, climb (radians), contrail length.
            void Flight(inout half3 c, float2 p, float x0, float Y, float speed, float size, float climb, float trail, half hazeK, float t, float aa)
            {
                float px = x0 + t * speed;
                float dx = frac((p.x - px) / kChRing + 0.5) * kChRing - kChRing * 0.5;   // wrapped
                float dir = speed >= 0.0 ? 1.0 : -1.0;
                float2 q = float2(dx * dir, p.y - Y) / size;
                q = SrRot(q, -climb);
                // the contrails: two soft white lines from the engines, spreading and fading behind
                if (q.x < -0.2 && q.x > -trail)
                {
                    float back = -q.x - 0.2;
                    float fade = 1.0 - back / trail;
                    float wdt = 0.012 + back * 0.012;
                    half cl = SrLine(abs(q.y + 0.1) - 0.05 - back * 0.01, wdt, aa / size) * (half)(fade * fade);
                    c = lerp(c, lerp(NlHex(250, 248, 240), ChSky(p.y), hazeK), cl * 0.55h);
                }
                half4 pl = Plane(q, aa / size, hazeK, p.y);
                c = lerp(c, pl.rgb, pl.a);
            }

            // ------------------------------------------------------------ boats on the ground plane
            half4 Boat(float2 g, float2 rad, float dist, int i, float t, float aa)
            {
                float4 a = _ChBoat[i], b = _ChBoatB[i];
                if (b.w < 0.5) return 0;
                float2 dvec = g - a.xy;
                float L = b.x;
                if (dot(dvec, dvec) > (L * 2.5 + 40.0) * (L * 2.5 + 40.0)) return 0;
                float2 fw = a.zw, sd = float2(-a.w, a.z);
                float lx = dot(dvec, fw), ly = dot(dvec, sd);
                int type = (int)(b.y + 0.5);
                float W = type == 3 ? L * 0.32 : type == 2 ? L * 0.22 : L * 0.27;
                half4 o = 0;
                // the wake: a V of foam behind the stern and a churned line down the middle
                float back = -lx - L * 0.5;
                if (back > 0.0 && back < L * 2.2)
                {
                    float spread = W * 0.5 + back * 0.28;
                    half fade = (half)(1.0 - back / (L * 2.2));
                    half v = SrLine(abs(ly) - spread, aa * 1.2 + back * 0.02, aa) * fade;
                    half mid = SrLine(ly, W * 0.18 * (1.0 - back / (L * 2.2)), aa) * fade * 0.7h;
                    o = half4(NlHex(236, 248, 240), max(v, mid) * 0.75h);
                }
                // the hull: a rounded stern and a pointed bow
                float bow = saturate((lx - (L * 0.5 - W * 1.1)) / (W * 1.1));
                float hw = W * 0.5 * (1.0 - bow * bow * 0.92);
                float hull = max(abs(ly) - hw, abs(lx) - L * 0.5);
                half hc = SrFill(hull, aa);
                half3 hullC = type == 1 ? NlHex(250, 204, 60) : type == 2 ? NlHex(150, 96, 70) : NlHex(244, 240, 230);
                half3 stripe = type == 1 ? NlHex(40, 40, 48) : type == 2 ? NlHex(90, 60, 50) : NlHex(40, 70, 120);
                half3 c = hullC;
                c = lerp(c, stripe, SrLine(abs(ly) - hw + W * 0.08, W * 0.05, aa));
                // what stands on the deck seems shifted away from the viewpoint (it is higher): sample it there
                float lift = dist * (type == 3 ? 2.5 : 2.2) / kChCamH;
                float2 dq = dvec - rad * lift;
                float cx = dot(dq, fw), cy = dot(dq, sd);
                half top = 0;
                half3 topC = 0;
                if (type == 0)
                {
                    float cab = SrBox(float2(cx + L * 0.06, cy), float2(L * 0.3, W * 0.3)) - W * 0.06;
                    top = SrFill(cab, aa);
                    topC = lerp(NlHex(70, 160, 170), NlHex(250, 246, 236), (half)step(0.5, frac(cx / (L * 0.08))));   // a striped canopy
                    topC = lerp(topC, ChInk(), SrLine(cab, aa * 0.8, aa));
                }
                else if (type == 1)
                {
                    float cab = SrBox(float2(cx + L * 0.05, cy), float2(L * 0.24, W * 0.3)) - W * 0.05;
                    top = SrFill(cab, aa);
                    topC = lerp(NlHex(250, 246, 236), NlHex(60, 80, 100), SrLine(abs(cy) - W * 0.2, W * 0.05, aa));
                    topC = lerp(topC, ChInk(), SrLine(cab, aa * 0.8, aa));
                }
                else if (type == 2)
                {
                    float2 bq = float2(frac(cx / (L * 0.2)) - 0.5, cy / W);
                    float crate = SrBox(bq, float2(0.4, 0.36));
                    top = SrFill(crate, aa / (L * 0.2)) * (half)step(abs(cx), L * 0.38);
                    topC = lerp(NlHex(80, 120, 130), NlHex(200, 150, 80), (half)step(0.5, NlHash1(floor(cx / (L * 0.2)) + b.z)));
                }
                else
                {
                    // the sail: a tall white triangle standing up from the mast (it leans away from the viewpoint)
                    float s = dot(dvec, normalize(rad));
                    float acrossR = dot(dvec, float2(-rad.y, rad.x) / max(length(rad), 1e-3));
                    float mastH = L * 1.3 * dist / kChCamH;
                    float sailD = TriD(float2(acrossR, s), float2(-L * 0.05, 0.0), float2(L * 0.32, mastH * 0.12), float2(0.0, mastH));
                    top = SrFill(sailD, aa);
                    topC = lerp(NlHex(250, 248, 240), NlHex(90, 170, 210), SrLine(sailD + L * 0.06, L * 0.03, aa));
                    topC = lerp(topC, ChInk(), SrLine(sailD, aa * 0.8, aa));
                }
                c = lerp(c, ChInk(), SrLine(hull, aa * 0.8, aa));
                half4 h = half4(c, hc);
                o.rgb = lerp(o.rgb, h.rgb, h.a);
                o.a = max(o.a, h.a);
                o.rgb = lerp(o.rgb, topC, top);
                o.a = max(o.a, top);
                return o;
            }

            // ------------------------------------------------------------ sky life
            float WrapX(float dx) { return dx - kChRing * floor(dx / kChRing + 0.5); }   // ring x difference, wrapped

            // A far airliner laying a contrail: the air crushed through its engines freezes into a white line a moment behind
            // it, then widens, softens, wobbles and breaks into puffs as it ages and fades (lit pink-gold at sunset). A point
            // b behind the jet was laid b / speed seconds ago: the trail is simply where the jet has been.
            void FarJet(inout half3 c, float2 p, int i, half dk, float t, float aa)
            {
                float4 A = _ChLife[i], B = _ChLifeB[i], C = _ChLifeC[i];
                float spd = max(length(A.zw), 1e-5);
                float2 fw = A.zw / spd;
                float2 q = float2(WrapX(p.x - A.x), p.y - A.y);
                float back = -dot(q, fw);                                           // how far behind the jet
                float side = dot(q, float2(-fw.y, fw.x)) * (fw.x < 0.0 ? -1.0 : 1.0); // + = up on screen either way
                float age = B.x, size = B.z, life = max(C.x, 0.5);
                float k = size / 0.01;                                              // nearer jets lay wider trails
                float bMin = max(age - B.y, 0.0) * spd;                             // where it stopped laying one
                float bMax = min(age, life) * spd;                                  // the oldest bit still there
                float wMax = (0.0006 + life * 0.00016) * k * 1.6 + aa * 2.0;
                if (back > bMin - aa && back < bMax && abs(side) < wMax)
                {
                    float a = back / spd;                                           // seconds since this bit was laid
                    float w = (0.0006 + a * 0.00016) * k;
                    float sd = side + sin(back * 90.0 / k + C.z) * a * 0.00005 * k; // a slow wobble down its length
                    float n = SrNoise2(float2(back * 160.0 / k, C.z * 7.0 + a * 0.08));
                    float wn = w * (1.0 + (n - 0.5) * saturate(a * 0.08) * 0.9);    // puffing out as it ages
                    half body = (half)(1.0 - smoothstep(wn * 0.25, wn + aa, abs(sd)));
                    half fadeK = (half)pow(saturate(1.0 - a / life), 1.3);
                    half born = (half)smoothstep(0.2, 1.4, a);                      // clear air right behind the engines
                    half stop = (half)smoothstep(bMin, bMin + 0.006 * k, back);     // a soft end where it stopped
                    half gaps = (half)lerp(1.0, smoothstep(0.25, 0.55, n), saturate(a * 0.05));   // old trails break up
                    half amt = body * fadeK * born * stop * gaps * 0.62h;
                    half3 col = lerp(NlHex(252, 251, 246), NlHex(255, 200, 172), dk * 0.85h);
                    c = lerp(c, lerp(col, ChSky(p.y), 0.18h), amt);
                }
                // the jet: a sunlit silver sliver, a wing strobe, a red belly beacon toward sunset
                if (C.y > 0.0 && abs(q.x) < size * 0.8 && abs(q.y) < size * 0.6)
                {
                    float2 jq = float2(-back, side) / size;
                    float fus = SrSeg(jq, float2(-0.45, 0.0), float2(0.45, 0.0)) - 0.065;
                    float wing = SrSeg(jq, float2(0.06, -0.01), float2(-0.16, -0.22)) - 0.045;
                    float fin = SrSeg(jq, float2(-0.36, 0.03), float2(-0.47, 0.2)) - 0.045;
                    half cov = SrFill(min(fus, min(wing, fin)), aa / size) * (half)C.y;
                    half3 jc = lerp(NlHex(178, 188, 202), NlHex(250, 248, 242), (half)smoothstep(-0.06, 0.03, jq.y));
                    jc = lerp(jc, NlHex(255, 206, 170), dk * 0.45h);
                    c = lerp(c, lerp(jc, ChSky(p.y), 0.15h), cov);
                    float dq = length(jq - float2(-0.16, -0.22)) * size;
                    half flash = (half)step(frac(t * 0.85 + C.z), 0.08);
                    c += (half)(exp(-dq * 1400.0) * 0.9) * flash * (half)C.y;
                    float dr = length(jq - float2(0.02, -0.07)) * size;
                    half blink = (half)step(0.55, frac(t * 0.6 + C.z * 1.7));
                    c += NlHex(255, 70, 60) * (half)(exp(-dr * 1500.0) * 0.8) * blink * dk * (half)C.y;
                }
            }

            // A skein of Canada geese flying south for the autumn: a V of dark, long-necked birds, the wing beat rippling
            // back down each arm, the line breathing a little. Seen from the side, so the V lies open toward the back.
            void Geese(inout half3 c, float2 p, int i, float t, float aa)
            {
                float4 A = _ChLife[i], B = _ChLifeB[i], C = _ChLifeC[i];
                float s = B.z, n = C.w;
                float dir = A.z < 0.0 ? -1.0 : 1.0;
                float2 q = float2(WrapX(p.x - A.x) * dir, p.y - A.y);              // x forward along the flight
                float rows = floor(n * 0.5) + 1.0;
                if (q.x > s || q.x < -(rows * 0.9 + 1.0) * s || abs(q.y) > (rows * 0.5 + 1.0) * s) return;
                half cov = 0.0h;
                [loop] for (int k = 0; k < 13; k++)
                {
                    float kk = (float)k;
                    if (kk >= n) break;
                    float row = floor((kk + 1.0) * 0.5);
                    float arm = frac(kk * 0.5) > 0.25 ? 1.0 : -1.0;                // odd birds on the upper arm
                    float2 bp = float2(-row * 0.85, arm * row * (arm > 0.0 ? 0.42 : 0.34)) * s;
                    bp += float2(sin(t * 0.7 + kk * 1.7) * 0.09, sin(t * 1.1 + kk * 2.3) * 0.07) * s;
                    float2 bq = (q - bp) / s;
                    if (abs(bq.x) > 0.65 || abs(bq.y) > 0.6) continue;
                    float f = sin(t * 6.0 - row * 0.8 + C.z);
                    float d = SrEllipse(bq, float2(0.24, 0.065));
                    d = min(d, SrSeg(bq, float2(0.16, 0.02), float2(0.42, 0.07)) - 0.028);       // the long neck
                    d = min(d, length(bq - float2(0.45, 0.075)) - 0.05);                         // the head
                    d = min(d, SrSeg(bq, float2(0.03, 0.02), float2(-0.08, 0.5 * f)) - 0.045);  // near wing
                    d = min(d, SrSeg(bq, float2(-0.02, 0.03), float2(-0.12, 0.42 * f + 0.05)) - 0.035);   // far wing
                    cov = max(cov, SrFill(d, aa / s));
                }
                c = lerp(c, lerp(NlHex(54, 48, 46), ChSky(p.y), 0.3h), cov * (half)C.y);
            }

            // A few gulls wheeling low over the river and the lake: white, black-tipped bent wings, gliding round lazy loops
            // and now and then beating. Coming at you they show the whole M, crossing a narrower one.
            void Gulls(inout half3 c, float2 p, int i, half dk, float t, float aa)
            {
                float4 A = _ChLife[i], B = _ChLifeB[i], C = _ChLifeC[i];
                float s = B.z, R = C.x;
                float2 q = float2(WrapX(p.x - A.x), p.y - A.y);
                if (abs(q.x) > R + s || abs(q.y) > R * 0.55 + s) return;
                half cov = 0.0h, tipK = 0.0h;
                [loop] for (int k = 0; k < 6; k++)
                {
                    float kk = (float)k;
                    if (kk >= C.w) break;
                    float h = NlHash1(C.z * 3.7 + kk * 5.3);
                    float w = (0.28 + 0.2 * h) * (frac(h * 13.0) > 0.5 ? 1.0 : -1.0);   // each wheels its own way
                    float th = B.x * w + kk * 2.4 + h * 6.0;
                    float r = R * (0.45 + 0.55 * frac(h * 7.3));
                    float2 bp = float2(cos(th) * r, sin(th) * r * 0.38 + sin(th * 0.5 + kk) * R * 0.12);
                    float2 bq = (q - bp) / s;
                    if (abs(bq.x) > 0.6 || abs(bq.y) > 0.5) continue;
                    bq.x /= lerp(1.0, 0.6, abs(sin(th)));
                    float g = smoothstep(0.55, 0.85, sin(t * 0.5 + kk * 1.9 + C.z));       // now and then a few beats
                    float f = sin(t * 9.0 + kk * 2.0) * (0.12 + 0.88 * g);
                    float2 m = float2(abs(bq.x), bq.y);
                    float2 elbow = float2(0.2, 0.09 + 0.16 * f), tip = float2(0.5, -0.03 + 0.34 * f);
                    float d = min(SrSeg(m, float2(0.0, 0.0), elbow) - 0.04, SrSeg(m, elbow, tip) - 0.028);
                    d = min(d, SrEllipse(bq, float2(0.09, 0.04)));
                    half cv = SrFill(d, aa / s);
                    cov = max(cov, cv);
                    tipK = max(tipK, cv * (half)smoothstep(0.36, 0.42, m.x));
                }
                if (cov <= 0.0h) return;
                half3 col = lerp(NlHex(250, 250, 246), NlHex(255, 222, 196), dk * 0.5h);
                c = lerp(c, lerp(col, NlHex(60, 64, 74), tipK), cov * (half)C.y);
            }

            // A red aircraft-warning light on an antenna top (at = its ring point, from the baker's projection of
            // ChicagoBaker.Landmarks): a slow glow and fade, a red pin at noon, a little red star at sunset.
            void Beacon(inout half3 c, float2 p, float2 at, float phase, half dk, float t, float aa)
            {
                float2 q = float2(WrapX(p.x - at.x), p.y - at.y);
                if (abs(q.x) > 0.012 || abs(q.y) > 0.012) return;
                float r = length(q);
                half on = (half)smoothstep(0.15, 0.85, 0.5 + 0.5 * sin(t * 3.1 + phase));
                c = lerp(c, NlHex(255, 70, 56), SrFill(r - 0.0009, aa) * on * (0.55h + 0.45h * dk));
                c += NlHex(255, 60, 50) * (half)exp(-r * 420.0) * on * (0.15h + 0.45h * dk);
            }

            // ------------------------------------------------------------ the frame
            half4 Frag(Varyings i) : SV_Target
            {
                half amt = ChAt(i.uv);
                if (amt < 0.001h) return half4(0, 0, 0, 0);
                float t = _NlBackdrop.y;
                float2 rp = ChRingAt(i.uv);                         // ring u, Y
                float2 p = float2(rp.x * kChRing, rp.y);            // ring point in screen heights
                float aa = max(fwidth(rp.y), 1e-5) * 1.0;
                half dk = ChDusk();

                // ---- sky
                half3 c = ChSky(rp.y);
                // the low sun's glow over the west at sunset
                float su = frac(rp.x - 0.74 + 0.5) - 0.5;
                c += lerp(NlHex(255, 230, 190), NlHex(255, 150, 110), dk) * (half)(exp(-abs(su) * 9.0) * exp(-max(rp.y - kChHorizon, 0.0) * 9.0) * (0.12 + 0.35 * dk));

                // ---- clouds, drifting with the wind; they follow the runner's sideways travel (_ChPano.z) a little less than
                // the city does: a hint of depth. Never scale p.x itself: p.x wraps at the ring's end, and a scaled ring no
                // longer meets itself there - every cloud was cut by a hard vertical seam at bearing 0 (12-05 fix).
                if (rp.y > kChHorizon - 0.01)
                {
                    float drift = t * 0.0035;
                    float2 cp = float2(p.x - _ChPano.z * 0.06 + drift, rp.y);
                    half4 far = CloudLayer(cp + float2(drift * 0.4, 0.0), 14, kChHorizon + 0.03, 0.75, 3.0, 0.45h, aa, false);
                    c = lerp(c, far.rgb, far.a);
                    // far jets and their contrails, behind the nearer clouds
                    [loop] for (int j = 0; j < 4; j++)
                        if (abs(_ChLifeB[j].w - 1.0) < 0.5) FarJet(c, p, j, dk, t, aa);
                    half4 mid = CloudLayer(cp + float2(drift, 0.0), 8, kChHorizon + 0.1, 0.8, 11.0, 0.18h, aa, true);
                    c = lerp(c, mid.rgb, mid.a);
                    // flights between the layers
                    Flight(c, p, 0.4, kChHorizon + 0.07, -0.004, 0.018, 0.0, 6.0, 0.5h, t, aa);
                    Flight(c, p, 1.6, kChHorizon + 0.15, 0.006, 0.032, 0.04, 5.0, 0.3h, t, aa);
                    half4 nearC = CloudLayer(cp + float2(drift * 1.6, 0.0), 5, kChHorizon + 0.21, 0.85, 23.0, 0.04h, aa, true);
                    c = lerp(c, nearC.rgb, nearC.a);
                    Flight(c, p, 0.0, kChHorizon + 0.235, 0.0095, 0.085, -0.06, 4.0, 0.06h, t, aa);
                    // geese, nearer than any cloud
                    [loop] for (int gs = 4; gs < 6; gs++)
                        if (abs(_ChLifeB[gs].w - 2.0) < 0.5) Geese(c, p, gs, t, aa);
                }

                // ---- the baked city, sharpened a little
                if (_ChCityMap.x > 0.5)
                {
                    float2 sp = float2(rp.x, max(rp.y, 0.001));
                    half4 c0 = ChCityRaw(sp);
                    float du = _ChCityMap.z, dv = _ChCityMap.w * _ChCityMap.y;
                    half4 n1 = ChCityRaw(sp + float2(du, 0.0)), n2 = ChCityRaw(sp - float2(du, 0.0));
                    half4 n3 = ChCityRaw(sp + float2(0.0, dv)), n4 = ChCityRaw(sp - float2(0.0, dv));
                    half4 avg = (n1 + n2 + n3 + n4) * 0.25h;
                    half sharpen = (half)_Calm.z;
                    half3 city = max(c0.rgb + (c0.rgb - avg.rgb) * sharpen, 0.0h);
                    half cover = ChCover(c0.a, sp.y);
                    // the ground point behind this pixel (metres from the viewpoint, x east, y north)
                    float tv = ChTanAt(sp.y);
                    float dist = kChCamH / max(-tv, 0.02);
                    float th = sp.x * 6.2831853;
                    float2 rad = float2(sin(th), cos(th));
                    float2 g = rad * dist;
                    // cloud shadows drifting over the city, laid on the ground (so they shrink into the distance)
                    float2 sq = (g + float2(-t * 5.0, t * 2.0)) / 480.0;
                    float2 sw = fwidth(sq);
                    if (_ChFx.x > 0.001 && sp.y < kChHorizon)
                    {
                        half keep = (half)saturate(1.5 - max(sw.x, sw.y) * 5.0) * (half)(1.0 - smoothstep(kChHorizon - 0.03, kChHorizon - 0.002, sp.y));
                        float sn = SrNoise2(sq) * 0.62 + SrNoise2(sq * 2.2 + 3.7) * 0.38;
                        half shade = (half)smoothstep(0.55, 0.64, sn) * keep * (half)saturate(_ChFx.x);
                        city = lerp(city, city * half3(0.72h, 0.78h, 0.9h), shade);
                    }
                    // the skyline's windows lighting up toward sunset, now and then one switching on or off
                    if (_ChFx.z > 0.01 && dk > 0.25h && sp.y > kChHorizon + 0.003 && c0.a > 0.5h)
                    {
                        float2 wq = float2(p.x * (650.0 / kChRing), sp.y / 0.0034);   // 650 windows round the ring: no seam at the wrap
                        float2 wi = floor(wq);
                        float wh = NlHash(wi + 17.0);
                        float wOn = NlHash(wi + floor(t * 0.04 + wh * 7.0) * 3.1);
                        half lit = (half)step(1.0 - 0.3 * saturate((dk - 0.25) / 0.6), wOn);
                        half win = SrFill(SrBox(frac(wq) - 0.5, float2(0.2, 0.26)), 0.12) * lit;
                        half tower = (half)smoothstep(0.7, 0.98, c0.a);
                        city += NlHex(255, 200, 120) * win * tower * (half)_ChFx.z * 0.55h * (half)smoothstep(0.25, 0.8, dk);
                    }
                    // the water moves
                    half water = min(min(ChWater(c0.a), min(ChWater(n1.a), ChWater(n2.a))), min(ChWater(n3.a), ChWater(n4.a)));
                    if (water > 0.01h)
                    {
                        half3 wc = city;
                        // ripple marks: short ink dashes and pale glints on the ground, drifting slowly downstream
                        float2 gq = (g + float2(-t * 0.9, t * 0.25)) / float2(15.0, 6.0);
                        float2 gw = fwidth(gq);
                        half near = (half)saturate(1.6 - max(gw.x, gw.y) * 9.0);      // fade where the marks get pixel-small
                        if (near > 0.0h)
                        {
                            float2 gi = floor(gq);
                            float2 gf = frac(gq) - 0.5;
                            float hh = NlHash(gi);
                            gf -= (float2(NlHash(gi + 3.1), NlHash(gi + 7.7)) - 0.5) * 0.45;
                            float dash = SrSeg(gf * float2(1.0, 1.0), float2(-0.22, 0.0), float2(0.22, 0.0)) + 0.06 * abs(gf.x) * 0.0;
                            float lw = max(gw.x, gw.y) * 0.7;
                            half ink = SrLine(dash, lw, max(gw.x, gw.y) * 0.6) * (half)step(0.45, hh);
                            wc = lerp(wc, wc * 0.62h, ink * near);
                            float2 gq2 = gq * float2(1.3, 1.0) + float2(0.37, 0.61);
                            float2 gi2 = floor(gq2);
                            float2 gf2 = frac(gq2) - 0.5;
                            float h2 = NlHash(gi2 + 11.0);
                            half twinkle = (half)step(0.55, frac(t * 0.18 + h2 * 5.0));
                            float glint = SrSeg(gf2, float2(-0.15, 0.0), float2(0.15, 0.0));
                            half gl = SrLine(glint, lw, max(gw.x, gw.y) * 0.6) * (half)step(0.6, h2) * twinkle;
                            wc = lerp(wc, min(wc * 1.35h + 0.06h, 1.0h), gl * near);
                        }
                        // a slow shimmer over the whole surface
                        wc *= (half)(0.97 + 0.04 * sin(g.x * 0.05 + g.y * 0.08 + t * 0.5));
                        // the boats
                        if (_ChDay.z > 0.5)
                        {
                            float bAA = max(length(fwidth(g)), 0.05) * 0.8;
                            [unroll] for (int b = 0; b < 12; b++)
                            {
                                half4 bt = Boat(g, rad, dist, b, t, bAA);
                                wc = lerp(wc, bt.rgb, bt.a);
                            }
                        }
                        city = lerp(city, wc, water);
                    }
                    // sunset light on the city, and the far ground melting into the horizon (in the sky's colour of the hour)
                    city *= lerp(half3(1.0h, 1.0h, 1.0h), half3(1.08h, 0.92h, 0.88h), dk);
                    half far = (half)smoothstep(kChHorizon - 0.09, kChHorizon + 0.004, sp.y) * (half)step(sp.y, kChHorizon + 0.004);
                    city = lerp(city, ChSky(kChHorizon - 0.004), far * 0.7h);
                    c = lerp(c, city, cover);
                }

                // ---- antenna lights (Willis' two, Hancock's two, Trump's spire) and gulls low over the water
                if (_ChFx.y > 0.5 && p.y > 0.76 && p.y < 0.825)
                {
                    Beacon(c, p, float2(1.17897, 0.81141), 0.0, dk, t, aa);
                    Beacon(c, p, float2(1.17544, 0.80826), 1.3, dk, t, aa);
                    Beacon(c, p, float2(0.28891, 0.77480), 2.1, dk, t, aa);
                    Beacon(c, p, float2(0.29337, 0.77275), 2.9, dk, t, aa);
                    Beacon(c, p, float2(0.56515, 0.78549), 4.0, dk, t, aa);
                }
                if (abs(p.y - kChHorizon) < 0.13)
                {
                    [loop] for (int gl = 6; gl < 8; gl++)
                        if (abs(_ChLifeB[gl].w - 3.0) < 0.5) Gulls(c, p, gl, dk, t, aa);
                }

                // ---- calm: a light haze veil everywhere, more round the runner
                c = lerp(c, ChHaze(), (half)_Calm.y);
                c = ChCalm(c, i.uv, (half)_Calm.x);
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
