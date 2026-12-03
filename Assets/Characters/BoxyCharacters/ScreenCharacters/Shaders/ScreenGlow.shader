// Face screens / lenses of the screen characters (computerguy, greenscreen, neonbyte, toby, nova).
// Unlit + glow: the face atlas is drawn self-lit, so it reads the same in every lighting. CubeCharacterControl drives
// _EmissionColor at runtime (screenGlow * screenTint * flicker). Built-in pipeline, mobile friendly (one texture fetch).
Shader "Characters/ScreenGlow"
{
    Properties
    {
        _MainTex ("Face atlas", 2D) = "black" {}
        [HDR] _EmissionColor ("Glow (tint x strength)", Color) = (1.3, 1.3, 1.3, 1)
        _Reflect ("Glass sheen", Range(0, 1)) = 0.18
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" }
        LOD 100
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            sampler2D _MainTex; float4 _MainTex_ST;
            half4 _EmissionColor;
            half _Reflect;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; half fres : TEXCOORD1; UNITY_FOG_COORDS(2) };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                float3 n = normalize(UnityObjectToWorldNormal(v.normal));
                float3 vd = normalize(WorldSpaceViewDir(v.vertex));
                o.fres = pow(1.0 - saturate(dot(n, vd)), 3.0);       // glass edge sheen
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                half4 c = tex2D(_MainTex, i.uv);
                c.rgb = c.rgb * _EmissionColor.rgb + i.fres * _Reflect;
                c.a = 1;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    FallBack "Unlit/Texture"
}
