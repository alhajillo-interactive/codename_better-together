// The camper's eyes through the honey in the honey cinematic (PrankCinematic.HoneyMask): one quad per eye, facing the camera, drawn
// after the honey coat and over it (ZTest Always; the script only draws them from his front). Cartoon eyes in the game's ink: a
// dark outline, a cream white, a pupil and a glint. _Blink closes them (0 open, 1 shut) by squashing the eye from top and bottom.
// Drawn procedurally (no texture), unlit.
Shader "GnoMore/HoneyEyes"
{
    Properties
    {
        _Opacity ("Opacity", Range(0, 1)) = 1
        _Blink ("Blink, 0 open 1 shut (script)", Range(0, 1)) = 0
        _Look ("Where the pupils look, -1..1 (script)", Vector) = (0, 0, 0, 0)
        _Pupil ("Pupil size", Range(0.1, 0.7)) = 0.38
        _Ink ("Outline and pupil colour", Color) = (0.12, 0.07, 0.03, 1)
        _White ("White of the eye", Color) = (1, 0.97, 0.88, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+3" "IgnoreProjector" = "True" }

        Pass
        {
            Name "HoneyEyes"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half _Opacity;
                half _Blink;
                float4 _Look;
                half _Pupil;
                half4 _Ink;
                half4 _White;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float2 p = input.uv * 2.0 - 1.0;

                // The lid: the eye squashes to a line from top and bottom as it blinks.
                float open = max(0.06, 1.0 - _Blink);
                float d = length(float2(p.x, p.y / open));
                float aa = max(fwidth(d) * 1.5, 1e-3);
                float outline = smoothstep(1.0, 1.0 - aa, d);
                float white = smoothstep(0.82, 0.82 - aa, d);

                // Pupil and glint, kept inside the white (so the lid hides them too).
                float2 pupilAt = p - _Look.xy * 0.3;
                float pupilD = length(pupilAt);
                float pupil = smoothstep(_Pupil, _Pupil - aa, pupilD) * white;
                float glint = smoothstep(0.13, 0.13 - aa, length(pupilAt - float2(-0.13, 0.15))) * white;

                half3 colour = lerp(_Ink.rgb, _White.rgb, white);
                colour = lerp(colour, _Ink.rgb, pupil);
                colour = lerp(colour, half3(1, 1, 1), glint);
                half alpha = outline * _Opacity;
                clip(alpha - 0.01);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
