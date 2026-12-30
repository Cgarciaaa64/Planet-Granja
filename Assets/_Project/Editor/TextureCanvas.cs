using System;
using System.IO;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace ImperioAnimal.Editor
{
    /// <summary>Lienzo con color, recorte y relieve sobre el que se estampan briznas, hojas o piedras.</summary>
    sealed class TextureCanvas
    {
        public readonly int Size;
        readonly Color[] _color;
        readonly float[] _height;
        readonly bool _wrap;

        public TextureCanvas(int size, bool wrap)
        {
            Size = size;
            _wrap = wrap;
            _color = new Color[size * size];
            _height = new float[size * size];
        }

        public void Fill(Func<int, int, (Color color, float height)> pixel)
        {
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                    (_color[y * Size + x], _height[y * Size + x]) = pixel(x, y);
            });
        }

        /// <summary>Estampa alargada. <paramref name="taper"/>: 0 = elipse (hoja), 1 = punta afilada (brizna).</summary>
        public void Stamp(float cx, float cy, float halfLength, float halfWidth, float angle, Color color, float height, float taper, float vein = 0f)
        {
            float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
            int reach = Mathf.CeilToInt(Mathf.Max(halfLength, halfWidth)) + 1;
            for (int y = Mathf.FloorToInt(cy) - reach; y <= cy + reach; y++)
            {
                for (int x = Mathf.FloorToInt(cx) - reach; x <= cx + reach; x++)
                {
                    float dx = x + 0.5f - cx, dy = y + 0.5f - cy;
                    float u = (dx * cos + dy * sin) / halfLength;
                    if (u < -1f || u > 1f)
                        continue;
                    float v = -dx * sin + dy * cos;
                    float width = halfWidth * Mathf.Lerp(Mathf.Sqrt(1f - u * u), (1f - u) * 0.5f, taper);
                    float coverage = Mathf.Clamp01(width - Mathf.Abs(v) + 0.5f);
                    if (coverage <= 0f)
                        continue;

                    int px = x, py = y;
                    if (_wrap)
                    {
                        px = (px % Size + Size) % Size;
                        py = (py % Size + Size) % Size;
                    }
                    else if (px < 0 || py < 0 || px >= Size || py >= Size)
                    {
                        continue;
                    }

                    float across = Mathf.Clamp01(Mathf.Abs(v) / Mathf.Max(width, 0.001f));
                    float shade = 1f - 0.18f * across + vein * Mathf.Clamp01(1f - Mathf.Abs(v) / 1.3f);
                    int i = py * Size + px;
                    Color under = _color[i];
                    var stamped = new Color(color.r * shade, color.g * shade, color.b * shade, 1f);
                    // Sobre transparente se escribe el color entero para que el borde no se oscurezca.
                    Color mixed = under.a <= 0f ? stamped : Color.Lerp(under, stamped, coverage);
                    mixed.a = Mathf.Max(under.a, coverage);
                    _color[i] = mixed;
                    _height[i] = Mathf.Lerp(_height[i], height * (1f - 0.5f * across * across), coverage);
                }
            }
        }

        /// <summary>Rellena el color de lo transparente para que no haya halos al reducir la textura.</summary>
        public void BleedColor()
        {
            Color sum = Color.clear;
            foreach (Color c in _color)
                sum += new Color(c.r * c.a, c.g * c.a, c.b * c.a, c.a);
            var average = new Color(sum.r / sum.a, sum.g / sum.a, sum.b / sum.a, 0f);
            for (int i = 0; i < _color.Length; i++)
            {
                if (_color[i].a <= 0f)
                    _color[i] = average;
            }
        }

        public void SaveColor(string path, bool cutout)
        {
            Write(path, _color);
            Import(path, importer =>
            {
                importer.sRGBTexture = true;
                importer.alphaIsTransparency = false;
                importer.alphaSource = cutout ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                importer.mipMapsPreserveCoverage = cutout;
                importer.alphaTestReferenceValue = 0.4f;
                importer.wrapMode = cutout ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            });
        }

        public void SaveNormal(string path, float strength)
        {
            var normals = new Color[_height.Length];
            Parallel.For(0, Size, y =>
            {
                for (int x = 0; x < Size; x++)
                {
                    float dx = (HeightAt(x + 1, y) - HeightAt(x - 1, y)) * strength;
                    float dy = (HeightAt(x, y + 1) - HeightAt(x, y - 1)) * strength;
                    float inv = 1f / Mathf.Sqrt(dx * dx + dy * dy + 1f);
                    normals[y * Size + x] = new Color(-dx * inv * 0.5f + 0.5f, -dy * inv * 0.5f + 0.5f, inv * 0.5f + 0.5f, 1f);
                }
            });
            Write(path, normals);
            Import(path, importer =>
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.wrapMode = TextureWrapMode.Repeat;
            });
        }

        float HeightAt(int x, int y) => _height[(y + Size) % Size * Size + (x + Size) % Size];

        void Write(string path, Color[] pixels)
        {
            var texture = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            File.WriteAllBytes(path, texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
        }

        static void Import(string path, Action<TextureImporter> configure)
        {
            AssetDatabase.ImportAsset(path);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = true;
            importer.anisoLevel = 8;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            configure(importer);
            importer.SaveAndReimport();
        }
    }
}
