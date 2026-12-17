// The world guide of the current mission (MissionBeacon, Bryan 2026-12-17: "mejorar cómo guiamos con shader, con iluminación, con
// balizas"). One shader, two shapes, both on the built-in Quad (uv 0..1, local -0.5..0.5):
//  _Mode 0, the column: a soft vertical beam that always turns to the camera around its own axis (cylindrical billboard), standing on
//    the object's origin; width = the object's x scale, height = its y scale. Bright core, soft edges, faded at the foot and the top,
//    with slow bands rising up it so it reads as "here" from across the camp.
//  _Mode 1, the ring: laid on the ground by its transform; a steady ring plus a second one that keeps opening out from the centre.
// Additive, no depth write, steady brightness (only the bands and the opening ring move), so it never flickers; _Alpha fades it in
// and out from the script (a property of the beacon's own material, set only when it changes).
Shader "GnoMore/MissionBeacon"
{
    Properties
    {
        [HDR] _Color ("Colour (additive)", Color) = (1, 0.48, 0.1, 1)
        _Alpha ("Fade (script)", Range(0, 1)) = 1
        _Mode ("0 column, 1 ring", Float) = 0
        _Bands ("Rising bands per metre (column)", Float) = 0.8
        _Speed ("Band / ring speed", Float) = 0.6
        _Thickness ("Ring thickness (share of the radius)", Range(0.02, 0.5)) = 0.12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+5" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Beacon"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Alpha;
                half _Mode;
                float _Bands;
                float _Speed;
                half _Thickness;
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
                float height : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 world;
                float height = 1.0;
                if (_Mode < 0.5)
                {
                    float3 foot = TransformObjectToWorld(float3(0, 0, 0));
                    float width = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                    height = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
                    float3 toCamera = _WorldSpaceCameraPos - foot;
                    toCamera.y = 0;
                    float3 right = normalize(cross(float3(0, 1, 0), toCamera + float3(1e-4, 0, 0)));
                    world = foot + right * (input.positionOS.x * width) + float3(0, (input.positionOS.y + 0.5) * height, 0);
                }
                else
                {
                    world = TransformObjectToWorld(input.positionOS.xyz);
                }

                output.positionCS = TransformWorldToHClip(world);
                output.uv = input.uv;
                output.height = height;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half glow;
                if (_Mode < 0.5)
                {
                    // Across: bright core, soft sides. Along: in from the foot, out toward the top.
                    half across = 1.0h - abs(input.uv.x * 2.0h - 1.0h);
                    half core = across * across * (0.6h + 0.4h * across);
                    half along = input.uv.y;
                    half ends = smoothstep(0.0h, 0.06h, along) * pow(1.0h - along, 1.6h);
                    half bands = 0.78h + 0.22h * sin((along * input.height * _Bands - _Time.y * _Speed) * 6.2831853h);
                    glow = core * ends * bands;
                }
                else
                {
                    float r = length(input.uv * 2.0 - 1.0);
                    half halfThick = _Thickness * 0.5h;
                    half edge = fwidth(r) * 1.5h + 1e-4h;
                    half ring = 1.0h - smoothstep(halfThick - edge, halfThick + edge, abs(r - (1.0h - halfThick)));
                    float open = frac(_Time.y * _Speed);
                    half wave = (1.0h - smoothstep(halfThick * 0.6h - edge, halfThick * 0.6h + edge, abs(r - open))) * (1.0h - open);
                    half fill = (1.0h - smoothstep(0.7h, 1.0h, r)) * 0.12h;
                    glow = saturate(ring + wave * 0.8h + fill) * step(r, 1.0h);
                }

                return half4(_Color.rgb * glow * _Alpha, 1.0h);
            }
            ENDHLSL
        }
    }
}
