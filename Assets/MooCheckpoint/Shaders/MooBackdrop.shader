// "The Mooooo" (3.12, design 10): the backdrop - a BRIGHT cartoon farm panorama with the user's reference cast in it,
// animated like the grand finale's posters (the picture is warped, nothing is redrawn over it):
//   cast      MoCast.png (the reference cut out of its dark ground by MooBuilder, its scary upside-down monster erased):
//             the grumpy mallard, the cow in the daisy crown, the yellow duckling, and BEHIND them on its own layer
//             (MoPanda.png, 2026-12-05, the user's art) a happy panda hanging upside down from the branch - their EYES look
//             at each other and at the runner (pupils slide inside the eyeballs, the panda's irises are drawn here,
//             MooController picks who looks at whom), they blink, the panda swings, its fur drifts and it laughs now and
//             then, heads bob, the cow's ear tag swings
//   chimp     right after each cast group's tree (where the strip used to be empty farm): MoChimp.png, a chimp in a red bow
//             putting on lipstick - her eyes look about (the runner, you, her lipstick, the panda), she blinks, strokes
//             the lipstick along her lip, puckers and blows a kiss (two hearts float up), her head tilts, her bow wiggles
//   framing   hay bales hide the mallard's cropped neck, a big tree hides the cow's cropped body and lends the branch the
//             panda hangs from, a row of blossoming bushes hides the chimp's picture's bottom, grass and daisies hide the
//             bottom edge
//   farm      a light sky (sun, puffy clouds, a pale day moon a cow jumps over now and then), rolling hills with a barn,
//             a windmill, a fence and little grazing cows - all in depth layers
//   panorama  the whole strip slides as the camera turns and travels (MooController _MoPan), each layer at its own rate,
//             and repeats: the cast comes round again further along
// A calm grade keeps it a step behind the track: a little less colour and contrast everywhere, more round the runner,
// pulled toward a soft mid tone so both the white legs and their dark ink outlines stay clear of the picture.
// Driven by MooController (_MoPan, _MoGazeA/B/C, _MoBlink) and NeonLevelsController (_NlLook, _NlBackdrop, _NlEye).
Shader "MooCheckpoint/Backdrop"
{
    Properties
    {
        _CastTex ("Cast picture (rgba, alpha = cast)", 2D) = "black" {}
        _PandaTex ("Upside-down panda (rgba, behind the cast)", 2D) = "black" {}
        _ChimpTex ("Chimp picture (rgba)", 2D) = "black" {}
        _SkyTop ("Sky top", Color) = (0.56, 0.83, 0.94, 1)
        _SkyMid ("Sky middle", Color) = (0.8, 0.92, 0.96, 1)
        _SkyBottom ("Sky at the horizon", Color) = (1, 0.96, 0.85, 1)
        _HillFar ("Far hills", Color) = (0.75, 0.89, 0.66, 1)
        _HillNear ("Near hills", Color) = (0.62, 0.83, 0.52, 1)
        _Calm ("Calm: veil, extra near the runner, desaturate, cast height (screen heights)", Vector) = (0.1, 0.22, 0.12, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "MooBackdrop"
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
            #include "Assets/MooCheckpoint/Shaders/MooCommon.hlsl"

            TEXTURE2D(_CastTex);
            SAMPLER(sampler_CastTex);
            TEXTURE2D(_PandaTex);
            SAMPLER(sampler_PandaTex);
            TEXTURE2D(_ChimpTex);
            SAMPLER(sampler_ChimpTex);
            CBUFFER_START(UnityPerMaterial)
                half4 _SkyTop, _SkyMid, _SkyBottom, _HillFar, _HillNear;
                float4 _Calm;
            CBUFFER_END

            float4 _MoPan;     // x the strip's pan (screen-height units), y climb drift, z breathe, w unused
            float4 _MoGazeA;   // where the panda (xy) and the mallard (zw) look, picture px (y down)
            float4 _MoGazeB;   // where the cow (xy) and the duckling (zw) look
            float4 _MoBlink;   // lids 0..1: panda, mallard, cow, duckling
            float4 _MoGazeC;   // where the chimp looks (xy, chimp picture px, y down), z her lids 0..1

            static const float2 kPic = float2(1536.0, 2730.0);
            static const float4 kPanda = float4(512.0, -64.0, 1024.0, 1088.0);   // the panda layer's rect in cast px (x, y, w, h)
            static const float2 kChimp = float2(735.0, 1022.0);
            static const float kChimpH = 0.56;   // the chimp picture's height (x _Calm.w), narrower than a phone screen
            static const float kChimpBottom = 0.05;
            static const float kChimpX = 0.72;   // her centre, right of the cast group's tree (screen heights)
            static const float kCell = 1.2;      // the sky's sun / moon / clouds repeat every kCell (screen heights)
            static const float kGroup = 1.5;     // the strip: a cast group, then the chimp, repeating every kGroup - no
                                                 // phone-wide stretch of it is without a character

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

            // ------------------------------------------------------------ warps (inverse: where to read the picture)
            float2 RotAbout(float2 p, float2 c, float a) { return c + SrRot(p - c, a); }
            float EllW(float2 p, float2 c, float2 rad, float inner) { return 1.0 - smoothstep(inner, 1.0, length((p - c) / rad)); }
            float Osc(float t, float f, float ph) { return sin(t * f + ph) * 0.8 + sin(t * f * 2.13 + ph * 1.7) * 0.2; }

            // a pupil (centre P0, radius rP) slides to look toward `target` inside its eyeball (centre B, radii Rb); rim stays
            float2 Pupil(float2 p, float2 P0, float rP, float2 B, float2 Rb, float2 target)
            {
                float2 d = target - B;
                float l = length(d);
                float2 dir = d / max(l, 1e-3) * saturate(l / 260.0);
                float2 want = B + dir * max(Rb - rP * 1.25, 0.0);
                float2 o = want - P0;
                float a = length(p - P0 - o) - rP;           // distance to the MOVED pupil
                float b = (1.0 - length((p - B) / Rb)) * min(Rb.x, Rb.y);
                float m = b <= 0.0 ? 0.0 : (a <= 0.0 ? 1.0 : b / (a + b));
                return p - o * m;
            }

            float4 Cast(float2 px)
            {
                float2 uv = float2(px.x / kPic.x, 1.0 - px.y / kPic.y);
                float4 c = SAMPLE_TEXTURE2D(_CastTex, sampler_CastTex, uv);
                float inside = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);
                // the picture's own side / bottom edges fade (the framing props hide them anyway)
                float e = min(min(uv.x, 1.0 - uv.x) * kPic.x, uv.y * kPic.y);
                return float4(c.rgb, c.a * inside * smoothstep(0.0, 26.0, e));
            }

            // the panda layer, in cast px; above its top edge the body just runs on (clamped), off the top of the screen
            float4 PandaAt(float2 px)
            {
                float2 uv = float2((px.x - kPanda.x) / kPanda.z, 1.0 - (px.y - kPanda.y) / kPanda.w);
                float4 c = SAMPLE_TEXTURE2D(_PandaTex, sampler_PandaTex, uv);
                return float4(c.rgb, c.a * step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y));
            }

            float4 ChimpAt(float2 px)
            {
                float2 uv = float2(px.x / kChimp.x, 1.0 - px.y / kChimp.y);
                float4 c = SAMPLE_TEXTURE2D(_ChimpTex, sampler_ChimpTex, uv);
                // the painting crops her bow and hair spikes at its top edge: fade them out over the top 70 px
                return float4(c.rgb, c.a * step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * smoothstep(0.0, 70.0, px.y));
            }

            // a painted eye whose eyeball was repainted plain (MoPanda / MoChimp): the iris (radius rI, irisIn at the centre
            // to irisOut at the rim) with its pupil and glints is drawn where the eye looks, clipped by the eyeball's rim
            half3 Iris(half3 c, float2 px, float2 B, float2 Rb, float rI, float2 target, half3 irisIn, half3 irisOut, float apx)
            {
                float el = length((px - B) / Rb);
                if (el > 1.05) return c;
                float2 d = target - B;
                float l = length(d);
                float2 want = B + d / max(l, 1e-3) * saturate(l / 260.0) * max(Rb - rI * 1.05, 0.0);
                float2 q = px - want;
                float r = length(q);
                half inEye = (half)(1.0 - smoothstep(0.93, 1.0, el));
                half3 ic = lerp(irisIn, irisOut, (half)smoothstep(rI * 0.3, rI, r));
                ic *= (half)(0.92 + 0.08 * sin(atan2(q.y, q.x) * 13.0));
                c = lerp(c, ic, SrFill(r - rI, apx) * inEye);
                c = lerp(c, irisOut * 0.45h, SrLine(r - rI, 1.0, apx) * inEye);
                c = lerp(c, half3(0.03h, 0.025h, 0.03h), SrFill(r - rI * 0.46, apx) * inEye);
                c = lerp(c, half3(0.97h, 0.97h, 0.95h), SrFill(length(q - float2(-0.34, -0.36) * rI) - rI * 0.2, apx) * inEye);
                c = lerp(c, half3(0.97h, 0.97h, 0.95h), SrFill(length(q - float2(0.3, 0.32) * rI) - rI * 0.09, apx) * inEye * 0.8h);
                return c;
            }

            // a heart, y up, about one unit tall, centred
            float HeartSdf(float2 q)
            {
                q.y += 0.5;
                q.x = abs(q.x);
                if (q.y + q.x > 1.0) return length(q - float2(0.25, 0.75)) - 0.35355;
                float2 a = q - float2(0.0, 1.0);
                float2 b = q - 0.5 * max(q.x + q.y, 0.0);
                return sqrt(min(dot(a, a), dot(b, b))) * sign(q.x - q.y);
            }

            // big googly eyes: the painted pupil is filled from the white round it, and a crisp pupil (with a glint) is drawn
            // where the eye looks - no smear however far it travels
            half3 Googly(half3 c, float2 px, float2 P0, float rP, float2 B, float2 Rb, float2 target, half3 pupilCol, float apx)
            {
                float2 e = (px - B) / Rb;
                if (dot(e, e) > 1.0) return c;
                float dp = length(px - P0);
                if (dp < rP + 5.0)
                {
                    float2 dir = (px - P0) / max(dp, 1e-3);
                    c = (half3)Cast(P0 + dir * (rP + 7.0)).rgb;
                }
                float2 d = target - B;
                float l = length(d);
                float2 want = B + d / max(l, 1e-3) * saturate(l / 260.0) * max(min(Rb.x, Rb.y) - rP * 1.35, 0.0);
                float pd = length(px - want) - rP;
                c = lerp(c, pupilCol, SrFill(pd, apx));
                c = lerp(c, half3(0.95h, 0.95h, 0.93h), SrFill(length(px - want - float2(-rP * 0.32, -rP * 0.36)) - rP * 0.3, apx));
                return c;
            }

            // a lid sweeping over the eye in the character's own skin colour, with an ink edge (side +1: from below in the
            // picture - the upside-down panda)
            half3 Lid(half3 c, float2 px, float2 B, float2 Rb, float side, half blink, half3 skin)
            {
                if (blink < 0.01h) return c;
                float2 q = (px - B) / (Rb * 1.06);
                if (length(q) > 1.0) return c;
                float d = q.y * side;                       // +1 at the lid's side
                float edge = 1.0 - 2.1 * blink;
                skin *= (half)lerp(0.82, 1.0, saturate(0.5 + 0.5 * d));
                half k = (half)smoothstep(edge - 0.04, edge + 0.04, d);
                c = lerp(c, skin, k);
                c = lerp(c, half3(0.08h, 0.06h, 0.06h), (half)(1.0 - smoothstep(0.0, 0.07, abs(d - edge))) * (half)step(0.02, blink));
                return c;
            }

            // ------------------------------------------------------------ the farm
            float Cloud(float2 q)
            {
                float d = length(q - float2(-0.32, 0.0)) - 0.22;
                d = min(d, length(q - float2(0.0, 0.1)) - 0.3);
                d = min(d, length(q - float2(0.33, 0.02)) - 0.22);
                d = min(d, length(q - float2(0.62, -0.04)) - 0.14);
                return max(d, -q.y - 0.12);
            }

            float CowSdf(float2 q, float t)
            {
                float body = SrEllipse(q, float2(0.5, 0.27));
                float head = length(q - float2(0.58, 0.2)) - 0.19;
                float kick = 0.06 * sin(t * 9.0);
                float legs = min(min(SrSeg(q, float2(0.3, -0.12), float2(0.62, -0.36 + kick)), SrSeg(q, float2(0.18, -0.14), float2(0.46, -0.42 - kick))),
                                 min(SrSeg(q, float2(-0.3, -0.12), float2(-0.66, -0.32 - kick)), SrSeg(q, float2(-0.18, -0.15), float2(-0.5, -0.42 + kick)))) - 0.055;
                float tail = SrSeg(q, float2(-0.48, 0.08), float2(-0.72, 0.3 + 0.05 * sin(t * 7.0))) - 0.025;
                float horn = min(SrSeg(q, float2(0.55, 0.36), float2(0.5, 0.48)), SrSeg(q, float2(0.66, 0.35), float2(0.72, 0.46))) - 0.03;
                return min(min(min(body, head), legs), min(tail, horn));
            }

            float Grazer(float2 q)
            {
                float body = SrEllipse(q - float2(0.0, 0.35), float2(0.45, 0.22));
                float head = SrEllipse(q - float2(0.5, 0.2), float2(0.16, 0.12));
                float legs = min(min(SrSeg(q, float2(-0.3, 0.2), float2(-0.3, 0.0)), SrSeg(q, float2(-0.15, 0.2), float2(-0.15, 0.0))),
                                 min(SrSeg(q, float2(0.2, 0.2), float2(0.2, 0.0)), SrSeg(q, float2(0.32, 0.2), float2(0.32, 0.0)))) - 0.05;
                return min(min(body, head), legs);
            }

            half3 Ink() { return NlHex(58, 40, 48); }

            half3 Sky(float2 p, float X, float t, float aa)
            {
                half3 c = lerp((half3)_SkyBottom.rgb, (half3)_SkyMid.rgb, (half)smoothstep(0.18, 0.55, p.y));
                c = lerp(c, (half3)_SkyTop.rgb, (half)smoothstep(0.55, 1.0, p.y));
                // the sun, soft rays turning slowly
                float xs = X * 0.15;
                float2 sc = float2(frac((xs + 0.2) / kCell) * kCell - kCell * 0.5, 0.86);
                float2 sq = p - sc;
                float sr = length(sq);
                float ray = 0.5 + 0.5 * sin(atan2(sq.y, sq.x) * 12.0 + t * 0.15);
                c = lerp(c, NlHex(255, 246, 200), (half)(exp(-sr * 9.0) * 0.55 + smoothstep(0.32, 0.0, sr) * ray * 0.08));
                c = lerp(c, NlHex(255, 236, 150), SrFill(sr - 0.055, aa));
                // the pale day moon, and now and then the cow jumping over it
                float2 mc = float2(frac((xs + 0.85) / kCell) * kCell - kCell * 0.5, 0.78);
                c = lerp(c, NlHex(246, 248, 250), SrFill(length(p - mc) - 0.03, aa) * 0.8h);
                float ph = frac(t / 24.0);
                if (ph < 0.16)
                {
                    float k = ph / 0.16;
                    float2 cp = float2(lerp(mc.x - 0.13, mc.x + 0.13, k), mc.y - 0.02 + 0.07 * sin(k * 3.14159));
                    float cd = CowSdf(SrRot((p - cp) / 0.024, -0.5 * cos(k * 3.14159)), t) * 0.024;
                    c = lerp(c, NlHex(110, 126, 150), SrFill(cd, aa));
                }
                // puffy clouds drifting
                [unroll] for (int k = 0; k < 3; k++)
                {
                    float W = kCell;
                    float cx = frac((X * (0.3 + 0.05 * k) + k * 0.47 + t * 0.004 * (1.0 + 0.3 * k)) / W) * W - W * 0.5;
                    float cy = 0.62 + 0.09 * k;
                    float cs = 0.05 + 0.012 * k;
                    float2 q = (p - float2(cx, cy)) / cs;
                    float d = Cloud(q) * cs;
                    half3 cl = lerp(NlHex(255, 255, 255), NlHex(214, 228, 240), (half)smoothstep(0.1, -0.12, q.y));
                    c = lerp(c, NlHex(150, 176, 200), SrLine(d, 0.0015, aa) * 0.6h);
                    c = lerp(c, cl, SrFill(d, aa));
                }
                return c;
            }

            half3 Hills(half3 c, float2 p, float X, float t, float aa)
            {
                // far hills: a barn, little grazing cows
                float xf = X * 0.5;
                float yh = 0.3 + 0.022 * sin(xf * 7.0 + 1.0) + 0.01 * sin(xf * 17.0 + 2.0);
                float hill = p.y - yh;
                c = lerp(c, (half3)_HillFar.rgb * 0.85h, SrLine(hill, 0.0015, aa));
                c = lerp(c, (half3)_HillFar.rgb, SrFill(hill, aa));
                float bx = frac((xf + 0.3) / 0.9) * 0.9 - 0.45;
                float2 bq = float2(bx, p.y - (0.3 + 0.022 * sin((xf - bx) * 7.0 + 1.0)));
                float barn = min(SrBox(bq - float2(0.0, 0.018), float2(0.03, 0.02)), max(abs(bq.x) * 0.95 + (bq.y - 0.07), -bq.y + 0.035));
                c = lerp(c, NlHex(214, 104, 92), SrFill(barn, aa));
                c = lerp(c, NlHex(255, 248, 236), SrFill(SrBox(bq - float2(0.0, 0.016), float2(0.008, 0.011)), aa));
                float gx = frac((xf + 0.62) / 0.55) * 0.55 - 0.275;
                float2 gq = float2(gx, p.y - (0.3 + 0.022 * sin((xf - gx) * 7.0 + 1.0)) + 0.002) / 0.014;
                float gz = Grazer(gq) * 0.014;
                c = lerp(c, NlHex(250, 248, 242), SrFill(gz, aa));
                c = lerp(c, NlHex(70, 60, 64), SrFill(SrEllipse(gq - float2(-0.1, 0.38), float2(0.15, 0.1)) * 0.014, aa) * SrFill(gz, aa));
                // near hills: a windmill turning, a white fence along the crest, daisies
                float xn = X * 0.75;
                float yn = 0.18 + 0.035 * sin(xn * 4.3 + 2.0) + 0.014 * sin(xn * 11.0);
                float near = p.y - yn;
                float wx = frac((xn + 0.5) / 1.1) * 1.1 - 0.55;
                float2 wq = float2(wx, p.y - (0.18 + 0.035 * sin((xn - wx) * 4.3 + 2.0) + 0.014 * sin((xn - wx) * 11.0)));
                float tower = max(SrBox(wq - float2(0.0, 0.03), float2(0.006 + 0.004 * saturate(1.0 - wq.y / 0.06), 0.03)), -wq.y);
                float2 hub = wq - float2(0.0, 0.064);
                float ang = atan2(hub.y, hub.x) + t * 0.6;
                float blades = max(length(hub) - 0.036, abs(frac(ang / 1.5708) - 0.5) * 1.5708 * length(hub) - 0.004);
                c = lerp(c, NlHex(236, 230, 220), SrFill(tower, aa));
                c = lerp(c, NlHex(204, 120, 96), SrFill(blades, aa));
                c = lerp(c, (half3)_HillNear.rgb * 0.82h, SrLine(near, 0.0016, aa));
                c = lerp(c, (half3)_HillNear.rgb, SrFill(near, aa));
                float fx = frac(xn / 0.02) - 0.5;
                float fence = min(max(abs(fx * 0.02) - 0.0013, max(-near, near - 0.016)), max(abs(near - 0.01) - 0.0012, -near));
                c = lerp(c, NlHex(255, 252, 244), SrFill(fence, aa));
                float2 dg = float2(xn / 0.035, p.y / 0.03);
                float2 di = floor(dg);
                float dh = PixHash2(di + 7.0);
                float2 dq = (frac(dg) - 0.5) * float2(0.035, 0.03);
                c = lerp(c, NlHex(255, 255, 250), SrFill(length(dq) - 0.0035, aa) * (dh > 0.8 ? 1.0h : 0.0h) * SrFill(near + 0.01, aa));
                return c;
            }

            // ------------------------------------------------------------ the cast and its framing
            half4 CastLayer(float2 p, float X, float t)
            {
                float S = _Calm.w;                                   // picture height in screen heights
                float Wi = S * kPic.x / kPic.y;
                float gx = X - (floor(X / kGroup + 0.5) * kGroup);   // relative to the nearest cast group's centre
                if (abs(gx) > Wi * 0.5 + 0.02) return half4(0, 0, 0, 0);
                float top = 1.02 + _MoPan.y * 0.01;
                float2 px = float2((gx / Wi + 0.5) * kPic.x, (top - p.y) / S * kPic.y);
                float apx = max(fwidth(px.y), 0.5) * 0.8;
                // the panda (its own layer, behind the others) swings on its branch (pivot well above the picture), its fur
                // drifts, and every few seconds it has a good laugh (the open mouth bounces)
                float2 pp = RotAbout(px, float2(1000, -700), -0.032 * Osc(t, 0.55, 0.0));
                float fur = 1.0 - EllW(pp, float2(1010, 470), float2(430, 410), 0.6);
                pp += (float2(SrNoise2(pp * 0.004 + float2(t * 0.12, 0.0)), SrNoise2(pp * 0.004 + float2(3.1, t * 0.1))) - 0.5) * 12.0 * fur;
                float lp = frac(t / 6.5);
                float laugh = smoothstep(0.0, 0.05, lp) * smoothstep(0.24, 0.16, lp) * (0.5 + 0.5 * sin(t * 15.0));
                float2 mo = float2(1000, 250);
                pp = mo + (pp - mo) * (1.0 - 0.07 * laugh * EllW(pp, mo, float2(250, 210), 0.35));
                float4 pc = PandaAt(pp);
                half3 pcol = (half3)pc.rgb;
                half3 pIn = NlHex(204, 150, 72), pOut = NlHex(104, 64, 30), lidP = NlHex(52, 50, 58);
                pcol = Iris(pcol, pp, float2(1166.5, 580.3), float2(40.5, 44.6), 21.0, _MoGazeA.xy, pIn, pOut, apx);
                pcol = Iris(pcol, pp, float2(893.4, 623.2), float2(52.7, 42.5), 22.0, _MoGazeA.xy, pIn, pOut, apx);
                pcol = Lid(pcol, pp, float2(1166.5, 580.3), float2(40.5, 44.6), 1.0, (half)_MoBlink.x, lidP);
                pcol = Lid(pcol, pp, float2(893.4, 623.2), float2(52.7, 42.5), 1.0, (half)_MoBlink.x, lidP);
                // heads: the mallard bobs, the cow sways, its ear tag swings, the duckling bobs
                px = RotAbout(px, float2(120, 1560), -0.028 * Osc(t, 0.7, 1.1) * EllW(px, float2(370, 1080), float2(360, 300), 0.55));
                px = RotAbout(px, float2(1500, 2500), -0.02 * Osc(t, 0.5, 2.0) * EllW(px, float2(1060, 1560), float2(560, 600), 0.6));
                px = RotAbout(px, float2(763, 1590), -0.13 * Osc(t, 1.3, 0.4) * EllW(px, float2(766, 1665), float2(72, 98), 0.7));
                px = RotAbout(px, float2(520, 2800), -0.022 * Osc(t, 0.8, 0.3) * EllW(px, float2(540, 2080), float2(520, 500), 0.6));
                // eyes: the mallard's irises slide inside its eyeballs (small moves, warped); the googly eyes of the cow and
                // the duckling get a crisp pupil drawn where they look
                px = Pupil(px, float2(333, 1048), 28.0, float2(318, 1056), float2(60, 40), _MoGazeA.zw);
                px = Pupil(px, float2(524, 1058), 33.0, float2(545, 1060), float2(60, 66), _MoGazeA.zw);
                float4 cc = Cast(px);
                half3 c = (half3)cc.rgb;
                half3 black = half3(0.012h, 0.01h, 0.012h);
                c = Googly(c, px, float2(937, 1528), 13.0, float2(937, 1528), float2(72, 70), _MoGazeB.xy, black, apx);
                c = Googly(c, px, float2(1240, 1427), 13.0, float2(1238, 1426), float2(78, 78), _MoGazeB.xy, black, apx);
                c = Googly(c, px, float2(364, 1924), 12.0, float2(430, 1930), float2(112, 110), _MoGazeB.zw, black, apx);
                c = Googly(c, px, float2(687, 2041), 11.0, float2(730, 2027), float2(93, 93), _MoGazeB.zw, black, apx);
                half3 lidD = NlHex(40, 112, 98), lidC = NlHex(236, 232, 222), lidK = NlHex(248, 208, 72);
                c = Lid(c, px, float2(545, 1060), float2(62, 68), -1.0, (half)_MoBlink.y, lidD);
                c = Lid(c, px, float2(318, 1056), float2(62, 42), -1.0, (half)_MoBlink.y, lidD);
                c = Lid(c, px, float2(937, 1528), float2(76, 74), -1.0, (half)_MoBlink.z, lidC);
                c = Lid(c, px, float2(1238, 1426), float2(82, 82), -1.0, (half)_MoBlink.z, lidC);
                c = Lid(c, px, float2(430, 1930), float2(118, 116), -1.0, (half)_MoBlink.w, lidK);
                c = Lid(c, px, float2(730, 2027), float2(98, 98), -1.0, (half)_MoBlink.w, lidK);
                // the cast over the panda (sampler is sRGB-aware: the textures are imported as sRGB)
                half ca = (half)cc.a, pa = (half)pc.a * (1.0h - ca);
                return half4(c * ca + pcol * pa, ca + pa);
            }

            // the chimp, right after each cast group's tree: tilts her head, wiggles her bow, strokes her lipstick along her
            // lip, puckers and blows a kiss (cycle of 9 s); her eyes follow MooController (_MoGazeC)
            half4 ChimpLayer(float2 p, float X, float t)
            {
                float Hc = kChimpH * _Calm.w;
                float Wc = Hc * kChimp.x / kChimp.y;
                float gx = X - kChimpX - floor((X - kChimpX) / kGroup + 0.5) * kGroup;
                if (abs(gx) > Wc * 0.5 + 0.02) return half4(0, 0, 0, 0);
                float top = kChimpBottom + Hc + _MoPan.y * 0.01;
                float2 px0 = float2((gx / Wc + 0.5) * kChimp.x, (top - p.y) / Hc * kChimp.y);
                float2 px = px0;
                float apx = max(fwidth(px.y), 0.5) * 0.8;
                float cyc = fmod(t, 9.0);
                px = RotAbout(px, float2(372, 840), 0.03 * Osc(t, 0.45, 0.7) * EllW(px, float2(372, 400), float2(380, 440), 0.55));
                px = RotAbout(px, float2(168, 150), 0.1 * Osc(t, 1.25, 0.2) * EllW(px, float2(150, 140), float2(165, 140), 0.45));
                float stroke = smoothstep(0.2, 0.7, cyc) * smoothstep(4.3, 3.8, cyc);
                px = RotAbout(px, float2(300, 980), (0.07 * sin(t * 3.6) * stroke + 0.015 * Osc(t, 0.5, 1.3)) * EllW(px, float2(305, 720), float2(135, 215), 0.5));
                float kiss = smoothstep(4.7, 5.1, cyc) * smoothstep(6.3, 5.8, cyc);
                float2 mo = float2(385, 505);
                px = mo + (px - mo) * (1.0 + 0.14 * kiss * EllW(px, mo, float2(125, 85), 0.35));
                float fur = 1.0 - EllW(px, float2(372, 420), float2(250, 300), 0.55);
                px += (float2(SrNoise2(px * 0.006 + float2(t * 0.15, 0.0)), SrNoise2(px * 0.006 + float2(5.3, t * 0.12))) - 0.5) * 9.0 * fur;
                float4 cc = ChimpAt(px);
                half3 c = (half3)cc.rgb;
                half a = (half)cc.a;
                half3 irIn = NlHex(214, 122, 52), irOut = NlHex(112, 46, 24), lidX = NlHex(150, 86, 66);
                c = Iris(c, px, float2(303.5, 301.7), float2(34.0, 32.5), 19.0, _MoGazeC.xy, irIn, irOut, apx);
                c = Iris(c, px, float2(435.5, 299.0), float2(39.5, 38.0), 21.0, _MoGazeC.xy, irIn, irOut, apx);
                c = Lid(c, px, float2(303.5, 301.7), float2(34.0, 32.5), -1.0, (half)_MoGazeC.z, lidX);
                c = Lid(c, px, float2(435.5, 299.0), float2(39.5, 38.0), -1.0, (half)_MoGazeC.z, lidX);
                half4 o = half4(c * a, a);
                // the kiss: two little hearts float up from her lips, wobbling, and fade
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float hk = (cyc - 5.6 - k * 0.45) / 2.6;
                    if (hk <= 0.0 || hk >= 1.0) continue;
                    float2 hc = float2(440.0 + 250.0 * hk + 20.0 * sin(hk * 9.0 + k * 2.0) - k * 40.0, 500.0 - 400.0 * hk + k * 40.0);
                    float hs = (k == 0 ? 66.0 : 48.0) * (0.45 + 0.55 * smoothstep(0.0, 0.25, hk));
                    float2 hq = (px0 - hc) / hs;
                    hq.y = -hq.y;
                    hq = SrRot(hq, 0.25 * sin(hk * 7.0 + k));
                    float hd = HeartSdf(hq) * hs;
                    half fill = SrFill(hd, apx * 1.2) * (half)(smoothstep(0.0, 0.08, hk) * smoothstep(1.0, 0.7, hk));
                    half3 col = lerp(NlHex(242, 72, 112), NlHex(255, 150, 176), (half)saturate(hq.y * 0.6 + 0.3));
                    col = lerp(Ink(), col, SrFill(hd + 2.5, apx));
                    col = lerp(col, half3(1.0h, 1.0h, 1.0h), SrFill((length(hq - float2(-0.2, 0.22)) - 0.1) * hs, apx) * 0.85h);
                    o = half4(col * fill + o.rgb * (1.0h - fill), fill + o.a * (1.0h - fill));
                }
                return o;
            }

            // props in front of the cast: hay bales (left), the tree with the panda's branch (right), bushes in front of the
            // chimp, grass (bottom)
            half4 Over(half4 o, half3 col, half a) { return half4(col * a + o.rgb * (1.0h - a), max(o.a, a) + o.a * 0.0h); }

            half4 Framing(float2 p, float X, float t, float aa)
            {
                float S = _Calm.w;
                float Wi = S * kPic.x / kPic.y;
                float gx = X - (floor(X / kGroup + 0.5) * kGroup);
                half4 o = half4(0, 0, 0, 0);
                half3 ink = Ink();
                // hay bales: two round bales seen end-on, a spiral of straw, an ink rim
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float2 c = float2(-Wi * 0.5 - 0.03 + 0.015 * k, k == 0 ? 0.13 : 0.385);
                    float r = k == 0 ? 0.145 : 0.125;
                    float2 q = float2(gx, p.y) - c;
                    float d = length(q) - r;
                    if (d < 0.01)
                    {
                        float ang = atan2(q.y, q.x);
                        float sp = abs(frac(length(q) / 0.02 - ang / 6.2832) - 0.5);
                        half3 hay = lerp(NlHex(240, 196, 92), NlHex(214, 160, 62), (half)smoothstep(0.25, 0.5, sp));
                        hay *= (half)lerp(0.82, 1.05, saturate(0.5 + dot(q / r, float2(-0.5, 0.6))));
                        o = Over(o, lerp(ink, hay, SrFill(d + 0.004, aa)), SrFill(d, aa));
                    }
                }
                // the tree: a trunk right of the picture, a branch over the top to the panda, a round canopy
                float tx = Wi * 0.5 + 0.05;
                float2 tq = float2(gx - tx, p.y);
                float trunk = SrBox(tq - float2(0.0, 0.45), float2(0.075 - 0.02 * saturate(p.y), 0.55));
                float branch = SrSeg(float2(gx, p.y), float2(tx, 0.92), float2(-0.02, 1.0)) - lerp(0.03, 0.018, saturate((tx - gx) / (tx + 0.02)));
                float wood = min(trunk, branch);
                if (wood < 0.01)
                {
                    half3 bark = lerp(NlHex(150, 104, 70), NlHex(122, 82, 54), (half)step(0.5, frac(tq.x * 60.0 + SrNoise2(float2(tq.x * 30.0, p.y * 8.0)) * 1.5)));
                    bark *= (half)lerp(0.8, 1.05, saturate(0.5 - tq.x * 8.0));
                    o = Over(o, lerp(ink, bark, SrFill(wood + 0.004, aa)), SrFill(wood, aa));
                }
                float2 cq = float2(gx - tx - 0.06, p.y - 1.0);
                float canopy = min(min(length(cq) - 0.17, length(cq - float2(-0.14, 0.03)) - 0.12), length(cq - float2(0.12, -0.08)) - 0.12);
                if (canopy < 0.01)
                {
                    float2 lq = float2(gx, p.y) * 140.0;
                    float lf = SrNoise2(lq + float2(t * 0.6, 0.0)) * 0.6 + SrNoise2(lq * 2.3) * 0.4;
                    half3 leaf = lerp(NlHex(92, 164, 78), NlHex(134, 204, 100), (half)smoothstep(0.42, 0.58, lf));
                    leaf *= (half)lerp(0.85, 1.05, saturate(0.5 + (p.y - 1.0) * 4.0));
                    o = Over(o, lerp(ink, leaf, SrFill(canopy + 0.004, aa)), SrFill(canopy, aa));
                }
                // the chimp's bushes: a row of round shrubs with pink blossoms hides where her picture ends
                float gc = X - kChimpX - floor((X - kChimpX) / kGroup + 0.5) * kGroup;
                if (abs(gc) < 0.32)
                {
                    float bush = length(float2(gc + 0.18, p.y - 0.05)) - 0.1;
                    bush = min(bush, length(float2(gc + 0.06, p.y - 0.07)) - 0.1);
                    bush = min(bush, length(float2(gc - 0.07, p.y - 0.065)) - 0.1);
                    bush = min(bush, length(float2(gc - 0.19, p.y - 0.04)) - 0.09);
                    if (bush < 0.01)
                    {
                        float2 lq = float2(gc, p.y) * 120.0;
                        float lf = SrNoise2(lq + float2(t * 0.5, 0.0)) * 0.6 + SrNoise2(lq * 2.1 + 3.0) * 0.4;
                        half3 leaf = lerp(NlHex(76, 146, 70), NlHex(118, 190, 92), (half)smoothstep(0.42, 0.6, lf));
                        leaf *= (half)lerp(0.8, 1.05, saturate(p.y / 0.2));
                        float2 bg = float2(gc, p.y) / 0.035;
                        float2 bq = (frac(bg) - 0.5) * 0.035;
                        half bl = SrFill(length(bq) - 0.006, aa) * (PixHash2(floor(bg) + 11.0) > 0.78 ? 1.0h : 0.0h) * SrFill(bush + 0.012, aa);
                        leaf = lerp(leaf, NlHex(255, 176, 200), bl);
                        o = Over(o, lerp(ink, leaf, SrFill(bush + 0.004, aa)), SrFill(bush, aa));
                    }
                }
                // grass along the bottom, with daisies, across the whole strip
                float blades = 0.045 + 0.012 * abs(frac(X / 0.012) * 2.0 - 1.0) + 0.01 * sin(X * 40.0 + t * 0.8);
                float g = p.y - blades;
                if (g < 0.01)
                {
                    half3 gr = lerp(NlHex(110, 186, 80), NlHex(138, 206, 96), (half)saturate(p.y / 0.05));
                    half3 col = lerp(NlHex(70, 130, 60), gr, SrFill(g + 0.003, aa));
                    float di = floor(X / 0.06);
                    float2 dq = float2((frac(X / 0.06) - 0.5) * 0.06, p.y - 0.03 - 0.008 * PixHash2(float2(di, 3.0)));
                    half daisy = SrFill(length(dq) - 0.0085 * (0.72 + 0.28 * abs(cos(atan2(dq.y, dq.x) * 2.5))), aa) * (PixHash2(float2(di, 1.0)) > 0.5 ? 1.0h : 0.0h);
                    col = lerp(col, NlHex(255, 255, 250), daisy);
                    col = lerp(col, NlHex(255, 200, 40), SrFill(length(dq) - 0.003, aa) * daisy);
                    o = Over(o, col, SrFill(g, aa));
                }
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float level;
                half amt = NlAt(i.uv, level);
                if (amt < 0.001h || abs(level - 10.0) > 0.5) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float X = p.x + _MoPan.x;
                float aa = max(fwidth(p.y), 1e-5) * 1.2;

                half3 c = Sky(p, X, t, aa);
                c = Hills(c, p, X, t, aa);
                half4 cast = CastLayer(p, X, t);
                c = c * (1.0h - cast.a) + cast.rgb;
                half4 chimp = ChimpLayer(p, X, t);
                c = c * (1.0h - chimp.a) + chimp.rgb;
                half4 fr = Framing(p, X, t, aa);
                c = c * (1.0h - fr.a) + fr.rgb;

                // calm: lighter and a little less colourful, more so round the runner - the track always reads first
                float2 dd = (i.uv - _NlEye.xy) * float2(A, 1.0);
                half near = (half)(1.0 - smoothstep(0.08, 0.36, length(dd)));
                half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                c = lerp(c, l.xxx, (half)_Calm.z * (0.6h + 0.4h * near));
                // toward a soft mid tone (not white): the darks lift and the whites settle, so a white leg and a dark ink
                // outline both stand clear of the picture behind them
                half3 mid = (half3)_SkyMid.rgb * half3(0.66h, 0.7h, 0.74h);
                c = lerp(c, mid, saturate((half)_Calm.x + (half)_Calm.y * near));
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
