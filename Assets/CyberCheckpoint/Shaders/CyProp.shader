// "Cyber City": everything 3D that is not a leg - the towers, skyways, billboard masts, neon rocks, flying cars and the
// mist decks (CyMesh templates). One shader, no textures: a whole district costs one material. Vertex colour rgb = the
// paint (sRGB), a = a per-kind parameter; uv.x = the surface kind, uv.y = a seed; uv2 = surface coordinates:
//   0 metal     flat paint, faces toned like the legs (deck light, screen-left side lit, the other a cool shade)
//   1 facade    a dark curtain wall: storeys of windows (amber / cyan / white / now and then pink, some going on and off),
//               wet streaks; uv2 = x along the wall, y down from the roof (world units)
//   2 screen    a giant screen playing an ad (CyScreen); uv2 = 0..1; colour r = the programme / 8
//   3 roof      dark gravel with a light grid and blinking amber beacons
//   4 neon      a tube: colour = the light, a = flicker seed (0 = steady). Emissive, blooms
//   5 sign      a vertical sign board with stacked glowing kana; uv2 = across (0..w), down (0..h); colour = the neon, a = w / 8
//   6 rock      a floating rock spire sprayed with neon art: circuit lines, tags, glowing cracks
//   7 mist      a mist deck below the runner (the depth fade): patchy violet mist lit from the city below
//   8 traffic   a skyway lane: streams of head / tail lights sliding along; uv2 = x along (units), y across 0..1;
//               colour = the light, a = 1 one way, 0 the other
// _Slab 1: depth pushed into a slab just in front of the far plane - the city can never hide a piece of track; feet are
// rooted far below the runner. Everything is calmed round the runner on screen (_Veil).
Shader "CyberCheckpoint/Prop"
{
    Properties
    {
        _Slab ("Depth slab (1 = always behind the track)", Float) = 1
        _Veil ("Calm round the runner", Range(0, 1)) = 0.35
        _Haze ("Haze with depth below the runner", Range(0, 1)) = 0.55
        _Glow ("Neon strength", Range(0, 3)) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+40" }
        Pass
        {
            Name "CyProp"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/CyberCheckpoint/Shaders/CyCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Slab;
                float _Veil;
                float _Haze;
                float _Glow;
                float _Cull;
            CBUFFER_END

            float4 _CySlab;   // x / y view depth range of the scene that maps into the slab, z slab start (view depth), w slab depth

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float4 kind : TEXCOORD3;   // xy = kind, seed; zw = uv2
            };

            float4 CyClip(float3 wp)
            {
                float3 vp = TransformWorldToView(wp);
                if (_Slab > 0.5 && _CySlab.w > 0.0)
                {
                    float d = -vp.z;
                    float k = saturate((d - _CySlab.x) / max(_CySlab.y - _CySlab.x, 1e-3));
                    vp.z = -(_CySlab.z + k * _CySlab.w);
                }
                return TransformWViewToHClip(vp);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                // ROOTED: the foot of every tower, pier and rock spire (object y below -50) is pulled down to far under the
                // runner, wherever the path has dropped to - nothing can show a floating base. Facades keep their storeys.
                float2 st = v.uv2;
                if (_Slab > 0.5 && v.positionOS.y < -50.0)
                {
                    float deepY = min(wp.y, _CyAir.w - 150.0);
                    st.y += wp.y - deepY;
                    wp.y = deepY;
                }
                o.positionWS = wp;
                o.positionCS = CyClip(wp);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.kind = float4(v.uv, st);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                clip(CyAt(suv) - 0.5h);
                float3 n = normalize(i.normalWS);
                float3 wp = i.positionWS;
                int kind = (int)(i.kind.x + 0.5);
                float seed = i.kind.y;
                float2 uv2 = i.kind.zw;
                half3 base = SrLin(i.color.rgb);
                float aa = max(length(fwidth(wp)), 1e-4);
                float t = _NlBackdrop.y;
                half glow = (half)_Glow;

                // flat faces, as the legs: tops lit, the face turned to screen-left lit, the other a cool shade
                float3 camR = UNITY_MATRIX_V[0].xyz;
                half sideLit = n.y > 0.6 ? 1.0h : (half)smoothstep(-0.3, 0.3, -dot(n, camR));
                half3 toneMul = lerp(half3(0.5h, 0.52h, 0.72h), half3(1.0h, 0.95h, 1.05h), sideLit);
                half3 c;
                bool emissive = false;

                if (kind == 1)
                {
                    // the curtain wall: bays 1.25 wide, storeys 1.7 tall, counted down from the roof. CALM on purpose (the user:
                    // the background must never distract): small dim windows, few lit, mostly warm / cool white - the neon
                    // colours are kept for the signs and the legs' writing.
                    c = base * toneMul;
                    float2 cell = float2(uv2.x / 1.25, uv2.y / 1.7);
                    float2 ci = floor(cell);
                    float2 cf = (frac(cell) - 0.5) * float2(1.25, 1.7);
                    c = lerp(c, c * 1.35h + 0.002h, SrLine(cf.x + 0.625, 0.04, aa) * 0.5h);          // mullions catching light
                    float win = SrBox(cf - float2(0.0, 0.06), float2(0.36, 0.5));
                    float wh = PixHash2(ci + seed * 3.0);
                    // lights: some rooms go on and off slowly
                    float flick = step(0.5, frac(t * 0.03 + PixHash2(ci + 7.7 + seed)));
                    float on = wh < 0.24 ? 1.0 : (wh < 0.28 ? flick : 0.0);
                    float hue = PixHash2(ci * 1.3 + seed + 2.0);
                    half3 lit = hue < 0.6 ? NlHex(255, 196, 140) : hue < 0.86 ? NlHex(196, 214, 255) : hue < 0.95 ? NlHex(120, 210, 240) : NlHex(240, 120, 210);
                    half3 dark = NlHex(8, 9, 22) * toneMul + base * 0.25h;
                    half3 pane = lerp(dark, lit * (half)(0.28 + 0.3 * PixHash2(ci + 3.1)), (half)on);
                    c = lerp(c, pane, SrFill(win, aa));
                    // wet streaks running down; the wall darkens with depth below its roof
                    float rs = SrNoise2(float2(uv2.x * 2.4 + seed, uv2.y * 0.08));
                    c *= (half)(0.88 + 0.24 * rs) * (half)lerp(1.0, 0.5, smoothstep(4.0, 45.0, uv2.y));
                }
                else if (kind == 2)
                {
                    int prog = (int)floor(i.color.r * 8.0 + 0.5) & 7;
                    float faa = max(fwidth(uv2.x) + fwidth(uv2.y), 1e-4);
                    c = CyScreen(prog, uv2, seed, t + seed * 3.0, faa) * glow;
                    // a thin bezel
                    float fr = 0.5 - max(abs(uv2.x - 0.5), abs(uv2.y - 0.5));
                    c = lerp(c, NlHex(12, 10, 20), SrFill(fr - 0.018, faa));
                    emissive = true;
                }
                else if (kind == 3)
                {
                    float2 rp = wp.xz;
                    c = base * 0.9h;
                    c = lerp(c, c * 1.6h, SrLine(frac(rp.x / 3.0) - 0.5, 0.01, aa / 3.0) * 0.4h);
                    c = lerp(c, c * 1.6h, SrLine(frac(rp.y / 3.0) - 0.5, 0.01, aa / 3.0) * 0.4h);
                    float2 bi = floor(rp / 5.0);
                    float2 bq = rp - (bi + 0.5) * 5.0;
                    half beacon = SrFill(length(bq) - 0.18, aa) * (half)step(0.86, PixHash2(bi + seed));
                    half blink = (half)step(0.7, frac(t * 0.6 + PixHash2(bi + 2.0)));
                    c = lerp(c, NlHex(255, 180, 60) * 2.0h * glow, beacon * blink);
                }
                else if (kind == 4)
                {
                    half fl = 1.0h;
                    if (i.color.a > 0.01h)
                    {
                        float ft = t * (2.0 + i.color.a * 7.0) + i.color.a * 50.0;
                        fl = (half)(0.55 + 0.45 * step(0.12, frac(ft * 0.21)) * (0.85 + 0.15 * sin(ft * 9.0)));
                    }
                    c = base * 1.8h * fl * glow;
                    emissive = true;
                }
                else if (kind == 5)
                {
                    // a vertical sign: dark board, a tube frame, glowing kana stacked down it
                    float w = max(i.color.a * 8.0, 0.4);
                    half3 neon = base;
                    c = NlHex(14, 10, 26) * toneMul;
                    float ex = min(uv2.x, w - uv2.x);
                    c = lerp(c, neon * 1.6h * glow, SrLine(ex - 0.12, 0.05, aa));
                    c = lerp(c, neon * 1.6h * glow, SrLine(uv2.y - 0.16, 0.05, aa) * (half)step(0.12, ex));
                    float gh = w * 0.95;
                    float gy = (uv2.y - 0.35) / gh;
                    float gi = floor(gy);
                    if (gy > 0.0 && ex > 0.2)
                    {
                        float2 q = float2(uv2.x / w, 1.0 - frac(gy));
                        half g = CyKana(q * 1.3 - 0.15, gi * 3.1 + seed * 17.0, 0.09, aa / gh);
                        half3 gc = CyNeon(PixHash2(float2(seed, 3.0)) + 0.4);
                        c = lerp(c, gc * 1.9h * glow, g);
                    }
                    emissive = true;
                }
                else if (kind == 6)
                {
                    // rock: dark basalt, strata, sprayed neon art - circuit traces, a tag, glowing cracks
                    float2 rp = float2(wp.x + wp.z * 0.6, wp.y);
                    c = base * toneMul * (half)(0.85 + 0.3 * SrNoise2(rp * 0.7 + seed));
                    c = lerp(c, c * 0.7h, (half)step(0.55, frac(wp.y * 0.4 + 0.3 * SrNoise2(rp * 0.3))) * 0.5h);
                    half3 neon = CyNeon(PixHash2(float2(seed, 1.0)));
                    // circuit traces: a grid of right-angle runs with pads
                    float2 gp = rp / 1.4;
                    float2 gi = floor(gp);
                    float2 gf = frac(gp) - 0.5;
                    float gh = PixHash2(gi + seed);
                    float tr = gh < 0.5 ? abs(gf.y) : abs(gf.x);
                    half trace = SrLine(tr, 0.04, aa / 1.4) * (half)step(0.35, SrNoise2(gi * 0.4 + seed));
                    trace = max(trace, SrFill(length(gf) - 0.12, aa / 1.4) * (half)step(0.7, gh));
                    half pulse = (half)(0.6 + 0.6 * step(0.8, frac(gp.x * 0.1 + gp.y * 0.07 - t * 0.4)));
                    c = lerp(c, neon * 1.7h * glow * pulse, trace * (half)step(0.2, n.y + 0.9) * 0.9h);
                    // glowing cracks
                    float ck = abs(SrNoise2(rp * 0.5 + seed * 3.0) - 0.5);
                    c = lerp(c, CyNeon(PixHash2(float2(seed, 9.0)) + 0.5) * 1.6h * glow, SrLine(ck, 0.012, aa * 0.5) * 0.8h);
                    // moss of light on top: a neon rim where it faces up
                    c = lerp(c, neon * 0.9h, (half)smoothstep(0.55, 0.62, n.y) * 0.6h);
                }
                else if (kind == 7)
                {
                    // THE DEPTH FADE: a patchy sea of violet mist below the runner, lit pink and cyan by the city under it.
                    float2 cp = wp.xz * 0.028 + float2(t * 0.004, seed * 3.7);
                    float n1 = SrNoise2(cp) * 0.62 + SrNoise2(cp * 2.3 + 7.1) * 0.38;
                    float thr = i.color.r + smoothstep(0.4, 0.75, suv.y) * 0.5;
                    clip(n1 - thr);
                    // shaded like a cloud bank: lit pink from the city on the side it rises toward, deep violet in its folds
                    float2 cp2 = cp + float2(-0.06, 0.05);
                    float n2 = SrNoise2(cp2) * 0.62 + SrNoise2(cp2 * 2.3 + 7.1) * 0.38;
                    float shd = n2 - n1;
                    half3 air = (half3)_CyAir.rgb;
                    half3 mc = shd > 0.03 ? air * 1.7h + NlHex(255, 46, 160) * 0.06h : shd > -0.02 ? air * 1.15h + NlHex(170, 90, 255) * 0.03h : air * 0.7h;
                    float lit = SrNoise2(wp.xz * 0.012 + seed);
                    mc += NlHex(34, 226, 255) * (half)(0.025 * smoothstep(0.6, 0.8, lit));
                    mc = lerp(mc, air * 2.2h + NlHex(255, 46, 160) * 0.08h, (half)(1.0 - smoothstep(0.0, 0.03, n1 - thr)) * 0.7h);   // a lit rim on each bank
                    return half4(CyCalm(mc, suv, (half)_Veil * 0.5h), 1);
                }
                else if (kind == 8)
                {
                    // a lane of traffic: dashes of light sliding along it
                    float dir = i.color.a > 0.5h ? 1.0 : -1.0;
                    float lane = floor(uv2.y * 2.0);
                    float x = uv2.x * 0.45 - t * dir * (1.4 + lane * 0.3) + seed * 7.0;
                    float car = frac(x);
                    float ci = floor(x);
                    half has = (half)step(0.45, PixHash2(float2(ci, lane + seed)));
                    half dash = (half)(step(car, 0.18)) * has * SrFill(abs(frac(uv2.y * 2.0) - 0.5) - 0.28, aa);
                    c = NlHex(8, 8, 18);
                    c = lerp(c, base * 2.0h * glow, dash);
                    emissive = true;
                }
                else
                {
                    float2 pp = abs(n.y) > 0.6 ? wp.xz : float2(wp.x + wp.z, wp.y);
                    c = base * toneMul * (half)(0.92 + 0.16 * SrNoise2(pp * 0.8 + seed));
                    // a wet sheen catching the neon on tops
                    c += NlHex(255, 46, 160) * (half)(smoothstep(0.6, 0.9, n.y) * 0.05);
                }

                if (_Slab > 0.5)
                {
                    // the depth fade: things far below the runner sink toward the mist colour (neon keeps some of its glow)
                    half deep = (half)smoothstep(6.0, 70.0, _CyAir.w - wp.y) * (half)_Haze;
                    c = lerp(c, (half3)_CyAir.rgb, deep * (emissive ? 0.6h : 0.85h));
                    c = CyCalm(c, suv, (half)_Veil);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
