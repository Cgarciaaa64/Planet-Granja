#ifndef IA_FOLIAGE_INCLUDED
#define IA_FOLIAGE_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"

TEXTURE2D(_BaseMap);
SAMPLER(sampler_BaseMap);

CBUFFER_START(UnityPerMaterial)
    float4 _BaseMap_ST;
    half4 _BaseColor;
    half4 _VariationColor;
    half _Cutoff;
    half _Translucency;
    half _WindBend;
    float _FadeStart;
    float _FadeEnd;
CBUFFER_END

// xy: dirección, z: fuerza, w: velocidad. Lo fija WorldEnvironment.
float4 _IAWind;
float3 _LightDirection;

struct Attributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float2 uv : TEXCOORD0;
    half4 color : COLOR; // r: cuánto mueve el viento, g: desfase, b: oclusión
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct Varyings
{
    float4 positionCS : SV_POSITION;
    float3 positionWS : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    float4 uvFogAO : TEXCOORD2; // xy: uv, z: niebla, w: oclusión
    half variation : TEXCOORD3;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

float3 FoliagePositionWS(Attributes input, out half variation)
{
    float4x4 m = GetObjectToWorldMatrix();
    float3 origin = float3(m._m03, m._m13, m._m23);
    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);

    float time = _Time.y * _IAWind.w;
    float phase = dot(origin.xz, float2(0.083, 0.061)) + input.color.g * 6.283;
    float gust = 0.65 + 0.35 * sin(time * 0.43 + dot(origin.xz, _IAWind.xy) * 0.035);
    float sway = (sin(time + phase) * 0.6 + sin(time * 2.7 + phase * 1.9) * 0.25 + 0.35) * gust;
    float amount = sway * input.color.r * _WindBend * _IAWind.z;
    positionWS.xz += _IAWind.xy * amount;
    positionWS.y -= abs(amount) * 0.25;

    // La hierba se hunde a lo lejos en lugar de desaparecer de golpe.
    if (_FadeEnd > 0)
    {
        float fade = 1.0 - smoothstep(_FadeStart, _FadeEnd, distance(origin, _WorldSpaceCameraPos));
        positionWS = lerp(origin, positionWS, fade);
    }

    variation = frac(sin(dot(floor(origin.xz * 4.0), float2(12.9898, 78.233))) * 43758.5453);
    return positionWS;
}

half FoliageAlpha(float2 uv)
{
    return SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).a;
}

half3 FoliageAmbient(half3 normalWS)
{
    half3 sideAndTop = lerp(unity_AmbientEquator.rgb, unity_AmbientSky.rgb, saturate(normalWS.y));
    return lerp(sideAndTop, unity_AmbientGround.rgb, saturate(-normalWS.y));
}

Varyings FoliageVertex(Attributes input)
{
    Varyings output = (Varyings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    output.positionWS = FoliagePositionWS(input, output.variation);
    output.positionCS = TransformWorldToHClip(output.positionWS);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.uvFogAO = float4(TRANSFORM_TEX(input.uv, _BaseMap), ComputeFogFactor(output.positionCS.z), input.color.b);
    return output;
}

half4 FoliageFragment(Varyings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    half4 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uvFogAO.xy);

    // Borde de un píxel de ancho, que el MSAA convierte en suavizado.
    half alpha = saturate((base.a - _Cutoff) / max(fwidth(base.a), 0.0001) + 0.5);
    clip(alpha - 0.05);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(input.positionCS);
#endif

    half3 albedo = base.rgb * lerp(_BaseColor.rgb, _VariationColor.rgb, saturate(input.variation));
    half3 normalWS = normalize(input.normalWS);
    half3 viewWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    // El suavizado de bordes puede leer este valor fuera del triángulo; en briznas vistas de canto se disparaba.
    half vertexAO = saturate(input.uvFogAO.w);

    half screenAO = 1;
#if defined(_SCREEN_SPACE_OCCLUSION)
    screenAO = SampleAmbientOcclusion(GetNormalizedScreenSpaceUV(input.positionCS));
#endif

    Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
    half ndl = dot(normalWS, light.direction);
    half wrapped = saturate((ndl + _Translucency * 0.5) / (1.0 + _Translucency * 0.5));
    half through = saturate(dot(viewWS, -light.direction));
    through = through * through * through * _Translucency;
    half3 direct = light.color * light.shadowAttenuation * (wrapped + through) * lerp(0.55, 1.0, vertexAO);

    half3 color = albedo * (direct + FoliageAmbient(normalWS) * vertexAO * screenAO);
    color = MixFog(color, input.uvFogAO.z);
    return half4(color, alpha);
}

struct DepthVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    half3 normalWS : TEXCOORD1;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

DepthVaryings FoliageDepthVertex(Attributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    half variation;
    output.positionCS = TransformWorldToHClip(FoliagePositionWS(input, variation));
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}

DepthVaryings FoliageShadowVertex(Attributes input)
{
    DepthVaryings output = (DepthVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    half variation;
    float3 positionWS = FoliagePositionWS(input, variation);
    output.normalWS = TransformObjectToWorldNormal(input.normalOS);
    output.positionCS = ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(positionWS, output.normalWS, _LightDirection)));
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    return output;
}

void ClipDepth(DepthVaryings input)
{
    clip(FoliageAlpha(input.uv) - _Cutoff);
#if defined(LOD_FADE_CROSSFADE)
    LODFadeCrossFade(input.positionCS);
#endif
}

half4 FoliageDepthFragment(DepthVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    ClipDepth(input);
    return input.positionCS.z;
}

half4 FoliageNormalsFragment(DepthVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    ClipDepth(input);
    return half4(NormalizeNormalPerPixel(input.normalWS), 0);
}

#endif
