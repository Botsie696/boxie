// "Apocalypse": everything 3D that is not a leg - the ruined buildings and floating rocks of the city (ApCity meshes),
// their rooftop trees, and the creepers hanging from the legs. One shader, no textures: the paint is procedural, so a
// whole street costs one material. Vertex colour rgb = the paint (sRGB), a = how much the wind moves the vertex;
// uv.x = the surface kind, uv.y = a seed; uv2 = surface coordinates in world units (facades: x along the wall, y down
// from the roof; creepers: x across, y down from where they hang):
//   0 paint   1 facade (storeys of windows, rust, creepers taking the wall; a wall whose colour alpha holds its length
//   may carry a MURAL: a giant eye that follows the runner and blinks, a figure waving with its eyes on you, or a sign)
//   2 foliage   3 overgrown roof (grass, flowers, bare concrete showing)   4 bark   5 creeper curtain (cut out: stems and
//   leaves)   6 rock (grass on top)   7 cloud deck (a patchy painted sea of cloud below the runner: the city's depth fade)
// _Slab 1: depth pushed into a slab just in front of the far plane (ApClip) - the city can never hide a piece of track -
// and the foot of everything sinks into the air colour (aerial perspective). _Slab 0 (leg creepers): real depth.
Shader "ApocalypseCheckpoint/Prop"
{
    Properties
    {
        _Slab ("Depth slab (1 = always behind the track)", Float) = 1
        _Veil ("Veil toward the air (the city stays behind the track)", Range(0, 1)) = 0.24
        _Mute ("Less colour (city)", Range(0, 1)) = 0.22
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+40" }
        Pass
        {
            Name "ApProp"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/ApocalypseCheckpoint/Shaders/ApCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Slab;
                float _Veil;
                float _Mute;
                float _Cull;
            CBUFFER_END

            float4 _ApSlab;   // x / y view depth range of the scene that maps into the slab, z slab start (view depth), w slab depth
            float4 _ApSky;    // rgb the sky's middle colour (linear): with _ApHaze, the air the city sinks into

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float4 kind : TEXCOORD3;   // xy = kind, seed; zw = uv2
            };

            float4 ApClip(float3 wp)
            {
                float3 vp = TransformWorldToView(wp);
                if (_Slab > 0.5 && _ApSlab.w > 0.0)
                {
                    float d = -vp.z;
                    float k = saturate((d - _ApSlab.x) / max(_ApSlab.y - _ApSlab.x, 1e-3));
                    vp.z = -(_ApSlab.z + k * _ApSlab.w);
                }
                return TransformWViewToHClip(vp);
            }

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                // wind: tips sway, slowly, each plant on its own beat
                float ph = _ApWind.x * 1.1 + wp.x * 0.31 + wp.z * 0.27 + v.uv.y * 6.0;
                float3 sway = float3(sin(ph), 0.0, cos(ph * 0.8 + 1.3)) + float3(sin(ph * 2.3), 0.0, sin(ph * 1.9)) * 0.3;
                int vkind = (int)(v.uv.x + 0.5);
                wp += sway * (_ApWind.y * v.color.a * ((vkind == 2 || vkind == 5) ? 1.0 : 0.0));
                // ROOTED IN THE MIST: the foot of every building, pier and rock spire (object y below -50) is pulled down to far
                // under the runner, wherever the path has dropped to - nothing in the city can ever show a floating base.
                // The facade coordinate grows by the same amount, so storeys keep their size all the way down.
                float2 st = v.uv2;
                if (_Slab > 0.5 && v.positionOS.y < -50.0)
                {
                    float deepY = min(wp.y, _ApHaze.w - 150.0);
                    st.y += wp.y - deepY;
                    wp.y = deepY;
                }
                o.positionWS = wp;
                o.positionCS = ApClip(wp);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.kind = float4(v.uv, st);
                return o;
            }

            // A mural painted on a wall. m = mural space (x along the wall, y up, origin at its centre, world units),
            // g = where the runner is from there (length <= 1), pick chooses the picture, tone = the wall's light.
            half3 ApMural(half3 c, float2 m, float2 g, float pick, float seed, half3 tone, float aa)
            {
                float t = _ApWind.x;
                half3 ink = NlHex(40, 30, 44) * tone, cream = NlHex(244, 230, 196) * tone;
                if (pick < 0.3)
                {
                    // a giant eye: it follows the runner and blinks now and then
                    float panel = SrBox(m, float2(2.7, 2.3));
                    c = lerp(c, cream, SrFill(panel - 0.22, aa));
                    c = lerp(c, ApPaint(NlHex(52, 150, 160) * tone, m * 1.3 + seed, 0.6h), SrFill(panel, aa));
                    float blink = smoothstep(0.93, 1.0, sin(t * 0.9 + seed * 9.0));
                    float eye = SrEllipse(m, float2(2.05, 1.2 * (1.0 - 0.92 * blink)));
                    c = lerp(c, ink, SrFill(eye - 0.16, aa));
                    c = lerp(c, cream * 1.05h, SrFill(eye, aa));
                    half inEye = SrFill(eye + 0.02, aa);
                    float2 ic = g * float2(0.95, 0.42);
                    float iris = length(m - ic) - 0.82;
                    c = lerp(c, ink, SrFill(iris - 0.1, aa) * inEye);
                    c = lerp(c, NlHex(240, 140, 40) * tone, SrFill(iris, aa) * inEye);
                    c = lerp(c, ink, SrFill(length(m - ic * 1.12) - 0.4, aa) * inEye);
                    c = lerp(c, cream * 1.1h, SrFill(length(m - ic * 1.12 - float2(-0.16, 0.18)) - 0.12, aa) * inEye);
                }
                else if (pick < 0.56)
                {
                    // a figure waving one arm, its eyes on the runner
                    float panel = SrBox(m, float2(2.6, 3.3));
                    c = lerp(c, ink, SrFill(panel - 0.14, aa));
                    c = lerp(c, ApPaint(NlHex(246, 214, 120) * tone, m * 1.3 + seed, 0.5h), SrFill(panel, aa));
                    float wave = 0.9 + 0.55 * sin(t * 3.2 + seed * 5.0);
                    float2 sh = float2(0.85, -0.5);
                    float2 hand = sh + float2(cos(wave), sin(wave)) * 1.45;
                    float arm = SrSeg(m, sh, hand) - 0.22;
                    float arm2 = SrSeg(m, float2(-0.85, -0.5), float2(-1.35, -1.7)) - 0.22;
                    float torso = SrBox(m - float2(0.0, -1.6), float2(0.75, 1.1)) - 0.3;
                    float body = min(torso, min(arm, arm2));
                    c = lerp(c, ink, SrFill(body - 0.1, aa));
                    c = lerp(c, NlHex(56, 150, 162) * tone, SrFill(body, aa));
                    c = lerp(c, ink, SrFill(length(m - hand) - 0.38, aa));
                    c = lerp(c, cream, SrFill(length(m - hand) - 0.28, aa));
                    float2 hc = float2(0.0, 1.0 + 0.06 * sin(t * 1.6 + seed));
                    float head = length(m - hc) - 1.05;
                    c = lerp(c, ink, SrFill(head - 0.1, aa));
                    c = lerp(c, NlHex(250, 226, 190) * tone, SrFill(head, aa));
                    float2 e1 = m - hc - float2(-0.4, 0.12), e2 = m - hc - float2(0.4, 0.12);
                    float eyes = min(length(e1), length(e2));
                    c = lerp(c, ink, SrFill(eyes - 0.34, aa));
                    c = lerp(c, cream * 1.1h, SrFill(eyes - 0.27, aa));
                    c = lerp(c, ink, SrFill(min(length(e1 - g * 0.13), length(e2 - g * 0.13)) - 0.13, aa));
                    float2 sm = m - hc - float2(0.0, -0.12);
                    c = lerp(c, ink, SrLine(length(sm) - 0.52, 0.05, aa) * (half)step(sm.y, -0.3));
                }
                else
                {
                    // a weathered sign: HOTEL / OPEN / CAFE in the pixel font
                    float board = SrBox(m, float2(2.7, 1.25));
                    half3 bc = pick < 0.64 ? NlHex(176, 60, 48) : pick < 0.72 ? NlHex(40, 110, 120) : NlHex(226, 150, 50);
                    c = lerp(c, ink, SrFill(board - 0.26, aa));
                    c = lerp(c, cream, SrFill(board - 0.14, aa));
                    c = lerp(c, ApPaint(bc * tone, m * 1.6 + seed, 0.7h), SrFill(board, aa));
                    int word = pick < 0.64 ? 15 : pick < 0.72 ? 18 : 19;
                    float wpx = NlWordLen(word) * 4.0 - 1.0;
                    float ps = min(4.6 / wpx, 0.38);
                    float2 tp = float2(m.x + wpx * ps * 0.5, m.y + 2.5 * ps) / ps;
                    half txt = NlText(int2((int)floor(tp.x), (int)floor(tp.y)), word) * SrFill(board, aa);
                    c = lerp(c, cream * 1.05h, txt);
                }
                return c;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                clip(ApAt(suv) - 0.5h);
                float3 n = normalize(i.normalWS);
                float3 wp = i.positionWS;
                int kind = (int)(i.kind.x + 0.5);
                float seed = i.kind.y;
                float2 uv2 = i.kind.zw;
                half3 base = SrLin(i.color.rgb);
                float aa = max(length(fwidth(wp)), 1e-4);

                // flat faces, as the legs: roofs in full light, the wall turned to screen-left warm, the other a cool shade
                float3 camR = UNITY_MATRIX_V[0].xyz;
                half sideLit = n.y > 0.6 ? 1.0h : (half)smoothstep(-0.3, 0.3, -dot(n, camR));
                half3 toneMul = lerp(half3(0.56h, 0.6h, 0.82h), half3(1, 1, 1), sideLit);
                float ndl = dot(n, normalize(_ApLight.xyz + 1e-5));
                half3 c;

                if (kind == 1)
                {
                    // a facade: bays 2.4 wide, storeys 3 tall, counted down from the roof
                    c = ApPaint(base * toneMul, uv2 * float2(0.7, 1.1) + seed, 0.8h);
                    float2 cell = float2(uv2.x / 2.4, uv2.y / 3.0);
                    float2 ci = floor(cell);
                    float2 cf = (frac(cell) - 0.5) * float2(2.4, 3.0);
                    float wh = PixHash2(ci + seed * 3.0);
                    c = lerp(c, c * 0.72h, SrLine(cf.y + 1.42, 0.09, aa));                         // the floor band
                    float win = SrBox(cf - float2(0.0, 0.1), float2(0.62, 0.86));
                    half hasW = wh > 0.1 ? 1.0h : 0.0h;
                    c = lerp(c, c * 1.22h + 0.02h, SrFill(win - 0.16, aa) * hasW);                 // frame
                    half3 pane = lerp(NlHex(28, 46, 62), NlHex(96, 146, 176), (half)saturate(0.45 + (cf.x - cf.y) * 0.5)) * toneMul;
                    pane = lerp(pane, NlHex(14, 18, 26) * toneMul, (half)step(0.5, SrNoise2(cf * 2.2 + ci * 3.1)) * (wh > 0.55 ? 1.0h : 0.0h));
                    c = lerp(c, pane, SrFill(win, aa) * hasW);
                    // a mural on some walls (only walls that carry their length in the colour alpha, at least 6.5 wide)
                    float wallLen = i.color.a * 32.0;
                    float pick = PixHash2(float2(seed * 7.3, 1.7));
                    if (wallLen > 6.5 && pick < 0.8)
                    {
                        float2 m = float2(uv2.x - wallLen * 0.5, 5.4 - uv2.y);
                        float3 T = normalize(cross(n, float3(0, 1, 0)) + 1e-5);
                        float3 toRun = _NlRun.xyz - (wp - T * m.x - float3(0.0, m.y, 0.0));
                        float2 g = float2(dot(toRun, T), toRun.y);
                        g /= max(length(g), 6.0);
                        c = ApMural(c, m, g, pick, seed, toneMul, aa);
                    }
                    // rust weeping down under the sills, damp stains
                    float rn = SrNoise2(float2(uv2.x * 1.3 + seed * 4.0, uv2.y * 0.16));
                    c = lerp(c, NlHex(206, 108, 50) * toneMul, (half)smoothstep(0.62, 0.74, rn + (ApDabs(uv2 * 1.4) - 0.5) * 0.2) * (1.0h - SrFill(win, aa) * hasW) * 0.8h);
                    // creepers taking the wall: thick near the roof, long tongues down some bays
                    float iv = SrNoise2(float2(uv2.x * 0.22 + seed * 7.0, uv2.y * 0.07)) + 0.12 * (ApDabs(uv2 * 1.6) - 0.5) - smoothstep(2.0, 22.0, uv2.y) * 0.34;
                    c = lerp(c, c * 0.6h, (half)smoothstep(0.5, 0.56, iv));
                    c = lerp(c, ApLeafCol(uv2 * 0.3 + seed, sideLit * 0.75h), (half)smoothstep(0.56, 0.58, iv));
                }
                else if (kind == 2)
                {
                    // foliage: sunlit on top and toward the light, deep teal underneath
                    float2 lp = float2(wp.x + wp.z * 0.7, wp.y + wp.z * 0.3);
                    c = ApLeafCol(lp * 0.34 + seed, (half)saturate(ndl * 0.55 + 0.45 + n.y * 0.2));
                }
                else if (kind == 3)
                {
                    // an overgrown roof / ledge: grass with flowers, bare concrete showing through in patches
                    float2 rp = wp.xz;
                    c = ApLeafCol(rp * 0.3 + seed, 0.78h);
                    float bare = SrNoise2(rp * 0.35 + seed * 5.0) + 0.15 * (ApDabs(rp * 1.3) - 0.5);
                    c = lerp(c, ApPaint(base, rp * 1.2, 0.6h), (half)step(0.68, bare));
                    float2 fc = rp / 0.9;
                    float2 fi = floor(fc);
                    float fh = PixHash2(fi + seed);
                    float2 fq = (frac(fc) - 0.5 - (float2(PixHash2(fi + 2.1), PixHash2(fi + 5.7)) - 0.5) * 0.6) * 0.9;
                    c = lerp(c, fh > 0.9 ? NlHex(255, 248, 230) : NlHex(150, 208, 248), SrFill(length(fq) - 0.14, aa) * (fh > 0.78 ? 1.0h : 0.0h) * (half)step(bare, 0.66));
                }
                else if (kind == 4)
                {
                    float2 bp = float2(wp.x + wp.z, wp.y);
                    c = ApPaint(base * toneMul, bp * float2(3.0, 0.8), 0.8h);
                }
                else if (kind == 5)
                {
                    float leafId; half stem;
                    float len = max(i.color.r * 16.0, 0.3), sc = max(i.color.g * 8.0, 0.25);
                    half cov = ApCreeper(uv2 / sc, len / sc, seed, aa / sc, leafId, stem);
                    clip(cov - 0.5h);
                    float depth = saturate(uv2.y / max(len, 0.3));
                    c = ApLeafCol(uv2 / sc * 0.9 + seed * 3.0, (half)(0.25 + 0.75 * leafId - depth * 0.25) * (0.55h + 0.45h * sideLit));
                    c = lerp(c, NlHex(26, 60, 44), stem);
                }
                else if (kind == 7)
                {
                    // THE DEPTH FADE: a patchy sea of painted cloud below the runner (two decks, the lower one thicker). What
                    // lies deeper is hidden behind it bit by bit; towers rise through the gaps. Open toward the top of the
                    // screen (the far sky stays the backdrop's) and a little thinner round the runner.
                    // big rounded masses (two smooth noises, no fine break-up: fine jitter tore the deck into confetti)
                    float2 cp = wp.xz * 0.03 + float2(_ApWind.x * 0.003, seed * 3.7);
                    float jit = (ApDabs(wp.xz * 0.16 + seed) - 0.5) * 0.07;
                    float n1 = SrNoise2(cp) * 0.62 + SrNoise2(cp * 2.3 + 7.1) * 0.38 + jit;
                    float2 dd7 = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
                    float thr = i.color.r + smoothstep(0.38, 0.72, suv.y) * 0.6 + (1.0 - smoothstep(0.06, 0.3, length(dd7))) * 0.1;
                    clip(n1 - thr);
                    float2 cp2 = cp + _ApLight.xz * 0.11;
                    float n2 = SrNoise2(cp2) * 0.62 + SrNoise2(cp2 * 2.3 + 7.1) * 0.38 + jit;
                    float shd = n2 - n1;      // > 0 where the cloud rises toward the sun
                    half3 cl = shd > 0.035 ? NlHex(255, 246, 232) : shd > -0.01 ? NlHex(252, 216, 192) : shd > -0.05 ? NlHex(238, 172, 182) : NlHex(178, 158, 208);
                    cl = lerp(cl, NlHex(255, 246, 232), (half)(1.0 - smoothstep(0.0, 0.035, n1 - thr)) * 0.7h);   // a lit rim on every puff
                    return half4(ApPaint(cl, wp.xz * 0.4, 0.2h), 1);
                }
                else if (kind == 6)
                {
                    // rock: grass wherever it faces up, strata below
                    float2 rp = float2(wp.x + wp.z * 0.6, wp.y);
                    half3 rock = ApPaint(base * toneMul, rp * float2(0.5, 1.1) + seed, 0.8h);
                    rock = lerp(rock, rock * 0.72h, (half)step(0.5, frac(wp.y * 0.45 + 0.3 * SrNoise2(rp * 0.4))) * 0.5h);
                    half grassAmt = (half)smoothstep(0.42, 0.5, n.y + 0.12 * (ApDabs(wp.xz * 1.1) - 0.5));
                    c = lerp(rock, ApLeafCol(wp.xz * 0.3 + seed, 0.75h), grassAmt);
                }
                else
                {
                    float2 pp = abs(n.y) > 0.6 ? wp.xz : float2(wp.x + wp.z, wp.y);
                    c = ApPaint(base * toneMul, pp * 1.2 + seed, 0.7h);
                }

                if (_Slab > 0.5)
                {
                    // NO FOG COLOUR on the city (the user disliked a blue fog, a cream fog and far shade; a dissolve left shards
                    // hanging in the air after a climb): it is solid and fully painted at every depth, and the depth fade is the
                    // cloud decks (kind 7) lying in front of what is deep. Its feet never show: the vertex shader roots them far
                    // below. Only a light calm round the runner keeps the track first.
                    float2 dd = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
                    half nearR = (half)(1.0 - smoothstep(0.08, 0.34, length(dd)));
                    half lum = dot(c, half3(0.2126h, 0.7152h, 0.0722h));
                    half calm = saturate((half)_Veil * (0.5h + 0.7h * nearR));
                    c = lerp(c, lerp(c, lum.xxx, 0.5h) * 0.82h + 0.18h, calm);
                    c = lerp(c, lum.xxx, (half)_Mute * 0.5h);
                }
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
