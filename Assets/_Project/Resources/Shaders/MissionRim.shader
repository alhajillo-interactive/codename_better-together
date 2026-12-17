// The glow on the item of the current mission (MissionBeacon): an additive rim on its silhouette, a touch outside its surface, with
// a slow, slight breath. Drawn as an extra draw of the item's own meshes (Graphics.RenderMesh), so the item's materials are never
// touched. _Alpha fades it in and out from the script.
Shader "GnoMore/MissionRim"
{
    Properties
    {
        [HDR] _Color ("Colour (additive)", Color) = (1, 0.48, 0.1, 1)
        _Alpha ("Fade (script)", Range(0, 1)) = 1
        _Power ("Rim tightness", Range(0.5, 8)) = 2.2
        _Fill ("Flat glow over the whole item", Range(0, 1)) = 0.12
        _Inflate ("Push out along the normals (m)", Range(0, 0.05)) = 0.008
        _Speed ("Breath speed", Float) = 2.2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+4" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Rim"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Alpha;
                half _Power;
                half _Fill;
                float _Inflate;
                float _Speed;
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
                float3 normalWS : TEXCOORD0;
                float3 viewWS : TEXCOORD1;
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
                output.normalWS = normalWS;
                output.viewWS = _WorldSpaceCameraPos - world;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                half facing = saturate(dot(normalize(input.normalWS), normalize(input.viewWS)));
                half rim = pow(1.0h - facing, _Power);
                half breath = 0.75h + 0.25h * sin(_Time.y * _Speed);
                half glow = (rim + _Fill) * breath;
                return half4(_Color.rgb * glow * _Alpha, 1.0h);
            }
            ENDHLSL
        }
    }
}
