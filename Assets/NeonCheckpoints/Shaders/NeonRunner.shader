// Levels 11-17 (3.12): the runner (eye block) while a neon level is in force - NeonLevelsController swaps it in for
// DepthCues37/TotemPlayer and puts the original back. Same block, eye socket, shading and contact rim; the faces carry
// the design of the runner level (_NlLook.z). Gold / yellow body throughout (the good colour of the game).
Shader "NeonCheckpoints/Runner"
{
    Properties
    {
        [IntRange] _BlockIndex ("Design (1 eye block, 0 plain part)", Range(0, 1)) = 1

        [Header(Colours)]
        _BaseColor ("Block Colour", Color) = (0.96, 0.77, 0.18, 1)
        _LineColor ("Line Colour", Color) = (0.8, 0.8, 0.95, 1)
        _AccentColor ("Band / Rivet Colour", Color) = (1, 0.55, 0.2, 1)
        _EyeColor ("Eye White", Color) = (1, 1, 1, 1)
        _PupilColor ("Pupil", Color) = (0.55, 0.08, 0.4, 1)

        [Header(Face Shading (linear multipliers))]
        _Brightness ("Brightness", Range(0.2, 1.5)) = 1
        _TopShade ("Faces pointing up", Range(0, 1.5)) = 1
        _LitShade ("Lit side", Range(0, 1)) = 0.58
        _ShadeShade ("Shade side", Range(0, 1)) = 0.36
        _BottomShade ("Faces pointing down", Range(0, 1)) = 0.2
        _TopSharpness ("Top / side sharpness", Range(1, 16)) = 8

        [Header(Shapes)]
        _LineWidth ("Line Width", Range(0.02, 0.2)) = 0.08
        _EdgeBand ("Head Band (top of every side face)", Range(0, 0.25)) = 0.09
        _EyeRadius ("Eye Socket Radius", Range(0.1, 0.45)) = 0.34
        _RivetRadius ("Rivet Radius", Range(0.1, 0.45)) = 0.24
        [HideInInspector] _EyeFace ("Eye face (object normal, set by PlayerTotem)", Vector) = (0, 0, 1, 0)

        [Header(Depth)]
        _CircleShadow ("Circle Contact Shadow", Range(0, 1)) = 0.55
        _CircleShadowWidth ("Circle Shadow Width", Range(0.005, 0.2)) = 0.07
        _CircleShadowDrop ("Circle Shadow Drop", Range(0, 0.15)) = 0.04
        _EdgeDarken ("Dark Outline On Cube Edges", Range(0, 1)) = 0.35

        [Header(Glow)]
        _GlowWhite ("Glow (warm-white lift on the faces, not the outline)", Range(0, 0.6)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"
        #include "Assets/ApocalypseCheckpoint/Shaders/ApCommon.hlsl"
        #include "Assets/LanternPeaksCheckpoint/Shaders/LpCommon.hlsl"
        #include "Assets/VerdantSpiresCheckpoint/Shaders/VsCommon.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _BlockIndex;
            half4 _BaseColor, _LineColor, _AccentColor, _EyeColor, _PupilColor;
            half _Brightness, _TopShade, _LitShade, _ShadeShade, _BottomShade, _TopSharpness;
            float _LineWidth, _EdgeBand, _EyeRadius, _RivetRadius;
            half _CircleShadow;
            float _CircleShadowWidth, _CircleShadowDrop;
            half _EdgeDarken;
            half _GlowWhite;
            float4 _EyeFace;
        CBUFFER_END

        // DepthCueController globals (zero when nothing drives them).
        float4 _DCFace2;     // w = runner rim strength
        float4 _DCRunnerP;   // xyz point on the ridden face, w contact strength
        float4 _DCRunnerN;   // xyz ridden face normal
        float4 _DCContact;   // rgb contact colour (linear)
        float4 _DCPlayer;    // x = +1 the camera's right side is the lit one, -1 the left
        ENDHLSL

        Pass
        {
            Name "Unlit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 local      : TEXCOORD0;   // object position, -0.5..0.5 on the unit cube
                float3 normalOS   : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                float3 positionWS : TEXCOORD3;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                VertexPositionInputs p = GetVertexPositionInputs(v.positionOS.xyz);
                o.positionCS = p.positionCS;
                o.positionWS = p.positionWS;
                o.local = v.positionOS.xyz;
                o.normalOS = v.normalOS;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            float sdCircle(float2 p, float2 c, float r) { return length(p - c) - r; }
            float sdSegment(float2 p, float2 a, float2 b)
            {
                float2 pa = p - a, ba = b - a;
                float h = saturate(dot(pa, ba) / dot(ba, ba));
                return length(pa - ba * h);
            }
            float sdPath(float2 p, float2 a, float2 b, float2 c) { return min(sdSegment(p, a, b), sdSegment(p, b, c)); }
            float Fill(float d) { float w = max(fwidth(d), 1e-5); return saturate(0.5 - d / w); }
            float Stroke(float d) { return Fill(d - _LineWidth * 0.5); }

            half3 ContactShadow(float2 uv, float2 c, float r, half3 col)
            {
                float d = sdCircle(uv, c + float2(0, -_CircleShadowDrop), r);
                return col * (1.0 - _CircleShadow * (1.0 - smoothstep(0.0, _CircleShadowWidth, d)));
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 no = i.normalOS;
                float3 ao = abs(no);
                float3 d = i.local;
                half3 col = _BaseColor.rgb;
                bool designs = _BlockIndex > 0.5;

                bool eyeFace = dot(no, _EyeFace.xyz) > 0.7;
                if (designs && eyeFace)
                {
                    // The eye socket on whichever face PlayerTotem turned the eye to (the 3D discs sit on it).
                    float3 eu = abs(_EyeFace.y) > 0.7 ? float3(0, 0, 1) : float3(0, 1, 0);
                    float3 er = normalize(cross(eu, no));
                    float2 uv = float2(dot(d, er), dot(d, eu)) + 0.5;
                    col = ContactShadow(uv, float2(0.5, 0.5), _EyeRadius, col);
                    col = lerp(col, _EyeColor.rgb, Fill(sdCircle(uv, float2(0.5, 0.5), _EyeRadius)));
                    if (ao.y < 0.7 && _EdgeBand > 0) col = lerp(col, _AccentColor.rgb, Fill((1.0 - _EdgeBand) - (d.y + 0.5)));
                }
                else if (designs)
                {
                    // Levels 11-17: one design per level (_NlLook.z = the runner's level). The body stays warm gold/yellow.
                    int L = (int)(_NlLook.z + 0.5);
                    float t = _NlBackdrop.y;
                    float aa = max(fwidth(d.x) + fwidth(d.y) + fwidth(d.z), 1e-4);
                    float2 p;
                    bool topF = ao.y > 0.7 && no.y > 0;
                    if (ao.y > 0.7) p = d.xz;
                    else { float3 right = normalize(cross(no, float3(0, 1, 0))); p = float2(dot(d, right), d.y); }
                    half3 e = 0;
                    if (L == 1)
                    {
                        // ghost lantern: pale glowing yellow-green, a little sheet ghost on every side, ectoplasm swirl on top
                        col = half3(0.85h, 0.95h, 0.45h);
                        if (topF) { float a = atan2(p.y, p.x) + length(p) * 9.0 - t * 2.0; e += half3(0.3h, 1.0h, 0.4h) * SrLine(sin(a * 2.0) * 0.1, 0.02, aa) * 0.6h; }
                        else
                        {
                            float2 q = (p - float2(0.0, -0.02 + 0.03 * sin(t * 3.0))) / 0.16;
                            float body = min(length(q - float2(0, 0.4)) - 0.8, SrBox(q - float2(0, -0.4), float2(0.8 + 0.12 * sin(q.y * 7.0 + t * 6.0), 0.8)));
                            half g = SrFill(body * 0.16, aa);
                            col = lerp(col, half3(0.97h, 1.0h, 0.92h), g);
                            half eyes = SrFill(min(SrEllipse(q - float2(-0.3, 0.5), float2(0.13, 0.22)), SrEllipse(q - float2(0.3, 0.5), float2(0.13, 0.22))) * 0.16, aa);
                            col = lerp(col, half3(0.15h, 0.2h, 0.12h), eyes * g);
                        }
                    }
                    else if (L == 2)
                    {
                        // knitted winter: gold wool, zig-zag fair-isle band, snowflake, a snow cap on top
                        col = half3(0.98h, 0.72h, 0.12h);
                        if (topF) col = lerp(col, half3(0.95h, 0.97h, 1.0h), SrFill(length(p) - 0.36 - 0.05 * sin(atan2(p.y, p.x) * 7.0), aa));
                        else
                        {
                            float zz = abs(frac(p.x * 6.0) - 0.5) * 0.15;
                            col = lerp(col, half3(0.85h, 0.15h, 0.2h), SrFill(abs(p.y + 0.25 - zz) - 0.05, aa));
                            float2 sq = p - float2(0.0, 0.12);
                            float a = atan2(sq.y, sq.x);
                            float arms = abs(sin(a * 3.0)) * length(sq);
                            col = lerp(col, half3(1.0h, 1.0h, 1.0h), SrLine(arms, 0.012, aa) * (half)step(length(sq), 0.17));
                            col = lerp(col, half3(0.95h, 0.97h, 1.0h), SrFill(0.4 - p.y + 0.02 * sin(p.x * 30.0), aa));
                            col *= 0.94h + 0.1h * (half)step(0.5, frac(p.y * 40.0 + abs(frac(p.x * 20.0) - 0.5)));
                        }
                    }
                    else if (L == 3)
                    {
                        // neon courier: gold with teal circuit lines and a red neon hanzi
                        col = half3(0.95h, 0.78h, 0.2h);
                        float2 g = frac(p * 5.0) - 0.5;
                        e += half3(0.1h, 1.0h, 0.9h) * SrLine(min(abs(g.x), abs(g.y)) / 5.0, 0.006, aa) * (half)step(0.5, NlHash(floor(p * 5.0) + no.xz)) * 1.2h;
                        if (!topF) { half hz = NlHanzi(p / 0.5 + 0.5, 3.0 + no.x * 2.0 + no.z, 0.07, 0.04); col = lerp(col, half3(0.3h, 0.02h, 0.05h), hz); e += half3(1.0h, 0.2h, 0.25h) * hz * 2.0h; }
                    }
                    else if (L == 4)
                    {
                        // 8-bit hero: chunky pixels, a pixel invader on the sides, cyan trim on top
                        col = half3(1.0h, 0.85h, 0.1h);
                        float2 px = floor((p + 0.5) * 8.0);
                        if (!topF)
                        {
                            float2 iq = px - float2(0.0, 2.0);
                            int row = clamp((int)iq.y, 0, 3), bitI = clamp((int)iq.x, 0, 7);
                            int rowBits = row == 0 ? 0x5A : row == 1 ? 0xDB : row == 2 ? 0x7E : 0x24;
                            half on = (half)((iq.x >= 0.0 && iq.x < 8.0 && iq.y >= 0.0 && iq.y < 4.0) ? ((rowBits >> (7 - bitI)) & 1) : 0);
                            col = lerp(col, half3(0.9h, 0.15h, 0.75h), on);
                        }
                        col = lerp(col, half3(0.2h, 0.9h, 1.0h), (half)(px.x < 1.0 || px.x > 6.0 || px.y < 1.0 || px.y > 6.0) * (topF ? 1.0h : 0.0h));
                        col *= 0.92h + 0.08h * (half)fmod(px.x + px.y, 2.0);
                    }
                    else if (L == 5)
                    {
                        // retro rocket pod: brass gold, teal portholes, red band
                        col = half3(0.92h, 0.7h, 0.22h);
                        if (topF) { col = lerp(col, half3(0.1h, 0.55h, 0.55h), SrFill(length(p) - 0.22, aa)); e += half3(0.3h, 1.0h, 0.9h) * SrFill(length(p - 0.06) - 0.06, aa); }
                        else
                        {
                            float r = length(p - float2(0.0, 0.05));
                            col = lerp(col, half3(0.95h, 0.85h, 0.5h), SrLine(r - 0.2, 0.03, aa));
                            col = lerp(col, half3(0.06h, 0.3h, 0.36h), SrFill(r - 0.17, aa));
                            e += half3(0.3h, 1.0h, 0.85h) * SrFill(length(p - float2(0.05, 0.1)) - 0.05, aa);
                            col = lerp(col, half3(0.85h, 0.12h, 0.1h), SrFill(abs(p.y + 0.33) - 0.05, aa));
                        }
                    }
                    else if (L == 6)
                    {
                        // wanderer: gold with a green cloak hem and a leaf
                        col = half3(0.98h, 0.8h, 0.25h);
                        if (!topF)
                        {
                            col = lerp(col, half3(0.15h, 0.45h, 0.2h), SrFill(p.y + 0.18 + 0.04 * sin(p.x * 20.0), aa));
                            float2 lq = SrRot(p - float2(0.0, 0.12), 0.6);
                            float leaf = SrEllipse(lq, float2(0.16, 0.08));
                            col = lerp(col, half3(0.3h, 0.7h, 0.2h), SrFill(leaf, aa));
                            col = lerp(col, half3(0.1h, 0.35h, 0.1h), SrLine(lq.y, 0.008, aa) * SrFill(leaf, aa));
                        }
                        else col = lerp(col, half3(0.35h, 0.7h, 0.25h), SrFill(length(p) - 0.3, aa) * 0.4h);
                    }
                    else if (L == 8)
                    {
                        // ronin (level 16 finale): gold with a white hachimaki headband, its red sun, and a hinomaru disc
                        col = half3(0.98h, 0.78h, 0.2h);
                        half3 sunRed = half3(0.8h, 0.04h, 0.06h);
                        if (!topF)
                        {
                            half band = SrFill(abs(p.y - 0.27) - 0.075, aa);
                            col = lerp(col, half3(0.95h, 0.93h, 0.88h), band);
                            col = lerp(col, sunRed, SrFill(length(p - float2(0.0, 0.27)) - 0.05, aa) * band);
                            col = lerp(col, half3(0.05h, 0.03h, 0.04h), SrLine(abs(p.y - 0.27) - 0.075, 0.008, aa));
                            col = lerp(col, sunRed, SrFill(length(p - float2(0.0, -0.13)) - 0.14, aa));
                            e += half3(1.0h, 0.15h, 0.1h) * SrFill(length(p - float2(0.0, -0.13)) - 0.14, aa) * (half)(0.15 + 0.1 * sin(t * 3.0));
                        }
                        else col = lerp(col, sunRed, SrFill(length(p) - 0.17, aa));
                    }
                    else if (L == 9)
                    {
                        // moon-viewer (level 17 Tsukiyo): gold with a white kitsune festival mask, red markings; a little moon on top
                        col = half3(0.98h, 0.8h, 0.24h);
                        if (!topF)
                        {
                            float2 q = p - float2(0.0, 0.0);
                            float mask = SrEllipse(q, float2(0.26, 0.22));
                            mask = min(mask, SrSeg(q, float2(-0.17, 0.1), float2(-0.25, 0.33)) - 0.06);
                            mask = min(mask, SrSeg(q, float2(0.17, 0.1), float2(0.25, 0.33)) - 0.06);
                            half m = SrFill(mask, aa);
                            half3 kRed = half3(0.82h, 0.07h, 0.07h);
                            col = lerp(col, half3(0.97h, 0.95h, 0.9h), m);
                            col = lerp(col, half3(0.08h, 0.05h, 0.06h), SrLine(mask, 0.012, aa));
                            float eyes = min(SrSeg(q, float2(-0.17, 0.07), float2(-0.06, 0.02)), SrSeg(q, float2(0.17, 0.07), float2(0.06, 0.02)));
                            col = lerp(col, kRed, SrLine(eyes, 0.024, aa) * m);
                            col = lerp(col, kRed, SrFill(length(q - float2(0.0, -0.11)) - 0.035, aa) * m);
                            col = lerp(col, kRed, SrFill(SrSeg(q, float2(0.0, 0.2), float2(0.0, 0.11)) - 0.02, aa) * m);
                        }
                        else
                        {
                            half moon = SrFill(length(p) - 0.18, aa);
                            col = lerp(col, half3(1.0h, 0.97h, 0.86h), moon);
                            e += half3(1.0h, 0.9h, 0.6h) * moon * 0.25h;
                        }
                    }
                    else if (L == 13)
                    {
                        // netrunner (Cyber City): bright gold with a black visor band on every side, a cyan scanner light
                        // sweeping across it, and glowing circuit traces on top
                        col = half3(1.0h, 0.78h, 0.2h);
                        if (topF)
                        {
                            float tr = min(min(abs(p.x - 0.12), abs(p.y + 0.1)), SrSeg(p, float2(-0.25, 0.25), float2(0.12, 0.25)));
                            half trace = SrLine(tr, 0.022, aa) * (half)step(max(abs(p.x), abs(p.y)), 0.34);
                            col = lerp(col, half3(0.12h, 0.08h, 0.2h), trace);
                            e += half3(0.1h, 0.85h, 1.0h) * trace * (half)(0.5 + 0.5 * sin(t * 3.0 - length(p) * 12.0));
                            col = lerp(col, half3(0.12h, 0.08h, 0.2h), SrFill(length(p - float2(0.12, -0.1)) - 0.07, aa));
                        }
                        else
                        {
                            half band = SrFill(abs(p.y - 0.06) - 0.12, aa);
                            col = lerp(col, half3(0.06h, 0.04h, 0.1h), band);
                            float sx = 0.32 * sin(t * 2.2);
                            half scan = SrFill(length(float2((p.x - sx) * 0.6, p.y - 0.06)) - 0.06, aa) * band;
                            e += half3(0.1h, 0.9h, 1.0h) * (scan * 1.6h + band * (half)(0.12 * exp(-abs(p.x - sx) * 6.0)));
                            col = lerp(col, half3(1.0h, 0.25h, 0.7h), SrLine(p.y + 0.27, 0.018, aa) * 0.9h);
                        }
                    }
                    else if (L == 20)
                    {
                        // drift racer (Smoke Show): warm gold, an M tricolour racing band round its middle (light blue, dark
                        // blue, a thin red), a navy visor with the arena lights sliding across it; a white roundel with a
                        // chequered ring on top
                        col = half3(1.0h, 0.78h, 0.2h);
                        if (topF)
                        {
                            float r = length(p);
                            col = lerp(col, half3(0.97h, 0.97h, 1.0h), SrFill(r - 0.26, aa));
                            float ck = fmod(floor(atan2(p.y, p.x) / 6.2832 * 16.0 + 16.0) + floor(r / 0.05), 2.0);
                            col = lerp(col, ck < 1.0 ? half3(0.05h, 0.08h, 0.18h) : half3(0.97h, 0.97h, 1.0h), SrFill(abs(r - 0.21) - 0.04, aa));
                            col = lerp(col, half3(0.05h, 0.08h, 0.18h), SrLine(r - 0.26, 0.012, aa));
                        }
                        else
                        {
                            // the racing band
                            half3 lb = half3(0.5h, 0.77h, 1.0h), db = half3(0.09h, 0.35h, 0.56h), rd = half3(0.9h, 0.13h, 0.18h);
                            col = lerp(col, lb, SrFill(abs(p.y + 0.2) - 0.05, aa));
                            col = lerp(col, db, SrFill(abs(p.y + 0.3) - 0.05, aa));
                            col = lerp(col, rd, SrFill(abs(p.y + 0.37) - 0.02, aa));
                            // the visor: a rounded navy band, lights sliding across
                            float vz = SrBox(p - float2(0.0, 0.15), float2(0.34, 0.08)) - 0.04;
                            col = lerp(col, half3(0.18h, 0.14h, 0.06h), SrFill(vz - 0.02, aa));
                            half3 vc = lerp(half3(0.04h, 0.07h, 0.18h), half3(0.1h, 0.28h, 0.55h), (half)saturate(0.5 + (p.y - 0.15) * 6.0));
                            col = lerp(col, vc, SrFill(vz, aa));
                            float sl = frac(p.x * 0.8 - t * 0.35);
                            e += half3(0.55h, 0.8h, 1.0h) * SrFill(vz, aa) * SrFill(abs(sl - 0.5) - 0.04, aa * 1.5) * 0.9h;
                        }
                    }
                    else if (L == 21)
                    {
                        // toy brick (Toy Kingdom): glossy gold brick, four studs on top with their highlights, the sides built
                        // of three plates (thin seams) with a little printed star
                        col = half3(1.0h, 0.8h, 0.16h);
                        if (topF)
                        {
                            float2 sq = abs(p) - 0.22;
                            float r = length(sq);
                            col = lerp(col, col * 0.72h, SrFill(length(sq + float2(-0.035, 0.035)) - 0.15, aa));   // stud shadow
                            col = lerp(col, half3(1.0h, 0.86h, 0.3h), SrFill(r - 0.15, aa));
                            col = lerp(col, col * 0.82h, SrLine(r - 0.15, 0.01, aa));
                            e += half3(1.0h, 0.95h, 0.8h) * SrFill(length(sq - float2(-0.05, 0.05)) - 0.04, aa) * 0.45h;
                        }
                        else
                        {
                            col = lerp(col, col * 0.78h, SrLine(abs(p.y) - 0.167, 0.008, aa));
                            float2 q = p - float2(0.0, 0.0);
                            float a = atan2(q.y, q.x), s = length(q) - 0.1 * (0.62 + 0.38 * cos(a * 5.0 + 1.5708));
                            col = lerp(col, half3(0.9h, 0.15h, 0.18h), SrFill(s, aa) * (half)step(abs(p.y), 0.16));
                            col *= 0.96h + 0.08h * (half)saturate(0.5 + p.y);
                        }
                    }
                    else if (L == 22)
                    {
                        // a jewel block (Block Rain): glossy aqua, a lit bevel round every face, a raised inner square and a
                        // gloss streak across its top left
                        col = half3(0.2h, 0.86h, 0.82h);
                        float2 f = saturate(p + 0.5);
                        float ed = min(min(f.x, 1.0 - f.x), min(f.y, 1.0 - f.y));
                        half litSide = (half)saturate(((1.0 - f.x) + f.y - 1.0) * 6.0 + 0.5);
                        half3 bev = lerp(col * 0.62h, min(col * 1.3h + 0.08h, 1.0h), litSide);
                        col = lerp(bev, col, (half)smoothstep(0.0, 0.12 + aa, ed));
                        col = lerp(col, min(col * 1.18h + 0.05h, 1.0h), SrLine(max(abs(p.x), abs(p.y)) - 0.24, 0.012, aa) * 0.6h);
                        e += half3(1.0h, 1.0h, 1.0h) * (half)(1.0 - smoothstep(0.0, 0.08 + aa, abs(f.x + (1.0 - f.y) - 0.42) - 0.05)) * (half)step(0.1, ed) * 0.25h;
                    }
                    else if (L == 17)
                    {
                        // beach cruiser (Ocean Drive): warm gold, a teal Hawaiian shirt with pink hibiscus round its middle,
                        // aviator shades with the sunset in the lenses; a pink sweatband line on top
                        col = half3(1.0h, 0.78h, 0.22h);
                        if (topF)
                        {
                            float fr = 0.5 - max(abs(p.x), abs(p.y));
                            col = lerp(col, half3(1.0h, 0.3h, 0.62h), SrLine(fr - 0.06, 0.03, aa));
                        }
                        else
                        {
                            // the shirt: lower part of every side
                            half shirt = SrFill(p.y + 0.06, aa);
                            half3 sc = half3(0.1h, 0.62h, 0.66h);
                            float2 hq = frac(p * 4.0 + float2(0.0, 0.5 * floor(p.x * 4.0))) - 0.5;
                            float hr = length(hq);
                            float petal = hr - 0.2 * (0.7 + 0.3 * cos(atan2(hq.y, hq.x) * 5.0));
                            sc = lerp(sc, half3(1.0h, 0.36h, 0.6h), SrFill(petal, aa * 4.0));
                            sc = lerp(sc, half3(1.0h, 0.9h, 0.4h), SrFill(hr - 0.05, aa * 4.0));
                            col = lerp(col, sc, shirt);
                            col = lerp(col, half3(0.06h, 0.36h, 0.4h), SrLine(p.y + 0.06, 0.012, aa));
                            // the aviators: two teardrop lenses joined by a gold bar
                            [unroll] for (int k = -1; k <= 1; k += 2)
                            {
                                float2 lq = p - float2(0.17 * k, 0.2);
                                float lens = SrEllipse(lq, float2(0.13, 0.085)) + max(0.0, -lq.y) * 0.25;
                                half3 sun = lerp(half3(1.0h, 0.55h, 0.25h), half3(0.75h, 0.2h, 0.6h), (half)saturate(0.5 - lq.y * 5.0));
                                col = lerp(col, half3(0.35h, 0.26h, 0.1h), SrFill(lens - 0.018, aa));
                                col = lerp(col, lerp(half3(0.08h, 0.05h, 0.12h), sun, 0.55h), SrFill(lens, aa));
                                e += half3(1.0h, 0.35h, 0.6h) * SrFill(length(lq - float2(-0.05, 0.03)) - 0.018, aa) * 0.8h;
                            }
                            col = lerp(col, half3(0.35h, 0.26h, 0.1h), SrLine(SrSeg(p, float2(-0.05, 0.24), float2(0.05, 0.24)), 0.012, aa));
                        }
                    }
                    else if (L == 16)
                    {
                        // little explorer (New Friend): warm gold, a red knitted scarf round its middle, a backpack on one side,
                        // a tuft of hair on top
                        col = half3(1.0h, 0.76h, 0.2h);
                        if (topF)
                        {
                            float a = atan2(p.y, p.x);
                            float tuft = length(p) - (0.12 + 0.07 * abs(sin(a * 3.5)));
                            col = lerp(col, half3(0.08h, 0.06h, 0.1h), SrFill(tuft, aa));
                        }
                        else
                        {
                            float sc = abs(p.y + 0.08) - 0.1;
                            half3 scarf = lerp(half3(0.86h, 0.16h, 0.2h), half3(0.62h, 0.08h, 0.14h), (half)step(0.5, frac(p.x * 6.0 + p.y * 3.0)));
                            col = lerp(col, scarf, SrFill(sc, aa));
                            half bagSide = (half)step(0.5, no.x + 0.6);
                            float bag = SrBox(p - float2(0.0, 0.2), float2(0.17, 0.13)) - 0.04;
                            col = lerp(col, half3(0.25h, 0.4h, 0.6h), SrFill(bag, aa) * bagSide);
                            col = lerp(col, half3(0.95h, 0.8h, 0.3h), SrFill(length(p - float2(0.0, 0.22)) - 0.025, aa) * bagSide);
                        }
                    }
                    else if (L == 15)
                    {
                        // the wanderer (Verdant Spires): an orange cloak in printed halftone with a hatched fold, a yellow hood
                        // with a red visor mark on top
                        col = half3(0.84h, 0.42h, 0.09h);
                        float fs = no.x * 1.7 + no.y * 2.9 + no.z * 4.3;
                        if (topF)
                        {
                            float hood = length(p) - 0.3;
                            col = lerp(col, half3(0.1h, 0.12h, 0.07h), SrFill(hood - 0.03, aa));
                            col = lerp(col, half3(0.93h, 0.76h, 0.2h), SrFill(hood, aa));
                            col = lerp(col, half3(0.85h, 0.2h, 0.08h), SrFill(SrBox(p - float2(0.0, 0.08), float2(0.03, 0.12)), aa));
                        }
                        else
                        {
                            col = lerp(col, col * half3(0.6h, 0.55h, 0.5h), VsHatch((p + fs) * 18.0, 0.55, aa * 18.0) * (half)step(0.1, p.x) * 0.8h);
                            col = lerp(col, col * 0.75h, VsHalftone(p * 14.0, 0.3, aa * 14.0) * 0.5h);
                            col = lerp(col, half3(0.1h, 0.12h, 0.07h), SrLine(p.x - 0.1 - 0.05 * sin(p.y * 6.0 + fs), 0.012, aa));
                        }
                    }
                    else if (L == 14)
                    {
                        // little diver (Atlantis): gold with a brass-rimmed porthole on every side (the sea glinting in its
                        // glass), rivets round it, a snorkel on top
                        col = half3(1.0h, 0.74h, 0.16h);
                        if (topF)
                        {
                            float sn = SrSeg(p, float2(-0.18, -0.12), float2(0.16, 0.14));
                            col = lerp(col, half3(0.05h, 0.06h, 0.1h), SrFill(sn - 0.075, aa));
                            col = lerp(col, half3(0.1h, 0.75h, 0.8h), SrFill(sn - 0.05, aa));
                            col = lerp(col, half3(1.0h, 0.45h, 0.15h), SrFill(length(p - float2(0.16, 0.14)) - 0.07, aa));
                        }
                        else
                        {
                            float2 pc = p - float2(0.0, 0.04);
                            float r = length(pc);
                            col = lerp(col, half3(0.42h, 0.26h, 0.06h), SrFill(r - 0.33, aa));
                            col = lerp(col, half3(0.95h, 0.66h, 0.2h), SrFill(r - 0.29, aa));
                            half3 glass = lerp(half3(0.02h, 0.2h, 0.3h), half3(0.12h, 0.6h, 0.7h), (half)saturate(0.5 - pc.y * 1.6));
                            col = lerp(col, glass, SrFill(r - 0.22, aa));
                            col = lerp(col, half3(0.85h, 1.0h, 1.0h), SrFill(length(pc - float2(-0.08, 0.1)) - 0.05, aa));
                            float ra = floor(atan2(pc.y, pc.x) / 0.7854 + 0.5) * 0.7854;
                            col = lerp(col, half3(0.3h, 0.18h, 0.04h), SrFill(length(pc - float2(cos(ra), sin(ra)) * 0.31) - 0.025, aa));
                            e += half3(0.05h, 0.25h, 0.3h) * SrFill(r - 0.22, aa) * (half)(0.5 + 0.5 * sin(t * 2.0 + p.x * 8.0));
                        }
                    }
                    else if (L == 12)
                    {
                        // lantern bearer (Lantern Peaks): warm gold with a glowing paper lantern on every side and a
                        // little slate-blue pagoda roof painted on top
                        col = half3(1.0h, 0.76h, 0.22h);
                        if (topF)
                        {
                            float roofD = SrBox(SrRot(p, 0.785), float2(0.2, 0.2));
                            col = lerp(col, half3(0.06h, 0.07h, 0.14h), SrFill(roofD - 0.03, aa));
                            col = lerp(col, half3(0.24h, 0.34h, 0.6h), SrFill(roofD, aa));
                            col = lerp(col, half3(0.95h, 0.7h, 0.2h), SrFill(length(p) - 0.05, aa));
                        }
                        else
                        {
                            half3 lg = 0;
                            col = LpLantern(col, p - float2(0.0, -0.02), 0.22, aa, sin(t * 6.0), lg);
                            e += lg * 0.5h;
                        }
                    }
                    else if (L == 11)
                    {
                        // painted survivor (Apocalypse): gouache gold in brush dabs, a creeper wound round it, a sprout on top
                        float fs = no.x * 1.7 + no.y * 2.9 + no.z * 4.3;
                        col = ApPaint(half3(1.0h, 0.72h, 0.14h), p * 7.0 + fs * 5.0, 1.0h);
                        if (topF)
                        {
                            float2 l1 = SrRot(p - float2(-0.1, 0.02), 0.6), l2 = SrRot(p - float2(0.11, 0.04), -0.7);
                            float lf = min(SrEllipse(l1, float2(0.17, 0.085)), SrEllipse(l2, float2(0.15, 0.075)));
                            col = lerp(col, half3(0.03h, 0.12h, 0.06h), SrFill(lf - 0.03, aa));
                            col = lerp(col, ApLeafCol(p * 2.0 + 3.0, 0.8h), SrFill(lf, aa));
                        }
                        else
                        {
                            float vy = p.y - 0.12 * sin(p.x * 6.0 + fs) + 0.2;
                            col = lerp(col, half3(0.03h, 0.12h, 0.06h), SrLine(vy, 0.035, aa));
                            float li = floor(p.x / 0.2 + 0.5);
                            float2 lq = SrRot(float2(p.x - li * 0.2, vy - (fmod(li + 8.0, 2.0) < 0.5 ? 0.07 : -0.07)), fmod(li + 8.0, 2.0) < 0.5 ? 0.8 : -0.8);
                            float lf = SrEllipse(lq, float2(0.085, 0.045));
                            col = lerp(col, ApLeafCol(p * 2.0 + li, 0.7h), SrFill(lf, aa));
                        }
                    }
                    else if (L == 10)
                    {
                        // little cow (The Mooooo): butter yellow with chocolate cow patches, a pink muzzle on the sides, a daisy on top
                        col = half3(1.0h, 0.82h, 0.28h);
                        half3 spot = half3(0.2h, 0.08h, 0.03h);
                        float fs = no.x * 1.7 + no.y * 2.9 + no.z * 4.3;
                        float2 c1 = float2(0.2 * sin(fs * 3.1), 0.16 + 0.1 * cos(fs * 2.3)), c2 = float2(-0.22 * cos(fs * 1.9), -0.2);
                        float2 q1 = p - c1, q2 = p - c2;
                        float s1 = length(q1) - 0.17 * (1.0 + 0.18 * sin(atan2(q1.y, q1.x) * 3.0 + fs));
                        float s2 = length(q2) - 0.12 * (1.0 + 0.2 * sin(atan2(q2.y, q2.x) * 3.0 - fs));
                        col = lerp(col, spot, SrFill(min(s1, s2), aa));
                        if (topF)
                        {
                            float r = length(p) - 0.2 * (0.72 + 0.28 * abs(cos(atan2(p.y, p.x) * 2.5)));
                            col = lerp(col, half3(0.08h, 0.04h, 0.05h), SrFill(r - 0.025, aa));
                            col = lerp(col, half3(1.0h, 0.98h, 0.94h), SrFill(r, aa));
                            col = lerp(col, half3(1.0h, 0.7h, 0.08h), SrFill(length(p) - 0.07, aa));
                        }
                        else
                        {
                            float2 mq = p - float2(0.0, -0.3);
                            float muzzle = SrEllipse(mq, float2(0.24, 0.12));
                            col = lerp(col, half3(0.08h, 0.04h, 0.05h), SrFill(muzzle - 0.02, aa));
                            col = lerp(col, half3(0.95h, 0.45h, 0.5h), SrFill(muzzle, aa));
                            col = lerp(col, half3(0.35h, 0.06h, 0.1h), SrFill(min(length(mq - float2(-0.08, 0.0)), length(mq - float2(0.08, 0.0))) - 0.03, aa));
                        }
                    }
                    else
                    {
                        // apprentice: gold with an orange glowing rune
                        col = half3(0.96h, 0.74h, 0.2h);
                        float2 q = p;
                        float rune = min(min(SrSeg(q, float2(-0.15, -0.2), float2(0.0, 0.22)), SrSeg(q, float2(0.0, 0.22), float2(0.15, -0.2))), SrSeg(q, float2(-0.2, 0.0), float2(0.2, 0.0)));
                        rune = min(rune, abs(length(q) - 0.3));
                        half rn = SrLine(rune, 0.018, aa);
                        col = lerp(col, half3(0.35h, 0.15h, 0.05h), rn);
                        e += half3(1.0h, 0.55h, 0.15h) * rn * (half)(0.8 + 0.4 * sin(t * 3.0));
                    }
                    col += e;
                }

                // Thin darker outline on the cube's edges (silhouette against a bright path).
                float3 e = 0.5 - abs(d);
                float edgeD = min(min(max(e.x, e.y), max(e.y, e.z)), max(e.x, e.z));
                float aa = fwidth(edgeD) + 1e-4;
                half outline = (1.0 - smoothstep(0.02 - aa, 0.035 + aa, edgeD)) * (designs ? 1.0 : 0.0);
                col *= 1.0 - _EdgeDarken * outline;

                // Face tone relative to the camera, in the path's light.
                float3 n = normalize(i.normalWS);
                float3 camRight = normalize(UNITY_MATRIX_V[0].xyz);
                float3 flat = n - float3(0, n.y, 0);
                float side = dot(flat, camRight) / max(length(flat), 1e-4) * (_DCPlayer.x < 0 ? -1.0 : 1.0);
                half sideTone = lerp(_ShadeShade, _LitShade, smoothstep(-0.05, 0.05, side));
                half up = pow(saturate(n.y), _TopSharpness);
                half down = pow(saturate(-n.y), _TopSharpness);
                half tone = lerp(lerp(sideTone, _TopShade, up), _BottomShade, down);
                col *= tone * _Brightness;

                // Glow: the faces are lifted toward a warm white (what lets bloom pick the block up like the totem tower), the
                // cube-edge outline is left dark so the corners keep their depth.
                col += _GlowWhite * tone * (1.0h - outline * 0.85h) * half3(1.0h, 0.86h, 0.45h);

                // Rim of contact colour along the edges standing on the rail.
                half contactOn = _DCRunnerP.w * _DCFace2.w;
                if (contactOn > 0.002)
                {
                    float h = dot(i.positionWS - _DCRunnerP.xyz, _DCRunnerN.xyz);
                    half standing = 1.0h - smoothstep(0.3h, 0.6h, abs(dot(n, _DCRunnerN.xyz)));
                    half low = 1.0h - smoothstep(0.05, 0.2, h);
                    col = lerp(col, _DCContact.rgb, saturate(standing * low * contactOn));
                }
                return half4(col, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex vertShadow
            #pragma fragment fragShadow
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            float3 _LightDirection;
            float3 _LightPosition;
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; };
            V vertShadow(A v)
            {
                V o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                float3 nWS = TransformObjectToWorldNormal(v.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                    float3 lightDir = normalize(_LightPosition - posWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 cs = TransformWorldToHClip(ApplyShadowBias(posWS, nWS, lightDir));
                #if UNITY_REVERSED_Z
                    cs.z = min(cs.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    cs.z = max(cs.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = cs;
                return o;
            }
            half4 fragShadow(V i) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vertDepth
            #pragma fragment fragDepth
            struct A { float4 positionOS : POSITION; };
            struct V { float4 positionCS : SV_POSITION; };
            V vertDepth(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); return o; }
            half fragDepth(V i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vertDN
            #pragma fragment fragDN
            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; };
            struct V { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            V vertDN(A v) { V o; o.positionCS = TransformObjectToHClip(v.positionOS.xyz); o.normalWS = TransformObjectToWorldNormal(v.normalOS); return o; }
            half4 fragDN(V i) : SV_Target { return half4(NormalizeNormalPerPixel(i.normalWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
