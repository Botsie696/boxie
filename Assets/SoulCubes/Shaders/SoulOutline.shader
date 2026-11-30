// Soul cubes: a cartoon ink outline (inverted hull). Used as an extra material slot on a part, so the part's mesh is
// drawn a second time, pushed out along its normals with front faces culled - only the rim shows. The push uses the
// mesh's smoothed normals from UV3 when the builder baked them (hard-edged meshes like ears / fangs stay closed) and
// the plain normal otherwise. Width is in world units, so scaled parts keep the same line.
Shader "SoulCubes/SoulOutline"
{
    Properties
    {
        _OutlineColor ("Colour", Color) = (0.12, 0.08, 0.1, 1)
        _OutlineWidth ("Width (world units)", Range(0, 0.08)) = 0.02
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        Pass
        {
            Name "SoulOutline"
            Tags { "LightMode" = "UniversalForward" }
            Cull Front
            ZWrite On

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineWidth;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float3 smoothN : TEXCOORD3; };
            struct Varyings { float4 positionCS : SV_POSITION; float fog : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 n = dot(v.smoothN, v.smoothN) > 0.01 ? v.smoothN : v.normalOS;
                float3 nWS = normalize(TransformObjectToWorldNormal(n));
                float3 pWS = TransformObjectToWorld(v.positionOS.xyz) + nWS * _OutlineWidth;
                o.positionCS = TransformWorldToHClip(pWS);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                return half4(MixFog(_OutlineColor.rgb, i.fog), 1);
            }
            ENDHLSL
        }
    }
}
