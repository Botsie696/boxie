// "Toy Kingdom" (design 21): everything 3D around the track - the brick islands below it (the background rocks made into
// stepped brick mesas), the houses, castle towers, block trees, golden gate bridges, windmills on them, the brick clouds and
// the bricks floating far away. Toy plastic: flat cartoon light from the upper left (camera relative, as the legs are lit),
// a cool shade, a small glossy highlight; brick joints drawn in world size (a brick stays a brick on a scaled island).
// Vertex colour rgb = colour (linear), a = motion weight; uv0.x = kind, uv0.y = 1 on a rooted foot; uv1 = sail pivot + speed.
//   0 brick wall (running bond joints)  1 plain plastic  2 baseplate top (painted studs)  3 stud / small part (glossy)
//   4 window glass  5 flag (waves)  6 windmill sail (turns round uv1.xyz)  7 water tiles  8 trunk / wood  9 cloud brick
// The islands are ROOTED (their feet reach _RootDepth below the runner) and sink into a pale haze with depth, so nothing
// hangs in the air when the track climbs or drops. Nothing near the track moves except flags and sails.
Shader "ToyKingdomCheckpoint/Prop"
{
    Properties
    {
        _FadeStart ("Haze starts this far below the runner", Float) = 22
        _FadeEnd ("Haze is full this far below the runner", Float) = 90
        _FadeMax ("Haze at most", Range(0, 1)) = 0.85
        _FarStart ("Distance haze from", Float) = 70
        _FarEnd ("Distance haze full at", Float) = 260
        _FarMax ("Distance haze at most", Range(0, 1)) = 0.55
        _RootDepth ("Feet pulled this far below the runner", Float) = 160
        _Wave ("Flag wave", Range(0, 2)) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }
        Pass
        {
            Name "TkProp"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/ToyKingdomCheckpoint/Shaders/TkCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _FadeStart, _FadeEnd, _FadeMax, _FarStart, _FarEnd, _FarMax, _RootDepth, _Wave;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float4 uv1 : TEXCOORD1;
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 wp : TEXCOORD0;
                float3 nWS : TEXCOORD1;
                half4 color : COLOR;
                float kind : TEXCOORD2;
                float3 ps : TEXCOORD3;   // object position in world size (brick joints, studs)
                float3 nOS : TEXCOORD4;
            };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float3 pos = v.positionOS.xyz;
                float3 nrm = v.normalOS;
                float t = _NlBackdrop.y;
                int kind = (int)(v.uv.x + 0.5);
                if (kind == 6 && v.uv1.w != 0.0)
                {
                    // a windmill sail: turn round the hub (object z axis)
                    float a = t * v.uv1.w;
                    float s = sin(a), c = cos(a);
                    float2 d = pos.xy - v.uv1.xy;
                    pos.xy = v.uv1.xy + float2(c * d.x - s * d.y, s * d.x + c * d.y);
                    nrm.xy = float2(c * nrm.x - s * nrm.y, s * nrm.x + c * nrm.y);
                }
                float3 sc = float3(length(unity_ObjectToWorld._m00_m10_m20), length(unity_ObjectToWorld._m01_m11_m21), length(unity_ObjectToWorld._m02_m12_m22));
                float3 wp = TransformObjectToWorld(pos);
                if (kind == 5)
                {
                    // a flag: waves across its plane, more toward its free end (vertex alpha)
                    float3 az = normalize(unity_ObjectToWorld._m02_m12_m22);
                    float ph = wp.x * 0.7 + wp.z * 0.5;
                    wp += az * sin(t * 4.0 + ph + pos.x * 6.0) * 0.12 * v.color.a * _Wave;
                }
                // rooted: the feet of the islands (uv.y = 1) reach far down, so nothing hangs in the air
                if (v.uv.y > 0.5) wp.y = min(wp.y, _NlRun.y - _RootDepth);
                o.wp = wp;
                o.positionCS = TransformWorldToHClip(wp);
                o.nWS = TransformObjectToWorldNormal(nrm);
                o.nOS = nrm;
                o.color = v.color;
                o.kind = v.uv.x;
                o.ps = float3(pos.x * sc.x, (v.uv.y > 0.5 ? (wp.y - unity_ObjectToWorld._m13) : pos.y * sc.y), pos.z * sc.z);
                return o;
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
                float3 ps = i.ps;
                float aa = max(length(fwidth(ps)) * 0.75, 1e-4);
                float3 Lw = TkLightDir();

                float3 nO = normalize(i.nOS);
                if (kind == 0)
                {
                    // brick wall: running bond, bricks 2 long x 0.6 high (world size), a soft light at the top of each course
                    if (abs(nO.y) < 0.6)
                    {
                        float3 tg = normalize(cross(float3(0, 1, 0), nO) + 1e-5);
                        float x = dot(ps, tg);
                        float4 b = TkBond(x, ps.y, 2.0, 0.6, 0.0);
                        float hv = NlHash(b.xy + floor(ps.x * 0.1) * 7.0);
                        // a share of the bricks (vertex alpha) in other toy colours: the many-coloured stacks
                        if (hv < i.color.a) base = TkAny(floor(NlHash(b.xy * 1.7 + 3.0) * 8.0)) * 0.95h;
                        base *= (half)lerp(0.9, 1.05, b.w) * (half)(0.94 + 0.12 * hv);
                        base = lerp(base, base * 0.55h, TkJoint(b.z, 0.022, aa));
                    }
                    else base *= 1.04h;
                }
                else if (kind == 2 && nO.y > 0.6)
                {
                    // a baseplate top: studs on a 0.5 grid, standing up off the face
                    float3 ax = normalize(unity_ObjectToWorld._m00_m10_m20), az = normalize(unity_ObjectToWorld._m02_m12_m22);
                    float2 p = ps.xz;
                    float2 sh = TkStudShift(V, float3(0, 1, 0), ax, az, 0.1);
                    float2 lt = normalize(float2(dot(Lw, ax), dot(Lw, az)) + 1e-4);
                    half lod = (half)saturate((0.15 / aa - 1.2) * 0.6);
                    float2 cell = floor(p / 0.5);
                    float2 q = p - (cell + 0.5) * 0.5;
                    base *= 1.0h - 0.2h * TkStudShadow(q, 0.15, lt, 0.1, aa) * lod;
                    base = TkStudShade(base, TkStud(q, 0.15, sh, lt, aa), lod);
                    float2 cell2 = floor((p - sh) / 0.5);
                    if (any(cell2 != cell)) base = TkStudShade(base, TkStud(p - (cell2 + 0.5) * 0.5, 0.15, sh, lt, aa), lod);
                }
                else if (kind == 7)
                {
                    // water tiles: ripples, white glints drifting
                    float2 p = wp.xz * 0.25;
                    base = lerp(base, base * 1.25h, (half)SrNoise2(p * 2.0 + t * 0.2) * 0.4h);
                    base = lerp(base, NlHex(236, 248, 255), (half)step(0.9, frac(p.x * 0.7 + p.y * 0.3 + t * 0.12 + SrNoise2(p))) * 0.45h);
                }
                else if (kind == 8)
                {
                    base *= (half)(0.9 + 0.12 * step(0.5, frac(ps.y / 0.6)));
                }

                // flat toy light: a warm key from the upper left, a cool sky shade, a small glossy spot
                float ndl = dot(n, Lw);
                half lit = (half)smoothstep(-0.2, 0.35, ndl);
                half3 sunC = NlHex(255, 248, 236), shadeC = NlHex(170, 196, 236);
                half3 c = base * lerp(shadeC * 0.82h, sunC * 1.04h, lit);
                c *= (half)(0.94 + 0.08 * saturate(n.y));
                float3 Hh = normalize(Lw + V);
                half gloss = kind == 9 ? 0.0h : (kind == 3 || kind == 4 ? 0.5h : 0.22h);
                c += (half)pow(saturate(dot(n, Hh)), kind == 3 ? 24.0 : 48.0) * gloss;
                half fres = (half)pow(1.0 - saturate(dot(n, V)), 3.0);
                c += NlHex(200, 230, 255) * fres * 0.12h;
                if (kind == 4)
                {
                    // window glass: sky blue, a slanted shine
                    c = lerp(NlHex(120, 190, 240), NlHex(200, 236, 255), (half)saturate(n.y * 0.5 + 0.5));
                    c = lerp(c, NlHex(250, 252, 255), (half)step(0.82, frac((ps.x + ps.y + ps.z) * 1.3)) * 0.6h);
                }
                if (kind == 9)
                {
                    c = lerp(NlHex(206, 228, 250), NlHex(255, 255, 255), lit);
                }

                // aerial haze: far things lean toward the sky; deep below the runner they sink into the pale toy-world haze
                float dist = length(_WorldSpaceCameraPos - wp);
                half far = (half)(smoothstep(_FarStart, _FarEnd, dist) * _FarMax);
                c = lerp(c, TkSkyLow(), far);
                float below = _NlRun.y - wp.y;
                half hz = (half)(smoothstep(_FadeStart, _FadeEnd, below) * _FadeMax);
                c = lerp(c, NlHex(198, 228, 248), hz);
                return half4(c, 1);
            }
            ENDHLSL
        }
    }
}
