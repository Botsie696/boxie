// "The Mooooo": the cartoon 3D world - floating meadow islands, cows, ducks, the mallard, monkeys, sheep, birds (built
// by MooController from MooMesh kits; no imported assets). Vertex colour = the paint (LINEAR), uv.x = the surface kind,
// uv.y = a per-part seed:
//   0 paint         1 cow hide (black patches in object space)   2 eye white (stays bright)   3 pupil (black + glint)
//   4 grass (tufts)  5 earth (strata, pebbles)   6 foliage (scalloped leaves)   7 glow   8 wood (grain)   9 gloss (noses,
//   beaks, horns: a cartoon shine)   10 wool (curly)   11 water (ripples)
// Look: two-tone cel light with a cool purple shadow and a warm rim, a plum ink outline (inverted hull), then the calm
// veil toward the sky (stronger near the runner). Depth is pushed into the slab behind the track (MoClip) - a leg always
// draws over this world.
Shader "MooCheckpoint/Toon"
{
    Properties
    {
        _Outline ("Outline width (world units)", Float) = 0.05
        _InkColor ("Ink", Color) = (0.16, 0.09, 0.1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+40" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/MooCheckpoint/Shaders/MooCommon.hlsl"
        CBUFFER_START(UnityPerMaterial)
            float _Outline;
            half4 _InkColor;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "MooOutline"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = TransformObjectToWorld(v.positionOS.xyz);
                float3 nw = normalize(TransformObjectToWorldNormal(v.normalOS));
                int kind = (int)(v.uv.x + 0.5);
                float w = _Outline * (kind == 3 ? 0.0 : kind == 2 ? 0.75 : 1.0);
                o.positionCS = MoClip(wp + nw * w);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                clip(MoAt(suv) - 0.5h);
                return half4(MoCalm(_InkColor.rgb, suv), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "MooToon"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float2 kind : TEXCOORD3;
                float3 positionOS : TEXCOORD4;
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = MoClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                o.kind = v.uv;
                o.positionOS = v.positionOS.xyz;
                return o;
            }

            float MoNoise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float n000 = PixHash(i), n100 = PixHash(i + float3(1, 0, 0)), n010 = PixHash(i + float3(0, 1, 0)), n110 = PixHash(i + float3(1, 1, 0));
                float n001 = PixHash(i + float3(0, 0, 1)), n101 = PixHash(i + float3(1, 0, 1)), n011 = PixHash(i + float3(0, 1, 1)), n111 = PixHash(i + float3(1, 1, 1));
                return lerp(lerp(lerp(n000, n100, f.x), lerp(n010, n110, f.x), f.y), lerp(lerp(n001, n101, f.x), lerp(n011, n111, f.x), f.y), f.z);
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                clip(MoAt(suv) - 0.5h);
                float3 n = normalize(i.normalWS);
                float3 V = normalize(GetWorldSpaceViewDir(i.positionWS));
                if (unity_OrthoParams.w > 0.5) V = -UNITY_MATRIX_V[2].xyz;
                int kind = (int)(i.kind.x + 0.5);
                float seed = i.kind.y;
                half3 base = i.color.rgb;
                float3 wp = i.positionWS;
                float aa = max(length(fwidth(wp)), 1e-4);
                half soft = 0.0h;
                half3 c;

                if (kind == 2)
                {
                    // eye white: always bright, a soft grey toward the rim, a little cool shade underneath
                    // the eyes carry the story (who looks at whom): they keep their white and only half the calm veil
                    half rim = (half)smoothstep(0.55, 0.98, 1.0 - saturate(dot(n, V)));
                    c = base * (1.0h - 0.12h * rim) * lerp(half3(0.9h, 0.9h, 0.97h), half3(1, 1, 1), (half)saturate(n.y * 0.5 + 0.75));
                    return half4(MoCalm(c, suv, 0.45h), 1);
                }
                if (kind == 3)
                {
                    // pupil: near black, one white glint up-left toward the light
                    float3 L = normalize(_MoLight.xyz + V * 1.5);
                    half g = (half)smoothstep(0.93, 0.96, dot(n, L));
                    c = lerp(base, half3(1, 1, 1), g);
                    return half4(MoCalm(c, suv, 0.45h), 1);
                }
                if (kind == 7) return half4(MoCalm(base * 1.25h, suv), 1);

                if (kind == 1)
                {
                    // cow hide: black patches in the part's own space (they ride with it)
                    float np = MoNoise3(i.positionOS * 3.2 + seed * 7.1) * 0.65 + MoNoise3(i.positionOS * 7.0 + seed) * 0.35;
                    half spot = (half)smoothstep(0.58 - 0.02, 0.58 + 0.02, np);
                    base = lerp(base, half3(0.025h, 0.022h, 0.03h), spot);
                }
                else if (kind == 4)
                {
                    // grass: a lighter top with darker tufts
                    float2 g = wp.xz * 2.4;
                    float tuft = SrNoise2(g + seed) * 0.6 + SrNoise2(g * 2.7 + 3.0) * 0.4;
                    base *= (half)lerp(0.82, 1.12, smoothstep(0.35, 0.7, tuft));
                    soft = 0.1h;
                }
                else if (kind == 5)
                {
                    // earth: strata and pebbles
                    float st = frac(wp.y * 1.6 + SrNoise2(wp.xz * 0.7) * 0.6);
                    base *= (half)lerp(0.86, 1.04, smoothstep(0.4, 0.6, st));
                    float2 pg = float2(dot(wp.xz, float2(0.7, 0.7)), wp.y) * 3.0;
                    float2 pi = floor(pg);
                    half peb = (half)(PixHash2(pi) > 0.86 ? 1.0 : 0.0) * SrFill(length(frac(pg) - 0.5) - 0.22, 0.08);
                    base = lerp(base, base * 0.65h, peb);
                }
                else if (kind == 6)
                {
                    // foliage: scalloped leaf clumps
                    float lf = MoNoise3(wp * 2.2 + seed);
                    base *= (half)lerp(0.8, 1.12, smoothstep(0.4, 0.62, lf));
                    soft = 0.15h;
                }
                else if (kind == 8)
                {
                    float gr = sin(dot(i.positionOS, float3(0.0, 9.0, 0.0)) * 3.0 + MoNoise3(i.positionOS * 4.0) * 4.0);
                    base *= (half)(0.93 + 0.07 * gr);
                }
                else if (kind == 10)
                {
                    // wool: curls
                    float cw = MoNoise3(i.positionOS * 9.0 + seed);
                    base *= (half)lerp(0.86, 1.06, smoothstep(0.3, 0.7, cw));
                    soft = 0.2h;
                }
                else if (kind == 11)
                {
                    float rp = sin(length(i.positionOS.xz) * 18.0 - _NlBackdrop.y * 1.6);
                    base = lerp(base, base * 1.35h + 0.04h, (half)smoothstep(0.8, 0.95, rp) * 0.6h);
                    soft = 0.3h;
                }

                c = MoCel(base, n, V, soft);
                if (kind == 9)
                {
                    float3 H = normalize(normalize(_MoLight.xyz) + V);
                    c = lerp(c, c * 0.4h + half3(0.6h, 0.6h, 0.6h), (half)smoothstep(0.9, 0.94, dot(n, H)));
                }
                return half4(MoCalm(c, suv), 1);
            }
            ENDHLSL
        }
    }
}
