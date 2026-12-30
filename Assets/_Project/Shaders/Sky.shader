Shader "Imperio Animal/Sky"
{
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Sky.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            Varyings Vertex(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(positionOS.xyz);
                output.direction = positionOS.xyz;
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.direction);
                Light sun = GetMainLight();
                float3 color = SkyGradient(direction);
                float facing = saturate(dot(direction, sun.direction));
                float4 clouds = SkyClouds(direction, sun.direction, sun.color, 5);
                color += sun.color * (pow(facing, 900.0) * 6.0 * (1.0 - clouds.a) + pow(facing, 12.0) * 0.12);
                color = lerp(color, clouds.rgb, clouds.a);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
