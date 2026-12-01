Shader "Kaigezu/Tempered Blade Aura"
{
    Properties
    {
        [HDR] _Aura ("Aura", Color) = (0.25, 1, 0.3, 1)
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Blend One OneMinusSrcAlpha
            Cull Off
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Aura;
            CBUFFER_END

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings Vert(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 Frag(Varyings input) : SV_Target
            {
                float x = input.uv.x * 2.0 - 1.0;
                float y = input.uv.y;
                float t = _Time.y;
                float fade = smoothstep(0.0, 0.12, y) * (1.0 - smoothstep(0.9, 1.0, y));
                float rim = 1.0 - smoothstep(0.62, 1.0, abs(x));
                float flow = sin(y * 20.0 - t * 3.2);
                float fine = sin(y * 38.0 - t * 4.1 + x * 7.0);
                float edge = 0.62 + 0.12 * flow;
                float distanceToRibbon = abs(abs(x) - edge);
                float ribbon = 1.0 - smoothstep(0.025, 0.24, distanceToRibbon);
                float core = 1.0 - smoothstep(0.012, 0.065, distanceToRibbon);
                float mist = (0.5 + 0.5 * sin(y * 13.0 - t * 2.4 + x * 4.0));
                float2 grid = float2((x + 1.0) * 5.0, y * 18.0 - t * 2.0);
                float2 cell = floor(grid);
                float seed = frac(sin(dot(cell, float2(37.31, 83.17))) * 43758.54);
                float2 sparkOffset = frac(grid) - float2(0.18 + seed * 0.64, 0.58);
                float spark = (1.0 - smoothstep(0.04, 0.22, length(sparkOffset))) * step(0.77, seed);
                float envelope = fade * rim * _Aura.a;
                float coloredGlow = envelope * (0.13 * mist + ribbon * (0.32 + 0.13 * fine));
                float highlights = envelope * (core * (0.09 + 0.08 * fine) + spark * 0.56);
                half3 sparkColor = lerp(_Aura.rgb, half3(2.2, 2.1, 1.9), 0.58);
                return half4(_Aura.rgb * coloredGlow + sparkColor * highlights,
                    saturate(coloredGlow * 0.40 + highlights * 0.12));
            }
            ENDHLSL
        }
    }
}
