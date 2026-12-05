// "Las Vegas Grand Prix" (3.15, design 19): everything 3D that is not a leg, in comic-book style - flat cel shading in
// three bands, bold ink on face edges - and, for the baked panorama, the NIGHT LIGHTS of every surface. One shader, no
// textures. Used two ways (_Mode):
//   0 PROP    the casino blocks below the track (VegasController): a depth slab behind the track, feet rooted far below,
//             sinking with depth into the painting; dimmed at night with their own lights on
//   1 BAKE    the panorama diorama (VegasBaker): global _VgBakeMask 0 = the day colour (with distance haze), 1 = the mask
//             (r solid, g water, b what moves there), 2 = the night lights (rgb emission)
// Mesh data (ChKit): colour rgb = the paint (sRGB), a = a per-kind value; uv0 = (kind, seed); uv1 = face coordinates in
// metres; uv2 = the face's size (edges get ink); uv3.x = 1 a rooted foot.
//   kinds: 0 paint  1 casino podium  2 hotel glass  3 resort stucco  4 roof  5 water  6 palms  7 ground  10 lattice
//          (a > 0.5 lit gold at night)  12 lawn  13 race track (a: 0 plain, 0.5 kerb left, 1 kerb right, 0.75 pit lane)
//          14 barrier wall + boards  15 grandstand crowd  16 pit garages  17 LED screen  18 the Sphere's skin  19 mountain
//          20 neon (a = hue)  21 black glass (the Luxor)  22 globe sign;  roof (4) with a = 0.5: a parking deck with cars
Shader "VegasCheckpoint/Prop"
{
    Properties
    {
        _Mode ("Mode (0 prop, 1 bake)", Float) = 0
        _InkPx ("Ink width (pixels)", Float) = 1.5
        _Veil ("Calm round the runner", Range(0, 1)) = 0.3
        _Haze ("Sink into the painting with depth", Range(0, 1)) = 0.85
        _FaceScale ("Face metres per object unit x object scale (props)", Float) = 4
        _BaseColor ("Base Colour (alpha = fade)", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+40" }
        Pass
        {
            Name "VgProp"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            // full precision from here on: FXC (d3d11 with mobile emulation) miscompiles this long fragment in min16 ("Incompatible
            // min precision type ... Expected int or uint"); the shader only bakes the panorama and draws a few far blocks
            #undef half
            #define half float
            #undef half2
            #define half2 float2
            #undef half3
            #define half3 float3
            #undef half4
            #define half4 float4
            #include "Assets/VegasCheckpoint/Shaders/VgCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float _InkPx;
                float _Veil;
                float _Haze;
                float _FaceScale;
                half4 _BaseColor;
            CBUFFER_END

            float4 _VgBakeCam;     // xyz the viewpoint
            float4 _VgBakeSun;     // xyz direction to the sun
            float _VgBakeMask;     // 0 colour, 1 mask, 2 lights
            float4 _VgBakeTrack;   // x the start line's s, y the circuit's length, z the Strip's x, w the city's radius

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                float2 uv3 : TEXCOORD3;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float4 kind : TEXCOORD3;
                float2 size : TEXCOORD4;
            };

            float4 SlabClip(float3 wp)
            {
                float3 vp = TransformWorldToView(wp);
                if (_VgSlab.w > 0.0)
                {
                    float d = -vp.z;
                    float k = saturate((d - _VgSlab.x) / max(_VgSlab.y - _VgSlab.x, 1e-3));
                    vp.z = -(_VgSlab.z + k * _VgSlab.w);
                }
                return TransformWViewToHClip(vp);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                int mode = (int)(_Mode + 0.5);
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                float fk = mode == 1 ? 1.0 : _FaceScale * length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float2 face = v.uv1 * fk;
                if (mode == 0 && v.uv3.x > 0.5)
                {
                    float deepY = min(wp.y, _VgAir.w - 150.0);
                    face.y -= (wp.y - deepY) * _FaceScale;
                    wp.y = deepY;
                }
                o.positionWS = wp;
                o.positionCS = mode == 0 ? SlabClip(wp) : TransformWorldToHClip(wp);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.kind = float4(v.uv0, face);
                o.size = v.uv2 * fk;
                return o;
            }

            // ---------------------------------------------------------------- the ground (bake): streets, lots, desert
            half3 Ground(float2 g, float pxm, out half3 e)
            {
                e = 0;
                float r = length(g);
                float bb = atan2(g.x, g.y);
                float edge = _VgBakeTrack.w + 260.0 * sin(bb * 3.0 + 1.3) + 140.0 * sin(bb * 7.0) + 700.0 * max(0.0, cos(bb));   // = VegasBaker.Edge
                // the desert beyond the city: sand, washes, creosote scrub
                if (r > edge)
                {
                    half3 sand = lerp(NlHex(218, 186, 140), NlHex(200, 160, 118), (half)SrNoise2(g * 0.0016));
                    float2 sq = floor(g / 9.0);
                    half bush = (half)step(0.86, NlHash(sq)) * (half)saturate(1.5 - pxm / 3.0);
                    sand = lerp(sand, NlHex(132, 136, 96), bush);
                    sand = lerp(sand, NlHex(232, 210, 168), (half)smoothstep(0.62, 0.7, SrNoise2(g * 0.004 + 7.0)) * 0.6h);   // dry washes
                    // a highway out of town now and then, lit at night
                    float hw = abs(frac(atan2(g.x, g.y) / 6.2831853 * 6.0 + 0.08) - 0.5) * 6.2831853 / 6.0 * r;
                    if (hw < 14.0) { sand = NlHex(96, 96, 104); e = NlHex(255, 170, 80) * (half)step(0.7, frac(r / 40.0)) * 0.5h; }
                    return sand;
                }
                half3 c = 0;
                // Las Vegas Boulevard: a wide avenue with a planted median
                float sx = abs(g.x - _VgBakeTrack.z);
                if (sx < 26.0)
                {
                    c = NlHex(84, 86, 96);
                    if (sx < 4.0) c = NlHex(150, 168, 110);
                    else if (abs(sx - 13.0) < 0.3 + pxm * 0.5 && frac(g.y / 10.0) < 0.5) c = NlHex(236, 234, 226);
                    e = NlHex(255, 214, 150) * 0.35h;                                   // the Strip is lit like day
                    e += NlHex(255, 230, 190) * (half)step(0.8, frac(g.y / 22.0)) * (half)step(abs(sx - 24.0), 1.5) * 1.5h;
                    return c;
                }
                // superblocks: 240 m apart, 26 m streets with sidewalks, lane dashes, street lights
                float2 cell = frac((g + 13.0) / 240.0) * 240.0;
                bool stX = cell.x < 26.0, stZ = cell.y < 26.0;
                if (stX || stZ)
                {
                    float across = stX ? cell.x : cell.y;
                    float along = stX ? g.y : g.x;
                    c = NlHex(90, 92, 102);
                    if (across < 3.0 || across > 23.0) c = NlHex(196, 188, 174);
                    else if (abs(across - 13.0) < 0.25 + pxm * 0.5 && frac(along / 9.0) < 0.5 && !(stX && stZ)) c = NlHex(236, 214, 120);
                    // street lights along both kerbs, and traffic: headlights one way, tail lights the other
                    half lamp = (half)step(0.86, frac(along / 30.0)) * (half)step(abs(across - 3.5), 1.2);
                    lamp = max(lamp, (half)step(0.86, frac(along / 30.0 + 0.5)) * (half)step(abs(across - 22.5), 1.2));
                    e = NlHex(255, 172, 84) * lamp * 1.4h + NlHex(255, 160, 80) * 0.12h;
                    float2 tq = float2(frac(along / 17.0 + NlHash1(floor(along / 17.0)) * 0.3), across);
                    half car = (half)step(0.7, NlHash(float2(floor(along / 17.0), floor(across / 5.0)))) * (half)step(5.0, across) * (half)step(across, 21.0);
                    e += (across < 13.0 ? NlHex(255, 244, 220) : NlHex(255, 50, 40)) * car * (half)step(tq.x, 0.25) * 1.2h;
                    return c;
                }
                // a lot: parking (stall lines) or a plaza (warm pavers) or a garden
                float2 bi = floor((g + 13.0) / 240.0);
                float bh = NlHash(bi + 3.0);
                if (bh < 0.3)
                {
                    c = NlHex(170, 170, 168);
                    float2 lq = frac(cell / float2(5.4, 18.0));
                    c = lerp(c, NlHex(236, 236, 232), (half)(step(lq.x, 0.08) * step(0.12, lq.y) * step(lq.y, 0.88)) * (half)saturate(1.5 - pxm / 0.6));
                    // parked cars in most stalls: candy colours, a dark windscreen, a pale roof
                    float2 st = floor(cell / float2(5.4, 9.0));
                    float ch = NlHash(st + bi * 7.0);
                    float2 cq = frac(cell / float2(5.4, 9.0)) - 0.5;
                    if (ch < 0.72 && abs(cq.x) < 0.3 && abs(cq.y) < 0.36)
                    {
                        float k = frac(ch * 13.7);
                        half3 paint = k < 0.2 ? NlHex(240, 240, 236) : k < 0.35 ? NlHex(40, 42, 50) : k < 0.5 ? NlHex(190, 196, 204)
                                    : k < 0.62 ? NlHex(230, 60, 70) : k < 0.74 ? NlHex(50, 110, 220) : k < 0.84 ? NlHex(250, 200, 60) : k < 0.92 ? NlHex(60, 170, 120) : NlHex(240, 120, 190);
                        c = paint;
                        c = lerp(c, NlHex(40, 52, 70), (half)(step(abs(cq.y + 0.12), 0.08) * step(abs(cq.x), 0.24)));
                        c = lerp(c, min(paint * 1.2 + 0.08, 1.0), (half)(step(abs(cq.y - 0.06), 0.1) * step(abs(cq.x), 0.2)));
                    }
                    e = NlHex(255, 190, 120) * (half)step(0.94, frac(cell.x / 60.0)) * (half)step(0.9, frac(cell.y / 60.0)) * 1.2h;
                }
                else if (bh < 0.75)
                {
                    c = lerp(NlHex(218, 198, 170), NlHex(204, 182, 156), lerp((half)step(0.5, frac((cell.x + cell.y) / 6.0)), 0.5h, (half)saturate(pxm / 2.0)));   // pavers (no moire far off)
                    float2 pq = frac(cell / 40.0) - 0.5;
                    c = lerp(c, NlHex(110, 160, 90), (half)step(length(pq), 0.12));                                          // round planters
                    c = lerp(c, NlHex(70, 190, 220), (half)step(NlHash(bi + 11.0), 0.3) * (half)step(max(abs(cell.x - 120.0), abs(cell.y - 120.0) * 1.6), 28.0));   // a pool
                    e = NlHex(255, 200, 140) * 0.1h;
                }
                else c = NlHex(132, 170, 104);
                return c;
            }

            // ---------------------------------------------------------------- the race track (bake)
            half3 Track(float2 f, float2 fs, half a, float3 wp, float pxm, out half3 e)
            {
                float W = fs.x;
                float x = f.x, s = f.y;
                bool pit = abs((float)a - 0.75) < 0.12;
                half3 c = pit ? NlHex(112, 114, 122) : NlHex(66, 68, 78);
                // rubber laid down on the racing line, tyre marks
                c = lerp(c, c * 0.82h, (half)(1.0 - smoothstep(0.0, W * 0.3, abs(x - W * 0.5 - 2.0 * sin(s * 0.004)))) * 0.6h);
                c *= (half)(0.95 + 0.08 * SrNoise2(float2(x * 0.6, s * 0.08)));
                half3 white = NlHex(244, 244, 240);
                // white lines at both edges (the pit lane: a dashed centre line too)
                half lines = SrFill(min(x, W - x) - 0.9, pxm);
                if (pit) lines = max(lines, SrFill(abs(x - W * 0.5) - 0.3, pxm) * (half)step(frac(s / 8.0), 0.5));
                c = lerp(c, white, lines * (half)step(0.3, min(x, W - x)));
                // kerbs on the inside of the corners: red and white stripes along, a green run-off line behind
                if (!pit && (float)a > 0.25)
                {
                    bool left = (float)a < 0.75;
                    float kd = left ? x : W - x;
                    half kerb = SrFill(kd - 2.6, pxm);
                    half3 kc = step(0.5, frac(s / 3.2)) > 0.5 ? NlHex(226, 36, 46) : white;
                    c = lerp(c, kc, kerb);
                }
                // the start / finish line: a checkered band across; the grid's boxes behind it, staggered
                float ds = s - _VgBakeTrack.x;
                ds -= _VgBakeTrack.y * round(ds / _VgBakeTrack.y);
                if (!pit)
                {
                    if (abs(ds) < 2.4)
                    {
                        float2 cq = floor(float2(x, ds + 2.4) / 1.2);
                        c = lerp(c, fmod(cq.x + cq.y, 2.0) < 0.5 ? white : NlHex(30, 30, 34), (half)step(1.0, min(x, W - x)));
                    }
                    else if (ds < 0.0 && ds > -16.0 * 10.5)
                    {
                        float k = floor(-ds / 8.0);
                        float sl = -ds - k * 8.0;
                        bool leftSlot = fmod(k, 2.0) < 0.5;
                        float sx = leftSlot ? x - W * 0.25 : x - W * 0.75;
                        half box = SrFill(abs(sl - 1.0) - 0.25, pxm) * SrFill(abs(sx) - 3.0, pxm);
                        box = max(box, SrFill(abs(abs(sx) - 3.0) - 0.25, pxm) * SrFill(abs(sl - 2.2) - 1.2, pxm));
                        c = lerp(c, white, box);
                    }
                }
                // floodlit at night: the asphalt glows cool, the lines and kerbs brighter
                e = NlHex(150, 160, 190) * 0.28h + (c - NlHex(66, 68, 78)) * 0.5h;
                return c;
            }

            half4 frag(Varyings i) : SV_Target
            {
                int mode = (int)(_Mode + 0.5);
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                if (mode == 0) clip(VgAt(suv) - 0.5h);
                float3 wp = i.positionWS;
                float3 n = normalize(i.normalWS);
                int kind = (int)(i.kind.x + 0.5);
                float seed = i.kind.y;
                float2 f = i.kind.zw;
                float2 fs = i.size;
                half3 base = SrLin(i.color.rgb);
                half av = i.color.a;
                float pxm = max(max(fwidth(f.x), fwidth(f.y)), 1e-4);
                float aa = pxm;
                half detail = (half)saturate(1.8 - pxm / 0.3);
                bool bake = mode == 1;

                float3 L = normalize(bake ? _VgBakeSun.xyz : (_VgLight.xyz + float3(0, 1e-4, 0)));
                float3 V = bake ? normalize(_VgBakeCam.xyz - wp) : -UNITY_MATRIX_V[2].xyz;
                float ndl = dot(n, L);
                half band = ndl > 0.32 ? 1.0h : ndl > -0.08 ? 0.86h : 0.7h;
                if (n.y > 0.7) band = 1.05h;
                half3 tone = lerp(half3(0.76h, 0.8h, 1.0h), half3(1.0h, 1.0h, 1.0h), (half)saturate((band - 0.7h) / 0.3h));
                half3 c = base;
                half3 e = 0;                 // the night lights
                half water = 0;
                half id = 0;                 // what moves there (mask bakePass b)
                bool edges = true;
                float hTop = fs.y - f.y;
                float wh = NlHash(float2(seed * 3.1, floor(f.x / 3.0) + floor(f.y / 3.6) * 17.0));

                if (kind == 1)
                {
                    // CASINO PODIUM: stucco, a glowing marquee band along the top, arched entrances, a few rows of windows
                    float fl = 4.2;
                    half3 neon = VgHue(frac(seed * 0.137));
                    neon = lerp(neon, half3(1.0h, 0.9h, 0.6h), 0.25h);
                    if (hTop < 3.2 && hTop > 0.6)
                    {
                        half bandM = SrFill(abs(hTop - 1.9) - 1.1, aa);
                        c = lerp(c, lerp(NlHex(40, 30, 50), neon, 0.35h), bandM);
                        float bq = frac(f.x / 1.6);
                        half bulb = (half)step(0.5, bq) * bandM;
                        e += neon * bandM * 1.4h + half3(1.0h, 0.95h, 0.8h) * bulb * 0.6h;
                        id = (half)lerp((float)id, 1.0, step(0.5, (float)bandM) * step(0.5, frac(seed * 0.31)));
                    }
                    else if (f.y < 7.0 && f.y >= 0.0)
                    {
                        float2 aq = float2(frac(f.x / 9.0) * 9.0 - 4.5, f.y - 3.0);
                        float arch = min(SrBox(aq, float2(2.4, 3.0)), length(aq - float2(0.0, 3.0)) - 2.4);
                        half door = SrFill(arch, aa) * (half)step(3.0, min(f.x, fs.x - f.x));
                        c = lerp(c, NlHex(60, 44, 40), door * detail);
                        e += NlHex(255, 200, 120) * door * 1.2h;
                    }
                    else if (hTop > 3.2)
                    {
                        float2 wq = float2(frac(f.x / 3.0) * 3.0 - 1.5, frac((f.y - 7.0) / fl) * fl - fl * 0.5);
                        half win = SrFill(SrBox(wq, float2(0.9, 1.0)), aa) * detail * (half)step(1.5, min(f.x, fs.x - f.x));
                        c = lerp(c, NlHex(70, 86, 110), win);
                        e += NlHex(255, 206, 140) * win * (half)step(0.45, wh) * 0.8h;
                    }
                }
                else if (kind == 2)
                {
                    // HOTEL GLASS: floors of windows, mullions, a sky shine band; lit windows and a coloured crown at night
                    float bay = 2.2, fl = 3.3;
                    float2 g2 = float2(frac(f.x / bay), frac(f.y / fl));
                    c *= (half)(0.9 + 0.2 * smoothstep(0.0, max(fs.y, 1.0), f.y));
                    half span = SrFill(abs(g2.y - 0.1) - 0.1, pxm / fl) * detail;
                    half mull = SrLine(g2.x - 0.5, 0.05, pxm / bay) * detail;
                    c = lerp(c, c * 0.7h, span * 0.7h);
                    c = lerp(c, c * 1.4h + 0.02h, mull * 0.5h);
                    float sh = frac((f.x * 0.55 + f.y * 0.3) / 30.0 + seed);
                    c = lerp(c, c * 1.35h + NlHex(40, 52, 70), (half)step(sh, 0.1) * 0.55h);
                    half lit = (half)step(0.42, NlHash(float2(floor(f.x / bay) + seed * 7.0, floor(f.y / fl))));
                    half3 wc = lerp(NlHex(255, 214, 150), NlHex(210, 230, 255), (half)step(0.7, frac(seed * 0.71)));
                    e += wc * lit * (1.0h - span) * 0.75h;
                    half3 crown = VgHue(frac(seed * 0.173 + 0.5));
                    half cr = SrFill(abs(hTop - 2.0) - 1.4, aa) * (half)step(30.0, fs.y);
                    e += crown * cr * 2.0h;
                    c = lerp(c, lerp(c, crown, 0.25h), cr);
                    // a vertical neon stripe up the corner on some towers (chasing)
                    half strip = SrFill(min(f.x, fs.x - f.x) - 1.2, aa) * (half)step(0.6, frac(seed * 0.53));
                    e += crown * strip * 1.6h;
                    if (strip > 0.5h) id = 1.0h;
                }
                else if (kind == 3)
                {
                    // RESORT STUCCO (Caesars white, cream, sand): window strips per floor, balconies' shadow, uplit at night
                    float fl = 3.4;
                    float yf = frac(f.y / fl);
                    bool inner = min(f.x, fs.x - f.x) > 1.6 && f.y > 8.0 && hTop > 3.0;
                    half strip = (half)(step(0.25, yf) * step(yf, 0.7)) * (half)inner * detail;
                    c = lerp(c, NlHex(98, 110, 130), strip * 0.85h);
                    c = lerp(c, c * 0.62h, SrLine(yf - 0.72, 0.03, pxm / fl) * (half)inner * detail);
                    half lit = (half)step(0.4, NlHash(float2(floor(f.x / 4.0) + seed * 5.0, floor(f.y / fl))));
                    e += NlHex(255, 210, 150) * strip * lit * 0.7h;
                    e += NlHex(255, 196, 120) * (half)exp(-max(f.y, 0.0) / 18.0) * 0.5h;           // uplighting
                    e += NlHex(255, 220, 160) * SrFill(hTop - 1.5, aa) * 0.9h;                     // the lit cornice
                }
                else if (kind == 4)
                {
                    float ed = min(min(f.x, fs.x - f.x), min(f.y, fs.y - f.y));
                    c *= (half)(0.94 + 0.08 * SrNoise2(wp.xz * 0.5));
                    c = lerp(c, c * 0.72h, SrFill(ed - 0.8, aa) * (half)step(0.25, ed));
                    float2 vq = frac(wp.xz / 9.0 + seed) - 0.5;
                    c = lerp(c, NlHex(170, 170, 170), SrFill(SrBox(vq, float2(0.1, 0.07)), aa / 9.0) * (half)step(0.6, NlHash(floor(wp.xz / 9.0) + seed)) * detail);
                    e += NlHex(255, 120, 60) * SrFill(ed - 0.5, aa) * (half)step(0.92, frac(seed * 0.37)) * 0.4h;   // a red roof-edge light
                    // membrane panel seams, and skylight rows on some roofs (lit at night)
                    float2 rq = frac(wp.xz / 6.0);
                    c = lerp(c, c * 0.9h, (half)saturate(step(rq.x, 0.04) + step(rq.y, 0.04)) * detail * 0.6h);
                    if (frac(seed * 0.71) < 0.35)
                    {
                        float2 sk = frac(wp.xz / float2(14.0, 5.0));
                        half skyl = (half)(step(abs(sk.x - 0.5), 0.3) * step(abs(sk.y - 0.5), 0.12)) * (half)step(4.0, ed) * detail;
                        c = lerp(c, NlHex(140, 190, 220), skyl);
                        e += NlHex(255, 220, 170) * skyl * 0.8h;
                    }
                    if (abs((float)av - 0.5) < 0.1)
                    {
                        // a PARKING DECK (garages): stall lines and parked cars in candy colours, lamp posts lit at night
                        float2 sz = float2(5.4, 9.0);
                        float2 cq = frac(wp.xz / sz) - 0.5;
                        float2 st = floor(wp.xz / sz);
                        c = NlHex(150, 150, 154);
                        c = lerp(c, NlHex(236, 236, 232), (half)step(0.44, abs(cq.x)) * detail);
                        float ch = NlHash(st + seed);
                        if (ch < 0.68 && abs(cq.x) < 0.3 && abs(cq.y) < 0.36)
                        {
                            float k = frac(ch * 13.7);
                            half3 paint = k < 0.2 ? NlHex(240, 240, 236) : k < 0.35 ? NlHex(40, 42, 50) : k < 0.5 ? NlHex(190, 196, 204)
                                        : k < 0.62 ? NlHex(230, 60, 70) : k < 0.74 ? NlHex(50, 110, 220) : k < 0.84 ? NlHex(250, 200, 60) : k < 0.92 ? NlHex(60, 170, 120) : NlHex(240, 120, 190);
                            c = paint;
                            c = lerp(c, NlHex(40, 52, 70), (half)(step(abs(cq.y + 0.12), 0.08) * step(abs(cq.x), 0.24)));
                        }
                        c = lerp(c, c * 0.72h, SrFill(ed - 1.0, aa));
                        float2 lp = frac(wp.xz / 27.0) - 0.5;
                        e += NlHex(255, 200, 130) * (half)exp(-dot(lp, lp) * 900.0) * 1.6h + NlHex(255, 190, 120) * 0.06h;
                    }
                }
                else if (kind == 5)
                {
                    water = 1;
                    c *= (half)(0.96 + 0.06 * SrNoise2(wp.xz * 0.05));
                    e += lerp(NlHex(40, 70, 140) * 0.25h, NlHex(60, 200, 255) * 0.55h, (half)step(0.5, (float)av));   // pools glow, the lake reflects
                    edges = false;
                }
                else if (kind == 6)
                {
                    float cl = SrNoise2(wp.xz * 0.5 + wp.y * 0.6 + seed * 3.0);
                    c *= (half)(0.84 + 0.24 * step(0.5, cl));
                    e += NlHex(120, 255, 170) * 0.05h;
                    edges = false;
                }
                else if (kind == 7)
                {
                    c = Ground(wp.xz, pxm, e);
                    band = 1.0h;
                    tone = 1.0h;
                    edges = false;
                }
                else if (kind == 10)
                {
                    // LATTICE: diagonal bracing in panels; the Eiffel tower sparkles gold at night (colour alpha > 0.5)
                    float ph = max(min(fs.y, 6.0), 0.5);
                    float2 lq = float2(frac(f.x / ph), frac(f.y / ph));
                    float dd = min(abs(lq.x - lq.y), abs(1.0 - lq.x - lq.y)) * ph;
                    float chord = min(min(f.y, fs.y - f.y), min(f.x, fs.x - f.x));
                    half bars = max(SrFill(dd - ph * 0.09, pxm), SrFill(chord - ph * 0.14, pxm));
                    c = lerp(c * 0.45h, c, bars);
                    if (av > 0.5h) e += NlHex(255, 190, 90) * bars * 1.3h;
                    else if (av > 0.2h) { e += VgHue(frac(f.x / 40.0)) * bars * 1.2h; id = 1.0h; }   // the High Roller's rim
                    edges = false;
                }
                else if (kind == 12)
                {
                    c *= (half)(0.92 + 0.1 * SrNoise2(wp.xz * 0.05));
                    c = lerp(c, c * 1.08h, (half)step(0.5, frac(wp.x / 12.0)) * 0.5h);   // mowing stripes
                    e += NlHex(80, 200, 120) * 0.04h;
                    edges = false;
                }
                else if (kind == 13)
                {
                    c = Track(f, fs, av, wp, pxm, e);
                    band = 1.0h;
                    tone = 1.0h;
                    edges = false;
                    id = (half)(0.25 * step(0.12, abs((float)av - 0.75)));
                }
                else if (kind == 14)
                {
                    // BARRIER: grey concrete wall, a row of sponsor boards along the top, a debris fence's dark posts above
                    float bd = floor(f.x / 14.0);
                    half3 board = VgHue(frac(NlHash1(bd + seed) * 3.0) );
                    board = lerp(board, half3(1.0h, 1.0h, 1.0h), (half)step(0.6, NlHash1(bd * 1.7 + seed)) * 0.7h);
                    half bm = (half)step(0.35, f.y / max(fs.y, 0.1));
                    c = lerp(NlHex(198, 198, 194), lerp(NlHex(28, 30, 40), board, 0.55h), bm);
                    e += board * bm * 0.9h;
                    edges = false;
                }
                else if (kind == 15)
                {
                    // GRANDSTAND: tiers of fans in every colour (team shirts, caps, flags), the tier edges shadowed
                    float tier = 0.85;
                    float ty = frac(f.y / tier);
                    float2 pq = float2(f.x / 0.55, floor(f.y / tier));
                    float ph2 = NlHash(floor(pq) + seed);
                    half3 fan = VgHue(ph2 * 1.7);
                    fan = lerp(fan, NlHex(236, 226, 210), (half)step(0.55, frac(ph2 * 5.3)) * 0.7h);
                    fan = lerp(fan, NlHex(226, 36, 46), (half)step(0.86, frac(ph2 * 9.1)));
                    half seat = (half)step(0.25, ty);
                    c = lerp(NlHex(120, 124, 136), fan, seat * (half)step(0.15, NlHash(floor(pq) + 7.0)));
                    c = lerp(c, c * 0.55h, (half)(1.0 - step(0.22, ty)));
                    c = lerp(c, NlHex(110, 116, 128), (half)saturate(1.0 - detail));
                    e += c * 0.55h + NlHex(255, 255, 255) * (half)step(0.985, NlHash(floor(pq) + 13.0)) * 1.5h;   // floodlit, a phone or two
                    band = max(band, 0.9h);
                    edges = false;
                }
                else if (kind == 16)
                {
                    // PIT GARAGES: white building, a garage per team (a door in the team's colour), a glass top floor
                    float gw = 12.0;
                    float gi = floor(f.x / gw);
                    float gx = frac(f.x / gw) * gw;
                    half3 team = VgHue(frac(gi * 0.137 + 0.05));
                    half door = SrFill(SrBox(float2(gx - gw * 0.5, f.y - 2.6), float2(gw * 0.36, 2.4)), aa) * (half)step(fs.y - f.y, fs.y);
                    c = lerp(NlHex(236, 236, 232), lerp(team, NlHex(40, 40, 46), 0.35h), door * detail);
                    half topF = (half)step(6.0, f.y);
                    c = lerp(c, NlHex(70, 96, 126), topF * (half)step(f.y, fs.y - 1.0));
                    e += team * door * 1.1h + NlHex(220, 236, 255) * topF * (half)step(f.y, fs.y - 1.0) * 0.6h;
                }
                else if (kind == 17)
                {
                    // LED SCREEN: what plays on it moves (VgBackdrop); here its average glow
                    half frame = SrFill(min(min(f.x, fs.x - f.x), min(f.y, fs.y - f.y)) - 0.8, aa);
                    c = lerp(base * 0.85h + 0.05h, NlHex(20, 20, 26), frame);
                    e += base * 1.4h * (1.0h - frame);
                    id = (half)(0.75 * (1.0 - step(0.5, (float)frame)));
                    band = 1.0h; tone = 1.0h;
                    edges = false;
                }
                else if (kind == 18)
                {
                    // THE SPHERE: a skin of LED pucks (the eye is drawn live by VgBackdrop)
                    c = NlHex(54, 56, 66);
                    id = 0.5h;
                    band = 1.0h; tone = 1.0h;
                    edges = false;
                }
                else if (kind == 19)
                {
                    // MOUNTAINS: red-brown desert ridges, strata, a lighter sunlit face
                    float st = SrNoise2(float2(wp.x * 0.002, wp.y * 0.02));
                    c *= (half)(0.86 + 0.22 * step(0.5, st));
                    c = lerp(c, c * 1.15h, (half)step(0.55, SrNoise2(wp.xz * 0.0015)) * 0.5h);
                    edges = false;
                }
                else if (kind == 20)
                {
                    // NEON: a coloured tube / sign board; chases and cycles at night
                    half3 neon = VgHue(av);
                    c = lerp(neon, half3(1.0h, 1.0h, 1.0h), 0.3h);
                    e += neon * 2.0h;
                    id = 1.0h;
                    band = 1.0h; tone = 1.0h;
                    edges = false;
                }
                else if (kind == 22)
                {
                    // GLOBE SIGN (the reference's lit globes): deep blue, gold latitude rings and meridians, a bright LED band round
                    // its middle that chases at night
                    float lat = n.y, lon = atan2(n.z, n.x);
                    half3 gold = NlHex(250, 204, 96);
                    half3 led = VgHue(frac(seed * 0.29));
                    c = lerp(NlHex(26, 44, 130), NlHex(60, 90, 200), (half)saturate(lat * 0.5 + 0.5));
                    half ring = (half)step(abs(frac(lat * 3.0 + 0.5) - 0.5), 0.07);
                    half mer = (half)step(abs(frac(lon / 6.2831853 * 12.0) - 0.5), 0.07);
                    half gk = max(ring, mer);
                    half bk = (half)step(abs(lat), 0.24);
                    c = lerp(c, gold, gk);
                    c = lerp(c, lerp(led, half3(1.0h, 1.0h, 1.0h), 0.2h), bk);
                    e += gold * gk * 1.4h + led * bk * 2.2h + NlHex(40, 70, 200) * 0.5h;
                    id = (half)(step(0.5, (float)bk));
                    edges = false;
                }
                else if (kind == 21)
                {
                    // BLACK GLASS (the Luxor): dark, the sky reflected in bands, bright edges at night
                    c = NlHex(30, 32, 44) * (half)(0.9 + 0.3 * step(0.8, frac((f.x + f.y * 0.3) / 40.0)));
                    e += NlHex(255, 220, 160) * SrFill(min(f.x, fs.x - f.x) - 0.8, aa) * 0.8h;
                    edges = false;
                }

                // ---- cel light
                c *= band * tone;
                if ((float)band < 0.75 && edges)
                {
                    float hs = frac((f.x + f.y) / 0.9);
                    c = lerp(c, c * 0.84h, (half)step(0.78, hs) * detail * 0.7h);
                }
                half ink = 0;
                if (edges)
                {
                    float ed = min(min(f.x, fs.x - f.x), min(f.y, fs.y - f.y));
                    half big = (half)saturate(min(fs.x, fs.y) / pxm / 6.0 - 0.4);
                    ink = SrLine(ed, pxm * _InkPx * 0.5, pxm * 0.7) * big;
                }
                float rim = 1.0 - abs(dot(n, V));
                if (kind == 6 || kind == 18) ink = max(ink, (half)smoothstep(0.84, 0.94, rim));
                c = lerp(c, VgInk(), ink * 0.9h);

                if (mode == 1)
                {
                    float dist = length(wp - _VgBakeCam.xyz);
                    half hz = (half)(pow(smoothstep(200.0, 6000.0, dist), 0.8) * 0.78);
                    if (kind == 19) hz *= 0.55h;                       // the ridges keep their red-brown (Red Rock) through the haze
                    int bakePass = (int)(_VgBakeMask + 0.5);
                    if (bakePass == 1) return half4(1.0h, water, id, 1.0h);
                    if (bakePass == 2) return half4(e * 0.5h * (1.0h - hz * 0.45h), 1.0h);   // stored halved: lights up to 2
                    c = lerp(c, NlHex(226, 214, 196), hz);
                    return half4(c, 1.0h);
                }
                // PROP: dimmed at night with its own lights, sinking with depth into the painting
                c = c * VgNightTint() + e * VgGlow() * 0.7h;
                half deep = (half)smoothstep(6.0, 80.0, _VgAir.w - wp.y);
                half up = (half)smoothstep(0.46, 0.68, suv.y);
                half k = saturate(max(deep * (half)_Haze, up));
                c = lerp(c, VgPaintingAt(suv), k);
                c = VgCalm(c, suv, (half)_Veil);
                return half4(c, 1.0h);
            }
            ENDHLSL
        }
    }
}
