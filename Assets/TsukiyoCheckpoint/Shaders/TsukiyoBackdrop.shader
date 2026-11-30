// Level 17 "Tsukiyo" (MainScene prop camera 3.12, design 9): the reference painting behind everything - a screen-filling
// quad at the far plane drawn after the opaque scene (it only shows where nothing else was drawn), on Tsukiyo's side of
// the look wipe only (NeonBackdrop skips designs above 7).
//   painting   TyScene.png: the reference above its water, its own moon lifted out (TsukiyoBuilder); alpha = sky mask
//   moon       the painting's moon (TyMoon.png) drawn again where the runner is: it drifts after the runner and does
//              NOT pan with the valley, so the peaks slide past it when the path turns - it follows you. It sits behind
//              the peaks (sky mask) and lights the sky and the clouds round it.
//   life       ink clouds drifting across the sky (lit when they pass the moon), two mist bands sliding through the
//              valley, the warm windows / maples flickering like lantern light, a slow breathe and pan with the heading
//   calm       the painting fades into the chasm mist toward the bottom, where the cliffs and the village stand, and the
//              grade keeps it a step below the legs (the legs stay the brightest, cleanest thing on screen)
// Driven by TsukiyoController (_TyPan, _TyMoon) and NeonLevelsController (_NlLook, _NlBackdrop).
Shader "TsukiyoCheckpoint/Backdrop"
{
    Properties
    {
        _TexScene ("Painting (rgb) + sky mask (a)", 2D) = "black" {}
        _TexSky ("Sky layer (the sky alone, behind the peaks filled)", 2D) = "black" {}
        _TexMoon ("Moon (rgba)", 2D) = "black" {}
        _PicSize ("Picture px (w, h), painted moon centre px (x, y down)", Vector) = (672, 980, 274, 86)
        _Place ("Placement: visible width px, focus x 0..1, top px, pan share", Vector) = (520, 0.5, 6, 1)
        _MoonPx ("Moon: radius px, disc share of its texture, -, -", Vector) = (78, 0.78, 0, 0)
        _Fade ("Below: fade start px, fade end px, mist band y px, mist band half height px", Vector) = (530, 880, 600, 130)
        _Grade ("Grade: desaturate, brightness, vignette, motion", Vector) = (0.04, 0.9, 0.22, 1)
        _MistColor ("Mist colour", Color) = (0.78, 0.8, 0.83, 1)
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+503" "RenderType" = "Transparent" "IgnoreProjector" = "True" "PreviewType" = "Plane" }
        Pass
        {
            Name "TsukiyoBackdrop"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite Off
            ZTest LEqual
            Cull Off
            Blend One OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma target 3.5
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Assets/TsukiyoCheckpoint/Shaders/TsukiyoPaint.hlsl"   // TyBackdrop: the whole painting (shared with the valley)

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes v)
            {
                Varyings o;
                float2 p = v.uv * 2.0 - 1.0;
                #if UNITY_REVERSED_Z
                    o.positionCS = float4(p, 1e-6, 1.0);
                #else
                    o.positionCS = float4(p, 1.0 - 1e-6, 1.0);
                #endif
                o.uv = v.uv;
                #if UNITY_UV_STARTS_AT_TOP
                    if (_ProjectionParams.x < 0) o.uv.y = 1.0 - o.uv.y;
                #endif
                return o;
            }

            // The material's properties are read by TsukiyoController and handed to TyBackdrop as globals (the cliffs,
            // the village and the villagers dissolve into the very same picture).
            half4 Frag(Varyings i) : SV_Target
            {
                half amt = TyAt(i.uv);
                if (amt < 0.001h) return 0;
                return half4(TyBackdrop(i.uv) * amt, amt);
            }
            ENDHLSL
        }
    }
}
