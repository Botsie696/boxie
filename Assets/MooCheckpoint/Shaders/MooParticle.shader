// "The Mooooo": cartoon particles and the speech bubble, all drawn in the slab behind the track (MoClip) and calmed near
// the runner (MoCalm). One material per shape (_Shape):
//   0 daisy (white petals, yellow heart)   1 heart   2 music note   3 sparkle (four-point star)   4 cloud puff
//   5 the "MOO!" speech bubble (a quad MooController turns to the camera)   6 dust puff (soft)
// Every shape has a plum ink outline; vertex colour tints the fill and carries the alpha.
Shader "MooCheckpoint/Particle"
{
    Properties
    {
        _Shape ("Shape (0 daisy, 1 heart, 2 note, 3 sparkle, 4 cloud, 5 MOO bubble, 6 dust)", Float) = 0
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            Name "MooParticle"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/MooCheckpoint/Shaders/MooCommon.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _Shape;
                half4 _Tint;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; half4 color : COLOR; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; half4 color : TEXCOORD0; float2 uv : TEXCOORD1; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                o.positionCS = MoClip(TransformObjectToWorld(v.positionOS.xyz));
                o.color = v.color * _Tint;
                o.uv = v.uv;
                return o;
            }

            // Inigo Quilez's heart (tip at the bottom), scaled into the quad
            float Heart(float2 p)
            {
                float s = 0.62;
                p = (p - float2(0.0, -0.33)) / s;
                p.x = abs(p.x);
                float d;
                if (p.y + p.x > 1.0) d = length(p - float2(0.25, 0.75)) - 0.35355;
                else
                {
                    float2 a = p - float2(0.0, 1.0), b = p - 0.5 * max(p.x + p.y, 0.0);
                    d = sqrt(min(dot(a, a), dot(b, b))) * sign(p.x - p.y);
                }
                return d * s;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float2 suv = GetNormalizedScreenSpaceUV(i.positionCS);
                clip(MoAt(suv) - 0.5h);
                int shape = (int)(_Shape + 0.5);
                float2 p = i.uv - 0.5;
                float aa = max(fwidth(p.x) + fwidth(p.y), 1e-4);
                half3 ink = NlHex(46, 24, 44);
                half3 fill = i.color.rgb;
                half a = 0;
                half3 c = fill;

                if (shape == 0)
                {
                    float r = length(p), ang = atan2(p.y, p.x);
                    float petals = r - 0.36 * (0.72 + 0.28 * abs(cos(ang * 4.0)));
                    a = SrFill(petals - 0.05, aa);
                    c = lerp(ink, fill, SrFill(petals, aa));
                    c = lerp(c, ink, SrFill(r - 0.16, aa));
                    c = lerp(c, NlHex(255, 196, 40), SrFill(r - 0.12, aa));
                }
                else if (shape == 1)
                {
                    float h = Heart(p);
                    a = SrFill(h - 0.05, aa);
                    c = lerp(ink, fill, SrFill(h, aa));
                    c = lerp(c, half3(1, 1, 1), SrFill(SrEllipse(SrRot(p - float2(-0.16, 0.14), 0.6), float2(0.07, 0.035)), aa));
                }
                else if (shape == 2)
                {
                    // an eighth note: head, stem, flag
                    float head = SrEllipse(SrRot(p - float2(-0.1, -0.22), 0.45), float2(0.14, 0.1));
                    float stem = SrSeg(p, float2(0.03, -0.2), float2(0.03, 0.34)) - 0.035;
                    float flag = SrSeg(p, float2(0.03, 0.34), float2(0.2, 0.12)) - 0.04;
                    float d = min(head, min(stem, flag));
                    a = SrFill(d - 0.05, aa);
                    c = lerp(ink, fill, SrFill(d, aa));
                }
                else if (shape == 3)
                {
                    float2 q = abs(p);
                    float star = pow(q.x, 0.6) + pow(q.y, 0.6) - pow(0.4, 0.6);
                    half core = SrFill(star * 0.5, aa * 1.5);
                    a = max(core, (half)(exp(-length(p) * 9.0) * 0.6));
                    c = lerp(fill * 0.8h, half3(1, 1, 0.95h), core);
                }
                else if (shape == 4 || shape == 6)
                {
                    float d = min(min(length(p - float2(-0.16, -0.05)) - 0.2, length(p - float2(0.15, -0.06)) - 0.19), length(p - float2(0.0, 0.08)) - 0.25);
                    d = max(d, -p.y - 0.2);
                    if (shape == 6)
                    {
                        a = (half)(1.0 - smoothstep(-0.2, 0.05, d));
                        c = fill;
                    }
                    else
                    {
                        a = SrFill(d - 0.04, aa);
                        c = lerp(ink, fill, SrFill(d, aa));
                        c = lerp(c, fill * half3(0.78h, 0.76h, 0.9h), SrFill(0.0 - (p.y + 0.05) + 0.0, aa * 4.0) * SrFill(d + 0.06, aa));
                    }
                }
                else
                {
                    // the "MOO!" speech bubble: a round bubble with a tail, three bold letters
                    float2 q = p * float2(1.0, 1.25);
                    float bub = SrEllipse(q - float2(0.0, 0.06), float2(0.44, 0.3));
                    float tail = max(SrSeg(q, float2(-0.18, -0.16), float2(-0.3, -0.38)) - 0.07 * (1.0 - saturate((-0.16 - q.y) / 0.22)), q.y + 0.4);
                    float d = min(bub, tail);
                    a = SrFill(d - 0.04, aa);
                    c = lerp(ink, NlHex(255, 252, 244), SrFill(d, aa));
                    float2 t = (q - float2(0.0, 0.06)) / 0.17;
                    float g = 1e3;
                    g = min(g, MoGlyph(0, (t - float2(-1.55, 0.0)) * 0.5));
                    g = min(g, MoGlyph(1, (t - float2(-0.35, 0.0)) * 0.5));
                    g = min(g, MoGlyph(1, (t - float2(0.75, 0.0)) * 0.5));
                    g = min(g, MoGlyph(2, (t - float2(1.6, 0.0)) * 0.5));
                    c = lerp(c, ink, SrFill(g - 0.07, aa * 3.0));
                }
                c = MoCalm(c, suv);
                return half4(c, a * i.color.a);
            }
            ENDHLSL
        }
    }
}
