// Landing marker of a throw's aim arc (ThrowAim): a flat ring on the surface the arc hits, with a second ring that keeps
// shrinking into the centre, so the spot reads as "it lands here". Drawn on the built-in Quad (uv 0..1), laid on the surface.
// ThrowAim tints it (_Color on a property block) when the arc ends on another gnome or on the camper.
Shader "GnoMore/ThrowTarget"
{
    Properties
    {
        _Color ("Colour (alpha = strength)", Color) = (1, 1, 1, 0.9)
        _Thickness ("Ring thickness (share of the radius)", Range(0.02, 0.5)) = 0.14
        _Pulse ("Inner ring speed (per second)", Float) = 1.4
        _Dot ("Centre dot (share of the radius)", Range(0, 0.4)) = 0.12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Target"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Offset -1, -1
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Thickness;
                float _Pulse;
                half _Dot;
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

            // Antialiased band between inner and outer radius.
            half Band(float r, float inner, float outer)
            {
                float aa = max(fwidth(r), 1e-4);
                return saturate((r - inner) / aa) * saturate((outer - r) / aa);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float r = length(input.uv * 2.0 - 1.0);
                half outer = Band(r, 1.0 - _Thickness, 0.98);

                // A ring that shrinks from the edge to the centre and fades as it goes.
                float t = frac(_Time.y * _Pulse);
                float radius = lerp(0.95, _Dot, t);
                half inner = Band(r, radius - _Thickness * 0.6, radius) * (1.0 - t) * 0.8;

                float aa = max(fwidth(r), 1e-4);
                half centre = saturate((_Dot - r) / aa);

                half alpha = max(max(outer, inner), centre) * _Color.a;
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
