// Full-screen glitch for the Full Screen Pass Renderer Feature (URP 17 / Unity 6).
// Reads the camera colour from _BlitTexture (Fetch Color Buffer on) through the Blit vertex
// shader, which also handles the Y flip on every graphics API. Not _MainTex.
//
// Everything except the impact frame is MASKED to the Reels screens (_ScreenRects, viewport
// UV xmin,ymin,xmax,ymax, set every frame by FeelPost), so the hands and background never tear:
//   _GlitchIntensity: horizontal tear bands (rows shifted sideways) + a little RGB split
//   _StaticIntensity: noise + scanlines
//   _CA             : RGB split (replaces URP Chromatic Aberration, which can't be masked)
//   _Invert         : FULL-SCREEN 1-2 frame impact frame: hard two-tone black/white, inverted
// All are 0 at rest; FeelPost turns the renderer feature off then, so it costs nothing.
Shader "Hidden/Feel/Glitch"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        ZWrite Off Cull Off ZTest Always

        Pass
        {
            Name "FeelGlitch"
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _GlitchIntensity;
            float _StaticIntensity;
            float _CA;
            float _Invert;
            float4 _ScreenRects[2];
            float _ScreenCount;

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            // 1 inside any screen rect, 0 outside (hard edge: the phone bezel hides it).
            float InScreens(float2 uv)
            {
                float m = 0;
                for (int i = 0; i < 2; i++)
                {
                    if (i >= (int)_ScreenCount) break;
                    float4 r = _ScreenRects[i];
                    m = max(m, step(r.x, uv.x) * step(uv.x, r.z) * step(r.y, uv.y) * step(uv.y, r.w));
                }
                return m;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float mask = InScreens(uv);
                float t = floor(_Time.y * 30.0);                     // new pattern 30x a second

                // Horizontal tear bands: rows -> floor -> noise -> -0.5..0.5 -> sideways shift.
                float g = _GlitchIntensity * mask;
                float band = floor(uv.y * 100.0);
                float shift = Hash(float2(band, t)) - 0.5;
                float on = step(0.55, Hash(float2(band * 1.7, t + 3.1)));   // only some rows tear
                float off = shift * on * g * 0.06;                              // tears stay readable
                float split = 0.004 * g + 0.006 * _CA * mask;              // CA: ~11 px at 1.0 on 1080p

                half4 c;
                c.r = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(off + split, 0)).r;
                c.g = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(off, 0)).g;
                c.b = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv + float2(off - split, 0)).b;
                c.a = 1;

                // Static + scanlines (screens only).
                float st = _StaticIntensity * mask;
                float noise = Hash(uv * _ScreenParams.xy + t);
                c.rgb += (noise - 0.5) * st * 0.5;
                c.rgb *= 1.0 - st * 0.2 * (0.5 + 0.5 * sin(uv.y * 800.0));

                // Impact frame: two-tone, inverted (white shapes on black become black on white).
                float lum = dot(c.rgb, float3(0.299, 0.587, 0.114));
                float ink = 1.0 - smoothstep(0.42, 0.5, lum);
                c.rgb = lerp(c.rgb, ink.xxx, saturate(_Invert));
                return c;
            }
            ENDHLSL
        }
    }
}
