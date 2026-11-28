// Pixel VFX for uGUI: procedural shapes (ring, streak, burst, square) or a sprite, broken into
// chunky pixels and eroded with a step(noise) instead of fading.
// - Use on an Image WITHOUT a sprite for the procedural shapes: UV is then always 0..1
//   (never an atlas sub-rect), so pixelation and erosion stay stable.
// - Multiplies the vertex colour (RGB and A): Image colour, CanvasGroup alpha and colour tweens work.
// - RectMask2D (UnityGet2DClipping) and Mask (stencil) supported, like UI/Default.
// - _HDRBoost > 1 pushes the colour past 1.0 so ONLY these effects reach the Bloom threshold (1.2).
Shader "UI/Feel/PixelVFX"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite (Shape = 4 only)", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Enum(Ring,0,Streak,1,Burst,2,Square,3,Sprite,4)] _Shape ("Shape", Float) = 0
        _Progress ("Progress (ring radius 0..1)", Range(0,1)) = 0.5
        _Thickness ("Thickness", Range(0.01,1)) = 0.15
        _Pixel ("Pixels across", Float) = 32
        _Erode ("Erode (0 = whole, 1 = gone)", Range(0,1)) = 0
        _Core ("White hot core", Range(0,1)) = 0
        _HDRBoost ("HDR boost", Float) = 1

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="False" }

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
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 2.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float _Shape, _Progress, _Thickness, _Pixel, _Erode, _Core, _HDRBoost;

            v2f vert(appdata_t v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.worldPosition = v.vertex;
                o.vertex = UnityObjectToClipPos(o.worldPosition);
                o.texcoord = v.texcoord;
                o.color = v.color * _Color;                 // vertex colour: Image colour + CanvasGroup alpha
                return o;
            }

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            fixed4 frag(v2f i) : SV_Target
            {
                // 1. Pixelate the UV first, then build the shape from it.
                float n = max(2.0, _Pixel);
                float2 cell = floor(i.texcoord * n);
                float2 uv = (cell + 0.5) / n;
                float2 p = uv * 2.0 - 1.0;
                float r = length(p);

                float mask = 0;
                fixed4 tex = fixed4(1,1,1,1);
                if (_Shape < 0.5)                    // ring
                    mask = step(abs(r - _Progress), _Thickness * 0.5);
                else if (_Shape < 1.5)               // streak: thick in the middle, pointed ends
                    mask = step(abs(p.y), _Thickness * (1.0 - abs(p.x)));
                else if (_Shape < 2.5)               // burst star
                {
                    float a = atan2(p.y, p.x);
                    float spikes = pow(abs(cos(a * 4.0)), 6.0);
                    float outer = 0.35 + 0.65 * spikes;
                    mask = step(r, outer * _Progress) * step(_Progress * 0.45, r);
                }
                else if (_Shape < 3.5)               // square (debris)
                    mask = 1;
                else                                 // sprite (after-images)
                {
                    tex = tex2D(_MainTex, uv) + _TextureSampleAdd;
                    mask = step(0.3, tex.a);
                }

                // 2. Pixel erosion: whole pixels drop out (no soft fade).
                mask *= step(_Erode, hash21(cell + 17.0));

                fixed4 col = i.color * fixed4(tex.rgb, 1);
                col.rgb = lerp(col.rgb, fixed3(1,1,1), _Core);
                col.rgb *= _HDRBoost;                // > 1 only for effects: these alone bloom
                col.a *= mask;

                #ifdef UNITY_UI_CLIP_RECT
                col.a *= UnityGet2DClipping(i.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(col.a - 0.001);
                #endif
                return col;
            }
            ENDCG
        }
    }
}
