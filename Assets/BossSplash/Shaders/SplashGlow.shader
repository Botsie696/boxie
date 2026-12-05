// BOSS GAMES splash: every light in it, added on top (no bloom pass needed): the snakes' ribbons (TrailRenderer, uv.y
// across the ribbon), the corner rings, the twinkling stars, soft glows and the gold lines beside GAMES.
// _Shape: 0 soft disc, 1 ring, 2 ribbon, 3 four-point star, 4 line.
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
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                float _Shape;
                float _Intensity;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; half4 color : COLOR; };

            Varyings vert(Attributes i)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(i.positionOS.xyz);
                o.uv = i.uv;
                o.color = i.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 p = i.uv * 2.0 - 1.0;
                float d = length(p);
                float a;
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
                else
                {
                    a = pow(saturate(sin(i.uv.y * 3.14159265)), 3.0) * smoothstep(0.0, 0.2, i.uv.x) * smoothstep(1.0, 0.8, i.uv.x);
                }
                half4 c = _Color * i.color;
                return half4(c.rgb * (c.a * a * _Intensity), 0);
            }
            ENDHLSL
        }
    }
}
