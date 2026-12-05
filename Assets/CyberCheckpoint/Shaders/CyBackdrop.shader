// "Cyber City" (3.12, design 13): the backdrop - the canyon of the reference seen from above at night, in rain.
//   sky        ink navy at the top, smog banks lit magenta / violet from beneath, a pink-violet glow rising from below
//   towers     two layers of far towers: thousands of windows, vertical neon signs down their edges, a giant screen
//              playing on some (CyScreen), amber beacons on the roofs
//   beams      searchlights sweeping up through the smog
//   traffic    flying cars: little head / tail lights crossing in lanes between the towers
//   rain       fine diagonal streaks over everything
// The whole strip slides as the camera turns and travels (NeonLevelsController _NlBackdrop), each layer at its own rate.
// A calm grade round the runner (darker, less colour) keeps the track the clearest thing on screen.
Shader "CyberCheckpoint/Backdrop"
{
    Properties
    {
        _SkyTop ("Sky top", Color) = (0.0015, 0.002, 0.01, 1)
        _SkyMid ("Sky middle", Color) = (0.01, 0.004, 0.04, 1)
        _SkyBottom ("Glow from below", Color) = (0.04, 0.006, 0.08, 1)
        _Calm ("Calm: amount, rain, screens, unused", Vector) = (0.55, 1, 1, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "CyBackdrop"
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
            #include "Assets/CyberCheckpoint/Shaders/CyCommon.hlsl"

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

            half3 Sky(float2 p, float X, float t)
            {
                half3 c = lerp((half3)_SkyBottom.rgb, (half3)_SkyMid.rgb, (half)smoothstep(0.0, 0.55, p.y));
                c = lerp(c, (half3)_SkyTop.rgb, (half)smoothstep(0.5, 1.0, p.y));
                // smog banks lit from beneath
                float2 q = float2(X * 1.6 + t * 0.004, p.y * 3.2);
                float n = SrFbm(q) + 0.4 * SrNoise2(q * 0.5 + 3.0);
                half3 smog = lerp(NlHex(40, 14, 70), NlHex(120, 30, 110), (half)smoothstep(0.55, 0.9, n));
                c = lerp(c, smog, (half)smoothstep(0.45, 0.75, n) * (half)(0.35 + 0.4 * smoothstep(0.9, 0.3, p.y)));
                c += NlHex(255, 46, 160) * (half)(0.06 * smoothstep(0.5, 0.0, p.y));
                return c;
            }

            // One layer of towers. w = column width, base / hMin / hMax heights (screen heights), detail = window scale.
            half4 Towers(float2 p, float X, float w, float base, float hMin, float hMax, float seed, half3 body, float detail, float t, float aa, half screens)
            {
                float fi = floor(X / w);
                float cx = frac(X / w);
                float h1 = PixHash2(float2(fi, seed)), h2 = PixHash2(float2(fi, seed + 5.0)), h3 = PixHash2(float2(fi, seed + 9.0));
                if (h1 < 0.12) return half4(0, 0, 0, 0);
                float hw = 0.32 + 0.16 * h2;
                float bx = (cx - 0.5) / hw;
                float top = base + lerp(hMin, hMax, h3 * h3);
                // a setback crown on some
                if (h2 > 0.55 && abs(bx) > 0.6) top -= (hMax - hMin) * 0.12;
                float dx = (1.0 - abs(bx)) * hw * w, dy = top - p.y;
                half cov = SrFill(-min(dx, dy), aa);
                if (cov <= 0.0h)
                {
                    // the antenna above it, with an amber beacon
                    float ax = abs(cx - 0.5) * w;
                    half ant = SrFill(ax - 0.0012, aa) * (half)step(top, p.y) * (half)step(p.y, top + 0.05 * h1) * (half)step(0.5, h2);
                    half bcn = SrFill(length(float2(ax, p.y - top - 0.05 * h1)) - 0.003, aa) * (half)step(0.5, h2) * (half)step(0.5, frac(t * 0.5 + h1));
                    return half4(NlHex(30, 20, 50) * ant + NlHex(255, 180, 60) * 2.0h * bcn, max(ant, bcn));
                }
                half3 c = body * (half)(bx < (h1 - 0.5) * 0.8 ? 1.25 : 0.8);
                float2 wp2 = float2(bx * hw * w, p.y);
                // windows: tiny lit cells
                float2 wc = wp2 * detail * float2(1.0, 1.6);
                float2 wi = floor(wc);
                float wh = PixHash2(wi + seed + fi * 3.1);
                half win = SrFill(SrBox(frac(wc) - 0.5, float2(0.28, 0.26)), aa * detail * 1.4);
                half3 wcol = wh < 0.5 ? NlHex(255, 190, 120) : wh < 0.8 ? NlHex(120, 220, 255) : NlHex(255, 120, 220);
                wcol = lerp(wcol, NlHex(255, 200, 150), 0.5h);                                   // mostly warm, less colour
                c = lerp(c, wcol * (half)(0.25 + 0.3 * PixHash2(wi + 1.7)), win * (half)step(0.8, wh + 0.2 * h2) * 0.8h);
                // a vertical neon sign down one edge
                if (h3 > 0.35)
                {
                    float sx = (h1 > 0.6 ? 1.0 - abs(bx) : abs(bx + 0.55)) * hw * w;
                    half3 nc = CyNeon(h2 * 3.7 + seed);
                    float sTop = top - 0.02 - 0.08 * h1, sBot = sTop - 0.12 - 0.15 * h2;
                    half inS = (half)(step(p.y, sTop) * step(sBot, p.y)) * SrFill(sx - 0.006, aa);
                    float gy = (sTop - p.y) / 0.012;
                    half g = (half)step(0.35, PixHash2(float2(floor(gy), fi + seed))) * (half)step(0.25, frac(gy));
                    c = lerp(c, NlHex(10, 6, 20), inS);
                    c += nc * 1.6h * inS * g;
                    c += nc * 0.25h * SrFill(sx - 0.012, aa * 4.0) * (half)(step(p.y, sTop) * step(sBot, p.y));
                }
                // a giant screen playing on some
                if (h2 > 0.62 && screens > 0.5h)
                {
                    float sw = hw * w * 1.3, sh = sw * 0.62;
                    float sy = top - sh * 0.7 - 0.03 - 0.06 * h3;
                    float2 su = float2((bx * hw * w) / sw + 0.5, (p.y - sy) / sh + 0.5);
                    if (all(su > 0.0) && all(su < 1.0))
                    {
                        float faa = max(fwidth(su.x) + fwidth(su.y), 1e-4);
                        c = CyScreen((int)floor(h1 * 7.99), su, fi + seed, t + fi, faa) * 0.85h;
                    }
                }
                return half4(c, cov);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float level;
                half amt = NlAt(i.uv, level);
                if (amt < 0.001h || abs(level - CyLevel) > 0.5) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float pan = (_NlBackdrop.x + _NlBackdrop.z) * A;
                float lift = _NlBackdrop.w * 0.15;
                float aa = max(fwidth(p.y), 1e-5) * 1.2;

                half3 c = Sky(float2(p.x, p.y + lift * 0.2), p.x + pan * 0.3, t);

                // searchlights sweeping up through the smog
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float bxk = (k - 1) * 0.55 * A + 0.3 * sin(t * 0.07 + k * 2.0) - pan * 0.5;
                    float ang = 0.35 * sin(t * (0.21 + k * 0.05) + k * 1.7);
                    float2 bq = p - float2(bxk, -0.05);
                    float across = bq.x * cos(ang) - bq.y * sin(ang);
                    float along = bq.x * sin(ang) + bq.y * cos(ang);
                    half beam = (half)(exp(-abs(across) / max(0.01 + along * 0.05, 0.005) * 1.2) * smoothstep(0.0, 0.2, along) * smoothstep(1.2, 0.3, along));
                    c += (k == 1 ? NlHex(170, 90, 255) : NlHex(34, 160, 255)) * beam * 0.07h;
                }

                // far towers: dim, violet, packed
                half4 far = Towers(p, p.x + pan * 0.55 + 31.0, 0.07, 0.25, 0.25, 0.65, 3.0, NlHex(22, 14, 46), 260.0, t, aa, (half)_Calm.z);
                far.rgb = lerp(far.rgb, (half3)_SkyMid.rgb * 2.0h, 0.35h);
                c = lerp(c, far.rgb, far.a);

                // flying cars crossing between the layers
                [unroll] for (int l = 0; l < 3; l++)
                {
                    float ly = 0.3 + 0.17 * l + 0.02 * sin(p.x * 3.0 + l);
                    float dir = l == 1 ? -1.0 : 1.0;
                    float lx = (p.x + pan * (0.7 + l * 0.1)) * 9.0 - t * dir * (0.35 + 0.1 * l);
                    float li = floor(lx);
                    float lf = frac(lx);
                    half has = (half)step(0.55, PixHash2(float2(li, l + 4.0)));
                    float dy = p.y - ly - 0.01 * PixHash2(float2(li, l));
                    half dotA = SrFill(length(float2((lf - 0.5) / 9.0, dy)) - 0.0022, aa);
                    half3 lc = dir > 0.0 ? NlHex(255, 250, 230) : NlHex(255, 60, 160);
                    c += lc * dotA * has * 1.6h;
                    // a short light trail behind each car
                    float tx = (lf - 0.5) * dir;
                    c += lc * has * (half)(SrFill(abs(dy) - 0.0009, aa) * step(-0.25, tx) * step(tx, 0.0) * (1.0 + tx * 4.0) * 0.5);
                }

                // near towers: darker bodies, brighter windows, signs and screens
                half4 nr = Towers(p, p.x + pan + 7.0, 0.15, 0.0, 0.25, 0.6, 11.0, NlHex(14, 10, 32), 150.0, t, aa, (half)_Calm.z);
                c = lerp(c, nr.rgb, nr.a);

                // the glow rising from the streets far below
                c += NlHex(255, 46, 160) * (half)(0.08 * smoothstep(0.25, 0.0, p.y));
                c += NlHex(34, 226, 255) * (half)(0.04 * smoothstep(0.15, 0.0, p.y) * (0.5 + 0.5 * sin(p.x * 4.0 + pan)));

                // rain: fine diagonal streaks
                if (_Calm.y > 0.5)
                {
                    float2 rq = float2(p.x + p.y * 0.18, p.y);
                    float2 rc = float2(rq.x * 160.0, rq.y * 9.0 + t * 2.4);
                    float2 ri = floor(rc);
                    float rh = PixHash2(ri);
                    float rf = frac(rc.y + rh * 7.0);
                    // 12-04: sparser and fainter (the user found the rain distracting) - a hint of weather far behind, no more
                    half streak = (half)(step(abs(frac(rc.x) - 0.5), 0.07) * step(rf, 0.18) * step(0.8, rh));
                    c += NlHex(180, 190, 255) * streak * 0.05h;
                }

                c = CyCalm(c, i.uv, (half)_Calm.x);
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
