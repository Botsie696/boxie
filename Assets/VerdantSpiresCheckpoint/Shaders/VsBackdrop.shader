// "Verdant Spires" (3.12, design 15): the backdrop - the reference's misty green sky over a city of domed towers,
// printed like a comic page.
//   sky      cream light high up melting into green mist, soft cloud puffs DRIFTING slowly across (two layers, two
//            speeds) so the sky is never still, a few darker mist blotches
//   towers   two parallax layers of tall stacked towers with domes and antennas, side pods, cables strung between them,
//            glowing orbs - the far layer pale sage and lost in the mist, the near one ochre / olive with ink edges
//   life     flocks of dark birds drifting, glowing motes rising
//   print    halftone in the mid tones, paper grain over everything
// Every layer slides at its own rate as the camera turns and travels (NeonLevelsController _NlBackdrop). The mist is
// light: it only lifts the far layer, never flattens the near one. A calm grade round the runner keeps the track first.
Shader "VerdantSpiresCheckpoint/Backdrop"
{
    Properties
    {
        _SkyTop ("Sky high (cream light)", Color) = (0.88, 0.86, 0.6, 1)
        _SkyMid ("Mist", Color) = (0.6, 0.72, 0.42, 1)
        _SkyBottom ("Deep mist", Color) = (0.25, 0.42, 0.26, 1)
        _Calm ("Calm: veil, extra near the runner, desaturate, unused", Vector) = (0.04, 0.14, 0.06, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "VsBackdrop"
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
            #include "Assets/VerdantSpiresCheckpoint/Shaders/VsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SkyTop, _SkyMid, _SkyBottom;
                float4 _Calm;
            CBUFFER_END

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

            // Soft rounded cloud puffs (the reference's cream blobs): a row of overlapping circles per cell, drifting.
            half CloudPuffs(float2 p, float X, float y0, float sc, float seed, float aa)
            {
                float ci0 = floor(X / sc);
                half cov = 0;
                [unroll] for (int j = -1; j <= 1; j++)
                {
                    float ci = ci0 + j;
                    float h1 = PixHash2(float2(ci, seed)), h2 = PixHash2(float2(ci, seed + 2.7)), h3 = PixHash2(float2(ci, seed + 5.1));
                    if (h1 < 0.35) continue;
                    float2 c0 = float2((ci + 0.5 + (h2 - 0.5) * 0.5) * sc, y0 + (h3 - 0.5) * sc * 0.9);
                    float d = 1e3;
                    [unroll] for (int b = 0; b < 4; b++)
                    {
                        float bb = b;
                        float2 bc = c0 + float2((bb - 1.5) * sc * 0.18, (b == 1 || b == 2 ? 0.08 : -0.02) * sc + 0.04 * sc * PixHash2(float2(ci, bb + seed)));
                        float r = sc * (b == 1 || b == 2 ? 0.17 : 0.12) * (0.8 + 0.4 * h3);
                        d = min(d, length((float2(X, p.y) - bc) * float2(1.0, 1.15)) - r);
                    }
                    d = max(d, c0.y - sc * 0.08 - p.y);   // flat-ish bottoms
                    cov = max(cov, SrFill(d, aa));
                }
                return cov;
            }

            // A tower of one layer: x centre, half width, top height, presence.
            float4 TowerOf(float ci, float cw, float hMin, float hMax, float seed)
            {
                float present = PixHash2(float2(ci, seed)) > 0.25 ? 1.0 : 0.0;
                float cx = (ci + 0.5 + (PixHash2(float2(ci, seed + 1.7)) - 0.5) * 0.45) * cw;
                float w = cw * (0.13 + 0.1 * PixHash2(float2(ci, seed + 2.3)));
                float top = lerp(hMin, hMax, PixHash2(float2(ci, seed + 3.1)));
                return float4(cx, w, top, present);
            }

            // One layer of stacked domed towers: rgb over, a = coverage.
            half4 Towers(float2 p, float X, float cw, float hMin, float hMax, float seed, half3 lit, half3 shade, half3 domeC, float near, float t, float aa)
            {
                half3 c = 0;
                half cov = 0;
                half3 ink = VsInk();
                float ci0 = floor(X / cw);
                [unroll] for (int j = -1; j <= 1; j++)
                {
                    float ci = ci0 + j;
                    float4 P = TowerOf(ci, cw, hMin, hMax, seed);
                    float dx = X - P.x;
                    half hs = P.w > 0.5 ? 1.0h : 0.0h;
                    // stacked segments: each a little narrower or wider (stepped, never wavy)
                    float seg = floor((P.z - p.y) / (P.y * 1.6));
                    float wy = P.y * (0.85 + 0.3 * PixHash2(float2(seg, ci + seed)));
                    float body = max(abs(dx) - wy, p.y - P.z);
                    // the dome and antenna
                    float2 dq = float2(dx, p.y - P.z);
                    float dome = max(length(dq * float2(1.0, 1.25)) - P.y * 0.95, -dq.y);
                    float ant = max(abs(dx) - P.y * 0.06, max(-dq.y, dq.y - P.y * 2.6));
                    // a side pod on some segments
                    float podSide = PixHash2(float2(seg, ci + 9.0)) > 0.5 ? 1.0 : -1.0;
                    float pod = SrBox(float2(dx - podSide * P.y * 1.2, frac((P.z - p.y) / (P.y * 1.6)) * P.y * 1.6 - P.y * 0.5), float2(P.y * 0.45, P.y * 0.3));
                    pod = PixHash2(float2(seg, ci + 4.0)) > 0.55 && p.y < P.z - P.y ? pod : 1e3;
                    float tw = min(min(body, dome), min(ant, pod));
                    half tc = SrFill(tw, aa) * hs;
                    // print: lit left, halftone right, ink edge on the near layer
                    float lx = dx / max(wy, 1e-4);
                    half3 tcol = lx < 0.1 ? lit : lerp(lit, shade, 0.85h);
                    tcol = lerp(tcol, lerp(tcol, ink, 0.3h), VsHalftone(float2(X, p.y) * 160.0, lx < 0.1 ? 0.1 : 0.45, aa * 160.0) * 0.7h);
                    half inDome = SrFill(dome, aa);
                    tcol = lerp(tcol, lx < 0.1 ? domeC : domeC * half3(0.75h, 0.7h, 0.6h), inDome);
                    // windows and orbs
                    float2 wq = float2(frac(dx / (P.y * 0.6)) - 0.5, frac(p.y / (P.y * 0.8)) - 0.5);
                    half win = SrFill(SrBox(wq, float2(0.16, 0.2)), aa / (P.y * 0.6)) * (half)step(PixHash2(floor(float2(dx / (P.y * 0.6), p.y / (P.y * 0.8))) + ci), 0.3) * SrFill(body + P.y * 0.15, aa);
                    tcol = lerp(tcol, lerp(shade, ink, 0.5h), win * 0.8h);
                    float2 oq = float2(dx - P.y * 0.6 * podSide, frac((P.z - p.y) / (P.y * 3.2)) * P.y * 3.2 - P.y * 1.6);
                    half orb = SrFill(length(oq) - P.y * 0.16, aa) * (half)step(0.5, PixHash2(float2(floor((P.z - p.y) / (P.y * 3.2)), ci + 6.0))) * (half)step(p.y, P.z);
                    tcol = lerp(tcol, NlHex(255, 248, 160), orb);
                    if (near > 0.5) tcol = lerp(tcol, ink, SrLine(tw, 0.0025, aa) * 0.8h);
                    c = lerp(c, tcol, tc);
                    cov = max(cov, tc);
                    c += NlHex(255, 230, 110) * (half)exp(-length(oq) / (P.y * 0.5)) * 0.25h * hs * (half)step(0.5, PixHash2(float2(floor((P.z - p.y) / (P.y * 3.2)), ci + 6.0))) * (half)near;
                    // a cable to the next tower
                    float4 Q = TowerOf(ci + 1.0, cw, hMin, hMax, seed);
                    if (P.w > 0.5 && Q.w > 0.5)
                    {
                        float xa = P.x, xb = Q.x;
                        float ya = min(P.z, Q.z) - 0.02 - 0.06 * PixHash2(float2(ci, seed + 4.4));
                        float s = saturate((X - xa) / max(xb - xa, 1e-3));
                        float by = ya - 0.05 * (1.0 - pow(s * 2.0 - 1.0, 2.0));
                        half cb = SrLine(p.y - by, 0.0012 + 0.001 * near, aa) * (half)step(xa, X) * (half)step(X, xb);
                        c = lerp(c, lerp(shade, ink, 0.6h), cb);
                        cov = max(cov, cb);
                    }
                }
                return half4(c, cov);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float level;
                half amt = NlAt(i.uv, level);
                if (amt < 0.001h || abs(level - VsLevel) > 0.5) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float pan = (_NlBackdrop.x + _NlBackdrop.z) * A;
                float aa = max(fwidth(p.y), 1e-5) * 1.2;

                // sky: cream light high, green mist lower, a few darker mist blotches
                half3 c = lerp((half3)_SkyMid.rgb, (half3)_SkyTop.rgb, (half)smoothstep(0.35, 0.95, p.y + 0.12 * (VsWash(float2(p.x * 2.0 + pan * 0.15, p.y * 2.0)) - 0.5)));
                c = lerp(c, (half3)_SkyBottom.rgb, (half)smoothstep(0.45, 0.0, p.y) * 0.55h);
                float bl = VsWash(float2((p.x + pan * 0.2) * 3.0 + t * 0.004, p.y * 3.5)) - 0.62;
                c = lerp(c, c * half3(0.86h, 0.92h, 0.82h), SrFill(-bl, aa * 4.0) * 0.6h);
                // far cloud puffs, drifting at two speeds
                half pf = CloudPuffs(p, p.x + pan * 0.25 + t * 0.006, 0.82, 0.32, 1.0, aa);
                c = lerp(c, NlHex(250, 246, 222), pf * 0.85h);
                half pn = CloudPuffs(p, p.x + pan * 0.35 + t * 0.011 + 3.0, 0.66, 0.24, 4.0, aa);
                c = lerp(c, NlHex(244, 242, 214), pn * 0.7h);

                // far towers: pale sage, lost in the mist at their feet
                half4 far = Towers(p, p.x + pan * 0.45 + 13.0, 0.26, 0.55, 0.92, 3.0, NlHex(150, 182, 112), NlHex(110, 150, 92), NlHex(176, 186, 116), 0.0, t, aa);
                far.rgb = lerp(far.rgb, (half3)_SkyMid.rgb, (half)(0.3 + 0.35 * smoothstep(0.55, 0.15, p.y)));
                c = lerp(c, far.rgb, far.a);
                // mist band between the layers
                c = lerp(c, (half3)_SkyMid.rgb, (half)(exp(-pow((p.y - 0.3) / 0.12, 2.0)) * 0.35));
                // near towers: ochre / olive, domes, ink edges, orbs
                half4 nr = Towers(p, p.x + pan * 0.8 + 5.0, 0.42, 0.45, 0.85, 11.0, NlHex(214, 170, 40), NlHex(110, 112, 50), NlHex(230, 150, 40), 1.0, t, aa);
                nr.rgb = lerp(nr.rgb, (half3)_SkyMid.rgb, (half)(0.12 + 0.3 * smoothstep(0.4, 0.05, p.y)));
                c = lerp(c, nr.rgb, nr.a);

                // birds: small dark flocks drifting
                half3 ink = VsInk();
                [unroll] for (int b = 0; b < 9; b++)
                {
                    float h1 = PixHash2(float2(b, 3.3)), h2 = PixHash2(float2(b, 8.1)), h3 = PixHash2(float2(b, 1.9));
                    float span = A + 0.6;
                    float bx = frac(h1 + t * (0.008 + 0.008 * h2) + pan * 0.05) * span - span * 0.5;
                    float by = 0.55 + 0.35 * h2 + 0.01 * sin(t * 0.7 + b * 2.0);
                    float s = 0.008 + 0.008 * h3;
                    float2 q = (p - float2(bx, by)) / s;
                    float flap = sin(t * (6.0 + 2.0 * h1) + b * 3.0);
                    float wing = min(SrSeg(q, float2(0.0, 0.0), float2(-1.0, 0.5 * flap + 0.3)), SrSeg(q, float2(0.0, 0.0), float2(1.0, 0.5 * flap + 0.3)));
                    c = lerp(c, ink, SrFill(wing - 0.16, aa / s));
                }
                // glowing motes rising
                [unroll] for (int f = 0; f < 10; f++)
                {
                    float h1 = PixHash2(float2(f, 12.1)), h2 = PixHash2(float2(f, 4.7));
                    float fy = frac(h2 + t * (0.006 + 0.008 * h1));
                    float fx = (h1 - 0.5) * A * 1.1 + 0.03 * sin(t * 0.9 + f * 4.0) + pan * 0.9;
                    fx = frac(fx / A + 0.5) * A - A * 0.5;
                    float2 q = p - float2(fx, 0.1 + fy * 0.75);
                    half fl = (half)(exp(-length(q) * 300.0) + exp(-length(q) * 70.0) * 0.25) * (half)sin(fy * 3.14159);
                    c += NlHex(255, 244, 150) * fl * 0.8h;
                }

                // paper grain
                c *= 1.0h + VsGrain(i.uv * _ScreenParams.xy * 0.5) * 0.04h;
                // calm round the runner, toward the mist
                float2 dd = (i.uv - _NlEye.xy) * float2(A, 1.0);
                half nearR = (half)(1.0 - smoothstep(0.08, 0.36, length(dd)));
                half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                c = lerp(c, l.xxx, (half)_Calm.z * (0.5h + 0.5h * nearR));
                c = lerp(c, (half3)_SkyMid.rgb, saturate((half)_Calm.x + (half)_Calm.y * nearR));
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
