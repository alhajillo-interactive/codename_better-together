Shader "GnoMore/TerrainGrass"
{
    Properties
    {
        _MainTex ("Mascara", 2D) = "white" {}
        _RootColor ("Color base", Color) = (0.14, 0.36, 0.08, 1)
        _TipColor ("Color puntas", Color) = (0.55, 0.70, 0.15, 1)
        _Size ("Ancho y alto", Vector) = (1, 1, 0, 0)
        _Cutoff ("Recorte", Range(0.1, 0.9)) = 0.5
        _WindStrength ("Movimiento", Range(0, 0.3)) = 0.09
        _WindSpeed ("Velocidad viento", Range(0, 4)) = 1.2
        _WindDirection ("Direccion viento", Vector) = (0.8, 0.6, 0, 0)
        _WaveScale ("Tamano ondas", Range(0.05, 1)) = 0.18
        _TouchStrength ("Reaccion al contacto", Range(0, 2)) = 1.4
        [Toggle(_GRASS_SHADOWS)] _ReceiveShadows ("Recibir sombras", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" "IgnoreProjector"="True" }
        Cull Off
        ZWrite On
        AlphaToMask On

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_MainTex);
        SAMPLER(sampler_MainTex);
        CBUFFER_START(UnityPerMaterial)
            half4 _RootColor;
            half4 _TipColor;
            float4 _Size;
            float4 _WindDirection;
            half _Cutoff;
            float _WindStrength;
            float _WindSpeed;
            float _WaveScale;
            float _TouchStrength;
            half _ReceiveShadows;
        CBUFFER_END

        float4 _GnoTouchers[8];
        int _GnoTouchCount;
        float4 _GnoGrassTrailStarts[16];
        float4 _GnoGrassTrailEnds[16];
        float4 _GnoGrassTrailWeights[16];
        int _GnoGrassTrailCount;

        float2 GrassTrailTilt(int index, float3 pivotWS, float3 upWS, float height)
        {
            float4 start = _GnoGrassTrailStarts[index];
            float4 end = _GnoGrassTrailEnds[index];
            float2 segment = end.xz - start.xz;
            float lengthSquared = dot(segment, segment);
            float along = lengthSquared > 0.000001
                ? saturate(dot(pivotWS.xz - start.xz, segment) / lengthSquared) : 1.0;
            float3 touchPoint = lerp(start.xyz, end.xyz, along);
            float radius = max(start.w, 0.01);
            float2 away = pivotWS.xz - touchPoint.xz;
            float distanceSquared = dot(away, away);
            if (distanceSquared >= radius * radius) return 0;
            float distance = sqrt(distanceSquared);
            float falloff = saturate(1.0 - distance / radius);
            float contactY = pivotWS.y + upWS.y * min(height * 0.5, radius * 0.6);
            float reach = saturate(1.2 - abs(contactY - touchPoint.y) / (radius * 1.5));
            float2 direction = distance > 0.001 ? away / distance : float2(0.8, 0.6);
            float weight = smoothstep(0.0, 1.0, lerp(_GnoGrassTrailWeights[index].x, _GnoGrassTrailWeights[index].y, along));
            return direction * falloff * falloff * reach * weight;
        }

        float3 GrassContact(float3 positionWS, float3 pivotWS, float3 upWS, float height)
        {
            if (height <= 0.0 || _TouchStrength <= 0.0) return positionWS;
            float2 tilt = 0;
            if (_GnoGrassTrailCount > 0)
            {
                [loop]
                for (int segment = 0; segment < min(_GnoGrassTrailCount, 16); segment += 2)
                {
                    float2 recent = GrassTrailTilt(segment, pivotWS, upWS, height);
                    float2 older = GrassTrailTilt(segment + 1, pivotWS, upWS, height);
                    tilt += dot(recent, recent) >= dot(older, older) ? recent : older;
                }
            }
            else
            {
            [loop]
            for (int i = 0; i < min(_GnoTouchCount, 8); i++)
            {
                float4 touch = _GnoTouchers[i];
                float radius = max(touch.w, 0.01);
                float2 away = pivotWS.xz - touch.xz;
                float distanceSquared = dot(away, away);
                if (distanceSquared >= radius * radius)
                    continue;

                float distance = sqrt(distanceSquared);
                float falloff = saturate(1.0 - distance / radius);
                float contactY = pivotWS.y + upWS.y * min(height * 0.5, radius * 0.6);
                float reach = saturate(1.2 - abs(contactY - touch.y) / (radius * 1.5));
                float2 direction = distance > 0.001 ? away / distance : float2(0.8, 0.6);
                tilt += direction * falloff * falloff * reach;
            }
            }

            float magnitudeSquared = dot(tilt, tilt);
            if (magnitudeSquared > 0.00000001)
            {
                float magnitude = sqrt(magnitudeSquared);
                float lean = min(magnitude, 1.0) * _TouchStrength * 0.6;
                float sideways, upright;
                sincos(lean, sideways, upright);
                positionWS.xz += tilt / magnitude * height * sideways;
                positionWS.y -= height * (1.0 - upright);
            }
            return positionWS;
        }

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
            float3 positionWS : TEXCOORD1;
            half4 tintFog : TEXCOORD2;
            half3 upWS : TEXCOORD3;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings GrassVertex(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output = (Varyings)0;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 pivot = TransformObjectToWorld(float3(0, 0, 0));
            float3 up = normalize(TransformObjectToWorldDir(float3(0, 1, 0), false));
            float3 view = GetWorldSpaceViewDir(pivot);
            float3 right = cross(up, view);
            right = dot(right, right) > 0.00001 ? normalize(right) : float3(1, 0, 0);
            float scaleX = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
            float scaleY = length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21));
            float3 position = pivot + right * input.positionOS.x * _Size.x * scaleX
                + up * input.positionOS.y * _Size.y * scaleY;
            float phase = dot(pivot.xz, float2(0.63, 0.47));
            float wave = sin(dot(pivot.xz, _WindDirection.xy) * _WaveScale - _Time.y * _WindSpeed * 0.55);
            float sway = sin(_Time.y * _WindSpeed + phase) * 0.55 + wave * 0.45;
            float height = input.uv.y * input.uv.y * _Size.y * scaleY;
            position.xz += _WindDirection.xy * sway * _WindStrength * height;
            position = GrassContact(position, pivot, up, max(input.positionOS.y * _Size.y * scaleY, 0.0));
            output.positionWS = position;
            output.positionCS = TransformWorldToHClip(position);
            output.uv = input.uv;
            half variation = frac(sin(dot(pivot.xz, float2(12.9898, 78.233))) * 43758.5453);
            output.tintFog = half4(lerp(0.92h, 1.06h, variation) * (1.0h + wave * 0.025h), 1, 1, ComputeFogFactor(output.positionCS.z));
            output.upWS = up;
            return output;
        }
        half GrassAlpha(float2 uv)
        {
            half alpha = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a;
            clip(alpha - _Cutoff);
            return alpha;
        }
        ENDHLSL

        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GrassVertex
            #pragma fragment GrassFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma shader_feature_local_fragment _GRASS_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            half4 GrassFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                half alpha = GrassAlpha(input.uv);
                half3 color = lerp(_RootColor.rgb, _TipColor.rgb, smoothstep(0.0h, 0.85h, input.uv.y));
                Light light = GetMainLight();
                half shade = 1;
                #if defined(_GRASS_SHADOWS)
                    shade = lerp(0.55h, 1.0h, MainLightRealtimeShadow(TransformWorldToShadowCoord(input.positionWS)));
                #endif
                half diffuse = saturate(dot(normalize(input.upWS), light.direction));
                color *= input.tintFog.x * (0.55h + light.color * (0.25h + diffuse * 0.35h)) * shade;
                return half4(MixFog(color, input.tintFog.w), alpha);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode"="DepthOnly" }
            AlphaToMask Off
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GrassVertex
            #pragma fragment GrassDepth
            #pragma multi_compile_instancing
            half GrassDepth(Varyings input) : SV_Target { GrassAlpha(input.uv); return input.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode"="DepthNormalsOnly" }
            AlphaToMask Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex GrassVertex
            #pragma fragment GrassNormals
            #pragma multi_compile_instancing
            half4 GrassNormals(Varyings input) : SV_Target { GrassAlpha(input.uv); return half4(normalize(input.upWS), 0); }
            ENDHLSL
        }
    }
    FallBack Off
}
