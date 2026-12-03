// "Ocean Drive" (3.12, design 17): the palm islands below the track - the background rocks made into coral-limestone keys
// (OceanDriveController builds the cliff templates) and everything standing on them: palms, art deco hotels, lifeguard
// towers, umbrellas, lamp posts. Flat cartoon light from the low sun (camera-relative, as the legs are lit), a violet
// shade, a pink sunset rim on the edges. Vertex colour rgb = colour (linear), a = sway; uv.x = kind:
//   0 cliff (limestone strata)  1 sand  2 lawn  3 palm trunk  4 palm frond (sways)  5 stucco wall  6 window (lit at dusk)
//   7 neon tube (emissive)  8 dark trim  9 lamp glow (emissive warm)
// The columns are ROOTED (uv.y = 1 feet pulled _RootDepth below the runner) and melt with depth into the PAINTING behind
// them (OdPaint.OdPaintingAt at their screen spot - never a warm / yellow fog, never a flat slab). Props never move except the
// fronds swaying in place.
Shader "OceanDriveCheckpoint/Prop"
{
    Properties
    {
        _FadeStart ("Haze starts this far below the runner", Float) = 26
        _FadeEnd ("Haze is full this far below the runner", Float) = 95
        _FadeMax ("Haze at most", Range(0, 1)) = 1
        _Sway ("Frond sway", Range(0, 2)) = 1
        _RootDepth ("Feet pulled this far below the runner", Float) = 170
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Name "OdProp"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/OceanDriveCheckpoint/Shaders/OdCommon.hlsl"
            #include "Assets/OceanDriveCheckpoint/Shaders/OdPaint.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _FadeStart, _FadeEnd, _FadeMax, _Sway, _RootDepth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 wp : TEXCOORD0;
                float3 nWS : TEXCOORD1;
                half4 color : COLOR;
                float kind : TEXCOORD2;
                float4 sp : TEXCOORD3;   // screen position (the painting colour to melt into)
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                // rooted: the feet of the islands and towers (uv.y = 1) reach far down into the bay haze, so nothing ever
                // hangs in the air when the track climbs or drops - they rise out of the water (as Apocalypse roots its city)
                if (v.uv.y > 0.5) wp.y = min(wp.y, _NlRun.y - _RootDepth);
                float t = _NlBackdrop.y;
                float sw = v.color.a * _Sway;
                if (sw > 0.0)
                {
                    float ph = wp.x * 0.21 + wp.z * 0.17;
                    float gust = 0.6 + 0.4 * sin(t * 0.37 + ph * 0.3);
                    wp += float3(sin(t * 1.3 + ph), sin(t * 2.1 + ph * 1.7) * 0.4, cos(t * 1.1 + ph)) * sw * 0.16 * gust;
                }
                o.wp = wp;
                o.positionCS = TransformWorldToHClip(wp);
                o.sp = ComputeScreenPos(o.positionCS);
                o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.kind = v.uv.x;
                return o;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                int kind = (int)(i.kind + 0.5);
                float3 n = normalize(i.nWS);
                float3 viewF = unity_OrthoParams.w > 0.5 ? -UNITY_MATRIX_V[2].xyz : normalize(_WorldSpaceCameraPos - i.wp);
                if (dot(n, viewF) < 0.0) n = -n;   // faces are drawn both sides: light the side we see
                float3 wp = i.wp;
                half d = OdDuskK();
                float t = _NlBackdrop.y;
                half3 base = i.color.rgb;
                float aa = max(length(fwidth(wp)) * 0.75, 1e-4);

                // surface detail by kind
                if (kind == 0)
                {
                    // limestone strata, a weathered band now and then
                    float st = frac(wp.y / 1.6 + 0.3 * sin(wp.x * 0.13 + wp.z * 0.11));
                    base *= (half)(0.92 + 0.1 * step(0.55, st));
                    base = lerp(base, base * 0.75h, SrLine(st - 0.02, 0.03, 0.02));
                    base *= (half)(0.94 + 0.12 * SrNoise2(wp.xz * 0.3 + wp.y * 0.2));
                }
                else if (kind == 1)
                {
                    base *= (half)(0.95 + 0.08 * SrNoise2(wp.xz * 2.0));
                }
                else if (kind == 2)
                {
                    base *= (half)(0.88 + 0.18 * SrNoise2(wp.xz * 1.5));
                }
                else if (kind == 3)
                {
                    base *= (half)(0.8 + 0.25 * step(0.5, frac(wp.y * 3.2)));          // trunk rings
                }

                // flat cartoon light: low warm sun, violet shade, a pink rim
                float3 L = normalize(_OdLight.xyz + float3(0, 1e-4, 0));
                float ndl = dot(n, L);
                half lit = (half)smoothstep(-0.05, 0.25, ndl);
                half3 sunC = lerp(NlHex(255, 226, 190), NlHex(255, 170, 200), d);
                half3 shadeC = lerp(NlHex(150, 128, 200), NlHex(90, 80, 170), d);
                half3 c = base * lerp(shadeC, sunC * 1.08h, lit);
                if (kind != 6 && kind != 7 && kind != 9) c *= (half)(0.92 + 0.08 * saturate(n.y));   // tops a touch brighter
                float3 V = normalize(_WorldSpaceCameraPos - wp);
                if (unity_OrthoParams.w > 0.5) V = -UNITY_MATRIX_V[2].xyz;
                half fres = (half)pow(1.0 - saturate(dot(n, V)), 3.0);
                half back = (half)saturate(dot(n, -L) * 0.5 + 0.5);
                c += lerp(NlHex(255, 130, 90), NlHex(255, 70, 170), d) * fres * back * 0.35h;

                half3 e = 0;
                if (kind == 6)
                {
                    // windows: some lit warm (more at dusk), the rest glass catching the sunset
                    float3 cell = floor(wp * 1.4);
                    half on = (half)step(PixHash(cell), 0.15 + 0.6 * d);
                    half3 glass = lerp(NlHex(70, 110, 150), NlHex(255, 150, 140), (half)saturate(n.y * 0.5 + 0.4) * (1.0h - d));
                    c = lerp(glass * 0.8h, NlHex(255, 200, 130), on);
                    e += NlHex(255, 170, 90) * on * (0.2h + 0.8h * d);
                }
                else if (kind == 7)
                {
                    c = base;
                    e += base * (1.0h + 1.6h * d) * OdFlicker(floor(wp.x * 0.5) + floor(wp.z * 0.5) * 7.0, t);
                }
                else if (kind == 9)
                {
                    c = base;
                    e += base * (0.4h + 1.6h * d);
                }

                // depth haze below the runner: the column melts INTO THE PAINTING behind it (its sky / bay colour at this spot
                // on screen) - aerial perspective, so a rooted column rises out of the picture instead of standing as a slab
                float below = _NlRun.y - wp.y;
                half hz = (half)(smoothstep(_FadeStart, _FadeEnd, below) * _FadeMax);
                half3 bay = OdPaintingAt(i.sp.xy / max(i.sp.w, 1e-5), d);
                c = lerp(c + e, bay, hz);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
