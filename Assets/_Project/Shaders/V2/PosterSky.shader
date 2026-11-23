// V2 sky: a poster gradient (zenith to a pale horizon that matches the fog colour) with flat two-tone cumulus, lit on the sun side
// and lavender on the other, that melt into the horizon like the rest of the aerial perspective.
Shader "GnoMore/PosterSky"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.37, 0.78, 0.94, 1)
        _HorizonColor ("Horizon (= fog colour)", Color) = (1, 0.91, 0.84, 1)
        _HorizonPower ("Horizon Spread", Range(0.5, 8)) = 2.2
        _SunColor ("Sun", Color) = (1, 0.98, 0.9, 1)
        _SunSize ("Sun Size", Range(0, 0.2)) = 0.035
        _CloudColor ("Cloud Light", Color) = (1, 1, 1, 1)
        _CloudShadeColor ("Cloud Shade", Color) = (0.83, 0.78, 0.95, 1)
        _CloudScale ("Cloud Scale", Float) = 1.1
        _CloudCover ("Cloud Cover", Range(0, 1)) = 0.52
        _CloudSpeed ("Cloud Speed", Float) = 0.004
        _CloudShadeOffset ("Cloud Shade Offset", Range(0, 0.5)) = 0.12
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half _HorizonPower;
                half4 _SunColor;
                half _SunSize;
                half4 _CloudColor;
                half4 _CloudShadeColor;
                float _CloudScale;
                half _CloudCover;
                float _CloudSpeed;
                half _CloudShadeOffset;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; };
            struct Varyings { float4 positionCS : SV_POSITION; float3 direction : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.direction = input.positionOS.xyz;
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

            float Fbm(float2 p)
            {
                float value = 0.0;
                float amplitude = 0.55;
                for (int o = 0; o < 4; o++)
                {
                    value += Noise(p) * amplitude;
                    p = p * 2.03 + 17.1;
                    amplitude *= 0.45;
                }
                return value;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                half height = saturate(direction.y);
                half towardHorizon = pow(1.0h - height, _HorizonPower);
                half3 colour = lerp(_ZenithColor.rgb, _HorizonColor.rgb, towardHorizon);

                float3 sun = normalize(_MainLightPosition.xyz);
                half sunDisc = smoothstep(1.0 - _SunSize, 1.0 - _SunSize * 0.85, dot(direction, sun));
                colour = lerp(colour, _SunColor.rgb, sunDisc);

                // Clouds on a flat ceiling: hard-edged blobs, with the shade band on the side away from the sun.
                float2 uv = direction.xz / (direction.y + 0.12) * _CloudScale + _Time.y * _CloudSpeed;
                float density = Fbm(uv);
                float2 towardSun = normalize(sun.xz + 1e-4) * _CloudShadeOffset;
                float densityTowardSun = Fbm(uv + towardSun);
                half cloud = smoothstep(_CloudCover, _CloudCover + 0.015, density);
                half shade = smoothstep(0.0, 0.015, densityTowardSun - density - 0.01);
                half3 cloudColour = lerp(_CloudColor.rgb, _CloudShadeColor.rgb, shade);
                cloudColour = lerp(cloudColour, _HorizonColor.rgb, towardHorizon * 0.85);
                cloud *= smoothstep(0.0, 0.08, direction.y);
                colour = lerp(colour, cloudColour, cloud);

                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
