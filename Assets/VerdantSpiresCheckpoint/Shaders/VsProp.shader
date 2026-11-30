// "Verdant Spires": everything 3D that is not a leg - the domed towers, tower clusters, mossy outcrops, the mist decks
// below the runner and the flocks of birds. One shader, no textures (VsMesh: vertex colour rgb = the paint (sRGB),
// a = wind / wing factor; uv.x = surface kind, uv.y = seed; uv2 = surface coordinates in world units):
//   0 paint   1 rock   2 foliage   3 tower wall (storeys, windows, seams)   4 dome   5 dark metal   6 glow orb
//   7 mist deck (the depth below)   8 bird   9 bark
// Printed comic look: lit / halftone mid / hatched shade bands from the key light, olive ink on the silhouette (facets
// turning away from the view) and on seams, paper grain. THE MIST: a light green veil that grows with depth below the
// runner and a touch with distance - capped well short of white-out (the user: "fog is interesting, but not too foggy").
// _Slab 1: depth pushed into a slab just in front of the far plane - nothing here can ever be drawn over a piece of
// track - and the foot of every tower is rooted far below the runner, so nothing ever floats.
Shader "VerdantSpiresCheckpoint/Prop"
{
    Properties
    {
        _Slab ("Depth slab (1 = always behind the track)", Float) = 1
        _Veil ("Calm round the runner", Range(0, 1)) = 0.3
        _MistMax ("Mist at most", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+40" }
        Pass
        {
            Name "VsProp"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/VerdantSpiresCheckpoint/Shaders/VsCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Slab;
                float _Veil;
                float _MistMax;
                float _Cull;
            CBUFFER_END

            float4 _VsSlab;   // x / y view depth range that maps into the slab, z slab start (view depth), w slab depth

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float4 kind : TEXCOORD3;
                float viewD : TEXCOORD4;
            };

            float4 VsClip(float3 wp, out float viewD)
            {
                float3 vp = TransformWorldToView(wp);
                viewD = -vp.z;
                if (_Slab > 0.5 && _VsSlab.w > 0.0)
                {
                    float k = saturate((viewD - _VsSlab.x) / max(_VsSlab.y - _VsSlab.x, 1e-3));
                    vp.z = -(_VsSlab.z + k * _VsSlab.w);
                }
                return TransformWViewToHClip(vp);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                int vkind = (int)(v.uv.x + 0.5);
                float3 pos = v.positionOS.xyz;
                if (vkind == 8)
                {
                    float fl = sin(_VsWind.x * 7.5 + v.uv.y);
                    pos.y += v.color.a * fl * 0.22;
                }
                float3 wp = TransformObjectToWorld(pos);
                float ph = _VsWind.x * 0.9 + wp.x * 0.23 + wp.z * 0.31 + v.uv.y * 4.0;
                wp += float3(sin(ph), 0.0, cos(ph * 0.8 + 1.3)) * (_VsWind.y * v.color.a * (vkind == 2 ? 1.0 : 0.0));
                float2 st = v.uv2;
                if (_Slab > 0.5 && v.positionOS.y < -50.0)
                {
                    float deepY = min(wp.y, _VsMist.w - 160.0);
                    st.y += wp.y - deepY;
                    wp.y = deepY;
                }
                o.positionWS = wp;
                o.positionCS = VsClip(wp, o.viewD);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.kind = float4(v.uv, st);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                clip(VsAt(suv) - 0.5h);
                float3 n = normalize(i.normalWS);
                float3 wp = i.positionWS;
                int kind = (int)(i.kind.x + 0.5);
                float seed = i.kind.y;
                float2 uv2 = i.kind.zw;
                half3 base = SrLin(i.color.rgb);
                float aa = max(length(fwidth(wp)), 1e-4);
                half3 ink = VsInk();

                float ndl = dot(n, normalize(_VsLight.xyz + 1e-5));
                float l = saturate(ndl * 0.5 + 0.5 + n.y * 0.1);
                float3 viewF = -UNITY_MATRIX_V[2].xyz;        // toward the camera (ortho)
                half rimInk = (half)smoothstep(0.82, 0.9, 1.0 - abs(dot(n, viewF)));   // facets turning away = the ink edge
                // pattern coordinates stable on the surface
                float2 pp = abs(n.y) > 0.6 ? wp.xz : float2(wp.x + wp.z, wp.y);
                half3 c;

                if (kind == 7)
                {
                    // THE MIST BELOW: soft green mist masses under the runner (two decks), cream where they catch the light.
                    // Open toward the top of the screen; thinner round the runner.
                    float2 cp = wp.xz * 0.026 + float2(_VsWind.x * 0.004, seed * 3.7);
                    float n1 = SrNoise2(cp) * 0.62 + SrNoise2(cp * 2.3 + 7.1) * 0.38 + (SrNoise2(cp * 8.0 + seed) - 0.5) * 0.05;
                    float2 dd7 = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
                    float thr = i.color.r + 0.06 + smoothstep(0.3, 0.58, suv.y) * 0.9 + (1.0 - smoothstep(0.06, 0.3, length(dd7))) * 0.1;
                    clip(n1 - thr);
                    float2 cp2 = cp + _VsLight.xz * 0.12;
                    float n2 = SrNoise2(cp2) * 0.62 + SrNoise2(cp2 * 2.3 + 7.1) * 0.38 + (SrNoise2(cp2 * 8.0 + seed) - 0.5) * 0.05;
                    float shd = n2 - n1;
                    half3 cl = shd > 0.025 ? NlHex(232, 236, 196) : shd > -0.045 ? NlHex(204, 220, 162) : NlHex(178, 202, 142);   // low contrast: haze, not shapes
                    cl = lerp(cl, lerp(cl, ink, 0.15h), VsHalftone(wp.xz * 0.9, shd > -0.045 ? 0.08 : 0.22, aa * 0.9) * 0.4h);
                    cl = lerp(cl, NlHex(246, 244, 214), (half)(1.0 - smoothstep(0.0, 0.015, n1 - thr)) * 0.7h);
                    cl *= seed > 2.0 ? 0.86h : 1.0h;
                    return half4(cl, 1);
                }
                else if (kind == 1)
                {
                    c = VsPrint(base, l, pp * 0.5, 2.2, aa * 0.5);
                    half mossAmt = (half)smoothstep(0.5, 0.58, n.y + 0.15 * (VsWash(wp.xz * 0.4 + seed) - 0.5));
                    c = lerp(c, VsPrint(NlHex(96, 140, 60), l, pp * 0.5, 2.2, aa * 0.5), mossAmt);
                }
                else if (kind == 2)
                {
                    c = VsPrint(NlHex(96, 146, 58), saturate(l + n.y * 0.15), pp * 0.6, 2.4, aa * 0.6);
                }
                else if (kind == 3)
                {
                    // a tower wall: storeys every 2.2 down from the top, panel seams, small dark windows, a few lit
                    c = VsPrint(base, l, pp * 0.5, 2.0, aa * 0.5);
                    float st = frac(uv2.y / 2.2);
                    c = lerp(c, ink, SrFill(abs(st * 2.2 - 0.05) - 0.035, aa) * 0.85h);
                    float2 cell = float2(uv2.x / 1.4, uv2.y / 2.2);
                    float2 ci = floor(cell);
                    float2 cf = (frac(cell) - 0.5) * float2(1.4, 2.2);
                    float wh = PixHash2(ci + seed * 3.0);
                    float win = SrBox(cf - float2(0.0, -0.1), float2(0.22, 0.4));
                    half hasW = wh > 0.45 ? 1.0h : 0.0h;
                    c = lerp(c, ink, SrFill(win - 0.06, aa) * hasW);
                    half3 pane = wh > 0.85 ? NlHex(255, 240, 140) * 1.4h : NlHex(44, 64, 46);
                    c = lerp(c, pane, SrFill(win, aa) * hasW);
                    c = lerp(c, ink, SrFill(abs(frac(uv2.x / 4.6) * 4.6 - 2.3) - 2.28, aa) * 0.6h);   // vertical seams
                    // printed detail like the reference: thin panel lines, a pipe running up, moss creeping down from each storey
                    c = lerp(c, lerp(c, ink, 0.5h), SrLine(frac(uv2.y / 1.1) * 1.1 - 0.55, 0.012, aa) * 0.6h);
                    float pipeX = frac(uv2.x / 3.1 + seed * 0.37) * 3.1 - 0.9;
                    half pipe = SrFill(abs(pipeX) - 0.09, aa);
                    c = lerp(c, lerp(NlHex(70, 80, 54), NlHex(150, 150, 96), (half)step(pipeX, -0.02)), pipe);
                    c = lerp(c, ink, SrLine(abs(pipeX) - 0.09, 0.008, aa));
                    float mz = VsWash(float2(uv2.x * 0.6 + seed, floor(uv2.y / 2.2))) - 0.55 + (0.35 - frac(uv2.y / 2.2) * 2.2) * 0.9;
                    c = lerp(c, VsPrint(NlHex(96, 146, 58), l, pp * 0.6, 2.4, aa * 0.6), SrFill(-mz, aa) * 0.9h);
                }
                else if (kind == 4)
                {
                    // a dome: bright cap, halftone flank, a hard highlight spot, a seam ring
                    c = VsPrint(base, saturate(l + 0.1), pp * 0.5, 2.6, aa * 0.5);
                    half hl = (half)smoothstep(0.93, 0.96, dot(n, normalize(_VsLight.xyz + float3(0, 0.6, 0))));
                    c = lerp(c, NlHex(255, 236, 190), hl);
                }
                else if (kind == 5)
                {
                    c = base * (half)(l > 0.5 ? 1.0 : 0.7);
                }
                else if (kind == 6)
                {
                    c = base * 1.8h;
                    rimInk = 0;
                }
                else if (kind == 8)
                {
                    c = base;
                    rimInk = 0;
                }
                else if (kind == 9)
                {
                    c = VsPrint(base, l, pp, 3.0, aa);
                }
                else
                {
                    c = VsPrint(base, l, pp * 0.5, 2.2, aa * 0.5);
                }

                c = lerp(c, ink, rimInk * 0.85h);
                c *= 1.0h + VsGrain(suv * _ScreenParams.xy * 0.5) * 0.05h;

                if (_Slab > 0.5 && kind != 6)
                {
                    // the mist: grows with depth below the runner, a little with distance - capped (never a white-out)
                    float below = _VsMist.w - wp.y;
                    half mist = (half)saturate(smoothstep(4.0, 70.0, below) * 0.85 + smoothstep(60.0, 260.0, i.viewD) * 0.25);
                    c = lerp(c, (half3)_VsMist.rgb, mist * (half)_MistMax);
                    // calm round the runner keeps the track first
                    float2 dd = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
                    half nearR = (half)(1.0 - smoothstep(0.08, 0.34, length(dd)));
                    half lum = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                    half calm = saturate((half)_Veil * (0.4h + 0.8h * nearR));
                    c = lerp(c, lerp(c, lum.xxx, 0.4h) * 0.85h + (half3)_VsMist.rgb * 0.15h, calm);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
