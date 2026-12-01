// V2 full-screen pass (FullScreenPassRendererFeature, before post-processing): «ligne claire» ink lines from depth discontinuities
// and a static paper grain, so the whole frame reads as an illustration. Lines take the colour of what they outline, darkened
// toward aubergine (never black), thin out with distance and vanish into the fog like the rest of the aerial perspective.
// Off by default: the global _GnoInkStrength is 0 unless a V2 scene's PostProcessLook sets it, so other scenes are untouched.
Shader "GnoMore/InkAndPaper"
{
    Properties
    {
        _InkColor ("Ink Colour", Color) = (0.23, 0.16, 0.36, 1)
        _InkDarken ("Ink Darken (0 = flat ink colour, 1 = darker copy of the surface)", Range(0, 1)) = 0.55
        _Thickness ("Line Thickness (px at 1080p)", Range(0.5, 3)) = 1.6
        _DepthThreshold ("Depth Step (fraction of distance)", Range(0.005, 0.3)) = 0.08
        _FadeStart ("Line Fade Start (m)", Float) = 12
        _FadeEnd ("Line Fade End (m)", Float) = 30
        _PaperStrength ("Paper Grain", Range(0, 0.2)) = 0.045
        _PaperScale ("Paper Grain Scale (px)", Float) = 1.6
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" }
        ZWrite Off
        ZTest Always
        Cull Off

        Pass
        {
            Name "InkAndPaper"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            half4 _InkColor;
            half _InkDarken;
            float _Thickness;
            float _DepthThreshold;
            float _FadeStart;
            float _FadeEnd;
            half _PaperStrength;
            float _PaperScale;
            float _GnoInkStrength;
            // Scene-wide line thickness multiplier (0 or unset = 1): the trailer draws bolder lines than the game.
            float _GnoInkThickness;

            float Eye(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            float Hash(float2 p)
            {
                p = frac(p * float2(443.897, 441.423));
                p += dot(p, p.yx + 19.19);
                return frac((p.x + p.y) * p.x);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 colour = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_GnoInkStrength <= 0.0)
                    return colour;

                // Second derivative of linear depth (Laplacian): zero on any plane, however slanted, so only real silhouettes and
                // creases ink. Relative to distance so near and far edges weigh alike; the near side of a step draws the line.
                float2 texel = _Thickness * (_GnoInkThickness > 0.0 ? _GnoInkThickness : 1.0) * (_ScreenParams.y / 1080.0) / _ScreenParams.xy;
                float centre = Eye(uv);
                float l = Eye(uv - float2(texel.x, 0));
                float r = Eye(uv + float2(texel.x, 0));
                float d = Eye(uv - float2(0, texel.y));
                float u = Eye(uv + float2(0, texel.y));
                float lap = max(l + r - 2.0 * centre, u + d - 2.0 * centre);
                float edge = smoothstep(_DepthThreshold, _DepthThreshold * 2.0, lap / max(centre, 0.1));
                // Sky has no edges.
                edge *= centre < _ProjectionParams.z * 0.95 ? 1.0 : 0.0;
                edge *= 1.0 - smoothstep(_FadeStart, _FadeEnd, centre);

                half3 ink = lerp(_InkColor.rgb, colour.rgb * _InkColor.rgb * 1.6, _InkDarken);
                colour.rgb = lerp(colour.rgb, ink, edge * _InkColor.a * _GnoInkStrength);

                // Static paper grain (screen space, does not crawl with the camera noise of film grain).
                float2 cell = floor(uv * _ScreenParams.xy / _PaperScale);
                half grain = (Hash(cell) - 0.5) * 2.0 + (Hash(floor(cell / 7.0)) - 0.5);
                colour.rgb *= 1.0 + grain * _PaperStrength * _GnoInkStrength;
                return colour;
            }
            ENDHLSL
        }
    }
}
