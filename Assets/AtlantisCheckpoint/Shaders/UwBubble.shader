// "Atlantis": bubbles and marine snow (billboard particles). _Ring 1 = a bubble (a bright rim, a glint, a clear middle),
// 0 = a soft speck. Drawn behind the track (depth slab) so they never sit on a leg.
Shader "AtlantisCheckpoint/Bubble"
{
    Properties
    {
        _Ring ("Bubble ring (1) or speck (0)", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent-20" "IgnoreProjector" = "True" }
        Pass
        {
            Name "UwBubble"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/AtlantisCheckpoint/Shaders/UwCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Ring;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 vp = TransformWorldToView(v.positionOS.xyz);
                if (_UwSlab.w > 0.0)
                {
                    float d = -vp.z;
                    float k = saturate((d - _UwSlab.x) / max(_UwSlab.y - _UwSlab.x, 1e-3));
                    vp.z = -(_UwSlab.z + k * _UwSlab.w - 0.6);
                }
                o.positionCS = TransformWViewToHClip(vp);
                o.color = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                half at = UwAt(suv);
                float2 q = i.uv * 2.0 - 1.0;
                float r = length(q);
                float aa = max(fwidth(r), 1e-3);
                half a;
                if (_Ring > 0.5)
                {
                    a = SrLine(r - 0.82, 0.1, aa) * 0.9h + SrFill(r - 0.85, aa) * 0.12h;
                    a = max(a, SrFill(length(q - float2(-0.32, 0.36)) - 0.2, aa));
                }
                else a = (half)saturate(1.0 - r) * (half)saturate(1.0 - r);
                return half4(i.color.rgb, a * i.color.a * at);
            }
            ENDHLSL
        }
    }
}
