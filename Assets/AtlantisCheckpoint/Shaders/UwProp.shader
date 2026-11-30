// "Atlantis": everything 3D that is not a leg - the drowned city (Atlantean towers, domes, arch bridges), the reef
// (Polybox rocks from levels 1-2 dressed as coral-crusted reef stone, coral heads, fans and branches, kelp), the
// submarine cars on their traffic lanes, floating debris, and the kelp ribbons hanging from the legs. One shader, no
// textures. Vertex colour rgb = the colour (sRGB), a = how much the current sways the vertex; uv.x = the surface kind,
// uv.y = a seed; uv2 = surface coordinates in world units (walls: x along, y down from the top; ribbons: x across, y down):
//   0 paint   1 Atlantean stone (carved bands, arched windows glowing teal / amber, weed in the joints)
//   2 kelp / sea grass (sways)   3 coral (polyps, lit tips)   4 reef rock (coral crust + sea grass where it faces up,
//   anemones, the stone below)   5 kelp ribbon curtain (cut out)   6 car paint (glossy, a highlight)   7 glow (lights,
//   windows, jellyfish - unlit)
// _ForceKind >= 0 overrides the kind (the Polybox rocks carry no kind of their own) and _BaseColor their colour.
// _Slab 1: depth pushed into a slab just in front of the far plane - the city can never hide a piece of track - and what
// lies deep below the runner sinks into the dark water (UwDeep). _Slab 0 (leg ribbons): real depth.
// _Bob 1: the whole piece floats - it rises and falls slowly on its own beat (floating rocks, debris, cars).
Shader "AtlantisCheckpoint/Prop"
{
    Properties
    {
        _Slab ("Depth slab (1 = always behind the track)", Float) = 1
        _ForceKind ("Force surface kind (-1 = from the mesh)", Float) = -1
        _BaseColor ("Colour when forced", Color) = (0.2, 0.3, 0.4, 1)
        _Bob ("Float (bob up and down)", Float) = 0
        _Veil ("Calm toward the water round the runner", Range(0, 1)) = 0.25
        _Mute ("Less colour", Range(0, 1)) = 0.1
        _DeepNear ("Deep water starts (units below the runner)", Float) = 4
        _DeepFar ("Lost in deep water (units below the runner)", Float) = 38
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+40" }
        Pass
        {
            Name "UwProp"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/AtlantisCheckpoint/Shaders/UwCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Slab;
                float _ForceKind;
                half4 _BaseColor;
                float _Bob;
                float _Veil;
                float _Mute;
                float _DeepNear;
                float _DeepFar;
                float _Cull;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float4 kind : TEXCOORD3;   // xy = kind, seed; zw = uv2
                float3 objectPos : TEXCOORD4;
            };

            float4 UwClip(float3 wp)
            {
                float3 vp = TransformWorldToView(wp);
                if (_Slab > 0.5 && _UwSlab.w > 0.0)
                {
                    float d = -vp.z;
                    float k = saturate((d - _UwSlab.x) / max(_UwSlab.y - _UwSlab.x, 1e-3));
                    vp.z = -(_UwSlab.z + k * _UwSlab.w);
                }
                return TransformWViewToHClip(vp);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float oh = PixHash2(round(origin.xz * 0.7) + round(origin.y));
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                int vkind = _ForceKind >= 0.0 ? (int)(_ForceKind + 0.5) : (int)(v.uv.x + 0.5);
                // the current: weed and ribbons sway, slowly, each on its own beat
                float ph = _UwTime.x * 0.8 + wp.x * 0.21 + wp.z * 0.17 + v.uv.y * 6.0;
                float3 sway = float3(sin(ph), 0.0, cos(ph * 0.7 + 1.3)) + float3(sin(ph * 2.1), 0.0, sin(ph * 1.7)) * 0.35;
                float swayAmt = _ForceKind >= 0.0 ? 0.0 : v.color.a;
                wp += sway * (_UwTime.y * swayAmt * ((vkind == 2 || vkind == 5) ? 1.0 : 0.0));
                // floating pieces bob on their own beat and roll a little
                if (_Bob > 0.5)
                {
                    float b = _UwTime.x * (0.35 + 0.2 * oh) + oh * 40.0;
                    wp.y += sin(b) * _UwTime.z * (0.6 + 0.6 * oh);
                    wp.xz += float2(cos(b * 0.7), sin(b * 0.8)) * _UwTime.z * 0.25;
                }
                // ROOTED IN THE DEEP: the foot of every tower, pier and spire (object y below -50) is pulled down to far under
                // the runner, wherever the path has dropped to - nothing in the city can show a floating base.
                float2 st = v.uv2;
                if (_Slab > 0.5 && _ForceKind < 0.0 && v.positionOS.y < -50.0)
                {
                    float deepY = min(wp.y, _UwAir.w - 150.0);
                    st.y += wp.y - deepY;
                    wp.y = deepY;
                }
                o.positionWS = wp;
                o.positionCS = UwClip(wp);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = _ForceKind >= 0.0 ? half4(_BaseColor.rgb, 0.0h) : v.color;
                o.kind = float4(_ForceKind >= 0.0 ? _ForceKind : v.uv.x, _ForceKind >= 0.0 ? oh * 9.0 : v.uv.y, st);
                o.objectPos = v.positionOS.xyz;
                return o;
            }

            // A kelp ribbon curtain: long wavy blades hanging to different lengths, a tuft at the top.
            half UwRibbons(float2 q, float len, float seed, float aa, out half shade)
            {
                const float cw = 0.2;
                float k0 = floor(q.x / cw);
                half cov = 0;
                shade = 0.5h;
                [unroll] for (int j = -1; j <= 1; j++)
                {
                    float k = k0 + j;
                    float h1 = PixHash2(float2(k, seed)), h2 = PixHash2(float2(k, seed + 3.7));
                    float bl = len * (0.3 + 0.7 * h1 * h1) * (h2 > 0.15 ? 1.0 : 0.25);
                    float cx = (k + 0.5 + (h2 - 0.5) * 0.6) * cw + 0.05 * sin(q.y * 2.2 + h1 * 6.28 + _UwTime.x * 0.9);
                    float w = 0.05 * (1.0 - 0.6 * saturate(q.y / max(bl, 0.1))) * (0.7 + 0.6 * h2);
                    float d = abs(q.x - cx) - w;
                    d = max(d, q.y - bl);
                    half b = SrFill(d, aa);
                    if (b > cov) { cov = b; shade = (half)(0.35 + 0.65 * frac(h1 * 7.0) * (0.6 + 0.4 * sin((q.x - cx) / max(w, 1e-3) * 1.4))); }
                }
                float topEdge = 0.1 + 0.16 * SrNoise2(float2(q.x * 2.5 + seed * 9.0, seed));
                half tm = SrFill(q.y - topEdge, aa);
                if (tm > cov) shade = 0.4h;
                return max(cov, tm);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                clip(UwAt(suv) - 0.5h);
                float3 n = normalize(i.normalWS);
                float3 wp = i.positionWS;
                int kind = (int)(i.kind.x + 0.5);
                float seed = i.kind.y;
                float2 uv2 = i.kind.zw;
                half3 base = _ForceKind >= 0.0 ? (half3)_BaseColor.rgb : SrLin(i.color.rgb);   // material colours arrive linear already
                float aa = max(length(fwidth(wp)), 1e-4);
                float t = _UwTime.x;

                // flat faces like the legs: tops in the light from the surface, the face turned screen-left a little warmer,
                // the other in a cool blue shade
                float3 camR = UNITY_MATRIX_V[0].xyz;
                half sideLit = n.y > 0.6 ? 1.0h : (half)smoothstep(-0.3, 0.3, -dot(n, camR));
                half3 toneMul = lerp(half3(0.42h, 0.55h, 0.78h), half3(1, 1, 1), sideLit);
                half up = (half)saturate(n.y * 0.5 + 0.5);
                half3 c;
                half emit = 0;

                if (kind == 1)
                {
                    // Atlantean stone: courses 1.6 tall, a carved band every 6, arched windows down some bays
                    c = UwStone(base * toneMul, uv2 * float2(0.6, 1.0) + seed);
                    float course = abs(frac(uv2.y / 1.6) - 0.5);
                    c = lerp(c, c * 0.8h, SrLine(course - 0.5, 0.05, aa));
                    float band = abs(frac(uv2.y / 6.0 + 0.1) - 0.5) * 6.0;
                    c = lerp(c, lerp(c * 1.25h, NlHex(200, 180, 120) * toneMul, 0.35h), SrFill(band - 0.25, aa));
                    float2 cell = float2(uv2.x / 3.0, uv2.y / 6.0);
                    float2 ci = floor(cell);
                    float2 cf = (frac(cell) - 0.5) * float2(3.0, 6.0);
                    float wh = PixHash2(ci + seed * 3.0);
                    float2 wq = cf - float2(0.0, -0.4);
                    float arch = min(SrBox(wq + float2(0.0, 0.6), float2(0.55, 1.0)), length(wq - float2(0.0, 0.4)) - 0.55);
                    half hasW = wh > 0.25 ? 1.0h : 0.0h;
                    c = lerp(c, c * 0.45h, SrFill(arch - 0.12, aa) * hasW);
                    half3 glow = wh > 0.8 ? NlHex(255, 190, 100) : NlHex(70, 230, 220);
                    half lit = (half)step(0.55, wh) * hasW;
                    c = lerp(c, lerp(NlHex(10, 24, 36), glow, lit), SrFill(arch, aa) * hasW);
                    emit = SrFill(arch, aa) * lit * 0.8h;
                    // weed in the joints and a green bloom low on the wall
                    float iv = SrNoise2(float2(uv2.x * 0.3 + seed * 7.0, uv2.y * 0.12)) - smoothstep(4.0, 30.0, uv2.y) * 0.3;
                    c = lerp(c, UwWeed(uv2 * 0.6 + seed, sideLit * 0.6h) * 0.8h, (half)smoothstep(0.6, 0.62, iv) * (1.0h - SrFill(arch, aa) * hasW));
                }
                else if (kind == 2)
                {
                    // weed / kelp / anemone arms: the vertex colour, in light and shade bands, lighter toward the tips
                    float2 lp = float2(wp.x + wp.z * 0.7, wp.y);
                    float wv = SrNoise2(lp * 1.2 + seed) * 0.5 + (float)up * 0.3 + (float)sideLit * 0.3 + (float)i.color.a * 0.25;
                    c = base * (half)(wv < 0.45 ? 0.5 : wv < 0.75 ? 0.82 : 1.12);
                }
                else if (kind == 3)
                {
                    // coral: its colour lit toward the tips, a fine net of polyps
                    float2 cp = float2(wp.x + wp.z, wp.y) * 7.0;
                    half pol = SrFill(length(frac(cp * 0.45) - 0.5) - 0.2, aa * 3.2);
                    c = base * lerp(0.62h, 1.08h, sideLit * 0.5h + up * 0.5h);
                    c = lerp(c, c * 0.78h, pol * 0.35h);
                    c = lerp(c, c * 1.35h + 0.03h, (half)saturate(i.color.a * 1.2) * 0.4h);
                }
                else if (kind == 4)
                {
                    // reef rock: dark blue stone, a crust of coral and grass wherever it faces up, anemones in the crust
                    float2 rp = abs(n.y) > 0.6 ? wp.xz : float2(wp.x + wp.z, wp.y);
                    half3 rock = UwStone(base * toneMul, rp * 0.5 + seed);
                    rock = lerp(rock, rock * 0.75h, (half)step(0.5, frac(wp.y * 0.35 + 0.3 * SrNoise2(rp * 0.3))) * 0.4h);
                    float cr = n.y + 0.25 * (SrNoise2(wp.xz * 0.9 + seed) - 0.5) + 0.1 * (SrNoise2(rp * 3.0) - 0.5);
                    half crust = (half)smoothstep(0.32, 0.4, cr);
                    // sea grass with patches of coral in it (big soft blotches, one colour each)
                    float cn = SrNoise2(wp.xz * 0.45 + seed) * 0.7 + SrNoise2(wp.xz * 1.3 + seed * 2.0) * 0.3;
                    half3 top = lerp(UwWeed(wp.xz * 0.5 + seed, 0.7h), UwCoral(floor(SrNoise2(wp.xz * 0.12 + seed) * 7.0) / 7.0 + 0.05) * 0.75h, (half)smoothstep(0.7, 0.73, cn));
                    c = lerp(rock, top, crust);
                    // (no blooms on the walls: they read as confetti behind the track)
                }
                else if (kind == 5)
                {
                    half shade;
                    float len = max(i.color.r * 16.0, 0.3), sc = max(i.color.g * 8.0, 0.25);
                    half cov = UwRibbons(uv2 / sc, len / sc, seed, aa / sc, shade);
                    clip(cov - 0.5h);
                    float depth = saturate(uv2.y / max(len, 0.3));
                    c = lerp(NlHex(24, 70, 52), NlHex(120, 186, 80), shade) * (half)(1.0 - depth * 0.35) * (0.6h + 0.4h * sideLit);
                    // a few blades are red / purple sea weed
                    c = lerp(c, lerp(NlHex(150, 50, 110), NlHex(220, 90, 120), shade), (half)step(0.82, PixHash2(float2(floor(uv2.x / sc / 0.2), seed))));
                }
                else if (kind == 6)
                {
                    // car paint: glossy, a soft highlight from the surface light, a darker belly
                    float3 V = -normalize(UNITY_MATRIX_V[2].xyz);
                    float3 H = normalize(normalize(_UwLight.xyz + 1e-5) + V);
                    half spec = (half)pow(saturate(dot(n, H)), 24.0);
                    c = base * toneMul * lerp(0.6h, 1.0h, up) + spec * 0.4h;
                }
                else if (kind == 7)
                {
                    c = base;
                    emit = 1;
                }
                else if (kind == 8)
                {
                    // a habitat's hull: riveted teal plates, seams, a darker grime toward the deep, a soft rim of light
                    c = base * toneMul;
                    float2 pl = float2(uv2.x / 2.2, uv2.y / 1.8);
                    float2 pf = abs(frac(pl) - 0.5);
                    half seam = max(SrLine(pf.x * 2.2 - 1.1, 0.035, aa), SrLine(pf.y * 1.8 - 0.9, 0.035, aa));
                    c = lerp(c, c * 0.62h, seam);
                    float2 rq = float2(frac(uv2.x / 0.55) - 0.5, (pf.y * 1.8 - 0.78));
                    c = lerp(c, c * 1.35h + 0.03h, SrFill(length(float2(rq.x * 0.55, rq.y)) - 0.045, aa) * 0.8h);
                    c *= (half)(1.0 - 0.3 * smoothstep(4.0, 30.0, uv2.y));
                    c = lerp(c, c * 0.8h, (half)step(0.7, SrNoise2(floor(pl) * 1.7 + seed)) * 0.5h);    // a few duller plates
                }
                else if (kind == 9)
                {
                    // a glass dome with a garden glowing inside: teal light, dark leaves and coral silhouettes, frame bands, a gleam
                    float ang = uv2.x * 6.2831853, h = uv2.y;
                    float2 gp = float2(uv2.x * 18.0, h * 4.0);
                    float plants = SrNoise2(gp * float2(1.0, 1.6) + seed) * 0.6 + SrNoise2(gp * 3.1 + seed) * 0.4 - h * 0.9;
                    c = lerp(base * 0.55h, base * 1.25h + 0.05h, (half)saturate(h * 0.7 + 0.3));
                    c = lerp(c, NlHex(20, 70, 60), (half)smoothstep(0.32, 0.36, plants));
                    c = lerp(c, UwCoral(floor(gp.x * 0.5) * 0.31 + seed), (half)step(0.42, plants) * (half)step(0.7, PixHash2(floor(gp * 0.5) + seed)));
                    half gleam = (half)smoothstep(0.08, 0.0, abs(frac(uv2.x * 2.0 + 0.15) - 0.5 - h * 0.08)) * (half)smoothstep(0.2, 0.7, h);
                    c += half3(0.5h, 0.8h, 0.8h) * gleam * 0.45h;
                    c = lerp(c, NlHex(30, 70, 90), SrLine(frac(h * 3.0) - 0.5, 0.04, aa * 3.0) * 0.6h);
                    emit = 0.75h;
                }
                else
                {
                    float2 pp = abs(n.y) > 0.6 ? wp.xz : float2(wp.x + wp.z, wp.y);
                    c = UwStone(base * toneMul, pp * 1.2 + seed);
                }

                // the surface light dancing on everything that faces up
                if (kind != 7 && kind != 5)
                {
                    float cs = UwCaustic(wp.xz * 0.07 + float2(0.0, t * 0.004), t * 0.35);
                    c += NlHex(120, 220, 250) * (half)cs * 0.22h * up * up;
                }

                if (_Slab > 0.5)
                {
                    // deep below the runner the water swallows everything (the references' depth); glows survive a bit longer
                    half3 lit = c;
                    c = UwDeep(c, wp.y, _DeepNear, _DeepFar);
                    c = lerp(c, lit, emit * 0.35h);
                    // a light calm round the runner keeps the track first
                    float2 dd = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
                    half nearR = (half)(1.0 - smoothstep(0.08, 0.34, length(dd)));
                    half lum = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                    half calm = saturate((half)_Veil * (0.4h + 0.8h * nearR));
                    c = lerp(c, lerp(c, (half3)_UwAir.rgb * 1.6h, 0.6h), calm);
                    c = lerp(c, lum.xxx, (half)_Mute * 0.5h);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
