// Neon halo around a glowing plant (lantern mushrooms, anemones): an additive, camera-facing disc centred on the object.
// Stylised like a neon sign's glow: a saturated colour in a few flat, antialiased bands (toon steps) that dim outwards,
// steady instead of pulsing in brightness (a slow, slight change of size), so the bloom never flickers on it.
// Kept below the bloom threshold: the halo *is* the plant's bloom. Size = the object's scale (radius in m).
Shader "GnoMore/GlowHalo"
{
    Properties
    {
        [HDR] _Color ("Colour (additive)", Color) = (0.2, 0.8, 0.95, 1)
        _Bands ("Bands (flat steps of the glow)", Range(1, 6)) = 3
        _Falloff ("Falloff (higher = tighter)", Range(0.5, 6)) = 1.6
        _InnerRadius ("Bright inner disc (0..1 of the radius)", Range(0, 1)) = 0.32
        _InnerBoost ("Inner disc brightness", Range(0, 2)) = 0.45
        _Breath ("Size breath (0 steady)", Range(0, 0.3)) = 0.06
        _Pulse ("Breath speed", Float) = 0.9
        _SoftDistance ("Depth (m) over which things in front fade the halo out", Float) = 0.5
        _TowardCamera ("Pull toward the camera (x radius)", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+10" "IgnoreProjector" = "True" }

        Pass
        {
            Name "Halo"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            // Occlusion comes from the soft depth fade below, not a hard depth test: swaying grass blades in front of a
            // big halo cut it on and off every frame (a fast flicker); now a thin blade only dims it a little, a wall hides it.
            ZTest Always
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Bands;
                half _Falloff;
                half _InnerRadius;
                half _InnerBoost;
                half _Breath;
                float _Pulse;
                float _SoftDistance;
                half _TowardCamera;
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
                float4 screenPos : TEXCOORD1;
                float eyeDepth : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                float radius = length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20));
                // Own phase from the position; the breath changes the size, never the brightness.
                float phase = frac(sin(dot(centre.xz, float2(12.9898, 78.233))) * 43758.5453) * 6.2831;
                radius *= 1.0 - _Breath * (0.5 + 0.5 * sin(_Time.y * _Pulse + phase));
                centre += normalize(GetCameraPositionWS() - centre) * radius * _TowardCamera;

                // Camera-facing quad: the built-in Quad spans -0.5..0.5, so x2 makes the object's scale the radius.
                float2 corner = input.positionOS.xy * 2.0 * radius;
                float3 positionWS = centre + UNITY_MATRIX_V[0].xyz * corner.x + UNITY_MATRIX_V[1].xyz * corner.y;

                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.screenPos = ComputeScreenPos(output.positionCS);
                output.eyeDepth = -TransformWorldToView(positionWS).z;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Flat steps with a one-pixel soft edge between them (fwidth), so the bands stay crisp but never alias.
            half Steps(half value, half bands)
            {
                half scaled = value * bands;
                half width = max(fwidth(scaled), 0.0001h);
                // Just before each step, ramp to the next level over one pixel.
                half blend = smoothstep(1.0h - width, 1.0h, frac(scaled));
                return saturate((floor(scaled) + blend) / bands);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float d = length(input.uv * 2.0 - 1.0);
                half raw = pow(saturate(1.0 - d), _Falloff);
                // Flat bands inside, but the outermost one melts away like a neon sign's glow, never a bubble's rim.
                half glow = lerp(raw, Steps(raw, _Bands), smoothstep(0.6h, 0.3h, d));
                half dWidth = max(fwidth(d), 0.0001);
                half inner = 1.0h - smoothstep(_InnerRadius - dWidth, _InnerRadius + dWidth, d);

                // Things in front fade the halo out gradually over _SoftDistance, instead of a hard cut.
                float2 screenUV = input.screenPos.xy / input.screenPos.w;
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                // 0 behind anything more than _SoftDistance in front of it, 1 where nothing is in front.
                half soft = saturate((sceneDepth - input.eyeDepth) / max(_SoftDistance, 0.001) + 1.0);
                soft *= soft;

                // Saturated neon: the inner disc leans white-hot, the outer bands keep the pure colour.
                half3 neon = _Color.rgb;
                half3 whiteHot = lerp(neon, max(neon.r, max(neon.g, neon.b)).xxx, 0.5h);
                half3 colour = (neon * glow + whiteHot * inner * _InnerBoost * glow) * soft;
                colour *= ComputeFogIntensity(input.fogFactor);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
