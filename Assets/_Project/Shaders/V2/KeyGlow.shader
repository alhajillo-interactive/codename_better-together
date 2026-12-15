// Glow behind a key badge on the burrow's paintings and signs (Bryan 2026-12-02: "que el icono del botón tenga un shader de glow
// para llamar la atención"). An additive quad lying behind the badge: a rounded-rectangle glow that hugs the key's outline, breathes
// slowly, a thin bright rim right at the edge, a ring that "pings" outwards now and then, and a sheen that sweeps across.
// The quad is _Scale times the badge (both axes), so one material fits every badge: the key's half size is 0.5 / _Scale in UV.
// Above the bloom threshold on purpose: the key is the one thing in the painting the eye must find.
Shader "GnoMore/KeyGlow"
{
    Properties
    {
        [HDR] _Color ("Glow colour (additive)", Color) = (0.5, 1.6, 2.0, 1)
        [HDR] _RimColor ("Rim colour (additive)", Color) = (1.6, 2.4, 2.6, 1)
        _Scale ("Quad size / badge size", Float) = 2.2
        _Corner ("Corner radius (fraction of the badge's half height)", Range(0, 1)) = 0.45
        _Spread ("Glow spread (fraction of the badge's half height)", Range(0.05, 2)) = 0.55
        _RimWidth ("Rim width (fraction of the badge's half height)", Range(0.01, 0.5)) = 0.08
        _Breath ("Breath depth (0 steady)", Range(0, 1)) = 0.35
        _BreathSpeed ("Breath speed (rad/s)", Float) = 3.0
        _PingPeriod ("Seconds between pings", Float) = 2.2
        _PingStrength ("Ping brightness", Range(0, 2)) = 0.9
        _SheenPeriod ("Seconds between sheens", Float) = 3.1
        _SheenStrength ("Sheen brightness", Range(0, 2)) = 0.8
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "RenderType" = "Transparent" "Queue" = "Transparent+20" "IgnoreProjector" = "True" }

        Pass
        {
            Name "KeyGlow"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half4 _RimColor;
                float _Scale;
                half _Corner;
                half _Spread;
                half _RimWidth;
                half _Breath;
                float _BreathSpeed;
                float _PingPeriod;
                half _PingStrength;
                float _SheenPeriod;
                half _SheenStrength;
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
                float2 aspect : TEXCOORD1;   // quad world width and height
                float phase : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vert(Attributes input)
            {
                UNITY_SETUP_INSTANCE_ID(input);
                Varyings output;
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv = input.uv;
                output.aspect = float2(length(float3(UNITY_MATRIX_M._m00, UNITY_MATRIX_M._m10, UNITY_MATRIX_M._m20)),
                                       length(float3(UNITY_MATRIX_M._m01, UNITY_MATRIX_M._m11, UNITY_MATRIX_M._m21)));
                // Own phase from the position, so the keys of different paintings don't breathe in step.
                float3 centre = TransformObjectToWorld(float3(0, 0, 0));
                output.phase = frac(sin(dot(centre.xz, float2(12.9898, 78.233))) * 43758.5453);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // Signed distance to a rounded rectangle of half size b and corner radius r.
            float RoundedBox(float2 p, float2 b, float r)
            {
                float2 q = abs(p) - b + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                // In units of the badge's half height, keeping the quad's real aspect.
                float2 half_ = 0.5 / _Scale * input.aspect;              // badge half size (world)
                float unit = max(half_.y, 1e-5);
                float2 p = (input.uv - 0.5) * input.aspect / unit;
                float2 b = half_ / unit;
                float corner = min(_Corner, min(b.x, b.y));
                float d = RoundedBox(p, b, corner);                        // < 0 inside the key

                float t = _Time.y + input.phase * 10.0;
                half breath = 1.0h - _Breath * (0.5h + 0.5h * sin(t * _BreathSpeed));

                // Outside: a soft glow that hugs the outline. Inside: nothing (the key itself must stay readable).
                half outside = step(0.0, d);
                half glow = exp(-max(d, 0.0) / _Spread) * outside;
                half aa = max(fwidth(d), 1e-4);
                half rim = (1.0h - smoothstep(0.0h, _RimWidth + aa, abs(d))) ;

                // A ring that leaves the outline and fades as it travels out.
                half ping = frac(t / max(_PingPeriod, 0.1));
                half ringAt = ping * _Spread * 3.5h;
                half ring = (1.0h - smoothstep(0.0h, 0.12h + aa, abs(d - ringAt))) * outside * (1.0h - ping) * (1.0h - ping);

                // A diagonal sheen sweeping across the glow and rim.
                half sweep = frac(t / max(_SheenPeriod, 0.1)) * 3.0h - 1.0h;     // -1..2: a pause between sweeps
                half across = (p.x / max(b.x + _Spread * 2.0h, 1e-3)) * 0.5h + 0.5h + p.y * 0.15h;
                half sheen = exp(-pow((across - sweep) / 0.08h, 2.0h)) * saturate(glow * 2.0h + rim);

                half3 colour = _Color.rgb * glow * breath
                             + _RimColor.rgb * rim * (0.7h + 0.3h * breath)
                             + _RimColor.rgb * ring * _PingStrength
                             + _RimColor.rgb * sheen * _SheenStrength;
                // Fade to nothing at the quad's border, whatever the spread.
                float2 edge = abs(input.uv - 0.5) * 2.0;
                colour *= 1.0h - smoothstep(0.8h, 1.0h, max(edge.x, edge.y));
                colour *= ComputeFogIntensity(input.fogFactor);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
