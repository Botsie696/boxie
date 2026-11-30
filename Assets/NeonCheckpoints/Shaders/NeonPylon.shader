// Levels 11-15 (3.12): the corner prop - a square ad pylon with a screen on each of its four sides (always two face the
// isometric camera). Vertex colour r = 1 on the screens (uv = screen uv), the rest is the dark metal frame. The screens
// play an animated ad in the style of the level on this pixel's side of the look wipe:
//   1 a creaky haunted board with a glowing ghost   2 a snowy neon shop sign   3 cyberpunk: scrolling hanzi, an eye logo
//   4 an arcade marquee with chasing bulbs          5 a retro space-colony poster
// CornerPropFader fades it with the legs (_BaseColor.a + the blend properties below).
Shader "NeonCheckpoints/Pylon"
{
    Properties
    {
        _BaseColor ("Base Colour (alpha = fade)", Color) = (1, 1, 1, 1)
        _EmissionColor ("Emission (glow boost)", Color) = (1, 1, 1, 1)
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
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }
        Pass
        {
            Name "Pylon"
            Tags { "LightMode" = "UniversalForward" }
            Blend [_SrcBlend] [_DstBlend], [_SrcBlendAlpha] [_DstBlendAlpha]
            ZWrite [_ZWrite]
            Cull Back
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/NeonCheckpoints/Shaders/NeonCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _EmissionColor;
            CBUFFER_END

            struct A { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct V { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; float3 normalWS : TEXCOORD1; float3 positionWS : TEXCOORD2; };

            V Vert(A v)
            {
                V o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.uv = v.uv;
                o.color = v.color;
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }

            half3 Screen(int L, float2 uv, float face, float seed, float aa, float t)
            {
                half3 c = 0;
                if (L == 1)
                {
                    c = NlHex(60, 46, 34) * (half)(0.8 + 0.3 * SrNoise2(float2(uv.x * 4.0, uv.y * 40.0) + seed));
                    float2 q = (uv - float2(0.5, 0.55 + 0.04 * sin(t * 2.0 + seed))) / 0.2;
                    float body = min(length(q - float2(0, 0.4)) - 0.8, SrBox(q - float2(0, -0.6), float2(0.8 + 0.15 * sin(q.y * 6.0 + t * 5.0), 0.9)));
                    half g = SrFill(body * 0.2, aa);
                    half fl = (half)(0.7 + 0.3 * sin(t * 8.0 + seed) * sin(t * 2.3));
                    c = lerp(c, NlHex(200, 255, 190) * 1.6h * fl, g);
                    half eyes = SrFill(min(SrEllipse(q - float2(-0.3, 0.5), float2(0.14, 0.24)), SrEllipse(q - float2(0.3, 0.5), float2(0.14, 0.24))) * 0.2, aa);
                    c = lerp(c, NlHex(20, 30, 20), eyes * g);
                    c += NlHex(90, 255, 120) * (half)exp(-max(body, 0.0) * 1.2) * 0.25h * fl;
                }
                else if (L == 2)
                {
                    c = NlHex(20, 14, 34);
                    int word = 16 + (int)fmod(seed + face, 5.0);
                    int n = NlWordLen(word);
                    float tw = n * 4.0 - 1.0;
                    float2 px = floor(float2((uv.x - 0.5) * (tw + 4.0) + tw * 0.5, (uv.y - 0.45) * (tw + 4.0) * 0.6 + 2.5));
                    half txt = NlText(int2(px), word);
                    half3 nc = fmod(seed, 2.0) < 1.0 ? NlHex(255, 70, 150) : NlHex(80, 230, 255);
                    half fl = (half)step(0.05, frac(t * 0.4 + seed * 0.3));
                    c += nc * txt * 2.6h * fl;
                    c += nc * SrLine(SrBox(uv - 0.5, float2(0.4, 0.38)), 0.012, aa) * 1.8h * fl;
                    c = lerp(c, NlHex(240, 245, 255), SrFill(0.9 + 0.03 * sin(uv.x * 25.0) - uv.y, aa));
                }
                else if (L == 3)
                {
                    c = lerp(NlHex(40, 10, 60), NlHex(10, 60, 80), (half)uv.y);
                    float col = floor(uv.x * 3.0);
                    float scroll = uv.y * 4.0 + t * (0.6 + 0.3 * col);
                    float2 gq = float2(frac(uv.x * 3.0), frac(scroll));
                    half g = NlHanzi(gq, floor(scroll) + col * 7.0 + seed, 0.08, 0.06);
                    c += (fmod(col, 2.0) < 1.0 ? NlHex(255, 60, 140) : NlHex(60, 255, 220)) * g * 1.8h;
                    // an eye logo pulsing in the middle every few seconds
                    half show = (half)step(0.55, frac(t * 0.15 + seed * 0.37));
                    float2 eq = (uv - 0.5) * float2(1.0, 1.6);
                    float eye = max(length(eq - float2(0, -0.2)) - 0.33, length(eq + float2(0, -0.2)) - 0.33);
                    half eyeA = SrFill(eye, aa) * show;
                    c = lerp(c, NlHex(255, 240, 250) * 1.5h, eyeA);
                    c = lerp(c, NlHex(255, 30, 90) * 1.8h, SrFill(length(eq) - 0.09, aa) * eyeA);
                    c *= 0.85h + 0.15h * (half)step(0.5, frac(uv.y * 90.0));
                }
                else if (L == 4)
                {
                    c = NlHex(30, 16, 50);
                    int word = (int)fmod(seed + face * 3.0, 10.0);
                    int n = NlWordLen(word);
                    float tw = n * 4.0 - 1.0;
                    float2 px = floor(float2((uv.x - 0.5) * (tw + 3.0) + tw * 0.5, (uv.y - 0.5) * (tw + 3.0) * 0.75 + 2.5));
                    half txt = NlText(int2(px), word);
                    half3 nc = fmod(seed + face, 3.0) < 1.0 ? NlHex(255, 60, 200) : fmod(seed + face, 3.0) < 2.0 ? NlHex(60, 240, 255) : NlHex(255, 230, 70);
                    c += nc * txt * 2.6h;
                    // chasing marquee bulbs round the edge
                    float edge = SrBox(uv - 0.5, float2(0.43, 0.45));
                    float per = (uv.x + uv.y) * 14.0;
                    half bulb = SrFill(length(float2(frac(per) - 0.5, edge * 14.0)) / 14.0 - 0.012, aa);
                    half on = (half)step(0.5, frac(floor(per) * 0.5 - t * 3.0));
                    c += NlHex(255, 220, 120) * bulb * (0.3h + 1.8h * on);
                }
                else
                {
                    c = lerp(NlHex(40, 10, 50), NlHex(240, 90, 50), (half)smoothstep(0.6, 0.0, uv.y));
                    float2 pq = (uv - float2(0.5, 0.62)) / 0.22;
                    half planet = SrFill(length(pq) - 1.0, aa * 5.0);
                    c = lerp(c, lerp(NlHex(250, 200, 80), NlHex(220, 120, 50), (half)(0.5 + 0.5 * sin(pq.y * 8.0))), planet);
                    c = lerp(c, NlHex(120, 255, 220) * 1.5h, SrLine(length(pq * float2(1.0, 3.2)) - 1.5, 0.05, aa * 5.0) * (half)(1.0 - planet * step(0.0, pq.y)));
                    int word = 10 + (int)fmod(seed + face, 6.0);
                    int n = NlWordLen(word);
                    float tw = n * 4.0 - 1.0;
                    float2 px = floor(float2((uv.x - 0.5) * (tw + 4.0) + tw * 0.5, (uv.y - 0.2) * (tw + 4.0) * 0.75 + 2.5));
                    c += NlHex(255, 240, 120) * NlText(int2(px), word) * 2.2h;
                    float2 si = floor(uv * 40.0);
                    c += (half)(step(0.97, NlHash(si + seed)) * step(0.55, uv.y)) * (half)(0.5 + 0.5 * sin(t * 4.0 + si.x));
                }
                return c;
            }

            half4 Frag(V i) : SV_Target
            {
                float level;
                half amt = NlAt(GetNormalizedScreenSpaceUV(i.positionCS), level);
                int L = (int)(level + 0.5);
                if (L < 1) L = 3;
                float t = _NlBackdrop.y;
                float3 n = normalize(i.normalWS);
                float3 camRight = normalize(UNITY_MATRIX_V[0].xyz);
                half tone = n.y > 0.6 ? 1.0h : (dot(n, camRight) > 0.0 ? 0.75h : 0.5h);
                half3 frame = (L == 1 ? NlHex(46, 34, 26) : L == 2 ? NlHex(40, 48, 64) : NlHex(30, 30, 42)) * tone;
                if (L == 2 && n.y > 0.6) frame = NlHex(236, 242, 255);
                half3 c = frame;
                if (i.color.r > 0.5)
                {
                    float3 origin = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                    float seed = floor(frac(dot(round(origin), float3(0.173, 0.311, 0.071))) * 97.0);
                    float aa = max(fwidth(i.uv.x) + fwidth(i.uv.y), 1e-4);
                    c = Screen(L, i.uv, floor(i.color.g * 4.0 + 0.5), seed, aa, t) * (half)lerp(0.85, 1.0, tone) * (half)max(_EmissionColor.r, 1.0);
                }
                else
                {
                    // a thin neon edge on the frame
                    c += (L == 1 ? NlHex(90, 255, 130) : L == 3 ? NlHex(255, 60, 150) : NlHex(80, 230, 255)) * (half)step(0.5, i.color.b) * 1.2h;
                }
                return half4(c * _BaseColor.rgb, _BaseColor.a);
            }
            ENDHLSL
        }
    }
}
