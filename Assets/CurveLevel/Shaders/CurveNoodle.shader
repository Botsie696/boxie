// Curve level: the faint squiggle lines drifting in the dark behind the track (the wallpaper reference).
// Vertex colour (rgb, alpha) x _Fade; a tube, lit a touch brighter along its middle so it reads as a soft line.
Shader "CurveLevel/Noodle"
{
    Properties
    {
        _Fade ("Fade (set per line)", Range(0, 1)) = 1
        _Brightness ("Brightness", Range(0, 2)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-50" "IgnoreProjector" = "True" }

        Pass
        {
            Name "CurveNoodle"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Fade, _Brightness;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; half4 color : COLOR; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 normalWS : TEXCOORD0; half4 color : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = TransformObjectToHClip(v.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(v.normalOS);
                o.color = v.color;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float3 viewDir = normalize(UNITY_MATRIX_V[2].xyz);   // toward the camera (view space +z = backwards)
                half facing = saturate(dot(normalize(i.normalWS), viewDir));
                half3 col = i.color.rgb * _Brightness * (0.72h + 0.38h * facing);
                return half4(col, i.color.a * _Fade);
            }
            ENDHLSL
        }
    }
}
