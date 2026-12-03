// Scene 3.13 tutorial buddy: marks lying on the track faces, drawn with Graphics.DrawMesh on a unit quad.
//   _Mode 0  a footprint: an oval pad and three toes (uv.y = forward)
//   _Mode 1  a soft round contact shadow
//   _Mode 2  a path dot: a bright round dot with a soft glow ring
// Alpha blended (not additive), so the marks read on light and on dark track alike. _ZTest lets the path be
// drawn a second time "through" the beam (Greater) when it runs over a face turned away from the camera.
Shader "Tut313/Print"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.5, 0.7, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Mode ("Mode", Float) = 0
        _Glow ("Core brightening", Range(0, 2)) = 0.6
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+20" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Color;
            half _Alpha, _Glow;
            float _Mode;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            float blob(float2 p, float2 c, float2 r)
            {
                float2 d = (p - c) / r;
                return 1.0 - smoothstep(0.75, 1.0, length(d));
            }

            half4 frag (v2f i) : SV_Target
            {
                float2 p = i.uv;
                half3 c = _Color.rgb;
                float a;
                if (_Mode < 0.5)
                {
                    float pad = blob(p, float2(0.5, 0.36), float2(0.26, 0.22));
                    float t1 = blob(p, float2(0.28, 0.66), float2(0.09, 0.1));
                    float t2 = blob(p, float2(0.5, 0.74), float2(0.09, 0.1));
                    float t3 = blob(p, float2(0.72, 0.66), float2(0.09, 0.1));
                    a = saturate(pad + t1 + t2 + t3);
                }
                else if (_Mode < 1.5)
                {
                    float d = length(p - 0.5) * 2.0;
                    a = (1.0 - smoothstep(0.2, 1.0, d)) * 0.8;
                }
                else
                {
                    float d = length(p - 0.5) * 2.0;
                    float dotA = 1.0 - smoothstep(0.42, 0.52, d);
                    float ring = (1.0 - smoothstep(0.5, 1.0, d)) * 0.35;
                    a = saturate(dotA + ring);
                    c = lerp(c, half3(1, 1, 1), (1.0 - smoothstep(0.0, 0.35, d)) * _Glow * 0.6);
                }
                return half4(c, a * _Alpha * _Color.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
