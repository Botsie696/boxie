// Level 16 "Neo Edo" (MainScene prop camera 3.12, design 8). It plays TWO acts now, Tengu then Oni (FinaleController.Acts);
// the user cut the Idol (act 0) and the Clown (act 3) - their code below is kept, benched, nothing picks them.
// Round the two acts: Scenery (three mountain ridges with mist at their feet, a pagoda / a torii, a mist band, far
// crows / cranes) and Foreground (a mist band over the feet, near birds, swaying paper lanterns), each at its own parallax.
// Originally: the posters behind everything, as a layered paper
// theatre (FinaleDepthBuilder splits each poster into its character and a clean background plate):
//   far    the plate - the poster's own background, slides slowest with the camera heading
//   mid    a big sun and drifting ink clouds (and the Tengu's sky kanji), slide a little faster
//   front  the character, slides fully, casts a soft shadow on the plate, its picture edges feathered away
//   near   a few large, soft petals / embers drifting past (most of the drift is small and far)
// Smaller than the old full-screen posters, a little calmer, and the character steps back round the runner.
// The characters are brought to life on top - a screen-filling quad at the far plane after the opaque scene (it only shows
// where nothing else was drawn), on the finale's side of the look wipe only (NeonBackdrop skips design 8).
//   act 0 IDOL   both eyes follow the runner, the two V-sign hands sway, the long hair streams in the wind, the
//                headphone rings pulse, the MIKU letters glitch now and then; sakura petals fall
//   act 1 TENGU  the mask's eye follows the runner, the katana rocks on the shoulder, the cross earring swings, the
//                beard tuft and the hair bun sway; embers rise; the empty sky above carries 天狗 in poster red
//   act 2 ONI    the helmet's eyes and the crest beast's four eyes follow the runner, both swords rock, the ribbons and
//                hair sway, the demon's red eyes and the kanji panels smoulder; petals fall
// The eyes and limbs move by warping the painting itself (pupil-in-eyeball warps, weighted rotations), so nothing is
// redrawn and the art stays exactly the reference. Acts change through a sumi-e ink-brush wipe (_FnTear).
// Driven by FinaleController (_FnAct / _FnTear / _FnPan / _FnGaze) and NeonLevelsController (_NlLook, _NlBackdrop).
Shader "FinaleCheckpoint/Backdrop"
{
    Properties
    {
        _TexIdol ("Act 0 Idol", 2D) = "black" {}
        _TexTengu ("Act 1 Tengu", 2D) = "black" {}
        _TexOni ("Act 2 Oni", 2D) = "black" {}
        _PlateIdol ("Act 0 background plate", 2D) = "black" {}
        _PlateTengu ("Act 1 background plate", 2D) = "black" {}
        _PlateOni ("Act 2 background plate", 2D) = "black" {}
        _TexClown ("Act 3 Clown (full bleed)", 2D) = "black" {}
        _Depth ("Depth: character slide (screen widths), plate rate, sun rate, shadow", Vector) = (0.2, 0.3, 0.55, 0.32)
        _Place0 ("Idol placement (height share, focus x, focus y, anchor y on screen)", Vector) = (0.8, 0.55, 0.6, 0.5)
        _Place1 ("Tengu placement", Vector) = (0.64, 0.44, 0.56, 0.44)
        _Place2 ("Oni placement", Vector) = (0.72, 0.5, 0.56, 0.48)
        _Place3 ("Clown placement (min height share - it always covers the screen)", Vector) = (1.0, 0.5, 0.5, 0.5)
        _Fill0 ("Idol paper around the picture", Color) = (0.95, 0.7, 0.23, 1)
        _Fill1 ("Tengu sky above the picture", Color) = (0.98, 0.53, 0.02, 1)
        _Fill2 ("Oni paper above the picture", Color) = (0.95, 0.9, 0.78, 1)
        _Grade ("Grade (desaturate, brightness, vignette, motion scale)", Vector) = (0.06, 0.93, 0.22, 1)
        _Extras ("Scenery (birds, ridges + landmark, mist, lanterns; 0 = off)", Vector) = (1, 1, 1, 1)
        _Debug ("Debug: show warp regions", Float) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "FinaleBackdrop"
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
            #include "Assets/FinaleCheckpoint/Shaders/FinaleCommon.hlsl"
            #include "Assets/FinaleCheckpoint/Shaders/FinaleLeg.hlsl"   // FnSeigaiha / FnSakura for the idol's world

            TEXTURE2D(_TexIdol); TEXTURE2D(_TexTengu); TEXTURE2D(_TexOni);
            TEXTURE2D(_PlateIdol); TEXTURE2D(_PlateTengu); TEXTURE2D(_PlateOni);
            TEXTURE2D(_TexClown);
            SAMPLER(sampler_linear_clamp);
            CBUFFER_START(UnityPerMaterial)
                float4 _Place0, _Place1, _Place2, _Place3;
                float4 _Fill0, _Fill1, _Fill2;
                float4 _Grade;
                float4 _Depth;
                float4 _Extras;
                float _Debug;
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

            // ------------------------------------------------------------ placement (screen <-> picture pixels)
            // P = screen point in screen-height units (x 0..aspect, y 0..1 up); px = picture pixel (x right, y DOWN).
            struct Pl { float2 wh; float2 focus; float2 size; float A; float2 anchor; };

            // The picture's focus point sits at the anchor (screen centre x + the heading slide, anchor y); its height is
            // its share of the screen (it breathes a little).
            Pl Place(int act, float A)
            {
                Pl q;
                q.wh = act == 0 ? float2(736, 1472) : act == 1 ? float2(736, 736) : act == 2 ? float2(735, 1106) : float2(736, 1472);
                float4 pl = act == 0 ? _Place0 : act == 1 ? _Place1 : act == 2 ? _Place2 : _Place3;
                float ia = q.wh.x / q.wh.y;
                float s = (act == 3 ? max(pl.x, A / ia * 1.2) : pl.x) * (1.0 + 0.014 * _FnPan.z);   // the clown always covers the screen
                q.size = float2(s * ia, s);
                q.focus = pl.yz;
                q.anchor = float2(A * 0.5 + _FnPan.x * _Depth.x * A * (act == 0 ? 0.4 : act == 3 ? 0.3 : 1.0), pl.w + _FnPan.y * 0.01);   // the idol / clown barely slide: their worlds move round them
                q.A = A;
                return q;
            }

            float2 ToPx(Pl q, float2 P)
            {
                float2 iu = q.focus + (P - q.anchor) / q.size;
                return float2(iu.x * q.wh.x, (1.0 - iu.y) * q.wh.y);
            }

            float2 PxToP(Pl q, float2 px)
            {
                float2 iu = float2(px.x / q.wh.x, 1.0 - px.y / q.wh.y);
                return q.anchor + (iu - q.focus) * q.size;
            }

            // Where an eye at picture pixel `eye` should look: unit direction in picture pixels (y down) x how far.
            float2 Gaze(Pl q, float2 eye)
            {
                float2 g = (float2(_FnGaze.x * q.A, _FnGaze.y) - PxToP(q, eye)) * float2(1.0, -1.0);
                float l = length(g);
                return g / max(l, 1e-4) * saturate(l / 0.14);
            }

            // ------------------------------------------------------------ warps (inverse: where to read the painting)
            float2 RotAbout(float2 p, float2 c, float a) { return c + SrRot(p - c, a); }
            float CapW(float2 p, float2 a, float2 b, float r, float f) { return 1.0 - smoothstep(r, r + f, SrSeg(p, a, b)); }
            float EllW(float2 p, float2 c, float2 rad, float inner) { return 1.0 - smoothstep(inner, 1.0, length((p - c) / rad)); }

            // A pupil (centre P0, radius rP) slides by o inside its eyeball / eye opening (ellipse B, Rb); the rim stays.
            float2 PupilWarp(float2 p, float2 P0, float rP, float2 B, float2 Rb, float2 o, inout float dbg)
            {
                float a = length(p - P0) - rP;
                float b = (1.0 - length((p - B) / Rb)) * min(Rb.x, Rb.y);
                float m = b <= 0.0 ? 0.0 : (a <= 0.0 ? 1.0 : b / (a + b));
                dbg = max(dbg, m);
                return p - o * m;
            }

            float2 Swing(float2 p, float2 pivot, float angle, float w, inout float dbg)
            {
                dbg = max(dbg, w);
                return RotAbout(p, pivot, -angle * w);
            }

            float Osc(float t, float f, float ph) { return sin(t * f + ph) * 0.8 + sin(t * f * 2.13 + ph * 1.7) * 0.2; }

            float4 Tex(int act, float2 uv)
            {
                float4 c;
                [branch] if (act == 0) c = SAMPLE_TEXTURE2D(_TexIdol, sampler_linear_clamp, uv);
                else if (act == 1) c = SAMPLE_TEXTURE2D(_TexTengu, sampler_linear_clamp, uv);
                else if (act == 2) c = SAMPLE_TEXTURE2D(_TexOni, sampler_linear_clamp, uv);
                else c = float4(SAMPLE_TEXTURE2D(_TexClown, sampler_linear_clamp, uv).rgb, 1.0);
                return c;
            }

            float TexAlphaLod(int act, float2 uv, float lod)
            {
                [branch] if (act == 0) return SAMPLE_TEXTURE2D_LOD(_TexIdol, sampler_linear_clamp, uv, lod).a;
                else if (act == 1) return SAMPLE_TEXTURE2D_LOD(_TexTengu, sampler_linear_clamp, uv, lod).a;
                else if (act == 2) return SAMPLE_TEXTURE2D_LOD(_TexOni, sampler_linear_clamp, uv, lod).a;
                return 1.0;
            }

            float3 PlateLod(int act, float2 uv, float lod)
            {
                [branch] if (act == 0) return SAMPLE_TEXTURE2D_LOD(_PlateIdol, sampler_linear_clamp, uv, lod).rgb;
                else if (act == 1) return SAMPLE_TEXTURE2D_LOD(_PlateTengu, sampler_linear_clamp, uv, lod).rgb;
                return SAMPLE_TEXTURE2D_LOD(_PlateOni, sampler_linear_clamp, uv, lod).rgb;
            }

            // the plate, and beyond its picture the plate's own average colour (no clamped streaks)
            float3 Plate(int act, float2 uv)
            {
                float3 c = PlateLod(act, saturate(uv), 0.0);
                float out_ = length(max(abs(uv - 0.5) - 0.5, 0.0));
                return lerp(c, PlateLod(act, float2(0.5, 0.5), 8.0), smoothstep(0.0, 0.12, out_));
            }

            // the picture's own edges dissolve into the plate (no poster rectangle)
            float EdgeFade(float2 uv)
            {
                float e = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                return smoothstep(0.0, 0.1, e);
            }

            // the idol's picture dissolves into her designed world with a ragged ink-brush edge (no card)
            float InkEdge(float2 uv)
            {
                float e = min(min(uv.x, 1.0 - uv.x), min(uv.y, 1.0 - uv.y));
                e += (SrFbm(uv * float2(7.0, 14.0)) - 0.5) * 0.1;
                return smoothstep(0.03, 0.13, e);
            }

            // Act 0's world round the idol, in her own palette and at its own depths (it moves round her, she barely moves):
            // pop-art halftone, her headphone rings turning, a teal seigaiha sea at the foot, red kanji columns drifting,
            // kimono blossoms turning at the corners, ink spatter.
            float3 IdolWorld(float3 bg, float2 P, float A, float t, float slide, float aaH)
            {
                bg = lerp(bg, bg * float3(1.0, 0.78, 0.62), smoothstep(0.7, 0.0, P.y) * 0.45);
                float2 fp = P - float2(slide * 0.25, 0.0);
                float2 hf = frac(fp * 60.0) - 0.5;
                float hr = 0.06 + 0.3 * smoothstep(0.15, 0.6, length(fp - float2(A * 0.5, 0.55)));
                bg = lerp(bg, bg * float3(0.86, 0.6, 0.45), SrFill((length(hf) - hr) / 60.0, aaH) * 0.55);
                float2 rc = P - float2(A * 0.5 + slide * 0.45, 0.66);
                float rr = length(rc);
                float ri = floor(rr * 8.0);
                float ang = atan2(rc.y, rc.x) / 6.2831853;
                float dash = step(0.4, frac(ang * 12.0 + ri * 0.37 + t * 0.03 * (fmod(ri, 2.0) * 2.0 - 1.0)));
                bg = lerp(bg, float3(0.84, 0.12, 0.14), SrLine(abs(frac(rr * 8.0) - 0.5) / 8.0, 0.0035, aaH) * dash * (1.0 - smoothstep(0.25, 0.7, rr)) * 0.75);
                float crest = 0.2 + 0.025 * sin(P.x * 9.0 + t * 0.5) + 0.015 * sin(P.x * 23.0 - t * 0.8);
                half sw = FnSeigaiha((P - float2(slide * 0.6, 0.0)) * 16.0, 3.0, 0.07, 0.06);
                bg = lerp(bg, lerp(float3(0.06, 0.42, 0.44), float3(0.5, 0.88, 0.84), (float)sw), SrFill(P.y - crest, aaH) * 0.92);
                bg = lerp(bg, float3(0.96, 0.98, 0.96), SrLine(P.y - crest, 0.004, aaH) * 0.9);
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float cx = (k == 0 ? 0.055 : A - 0.055) + slide * 0.6;
                    float yy = P.y + t * 0.012 * (k == 0 ? 1.0 : -1.0);
                    float cell = floor(yy / 0.095);
                    float2 kq = float2(P.x - cx, yy - (cell + 0.5) * 0.095) / 0.075 + 0.5;
                    int id = (int)fmod(abs(cell) + k * 2.0, 4.0);
                    int kj = id == 0 ? 13 : id == 1 ? 5 : id == 2 ? 14 : 4;
                    bg = lerp(bg, float3(0.78, 0.08, 0.12), FnKanji(kj, kq, 0.0) * 0.7 * step(0.24, P.y));
                }
                [unroll] for (int f = 0; f < 4; f++)
                {
                    float2 fc = float2(f % 2 == 0 ? 0.05 + 0.05 * f : A - 0.03 - 0.04 * f, f < 2 ? 0.17 + 0.05 * f : 0.9 - 0.06 * (f - 2)) + float2(slide * 0.8, 0.0);
                    float fr = 0.038 + 0.01 * f;
                    float sd = FnSakura(P - fc, fr, t * 0.08 * (f % 2 == 0 ? 1.0 : -1.0) + f);
                    float3 fcol = f % 2 == 0 ? float3(0.86, 0.1, 0.12) : float3(0.98, 0.96, 0.94);
                    bg = lerp(bg, float3(0.06, 0.04, 0.06), SrFill(sd - 0.004, aaH));
                    bg = lerp(bg, fcol, SrFill(sd, aaH) * 0.9);
                    bg = lerp(bg, float3(0.98, 0.78, 0.2), SrFill(length(P - fc) - fr * 0.18, aaH));
                }
                float2 ic = floor(P * 34.0);
                float ih = NlHash(ic + 9.1);
                bg = lerp(bg, float3(0.07, 0.05, 0.07), SrFill(length(frac(P * 34.0) - 0.5) / 34.0 - 0.006 * ih, aaH) * step(0.93, ih));
                return bg;
            }

            half Redness(float3 c) { return (half)saturate((c.r - max(c.g, c.b) * 1.6) * 3.0); }

            // ------------------------------------------------------------ the scenery round the Tengu and the Oni
            // A deeper paper theatre, not a 3D scene: every layer slides with the heading at its own rate (plate 0.3, ridges
            // 0.4-0.76, far birds 0.5, the character 1, front mist 1.25, near birds 1.35, lanterns 1.5) and the far layers
            // melt into the poster's own haze colour. _Extras scales each group (x birds, y ridges + landmark, z mist,
            // w lanterns; 0 = off).
            float TaperSeg(float2 p, float2 a, float2 b, float ra, float rb)
            {
                float2 pa = p - a, ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h) - lerp(ra, rb, h);
            }

            // a mountain line: pointed peaks, smaller shoulders, a little brush noise
            float RidgeH(float x, float s)
            {
                float r = (1.0 - abs(sin(x * 2.1 + s))) * 0.55 + (1.0 - abs(sin(x * 5.3 + s * 1.9))) * 0.25;
                return r + sin(x * 13.0 + s * 3.1) * 0.04 + (SrNoise2(float2(x * 11.0, s * 7.0)) - 0.5) * 0.08;
            }

            float RidgeTop(int i, float x)
            {
                return (0.31 - 0.075 * i) + (0.11 - 0.02 * i) * RidgeH(x * (3.0 - 0.5 * i), 1.7 + 2.9 * i);
            }

            // five-storey pagoda, p from the centre of its foot (screen units, y up), H tall
            float PagodaD(float2 p, float H)
            {
                float d = 1e5, y = 0.0;
                [unroll] for (int k = 0; k < 5; k++)
                {
                    float th = H * 0.15 * (1.0 - 0.07 * k), w = H * (0.2 - 0.026 * k);
                    d = min(d, SrBox(p - float2(0.0, y + th * 0.5), float2(w * 0.55, th * 0.5)));
                    float2 r = p - float2(0.0, y + th);
                    r.y -= r.x * r.x / (w * w) * H * 0.045;                        // roof ends tip up
                    d = min(d, SrBox(r, float2(w, H * 0.016)));
                    y += th + H * 0.016;
                }
                return min(d, SrBox(p - float2(0.0, y + H * 0.09), float2(H * 0.009, H * 0.09)));   // spire
            }

            // a torii gate, p from the centre between its feet, H tall
            float ToriiD(float2 p, float H)
            {
                float w = H * 0.62;
                float2 m = float2(abs(p.x), p.y);
                float pillar = SrBox(m - float2(w * 0.38 + (H * 0.7 - p.y) * 0.04, H * 0.42), float2(H * 0.036, H * 0.42));
                float nuki = SrBox(p - float2(0.0, H * 0.7), float2(w * 0.54, H * 0.03));
                float ky = H * 0.88 + m.x * m.x / (w * w) * H * 0.12;
                float kasagi = SrBox(float2(p.x, p.y - ky), float2(w * 0.66, H * 0.045));
                float gaku = SrBox(p - float2(0.0, H * 0.79), float2(H * 0.035, H * 0.07));
                return min(min(pillar, nuki), min(kasagi, gaku));
            }

            // kasumi: an ukiyo-e mist band (a long pill with an outline), repeating along x so the drift never runs out
            float3 Kasumi(float3 c, float2 P, float t, float slide, float rate, float y, float x0, float len, float hh, float3 col, float alpha, float aaH)
            {
                float x = P.x - slide * rate - t * 0.004 - x0;
                float per = len * 2.3;
                float xr = (frac(x / per) - 0.5) * per;
                float d = SrBox(float2(xr, P.y - y - 0.004 * sin(P.x * 14.0 + t * 0.3)), float2(len * 0.5 - hh, 0.0)) - hh;
                c = lerp(c, col, SrFill(d, aaH) * alpha);
                return lerp(c, col * 0.72, SrLine(d, 0.0011, aaH) * alpha * 0.7);
            }

            // One bird, wings spread to x = +-1, y up, flying toward `dir` (seen from a little behind and below). flap -1 down .. 1
            // up; bank -1..1 foreshortens one wing (it tilts toward / away from us). kind 0 crow (fan tail), 1 crane (long
            // neck and red crown forward, legs trailing). tip = black wing tips, inner = the shaded inner wing, crown = red cap.
            float BirdD(float2 q, float flap, float bank, float dir, int kind, out float tip, out float inner, out float crown)
            {
                float k = q.x >= 0.0 ? 1.0 - 0.35 * bank : 1.0 + 0.35 * bank;
                float2 m = float2(abs(q.x) / k, q.y);
                float2 S = float2(0.05, 0.02), E = float2(0.46, 0.08 + 0.26 * flap), T = float2(0.98, 0.1 + 0.58 * flap);
                float d = min(TaperSeg(m, S, E, 0.09, 0.07), TaperSeg(m, E, T, 0.07, 0.012));
                d = min(d, SrEllipse(q, float2(0.1, 0.11)));
                crown = 0.0;
                if (kind == 0)
                {
                    d = min(d, SrEllipse(q - float2(dir * 0.06, 0.09), float2(0.06, 0.055)));
                    d = min(d, SrEllipse(q - float2(-dir * 0.03, -0.14), float2(0.075, 0.085)));
                }
                else
                {
                    float2 hd = float2(dir * 0.34, 0.12);
                    d = min(d, TaperSeg(q, float2(dir * 0.04, 0.04), hd, 0.035, 0.024));
                    d = min(d, TaperSeg(q, hd, hd + float2(dir * 0.12, -0.02), 0.022, 0.006));   // beak
                    d = min(d, TaperSeg(q, float2(-dir * 0.02, -0.06), float2(-dir * 0.36, -0.16), 0.016, 0.01));
                    crown = 1.0 - smoothstep(0.02, 0.03, length(q - hd));
                }
                tip = smoothstep(0.62, 0.74, m.x);
                inner = 1.0 - smoothstep(0.1, 0.55, m.x);
                return d;
            }

            // A flock crossing the sky every `period` s: n birds round a centre, sliding at parallax `rate`; hazeK melts the
            // far ones into the haze. kind 0 loose crows, 1 cranes in a V.
            float3 Flock(float3 c, float2 P, float A, float t, float slide, float aaH, float3 haze, int kind, float id,
                         float sz, float rate, float hazeK, float y0, float dir, float period, int n)
            {
                float u = frac(t / period + id * 0.37);
                float span = A + 0.8;
                float cx = (dir > 0.0 ? -0.4 + u * span : A + 0.4 - u * span) + slide * rate;
                float cy = y0 + 0.04 * sin(u * 6.2832 + id * 2.0) + 0.03 * (u - 0.5);
                float2 rel = P - float2(cx, cy);
                [branch] if (abs(rel.x) > sz * 13.0 || abs(rel.y) > sz * 8.0) return c;
                [loop] for (int i = 0; i < 7; i++)
                {
                    if (i >= n) break;
                    float hb = NlHash(float2(id * 7.1 + i, kind * 3.3 + 1.0));
                    float2 off;
                    if (kind == 0) off = (float2(hb, NlHash(float2(i * 1.7, id + 9.0))) - 0.5) * float2(15.0, 7.0) * sz;
                    else
                    {
                        float rk = floor((i + 1) * 0.5);
                        off = float2(-dir * rk * 3.3, (i % 2 == 0 ? -1.0 : 1.0) * rk * 1.5) * sz;
                    }
                    off += float2(sin(t * 0.6 + hb * 20.0), cos(t * 0.8 + hb * 13.0)) * sz * 0.6;   // each wanders a little
                    float s = sz * (0.85 + 0.3 * hb) * (1.0 + 0.1 * sin(t * 0.35 + hb * 9.0));    // and comes and goes in depth
                    float2 q = (rel - off) / s;
                    if (dot(q, q) > 2.0) continue;
                    float fl = sin(t * (kind == 0 ? 7.0 : 3.4) * (0.9 + 0.2 * hb) + hb * 30.0);
                    if (kind == 1) fl = lerp(fl, 0.35, smoothstep(0.3, 0.9, sin(t * 0.4 + hb * 17.0)));   // cranes glide now and then
                    float bank = sin(t * 0.5 + hb * 11.0) * 0.7;
                    q = SrRot(q, bank * 0.18 * dir);
                    float tip, inner, crown;
                    float d = BirdD(q, fl, bank, dir, kind, tip, inner, crown) * s;
                    float3 bc;
                    if (kind == 0) bc = lerp(FnHex(14, 12, 20), FnHex(46, 52, 78), saturate(q.y * 1.5) * (1.0 - inner));   // blue sheen on the raised wing
                    else
                    {
                        bc = lerp(FnHex(250, 246, 236), FnHex(168, 166, 170), inner * 0.8);
                        bc = lerp(bc, FnHex(20, 18, 22), tip);
                        bc = lerp(bc, FnHex(206, 22, 26), crown);
                    }
                    float3 lc = lerp(bc, haze, hazeK);
                    c = lerp(c, lc, SrFill(d, aaH));
                    if (kind == 1) c = lerp(c, lerp(FnHex(40, 34, 36), haze, hazeK), SrLine(d, 0.0005, aaH) * 0.6);
                }
                return c;
            }

            // behind the character: three mountain ridges (mist at their feet, a sun-caught crest), a pagoda (tengu) or a
            // vermilion torii (oni) on the middle one, a mist band, and two far flocks
            float3 Scenery(int act, float3 bg, float2 P, float A, float t, float slide, float aaH, float3 haze)
            {
                float3 ink = act == 1 ? FnHex(92, 24, 22) : FnHex(56, 62, 78);
                if (_Extras.y > 0.001)
                {
                    [unroll] for (int i = 0; i < 3; i++)
                    {
                        float rate = 0.4 + 0.18 * i;
                        float x = P.x - slide * rate;
                        float top = RidgeTop(i, x);
                        float fade = 0.72 - 0.24 * i;
                        float3 lc = lerp(ink, haze, fade);
                        lc = lerp(lc, haze, smoothstep(top - 0.02, top - 0.12, P.y) * (0.55 - 0.1 * i));   // mist at the foot
                        bg = lerp(bg, lc, SrFill(P.y - top, aaH) * _Extras.y);
                        bg = lerp(bg, lerp(lc, FnHex(255, 226, 180), 0.35), SrLine(P.y - top + 0.002, 0.0014, aaH) * 0.6 * _Extras.y);
                        if (i == 1)
                        {
                            float lx = act == 1 ? A * 0.84 : A * 0.17;
                            float2 lp = float2(x - lx, P.y - RidgeTop(1, lx) + 0.012);
                            float ld = act == 1 ? PagodaD(lp, 0.13) : ToriiD(lp, 0.085);
                            float3 lcol = act == 1 ? lerp(ink, haze, fade * 0.75) : lerp(FnHex(206, 52, 34), haze, fade * 0.6);
                            bg = lerp(bg, lcol, SrFill(ld, aaH) * _Extras.y);
                        }
                    }
                }
                if (_Extras.z > 0.001)
                    bg = Kasumi(bg, P, t, slide, 0.7, 0.34, 0.2, 0.36, 0.016, act == 1 ? FnHex(255, 214, 150) : FnHex(238, 206, 128), 0.6 * _Extras.z, aaH);
                if (_Extras.x > 0.001)
                {
                    int kind = act == 1 ? 0 : 1;
                    float3 fb = Flock(bg, P, A, t, slide, aaH, haze, kind, 1.0, 0.0095, 0.5, 0.42, 0.76, 1.0, 40.0, 7);
                    fb = Flock(fb, P, A, t, slide, aaH, haze, kind, 2.0, 0.008, 0.45, 0.5, 0.62, -1.0, 54.0, 5);
                    bg = lerp(bg, fb, _Extras.x);
                }
                return bg;
            }

            // in front of the character: a mist band across its feet, a few near birds, swaying paper lanterns at the top
            float3 Foreground(int act, float3 c, float2 P, float A, float t, float slide, float aaH, float3 haze)
            {
                if (_Extras.z > 0.001)
                    c = Kasumi(c, P, t, slide, 1.25, 0.12, 0.0, 0.42, 0.02, act == 1 ? FnHex(255, 222, 168) : FnHex(240, 212, 140), 0.45 * _Extras.z, aaH);
                if (_Extras.x > 0.001)
                {
                    float3 nb = Flock(c, P, A, t, slide, aaH, haze, act == 1 ? 0 : 1, 3.0, 0.02, 1.35, 0.0, 0.88, act == 1 ? -1.0 : 1.0, 31.0, 3);
                    c = lerp(c, nb, _Extras.x);
                }
                [branch] if (_Extras.w > 0.001)
                {
                    float3 paper = act == 1 ? FnHex(214, 40, 26) : FnHex(250, 236, 206);
                    float3 inkC = act == 1 ? FnHex(30, 16, 14) : FnHex(196, 30, 30);
                    [loop] for (int k = 0; k < 3; k++)
                    {
                        float2 hang = float2((k == 0 ? 0.07 : k == 1 ? 0.19 : 0.93) * A + slide * 1.5, 1.02);
                        float len = k == 0 ? 0.1 : k == 1 ? 0.06 : 0.085;
                        float r = 0.024 + 0.003 * k;
                        float ang = 0.07 * sin(t * 1.1 + k * 2.1) + _FnPan.x * 0.12;   // sways, and swings out on a turn
                        float2 q = SrRot(P - hang, -ang);
                        if (abs(q.x) > r * 3.5 || q.y < -len - r * 4.0) continue;
                        float2 R = float2(r, r * 1.3);
                        float2 lq = q - float2(0.0, -len - R.y);
                        float body = SrEllipse(lq, R);
                        float flick = 0.85 + 0.15 * sin(t * 7.0 + k * 3.0) * sin(t * 2.3 + k);
                        c += paper * exp(-max(body, 0.0) / 0.018) * 0.22 * flick * _Extras.w;                  // glow
                        c = lerp(c, FnHex(24, 18, 16), SrFill(abs(q.x) - 0.0011, aaH) * step(-len, q.y) * _Extras.w);   // cord
                        // the round paper: lit from inside, ribs bending with the curve, a kanji, black caps, a tassel
                        float e = saturate(length(lq / R));
                        float ex = saturate(abs(lq.x) / R.x);
                        float yy = lq.y / R.y / sqrt(max(1.0 - ex * ex, 0.06));
                        float rib = 1.0 - smoothstep(0.04, 0.12, abs(frac(yy * 3.5) - 0.5));
                        float3 lc = paper * (0.55 + 0.6 * (1.0 - e * e)) * flick;
                        lc *= 1.0 - rib * 0.22;
                        int kj = act == 1 ? (k == 0 ? 2 : k == 1 ? 15 : 3) : (k == 0 ? 1 : k == 1 ? 15 : 6);
                        lc = lerp(lc, inkC, FnKanji(kj, lq / (R * 1.25) * 0.5 + 0.5, 0.0) * 0.9 * (1.0 - e * 0.5));
                        c = lerp(c, lc, SrFill(body, aaH) * _Extras.w);
                        float caps = min(SrBox(lq - float2(0.0, R.y * 0.95), float2(r * 0.55, r * 0.17)), SrBox(lq + float2(0.0, R.y * 0.95), float2(r * 0.55, r * 0.17)));
                        c = lerp(c, FnHex(22, 16, 14), SrFill(caps, aaH) * _Extras.w);
                        float tassel = TaperSeg(lq, float2(0.0, -R.y * 1.1), float2(0.0, -R.y * 1.1 - r * 1.2), r * 0.08, r * 0.16);
                        c = lerp(c, act == 1 ? FnHex(240, 190, 60) : FnHex(200, 30, 30), SrFill(tassel, aaH) * _Extras.w);
                    }
                }
                return c;
            }

            // ------------------------------------------------------------ one act, fully animated
            float3 Act(int act, float2 P, float A, float t, float aaH)
            {
                Pl q = Place(act, A);
                float2 px = ToPx(q, P);
                float2 p = px;
                float dbg = 0.0;
                float ms = _Grade.w;
                float3 glow = 0;

                [branch] if (act == 0)
                {
                    // IDOL. Eyes: iris slides inside the opening, the lashes and lids stay.
                    float2 g1 = Gaze(q, float2(407, 300)), g2 = Gaze(q, float2(297, 429));
                    p = PupilWarp(p, float2(407, 300), 11.0, float2(405, 299), float2(40, 25), g1 * float2(11.0, 5.5) * ms, dbg);
                    p = PupilWarp(p, float2(297, 429), 9.0, float2(296, 429), float2(33, 20), g2 * float2(9.5, 4.8) * ms, dbg);
                    float eyeKeep1 = smoothstep(0.85, 1.25, length((px - float2(406, 300)) / float2(44, 30)));
                    float eyeKeep2 = smoothstep(0.85, 1.25, length((px - float2(297, 429)) / float2(38, 25)));
                    // upper V-sign hand (over the eye) sways about the wrist; lower V-sign hand about its wrist
                    p = Swing(p, float2(655, 330), 0.034 * Osc(t, 0.9, 0.0) * ms, EllW(px, float2(520, 300), float2(180, 108), 0.55) * eyeKeep1, dbg);
                    p = Swing(p, float2(92, 655), 0.03 * Osc(t, 0.75, 1.3) * ms, EllW(px, float2(225, 525), float2(175, 165), 0.55) * eyeKeep2 * eyeKeep1, dbg);
                    // long hair streaming to the right and down
                    float hw = saturate(smoothstep(520.0, 650.0, px.x) * smoothstep(560.0, 760.0, px.y) + smoothstep(340.0, 470.0, px.x) * smoothstep(940.0, 1060.0, px.y));
                    float wave = sin(t * 0.95 - px.y * 0.008 + px.x * 0.004) + 0.35 * sin(t * 1.7 - px.y * 0.019);
                    p += float2(7.0, 2.0) * wave * hw * (0.4 + 0.6 * saturate((px.y - 600.0) / 800.0)) * ms;
                    dbg = max(dbg, hw * 0.5);
                    // the MIKU letters glitch for a moment every 7 s
                    float gk = step(frac(t / 7.0), 0.05);
                    float gw = CapW(px, float2(40, 330), float2(400, 115), 60.0, 10.0) * gk;
                    float slice = floor(px.y / 13.0);
                    p.x += (NlHash(float2(slice, floor(t * 24.0))) - 0.5) * 22.0 * gw;
                    // headphone rings pulse
                    float ring = 1.0 - smoothstep(55.0, 70.0, length(px - float2(592, 215)));
                    ring += 1.0 - smoothstep(70.0, 90.0, length(px - float2(390, 1410)));
                    glow += float3(1.0, 0.15, 0.08) * ring * (0.5 + 0.5 * sin(t * 3.2)) * 0.35;
                }
                else if (act == 1)
                {
                    // TENGU. The mask's yellow eye: the pupil rolls inside the eyeball.
                    float2 gz = Gaze(q, float2(270, 258));
                    p = PupilWarp(p, float2(265, 262), 8.0, float2(276, 253), float2(20.5, 20.5), gz * 5.0 * ms, dbg);
                    // katana rocks on the shoulder (pivot where it rests), the guard swings with it
                    float sw = max(CapW(px, float2(0, 752), float2(736, 200), 26.0, 9.0), 1.0 - smoothstep(42.0, 52.0, length(px - float2(104, 668))));
                    p = Swing(p, float2(455, 415), 0.022 * Osc(t, 0.7, 0.4) * ms, sw, dbg);
                    // the cross earring swings like a pendulum
                    p = Swing(p, float2(428, 284), 0.2 * sin(t * 2.4) * ms, CapW(px, float2(428, 286), float2(428, 350), 8.0, 4.0), dbg);
                    // beard tuft and hair bun sway
                    p = Swing(p, float2(300, 408), 0.07 * Osc(t, 1.3, 2.0) * ms, EllW(px, float2(292, 452), float2(40, 50), 0.5), dbg);
                    p = Swing(p, float2(470, 125), 0.03 * Osc(t, 0.8, 0.7) * ms, EllW(px, float2(492, 55), float2(88, 66), 0.5), dbg);
                }
                else if (act == 2)
                {
                    // ONI. Helmet eyes: black pupils roll inside their white rings; the crest beast's four blue eyes too.
                    float2 gl = Gaze(q, float2(303, 354)), gr = Gaze(q, float2(426, 345));
                    p = PupilWarp(p, float2(303, 354), 9.5, float2(303, 354), float2(16.5, 16.5), gl * 4.0 * ms, dbg);
                    p = PupilWarp(p, float2(425, 346), 11.0, float2(426, 345), float2(17.5, 17.5), gr * 3.5 * ms, dbg);
                    float2 gc = Gaze(q, float2(350, 230));
                    p = PupilWarp(p, float2(315, 212), 4.0, float2(315, 212), float2(12, 12), gc * 3.2 * ms, dbg);
                    p = PupilWarp(p, float2(383, 212), 4.0, float2(383, 212), float2(12, 12), gc * 3.2 * ms, dbg);
                    p = PupilWarp(p, float2(325, 253), 3.0, float2(325, 253), float2(9, 9), gc * 2.5 * ms, dbg);
                    p = PupilWarp(p, float2(367, 250), 3.0, float2(367, 250), float2(9, 9), gc * 2.5 * ms, dbg);
                    // the katana on the back and the one at the hip rock
                    p = Swing(p, float2(248, 562), 0.026 * Osc(t, 0.75, 0.0) * ms, CapW(px, float2(22, 366), float2(244, 560), 22.0, 8.0), dbg);
                    p = Swing(p, float2(335, 1106), 0.018 * Osc(t, 0.9, 2.0) * ms, CapW(px, float2(335, 1106), float2(478, 878), 27.0, 8.0), dbg);
                    // ribbons and hair sway
                    p = Swing(p, float2(615, 205), 0.06 * Osc(t, 1.1, 0.5) * ms, EllW(px, float2(675, 205), float2(72, 56), 0.45), dbg);
                    p = Swing(p, float2(545, 92), 0.08 * Osc(t, 1.4, 1.1) * ms, EllW(px, float2(587, 75), float2(46, 32), 0.45), dbg);
                    float hw = smoothstep(670.0, 705.0, px.x) * smoothstep(350.0, 390.0, px.y) * (1.0 - smoothstep(530.0, 570.0, px.y));
                    p.x += 3.5 * sin(t * 1.2 + px.y * 0.03) * hw * ms;
                    dbg = max(dbg, hw * 0.5);
                    // the demon's eyes smoulder
                    float eg = exp(-length((px - float2(304, 396)) / float2(26, 12))) + exp(-length((px - float2(420, 389)) / float2(26, 12)));
                    glow += float3(1.0, 0.12, 0.05) * eg * (0.55 + 0.45 * sin(t * 2.6)) * 0.45;
                }
                else
                {
                    // CLOWN. The glowing irises slide in their sockets after the runner; the hair drifts in slow motion
                    // round the head (and lags behind the face when the view turns - depth); the jaw slowly drops and
                    // closes; the tendrils at the foot sway; every yellow light (eyes, orbs, the veins, the chest) pulses.
                    float2 gL = Gaze(q, float2(268, 583)), gR = Gaze(q, float2(492, 568));
                    p = PupilWarp(p, float2(268, 583), 27.0, float2(280, 581), float2(48, 28), gL * float2(13.0, 6.0) * ms, dbg);
                    p = PupilWarp(p, float2(492, 568), 27.0, float2(490, 569), float2(49, 28), gR * float2(13.0, 6.0) * ms, dbg);
                    float jaw = (0.5 + 0.5 * sin(t * 0.55)) * (0.8 + 0.2 * sin(t * 1.7));
                    float jw = EllW(px, float2(400, 872), float2(150, 112), 0.35) * smoothstep(770.0, 800.0, px.y);
                    p.y -= 14.0 * jaw * jw * ms;
                    dbg = max(dbg, jw);
                    float head = length((px - float2(371, 650)) / float2(215, 370));
                    float hw = smoothstep(1.0, 1.18, head) * (1.0 - smoothstep(1180.0, 1300.0, px.y));
                    float2 hwave = float2(sin(t * 0.45 + px.y * 0.012 + px.x * 0.004), cos(t * 0.38 + px.x * 0.01 + px.y * 0.003));
                    p += hwave * float2(10.0, 6.0) * hw * ms;
                    p.x += _FnPan.x * 22.0 * hw;
                    dbg = max(dbg, hw * 0.5);
                    float tw = smoothstep(1120.0, 1260.0, px.y);
                    p.x += sin(t * 0.7 + px.y * 0.02) * 5.0 * tw * ms;
                    float eg = exp(-length((px - float2(268, 583)) / float2(40, 30))) + exp(-length((px - float2(492, 568)) / float2(40, 30)));
                    glow += float3(1.0, 0.85, 0.2) * eg * (0.45 + 0.35 * sin(t * 1.4)) * 0.5;
                }

                float2 uv = float2(p.x / q.wh.x, 1.0 - p.y / q.wh.y);
                float4 fig = Tex(act, saturate(uv));
                float3 c = fig.rgb;
                // the kanji panels (oni) and the red rings (idol) breathe a little light
                if (act == 2)
                {
                    float panel = (px.x < 92.0 || px.x > 660.0) && px.y < 160.0 ? 1.0 : 0.0;
                    glow += float3(1.0, 0.1, 0.06) * Redness(c) * panel * (0.6 + 0.4 * sin(t * 1.8 + px.y * 0.02)) * 0.5;
                }
                if (act == 3)
                {
                    half yl = (half)saturate((min(c.r, c.g) - c.b * 1.4) * 3.0);
                    c *= 1.0 + yl * (0.2 + 0.2 * sin(t * 2.1 + px.y * 0.004));
                }
                c += glow * (act == 0 ? Redness(c) + 0.15 : 1.0);
                if (act == 3)
                {
                    if (_Debug > 0.5) c = lerp(c, float3(0.0, 1.0, 0.4), dbg * 0.45);
                    return c;                                    // full bleed: the clown's own world fills the screen
                }

                // ---------------------------------------------------- far: the background plate, slides slowest
                float slide = _FnPan.x * _Depth.x * A;
                float2 pAnchor = float2(A * 0.5 + slide * _Depth.y, q.anchor.y);
                float3 bg = Plate(act, q.focus + (P - pAnchor) / q.size);
                // ---------------------------------------------------- mid: drifting ink clouds and a great sun
                float sr = slide * _Depth.z;
                float cn = SrFbm(float2((P.x - sr) * 2.2 + t * 0.012, P.y * 5.0 + act * 3.1));
                bg = lerp(bg, bg * 0.78, smoothstep(0.55, 0.72, cn) * 0.4);
                float2 sunC = float2(A * (act == 1 ? 0.27 : 0.74) + sr, act == 0 ? 0.82 : act == 1 ? 0.84 : 0.8);
                float sd = length(P - sunC) - 0.15;
                float3 sunCol = act == 2 ? float3(0.82, 0.14, 0.1) : act == 1 ? float3(0.86, 0.14, 0.06) : float3(0.96, 0.36, 0.3);
                bg = lerp(bg, lerp(bg, sunCol, 0.72), SrFill(sd, aaH));
                bg = lerp(bg, bg * 0.82, SrLine(sd + 0.012, 0.004, aaH) * 0.5);
                if (act == 1)
                {
                    // 天狗 in poster red across the sky
                    float gs = 0.1;
                    float2 kq = (P - float2(A * 0.62 + sr, 0.9)) / gs;
                    half kj = max(FnKanji(2, kq + float2(1.05, 0.5), 0.0), FnKanji(3, kq + float2(-0.05, 0.5), 0.0));
                    bg = lerp(bg, FnHex(186, 30, 34), kj * 0.85h);
                }
                if (act == 0) bg = IdolWorld(bg, P, A, t, slide, aaH);
                float3 haze = PlateLod(act, float2(0.5, 0.5), 8.0);
                if (act == 1 || act == 2) bg = Scenery(act, bg, P, A, t, slide, aaH, haze);
                // ---------------------------------------------------- the character's soft shadow on the plate (not the idol: no card)
                float2 uvS = uv - float2(0.014, -0.02) / q.size;
                float shadow = act == 0 ? 0.0 : TexAlphaLod(act, saturate(uvS), 3.5) * EdgeFade(uvS) * _Depth.w;
                bg *= 1.0 - shadow;
                // ---------------------------------------------------- front: the character, edges feathered; it steps back round the runner
                float fa = fig.a * (act == 0 ? InkEdge(uv) : EdgeFade(uv));
                float2 ed = P - float2(_NlEye.x * A, _NlEye.y);
                fa *= 1.0 - (1.0 - smoothstep(0.1, 0.3, length(ed))) * (act == 0 ? 0.0 : 0.35);   // (not the idol: her world would show through her)
                c = lerp(bg, c, fa);
                if (act == 1 || act == 2) c = Foreground(act, c, P, A, t, slide, aaH, haze);
                if (_Debug > 0.5) c = lerp(c, float3(0.0, 1.0, 0.4), dbg * 0.45);
                return c;
            }

            // ------------------------------------------------------------ what drifts through each act
            // Layered: small far ones, and now and then a large soft near one; each slides with the heading at its depth.
            //   act 0 sakura petals | act 1 crow feathers (the tengu's), maple leaves, streaking embers
            //   act 2 fluttering paper talismans with red writing, glinting gold leaf, petals | act 3 glowing orbs, spores, ash
            float3 PetalAt(float3 c, float2 pp, float h, float t, float sz, float soft, float fade)
            {
                float2 pr = SrRot(pp, h * 6.28 + t * (h - 0.5) * 2.0);
                float2 ps = float2(0.0095, 0.0058) * sz;
                float d = max(SrEllipse(pr, ps), ps.y * 0.7 - length(pr - float2(ps.x * 1.08, 0.0)));
                float3 pc = lerp(float3(1.0, 0.6, 0.72), float3(1.0, 0.95, 0.96), saturate(0.6 - pr.x / ps.x * 0.6));
                return lerp(c, h > 0.97 ? float3(1.0, 0.97, 0.97) : pc, SrFill(d, soft) * fade);
            }

            float3 Drift(int act, float2 P, float t, float3 c, float aaH)
            {
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float slide = _FnPan.x * _Depth.x * A;
                [unroll] for (int L = 0; L < 2; L++)
                {
                    float cs = L == 0 ? 0.12 : 0.27;
                    float sp = L == 0 ? 0.7 : 1.3;
                    float thr = L == 0 ? (act == 0 ? 0.84 : 0.7) : (act == 0 ? 0.93 : 0.86);
                    float2 vel = act == 3 ? float2(0.008, 0.035) : act == 1 ? float2(0.02, -0.045) : act == 2 ? float2(-0.02, -0.04) : float2(-0.025, -0.05);
                    float2 qq = P - vel * t * sp + L * 0.37 - float2(slide * (L == 0 ? 0.8 : 1.6), 0.0);
                    float2 cell = floor(qq / cs);
                    float2 f = frac(qq / cs) - 0.5;
                    float h = NlHash(cell + L * 17.0 + act * 5.0);
                    if (h > thr)
                    {
                        float h2 = NlHash(cell + 41.3 + act);
                        float2 j = (float2(NlHash(cell + 3.3), NlHash(cell + 7.7)) - 0.5) * 0.5;
                        float sw = sin(t * (1.1 + h) + h * 20.0);
                        float2 pp = (f - j - float2(sw * 0.12, 0.0)) * cs;
                        float sz = L == 0 ? 1.0 : 2.0;
                        float soft = L == 0 ? aaH : aaH + 0.003;
                        float fade = L == 0 ? 0.85 : 0.62;
                        int type = (int)floor(h2 * 3.0);
                        if (act == 0) c = PetalAt(c, pp, h, t, sz * 0.9, soft, fade);
                        else if (act == 1)
                        {
                            if (type == 0)
                            {
                                float2 pr = SrRot(pp, h * 6.28 + t * (h - 0.5) * 1.6);
                                float2 fs = float2(0.006, 0.022) * sz;
                                float3 fc = lerp(float3(0.05, 0.05, 0.08), float3(0.22, 0.26, 0.38), saturate(0.5 + pr.x / fs.x));
                                c = lerp(c, fc, SrFill(SrEllipse(pr, fs), soft) * fade);
                                c = lerp(c, float3(0.55, 0.58, 0.66), SrFill(abs(pr.x) - 0.0007 * sz, soft) * step(abs(pr.y), fs.y) * fade * 0.8);
                            }
                            else if (type == 1)
                            {
                                float2 pr = SrRot(pp, h * 6.28 + t * (h - 0.5) * 2.2);
                                float a = atan2(pr.x, pr.y);
                                float la = abs(frac(a / 6.2831853 * 7.0 + 0.5) - 0.5) / 7.0 * 6.2831853;
                                float d = length(pr) - 0.009 * sz * (0.45 + 0.55 * pow(saturate(1.0 - la * 2.2), 1.6));
                                c = lerp(c, lerp(float3(0.85, 0.16, 0.06), float3(0.98, 0.5, 0.1), h2), SrFill(d, soft) * fade);
                            }
                            else
                            {
                                float2 dv = normalize(float2(0.3, 1.0));
                                float al = dot(pp, dv), ac = dot(pp, float2(-dv.y, dv.x));
                                float d = length(float2(ac, max(abs(al) - 0.006 * sz, 0.0)));
                                c += float3(1.0, 0.5, 0.1) * exp(-d / (0.0016 * sz)) * (0.6 + 0.4 * sin(t * 9.0 + h * 40.0)) * 1.2 * fade;
                            }
                        }
                        else if (act == 2)
                        {
                            if (type == 0)
                            {
                                float flip = cos(t * (2.0 + h) + h * 30.0);
                                float2 pr = SrRot(pp, sin(t * 1.3 + h * 10.0) * 0.5);
                                pr.x /= max(abs(flip), 0.15);
                                float box = SrBox(pr, float2(0.007, 0.02) * sz);
                                c = lerp(c, lerp(float3(0.88, 0.84, 0.72), float3(1.0, 0.97, 0.9), abs(flip)), SrFill(box, soft) * fade);
                                float strokes = min(abs(pr.x) - 0.0012 * sz, abs(abs(pr.y - 0.004 * sz) - 0.006 * sz) - 0.0008 * sz);
                                c = lerp(c, float3(0.72, 0.06, 0.06), SrFill(strokes, soft) * SrFill(box + 0.0015 * sz, soft) * fade);
                                c = lerp(c, float3(0.72, 0.06, 0.06), SrFill(abs(box + 0.0011 * sz) - 0.0006 * sz, soft) * fade);
                            }
                            else if (type == 1)
                            {
                                float2 pr = SrRot(pp, h * 6.28 + t * (h - 0.5) * 2.5);
                                float glint = pow(abs(sin(t * 3.0 + h * 20.0)), 8.0);
                                c = lerp(c, float3(0.95, 0.72, 0.22) * (1.0 + glint * 1.5), SrFill(SrBox(pr, float2(0.005, 0.0035) * sz), soft) * fade);
                            }
                            else c = PetalAt(c, pp, h, t, sz * 0.9, soft, fade);
                        }
                        else
                        {
                            if (type == 0)
                            {
                                float d = length(pp);
                                c = lerp(c, float3(1.0, 0.92, 0.45), SrFill(d - 0.0045 * sz, soft) * fade);
                                c += float3(1.0, 0.6, 0.12) * exp(-d / (0.006 * sz)) * (0.7 + 0.3 * sin(t * 2.0 + h * 30.0)) * 0.8 * fade;
                            }
                            else if (type == 1)
                                c += float3(0.55, 0.95, 0.35) * exp(-length(pp) / (0.0018 * sz)) * (0.7 + 0.3 * sin(t * 5.0 + h * 40.0)) * fade;
                            else
                            {
                                float2 pr = SrRot(pp, h * 6.28 + t * (h - 0.5) * 1.5);
                                c = lerp(c, float3(0.12, 0.08, 0.14), SrFill(SrBox(pr, float2(0.006, 0.002) * sz), soft) * fade * 0.8);
                            }
                        }
                    }
                }
                return c;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float a = _NlLook.x, b = _NlLook.y;
                bool onA = abs(a - 8.0) < 0.5, onB = abs(b - 8.0) < 0.5;
                if (!onA && !onB) return half4(0, 0, 0, 0);
                half w = LTWipeAt(input.uv);
                float alpha = lerp(onA ? 1.0 : 0.0, onB ? 1.0 : 0.0, w);
                if (alpha < 0.001) return half4(0, 0, 0, 0);

                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 P = float2(input.uv.x * A, input.uv.y);
                float aaH = max(fwidth(P.y), 1e-4) * 1.2;

                int from = (int)(_FnTear.x + 0.5), to = (int)(_FnTear.y + 0.5);
                float prog = _FnTear.w;
                float3 c;
                if (from == to || prog >= 1.0)
                {
                    c = Act(to, P, A, t, aaH);
                    c = Drift(to, P, t, c, aaH);
                }
                else
                {
                    // sumi-e brush wipe, bottom-left to top-right, ragged dry-brush edge
                    float2 dirN = normalize(float2(1.0, 0.6));
                    float sc = dot(P - float2(A * 0.5, 0.5), dirN);
                    float n = (SrFbm(input.uv * float2(4.0, 10.0) + 3.7) - 0.5) * 0.16;
                    float front = lerp(-0.85, 0.85, prog);
                    float d = sc + n - front;
                    float3 cA = Drift(from, P, t, Act(from, P, A, t, aaH), aaH);
                    float3 cB = Drift(to, P, t, Act(to, P, A, t, aaH), aaH);
                    c = lerp(cB, cA, smoothstep(-aaH, aaH, d));
                    float2 perp = float2(-dirN.y, dirN.x);
                    float along = dot(P, perp);
                    // a crisp sumi stroke: hard edges that swell and thin along the stroke, dry-bristle gaps, spatter
                    float wid = 0.016 + 0.012 * SrNoise2(float2(along * 3.0, 1.7));
                    float bristle = SrNoise2(float2((d + 0.012) * 260.0, along * 4.0));
                    half band = SrFill(abs(d + 0.012) - wid, aaH) * (half)lerp(0.35, 1.0, smoothstep(0.22, 0.4, bristle));
                    c = lerp(c, float3(0.012, 0.01, 0.014), band);
                    float2 sc2 = float2(along, d) * 55.0;
                    float2 sCell = floor(sc2);
                    float sh = NlHash(sCell + 31.0);
                    if (sh > 0.82 && abs(d) < 0.09)
                        c = lerp(c, float3(0.012, 0.01, 0.014), SrFill(length(frac(sc2) - 0.5) / 55.0 - 0.0035 * sh, aaH));
                    c = lerp(c, float3(0.78, 0.03, 0.05), SrLine(d + 0.012 + wid + 0.012, 0.0022, aaH) * 0.95);
                }

                // grade: a touch calmer than the poster so the legs lead; soft vignette
                float lum = dot(c, float3(0.2126, 0.7152, 0.0722));
                c = lerp(c, lum.xxx, _Grade.x) * _Grade.y;
                float2 vq = input.uv - 0.5;
                c *= 1.0 - _Grade.z * smoothstep(0.35, 0.75, length(vq * float2(1.2, 0.9)));
                return half4(max(c, 0.0) * alpha, alpha);
            }
            ENDHLSL
        }
    }
}
