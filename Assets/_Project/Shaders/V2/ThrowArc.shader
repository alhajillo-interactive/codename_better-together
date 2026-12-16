// Aim arc of a throw (ThrowAim): the path a carried item would fly, drawn by a LineRenderer while the gnome holds the right click.
// Dashes that scroll from the hands toward the landing point, a soft edge across the line, a fade near the hands so it never
// covers the view, and a dimmer pass where the arc runs behind walls (so a throw over a hedge still shows where it lands).
// ThrowAim sets _Length (m) on a property block every frame so the dashes keep their size whatever the arc's length.
Shader "GnoMore/ThrowArc"
{
    Properties
    {
        _Color ("Colour (alpha = strength)", Color) = (1, 1, 1, 0.9)
        _DashLength ("Dash + gap length (m)", Float) = 0.32
        _Gap ("Gap share of a dash", Range(0, 0.9)) = 0.45
        _Scroll ("Scroll speed (m/s, toward the landing)", Float) = 1.6
        _FadeIn ("Fade near the hands (m)", Float) = 0.6
        _Occluded ("Strength behind walls", Range(0, 1)) = 0.3
        _Length ("Arc length (m, set by ThrowAim)", Float) = 5
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Color;
            float _DashLength;
            half _Gap;
            float _Scroll;
            float _FadeIn;
            half _Occluded;
            float _Length;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.uv = input.uv;
            output.color = input.color;
            return output;
        }

        half ArcAlpha(Varyings input)
        {
            // Along the line: metres from the hands; dashes move toward the landing point.
            float metres = input.uv.x * _Length;
            float phase = (metres - _Time.y * _Scroll) / max(_DashLength, 0.01);
            float f = frac(phase);
            float aa = max(fwidth(phase), 1e-4);
            half dash = saturate((1.0 - _Gap - f) / aa) * saturate(f / aa + 0.5);

            // Across the line: soft rounded edge.
            half across = 1.0 - abs(input.uv.y * 2.0 - 1.0);
            half edge = smoothstep(0.0, 0.45, across);

            half fadeIn = saturate(metres / max(_FadeIn, 0.01));
            return dash * edge * fadeIn * _Color.a * input.color.a;
        }
        ENDHLSL

        // Behind walls: a faint copy, so the landing point still reads through a hedge or a rock.
        Pass
        {
            Name "ArcOccluded"
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Greater
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(_Color.rgb * input.color.rgb, ArcAlpha(input) * _Occluded);
            }
            ENDHLSL
        }

        Pass
        {
            Name "Arc"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing

            half4 Frag(Varyings input) : SV_Target
            {
                return half4(_Color.rgb * input.color.rgb, ArcAlpha(input));
            }
            ENDHLSL
        }
    }

    FallBack Off
}
