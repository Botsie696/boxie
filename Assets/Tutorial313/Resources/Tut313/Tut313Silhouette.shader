// Scene 3.13 tutorial buddy: the part of the buddy hidden behind a beam (a face turned away from the camera, the
// bottom, the back) is drawn as a soft see-through silhouette, so the player always sees where it is.
// Queue Geometry+1: after the opaque track has written depth, before the buddy's own body (Geometry+50), so the
// silhouette is tested against the track only, never against the buddy itself.
Shader "Tut313/Silhouette"
{
    Properties
    {
        _Color ("Colour", Color) = (1, 0.6, 0.8, 0.55)
    }
    SubShader
    {
        Tags { "Queue" = "Geometry+1" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off
            ZTest Greater
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Color;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float3 wn : TEXCOORD0; float3 wp : TEXCOORD1; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.wn = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float3 n = normalize(i.wn);
                float3 v = unity_OrthoParams.w > 0.5 ? -UNITY_MATRIX_V[2].xyz : normalize(_WorldSpaceCameraPos - i.wp);
                float edge = pow(1.0 - saturate(dot(n, v)), 2.0);
                return half4(_Color.rgb * (0.8 + 0.6 * edge), _Color.a * (0.55 + 0.45 * edge));
            }
            ENDCG
        }
    }
    Fallback Off
}
