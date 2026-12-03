// "New Friend" (3.12, design 16): the whole world is this one painting behind the track - few pieces, big friendly shapes.
//   sky       teal-green mist, a soft moon glow, warm amber light rising from the street
//   far       misty rooftops, a few dim windows
//   GIANTS    huge soft blob creatures (our own design) standing at the end of the street, one per stretch of the panorama:
//             they breathe slowly, blink, smile, and their big googly eyes FOLLOW THE RUNNER (_NlEye)
//   peekers   medium giants that rise slowly from behind the rooftops, look at the runner for a while and sink back
//   near      dark warm houses framing the street, lit windows; paper lanterns hanging across on strings, swaying, glowing
//   street    warm pavement lit by the giant's glow, little blob critters watching and hopping, grass tufts
//   motes     warm dust floating up
// Everything slides as the camera turns and travels (_NlBackdrop), each layer at its own rate; the motion is all slow.
// A calm grade round the runner keeps the track the clearest thing on screen.
Shader "NewFriendCheckpoint/Backdrop"
{
    Properties
    {
        _SkyTop ("Sky top", Color) = (0.06, 0.2, 0.17, 1)
        _SkyMid ("Sky mist", Color) = (0.13, 0.27, 0.22, 1)
        _Street ("Street light", Color) = (0.55, 0.3, 0.12, 1)
        _Calm ("Calm: veil, extra near the runner, desaturate, unused", Vector) = (0.04, 0.16, 0.08, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "NfBackdrop"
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
            #include "Assets/NewFriendCheckpoint/Shaders/NfCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _SkyTop, _SkyMid, _Street;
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

            half4 Put(half4 under, half3 c, half a) { return half4(lerp(under.rgb, c, a), max(under.a, a)); }

            // A friendly blob creature. q = point relative to its feet (screen units), H = its height, toRunner = from its
            // feet to the runner (screen units). Breathes, blinks, smiles; its pupils follow the runner. seed varies it.
            half4 Blob(float2 q, float H, half3 col, float2 toRunner, float t, float seed, float aa)
            {
                float2 u = q / H;
                if (abs(u.x) > 0.62 || u.y < -0.1 || u.y > 1.15) return 0;
                float breathe = 1.0 + 0.025 * sin(t * 0.7 + seed * 5.0);
                u.y /= breathe;
                u.x *= 1.0 + 0.012 * sin(t * 0.7 + seed * 5.0 + 1.5);
                float ua = aa / H;
                // the body: a soft pear, a head that melts into it, two stubby ears, little feet
                float body = SrEllipse(u - float2(0.0, 0.4), float2(0.37, 0.41));
                float head = SrEllipse(u - float2(0.0, 0.72), float2(0.29, 0.25));
                float d = NfSmin(body, head, 0.1);
                float earL = SrEllipse(SrRot(u - float2(-0.19, 0.93), 0.45), float2(0.055, 0.11));
                float earR = SrEllipse(SrRot(u - float2(0.19, 0.93), -0.45), float2(0.055, 0.11));
                d = NfSmin(d, min(earL, earR), 0.05);
                float feet = min(SrEllipse(u - float2(-0.15, 0.03), float2(0.11, 0.055)), SrEllipse(u - float2(0.15, 0.03), float2(0.11, 0.055)));
                d = min(d, feet);
                if (d > 0.03) return 0;
                half3 ink = NlHex(36, 22, 30);
                // flat cartoon shading: lit from the warm street at the front-left, a soft shade on the right
                half shade = (half)smoothstep(-0.05, 0.25, u.x * 0.9 - (u.y - 0.5) * 0.25);
                half3 c = lerp(col, col * half3(0.62h, 0.55h, 0.72h), shade * 0.85h);
                half rim = (half)(smoothstep(-0.06, -0.01, d) * smoothstep(0.1, -0.2, u.x) * smoothstep(0.75, 0.2, u.y));
                c = lerp(c, col * 1.25h + NlHex(60, 40, 10), rim * 0.7h);
                c = lerp(c, lerp(col, half3(1, 0.95h, 0.85h), 0.45h), SrFill(SrEllipse(u - float2(0.0, 0.33), float2(0.2, 0.2)), ua) * 0.6h);   // the tummy
                // freckles
                float2 fc = u * 13.0;
                float2 fi = floor(fc);
                float fh = PixHash2(fi + seed * 3.0);
                half fr = SrFill(length(frac(fc) - 0.5 - (float2(PixHash2(fi + 1.3), PixHash2(fi + 4.7)) - 0.5) * 0.4) - 0.12, ua * 13.0) * (fh > 0.82 ? 1.0h : 0.0h) * (half)step(0.55, u.y + 0.2) ;
                c = lerp(c, col * 1.3h + 0.05h, fr * 0.8h);
                // the eyes: big, white, the pupils on the runner
                float2 g = toRunner - float2(0.0, H * 0.74);
                g = g / max(length(g), 0.08) * saturate(length(g) / 0.05);
                float blink = smoothstep(0.965, 1.0, sin(t * 0.45 + seed * 7.0));
                [unroll] for (int k = -1; k <= 1; k += 2)
                {
                    float2 e = float2(0.105 * k, 0.75);
                    float er = 0.088;
                    float2 eq = u - e;
                    float eye = length(eq) - er;
                    c = lerp(c, ink, SrFill(eye - 0.012, ua));
                    half open = (half)step(eq.y, er * (1.0 - 2.0 * blink));
                    c = lerp(c, NlHex(255, 250, 236), SrFill(eye, ua) * open);
                    float2 pc = g * 0.042;
                    c = lerp(c, ink, SrFill(length(eq - pc) - 0.034, ua) * open);
                    c = lerp(c, half3(1, 1, 1), SrFill(length(eq - pc - float2(-0.012, 0.013)) - 0.011, ua) * open);
                    c = lerp(c, lerp(col, ink, 0.3h), SrFill(eye, ua) * (1.0h - open));      // the lid
                }
                // a little smile (now and then an "o")
                float ooh = smoothstep(0.9, 1.0, sin(t * 0.23 + seed * 3.0));
                float2 mq = u - float2(0.0, 0.62);
                float smile = abs(length(mq - float2(0.0, 0.045)) - 0.05) - 0.008;
                smile = max(smile, mq.y - 0.03);
                float o = SrEllipse(mq, float2(0.026, 0.03));
                c = lerp(c, ink, SrFill(lerp(smile, o, ooh), ua));
                // cheeks
                c = lerp(c, lerp(c, NlHex(255, 120, 120), 0.5h), SrFill(min(length(u - float2(-0.2, 0.66)), length(u - float2(0.2, 0.66))) - 0.04, ua) * 0.6h);
                // the outline
                c = lerp(c, ink, 1.0h - SrFill(d + 0.014, ua));
                return half4(c, SrFill(d, ua));
            }

            // A paper lantern on a string from the top of the screen: a warm glowing body with ribs, a dark cap, a glow halo.
            half4 Lantern(float2 q, float r, float hang, float t, float seed, float aa, out half glow)
            {
                float sw = sin(t * 0.6 + seed * 6.0) * 0.05;
                float2 l = SrRot(q, sw);
                float cord = abs(l.x) - 0.0012;
                cord = max(cord, -l.y - r);
                cord = max(cord, l.y - hang);
                float body = SrEllipse(l, float2(r * 0.82, r));
                glow = (half)(exp(-max(length(l / float2(0.85, 1.0)) - r, 0.0) / (r * 1.6)) * 0.45);
                half4 o = 0;
                o = Put(o, NlHex(40, 28, 26), SrFill(cord, aa));
                if (body < 0.02)
                {
                    half3 c = lerp(NlHex(255, 236, 160), NlHex(255, 140, 50), (half)saturate(length(l / float2(r * 0.82, r))));
                    float rib = abs(frac((l.y / r) * 2.5 + 0.5) - 0.5);
                    c = lerp(c, c * 0.75h, SrLine(rib, 0.05, aa / r * 2.5) * 0.6h);
                    float cap = max(abs(l.x) - r * 0.35, abs(abs(l.y) - r * 0.98) - r * 0.08);
                    c = lerp(c, NlHex(60, 36, 30), SrFill(cap, aa));
                    o = Put(o, c, SrFill(min(body, cap), aa));
                }
                return o;
            }

            // A row of houses (silhouettes with warm windows). base = street level, w = column width.
            half4 Houses(float2 p, float X, float w, float base, float hMin, float hMax, float seed, half3 wall, half3 win, float gapAt, float gapW, float aa)
            {
                float ci = floor(X / w);
                float cx = (ci + 0.5) * w;
                // the street opening where a giant stands
                float inGap = (0.5 - abs(frac((cx - gapAt) / 0.78) - 0.5)) * 0.78;   // distance to the nearest opening (one per giant, W = 0.6)
                if (inGap < gapW) return 0;
                float h1 = PixHash2(float2(ci, seed)), h2 = PixHash2(float2(ci, seed + 3.0));
                float top = base + lerp(hMin, hMax, h1);
                float bx = (X - ci * w) / w;
                // a gable or a flat roof with a chimney
                float roof = h2 > 0.5 ? top + (0.5 - abs(bx - 0.5)) * w * 0.6 : top + (abs(bx - 0.72) < 0.06 ? w * 0.25 : 0.0);
                if (p.y > roof) return 0;
                half3 c = lerp(wall, wall * half3(1.15h, 0.9h, 0.8h), (half)PixHash2(float2(ci, seed + 9.0))) * (half)(0.85 + 0.3 * PixHash2(float2(ci, seed + 7.0)));
                float2 wc = float2(X / (w * 0.25), p.y / (w * 0.32));
                float2 wf = frac(wc) - 0.5;
                float wh = PixHash2(floor(wc) + seed);
                half lit = (half)step(0.74, wh) * (half)step(p.y, top - w * 0.15) * (half)step(base + w * 0.2, p.y);
                half wd = SrFill(SrBox(wf, float2(0.22, 0.28)), aa / (w * 0.25)) * lit;
                c = lerp(c, win * (half)(0.7 + 0.5 * wh), wd);
                c = lerp(c, wall * 0.6h, SrLine(bx - 0.0, 0.015, aa / w));
                return half4(c, 1);
            }

            half Motes(float2 p, float t, float scale, float aa)
            {
                float2 g = (p + float2(sin(t * 0.1 + p.y * 4.0) * 0.012, -t * 0.008)) * scale;
                float2 gi = floor(g);
                float h = PixHash2(gi + 11.0);
                float2 gq = (frac(g) - 0.5 - (float2(PixHash2(gi + 1.9), PixHash2(gi + 6.3)) - 0.5) * 0.6) / scale;
                return SrFill(length(gq) - 0.0013 * (0.5 + h), aa) * (h > 0.95 ? 1.0h : 0.0h) * (half)(0.5 + 0.5 * sin(t * 1.3 + h * 40.0));
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float level;
                half amt = NlAt(i.uv, level);
                if (amt < 0.001h || abs(level - NfLevel) > 0.5) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float pan = (_NlBackdrop.x + _NlBackdrop.z) * A;
                float lift = _NlBackdrop.w * 0.1;
                float aa = max(fwidth(p.y), 1e-5) * 1.2;
                float2 pr = float2((_NlEye.x - 0.5) * A, _NlEye.y);      // the runner, same units
                const float W = 0.78;                                     // one giant per W of panorama

                // sky: teal-green mist, a soft moon, amber light rising from the street
                half3 c = lerp((half3)_SkyMid.rgb, (half3)_SkyTop.rgb, (half)smoothstep(0.35, 1.0, p.y));
                c += NlHex(150, 220, 190) * (half)(pow(saturate(1.0 - length((p - float2(-0.08, 0.95)) * float2(1.0, 1.3)) * 2.2), 2.0) * 0.5);
                c = lerp(c, (half3)_Street.rgb, (half)smoothstep(0.55, 0.0, p.y) * 0.75h);
                float mist = SrNoise2(float2(p.x * 6.0 + pan * 0.15 + t * 0.01, p.y * 4.0)) * 0.5 + SrNoise2(float2(p.x * 14.0 - t * 0.015, p.y * 9.0)) * 0.5;
                c = lerp(c, NlHex(110, 160, 140), (half)smoothstep(0.55, 0.8, mist) * 0.12h);

                // far rooftops in the mist
                {
                    float X = p.x + pan * 0.2 + 3.0;
                    half4 f = Houses(p, X, 0.07, 0.12, 0.2, 0.42, 2.0, NlHex(60, 96, 88), NlHex(240, 200, 120), 9.0, 0.0, aa);
                    c = lerp(c, lerp(f.rgb, (half3)_SkyMid.rgb, 0.6h), f.a);
                }
                // far lanterns
                half glowAcc = 0;
                {
                    float X = p.x + pan * 0.4 + 1.0;
                    float w = 0.09;
                    float ci = floor(X / w);
                    float h = PixHash2(float2(ci, 31.0));
                    if (h > 0.35)
                    {
                        float hang = 0.12 + 0.3 * PixHash2(float2(ci, 32.0));
                        float2 q = float2(X - (ci + 0.5) * w, p.y - (1.0 - hang));
                        half gl;
                        half4 ln = Lantern(q, 0.016, hang, t, h * 10.0, aa, gl);
                        glowAcc += gl * 0.5h;
                        c = lerp(c, lerp(ln.rgb, (half3)_SkyMid.rgb, 0.35h), ln.a);
                    }
                }

                // THE GIANT at the end of the street, looking at you
                {
                    float off = 7.0;
                    float X = p.x + pan * 0.5 + off;
                    float gi = floor(X / W);
                    float gh = PixHash2(float2(gi, 5.0));
                    float H = 0.5 + 0.12 * gh;
                    float gx = (gi + 0.5) * W + (gh - 0.5) * 0.1;
                    float2 foot = float2(gx - pan * 0.5 - off, 0.06 - lift);
                    half3 col = NfBlobCol(gh * 1.7 + 0.02);
                    // its warm glow on the mist round it
                    float2 gq = p - foot - float2(0.0, H * 0.45);
                    c += col * (half)(exp(-length(gq / float2(0.8, 1.0)) / 0.16) * 0.22);
                    half4 b = Blob(p - foot, H, col, pr - foot, t, gi, aa);
                    c = lerp(c, lerp(b.rgb, (half3)_SkyMid.rgb, 0.22h), b.a);   // a touch of mist: big, but behind everything
                }

                // peekers: medium giants rising slowly from behind a near house (on its own roof line), looking, sinking back
                half4 peek = 0;
                {
                    float X = p.x + pan * 0.62 + 2.3;
                    const float w = 0.15;
                    float ci = floor(X / w);
                    float cx = (ci + 0.5) * w;
                    float gapAt = pan * 0.12 - 4.7 + 0.39;
                    float inGap = (0.5 - abs(frac((cx - gapAt) / 0.78) - 0.5)) * 0.78;
                    float h = PixHash2(float2(ci, 41.0));
                    if (h > 0.62 && inGap > 0.17)
                    {
                        float cyc = frac(t / 26.0 + h * 3.7);
                        float rise = smoothstep(0.0, 0.18, cyc) * (1.0 - smoothstep(0.62, 0.8, cyc));
                        float H = 0.12 + 0.06 * PixHash2(float2(ci, 42.0));
                        float roofY = 0.02 - lift + lerp(0.14, 0.32, PixHash2(float2(ci, 11.0)));
                        float2 foot = float2(cx - pan * 0.62 - 2.3, roofY - H * (1.05 - rise * 0.62));
                        half4 b = Blob(p - foot, H, NfBlobCol(h * 2.3 + 0.4), pr - foot, t, ci + 50.0, aa);
                        peek = Put(peek, b.rgb, b.a);
                    }
                }
                c = lerp(c, peek.rgb, peek.a);

                // near houses framing the street
                {
                    float X = p.x + pan * 0.62 + 2.3;
                    half4 n = Houses(p, X, 0.15, 0.02 - lift, 0.14, 0.32, 11.0, NlHex(84, 58, 66), NlHex(255, 196, 110), pan * 0.12 - 4.7 + 0.39, 0.17, aa);
                    c = lerp(c, n.rgb, n.a);
                }

                // the street: warm pavement in the giants' light
                {
                    float sy = 0.075 - lift;
                    half3 pave = lerp(NlHex(150, 100, 64), NlHex(96, 64, 50), (half)saturate((sy - p.y) * 10.0));
                    pave += (half3)_Street.rgb * (half)(exp(-abs(p.x) * 3.0) * 0.35);
                    c = lerp(c, pave, SrFill(p.y - sy, aa));
                    // grass tufts along the kerb
                    float gx = (p.x + pan * 0.9) * 140.0;
                    float blade = abs(frac(gx) - 0.5) * 2.0;
                    float bh = 0.012 + 0.012 * SrNoise2(float2(gx * 0.12, 3.0)) + 0.006 * sin(t * 1.1 + gx * 0.3);
                    half tuft = (half)step(p.y, sy + bh * (1.0 - blade)) * (half)step(sy - 0.01, p.y) * (half)step(0.45, SrNoise2(float2(gx * 0.05, 7.0)));
                    c = lerp(c, NfGrass((half)saturate((p.y - sy) / max(bh, 1e-3))), tuft);
                }

                // little critters on the street, watching
                {
                    float off = 5.1;
                    float X = p.x + pan * 0.85 + off;
                    float w = 0.12;
                    float ci = floor(X / w);
                    float h = PixHash2(float2(ci, 61.0));
                    if (h > 0.42)
                    {
                        float H = 0.045 + 0.045 * PixHash2(float2(ci, 62.0));
                        float hop = abs(sin(t * (1.2 + h) + h * 20.0)) * 0.012 * step(0.6, PixHash2(float2(ci, 63.0)));
                        float2 foot = float2((ci + 0.5) * w - pan * 0.85 - off + (h - 0.5) * 0.05, 0.05 - lift + hop);
                        half4 b = Blob(p - foot, H, NfBlobCol(h * 3.1 + 0.15), pr - foot, t, ci + 90.0, aa);
                        c = lerp(c, b.rgb, b.a);
                    }
                }

                // near lanterns hanging across, glowing
                {
                    float X = p.x + pan * 0.95 + 4.0;
                    float w = 0.14;
                    float ci = floor(X / w);
                    float h = PixHash2(float2(ci, 71.0));
                    if (h > 0.4)
                    {
                        float hang = 0.06 + 0.22 * PixHash2(float2(ci, 72.0));
                        float2 q = float2(X - (ci + 0.5) * w, p.y - (1.0 - hang));
                        half gl;
                        half4 ln = Lantern(q, 0.026, hang, t, h * 10.0, aa, gl);
                        glowAcc += gl;
                        c = lerp(c, ln.rgb, ln.a);
                    }
                }
                c += NlHex(255, 170, 80) * glowAcc * 0.35h;

                // warm motes floating up
                c = lerp(c, NlHex(255, 214, 140), max(Motes(p, t, 60.0, aa), Motes(p + 2.7, t * 0.8, 34.0, aa)) * 0.55h);

                // calm round the runner
                float2 dd = (i.uv - _NlEye.xy) * float2(A, 1.0);
                half nearR = (half)(1.0 - smoothstep(0.08, 0.34, length(dd)));
                half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                c = lerp(c, l.xxx, (half)_Calm.z * (0.5h + 0.5h * nearR));
                c = lerp(c, (half3)_SkyMid.rgb * 0.9h, saturate((half)_Calm.x + (half)_Calm.y * nearR));
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
