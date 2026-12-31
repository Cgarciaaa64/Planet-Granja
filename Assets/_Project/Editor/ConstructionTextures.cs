using ImperioAnimal.Core;
using UnityEngine;

namespace ImperioAnimal.Editor
{
    /// <summary>Texturas provisionales de madera, tejado, piedra, paja, tierra y grava. Las tres primeras son claras para poder teñirlas.</summary>
    static class ConstructionTextures
    {
        const int Size = 512;

        public static void CreateAll()
        {
            Planks();
            Shingles();
            StoneWall();
            Hay();
            Dirt();
            Gravel();
        }

        static void Planks()
        {
            const int boards = 8;
            var canvas = new TextureCanvas(Size, true);
            canvas.Fill((x, y) =>
            {
                float u = x / (float)Size * boards;
                int board = (int)u;
                float inside = Mathf.Abs(u - board - 0.5f) * 2f;
                float shift = Noise.Hash01(board, 1, 500) * 8f;
                float grain = Noise.Fbm(x / (float)Size * 64f, y / (float)Size * 8f + shift, 3, 501 + board) * 0.16f;
                float knots = Noise.Fbm(x / (float)Size * 8f, y / (float)Size * 8f, 3, 502, 8) * 0.13f;
                float tone = 0.80f + (Noise.Hash01(board, 0, 500) - 0.5f) * 0.2f + grain + knots;
                tone *= 1f - 0.62f * Mathf.Clamp01((inside - 0.93f) / 0.05f);
                return (new Color(tone, tone, tone, 1f), tone);
            });
            // Clavos.
            for (int i = 0; i < boards; i++)
            {
                for (int k = 0; k < 2; k++)
                {
                    foreach (float side in new[] { 0.25f, 0.75f })
                        canvas.Stamp((i + side) * Size / boards, (k + 0.5f) * Size / 2f, 2.6f, 2.6f, 0f, new Color(0.3f, 0.3f, 0.3f), 0.5f, 0f);
                }
            }
            canvas.SaveColor(TextureFactory.PathOf("Planks"), false);
        }

        static void Shingles()
        {
            const int rows = 8, columns = 8;
            var canvas = new TextureCanvas(Size, true);
            canvas.Fill((x, y) =>
            {
                float v = y / (float)Size * rows;
                int row = (int)v;
                float u = x / (float)Size * columns + (row % 2) * 0.5f;
                int column = (int)u % columns;
                float du = u - Mathf.Floor(u), dv = v - row;
                float tone = 0.68f + 0.34f * Noise.Hash01(column, row, 510) + Noise.Fbm(x / (float)Size * 32f, y / (float)Size * 32f, 2, 511, 32) * 0.18f;
                tone *= Mathf.Lerp(0.5f, 1f, Mathf.Clamp01((1f - dv) * 7f));
                tone *= Mathf.Lerp(0.55f, 1f, Mathf.Clamp01((0.5f - Mathf.Abs(du - 0.5f)) * 18f));
                return (new Color(tone, tone, tone, 1f), tone);
            });
            canvas.SaveColor(TextureFactory.PathOf("Shingles"), false);
        }

        static void StoneWall()
        {
            const int rows = 6, columns = 4;
            var canvas = new TextureCanvas(Size, true);
            canvas.Fill((x, y) =>
            {
                float warp = Noise.Fbm(x / (float)Size * 6f, y / (float)Size * 6f, 3, 520, 6) * 0.16f;
                float v = Mathf.Repeat(y / (float)Size * rows + warp, rows);
                int row = (int)v;
                float u = Mathf.Repeat(x / (float)Size * columns + (row % 2) * 0.5f + warp + Noise.Hash01(row, 3, 521) * 0.3f, columns);
                int column = (int)u;
                float du = (0.5f - Mathf.Abs(u - column - 0.5f)) * 1.5f, dv = 0.5f - Mathf.Abs(v - row - 0.5f);
                float joint = Mathf.Clamp01((Mathf.Min(du, dv) - 0.03f) * 14f);
                float tone = 0.42f + 0.2f * Noise.Hash01(column, row, 522) + Noise.Fbm(x / (float)Size * 24f, y / (float)Size * 24f, 3, 523, 24) * 0.16f;
                tone = Mathf.Lerp(0.27f, tone, joint);
                return (new Color(tone * 1.03f, tone, tone * 0.93f, 1f), tone);
            });
            canvas.SaveColor(TextureFactory.PathOf("StoneWall"), false);
        }

        static void Hay()
        {
            var canvas = new TextureCanvas(Size, true);
            canvas.Fill((x, y) => (new Color(0.42f, 0.33f, 0.14f, 1f), 0f));
            var random = new System.Random(530);
            for (int i = 0; i < 9000; i++)
            {
                float tone = 0.55f + 0.45f * i / 9000f * Next(random, 0.7f, 1.1f);
                canvas.Stamp(Next(random, 0f, Size), Next(random, 0f, Size), Next(random, 10f, 30f), Next(random, 0.9f, 1.9f), Next(random, 0f, 6.28f), new Color(0.86f, 0.72f, 0.38f) * tone, 1f, 0.3f);
            }
            canvas.SaveColor(TextureFactory.PathOf("Hay"), false);
        }

        static void Dirt()
        {
            var canvas = new TextureCanvas(Size, true);
            canvas.Fill((x, y) =>
            {
                float n = Noise.Fbm(x / (float)Size * 5f, y / (float)Size * 5f, 5, 540, 5), grain = Noise.Fbm(x / (float)Size * 90f, y / (float)Size * 90f, 2, 541, 90);
                Color color = Color.Lerp(new Color(0.27f, 0.20f, 0.13f), new Color(0.47f, 0.37f, 0.25f), 0.5f + n * 0.3f + grain * 0.45f);
                color.a = 1f;
                return (color, n);
            });
            Pebbles(canvas, 542, 420, 1.2f, 5.5f, 0.30f, 0.52f);
            canvas.SaveColor(TextureFactory.PathOf("Dirt"), false);
        }

        static void Gravel()
        {
            var canvas = new TextureCanvas(Size, true);
            canvas.Fill((x, y) => (new Color(0.27f, 0.25f, 0.22f, 1f), 0f));
            Pebbles(canvas, 551, 9500, 2.2f, 7f, 0.34f, 0.68f);
            canvas.SaveColor(TextureFactory.PathOf("Gravel"), false);
        }

        static void Pebbles(TextureCanvas canvas, int seed, int count, float small, float large, float dark, float light)
        {
            var random = new System.Random(seed);
            for (int i = 0; i < count; i++)
            {
                float radius = Mathf.Lerp(small, large, Mathf.Pow((float)random.NextDouble(), 2.5f)), tone = Next(random, dark, light);
                canvas.Stamp(Next(random, 0f, Size), Next(random, 0f, Size), radius * Next(random, 1f, 1.45f), radius, Next(random, 0f, 6.28f), new Color(tone, tone * 0.96f, tone * 0.89f), 1f, 0f);
            }
        }

        static float Next(System.Random random, float min, float max) => min + (float)random.NextDouble() * (max - min);
    }
}
