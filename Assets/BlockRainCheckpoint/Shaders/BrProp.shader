// "Block Rain" (design 22): everything 3D around the track - the block islands below it (the background rocks made into
// stepped mesas of bevelled blocks), the block towers, houses and trees on them, the pieces drifting down onto them and the
// pieces floating far away. Jewel plastic: flat cartoon light from the upper left (camera relative, as the legs are lit), a
// violet twilight shade, a glossy highlight; tiles drawn in world size (a block stays a block on a scaled island).
// Vertex colour rgb = colour (linear), a = jewel mix (walls) / glow (pieces); uv0.x = kind, uv0.y = 1 on a rooted foot.
//   0 tile wall (blocks of other jewels mixed in by vertex alpha)  1 plain plastic  2 tile top  3 small glossy part
//   4 lit window  5 flag (waves)  7 water  10 piece cube (unit cubes in object space: a bevelled block on every face; vertex
//   alpha = its glow, a piece flashes as it lands)
// The islands are ROOTED (their feet reach _RootDepth below the runner) and sink into a pink haze with depth.
Shader "BlockRainCheckpoint/Prop"
{
    Properties
    {
        _FadeStart ("Haze starts this far below the runner", Float) = 22
        _FadeEnd ("Haze is full this far below the runner", Float) = 140
        _FadeMax ("Haze at most", Range(0, 1)) = 0.5
        _FarStart ("Distance haze from", Float) = 70
        _FarEnd ("Distance haze full at", Float) = 260
        _FarMax ("Distance haze at most", Range(0, 1)) = 0.42
        _RootDepth ("Feet pulled this far below the runner", Float) = 160
        _Wave ("Flag wave", Range(0, 2)) = 1
        _Tile ("Tile size on walls (world units)", Float) = 1.2
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Name "BrProp"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/BlockRainCheckpoint/Shaders/BrCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _FadeStart, _FadeEnd, _FadeMax, _FarStart, _FarEnd, _FarMax, _RootDepth, _Wave, _Tile;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 cube : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 wp : TEXCOORD0;
                float3 nWS : TEXCOORD1;
                half4 color : COLOR;
                float kind : TEXCOORD2;
                float3 ps : TEXCOORD3;   // object position in world size (wall tiles)
                float3 nOS : TEXCOORD4;
                float3 cube : TEXCOORD5;   // piece cubes: the position inside the cube (0..1)
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 pos = v.positionOS.xyz;
                float t = _NlBackdrop.y;
                int kind = (int)(v.uv.x + 0.5);
                float3 sc = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                float3 wp = TransformObjectToWorld(pos);
                if (kind == 5)
                {
                    float3 az = normalize(unity_ObjectToWorld._m02_m12_m22);
                    float ph = wp.x * 0.7 + wp.z * 0.5;
                    wp += az * sin(t * 4.0 + ph + pos.x * 6.0) * 0.12 * v.color.a * _Wave;
                }
                // rooted: the feet of the islands (uv.y = 1) reach far down, so nothing hangs in the air
                if (v.uv.y > 0.5) wp.y = min(wp.y, _NlRun.y - _RootDepth);
                o.wp = wp;
                o.positionCS = TransformWorldToHClip(wp);
                o.nWS = TransformObjectToWorldNormal(v.normalOS);
                o.nOS = v.normalOS;
                o.color = v.color;
                o.kind = v.uv.x;
                o.ps = float3(pos.x * sc.x, (v.uv.y > 0.5 ? (wp.y - unity_ObjectToWorld._m13) : pos.y * sc.y), pos.z * sc.z);
                o.cube = v.cube;
                return o;
            }

            // one cube face: where in it (0..1, x to the right and y up as seen from outside), from the 0..1 cube position
            float2 CubeUV(float3 p, float3 nO)
            {
                float3 an = abs(nO);
                if (an.y > max(an.x, an.z)) return nO.y > 0.0 ? float2(p.x, 1.0 - p.z) : p.xz;
                if (an.x > an.z) return float2(nO.x > 0.0 ? p.z : 1.0 - p.z, p.y);
                return float2(nO.z > 0.0 ? 1.0 - p.x : p.x, p.y);
            }

            // the tile grid on a face: which tile (id) and where in it (f), from a 3D point and the face's normal
            float2 FaceUV(float3 p, float3 nO, out float2 id)
            {
                float3 an = abs(nO);
                float2 q = an.y > max(an.x, an.z) ? p.xz * float2(sign(nO.y), 1.0) : (an.x > an.z ? float2(-p.z * sign(nO.x), p.y) : float2(p.x * sign(nO.z), p.y));
                id = floor(q);
                return q - id;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                int kind = (int)(i.kind + 0.5);
                float3 n = normalize(i.nWS);
                float3 V = unity_OrthoParams.w > 0.5 ? -UNITY_MATRIX_V[2].xyz : normalize(_WorldSpaceCameraPos - i.wp);
                if (dot(n, V) < 0.0) n = -n;   // faces are drawn both sides: light the side we see
                float3 wp = i.wp;
                float t = _NlBackdrop.y;
                half3 base = i.color.rgb;
                float3 nO = normalize(i.nOS);
                float3 Lw = BrLightDir();
                half glow = 0.0h;

                if (kind == 0 || (kind == 2 && nO.y > 0.6))
                {
                    // world-size bevelled tiles; on walls a share of them (vertex alpha) in other jewels
                    float3 p = i.ps / _Tile;
                    float aa = max(length(fwidth(p)) * 0.75, 1e-4);
                    float2 id;
                    float2 f = FaceUV(p, nO, id);
                    float hv = NlHash(id + floor(i.ps.y * 0.05) * 13.0 + nO.x * 7.0 + nO.z * 3.0);
                    if (kind == 0 && hv < i.color.a) base = BrJewel(floor(NlHash(id * 1.7 + 3.0) * 8.0)) * 0.92h;
                    base *= (half)(0.93 + 0.12 * hv);
                    base = BrTile(base, f, aa, 0.6h);
                }
                else if (kind == 10)
                {
                    // a piece cube: a bevelled block on every face (one object unit = one block), glowing as it lands
                    float2 f = saturate(CubeUV(i.cube, nO));
                    float aa = max(length(fwidth(i.cube)) * 0.75, 1e-4);
                    base = BrTile(base, f, aa, 1.0h);
                    glow = i.color.a;
                }
                else if (kind == 7)
                {
                    float2 p = wp.xz * 0.25;
                    base = lerp(base, base * 1.25h, (half)SrNoise2(p * 2.0 + t * 0.2) * 0.4h);
                    base = lerp(base, NlHex(255, 236, 246), (half)step(0.9, frac(p.x * 0.7 + p.y * 0.3 + t * 0.12 + SrNoise2(p))) * 0.45h);
                }

                // flat jewel light: a warm key from the upper left, a violet twilight shade, a glossy spot
                float ndl = dot(n, Lw);
                half lit = (half)smoothstep(-0.2, 0.35, ndl);
                half3 sunC = NlHex(255, 242, 232), shadeC = NlHex(200, 186, 246);
                half3 c = base * lerp(shadeC * 0.98h, sunC * 1.1h, lit) + base * 0.06h;
                c *= (half)(0.94 + 0.08 * saturate(n.y));
                float3 Hh = normalize(Lw + V);
                half gloss = kind == 3 || kind == 10 ? 0.45h : 0.2h;
                c += (half)pow(saturate(dot(n, Hh)), kind == 3 ? 24.0 : 40.0) * gloss;
                half fres = (half)pow(1.0 - saturate(dot(n, V)), 3.0);
                c += NlHex(255, 210, 236) * fres * 0.14h;
                if (kind == 4)
                {
                    // a lit window: warm light, brighter low
                    c = lerp(NlHex(255, 200, 120), NlHex(255, 236, 190), (half)saturate(frac(i.ps.y * 1.3)));
                }
                c += base * glow * 0.9h;

                // aerial haze: far things lean toward the horizon glow; deep below the runner they sink into the pink haze
                float dist = length(_WorldSpaceCameraPos - wp);
                half far = (half)(smoothstep(_FarStart, _FarEnd, dist) * _FarMax);
                c = lerp(c, lerp(BrSkyLow(), BrSkyMid(), 0.35h), far);
                float below = _NlRun.y - wp.y;
                half hz = (half)(smoothstep(_FadeStart, _FadeEnd, below) * _FadeMax);
                c = lerp(c, BrHaze(), hz);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
