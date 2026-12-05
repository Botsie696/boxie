// "Chicago" (3.12, design 18): everything 3D that is not a leg, in comic-book style - flat cel shading in three bands,
// bold ink on every face edge (each face knows its own size), ink rims on round things. One shader, no textures.
// Used three ways (_Mode):
//   0 PROP    the city blocks, towers and autumn parks below the track (ChicagoController): drawn in a depth slab behind
//             the track (it can never hide a leg), feet rooted far below the runner, sinking with depth - and toward
//             the top of the screen - into the painting's own colour at that spot (they melt into the panorama)
//   1 BAKE    the panorama diorama (ChicagoBaker renders it once into ChCity.png): atmospheric haze with distance from
//             the viewpoint; with the global _ChBakeMask = 1 it writes the mask instead (r = solid, g = open water)
//   2 CORNER  the turn-corner props (water tower, autumn maples, lamps): normal depth, CornerPropFader fades _BaseColor.a,
//             leaves sway a little
// Mesh data (ChMesh): colour rgb = the paint (sRGB), a = a per-kind value; uv0 = (kind, seed); uv1 = the face's own
// coordinates in metres (x across, y up; roofs x / z); uv2 = the face's size in metres (edges get ink).
//   kinds: 0 paint  1 brick facade  2 glass curtain wall  3 art deco stone  4 roof  5 water  6 foliage  7 ground (bake)
//          8 Hancock bracing  9 Marina City scallops  10 steel lattice  11 wooden water tank  12 park lawn
Shader "ChicagoCheckpoint/Prop"
{
    Properties
    {
        _Mode ("Mode (0 prop, 1 bake, 2 corner)", Float) = 0
        _InkPx ("Ink width (pixels)", Float) = 1.5
        _Veil ("Calm round the runner", Range(0, 1)) = 0.3
        _Haze ("Sink into the painting with depth", Range(0, 1)) = 0.85
        _Sway ("Leaves in the wind (corner props)", Range(0, 2)) = 1
        _FaceScale ("Face metres per object unit x object scale (props, corners)", Float) = 4
        _BaseColor ("Base Colour (alpha = fade)", Color) = (1, 1, 1, 1)
        _EmissionColor ("Emission", Color) = (1, 1, 1, 1)
        [HideInInspector] _Surface ("__surface", Float) = 0
        [HideInInspector] _Blend ("__blend", Float) = 0
        [HideInInspector] _SrcBlend ("__src", Float) = 1
        [HideInInspector] _DstBlend ("__dst", Float) = 0
        [HideInInspector] _SrcBlendAlpha ("__srcA", Float) = 1
        [HideInInspector] _DstBlendAlpha ("__dstA", Float) = 0
        [HideInInspector] _ZWrite ("__zw", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+40" }
        Pass
        {
            Name "ChProp"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            Cull Back
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/ChicagoCheckpoint/Shaders/ChCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Mode;
                float _InkPx;
                float _Veil;
                float _Haze;
                float _Sway;
                float _FaceScale;
                half4 _BaseColor;
                half4 _EmissionColor;
            CBUFFER_END

            // the bake (ChicagoBaker): viewpoint, sun, mask pass, the river and the lake shore for the ground
            float4 _ChBakeCam;       // xyz the viewpoint
            float4 _ChBakeSun;       // xyz direction to the sun
            float _ChBakeMask;       // 1 = write the mask
            float4 _ChRiverSeg[16];  // xy start, zw end of the river's segments (x east, z north)
            float4 _ChRiverInfo;     // x segment count, y half width, z lake shore x at z = 0, w shore slope (dx per dz)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv0 : TEXCOORD0;
                float2 uv1 : TEXCOORD1;
                float2 uv2 : TEXCOORD2;
                float2 uv3 : TEXCOORD3;   // x = 1: a rooted foot
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float4 kind : TEXCOORD3;   // xy kind, seed; zw face coordinates
                float2 size : TEXCOORD4;   // the face's size
            };

            float4 SlabClip(float3 wp)
            {
                float3 vp = TransformWorldToView(wp);
                if (_ChSlab.w > 0.0)
                {
                    float d = -vp.z;
                    float k = saturate((d - _ChSlab.x) / max(_ChSlab.y - _ChSlab.x, 1e-3));
                    vp.z = -(_ChSlab.z + k * _ChSlab.w);
                }
                return TransformWViewToHClip(vp);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 pos = v.positionOS.xyz;
                int mode = (int)(_Mode + 0.5);
                int kind = (int)(v.uv0.x + 0.5);
                // corner props: the leaves sway (weight in colour alpha on foliage)
                if (mode == 2 && kind == 6 && _Sway > 0.0)
                {
                    float3 org = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                    float ph = dot(org, float3(0.131, 0.071, 0.113));
                    float w = v.color.a * _Sway;
                    float t = _Time.y;
                    pos.x += sin(t * 0.9 + ph + pos.y * 0.7) * 0.05 * w;
                    pos.z += sin(t * 0.7 + ph * 1.7) * 0.04 * w;
                }
                float3 wp = TransformObjectToWorld(pos);
                // face metres: the bake is built in metres; props and corner props scale with their object
                float fk = mode == 1 ? 1.0 : _FaceScale * length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float2 face = v.uv1 * fk;
                if (mode == 0 && v.uv3.x > 0.5)
                {
                    // ROOTED: a foot is pulled far under the runner, wherever the path has gone - nothing floats
                    float deepY = min(wp.y, _ChAir.w - 150.0);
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

            // ---------------------------------------------------------------- the ground of the diorama (bake)
            float RiverDist(float2 g)
            {
                float best = 1e5;
                int n = (int)_ChRiverInfo.x;
                [loop] for (int k = 0; k < 16; k++)
                {
                    if (k >= n) break;
                    best = min(best, SrSeg(g, _ChRiverSeg[k].xy, _ChRiverSeg[k].zw));
                }
                return best;
            }

            half3 Ground(float2 g, float pxm, out half water)
            {
                water = 0;
                float shore = _ChRiverInfo.z + g.y * _ChRiverInfo.w + 14.0 * sin(g.y * 0.004) ;
                float toLake = g.x - shore;
                float rd = RiverDist(g) - _ChRiverInfo.y;
                if (toLake > 0.0 || rd < 0.0)
                {
                    water = 1;
                    half3 w = toLake > 0.0 ? NlHex(74, 186, 190) : NlHex(96, 190, 168);
                    // lighter near the banks, deeper out on the lake
                    w = lerp(w, w * 1.15h, (half)(1.0 - smoothstep(0.0, 18.0, toLake > 0.0 ? toLake : -rd)));
                    if (toLake > 0.0) w = lerp(w, NlHex(52, 150, 168), (half)smoothstep(200.0, 1400.0, toLake));
                    return w;
                }
                // the river walk: stone paving and a dark wall at the water
                if (rd < 7.0) return rd < 1.6 ? NlHex(70, 74, 82) : NlHex(196, 186, 168);
                // the lakefront: a sand beach, then Lake Shore Drive
                if (toLake > -40.0) return toLake > -22.0 ? NlHex(236, 214, 170) : NlHex(132, 196, 110);
                if (toLake > -60.0) return NlHex(92, 98, 108);
                // the street grid: 110 m pitch, 20 m streets, sidewalks, lane dashes, crosswalks
                float2 cell = frac((g + 10.0) / 110.0) * 110.0;      // 0..20 = the street
                float sx = cell.x, sz = cell.y;
                bool streetX = sx < 20.0, streetZ = sz < 20.0;
                half3 asphalt = NlHex(84, 90, 102);
                half3 walk = NlHex(178, 170, 156);
                half3 c = NlHex(138, 160, 100);                         // inside a block: grass (the gaps, the river parks)
                if (streetX || streetZ)
                {
                    c = asphalt;
                    float across = streetX ? sx : sz;
                    float along = streetX ? g.y : g.x;
                    // sidewalks along both sides
                    if (across < 3.5 || across > 16.5) c = walk;
                    // a dashed centre line
                    else if (abs(across - 10.0) < 0.25 + pxm * 0.5 && frac(along / 9.0) < 0.5 && !(streetX && streetZ)) c = NlHex(230, 214, 160);
                    // crosswalks at the corners
                    if (streetX && streetZ) c = asphalt;
                    float cw = streetX ? sz : sx;
                    if (!(streetX && streetZ) && ((cw > 20.0 && cw < 24.0) || (cw > 106.0)) && frac(across / 1.6) < 0.5 && across > 3.5 && across < 16.5) c = NlHex(220, 220, 212);
                }
                return c;
            }

            half4 frag(Varyings i) : SV_Target
            {
                int mode = (int)(_Mode + 0.5);
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                if (mode == 0) clip(ChAt(suv) - 0.5h);
                float3 wp = i.positionWS;
                float3 n = normalize(i.normalWS);
                int kind = (int)(i.kind.x + 0.5);
                float seed = i.kind.y;
                float2 f = i.kind.zw;                  // face coordinates (m)
                float2 fs = i.size;                    // face size (m)
                half3 base = SrLin(i.color.rgb);
                float pxm = max(max(fwidth(f.x), fwidth(f.y)), 1e-4);   // metres per pixel on this face
                float aa = pxm;
                half detail = (half)saturate(1.8 - pxm / 0.3);          // fine detail fades out when it would be sub-pixel
                bool bake = mode == 1;

                float3 L = normalize(bake ? _ChBakeSun.xyz : (_ChLight.xyz + float3(0, 1e-4, 0)));
                float3 V = bake ? normalize(_ChBakeCam.xyz - wp) : -UNITY_MATRIX_V[2].xyz;
                float ndl = dot(n, L);
                // three cel bands: lit, mid, shade (cool slate); roofs a touch brighter
                half band = ndl > 0.32 ? 1.0h : ndl > -0.08 ? 0.84h : 0.68h;
                if (n.y > 0.7) band = 1.06h;
                half3 tone = lerp(half3(0.74h, 0.82h, 1.0h), half3(1.0h, 1.0h, 1.0h), (half)saturate((band - 0.68h) / 0.32h));
                half3 c = base;
                half water = 0;
                bool edges = true;

                if (kind == 1)
                {
                    // BRICK: storeys of windows with cream lintels and sills, a shopfront at the street, a cornice
                    float bay = 3.4, fl = 3.6;
                    float hTop = fs.y - f.y;
                    c *= (half)(0.94 + 0.1 * NlHash(float2(floor(f.y / fl), seed)));
                    if (f.y < 4.4 && f.y >= 0.0 && bake)
                    {
                        float2 sq = float2(frac(f.x / 4.2) * 4.2 - 2.1, f.y - 2.1);
                        half shop = SrFill(SrBox(sq, float2(1.6, 1.6)), aa) * (half)step(1.2, min(f.x, fs.x - f.x));
                        c = lerp(c, NlHex(58, 92, 102), shop * detail);
                        c = lerp(c, NlHex(232, 220, 196), SrFill(abs(f.y - 4.1) - 0.25, aa) * detail);   // the sign band
                    }
                    else if (hTop > 1.4)
                    {
                        float2 wq = float2(frac(f.x / bay) * bay - bay * 0.5, frac((f.y - 4.4) / fl) * fl - fl * 0.55);
                        bool inner = min(f.x, fs.x - f.x) > 1.0;
                        float wd = SrBox(wq, float2(0.68, 1.0));
                        half win = SrFill(wd, aa) * (half)inner * detail;
                        half3 glass = NlHex(52, 80, 92);
                        glass = lerp(glass, NlHex(150, 190, 196), (half)step(0.62, frac((wq.x + wq.y) * 0.4 + seed)) * 0.5h);
                        c = lerp(c, NlHex(236, 226, 204), SrFill(SrBox(wq - float2(0.0, 1.16), float2(0.86, 0.17)), aa) * (half)inner * detail);   // lintel
                        c = lerp(c, NlHex(236, 226, 204), SrFill(SrBox(wq - float2(0.0, -1.1), float2(0.78, 0.09)), aa) * (half)inner * detail);   // sill
                        c = lerp(c, glass, win);
                        c = lerp(c, ChInk(), SrLine(wd, aa * 0.5, aa) * (half)inner * detail * 0.6h);
                    }
                    // the cornice: a cream band with its shadow under it
                    half corn = SrFill(hTop - 1.1, aa);
                    c = lerp(c, NlHex(238, 226, 200), corn);
                    c = lerp(c, c * 0.55h, SrFill(abs(hTop - 1.3) - 0.2, aa) * (1.0h - corn));
                }
                else if (kind == 2)
                {
                    // GLASS curtain wall: mullions, spandrels, a comic shine band, the sky reflected higher up
                    float bay = 1.7, fl = 3.9;
                    float2 g2 = float2(frac(f.x / bay), frac(f.y / fl));
                    c *= (half)(0.9 + 0.2 * smoothstep(0.0, max(fs.y, 1.0), f.y));
                    half mull = (half)(SrLine(g2.x - 0.5, 0.06, pxm / bay) * detail);
                    half span = SrFill(abs(g2.y - 0.12) - 0.1, pxm / fl) * detail;
                    c = lerp(c, c * 0.72h, span * 0.7h);
                    c = lerp(c, c * 1.45h + 0.02h, mull * 0.6h);
                    float sh = frac((f.x * 0.55 + f.y * 0.3) / 26.0 + seed);
                    c = lerp(c, c * 1.35h + NlHex(40, 60, 64), (half)(step(sh, 0.12)) * 0.6h);
                    c = lerp(c, c * 1.18h + NlHex(16, 26, 28), (half)(step(0.16, sh) * step(sh, 0.19)) * 0.6h);
                }
                else if (kind == 3)
                {
                    // ART DECO stone: piers rising the full height, dark window strips between, spandrels per floor
                    float pitch = 2.6, fl = 3.8;
                    float px = frac(f.x / pitch) * pitch;
                    half pier = (half)step(px, 0.75);
                    half3 strip = lerp(NlHex(60, 74, 86), c * 0.6h, (half)step(0.7, frac(f.y / fl)));
                    bool inner = min(f.x, fs.x - f.x) > 1.2 && f.y > 3.0 && fs.y - f.y > 2.0;
                    c = lerp(c, inner ? lerp(strip, c * 1.06h, pier) : c, detail);
                    c = lerp(c, c * 0.6h, SrLine(px - 0.75, pxm * 0.6, pxm) * (half)inner * detail * 0.7h);
                }
                else if (kind == 4)
                {
                    // ROOF: gravel, a parapet's shadow inside the edge, a hatch or a vent here and there
                    // (a rooted foot has no bottom edge: it runs on down into the haze)
                    float e = min(min(f.x, fs.x - f.x), bake ? min(f.y, fs.y - f.y) : (kind == 4 ? min(f.y, fs.y - f.y) : fs.y - f.y));
                    c *= (half)(0.94 + 0.08 * SrNoise2(wp.xz * 0.6));
                    c = lerp(c, c * 0.7h, SrFill(e - 0.8, aa) * (half)step(0.25, e));
                    float2 vq = frac(wp.xz / 7.0 + seed) - 0.5;
                    c = lerp(c, NlHex(150, 150, 150), SrFill(SrBox(vq, float2(0.09, 0.09)), aa / 7.0) * (half)step(0.7, NlHash(floor(wp.xz / 7.0) + seed)) * detail);
                }
                else if (kind == 5)
                {
                    water = 1;
                    c *= (half)(0.96 + 0.06 * SrNoise2(wp.xz * 0.03));
                    edges = false;
                }
                else if (kind == 6)
                {
                    // FOLIAGE: leaf clumps (darker dapples), a bright crown where the sun hits
                    float cl = SrNoise2(wp.xz * 0.35 + wp.y * 0.4 + seed * 3.0);
                    c *= (half)(0.86 + 0.22 * step(0.5, cl));
                    edges = false;
                }
                else if (kind == 7)
                {
                    c = Ground(wp.xz, pxm, water);
                    band = 1.0h;
                    tone = 1.0h;
                    edges = false;
                }
                else if (kind == 8)
                {
                    // the HANCOCK: dark glass, the great X braces in tiers, columns at the corners, ties at the knots.
                    // f.x = fraction across (0..1), f.y = height (m); fs = (bottom width, top width), colour alpha * 500 = height
                    float H = max(i.color.a * 500.0, 1.0);
                    float wAt = lerp(fs.x, fs.y, saturate(f.y / H));
                    float tierH = H / 5.6;
                    float tk = floor(f.y / tierH), ty = frac(f.y / tierH);
                    float d1 = abs(f.x - ty) * wAt, d2 = abs(1.0 - f.x - ty) * wAt;
                    float col = min(f.x, 1.0 - f.x) * wAt;
                    float tie = abs(ty - 0.0) * tierH;
                    tie = min(tie, (1.0 - ty) * tierH);
                    float brace = min(min(d1, d2) * 0.72, min(col, tie));
                    float m = max(fwidth(f.y), 1e-3);
                    c = NlHex(34, 40, 54) * (half)(0.9 + 0.1 * step(0.5, frac(f.y / 3.7)));
                    c = lerp(c, c * 1.5h, SrLine(frac(f.y / 3.7) - 0.5, 0.04, m / 3.7) * detail * 0.5h);       // floor lines
                    half3 steel = NlHex(70, 80, 96);
                    c = lerp(c, steel, SrFill(brace - 1.5, m));
                    c = lerp(c, ChInk(), SrLine(brace - 1.5, m * 0.6, m) * 0.8h);
                    base = c;
                    edges = false;
                }
                else if (kind == 9)
                {
                    // MARINA CITY: a corncob of scalloped balconies - a white slab rim on every floor over a dark recess
                    float fl = 3.2;
                    float yf = frac(f.y / fl);
                    float petal = frac(f.x / max(i.color.a * 20.0, 1.0));
                    half round = (half)(0.75 + 0.35 * sin(petal * 3.14159));
                    half3 slab = NlHex(238, 232, 220) * round;
                    half3 recess = NlHex(70, 72, 80) * (half)(0.8 + 0.3 * sin(petal * 3.14159));
                    c = lerp(recess, slab, (half)step(0.62, yf));
                    c = lerp(c, ChInk(), SrLine(yf - 0.62, max(fwidth(yf), 1e-3) * 0.6, max(fwidth(yf), 1e-3)) * detail * 0.7h);
                    base = c;
                    edges = false;
                }
                else if (kind == 10)
                {
                    // STEEL LATTICE: diagonal bracing in square panels, rivet-dark chords along the top and bottom
                    float ph = max(fs.y, 0.5);
                    float2 lq = float2(frac(f.x / ph), f.y / ph);
                    float dd = min(abs(lq.x - lq.y), abs(1.0 - lq.x - lq.y)) * ph;
                    float chord = min(f.y, fs.y - f.y);
                    half bars = max(SrFill(dd - ph * 0.07, pxm), SrFill(chord - ph * 0.12, pxm));
                    c = lerp(c * 0.42h, c, bars);
                    c = lerp(c, ChInk(), SrLine(dd - ph * 0.07, pxm * 0.5, pxm) * 0.5h * detail);
                }
                else if (kind == 11)
                {
                    // the WOODEN WATER TANK: staves and dark steel hoops
                    c *= (half)(0.9 + 0.12 * step(0.5, frac(f.x / 0.7)));
                    c = lerp(c, NlHex(52, 48, 50), SrFill(abs(frac(f.y / 1.3) - 0.5) - 0.06, pxm / 1.3) * detail);
                }
                else if (kind == 12)
                {
                    // PARK LAWN with fallen leaves
                    c *= (half)(0.92 + 0.1 * SrNoise2(wp.xz * 0.2));
                    float2 lq = floor(wp.xz * 1.4);
                    float lh = NlHash(lq + seed);
                    c = lerp(c, lh > 0.5 ? NlHex(232, 140, 60) : NlHex(240, 190, 70), (half)step(0.86, lh) * detail);
                }

                // ---- cel light
                c *= band * tone;
                // comic hatching on shade faces (in face space, so it holds across the bake's strips)
                if (band < 0.7h && edges)
                {
                    float hs = frac((f.x + f.y) / 0.9);
                    c = lerp(c, c * 0.82h, (half)step(0.78, hs) * detail * 0.7h);
                }

                // ---- ink: every face's edges (constant width in pixels), rims on round things
                half ink = 0;
                if (edges)
                {
                    float e = min(min(f.x, fs.x - f.x), min(f.y, fs.y - f.y));
                    half big = (half)saturate(min(fs.x, fs.y) / pxm / 6.0 - 0.4);
                    ink = SrLine(e, pxm * _InkPx * 0.5, pxm * 0.7) * big;
                }
                float rim = 1.0 - abs(dot(n, V));
                if (kind == 6 || kind == 9 || kind == 11) ink = max(ink, (half)smoothstep(0.8, 0.9, rim));
                c = lerp(c, ChInk(), ink * 0.92h);

                if (mode == 1)
                {
                    // BAKE: haze with distance from the viewpoint (the horizon melts into the sky)
                    float dist = length(wp - _ChBakeCam.xyz);
                    half hz = (half)(pow(smoothstep(160.0, 3400.0, dist), 0.85) * 0.8);
                    half3 hazeC = NlHex(200, 220, 206);
                    c = lerp(c, hazeC, hz);
                    if (_ChBakeMask > 0.5) return half4(1.0h, water, 0.0h, 1.0h);
                    return half4(c, 1.0h);
                }
                if (mode == 2)
                {
                    return half4(c * _BaseColor.rgb, _BaseColor.a);
                }
                // PROP: sink with depth below the runner - and toward the top of the screen - into the painting
                half deep = (half)smoothstep(6.0, 80.0, _ChAir.w - wp.y);
                half up = (half)smoothstep(0.46, 0.68, suv.y);
                half k = saturate(max(deep * (half)_Haze, up));
                c = lerp(c, ChPaintingAt(suv), k);
                c = ChCalm(c, suv, (half)_Veil);
                return half4(c, 1.0h);
            }
            ENDHLSL
        }
    }
}
