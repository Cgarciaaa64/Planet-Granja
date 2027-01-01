// Piel de los animales. Las manchas se calculan sobre el cuerpo en reposo, distintas para cada individuo.
Shader "Imperio Animal/Animal"
{
    Properties
    {
        _CoatLight("Pelo claro", Color) = (0.90, 0.88, 0.83, 1)
        _CoatDark("Pelo oscuro", Color) = (0.055, 0.048, 0.045, 1)
        _Skin("Piel desnuda", Color) = (0.78, 0.52, 0.46, 1)
        _Hoof("Cascos y borla", Color) = (0.10, 0.085, 0.07, 1)
        _Horn("Cuernos", Color) = (0.74, 0.68, 0.55, 1)
        _PatchScale("Tamaño de las manchas", Range(0.5, 6)) = 2.1
        _PatchCover("Cantidad de manchas", Range(0, 1)) = 0.5
        _BodyScale("Tamaño del cuerpo respecto a una vaca", Float) = 1
        _PaleBelow("Altura bajo la que el pelo es claro", Float) = 0.72
        _Fluff("Relieve de la lana", Range(0, 1)) = 0
        _ProductDepth("Grosor de la lana (m)", Float) = 0
        _YoungCoat("Pelaje de las crías (A = intensidad)", Color) = (1, 1, 1, 0)
        [PerRendererData] _Youth("Juventud", Float) = 0
        [PerRendererData] _Seed("Individuo", Float) = 0
        [PerRendererData] _Product("Lana sin esquilar", Float) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "RenderPipeline" = "UniversalPipeline" }

        HLSLINCLUDE
        #pragma target 3.5
        #pragma multi_compile_instancing
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _YoungCoat, _CoatLight, _CoatDark, _Skin, _Hoof, _Horn;
            float _PatchScale, _PatchCover, _BodyScale, _PaleBelow, _Fluff, _ProductDepth;
        CBUFFER_END

        UNITY_INSTANCING_BUFFER_START(Individual)
            UNITY_DEFINE_INSTANCED_PROP(float, _Seed)
            UNITY_DEFINE_INSTANCED_PROP(float, _Product)
            UNITY_DEFINE_INSTANCED_PROP(float, _Youth)
        UNITY_INSTANCING_BUFFER_END(Individual)

        float3 _LightDirection;

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float4 region : TEXCOORD0; // x: piel, y: casco, z: cuerno, w: oclusión
            float3 rest : TEXCOORD1;   // posición en reposo
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };
        // Al esquilar, el vellón se encoge hacia el cuerpo.
        float3 BodyPosition(Attributes input)
        {
            float bare = saturate(1.0 - UNITY_ACCESS_INSTANCED_PROP(Individual, _Product));
            float coat = saturate(1.0 - input.region.x - input.region.y - input.region.z);
            return input.positionOS.xyz - input.normalOS * (bare * coat * _ProductDepth);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                centroid half3 normalWS : TEXCOORD1;
                centroid half4 region : TEXCOORD2;
                float4 restFog : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                output.positionWS = TransformObjectToWorld(BodyPosition(input));
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.region = input.region;
                output.restFog = float4(input.rest, ComputeFogFactor(output.positionCS.z));
                return output;
            }

            float Hash3(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise3(float3 p)
            {
                float3 i = floor(p), f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                float4 low = float4(Hash3(i), Hash3(i + float3(1, 0, 0)), Hash3(i + float3(0, 1, 0)), Hash3(i + float3(1, 1, 0)));
                float4 high = float4(Hash3(i + float3(0, 0, 1)), Hash3(i + float3(1, 0, 1)), Hash3(i + float3(0, 1, 1)), Hash3(i + 1.0));
                float4 z = lerp(low, high, f.z);
                float2 y = lerp(z.xy, z.zw, f.y);
                return lerp(y.x, y.y, f.x);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float seed = UNITY_ACCESS_INSTANCED_PROP(Individual, _Seed);
                float3 rest = input.restFog.xyz / _BodyScale;
                // En los bordes, el suavizado puede leer estos valores fuera del triángulo. Sin limitarlos, el
                // exponente del brillo se hacía negativo y el píxel salía infinito: un destello blanco.
                half4 region = saturate(input.region);

                float3 p = rest * _PatchScale + float3(seed * 1.73, seed * 0.61, seed * 2.39);
                float patches = Noise3(p) * 0.68 + Noise3(p * 2.3 + 7.0) * 0.23 + Noise3(p * 7.0) * 0.09;
                // Patas y vientre casi siempre claros, como en una frisona.
                patches -= 0.35 * saturate((_PaleBelow - rest.y) * 3.0);
                float edge = 0.75 - _PatchCover * 0.5;
                half dark = smoothstep(edge - 0.018, edge + 0.018, patches);

                float hair = Noise3(rest * float3(95.0, 60.0, 28.0));
                half3 albedo = lerp(_CoatLight.rgb * (0.90 + 0.12 * hair), _CoatDark.rgb * (0.75 + 0.6 * hair), dark);
                half young = saturate(UNITY_ACCESS_INSTANCED_PROP(Individual, _Youth) * 1.6) * _YoungCoat.a;
                albedo = lerp(albedo, _YoungCoat.rgb * (0.85 + 0.2 * hair), young);
                albedo = lerp(albedo, _Skin.rgb * (0.92 + 0.1 * hair), region.x);
                albedo = lerp(albedo, _Horn.rgb, region.z);
                albedo = lerp(albedo, _Hoof.rgb, region.y);

                half3 normalWS = normalize(input.normalWS);
                // Rizos: relieve pequeño que solo afecta a la luz.
                half wool = _Fluff * saturate(1.0 - region.x - region.y - region.z);
                if (wool > 0.0)
                {
                    float3 q = rest * 26.0;
                    float curl = Noise3(q) * 0.65 + Noise3(q * 2.1 + 3.0) * 0.35;
                    float3 bend = float3(Noise3(q + 11.0), Noise3(q + 23.0), Noise3(q + 37.0)) * 2.0 - 1.0;
                    normalWS = normalize(normalWS + bend * wool * 0.7);
                    albedo *= lerp(1.0, 0.72 + 0.45 * curl, wool);
                }
                half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half occlusion = region.w;
            #if defined(_SCREEN_SPACE_OCCLUSION)
                occlusion *= SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
            #endif
                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half3 sunlight = light.color * light.shadowAttenuation;
                half diffuse = saturate((dot(normalWS, light.direction) + 0.15) / 1.15);
                half3 sky = lerp(unity_AmbientEquator.rgb, unity_AmbientSky.rgb, saturate(normalWS.y));
                half3 ambient = lerp(sky, unity_AmbientGround.rgb, saturate(-normalWS.y));

                half3 halfway = normalize(viewWS + light.direction);
                half gloss = pow(saturate(dot(normalWS, halfway)), lerp(18.0, 90.0, region.y)) * lerp(0.05, 0.35, region.y);
                half rim = pow(1.0 - saturate(dot(normalWS, viewWS)), 3.0) * 0.10;
                half3 color = albedo * (sunlight * diffuse * lerp(0.6, 1.0, region.w) + ambient * occlusion) + sunlight * diffuse * gloss + sky * rim * occlusion;
                return half4(MixFog(color, input.restFog.w), 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ColorMask 0

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(BodyPosition(input));
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, _LightDirection)));
            }

            half4 Fragment() : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            float4 Vertex(Attributes input) : SV_POSITION
            {
                UNITY_SETUP_INSTANCE_ID(input);
                return TransformObjectToHClip(BodyPosition(input));
            }

            half4 Fragment(float4 positionCS : SV_POSITION) : SV_Target { return positionCS.z; }
            ENDHLSL
        }
    }
}
