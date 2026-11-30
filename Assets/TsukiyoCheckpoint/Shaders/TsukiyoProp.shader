// Level 17 "Tsukiyo": the props on the rock tops (pagodas, machiya houses, torii, stone and paper lanterns, black pines,
// red maples) made by TsukiyoController. Pigment in the vertex colour (linear), the surface kind in uv.x:
//   0 wall / plaster / stone   1 roof tiles   2 foliage   3 timber   4 light (windows, lanterns: they glow and flicker)
//   5 vermilion lacquer        6 pine needles
// the sway weight in the vertex alpha (foliage and hanging lanterns move in the wind, slowly - never busy).
// Cel-painted like the reference: two flat values from the moonlight, a cool shade, a pale moonlit rim on the edges that
// face the moon, roof tile courses, leafy dabs. No chasm fog: it sinks into the backdrop painting with depth (TyDissolve).
// Only drawn where the Tsukiyo look is in force (follows the look wipe).
Shader "TsukiyoCheckpoint/Prop"
{
    Properties
    {
        _Wind ("Wind (sway amount, speed, -, -)", Vector) = (0.14, 0.9, 0, 0)
        _GlowGain ("Light glow gain", Float) = 1.6
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/TsukiyoCheckpoint/Shaders/TsukiyoCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float4 _Wind;
            float _GlowGain;
        CBUFFER_END

        float3 Sway(float3 posOS, float w)
        {
            if (w < 0.001) return posOS;
            float3 o = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
            float t = _Time.y * _Wind.y;
            float ph = dot(o.xz, float2(0.13, 0.17)) + posOS.y * 0.6;
            float gust = 1.0 + _TyPan.w * 0.8;
            posOS.x += sin(t + ph) * _Wind.x * w * gust;
            posOS.z += cos(t * 0.83 + ph * 1.3) * _Wind.x * 0.7 * w * gust;
            return posOS;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/PropCameraLooks/LookTransition/Shaders/LookChasmFog.hlsl"
            #include "Assets/TsukiyoCheckpoint/Shaders/TsukiyoPaint.hlsl"

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float kind : TEXCOORD3;
                float3 positionOS : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 p = Sway(v.positionOS.xyz, v.color.a);
                o.positionWS = TransformObjectToWorld(p);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.kind = v.uv.x;
                o.positionOS = v.positionOS.xyz;
                return o;
            }

            half4 frag(Varyings i, bool front : SV_IsFrontFace) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                clip(TyAt(suv) - 0.5h);

                float3 wp = i.positionWS;
                float3 n = normalize(i.normalWS) * (front ? 1.0 : -1.0);
                float aa = max(length(fwidth(wp)) * 0.75, 1e-4);
                float3 L = TyLight();
                float3 vdir = -normalize(UNITY_MATRIX_V[2].xyz);
                int kind = (int)(i.kind + 0.5);
                float t = _Time.y;

                half3 base = i.color.rgb;
                float big = PixNoise(wp * 0.5);
                float ndl = dot(n, L) + (big - 0.5) * (kind == 2 || kind == 6 ? 0.7 : 0.2);
                half lit = (half)smoothstep(-0.05, 0.2, ndl);
                half3 shade = base * half3(0.66h, 0.7h, 0.8h);           // cool night shade (light enough to read the form)
                half3 c = lerp(shade, base, lit);
                c *= 1.0h + 0.12h * (half)saturate(n.y);                 // the sky's light on what faces up
                half3 glow = 0;

                if (kind == 1)
                {
                    // roof tile courses down the slope, seams across
                    float row = frac(wp.y / 0.18);
                    c = lerp(c, c * 0.62h, SrLine((row - 0.5) * 0.18, 0.012, aa) * 0.8h);
                    float ang = dot(wp.xz, normalize(float2(-n.z, n.x) + 1e-4));
                    c = lerp(c, c * 0.75h, SrLine((frac(ang / 0.16) - 0.5) * 0.16, 0.008, aa) * 0.6h);
                }
                else if (kind == 2)
                {
                    // maple: dark dabs, bright flecks where the moon catches the leaves
                    half dab = (half)smoothstep(0.55, 0.72, PixNoise(wp * 2.6));
                    c = lerp(c, shade * 0.75h, dab * 0.65h);
                    c = lerp(c, base * 1.25h, (half)step(0.78, PixNoise(wp * 4.2 + 7.0)) * lit * 0.7h);
                }
                else if (kind == 6)
                {
                    // pine pads: needle strokes
                    half nd = (half)step(0.6, PixNoise(float3(wp.x * 7.0, wp.y * 2.0, wp.z * 7.0)));
                    c = lerp(c, c * 0.6h, nd * 0.6h);
                    c = lerp(c, base * 1.5h + 0.03h, (half)smoothstep(0.65, 0.9, n.y) * lit * 0.6h);
                }
                else if (kind == 3)
                {
                    c *= 0.9h + 0.15h * (half)PixNoise(float3(wp.x * 2.0, wp.y * 12.0, wp.z * 2.0));
                }
                else if (kind == 0)
                {
                    half keep = (half)step(0.5, PixNoise(wp * 1.6));
                    c = lerp(c, c * 0.8h, SrLine((frac(wp.y / 0.3) - 0.5) * 0.3, 0.008, aa) * keep * 0.5h);
                }
                else if (kind == 4)
                {
                    // lights: steady warm glow, a slow candle flicker per object
                    float seed = dot(float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23), float3(0.37, 0.11, 0.53));
                    half fl = (half)(0.85 + 0.1 * sin(t * 5.3 + seed * 7.0) + 0.05 * sin(t * 11.7 + seed * 3.0));
                    c = base * 0.7h;
                    glow = base * (half)_GlowGain * fl;
                }

                // pale moonlit rim on the edges toward the moon
                half rim = (half)(pow(1.0 - saturate(abs(dot(n, vdir))), 2.5) * saturate(dot(n, L) + 0.45));
                c += TyHex(196, 210, 234) * rim * 0.6h * (half)max(_TyLightDir.w, 0.5);

                // lantern light: a warm lamp inside every building / beside every tree spills onto its walls, and the
                // undersides of the eaves glow from below (the reference's lit village at night)
                if (kind != 4)
                {
                    float3 o = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                    float sc = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                    float lampD = length(wp - (o + float3(0.0, 1.0 * sc, 0.0))) / (3.2 * sc);
                    half spill = (half)saturate(1.0 - lampD);
                    half surf = kind == 0 || kind == 3 || kind == 5 ? 1.0h : 0.35h;
                    half3 warm = TyHex(255, 168, 86);
                    c += warm * spill * spill * 0.42h * surf;
                    c += warm * (half)saturate(-n.y - 0.3) * 0.38h * surf;
                }

                half dis = max(TyDissolve(wp, 20.0, 95.0, 0.85h), TyCalm(suv, 0.1, 0.26) * 0.3h);          // sink into the painting with depth
                c = lerp(c, TyPainting(suv), dis);
                glow *= 1.0h - dis * 0.4h;
                return half4(c + glow * 0.75h, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On ColorMask R Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; };
            Varyings vert(Attributes v) { Varyings o; o.positionCS = TransformObjectToHClip(Sway(v.positionOS.xyz, v.color.a)); return o; }
            half frag(Varyings i) : SV_Target { clip(TyAt(GetNormalizedScreenSpaceUV(i.positionCS)) - 0.5h); return i.positionCS.z; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(Sway(v.positionOS.xyz, v.color.a));
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                clip(TyAt(GetNormalizedScreenSpaceUV(i.positionCS)) - 0.5h);
                return half4(NormalizeNormalPerPixel(i.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
