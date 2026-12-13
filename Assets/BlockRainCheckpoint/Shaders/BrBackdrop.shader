// "Block Rain" (design 22, right after The Mooooo in 3.15 / 3.16): the painting behind everything - a twilight world built
// of falling blocks.
//   sky       deep indigo to violet to a warm peach horizon, a few stars; tiny pieces falling slowly far away
//   game      a GIANT falling-block game played far away on the horizon: a tall glowing well whose cells come from the board
//             texture BlockRainController's bot plays (pieces turn, slide, drop, lock; full rows flash and clear)
//   far       stepped block mountains, pale with the distance
//   hills     THREE rows of block hills, far to near (each lower, bigger, faster), every row filling the screen below its crest
//             (Brick Meadow's way: no ground plane far below): block towers stand on the crests and pieces drift down onto
//             them, land, sit a while and clear
// Everything slides as the camera turns and travels (_NlBackdrop), each layer at its own rate; motion is slow. A calm veil
// round the runner keeps the track the clearest thing on screen.
Shader "BlockRainCheckpoint/Backdrop"
{
    Properties
    {
        _Calm ("Calm: veil on the hill rows, extra round the runner, sky veil, unused", Vector) = (0.3, 0.16, 0.0, 0)
        _Life ("Life: falling pieces, stars, unused, unused", Vector) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "BrBackdrop"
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
            #include "Assets/BlockRainCheckpoint/Shaders/BrCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _Calm, _Life;
            CBUFFER_END
            float4 _BrBoardInfo;   // x columns, y rows, z panorama period (screen-height units), w board height (share of the screen)
            TEXTURE2D(_BrBoard); SAMPLER(sampler_BrBoard);   // the far game: rgb cell colour (linear), a 0 empty, 1 locked, 0.6 falling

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

            float H1(float x) { return PixHash2(float2(x, x * 0.618 + 3.1)); }

            // The 7 piece shapes as 4 cells in a 4 x 2 box (x 0..3, y 0..1), for the little pieces painted in the sky / hills.
            bool PieceCell(int type, int2 c)
            {
                if (c.x < 0 || c.y < 0 || c.x > 3 || c.y > 1) return false;
                int b = c.y * 4 + c.x;   // bit in the 8-cell box
                int mask = type == 0 ? 15 : (type == 1 ? 102 : (type == 2 ? 39 : (type == 3 ? 54 : (type == 4 ? 99 : (type == 5 ? 23 : 71)))));
                return ((mask >> b) & 1) != 0;
            }

            // A small piece seen flat: q relative to its box's lower-left corner in cell units. rgb + coverage.
            half4 SmallPiece(float2 q, int type, half3 col, float aa)
            {
                int2 c = int2(floor(q));
                if (!PieceCell(type, c)) return 0;
                half3 o = BrTile(col, frac(q), aa, 1.0h);
                return half4(o, 1);
            }

            // ------------------------------------------------------------ the giant game far away (one well)
            // q = relative to the well's bottom centre, in screen units; hgt = its height. rgb + coverage.
            half4 FarGame(float2 q, float hgt, float aa)
            {
                float cols = max(_BrBoardInfo.x, 1.0), rows = max(_BrBoardInfo.y, 1.0);
                float cell = hgt / rows;
                float hw = cols * cell * 0.5;
                float frame = cell * 0.45;
                float dOut = SrBox(q - float2(0.0, hgt * 0.5), float2(hw + frame, hgt * 0.5 + frame));
                if (dOut > aa * 2.0) return 0;
                half cov = SrFill(dOut, aa);
                // the frame: a glowing violet rim, its inner edge lit
                half3 c = lerp(NlHex(70, 46, 150), NlHex(150, 110, 255), (half)saturate(q.y / hgt));
                float dIn = SrBox(q - float2(0.0, hgt * 0.5), float2(hw, hgt * 0.5));
                if (dIn < 0.0)
                {
                    // the well: deep indigo glass, a faint cell grid
                    float2 g = float2((q.x + hw) / cell, q.y / cell);
                    float2 gi = floor(g), gf = frac(g);
                    float ga = aa / cell;
                    c = lerp(NlHex(22, 18, 60), NlHex(40, 30, 92), (half)(gf.y * 0.3));
                    c = lerp(c, NlHex(70, 56, 140), SrLine(min(min(gf.x, 1.0 - gf.x), min(gf.y, 1.0 - gf.y)), 0.02, ga) * 0.5h);
                    float2 uv = (gi + 0.5) / float2(cols, rows);
                    half4 cellC = SAMPLE_TEXTURE2D_LOD(_BrBoard, sampler_BrBoard, uv, 0);
                    if (cellC.a > 0.05h)
                    {
                        half3 bc = BrTile(cellC.rgb, gf, ga, 1.0h);
                        if (cellC.a < 0.9h) bc += cellC.rgb * 0.35h;   // the falling piece glows
                        c = bc;
                    }
                }
                else c = lerp(c, NlHex(220, 200, 255), SrLine(dIn, frame * 0.18, aa) * 0.8h);
                return half4(c, cov);
            }

            // ------------------------------------------------------------ block hills with towers and falling pieces
            // X = the layer's panorama coordinate, yr = height above its base line. Returns rgb + coverage.
            half4 Hills(float X, float yr, float seed, float scale, float amp, float aa, half3 topC, half3 bodyC, float t, bool rain)
            {
                float bw = 0.024 * max(scale / 0.9, 1.0);          // square blocks, bigger on the nearer rows
                float col = floor(X / bw);
                float xq = (col + 0.5) * bw;
                float n = SrFbm(float2(xq * 7.0 + seed, seed * 1.7));
                float h = floor((0.02 + 0.16 * n * n * amp) * scale / bw) * bw;
                half4 o = 0;
                float ta = aa / bw;
                if (yr < h)
                {
                    float row = floor(yr / bw);
                    float fromTop = floor((h - yr) / bw);
                    float hv = H1(col * 1.31 + row * 7.7 + seed);
                    half3 c = fromTop < 0.5 ? topC : (fromTop < 1.5 ? lerp(topC, bodyC, 0.5h) : bodyC);
                    if (fromTop > 1.5 && hv < 0.12) c = BrJewel(floor(H1(col * 3.1 + row + seed) * 8.0)) * 0.8h;
                    c *= (half)(0.9 + 0.14 * hv);
                    c = BrTile(c, float2(frac(X / bw), frac(yr / bw)), ta, 0.5h);
                    o = half4(c, 1);
                }
                // the crest dressing, one cell at a time: a tower of blocks, and a piece drifting down onto it
                float cw = bw * 4.0;
                float ci = floor(X / cw);
                float hc = H1(ci * 2.3 + seed * 0.7);
                if (hc < 0.55)
                {
                    float tc = (ci + 0.5) * cw;                        // the tower's column centre
                    float tcol = floor(tc / bw);
                    float nt = SrFbm(float2((tcol + 0.5) * bw * 7.0 + seed, seed * 1.7));
                    float ht = floor((0.02 + 0.16 * nt * nt * amp) * scale / bw) * bw;   // the crest under it
                    float blocks = 1.0 + floor(H1(ci + seed * 3.0) * 3.0);
                    float lx = X - (tcol * bw);                         // from the tower column's left edge
                    float ly = yr - ht;
                    if (lx >= 0.0 && lx < bw && ly >= 0.0 && ly < blocks * bw)
                    {
                        float k = floor(ly / bw);
                        half3 tcC = BrJewel(floor(H1(ci * 5.0 + k * 3.0 + seed) * 8.0));
                        o = half4(BrTile(tcC, float2(lx / bw, frac(ly / bw)), ta, 1.0h), 1);
                    }
                    if (rain && o.a < 0.5h)
                    {
                        // a piece falls slowly onto the tower, sits a while, clears; its own pace per cell
                        float cyc = 9.0 + 5.0 * H1(ci * 7.0 + seed);
                        float ph = frac(t / cyc + H1(ci * 11.0 + seed));
                        int type = (int)floor(H1(ci * 13.0 + seed) * 7.0);
                        float fall = saturate(ph / 0.6);
                        float land = ht + blocks * bw;
                        float y0 = land + bw * (5.0 * (1.0 - fall * fall));
                        if (ph > 0.6) y0 = land;
                        half vis = ph < 0.94 ? (half)saturate(ph / 0.1) : (half)(1.0 - (ph - 0.94) / 0.06);
                        float2 q = float2((X - (tcol - 2.0) * bw) / bw, (yr - y0) / bw);
                        half4 sp = SmallPiece(q, type, BrJewel(floor(H1(ci * 17.0 + seed) * 8.0)), ta);
                        if (sp.a > 0.0h)
                        {
                            half flash = ph > 0.6 && ph < 0.66 ? 0.5h : 0.0h;
                            o = half4(sp.rgb + flash, sp.a * vis);
                        }
                    }
                }
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float level;
                half amt = NlAt(i.uv, level);
                if (amt < 0.001h || abs(level - kBrLevel) > 0.5) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float pan = (_NlBackdrop.x + _NlBackdrop.z) * A;
                float lift = clamp(_NlBackdrop.w * 0.1, -0.08, 0.08);
                float aa = max(fwidth(p.y), 1e-5) * 1.2;
                float hy = 0.44 - lift * 0.3;
                // ---------------------------------------------------------- three rows of block hills, NEAR to far
                half3 front = 0;
                half fa = 0.0h;
                half veil = (half)_Calm.x * 0.35h;
                [loop] for (int r = 0; r < 3; r++)
                {
                    float base = r == 0 ? hy - 0.27 : (r == 1 ? hy - 0.12 : hy - 0.012);
                    float reach = r == 0 ? 0.36 : (r == 1 ? 0.55 : 1.0);
                    if (fa >= 0.999h) break;
                    if (p.y > base + reach) continue;
                    float par = r == 0 ? 1.0 : (r == 1 ? 0.8 : 0.62);
                    float off = r == 0 ? 8.1 : (r == 1 ? 3.7 : 0.0);
                    float seed = r == 0 ? 37.0 : (r == 1 ? 23.0 : 11.0);
                    float scale = r == 0 ? 2.0 : (r == 1 ? 1.4 : 0.9);
                    float amp = r == 0 ? 0.6 : (r == 1 ? 0.8 : 1.0);
                    half3 tc = r == 0 ? NlHex(64, 200, 170) : (r == 1 ? NlHex(118, 150, 236) : NlHex(196, 150, 230));
                    half3 bc = r == 0 ? NlHex(54, 66, 150) : (r == 1 ? NlHex(92, 80, 176) : NlHex(150, 116, 204));
                    half3 hzc = r == 0 ? BrHaze() : (r == 1 ? lerp(BrSkyLow(), BrHaze(), 0.5h) : BrSkyLow());
                    half hz = r == 0 ? veil : (r == 1 ? veil + 0.08h : 0.22h);
                    half4 hr = Hills(p.x + pan * par + off, p.y - base, seed, scale, amp, aa, tc, bc, t * _Life.x, r > 0);
                    hr.rgb = lerp(hr.rgb, hzc, hz);
                    front += (1.0h - fa) * hr.a * hr.rgb;
                    fa += (1.0h - fa) * hr.a;
                }

                half3 c = BrSkyLow();
                if (fa < 0.999h && p.y >= hy - 0.02)
                {
                    // ---------------------------------------------------------- sky
                    float s = saturate((p.y - hy) / (1.0 - hy));
                    c = lerp(BrSkyLow(), BrSkyMid(), (half)smoothstep(0.0, 0.45, s));
                    c = lerp(c, BrSkyTop(), (half)smoothstep(0.4, 1.0, s));
                    // stars, high up, twinkling
                    if (s > 0.45)
                    {
                        float2 g = float2(p.x + pan * 0.05, p.y) / 0.035;
                        float2 gc = floor(g);
                        float hs = NlHash(gc + 91.0);
                        if (hs < 0.16)
                        {
                            float2 sp = (gc + 0.25 + 0.5 * float2(NlHash(gc + 3.0), NlHash(gc + 5.0))) * 0.035;
                            float d = length(float2(p.x + pan * 0.05, p.y) - sp);
                            half tw = (half)(0.6 + 0.4 * sin(t * (1.0 + hs * 6.0) * _Life.y + hs * 40.0));
                            c += NlHex(255, 240, 255) * SrFill(d - 0.0018, aa) * tw * (half)smoothstep(0.45, 0.8, s);
                        }
                    }
                    // tiny pieces falling far away: one per cell, drifting down slowly, turning colour by cell
                    if (s > 0.06)
                    {
                        float dr = t * 0.01 * _Life.x;
                        float2 g = float2(p.x + pan * 0.1, p.y + dr) / 0.13;
                        float2 gc = floor(g);
                        float hb = NlHash(gc + 31.0);
                        if (hb < 0.4)
                        {
                            float2 ctr = (gc + 0.2 + 0.5 * float2(NlHash(gc + 1.0), NlHash(gc + 2.0))) * 0.13;
                            float sz = 0.0045 + 0.004 * NlHash(gc + 3.0);
                            float2 q = (float2(p.x + pan * 0.1, p.y + dr) - ctr) / sz + float2(2.0, 1.0);
                            half4 fp = SmallPiece(q, (int)floor(NlHash(gc + 4.0) * 7.0), BrJewel(floor(NlHash(gc + 6.0) * 8.0)), aa / sz);
                            fp.rgb = lerp(fp.rgb, BrSkyMid(), 0.35h);
                            c = lerp(c, fp.rgb, fp.a);
                        }
                    }
                    // stepped block mountains, pale with the distance
                    {
                        float X = p.x + pan * 0.3;
                        const float bw = 0.026;
                        float xq = (floor(X / bw) + 0.5) * bw;
                        float n = SrFbm(float2(xq * 1.6, 3.0));
                        float h = floor((0.025 + 0.15 * n * n) / bw) * bw;
                        float yr = p.y - hy;
                        if (yr < h)
                        {
                            half3 mc = lerp(NlHex(150, 120, 210), NlHex(206, 170, 236), (half)saturate(yr / 0.15));
                            mc = BrTile(mc, float2(frac(X / bw), frac(yr / bw)), aa / bw, 0.3h);
                            mc = lerp(mc, BrSkyLow(), 0.38h);
                            c = mc;
                        }
                    }
                    // the giant game far away, along the panorama (one well per stretch)
                    {
                        float P = max(_BrBoardInfo.z, 0.5);
                        float X = p.x + pan * 0.35;
                        float li = floor(X / P);
                        float lx = X - (li + 0.5) * P;
                        float hgt = max(_BrBoardInfo.w, 0.1);
                        half4 g = FarGame(float2(lx, p.y - (hy + 0.03)), hgt, aa);
                        g.rgb = lerp(g.rgb, BrSkyMid(), 0.22h);
                        g.rgb += NlHex(255, 255, 255) * (half)_BrWorld.y * 0.18h * g.a;   // a row clearing lights it up
                        c = lerp(c, g.rgb, g.a);
                    }
                    c = lerp(c, BrSkyLow(), (half)_Calm.z);
                }
                c = front + (1.0h - fa) * c;
                // the valley haze over the hills' feet: the bottom of the screen goes soft pink
                half vh = (half)saturate((0.24 - p.y) / 0.24);
                c = lerp(c, BrHaze(), vh * 0.8h);

                // the calm round the runner: a pale veil and less colour, so the track and runner read first
                float2 dd = (i.uv - _NlEye.xy) * float2(A, 1.0);
                half near = (half)(1.0 - smoothstep(0.06, 0.32, length(dd)));
                half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                c = lerp(c, lerp(l.xxx, BrHaze(), 0.5h), near * (half)_Calm.y);
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
