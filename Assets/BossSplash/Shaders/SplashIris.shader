// BOSS GAMES splash: shows the splash camera's picture on the top canvas (a RawImage) and opens it like an iris onto
// the journey menu underneath - a hole of _Radius (in screen heights) round _Center (the Totem's eye) with a gold rim,
// the picture zooming in as it opens. Also the finish: violet mist at the top, a vignette, a little grain.
Shader "BossSplash/Iris"
{
    Properties
    {
        [PerRendererData] _MainTex ("Splash", 2D) = "white" {}
        _Center ("Iris centre (screen uv)", Vector) = (0.5, 0.5, 0, 0)
        _Radius ("Iris radius (screen heights)", Float) = 0
        _Zoom ("Zoom", Float) = 1
        _Aspect ("Screen width / height", Float) = 0.46
        _RimColor ("Rim", Color) = (1, 0.83, 0.35, 1)
        _RimWidth ("Rim width", Float) = 0.011
        _Vignette ("Vignette", Range(0, 1)) = 0.5
        _Grain ("Grain", Range(0, 0.1)) = 0.02
        _MistTop ("Mist at the top", Color) = (0.18, 0.14, 0.41, 1)
        _MistAmount ("Mist amount", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            struct appdata_t { float4 vertex : POSITION; float2 texcoord : TEXCOORD0; };
            struct v2f { float4 vertex : SV_POSITION; float2 uv : TEXCOORD0; };

            sampler2D _MainTex;
            float4 _MainTex_ST;
            float4 _Center;
            float _Radius, _Zoom, _Aspect, _RimWidth, _Vignette, _Grain, _MistAmount;
            fixed4 _RimColor, _MistTop;

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                return o;
            }

            float Hash(float2 p) { return frac(sin(dot(p, float2(12.9898, 78.233))) * 43758.5453); }

            fixed4 frag(v2f i) : SV_Target
            {
                float2 c = _Center.xy;
                float2 zuv = (i.uv - c) / _Zoom + c;
                fixed4 col = tex2D(_MainTex, zuv);

                col.rgb = lerp(col.rgb, _MistTop.rgb, smoothstep(0.66, 1.08, zuv.y) * _MistAmount);
                float vig = smoothstep(0.30, 0.86, length((i.uv - 0.5) * float2(1.3, 1.0)));
                col.rgb *= 1.0 - _Vignette * vig;
                col.rgb += (Hash(i.uv * 1373.1 + frac(_Time.y)) - 0.5) * _Grain;

                float d = length((i.uv - c) * float2(_Aspect, 1.0));
                float open = step(0.0001, _Radius);
                float hole = 1.0 - open * (1.0 - smoothstep(_Radius - 0.003, _Radius + 0.003, d));
                float rim = open * exp(-pow((d - _Radius) / _RimWidth, 2.0));
                col.rgb = lerp(col.rgb, _RimColor.rgb, saturate(rim) * 0.9);
                col.a = saturate(hole + rim);
                return col;
            }
            ENDCG
        }
    }
}
