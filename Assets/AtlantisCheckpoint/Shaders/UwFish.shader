// "Atlantis": the fish - mesh particles (AtlantisController's schools) swimming along their velocity, the tail beating
// (vertex wiggle across the body, stronger toward the tail). Drawn in the depth slab behind the track like the city, so a
// fish can never cover a leg; deep ones sink into the water colour, the ones round the runner are calmed.
// Custom vertex streams (set by AtlantisController): Position, Normal, Color, UV, Center, Velocity, StableRandomX.
// The fish mesh: +z = nose, uv.x 0 tail .. 1 nose, uv.y -1 belly .. 1 back.
//   _Pattern 0  clownfish: orange, three white bands with black edges, black-tipped fins
//   _Pattern 1  school fish: the particle colour, a darker back, a pale belly (the orange fish of reference 3; also tangs)
Shader "AtlantisCheckpoint/Fish"
{
    Properties
    {
        _Pattern ("Pattern (0 clownfish, 1 plain)", Float) = 0
        _Wiggle ("Tail beat", Float) = 0.14
        _Veil ("Calm round the runner", Range(0, 1)) = 0.3
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry+41" }
        Pass
        {
            Name "UwFish"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/AtlantisCheckpoint/Shaders/UwCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Pattern;
                float _Wiggle;
                float _Veil;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;   // world space for particles
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float4 uv0 : TEXCOORD0;         // xy uv, zw centre.xy
                float4 uv1 : TEXCOORD1;         // x centre.z, yzw velocity
                float uv2 : TEXCOORD2;          // stable random
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                half4 color : TEXCOORD2;
                float3 fish : TEXCOORD3;        // uv.x, uv.y, random
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 wp = v.positionOS.xyz;
                float3 centre = float3(v.uv0.zw, v.uv1.x);
                float3 vel = v.uv1.yzw;
                float3 fwd = normalize(vel + float3(1e-4, 0.0, 0.0));
                float3 side = normalize(cross(float3(0, 1, 0), fwd) + float3(0.0, 0.0, 1e-4));
                float len = max(length(wp - centre), 0.05);
                float tailK = saturate(1.0 - v.uv0.x);
                float beat = _UwTime.x * (7.0 + 4.0 * v.uv2) + v.uv2 * 40.0 - v.uv0.x * 3.5;
                wp += side * sin(beat) * _Wiggle * tailK * tailK * len * 2.0;
                o.positionWS = wp;
                float3 vp = TransformWorldToView(wp);
                if (_UwSlab.w > 0.0)
                {
                    float d = -vp.z;
                    float k = saturate((d - _UwSlab.x) / max(_UwSlab.y - _UwSlab.x, 1e-3));
                    vp.z = -(_UwSlab.z + k * _UwSlab.w - 0.4);
                }
                o.positionCS = TransformWViewToHClip(vp);
                o.normalWS = normalize(v.normalOS);
                o.color = v.color;
                o.fish = float3(v.uv0.xy, v.uv2);
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                clip(UwAt(suv) - 0.5h);
                float3 n = normalize(i.normalWS);
                float x = i.fish.x, y = i.fish.y;
                float aa = max(fwidth(x) * 1.5, 1e-4);
                half up = (half)saturate(n.y * 0.5 + 0.5);
                half3 c;
                half3 col = (half3)i.color.rgb;
                if (_Pattern < 0.5)
                {
                    // clownfish
                    c = NlHex(255, 120, 30);
                    float bands = min(min(abs(x - 0.76) - 0.055, abs(x - 0.47) - 0.06), abs(x - 0.17) - 0.035);
                    c = lerp(c, NlHex(22, 14, 16), SrFill(bands - 0.02, aa));
                    c = lerp(c, NlHex(255, 252, 246), SrFill(bands, aa));
                    c = lerp(c, NlHex(22, 14, 16), SrFill(0.07 - x, aa) + SrFill(abs(y) - 0.92, aa * 4.0) * 0.6h);   // fin tips
                    c = lerp(c, NlHex(22, 14, 16), SrFill(length(float2((x - 0.88) * 3.0, y - 0.2)) - 0.12, aa * 3.0));   // eye
                }
                else
                {
                    // school fish: darker back, pale belly, a little eye
                    c = lerp(col * 1.15h + 0.04h, col * 0.62h, (half)smoothstep(-0.3, 0.6, y));
                    c = lerp(c, col * 0.5h, SrFill(0.08 - x, aa));
                    c = lerp(c, NlHex(20, 16, 20), SrFill(length(float2((x - 0.86) * 3.0, y - 0.2)) - 0.12, aa * 3.0));
                }
                c *= lerp(0.62h, 1.08h, up);
                float cs = UwCaustic(i.positionWS.xz * 0.07, _UwTime.x * 0.35);
                c += NlHex(120, 220, 250) * (half)cs * 0.15h * up;
                c = UwDeep(c, i.positionWS.y, 10.0, 80.0) * 1.0h + (half3)_UwAir.rgb * 0.15h;
                float2 dd = (suv - _NlEye.xy) * float2(_ScreenParams.x / max(_ScreenParams.y, 1.0), 1.0);
                half nearR = (half)(1.0 - smoothstep(0.06, 0.28, length(dd)));
                c = lerp(c, lerp(c, (half3)_UwAir.rgb * 1.6h, 0.6h), saturate((half)_Veil * nearR));
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
