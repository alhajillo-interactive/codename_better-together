// V2 world shader, «ligne claire» look: three hard bands (light / mid / shadow) where the shadow is a chosen colour, never grey,
// hand-drawn ink cracks projected triplanar on the lit bands, a slightly darker silhouette in the same tone, and Unity fog for the
// aerial perspective. No specular, no ambient term: the palette is authored, not lit.
Shader "GnoMore/LigneClaire"
{
    Properties
    {
        [MainTexture] _BaseMap ("Base Map", 2D) = "white" {}
        [MainColor] _BaseColor ("Light Colour", Color) = (1, 1, 1, 1)
        _ShadowColor ("Shadow Colour", Color) = (0.55, 0.4, 0.65, 1)
        _MidMix ("Mid Band (0 light, 1 shadow)", Range(0, 1)) = 0.4
        _MidThreshold ("Mid Threshold", Range(0, 1)) = 0.5
        _ShadowThreshold ("Shadow Threshold", Range(0, 1)) = 0.12
        _BandSoftness ("Band Softness", Range(0.001, 0.2)) = 0.015
        _LightInfluence ("Light Colour Influence", Range(0, 1)) = 0.35
        [NoScaleOffset] _CrackMap ("Crack Map (R = ink)", 2D) = "black" {}
        _CrackScale ("Crack Tiles per Metre", Float) = 0.25
        _CrackStrength ("Crack Strength", Range(0, 1)) = 0.55
        _InkColor ("Ink Colour", Color) = (0.23, 0.16, 0.36, 1)
        _RimDarken ("Silhouette Darken", Range(0, 1)) = 0.2
        _RimWidth ("Silhouette Width", Range(0, 1)) = 0.22
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Opaque" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _ShadowColor;
            half _MidMix;
            half _MidThreshold;
            half _ShadowThreshold;
            half _BandSoftness;
            half _LightInfluence;
            float _CrackScale;
            half _CrackStrength;
            half4 _InkColor;
            half _RimDarken;
            half _RimWidth;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_CrackMap); SAMPLER(sampler_CrackMap);
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half fogFactor : TEXCOORD3;
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                VertexPositionInputs position = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = position.positionCS;
                output.positionWS = position.positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                output.fogFactor = ComputeFogFactor(position.positionCS.z);
                return output;
            }

            half Crack(float3 positionWS, float3 normalWS)
            {
                float3 weights = pow(abs(normalWS), 4.0);
                weights /= max(weights.x + weights.y + weights.z, 1e-4);
                float3 p = positionWS * _CrackScale;
                half x = SAMPLE_TEXTURE2D(_CrackMap, sampler_CrackMap, p.zy).r;
                half y = SAMPLE_TEXTURE2D(_CrackMap, sampler_CrackMap, p.xz).r;
                half z = SAMPLE_TEXTURE2D(_CrackMap, sampler_CrackMap, p.xy).r;
                return x * weights.x + y * weights.y + z * weights.z;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                // Normal offset on the lookup: flat bands make shadow acne very visible.
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS + normal * 0.05));
                half lit = saturate(dot(normal, light.direction)) * light.shadowAttenuation;

                half softness = _BandSoftness;
                half toLight = smoothstep(_MidThreshold - softness, _MidThreshold + softness, lit);
                half toMid = smoothstep(_ShadowThreshold - softness, _ShadowThreshold + softness, lit);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 lightColour = _BaseColor.rgb * albedo;
                half3 shadowColour = _ShadowColor.rgb * albedo;
                half3 midColour = lerp(lightColour, shadowColour, _MidMix);
                half3 colour = lerp(shadowColour, lerp(midColour, lightColour, toLight), toMid);

                // Silhouette: the grazing rim falls to the shadow tone, a hard band like an inked edge.
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = 1.0h - saturate(dot(normal, view));
                colour = lerp(colour, shadowColour, smoothstep(1.0h - _RimWidth, 1.02h - _RimWidth, rim) * _RimDarken);

                // Cracks read on lit faces and fade inside the shadow, as in a drawing.
                half crack = Crack(input.positionWS, normal) * _CrackStrength * (0.35h + 0.65h * toMid);
                colour = lerp(colour, _InkColor.rgb, crack);

                colour *= lerp(half3(1, 1, 1), light.color, _LightInfluence);
                colour = MixFog(colour, input.fogFactor);
                return half4(colour, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 ShadowVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirection = normalize(_LightPosition - positionWS);
            #else
                float3 lightDirection = _LightDirection;
            #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirection));
            #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
            #endif
                return positionCS;
            }

            half4 ShadowFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            float4 DepthVert(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(input.positionOS.xyz);
            }

            half DepthFrag() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing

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
            };

            Varyings NormalsVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 NormalsFrag(Varyings input) : SV_Target
            {
                return half4(normalize(input.normalWS), 0);
            }
            ENDHLSL
        }
    }
}
