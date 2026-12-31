// Vista previa de construcción y resalte de lo seleccionado.
Shader "Imperio Animal/Ghost"
{
    Properties
    {
        _Color("Color", Color) = (0.4, 1, 0.4, 0.45)
        _Rim("Refuerzo del contorno", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite On
            ZTest LEqual
            Offset -1, -1

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Rim;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
            };

            Varyings Vertex(float4 positionOS : POSITION, float3 normalOS : NORMAL)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                half rim = pow(1.0 - saturate(abs(dot(normalWS, GetWorldSpaceNormalizeViewDir(input.positionWS)))), 2.0);
                half shade = 0.75 + 0.25 * normalWS.y;
                return half4(_Color.rgb * shade, saturate(_Color.a + rim * _Rim));
            }
            ENDHLSL
        }
    }
}
