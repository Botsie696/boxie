// Journey map fog of war (UI). Drawn on one graphic stretched over the whole map content (uv 0..1 = content bottom..top),
// so the clouds scroll with the map. Below _Reveal.x the map is clear (explored); from _Reveal.x a thin veil covers the next
// level (alpha _Reveal.w: a teaser you can just see through); from _Reveal.y the clouds are thick (unexplored). The edges are
// broken up by the cloud noise and the thick edge carries a soft glow (_EdgeColor). Unlocks animate _Reveal upward.
// _Burst (0..1) brightens the edge for an unlock. _Spot opens a soft, cloud-edged clearing in the veil around the next
// level (the goal: light on it). Works under RectMask2D (UNITY_UI_CLIP_RECT) and Mask (stencil).
Shader "UI/JourneyFog"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _FogDeep ("Fog deep", Color) = (0.06, 0.08, 0.16, 1)
        _FogLight ("Fog light", Color) = (0.3, 0.36, 0.52, 1)
        _EdgeColor ("Edge glow", Color) = (1, 0.8, 0.35, 1)
        _Size ("Content size in px (xy)", Vector) = (1080, 8000, 0, 0)
        _Reveal ("x thin starts, y thick starts (px), z edge width (px), w veil alpha", Vector) = (0, 400, 160, 0.45)
        _Drift ("xy drift px/s, z noise scale (1/px), w max alpha", Vector) = (10, 4, 0.0042, 0.94)
        _Burst ("Unlock burst", Range(0, 1)) = 0
        _Spot ("Clearing: xy centre (px, y from the top), z radius (px), w strength", Vector) = (0, 0, 1, 0)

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
        Tags
        {
            "Queue"="Transparent"
            "IgnoreProjector"="True"
            "RenderType"="Transparent"
            "PreviewType"="Plane"
            "CanUseSpriteAtlas"="True"
        }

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

            fixed4 _Color;
            fixed4 _FogDeep, _FogLight, _EdgeColor;
            float4 _Size, _Reveal, _Drift, _Spot;
            float _Burst;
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

            float fbm(float2 p)
            {
                float v = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++)
                {
                    v += a * vnoise(p);
                    p = p * 2.03 + float2(17.1, 9.2);
                    a *= 0.5;
                }
                return v;
            }

            fixed4 frag(v2f IN) : SV_Target
            {
                float2 px = IN.texcoord * _Size.xy;
                float edgeW = max(_Reveal.z, 1.0);

                // well below the thin line nothing is drawn (cheap early out for the explored map)
                if (px.y < _Reveal.x - edgeW * 2.0)
                    return fixed4(0, 0, 0, 0);

                float t = _Time.y;
                float2 q = px * _Drift.z;
                float n1 = fbm(q + float2(t * _Drift.x, t * _Drift.y) * _Drift.z);
                float n2 = fbm(q * 1.7 + float2(-t * _Drift.x * 0.55, t * _Drift.y * 0.3) * _Drift.z + 5.3);
                float cloud = saturate(n1 * 0.62 + n2 * 0.5);

                // ragged edges: the cloud pushes each boundary up or down by up to one edge width
                float wobble = (cloud - 0.5) * edgeW * 1.8;
                float thin = smoothstep(_Reveal.x - edgeW, _Reveal.x + edgeW, px.y + wobble);
                float thick = smoothstep(_Reveal.y - edgeW, _Reveal.y + edgeW, px.y + wobble);
                float cover = thin * _Reveal.w + thick * (1.0 - _Reveal.w);

                // the clearing over the next level: an ellipse (wider than tall) with a cloudy rim; it thins only the veil,
                // never the thick clouds beyond
                float2 sd = (px - _Spot.xy) / float2(max(_Spot.z, 1.0) * 1.6, max(_Spot.z, 1.0));
                float sl = length(sd) + (cloud - 0.5) * 0.4;
                float spot = _Spot.w * (1.0 - smoothstep(0.3, 1.0, sl));
                cover *= 1.0 - spot * (1.0 - thick);

                // puffy clouds: dense, lit on their tops (a second, offset sample is the "shadow" side), small gaps
                // you can just see through; the veil stays soft
                float puff = smoothstep(0.34, 0.66, cloud);
                float density = cover * lerp(0.66, 1.0, puff);
                float under = fbm(q * 1.15 + float2(t * _Drift.x, t * _Drift.y) * _Drift.z + float2(0.0, -0.35));
                float lit = saturate((cloud - under) * 3.0 + 0.5);
                float3 col = lerp(_FogDeep.rgb, _FogLight.rgb, puff * 0.75 + 0.25 * lit);
                col *= lerp(0.82, 1.12, lit);

                // the frontier glows: a band along the thick boundary, brighter during an unlock
                float band = saturate(thick * (1.0 - thick) * 4.0);
                float edge = band * (0.28 + 0.9 * _Burst) * smoothstep(0.35, 0.8, cloud);
                col += _EdgeColor.rgb * edge;

                fixed4 c;
                c.rgb = col;
                c.a = saturate(density * _Drift.w + edge * 0.35);
                c *= IN.color;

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
