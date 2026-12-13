// The quest loading screen's ring of red legs (CurveLoader). One mesh: a rounded [] loop of 28 leg segments (curved
// corners, a flat slab), uv2.x = the place round the loop (0..1 clockwise from the start corner), uv2.y = the segment's. Flat tone per face like the game's legs (Crimson colours), dark seams,
// and the loading moments are uniforms only (no per-cube work on the CPU): _Intro pops the cubes in clockwise (uv3 =
// each cube's centre),
// _Progress lights them as the Totem passes, _Head glows just behind it, _Pulse runs a flash round the loop at the end.
// Unlit, no keywords: one variant (warmed by CurveLoader before it is ever shown).
Shader "CurveLoader/Leg"
{
    Properties
    {
        _TopCol ("Top", Color) = (0.92, 0.09, 0.3, 1)
        _FrontCol ("Front (to the camera)", Color) = (0.79, 0.1, 0.31, 1)
        _SideCol ("Sides", Color) = (0.54, 0.14, 0.31, 1)
        _BottomCol ("Bottom", Color) = (0.31, 0.16, 0.29, 1)
        _EdgeCol ("Seam", Color) = (0.62, 0.52, 0.78, 1)
        _LitCol ("Lit tint", Color) = (1, 0.5, 0.6, 1)
        [HDR] _HeadCol ("Glow", Color) = (1.5, 1.0, 0.85, 1)
        _Progress ("Progress (laps)", Float) = 0
        _Head ("Head (0..1 round the loop)", Float) = 0
        _Pulse ("Pulse (0..1, -1 off)", Float) = -1
        _Flash ("Flash", Float) = 0
        _Intro ("Intro (0..1)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _TopCol, _FrontCol, _SideCol, _BottomCol, _EdgeCol, _LitCol, _HeadCol;
                float _Progress, _Head, _Pulse, _Flash, _Intro;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; float2 uv2 : TEXCOORD1; float3 centre : TEXCOORD2; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; float2 uv : TEXCOORD1; float2 arc : TEXCOORD2; };

            Varyings vert(Attributes a)
            {
                Varyings o;
                float3 p = a.positionOS.xyz;
                // the cubes pop in one after another, clockwise from the start corner (grow with a little overshoot, settle down)
                float t = saturate((_Intro * 1.35 - a.uv2.y) * 4.0);   // uv2.y = the segment's place (uv2.x runs along it)
                float m = t - 1.0;
                float grow = 1.0 + 2.70158 * m * m * m + 1.70158 * m * m;
                p = a.centre + (p - a.centre) * grow;
                p.y += (1.0 - t) * (1.0 - t) * 1.8;
                o.positionCS = TransformObjectToHClip(p);
                o.normalWS = TransformObjectToWorldNormal(a.normalOS);
                o.uv = a.uv;
                o.arc = a.uv2;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.normalWS);
                // round the curved corners the side walls blend from the side tone to the front tone
                half3 wall = lerp(_SideCol.rgb, _FrontCol.rgb, saturate((abs(n.z) - abs(n.x)) * 1.5 + 0.5));
                half3 col = n.y > 0.5 ? _TopCol.rgb : (n.y < -0.5 ? _BottomCol.rgb : wall);
                float top = n.y > 0.5 ? 1.0 : 0.0;
                // seams: each cube reads on its own, like the game's legs
                float e = min(min(i.uv.x, 1.0 - i.uv.x), min(i.uv.y, 1.0 - i.uv.y));
                float seam = 1.0 - smoothstep(0.035, 0.11, e);
                col = lerp(col, _EdgeCol.rgb * 0.42, seam * 0.5);
                // lit once the Totem has passed (the loop is the progress bar)
                float arc = i.arc.x;
                // dim crimson ahead of the Totem, full red once it has passed (stays the red leg)
                float lit = saturate((_Progress - arc) * 28.0 + 0.5);
                col = lerp(col * 0.46, col * 1.06 + _LitCol.rgb * (0.04 + 0.05 * top), lit);
                // a warm glow just behind the Totem, fading back along the loop
                float behind = frac(_Head - arc + 1.0);
                col += _HeadCol.rgb * lit * exp(-behind * 16.0) * lerp(0.2, 0.45, top) * (1.0 - seam * 0.5);
                // the finish: a flash runs once round the loop
                if (_Pulse >= 0.0)
                {
                    float pd = abs(frac(arc - _Pulse + 0.5) - 0.5);
                    col += _HeadCol.rgb * exp(-pd * pd * 500.0) * lerp(0.45, 0.85, top);
                }
                col += _HeadCol.rgb * _Flash * 0.3;
                return half4(col, 1.0);
            }
            ENDHLSL
        }
    }
}
