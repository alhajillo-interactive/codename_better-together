// The coat of honey on the camper's face in the honey cinematic (PrankCinematic.HoneyCoat): an extra, see-through draw of his own
// meshes, pushed a touch out along the normals, kept only inside a soft ball around his face (_Center, _Radius) and running down in
// drips. _Coverage grows it from the splat (0 = nothing, 1 = the whole ball). Amber, glossy, mostly opaque. His materials are never
// touched (drawn with Graphics.RenderMesh).
Shader "GnoMore/HoneyCoat"
{
    Properties
    {
        _Color ("Honey colour", Color) = (1, 0.55, 0.08, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.82
        _Center ("Centre of the coat (world, script)", Vector) = (0, 0, 0, 0)
        _Facing ("Where his face looks (world, script)", Vector) = (0, 0, 1, 0)
        _Radius ("Radius of the coat (m)", Float) = 0.17
        _Coverage ("Coverage (script)", Range(0, 1.2)) = 1
        _FrontBias ("Less on the back of his head", Range(0, 1)) = 0.6
        _Drip ("Drips running down", Range(0, 1.5)) = 0.6
        _Gloss ("Gloss", Range(0, 1)) = 0.8
        _Inflate ("Thickness, pushed out along the normals (m)", Range(0, 0.03)) = 0.006
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+2" "IgnoreProjector" = "True" }

        Pass
        {
            Name "HoneyCoat"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Opacity;
                float4 _Center;
                float4 _Facing;
                float _Radius;
                half _Coverage;
                half _FrontBias;
                half _Drip;
                half _Gloss;
                float _Inflate;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                float3 world = TransformObjectToWorld(input.positionOS.xyz) + normalWS * _Inflate;
                output.positionCS = TransformWorldToHClip(world);
                output.positionWS = world;
                output.normalWS = normalWS;
                return output;
            }

            float Hash(float2 p)
            {
                return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float a = Hash(i);
                float b = Hash(i + float2(1, 0));
                float c = Hash(i + float2(0, 1));
                float d = Hash(i + float2(1, 1));
                return lerp(lerp(a, b, f.x), lerp(c, d, f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float radius = max(_Radius, 0.01);
                float3 offset = (input.positionWS - _Center.xyz) / radius;

                // Drips: below the centre the ball stretches down in uneven columns.
                float column = ValueNoise(float2(input.positionWS.x + input.positionWS.z, input.positionWS.z - input.positionWS.x) * 22.0);
                float below = saturate(-offset.y);
                offset.y /= 1.0 + _Drip * column * column * 2.2 * below * saturate(_Coverage);

                // Less on the back of his head than on his face.
                float3 facing = normalize(_Facing.xyz + float3(0, 1e-4, 0));
                float back = saturate(-dot(normalize(offset + 1e-4), facing));
                float distance01 = length(offset) * (1.0 + back * _FrontBias * 0.8);

                // A wobbly edge, so it reads as a splat and not as a sphere.
                float edge = _Coverage + (ValueNoise(input.positionWS.xy * 40.0 + input.positionWS.z * 17.0) - 0.5) * 0.18;
                half mask = smoothstep(edge, edge - 0.12, distance01);
                clip(mask - 0.01);

                float3 normal = normalize(input.normalWS);
                float3 view = normalize(_WorldSpaceCameraPos - input.positionWS);
                Light light = GetMainLight();
                half lambert = saturate(dot(normal, light.direction)) * 0.5h + 0.5h;
                float3 halfway = normalize(light.direction + view);
                half shine = pow(saturate(dot(normal, halfway)), lerp(12.0, 90.0, _Gloss)) * _Gloss * 1.6h;
                half rim = pow(1.0h - saturate(dot(normal, view)), 3.0h);

                // Thick honey: darker amber where it faces the light less, a warm glow at the edges, a white glint on top.
                half3 deep = _Color.rgb * half3(0.75h, 0.55h, 0.4h);
                half3 colour = lerp(deep, _Color.rgb, lambert) * light.color + _Color.rgb * rim * 0.6h + shine * light.color;
                half alpha = saturate(_Opacity * mask + shine * 0.3h);
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
