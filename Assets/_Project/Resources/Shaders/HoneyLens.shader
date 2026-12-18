// Honey on the lens in the honey cinematic (PrankCinematic.HoneyMask): a UI shader for one full-screen RawImage on the cinematic's
// own Screen Space Overlay canvas. At the splat a sheet of honey grows from _Impact until it covers the whole screen (_Cover 0 to
// 1, a splashy edge), holds, and then runs down off the screen (_Slide 0 to 1) in uneven columns that hang like drips, uncovering
// the shot. Thick, glossy, almost opaque amber, drawn procedurally (no texture). Set by script every frame.
Shader "GnoMore/HoneyLens"
{
    Properties
    {
        [PerRendererData] _MainTex ("Unused", 2D) = "white" {}
        _Color ("Honey colour", Color) = (1, 0.56, 0.08, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.97
        _Cover ("Cover (script)", Range(0, 1.2)) = 0
        _Slide ("Slide (script)", Range(0, 1)) = 0
        _Impact ("Where it lands, screen 0..1 (script)", Vector) = (0.5, 0.56, 0, 0)
        _Aspect ("Screen width / height (script)", Float) = 1.7778
        _Seed ("Seed (script)", Float) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags { "Queue" = "Transparent" "IgnoreProjector" = "True" "RenderType" = "Transparent" "PreviewType" = "Plane" "CanUseSpriteAtlas" = "True" }

        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }

        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "HoneyLens"

            CGPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "UnityCG.cginc"

            fixed4 _Color;
            half _Opacity;
            float _Cover;
            float _Slide;
            float4 _Impact;
            float _Aspect;
            float _Seed;

            struct Attributes
            {
                float4 vertex : POSITION;
                float4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 position : SV_POSITION;
                fixed4 color : COLOR;
                float2 uv : TEXCOORD0;
            };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.position = UnityObjectToClipPos(input.vertex);
                output.color = input.color;
                output.uv = input.uv;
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

            // A soft round glint (an ellipse stretched by `stretch`).
            float Glint(float2 p, float2 at, float2 stretch, float size)
            {
                float2 q = (p - at) * stretch;
                return saturate(1.0 - dot(q, q) / (size * size));
            }

            fixed4 Frag(Varyings input) : SV_Target
            {
                float2 uv = input.uv;
                float2 screen = float2(uv.x * _Aspect, uv.y);

                // 1. The splat: grows from where it lands, with lobes and splashy fingers on its edge, to past every corner.
                float2 fromImpact = (uv - _Impact.xy) * float2(_Aspect, 1.0);
                float angle = atan2(fromImpact.y, fromImpact.x);
                float lobes = ValueNoise(float2(angle * 1.6 + _Seed, _Seed * 0.37));
                float fingers = pow(ValueNoise(float2(angle * 6.0 + _Seed * 1.7, 4.2)), 3.0);
                float reach = _Cover * (1.45 + 0.35 * lobes) + fingers * 0.22 * saturate(_Cover * 1.5);
                float cover = smoothstep(reach, reach - 0.035, length(fromImpact));

                // 2. The run down: the top edge falls (speeding up, set by script) in uneven columns; the slower columns hang
                //    like drips with round ends.
                float column = ValueNoise(float2(uv.x * 7.0 + _Seed, 0.5)) * 0.65 + ValueNoise(float2(uv.x * 23.0 + _Seed * 2.3, 3.1)) * 0.35;
                float lag = column * column;
                float top = 1.06 - _Slide * 1.75 + lag * 0.5 * _Slide;
                float bulb = 0.012 * sin(uv.x * 140.0 + _Seed) * _Slide;
                float sheet = smoothstep(top + bulb + 0.004, top + bulb - 0.02, uv.y);
                float fallen = 1.06 - top; // How far this column of honey has run, to move its look with it.

                float mask = cover * sheet;

                // 3. A thin film left where it has run off, fading as it goes.
                float film = (1.0 - sheet) * saturate(1.0 - (uv.y - top) * 2.5) * 0.22 * (1.0 - _Slide) * cover;

                // Thickness: uneven, moving down with the honey.
                float2 flowing = screen + float2(0.0, fallen);
                float thick = ValueNoise(flowing * 3.2 + _Seed) * 0.6 + ValueNoise(flowing * 9.0 - _Seed) * 0.4;

                // Edges darker and richer (thicker honey rolls there), the middle lighter.
                float edge = saturate(1.0 - abs(mask - 0.55) * 2.2) * step(0.02, mask);
                half3 deep = _Color.rgb * half3(0.62, 0.4, 0.22);
                half3 light = lerp(_Color.rgb, half3(1.0, 0.86, 0.45), 0.35);
                half3 colour = lerp(deep, light, saturate(0.35 + thick * 0.65));
                colour = lerp(colour, deep * 0.8, edge * 0.7);

                // Glossy glints and a couple of bubbles that travel with the honey.
                float shine = Glint(flowing, float2(_Aspect * 0.28, 0.74), float2(1.0, 2.6), 0.16) * 0.55
                            + Glint(flowing, float2(_Aspect * 0.7, 0.36), float2(1.6, 1.0), 0.12) * 0.4
                            + Glint(flowing, float2(_Aspect * 0.46, 0.6), float2(5.0, 5.0), 0.05) * 0.7;
                float2 cell = floor(flowing * 9.0);
                float2 inCell = frac(flowing * 9.0) - 0.5;
                float bubble = step(0.86, Hash(cell + _Seed)) * smoothstep(0.16, 0.1, length(inCell)) * smoothstep(0.04, 0.08, length(inCell));
                colour += half3(1.0, 0.95, 0.8) * (shine + bubble * 0.5);

                half alpha = saturate(_Opacity * mask * (0.92 + 0.08 * thick) + film + shine * 0.15 * mask);
                return fixed4(colour, alpha) * input.color;
            }
            ENDCG
        }
    }
}
