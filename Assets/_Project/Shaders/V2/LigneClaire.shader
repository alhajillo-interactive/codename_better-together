// V2 world shader, «ligne claire» look: three hard bands (light / mid / shadow) where the shadow is a chosen colour, never grey,
// a soft gradient from the ground up (objects sit in the grass like the plants do), flat two-tone patches for big floors, a slightly
// darker silhouette in the same tone, and Unity fog for the aerial perspective. No specular, no ambient term: the palette is authored.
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
        _BandSoftness ("Band Softness", Range(0.001, 0.2)) = 0.04
        _LightInfluence ("Light Colour Influence", Range(0, 1)) = 0.35
        _GroundGradient ("Ground Gradient Strength", Range(0, 1)) = 0.35
        _GradientHeight ("Ground Gradient Height (m)", Float) = 1.2
        _PatchColor ("Patch Colour", Color) = (1, 1, 1, 1)
        _PatchStrength ("Patch Strength", Range(0, 1)) = 0
        _PatchScale ("Patch Scale (1/m)", Float) = 0.12
        _PatchCover ("Patch Cover", Range(0, 1)) = 0.5
        _MottleStrength ("Mottle Strength (painted stains)", Range(0, 0.5)) = 0.14
        _MottleScale ("Mottle Scale (1/m)", Float) = 1.3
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
            half _GroundGradient;
            float _GradientHeight;
            half4 _PatchColor;
            half _PatchStrength;
            float _PatchScale;
            half _PatchCover;
            half _MottleStrength;
            float _MottleScale;
            half _RimDarken;
            half _RimWidth;
        CBUFFER_END

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        // Global dappled light (PostProcessLook): shade spots from an unseen canopy drifting slowly, weak in the clearing
        // (xy centre, z radius) and strong toward the forest. Returns how much of the sun reaches this point.
        float _GnoDappleStrength;
        float4 _GnoDappleClear;

        float DappleHash(float2 p)
        {
            p = frac(p * float2(123.34, 456.21));
            p += dot(p, p + 45.32);
            return frac(p.x * p.y);
        }

        float DappleNoise(float2 p)
        {
            float2 i = floor(p);
            float2 f = frac(p);
            f = f * f * (3.0 - 2.0 * f);
            return lerp(lerp(DappleHash(i), DappleHash(i + float2(1, 0)), f.x), lerp(DappleHash(i + float2(0, 1)), DappleHash(i + float2(1, 1)), f.x), f.y);
        }

        float Dapple(float3 positionWS)
        {
            if (_GnoDappleStrength <= 0.0)
                return 1.0;
            float2 p = positionWS.xz * 0.32 + _Time.y * float2(0.012, 0.007);
            float n = DappleNoise(p) * 0.65 + DappleNoise(p * 2.3 + 7.1) * 0.35;
            float shade = smoothstep(0.42, 0.5, n);
            float fromClearing = saturate((length(positionWS.xz - _GnoDappleClear.xy) - _GnoDappleClear.z) / 6.0);
            return lerp(1.0, shade, _GnoDappleStrength * lerp(0.35, 1.0, fromClearing));
        }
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

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 normal = normalize(input.normalWS);
                // Normal offset on the lookup: flat bands make shadow acne very visible.
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS + normal * 0.05));
                half lit = saturate(dot(normal, light.direction)) * light.shadowAttenuation * Dapple(input.positionWS);

                half softness = _BandSoftness;
                half toLight = smoothstep(_MidThreshold - softness, _MidThreshold + softness, lit);
                half toMid = smoothstep(_ShadowThreshold - softness, _ShadowThreshold + softness, lit);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv).rgb;
                half3 lightColour = _BaseColor.rgb * albedo;
                // Flat patches (two tones, hard edge) break up big floors without a texture.
                float2 patchUV = input.positionWS.xz * _PatchScale;
                half patch = Noise(patchUV) * 0.65 + Noise(patchUV * 2.7 + 13.1) * 0.35;
                lightColour = lerp(lightColour, _PatchColor.rgb, smoothstep(_PatchCover, _PatchCover + 0.02, patch) * _PatchStrength);
                half3 shadowColour = _ShadowColor.rgb * albedo;
                // Painted stains: two octaves of noise projected on the dominant axis, lightening and darkening the flat colour a
                // little, so solid surfaces read as gouache rather than plastic.
                float3 blend = abs(normal);
                float2 mp = (blend.y > max(blend.x, blend.z) ? input.positionWS.xz : blend.x > blend.z ? input.positionWS.zy : input.positionWS.xy) * _MottleScale;
                half mottle = (Noise(mp) * 0.6 + Noise(mp * 2.7 + 3.3) * 0.4 - 0.5) * 2.0;
                half3 stain = mottle * _MottleStrength;
                lightColour *= 1.0 + stain;
                shadowColour *= 1.0 + stain * 0.7;
                half3 midColour = lerp(lightColour, shadowColour, _MidMix);
                half3 colour = lerp(shadowColour, lerp(midColour, lightColour, toLight), toMid);

                // Silhouette: the grazing rim falls to the shadow tone, a hard band like an inked edge.
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half rim = 1.0h - saturate(dot(normal, view));
                colour = lerp(colour, shadowColour, smoothstep(1.0h - _RimWidth, 1.02h - _RimWidth, rim) * _RimDarken);

                // Soft gradient from the ground: the base of everything sinks toward its shadow tone, like the plant stems.
                half grounded = 1.0h - saturate(input.positionWS.y / max(_GradientHeight, 0.01));
                colour = lerp(colour, shadowColour, grounded * grounded * _GroundGradient);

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
