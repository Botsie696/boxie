// The map's quest islands: QuestIslandArt renders each island twice into one texture - over BLACK on the left half and
// over WHITE on the right half - so the cut-out never depends on the render pipeline keeping alpha. Here the two are
// compared: alpha = 1 - (white - black), colour = black / alpha. A UI shader (RectMask2D clipping, stencil masks).
Shader "CurveQuest/IslandKey"
{
    Properties
    {
        [PerRendererData] _MainTex ("Black | White renders", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }
    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"

            struct appdata { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float4 world : TEXCOORD1; };

            sampler2D _MainTex;
            fixed4 _Color;
            float4 _ClipRect;

            v2f vert(appdata v)
            {
                v2f o;
                o.world = v.vertex;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                o.color = v.color * _Color;
                return o;
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // the RawImage shows the left (black) half: uv.x 0..0.5; the white render sits 0.5 to the right
                fixed3 b = tex2D(_MainTex, i.uv).rgb;
                fixed3 w = tex2D(_MainTex, i.uv + float2(0.5, 0)).rgb;
                fixed a = saturate(1.0 - dot(w - b, fixed3(0.3333, 0.3333, 0.3334)));
                fixed3 c = a > 0.004 ? saturate(b / a) : fixed3(0, 0, 0);
                fixed4 col = fixed4(c, a) * i.color;
                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.world.xy, _ClipRect);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
