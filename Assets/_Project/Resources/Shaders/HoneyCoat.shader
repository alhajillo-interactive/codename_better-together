// The coat of honey on the camper's face in the honey cinematic (PrankCinematic.HoneyCoat): an extra draw of his own meshes,
// pushed out along the normals, kept to his face (from the brow to the beard, the cap, the ears and the back of his head clean)
// and drawn as thick, wet, glossy honey. The look is Bryan's reference (2026-12-18, Docs/cinematica-miel.md): almost opaque amber,
// a crisp wavy edge with a darker bead of honey, small sharp white glints, darker where it is thicker.
//
// The face frame (_Mask*) comes from the script, measured on his glasses at the start of the show: _MaskOrigin is between his eyes,
// _MaskRight/_MaskUp/_MaskForward his head's axes, _MaskSize = (half width, up to the brow, down to the chin, back from the glasses).
// _Coverage grows it from the splat (0 = nothing, 1 = the whole face).
//
// Two passes: a depth-only pass first (no LightMode tag, so URP draws it as SRPDefaultUnlit, before UniversalForward), so where his
// mesh overlaps itself (moustache over lip, sides of the nose) only the front layer of honey is blended, never two. His materials
// are never touched (drawn with Graphics.RenderMesh). Glints are lit from fixed directions relative to the camera, not from the
// sun, so they read the same in every shot and under the forest's purple light.
Shader "GnoMore/HoneyCoat"
{
    Properties
    {
        _ColorThin ("Thin honey colour", Color) = (1, 0.72, 0.15, 1)
        _ColorThick ("Thick honey colour", Color) = (0.85, 0.38, 0.03, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.9
        _Fade ("Fade (script)", Range(0, 1)) = 1
        _MaskOrigin ("Between his eyes (world, script)", Vector) = (0, 0, 0, 0)
        _MaskRight ("His right (world, script)", Vector) = (1, 0, 0, 0)
        _MaskUp ("His up (world, script)", Vector) = (0, 1, 0, 0)
        _MaskForward ("Where his face looks (world, script)", Vector) = (0, 0, 1, 0)
        _MaskSize ("Half width, brow, chin, back (m, script)", Vector) = (0.09, 0.06, 0.17, 0.06)
        _Coverage ("Coverage (script)", Range(0, 1.2)) = 1
        _Drip ("Drips at the bottom edge", Range(0, 1.5)) = 0.7
        _EdgeNoise ("Wavy edge", Range(0, 0.4)) = 0.14
        _Gloss ("Gloss", Range(0, 1)) = 0.85
        _Inflate ("Thickness, pushed out along the normals (m)", Range(0, 0.03)) = 0.012
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+2" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _ColorThin;
            half4 _ColorThick;
            half _Opacity;
            half _Fade;
            float4 _MaskOrigin;
            float4 _MaskRight;
            float4 _MaskUp;
            float4 _MaskForward;
            float4 _MaskSize;
            half _Coverage;
            half _Drip;
            half _EdgeNoise;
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
            float3 basePositionWS : TEXCOORD2;
            UNITY_VERTEX_OUTPUT_STEREO
        };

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

        // Where a point sits on his face: x to his right, y up, z forward, from between his eyes (m).
        float3 FaceLocal(float3 positionWS)
        {
            float3 d = positionWS - _MaskOrigin.xyz;
            return float3(dot(d, _MaskRight.xyz), dot(d, _MaskUp.xyz), dot(d, _MaskForward.xyz));
        }

        // 1 on the honey, 0 off it, with a wavy edge; `lip` is the band just inside the edge where the honey rolls into a bead.
        float FaceMask(float3 local, out float lip)
        {
            float halfWidth = max(_MaskSize.x, 0.01);
            float brow = max(_MaskSize.y, 0.01);
            float chin = max(_MaskSize.z, 0.01);
            float back = _MaskSize.w;

            // The bottom edge reaches further down in uneven columns (drips off the beard).
            float column = ValueNoise(float2(local.x * 38.0 + 3.1, 1.7));
            float chinReach = chin * (1.0 + _Drip * column * column * 1.4 * saturate(_Coverage));

            float xt = abs(local.x) / halfWidth;
            float yt = local.y > 0.0 ? local.y / brow : -local.y / chinReach;
            float xt2 = xt * xt;
            float yt2 = yt * yt;
            float dist = sqrt(sqrt(xt2 * xt2 + yt2 * yt2)); // A rounded box: flat across the brow, round at the corners.

            float wobble = (ValueNoise(local.xy * 45.0 + local.z * 20.0) - 0.5) * _EdgeNoise;
            float edge = _Coverage + wobble;
            float inside = smoothstep(edge, edge - 0.05, dist);
            float front = smoothstep(-back - 0.015, -back + 0.015, local.z); // Nothing on the ears or the back of his head.
            lip = smoothstep(edge - 0.22, edge - 0.07, dist) * inside;
            return inside * front;
        }

        // Thicker in pools: noise, more towards the chin, and in the bead at the edge.
        float Thickness(float3 local, float lip)
        {
            float noise = ValueNoise(local.xy * 18.0 + 7.3) * 0.6 + ValueNoise(local.xy * 45.0 - 2.1) * 0.4;
            float low = saturate(-local.y / max(_MaskSize.z, 0.01));
            return saturate(noise * 0.7 + low * 0.35 + lip * 0.55);
        }

        Varyings Vert(Attributes input)
        {
            UNITY_SETUP_INSTANCE_ID(input);
            Varyings output;
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
            float3 baseWS = TransformObjectToWorld(input.positionOS.xyz);
            float lip;
            float3 local = FaceLocal(baseWS);
            FaceMask(local, lip);
            float thick = Thickness(local, lip);
            // Thicker where it pools and in the bead along the edge, so the edge stands off his face like real honey.
            float3 world = baseWS + normalWS * (_Inflate * (0.6 + 0.5 * thick + 0.7 * lip));
            output.positionCS = TransformWorldToHClip(world);
            output.positionWS = world;
            output.basePositionWS = baseWS;
            output.normalWS = normalWS;
            return output;
        }
        ENDHLSL

        // Depth first, so only the front layer of honey is blended where his mesh overlaps itself.
        Pass
        {
            Name "HoneyCoatDepth"
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment FragDepth
            #pragma multi_compile_instancing

            half4 FragDepth(Varyings input) : SV_Target
            {
                float lip;
                float mask = FaceMask(FaceLocal(input.basePositionWS), lip);
                clip(mask * _Fade - 0.05);
                return 0;
            }
            ENDHLSL
        }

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

            half4 Frag(Varyings input) : SV_Target
            {
                float lip;
                float3 local = FaceLocal(input.basePositionWS);
                float mask = FaceMask(local, lip);
                clip(mask - 0.01);
                float thick = Thickness(local, lip);

                // A wet, slightly lumpy surface: the normal wobbles a little across his face.
                float2 ripple = local.xy * 60.0;
                float3 normal = normalize(input.normalWS
                    + _MaskRight.xyz * (ValueNoise(ripple) - 0.5) * 0.35
                    + _MaskUp.xyz * (ValueNoise(ripple + float2(5.2, 1.3)) - 0.5) * 0.35);
                float3 view = normalize(_WorldSpaceCameraPos - input.positionWS);

                // Glints from fixed directions relative to the camera (a key from upper left, a small one from lower right).
                float3 cameraRight = UNITY_MATRIX_V[0].xyz;
                float3 cameraUp = UNITY_MATRIX_V[1].xyz;
                float3 cameraBack = UNITY_MATRIX_V[2].xyz;
                float3 key = normalize(-cameraRight * 0.45 + cameraUp * 0.65 + cameraBack * 0.6);
                float3 fill = normalize(cameraRight * 0.6 - cameraUp * 0.2 + cameraBack * 0.75);
                half keyDot = saturate(dot(normal, normalize(key + view)));
                half sharp = pow(keyDot, lerp(40.0, 220.0, _Gloss)) * 1.8h;
                half broad = pow(keyDot, 18.0) * 0.18h;
                half small = pow(saturate(dot(normal, normalize(fill + view))), 120.0) * 0.7h;
                half shine = (sharp + broad + small) * _Gloss;

                // Honey colour: lit by the sky (ambient) and the sun, with a glow of its own so it stays orange under purple light.
                Light light = GetMainLight();
                half wrap = saturate(dot(normal, light.direction) * 0.5h + 0.5h);
                half3 ambient = SampleSH(normal);
                half3 honey = lerp(_ColorThin.rgb, _ColorThick.rgb, thick);
                half3 colour = honey * (ambient * 0.9h + light.color * wrap * 0.6h + 0.25h);
                half rim = pow(1.0h - saturate(dot(normal, view)), 3.0h);
                colour += _ColorThin.rgb * rim * 0.35h;
                colour = lerp(colour, colour * 0.55h, lip * 0.6h); // The darker bead at the edge, before the glint.
                colour += shine * half3(1.0h, 0.97h, 0.9h);

                half opacity = lerp(_Opacity * 0.92h, min(1.0h, _Opacity * 1.08h), thick);
                half alpha = saturate(opacity * mask + shine * 0.3h * mask) * _Fade;
                return half4(colour, alpha);
            }
            ENDHLSL
        }
    }
}
