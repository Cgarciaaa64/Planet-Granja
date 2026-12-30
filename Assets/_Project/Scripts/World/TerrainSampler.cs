using System;
using ImperioAnimal.Core;

namespace ImperioAnimal.World
{
    /// <summary>Peso de cada material del suelo. La suma siempre es 1.</summary>
    public struct GroundWeights
    {
        public float Grass, Meadow, Forest, Rock, Sand;
    }

    /// <summary>
    /// Forma del mundo como función de la posición. No guarda estado ni usa objetos de Unity, así que puede
    /// evaluarse en paralelo y dos teselas contiguas obtienen exactamente la misma altura en su borde.
    /// </summary>
    public sealed class TerrainSampler
    {
        const float LandLevel = 9f;

        readonly int _seed;
        readonly float _water, _maxHeight, _halfWorld;
        readonly float _riverX, _riverHalfWidth;
        readonly float _lakeX, _lakeZ, _lakeRadiusX, _lakeRadiusZ;
        readonly float _meadowX, _meadowZ, _meadowRadius;

        public TerrainSampler(WorldDefinition d)
        {
            _seed = d.seed;
            _water = d.waterLevel;
            _maxHeight = d.maxHeight;
            _halfWorld = d.WorldSize * 0.5f;
            _riverX = d.riverX;
            _riverHalfWidth = d.riverHalfWidth;
            _lakeX = d.lakeCenter.x;
            _lakeZ = d.lakeCenter.y;
            _lakeRadiusX = d.lakeRadius.x;
            _lakeRadiusZ = d.lakeRadius.y;
            _meadowX = d.meadowCenter.x;
            _meadowZ = d.meadowCenter.y;
            _meadowRadius = d.meadowRadius;
        }

        public float RiverCenterX(float z) =>
            _riverX + 55f * MathF.Sin(z * 0.0065f) + 22f * MathF.Sin(z * 0.017f + 1.3f);

        /// <summary>Distancia aproximada a la orilla: negativa dentro del agua.</summary>
        public float ShoreDistance(float x, float z)
        {
            float river = MathF.Abs(x - RiverCenterX(z)) - _riverHalfWidth;
            float ex = (x - _lakeX) / _lakeRadiusX, ez = (z - _lakeZ) / _lakeRadiusZ;
            float lake = (MathF.Sqrt(ex * ex + ez * ez) - 1f) * MathF.Min(_lakeRadiusX, _lakeRadiusZ);

            // Unión suave para que el río desemboque en el lago sin esquinas.
            const float k = 24f;
            float h = Clamp01(0.5f + 0.5f * (lake - river) / k);
            float distance = lake + (river - lake) * h - k * h * (1f - h);
            return distance + Noise.Fbm(x / 38f, z / 38f, 3, _seed + 11) * 9f;
        }

        public float Height(float x, float z)
        {
            float shore = ShoreDistance(x, z);
            if (shore <= 0f)
                return _water - 5.5f * (1f - MathF.Exp(shore / 13f));

            float hills = Noise.Fbm(x / 300f, z / 300f, 3, _seed + 21) * 17f + Noise.Fbm(x / 62f, z / 62f, 3, _seed + 22) * 2.4f;
            hills *= 1f - 0.9f * Meadow(x, z);

            float land = MathF.Max(_water + LandLevel + hills, _water + 2.5f);
            land += Mountains(x, z, shore);

            // Parte lineal: con pendiente nula en la orilla, el borde del agua saldría dentado.
            float bank = 0.4f * Clamp01(shore / 34f) + 0.6f * SmoothStep(0f, 34f, shore);
            return MathF.Min(_water + (land - _water) * bank, _maxHeight);
        }

        public float SlopeDegrees(float x, float z)
        {
            const float step = 1.5f;
            float dx = (Height(x + step, z) - Height(x - step, z)) / (2f * step);
            float dz = (Height(x, z + step) - Height(x, z - step)) / (2f * step);
            return MathF.Atan(MathF.Sqrt(dx * dx + dz * dz)) * (180f / MathF.PI);
        }

        /// <summary>Cuánto bosque corresponde a un punto, en [0, 1].</summary>
        public float ForestDensity(float x, float z, float height, float slope)
        {
            float patches = Noise.Fbm(x / 170f, z / 170f, 4, _seed + 41);
            float edge = SmoothStep(0.5f, 0.75f, EdgeDistance(x, z));
            float density = SmoothStep(0.02f, 0.3f, patches + edge * 0.35f);
            density *= 1f - Meadow(x, z);
            density *= SmoothStep(4f, 16f, ShoreDistance(x, z));
            density *= 1f - SmoothStep(30f, 40f, slope);
            density *= 1f - SmoothStep(130f, 185f, height + patches * 40f);
            return density;
        }

        public GroundWeights Ground(float x, float z, float height, float slope)
        {
            float detail = Noise.Fbm(x / 9f, z / 9f, 3, _seed + 51);
            float broad = Noise.Fbm(x / 85f, z / 85f, 4, _seed + 52);

            float rock = SmoothStep(29f, 41f, slope + detail * 9f);
            rock = MathF.Max(rock, SmoothStep(170f, 225f, height + detail * 30f));
            float sand = 1f - SmoothStep(0.5f, 1.7f, height - _water + detail * 0.8f);
            float forest = SmoothStep(0.15f, 0.7f, ForestDensity(x, z, height, slope) + detail * 0.35f);
            float meadow = SmoothStep(-0.12f, 0.32f, broad + detail * 0.25f);

            var w = new GroundWeights { Sand = sand };
            float left = 1f - sand;
            w.Rock = rock * left;
            left -= w.Rock;
            w.Forest = forest * 0.85f * left;
            left -= w.Forest;
            w.Meadow = meadow * 0.8f * left;
            w.Grass = left - w.Meadow;
            return w;
        }

        /// <summary>1 en el centro de la pradera inicial, 0 fuera.</summary>
        public float Meadow(float x, float z)
        {
            float dx = x - _meadowX, dz = z - _meadowZ;
            return 1f - SmoothStep(_meadowRadius * 0.7f, _meadowRadius * 1.6f, MathF.Sqrt(dx * dx + dz * dz));
        }

        /// <summary>0 en el centro del mundo y 1 en el borde, con esquinas redondeadas.</summary>
        float EdgeDistance(float x, float z)
        {
            float nx = x / _halfWorld, nz = z / _halfWorld;
            nx *= nx;
            nz *= nz;
            return MathF.Sqrt(MathF.Sqrt(nx * nx + nz * nz));
        }

        float Mountains(float x, float z, float shore)
        {
            float edge = SmoothStep(0.55f, 1f, EdgeDistance(x, z) + Noise.Fbm(x / 210f, z / 210f, 2, _seed + 31) * 0.09f);
            if (edge <= 0f)
                return 0f;
            float ridges = Noise.Ridged(x / 340f, z / 340f, 6, _seed + 32);
            float side = 0.75f + 0.4f * Noise.Fbm(x / 620f, z / 620f, 2, _seed + 33);
            float valley = 0.12f + 0.88f * SmoothStep(20f, 190f, shore);
            return edge * valley * (38f + 230f * ridges * side);
        }

        static float Clamp01(float v) => v < 0f ? 0f : v > 1f ? 1f : v;

        static float SmoothStep(float from, float to, float v)
        {
            float t = Clamp01((v - from) / (to - from));
            return t * t * (3f - 2f * t);
        }
    }
}
