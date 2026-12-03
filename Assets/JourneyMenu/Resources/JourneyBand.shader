// Journey map: one level's world art (its baked postcard) as a band of the map, blended into the band above it by an organic,
// slowly breathing edge (a cloud bank / coastline, not a straight fade), with a lit rim along that edge and a soft shade just
// under it - the worlds read as overlapping layers of one hand-made map. Each band is drawn after the one above, so it laps
// over its neighbour's long, opaque bottom overlap: no dark seam where both would fade.
// One material per band (JourneyMenuController): _UVRect = the RawImage's uvRect (to get back to band pixels),
// _Geo = (band height px, seam distance from the band's top px, edge softness px, edge wander px),
// _Geo2 = (bottom fade length px, seed, band width px, -), _Rim = the world's accent.
// Lives in Resources so Shader.Find / Resources.Load find it in a build.
Shader "UI/JourneyBand"
{
    Properties
    {
        [PerRendererData] _MainTex ("Postcard", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _UVRect ("uvRect", Vector) = (0, 0, 1, 1)
        _Geo ("height, seam from top, softness, wander (px)", Vector) = (500, 150, 14, 46)
        _Geo2 ("bottom fade px, seed, width px", Vector) = (140, 0, 1080, 0)
        _Rim ("Rim colour", Color) = (1, 0.9, 0.6, 1)

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
        CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0

            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color, _Rim;
            float4 _UVRect, _Geo, _Geo2;
            float4 _ClipRect;

            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = v.texcoord;
                OUT.color = v.color * _Color;
                return OUT;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm3(float2 p)
            {
                float v = 0.5 * vnoise(p);
                p = p * 2.03 + float2(17.1, 9.2);
                v += 0.25 * vnoise(p);
                p = p * 2.03 + float2(5.7, 21.3);
                v += 0.125 * vnoise(p);
                return v / 0.875;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 n01 = (IN.texcoord - _UVRect.xy) / max(_UVRect.zw, float2(1e-4, 1e-4));
                float2 px = n01 * float2(_Geo2.z, _Geo.x);
                float fromTop = _Geo.x - px.y;
                float seed = _Geo2.y;
                float t = _Time.y;

                // the edge: a slow swell plus finer billows, drifting a little (a living map)
                float swell = sin(px.x * 0.0047 + seed * 2.13 + t * 0.11);
                float billow = fbm3(float2(px.x * 0.0068 + seed * 3.7 + t * 0.016, seed * 1.31 + t * 0.021)) - 0.5;
                float edge = _Geo.y + (swell * 0.45 + billow * 1.7) * _Geo.w;
                float soft = max(_Geo.z, 1.0);
                float d = fromTop - edge;                    // > 0: inside this band
                float m = smoothstep(-soft, soft, d);
                // a faint wash a little beyond the edge: the worlds bleed into each other, never a cut-out
                m = max(m, smoothstep(-soft * 6.0, 0.0, d) * 0.2);
                // the bottom overlap fades out (hidden under the next band when that one is drawn)
                m *= smoothstep(0.0, max(_Geo2.x, 1.0), px.y);

                fixed3 col = tex2D(_MainTex, IN.texcoord).rgb;
                // a soft shade just under the edge (this band lies on top of the one above) ...
                float under = smoothstep(0.0, soft, d) * (1.0 - smoothstep(soft, soft + 80.0, d));
                col *= 1.0 - 0.24 * under;
                // ... and a lit rim on the edge itself, in the world's colour
                float rim = exp(-(d * d) / (soft * soft * 0.9));
                col = lerp(col, _Rim.rgb, rim * 0.42);

                fixed4 c = fixed4(col, m) * IN.color;
                #ifdef UNITY_UI_CLIP_RECT
                c.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(c.a - 0.001);
                #endif
                return c;
            }
        ENDCG
        }
    }
}
