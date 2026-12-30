using System;

namespace ImperioAnimal.Core
{
    /// <summary>
    /// Ruido determinista en C# puro: la misma semilla da siempre el mismo mundo.
    /// Con <c>period</c> mayor que cero el resultado se repite, para texturas en mosaico.
    /// </summary>
    public static class Noise
    {
        public static uint Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)seed * 374761393u + (uint)x * 668265263u + (uint)y * 2246822519u;
                h = (h ^ (h >> 15)) * 2246822519u;
                h = (h ^ (h >> 13)) * 3266489917u;
                return h ^ (h >> 16);
            }
        }

        /// <summary>Valor en [0, 1).</summary>
        public static float Hash01(int x, int y, int seed) => (Hash(x, y, seed) >> 8) * (1f / 16777216f);

        /// <summary>Ruido de gradiente, aproximadamente en [-1, 1].</summary>
        public static float Gradient(float x, float y, int seed, int period = 0)
        {
            int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
            float fx = x - x0, fy = y - y0;
            float u = fx * fx * fx * (fx * (fx * 6f - 15f) + 10f);
            float v = fy * fy * fy * (fy * (fy * 6f - 15f) + 10f);

            float a = Corner(x0, y0, fx, fy, seed, period);
            float b = Corner(x0 + 1, y0, fx - 1f, fy, seed, period);
            float c = Corner(x0, y0 + 1, fx, fy - 1f, seed, period);
            float d = Corner(x0 + 1, y0 + 1, fx - 1f, fy - 1f, seed, period);
            float top = a + (b - a) * u, bottom = c + (d - c) * u;
            return (top + (bottom - top) * v) * 1.5f;
        }

        public static float Fbm(float x, float y, int octaves, int seed, int period = 0)
        {
            float sum = 0f, amplitude = 1f, total = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += Gradient(x, y, seed + i * 1013, period) * amplitude;
                total += amplitude;
                amplitude *= 0.5f;
                x *= 2f;
                y *= 2f;
                period *= 2;
            }
            return sum / total;
        }

        /// <summary>Ruido con crestas en [0, 1], para montañas.</summary>
        public static float Ridged(float x, float y, int octaves, int seed)
        {
            float sum = 0f, amplitude = 1f, total = 0f, previous = 1f;
            for (int i = 0; i < octaves; i++)
            {
                float ridge = 1f - MathF.Min(1f, MathF.Abs(Gradient(x, y, seed + i * 1013)));
                ridge *= ridge;
                sum += ridge * amplitude * previous;
                total += amplitude;
                previous = ridge;
                amplitude *= 0.5f;
                x *= 2f;
                y *= 2f;
            }
            return sum / total;
        }

        static float Corner(int ix, int iy, float dx, float dy, int seed, int period)
        {
            if (period > 0)
            {
                ix = ((ix % period) + period) % period;
                iy = ((iy % period) + period) % period;
            }
            const float d = 0.70710678f;
            return (Hash(ix, iy, seed) & 7u) switch
            {
                0 => dx,
                1 => -dx,
                2 => dy,
                3 => -dy,
                4 => (dx + dy) * d,
                5 => (dx - dy) * d,
                6 => (-dx + dy) * d,
                _ => (-dx - dy) * d,
            };
        }
    }
}
