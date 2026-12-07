// BOSS GAMES splash: every light in it, added on top (no bloom pass needed): the snakes' ribbons (TrailRenderer, uv.y
// across the ribbon), the corner rings, the twinkling stars, soft glows and the hearts that float up from the Totem.
// _Shape: 0 soft disc, 1 ring, 2 ribbon, 3 four-point star, 4 line, 5 heart. GPU-instanced (colour per instance).
Shader "BossSplash/Glow"
{
    Properties
    {
        _Color ("Colour (alpha = strength)", Color) = (1, 1, 1, 1)
        _Shape ("Shape", Float) = 0
        _Intensity ("Intensity", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Shape;
                float _Intensity;
            CBUFFER_END
            UNITY_INSTANCING_BUFFER_START(Props)
                UNITY_DEFINE_INSTANCED_PROP(float4, _Color)
            UNITY_INSTANCING_BUFFER_END(Props)

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings vert(Attributes i)
            {
                Varyings o;
                UNITY_SETUP_INSTANCE_ID(i);
                UNITY_TRANSFER_INSTANCE_ID(i, o);
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }

            float Dot2(float2 v) { return dot(v, v); }

            // a heart's signed distance (Inigo Quilez): tip at (0, 0), lobes on top, ~1.1 tall
            float SdHeart(float2 p)
            {
                p.x = abs(p.x);
                if (p.y + p.x > 1.0) return sqrt(Dot2(p - float2(0.25, 0.75))) - 0.35355339;
                return sqrt(min(Dot2(p - float2(0.0, 1.0)), Dot2(p - 0.5 * max(p.x + p.y, 0.0)))) * sign(p.x - p.y);
            }

            half4 frag(Varyings i) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(i);
                half4 c = (half4)UNITY_ACCESS_INSTANCED_PROP(Props, _Color) * i.color;
                float2 p = i.uv * 2.0 - 1.0;
                float d = length(p);
                float a;
                half3 extra = 0;
                if (_Shape < 0.5)
                {
                    a = saturate(1.0 - d);
                    a *= a;
                }
                else if (_Shape < 1.5)
                {
                    a = exp(-pow((d - 0.78) / 0.10, 2.0)) + 0.18 * saturate(1.0 - d) * saturate(1.0 - d);
                }
                else if (_Shape < 2.5)
                {
                    a = pow(saturate(sin(i.uv.y * 3.14159265)), 1.6);
                }
                else if (_Shape < 3.5)
                {
                    float2 q = abs(p);
                    a = exp(-q.x * 16.0) * exp(-q.y * 2.6) + exp(-q.y * 16.0) * exp(-q.x * 2.6) + 0.8 * saturate(1.0 - d * 2.4);
                    a *= saturate(1.0 - d);
                }
                else if (_Shape < 4.5)
                {
                    a = pow(saturate(sin(i.uv.y * 3.14159265)), 3.0) * smoothstep(0.0, 0.2, i.uv.x) * smoothstep(1.0, 0.8, i.uv.x);
                }
                else
                {
                    // a candy heart: solid, a soft halo, a little white glint on its left lobe
                    float2 h = p * 0.75 + float2(0.0, 0.55);
                    float sd = SdHeart(h);
                    float aa = max(fwidth(sd), 1e-4);
                    a = saturate(0.5 - sd / aa) + 0.3 * exp(-max(sd, 0.0) * 11.0) * saturate(1.0 - d);
                    float2 gl = h - float2(-0.24, 0.80);
                    extra = exp(-Dot2(gl) * 220.0) * 0.75 * saturate(0.5 - sd / aa);
                }
                return half4((c.rgb * a + extra) * (c.a * _Intensity), 0);
            }
            ENDHLSL
        }
    }
}
