// "Lantern Peaks": everything 3D that is not a leg - stone pillars with villages on top, lamp platforms, ledges with
// pines, the cloud decks below the runner and the flocks of birds. One shader, no textures (LpMesh: vertex colour rgb =
// the paint (sRGB), a = wind / wing factor; uv.x = surface kind, uv.y = seed; uv2 = surface coordinates in world units):
//   0 paint   1 rock (cel bands, strata, moss on what faces up)   2 foliage (pine pads)   3 plaster wall (timber frame,
//   lit windows)   4 roof tiles   5 wood   6 glow (lanterns, lamps)   7 cloud deck (the depth fade)   8 bird   9 bark
// Cartoon cel paint: three flat bands per surface from the key light (upper left), cool blue-violet shade, warm light.
// _Slab 1: depth pushed into a slab just in front of the far plane (LpClip) - nothing here can ever be drawn over a
// piece of track - and the foot of every pillar is rooted far below the runner, so nothing ever floats. NO fog colour and
// NO fade on any of it (the user's call): the cloud decks are what hides the depths.
Shader "LanternPeaksCheckpoint/Prop"
{
    Properties
    {
        _Slab ("Depth slab (1 = always behind the track)", Float) = 1
        _Veil ("Calm round the runner", Range(0, 1)) = 0.2
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+40" }
        Pass
        {
            Name "LpProp"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/LanternPeaksCheckpoint/Shaders/LpCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Slab;
                float _Veil;
                float _Cull;
            CBUFFER_END

            float4 _LpSlab;   // x / y view depth range that maps into the slab, z slab start (view depth), w slab depth

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float4 kind : TEXCOORD3;   // xy = kind, seed; zw = uv2
            };

            float4 LpClip(float3 wp)
            {
                float3 vp = TransformWorldToView(wp);
                if (_Slab > 0.5 && _LpSlab.w > 0.0)
                {
                    float d = -vp.z;
                    float k = saturate((d - _LpSlab.x) / max(_LpSlab.y - _LpSlab.x, 1e-3));
                    vp.z = -(_LpSlab.z + k * _LpSlab.w);
                }
                return TransformWViewToHClip(vp);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                int vkind = (int)(v.uv.x + 0.5);
                float3 pos = v.positionOS.xyz;
                float3 nrm = v.normalOS;
                if (vkind == 8)
                {
                    // a bird: wings flap (colour alpha = how far out along the wing), each bird on its own beat
                    float fl = sin(_LpWind.x * 7.0 + v.uv.y);
                    pos.y += v.color.a * fl * 0.55;
                    pos.y += sin(_LpWind.x * 7.0 + v.uv.y - 0.6) * 0.06;
                }
                float3 wp = TransformObjectToWorld(pos);
                // wind: pine pads sway a little
                float ph = _LpWind.x * 0.9 + wp.x * 0.23 + wp.z * 0.31 + v.uv.y * 4.0;
                wp += float3(sin(ph), 0.0, cos(ph * 0.8 + 1.3)) * (_LpWind.y * v.color.a * (vkind == 2 ? 1.0 : 0.0));
                // ROOTED IN THE CLOUDS: the foot of every pillar (object y below -50) is pulled down to far under the runner,
                // wherever the path has dropped to - nothing can ever show a floating base
                float2 st = v.uv2;
                if (_Slab > 0.5 && v.positionOS.y < -50.0)
                {
                    float deepY = min(wp.y, _LpAir.w - 160.0);
                    st.y += wp.y - deepY;
                    wp.y = deepY;
                }
                o.positionWS = wp;
                o.positionCS = LpClip(wp);
                o.normalWS = TransformObjectToWorldNormal(nrm);
                o.color = v.color;
                o.kind = float4(v.uv, st);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                clip(LpAt(suv) - 0.5h);
                float3 n = normalize(i.normalWS);
                float3 wp = i.positionWS;
                int kind = (int)(i.kind.x + 0.5);
                float seed = i.kind.y;
                float2 uv2 = i.kind.zw;
                half3 base = SrLin(i.color.rgb);
                float aa = max(length(fwidth(wp)), 1e-4);

                // the key light: three flat bands (shade / mid / lit), the shade a cool blue-violet
                float ndl = dot(n, normalize(_LpLight.xyz + 1e-5));
                float l = saturate(ndl * 0.5 + 0.5 + n.y * 0.12);
                half3 shadeT = half3(0.42h, 0.48h, 0.7h), midT = half3(0.78h, 0.8h, 0.88h), litT = half3(1.06h, 1.0h, 0.92h);
                half3 tone = LpCel(shadeT, midT, litT, l, 0.015);
                half3 c;

                if (kind == 1)
                {
                    // rock: cel tones, darker strata, cracks, moss / grass wherever it faces up
                    float2 rp = float2(uv2.x * 0.35, wp.y);
                    half3 rock = base * half3(0.5h, 0.55h, 0.7h) * tone;   // slate blue-grey: the warm wooden legs stand out on it
                    float strata = frac(wp.y * 0.18 + 0.4 * LpWash(float2(uv2.x * 0.15 + seed, wp.y * 0.05)));
                    rock = lerp(rock, rock * 0.78h, (half)step(0.72, strata));
                    float crack = abs(frac(uv2.x * 0.11 + 0.35 * LpWash(float2(uv2.x * 0.05, wp.y * 0.08 + seed))) - 0.5);
                    rock = lerp(rock, rock * 0.62h, SrFill(crack - 0.015, 0.01));
                    half mossAmt = (half)smoothstep(0.48, 0.56, n.y + 0.18 * (LpWash(wp.xz * 0.5 + seed) - 0.5));
                    half3 moss = LpCel(NlHex(28, 48, 48), NlHex(56, 86, 58), NlHex(104, 134, 70), l, 0.015) * (half)(0.92 + 0.12 * step(0.6, LpWash(wp.xz * 0.08 + seed)));
                    c = lerp(rock, moss, mossAmt);
                    // moss streaks hanging down the flanks
                    float ms = LpWash(float2(uv2.x * 0.3 + seed, wp.y * 0.03)) - 0.73;
                    c = lerp(c, LpCel(NlHex(28, 48, 48), NlHex(44, 70, 56), NlHex(78, 108, 66), l, 0.015), SrFill(-ms, 0.01) * (half)step(n.y, 0.4) * 0.75h);   // flat cel moss, never camo
                }
                else if (kind == 2)
                {
                    // pine pads: dark blue-green, lime where the last light catches the top
                    float2 lp = float2(wp.x + wp.z * 0.7, wp.y + wp.z * 0.3);
                    float fl = saturate(l * 0.9 + n.y * 0.25 - 0.1) + (LpWash(lp * 0.25 + seed) - 0.5) * 0.12;
                    c = LpCel(NlHex(22, 42, 46), NlHex(46, 78, 60), NlHex(96, 128, 70), fl, 0.012);
                }
                else if (kind == 3)
                {
                    // plaster wall: dark timber frame, storeys of windows, many lit warm
                    c = base * tone * (half)(0.94 + 0.08 * LpWash(uv2 * 0.6 + seed));
                    half3 timber = NlHex(84, 56, 44) * tone;
                    float2 cell = float2(uv2.x / 1.6, uv2.y / 1.9);
                    float2 ci = floor(cell);
                    float2 cf = (frac(cell) - 0.5) * float2(1.6, 1.9);
                    c = lerp(c, timber, SrFill(abs(cf.y + 0.95) - 0.07, aa));          // storey beams
                    c = lerp(c, timber, SrFill(abs(cf.x + 0.8) - 0.06, aa) * 0.8h);     // posts
                    float wh = PixHash2(ci + seed * 3.0);
                    float win = SrBox(cf - float2(0.0, 0.05), float2(0.33, 0.42));
                    half hasW = wh > 0.12 ? 1.0h : 0.0h;
                    c = lerp(c, timber, SrFill(win - 0.06, aa) * hasW);
                    half lit = wh > 0.42 ? 1.0h : 0.0h;
                    half3 pane = lit > 0.5h ? LpLanternGlow() * (half)(0.85 + 0.15 * sin(_LpWind.x * 2.0 + wh * 40.0)) : NlHex(34, 44, 70);
                    pane = lerp(pane, pane * 0.6h, SrFill(abs(cf.x) - 0.025, aa));      // the mullion
                    c = lerp(c, pane, SrFill(win, aa) * hasW);
                    // the dark band where the wall meets the rock / the eave's shadow at the top
                    c = lerp(c, c * 0.55h, (half)(1.0 - smoothstep(0.0, 0.5, uv2.y)));
                }
                else if (kind == 4)
                {
                    // roof tiles: rows down the slope, ridges between tiles, a lighter lip at the eave
                    c = base * tone;
                    float row = frac(uv2.y / 0.45);
                    c = lerp(c, c * 0.7h, SrFill(row - 0.12, 0.03));
                    float tl = frac(uv2.x / 0.5 + floor(uv2.y / 0.45) * 0.5);
                    c = lerp(c, c * 0.82h, SrFill(abs(tl - 0.5) - 0.06, 0.03) * 0.7h);
                }
                else if (kind == 5)
                {
                    // wood: planks
                    float2 pp = abs(n.y) > 0.6 ? wp.xz : float2(wp.x + wp.z, wp.y);
                    c = base * tone;
                    c = lerp(c, c * 0.75h, SrFill(abs(frac(pp.x / 0.4) - 0.5) - 0.44, 0.02));
                    c *= (half)(0.94 + 0.08 * sin(pp.y * 18.0 + LpWash(pp * 0.8) * 5.0));
                }
                else if (kind == 6)
                {
                    // a lantern / lamp: hot core, ribs
                    c = base * 1.7h;
                    c = lerp(c, NlHex(255, 120, 50) * 1.2h, (half)saturate(abs(n.y) * 0.8));
                }
                else if (kind == 7)
                {
                    // THE DEPTH: a sea of cartoon cloud below the runner (two decks, the lower one thicker). What lies deeper
                    // is hidden behind it piece by piece; pillars rise through the gaps. Open toward the top of the screen
                    // and a little thinner round the runner. Cel bands: lit rims, teal-blue body, violet shade.
                    float2 cp = wp.xz * 0.028 + float2(_LpWind.x * 0.004, seed * 3.7);
                    // big rounded masses plus a small billow on their edge (cauliflower tops, not confetti)
                    float n1 = SrNoise2(cp) * 0.62 + SrNoise2(cp * 2.3 + 7.1) * 0.38 + (SrNoise2(cp * 9.0 + seed) - 0.5) * 0.05;
                    float2 dd7 = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
                    // open well before the top of the screen: no thin slivers of cloud over the far panorama
                    float thr = i.color.r + smoothstep(0.3, 0.58, suv.y) * 0.9 + (1.0 - smoothstep(0.06, 0.3, length(dd7))) * 0.1;
                    clip(n1 - thr);
                    float2 cp2 = cp + _LpLight.xz * 0.12;
                    float n2 = SrNoise2(cp2) * 0.62 + SrNoise2(cp2 * 2.3 + 7.1) * 0.38 + (SrNoise2(cp2 * 9.0 + seed) - 0.5) * 0.05;
                    float shd = n2 - n1;     // > 0 where the cloud rises toward the light
                    // the reference's dusk cloud: teal-blue, lit tops, a deep blue-violet underside
                    half3 cl = shd > 0.025 ? NlHex(150, 196, 208) : shd > -0.045 ? NlHex(104, 154, 182) : NlHex(74, 110, 156);
                    cl *= seed > 2.0 ? 0.82h : 1.0h;   // the lower deck sits deeper in the dusk
                    cl = lerp(cl, NlHex(178, 214, 222), (half)(1.0 - smoothstep(0.0, 0.015, n1 - thr)) * 0.7h);   // a thin lit rim on every billow
                    return half4(cl, 1);
                }
                else if (kind == 8)
                {
                    c = base * lerp(half3(0.72h, 0.78h, 0.9h), half3(1, 1, 1), (half)saturate(n.y));
                }
                else if (kind == 9)
                {
                    float2 bp = float2(wp.x + wp.z, wp.y);
                    c = base * tone * (half)(0.9 + 0.15 * LpWash(bp * float2(4.0, 0.7)));
                }
                else
                {
                    c = base * tone;
                }

                if (_Slab > 0.5 && kind != 6)
                {
                    // NO fog colour and NO fade (the user's call). Only a gentle calm round the runner keeps the track first.
                    float2 dd = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
                    half nearR = (half)(1.0 - smoothstep(0.08, 0.34, length(dd)));
                    half lum = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                    half calm = saturate((half)_Veil * (0.4h + 0.8h * nearR));
                    c = lerp(c, lerp(c, lum.xxx, 0.45h) * 0.85h + (half3)_LpAir.rgb * 0.15h, calm);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
