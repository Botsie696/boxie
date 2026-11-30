// "Atlantis" (3.12, design 14): the backdrop - the deep water behind everything, painted after the user's references.
//   water    dark navy at the bottom, teal toward the surface; the surface itself shimmering at the top of the screen,
//            slanted shafts of light falling through it (slow), marine snow drifting
//   far      a forest of giant kelp trunks and canyon walls, almost lost in the blue (reference 3)
//   stories  FAR away, small and hazy, never in the way (one per stretch of the panorama, sliding with the camera):
//            - divers with spear guns slowly hunting a shark (it glides, they follow, bubbles rising)
//            - a giant orange octopus on a rock (reference 2), curling its arms, sneaking one toward two divers
//              having lunch at a sunken table (they eat, bubbles rise; the arm creeps up to their plate)
//            - a sunken ship on its side with a manta ray gliding over it
//            - schools of orange fish turning together
//   reef     a coral ridge along the bottom: lacy fans and branches in the reef colours (reference 1), dimmed
// The strip slides as the camera turns and travels (NeonLevelsController _NlBackdrop), each layer at its own rate.
// A calm grade round the runner keeps the track the clearest thing on screen.
Shader "AtlantisCheckpoint/Backdrop"
{
    Properties
    {
        _Surface ("Water near the surface", Color) = (0.06, 0.34, 0.45, 1)
        _Mid ("Water in the middle", Color) = (0.015, 0.11, 0.2, 1)
        _Deep ("Deep water", Color) = (0.004, 0.02, 0.05, 1)
        _Calm ("Calm: veil, extra near the runner, desaturate, story haze", Vector) = (0.04, 0.18, 0.1, 0.5)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "UwBackdrop"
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
            #include "Assets/AtlantisCheckpoint/Shaders/UwCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Surface, _Mid, _Deep;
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

            // ---------------------------------------------------------------- shapes

            float UwTri(float2 p, float2 p0, float2 p1, float2 p2)
            {
                float2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
                float2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
                float2 pq0 = v0 - e0 * saturate(dot(v0, e0) / dot(e0, e0));
                float2 pq1 = v1 - e1 * saturate(dot(v1, e1) / dot(e1, e1));
                float2 pq2 = v2 - e2 * saturate(dot(v2, e2) / dot(e2, e2));
                float s = sign(e0.x * e2.y - e0.y * e2.x);
                float2 d = min(min(float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                                   float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                                   float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
                return -sqrt(d.x) * sign(d.y);
            }

            // The water at height y (0 bottom .. 1 top of the screen).
            half3 Water(float y)
            {
                half3 c = lerp((half3)_Deep.rgb, (half3)_Mid.rgb, (half)smoothstep(0.0, 0.55, y));
                return lerp(c, (half3)_Surface.rgb, (half)smoothstep(0.5, 1.05, y));
            }

            half4 Put(half4 under, half3 c, half a) { return half4(lerp(under.rgb, c, a), max(under.a, a)); }

            // A shark gliding to +x. q in shark lengths (centred).
            half4 Shark(float2 q, float t, float aa)
            {
                if (abs(q.x) > 0.75 || abs(q.y) > 0.3) return 0;
                float sw = sin(t * 1.6) * 0.16;
                float2 tq = q - float2(-0.28, 0.0);
                tq = float2(tq.x, tq.y - sw * tq.x * tq.x * 3.0);           // the tail sweeps
                float2 qq = float2(tq.x - 0.28, tq.y);
                float body = SrEllipse(q - float2(0.04, 0.0), float2(0.4, 0.095 - 0.03 * saturate(-q.x * 2.0)));
                body = min(body, SrSeg(qq, float2(-0.3, 0.0), float2(-0.52, 0.0)) - 0.03);
                body = min(body, UwTri(qq, float2(-0.5, 0.0), float2(-0.63, 0.17), float2(-0.56, 0.0)));
                body = min(body, UwTri(qq, float2(-0.5, 0.0), float2(-0.61, -0.1), float2(-0.55, 0.0)));
                body = min(body, UwTri(q, float2(0.02, 0.07), float2(-0.1, 0.22), float2(-0.14, 0.06)));
                body = min(body, UwTri(q, float2(0.12, -0.05), float2(-0.02, -0.19 + 0.02 * sin(t * 1.6)), float2(0.02, -0.05)));
                half a = SrFill(body, aa);
                if (a <= 0.0h) return 0;
                half3 c = lerp(NlHex(196, 214, 222), NlHex(70, 96, 120), (half)smoothstep(-0.03, 0.02, q.y + 0.02 * sin(q.x * 9.0)));
                c = lerp(c, NlHex(20, 26, 36), SrFill(length(q - float2(0.34, 0.025)) - 0.012, aa));   // eye
                float gill = abs(frac((q.x - 0.18) * 40.0) - 0.5);
                c = lerp(c, c * 0.7h, (half)(step(gill, 0.12) * step(abs(q.x - 0.22), 0.05) * step(abs(q.y), 0.04)));
                return half4(c, a);
            }

            // A diver swimming to +x (q in diver lengths, head at +x), a spear gun out front; kick = fin phase.
            half4 Diver(float2 q, float kick, bool gun, float aa)
            {
                if (abs(q.x) > (gun ? 0.9 : 0.6) || abs(q.y) > 0.3) return 0;
                float k = sin(kick) * 0.06;
                float d = length(q - float2(0.42, 0.02)) - 0.07;                                  // head
                d = min(d, SrSeg(q, float2(0.35, 0.0), float2(0.0, 0.0)) - 0.068);                // body
                d = min(d, SrSeg(q, float2(0.0, 0.02), float2(-0.32, 0.04 + k)) - 0.04);          // legs
                d = min(d, SrSeg(q, float2(0.0, -0.02), float2(-0.32, -0.04 - k)) - 0.04);
                d = min(d, UwTri(q, float2(-0.3, 0.04 + k), float2(-0.5, 0.1 + k * 1.8), float2(-0.47, 0.0 + k)));   // fins
                d = min(d, UwTri(q, float2(-0.3, -0.04 - k), float2(-0.5, -0.1 - k * 1.8), float2(-0.47, 0.0 - k)));
                float tank = SrBox(q - float2(0.16, 0.085), float2(0.15, 0.035)) - 0.01;
                float arm = SrSeg(q, float2(0.3, -0.03), float2(0.52, -0.06)) - 0.022;
                float spear = gun ? SrSeg(q, float2(0.5, -0.06), float2(0.82, -0.065)) - 0.007 : 1.0;
                float all = min(min(d, tank), min(arm, spear));
                half a = SrFill(all, aa);
                if (a <= 0.0h) return 0;
                half3 c = NlHex(26, 30, 40);
                c = lerp(c, NlHex(250, 200, 60), SrFill(tank, aa));                               // yellow tank
                c = lerp(c, NlHex(150, 230, 255), SrFill(length(q - float2(0.46, 0.035)) - 0.032, aa));   // mask glint
                c = lerp(c, NlHex(180, 186, 196), SrFill(spear, aa));
                return half4(c, a);
            }

            // A sitting diver at a table (q in body heights, feet at 0), eating: bite 0 = hand on the plate .. 1 at the mouth.
            half4 Diner(float2 q, float bite, float face, float aa)
            {
                if (abs(q.x) > 0.5 || q.y < -0.1 || q.y > 1.0) return 0;
                q.x *= face;
                float d = length(q - float2(0.0, 0.78)) - 0.13;
                d = min(d, SrSeg(q, float2(0.0, 0.66), float2(-0.02, 0.35)) - 0.1);                // torso
                d = min(d, SrSeg(q, float2(-0.02, 0.33), float2(0.2, 0.32)) - 0.06);               // thigh
                d = min(d, SrSeg(q, float2(0.2, 0.32), float2(0.22, 0.02)) - 0.05);                // shin
                float2 hand = lerp(float2(0.34, 0.5), float2(0.12, 0.76), bite);
                d = min(d, SrSeg(q, float2(0.03, 0.62), hand) - 0.04);                              // arm
                float tank = SrBox(q - float2(-0.13, 0.54), float2(0.05, 0.14)) - 0.02;
                half a = SrFill(min(d, tank), aa);
                if (a <= 0.0h) return 0;
                half3 c = NlHex(26, 30, 40);
                c = lerp(c, NlHex(250, 200, 60), SrFill(tank, aa));
                c = lerp(c, NlHex(150, 230, 255), SrFill(SrEllipse(q - float2(0.07, 0.8), float2(0.06, 0.045)), aa));
                return half4(c, a);
            }

            // The giant octopus on its rock (q in octopus heights, the rock's foot at 0); its last arm creeps toward `plate`.
            half4 Octopus(float2 q, float t, float2 plate, float aa)
            {
                if (q.x < -0.8 || q.x > 1.05 || q.y < -0.12 || q.y > 0.95) return 0;
                half4 o = 0;
                // the rock it sits on
                float rock = SrEllipse(q - float2(0.0, 0.02), float2(0.36, 0.14)) + 0.02 * SrNoise2(q * 30.0);
                half3 rc = UwStone(NlHex(40, 62, 84), q * 20.0);
                rc = lerp(rc, UwCoral(floor(q.x * 14.0) * 0.37), (half)step(0.07, q.y + 0.03 * SrNoise2(q * 40.0)) * (half)step(0.6, SrNoise2(q * 36.0)));
                o = Put(o, rc, SrFill(rock, aa));
                // eight arms, each curling on its own beat; the last one reaches for the divers' plate
                float arms = 1e3;
                float2 base = float2(0.0, 0.22);
                [unroll] for (int i = 0; i < 8; i++)
                {
                    float fi = (float)i;
                    float a0 = lerp(-2.85, -0.3, fi / 7.0) + (i == 7 ? 0.9 : 0.0);
                    float2 pp = base + 0.11 * float2(cos(a0), sin(a0));
                    float dir = a0;
                    float side = fmod(fi, 2.0) < 0.5 ? 1.0 : -1.0;
                    float reach = 0.5 + 0.5 * sin(t * 0.22);
                    [unroll] for (int k = 0; k < 6; k++)
                    {
                        float fk = (float)k;
                        float curl = side * (0.18 + 0.2 * fk / 5.0) * (1.0 + 0.6 * sin(t * 0.55 + fi * 1.3 + fk * 0.5));
                        float seg = 0.095 * (1.0 - fk * 0.09);
                        if (i == 7)
                        {
                            float2 to = plate - pp;
                            curl = (atan2(to.y, to.x) - dir) * 0.45 + 0.12 * sin(t * 1.1 + fk);
                            seg *= lerp(0.75, 1.35, reach);
                        }
                        dir += curl;
                        float2 np = pp + seg * float2(cos(dir), sin(dir));
                        arms = min(arms, SrSeg(q, pp, np) - 0.05 * (1.0 - fk / 6.6));
                        pp = np;
                    }
                }
                float mantle = SrEllipse(SrRot(q - float2(0.03, 0.44), 0.35), float2(0.19, 0.25));
                float body = min(arms, mantle);
                half a = SrFill(body, aa);
                if (a > 0.0h)
                {
                    half3 orange = NlHex(232, 98, 44), light = NlHex(255, 168, 92), shade = NlHex(150, 46, 30);
                    half3 c = lerp(shade, orange, (half)smoothstep(-0.05, 0.12, q.x * 0.3 + q.y * 0.6 - 0.12));
                    c = lerp(c, light, (half)step(0.74, SrNoise2(q * 24.0)));                               // spots
                    c = lerp(c, NlHex(90, 190, 190), (half)step(0.88, SrNoise2(q * 31.0 + 5.0)) * (half)step(mantle, 0.0));
                    half suck = SrFill(length(frac(q * 30.0) - 0.5) - 0.22, aa * 30.0) * (half)step(0.0, -arms) * (half)step(0.0, mantle) * (half)step(0.5, SrNoise2(q * 9.0));
                    c = lerp(c, NlHex(250, 226, 196), suck);                                                // suckers
                    float2 eq = q - float2(0.12, 0.38);
                    float blink = smoothstep(0.95, 1.0, sin(t * 0.7));
                    float eye = SrEllipse(eq, float2(0.05, 0.045 * (1.0 - 0.9 * blink)));
                    c = lerp(c, NlHex(60, 20, 14), SrFill(eye - 0.012, aa));
                    c = lerp(c, NlHex(255, 214, 120), SrFill(eye, aa));
                    c = lerp(c, NlHex(20, 14, 12), SrFill(SrBox(eq - float2(0.004, 0.0), float2(0.026, 0.008 * (1.0 - blink))), aa));
                    o = Put(o, c, a);
                }
                return o;
            }

            // The lunch: a sunken table, two divers eating, a fish on the plate (q in octopus heights, table centre at 0).
            half4 Lunch(float2 q, float t, float aa)
            {
                if (abs(q.x) > 0.3 || q.y < -0.02 || q.y > 0.4) return 0;
                half4 o = 0;
                float table = min(SrBox(q - float2(0.0, 0.11), float2(0.1, 0.008)), SrBox(q - float2(0.0, 0.055), float2(0.012, 0.055)));
                o = Put(o, NlHex(110, 84, 64), SrFill(table, aa));
                float fish = SrEllipse(q - float2(0.0, 0.128), float2(0.035, 0.011));
                o = Put(o, NlHex(255, 150, 60), SrFill(fish, aa));
                half4 a = Diner((q - float2(-0.17, 0.0)) / 0.22, 0.5 + 0.5 * sin(t * 1.3), 1.0, aa / 0.22);
                o = Put(o, a.rgb, a.a);
                half4 b = Diner((q - float2(0.17, 0.0)) / 0.22, 0.5 + 0.5 * sin(t * 1.1 + 2.0), -1.0, aa / 0.22);
                o = Put(o, b.rgb, b.a);
                return o;
            }

            // Rising bubbles from a point (q relative to it, in screen heights).
            half Bubbles(float2 q, float t, float seed, float aa)
            {
                if (abs(q.x) > 0.02 || q.y < 0.0 || q.y > 0.22) return 0;
                half b = 0;
                [unroll] for (int k = 0; k < 4; k++)
                {
                    float ph = frac(t * 0.12 + k * 0.25 + seed);
                    float2 c = float2(0.006 * sin(ph * 12.0 + k), ph * 0.22);
                    float r = 0.0018 + 0.0022 * ph;
                    b = max(b, SrLine(length(q - c) - r, 0.0006, aa) * (half)(1.0 - ph));
                }
                return b;
            }

            // A sunken ship on its side and a manta gliding over it (q in ship lengths, hull centre at 0).
            half4 Wreck(float2 q, float t, float aa)
            {
                if (abs(q.x) > 0.9 || q.y < -0.2 || q.y > 0.7) return 0;
                half4 o = 0;
                float2 h = SrRot(q, 0.12);
                float hull = min(SrBox(h - float2(-0.05, 0.0), float2(0.36, 0.07)), UwTri(h, float2(0.3, 0.07), float2(0.52, 0.09), float2(0.3, -0.07)));
                hull = max(hull, -(SrEllipse(h - float2(-0.1, 0.1), float2(0.12, 0.06))));        // a hole in the deck
                float mast = SrSeg(h, float2(-0.05, 0.07), float2(-0.1, 0.34)) - 0.008;
                float mast2 = SrSeg(h, float2(0.15, 0.07), float2(0.26, 0.22)) - 0.007;
                float ship = min(hull, min(mast, mast2));
                half3 wood = UwStone(NlHex(70, 58, 56), h * 30.0);
                wood = lerp(wood, UwWeed(h * 9.0, 0.4h), (half)step(0.6, SrNoise2(h * 16.0)));
                float port = length(frac(float2(h.x * 14.0, 0.5)) - 0.5);
                wood = lerp(wood, NlHex(255, 200, 110), SrFill(port - 0.2, aa * 14.0) * (half)step(abs(h.y + 0.01), 0.018) * (half)step(h.x, 0.25) * 0.8h);
                o = Put(o, wood, SrFill(ship, aa));
                // the manta, wings beating slowly
                float mx = frac(t * 0.006) * 1.6 - 0.8;
                float2 m = q - float2(mx, 0.45 + 0.03 * sin(t * 0.3));
                float flap = sin(t * 1.2) * 0.04;
                float manta = min(SrEllipse(m, float2(0.06, 0.03)), min(UwTri(m, float2(0.04, 0.0), float2(-0.06, 0.16 + flap), float2(-0.04, 0.0)), UwTri(m, float2(0.04, 0.0), float2(-0.06, -0.16 - flap), float2(-0.04, 0.0))));
                manta = min(manta, SrSeg(m, float2(-0.05, 0.0), float2(-0.2, 0.01 * sin(t))) - 0.004);
                half fade = (half)(1.0 - smoothstep(0.6, 0.8, abs(mx)));
                o = Put(o, lerp(NlHex(40, 52, 70), NlHex(90, 120, 140), (half)step(0.0, m.y)), SrFill(manta, aa) * fade);
                return o;
            }

            half Snow(float2 p, float t, float scale, float aa)
            {
                float2 g = (p + float2(sin(t * 0.05 + p.y * 3.0) * 0.01, t * 0.006)) * scale;
                float2 gi = floor(g);
                float h = PixHash2(gi + 31.0);
                float2 gq = (frac(g) - 0.5 - (float2(PixHash2(gi + 1.7), PixHash2(gi + 6.1)) - 0.5) * 0.6) / scale;
                return SrFill(length(gq) - 0.0007 * (0.6 + h), aa) * (h > 0.94 ? 1.0h : 0.0h);
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float level;
                half amt = NlAt(i.uv, level);
                if (amt < 0.001h || abs(level - UwLevel) > 0.5) return half4(0, 0, 0, 0);
                float A = _ScreenParams.x / max(_ScreenParams.y, 1.0);
                float t = _NlBackdrop.y;
                float2 p = float2((i.uv.x - 0.5) * A, i.uv.y);
                float pan = (_NlBackdrop.x + _NlBackdrop.z) * A;
                float lift = _NlBackdrop.w * 0.15;
                float aa = max(fwidth(p.y), 1e-5) * 1.2;

                half3 c = Water(p.y);

                // the surface: a bright rippling ceiling at the very top, the sun's glow through it
                float Xs = p.x + pan * 0.2;
                float rip = SrNoise2(float2(Xs * 40.0 + t * 0.15, p.y * 8.0 - t * 0.1)) * 0.6 + SrNoise2(float2(Xs * 90.0 - t * 0.2, t * 0.08)) * 0.4;
                half surf = (half)smoothstep(0.9, 1.0, p.y + rip * 0.05);
                c = lerp(c, NlHex(120, 210, 220), surf * 0.55h);
                c += NlHex(200, 250, 255) * (half)(pow(saturate(1.0 - length((p - float2(-0.12, 1.08)) * float2(0.9, 1.6))), 3.0) * 0.35);

                // shafts of light falling through it, slanted, slowly breathing
                float s = Xs + (1.0 - p.y) * 0.3;
                float ray = SrNoise2(float2(s * 26.0, t * 0.05)) * SrNoise2(float2(s * 9.0 + 4.0, t * 0.03 + 2.0));
                c += NlHex(110, 220, 240) * (half)(pow(ray, 2.5) * 0.5 * smoothstep(0.05, 0.95, p.y));

                // far: giant kelp trunks and canyon walls, almost lost in the blue
                {
                    float X = p.x + pan * 0.3 + 11.0;
                    float w = 0.075;
                    float ci = floor(X / w);
                    float h = PixHash2(float2(ci, 3.0)), h2 = PixHash2(float2(ci, 8.0));
                    float top = 0.55 + 0.45 * h2;
                    float sway = sin(t * 0.35 + p.y * 4.0 + h * 6.0) * 0.012 * p.y;
                    float cx = (ci + 0.5 + (h - 0.5) * 0.5) * w + sway;
                    float trunk = abs(X - cx) - (0.004 + 0.006 * h) * (1.2 - p.y * 0.5);
                    float li = floor(p.y / 0.035);
                    float side = fmod(li, 2.0) < 0.5 ? 1.0 : -1.0;
                    float2 lq = SrRot(float2(X - cx - side * 0.014, p.y - (li + 0.5) * 0.035), side * 0.9);
                    float leaf = SrEllipse(lq, float2(0.016, 0.006));
                    float kelp = min(trunk, leaf);
                    kelp = max(kelp, p.y - top);
                    half kc = SrFill(kelp, aa) * (h > 0.4 ? 1.0h : 0.0h);
                    half3 col = lerp(NlHex(12, 52, 64), NlHex(30, 96, 92), (half)saturate(p.y));
                    c = lerp(c, lerp(col, Water(p.y), 0.55h), kc);
                    // the canyon walls: a dark cliff rising every few screens
                    float cl = SrFbm(float2(X * 2.0, p.y * 3.0)) * 0.12 + abs(frac(X * 0.18) - 0.5) * 1.6 - 0.62;
                    half3 cw = UwStone(lerp(NlHex(8, 30, 48), NlHex(18, 58, 78), (half)p.y), float2(X, p.y) * 60.0);
                    // coral crusting the cliff faces and their edges (the reference's coral canyon), lost into the blue with height
                    float cn = SrNoise2(float2(X * 60.0, p.y * 70.0)) * 0.6 + SrNoise2(float2(X * 150.0, p.y * 170.0)) * 0.4;
                    half edgeBand = (half)smoothstep(-0.09, -0.01, cl);
                    half3 cc = UwCoral(floor(SrNoise2(float2(X * 9.0, p.y * 7.0)) * 7.0) / 7.0 + 0.03) * 0.75h;
                    cw = lerp(cw, cc, (half)step(0.62 - edgeBand * 0.22, cn) * (half)(1.0 - smoothstep(0.35, 0.8, p.y)));
                    c = lerp(c, lerp(cw, Water(p.y), 0.4h), SrFill(cl, aa) * (half)step(0.0, 0.85 - p.y + cl * 0.3));
                }

                // stories, far away: hazy and small
                half4 st = 0;
                {
                    float X = p.x + pan * 0.45 + 5.0;
                    const float W = 0.9;
                    float ci = floor(X / W);
                    float lx = X - (ci + 0.5) * W;
                    float kind = fmod(abs(ci), 3.0);
                    float ph = PixHash2(float2(ci, 2.0));
                    if (kind < 0.5)
                    {
                        // the hunt: a shark gliding slowly, two divers following with spear guns
                        float gx = frac(t * 0.004 + ph) * W * 1.1 - W * 0.55;
                        float gy = 0.52 + 0.12 * ph + 0.02 * sin(t * 0.2 + ph * 6.0) - lift * 0.1;
                        half edgeFade = (half)(1.0 - smoothstep(W * 0.3, W * 0.45, abs(gx)));
                        half4 sh = Shark((float2(lx, p.y) - float2(gx, gy)) / 0.13, t, aa / 0.13);
                        st = Put(st, sh.rgb, sh.a * edgeFade);
                        float2 d1 = float2(gx - 0.17, gy + 0.025), d2 = float2(gx - 0.25, gy - 0.03);
                        half4 a1 = Diver((float2(lx, p.y) - d1) / 0.055, t * 2.2, true, aa / 0.055);
                        half4 a2 = Diver((float2(lx, p.y) - d2) / 0.05, t * 2.0 + 1.3, true, aa / 0.05);
                        st = Put(st, a1.rgb, a1.a * edgeFade);
                        st = Put(st, a2.rgb, a2.a * edgeFade);
                        half bb = max(Bubbles(float2(lx, p.y) - d1 - float2(0.025, 0.004), t, 0.1, aa), Bubbles(float2(lx, p.y) - d2 - float2(0.022, 0.004), t, 0.6, aa));
                        st = Put(st, NlHex(190, 240, 255), bb * 0.8h * edgeFade);
                    }
                    else if (kind < 1.5)
                    {
                        // the octopus and the lunch it is after
                        float S = 0.2;
                        float2 oc = float2(-0.1 + (ph - 0.5) * 0.1, 0.2 + 0.08 * ph - lift * 0.1);
                        float2 lunch = oc + float2(0.17, 0.0);
                        half4 oct = Octopus((float2(lx, p.y) - oc) / S, t, (lunch - oc) / S + float2(0.0, 0.13), aa / S);
                        half4 ln = Lunch((float2(lx, p.y) - lunch) / S, t, aa / S);
                        st = Put(st, ln.rgb, ln.a);
                        st = Put(st, oct.rgb, oct.a);
                        half bb = max(Bubbles(float2(lx, p.y) - lunch - float2(-0.03, 0.04), t, 0.3, aa), Bubbles(float2(lx, p.y) - lunch - float2(0.035, 0.04), t, 0.8, aa));
                        st = Put(st, NlHex(190, 240, 255), bb * 0.8h);
                    }
                    else
                    {
                        float2 wc = float2(0.05 + (ph - 0.5) * 0.2, 0.17 - lift * 0.1);
                        half4 wr = Wreck((float2(lx, p.y) - wc) / 0.3, t, aa / 0.3);
                        st = Put(st, wr.rgb, wr.a);
                    }
                    // schools of orange fish turning together (any stretch)
                    float fc = floor(X / 0.6);
                    float fh = PixHash2(float2(fc, 13.0));
                    float2 fcen = float2((fc + 0.5) * 0.6 + sin(t * 0.06 + fh * 6.0) * 0.16, 0.42 + 0.3 * fh + 0.04 * cos(t * 0.05 + fh * 3.0));
                    float2 fq = float2(X, p.y) - fcen;
                    float head = cos(t * 0.06 + fh * 6.0) > 0.0 ? 1.0 : -1.0;
                    if (abs(fq.x) < 0.1 && abs(fq.y) < 0.06 && fh > 0.3)
                    {
                        float2 g = fq * 110.0;
                        float2 gi = floor(g);
                        float gh = PixHash2(gi + fc * 7.0);
                        float2 gq = (frac(g) - 0.5 - (float2(PixHash2(gi + 2.3), PixHash2(gi + 5.9)) - 0.5) * 0.5) / 110.0;
                        float inSchool = SrEllipse(fq, float2(0.085, 0.045)) + 0.02 * SrNoise2(fq * 40.0 + t * 0.2);
                        float fish = min(SrEllipse(gq, float2(0.0026, 0.0012)), UwTri(gq * float2(head, 1.0), float2(-0.002, 0.0), float2(-0.0042, 0.0014), float2(-0.0042, -0.0014)));
                        st = Put(st, lerp(NlHex(255, 130, 50), NlHex(255, 190, 90), (half)gh), SrFill(fish, aa) * (gh > 0.45 ? 1.0h : 0.0h) * SrFill(inSchool, 0.01));
                    }
                }
                c = lerp(c, lerp(st.rgb, Water(p.y), (half)_Calm.w), st.a);

                // the reef ridge along the bottom: dark rock crowned with lacy coral in every colour (dimmed)
                {
                    float X = p.x + pan * 0.85 + 2.0;
                    float hr = 0.06 + 0.07 * SrFbm(float2(X * 5.0, 1.0)) + 0.012 * sin(X * 60.0);
                    half3 rock = UwStone(lerp(NlHex(6, 20, 34), NlHex(16, 44, 64), (half)saturate(p.y / hr)), float2(X, p.y) * 80.0);
                    c = lerp(c, rock, SrFill(p.y - hr, aa));
                    // coral bushes on the ridge: cauliflower heads (three round lobes) and small branching coral, one colour each
                    float w = 0.045;
                    float ci = floor(X / w);
                    float h = PixHash2(float2(ci, 21.0));
                    float bx = (ci + 0.5) * w + (PixHash2(float2(ci, 4.0)) - 0.5) * w * 0.3;
                    float by = 0.06 + 0.07 * SrFbm(float2(bx * 5.0, 1.0)) + 0.012 * sin(bx * 60.0) - 0.004;
                    float2 fq = float2(X - bx, p.y - by);
                    if (h > 0.28 && fq.y > -0.01 && fq.y < 0.05 && abs(fq.x) < w * 0.5)
                    {
                        float r = 0.008 + 0.009 * PixHash2(float2(ci, 9.0));
                        float sw = sin(t * 0.5 + h * 9.0) * 0.0015 * saturate(fq.y / r);
                        float2 q2 = float2(fq.x - sw, fq.y);
                        float d;
                        if (h > 0.6)
                            d = min(min(length(q2 - float2(0.0, r * 1.1)) - r, length(q2 - float2(-r * 0.9, r * 0.6)) - r * 0.8), length(q2 - float2(r * 0.9, r * 0.55)) - r * 0.75);
                        else
                        {
                            float br = SrSeg(q2, float2(0.0, 0.0), float2(0.0, r * 2.2)) - r * 0.16;
                            br = min(br, SrSeg(q2, float2(0.0, r * 0.8), float2(-r * 1.1, r * 1.9)) - r * 0.13);
                            br = min(br, SrSeg(q2, float2(0.0, r * 1.2), float2(r * 1.0, r * 2.3)) - r * 0.13);
                            br = min(br, SrSeg(q2, float2(-r * 0.6, r * 1.4), float2(-r * 0.4, r * 2.4)) - r * 0.1);
                            d = br;
                        }
                        half3 cc = UwCoral(h * 4.1) * (half)(0.42 + 0.3 * saturate(q2.y / (r * 2.2)));
                        cc = lerp(cc, cc * 0.7h, SrFill(length(frac(q2 / (r * 0.35)) - 0.5) - 0.2, 0.1) * 0.4h);
                        c = lerp(c, cc, SrFill(d, aa));
                    }
                }

                // marine snow
                c = lerp(c, NlHex(200, 232, 240), max(Snow(p, t, 70.0, aa), Snow(p + 3.1, t * 1.4, 40.0, aa)) * 0.25h);

                // calm: a little less colour and contrast round the runner, toward the mid water
                float2 dd = (i.uv - _NlEye.xy) * float2(A, 1.0);
                half nearR = (half)(1.0 - smoothstep(0.08, 0.36, length(dd)));
                half l = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                c = lerp(c, l.xxx, (half)_Calm.z * (0.5h + 0.5h * nearR));
                c = lerp(c, Water(i.uv.y) * 0.9h, saturate((half)_Calm.x + (half)_Calm.y * nearR));
                return half4(c * amt, amt);
            }
            ENDHLSL
        }
    }
}
