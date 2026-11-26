// V2 vegetation shader, after the stylised fern references: colour runs along the leaf (uv.y 0 base -> 1 tip) from a deep root tone
// to a bright tip, the edges (|uv.x| -> 1) take a warmer edge colour, a lighter midrib runs down the centre and the leaflets are cut
// out of the blade in UV space. Lighting is soft-banded (wrap) with light passing through thin leaves; the back face can carry its own
// inner colour (inside of a trap, of a pitcher, mushroom gills). Wind bends the leaf more toward the tip; the vertex alpha is the phase.
Shader "GnoMore/StylizedPlant"
{
    Properties
    {
        _RootColor ("Root Colour", Color) = (0.76, 0.14, 0.25, 1)
        _TipColor ("Tip Colour", Color) = (1, 0.79, 0.24, 1)
        _GradientPower ("Gradient Power", Range(0.2, 4)) = 1
        _EdgeColor ("Edge Colour", Color) = (0.88, 0.19, 0.25, 1)
        _EdgeWidth ("Edge Width", Range(0, 1)) = 0.25
        _MidribColor ("Midrib Colour (alpha = strength)", Color) = (1, 0.9, 0.63, 0.7)
        _MidribWidth ("Midrib Width", Range(0.001, 0.5)) = 0.07
        _InnerColor ("Back Face Colour", Color) = (1, 0.24, 0.5, 1)
        _InnerMix ("Back Face Mix", Range(0, 1)) = 0
        _ShadowTint ("Shadow Tint (multiplier)", Color) = (0.55, 0.42, 0.72, 1)
        _BandThreshold ("Band Threshold", Range(0, 1)) = 0.4
        _BandSoftness ("Band Softness", Range(0.001, 0.5)) = 0.14
        _Wrap ("Wrap Lighting", Range(0, 1)) = 0.45
        _Translucency ("Translucency", Range(0, 2)) = 0.45
        _Leaflets ("Leaflets per Leaf (0 = whole blade)", Float) = 0
        _LeafSlant ("Leaflet Slant", Float) = 1.2
        _CutDepth ("Cut Starts at |uv.x|", Range(0, 1)) = 0.35
        _CutWidth ("Cut Width", Range(0, 0.5)) = 0
        _SpotColor ("Spot Colour (alpha = strength)", Color) = (0.23, 0.07, 0.38, 0)
        _SpotDensity ("Spot Cells per Unit (object space)", Float) = 5
        _SpotSize ("Spot Size", Range(0, 0.5)) = 0.2
        _GillColor ("Gill Colour, back face (alpha = strength)", Color) = (0.9, 0.7, 0.85, 0)
        _GillCount ("Gill Count", Float) = 48
        _WindStrength ("Wind Strength (m at tip)", Float) = 0.08
        _WindSpeed ("Wind Speed", Float) = 1.4
        _GustStrength ("Gust Strength (extra bend and tip sheen)", Range(0, 2)) = 0
        _TouchStrength ("Touch Strength (bend away from players)", Range(0, 2)) = 0
        [HDR] _GlowColor ("Glow (HDR, unlit)", Color) = (0, 0, 0, 0)
        _GlowStart ("Glow Starts at uv.y", Range(-1, 1)) = 0.7
        _GlowBackOnly ("Glow Only on Back Face", Range(0, 1)) = 0
        _GlowPulse ("Glow Pulse Speed", Float) = 1.5
        _GlowBreath ("Glow Breath (0 steady, 1 fades out fully)", Range(0, 1)) = 0.3
        _GlowRim ("Glow Rim (fresnel halo, times the glow colour)", Range(0, 3)) = 0
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "TransparentCutout" "Queue" = "AlphaTest" }
        Cull Off

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _RootColor;
            half4 _TipColor;
            half _GradientPower;
            half4 _EdgeColor;
            half _EdgeWidth;
            half4 _MidribColor;
            half _MidribWidth;
            half4 _InnerColor;
            half _InnerMix;
            half4 _ShadowTint;
            half _BandThreshold;
            half _BandSoftness;
            half _Wrap;
            half _Translucency;
            float _Leaflets;
            float _LeafSlant;
            half _CutDepth;
            half _CutWidth;
            half4 _SpotColor;
            float _SpotDensity;
            half _SpotSize;
            half4 _GillColor;
            float _GillCount;
            float _WindStrength;
            float _WindSpeed;
            half _GustStrength;
            half _TouchStrength;
            half4 _GlowColor;
            half _GlowStart;
            half _GlowBackOnly;
            float _GlowPulse;
            half _GlowBreath;
            half _GlowRim;
        CBUFFER_END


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

        // Set by PlantInteractionHub: xyz touch point, w radius.
        float4 _GnoTouchers[8];
        int _GnoTouchCount;

        // Wide bands of wind that roll across the field: 0 calm, 1 in the gust.
        float Gust(float3 positionWS)
        {
            float wave = sin(dot(positionWS.xz, float2(0.16, 0.09)) - _Time.y * 1.3);
            return smoothstep(0.55, 1.0, wave);
        }

        float3 Wind(float3 positionWS, float along, float phase)
        {
            float bend = _WindStrength * along * along;
            float t = _Time.y * _WindSpeed + phase * 6.2831;
            float sway = sin(t + dot(positionWS.xz, float2(0.35, 0.21)));
            float flutter = cos(t * 0.83 + phase * 4.1 + positionWS.x * 0.27);
            float3 bent = positionWS + float3(sway, -abs(sway) * 0.3, flutter * 0.6) * bend;

            // A gust leans everything the same way, so the band reads as one wave.
            float gust = Gust(positionWS) * _GustStrength * along * along;
            bent += float3(0.16, -0.05, 0.09) * gust * 1.2;

            // Players part the vegetation: everything above the plant's foot tilts away from each touch point, like a stem
            // pivoting at the ground. The offset grows with the height above the foot and the drop keeps the blade's length, so
            // nothing stretches or sinks into the ground.
            float footY = mul(UNITY_MATRIX_M, float4(0, 0, 0, 1)).y;
            float height = max(positionWS.y - footY, 0.0);
            float2 tilt = 0;
            for (int i = 0; i < _GnoTouchCount; i++)
            {
                float4 touch = _GnoTouchers[i];
                float2 away = positionWS.xz - touch.xz;
                float distance = length(away);
                float falloff = saturate(1.0 - distance / touch.w);
                float reach = saturate(1.2 - abs(positionWS.y - touch.y) / max(touch.w * 1.5, 0.01));
                tilt += away / max(distance, 1e-3) * falloff * falloff * reach;
            }

            float lean = min(length(tilt), 1.0) * _TouchStrength * 0.6;
            float2 dir = length(tilt) > 1e-4 ? normalize(tilt) : 0;
            float sideways = height * sin(lean);
            bent.xz += dir * sideways;
            bent.y -= height * (1.0 - cos(lean));

            return bent;
        }

        // Cut-out leaflets only exist in the _LEAFLETS variant: without it the shader never calls clip(), so solid plants
        // (grass, stems, caps, far crowns) keep early depth rejection and dense foliage stops costing overdraw.
        void Leaflets(float2 uv)
        {
        #ifndef _LEAFLETS
            return;
        #endif
            if (_CutWidth <= 0.0)
                return;
            float across = abs(uv.x);
            float phase = frac(uv.y * _Leaflets - across * _LeafSlant);
            clip(across < _CutDepth || phase > _CutWidth ? 1.0 : -1.0);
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
            #pragma shader_feature_local _LEAFLETS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                half4 color : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                float3 positionOS : TEXCOORD5;
            };

            // Organic speckles in object space: one random disc in about half of the cells.
            half Spots(float3 p)
            {
                if (_SpotColor.a <= 0.0h)
                    return 0.0h;
                p *= _SpotDensity;
                float3 cell = floor(p);
                float h = frac(sin(dot(cell, float3(127.1, 311.7, 74.7))) * 43758.5453);
                float3 centre = 0.3 + 0.4 * frac(h * float3(1.0, 7.13, 13.7));
                float radius = _SpotSize * (0.6 + 0.4 * h);
                float d = length(frac(p) - centre);
                return (h > 0.45 ? 1.0h : 0.0h) * (1.0h - smoothstep(radius * 0.85, radius, d));
            }

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 positionWS = Wind(TransformObjectToWorld(input.positionOS.xyz), input.uv.y, input.color.a);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                output.color = input.color;
                output.positionOS = input.positionOS.xyz;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Frag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                Leaflets(input.uv);
                bool front = IS_FRONT_VFACE(face, true, false);

                half along = saturate(input.uv.y);
                half across = abs(input.uv.x);
                half3 albedo = lerp(_RootColor.rgb, _TipColor.rgb, pow(along, _GradientPower));
                half edge = max(smoothstep(1.0h - _EdgeWidth, 1.0h, across), smoothstep(0.86h, 1.0h, along) * 0.6h);
                albedo = lerp(albedo, _EdgeColor.rgb, edge);
                half rib = (1.0h - smoothstep(_MidribWidth * 0.5h, _MidribWidth, across)) * smoothstep(0.02h, 0.15h, along) * (1.0h - smoothstep(0.75h, 1.0h, along));
                albedo = lerp(albedo, _MidribColor.rgb, rib * _MidribColor.a);
                albedo *= input.color.rgb;
                // Gust sheen: tips catch the light as the wave passes.
                albedo += _TipColor.rgb * Gust(input.positionWS) * _GustStrength * along * along * 0.2h;
                albedo = lerp(albedo, _SpotColor.rgb, Spots(input.positionOS) * _SpotColor.a);
                if (!front)
                {
                    albedo = lerp(albedo, _InnerColor.rgb * lerp(0.75h, 1.1h, along), _InnerMix);
                    // Radial gills under a cap.
                    half spoke = abs(frac(atan2(input.positionOS.z, input.positionOS.x) / 6.2831 * _GillCount) - 0.5h) * 2.0h;
                    albedo = lerp(albedo, _GillColor.rgb, smoothstep(0.75h, 0.9h, spoke) * _GillColor.a);
                }

                float3 normal = normalize(input.normalWS) * (front ? 1.0 : -1.0);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS + normal * 0.05));
                half wrapped = saturate((dot(normal, light.direction) + _Wrap) / (1.0h + _Wrap)) * light.shadowAttenuation * Dapple(input.positionWS);
                half band = smoothstep(_BandThreshold - _BandSoftness, _BandThreshold + _BandSoftness, wrapped);
                half3 colour = lerp(albedo * _ShadowTint.rgb, albedo, band);

                // Sun through the leaf: thin blades glow when seen against the light.
                float3 view = normalize(GetWorldSpaceViewDir(input.positionWS));
                half through = saturate(dot(view, -light.direction));
                colour += albedo * through * through * _Translucency * light.shadowAttenuation * (0.4h + 0.6h * along);

                colour *= lerp(half3(1, 1, 1), light.color, 0.35h);

                // Neon glow: unlit, steady (a slow, shallow breath), saturated colour with a white-hot core.
                half glowMask = smoothstep(_GlowStart, min(_GlowStart + 0.3h, 1.0h), along) * (front ? 1.0h - _GlowBackOnly : 1.0h);
                half pulse = 1.0h - _GlowBreath * (0.5h + 0.5h * sin(_Time.y * _GlowPulse + input.color.a * 6.2831));
                // Neon tube along the silhouette: a crisp line of constant screen width (antialiased with fwidth), so it
                // never shimmers into sub-pixel sparks the bloom would flicker on, as the old pow(fresnel) did.
                half grazing = 1.0h - saturate(abs(dot(view, normal)));
                half grazingWidth = max(fwidth(grazing) * 1.5h, 0.001h);
                half tube = smoothstep(0.72h - grazingWidth, 0.72h + grazingWidth, grazing) * step(0.001h, _GlowRim);
                half3 neon = _GlowColor.rgb;
                half3 whiteHot = lerp(neon, max(neon.r, max(neon.g, neon.b)).xxx, 0.35h);
                // The tube stays under the bloom threshold (1.2): a line one or two pixels wide that bloomed would crawl and
                // flicker as big plants sway; the halo, not the bloom, makes it glow.
                half3 glow = neon * glowMask * pulse
                    + whiteHot * smoothstep(0.7h, 1.0h, glowMask) * 0.35h * pulse
                    + min(whiteHot * tube * _GlowRim, 1.0h);
                colour = MixFog(colour, input.fogFactor);
                // Added after the fog, only partly faded by it: magic lights pierce the haze.
                colour += glow * lerp(0.35h, 1.0h, ComputeFogIntensity(input.fogFactor));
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
            #pragma shader_feature_local _LEAFLETS
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings ShadowVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                float3 positionWS = Wind(TransformObjectToWorld(input.positionOS.xyz), input.uv.y, input.color.a);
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
                output.positionCS = positionCS;
                output.uv = input.uv;
                return output;
            }

            half4 ShadowFrag(Varyings input) : SV_Target
            {
                Leaflets(input.uv);
                return 0;
            }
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
            #pragma shader_feature_local _LEAFLETS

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
            };

            Varyings DepthVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS = TransformWorldToHClip(Wind(TransformObjectToWorld(input.positionOS.xyz), input.uv.y, input.color.a));
                output.uv = input.uv;
                return output;
            }

            half DepthFrag(Varyings input) : SV_Target
            {
                Leaflets(input.uv);
                return 0;
            }
            ENDHLSL
        }

        // Plants must be in the depth-normals prepass too (URP uses it as the depth texture when a feature asks for normals),
        // or full-screen effects would see straight through them.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex NormalsVert
            #pragma fragment NormalsFrag
            #pragma multi_compile_instancing
            #pragma shader_feature_local _LEAFLETS

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
            };

            Varyings NormalsVert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                output.positionCS = TransformWorldToHClip(Wind(TransformObjectToWorld(input.positionOS.xyz), input.uv.y, input.color.a));
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.uv = input.uv;
                return output;
            }

            half4 NormalsFrag(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                Leaflets(input.uv);
                float3 normal = normalize(input.normalWS) * (IS_FRONT_VFACE(face, true, false) ? 1.0 : -1.0);
                return half4(normal, 0);
            }
            ENDHLSL
        }
    }
}
