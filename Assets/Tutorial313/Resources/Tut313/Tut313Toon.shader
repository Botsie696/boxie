// Scene 3.13 tutorial buddy: soft two-tone toon shading with a rim, pipeline independent (the light direction is
// a property the buddy sets from the scene's sun, so it needs no URP light data). Vertex colour multiplies the colour
// (the crumb particles use it; the buddy's own meshes are white).
Shader "Tut313/Toon"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 1, 1, 1)
        _ShadeColor ("Shade multiplier", Color) = (0.62, 0.6, 0.78, 1)
        [HDR] _Emission ("Emission", Color) = (0, 0, 0, 0)
        _RimColor ("Rim colour", Color) = (1, 1, 1, 1)
        _Rim ("Rim strength", Range(0, 2)) = 0.45
        _LightDir ("Light direction (world, toward the light)", Vector) = (0.35, 0.85, -0.4, 0)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+50" "RenderType" = "Opaque" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite On
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Color, _ShadeColor, _Emission, _RimColor;
            half _Rim;
            float4 _LightDir;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; fixed4 color : COLOR; };
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; fixed4 color : COLOR; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.color = v.color;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.wn);
                float3 l = normalize(_LightDir.xyz);
                float ndl = dot(n, l);
                float lit = smoothstep(-0.05, 0.2, ndl);
                // ortho: the view direction is the camera's back axis everywhere
                float3 v = unity_OrthoParams.w > 0.5 ? -UNITY_MATRIX_V[2].xyz : normalize(_WorldSpaceCameraPos - i.wp);
                float rim = pow(1.0 - saturate(dot(n, v)), 3.0) * _Rim;
                half3 baseC = _Color.rgb * i.color.rgb;
                half3 c = lerp(baseC * _ShadeColor.rgb, baseC, lit) + _RimColor.rgb * rim * (0.35 + 0.65 * lit) + _Emission.rgb;
                return half4(c, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
