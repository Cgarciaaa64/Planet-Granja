// Ríos y lagos: refracción, absorción por profundidad, reflejo del cielo, brillo del sol y espuma en la orilla.
Shader "Imperio Animal/Water"
{
    Properties
    {
        [Normal][NoScaleOffset] _WaveMap("Ondas", 2D) = "bump" {}
        _WaveStrength("Fuerza de las ondas", Range(0, 1)) = 0.35
        _ShallowColor("Color somero", Color) = (0.24, 0.42, 0.36, 1)
        _DeepColor("Color profundo", Color) = (0.03, 0.12, 0.14, 1)
        _Clarity("Transparencia (m)", Range(0.2, 10)) = 2.2
        _FoamWidth("Ancho de la espuma (m)", Range(0, 2)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent-10" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Sky.hlsl"

            TEXTURE2D(_WaveMap);
            SAMPLER(sampler_WaveMap);

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half _WaveStrength;
                half _Clarity;
                half _FoamWidth;
            CBUFFER_END

            float4 _IAWind;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float fog : TEXCOORD1;
            };

            Varyings Vertex(float4 positionOS : POSITION)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fog = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float2 Waves(float2 uv)
            {
                return UnpackNormal(SAMPLE_TEXTURE2D(_WaveMap, sampler_WaveMap, uv)).xy;
            }

            // Metros de agua entre la superficie y el fondo a lo largo de la vista.
            float WaterThickness(float2 screenUV, float surfaceDepth)
            {
                return LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams) - surfaceDepth;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float cameraDistance = distance(input.positionWS, _WorldSpaceCameraPos);
                float2 drift = _IAWind.xy * _Time.y * 0.35;
                float2 p = input.positionWS.xz;

                float2 slope = Waves((p + drift) / 7.0) + Waves((p.yx - drift * 0.7) / 3.1) * 0.6 + Waves((p + drift * 0.4) / 31.0) * 0.8;
                slope *= _WaveStrength * lerp(1.0, 0.25, saturate(cameraDistance / 500.0));
                float3 normalWS = normalize(float3(slope.x, 1.0, slope.y));

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float surfaceDepth = input.positionCS.w;
                float straight = WaterThickness(screenUV, surfaceDepth);

                float2 refractedUV = screenUV + slope * 0.06 * saturate(straight) / (1.0 + cameraDistance * 0.03);
                float thickness = WaterThickness(refractedUV, surfaceDepth);
                if (thickness < 0.0) // Lo refractado está delante del agua: no se puede usar.
                {
                    refractedUV = screenUV;
                    thickness = straight;
                }
                float depth = max(thickness, 0.0) * max(viewWS.y, 0.15);

                Light sun = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                float light = saturate(sun.direction.y) * lerp(0.45, 1.0, sun.shadowAttenuation);

                float3 bottom = SampleSceneColor(refractedUV);
                float3 absorption = exp(-depth / _Clarity * float3(1.7, 1.0, 1.15));
                float3 body = lerp(_DeepColor.rgb, _ShallowColor.rgb, exp(-depth / _Clarity)) * (sun.color * light * 0.55 + unity_AmbientSky.rgb * 0.5);
                float3 color = bottom * absorption + body * (1.0 - absorption);

                float3 reflected = reflect(-viewWS, normalWS);
                reflected.y = abs(reflected.y);
                float3 sky = SkyGradient(reflected);
                float4 clouds = SkyClouds(reflected, sun.direction, sun.color, 3);
                sky = lerp(sky, clouds.rgb, clouds.a);
                float fresnel = 0.02 + 0.98 * pow(1.0 - saturate(dot(viewWS, normalWS)), 5.0);
                color = lerp(color, sky, fresnel * 0.9);

                float3 halfway = normalize(viewWS + sun.direction);
                color += sun.color * sun.shadowAttenuation * pow(saturate(dot(normalWS, halfway)), 420.0) * 1.6;

                float ripple = SkyNoise(p * 2.3 + drift * 2.0) * 0.6 + SkyNoise(p * 6.1 - drift * 3.0) * 0.4;
                float foam = saturate(1.0 - depth / max(_FoamWidth, 0.001));
                foam = smoothstep(0.35, 0.8, foam * (0.45 + ripple));
                color = lerp(color, (sun.color * light + unity_AmbientSky.rgb) * 0.55, foam * 0.55);

                // Transición de un palmo hasta la orilla, sin línea de corte.
                color = lerp(SampleSceneColor(screenUV), color, saturate(depth / 0.12));
                return half4(MixFog(color, input.fog), 1);
            }
            ENDHLSL
        }
    }
}
