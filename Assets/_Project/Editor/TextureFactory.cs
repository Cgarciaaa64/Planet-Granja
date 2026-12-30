using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Editor
{
    /// <summary>Texturas provisionales creadas por código. Se sustituirán por texturas definitivas en la Fase 10.</summary>
    static class TextureFactory
    {
        const int GroundSize = 1024;

        public static void CreateAll()
        {
            Blades("Grass", 101, new Color(0.20f, 0.28f, 0.09f), new Color(0.31f, 0.42f, 0.14f), new Color(0.43f, 0.52f, 0.21f), 52000);
            Blades("Meadow", 102, new Color(0.27f, 0.32f, 0.12f), new Color(0.41f, 0.46f, 0.19f), new Color(0.55f, 0.56f, 0.29f), 46000);
            ForestFloor();
            Rock();
            Sand();
            Waves();
            Bark("BarkOak", 201, new Color(0.20f, 0.15f, 0.11f), new Color(0.40f, 0.33f, 0.26f), false);
            Bark("BarkBirch", 202, new Color(0.62f, 0.60f, 0.55f), new Color(0.84f, 0.82f, 0.77f), true);
            Leaves("LeavesOak", 301, new Color(0.17f, 0.29f, 0.07f), new Color(0.34f, 0.45f, 0.16f), 520, 16f, 0.55f);
            Leaves("LeavesBirch", 302, new Color(0.24f, 0.35f, 0.11f), new Color(0.44f, 0.53f, 0.21f), 480, 13f, 0.65f);
            PineBranch();
            GrassTuft("GrassTuft", 401, new Color(0.24f, 0.33f, 0.11f), new Color(0.43f, 0.52f, 0.21f), 0f);
            GrassTuft("MeadowTuft", 402, new Color(0.33f, 0.38f, 0.15f), new Color(0.56f, 0.57f, 0.31f), 0f);
            GrassTuft("Flowers", 403, new Color(0.24f, 0.36f, 0.11f), new Color(0.40f, 0.52f, 0.19f), 1f);
        }

        public static string PathOf(string name) => $"{Paths.Textures}/{name}.png";
        public static string NormalPathOf(string name) => $"{Paths.Textures}/{name}_N.png";

        static void Blades(string name, int seed, Color dark, Color mid, Color light, int count)
        {
            var canvas = new TextureCanvas(GroundSize, true);
            canvas.Fill((x, y) =>
            {
                float n = Tiled(x, y, 20, 3, seed) * 0.5f;
                return (Opaque(Color.Lerp(dark * 0.75f, dark, 0.5f + n)), 0.1f);
            });
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float layer = (float)i / count;
                float x = Next(random, 0, GroundSize), y = Next(random, 0, GroundSize);
                float patch = Tiled(x, y, 14, 3, seed + 7);
                float tone = Mathf.Clamp01(layer * 0.8f + patch * 0.16f + Next(random, -0.22f, 0.22f));
                Color color = tone < 0.5f ? Color.Lerp(dark, mid, tone * 2f) : Color.Lerp(mid, light, tone * 2f - 1f);
                float angle = Next(random, 0f, 6.28f);
                canvas.Stamp(x, y, Next(random, 9f, 24f), Next(random, 1.1f, 2.3f), angle, color, 0.2f + layer * 0.8f, 1f);
            }
            canvas.SaveColor(PathOf(name), false);
            canvas.SaveNormal(NormalPathOf(name), 2.2f);
        }

        static void ForestFloor()
        {
            const int seed = 110;
            var canvas = new TextureCanvas(GroundSize, true);
            canvas.Fill((x, y) =>
            {
                float n = 0.5f + Tiled(x, y, 6, 5, seed);
                return (Opaque(Color.Lerp(new Color(0.13f, 0.095f, 0.06f), new Color(0.24f, 0.19f, 0.12f), n)), n * 0.4f);
            });
            Color[] litter = { new Color(0.34f, 0.24f, 0.13f), new Color(0.27f, 0.19f, 0.11f), new Color(0.42f, 0.32f, 0.18f), new Color(0.21f, 0.27f, 0.10f), new Color(0.27f, 0.34f, 0.13f) };
            var random = new System.Random(seed);
            for (int i = 0; i < 9000; i++)
            {
                float x = Next(random, 0, GroundSize), y = Next(random, 0, GroundSize);
                bool mossy = Tiled(x, y, 4, 3, seed + 3) > 0.08f;
                Color color = litter[mossy ? random.Next(2, 5) : random.Next(0, 3)] * Next(random, 0.75f, 1.15f);
                if (i % 5 == 0)
                    canvas.Stamp(x, y, Next(random, 12f, 30f), Next(random, 0.8f, 1.6f), Next(random, 0f, 6.28f), color * 0.8f, 0.8f, 0f);
                else
                    canvas.Stamp(x, y, Next(random, 6f, 13f), Next(random, 3f, 5.5f), Next(random, 0f, 6.28f), color, Next(random, 0.4f, 1f), 0f, 0.12f);
            }
            canvas.SaveColor(PathOf("Forest"), false);
            canvas.SaveNormal(NormalPathOf("Forest"), 2f);
        }

        static void Rock()
        {
            const int seed = 120;
            var canvas = new TextureCanvas(GroundSize, true);
            canvas.Fill((x, y) =>
            {
                float warp = Tiled(x, y, 4, 3, seed) * 90f;
                float strata = Tiled(x + warp, y * 2f + warp, 6, 5, seed + 1);
                float cracks = Mathf.Abs(Tiled(x + warp * 0.6f, y - warp, 7, 3, seed + 2));
                float crack = 1f - Step(0f, 0.045f, cracks);
                float grain = Tiled(x, y, 96, 2, seed + 3);
                float tone = Mathf.Clamp01(0.5f + strata * 0.9f + grain * 0.22f - crack * 0.4f);
                Color color = Color.Lerp(new Color(0.22f, 0.21f, 0.19f), new Color(0.53f, 0.51f, 0.47f), tone);
                float lichen = Step(0.12f, 0.35f, Tiled(x, y, 7, 4, seed + 4));
                color = Color.Lerp(color, new Color(0.36f, 0.37f, 0.24f), lichen * 0.4f);
                return (Opaque(color), 0.5f + strata * 0.7f + grain * 0.12f - crack * 0.35f);
            });
            canvas.SaveColor(PathOf("Rock"), false);
            canvas.SaveNormal(NormalPathOf("Rock"), 7f);
        }

        static void Sand()
        {
            const int seed = 130;
            var canvas = new TextureCanvas(GroundSize, true);
            canvas.Fill((x, y) =>
            {
                float n = Tiled(x, y, 6, 4, seed), grain = Tiled(x, y, 160, 2, seed + 1);
                Color color = Color.Lerp(new Color(0.35f, 0.29f, 0.20f), new Color(0.56f, 0.49f, 0.36f), 0.5f + n * 0.8f + grain * 0.35f);
                return (Opaque(color), 0.2f + n * 0.3f + grain * 0.05f);
            });
            var random = new System.Random(seed);
            for (int i = 0; i < 2600; i++)
            {
                float radius = Mathf.Lerp(2f, 13f, Mathf.Pow((float)random.NextDouble(), 4f));
                float grey = Next(random, 0.27f, 0.58f);
                canvas.Stamp(Next(random, 0, GroundSize), Next(random, 0, GroundSize), radius * Next(random, 1f, 1.5f), radius, Next(random, 0f, 6.28f),
                    new Color(grey, grey * 0.95f, grey * 0.87f), 0.6f + radius * 0.03f, 0f);
            }
            canvas.SaveColor(PathOf("Sand"), false);
            canvas.SaveNormal(NormalPathOf("Sand"), 3f);
        }

        static void Waves()
        {
            var canvas = new TextureCanvas(512, true);
            canvas.Fill((x, y) => (Color.white, Noise.Fbm(x / 512f * 8f, y / 512f * 8f, 4, 140, 8)));
            canvas.SaveNormal(NormalPathOf("Waves"), 9f);
        }

        static void Bark(string name, int seed, Color dark, Color light, bool birch)
        {
            const int size = 512;
            var canvas = new TextureCanvas(size, true);
            canvas.Fill((x, y) =>
            {
                float u = x / (float)size, v = y / (float)size;
                float ridges = birch
                    ? Noise.Fbm(u * 6f, v * 6f, 4, seed, 6)
                    : 0.45f - Mathf.Abs(Noise.Fbm(u * 8f + Noise.Fbm(u * 4f, v * 4f, 2, seed + 1, 4) * 0.7f, v * 8f, 3, seed, 8)) * 1.7f;
                return (Opaque(Color.Lerp(dark, light, 0.5f + ridges)), 0.5f + ridges * 0.8f);
            });
            if (birch)
            {
                var random = new System.Random(seed);
                for (int i = 0; i < 70; i++)
                    canvas.Stamp(Next(random, 0, size), Next(random, 0, size), Next(random, 12f, 60f), Next(random, 1.5f, 5f), Next(random, -0.06f, 0.06f), new Color(0.13f, 0.12f, 0.11f), 0.2f, 0f);
            }
            canvas.SaveColor(PathOf(name), false);
        }

        static void Leaves(string name, int seed, Color dark, Color light, int count, float length, float aspect)
        {
            const int size = 512;
            var canvas = new TextureCanvas(size, false);
            var random = new System.Random(seed);
            for (int i = 0; i < 9; i++)
            {
                float angle = i * 0.7f + Next(random, -0.2f, 0.2f);
                canvas.Stamp(size * 0.5f + Mathf.Cos(angle) * 95f, size * 0.5f + Mathf.Sin(angle) * 95f, 105f, 2.6f, angle, new Color(0.22f, 0.17f, 0.10f), 0.2f, 0.6f);
            }
            for (int i = 0; i < count; i++)
            {
                float layer = (float)i / count;
                float angle = Next(random, 0f, 6.28f), radius = Mathf.Sqrt((float)random.NextDouble()) * (size * 0.5f - length - 4f);
                Color color = Color.Lerp(dark, light, Mathf.Clamp01(layer * 0.8f + Next(random, -0.2f, 0.3f)));
                float half = length * Next(random, 0.75f, 1.1f);
                canvas.Stamp(size * 0.5f + Mathf.Cos(angle) * radius, size * 0.5f + Mathf.Sin(angle) * radius, half, half * aspect, Next(random, 0f, 6.28f), color, layer, 0.25f, 0.18f);
            }
            canvas.BleedColor();
            canvas.SaveColor(PathOf(name), true);
        }

        /// <summary>Rama de conífera: el tallo crece desde abajo (v = 0) hacia la punta.</summary>
        static void PineBranch()
        {
            const int size = 512;
            var canvas = new TextureCanvas(size, false);
            var random = new System.Random(310);
            var dark = new Color(0.075f, 0.16f, 0.075f);
            var light = new Color(0.23f, 0.35f, 0.15f);

            void Twig(float x, float y, float angle, float length)
            {
                canvas.Stamp(x + Mathf.Cos(angle) * length * 0.5f, y + Mathf.Sin(angle) * length * 0.5f, length * 0.5f, 3f, angle, new Color(0.20f, 0.14f, 0.09f), 0.3f, 0.6f);
                for (float d = 2f; d < length; d += 2.4f)
                {
                    float px = x + Mathf.Cos(angle) * d, py = y + Mathf.Sin(angle) * d;
                    float needle = Mathf.Lerp(21f, 12f, d / length) * Next(random, 0.8f, 1.15f);
                    foreach (int side in new[] { -1, 1 })
                    {
                        float a = angle + side * Next(random, 0.65f, 1.05f);
                        canvas.Stamp(px + Mathf.Cos(a) * needle * 0.5f, py + Mathf.Sin(a) * needle * 0.5f, needle * 0.62f, 2.2f, a, Color.Lerp(dark, light, Next(random, 0f, 1f) * (0.45f + 0.55f * d / length)), 0.6f, 0.7f);
                    }
                }
            }

            for (float t = 0.05f; t < 0.93f; t += 0.062f)
            {
                float length = Mathf.Lerp(205f, 40f, t) * Mathf.Min(1f, 0.55f + t * 3f);
                Twig(size * 0.5f, t * size, Mathf.PI * 0.5f - 0.95f, length);
                Twig(size * 0.5f, t * size, Mathf.PI * 0.5f + 0.95f, length);
            }
            Twig(size * 0.5f, 2f, Mathf.PI * 0.5f, size * 0.96f);
            canvas.BleedColor();
            canvas.SaveColor(PathOf("PineBranch"), true);
        }

        static void GrassTuft(string name, int seed, Color dark, Color light, float flowers)
        {
            const int size = 256;
            var canvas = new TextureCanvas(size, false);
            var random = new System.Random(seed);
            for (int i = 0; i < 46; i++)
            {
                float layer = i / 46f;
                float lean = Next(random, -0.42f, 0.42f);
                float angle = Mathf.PI * 0.5f - lean;
                float half = Next(random, 0.28f, 0.47f) * size * (1f - Mathf.Abs(lean) * 0.6f);
                float x = size * 0.5f + Next(random, -0.34f, 0.34f) * size;
                canvas.Stamp(x + Mathf.Cos(angle) * half, Mathf.Sin(angle) * half - 2f, half, Next(random, 3.4f, 5.8f), angle, Color.Lerp(dark, light, Mathf.Clamp01(layer + Next(random, -0.25f, 0.25f))), layer, 0.9f, 0.1f);
            }
            if (flowers > 0f)
            {
                Color[] petals = { new Color(0.93f, 0.92f, 0.86f), new Color(0.93f, 0.80f, 0.26f), new Color(0.62f, 0.45f, 0.78f) };
                for (int i = 0; i < 9; i++)
                {
                    float x = Next(random, 0.15f, 0.85f) * size, y = Next(random, 0.55f, 0.9f) * size;
                    Color petal = petals[random.Next(petals.Length)];
                    for (int p = 0; p < 6; p++)
                    {
                        float a = p * Mathf.PI / 3f;
                        canvas.Stamp(x + Mathf.Cos(a) * 6f, y + Mathf.Sin(a) * 6f, 7f, 3.6f, a, petal, 1f, 0f);
                    }
                    canvas.Stamp(x, y, 3.6f, 3.6f, 0f, new Color(0.85f, 0.62f, 0.12f), 1f, 0f);
                }
            }
            canvas.BleedColor();
            canvas.SaveColor(PathOf(name), true);
        }

        static float Tiled(float x, float y, int period, int octaves, int seed) =>
            Noise.Fbm(x / GroundSize * period, y / GroundSize * period, octaves, seed, period);

        /// <summary>Escalón suave como en los shaders; Mathf.SmoothStep tiene otro significado.</summary>
        static float Step(float from, float to, float value)
        {
            float t = Mathf.Clamp01((value - from) / (to - from));
            return t * t * (3f - 2f * t);
        }

        static float Next(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);

        static Color Opaque(Color c) => new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
    }
}
