#ifndef IA_SKY_INCLUDED
#define IA_SKY_INCLUDED

// Los fija WorldEnvironment.
float4 _IASkyZenith;
float4 _IASkyHorizon;

float3 SkyGradient(float3 direction)
{
    float up = saturate(direction.y);
    return lerp(_IASkyHorizon.rgb, _IASkyZenith.rgb, 1.0 - pow(1.0 - up, 2.6));
}

float SkyHash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float SkyNoise(float2 p)
{
    float2 i = floor(p), f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(SkyHash(i), SkyHash(i + float2(1, 0)), f.x),
                lerp(SkyHash(i + float2(0, 1)), SkyHash(i + 1.0), f.x), f.y);
}

float SkyCloudFbm(float2 p, int octaves)
{
    float sum = 0.0, amplitude = 0.5;
    for (int i = 0; i < octaves; i++)
    {
        sum += SkyNoise(p) * amplitude;
        p = mul(float2x2(1.6, 1.2, -1.2, 1.6), p);
        amplitude *= 0.5;
    }
    return sum;
}

// rgb: color, a: cobertura
float4 SkyClouds(float3 direction, float3 sunDirection, float3 sunColor, int octaves)
{
    float up = max(direction.y, 0.02);
    float2 p = direction.xz / (up + 0.12) * 1.1 + _Time.y * 0.004;
    float density = smoothstep(0.47, 0.75, SkyCloudFbm(p, octaves));
    float towardsSun = SkyCloudFbm(p + normalize(sunDirection.xz + 0.001) * 0.18, octaves);
    float lit = saturate(1.15 - towardsSun * 0.9);
    float3 color = lerp(_IASkyHorizon.rgb * 0.78, sunColor * 0.85, lit);
    return float4(color, density * smoothstep(0.02, 0.22, direction.y) * 0.9);
}

#endif
