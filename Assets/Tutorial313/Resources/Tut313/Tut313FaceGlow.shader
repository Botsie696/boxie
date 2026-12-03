// Scene 3.13 tutorial: the "be on THIS side" glow, drawn with Graphics.DrawMesh on a unit quad (uv.x across the face,
// uv.y along it).
//   _Mode 0  face fill: a see-through wash over a whole face of a beam, a bright rim round its edge, brighter toward
//            the corner end (uv.y = 1), with soft bands drifting toward the corner.
//   _Mode 1  L stroke: one arm of the bright L that runs along the safe face and round the inner corner onto the next
//            beam. A soft-edged bar with a hot core; _V0/_V1 = the distance along the L (cubes) at uv.y 0 / 1, so a
//            bright pulse runs continuously across both arms; _Fade.x / .y fade the uv.y 0 / 1 end.
//   _Mode 2  under-glow: for a face turned away from the camera (the bottom), a halo that spills out past the beam's
//            outline (_Size.xy = the face, _Size.zw = the larger quad, _Rim = how far the light reaches).
// Alpha blended so it reads on light and dark tracks; _Color may be HDR (the rim and core feed the bloom).
// _ZTest lets a face turned away from the camera be drawn a second time through the beam (Greater).
Shader "Tut313/FaceGlow"
{
    Properties
    {
        [HDR] _Color ("Colour", Color) = (0.4, 0.86, 1.2, 1)
        _Alpha ("Alpha", Range(0, 1)) = 1
        _Mode ("Mode", Float) = 0
        _Size ("Size (width, length) world", Vector) = (1, 10, 0, 0)
        _Rim ("Rim width world", Float) = 0.12
        _Fill ("Fill strength", Range(0, 1)) = 0.3
        _Flash ("Flash", Range(0, 1)) = 0
        _T ("Time (unscaled)", Float) = 0
        _V0 ("Along-L at v0", Float) = 0
        _V1 ("Along-L at v1", Float) = 1
        _Fade ("End fades (v0, v1)", Vector) = (0, 1, 0, 0)
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("ZTest", Float) = 4
    }
    SubShader
    {
        Tags { "Queue" = "Transparent+10" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Pass
        {
            ZWrite Off
            ZTest [_ZTest]
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha
            Offset -1, -1
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            half4 _Color;
            half _Alpha, _Rim, _Fill, _Flash;
            float _Mode, _T, _V0, _V1;
            float4 _Size, _Fade;

            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                return o;
            }

            half4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                half3 c = _Color.rgb;
                float a;
                if (_Mode < 0.5)
                {
                    // ---- face fill
                    float2 w = max(_Size.xy, 0.001);
                    float2 p = uv * w;
                    float e = min(min(p.x, w.x - p.x), min(p.y, w.y - p.y));   // world distance to the nearest edge
                    float rim = 1.0 - smoothstep(_Rim * 0.35, _Rim, e);
                    float soft = smoothstep(0.0, _Rim * 0.3, e);                 // anti-aliased outer edge
                    float toCorner = smoothstep(0.0, 1.0, uv.y);
                    // bands drifting toward the corner end, one every ~1.6 face widths
                    float band = frac(p.y / (w.x * 1.6) - _T * 0.9);
                    band = smoothstep(0.0, 0.35, band) * (1.0 - smoothstep(0.35, 0.7, band));
                    float fill = _Fill * (0.55 + 0.45 * toCorner) + band * _Fill * 0.55;
                    a = saturate(fill + rim * 0.95 + _Flash * 0.45) * soft;
                    c = lerp(c, half3(1, 1, 1) * max(1.0, _Color.r), saturate(rim * 0.25 + _Flash * 0.6));
                    c *= 1.0 + rim * 0.6;
                }
                else if (_Mode > 1.5)
                {
                    // ---- under-glow: light spilling out from a face the camera cannot see. The quad (_Size.zw) is
                    // larger than the face (_Size.xy); the part under the beam is hidden by the beam itself, so what
                    // shows is a soft halo round the beam's outline on that side.
                    float2 W = max(_Size.zw, 0.001), w = max(_Size.xy, 0.001);
                    float2 p = abs(uv * W - W * 0.5) - w * 0.5;                  // > 0 outside the face
                    float dOut = length(max(p, 0.0));
                    float k = dOut / max(_Rim, 0.001);
                    float halo = exp(-k * k * 1.6) * 0.85 + exp(-k * 0.9) * 0.25;
                    float ripple = 0.85 + 0.15 * sin(k * 5.0 - _T * 5.0);         // light pulsing outward
                    a = saturate(halo * ripple + _Flash * 0.3 * halo);
                    c = lerp(c, half3(1, 1, 1) * max(1.0, _Color.b), saturate(exp(-k * k * 6.0) * 0.35 + _Flash * 0.4));
                }
                else
                {
                    // ---- an arm of the L stroke
                    float d = abs(uv.x - 0.5) * 2.0;
                    float core = 1.0 - smoothstep(0.42, 0.62, d);
                    float halo = (1.0 - smoothstep(0.55, 1.0, d)) * 0.35;
                    float along = lerp(_V0, _V1, uv.y);
                    float pulse = frac(along * 0.22 - _T * 0.75);
                    pulse = smoothstep(0.0, 0.12, pulse) * (1.0 - smoothstep(0.12, 0.45, pulse));
                    float ends = lerp(1.0, smoothstep(0.0, 0.35, uv.y), _Fade.x) * lerp(1.0, smoothstep(0.0, 0.35, 1.0 - uv.y), _Fade.y);
                    a = saturate(core * (0.8 + 0.2 * pulse) + halo + _Flash * 0.3) * ends;
                    c = lerp(c, half3(1, 1, 1) * max(1.0, _Color.r), saturate(core * (0.2 + 0.5 * pulse) + _Flash * 0.5));
                    c *= 1.0 + core * (0.4 + 0.8 * pulse);
                }
                return half4(c, a * _Alpha * _Color.a);
            }
            ENDCG
        }
    }
    Fallback Off
}
