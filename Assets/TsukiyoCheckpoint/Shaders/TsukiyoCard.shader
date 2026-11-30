// Level 17 "Tsukiyo": the villagers (cut out of the reference painting) standing on the rock tops - camera-facing cards,
// pivot at the feet. TsukiyoController sets per card (MaterialPropertyBlock):
//   _Card  x flip (+1 as painted, -1 mirrored so they face the runner), y arm angle (radians, texture space),
//          z bob (world units), w phase
// The pointing arm turns about the shoulder by warping the painting inside a sector round the arm (no redraw, the art
// stays the reference's); the rest of the body only breathes. A thin ink line round the cut-out, the moon's cool light,
// the chasm fog like the rocks. Only drawn where the Tsukiyo look is in force.
Shader "TsukiyoCheckpoint/Card"
{
    Properties
    {
        _MainTex ("Cut-out (RGBA)", 2D) = "white" {}
        _Arm ("Arm: shoulder uv (xy), finger tip uv (zw)", Vector) = (0.5, 0.7, 0.3, 0.95)
        _ArmShape ("Arm: x sector half width (rad), y radial start (share of arm), z enabled", Vector) = (0.5, 0.15, 0, 0)
        _Aspect ("Texture aspect (w / h)", Float) = 0.5
        _Glow ("Self glow (spirits)", Float) = 0
        _Bob ("Bob speed", Float) = 1.4
        _Card ("Per card (set by script)", Vector) = (1, 0, 0, 0)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }
        Pass
        {
            Name "TsukiyoCard"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/PropCameraLooks/LookTransition/Shaders/LookChasmFog.hlsl"
            #include "Assets/TsukiyoCheckpoint/Shaders/TsukiyoPaint.hlsl"

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_TexelSize;
                float4 _Arm, _ArmShape, _Card;
                float _Aspect, _Glow, _Bob;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 pivot = float3(unity_ObjectToWorld._m03, unity_ObjectToWorld._m13, unity_ObjectToWorld._m23);
                float sx = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float sy = length(float3(unity_ObjectToWorld._m01, unity_ObjectToWorld._m11, unity_ObjectToWorld._m21));
                float3 right = UNITY_MATRIX_V[0].xyz, up = UNITY_MATRIX_V[1].xyz;
                float t = _Time.y * _Bob + _Card.w;
                float breathe = 1.0 + 0.012 * sin(t * 1.3);
                float bob = _Card.z * (0.5 + 0.5 * sin(t)) * sy;
                float3 wp = pivot + right * v.positionOS.x * sx * max(abs(_Card.x), 0.05) + up * (v.positionOS.y * sy * breathe + bob);   // |flip| < 1: turning round like a paper cut-out
                o.positionWS = wp;
                o.positionCS = TransformWorldToHClip(wp);
                o.uv = float2(_Card.x < 0 ? 1.0 - v.uv.x : v.uv.x, v.uv.y);
                return o;
            }

            float2 Warp(float2 uv)
            {
                if (_ArmShape.z < 0.5) return uv;
                float2 A = float2(_Aspect, 1.0);
                float2 P = _Arm.xy * A, T = _Arm.zw * A, p = uv * A;
                float2 rest = T - P;
                float len = max(length(rest), 1e-4);
                float a = _Card.y;
                float2 rel = p - P;
                float r = length(rel);
                float phi = atan2(rel.y, rel.x);
                float th = atan2(rest.y, rest.x) + a * 0.5;
                float dphi = abs(atan2(sin(phi - th), cos(phi - th)));
                float hw = _ArmShape.x + abs(a) * 0.5;
                float m = 1.0 - smoothstep(hw, hw + 0.3, dphi);
                float wr = smoothstep(_ArmShape.y * len, (_ArmShape.y + 0.3) * len, r) * (1.0 - smoothstep(len * 1.25, len * 1.5, r));
                float k = -a * m * wr;
                return (P + SrRot(rel, k)) / A;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                half amt = TyAt(suv);
                clip(amt - 0.5h);
                float2 uv = Warp(i.uv);
                half4 tex = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv);
                // ink outline round the cut-out
                float2 px = _MainTex_TexelSize.xy * 1.6;
                half n = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(px.x, 0)).a;
                n = max(n, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(px.x, 0)).a);
                n = max(n, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv + float2(0, px.y)).a);
                n = max(n, SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv - float2(0, px.y)).a);
                half a = tex.a;
                half aOut = max(a, n * 0.9h);
                if (aOut < 0.02h) discard;
                half3 ink = TyHex(20, 16, 22);
                half3 c = (tex.rgb * a + ink * (aOut - a)) / max(aOut, 1e-3h);
                // the night: a little cooler and darker than the poster, the spirits glow
                c *= half3(0.96h, 0.96h, 1.0h);
                half3 glow = tex.rgb * (half)_Glow * a;
                half dis = max(TyDissolve(i.positionWS, 20.0, 95.0, 0.85h), TyCalm(suv, 0.1, 0.26) * 0.3h);
                c = lerp(c, TyPainting(suv), dis);
                glow *= 1.0h - dis;
                return half4(c + glow, aOut);
            }
            ENDHLSL
        }
    }
}
