Shader "KaigezuMMO/Target Outline"
{
    Properties
    {
        _OutlineColor ("Outline Color", Color) = (1, 0.86, 0.25, 1)
        _Width ("Width in meters", Float) = 0.014
    }
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry+1" "RenderType" = "Opaque" }
        Pass
        {
            Tags { "LightMode" = "SRPDefaultUnlit" }
            Cull Front
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _Width;
            CBUFFER_END

            float4 Vert(float3 position : POSITION, float3 normal : NORMAL) : SV_POSITION
            {
                float3 worldPosition = TransformObjectToWorld(position);
                return TransformWorldToHClip(worldPosition + TransformObjectToWorldNormal(normal) * _Width);
            }

            half4 Frag() : SV_Target { return _OutlineColor; }
            ENDHLSL
        }
    }
}
