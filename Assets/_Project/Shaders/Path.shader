// Caminos: textura en coordenadas de mundo y borde irregular que se funde con la hierba.
Shader "Imperio Animal/Path"
{
    Properties
    {
        [MainTexture] _BaseMap("Textura", 2D) = "white" {}
        _TileSize("Tamaño de la textura (m)", Float) = 4
        _EdgeSoftness("Difuminado del borde (m)", Range(0.05, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "AlphaTest+40" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -3, -3

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Sky.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float _TileSize;
                float _EdgeSoftness;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 local : TEXCOORD0; // x: a lo ancho, y: a lo largo
                float2 size : TEXCOORD1;  // x: media anchura, y: longitud
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                float4 shape : TEXCOORD2;
                float fog : TEXCOORD3;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.shape = float4(input.local, input.size);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 world = input.positionWS.xz;
                float beyond = input.shape.y - clamp(input.shape.y, 0.0, input.shape.w);
                float distanceToAxis = length(float2(input.shape.x, beyond));
                float ragged = (SkyNoise(world * 2.3) * 0.6 + SkyNoise(world * 7.0) * 0.4) * _EdgeSoftness;
                half alpha = 1.0 - smoothstep(-_EdgeSoftness, 0.0, distanceToAxis - input.shape.z + ragged);
                clip(alpha - 0.01);

                half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, world / _TileSize).rgb;
                albedo *= 0.88 + 0.24 * SkyNoise(world * 0.45);
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 lighting = light.color * light.shadowAttenuation * saturate(dot(normalize(input.normalWS), light.direction));
                half occlusion = 1;
            #if defined(_SCREEN_SPACE_OCCLUSION)
                occlusion = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
            #endif
                half3 color = albedo * (lighting + unity_AmbientSky.rgb * occlusion);
                return half4(MixFog(color, input.fog), alpha);
            }
            ENDHLSL
        }
    }
}
